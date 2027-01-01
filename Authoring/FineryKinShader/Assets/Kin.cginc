// Shared by the surfaces of the three later suits (Authoring/ChristmasWardrobe/estate_suits.py). The light on them is the
// first suit's (FineryShader): its room, its metals, its idea of how bright a costume is.
#ifndef KIN_INCLUDED
#define KIN_INCLUDED
float _Clock;        // seconds, always forwards
float _Flow;         // the snow in the glass: quicker when it is shaken
float4 _Sway;        // where the cloth trails, in the body's frame; w is how far it lags behind a turn (radians)
float4 _Hem;         // the same for its lower edge, a moment later; w is the depth of the ripple
float4 _Floor;       // the ground in the body's frame: normal and offset; w = 9 far from any
float4 _Tuck;        // x: 1 gathered round somebody who sits or has fallen; y: how far it stands open like a bell; z: how it flutters in the wind of a fall
float _Live;         // 0 a statue, 1 awake
float _Fill;         // a lamp of its own, where no light reaches
float4 _Rib[20];     // two ribbons of ten points, in the body's frame
float4 _Fan[20];     // which way each point of them is broad; w = 0 where nobody wears them: then as they turn

static const float Origin = .876;      // the socket's height in the figure's own frame

float3 Hang(float3 p, float t)
{
    float w = t * t, low = w * t;
    float a = _Sway.w * w, s, c; sincos(a, s, c);
    p.xz = float2(p.x * c + p.z * s, p.z * c - p.x * s);
    float rest = max(length(p.xz), .01), top = 1.225 - Origin;
    p.y = lerp(p.y, top - (top - p.y) * .64, _Tuck.x);
    p.xz *= lerp(1, (.338 + max(0, rest - .338) * .30 + .05 * abs(p.x / rest)) / rest, _Tuck.x);
    float free = 1 - .85 * _Tuck.x;
    p += (_Sway.xyz * w + _Hem.xyz * low) * free;
    float ang = atan2(p.x, -p.z);
    // Open like a bell: it turns up about the shoulders, more and more towards the hem.
    float drop = max(top - p.y, 0), wide = clamp(_Tuck.y, -.12, 1.25) * (.25 + .75 * t) * smoothstep(0, .35, t) * free, si, co; sincos(wide, si, co);
    p.xz += normalize(p.xz) * drop * si; p.y = lerp(p.y, top - drop * co, step(p.y, top));
    float wave = sin(ang * 3 + _Clock * 1.5 - t * 3.5) * .62 + sin(ang * 6.3 - _Clock * 1.05 - t * 5) * .38;
    p.xz += normalize(p.xz) * (wave * _Hem.w + (sin(ang * 5 + _Clock * 17 - t * 6) * .6 + sin(ang * 8 - _Clock * 23 - t * 4) * .4) * _Tuck.z) * w * free;
    p.y += sin(ang * 3 + _Clock * 1.5 - t * 3.5 + 1.2) * _Hem.w * .5 * low * free;
    float r = length(p.xz), least = .312 + .02 * saturate(t * 6);
    p.xz *= max(r, least) / max(r, .01);
    float under = .02 - (dot(p, _Floor.xyz) + _Floor.w);
    if (under > 0) { p += _Floor.xyz * under; p.xz *= 1 + min(under, .4) * .45; }
    return p;
}
// (The finery's own surface knows seats and says so before it takes this file in: FineryKin.shader, Seat.cginc. The host's suits, which share it, do not.)
#ifndef KIN_DRAPE
#define KIN_DRAPE(p, t) Hang(p, t)
#endif
float3 Drape(float3 p, float t) { return KIN_DRAPE(p, t); }
float3 Turn(float3 p, float3 axis, float a) { float s, c; sincos(a, s, c); return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1 - c); }
// Where a dragonfly is, from its home: s is its side, -1 or 1.
float3 Flight(float s) { float t = _Clock + s * 3.1; return float3(.050 * sin(t * .83) + .012 * sin(t * 5.1), .035 * sin(t * 1.31) + .008 * sin(t * 6.7), .055 * sin(t * .61 + 1)) + _Sway.xyz * .7; }

float3 Along(int side, float u, out float3 ahead)
{
    float x = saturate(u) * 8.999; int i = (int)x; float f = x - i; int o = side * 10;
    float3 a = _Rib[o + max(i - 1, 0)].xyz, b = _Rib[o + i].xyz, c = _Rib[o + min(i + 1, 9)].xyz, d = _Rib[o + min(i + 2, 9)].xyz;
    float3 m0 = (c - a) * .5, m1 = (d - b) * .5; float f2 = f * f, f3 = f2 * f;
    ahead = normalize(m0 + (6 * f - 6 * f2) * (c - b) + (3 * f2 - 4 * f) * m0 + (3 * f2 - 2 * f) * m1 + float3(0, -1e-4, 0));
    return b * (2 * f3 - 3 * f2 + 1) + m0 * (f3 - 2 * f2 + f) + c * (3 * f2 - 2 * f3) + m1 * (f3 - f2);
}
void Ribbon(inout float3 p, inout float3 n, float4 at)
{
    float u = at.y, v = at.x; int side = (int)(at.w + .5); float s = side * 2 - 1; float3 t, o = Along(side, u, t);
    float tw = s * (u * 1.5 - .3) + .55 * sin(_Clock * .8 + u * 4 + s) * u;
    float3 face = normalize(float3(sin(tw), .20, cos(tw)));
    float3 across = normalize(cross(t, face));
    float x = saturate(u) * 8.999; int k = side * 10 + (int)x; float4 fan = lerp(_Fan[k], _Fan[k + 1], frac(x));
    if (fan.w > .5) across = normalize(fan.xyz - t * dot(fan.xyz, t));
    n = normalize(cross(across, t));
    float wide = .122 * smoothstep(-.10, .28, u) * (1 - .80 * smoothstep(.72, 1, u)) * (1 + .14 * sin(u * 9 - _Clock * 1.1));
    p = o + across * v * wide + n * (.026 * sin(v * 2.6 + u * 11 - _Clock * 1.9) + .020 * sin(u * 17 - _Clock * 2.4)) * smoothstep(0, .3, u);
}
void Move(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 at)
{
    float kind = pivot.w;
    if (kind < .5) return;
    if (kind < 1.5)
    {
        // The shading follows the cloth: two neighbours are moved with each point.
        float3 a = normalize(cross(n, abs(n.y) < .9 ? float3(0, 1, 0) : float3(1, 0, 0))), b = cross(n, a);
        const float e = .012; float3 p1 = p + a * e, p2 = p + b * e; float t = axis.w;
        p = Drape(p, t); p1 = Drape(p1, max(0, t - a.y * e)); p2 = Drape(p2, max(0, t - b.y * e));
        float3 m = cross(p1 - p, p2 - p); float l = length(m);
        if (l > 1e-7) { m /= l; n = dot(m, n) < -.2 ? -m : m; }
        return;
    }
    if (kind < 2.5) { float a = (axis.w > 10 ? _Flow * (axis.w - 10) : _Clock * axis.w) * _Live; p = pivot.xyz + Turn(p - pivot.xyz, axis.xyz, a); n = Turn(n, axis.xyz, a); p.z += .07 * _Tuck.x; return; }
    if (kind < 3.5) { p += Flight(axis.w > 0 ? 1 : -1) * _Live; return; }
    if (kind < 4.5)
    {
        float a = (.22 + .62 * sin(_Clock * 46 + abs(axis.w) * 1.9)) * lerp(.15, 1, _Live);
        p = pivot.xyz + Turn(p - pivot.xyz, axis.xyz, a) + Flight(axis.w > 0 ? 1 : -1) * _Live; n = Turn(n, axis.xyz, a); return;
    }
    if (kind < 5.5) { Ribbon(p, n, at); return; }
    // A drop gathers, lets go, and is gone.
    float f = frac(_Clock * .31 + axis.w); float grow = saturate(f * 1.8), fall = max(0, f - .62) * 3.2;
    p = pivot.xyz + (p - pivot.xyz) * grow * step(fall, 1.) + Hang(pivot.xyz, .2) - pivot.xyz; p.y -= fall * fall * .55;
}

float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float noise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
}
// How much of a pixel a line covers: thin ones fade with distance and never break up.
float Line(float d, float w, float px) { px = max(px, 1e-4); return saturate((w - abs(d)) / px + .5) * saturate(w * 2.4 / px); }
float Room(float3 r)
{
    float az = atan2(r.x, r.z), h = r.y;
    float w = .5 + .5 * sin(az * 3 + 1.0), v = .5 + .5 * sin(az * 5 + 2.6);
    w = w * w * w; v *= v; v = v * v * v;
    float e = .19 + (w * 1.15 + v * .60) * exp(-(h - .14) * (h - .14) * 5);
    e += .34 * smoothstep(.05, .95, h) + .75 * smoothstep(.09, .02, abs(h - .62));
    return e * smoothstep(-.62, -.02, h) + .20 * smoothstep(-.45, -.95, h) + .03;
}
float3 Metal(float3 base, float e)
{
    float3 c = lerp(base * base * float3(.20, .26, .5) + base * .05, base * .98, smoothstep(.02, .46, e));
    return lerp(c, lerp(base, 1, .46) * 1.55, smoothstep(.42, 1.25, e));
}
// What light there is where they stand, never quite none.
float3 Ambient()
{
    float3 sky = max(ShadeSH9(half4(0, 1, 0, 1)), 0), under = max(ShadeSH9(half4(0, -1, 0, 1)), 0);
    return min(sky * 1.1 + under * .3, 1.2) + float3(.44, .45, .50);
}
// The colours of the lights: green below, teal, violet above.
float3 Aurora(float k) { return lerp(lerp(float3(.05, .95, .42), float3(.04, .62, .80), smoothstep(.15, .55, k)), float3(.52, .16, .95), smoothstep(.5, .95, k)); }
#endif
