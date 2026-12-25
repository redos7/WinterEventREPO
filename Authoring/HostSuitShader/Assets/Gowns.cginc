// The king and the lady. Kinds 50..69, movements 20..29.
void GownMove(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 at) {}
void GownSurf(int kind, inout Look k) { k.emit = k.base * k.lamp * k.amb; }
float4 GownClear(int kind, inout Look k, bool far) { return 0; }
// Combed hair (kind 5 of the atlas surface). along: the way of the strand, from the root (the picture's v). give: the strand's own shift.
// Two highlights: a pale narrow one nearer the tip, a broad one in the hair's colour nearer the root; both run across the waves.
float Strand(float3 t, float3 h, float e) { float d = dot(t, h); return smoothstep(-1, .1, d) * pow(sqrt(saturate(1 - d * d)), e); }
float3 HairSeen(float3 albedo, float give, float ao, float3 N, float3 along, float3 V, float3 amb)
{
    float3 key = normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55), h = normalize(key + V), h2 = normalize(float3(0, .9, 0) - cross(float3(0, 1, 0), V) * .8 + V);
    float s = give - .5, wrap = saturate(dot(N, key) * .66 + .34), rim = 1 - saturate(dot(N, V)); float3 a = normalize(along + N * (.10 + .34 * s)), b = normalize(along + N * (-.16 + .42 * s));
    float glint = saturate(give * 1.5 - .25);
    float3 seen = albedo * (float3(.24, .25, .30) * (N.y * .4 + .6) + 1.10 * wrap * wrap);
    seen += (float3(1, .74, .64) * Strand(a, h, 100) * .46 + lerp(albedo, float3(1, .42, .30), .16) * 2.1 * Strand(b, h, 14) * 1.05) * glint * saturate(wrap * 1.6);
    seen += lerp(albedo, float3(.8, .7, 1), .10) * 1.4 * Strand(b, h2, 22) * .5 * glint + albedo * pow(rim, 3) * .5;
    // The gleam that lies across combed hair where it turns from the crown to the sides.
    float band = exp(-(N.y - .52 - .16 * s) * (N.y - .52 - .16 * s) * 26); seen += (albedo * 3.4 + float3(.10, .055, .05)) * band * (.25 + .9 * give) * .85;
    return seen * lerp(.16, 1, ao * ao) * amb;
}
// Velvet, silk, lace, feathers, fur (kind 6, and the cloth of the neon sash, kind 3): black stays black. No mirror of the room,
// only the colour itself, deep in the folds, a bloom of its own colour where it turns away, a soft silk light on the backs.
float3 ClothSeen(float3 albedo, float give, float rough, float ao, float3 N, float3 V, float3 amb)
{
    float3 key = normalize(float3(0, 1.05, 0) + V * .75 + cross(float3(0, 1, 0), V) * .55), h = normalize(key + V); float nv = saturate(dot(N, V)), rim = 1 - nv, wrap = saturate(dot(N, key) * .70 + .30), lum = dot(albedo, float3(.3, .5, .2));
    float3 seen = albedo * (float3(.20, .20, .26) * (N.y * .5 + .5) + float3(1.34, 1.26, 1.18) * wrap * wrap);
    seen += give * (albedo * 2.3 + .10 * lum) * (pow(rim, 2.2) * .85 + pow(saturate(dot(N, h)), 9) * .62);
    seen += (albedo * 1.2 + .010) * pow(saturate(dot(N, h)), lerp(70, 14, rough)) * (1 - rough) * 1.6;
    return seen * lerp(.22, 1, saturate(ao * ao * 1.1)) * amb;
}
