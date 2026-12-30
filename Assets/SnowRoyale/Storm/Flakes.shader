// Every snowflake of the storm in one mesh. The graphics chip moves them, so they cost the phone's brain nothing.
// They fly through a box round the camera. One that leaves on one side comes back on the other.
Shader "SnowRoyale/Storm Flakes"
{
    Properties { _Color ("Colour", Color) = (1, 1, 1, 0.95) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+210" }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            // Position is a random place in the box. The four numbers: corner (two), size, and layer.
            struct Input { float3 seed : POSITION; float4 about : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float2 corner : TEXCOORD0; half alpha : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                float close = i.about.w;
                // Far flakes fill the air above the snow. Close ones pass near the camera, so they look big and quick.
                float3 box = lerp(float3(64, 11, 46), float3(26, 9, 17), close);
                float3 middle = lerp(_StormEye.xyz + float3(0, 4.5, 0), lerp(_StormEye.xyz, _WorldSpaceCameraPos, 0.55), close);
                float hurry = 0.8 + 0.4 * frac(i.seed.x * 91.7);
                float3 at = i.seed + (_StormWind.xyz * hurry - middle) / box;
                at = middle + (frac(at) - 0.5) * box;
                // Gusts push whole groups of flakes up and down together.
                at.y += sin(at.x * 0.35 + _StormWind.x * 0.11) * cos(at.z * 0.27 + _StormWind.x * 0.07) * 1.2;

                // What matters is where the flake seems to be on the ground, seen from the camera.
                float3 look = at - _WorldSpaceCameraPos;
                float2 ground = _WorldSpaceCameraPos.xz + look.xz * ((_WorldSpaceCameraPos.y - _StormEye.y) / max(0.1, -look.y));
                float seen = saturate((Outside(ground) + 3.0) / 6.0);
                // In a weak storm some flakes stay away.
                seen *= step(frac(i.seed.y * 57.3), 0.45 + 0.55 * _StormCircle.w);

                float3 wind = normalize(float3(-1, -0.28, 0.32));
                float3 side = normalize(cross(wind, look));
                float size = i.about.z * step(0.02, seen);
                float stretch = lerp(10, 5, close) * (0.6 + 0.6 * _StormCircle.w);
                at += (wind * i.about.x * stretch + side * i.about.y) * size;
                o.clip = TransformWorldToHClip(at);
                o.corner = i.about.xy;
                o.alpha = seen * lerp(1, 0.55, close);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half soft = saturate(1 - dot(i.corner, i.corner));
                return half4(_Color.rgb, _Color.a * i.alpha * soft);
            }
            ENDHLSL
        }
    }
}
