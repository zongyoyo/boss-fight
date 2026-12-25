// 碎光、火屑（粒子用）：頂點色 × HDR 顏色，加算，不吃霧。
Shader "BossFight/Moon Sky Spark"
{
    Properties { [HDR] _Color ("顏色（HDR）", Color) = (4, 0.25, 0.18, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+12" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = _Color.rgb * v.color.rgb * v.color.a;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(i.color, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
