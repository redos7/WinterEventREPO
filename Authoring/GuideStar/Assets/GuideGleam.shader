Shader "StarlightCabaret/GuideGleam"
{
    // Somebody calls: for a few seconds the edge of one's view on that side catches the light, as a frosted pane catches a lamp
    // that passes outside. No arrow, no mark: a soft warm shine and the frost it shows.
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Transparent+400" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Guide.cginc"
            float4 _Gleam; // where on the edge, from the middle (x, y: -1..1); strength; a beat of the bell
            struct Vertex { float4 vertex : POSITION; };
            struct Pixel { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            Pixel vert(Vertex v) { Pixel o; o.pos = float4(v.vertex.x, v.vertex.y * -_ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1); o.p = v.vertex.xy; if (_Gleam.z < .002) o.pos = float4(0, 0, -9, 1); return o; }
            half4 frag(Pixel i) : SV_Target
            {
                float wide = _ScreenParams.x / _ScreenParams.y; float2 m = float2(wide, 1), p = i.p * m, e = _Gleam.xy * m; float2 rim = m - abs(p); float in_ = min(rim.x, rim.y); // how far from the nearest edge, in half heights
                float2 d = p - e; float near = exp(-dot(d, d) * 2.0), tight = exp(-dot(d, d) * 6);
                float soft = near * exp(-in_ * 5.2), frost = needles(p * 5.5 + 3) * near * exp(-in_ * 8.5), ferns = needles(p * 13 + 11) * near * exp(-in_ * 13);
                half3 c = lerp(Ember, Gold, .62) * soft * .62 + Pale * tight * exp(-in_ * 7) * .40 * (1 + .5 * _Gleam.w) + lerp(Pale, Rime, .3) * (frost * .30 + ferns * .34); float a = soft * .62 + tight * exp(-in_ * 7) * .20 + (frost + ferns) * .22;
                c += (hash2(i.pos.xy + frac(_T) * 61) - .5) / 160; return half4(max(c, 0), saturate(a)) * _Gleam.z;
            }
            ENDCG
        }
    }
}
