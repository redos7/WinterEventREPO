// Shared by the surfaces of the suit. The cloak hangs and swings here, so a socket stays one draw.
#ifndef FINERY_INCLUDED
#define FINERY_INCLUDED
float _Clock;        // seconds, always forwards
float _Flow;         // how far the sand has run; it stands still in a jump
float4 _Glass;       // how far the glass is turned (radians), how much has run (0..1), the wave of light (0..1, off below 0), the moon's age (0..1)
float4 _Sway;        // where the cloak trails, in the body's frame; w is how far it lags behind a turn (radians)
float4 _Hem;         // the same for its lower edge, a moment later; w is the depth of the ripple
float4 _Floor;       // the ground in the body's frame: normal and offset; w = 9 far from any
float4 _Tuck;        // x: 1 gathered round somebody who sits or has fallen; y: how far it stands open like a bell; z: how it flutters in the wind of a fall
float _Live;         // 0 a statue, 1 awake

static const float Origin = .876;      // the socket's height in the figure's own frame

float3 Hang(float3 p, float t)
{
    float w = t * t, low = w * t;
    float a = _Sway.w * w, s, c; sincos(a, s, c);
    p.xz = float2(p.x * c + p.z * s, p.z * c - p.x * s);
    float rest = max(length(p.xz), .01);
    // Gathered: shorter, and close to the body, the folds pressed together.
    float top = 1.236 - Origin;
    p.y = lerp(p.y, top - (top - p.y) * .64, _Tuck.x);
    p.xz *= lerp(1, (.338 + max(0, rest - .338) * .24 + .05 * abs(p.x / rest)) / rest, _Tuck.x);
    float free = 1 - .85 * _Tuck.x;
    p += (_Sway.xyz * w + _Hem.xyz * low) * free;
    float ang = atan2(p.x, -p.z);
    // Open like a bell: it turns up about the shoulders, more and more towards the hem.
    float drop = max(top - p.y, 0), wide = clamp(_Tuck.y, -.12, 1.25) * (.25 + .75 * t) * smoothstep(0, .35, t) * free, si, co; sincos(wide, si, co);
    p.xz += normalize(p.xz) * drop * si; p.y = lerp(p.y, top - drop * co, step(p.y, top));
    // A slow swell that travels round the hem and down the cloth.
    float wave = sin(ang * 3 + _Clock * 1.5 - t * 3.5) * .62 + sin(ang * 6.3 - _Clock * 1.05 - t * 5) * .38;
    float2 out_ = normalize(p.xz);
    p.xz += out_ * (wave * _Hem.w + (sin(ang * 5 + _Clock * 17 - t * 6) * .6 + sin(ang * 8 - _Clock * 23 - t * 4) * .4) * _Tuck.z) * w * free;
    p.y += sin(ang * 3 + _Clock * 1.5 - t * 3.5 + 1.2) * _Hem.w * .5 * low * free;
    // Never through the body, never through the ground.
    float r = length(p.xz), least = .318 + .02 * saturate(t * 6);
    p.xz *= max(r, least) / max(r, .01);
    float under = .02 - (dot(p, _Floor.xyz) + _Floor.w);
    if (under > 0) { p += _Floor.xyz * under; p.xz *= 1 + min(under, .4) * .45; }
    return p;
}
void Move(inout float3 p, inout float3 n, float4 pivot, float4 axis)
{
    if (pivot.w < .5) return;
    // The shading follows the cloth: two neighbours are moved with each point.
    float3 a = normalize(cross(n, abs(n.y) < .9 ? float3(0, 1, 0) : float3(1, 0, 0))), b = cross(n, a);
    const float e = .012; float3 p1 = p + a * e, p2 = p + b * e; float t = axis.w;
    p = Hang(p, t); p1 = Hang(p1, saturate(t - a.y * e)); p2 = Hang(p2, saturate(t - b.y * e));
    float3 m = cross(p1 - p, p2 - p); float l = length(m);
    if (l > 1e-7) { m /= l; n = dot(m, n) < -.2 ? -m : m; }
}
#endif
