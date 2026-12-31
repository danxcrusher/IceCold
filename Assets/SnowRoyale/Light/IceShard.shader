// Clear blue ice for flying shards and splinters. It needs no lamp: each flat side gets its own shade from the sun's
// direction, so the ice is easy to see on white snow and in blue shadows, also on the simplest phones.
Shader "SnowRoyale/Ice Shard"
{
    Properties
    {
        [HDR] _Deep ("Shaded sides", Color) = (0.01, 0.16, 0.75, 1)
        [HDR] _Bright ("Sunny sides", Color) = (0.3, 1.0, 1.9, 1)
        _Glint ("Sparkle", Range(0, 6)) = 1.6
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Bright;
                half _Glint;
            CBUFFER_END
            struct Input { float3 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Middle { float4 clip : SV_POSITION; half3 colour : TEXCOORD0; };

            // Flat sides have one shade each, so the corners can do all the work.
            Middle Vert(Input i)
            {
                Middle o;
                float3 world = TransformObjectToWorld(i.position);
                o.clip = TransformWorldToHClip(world);
                float3 normal = TransformObjectToWorldNormal(i.normal);
                float3 eye = normalize(GetWorldSpaceViewDir(world));
                float3 sun = normalize(_MainLightPosition.xyz);
                half lit = saturate(dot(normal, sun) * 0.6 + 0.4);
                half glint = pow(saturate(dot(reflect(-eye, normal), sun)), 12) * _Glint;
                o.colour = (lerp(_Deep.rgb, _Bright.rgb, lit * lit) + glint * half3(0.7, 0.9, 1)) * i.color.rgb;
                return o;
            }

            half4 Frag(Middle i) : SV_Target { return half4(i.colour, 1); }
            ENDHLSL
        }
    }
}
