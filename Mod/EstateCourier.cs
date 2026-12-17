using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        Transform stag, crown, carriage;
        readonly Transform[] legs=new Transform[4], shins=new Transform[4], bells=new Transform[2];
        static readonly Vector3 Harness=V(0,.94f,1.94f);

        // The underside and the curved shell share an atlas. Keep the brass
        // and glowing glass in separate submeshes for independent highlights.
        void MakeCourier()
        {
            var model=new StaticGltf("Grounds.MidwinterCoach.glb");
            var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false){
                name="Coach finishes",wrapMode=TextureWrapMode.Clamp
            };
            owned.Add(atlas);
            if(!ImageConversion.LoadImage(atlas,model.ImageBytes(model.Document["images"][0]),true))
                throw new System.IO.InvalidDataException("Midwinter coach palette");
            Material Finish(string name,float metal,float glow)
            {
                Paint(name,0xffffff,metal,glow);
                var m=paints[name];
                if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",atlas);
                if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",atlas);
                if(m.HasProperty("_EmissionMap"))m.SetTexture("_EmissionMap",atlas);
                return m;
            }
            carriage=Child(courier,"Midwinter coach",O);
            var mesh=new Mesh();
            owned.Add(mesh);
            model.FillMesh(mesh,0,false);
            mesh.UploadMeshData(true);
            carriage.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=carriage.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterials=new[]{
                Finish("Lacquer and fabric",0,.19f),
                Finish("Chased brass",.38f,.39f),
                Finish("Candle glass",0,1.48f)
            };

            var bell=new Shape();
            Rod(bell,Red,O,-Y*.097f,.012f);
            Rod(bell,Gold,-Y*.091f,-Y*.223f,.042f,.085f);
            Gem(bell,Lit,-Y*.23f,.037f);
            bells[0]=Carve(carriage,"Bell",V(-.554f,1.472f,-2.202f),bell,-.25f,0);
            bells[1]=Instantiate(bells[0],carriage,false);
            bells[1].localPosition=V(.554f,1.472f,-2.202f);
            MakeStag();
        }

        void MakeStag()
        {
            var s=new Shape();
            Bead(s,Down,O,.239f,.292f,.636f);
            Bead(s,Down,V(0,.028f,-.38f),.231f,.26f,.281f);
            Sweep(s,Down,Z*.27f,V(0,-.076f,.057f),V(0,.624f,.72f),X,.226f,.245f,1,.59f);
            Sweep(s,Cream,V(0,.018f,-.45f),Y*.061f,V(0,.193f,-.83f),X,.118f,.082f,1);
            for(int i=0;i<3;i++)
            {
                var p=V(0,.19f+i*.08f,.465f+i*.048f);
                Sweep(s,Cream,p,Z*.095f,p-Y*.317f+Z*.14f,X,.16f,.094f,1);
            }
            // A fitted winter caparison. Follow the elliptical back over
            // both flanks so the piping stays on the cloth throughout the leap.
            Vector3 Cover(float a,float z,float pad=0)
            {
                float section=Mathf.Sqrt(1-z*z/(.636f*.636f));
                return V((.239f*section+.017f+pad)*Mathf.Sin(a),
                    (.292f*section+.018f+pad)*Mathf.Cos(a),z);
            }
            for(int j=0;j<20;j++)
            {
                float a=(j-10)*.18f,b=a+.18f;
                for(int k=0;k<6;k++)
                {
                    float z=-.278f+.074f*k;
                    s.Quad(k==0 || k==5 ? Velvet : Red,Cover(a,z),Cover(a,z+.074f),Cover(b,z+.074f),Cover(b,z));
                    if(j==0 || j==19) {
                        float edge=j==0?a:b;
                        Rod(s,Gold,Cover(edge,z),Cover(edge,z+.074f),.016f,-1,5);
                    }
                }
                foreach(float z in new[]{-.282f,-.211f,.097f,.166f})
                    Rod(s,Gold,Cover(a,z,.004f),Cover(b,z,.004f),.011f,-1,5);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var p=Cover(1.39f*side,-.056f,.009f);
                Gem(s,Gold,p,.025f,.103f,.036f);
                Gem(s,Gold,p,.024f,.031f,.106f);
                Gem(s,Mint,p+X*side*.017f,.023f,.033f,.033f);
                for(int j=-1;j<=1;j++) {
                    var edge=Cover(1.8f*side,-.056f+j*.143f);
                    Rod(s,Gold,edge,edge-Y*.061f,.009f,-1,5);
                    Gem(s,Lit,edge-Y*.072f,.018f);
                }
            }
            // Banded collar with a bell at the throat.
            var neck=V(0,.37f,.568f);
            var along=V(0,-.136f,.19f);
            Hoop(s,Red,neck,X*.219f,along,.049f,28);
            for(int k=0;k<12;k++)
                Gem(s,Gold,neck+X*(.247f*Mathf.Cos(k*Tau/12))+along*(1.17f*Mathf.Sin(k*Tau/12)),.031f);
            Gem(s,Lit,neck+along*1.22f-Y*.082f,.073f);
            stag=Carve(courier,"Moon stag",Harness,s,-.38f,.44f);

            s=new Shape();
            Bead(s,Down,Y*.031f,.165f,.183f,.217f);
            Sweep(s,Down,Z*.079f,-Y*.009f,V(0,-.062f,.421f),X,.112f,.103f,1.31f,.73f);
            Bead(s,Ink,V(0,-.038f,.419f),.09f,.068f,.076f);
            Hoop(s,Red,V(0,-.026f,.303f),X*.107f,Y*.106f,.017f,18);
            for(int side=-1;side<=1;side+=2)
            {
                var cheek=V(.114f*side,-.023f,.3f);
                var fastener=V(.169f*side,-.016f,.039f);
                Rod(s,Red,cheek,fastener,.014f,-1,6);
                Rod(s,Red,fastener,V(.094f*side,.14f,-.089f),.016f,-1,6);
                Gem(s,Gold,cheek,.021f);
                Gem(s,Gold,fastener,.028f);
                var eye=V(side*.133f,.06f,.116f);
                Bead(s,Ink,eye,.027f,.038f,.041f);
                Gem(s,Lit,eye+V(.022f*side,.014f,.016f),.009f);
                Sweep(s,Down,X*.084f*side,V(0,.067f,-.033f),V(.354f*side,.227f,-.178f),Y,.078f,.044f,.83f);
                Sweep(s,Rose,X*.127f*side,V(0,.054f,-.002f),V(.313f*side,.192f,-.124f),Y,.049f,.026f);
                Vector3 Antler(float t)=>V(side*(.086f+.382f*Mathf.Sin(t*2)),.133f+.62f*t*t+.082f*Mathf.Sin(t*5),
                    -.015f-.65f*t+.22f*t*t);
                for(int j=0;j<16;j++)
                {
                    float f=j/16f;
                    Rod(s,Gold,Antler(f),Antler(f+.0625f),.042f*(1-f),.042f*(.9375f-f),7);
                    if(j%4==2) {
                        var tip=Antler(f)+V(.056f*side,.233f+.09f*f,.174f);
                        Sweep(s,Gold,Antler(f),V(.037f*side,-.046f,.029f),tip,X,.021f,.023f,1.41f);
                        Gem(s,Lit,tip,.018f);
                    }
                }
            }
            Star(s,Lit,V(0,.202f,.14f),.112f,4);
            crown=Carve(stag,"Gilded antlers",V(0,.615f,.704f),s,-.21f,.56f);
            for(int i=0;i<4;i++)
            {
                bool front=i<2;
                int first=front?0:2;
                if(i==first)
                {
                    var thigh=new Shape();
                    Sweep(thigh,Down,Y*.123f,V(0,0,front?.035f:-.024f),-Y*.452f,X,
                        front?.101f:.138f,front?.112f:.173f,.63f,.36f);
                    Bead(thigh,Down,-Y*.424f,.061f,.066f,.059f);
                    legs[i]=Carve(stag,"Haunch",O,thigh,-.47f,.1f);
                    var leg=new Shape();
                    Sweep(leg,Down,O,V(0,0,-.023f),-Y*.371f,X,.041f,.048f,1.23f,.78f);
                    Rod(leg,Gold,-Y*.238f,-Y*.286f,.049f,.053f);
                    Sweep(leg,Ink,-Y*.329f,O,V(0,-.447f,.057f),X,.055f,.056f,.8f,.8f);
                    Bead(leg,Ink,V(0,-.435f,.05f),.055f,.04f,.066f);
                    shins[i]=Carve(legs[i],"Fetlock",-Y*.424f,leg,-.48f,.02f);
                }
                else {
                    legs[i]=Instantiate(legs[first],stag,false);
                    shins[i]=legs[i].GetChild(0);
                }
                legs[i].localPosition=V((i%2*2-1)*.149f,-.059f,front?.365f:-.4f);
            }
        }

        // Both runners sample the same earlier pose on the arc. Frame rate
        // and time spent outside the venue never change the length of the wake.
        static Vector3 Delivery(float t)=>V(23-.187f*t*t,6.9f+1.1f*Mathf.Cos(t*.62f),-11-4.9f*t+.145f*t*t);
        static Quaternion Heading(float t)=>Quaternion.LookRotation(Delivery(t+.02f)-Delivery(t-.02f),Y)
            *Quaternion.Euler(0,0,13*Pulse(t,13));
        static float Stride(float t)=>Tau*(t-.45f)/.69f;
        static Vector3 Suspension(float t)=>Y*(.044f*Mathf.Sin(Stride(t)-1.24f));

        void StarPost(WinterNight e)
        {
            float t=e.Age, fade=Window(t,13,1.4f,2);
            courier.localPosition=Delivery(t);
            courier.localRotation=Heading(t);
            courier.localScale=Vector3.one*fade;
            if(fade<=0)return;
            float stride=Stride(t);
            carriage.localPosition=Suspension(t);
            stag.localPosition=Harness+V(0,.154f*Mathf.Sin(stride),.087f*Mathf.Cos(stride));
            stag.localRotation=Quaternion.Euler(-8*Mathf.Cos(stride),4*Mathf.Sin(t*2),2*Mathf.Sin(stride));
            crown.localRotation=Quaternion.Euler(8*Mathf.Cos(stride-.72f),8*Mathf.Sin(t*1.51f),0);
            for(int i=0;i<4;i++)
            {
                float phase=stride+(i%2)*.68f+(i<2?0:2.39f);
                float reach=Mathf.Cos(phase);
                legs[i].localRotation=Quaternion.Euler(i<2?-24-37*reach:25-36*reach,0,0);
                shins[i].localRotation=Quaternion.Euler(i<2?10+52*Wave(phase-.94f):-9-35*Wave(phase+.77f),0,0);
            }
            Vector3 World(Vector3 local)=>courier.localPosition+courier.localRotation*(fade*local);
            for(int k=0;k<2;k++)
            {
                int side=k*2-1;
                bells[k].localRotation=Quaternion.Euler(26+32*Mathf.Sin(stride-.47f),0,11*side);
                var lamp=World(carriage.localPosition+V(side*.508f,1.371f,.018f));
                Puff(lamp,1.45f,Candle,.38f*fade);
                var collar=stag.localPosition+stag.localRotation*V(.25f*side,.365f,.565f);
                var hitch=carriage.localPosition+V(.547f*side,1.154f,.044f);
                for(int j=0;j<=28;j++)
                {
                    float f=j/28f;
                    var p=Vector3.Lerp(hitch,collar,f)
                        +V(.087f*side,-.315f-.057f*Mathf.Cos(stride-4*f),0)*Pulse(f,1);
                    Ribbon(World(p),Y*(.045f*fade),Candle,fade,f);
                    if(j%4==0)Glint(World(p),.125f,Candle,fade);
                }
                for(int j=0;j<=76;j++)
                {
                    float f=j/76f, age=t-1.68f*f;
                    float life=(1-f)*Window(age,13,1.4f,2)*Window(t,13,.5f,1);
                    var turn=Heading(age);
                    var at=Delivery(age)+turn*((Suspension(age)+V(.5f*side,.216f,-2.414f))*Window(age,13,1.4f,2));
                    at+=V(0,-1.21f*f*f,.23f*Mathf.Sin(age*4)*f);
                    Ribbon(at,turn*(Y+X*(.69f*side))*(.087f+.19f*f),Color.Lerp(Candle,Glacier,f),.88f*life,f);
                    float phase=Tau*e.Sample((uint)(j+k*80));
                    var mote=at+(Y*Mathf.Sin(phase+t*4)+turn*X*Mathf.Cos(phase+t*4))*(.052f+.54f*f);
                    Glint(mote,.175f+.18f*Wave(j),j%5==0?SnowLight:Candle,life*Wave(phase+t*7));
                    if(j%3==0)Puff(at,.62f,Candle,life*.16f);
                }
            }
            var star=World(stag.localPosition+stag.localRotation*(crown.localPosition+crown.localRotation*V(0,.205f,.149f)));
            Glint(star,.48f,Candle,fade);
            Puff(star,1.14f,Candle,fade*.42f);
        }
    }
}
