// The small bars over the fighters' heads, with round ends at every length. The bar gets shorter by scaling it, and the
// shader reads that scale, so all bars can still be drawn together.
Shader "SnowRoyale/FighterBar"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        _Left ("Left end", Float) = 0
        _Long ("Full length", Float) = 1.2
        _Half ("Half the height", Float) = 0.07
        _Solid ("Solid", Range(0, 1)) = 1
        _Shine ("Shine", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+160" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Left, _Long, _Half;
                half _Solid, _Shine;
            CBUFFER_END

            struct Input { float3 at : POSITION; float2 uv : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                float4x4 m = GetObjectToWorldMatrix();
                // How much the bar was shortened, compared with its height.
                float scale = length(m._m00_m10_m20) / max(length(m._m01_m11_m21), 0.0001);
                o.clip = TransformObjectToHClip(i.at);
                o.uv = i.uv;
                o.at = float3((i.at.x - _Left) * scale, i.at.y, _Long * scale);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                float2 p = i.at.xy;
                float dot_ = max(fwidth(p.y), 0.0001);
                // Inside the round ends of the whole bar, and inside the round end of the part that is full.
                float whole = length(float2(p.x - clamp(p.x, _Half, _Long - _Half), p.y)) - _Half;
                float part = length(float2(p.x - min(p.x, i.at.z - _Half), p.y)) - _Half;
                half solid = saturate(0.5 - max(whole, part) / dot_) * _Solid;
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half v = p.y / _Half;
                color = color * (1 + _Shine * 0.6 * v) + smoothstep(0.35, 0, abs(v - 0.4)) * _Shine * 0.6;
                return half4(color, solid);
            }
            ENDHLSL
        }
    }
}
