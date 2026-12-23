// What the sheets of light share: their colours, slowly passing into one another, and the folds they hang in.
// (One small tile of noise, made once by the client: worked out per pixel it cost more than all the rest.)
sampler2D _HighNoise;
float noise(float2 p){return tex2Dlod(_HighNoise,float4((p+.5)/64,0,0)).r;}
float fbm(float2 p){return noise(p)*.55+noise(p*2.13+7.1)*.29+noise(p*4.41+3.7)*.16;}
float3 aurora(float s,float t,float up)
{
    // green at the root, cyan and violet higher and further on; one whole turn takes about two minutes
    float k=.5+.5*sin(s*.045+t*.055),m=.5+.5*sin(s*.031-t*.037+2.1);
    float3 low=lerp(float3(.10,.95,.42),float3(.08,.80,.78),k*.85);
    float3 high=lerp(float3(.42,.28,.98),float3(.92,.30,.72),m*.6);
    return lerp(low,high,saturate(up*(.55+.6*m)));
}
float3 fold(float s,float t){return float3(sin(s*.21+t*.23)+.5*sin(s*.47-t*.31),0,cos(s*.17-t*.19)+.5*sin(s*.39+t*.27));}
