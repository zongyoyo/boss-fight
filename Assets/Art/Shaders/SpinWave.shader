// 大迴旋的衝擊波：一圈往旋轉方向倒的浪。整片面同一個顏色（低面數），越靠浪尖越熱；不吃場景的光與霧。
// 頂點：TEXCOORD0 = (這一面的熱度 0..1, 亂數)。_Guard = 安全圈的位置與半徑：圈裡與圈後面的浪不畫（被護罩擋開）。_Heat = 剛落地最熱、掃到場邊變冷。
Shader "BossFight/Spin Wave"
{
    Properties
    {
        [HDR] _Deep ("Deep", Color) = (0.1, 0.012, 0.016, 1)
        [HDR] _Red ("Red", Color) = (1.9, 0.1, 0.06, 1)
        [HDR] _Hot ("Hot", Color) = (7, 3.2, 2.2, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Red, _Hot;
            CBUFFER_END
            float4 _Guard;
            float _Heat;

            struct Attributes { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; nointerpolation float2 look : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.p);
                o.positionCS = TransformWorldToHClip(o.world);
                o.look = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 圈本身與它後面的影子（從場地中央看過去）
                float2 centre = TransformObjectToWorld(float3(0, 0, 0)).xz, g = _Guard.xz - centre, p = i.world.xz - centre;
                float reach = max(length(g), 0.001);
                float2 dir = g / reach;
                float along = dot(p, dir), side = abs(p.x * dir.y - p.y * dir.x);
                clip(min(length(p - g) - _Guard.w, max(side - _Guard.w * max(along, 0) / reach, reach - along)));
                float heat = saturate(i.look.x * (0.55 + 0.9 * _Heat) + (i.look.y - 0.5) * 0.18);
                float3 c = heat < 0.5 ? lerp(_Deep.rgb, _Red.rgb, heat * 2) : lerp(_Red.rgb, _Hot.rgb, heat * 2 - 1);
                return half4(c * (0.6 + 0.6 * _Heat), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
