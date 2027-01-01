// A cocktail in its glass, drawn as one closed body. Nothing in it is simulated or modelled: for every pixel the look is followed through
// the glass (or through the open top) into the hollow, which is known as a radius at 33 heights. On its way it meets the drink's surface,
// the drink itself (colour and light added up through its depth, so that layers, glow and glitter lie IN it), a thing of ice, bubbles, the
// far wall, and at last what stands behind. Opaque things in the glass (a leaf, a stirrer) are ordinary meshes: the camera's depth says where
// the way ends at them. The idea is that of the bottle of sparkling wine (LiquidShaders/Bottle.shader).
Shader "StarlightCabaret/Cocktail"
{
    Properties
    {
        _Glass ("What the glass lets through", Color) = (.97,.99,1,1)
        _Hollow ("Bottom and top of the hollow, widest radius, outer radius", Vector) = (.012,.15,.03,.034)
        _Plane ("Surface n.p=d, in the glass's frame", Vector) = (0,1,0,.12)
        _State ("Restless 0..1, bubbles 0..1, frost 0..1, seed", Vector) = (0,0,0,0)
        _Low ("Colour at the bottom; a: how dense", Color) = (.4,.2,.9,20)
        _Mid ("Colour in the middle; a: how dense", Color) = (.2,.6,.8,20)
        _High ("Colour at the top; a: how dense", Color) = (.2,.9,.5,20)
        _Glow ("Light of its own (rgb), how it wanders", Vector) = (0,0,0,0)
        _Ice ("Thing of ice: 0 none, 1 star, 2 cubes; its radius; its light; height over the surface", Vector) = (0,.02,0,0)
        _IceGlow ("Light in the ice", Color) = (.6,.85,1,1)
        _Glitter ("Flakes: how many 0..1, size, silver to gold, drift", Vector) = (0,1,0,1)
        _Foam ("Foam: how thick (m), picture 0 none 1 fox 2 cat 3 moon, seed, light in it", Vector) = (0,0,0,0)
        _Ambient ("The room's ambient light", Color) = (.055,.045,.075,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-8" "IgnoreProjector"="True" "DisableBatching"="True" }
        GrabPass { "_StarlightBehindCocktail" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "AutoLight.cginc"
        float4 _Glass,_Hollow,_Plane,_State,_Low,_Mid,_High,_Glow,_Ice,_IceGlow,_Glitter,_Foam,_Ambient;float _Inner[33];
        sampler2D _StarlightBehindCocktail;float _CocktailClock;
        // The clock of the world, the same for all who look; without it Unity's own.
        float Now(){return _CocktailClock>0?_CocktailClock:_Time.y;}
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        struct v2f { float4 pos:SV_POSITION;float3 obj:TEXCOORD0;float3 nrm:TEXCOORD1;float3 world:TEXCOORD2;float4 grab:TEXCOORD3;float4 screen:TEXCOORD4;float2 part:TEXCOORD5;UNITY_FOG_COORDS(6) };
        v2f vert(appdata_base v)
        {
            v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.obj=v.vertex.xyz;o.nrm=v.normal;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.part=v.texcoord.xy;
            o.grab=ComputeGrabScreenPos(o.pos);o.screen=ComputeScreenPos(o.pos);COMPUTE_EYEDEPTH(o.screen.z);UNITY_TRANSFER_FOG(o,o.pos);return o;
        }
        float Wall(float y){float f=saturate((y-_Hollow.x)/(_Hollow.y-_Hollow.x))*32;int i=min((int)f,31);return lerp(_Inner[i],_Inner[i+1],f-i);}
        float Out(float3 p){return max(length(p.xz)-Wall(p.y),max(_Hollow.x-p.y,p.y-_Hollow.y));}
        float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
        float Hash3(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
        float Noise(float3 p){float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
            float a=lerp(lerp(Hash3(i),Hash3(i+float3(1,0,0)),f.x),lerp(Hash3(i+float3(0,1,0)),Hash3(i+float3(1,1,0)),f.x),f.y);
            float b=lerp(lerp(Hash3(i+float3(0,0,1)),Hash3(i+float3(1,0,1)),f.x),lerp(Hash3(i+float3(0,1,1)),Hash3(i+1),f.x),f.y);return lerp(a,b,f.z);}
        float Waves(float2 p,out float2 slope)
        {
            float t=Now(),a=_State.x*.0030+.00006;slope=0;float h=0,s,c;float2 k0=float2(88,31),k1=float2(-52,97),k2=float2(141,-116);
            sincos(dot(p,k0)+t*13,s,c);h+=s;slope+=k0*c;sincos(dot(p,k1)-t*11,s,c);h+=s*.7;slope+=k1*c*.7;sincos(dot(p,k2)+t*19,s,c);h+=s*.3;slope+=k2*c*.3;slope*=a;return h*a;
        }
        float Over(float3 p){float2 s;return dot(_Plane.xyz,p)-_Plane.w-Waves(p.xz,s);}
        float3 Room(float3 n,float3 v,float rough){half4 e=UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,reflect(-v,n),rough*6);return DecodeHDR(e,unity_SpecCube0_HDR);}
        float Fresnel(float nv,float f0){float f=1-saturate(nv);float f2=f*f;return f0+(1-f0)*f2*f2*f;}
        float Spec(float3 n,float3 v,float3 l,float smooth){float3 h=normalize(l+v);float p=exp2(10*smooth+1);return pow(saturate(dot(n,h)),p)*(p+8)/25.1327;}
        float3 WorldN(float3 n){return normalize(mul(n,(float3x3)unity_WorldToObject));}

        // ---- the ice
        float Box(float3 p,float3 b,float r){float3 q=abs(p)-b+r;return length(max(q,0))+min(max(q.x,max(q.y,q.z)),0)-r;}
        // A star with points to every side, as it hangs in windows before Christmas: six long ones and eight short, so that it is a star from
        // wherever one looks. It turns slowly.
        float Star(float3 p,float R)
        {
            float s,c;sincos(Now()*.22+_State.w,s,c);p.xz=float2(c*p.x-s*p.z,s*p.x+c*p.z);p.yz=float2(.94*p.y-.34*p.z,.34*p.y+.94*p.z);
            p=abs(p);if(p.x<p.y)p.xy=p.yx;if(p.x<p.z)p.xz=p.zx;if(p.y<p.z)p.yz=p.zy;
            float straight=(max(p.y,p.z)*.93+min(p.y,p.z)*.37-(R-p.x)*.235)*.96;float3 n=float3(.57735,.57735,.57735);float along=dot(p,n);float slant=(length(p-n*along)-(R*.70-along)*.30)*.95;
            return min(straight,slant)-.0003;
        }
        float Cubes(float3 p,float R)
        {
            float d=1;for(int k=0;k<4;k++)
            {
                float a=k*1.7+_State.w,h=Hash(float2(k,_State.w));float3 at=float3(cos(a)*_Hollow.z*.42,-.010-.017*k+.0012*sin(Now()*1.1+k),sin(a)*_Hollow.z*.42);
                float3 q=p-at;float s,c;sincos(a+h*3,s,c);q.xz=float2(c*q.x-s*q.z,s*q.x+c*q.z);sincos(h*1.4-.7,s,c);q.xy=float2(c*q.x-s*q.y,s*q.x+c*q.y);d=min(d,Box(q,R,.0022));
            }
            return d;
        }
        float Ice(float3 p)
        {
            // It floats: it lies in the plane of the surface.
            float3 q=p-float3(0,_Plane.w/max(_Plane.y,.3),0)-_Plane.xyz*_Ice.w;float3 x=normalize(cross(_Plane.xyz,float3(0,0,1))),z=cross(x,_Plane.xyz);q=float3(dot(q,x),dot(q,_Plane.xyz),dot(q,z));
            return _Ice.x>1.5?Cubes(q,_Ice.y):Star(q+float3(0,.0010*sin(Now()*.9),0),_Ice.y);
        }

        // ---- foam: cells of many sizes that slowly shift, and a picture sieved onto it
        float Cells(float2 p){float2 i=floor(p),f=frac(p);float d=8;for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){float2 g=float2(x,y),o=float2(Hash(i+g),Hash(i+g+17));o=.5+.42*sin(Now()*.35+6.2832*o);d=min(d,length(g+o-f));}return d;}
        float Side(float2 q,float2 a,float2 b){float2 e=b-a;return dot(q-a,normalize(float2(e.y,-e.x)));}
        float Tri(float2 q,float2 a,float2 b,float2 c){return max(Side(q,a,b),max(Side(q,b,c),Side(q,c,a)));}
        float Dot(float2 q,float2 at,float r){return length(q-at)-r;}
        // Under nought where the powder lies. Corners run against the clock.
        float Picture(float2 q,float which)
        {
            if(which<1.5)
            {
                // The fox: ears, a face that runs down to its nose, white cheeks left free.
                float2 m=float2(abs(q.x),q.y);float d=Tri(m,float2(.62,.66),float2(.02,.26),float2(.56,.10));d=min(d,Tri(m,float2(-.5,.30),float2(.0,-.62),float2(.62,.22)));
                d=max(d,-Tri(m,float2(.10,-.16),float2(.12,-.44),float2(.46,.06)));d=max(d,-Dot(m,float2(.23,.10),.062));return min(d,Dot(q,float2(0,-.56),.075));
            }
            if(which<2.5)
            {
                float2 m=float2(abs(q.x),q.y);float d=length(m*float2(.92,1.08)-float2(0,-.08))-.46;d=min(d,Tri(m,float2(.44,.70),float2(.10,.28),float2(.46,.12)));d=max(d,-length((m-float2(.19,.02))*float2(1.5,1))+.085);d=max(d,-Tri(m,float2(.07,-.13),float2(-.07,-.13),float2(0,-.22)));
                float w=max(abs(m.y+.12-(m.x-.3)*.22)-.014,max(.30-m.x,m.x-.74));w=min(w,max(abs(m.y+.24+(m.x-.3)*.10)-.014,max(.30-m.x,m.x-.72)));return m.x>.44?min(d,w):max(d,-w);
            }
            float d=max(length(q)-.56,.46-length(q-float2(.25,.12)));d=min(d,Dot(q,float2(.34,.14),.065));return min(d,min(Dot(q,float2(.55,-.20),.045),Dot(q,float2(.10,.44),.035)));
        }
        float3 Froth(float3 p,float3 n,bool top,float3 lit,float3 room)
        {
            float2 q=top?p.xz:float2(atan2(p.z,p.x)*Wall(p.y),p.y);float small=Cells(q*900+_Foam.z),big=Cells(q*330+_Foam.z*3);float grain=(1-small*.42)*(1-pow(saturate(1-big*2.2),2)*.34);
            float3 c=float3(.98,.97,.95)*grain;
            if(top&&_Foam.y>.5){float r=Wall(_Plane.w);float s,k;sincos(_Foam.z,s,k);float2 u=p.xz/max(r,.01)*1.12;u=float2(k*u.x-s*u.y,s*u.x+k*u.y);float dust=Noise(float3(p.xz*2600,1))*.5+Noise(float3(p.xz*900,4))*.5;float on=saturate(.5-Picture(u,_Foam.y)*22)*saturate(.35+dust*1.1);c=lerp(c,float3(.30,.36,.62)*(.75+.5*dust),on*.86);}
            float shade=.72+.28*saturate(n.y);float3 pale=lerp(lit,dot(lit,float3(.33,.45,.22)).xxx,.70);return c*(pale*shade*1.15+room*4+_Foam.w*float3(.10,.12,.16));
        }

        // ---- the drink, at a point of it: what it takes away there, and what light it gives
        void Drink(float3 p,float deep,const bool lampOnly,out float3 take,out float3 give)
        {
            float t=Now(),wander=_Glow.w;float h=1-saturate(deep/max(_Plane.w-_Hollow.x,.001));
            // The layers wander: slow folds, as in a curtain.
            float fold=0,fine=0;[branch] if(wander>0){fold=Noise(float3(p.x*46,p.y*16-t*.10,p.z*46+t*.13))-.5;if(!lampOnly)fine=Noise(float3(p.x*120+t*.2,p.y*30,p.z*120))-.5;}
            float at=saturate(h+wander*(fold*.62+fine*.16));
            float4 c=at<.5?lerp(_Low,_Mid,smoothstep(.10,.5,at)):lerp(_Mid,_High,smoothstep(.5,.88,at));
            take=(1.02-saturate(c.rgb))*c.a;give=0;if(lampOnly)return;
            float veil=1;
            if(wander>.5)
            {
                float2 q=p.xz*float2(1,1.15);float warp=(Noise(float3(q*42,t*.16))-.5)*5.2;float one=1-abs(sin(q.x*64+q.y*38+warp+t*.21)),two=1-abs(sin(q.x*-47+q.y*71-warp*.8-t*.17+1.3));
                float rays=.35+1.3*Noise(float3(q*260,p.y*7+t*.35));veil=.10+pow(saturate(one),7)*rays*1.7+pow(saturate(two),9)*rays*1.3;c.rgb=lerp(c.rgb,float3(.75,1,.92),saturate(veil-1.1)*.35);
            }
            else if(wander>0)veil=pow(saturate(.5+fold*1.35),3)*(.45+1.1*Noise(float3(atan2(p.z,p.x)*6+t*.35,t*.21,length(p.xz)*70)))+.25;
            give=c.rgb*(_Glow.rgb*veil);
        }
        // Flakes hang in cells of the drink and turn: each flashes when it faces the lamp.
        float Flakes(float3 p,float3 dir,float reach,float3 way)
        {
            float sum=0;float many=_Glitter.x;if(many<=.001)return 0;
            for(int k=0;k<9;k++)
            {
                float3 q=p+dir*reach*(k+.5)/9;q.y-=Now()*.0016*_Glitter.w;float3 cell=floor(q/.0052);float r=Hash3(cell+_State.w);if(r>many)continue;
                float3 o=(cell+.5+.35*(float3(Hash3(cell+7),Hash3(cell+13),Hash3(cell+19))-.5))*.0052;float3 d=o-q;d-=dir*dot(d,dir);float size=.00038*_Glitter.y*(.5+Hash3(cell+3));
                float flash=pow(saturate(.5+.5*sin(Now()*(1+3*Hash3(cell+5))+r*400+dot(way,o)*300)),7);sum+=saturate(1.4-length(d)/size)*(.10+2.2*flash);
            }
            return sum;
        }
        float Bubbles(float3 a,float3 dir,float reach)
        {
            float sum=0,seen=_State.y;if(seen<=.001)return 0;
            for(int k=0;k<3;k++)
            {
                float r=_Hollow.z*(.90-.26*k);float A=dot(dir.xz,dir.xz),B=dot(a.xz,dir.xz),C=dot(a.xz,a.xz)-r*r,D=B*B-A*C;if(D<0||A<1e-6)continue;
                for(int s=-1;s<=1;s+=2)
                {
                    float t=(-B+s*sqrt(D))/A;if(t<0||t>reach)continue;float3 p=a+dir*t;if(Over(p)>-.0015)continue;
                    float ring=floor(6.2832*r/.0062),turn=atan2(p.z,p.x)/6.2832+.5,col=floor(turn*ring),rnd=Hash(float2(col,k*7+3)),yy=(p.y-Now()*(.022+.04*rnd))/.019+rnd*31,cell=floor(yy);
                    float on=step(1-seen*.5,Hash(float2(col+k*13,cell)));float2 q=float2((frac(turn*ring)-.5)*.0062,(frac(yy)-.5)*.019+.003*sin(cell*5));float d=length(q)/(.0006+.0008*Hash(float2(cell,col)));
                    sum+=on*saturate((1-d)*3)*(.3+.7*smoothstep(.4,.95,d))*(1-.2*k);
                }
            }
            return sum;
        }
        #define ENV(n,v,rough) (lampOnly?float3(0,0,0):Room(n,v,rough))
        struct Look { float3 through,light;float2 bend; };
        // `lampOnly`: one lamp more on a glass that is drawn already (the pass below, once for EVERY lamp that reaches it). It adds only what that lamp does, goes in longer strides and leaves out
        // all that the first pass has given: the room in the glass, the drink's own light. (31 Dec: twelve glasses on the counter cost a third of the frame, all of it here.)
        Look Follow(v2f i,float3 lamp,float3 way,float ambient,const bool lampOnly,const int Steps,const int Slices,const int IceSteps)
        {
            Look o;float3 eye=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz,n=normalize(i.nrm),dir=normalize(i.obj-eye);bool open=i.part.x>.5;
            float3 V=normalize(_WorldSpaceCameraPos-i.world),N=WorldN(n);float nv=saturate(dot(N,V));float3 lit=lamp*(.40+.60*saturate(dot(N,way))),room=_Ambient.rgb*ambient;
            // In through the wall (bent a little; the longer a way in the glass, the more of its colour) or straight through the open top.
            float3 into=dir;float3 through=1,light=0;float2 bend=0;
            if(!open){into=refract(dir,n,1/1.13);if(dot(into,into)<.1)into=dir;through=pow(max(_Glass.rgb,.02),1/max(.16,sqrt(1-(1-nv*nv)/2.3)));bend=mul((float3x3)UNITY_MATRIX_V,N).xy*.012;}
            // How far to the first opaque thing, in the glass's own measure.
            float scale=length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));float scene=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
            float ahead=max(dot(-V,-UNITY_MATRIX_V[2].xyz),.2),solid=(scene-i.screen.z)/ahead/scale;
            // (The camera of the bag's pictures looks in parallel lines and makes no depth: there nothing stops the way.)
            if(unity_OrthoParams.w>.5)solid=1000;
            float len=min(2*_Hollow.w/max(length(into.xz),.13),.22);float t=0,t0=open?0:-1,t1=len,was=0;
            [loop] for(int k=0;k<Steps;k++)
            {
                t=len*(k+.5)/Steps;float d=Out(i.obj+into*t);
                if(t0<0){if(d<0){float a=was,b=t;for(int q=0;q<5;q++){float m=(a+b)*.5;if(Out(i.obj+into*m)<0)b=m;else a=m;}t0=b;}}
                else if(d>0&&t>.0012){float a=was,b=t;for(int q=0;q<6;q++){float m=(a+b)*.5;if(Out(i.obj+into*m)<0)a=m;else b=m;}t1=a;break;}
                was=t;
            }
            float frost=0;
            if(t0>=0)
            {
                bool stops=solid<t1&&solid>t0;if(stops)t1=solid;
                // A thing of ice on the way.
                float hit=-1;
                if(_Ice.x>.5){float s=t0;[loop] for(int k=0;k<IceSteps;k++){float d=Ice(i.obj+into*s);if(d<.00025){hit=s;break;}s+=max(d*(lampOnly?.95:.85),.0003);if(s>t1)break;}}
                float end=hit>=0?hit:t1;float3 a=i.obj+into*t0,b=i.obj+into*end;float la=Over(a),lb=Over(b);bool under=la<0;float ts=-1;
                if((la<0)!=(lb<0)){ts=lerp(t0,end,la/(la-lb));float e=Over(i.obj+into*ts);ts=clamp(ts+(la<0?-1:1)*e/max(abs(dot(_Plane.xyz,into)),.2),t0,end);}
                // Foam: nothing is seen through it.
                float froth=-1;bool above=false;
                if(_Foam.x>0){float fa=la-_Foam.x,fb=lb-_Foam.x;if(!under&&fa<=0)froth=t0;else if(fa>0&&fb<0){froth=lerp(t0,end,fa/(fa-fb));above=true;}else if(under&&ts>=0)froth=ts;if(froth>=0){end=froth;hit=-1;stops=true;if(!under)ts=-1;}}
                float w0=under?t0:(ts>=0?ts:end),w1=under?(ts>=0?ts:end):end;if(froth>=0&&!under)w0=w1=froth;float wet=max(w1-w0,0);
                float edge=0;float3 sn=_Plane.xyz;float3 wv=-normalize(mul((float3x3)unity_ObjectToWorld,into));
                if(ts>=0&&froth<0)
                {
                    float3 p=i.obj+into*ts;float2 slope;Waves(p.xz,slope);sn=normalize(_Plane.xyz-float3(slope.x,0,slope.y));float3 wn=WorldN(sn);edge=saturate(1-(Wall(p.y)-length(p.xz))/.0022);
                    if(!under){float f=Fresnel(dot(wn,wv),.028);light+=through*(ENV(wn,wv,.06)*f*ambient+lamp*Spec(wn,wv,way,.94)*.45);through*=1-f;bend+=mul((float3x3)UNITY_MATRIX_V,wn).xy*.010;}
                    else{float mirror=smoothstep(.70,.58,abs(dot(sn,into)));float4 c=_High;light+=through*exp(-(1.02-saturate(c.rgb))*c.a*wet)*(c.rgb*(lit*.35+room*2+_Glow.rgb*.02)+ENV(-wn,wv,.3)*.2*ambient)*mirror*.7;through*=1-mirror*.8;}
                    light+=through*edge*(lit*.5+room*2+_Glow.rgb*.02)*lerp(1,_High.rgb,.6);
                }
                if(wet>.0002)
                {
                    // Colour and light added up on the way.
                    // (Begun a little differently from pixel to pixel: no contour lines.)
                    float ds=wet/Slices;float3 p=i.obj+into*(w0+ds*frac(52.9829189*frac(dot(i.pos.xy,float2(.06711056,.00583715))))),shine=0,left=1;
                    [loop] for(int k=0;k<Slices;k++)
                    {
                        float3 take,give;Drink(p,max(_Plane.w-dot(_Plane.xyz,p),0),lampOnly,take,give);
                        float3 body=1-exp(-take*ds);float3 lampIn=(lit*.55+lamp*pow(saturate(dot(-V,way)),2)*.7+room*2.2)*saturate(1-take*.0004);
                        float3 tint=_Mid.rgb;if(!lampOnly)tint=lerp(_Mid.rgb,give/max(max(_Glow.r,max(_Glow.g,_Glow.b)),.001),ambient*step(.001,_Glow.r+_Glow.g+_Glow.b));
                        shine+=left*(give*ds*ambient+(1-exp(-(take.r+take.g+take.b)*.33*ds))*lampIn*tint*.9);
                        // Light out of the ice, in the drink round it.
                        if(!lampOnly&&_Ice.z>0){float d=max(Ice(p),0);shine+=left*_IceGlow.rgb*_Ice.z*(exp(-d*170)*34+exp(-d*45)*5)*ds;}
                        left*=1-body;p+=into*ds;
                    }
                    light+=through*shine;float3 first=i.obj+into*w0;
                    light+=through*Flakes(first,into,wet,way)*lerp(float3(.82,.92,1),float3(1,.78,.32),_Glitter.z)*(lamp*.9+room*3+_Glow.rgb*.02);
                    light+=through*Bubbles(first,into,wet)*(lit*.7+room*4+_Glow.rgb*.012);through*=left;
                }
                if(froth>=0){float3 p=i.obj+into*froth;float3 side=normalize(float3(p.x,.35*length(p.xz)+1e-5,p.z));light+=through*Froth(p,above?WorldN(_Plane.xyz):WorldN(side),above,lamp*(.35+.65*saturate(dot(above?WorldN(_Plane.xyz):WorldN(side),way))),room);through=0;}
                if(hit>=0)
                {
                    // The ice: clear at its faces, bright where it is thin, full of light in the middle.
                    float3 p=i.obj+into*hit;float2 e=float2(.0004,0);float3 g=normalize(float3(Ice(p+e.xyy)-Ice(p-e.xyy),Ice(p+e.yxy)-Ice(p-e.yxy),Ice(p+e.yyx)-Ice(p-e.yyx))+1e-6);
                    float3 wn=WorldN(g);float f=Fresnel(dot(wn,wv),.05);float vein=Noise(p*620)*.5+Noise(p*1500)*.3;float3 heart=_IceGlow.rgb*_Ice.z*(.55+.45*vein+.35*saturate(1-dot(wn,wv)));
                    float3 ice=(float3(.62,.74,.82)*(lit*.45+room*3.0)*(.5+.6*vein)+heart*ambient)+ENV(wn,wv,.10)*(f+.10)*ambient+lamp*Spec(wn,wv,way,.90)*.8;
                    float solidIce=_Ice.x<1.5?.80:.42;light+=through*ice*solidIce;through*=1-solidIce;bend+=mul((float3x3)UNITY_MATRIX_V,wn).xy*.028;
                }
                else if(!stops)
                {
                    // Out through the far wall: a last glint of it. (Not where one looks out through the open top.)
                    float3 q=i.obj+into*t1;if(q.y<_Hollow.y-.0006){float3 fn=q.y<_Hollow.x+.0012?float3(0,1,0):normalize(float3(-q.x,0,-q.z));float3 fw=WorldN(fn);light+=through*(ENV(fw,V,.04)*.09*ambient+lamp*Spec(fw,V,way,.95)*.12);through*=_Glass.rgb;}
                    bend+=mul((float3x3)UNITY_MATRIX_V,WorldN(normalize(float3(q.x,0,q.z)+1e-5))).xy*-.35*wet;
                }
            }
            // Solid glass: stem, foot, the thick bottom.
            else if(!open){bend*=2.6;through*=.86;light+=_Glass.rgb*(lit*.045+room*.6);float under=saturate(1-(_Hollow.x-i.obj.y)/.014)*step(i.obj.y,_Hollow.x+.004);light+=_Low.rgb*(_Glow.rgb*.010+lit*.06)*under*(.35+.65*nv)*ambient;float3 inner=normalize(N*.55-V*.65);light+=ENV(inner,V,.12)*.22*ambient+lamp*(Spec(inner,V,way,.80)*.10+pow(saturate(dot(-V,way)),3)*.10);}
            if(!open)
            {
                float f=Fresnel(nv,.045);
                // Frost on the outside: ferns of ice from the rim downward.
                float3 pale=lerp(lit,dot(lit,float3(.33,.45,.22)).xxx,.75);float cut=saturate((1-dot(normalize(float3(n.x,0,n.z)+1e-5),normalize(float3(i.obj.x,0,i.obj.z)+1e-5)))*5)*step(abs(n.y),.93)*step(_Hollow.x-.02,i.obj.y);
                if(_State.z>0)
                {
                    float down=(_Hollow.y-i.obj.y)/max(_Hollow.y-_Hollow.x,.001);float a=atan2(i.obj.z,i.obj.x);float2 q=float2(a*7,i.obj.y*230);float bend=Noise(float3(q*.8,4))*5;
                    float fern=1-abs(sin(q.x*3+bend+q.y*.55));fern=max(fern,1-abs(sin(q.x*3.4-bend*1.2-q.y*.7+1.7)));fern=pow(saturate(fern),2.2);float grain=Noise(float3(a*26,i.obj.y*900,3))*.55+Noise(float3(a*70,i.obj.y*2200,9))*.45;
                    frost=saturate((_State.z*1.25-down+.45*(fern-.5))*4)*(.18+.62*fern+.20*grain);
                }
                frost=max(frost,cut*.62);
                {float3 white=float3(.86,.94,1)*(pale*.95+room*5+.010*ambient);light=lerp(light,white+light*.75,frost*.72);through*=1-frost*.62;light+=lamp*pow(frost,6)*.35;}
                float rimmed=1-nv;rimmed*=rimmed*rimmed;light+=_Glass.rgb*rimmed*(lit*.30+room*3.4)*(1-frost);light=light*(1-f)+ENV(N,V,.02)*f*(1-frost)*ambient+lamp*Spec(N,V,way,.97)*.8*(1-frost);through*=1-f;
            }
            o.through=through;o.light=light;o.bend=bend;return o;
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back ZWrite On Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_fog
            fixed4 frag(v2f i):SV_Target
            {
                float3 L=_WorldSpaceLightPos0.xyz;L=dot(L,L)>1e-4?normalize(L):float3(0,1,0);Look o=Follow(i,_LightColor0.rgb,L,1,false,40,22,46);
                float3 behind=tex2D(_StarlightBehindCocktail,i.grab.xy/i.grab.w-o.bend).rgb;float3 c=behind*o.through+o.light;UNITY_APPLY_FOG(i.fogCoord,c);return fixed4(c,1);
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
            #pragma target 4.5
            #pragma multi_compile_fog
            #pragma multi_compile_fwdadd
            #define LAMP_STEPS 20
            #define LAMP_SLICES 6
            #define LAMP_ICE 24
            fixed4 frag(v2f i):SV_Target
            {
                float3 L=normalize(_WorldSpaceLightPos0.xyz-i.world*_WorldSpaceLightPos0.w);UNITY_LIGHT_ATTENUATION(a,0,i.world);float3 lamp=_LightColor0.rgb*a;
                // (Where the lamp hardly reaches there is nothing to add: a two-hundred-fiftieth is less than the picture can show.)
                [branch] if(max(lamp.r,max(lamp.g,lamp.b))<.004)return 0;
                Look o=Follow(i,lamp,L,0,true,LAMP_STEPS,LAMP_SLICES,LAMP_ICE);
                float3 c=o.light;UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));return fixed4(c,1);
            }
            ENDCG
        }
    }
}
