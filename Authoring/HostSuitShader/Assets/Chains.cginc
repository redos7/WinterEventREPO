// Cloth and hair on spring chains (Mod/HostChains.cs works them out). Movement 30: a sheet hung between neighbours, 31: a
// single line that takes its piece along and turns it. Only what the chains have moved is told, so at rest nothing changes.
#ifndef HOST_CHAINS
#define HOST_CHAINS
float4 _ChainAt[160];     // how far each point is from where it was modelled, in the frame of the socket it is on
float4 _ChainOf[32];     // x first point, y how many, z length in metres
float3 ChainGone(int c, float u, out float3 slope)
{
    float4 k = _ChainOf[c]; int n = max((int)k.y, 2), o = (int)k.x; float x = saturate(u) * (n - 1.001); int i = (int)x; float f = x - i, f2 = f * f, f3 = f2 * f;
    float3 a = _ChainAt[o + max(i - 1, 0)].xyz, b = _ChainAt[o + i].xyz, d = _ChainAt[o + i + 1].xyz, e = _ChainAt[o + min(i + 2, n - 1)].xyz, m0 = (d - a) * .5, m1 = (e - b) * .5;
    slope = ((6 * f - 6 * f2) * (d - b) + (3 * f2 - 4 * f + 1) * m0 + (3 * f2 - 2 * f) * m1) * (n - 1) / max(k.z, .01);
    return b * (2 * f3 - 3 * f2 + 1) + m0 * (f3 - 2 * f2 + f) + d * (3 * f2 - 2 * f3) + m1 * (f3 - f2);
}
void ChainMove(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 at)
{
    float3 s, t; int c = (int)at.z;
    if (pivot.w < 30.5)
    {
        // The pull along the threads turns the light on the cloth with it.
        float f = at.z - c; float3 g = ChainGone(c, axis.w, s); if (f > .001) { float3 h = ChainGone(c + 1, axis.w, t); f = f * f * (3 - 2 * f); g = lerp(g, h, f); s = lerp(s, t, f); }
        p += g; float3 down = float3(0, -1, 0), now = normalize(down + s), x = cross(down, now); n = normalize(n + cross(x, n)); return;
    }
    float3 g = ChainGone((int)(at.z + .5), axis.w, s), now = normalize(axis.xyz + s), x = cross(axis.xyz, now); float k = dot(axis.xyz, now), w = 1 / (1 + max(k, -.95));
    float3 q = p - pivot.xyz; q = q * k + cross(x, q) + x * dot(x, q) * w; n = n * k + cross(x, n) + x * dot(x, n) * w; p = pivot.xyz + g + q;
}
#endif
