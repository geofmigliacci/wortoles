// Draws a part of a head or a horse. GpuPortraitCanvas fills Part and compiles both functions; CpuPortraitCanvas does the same sums without a graphics card.
cbuffer Part : register(b0)
{
    row_major float4x4 Place;
    float4 View;     // the middle's height, the scale, the cutout, whether it is hair
    float4 Light;    // where it comes from, the shade
    float4 Tint;     // and the glow
    float4 Inks[2];  // the last value: whether there is one
};
Texture2D Skin : register(t0);
Texture2D Mark0 : register(t1);
Texture2D Mark1 : register(t2);
SamplerState Smooth : register(s0);

struct Corner { float4 at : SV_Position; float3 normal : NORMAL; float2 uv : TEXCOORD; };

Corner Vertex(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD)
{
    float3 p = mul(float4(position, 1), Place).xyz;
    Corner c;
    c.at = float4(p.x * View.y, (p.y - View.x) * View.y, 0.5 - p.z / 4, 1);
    c.normal = mul(normal, (float3x3)Place);
    c.uv = uv;
    return c;
}

float4 Pixel(Corner c, out uint covered : SV_Coverage) : SV_Target
{
    float4 texel = Skin.Sample(Smooth, c.uv);
    float3 color = min(texel.rgb * Tint.rgb, 1);
    color = lerp(color, Inks[0].rgb, Mark0.Sample(Smooth, c.uv).r * Inks[0].a);
    color = lerp(color, Inks[1].rgb, Mark1.Sample(Smooth, c.uv).r * Inks[1].a);
    float hair = View.w;
    float edge = saturate((texel.a - View.z) / max(fwidth(texel.a), 0.0001) + 0.5);
    covered = (1u << (uint)round(4 * lerp(1, edge, hair))) - 1; // the edge of a lock is smooth: it covers a part of the pixel
    float lit = dot(normalize(c.normal), Light.xyz);
    lit = Light.w + Tint.w * lerp(max(lit, 0), abs(lit), hair);
    return float4(saturate(color * lit), 1);
}
