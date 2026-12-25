// 墜月的血月（外殼、裂痕、核心、符文環）：不吃場景的光與霧（遠處的濃霧會把它洗成一片灰），明暗由固定方向的假光算，低面數的切面才看得出來。
// _BaseColor 是 HDR，執行期由 BerserkerCatMoon 用 MaterialPropertyBlock 逐片改；_Shade 0 = 完全不打光（裂痕、核心、符文環）。
Shader "BossFight/MoonShell"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [HDR][MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Shade ("Shade (0 = unlit)", Range(0, 1)) = 0.8
        _LightDir ("Fake light direction (world)", Vector) = (-0.45, 0.75, -0.5, 0)
        [HDR] _RimColor ("Rim", Color) = (0, 0, 0, 1)
        _RimPower ("Rim power", Range(0.5, 8)) = 3
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _LightDir;
                float4 _RimColor;
                float _Shade;
                float _RimPower;
                float _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float lit = saturate(dot(n, normalize(_LightDir.xyz)) * 0.6 + 0.4);
                float rim = pow(1.0 - saturate(dot(n, view)), _RimPower);
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                c *= lerp(1.0, lit, _Shade);
                c += _RimColor.rgb * (rim * _Shade);
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
