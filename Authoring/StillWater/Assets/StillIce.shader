// The skin of the dark ice, over what is under it: a soft edge, cracks, a sheen; and water when it opens.
Shader "StarlightCabaret/StillIce"
{
    Properties{_Shown("Shown",Range(0,1))=1 _Open("Open",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Geometry+480" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Shown,_Open;
            struct v2f{float4 pos:SV_POSITION;float2 p:TEXCOORD0;float3 world:TEXCOORD1;};
            v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.p=v.vertex.xz;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float rim(float2 p){float a=atan2(p.y,p.x);return length(p)+.10*sin(a*3+1)+.06*sin(a*7)+.05*(noise(p*5)-.5);}
            float crack(float2 p,float2 a,float2 b){float2 d=b-a;float t=saturate(dot(p-a,d)/dot(d,d));
                float2 q=p-a-d*t;q+=.05*(noise(p*6)-.5);return smoothstep(.014,.0,length(q))*(1-t*.6);}
            float4 frag(v2f i):SV_Target
            {
                float r=rim(i.p),R=1.55*_Shown;clip(R+.42-r);
                float3 v=normalize(_WorldSpaceCameraPos-i.world);
                float f=.03+.97*pow(1-saturate(v.y),5);
                float lines=crack(i.p,float2(.1,-.2),float2(1.4,.5))+crack(i.p,float2(.1,-.2),float2(-1.1,-1.0))+crack(i.p,float2(-.5,-.55),float2(-1.5,.2))+crack(i.p,float2(.7,.08),float2(.4,1.4));
                float bubbles=smoothstep(.80,.9,noise(i.p*9))*smoothstep(.55,.7,noise(i.p*2+4));
                float frost=smoothstep(R-.34,R+.02,r)*(.55+.45*noise(i.p*14));
                float3 c=lerp(float3(.10,.17,.27),float3(.62,.75,.88),saturate(frost+lines));
                float ripple=sin(length(i.p)*16-_Time.y*7)*.5+.5;
                float a=saturate(.10+f*.45+lines*.55*(1-_Open)+bubbles*.22*(1-_Open)+frost*.8*(1-.6*_Open)+ripple*.16*_Open);
                a*=smoothstep(R+.42,R+.02,r);
                return float4(c,a*_Shown);
            }
            ENDCG
        }
    }
}
