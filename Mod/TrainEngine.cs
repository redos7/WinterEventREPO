using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class TrainVisuals
    {
        const string Gold="Brass",Dark="Iron",Red="Cranberry",Glowing="Filament honey";
        const float SlideX=.792f,SlideY=.664f,GlandZ=-1.848f,PinX=.859f,MainRod=.84f;
        static readonly Vector3 WhistleTip=new Vector3(.18f,3.34f,.92f);
        static readonly Vector3 BellPivot=new Vector3(0,2.543f,-.981f);
        readonly List<Mesh> engineMeshes=new List<Mesh>();
        readonly Transform[] slides=new Transform[2],pistons=new Transform[2],mainRods=new Transform[2];
        Transform engineBell;
        Material polished;
        float bellTime=10;

        // Both ends capped. The tapered pieces also form the bell and the lamp shades.
        static void Turn(Shape s,string finish,Vector3 from,Vector3 to,float radius,float tip=-1,int n=10)
        {
            if(tip<0)tip=radius;
            var axis=(to-from).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)<.95f?Vector3.up:Vector3.right).normalized;
            var v=Vector3.Cross(axis,u);
            var a=u;
            for(int i=1;i<=n;i++)
            {
                float angle=i*2*Mathf.PI/n;
                var b=i==n?u:u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                s.Quad(finish,from+radius*a,from+radius*b,to+tip*b,to+tip*a);
                s.Tri(finish,from,from+radius*b,from+radius*a);
                s.Tri(finish,to,to+tip*a,to+tip*b);
                a=b;
            }
        }

        void FitEngine()
        {
            var paints=new Dictionary<string,Material>();
            foreach(var name in new[]{"Express fitted chassis","Express wreath and lamps"})
                foreach(var m in engine.Find(name).GetComponent<MeshRenderer>().sharedMaterials)
                    if(m)paints[m.name]=m;
            var deck=transform.Find("Frostline road deck")?.GetComponent<MeshRenderer>();
            if(deck)foreach(var m in deck.sharedMaterials)
                if(m)paints[m.name]=m;
            // Keep the links readable in the shadow under the running board.
            polished=new Material(paints[Gold]) {name="Express burnished brass"};
            if(polished.HasProperty("_EmissionColor"))
            {
                polished.EnableKeyword("_EMISSION");
                polished.SetColor("_EmissionColor",new Color(.081f,.046f,.016f));
            }
            paints[Gold]=polished;
            Transform Mount(Shape shape,string name)
            {
                var keys=new List<string>(shape.T.Keys);
                var mesh=shape.Bake(name,keys);engineMeshes.Add(mesh);
                var part=new GameObject(name);part.transform.SetParent(engine,false);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=part.AddComponent<MeshRenderer>();
                r.sharedMaterials=keys.ConvertAll(k=>paints[k]).ToArray();
                r.shadowCastingMode=ShadowCastingMode.Off;
                return part.transform;
            }
            var body=new Shape();
            Boiler(body);
            CabWreath(body);
            for(int side=-1;side<=1;side+=2)Cylinder(body,side);
            if(paints.ContainsKey("Fresh snow"))CabSnow(body);
            Mount(body,"Express boiler fittings and slide bars");

            var y=Vector3.up;
            var bell=new Shape();
            Turn(bell,Gold,y*.022f,y*-.075f,.039f,.047f);
            Turn(bell,Gold,y*-.066f,y*-.12f,.043f,.093f,16);
            Turn(bell,Gold,y*-.117f,y*-.21f,.092f,.112f,16);
            Turn(bell,Gold,y*-.205f,y*-.255f,.111f,.153f,16);
            Turn(bell,Gold,y*-.252f,y*-.269f,.154f,.152f,16);
            Turn(bell,Dark,y*-.268f,y*-.272f,.13f,.129f,16);
            Turn(bell,Gold,y*-.27f,y*-.307f,.038f,.025f);
            engineBell=Mount(bell,"Express brass bell");engineBell.localPosition=BellPivot;

            // The piston rod telescopes into the gland. Only the slide shoe and
            // crank pin translate; the connecting rod between them has fixed length.
            var slide=new Shape();
            slide.Box(Gold,Vector3.zero,new Vector3(.081f,.146f,.138f));
            foreach(float sign in new[]{-1f,1f})
                slide.Box(Dark,y*sign*.075f,new Vector3(.086f,.022f,.178f));
            var piston=new Shape();
            Turn(piston,Gold,Vector3.back*.5f,Vector3.forward*.5f,.027f);
            var rod=new Shape();
            rod.Box(Gold,Vector3.zero,new Vector3(.044f,.078f,MainRod));
            rod.Box(Dark,Vector3.zero,new Vector3(.047f,.032f,MainRod-.153f));
            foreach(float end in new[]{-.5f*MainRod,.5f*MainRod})
            {
                var p=Vector3.forward*end;
                Turn(rod,Gold,p-Vector3.right*.035f,p+Vector3.right*.035f,.079f,-1,14);
                Turn(rod,Dark,p-Vector3.right*.106f,p+Vector3.right*.106f,.041f,-1,10);
                Turn(rod,Gold,p-Vector3.right*.11f,p+Vector3.right*.11f,.028f,-1,6);
            }
            slides[0]=Mount(slide,"Express crosshead");
            pistons[0]=Mount(piston,"Express piston");
            mainRods[0]=Mount(rod,"Express main rod");
            foreach(var pair in new[]{slides,pistons,mainRods})pair[1]=Instantiate(pair[0],engine,false);
        }

        static void Cylinder(Shape s,int side)
        {
            var x=Vector3.right*side;var y=Vector3.up;var z=Vector3.forward;
            var c=x*SlideX+y*SlideY-z*2.12f;
            // Outboard jackets overlap the fitted bronze cylinders on the original frame.
            Turn(s,Red,c-z*.223f,c+z*.21f,.151f,-1,16);
            foreach(float end in new[]{-.2f,.185f})
                Turn(s,Gold,c+z*(end-.018f),c+z*(end+.018f),.163f,-1,16);
            Turn(s,Dark,c-z*.219f,c-z*.241f,.145f,-1,16);
            Turn(s,Gold,c-z*.24f,c-z*.265f,.082f,.065f,12);
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI/4;
                var rivet=c+(x*Mathf.Cos(a)+y*Mathf.Sin(a))*.116f-z*.24f;
                Turn(s,Gold,rivet,rivet-z*.014f,.015f,-1,6);
            }
            Turn(s,Gold,c+z*.207f,c+z*.275f,.078f,.057f,12);
            foreach(int sign in new[]{-1,1})
                s.Box("Bronze",c+y*(sign*.106f)+z*.71f,new Vector3(.064f,.037f,1.02f));
            s.Box(Dark,c+z*1.145f+y*.217f,new Vector3(.069f,.22f,.065f));
            Turn(s,Gold,c+y*.11f,c+y*.328f,.045f);
            Turn(s,Gold,c-y*.132f,c-y*.207f,.038f,.024f);
            Turn(s,"Bronze",c-y*.19f,c-y*.232f+x*.064f,.021f);
        }

        static void Boiler(Shape s)
        {
            var x=Vector3.right;var y=Vector3.up;var z=Vector3.forward;
            // Boiler hoops under the raised handrail, with riveted stanchions.
            var c=y*1.596f-z*1.77f;
            s.Ring(Gold,c,z,.435f,.509f,.033f,36);
            s.Ring("Bronze",c+z*.033f,-z,.436f,.507f,.012f,36);
            foreach(int side in new[]{-1,1})
            {
                var outwards=x*side;
                var rail=outwards*.59f+y*1.69f;
                Turn(s,Gold,rail-z*1.928f,rail+z*.81f,.024f);
                foreach(float d in new[]{-1.75f,-1.064f,-.444f,.188f})
                {
                    var pin=rail+z*d;
                    Turn(s,Gold,pin-outwards*.128f,pin+outwards*.038f,.033f,.042f,8);
                    Turn(s,Dark,pin+outwards*.037f,pin+outwards*.047f,.021f,-1,6);
                }
                var elbow=rail-z*1.92f;
                Turn(s,Gold,elbow,elbow-y*.566f,.024f);
                Turn(s,Gold,elbow-y*.58f,elbow-y*.496f,.057f,.035f);
                var bracket=BellPivot+outwards*.186f;
                Turn(s,Gold,bracket-y*.58f,bracket+y*.041f,.029f,.021f);
                Turn(s,Dark,bracket-y*.49f,bracket-y*.4f,.052f,.036f);
                // Warm pilot lamps flank the original central star and headlamp.
                var lamp=outwards*.626f+y*1.108f-z*2.414f;
                Turn(s,Dark,lamp-y*.08f,lamp+y*.06f,.092f,.084f,8);
                Turn(s,Glowing,lamp+y*.057f,lamp+y*.237f,.069f,.077f,8);
                Turn(s,Gold,lamp+y*.233f,lamp+y*.315f,.108f,.035f,8);
                for(int j=0;j<4;j++)
                {
                    var post=lamp+outwards*(j<2?-.052f:.052f)+z*(j%2==0?-.052f:.052f);
                    Turn(s,Dark,post+y*.052f,post+y*.244f,.009f,-1,5);
                }
                var sill=outwards*.756f+y*1.858f+z*1.437f;
                s.Box(Gold,sill,new Vector3(.041f,.038f,1.328f));
                foreach(float edge in new[]{-.633f,.633f})
                {
                    var strip=sill+z*edge;
                    s.Box(Gold,strip+y*.083f,new Vector3(.037f,1.266f,.039f));
                    Turn(s,Gold,strip+outwards*.059f-y*.526f,strip+outwards*.059f-y*.043f,.024f);
                    foreach(float h in new[]{-.51f,-.058f})
                        Turn(s,Gold,strip+y*h-outwards*.064f,strip+y*h+outwards*.075f,.032f,.026f,8);
                }
            }
            Turn(s,Dark,BellPivot-x*.212f,BellPivot+x*.212f,.024f);
            for(int i=0;i<2;i++)
            {
                var top=WhistleTip+z*(.146f*i)-y*(i*.096f);
                Turn(s,Dark,top-y*.41f,top-y*.16f,.074f,.041f,12);
                Turn(s,Gold,top-y*.175f,top-y*.155f,.069f,.066f,12);
                Turn(s,Gold,top-y*.146f,top-y*.018f,.055f,.066f,12);
                Turn(s,Gold,top-y*.021f,top,.077f,-1,12);
                Turn(s,Dark,top-y*.001f,top+y*.002f,.053f,-1,12);
            }
        }

        // The original flat greenery sinks into the relief of the cab side.
        // Fir tips and the star sit proud of the door, above the painted bow.
        static void CabWreath(Shape s)
        {
            var c=new Vector3(-.784f,1.591f,1.38f);
            var face=Vector3.left;
            Vector3 Ray(float a)=>Vector3.up*Mathf.Cos(a)+Vector3.forward*Mathf.Sin(a);
            for(int i=0;i<20;i++)
            {
                float a=i*Mathf.PI/10;
                Turn(s,"Fir",c+Ray(a)*.155f,c+Ray(a+.48f)*.211f,.047f,.009f,6);
                Turn(s,"Leaf",c+Ray(a)*.171f,c+Ray(a+.41f)*.144f,.042f,.008f,6);
                if(i%3==1)
                {
                    var p=c+Ray(a)*.175f+face*.028f;
                    Turn(s,"Berry",p,p+face*.026f,.021f,.012f,7);
                }
            }
            Turn(s,Gold,c-face*.08f,c,.03f);
            for(int i=0;i<16;i++)
            {
                Vector3 Point(int j)=>c+Ray(j*Mathf.PI/8)*(j%4==0?.12f:j%2==0?.084f:.039f);
                s.Tri(i%2==0?Glowing:Gold,c+face*.036f,Point(i+1),Point(i));
            }
        }

        static void CabSnow(Shape s)
        {
            // Short drifts follow the camber and overhang the cab fascia.
            const int across=14,along=12;
            Vector3 Bank(int i,int j)
            {
                float u=2f*i/across-1,v=2f*j/along-1;
                float h=.012f*Mathf.Sin(i*1.47f+j*1.38f)+.006f*Mathf.Cos(j*2.7f);
                float end=.04f*Mathf.Sin(1.8f*i+j*.6f);
                return new Vector3(u*(.919f-.045f*v*v+h),3.054f-.219f*u*u+h,1.425f+v*(.778f+end));
            }
            void Lip(Vector3 a,Vector3 b)
            {
                Vector3 Rim(Vector3 p)=>p+new Vector3(p.x*.049f,-.032f,(p.z-1.425f)*.052f);
                Vector3 Skirt(Vector3 p)=>p+Vector3.down*(.109f+.017f*Mathf.Sin(16*p.x+18*p.z));
                s.Quad("Fresh snow",b,a,Rim(a),Rim(b));
                s.Quad("Fresh snow",Rim(b),Rim(a),Skirt(a),Skirt(b));
            }
            for(int i=0;i<across;i++)
            for(int j=0;j<along;j++)
            {
                var a=Bank(i,j);var b=Bank(i,j+1);var c=Bank(i+1,j+1);var d=Bank(i+1,j);
                s.Quad("Fresh snow",a,b,c,d);
                if(i==0)Lip(a,b);if(i==across-1)Lip(c,d);
                if(j==0)Lip(d,a);if(j==along-1)Lip(b,c);
            }
        }

        void DriveCylinder(int s)
        {
            // The second driver's moving pin is authoritative even on a curve,
            // where the four axles turn independently of the boiler.
            int side=2*s-1;
            var pin=wheels[s,1].TransformPoint(side*(PinX-.59f),0,CrankRadius);
            var local=engine.InverseTransformPoint(pin);
            float dx=local.x-side*PinX,dy=local.y-SlideY;
            float reach=Mathf.Sqrt(Mathf.Max(0,MainRod*MainRod-dx*dx-dy*dy));
            var shoe=new Vector3(side*SlideX,SlideY,local.z-reach);
            slides[s].localPosition=shoe;
            var gland=new Vector3(shoe.x,SlideY,GlandZ);
            pistons[s].localPosition=(gland+shoe)*.5f;
            pistons[s].localScale=new Vector3(1,1,Mathf.Max(.001f,shoe.z-GlandZ));
            shoe.x=side*PinX;
            mainRods[s].localPosition=(local+shoe)*.5f;
            mainRods[s].localRotation=Quaternion.LookRotation(local-shoe);
        }

        internal void RingEngineBell()=>bellTime=0;
    }
}
