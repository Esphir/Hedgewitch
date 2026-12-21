// Finds edges in the highlight mask with a Roberts cross on coverage, normals and depth like Roystan's outline shader and draws them pulsing over the screen
Shader "Hedgewitch/Highlight Outline"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Outline"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _OutlineColour;
            float4 _MaskTexel;
            float _Thickness;
            float _NormalThreshold;
            float _DepthThreshold;
            float _PulseSpeed;
            float _PulseAmount;

            float4 Mask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float low = floor(_Thickness * 0.5);
                float high = ceil(_Thickness * 0.5);

                // Four samples on the diagonals round this pixel
                float4 bottomLeft = Mask(uv - _MaskTexel.xy * low);
                float4 topRight = Mask(uv + _MaskTexel.xy * high);
                float4 bottomRight = Mask(uv + float2(_MaskTexel.x * high, -_MaskTexel.y * low));
                float4 topLeft = Mask(uv + float2(-_MaskTexel.x * low, _MaskTexel.y * high));

                float4 covered = step(0.0001, float4(bottomLeft.a, topRight.a, bottomRight.a, topLeft.a));
                float coverage = dot(covered, 1.0);

                // Silhouette where some samples hit the object and some miss it
                float silhouette = coverage > 0.5 && coverage < 3.5 ? 1.0 : 0.0;

                // Inside edges where faces bend sharply or the depth jumps
                float3 normalA = topRight.rgb - bottomLeft.rgb;
                float3 normalB = topLeft.rgb - bottomRight.rgb;
                float normalEdge = sqrt(dot(normalA, normalA) + dot(normalB, normalB)) * 2.0 > _NormalThreshold ? 1.0 : 0.0;
                float depthA = topRight.a - bottomLeft.a;
                float depthB = topLeft.a - bottomRight.a;
                float depthEdge = sqrt(depthA * depthA + depthB * depthB) > _DepthThreshold ? 1.0 : 0.0;
                float inside = coverage > 3.5 ? max(normalEdge, depthEdge) : 0.0;

                float edge = max(silhouette, inside);
                float pulse = 1.0 - _PulseAmount * (0.5 - 0.5 * sin(_Time.y * _PulseSpeed));
                return half4(_OutlineColour.rgb, edge * pulse * _OutlineColour.a);
            }
            ENDHLSL
        }
    }
}
