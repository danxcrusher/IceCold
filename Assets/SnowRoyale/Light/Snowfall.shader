// Calm snow that falls everywhere. Like the storm's flakes, the graphics chip moves all of them.
Shader "SnowRoyale/Snowfall"
{
    Properties { _Color ("Colour", Color) = (1, 1, 1, 0.9) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+205" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "../Storm/Storm.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Input { float3 seed : POSITION; float4 about : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float2 corner : TEXCOORD0; half alpha : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                float3 box = float3(56, 14, 42);
                float3 middle = _StormEye.xyz + float3(0, 7, 0);
                float own = frac(i.seed.x * 91.7) * 6.28, time = _Time.y;
                float3 fallen = float3(-0.7, -1.5 - 0.6 * frac(i.seed.z * 37.1), 0.25) * time;
                float3 at = middle + (frac(i.seed + (fallen - middle) / box) - 0.5) * box;
                // Every flake swings its own way on the way down.
                at.xz += float2(sin(time * 1.3 + own), cos(time * 1.1 + own * 2)) * 0.35;
                float high = (at.y - _StormEye.y) / box.y;
                o.alpha = smoothstep(0, 0.08, high) * smoothstep(1, 0.8, high);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                at += (right * i.about.x + up * i.about.y) * i.about.z;
                o.clip = TransformWorldToHClip(at);
                o.corner = i.about.xy;
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                return half4(_Color.rgb, _Color.a * i.alpha * saturate(1 - dot(i.corner, i.corner)));
            }
            ENDHLSL
        }
    }
}
