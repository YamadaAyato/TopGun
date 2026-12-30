#ifndef TOPGUN_FOUNDRY_SURFACES_INCLUDED
#define TOPGUN_FOUNDRY_SURFACES_INCLUDED

// 天井と掘削面の割れ目は鋼板より大きいスケールで描く
void Cavern(inout Finish m, float2 uv, float4 weather, float pits)
{
    float4 stratum = SAMPLE_TEXTURE2D(_Weather, sampler_Weather, uv / float2(155, 84));
    float vein = smoothstep(0.37, 0.68, stratum.r * 0.64 + weather.r * 0.36);
    float fracture = smoothstep(0.3, 0.48, stratum.g * 0.45 + weather.a * 0.55);
    m.base = lerp(half3(0.074, 0.091, 0.106), half3(0.23, 0.20, 0.16), vein);
    m.base *= (0.44 + pits) * (0.46 + 0.54 * fracture);
    m.occlusion = 0.56 + 0.4 * fracture;
    m.smoothness = 0.18 + 0.21 * vein;
}

// 屋上は棟ごとの中心から検査通路を割り付け、換気設備の内側に排水溝を通す
void Rooftop(inout Finish m, float3 p, float4 weather, float pits)
{
    float3 center = TransformObjectToWorld(float3(0, 0, 0));
    float2 local = p.xz - center.xz;
    float guide = step(abs(center.x - 84), 34) * step(center.z, 12400);
    float x = abs(local.x);
    float2 slab = local / float2(6.3, 9.5);
    float seam = max(Stripe(slab.x, 0.009), Stripe(slab.y, 0.006));
    float patch = Hash(floor(slab));
    float wet = smoothstep(0.38, 0.65, weather.r * 0.68 + weather.a * 0.32);
    float lane = guide * (Band(x - 20.6, 0.22) + Band(x - 21.7, 0.11));
    float grating = Band(x - 25.6, 0.86);
    float hatch = Band(x - 12.6, 2.5) * Stripe(local.y / 38, 0.105);
    float paint = smoothstep(0.24, 0.51, pits * 0.7 + weather.g * 0.3);
    m.base = _Concrete.rgb * (0.35 + patch * 0.17 + pits * 0.5);
    m.base = lerp(m.base, _Steel.rgb * 0.32, hatch);
    m.base = lerp(m.base, half3(0.78, 0.69, 0.46), paint * saturate(lane));
    m.base *= 1 - seam * 0.61;
    m.base *= 1 - grating * (0.42 + 0.45 * Stripe(local.y * 1.52, 0.32));
    m.base *= 1 - wet * 0.48;
    m.metallic = saturate(grating * 0.62 + hatch * 0.52);
    m.smoothness = 0.27 + wet * 0.41 + 0.11 * pits;
    m.occlusion = 1 - 0.56 * smoothstep(27, 41, x);
    float pitch = max(1, length(TransformObjectToWorldDir(float3(0, 0, 1), false)) * 0.164);
    float pool = exp2(-abs(x - 24) * 0.97) * (1 - smoothstep(3.5, 8, abs(frac(local.y / pitch) - 0.5) * pitch));
    m.glow = _Lamp.rgb * pool * (0.035 + wet * 0.098) * guide;
}

// 広場に敷設済みの誘導灯に沿って、右に曲がる整備線と水膜の反射を描く
void ServiceYard(inout Finish m, float3 p, float3 v, float4 weather, float pits)
{
    float laneX = lerp(84, -145, smoothstep(12240, 12830, p.z));
    laneX = lerp(laneX, 92, smoothstep(13415, 14025, p.z));
    float x = abs(p.x - laneX);
    float turn = smoothstep(13480, 13530, p.z);
    float span = lerp(37, 31, turn);
    float2 slab = p.xz / float2(12.4, 15.8);
    float seam = max(Stripe(slab.x, 0.005), Stripe(slab.y, 0.005));
    float damp = smoothstep(0.38, 0.64, weather.r * 0.59 + weather.a * 0.41);
    float scuff = smoothstep(0.26, 0.54, weather.g * 0.43 + pits * 0.57);
    float paint = Band(x - span + 5, 0.31) + Band(x - span + 6.1, 0.14);
    float rail = Band(x - span - 5, 1.35);
    float caution = Stripe((p.z - x * 0.76) / 7.3, 0.23) * Band(x - span, 1.45);
    m.base = half3(0.15, 0.17, 0.19) * (0.33 + 0.2 * Hash(floor(slab)) + 0.84 * pits);
    m.base = lerp(m.base, half3(0.64, 0.57, 0.37), saturate(paint) * scuff);
    m.base = lerp(m.base, _Primer.rgb, caution * scuff);
    m.base *= (1 - 0.62 * seam) * (1 - 0.48 * damp);
    m.base *= 1 - rail * (0.43 + 0.37 * Stripe(p.z * 1.34, 0.28));
    m.metallic = rail * 0.54;
    m.smoothness = 0.32 + 0.39 * damp + 0.08 * pits;
    m.occlusion = lerp(1, 0.46, smoothstep(38, 120, x));

    float2 reflected = p.xz - v.xz * max(0, 14.8 - p.y) / max(v.y, 0.08);
    float lightZ = 13514 + clamp(round((reflected.y - 13514) / 27), 0, 16) * 27;
    float lightX = lerp(-145, 92, smoothstep(13415, 14025, lightZ));
    float2 delta = float2(abs(reflected.x - lightX) - 31 + (pits - 0.5) * 4, reflected.y - lightZ);
    delta /= float2(2.7, 9.2);
    m.glow = _Lamp.rgb * exp2(-dot(delta, delta)) * (0.05 + 0.29 * damp) * saturate(v.y * 7);
}

// 隔壁の継ぎ目と通風口を既存の補強枠の間隔にそろえる
void LockPanel(inout Finish m, float3 p, float3 n, float2 uv, float4 weather, float pits)
{
    float side = step(0.9, abs(n.x));
    float floorSide = step(0.9, n.y);
    float z = (p.z - 14152) / 7.5;
    float y = abs(p.y - 60);
    float2 panel = uv / float2(3.75, 2.9);
    float seam = max(Stripe(panel.x, 0.009), Stripe(panel.y, 0.011));
    float rib = Stripe(z, 0.052) * (side + abs(n.y));
    float strip = Band(y - 3.15, 0.24) * side;
    float edge = Band(y - 3.67, 0.066) * side;
    float vent = Band(y - 6.68, 1.2) * Band(frac(z) - 0.5, 0.34) * side;
    float bolts = Stripe(panel.x * 2 - 0.09, 0.024) * Stripe(panel.y - 0.07, 0.016);
    float stain = smoothstep(0.25, 0.77, weather.g * 0.74 + pits * 0.26);
    float worn = smoothstep(0.21, 0.45, 0.57 * pits + 0.43 * weather.r);
    m.base = _Steel.rgb * (0.36 + 0.16 * Hash(floor(panel)) + 0.33 * pits);
    m.base *= 1 - 0.31 * _Wear * stain;
    m.base = lerp(m.base, _Primer.rgb, strip * worn);
    m.base = lerp(m.base, half3(0.77, 0.68, 0.45), edge * worn);
    m.base *= (1 - 0.55 * seam) * (1 - 0.63 * bolts) * (1 - 0.42 * rib);
    m.base *= 1 - vent * (0.52 + 0.42 * Stripe(p.y * 3.65, 0.31));
    m.metallic = 0.52 - strip * 0.33;
    m.smoothness = 0.37 + 0.14 * pits + 0.21 * floorSide;
    m.occlusion = 1 - 0.47 * vent;
    float lamp = exp2(-abs(frac(z + 0.5) - 0.5) * 11 - y * 0.78);
    m.glow = _Lamp.rgb * (side * lamp * 0.172 + floorSide * 0.019 * stain);
}
#endif
