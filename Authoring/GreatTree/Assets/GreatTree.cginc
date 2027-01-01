// The great tree of the estate. No _Time anywhere: every moment comes from the room, so that everybody sees the same light on the
// same bulb. A bulb is one texel of _Levels; what it shines at is worked out once a frame there (TreeLevels.shader) and read by
// the bulbs, by the needles round them (_Glow, TreeGlow.shader), and by the lamps that light snow and faces.
#ifndef GREAT_TREE
#define GREAT_TREE
#include "UnityCG.cginc"
#define TAU 6.28318530718
#define TREE_TALL 16.0
#define TREE_WIDE 6.2   /* the plan's `wide` (solid.py) */
#define BULBS_WIDE 128

float h1(float p) { p = frac(p * .1031); p *= p + 33.33; p *= p + p; return frac(p); }
float h2(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float n1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(h1(i), h1(i + 1), f); }
float n2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h2(i), h2(i + float2(1, 0)), f.x), lerp(h2(i + float2(0, 1)), h2(i + 1), f.x), f.y); }
// Noise that closes round the tree: `a` in whole turns, `k` cells to the turn.
float ring2(float a, float y, float k) { a = frac(a) * k; float i = floor(a), f = frac(a), j = floor(y), g = frac(y); f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); float n = i + 1 >= k ? 0 : i + 1; return lerp(lerp(h2(float2(i, j)), h2(float2(n, j)), f), lerp(h2(float2(i, j + 1)), h2(float2(n, j + 1)), f), g); }

// ---- wind and weight: the same words as GreatTreeLook.Now
float4 _Wind;                 // xyz where it blows (venue), w how hard, 0 to 1: for snow and dust
float _Gusts[8];              // the same gust as the tree feels it: now, .4 of a second ago, .8 … (nought in the calm between two gusts)
float _Room;                  // the room's seconds, wrapped
sampler2D _Boughs; float4 _Boughs_TexelSize;   // a texel a bough: r how far its end gives way (metres), g snow it carries, b a flash of light
float4 bough_state(float number) { return number < 0 ? float4(0, 1, 0, 0) : tex2Dlod(_Boughs, float4((number + .5) * _Boughs_TexelSize.x, .5, 0, 0)); }
// ONE gust for all of it, and one sees it pass through: it takes the windward side first and the lee side two and a half seconds later (five metres a second).
float gust_(float3 p, float after) { float x = clamp(((dot(p.xz, _Wind.xz) + 6.4) / 5 + after) / .4, 0, 6.999), i = floor(x); return lerp(_Gusts[(int)i], _Gusts[(int)i + 1], x - i); }
// Trunk and star are rooted: four centimetres at the very top. The boughs give way along the wind, neighbours alike, by the square of the way out, five centimetres at the
// tips of the lowest, two in the upper third, the lee side less, the tips a tenth of a second behind; needles tremble by two millimetres while it lasts. No bough moves of itself.
float3 swayed(float3 p, float t, float number, float loose)
{
    float high = saturate(p.y / TREE_TALL), far = length(p.xz), g = gust_(p, .1 * t), lee = dot(p.xz, _Wind.xz) / max(far, .3);
    float give = t * t * min(1, far / 3) * lerp(.050, .020, saturate(high * 1.5)) * (.80 - .20 * lee) * (.95 + .10 * h1(number + 7.3));
    float3 shiver = float3(sin(_Room * 11 + p.y * 5 + p.x * 3), .4 * sin(_Room * 9 + p.z * 4), cos(_Room * 10 + p.y * 4 + p.z * 3)) * (loose * .002 * g);
    p.xz += _Wind.xz * (g * (.040 * high * high + give)); p.y -= bough_state(number).r * t * t; return p + shiver;
}
// What hangs `down` metres under a bough swings a degree and a half behind it, softly.
float3 swung(float3 rest, float down) { float x = .026 * down * gust_(rest, .45); return float3(_Wind.x * x, 0, _Wind.z * x); }

// ---- what hangs there. One model for the calm evening and for the height of the show: whatever a light is, the pattern alone says how bright.
#define SWAG 0      /* small warm points, draped from bough tip to bough tip in tiers */
#define ROPE 1      /* two dense garlands that wind up to the star between the tiers */
#define INNER 2     /* swags deeper in the tree */
#define DROP 3      /* short strands under the tips, like icicles */
#define NET 5       /* thousands of tiny points on the outermost needles: dark until a pattern wants them, they carry the pictures */
#define LANTERN 6   /* ribbed glass with a light inside, in rows under the garlands */
#define GLOBE 7     /* clear glass with a light inside */
#define LAMP 8      /* the warm lanterns round the stage and on the rim: whatever the garlands play, they burn */
struct Bulb { float turn, high, along, thread, seed; int kind; };   // turns round the tree 0..1; height 0..1; along its string 0..1; which string

float4 _Show;                 // the pattern that goes, the one that comes, how far it has come, how bright
float4 _Age;                  // seconds of each at its own pace; z beat of the stage 0..1 (falls after each), w bass 0..1
float4 _Climb;                // x how far up the tree is lit (1 all of it), y softness, z the number of the count
float4 _TreeYear;             // the last two digits of the year that is shown, each and one more (TheYear.cs sets it for all shaders; nothing: 27)
float4 _Paint[8]; float4 _Paint2[8];           // a family of tones (own_ tells how), or w of the first 1: each pattern's own
float hump(float x, float w) { x = saturate(1 - abs(x) / w); return x * x * (3 - 2 * x); }
float wrap(float x) { return x - floor(x + .5); }              // the short way round, -.5 to .5
float ease(float x) { x = saturate(x); return x * x * (3 - 2 * x); }
// ---- colour. Every light of every kind is one point of a picture on the cone: it can have any colour at any moment, and none of its own.
// ONE PICTURE, ONE FAMILY: three to five tones and an accent, never the whole circle. Linear light.
#define GOLD float3(1.05, .43, .072)
#define CHAMPAGNE float3(1.10, .62, .23)   /* (a little deeper than in the table: so many of them together must stay gold, not white) */
#define AMBER float3(1.05, .27, .03)
#define RUBY float3(.92, .022, .024)
#define WINE float3(.34, .006, .05)
#define ROSE float3(.92, .20, .26)
#define COPPER float3(.90, .24, .09)
#define PEARL float3(1, .90, .76)
#define EMERALD float3(.025, .52, .14)
#define PINE float3(.008, .20, .08)
#define MINT float3(.22, .88, .50)
#define TEAL float3(.015, .42, .46)
#define ICE float3(.42, .76, 1.10)
#define SAPPHIRE float3(.020, .10, .84)
#define NIGHT float3(.012, .035, .28)
#define VIOLET float3(.19, .075, .80)
#define PLUM float3(.17, .012, .24)
#define SHINE float3(1.15, .72, .32)   /* what glitters: white gold, never white */
// A family is told in eight: [0] the accent (w: 1 the pattern's own family, 0 the host's), [1] the ground (w: how many tones there are), [2..7] the tones (w: which share of
// the lamps has one of those so far, for the pictures in which every lamp chooses for itself). These are the patterns' own; a host's palette (GreatTreeLook.Palette) takes their place.
static const float4 own_[104] =
{
    float4(ICE * .8, 1), float4(WINE * .6, 4), float4(CHAMPAGNE, .25), float4(GOLD, .5), float4(COPPER, .75), float4(GOLD, 1), float4(GOLD, 1), float4(GOLD, 1),
    float4(SHINE, 1), float4(WINE, 6), float4(CHAMPAGNE, .14), float4(GOLD, .36), float4(AMBER, .46), float4(RUBY, .70), float4(EMERALD, .92), float4(PEARL, 1),
    float4(CHAMPAGNE, 1), float4(NIGHT, 6), float4(NIGHT, .17), float4(SAPPHIRE, .34), float4(VIOLET, .5), float4(PLUM, .67), float4(VIOLET, .84), float4(SAPPHIRE, 1),
    float4(SHINE, 1), float4(WINE, 5), float4(RUBY, .2), float4(ROSE, .4), float4(CHAMPAGNE, .6), float4(GOLD, .8), float4(COPPER, 1), float4(COPPER, 1),
    float4(SHINE, 1), float4(WINE, 5), float4(RUBY, .2), float4(ROSE, .4), float4(CHAMPAGNE, .6), float4(GOLD, .8), float4(COPPER, 1), float4(COPPER, 1),
    float4(.86, .88, .90, 1), float4(NIGHT, 3), float4(NIGHT * .8, .33), float4(SAPPHIRE * .42, .67), float4(TEAL * .45, 1), float4(TEAL * .45, 1), float4(TEAL * .45, 1), float4(TEAL * .45, 1),
    float4(SHINE, 1), float4(WINE, 4), float4(RUBY, .25), float4(CHAMPAGNE * .62, .5), float4(EMERALD * 1.15, .75), float4(CHAMPAGNE * .62, 1), float4(CHAMPAGNE, 1), float4(CHAMPAGNE, 1),
    float4(ICE, 1), float4(NIGHT * .75, 1), float4(GOLD, 1), float4(GOLD, 1), float4(GOLD, 1), float4(GOLD, 1), float4(GOLD, 1), float4(GOLD, 1),
    float4(CHAMPAGNE, 1), float4(WINE, 2), float4(RUBY, .5), float4(ROSE, 1), float4(ROSE, 1), float4(ROSE, 1), float4(ROSE, 1), float4(ROSE, 1),
    float4(PEARL, 1), float4(NIGHT * .5, 4), float4(MINT * .9, .25), float4(TEAL * 1.4, .5), float4(SAPPHIRE, .75), float4(VIOLET, 1), float4(VIOLET, 1), float4(VIOLET, 1),
    float4(SHINE, 1), float4(WINE, 6), float4(CHAMPAGNE, .14), float4(GOLD, .36), float4(AMBER, .46), float4(RUBY, .70), float4(EMERALD, .92), float4(PEARL, 1),
    float4(SHINE, 1), float4(WINE * .2, 6), float4(.05, 0, .02, .1), float4(.22, .004, .02, .3), float4(.66, .02, .02, .5), float4(.98, .13, .015, .7), float4(1.10, .36, .05, .9), float4(1.15, .66, .22, 1),
    float4(1.35, .98, .50, 1), float4(PLUM, 6), float4(RUBY, .17), float4(PLUM, .34), float4(VIOLET, .5), float4(SAPPHIRE, .67), float4(VIOLET, .84), float4(PLUM, 1)
};
// Round a family softly; along it from the first to the last; one of it by chance.
float3 cyc(float x, float4 p[8]) { float n = p[1].w; x = frac(x) * n; float i = min(floor(x), n - 1), j = i + 1 < n ? i + 1 : 0; return lerp(p[2 + (int)i].rgb, p[2 + (int)j].rgb, ease(x - i)); }
float3 ramp(float x, float4 p[8]) { float n = p[1].w - 1; if (n < 1) return p[2].rgb; x = saturate(x) * n; float i = min(floor(x), n - 1); return lerp(p[2 + (int)i].rgb, p[3 + (int)i].rgb, ease(x - i)); }
float3 pick(float r, float4 p[8]) { return r < p[2].w ? p[2].rgb : r < p[3].w ? p[3].rgb : r < p[4].w ? p[4].rgb : r < p[5].w ? p[5].rgb : r < p[6].w ? p[6].rgb : p[7].rgb; }
float3 cyc4(float x, float3 a, float3 b, float3 c, float3 d) { x = frac(x) * 4; float f = ease(frac(x)); return x < 1 ? lerp(a, b, f) : x < 2 ? lerp(b, c, f) : x < 3 ? lerp(c, d, f) : lerp(d, a, f); }
// Noise that closes round the tree and never stands still.
float sea(float a, float y, float t, float k)
{
    float s, c; sincos(a * TAU, s, c); float v = 0, amp = 1, all = 0; [unroll] for (int o = 0; o < 3; o++) { float f = k * .35 * pow(1.8, o); v += amp * sin(c * f + 1.7 * sin(y * f * 1.3 + t * .6 + o) + t * .45) * cos(s * f + 1.5 * cos(c * f * .8 - t * .5) + y * f * 1.1 + o * 2.1); all += amp; amp *= .55; } return v / all;
}

// The ten digits, five by seven, a row a number, the top row first.
static const int glyphs[70] = { 14,17,17,17,17,17,14, 4,12,4,4,4,4,14, 14,17,1,6,8,16,31, 14,17,1,6,1,17,14, 2,6,10,18,31,2,2, 31,16,30,1,1,17,14, 6,8,16,30,17,17,14, 31,1,2,4,4,8,8, 14,17,17,14,17,17,14, 14,17,17,15,1,2,12 };
// x what is lit, y that and a dark edge a lamp wide round it, both soft: the digits travel, and nothing may flicker at their rims.
float2 dot57(int d, float2 q)
{
    float2 c = q * float2(5, 7) - .5; if (c.x <= -1 || c.x >= 5 || c.y <= -1 || c.y >= 7) return 0; float sum = 0;
    [unroll] for (int j = 0; j < 2; j++) [unroll] for (int i = 0; i < 2; i++)
    {
        int2 k = int2(floor(c)) + int2(i, j); if (k.x < 0 || k.x > 4 || k.y < 0 || k.y > 6) continue; int row = glyphs[clamp(d, 0, 9) * 7 + 6 - k.y]; float2 f = 1 - abs(c - k); sum += ((row >> (4 - k.x)) & 1) * saturate(f.x) * saturate(f.y);
    }
    return float2(smoothstep(.30, .56, sum), smoothstep(.02, .26, sum));
}
// What is written goes round the tree, in four copies, so that it is read from everywhere; the tree stands, the light travels: it comes in from the right and goes off to the
// left, evenly, and at the same place for everybody (a whole number of quarters fits into the room's wrapped clock). `pace` in turns a second; metres from the middle of the nearest copy.
#define PACE_COUNT .0555420 /* eighteen seconds a turn */
#define PACE_YEAR .0416870 /* twenty-four */

// Each pattern is a phrase: it gathers, rises, reaches the star at `hit`, the star answers, sparks run down, and it is quiet again at `phrase`
// (seconds; GreatTreeLook.Phrase has the same two rows for the star itself).
static const float phrase_[16] = { 12, 12, 10.4, 12, 11, 12, 12, 11, 8.4, 12, 11, 12, 14, 1, 999, 999 };
static const float hit_[16] = { 7.6, 8.4, 7.2, 8.2, 7.6, 8.0, 8.4, 7.4, 6.6, 8.0, 7.8, 8.0, 5.2, 99, 999, 999 };

#define WHITE float3(1, .80, .52)
float flash(Bulb b, float t, float often) { float slot = t * .8 + b.seed * 17, k = floor(slot), f = frac(slot); return step(1 - often, h1(k * 7.13 + b.seed * 311)) * exp(-f * 6) * smoothstep(0, .05, f); }
float radius_(float high) { return TREE_WIDE * pow(saturate(1 - (high * TREE_TALL - 1.8) / 14.2), 1.06) + .05; }   // GreatTreeForm.Envelope

// What the star sends back: sparks down the veil, the drops and the glass, `s` seconds after it was reached.
float answer(Bulb b, float s) { if (s <= 0) return 0; float down = 1 - b.high, x = s * .46 - down - .10 * b.seed; return x < 0 ? 0 : exp(-x * 9) * (b.kind == NET ? step(.62, b.seed) * 1.2 : .9); }

// A six-armed flake of radius 1 at q: a stem and one pair of twigs on every arm (the points lie a hand apart: finer would blur).
float flake6(float2 q)
{
    float r = length(q), a = atan2(q.y, q.x) / TAU * 6; a = (frac(a) - .5) / 6 * TAU; float2 u = float2(cos(a), abs(sin(a))) * r; float s = smoothstep(.070, .045, u.y) * step(u.x, 1); float2 v = u - float2(.58, 0); float d = abs(dot(v, float2(-.866, .5))); return max(s, smoothstep(.070, .045, d) * step(0, v.x) * step(u.y, .30));
}

float round_(Bulb b, float pace) { return wrap((b.turn + _Room * pace) * 4) / 4 * TAU * radius_(b.high); }
float2 year_(Bulb b)
{
    int2 d = _TreeYear.x > .5 ? int2(_TreeYear.xy - .5) : int2(2, 7); float x = round_(b, PACE_YEAR), y = b.high * TREE_TALL; return max(max(dot57(2, float2((x + 1.75) / 1.6, (y - 6.9) / 3.1)), dot57(0, float2((x - .15) / 1.6, (y - 6.9) / 3.1))), max(dot57(d.x, float2((x + 2.15) / 1.95, (y - 3.0) / 3.4)), dot57(d.y, float2((x - .20) / 1.95, (y - 3.0) / 3.4))));
}
// Any number from 59 to 1: single ones as large as the tree allows, ten a little smaller, those above it (the last minute) smaller still.
float2 number_(Bulb b, int n)
{
    if (n < 1) return 0; float x = round_(b, PACE_COUNT), y = b.high * TREE_TALL; if (n < 10) return dot57(n, float2((x + 1.6) / 3.2, (y - 3.0) / 6.8));
    float w = n == 10 ? 1.85 : 1.55, y0 = n == 10 ? 3.0 : 3.4, tall = n == 10 ? 6.0 : 4.4; return max(dot57(n / 10, float2((x + w + .14) / w, (y - y0) / tall)), dot57(n % 10, float2((x - .14) / w, (y - y0) / tall)));
}
// How bright a kind of light is in the picture, never which colour: glass a little more, the net of points on the needles thinned out.
float kind_(Bulb b) { return b.kind == LANTERN ? 1.2 : b.kind == GLOBE ? 1.1 : b.kind == NET ? step(.10, b.seed) * .9 : b.kind == INNER ? .85 : b.kind == DROP ? .95 : b.kind == ROPE ? 1.1 : 1; }
// The colour field of pattern `id` at one place of the cone, `t` seconds after it began. It is all in motion: seen for two seconds every place has changed.
float3 field(int id, Bulb b, float t, float4 p[8])
{
    float h = b.high, a = b.turn, seed = b.seed, seed2 = h1(b.seed * 611.3 + b.thread * 7.7), P = phrase_[id], n = floor(t / P), u = t - n * P;
    if (id == 0)                                                                              // the quiet evening: gold, champagne and copper drift through one another; one lamp in fourteen is a cool pearl; a slow swell climbs
    {
        float v = sea(a, h * 1.8, t * .4, 3), sn = sin(t + seed * 50), swell = u / 7.6 - h * .92 - .08; return (seed2 > .93 ? p[0].rgb : cyc(.33 * v + .12 * sin(t * .25 + seed * TAU) + .2, p)) * (.60 + .28 * sn * sn + .2 * v + .5 * exp(-swell * swell * 26)) + SHINE * (1.1 * flash(b, t * 1.25, .04));
    }
    if (id == 1 || id == 10)                                                                  // every lamp by itself, but all out of one casket: much gold, some ruby and emerald, a little pearl
    {
        float pace = t * (.22 + .25 * seed2) + seed * 9, k = floor(pace), f = ease((pace - k) / .35), sn = sin(t * 1.5 + seed * 40); float3 c = lerp(pick(h1(k - 1 + seed * 57), p), pick(h1(k + seed * 57), p), f) * (.70 + .35 * sn * sn);
        if (id == 1) { float rise = ease(u / 8.4) * (1 - .75 * ease((u - 9.2) / 2.6)); return c + SHINE * (1.3 * flash(b, t * 1.4, .06 + .16 * rise * rise)); }
        // Sparks of gold leap from tip to tip; where they land the lamps' own colours wake and glow on.
        float heat = 0, glow = 0; [unroll] for (int q = 0; q < 10; q++) { float leg = t * 1.15 + q * .29, i = floor(leg), g = smoothstep(.05, .85, frac(leg)); float2 y = float2(h1(i * 3.1 + q * 17), .06 + .86 * h1(i * 5.7 + q * 29)), z = float2(h1((i + 1) * 3.1 + q * 17), .06 + .86 * h1((i + 1) * 5.7 + q * 29)), m = float2(y.x + wrap(z.x - y.x) * g, lerp(y.y, z.y, g) + .10 * g * (1 - g) * 4), d = float2(wrap(a - m.x) * TAU * radius_(h), (h - m.y) * TREE_TALL), d2 = float2(wrap(a - y.x) * TAU * radius_(h), (h - y.y) * TREE_TALL); heat += exp(-dot(d, d) * 3.2); glow += exp(-dot(d2, d2) * .26) * exp(-frac(leg) * 1.5); }
        return c * (.42 + .95 * saturate(glow)) + SHINE * (1.5 * saturate(heat) + .9 * flash(b, t * 1.25, .04));
    }
    if (id == 2)                                                                              // liquid light: night, sapphire, violet and plum run into each other, sparks of champagne strewn where they are brightest
    {
        float v = sea(a, h * 2.6, t, 4), w = sea(a + .3, h * 1.9 + 4, t * .8, 3); return cyc(.5 + .42 * v + t * .018, p) * (.55 + ease(.5 + .8 * w)) + p[0].rgb * (1.15 * step(.80, seed2) * ease((v + .35 * w - .18) / .40) * (.55 + .45 * sin(t * 1.3 + seed * 60)));
    }
    if (id == 3)                                                                              // the spiral to the star: ruby over rose to gold winds up the tree behind a front of white gold
    {
        float front = u / 7.2, first = front - (b.kind == ROPE || b.kind == LANTERN ? b.along : h), head = step(0, first) * exp(-first * 15) * step(front, 1.35), x = h * 1.5 + a * 2 - t * .16 + .02 * sin(a * TAU * 3 + t * .7), sn = sin((x * 5 - t * .12) * 3.14159); return cyc(x * .5, p) * (.62 + .55 * sn * sn + .5 * head) + SHINE * (.75 * head + 1.1 * flash(b, t * 1.25, .03));
    }
    if (id == 4)                                                                              // waves: the same family climbs in wide waves, a brighter crest in every one
    {
        float x = h * .85 - a - t * .085 + .04 * sin(a * TAU * 3 + t * .7), crest = frac(h * 2.2 + .06 * sin(a * TAU * 2 + t * .4) - t * .30); return cyc(x, p) * (.48 + .85 * crest * crest * crest) + SHINE * (.45 * pow(crest, 22) + 1.1 * flash(b, t * 1.25, .03));
    }
    if (id == 5)                                                                              // pearl falls through night, sapphire and teal; snowflakes as pictures sink round the tree
    {
        float v = sea(a, h * 2.2, t * .5, 4), lane = floor(a * 36), fall = frac(h + t * (.13 + .06 * h1(lane)) + h1(lane * 1.7) * 5), tail = exp(-fall * 9) * ease(fall / .02) * step(.42, h1(lane * 3.3)), pic = 0;
        [unroll] for (int k = 0; k < 4; k++) { float sink = frac(t / 19 + k * .381), y = 11.6 - sink * 8.8, turn = k * .25 + .02 * sin(t * .4 + k), wide = min(1.55, radius_(y / TREE_TALL) * .62 + .10); float2 q = float2(wrap(a - turn) * TAU * radius_(h), h * TREE_TALL - y) / wide; if (dot(q, q) < 1.2) { float w = t * .16 + k; q = float2(q.x * cos(w) - q.y * sin(w), q.x * sin(w) + q.y * cos(w)); pic = max(pic, flake6(q) * smoothstep(0, .06, sink) * smoothstep(1, .92, sink)); } }
        return ramp(.5 + .5 * v, p) * (lerp(.34, 1, p[0].w) * (1 - .7 * pic)) + p[0].rgb * (1.1 * tail * (1 - pic) + .85 * pic) + (p[0].w > .5 ? ICE : p[0].rgb) * (1.1 * flash(b, t * 1.25, .05));
    }
    if (id == 6)                                                                              // ruby, champagne, emerald, champagne wind up in wide ribbons, a fine seam of gold between them
    {
        float x = a * 4 + h * 4.8 - t * .60, k = floor(x), f = x - k, m = min(f, 1 - f) / .045, c = fmod(k, p[1].w); c += c < 0 ? p[1].w : 0; return p[2 + (int)(c + .5)].rgb * (.50 + .70 * sin(f * 3.14159)) + SHINE * exp(-m * m);
    }
    if (id == 7)                                                                              // two comets of gold and two of ice go round over a deep blue night
    {
        float3 c = p[1].rgb; [unroll] for (int k = 0; k < 4; k++) { float d = k % 2 == 0 ? 1 : -1, hx = frac(t / 5.2 + k * .25) * 1.15, w = d * hx / 1.15 * 2 + k * .25, back = frac((w - a) * d), dh = abs(hx - h - back * .575), seam = ease(back / .035) * ease((1 - back) / .35); c += (d > 0 ? p[2].rgb : p[0].rgb) * (1.7 * seam * exp(-dh * 17) * exp(-back * 2)) + PEARL * (1.2 * exp(-dh * 24) * exp(-back * 18) * ease(back / .02)); } return c + CHAMPAGNE * (.8 * flash(b, t * 1.25, .03));
    }
    if (id == 8)                                                                              // a heart of ruby and rose with a rim of champagne on three sides of it; every beat goes out through the whole tree
    {
        float at = u - 2.1 * floor(u / 2.1), beat = exp(-pow((at - .30) / .15, 2)) + .7 * exp(-pow((at - .70) / .19, 2)), big = 1.75 + .24 * beat + .08 * floor(u / 2.1); float2 q = float2(wrap(a * 3 + .12) / 3 * TAU * radius_(h), h * TREE_TALL - 6.4) / big; q.y -= .02; float2 g = float2(abs(q.x), q.y - .80 * sqrt(abs(q.x))); float r = length(g * float2(1, 1.12)), in_ = smoothstep(1.04, .96, r), rim = exp(-pow((r - .98) * 9, 2)), out_ = exp(-pow((length(q) * .46 - (at - .24) * 1.75) * 4, 2)) * exp(-max(0, at - .24) * 1.3) * step(.24, at), v = sea(a, h * 2.4, t * .5, 4);
        return (p[1].rgb * (.95 + .35 * v) + p[3].rgb * (.55 * out_)) * (1 - in_) * (1 - .6 * rim) + lerp(p[2].rgb, p[3].rgb, .30 + .25 * sin(q.y * 3 - t * 1.4)) * (in_ * (.70 + .75 * beat)) + p[0].rgb * (rim * (1.05 + .4 * beat)) + SHINE * (.7 * flash(b, t * 1.25, .02) * (1 - in_));
    }
    if (id == 9)                                                                              // northern lights: curtains fold and unfold, mint below, violet at the top
    {
        float fold = a + .05 * sin(t * .6 + h * 4) + .03 * sin(t + h * 9), v = .5 + .5 * sea(fold, t * .35 + h * .6, t * .5, 7), d = .5 + .5 * sin(fold * TAU * 8 + t * .9 + 3 * sin(fold * TAU * 2)), c = ease((v - .28) / .42) * (.45 + .95 * d * d); return ramp(h * 1.05 + .18 * (v - .5), p) * (.14 + 1.35 * c) + p[1].rgb + p[0].rgb * (.9 * flash(b, t * 1.25, .03));
    }
    if (id == 11)                                                                             // to the stage: a fire from wine to gold that the bass drives up from the foot; every beat throws a crest of sparks to the star
    {
        float v = sea(a, h * 2.4 - t * 1.1, t * 1.6, 6), late = 1 - _Age.z, x = saturate(.70 + .62 * _Age.w - h * .95 + .40 * v + .08 * _Age.z), run = hump(h - late * 1.25, .13) * smoothstep(0, .12, 1 - late), up = frac(h - t * .30 + seed); return ramp(x, p) * lerp(.10 + 1.1 * x, 1, p[0].w) + SHINE * (1.2 * step(.95, seed2) * exp(-up * 9) + .9 * run * step(.55, seed));
    }
    if (id == 13)                                                                             // the count, any number from 59 to 1, in warm gold on a deep night; `t` is how old the second is
    {
        int d = (int)(_Climb.z + .5); float2 l = number_(b, d); float ring_ = exp(-pow((h - (1 - t * 1.4)) * 7, 2)) * exp(-t * 2.5), last = d > 10 ? .55 : 1;
        return ((NIGHT * .9 + SAPPHIRE * (.10 + .34 * exp(-t * 3) + .5 * ring_)) * (1 - .97 * l.y) + float3(1.3, 1.0, .58) * (l.x * (.95 + .9 * exp(-t * 2.6)) * (b.kind == NET || b.kind <= INNER ? 1.1 : .5))) * last;
    }
    {                                                                                         // the year, twenty over twenty-seven, on three sides: written in champagne on ruby, plum, violet and sapphire
        float write = ease((u - .6) / 4.2) * 1.05, off = ease((u - 11) / 2.2), stays = step(h + .05 * seed, write) * (1 - step(seed, off)); float2 l = year_(b) * stays; float now = l.x, pen = l.x * exp(-pow((h - write) * 26, 2)) * step(u, 5), v = sea(a, h * 2.2, t * .9, 4);
        return cyc(.10 + .30 * h + .16 * v + t * .012, p) * ((.62 + .30 * v) * (1 - .97 * l.y)) + p[0].rgb * (now * (1.15 + .15 * sin(t * 2 + h * 7)) * (b.kind == NET ? 1 : .55)) + SHINE * (.8 * pen);
    }
}
// What one light shines at: the field, how bright its kind is, and what ends every phrase (the lamps rise in their own colour; white gold only in the sparks between them).
float3 play(int id, Bulb b, float t, float4 p[8])
{
    if (b.kind == LAMP) return float3(1, .50, .15) * (.80 + .16 * n1(t * 2.3 + b.seed * 77)); float3 c = field(id, b, t, p); if (id >= 12) return c * (b.kind == LANTERN || b.kind == GLOBE ? .95 : 1.16);
    float P = phrase_[id], n = floor(t / P), u = t - n * P, s = u - hit_[id], what = fmod(n, 3), down = what > .5 && what < 1.5 ? answer(b, s) : 0, up = what > 1.5 && s > 0 ? exp(-max(0, s * 1.5 - b.high) * 3.2) * step(b.high, s * 1.5) : 0;
    return c * (1.22 * kind_(b) * (1 + .7 * up + .55 * down)) + SHINE * (step(.72, b.seed) * (.7 * up + .9 * down));
}
// ---- the finale after the count: 47 seconds, one timetable for light, sound, sparks and fire (GreatTreeFinale.cs and sounds.py hold the same times).
#define F_BLOW 1.0
#define F_RISE 1.3
#define F_TOP 9.8
#define F_STAR 10.35
#define F_MUSIC 12.4
#define F_BEAT .47
#define F_PART 7.52
#define F_LAST 42.48
// Three comets of gold run up round the tree, three times round, faster and faster: how far they are, where (turns, metres), and when they pass a height.
float comet_u(float t) { return saturate((t - F_RISE) / (F_TOP - F_RISE)); }
float comet_y(float u) { return 1 + 15.6 * pow(max(u, 1e-5), 1.12); }
float comet_turn(float u, float k) { return k / 3 + 3 * pow(max(u, 1e-5), 1.7); }
float comet_when(float y) { return F_RISE + (F_TOP - F_RISE) * pow(max(saturate((y - 1) / 15.6), 1e-5), 1 / 1.12); }
float3 climb_(float x) { x = saturate(x) * 4; return x < 1 ? lerp(WINE * 1.5, RUBY, ease(x)) : x < 2 ? lerp(RUBY, COPPER, ease(x - 1)) : x < 3 ? lerp(COPPER, GOLD, ease(x - 2)) : lerp(GOLD, CHAMPAGNE, ease(x - 3)); }
float3 pour_(float x) { x = saturate(x) * 3; return x < 1 ? lerp(float3(.10, .05, .01), float3(.75, .26, .03), ease(x)) : x < 2 ? lerp(float3(.75, .26, .03), GOLD, ease(x - 1)) : lerp(GOLD, float3(1.25, .90, .50), ease(x - 2)); }
// Ruby over rose and champagne to gold and back: what the star pours out, and what the evening begins with again.
float3 silk_(Bulb b, float t) { float x = b.high * .62 - b.turn - t * .075 + .04 * sin(b.turn * TAU * 3 + t * .7), sn = sin((x * 5 - t * .12) * 3.14159), y = frac(x) * 5, f = ease(frac(y)); float3 c = y < 1 ? lerp(RUBY, ROSE, f) : y < 2 ? lerp(ROSE, CHAMPAGNE, f) : y < 3 ? lerp(CHAMPAGNE, GOLD, f) : y < 4 ? lerp(GOLD, COPPER, f) : lerp(COPPER, RUBY, f); return c * (.62 + .55 * sn * sn); }
float3 year27(Bulb b, float t) { float2 l = year_(b); float v = sea(b.turn, b.high * 2.2, t * .9, 4), x = frac(.10 + .30 * b.high + .16 * v + t * .012) * 6, f = ease(frac(x)); float3 c = x < 1 ? lerp(RUBY, PLUM, f) : x < 2 ? lerp(PLUM, VIOLET, f) : x < 3 ? lerp(VIOLET, SAPPHIRE, f) : x < 4 ? lerp(SAPPHIRE, VIOLET, f) : x < 5 ? lerp(VIOLET, PLUM, f) : lerp(PLUM, RUBY, f); return c * ((.46 + .22 * v) * (1 - .97 * l.y)) + float3(1.35, .90, .40) * (l.x * (1.15 + .15 * sin(t * 2 + b.high * 7)) * (b.kind == NET ? 1 : .55)); }
// One of the four pictures, m seconds after the music has begun; the sky over it takes the same family (TreeSky).
float3 picture(int part, Bulb b, float m)
{
    float h = b.high, a = b.turn;
    if (part == 0) { float x = h * 2.6 - m * .70 + .25 * sin(a * TAU * 2 + m * .6), k = floor(x), f = x - k, e = (1 - f) / .06; return cyc4(k / 4 + .10 * ease((f - .7) / .3), RUBY, GOLD, WINE, CHAMPAGNE) * (.50 + .75 * pow(f, 1.4)) + SHINE * (.55 * exp(-e * e)); }                                                                       // ruby, gold, wine and champagne climb in bands
    if (part == 1) { float u = frac(a * 2 + h * 2.3 - m * .42), d = frac(-a * 2 + h * 2.3 - m * .42), one = ease(u / .10) * ease((.48 - u) / .16), two = ease(d / .10) * ease((.48 - d) / .16); return NIGHT * 1.1 + VIOLET * (1.15 * one) + ICE * two + PEARL * (.75 * one * two); }                                                      // two spirals, violet and ice, against each other over the night
    if (part == 2) { float lane = floor(a * 52), drop = frac(h + m * (.26 + .12 * h1(lane + 3.1)) + h1(lane * 1.7) * 5), f = exp(-drop * 3.4) * ease(drop / .02); return PINE * (1 - .6 * f) + pour_(1 - drop * 1.1) * (.10 + 1.15 * f); }                                                                                                 // a golden waterfall down the green of the fir
    return year27(b, m * 1.25) * 1.12;                                                                                                                                                                                                                                                                                                     // the year in champagne
}
float3 finale(Bulb b, float t)
{
    float y = b.high * TREE_TALL, net = b.kind == NET ? step(.10, b.seed) * .9 : 1; if (t < F_BLOW) return 0;                       // black, and nothing to be heard
    float blow = t - F_BLOW; if (b.kind == LAMP) return float3(1, .50, .15) * (.95 + 1.6 * exp(-blow * 1.8)); float bright = 1.14 * (b.kind == LANTERN ? 1.2 : b.kind == GLOBE ? 1.1 : net);
    // The blow bursts out at the foot; then every lamp the comets pass flares up in its own tone and stays alight: wine below, over ruby, copper and gold to champagne at the top.
    float when = comet_when(y), u = comet_u(when), speed = 3 * 1.7 * pow(max(u, 1e-4), .7) / (F_TOP - F_RISE), ahead = frac((b.turn - comet_turn(u, 0)) * 3) / 3, since = t - when - min(.55, ahead / max(speed, .05)) - .12 * b.seed, on = step(0, since), flare = on * exp(-max(since, 0) * 3.2);
    float3 c = climb_(b.high * 1.02 + .06 * (b.seed - .5)) * (on * (1 - exp(-max(since, 0) * 9)) + 1.3 * flare) + SHINE * (.75 * flare) + GOLD * (1.5 * exp(-blow * 2.4) * exp(-max(0, y - 1.2) * .8)) + WINE * (.35 * ease(blow / 3));
    if (t < F_STAR) return c * bright * lerp(1, .07, ease((t - F_TOP + .08) / .20));          // they meet at the top: half a breath of nothing
    // The star: its light pours down over everything, and every lamp keeps its colour in it.
    float s = t - F_STAR, x0 = s * 1.25 - (1 - b.high), pour = x0 < 0 ? 0 : exp(-x0 * 1.9), twinkle = flash(b, t * 1.75, .05); float3 lit = silk_(b, t) * ((1.05 + .9 * pour) * step(0, x0)) + SHINE * (.45 * pour + .9 * twinkle);
    if (t < F_MUSIC) return lit * bright;
    // Four pictures to four times four bars; each lamp goes over from one to the next by itself, from the foot up.
    float m = t - F_MUSIC, part = min(3, floor(m / F_PART)), v = m - part * F_PART, beat = floor(m / F_BEAT), pulse = t < F_LAST ? exp(-(m / F_BEAT - beat) * 3.0) : 0, over = part > 0 ? ease((v / .7 * 1.4 - b.high * .6 - b.seed * .35) / .25) : 1;
    c = picture((int)part, b, m); if (over < 1) c = lerp(picture((int)part - 1, b, m), c, over); c = lerp(lit, c, ease(m / .5)); c = c * (1 + .20 * pulse) + SHINE * (1.0 * twinkle);
    if (t < F_LAST) return c * bright;
    // The last chord: everything breathes in once, in its own colours, then the year grows quiet in the evening's gold.
    float after = t - F_LAST, sea_ = sea(b.turn, b.high * 1.8, t * .4, 3), rest_ = ease((after - 1.2) / 2.6); float3 rest = year27(b, m * 1.25) * .55 + cyc4(.33 * sea_ + .12 * sin(t * .25 + b.seed * TAU) + .2, CHAMPAGNE, GOLD, COPPER, GOLD) * (.45 + .11 * sea_); return (lerp(c * (1 + .15 * exp(-after * 1.7)) + SHINE * (.22 * exp(-after * 1.7) * step(.5, b.seed)), rest, rest_) + SHINE * (.6 * flash(b, t * 1.5, .08))) * bright;
}
// The small show, forty seconds every ten minutes: the star, three of the finale's pictures to three times the tune, the star again (sounds: tree_show).
float3 small_show(Bulb b, float t) { return t < 3.4 ? finale(b, F_STAR + 1.9) * (1 - .75 * ease(t / 3)) : t < 6 ? finale(b, F_STAR + (t - 3.4) * .78) : t < 28.56 ? finale(b, F_MUSIC + t - 6) : finale(b, F_LAST + t - 28.56); }
float3 pattern(int id, Bulb b, float t, float4 p[8])
{
    if (id == 14) return finale(b, t); if (id == 15) return small_show(b, t); if (p[0].w > .5 && id < 13) { [unroll] for (int k = 0; k < 8; k++) p[k] = own_[id * 8 + k]; } return play(id, b, t, p);
}
#endif
