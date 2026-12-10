#include "UnityCG.cginc"

// These passes re-draw only the emissive swatches already in the wardrobe
// depth buffer. Keep the effect in socket space as characters walk and turn.
sampler2D _MainTex;
half4 _Color;
float _CabaretTime;
struct Varyings
{
    float4 clip : SV_POSITION;
    float3 local : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float3 normal : TEXCOORD2;
    float3 eye : TEXCOORD3;
};
Varyings vert(appdata_base v)
{
    Varyings o;
    o.clip=UnityObjectToClipPos(v.vertex);
    o.uv=v.texcoord.xy;
    o.local=v.vertex.xyz;
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.eye=UnityWorldSpaceViewDir(mul(unity_ObjectToWorld,v.vertex).xyz);
    return o;
}
float edgeLight(Varyings i)
{
    float rim=1-saturate(abs(dot(normalize(i.normal),normalize(i.eye))));
    return rim*rim;
}
half3 pigment(Varyings i)
{
    return tex2D(_MainTex,i.uv).rgb*_Color.rgb;
}
