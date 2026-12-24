// The small town from close by: the painted ramp (Authoring/keepsake.py, winter_glass_art.py) and what each paint lies
// on. Which paint it is, is told by its row in the ramp, so nothing more has to be stored: wood has its grain, brass
// has a room to reflect, snow glitters, and whatever faces the sky out of doors is dusted with frost.
Shader "StarlightCabaret/TownPaint"
{
    Properties
    {
        _MainTex("Paint",2D)="white"{}
        _EmissionMap("Lamps",2D)="black"{}
        _EmissionColor("Lamplight",Color)=(1,1,1,1)
        _Rows("Paints",Float)=27
        _Metres("Metres to a unit",Float)=18
        _Dust("Frost out of doors",Range(0,1))=0
    }
    SubShader
    {
        Tags{"RenderType"="Opaque" "Queue"="Geometry"}
        LOD 200
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard vertex:vert addshadow nolightmap nodynlightmap nometa
        sampler2D _MainTex,_EmissionMap;fixed4 _EmissionColor;float _Rows,_Metres,_Dust;
        struct Input{float2 uv_MainTex;float3 own;float3 ownNormal;float3 worldPos;float3 worldNormal;};
        void vert(inout appdata_full v,out Input o){UNITY_INITIALIZE_OUTPUT(Input,o);o.own=v.vertex.xyz;o.ownNormal=v.normal;}
        float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
        float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
            return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
        // snow ice slate iron | wood log plum red | gold cream brass jade | pine leaf pane light | berry teal stone linen | rose navy skin paper | moss lake copper
        static const float metal[28]={0,0,0,.55, 0,0,0,0, .9,0,.9,0, 0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,.9,0};
        static const float gloss[28]={.12,.80,.25,.48, .26,.30,.42,.46, .72,.20,.66,.50, .12,.18,.2,.2, .85,.66,.22,.10, .30,.42,.45,.10, .12,.85,.66,.2};
        void surf(Input i,inout SurfaceOutputStandard o)
        {
            int row=clamp((int)floor((1-i.uv_MainTex.y)*_Rows),0,27);
            fixed3 base=tex2D(_MainTex,i.uv_MainTex).rgb;fixed3 lit=tex2D(_EmissionMap,i.uv_MainTex).rgb*_EmissionColor.rgb;
            float3 p=i.own*_Metres,n=normalize(i.worldNormal),v=normalize(_WorldSpaceCameraPos-i.worldPos);
            float away=length(_WorldSpaceCameraPos-i.worldPos),near=saturate(1.3-away/16),ndv=saturate(dot(n,v));
            float3 m=abs(i.ownNormal);float level=step(.7,m.y);float side=m.x>m.z?p.z:p.x;
            float3 g=1;bool glows=row==14||row==15;
            [branch]if(near>.01&&!glows)
            {
                if(row==4||row==5||row==6||row==7||row==11)
                {
                    // Planks lie along the wall, posts stand; paint lets the grain through and has worn off in places.
                    bool bare=row<6;float2 q=level>.5?float2(p.z,p.x):bare?float2(side,p.y):float2(p.y,side);
                    float ring=noise(float2(q.x*17,q.y*1.1)),fine=noise(float2(q.x*96,q.y*3.4)),line9=smoothstep(.62,.80,noise(float2(q.x*41+3,q.y*1.5)));
                    g=1+(bare?1:.45)*(.24*(ring-.5)+.26*(fine-.5)-.24*line9);
                    if(!bare){float worn=smoothstep(.76,.84,noise(float2(q.x*23,q.y*5))*.6+noise(q*1.7+9)*.4);base=lerp(base,base*.45+float3(.13,.075,.05),worn*.6);}
                }
                else if(row==2||row==18){float a=noise(p.xz*3+p.y*2.7),b=noise(p.xz*24+p.y*21);g=.78+.24*a+.24*b;}
                else if(row==0){float a=noise(p.xz*4.2+p.y*3),b=noise(p.xz*37+p.y*31);g=.94+.07*a+.07*b;}
                else if(row==9||row==23){g=.92+.10*noise(float2(side*7,p.y*6))+.07*noise(float2(side*48,p.y*44));}
                else if(row==12||row==13){g=.72+.50*noise(float2(side*31+p.y*9,p.y*37));}
                else if(row==19||row==20){g=.90+.12*noise(float2(side*110,p.y*5))+.08*noise(float2(side*6,p.y*120));}
                else if(metal[row]>.3)g=.94+.08*noise(p.xy*5+p.z*4)+.05*noise(float2(side*60,p.y*60));
                g=lerp(1,g,near);
            }
            base*=g;lit*=g;
            float shine=gloss[row],iron=metal[row];
            // Frost settles on whatever looks up, but not in the rooms.
            float inside=step(abs(i.own.x+.113),.252)*step(abs(i.own.z-.015),.212)*step(i.own.y,.62)+step(abs(i.own.x-.164),.107)*step(abs(i.own.z+.012),.119)*step(i.own.y,1.01);
            float dust=_Dust*(1-saturate(inside))*(row!=0&&!glows?1:0)*smoothstep(.35,.9,i.ownNormal.y)*smoothstep(.30,.62,noise(p.xz*2.6+p.y)*.6+noise(p.xz*19)*.4)*(row==18?.42:1);
            base=lerp(base,float3(.74,.82,.94),dust*.75);lit=lerp(lit,float3(.23,.27,.33),dust*.6);shine=lerp(shine,.15,dust);iron*=1-dust;
            // There is no probe here: a night above, snow below, lamps between them.
            float3 r=reflect(-v,n);
            float3 room=lerp(float3(.20,.24,.36),float3(.05,.07,.17),saturate(r.y*1.6+.3))+float3(1,.58,.24)*pow(saturate(1-abs(r.y-.10)*2.6),3)*.75
                +float3(1,.86,.62)*pow(saturate(dot(r,normalize(float3(.42,.42,.80)))),36)*2.1+float3(.55,.72,1)*pow(saturate(dot(r,normalize(float3(-.5,.75,-.3)))),28)*.9;
            float f=pow(1-ndv,5);
            lit+=room*(iron>.3?base*.85*iron:(.03+.6*f)*shine);
            if(row==0||dust>.3)
            {
                // Each grain has its own angle at which it flashes.
                float3 c=floor(p*46);float a=hash(c.xy+c.z*17.3),b=hash(c.zx+c.y*9.1+4);
                float turn=frac(a*7+dot(v,float3(b,a,1-b))*5.5);
                lit+=float3(.80,.90,1)*smoothstep(.965,1,turn)*step(.62,b)*saturate(1.15-away/9)*.75;
                lit+=float3(.16,.24,.42)*pow(1-ndv,3)*.35;
            }
            if(row==14)lit*=.86+.20*noise(float2(side*3.1+_Time.y*.05,p.y*2.3-_Time.y*.09));
            o.Albedo=base*(1-.55*iron);o.Metallic=0;o.Smoothness=shine*.8;o.Emission=lit;o.Occlusion=1;o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Standard"
}
