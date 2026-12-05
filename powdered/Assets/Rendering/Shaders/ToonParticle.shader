// Particle shader for the powdered render extension, drawn by VfxSystem with
// Graphics.RenderMeshInstanced.
//  - Unlit: color = _BaseMap * tint * (1 + emission). Alpha-clipped, opaque queue.
//  - _BaseMap is point sampled. For palette meshes, assign the baked 8x8 palette
//    texture: a point sample anywhere in a UV cell returns that cell's color, same
//    as ToonPaletteColor.
//  - Flipbook: _FlipbookGrid = (columns, rows); frame 0 is the top-left cell,
//    row-major. 1x1 = single sprite / mesh texture.
//  - Per-instance (instancing buffer, set by VfxSystem): _Emission, _Tint, _Frame.
//  - Writes depth, normals and ToonID (with the same clip), so the outline pass
//    follows the cutout. Particles with emission > 0 are flagged emissive (no lines).
//  - Does not include ToonCommon.hlsl: that file declares the Toon material's
//    UnityPerMaterial CBUFFER, which would clash with this one.
Shader "Powdered/ToonParticle"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Texture", 2D) = "white" {}
        _FlipbookGrid("Flipbook Grid (cols, rows)", Vector) = (1, 1, 0, 0)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _ToonId("Toon ID (outline pass)", Range(0, 254)) = 254
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"

        TEXTURE2D(_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _FlipbookGrid;
            float  _Cutoff;
            float  _ToonId;
        CBUFFER_END

        UNITY_INSTANCING_BUFFER_START(ParticleProps)
            UNITY_DEFINE_INSTANCED_PROP(float,  _Emission)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
            UNITY_DEFINE_INSTANCED_PROP(float,  _Frame)
        UNITY_INSTANCING_BUFFER_END(ParticleProps)

        struct ParticleAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Per-instance values are resolved in the vertex stage and passed down,
        // so fragment stages need no instance ID.
        struct ParticleVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv         : TEXCOORD0;
            half4  tint       : TEXCOORD1;
            half   emission   : TEXCOORD2;
            float3 normalWS   : TEXCOORD3;
            half   fogFactor  : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        ParticleVaryings ParticleVert(ParticleAttributes input)
        {
            ParticleVaryings output = (ParticleVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fogFactor = ComputeFogFactor(output.positionCS.z);

            float2 grid = max(_FlipbookGrid.xy, 1.0);
            float frame = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Frame);
            float col = fmod(frame, grid.x);
            float row = grid.y - 1.0 - floor(frame / grid.x); // frame 0 = top row
            output.uv = (input.uv + float2(col, row)) / grid;

            output.tint = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Tint);
            output.emission = UNITY_ACCESS_INSTANCED_PROP(ParticleProps, _Emission);
            return output;
        }

        half4 SampleParticle(ParticleVaryings input)
        {
            half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_PointClamp, input.uv) * input.tint;
            clip(color.a - _Cutoff);
            return color;
        }
        ENDHLSL

        Pass
        {
            Name "ToonParticleForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ParticleVert
            #pragma fragment ForwardFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 ForwardFrag(ParticleVaryings input) : SV_Target
            {
                half4 color = SampleParticle(input);
                half3 rgb = color.rgb * (1.0h + input.emission);
                return half4(MixFog(rgb, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ParticleVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            half DepthFrag(ParticleVaryings input) : SV_Target
            {
                SampleParticle(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ParticleVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            half4 DepthNormalsFrag(ParticleVaryings input) : SV_Target
            {
                SampleParticle(input);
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

        // Same layout as Toon.shader's ToonID pass:
        //   R = (_ToonId + 1) / 255, G = 1 while this particle's emission > 0
        Pass
        {
            Name "ToonID"
            Tags { "LightMode" = "ToonID" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ParticleVert
            #pragma fragment IdFrag
            #pragma multi_compile_instancing

            half4 IdFrag(ParticleVaryings input) : SV_Target
            {
                SampleParticle(input);
                half id = (_ToonId + 1.0) / 255.0;
                half emissive = input.emission > 0.0h ? 1.0h : 0.0h;
                return half4(id, emissive, 0.0, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
