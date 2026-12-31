// A way through the air, told by 32 points equally far apart in time: the firebird flies it, the comet of the northern lights draws it.
#ifndef STARLIGHT_SALUTE_WAY
#define STARLIGHT_SALUTE_WAY
#include "Salute.cginc"
float4 _Way[32]; // place; w: how far it leans over
float4 _WayTime; // seconds of the whole way
float4 way(float t)
{
    float k = saturate(t / _WayTime.x) * 31, f = frac(k); int i = (int)k; float4 a = _Way[max(i - 1, 0)], b = _Way[i], c = _Way[min(i + 1, 31)], d = _Way[min(i + 2, 31)];
    return .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f * f * f);
}
float3 way_dir(float t) { float3 d = way(t + .08).xyz - way(t - .08).xyz; return d / max(length(d), 1e-3); }
#endif
