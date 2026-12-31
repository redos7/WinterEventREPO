// Shared by the show pieces of the New Year stall. No _Time anywhere: every moment comes from the room (_T, _Age), so that
// everybody sees the same flicker, the same spark, the same breath of the paper.
#ifndef STALL_SHOW
#define STALL_SHOW
#include "UnityCG.cginc"

float hash1(float p) { p = frac(p * .1031); p *= p + 33.33; p *= p + p; return frac(p); }
float hash2(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + 1), f.x), f.y);
}
float fbm2(float2 p) { float s = 0, a = .5; for (int k = 0; k < 4; k++) { s += a * noise2(p); p = p * 2.03 + 17.1; a *= .5; } return s; }

// What glows, by its heat: a dying red, orange, gold, white gold.
half3 heat3(float t)
{
    half3 c = lerp(half3(.32, .02, 0), half3(1, .26, .03), saturate(t * 3));
    c = lerp(c, half3(1, .62, .17), saturate(t * 3 - .9));
    return lerp(c, half3(1, .92, .70), saturate(t * 2.6 - 1.6));
}

// Light in the night air: fog takes some of it, but a light is seen farther than a wall is.
#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
float clear_air(float dist, float least)
{
    #if defined(FOG_LINEAR)
    float f = dist * unity_FogParams.z + unity_FogParams.w;
    #elif defined(FOG_EXP)
    float f = exp2(-unity_FogParams.y * dist);
    #else
    float f = unity_FogParams.x * dist; f = exp2(-f * f);
    #endif
    return max(saturate(f), least);
}
#else
float clear_air(float dist, float least) { return 1; }
#endif

// The fountain's strength at a moment of its life (GoldenFountain.Flow says the same in C#): it spits, swells, stands and
// breathes, crackles once more and dies in fits.
float flow_at(float age, float span)
{
    float u = age / span; if (u <= 0 || u >= 1) return 0;
    float f = .26 * smoothstep(0, .03, u) + .74 * smoothstep(.05, .36, u);
    f *= .94 + .06 * sin(age * 2.1) * sin(age * 1.27 + 1);
    f += .16 * smoothstep(.76, .81, u) * (1 - smoothstep(.85, .89, u));
    float die = smoothstep(.86, 1, u); f *= 1 - die * (.80 + .20 * die);
    return f * (1 - die * .75 * step(.56, frac(sin(floor(age * 7) * 12.9898) * 43758.5453)));
}
#endif
