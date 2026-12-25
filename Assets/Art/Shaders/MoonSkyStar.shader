// 刀到最高點的星芒：一顆切面的四角星加一條細長的橫光，永遠面向鏡頭。頂點：POSITION.xy = 形狀、z = 亮度
Shader "BossFight/Moon Sky Star"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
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
            float4 _Size;   // x 星的半高、y 轉角、z 橫光的半長、w 橫光的半寬
            half4 _Color, _Edge;
            struct Attributes { float3 p : POSITION; float2 kind : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 p = v.p.xy;
                float s, c; sincos(_Size.y, s, c);
                p = v.kind.x < 0.5 ? float2(p.x * c - p.y * s, p.x * s + p.y * c) * _Size.x : p * _Size.zw;
                float3 view = TransformWorldToView(_Centre.xyz) + float3(p, 0.5);
                o.positionCS = TransformWViewToHClip(view);
                o.color = lerp(_Edge.rgb, _Color.rgb, v.p.z) * _Centre.w * lerp(0.7, 1, v.p.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(i.color, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
