using System.Collections.Generic;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Inlaid pieces can have a dozen colours on a single moving part. Pack
        // their albedo and light into two tiny ramps so each part draws once.
        const string Inlay="Winter inlay", Down="Down", Coal="Jet", Slate="Slate", Rose="Rose",
            Velvet="Velvet", GlacierFace="Beryl", GlacierEdge="Rime",
            GlacierShade="Cobalt", Moonstone="Moonstone", Hoar="Hoar", Bay="Bay", Fleece="Fleece", Skin="Skin";
        readonly Dictionary<string,float> swatches=new Dictionary<string,float>();
        void MakeEnamel()
        {
            if(paints.ContainsKey(Inlay))return;
            var dye=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var light=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            owned.Add(dye); owned.Add(light);
            Color Tint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            void Row(string key,int baseRgb,int topRgb,float glow=.16f)
            {
                int y=swatches.Count;
                swatches.Add(key,(y+.5f)/32);
                for (int x=0;x<32;x++)
                {
                    float f=x/31f;
                    Color c=Color.Lerp(Tint(baseRgb),Tint(topRgb),f);
                    dye.SetPixel(x,y,c);
                    light.SetPixel(x,y,c*Mathf.Sqrt(glow*(.43f+.57f*f)));
                }
            }
            Row(Ink,0x0d1024,0x2f3a56); Row(Coal,0x060816,0x111222); Row(Slate,0x2c3553,0x879cb3);
            Row(Breast,0x9d2231,0xfa603f,.12f); Row(Bib,0xab4543,0xff9a68,.13f);
            Row(Rose,0xb32238,0xff9772,.25f);
            Row(Down,0xacc4dc,0xfff8e8,.35f); Row(Cream,0xf7c193,0xfff4cb,.4f);
            Row(Red,0x870e26,0xe43832,.22f); Row(Velvet,0x340d22,0x8a1433);
            Row(Pine,0x062535,0x128277);
            Row(Gold,0xbb5a1c,0xffdf7c,.36f); Row(Lit,0xff9038,0xfff7bc,1);
            Row(Blue,0x79c6ff,0xebffff,1); Row(Mint,0x2fb299,0xbcfff6,.64f);
            Row(GlacierFace,0x103781,0x75ffe6,.64f); Row(GlacierEdge,0x2e8ad6,0xd6fffe,.85f);
            Row(GlacierShade,0x1b1355,0x4fbcdf,.49f); Row(Moonstone,0x2161a7,0xb3fbff,.56f);
            Row("Fir shade",0x092a2f,0x156254,.16f); Row("Fir tips",0x0e5146,0x49ac79,.26f);
            Row("Caramel",0x632838,0xdd8342,.27f); Row("Marzipan",0xbc5b38,0xffc577,.37f);
            Row("Plum",0x170f39,0x683670,.17f); Row("Peacock",0x082041,0x22647b,.21f);
            Row(Hoar,0x8fa9c6,0xdde9f6,.12f); Row(Bay,0x2c130d,0x9a4f2b,.13f);
            Row(Fleece,0x4a2b1c,0xb07a4a,.13f); Row(Skin,0xa8583f,0xf0b48c,.17f); Row(Oak,0x3d1e14,0x84492f,.12f);
            dye.Apply(false,true); light.Apply(false,true);
            Paint(Inlay,0xffffff,.08f);
            var m=paints[Inlay];
            if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",dye);
            if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",dye);
            if(m.HasProperty("_EmissionMap")) {
                m.SetTexture("_EmissionMap",light);
                m.SetColor("_EmissionColor",Color.white);
            }
        }

        // Shapes own the vertices of each face. U selects the value along a
        // colour ramp, V selects the finish. Gradient limits are part-local.
        Transform Carve(Transform parent,string name,Vector3 at,Shape shape,float bottom,float top)
        {
            InlayUV(shape,bottom,top);
            return Mount(parent,name,at,shape);
        }
        void InlayUV(Shape shape,float bottom,float top)
        {
            var indices=new List<int>();
            foreach(var group in shape.T)
            {
                float v=swatches[group.Key];
                foreach(int i in group.Value) {
                    float f=Mathf.InverseLerp(bottom,top,shape.V[i].y);
                    shape.U[i]=new Vector2((.5f+31*f)/32,v);
                }
                indices.AddRange(group.Value);
            }
            shape.T.Clear();
            shape.T.Add(Inlay,indices);
        }

        // Swept elliptical sections. Used for curved feather vanes, the deer,
        // runners and braids. The two ends taper independently into the joints.
        static void Sweep(Shape s,string colour,Vector3 a,Vector3 bend,Vector3 b,
            Vector3 across,float width,float depth,float root=0,float end=0,int spans=8,int sides=8,bool round=false)
        {
            Vector3 u=Vector3.ProjectOnPlane(across,b-a).normalized;
            Vector3 v=Vector3.Cross((b-a).normalized,u);
            if (!s.T.TryGetValue(colour,out var indices)) s.T[colour]=indices=new List<int>();
            int start=s.V.Count;
            for(int j=0;j<=spans;j++)
            {
                float t=j/(float)spans;
                var p=Vector3.Lerp(a,b,round ? .5f-.5f*Mathf.Cos(Mathf.PI*t) : t)+bend*(4*t*(1-t));
                float tip=Mathf.Lerp(root,end,t);
                float r= (j==0 || j==spans) ? tip : Mathf.Lerp(tip,1,Mathf.Sin(Mathf.PI*t));
                for(int i=0;i<sides;i++)
                {
                    float angle=i*Tau/sides;
                    s.V.Add(p+r*(width*Mathf.Cos(angle)*u+depth*Mathf.Sin(angle)*v));
                    s.U.Add(Vector2.zero); s.N.Add(O);
                }
            }
            // Close blunt tips where the cut end is visible, e.g. a hoof.
            int last=start+sides*spans;
            for(int i=1;i<sides-1;i++)
            {
                if(root!=0){indices.Add(start);indices.Add(start+i+1);indices.Add(start+i);}
                if(end!=0){indices.Add(last);indices.Add(last+i);indices.Add(last+i+1);}
            }
            for(int j=0;j<=spans;j++)
            for(int i=0;i<sides;i++)
            {
                int k=start+j*sides+i, next=k+(i+1)%sides-i, prev=k+(i+sides-1)%sides-i;
                int offset=j==0 && root==0 ? sides : j==spans && end==0 ? -sides : 0;
                var tangent=s.V[next+offset]-s.V[prev+offset];
                var axis=s.V[j==spans?k:k+sides]-s.V[j==0?k:k-sides];
                s.N[k]=Vector3.Cross(tangent,axis).normalized;
                if(j==spans)continue;
                if(j!=0 || root!=0){indices.Add(k);indices.Add(next);indices.Add(k+sides);}
                if(j!=spans-1 || end!=0){indices.Add(k+sides);indices.Add(next);indices.Add(next+sides);}
            }
        }

        static void Bead(Shape s,string colour,Vector3 p,float w,float h,float d)
        {
            Sweep(s,colour,p-Z*d,O,p+Z*d,X,w,h,0,0,10,12,true);
        }
    }
}
