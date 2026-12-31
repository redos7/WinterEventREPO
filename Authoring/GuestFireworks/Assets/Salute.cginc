// Shared by the fireworks the guests launch. No _Time anywhere: a spark's place, heat and flicker follow from the room's clock
// alone, so that everybody sees the same sky and whoever comes late sees the rest of it.
#ifndef STARLIGHT_SALUTE
#define STARLIGHT_SALUTE
#include "UnityCG.cginc"

float hash1(float p) { p = frac(p * .1031); p *= p + 33.33; p *= p + p; return frac(p); }
float hash2(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float3 hash3(float p) { float3 q = frac(p * float3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return frac((q.xxy + q.yzz) * q.zyx); }
float noise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(hash1(i), hash1(i + 1), f); }
float noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + 1), f.x), f.y);
}
float fbm2(float2 p) { float s = 0, a = .5; for (int k = 0; k < 4; k++) { s += a * noise2(p); p = p * 2.03 + 17.1; a *= .5; } return s; }

// What a glowing grain looks like by its heat: 1 white, then yellow, orange, a dark red, nothing.
half3 ember(float h)
{
    h = saturate(h);
    half3 c = lerp(half3(.10, .004, 0), half3(.95, .13, .012), smoothstep(.02, .34, h));
    c = lerp(c, half3(1.5, .60, .10), smoothstep(.30, .62, h));
    return lerp(c, half3(2.1, 1.62, 1.02), smoothstep(.62, 1, h));
}
// How many metres one dot of the picture is at a distance: nothing is drawn thinner, only dimmer.
float dot_at(float dist) { return 2 * dist / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y); }

// The bursts of this moment, strongest first: place and how fast their light falls off; colour; w of the colour: how soft a source.
#define SALUTE_LIGHTS 8
// How far the eye has closed: many at once must not burn the picture out.
float _SalSight;
float4 _SalLight[SALUTE_LIGHTS], _SalTint[SALUTE_LIGHTS]; float _SalCount;
half3 lit_by_all(float3 at)
{
    half3 s = 0; for (int k = 0; k < SALUTE_LIGHTS; k++) { float3 d = _SalLight[k].xyz - at; s += k < _SalCount ? _SalTint[k].rgb / (1 + dot(d, d) * _SalLight[k].w) : 0; } return s;
}
#endif
