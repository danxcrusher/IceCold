// Mist that lies on the snow, thick in the hollows and thin on the hills. It is made of layers above each other, so
// there is real depth in it: fighters stand in it and hills stick out. Sun, cloud shadows and shots light it up.
// Real volumetric fog follows every line of sight step by step, which phones cannot do with 30 fighters.
Shader "SnowRoyale/Mist"
{
    Properties
    {
        _Noise ("Drifts", 2D) = "gray" {}
        _Clouds ("Clouds", 2D) = "white" {}
        _Shade ("Colour in the shade", Color) = (0.5, 0.62, 0.86, 1)
        _Sun ("Colour in the sun", Color) = (1, 0.94, 0.84, 1)
        _Flash ("Colour of shots", Color) = (0.25, 0.6, 1, 1)
        _Power ("How thick", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+140" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "../Storm/Storm.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            TEXTURE2D_FLOAT(_GroundHeights);
            float4 _GroundHeightsSize;
            float4 _FlashLights[4];
            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_ST;
                float4 _Clouds_ST;
                half4 _Shade;
                half4 _Sun;
                half4 _Flash;
                half _Power;
            CBUFFER_END

            struct Middle { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float4 drift : TEXCOORD1; half2 thick : TEXCOORD2; };

            float Ground(int2 at) { return LOAD_TEXTURE2D_LOD(_GroundHeights, clamp(at, 0, (int)_GroundHeightsSize.x - 1), 0).r; }

            Middle Vert(float3 place : POSITION)
            {
                Middle o;
                // Every point stands on a point of the map's own grid, so the mist never swims when the camera moves.
                float cell = _GroundHeightsSize.y;
                float2 spot = floor(_StormEye.xz / cell) + place.xz;
                int2 grid = (int2)(spot + (_GroundHeightsSize.x - 1) * 0.5);
                float ground = Ground(grid);
                float around = (Ground(grid + int2(6, 0)) + Ground(grid - int2(6, 0)) + Ground(grid + int2(0, 6)) + Ground(grid - int2(0, 6))) * 0.25;
                o.world = float3(spot.x * cell, ground + place.y, spot.y * cell);
                float2 wind = _Time.y * float2(-0.9, 0.35);
                o.drift = float4((o.world.xz - wind) / 34, (o.world.zx + wind.yx * 0.6) / 19 + place.y * 0.23);
                // Cold air sinks, so it collects in hollows. It also gets thicker with distance.
                half hollow = saturate(0.55 + (around - ground) * 0.22);
                half far = saturate((o.world.z - _StormEye.z) / 26 + 0.45);
                half2 rim = smoothstep(1, 0.8, abs(place.xz) / float2(13, 10));
                o.thick = half2(hollow * (0.55 + 0.9 * far) * exp(-place.y * 0.42) * rim.x * rim.y, 0);
                o.clip = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half drift = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.drift.xy).r * 0.6 + SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.drift.zw).r * 0.4;
                half cloud = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, i.world.xz / 130 + _Time.y * float2(-0.011, 0.004)).r;
                // You always see yourself and whoever is close.
                half near = smoothstep(2, 10, distance(i.world.xz, _StormMe.xz));
                half thick = i.thick.x * smoothstep(0.3, 0.78, drift) * lerp(0.35, 1, near) * _Power;
                half sunny = smoothstep(0.4, 0.62, cloud);
                // Fine ice throws most of the light forward, so mist is brightest toward the sun.
                half3 view = normalize(i.world - _WorldSpaceCameraPos);
                half forward = pow(saturate(dot(view, _MainLightPosition.xyz) * 0.5 + 0.5), 3);
                half3 colour = lerp(_Shade.rgb, _Sun.rgb * (0.95 + forward), sunny) * thick;
                for (int n = 0; n < 4; n++)
                {
                    float3 to = i.world - _FlashLights[n].xyz;
                    colour += _Flash.rgb * (_FlashLights[n].w * (0.25 + thick * 2.5) / (1 + dot(to, to) * 0.9));
                }
                return half4(colour, thick);
            }
            ENDHLSL
        }
    }
}
