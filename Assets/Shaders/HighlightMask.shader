// Writes world normals and camera distance of highlighted objects for the outline feature, empty pixels stay clear
Shader "Hedgewitch/Highlight Mask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Mask"
            ZWrite Off
            ZTest LEqual
            Cull Back

            // Nudged forward so it matches the depth the object already wrote
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float depth : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.depth = -TransformWorldToView(world).z;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(normalize(input.normalWS) * 0.5 + 0.5, max(input.depth, 0.001));
            }
            ENDHLSL
        }
    }
}
