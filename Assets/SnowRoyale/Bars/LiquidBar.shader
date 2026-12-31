// The health bar on the screen: a glass tube with liquid in it. The surface has small waves that get bigger after a hit,
// and the health that was just lost stays bright for a moment.
Shader "SnowRoyale/LiquidBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Liquid ("Liquid", Color) = (0.25, 0.85, 0.45, 1)
        _Glass ("Empty glass", Color) = (0.04, 0.08, 0.17, 0.8)
        _Size ("Width and height", Vector) = (420, 34, 0, 0)
        _Fill ("Full", Range(0, 1)) = 1
        _Late ("Lost a moment ago", Range(0, 1)) = 1
        _Slosh ("Waves", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [unity_GUIZTestMode]
            Cull Off
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            fixed4 _Liquid, _Glass;
            float4 _Size;
            float _Fill, _Late, _Slosh;

            struct Input { float4 at : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Middle { float4 clip : SV_POSITION; float2 at : TEXCOORD0; fixed solid : TEXCOORD1; };

            Middle Vert(Input i)
            {
                Middle o;
                o.clip = UnityObjectToClipPos(i.at);
                o.at = i.uv * _Size.xy;
                o.solid = i.color.a;
                return o;
            }

            fixed4 Frag(Middle i) : SV_Target
            {
                float2 p = i.at;
                float half_ = _Size.y * 0.5, rim = _Size.y * 0.11, t = _Time.y;
                // Distance to the edge of the tube, with fully round ends.
                float x = clamp(p.x, half_, _Size.x - half_);
                float edge = length(float2(p.x - x, p.y - half_)) - half_;
                float dot_ = max(fwidth(p.y), 0.001);
                float tube = saturate(0.5 - edge / dot_), inside = saturate(0.5 - (edge + rim) / dot_);

                float v = (p.y - half_) / half_;
                float room = _Size.x - rim * 2;
                // Calm at both ends, so that a full bar is really full and an empty one really empty.
                float calm = saturate(min(_Fill, 1 - _Fill) * 14);
                float wave = (sin(p.y * 0.21 + t * 3.1) + 0.6 * sin(p.y * 0.37 - t * 4.7)) * (1.1 + _Slosh * 5) * calm;
                float round_ = v * v * half_ * 0.55 * calm;
                float front = rim + _Fill * room + wave - round_;
                float late = rim + _Late * room - v * v * half_ * 0.55;
                float full = saturate(0.5 + (front - p.x) / dot_) * step(0.001, _Fill);
                float lost = saturate(0.5 + (late - p.x) / dot_) * step(_Fill + 0.002, _Late);

                // Darker at the bottom, light flowing through it, and a soft shine along the top.
                float3 liquid = _Liquid.rgb * (0.78 + 0.26 * v);
                liquid *= 1 + 0.09 * sin(p.x * 0.045 - t * 1.6 + sin(p.y * 0.12 + t)) + 0.05 * sin(p.x * 0.09 + t * 1.1);
                liquid += smoothstep(9, 0, front - p.x) * 0.22 * calm;
                liquid += smoothstep(0.26, 0, abs(v - 0.42)) * 0.24;
                float3 color = lerp(_Glass.rgb, float3(1, 0.93, 0.8), lost * 0.85);
                float solid = lerp(_Glass.a, 1, lost);
                color = lerp(color, liquid, full);
                solid = lerp(solid, 1, full);
                // The rim of the glass.
                color = lerp(float3(0.8, 0.92, 1), color, inside);
                solid = lerp(0.55, solid, inside);
                return fixed4(color, solid * tube * i.solid);
            }
            ENDCG
        }
    }
}
