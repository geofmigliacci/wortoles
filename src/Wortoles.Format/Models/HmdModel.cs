using System.Numerics;
using System.Text;

namespace Wortoles.Format.Models;

/// <summary>
/// A 3D model of the Heaps engine (<c>hxd.fmt.hmd</c>, version 6), which the game keeps under the <c>.fbx</c> name of its source: its meshes, and
/// where its joints are at rest. Animations, colliders and the weights of the joints are skipped.
/// </summary>
public sealed class HmdModel
{
    private const int Version = 6;
    private const int UvOffset = 9; // in floats: after the position, the normal and the tangent
    private static readonly string[] VertexStart = ["position", "normal", "tangent", "uv"];

    private readonly Dictionary<string, Matrix4x4> joints = [];

    private HmdModel(byte[] file)
    {
        using BinaryReader r = new(new MemoryStream(file));
        if (file.Length < 8 || !r.ReadBytes(3).AsSpan().SequenceEqual("HMD"u8) || r.ReadByte() != Version)
        {
            throw new InvalidDataException($"Not an HMD model of version {Version}.");
        }

        int data = r.ReadInt32();
        _ = Properties(r);
        Geometry[] geometries = [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => ReadGeometry(r))];
        (string Name, string? Texture)[] materials = [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => ReadMaterial(r))];
        int models = r.ReadInt32();
        List<HmdMesh> meshes = [];
        for (int i = 0; i < models; i++)
        {
            List<byte> properties = Properties(r);
            _ = Name(r);
            _ = r.ReadInt32(); // parent
            _ = Name(r); // the joint it follows
            Matrix4x4 place = Place(r, scaled: true);
            int geometry = r.ReadInt32() - 1;
            if (geometry < 0)
            {
                continue;
            }

            int[] used = [.. Enumerable.Range(0, Count(r)).Select(_ => r.ReadInt32())];
            if (Name(r) is not null)
            {
                ReadSkin(r);
            }

            SkipLodsAndColliders(r, properties);
            meshes.Add(Mesh(file, data, geometries[geometry], place, [.. used.Select(m => materials[m])]));
        }

        Meshes = meshes;
    }

    public IReadOnlyList<HmdMesh> Meshes { get; }

    public static HmdModel Read(byte[] file) => new(file);

    /// <summary>The place and turn of a joint at rest; null when the model has no such joint, or nothing moves with it.</summary>
    public Matrix4x4? FindJoint(string name) => joints.TryGetValue(name, out Matrix4x4 rest) ? rest : null;

    private static HmdMesh Mesh(byte[] file, int data, Geometry g, Matrix4x4 place, (string Name, string? Texture)[] materials)
    {
        Vector3[] positions = new Vector3[g.Vertices];
        Vector3[] normals = new Vector3[g.Vertices];
        Vector2[] uvs = new Vector2[g.Vertices];
        float Float(int vertex, int at) => BitConverter.ToSingle(file, data + g.VertexStart + (((vertex * g.Stride) + at) * sizeof(float)));
        for (int v = 0; v < g.Vertices; v++)
        {
            positions[v] = new(Float(v, 0), Float(v, 1), Float(v, 2));
            normals[v] = new(Float(v, 3), Float(v, 4), Float(v, 5));
            uvs[v] = new(Float(v, UvOffset), Float(v, UvOffset + 1));
        }

        bool wide = g.Vertices > ushort.MaxValue;
        int at = data + g.IndexStart;
        List<HmdPart> parts = [];
        foreach ((int count, (string name, string? texture)) in g.Indexes.Zip(materials))
        {
            int[] triangles = new int[count];
            for (int i = 0; i < count; i++)
            {
                triangles[i] = wide ? BitConverter.ToInt32(file, at) : BitConverter.ToUInt16(file, at);
                at += wide ? sizeof(int) : sizeof(ushort);
            }

            parts.Add(new HmdPart(name, texture, triangles));
        }

        return new HmdMesh(place, positions, normals, uvs, parts);
    }

    private static Geometry ReadGeometry(BinaryReader r)
    {
        _ = Properties(r);
        int vertices = r.ReadInt32();
        int stride = r.ReadByte();
        string?[] format = new string?[r.ReadByte()];
        for (int i = 0; i < format.Length; i++)
        {
            format[i] = Name(r);
            _ = r.ReadByte(); // its type
        }

        if (!format.Take(VertexStart.Length).SequenceEqual(VertexStart))
        {
            throw new InvalidDataException("The model's vertices are laid out in an unknown way.");
        }

        int vertexStart = r.ReadInt32();
        int[] indexes = [.. Enumerable.Range(0, Count(r)).Select(_ => r.ReadInt32())];
        int indexStart = r.ReadInt32();
        Skip(r, 6); // bounds
        return new Geometry(vertices, stride, vertexStart, indexes, indexStart);
    }

    private static (string Name, string? Texture) ReadMaterial(BinaryReader r)
    {
        List<byte> properties = Properties(r);
        string name = Name(r) ?? string.Empty;
        string? texture = Name(r);
        _ = r.ReadBytes(2); // blending, culling
        Skip(r, 1);
        if (properties.Contains(2))
        {
            _ = Name(r); // specular
            _ = Name(r); // normals
        }

        return (name, texture);
    }

    private static void SkipLodsAndColliders(BinaryReader r, List<byte> properties)
    {
        if (properties.Contains(4))
        {
            Skip(r, r.ReadInt32()); // levels of detail
        }

        if (properties.Contains(5))
        {
            Skip(r, 1); // a collider
        }

        if (properties.Contains(6))
        {
            Skip(r, r.ReadInt32()); // colliders
        }
    }

    /// <summary>What the file says about the next entry; only a camera's angle has a value.</summary>
    private static List<byte> Properties(BinaryReader r)
    {
        List<byte> result = [];
        int count = r.ReadByte();
        for (int i = 0; i < count; i++)
        {
            result.Add(r.ReadByte());
            if (result[^1] == 0)
            {
                Skip(r, 1);
            }
        }

        return result;
    }

    private static string? Name(BinaryReader r)
    {
        int length = r.ReadByte();
        return length == 255 ? null : Encoding.UTF8.GetString(r.ReadBytes(length));
    }

    /// <summary>A count in one byte, or after 255 in four.</summary>
    private static int Count(BinaryReader r)
    {
        int count = r.ReadByte();
        return count == 255 ? r.ReadInt32() : count;
    }

    /// <summary>Skips values of four bytes.</summary>
    private static void Skip(BinaryReader r, int values) => r.BaseStream.Position += values * 4L;

    /// <summary>A place, then a turn whose w is left out, then the scale when there is one.</summary>
    private static Matrix4x4 Place(BinaryReader r, bool scaled)
    {
        Vector3 at = Vector(r);
        Vector3 turn = Vector(r);
        Vector3 scale = scaled ? Vector(r) : Vector3.One;
        Quaternion q = new(turn, MathF.Sqrt(MathF.Max(0, 1 - turn.LengthSquared())));
        return Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(at);
    }

    private static Vector3 Vector(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    private void ReadSkin(BinaryReader r)
    {
        _ = Properties(r);
        int count = r.ReadUInt16();
        for (int i = 0; i < count; i++)
        {
            _ = Properties(r);
            string? name = Name(r);
            bool scaled = (r.ReadUInt16() & 0x8000) != 0; // the rest is the parent
            _ = Place(r, scaled);
            if (r.ReadUInt16() == 0) // no vertex moves with it
            {
                continue;
            }

            if (Matrix4x4.Invert(Place(r, scaled), out Matrix4x4 rest) && name is not null)
            {
                joints[name] = rest;
            }
        }

        int splits = r.ReadByte();
        for (int i = 0; i < splits; i++)
        {
            _ = r.ReadByte();
            int size = r.ReadByte(); // on its own line: += takes the position before it reads the byte
            r.BaseStream.Position += size * sizeof(ushort);
        }
    }

    /// <summary>Where the vertices and indexes of a mesh are in the file's data; the stride is in floats.</summary>
    private sealed record Geometry(int Vertices, int Stride, int VertexStart, int[] Indexes, int IndexStart);
}