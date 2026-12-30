// Midnight Chimes. A brass instrument lit by a cold sky, a ring of warm lamps,
// a moving strip of light and the shell bursts. All BRDF arithmetic is linear.
Shader "StarlightCabaret/ClockEnamel"
{
    Properties
    {
        _Air("Sky", Color) = (.11,.15,.34,1)
        _AirFar("Far", Float) = 88
        _Glow("Lights", Float) = 1.55
        _Reflection("Lacquer reflection",2D)="black"{}
        _Mirror("Reflection available",Float)=0
        _DialOrigin("Centre",Vector)=(0,0,0,0)
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Geometry+20" "RenderType"="Opaque" }
        Pass
        {
            Cull [_Cull]
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Reflection;
            float4 _Air, _DialOrigin, _ChimeShow;
            float _AirFar, _Glow, _Mirror;
            float4 _StillLamps[12], _StillGlow[12], _ClockFeet[8];
            struct inputData { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct payload {
                float4 pos:SV_POSITION; float4 screen:TEXCOORD0; float3 world:TEXCOORD1;
                float3 n:TEXCOORD2; float3 lamps:TEXCOORD3; float4 color:COLOR;
                nointerpolation uint kind:TEXCOORD4;
            };
            payload vert(inputData v)
            {
                payload o;
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n = UnityObjectToWorldNormal(v.normal);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                o.kind = (uint)round(255*v.uv.x);
                o.color = v.color;
                o.lamps = 0;
                // Broad pools only. The sharp reflections use the per-pixel BRDF.
                [unroll] for(int i=5; i<11; ++i) {
                    float3 d = _StillLamps[i].xyz-o.world;
                    float f = saturate(1-dot(d,d)/max(.01,_StillLamps[i].w*_StillLamps[i].w));
                    o.lamps += _StillGlow[i].rgb*f*f;
                }
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float3 fresnel(float3 f0,float v)
            {
                float k=1-saturate(v), m=k*k;
                return f0+(1-f0)*(m*m*k);
            }
            // Trowbridge-Reitz distribution, height-correlated Smith visibility.
            float3 lobe(float3 n,float3 v,float3 l,float3 diffuse,float3 f0,float r)
            {
                float3 h=normalize(v+l+.00001);
                float nh=saturate(dot(n,h)), nv=max(.035,dot(n,v)), nl=saturate(dot(n,l));
                float aa=r*r; aa*=aa;
                float d=nh*nh*(aa-1)+1;
                float D=aa/(UNITY_PI*d*d);
                float G=.5/max(.0001,nl*sqrt(nv*nv*(1-aa)+aa)+nv*sqrt(nl*nl*(1-aa)+aa));
                float3 F=fresnel(f0,dot(v,h));
                return (diffuse*(1-F)/UNITY_PI+D*G*F)*nl;
            }
            float4 frag(payload i):SV_Target
            {
                uint k=i.kind;
                float3 q=i.world-_DialOrigin.xyz;
                float3 v=_WorldSpaceCameraPos-i.world;
                float dist=max(.01,length(v)); v/=dist;
                float3 n=normalize(i.n+1e-6);
                if(dot(n,v)<0) n=-n;
                float3 paint=saturate(i.color.rgb*i.color.rgb/.42);
                float3 base=pow(max(paint,.001),2.2);
                float glow=i.color.a;
                float metal=k==1 ? .91 : k==4 ? .41 : 0;
                float r=k==1 ? .27 : k==2 ? .21 : k==3 ? .77 : k==4 ? .36 : k==7 ? .18 : k==8 ? .32 : .65;
                float2 uv=q.xz+q.y*float2(.46,.82);
                float detail=1-smoothstep(6,27,dist);
                float grain=noise(uv*18);
                float radial=length(q.xz);
                float lathe=sin(radial*352)*saturate(1-fwidth(radial)*80);
                r=clamp(r+detail*(grain-.5)*.084,.16,.96);
                if(k==2 || k==1) {
                    // Fine rings from turning the brass and a slightly uneven varnish.
                    n=normalize(n+float3((grain-.5)*.018,0,(noise(uv*22)-.5)*.018)*detail);
                    r+=.022*lathe;
                    base*=1+.066*lathe+.085*(grain-.5);
                }
                if(k==3) base*=.94+.12*grain;
                float3 f0=lerp(float3(.042,.042,.042),base,metal);
                float3 diffuse=base*(1-metal);
                float3 refl=reflect(-v,n);
                float3 F=fresnel(f0,dot(n,v));
                float3 moon=normalize(float3(-.54,.76,-.42));
                float3 fill=normalize(float3(.53,.34,.65));
                float dial = step(abs(q.y),.08)*step(radial,12.1);
                float3 sky=lerp(float3(.08,.06,.115),float3(.54,.7,1.06),saturate(.45+.55*n.y));
                float3 col=diffuse*(sky*.69+i.lamps*1.68);
                col+=lobe(n,v,moon,diffuse,f0,r)*float3(1.65,1.92,2.68);
                // Broaden the lantern on the dial so its highlight stops at the
                // inlaid numerals instead of whitening a whole quadrant.
                float pool=dial*(k==2 ? 1 : 0);
                col+=lobe(n,v,fill,diffuse,f0,max(r,.27+.09*pool))*float3(1.52,.72,.29)*(1-.63*pool);
                float3 horizon=lerp(float3(.09,.095,.18),float3(.38,.56,1),saturate(refl.y*1.6));
                float edge=abs(refl.y-.14);
                float row=pow(saturate(1-edge*3.5),3)*(.28+.72*pow(.5+.5*cos(atan2(refl.x,refl.z)*24),4));
                horizon+=float3(3.1,1.32,.32)*row;
                // Replace the distant row of window reflections with local
                // geometry on the polished face. Avoid counting both skies.
                col+=F*horizon*(1-r*.72)*(1-.91*pool*_Mirror);
                float3 warm=float3(1,.36,.08);
                if (dial>0)
                {
                    // A soft contact shadow belongs to each nearby pair of feet.
                    float ao=0;
                    [unroll] for(int a=0;a<8;a++) {
                        float2 off=q.xz-_ClockFeet[a].xz;
                        ao=max(ao,_ClockFeet[a].w*(.44*exp2(-dot(off,off)*4.2)+.35*exp2(-dot(off,off)*20)));
                    }
                    float angle=_ChimeShow.y*6.2831853;
                    float2 arm=float2(sin(angle),cos(angle));
                    float2 off=arm*clamp(dot(q.xz,arm),-1.8,9.65)-q.xz;
                    float sd=dot(off,off);
                    float3 stripL=normalize(float3(off.x,.43,off.y));
                    float3 red=float3(1,.083,.019);
                    col+=lobe(n,v,stripL,diffuse,f0,max(r,.29))*red*(2.2/(sd+.34));
                    col+=(base+.024)*red*exp2(-sd*1.72)*2;
                    // Reflections are projected in screen space from a second
                    // camera mirrored at the enamel. Rougher finishes blur them.
                    if (_Mirror>.5 && (k==2 || k==1)) {
                        float2 st=i.screen.xy/i.screen.w + n.xz*.112;
                        float3 reflected=tex2Dlod(_Reflection,float4(saturate(st),0,r*5.8)).rgb;
                        #if defined(UNITY_COLORSPACE_GAMMA)
                            reflected=GammaToLinearSpace(reflected);
                        #endif
                        float3 film=F*(k==2 ? .78 : .18);
                        col=lerp(col,reflected*1.42,film);
                    }
                    float stamp=smoothstep(10.2,11.92,radial);
                    float baseShade=1-.56*stamp-.63*exp2(-radial*radial*1.4);
                    col*=baseShade*(1-ao);
                }
                if(k==3) {
                    float crystals=pow(saturate(grain+.049*sin(120*dot(n,v))),22);
                    col+=crystals*detail*float3(.85,1.15,1.63);
                }
                if(_ChimeShow.x>0)
                    col+=lobe(n,v,normalize(_StillLamps[10].xyz-i.world+.0001),diffuse,f0,r)*_StillGlow[10].rgb*2.15;
                col+=glow*base*(k==8 ? 2.2 : k==1 ? .9 : 1.09)*_Glow;
                col+=warm*row*glow*.08;
                float mist=saturate(dist/_AirFar);
                col=lerp(col,dot(col,float3(.2126,.7152,.0722))*float3(.45,.6,1.15)+float3(.009,.019,.083),
                    mist*mist*(.91-.46*glow));
                // Gentle shoulder for the game's LDR cameras. Leave saturated
                // red, cool enamel and snow distinct under the fireworks.
                col=col*(1+col*.145)/(1+col*.96);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    col=LinearToGammaSpace(col);
                #endif
                return float4(col,1);
            }
            ENDCG
        }
    }
}
