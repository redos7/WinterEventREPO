using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        const string BoothGlass="Amber casements";

        // Use the same wood, iron and snow as the station. A single warm
        // gradient behind the window bars gives the effect of a lamp indoors.
        Material BoothGlazing()
        {
            const int n=48;
            var glass=new Texture2D(n,n,TextureFormat.RGBA32,true){name=BoothGlass,wrapMode=TextureWrapMode.Clamp};
            owned.Add(glass);
            var amber=new Color32(123,58,27,255);
            var light=new Color32(255,196,92,255);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=(x+.5f)/n-.52f,v=(y+.5f)/n-.33f;
                glass.SetPixel(x,y,Color.Lerp(amber,light,Mathf.Exp(-6*(u*u+v*v))));
            }
            glass.Apply(true,true);
            return PrintFinish(BoothGlass,glass,.89f);
        }

        Transform BoothLodge(Transform stage)
        {
            var s=new Shape();
            // Screen behind the painted sky, boarded floor and a low sill at the entry.
            s.Box("Chestnut",V(0,1.39f,-1.437f),V(4.25f,2.78f,.174f));
            s.Box("Chestnut",V(0,-.058f,0),V(4.26f,.134f,2.96f));
            for(int i=0;i<16;i++)
                Chamfer(s,i%5==1?"OakLight":"Oak",V(0,.012f,-1.386f+i*.185f),V(4.19f,.04f,.184f),.005f);
            Chamfer(s,"OakLight",V(0,-.049f,1.538f),V(4.28f,.156f,.152f),.015f);
            for(int i=0;i<13;i++){
                float y=.198f+i*.194f;
                string board=i%5==2?"Chestnut":"Oak";
                Chamfer(s,board,V(0,y,-1.54f),V(4.16f,.194f,.069f),.011f);
                for(int sign=-1;sign<=1;sign+=2)
                    Chamfer(s,board,V(sign*2.05f,y,-.02f),V(.22f,.194f,2.88f),.013f);
            }
            s.Box("Chestnut",V(0,.107f,-1.47f),V(4.32f,.275f,.25f));
            s.Box("Chestnut",Y*2.825f,V(4.31f,.094f,3.08f));
            // The side casements and rear windows have deep reveals and snow sills.
            for(int sign=-1;sign<=1;sign+=2){
                var side=X*sign;
                s.Box("Chestnut",side*2.057f+Y*.107f,V(.26f,.275f,2.95f));
                s.Box("Chestnut",side*2.057f+Y*2.679f,V(.29f,.325f,3.53f));
                for(int end=-1;end<=1;end+=2){
                    var corner=side*2.038f+Z*(end==1?1.397f:-1.445f);
                    Chamfer(s,"Chestnut",corner+Y*1.36f,V(.287f,2.89f,.299f),.015f);
                    Chamfer(s,"Iron",corner+Y*.12f,V(.313f,.29f,.322f),.012f);
                    s.Box("OakLight",corner+Y*.304f,V(.322f,.085f,.328f));
                    var foot=corner+side*.172f+Z*(end*.019f);
                    Gem(s,"Fresh snow",foot-Y*.026f,.313f,.214f,.443f);
                    Gem(s,"Fresh snow",foot-side*.218f+Z*(end*.179f)-Y*.018f,.354f,.127f,.213f);
                    Gem(s,"Fresh snow",foot-Z*(end*.55f)-Y*.016f,.219f,.14f,.415f);
                }
                BoothWindow(s,side*2.168f+V(0,1.472f,-.078f),side,true);
                BoothWindow(s,side*1.147f+V(0,1.472f,-1.582f),-Z,false);
                // Exposed tie beam, iron pegs and a knee brace at the porch.
                Timber(s,"Chestnut",V(sign*2.026f,1.959f,1.461f),V(sign*1.32f,2.683f,1.461f),.165f,.182f);
                foreach(var at in new[]{V(sign*1.945f,2.052f,1.555f),V(sign*1.477f,2.515f,1.555f)})
                    Rod(s,"Iron",at,at+Z*.017f,.035f,-1,8);
                BoothSconce(s,sign);
            }
            var wreath=Child(stage,"Railway side wreath",V(0,1.504f,-1.63f));
            wreath.localRotation=Quaternion.LookRotation(-Z);
            Wreath(wreath,O,.384f,true);
            BoothRoof(s);
            BoothSign(stage,s);

            // Each face gets a continuous projection in metres, except for the window glass.
            var glazing=BoothGlazing();
            for(int i=0;i<s.V.Count;i++){
                var n=s.N[i];var p=s.V[i];
                s.U[i]=new Vector2(Mathf.Abs(n.x)>.71f?p.z:p.x,Mathf.Abs(n.y)>.71f?p.z:p.y)*.61f;
            }
            var panes=s.T[BoothGlass];
            for(int i=0;i<panes.Count;i+=6){
                s.U[panes[i]]=Vector2.zero;s.U[panes[i+1]]=Vector2.right;
                s.U[panes[i+2]]=Vector2.one;s.U[panes[i+5]]=Vector2.up;
            }
            var order=s.T.Keys.ToList();
            var mesh=s.Bake("Market photo lodge",order);owned.Add(mesh);
            mesh.UploadMeshData(true);
            var lodge=Child(stage,"Market photo lodge",O);
            lodge.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=lodge.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials=order.Select(key=>key==BoothGlass?glazing:hall.Paints.First(m=>m.name==key)).ToArray();
            r.lightProbeUsage=LightProbeUsage.CustomProvided;
            var sky=new SphericalHarmonicsL2();sky.AddAmbientLight(NightLevels.SkyFill);
            var bounce=new MaterialPropertyBlock();bounce.CopySHCoefficientArraysFrom(new[]{sky});
            r.SetPropertyBlock(bounce);
            return BoothCamera(stage);
        }

        // Rectangular section in the plane of the gable. Unlike a scaled cylinder,
        // all four sides of a brace finish flush with the beam it meets.
        static void Timber(Shape s,string wood,Vector3 a,Vector3 b,float height,float depth)
        {
            int start=s.V.Count;
            var axis=b-a;
            var turn=Quaternion.AngleAxis(Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg,Z);
            s.Box(wood,O,V(axis.magnitude,height,depth));
            for(int i=start;i<s.V.Count;i++){
                s.V[i]=(a+b)*.5f+turn*s.V[i];
                s.N[i]=turn*s.N[i];
            }
        }

        static void BoothWindow(Shape s,Vector3 centre,Vector3 face,bool shutters)
        {
            var across=Vector3.Cross(Y,face);
            void Part(string material,float x,float y,float z,float w,float h,float d){
                var at=centre+across*x+Y*y+face*z;
                var size=face.z==0?V(d,h,w):V(w,h,d);
                s.Box(material,at,size);
            }
            Part("Chestnut",0,0,0,1.06f,1.153f,.104f);
            var glass=centre+face*.064f;
            var u=across*.438f;var v=Y*.483f;
            s.Quad(BoothGlass,glass-u-v,glass+u-v,glass+u+v,glass-u+v);
            for(int i=-1;i<=1;i++){
                Part("OakLight",0,i*.492f,.086f,.966f,i==0?.04f:.075f,.068f);
                Part("OakLight",i*.444f,0,.086f,i==0?.04f:.075f,.982f,.068f);
            }
            Part("Chestnut",0,-.58f,.072f,1.252f,.11f,.27f);
            Part("OakLight",0,.584f,.047f,1.203f,.094f,.181f);
            Part("Fresh snow",0,-.519f,.15f,1.236f,.056f,.152f);
            if(!shutters)return;
            for(int sign=-1;sign<=1;sign+=2){
                for(int j=0;j<3;j++)
                    Part("Petrol",sign*(.603f+j*.143f),0,.024f,.137f,1.13f,.079f);
                for(int k=-1;k<=1;k+=2)
                    Part("Iron",sign*.72f,k*.356f,.077f,.354f,.066f,.027f);
            }
        }

        static void BoothSconce(Shape s,int sign)
        {
            var at=BoothLamp(sign);
            s.Box("Iron",at-Z*.199f,V(.156f,.459f,.08f));
            s.Box("Iron",at-Z*.105f+Y*.234f,V(.061f,.056f,.27f));
            Rod(s,"Iron",at+Y*.226f,at+Y*.14f,.032f,-1,6);
            Rod(s,"Iron",at+Y*.109f,at+Y*.199f,.174f,.047f,6);
            Rod(s,"Lit pane",at-Y*.133f,at+Y*.109f,.106f,.132f,6);
            Rod(s,"Iron",at-Y*.168f,at-Y*.125f,.134f,.13f,6);
            for(int i=0;i<6;i++){
                var d=Orbit(i*Tau/6);
                Rod(s,"Iron",at+d*.105f-Y*.136f,at+d*.139f+Y*.113f,.011f,-1,5);
            }
        }

        // Match the station's 24.5 degree pitch and 14 cm of settled snow.
        const float BoothPitch=1.88f/4.12f;
        static void BoothRoof(Shape s)
        {
            const float ridge=3.873f,span=2.412f;
            float Height(float x)=>ridge-BoothPitch*Mathf.Abs(x);
            for(int end=-1;end<=1;end+=2){
                float z=1.471f*end;
                s.Box("Chestnut",V(0,2.692f,z),V(4.64f,.234f,.261f));
                for(int i=-10;i<=10;i++){
                    float x=i*.194f,h=Height(x)-2.775f;
                    s.Box(i%4==1?"Oak":"Chestnut",V(x,2.775f+h*.5f,z),V(.19f,h,.152f));
                }
                s.Box("OakLight",V(0,3.28f,z+.09f*end),V(.126f,.992f,.103f));
            }
            for(int side=-1;side<=1;side+=2){
                Vector3 Edge(float x,float z,float lift=0)=>V(x*side,Height(x)+lift,z);
                // Timber soffit, bargeboards and visible ends of the purlins.
                Timber(s,"Chestnut",Edge(-.023f,0,.056f),Edge(span,0,.056f),.162f,3.683f);
                for(int i=0;i<3;i++){
                    float x=.64f+i*.73f;
                    s.Box("Oak",Edge(x,0,-.075f),V(.118f,.221f,3.806f));
                }
                for(int end=-1;end<=1;end+=2){
                    float z=end*1.817f;
                    Timber(s,"OakLight",Edge(-.024f,z),Edge(span,z),.185f,.117f);
                    Timber(s,"Chestnut",Edge(.038f,z+.057f*end,-.013f),Edge(span,z+.057f*end,-.013f),.071f,.022f);
                }
                // Each flank shares a ridge. A little variation along the eaves
                // breaks the straight edge without making the snow look scalloped.
                for(int i=0;i<12;i++){
                    Vector3 Snow(int j,bool inner,float lift){
                        float z=(j-6)*.322f;
                        float h=inner?.008f*Mathf.Cos(j):.029f*Mathf.Sin(j*1.36f+side);
                        return Edge(inner?0:2.479f,z,lift+h);
                    }
                    var a=Snow(i,true,.263f);var b=Snow(i+1,true,.263f);
                    var c=Snow(i+1,false,.263f);var d=Snow(i,false,.263f);
                    var e=Snow(i,false,.1f);var f=Snow(i+1,false,.1f);
                    var g=Snow(i,true,.1f);var h=Snow(i+1,true,.1f);
                    void Face(Vector3 p,Vector3 q,Vector3 r,Vector3 t){
                        if(side==1)s.Quad("Fresh snow",p,q,r,t);else s.Quad("Fresh snow",t,r,q,p);
                    }
                    Face(a,b,c,d);Face(d,c,f,e);Face(e,f,h,g);
                    if(i==0)Face(a,d,e,g);
                    if(i==11)Face(b,h,f,c);
                }
                for(int i=0;i<14;i++){
                    float z=i*.271f-1.78f+.084f*Mathf.Cos(i*7);
                    var p=Edge(2.455f,z,.155f);
                    float length=.074f+.239f*Wave(i*4.43f+side);
                    Rod(s,"Fresh snow",p,p-Y*length,.026f+.018f*Wave(i),0,5);
                    if(i%3==1)Rod(s,"Fresh snow",p+Z*.069f,p+Z*.069f-Y*length*.65f,.024f,0,5);
                }
                // The side returns are visible from the platforms.
                Vector3 Eave(int i)=>V(2.301f*side,2.755f-.128f*Mathf.Cos(i*Mathf.PI/8),i*.446f);
                for(int i=-4;i<4;i++){
                    var p=Eave(i);
                    Rod(s,"Iron",p,Eave(i+1),.008f,-1,5);
                    Gem(s,i%3==0?"Filament pearl":"Filament honey",p-Y*.033f,.026f,.046f,.026f,6);
                }
            }
        }

        static void BoothSign(Transform stage,Shape s)
        {
            var plate=V(0,2.919f,1.652f);
            Chamfer(s,"OakLight",plate,V(2.65f,.479f,.161f),.034f);
            Chamfer(s,"Brass",plate+Z*.072f,V(2.606f,.435f,.043f),.019f);
            Chamfer(s,"Petrol",plate+Z*.079f,V(2.57f,.397f,.052f),.017f);
            for(int sign=-1;sign<=1;sign+=2){
                Star(s,"Brass",plate+V(sign*1.14f,0,.105f),.078f,6);
                var last=BoothBulb(sign,0)+Y*.07f;
                for(int j=1;j<=6;j++){
                    var p=BoothBulb(sign,j);
                    Rod(s,"Iron",last,p+Y*.07f,.009f,-1,5);last=p+Y*.07f;
                    Rod(s,"Iron",last,p,.011f,-1,5);
                    string glass=j%3==1?"Filament rose":j%3==2?"Filament pearl":"Filament honey";
                    Gem(s,glass,p,.035f,.044f,.035f,6);
                }
            }
            var name=FestiveLettering.Letter(stage,"Carved photo sign",Treatment.Carved,83,
                new Vector2(2.028f,.322f),L.T("Фотобудка"));
            name.transform.localPosition=plate+Z*.11f;
            name.transform.localRotation=Quaternion.Euler(0,180,0);
        }
    }
}
