// Дед Мороз and Снегурочка: their own light and movement on top of HostAtlas.cginc (Mod/HostFrost.cs, Authoring/ChristmasWardrobe/frost_*.py).
// Kinds of light: 5 hair, 7 velvet, felt and metal thread (the mask tells them apart), 9 the same with a lining behind, 8 cut stones,
// 10 a layer of standing fur (heat = how high it lies), 11 ice, 12 fur. Movements: 23 fur on something still, 24 fur on hanging
// cloth, 30 31 chains, 32 the sack with its cord and tassels (31 that is carried as one piece), 33 the staff, 34 the muff, 35 the sack's rope.
#ifndef HOST_FROST
#define HOST_FROST
float4 _FrostFur;       // which way the tips of the fur are pressed, metres a metre of hair, in the body's frame; w: how the wind stirs them
float4 _FrostSackRoot;  // the foot of the sack in the mesh, in the body's frame; w: how far it is off his back, 0..1
float4 _FrostSackTo;    // where that is now; w its size, 0 put away
float4 _FrostSackTurn;  // how it is turned: a quaternion (all zero: it hangs as it was modelled)
// What they sit on, metres of the world: to the right from the body's place, up from the seat, the way the seat faces.
float4 _FrostChairRight, _FrostChairUp, _FrostChairWay;
float4 _FrostChair;     // x how far they are down in it 0..1 (0: no seat), y where its back is at the seat's height, z what it leans by a metre, w how high it is (below 0: a back without wings)
float4 _FrostChairRound; // a round back (the bar's chairs): radius at the seat's height, what it grows by a metre, where its middle is; w 0: straight
float4 _FrostChairLay;  // cloth under the seat's height lies on it: all of it within x to the side, none beyond y; all behind z, none before w
float4 _FrostGlow;      // x how bright star, staff and stones are (1 at rest), y how much everything glitters, z what the maiden's stones flash by, w 0 nothing may shine (games of hiding)
float4 _FrostRoot;      // where the staff (or the muff) stands in the mesh, in the body's frame
float4 _FrostTo;        // where it is now; w its size, 0 put away
float4 _FrostTurn;      // how it is turned: a quaternion

float3 QTurn(float4 q, float3 v) { return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
void FurBlow(inout float3 p, float tip)
{
    float3 q = p * 9; float s = _Clock * 1.3;
    p += tip * (_FrostFur.xyz + _FrostFur.w * float3(sin(s * 2.1 + q.x * 1.7 + q.y), .4 * sin(s * 1.7 + q.z * 1.3), cos(s * 1.9 + q.z * 1.6 - q.y)) + .035 * float3(sin(s + q.x + q.y), 0, cos(s * .83 + q.z)));
}
void Rigid(inout float3 p, inout float3 n)
{
    float4 q = dot(_FrostTurn, _FrostTurn) < .5 ? float4(0, 0, 0, 1) : _FrostTurn; bool told = dot(_FrostTurn, _FrostTurn) > .5;
    float3 o = told ? _FrostTo.xyz : _FrostRoot.xyz; p = o + QTurn(q, (p - _FrostRoot.xyz) * (told ? _FrostTo.w : 1)); n = QTurn(q, n);
}
void FrostMove(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 at)
{
    float k = pivot.w;
    if (k < 24.5) { if (k > 23.5) ChainMove(p, n, float4(0, 0, 0, 30), axis, at); FurBlow(p, at.w); return; }
    if (k < 31.5) { ChainMove(p, n, pivot, axis, at); return; }
    if (k > 32.5 && k < 34.5) { Rigid(p, n); return; }
    float off = _FrostSackRoot.w;
    if (k < 32.5) { float3 q = p, m = n; ChainMove(p, n, pivot, axis, at); p = lerp(p, q, off); n = lerp(n, m, off); }
    else { float u = axis.w; p += off * float3(.12 * u * u * u - .08 * u * (1 - u), -.07 * u, .337 * (pow(max(1 - u, 0), 1.5) - 1)); }
    if (dot(_FrostSackTurn, _FrostSackTurn) > .5) { p = _FrostSackTo.xyz + QTurn(_FrostSackTurn, (p - _FrostSackRoot.xyz) * _FrostSackTo.w); n = QTurn(_FrostSackTurn, n); }
}
// Whoever sits: nothing of the clothes goes through the back of the seat, and what would hang down through the seat lies on it. The
// back of a hall chair comes forward at both sides (its wings). Measured from the furniture's meshes (HostFrost.cs, SeatPlace).
void FrostSit(inout float3 p, inout float3 n, float hangs)
{
    float4 w = float4(mul(unity_ObjectToWorld, float4(p, 1)).xyz, 1); float3 s = float3(dot(w, _FrostChairRight), dot(w, _FrostChairUp), dot(w, _FrostChairWay)), was = s; float y = s.y;
    // A wide skirt is drawn in about the knees, and does not stand out like a plate.
    float far = length(s.xz); s.xz *= lerp(1, (.37 + (far - .37) * .30) / max(far, .01), hangs * step(.37, far) * smoothstep(.02, -.14, y)); float x = abs(s.x);
    // On a bench it lies on the boards, on a chair it sinks into the cushion.
    float on = _FrostChairLay.x > 1 ? .03 : -.08, lies = (1 - smoothstep(_FrostChairLay.x, _FrostChairLay.y, x)) * (1 - smoothstep(_FrostChairLay.z, _FrostChairLay.w, s.z)) * step(y, on); y = lerp(y, on + (y - on) * .10, lies);
    float wing = clamp(x - .10, 0, .20), most = _FrostChair.y + _FrostChair.z * y + (_FrostChair.w > 0 ? 6 * wing * wing * smoothstep(-.055, .105, y) : 0); if (_FrostChairRound.w > .5) { float r = _FrostChairRound.x + _FrostChairRound.y * y; most = lerp(min(_FrostChairRound.z - sqrt(max(r * r - x * x, 0)), -sqrt(max(.0775 - x * x, 0))), -.6, smoothstep(r * 1.05, r * 1.6, x)); /* never into the robot's own trunk */ } most -= 9 * smoothstep(0, .08, y - abs(_FrostChair.w));
    float z = s.z < most ? most + (s.z - most) * .08 : s.z; float3 up = _FrostChairUp.xyz, by = _FrostChairRight.xyz * (s.x - was.x) + up * (y - was.y) + _FrostChairWay.xyz * (z - was.z);
    p += mul((float3x3)unity_WorldToObject, by) * _FrostChair.x; n = normalize(lerp(n, mul((float3x3)unity_WorldToObject, up), .7 * lies * _FrostChair.x) + 1e-5);
}

// Measured in the hall (lamps low, warm): white fur there came out as dark grey. Fur and hair bring more light along than cloth does, a
// little of it warm; in a game of hiding no more than anybody else.
float3 FrostLight(float3 amb, float3 more) { return amb * lerp(.80, more, _FrostGlow.w); }
// The picture has no room over white (no HDR in this house): what a strong lamp or a bright day adds is bent under it, so that the locks stay to be seen.
float3 FrostSoft(float3 e) { float t = max(e.r, max(e.g, e.b)); return e * ((t < .74 ? t : .74 + .28 * (1 - exp((.74 - t) / .28))) / max(t, 1e-4)); }
float3 FrostKey(float3 V) { return normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55); }
// A pile that stands: nearly black in its hollows, a bloom of paler blue where it turns away.
float3 FrostVelvet(float3 c, float give, float ao, float3 N, float3 V, float3 amb)
{
    float3 key = FrostKey(V), h = normalize(key + V); float rim = 1 - saturate(dot(N, V)), wrap = saturate(dot(N, key) * .74 + .26), lum = dot(c, float3(.3, .5, .2));
    float3 seen = c * (float3(.20, .21, .27) * (N.y * .5 + .5) + float3(1.36, 1.32, 1.26) * wrap * wrap);
    seen += (c * 2.7 + float3(.13, .15, .19) * lum) * give * (rim * rim * .95 + pow(saturate(dot(N, h)), 8) * .55);
    return seen * lerp(.18, 1, saturate(ao * ao * 1.12)) * FrostLight(amb, float3(1.26, 1.24, 1.20));
}
// Long white fur: the light goes some way into it and comes out again at its edges.
float3 FrostFurSeen(float3 c, float ao, float3 N, float3 V, float3 amb)
{
    float wrap = saturate(dot(N, FrostKey(V)) * .56 + .44), rim = 1 - saturate(dot(N, V));
    float3 seen = float3(.16, .18, .24) + float3(.26, .27, .32) * (N.y * .5 + .5) + float3(.90, .88, .85) * pow(wrap, 1.5) + rim * rim * rim * .35;
    return c * FrostSoft(seen * lerp(.44, 1, saturate(ao * 1.15)) * FrostLight(amb, float3(1.88, 1.81, 1.71)));
}
// Combed hair, its strands along the picture's v; give is each strand's own shift of the two highlights.
float FrostStrand(float3 t, float3 h, float e) { float d = dot(t, h); return smoothstep(-1, .1, d) * pow(sqrt(saturate(1 - d * d)), e); }
float3 FrostHair(float3 c, float give, float ao, float3 N, float3 along, float3 V, float3 amb)
{
    float3 key = FrostKey(V), h = normalize(key + V), h2 = normalize(float3(0, .9, 0) - cross(float3(0, 1, 0), V) * .8 + V); float s = give - .5, wrap = saturate(dot(N, key) * .60 + .40), rim = 1 - saturate(dot(N, V)), glint = saturate(give * 1.5 - .25);
    float3 a = normalize(along + N * (.10 + .34 * s)), b = normalize(along + N * (-.16 + .42 * s));
    float3 seen = c * (float3(.34, .36, .42) * (N.y * .4 + .6) + .80 * wrap * wrap);
    seen += (float3(1, .98, .95) * FrostStrand(a, h, 90) * .34 + c * .62 * FrostStrand(b, h, 14)) * glint * saturate(wrap * 1.6) + c * .42 * FrostStrand(b, h2, 22) * glint + c * rim * rim * rim * .35;
    return FrostSoft(seen * lerp(.30, 1, saturate(ao * ao * 1.12)) * FrostLight(amb, float3(1.28, 1.25, 1.20)));
}
// Ice: the room bent through it, a little apart for red, green and blue, windows on its faces.
float3 FrostIce(float3 c, float ao, float3 N, float3 V, float3 amb)
{
    float rim = 1 - saturate(dot(N, V)), ph = dot(N, float3(1.7, 2.3, -1.1)) + dot(V, float3(.8, .5, 1.3)); float3 col;
    float3 r0 = refract(-V, N, .74), r1 = refract(-V, N, .685), r2 = refract(-V, N, .63); col = float3(Room(float3(-r0.x, r0.y, -r0.z)), Room(float3(-r1.x, r1.y, -r1.z)), Room(float3(-r2.x, r2.y, -r2.z)));
    col = (.08 + .62 * col + .55 * col * col) * c * (.86 + .15 * cos(6.283 * (ph + float3(0, .33, .66))));
    float win = smoothstep(.62, 1.30, Room(reflect(-V, N))), edge = smoothstep(.60, 1.15, Room(reflect(-V, normalize(N + float3(.21, .13, -.17)))));
    return (col + float3(.88, .95, 1) * (win * .95 + edge * .40) + float3(.30, .55, 1) * rim * rim * .55) * amb * lerp(.45, 1, ao);
}
float3 FrostStone(float3 c, float turn, float3 N, float3 V, float3 amb)
{
    float3 key = FrostKey(V), t = refract(-V, N, .60); float nv = saturate(dot(N, V)), rim = 1 - nv, deep = saturate(.12 + dot(t, -key) * .88), a = Room(float3(-t.x, t.y, -t.z));
    float win = smoothstep(.80, 1.42, Room(reflect(-V, N))), edge = smoothstep(.72, 1.2, Room(reflect(-V, normalize(N + float3(.21, .13, -.17)))));
    float3 seen = c * (.16 + 1.15 * deep * deep + .75 * a * a) + lerp(c, 1, .10) * (win * .60 + edge * .34) + pow(win, 8) * .09 + c * rim * rim * .5;
    // Now this facet has the lamp, now that one: only while she turns, and a little by itself.
    float f = frac(dot(N, float3(12.9, 78.2, 37.7)) * 4.3 + turn), d = abs(frac(f - dot(V, float3(2.1, .7, 1.7)) - _Clock * .035) - .5) * 2, flash = smoothstep(.93, 1, d) * _FrostGlow.z;
    return (seen + (c * .8 + .9) * flash) * amb;
}
// Frost on thread, snow on fur, grains in ice: single points that light up and go out as one walks past.
float FrostGlitter(float2 uv, float3 V, float3 N, float grain)
{
    float2 q = uv * grain, i = floor(q), f = frac(q) - .5; float r = hash(i), far = max(fwidth(q.x), fwidth(q.y)); float2 o = float2(hash(i + 7.3), hash(i + 3.1)) * .5 - .25;
    float on = smoothstep(.93, 1, abs(frac(r * 17 + dot(V, float3(3.1, 2.3, 2.9)) * 1.7 + dot(N, float3(1, 2, 1)) + _Clock * .05 * (r + .4)) - .5) * 2);
    return on * step(.72, r) * saturate(1 - length(f - o) * 4.5) * saturate(1.6 - far * 1.4) * _FrostGlow.y;
}
#endif
