// What the sheets of light share: their colours, slowly passing into one another, and the folds they hang in.
// (One small tile of noise, made once by the client: worked out per pixel it cost more than all the rest.)
sampler2D _HighNoise;
float noise(float2 p){return tex2Dlod(_HighNoise,float4((p+.5)/64,0,0)).r;}
float fbm(float2 p){return noise(p)*.55+noise(p*2.13+7.1)*.29+noise(p*4.41+3.7)*.16;}
float fbm2(float2 p){return noise(p)*.66+noise(p*2.13+7.1)*.34;}
float2 hash2(float2 p){float3 q=frac(float3(p.xyx)*float3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return frac((q.xx+q.yz)*q.zy);}
float3 aurora(float s,float t,float up)
{
    // green at the root, cyan and violet higher and further on; one whole turn takes about two minutes
    float k=.5+.5*sin(s*.045+t*.055),m=.5+.5*sin(s*.031-t*.037+2.1);
    float3 low=lerp(float3(.10,.95,.42),float3(.08,.80,.78),k*.85);
    float3 high=lerp(float3(.42,.28,.98),float3(.92,.30,.72),m*.6);
    return lerp(low,high,saturate(up*(.55+.6*m)));
}
float3 fold(float s,float t){return float3(sin(s*.21+t*.23)+.5*sin(s*.47-t*.31),0,cos(s*.17-t*.19)+.5*sin(s*.39+t*.27));}
// Small stars, one to a cell at most: `part` of the cells have one, each with its own slow beat.
float stars(float2 p,float part,float size,float t)
{
    float2 c=floor(p),h=hash2(c),d=frac(p)-.5-(h-.5)*.7;
    float k=frac(h.x*17.3+h.y*5.1);
    return step(k,part)*(.35+.65*h.y)*(.72+.28*sin(t*(.7+h.x*1.6)+h.y*40))*exp(-dot(d,d)/(size*size));
}
// The night as ice has it, for whatever is seen in it or through it: deep blue, curtains of light, a pale foot.
float3 heaven(float3 d,float t)
{
    float2 q=d.xz/(abs(d.y)+.45);
    float v=fbm2(q*float2(2.1,1.3)+float2(t*.021,3-t*.013)),band=smoothstep(.44,.80,v);
    float3 c=lerp(float3(.085,.125,.24),float3(.016,.028,.080),saturate(abs(d.y)*1.5));
    c+=aurora(q.x*15+q.y*11,t,.15+.75*band*(.3+saturate(d.y)))*band*(.35+.75*band);
    float moon=saturate(dot(d,float3(0,.462,.887)));moon*=moon;moon*=moon;moon*=moon;
    return c+float3(.62,.70,.86)*(moon*moon*.35+pow(moon,24)*1.6);
}
static const float3 Haze=float3(.150,.190,.300);
