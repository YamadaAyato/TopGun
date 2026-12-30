Shader "TopGun/Underground/ProcessAvenue"
{
    Properties
    {
        [Enum(Mesh,0,Facade,1,Pavement,2,Building,3,Deck,4,Lining,5,Rock,6)] _Finish ("Finish", Float) = 0
        [NoScaleOffset] _Weather ("Oxide / runs / pits / scuffs", 2D) = "gray" {}
        _Concrete ("Cast concrete", Color) = (0.54,0.56,0.56,1)
        _Steel ("Galvanized steel", Color) = (0.55,0.61,0.65,1)
        _Primer ("Primer", Color) = (0.72,0.29,0.08,1)
        _Wear ("Weathering", Range(0,1)) = 0.76
        [HDR] _Lamp ("Sodium lamp", Color) = (4,0.85,0.13,1)
        _Fog ("Air", Color) = (0.35,0.41,0.46,1)
        _Visibility ("Visibility (m)", Range(100,1500)) = 680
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Weather);
            SAMPLER(sampler_Weather);
            CBUFFER_START(UnityPerMaterial)
                float _Finish;
                half4 _Concrete, _Steel, _Primer, _Lamp, _Fog;
                half _Wear;
                float _Visibility;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                nointerpolation float kind : TEXCOORD2;
            };

            Varyings Vert(float4 vertex : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(vertex.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normal);
                // 複合メッシュの 8 はタンクの蓋や看板で、大通りの路面とは区別する
                output.kind = uv.x;
                if (_Finish == 1 || _Finish == 3)
                    output.kind = output.normalWS.y > 0.9 ? 12 : 1;
                if (_Finish == 2) output.kind = 11;
                if (_Finish == 4) output.kind = 13;
                if (_Finish == 5) output.kind = 14;
                if (_Finish == 6) output.kind = 0;
                return output;
            }

            float Hash(float2 id)
            {
                float3 p = frac(id.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // 遠くの目地が点滅しないようにピクセル幅に合わせて減衰させる
            float Stripe(float coord, float width)
            {
                float d = abs(frac(coord + 0.5) - 0.5);
                float aa = max(0.001, fwidth(coord) * 0.56);
                return (1 - smoothstep(width - aa, width + aa, d)) * saturate(width / aa + 0.1);
            }

            float Band(float distance, float radius)
            {
                float aa = max(0.015, fwidth(distance) * 0.55);
                return 1 - smoothstep(radius - aa, radius + aa, abs(distance));
            }

            // 建屋の大きな区画番号を、角を落としたステンシルで塗る
            float Numeral(float2 uv, int number)
            {
                float2 a = abs(uv);
                float outer = max(max(a.x - 3.6, a.y - 6.6), a.x + a.y - 9);
                float center = max(a.x - 1.83, a.y - 4.96);
                float shape = max(outer, -center);
                if (number == 1)
                    shape = min(max(abs(uv.x - 0.4) - 1, a.y - 6.6),
                        max(max(abs(uv.x + 1.2) - 1.5, abs(uv.y - 5) - 1.6), uv.y - uv.x * 0.72 - 6.5));
                if (number >= 2)
                {
                    float2 q = uv;
                    if (number == 5) q.x = -q.x;
                    float side = number == 3 ? 1 : sign(q.y);
                    float vertical = abs(q.x - 2.7 * side) - 0.95;
                    float bars = min(abs(q.y), abs(abs(q.y) - 5.74)) - 0.92;
                    shape = max(outer, min(vertical, bars));
                    if (number == 4)
                        shape = min(max(abs(q.x - 1.65) - 0.9, a.y - 6.6),
                            max(max(a.x - 3.6, -q.y - 2.5), min(q.y + 0.8, abs(q.x - q.y * 0.55 + 2.4) - 0.96)));
                }
                float edge = max(fwidth(uv.x), fwidth(uv.y)) * 0.6 + 0.015;
                return (1 - smoothstep(-edge, edge, shape)) * smoothstep(0.1, 0.22, a.y);
            }

            struct Finish
            {
                half3 base;
                half3 glow;
                half metallic;
                half smoothness;
                half occlusion;
            };

            #include "FoundrySurfaces.hlsl"

            // 躯体の水跡、型枠の目地、整備階の鋼板と奥まった窓
            void Facade(inout Finish m, float3 p, float3 n, float2 uv, float4 weather, float pits)
            {
                float film = smoothstep(0.36, 0.75, weather.g * 0.74 + weather.r * 0.26);
                float level = frac((p.y - 24) / 30) * 30;
                float relief = smoothstep(0, 4, level) * smoothstep(0, 8, 30 - level);
                float2 form = uv / float2(5.8, 3.6);
                float joint = max(Stripe(form.x, 0.006), Stripe(form.y, 0.009));
                float holes = Stripe(form.x * 2 - 0.2, 0.026) * Stripe(form.y * 2 - 0.27, 0.05);
                float concrete = 0.84 + 0.2 * Hash(floor(form)) + 0.63 * (pits - 0.5);
                m.base = _Concrete.rgb * concrete * (1 - joint * 0.44 - holes * 0.6);
                float ribs = Stripe(uv.x * 1.32, 0.15);
                float cladding = smoothstep(73, 74, p.y);
                float brace = Stripe(uv.x / 15, 0.025);
                half3 sheet = _Steel.rgb * (0.58 - 0.19 * ribs - 0.22 * brace);
                m.base = lerp(m.base, sheet, cladding);
                m.smoothness = lerp(0.18, 0.52, cladding);
                m.metallic = 0.46 * cladding;
                m.occlusion *= 0.5 + 0.5 * relief;
                float rust = film * (1 - relief * 0.78) + 0.29 * film;
                m.base *= 1 - _Wear * saturate(rust) * half3(0.63, 0.83, 0.97);

                // 大通りに向いた壁の区画番号の裏には窓を作らない
                float offset = p.z - 12810 - step(-145, p.x) * 16;
                float bayId = round(offset / 151);
                float2 label = float2((offset - 151 * bayId - 15.3) * sign(n.x), p.y - 65);
                float panel = Band(label.x, 12.8) * Band(label.y - 1, 10.1);
                if (_Finish != 1 || abs(n.x) < 0.9 || bayId < 0 || bayId >= 5)
                    panel = 0;

                float2 windowUV = float2(uv.x / 3.4, (p.y - 42) / 30);
                float2 w = abs(frac(windowUV + 0.5) - 0.5);
                float bay = (1 - Stripe(uv.x / 29.8, 0.085)) * (1 - panel);
                float recess = Band(w.y, 0.127) * bay;
                float glazing = Band(w.y, 0.081) * Band(w.x, 0.44) * bay;
                // 補間された壁の座標に依存せず、棟と窓の列ごとに点灯状態を固定する
                float2 building = TransformObjectToWorld(float3(0, 0, 0)).xz;
                float lit = Hash(floor(floor(windowUV + 0.5) / float2(4, 1)) + round(building));
                float mullion = Stripe(windowUV.x * 2, 0.028);
                m.base = lerp(m.base, half3(0.023, 0.036, 0.042), recess);
                m.smoothness = lerp(m.smoothness, 0.71, glazing);
                m.glow = lerp(half3(0.28, 0.56, 0.73), _Lamp.rgb * 0.19, step(0.67, lit))
                    * (0.15 + 0.85 * step(0.38, lit)) * glazing * (1 - mullion) * (0.48 + pits);

                float stripe = Band(p.y - 57.8, 1.5) + Band(p.y - 73.5, 0.56);
                float abrasion = smoothstep(0.18, 0.4, weather.r * 0.36 + pits * 0.64);
                float paint = saturate(stripe) * abrasion * (1 - recess);
                m.base *= 1 - 0.29 * panel;
                m.base = lerp(m.base, _Primer.rgb, paint);
                if (panel > 0)
                {
                    float ink = Numeral(label + float2(4.5, 0), 0)
                        + Numeral(label - float2(4.5, 0), (int)bayId + 1);
                    m.base = lerp(m.base, half3(0.82, 0.79, 0.65), saturate(ink) * abrasion);
                }
            }

            void Pavement(inout Finish m, float3 p, float3 v, float4 weather, float pits)
            {
                float x = abs(p.x + 145);
                float lane = Band(x - 24, 0.37) + Band(x - 26, 0.16);
                float shoulder = Band(x - 34, 3.6);
                float hazard = Stripe((p.z - x * 0.62) / 6, 0.24) * shoulder;
                float drain = Band(x - 30, 1.3);
                float seam = max(Stripe(p.z / 13.9, 0.005), Stripe(p.x / 11, 0.005));
                float damp = smoothstep(0.39, 0.62, weather.r * 0.53 + weather.a * 0.35 + pits * 0.12);
                float scuff = smoothstep(0.23, 0.53, weather.g * 0.41 + pits * 0.59);
                float rubber = (Band(x - 13, 2.6) + Band(x - 5.2, 1.86)) * weather.g;
                m.base = half3(0.147, 0.162, 0.183) * (0.42 + 0.84 * pits - 0.26 * rubber);
                m.base = lerp(m.base, half3(0.73, 0.6, 0.37), saturate(lane) * scuff);
                m.base = lerp(m.base, _Primer.rgb, hazard * scuff);
                m.base *= (1 - 0.65 * seam) * (1 - 0.51 * damp);
                m.base *= 1 - drain * (0.38 + 0.54 * Stripe(p.z * 2.1, 0.32));
                m.smoothness = 0.37 + 0.36 * damp + 0.09 * pits;
                m.metallic = drain * 0.71;
                m.occlusion = lerp(1, 0.37, smoothstep(30, 54, x));

                // 水膜に映る配管の標識灯を、反射方向と灯具の高さから求める
                float2 reflected = p.xz - v.xz * (38.3 - p.y) / max(v.y, 0.08);
                float lampZ = 12779 + 62 * clamp(round((reflected.y - 12779) / 62), 0, 11);
                float2 delta = float2(abs(reflected.x + 145) - 51, reflected.y - lampZ);
                delta.x += (pits - 0.5) * 8;
                delta /= float2(4.3, 13);
                float glint = exp2(-dot(delta, delta)) * damp * smoothstep(0.08, 0.22, v.y);
                m.glow = _Lamp.rgb * glint * (0.09 + 0.39 * pits);
            }

            void Steelwork(inout Finish m, float kind, float2 uv, float4 weather, float pits)
            {
                float weathering = smoothstep(0.38, 0.75, 0.5 * weather.r + 0.28 * weather.g + 0.22 * pits);
                float scuff = smoothstep(0.51, 0.82, weather.a * 0.78 + pits * 0.22);
                float oxide = smoothstep(0.47, 0.86, weathering + (pits - 0.5) * 0.48) * _Wear;
                float primer = 1 - step(0.5, abs(kind - 4));
                m.base = _Steel.rgb * (kind < 2.5 ? 0.26 : 1.04);
                m.base = lerp(m.base, _Primer.rgb, primer * (1 - scuff * _Wear));
                m.metallic = lerp(0.84, 0.23, primer);
                if (kind == 5)
                {
                    float warning = Stripe((uv.x + uv.y * 0.71) / 2.4, 0.25);
                    m.base = lerp(half3(0.024, 0.029, 0.03), half3(0.86, 0.41, 0.055), warning);
                    m.metallic = 0.12;
                }
                m.base = lerp(m.base * (0.64 + 0.72 * pits), half3(0.19, 0.054, 0.014), oxide);
                m.smoothness = saturate(0.68 + 0.16 * (weather.a - 0.5) - 0.45 * oxide - 0.11 * primer);
                m.metallic *= 1 - oxide;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 eye = _WorldSpaceCameraPos - p;
                float distanceToEye = max(length(eye), 0.001);
                float3 v = eye / distanceToEye;
                float2 uv = abs(n.y) > 0.7 ? p.xz : float2(abs(n.x) > 0.7 ? p.z : p.x, p.y);
                float4 weather = SAMPLE_TEXTURE2D(_Weather, sampler_Weather, uv / float2(53, 41));
                float4 grain = SAMPLE_TEXTURE2D(_Weather, sampler_Weather, uv / 9.7);
                float pits = grain.b * 0.59 + weather.b * 0.41;
                float kind = input.kind;
                Finish m = (Finish)0;
                m.occlusion = 1;

                if (kind == 0)
                    Cavern(m, uv, weather, pits);
                else if (kind == 1)
                    Facade(m, p, n, uv, weather, pits);
                else if (kind == 11)
                    Pavement(m, p, v, weather, pits);
                else if (kind == 12)
                    Rooftop(m, p, weather, pits);
                else if (kind == 13)
                    ServiceYard(m, p, v, weather, pits);
                else if (kind == 14)
                    LockPanel(m, p, n, uv, weather, pits);
                else if (kind == 8)
                    Steelwork(m, 2, uv, weather, pits);
                else if (kind >= 6)
                    m.glow = kind == 6 ? _Lamp.rgb : (kind == 7 ? half3(2.5, 4.6, 6.0) : half3(5, 0.04, 0.01));
                else
                {
                    Steelwork(m, kind, uv, weather, pits);

                    // 貯蔵タンクの補強帯の間に溶接線と水垢を残す
                    if (kind == 3)
                    {
                        float course = (p.y - 17.55) / 14;
                        float weld = Stripe(course * 3, 0.012);
                        float runs = smoothstep(0.14, 0.76, weather.g) * exp2(-frac(-course + 0.96) * 5);
                        float wall = 1 - smoothstep(0.04, 0.4, abs(n.y));
                        m.base *= 1 - wall * (weld * 0.37 + runs * _Wear * 0.46);
                        m.smoothness *= 1 - wall * runs * 0.31;
                    }
                }

                // 凹凸を画面上の実寸で抑え、高速移動時の反射のちらつきを軽減する
                float3 dx = ddx(p);
                float3 dy = ddy(p);
                float3 r1 = cross(dy, n);
                float3 r2 = cross(n, dx);
                float det = dot(dx, r1);
                float relief = kind == 0 ? 0.64 : (kind == 1 ? 0.115 : 0.057);
                // 狭い隔壁の直近では小さな傷の鏡面反射が画面を埋めないようにする
                relief *= lerp(0.085, 1, smoothstep(8, 40, distanceToEye));
                if (kind == 14) relief *= 0.35;
                float height = (grain.b + weather.a * 0.42) * relief;
                float3 slope = (ddx(height) * r1 + ddy(height) * r2) * sign(det) / max(abs(det), 0.0001);
                n = normalize(n - clamp(slope, -0.22, 0.22));

                BRDFData brdf;
                half alpha = 1;
                InitializeBRDFData(m.base, m.metallic, 0, m.smoothness, alpha, brdf);
                half3 fill = lerp(half3(0.07, 0.074, 0.085), half3(0.37, 0.49, 0.62), n.y * 0.5 + 0.5);
                half3 color = fill * m.base * m.occlusion;
                color += 0.24 * fill * pow(1 - saturate(dot(n, v)), 4) * m.metallic;
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                // 天井に覆われた大通りでは橋と足場の実光源を直接光に使う
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex, p);
                        if (lamp.distanceAttenuation > 0)
                            color += LightingPhysicallyBased(brdf, lamp, n, v) * lerp(0.62, 1, m.occlusion);
                    LIGHT_LOOP_END
                #endif
                float haze = 1 - exp2(-distanceToEye * 1.68 / _Visibility);
                half3 air = _Fog.rgb * (0.71 + 0.32 * saturate(n.y));
                air += half3(0.095, 0.032, 0.009) * exp2(-abs(p.y - 39) / 26);
                return half4(lerp(color + m.glow, air, haze), 1);
            }
            ENDHLSL
        }
    }
}
