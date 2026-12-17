using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        const int Stations=8;
        const string Breast="Bullfinch breast", Bib="Bullfinch bib";
        // Lead bird, inside and outside followers, then the wider pair.
        static readonly float[] Delay={0,.444f,.548f,.979f,1.122f};
        static readonly float[] Lane={0,-1,1,-2,2};
        const float Shoulder=.066f, Section=.074f;
        static readonly Vector3 Socket=V(Shoulder,.046f,.029f);
        readonly Transform[] birds=new Transform[5], heads=new Transform[5], tails=new Transform[5];
        readonly Transform[][] pinions=new Transform[5][];

        // One continuous skin from the white rump through the carmine breast.
        // The colour boundaries share surface normals so the patches don't
        // look like separate lumps as light travels over a banking bird.
        static void Plumage(Shape s,bool head)
        {
            const int sectors=32, rings=20;
            Vector3 Skin(int j,int k)
            {
                float a=k*Tau/sectors, b=j*Mathf.PI/rings;
                float z=-Mathf.Cos(b), r=Mathf.Sin(b);
                if(head)return V(.106f*r*Mathf.Cos(a),.099f*r*Mathf.Sin(a),z*.109f);
                float weight=r*(1+.22f*z);
                return V(.127f*weight*Mathf.Cos(a),.011f*z+.127f*weight*Mathf.Sin(a),.215f*z-.019f);
            }
            Vector3 Normal(int j,int k)
            {
                if(j==0 || j==rings)return j==0 ? -Z : Z;
                return Vector3.Cross(Skin(j,k+1)-Skin(j,k-1),Skin(j+1,k)-Skin(j-1,k)).normalized;
            }
            for(int j=0;j<rings;j++)
            for(int k=0;k<sectors;k++)
            {
                float y=Mathf.Sin((k+.5f)*Tau/sectors);
                string shade=head ?
                    (j>=14 || y>-.048f*j ? Ink : Breast) :
                    (j<6 ? Down : y>.47f ? Slate : j==6||y<-.97f ? Bib : Breast);
                int a=s.V.Count;
                s.V.Add(Skin(j,k)); s.V.Add(Skin(j,k+1)); s.V.Add(Skin(j+1,k+1)); s.V.Add(Skin(j+1,k));
                s.N.Add(Normal(j,k)); s.N.Add(Normal(j,k+1)); s.N.Add(Normal(j+1,k+1)); s.N.Add(Normal(j+1,k));
                for(int n=0;n<4;n++)s.U.Add(Vector2.zero);
                if(!s.T.TryGetValue(shade,out var indices))s.T[shade]=indices=new List<int>();
                if(j>0){indices.Add(a);indices.Add(a+1);indices.Add(a+2);}
                if(j<rings-1){indices.Add(a);indices.Add(a+2);indices.Add(a+3);}
            }
        }

        // Carry the bar through each vane rather than intersecting white
        // feathers with dark ones. Adjacent strips meet on the same ring.
        static void Secondary(Shape s,Vector3 root,Vector3 tip)
        {
            const int sides=8;
            var along=(tip-root).normalized;
            var across=Vector3.ProjectOnPlane(X,along).normalized;
            var up=Vector3.Cross(along,across);
            Vector3 Edge(int k,int j)
            {
                float t=k/10f, angle=Tau*j/sides;
                float width=.033f*(1-.54f*Mathf.Pow(t,4)-.435f*Mathf.Pow(t,11));
                float height=.015f*(1-t*t);
                return Vector3.Lerp(root,tip,t)+.026f*Y*Mathf.Sin(t*Mathf.PI)
                    +across*(width*Mathf.Cos(angle))+up*(height*Mathf.Sin(angle));
            }
            for(int k=0;k<10;k++)
            for(int j=0;j<sides;j++)
            {
                string dye=k<5 ? Slate : k<7 ? Down : Ink;
                s.Quad(dye,Edge(k,j),Edge(k,j+1),Edge(k+1,j+1),Edge(k+1,j));
            }
        }

        // Secondaries overlap the shoulder. Primaries fan out from the wrist,
        // their tapered tips separated. Both faces have a pale covert bar.
        static void FeatherFan(Shape s,float side)
        {
            Vector3 P(float x,float y,float z)=>V(side*x,y,z);
            var elbow=P(.172f,.045f,.052f);
            Sweep(s,Slate,P(.061f,.043f,.034f),Y*.02f,P(.38f,.048f,.035f),Z,.065f,.029f,.86f,0,10,10);
            for(int i=0;i<8;i++)
            {
                float f=i/7f;
                var root=Vector3.Lerp(P(.083f,.054f,.064f),P(.292f,.059f,.075f),f);
                var tip=P(.105f+.273f*f,.015f-.011f*f,-.136f-.069f*Mathf.Sin(f*1.94f));
                Secondary(s,root,tip);
            }
            for(int i=0;i<10;i++)
            {
                float f=i/9f;
                var start=P(.282f,.051f-.017f*f,.065f-.129f*f);
                var tip=P(.582f-.186f*f*f,.026f-.043f*f,.009f-.243f*f+.022f*f*f);
                var curve=P(.015f,.013f,.019f);
                var width=Vector3.Cross(Y,tip-start).normalized;
                Sweep(s,i%3==0?Slate:Ink,start,curve,tip,width,.027f,.006f,.91f,.09f,8,6);
                Sweep(s,Ink,start,curve*.67f,Vector3.Lerp(start,tip,.59f)+Y*.007f,width,.031f,.009f,.84f,0,6,6);
            }
            Sweep(s,Slate,elbow,P(.022f,.031f,.019f),P(.438f,.062f,.027f),Z,.051f,.017f,.96f);
        }

        static BoneWeight WingWeight(Vector3 p)
        {
            float f=Mathf.Clamp((Mathf.Abs(p.x)-Shoulder)/Section,0,Stations-1);
            int a=Mathf.Min(Stations-2,(int)f);
            float w=f-a;
            a+=p.x<0?Stations:0;
            return w<.5f ? new BoneWeight{boneIndex0=a,boneIndex1=a+1,weight0=1-w,weight1=w} :
                new BoneWeight{boneIndex0=a+1,boneIndex1=a,weight0=w,weight1=1-w};
        }

        static Vector3 WingRest(int i)=>V((i<Stations?1:-1)*(Shoulder+Section*(i%Stations)),Socket.y,Socket.z);
        Mesh WingMesh()
        {
            var s=new Shape();
            FeatherFan(s,1); FeatherFan(s,-1);
            InlayUV(s,-.046f,.113f);
            var mesh=s.Bake("Bullfinch flight feathers",new[]{Inlay});
            owned.Add(mesh);
            var binds=new Matrix4x4[Stations*2];
            for(int i=0;i<binds.Length;i++)binds[i]=Matrix4x4.Translate(-WingRest(i));
            mesh.bindposes=binds;
            mesh.boneWeights=s.V.ConvertAll(WingWeight).ToArray();
            mesh.UploadMeshData(true);
            return mesh;
        }

        void MakeBirds()
        {
            var body=new Shape();
            Plumage(body,false);
            var head=new Shape();
            Plumage(head,true);
            Sweep(head,Coal,Z*.078f,Y*.016f,V(0,-.012f,.168f),X,.034f,.023f,.95f);
            Sweep(head,Ink,V(0,-.019f,.08f),-Y*.003f,V(0,-.012f,.159f),X,.034f,.014f,1);
            for(int side=-1;side<=1;side+=2)
            {
                var eye=V(.087f*side,.019f,.054f);
                Bead(head,Coal,eye,.017f,.018f,.018f);
                Gem(head,Down,eye+V(.014f*side,.007f,.008f),.0058f);
                Sweep(body,Ink,V(.041f*side,-.081f,-.062f),-Y*.011f,V(.058f*side,-.069f,-.16f),X,.011f,.008f);
            }
            var tail=new Shape();
            for(int j=-3;j<=3;j++)
            {
                var a=V(j*.013f,0,0);
                var b=V(j*.038f,.029f+.002f*j*j,-.223f-.009f*Mathf.Abs(j));
                Sweep(tail,Mathf.Abs(j)==3?Slate:Ink,a,Y*.013f,b,X,.028f,.006f,.64f,.33f,8,6);
            }
            birds[0]=Carve(flock,"Winter bullfinch",O,body,-.125f,.146f);
            heads[0]=Carve(birds[0],"Cap and bill",V(0,.072f,.136f),head,-.082f,.136f);
            tails[0]=Carve(birds[0],"Rudder",V(0,.017f,-.168f),tail,-.016f,.083f);
            var wings=WingMesh();
            for(int i=1;i<birds.Length;i++)
            {
                birds[i]=Instantiate(birds[0],flock,false);
                heads[i]=birds[i].GetChild(0);
                tails[i]=birds[i].GetChild(1);
            }
            for(int i=0;i<birds.Length;i++)
            {
                var bones=pinions[i]=new Transform[Stations*2];
                for(int j=0;j<bones.Length;j++)bones[j]=Child(birds[i],"Wing section",WingRest(j));
                var skin=Child(birds[i],"Flight feathers",O).gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.bones=bones;
                skin.rootBone=birds[i];
                skin.sharedMesh=wings;
                skin.sharedMaterial=paints[Inlay];
                skin.quality=SkinQuality.Bone2;
                skin.shadowCastingMode=ShadowCastingMode.Off;
                skin.localBounds=new Bounds(O,V(1.48f,1.48f,1.48f));
            }
        }

        // One cycle, in eighths. Shoulder elevation, outer feather elevation,
        // rearward sweep and hand twist. The hand stays extended for the power
        // stroke, then folds and trails the elbow on the way back up.
        static readonly Vector4[] WingKeys={
            new Vector4(61, 56,  3, -8), new Vector4(33, 42, -5,-11),
            new Vector4( 1, 13, -7,-14), new Vector4(-35,-24,-1, -8),
            new Vector4(-47,-53,12,  6), new Vector4(-18,-59,36, 16),
            new Vector4(22,-28, 52, 23), new Vector4(55, 16, 31, 13)
        };
        static Vector4 WingCycle(float phase)
        {
            float key=Mathf.Repeat(phase,1)*8;
            int k=(int)key;
            float t=key-k;
            var a=WingKeys[(k+7)%8]; var b=WingKeys[k%8];
            var c=WingKeys[(k+1)%8]; var d=WingKeys[(k+2)%8];
            return b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
        }

        void Stroke(int i,float phase,float effort,float bank)
        {
            var pose=Vector4.Lerp(new Vector4(10,2,5,-4),WingCycle(phase),effort);
            var bones=pinions[i];
            for(int side=0;side<2;side++)
            {
                int sign=side==0?1:-1;
                var p=WingRest(side*Stations);
                Vector3 tangent=O;
                for(int j=0;j<Stations;j++)
                {
                    float f=j/(Stations-1f);
                    float bend=Mathf.SmoothStep(0,1,(f-.13f)*1.79f);
                    float elevation=Mathf.Lerp(pose.x,pose.y,bend)+sign*bank*(.058f+.076f*bend);
                    float sweep=pose.z*bend;
                    // Mirror the rotations in the bird's sagittal plane. No
                    // negative scales or reflected skeletons in the hierarchy.
                    var q=Quaternion.Euler(0,sign*sweep,sign*elevation)
                        *Quaternion.AngleAxis(pose.w*(.39f+.61f*f),X);
                    var direction=q*(sign*X);
                    if(j>0)p+=Section*(direction+tangent).normalized;
                    var bone=bones[side*Stations+j];
                    bone.localPosition=p;
                    bone.localRotation=q;
                    tangent=direction;
                }
            }
        }

        static Vector3 Flight(float t,int i,float sign)
        {
            // Staggered approach, a low turn past the fire, then a climbing
            // departure. Each track winds around the clearing at its own depth.
            float lane=Lane[i];
            float a=.99f*t+.114f*Mathf.Sin(1.33f*t)+.051f*lane*Mathf.Sin(.91f*t);
            float spread=.607f+.127f*Wave(1.72f*t-.6f);
            float r=2.877f+lane*spread+.184f*Mathf.Cos(t*1.56f+i*.55f);
            float h=2.718f+.132f*lane+.118f*(t-5)*(t-5)+.382f*Mathf.Cos(t*1.74f+.47f*lane);
            h+=.19f*lane*Mathf.Sin(t*1.07f);
            return V(sign*r*Mathf.Sin(a),h,r*Mathf.Cos(a));
        }

        void Bullfinches(WinterNight e)
        {
            float sign=e.Sample(1)<.5f ? 1 : -1;
            for(int i=0;i<birds.Length;i++)
            {
                float t=e.Age-Delay[i], fade=Window(t,10.8f,1.1f,1.5f);
                var bird=birds[i];
                var p=Flight(t,i,sign);
                bird.localPosition=p;
                Show(bird,fade>0);
                if(fade<=0)continue;
                var before=Flight(t-.12f,i,sign);
                var after=Flight(t+.12f,i,sign);
                var v=(after-before)/.24f;
                var right=Vector3.Cross(Y,v).normalized;
                float inward=Vector3.Dot((after+before-2*p)/(.12f*.12f),right);
                float roll=Mathf.Clamp(-Mathf.Atan2(inward,9.81f)*Mathf.Rad2Deg,-32,32);
                // Bouts of 3–5 beats with a sustained glide over each descent.
                float phase=t*(4.28f+.097f*i)+.21f*i+.128f*Mathf.Sin(3*t+i);
                float drive=Mathf.Sin(4.03f*t+.57f*i)+.42f*v.y;
                float effort=Mathf.SmoothStep(0,1,(drive+.42f)*1.48f);
                float beat=Mathf.Cos(phase*Tau)*effort;
                bird.localPosition-=Y*(.016f*beat);
                bird.localRotation=Quaternion.LookRotation(v,Y)*Quaternion.Euler(-2*beat,0,roll);
                bird.localScale=Vector3.one*(fade*(1-.029f*i));
                Stroke(i,phase,effort,roll);
                // Keep the gaze close to level. Anticipate the turn with the
                // head, while the fan follows the bank and opens on the climb.
                float pitch=Mathf.Atan2(v.y,Vector3.ProjectOnPlane(v,Y).magnitude)*Mathf.Rad2Deg;
                float glance=Window(t-3.8f+.17f*i,1.34f,.32f,.36f);
                heads[i].localRotation=Quaternion.Euler(.62f*pitch+2*beat+9*glance,
                    -.32f*roll+sign*17*glance+3*Mathf.Sin(2.6f*t+i),-.79f*roll);
                tails[i].localRotation=Quaternion.Euler(4+6*effort*Mathf.Cos(phase*Tau-.96f),-.39f*roll,.21f*roll);
                tails[i].localScale=V(.63f+Mathf.Abs(roll)*.013f+.19f*effort,1,1);
                for(int j=0;j<7;j++)
                {
                    float f=Mathf.Repeat(t*1.14f+e.Sample((uint)(i*16+j+2)),1);
                    var dust=Flight(t-.85f*f,i,sign)+Orbit(j*2.4f)*(.25f*f)-Y*(.15f+.8f*f*f);
                    Glint(Glade+dust,.065f+.085f*Wave(j*4),j%3==0?Candle:SnowLight,fade*Pulse(f,1));
                }
            }
        }
    }
}
