// The ground of the big map: the snow picture everywhere, and the ice picture on the lake.
// A small picture of the whole map says where the ice is, and shades the mountains a little so they stand out.
Shader "SnowRoyale/Ground"
{
    Properties
    {
        _Macro ("Whole map: red shade, green ice, blue patches", 2D) = "white" {}
        _Snow ("Snow", 2D) = "white" {}
        _Ice ("Ice", 2D) = "white" {}
        _MapSize ("Map size in metres", Float) = 600
        _SnowTile ("Snow picture size in metres", Float) = 7.5
        _IceTile ("Ice picture size in metres", Float) = 18
        _Shade ("Colour of the darkest snow", Color) = (0.68, 0.77, 0.92, 1)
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
            TEXTURE2D(_Ice); SAMPLER(sampler_Ice);
            CBUFFER_START(UnityPerMaterial)
                float4 _Macro_ST;
                float4 _Snow_ST;
                float4 _Ice_ST;
                float _MapSize;
                float _SnowTile;
                float _IceTile;
                half4 _Shade;
            CBUFFER_END

            struct Input { float4 position : POSITION; float3 normal : NORMAL; };
            struct Middle { float4 clip : SV_POSITION; float2 world : TEXCOORD0; half3 light : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                float3 world = TransformObjectToWorld(i.position.xyz);
                half3 normal = TransformObjectToWorldNormal(i.normal);
                Light sun = GetMainLight();
                o.clip = TransformWorldToHClip(world);
                o.world = world.xz;
                o.light = SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction));
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half3 map = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, i.world / _MapSize + 0.5).rgb;
                // The same picture twice, one bigger and turned, taking turns in patches so the repeat is hard to see.
                float2 turned = float2(i.world.x * 0.8 - i.world.y * 0.6, i.world.x * 0.6 + i.world.y * 0.8);
                half3 snow = lerp(SAMPLE_TEXTURE2D(_Snow, sampler_Snow, i.world / _SnowTile).rgb,
                                  SAMPLE_TEXTURE2D(_Snow, sampler_Snow, turned / (_SnowTile * 1.4)).rgb, map.b);
                half3 ice = SAMPLE_TEXTURE2D(_Ice, sampler_Ice, i.world / _IceTile).rgb;
                // Light lumps of snow reach further onto the ice than the dark hollows, so the shore is not a plain line.
                half lake = smoothstep(0.42, 0.62, map.g - (snow.g - 0.75) * 0.5);
                half3 color = lerp(snow * lerp(_Shade.rgb, 1, map.r), ice, lake);
                return half4(color * i.light, 1);
            }
            ENDHLSL
        }
    }
}
