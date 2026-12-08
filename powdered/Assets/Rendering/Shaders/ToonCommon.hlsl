#ifndef TOON_COMMON_INCLUDED
#define TOON_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"

// ---------------------------------------------------------------------------
// Globals, set every frame by ToonRendererFeature (not per material, so they
// stay out of the UnityPerMaterial CBUFFER and keep SRP Batcher compatibility).
// ---------------------------------------------------------------------------
TEXTURE2D(_StitchTex);
SAMPLER(sampler_StitchTex);

float4 _ToonShadowTint;            // rgb multiplier applied to shadowed areas
float  _ToonBandSoftness;          // half-width of the lit/shadow transition
float  _StitchScale;               // stitch repeats per world unit
float4 _StitchColor;               // rgb = stitch ink, a = strength
float  _StitchTriplanarSharpness;  // exponent on triplanar blend weights

// Per material. Textures live outside the CBUFFER (SRP Batcher requirement).
TEXTURE2D(_ToonPalette);
TEXTURE2D(_ToonDetailMap);          // 8x8 R8, palette layout: bitmask of slices allowed per entry
TEXTURE2D_ARRAY(_ToonDetailArray);  // grayscale decal masks (R), one per slice
SAMPLER(sampler_ToonDetailArray);

CBUFFER_START(UnityPerMaterial)
    float  _StitchSize;            // stitch sprite size multiplier (divides _StitchScale)
    float  _EmissionIntensity;
    float  _UseEmissionColor;
    float4 _EmissionColor;
    float  _DetailFrequency;       // chance a hash cell spawns a decal
    float  _DetailScaleMin;        // world size of a hash cell at scale level 0
    float  _DetailScaleMax;        // ... at scale level 7 (levels between are log-spaced)
    float  _DetailSeed;            // hashed with the cell so palettes decorrelate
    float4 _DetailColor;           // rgb = ink, a = strength
CBUFFER_END

// ---------------------------------------------------------------------------
// Palette: UV space is split into an 8x8 grid. Cell (0,0) in palette terms is
// the TOP-LEFT of UV space (u in [0,1/8), v in [7/8,1]).
// The palette texture is laid out identically, so its top-left pixel is the
// color for the top-left UV cell. Unity textures have v=1 at the top of the
// image, so sampling at the cell center gives the matching pixel directly.
// ---------------------------------------------------------------------------
int2 ToonPaletteCell(float2 uv)
{
    return (int2)clamp(floor(uv * 8.0), 0.0, 7.0); // x = column, y = row counted from the bottom
}

// 0 = top-left, row-major left->right, top->bottom.
int ToonPaletteIndex(float2 uv)
{
    int2 cell = ToonPaletteCell(uv);
    return (7 - cell.y) * 8 + cell.x;
}

half3 ToonPaletteColor(float2 uv)
{
    float2 paletteUV = ((float2)ToonPaletteCell(uv) + 0.5) / 8.0;
    return SAMPLE_TEXTURE2D_LOD(_ToonPalette, sampler_PointClamp, paletteUV, 0).rgb;
}

// ---------------------------------------------------------------------------
// World-space triplanar sample of the stitch mask (R channel).
// ---------------------------------------------------------------------------
half ToonStitchMask(float3 positionWS, float3 normalWS)
{
    float3 w = pow(abs(normalWS), _StitchTriplanarSharpness);
    w /= max(w.x + w.y + w.z, 1e-5);

    float3 p = positionWS * (_StitchScale / max(_StitchSize, 1e-3));
    half x = SAMPLE_TEXTURE2D(_StitchTex, sampler_StitchTex, p.zy).r;
    half y = SAMPLE_TEXTURE2D(_StitchTex, sampler_StitchTex, p.xz).r;
    half z = SAMPLE_TEXTURE2D(_StitchTex, sampler_StitchTex, p.xy).r;
    return x * w.x + y * w.y + z * w.z;
}

// ---------------------------------------------------------------------------
// Detail decals: world space is hashed (per dominant-axis plane) into hidden
// cells. Each cell spawns at most one decal, with random presence
// (_DetailFrequency), slice, rotation, size and centre anywhere in the cell.
// Decals reach up to one cell past their own and may overlap (combined with max),
// so each pixel checks the 3x3 neighbourhood. _ToonDetailMap holds one byte per
// palette entry: bits 0-4 = allowed slices (a decal picks uniformly among those,
// so density doesn't depend on how many an entry allows), bits 5-7 = scale level,
// which sets the cell size log-spaced between _DetailScaleMin and _DetailScaleMax.
// Each level hashes separately, so entries on different levels don't line up.
// ---------------------------------------------------------------------------
uint4 ToonPcg4d(uint4 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
    v ^= v >> 16u;
    v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
    return v;
}

float4 ToonHashToUnit(uint4 h)
{
    return float4(h >> 8u) * (1.0 / 16777216.0); // [0, 1)
}

half ToonDetailMask(float3 positionWS, float3 normalWS, float2 uv)
{
    float2 paletteUV = ((float2)ToonPaletteCell(uv) + 0.5) / 8.0;
    uint packed = (uint)round(SAMPLE_TEXTURE2D_LOD(_ToonDetailMap, sampler_PointClamp, paletteUV, 0).r * 255.0);
    uint mask = packed & 31u;
    uint level = packed >> 5u;
    if (mask == 0u) return 0.0h;
    uint maskCount = countbits(mask);

    // Derivatives come from the continuous world position (not the per-cell UV),
    // so mips stay correct across cell borders.
    float3 dx = ddx(positionWS);
    float3 dy = ddy(positionWS);

    // Dominant axis projection. face (0-5) also encodes the sign, so opposite
    // faces of a wall don't mirror each other's decals.
    float3 a = abs(normalWS);
    float2 p, dpdx, dpdy;
    uint face;
    if (a.x >= a.y && a.x >= a.z) { p = positionWS.zy; dpdx = dx.zy; dpdy = dy.zy; face = normalWS.x < 0.0 ? 1u : 0u; }
    else if (a.y >= a.z)          { p = positionWS.xz; dpdx = dx.xz; dpdy = dy.xz; face = normalWS.y < 0.0 ? 3u : 2u; }
    else                          { p = positionWS.xy; dpdx = dx.xy; dpdy = dy.xy; face = normalWS.z < 0.0 ? 5u : 4u; }

    // Must match ToonPaletteBaker.DetailCellSize.
    float scaleMin = max(_DetailScaleMin, 1e-3);
    float cellSize = scaleMin * exp2(log2(max(_DetailScaleMax, scaleMin) / scaleMin) * (level / 7.0));
    float invScale = 1.0 / cellSize;
    uint plane = face + 6u * level; // separate hash per face and level
    p *= invScale; dpdx *= invScale; dpdy *= invScale;

    float2 cell = floor(p);
    half m = 0.0h;

    [unroll]
    for (int oy = -1; oy <= 1; oy++)
    {
        [unroll]
        for (int ox = -1; ox <= 1; ox++)
        {
            float2 nc = cell + float2(ox, oy);
            uint4 h = ToonPcg4d(uint4(asuint((int2)nc), plane, asuint(_DetailSeed)));
            float4 r0 = ToonHashToUnit(h);              // presence, slice, rotation, size
            float4 r1 = ToonHashToUnit(ToonPcg4d(h));   // centre x, centre y

            if (r0.x >= _DetailFrequency) continue;

            // Side length in cell units. Any rotation fits in a circle of radius
            // side * sqrt(2)/2 <= 1 cell, so only the 3x3 neighbourhood can reach p.
            float side = lerp(0.6, 1.0, r0.w) * 1.41421356;
            float radius = side * 0.70710678;
            float2 d = p - (nc + r1.xy);
            if (dot(d, d) > radius * radius) continue;

            float s, c;
            sincos(r0.z * TWO_PI, s, c);
            float2x2 rot = float2x2(c, -s, s, c);
            float invSide = 1.0 / side;

            float2 decalUV = mul(rot, d) * invSide + 0.5;
            if (any(decalUV < 0.0) || any(decalUV > 1.0)) continue;

            // k-th set bit of mask = slice.
            uint k = min((uint)(r0.y * maskCount), maskCount - 1u);
            uint slice = 0u;
            [unroll]
            for (uint i = 0u; i < 5u; i++)
            {
                if ((mask >> i) & 1u)
                {
                    if (k == 0u) slice = i;
                    k--; // wraps past 0, so no later bit matches
                }
            }

            m = max(m, SAMPLE_TEXTURE2D_ARRAY_GRAD(_ToonDetailArray, sampler_ToonDetailArray, decalUV, slice,
                mul(rot, dpdx) * invSide, mul(rot, dpdy) * invSide).r);
        }
    }
    return m;
}

#endif
