Shader "StarlightCabaret/LibrarySky"
{
 Properties { _Seconds("Time",Float)=0 }
 SubShader {
  Tags { "Queue"="Geometry+480" "RenderType"="Opaque" }
  Cull Off ZWrite On
  Pass {
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Seconds;
   struct v2f { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
   v2f vert(float4 vertex:POSITION) {
    v2f o;
    o.pos=UnityObjectToClipPos(vertex);
    o.ray=mul(unity_ObjectToWorld,vertex).xyz-_WorldSpaceCameraPos;
    return o;
   }
   float hash(float3 p) {
    p=frac(p*.1031); p+=dot(p,p.yxz+33.33);
    return frac((p.x+p.y)*p.z);
   }
   float noise(float3 p) {
    float3 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    float4 a=float4(hash(i),hash(i+float3(1,0,0)),hash(i+float3(0,1,0)),hash(i+float3(1,1,0)));
    i.z+=1;
    float4 b=float4(hash(i),hash(i+float3(1,0,0)),hash(i+float3(0,1,0)),hash(i+float3(1,1,0)));
    float4 c=lerp(a,b,f.z);
    return lerp(lerp(c.x,c.y,f.x),lerp(c.z,c.w,f.x),f.y);
   }
   float cloud(float3 p) {
    float v=0, weight=.54;
    [unroll] for(int i=0;i<5;i++){
     v+=weight*noise(p);p=p.zxy*2.13+float3(2.4,4.1,7.2);weight*=.49;
    }
    return v;
   }
   // A stellar lattice in direction space avoids seams at poles or on the dome.
   float3 stars(float3 d,float scale,float t){
    float3 p=d*scale, id=floor(p);
    float seed=hash(id);
    float3 delta=frac(p)-.25-.5*frac(seed*float3(17,41,73));
    float r=dot(delta,delta);
    float size=.005+pow(seed,14)*.018;
    float pulse=.74+.26*sin(t*(.62+seed*1.6)+seed*319);
    return lerp(float3(.46,.77,1),float3(1,.79,.49),frac(seed*13))*pulse*
      (exp2(-r/size)*1.4+exp2(-r/(size*6))*.12)*smoothstep(.53,.97,seed);
   }
   half4 frag(v2f i):SV_Target {
    float3 d=normalize(i.ray);
    float t=_Seconds;
    float phi=t*.006;
    d.xz=float2(d.x*cos(phi)-d.z*sin(phi),d.z*cos(phi)+d.x*sin(phi));
    float3 p=d*3.1+float3(0,t*.012,3.8);
    float warp=cloud(p);
    float v=cloud(p*2.6+warp*2.9+float3(.02*t,0,1));
    float band=dot(d,normalize(float3(-.21,1,.33)));
    float h=band+(warp-.46)*.93;
    float stream=exp2(-abs(h)*5);
    float dust=smoothstep(.23,.83,v+.31*warp-.12);
    float3 col=float3(.008,.013,.049)+float3(.025,.036,.088)*warp;
    float3 ink=lerp(float3(.23,.07,.57),float3(.017,.54,.72),smoothstep(.27,.76,warp+band*.15));
    col+=ink*(.12+stream*1.46)*dust*dust;
    col+=float3(.62,.36,.31)*exp2(-abs(h+.065)*21)*pow(dust,3);
    col+=stars(d,57,t)+stars(d.zxy,107,t)*.59;
    #ifndef UNITY_COLORSPACE_GAMMA
    col=GammaToLinearSpace(col);
    #endif
    return half4(col,1);
   }
   ENDCG
  }
 }
}
