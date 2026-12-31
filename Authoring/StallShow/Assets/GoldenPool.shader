Shader "StarlightCabaret/GoldenPool"
{
    // The light of the fountain on the ground round it: what lies there is lit (multiplied), and fresh snow glitters.
    Properties
    {
        _Ground ("Heights (r), hardness (g)", 2D) = "black" {}
        _Reach ("Half the side of the height patch", Float) = 3.2
        _Wide ("Radius drawn", Float) = 3.1
        _Foot ("Foot (xyz)", Vector) = (0, 0, 0, 0)
        _Glow ("Strength now", Float) = 1
        _Tall ("Height of the jet now", Float) = 2
        _Tint ("Colour of the light", Color) = (1, .47, .10, 1)
        _T ("Room clock", Float) = 0
        _Lift ("Over the ground", Float) = .014
    }
    CGINCLUDE
    #include "Show.cginc"
    sampler2D _Ground; float _Reach, _Wide, _Glow, _Tall, _T, _Lift; float4 _Foot; half4 _Tint;
    struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
    struct Pixel { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float hard : TEXCOORD1; float3 world : TEXCOORD2; float air : TEXCOORD3; };
    Pixel vert(Vertex v)
    {
        Pixel o; float2 xz = v.uv * _Wide; float2 g = tex2Dlod(_Ground, float4(saturate(xz / _Reach * .5 + .5), 0, 0)).rg;
        o.world = _Foot.xyz + float3(xz.x, g.x + _Lift, xz.y); o.at = float3(xz.x, g.x, xz.y); o.hard = g.y; o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1)); o.air = clear_air(length(o.world - _WorldSpaceCameraPos), .1); return o;
    }
    // The jet is a line of light: three points of it are enough.
    float light(float3 at)
    {
        float r2 = dot(at.xz, at.xz), s = 0;
        for (int k = 0; k < 3; k++) { float h = .18 + _Tall * (k * .36) - at.y; h = max(h, .12); s += (k == 0 ? .10 : k == 1 ? .34 : .5) * h / pow(r2 + h * h, 1.5); }
        float r = sqrt(r2) / _Wide; return s * _Glow * (1 - smoothstep(.45, 1, r));
    }
    ENDCG
    SubShader
    {
        Tags { "Queue" = "Transparent-40" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Offset -1, -1
        Pass
        {
            // Twice what lies there times the light: snow under the moon is blue, and gold added to blue is only white, so the
            // blue has to go as the red comes, and some of the green: the lamp has filled both up to the brim by now, and red
            // with all its green is lemon, not amber. (Factor 1 changes nothing.)
            Blend DstColor SrcColor ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Pixel i) : SV_Target { float e = light(i.at), k = saturate(1.25 * e / (.45 + e)) * i.air; return half4(lerp(1, half3(1.70, .72, .24), k) * .5, 0); }
            ENDCG
        }
        Pass
        {
            // Laid over like a screen: moonlit snow is bright already and would burn out to white under a plain sum.
            Blend OneMinusDstColor One ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Pixel i) : SV_Target
            {
                float e = min(light(i.at), 3); float3 view = normalize(_WorldSpaceCameraPos - i.world); half3 c = _Tint.rgb * (.30 * e / (.8 + e));
                // Crystals: here and there one is turned just so, and another a step farther on.
                float2 p = i.world.xz * 85, cell = floor(p), f = frac(p) - .5; float h = hash2(cell), k = hash2(cell + 71.3);
                float face = frac(h * 7 + dot(view.xz, float2(k, h) * 9) + _T * .05 * (k - .5)); float glint = smoothstep(.965, 1, face) * step(.55, k) * smoothstep(.30, .05, length(f - (float2(h, k) - .5) * .5));
                c += lerp(_Tint.rgb, 1, .5) * glint * e * 1.6 * (1 - i.hard) * saturate(3.5 / length(_WorldSpaceCameraPos - i.world));
                return half4(c * i.air, 0);
            }
            ENDCG
        }
    }
}
