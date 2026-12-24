// The road: aurora turned solid. uv.x runs -1..1 across, uv.y in metres along it; the normal is the way to its right side.
Shader "StarlightCabaret/HighRibbon"
{
    Properties{_Lift("Lift",Range(0,1))=0 _Show("Show",Range(0,1))=1 _Shake("Shake",Range(0,1))=0 _Flare("Flare",Range(0,1))=0 _Reach("Reach",Float)=999 _Invite("Invite",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Transparent+20" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Reach,_Lift,_Show,_Shake,_Flare,_Invite;
            float4 _Steps[24],_Pairs[8];float _Trod,_Together;
            struct v2f{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float3 at:TEXCOORD1;float4 eye:TEXCOORD2;float lies:TEXCOORD3;};
            v2f vert(appdata_full v)
            {
                v2f o;float3 p=v.vertex.xyz;float s=v.texcoord.y,t=_Time.y;
                // Not let down yet: its first metres hang high and sway. It comes down from afar, its foot last of all.
                float loose=smoothstep(0,1,saturate(_Lift*1.7-.7*smoothstep(0,40,s)))*(1-smoothstep(4,46,s));
                p.y+=loose*(12+sin(s*.3+t*.4)*1.2);
                p+=fold(s,t)*loose*1.6;
                p.y+=_Shake*(1-smoothstep(20,70,s))*.45*sin(s*1.3-t*5)*(.4+.6*_Lift);
                o.at=p;float3 e=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz-p;
                float3 r=v.normal,f=float3(-r.z,0,r.x);
                o.eye=float4(dot(e,r),dot(e,f),e.y,length(e));
                o.uv=float4(v.texcoord.xy,v.texcoord1.x,loose);o.lies=v.texcoord1.y;o.pos=mul(UNITY_MATRIX_VP,mul(unity_ObjectToWorld,float4(p,1)));return o;
            }
            float ridge(float2 p){float n=1-abs(2*fbm2(p)-1);n*=n;return n*n;}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y,s=i.uv.y,side=i.uv.x,u=abs(side),half_=max(i.uv.z,.5);
                float pair=0;[branch]if(_Together>0)[loop]for(int k=0;k<8;k++){float3 d=i.at-_Pairs[k].xyz;d.y*=.5;pair=max(pair,_Pairs[k].w*exp(-dot(d,d)*.055));}
                // Looked into: what lies deeper slides under what lies above it.
                float down=max(abs(i.eye.z),.22*i.eye.w);float2 slide=i.eye.xy/down;
                float2 m=float2(side*half_,s);float2 deep=m-slide*.55,deeper=m-slide*1.7;
                // Folds that run along it, like a curtain seen from above: near ones green, deep ones violet.
                float wander=1.1*sin(s*.10+t*.11)+.6*sin(s*.23-t*.07);
                float a1=ridge(float2(deep.x*1.05+wander,deep.y*.085-t*.050));
                float a2=ridge(float2(deeper.x*.62-wander*.7+9,deeper.y*.055+t*.028));
                float silk=fbm(float2(m.x*3.4+wander*1.4,s*.20-t*.13));
                float far=saturate(1-i.eye.w/70);
                float dust=stars(float2(deep.x*2.6,deep.y*2.6-t*.10),.30,.085,t)+.8*stars(float2(deeper.x*1.7+5,deeper.y*1.7-t*.05),.34,.075,t);
                float ring=0,warm=0;
                [branch]if(_Trod>0)[loop]for(int j=0;j<24;j++)
                {
                    float age=_Steps[j].w;if(age<=0||age>=1)continue;
                    float3 e=i.at-_Steps[j].xyz;float r=length(e.xz),q=1-age,flat=exp(-e.y*e.y*2);
                    ring+=q*q*(exp(-pow((r-age*1.7)*7,2))*.8+.35*exp(-pow((r-age*.95)*10,2)))*flat;
                    warm+=q*q*exp(-r*r*3.2)*flat;
                }
                float wide=lerp(.875,.985,pair)-.02*silk;
                float inside=1-smoothstep(wide-.035,wide+.03,u);
                // The side is the one thing that must be plain: a soft bright hem, with a shade inside it to stand against.
                float hem=exp(-pow((u-wide+.03)*13,2)),bloom=exp(-pow((u-wide+.03)*4.2,2)),shade=smoothstep(wide-.42,wide-.12,u)*(1-smoothstep(wide-.12,wide-.04,u));
                float3 near=aurora(s,t,.05+.25*silk),violet=lerp(float3(.36,.20,.95),float3(.75,.24,.80),.5+.5*sin(s*.06-t*.05));
                float3 c=near*(.09+.20*silk)+lerp(near,aurora(s+60,t,.55),.5+.5*sin(m.x*1.3+s*.07))*a1*.70+violet*a2*.80;
                c*=1-.45*shade;
                c+=lerp(near,1,.35)*pow(a1,3)*.26;
                c+=float3(.85,1,.97)*dust*.9*far;
                c*=1+.55*pair+.30*_Flare;
                c+=lerp(near,1,.45)*ring+lerp(near,float3(.8,1,.95),.5)*warm*.55;
                // It runs upward from the foot, for whoever wonders where to begin.
                float run=frac(s*.09-t*.42);run=pow(run,5)*(1-run)*9;
                c+=lerp(near,1,.3)*run*_Invite*(1-smoothstep(10,34,s))*(.35+.65*bloom);
                float3 rim=lerp(near,float3(.80,1,.94),.12+.38*hem)*(hem*(.34+.30*silk)+bloom*.27)*(1+.35*pair+.25*sin(s*.5-t*.9)*.4);
                float body=.60+.16*saturate(a1+a2)-.10*(1-far)+.10*shade;
                float a=saturate(body*inside+hem*.45+ring*.25+warm*.2);
                float loose=saturate(i.uv.w*1.0),hang=lerp(1,.60+.4*_Shake,loose);
                float ends=1-smoothstep(_Reach*.55,_Reach,s);
                float k2=_Show*hang*ends*smoothstep(-.1,1.4,s)*i.lies;
                float3 light=c*inside+rim*(1-smoothstep(wide+.02,1.12,u));
                // Hanging, it is light and nothing else; let down, it covers what is under it a little.
                return float4(light*k2*(1+.7*loose),a*k2*(1-.85*loose));
            }
            ENDCG
        }
    }
}
