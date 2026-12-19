using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // All positions are in the estate's metre frame. Only the existing activity
    // controllers write game progress. This layer reads their accepted state.
    internal sealed partial class EstateLife : MonoBehaviour
    {
        VenueModel hall;
        WinterglassLine rail;
        MidnightPost post;
        int festival;
        Vector3 visitor;
        Transform wayfinder;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Dictionary<string,Material> paints = new Dictionary<string,Material>();
        readonly List<(Transform root, Action<float> animate)> scenes = new List<(Transform,Action<float>)>();
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward,O=Vector3.zero;
        const float Tau=2*Mathf.PI;
        const string Gold="Brass",Ink="Ink",Oak="Walnut",Cream="Ivory",Red="Cranberry",Pine="Spruce",
            Sky="Enamel",Mint="Glacier",Lit="Flame",Blue="Moon",Ruby="Ruby",Amber="Copper",Russet="Russet";
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Vector3 Arc(float a)=>V(Mathf.Cos(a),Mathf.Sin(a),0);
        static Vector3 Orbit(float a)=>V(Mathf.Cos(a),0,Mathf.Sin(a));
        static float Wave(float t)=>.5f+.5f*Mathf.Sin(t);
        static float Pulse(float age,float duration)=>age>=0 && age<duration ? Mathf.Sin(Mathf.PI*age/duration) : 0;
        static void Show(Transform t,bool visible){if(t.gameObject.activeSelf!=visible)t.gameObject.SetActive(visible);}

        void Paint(string name,int hex,float metal=0,float glow=.07f)
        {
            Color tint=new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
            var m=new Material(WardrobeModels.LitShader()){name="Estate • "+name};
            owned.Add(m);paints.Add(name,m);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",tint);
            if(m.HasProperty("_Color"))m.SetColor("_Color",tint);
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.32f+.4f*metal);
            if(m.HasProperty("_EmissionColor")){
                m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",tint.linear*glow);
                m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
            }
        }
        internal Material PackedSnow => paints["Packed snow"];
        internal void Bind(VenueModel venue, WinterglassLine line, MidnightPost letters)
        {
            hall=venue;rail=line;post=letters;
            Paint("Packed snow",0xb3cfe9,0,.14f);
            Paint(Gold,0xe6af57,.42f,.17f);Paint(Ink,0x15172a);Paint(Oak,0x6e3927);
            Paint(Cream,0xffebbe,0,.14f);Paint(Red,0xc32835);Paint(Pine,0x166558);
            Paint(Sky,0x226590,.18f);Paint(Mint,0x85e6db,.17f,.48f);
            Paint(Lit,0xffc570,.06f,1.75f);Paint(Blue,0x9feaff,.1f,1.55f);Paint(Ruby,0xff392b,0,1.18f);
            Paint(Amber,0xf37425,.05f,.39f);Paint(Russet,0xb45121,0,.095f);
            Foyer();Workshop();Hearth();Observatory();Archive();
            Tickets();Icehouse();Station();Keeper();Courtyard();
        }
        void OnDestroy(){foreach(var item in owned)if(item)Destroy(item);}
        internal void Tick(Vector3 pos,int state)
        {
            visitor=pos;festival=state;
            TickParlours(pos);
            TickGallery();
            float t=Time.time;
            foreach(var scene in scenes){
                bool near=(pos-scene.root.localPosition).sqrMagnitude<14*14 || (scene.root==wayfinder && guideAge<45);
                Show(scene.root,near);
                if(near)scene.animate(t);
            }
        }
        Transform Room(string name,Vector3 origin)=>Child(transform,"Clockwork • "+name,origin);
        static Transform Child(Transform parent,string name,Vector3 at)
        {
            var root=new GameObject(name).transform;root.SetParent(parent,false);root.localPosition=at;
            return root;
        }
        // One shared material per finish, one mesh per moving part or static assembly.
        Transform Mount(Transform parent,string name,Vector3 at,Shape s,bool frozen=true)
        {
            var part=Child(parent,name,at);
            var order=s.T.Keys.ToList();
            var mesh=s.Bake(name,order);owned.Add(mesh);
            if(order.Contains(ToyPaint))mesh.RecalculateTangents();
            if(frozen)mesh.UploadMeshData(true);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=part.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials=order.Select(key=>paints[key]).ToArray();
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return part;
        }
        static void Rod(Shape s,string m,Vector3 a,Vector3 b,float r,float end=-1,int n=10)
        {
            if(end<0)end=r;
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.94f?X:Y).normalized;
            var v=Vector3.Cross(axis,u);
            var p=u;
            for(int i=1;i<=n;i++){
                float t=Tau*i/n;var q=i==n?u:u*Mathf.Cos(t)+v*Mathf.Sin(t);
                if(end==0)s.Tri(m,a+p*r,a+q*r,b);
                else{
                    s.Quad(m,a+p*r,a+q*r,b+q*end,b+p*end);
                    s.Tri(m,b,b+p*end,b+q*end);
                }
                s.Tri(m,a,a+q*r,a+p*r);p=q;
            }
        }
        static void Gem(Shape s,string m,Vector3 c,float w,float h=0,float d=0,int sides=8)
        {
            if(h==0)h=w;if(d==0)d=w;
            Vector3 At(int i,float y,float radius)=>c+V(w*radius*Mathf.Cos(Tau*i/sides),h*y,d*radius*Mathf.Sin(Tau*i/sides));
            for(int i=0;i<sides;i++){
                var a=At(i,0,1);var b=At(i+1,0,1);
                var l=At(i,-.69f,.73f);var r=At(i+1,-.69f,.73f);
                var u=At(i,.69f,.73f);var v=At(i+1,.69f,.73f);
                s.Quad(m,l,a,b,r);s.Quad(m,a,u,v,b);
                s.Tri(m,l,r,c-Y*h);s.Tri(m,u,c+Y*h,v);
            }
        }
        static void Hoop(Shape s,string m,Vector3 c,Vector3 a,Vector3 b,float width,int n=36)
        {
            var p=c+a;
            for(int i=1;i<=n;i++){
                float t=Tau*i/n;var q=c+a*Mathf.Cos(t)+b*Mathf.Sin(t);
                Rod(s,m,p,q,width,-1,5);p=q;
            }
        }
        static void Star(Shape s,string m,Vector3 c,float radius,int tips=5)
        {
            var a=Y*radius;
            for(int i=1;i<=tips*2;i++){
                var b=Arc(Mathf.PI*(.5f+i/(float)tips))*radius*(i%2==0?1:.45f);
                s.Tri(m,c+a,c+b,c+Z*radius*.22f);s.Tri(m,c+b,c+a,c-Z*radius*.22f);a=b;
            }
        }
        static void Lantern(Shape s,Vector3 at,float size)
        {
            Rod(s,Ink,at,at+Y*size*.13f,size*.35f);
            Rod(s,Lit,at+Y*size*.13f,at+Y*size*.76f,size*.24f,size*.30f,6);
            Rod(s,Gold,at+Y*size*.76f,at+Y*size,size*.41f,.018f,6);
            for(int i=0;i<6;i++){
                var a=Orbit(i*Tau/6)*size;
                Rod(s,Ink,at+a*.25f,at+a*.31f+Y*size*.79f,size*.027f,-1,5);
            }
            Gem(s,Gold,at+Y*size,size*.068f);
        }
        static void Garland(Shape s,Vector3 a,Vector3 b,float dip,string bulbs)
        {
            int n=Mathf.Max(8,Mathf.CeilToInt(Vector3.Distance(a,b)*6));
            var p=a;
            for(int i=1;i<=n;i++){
                float f=i/(float)n;
                var q=Vector3.Lerp(a,b,f)-Y*(dip*4*f*(1-f));
                Rod(s,Pine,p,q,.055f,-1,6);
                for(int j=-1;j<=1;j+=2)Rod(s,Pine,p,q+V(0,-.10f,j*.09f),.075f,0,6);
                if(i%2==0)Gem(s,i%4==0?Red:bulbs,q-Y*.116f,.057f,.073f,.057f);
                p=q;
            }
        }
        // Small pinpoints on a common rotating axis. Kept off the physics and lighting lists.
        Transform Flurry(Transform root,Vector3 at,float radius,float height,string color,int count,bool enamel=false)
        {
            var s=new Shape();
            for(int i=1;i<=count;i++){
                float h=i*.618034f%1;
                var p=Orbit(i*2.4f)*(radius*Mathf.Sqrt(i*.3723f%1)*(1-h*h))+Y*(height*h);
                Star(s,color,p,radius*(.009f+.013f*(i%3)),4);
            }
            return enamel?EnamelToy(root,"Drifting lights",at,s):Mount(root,"Drifting lights",at,s);
        }
    }
}
