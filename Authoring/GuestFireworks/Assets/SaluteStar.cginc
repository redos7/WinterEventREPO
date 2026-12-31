// Where a star of a burst is at a moment, and what it trails: the one law for stars, tails and the sparks they shed.
#ifndef STARLIGHT_SALUTE_STAR
#define STARLIGHT_SALUTE_STAR
#include "Salute.cginc"
float4 _At;                          // centre, seconds since it burst
float4 _AxisX, _AxisY, _AxisZ;       // the shape's own axes in the world
float4 _Fly;                         // speed, drag, gravity, share of the wind. Climbing: seconds it takes, wobble, turns a second, -
float4 _Last;                        // seconds it burns, how unevenly, seconds of tail, how fast the tail sinks
float4 _Form;                        // 0 burst, 1 serpents, 2 a drawn shape that stands, 3 a climb; its measure; share drawn; its own chance
float4 _Hold;                        // (shape) stands until, falls with; (serpent) radius, turns; w height of the ground
float4 _SalWind;

float3 to_world(float3 d) { return _AxisX.xyz * d.x + _AxisY.xyz * d.y + _AxisZ.xyz * d.z; }
// Thrown with v against the air: it slows down to the wind and to its falling speed g / k.
float3 thrown(float3 v, float t, float k, float g, float3 wind)
{
    float e = 1 - exp(-k * t), w = g / k; return float3(wind.x * t + (v.x - wind.x) * e / k, (v.y + w) * e / k - w * t, wind.z * t + (v.z - wind.z) * e / k);
}
float burns(float4 r) { return _Last.x * (1 + _Last.y * (r.x - .5)); }
// dir, w: the star's own throw; r: its chances; t: seconds since it left.
float3 star(float3 dir, float w, float4 r, float t)
{
    float3 wind = _SalWind.xyz * _Fly.w; int form = (int)(_Form.x + .5);
    if (form == 3)
    {
        float u = saturate(t / _Fly.x), s = u * (1.62 - .62 * u), a = t * _Fly.z * 6.2832 + _Form.w * 40, y = _Fly.y * u * (1 - .4 * u);
        return _At.xyz + _AxisX.xyz * s + (_AxisY.xyz * cos(a) + _AxisZ.xyz * sin(a)) * y;
    }
    if (form == 2)
    {
        float k = _Fly.y * (.85 + .3 * r.y), over = max(0, t - _Hold.x - r.z * _Hold.z); float3 p = to_world(dir) * (1 - exp(-k * t)) * w;
        p += float3(sin(t * 2.1 + r.x * 40), cos(t * 1.7 + r.y * 40), sin(t * 1.9 + r.z * 40)) * .045 * _Form.y; p.y -= _Hold.y * (over - (1 - exp(-1.4 * over)) / 1.4);
        return _At.xyz + p + wind * over * .5;
    }
    float3 v = to_world(dir) * _Fly.x * w, p = _At.xyz + thrown(v, t, _Fly.y * (.88 + .24 * r.y), _Fly.z, wind);
    if (form == 1)
    {
        // Whistling serpents: they screw themselves through the air.
        float3 f = normalize(v), s = normalize(cross(f, float3(.31, .2, .93))), q = cross(f, s); float a = t * _Hold.y * 6.2832 * (.8 + .4 * r.z) + r.w * 6.2832, m = _Hold.x * smoothstep(0, .5, t); p += (s * cos(a) + q * sin(a)) * m;
    }
    return p;
}
// What left the star `lag` seconds ago has stayed behind, sunk and drifted.
float3 left_behind(float lag) { float s = lag - (1 - exp(-3 * lag)) / 3; return _SalWind.xyz * _Fly.w * .8 * s - float3(0, _Last.w * s, 0); }
#endif
