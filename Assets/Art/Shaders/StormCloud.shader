// 雷雲：不吃場景的霧（霧會把 30 m 外的雲洗成一片平的灰），改用自己的遠近淡化。
// 顏色由面的朝向決定：雲底暗、側面中、朝上被月光照亮；遠雷閃的時候（StormLightning 寫的全域值 _StormFlash）從那個方向被照亮。
Shader "BossFight/Storm Cloud"
{
    Properties
    {
        _UnderColor ("雲底", Color) = (0.05, 0.06, 0.09, 1)
        _SideColor ("側面", Color) = (0.12, 0.15, 0.21, 1)
        _TopColor ("朝上（月光）", Color) = (0.3, 0.37, 0.5, 1)
        [HDR] _FlashColor ("遠雷照亮的顏色", Color) = (0.9, 0.95, 1.3, 1)
        _HazeNear ("開始淡進霧色的距離 (m)", Float) = 30
        _HazeFar ("淡到最濃的距離 (m)", Float) = 90
        _Haze ("最濃時的比例", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _UnderColor, _SideColor, _TopColor, _FlashColor;
            float _HazeNear, _HazeFar, _Haze;
        CBUFFER_END
        float4 _StormFlash; // xyz = 場地看過去的閃電方向，w = 亮度 0..1
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                half3 color = n.y < 0 ? lerp(_SideColor.rgb, _UnderColor.rgb, saturate(-n.y * 1.3)) : lerp(_SideColor.rgb, _TopColor.rgb, n.y);
                color *= 0.85 + 0.3 * saturate(dot(n, _MainLightPosition.xyz) * 0.5 + 0.5);
                float haze = smoothstep(_HazeNear, _HazeFar, distance(input.positionWS, _WorldSpaceCameraPos)) * _Haze;
                color = lerp(color, unity_FogColor.rgb, haze);
                float facing = saturate(dot(n, _StormFlash.xyz) * 0.35 + 0.5);
                color += _FlashColor.rgb * _StormFlash.w * facing * lerp(1, 0.6, haze);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
