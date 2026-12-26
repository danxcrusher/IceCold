// Snow for the big map: one photo of the whole map, sharpened up close by small repeating pictures.
// Vertex colour red shows rock, green shows ice.
Shader "SnowRoyale/Ground"
{
    Properties
    {
        _Macro ("Whole map picture", 2D) = "white" {}
        _Snow ("Snow close up (grey is neutral)", 2D) = "gray" {}
        _Rock ("Rock close up (grey is neutral)", 2D) = "gray" {}
        _MapSize ("Map size in metres", Float) = 600
        _SnowTile ("Snow picture size in metres", Float) = 24
        _RockTile ("Rock picture size in metres", Float) = 26
        _Detail ("Snow close up strength", Range(0, 1.5)) = 0.35
        _RockDetail ("Rock close up strength", Range(0, 1.5)) = 1.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Macro); SAMPLER(sampler_Macro);
            TEXTURE2D(_Snow); SAMPLER(sampler_Snow);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            CBUFFER_START(UnityPerMaterial)
                float4 _Macro_ST;
                float4 _Snow_ST;
                float4 _Rock_ST;
                float _MapSize;
                float _SnowTile;
                float _RockTile;
                float _Detail;
                float _RockDetail;
            CBUFFER_END

            struct Input { float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Middle { float4 clip : SV_POSITION; float2 world : TEXCOORD0; half3 light : TEXCOORD1; half2 kind : TEXCOORD2; };

            Middle Vert(Input i)
            {
                Middle o;
                float3 world = TransformObjectToWorld(i.position.xyz);
                half3 normal = TransformObjectToWorldNormal(i.normal);
                Light sun = GetMainLight();
                o.clip = TransformWorldToHClip(world);
                o.world = world.xz;
                o.light = SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction));
                o.kind = i.color.rg;
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, i.world / _MapSize + 0.5).rgb;
                // Two sizes of the same picture, one turned, so the repeat is hard to see.
                float2 turned = float2(i.world.x * 0.8 - i.world.y * 0.6, i.world.x * 0.6 + i.world.y * 0.8);
                half snow = SAMPLE_TEXTURE2D(_Snow, sampler_Snow, i.world / _SnowTile).r
                          + SAMPLE_TEXTURE2D(_Snow, sampler_Snow, turned / (_SnowTile * 2.7)).r - 1.0;
                half rock = SAMPLE_TEXTURE2D(_Rock, sampler_Rock, turned / _RockTile).r * 2.0 - 1.0;
                half detail = lerp(snow * _Detail, rock * _RockDetail, i.kind.x) * (1.0 - 0.8 * i.kind.y);
                color *= max(0.15, 1.0 + detail);
                return half4(color * i.light, 1);
            }
            ENDHLSL
        }
    }
}
