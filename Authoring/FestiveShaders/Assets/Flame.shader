Shader "StarlightCabaret/Flame"
{
    // Fire of the estate (2.25). One mesh per fire carries all its cards; each card is a quad whose four corners share
    // one centre (POSITION, object space) and say in TEXCOORD0.xy which corner they are and in TEXCOORD1 its seed,
    // width, height and phase. The vertex shader turns every card to the camera about the vertical (a flame stands up,
    // it does not lie down when looked at from above) and bends its top with _Lean (wind, a carried candle's motion).
    // _Mode 0: a flame tongue (additive: a white-yellow core in an orange body, deep red ragged edges, torn by
    //          scrolling noise that rises faster than the body so tongues lick and detach).
    // _Mode 1: a candle's teardrop (additive, a steadier body with a blue foot and a dark wick gap).
    // _Mode 2: the ember bed (additive, a mesh laid on the coals: cells of glowing coal that pulse and crawl).
    // _Mode 3: smoke (alpha-blended particles: soft billows; vertex red = lit warm from below by _Glow, green = white
    //          steam rather than wood smoke, blue = a seed, alpha = how thick).
    // _Mode 4: a melt ring on the snow (alpha-blended, flat: wet dark snow, then bare earth near the fire).
    // _Mode 5: soot on the stone over a fire (alpha-blended quad on the wall behind/above it).
    Properties
    {
        _Mode ("Mode", Float) = 0
        _Level ("Strength (0 out, 1 as laid, 1.6 fed)", Float) = 1
        _Lean ("Top bend, world metres (xyz)", Vector) = (0,0,0,0)
        _Glow ("Light colour of the fire (smoke and ring)", Color) = (1,0.5,0.2,1)
        _Fade ("Overall alpha", Float) = 1
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            half _Mode, _Level, _Fade;
            float4 _Lean;
            half4 _Glow;
            struct Vertex { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 card:TEXCOORD1; fixed4 color:COLOR; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 card:TEXCOORD1; half4 color:COLOR0; float3 world:TEXCOORD2; UNITY_FOG_COORDS(3) };

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float s = 0, a = .5;
                for (int k = 0; k < 4; k++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= .5; }
                return s;
            }
            // Worley-like cells for coals: distance to the nearest jittered point.
            float cells(float2 p, out float id)
            {
                float2 i = floor(p), f = frac(p); float best = 8; id = 0;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y), o = float2(hash(i + g), hash(i + g + 7.7));
                    float d = length(g + o - f);
                    if (d < best) { best = d; id = hash(i + g + 3.1); }
                }
                return best;
            }

            Pixel vert(Vertex v)
            {
                Pixel o;
                float3 centre = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float width = v.card.y, height = v.card.z;
                float2 corner = v.uv * 2 - 1; // x -1..1 across, y -1..1 up
                float3 pos;
                if (_Mode > 1.5)
                {
                    // Smoke (a particle system's billboards, already in the world and turned to the camera), the ember
                    // bed and the melt ring (meshes laid on the coals and the ground): drawn where their vertices are.
                    pos = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                }
                else
                {
                    float3 toCam = _WorldSpaceCameraPos - centre; toCam.y = 0;
                    float3 right = normalize(cross(float3(0, 1, 0), toCam + float3(1e-4, 0, 0)));
                    float up01 = corner.y * .5 + .5;
                    float level = max(_Level, .05);
                    float h = height * (_Mode > 0.5 && _Mode < 1.5 ? 1 : lerp(.35, 1, saturate(level)) * (1 + .45 * saturate(level - 1)));
                    float3 lean = _Lean.xyz;
                    if (_Mode > 0.5)
                    {
                        // A candle sways in the room's air and now and then gutters (dips and shrinks, then rights itself).
                        float t = _Time.y + v.card.x * 7.1;
                        lean += float3(noise(float2(t * .7, v.card.x)) - .5, 0, noise(float2(t * .6, v.card.x + 5.)) - .5) * height * .5;
                        h *= 1 - .35 * smoothstep(.78, .95, noise(float2(t * 1.3, v.card.x + 9.)));
                    }
                    pos = centre + right * corner.x * width + float3(0, 1, 0) * up01 * h;
                    // The top follows the wind more than the foot.
                    pos += lean * up01 * up01 * (h / max(height, 1e-3));
                }
                o.world = pos;
                o.pos = mul(UNITY_MATRIX_VP, float4(pos, 1));
                o.uv = v.uv;
                o.card = v.card;
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half3 ramp(float t)
            {
                // Black body, roughly: deep red, orange, yellow, white-yellow.
                half3 c = lerp(half3(.45, .03, .0), half3(1., .32, .04), saturate(t * 2.2));
                c = lerp(c, half3(1., .72, .25), saturate(t * 2.5 - 1.));
                c = lerp(c, half3(1., .95, .78), saturate(t * 3. - 2.1));
                return c;
            }

            half4 frag(Pixel i) : SV_Target
            {
                float seed = i.card.x, phase = i.card.w;
                float t = _Time.y + phase;
                float2 uv = i.uv;
                half4 result = 0;
                if (_Mode < 0.5)
                {
                    // A tongue of a wood fire.
                    float u = uv.x * 2 - 1, v = uv.y;
                    float rise = t * (1.6 + .3 * frac(seed * 7.3));
                    float n = fbm(float2(u * 1.7 + seed * 13.1, v * 2.3 - rise));
                    float tear = fbm(float2(u * 3.3 + seed * 5.7, v * 4.2 - rise * 1.6));
                    // Licks to the side grow up the tongue.
                    u += (n - .5) * .9 * v + sin(t * 3.1 + seed * 9.) * .08 * v;
                    float profile = pow(saturate(v * 4.), .45) * pow(saturate(1. - v), .75);
                    float body = saturate(1. - abs(u) / max(profile * .95, 1e-3));
                    float level = saturate(_Level);
                    // Hot all the way up the body, torn by the noise: the tips break off orange-red, not fade to nothing early.
                    float heat = body * (1.0 - v * .62) - tear * .62 * (.2 + v) + .1 - smoothstep(.05, .0, v) * .3;
                    heat *= .6 + .4 * level;
                    float a = smoothstep(.04, .4, heat);
                    // Only inside the tongue's body, and never up to the card's own border (else each card shows as a hazy pane).
                    a *= smoothstep(0., .18, body) * smoothstep(1., .8, abs(uv.x * 2 - 1)) * smoothstep(1., .88, v);
                    // Several cards overlap additively: keep each one's light low, the white only in the narrow core.
                    half3 c = ramp(saturate(heat * .8));
                    result = half4(c * a * .55 * (1 + .45 * saturate(_Level - 1)) * i.color.a, 0);
                }
                else if (_Mode < 1.5)
                {
                    // A candle's flame: a teardrop with a blue foot, flickering a little, in a soft halo of its light (2.25
                    // pass 2: the card is HALO times wider and taller than the flame; the flame lies in its middle bottom),
                    // a glowing wick tip in the dark gap at the foot.
                    float2 hp = float2(uv.x * 2 - 1, uv.y * 2 - .62);
                    float haloR = length(hp * float2(1, .82));
                    float halo2 = exp2(-4.5 * haloR * haloR) * smoothstep(1., .55, haloR);
                    float u = (uv.x * 2 - 1) * 3.4, v = uv.y * 1.55 - .08;
                    float ember = exp2(-(u * u * 90. + (v - .035) * (v - .035) * 2400.));
                    float breath = .85 + .15 * noise(float2(t * 2.1, seed * 5.));
                    if (v < 0 || v > 1) { result = half4((half3(1., .52, .16) * halo2 * .7 * breath + half3(1., .35, .08) * ember * 1.6) * saturate(_Level) * i.color.a, 0); }
                    else {
                    float flick = noise(float2(t * 6.3, seed * 11.)) - .5;
                    u += flick * .12 * v * v;
                    float w = pow(saturate(v * 2.4), .6) * pow(saturate(1. - v), .9) * 1.25;
                    float d = abs(u) / max(w, 1e-3);
                    float core = saturate(1. - d) * smoothstep(1., .55, v);
                    float halo = exp2(-3.5 * (u * u * 2.2 + (v - .38) * (v - .38) * 3.5));
                    half3 c = lerp(half3(1., .55, .12), half3(1., .93, .74), smoothstep(.2, .85, core));
                    half3 blue = half3(.18, .26, .9) * smoothstep(.22, .0, v) * saturate(1. - d * .8);
                    float wick = smoothstep(.06, .0, abs(u)) * smoothstep(.16, .05, v);
                    result = half4((c * smoothstep(0., .25, core) * (1 - wick * .9) + blue * .9 + half3(1., .5, .15) * halo * .22
                        + half3(1., .52, .16) * halo2 * .7 * breath + half3(1., .35, .08) * ember * 1.6) * saturate(_Level) * i.color.a, 0);
                    }
                }
                else if (_Mode < 2.5)
                {
                    // The ember bed: coals that glow in their cracks and breathe.
                    float2 p = (uv * 2 - 1);
                    float r = length(p);
                    float id;
                    float2 q = p * 6.5 + seed * 3. + (fbm(p * 2.3 + seed) - .5) * 1.6;
                    float c = cells(q, id);
                    float crack = smoothstep(.12, .0, abs(c - .5 - (id - .5) * .2)) ;
                    float pulse = .55 + .45 * sin(t * (1.3 + id * 2.1) + id * 40.);
                    float crawl = fbm(p * 3. + float2(0, t * .25));
                    float hot = (saturate(.9 - c * 1.6) * id * .7 + crack * .55) * pulse * smoothstep(.25, .95, crawl + .2);
                    hot *= smoothstep(1., .35, r) * (.35 + .65 * saturate(_Level + .2));
                    result = half4(ramp(hot * .7) * hot * 1.1 * i.color.a, 0);
                }
                else if (_Mode < 3.5)
                {
                    // Smoke: a soft billow, darker as it rises and thins; its foot catches the fire's light.
                    float2 p = uv * 2 - 1;
                    float n = fbm(p * 1.6 + float2(i.color.b * 91., -t * .4));
                    float a = saturate(1 - length(p) * (1.05 - .35 * n)) ;
                    a = smoothstep(0, .6, a) * i.color.a * _Fade;
                    half3 grey = lerp(half3(.16, .155, .15), half3(.34, .33, .32), n);
                    half3 c = lerp(grey, half3(.86, .88, .9), i.color.g) + _Glow.rgb * i.color.r * .55;
                    result = half4(c, a * .75);
                }
                else if (_Mode > 5.5)
                {
                    // A closed fire's glow (additive, a quad laid where it shows): vertex green picks the shape —
                    // 0 a pool of firelight on the floor before a stove, .5 a glowing slit (an ash grate, a door's seam),
                    // 1 a glowing ring (a round door's edge); red = strength, blue = seed. It breathes with the fire.
                    float2 p = uv * 2 - 1; float s = i.color.b * 37.;
                    float breath = .72 + .2 * noise(float2(t * .55, s)) + .08 * noise(float2(t * 3.1, s + 3.));
                    float a; half3 c;
                    if (i.color.g < .25)
                    {
                        float r = length(p);
                        a = exp2(-3.2 * r * r) * smoothstep(1., .6, r) * (.85 + .15 * fbm(p * 3. + s));
                        c = half3(1., .42, .12) * .55;
                    }
                    else if (i.color.g < .75)
                    {
                        float crawl = .55 + .45 * fbm(float2(p.x * 4. - t * .35, s));
                        float slit = exp2(-p.y * p.y * 26.) * smoothstep(1., .82, abs(p.x));
                        float core = exp2(-p.y * p.y * 220.) * smoothstep(1., .7, abs(p.x));
                        a = (slit * .55 + core) * crawl;
                        c = ramp(saturate(.35 + .5 * core * crawl));
                    }
                    else
                    {
                        // A square door's seam: a thin hot line round its edge, brighter along the bottom and where the
                        // door sits loosest (noise along the edge), dark in stretches.
                        float r = max(abs(p.x), abs(p.y));
                        float along = p.x * 3.1 + p.y * 1.7 + (p.y < -abs(p.x) ? 0 : 5.);
                        float gap = smoothstep(.3, .75, fbm(float2(along + s, t * .2)));
                        float edge = exp2(-(r - .9) * (r - .9) * 900.) * gap * (1 + smoothstep(-.6, -.95, p.y));
                        a = edge * .8 + exp2(-(r - .9) * (r - .9) * 60.) * .08 * gap;
                        c = ramp(saturate(.25 + .5 * edge));
                    }
                    result = half4(c * a * breath * i.color.r * saturate(_Level), 0);
                }
                else if (_Mode > 4.5)
                {
                    // Soot on the stone over a fire: darkest just above the flames, a plume thinning upwards and sideways.
                    float2 p = uv * 2 - 1;
                    float n = fbm(p * float2(3., 2.) + seed * 3.);
                    float plume = saturate(1 - abs(p.x) / (.35 + .55 * (p.y * .5 + .5))) * smoothstep(-1., -.55, p.y) * smoothstep(1., .2, p.y);
                    float a = saturate(plume * (.55 + .6 * n) - .1) * _Fade * i.color.a;
                    result = half4(half3(.035, .03, .028), a * .85);
                }
                else
                {
                    // The melt ring: bare wet earth near the fire, wet grey snow beyond, clean snow at the edge.
                    float2 p = uv * 2 - 1;
                    float r = length(p);
                    float n = fbm(p * 5. + seed * 3.);
                    float edge = r + (n - .5) * .32 + (fbm(p * 13. + seed) - .5) * .08;
                    float earth = smoothstep(.5, .36, edge);
                    float wet = smoothstep(.95, .55, edge);
                    half3 mud = lerp(half3(.09, .075, .06), half3(.2, .16, .12), n);
                    half3 slush = lerp(half3(.5, .53, .58), half3(.68, .7, .75), n);
                    half3 c = lerp(slush, mud, earth) + _Glow.rgb * .1 * (1 - r);
                    result = half4(c, wet * (.35 + .5 * earth) * _Fade);
                }
                UNITY_APPLY_FOG_COLOR(i.fogCoord, result, _Mode > 2.5 && _Mode < 5.5 ? unity_FogColor : half4(0, 0, 0, 0));
                return result;
            }
            ENDCG
        }
    }
}
