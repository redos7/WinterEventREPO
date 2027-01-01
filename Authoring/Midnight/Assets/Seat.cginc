// (The same file as Authoring/FineryKinShader/Assets/Seat.cginc: change both.)
// Whoever leans at the back of a seat (Mod/SeatPlace.cs measures it, Mod/FineryKin.cs says when): a train or coat tails part in the middle and
// go out to both sides of the back; nothing of them goes through it, and what would hang down through the seat stays in it.
// on: how far, 0..1 (_Tuck.w). At 0 nothing here moves a point.
#ifndef KIN_SEAT
#define KIN_SEAT
float4 _SeatRight, _SeatUp, _SeatWay;   // metres of the world from the seat: to the right, up, the way it faces (w: the offset)
float4 _SeatBack;                       // y where its back is at the seat's height, z what it leans by a metre, w how high it is (below 0: without wings)
float4 _SeatLay;                        // under the seat's height: all of the cloth within x to the side stays in it, none beyond y; all behind z, none before w
float4 _SeatRound;                      // a round back: radius at the seat's height, what it grows by a metre, where its middle is; w 0: straight
float SeatMost(float x, float y)
{
    float wing = clamp(x - .10, 0, .20), most = _SeatBack.y + _SeatBack.z * y + (_SeatBack.w > 0 ? 6 * wing * wing * smoothstep(-.055, .105, y) : 0);
    if (_SeatRound.w > .5) { float r = _SeatRound.x + _SeatRound.y * y; most = lerp(min(_SeatRound.z - sqrt(max(r * r - x * x, 0)), -sqrt(max(.0775 - x * x, 0))), -.6, smoothstep(r * 1.05, r * 1.6, x)); /* never into the robot's own trunk */ }
    return most - 9 * smoothstep(0, .08, y - abs(_SeatBack.w));
}
float3 SeatFold(float3 p, float t, float on)
{
    if (on < .001) return p;
    float r = max(length(p.xz), .001), a = atan2(p.x, -p.z), b = abs(a), apart = _SeatLay.x > 1 ? b * .55 : max(1.396 * (1 - exp(-b / .436)), b), si, co;   // (before a bench or a sofa nothing finds room beside it: there they stay close behind the sitter)
    a = (a < 0 ? -1 : 1) * lerp(b, apart, on * smoothstep(0, .55, t)); sincos(a, si, co); p.xz = float2(si, -co) * r;
    float4 w = float4(mul(unity_ObjectToWorld, float4(p, 1)).xyz, 1); float3 s = float3(dot(w, _SeatRight), dot(w, _SeatUp), dot(w, _SeatWay)); float x = abs(s.x), y = s.y;
    float low = -.08, lies = (1 - smoothstep(_SeatLay.x, _SeatLay.y, x)) * (1 - smoothstep(_SeatLay.z, _SeatLay.w, s.z)) * step(y, low); y = lerp(y, low + (y - low) * .10, lies);
    float most = SeatMost(x, y), z = s.z < most ? most + (s.z - most) * .08 : s.z;
    return p + mul((float3x3)unity_WorldToObject, _SeatUp.xyz * (y - s.y) + _SeatWay.xyz * (z - s.z)) * on;
}
#endif
