Shader "TopGun/Just Evade Peripheral Blur"
{
    Properties
    {
        _ClearRadius ("Clear Center Radius", Range(0, 1)) = 0.35
        _FullBlurRadius ("Full Blur Radius", Range(0.1, 1.4)) = 0.72
        _BlurRadius ("Sample Radius at 1080p", Range(0, 32)) = 24
        _EvadeColorFilter ("Just Evade Color", Color) = (0.78, 0.87, 0.99, 1)
        _EvadeColorStrength ("Just Evade Color Strength", Range(0, 1)) = 0.65
        _LowHealthThreshold ("Low Health Threshold (%)", Range(0, 100)) = 30
        _LowHealthColor ("Low Health Color", Color) = (0.40784314, 0, 0.05882353, 1)
        _LowHealthColorStrength ("Low Health Color Strength", Range(0, 1)) = 0.35
        [HideInInspector] _Strength ("Strength", Range(0, 1)) = 0
        [HideInInspector] _LowHealthActive ("Low Health Active", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "PeripheralBlur"
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ClearRadius;
                float _FullBlurRadius;
                float _BlurRadius;
                float _Strength;
                float _EvadeColorStrength;
                float _LowHealthColorStrength;
                float _LowHealthActive;
                float4 _EvadeColorFilter;
                float4 _LowHealthColor;
            CBUFFER_END

            half4 ReadColor(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
            }

            half3 SampleRing(float2 uv, float2 radius)
            {
                float2 dx = float2(radius.x, 0.0);
                float2 dy = float2(0.0, radius.y);
                float2 diagonal = radius * 0.707107;
                float2 reflected = float2(-diagonal.x, diagonal.y);

                return ReadColor(uv + dx).rgb + ReadColor(uv - dx).rgb
                    + ReadColor(uv + dy).rgb + ReadColor(uv - dy).rgb
                    + ReadColor(uv + diagonal).rgb + ReadColor(uv - diagonal).rgb
                    + ReadColor(uv + reflected).rgb + ReadColor(uv - reflected).rgb;
            }

            half3 ApplyFlightColor(half3 color)
            {
                // 低HP中は色を固定し、ジャスト回避で変えるのは周辺ぼかしだけにする
                if (_LowHealthActive > 0.0)
                    return lerp(color, _LowHealthColor.rgb, _LowHealthColorStrength);

                half3 evadeFilter = lerp(half3(1.0, 1.0, 1.0), _EvadeColorFilter.rgb, _Strength * _EvadeColorStrength);
                return color * evadeFilter;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 center = ReadColor(uv);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float distanceFromCenter = length(screenUV * 2.0 - 1.0);
                float fullBlurRadius = max(_FullBlurRadius, _ClearRadius + 0.001);
                float blur = smoothstep(_ClearRadius, fullBlurRadius, distanceFromCenter) * _Strength;

                // 中央の輪郭は鮮明に残し、色の変化は画面全体にかける
                if (blur <= 0.0)
                    return half4(ApplyFlightColor(center.rgb), center.a);

                float2 pixelAspect = float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1.0);
                float2 offset = pixelAspect * (_BlurRadius / 1080.0);
                half3 inner = SampleRing(uv, offset * 0.42);
                half3 outer = SampleRing(uv, offset);
                // 近い位置からもサンプリングし、遠い位置の輪郭だけが二重に出るのを抑える
                half3 filtered = (4.0 * center.rgb + 2.0 * inner + outer) / 28.0;
                return half4(ApplyFlightColor(lerp(center.rgb, filtered, blur)), center.a);
            }
            ENDHLSL
        }
    }
}
