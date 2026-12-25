// The angel and the demon (Authoring/ChristmasWardrobe/host_wings.py, Mod/HostWings.cs). Kinds 30..49, movements 10..19.
float4 _WingS, _WingE, _WingW;   // shoulder blade, elbow, wrist of the right wing, in the body's frame
float4 _Wing;        // radians: x the whole wing up about the shoulder, y the forearm out about the elbow, z the hand out about the wrist, w the wing forward (+) or back about the upright
float4 _WingFan;     // how far the feathers stand apart: now, and a little earlier, and earlier still: the far ones open last
float4 _Wing2;       // x 1 laid round the back, y 1 short as well (seated), z how the tips bend in the air, w how hot or bright, 1 at rest
float4 _Wing3;       // x how much the feathers stir each by itself, y a shake that runs along the wing
float4 _Halo;        // how far it is behind the head
float4 _HaloTilt;    // how it leans, an axis times its angle; w how plain one sees the light run round it
float4 _Tail[8];     // the tail's own line, in the body's frame, root to tip
float4 _TailUp[8];   // which way each point of it is broad

void Spin2(inout float3 p, inout float3 n, float3 c, float a) { float s, k; sincos(a, s, k); float2 q = p.xy - c.xy; p.xy = c.xy + float2(q.x * k - q.y * s, q.x * s + q.y * k); n.xy = float2(n.x * k - n.y * s, n.x * s + n.y * k); }
// u along the feather, own how far out it fans, outer 0..1 past the elbow, 1..2 past the wrist.
void Wing(inout float3 p, inout float3 n, float4 pivot, float u, float own, float outer)
{
    float s = pivot.x < 0 ? -1 : 1; float3 m = float3(s, 1, 1), S = _WingS.xyz * m, E = _WingE.xyz * m, W = _WingW.xyz * m;
    float fan = own < .5 ? lerp(_WingFan.x, _WingFan.y, own * 2) : lerp(_WingFan.y, _WingFan.z, own * 2 - 1);
    float seed = pivot.x * 37 + pivot.y * 61, stir = _Wing3.x * sin(_Clock * 2.1 + seed) + _Wing3.y * sin(_Clock * 31 - own * 7 + seed * .2);
    Spin2(p, n, pivot.xyz, s * (fan * own + .10 * stir));
    p.z += (_Wing2.z * (.35 + .65 * own) + .03 * stir) * u * u;
    Spin2(p, n, W, s * _Wing.z * saturate(outer - 1));
    Spin2(p, n, E, s * _Wing.y * saturate(outer));
    Spin2(p, n, S, s * _Wing.x);
    float a = (s * _Wing.w + _Wing3.z) * smoothstep(0, .25, abs(p.x)), c, k; sincos(a, k, c);
    float2 q = p.xz - S.xz; p.xz = S.xz + float2(q.x * c - q.y * k, q.x * k + q.y * c); n.xz = float2(n.x * c - n.z * k, n.x * k + n.z * c);
    if (_Wing2.x > .001)
    {
        // Laid round the back like a short cape: across becomes an arc, and nothing stands higher than the shoulders.
        float layer = (p.z - S.z) * .30, top = 1.27 - Origin, r = lerp(.425, .39, _Wing2.y) - layer, t = clamp(p.x * 1.40, -1.45, 1.45), si, co; sincos(t, si, co);
        float y = p.y > top - .14 ? top - .14 * exp(-(p.y - top + .14) * 2.4) : p.y; y = lerp(y, top - (top - y) * .52, _Wing2.y);
        p = lerp(p, float3(si * r, y, -co * r), _Wing2.x);
        float3 b = normalize(float3(n.x * co + n.z * si, n.y, n.z * co - n.x * si)); n = normalize(lerp(n, b, _Wing2.x));
    }
}
void Tail(inout float3 p, inout float3 n, float4 pivot, float u, float4 at)
{
    // Modelled straight behind its root (pivot), 1.22 long: across is x, its broad side y.
    float x = saturate(u) * 6.999; int i = (int)x; float f = x - i;
    float3 a = _Tail[max(i - 1, 0)].xyz, b = _Tail[i].xyz, c = _Tail[i + 1].xyz, d = _Tail[min(i + 2, 7)].xyz; float3 m0 = (c - a) * .5, m1 = (d - b) * .5; float f2 = f * f, f3 = f2 * f;
    float3 o = b * (2 * f3 - 3 * f2 + 1) + m0 * (f3 - 2 * f2 + f) + c * (3 * f2 - 2 * f3) + m1 * (f3 - f2);
    float3 ahead = normalize(m0 + (6 * f - 6 * f2) * (c - b) + (3 * f2 - 4 * f) * m0 + (3 * f2 - 2 * f) * m1 + 1e-5);
    float3 broad = lerp(_TailUp[i].xyz, _TailUp[i + 1].xyz, f); broad = normalize(broad - ahead * dot(broad, ahead)); float3 side = cross(ahead, broad);
    float3 q = float3(p.xy - pivot.xy, pivot.z - p.z - 1.22 * u); float thick = lerp(_TailUp[i].w, _TailUp[i + 1].w, f); q *= thick; p = o + side * q.x + broad * q.y + ahead * q.z; n = normalize(side * n.x + broad * n.y - ahead * n.z);
    float under = .025 - (dot(p, _Floor.xyz) + _Floor.w); if (under > 0) p += _Floor.xyz * under;
}
void WingMove(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 at)
{
    int kind = (int)(pivot.w + .5);
    if (kind == 10) { Wing(p, n, pivot, axis.w, at.z, at.w); return; }
    if (kind == 11) { Tail(p, n, pivot, axis.w, at); return; }
    if (kind == 12) { p.y += .012 * sin(_Clock * 1.3); float3 q = Turn(p - pivot.xyz, axis.xyz, _Clock * .22); q += cross(_HaloTilt.xyz, q); p = pivot.xyz + q + _Halo.xyz; n = Turn(n, axis.xyz, _Clock * .22); return; }
    if (kind == 14)
    {
        // A soft disc that always faces the eye, on something that floats with the halo.
        p.y += .012 * sin(_Clock * 1.3); float3 o = Turn(p - pivot.xyz, axis.xyz, _Clock * .22); o += cross(_HaloTilt.xyz, o); p = pivot.xyz + o + _Halo.xyz;
        float3 right = normalize(mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[0].xyz)), up = normalize(mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[1].xyz));
        p += (right * at.x + up * at.y) * n.x; return;
    }
    // A flame leans away from where it is carried.
    float v = saturate((p.y - pivot.y) / .30); p.xz += (_Hem.xz * .55 + .012 * float2(sin(_Clock * 5.1 + v * 7), cos(_Clock * 4.3 + v * 6))) * v * v;
}

// Cracks: the walls between cells, by the place on the plate at rest. Returns the distance to one, about 0..5 of a cell.
float Cells(float2 p, out float id)
{
    float2 i = floor(p), f = p - i, best = 9; float d1 = 9; id = 0;
    [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
    { float2 g = float2(x, y), r = g + .15 + .7 * float2(hash(i + g), hash(i + g + 17.3)) - f; float d = dot(r, r); if (d < d1) { d1 = d; best = r; id = hash(i + g + 5.1); } }
    float wall = 9;
    [unroll] for (int v = -1; v <= 1; v++) [unroll] for (int u = -1; u <= 1; u++)
    { float2 g = float2(u, v), r = g + .15 + .7 * float2(hash(i + g), hash(i + g + 17.3)) - f; float2 e = r - best; if (dot(e, e) > 1e-4) wall = min(wall, dot(.5 * (r + best), normalize(e))); }
    return wall;
}
float2 Flat(float3 p, float3 n) { float3 a = abs(n); return a.y > .8 ? p.xz : float2(atan2(p.x, p.z) * .32, p.y); }
// From dark red to nearly white.
float3 Hot(float t) { return float3(smoothstep(0, .45, t) * 1.7, smoothstep(.22, 1.30, t) * .92, smoothstep(.85, 1.7, t) * .55); }
float Pulse(float3 p) { return .82 + .18 * sin(_Clock * 1.5 + p.y * 5 + p.x * 3); }

void WingSurf(int kind, inout Look k)
{
    float2 uv = k.at.xy;
    if (kind == 30)
    {
        // A feather: a pale rib, fine barbs that go with distance, a cool shade at its edges; warm light comes through from
        // the layer beneath, most where another feather lies over it.
        float v = uv.x, u = uv.y, rib = Line(v, .07, fwidth(v)), w = fwidth(u * 26 - abs(v) * 7);
        float barb = .5 + .5 * sin((u * 26 - abs(v) * 7) * 6.2831853); barb = lerp(.5, barb, saturate(1.2 - w * 2.2));
        float edge = smoothstep(.55, 1, abs(v)), layer = k.rank; float3 cool = float3(.60, .60, .74);
        float3 c = k.base * lerp(1, cool, .78 * edge + .30 * smoothstep(.72, 1, u)) * (.88 + .16 * barb);
        float round_ = .62 + .52 * k.lamp + .10 * saturate(k.N.y);
        float warm = layer < .5 ? smoothstep(.10, .45, u) * smoothstep(.98, .55, u) : layer < 1.5 ? smoothstep(.40, .95, u) : layer < 2.5 ? .45 * smoothstep(.5, 1, u) : 0;
        warm *= (.72 + .28 * sin(_Clock * .9 + k.spot.x * 6 + k.spot.y * 3)) * _Wing2.w; warm *= lerp(1, .55, saturate(abs(k.spot.x) - .45) * 3);
        k.emit = c * round_ * lerp(.40, 1, k.ao) * k.amb * .74 * (1 - .45 * warm) + rib * .10 * k.amb;
        k.emit += lerp(float3(1.0, .50, .10), float3(1.0, .76, .34), warm) * warm * .80 * (1 - .45 * edge);
        k.base = c * .20;
    }
    else if (kind == 31)
    {
        // Chased gold: broad leaves and stems standing up from a darker ground.
        float2 q = Flat(k.spot, float3(0, 0, 1)) * float2(11, 11); q.x = abs(q.x); float w = max(fwidth(q.x), fwidth(q.y));
        float2 g = float2(frac(q.x + .5 * floor(q.y)) - .5, frac(q.y) - .5); float r = length(g), a = atan2(g.y, g.x);
        float leaf = abs(r - .27 - .11 * cos(a * 3 + 1.57)), d = min(leaf, abs(g.y + .16 * sin(g.x * 6.2831853)));
        float up = Line(d, .075, w), dark = Line(d - .12, .06, w) * (1 - up);
        float3 c = Metal(k.base, k.sky * lerp(.35, 1, k.ao)) * k.amb * 1.24;
        k.emit = c * (.74 + .42 * up - .40 * dark); k.base *= .8;
    }
    else if (kind == 32)
    {
        // Heavy white silk: the folds draw it, blue in their depth, a warm sheen on their backs.
        float fold = k.at.z >= .999 ? .80 : smoothstep(.02, .85, saturate(.5 + .5 * k.at.w));
        float3 c = lerp(k.base * float3(.50, .53, .68), k.base, fold);
        float gloss = pow(saturate(dot(k.N, normalize(k.we + float3(.2, .9, 0)))), 9);
        k.emit = c * (.40 + .62 * k.lamp) * lerp(.50, 1, k.ao) * k.amb * .93 + float3(1, .93, .78) * (gloss * .16 + pow(k.rim, 2.6) * .20) * fold * k.amb;
        k.base = c * .20;
    }
    else if (kind == 33)
    {
        // Black plate cooling over lava: broad cracks, hot in the middle, that breathe.
        float id; float2 q = Flat(k.spot, k.N) * 8.5; float d = Cells(q, id), w = max(fwidth(q.x), fwidth(q.y));
        float open_ = smoothstep(.46, .80, noise(q * .36 + 3.7)), wide = .012 + .044 * open_;
        float crack = Line(d, wide, w), heat = crack * (.16 + .92 * open_) * Pulse(k.spot) * _Wing2.w, halo = exp(-max(d - wide, 0) * 9) * open_;
        float3 c = k.base * (.62 + .6 * id);
        k.emit = (c * (.45 + 1.0 * k.lamp) + float3(.50, .44, .46) * smoothstep(.50, 1.15, k.sky) * .30 + float3(.40, .30, .38) * pow(k.rim, 2.4) * .35) * lerp(.4, 1, k.ao) * k.amb * (1 - crack);
        k.emit += Hot(heat * 1.05) * 1.15 + float3(1, .20, .02) * halo * .22 * Pulse(k.spot); k.base = c * (1 - crack) * .6;
    }
    else if (kind == 34)
    {
        // The skin of the wing: dark by the bones, dark red towards its edge, burnt through in holes; every edge glows.
        float g = uv.x, u = uv.y; float2 q = float2(g * 2.3, u * 3.1);
        float rough = noise(q * 3.1) * .60 + noise(q * 7.7) * .40, f = frac(g), between = 4 * f * (1 - f);
        float torn = (1 - u) - (.028 + .15 * rough * rough) * between, hole = 9;
        [unroll] for (int i = 0; i < 2; i++)
        { float2 c0 = floor(float2(g, u * 2.6 + i * .5)); float h = hash(c0 + i * 7.1); if (h > .46) { float2 e = float2(f - .5 - (h - .7) * .5, frac(u * 2.6 + i * .5) - .5) * float2(1, .62); hole = min(hole, length(e) - (.070 + .075 * hash(c0 + 3.3)) - .075 * (rough - .5) + max(0, .52 - u) * .7); } }
        float d = min(torn * 1.5, hole); clip(d);
        float ember = exp(-d * 17), low = smoothstep(.30, 1, u), vein = Line(noise(q * float2(2.0, 1.1) + 9) - .5, .028, fwidth(q.y) * 1.6) * low;
        float3 c = lerp(k.base, float3(.235, .018, .026), low * .85); float through = pow(saturate(1 - abs(k.N.y)), 2) * .35 + .65;
        k.emit = (c * (.45 + .95 * k.lamp) + c * pow(k.rim, 2) * .6) * lerp(.55, 1, k.ao) * k.amb * 1.45 * through;
        k.emit += Hot(ember * 1.05 * _Wing2.w) * 1.05 + Hot(vein * .55 + low * .20 * rough) * .42 * Pulse(k.spot); k.base = c * .4;
    }
    else if (kind == 35)
    {
        // Crimson cloth in rags: at.xy metres along it, at.z how far to its edge.
        float edge = k.at.z; float rough = noise(uv * float2(13, 9)) * .62 + noise(uv * float2(31, 27)) * .38;
        float low = smoothstep(.62, -.10, k.spot.y + .30), d = edge - .16 * rough * rough * (.15 + .65 * low); float n2 = noise(uv * float2(7.1, 6.3) + 4.4);
        if (k.at.z < 4) { if (edge > .05) d = min(d, .055 - (n2 - .70) * .55 + (1 - low) * .3); clip(d); } else d = 9;
        float ember = exp(-max(d, 0) * 58) * k.rank; float shade = lerp(.26, 1.08, smoothstep(.04, .85, saturate(.5 + .5 * k.at.w)));
        k.emit = (k.base * (.20 + .95 * k.lamp) + lerp(k.base, 1, .12) * k.rim * k.rim * (.18 + .45 * k.lamp)) * (.88 + .24 * noise(uv * float2(26, 9))) * shade * lerp(.6, 1, k.ao) * k.amb * 1.55;
        k.emit += Hot(ember * 1.0 * _Wing2.w) * .95; k.base *= shade * .5;
    }
    else if (kind == 36)
    {
        // Its own light. 0 lava, 1 a stone with fire in it, 2 the halo.
        if (k.rank > 1.5) k.emit = lerp(k.base, 1, .42 * k.nv) * (1.55 + .10 * sin(_Clock * 1.7));
        else k.emit = Hot((.62 + .62 * pow(k.nv, 1.3)) * Pulse(k.spot) * (k.rank > .5 ? .80 : .84)) * 1.05 + smoothstep(.8, 1.3, k.sky) * .4 * k.rank;
        k.base *= .1;
    }
    else if (kind == 37)
    {
        // Horn: rings standing up, ember light in the hollow under each and on the lower side. rank 0 a bone of the wing, 1 a horn, 2 the tail.
        float x = uv.y, ring = frac(x), w = fwidth(x), body = smoothstep(0, .75, ring) * .62 + .42, gap = smoothstep(.20, .02, ring) * saturate(.6 / max(w * 4, .6));
        float under = saturate(-k.N.y * .8 + .15), heat = k.rank < .5 ? 0 : k.rank < 1.5 ? gap * .25 + smoothstep(.15, .95, under) * (.35 + .55 * noise(float2(uv.x * 2.2, x * 1.4))) * smoothstep(1.02, .25, k.at.z) : gap * .85;
        k.emit = (k.base * (.45 + 1.0 * k.lamp) * body + float3(.62, .52, .56) * smoothstep(.55, 1.2, k.sky) * .16 + float3(.42, .32, .42) * pow(k.rim, 2.2) * .30) * lerp(.45, 1, k.ao) * k.amb * 1.15;
        k.emit += Hot(heat * Pulse(k.spot) * _Wing2.w) * 1.0; k.base *= .5;
    }
    else
    {
        // A clear stone with a window of the room in it.
        float in_ = Room(refract(-k.we, k.N, .70) * float3(-1, 1, -1));
        k.emit = (k.base * (.20 + .85 * in_ * in_) + lerp(k.base, 1, .6) * pow(k.rim, 1.8) * .7 + float3(1, .98, .92) * smoothstep(.50, 1.1, k.sky) * .9 + k.base * k.base * .28) * k.amb; k.base *= .1;
    }
}

float4 WingClear(int kind, inout Look k, bool far)
{
    float2 uv = k.at.xy;
    if (kind == 44) { if (far) return 0; float r = length(uv), g = saturate(1 - r); g = g * g * (.35 + .65 * g); return float4(float3(1, .62, .20) * g * k.rank * _Wing2.w * 2.2, 0); }
    if (kind == 40)
    {
        // Light round the halo: thick where one looks along it.
        if (far) return 0;
        float g = pow(k.nv, k.rank > 1.5 ? 2.2 : 2.6); return float4(k.base * float3(1, .78, .42) * g * .62, 0);
    }
    if (kind == 41)
    {
        // Light lying among the feathers.
        float u = uv.y, v = abs(uv.x), g = smoothstep(.12, .55, u) * smoothstep(1, .66, u) * smoothstep(1, .35, v);
        return float4(k.base * float3(1, .72, .30) * g * (.86 + .14 * sin(_Clock * .9 + k.spot.x * 6)) * .40 * _Wing2.w, 0);
    }
    // Fire: tongues that climb, white at the root, gone at the tips. uv.x round it, uv.y up.
    float a = uv.x, v = uv.y, t = _Clock, shell = k.rank; float2 rnd = float2(cos(a), sin(a));
    float lick = noise(rnd * 1.7 + float2(shell * 3 + 9, 9 + v * 1.5 - t * 2.1)) * .62 + noise(rnd * 3.4 + float2(20 - shell, 20 + v * 3.0 - t * 3.8)) * .38;
    float tongue = pow(abs(cos(a * (shell > .5 ? 2 : 2.5) + shell)), 1.4), h = .16 + .58 * tongue + .42 * lick, body = saturate((h - v) * 5.5);
    float heat = body * (1.25 - v * .85) * (.55 + .6 * k.nv);
    float al = saturate(body * 1.3) * smoothstep(0, .20, v); return float4(Hot(heat) * 1.0 * al, al * .45) * (far ? .8 : 1);
}
