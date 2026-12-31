// One light as a small square that looks at the eye (TreeHalo).
#ifndef TREE_POINT
#define TREE_POINT
#include "GreatTree.cginc"
#define MOST_ .42   /* the most all of them may add up to at one place of the picture (linear) */
sampler2D _Levels; float4 _Levels_TexelSize; float _Power, _GlowPer, _Dense[17]; sampler2D _Glow;   // _GlowPer: what the sheet of wide light shows where every lamp shines at one; _Dense: lamps to a square metre, a number a metre of height
struct A { float4 v : POSITION; float4 a : TEXCOORD0; float4 o : TEXCOORD1; };   // uv0: number, kind and seed, size, share along the bough; uv1: corner, how far below its hook, bough
struct V { float4 p : SV_POSITION; float2 q : TEXCOORD0; float3 c : TEXCOORD1; float4 k : TEXCOORD2; float4 g : TEXCOORD3; float4 s : TEXCOORD4; float3 ray : TEXCOORD5; };
// k: half the square in metres, core, glow, how much of a glint; g: way the glint stands, its breadth, strength of core and glow
float3 level_(float n) { return tex2Dlod(_Levels, float4((fmod(n, BULBS_WIDE) + .5) * _Levels_TexelSize.x, (floor(n / BULBS_WIDE) + .5) * _Levels_TexelSize.y, 0, 0)).rgb; }
// From afar the lamps' squares lie on one another. What a square metre of the tree sends out stays what it is with the distance, and the sum of them is held by its strongest
// channel: no blot, and the hue stays. `energy`: how much one small lamp lays on the picture there (its light times its area).
float held(float3 at, float3 to, float energy)
{
    float high = saturate(at.y / TREE_TALL), m = high * 16, i = min(floor(m), 15), dense = lerp(_Dense[(int)i], _Dense[(int)i + 1], m - i); float3 l = tex2Dlod(_Glow, float4(atan2(at.z, at.x) / TAU, high, 0, 0)).rgb / max(_GlowPer, .01); float side = saturate(dot(normalize(at.xz + 1e-4), -normalize(to.xz + 1e-4)));
    float sum = max(l.r, max(l.g, l.b)) * dense * energy / lerp(.40, 1, side); return MOST_ / max(MOST_, sum);
}
V point_(A i)
{
    V o; UNITY_INITIALIZE_OUTPUT(V, o); int kind = (int)floor(i.a.y); float seed = frac(i.a.y); bool glass = kind >= LANTERN; float3 c = level_(i.a.x); float bright = max(c.r, max(c.g, c.b));
    float3 at = swayed(i.v.xyz, i.a.w, i.o.w, 0) - float3(0, i.o.z, 0) + swung(i.v.xyz, i.o.z), w = mul(unity_ObjectToWorld, float4(at, 1)).xyz;
    float3 to = w - _WorldSpaceCameraPos; float far = length(to), px = max(2 * far / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y), .0011 * far);   // metres a pixel there (or what the eye takes for a point, where the picture is finer)
    float core, glow, reach, glint;
    if (glass) { glint = saturate(bright * 1.3 - .25); core = max((kind == LAMP ? .050 : .034) * i.a.z, .95 * px); glow = max((kind == LAMP ? .17 : .085) * i.a.z, 2.1 * px); float shy = lerp(.45, 1, saturate((far - 1.5) / 7)); reach = max(glow * 2.1, lerp(.24, .62, glint) * i.a.z * shy); glint *= shy; reach = max(reach, 5 * px * glint); }
    else { glint = saturate((bright - 1.15) * 1.6); core = max(.0090, .86 * px); glow = max(.042, 2.0 * px); reach = max(glow * 2.2, glint * 5.5 * px); if (kind == NET) { float draws = 1 + .45 * saturate((bright - .8) * 2) * saturate((.060 - px) / .030); core = max(.012, .90 * px) * draws; glow = max(.050, 2.0 * px) * draws; reach = max(glow * 2.2, reach); if (bright < .05) bright = 0; } }
    float3 view = mul(UNITY_MATRIX_V, float4(w, 1)).xyz; view *= 1 - ((glass ? .20 * i.a.z : kind == NET ? .10 + .55 * saturate((bright - .8) * 2) : .10) + .010 * far) / max(far, 1.4);   /* (towards the eye, not sideways) */ view.xy += i.o.xy * reach; o.p = mul(UNITY_MATRIX_P, float4(view, 1)); if (bright < .02) o.p = 0;
    float coarse = saturate((px - .030) / .030), deep = 1 + .9 * (1 - saturate(dot(c, float3(.25, .65, .10)) / max(bright, .001) * 1.7));   /* (ruby and sapphire are darker to the eye than gold: they get a wider breath, not a paler one) */ float e0 = max(.0090, .86 * px), e1 = max(.042, 2.0 * px), share = held(i.v.xyz, to, 3.1416 * (1.05 * e0 * e0 + .27 * deep * e1 * e1)); glint *= 1 - .85 * coarse; float close = saturate((far - .7) / 3.5);
    o.q = i.o.xy * reach; o.c = c * _Power; o.k = float4(reach, core, glow, glint); float turn = glass ? atan2(to.x, to.z) * 2.6 + seed * 6.28 : 0; o.g = float4(turn, max(.0045, .42 * px), (kind == LANTERN ? .34 : glass ? .70 : kind == NET ? .95 : 1.10) * share * lerp(.55, 1, close), (glass ? .36 : kind == NET ? .26 : .34) * share * lerp(.45, 1, close) * deep);
    #if defined(FOG_EXP2)
    float f = unity_FogParams.x * far; o.c *= max(.6, exp2(-f * f));
    #endif
    o.s = ComputeScreenPos(o.p); o.s.z = glass && kind != LAMP ? .08 : .48; o.ray = mul(unity_CameraToWorld, float4(view.xy, -view.z, 0)).xyz; return o;
}
float3 shine_(V i)
{
    float r2 = dot(i.q, i.q), reach = i.k.x; clip(reach * reach - r2); float most = max(i.c.r, max(i.c.g, i.c.b)); float edge = 1 - r2 / (reach * reach); /* (a clean colour stays a colour to its very heart: only gold and ice burn white) */ float least_ = min(i.c.r, min(i.c.g, i.c.b)), pale = smoothstep(.24, .52, least_ / max(most, .001)); float3 hot = lerp(i.c, most * float3(1, .88, .62), i.s.z * lerp(.10, 1, pale));
    float3 c = hot * (i.g.z * exp(-r2 / (i.k.y * i.k.y))) + i.c * (i.g.w * exp(-r2 / (i.k.z * i.k.z)) * edge);
    if (i.k.w > .01)
    {
        // Three lines through the middle (two for the small ones), hair fine, running out to nothing.
        float s, e; sincos(i.g.x, s, e); float2 q = float2(i.q.x * e - i.q.y * s, i.q.x * s + i.q.y * e); float l = 0, b = i.g.y; float2 a = abs(q); l += exp(-a.x / b) * exp(-a.y / reach * 4.2); float2 q2 = float2(q.x * .5 + q.y * .866, -q.x * .866 + q.y * .5); if (i.g.x == 0) q2 = float2(q.y, -q.x); a = abs(q2); l += exp(-a.x / b) * exp(-a.y / reach * 4.2) * .85; if (i.g.x != 0) { q2 = float2(q.x * .5 - q.y * .866, q.x * .866 + q.y * .5); a = abs(q2); l += exp(-a.x / b) * exp(-a.y / reach * 4.8) * .7; }
        c += hot * (l * i.k.w * edge * .85);
    }
    return c / max(1, max(c.r, max(c.g, c.b)));      // (brighter than the picture can hold: it keeps its hue)
}
#endif
