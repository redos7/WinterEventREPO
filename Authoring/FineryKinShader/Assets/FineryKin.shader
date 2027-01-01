Shader "StarlightCabaret/FineryKin"
{
    Properties { [NoScaleOffset] _Frames ("Pictures of the film", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "Seat.cginc"
        #define KIN_DRAPE(p, t) SeatFold(Hang(p, t), t, _Tuck.w)
        #include "Kin.cginc"
        sampler2D _Frames;
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input
        {
            fixed4 color : COLOR; nointerpolation float4 mat; float4 at; float3 eye; float3 spot; float3 worldNormal; float facing : VFACE; INTERNAL_DATA
        };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.spot = v.vertex.xyz;                    // where it is at rest: patterns stay on the cloth
            Move(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            float3 t = normalize(cross(v.normal, abs(v.normal.y) < .85 ? float3(0, 1, 0) : float3(0, 0, 1)));
            v.tangent = float4(t, 1);
            o.mat = v.texcoord; o.at = v.texcoord3;
            float3 e = ObjSpaceViewDir(v.vertex), b = cross(v.normal, t);
            o.eye = float3(dot(e, t), dot(e, b), dot(e, v.normal));
        }

        // The deer on the back, leaping: a body of far light with a bright edge. Metres on the cloth.
        float Limb(float2 p, float2 a, float2 b, float ra, float rb) { float2 d = b - a; float t = saturate(dot(p - a, d) / dot(d, d)); return length(p - a - d * t) - lerp(ra, rb, t); }
        float Join(float a, float b) { float h = saturate(.5 + .5 * (b - a) / .10); return lerp(b, a, h) - .10 * h * (1 - h); }
        float Deer(float2 uv, float px, out float3 col)
        {
            float2 q = float2(-uv.x, uv.y - .697) / .315 + float2(0, .22); col = 0; if (abs(q.x) > 1.2 || q.y < -.9 || q.y > 1.3 || uv.y > 1.2) return 0;
            float d = Limb(q, float2(-.40, .13), float2(.12, .18), .155, .165);
            d = Join(d, Limb(q, float2(.16, .20), float2(.42, .54), .13, .068));
            d = Join(d, Limb(q, float2(.42, .57), float2(.64, .48), .070, .034));
            float legs = min(Limb(q, float2(.20, .10), float2(.52, .02), .070, .034), Limb(q, float2(.52, .02), float2(.80, -.12), .034, .018));
            legs = min(legs, min(Limb(q, float2(.16, .06), float2(.42, -.17), .070, .034), Limb(q, float2(.42, -.17), float2(.62, -.38), .034, .018)));
            legs = min(legs, min(Limb(q, float2(-.44, .10), float2(-.66, -.16), .100, .036), Limb(q, float2(-.66, -.16), float2(-.92, -.36), .036, .018)));
            legs = min(legs, min(Limb(q, float2(-.38, .06), float2(-.50, -.26), .100, .036), Limb(q, float2(-.50, -.26), float2(-.70, -.54), .036, .018)));
            d = Join(d, legs); d = min(d, Limb(q, float2(-.52, .22), float2(-.64, .36), .045, .012)); d = min(d, Limb(q, float2(.40, .62), float2(.30, .72), .034, .008));
            float w = px / .315, line_ = Line(d + .022, .022, w), in_ = saturate(.5 - d / max(w, 1e-3));
            float dust = noise(q * 7 + float2(_Clock * .12, 0));
            col = Aurora(saturate(.15 + .55 * (q.x * .5 + .5) + .35 * dust)) * (.34 + .60 * dust) + line_ * float3(.95, .90, .68) * .95;
            return saturate(in_ * .85 + line_ + .35 * exp(-max(d, 0) * 14) * (1 - in_) * 0);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.mat.z + .5);
            float ao = IN.color.a, metal = IN.mat.x, smooth = IN.mat.y;
            float3 base = GammaToLinearSpace(IN.color.rgb), emit = 0;
            float side = IN.facing >= 0 ? 1 : -1, fill = 1; float2 uv = IN.at.xy;
            float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), N = WorldNormalVector(IN, float3(0, 0, 1));
            float3 eye = normalize(IN.eye), we = normalize(T * eye.x + B * eye.y + N * eye.z); N *= side;
            float3 amb = Ambient();
            float nv = saturate(dot(N, we)); float px = max(max(fwidth(uv.x), fwidth(uv.y)), 1e-4);
            float lamp = .30 + .70 * saturate(dot(N, normalize(we + float3(.35, .75, 0)))), rim = 1 - nv;
            float sky = Room(reflect(-we, N));

            if (metal > .5)
            {
                float cut = 0, lip = 0;
                if (kind == 1)
                {
                    // A vine cut into the band, a curl in each of its bends.
                    float x = uv.x * (16 / 6.2831853), y = (uv.y - IN.at.z) * 16 / 6.2831853 / .392, w = fwidth(x) + fwidth(y), f = frac(x) - .5, up = fmod(floor(x) + 64, 2) < .5 ? 1 : -1;
                    float vine = y - up * -.13 * cos(f * 3.14159); float2 q = float2(f, y - up * .055); float r = length(q), a = atan2(q.y * up, q.x);
                    float curl = abs(r - .165 + .055 * (a + 3.1416) / 3.1416);
                    float d = min(abs(vine), r < .20 ? curl : 9); d = min(d, max(r - .035, 0));
                    float rail = abs(abs(y) - .30);
                    cut = max(Line(d, .032, w), Line(rail, .022, w)); lip = Line(d - .045, .018, w) * (1 - cut);
                }
                float e = sky * lerp(.35, 1, ao);
                emit = Metal(base, e) * amb * 1.30;
                emit *= 1 - .84 * cut; emit += lip * base * amb * .6; base *= 1 - .8 * cut;
            }
            else if (kind == 2)
            {
                // Velvet: deep looked at squarely, a bloom where it turns away. The folds do the drawing.
                float shade = IN.at.z >= .999 ? 1 : lerp(.24, 1.08, smoothstep(.04, .85, saturate(.5 + .5 * IN.at.w)));
                float nap = .86 + .28 * noise(uv * float2(26, 9)), bloom = pow(rim, 2.0);
                float3 tint = lerp(base, 1, .16);
                emit = (base * (.20 + .95 * lamp) + tint * bloom * (.22 + .52 * lamp)) * nap * shade * lerp(.6, 1, ao) * amb * 1.65;
                base *= shade * .6;
            }
            else if (kind == 3)
            {
                // Fur: handfuls of it, lit softly from above, blue in its shadows.
                float2 q = uv * float2(58, 40); float tuft = noise(q) * .6 + noise(q * 2.3 + 4) * .4;
                float up = saturate(.5 + .5 * N.y), soft = saturate(.35 + .65 * lamp);
                float3 c = lerp(float3(.30, .34, .50), float3(1.0, .95, .86), saturate(soft * (.55 + .45 * up) + (tuft - .5) * .75));
                emit = c * (.72 + .42 * soft + .40 * pow(rim, 2.5)) * lerp(.62, 1, ao) * amb; base = c * .30;
            }
            else if (kind == 4)
            {
                // Staves of walnut, polished.
                float x = uv.x * (12 / 6.2831853), f = abs(frac(x) - .5) * 2, id = floor(x); float g = noise(float2(uv.x * 34 + id * 7, uv.y * 5 + id)) * .6 + noise(float2(uv.x * 90, uv.y * 9)) * .4;
                float seam = Line(1 - f, .07, fwidth(x) * 2);
                base *= (.62 + .62 * g) * (.86 + .22 * hash(float2(id, 3))) * (1 - .78 * seam);
                emit = (base * (.50 + 1.15 * lamp) + float3(1, .80, .55) * smoothstep(.55, 1.25, sky) * .16) * lerp(.4, 1, ao) * amb;
            }
            else if (kind == 5)
            {
                float g = step(.965, hash(floor(uv * 210))) * step(.4, frac(hash(floor(uv * 210) + 3) + _Clock * .2));
                emit = lerp(float3(.20, .30, .60), float3(.82, .90, 1), saturate(lamp * .75 + .35 * saturate(N.y))) * lerp(.65, 1, ao) * amb * 1.10 + g * .5; base *= .28;
            }
            else if (kind == 6)
            {
                // A leaf: a pale rib, ribs from it, light through its edges, a wet shine. The low ones are already half water.
                float v = abs(uv.x), rib = Line(uv.x, .055, fwidth(uv.x)), ribs = Line(frac(uv.y * 6 - v * 1.5) - .5, .055, fwidth(uv.y * 6 - v * 1.5) + 1e-3) * smoothstep(1, .3, v);
                float wet = smoothstep(-.12, -.40, IN.spot.y);
                float3 c = base * (.66 + .62 * IN.at.z); c = lerp(c, float3(.012, .30, .27), wet * .72);
                float bright = (.22 + 1.05 * lamp) * lerp(1.12, .60, smoothstep(.50, 1, v)) * lerp(.34, 1.16, smoothstep(.05, .75, uv.y));
                emit = c * bright + lerp(c, float3(.75, .90, .30), .35) * (rib * .42 + ribs * .16) + float3(.50, .62, .10) * c * 3 * pow(rim, 2) * .5;
                emit += float3(.75, .95, .80) * smoothstep(.62, 1.3, sky) * (.12 + .22 * wet);
                emit *= lerp(.40, 1, ao * ao) * amb * 2.35; base = c * .5;
            }
            else if (kind == 7)
            {
                // A petal: deeper at its foot, veins to the edge, light through it.
                float v = uv.x, u = uv.y; float veins = .90 + .16 * sin(v * 17 + sin(u * 5) * .6);
                float3 deep = base * base * .9 + base * .10, c = lerp(deep, base, smoothstep(.0, .75, u)) * veins;
                c = lerp(c, float3(.012, .008, .016), saturate(IN.at.z) * smoothstep(.34, .16, u)); c = lerp(c, lerp(base, 1, .86), saturate(-IN.at.z) * smoothstep(1.05, .35, u + .25 * v * v));
                emit = (c * (.42 + .80 * lamp) + base * pow(rim, 1.6) * .42) * lerp(.52, 1, ao) * amb * 1.75; base = c * .4;
            }
            else if (kind == 8 || kind == 12)
            {
                // Ice: dark and clear in the middle of a face, white on its edges, a window on it, cracks inside.
                float in_ = Room(refract(-we, N, .72) * float3(-1, 1, -1)); float crack = noise(IN.spot.xy * 46 + IN.spot.z * 31); crack = smoothstep(.10, .0, abs(crack - .5)) * .5;
                float3 c = base * (.10 + .75 * in_ * in_) + base * crack * .35 + lerp(base, 1, .5) * pow(rim, 1.8) * .75 + float3(.9, .97, 1) * smoothstep(.55, 1.15, sky) * .75;
                // Melting ice is smooth and wet: pale all through, bluer in its hollows.
                if (IN.mat.w < .5) c = lerp(float3(.10, .34, .62), float3(.74, .93, 1), saturate(.22 + .62 * lamp + .35 * rim * rim)) * .74 + float3(1, 1, 1) * smoothstep(.55, 1.0, sky) * .55;
                if (kind == 12) c = lerp(c, base * (.35 + .75 * lamp), .5);
                emit = c * amb * lerp(.6, 1, ao) * 1.45 + (IN.mat.w > .5 ? base * (.10 + .10 * nv) : 0); base *= .12;
            }
            else if (kind == 9)
            {
                // Its own light, still round: brighter where it faces one.
                float3 hot = lerp(base, 1, .55); emit = lerp(base * float3(.95, .72, .55), hot, pow(nv, 1.3)) * (1.10 + .12 * sin(_Clock * 1.7 + IN.spot.x * 40 + IN.spot.y * 27)) * lerp(.55, 1, _Live); base *= .2; fill = 0;
            }
            else if (kind == 10)
            {
                // The night: dark blue cloth, a breath of the lights low on it, small stars in it.
                float shade = lerp(.26, 1.10, smoothstep(.04, .85, saturate(.5 + .5 * IN.at.w))), bloom = pow(rim, 2);
                float nap = .88 + .24 * noise(uv * float2(26, 9));
                float3 c = float3(.0120, .0290, .165) * (.42 + 1.35 * lamp) + float3(.085, .150, .56) * bloom * (.32 + .75 * lamp);
                float low = smoothstep(1.0, .42, uv.y) * step(uv.y, 1.5), drift = noise(float2(uv.x * 5 + _Clock * .05, uv.y * 3.2)) ;
                c += Aurora(saturate(drift * 1.25 - .1)) * low * (.050 + .20 * drift * drift) * (.5 + .5 * lamp);
                float2 cell = floor(uv / .052), f = frac(uv / .052) - .5; float h = hash(cell); f -= (float2(h, hash(cell + 4.7)) - .5) * .6;
                c += step(.66, hash(cell + 2.2)) * saturate((.085 - length(f)) / max(px / .052, .05) + .4) * saturate(.030 / px * .2) * float3(.75, .85, 1.1) * (.30 + .30 * sin(_Clock * (.6 + h) + h * 30));
                float3 beast; float cover = Deer(uv, px, beast); c = lerp(c, beast, cover);
                emit = c * nap * shade * lerp(.55, 1, ao) * amb * 2.6; base = float3(.014, .030, .13) * shade;
            }
            else if (kind == 11)
            {
                emit = base * (.50 + 1.3 * lamp) * (.72 + .5 * noise(IN.spot.xy * 120)) * lerp(.55, 1, ao) * amb * 1.8; base *= .4;
            }
            else
            {
                // Leather, plain cloth, bark.
                float sheen = pow(rim, 2.2);
                emit = 1.5 * (base * (.50 + 1.05 * lamp) + lerp(base, float3(.45, .52, .75), .45) * sheen * .38) * ao * amb;
                emit += (IN.mat.w > .5 ? .03 : .15) * smoothstep(.55, 1.2, sky) * amb;
            }
            // (Apart from the rest: one more link and the compiler gives the chain up.)
            [branch] if (kind == 13)
            {
                // Four strips of film: holes down both edges, a dark bar between two pictures, and the pictures run.
                float s = (uv.x * .5 + .5) * 4, strip = floor(min(s, 3.999)), x = s - strip, v = uv.y * 2.35 + strip * .37 + _Clock * .16;
                float edge = min(x, 1 - x), row = floor(v), y = frac(v), w = fwidth(s) + 1e-4, wv = fwidth(v) + 1e-4;
                float2 hole = abs(float2(edge - .070, frac(v * 9) - .5)) - float2(.026, .26); float gone = saturate(.5 - max(hole.x / w, hole.y / (wv * 9)));
                float frame_ = saturate((edge - .135) / w + .5) * saturate((min(y, 1 - y) - .035) / wv + .5);
                float which = fmod(strip * 3 + row + 400, 4), beat = fmod(floor(_Clock * 4), 4);
                float2 q = float2((x - .135) / .73, 1 - (y - .035) / .93); q = (saturate(q) * .96 + .02 + float2(beat, which)) * .25;
                float g = tex2Dgrad(_Frames, q, float2(ddx(s), 0) * .25, float2(ddy(s), ddy(v)) * .25).r;
                float shade = lerp(.55, 1.06, smoothstep(.02, .8, saturate(.5 + .5 * IN.at.w)));
                float3 c = lerp(.016, g * g * float3(1, .985, .94), frame_); c = lerp(c, .42, gone * .8);
                emit = (c * (.42 + .72 * lamp) + frame_ * c * .28 + pow(rim, 2.6) * .22) * shade * lerp(.6, 1, ao) * amb * 1.55; base = c * .35;
            }
            [branch] if (kind == 14)
            {
                // Black, and still seen: folds in charcoal, a silver light where it turns away.
                float shade = IN.at.z >= .999 ? 1 : lerp(.45, 1.1, smoothstep(.04, .85, saturate(.5 + .5 * IN.at.w)));
                float shine = smoothstep(.55, 1.2, sky) * (IN.mat.y > .5 ? .30 : .10);
                emit = (base * (.7 + 1.9 * lamp) * shade + float3(.78, .80, .86) * (pow(rim, 3.2) * .62 + pow(rim, 1.5) * .06) + shine * float3(.8, .82, .9)) * lerp(.55, 1, ao) * amb * 1.5; base *= .5;
            }
            emit *= kind == 9 ? 1 : lerp(.62, 1, _Live);
            emit += fill * base * _Fill * (1 - .4 * metal) * (.35 + .65 * saturate(N.y * .45 + dot(N, we) * .75)) * ao * float3(1, .90, .78) * .5;
            o.Normal = float3(0, 0, side);
            o.Albedo = base * lerp(.55, 1, ao); o.Metallic = metal * .65; o.Smoothness = saturate(smooth); o.Occlusion = ao; o.Emission = emit;
        }
        ENDCG
    }
    Fallback Off
}
