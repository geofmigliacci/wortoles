using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using Silk.NET.DXGI;

using Wortoles.Format.Models;

using PixelFormat = Silk.NET.DXGI.Format;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>
/// Draws a head or a horse with Direct3D 11, into memory instead of a window. The models and pictures stay on the card from one drawing to the next, so
/// turning one only sends its new angle.
/// </summary>
internal sealed unsafe partial class GpuPortraitCanvas : IDisposable
{
    private const uint Samples = 4; // for each pixel; every Direct3D 11 card can

    private readonly Dictionary<object, ComPtr<ID3D11Buffer>[]> buffers = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, ComPtr<ID3D11ShaderResourceView>> pictures = new(ReferenceEqualityComparer.Instance);
    private PortraitScene? last;
    private ComPtr<ID3D11Device> device;
    private ComPtr<ID3D11DeviceContext> context;
    private ComPtr<ID3D11Texture2D> color;
    private ComPtr<ID3D11Texture2D> depth;
    private ComPtr<ID3D11Texture2D> flat;
    private ComPtr<ID3D11Texture2D> readable;
    private ComPtr<ID3D11RenderTargetView> colorView;
    private ComPtr<ID3D11DepthStencilView> depthView;
    private ComPtr<ID3D11VertexShader> vertexShader;
    private ComPtr<ID3D11PixelShader> pixelShader;
    private ComPtr<ID3D11InputLayout> layout;
    private ComPtr<ID3D11SamplerState> sampler;
    private ComPtr<ID3D11RasterizerState> bothSides;
    private ComPtr<ID3D11Buffer> constants;

    /// <summary>Throws when the machine has no such <paramref name="driver"/>.</summary>
    public GpuPortraitCanvas(D3DDriverType driver, int size)
    {
        Size = size;
        try
        {
            Create(driver);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Size { get; }

    /// <summary>As <see cref="PortraitRenderer.Draw"/>.</summary>
    public byte[] Draw(PortraitScene scene, float turn)
    {
        if (scene != last)
        {
            Forget(scene);
            last = scene;
        }

        float* clear = stackalloc float[4];
        context.ClearRenderTargetView(colorView, clear);
        context.ClearDepthStencilView(depthView, (uint)ClearFlag.Depth, 1, 0);
        Matrix4x4 view = scene.Turned(turn);
        foreach (PortraitPart part in scene.Parts)
        {
            Draw(part, part.Place * view, scene);
        }

        context.ResolveSubresource(flat, 0, color, 0, PixelFormat.FormatB8G8R8A8Unorm);
        context.CopyResource(readable, flat);
        MappedSubresource mapped = default;
        SilkMarshal.ThrowHResult(context.Map(readable, 0, Map.Read, 0, ref mapped));
        byte[] pixels = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
        {
            new ReadOnlySpan<byte>((byte*)mapped.PData + (y * mapped.RowPitch), Size * 4).CopyTo(pixels.AsSpan(y * Size * 4));
        }

        context.Unmap(readable, 0);
        return pixels;
    }

    public void Dispose()
    {
        Forget(null);
        constants.Dispose();
        bothSides.Dispose();
        sampler.Dispose();
        layout.Dispose();
        pixelShader.Dispose();
        vertexShader.Dispose();
        depthView.Dispose();
        colorView.Dispose();
        readable.Dispose();
        flat.Dispose();
        depth.Dispose();
        color.Dispose();
        context.Dispose();
        device.Dispose();
    }

    /// <summary>From the compiler that comes with Windows. Silk.NET's package for it weighs 16 MB.</summary>
    [LibraryImport("d3dcompiler_47.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int D3DCompile(byte* source, nuint length, byte* name, void* defines, void* include, byte* entry, byte* target, uint flags, uint effectFlags, ID3D10Blob** code, ID3D10Blob** errors);

    private static ComPtr<ID3D10Blob> Compile(string entry, string target)
    {
        using Stream file = typeof(GpuPortraitCanvas).Assembly.GetManifestResourceStream("Portrait.hlsl")!;
        byte[] source = new byte[file.Length];
        file.ReadExactly(source);
        ComPtr<ID3D10Blob> code = default;
        fixed (byte* text = source, start = Encoding.UTF8.GetBytes(entry + '\0'), model = Encoding.UTF8.GetBytes(target + '\0'))
        {
            SilkMarshal.ThrowHResult(D3DCompile(text, (nuint)source.Length, null, null, null, start, model, 0, 0, code.GetAddressOf(), null));
        }

        return code;
    }

    /// <summary>
    /// Direct3D and Silk.NET write to the address of a variable: always a local one, for the garbage collector can move this object, and its fields, meanwhile.
    /// </summary>
    private void Create(D3DDriverType driver)
    {
        D3D11 api = D3D11.GetApi(null);
        D3DFeatureLevel level = D3DFeatureLevel.Level110;
        ComPtr<ID3D11Device> newDevice = default;
        ComPtr<ID3D11DeviceContext> newContext = default;
        SilkMarshal.ThrowHResult(api.CreateDevice(default(ComPtr<IDXGIAdapter>), driver, 0, 0, in level, 1, D3D11.SdkVersion, ref newDevice, null, ref newContext));
        (device, context) = (newDevice, newContext);

        color = CreateTarget(PixelFormat.FormatB8G8R8A8Unorm, Samples, BindFlag.RenderTarget, Usage.Default);
        depth = CreateTarget(PixelFormat.FormatD32Float, Samples, BindFlag.DepthStencil, Usage.Default);
        flat = CreateTarget(PixelFormat.FormatB8G8R8A8Unorm, 1, BindFlag.RenderTarget, Usage.Default);
        readable = CreateTarget(PixelFormat.FormatB8G8R8A8Unorm, 1, BindFlag.None, Usage.Staging);
        ComPtr<ID3D11RenderTargetView> newColorView = default;
        SilkMarshal.ThrowHResult(device.CreateRenderTargetView(color, null, ref newColorView));
        colorView = newColorView;
        ComPtr<ID3D11DepthStencilView> newDepthView = default;
        SilkMarshal.ThrowHResult(device.CreateDepthStencilView(depth, null, ref newDepthView));
        depthView = newDepthView;

        using ComPtr<ID3D10Blob> vertex = Compile("Vertex", "vs_5_0");
        using ComPtr<ID3D10Blob> pixel = Compile("Pixel", "ps_5_0");
        ID3D11ClassLinkage* none = null;
        ComPtr<ID3D11VertexShader> newVertexShader = default;
        SilkMarshal.ThrowHResult(device.Handle->CreateVertexShader(vertex.GetBufferPointer(), vertex.GetBufferSize(), none, newVertexShader.GetAddressOf()));
        vertexShader = newVertexShader;
        ComPtr<ID3D11PixelShader> newPixelShader = default;
        SilkMarshal.ThrowHResult(device.Handle->CreatePixelShader(pixel.GetBufferPointer(), pixel.GetBufferSize(), none, newPixelShader.GetAddressOf()));
        pixelShader = newPixelShader;
        fixed (byte* position = "POSITION\0"u8, normal = "NORMAL\0"u8, uv = "TEXCOORD\0"u8)
        {
            InputElementDesc* inputs = stackalloc InputElementDesc[]
            {
                new(position, 0, PixelFormat.FormatR32G32B32Float, 0, 0, InputClassification.PerVertexData, 0),
                new(normal, 0, PixelFormat.FormatR32G32B32Float, 1, 0, InputClassification.PerVertexData, 0),
                new(uv, 0, PixelFormat.FormatR32G32Float, 2, 0, InputClassification.PerVertexData, 0),
            };
            ComPtr<ID3D11InputLayout> newLayout = default;
            SilkMarshal.ThrowHResult(device.Handle->CreateInputLayout(inputs, 3, vertex.GetBufferPointer(), vertex.GetBufferSize(), newLayout.GetAddressOf()));
            layout = newLayout;
        }

        SamplerDesc smooth = new()
        {
            Filter = Filter.Anisotropic,
            MaxAnisotropy = 8,
            AddressU = TextureAddressMode.Wrap,
            AddressV = TextureAddressMode.Wrap,
            AddressW = TextureAddressMode.Wrap,
            ComparisonFunc = ComparisonFunc.Never,
            MaxLOD = float.MaxValue,
        };
        ComPtr<ID3D11SamplerState> newSampler = default;
        SilkMarshal.ThrowHResult(device.Handle->CreateSamplerState(&smooth, newSampler.GetAddressOf()));
        sampler = newSampler;
        RasterizerDesc sides = new(FillMode.Solid, CullMode.None, depthClipEnable: true, multisampleEnable: true);
        ComPtr<ID3D11RasterizerState> newBothSides = default;
        SilkMarshal.ThrowHResult(device.Handle->CreateRasterizerState(&sides, newBothSides.GetAddressOf()));
        bothSides = newBothSides;
        BufferDesc sent = new((uint)Unsafe.SizeOf<Constants>(), Usage.Default, (uint)BindFlag.ConstantBuffer, 0, 0, 0);
        ComPtr<ID3D11Buffer> newConstants = default;
        SilkMarshal.ThrowHResult(device.CreateBuffer(in sent, null, ref newConstants));
        constants = newConstants;

        Viewport all = new(0, 0, Size, Size, 0, 1);
        context.OMSetRenderTargets(1, ref newColorView, depthView);
        context.RSSetViewports(1, in all);
        context.RSSetState(bothSides);
        context.IASetInputLayout(layout);
        context.IASetPrimitiveTopology(D3DPrimitiveTopology.D3DPrimitiveTopologyTrianglelist);
        context.Handle->VSSetShader(vertexShader.Handle, null, 0);
        context.Handle->PSSetShader(pixelShader.Handle, null, 0);
        context.Handle->VSSetConstantBuffers(0, 1, newConstants.GetAddressOf());
        context.Handle->PSSetConstantBuffers(0, 1, newConstants.GetAddressOf());
        context.Handle->PSSetSamplers(0, 1, newSampler.GetAddressOf());
    }

    private ComPtr<ID3D11Texture2D> CreateTarget(PixelFormat format, uint samples, BindFlag bind, Usage usage)
    {
        ComPtr<ID3D11Texture2D> target = default;
        uint access = usage == Usage.Staging ? (uint)CpuAccessFlag.Read : 0;
        Texture2DDesc desc = new((uint)Size, (uint)Size, 1, 1, format, new SampleDesc(samples, 0), usage, (uint)bind, access, 0);
        SilkMarshal.ThrowHResult(device.CreateTexture2D(in desc, null, ref target));
        return target;
    }

    private void Draw(PortraitPart part, Matrix4x4 place, PortraitScene scene)
    {
        Constants values = new()
        {
            Place = place,
            View = new(scene.Middle.Y, 2 / scene.View, PortraitScene.Cutout, part.IsHair ? 1 : 0),
            Light = new(PortraitScene.Light, PortraitScene.Shade),
            Tint = new(part.Tint, PortraitScene.Glow),
            Ink0 = part.Marks.Count > 0 ? new(part.Marks[0].Color, 1) : default,
            Ink1 = part.Marks.Count > 1 ? new(part.Marks[1].Color, 1) : default,
        };
        context.Handle->UpdateSubresource((ID3D11Resource*)constants.Handle, 0, null, &values, 0, 0);

        HmdMesh mesh = part.Mesh;
        if (!buffers.TryGetValue(mesh, out ComPtr<ID3D11Buffer>[]? vertices))
        {
            buffers[mesh] = vertices = [Buffer<Vector3>(mesh.Positions, BindFlag.VertexBuffer), Buffer<Vector3>(mesh.Normals, BindFlag.VertexBuffer), Buffer<Vector2>(mesh.Uvs, BindFlag.VertexBuffer)];
        }

        if (!buffers.TryGetValue(part.Part, out ComPtr<ID3D11Buffer>[]? indexes))
        {
            buffers[part.Part] = indexes = [Buffer<int>([.. part.Part.Triangles], BindFlag.IndexBuffer)];
        }

        ID3D11Buffer** streams = stackalloc ID3D11Buffer*[] { vertices[0], vertices[1], vertices[2] };
        uint* strides = stackalloc uint[] { 12, 12, 8 };
        uint* offsets = stackalloc uint[3];
        context.Handle->IASetVertexBuffers(0, 3, streams, strides, offsets);
        context.Handle->IASetIndexBuffer(indexes[0], PixelFormat.FormatR32Uint, 0);

        ID3D11ShaderResourceView** shown = stackalloc ID3D11ShaderResourceView*[3];
        shown[0] = Picture(part.Texture);
        shown[1] = part.Marks.Count > 0 ? Picture(part.Marks[0].Texture) : null;
        shown[2] = part.Marks.Count > 1 ? Picture(part.Marks[1].Texture) : null;
        context.Handle->PSSetShaderResources(0, 3, shown);
        context.DrawIndexed((uint)part.Part.Triangles.Count, 0, 0);
    }

    private ComPtr<ID3D11Buffer> Buffer<T>(ReadOnlySpan<T> values, BindFlag bind) where T : unmanaged
    {
        ComPtr<ID3D11Buffer> buffer = default;
        BufferDesc desc = new((uint)(values.Length * sizeof(T)), Usage.Immutable, (uint)bind, 0, 0, 0);
        fixed (T* start = values)
        {
            SubresourceData content = new(start);
            SilkMarshal.ThrowHResult(device.CreateBuffer(in desc, in content, ref buffer));
        }

        return buffer;
    }

    /// <summary>A picture on the card, with its smaller sizes.</summary>
    private ComPtr<ID3D11ShaderResourceView> Picture(DdsImage image)
    {
        if (pictures.TryGetValue(image, out ComPtr<ID3D11ShaderResourceView> view))
        {
            return view;
        }

        Texture2DDesc desc = new((uint)image.Width, (uint)image.Height, 0, 1, PixelFormat.FormatR8G8B8A8Unorm, new SampleDesc(1, 0), Usage.Default,
            (uint)(BindFlag.ShaderResource | BindFlag.RenderTarget), 0, (uint)ResourceMiscFlag.GenerateMips);
        ComPtr<ID3D11Texture2D> texture = default;
        SilkMarshal.ThrowHResult(device.CreateTexture2D(in desc, null, ref texture));
        using (texture)
        {
            fixed (byte* start = image.Rgba)
            {
                context.Handle->UpdateSubresource((ID3D11Resource*)texture.Handle, 0, null, start, (uint)image.Width * 4, 0);
            }

            SilkMarshal.ThrowHResult(device.CreateShaderResourceView(texture, null, ref view));
        }

        pictures[image] = view;
        context.GenerateMips(view);
        return view;
    }

    /// <summary>Takes off the card what <paramref name="next"/> does not need.</summary>
    private void Forget(PortraitScene? next)
    {
        HashSet<object> kept = new(ReferenceEqualityComparer.Instance);
        foreach (PortraitPart part in next?.Parts ?? [])
        {
            kept.UnionWith([part.Mesh, part.Part, part.Texture, .. part.Marks.Select(m => m.Texture)]);
        }

        foreach (object gone in buffers.Keys.Where(k => !kept.Contains(k)).ToList())
        {
            _ = buffers.Remove(gone, out ComPtr<ID3D11Buffer>[]? old);
            foreach (ComPtr<ID3D11Buffer> buffer in old!)
            {
                buffer.Dispose();
            }
        }

        foreach (object gone in pictures.Keys.Where(k => !kept.Contains(k)).ToList())
        {
            _ = pictures.Remove(gone, out ComPtr<ID3D11ShaderResourceView> old);
            old.Dispose();
        }

        if (next is not null)
        {
            context.Flush(); // Direct3D only frees what was disposed when it sends its commands; without this, each drawing leaves its pictures on the card
        }
    }

    /// <summary>What <c>Portrait.hlsl</c> calls <c>Part</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Constants
    {
        public Matrix4x4 Place;
        public Vector4 View;
        public Vector4 Light;
        public Vector4 Tint;
        public Vector4 Ink0;
        public Vector4 Ink1;
    }
}