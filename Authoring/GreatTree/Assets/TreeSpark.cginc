// Everything of the great tree that flies: comets and what they shed, four fountains, the wave's dust and sparks, snow of light over the yard, sparks that leap from bough to bough. One mesh of small squares; each works out from its number and the room's clock where it is.
// uv0.x what it is, uv0.y its chance, uv0.zw its corner.
#ifndef TREE_SPARK
#define TREE_SPARK
#include "GreatTree.cginc"
// _Fin: x seconds of the finale (less than nothing: none), y nothing, z how thick the snow of light, w sparks from bough to bough;
// _Foot: the tree's foot; _Fount: how high each of the four fountains stands now, 0 to 1; _Hue: the colour of what leaps.
// _Wave: age and strength of the wave that runs over the snow now, and of the one before it.
float4 _Fin, _Foot, _Fount, _Hue, _Wave; sampler2D _Glow;
struct A { float4 v : POSITION; float4 a : TEXCOORD0; };
struct V { float4 p : SV_POSITION; float3 q : TEXCOORD0; float3 c : TEXCOORD1; float4 s : TEXCOORD2; float3 ray : TEXCOORD3; };
float3 comet_(float t, float k) { float u = comet_u(t), y = comet_y(u), a = comet_turn(u, k) * TAU, r = radius_(saturate(y / TREE_TALL)) + .75; return float3(cos(a) * r, y, sin(a) * r); }
V spark_(A i)
{
    V o; UNITY_INITIALIZE_OUTPUT(V, o); int of = (int)(i.a.x + .5); float s = i.a.y, t = _Room, f = _Fin.x, pix = 2 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y); float3 p = 0, vel = 0, c = 0; float size = .02, least = .8, streak = 0, round_ = 1; const float3 hot = float3(1, .82, .52), gold = float3(1, .52, .14);
    float a0 = h1(s * 913.7), a1 = h1(s * 571.3 + 3), a2 = h1(s * 331.9 + 7), a3 = h1(s * 197.1 + 11);
    if (of == 0)                                                                              // the comets' heads: a hot heart in a wide glow
    {
        float k = floor(s * 3); if (f < F_RISE || f > F_STAR) { o.p = 0; return o; } float dies = 1 - smoothstep(F_TOP - .05, F_TOP + .12, f); p = comet_(min(f, F_TOP), k); c = float3(1, .72, .34) * (1.5 * dies * smoothstep(F_RISE, F_RISE + .3, f)); size = 1.15; round_ = 2;
    }
    else if (of == 1)                                                                         // what they shed: it hangs, sinks and goes out
    {
        float k = floor(a0 * 3), lag = 1.5 * a1 * a1, born = f - lag; if (f < F_RISE || born < F_RISE || born > F_TOP) { o.p = 0; return o; } float3 at = comet_(born, k), way = normalize(float3(a2, a3, h1(s * 77)) - .5); p = at + way * (.10 + 1.5 * lag) * (.3 + .7 * a3) + float3(0, -1.1 * lag * lag, 0); vel = way * .6 + float3(0, -2.2 * lag, 0); float left = 1 - lag / 1.5; c = lerp(gold, hot, left) * (1.5 * left * left * (.55 + .45 * sin(t * 31 + s * 900))); size = .022; least = 1.0; streak = .05;
    }
    else if (of == 3)                                                                         // four fountains of golden fire at the stage's edge, the two before the pond the tallest
    {
        float k = floor(a0 * 4), full = k < 1.5 ? 10.5 : 7.5, g = 8.2, tall = _Fount[(int)k], up = sqrt(2 * g * full * (.72 + .28 * a1)), life = 1.72 * up / g + .25, age = frac(t * .85 / life + a2) * life;   /* (the room's clock is thousands of seconds: divided by anything that changes it races. A spark's life is its own, the height only scales its way) */ float a = float4(-1.34, .82, -2.62, 2.10)[(int)k], lean = (.030 + .035 * a1) * sqrt(a3) * up, b = s * TAU * 97; float3 root = float3(cos(a) * 7.0, -.30, sin(a) * 7.0);
        vel = float3(cos(b) * lean, up - g * age, sin(b) * lean) * tall; p = root + float3(cos(b) * lean * age, up * age - .5 * g * age * age, sin(b) * lean * age) * tall; float u = age / life; c = lerp(float3(1, .70, .30), float3(1, .40, .07), saturate(u * 1.25)) * ((2.3 - 1.7 * u) * saturate((1 - u) * 7) * smoothstep(.02, .12, _Fount[(int)k]) * step(-.42, p.y) * (.7 + .3 * sin(t * 27 + s * 500))); size = .020; least = 1.0; streak = .070;
    }
    else if (of == 4)                                                                         // the wave: no line one could draw with compasses. Snow dust breathed up and sinking again, and sparks that glitter once each as the front passes them
    {
        bool dust = a2 < .62; float2 wave = a3 < .5 ? _Wave.xy : _Wave.zw; float age = wave.x, pa = s * TAU * 71, r0 = 4.7 + pow(a0, .75) * 26, ps = a1; if (wave.y <= 0 || age < 0 || age > 7.5) { o.p = 0; return o; }
        float rag = 1.5 * sin(pa * 3 + 1.1) + 1.1 * sin(pa * 7 + age * .6) + .8 * sin(pa * 13 - age) + 2.6 * (ps - .5), when = -2.6 * log(max(1 - clamp((r0 + rag) / 31, 0, .985), .015)), since = age - when + (dust ? -.30 : .22), tongue = dust ? smoothstep(.46, .74, ring2(pa / TAU + .012 * sin(r0 * .9), r0 * .22 - age * .15, 34)) * (.5 + .5 * n2(float2(pa * 9, r0 * .8))) : 1; if (since <= 0) { o.p = 0; return o; }
        float life = dust ? 1.7 + 1.6 * ps : .55 + ps + (a2 > .97 ? 2 : 0), q = saturate(since / life), fade = exp(-r0 * r0 / 330) * (1 - q) * wave.y, g = dust ? .085 * tongue * pow(max(sin(3.14159 * min(1, q * 1.15 + .02)), 0), .8) : (.95 + .9 * step(.9, ps)) * exp(-q * 3.2) * min(1, since / .05) * (.55 + .45 * sin(since * (17 + 22 * ps) + ps * 90));
        float r = r0 + (dust ? .9 : .55) * (1 - exp(-since * 1.2)), y = (dust ? .04 + .16 * ps * pow(max(sin(3.14159 * q), 0), .7) : .05 + (.20 + .95 * ps * ps) * sin(3.14159 * min(1, q * .8 + .1))) + .05 * sin(since * 3 + ps * 50); p = float3(cos(pa) * r, y - .40, sin(pa) * r); vel = 0;
        float3 near_ = tex2Dlod(_Glow, float4(pa / TAU, .22, 0, 0)).rgb; float most_ = max(near_.r, max(near_.g, near_.b)); near_ = near_ * .55 + float3(1, .80, .55) * (most_ * .55); near_ *= clamp(most_ * 1.6, .35, 1.1) / max(.05, max(near_.r, max(near_.g, near_.b))); c = near_ * (g * fade * (dust ? 2.3 : 2.4)); size = dust ? .30 : .017; least = dust ? 2.5 : .95; round_ = 0;
    }
    else if (of == 5)                                                                         // snow of light: a box of it goes with whoever looks, thinner the farther from the tree
    {
        const float3 box = float3(26, 11, 26); float3 eye = _WorldSpaceCameraPos - _Foot.xyz, d = float3(a0, a1, a2), drift = float3(.32 * sin(t * .23 + s * 40) + t * .045 + _Wind.x * _Wind.w * .7, -t * (.42 + .30 * a3), .32 * cos(t * .19 + s * 50) - t * .034 + _Wind.z * _Wind.w * .7);   /* (a steady drift, and a gust leans all of it by half a metre: never the gust times the clock) */ p = (frac(d + (drift - eye) / box) - .5) * box + eye; float r = length(p.xz), near_ = length(p - eye); c = lerp(gold, hot, a3) * (saturate((_Fin.z - a3 * .8) * 5) * saturate(1.25 - r / 30) * step(-.4, p.y) * saturate(near_ * .8 - .4) * (.35 + .9 * pow(.5 + .5 * sin(t * (1.1 + 1.6 * a2) + s * 300), 4))); size = .020; least = 1.0; round_ = 0;
    }
    else if (of == 6)                                                                         // sparks that leap from bough to bough
    {
        float life = 1.5 + a1, n = floor(t / life + a0 * 9), u = frac(t / life + a0 * 9), h0 = h1(n * 3.7 + s * 811), h1_ = h1(n * 5.3 + s * 433), y0 = 2.2 + 12.6 * h0 * h0, a = h1_ * TAU, b = a + (h1(n * 7.1 + s * 91) - .5) * 1.1, y1 = y0 + 1.6 * (h1(n * 2.3 + s * 57) - .2), r0 = radius_(y0 / TREE_TALL) + .25, r1 = radius_(saturate(y1 / TREE_TALL)) + .25; float lag = frac(s * 77) * .22, v = saturate(u * 1.25 - lag); float r = lerp(r0, r1, v) + .9 * 4 * v * (1 - v), w = lerp(a, b, v); p = float3(cos(w) * r, lerp(y0, y1, v) + 1.1 * 4 * v * (1 - v), sin(w) * r); c = lerp(_Hue.rgb, hot, 1 - lag * 4) * (_Fin.w * 1.3 * smoothstep(0, .08, v) * smoothstep(1, .85, v) * (1 - lag * 3.2)); size = .030; least = 1.2; round_ = 0;
    }
    float most = max(c.r, max(c.g, c.b)); if (most < .012) { o.p = 0; return o; }
    float3 w = _Foot.xyz + p;
    float far = distance(w, _WorldSpaceCameraPos); size = max(size, least * pix * far) * (of == 0 ? 1 : 1.6); float3 view = mul(UNITY_MATRIX_V, float4(w, 1)).xyz, run = mul((float3x3)UNITY_MATRIX_V, vel) * streak; float2 along = run.xy, side; float len = length(along); along = len > 1e-4 ? along / len : float2(0, 1); side = float2(-along.y, along.x); float half_ = size + len * .5;
    view.xy += side * (i.a.z * size) + along * (i.a.w * half_); o.p = mul(UNITY_MATRIX_P, float4(view, 1)); o.q = float3(i.a.zw, round_); o.c = c * (len > size ? lerp(1, .75, saturate(len / size * .1)) : 1);
    #if defined(FOG_EXP2)
    float fog = unity_FogParams.x * far; o.c *= max(.6, exp2(-fog * fog));
    #endif
    o.s = ComputeScreenPos(o.p); o.ray = mul(unity_CameraToWorld, float4(view.xy, -view.z, 0)).xyz; return o;
}
float3 burn_(V i) { if (i.q.z > 1.5) { float r = dot(i.q.xy, i.q.xy); clip(1 - r); return i.c * (exp(-r * 42) * 1.6 + .34 * exp(-r * 5) * (1 - r)) + i.c.r * float3(1, .95, .85) * exp(-r * 90); } if (i.q.z < .5) { float r = dot(i.q.xy, i.q.xy); clip(1 - r); return i.c * (exp(-r * 5.5) * 1.5); } float2 q = i.q.xy * i.q.xy; return i.c * (exp(-q.x * 4.5) * saturate(1 - q.y * q.y) * 1.25); }
#endif
