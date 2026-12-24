// A reindeer of night air: dark blue with a silver back, stars in its coat, its antlers alight. It moves in here:
// uv.x which part (0 body, 1..4 legs, 5 neck and head, 6 tail), uv.y how far down a leg; colour: rgb its tint, a its own light.
Shader "StarlightCabaret/HighDeer"
{
    Properties{_Show("Show",Range(0,1))=1 _Phase("Phase",Float)=0 _Gait("Gait",Range(0,1))=0 _Neck("Neck",Float)=0 _Look("Look",Float)=0 _Joy("Joy",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Transparent-8" "RenderType"="Transparent"}
        ZWrite On Cull Back Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Phase,_Gait,_Neck,_Look,_Joy;
            struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float3 o:TEXCOORD2;float4 color:COLOR;};
            void swing(inout float3 p,inout float3 n,float3 at,float a)
            {
                float s,c;sincos(a,s,c);p-=at;p=float3(p.x,p.y*c-p.z*s,p.y*s+p.z*c)+at;n=float3(n.x,n.y*c-n.z*s,n.y*s+n.z*c);
            }
            v2f vert(appdata_full v)
            {
                v2f o;float3 p=v.vertex.xyz,n=v.normal;float part=v.texcoord.x,low=v.texcoord.y;o.o=p;
                if(part>.5&&part<4.5)
                {
                    float back=step(2.5,part),left=frac(part*.5)*2;float ph=_Phase+back*2.7+left*.75;
                    float hip=back>.5?-.46:.44;
                    // The knee first, then the hip: a gallop when it flies, next to nothing when it stands.
                    float bend=_Gait*(.55+.65*sin(ph+1.3));bend=max(bend,0)*(back>.5?-1:1);
                    if(low>0)swing(p,n,float3(0,.62,hip+(back>.5?-.05:0)),bend*smoothstep(0,.12,low)*(back>.5?-1.15:1.2));
                    swing(p,n,float3(0,1.02,hip),_Gait*(.62*sin(ph)-(back>.5?-.10:.18)));
                }
                else if(part>4.5&&part<5.5)
                {
                    float w=saturate((p.z-.42)*2.2+(p.y-1.2)*1.4);
                    swing(p,n,float3(0,1.18,.46),(_Neck+_Gait*(.16*sin(_Phase+.6)+.10))*smoothstep(0,1,w));
                    float s,c;sincos(_Look*smoothstep(.2,1.4,w),s,c);float2 q=float2(p.x,p.z-.50);p.xz=float2(q.x*c+q.y*s,-q.x*s+q.y*c)+float2(0,.50);n.xz=float2(n.x*c+n.z*s,-n.x*s+n.z*c);
                }
                else if(part>5.5)swing(p,n,float3(0,1.22,-.62),.35*sin(_Time.y*2.1)*(.3+_Joy));
                p.y+=_Gait*.07*sin(_Phase*1.0+2);swing(p,n,float3(0,1,0),_Gait*.11*sin(_Phase+.9));
                o.w=mul(unity_ObjectToWorld,float4(p,1)).xyz;o.n=UnityObjectToWorldNormal(n);o.color=v.color;o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float3 n=normalize(i.n),e=normalize(_WorldSpaceCameraPos-i.w);
                float moon=saturate(dot(n,normalize(float3(-.35,.72,.60)))*.7+.3),rim=pow(1-saturate(dot(n,e)),2.4);
                float3 c=i.color.rgb*(.42+.80*moon*moon);
                c+=aurora(i.w.x+i.w.z*2,t,.25+.4*i.o.y*.5)*(rim*.75+.10*saturate(-n.y));
                c+=float3(.75,.9,1)*rim*rim*.55;
                float3 b=abs(i.o);c+=float3(.9,1,1)*stars(float2(i.o.z*7+i.o.x*3,i.o.y*7),.30,.10,t)*(1-i.color.a)*(.8+1.2*_Joy)*saturate(2-b.y*.4);
                c+=i.color.rgb*i.color.a*(1.15+.35*sin(t*1.3+i.w.x)+1.1*_Joy);
                return float4(c*_Show,_Show);
            }
            ENDCG
        }
    }
}
