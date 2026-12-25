// 擲上天的刀後面的紅色螺旋：兩條帶子繞著直直的路徑，加中間一條細線。位置只由高度決定，畫 _Path.x（尾）到 _Path.y（刀）這一段。
// 頂點：POSITION = (沿著長度 0 尾..1 刀、左右 -1..1、亮度)、TEXCOORD0 = (起始角、半徑倍率、寬)
Shader "BossFight/Moon Sky Helix"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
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
            float4 _Centre; // xz = 路徑、w = 亮度
            float4 _Path;   // x 尾的高度、y 刀的高度、z 半徑、w 每公尺轉幾弧度
            half4 _Color, _Hot;
            struct Attributes { float3 p : POSITION; float3 a : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; };
            float3 At(float u, float3 a)
            {
                float y = lerp(_Path.x, _Path.y, u);
                float r = _Path.z * a.y * lerp(1.35, 0.25, u * u); // 越舊散得越開，靠近刀時收緊
                float s, c; sincos(a.x + y * _Path.w, s, c);
                return float3(_Centre.x + c * r, y, _Centre.z + s * r);
            }
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = At(v.p.x, v.a), ahead = At(v.p.x + 0.004, v.a);
                float3 side = normalize(cross(ahead - p + float3(0, 1e-4, 0), p - _WorldSpaceCameraPos));
                float taper = sqrt(v.p.x) * saturate((1 - v.p.x) * 14 + 0.3);
                p += side * v.p.y * v.a.z * taper;
                o.positionCS = TransformWorldToHClip(p);
                o.color = lerp(_Color.rgb, _Hot.rgb, pow(v.p.x, 14)) * v.p.z * sqrt(v.p.x) * _Centre.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(i.color, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
