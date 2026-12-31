Shader "StarlightCabaret/FoxFur"
{
    // One layer of her fur: a cut through all the hairs at one height.
    Properties
    {
        _MainTex ("Coat", 2D) = "white" {}
        _Strand ("Hair: r profile, g its own height, b its shade", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Layer ("Height of the cut", Range(0, 1)) = .5
        _Fur ("Longest hair, metres", Float) = .024
        _Density ("Hairs across the sheet", Float) = 6
        _Puff ("On end", Range(0, 1)) = 0
        _Snow ("Snow on her back", Range(0, 1)) = 0
        _Glow ("Night fill", Range(0, 1)) = .1
        _Wind ("Air against her", Vector) = (0, 0, 0, 0)
        _T ("Room time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+20" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Fur fullforwardshadows vertex:hair nolightmap nometa noinstancing
        #include "Fox.cginc"
        void surf(Input i, inout SurfaceOutputFur o)
        {
            half4 k = tex2Dbias(_Strand, float4(i.uv_MainTex * _Density, 0, -.6)); half h = _Layer; half tall = lerp(.58, 1, k.g);
            // A hair is a cone: thinner the higher it is cut, gone above its own height. Seen flat, let the outline stay full.
            half graze = 1 - saturate(dot(normalize(i.viewDir), i.face)); clip(min(i.len - .02, k.r - (h / tall) * (.93 - .22 * graze)));
            half3 c = tex2D(_MainTex, i.uv_MainTex).rgb * _Color.rgb; half shade = .80 + .40 * k.b;
            // Dark at the root, bright at the tip; the longest hairs of the back end in a paler gold.
            c *= lerp(.38, 1.16, pow(h, .75)) * shade; half warm = saturate((c.r - c.b) * 3); c = lerp(c, c * half3(1.18, 1.22, 1.35) + half3(.012, .010, .006), warm * smoothstep(.72, 1, h) * step(.62, k.b));
            // Snow stays where it falls: on what looks up, in patches first.
            half lies = smoothstep(.25, .75, i.face.y) * saturate(_Snow * 1.9 - (1 - k.g) * .55 - .35 + .35 * h); c = lerp(c, half3(.80, .84, .90), lies * smoothstep(.25, .65, h));
            o.Albedo = c; o.Normal = normalize(i.face + i.lie * (.30 * (k.b - .5))); o.Lie = normalize(i.lie * (.35 + h) + i.face * (.9 - .5 * h)); o.Gloss = (.35 + .65 * h) * (1 - lies); o.Depth = h; o.Emission = c * _Glow; o.Alpha = 1;
        }
        ENDCG
    }
}
