// The estate's lettering, alive (2.25 signs pass 2): what the board, glow and text shaders share.
// Everything moves by one clock the mod sets from the server's timestamp (_RedLT, seconds), so every player sees the same moment.
// Per sign (index in uv2.w, 0 = none) the mod keeps a small state: how far it swings on its chains, how much snow lies on it, a snow
// slide in progress and how far its lamp swings. Rates stay below 3 Hz and amplitudes small (no strobing).
#ifndef STARLIGHT_LETTERING_INCLUDED
#define STARLIGHT_LETTERING_INCLUDED

float _RedLT;
float4 _RedSign[64];       // x swing (rad) about the axis, y snow lying 0..1, z slide phase 0..1 (0 none), w lamp swing (rad)
float4 _RedSignPivot[64];  // world pivot of the swing (where the chains hang from), w 1 when it hangs
float4 _RedSignAxis[64];   // world axis of the swing (along the board), w kick glow 0..1
float4 _RedMarquee;        // x the hall's garland level, y its chase, z its breathing, w the beat

// fx kinds (uv3.x)
#define FX_PLAIN 0
#define FX_BULB 1
#define FX_STAR 2
#define FX_SNOW 3
#define FX_ICE 4
#define FX_ICICLE 5
#define FX_DROP 6
#define FX_GILT 7
#define FX_BELL 8
#define FX_LAMP 9
#define FX_POOL 10
#define FX_WARM 11
#define FX_EMBER 12
#define FX_HALO 13
#define FX_CONE 14
#define FX_FAIRY 15

float RedHash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
float RedHash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float RedNoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(RedHash2(i), RedHash2(i + float2(1, 0)), f.x), lerp(RedHash2(i + float2(0, 1)), RedHash2(i + float2(1, 1)), f.x), f.y);
}

float3 RedRotate(float3 p, float3 axis, float a)
{
    float s, c; sincos(a, s, c);
    return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1 - c);
}

// The sign's swing on its chains: the whole board, its snow, ornaments and lettering turn about its pivot.
void RedSignSwing(inout float3 wpos, inout float3 wnrm, float index)
{
    int i = (int)round(index);
    if (i <= 0 || i >= 64) return;
    float a = _RedSign[i].x;
    float3 pivot = _RedSignPivot[i].xyz, axis = _RedSignAxis[i].xyz;
    wpos = pivot + RedRotate(wpos - pivot, axis, a);
    wnrm = RedRotate(wnrm, axis, a);
}

// A marquee bulb's level: the cabaret's chase (three groups stepping round, soft edges), a few bulbs dead or failing (seeded per sign),
// and the hall's light scene (its garland level; the dance scene chases faster; the slow dance breathes).
float RedBulb(float order, float seed, float count)
{
    float n = max(count, 6);
    float k = floor(order * n + .5);
    float step = _RedLT * (1.6 + 1.4 * _RedMarquee.y);               // steps a second
    float group = frac((k - step) / 3.0);                               // which of three groups is lit now
    float lit = smoothstep(.55, .85, 1 - abs(group * 3 - 1.0) );        // one group of three on, soft
    float base = .38 + .62 * lit;
    float breathe = .7 + .3 * sin(_RedLT * 1.1 + order * 6.283);
    base = lerp(base, breathe, saturate(_RedMarquee.z));
    float h = RedHash(seed * 97.13 + k * 3.7);
    if (h < .05) base = .06;                                             // dead
    else if (h < .10) base *= .55 + .45 * smoothstep(.2, .8, RedNoise(float2(_RedLT * 2.2, k)));  // failing: a slow, shallow flicker (< 2.5 Hz)
    return base * lerp(1, 1.15, _RedMarquee.w) * max(.35, _RedMarquee.x);
}

// A string of fairy lights: each its own slow twinkle.
float RedFairy(float order, float seed)
{
    return .45 + .55 * smoothstep(.25, .9, RedNoise(float2(_RedLT * .7 + seed * 13, order * 37)));
}

// A sweep of light across gilt: a narrow band travelling along the sign every ~7 s, same moment for everyone.
float RedGlint(float3 wpos)
{
    float u = dot(wpos, float3(.71, .45, .55));
    float phase = frac(_RedLT / 7.0) * 9.0 - 3.0;     // band position, metres
    float d = frac((u - phase) / 9.0 + .5) * 9.0 - 4.5;
    return exp(-d * d * 9.0);
}

// View-dependent sparkle: small cells that catch the light as you move.
float RedSparkle(float3 wpos, float3 viewDir, float density)
{
    float3 cell = floor(wpos * density);
    float h = RedHash2(cell.xy + cell.z * 17.3);
    if (h < .9) return 0;
    float3 facet = normalize(float3(RedHash2(cell.yz) - .5, RedHash2(cell.zx) - .5, RedHash2(cell.xy + 3.1) - .5));
    float catchLight = pow(saturate(abs(dot(facet, normalize(viewDir)))), 24);
    float twinkle = .6 + .4 * sin(_RedLT * (1.2 + h * 1.5) + h * 40);
    return catchLight * twinkle;
}

// Everything that moves a board's vertex (world space): snow shrinking and sliding, bells and lamps swaying on their own pivots, drops
// forming and falling from the icicles, then the whole sign on its chains.
void RedBoardMotion(inout float3 wpos, inout float3 wnrm, float4 uv2, float4 uv3, out float hidden)
{
    hidden = 0;
    int kind = (int)round(uv3.x);
    int i = (int)round(uv2.w); i = clamp(i, 0, 63);
    float3 local = mul(unity_ObjectToWorld, float4(uv2.xyz, 1)).xyz;     // the part's own pivot in world space
    if (kind == FX_SNOW)
    {
        float snow = i > 0 ? _RedSign[i].y : 1;
        float slide = i > 0 ? _RedSign[i].z : 0;
        wpos.y -= uv3.w * (1 - snow);                       // a thinner cap while it builds again
        if (slide > 0)
        {
            float t = slide * 1.1;
            wpos.y -= 1.6 * t * t;
            float3 out_ = normalize(cross(_RedSignAxis[i].xyz, float3(0, 1, 0)) + 1e-4);
            wpos += out_ * .25 * t * (RedHash(uv3.z) - .5);
            hidden = slide > .85 ? 1 : 0;
        }
    }
    else if (kind == FX_BELL)
    {
        float a = .07 * sin(_RedLT * 1.9 + uv3.z * 6.283) + .04 * sin(_RedLT * 3.1 + uv3.z * 11.0) + (i > 0 ? _RedSign[i].w * 2.0 : 0);
        float3 axis = i > 0 ? _RedSignAxis[i].xyz : float3(1, 0, 0);
        wpos = local + RedRotate(wpos - local, axis, a); wnrm = RedRotate(wnrm, axis, a);
    }
    else if (kind == FX_LAMP || kind == FX_CONE)
    {
        float a = i > 0 ? _RedSign[i].w : 0;
        float3 axis = i > 0 ? _RedSignAxis[i].xyz : float3(1, 0, 0);
        wpos = local + RedRotate(wpos - local, axis, a); wnrm = RedRotate(wnrm, axis, a);
    }
    else if (kind == FX_DROP)
    {
        // A drop gathers at the tip (seeded period 9-20 s), lets go and falls; most of the time there is none.
        float period = 9 + 11 * RedHash(uv3.z * 7.1);
        float p = frac(_RedLT / period + RedHash(uv3.z * 3.3));
        float grow = smoothstep(.45, .8, p) * (p < .86 ? 1 : 0);
        float fall = saturate((p - .8) / .06);
        float3 c = local;
        wpos = c + (wpos - c) * max(grow, .001) * (1 + .4 * fall);
        wpos.y -= 2.2 * fall * fall;
        hidden = grow < .01 ? 1 : 0;
    }
    RedSignSwing(wpos, wnrm, uv2.w);
}
#endif
