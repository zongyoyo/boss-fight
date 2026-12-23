// 蝴蝶：翅膀平攤在模型的 xz 平面，頂點離身體越遠上下拍得越多；顏色讀色票，不吃光照（很小，只要看得清楚）。
Shader "BossFight/Butterfly"
{
    Properties
    {
        _BaseMap ("色票", 2D) = "white" {}
        _BaseColor ("顏色", Color) = (1, 1, 1, 1)
        _FlapRate ("每秒拍幾下", Float) = 5
        _FlapAngle ("拍動角度（弧度）", Float) = 1.1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _FlapRate, _FlapAngle;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = input.positionOS.xyz;
                float phase = dot(UNITY_MATRIX_M._m03_m23, float2(0.7, 1.3));
                float angle = (sin((_Time.y * _FlapRate + phase) * 6.2832) * 0.5 + 0.35) * _FlapAngle;
                float side = abs(p.x);
                p = float3(p.x * cos(angle), p.y + side * sin(angle), p.z);
                o.positionCS = TransformObjectToHClip(p);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
