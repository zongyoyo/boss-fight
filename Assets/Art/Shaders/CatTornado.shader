// OIIA 龍捲風：貓轉太快，身上的條紋被甩成一圈圈往上捲的風帶。一張網格畫完，形狀都在頂點裡算；整片面同一個顏色（低面數），不吃場景的光與霧。
// 頂點 UV2.x = 種類：
//   0 風帶    POSITION = (沿著長度 0..1, 上下 -1..1, 往外 m)  UV0 = (起始角, 起點高 0..1, 終點高, 繞幾弧度)  UV1 = (半寬 m, 半徑倍率, 轉速倍率, 0)
//   1 腳邊浪  POSITION = (角度, 半徑倍率, 高 m)               UV1.z = 轉速倍率
//   2 碎石落葉 POSITION = 自己的形狀 (m)                       UV0 = (起始角, 半徑 m, 高 m, 亂數)              UV1.z = 轉速倍率
//   3 吸進來的塵土 POSITION = (沿著長度 0..1, 寬 -1..1, 高 m)  UV0 = (起始角, 弧長, 亂數, 半寬 m)
// UV2 = (種類, 明暗 0..1, 熱度 0..1, 亂數)
Shader "BossFight/Cat Tornado"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Size;   // x 判定半徑、y 看得到的高度、z 散開（半徑加幾倍）、w 判定的那一下 0..1
            float4 _Form;   // x 風帶從哪個高度開始、y 長到哪個高度（0..1）、z 腳邊浪 0..1、w 吸塵土 0..1
            float4 _Motion; // xz 頂端落後多少 (m)、y 轉了幾弧度、w 時間
            half4 _Dark, _Light, _Red, _Hot;

            struct Attributes { float3 p : POSITION; float4 a : TEXCOORD0; float4 b : TEXCOORD1; float4 look : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; nointerpolation float3 look : TEXCOORD1; float2 climb : TEXCOORD2; }; // climb = (風帶的高度 0..1, 朝鏡頭 1 .. 背面 0)

            float3 Around(float angle) { float s, c; sincos(angle, s, c); return float3(s, 0, c); }

            // 從腳邊收一點、包住貓、越往上越開
            float Radius(float h)
            {
                float bump = h - (1.15 - 1.3 * _Size.w); // 每一跳有一圈鼓起來往上跑
                return _Size.x * (0.8 + 0.12 * h + 0.86 * h * h) * (1 + _Size.z * (0.5 + h)) * (1 + 0.22 * _Size.w * exp(-bump * bump * 40));
            }

            float3 Lean(float y)
            {
                float h = y / _Size.y;
                float sway = 0.16 * h * h;
                return float3(_Motion.x * h * h + sin(_Motion.w * 3.1 + h * 3) * sway, 0, _Motion.z * h * h + cos(_Motion.w * 2.6 + h * 3) * sway);
            }

            Varyings Vert(Attributes v)
            {
                float3 root = TransformObjectToWorld(float3(0, 0, 0)), p = 0;
                float2 eye = normalize(_WorldSpaceCameraPos.xz - root.xz + 1e-3);
                Varyings o;
                o.climb = float2(0, 1);
                if (v.look.x < 0.5)
                {
                    float h = lerp(v.a.y, v.a.z, v.p.x);
                    float3 dir = Around(v.a.x + v.a.w * v.p.x + _Motion.y * v.b.z);
                    // 兩頭尖；朝鏡頭那一半收窄，貓才看得清楚；太靠近鏡頭的收掉
                    float wide = v.b.x * pow(saturate(sin(3.14159 * saturate(v.p.x)) * 1.6), 0.7);
                    wide *= saturate((h - _Form.x) * 9) * saturate((_Form.y - h) * 7);
                    float front = smoothstep(-0.3, 0.7, dot(dir.xz, eye));
                    wide *= lerp(1, 0.45, front);
                    float up = h * _Size.y;
                    float3 mid = root + dir * Radius(h) + float3(0, up, 0);
                    wide *= saturate((distance(mid, _WorldSpaceCameraPos) - 1.6) * 0.5);
                    up += v.p.y * wide;
                    p = dir * (Radius(up / _Size.y) * v.b.y + v.p.z + 0.16 * v.p.y * wide) + float3(0, max(up, 0.03), 0);
                    o.climb = float2(h, front);
                }
                else if (v.look.x < 1.5)
                {
                    float grow = _Form.z * (1 + 0.35 * _Size.w);
                    p = Around(v.p.x + _Motion.y * v.b.z) * _Size.x * lerp(0.55, v.p.y, saturate(_Form.z)) * (1 + _Size.z) + float3(0, v.p.z * grow + 0.02, 0);
                    if (_Form.z <= 0) p = 0;
                }
                else if (v.look.x < 2.5)
                {
                    float seen = saturate((_Form.y * _Size.y - v.a.z) * 1.5) * saturate((v.a.z - _Form.x * _Size.y) * 2 + 1) * step(_Form.x, 0.98);
                    float s, c, s2, c2;
                    sincos(_Motion.w * (3 + 5 * v.a.w) + v.a.w * 40, s, c);
                    sincos(_Motion.w * (6 - 4 * v.a.w), s2, c2);
                    float3 q = v.p * seen;
                    q = float3(q.x * c - q.y * s, q.x * s + q.y * c, q.z);
                    q = float3(q.x * c2 + q.z * s2, q.y, q.z * c2 - q.x * s2);
                    float y = v.a.z + 0.25 * sin(_Motion.w * 2.3 + v.a.w * 50);
                    p = Around(v.a.x + _Motion.y * v.b.z) * v.a.y * (1 + _Size.z) + float3(0, max(y, 0.12), 0) + q;
                }
                else
                {
                    float life = frac(v.a.z + _Motion.w * (0.9 + 0.5 * v.look.w)); // 0 在外面、1 被吸到腳邊
                    float t = life + v.p.x * 0.16;
                    float reach = _Size.x * lerp(3.1, 0.75, saturate(t));
                    float thin = v.a.w * sin(3.14159 * v.p.x) * sin(3.14159 * life) * _Form.w;
                    p = Around(v.a.x + v.a.y * t * t * 2.2) * (reach + v.p.y * thin) + float3(0, 0.04 + v.p.z * t * _Form.w + abs(v.p.y) * thin * 0.4, 0);
                }
                p += Lean(p.y);
                o.world = root + p;
                o.positionCS = TransformWorldToHClip(o.world);
                o.look = v.look.yzw;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                n *= sign(dot(n, _WorldSpaceCameraPos - i.world) + 1e-5);
                float light = saturate(0.5 + 0.32 * n.y + 0.3 * n.x + 0.42 * (i.look.x - 0.5));
                float3 c = lerp(_Dark.rgb, _Light.rgb, light);
                float hot = i.look.y;
                float3 fire = lerp(_Red.rgb * (0.55 + 0.6 * light), _Hot.rgb, saturate((hot - 0.6) * 2.5));
                c = lerp(c, fire, step(0.3, hot));
                float ring = i.climb.x - (1.15 - 1.3 * _Size.w);
                c += _Red.rgb * 0.8 * _Size.w * exp(-ring * ring * 60) * step(0.001, i.climb.x);
                c *= lerp(0.3, 1, i.climb.y); // 背面壓暗：貓襯在前面，紅條紋不會混在一起
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
