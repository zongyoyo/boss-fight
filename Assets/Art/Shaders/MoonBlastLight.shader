// 墜月爆炸的光：刀痕、光刃、閃光星、吸入的黑環、地上的裂紋與焦痕。邊緣是硬的兩段色（白芯、紅邊），不用柔邊貼圖；不吃霧。
Shader "BossFight/Moon Blast Light"
{
    Properties
    {
        [KeywordEnum(Solid, Blade, Cut, Board, Ground)] _Shape ("形狀", Float) = 0
        [HDR] _Hot ("芯", Color) = (9, 7.8, 7, 1)
        [HDR] _Red ("邊", Color) = (4, 0.15, 0.1, 1)
        _Core ("芯佔幾成寬", Range(0, 1)) = 0.5
        _Alpha ("蓋住後面多少", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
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
            #pragma shader_feature_local _SHAPE_SOLID _SHAPE_BLADE _SHAPE_CUT _SHAPE_BOARD _SHAPE_GROUND
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Hot, _Red;
                float4 _Origin;
                float _Core, _Alpha, _Fade, _T, _Length, _Width, _Head, _Front, _Trail, _Drain, _Heat, _Dark;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float4 uv : TEXCOORD0; float4 extra : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 uv : TEXCOORD1; };

            Varyings Vert(Attributes i)
            {
                Varyings o; float3 w; o.uv = i.uv;
            #if defined(_SHAPE_BLADE)
                // positionOS = 軸的方向；extra = 長度、寬、側（-1..1）、延遲；uv.y = 沿著軸 0..1；每片各自長出來、再收成一條線
                float age = max(0, _T - i.extra.w), grow = 1 - exp(-age * 34), thin = 1 - smoothstep(0.05, 0.3, age);
                float3 c = _Origin.xyz + i.positionOS * i.uv.y * i.extra.x * grow * _Length;
                float3 side = normalize(cross(i.positionOS, _WorldSpaceCameraPos - c));
                w = c + side * i.extra.z * i.extra.y * thin * _Width;
            #elif defined(_SHAPE_CUT)
                w = TransformObjectToWorld(float3(i.positionOS.x, i.positionOS.y + i.extra.x * _Width, 0));
            #elif defined(_SHAPE_BOARD)
                w = _Origin.xyz + (UNITY_MATRIX_V[0].xyz * i.positionOS.x + UNITY_MATRIX_V[1].xyz * i.positionOS.y) * _Length;
            #elif defined(_SHAPE_GROUND)
                w = _Origin.xyz + i.positionOS;
            #else
                w = TransformObjectToWorld(i.positionOS);
            #endif
                o.positionWS = w; o.positionCS = TransformWorldToHClip(w); return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
            #if defined(_SHAPE_GROUND)
                // uv = 離中線 0..1、離中心 (m)（-1 = 焦痕）、亂數
                float h, dark;
                if (i.uv.y < 0) { h = _Heat - i.uv.z * 0.4 - i.uv.x * 0.25; dark = _Dark; }
                else
                {
                    float past = _Front - i.uv.y;
                    h = past > 0 ? exp(-past / (i.uv.w > 0.5 ? _Trail * 0.28 : _Trail)) : 0; dark = past > 0 && i.uv.w < 0.5 ? _Dark : 0;
                    if (i.uv.w > 0.5) h = h * 1.25 - i.uv.z * 0.35;
                    float drain = i.uv.y - _Drain; h = max(h, drain > 0 && _Drain > 0 ? 0.85 * exp(-drain * 0.9) : 0);
                    h *= i.uv.x < _Core ? 1 : 0.6;
                }
                h = floor(saturate(h) * 8 + 0.5) / 8;
                half3 g = lerp(_Red.rgb * smoothstep(0.05, 0.6, h), _Hot.rgb, smoothstep(0.65, 0.95, h));
                return half4(g, max(dark * 0.75, saturate(h * 3)));
            #else
                #if defined(_SHAPE_CUT)
                    clip(_Head - i.uv.y);
                #endif
                half3 c = i.uv.x < _Core ? _Hot.rgb : _Red.rgb;
                #if defined(_SHAPE_SOLID)
                    float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                    c = _Hot.rgb * (0.45 + 0.55 * floor(abs(n.y * 0.6 + n.x * 0.5) * 4 + 0.5) / 4); c = lerp(c, _Red.rgb, step(_Core, i.uv.x) * 0.7);
                #endif
                return half4(c * _Fade, _Alpha * _Fade);
            #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
