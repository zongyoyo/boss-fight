// 鐘聲的漣漪：從月亮邊緣擴到整個天空的鋸齒環（一張網格三圈：主圈與兩圈回音）。座標跟雲渦一樣，畫在山與神殿後面。
// 頂點：POSITION = (離環中線的 q、phi、亮度)、TEXCOORD0.x = 第幾圈
Shader "BossFight/Moon Sky Ring"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-440" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MoonSkyCommon.hlsl"
            float4 _Moon, _WaveP, _WaveA, _Fade;
            half4 _Color;
            struct Attributes { float3 p : POSITION; float2 ring : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                int i = (int)(v.ring.x + 0.5);
                float3 axis = normalize(_Moon.xyz - _WorldSpaceCameraPos);
                float amp = _WaveA[i];
                float q = lerp(MoonSkyEdge(_Moon), _Fade.w, _WaveP[i]) + v.p.x * saturate(amp * 1.5);
                float3 dir = MoonSkyDir(q, v.p.y, axis);
                o.positionCS = MoonSkyFarClip(dir);
                o.color = _Color.rgb * v.p.z * amp * smoothstep(-0.02, 0.12, dir.y);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(i.color, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
