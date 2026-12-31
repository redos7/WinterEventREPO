// Paper streamers out of the brass tubes on the ring's rim: rolls that fly up beside the great tree, uncurl, hang a moment, sail down past it in long loose curves (some
// slide down over its boughs) and lie on the snow until they melt away. Paper, not light: it shows what tree and sky throw on it, and foil glints in it. One mesh for all
// of them; where each is, is worked out here from its number and the show's seconds, so that everybody sees the same.
Shader "StarlightCabaret/TreeRibbon"
{
    Properties { _Glow("Garlands' light", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest+40" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 4.0
            #include "GreatTree.cginc"
            // _Volley: x the finale's seconds (the small show borrows the last chord's), y 1 in the small show: few of them; _Right: which way is right, seen from the pond (xz)
            float4 _Volley, _Foot, _Hue, _Right; sampler2D _Glow;
            // uv0: which volley's second, tube's place (metres right, metres behind), its number in the volley; uv1: how far along the ribbon, side, chance, which family of tones
            struct A { float4 v : POSITION; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 c : TEXCOORD0; float4 k : TEXCOORD1; };
            float3 paper(float family, float number)
            {
                float k = fmod(number, family > 1.5 ? 5 : 3); if (family < .5) return k < .5 ? GOLD : k < 1.5 ? CHAMPAGNE : RUBY; if (family < 1.5) return k < .5 ? ICE : k < 1.5 ? PEARL : VIOLET; return k < .5 ? GOLD : k < 1.5 ? RUBY : k < 2.5 ? CHAMPAGNE : k < 3.5 ? GOLD : EMERALD;
            }
            struct Way { float3 at, d; float v, sink, sway, ph; };
            float3 path(Way w, float b)
            {
                b = max(b, 0); float far = w.v * (1 - exp(-1.9 * b)) / 1.9, soft = min(b / 2, 1); return w.at + w.d * far + float3(w.sway * sin(b * 1.3 + w.ph) * soft + .12 * b, -w.sink * max(b - 1 + exp(-b), 0), .3 * cos(b * 1.1 + w.ph) * soft);
            }
            V vert(A i)
            {
                V o; UNITY_INITIALIZE_OUTPUT(V, o); float s = i.b.x, luck = i.b.z, l1 = h1(luck * 913.7), l2 = h1(luck * 571.3 + 3), l3 = h1(luck * 331.9 + 7), l4 = h1(luck * 197.1 + 11), l5 = h1(luck * 77.7 + 23), l6 = h1(luck * 41.3 + 31), l7 = h1(luck * 613.1 + 5), age = _Volley.x - i.a.x - .10 * l7;
                if (age <= 0 || age > 21 || _Volley.y > .5 && (i.a.w > 9.5 || abs(i.a.x - F_LAST - .5) > .01)) { o.p = 0; return o; }
                float outwards = i.a.z > 0 ? .17 : .05, lean = sign(i.a.y) * outwards + .40 * (l1 + l2 - 1), back = .44 * (l3 + l4 - 1); Way w; w.at = float3(i.a.y, .30, i.a.z); w.d = normalize(float3(sin(lean), cos(lean), sin(back))); w.v = lerp(15.5, 27.5, l5); w.sink = lerp(.95, 1.5, l6); w.sway = lerp(.25, .7, l7); w.ph = l1 * TAU;
                float len = lerp(3.2, 6.2, l3), curl = lerp(.20, .38, l4), turns = lerp(1.9, 3.6, l2), flow = lerp(.25, .75, l6), open_ = 1 - exp(-age * 1.5), th = pow(s, 1.35) * turns * TAU + w.ph + age * 2.0 * exp(-age * .12);
                // It leaves the tube as a roll; the rest of it stays above and behind the end that fell first, and hangs in long loose turns.
                float3 q = path(w, age - min(age, .42) * s); q.y += s * len * open_ * .62 * (1 - exp(-age * .9)); q += float3(flow * open_ * sin(s * 4.2 + w.ph * 2 + age * 1.1) * s, 0, flow * open_ * cos(s * 3.6 + w.ph + age * .9) * s);
                float c_ = curl * open_ * (.25 + .95 * pow(s, 1.4)), sn, cs; sincos(th, sn, cs); q += float3(c_ * cs, c_ * .35 * sn, c_ * sn);
                float3 p = float3(q.x * _Right.x + q.z * _Right.z, q.y, q.x * _Right.y + q.z * _Right.w);
                // What it meets it lies on: the boughs' tips, then boards, snow and ice.
                float r = length(p.xz), tall = p.y / TREE_TALL, rim = p.y < 15.6 ? radius_(clamp(tall, .115, 1)) + .10 : 0; if (r < rim) { p.xz *= rim / max(r, .01); r = rim; } float ground = r < 3.9 ? .015 : r < 4.65 ? -.20 : -.40; float laid = saturate((ground + .30 - p.y) * 4); p.y = max(p.y, ground + .012 + .05 * abs(sn) * exp(-max(0, age - 12) * .3));
                float3 world = _Foot.xyz + p, eye = _WorldSpaceCameraPos - world; float far = length(eye), pix = 2 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                // Its flat side looks away from the curl's axis; the width runs along the axis. Nobody gets one through his eyes; at the end it melts.
                float3 axis = normalize(lerp(float3(.25 * sin(s * 4 + w.ph), 1, .25 * cos(s * 3 + w.ph)), float3(-sn, .02, cs).zyx * float3(1, 1, -1), laid)), face_ = normalize(float3(cs * _Right.x + sn * _Right.z, lerp(.12, 1.6, laid), cs * _Right.y + sn * _Right.w));
                float left = saturate((21 - age) / 4), half_ = max(.082, 1.45 * pix * far) * left * smoothstep(.5, 1.4, far) * smoothstep(0, .05, age) * smoothstep(0, .02, s) * smoothstep(1, .985, s);   /* (no breadth, never no place: a missing corner would stretch its neighbours over the sky) */
                world += axis * (i.b.y * half_); o.p = UnityWorldToClipPos(world);
                // The light of the side of the tree it falls past, less the farther off; the sky's fire and the moon on top.
                float a = atan2(p.z, p.x) / TAU, off = max(0, r - radius_(saturate(tall))); float3 lamps = tex2Dlod(_Glow, float4(a, clamp(tall, .16, .92), 0, 0)).rgb, tone = paper(i.b.w, i.a.w), to = normalize(float3(-p.x, 1.5, -p.z));
                float lit = .42 + .58 * abs(dot(face_, to)); float3 light = lamps * (.90 / (1 + off * off * .04)) + _Hue.rgb * .20 + float3(.34, .29, .24);   /* (the last is the fire in the sky and the star) */ float grey = dot(light, float3(.3, .5, .2));
                float glint = pow(saturate(cos(th * 1.0 + age * 2.1 * exp(-age * .10) + w.ph)), 16) * (1 - .8 * laid);
                o.c = min(tone * (lerp(grey.xxx, light, .35) * lit * 1.15), .80) + SHINE * (glint * min(grey * 1.6, .75)) + tone * (.9 * exp(-age * 5)); o.k = float4(far, i.b.y, laid, 0);
                #if defined(FOG_EXP2)
                float f = unity_FogParams.x * far; o.c *= max(.5, exp2(-f * f));
                #endif
                return o;
            }
            fixed4 frag(V i, float front : VFACE) : SV_Target { return fixed4(saturate(i.c * (front > 0 ? 1 : .72) * (1 - .22 * i.k.y * i.k.y)), 1); }
            ENDCG
        }
    }
}
