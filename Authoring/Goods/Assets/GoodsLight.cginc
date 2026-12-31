// How light meets the treats of the stall. Beside the game's own surface: light that comes through from behind (peel, pulp, paper,
// sugar), as much as the thing is thin there; and a second, wet or glazed, coat over the first.
#include "UnityPBSLighting.cginc"
struct SurfaceOutputGoods
{
    fixed3 Albedo; fixed3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha;
    /// The colour light takes on its way through, and how much is in its way (0 paper-thin, 1 nothing comes through).
    half3 Through; half Thick;
    /// A thin clear coat: how much of it, and how smooth.
    half Coat, Gloss; fixed3 CoatNormal;
};
SurfaceOutputStandard goodsBase(SurfaceOutputGoods s)
{
    SurfaceOutputStandard r; UNITY_INITIALIZE_OUTPUT(SurfaceOutputStandard, r);
    r.Albedo=s.Albedo; r.Normal=s.Normal; r.Emission=s.Emission; r.Metallic=s.Metallic; r.Smoothness=s.Smoothness; r.Occlusion=s.Occlusion; r.Alpha=s.Alpha;
    return r;
}
half coatLight(half3 n, half3 l, half3 v, half gloss)
{
    half3 h=normalize(l+v); half rough=max(.0025,(1-gloss)*(1-gloss)), nh=saturate(dot(n,h)), d=nh*nh*(rough*rough-1)+1.0001;
    half lh=saturate(dot(l,h));
    return min(24,rough*rough/(d*d*max(.12,lh*lh)*(4*rough+2)))*saturate(dot(n,l));
}
inline half4 LightingGoods(SurfaceOutputGoods s, half3 viewDir, UnityGI gi)
{
    half3 l=gi.light.dir, c=gi.light.color;
    half4 o=LightingStandard(goodsBase(s),viewDir,gi);
    half open_=exp(-3.2*s.Thick);
    // Straight through towards the eye, and softly round the edge of the shadow.
    half3 bent=normalize(l+s.Normal*.42);
    half straight=pow(saturate(dot(viewDir,-bent)),4), round_=saturate(dot(s.Normal,l)*.5+.5), wrap=round_*round_-saturate(dot(s.Normal,l));
    o.rgb+=c*s.Through*open_*(straight*1.35+max(0,wrap)*.60+saturate(-dot(s.Normal,l))*.28);
    half f=.04+.96*pow(1-saturate(dot(s.CoatNormal,viewDir)),5);
    o.rgb=o.rgb*(1-f*s.Coat)+c*coatLight(s.CoatNormal,l,viewDir,s.Gloss)*f*s.Coat*8;
    return o;
}
inline void LightingGoods_GI(SurfaceOutputGoods s, UnityGIInput data, inout UnityGI gi)
{
    LightingStandard_GI(goodsBase(s),data,gi);
}
/// The room's own light through it, for the pass that has it.
half3 roomThrough(half3 n, half3 through, half thick)
{
    #ifdef UNITY_PASS_FORWARDBASE
    // (Never less than a glimmer: out in the yard by night a peeled mandarin was a lump of bronze.)
    return through*exp(-3.2*thick)*(max(0,ShadeSH9(half4(-n,1)))*.55+.07);
    #else
    return 0;
    #endif
}
half3 slope(half2 rg, half strength) { half2 a=(rg*2-1)*strength; return half3(a,sqrt(saturate(1-dot(a,a)))); }
float hash1(float3 p) { p=frac(p*.3183099+.1); p*=17; return frac(p.x*p.y*p.z*(p.x+p.y+p.z)); }
float3 hash3(float3 p) { return float3(hash1(p),hash1(p+19.19),hash1(p+47.7)); }
float value3(float3 p)
{
    float3 i=floor(p),f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(lerp(hash1(i),hash1(i+float3(1,0,0)),f.x),lerp(hash1(i+float3(0,1,0)),hash1(i+float3(1,1,0)),f.x),f.y),
                lerp(lerp(hash1(i+float3(0,0,1)),hash1(i+float3(1,0,1)),f.x),lerp(hash1(i+float3(0,1,1)),hash1(i+1),f.x),f.y),f.z);
}
/// A sheet laid on from three sides, for shapes without a seam to unroll. xy slope, zw as in the sheet.
half4 around(sampler2D t, float3 p, half3 n, float scale)
{
    half3 w=pow(abs(n),4); w/=w.x+w.y+w.z;
    return tex2D(t,p.zy*scale)*w.x+tex2D(t,p.xz*scale)*w.y+tex2D(t,p.xy*scale)*w.z;
}
