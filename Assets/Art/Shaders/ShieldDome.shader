// 大迴旋安全圈的護罩：半透明的低面數半球。整片面同一個亮度（切面），邊緣比較亮；衝擊波打過來時朝著它的那一面亮起來、往後掃過去。
// 頂點：NORMAL = 這一面的法線、TEXCOORD0.x = 亂數。_Level = (撐起來多少, 被打中亮多少)，_From = 衝擊波來的方向（水平）。
Shader "BossFight/Shield Dome"
{
    Properties
    {
        [HDR] _Color ("Face", Color) = (0.1, 0.55, 0.9, 1)
        [HDR] _Edge ("Edge", Color) = (0.9, 2.6, 3.6, 1)
        [HDR] _Hit ("Hit", Color) = (0.3, 1, 1.5, 1)
        _Alpha ("Alpha", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Edge, _Hit;
                float _Alpha;
            CBUFFER_END
            float4 _Level, _From;

            struct Attributes { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 world : TEXCOORD1; float3 look : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.p);
                o.positionCS = TransformWorldToHClip(o.world);
                o.n = v.n;
                o.look = float3(v.uv.x, v.p.y, v.uv.y);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n), view = GetWorldSpaceNormalizeViewDir(i.world);
                float rim = pow(1 - abs(dot(n, view)), 2.2);
                float facet = 0.55 + 0.45 * i.look.x;
                float foot = pow(saturate(1 - i.look.y), 3);
                float toward = dot(normalize(float3(n.x, 0.25 * n.y, n.z)), _From.xyz) * 0.5 + 0.5; // 1 = 正對衝擊波
                float swept = saturate(1 - abs((1 - _Level.y) * 1.5 - (1 - toward)) * 2.6) * saturate(_Level.y * 3);
                float line01 = i.look.z; // 切面的邊線
                float3 c = _Color.rgb * facet * _Alpha + _Edge.rgb * (rim * 0.5 + foot * 0.4 + line01 * 0.16) + _Hit.rgb * swept * (0.35 + 0.65 * facet);
                float a = saturate(_Alpha * facet + rim * 0.35 + foot * 0.25 + swept * 0.55);
                return half4(c * _Level.x, a * _Level.x);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
