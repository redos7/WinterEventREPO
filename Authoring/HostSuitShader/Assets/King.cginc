// The king's own light and movement, on top of HostAtlas.cginc (Mod/HostKing.cs, Authoring/ChristmasWardrobe/host_king.py).
// Kinds of light: 7 velvet, fur and worked gold, 9 the same with a lining behind, 10 a layer of standing hair (heat = how high it lies) (the mask tells them apart; heat = where the running gleam finds it), 8 cut stones
// (heat = its turn when the light passes from one to the next). Movements: 23 fur on the body, 24 fur on the mantle, 30 31 chains.
#ifndef HOST_KING
#define HOST_KING
float4 _KingFur;        // which way the tips of the hair are pressed, metres a metre of hair, in the body's frame; w: how the wind stirs them
float4 _KingLight;      // x: where the gleam is (0..1 on him, beyond: nowhere), y: whose turn it is on the crown (0...5), w: among the others (.5..1), z: how strong all of it is

float4 _KingMantle;     // x: how far the mantle stands off at its hem (a turn, a fall), metres; y: the body's socket over the floor; z: 1 he sits or crouches; w: 1 there is a chair behind him
float4 _KingUp;         // the world's up in the body's frame: he leans back in a chair and forwards when he crouches
float4 _KingArm[4];     // shoulder and hand, right and left, in the body's frame; w how thick, 0 none

float KingTurn(float turn) { float a = abs(frac(((turn < .5 ? _KingLight.y : _KingLight.w) - turn) * 2 + .5) - .5) / .055; return exp(-a * a); }
void FurMove(inout float3 p, float tip)
{
    float3 q = p * 9; float s = _Clock * 1.3;
    p += tip * (_KingFur.xyz + _KingFur.w * float3(sin(s * 2.1 + q.x * 1.7 + q.y), .4 * sin(s * 1.7 + q.z * 1.3), cos(s * 1.9 + q.z * 1.6 - q.y)) + .035 * float3(sin(s + q.x + q.y), 0, cos(s * .83 + q.z)));
}
// The mantle (chains 0..17): heavy cloth keeps its length, so what is lifted by the air goes outwards. Where an arm swings the cloth
// goes under it. When he sits it settles as it was cut: down to the floor, then out along it, round his legs, and flat behind him.
void MantleMove(inout float3 p, inout float3 n, float4 axis, float4 at)
{
    float3 q = p, m = n; ChainMove(p, n, float4(0, 0, 0, 30), axis, at); bool skirt = at.z > 17.2;
    float2 way = q.xz / max(length(q.xz), .01); float w = axis.w, chair = _KingMantle.w, sits = _KingMantle.z * (skirt ? 1 - chair : 1);
    if (!skirt) { float off = max(p.y - q.y, 0) * .5 * (1 - sits) + _KingMantle.x * w * w; p.xz += way * off; n = normalize(n + float3(0, off * 1.6, 0)); }
    if (sits > .001)
    {
        float h = q.y + .876, drop = clamp(.876 - _KingMantle.y, 0, .5), s = saturate((h - .16) / .66), behind = smoothstep(.15, .85, -way.y) * chair, wide = 1 - s;
        float3 o = q; o.y = (h < .16 ? h * .92 : h > .82 ? h - drop : lerp(.147, .82 - drop, s * (.55 + .45 * s))) - _KingMantle.y;
        o.xz += way * drop * lerp(.86 * wide * wide * (1.5 - .5 * wide), .30 * sin(3.1416 * s) * s, behind) * (skirt ? .35 : 1);
        if (!skirt) { o.z = lerp(o.z, -.345 + (o.z + .345) * .22, behind * step(o.z, -.345)); o.x = sign(q.x) * max(abs(o.x), .300 * smoothstep(.05, .22, o.z) * smoothstep(.72, .55, h)); }
        float3 t = normalize(lerp(n, normalize(m + float3(0, drop * 2.2 * wide * (1 - behind), 0)), sits));
        // Above it hangs on him, below it lies on the ground, however he leans.
        float3 u = _KingUp.xyz, x = float3(u.z, 0, -u.x); float ground = smoothstep(.95, .45, h), k = 1 / (1 + max(u.y, .2));
        o = lerp(o, o * u.y + cross(x, o) + x * dot(x, o) * k, ground); t = normalize(lerp(t, t * u.y + cross(x, t) + x * dot(x, t) * k, ground));
        p = lerp(p, o, sits); n = normalize(lerp(n, t, sits));
    }
    if (skirt) return;
    for (int i = 0; i < 4; i += 2)
    {
        // How far inside of the arm's middle the cloth lies there, and how far it has to.
        float3 a = _KingArm[i].xyz, b = _KingArm[i + 1].xyz, ab = b - a, in_ = -float3(way.x, 0, way.y); float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-4)), r = lerp(_KingArm[i].w, _KingArm[i + 1].w, t); if (r < .01) continue;
        float3 c = p - a - ab * t; float x = dot(c, in_), aside = length(c - in_ * x), deep = r * 1.05 * smoothstep(r * 1.9, r * .8, aside) - x * smoothstep(r * 1.9, r * 1.1, aside); if (aside > r * 1.9 || deep <= 0) continue;
        p += in_ * (deep * smoothstep(-.24, -.13, x) * smoothstep(.02, .14, w));
        // Never into the tunic.
        float wide_ = length(p.xz), least = lerp(.345, .432, saturate((.76 - q.y - .876) / .46)); if (wide_ < least) p.xz *= lerp(1, least / max(wide_, .01), 1 - sits);
    }
}
// Deep colour: the light gathers on the far side of the stone, another way in every facet; a window only where one is really bright.
float3 KingStone(float3 c, float turn, float3 N, float3 V, float3 amb)
{
    float3 key = normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55), t = refract(-V, N, .60); float nv = saturate(dot(N, V)), rim = 1 - nv, deep = saturate(.12 + dot(t, -key) * .88), a = Room(float3(-t.x, t.y, -t.z));
    float win = smoothstep(.80, 1.42, Room(reflect(-V, N))), edge = smoothstep(.72, 1.2, Room(reflect(-V, normalize(N + float3(.21, .13, -.17)))));
    float3 seen = c * (.16 + 1.15 * deep * deep + .75 * a * a) + lerp(c, 1, .10) * (win * .60 + edge * .34) + pow(win, 8) * .09 + c * rim * rim * .5;
    // Its turn: some of the facets blaze, the rest is lit from within.
    float spark = smoothstep(.45, .8, frac(dot(N, float3(12.9, 78.2, 37.7)) * 4.3));
    return (seen + (c * 1.9 + lerp(c, 1, .45) * spark * 1.2) * KingTurn(turn) * (.35 + .65 * nv * nv) * _KingLight.z) * amb;
}
float3 KingGleam(float3 gold, float at, float3 N, float3 V)
{
    if (at < .008) return 0;
    float3 key = normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55); float d = (at - _KingLight.x) / .034; return (gold * 1.7 + float3(.55, .45, .25)) * exp(-d * d) * (.35 + .65 * saturate(dot(N, key))) * _KingLight.z;
}
// Pile that stands: nearly black in the hollows, its own red on the backs, a deep bloom where it turns away from the eye.
float3 KingVelvet(float3 c, float give, float rough, float ao, float3 N, float3 V, float3 amb)
{
    float3 key = normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55), h = normalize(key + V); float rim = 1 - saturate(dot(N, V)), wrap = saturate(dot(N, key) * .74 + .26), lum = dot(c, float3(.3, .5, .2));
    float3 seen = c * (float3(.24, .22, .27) * (N.y * .5 + .5) + float3(1.44, 1.34, 1.25) * wrap * wrap);
    seen += give * (c * 2.9 + .10 * lum) * (pow(rim, 2.0) * .95 + pow(saturate(dot(N, h)), 8) * .50);
    return seen * lerp(.18, 1, saturate(ao * ao * 1.12)) * amb;
}
#endif
