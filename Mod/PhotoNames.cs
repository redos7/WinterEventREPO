using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class PhotoBooth
    {
        const int Width=1600,Height=1200;
        struct Guest
        {
            internal int actor,x,top;
            internal string name;
            internal Titles.Title title;
        }
        readonly List<Guest> guests=new List<Guest>();
        readonly List<Renderer> costume=new List<Renderer>();
        readonly JArray heads=new JArray();
        Texture2D clean;
        Material nameplate;
        readonly List<Mesh> plates=new List<Mesh>();

        void GatherGuests()
        {
            var me=PlayerAvatar.instance;
            if(NativeCabaretClient.Active){
                if(!(NativeCabaretClient.World?["players"] is JArray players))return;
                foreach(var player in players){
                    int id=(int)player["actor"];
                    if(PartyGame.Concealed(id))continue;
                    bool local=id==CabaretNetwork.Actor;
                    var rig=local?LocalRig(me):NativeCabaretClient.FindGuest(id);
                    MarkGuest(id,(string)player["name"],rig,local);
                }
            }else if(CabaretNetwork.Online){
                foreach(var player in CabaretNetwork.Players){
                    var avatar=player.IsLocal?me:SemiFunc.PlayerAvatarGetFromPhotonPlayer(player);
                    MarkGuest(player.ActorNumber,player.NickName,LocalRig(avatar),player.IsLocal);
                }
            }else if(me){
                MarkGuest(1,Photon.Pun.PhotonNetwork.NickName,LocalRig(me),true);
            }
        }

        static Transform LocalRig(PlayerAvatar avatar)
        {
            var visual=avatar?avatar.playerAvatarVisuals:null;
            return visual && visual.animBotRoot?visual.animBotRoot.transform:null;
        }

        // The print's pixels: x from the left, y from the top.
        Matrix4x4 toCamera,toClip;
        Vector2 Pixel(Vector3 world,out bool inDepth)
        {
            var c=toCamera.MultiplyPoint3x4(world);
            inDepth=-c.z>=lens.nearClipPlane && -c.z<=lens.farClipPlane;
            var v=toClip.MultiplyPoint(c);
            return new Vector2((v.x+1)*.5f*Width,(1-v.y)*.5f*Height);
        }

        static readonly Vector3[] Corners=new Vector3[8];
        readonly List<Renderer> parts=new List<Renderer>();

        // The bounds of a part as the lens sees them: never below the part's
        // real top, so a floor for the silhouette and a fallback without it.
        void Bounds(Renderer r,ref Rect box)
        {
            var b=r.bounds;
            for(int i=0;i<8;i++)Corners[i]=new Vector3((i&1)!=0?b.max.x:b.min.x,(i&2)!=0?b.max.y:b.min.y,(i&4)!=0?b.max.z:b.min.z);
            foreach(var c in Corners){
                var p=Pixel(c,out bool depth);
                if(!depth)continue;
                box=box.width<0?new Rect(p,Vector2.zero):Rect.MinMaxRect(Mathf.Min(box.xMin,p.x),Mathf.Min(box.yMin,p.y),Mathf.Max(box.xMax,p.x),Mathf.Max(box.yMax,p.y));
            }
        }

        // The guest's own parts drawn flat through the lens at half the print's
        // size: skinned poses, hats, hair and crouches exactly as photographed.
        // Their meshes are not readable on the CPU, so the GPU draws the outline.
        const int MaskW=Width/2,MaskH=Height/2;
        Material ink;
        CommandBuffer outline;
        Texture2D mask;
        Color32[] maskPixels;
        RenderTexture scene;
        bool Silhouette(bool occluded,out float top,out float left,out float right)
        {
            top=left=right=0;
            if(occluded && !scene)return false;
            if(!ink){
                var shader=Shader.Find("Hidden/Internal-Colored");
                if(!shader)return false;
                ink=new Material(shader){name="Portrait silhouette",hideFlags=HideFlags.HideAndDontSave};
                ink.SetColor("_Color",Color.white);
                ink.SetInt("_SrcBlend",(int)BlendMode.One);ink.SetInt("_DstBlend",(int)BlendMode.Zero);
                ink.SetInt("_Cull",(int)CullMode.Off);ink.SetInt("_ZWrite",0);
            }
            // Against the photographed scene's depth, only what the print shows
            // counts: a hat tip behind the curtain or a guest behind another
            // does not. Pulled 3 cm towards the lens to pass its own surface.
            ink.SetInt("_ZTest",(int)(occluded?CompareFunction.LessEqual:CompareFunction.Always));
            var target=RenderTexture.GetTemporary(MaskW,MaskH,0,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;
            try{
                outline??=new CommandBuffer{name="Portrait silhouettes"};
                outline.Clear();
                if(occluded)outline.SetRenderTarget((RenderTargetIdentifier)target,(RenderTargetIdentifier)scene.depthBuffer);
                else outline.SetRenderTarget(target);
                outline.ClearRenderTarget(false,true,Color.clear);
                outline.SetViewProjectionMatrices(Matrix4x4.Translate(new Vector3(0,0,occluded?.03f:0))*lens.worldToCameraMatrix,lens.projectionMatrix);
                foreach(var r in parts){
                    var mesh=r is SkinnedMeshRenderer skin?skin.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;
                    if(!mesh)continue;
                    for(int i=0;i<mesh.subMeshCount;i++)outline.DrawRenderer(r,ink,i,0);
                }
                Graphics.ExecuteCommandBuffer(outline);
                mask??=new Texture2D(MaskW,MaskH,TextureFormat.RGBA32,false){name="Portrait silhouette"};
                RenderTexture.active=target;
                mask.ReadPixels(new Rect(0,0,MaskW,MaskH),0,0,false);
                mask.Apply(false);
                maskPixels=mask.GetPixels32();
            }finally{
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
            }
            // Texture rows run bottom to top. Find the highest drawn row, then
            // the width of the crown a hand's breadth below it.
            int row=-1;
            for(int y=MaskH-1;y>=0 && row<0;y--)
                for(int x=0;x<MaskW;x++)if(maskPixels[y*MaskW+x].a>8){row=y;break;}
            if(row<0)return false;
            int lo=MaskW,hi=-1;
            for(int y=row;y>=Mathf.Max(0,row-55);y--)
                for(int x=0;x<MaskW;x++)if(maskPixels[y*MaskW+x].a>8){lo=Mathf.Min(lo,x);hi=Mathf.Max(hi,x);}
            top=(MaskH-1-row)*2f;left=lo*2f;right=hi*2f+1;
            return true;
        }

        // Label each guest whose costume shows anywhere in the print, centred
        // over the topmost part of them the lens draws (hat, hair or head).
        void MarkGuest(int actor,string name,Transform rig,bool local)
        {
            if(!rig || !rig.gameObject.activeInHierarchy)return;
            var pos=transform.InverseTransformPoint(rig.position);
            // Anyone between the booth's walls, a step out of the front included.
            if(Mathf.Abs(pos.x)>2.3f || pos.z< -1.7f || pos.z>1.9f || pos.y< -1f || pos.y>3.2f)return;
            toCamera=lens.worldToCameraMatrix;toClip=lens.projectionMatrix;
            int cull=lens.cullingMask;
            rig.GetComponentsInChildren(false,costume);
            parts.Clear();
            var box=new Rect(0,0,-1,-1);
            foreach(var r in costume){
                if(!r.enabled || r.forceRenderingOff || !(r is MeshRenderer || r is SkinnedMeshRenderer)
                    || (cull & 1<<r.gameObject.layer)==0 || r.GetComponent<TMP_Text>())continue;
                // The local first-person body is shadows-only until Expose reveals it.
                if(!local && r.shadowCastingMode==ShadowCastingMode.ShadowsOnly)continue;
                var size=r.bounds.size.sqrMagnitude;
                if(size<.00001f || size>12)continue;
                parts.Add(r);
                Bounds(r,ref box);
            }
            costume.Clear();
            var frame=new Rect(0,0,Width,Height);
            if(parts.Count==0 || box.width<0 || !box.Overlaps(frame)){parts.Clear();return;}
            float top,left,right;string how;
            int drawn;
            try{
                drawn=Silhouette(true,out top,out left,out right)?1:0;
                // Hidden by the set or by others where the plain outline shows: not in the picture.
                if(drawn==0 && scene && Silhouette(false,out _,out _,out _)){
                    Debug.Log("[Starlight Cabaret] Portrait guest "+actor+" hidden");
                    return;
                }
                if(drawn==0 && !scene)drawn=Silhouette(false,out top,out left,out right)?1:0;
            }
            catch(System.Exception e){drawn=-1;top=left=right=0;Debug.LogWarning("[Starlight Cabaret] Portrait silhouette failed: "+e.Message);}
            parts.Clear();
            // The outline can never rise above the bounds of what it draws.
            if(drawn==1 && top>=Mathf.Max(0,box.yMin)-4 && right>=box.xMin-4 && left<=box.xMax+4)how="outline";
            else{
                // Nothing drawn though the bounds reach in: out of frame, unless
                // the middle of the bounds is in the picture.
                var core=Rect.MinMaxRect(box.xMin+box.width*.3f,box.yMin+box.height*.3f,box.xMax-box.width*.3f,box.yMax-box.height*.3f);
                if(drawn==0 && !core.Overlaps(frame))return;
                top=Mathf.Max(0,box.yMin);left=Mathf.Max(0,box.xMin);right=Mathf.Min(Width-1,box.xMax);how="bounds";
            }
            guests.Add(new Guest{
                actor=actor,name=PlayerList.DisplayName(actor,name),title=Titles.Of(actor),
                x=Mathf.Clamp(Mathf.RoundToInt((left+right)*.5f),0,Width-1),
                top=Mathf.Clamp(Mathf.RoundToInt(top),0,Height-1)
            });
            var g=guests[guests.Count-1];
            Debug.Log("[Starlight Cabaret] Portrait head "+actor+" at "+g.x+","+g.top+" by "+how+" (bounds top "+Mathf.RoundToInt(box.yMin)+")");
        }

        // The camera draws these only during the final exposure. The live game
        // camera and the clean copy for hosts who hide names never see them.
        void MakeNames(GameObject root)
        {
            guests.Clear();heads.Clear();
            // The scene's depth at the outline size, taken with the same exposure.
            scene=RenderTexture.GetTemporary(MaskW,MaskH,24,RenderTextureFormat.ARGB32);
            try{Expose(scene);}
            catch(System.Exception e){Debug.LogWarning("[Starlight Cabaret] Portrait depth failed: "+e.Message);RenderTexture.ReleaseTemporary(scene);scene=null;}
            try{GatherGuests();}
            finally{if(scene)RenderTexture.ReleaseTemporary(scene);scene=null;}
            if(guests.Count==0)return;
            guests.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.actor.CompareTo(b.actor));
            // The roster mark tells the world these are everyone in the print.
            heads.Add(new JArray(0,0,0));
            root.transform.SetParent(lens.transform,false);
            root.transform.localPosition=Vector3.forward*(lens.nearClipPlane+.027f);
            root.transform.localScale=Vector3.one*(2*lens.orthographicSize/Height);
            var used=new List<Rect>();
            var face=FestiveLettering.Face(Treatment.Enamel);
            foreach(var guest in guests){
                if(heads.Count<12)heads.Add(new JArray(guest.actor,guest.x,guest.top));
                var go=new GameObject("Name",typeof(RectTransform));
                go.transform.SetParent(root.transform,false);
                var text=go.AddComponent<TextMeshPro>();
                if(face)text.font=face;
                text.richText=false;text.parseCtrlCharacters=false;
                text.alignment=TextAlignmentOptions.Center;
                text.textWrappingMode=TextWrappingModes.NoWrap;
                text.overflowMode=TextOverflowModes.Ellipsis;
                text.color=new Color32(255,245,211,255);
                text.rectTransform.sizeDelta=new Vector2(318,62);
                text.enableAutoSizing=true;text.fontSizeMin=245;text.fontSizeMax=495;
                text.text=guest.name;
                text.ForceMeshUpdate();
                float w=Mathf.Clamp(text.textBounds.size.x+52,100,368);
                // The host's title under the name on the same plate: the name gives it a third of the height, no width.
                TextMeshPro below=null;
                if(guest.title!=null){
                    text.rectTransform.sizeDelta=new Vector2(318,40);text.fontSizeMin=200;text.fontSizeMax=340;text.ForceMeshUpdate();
                    below=Instantiate(go,root.transform,false).GetComponent<TextMeshPro>();below.name="Title";
                    below.rectTransform.sizeDelta=new Vector2(330,24);below.fontSizeMin=150;below.fontSizeMax=215;
                    below.color=guest.title.Tint;below.text=guest.title.Text;below.ForceMeshUpdate();
                    w=Mathf.Clamp(Mathf.Max(text.textBounds.size.x,below.textBounds.size.x)+44,100,368);
                }
                var rect=PortraitLabels.Place(guest.x,guest.top,w,used);
                used.Add(rect);
                var centre=new Vector3(rect.center.x-Width*.5f,Height*.5f-rect.center.y,0);
                go.transform.localPosition=below?centre+Vector3.up*10:centre;
                if(below)below.transform.localPosition=centre+Vector3.down*18;
                Plate(root.transform,centre,w,Mathf.Clamp(guest.x-rect.center.x,-w*.5f+18,w*.5f-18));
            }
        }

        void Plate(Transform parent,Vector3 centre,float width,float pointer)
        {
            if(!nameplate)nameplate=new Material(Shader.Find("Sprites/Default")){name="Portrait lettering ground",renderQueue=2950};
            var vertices=new List<Vector3>();var colours=new List<Color32>();var triangles=new List<int>();
            void Add(float x,float y,Color32 tint){vertices.Add(new Vector3(x,y,2));colours.Add(tint);}
            void Layer(float half,float high,Color32 tint){
                int k=vertices.Count;
                Add(0,0,tint);
                for(int i=0;i<24;i++){
                    float angle=(i/6+(i%6)/5f)*Mathf.PI*.5f;
                    Add((i<6 || i>=18?1:-1)*(half-16)+16*Mathf.Cos(angle),
                        (i<12?1:-1)*(high-16)+16*Mathf.Sin(angle),tint);
                    triangles.Add(k);triangles.Add(k+1+i);triangles.Add(k+1+(i+1)%24);
                }
            }
            var gold=new Color32(244,203,114,255);
            Add(pointer-11,-33,gold);Add(pointer+11,-33,gold);Add(pointer,-45,gold);
            triangles.AddRange(new[]{0,1,2});
            Layer(width*.5f,34,gold);Layer(width*.5f-2,32,new Color32(14,25,50,245));
            var mesh=new Mesh{name="Gilt nickname plate"};plates.Add(mesh);
            mesh.SetVertices(vertices);mesh.SetColors(colours);mesh.SetTriangles(triangles,0);
            var go=new GameObject("Nameplate");go.transform.SetParent(parent,false);go.transform.localPosition=centre;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=nameplate;r.shadowCastingMode=ShadowCastingMode.Off;
        }

        void OnDestroy(){if(nameplate)Destroy(nameplate);if(ink)Destroy(ink);if(mask)Destroy(mask);outline?.Release();}
    }

    // One layout for the print, the landing (ServerHost/web site.js
    // placeLabel) and anything else drawing caption.heads: a 68 px plate
    // whose pointer ends just over the head; a clash moves the later plate
    // aside a little or up a row, whichever moves it least.
    internal static class PortraitLabels
    {
        internal const float Plate=68, Lift=90, Row=78, Gap=6, Margin=10, Width=1600, Height=1200;
        internal static Rect Place(float x,float top,float w,List<Rect> used)
        {
            float y0=Mathf.Max(Margin,top-Lift);
            float left0=Mathf.Clamp(x-w*.5f,Margin,Width-Margin-w);
            var best=new Rect(left0,y0,w,Plate);float cost=float.MaxValue;
            bool Clear(Rect r){
                foreach(var o in used)
                    if(r.xMin<o.xMax+Gap && o.xMin<r.xMax+Gap && r.yMin<o.yMax+Gap && o.yMin<r.yMax+Gap)return false;
                return true;
            }
            void Try(float left,float y){
                if(left<Margin-.01f || left+w>Width-Margin+.01f || y<Margin-.01f || y+Plate>Height-Margin+.01f)return;
                // The pointer must still reach the head from a plate moved aside.
                if(left!=left0 && (x<left+18 || x>left+w-18))return;
                var r=new Rect(left,y,w,Plate);
                // Rising clears the head; dropping covers it, so it costs more.
                float c=Mathf.Abs(left-left0)+(y<=y0?2:5)*Mathf.Abs(y-y0);
                if(c<cost && Clear(r)){cost=c;best=r;}
            }
            for(int k=0;k<=8;k++){
                foreach(float y in k==0?new[]{y0}:new[]{y0-k*Row,y0+k*Row}){
                    Try(left0,y);
                    foreach(var o in used){Try(o.xMax+Gap,y);Try(o.xMin-Gap-w,y);}
                }
            }
            return best;
        }
    }
}
