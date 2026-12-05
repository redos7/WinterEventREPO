using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using UnityEngine.UI;
namespace StarlightCabaret
{
    // A bounded pool, driven exclusively by authoritative event ids and world ticks.
    internal sealed class FestiveShop : MonoBehaviour
    {
        internal static readonly string[] Names={"Хлопушка","Бенгальский огонь","Снежное конфетти"};
        internal static readonly int[] Prices={1,2,1};
        sealed class Slot {internal GameObject Root,Prop;internal ParticleSystem Fx;internal AudioSource Sound;internal ulong Id,Until;internal int Actor,Kind;}
        readonly Slot[] slots=new Slot[24];
        readonly HashSet<ulong> seen=new HashSet<ulong>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        AudioClip pop,spark;Material particle,metal,red,ice;VenueModel hall;bool active;float nextKey;
        static Texture2D[] icons;
        GameObject hudRoot;TextMeshProUGUI hud;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        internal static int Count(int kind){var b=NativeCabaretClient.Festive?["bags"]?.FirstOrDefault(x=>(int)x["actor"]==CabaretNetwork.Actor);return (int?)b?["counts"]?[kind]??0;}
        internal static Texture2D Picture(int kind)=>icons!=null?icons[kind]:null;
        internal void Bind(VenueModel venue){hall=venue;}
        void Start()
        {
            particle=Own(new Material(Shader.Find("Sprites/Default")));metal=Own(new Material(WardrobeModels.LitShader()));metal.color=new Color(.84f,.63f,.22f);red=Own(new Material(WardrobeModels.LitShader()));red.color=new Color(.48f,.045f,.08f);ice=Own(new Material(WardrobeModels.LitShader()));ice.color=new Color(.54f,.81f,.92f);
            pop=Clip("shop-popper");spark=Clip("shop-sparkler");
            for(int i=0;i<slots.Length;i++)slots[i]=MakeSlot(i);
            BuildIcons();
            BuildDisplay();
        }
        T Own<T>(T obj) where T:UnityEngine.Object {owned.Add(obj);return obj;}
        AudioClip Clip(string name){using var s=typeof(FestiveShop).Assembly.GetManifestResourceStream("CabaretAudio."+name+".wav");if(s==null)return null;using var r=new BinaryReader(s);return Own(EventFoley.ReadPcm(r,name));}
        Slot MakeSlot(int index)
        {
            var root=new GameObject("Festive pooled effect "+index);root.transform.SetParent(transform,false);
            var fx=root.AddComponent<ParticleSystem>();var main=fx.main;main.playOnAwake=false;main.loop=false;main.maxParticles=90;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=.7f;main.startSpeed=2;main.startSize=.035f;main.gravityModifier=.4f;
            var em=fx.emission;em.enabled=false;var sh=fx.shape;sh.enabled=false;
            var fade=fx.colorOverLifetime;fade.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,.65f),new GradientAlphaKey(0,1)});fade.color=g;
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=particle;
            var sound=root.AddComponent<AudioSource>();sound.playOnAwake=false;sound.spatialBlend=1;sound.minDistance=1;sound.maxDistance=12;sound.rolloffMode=AudioRolloffMode.Linear;sound.dopplerLevel=0;sound.priority=180;
            // Reuse the game's SFX mixer, never the voice/music route.
            if(AudioManager.instance)sound.outputAudioMixerGroup=AudioManager.instance.SoundMasterGroup;
            var prop=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Destroy(prop.GetComponent<Collider>());prop.transform.SetParent(root.transform,false);prop.transform.localPosition=Vector3.down*.13f;prop.GetComponent<Renderer>().sharedMaterial=metal;
            root.SetActive(false);return new Slot{Root=root,Prop=prop,Fx=fx,Sound=sound};
        }
        void Update()
        {
            Hud();
            if(!NativeCabaretClient.Active){if(active){foreach(var s in slots)if(s!=null)s.Root.SetActive(false);seen.Clear();}active=false;return;}active=true;
            var state=NativeCabaretClient.Festive;if(state==null)return;
            ulong tick=(ulong)Math.Max(0,NativeCabaretClient.Timestamp*NativeCabaretClient.TickHz/1000.0);
            var events=state["events"] as JArray;
            if(events==null)return;
            // Retain ids only while the server carries them: bounded even during long evenings.
            var ids=new HashSet<ulong>(events.Select(e=>(ulong)e["id"]));seen.RemoveWhere(id=>!ids.Contains(id));
            foreach(var e in events)
            {
                ulong id=(ulong)e["id"],until=(ulong)e["until"];if(until<=tick||seen.Contains(id))continue;seen.Add(id);
                var slot=slots.FirstOrDefault(s=>s!=null&&!s.Root.activeSelf);if(slot==null)continue;
                slot.Id=id;slot.Actor=(int)e["actor"];slot.Kind=(int)e["kind"];slot.Until=until;
                var at=(JArray)e["at"];slot.Root.transform.position=new Vector3((float)at[0],(float)at[1],(float)at[2]);slot.Root.SetActive(true);
                slot.Prop.transform.localScale=slot.Kind==1?new Vector3(.012f,.15f,.012f):new Vector3(.07f,.12f,.07f);slot.Prop.GetComponent<Renderer>().sharedMaterial=slot.Kind==1?metal:red;
                slot.Fx.Clear();slot.Fx.Play();slot.Sound.clip=slot.Kind==1?spark:pop;slot.Sound.loop=slot.Kind==1;slot.Sound.volume=slot.Kind==1?.16f:.24f;
                // Late joins see an ongoing sparkler, never hear an old pop.
                if(slot.Sound.clip&&(slot.Kind==1||tick-(ulong)e["start"]<NativeCabaretClient.TickHz*.5f))slot.Sound.Play();
                if(slot.Kind!=1&&tick-(ulong)e["start"]<NativeCabaretClient.TickHz*.5f)Emit(slot,45);
            }
            foreach(var s in slots)
            {
                if(s==null||!s.Root.activeSelf)continue;
                if(tick>=s.Until||!ids.Contains(s.Id)){s.Sound.Stop();s.Fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);s.Root.SetActive(false);continue;}
                if(s.Kind==1)
                {
                    var p=NativeCabaretClient.FestivePlayers?.FirstOrDefault(x=>(int)x["actor"]==s.Actor);var pos=p?["position"] as JArray;
                    if(pos!=null){float yaw=(float?)p["yaw"]??0;s.Root.transform.position=new Vector3((float)pos[0],(float)pos[1]+.6f,(float)pos[2])+Quaternion.Euler(0,yaw,0)*new Vector3(.28f,0,.35f);}
                    Emit(s,Mathf.Clamp(Mathf.RoundToInt(Time.deltaTime*45),1,4));
                }
            }
            if(Time.unscaledTime<nextKey||MenuManager.instance&&Current(MenuManager.instance))return;
            for(int k=0;k<3;k++)if(Count(k)>0&&Input.GetKeyDown(KeyCode.Alpha6+k)){NativeCabaretClient.FestiveAction("festive_use",k);nextKey=Time.unscaledTime+.4f;}
        }
        void Emit(Slot s,int count)
        {
            for(int i=0;i<count;i++)
            {
                bool fire=s.Kind==1;var ep=new ParticleSystem.EmitParams{position=s.Root.transform.position,velocity=UnityEngine.Random.onUnitSphere*(fire?1.1f:2.5f)+Vector3.up*(fire?.1f:2),startLifetime=fire?.35f:1.8f,startSize=fire?.018f:.055f,startColor=fire?new Color(1,.72f,.2f):s.Kind==2?new Color(.72f,.9f,1):i%2==0?new Color(1,.72f,.25f):new Color(.75f,.14f,.22f)};s.Fx.Emit(ep,1);
            }
        }
        void Hud()
        {
            string text="";if(NativeCabaretClient.Active&&!(MenuManager.instance&&Current(MenuManager.instance)))for(int k=0;k<3;k++)if(Count(k)>0)text+=(k+6)+"  "+Names[k]+" ×"+Count(k)+"\n";
            if(!hud&&text.Length>0){
                var prompt=ItemInfoUI.instance?ItemInfoUI.instance.GetComponent<TextMeshProUGUI>():null;
                var font=DjHud.Alphabet(prompt?prompt.font:Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(t=>t&&t.font).Select(t=>t.font).FirstOrDefault());
                if(!font)return;
                hudRoot=new GameObject("Festive bag HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));hudRoot.transform.SetParent(transform,false);var canvas=hudRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=15;var scaler=hudRoot.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
                var go=new GameObject("Bag",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(hudRoot.transform,false);hud=go.GetComponent<TextMeshProUGUI>();hud.font=font;hud.fontSize=17;hud.alignment=TextAlignmentOptions.TopRight;hud.raycastTarget=false;hud.color=new Color(1,.88f,.58f);hud.textWrappingMode=TextWrappingModes.NoWrap;
                var r=hud.rectTransform;r.anchorMin=r.anchorMax=new Vector2(1,1);r.pivot=new Vector2(1,1);r.anchoredPosition=new Vector2(-24,-150);r.sizeDelta=new Vector2(300,85);
            }
            if(hud){hud.text=text.ToUpperInvariant();hudRoot.SetActive(text.Length>0);}
        }
        void BuildIcons()
        {
            icons=new Texture2D[3];
            var stage=new GameObject("Shop icon studio");stage.transform.position=Vector3.down*350;
            var camera=stage.AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.055f,.035f,.045f,0);camera.orthographic=true;camera.orthographicSize=.24f;camera.nearClipPlane=.01f;camera.farClipPlane=3;camera.cullingMask=1<<30;
            var light=stage.AddComponent<Light>();light.type=LightType.Point;light.range=3;light.intensity=2;light.color=new Color(1,.85f,.65f);light.cullingMask=1<<30;
            var rt=RenderTexture.GetTemporary(128,128,16);var previous=RenderTexture.active;
            try {for(int k=0;k<3;k++){
                var body=GameObject.CreatePrimitive(PrimitiveType.Cylinder);body.layer=30;body.transform.position=stage.transform.position+Vector3.forward;body.transform.rotation=Quaternion.Euler(0,0,-25);body.transform.localScale=k==1?new Vector3(.012f,.17f,.012f):new Vector3(.12f,.16f,.12f);body.GetComponent<Renderer>().sharedMaterial=k==1?metal:k==2?ice:red;
                var top=GameObject.CreatePrimitive(PrimitiveType.Sphere);top.layer=30;top.transform.position=body.transform.position+body.transform.up*.16f;top.transform.localScale=Vector3.one*(k==1?.065f:.13f);top.GetComponent<Renderer>().sharedMaterial=metal;
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(128,128,TextureFormat.RGBA32,false);tex.ReadPixels(new Rect(0,0,128,128),0,0);tex.Apply();icons[k]=tex;
                DestroyImmediate(body);DestroyImmediate(top);
            }} finally {RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(stage);}
        }
        void BuildDisplay()
        {
            if(hall==null||!hall.Stall.HasValue)return;
            try {
                var src=new StaticGltf("StageProps.ShopDisplay.glb");var mesh=Own(new Mesh());src.FillMesh(mesh,0,false);var doc=src.Document;var mats=new List<Material>();
                foreach(var primitive in doc["meshes"][0]["primitives"]){
                    var pbr=doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];var mat=Own(new Material(WardrobeModels.LitShader()));mat.color=Color.white;
                    if(pbr?["baseColorTexture"]!=null){var img=doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];var tex=Own(new Texture2D(2,2));ImageConversion.LoadImage(tex,src.ImageBytes(img));mat.mainTexture=tex;}
                    if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.3f);mats.Add(mat);
                }
                var rack=new GameObject("AI festive display rack");rack.transform.SetParent(transform,false);rack.transform.localPosition=new Vector3(20.25f,.78f,-26.35f);rack.transform.localRotation=Quaternion.Euler(0,90,0);rack.transform.localScale=Vector3.one*(1.1f/mesh.bounds.size.x);
                var body=new GameObject("Walnut brass velvet rack");body.transform.SetParent(rack.transform,false);body.transform.localPosition=new Vector3(-mesh.bounds.center.x,-mesh.bounds.min.y,-mesh.bounds.center.z);body.AddComponent<MeshFilter>().sharedMesh=mesh;body.AddComponent<MeshRenderer>().sharedMaterials=mats.ToArray();
                for(int row=0;row<3;row++)for(int col=0;col<3;col++){
                    var goods=GameObject.CreatePrimitive(PrimitiveType.Cylinder);goods.name="Festive merchandise sample";Destroy(goods.GetComponent<Collider>());goods.transform.SetParent(transform,false);goods.transform.localPosition=new Vector3(20.0f+row*.14f,1.02f+row*.2f,-26.35f+(col-1)*.24f);goods.transform.localScale=row==1?new Vector3(.012f,.12f,.012f):new Vector3(.07f,.09f,.07f);goods.GetComponent<Renderer>().sharedMaterial=row==0?red:row==1?metal:ice;
                }
                var lamp=rack.AddComponent<Light>();lamp.type=LightType.Point;lamp.range=2.8f;lamp.intensity=.6f;lamp.color=new Color(1,.72f,.38f);lamp.shadows=LightShadows.None;
            }catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Festive display: "+e.Message);}
        }
        void OnDestroy(){foreach(var o in owned)if(o)Destroy(o);if(icons!=null){foreach(var icon in icons)if(icon)Destroy(icon);icons=null;}}
    }
}
