Shader "StarlightCabaret/GoldenRain"
{
    // Golden rain. The mesh is a heap of quads that know nothing but eight chances each (a, b); where a spark is at this
    // moment follows from its birth, its throw, the air's drag and the ground under it (_Ground: r height over the foot,
    // g how hard it is: 0 snow, 1 wood or stone). On wood it bounces twice, in snow it hops once and goes out.
    Properties
    {
        _Ground ("Heights round the foot (r), hardness (g)", 2D) = "black" {}
        _Reach ("Half the side of that patch, metres", Float) = 3.2
        _Age ("Seconds since the jet began", Float) = 0
        _Span ("Seconds it burns", Float) = 30
        _Foot ("Where it stands (xyz), height of the mouth over it (w)", Vector) = (0, 0, 0, .22)
        _Wind ("Wind, m/s", Vector) = (0, 0, 0, 0)
        _Fuse ("1: the small spray of a burning fuse", Float) = 0
        _Share ("Share of the sparks drawn", Range(0, 1)) = 1
        _Bright ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+9" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Show.cginc"
            sampler2D _Ground; float _Reach, _Age, _Span, _Fuse, _Share, _Bright; float4 _Foot, _Wind;
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : TEXCOORD1; half form : TEXCOORD2; };

            float2 ground(float2 xz) { float2 g = tex2Dlod(_Ground, float4(saturate(xz / _Reach * .5 + .5), 0, 0)).rg; return g; }
            // Thrown up with v against the air: terminal speed w = g / k.
            float3 fly(float3 v, float t, float k, float g, out float3 now)
            {
                float e = exp(-k * t), w = g / k; float3 drift = _Wind.xyz;
                now = float3(drift.x + (v.x - drift.x) * e, (v.y + w) * e - w, drift.z + (v.z - drift.z) * e);
                return float3(drift.x * t + (v.x - drift.x) * (1 - e) / k, (v.y + w) * (1 - e) / k - w * t, drift.z * t + (v.z - drift.z) * (1 - e) / k);
            }
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1);
                float cycle = _Fuse > .5 ? .34 : 2.9, k0 = _Age / cycle - i.a.x, n = floor(k0), birth = (n + i.a.x) * cycle, age = _Age - birth;
                if (birth < 0 || i.b.w > _Share) return o;
                float4 r = frac(i.a.yzwx * float4(1, 1, 1, 91.7) + n * float4(.7549, .5698, .4302, .3247) + i.b.xyzw * .37);
                float force = _Fuse > .5 ? 1 : flow_at(birth, _Span); if (r.w > .16 + .9 * force || force <= .003) return o;
                bool willow = i.b.x < .27 && _Fuse < .5, crackle = i.b.x > .87 && _Fuse < .5;
                // The throw: a dense heart and a wide, thinner crown.
                float wide = _Fuse > .5 ? 1.45 : lerp(.035, .36, pow(r.x, 1.7)) * lerp(1.25, 1, force), turn = 6.2832 * r.y;
                float speed = _Fuse > .5 ? .35 + 1.3 * r.z : lerp(2.4, 9.3, force) * lerp(.66, 1.05, sqrt(r.z)) * (1 - .35 * wide);
                float drag = _Fuse > .5 ? 5 : willow ? 1.75 : 1.05, pull = _Fuse > .5 ? 3 : willow ? 5.4 : 7.4;
                float3 v0 = float3(cos(turn) * sin(wide), cos(wide), sin(turn) * sin(wide)) * speed, now;
                float life = _Fuse > .5 ? .10 + .22 * r.w : (willow ? 2.7 : lerp(1.15, 2.5, frac(r.w * 7.3 + r.y)));
                if (age > life) return o;
                float up = _Foot.w; float3 at = fly(v0, age, drag, pull, now) + float3(0, up, 0); float landed = 0, quench = 1;
                if (_Fuse < .5)
                {
                    // When does it meet the ground? From past the top of its way, by Newton.
                    float top = log(1 + drag * v0.y / pull) / drag; float3 sp; float t = top + sqrt(2 * max(fly(v0, top, drag, pull, sp).y + up, .05) / pull) * 1.12;
                    for (int q = 0; q < 5; q++) { float3 p = fly(v0, t, drag, pull, sp); t -= (p.y + up - ground(p.xz).x - .012) / min(sp.y, -.6); }
                    t = max(t, top);
                    if (age > t)
                    {
                        float3 vl, spot = fly(v0, t, drag, pull, vl) + float3(0, up, 0); float2 g = ground(spot.xz); float hard = g.y, b = age - t; spot.y = g.x + .012;
                        float2 aside = (float2(frac(r.x * 17.3), frac(r.z * 23.9)) - .5) * lerp(.5, 1.5, hard);
                        float3 v1 = float3(vl.x * lerp(.22, .55, hard) + aside.x, -vl.y * lerp(.11, .40, hard) * (.65 + .7 * r.w), vl.z * lerp(.22, .55, hard) + aside.y);
                        float hop = 2 * v1.y / 9.2;
                        if (b < hop) { at = spot + v1 * b - float3(0, 4.6 * b * b, 0); now = v1 - float3(0, 9.2 * b, 0); }
                        else
                        {
                            spot += v1 * float3(hop, 0, hop); float c = b - hop, hop2 = hop * .42 * hard; float3 v2 = float3(v1.x * .5, 4.6 * hop2, v1.z * .5);
                            if (c < hop2) { at = spot + v2 * c - float3(0, 4.6 * c * c, 0); now = v2 - float3(0, 9.2 * c, 0); }
                            else { at = spot + v2 * float3(hop2, 0, hop2); now = 0; quench = saturate(1 - (c - hop2) / lerp(.16, .55, hard)); }
                        }
                        at.y = max(at.y, ground(at.xz).x + .010); landed = 1;
                    }
                }
                float left = 1 - age / life, heat = saturate(left * 1.25) * quench; if (heat <= 0) return o;
                float3 world = _Foot.xyz + at, view = mul(UNITY_MATRIX_V, float4(world, 1)).xyz, vv = mul((float3x3)UNITY_MATRIX_V, now);
                float size = (_Fuse > .5 ? .0030 : willow ? .0075 : lerp(.0045, .0088, r.x * r.x)) * (landed > .5 ? .85 : 1);
                // Never thinner than a hair of the picture: a far spark is dimmer instead.
                float dist = max(-view.z, .05), thin = dist * .00115, w = max(size, thin); float energy = min(1, size / thin);
                float open = _Fuse > .5 ? .022 : willow ? .100 : .044; float2 dir = vv.xy; float len = length(dir); dir = len > 1e-3 ? dir / len : float2(0, 1);
                float half_ = w + min(len * open * .5, willow ? .20 : .15); float2 c = i.uv * 2 - 1, off;
                float flash = 0;
                if (crackle)
                {
                    // Bursts with a snap somewhere on its way down.
                    float when = life * lerp(.42, .8, r.y), since = age - when; if (since > .10) return o;
                    flash = step(0, since) * (1 - since / .10);
                }
                if (flash > 0) { float2x2 m = float2x2(cos(r.x * 9), -sin(r.x * 9), sin(r.x * 9), cos(r.x * 9)); off = mul(m, c) * max(.055 + .05 * r.z, thin * 5); }
                else off = dir * c.y * half_ + float2(dir.y, -dir.x) * c.x * w;
                view.xy += off - (flash > 0 ? 0 : dir * (half_ - w));
                float blink = .72 + .28 * hash1(floor(_Age * 26) + i.b.y * 317);
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = c; o.form = flash > 0 ? 1 : 0;
                half3 hue = heat3(heat * (willow ? .60 : .80)); float3 lit = flash > 0 ? half3(1, .95, .82) * 3.4 * flash : hue * (1.35 + 1.9 * heat * heat) * blink * energy;
                o.col = half4(lit * _Bright * clear_air(dist, .25), 1); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                if (i.form > .5)
                {
                    float2 a = abs(i.uv); float r2 = dot(i.uv, i.uv), rim = saturate(1 - r2);
                    return half4(i.col.rgb * (exp2(-60 * min(a.x, a.y)) * exp2(-4 * r2) * rim + 1.4 * exp2(-46 * r2)), 0);
                }
                // Hot at its head (y = 1), cooling along its tail.
                float x = i.uv.x, y = i.uv.y * .5 + .5, tail = y * y, head = saturate(1 - max(i.uv.y - .8, 0) * 5);
                float wire = exp2(-13 * x * x), veil = exp2(-3 * x * x) * saturate(1 - x * x);
                return half4(i.col.rgb * (wire + veil * .28 * half3(1, .55, .22)) * tail * head, 0);
            }
            ENDCG
        }
    }
}
