// Toon shader for the powdered render extension.
//  - Albedo comes from the material's 8x8 palette (_ToonPalette, baked by
//    ToonPaletteBaker from a ToonPaletteData asset), indexed by the
//    8x8 UV cell the mesh's UVs fall in (top-left cell = palette top-left pixel).
//  - Main light terminator + shadow map are banded and stitched (see ToonLighting.hlsl);
//    _StitchSize scales this material's stitch sprites.
//  - Optional detail decals (_TOON_DETAIL): grayscale masks from _ToonDetailArray,
//    scattered by a world-space hash (decals may overlap), filtered per palette
//    entry by _ToonDetailMap (5 slice bits + 3 scale-level bits), and lerped
//    into albedo with _DetailColor.
//  - Emissive materials render unshaded at HDR intensity and are flagged in the
//    ToonID buffer so the outline pass draws no lines on them.
// Global look parameters (shadow tint, stitch texture, ...) are set by ToonRendererFeature.
Shader "Powdered/Toon"
{
    Properties
    {
        [HideInInspector][NoScaleOffset] _ToonPalette("Palette", 2D) = "white" {}
        _StitchSize("Stitch Size", Float) = 1
        [Toggle(_TOON_EMISSIVE)] _Emissive("Emissive", Float) = 0
        _EmissionIntensity("Emission Intensity", Float) = 3
        [Toggle] _UseEmissionColor("Use Emission Color Override", Float) = 0
        [HDR] _EmissionColor("Emission Color Override", Color) = (1, 1, 1, 1)
        [HideInInspector][NoScaleOffset] _ToonDetailArray("Detail Masks", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _ToonDetailMap("Detail Map", 2D) = "black" {}
        [Toggle(_TOON_DETAIL)] _Detail("Detail", Float) = 0
        _DetailFrequency("Detail Frequency", Range(0, 1)) = 0.3
        _DetailScaleMin("Detail Scale Min (level 0)", Float) = 0.5
        _DetailScaleMax("Detail Scale Max (level 7)", Float) = 4
        _DetailColor("Detail Color (A = Strength)", Color) = (0, 0, 0, 0.5)
        _DetailSeed("Detail Seed", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToonForwardVert
            #pragma fragment ToonForwardFrag

            #pragma shader_feature_local _TOON_EMISSIVE
            #pragma shader_feature_local_fragment _TOON_DETAIL

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "ToonLighting.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "ToonCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "ToonCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "ToonCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }

        // Writes the palette index and emissive flag for the outline pass.
        // Drawn by ToonIdPass (LightMode "ToonID") into an RG8 target:
        //   R = (paletteIndex + 1) / 255   (0 = no toon surface / sky)
        //   G = 1 if emissive
        Pass
        {
            Name "ToonID"
            Tags { "LightMode" = "ToonID" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex IdVert
            #pragma fragment IdFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _TOON_EMISSIVE

            #include "ToonCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings IdVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 IdFrag(Varyings input) : SV_Target
            {
                half id = (ToonPaletteIndex(input.uv) + 1) / 255.0;
            #if defined(_TOON_EMISSIVE)
                half emissive = 1.0;
            #else
                half emissive = 0.0;
            #endif
                return half4(id, emissive, 0.0, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
