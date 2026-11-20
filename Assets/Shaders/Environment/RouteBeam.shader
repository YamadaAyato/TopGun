Shader "TopGun/Effects/RouteBeam"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half edge = saturate(1.0h - abs(input.uv.y * 2.0h - 1.0h));
                half topFade = 1.0h - smoothstep(0.3h, 1.0h, input.uv.x);
                half softEdge = smoothstep(0.0h, 1.0h, edge);
                half3 tint = lerp(input.color.rgb, half3(1.0h, 1.0h, 1.0h), softEdge * 0.15h);
                return half4(tint, input.color.a * softEdge * topFade);
            }
            ENDHLSL
        }
    }
}
