using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    /// A card on the hall's screen: dark velvet in a line of gold with bulbs and a star, a small heading, the title, a bar, a
    /// line of what is going on and one below it. What comes on next, what it waits for, why not, whose song is voted on.
    internal sealed class StageCard:IDisposable
    {
        // Laid out as it was drawn: 1280 x 720 on a picture of StageScreen.Wide.
        const float Dot=StageScreen.Wide/1280f;
        internal const float BarWide=3.7f,TextWide=5.3f;
        // What stands low is no wider than this: beside it, from the tables in the middle, the DJ's desk hides the card.
        const float LowWide=3.6f;
        static readonly Color Gold=new Color(1f,.82f,.42f),Cream=new Color(.98f,.94f,.85f),Dim=new Color(.77f,.75f,.81f);
        static Texture2D cloth,bulb,star;
        readonly GameObject root;readonly List<UnityEngine.Object> made=new List<UnityEngine.Object>();
        readonly TextMeshPro kicker,title,status,after;readonly Material even,odd,barRim,barBack,barFill;readonly Mesh fill;readonly GameObject bar;
        string saidTitle;float share=-1,filled=-1,sway,turn,shownAt,late;bool busy,up;
        internal static Vector3 At(float x,float y,float z=0)=>new Vector3((x-640)*Dot,(360-y)*Dot,z);

        internal StageCard(Transform stage,string name)
        {
            root=new GameObject(name);root.transform.SetParent(stage,false);root.transform.localPosition=new Vector3(0,StageScreen.Middle,7.165f);
            made.Add(Panel(root.transform));(even,odd)=Bulbs(root.transform,made);
            bar=new GameObject("Bar");bar.transform.SetParent(root.transform,false);bar.transform.localPosition=At(640,423);
            barRim=Pill("Rim",BarWide+.05f,.145f,2513,new Color(.47f,.34f,.17f));barBack=Pill("Back",BarWide+.02f,.115f,2514,new Color(.08f,.03f,.07f));
            fill=new Mesh{name="Stage card bar"};made.Add(fill);barFill=Paint("Fill",fill,2515,Gold);
            if(!star){star=new Texture2D(64,64,TextureFormat.RGBA32,true){name="Stage card star",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};star.SetPixels32(Points(64));star.Apply(true,true);}
            var point=GameObject.CreatePrimitive(PrimitiveType.Quad);point.name="Star";UnityEngine.Object.Destroy(point.GetComponent<Collider>());point.transform.SetParent(root.transform,false);point.transform.localPosition=At(640,100);point.transform.localScale=Vector3.one*.27f;
            var shine=new Material(Shader.Find("Sprites/Default")){mainTexture=star,color=Gold,renderQueue=2512};made.Add(shine);var pr=point.GetComponent<Renderer>();pr.sharedMaterial=shine;pr.shadowCastingMode=ShadowCastingMode.Off;pr.receiveShadows=false;
            kicker=Line("Kicker",At(640,165),.235f,Gold);title=Line("Title",At(640,302),.42f,Cream);status=Line("Status",At(640,508),.285f,Cream);after=Line("After",At(640,618),.20f,Dim);after.rectTransform.sizeDelta=new Vector2(LowWide,.5f);after.overflowMode=TextOverflowModes.Ellipsis;
            // (2.37) The video's own picture inside the gold line, darker where words stand on it.
            still=new GameObject("Still");still.transform.SetParent(root.transform,false);still.transform.localPosition=Vector3.back*.008f;stillMesh=new Mesh{name="Stage card still"};made.Add(stillMesh);still.AddComponent<MeshFilter>().sharedMesh=stillMesh;
            stillInk=new Material(Shader.Find("Sprites/Default")){color=new Color(1,1,1,0),renderQueue=2511};made.Add(stillInk);var sr=still.AddComponent<MeshRenderer>();sr.sharedMaterial=stillInk;sr.shadowCastingMode=ShadowCastingMode.Off;sr.receiveShadows=false;still.SetActive(false);
            root.SetActive(false);
        }
        readonly GameObject still;readonly Mesh stillMesh;readonly Material stillInk;Texture stillOf;float stillOpen;
        // How bright the picture is from top to bottom (y of the 720): heading, title, bar and what is going on stay readable on any of them.
        static readonly (float y,float light)[] Light={(47,.60f),(130,.52f),(205,.46f),(330,.40f),(440,.42f),(540,.38f),(673,.30f)};
        /// The picture behind the words; null: only the velvet.
        internal void Still(Texture t)
        {
            if(stillOf==t&&(t||!still.activeSelf))return;stillOf=t;if(!t){still.SetActive(false);stillOpen=0;return;}
            const float left=47,right=1233,top=47,low=673;float have=(float)t.width/t.height,want=(right-left)/(low-top),wide=1,high=1,inset=0;
            // Cut to the frame when it is about as wide; an upright one stands in the middle, whole.
            if(have>=want)wide=want/have;else if(have>1.2f)high=have/want;else inset=(right-left-(low-top)*have)/2;
            int n=Light.Length;var v=new Vector3[n*2];var u=new Vector2[n*2];var c=new Color[n*2];var tri=new int[(n-1)*6];
            for(int i=0;i<n;i++)
            {
                float y=Light[i].y,k=(low-y)/(low-top);for(int j=0;j<2;j++){v[i*2+j]=At(j==0?left+inset:right-inset,y);u[i*2+j]=new Vector2(.5f+(j-.5f)*wide,.5f+(k-.5f)*high);c[i*2+j]=new Color(Light[i].light,Light[i].light,Light[i].light,1);}
                if(i>0){int a=i*6-6,b=i*2-2;tri[a]=b;tri[a+1]=b+1;tri[a+2]=b+2;tri[a+3]=b+2;tri[a+4]=b+1;tri[a+5]=b+3;}
            }
            stillMesh.Clear();stillMesh.vertices=v;stillMesh.uv=u;stillMesh.colors=c;stillMesh.triangles=tri;stillMesh.RecalculateBounds();stillInk.mainTexture=t;still.SetActive(true);
        }
        TextMeshPro Line(string name,Vector3 at,float capital,Color colour)
        {
            var go=new GameObject(name);go.transform.SetParent(root.transform,false);go.transform.localPosition=at+Vector3.back*.02f;var t=go.AddComponent<TextMeshPro>();
            var face=StageScreen.Face;if(face)t.font=face;t.rectTransform.sizeDelta=new Vector2(TextWide,.5f);t.enableAutoSizing=false;t.fontSize=capital/StageScreen.Capital(t.font);t.color=colour;
            t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;t.richText=false;t.text="";return t;
        }
        Material Paint(string name,Mesh mesh,int queue,Color colour)
        {
            var go=new GameObject(name);go.transform.SetParent(bar.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var m=new Material(Shader.Find("Sprites/Default")){color=colour,renderQueue=queue};made.Add(m);var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;return m;
        }
        Material Pill(string name,float wide,float high,int queue,Color colour){var mesh=new Mesh{name="Stage card "+name};made.Add(mesh);Round(mesh,-wide/2,wide/2,high);return Paint(name,mesh,queue,colour);}
        static void Round(Mesh mesh,float from,float to,float high)
        {
            const int n=10;float r=high/2;to=Mathf.Max(to,from+high);var v=new Vector3[2*n+2];var c=new Color[v.Length];var tri=new List<int>();
            for(int i=0;i<=n;i++){float a=Mathf.PI*(.5f+i/(float)n);v[i]=new Vector3(from+r+Mathf.Cos(a)*r,Mathf.Sin(a)*r);v[n+1+i]=new Vector3(to-r-Mathf.Cos(a)*r,-Mathf.Sin(a)*r);}
            for(int i=0;i<c.Length;i++)c[i]=Color.white;for(int i=1;i<v.Length-1;i++){tri.Add(0);tri.Add(i+1);tri.Add(i);}
            mesh.Clear();mesh.vertices=v;mesh.colors=c;mesh.uv=new Vector2[v.Length];mesh.SetTriangles(tri,0);mesh.RecalculateBounds();
        }

        /// What it says. `part` 0 to 1 fills the bar, below 0 there is none; `works`: the bulbs run slowly.
        internal void Say(string heading,string name,string doing,float part,string below,bool works)
        {
            Set(kicker,heading,TextWide);if(saidTitle!=name){saidTitle=name;Entitle(name);}Set(status,doing,TextWide);Set(after,below,TextWide);
            share=part;busy=works;
        }
        /// Only the line of what is going on, low, below the words of a song that runs without a picture.
        internal void Say(string doing,string below){Still(null);Set(kicker,"",TextWide);if(saidTitle!=""){saidTitle="";title.text="";}Set(status,doing,TextWide);Set(after,below,TextWide);share=-1;busy=false;late=1;}
        void Set(TextMeshPro t,string text,float wide)
        {
            text??="";if(t.text==text)return;float unit=StageScreen.Capital(t.font),most=(t==kicker?.235f:.20f)/unit;
            if(t==after){t.text=text;return;}
            if(t==status)
            {
                // Two rows (1.4 capitals apart, as the title's) rather than behind the desk; then a little higher.
                t.lineSpacing=0;StageScreen.Fit(t,text,LowWide,.285f/unit,.26f/unit);bool two=t.textWrappingMode!=TextWrappingModes.NoWrap;
                if(two)t.lineSpacing=100*(1.4f*unit*10-t.font.faceInfo.lineHeight/t.font.faceInfo.pointSize);t.transform.localPosition=At(640,two?478:508)+Vector3.back*.02f;t.text=text;return;
            }
            t.fontSize=most;
            float w=text.Length==0?0:t.GetPreferredValues(text,float.PositiveInfinity,float.PositiveInfinity).x;if(w>wide)t.fontSize=most*wide/w;t.text=text;
        }
        // The serif of the cabaret's signs, as long as it has every letter and they stay large; a long title goes into the narrow face of the game.
        void Entitle(string name)
        {
            name=(name??"").Trim();if(name.Length>90)name=name.Substring(0,89)+"…";
            var serif=FestiveLettering.Face(Treatment.Marquee);
            if(!(serif&&Has(serif,name)&&Try(serif,.35f,.27f))&&StageScreen.Face)Try(StageScreen.Face,.34f,0);
            title.text=name;
            bool Try(TMP_FontAsset face,float two,float least)
            {
                float unit=StageScreen.Capital(face);title.font=face;title.lineSpacing=0;StageScreen.Fit(title,name,TextWide,.42f/unit,two/unit);
                // (Two rows stand 1.4 capitals apart, whatever the face thinks of its lines.)
                title.lineSpacing=100*(1.4f*unit*10-face.faceInfo.lineHeight/face.faceInfo.pointSize);return title.fontSize*unit>=least;
            }
        }
        static bool Has(TMP_FontAsset face,string text){foreach(char c in text)if(!char.IsWhiteSpace(c)&&!face.HasCharacter(c,false,true))return false;return true;}

        /// It turns to something else: quiet again, a title and nothing more.
        internal void Fresh(){shownAt=Time.unscaledTime;late=0;filled=-1;Still(null);}
        internal void Show(bool on){if(!root||up==on)return;up=on;root.SetActive(on);if(on)Fresh();}
        /// Every frame while it is up. The bar and what is going on come only when it takes a moment: most cards are a title and nothing else.
        internal void Tick(bool now=false)
        {
            if(!up)return;float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            late=now?1:Mathf.MoveTowards(late,Time.unscaledTime-shownAt>.8f?1:0,dt/.3f);
            if(still.activeSelf){stillOpen=Mathf.MoveTowards(stillOpen,1,dt/.5f);Fade(stillInk,stillOpen*stillOpen*(3-2*stillOpen));}
            StageVeil.Dim(kicker);StageVeil.Dim(title);StageVeil.Dim(status,late);StageVeil.Dim(after,late);
            bool has=share>=0;if(bar.activeSelf!=has)bar.SetActive(has);
            if(has)
            {
                float to=Mathf.Clamp01(share);filled=filled<0?to:Mathf.Lerp(filled,to,1-Mathf.Exp(-dt*6));if(Mathf.Abs(filled-to)<.002f)filled=to;
                if(!Mathf.Approximately(filled,drawn)){drawn=filled;Round(fill,-BarWide/2,-BarWide/2+BarWide*filled,.095f);}
                Fade(barRim,late);Fade(barBack,late);Fade(barFill,late*(filled>.001f?1:0));
            }
            // They run while something is being fetched, and stand still under a title that waits.
            sway=Mathf.MoveTowards(sway,busy&&late>0?1:0,dt/.6f);turn+=dt*1.7f*sway;float s=(.5f-.5f*Mathf.Cos(turn))*sway;
            Glow(even,Mathf.Lerp(1,.5f,s));Glow(odd,Mathf.Lerp(.5f,1,s));
        }
        float drawn=-1;
        static void Fade(Material m,float a){var c=m.color;if(Mathf.Abs(c.a-a)>.004f){c.a=a;m.color=c;}}
        static void Glow(Material m,float a){var c=m.color;if(Mathf.Abs(c.a-a)>.004f){c.a=a;m.color=c;}}
        public void Dispose(){foreach(var o in made)if(o)UnityEngine.Object.Destroy(o);made.Clear();if(root)UnityEngine.Object.Destroy(root);}

        // ---- the velvet and its frame, one picture for the cards and the score table
        /// The panel of a card, as large as the picture. (After everything solid and the sky, before everything transparent.)
        internal static Material Panel(Transform parent)
        {
            var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name="Panel";UnityEngine.Object.Destroy(q.GetComponent<Collider>());q.transform.SetParent(parent,false);q.transform.localScale=new Vector3(StageScreen.Wide,StageScreen.High,1);
            var m=new Material(Shader.Find("Sprites/Default")){mainTexture=Cloth(),renderQueue=2510};var r=q.GetComponent<Renderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return m;
        }
        internal static (Material,Material) Bulbs(Transform parent,List<UnityEngine.Object> made)
        {
            Material One(int first)
            {
                var v=new List<Vector3>();var u=new List<Vector2>();var c=new List<Color>();var t=new List<int>();const float half=17;
                for(int i=first;i<29;i+=2)foreach(float y in new[]{26.5f,693.5f}){float x=70+i*40.7f;int k=v.Count;v.Add(At(x-half,y+half));v.Add(At(x-half,y-half));v.Add(At(x+half,y-half));v.Add(At(x+half,y+half));u.Add(Vector2.zero);u.Add(Vector2.up);u.Add(Vector2.one);u.Add(Vector2.right);for(int j=0;j<4;j++)c.Add(Color.white);t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});}
                var mesh=new Mesh{name="Stage card bulbs"};mesh.SetVertices(v);mesh.SetUVs(0,u);mesh.SetColors(c);mesh.SetTriangles(t,0);mesh.RecalculateBounds();made.Add(mesh);
                var go=new GameObject("Bulbs "+first);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var m=new Material(Shader.Find("Sprites/Default")){mainTexture=Bulb(),color=new Color(1f,.84f,.51f,first==0?1:.5f),renderQueue=2512};made.Add(m);
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;return m;
            }
            return (One(0),One(1));
        }
        static Texture2D Bulb()
        {
            if(bulb)return bulb;const int n=32;bulb=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Stage card bulb",wrapMode=TextureWrapMode.Clamp};var px=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){float d=new Vector2(x+.5f-n/2f,y+.5f-n/2f).magnitude/(n/2f);float a=Mathf.Clamp01((.40f-d)/.08f)+.45f*Mathf.Pow(Mathf.Clamp01(1-d),2);px[y*n+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(a)));}
            bulb.SetPixels32(px);bulb.Apply(true,true);return bulb;
        }
        internal static Texture2D Cloth()
        {
            if(cloth)return cloth;const int w=768,h=432;cloth=new Texture2D(w,h,TextureFormat.RGB24,true){name="Stage card velvet",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
            cloth.SetPixels32(Weave(w,h));cloth.Apply(true,true);return cloth;
        }
        // Five points, folded into one half point: how far inside its edge.
        static Color32[] Points(int n)
        {
            var px=new Color32[n*n];float big=n/2f-2,k=Mathf.PI/5;var tip=new Vector2(0,big);var notch=new Vector2(Mathf.Sin(k),Mathf.Cos(k))*big*.42f;var edge=(notch-tip).normalized;
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){float x=i+.5f-n/2f,y=j+.5f-n/2f+1,a=Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x,y)+k,2*k)-k),r=Mathf.Sqrt(x*x+y*y);var p=new Vector2(Mathf.Sin(a)*r,Mathf.Cos(a)*r)-tip;px[j*n+i]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(.5f+p.x*edge.y-p.y*edge.x)));}
            return px;
        }
        static Color32[] Weave(int w,int h)
        {
            float unit=1280f/w;var px=new Color32[w*h];uint seed=2463534242;
            // How far from the line of a rounded frame `inset` from the rim.
            float Frame(float x,float y,float inset,float round){float qx=Mathf.Abs(x-640)-(640-inset-round),qy=Mathf.Abs(y-360)-(360-inset-round);return Mathf.Abs(new Vector2(Mathf.Max(qx,0),Mathf.Max(qy,0)).magnitude+Mathf.Min(Mathf.Max(qx,qy),0)-round);}
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            {
                float x=(i+.5f)*unit,y=720-(j+.5f)*unit;float r=Mathf.Min(1,new Vector2((x-640)/860,(y-330)/520).magnitude);var c=new Vector3(44-32*r,12-7*r,34-20*r);
                c=Vector3.Lerp(c,new Vector3(176,128,56),Mathf.Clamp01((3.2f-Frame(x,y,26.5f,26))/1.7f));c=Vector3.Lerp(c,new Vector3(96,66,34),Mathf.Clamp01((1.9f-Frame(x,y,41,18))/1.7f));
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;float grain=(seed&1023)/1023f; // (so that the dark does not show in steps)
                px[j*w+i]=new Color32((byte)(c.x+grain),(byte)(c.y+grain),(byte)(c.z+grain),255);
            }
            return px;
        }
    }
}
