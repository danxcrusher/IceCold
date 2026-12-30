// A shadow that was painted ahead of time and lies on the snow. Much cheaper than real ones.
Shader "SnowRoyale/Painted Shadow"
{
    Properties
    {
        _Shapes ("Shapes", 2D) = "black" {}
        _Grid ("Shapes across, down, and the empty rim", Vector) = (16, 5, 0.012, 0)
        _Color ("Colour", Color) = (0.13, 0.23, 0.45, 0.5)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Shapes); SAMPLER(sampler_Shapes);
            CBUFFER_START(UnityPerMaterial)
                float4 _Shapes_ST;
                float4 _Grid;
                half4 _Color;
            CBUFFER_END
            struct Input { float3 position : POSITION; float4 uv : TEXCOORD0; };
            struct Middle { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; };

            Middle Vert(Input i)
            {
                Middle o;
                float3 world = TransformObjectToWorld(i.position);
                o.clip = TransformWorldToHClip(world);
                // Pretends to be a little closer to the camera, so small bumps in the snow do not cut holes into it.
                float4 closer = TransformWorldToHClip(world + normalize(_WorldSpaceCameraPos - world) * 0.18);
                o.clip.z = closer.z / closer.w * o.clip.w;
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                float2 at = (i.uv.zw + clamp(i.uv.xy, _Grid.z, 1 - _Grid.z)) / _Grid.xy;
                return half4(_Color.rgb, _Color.a * SAMPLE_TEXTURE2D(_Shapes, sampler_Shapes, at).r);
            }
            ENDHLSL
        }
    }
}
