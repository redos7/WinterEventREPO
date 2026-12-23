// The road: a sheet of light that bears. uv.x runs -1..1 across, uv.y in metres along it.
Shader "StarlightCabaret/HighRibbon"
{
    Properties{_Lift("Lift",Range(0,1))=0 _Show("Show",Range(0,1))=1 _Shake("Shake",Range(0,1))=0 _Flare("Flare",Range(0,1))=0 _Reach("Reach",Float)=999}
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
            float _Reach,_Lift,_Show,_Shake,_Flare;
            float4 _Steps[24],_Pairs[8];float _Trod,_Together;
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 at:TEXCOORD1;};
            v2f vert(appdata_base v)
            {
                v2f o;float3 p=v.vertex.xyz;float s=v.texcoord.y,t=_Time.y;
                // Not let down yet: its first metres hang high and sway.
                float loose=_Lift*(1-smoothstep(4,46,s));
                p.y+=loose*(11+sin(s*.3+t*.4)*1.2);
                p+=fold(s,t)*loose*1.6;
                p.y+=_Shake*(1-smoothstep(20,70,s))*.55*sin(s*1.3-t*7)*(.4+.6*_Lift);
                o.at=p;o.uv=v.texcoord.xy;o.pos=mul(UNITY_MATRIX_VP,mul(unity_ObjectToWorld,float4(p,1)));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y,s=i.uv.y,u=abs(i.uv.x);
                float pair=0;[branch]if(_Together>0)[loop]for(int k=0;k<8;k++){float3 d=i.at-_Pairs[k].xyz;d.y*=.5;pair=max(pair,_Pairs[k].w*exp(-dot(d,d)*.055));}
                float wide=lerp(.80,.985,pair);
                float inside=1-smoothstep(wide-.10,wide,u),rim=exp(-pow((u-wide+.07)*11,2))+.35*exp(-pow((u-wide+.05)*30,2));
                // currents along it, and slow bright drifts across
                float flow=fbm(float2(s*.16-t*.10,i.uv.x*1.5+.35*sin(s*.11+t*.13)));
                float thread=fbm(float2(s*.05-t*.03,i.uv.x*7+flow*2.2));
                float body=.20+.50*smoothstep(.38,.78,flow)+.26*smoothstep(.5,.8,thread);
                float ring=0;
                [branch]if(_Trod>0)[loop]for(int j=0;j<24;j++)
                {
                    float age=_Steps[j].w;if(age<=0||age>=1)continue;
                    float3 e=i.at-_Steps[j].xyz;float r=length(e.xz);float q=1-age;
                    ring+=q*q*(exp(-pow((r-age*1.45)*9,2))+.45*exp(-pow((r-age*.85)*12,2))+.8*q*q*exp(-r*r*14))*exp(-e.y*e.y*2);
                }
                float3 tint=aurora(s,t,.10+.55*flow);
                float power=1+.6*pair+.35*_Flare;
                // Sheets that slide over one another, brightest where they fold.
                float sheet2=pow(fbm(float2(s*.09+t*.045,i.uv.x*2.6-t*.03+3.1*flow)),1.5);
                float3 c=tint*(.16+.62*body+.62*sheet2)*power+aurora(s+40,t,.9)*sheet2*.40+tint*rim*(.34+.36*pair)+lerp(tint,1,.55)*ring*.95;
                float a=saturate((.52+.34*body+.18*pair)*inside+rim*.35+ring*.3);
                float loose=_Lift*(1-smoothstep(10,60,s)),hang=lerp(1,.60+.4*_Shake,loose);
                float k2=_Show*hang;
                float ends=1-smoothstep(_Reach*.55,_Reach,s);
                float3 light=c*(inside*.92+rim*.6)+tint*.10*(1-inside)*(1-smoothstep(wide,1,u));
                // Hanging, it is light and nothing else; let down, it covers what is under it a little.
                return float4(light*k2*ends*(1+.9*loose),a*k2*ends*.86*(1-.8*loose));
            }
            ENDCG
        }
    }
}
