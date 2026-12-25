// How the king's mantle and the lady's gown hang, and the light on them. The light is that of the other fine costumes (FineryKinShader/Kin.cginc).
#ifndef GOWN_INCLUDED
#define GOWN_INCLUDED
float _Clock;        // seconds
float4 _Sway;        // where the cloth trails, in the body's frame; w is how far it lags behind a turn (radians)
float4 _Hem;         // the same for its lower edge, a moment later; w is the depth of the ripple
float4 _Floor;       // the ground in the body's frame: normal and offset; w = 9 far from any
float4 _Tuck;        // x: 1 gathered round somebody who sits or has fallen; y: how far it stands open like a bell; z: how it flutters in the wind of a fall
float4 _Legs[4];     // left hip, left foot, right hip, right foot in the body's frame; w the radius there, 0 where nobody told
float4 _Nod;         // xyz: where what hangs from the head trails, in the head's frame; w: 1 up to date
float _Live;
float _Fill;

static const float Origin = .876;      // the socket's height in the figure's own frame

// Cloth never goes through a leg: it is pushed outwards from the middle of the body until it lies on it.
float3 Clear(float3 p, float off)
{
    for (int i = 0; i < 4; i += 2)
    {
        float4 a = _Legs[i], b = _Legs[i + 1]; if (a.w <= 0) continue;
        float3 d = b.xyz - a.xyz; float t = saturate(dot(p - a.xyz, d) / max(dot(d, d), 1e-4)); float3 q = a.xyz + d * t;
        float r = lerp(a.w, b.w, t), dy = p.y - q.y; r *= saturate(1 - dy * dy / (r * r)); if (r < .004) continue;
        // How far the leg reaches outwards here: a soft hill a little wider than the leg, so that the cloth is drawn over it and not cut.
        float2 o = normalize(p.xz + float2(1e-4, 1e-4)), m = p.xz - q.xz; float h = dot(m, o), e2 = max(dot(m, m) - h * h, 0);
        const float k = .035; float x = r * exp(-.70 * e2 / (r * r)) + off - h; if (x > -k) p.xz += o * (x > k ? x : (x + k) * (x + k) / (4 * k)) * smoothstep(.10 * r, .32 * r, r * exp(-.70 * e2 / (r * r)));
    }
    return p;
}
float3 Hang(float3 p, float t, float top, float least, float off)
{
    float w = t * t, low = w * t;
    float a = _Sway.w * w, s, c; sincos(a, s, c);
    p.xz = float2(p.x * c + p.z * s, p.z * c - p.x * s);
    float rest = max(length(p.xz), .01);
    p.y = lerp(p.y, top - (top - p.y) * .60, _Tuck.x);
    p.xz *= lerp(1, (least + .020 + max(0, rest - least - .020) * .34 + .05 * abs(p.x / rest)) / rest, _Tuck.x);
    float free = 1 - .85 * _Tuck.x;
    p += (_Sway.xyz * w + _Hem.xyz * low) * free;
    float ang = atan2(p.x, -p.z);
    float drop = max(top - p.y, 0), wide = clamp(_Tuck.y, -.10, 1.1) * (.25 + .75 * t) * smoothstep(0, .35, t) * free, si, co; sincos(wide, si, co);
    p.xz += normalize(p.xz) * drop * si; p.y = lerp(p.y, top - drop * co, step(p.y, top));
    // Heavy cloth: slow, broad waves.
    float wave = sin(ang * 3 + _Clock * 1.1 - t * 2.8) * .66 + sin(ang * 5.2 - _Clock * .8 - t * 4) * .34;
    p.xz += normalize(p.xz) * (wave * _Hem.w + (sin(ang * 5 + _Clock * 13 - t * 6) * .6 + sin(ang * 8 - _Clock * 17 - t * 4) * .4) * _Tuck.z) * w * free;
    float r = length(p.xz), keep = least + off + .02 * saturate(t * 6);
    p.xz *= max(r, keep) / max(r, .01);
    p = Clear(p, off);
    float under = .016 - (dot(p, _Floor.xyz) + _Floor.w);
    if (under > 0) { p += _Floor.xyz * under; p.xz *= 1 + min(under, .4) * .30; }
    return p;
}
float3 Turn(float3 p, float3 axis, float a) { float s, c; sincos(a, s, c); return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1 - c); }
float3 Cloth(float3 p, float t, float kind, float off) { return kind < 20.5 ? Hang(p, t, 1.225 - Origin, .312, off) : Hang(p, t, .775 - Origin, .290, off); }
void Move(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 at)
{
    float kind = pivot.w;
    if (kind < .5) return;
    if (kind < 21.5)
    {
        // The shading follows the cloth: two neighbours are moved with each point.
        float3 a = normalize(cross(n, abs(n.y) < .9 ? float3(0, 1, 0) : float3(1, 0, 0))), b = cross(n, a);
        const float e = .012; float3 p1 = p + a * e, p2 = p + b * e; float t = axis.w, off = abs(at.z) < .05 ? at.z : 0;      // (what lies over or under the cloth says how far)
        p = Cloth(p, t, kind, off); p1 = Cloth(p1, max(0, t - a.y * e), kind, off); p2 = Cloth(p2, max(0, t - b.y * e), kind, off);
        float3 m = cross(p1 - p, p2 - p); float l = length(m);
        if (l > 1e-7) n = m / l;
        return;
    }
    if (kind < 22.5)
    {
        // A feather bends from its root, its tip a little after the rest.
        float u = axis.w, k = u * u; float3 go = _Nod.xyz * 1.4 + .012 * float3(sin(_Clock * 1.3 + at.w * 2 - u * 2), 0, cos(_Clock * 1.0 + at.w * 3 - u * 2));
        float3 r = p - pivot.xyz; float l = length(r); r += go * k; p = pivot.xyz + r * (l / max(length(r), 1e-3)); return;
    }
    // What hangs swings about its hook.
    float3 r = p - pivot.xyz; float sx = clamp(_Nod.x * 5 + .05 * sin(_Clock * 1.7 + pivot.x * 20), -.7, .7), sz = clamp(_Nod.z * 5, -.7, .7);
    r = Turn(r, float3(0, 0, 1), sx); r = Turn(r, float3(1, 0, 0), -sz); p = pivot.xyz + r; n = Turn(Turn(n, float3(0, 0, 1), sx), float3(1, 0, 0), -sz);
}

float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float noise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
}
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
    float3 c = lerp(base * base * float3(.34, .26, .30) + base * .05, base * .98, smoothstep(.02, .46, e));
    return lerp(c, lerp(base, 1, .46) * 1.55, smoothstep(.42, 1.25, e));
}
float3 Ambient()
{
    float3 sky = max(ShadeSH9(half4(0, 1, 0, 1)), 0), under = max(ShadeSH9(half4(0, -1, 0, 1)), 0);
    return min(sky * 1.1 + under * .3, 1.2) + float3(.44, .45, .50);
}
#endif
