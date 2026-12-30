// The ground of the big map: the snow picture everywhere, and the ice picture on the lake.
// A picture made of noise tilts the surface a little at every spot (a normal map), so the sun shows every bump.
// Soft snow is rough: it spreads the light and only glitters. Ice is smooth, so the sun shines back from it.
Shader "SnowRoyale/Ground"
{
    Properties
    {
        _Macro ("Whole map: red shade, green ice, blue patches, alpha deep snow", 2D) = "white" {}
        _Snow ("Snow", 2D) = "white" {}
        _Ice ("Ice", 2D) = "white" {}
        _Bumps ("Bumps: red and green tilt, blue how icy the crust is", 2D) = "gray" {}
        _Clouds ("Clouds that drift over the sun", 2D) = "white" {}
        [NoScaleOffset] _Sky ("The sky, which the ice mirrors", Cube) = "black" {}
        _MapSize ("Map size in metres", Float) = 600
        _SnowTile ("Snow picture size in metres", Float) = 7.5
        _IceTile ("Ice picture size in metres", Float) = 18
        _BumpTile ("Bump picture size in metres", Float) = 9
        _Bump ("How strong the bumps are", Range(0, 2)) = 0.55
        _Shine ("How much crusty snow shines", Range(0, 1)) = 0.16
        _IceShine ("How much ice shines", Range(0, 2)) = 0.7
        _Glitter ("How bright the glitter is", Range(0, 2)) = 0.7
        _Shade ("Colour of the darkest snow", Color) = (0.68, 0.77, 0.92, 1)
        _Fresh ("Colour of deep fresh snow", Color) = (0.95, 0.975, 1, 1)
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
            // Slow phones leave out the small extras. FramePace decides.
            #pragma multi_compile_fragment _ SNOW_PLAIN
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Macro); SAMPLER(sampler_Macro);
            TEXTURE2D(_Snow); SAMPLER(sampler_Snow);
            TEXTURE2D(_Ice); SAMPLER(sampler_Ice);
            TEXTURE2D(_Bumps); SAMPLER(sampler_Bumps);
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            TEXTURECUBE(_Sky); SAMPLER(sampler_Sky);
            // What stands on the ice, seen upside down. IceMirror draws it on strong devices only.
            TEXTURE2D(_IceMirror); SAMPLER(sampler_IceMirror);
            half _IceMirrorOn;
            CBUFFER_START(UnityPerMaterial)
                float4 _Macro_ST;
                float4 _Snow_ST;
                float4 _Ice_ST;
                float4 _Bumps_ST;
                float4 _Clouds_ST;
                float _MapSize;
                float _SnowTile;
                float _IceTile;
                float _BumpTile;
                half _Bump;
                half _Shine;
                half _IceShine;
                half _Glitter;
                half4 _Shade;
                half4 _Fresh;
            CBUFFER_END

            struct Input { float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Middle { float4 clip : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half4 sky : TEXCOORD2; };

            Middle Vert(Input i)
            {
                Middle o;
                o.world = TransformObjectToWorld(i.position.xyz);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.clip = TransformWorldToHClip(o.world);
                // Less of the sky reaches into a hollow, so hollows are darker (ambient occlusion, worked out by MapBuilder).
                o.sky = half4(SampleSH(o.normal), i.color.b);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                float2 spot = i.world.xz;
                half4 map = SAMPLE_TEXTURE2D(_Macro, sampler_Macro, spot / _MapSize + 0.5);
                // The same picture twice, one bigger and turned, taking turns in patches so the repeat is hard to see.
                float2 turned = float2(spot.x * 0.8 - spot.y * 0.6, spot.x * 0.6 + spot.y * 0.8);
                half3 snow = lerp(SAMPLE_TEXTURE2D(_Snow, sampler_Snow, spot / _SnowTile).rgb,
                                  SAMPLE_TEXTURE2D(_Snow, sampler_Snow, turned / (_SnowTile * 1.4)).rgb, map.b);
                half3 ice = SAMPLE_TEXTURE2D(_Ice, sampler_Ice, spot / _IceTile).rgb;
                // Light lumps of snow reach further onto the ice than the dark hollows, so the shore is not a plain line.
                half lake = smoothstep(0.42, 0.62, map.g - (snow.g - 0.75) * 0.5);
                half deep = map.a * (1 - lake);

                // Small ripples, and the same again much bigger.
                half3 bump = SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, spot / _BumpTile).rgb;
                half2 tilt = bump.rg - 0.5;
                #ifndef SNOW_PLAIN
                tilt += (SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, spot / (_BumpTile * 3.3) + 0.37).rg - 0.5) * 1.3;
                #endif
                // Fresh deep snow is soft and round, and ice is nearly flat.
                tilt *= 2 * _Bump * (1 - 0.35 * deep) * (1 - 0.97 * lake);
                half3 normal = normalize(i.normal + half3(tilt.x, 0, tilt.y));

                #if defined(_MAIN_LIGHT_SHADOWS)
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half shadow = sun.shadowAttenuation;
                #else
                Light sun = GetMainLight();
                half shadow = 1;
                #endif
                #ifndef SNOW_PLAIN
                half cloud = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, spot / 130 + _Time.y * float2(-0.011, 0.004)).r;
                shadow *= lerp(0.66, 1, smoothstep(0.34, 0.6, cloud));
                #endif
                half lit = dot(normal, sun.direction);
                // Light sinks into snow and comes out again a little further on (subsurface scattering). Blue gets
                // furthest, so the edge of every shadow in the snow is soft and blue. Clear ice lets even more through.
                half3 reach = lerp(half3(0.03, 0.1, 0.24), half3(0.1, 0.3, 0.45), lake);
                half3 direct = saturate((lit + reach) / (1 + reach)) * lerp(half3(0, 0.02, 0.07), 1, shadow);
                half open = i.sky.a;
                half3 light = i.sky.rgb * (open * (0.8 + 0.2 * normal.y)) + sun.color * direct * lerp(0.75 + 0.25 * open, 1, lake);

                // Not pure white, so white yetis, flakes and sunbeams stand out from it.
                snow = lerp(snow, _Fresh.rgb, deep * 0.6) * 0.86;
                half3 color = lerp(snow * lerp(_Shade.rgb, 1, map.r), ice, lake) * light;

                #ifndef SNOW_PLAIN
                half3 view = normalize(_WorldSpaceCameraPos - i.world);
                half back = saturate(dot(normal, normalize(sun.direction + view)));
                // A rough surface gives a wide, weak shine and a smooth one gives a small, bright one.
                half shine = pow(back, lerp(22, 120, lake)) * lerp(_Shine * bump.b, _IceShine * ice.g, lake);
                // Single crystals that face you flash, and go out again when the camera moves.
                float2 grain = floor(spot * 17);
                float chance = frac(sin(dot(grain, float2(12.9898, 78.233)) * 0.1) * 4375.85);
                float flash = frac(chance * 61.7 + dot(_WorldSpaceCameraPos.xz, float2(0.21, 0.17)));
                half glitter = step(0.982, chance) * smoothstep(0.75, 1, flash) * saturate(lit) * (1 - lake);
                color += sun.color * ((shine + glitter * _Glitter) * shadow);

                // Smooth ice is a mirror, and white scratched ice hardly is one.
                half3 mirror = SAMPLE_TEXTURECUBE_LOD(_Sky, sampler_Sky, reflect(-view, normal), 1.5).rgb;
                if (_IceMirrorOn > 0)
                {
                    // The mirror picture is stored back to front, see IceMirror.
                    float2 at = GetNormalizedScreenSpaceUV(i.clip) + tilt * 0.25;
                    half4 stands = SAMPLE_TEXTURE2D(_IceMirror, sampler_IceMirror, float2(1 - at.x, at.y));
                    mirror = lerp(mirror, stands.rgb, stands.a);
                }
                color = lerp(color, mirror, lake * _IceShine * (0.62 - 0.4 * ice.r));
                #endif
                return half4(color, 1);
            }
            ENDHLSL
        }
        // Only used on strong devices, where the darker corners (ambient occlusion) need to know how far away things are.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half Frag(float4 clip : SV_POSITION) : SV_Target { return clip.z; }
            ENDHLSL
        }
    }
}
