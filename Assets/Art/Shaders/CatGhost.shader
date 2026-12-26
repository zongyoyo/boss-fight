// OIIA 貓的幻影與第二階段的殘影：半透明的切面玻璃，看得到花紋、邊緣發亮。先寫一次深度再上色，身體裡面的面不會透出來疊成一團。
// _BaseColor 是 HDR，由 BossPhantom、BossPhaseVisual 用 MaterialPropertyBlock 改，a 是濃度。不吃場景的光與霧。
Shader "BossFight/CatGhost"
{
    Properties
    {
        [MainTexture] _BaseMap ("Fur", 2D) = "white" {}
        [HDR][MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 0.5)
        _Fur ("Fur pattern", Range(0, 1)) = 1
        _Rim ("Rim strength", Range(0, 6)) = 2.2
        _RimPower ("Rim power", Range(0.5, 8)) = 2.2
        _Facet ("Facet contrast", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float _Fur;
            float _Rim;
            float _RimPower;
            float _Facet;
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

        half4 Depth(Varyings i) : SV_Target
        {
            clip(_BaseColor.a - 0.02);
            return 0;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float3 n = normalize(i.normalWS);
            float rim = pow(1.0 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.positionWS))), _RimPower);
            float facet = lerp(1.0, saturate(dot(n, normalize(float3(-0.4, 0.8, -0.45))) * 0.5 + 0.5) * 1.5, _Facet);
            float fur = dot(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb, float3(0.3, 0.55, 0.15));
            float body = lerp(1.0, fur * fur * 2.4, _Fur) * facet;
            float3 c = _BaseColor.rgb * (body + rim * _Rim);
            return half4(c, saturate(_BaseColor.a * (0.55 + 0.45 * body + rim)));
        }
        ENDHLSL

        Pass
        {
            Name "DepthFirst"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
