using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object=UnityEngine.Object;
namespace StarlightCabaret
{
    // The wardrobe's torn photograph (2.18.3). What a team is to put on and which face to make is a group portrait,
    // not words: the game's own avatars in the drawn costumes, making the drawn face, are stood up in a little studio
    // out of everybody's sight (a painted backdrop, a rug, the wing's own potted palms, three lamps), taken with a camera
    // of its own, and the picture is printed as an old photograph: sepia, grain, a little foxing and some scratches,
    // the paper's border. It is torn down the middle along a ragged line, between the people on its two halves
    // (Server/src/quest_photo.rs draws who stands where and which half is hidden). The half that hangs is in a gilt
    // frame on the notice board; the other is the room's `photo_half` prop, drawn on the card it is, and once found
    // and brought to the frame it goes up beside the first, white tear and all.
    //
    // Only the players in the room and the staff take the picture (a few tenths of a second's work, spread over
    // frames); everybody else never sees the room.
    internal sealed class QuestPhoto
    {
        const float Wide=1.2f,High=.8f;const int PicW=1200,PicH=800,Steps=40;
        static readonly Vector3 Studio=new Vector3(-6000,-400,-6000);
        readonly Transform frame;readonly List<Object> owned;readonly int[] props;
        readonly MeshRenderer[] halves=new MeshRenderer[2];readonly Mesh[] meshes=new Mesh[2];
        readonly Material photo,paper;
        Texture2D picture;string shown;Job job;int failures;
        Transform claimed;MeshFilter cardFace;Renderer cardRenderer;
        /// For the checks: what the picture shows ("costumes left to right|on the left half|face"), how many were taken.
        internal string Painted=>shown;
        internal int Paintings{get;private set;}
        internal bool Hangs(int half)=>halves[half]&&halves[half].enabled;
        internal Texture Picture=>picture;
        internal Transform Frame=>frame;
        internal bool CardShown=>cardFace&&cardFace.gameObject.activeInHierarchy&&cardRenderer.enabled;

        internal QuestPhoto(Transform holder,JObject def,JArray roomProps,List<Object> owned)
        {
            this.owned=owned;props=roomProps?.Select(p=>(int)p).ToArray()??Array.Empty<int>();
            var at=new Vector3((float)def["frame"][0],(float)def["frame"][1],(float)def["frame"][2]);float yaw=(float)def["yaw"]*Mathf.Deg2Rad;var normal=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
            frame=new GameObject("Quest photo frame").transform;frame.SetParent(holder,true);frame.position=at;frame.rotation=Quaternion.LookRotation(-normal,Vector3.up);
            var lit=WardrobeModels.LitShader();
            photo=new Material(lit){name="Quest photograph"};Gloss(photo,.3f,0);
            if(photo.HasProperty("_EmissionColor")){photo.EnableKeyword("_EMISSION");photo.SetColor("_EmissionColor",new Color(.55f,.55f,.55f));photo.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}
            paper=new Material(lit){name="Quest photograph paper",color=new Color(.86f,.8f,.66f)};Gloss(paper,.1f,0);
            var gilt=new Material(lit){name="Quest frame gilt",color=new Color(.74f,.56f,.26f)};Gloss(gilt,.55f,.75f);
            var velvet=new Material(lit){name="Quest frame backing",color=new Color(.09f,.06f,.05f)};Gloss(velvet,.05f,0);
            owned.Add(photo);owned.Add(paper);owned.Add(gilt);owned.Add(velvet);
            // Local: x along the wall, y up, -z out of the wall into the room.
            Box("Quest frame backing",new Vector3(0,0,-.012f),new Vector3(Wide+.08f,High+.08f,.02f),velvet);
            const float bar=.075f;float w=Wide+.06f+bar,h=High+.06f+bar;
            Box("Quest frame moulding",new Vector3(0,h/2,-.03f),new Vector3(w+bar,bar,.05f),gilt);Box("Quest frame moulding",new Vector3(0,-h/2,-.03f),new Vector3(w+bar,bar,.05f),gilt);
            Box("Quest frame moulding",new Vector3(w/2,0,-.03f),new Vector3(bar,h-bar,.05f),gilt);Box("Quest frame moulding",new Vector3(-w/2,0,-.03f),new Vector3(bar,h-bar,.05f),gilt);
            for(int i=0;i<2;i++)
            {
                meshes[i]=new Mesh{name="Quest photo half "+i};owned.Add(meshes[i]);
                var go=new GameObject(i==0?"Quest photo half left":"Quest photo half right");go.transform.SetParent(frame,false);go.transform.localPosition=new Vector3(0,0,-.026f);
                go.AddComponent<MeshFilter>().sharedMesh=meshes[i];halves[i]=go.AddComponent<MeshRenderer>();halves[i].sharedMaterial=photo;halves[i].enabled=false;
            }
            Tear(Tears(1));
        }
        static void Gloss(Material m,float smooth,float metal){if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",smooth);if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",smooth);if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);}
        Renderer Box(string name,Vector3 at,Vector3 scale,Material material,Transform parent=null)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(parent??frame,false);
            go.transform.localPosition=at;go.transform.localScale=scale;var r=go.GetComponent<Renderer>();r.sharedMaterial=material;return r;
        }

        // ---- what is shown
        /// No team in the room: an empty frame.
        internal void Idle(){foreach(var h in halves)if(h)h.enabled=false;job?.Step();Card(-1,false);}
        /// A run's photograph: `paint` says whether this client takes the picture (in the room, or staff).
        internal void Present(JObject state,bool paint)
        {
            var p=state?["photo"] as JObject;if(p==null){Idle();return;}
            var order=p["order"].Select(o=>(int)o).ToArray();int left=(int)p["left"],hidden=Mathf.Clamp((int)p["hidden"],0,1),face=(int)state["face"];
            bool found=(bool)p["found"],placed=(bool)p["placed"];string key=string.Join(",",order)+"|"+left+"|"+face;
            if(key!=shown&&paint&&job==null&&failures<3)job=new Job(this,key,order,left,face);
            job?.Step();
            bool ready=shown==key&&picture;
            Show(halves[1-hidden],ready);Show(halves[hidden],ready&&placed);
            Card(hidden,ready);
        }
        static void Show(Renderer r,bool on){if(r&&r.enabled!=on)r.enabled=on;}
        // The hidden half as the card it is (the room's prop): the picture on its face, plain paper behind.
        void Card(int half,bool ready)
        {
            int index=-1;foreach(var i in props)if(NativeProps.KindOf(i)=="photo_half"){index=i;break;}if(index<0)return;
            var root=NativeProps.Claim(index,out _);if(!root)return;
            if(root!=claimed)
            {
                claimed=root;var body=new GameObject("Quest photo card");body.transform.SetParent(root,false);
                Box("Quest photo card stock",Vector3.zero,new Vector3(.6f,.046f,.8f),paper,body.transform);
                var face=new GameObject("Quest photo card face");face.transform.SetParent(body.transform,false);face.transform.localRotation=Quaternion.Euler(90,0,0);
                cardFace=face.AddComponent<MeshFilter>();cardRenderer=face.AddComponent<MeshRenderer>();cardRenderer.sharedMaterial=photo;cardRenderer.enabled=false;
            }
            bool on=half>=0&&ready;if(!on){if(cardRenderer)cardRenderer.enabled=false;return;}
            cardFace.sharedMesh=meshes[half];
            // (The half's own middle on the card's: the meshes are laid out as they hang in the frame.)
            var b=meshes[half].bounds;cardFace.transform.localPosition=new Vector3(-b.center.x,.0245f,-b.center.y);
            cardRenderer.enabled=true;
        }

        // ---- the tear
        // A ragged line down the middle, the same on every client for the same picture: a wander of up to three and a
        // half per cent of the width either side, in Steps pieces from bottom to top.
        static float[] Tears(int seed)
        {
            var random=new System.Random(seed);var x=new float[Steps+1];float walk=0;
            for(int j=0;j<=Steps;j++){walk=Mathf.Clamp(walk+((float)random.NextDouble()-.5f)*.026f,-.032f,.032f);x[j]=.5f+walk+((float)random.NextDouble()-.5f)*.006f;}
            return x;
        }
        float[] tear;
        void Tear(float[] line)
        {
            tear=line;
            for(int half=0;half<2;half++)
            {
                var v=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
                for(int j=0;j<=Steps;j++)
                {
                    float y=j/(float)Steps,a=half==0?0:line[j],b=half==0?line[j]:1;
                    v.Add(new Vector3((a-.5f)*Wide,(y-.5f)*High,0));uv.Add(new Vector2(a,y));
                    v.Add(new Vector3((b-.5f)*Wide,(y-.5f)*High,0));uv.Add(new Vector2(b,y));
                    if(j>0){int i=v.Count-4;tris.AddRange(new[]{i,i+2,i+3,i,i+3,i+1});}
                }
                var m=meshes[half];m.Clear();m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.RecalculateNormals();m.RecalculateBounds();
            }
        }
        static int Seed(string key){unchecked{int h=17;foreach(char c in key)h=h*31+c;return h;}}

        // ---- taking the picture
        sealed class Job
        {
            readonly QuestPhoto owner;readonly string key;readonly int[] order;readonly int left,face;
            int stage;float began;Transform studio;readonly List<NativeGuestView> people=new List<NativeGuestView>();Camera camera;
            Color32[] raw,done;float lo,hi;int row,seed;float[] line;System.Random random;float start;readonly List<(Vector2 a,Vector2 b,float light)> scratches=new List<(Vector2,Vector2,float)>();
            internal Job(QuestPhoto owner,string key,int[] order,int left,int face){this.owner=owner;this.key=key;this.order=order;this.left=left;this.face=face;start=Time.realtimeSinceStartup;}
            internal void Step()
            {
                try
                {
                    switch(stage)
                    {
                        // A costume that is still being read would stand there in its cover, and that is another answer to the riddle.
                        case 0:if(Time.realtimeSinceStartup-start<25&&order.Any(HostSuits.Awaited))break;Stage();began=Time.unscaledTime;stage=1;break;
                        // The faces take a moment to settle (NativeGuestExpression eases them), the costumes' cloth to hang.
                        case 1:if(Time.unscaledTime-began>=1.8f)stage=2;break;
                        case 2:Take();stage=3;break;
                        case 3:Print();if(row>=PicH)stage=4;break;
                        case 4:Finish();break;
                    }
                }
                catch(Exception e)
                {
                    Debug.LogWarning("[Native Cabaret] Wardrobe photograph could not be taken: "+e.GetType().Name+" "+e.Message);Clean();owner.failures++;owner.job=null;
                }
            }
            void Stage()
            {
                studio=new GameObject("Quest photo studio").transform;studio.position=Studio;var lit=WardrobeModels.LitShader();
                var template=NativeGuestView.Template();if(!template)throw new InvalidOperationException("no avatar to take a picture of");
                // How tall a figure stands decides the framing: the first one is measured.
                float tall=1.5f;
                for(int i=0;i<order.Length;i++)
                {
                    var view=NativeGuestView.Create(template);view.transform.SetParent(studio,true);people.Add(view);
                    view.Set(Studio+Vector3.right*i*3,180,Vector3.zero,"Quest portrait "+(i+1),false);view.Costume(order[i]);
                    var weights=new JArray(Enumerable.Range(0,32).Select(k=>k==face?100:0));view.Expression(weights);
                    foreach(var a in view.GetComponentsInChildren<Animator>(true))a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    if(i==0){var r=view.GetComponentsInChildren<Renderer>(false);if(r.Length>0){var b=r[0].bounds;foreach(var x in r)b.Encapsulate(x.bounds);tall=Mathf.Clamp(b.max.y-Studio.y,1f,2.4f);}}
                }
                // Framed with room over their heads; three wide for two high.
                float high=tall*1.36f,wide=high*1.5f,fov=28;float far=high/2/Mathf.Tan(fov/2*Mathf.Deg2Rad);
                var eye=Studio+new Vector3(0,high*.5f,-far);
                for(int i=0;i<order.Length;i++)
                {
                    bool onLeft=i<left;int k=onLeft?left:order.Length-left,n=onLeft?i:i-left;
                    float u=(onLeft?.09f:.55f)+(n+.5f)/k*.36f;var at=Studio+new Vector3((u-.5f)*wide,0,n%2==1?.18f:0);
                    float yaw=Mathf.Atan2(eye.x-at.x,eye.z-at.z)*Mathf.Rad2Deg;people[i].Set(at,yaw,Vector3.zero,"Quest portrait "+(i+1),false);
                    people[i].transform.position=at;
                }
                // A painted backdrop and a rug.
                var backdrop=Quad(studio,"Backdrop",new Vector3(0,high*.55f,1.4f),Quaternion.identity,new Vector3(wide*1.7f,high*1.7f,1),Painted(lit,Backdrop(),new Color(.8f,.82f,.86f)));
                Quad(studio,"Rug",new Vector3(0,.002f,-.2f),Quaternion.Euler(90,0,0),new Vector3(wide*1.7f,3.4f,1),Painted(lit,Rug(),Color.white));
                // The wing's own palms at the sides, if the wing is drawn.
                var palm=QuestWing.Instance?QuestWing.Instance.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.name.StartsWith("potted_palm",StringComparison.Ordinal)):null;
                if(palm)foreach(float side in new[]{-1f,1f}){var copy=Object.Instantiate(palm.gameObject,studio,false);copy.SetActive(true);copy.transform.position=Studio+new Vector3(side*(wide/2-.05f),0,.75f);copy.transform.localScale=palm.transform.lossyScale;}
                Lamp(new Vector3(-1.7f,high*1.15f,-2.4f),2.4f,new Color(1f,.93f,.82f),true);Lamp(new Vector3(2.1f,high*.7f,-2.2f),1.0f,new Color(.9f,.93f,1f),false);Lamp(new Vector3(0,high*1.25f,1.1f),1.3f,new Color(1f,.9f,.75f),false);
                camera=new GameObject("Quest photo camera").AddComponent<Camera>();camera.transform.SetParent(studio,false);camera.transform.position=eye;camera.transform.LookAt(Studio+new Vector3(0,high*.47f,0));
                camera.enabled=false;camera.fieldOfView=fov;camera.nearClipPlane=.2f;camera.farClipPlane=far+6;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.3f,.3f,.32f);camera.allowHDR=false;
                Debug.Log("[Native Cabaret] Wardrobe photograph: "+order.Length+" in the studio (costumes "+string.Join(",",order)+", "+left+" on the left, face "+face+"), figures "+tall.ToString("F2")+" m tall"+(palm?", palms from the wing":""));
            }
            static Material Painted(Shader lit,Texture2D texture,Color tint){var m=new Material(lit){mainTexture=texture,color=tint};if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.05f);return m;}
            static GameObject Quad(Transform parent,string name,Vector3 at,Quaternion turn,Vector3 scale,Material material)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Quad);Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localRotation=turn;go.transform.localScale=scale;
                go.GetComponent<Renderer>().sharedMaterial=material;return go;
            }
            void Lamp(Vector3 at,float intensity,Color colour,bool shadows)
            {
                var l=new GameObject("Lamp").AddComponent<Light>();l.transform.SetParent(studio,false);l.transform.localPosition=at;l.type=LightType.Point;l.range=10;l.intensity=intensity;l.color=colour;
                l.shadows=shadows?LightShadows.Soft:LightShadows.None;l.renderMode=LightRenderMode.ForcePixel;
            }
            void Take()
            {
                // Taken smooth-edged (four samples) and read back through a plain copy.
                var rt=new RenderTexture(PicW,PicH,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();var flat=new RenderTexture(PicW,PicH,0,RenderTextureFormat.ARGB32);flat.Create();
                var old=RenderTexture.active;var shot=new Texture2D(PicW,PicH,TextureFormat.RGB24,false);
                try{camera.targetTexture=rt;camera.Render();Graphics.Blit(rt,flat);RenderTexture.active=flat;shot.ReadPixels(new Rect(0,0,PicW,PicH),0,0);shot.Apply(false);raw=shot.GetPixels32();}
                finally{RenderTexture.active=old;camera.targetTexture=null;rt.Release();flat.Release();Object.Destroy(rt);Object.Destroy(flat);Object.Destroy(shot);Clean();}
                // The tones the picture spans, for its exposure: the darkest and the brightest per cent left out.
                var count=new int[256];foreach(var c in raw)count[(c.r*77+c.g*150+c.b*29)>>8]++;
                int total=raw.Length,sum=0,a=0,b=255;for(;a<255;a++){sum+=count[a];if(sum>total*.01f)break;}sum=0;for(;b>0;b--){sum+=count[b];if(sum>total*.006f)break;}
                lo=a/255f;hi=Mathf.Max(lo+.2f,b/255f);
                seed=Seed(key);random=new System.Random(seed);line=Tears(seed);done=new Color32[raw.Length];row=0;
                for(int i=0;i<7;i++){var p=new Vector2((float)random.NextDouble()*PicW,(float)random.NextDouble()*PicH);var d=new Vector2(((float)random.NextDouble()-.5f)*.3f,1).normalized*(80+(float)random.NextDouble()*360);scratches.Add((p,p+d,.1f+(float)random.NextDouble()*.12f));}
            }
            static readonly Color Dark=new Color(.12f,.075f,.045f),Mid=new Color(.54f,.39f,.25f),Light=new Color(.97f,.91f,.77f),Paper=new Color(.93f,.89f,.79f);
            // Printed seventy rows a frame: sepia from the exposure, an old lens's fall-off, grain, foxing, the paper's
            // border, and the white of the paper where it tore.
            void Print()
            {
                int end=Mathf.Min(PicH,row+70);float margin=PicH*.032f;
                for(int y=row;y<end;y++)
                {
                    float v=y/(float)(PicH-1),at=v*Steps;int j=Mathf.Min(Steps-1,(int)at);float tx=Mathf.Lerp(line[j],line[j+1],at-j)*PicW+(Hash(y*7919+3)-.5f)*3f;float fray=1.6f+Hash(y*104729+11)*2.6f;
                    for(int x=0;x<PicW;x++)
                    {
                        int i=y*PicW+x;var c=raw[i];float l=(c.r*.299f+c.g*.587f+c.b*.114f)/255f;
                        float t=Mathf.Clamp01((l-lo)/(hi-lo));t=Mathf.Pow(t,.9f);t=Mathf.Lerp(t,t*t*(3-2*t),.35f);
                        var col=t<.5f?Color.Lerp(Dark,Mid,t*2):Color.Lerp(Mid,Light,(t-.5f)*2);
                        float u=x/(float)(PicW-1)*2-1,w=v*2-1,d=Mathf.Sqrt(u*u*.8f+w*w);col*=1-.5f*Mathf.SmoothStep(.55f,1.3f,d);
                        float fox=Noise(x*.011f,y*.011f,seed);if(fox>.68f)col=Color.Lerp(col,new Color(.62f,.45f,.22f),(fox-.68f)*1.6f);
                        col+=Color.white*((Hash(i*2654435+seed)-.5f)*.06f);
                        float edge=Mathf.Min(Mathf.Min(x,PicW-1-x),Mathf.Min(y,PicH-1-y));
                        if(edge<margin){col=Paper*(.92f+.08f*Hash(i+77))*(1-.12f*(1-edge/margin));}
                        else if(edge<margin+2.2f)col*=.55f;
                        float off=x-tx;if(off>-fray&&off<fray)col=new Color(.96f,.94f,.89f)*(.9f+.1f*Hash(i+5));
                        done[i]=col;
                    }
                }
                row=end;
                if(row>=PicH)foreach(var s in scratches)Scratch(s.a,s.b,s.light);
            }
            void Scratch(Vector2 a,Vector2 b,float light)
            {
                int n=(int)Vector2.Distance(a,b);for(int k=0;k<=n;k++){var p=Vector2.Lerp(a,b,k/(float)Mathf.Max(1,n));int x=(int)p.x,y=(int)p.y;if(x<0||y<0||x>=PicW||y>=PicH)continue;int i=y*PicW+x;var c=(Color)done[i];done[i]=Color.Lerp(c,Paper,light*(.6f+.4f*Hash(k)));}
            }
            void Finish()
            {
                var texture=new Texture2D(PicW,PicH,TextureFormat.RGB24,true){name="Quest photograph "+key,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
                texture.SetPixels32(done);texture.Apply(true,true);owner.owned.Add(texture);
                if(owner.picture){owner.owned.Remove(owner.picture);Object.Destroy(owner.picture);}
                owner.picture=texture;owner.photo.mainTexture=texture;if(owner.photo.HasProperty("_EmissionMap"))owner.photo.SetTexture("_EmissionMap",texture);
                owner.Tear(line);owner.shown=key;owner.Paintings++;owner.job=null;raw=done=null;
                Debug.Log("[Native Cabaret] Wardrobe photograph taken and printed in "+((Time.realtimeSinceStartup-start)*1000).ToString("F0")+" ms ("+key+", tones "+lo.ToString("F2")+".."+hi.ToString("F2")+")");
            }
            void Clean(){if(studio){foreach(var p in people)if(p)Object.Destroy(p.gameObject);Object.Destroy(studio.gameObject);studio=null;}people.Clear();}
            // The backdrop's painted clouds and the studio rug: small pictures made once.
            static Texture2D backdrop,rug;
            static Texture2D Backdrop()
            {
                if(backdrop)return backdrop;const int n=256;var px=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){float f=Noise(x*.02f,y*.02f,5)*.55f+Noise(x*.05f,y*.05f,9)*.3f+Noise(x*.12f,y*.12f,13)*.15f;float light=.45f+.5f*f-.15f*Mathf.Abs(x/(float)n-.5f);px[y*n+x]=new Color(light,light*.98f,light*1.02f);}
                backdrop=new Texture2D(n,n,TextureFormat.RGB24,true){name="Quest photo backdrop",wrapMode=TextureWrapMode.Clamp};backdrop.SetPixels32(px);backdrop.Apply(true,true);return backdrop;
            }
            static Texture2D Rug()
            {
                if(rug)return rug;const int n=256;var px=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){float border=Mathf.Min(Mathf.Min(x,n-1-x),Mathf.Min(y,n-1-y));bool band=border>10&&border<18||((x/16+y/16)%2==0&&border>26);float f=.85f+.15f*Noise(x*.3f,y*.3f,3);var c=band?new Color(.55f,.18f,.12f):new Color(.32f,.09f,.07f);px[y*n+x]=c*f;}
                rug=new Texture2D(n,n,TextureFormat.RGB24,true){name="Quest photo rug",wrapMode=TextureWrapMode.Repeat};rug.SetPixels32(px);rug.Apply(true,true);return rug;
            }
        }
        static float Hash(int i){unchecked{uint h=(uint)i*2654435761u;h^=h>>15;h*=2246822519u;h^=h>>13;return (h&0xFFFF)/65535f;}}
        static float Noise(float x,float y,int seed)
        {
            int xi=Mathf.FloorToInt(x),yi=Mathf.FloorToInt(y);float fx=x-xi,fy=y-yi;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
            float a=Hash(xi*73856093^yi*19349663^seed),b=Hash((xi+1)*73856093^yi*19349663^seed),c=Hash(xi*73856093^(yi+1)*19349663^seed),d=Hash((xi+1)*73856093^(yi+1)*19349663^seed);
            return Mathf.Lerp(Mathf.Lerp(a,b,fx),Mathf.Lerp(c,d,fx),fy);
        }
    }
}
