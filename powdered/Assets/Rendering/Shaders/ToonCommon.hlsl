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

CBUFFER_START(UnityPerMaterial)
    float  _StitchSize;            // stitch sprite size multiplier (divides _StitchScale)
    float  _EmissionIntensity;
    float  _UseEmissionColor;
    float4 _EmissionColor;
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

#endif
