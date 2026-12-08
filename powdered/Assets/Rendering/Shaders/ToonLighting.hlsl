#ifndef TOON_LIGHTING_INCLUDED
#define TOON_LIGHTING_INCLUDED

#include "ToonCommon.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct ToonAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ToonVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float3 normalWS   : TEXCOORD2;
    half   fogFactor  : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

ToonVaryings ToonForwardVert(ToonAttributes input)
{
    ToonVaryings output = (ToonVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
    output.positionCS = pos.positionCS;
    output.positionWS = pos.positionWS;
    output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
    output.uv         = input.uv;
    output.fogFactor  = ComputeFogFactor(pos.positionCS.z);
    return output;
}

// Two-band lighting for a single light: lit or not, no gradient.
half ToonBand(half NdotL, half shadowAttenuation, half softness)
{
    half selfLit = smoothstep(-softness, softness, NdotL);
    half shadowSoft = max(softness * 5.0h, 0.05h); // soft-shadow PCF just anti-aliases the band edge
    half castLit = smoothstep(0.5h - shadowSoft, 0.5h + shadowSoft, shadowAttenuation);
    return min(selfLit, castLit);
}

half3 ToonAdditionalLight(Light light, float3 normalWS, half3 albedo, half softness)
{
    half band = ToonBand(dot(normalWS, light.direction), light.shadowAttenuation, softness);
    // Distance falloff stays continuous so lights keep their range; only the
    // terminator and shadow edge are banded.
    return albedo * light.color * (light.distanceAttenuation * band);
}

half4 ToonForwardFrag(ToonVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half3 albedo = ToonPaletteColor(input.uv);

#if defined(_TOON_EMISSIVE)
    // Emissive surfaces are unshaded: no bands, no stitches. Intensity > 1
    // pushes them past the bloom threshold.
    half3 emission = _UseEmissionColor > 0.5 ? _EmissionColor.rgb : albedo;
    half3 emissive = emission * _EmissionIntensity;
    return half4(MixFog(emissive, input.fogFactor), 1.0h);
#else
    float3 normalWS = normalize(input.normalWS);

    #if defined(_TOON_DETAIL)
        // Applied to albedo so decals receive the same banded lighting as the surface.
        half detail = ToonDetailMask(input.positionWS, normalWS, input.uv);
        albedo = lerp(albedo, _DetailColor.rgb, saturate(detail * _DetailColor.a));
    #endif

    // LIGHT_LOOP_BEGIN (cluster/Forward+) expects a variable named inputData.
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.positionCS = input.positionCS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        inputData.shadowCoord = float4(inputData.normalizedScreenSpaceUV, 0.0, 1.0);
    #else
        inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #endif

    half4 shadowMask = half4(1, 1, 1, 1);
    half softness = max(_ToonBandSoftness, 1e-4);

    // Main light: self shadow (terminator) and shadow map are both banded,
    // and both receive the stitch pattern.
    Light mainLight = GetMainLight(inputData.shadowCoord, input.positionWS, shadowMask);
    half lit = ToonBand(dot(normalWS, mainLight.direction), mainLight.shadowAttenuation, softness);
    half shadow = 1.0h - lit;

    half3 color = albedo * lerp(_ToonShadowTint.rgb, 1.0h, lit) * mainLight.color * mainLight.distanceAttenuation;
    color += albedo * SampleSH(normalWS);

    half stitch = ToonStitchMask(input.positionWS, normalWS);
    color = lerp(color, _StitchColor.rgb, saturate(stitch * shadow * _StitchColor.a));

    // Additional lights: banded, no stitches.
    #if defined(_ADDITIONAL_LIGHTS)
        uint pixelLightCount = GetAdditionalLightsCount();

        #if USE_CLUSTER_LIGHT_LOOP
        [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
        {
            Light dirLight = GetAdditionalLight(dirIndex, input.positionWS, shadowMask);
            color += ToonAdditionalLight(dirLight, normalWS, albedo, softness);
        }
        #endif

        LIGHT_LOOP_BEGIN(pixelLightCount)
            Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
            color += ToonAdditionalLight(light, normalWS, albedo, softness);
        LIGHT_LOOP_END
    #endif

    return half4(MixFog(color, input.fogFactor), 1.0h);
#endif
}

#endif
