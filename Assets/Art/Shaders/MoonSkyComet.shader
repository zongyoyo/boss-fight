// 墜落的核心後面的火尾：沿著路徑的鋸齒火舌（外紅、內白），左右永遠面向鏡頭。火舌的尖角隨 _Tail.x 往尾巴跑。
// 頂點：POSITION = (左右 -1..1、0 頭..1 尾、第幾層 0 外..2 內)、TEXCOORD0 = (亂數、寬度倍率、長度倍率、偏心)
Shader "BossFight/Moon Sky Comet"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+15" "RenderPipeline" = "UniversalPipeline" }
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
            float4 _Head;   // 核心的位置、w = 頭的半寬
            float4 _TailTo; // 尾端的位置、w = 不透明度
            float4 _Tail;   // x 走過的時間
            half4 _Outer, _Middle, _Inner;
            struct Attributes { float3 p : POSITION; float4 a : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 along = _TailTo.xyz - _Head.xyz;
                float u = v.p.y * v.a.z;
                float3 p = _Head.xyz + along * u;
                float3 side = normalize(cross(along + float3(0, 1e-3, 0), p - _WorldSpaceCameraPos));
                float jag = abs(frac(v.p.y * 6 - _Tail.x * 7 + v.a.x) * 2 - 1); // 往尾巴跑的鋸齒
                float shape = pow(saturate(1 - v.p.y), 0.8) * lerp(0.85, 0.35 + 1.1 * jag, smoothstep(0, 0.25, v.p.y));
                p += side * (v.p.x * shape * v.a.y + v.a.w * v.p.y * (1 - v.p.y) * 2) * _Head.w;
                o.positionCS = TransformWorldToHClip(p);
                half4 c = v.p.z < 0.5 ? _Outer : v.p.z < 1.5 ? _Middle : _Inner;
                float a = _TailTo.w * saturate((1 - v.p.y) * 2.2);
                o.color = half4(c.rgb * a, c.a * a);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
    Fallback Off
}
