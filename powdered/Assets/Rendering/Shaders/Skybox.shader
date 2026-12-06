// Flat skybox for the powdered render extension.
//  - The whole sky (above and below the horizon) is a single _SkyColor.
//  - Writes no depth/normals/ToonID, so the outline pass sees nothing here; the sun
//    is a separate mesh (see SkySystem) so that it gets outlined.
// Assigned via Lighting > Environment > Skybox Material (Resources/Skybox.mat).
Shader "Powdered/Skybox"
{
    Properties
    {
        _SkyColor("Sky Color", Color) = (0.47, 0.67, 0.71, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "Queue" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyColor;
            CBUFFER_END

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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_SkyColor.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
