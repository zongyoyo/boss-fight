// 鐘聲掃過地面的紅波：貼地的薄環加一圈低矮的碎浪尖，半徑由 _Wave 決定，環的寬度不跟著變大。
// 頂點：POSITION = (圓上的 x、浪高 0..1、圓上的 z)、TEXCOORD0 = (離前緣 -1 後..0 前、亮度)
Shader "BossFight/Moon Sky Floor Wave"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-30" "RenderPipeline" = "UniversalPipeline" }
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
            float4 _Centre; // w = 亮度
            float4 _Wave;   // x 半徑、y 寬、z 浪高、w 離地
            half4 _Color;
            struct Attributes { float3 p : POSITION; float2 a : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float r = max(0, _Wave.x + v.a.x * _Wave.y);
                float3 p = _Centre.xyz + float3(v.p.x * r, _Wave.w + v.p.y * _Wave.z, v.p.z * r);
                o.positionCS = TransformWorldToHClip(p);
                o.color = _Color.rgb * v.a.y * _Centre.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(i.color, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
