// 墜月天空共用：以「鏡頭 → 月亮」為軸的球面座標。q = ln tan(離月亮的角度 / 2)、phi = 繞著軸的角度：
// 對數螺旋在這個座標是直線，放大縮小（q 平移）形狀不變；雲渦因此不管玩家站在哪裡，風眼永遠在月亮後面。
#ifndef MOON_SKY_COMMON
#define MOON_SKY_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float3 MoonSkyTilt(float3 d, float3 axis) // 把 +Y 轉到 axis（最短路徑，axis 在地平線以上都連續）
{
    float3 v = float3(axis.z, 0, -axis.x); // cross(up, axis)
    float3 vd = cross(v, d);
    return d + vd + cross(v, vd) / max(1 + axis.y, 0.05);
}

float3 MoonSkyDir(float q, float phi, float3 axis)
{
    float theta = 2 * atan(exp(q));
    float s, c, sp, cp;
    sincos(theta, s, c);
    sincos(phi, sp, cp);
    return MoonSkyTilt(float3(s * cp, c, s * sp), axis);
}

float MoonSkyEdge(float4 moon) // 月亮邊緣的 q（moon.w = 半徑）
{
    float a = asin(saturate(moon.w / max(distance(moon.xyz, _WorldSpaceCameraPos), moon.w + 0.5)));
    return log(max(tan(a * 0.5), 0.01));
}

float4 MoonSkyFarClip(float3 dir) // 畫在最遠處：場景的東西都在它前面
{
    float4 p = TransformWorldToHClip(_WorldSpaceCameraPos + dir * 100);
    #if UNITY_REVERSED_Z
    p.z = p.w * 1e-6;
    #else
    p.z = p.w * (1 - 1e-6);
    #endif
    return p;
}

float Hash11(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
#endif
