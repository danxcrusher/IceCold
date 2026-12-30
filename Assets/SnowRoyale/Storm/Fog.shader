// Blowing snow over everything outside the safe circle: one big flat sheet that is drawn over the picture.
Shader "SnowRoyale/Storm Fog"
{
    Properties
    {
        _Noise ("Drifts", 2D) = "gray" {}
        _Thin ("Colour where it is thin", Color) = (0.24, 0.33, 0.52, 1)
        _Thick ("Colour where it is thick", Color) = (0.74, 0.82, 0.94, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+200" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Storm.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST;
                half4 _Thin;
                half4 _Thick;
            CBUFFER_END

            struct Middle { float4 clip : SV_POSITION; float2 world : TEXCOORD0; float4 drift : TEXCOORD1; };

            Middle Vert(float3 corner : POSITION)
            {
                Middle o;
                float3 at = corner + _StormEye.xyz + float3(0, 1, 0);
                o.world = at.xz;
                // Long drifts that race along with the wind, in two sizes and at two speeds.
                float2 along = float2(-0.952, 0.305), across = float2(0.305, 0.952);
                float2 p = float2(dot(at.xz, along), dot(at.xz, across));
                float blown = -_StormWind.x * 1.05;
                o.drift = float4((p.x - blown) / 46.0, p.y / 15.0, (p.x - blown * 0.6) / 27.0, p.y / 21.0 + blown * 0.004);
                o.clip = TransformWorldToHClip(at);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half snow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.drift.xy).r * 0.6 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.drift.zw).r * 0.4;
                // The edge is ragged, because the drifts push it in and out.
                half outside = smoothstep(0.0, 3.5, Outside(i.world) + (snow - 0.5) * 5.0);
                // Your own fighter always stays visible.
                half near = smoothstep(1.5, 9.0, distance(i.world, _StormMe.xz));
                half thick = smoothstep(0.42, 0.78, snow);
                half alpha = lerp(0.7, 0.95, thick) * (0.8 + 0.2 * _StormCircle.w) * lerp(0.6, 1, near);
                // The avalanche is tall, so it throws a shadow over the snow in front of it.
                half shadow = smoothstep(-6.5, 0.5, Outside(i.world)) * (0.3 + 0.25 * _StormCircle.w);
                half cover = outside * alpha;
                half3 colour = lerp(_Thin.rgb * 0.55, lerp(_Thin.rgb, _Thick.rgb, thick), saturate(cover * 1.4));
                return half4(colour, max(cover, shadow));
            }
            ENDHLSL
        }
    }
}
