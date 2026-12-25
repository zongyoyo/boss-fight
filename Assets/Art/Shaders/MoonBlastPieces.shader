// 墜月爆炸的碎塊：一個網格裝幾百個小塊，位置、翻滾、縮放全在頂點算（只吃時間與衝擊波半徑，不佔 CPU）。
// 不透明、每個面一個明暗；被爆炸中心照亮，熱的塊由白冷成紅再變黑。資料在 UV 裡，由 BerserkerCatMoonBlastBuilder 填。
Shader "BossFight/Moon Blast Pieces"
{
    Properties
    {
        [KeywordEnum(Burst, Wave, Implode, Fall, Crest)] _Mode ("飛法", Float) = 0
        _Stone ("石頭的顏色", Color) = (0.12, 0.07, 0.07, 1)
        [HDR] _Hot ("最熱（白）", Color) = (9, 7.6, 6.6, 1)
        [HDR] _Red ("冷卻中（紅）", Color) = (3.4, 0.13, 0.08, 1)
        [HDR] _GlowColor ("爆炸中心照在石頭上的光", Color) = (6, 1.2, 0.9, 1)
        _Ambient ("沒被照到時的亮度", Range(0, 2)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        HLSLINCLUDE
        #pragma target 3.5
        #pragma shader_feature_local _MODE_BURST _MODE_WAVE _MODE_IMPLODE _MODE_FALL _MODE_CREST
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Stone, _Hot, _Red, _GlowColor;
            float4 _Origin;
            float _Ambient, _T, _Duration, _Front, _Speed, _Height, _Glow;
        CBUFFER_END

        struct Attributes
        {
            float3 local : POSITION;
            float4 start : TEXCOORD0;  // xyz 起點、w 亂數
            float4 move : TEXCOORD1;   // xyz 初速、w 延遲
            float4 life : TEXCOORD2;   // 壽命、阻力、重力、拉長（-1 = 光罩的殼：跟著半徑一起放大）
            float4 look : TEXCOORD3;   // 起始熱度、冷卻快慢、轉速、明暗
        };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 look : TEXCOORD1; };

        float3 Turn(float3 v, float seed, float angle)
        {
            float3 axis = normalize(frac(seed * float3(17.31, 91.7, 43.13)) - 0.5 + 0.001);
            float s, c; sincos(angle, s, c);
            return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1 - c);
        }
        float3 Along(float3 v, float3 dir)
        {
            float3 side = normalize(cross(abs(dir.y) > 0.95 ? float3(1, 0, 0) : float3(0, 1, 0), dir));
            return side * v.x + cross(dir, side) * v.y + dir * v.z;
        }

        float3 Place(Attributes i, out float heat)
        {
            float seed = i.start.w; float3 p, v = i.local; heat = i.look.x;
        #if defined(_MODE_CREST)
            // 浪頭：start.xy = 方向、start.z = 前後 (m)、local.y = 高度比例；半徑就是判定的半徑
            float r = max(0.05, _Front + i.start.z);
            p = float3(i.start.x * r, v.y * _Height * (0.9 + 0.1 * sin(seed * 40 + _T * 45)), i.start.y * r);
        #elif defined(_MODE_IMPLODE)
            float t = saturate((_T / _Duration - i.move.w) / (1 - i.move.w)), e = t * t * t;
            float s, c; sincos(i.look.z * e, s, c);
            p = i.start.xyz * (1 - e); p.xz = float2(p.x * c - p.z * s, p.x * s + p.z * c);
            float3 dir = normalize(p + 0.0001); v.z *= 1 + i.life.w * t * t;
            v = i.life.w > 0 ? Along(v, dir) : Turn(v, seed, seed * 6 + e * 9);
            v *= smoothstep(0, 0.12, t) * (1 - 0.8 * e) * step(t, 0.999); heat = lerp(heat, 1, e);
        #elif defined(_MODE_FALL)
            float fall = min(_T, max(0, i.start.y - 0.06) / i.move.y);
            p = i.start.xyz; p.y -= i.move.y * fall;
            p.xz += i.move.xz * fall + float2(sin(fall * 1.7 + seed * 30), cos(fall * 1.3 + seed * 50)) * 0.45;
            v = Turn(v, seed, seed * 6 + fall * i.look.z) * smoothstep(i.move.w, i.move.w + 0.5, _T) * (1 - smoothstep(i.life.x - 1.2, i.life.x, _T));
            heat *= (0.75 + 0.25 * sin(_T * 7 + seed * 60)) * (1 - smoothstep(0.4, 1, _T / i.life.x));
        #else
            #if defined(_MODE_WAVE)
                float age = (_Front - length(i.start.xz)) / _Speed - i.move.w;
            #else
                float age = _T - i.move.w;
            #endif
            float u = saturate(age / i.life.x), k = max(0.01, i.life.y), slow = exp(-k * max(0, age));
            float3 go = i.move.xyz * (1 - slow) / k, vel = i.move.xyz * slow; vel.y -= i.life.z * age;
            p = i.start.xyz + go; p.y -= 0.5 * i.life.z * age * age;
            float shell = step(i.life.w, -0.5), size = lerp(smoothstep(0, 0.1, u) * (1 - u * u * u), 1 - smoothstep(0.12, 0.85, u + seed * 0.18), shell);
            v *= lerp(1, length(p) / max(0.01, length(i.start.xyz)), shell);
            if (i.life.w > 0.001) { v.z *= 1 + i.life.w * length(vel); v = Along(v, normalize(vel + 0.0001)); }
            else v = Turn(v, seed, lerp(seed * 6 + age * i.look.z, max(0, u - 0.15) * i.look.z, shell));
            v *= size * step(0, age) * step(u, 0.999);
            if (_Origin.y + p.y < 0.08) p.y = 0.08 - _Origin.y;
            heat = heat - u * i.look.y;
        #endif
        #if defined(_MODE_CREST)
            return _Origin.xyz + p;
        #elif defined(_MODE_BURST)
            return _Origin.xyz + mul((float3x3)UNITY_MATRIX_M, p + v); // 刀痕的火花跟著刀痕的方向與大小
        #else
            return _Origin.xyz + p + v;
        #endif
        }

        Varyings Vert(Attributes input)
        {
            Varyings o; float heat;
            o.positionWS = Place(input, heat); o.positionCS = TransformWorldToHClip(o.positionWS); o.look = float2(heat, input.look.w);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = _WorldSpaceCameraPos - i.positionWS, n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                n = dot(n, view) < 0 ? -n : n;
                float3 to = _Origin.xyz + float3(0, 1.3, 0) - i.positionWS; float d = length(to);
                float lit = floor((saturate(dot(n, to / d) * 0.8 + 0.2) * _Glow / (1 + d * d * 0.012)) * 6 + 0.5) / 6;
                half3 stone = _Stone.rgb * (0.55 + 0.45 * i.look.y);
                half3 color = stone * (_Ambient * (0.6 + 0.4 * n.y) + lit * _GlowColor.rgb);
                float h = floor((i.look.x - saturate(i.look.x * 4) * (n.y * 0.16 + abs(n.x) * 0.12)) * 9 + 0.5) / 9;
                color += lerp(_Red.rgb * smoothstep(0.02, 0.5, h), _Hot.rgb, smoothstep(0.6, 0.9, h));
                return half4(color, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
