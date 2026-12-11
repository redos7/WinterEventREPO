// The drink in a cup, drawn by the GPU (mod 2.25). The mesh is the vessel's inside as a closed volume (its walls and its
// bottom, the vessel's own profile); everything of it above the surface is cut away here, per pixel. The surface itself is
// drawn where the inside's far wall or bottom shows through it: the view ray is met with the surface's plane and the pixel
// becomes that point of the surface (lit and coloured as it; its depth stays the wall's, which lies a little inside the
// vessel's own inner wall, so that the drink shows in front of that wall without writing depth of its own). The plane, its ripples and how stirred the drink is come per cup from
// DrinkLiquid (a MaterialPropertyBlock); the vessel's profile and the drink's colours per kind from DrinkModels.
#ifndef CABARET_LIQUID_INCLUDED
#define CABARET_LIQUID_INCLUDED
#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"

sampler2D _PaintTex;
float4 _Body;
float4 _Ambient;      // the cups' own ambient (one colour: the hall's night), so that nothing per cup breaks instancing          // the drink's own colour, seen in it (scattered)
float4 _Absorb;        // how much of red, green and blue a metre of it takes (Beer–Lambert), w: 1 for a glass
float4 _Shape;         // x axis offset, y bottom, z lip, w the inner wall's widest radius
float4 _Finish;        // x smoothness, y foam (froth: matte, fine-grained), z fizz (sparkle), w paint strength over the depth colour
float _Profile[17];    // the inner wall's radius at 17 even heights from the bottom to the lip

UNITY_INSTANCING_BUFFER_START(LiquidPerCup)
    UNITY_DEFINE_INSTANCED_PROP(float4,_Plane)   // the surface n·p = d in the vessel's frame, about its axis
    UNITY_DEFINE_INSTANCED_PROP(float4,_RipA)    // a ring of ripples: x, z where it began, the time it began, its height (m)
    UNITY_DEFINE_INSTANCED_PROP(float4,_RipB)
    UNITY_DEFINE_INSTANCED_PROP(float4,_Stir)    // x how stirred the surface is (0..1), y the drink's speed of slope, zw unused
UNITY_INSTANCING_BUFFER_END(LiquidPerCup)

struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct v2f
{
    float4 pos:SV_POSITION;
    float3 obj:TEXCOORD0;
    float3 world:TEXCOORD1;
    float3 nrm:TEXCOORD3;
    UNITY_FOG_COORDS(2)
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

v2f vert(appdata v)
{
    v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_TRANSFER_INSTANCE_ID(v,o);
    o.pos=UnityObjectToClipPos(v.vertex);o.obj=v.vertex.xyz;o.nrm=v.normal;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
    UNITY_TRANSFER_FOG(o,o.pos);
    return o;
}

float WallR(float y)
{
    float f=saturate((y-_Shape.y)/max(_Shape.z-_Shape.y,1e-4))*16;int i=min((int)f,15);
    return lerp(_Profile[i],_Profile[i+1],f-i);
}

// A ring of ripples running out from where the drink was struck: a short wave packet that spreads at a capillary-gravity
// wave's pace and dies away in a couple of seconds. Height (m) and its slope.
float Ring(float2 p,float4 r,out float2 slope)
{
    slope=0;float age=_Time.y-r.z;
    if(r.w==0||age<0||age>3)return 0;
    float2 d=p-r.xy;float dist=length(d)+1e-5;
    float front=dist-.2*age-.004,width=.006+.01*age;
    float g=exp(-front*front/(width*width)),k=6.2832/.011,fade=r.w*exp(-1.9*age);
    float h=fade*g*cos(k*front);
    float dh=fade*g*(-2*front/(width*width)*cos(k*front)-k*sin(k*front));
    slope=dh*d/dist;
    return h;
}
float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
// Fine chop over a stirred surface: two crossing travelling waves, cheap.
float2 Chop(float2 p,float stir)
{
    float t=_Time.y;
    float2 a=float2(cos(p.x*420+t*9.1+sin(p.y*230)),cos(p.y*390-t*8.3+sin(p.x*260)));
    return a*.06*stir;
}

struct Seen { bool cap; float3 at; float3 n; float rip; };

// What this pixel shows: a point of the surface (cap) or of the drink's side (body), or nothing (clip).
Seen Look(v2f i,float unused,float4 plane,out float3 eyeO)
{
    Seen s;s.cap=false;s.at=i.obj;s.n=0;s.rip=0;
    float3 axis=float3(_Shape.x,0,0);
    float3 q=i.obj-axis;
    eyeO=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz-axis;
    float3 n=plane.xyz;float d=plane.w;
    float2 sa,sb;
    float rip=Ring(q.xz,UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_RipA),sa)+Ring(q.xz,UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_RipB),sb);
    float above=dot(n,q)-d-rip;
    // Which side of the volume this is, from its own outward normal (VFACE turns over in a flipped render target).
    float facing=dot(i.nrm,eyeO-q);
    if(facing>0)
    {
        clip(-above);
        s.at=q;s.rip=above;return s;
    }
    // The far wall or bottom: shown only as the surface the eye looks down through to it.
    float eyeAbove=dot(n,eyeO)-d;
    float3 dir=q-eyeO;float dn=dot(n,dir);
    clip(eyeAbove);clip(-dn-1e-6);
    float t=-eyeAbove/dn;
    clip(t);clip(1-t);
    float3 hit=eyeO+dir*t;
    clip(WallR(hit.y)+.0008-length(hit.xz));
    clip(hit.y-_Shape.y+.0005);
    float2 ra,rb;
    Ring(hit.xz,UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_RipA),ra);Ring(hit.xz,UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_RipB),rb);
    float stir=UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_Stir).x;
    float2 slope=ra+rb+Chop(hit.xz,stir+_Finish.z*.25);
    // The ripples tip the surface's normal (in the vessel's frame), about the plane's own normal.
    float3 tx=normalize(cross(n,float3(0,0,1))),tz=cross(tx,n);
    s.n=normalize(n-tx*slope.x-tz*slope.y);
    s.cap=true;s.at=hit;return s;
}

// How far the eye's ray runs through the drink from a point in it (to the wall, the bottom or back out of the surface).
float Through(float3 p,float3 v,float4 plane)
{
    float r=max(WallR(p.y),1e-3);
    float a=dot(v.xz,v.xz),b=dot(p.xz,v.xz),c=dot(p.xz,p.xz)-r*r;
    float tc=a>1e-6?(-b+sqrt(max(b*b-a*c,0)))/a:1;
    float tb=v.y<-1e-4?(p.y-_Shape.y)/(-v.y):1;
    float vn=dot(plane.xyz,v);float tp=vn>1e-4?(plane.w-dot(plane.xyz,p))/vn:1;
    return clamp(min(tc,min(tb,tp)),0,.3);
}

float DepthOf(float3 objPos)
{
    float4 c=UnityObjectToClipPos(float4(objPos,1));
    return c.z/c.w;
}

// The surface's own look: the drink's paint seen from above (the model's painted drink), darkened toward the wall where the
// meniscus turns it up, glints of fizz.
float3 Paint(float3 hit,float level,out float edge)
{
    float rLevel=max(WallR(clamp(level,_Shape.y,_Shape.z)),.004);
    float2 uv=.5+.5*hit.xz/rLevel;
    float3 c=tex2D(_PaintTex,uv).rgb;
    float gap=WallR(hit.y)-length(hit.xz);
    edge=saturate(1-gap/.0028);
    return c;
}

float3 WorldN(float3 n){return normalize(mul(n,(float3x3)unity_WorldToObject));}

float3 Env(float3 n,float3 v,float smooth)
{
    float3 r=reflect(-v,n);
    half4 e=UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,r,(1-smooth)*6);
    return DecodeHDR(e,unity_SpecCube0_HDR);
}
float Fresnel(float nv){float f=1-saturate(nv);float f2=f*f;return .02+.98*f2*f2*f;}
float Spec(float3 n,float3 v,float3 l,float smooth)
{
    float3 h=normalize(l+v);float p=exp2(10*smooth+1);
    return pow(saturate(dot(n,h)),p)*(p+8)/25.1327;
}
#endif
