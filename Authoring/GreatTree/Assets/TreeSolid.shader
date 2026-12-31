// Everything solid about the great tree that is not the tree: oak, brass, velvet, wrapping paper, satin, snow, lit glass. What a
// face is made of stands in the fourth number of its colour (GreatTreeStand.cs). Lit by the yard's lamps and by the garlands.
Shader "StarlightCabaret/TreeSolid"
{
    Properties { _Glow("Garlands' light", 2D) = "black" {} _Lamps("Lanterns, star", Vector) = (1, 1, 0, 0) _Foot("Foot of the tree", Vector) = (0, 0, 0, 0) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow fullforwardshadows nolightmap nodynlightmap nometa noforwardadd
        #pragma target 4.0
        #include "GreatTree.cginc"
        sampler2D _Glow; float4 _Lamps, _Foot;
        struct Input { float4 grain; float4 paint; float3 worldPos; float3 viewDir; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // What hangs on a bough goes with it, and swings a very little behind it (uv1: the place at rest and its share, uv2: the bough and whether it hangs).
            if (v.texcoord2.x > .5)
            {
                float3 rest = v.texcoord1.xyz, now = swayed(rest, v.texcoord1.w, v.texcoord2.x - 1, 0), d = v.vertex.xyz - rest; v.vertex.xyz = now + d + swung(rest, v.texcoord2.y * abs(min(d.y, 0)));
            }
            o.grain = v.texcoord; o.paint = v.color; v.tangent = float4(normalize(cross(v.normal, abs(v.normal.y) > .9 ? float3(1, 0, 0) : float3(0, 1, 0))), 1); }
        float star5(float2 p, float r) { float a = atan2(p.y, p.x) / TAU * 5, f = abs(frac(a) - .5) * 2; return smoothstep(.0, .08, r * lerp(.45, 1, f) / max(length(p), .001) - 1); }
        float c_of(float w) { return .7 + .6 * h1(w * 3.7); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float3 c = i.paint.rgb; int of = (int)(i.paint.a * 255 / 40 + .5); float2 g = i.grain.xy; float3 n = float3(0, 0, 1); o.Occlusion = 1; float face = saturate(dot(normalize(i.viewDir), n)); float3 shine = 0;
            float3 world = WorldNormalVector(i, n);
            if (of == 0)
            {
                // Old oak: long rings, dark pores, wear where one treads, damp in the joints. z: the grain runs across.
                float2 w = i.grain.z > .5 ? g.yx : g; float seed = i.grain.w * 37; float ring = n2(float2(w.x * 1.6 + seed, w.y * 26 + seed * 3 + 2.5 * n2(float2(w.x * 2.3, seed)))), pore = n2(float2(w.x * 9 + seed, w.y * 190)); c *= lerp(.62, 1.22, ring) * lerp(.80, 1.05, smoothstep(.25, .6, pore));
                n = normalize(float3(0, (pore - .5) * .22 + (ring - .5) * .12, 1)); o.Smoothness = lerp(.42, .22, ring) * (.7 + .3 * pore);
                // Snow trodden in from the yard: thin, more towards the edge.
                float dust = smoothstep(.52, .80, n2(i.worldPos.xz * 1.9) * .6 + n2(i.worldPos.xz * 7.3) * .4 + .04 * (length(i.worldPos.xz - _Foot.xz) - 4)) * saturate(world.y * 2 - 1); c = lerp(c, float3(.66, .74, .88), dust * .78); o.Smoothness = lerp(o.Smoothness, .3, dust);
            }
            else if (of == 1) { float worn = n2(i.worldPos.xz * 23 + i.worldPos.y * 31); c *= lerp(.72, 1.08, worn); o.Metallic = .92; o.Smoothness = lerp(.58, .80, worn); shine = c * .035; }
            else if (of == 2) { float nap = n2(g * 160) * .5 + .5; c *= .55 + .5 * nap; shine = c * pow(1 - face, 2.6) * 1.1; o.Smoothness = .06; }
            else if (of == 3)
            {
                // Five printed papers; the print is in the paper's second colour.
                float pack = i.grain.w; float3 ink = float3(floor(pack / 64), floor(fmod(pack, 64) / 8), fmod(pack, 8)) / 7; float2 p = g * 11; int kind = (int)i.grain.z; float print = 0; float2 q = frac(p + float2(.5 * fmod(floor(p.y), 2), 0)) - .5;
                if (kind == 0) print = star5(q, .30); else if (kind == 1) print = smoothstep(.03, .0, abs(frac(p.x * .5 + p.y * .5) - .5) - .10); else if (kind == 2) print = smoothstep(.20, .16, length(q)); else if (kind == 3) { float a = atan2(q.y, q.x), r = length(q); print = smoothstep(.05, .0, abs(sin(a * 3)) * r - .012) * step(r, .34); } else print = smoothstep(.0, .06, abs(frac(p.x * .6) - .5) - .32) * .8;
                c = lerp(c, ink, saturate(print)); float crease = n2(g * 7) + .5 * n2(g * 19); n = normalize(float3((crease - .75) * .16, (n2(g * 9 + 5) - .5) * .14, 1)); o.Smoothness = .46; if (kind == 4 || kind == 0) o.Metallic = saturate(print) * .5;
            }
            else if (of == 4) { c *= .8 + .25 * n2(float2(g.x * 3, g.y * 240)); o.Smoothness = .62; shine = c * (pow(1 - face, 3) * .5 + (i.worldPos.y - _Foot.y > 1.6 ? .16 * _Lamps.x : 0)); }
            else if (of == 5) { float grit = n2(i.worldPos.xz * 60) * .5 + n2(i.worldPos.xz * 9) * .5; c *= .90 + .14 * grit; o.Smoothness = .28; n = normalize(float3((grit - .5) * .3, 0, 1)); }
            else if (i.grain.z > 4.5)
            {
                // Ice and cut glass: icicles, the house's great snowflakes. Dark within, bright where it is turned aside, the garlands' light runs in it.
                float3 v = mul((float3x3)UNITY_MATRIX_V, world); float edge = pow(1 - face, 2), spec = exp(-dot(v.xy - float2(-.34, .40), v.xy - float2(-.34, .40)) * 30); c = float3(.10, .13, .17); o.Smoothness = .92; o.Metallic = .1; shine = float3(.62, .80, 1) * ((.22 + .70 * edge + 1.1 * spec) * lerp(.35, 1, _Lamps.x) * c_of(i.grain.w)) ;
            }
            else if (i.grain.z > 3.5)
            {
                // Gingerbread: baked darker at the edge, a crumb in it; icing is smooth.
                float crumb = n2(g * 420) * .6 + n2(g * 130) * .4; bool ice = i.grain.w > 8.5; c *= ice ? .94 + .1 * crumb : lerp(.72, 1.14, crumb) * lerp(1.1, .70, saturate(length(g) * 15)); n = normalize(float3((crumb - .5) * (ice ? .1 : .5), 0, 1)); o.Smoothness = ice ? .40 : .14;
            }
            else if (i.grain.z > 2.5)
            {
                // A blown ball, silvered inside: the yard and the garlands stand in it, bent round. (What a ball mirrors is drawn by how it is turned to the
                // eye, so that it shines from wherever one looks: a window, a low lantern, the snow below, and the small lights as points.)
                float3 v = mul((float3x3)UNITY_MATRIX_V, world); float3 d0 = i.worldPos - _Foot.xyz; float turn0 = atan2(d0.z, d0.x) / TAU, high0 = d0.y / TREE_TALL; float3 lamps = tex2Dlod(_Glow, float4(turn0 - v.x * .05, saturate(high0 + v.y * .06), 0, 0)).rgb; float lum = dot(lamps, float3(.3, .5, .2)); float3 calm = lerp(float3(1, .80, .52) * (lum * 1.4), lamps, .30);
                float y = i.grain.x / .062, ring = smoothstep(.035, .015, abs(abs(y) - .30)) * step(.55, frac(i.grain.w * .37 + .1)); float3 tint = lerp(c, float3(.86, .60, .24), saturate(ring));
                float2 h0 = v.xy - float2(-.36, .44), h2_ = v.xy - float2(.40, -.46); float window = exp(-dot(h0, h0) * 46), low = exp(-dot(h2_, h2_) * 20), floor_ = smoothstep(-.35, -.95, v.y), rim = pow(1 - face, 3); float2 g0 = float2(asin(clamp(v.x, -.99, .99)) * 5.4, asin(clamp(v.y, -.99, .99)) * 5.4), cell = floor(g0), f0 = frac(g0) - .5 - .5 * (float2(h2(cell + i.grain.w), h2(cell + 7.7 + i.grain.w)) - .5); float chance = h2(cell * 1.7 + 3.1 + i.grain.w), points_ = exp(-dot(f0, f0) * lerp(130, 45, chance)) * smoothstep(.40, .95, chance) * 1.5 * smoothstep(1, .8, dot(v.xy, v.xy));
                o.Metallic = .55; o.Smoothness = .86; c *= .55; shine = tint * (_Lamps.x * (.030 + .075 * saturate(v.y * .6 + .5)) + .012 + calm * (.26 + .34 * low + .46 * rim) + float3(1, .62, .30) * (_Lamps.x * (.05 * floor_ + .08 * low)) + float3(.06, .09, .17) * rim) + lerp(tint, 1, .45) * lamps * (points_ * 2.4) + lerp(tint, float3(1, .93, .82), .75) * (window * (.55 + .75 * min(lum, 1)));
            }
            else if (i.grain.z > 1.5)
            {
                // The star: panes of clear, pale champagne glass before one warm lamp, in a frame of old gold. Every pane has a light of its own: from the lamp within, from the
                // tree below, from the sky above; and now one edge flashes, now another, as one walks. Never a white blot: the brightest pane stays just under white.
                float far = i.grain.x, id = i.grain.y, lit = _Lamps.y, near_ = exp(-far * 2.5); float3 eye = normalize(_WorldSpaceCameraPos - i.worldPos), tree = tex2Dlod(_Glow, float4(atan2(world.z, world.x) / TAU, .90, 0, 0)).rgb; float below = saturate(.35 - world.y * .8);
                if (id < 0) { float shine_ = pow(saturate(dot(reflect(-eye, world), normalize(float3(.3, .8, -.4)))), 12); c = float3(.62, .38, .12); o.Metallic = .85; o.Smoothness = .74; shine = float3(.95, .43, .09) * (min(lit, 1.2) * (.16 + .46 * near_) + .012) + float3(1, .82, .52) * (shine_ * (.06 + .62 * min(lit, 1))) + tree * (.10 * below); }
                else
                {
                    // (Clear glass, close by one sees into it: two or three bright streaks wander in it as one walks.) A lamp is brighter than its glow: hot champagne at the heart, three fifths of it halfway along a point, a third at the tip; the panes that look at the lamp a step
                    // brighter than their neighbours, a fine bright line where two of them meet, a breath of the sky in those that look up.
                    float hot = far < .5 ? lerp(1, .60, far * 2) : lerp(.60, .30, far * 2 - 1), pane = .66 + .34 * h1(id * 3.7) + .16 * dot(world, normalize(float3(-.5, .35, .6))), across = abs(i.grain.w) / max(1 - far, .02), rim = smoothstep(.78, .98, across), through = pow(saturate(1 - abs(dot(world, eye))), 2), away = saturate((distance(_WorldSpaceCameraPos, i.worldPos) - 5) / 14);
                    float bent = sin(i.grain.w * 4.2 + far * 3.1 + id * 1.9 + dot(eye, float3(5, 3, 4))), streak = smoothstep(.72, 1, bent), clear_ = pow(hot, lerp(1.7, 1.15, away)) * lerp(1.15, 1.65, away) * lerp(.60 + .40 * streak, 1, away) + rim * hot * .45 + through * .10;
                    float3 inner = lerp(float3(1, .54, .17), float3(1, .84, .54), hot * hot) * (pane * clear_);
                    float turnd = dot(world, normalize(eye + normalize(float3(sin(id * 2.4), .6 + .4 * sin(id * 1.7), cos(id * 2.4))))), glint = smoothstep(.9965, .9996, turnd);
                    float most = max(inner.r, .001); inner *= min(1, .985 / most);
                    shine = inner * min(lit, 1.06) + float3(1, .93, .80) * (glint * (.10 + .50 * min(lit, 1))) + tree * (.16 * below) + float3(.022, .045, .105) * pow(saturate(world.y), 1.5); c = float3(.030, .025, .020); o.Smoothness = .93;
                }
            }
            else { float up = g.x / .165, flick = .90 + .10 * n1(_Room * 2.1 + floor(atan2(i.worldPos.z - _Foot.z, i.worldPos.x - _Foot.x) * 4) * 13); shine = lerp(float3(1, .74, .34), float3(1, .40, .08), saturate(abs(up - .42) * 1.7)) * (.95 * flick * _Lamps.x) + .02; c = float3(.2, .13, .06); o.Smoothness = .8; }
            // The garlands throw their colours down on boards, paper and brass, by the side one stands on.
            float3 d = i.worldPos - _Foot.xyz; float turn = atan2(d.z, d.x) / TAU, high = d.y / TREE_TALL; float3 garlands = high > .12 ? tex2Dlod(_Glow, float4(turn, high, 0, 0)).rgb * 2.4 : tex2Dlod(_Glow, float4(turn, .20, 0, 0)).rgb * .6 + tex2Dlod(_Glow, float4(turn, .34, 0, 0)).rgb * .4;
            o.Albedo = c; o.Normal = n; float grey = dot(garlands, float3(.3, .5, .2)); garlands = lerp(grey * float3(1, .80, .52), garlands, .6); o.Emission = shine + (of == 6 && i.grain.z > 1.5 && i.grain.z < 3.5 ? 0 : garlands * (c + .02) * (.13 * saturate(world.y * .6 + .5)));
        }
        ENDCG
    }
    FallBack Off
}
