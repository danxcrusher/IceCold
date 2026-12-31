// A soft round light that is added to the picture. Its middle is much brighter than white, so it glows.
Shader "SnowRoyale/Glow"
{
    Properties { _Power ("How bright", Range(0, 12)) = 5 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+180" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Covers a little too, or its colour would be lost on white snow.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Power;
            CBUFFER_END
            struct Input { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; half4 color : COLOR; float2 at : TEXCOORD0; };

            Middle Vert(Input i)
            {
                Middle o;
                o.clip = TransformObjectToHClip(i.position);
                o.color = i.color;
                o.at = i.uv * 2 - 1;
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half rim = saturate(1 - dot(i.at, i.at));
                half soft = rim * rim * i.color.a;
                half core = soft * soft * soft * soft;
                half3 light = i.color.rgb * (soft * 0.95 + core * _Power) + core * 0.6;
                return half4(light, soft * 0.95 * max(max(i.color.r, i.color.b), 0.2));
            }
            ENDHLSL
        }
    }
}
