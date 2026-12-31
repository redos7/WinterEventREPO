// The pond: ice that has been skated on, frosted, with thin snow blown over it. No mirror. Of the great tree it shows a soft shine of its colours, the more blurred the higher
// they hang and drawn out towards the eye; scratches and frost break it. One sheet over the ice; everything that belongs to the ice stands still in it.
Shader "StarlightCabaret/TreeIce"
{
    Properties { _Glow("Garlands' light", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-94" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #pragma multi_compile_fog
            #include "GreatTree.cginc"
            // _Foot: the tree's foot; _Air, _Wash: the colour of all its lamps together, and what lies over the yard now (the sky's fire, too); _Star: x how bright its lamp; _Wave: the wave that runs over the snow; _Lit: how much of the yard's own light there is
            sampler2D _Glow; float4 _Foot, _Air, _Wash, _Star, _Wave; float _Lit, _Gain;   // _Gain: how much of the tree's light the ice gives back; more while the tree burns low, so that its shine is there before the first lighting, too
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float2 q : TEXCOORD1; };
            V vert(float4 v : POSITION, float2 q : TEXCOORD0) { V o; o.w = mul(unity_ObjectToWorld, v).xyz; o.p = UnityWorldToClipPos(o.w); o.q = q; return o; }
            // The six old drifts of the map lie on this ice (Grounds.Pond: metres from its middle, size), white as snow and cut with a knife. The sheet lies over them, at every distance (no
            // depth offset: with one it lost to them close by and won farther off, and they were white and dark by turns), and where they are it is closed: ice in the tone of the ice round it, with a soft rim.
            static const float3 old_[6] = { float3(5.64, 0.07, 1.27), float3(4.82, -1.56, 0.94), float3(3.03, 2.00, 0.57), float3(0.67, -2.50, 0.94), float3(-0.40, -1.74, 1.20), float3(5.36, -0.23, 1.24) };
            float bed_(float2 on) { float near_ = 9, ragged = .30 * (n2(on * 1.9 + 4) - .5) + .12 * (n2(on * 6.3) - .5); [unroll] for (int k = 0; k < 6; k++) near_ = min(near_, length((on - old_[k].xy) / (old_[k].z * float2(1.5, .8)))); return smoothstep(1.85, 1.36, near_ + ragged * saturate(near_ - .9) * 2); }
            // Fine lines in one direction: short strokes, never two alike; `wide` of a cell, held at a pixel's breadth.
            float lines_(float2 p, float turn, float dense, float bend, float seed)
            {
                float s, c; sincos(turn, s, c); float2 far_ = float2(p.x * c + p.y * s, p.y * c - p.x * s); float cell_ = floor(far_.y * .21 + seed); far_.x += 5 * h1(cell_ + seed); float along = far_.x, off = (far_.y + bend * (1 + h1(cell_ * 3.3 + seed)) * sin(along * .30 + 6 * h1(cell_ + 9)) * 3) * dense, id = floor(off), f = abs(frac(off) - .5), px = max(fwidth(off), .0001), wide = max(.035, px * .75);
                float piece = along * (.28 + .55 * h1(id * 1.7 + seed)) + h1(id * 3.1 + seed) * 9, there = step(.76, h1(id * 5.3 + seed + floor(piece) * 7.7)) * smoothstep(0, .18, frac(piece)) * smoothstep(1, .70, frac(piece)); return there * smoothstep(wide, wide * .35, f) * min(1, .05 / wide) * saturate(1.5 - px * 1.6);
            }
            // Cracks deep in the ice: the edges between cells, only some of them.
            float crack_(float2 p)
            {
                float2 g = floor(p), f = frac(p), near_ = 0; float best = 8, edge = 8; [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) { float2 c = float2(x, y), r = c + .15 + .7 * float2(h2(g + c), h2(g + c + 37.7)) - f; float d = dot(r, r); if (d < best) { best = d; near_ = r; } }
                [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++) { float2 c = float2(i, j), r = c + .15 + .7 * float2(h2(g + c), h2(g + c + 37.7)) - f; if (dot(r - near_, r - near_) > .0001) edge = min(edge, dot(.5 * (near_ + r), normalize(r - near_))); }
                return edge;
            }
            fixed4 frag(V i) : SV_Target
            {
                float2 uv = i.w.xz; float3 eye = _WorldSpaceCameraPos - i.w; float far = length(eye); float3 v = eye / far; float flat_ = 1 - saturate(v.y), fres = .03 + .97 * flat_ * flat_ * flat_ * flat_;
                // What the ice is like here: matt frost in patches, thin snow drawn out along the wind, both denser towards the shore.
                float rim = length(i.q), warp = n2(uv * .8 + 11), patch_ = n2(uv * .47 + 3.7) * .40 + n2(uv * 1.35 + warp * 1.5) * .26 + n2(uv * 3.7 - warp) * .18 + n2(uv * 11) * .16, frost = smoothstep(.40, .72, patch_ + .16 * rim * rim); float2 wind = float2(.8, -.6), blown = float2(dot(uv, wind), dot(uv, float2(-wind.y, wind.x)));
                float drift = smoothstep(.56, .80, n2(blown * float2(.26, 1.05) + warp * 1.3) * .56 + n2(blown * float2(.9, 3.7) + warp) * .26 + n2(blown * float2(3, 13)) * .18 + .20 * smoothstep(.70, 1, rim)); float grain = n2(uv * 23) * .5 + n2(uv * 61) * .5, bed = bed_(i.q * float2(8.7, 4.75)); frost = max(frost, bed * (.14 + .34 * patch_));
                // The tree stands in it upside down, but a breath of colour is all that is left of it: where the ray that leaves the ice passes the tree, how high and how near, over a wide and
                // widening patch of its light.
                float2 w = uv - _Foot.xz, h = -v.xz / max(length(v.xz), .001); float slope = v.y / max(length(v.xz), .001), way = -dot(w, h), miss = length(w + h * way), y0 = slope * way; float3 shine = 0; float sum = 0;
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float t = (k - 3) / 3.0, y = max(.4, y0 + (y0 * .16 + .6) * t * 1.7), soft = .45 + .13 * y, r = radius_(saturate(y / TREE_TALL)), near_ = way - r * .7; float2 at = w + h * near_; float turn = atan2(at.y, at.x) / TAU, spread = soft / max(TAU * (r + .8), 1); float weight = exp(-t * t * 1.6), covers = smoothstep(r + soft * 1.6, r - soft * 1.2, miss) * smoothstep(17.6, 13, y) * step(0, way);
                    float high = clamp(y / TREE_TALL, .13, .95); shine += (tex2Dlod(_Glow, float4(turn - spread, high, 0, 0)).rgb + tex2Dlod(_Glow, float4(turn, high, 0, 0)).rgb * 1.4 + tex2Dlod(_Glow, float4(turn + spread, high, 0, 0)).rgb) * (weight * covers / 3.4); sum += weight;
                }
                shine *= _Gain / sum; float top = y0 - TREE_TALL - .6; shine += float3(1, .66, .33) * (_Star.x * .30 * exp(-(top * top * .10 + miss * miss * .16)) * step(0, way)); shine += _Wash.rgb * .30;
                float clear_ = (1 - .80 * frost) * (1 - .88 * drift); float3 c = shine * (fres * .34 * (.45 + .55 * clear_) * (.80 + .40 * grain));
                // Scratches, skates' long marks and cracks catch what light there is as short bright strokes.
                float marks = lines_(uv, .35, 4.6, .34, 3) + lines_(uv, 1.42, 3.7, -.42, 17) + lines_(uv, 2.41, 5.2, .28, 29) + .7 * lines_(uv, 2.95, 8.5, .15, 41), edge = crack_(uv * .34 + .25 * float2(n2(uv * .9), n2(uv * .9 + 7))), vein = smoothstep(.016 + fwidth(uv.x) * .2, 0, edge) * step(.42, n2(uv * .22 + 5)); marks *= 1 - .85 * drift;
                float ring = 0; if (_Wave.y > 0 && _Wave.x > 0) { float reach = 31 * (1 - exp(-_Wave.x / 2.6)), x = length(w) - reach + 1.3 * (n2(uv * .7) - .5); ring = exp(-x * x * .9) * saturate(1.3 - _Wave.x * .2) * min(_Wave.y, 1.5); }
                float3 yard = float3(.30, .46, .82) * _Lit + _Air.rgb * .24; c += marks * (shine * (.20 + .50 * fres) + yard * .030 + float3(1, .78, .48) * (ring * .55)) + vein * yard * .034 + float3(1, .80, .52) * (ring * .06 * smoothstep(.70, .95, grain) * (.4 + frost));
                // The ground of it: milky blue grey, white where frost and snow lie.
                float cover = max(lerp(.62, .93, saturate(frost * .7 + drift)), .965 * bed); float3 milk = lerp(float3(.036, .052, .074), float3(.090, .115, .150), frost * (.70 + .6 * grain)); milk = lerp(milk, float3(.25, .29, .35), drift * (.75 + .4 * grain)); c += milk * yard * cover;
                float shore = smoothstep(1, .985, rim); c *= shore; cover *= shore;
                #if defined(FOG_EXP2)
                float f = unity_FogParams.x * far; f = max(.5, exp2(-f * f)); c *= f;
                #endif
                return fixed4(saturate(c), cover);
            }
            ENDCG
        }
    }
}
