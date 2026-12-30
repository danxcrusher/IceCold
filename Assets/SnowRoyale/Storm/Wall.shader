// The front of the storm: a curtain of snow that is thick at the ground and torn at the top.
Shader "SnowRoyale/Storm Wall"
{
    Properties
    {
        _Noise ("Drifts", 2D) = "gray" {}
        _Color ("Colour", Color) = (0.9, 0.95, 1, 0.9)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+190" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Storm.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST;
                half4 _Color;
            CBUFFER_END

            struct Input { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float3 drift : TEXCOORD0; };

            Middle Vert(Input i)
            {
                Middle o;
                float3 at = TransformObjectToWorld(i.position);
                o.drift = float3((at.x - at.z) / 17.0 + _StormWind.x / 17.0, at.y / 9.0 + _StormWind.x / 40.0, i.uv.y);
                o.clip = TransformWorldToHClip(at);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half snow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.drift.xy).r;
                half high = saturate(i.drift.z);
                return half4(_Color.rgb, _Color.a * saturate((snow * 1.7 - high * 1.25)) * (0.6 + 0.4 * _StormCircle.w));
            }
            ENDHLSL
        }
    }
}
