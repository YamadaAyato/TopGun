Shader "TopGun/Alpine/Mountain"
{
    Properties
    {
        _RockMap ("Rock", 2D) = "white" {}
        _SnowMap ("Snow", 2D) = "white" {}
        _RockScale ("Rock size in meters", Float) = 9
        _SnowScale ("Snow size in meters", Float) = 16
        _SnowSlope ("Snow slope threshold", Range(0,1)) = 0.65
        [HideInInspector] _BaseMap ("Base", 2D) = "white" {}
        [HideInInspector] _BaseColor ("Color", Color) = (1,1,1,1)
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
            TEXTURE2D(_SnowMap); SAMPLER(sampler_SnowMap);
            CBUFFER_START(UnityPerMaterial)
                float _RockScale, _SnowScale, _SnowSlope;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half fog:TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(p.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 weights = pow(abs(n), 4);
                weights /= max(dot(weights, half3(1,1,1)), 0.001);
                float3 p = input.positionWS / max(_RockScale, 0.1);
                // 崖面でも岩模様を縦に引き伸ばさないよう、三方向から投影する。
                half3 rock = SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,p.yz).rgb * weights.x
                    + SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,p.xz).rgb * weights.y
                    + SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,p.xy).rgb * weights.z;
                half3 snow = SAMPLE_TEXTURE2D(_SnowMap,sampler_SnowMap,input.positionWS.xz/max(_SnowScale,0.1)).rgb;
                float patch = sin(input.positionWS.x*0.065+sin(input.positionWS.z*0.033))*sin(input.positionWS.z*0.047);
                half cover = smoothstep(_SnowSlope-0.12,_SnowSlope+0.12,n.y+patch*0.13);
                half3 color = lerp(rock,snow,cover);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 light = SampleSH(n)+sun.color*saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                return half4(MixFog(color*light,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
