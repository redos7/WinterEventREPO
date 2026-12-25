// The one surface of the host's suits: four painted atlases, lit as a costume is lit in this house (Kin.cginc's idea of it:
// halls are dark, so a costume brings a room of its own with it and takes the scene's lights on top).
//
// _Albedo  sRGB: colour; alpha: holes (lace, torn edges, gaps in a feather), cut at a half
// _Bump    linear, tangent space, OpenGL (green up), xy only
// _Mask    linear: R metal, G roughness, B occlusion, A give: sheen on cloth, light coming through on feathers
// _Glow    sRGB: light of its own; times _GlowGain, times what the suit's own part says (Mod/HostWings.cs, HostGowns.cs)
// Mesh: texcoord0 tangent + sign, 1 pivot + movement, 2 axis + weight, 3 atlas uv + two numbers for the movement;
//       colour R how light (128 as painted), G how much of the glow (255 all), B kind of light, A occlusion of its place.
// Kinds of light: 0 as painted, 1 breathes slowly (feathers), 2 embers and lava, 3 neon, 4 flashes when it turns (cut stones).
#ifndef HOST_ATLAS
#define HOST_ATLAS
#include "HostCommon.cginc"
sampler2D _Albedo, _Bump, _Mask, _Glow; float4 _GlowGain, _SheenTint, _ThroughTint;

float3 BumpAt(float2 uv) { float3 n; n.xy = tex2D(_Bump, uv).xy * 2 - 1; n.z = sqrt(saturate(1 - dot(n.xy, n.xy))); return n; }
// The room in a mirror as rough as r: sharp windows for polish, a soft sky for leather.
float RoomAt(float3 d, float r)
{
    float soft = .16 + .42 * smoothstep(-.35, .95, d.y) + .26 * exp(-(d.y - .22) * (d.y - .22) * 3);
    return lerp(Room(d), soft, smoothstep(.18, .72, r));
}
struct Lit { float3 albedo, glow, seen; float metal, rough, ao, give; };
// N to the eye's side, V towards the eye, amb the light there is.
void Light(inout Lit m, float3 N, float3 V, float3 amb, int kind, float heat)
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
    float f = pow(rim, 5); float3 cloth = lerp(.04, .5, f * (1 - m.rough)) * room * occl * 1.6;
    // Metal: brown in its hollows, its own colour, nearly white where a window stands in it.
    float e = room * lerp(.30, 1, occl) * lerp(1.10, .80, m.rough);
    float3 metal = Metal(m.albedo, e) * lerp(.42, 1, ao) * 1.22 + m.albedo * wrap * .22 * m.rough;
    float3 sheen = m.give * (pow(rim, 2.4) * lerp(m.albedo, 1, .35) * .62 + body * pow(saturate(dot(N, key)), 6) * .20) * _SheenTint.rgb * lerp(.4, 1, ao);
    float3 through = m.give * _ThroughTint.rgb * m.albedo * (.35 + .65 * saturate(-dot(N, key) * .6 + .5)) * lerp(.5, 1, ao);
    m.seen = (lerp(diffuse * (1 - .25 * f) + cloth + sheen, metal, m.metal) + through * (1 - m.metal)) * amb;
    float live = kind == 1 ? .82 + .18 * sin(_Clock * .9 + heat * 5) : kind == 2 ? .80 + .20 * sin(_Clock * 1.6 + heat * 9) : kind == 3 ? 1 : 1;
    m.glow *= live * heat;
    if (kind == 4)
    {
        // A cut stone: every facet shows another part of the room, one of them now and then all of it.
        float a = Room(refract(-V, N, .66) * float3(-1, 1, -1)), b = Room(reflect(-V, normalize(N + float3(.21, .13, -.17))));
        m.seen = (m.albedo * (.16 + 1.15 * a * a) + lerp(m.albedo, 1, .7) * (smoothstep(.45, 1.05, room) * 1.05 + smoothstep(.80, 1.15, b) * .9) + m.albedo * rim * rim * .45) * amb;
    }
}
#endif
