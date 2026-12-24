Shader "StarlightCabaret/Finery"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "Finery.cginc"
        float _Fill;      // a lamp of its own, where no light reaches
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input
        {
            fixed4 color : COLOR; nointerpolation float4 mat; float4 at; float3 eye; float4 spot; nointerpolation float3 moon; nointerpolation float3 moonX; nointerpolation float3 moonY; float3 worldNormal; float facing : VFACE; INTERNAL_DATA
        };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            Move(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2);
            float3 t = normalize(cross(v.normal, abs(v.normal.y) < .85 ? float3(0, 1, 0) : float3(0, 0, 1)));
            v.tangent = float4(t, 1);
            o.mat = v.texcoord; o.at = v.texcoord3; o.spot = float4(v.vertex.xyz, 0);
            // How far off it is looked at from, through whatever lens: 0 close by, 1 from eight metres.
            float away = distance(_WorldSpaceCameraPos, mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz) * 1.43 / max(unity_CameraProjection._m11, .1); o.spot.w = unity_OrthoParams.w > .5 ? 0 : smoothstep(4.0, 8.0, away);     // the fitting room looks without perspective
            // Where the moon has got to, and which way the cloth lies there.
            const float3 m0 = float3(0, .7142 - Origin, -.4350); const float mt = .5366;
            o.moon = Hang(m0, mt); o.moonX = Hang(m0 + float3(.03, 0, .001), mt) - o.moon; o.moonY = Hang(m0 + float3(0, .03, .0068), mt - .031) - o.moon;
            float3 e = ObjSpaceViewDir(v.vertex), b = cross(v.normal, t);
            o.eye = float3(dot(e, t), dot(e, b), dot(e, v.normal));    // along the surface, up it, out of it
        }
        float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float noise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
        }
        // How much of a pixel a line covers: thin ones fade with distance and never break up.
        float Line(float d, float w, float px) { px = max(px, 1e-4); return saturate((w - abs(d)) / px + .5) * saturate(w * 2.4 / px); }

        // The room as polished metal shows it: three tall bright windows, a pale ceiling, a dark floor with a little light on it.
        float Room(float3 r)
        {
            float az = atan2(r.x, r.z), h = r.y;
            float w = .5 + .5 * sin(az * 3 + 1.0), v = .5 + .5 * sin(az * 5 + 2.6);
            w = w * w * w; v *= v; v = v * v * v;
            float e = .19 + (w * 1.15 + v * .60) * exp(-(h - .14) * (h - .14) * 5);
            e += .34 * smoothstep(.05, .95, h) + .75 * smoothstep(.09, .02, abs(h - .62));
            return e * smoothstep(-.62, -.02, h) + .20 * smoothstep(-.45, -.95, h) + .03;
        }
        // From bronze shadow through the metal's own colour to a pale light.
        float3 Metal(float3 base, float e)
        {
            float3 c = lerp(base * base * float3(.20, .26, .5) + base * .05, base * .98, smoothstep(.02, .46, e));
            return lerp(c, lerp(base, 1, .46) * 1.55, smoothstep(.42, 1.25, e));
        }
        static const float3 Amber = float3(1, .52, .16);
        // The light of the sand on what stands round it.
        float Warm(float3 spot, float3 n) { float3 to = float3(0, .86 - Origin, 0) - spot; float d2 = dot(to, to); return saturate(dot(n, to) / sqrt(d2) * .75 + .35) * .055 / (d2 + .035) * lerp(.3, 1, _Live); }

        static const float R = .305, H = .222;      // the open frame
        static const float Plate = .200, Bulb = .206, Rod = .188;
        float Waist(float y) { float a = saturate(abs(y) / Plate), t = saturate(a / .60); return .036 + (Bulb - .052) * pow(t * t * (3 - 2 * t), .72) * (1 - .34 * smoothstep(.60, 1.08, a)); }
        // What is seen through the frame: two bulbs between plates of their own, turning together, and sand that lies level.
        float3 Hourglass(float3 p, float3 d, float quiet, float px)
        {
            float a = dot(d.xz, d.xz), b = dot(p.xz, d.xz), c = dot(p.xz, p.xz) - R * R;
            float far = (-b + sqrt(max(b * b - a * c, 0))) / max(a, 1e-4);
            float ends = ((d.y > 0 ? H : -H) - p.y) / (abs(d.y) < 1e-4 ? 1e-4 : d.y);
            bool lid = ends < far; far = min(far, max(ends, 0));
            float s, k; sincos(_Glass.x, s, k);
            float size = min(1, .216 / (Plate * abs(k) + Bulb * abs(s)));        // it draws in to turn within the frame
            float3 q = float3(p.x * k + p.y * s, p.y * k - p.x * s, p.z) / size, e = float3(d.x * k + d.y * s, d.y * k - d.x * s, d.z);
            float run = _Glass.y, fullness = .034, empty = -.058;
            const int N = 28; float dt = far / N; float was = 0; float3 lit = 0; float seen = 1, warm = 0; int walls = 0;
            float turning = s * s, gap = 1, thick = max(.007, px * .75) / size;
            // Two rods hold its plates together: it turns as one thing.
            float rodAt = 1e3; float rodLit = 0; float ea = max(dot(e.xz, e.xz), 1e-4);
            for (int j = -1; j <= 1; j += 2)
            {
                float2 to = float2(j * Rod, 0) - q.xz; float zt = dot(to, e.xz) / ea; float miss = length(q.xz + e.xz * zt - float2(j * Rod, 0));
                if (miss < max(.0105, thick * .9) && abs(q.y + e.y * zt) < Plate && zt > 0 && zt * size < min(far, rodAt)) { rodAt = zt * size; rodLit = 1 - miss / max(.0105, thick * .9); }
            }
            float glint = lerp(-.34, .34, saturate((_Glass.x - .35) / 2.4)), body_ = 0;
            for (int i = 0; i < N; i++)
            {
                float z = (i + .5) * dt; float3 m0 = p + d * z, m = q + e * (z / size); float rho = length(m.xz), w = Waist(m.y), in_ = rho - w, ay = abs(m.y);
                if (z > rodAt) { lit += seen * Metal(float3(.82, .47, .070), .22 + .85 * rodLit * rodLit); seen = 0; break; }
                if (ay < Plate - .02) { gap = min(gap, abs(in_) + step(in_, 0)); body_ += saturate(-in_ * 28) * dt; }
                // Its own plates, of gold.
                if (ay > Plate - .024 && ay < Plate + .008 && rho < Bulb - .006)
                {
                    float edge_ = smoothstep(Bulb - .050, Bulb - .012, rho);
                    float turn = atan2(m.x, m.z), sh = .5 + .5 * sin(turn * 3 + _Glass.x * 2 + 1); 
                    lit += seen * Metal(float3(.80, .40, .045), .24 + edge_ * (.42 + .65 * sh * sh * sh * (1 - .6 * quiet))) + seen * Amber * .20 * (1 - edge_); seen = 0; break;
                }
                if (ay > Plate) { was = 0; continue; }
                if (in_ * was < 0 && walls < 3)
                {
                    // Crossing a bulb: a bright edge where the glass is seen along itself, and the room upon it.
                    float back_ = saturate(in_ / (in_ - was)); float3 g = m - e * (dt / size) * back_; float gr = max(length(g.xz), .001);
                    float slope = (Waist(g.y + .008) - Waist(g.y - .008)) / .016;
                    float3 n = normalize(float3(g.x / gr, -slope, g.z / gr)); float f = 1 - abs(dot(n, normalize(e)));
                    float3 r = reflect(normalize(e), walls == 0 ? n : -n); r = float3(r.x * k - r.y * s, r.y * k + r.x * s, r.z);
                    float room = Room(mul((float3x3)unity_ObjectToWorld, r)); f *= f;
                    lit += seen * (float3(.52, .70, 1) * (f * f * (.80 + .5 * turning * (1 - quiet)) + .02 + .05 * turning) + float3(.90, .95, 1) * smoothstep(.62, 1.15, room) * (walls == 0 ? .55 : .16) * (1 - .7 * quiet) + float3(.9, .97, 1) * turning * exp(-(g.y - glint) * (g.y - glint) * 700) * lerp(.62, .30, quiet));
                    seen *= 1 - .35 * f * f; walls++;
                }
                was = in_;
                float sg = m.y < 0 ? -1 : 1; float3 mid = float3(-s * sg * .105, k * sg * .105, 0) * size;     // the bulb's own middle, in the frame
                float up = k * sg, rel = (m0.y - mid.y) / size, level = sg < 0 ? lerp(empty, fullness, run) : lerp(fullness, empty, run);
                float2 across = m0.xz - mid.xz; float heap = max(0, 1 - length(across) / (.17 * size));
                level += (up < 0 ? .070 * heap : -.050 * heap) * abs(k) * abs(k) + .008 * sin(atan2(across.x, across.y) * 3 + 1);
                float top_ = level - rel;                                          // how deep under the surface
                float upright = saturate((abs(k) - .93) * 16) * saturate((1 - run) * 60 + .0);
                float jet = .0125 + .003 * sin(m0.y * 70 + _Flow * 11); bool stream = upright > .5 && rho < jet && m0.y < .02 && in_ < 0;
                bool sand = in_ < -.007 && top_ > 0;
                warm += exp(-rho * rho * 260) * dt * .8 + saturate(1 + top_ * 14) * step(in_, 0) * dt * .55;
                if (stream)
                {
                    float beads = .72 + .5 * hash(float2(floor(m0.y * 58 + _Flow * 9), 3));
                    lit += seen * float3(1.5, .98, .42) * beads; seen = 0; break;
                }
                if (sand)
                {
                    // Lit from its own surface: pale on top, amber within, brown at the glass. Grains in handfuls.
                    float2 g = float2(atan2(m.x, m.z) * 9, m.y * 46); float grain = hash(floor(g)) * .5 + hash(floor(g * 2.3 + 5)) * .5;
                    float crest = exp(-top_ * 34), deep = saturate(top_ * 9);
                    float side = saturate(.62 - d.x * m0.x * 1.6 + m0.x * 1.3);
                    float3 gold = lerp(float3(.86, .40, .060), float3(.36, .115, .012), deep) * (.55 + .65 * side);
                    gold += crest * float3(.62, .42, .16); gold *= .80 + .42 * lerp(grain, .5, quiet); gold += step(.955, grain) * float3(.8, .6, .3) * (1 - quiet); gold *= 1 + .55 * quiet;
                    gold += float3(1.1, .62, .18) * exp(-dot(across, across) / (size * size) * 420) * step(up, 0) * exp(-top_ * 60);
                    lit += seen * gold * 1.05; seen = 0; break;
                }
            }
            // The outline of the glass, plain while it turns; and the glass itself, a cool body.
            lit += seen * float3(.55, .78, 1) * saturate((thick - gap) / thick * 1.6) * (.18 + .75 * turning);
            lit += seen * float3(.16, .27, .46) * body_ * (.35 + .70 * turning);
            lit += Amber * warm * 1.10 * (.40 + .60 * seen);
            // Behind it: the cloak's lining in its light, two more posts; above and below, the plates' warm undersides.
            float3 x = p + d * far; float az = atan2(x.x, x.z);
            float3 behind = float3(.026, .016, .085) * (.8 + .5 * sin(az * 11 + 1)) + float3(.20, .050, .060) * exp(-dot(x.xy, x.xy) * 16) * .8;
            float post = min(abs(az - 2.077), abs(az + 2.077)); behind = lerp(behind, Metal(float3(.80, .40, .045), .22 + .8 * smoothstep(.045, .0, abs(post - .012))), smoothstep(.055, .040, post));
            float rl = length(x.xz) / R; float cutring = smoothstep(.035, .015, abs(rl - .80)) + smoothstep(.030, .012, abs(rl - .92));
            float3 plate = Metal(float3(.82, .47, .070), (.10 + .75 * Room(mul((float3x3)unity_ObjectToWorld, float3(d.x, -d.y, d.z))) * smoothstep(.45, 1, rl)) * (1 - .75 * saturate(cutring))) + Amber * .20 * exp(-rl * rl * 3);
            return lit + seen * (lid ? plate : behind);
        }

        // ---- the moon, sewn on
        float Crater(float2 q, float2 c, float r) { float d = length(q - c) / r; return smoothstep(1.7, 1.0, d) * .45 - smoothstep(1.05, .25, d); }
        float Relief(float2 q)
        {
            float h = Crater(q, float2(.36, -.42), .15) + Crater(q, float2(-.46, -.36), .12) * .8 + Crater(q, float2(.05, -.66), .10) * .7 + Crater(q, float2(.52, .30), .10) * .7;
            return h * .045 + noise(q * 3.1 + 7) * .040 + noise(q * 7.3 + 1) * .012;
        }
        float3 MoonFace(float2 q, float px, out float3 bump, out float disc)     // the disc of radius 1
        {
            float r = length(q); disc = saturate((1 - r) / px + .5);
            float age = _Glass.w, edge = cos(6.2831853 * age) * sqrt(saturate(1 - q.y * q.y));
            float day = smoothstep(-.12, .12, age < .5 ? q.x - edge : -q.x - edge);
            float e = max(px, .05), h = Relief(q); float2 g = float2(Relief(q + float2(e, 0)) - h, Relief(q + float2(0, e)) - h) / e;
            float dome = smoothstep(.55, 1, r); bump = normalize(float3(-g * 1.6 + q * dome * .7, 1));
            // The seas, where everybody knows them.
            float2 w = q + (noise(q * 5 + 2) - .5) * .16;
            float sea = saturate(smoothstep(.40, .22, length(w - float2(-.36, .32))) + smoothstep(.27, .13, length(w - float2(.14, .44))) + smoothstep(.27, .13, length(w - float2(.34, .16))) + smoothstep(.33, .16, length((w - float2(-.52, -.06)) * float2(1, .8))) + smoothstep(.22, .10, length(w - float2(-.14, -.34))) * .8 + smoothstep(.15, .07, length(w - float2(.64, .32))) * .9);
            float light = saturate(dot(bump, normalize(float3(age < .5 ? .5 : -.5, .50, .95))));
            float thread = 1 + .10 * sin((q.x * .8 + q.y * .6) * 105) * saturate(.018 / px - .4);
            float3 lit = lerp(float3(.93, .92, .86), float3(.42, .49, .68), sea * .78) * (.34 + .94 * light * light) * (1 - .30 * dome * dome);
            float3 night = lerp(float3(.075, .125, .34), float3(.045, .080, .24), sea) * (.55 + .7 * light);
            float rim = smoothstep(1 - max(.06, px * 1.6), 1 - .01, r);
            return lerp(lerp(night, lit, day), lerp(float3(.30, .38, .62), float3(.98, .96, .88), day), rim * .75) * thread;
        }
        float Spark(float2 q, float size, float px)       // four slim points
        {
            q = abs(q) / size; float d = 1 - (sqrt(q.x + 1e-4) + sqrt(q.y + 1e-4)); px /= size;
            return saturate(d / max(px * 1.4, .02) + .35) * saturate(2.2 - px * 3);
        }
        float Seg(float2 p, float2 a, float2 b, float gap) { float2 d = b - a; float l = length(d); d /= l; float t = dot(p - a, d); return length(p - a - d * clamp(t, gap, l - gap)); }
        // Silver thread on the back of the cloak: an orbit round the moon with its beads, stars of three sizes, a few joined up.
        float3 Sky(float2 uv, float2 q, float rad, float px, float quiet)
        {
            static const float4 S[15] = {
                float4(.350, .905, .056, 0), float4(-.375, .835, .048, 1), float4(-.290, .455, .054, 2), float4(.385, .560, .044, 3),
                float4(.545, .745, .036, 4), float4(-.580, .640, .038, 5), float4(.215, .425, .030, 6), float4(-.500, .975, .028, 7),
                float4(.660, .960, .034, 8), float4(-.700, .840, .030, 9), float4(.560, .420, .036, 10), float4(-.520, .430, .030, 11),
                float4(.780, .640, .034, 12), float4(-.790, .560, .036, 13), float4(.030, .395, .026, 14) };
            float3 c = 0; float3 pale = float3(.62, .72, .95), warm = float3(.98, .80, .52);
            for (int i = 0; i < 15; i++)
            {
                float tw = .68 + .32 * sin(_Clock * (.5 + frac(i * .37) * 1.1) + i * 2.4);
                c = max(c, lerp(pale, warm, frac(i * .618) > .66) * Spark(uv - S[i].xy, S[i].z * 1.25, px) * tw * lerp(1, S[i].z > .043 ? .75 : 0, quiet) * (.45 + 9 * S[i].z));
            }
            float w = .0032; float l = 0;
            l = max(l, Line(Seg(uv, S[0].xy, S[4].xy, .035), w, px)); l = max(l, Line(Seg(uv, S[4].xy, S[3].xy, .035), w, px)); l = max(l, Line(Seg(uv, S[3].xy, S[10].xy, .035), w, px)); l = max(l, Line(Seg(uv, S[4].xy, S[8].xy, .035), w, px));
            l = max(l, Line(Seg(uv, S[1].xy, S[5].xy, .035), w, px)); l = max(l, Line(Seg(uv, S[5].xy, S[2].xy, .035), w, px)); l = max(l, Line(Seg(uv, S[5].xy, S[9].xy, .035), w, px));
            c = max(c, l * pale * .42 * (1 - quiet));
            // A dial round the moon: a thin ring, thirteen marks, and a bead that goes round it.
            float r = length(q), az = atan2(q.x, q.y); c = max(c, Line((r - 1.24) * rad, w, px) * float3(.80, .66, .42) * .70);
            float k = az * 13 / 6.2831853; float2 m = float2((frac(k + .5) - .5) * 6.2831853 / 13 * r, r - 1.36) * rad;
            c = max(c, (1 - quiet) * Line(length(max(abs(m) - float2(0, .010), 0)), .0045, px) * float3(.80, .66, .42) * .85);
            float ba = _Clock * .06; float bd = length(q - float2(sin(ba), cos(ba)) * 1.24) * rad; c = max(c, saturate((.012 - bd) / px + .5) * float3(1, .84, .55));
            return c;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.mat.z + .5);
            float ao = IN.color.a, metal = IN.mat.x, smooth = IN.mat.y;
            float3 base = GammaToLinearSpace(IN.color.rgb), emit = 0;
            float side = IN.facing >= 0 ? 1 : -1, fill = 1; float2 uv = IN.at.xy;
            float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), N = WorldNormalVector(IN, float3(0, 0, 1));
            float3 eye = normalize(IN.eye), bump = float3(0, 0, side);
            float3 we = normalize(T * eye.x + B * eye.y + N * eye.z); N *= side;
            // What light there is where they stand, never quite none.
            float3 sky = max(ShadeSH9(half4(0, 1, 0, 1)), 0), floor_ = max(ShadeSH9(half4(0, -1, 0, 1)), 0);
            float3 amb = min(sky * 1.1 + floor_ * .3, 1.2) + float3(.44, .45, .50);
            float nv = saturate(dot(N, we)); float px = max(max(fwidth(uv.x), fwidth(uv.y)), 1e-4);
            float quiet = IN.spot.w;
            float lamp = .30 + .70 * saturate(dot(N, normalize(we + float3(.35, .75, 0))));
            float3 inside = N; float warm = Warm(IN.spot.xyz, normalize(mul((float3x3)unity_WorldToObject, N)));

            if (kind == 2)
            {
                float3 mid = float3(0, .915 - Origin, 0);
                float3 d = -normalize(mul((float3x3)unity_WorldToObject, _WorldSpaceCameraPos - mul(unity_ObjectToWorld, float4(IN.spot.xyz, 1)).xyz));
                emit = Hourglass(IN.spot.xyz - mid, d, quiet, max(length(fwidth(IN.spot.xyz)) * .6, 1e-4)) * lerp(.35, 1, _Live);
                base = .006; metal = 0; smooth = .2; ao = 1; fill = 0;
            }
            else if (metal > .5)
            {
                float cut = 0;
                if (kind == 1)
                {
                    // Hours cut into the belt: a long one, two short, each with a bright lower lip.
                    float n = uv.x * (39 / 6.2831853), c = floor(n), f = frac(n) - .5; float tall = fmod(c + 390, 3) < .5 ? .0165 : .0085, y = uv.y - IN.at.z, wpx = fwidth(uv.x) * (39 / 6.2831853);
                    cut = saturate((.17 - abs(f)) / max(wpx, .02) + .5) * saturate((tall - abs(y)) / max(px, .002) + .5);
                }
                float rank = IN.mat.w, e = Room(reflect(-we, N)) * lerp(.35, 1, ao);
                // From far off: the crown one clear gold, the frame a calm one, the small things gone into the dark.
                e = lerp(e, .30 + .28 * saturate(N.y * .5 + .5) + .25 * lamp, quiet * .72);
                if (rank > .7) e = max(e, .30 + .16 * lamp);
                emit = Metal(base, e) * amb * 1.05 + base * Amber * warm * .55;
                emit *= lerp(1, rank > .7 ? 1.12 : rank > .3 ? .62 : .16, quiet); base *= lerp(1, rank > .7 ? .9 : rank > .3 ? .55 : .14, quiet); smooth = lerp(smooth, .30, quiet); cut *= 1 - .6 * quiet;
                if (rank <= .3) emit += float3(.006, .012, .050) * quiet * amb;
                emit *= 1 - .86 * cut; base *= 1 - .8 * cut;
            }
            else if (kind == 3 || kind == 4)
            {
                float valley = saturate(.5 + .5 * IN.at.w * (kind == 3 ? 1 : -1)), edge = IN.at.z;
                float shade = lerp(.20, 1.08, smoothstep(.04, .85, valley));
                bool back = uv.y < 1.06 && edge < 1 && kind == 3;
                if (kind == 3)
                {
                    // Velvet: nearly black looked at squarely, a cool bloom where it turns away.
                    float bloom = pow(1 - nv, 2.0), nap = .86 + .28 * noise(uv * float2(26, 9));
                    emit = (float3(.0070, .0250, .108) * (.30 + 1.30 * lamp) + float3(.080, .210, .60) * bloom * (.35 + .80 * lamp)) * nap * shade * 1.50;
                    base = float3(.018, .046, .150) * shade;
                }
                else
                {
                    // Satin, plum, with the sand's light upon it.
                    float gleam = Room(reflect(-we, normalize(N + float3(0, .25, 0))));
                    emit = float3(.135, .020, .175) * (.40 + .9 * lamp) * shade + float3(.50, .15, .56) * smoothstep(.35, 1.2, gleam) * .55 * shade;
                    base = float3(.10, .020, .13) * shade; smooth = .55;
                    emit += float3(.95, .33, .10) * warm * .34 * shade;
                    float2 c = floor(uv / .085), f = frac(uv / .085) - .5; float h = hash(c); f -= (float2(h, hash(c + 4.7)) - .5) * .5;
                    emit += step(.62, hash(c + 2.2)) * saturate((.075 - length(f)) / max(px / .085, .04) + .4) * saturate(.05 / px * .2) * float3(.75, .55, .85) * (.35 + .35 * sin(_Clock * (.6 + h) + h * 30));
                }
                emit *= amb * 1.55 * (1 - .22 * quiet);
                if (back)
                {
                    const float rad = .178; float disc; float3 bm;
                    // Drawn on one flat plane laid on the cloth and turned a little to whoever looks: folds and slopes do not pull it out of round.
                    float3 eyeAt = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, ray = IN.spot.xyz - eyeAt, mx = normalize(IN.moonX), my = normalize(IN.moonY - mx * dot(IN.moonY, mx)), flat_ = cross(my, mx);
                    float3 seen = normalize(eyeAt - IN.moon); flat_ *= dot(flat_, float3(IN.moon.x, 0, IN.moon.z)) < 0 ? -1 : 1; float square = dot(flat_, seen);
                    float3 plane_ = normalize(lerp(flat_, seen, .62 * smoothstep(.05, .45, square))); my = normalize(my - plane_ * dot(my, plane_)); mx = normalize(mx - plane_ * dot(mx, plane_) - my * dot(mx, my));
                    float down = dot(ray, plane_); float3 hit = eyeAt + ray * (dot(IN.moon - eyeAt, plane_) / (abs(down) < 1e-4 ? -1e-4 : down)) - IN.moon;
                    float2 cloth_ = (uv - float2(0, .7142)) / rad, q = lerp(cloth_, float2(dot(hit, mx), dot(hit, my)) / rad, smoothstep(.05, .30, square) * smoothstep(3.2, 2.2, length(cloth_)));
                    float3 face = MoonFace(q, max(max(fwidth(q.x), fwidth(q.y)), 1e-3), bm, disc); float cloth = lerp(.62, 1, shade) * (.62 + .38 * lamp);
                    float away = max(0, length(q) - 1); float halo = exp(-away * 3.4) * .55 + exp(-away * 11) * .55;
                    emit += float3(.10, .20, .56) * halo * (1 - disc) * cloth;
                    float3 sewn = Sky(uv, q, rad, px, quiet) * cloth * saturate((edge - .055) / .02);
                    emit = lerp(emit + sewn * 1.35 * (1 - disc), face * cloth * 1.12, disc); base = lerp(base, .10, disc);
                    bump = normalize(lerp(float3(0, 0, 1), bm, disc * .8)) * float3(1, 1, side);
                }
                if (edge < .9)
                {
                    // The border: a thread of silver, a row of small beads.
                    float along = abs(ddx(edge)) + abs(ddy(edge)); float line_ = Line(edge - .024, .0060, along);
                    float run = kind == 3 ? (edge < 1 ? uv.x : 0) : uv.x; float2 b = float2(frac(run / .044) - .5, (edge - .044) / .044); float beads = saturate((.17 - length(b)) / max(px / .044, .05) + .4) * saturate(.022 / px - .5);
                    float sew = saturate(line_ + beads * .8) * (1 - .85 * quiet); float3 silver = Metal(float3(.50, .57, .76), .30 + .9 * smoothstep(.2, .95, lamp) * shade) * amb;
                    emit = lerp(emit, silver, sew * .85);
                }
                if (_Glass.z >= 0)
                {
                    // At the hour the silver thread takes light from the top down; the cloth itself stays dark.
                    float v = uv.y - Origin, g = (v - lerp(.50, -.75, _Glass.z)) * 6; emit += emit * exp(-g * g) * 1.5 * smoothstep(0, .08, _Glass.z) * smoothstep(1, .88, _Glass.z);
                }
                emit *= lerp(.55, 1, _Live);
            }
            else if (kind == 6)
            {
                float3 bm; float disc; emit = MoonFace(uv * .98, max(px, .02), bm, disc) * (.55 + .5 * lamp) * lerp(.5, 1, _Live) * 1.05; base = .12;
                emit += float3(.10, .18, .42) * pow(1 - nv, 2);
            }
            else if (kind == 8)
            {
                // Midnight enamel with gold let into it: thirteen meridians, two circles, stars between them, and one great star at the pole behind.
                float r = length(uv), az = atan2(uv.x, uv.y), k = az * 13 / 6.2831853, f = frac(k) - .5, sc = 6.2831853 / 13 * max(sin(min(r, 2.6)), .15);
                float gpx = max(length(fwidth(uv)) * .7, 1e-3), l = Line(f * sc, .020, gpx) * smoothstep(.50, .56, r) * (1 - .5 * step(.5, frac(floor(k) * .5 + .25)) * smoothstep(1.0, .9, r));
                l = max(l, Line(r - .98, .017, gpx)); l = max(l, Line(r - .54, .022, gpx));
                float pts = abs(frac(az * 8 / 6.2831853) - .5) * 2, odd = step(.5, frac(floor(az * 8 / 6.2831853 + .5) * .5)); float reach = lerp(.13, lerp(.46, .30, odd), pow(saturate(1 - pts), 1.6));
                float star = saturate((reach - r) / gpx + .5); float facet = .5 + .5 * sign(frac(az * 8 / 6.2831853) - .5);
                float2 c = float2(floor(k), floor(r / .22)); float h = hash(c + 1.7); float2 o_ = float2((frac(k) - .5) * sc, (frac(r / .22) - .5) * .22) - (float2(h, hash(c + 5.1)) - .5) * float2(.10, .06);
                float dots = step(.35, h) * step(.62, r) * Spark(o_, .060 + .05 * hash(c + 9), gpx) * (.7 + .3 * sin(_Clock * (.5 + h) + h * 40));
                float e = Room(reflect(-we, N)), bloom = pow(1 - nv, 2.4);
                emit = (float3(.0085, .024, .125) * (.45 + 1.15 * lamp) + float3(.10, .24, .62) * bloom * .55 + float3(.40, .55, .95) * smoothstep(.45, 1.2, e) * .30 * (1 - .6 * quiet)) * amb * 1.15 * lerp(.6, 1, ao);
                float3 gold = Metal(float3(.90, .55, .10), .26 + .62 * lamp * lamp + .35 * e * (1 - quiet)) * amb;
                emit = lerp(emit, gold * lerp(.78, 1.12, facet), star); emit = lerp(emit, gold * .80, saturate(l) * (1 - star) * (1 - .75 * quiet));
                emit += dots * (1 - star) * (1 - saturate(l)) * float3(.62, .72, .95) * .75 * (1 - quiet) * amb;
                base = lerp(base, float3(.6, .36, .08), saturate(star + l)) * .8; smooth = lerp(smooth, .3, quiet);
            }
            else if (kind == 5)
            {
                // A cut stone: dark in the middle of a facet, a flash when a window falls on it, a light deep inside.
                float e = Room(reflect(-we, N)), in_ = Room(refract(-we, N, .6) * float3(-1, 1, -1));
                emit = (1 - .65 * quiet) * (base * (.10 + .9 * in_ * in_) + float3(.75, .88, 1) * smoothstep(.55, 1.2, e) * .9 + base * float3(.35, .7, 1) * .35 * nv) * (amb * .8 + .25); base *= .15;
            }
            else
            {
                // Leather, plain cloth, wood.
                if (kind == 7) base *= .94 + .12 * hash(floor(uv * float2(6, 60)));
                else
                {
                    float sheen = pow(1 - nv, 2.2); emit = (base * (.55 + 1.1 * lamp) + float3(.075, .15, .46) * sheen) * ao * amb * (IN.mat.w > .5 ? 1.0 : .85);
                    emit += (IN.mat.w > .5 ? 0 : .14) * float3(.55, .68, 1) * smoothstep(.55, 1.2, Room(reflect(-we, N))) * amb;
                    emit += (base + .012) * Amber * warm * .9;
                }
            }
            emit += fill * base * _Fill * (1 - .4 * metal) * (.35 + .65 * saturate(N.y * .45 + dot(N, we) * .75)) * ao * float3(1, .86, .66) * .42;
            o.Normal = bump;
            o.Albedo = base * lerp(.55, 1, ao); o.Metallic = metal * .65; o.Smoothness = saturate(smooth); o.Occlusion = ao; o.Emission = emit;
        }
        ENDCG
    }
    Fallback Off
}
