// The demon's own movement and light (Authoring/ChristmasWardrobe/host_demon.py, Mod/HostDemon.cs). Everything else is
// HostAtlas.cginc's. Movements: 15 a wing, 16 the tail, 17 a tongue of fire, 18 a soft disc that faces the eye.
// Kind of light 6: lava whose light wanders.
#ifndef HOST_DEMON
#define HOST_DEMON
float4 _DFan;        // radians about the wrist, one for each of the four fingers; + opens
float4 _DBend;       // the same about their second joints
float4 _DArm;        // x upper arm up about the shoulder, y forearm out about the elbow, z the whole wing forward (+) or back about the upright, w how it lags behind a turn
float4 _DSkin;       // x how the hem bends in the air, y how it ripples, z depth of the pleats, w a twitch that runs along the fingers
float4 _DS, _DE, _DW; // shoulder, elbow, wrist of the right wing in the body's frame
float4 _DKnee[6];    // the ribs' second joints
float4 _DTail[8], _DTailUp[8], _DRest[8], _DRestUp[8]; // the tail's line now and as it was modelled, and which way it is broad
float4 _DLava;       // x flare 0..1 (landing), y brightness, z how much of the light wanders
float4 _DFire;       // xyz where the crown leans, in the head's frame; w how high it flares, 1 at rest
float4 _DFire2;      // x brightness, y gust: how much it tears

// Kin.cginc's noise loses its footing at large numbers, and the clock runs for an hour: whole numbers here, exact at any time.
float DHash(int2 i) { uint h = (uint)i.x * 1597334677u ^ (uint)i.y * 3812015801u; h = (h ^ (h >> 16)) * 2246822519u; h ^= h >> 13; return (h & 0xffffffu) / 16777215.0; }
float DNoise(float2 p) { float2 c = floor(p), f = p - c; int2 i = (int2)c; f = f * f * (3 - 2 * f); return lerp(lerp(DHash(i), DHash(i + int2(1, 0)), f.x), lerp(DHash(i + int2(0, 1)), DHash(i + int2(1, 1)), f.x), f.y); }

void DSpin(inout float3 p, inout float3 n, float2 c, float a) { float s, k; sincos(a, s, k); float2 q = p.xy - c; p.xy = c + float2(q.x * k - q.y * s, q.x * s + q.y * k); n.xy = float2(n.x * k - n.y * s, n.x * s + n.y * k); }
// u along the ribs from the wrist, r which rib (0..3 fingers, 4 the inner corner, 5 the arm), fore how much of it goes with the forearm.
void DWing(inout float3 p, inout float3 n, float side, float u, float r, float fore)
{
    float s = side < 0 ? -1 : 1; float3 m = float3(s, 1, 1), S = _DS.xyz * m, E = _DE.xyz * m, W = _DW.xyz * m;
    float A[6] = { _DFan.x, _DFan.y, _DFan.z, _DFan.w, _DFan.w * .55, 0 }, B[6] = { _DBend.x, _DBend.y, _DBend.z, _DBend.w, _DBend.w * .3, 0 };
    int i = min((int)r, 4); float f = saturate(r - i), web = 4 * f * (1 - f);
    float a = lerp(A[i], A[i + 1], f), b = lerp(B[i], B[i + 1], f); float2 K = lerp(_DKnee[i].xy, _DKnee[i + 1].xy, f) * m.xy;
    float twitch = _DSkin.w * sin(_Clock * 34 - u * 5 + r * 1.3) * (r < 3.5 ? 1 : .3);
    float bent = smoothstep(.40, .64, u); p.z += (_DSkin.x * u * u + _DSkin.y * u * u * (.25 + web) * sin(_Clock * 7.5 - u * 6 + r * 2.1)) * saturate(6 - r);
    // The skin between two fingers falls into a pleat when they close.
    p.z -= _DSkin.z * web * u * (i == 1 || i == 3 ? -.75 : 1); p.z -= _DSkin.z * .22 * (3 - min(r, 3)) * u;
    DSpin(p, n, K, s * (b * bent + twitch * bent)); DSpin(p, n, W.xy, s * a); DSpin(p, n, E.xy, s * _DArm.y * fore); DSpin(p, n, S.xy, s * _DArm.x);
    float y = (s * _DArm.z + _DArm.w) * smoothstep(0, .25, abs(p.x)), c, k; sincos(y, k, c);
    float2 q = p.xz - S.xz; p.xz = S.xz + float2(q.x * c - q.y * k, q.x * k + q.y * c); n.xz = float2(n.x * c - n.z * k, n.x * k + n.z * c);
    // Never into the back, never through the floor.
    float near = .345 - length(p.xz); if (near > 0 && p.z < 0) p.z -= near * 1.2;
    float under = .03 - (dot(p, _Floor.xyz) + _Floor.w); if (under > 0) p += _Floor.xyz * under;
}
void DLine(float4 A[8], float4 U[8], float u, out float3 o, out float3 t, out float3 b)
{
    float x = saturate(u) * 6.999; int i = (int)x; float f = x - i, f2 = f * f, f3 = f2 * f;
    float3 a = A[max(i - 1, 0)].xyz, c = A[i].xyz, d = A[i + 1].xyz, e = A[min(i + 2, 7)].xyz, m0 = (d - a) * .5, m1 = (e - c) * .5;
    o = c * (2 * f3 - 3 * f2 + 1) + m0 * (f3 - 2 * f2 + f) + d * (3 * f2 - 2 * f3) + m1 * (f3 - f2);
    t = normalize(m0 + (6 * f - 6 * f2) * (d - c) + (3 * f2 - 4 * f) * m0 + (3 * f2 - 2 * f) * m1 + 1e-5);
    b = lerp(U[i].xyz, U[i + 1].xyz, f); b = normalize(b - t * dot(b, t));
}
void DTail(inout float3 p, inout float3 n, float u)
{
    float3 o, t, b, O, T, B; DLine(_DRest, _DRestUp, u, o, t, b); DLine(_DTail, _DTailUp, u, O, T, B); float3 e = cross(t, b), X = cross(T, B), q = p - o;
    p = O + T * dot(q, t) + B * dot(q, b) + X * dot(q, e); n = T * dot(n, t) + B * dot(n, b) + X * dot(n, e);
    float under = .012 - (dot(p, _Floor.xyz) + _Floor.w); if (under > 0) p += _Floor.xyz * under;
}
// base the foot of the tongue, x -1..1 across, v 0..1 up, wide and tall in metres.
void DTongue(inout float3 p, float3 crown, float x, float v, float wide, float tall)
{
    float3 up = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)) + float3(0, .6, 0)), eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz - p;
    float3 across = normalize(cross(eye, up)); tall *= _DFire.w; float w = v * v; float3 out_ = p - crown; out_.y = 0;
    p += across * (x * 1.5 * wide) + up * (v * tall) + (_DFire.xyz + out_ * .62) * w; p.y += .010 * sin(_Clock * 1.3);
}
// How bright the lava is at a place: a slow light that goes up through the cracks, never everywhere at once.
float DLight(float3 at)
{
    float n = DNoise(at.xy * 3.3 + float2(_Clock * .11, -_Clock * .19)) + .5 * DNoise(at.zy * 5.1 + float2(-_Clock * .13, _Clock * .07) + 7);
    float wave = pow(.5 + .5 * sin(dot(at, float3(1.9, 4.6, 1.3)) - _Clock * .85 + n * 3.4), 3);
    return (lerp(1, .50 + .75 * wave + .22 * n, _DLava.z) + _DLava.x * (.55 + .6 * n)) * _DLava.y;
}
#ifdef HOST_ATLAS
// HostAtlas.cginc's Light, but velvet and char have no gloss of their own: black stays black here.
void DemonLight(inout Lit m, float3 N, float3 V, float3 amb, int kind, float heat)
{
    float nv = saturate(dot(N, V)), rim = 1 - nv; float ao = m.ao, deep = ao * ao;
    // A lamp over the wearer's shoulder that goes round with the onlooker a little, and the sky.
    float3 key = normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55);
    float wrap = saturate(dot(N, key) * .72 + .28); wrap *= wrap; float up = N.y * .5 + .5;
    float3 cool = float3(.88, .90, 1.05), warm = float3(1.07, .99, .90);
    // Dirt and shade in the hollows are warmer than the cloth.
    float3 body = m.albedo * lerp(float3(1.12, .92, .80), 1, saturate(ao * 1.35));
    float3 diffuse = body * (lerp(cool * .12, cool * .34, up) * lerp(.22, 1, ao) + warm * wrap * 1.06 * lerp(.34, 1, ao));
    float3 R = reflect(-V, N); float room = RoomAt(R, m.rough), occl = saturate(pow(nv + ao, 2) - 1 + ao);
    float f = pow(rim, 5); float3 cloth = lerp(.04, .5, f * (1 - m.rough)) * room * occl * smoothstep(.86, .56, m.rough) * float3(.92, .62, .60);
    // Metal: brown in its hollows, its own colour, nearly white where a window stands in it.
    float e = room * lerp(.30, 1, occl) * lerp(1.10, .80, m.rough);
    float3 metal = Metal(m.albedo, e) * lerp(.42, 1, ao) * 1.22 + m.albedo * wrap * .22 * m.rough;
    float3 sheen = m.give * (pow(rim, 2.4) * lerp(m.albedo, 1, .35) * .62 + body * pow(saturate(dot(N, key)), 6) * .20) * _SheenTint.rgb * lerp(.4, 1, ao);
    float3 through = m.give * _ThroughTint.rgb * m.albedo * (.35 + .65 * saturate(-dot(N, key) * .6 + .5)) * lerp(.5, 1, ao);
    m.seen = (lerp(diffuse * (1 - .25 * f) + cloth + sheen, metal, m.metal) + through * (1 - m.metal)) * amb;
    float live = kind == 1 ? .82 + .18 * sin(_Clock * .9 + heat * 5) : kind == 2 ? .80 + .20 * sin(_Clock * 1.6 + heat * 9) : kind == 3 ? 1 : 1;
    m.glow *= live * heat;
}
#endif
#endif
