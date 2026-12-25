// Paper, foil and ribbon out of a party popper: two-sided, lit by the lamps and the stage as they are, a little light coming
// through from behind; foil throws the light back sharply as it turns; what glows in the dark glows by itself.
// Vertex: colour; uv: the shape in the sheet; uv2.x: foil, uv2.y: glow.
Shader "StarlightCabaret/PartyPaper"
{
    Properties { _MainTex ("Shapes", 2D) = "white" {} _Cutoff ("Edge", Range(0,1)) = .45 }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Paper alphatest:_Cutoff vertex:vert nolightmap nodynlightmap nodirlightmap noshadow nometa noinstancing
        #pragma target 3.0
        sampler2D _MainTex;
        struct Input { float2 uv_MainTex; float4 colour; float2 foil; float3 viewDir; float face : VFACE; };
        struct SurfaceOutputPaper { fixed3 Albedo; fixed3 Normal; fixed3 Emission; half Specular; fixed Gloss; half Foil; fixed Alpha; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.colour = v.color; o.foil = v.texcoord1.xy; }
        inline half4 LightingPaper(SurfaceOutputPaper s, half3 viewDir, UnityGI gi)
        {
            half3 n = normalize(s.Normal); half l = dot(n, gi.light.dir);
            half3 h = normalize(gi.light.dir + viewDir);
            half lit = saturate(l * .62 + .38) + saturate(-l) * .30 * (1 - s.Foil);
            half flash = pow(saturate(abs(dot(n, h))), 48) * s.Foil * 5;
            half4 c; c.rgb = gi.light.color * (s.Albedo * lit * lerp(1, .55, s.Foil) + lerp(s.Albedo, 1, .35) * flash);
            c.rgb += s.Albedo * gi.indirect.diffuse; c.a = s.Alpha; return c;
        }
        inline void LightingPaper_GI(SurfaceOutputPaper s, UnityGIInput data, inout UnityGI gi) { gi = UnityGlobalIllumination(data, 1, s.Normal); }
        void surf(Input i, inout SurfaceOutputPaper o)
        {
            fixed4 t = tex2D(_MainTex, i.uv_MainTex);
            o.Albedo = i.colour.rgb * t.rgb; o.Alpha = t.a;
            o.Normal = float3(0, 0, i.face < 0 ? -1 : 1);
            o.Foil = i.foil.x;
            half turn = abs(normalize(i.viewDir).z);
            o.Emission = o.Albedo * i.foil.y * (.75 + .25 * turn) + o.Albedo * i.foil.x * pow(turn, 7) * .55;
        }
        ENDCG
    }
    Fallback Off
}
