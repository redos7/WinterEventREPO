// Needles, snow and wood of the great tree. It stays dark green whatever the garlands play: a light reaches a hand or two into the needles round it,
// falls on what is turned to it, and leaves the hollows between the boughs dark. The needle sheet holds true depth and says where snow lies.
Shader "StarlightCabaret/TreeNeedles"
{
    Properties { _MainTex("Needles", 2D) = "white" {} _Relief("Normal, depth, snow", 2D) = "gray" {} _Glow("Garlands' light, wide", 2D) = "black" {} _Close("Lights next to a place", 2D) = "black" {} _Where("Where each light is", 2D) = "black" {} _Levels("Levels", 2D) = "black" {} _Snow("Snow", Range(0, 1)) = .24 _Keep("Share of the cards", Range(0, 1)) = 1 _GlowOn("Glow", Float) = 1 _Low("Lanterns below", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" } Cull Off
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow fullforwardshadows nolightmap nodynlightmap nometa noforwardadd
        #pragma target 4.0
        #include "GreatTree.cginc"
        sampler2D _MainTex, _Relief, _Glow; sampler2D_float _Close, _Where; sampler2D _Levels; float4 _Levels_TexelSize; float _Snow, _Keep, _GlowOn, _Low, _StarLit; float4 _Air;
        struct Input { float2 sheet; float4 kind; float3 rest; float snowy; float3 worldPos; float3 worldNormal; float face : VFACE; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); float t = v.texcoord.z, number = v.texcoord.w; bool wood = v.tangent.w > 0; float4 state = bough_state(number);
            float3 p = v.vertex.xyz;
            if (!wood)
            {
                // Farther off fewer cards are drawn; those left grow to fill what is missing, the last of them on their way out shrink.
                float leave = smoothstep(_Keep, _Keep * .86, v.texcoord1.w) + (_Keep >= .999); p = v.texcoord1.xyz + (p - v.texcoord1.xyz) * (saturate(leave) * min(2.0, 1 / sqrt(max(_Keep, .05))));
            }
            else if (v.color.a > .5) p = v.texcoord1.xyz + (p - v.texcoord1.xyz) * state.g;     // (a pillow of snow goes when it slid off)
            o.rest = p; o.sheet = v.texcoord.xy; o.kind = float4(v.color.r, v.color.g, wood ? (v.color.a > .5 ? 2 : 1) : 0, v.color.a); o.snowy = state.g * (.55 + .9 * v.color.b + 1.1 * smoothstep(.80, 1, t));
            p = swayed(p, t, number, wood ? 0 : v.color.a); v.vertex.xyz = p; v.tangent.w = -1;
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float deep = i.kind.x; int of = (int)(i.kind.z + .5); float3 colour; float snow; float3 n = float3(0, 0, 1); float relief = 1;
            if (of == 1)
            {
                clip(1); float bark = n2(i.sheet * float2(26, 3.1)) * .6 + n2(i.sheet * float2(61, 9)) * .4; colour = lerp(float3(.040, .024, .016), float3(.120, .074, .048), bark); n = normalize(float3((bark - .5) * .8, (n2(i.sheet * float2(31, 7) + 9) - .5) * .4, 1)); snow = 0; o.Smoothness = .12;
            }
            else if (of == 2) { clip(1); float grit = n2(i.rest.xz * 31 + i.rest.y * 17); colour = float3(.70, .78, .92) * (.86 + .14 * grit); snow = 1; n = normalize(float3((grit - .5) * .5, (n2(i.rest.zx * 27 + 5) - .5) * .5, 1)); o.Smoothness = .30; }
            else
            {
                float4 c = tex2D(_MainTex, i.sheet), r = tex2D(_Relief, i.sheet); relief = r.b;
                clip(c.a - .42); n = float3(r.rg * 2 - 1, 0) * float3(1, 1, 0); n.z = sqrt(saturate(1 - dot(n.xy, n.xy))); n.z *= i.face > 0 ? 1 : -1;
                // Every bough a little of its own green: blue in the shade, warmer at the young tips.
                colour = c.rgb * lerp(float3(.50, .72, .72), float3(.92, .92, .58), i.kind.y * (.35 + .65 * i.kind.w)) * lerp(.50, 1.12, r.b);
                float up = WorldNormalVector(i, n).y; snow = smoothstep(.46, .74, r.a + (up - .25) * .42 + i.snowy * _Snow - .60) * saturate(.35 + up * 1.4) * (1 - .9 * deep);
                o.Smoothness = lerp(.18, .32, r.b);
            }
            // How far in it lies: near the trunk, and under the next bough, it is night.
            float outer = length(i.rest.xz) / (i.rest.y < 2.4 ? min(radius_(i.rest.y / TREE_TALL), lerp(2.3, 6.2, smoothstep(1.7, 2.4, i.rest.y))) : radius_(i.rest.y / TREE_TALL)), hollow = smoothstep(.30, .98, outer) * lerp(1, .42, deep * deep); if (of == 1 && outer < .2) hollow = max(hollow, .5);
            colour = lerp(colour * lerp(.30, 1, hollow), float3(.70, .78, .92), snow); o.Albedo = colour; o.Normal = normalize(lerp(n, float3(0, 0, n.z < 0 ? -1 : 1), snow * .4)); o.Metallic = 0; o.Occlusion = lerp(.10, 1, hollow); o.Smoothness = lerp(o.Smoothness, .30, snow);
            // The four lights next to it, each with its true distance and side.
            float turn = atan2(i.rest.z, i.rest.x) / TAU, high = i.rest.y / TREE_TALL; float3 facing = WorldNormalVector(i, o.Normal), near_ = 0; float4 who = tex2Dlod(_Close, float4(turn, high, 0, 0));
            // (What lies deep in the dark asks nobody.)
            [branch] if (hollow > .10) { [unroll] for (int k = 0; k < 4; k++)
            {
                float num = who[k]; float2 uv = float2((fmod(num, BULBS_WIDE) + .5) * _Levels_TexelSize.x, (floor(num / BULBS_WIDE) + .5) * _Levels_TexelSize.y); float4 at = tex2Dlod(_Where, float4(uv, 0, 0)); float3 to = mul((float3x3)unity_ObjectToWorld, at.xyz - i.rest); float d2 = dot(to, to) + .0001;
                near_ += tex2Dlod(_Levels, float4(uv, 0, 0)).rgb * (at.w * (.22 + .78 * saturate(dot(facing, to) / sqrt(d2) * .75 + .25)) * .016 / (d2 + .016) * saturate(1.15 - d2 * 5));
            } }
            near_ *= lerp(.35, 1, relief); float3 wide = tex2Dlod(_Glow, float4(turn, high, 0, 0)).rgb * hollow;
            // A breath of the whole garland's light lies on the outer needles, a third of what it was and half as coloured: they keep their green.
            float grey = dot(wide, float3(.3, .5, .2)); wide = lerp(grey * float3(.90, .96, .80), wide, .42) + _Air.rgb * (.05 * hollow) + float3(1, .66, .36) * (_Low * .20 * exp(-max(0, i.rest.y - 1.6) * .42) * lerp(.35, 1, hollow));   // (and from below the lanterns of the stage)
            float3 lit = colour * (near_ * lerp(float3(4.9, 5.7, 5.6), 1.7, snow) + wide * lerp(1.8, .38, snow)); if (i.rest.y > 11) { float3 up_ = float3(0, TREE_TALL + .45, 0) - i.rest; float d2 = dot(up_, up_); lit += (colour + .012) * float3(1, .66, .33) * (_StarLit * 3.4 / (.30 + d2) * (.30 + .70 * saturate(dot(facing, up_) / sqrt(d2) * .6 + .4)) * smoothstep(24, 6, d2) * lerp(.45, 1, hollow)); }   /* (the star's lamp on the topmost two metres) */ lit /= 1 + .35 * max(lit.r, max(lit.g, lit.b));
            // Snow glitters in points that wake and go out as one walks by.
            float3 cell = floor(i.rest * 34); float h = h1(dot(cell, float3(1.7, 31.3, 7.9))), look = dot(normalize(_WorldSpaceCameraPos - i.worldPos), float3(17, 9, 13)) + _Room * .05; float glint = snow * smoothstep(.93, .99, frac(h * 13 + look)) * step(.80, frac(h * 91)); 
            o.Emission = _GlowOn * (lit + glint * (float3(.10, .13, .19) + near_ * .9 + wide * .9));
        }
        ENDCG
    }
    FallBack Off
}
