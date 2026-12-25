// Shared by the four suits of the host's. Movement and light are the kin's (../FineryKinShader/Assets/Kin.cginc, copied beside
// this one by build.py). Kinds of surface: 0..9 here, 30..49 Wings.cginc, 50..69 Gowns.cginc. Kinds of movement: 0..9 the
// kin's (1 = cloth), 10..19 Wings.cginc, 20..29 Gowns.cginc.
#ifndef HOST_COMMON
#define HOST_COMMON
#include "Kin.cginc"
sampler2D _Art;                                 // artN.png of the suit, if it has one
struct Look
{
    float3 base, emit;                          // linear; emit is what is seen, base takes the lights of the scene
    float metal, smooth, ao;
    float4 at;                                  // uv, extra, fold, as the mesh gives them
    float3 spot;                                // where it is at rest, in its socket's frame
    float rank;                                 // the finish's last number
    float3 N, we, amb;                          // world: normal to the eye, towards the eye, the light there is
    float nv, rim, lamp, sky, px, side;
};
#endif
