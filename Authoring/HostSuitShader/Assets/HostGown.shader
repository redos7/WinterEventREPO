// Everything solid of the king's and the lady's costume (ChristmasWardrobe/host_gowns.py): velvet with raised gold, ermine, stones,
// satin, lace, the neon word, hair, feathers.
Shader "StarlightCabaret/HostGown"
{
    Properties { _Art ("Embroidery or lace and neon", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "Gown.cginc"
        sampler2D _Art; float4 _Art_TexelSize;
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input { fixed4 color : COLOR; nointerpolation float4 mat; float4 at; float4 rim; float3 eye; float3 worldNormal; float facing : VFACE; INTERNAL_DATA };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.rim = float4(v.texcoord2.xyz, v.vertex.y);
            Move(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            float3 t = normalize(cross(v.normal, abs(v.normal.y) < .85 ? float3(0, 1, 0) : float3(0, 0, 1)));
            v.tangent = float4(t, 1);
            o.mat = v.texcoord; o.at = v.texcoord3;
            float3 e = ObjSpaceViewDir(v.vertex), b = cross(v.normal, t);
            o.eye = float3(dot(e, t), dot(e, b), dot(e, v.normal));
        }

        // The embroidery at a place of the sheet (0..1): x its height, 0 on the cloth, y the grooves, and how much is covered.
        float3 Thread(float2 uv, float2 dx, float2 dy, float px)
        {
            float4 a = tex2Dgrad(_Art, uv, dx, dy); float d = a.r - .5;                   // .5 is 12 mm of a millimetre sheet
            return float3(a.a, a.g, saturate(d / max(px, .03) + .5));
        }
        float3 Gold(float3 N, float3 T, float3 B, float3 we, float2 slope, float groove, float ao, float3 amb, float2 uv)
        {
            float3 n = normalize(N + (T * slope.x + B * slope.y));
            float3 base = GammaToLinearSpace(float3(.97, .70, .24)); float e = Room(reflect(-we, n));
            // Laid thread: a fine ribbing that is gone before it could shimmer.
            float f = fwidth(uv.x + uv.y) * 420; float rib = 1 + .22 * sin((uv.x + uv.y) * 1319) * saturate(1.3 - f);
            float lamp = .30 + .70 * saturate(dot(n, normalize(we + float3(.35, .75, 0))));
            return (Metal(base, e * rib) * .85 + base * lamp * .55) * lerp(.30, 1, groove) * lerp(.6, 1, ao) * amb * 1.25;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.mat.z + .5);
            float ao = IN.color.a, metal = IN.mat.x, smooth = IN.mat.y;
            float3 base = GammaToLinearSpace(IN.color.rgb), emit = 0;
            float side = IN.facing >= 0 ? 1 : -1, fill = 1; float2 uv = IN.at.xy;
            float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), N = WorldNormalVector(IN, float3(0, 0, 1));
            float3 eye = normalize(IN.eye), we = normalize(T * eye.x + B * eye.y + N * eye.z); N *= side;
            float3 amb = Ambient(); float2 ux = ddx(uv), uy = ddy(uv);
            float nv = saturate(dot(N, we)), px = max(max(length(ux), length(uy)), 1e-5);
            float3 key = normalize(we + float3(.35, .75, 0)); float lamp = .30 + .70 * saturate(dot(N, key)), rim = 1 - nv;
            float sky = Room(reflect(-we, N));

            if (kind == 1)
            {
                float cut = 0;
                if (IN.at.z > .5)
                {
                    // A band of lozenges cut into the metal.
                    float x = uv.x * (28 / 6.2831853), w = fwidth(x) + 1e-4; float f = abs(frac(x) - .5) * 2, y = frac(uv.y * 40);
                    cut = saturate((.16 - abs(f - .5 - .0)) / max(w * 2, .10) + .5) * .55 * saturate(1.4 - w * 2);
                }
                emit = Metal(base, sky * lerp(.35, 1, ao)) * amb * 1.32 * (1 - .75 * cut); base *= 1 - .6 * cut;
            }
            else if (kind == 2 || kind == 4 || kind == 5)
            {
                // Velvet: deep looked at squarely, a bloom where it turns away.
                float shade = lerp(.26, 1.08, smoothstep(.04, .85, saturate(.5 + .5 * IN.at.w)));
                if (kind == 5) shade = 1;
                float nap = .88 + .24 * noise(uv * float2(30, 11)), bloom = pow(rim, 2.0); float3 tint = lerp(base, float3(1, .55, .55), .16);
                emit = (base * (.20 + .95 * lamp) + tint * bloom * (.20 + .50 * lamp)) * nap * shade * lerp(.55, 1, ao) * amb * 1.75;
                float3 h = 0; float2 slope = 0;
                if (kind == 4)
                {
                    float low = IN.rim.y, edge = IN.rim.x; float2 q, qx, qy; bool on = true;
                    if (low < .225) { q = float2(uv.x / 1.28, (low - .055) * 1.5625); q.x = .5 + frac(uv.x / .64) * .5; q.y = 1 - .25 + (low - .055) / .17 * .25; qx = float2(ux.x / 1.28, ddx(low) * 1.47); qy = float2(uy.x / 1.28, ddy(low) * 1.47); on = low > .0555; }
                    else if (edge < .172) { q.x = .5 + frac(low / .66 + .1) * .5; q.y = 1 - .4375 + (1 - (edge - .044) / .128) * .1875; qx = float2(ddx(low) / 1.32, ddx(edge) * -1.465); qy = float2(ddy(low) / 1.32, ddy(edge) * -1.465); on = edge > .0445 && low < .98; }
                    else { q = float2(uv.x / 1.82 + .25, (uv.y - .1665) / .91); qx = ux * float2(.549, 1.099); qy = uy * float2(.549, 1.099); on = q.x > .002 && q.x < .498 && q.y > .02 && q.y < .995; }
                    if (on)
                    {
                        float p = max(length(qx) * 85, length(qy) * 85);
                        h = Thread(q, qx, qy, p); const float2 e = float2(1.2 / 2048, 1.2 / 1024);
                        const float2 e2 = float2(2.5 / 2048, 2.5 / 1024); float4 hx = tex2Dgrad(_Art, q + float2(e.x, 0), qx, qy), hy = tex2Dgrad(_Art, q + float2(0, e.y), qx, qy), c = tex2Dgrad(_Art, q, qx, qy);
                        slope = float2(hx.r - c.r, hy.r - c.r) * -6 * (1 - smoothstep(.62, .95, c.r)) + float2(tex2Dgrad(_Art, q + float2(e2.x, 0), qx, qy).a - tex2Dgrad(_Art, q - float2(e2.x, 0), qx, qy).a, tex2Dgrad(_Art, q + float2(0, e2.y), qx, qy).a - tex2Dgrad(_Art, q - float2(0, e2.y), qx, qy).a) * -3.2; slope = low >= .225 && edge < .172 ? float2(uv.x > 0 ? -slope.y : slope.y, slope.x) : float2(-slope.x, slope.y);
                    }
                }
                else if (kind == 5 && IN.at.z < 1.5)
                {
                    // The doublet: a scroll on either side of the middle, in front and behind.
                    float x = uv.x; float s = x < 0 ? -1 : 1; x = abs(x); if (x > .47) { x = .942 - x; s = -s; }
                    float wide = .150, y0 = IN.at.z > .5 ? .855 : .515, high = IN.at.z > .5 ? .30 : .215; float2 q = float2((x - .030) / wide, (uv.y - y0) / high);
                    if (q.x > .01 && q.x < .99 && q.y > .01 && q.y < .99)
                    {
                        float2 k = float2(.25 / wide * .80, .5625 / high); float2 qx = ux * k, qy = uy * k; q = float2(.5 + (.10 + q.x * .80) * .25, .5625 - .5625 + q.y * .5625);
                        float p = max(length(qx) * 85, length(qy) * 85); h = Thread(q, qx, qy, p); const float2 e = float2(1.2 / 2048, 1.2 / 1024);
                        float c = tex2Dgrad(_Art, q, qx, qy).r; slope = float2((tex2Dgrad(_Art, q + float2(e.x, 0), qx, qy).r - c) * s, tex2Dgrad(_Art, q + float2(0, e.y), qx, qy).r - c) * -7.5 * (1 - smoothstep(.62, .95, c));
                    }
                }
                if (h.z > 0)
                {
                    // The tangent goes across the figure, the other axis down; the folds darken the gold less than the cloth.
                    float3 across = normalize(cross(float3(0, 1, 0), N) + 1e-4), upward = cross(N, across);
                    float3 g = Gold(N, across, upward, we, float2(slope.x, slope.y), h.y, ao, amb, uv) * lerp(.62, 1, shade);
                    emit = lerp(emit * (1 - .45 * h.z), g, h.z); base = lerp(base, float3(.60, .36, .08), h.z); metal = .5 * h.z; smooth = lerp(smooth, .62, h.z);
                }
                base *= shade * .6;
            }
            else if (kind == 3 || kind == 14)
            {
                // Fur: handfuls of it, lit softly from above. Ermine has its black tails, set in quincunx, each a little out of place.
                float2 q = uv * float2(62, 44); float tuft = noise(q) * .6 + noise(q * 2.3 + 4) * .4;
                float up = saturate(.5 + .5 * N.y), soft = saturate(.35 + .65 * lamp);
                float3 deep = kind == 3 ? float3(.34, .30, .34) : float3(.42, .34, .40), pale = kind == 3 ? float3(1.0, .93, .82) : float3(1.0, .93, .88);
                float3 c = lerp(deep, pale, saturate(soft * (.55 + .45 * up) + (tuft - .5) * .72 + .22 * (IN.at.z - .3) * step(.2, IN.at.z)));
                if (kind == 3)
                {
                    float2 g = float2(uv.x / .098, uv.y / .066); float row = floor(g.y); g.x += .5 * fmod(row + 64, 2); float2 cell = float2(floor(g.x), row), f = frac(g) - .5; float r = hash(cell + 3.1);
                    f -= (float2(r, hash(cell + 7.7)) - .5) * float2(.34, .26); f *= float2(.098, .066);
                    float a = (hash(cell + 1.3) - .5) * .9; f = float2(f.x * cos(a) - f.y * sin(a), f.x * sin(a) + f.y * cos(a));
                    // A tail: a drop, thin above.
                    float len = .020, wide = lerp(.0040, .0092, saturate(f.y / len * .5 + .5)); float d = length(float2(f.x / wide, f.y / len)) + (tuft - .5) * .5;
                    float dark = saturate((1 - d) / max(px / wide, .25) + .3) * saturate(.020 / px * .30) * step(.10, r); c = lerp(c, float3(.020, .016, .020) + .05 * pow(rim, 2), dark * .97);
                }
                emit = c * (.72 + .42 * soft + .40 * pow(rim, 2.5)) * lerp(.60, 1, ao) * amb; base = c * .30;
            }
            else if (kind == 6)
            {
                // A cut stone: every facet mirrors its own piece of the room, and one after another flashes with the lamps over the stage.
                float3 r = reflect(-we, N), in_ = refract(-we, N, .62); bool clear_ = IN.color.g > IN.color.r * .8 && IN.color.r > .5;
                float a = Room(r), c = Room(in_ * float3(-1, 1.3, -1)); float d = Room(refract(-we, normalize(N + .35 * float3(sin(uv.x * 6), cos(uv.y * 5), 0)), .55) * float3(1, -1.2, -1));
                float flash = 0; const float3 lamps[5] = { float3(.30, .93, .20), float3(-.45, .80, .40), float3(.62, .72, -.30), float3(-.20, .88, -.43), float3(.05, .55, .83) };
                for (int i = 0; i < 5; i++) flash += pow(saturate(dot(r, lamps[i])), 90) + .7 * pow(saturate(dot(reflect(in_, float3(0, 1, 0)), lamps[i])), 60);
                float3 body = clear_ ? base * (.10 + .55 * c + .45 * d) + (.5 + .5 * cos(6.28 * (a + d + float3(0, .33, .67)))) * .16 : base * (.16 + 1.0 * c * c + .55 * d) + lerp(base, 1, .30) * d * d * .30;
                emit = (body + float3(1, .97, .92) * smoothstep(.45, 1.1, a) * (clear_ ? .55 : .26) + rim * rim * lerp(base, 1, .5) * .30) * amb * 1.25 + min(flash, 1.6) * lerp(base, 1, .62) * 1.35;
                base *= .25; smooth = .97; fill = .4;
            }
            else if (kind == 7 || kind == 8 || kind == 9 || kind == 10)
            {
                // Satin: broad soft lights along the folds, deep between them.
                float shade = lerp(.20, 1.06, smoothstep(.02, .88, saturate(.5 + .5 * IN.at.w))); float black = kind == 10 ? 1 : 0;
                if (kind == 10) shade = 1;
                float3 h2 = normalize(we + float3(-.45, .60, .2)); float gleam = pow(saturate(dot(N, key)), 18) * .55 + pow(saturate(dot(N, h2)), 9) * .28;
                float weave = 1 + .05 * sin(uv.x * 900) * saturate(1.2 - px * 900);
                float3 pale = lerp(base, float3(1, .62, .62), .40); if (IN.color.r < .12) pale = float3(.32, .30, .40);
                emit = (base * (.24 + .92 * lamp) + pale * gleam * (.6 + .5 * sky) + lerp(base, pale, .4) * pow(rim, 2.4) * .40) * shade * weave * lerp(.50, 1, ao) * amb * 1.70;
                if (IN.color.r < .12) emit += float3(.10, .10, .14) * smoothstep(.45, 1.1, sky) * amb * .55 * shade;
                base *= shade * .7;
                if (kind == 8)
                {
                    // Black lace along the slit and the hem.
                    float low = IN.rim.y, edge = IN.rim.x; float2 q; float d; bool slit = edge * .92 < low;
                    float reach = slit ? edge : low, along = slit ? low : uv.x; float2 qx = float2(ddx(along) * 2.5, ddx(reach) * -4.2), qy = float2(ddy(along) * 2.5, ddy(reach) * -4.2);
                    // The slit is closed high up, and there the lace ends.
                    float open = slit ? smoothstep(.62, .50, low) : 1;
                    if (reach < .118 * open + 1e-4) { q = float2(along * 2.5, reach / .118); float r = tex2Dgrad(_Art, float2(q.x, .498 - q.y * .496), qx, qy).r;
                        d = saturate((r - .5) / max(px * 9, .06) + .5); float solid = saturate(1.1 - px * 60); d = lerp(.62, d, solid);
                        float net = .30 * smoothstep(.118, .10, reach); d = max(d, net);
                        emit = lerp(emit, (float3(.010, .008, .013) + float3(.09, .075, .10) * (lamp * .5 + pow(rim, 2))) * amb * 1.5 * lerp(.6, 1, ao), d); base *= 1 - d; }
                }
                else if (kind == 10)
                {
                    // The word: a tube of light, white hot in its middle, its glow on the black. Far off it is drawn bolder.
                    bool behind = IN.at.z > .5; float w = behind ? .44 : .655, high = behind ? .122 : .206; float2 q = float2(uv.x / w + .5, uv.y / high + .5);
                    float2 qx = ux * float2(1 / w, .5 / high), qy = uy * float2(1 / w, .5 / high);
                    float3 pink = float3(1, .045, .36);
                    if (q.x > .003 && q.x < .997 && q.y > .003 && q.y < .997)
                    {
                        float r = tex2Dgrad(_Art, float2(q.x, .5 + q.y * .5), qx, qy).r; float d = (r - .5) * 80;         // in pixels of the drawing: 1024 across
                        float p = max(length(float2(ux.x, uy.x)), length(float2(ux.y, uy.y))) / w * 1024, bold = clamp(p * .22, 0, 3.0);
                        float tube = saturate((d + bold) / max(p, 1.2) + .5), core = smoothstep(2.0, 9.5, d + bold * .6); float glow = exp(min(d, 0) * .085) * .60 + exp(min(d, 0) * .03) * .16;
                        float hum = 1 + .035 * sin(_Clock * 47) * sin(_Clock * 3.1); float edge = smoothstep(0, .05, q.x) * smoothstep(1, .95, q.x) * smoothstep(0, .10, q.y) * smoothstep(1, .90, q.y);
                        emit = emit + pink * glow * edge * .85 * hum; emit = lerp(emit, lerp(pink * 1.75, float3(1.35, .92, 1.12) * 1.15, core * .92) * hum, tube); base *= 1 - tube; fill *= 1 - tube;
                    }
                }
                else if (kind == 9)
                {
                    float pm = max(abs(ux.x), abs(uy.x)); float r = tex2Dgrad(_Art, float2(uv.x * 2.5, .5 - uv.y * .496 - .002), float2(ux.x * 2.5, ux.y * -.5), float2(uy.x * 2.5, uy.y * -.5)).r; float solid = saturate(1.3 - pm * 90);
                    clip(lerp(uv.y < .80 ? 1 : -1, r - .40, solid)); emit = (float3(.012, .010, .015) + float3(.10, .085, .115) * (lamp * .5 + pow(rim, 2))) * amb * 1.5 * lerp(.6, 1, ao); base = .02;
                }
            }
            else if (kind == 11)
            {
                // Hair: strands along the lock, two bands of light that follow its waves, one of them in the hair's own colour.
                float id = IN.at.z; float2 q = float2(uv.x * 260, uv.y * 7 + id * 9); float far = saturate(1.25 - px * 190); float strand = lerp(.5, noise(q) * .6 + noise(q * float2(2.7, 1.3) + 5) * .4, far);
                float shade = lerp(.20, 1.12, smoothstep(-.1, 1.25, IN.at.w)) * lerp(.40, 1, ao * ao);
                float3 along = normalize(cross(N, float3(0, 1, 0)) + 1e-4); along = normalize(cross(along, N) + along * (.18 * (strand - .5)));      // the way it falls
                float th = dot(along, key), th2 = dot(along, normalize(we + float3(-.5, .45, .1))); float s1 = pow(saturate(sqrt(1 - th * th)), 46), s2 = pow(saturate(sqrt(1 - th2 * th2)), 14);
                float3 c = base * (.62 + .76 * strand) * (.90 + .22 * id); float3 light_ = lerp(base, float3(1, .72, .42), .55);
                emit = (c * (.20 + .86 * lamp) + light_ * s2 * (.10 + .34 * strand) + float3(1, .84, .66) * s1 * (.10 + .55 * strand) + light_ * pow(rim, 2.6) * .30) * shade * amb * 1.75; base = c * .4 * shade; smooth = .35;
            }
            else if (kind == 12)
            {
                // Black feathers with a wine and blue sheen on the barbs' ends.
                float t = IN.at.z; float3 c = lerp(float3(.010, .008, .014), float3(.036, .022, .040), t); float3 sheen = lerp(float3(.30, .06, .16), float3(.12, .16, .34), saturate(noise(uv * float2(3, 9) + IN.at.w)));
                emit = (c * (.6 + 1.5 * lamp) + sheen * (.10 * pow(saturate(dot(N, key)), 8) + .10 * rim * rim * t)) * lerp(.55, 1, ao) * amb * 1.3; base = c;
            }
            else if (kind == 13)
            {
                float v = uv.x, u = uv.y; float veins = .92 + .10 * sin(v * 15 + sin(u * 5) * .6); float3 c = lerp(base * base * .5 + base * .05, base, smoothstep(.10, .85, u) * lerp(1, .72, IN.at.z)) * veins;
                emit = (c * (.32 + .95 * lamp) + lerp(base, 1, .30) * (pow(rim, 1.8) * .34 + smoothstep(.86, 1, u) * .10)) * lerp(.38, 1, ao) * amb * 1.8; base = c * .4;
            }
            else if (kind == 15)
            {
                // A sheer stocking: thin seen squarely, dark where it turns away.
                float3 c = lerp(float3(.20, .175, .19), float3(.022, .017, .025), smoothstep(.0, .75, rim)); emit = (c * (.35 + .85 * lamp) + .10 * pow(saturate(dot(N, key)), 22)) * lerp(.5, 1, ao) * amb * 1.5; base = c * .4;
            }
            else
            {
                float sheen = pow(rim, 2.2); emit = 1.5 * (base * (.50 + 1.05 * lamp) + lerp(base, float3(.45, .48, .62), .4) * sheen * .34) * ao * amb + smooth * .26 * smoothstep(.55, 1.2, sky) * amb;
            }
            emit += fill * base * _Fill * (1 - .4 * metal) * (.35 + .65 * saturate(N.y * .45 + dot(N, we) * .75)) * ao * float3(1, .90, .78) * .5;
            o.Normal = float3(0, 0, side);
            o.Albedo = base * lerp(.55, 1, ao); o.Metallic = metal * .65; o.Smoothness = saturate(smooth); o.Occlusion = ao; o.Emission = emit;
        }
        ENDCG
    }
    Fallback Off
}
