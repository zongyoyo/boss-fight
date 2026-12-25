// 捲進月亮的風：一張網格裡十幾條長長的彎刀形，沿對數螺旋（跟雲臂同向）往月亮縮，轉到月亮邊緣後面消失。
// 頂點：POSITION = (沿著長度 0 尾..1 頭、左右 -1..1、第幾條 0..1)、TEXCOORD0 = (相位、速度倍率、起始角、傾斜)、TEXCOORD1 = (寬、長度比例、繞幾圈、顏色 0 紅 1 淡 2 黑)
Shader "BossFight/Moon Sky Wind"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MoonSkyCommon.hlsl"
            float4 _Moon;
            float4 _Wind; // x 走過的時間、y 強度 0..1、z 從幾倍半徑外開始、w 最少離月面幾公尺
            half4 _RedWind, _PaleWind, _BlackWind;
            struct Attributes { float3 p : POSITION; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; };

            float3 At(float t, Attributes v, float3 axis, out float r)
            {
                float outer = _Moon.w * _Wind.z + _Wind.w;
                r = lerp(outer, _Moon.w * 0.93, pow(saturate(t), 1.25));
                float ang = v.a.z - v.b.z * 6.2832 * pow(saturate(t), 1.5);
                float s, c; sincos(ang, s, c);
                float3 flat = MoonSkyTilt(float3(c, 0, s), axis);
                return _Moon.xyz + flat * r + axis * (_Moon.w * 0.2 + v.a.w * (r - _Moon.w));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 axis = normalize(_Moon.xyz - _WorldSpaceCameraPos);
                float life = frac(_Wind.x * v.a.y + v.a.x);
                float t = life * (1 + v.b.y) - (1 - v.p.x) * v.b.y;
                float r, r2;
                float3 p = At(t, v, axis, r), ahead = At(t + 0.02, v, axis, r2);
                float3 side = normalize(cross(ahead - p + 1e-4, p - _WorldSpaceCameraPos));
                float on = saturate((_Wind.y - v.p.z) * 5);
                float taper = saturate(v.p.x * 1.15) * saturate((1 - v.p.x) * 7); // 尾巴細長、頭是刀尖
                float width = v.b.x * taper * on * lerp(0.35, 1, saturate(_Moon.w / 8));
                p += side * v.p.y * width;
                o.positionCS = TransformWorldToHClip(p);
                half4 c = v.b.w < 0.5 ? _RedWind : v.b.w < 1.5 ? _PaleWind : _BlackWind;
                float a = on * smoothstep(0, 0.12, t) * smoothstep(1, 0.93, t) * smoothstep(1.5, 5, p.y);
                o.color = half4(c.rgb * a, c.a * a);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
    Fallback Off
}
