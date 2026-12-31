// A bottle with wine in it, as one closed body of glass (part 3 of the drinks, 2.37). Nothing in it is simulated: for every pixel the
// look is followed through the glass into the hollow of the bottle, which is known as a radius at 33 heights, and what it meets there is
// drawn: the wet wall, the foam, the wine's surface from above or from below, bubbles in the depth, the far wall, and at last what
// stands behind the bottle, bent by the glass and coloured by as much wine as one looks through. The game says a handful of numbers per
// bottle: where the surface lies and how it leans (a damped spring), how restless it is, how high the foam stands, how high the wall is
// still wet. It is right from every side, lying and upside down as well.
Shader "StarlightCabaret/Bottle"
{
    Properties
    {
        _Wine ("Light the wine gives back", Color) = (.95,.76,.34,1)
        _Take ("What a metre of wine takes (rgb)", Vector) = (3.5,7,26,0)
        _Glass ("What the glass lets through", Color) = (.80,.92,.74,1)
        _Hollow ("Bottom and top of the hollow, widest radius, outer radius", Vector) = (.012,.345,.047,.052)
        _Plane ("Surface n.p=d, in the bottle's frame", Vector) = (0,1,0,.24)
        _State ("Restless 0..1, foam (m), bubbles 0..1, wall wet up to (m)", Vector) = (0,.004,.3,0)
        _Ambient ("The room's ambient light", Color) = (.055,.045,.075,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-8" "IgnoreProjector"="True" "DisableBatching"="True" }
        GrabPass { "_StarlightBehindBottle" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "AutoLight.cginc"
        float4 _Wine,_Take,_Glass,_Hollow,_Plane,_State,_Ambient;float _Inner[33];
        sampler2D _StarlightBehindBottle;
        struct v2f { float4 pos:SV_POSITION;float3 obj:TEXCOORD0;float3 nrm:TEXCOORD1;float3 world:TEXCOORD2;float4 grab:TEXCOORD3;UNITY_FOG_COORDS(4) };
        v2f vert(appdata_base v)
        {
            v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.obj=v.vertex.xyz;o.nrm=v.normal;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
            o.grab=ComputeGrabScreenPos(o.pos);UNITY_TRANSFER_FOG(o,o.pos);return o;
        }
        float Wall(float y){float f=saturate((y-_Hollow.x)/(_Hollow.y-_Hollow.x))*32;int i=min((int)f,31);return lerp(_Inner[i],_Inner[i+1],f-i);}
        // Under nought inside the hollow.
        float Out(float3 p){return max(length(p.xz)-Wall(p.y),max(_Hollow.x-p.y,p.y-_Hollow.y));}
        float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
        float Noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);}
        // Waves of a stirred surface: three trains crossing, and their slope.
        float Waves(float2 p,out float2 slope)
        {
            float t=_Time.y,a=_State.x*.0042;slope=0;float h=0;
            float2 k0=float2(88,31),k1=float2(-52,97),k2=float2(141,-116);
            float s,c;sincos(dot(p,k0)+t*13,s,c);h+=s;slope+=k0*c;sincos(dot(p,k1)-t*11,s,c);h+=s*.7;slope+=k1*c*.7;sincos(dot(p,k2)+t*19,s,c);h+=s*.3;slope+=k2*c*.3;
            slope*=a;return h*a;
        }
        float Over(float3 p){float2 s;return dot(_Plane.xyz,p)-_Plane.w-Waves(p.xz,s);}
        float3 Env(float3 n,float3 v,float rough){half4 e=UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,reflect(-v,n),rough*6);return DecodeHDR(e,unity_SpecCube0_HDR);}
        float Fresnel(float nv,float f0){float f=1-saturate(nv);float f2=f*f;return f0+(1-f0)*f2*f2*f;}
        float Spec(float3 n,float3 v,float3 l,float smooth){float3 h=normalize(l+v);float p=exp2(10*smooth+1);return pow(saturate(dot(n,h)),p)*(p+8)/25.1327;}
        float3 WorldN(float3 n){return normalize(mul(n,(float3x3)unity_WorldToObject));}
        // Foam: cells of many sizes that slowly shift, small and dense at the wine, large and bright on top.
        float Cells(float2 p){float2 i=floor(p),f=frac(p);float d=8;for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){float2 g=float2(x,y),o=float2(Hash(i+g),Hash(i+g+17));o=.5+.42*sin(_Time.y*.35+6.2832*o);d=min(d,length(g+o-f));}return d;}
        float3 Foam(float3 p,float up){float a=atan2(p.z,p.x);float2 q=float2(a*Wall(p.y),p.y);float big=Cells(q*260),small=Cells(q*640+3);float v=lerp(1-small*.55,1-big*.8,saturate(up));return lerp(float3(.93,.86,.70),float3(1,.98,.93),saturate(up))*(.55+.5*v);}
        // Bubbles rise on three shells inside one another, so that the near ones pass before the far ones.
        float Bubbles(float3 a,float3 dir,float reach)
        {
            float sum=0,seen=_State.z;if(seen<=.001)return 0;
            for(int k=0;k<4;k++)
            {
                float part=.93-.21*k;float A=dot(dir.xz,dir.xz),B=dot(a.xz,dir.xz);float r=_Hollow.z*part,C=dot(a.xz,a.xz)-r*r,D=B*B-A*C;if(D<0||A<1e-6)continue;
                for(int s=-1;s<=1;s+=2)
                {
                    float t=(-B+s*sqrt(D))/A;if(t<0||t>reach)continue;float3 p=a+dir*t;if(Over(p)>-.002)continue;
                    float ring=floor(6.2832*r/.0075),turn=atan2(p.z,p.x)/6.2832+.5,col=floor(turn*ring),rnd=Hash(float2(col,k*7+3));
                    float speed=.035+.06*rnd,yy=(p.y-_Time.y*speed)/.022+rnd*31;float cell=floor(yy);float on=step(1-seen*.55,Hash(float2(col+k*13,cell)));
                    float2 q=float2((frac(turn*ring)-.5)*.0075,(frac(yy)-.5)*.022+.004*sin(cell*5));float size=.0009+.0011*Hash(float2(cell,col));float d=length(q)/size;
                    sum+=on*saturate((1-d)*3)*(.35+.65*smoothstep(.45,.95,d))*(1-.18*k);
                }
            }
            return sum;
        }
        struct Look { float3 through,light;float2 bend;float glint; };
        Look Follow(v2f i,float3 lamp,float3 lampWay,float ambient)
        {
            Look o;float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz,n=normalize(i.nrm),dir=normalize(i.obj-eye);
            float3 V=normalize(_WorldSpaceCameraPos-i.world),N=WorldN(n);float nv=saturate(dot(N,V));
            // Through the glass: a little bent, and the longer a way through it at the bottle's edge, the greener.
            float3 into=refract(dir,n,1/1.16);if(dot(into,into)<.1)into=dir;float wall=1/max(.16,sqrt(1-(1-nv*nv)/2.3));
            float3 through=pow(max(_Glass.rgb,.02),wall);float3 light=0;o.glint=0;
            float3 lit=lamp*(.35+.65*saturate(dot(N,lampWay)));
            // Into the hollow, and out of it on the far side.
            const int Steps=44;float len=2*_Hollow.w/max(length(into.xz),.13);len=min(len,.40);float t=0,t0=-1,t1=len,was=0;
            [loop] for(int k=0;k<Steps;k++)
            {
                t=len*(k+.5)/Steps;float d=Out(i.obj+into*t);
                if(t0<0){if(d<0){float a=was,b=t;for(int q=0;q<5;q++){float m=(a+b)*.5;if(Out(i.obj+into*m)<0)b=m;else a=m;}t0=b;}}
                else if(d>0){float a=was,b=t;for(int q=0;q<6;q++){float m=(a+b)*.5;if(Out(i.obj+into*m)<0)a=m;else b=m;}t1=a;break;}
                was=t;
            }
            float3 back=n;
            if(t0>=0)
            {
                float3 a=i.obj+into*t0,b=i.obj+into*t1;float la=Over(a),lb=Over(b),foam=_State.y;
                float start=0,wine=0;bool inWine=la<0;float ts=-1;
                if((la<0)!=(lb<0)){float x=la/(la-lb);ts=lerp(t0,t1,x);float3 p=i.obj+into*ts;float e=Over(p);ts+=(la<0?-1:1)*e/max(abs(dot(_Plane.xyz,into)),.2);ts=clamp(ts,t0,t1);}
                float cover=0;float3 veil=0;
                // Foam against the near wall hides what is behind it.
                if(!inWine&&la<foam){float up=saturate(la/max(foam,1e-4));cover=saturate((foam-la)/.0022)*.97;veil=Foam(a,up)*(lit*.95+_Ambient.rgb*ambient*3.2+.02*ambient);}
                // The wall is wet as far up as the wine has been, and dries from the top in streaks.
                if(!inWine&&_State.w>0){float run=Noise(float2(atan2(a.z,a.x)*9,a.y*22+_Time.y*.10));float wet=saturate((_State.w-la-run*.045)/.02)*(1-cover);through*=lerp(1,exp(-_Take.rgb*.006),wet);light+=_Wine.rgb*lit*.05*wet*smoothstep(.62,.8,Noise(float2(atan2(a.z,a.x)*26,a.y*60+_Time.y*.5)));}
                if(inWine)wine=(ts>=0?ts:t1)-t0;else if(ts>=0)wine=t1-ts;
                float3 seen=through*(1-cover);
                if(ts>=0)
                {
                    float3 p=i.obj+into*ts;float2 slope;Waves(p.xz,slope);float3 sn=normalize(_Plane.xyz-float3(slope.x,0,slope.y));float3 wn=WorldN(sn),wv=-normalize(mul((float3x3)unity_ObjectToWorld,into));
                    float edge=saturate(1-(Wall(p.y)-length(p.xz))/.0032);
                    if(!inWine)
                    {
                        // From above: foam lies on it, thicker at the wall; between, it shines.
                        float lies=saturate(foam/.006)*saturate(.35+edge+Noise(p.xz*240+_Time.y*.2)*.9-.45*(1-saturate(foam/.012)));float f=Fresnel(dot(wn,wv),.03);
                        float3 cream=float3(1,.97,.90)*(.6+.45*(1-Cells(p.xz*420)*.8))*(lit+_Ambient.rgb*ambient*3);
                        light+=seen*(lerp(Env(wn,wv,.08)*f*ambient+lamp*Spec(wn,wv,lampWay,.93)*.5+_Wine.rgb*lit*edge*.5,cream,lies));seen*=(1-f)*(1-lies*.95);back=lerp(back,wn,.4);
                    }
                    else
                    {
                        // From below: past the critical angle it is a mirror of the wine beneath it. Foam on it glows through.
                        float cosine=abs(dot(sn,into)),mirror=smoothstep(.70,.60,cosine);float3 wineSeen=exp(-_Take.rgb*wine);
                        float3 glow=_Wine.rgb*(lit*.55+_Ambient.rgb*ambient*2.2)+Env(-wn,wv,.35)*.25*ambient;light+=seen*wineSeen*glow*max(mirror*.8,saturate(foam/.008)*.6);seen*=1-max(mirror*.85,saturate(foam/.008)*.7);back=lerp(back,-wn,.5);
                    }
                    // The bright line where the wine meets the glass.
                    light+=seen*edge*(lit*.55+_Ambient.rgb*ambient*2)*_Wine.rgb;
                }
                float3 passes=exp(-_Take.rgb*wine);
                // The wine glows with the light in it, most where one looks through most of it.
                float3 from=inWine?a:i.obj+into*max(ts,t0);light+=seen*_Wine.rgb*(1-exp(-wine*16))*(lit*.42+_Ambient.rgb*ambient*1.5+lamp*pow(saturate(dot(-V,lampWay)),3)*.6);
                if(wine>.001){float bub=Bubbles(from,into,wine);light+=seen*bub*(lit*.8+_Ambient.rgb*ambient*4+.012*ambient);}
                through=seen*passes;light+=veil*pow(max(_Glass.rgb,.02),wall);
                float3 fn=float3(b.x,0,b.z);fn=dot(fn,fn)>1e-8?normalize(fn):float3(0,-1,0);float3 fw=WorldN(-fn);light+=through*(Env(fw,V,.05)*.10*ambient+lamp*Spec(fw,V,lampWay,.95)*.12);
                o.bend=mul((float3x3)UNITY_MATRIX_V,WorldN(back)).xy*(.010+.10*min(wine+.012,.10))+(b.xz-a.xz)*0;
            }
            else{o.bend=mul((float3x3)UNITY_MATRIX_V,N).xy*.02;through*=.55;light+=_Glass.rgb*(lit*.05+_Ambient.rgb*ambient*.5);}
            // The glass itself: what it mirrors, and the lamps in it.
            float f=Fresnel(nv,.045);light=light*(1-f)+Env(N,V,.02)*f*ambient+lamp*Spec(N,V,lampWay,.97)*.9;through*=1-f;
            o.through=through;o.light=light;return o;
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back ZWrite On Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #pragma multi_compile_fog
            fixed4 frag(v2f i):SV_Target
            {
                float3 L=_WorldSpaceLightPos0.xyz;L=dot(L,L)>1e-4?normalize(L):float3(0,1,0);Look o=Follow(i,_LightColor0.rgb,L,1);
                float2 at=i.grab.xy/i.grab.w-o.bend*float2(1,_ProjectionParams.x<0?1:1);float3 behind=tex2D(_StarlightBehindBottle,at).rgb;
                float3 c=behind*o.through+o.light;UNITY_APPLY_FOG(i.fogCoord,c);return fixed4(c,1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Cull Back ZWrite Off Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #pragma multi_compile_fog
            #pragma multi_compile_fwdadd
            fixed4 frag(v2f i):SV_Target
            {
                float3 L=normalize(_WorldSpaceLightPos0.xyz-i.world*_WorldSpaceLightPos0.w);UNITY_LIGHT_ATTENUATION(a,0,i.world);Look o=Follow(i,_LightColor0.rgb*a,L,0);
                float3 c=o.light;UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));return fixed4(c,1);
            }
            ENDCG
        }
    }
}
