Shader "TopGun/Underground/AvenueWorkLight"
{
    Properties
    {
        [HDR] _DustColor ("Scattered light", Color) = (0.24,0.11,0.035,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Cull Front
            Blend One One
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DustColor;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                float3 ray = normalize(input.positionWS - eye);
                float3 origin = TransformWorldToObject(eye);
                float3 direction = TransformWorldToObjectDir(ray, false);

                // 照明の範囲だけを積分し、機体や配管より奥の光は深度で切る
                float3 extent = (0.5 + sign(direction) * origin) / max(abs(direction), 0.000001);
                float start = max(0, max(-extent.x, max(-extent.y, -extent.z)));
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float end = min(length(input.positionWS - eye),
                    sceneDepth / max(0.01, dot(ray, -UNITY_MATRIX_V[2].xyz)));
                float stepLength = max(0, end - start) / 8;
                float3 samplePosition = origin + (start + 0.5 * stepLength) * direction;
                half energy = 0;
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float t = saturate(samplePosition.z + 0.5);
                    float radius = 0.055 + t * 0.435;
                    float radial = saturate(1 - dot(samplePosition.xy, samplePosition.xy) / (radius * radius));
                    energy += radial * radial * (1 - t) * (1 - t);
                    samplePosition += direction * stepLength;
                }
                return half4(_DustColor.rgb * (energy * stepLength * 0.05 * exp2(-start / 380)), 0);
            }
            ENDHLSL
        }
    }
}
