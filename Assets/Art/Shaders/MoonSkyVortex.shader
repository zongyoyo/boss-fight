// 墜月的雲渦：一片片切面排成對數螺旋的雲臂，沿著雲臂往月亮流。整片面同一個顏色（低面數），越靠近月亮越紅。
// 頂點：POSITION = (q, phi, 明暗 0..1)、TEXCOORD0 = (這一面中心的 q、phi、亂數、流速倍率)、TEXCOORD1 = (雲邊的亮度、不透明度；不透明度 < 0 = 星星)
Shader "BossFight/Moon Sky Vortex"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-450" "RenderPipeline" = "UniversalPipeline" }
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

            float4 _Moon;      // 月亮的位置與半徑
            float4 _Flow;      // x 沿雲臂流了多少 q、y 整體轉角、z 螺旋的斜率 k、w 強度 0..1
            float4 _Range;     // x q 下限、y q 上限、z 出現到哪個 q、w 吹開到哪個 q
            float4 _WaveP;     // 三圈漣漪走到哪裡 0..1（從月亮邊緣到 _RingEnd）
            float4 _WaveA;     // 三圈漣漪的強度，w = 整片雲亮一下
            float4 _Fade;      // x 整體不透明度、y 吹開時往外推的 q、z 星星的亮度、w 漣漪的終點 q
            half4 _Deep, _Mid, _Red, _Rim, _Hot, _Star;
            float4 _StormFlash;

            struct Attributes { float3 p : POSITION; float4 face : TEXCOORD0; float2 look : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; nointerpolation half4 color : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 axis = normalize(_Moon.xyz - _WorldSpaceCameraPos);
                float edge = MoonSkyEdge(_Moon);
                bool star = v.look.y < 0;
                float qc = v.face.x, rnd = v.face.z;
                if (!star)
                {   // 沿雲臂往裡流：整面一起繞回外圈，螺旋是直線所以接得起來
                    float span = _Range.y - _Range.x;
                    float moved = _Range.x + frac((qc - _Range.x - _Flow.x * v.face.w) / span) * span;
                    float dq = moved - qc;
                    v.p.x += dq; v.p.y += dq * _Flow.z + _Flow.y;
                    v.face.y += dq * _Flow.z + _Flow.y;
                    qc = moved;
                }
                // 漣漪：把雲往外推一下、照亮
                float wave = 0;
                for (int i = 0; i < 3; i++)
                {
                    float d = (qc - lerp(edge, _Fade.w, _WaveP[i])) / 0.2;
                    wave += _WaveA[i] * exp(-d * d);
                }
                // 出現（由風眼往外長）與吹開（由風眼往外撕碎）：每一面往自己的中心縮
                float grown = saturate((_Range.z - qc) * 1.6 - rnd * 0.5);
                float torn = saturate((_Range.w - qc) * 1.3 + (rnd - 0.5) * 0.9);
                float size = star ? torn : grown * (1 - torn * torn);
                float push = star ? 0 : wave * 0.07 + _Fade.y * (0.4 + 0.6 * rnd) + torn * 0.5;
                float q = lerp(qc, v.p.x, size) + push;
                float phi = lerp(v.face.y, v.p.y, size) + (star ? 0 : torn * (rnd - 0.5) * 0.7);
                float3 centre = MoonSkyDir(qc + push, v.face.y, axis);
                o.positionCS = MoonSkyFarClip(MoonSkyDir(q, phi, axis));

                float low = smoothstep(-0.06, 0.1, centre.y); // 地平線以下是虛空，不畫
                if (star)
                {
                    float twinkle = 0.6 + 0.4 * sin(_Time.y * (2 + rnd * 4) + rnd * 40);
                    o.color = half4(_Star.rgb * _Fade.z * twinkle * low, 0);
                    return o;
                }
                float near = exp(-max(0, qc - edge) * 1.15);
                float lit = lerp(0.6, 1.1, _Flow.w) * lerp(0.4, 1, near) + _WaveA.w * 0.5;
                float tone = v.p.z;
                half3 c = tone < 0.5 ? lerp(_Deep.rgb, _Mid.rgb, tone * 2) : lerp(_Mid.rgb, _Red.rgb, tone * 2 - 1);
                c *= lit;
                c += _Rim.rgb * v.look.x * lit * lit;
                c += _Red.rgb * wave * (0.6 + tone) + _Hot.rgb * wave * wave * v.look.x * 0.5;
                c += _Hot.rgb * (torn * (1 - torn) * 4) * (0.12 + v.look.x + tone * 0.25) * 0.8;
                c += half3(0.35, 0.3, 0.42) * _StormFlash.w * saturate(dot(centre, _StormFlash.xyz)) * tone * 0.4;
                float ends = smoothstep(_Range.x, _Range.x + 0.5, qc) * smoothstep(_Range.y, _Range.y - 0.4, qc);
                float a = v.look.y * ends * low * _Fade.x * saturate(size * 3);
                o.color = half4(c * a, a);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
    Fallback Off
}
