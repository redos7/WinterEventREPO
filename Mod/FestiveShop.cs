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
    // A pool driven exclusively by authoritative event ids and world ticks. It starts with 24 effects and grows on
    // demand (2.34.28: sparklers have no cap, RED); beyond SparkFull burning at once each one sheds sparks.
    internal sealed partial class FestiveShop : MonoBehaviour
    {
        // The fifth (2.25) is shown only by a world that sells it (prices has five): a packet of three firecrackers.
        internal static readonly string[] Names={L.T("Хлопушка"),L.T("Бенгальский огонь"),L.T("Снежное конфетти"),L.T("Маршмеллоу"),L.T("Петарды")};
        static readonly int[] DefaultPrices = { 1, 2, 1, 1, 2 };
        internal const int DrinkPrice = 1;
        // Before joining, show the printed catalogue. A shorter server list describes an older shop.
        internal static int DisplayKinds => NativeCabaretClient.Festive?["prices"] == null ? Names.Length : StockKinds;
        internal static int Price(int kind)
        {
            var prices = NativeCabaretClient.Festive?["prices"] as JArray;
            return prices != null && kind < prices.Count ? (int)prices[kind] : DefaultPrices[kind];
        }
        internal static bool Disabled(int kind) => kind == Petard && PetardsOff;
        sealed class Slot {
            internal GameObject Root,Prop,HotWand;
            internal float HeatY;
            internal ParticleSystem Fx,Accent,Core;
            internal AudioSource Sound,Ignition;
            internal float SoundStarted,Gain=1;internal bool Voiced=true; // (of a crowd only the nearest are heard: FestiveSparks.cs)
            internal ulong Id,Start,Until;
            internal int Actor,Kind,Physical;internal Spark Spark;
            internal readonly FestiveEffects.BurnState Burn=new FestiveEffects.BurnState();
        }
        readonly List<Slot> slots=new List<Slot>();
        // (Of the sparklers only the nearest few take a slot: FestiveSparks.cs.)
        const int SlotCeiling=160,SlotsAtStart=24;
        // Up to this many burning at once every sparkler is drawn in full; past it they share the same spark budget,
        // each keeping at least SparkFloor of its sparks so it still reads as a sparkler.
        const int SparkFull=12;const float SparkFloor=.5f;
        readonly HashSet<ulong> seen=new HashSet<ulong>(), live=new HashSet<ulong>(), sounded=new HashSet<ulong>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        AudioClip pop,ignite,spark,paper;FestiveEffects effects;FestiveItemArt art;PartyPoppers poppers;internal static PartyPoppers Poppers=>shop?shop.poppers:null;internal static FestiveItemArt Art=>shop?shop.art:null;VenueModel hall;bool active;float nextKey;
        static Texture2D[] icons;
        GameObject hudRoot;TextMeshProUGUI hud,hudShade;Material hudDark;static FestiveShop shown;
        internal static float BagBottom=>shown&&shown.hud&&shown.hudRoot.activeInHierarchy?150+shown.hud.preferredHeight:0;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        internal static Texture2D Picture(int kind)=>icons!=null&&kind>=0&&kind<icons.Length?icons[kind]:null;
        internal void Bind(VenueModel venue){hall=venue;}
        void Start()=>HallStaging.Run(StartSteps(),"festive shop",HallStaging.Rethrow);
        System.Collections.IEnumerator StartSteps()
        {
            pop=Clip("fx_festive_popper")??Clip("shop-popper");
            ignite=Clip("fx_festive_spark_ignite");
            spark=Clip("fx_festive_spark_loop")??Clip("shop-sparkler");
            paper=Clip("fx_festive_confetti")??Clip("shop-paper");
            yield return null;
            effects=new FestiveEffects(transform,owned);
            yield return null;
            art=new FestiveItemArt(transform,Clip("fx_festive_marsh_toast")??Clip("shop-toast"),
                Clip("fx_festive_marshmallow")??Clip("shop-bite"),effects);
            poppers=new PartyPoppers(transform,owned,art,effects,Clip("party_crack"),Clip("party_string"),paper);
            poppers.Cracked=(at,id)=>{if(StallDressing.Instance)StallDressing.Instance.FestiveEffect(StallCatReaction.Kind.Pop,at,id);};
            yield return null;
            for(int i=0;i<SlotsAtStart;i++){slots.Add(MakeSlot(i));yield return null;}
            yield return BuildIcons();
            BuildDisplay();
        }
        T Own<T>(T obj) where T:UnityEngine.Object {owned.Add(obj);return obj;}
        AudioClip Clip(string name){using var s=typeof(FestiveShop).Assembly.GetManifestResourceStream("CabaretAudio."+name+".wav");if(s==null)return null;using var r=new BinaryReader(s);return Own(EventFoley.ReadPcm(r,name));}
        Slot MakeSlot(int index)
        {
            var root=new GameObject("Festive pooled effect "+index);root.transform.SetParent(transform,false);
            root.SetActive(false);
            var fx=FestiveEffects.Layer(root.transform,"Spray",96);
            var accent=FestiveEffects.Layer(root.transform,"Accents",32);
            var core=effects.SparkCore(root.transform);
            // The model may be held at its handle. Both audio voices belong at the outlet or ember.
            var audio=new GameObject("Festive sound");audio.transform.SetParent(root.transform,false);
            var sound=NewVoice(audio);var attack=NewVoice(audio);
            var prop=art.Model(1,root.transform); // Hidden for the one-shot paper bursts.
            return new Slot{Root=root,Prop=prop,Fx=fx,Accent=accent,Core=core,Sound=sound,Ignition=attack};
        }
        static AudioSource NewVoice(GameObject parent)
        {
            var src=parent.AddMapSound();src.playOnAwake=false;
            FestiveItemArt.ConfigureSound(src);return src;
        }
        void Update()
        {
            var state=NativeCabaretClient.Festive;
            SyncBonfires(hall.Visible ? state : null,NativeCabaretClient.FestiveTick);
            Hud(state);
            if(state==null||!hall.Visible){
                if(active){foreach(var s in slots)if(s!=null&&s.Root.activeSelf)Release(s);seen.Clear();ClearSparks();poppers?.Clear();ClearHands();effects.ClearFood();art.StopSounds();}
                if(state==null)sounded.Clear(); // A new room can reuse event ids.
                active=false;return;
            }
            bool entering=!active;
            active=true;ulong tick=NativeCabaretClient.FestiveTick;
            Hotkeys(state);
            GiftNotices(state);
            var events=state["events"] as JArray;
            live.Clear();
            if(events!=null)foreach(var e in events)live.Add((ulong)e["id"]);
            seen.RemoveWhere(Missing);sounded.RemoveWhere(Missing);
            foreach(var s in slots)
                if(s.Root.activeSelf&&s.Spark==null&&(tick>=s.Until||!live.Contains(s.Id)))Release(s);
            bool free=FreeSparklers;if(free)SparkFrame(NativeCabaretClient.Sparks,tick,entering);
            if(events!=null)foreach(var e in events)
            {
                ulong id=(ulong)e["id"],until=(ulong)e["until"],start=(ulong)e["start"];
                int kind=(int)e["kind"];
                // (2.36, Passives.cs) One that was given longer may be cut to the usual while it burns.
                if(kind==1&&seen.Contains(id)){var lit=slots.Find(q=>q.Root.activeSelf&&q.Id==id);if(lit!=null)lit.Until=until;continue;}
                if(kind<0||kind>3||until<=tick||!seen.Add(id))continue;
                bool fresh=tick<=start||tick-start<NativeCabaretClient.TickHz*.5f;
                if(kind!=1&&!fresh)continue;
                int physical=(int?)e["prop"]??-1,actor=(int)e["actor"];
                if(kind==1&&physical<0&&free)continue; // (told in full elsewhere)
                var at=Vec(e["at"]);
                // Reopening the hall can resume a running loop, but never repeats its attack.
                // A one-shot already in progress on the first room snapshot is history.
                bool attack=fresh&&(!entering||tick<=start)&&sounded.Add(id);
                if(kind==3){if(attack)art.CookSound(at,true);continue;}
                if(kind!=1){Pop(kind,id,actor,physical,at,e["up"] as JArray,attack);continue;}
                var s=slots.Find(v=>!v.Root.activeSelf);
                if(s==null){if(slots.Count>=SlotCeiling)continue;slots.Add(s=MakeSlot(slots.Count));}
                s.Id=id;s.Actor=actor;s.Kind=kind;s.Start=start;s.Until=until;s.Physical=physical;s.Voiced=true;s.Gain=1;
                if(kind==1)s.Burn.Reset(id);
                var up=e["up"] is JArray axis?Vec(axis):Vector3.up;
                var rot=up.sqrMagnitude>.001f?Quaternion.FromToRotation(Vector3.up,up.normalized):Quaternion.identity;
                // A physical one-shot names the exact mouth of the consumed prop, independent of the actor's hand.
                // Legacy events locate the player's body instead and need the original grip offset.
                if(physical<0&&(kind==1?LitHandPose(actor,out var grip,out var facing):TryHandPose(actor,out grip,out facing))){at=grip;rot=facing;}
                s.Root.transform.SetPositionAndRotation(at,rot);
                s.Prop.SetActive(kind==1&&physical<0);s.Core.gameObject.SetActive(kind==1);s.Root.SetActive(true);
                effects.Prepare(s.Fx,s.Accent,kind);
                var mouth=physical>=0?at:s.Root.transform.TransformPoint(Vector3.up*(kind==1?.316f:kind==2?.094f:.140f));
                s.Sound.transform.position=mouth;
                StartSound(s,attack,tick);
            }
            int burning=0;
            foreach(var s in slots)if(s.Root.activeSelf&&s.Kind==1)burning++;
            float density=burning<=SparkFull?1:Mathf.Max(SparkFloor,SparkFull/(float)burning);
            var eye=Camera.main?Camera.main.transform.position:Vector3.zero;
            foreach(var s in slots)
            {
                if(!s.Root.activeSelf||s.Kind!=1)continue;
                float burn=Mathf.Clamp01((tick>=s.Start?tick-s.Start:0)/(float)(s.Until-s.Start));
                float height=Mathf.Lerp(.316f,.117f,burn);
                Vector3 tip; GameObject wand=null;
                if(s.Spark!=null){wand=s.Prop;tip=s.Spark.Tip;}
                else if(s.Physical>=0)
                {
                    var model=PhysicalFestiveModel(s.Physical);
                    if(model){wand=model.gameObject;tip=model.TransformPoint(0,height,0);s.Root.transform.SetPositionAndRotation(tip,model.rotation);}
                    else tip=s.Root.transform.position;
                }
                else
                {
                    if(LitHandPose(s.Actor,out var grip,out var facing))s.Root.transform.SetPositionAndRotation(grip,facing);
                    wand=s.Prop;tip=s.Root.transform.TransformPoint(0,height,0);
                }
                // The coating and particle origin share the same burn front, even if the prop is thrown.
                if(s.HotWand!=wand)
                {
                    if(s.HotWand)art.SparkHeat(s.HotWand,0,false);
                    s.HotWand=wand;s.HeatY=-1;
                }
                if(wand && Mathf.Abs(height-s.HeatY)>.00025f)
                {
                    art.SparkHeat(wand,height,true);s.HeatY=height;
                }
                // A crowd of them, or one far across the hall, sheds fewer sparks; the core and burn time are the same.
                float far=eye==Vector3.zero?1:Mathf.Lerp(1,.5f,Mathf.InverseLerp(14,30,(tip-eye).magnitude));
                effects.Burn(s.Fx,s.Accent,s.Core,s.Burn,tip,burn,density*far,Passives.Slowly(s.Actor));
                if(StallDressing.Instance)StallDressing.Instance.FestiveEffect(StallCatReaction.Kind.Spark,tip,s.Id);
                s.Sound.transform.position=tip;
                // Start quietly even when seeking into an active loop, and taper down with the last sparks.
                float opening=Mathf.Clamp01((Time.unscaledTime-s.SoundStarted)/.10f);
                float remaining=(s.Until-tick)/NativeCabaretClient.TickHz;
                s.Gain=Mathf.MoveTowards(s.Gain,s.Voiced?1:0,Time.unscaledDeltaTime*5);if(s.Gain<=0&&!s.Voiced&&s.Sound.isPlaying)s.Sound.Stop();
                s.Sound.volume=.20f*s.Gain*Mathf.SmoothStep(0,1,opening)*Mathf.SmoothStep(0,1,Mathf.Clamp01(remaining/.72f));
            }
        }
        internal static void Foil(ulong id,Vector3 at){if(shop)shop.poppers?.Foil(id,at);}
        /// A popper pulled or a handful of confetti thrown: PartyPoppers.cs.
        void Pop(int kind,ulong id,int actor,int physical,Vector3 at,JArray axis,bool sound)
        {
            var up=axis!=null?Vec(axis):Vector3.up;var turn=up.sqrMagnitude>.001f?Quaternion.FromToRotation(Vector3.up,up.normalized):Quaternion.identity;
            // Out of the bag it goes off in the hand, which moves on while the string is wound. A physical one says where its mouth was.
            Func<(bool,Vector3,Quaternion)> hand=null;
            if(physical<0){hand=()=>{bool here=TryHandPose(actor,out var g,out var r);return (here,g,r);};var (ok,grip,facing)=hand();if(ok){at=grip;turn=facing;}}
            else if(kind==0)at-=turn*Vector3.up*.140f;
            if(kind==2&&physical<0)at+=turn*Vector3.up*.094f;
            poppers.Go(id,actor,at,turn,kind==2,sound,hand);
            if(kind==2&&sound&&StallDressing.Instance)StallDressing.Instance.FestiveEffect(StallCatReaction.Kind.Flakes,at,id);
        }
        void StartSound(Slot s,bool attack,ulong tick,bool voice=true)
        {
            if(s.Kind!=1)
            {
                if(attack)OneShot(s.Sound,s.Kind==2?paper:pop,s.Kind==2?.25f:.32f);
                return;
            }
            if(attack)OneShot(s.Ignition,ignite,.28f);
            if(!spark||!voice)return;
            s.SoundStarted=Time.unscaledTime;
            var loop=s.Sound;loop.clip=spark;loop.loop=true;loop.pitch=1;loop.volume=0;
            double age=tick>s.Start?(tick-s.Start)/(double)NativeCabaretClient.TickHz:0;
            loop.timeSamples=(int)((long)(age*spark.frequency)%spark.samples);
            loop.Play();
        }
        static void OneShot(AudioSource source,AudioClip clip,float volume)
        {
            if(!clip)return;
            source.Stop();source.clip=clip;source.loop=false;source.volume=volume;source.timeSamples=0;source.Play();
        }
        bool Missing(ulong id)=>!live.Contains(id);
        void Release(Slot s)
        {
            if(s.HotWand)art.SparkHeat(s.HotWand,0,false);
            s.HotWand=null;if(s.Spark!=null){if(s.Spark.Slot==s)s.Spark.Slot=null;s.Spark=null;}
            s.Sound.Stop();s.Sound.clip=null;s.Sound.loop=false;
            s.Ignition.Stop();s.Ignition.clip=null;
            s.Fx.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            s.Accent.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(s.Core.gameObject.activeSelf)s.Core.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            s.Root.SetActive(false);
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
                // Gold on moonlit snow is hardly read: the same words behind, dark, wider and soft at the edge.
                hudShade=Instantiate(hud,hudRoot.transform,false);hudShade.name="Bag shade";hudShade.transform.SetAsFirstSibling();hudShade.color=new Color(.01f,.012f,.03f,.88f);hudShade.rectTransform.anchoredPosition=new Vector2(-23,-151.4f);
                hudDark=Own(new Material(hud.fontSharedMaterial){name="Bag shade"});if(hudDark.HasProperty("_FaceDilate"))hudDark.SetFloat("_FaceDilate",.55f);if(hudDark.HasProperty("_OutlineSoftness"))hudDark.SetFloat("_OutlineSoftness",.62f);hudShade.fontSharedMaterial=hudDark;hudShade.UpdateMeshPadding();
            }
            if(hud){shown=this;hud.text=text.ToUpperInvariant();if(hudShade&&hudShade.text!=hud.text)hudShade.text=hud.text;hudRoot.SetActive(text.Length>0);}
        }
        System.Collections.IEnumerator BuildIcons()
        {
            icons=new Texture2D[Names.Length+2];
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
            // (2.34.40) a picture a step: the studio's sun, lights and target are set only while its camera renders
            key.enabled=fill.enabled=false;
            try {for(int k=0;k<icons.Length;k++){
                yield return null;
                bool kit=k==Names.Length, treat=k==Names.Length+1;
                var body=treat?CatTreatArt.Model(stage.transform,owned):kit?Pit.Model(stage.transform):art.Model(k,stage.transform);body.layer=30;
                try{
                    previousSun=RenderSettings.sun;previous=RenderTexture.active;RenderSettings.sun=key;key.enabled=fill.enabled=true;
                    body.transform.localRotation=treat?Quaternion.Euler(12,-14,22):kit?Quaternion.Euler(-35,25,0):Quaternion.Euler(12,-14,-28);
                    var renderer=body.GetComponent<Renderer>();renderer.lightProbeUsage=LightProbeUsage.CustomProvided;renderer.SetPropertyBlock(probe);var bounds=renderer.bounds;
                    body.transform.position+=stage.transform.position+Vector3.forward-bounds.center;
                    camera.orthographicSize=Mathf.Max(bounds.extents.x,bounds.extents.y)*1.13f;
                    camera.Render();RenderTexture.active=rt;var tex=new Texture2D(128,128,TextureFormat.RGBA32,false){name=treat?"Fish biscuit":kit?"Bonfire":Names[k],wrapMode=TextureWrapMode.Clamp};tex.ReadPixels(new Rect(0,0,128,128),0,0);tex.Apply(false);icons[k]=tex;
                }finally{RenderSettings.sun=previousSun;key.enabled=fill.enabled=false;RenderTexture.active=previous;DestroyImmediate(body);}
            }} finally {if(camera)camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);if(stage)Destroy(stage);}
        }
        // Coordinates in metres on the stall mesh and the two velvet decks. Heights are measured
        // at the actual contact patches (shop220/verify_stall_display.py), including the popper rim.
        static readonly Vector3 RackOnCounter = new Vector3(.70f, .75f, -.82f);
        const float RackWidth = 1.10f, DisplayScale = .78f;
        static readonly Vector3[,] DisplayFeet = {
            { new Vector3(.315f,.28159f,-.20f), new Vector3(.105f,.28021f,-.20f), new Vector3(-.105f,.28002f,-.20f), new Vector3(-.315f,.28061f,-.20f) },
            { new Vector3(.315f,.51127f,-.015f), new Vector3(.105f,.51148f,-.015f), new Vector3(-.105f,.51154f,-.015f), new Vector3(-.315f,.51149f,-.015f) }
        };
        Transform stallBody;
        readonly GameObject[,] displayGoods=new GameObject[2,4];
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
                        if(!WorkerTexture.Load(tex,src,img,"festive",true)){
                        if(!HallPictures.Load(tex,src.ImageBytes(img),false))throw new InvalidDataException("Invalid festive display atlas");
                        tex.Compress(true);tex.Apply(true,true);} // 2.25: DXT1, 2.7 MB instead of 21 MB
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
                for(int row=0;row<DisplayFeet.GetLength(0);row++)for(int kind=0;kind<DisplayFeet.GetLength(1);kind++){
                    var goods=art.Model(kind,rack);
                    // The popper stands on its wide foil rim, keeping its pull cord off the velvet.
                    var item=goods.GetComponent<MeshFilter>().sharedMesh.bounds;
                    float bottom=kind==0?-item.max.y:item.min.y;
                    if(kind==0)goods.transform.localRotation=Quaternion.Euler(0,0,180);
                    goods.transform.localScale=Vector3.one*DisplayScale;
                    goods.transform.localPosition=DisplayFeet[row,kind]-Vector3.up*(bottom*DisplayScale);
                    StallJoinery.DressSample(goods.transform,kind,bottom);
                    displayGoods[row,kind]=goods;
                }
                BuildSockets(rack);
                PetardDisplay(rack);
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
        void OnDestroy(){SyncBonfires(null,0);ClearPhysicalViews();if(display)Destroy(display);art?.Dispose();foreach(var o in owned)if(o)Destroy(o);if(icons!=null){foreach(var icon in icons)if(icon)Destroy(icon);icons=null;}}
    }
}
