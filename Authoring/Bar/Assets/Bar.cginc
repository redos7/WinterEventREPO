// The bar's surfaces, the same rules as Authoring/Bar/look.py: what is changed here is changed there. The room's light was worked out beforehand and lies in the corners of the
// shapes; what the game's own lamps add (a sparkler, a guest's torch) comes on top by the ordinary way, so the bar's few real lamps are taken off again where they are counted already.
#ifndef BAR_LOOK
#define BAR_LOOK
#include "UnityCG.cginc"
#define TAU 6.28318530718

sampler2D _Sheet, _Ferns, _Round;     // labels and pictures; frost; all round the room (the root of an eighth of it)
float4 _BarTime;                      // x the room's seconds, y how the fire flickers (about 1), z how the neon burns, w its other tube
float4x4 _BarIn;                      // from the world into the estate's metres
float4 _RoundEye, _RoundLow, _RoundHigh;
float4 _RealAt[3], _RealColour[3];    // the bar's own lamps: where and how far, colour (what of them is baked already)
float4 _Out;                          // x 1: out of doors, y how bright its windows are, z guests seen through them (how many)
float4 _Shapes[24];                   // guests within, for whoever looks in from outside: feet, height
float4 _Lit;                          // light of its own for a thing that moves (w 1: use this)
float4 _Breath[6];                    // breath on the panes: where, how much
float4 _Show;                         // how far the dark is lifted for the game's picture: x the room, y the air, z the house from outside; w the glow round the sign (BarLook.Show; 0: nothing is lifted)

// The game's own grading presses the dark tones down to a seventh and leaves the bright ones: what was worked out for a plain screen is lifted against it, by its strongest channel, so that a colour
// stays the colour it is, and what is bright already stays as it is.
float lift(float3 c, float k) { float m = max(c.r, max(c.g, c.b)); return k > 0 ? max(m, 1 - exp(-k * m)) / max(m, 1e-4) : 1; }
float3 lifted(float3 c, float k) { return c * lift(c, k); }
// For the room's own surfaces: the same grading makes red and orange loud where they are lifted, so as far as a tone is lifted a little of its own grey is laid into it.
float _ShowPale;
float3 shown(float3 c, float k) { float g = lift(c, k); c *= g; return lerp(c, dot(c, float3(.2126, .7152, .0722)).xxx, _ShowPale * (1 - 1 / g)); }

float h2(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float n2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h2(i), h2(i + float2(1, 0)), f.x), lerp(h2(i + float2(0, 1)), h2(i + 1), f.x), f.y); }
// The estate's compass star: four long points, four short.
float star8(float2 p, float r)
{
    float a = atan2(p.y, p.x), d = length(p) + 1e-6, q = abs(frac(a / (TAU / 4) + .5) - .5) * 2, k = abs(frac(a / (TAU / 4)) - .5) * 2;
    float m = max(r * .17 / (.17 + q * 1.6), r * .55 * .17 / (.17 + k * 1.6)); return smoothstep(0, .10 * r, m - d + .05 * r);
}
void grain(float2 u, float s, out float ring, out float pore) { ring = n2(float2(u.x * 1.3 + s * 7, u.y * 21 + s * 3 + 2.2 * n2(float2(u.x * 1.9, s * 5)))); pore = n2(float2(u.x * 8 + s, u.y * 170)); }

// Relief in metres; only its slope counts.
float height(int k, float2 u, float2 e)
{
    if (k == 3) { float row = floor(u.y / .075); float2 q = float2(frac(u.x / .15 + .5 * fmod(abs(row), 2)), frac(u.y / .075)) - .5; float edge = min(.5 - abs(q.x), (.5 - abs(q.y)) * .5) * .15; return .0022 * smoothstep(.0012, .009, edge) + .0008 * n2(u * 26); }
    if (k == 6) { float2 q = frac(u / .30) - .5; float m = max(abs(q.x), abs(q.y)); return .010 * smoothstep(.46, .42, m) * smoothstep(.36, .39, m) + .016 * star8(q, .36) * (1 - min(1, length(q) * 1.6)) + .006 * smoothstep(.10, .06, length(abs(q) - .5)); }
    if (k == 0 || k == 8 || k == 28) { float ring, pore; grain(u, e.x * .37, ring, pore); return .00016 * pore + .00022 * ring; }
    if (k == 16 || k == 2) return .00035 * n2(u * 190);
    if (k == 26) { float row = floor(u.y / .068); float2 q = float2(frac(u.x / .22 + .5 * fmod(abs(row), 2)), frac(u.y / .068)) - .5; float edge = min((.5 - abs(q.x)) * .22, (.5 - abs(q.y)) * .068); return .006 * smoothstep(.003, .009, edge) + .003 * n2(u * 40); }
    if (k == 25) return .0006 * n2(u * 30);
    if (k == 21) return .006 * n2(u * 9) + .002 * n2(u * 40);
    return 0;
}
bool carved(int k) { return k == 0 || k == 2 || k == 3 || k == 6 || k == 8 || k == 16 || k == 21 || k == 25 || k == 26 || k == 28; }

struct Skin { float3 colour; float polish, metal; float3 glow; };

float3 room_round(float3 at, float3 d, float rough)
{
    // The picture was taken from one place: a ray is followed to the wall it would meet, and looked for from there.
    float3 inv = 1 / (abs(d) < 1e-5 ? 1e-5 : d), a = (_RoundLow.xyz - at) * inv, b = (_RoundHigh.xyz - at) * inv, m = max(a, b); float t = max(min(m.x, min(m.y, m.z)), 0); d = normalize(at + d * t - _RoundEye.xyz);
    float2 uv = float2(atan2(d.z, d.x) / TAU, .5 + asin(clamp(d.y, -1, 1)) / (TAU / 2)); float3 c = tex2Dlod(_Round, float4(uv, 0, rough * 7)).rgb; return c * c * 8;
}

// How much of a guest stands between a frosted pane and the room's light, for whoever looks in.
float shapes(float3 at, float3 way)
{
    float dark = 0; int n = (int)_Out.z;
    [loop] for (int k = 0; k < n; k++)
    {
        float4 g = _Shapes[k]; float2 d = normalize(way.xz + 1e-5); float along = dot(g.xz - at.xz, d); if (along < .05) continue; float t = along / max(length(way.xz), 1e-3); float3 p = at + way * t; float soft = .07 + along * .10;
        float side = length(p.xz - g.xz), up = p.y - g.y, tall = g.w; float body = smoothstep(.25 + soft, .25 - soft, side) * smoothstep(tall * .80 + soft, tall * .80 - soft, up), crown = smoothstep(.17 + soft, .17 - soft, length(float2(side, up - tall * .84))); dark = max(dark, max(body, crown) / (1 + along * .55));
    }
    return dark;
}

// Who comes shows in the frosted glass of a door before it swings: a soft figure where he would be seen through it, sharp and dark close to the pane, wide and faint two metres off, gone at four. Only
// the doors' own material has these numbers (BarLook.Shadow: 0 switches it off); everything else skips it.
float4 _Figures[6], _Figure;           // feet and height of the nearest guests; how many, how dark; z 1: they themselves (`folk`), not the plain figures below
// The guests themselves behind the glass, drawn flat beforehand from where the eye is (BarFolk.shader) and looked up here at the pane's own place: the further he stands behind it, the wider and fainter.
sampler2D _BarFolk; float4x4 _FolkAt; float4 _FolkEye, _FolkSize;      // from the estate's metres into that picture; the eye, and how many of its points a metre is at one metre; one point of it
float folk(float3 at)
{
    float4 c = mul(_FolkAt, float4(at, 1)); float2 uv = float2(.5 + .5 * c.x / max(c.w, .01), .5 - .5 * c.y / max(c.w, .01)); float away = max(length(at - _FolkEye.xyz), .05), px = _FolkEye.w / away;
    float2 b = tex2Dlod(_BarFolk, float4(uv, 0, log2(max(1, .14 * px)))).xy + .06 * tex2Dlod(_BarFolk, float4(uv, 0, log2(max(1, .45 * px)))).xy; if (b.x < .001) return 0;
    float behind = max(0, b.y / b.x - away), soft = (.012 + behind * .050) * px, level = log2(max(1, soft)); float2 o = soft * .62 * _FolkSize.xy; float s = 2 * tex2Dlod(_BarFolk, float4(uv, 0, level)).x;
    s += tex2Dlod(_BarFolk, float4(uv + o, 0, level)).x + tex2Dlod(_BarFolk, float4(uv - o, 0, level)).x + tex2Dlod(_BarFolk, float4(uv + float2(o.x, -o.y), 0, level)).x + tex2Dlod(_BarFolk, float4(uv + float2(-o.x, o.y), 0, level)).x;
    return 1 - pow(1 - saturate(s / 6) * pow(saturate(1 - behind * .25), 1.15) * _Figure.y, 1.7);
}
float band(float x, float wide, float soft) { return smoothstep(wide + soft, wide - soft, abs(x)); }
#ifdef BAR_FOLK_ONLY
float figures(float3 at, float3 way) { return 0; }
#else
float figures(float3 at, float3 way)
{
    float dark = 0, flat = max(length(way.xz), 1e-3); float2 d = way.xz / flat;
    [loop] for (int k = 0; k < 6; k++)          // (a loop: unrolled, together with `folk`, it is too long a chain for the compiler's own stack)
    {
        float4 g = _Figures[k]; float along = dot(g.xz - at.xz, d), there = step(k + .5, _Figure.x) * step(.02, along) * step(along, 4); float3 p = at + way * (along / flat); float s = .022 + max(along, 0) * .075, side = dot(p.xz - g.xz, float2(-d.y, d.x)), up = (p.y - g.y) * 1.6 / g.w, both = abs(side);
        // As they are built: two short legs, a round trunk, arms at its sides, a neck, the great dome of the head.
        float legs = band(both - .105, .062, s) * band(up - .22, .24, s), trunk = band(side, .218, s) * band(up - .775, .375, s), arms = band(both - .300, .045, s) * band(up - .80, .27, s), neck = band(side, .15, s) * band(up - 1.14, .06, s), head = smoothstep(1 + s * 4, 1 - s * 4, length(float2(side / .245, (up - 1.315) / .215)));
        dark = max(dark, max(max(max(legs, trunk), max(arms, neck)), head) * there * pow(saturate(1 - along * .25), 1.4));
    }
    return 1 - pow(1 - dark * _Figure.y, 1.7);          // (harder than it looks here: what is lifted for the game's grading loses contrast)
}
#endif

// (dx, dy: how the four numbers of a corner change from one point of the screen to the next: taken before any branch, as the compiler wants it)
Skin skin(int k, float2 u, float2 e, float4 dx, float4 dy, float3 tint, float3 p, float3 n, float3 way, float face)
{
    Skin o; o.colour = tint; o.polish = .3; o.metal = 0; o.glow = 0; float time = _BarTime.x;
    [branch] if (k == 0 || k == 28)
    {
        float ring, pore; grain(u, e.x * .37, ring, pore); float m = lerp(.60, 1.28, ring) * lerp(.80, 1.06, smoothstep(.2, .6, pore)) * lerp(.82, 1.12, n2(float2(u.x * .8 + e.x, u.y * 5 + e.x * 3))); o.colour *= m * float3(1, lerp(1.04, .96, ring), 1); o.polish = k == 0 ? .74 : .25;
    }
    else if (k == 1) { float w = n2(float2(p.x * 21 + p.y * 17, p.z * 21 + p.y * 9)); o.colour *= lerp(.82, 1.06, w); o.polish = lerp(.80, .90, w); o.metal = 1; }
    else if (k == 2 || k == 16) { float nap = n2(u * 150); o.colour *= .62 + .5 * nap; o.polish = k == 2 ? .12 : .45; if (k == 2) o.colour += tint * (pow(1 - face, 2.5) * .9); }
    else if (k == 3)
    {
        float row = floor(u.y / .075), x = u.x / .15 + .5 * fmod(abs(row), 2); float2 q = float2(frac(x), frac(u.y / .075)) - .5; float edge = min((.5 - abs(q.x)) * .15, (.5 - abs(q.y)) * .075), joint = smoothstep(.0028, .0012, edge);
        o.colour = lerp(tint * lerp(.65, 1.25, h2(float2(floor(x), row))) * lerp(.75, 1.1, n2(u * 14)), float3(.10, .10, .085), joint); o.polish = lerp(.93, .2, joint);
    }
    else if (k == 4)
    {
        float w = n2(u * 3 + float2(9, 0)) * .6 + n2(u * 9) * .4, vein = abs(n2(float2(u.x * 1.7 + 3.1 * n2(u * 2.3), u.y * 1.7 + 2.7 * n2(float2(u.y * 2.1 + 5, u.x * 2.1)))) - .5), gold = smoothstep(.012, .001, vein) * smoothstep(.35, .7, n2(u * 1.1 + float2(4, 0)));
        o.colour = lerp(tint * lerp(.6, 1.5, w), float3(.55, .38, .16), gold); o.polish = .93;
    }
    else if (k == 5)
    {
        // Clear resin with fir and berries in it, lit from its edge: two depths of the same picture, so that they lie under the surface.
        float ic = n2(float2(u.x * 7, u.y * 18)) * .5 + n2(float2(u.x * 23, u.y * 40)) * .3, a = e.x, light = (.085 + .50 * exp(-a * 7) + .30 * exp(-(1 - a) * 9)) * e.y * lerp(.62, 1.25, ic); light *= .94 + .06 * sin(time * .7 + u.x * 2.1);
        float t = u.x / 1.2, odd = fmod(abs(floor(t)), 2); float2 s = float2(frac(t), .125 * clamp(odd < .5 ? a : 1 - a, .005, .995)); float3 c = tex2Dgrad(_Sheet, s, float2(dx.x / 1.2, dx.z * .125), float2(dy.x / 1.2, dy.z * .125)).rgb; float there = saturate(max(c.r, max(c.g, c.b)) * 26 - .10) * step(.0001, a);
        o.glow = lerp(float3(.50, .74, .86) * light, c * (.55 + 1.3 * light), there); o.colour = float3(.03, .04, .045); o.polish = .97;
    }
    else if (k == 6) { float w = smoothstep(.004, .012, height(6, u, e)); o.colour = lerp(tint * (.75 + .5 * n2(u * 5)), float3(.50, .33, .13), w * .85); o.polish = lerp(.42, .66, w); o.metal = w * .8; }
    else if (k == 7) { float2 q = frac(u / float2(.24, .36)) - .5; float net = smoothstep(.018, .006, abs(abs(q.x) + abs(q.y) - .5)), m = max(star8(q * float2(.24, .36), .034) * .9, net * .42); o.colour = lerp(tint * (.78 + .4 * n2(u * 4)), float3(.42, .29, .11), m); o.polish = lerp(.22, .5, m); }
    else if (k == 8)
    {
        [branch] if (e.x < .30) { float ring, pore; grain(u, .3, ring, pore); float gold = smoothstep(.010, .007, abs(e.x - .24)); o.colour = lerp(float3(.085, .040, .020) * lerp(.7, 1.2, ring), float3(.62, .42, .16), gold); o.metal = gold; o.polish = lerp(.62, .82, gold); }
        else
        {
            float2 q = float2(u.x + u.y, u.y - u.x) * .7071 / .085, i = floor(q); float t = i.x - i.y; t -= 10 * floor(t / 10); float along, across, id; if (t < 5) { along = frac(q.x) + t; across = frac(q.y); id = h2(float2(i.x - t, i.y)); } else { along = frac(q.y) + (9 - t); across = frac(q.x); id = h2(float2(i.x, i.y - (9 - t)) + 77); }
            float ring, pore; grain(float2(along * .085 + id * 9, across * .085), id * 11, ring, pore); float joint = smoothstep(.045, .012, min(across, 1 - across)); o.colour = tint * (lerp(.62, 1.34, id) * lerp(.74, 1.16, ring) * lerp(.86, 1.04, pore) * (1 - .7 * joint)); o.polish = lerp(.70, .56, n2(u * .9)) * (1 - .5 * joint);
        }
    }
    else if (k == 10) { o.colour *= lerp(.85, 1.05, n2(float2(p.x * 40, p.z * 40 + p.y * 31))); o.polish = .86; o.metal = 1; }
    else if (k == 11) { o.colour *= lerp(.7, 1.08, n2(float2(p.x * 60 + p.y * 20, p.z * 60))); o.polish = .82; o.metal = 1; }
    else if (k == 12) { float3 c = tex2Dgrad(_Sheet, u, dx.xy, dy.xy).rgb; o.colour = c * tint; o.polish = .35 + e.x * .5; o.metal = e.y * smoothstep(.25, .5, c.r) * smoothstep(0, .1, c.r - c.b); }
    else if (k == 13)
    {
        // A frosted pane: ferns of ice from the sill upwards; blue where the night is behind it, warm where a lit room is. Breath melts a round hole that closes again.
        float fern = tex2Dgrad(_Ferns, float2(u.x, .02 + e.x * .96), float2(dx.x, dx.z * .96), float2(dy.x, dy.z * .96)).r, rime = smoothstep(.55, 0, e.x) * .35 + .10, melt = 0; [unroll] for (int b = 0; b < 6; b++) melt = max(melt, _Breath[b].w * smoothstep(.22, .06, length(p - _Breath[b].xyz)));
        float ice = saturate(fern * 1.1 + rime * n2(u * 60)) * (1 - melt), body = .80 + .30 * n2(u * 3), sky = lerp(.42, 1, smoothstep(-.1, .9, e.x)), glow = body * (.80 + .35 * ice);
        if (e.y < .5) o.glow = float3(.045, .095, .235) * sky * glow + float3(.030, .055, .090) * ice; else o.glow = float3(.26, .125, .050) * glow + float3(.10, .070, .045) * ice;
        if (e.y > 1.5) o.glow = (float3(.62, .30, .115) * glow + float3(.14, .10, .07) * ice) * _Out.y * (1 - .80 * shapes(p, way)); [branch] if (_Figure.x > .5) { float dark; [branch] if (_Figure.z > .5) dark = folk(p); else dark = figures(p, way); o.glow *= 1 - dark * (1 - .35 * ice); } o.glow += melt * (.05 * float3(.6, .8, 1)); o.colour = .05 + float3(.12, .13, .15) * ice; o.polish = lerp(.75, .35, ice);
    }
    else if (k == 14 || k == 29) { o.glow = tint * e.x; o.colour = k == 14 ? float3(.5, .48, .44) : .1; o.polish = .8; }
    else if (k == 24) { o.glow = tint * e.x * (tint.b > tint.r ? _BarTime.w : _BarTime.z); o.colour = .1; o.polish = .8; }
    else if (k == 15) o.polish = .88;
    else if (k == 17) { o.colour *= lerp(.7, 1.1, n2(float2(p.x * 50, p.y * 50 + p.z * 30))); o.polish = .42; o.metal = .4; }
    else if (k == 18) { o.colour *= lerp(.9, 1, n2(p.xy * 3)); o.polish = 1; o.metal = 1; }
    else if (k == 19) o.polish = .55;
    else if (k == 20) { float w = n2(float2(p.x * 31 + p.y * 17, p.z * 31 + p.y * 23)), crack = smoothstep(.05, .0, abs(n2(float2(p.x * 17 + p.z * 9, p.y * 21)) - .5)); o.colour *= .34; o.glow = float3(.055, .085, .10) * (e.x * (.7 + .6 * w)) + tint * (pow(1 - face, 2) * .55 + crack * .16); o.polish = .95; }
    else if (k == 21) { float w = n2(p.xz * 60) * .5 + n2(p.xz * 9) * .5; o.colour *= .9 + .14 * w; o.polish = .25; }
    else if (k == 22) { float edge = min(e.x, 1 - e.x) * e.y, nap = .75 + .4 * n2(u * 130); float m = max(star8(float2((frac(u.x / .60) - .5) * .60, (e.x - .5) * e.y), .13), max(smoothstep(.012, .006, abs(edge - .10)), smoothstep(.007, .003, abs(edge - .13)))); o.colour = lerp(tint, float3(.46, .29, .09), m) * nap; o.polish = .08; }
    else if (k == 23) { float ash = n2(u * 40) * .5 + n2(u * 14 + float2(3, 0)) * .5, breath = .75 + .35 * n2(float2(time * .5 + p.x * 9, p.z * 9)); o.glow = float3(1.5, .42, .06) * (smoothstep(.35, .75, ash) * e.x * breath * _BarTime.y); o.colour = float3(.03, .025, .022); o.polish = .1; }
    else if (k == 25) { o.colour *= .85 + .25 * n2(u * 6); o.polish = .15; }
    else if (k == 26) { float row = floor(u.y / .068), x = u.x / .22 + .5 * fmod(abs(row), 2); float2 q = float2(frac(x), frac(u.y / .068)) - .5; float joint = smoothstep(.007, .003, min((.5 - abs(q.x)) * .22, (.5 - abs(q.y)) * .068)); o.colour = lerp(tint * lerp(.6, 1.3, h2(float2(floor(x), row))), float3(.05, .042, .036), joint); o.polish = .12; }
    return o;
}

// What one of the bar's own lamps gives here in the game (Unity's falloff, no shadow), which the baked light has already.
float3 counted(float3 p, float3 n)
{
    float3 s = 0; [unroll] for (int k = 0; k < 3; k++) { float3 d = _RealAt[k].xyz - p; float r2 = dot(d, d) * _RealAt[k].w; s += _RealColour[k].rgb * (saturate(dot(normalize(d), n)) * saturate(1 / (1 + 25 * r2) * saturate((1 - sqrt(r2)) * 5))); } return s;
}

// ---- the mirror
float4 _Mirror, _Mirror2;              // z of the glass, x of its middle, half its width, its foot; spring and rise of the arch
float3 out_of(float3 p) { return mul(p - float3(_BarIn._m03, _BarIn._m13, _BarIn._m23), (float3x3)_BarIn); }     // from the estate's metres into the world (_BarIn has neither scale nor shear)
// A place turned over at the glass, on the screen; its depth pressed into a thin sheet just behind the glass, near still before far, so that neither wall nor firs outside can stand in the picture.
float4 turned_over(float3 p)
{
    float3 m = float3(p.xy, 2 * _Mirror.x - p.z), eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz; float4 o = UnityWorldToClipPos(out_of(m)); float t = (_Mirror.x - eye.z) / max(m.z - eye.z, 1e-4); float4 q = UnityWorldToClipPos(out_of(eye + (m - eye) * t)); o.z = lerp(q.z / q.w, o.z / o.w, .003) * o.w; return o;       // (so thin that it stays before the wall, 5 cm behind the glass, from sixteen metres off as well)
}
// Only what one sees through the arch stays. Gives how far the point of the glass is from its rim, and where it is.
float3 through_arch(float3 p)
{
    float3 eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, m = float3(p.xy, 2 * _Mirror.x - p.z); clip(_Mirror.x - .02 - p.z); float t = (_Mirror.x - eye.z) / (m.z - eye.z); clip(t); float2 g = (eye + (m - eye) * t).xy - float2(_Mirror.y, 0); float rim = min(_Mirror.z - abs(g.x), g.y - _Mirror.w); clip(rim);
    if (g.y > _Mirror2.x) clip(1 - length(float2(g.x / _Mirror.z, (g.y - _Mirror2.x) / _Mirror2.y))); return float3(rim, g);
}
// Old silver: a breath of green, a little darker towards its rim, a few spots.
float3 old_silver(float3 c, float3 g) { float old = smoothstep(.0, .10, g.x) * .25 + .75, spot = smoothstep(.74, .80, n2(g.yz * 9) * .6 + n2(g.yz * 37) * .4) * smoothstep(.22, .0, g.x); return c * float3(.80, .84, .80) * old * (1 - .5 * spot) + float3(.004, .006, .005); }

// The lit opal wall behind the bottles, as look.py has it.
float4 _Back, _Back2;                  // z of the wall, y of its foot, its height, strength; from where to where the mirror is
float shelf_light(float2 w)
{
    float inside = step(_Back.y, w.y) * step(w.y, _Back.y + _Back.z), f = frac((w.y - _Back.y) / .40), lit = .42 + 1.05 * exp(-f * 3.4) + .18 * exp(-(1 - f) * 9), glass = .16 + 2 * exp(-(w.y - 1) * 6.5);
    return _Back.w * lerp(.10, (w.x > _Back2.x && w.x < _Back2.y) ? glass : lit, inside);
}

struct BarV { float4 vertex : POSITION; float3 normal : NORMAL; float4 paint : COLOR; float4 uv : TEXCOORD0; float4 light : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct BarF { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 paint : TEXCOORD1; float4 light : TEXCOORD2; float3 at : TEXCOORD3; float3 n : TEXCOORD4; float3 world : TEXCOORD5; };
BarF bar_vert(BarV v)
{
    BarF o; o.world = mul(unity_ObjectToWorld, v.vertex).xyz; o.pos = UnityWorldToClipPos(o.world); o.uv = v.uv; o.paint = v.paint; o.light = v.light; o.at = mul(_BarIn, float4(o.world, 1)).xyz; o.n = mul((float3x3)_BarIn, UnityObjectToWorldNormal(v.normal)); return o;
}
float3 straight(float3 c) { return c; }

// Everything a solid face shows by itself (glow), what it keeps for other lamps (colour), and which way it looks.
void bar_face(BarF i, float3 eye, out float3 glow, out float3 colour, out float3 n)
{
    int k = (int)(i.paint.a * 255 + .5); n = normalize(i.n); float3 way = normalize(i.at - eye); float2 u = i.uv.xy; float3 px = ddx(i.at), py = ddy(i.at); float4 dx = ddx(i.uv), dy = ddy(i.uv);
    [branch] if (carved(k))
    {
        // The slope of the relief along the surface's own two ways, found from how place and pattern change over the screen; far off it is left out.
        float2 ux = dx.xy, uy = dy.xy; float det = ux.x * uy.y - ux.y * uy.x, fine = length(ux) + length(uy);
        if (abs(det) > 1e-14) { float s = max(.0012, fine * .5), h = height(k, u, i.uv.zw), hu = (height(k, u + float2(s, 0), i.uv.zw) - h) / s, hv = (height(k, u + float2(0, s), i.uv.zw) - h) / s; float3 t = (px * uy.y - py * ux.y) / det, b = (py * ux.x - px * uy.x) / det; n = normalize(n - (hu * t / max(dot(t, t), 1e-6) + hv * b / max(dot(b, b), 1e-6)) * saturate(1.4 - fine * 60)); }
    }
    float face = saturate(-dot(n, way)); float3 tint = i.paint.rgb * i.paint.rgb; Skin s = skin(k, u, i.uv.zw, dx, dy, tint, i.at, n, way, face); float3 lit = _Lit.w > .5 ? _Lit.rgb : i.light.rgb * i.light.rgb * 2;
    // Coloured light that the bottles throw before them draws into threads on dark stone.
    if (k == 4) { float t = _BarTime.x * .05, w = n2(i.at.xz * 14 + t) + .5 * n2(i.at.xz * 31 - t), thread = pow(saturate(1 - abs(w - .75) * 3.2), 4), near = smoothstep(3.30, 3.62, i.at.z); lit *= 1 + near * (1.1 * thread - .2); }
    float occlude = i.light.a; glow = s.glow + s.colour * (1 - s.metal) * lit; float3 f = lerp(.045 + .955 * pow(1 - face, 5) * s.polish * s.polish, s.colour + (1 - s.colour) * pow(1 - face, 5), s.metal);
    [branch] if (s.polish > .45 || s.metal > .4) { float3 r = reflect(way, n); float rough = 1 - s.polish; glow += f * (_Out.x > .5 ? float3(.012, .024, .06) + .35 * lit * s.metal : room_round(i.at, r, rough) * lerp(1, saturate(occlude * 1.6 + .1), .7)); glow += s.colour * s.metal * lit * .20; }   // (the picture all round does not know what is close by: metal keeps a share of the light where it is)
    else glow += s.colour * s.metal * lit * .8;
    colour = s.colour * (1 - s.metal * .6); if (_Out.x > .5) glow = shown(glow + s.colour * float3(.008, .015, .050), _Show.z); else { colour *= .8; glow = shown(glow, _Show.x); glow = max(glow - counted(i.at, n) * colour, glow * .25); }   // (lifted first, the real lamps taken off then: with what they add, the whole is what shall be seen)
}
#endif
