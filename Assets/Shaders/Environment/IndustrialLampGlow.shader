Shader "TopGun/Underground/LampGlow"
{
    Properties
    {
        [HDR] _Tint ("Dust glow", Color) = (0.82,0.2,0.025,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 halo : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half intensity : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 center = TransformObjectToWorld(input.positionOS.xyz);
                float3 position = TransformWorldToView(center);
                // 視点に正対させ、発光部に近づいたときは光のにじみを弱める
                output.intensity = input.halo.w * smoothstep(0, 16, -position.z) * exp2(position.z / 470);
                position.xy += input.halo.xy * input.halo.z;
                position.z += 0.45;
                output.positionCS = mul(UNITY_MATRIX_P, float4(position, 1));
                output.uv = input.halo.xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv);
                float falloff = exp2(-radius * 6) * saturate(1 - radius * radius);
                float streak = exp2(-abs(input.uv.y) * 62 - abs(input.uv.x) * 4);
                return half4(_Tint.rgb * input.intensity * (falloff + streak * 0.34), 0);
            }
            ENDHLSL
        }
    }
}
