// The blown glass figures of the great tree and what hangs beside them: silvered glass with paint on it, brass caps, the house in its globe, pearls and gold
// beads, velvet ribbon with a gold edge, lanterns of stained glass, faceted drops round the lamps. One mesh; what a corner is of stands in uv0.z (GreatTreeToys.cs).
// Lit by the yard, by the garlands (_Glow, _Levels) and never brighter than they.
Shader "StarlightCabaret/TreeToy"
{
    Properties { _Picture("Paint", 2D) = "grey" {} _Slopes("Relief, glow", 2D) = "grey" {} _Glow("Garlands' light", 2D) = "black" {} _Levels("Lamps", 2D) = "black" {} _Lamps("Lanterns, star", Vector) = (1, 1, 0, 0) _Foot("Foot of the tree", Vector) = (0, 0, 0, 0) _Globe("The globe in the sheet", Vector) = (.5, .5, .1, .1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow fullforwardshadows nolightmap nodynlightmap nometa noforwardadd
        #pragma target 4.0
        #include "GreatTree.cginc"
        sampler2D _Picture, _Slopes, _Glow, _Levels; float4 _Levels_TexelSize, _Lamps, _Foot, _Globe;
        #define T_GOLD 1
        #define T_INNER 2
        #define T_BACK 3
        #define T_BEAD 5
        #define T_PEARL 6
        #define T_VELVET 7
        #define T_CHAIN 8
        #define T_PANE 9
        #define T_IRON 10
        #define T_DROP 11
        struct Input { float4 grain; float4 more; float3 worldPos; float3 viewDir; float3 worldNormal; INTERNAL_DATA };
        // uv0: place in the sheet (or its own two numbers), what it is of, a number of its own; uv1: where it hangs at rest and how far out on the bough; uv2: bough + 1 (0: it stands), how it swings, its lamp (-1: none), 1 a drop that is there only near the eye
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); float of = v.texcoord.z; o.grain = v.texcoord; o.more = float4(0, 0, 0, 0);
            if (v.texcoord2.x > .5)
            {
                float3 rest = v.texcoord1.xyz, now = swayed(rest, v.texcoord1.w, v.texcoord2.x - 1, 0), d = v.vertex.xyz - rest;
                if (v.texcoord2.w > .5) d *= smoothstep(9, 7, distance(mul(unity_ObjectToWorld, float4(now, 1)).xyz, _WorldSpaceCameraPos));
                v.vertex.xyz = now + d + swung(rest, v.texcoord2.y * abs(min(d.y, 0)));
            }
            float k = v.texcoord2.z; if (of > 8.5 && k > -.5) o.more = float4(tex2Dlod(_Levels, float4((fmod(k, BULBS_WIDE) + .5) * _Levels_TexelSize.x, (floor(k / BULBS_WIDE) + .5) * _Levels_TexelSize.y, 0, 0)).rgb, 1);
            else if (of > 1.5 && of < 2.5) o.more = float4(UnityObjectToWorldDir(v.tangent.xyz), 1);
            v.tangent.xyz = normalize(v.tangent.xyz - v.normal * dot(v.normal, v.tangent.xyz) + 1e-5);
        }
        float most3(float3 c) { return max(c.r, max(c.g, c.b)); }
        // A pane of stained glass: small lozenges of champagne and pearl, here and there an emerald or a sapphire one, before them a flower of five petals. rgb the glass, w how far from the lead.
        float4 stained(float2 p, float w)
        {
            float2 l = float2(p.x + p.y * .8, p.x - p.y * .8) * 1.15 + .5, f = abs(frac(l) - .5), cell = floor(l); float pick = h2(cell + w * 3.1), d = (.5 - max(f.x, f.y)) / 1.5; float3 c = lerp(float3(1, .60, .20), float3(1, .82, .56), h2(cell + w + 7)); if (pick > .84) c = float3(.05, .62, .20); else if (pick > .70) c = float3(.05, .18, .92);
            float2 q = p - float2(0, .08); float r = length(q), a = atan2(q.y, q.x) / TAU + .25, five = frac(a * 5) - .5, petal = .56 * (.74 + .26 * cos(five * TAU)); if (r < petal) { c = r < .15 ? float3(1, .62, .18) : fmod(w, 3) < .5 ? float3(.06, .20, .95) : float3(.95, .035, .045); d = min(petal - r, abs(r - .15)); if (r > .15) d = min(d, (.5 - abs(five)) * r * TAU / 5); } else d = min(d, r - petal);
            return float4(c, min(d, 1 - max(abs(p.x), abs(p.y))));
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            int of = (int)(i.grain.z + .5); float2 g = i.grain.xy; float3 n = float3(0, 0, 1), eye = normalize(_WorldSpaceCameraPos - i.worldPos), c = 0, shine = 0; bool painted = of < 4.5; float glow = 0; o.Occlusion = 1; o.Alpha = 1;
            float3 round_ = WorldNormalVector(i, float3(0, 0, 1)), facet = cross(ddy(i.worldPos), ddx(i.worldPos)); float2 gx = ddx(g), gy = ddy(g);      // (asked before anything branches)
            if (painted)
            {
                float2 uv = g; bool inside = of == T_INNER && g.y > _Globe.y - .80 * _Globe.w; float empty = 0;
                if (inside)
                {
                    // The house stands in the middle of its globe: the line of sight is followed to the plane it is painted on. Beside it there is only clear glass over the snow.
                    float3 x = normalize(i.more.xyz), z = cross(float3(0, 1, 0), x), rel = float3(dot(round_, x), round_.y, dot(round_, z)), e = float3(dot(eye, x), eye.y, dot(eye, z)); float ez = (e.z < 0 ? -1 : 1) * max(abs(e.z), .42); float2 q = rel.xy - rel.z / ez * e.xy; float r = length(q);
                    empty = max(1 - smoothstep(.0, .12, rel.z * sign(ez)), smoothstep(.90, .99, r)); float2 beside = float2(rel.y < -.47 ? rel.x * .5 : -.24 + .2 * rel.x, rel.y < -.47 ? -.70 + (rel.y + .6) * .3 : .46 + .12 * rel.y); uv = _Globe.xy + lerp(q * min(1, .97 / max(r, .001)), beside, step(.5, empty)) * _Globe.zw;
                }
                float fine = of == T_BACK ? 2.8 : .7; /* (the back is painted more calmly) */ c = tex2Dgrad(_Picture, uv, gx * fine, gy * fine).rgb; float3 s = tex2Dgrad(_Slopes, uv, gx * fine, gy * fine).rgb; glow = s.b * step(.06, s.b); if (inside) s.xy = .5; n = normalize(float3((s.xy - .5) * (of == T_BACK ? .7 : 1.1), 1));
            }
            float3 world = normalize(WorldNormalVector(i, n)), v = mul((float3x3)UNITY_MATRIX_V, world); if (of == T_DROP) { world = normalize(facet + 1e-9); world *= dot(world, eye) < 0 ? -1 : 1; v = mul((float3x3)UNITY_MATRIX_V, world); }
            float away = distance(i.worldPos, _WorldSpaceCameraPos), face = saturate(dot(world, eye)), rim = pow(1 - face, 3); float3 d0 = i.worldPos - _Foot.xyz; float turn = atan2(d0.z, d0.x) / TAU, high = d0.y / TREE_TALL;
            // What the garlands throw on it from the side it looks to; most of it warm, a third in their own colour.
            float3 lamps = high > .10 ? tex2Dlod(_Glow, float4(turn - v.x * .05, saturate(high + v.y * .06), 0, 0)).rgb : tex2Dlod(_Glow, float4(turn, .20, 0, 0)).rgb * .4; float lum = dot(lamps, float3(.3, .5, .2)); float3 calm = lerp(float3(1, .80, .52) * (lum * 1.4), lamps, .34); calm /= max(1, most3(calm) * .9);
            float up = saturate(v.y * .6 + .5); float3 light = calm * (.42 + .30 * up) + float3(1, .70, .42) * (_Lamps.x * (.085 + .10 * saturate(.5 - world.y * .7))) + float3(.030, .042, .070) * (.5 + .5 * world.y);
            float2 h0 = v.xy - float2(-.36, .44), h2_ = v.xy - float2(.40, -.46); float window = exp(-dot(h0, h0) * 46), low = exp(-dot(h2_, h2_) * 20);
            // The dust of snow that lies on whatever looks up.
            float dust = smoothstep(.62, .95, round_.y + .30 * (n2(i.worldPos.xz * 46 + i.worldPos.y * 31) - .5));
            if (painted)
            {
                float2 g0 = float2(asin(clamp(v.x, -.99, .99)) * 4.6, asin(clamp(v.y, -.99, .99)) * 4.6), cell = floor(g0), f0 = frac(g0) - .5 - .5 * (float2(h2(cell + i.grain.w), h2(cell + 7.7 + i.grain.w)) - .5); float chance = h2(cell * 1.7 + 3.1 + i.grain.w), points_ = exp(-dot(f0, f0) * lerp(130, 50, chance)) * smoothstep(.45, .95, chance) * smoothstep(1, .8, dot(v.xy, v.xy));
                float yard = smoothstep(4.5, 13, away) * .7 + smoothstep(13, 28, away) * .8; c = max(0, lerp(dot(c, .333), c, 1 + .25 * yard)); light = light * (1 + yard) + float3(1, .80, .55) * (.16 * yard * _Lamps.x); /* (so that they are told apart from the yard and from the shore: more of the light the lamps throw, and purer paint) */ float3 tint = c / max(most3(c), .10); bool brass = of == T_GOLD; if (of != T_GOLD) c = lerp(c, float3(.62, .68, .78), dust * .55);
                shine = c * light * (brass ? 1.1 : 1.5) + lerp(c, tint, .35) * calm * (.10 * low + .26 * rim + (brass ? .25 * window : 0)) + lerp(tint, 1, .45) * lamps * (points_ * .55) + lerp(tint, float3(1, .93, .82), .7) * (window * (.10 + .26 * min(lum, 1))) + float3(.05, .07, .12) * (rim * .8);
                shine += glow * (of == T_INNER ? float3(1, .50, .13) * 1.05 : c * .75) * (.10 + .90 * _Lamps.x);
                o.Metallic = brass ? .8 : .12; o.Smoothness = brass ? .72 : .84; c *= brass ? .9 : .75;
            }
            else if (of == T_BEAD || of == T_CHAIN)
            {
                if (of == T_CHAIN) { float bead = abs(frac(g.x * 42) - .5) * 2; c = float3(.88, .56, .18) * lerp(1, .26, smoothstep(.55, .92, bead)); n.x = (frac(g.x * 42) - .5) * 1.1 * step(bead, .8); n = normalize(n); } else c = float3(.80, .47, .13);
                shine = c * light * (of == T_CHAIN ? 1.5 : 1.0) + float3(1, .74, .36) * (window * (.16 + .5 * min(lum, 1)) + calm * low * .35); o.Metallic = of == T_CHAIN ? .35 : .8; o.Smoothness = .74;
            }
            else if (of == T_PEARL) { c = float3(.74, .69, .62); float3 play = lerp(float3(1, .86, .84), float3(.82, .92, 1), saturate(v.x * .8 + .5)); shine = c * light * (.75 + .5 * face) * play + float3(1, .95, .88) * (window * (.20 + .45 * min(lum, 1))) + calm * (.16 * low) + play * (rim * .05); o.Smoothness = .72; }
            else if (of == T_VELVET)
            {
                // Along it (metres) and across (-1 to 1): deep red velvet, brushed; a braid of gold thread along both edges.
                float side = abs(g.y), hem = smoothstep(.80, .84, side); float nap = n2(float2(g.x * 34, g.y * 9)) * .6 + n2(float2(g.x * 160, g.y * 34)) * .4, twist = abs(frac(g.x * 26 + g.y * 5) - .5) * 2; float3 velvet = float3(.29, .010, .026) * (.62 + .62 * nap), gold = float3(.78, .46, .13) * lerp(.35, 1.1, twist); c = lerp(velvet, gold, hem); float snow = dust * smoothstep(.35, .7, n2(g * float2(9, 2.3)) + .2); c = lerp(c, float3(.60, .67, .78), snow);
                shine = c * light * 1.15 + velvet * (1 - hem) * (pow(1 - face, 2.2) * (1.0 * calm + .25 * _Lamps.x)) + gold * hem * (window * .5 + low * calm * .5); o.Metallic = hem * .7 * (1 - snow); o.Smoothness = lerp(.08, .62, hem * (1 - snow)); n = normalize(float3((twist - .5) * hem * .5, 0, 1));
            }
            else if (of == T_PANE)
            {
                // Four colours of glass before the lamp within. The lamp's own colour goes through them, so that the lantern keeps to the picture the garlands paint.
                float4 q = stained(g, i.grain.w); float3 stain = q.rgb;
                float3 l = i.more.rgb; float m = most3(l); float3 hue = l / max(m, .001); float lead = smoothstep(.022, .055, q.w), heart = exp(-dot(g, g) * 1.1), grain_ = .78 + .44 * n2(g * 7 + i.grain.w * 3.7); float3 through = lerp(stain, hue * (.30 + .70 * stain), .45);
                shine = through * ((.16 + .62 * heart) * grain_ * min(m, 1.1) + .05 * _Lamps.x) * lead + lead * window * .10 + (1 - lead) * calm * .03; c = lerp(float3(.05, .04, .035), stain * .10, lead); o.Smoothness = lerp(.45, .85, lead); o.Metallic = (1 - lead) * .6; n = normalize(float3((n2(g * 5 + i.grain.w) - .5) * .25, (n2(g * 5 + 9) - .5) * .25, 1));
            }
            else if (of == T_IRON) { float worn = n2(i.worldPos.xz * 31 + i.worldPos.y * 27); c = float3(.44, .27, .10) * lerp(.55, 1.05, worn); float snow = smoothstep(.30, .62, round_.y + .35 * (n2(i.worldPos.xz * 30) - .5)); shine = lerp(c * light + float3(1, .72, .36) * window * .16, float3(.55, .63, .76) * light * .8, snow); c = lerp(c, float3(.62, .70, .82), snow); o.Metallic = .75 * (1 - snow); o.Smoothness = lerp(.60, .25, snow); }
            else
            {
                // A drop cut in facets round its lamp: every facet shows the lamp a little otherwise, and another one flashes as one walks.
                // The stone is a ruby, an emerald, a sapphire or a topaz; from close by a third of the colour is the stone's, all else its lamp's, so that the garlands' pictures stay theirs.
                float3 l = i.more.rgb; float id = dot(floor(world * 4.3 + .5), float3(1.7, 3.1, 5.3)), a = h1(id + i.grain.w * 9), flash = pow(saturate(.5 + .5 * sin(a * 40 + dot(eye, float3(23, 17, 19)))), 5), m = most3(l), pick = frac(i.grain.w * 7.31);
                float3 stone = pick < .25 ? float3(1, .035, .055) : pick < .5 ? float3(.03, .80, .22) : pick < .75 ? float3(.05, .20, 1) : float3(1, .58, .10); l = lerp(l, stone * m, .35 * smoothstep(9, 4.5, away)); float3 hue = l / max(m, .001), deep = hue * hue * m;
                shine = deep * (.10 + 1.25 * face * (.12 + a * a)) + lerp(deep, l, .5) * (.16 + .16 * a) + lerp(l, m, .35) * (flash * .85) + calm * (.04 + .12 * rim) + float3(1, .95, .86) * (window * .45) + float3(.010, .013, .020); c = .02; o.Smoothness = .93;
            }
            shine /= max(1, most3(shine) / .94); o.Albedo = c; o.Normal = n; o.Emission = shine;
        }
        ENDCG
    }
    FallBack Off
}
