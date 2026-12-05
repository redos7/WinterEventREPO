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
        // Coordinates in metres on the stall mesh and the two velvet decks. Heights are measured
        // at the actual contact patches (shop220/verify_stall_display.py), including the popper rim.
        static readonly Vector3 RackOnCounter = new Vector3(.70f, .7481f, -.82f);
        const float RackWidth = 1.10f, DisplayScale = .78f;
        static readonly Vector3[,] DisplayFeet = {
            { new Vector3(.315f,.28159f,-.20f), new Vector3(.105f,.28021f,-.20f), new Vector3(-.105f,.28002f,-.20f), new Vector3(-.315f,.28061f,-.20f) },
            { new Vector3(.315f,.51127f,-.015f), new Vector3(.105f,.51148f,-.015f), new Vector3(-.105f,.51154f,-.015f), new Vector3(-.315f,.51149f,-.015f) }
        };
        Transform stallBody;
        GameObject display;

        internal void MountDisplay(Transform body)
        {
            stallBody=body;
            BuildDisplay();
        }
        void BuildDisplay()
        {
            if(display || !stallBody || art==null || hall==null || !hall.Stall.HasValue)return;
            try {
                var src=new StaticGltf("StageProps.ShopDisplay.glb");
                var mesh=Own(new Mesh{name="Festive display"});src.FillMesh(mesh,0,false);
                var doc=src.Document;var mats=new List<Material>();
                foreach(var primitive in doc["meshes"][0]["primitives"]){
                    var pbr=doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];
                    var mat=Own(new Material(WardrobeModels.LitShader()){name="Festive display",color=Color.white});
                    if(pbr?["baseColorTexture"]!=null){
                        var img=doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
                        var tex=Own(new Texture2D(2,2,TextureFormat.RGB24,true){name="Festive display colour",filterMode=FilterMode.Trilinear,anisoLevel=2,wrapMode=TextureWrapMode.Clamp});
                        if(!ImageConversion.LoadImage(tex,src.ImageBytes(img),true))throw new InvalidDataException("Invalid festive display atlas");
                        mat.mainTexture=tex;
                        if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
                    }
                    StallFinishes.Apply(src,primitive,mat,owned);mats.Add(mat);
                }
                display=new GameObject("AI festive display rack");
                var rack=display.transform;rack.SetParent(stallBody,false);rack.localPosition=RackOnCounter;
                var body=new GameObject("Walnut brass velvet rack");body.transform.SetParent(rack,false);
                var bounds=mesh.bounds;float scale=RackWidth/bounds.size.x;
                body.transform.localScale=Vector3.one*scale;
                body.transform.localPosition=new Vector3(-bounds.center.x,-bounds.min.y,-bounds.center.z)*scale;
                body.AddComponent<MeshFilter>().sharedMesh=mesh;mesh.UploadMeshData(true);
                body.AddComponent<MeshRenderer>().sharedMaterials=mats.ToArray();
                for(int row=0;row<DisplayFeet.GetLength(0);row++)for(int kind=0;kind<Names.Length;kind++){
                    var goods=art.Model(kind,rack);
                    // The popper stands on its wide foil rim, keeping its pull cord off the velvet.
                    var item=goods.GetComponent<MeshFilter>().sharedMesh.bounds;
                    float bottom=kind==0?-item.max.y:item.min.y;
                    if(kind==0)goods.transform.localRotation=Quaternion.Euler(0,0,180);
                    goods.transform.localScale=Vector3.one*DisplayScale;
                    goods.transform.localPosition=DisplayFeet[row,kind]-Vector3.up*(bottom*DisplayScale);
                }
                BuildSockets(rack);
                if(!hall.Visible)foreach(var r in display.GetComponentsInChildren<Renderer>())r.enabled=false;
            }catch(Exception e){
                if(display){display.SetActive(false);Destroy(display);display=null;}
                Debug.LogWarning("[Starlight Cabaret] Festive display: "+e.Message);
            }
        }

        // Four small brass holders keep the thin handles upright. Their open bores allow
        // the ends of the wire and wooden skewer to rest directly on the velvet.
        void BuildSockets(Transform rack)
        {
            const int sides=16;
            var verts=new List<Vector3>();var faces=new List<int>();
            for(int row=0;row<2;row++)foreach(int kind in new[]{1,3}){
                var at=DisplayFeet[row,kind];
                float bore=kind==1?.0031f:.0061f;
                var profile=new[]{new Vector2(bore,0),new Vector2(.021f,0),new Vector2(.021f,.003f),
                    new Vector2(bore+.004f,.010f),new Vector2(bore+.004f,.022f),new Vector2(bore,.022f)};
                for(int j=0;j<profile.Length;j++){
                    var p=profile[j];var q=profile[(j+1)%profile.Length];
                    int first=verts.Count;
                    for(int i=0;i<sides;i++){
                        float angle=2*Mathf.PI*i/sides;
                        var ray=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                        verts.Add(at+ray*p.x+Vector3.up*p.y);verts.Add(at+ray*q.x+Vector3.up*q.y);
                        int a=first+2*i,b=first+2*((i+1)%sides);
                        faces.Add(a);faces.Add(a+1);faces.Add(b);faces.Add(b);faces.Add(a+1);faces.Add(b+1);
                    }
                }
            }
            var mesh=Own(new Mesh{name="Display brass sockets"});
            mesh.SetVertices(verts);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();mesh.UploadMeshData(true);
            var brass=Own(new Material(WardrobeModels.LitShader()){name="Brushed brass sockets",color=new Color32(166,119,63,255)});
            if(brass.HasProperty("_BaseColor"))brass.SetColor("_BaseColor",brass.color);
            if(brass.HasProperty("_Metallic"))brass.SetFloat("_Metallic",.67f);
            if(brass.HasProperty("_Glossiness"))brass.SetFloat("_Glossiness",.44f);
            if(brass.HasProperty("_Smoothness"))brass.SetFloat("_Smoothness",.44f);
            var go=new GameObject("Brass stick holders");go.transform.SetParent(rack,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=brass;
        }
        void OnDestroy(){if(display)Destroy(display);art?.Dispose();foreach(var o in owned)if(o)Destroy(o);if(icons!=null){foreach(var icon in icons)if(icon)Destroy(icon);icons=null;}}
    }
}
