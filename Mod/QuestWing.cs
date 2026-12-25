using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace StarlightCabaret
{
    // The quest wing as the client sees it: Map/QuestWing.glb (room shells with
    // their lighting baked in Blender, generated dressing models, glass), the
    // same collision boxes the server uses so local prediction meets the same
    // walls, and a few real lights for the things that move.
    //
    // The wing stands far east of the estate. Its shells only have inward faces,
    // so from outside there is nothing to see, and players only ever get there
    // by server teleport.
    internal sealed partial class QuestWing : MonoBehaviour
    {
        internal static QuestWing Instance;
        readonly List<Object> owned=new List<Object>();
        readonly Dictionary<string,(Mesh mesh,Material material)> props=new Dictionary<string,(Mesh,Material)>();
        internal bool Ready{get;private set;}
        void Awake(){Instance=this;}
        GameObject shown;
        internal static bool Contains(Vector3 world)=>world.x>140f;
        void Cull(Camera cam){if(!shown||!cam)return;bool inside=Contains(cam.transform.position)&&!Prison.Contains(cam.transform.position);if(shown.activeSelf!=inside)shown.SetActive(inside);}
        void OnDestroy(){Camera.onPreCull-=Cull;if(Instance==this)Instance=null;foreach(var o in owned)if(o)Destroy(o);owned.Clear();}
        static bool Has(string resource)=>Packed.Has(resource);
        // Start, not construction: the venue root is assembled inactive, and a coroutine needs it live.
        void Start()
        {
            if(!Has("QuestWing.glb")||!Has("QuestWing.json")){Debug.LogWarning("[Native Cabaret] Quest wing assets are not in this build");return;}
            StartCoroutine(Load());
        }
        IEnumerator Load()
        {
            JObject data;float began=Time.realtimeSinceStartup,mark=began,longest=0;
            using(var stream=typeof(QuestWing).Assembly.GetManifestResourceStream("QuestWing.json"))using(var reader=new StreamReader(stream,Encoding.UTF8))data=JObject.Parse(reader.ReadToEnd());
            // Collision first: a team may be teleported in before the pictures are decoded.
            var solid=new GameObject("Quest wing collision");solid.transform.SetParent(transform,false);
            // The yard shares a slab with the strip beneath the gallery. Use the same local
            // bounds as snow packing, even when these colliders load after the hall.
            var snow=new List<(Rect area,float top)>();
            if(data["snow"] is JArray fields)foreach(var field in fields)
                snow.Add((Rect.MinMaxRect((float)field["min"][0],(float)field["min"][1],(float)field["max"][0],(float)field["max"][1]),(float)field["top"]));
            if(snow.Count>0)SnowYard(snow[0].area,snow[0].top);
            // The sheet's floor continues beneath the wooden launch deck. Both boxes
            // span the near edge of the ice and load independently of CabaretGround.Install.
            var rinks=new List<(Rect area,float low,float high)>();
            if(data["ice"] is JArray sheets)foreach(var sheet in sheets)
            {
                var outline=sheet["outline"];
                var area=Rect.MinMaxRect(outline.Min(v=>(float)v[0]),outline.Min(v=>(float)v[1]),
                                        outline.Max(v=>(float)v[0]),outline.Max(v=>(float)v[1]));
                rinks.Add((area,(float)sheet["level"][0],(float)sheet["level"][1]));
            }
            foreach(var c in data["colliders"])
            {
                var o=new GameObject("Wing box");o.transform.SetParent(solid.transform,false);o.transform.localPosition=V(c["center"]);o.transform.localRotation=Quaternion.Euler(0,(float)c["yaw"],0);
                var box=o.AddComponent<BoxCollider>();box.size=V(c["size"]);
                var centre=o.transform.localPosition;
                var middle=new Vector2(centre.x,centre.z);
                float top=centre.y+box.size.y*.5f;
                foreach(var field in snow)
                    if(Mathf.Abs(top-field.top)<.01f && field.area.Contains(middle))
                        CabaretGround.Mark(box,transform,Materials.Type.Snow,snowArea:field.area);
                foreach(var rink in rinks)
                {
                    if(top<rink.low || top>rink.high || box.size.x<rink.area.width-.01f || Mathf.Abs(centre.x-rink.area.center.x)>.01f)continue;
                    if(rink.area.Contains(middle))CabaretGround.Mark(box,transform,Materials.Type.Ice);
                    else if(Mathf.Abs(centre.z+box.size.z*.5f-rink.area.yMin)<.01f)CabaretGround.Mark(box,transform,Materials.Type.Wood);
                }
            }
            var lamps=new GameObject("Quest wing lamps");lamps.transform.SetParent(transform,false);
            foreach(var l in data["lights"])
            {
                if((bool?)l["bake"]==true)continue; // 2.25: lights only the bake (picture lamps, a window, string lights)
                var o=new GameObject("Wing lamp");o.transform.SetParent(lamps.transform,false);o.transform.localPosition=V(l["position"]);
                var lamp=o.AddComponent<Light>();lamp.type=LightType.Point;var c=(JArray)l["color"];lamp.color=new Color((float)c[0],(float)c[1],(float)c[2]);
                lamp.intensity=1.15f*(float)l["power"];lamp.range=9f;lamp.shadows=LightShadows.None;
            }
            longest=Mathf.Max(longest,Time.realtimeSinceStartup-mark);yield return null;mark=Time.realtimeSinceStartup;
            var visual=new GameObject("Quest wing");visual.transform.SetParent(transform,false);int built=0;
            var detail = new RoomDetail(owned);
            foreach (var room in detail.Build(transform, visual.transform))
            {
                if (Time.realtimeSinceStartup-mark < .004f) continue;
                longest=Mathf.Max(longest,Time.realtimeSinceStartup-mark);
                yield return null;
                mark=Time.realtimeSinceStartup;
            }
            // Rooms baked dark: the game's ambient light would leave their furniture standing out pale, so it is dimmed there
            // (a lantern carried past still lights it, which is the point of such a room).
            var dim=new List<(Vector2 min,Vector2 max,float albedo)>();var dimmed=new Dictionary<(Material,float),Material>();
            if(data["dim"] is JArray zones)foreach(var z in zones)dim.Add((new Vector2((float)z["min"][0],(float)z["min"][1]),new Vector2((float)z["max"][0],(float)z["max"][1]),(float)z["albedo"]));
            // The wing was built in two goes, each baked into its own file; the second is only in builds that have its rooms.
            // 2.25: the mail, workshop, scale and counterweight rooms are gone; their pieces in the first file are left out by name
            // (wing.json `retired`), and «Почтовая суматоха» and «Живые весы» are the third file.
            var retired=new HashSet<string>((data["retired"] as JArray)?.Select(n=>(string)n)??Enumerable.Empty<string>());
            foreach(var file in new[]{"QuestWing.glb","QuestWing2.glb","QuestWing3.glb"})
            {
            if(!Has(file))continue;
            StaticGltf source;
            try{source=new StaticGltf(file);}
            catch(Exception e){Debug.LogWarning("[Native Cabaret] Quest wing model "+file+" unavailable: "+e.Message);continue;}
            longest=Mathf.Max(longest,Time.realtimeSinceStartup-mark);Debug.Log("[Native Cabaret] "+file+" read in "+((Time.realtimeSinceStartup-mark)*1000).ToString("F0")+" ms");yield return null;mark=Time.realtimeSinceStartup;
            var doc=source.Document;var meshes=new Dictionary<int,Mesh>();var materials=new Dictionary<int,Material>();
            var nodes=(JArray)doc["nodes"];
            // (2.34.32) the pictures of exactly the materials the loop below uses, made ready on workers in its order
            foreach(var index in (JArray)doc["scenes"][(int?)doc["scene"]??0]["nodes"])
            {
                var node=(JObject)nodes[(int)index];if(node["mesh"]==null)continue;string name=(string)node["name"]??"";
                if(file=="QuestWing.glb"&&(retired.Contains(name)||name=="valve_stand"||name.StartsWith("valve_stand.",StringComparison.Ordinal)))continue;
                int used=(int?)doc["meshes"][(int)node["mesh"]]["primitives"][0]["material"]??-1;if(used<0)continue;
                var def=doc["materials"][used];var colour=def["pbrMetallicRoughness"]?["baseColorTexture"];
                if(colour!=null&&(string)def["name"]!="Glass")WorkerTexture.Start("wing",source,doc["images"][(int)doc["textures"][(int)colour["index"]]["source"]],(w,h)=>true);
            }
            foreach(var index in (JArray)doc["scenes"][(int?)doc["scene"]??0]["nodes"])
            {
                var node=(JObject)nodes[(int)index];if(node["mesh"]==null)continue;
                int mi=(int)node["mesh"];string name=(string)node["name"]??"";
                // QuestBoiler fits live gauges and handwheels to the server's four press points.
                if(file=="QuestWing.glb"&&(retired.Contains(name)||name=="valve_stand"||name.StartsWith("valve_stand.",StringComparison.Ordinal)))continue;
                if(!meshes.TryGetValue(mi,out var mesh)){
                    mesh=new Mesh();owned.Add(mesh);source.FillMesh(mesh,mi,false);
                    if(name=="Room.scales_fit")detail.FitRack(mesh);
                    mesh.RecalculateBounds();mesh.UploadMeshData(false);meshes[mi]=mesh;
                }
                int material=(int?)doc["meshes"][mi]["primitives"][0]["material"]??-1;
                if(!materials.TryGetValue(material,out var finish)){
                    // (2.34.32) its picture made ready on a worker (WorkerTexture): waited for here without holding a frame
                    var wanted=material>=0?doc["materials"][material]?["pbrMetallicRoughness"]?["baseColorTexture"]:null;
                    if(wanted!=null){var pending=WorkerTexture.Pending(source,doc["images"][(int)doc["textures"][(int)wanted["index"]]["source"]],"wing");
                        if(pending!=null){while(!pending.IsCompleted)yield return pending;mark=Time.realtimeSinceStartup;}}
                    // Decoding a picture and compressing it are each a visible fraction of a frame: one per frame, never both.
                    finish=Finish(source,material,out var picture);materials[material]=finish;longest=Mathf.Max(longest,Time.realtimeSinceStartup-mark);yield return null;mark=Time.realtimeSinceStartup;
                    if(picture&&picture.isReadable)
                    {
                        // Twelve room atlases uncompressed would be a quarter of a gigabyte of video memory.
                        try{picture.Compress(false);}catch(Exception){}
                        picture.Apply(true,true);longest=Mathf.Max(longest,Time.realtimeSinceStartup-mark);yield return null;mark=Time.realtimeSinceStartup;
                    }
                }
                if(name.StartsWith("Prop.",StringComparison.Ordinal)){props[name.Substring(5).Split('.')[0]]=(mesh,finish);continue;}
                var go=new GameObject(name);go.transform.SetParent(visual.transform,false);
                // glTF is right-handed; the loader mirrors z, so node transforms are mirrored the same way.
                var t=node["translation"] as JArray;var r=node["rotation"] as JArray;var s=node["scale"] as JArray;
                if(t!=null)go.transform.localPosition=new Vector3((float)t[0],(float)t[1],-(float)t[2]);
                if(r!=null)go.transform.localRotation=new Quaternion(-(float)r[0],-(float)r[1],(float)r[2],(float)r[3]);
                if(s!=null)go.transform.localScale=new Vector3((float)s[0],(float)s[1],(float)s[2]);
                detail.Fit(go.transform);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=finish;
                bool baked=finish.name.StartsWith("Baked.",StringComparison.Ordinal);
                if(!baked&&finish.name!="Glass")YardDressing(renderer.bounds);
                if(!baked&&finish.name!="Glass")foreach(var zone in dim)
                {
                    var at=go.transform.localPosition;if(at.x<zone.min.x||at.x>zone.max.x||at.z<zone.min.y||at.z>zone.max.y)continue;
                    if(!dimmed.TryGetValue((finish,zone.albedo),out var dark)){dark=new Material(finish){name=finish.name};if(dark.HasProperty("_Color"))dark.SetColor("_Color",new Color(zone.albedo,zone.albedo,zone.albedo,1));owned.Add(dark);dimmed[(finish,zone.albedo)]=dark;}
                    renderer.sharedMaterial=dark;break;
                }
                // Inward-facing shells would let the moon through from behind: make them block it both ways.
                renderer.shadowCastingMode=baked?ShadowCastingMode.TwoSided:finish.name=="Glass"?ShadowCastingMode.Off:ShadowCastingMode.On;
                renderer.receiveShadows=!baked;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                if(file=="QuestWing.glb" && (name=="bell_frame" || name.StartsWith("bell_frame.",StringComparison.Ordinal)))
                    HangBell(go.transform,renderer);
                if(++built%6==0){longest=Mathf.Max(longest,Time.realtimeSinceStartup-mark);yield return null;mark=Time.realtimeSinceStartup;}
            }
            }
            Ready=true;
            // 2.25: the wing lies 150-290 m east of the estate, inside the hall camera's far plane: draw its rooms only for a
            // camera inside the wing (a player there, the operator's broadcast of a room), never for the hall.
            shown=visual;Camera.onPreCull+=Cull;
            WorkerTexture.Forget();
            Debug.Log("[Native Cabaret] Quest wing ready: "+built+" objects, "+props.Count+" prop models in "+(Time.realtimeSinceStartup-began).ToString("F1")+" s, longest step "+(longest*1000).ToString("F0")+" ms");
        }
        Material Finish(StaticGltf source,int index,out Texture2D picture)
        {
            var doc=source.Document;var def=index>=0?doc["materials"][index]:null;string name=(string)def?["name"]??"Wing";
            bool baked=name.StartsWith("Baked.",StringComparison.Ordinal),glass=name=="Glass";
            Material mat;picture=null;
            // The game ships no unlit texture shader. A baked shell is the lit shader glowing with its
            // own picture: emission carries the baked light, and a dim copy as albedo lets a torch
            // or a room lamp still brighten the wall it points at.
            if(baked)
            {
                mat=new Material(WardrobeModels.LitShader());
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",0);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",0);if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",0);
                if(mat.HasProperty("_SpecularHighlights")){mat.SetFloat("_SpecularHighlights",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
                if(mat.HasProperty("_GlossyReflections")){mat.SetFloat("_GlossyReflections",0);mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");}
                if(mat.HasProperty("_EnvironmentReflections")){mat.SetFloat("_EnvironmentReflections",0);mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");}
            }
            // Each divider is a closed slab. Both its near and far faces blend.
            else if(glass){mat=new Material(Shader.Find("Sprites/Default"));mat.color=new Color(.62f,.82f,.9f,.075f);}
            else{mat=new Material(WardrobeModels.LitShader()){enableInstancing=true};if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.32f);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.32f);if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",.05f);}
            mat.name=name;owned.Add(mat);
            var texture=def?["pbrMetallicRoughness"]?["baseColorTexture"];
            if(texture!=null&&!glass)
            {
                var image=doc["images"][(int)doc["textures"][(int)texture["index"]]["source"]];
                var tex=new Texture2D(2,2,TextureFormat.RGB24,true){name=name+" colour",filterMode=FilterMode.Trilinear,anisoLevel=baked?4:2,wrapMode=TextureWrapMode.Clamp};owned.Add(tex);
                if(WorkerTexture.Load(tex,source,image,"wing",true)||HallPictures.Load(tex,source.ImageBytes(image),false))
                {
                    picture=tex;
                    if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",tex);if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
                }
                var albedo=baked?new Color(.45f,.45f,.45f,1):Color.white;
                if(mat.HasProperty("_Color"))mat.SetColor("_Color",albedo);if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",albedo);
                if(baked&&mat.HasProperty("_EmissionMap")){mat.SetTexture("_EmissionMap",tex);mat.SetColor("_EmissionColor",Color.white);mat.EnableKeyword("_EMISSION");mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}
            }
            else if(!glass&&def?["pbrMetallicRoughness"]?["baseColorFactor"] is JArray f&&mat.HasProperty("_Color"))mat.SetColor("_Color",new Color((float)f[0],(float)f[1],(float)f[2],1));
            return mat;
        }
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        /// A generated model for a prop kind, turned and stretched to fill a box of `size`; null when this build has none.
        internal GameObject PropModel(string asset,Vector3 size,Transform parent,Color tint)
        {
            if(!props.TryGetValue(asset,out var model))return null;
            var bounds=model.mesh.bounds;var extent=bounds.size;if(extent.x<1e-4f||extent.y<1e-4f||extent.z<1e-4f)return null;
            // Generated models come in any orientation. Choose the quarter turns that make the
            // model's proportions closest to the collision shape's before stretching it to fit.
            Quaternion best=Quaternion.identity;float bestError=float.MaxValue;Vector3 bestExtent=extent;
            foreach(var turn in new[]{Quaternion.identity,Quaternion.Euler(90,0,0),Quaternion.Euler(0,0,90),Quaternion.Euler(0,90,0),Quaternion.Euler(90,90,0),Quaternion.Euler(0,90,90)})
            {
                var a=turn*extent;a=new Vector3(Mathf.Abs(a.x),Mathf.Abs(a.y),Mathf.Abs(a.z));
                var ratio=new Vector3(size.x/a.x,size.y/a.y,size.z/a.z);float mean=(ratio.x+ratio.y+ratio.z)/3;
                float error=Mathf.Abs(Mathf.Log(ratio.x/mean))+Mathf.Abs(Mathf.Log(ratio.y/mean))+Mathf.Abs(Mathf.Log(ratio.z/mean));
                if(error<bestError-1e-4f){bestError=error;best=turn;bestExtent=a;}
            }
            var fit=new GameObject("Fit");fit.transform.SetParent(parent,false);fit.transform.localScale=new Vector3(size.x/bestExtent.x,size.y/bestExtent.y,size.z/bestExtent.z);
            var go=new GameObject("Model "+asset);go.transform.SetParent(fit.transform,false);go.transform.localRotation=best;go.transform.localPosition=-(best*bounds.center);
            go.AddComponent<MeshFilter>().sharedMesh=model.mesh;var renderer=go.AddComponent<MeshRenderer>();
            if(tint==Color.white)renderer.sharedMaterial=model.material;
            else{var mat=new Material(model.material){name=model.material.name+" tinted"};if(mat.HasProperty("_Color"))mat.SetColor("_Color",tint);owned.Add(mat);renderer.sharedMaterial=mat;}
            renderer.shadowCastingMode=ShadowCastingMode.On;
            return fit;
        }
    }
}
