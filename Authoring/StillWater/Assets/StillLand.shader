// Everything on the far side: the light is in the vertices (alpha: what glows by itself), lamps add theirs, and the
// air has a colour of its own, so neither the estate's fog nor its lights have to change for it. What a thing is made of
// (uv.x: Authoring/still_water_garden.py) is a grain drawn here, so there is no picture to load.
Shader "StarlightCabaret/StillLand"
{
    Properties
    {
        _MainTex("Paint",2D)="white"{}
        _Tint("Tint",Color)=(1,1,1,1)
        _Air("Air",Color)=(.50,.36,.43,1)
        _AirFar("Air at",Float)=190
        _Sway("Sway",Float)=1
        _Cut("Cut",Range(0,1))=0
        _Glow("Glow",Float)=1.15
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags{"Queue"="Geometry+20" "RenderType"="Opaque"}
        Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;float4 _MainTex_ST,_Tint,_Air;float _AirFar,_Sway,_Cut,_Glow;
            float4 _StillLamps[12],_StillGlow[12]; // world xyz + reach; colour
            float4 _StillTread[8];                 // world xyz of soles in the grass + how much
            struct app{float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 sway:TEXCOORD1;float4 color:COLOR;};
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 light:TEXCOORD1;float3 world:TEXCOORD2;float4 color:COLOR;float4 own:TEXCOORD3;};
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            v2f vert(app v)
            {
                v2f o;float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;
                float k=v.sway.x*_Sway,p=v.sway.y*6.28;
                float gust=sin(_Time.y*.55+w.x*.21+w.z*.17)*.5+.5;
                w.x+=k*(.045+.09*gust)*sin(_Time.y*1.7+p+w.x*.8);
                w.z+=k*(.030+.05*gust)*sin(_Time.y*1.3+p*1.7+w.z*.7);
                [unroll]for(int t=0;t<8;t++)
                {
                    float2 d=w.xz-_StillTread[t].xz;float r=dot(d,d);
                    float press=k*_StillTread[t].w*saturate(1-r*3.2);
                    w.xz+=normalize(d+1e-4)*press*.32;w.y+=press*.16; // down is up over here
                }
                float3 n=UnityObjectToWorldNormal(v.normal),lit=0;
                [unroll]for(int i=0;i<12;i++)
                {
                    float3 d=_StillLamps[i].xyz-w;float r=length(d)/max(_StillLamps[i].w,.01);
                    float fall=saturate(1-r*r);fall*=fall;
                    lit+=_StillGlow[i].rgb*fall*(.45+.55*saturate(dot(n,normalize(d+1e-4))));
                }
                o.light=float4(lit,0);o.world=w;o.color=float4(v.color.rgb*v.color.rgb*2,v.color.a);
                o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.own=float4(v.vertex.xyz,v.uv.x*255);
                o.pos=mul(UNITY_MATRIX_VP,float4(w,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float4 paint=tex2D(_MainTex,i.uv);
                clip(paint.a-_Cut*.5-.0001*_Cut);
                float3 base=paint.rgb*i.color.rgb*_Tint.rgb;
                float glow=i.color.a,away=length(i.world-_WorldSpaceCameraPos);
                // The grain, going out with the distance before it can shimmer.
                float near=saturate(1.25-away/15)*(1-glow);float3 p=i.own.xyz;int kind=(int)(i.own.w+.5);
                [branch]if(near>.01&&kind>0)
                {
                    float3 g=1;
                    [branch]if(kind<=3)
                    {
                        float3 r=kind==1?p.yzx:kind==2?p.xzy:p.xyz;   // across, across, along
                        float a=r.x*1.0+r.y*.83,ring=noise(float2(a*13,r.z*.9)),fine=noise(float2(a*74,r.z*3.1));
                        g=.80+.26*ring+.22*fine-.20*smoothstep(.66,.80,noise(float2(a*33+4,r.z*1.3)));
                    }
                    else if(kind==4)
                    {
                        float a=noise(p.xz*5+p.y*4),b=noise(p.xz*31+p.y*27),moss=smoothstep(.58,.80,noise(p.xz*2.3+p.y*2+9));
                        g=.80+.22*a+.24*b;g=lerp(g,g*float3(.74,.92,.52),moss*.7);
                    }
                    else if(kind==5)
                    {
                        float a=noise(p.xz*2.1),b=noise(p.xz*float2(46,38)),c=noise(p.xz*float2(17,21)+5);
                        g=(.66+.26*a+.36*b*c+.24*c)*lerp(float3(.92,1.02,.86),float3(1.12,1.0,.92),a);
                    }
                    else if(kind==7){float a=(p.x+p.z)*9;g=.66+.40*noise(float2(a*2.4,p.y*3))+.22*noise(float2(a*6,p.y*9));}
                    else {float a=noise(p.xz*15+p.y*13),b=noise(p.zx*5-p.y*6);g=.78+.24*a+.22*b;}
                    base*=lerp(1,g,near);
                }
                float3 c=lerp(base+(base*2.2+.012)*i.light.rgb,base*_Glow,glow);
                float far=saturate(away/_AirFar);
                c=lerp(c,_Air.rgb,far*far*(1-.6*glow));
                return float4(c,1);
            }
            ENDCG
        }
    }
}
