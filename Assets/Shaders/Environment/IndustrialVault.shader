Shader "TopGun/Underground/IndustrialVault"
{
    Properties
    {
        _Surface ("Surface (-1 uses mesh data)", Float) = -1
        _RockMap ("Rock and surface wear", 2D) = "white" {}
        [HDR] _WorkLight ("Work lights", Color) = (5,1.25,0.18,1)
        _Haze ("Dust", Color) = (0.27,0.33,0.38,1)
        _Visibility ("Visibility (m)", Float) = 940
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
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_RockMap);
            SAMPLER(sampler_RockMap);

            CBUFFER_START(UnityPerMaterial)
                float _Surface;
                float _Visibility;
                half4 _WorkLight;
                half4 _Haze;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                nointerpolation float surface : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.surface = _Surface < 0 ? input.uv.x : _Surface;
                return output;
            }

            // パネルと窓の配置はワールド座標で揃える
            float Hash(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Band(float x, float halfWidth)
            {
                float aa = max(fwidth(x), 0.001);
                return 1 - smoothstep(halfWidth - aa, halfWidth + aa, abs(frac(x + 0.5) - 0.5));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                half3 n = normalize(input.normalWS);
                float3 v = _WorldSpaceCameraPos - p;
                float distanceToEye = length(v);
                v /= max(distanceToEye, 0.001);
                float2 uv = abs(n.y) > 0.65 ? p.xz : float2(abs(n.x) > 0.65 ? p.z : p.x, p.y);
                float surface = input.surface;
                float grit = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uv / 23).r;
                float2 panel = uv / float2(6, 3);
                float weld = max(Band(panel.x, 0.009), Band(panel.y, 0.017));
                float random = Hash(floor(panel));
                half3 paint = half3(0.105, 0.138, 0.17);
                half3 emission = 0;
                float amber = 0;

                if (surface < 0.5)
                {
                    // 厚い岩盤。天井と外壁の継ぎ目は支柱の陰に隠す
                    paint = half3(0.064, 0.073, 0.09) * (0.28 + grit * 3);
                    weld = 0;
                }
                else if (surface < 1.5)
                {
                    // 組立棟の金属外壁、窓列、波板のリブ
                    if (abs(n.y) < 0.5)
                    {
                        float2 bay = uv / float2(4, 12);
                        float2 window = abs(frac(bay) - 0.5);
                        float glass = (1 - smoothstep(0.35, 0.4, window.x))
                            * (1 - smoothstep(0.059, 0.07, window.y));
                        // 壁面位置を整数に丸めて補間誤差による点灯のちらつきを防ぐ
                        float occupied = Hash(floor(bay) + round(dot(p.xz, n.xz)));
                        float rib = Band(uv.x / 1.6, 0.08);
                        paint *= (1 - 0.35 * rib) * (1 - 0.7 * glass);
                        paint *= 1 - 0.42 * Band(bay.y - 0.5, 0.108);
                        emission = glass * step(0.46, occupied)
                            * lerp(half3(0.35, 0.54, 0.64), _WorkLight.rgb * 0.37, step(0.68, occupied));
                        amber = 0.045 * exp(-window.y * 9);
                    }
                }
                else if (surface < 2.5)
                {
                    paint = half3(0.043, 0.059, 0.078);
                }
                else if (surface < 3.5)
                {
                    paint = half3(0.31, 0.36, 0.38);
                }
                else if (surface < 4.5)
                {
                    paint = half3(0.68, 0.167, 0.032);
                }
                else if (surface < 5.5)
                {
                    float stripes = step(0.49, frac((uv.x + uv.y * 0.72) / 3.4));
                    paint = lerp(half3(0.025, 0.025, 0.029), half3(0.95, 0.41, 0.034), stripes);
                }
                else if (surface < 6.5)
                {
                    emission = _WorkLight.rgb;
                }
                else if (surface < 7.5)
                {
                    emission = half3(0.88, 1.62, 2.05);
                }
                else if (surface < 8.5)
                {
                    paint = half3(0.07, 0.094, 0.125);
                    paint *= 1 - 0.38 * Band(uv.x / 10, 0.038);
                }
                else if (surface < 9.5)
                {
                    paint = half3(0.36, 0.4, 0.4);
                    paint *= 1 - 0.4 * Band(uv.y / 0.7, 0.09);
                }
                else
                {
                    emission = half3(3.9, 0.042, 0.009);
                }

                float facing = saturate(dot(n, normalize(float3(-0.55, 0.78, -0.32))));
                float rim = pow(1 - saturate(dot(n, v)), 4);
                float shine = pow(saturate(dot(n, normalize(v + float3(-0.6, 0.78, 0.25)))), 24);
                float ao = lerp(0.48, 1, smoothstep(10, 45, p.y));
                float patina = (0.81 + 0.29 * random + 0.6 * grit) * (1 - 0.48 * weld);
                half3 color = paint * patina * (half3(0.26, 0.34, 0.46) + facing * 0.78) * ao;
                color += (0.036 * rim + 0.095 * shine) * half3(0.75, 0.87, 1);
                // 作業灯のある階と桁下だけに暖色の照り返しを足す
                float lampLevel = abs(frac((p.y - 16) / 30 + 0.5) - 0.5);
                float pools = pow(saturate(1 - lampLevel * 3.8), 3)
                    * (0.56 + 0.44 * cos((p.x + p.z) * 0.19));
                amber += pools * 0.078 + 0.05 * exp(-abs(p.y - 151) * 0.083);
                float3 local = float3(p.x, p.y, p.z - 11200);
                float laneX = lerp(84, -145, smoothstep(1040, 1630, local.z));
                laneX = lerp(laneX, 92, smoothstep(2220, 2850, local.z));
                float approach = smoothstep(2280, 2700, local.z);
                float laneDistance = abs(local.x - laneX);
                float span = lerp(74, 38, approach);
                float offset = abs(laneDistance - span);
                float crossLight = pow(0.5 + 0.5 * cos(local.z * 0.077), 3);
                float reflection = exp2(-offset * 0.055) * (0.24 + 0.76 * crossLight);
                float litFloor = saturate(n.y) * reflection * (0.35 + 0.65 * grit);
                amber += litFloor * 0.62 + 0.037 * reflection;
                color += half3(1, 0.26, 0.045) * amber + emission;
                float transmission = exp2(-1.75 * distanceToEye / max(1, _Visibility));
                half3 haze = _Haze.rgb * (0.51 + 0.53 * saturate(p.y / 145));
                haze += half3(0.13, 0.054, 0.018) * exp2(-abs(p.y - 44) * 0.026);
                return half4(lerp(haze, color, transmission), 1);
            }
            ENDHLSL
        }
    }
}
