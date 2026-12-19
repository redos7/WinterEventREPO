using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Spot cookies also catch characters, furniture and moving parts. Keep
        // the masks black at the cone boundary and mip them for grazing angles.
        void PrepareProjector(Reflections r,Toy id)
        {
            if(id!=Toy.Mail && id!=Toy.Wheel && id!=Toy.Stars && id!=Toy.Stamp && id!=Toy.Organ && id!=Toy.Bird)return;
            const int size=192;
            var mask=new Texture2D(size,size,TextureFormat.RGBA32,true,true){
                name="Winter light • "+id,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            owned.Add(mask);
            var pixels=new Color32[size*size];
            for(int i=0;i<pixels.Length;i++){
                float x=(i%size+.5f)*2/size-1,y=(i/size+.5f)*2/size-1;
                float d=x*x+y*y;
                if(d>=.99f)continue;
                float value;
                if(id==Toy.Mail || id==Toy.Stamp || id==Toy.Bird){
                    float bars=Mathf.Abs(Mathf.Sin(x*11.3f));
                    float rails=Mathf.Abs(Mathf.Sin(y*7.4f));
                    value=Mathf.SmoothStep(.09f,1,(bars-.055f)*2.7f)*Mathf.SmoothStep(.11f,1,(rails-.055f)*3.4f);
                    value*=Mathf.SmoothStep(0,1,(.47f-Mathf.Abs(y))*13);
                }else if(id==Toy.Organ){
                    float cut=Mathf.Sin(11*x+3*y)+Mathf.Sin(13*y-6*x)+Mathf.Sin(14*x+9*y);
                    value=.089f+.91f/(1+10*cut*cut);
                }else{
                    // Fold one sector into a six-armed ice flower or a
                    // pierced astrolabe. Blur the stems into the dark ground.
                    float sector=Tau/(id==Toy.Wheel?6:12);
                    float a=Mathf.Abs(Mathf.Repeat(Mathf.Atan2(y,x)+sector*.5f,sector)-sector*.5f);
                    float radius=Mathf.Sqrt(d);
                    float u=radius*Mathf.Cos(a),v=radius*Mathf.Sin(a);
                    float edge;
                    if(id==Toy.Wheel){
                        float fork=Mathf.Min(Mathf.Abs(u-v-.48f),Mathf.Abs(u-v-.665f));
                        edge=Mathf.Min(v,Mathf.Max(fork,v-.154f));
                        edge=Mathf.Min(edge,Mathf.Abs(u+v*.58f-.348f));
                        edge=Mathf.Max(edge,u-.871f);
                    }else{
                        edge=Mathf.Min(Mathf.Abs(radius-.63f),Mathf.Abs(radius-.83f));
                        edge=Mathf.Min(edge,Mathf.Abs(Mathf.Abs(u-.728f)+v*1.58f-.084f));
                        edge=Mathf.Min(edge,Mathf.Max(v,Mathf.Abs(u-.45f)-.13f));
                    }
                    value=.059f+.94f/(1+2050*edge*edge);
                }
                byte k=(byte)(255*value*Mathf.SmoothStep(0,1,(.99f-d)*3));
                pixels[i]=new Color32(k,k,k,k);
            }
            mask.SetPixels32(pixels);mask.Apply(true,true);
            var l=r.projector=Child(r.Space,mask.name,O).gameObject.AddComponent<Light>();
            l.type=LightType.Spot;l.shadows=LightShadows.None;l.cookie=mask;
            l.renderMode=LightRenderMode.ForcePixel;
        }

        void Project(Reflections r,Vector3 source,Vector3 target,Color tint,float power,float cone,float roll=0)
        {
            var l=r.projector;
            float distance=(r.eye-target).magnitude;
            l.enabled=distance<7.8f;
            if(!l.enabled)return;
            var ray=target-source;
            l.transform.localPosition=source;
            // Fix the cookie's zero angle explicitly. The steep icehouse ray
            // gave different roll bases on two players (about 21.6 degrees).
            float horizontal=Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z);
            float yaw=horizontal<.0001f?0:Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg;
            float pitch=-Mathf.Atan2(ray.y,horizontal)*Mathf.Rad2Deg;
            l.transform.localRotation=Quaternion.Euler(pitch,yaw,roll);
            l.color=tint;
            l.spotAngle=cone;
            l.range=ray.magnitude*1.45f;
            l.intensity=power*r.fade*Mathf.SmoothStep(0,1,(7.8f-distance)/2);
        }

        // Soft cross section perpendicular to the view. Two tapered pieces
        // keep the source and the far end out of the visitor's line of sight.
        void Shaft(Reflections r,Vector3 a,Vector3 b,float start,float finish,Color ink,float power,int seed)
        {
            var axis=(b-a).normalized;
            var normal=Vector3.Cross(axis,r.eye-a);
            float gain=power*Mathf.Clamp01((normal.magnitude-.18f)*1.47f);
            if(gain<.004f)return;
            var side=normal.normalized;
            var neck=Vector3.Lerp(a,b,.106f);
            var w=side*Mathf.Lerp(start,finish,.106f);
            r.Beam(a,neck,side*start,w,ink,0,gain);
            r.Beam(neck,b,w,side*finish,ink,gain,0);
            var axisToEye=Vector3.Cross(side,(r.eye-neck).normalized);
            float t=RoomPhase(.61);
            for(int i=0;i<16;i++){
                float s=seed*8.12f+i*2.39996f;
                float u=Mathf.Repeat(t/Tau+i*.309f+seed*.13f,1);
                float offset=Mathf.Lerp(start,finish,u)*.42f;
                var at=Vector3.Lerp(a,b,u)+offset*(X*Mathf.Cos(s+t)+Z*Mathf.Sin(3*s-t));
                float k=Mathf.Sin(u*Mathf.PI)*(.14f+.86f*Mathf.Pow(Wave(s-3*t),4));
                float size=.014f+.033f*k;
                r.Pool(at,side*size,axisToEye*size,ink,5*gain*k);
            }
        }

        void ArchiveLight(Reflections r,Parlour p,float age,int mode)
        {
            float t=RoomPhase(.38);
            float live=Window(age,5.2f,.38f,.52f);
            var moon=new Color(.38f,.68f,1);
            Project(r,V(-15.9f,3.25f,-14.31f),V(-17.32f,.11f,-10.58f),moon,5.6f+1.06f*Mathf.Sin(t),74);
            for(int i=0;i<5;i++){
                float x=-14.02f-1.384f*i;
                float gain=.113f+.053f*Wave(t+i);
                var top=V(x,2.78f,-13.71f);
                var aim=V(x-1.47f,.065f,-9.78f);
                Shaft(r,top,aim,1.03f,1.67f,moon,gain,i);
                r.Pool(top-Y*.27f,X*.71f,Y*1.18f,moon,gain*1.22f);
                for(int j=-1;j<=1;j++){
                    var at=top+X*(j*.37f);
                    r.Beam(at,aim+X*(j*.37f),X*.204f,X*.42f,PolarLight,gain*.62f,0);
                }
            }
            if(live<=0)return;
            var path=p.Stage.localPosition+p.Stage.localRotation*LetterPath(age);
            var floor=V(path.x,.066f,path.z);
            r.Pool(floor,X*1.42f,Z*.92f,GoldLight,.4f*live);
            p.Lamp.transform.localPosition=LetterPath(age)-Y*.445f;
            p.Lamp.color=GoldLight;
            p.Lamp.intensity=.14f+.96f*live;
            // A pair of gilded wakes follow the hinges of the wings.
            for(int side=-1;side<=1;side+=2){
                var last=path;
                for(int i=0;i<13;i++){
                    float f=i/12f,when=Mathf.Max(0,age-f*.427f);
                    var line=p.Stage.localPosition+p.Stage.localRotation*LetterPath(when);
                    float u=when/5.2f;
                    var turn=Quaternion.Euler(0,14*Mathf.Sin(u*Tau*2),18*Mathf.Sin(u*Tau*3));
                    float size=(.47f+.87f*Mathf.Sqrt(Mathf.Max(0,Mathf.Sin(u*Mathf.PI))))*Window(when,5.2f,.155f,.18f);
                    var offset=V(side*(.363f+.087f*f),.069f*Mathf.Sin(when*17),0);
                    var pt=line+p.Stage.localRotation*(turn*offset)*size-Y*(.213f*f*f);
                    if(i>0)r.Beam(last,pt,Y*.057f,Y*.052f,GoldLight,live*(1.08f-f)*.48f,live*(1-f)*.48f);
                    last=pt;
                }
            }
        }

        void ParadeLight(Reflections r,Parlour p,float age,int mode)
        {
            float t=RoomPhase(.62);
            float beat=age/(mode==2?.115f:.225f);
            float live=Window(age+.08f,mode==2?2.92f:3.62f,.08f,.23f);
            float strike=live*Mathf.Pow(1-Mathf.Repeat(beat,1),2);
            for(int s=-1;s<=1;s+=2){
                var tint=s<0?SnowLight:GoldLight;
                var basePt=V(s*3.52f,.031f,-13.52f);
                var crown=V(s*2.82f,3.37f,-13.335f);
                var foot=basePt+V(.082f*Mathf.Sin(t),0,.91f);
                float power=.13f+.046f*Wave(2*t+s)+.097f*strike;
                Shaft(r,crown,foot,.272f,1.21f,tint,power,s);
                r.Pool(crown,X*.67f,Y*.63f,tint,power*2);
                r.Pool(foot+Z*.24f,X*1.41f,Z*1.44f,tint,.21f+.22f*strike);
                for(int k=-1;k<=1;k+=2){
                    var lamp=basePt+V(k*.664f,1.471f,.065f);
                    float shine=Wave(t*3+k+s);
                    GiltGlint(r,lamp,X*.37f,Y*.42f,tint,.22f+.19f*shine+.35f*strike);
                    r.Beam(lamp,lamp+V(k*.57f,-1.49f,.814f),X*.15f,X*.71f,tint,power*.56f,0);
                }
                // Gilt sunburst around the round bandstand. Each half of
                // the brass fringe chases the mallet on the other side.
                for(int i=-8;i<=8;i++){
                    float angle=Mathf.PI*.5f+i*.176f;
                    var dir=Orbit(angle);
                    var cross=Vector3.Cross(Y,dir);
                    float chase=Wave(i*.46f+s*t*3);
                    float beatEcho=live*Mathf.Pow(Wave(Mathf.PI*(beat-i*.117f+s*.5f)),4);
                    var at=basePt+dir*.741f;
                    float gain=.104f+.136f*chase+.323f*beatEcho;
                    float end=(i%2==0?.72f:.32f)+.16f*chase+.38f*beatEcho;
                    r.Beam(at,at+dir*end,cross*.056f,cross*.145f,tint,gain,0);
                    if(i%2==0)r.Flare(at+dir*(end*.61f),.177f,tint,gain*1.1f);
                }
                for(int j=0;j<7;j++){
                    float b=beat-j*.52f+(s<0?1:0);
                    float glint=b<0?0:live*Mathf.Pow(1-Mathf.Repeat(b*.5f,1),3);
                    var pos=V(s*(3.29f-j*.159f),.032f,-11.86f+j*.542f);
                    r.Pool(pos,X*.68f,Z*.86f,tint,.052f+.044f*Wave(2*t-j)+.217f*glint);
                    r.Flare(pos,.356f,tint,.058f+.59f*glint);
                }
            }
        }

        void SilkLight(Reflections r,Parlour p,float age,int mode)
        {
            float t=RoomPhase(.94);
            float live=Window(age,2.14f,.14f,.63f);
            float turn=Mathf.SmoothStep(0,1,age/1.36f);
            int spool=mode==0?2:mode-1;
            var ink=spool==0?RoseRay:spool==1?MintRay:GoldLight;
            p.Lamp.color=Color.Lerp(Candle,ink,.57f+.37f*live);
            p.Lamp.intensity+=.47f*live;
            for(int i=0;i<3;i++){
                var c=i==0?RoseRay:i==1?MintRay:GoldLight;
                var centre=V(-9+(i-1)*.98f,2.79f,-8.37f);
                float angle=.56f*Mathf.Sin(t+i*1.23f)+Tau*(turn*2)*(i==1?-1:1);
                float lit=.38f+.38f*(i==spool?live:0);
                var normal=V(0,Mathf.Sin(angle),-Mathf.Cos(angle));
                var strip=centre+normal*.18f;
                r.Pool(strip,X*.49f,Vector3.Cross(X,normal)*.103f,c,lit);
                r.Pool(centre-Z*.121f,X*.85f,Y*.47f,c,.43f*lit);
                Shaft(r,centre-Z*.09f,centre+V((i-1)*.29f,-1.67f,-.61f),.44f,.76f,c,.059f+.125f*lit,i+3);
            }
            // Evaluate the twist of the five actual satin strips in the loom.
            // The gilt edge catches the light slightly ahead of the fabric.
            for(int i=0;i<5;i++){
                var c=i==0?RoseRay:i==1?SnowLight:i==2?MintRay:i==3?BerryLight:GoldLight;
                float u=1-Mathf.Repeat(t/Tau*2+.172f*i+turn,1);
                float a=u*Tau,k=Mathf.Sin(u*Mathf.PI);
                var pos=V(-10.25f+i*.57f+.1f*Mathf.Sin(a),1.3f+u*1.11f,-8.339f-.18f*k);
                var across=Orbit(a);
                r.Pool(pos,across*.115f,Y*.183f,c,k*(.58f+.39f*live));
                GiltGlint(r,pos+across*.072f,X*.125f,Y*.183f,GoldLight,k*(.33f+.56f*live));
            }
            var gift=p.Stage.localPosition+p.Stage.localRotation*V(0,.393f+.153f*Pulse(age,1.36f),-.224f);
            r.Pool(gift+Y*.24f,X*.51f,Y*.49f,ink,.094f+.196f*live);
            float tie=Pulse(age-.61f,.66f);
            GiltGlint(r,gift+Y*.24f-Z*.15f,X*.41f,Y*.52f,GoldLight,.78f*tie);
            // Two travelling, tapered threads weave the loops of a bow over
            // the gift stitched into the carpet. Pin the knot to its centre.
            var knot=V(-9,.064f,-10.72f);
            r.Pool(knot,X*1.95f,Z*.917f,ink,.134f+.12f*live);
            for(int s=-1;s<=1;s+=2){
                var last=knot;
                var width=-X*.072f;
                float prev=0;
                for(int j=1;j<=40;j++){
                    float u=j/40f,a=u*Tau;
                    var at=knot+V(s*(1-Mathf.Cos(a))*.686f,0,.338f*Mathf.Sin(a)+.104f*(1-Mathf.Cos(a)));
                    var next=V(-.338f*Mathf.Cos(a)-.104f*Mathf.Sin(a),0,s*.686f*Mathf.Sin(a)).normalized;
                    float sweep=Mathf.Pow(Wave(a-t*2-Tau*turn),6);
                    float gain=(.115f+.24f*live+.31f*sweep)*Mathf.Sin(u*Mathf.PI);
                    next*=.042f+.104f*Mathf.Abs(Mathf.Cos(a+t));
                    r.Beam(last,at,width,next,ink,prev,gain);
                    r.Beam(last+width*.59f,at+next*.59f,width*.124f,next*.124f,GoldLight,prev*.97f,gain*.97f);
                    if(j%4==0)r.Flare(at,.139f,GoldLight,sweep*.54f);
                    last=at;width=next;prev=gain;
                }
            }
            r.Flare(knot,.473f,GoldLight,.29f+.63f*tie);
        }

        void CarillonLight(Reflections r,Parlour p,float age,int mode)
        {
            float live=Window(age,mode==1?5:2.4f,.15f,.68f);
            float t=RoomPhase(.74);
            float fire=FireWorld.LevelNear(p.Stage.position)*(.91f+.17f*Mathf.Sin(t*7)+.127f*Mathf.Cos(t*13));
            var hot=new Color(1,.294f,.055f);
            r.Pool(V(11.15f,.89f,-8.323f),X*1.15f,Y*1.14f,hot,.51f*fire);
            r.Pool(V(11.15f,.398f,-9.045f),X*1.21f,Z*.366f,hot,.37f*fire);
            r.Pool(V(11.15f,.062f,-9.6f),X*1.62f,Z*1.51f,hot,.175f*fire);
            for(int i=-4;i<4;i++){
                float x=(i+.5f)*.11f;
                var c=V(11.15f+x,.061f,-9.309f);
                float jitter=Wave(t*9+i*.56f);
                var end=V(x*1.37f+.095f*(jitter-.5f),0,-1.31f-.37f*jitter);
                r.Beam(c,c+end,X*.081f,X*.21f,hot,fire*(.271f+.064f*jitter),0);
            }

            var tone=ChimeTint(mode,age);
            var clock=V(11.15f,2.832f,-8.82f);
            float wind=Mathf.SmoothStep(0,1,age/(mode==1?5:.89f));
            float hand=(RoomDegrees(6)+360*wind*(mode==1?4:2))*Mathf.Deg2Rad;
            for(int j=0;j<12;j++){
                float a=j*Tau/12;
                var ray=V(-Mathf.Sin(a),Mathf.Cos(a),0);
                float glint=Mathf.Pow(Wave(a-hand+Mathf.PI*.5f),30);
                var colour=Color.Lerp(GoldLight,tone,live);
                r.Pool(clock+ray*.27f,X*.165f,Y*.165f,colour,.083f+.43f*glint);
                r.Beam(clock+ray*.34f,clock+ray*.63f,Vector3.Cross(Z,ray)*.038f,Vector3.Cross(Z,ray)*.174f,
                    colour,(.21f+.44f*live)*glint,0);
            }
            for(int i=0;i<6;i++){
                int k=i%3;
                var flame=V(11.15f+(i<3?-1:1)*(.749f+.174f*k),2.351f+(k==0?.364f:k==1?.495f:.293f),-8.944f+.12f*(k%2));
                float flutter=.208f+.059f*Wave(11*t+i*2)+.067f*Wave(7*t+i);
                r.Pool(flame,X*.482f,Y*.624f,GoldLight,flutter);
                r.Pool(flame+Y*.117f,X*.196f,Y*.59f,hot,flutter*.58f);
            }
            for(int i=0;i<3;i++){
                float played=Pulse(Bells[i].Age,.81f);
                float chime=mode==1?Pulse(age-i*1.6f,1.52f):i==mode-2?Pulse(age,2.4f):0;
                var colour=i==0?PolarLight:i==1?GoldLight:BerryLight;
                float gain=.17f+.075f*Wave(t*3-i)+chime*.364f+.48f*played;
                var lip=V(6.75f+.92f*i,1.35f+.095f*i,-8.746f);
                r.Pool(lip,X*.647f,Y*.216f,colour,gain);
                var floor=V(lip.x,.031f,-9.07f);
                Shaft(r,lip,floor,.465f,.834f,colour,gain*.51f,i);
                r.Pool(floor,X*.863f,Z*1.17f,colour,gain*.82f);
                r.Beam(floor,floor+V(-.18f,0,-1.93f),X*.136f,X*.72f,colour,gain*.61f,0);
            }
        }
    }
}
