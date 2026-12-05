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
    internal sealed partial class FestiveShop : MonoBehaviour
    {
        internal static readonly string[] Names={"Хлопушка","Бенгальский огонь","Снежное конфетти","Маршмеллоу"};
        internal static readonly int[] Prices={1,2,1,1};
        sealed class Slot {internal GameObject Root,Prop;internal ParticleSystem Fx;internal AudioSource Sound;internal ulong Id,Until;internal int Actor,Kind;internal float Remainder;}
        readonly Slot[] slots=new Slot[24];
        readonly HashSet<ulong> seen=new HashSet<ulong>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        AudioClip pop,spark,paper;Material[] particles;FestiveItemArt art;VenueModel hall;bool active;float nextKey;
        static Texture2D[] icons;
        GameObject hudRoot;TextMeshProUGUI hud;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        internal static Texture2D Picture(int kind)=>icons!=null&&kind>=0&&kind<icons.Length?icons[kind]:null;
        internal void Bind(VenueModel venue){hall=venue;}
        void Start()
        {
            pop=Clip("shop-popper");spark=Clip("shop-sparkler");paper=Clip("shop-paper");
            art=new FestiveItemArt(transform,Clip("shop-toast"),Clip("shop-bite"));
            particles=new[]{ParticlePaint(0),ParticlePaint(1),ParticlePaint(2)};
            for(int i=0;i<slots.Length;i++)slots[i]=MakeSlot(i);
            BuildIcons();
            BuildDisplay();
        }
        T Own<T>(T obj) where T:UnityEngine.Object {owned.Add(obj);return obj;}
        AudioClip Clip(string name){using var s=typeof(FestiveShop).Assembly.GetManifestResourceStream("CabaretAudio."+name+".wav");if(s==null)return null;using var r=new BinaryReader(s);return Own(EventFoley.ReadPcm(r,name));}
        Slot MakeSlot(int index)
        {
            var root=new GameObject("Festive pooled effect "+index);root.transform.SetParent(transform,false);
            var fx=root.AddComponent<ParticleSystem>();var main=fx.main;main.playOnAwake=false;main.loop=true;main.maxParticles=90;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startLifetime=.7f;main.startSpeed=2;main.startSize=.035f;main.gravityModifier=.4f;
            var em=fx.emission;em.enabled=false;var sh=fx.shape;sh.enabled=false;
            var fade=fx.colorOverLifetime;fade.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,.65f),new GradientAlphaKey(0,1)});fade.color=g;
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles[0];
            var sound=root.AddComponent<AudioSource>();sound.playOnAwake=false;FestiveItemArt.ConfigureSound(sound);
            var prop=art.Model(1,root.transform); // Hidden for the one-shot paper bursts.
            root.SetActive(false);return new Slot{Root=root,Prop=prop,Fx=fx,Sound=sound};
        }
        void Update()
        {
            var state=NativeCabaretClient.Festive;
            Hud(state);
            if(state==null||!hall.Visible){
                if(active){foreach(var s in slots)if(s!=null)s.Root.SetActive(false);seen.Clear();ClearHands();}
                active=false;return;
            }
            active=true;ulong tick=NativeCabaretClient.FestiveTick;
            Hotkeys(state);
            var events=state["events"] as JArray;
            if(events==null)return;
            // Retain ids only while the server carries them: bounded even during long evenings.
            var ids=new HashSet<ulong>(events.Select(e=>(ulong)e["id"]));seen.RemoveWhere(id=>!ids.Contains(id));
            // Free expired slots before assigning a new one, even when the last snapshot had 24 effects.
            foreach(var slot in slots)
            {
                if(slot!=null&&slot.Root.activeSelf&&(tick>=slot.Until||!ids.Contains(slot.Id)))
                {slot.Sound.Stop();slot.Fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);slot.Root.SetActive(false);}
            }
            foreach(var e in events)
            {
                ulong id=(ulong)e["id"],until=(ulong)e["until"],start=(ulong)e["start"];
                int kind=(int)e["kind"];if(kind<0||kind>2||until<=tick||!seen.Add(id))continue;
                bool fresh=tick<=start||tick-start<NativeCabaretClient.TickHz*.5f;
                if(kind!=1&&!fresh)continue;
                var slot=slots.FirstOrDefault(s=>s!=null&&!s.Root.activeSelf);if(slot==null)continue;
                slot.Id=id;slot.Actor=(int)e["actor"];slot.Kind=kind;slot.Until=until;slot.Remainder=0;
                var at=(JArray)e["at"];slot.Root.transform.SetPositionAndRotation(new Vector3((float)at[0],(float)at[1],(float)at[2]),Quaternion.identity);
                if(TryHandPose(slot.Actor,out var grip,out var facing))slot.Root.transform.SetPositionAndRotation(grip,facing);
                slot.Prop.SetActive(kind==1);slot.Root.SetActive(true);
                slot.Fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles[kind];
                var main=slot.Fx.main;main.gravityModifier=kind==2?.17f:kind==1?.35f:.42f;
                slot.Fx.Clear();slot.Fx.Play();
                slot.Sound.clip=kind==1?spark:kind==2?paper:pop;slot.Sound.loop=kind==1;
                slot.Sound.volume=kind==1?.16f:kind==2?.24f:.27f;
                if(slot.Sound.clip)slot.Sound.Play();
                if(kind!=1)Emit(slot,kind==2?34:45);
            }
            foreach(var s in slots)
            {
                if(s==null||!s.Root.activeSelf||s.Kind!=1)continue;
                if(TryHandPose(s.Actor,out var grip,out var facing))s.Root.transform.SetPositionAndRotation(grip,facing);
                s.Remainder+=Mathf.Min(.15f,Time.deltaTime)*45;
                int emit=(int)s.Remainder;s.Remainder-=emit;Emit(s,emit);
            }
        }
        void Emit(Slot s,int count)
        {
            bool fire=s.Kind==1,snow=s.Kind==2;
            Vector3 pos=s.Root.transform.TransformPoint(Vector3.up*(fire?.316f:snow?.09f:.14f));
            for(int i=0;i<count;i++)
            {
                var dir=UnityEngine.Random.onUnitSphere;
                var ep=new ParticleSystem.EmitParams{
                    position=pos,velocity=dir*UnityEngine.Random.Range(fire?.35f:.55f,fire?1.4f:snow?1.35f:2.35f)+Vector3.up*(fire?.12f:snow?1.05f:1.85f),
                    startLifetime=UnityEngine.Random.Range(fire?.16f:.75f,fire?.40f:snow?1.95f:1.45f),
                    startSize=UnityEngine.Random.Range(fire?.012f:snow?.044f:.033f,fire?.033f:snow?.086f:.065f),
                    startColor=fire?(i%3==0?new Color(1,.93f,.69f):new Color(1,.64f,.23f)):
                        snow?Color.Lerp(new Color(.59f,.82f,.96f),new Color(.9f,.97f,1),UnityEngine.Random.value):
                        i%2==0?new Color(1,.72f,.25f):new Color(.78f,.16f,.26f),
                    rotation=UnityEngine.Random.Range(0,360),angularVelocity=fire?0:UnityEngine.Random.Range(-200,200)
                };
                s.Fx.Emit(ep,1);
            }
        }

        Material ParticlePaint(int kind)
        {
            const int side=48;var pixels=new Color32[side*side];
            for(int y=0;y<side;y++)for(int x=0;x<side;x++)
            {
                float u=(x+.5f)/side*2-1,v=(y+.5f)/side*2-1,r=Mathf.Sqrt(u*u+v*v),a=Mathf.Atan2(v,u);
                float alpha;
                if(kind==0)alpha=Mathf.Clamp01((.72f-Mathf.Abs(u))*22)*Mathf.Clamp01((.39f-Mathf.Abs(v))*22);
                else if(kind==1)alpha=Mathf.Clamp01(1-r)*Mathf.Clamp01((.20f-Mathf.Min(Mathf.Abs(u),Mathf.Abs(v)))*10)+Mathf.Clamp01(1-3*r);
                else{
                    float k=Mathf.Round(a/(Mathf.PI/3))*(Mathf.PI/3);
                    float along=r*Mathf.Cos(a-k),across=Mathf.Abs(r*Mathf.Sin(a-k));
                    float twig=along>.36f&&along<.68f?Mathf.Abs(across-(along-.36f)*.63f):1;
                    alpha=Mathf.Clamp01((.105f-Mathf.Min(across,twig))*16)*Mathf.Clamp01((.97f-r)*15);
                }
                pixels[y*side+x]=new Color(1,1,1,Mathf.Clamp01(alpha));
            }
            var tex=Own(new Texture2D(side,side,TextureFormat.RGBA32,true));tex.wrapMode=TextureWrapMode.Clamp;tex.SetPixels32(pixels);tex.Apply(true,true);
            return Own(new Material(Shader.Find("Sprites/Default")){mainTexture=tex});
        }
        void Hud(JObject state)
        {
            string text=state!=null&&hall.Visible&&!(MenuManager.instance&&Current(MenuManager.instance))?BagLabel(state):"";
            if(!hud&&text.Length>0){
                var prompt=ItemInfoUI.instance?ItemInfoUI.instance.GetComponent<TextMeshProUGUI>():null;
                var font=DjHud.Alphabet(prompt?prompt.font:Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(t=>t&&t.font).Select(t=>t.font).FirstOrDefault());
                if(!font)return;
                hudRoot=new GameObject("Festive bag HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));hudRoot.transform.SetParent(transform,false);var canvas=hudRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=15;var scaler=hudRoot.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
                var go=new GameObject("Bag",typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(hudRoot.transform,false);hud=go.GetComponent<TextMeshProUGUI>();hud.font=font;hud.fontSize=17;hud.alignment=TextAlignmentOptions.TopRight;hud.raycastTarget=false;hud.color=new Color(1,.88f,.58f);hud.textWrappingMode=TextWrappingModes.NoWrap;
                var r=hud.rectTransform;r.anchorMin=r.anchorMax=new Vector2(1,1);r.pivot=new Vector2(1,1);r.anchoredPosition=new Vector2(-24,-150);r.sizeDelta=new Vector2(415,125);
            }
            if(hud){hud.text=text.ToUpperInvariant();hudRoot.SetActive(text.Length>0);}
        }
        void BuildIcons()
        {
            icons=new Texture2D[Names.Length];
            var stage=new GameObject("Shop icon studio");stage.transform.position=Vector3.down*350;
            var camera=stage.AddComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.orthographic=true;camera.nearClipPlane=.01f;camera.farClipPlane=3;camera.cullingMask=1<<30;camera.allowHDR=false;
            // A point lamp alone can be culled by the game's lighting budget, leaving just the violet venue ambient.
            // Both studio lights only reach the picture layer and are disabled before returning to game rendering.
            Light StudioLight(string name,Vector3 angles,Color color,float intensity)
            {
                var l=new GameObject(name).AddComponent<Light>();l.transform.SetParent(stage.transform,false);
                l.type=LightType.Directional;l.transform.localRotation=Quaternion.Euler(angles);
                l.color=color;l.intensity=intensity;l.cullingMask=1<<30;l.shadows=LightShadows.None;l.renderMode=LightRenderMode.ForcePixel;
                return l;
            }
            var key=StudioLight("Picture key",new Vector3(30,18,0),new Color(1,.94f,.87f),1.35f);
            var fill=StudioLight("Picture fill",new Vector3(-16,-48,0),new Color(.84f,.91f,1),.48f);
            var previousSun=RenderSettings.sun;
            var ambient=new SphericalHarmonicsL2();ambient.AddAmbientLight(new Color(.32f,.32f,.32f));
            var probe=new MaterialPropertyBlock();probe.CopySHCoefficientArraysFrom(new[]{ambient});
            var rt=RenderTexture.GetTemporary(128,128,16,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;camera.targetTexture=rt;
            try {RenderSettings.sun=key;for(int k=0;k<Names.Length;k++){
                var body=art.Model(k,stage.transform);body.layer=30;
                try{
                    body.transform.localRotation=Quaternion.Euler(12,-14,-28);
                    var renderer=body.GetComponent<Renderer>();renderer.lightProbeUsage=LightProbeUsage.CustomProvided;renderer.SetPropertyBlock(probe);var bounds=renderer.bounds;
                    body.transform.position+=stage.transform.position+Vector3.forward-bounds.center;
                    camera.orthographicSize=Mathf.Max(bounds.extents.x,bounds.extents.y)*1.13f;
                    camera.Render();RenderTexture.active=rt;var tex=new Texture2D(128,128,TextureFormat.RGBA32,false){name=Names[k],wrapMode=TextureWrapMode.Clamp};tex.ReadPixels(new Rect(0,0,128,128),0,0);tex.Apply(false);icons[k]=tex;
                }finally{DestroyImmediate(body);}
            }} finally {RenderSettings.sun=previousSun;key.enabled=fill.enabled=false;RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(stage);}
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
                for(int row=0;row<2;row++)for(int kind=0;kind<Names.Length;kind++){
                    var goods=art.Model(kind,transform);goods.transform.localRotation=Quaternion.Euler(0,90,-9);
                    goods.transform.localScale=Vector3.one*.78f;
                    float foot=goods.GetComponent<Renderer>().bounds.min.y-goods.transform.position.y;
                    goods.transform.localPosition=new Vector3(20.0f+row*.19f,1.0f+row*.20f-foot,-26.35f+(kind-1.5f)*.21f);
                }
                var lamp=rack.AddComponent<Light>();lamp.type=LightType.Point;lamp.range=2.8f;lamp.intensity=.6f;lamp.color=new Color(1,.72f,.38f);lamp.shadows=LightShadows.None;
            }catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Festive display: "+e.Message);}
        }
        void OnDestroy(){art?.Dispose();foreach(var o in owned)if(o)Destroy(o);if(icons!=null){foreach(var icon in icons)if(icon)Destroy(icon);icons=null;}}
    }
}
