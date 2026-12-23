// Shared by the lit and the clear surfaces of the suit. Every moving part turns here, so a socket stays one draw.
#ifndef FINERY_INCLUDED
#define FINERY_INCLUDED
float _Phase;        // the movement's own time, in seconds; it may run backwards
float _Clock;        // seconds, always forwards
float4 _Hands;       // hour, minute, second (radians), and how much of the extra hour it is
float4 _Drag;        // which way loose things trail, in the body's frame; w is the depth of the ripple
float _Live;         // 0 a statue, 1 awake
float _Near;         // 1 close by, 0 far off

float3 Turn(float3 v, float3 k, float a) { float s, c; sincos(a, s, c); return v * c + cross(k, v) * s + k * dot(k, v) * (1 - c); }

void Move(inout float3 p, inout float3 n, float4 pivot, float4 axis, float4 more)
{
    int kind = (int)(pivot.w + .5);
    if (kind == 0) return;
    float3 k = axis.xyz; float a = 0;
    if (kind == 1) a = _Phase * axis.w * .42;
    else if (kind == 2) a = _Hands.x;
    else if (kind == 3) a = _Hands.y;
    else if (kind == 4) a = _Hands.z;
    else if (kind == 5) a = 2.5 * sin(_Phase * 6.2831853);
    else if (kind == 6) a = .16 * clamp(6 * sin(_Phase * 6.2831853), -1, 1);
    else if (kind == 11) { float b = _Phase * 2; a = -(floor(b) + smoothstep(0, .22, frac(b))) * 6.2831853 / 30; }
    else if (kind == 7)
    {
        float travel = _Phase * .055; float3 c = pivot.xyz + float3(-more.x, more.y, 0);
        float roll = travel * (1 + axis.w);
        p = Turn(p - c, k, roll) + Turn(c - pivot.xyz, k, travel) + pivot.xyz;
        p += 0; n = Turn(n, k, roll); return;
    }
    else if (kind == 8) a = _Phase * .16;
    else if (kind == 9)
    {
        float w = axis.w * axis.w;
        float3 d = _Drag.xyz; d.z = min(d.z, .02);
        p += d * w;
        float r = sin(p.x * 13 + _Clock * 2.1) * .5 + sin(p.x * 7 - _Clock * 1.3 + p.y * 9) * .5;
        p.z -= (r + 1) * _Drag.w * w; n = normalize(n + float3(cos(p.x * 13 + _Clock * 2.1) * _Drag.w * w * 7, 0, 0));
        return;
    }
    else if (kind == 10)
    {
        float3 o = cross(k, float3(0, -1, 0));      // outward
        a = clamp(dot(_Drag.xyz, o) * 2.2 + _Drag.y * 2.4 + .02 * sin(_Clock * 2.3 + o.x * 5 + o.z * 3), 0, .75);
    }
    p = Turn(p - pivot.xyz, k, a) + pivot.xyz; n = Turn(n, k, a);
}
#endif
