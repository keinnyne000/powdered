// Full-screen hand-drawn outline pass. Driven by ToonOutlinePass (Blitter).
// Edges come from three sources, all sampled with a wobbled, varying-width
// 3x3 Sobel kernel:
//   - depth   (_CameraDepthTexture, relative to distance, damped at grazing angles)
//   - normals (_CameraNormalsTexture, faded out with distance via _FadeStart/_FadeEnd)
//   - palette ID (_ToonIdTexture.r, written by the ToonID pass)
// Emissive pixels (_ToonIdTexture.g) never receive lines; their neighbors still
// see them as a depth/ID discontinuity, so non-emissive silhouettes keep their line.
//
// Hand-drawn texture contract (swappable):
//   R  = stroke grain / pressure (opacity and width variation)
//   GB = wobble vector, 0.5 = no offset
Shader "Hidden/Powdered/ToonOutline"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ToonOutline"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_ToonIdTexture);
            TEXTURE2D(_HandDrawnTex);
            float4 _HandDrawnTex_TexelSize;

            float4 _InkColor;
            float  _OutlineWidthPx;
            float  _WidthMinMul;
            float  _WobblePx;
            float  _HDScale;
            float  _BoilFps;
            float  _GrainStrength;
            float  _DepthThreshold;
            float  _NormalThreshold;
            float  _DepthEdges;
            float  _NormalEdges;
            float  _IdEdges;
            float  _FadeStart;
            float  _FadeEnd;

            float2 Hash2(float n)
            {
                return frac(sin(float2(n * 12.9898, n * 78.233)) * 43758.5453);
            }

            static const float2 kOffsets[8] =
            {
                float2(-1, -1), float2(0, -1), float2(1, -1),
                float2(-1,  0),                float2(1,  0),
                float2(-1,  1), float2(0,  1), float2(1,  1)
            };
            static const float kSobelX[8] = { -1, 0, 1, -2, 2, -1, 0, 1 };
            static const float kSobelY[8] = { -1, -2, -1, 0, 0, 1, 2, 1 };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).rgb;

                float2 screenPx = _ScaledScreenParams.xy;
                float2 invPx = 1.0 / screenPx;

                // Hand-drawn texture, tiled in screen pixels, jumping at _BoilFps.
                float2 boil = _BoilFps > 0.0 ? Hash2(floor(_Time.y * _BoilFps) + 1.0) : float2(0, 0);
                float2 hdUV = uv * screenPx / (_HandDrawnTex_TexelSize.zw * max(_HDScale, 1e-3)) + boil;
                half4 hd = SAMPLE_TEXTURE2D(_HandDrawnTex, sampler_LinearRepeat, hdUV);
                half hdWidth = SAMPLE_TEXTURE2D(_HandDrawnTex, sampler_LinearRepeat, hdUV * 0.37 + 0.531).r;

                float2 uvW = uv + (hd.gb * 2.0 - 1.0) * _WobblePx * invPx;
                float widthPx = _OutlineWidthPx * lerp(_WidthMinMul, 1.0, hdWidth);
                float2 stepUV = widthPx * invPx;

                // Center
                half2 idC = SAMPLE_TEXTURE2D_X(_ToonIdTexture, sampler_PointClamp, uvW).rg;
                if (idC.g > 0.5)
                    return half4(scene, 1.0); // emissive: no lines on its own pixels

                float rawC = SampleSceneDepth(uvW);
                float depthC = LinearEyeDepth(rawC, _ZBufferParams);
                float3 nC = SampleSceneNormals(uvW);

                float  dGx = 0, dGy = 0;
                float3 nGx = 0, nGy = 0;
                float  idEdge = 0;
                float  minDepth = depthC;

                [unroll] for (int k = 0; k < 8; k++)
                {
                    float2 suv = uvW + kOffsets[k] * stepUV;
                    float d = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    float3 n = SampleSceneNormals(suv);
                    half id = SAMPLE_TEXTURE2D_X(_ToonIdTexture, sampler_PointClamp, suv).r;

                    dGx += kSobelX[k] * d;  dGy += kSobelY[k] * d;
                    nGx += kSobelX[k] * n;  nGy += kSobelY[k] * n;
                    idEdge = max(idEdge, abs(id - idC.r) > (0.5 / 255.0) ? 1.0 : 0.0);
                    minDepth = min(minDepth, d);
                }

                // Depth: relative to distance, threshold raised at grazing angles.
                float3 positionWS = ComputeWorldSpacePosition(uvW, rawC, UNITY_MATRIX_I_VP);
                float3 viewDir = normalize(_WorldSpaceCameraPos - positionWS);
                float grazing = 1.0 / max(saturate(dot(nC, viewDir)), 0.1);
                float depthMag = sqrt(dGx * dGx + dGy * dGy) / max(depthC, 1e-4);
                float depthThr = _DepthThreshold * grazing;
                float depthEdge = smoothstep(depthThr, depthThr * 2.0, depthMag);

                // Normals
                float normalMag = sqrt(dot(nGx, nGx) + dot(nGy, nGy));
                float normalEdge = smoothstep(_NormalThreshold, _NormalThreshold * 2.0, normalMag);

                // Distance fade applies to normal (interior) edges only, to curb crowding;
                // depth silhouettes and palette-ID boundaries draw at every distance.
                float fade = 1.0 - smoothstep(_FadeStart, max(_FadeEnd, _FadeStart + 1e-3), minDepth);
                float edge = max(max(depthEdge * _DepthEdges, normalEdge * _NormalEdges * fade), idEdge * _IdEdges);

                half grain = lerp(1.0 - _GrainStrength, 1.0, hd.r);
                half a = saturate(edge) * grain * _InkColor.a;

                return half4(lerp(scene, _InkColor.rgb, a), 1.0);
            }
            ENDHLSL
        }
    }
}
