using System.Collections.Generic;
using System.Text;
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
                    var rig=id==CabaretNetwork.Actor?LocalRig(me):NativeCabaretClient.FindGuest(id);
                    MarkGuest(id,(string)player["name"],rig);
                }
            }else if(CabaretNetwork.Online){
                foreach(var player in CabaretNetwork.Players){
                    var avatar=player.IsLocal?me:SemiFunc.PlayerAvatarGetFromPhotonPlayer(player);
                    MarkGuest(player.ActorNumber,player.NickName,LocalRig(avatar));
                }
            }else if(me){
                MarkGuest(1,Photon.Pun.PhotonNetwork.NickName,LocalRig(me));
            }
        }

        static Transform LocalRig(PlayerAvatar avatar)
        {
            var visual=avatar?avatar.playerAvatarVisuals:null;
            return visual && visual.animBotRoot?visual.animBotRoot.transform:null;
        }

        // Project each visible costume's highest point, not a fixed height
        // over the floor. Crouches, crowns and antlers all change the anchor.
        void MarkGuest(int actor,string name,Transform rig)
        {
            if(!rig || !rig.gameObject.activeInHierarchy)return;
            var pos=transform.InverseTransformPoint(rig.position);
            if(Mathf.Abs(pos.x)>1.65f || pos.z< -1.16f || pos.z>.95f || pos.y< -.5f || pos.y>2.35f)return;
            rig.GetComponentsInChildren(false,costume);
            float top=0;
            foreach(var r in costume){
                if(!r.enabled || r.forceRenderingOff || !(r is MeshRenderer || r is SkinnedMeshRenderer)
                    || r.GetComponent<TMP_Text>())continue;
                var b=r.bounds;
                if(b.size.sqrMagnitude<.00001f || b.size.sqrMagnitude>10)continue;
                // The booth's camera looks down slightly. The top rear corner
                // of the world bounds projects highest in the print.
                var p=lens.WorldToViewportPoint(new Vector3(b.center.x,b.max.y,b.min.z));
                if(p.z>lens.nearClipPlane && p.z<lens.farClipPlane)top=Mathf.Max(top,p.y);
            }
            costume.Clear();
            if(top<=0)return;
            var text=new StringBuilder();
            foreach(char c in name??""){
                if(char.IsControl(c) || (c>='\u202a' && c<='\u202e') || (c>='\u2066' && c<='\u2069'))continue;
                text.Append(c);
                if(text.Length>=64 && !char.IsHighSurrogate(c))break;
            }
            string display=text.ToString().Trim();
            guests.Add(new Guest{
                actor=actor,name=display.Length==0?"#"+actor:display,
                x=Mathf.Clamp(Mathf.RoundToInt(Width*lens.WorldToViewportPoint(rig.position).x),0,Width-1),
                top=Mathf.Clamp(Mathf.RoundToInt(Height*(1-top)),0,Height-1)
            });
        }

        // The camera draws these only during the final exposure. The live game
        // camera and the clean copy for hosts who hide names never see them.
        void MakeNames(GameObject root)
        {
            guests.Clear();heads.Clear();
            GatherGuests();
            if(guests.Count==0)return;
            guests.Sort((a,b)=>a.x.CompareTo(b.x));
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
                var rect=new Rect(Mathf.Clamp(guest.x-w*.5f,10,Width-w-10),Mathf.Max(10,guest.top-94),w,68);
                // Stagger only intersecting labels for guests posing close together.
                foreach(var other in used){
                    if(rect.Overlaps(other))rect.y=other.y>=88?other.y-78:other.yMax+10;
                }
                used.Add(rect);
                var centre=new Vector3(rect.center.x-Width*.5f,Height*.5f-rect.center.y,0);
                go.transform.localPosition=centre;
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

        void OnDestroy(){if(nameplate)Destroy(nameplate);}
    }
}
