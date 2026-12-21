Shader "StarlightCabaret/Starlight"
{
 Properties { _Seconds("Time", Float)=0 }
 SubShader {
  Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off ZWrite Off Blend One One ColorMask RGB
  Pass {
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Seconds;
   struct vertexData { float4 vertex:POSITION; half4 color:COLOR; float3 uv:TEXCOORD0; };
   struct pixelData { float4 pos:SV_POSITION; half4 color:COLOR; float3 uv:TEXCOORD0; };
   pixelData vert(vertexData v) {
    pixelData o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.color=v.color;
    o.uv=v.uv;
    return o;
   }
   half4 frag(pixelData i):SV_Target {
    float2 p=i.uv.xy*2-1;
    half3 rgb=i.color.rgb;
    if(i.uv.z>.5){
     // Curtains have a thin luminous hem and soft, wind-blown vertical rays.
     float x=i.uv.x+_Seconds*.08;
     float y=i.uv.y;
     float u=x*61+sin(x*14+_Seconds)*1.9;
     float folds=.56+.23*sin(u)+.14*sin(u*3.37)+.07*sin(7.49*u);
     float ray=exp2(-y*(4+3*folds))*smoothstep(0,.048,y);
     float edge=exp2(-abs(y-.051)*76);
     rgb=lerp(rgb,half3(.36,.09,.85),smoothstep(.09,.8,y));
     rgb*=((.4+folds)*ray+.65*edge)*(1-smoothstep(.68,1,y));
    } else {
     float r=dot(p,p);
     float halo=exp2(-r*6)*.28;
     float spikes=exp2(-min(abs(p.x),abs(p.y))*46-r*5);
     rgb=rgb*(halo+spikes*.52)+lerp(rgb,1,.55)*exp2(-r*110);
    }
    return half4(rgb*i.color.a,0);
   }
   ENDCG
  }
 }
}
