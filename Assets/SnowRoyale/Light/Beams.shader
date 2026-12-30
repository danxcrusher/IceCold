// Sunbeams: where the sun comes through a gap in the clouds, the ice dust in the air lights up.
// Real volumetric light checks many points along every line of sight, which is far too slow for phones. Here each
// beam is one soft strip that leans toward the sun. The same clouds darken the snow, so beams land on sunny spots.
Shader "SnowRoyale/Sunbeams"
{
    Properties
    {
        _Clouds ("Clouds", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 0.93, 0.78, 1)
        _Power ("How bright", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+150" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Mostly added light, but it also covers a little, or it could not be seen on white snow.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "../Storm/Storm.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                float4 _Clouds_ST;
                half4 _Color;
                half _Power;
            CBUFFER_END

            // Position is a random place, and the four numbers are: corner (two), width in metres, brightness.
            struct Input { float3 seed : POSITION; float4 about : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float2 corner : TEXCOORD0; half bright : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                float3 box = float3(68, 1, 50);
                float3 foot = _StormEye.xyz + (frac(i.seed - _StormEye.xyz / box) - 0.5) * box;
                foot.y = _StormEye.y - 1;
                float3 up = _MainLightPosition.xyz;
                float3 side = normalize(cross(up, foot - _WorldSpaceCameraPos));
                float3 at = foot + up * (i.about.y * 22) + side * (i.about.x * i.about.z * (1 - 0.25 * i.about.y));
                half cloud = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, foot.xz / 130 + _Time.y * float2(-0.011, 0.004), 0).r;
                half2 rim = smoothstep(0.5, 0.36, abs(foot.xz - _StormEye.xz) / box.xz);
                // No sun inside the snowstorm.
                o.bright = smoothstep(0.42, 0.6, cloud) * i.about.w * rim.x * rim.y * saturate(-Outside(foot.xz) / 8);
                o.clip = o.bright > 0.01 ? TransformWorldToHClip(at) : float4(0, 0, -1, 1);
                o.corner = i.about.xy;
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half across = 1 - i.corner.x * i.corner.x;
                half along = smoothstep(0.02, 0.4, i.corner.y) * (1 - i.corner.y);
                half glow = _Power * i.bright * across * across * along;
                return half4(_Color.rgb * glow, glow * 0.8);
            }
            ENDHLSL
        }
    }
}
