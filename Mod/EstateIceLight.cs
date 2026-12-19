using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Intersect a travelling field with the actual cut surfaces. The gradient
        // points to the same side of a fold even across opposite triangle windings.
        struct IceSample
        {
            public Vector3 point,gradient;
            public float field,light,echo;

            public static IceSample Crossing(IceSample a,IceSample b)
            {
                float f=a.field/(a.field-b.field);
                return new IceSample {
                    point=Vector3.Lerp(a.point,b.point,f),
                    gradient=Vector3.Lerp(a.gradient,b.gradient,f),
                    light=Mathf.Lerp(a.light,b.light,f),echo=Mathf.Lerp(a.echo,b.echo,f)
                };
            }
        }
        const int IceSteps=3;
        readonly IceSample[] icePatch=new IceSample[(IceSteps+1)*(IceSteps+1)];

        static void IceFold(Reflections r,IceSample a,IceSample b,IceSample c,Vector3 n,Color tone)
        {
            bool sameAB=(a.field>=0)==(b.field>=0);
            if(sameAB && (c.field>=0)==(a.field>=0))return;
            if(sameAB)(a,c)=(c,a);
            else if((a.field>=0)==(c.field>=0))(a,b)=(b,a);
            var p=IceSample.Crossing(a,b);
            var q=IceSample.Crossing(a,c);
            var line=q.point-p.point;
            if(line.sqrMagnitude<.000002f)return;
            var edge=Vector3.Cross(n,line).normalized;
            if(Vector3.Dot(edge,a.point-p.point)*a.field<0)edge=-edge;
            // Match the ends of successive strips. A lower bound on the
            // projection keeps the join short where the fold curls back.
            var u=Vector3.ProjectOnPlane(p.gradient,n).normalized;
            var v=Vector3.ProjectOnPlane(q.gradient,n).normalized;
            if(Vector3.Dot(u,edge)<.48f)u=edge;
            if(Vector3.Dot(v,edge)<.48f)v=edge;
            float note=(p.echo+q.echo)*.5f;
            float spread=.021f+.014f*note;
            r.Beam(p.point,q.point,u*.133f,v*.133f,Color.Lerp(BlueRay,tone,note),
                p.light*.61f,q.light*.61f);
            r.Beam(p.point-u*spread,q.point-v*spread,u*.029f,v*.029f,
                Color.Lerp(VioletRay,tone,note),p.light*.87f,q.light*.87f);
            r.Beam(p.point+u*spread,q.point+v*spread,u*.024f,v*.024f,
                Color.Lerp(PolarLight,tone,note*.62f),p.light,q.light);
        }

        void IceSurface(Reflections r,Vector3 a,Vector3 b,Vector3 c,Vector3 eye,Vector3 key,
            float age,float t,float drift,Color tone,bool floor)
        {
            var n=Vector3.Cross(b-a,c-a).normalized;
            float gloss=0;
            // Keep the broad facet sheen at the doorway. The fine contours
            // disappear gradually on the far side of the glasshouse.
            float detail=Mathf.SmoothStep(0,1,(8.65f-((a+b+c)/3-eye).magnitude)*.51f);
            if(!floor){
                var mid=(a+b+c)/3;
                var ray=Vector3.Reflect((mid-V(8.1f,2.55f,-30.6f)).normalized,n);
                gloss=Mathf.Pow(Mathf.Max(0,Vector3.Dot((eye-mid).normalized,ray)),22);
                float echo=Pulse(age-.11f*(key-mid).magnitude,1.24f);
                float shine=Wave(mid.x*1.67f+mid.z*2.51f+t);
                r.Shard(a,b,c,Color.Lerp(BlueRay,tone,echo),.034f+.056f*shine+.107f*echo);
                r.Shard(c,a,b,PolarLight,gloss*(.17f+.19f*shine));
            }
            if(detail<=0)return;
            const int row=IceSteps+1;
            var stepU=(b-a)/IceSteps;
            var stepV=(c-a)/IceSteps;
            for(int i=0;i<=IceSteps;i++)
                for(int j=0;j<=IceSteps-i;j++){
                    var pt=a+stepU*i+stepV*j;
                    // Unwrap the vault down its deep side so the patterns
                    // continue to travel vertically after the roof turns.
                    float x=pt.x-9-(floor?0:pt.y-3.6f),z=pt.z+31.5f;
                    float bend=1.53f*z-t;
                    float w=2.17f*x+.71f*z+.92f*Mathf.Sin(bend)+drift;
                    float h=2.69f*z-1.16f*x-t;
                    float f=3.62f*x+1.26f*z+2*t;
                    float dw=Mathf.Cos(w),dh=.71f*Mathf.Cos(h),df=.37f*Mathf.Cos(f);
                    float dx=2.17f*dw-1.16f*dh+3.62f*df;
                    float dz=(.71f+1.4076f*Mathf.Cos(bend))*dw+2.69f*dh+1.26f*df;
                    float echo=Pulse(age-.11f*(key-pt).magnitude,1.24f);
                    float strength=Wave(1.54f*x-1.18f*z+t+.77f*dw);
                    float gain=.029f+.265f*strength*strength+.29f*echo+.22f*gloss;
                    if(floor)gain*=.76f*Mathf.Clamp01((x*x+z*z-.42f)*.36f);
                    icePatch[i*row+j]=new IceSample {
                        point=pt,field=Mathf.Sin(w)+.71f*Mathf.Sin(h)+.37f*Mathf.Sin(f),
                        gradient=V(dx,floor?0:-dx,dz),light=gain*detail,echo=echo
                    };
                }
            for(int i=0;i<IceSteps;i++)
                for(int j=0;j<IceSteps-i;j++){
                    int k=i*row+j;
                    IceFold(r,icePatch[k],icePatch[k+row],icePatch[k+1],n,tone);
                    if(i+j<IceSteps-1)IceFold(r,icePatch[k+row],icePatch[k+row+1],icePatch[k+1],n,tone);
                }
        }

        static Vector3 IceBank(int i)=>i switch {
            0=>V(12.10f,.034f,-34.62f),1=>V(6.12f,.034f,-34.64f),
            2=>V(12.23f,.034f,-28.50f),_=>V(6.05f,.034f,-28.39f)
        };

        // Reflect a real point source by projecting it from the observer's
        // virtual eye. Let its image slip behind the bevel at the glass edge.
        static void IceImage(Reflections r,Vector3 face,Vector3 n,Vector3 u,Vector3 virtualEye,
            float distance,Vector3 source,Color tint,float gain)
        {
            float h=Vector3.Dot(source-face,n);
            if(h<=0)return;
            var image=Vector3.Lerp(virtualEye,source,distance/(distance+h));
            var offset=image-face;
            float edge=Mathf.Min(.308f-Mathf.Abs(Vector3.Dot(offset,u)),.17f-Mathf.Abs(offset.y));
            if(edge<=.002f)return;
            float width=Mathf.Min(edge,.063f);
            gain*=Mathf.Clamp01(edge*32);
            r.Pool(image,u*width,Y*width,tint,gain*.58f);
            r.Pool(image,u*width,Y*(width*.15f),tint,gain);
            r.Pool(image,u*(width*.19f),Y*width,PolarLight,gain*.83f);
        }

        void IceLight(Reflections r,Parlour p,float age,int mode)
        {
            float t=RoomPhase(.51),drift=RoomPhase(.29),pulse=Pulse(age,1.62f);
            var tone=Spectrum(Mathf.Max(0,mode-1));
            var centre=V(9,.034f,-31.5f);
            var key=V(9+(mode-3)*.58f,1.08f,-35.04f);
            p.Lamp.color=Color.Lerp(Glacier,tone,pulse);
            p.Lamp.intensity+=.57f*pulse;
            Project(r,V(9.13f,3.88f,-31.83f),centre,Color.Lerp(BlueRay,tone,pulse),4.12f+3.47f*pulse,94,RoomDegrees(3.9));
            var eye=r.eye;

            foreach(var (a,b,c) in facets)
                IceSurface(r,a,b,c,eye,key,age,t,drift,tone,false);
            var u=X*2.25f;
            var v=Z*2.40f;
            for(int i=0;i<3;i++)
                for(int j=0;j<3;j++){
                    var a=V(5.33f,.034f,-35.1f)+u*i+v*j;
                    IceSurface(r,a,a+u,a+v,eye,key,age,t,drift,tone,true);
                    IceSurface(r,a+u+v,a+v,a+u,eye,key,age,t,drift,tone,true);
                }

            // Spectral fans converge under the crystal banks and separate
            // again beyond the hot points. Each bank has a different throw.
            for(int i=0;i<4;i++){
                var bank=IceBank(i);
                float phase=2.4f*i;
                var dir=Quaternion.Euler(0,14*Mathf.Sin(t+phase)+8*Mathf.Cos(drift-phase),0)*(centre-bank).normalized;
                var side=Vector3.Cross(Y,dir);
                float shine=Wave(phase+2*t+.78f*Mathf.Sin(drift));
                float echo=Pulse(age-.11f*(bank-key).magnitude,1.24f);
                var focus=bank+dir*(1.31f+1.05f*Wave(drift+phase)+.18f*echo);
                float k=.146f+.225f*shine*shine+.29f*echo;
                var prism=bank+Y*(1.84f+.31f*shine)+dir*.306f;
                Shaft(r,prism,focus,.182f,.842f,Color.Lerp(BlueRay,tone,echo),.131f+.27f*echo,12+i);
                GiltGlint(r,prism,side*.324f,Y*.491f,PolarLight,k);
                r.Pool(focus,dir*1.34f,side*.49f,Color.Lerp(BlueRay,tone,echo),k*.84f);
                for(int j=0;j<5;j++){
                    var point=focus+side*((j-2)*(.026f+.021f*shine));
                    var tint=Color.Lerp(Spectrum(j),tone,.49f*echo);
                    r.Beam(bank+dir*.41f-side*(.065f*(j-2)),point,side*.135f,side*.054f,tint,0,k);
                    r.Beam(point,point+dir*(1.39f-.11f*j)+side*((j-2)*.143f),
                        side*.054f,side*.168f,tint,k,0);
                }
                r.Flare(focus,.176f+.142f*shine,PolarLight,k);
            }

            for(int j=0;j<prismMirrors.Length;j++){
                var mirror=prismMirrors[j];
                if(!mirror)continue;
                var at=mirror.localPosition;
                var n=mirror.localRotation*Z;
                var side=mirror.localRotation*X;
                var dir=Vector3.Reflect(j==1?Z:X,n);
                var foot=V(at.x,centre.y,at.z);
                float charge=rail.Illuminated>j?1:0;
                float power=.085f+.213f*charge+.14f*pulse;
                r.Beam(foot+dir*.41f,foot+dir*1.68f,Vector3.Cross(Y,dir)*.12f,
                    Vector3.Cross(Y,dir)*.38f,Color.Lerp(PolarLight,tone,pulse),power,0);

                if(Vector3.Dot(eye-at,n)<0)n=-n;
                var face=at+n*.083f+Y*.019f;
                float d=Vector3.Dot(eye-face,n);
                if(d<=.001f)continue;
                var view=(eye-face).normalized;
                float slide=Vector3.Dot(view,side);
                float shine=1-Mathf.Abs(Vector3.Dot(view,n));
                r.Pool(face,side*.308f,Y*.168f,Color.Lerp(BlueRay,tone,pulse),.105f+.16f*shine+power*.33f);
                var band=face+side*(slide*.199f);
                var tilt=side*.054f+Y*.159f;
                r.Beam(band-tilt,band+tilt,side*.042f,side*.057f,PolarLight,.031f,.15f+.14f*shine);
                var virtualEye=eye-n*(2*d);
                for(int i=0;i<4;i++)
                    IceImage(r,face,n,side,virtualEye,d,IceBank(i)+Y*1.57f,PolarLight,.39f+.21f*Wave(t+2*i));
                IceImage(r,face,n,side,virtualEye,d,V(9,2.263f,-34.82f),GoldLight,.53f);
                if(pulse>0)IceImage(r,face,n,side,virtualEye,d,key,tone,pulse*.9f);
            }
        }
    }
}
