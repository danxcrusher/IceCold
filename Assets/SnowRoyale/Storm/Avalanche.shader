// The front of the storm: clouds of powder snow that roll over each other like an avalanche, with lumps of snow
// that jump out in front. The graphics chip moves everything, so it costs the phone's brain nothing.
Shader "SnowRoyale/Avalanche"
{
    Properties
    {
        _Noise ("Drifts", 2D) = "gray" {}
        _Light ("Colour in the light", Color) = (0.97, 0.985, 1, 1)
        _Shade ("Colour underneath", Color) = (0.56, 0.67, 0.86, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+206" }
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
                half4 _Light;
                half4 _Shade;
            CBUFFER_END
            // Direction from the circle to the camera's spot, how wide the drawn piece is (both as angles), and the share of clouds drawn.
            float4 _AvalancheArc;
            // Height of the snow along the front.
            float _AvalancheGround[32];

            // Position is three random numbers. The four others: corner (two), size, and 1 for a lump instead of a cloud.
            struct Input { float3 seed : POSITION; float4 about : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float4 corner : TEXCOORD0; half3 look : TEXCOORD1; float2 up : TEXCOORD2; };

            Middle Vert(Input i)
            {
                Middle o;
                float lump = i.about.w, power = _StormCircle.w;
                // Every cloud is born, rolls and melts away again, each at its own moment.
                float age = _StormWind.w * lerp(0.42, 0.75, i.seed.y) * (1 + 0.5 * lump) + i.seed.y * 13;
                float life = frac(age), turn = floor(age);
                float where = frac(i.seed.x + turn * 0.618);
                // Fixed to the ground instead of the camera, so that it does not slide along when you walk.
                float share = frac(where - _AvalancheArc.x / _AvalancheArc.y) - 0.5;
                float angle = _AvalancheArc.x + share * _AvalancheArc.y;
                float2 outward = float2(cos(angle), sin(angle));

                // The big clouds are at the back. Everything rolls forward, into the safe circle.
                float back = i.seed.z * i.seed.z;
                float size = i.about.z * lerp(lerp(0.75, 1.9, back) * (0.45 + 0.75 * life) * (0.7 + 0.4 * power), 1, lump);
                float reach = lerp(lerp(0.8, 9, back) + 1.6 - 3.6 * life, 1.5 - life * (3 + 3.5 * i.seed.z), lump);
                float high = lerp(size * 0.45 + sin(life * 3.14) * lerp(0.6, 3.6, back) * (0.4 + 0.6 * power), 0.15 + life * (1 - life) * (4 + 6 * i.seed.y), lump);

                float slot = saturate(share + 0.5) * 31;
                float ground = lerp(_AvalancheGround[(int)slot], _AvalancheGround[min(31, (int)slot + 1)], frac(slot));
                float2 flat2 = _StormCircle.xy + outward * (_StormCircle.z + reach);
                float3 at = float3(flat2.x, ground + high, flat2.y);

                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                at += (right * i.about.x + up * i.about.y) * size;
                half fade = smoothstep(0, 0.18, life) * smoothstep(1, 0.6, life);
                o.look.x = lerp(fade * 0.97, step(0.02, life) * step(life, 0.97) * step(0.55, power + 0.3 * i.seed.y), lump);
                o.look.y = lump;
                // Low clouds sit in the shadow of the high ones.
                o.look.z = lerp(0.8, 1.1, saturate(high / 4));
                bool drawn = frac(i.seed.x * 71.3) < _AvalancheArc.z && o.look.x > 0.01;
                o.clip = drawn ? TransformWorldToHClip(at) : float4(0, 0, -1, 1);
                // The picture turns round, which looks like rolling.
                float roll = (i.seed.x - 0.5) * 2.5 + life * (i.seed.x > 0.5 ? 1.6 : -1.6);
                float2 c = i.about.xy;
                o.corner = float4(c, float2(c.x * cos(roll) - c.y * sin(roll), c.x * sin(roll) + c.y * cos(roll)) * 0.3 + i.seed.zx * 7);
                o.up = float2(-sin(roll), cos(roll)) * 0.07;
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half far = length(i.corner.xy);
                // Two sizes of folds. Comparing with a spot a little higher shows which side of a fold the light hits.
                half folds = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.corner.zw).r;
                half fine = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.corner.zw * 2.7 + 0.37).r;
                half above = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.corner.zw + i.up).r;
                half puffy = folds * 0.65 + fine * 0.35;
                // The rim is eaten away by the folds, so no two clouds have the same shape.
                half cloud = smoothstep(0.0, 0.16, (1 - far) * 1.15 - (1 - puffy) * 0.75);
                half ball = smoothstep(0.85, 0.7, far + (fine - 0.5) * 0.35);
                half lit = saturate(0.62 + 0.2 * i.corner.y + (folds - above) * 2.2 + (fine - 0.5) * 0.5) * i.look.z;
                lit = lerp(lit, 0.75 + 0.35 * i.corner.y, i.look.y);
                return half4(lerp(_Shade.rgb, _Light.rgb, saturate(lit)), lerp(cloud, ball, i.look.y) * i.look.x);
            }
            ENDHLSL
        }
    }
}
