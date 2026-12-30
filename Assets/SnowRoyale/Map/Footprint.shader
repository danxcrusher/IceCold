// Footprints pressed into the snow. All of them are one mesh, and each one fades by itself: the mesh only knows
// when a print was made, so nothing has to be updated while it fades.
Shader "SnowRoyale/Footprint"
{
    Properties
    {
        _Print ("Red: how deep, green: snow pushed up around it", 2D) = "black" {}
        _Life ("Seconds until a print is gone", Float) = 3
        _Fresh ("Seconds before it starts to fade", Float) = 0.6
        _Dark ("Colour in the print", Color) = (0.42, 0.52, 0.7, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Twice what is there times this colour: half grey changes nothing, darker is a hollow, lighter a rim.
            Blend DstColor SrcColor
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Print); SAMPLER(sampler_Print);
            CBUFFER_START(UnityPerMaterial)
                float4 _Print_ST;
                float _Life;
                float _Fresh;
                half4 _Dark;
            CBUFFER_END

            // The four numbers are: when it was made, how strong it is, and which way the sun shines across the print.
            struct Input { float3 position : POSITION; float2 uv : TEXCOORD0; float4 about : TEXCOORD1; };
            struct Middle { float4 clip : SV_POSITION; float4 uv : TEXCOORD0; half strength : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                float age = _Time.y - i.about.x;
                o.strength = saturate((_Life - age) / (_Life - _Fresh)) * i.about.y;
                o.uv = float4(i.uv, i.uv + i.about.zw);
                // A print that is gone is folded into one point, so it costs nothing to draw.
                o.clip = o.strength > 0 ? TransformObjectToHClip(i.position) : float4(0, 0, -1, 1);
                return o;
            }

            half4 Frag(Middle i) : SV_Target
            {
                half2 print = SAMPLE_TEXTURE2D(_Print, sampler_Print, i.uv.xy).rg;
                // The wall of the hollow on the sunny side is in shadow, and the wall across from it is lit.
                half wall = SAMPLE_TEXTURE2D(_Print, sampler_Print, i.uv.zw).r - print.r;
                half3 change = lerp(half3(1, 1, 1), _Dark.rgb, print.r * 0.75) + print.g * 0.1 + wall * 0.45;
                return half4(lerp(half3(1, 1, 1), change, i.strength) * 0.5, 1);
            }
            ENDHLSL
        }
    }
}
