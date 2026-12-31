// Shared by the guiding star, its footsteps, the call's star and the gleam (Mod/GuideLook.cs). The game draws deferred and
// WITHOUT HDR and its snow is bright and blue under the moon: gold only added to it turns white. So everything here is laid
// OVER the picture (Blend One OneMinusSrcAlpha): `a` takes away what is there, the colour comes in its place.
#ifndef STARLIGHT_GUIDE
#define STARLIGHT_GUIDE
#include "UnityCG.cginc"
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
float _T; // the clock

float hash1(float p) { p = frac(p * .1031); p *= p + 33.33; p *= p + p; return frac(p); }
float hash2(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + 1), f.x), f.y);
}
float fbm2(float2 p) { float s = 0, a = .5; for (int k = 0; k < 3; k++) { s += a * noise2(p); p = p * 2.03 + 17.1; a *= .5; } return s / .875; }
// Needles of frost: thin ridges that branch.
float needles(float2 p) { float a = 1 - abs(noise2(p) * 2 - 1), b = 1 - abs(noise2(p * 2.3 + 31.7) * 2 - 1); return pow(saturate(a), 6) + .55 * pow(saturate(b), 7); }

static const half3 Ember = half3(1, .36, .05), Gold = half3(1, .60, .17), Pale = half3(1, .84, .50), Rime = half3(.58, .78, 1);

// The same round a circle, without a seam: x from 0 to 1 once round, n needles a turn.
float noise_round(float x, float y, float n)
{
    float u = x * n, i = floor(u), f = u - i, j = floor(y), g = y - j; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); float a = i - n * floor(i / n), b = i + 1 - n * floor((i + 1) / n);
    return lerp(lerp(hash2(float2(a, j)), hash2(float2(b, j)), f), lerp(hash2(float2(a, j + 1)), hash2(float2(b, j + 1)), f), g);
}
float needles_round(float x, float y, float n) { float a = 1 - abs(noise_round(x, y, n) * 2 - 1), b = 1 - abs(noise_round(x, y * 2.1 + 31.7, n * 2) * 2 - 1); return pow(saturate(a), 6) + .6 * pow(saturate(b), 7); }

float scene_far(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }
// How many metres one dot of the picture is at a distance: nothing is drawn thinner, only dimmer.
float dot_at(float dist) { return 2 * dist / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y); }
// Crystals in the snow: here and there one is turned just so, and another a step farther on.
float crystals(float3 at, float3 view, float many)
{
    float2 p = at.xz * 62, cell = floor(p); float h = hash2(cell), k = hash2(cell + 71.3);
    float turn = frac(h * 7 + dot(view.xz, float2(k, h) * 9) + _T * .07 * (k - .5));
    return smoothstep(.93, 1, turn) * step(1 - many, k) * smoothstep(.42, .06, length(frac(p) - .5 - (float2(h, k) - .5) * .4));
}
#endif
