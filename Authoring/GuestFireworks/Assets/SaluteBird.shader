Shader "StarlightCabaret/SaluteBird"
{
    // The firebird: feathers of fire on wings that beat, a tail that follows the way it has flown, each plume with an eye of
    // gold and turquoise, and the embers it loses (_Shed). Where a feather was a moment ago follows from the clock too, so an
    // ember leaves from where it really was.
    Properties
    {
        _Now ("Seconds since it took off", Float) = 0
        _Wing ("Beats a second, how far, open, size", Vector) = (1.1, .6, 1, 1)
        _Shed ("1: the embers", Float) = 0
        _Gone ("Dissolved", Range(0, 1.3)) = 0
        _Burn ("Brightness", Float) = 1
        _Tail ("Seconds the tail is long, its spread", Vector) = (1.2, 1, 0, 0)
        _Floor ("Height of the ground", Float) = -100
        _Share ("Share of the embers", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SaluteWay.cginc"
            float _Now, _Shed, _Gone, _Burn, _Floor, _Share; float4 _Wing, _Tail, _SalWind;
            // vertex: a point of the bird at rest (x aside, y up, z ahead). uv: side, along, kind (0 body, 1 wing, 2 tail, 3 eye of a plume, 4 crest), its share of the span or its place in the fan.
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; float4 c : TEXCOORD2; };
            struct Pixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 k : TEXCOORD1; };
            float3 bird(float3 p, float kind, float fan, float along, float t)
            {
                float4 w = way(t); float3 f = way_dir(t), r = normalize(cross(float3(0, 1, 0), f) + float3(1e-4, 0, 0)), u = cross(f, r); float cs = cos(w.w), sn = sin(w.w); float3 r2 = r * cs + u * sn, u2 = u * cs - r * sn;
                float beat = 6.2832 * _Wing.x * t, z = _Wing.w, open = saturate(_Wing.z);
                if (kind > .5 && kind < 1.5)
                {
                    float x = abs(p.x), s = fan, sg = p.x < 0 ? -1 : 1, a = _Wing.y * (.45 + .75 * s) * sin(beat - 1.35 * s) + .16 + (1 - open) * 1.15, tip = _Wing.y * cos(beat - 1.35 * s - along * .9) * along * along * .55;
                    p = float3(sg * x * cos(a) * lerp(.35, 1, open), p.y + x * sin(a) - tip, p.z - (1 - open) * x * .5);
                }
                else if (kind > 1.5 && kind < 3.5)
                {
                    float back = along * _Tail.x, spread = fan * _Tail.y; float4 q = way(t - back); float3 root = w.xyz + (r2 * (fan * .22) + u2 * .02 - f * 1.15) * z; float3 wave = r * (spread * 1.9 * pow(along, .85) + .42 * along * sin(beat * .62 - along * 4.6 + fan * 3)) + float3(0, 1, 0) * (.40 * along * sin(beat * .5 - along * 3.8 + fan * 5) - .75 * along * along + .35 * (1 - fan * fan) * along);
                    float3 rear = w.xyz - f * (1.15 + along * 5.2) * z; return lerp(root, lerp(rear, q.xyz, .55) + wave * z, smoothstep(0, .22, along));
                }
                else p.y += .06 * sin(beat + 1.6);
                p *= z; return w.xyz + r2 * p.x + u2 * p.y + f * p.z;
            }
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); float kind = i.uv.z, px, dist; float3 p, view;
                if (_Shed > .5)
                {
                    // c: when in its cycle, chances. An ember lets go, brakes, sinks, dims; now and then one flashes.
                    if (i.c.w > _Share) return o; float cycle = 2.6, k = _Now / cycle - i.c.x, n = floor(k), born = (n + i.c.x) * cycle, lag = _Now - born; if (born < 0 || born > _WayTime.x) return o; float3 r = frac(i.b.yzw * 5.7 + n * float3(.7549, .5698, .4302)), kick = hash3(n * 13.7 + i.b.x * 511) - .5; float mine = 1 + 1.6 * r.x; if (lag > mine) return o;
                    float gone = saturate(_Gone * 1.4 - r.z * .4); float3 a = bird(i.vertex.xyz, kind, i.uv.w, i.b.w, born), v = (bird(i.vertex.xyz, kind, i.uv.w, i.b.w, born + .03) - a) / .03; float s = (1 - exp(-1.8 * lag)) / 1.8; p = a + v * .30 * s + kick * 2.2 * s + _SalWind.xyz * (lag - s) * .8; p.y -= 1.5 * (lag - s); if (p.y < _Floor + .02) return o;
                    view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz; dist = -view.z; if (dist < .3) return o; px = dot_at(dist); float u = lag / mine, size = .030 + .05 * r.y * r.y, w = max(size, px * .8), flash = r.z > .6 ? exp(-pow((u - .3 - r.y * .5) * 24, 2)) : 0; view.xy += i.uv.xy * w * 1.5 * (1 + flash * 1.6);
                    o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = float4(i.uv.xy, 9, 0); float bright = min(1, size / (px * .8)) * _Burn; o.k = float4(saturate((1 - u) * .95) + flash, (1 - u) * bright * (1.5 + flash * 3), 0, 0); return o;
                }
                float along = i.uv.y; float eye = kind > 2.5 && kind < 3.5 ? 1 : 0; float t = _Now; if (eye > 0) along = i.c.w; p = bird(i.vertex.xyz, kind, i.uv.w, kind < .5 || kind > 3.5 ? i.uv.y : along, t); view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz; dist = -view.z; if (dist < .3) return o; px = dot_at(dist);
                // Which way the feather runs in the picture: from this point to the next of the same feather.
                float3 q = kind > 1.5 && kind < 3.5 ? bird(i.vertex.xyz, kind, i.uv.w, along - .03, t) : bird(i.vertex.xyz + i.c.xyz * .06, kind, i.uv.w, along + .03, t); float3 vq = mul(UNITY_MATRIX_V, float4(q, 1)).xyz; float2 d = vq.xy / max(-vq.z, .1) - view.xy / dist; float l = length(d); d = l > 1e-5 ? d / l : float2(0, 1);
                if (eye > 0) { float w = i.c.x * _Wing.w; view.xy += (float2(d.y, -d.x) * i.uv.x + d * i.uv.y * 1.35) * w; o.uv = float4(i.uv.xy, 3, i.b.x); o.k = float4(1, _Burn, i.b.x, w / px); }
                else { float own = i.c.w * _Wing.w, w = max(own, px * .8); view.xy += float2(d.y, -d.x) * i.uv.x * w * 1.5; o.uv = float4(i.uv.x * 1.5, along, kind, i.b.x); o.k = float4(min(1, own / (px * .8)), _Burn, i.b.x, w / px); }
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float kind = i.uv.z; half3 c;
                if (kind > 8) { float r2 = dot(i.uv.xy, i.uv.xy); return half4(ember(min(i.k.x, 1)) * exp2(-4 * r2) * saturate(1 - r2) * i.k.y * _SalSight, 0); }
                // It goes out in spots that eat themselves outwards, their rims glowing.
                float spot = noise2(float2(i.uv.y * 7 + i.k.z * 31, i.k.z * 57 + i.uv.x)) , left = smoothstep(_Gone - .06, _Gone + .10, spot + .001), rim = left * (1 - smoothstep(_Gone + .06, _Gone + .22, spot)) * step(.001, _Gone);
                if (kind > 2.5 && kind < 3.5)
                {
                    float2 q = float2(i.uv.x, i.uv.y + .18); float r = length(q * float2(1.25, 1)), a = atan2(q.y, q.x); c = half3(1.5, .62, .10) * exp2(-60 * (r - .56) * (r - .56)) * 1.5 + half3(.05, 1.0, .92) * exp2(-55 * (r - .30) * (r - .30)) * 1.5 + half3(.42, .10, 1.2) * exp2(-26 * r * r) * 1.2 + half3(1.6, 1.4, 1) * exp2(-160 * dot(q - float2(.07, .08), q - float2(.07, .08)));
                    c += half3(1.3, .30, .04) * exp2(-7 * abs(r - .74)) * (.5 + .5 * sin(a * 22 + _Now * 3)) * saturate(1.1 - r) * .9; return half4(c * i.k.y * .85 * left * saturate((1 - r) * 5) * _SalSight, 0);
                }
                float x = abs(i.uv.x), y = i.uv.y, wide = saturate(i.k.w * .35 - .4), quill = exp2(-16 * x * x), vane = exp2(-2.1 * x * x) * saturate(1.5 - x), barb = .55 + .45 * sin(y * 90 - x * 9 + i.k.z * 30 - _Now * 8); float flame = noise2(float2(y * 9 - _Now * 5.5, i.k.z * 77 + i.uv.x * 1.3));
                float heat = saturate(.74 - .46 * y - .16 * x + .30 * (flame - .5)); if (kind < .5) heat = saturate(.60 - .22 * x + .2 * (flame - .5)); if (kind > 1.5 && kind < 2.5) heat = saturate(.66 - .20 * y + .25 * (flame - .5)); if (kind > 3.5) heat = .8;
                // Many feathers lie over one another: each gives little of its own but its quill and its rim.
                float over_ = kind < .5 ? .16 : kind < 1.5 ? .24 + .26 * y : kind < 2.5 ? .55 : .7;
                c = ember(heat) * (quill * 1.1 + vane * lerp(.42, barb * .55, wide)); c += half3(1.1, .05, .06) * vane * y * .75 * (.6 + .8 * flame); c += half3(1.6, .75, .18) * exp2(-40 * (x - .82) * (x - .82)) * .55 * wide * (1 - y * .5); c *= over_; if (kind > 1.5 && kind < 2.5) c += half3(.03, .55, .50) * exp2(-30 * (x - .75) * (x - .75)) * y * .8;
                c += half3(2, 1.3, .6) * rim * vane; return half4(c * i.k.x * i.k.y * left * _SalSight, 0);
            }
            ENDCG
        }
    }
}
