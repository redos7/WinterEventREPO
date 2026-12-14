using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using Random=UnityEngine.Random;
using Object=UnityEngine.Object;

namespace StarlightCabaret
{
    // Firecrackers (2.25, server: petards.rs). The world says what happens and when: `festive.petards` carries the
    // unopened packets, lit fuses (start/until ticks) and bangs (where, what kind, whose hand, whom it shoved). Here
    // they are drawn: the packet or cracker on its prop, the fuse burning down (the sparkler's burn shader on the
    // fuse, a crawl of sparks, a hiss, the tube trembling), and each bang once: a short pooled light, sparks, paper
    // shreds that settle, a smoke puff that drifts, a scorch mark on the ground, the crack with its echo, a moment
    // of dulled hearing close by, and soot at the screen's edge for whoever it went off on. No full-screen flash.
    internal sealed partial class FestiveShop
    {
        const int Petard=4;
        // Model space of the single cracker (Authoring/petard225/firecracker_blender.py): the fuse from the tube's
        // top to its end, and where its end leans.
        const float FuseBase=.031f,FuseTop=.0637f;
        static readonly Vector3 FuseLean=new Vector3(.004f,0,.002f);
        static JObject PetardState(JObject state)=>state?["petards"] as JObject;
        static int PetardLook(JObject state,int prop)
        {
            if(PetardState(state)?["packs"] is JArray packs)foreach(var p in packs)if((int)p[0]==prop)return FestiveItemArt.CrackerPack;
            return FestiveItemArt.Firecracker;
        }
        static JToken PetardFuse(JObject state,int prop)=>(PetardState(state)?["lit"] as JArray)?.FirstOrDefault(l=>(int)l["prop"]==prop);
        static bool PetardLit(JObject state,int prop)=>PetardFuse(state,prop)!=null;
        internal static bool PetardsOff=>(bool?)PetardState(NativeCabaretClient.Festive)?["off"]??false;
        /// Host only (server checks): firecrackers allowed this evening. For the host desk (agent "desk").
        internal static void PetardsAllow(bool allow)=>NativeCabaretClient.PropAction(new JObject{{"action","festive_use"},{"kind",Petard},{"mode",allow?"enable":"disable"}});

        static Vector3 FuseEnd(Transform root)=>root.TransformPoint(0,.058f,0);
        // Only a hint for the prompt (the server decides): a fire, a lit sparkler's tip, another lit fuse.
        bool PetardFlameNear(JObject state,int prop)
        {
            var root=NativeProps.Claim(prop,out _);if(!root)return false;
            var at=FuseEnd(root);const float reach=.16f+.25f;
            if(state?["fires"] is JArray fires)foreach(var f in fires)
            {
                if(!(f is JArray xyz)||xyz.Count!=3)continue;
                var p=Vec(xyz);var flat=new Vector2(at.x-p.x,at.z-p.z).magnitude;
                if(flat<.4f+reach&&at.y>p.y-.5f&&at.y<p.y+.55f+reach)return true;
            }
            if(state?["events"] is JArray events)foreach(var e in events)
            {
                if((int)e["kind"]!=1||(ulong)e["until"]<=NativeCabaretClient.FestiveTick||!(e["prop"] is JValue v)||v.Type!=JTokenType.Integer)continue;
                var s=NativeProps.Claim((int)v,out _);
                if(s&&Vector3.Distance(s.TransformPoint(0,.179f,0),at)<reach+.05f)return true;
            }
            if(PetardState(state)?["lit"] is JArray lit)foreach(var l in lit)
            {
                int other=(int)l["prop"];if(other==prop)continue;
                var o=NativeProps.Claim(other,out _);
                if(o&&Vector3.Distance(FuseEnd(o),at)<reach)return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- the shelf
        GameObject petardShelf;
        /// The packet as goods on a shelf or counter, for the stall's own display (agent "stall": StallStock).
        internal GameObject PetardShelfModel(Transform parent)=>art?.Model(FestiveItemArt.CrackerPack,parent);
        void PetardDisplay(Transform rack)
        {
            // Three packets stacked at the rack's end, on the counter (rack space: metres, counter top at 0).
            petardShelf=new GameObject("Firecracker packets");petardShelf.transform.SetParent(rack,false);
            petardShelf.transform.localPosition=new Vector3(-RackWidth*.5f-.075f,0,.03f);
            var spots=new[]{(new Vector3(-.03f,0,0),-8f,0f),(new Vector3(.032f,0,.006f),14f,0f),(new Vector3(.0f,.031f,.004f),76f,90f)};
            foreach(var (at,yaw,lie) in spots)
            {
                var pack=art.Model(FestiveItemArt.CrackerPack,petardShelf.transform);
                var b=pack.GetComponent<MeshFilter>().sharedMesh.bounds;
                pack.transform.localRotation=Quaternion.Euler(0,yaw,lie);
                // Standing: on its foot; lying: on its side.
                pack.transform.localPosition=at+(lie==0?Vector3.up*-b.min.y:Vector3.up*(.028f));
            }
            petardShelf.SetActive(StockKinds > Petard && !PetardsOff && !SoldOut(Petard));
        }

        // ---------------------------------------------------------------- per frame
        sealed class FuseView
        {
            internal ulong N,Start,Until;internal int Prop;internal GameObject Model;
            internal AudioSource Hiss;internal float Carry,Smoke;internal Vector3 Last;internal bool HasLast;
        }
        readonly Dictionary<ulong,FuseView> fuses=new Dictionary<ulong,FuseView>();
        readonly HashSet<ulong> bangsSeen=new HashSet<ulong>();
        readonly HashSet<string> opensSeen=new HashSet<string>();
        readonly List<ulong> fusesGone=new List<ulong>();
        PetardFx fx;bool petardsPrimed;

        void PetardFrame(JObject state)
        {
            if(petardShelf)petardShelf.SetActive(StockKinds > Petard && !PetardsOff && !SoldOut(Petard));
            var s=PetardState(state);
            if(s==null){if(fx!=null)ClearPetards();return;}
            fx??=new PetardFx(transform,owned,effects,Clip);
            ulong tick=NativeCabaretClient.FestiveTick;
            // First sight of a room: what already went off is history, not news.
            bool priming=!petardsPrimed;petardsPrimed=true;
            if(s["lit"] is JArray lit)foreach(var l in lit)
            {
                ulong n=(ulong)l["n"];
                if(!fuses.TryGetValue(n,out var f))fuses[n]=f=new FuseView{N=n,Prop=(int)l["prop"],Start=(ulong)l["start"],Until=(ulong)l["until"],Hiss=fx.Voice(true)};
                f.Model=physicalViews.TryGetValue(f.Prop,out var view)&&view.Model?view.Model:null;
                fx.Fuse(f,tick);
            }
            fusesGone.Clear();
            foreach(var pair in fuses)
                if(!(s["lit"] is JArray all)||!all.Any(l=>(ulong)l["n"]==pair.Key))fusesGone.Add(pair.Key);
            foreach(var n in fusesGone){fx.FuseOut(fuses[n]);fuses.Remove(n);}
            if(s["bangs"] is JArray bangs)foreach(var b in bangs)
            {
                ulong n=(ulong)b["n"];
                if(!bangsSeen.Add(n)||priming||tick>(ulong)b["tick"]+NativeCabaretClient.TickHz*1.5f)continue;
                int hand=(int)b["hand"];
                var shoved=b["shoved"] as JArray;
                var downed=b["downed"] as JArray;bool downMe=downed!=null&&downed.Any(a=>(int)a==CabaretNetwork.Actor);
                // Down at the bang on one's own screen (the world's tumble follows a tick later).
                if(downMe)try{NativeCabaretClient.BangFelled();}catch(System.Exception){}
                fx.Bang((string)b["kind"],Vec(b["at"]),hand,hand==CabaretNetwork.Actor,shoved!=null&&shoved.Any(a=>(int)a==CabaretNetwork.Actor),downMe);
                // (2.25 int, fix e: what a snowball's burst shakes, a bang shakes harder: stall roof snow and danglers, signs, caps.)
                string bangKind=(string)b["kind"];if(bangKind=="bang"||bangKind=="thump")SnowBurst.Strike(Vec(b["at"]),bangKind=="bang"?.4f:.12f,Vector3.up*(bangKind=="bang"?6f:2f));
                // (2.25 int, steps-c API: a bang blows a scorched bowl in the snow; nothing off snow.)
                if(bangKind=="bang")SnowPrints.Dent(Vec(b["at"]),.9f,SnowPrints.DentKind.Blast);
                if(downed!=null&&downed.Count>0)Debug.Log("[Starlight Cabaret] PETARD DOWN n "+n+" ["+string.Join(",",downed.Select(a=>(string)a))+"] me "+downMe+" wall "+(System.DateTime.UtcNow-new System.DateTime(1970,1,1)).TotalMilliseconds.ToString("F0"));
                Debug.Log("[Starlight Cabaret] PETARD FX "+(string)b["kind"]+" n "+n+" tick "+(ulong)b["tick"]+" now "+tick+" wall "+(System.DateTime.UtcNow-new System.DateTime(1970,1,1)).TotalMilliseconds.ToString("F0"));
            }
            if(bangsSeen.Count>64)bangsSeen.RemoveWhere(n=>!(s["bangs"] is JArray bs)||!bs.Any(b=>(ulong)b["n"]==n));
            if(s["opened"] is JArray opened)foreach(var o in opened)
            {
                string key=(int)o["actor"]+":"+(ulong)o["tick"];
                if(!opensSeen.Add(key)||priming)continue;
                var root=NativeProps.Claim((int)o["kept"],out _);
                if(root)fx.Open(root.position);
            }
            if(opensSeen.Count>64)opensSeen.Clear();
            fx.Frame();
        }
        void ClearPetards()
        {
            foreach(var f in fuses.Values)fx?.FuseOut(f);
            fuses.Clear();bangsSeen.Clear();opensSeen.Clear();petardsPrimed=false;
            fx?.Clear();
        }

        // ---------------------------------------------------------------- the look and sound
        sealed class PetardFx
        {
            readonly FestiveEffects effects;
            readonly ParticleSystem sparks,embers,shreds,smoke,snow,flash;
            readonly Light[] lights=new Light[2];readonly float[] lightAge={9,9};int nextLight;
            readonly AudioClip[] bangs;readonly AudioClip hiss,thump,fizzle,tear;
            readonly List<AudioSource> voices=new List<AudioSource>();
            readonly List<(AudioSource src,AudioLowPassFilter dull)> echoes=new List<(AudioSource,AudioLowPassFilter)>();
            readonly Transform owner;
            readonly Material scorchMat;readonly Mesh quad;
            readonly GameObject[] scorches=new GameObject[10];readonly float[] scorchAge=new float[10];int nextScorch;
            AudioLowPassFilter ears;float earsAge=9;
            RawImage soot;float sootAge=9;
            readonly List<Object> owned;

            internal PetardFx(Transform owner,List<Object> owned,FestiveEffects effects,System.Func<string,AudioClip> clip)
            {
                this.owner=owner;this.owned=owned;this.effects=effects;
                bangs=new[]{"fx_petard_bang_1","fx_petard_bang_2","fx_petard_bang_3","fx_petard_bang_4"}.Select(clip).Where(c=>c).ToArray();
                hiss=clip("fx_petard_fuse_hiss");thump=clip("fx_petard_thump");fizzle=clip("fx_petard_fizzle");tear=clip("fx_petard_paper_tear");
                (sparks,embers,shreds,smoke,snow,flash)=effects.PetardLayers(owner);
                for(int i=0;i<lights.Length;i++)
                {
                    var l=new GameObject("Firecracker flash "+i).AddComponent<Light>();l.transform.SetParent(owner,false);
                    l.type=LightType.Point;l.range=7;l.color=new Color(1,.83f,.58f);l.shadows=LightShadows.None;l.renderMode=LightRenderMode.ForcePixel;
                    l.enabled=false;lights[i]=l;
                }
                scorchMat=new Material(Shader.Find("Sprites/Default")){name="Firecracker scorch",mainTexture=ScorchTexture(owned),color=Color.white};owned.Add(scorchMat);
                quad=new Mesh{name="Scorch quad",vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(.5f,0,-.5f),new Vector3(.5f,0,.5f),new Vector3(-.5f,0,.5f)},
                    uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up},triangles=new[]{0,2,1,0,3,2}};owned.Add(quad);
            }
            static Texture2D ScorchTexture(List<Object> owned)
            {
                const int n=64;var px=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1,r=Mathf.Sqrt(u*u+v*v);
                    // A ragged dark burn, a melted, wet-looking ring round it.
                    // (2.25 pass 2: no angular terms — lobes by angle read as a star from a distance; the rim is ragged by
                    // position-based noise only, the spray speckled, not rayed.)
                    float edge=.5f+.07f*(Mathf.PerlinNoise(u*2.3f+5,v*2.3f+5)-.5f)+.05f*(Mathf.PerlinNoise(u*6+11,v*6+3)-.5f);
                    float burn=Mathf.SmoothStep(0,1,Mathf.Clamp01((edge-r)*2.6f))*(.8f+.2f*Mathf.PerlinNoise(u*9,v*9));
                    float spray=Mathf.Clamp01(1-(r-edge)*3)*Mathf.Clamp01((r-edge)*20)*.3f*Mathf.PerlinNoise(u*7+2,v*7+9);
                    float ring=Mathf.Clamp01(1-Mathf.Abs(r-edge-.06f)*12)*.18f;
                    float alpha=Mathf.Clamp01(burn*.8f+spray+ring);
                    byte c=(byte)Mathf.Lerp(78,18,burn);
                    px[y*n+x]=new Color32(c,(byte)(c*.92f),(byte)(c*.85f),(byte)(alpha*255));
                }
                var t=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Firecracker scorch",wrapMode=TextureWrapMode.Clamp};t.SetPixels32(px);t.Apply(true,true);owned.Add(t);return t;
            }
            internal AudioSource Voice(bool loop)
            {
                var src=voices.FirstOrDefault(v=>!v.isPlaying&&v.clip==null);
                if(!src)
                {
                    if(voices.Count>=12)return null;
                    src=new GameObject("Firecracker voice").AddComponent<AudioSource>();src.transform.SetParent(owner,false);
                    src.playOnAwake=false;FestiveItemArt.ConfigureSound(src);voices.Add(src);
                }
                src.loop=loop;return src;
            }
            void Play(AudioClip clip,Vector3 at,float volume,float far,float pitch=1)
            {
                if(!clip)return;var src=Voice(false);if(!src)return;
                src.transform.position=at;src.clip=clip;src.volume=volume;src.pitch=pitch;
                // A crack carries: heard across the courtyard, falling off with distance (not the festive 12 m line).
                src.rolloffMode=AudioRolloffMode.Logarithmic;src.minDistance=2.5f;src.maxDistance=far;src.priority=96;
                src.Play();
            }
            void Echo(AudioClip clip,Vector3 at,float volume,float delay)
            {
                if(!clip)return;
                var e=echoes.FirstOrDefault(x=>!x.src.isPlaying);
                if(e.src==null)
                {
                    if(echoes.Count>=4)return;
                    var src=new GameObject("Firecracker echo").AddComponent<AudioSource>();src.transform.SetParent(owner,false);
                    src.playOnAwake=false;FestiveItemArt.ConfigureSound(src);
                    e=(src,src.gameObject.AddComponent<AudioLowPassFilter>());echoes.Add(e);
                }
                e.dull.cutoffFrequency=1900;
                e.src.transform.position=at;e.src.clip=clip;e.src.volume=volume;e.src.pitch=.97f;
                e.src.rolloffMode=AudioRolloffMode.Logarithmic;e.src.minDistance=4;e.src.maxDistance=55;
                e.src.PlayDelayed(delay);
            }
            internal void Fuse(FuseView f,ulong tick)
            {
                float burn=Mathf.Clamp01((tick>=f.Start?tick-f.Start:0)/(float)Mathf.Max(1,f.Until-f.Start));
                if(!f.Model){if(f.Hiss&&f.Hiss.isPlaying)f.Hiss.Pause();return;}
                float front=Mathf.Lerp(FuseTop,FuseBase,burn),q=(front-FuseBase)/(FuseTop-FuseBase);
                var tip=f.Model.transform.TransformPoint(FuseLean*q*q+Vector3.up*front);
                // The fuse's paper chars down to the front; the front glows (shader), sparks crawl with it.
                effects.PetardFuse(sparks,smoke,flash,tip,burn,ref f.Carry,ref f.Smoke,f.HasLast?f.Last:tip);
                f.Last=tip;f.HasLast=true;
                var art=shop?shop.art:null;art?.FuseHeat(f.Model,front,true);
                // A small tremble of the tube that grows as the powder nears.
                float shake=Mathf.Lerp(.4f,2.2f,burn*burn);
                f.Model.transform.localRotation=Quaternion.Euler(Random.Range(-shake,shake),Random.Range(-shake,shake),Random.Range(-shake,shake));
                if(f.Hiss&&hiss)
                {
                    if(f.Hiss.clip!=hiss){f.Hiss.clip=hiss;f.Hiss.loop=true;f.Hiss.timeSamples=Random.Range(0,hiss.samples);f.Hiss.Play();}
                    else if(!f.Hiss.isPlaying)f.Hiss.UnPause();
                    f.Hiss.transform.position=tip;f.Hiss.volume=Mathf.Lerp(.16f,.27f,burn);f.Hiss.pitch=Mathf.Lerp(.95f,1.12f,burn);
                }
            }
            internal void FuseOut(FuseView f)
            {
                if(f.Hiss){f.Hiss.Stop();f.Hiss.clip=null;}
                if(f.Model){f.Model.transform.localRotation=Quaternion.identity;shop?.art?.FuseHeat(f.Model,0,false);}
            }
            internal void Open(Vector3 at)
            {
                Play(tear,at,.42f,14);
                effects.PetardShreds(shreds,at,8,.6f);
            }
            internal void Bang(string kind,Vector3 at,int hand,bool mine,bool shovedMe,bool downedMe=false)
            {
                var listener=Camera.main?Camera.main.transform.position:at;
                float near=Vector3.Distance(listener,at);
                if(kind=="fizzle")
                {
                    Play(fizzle,at,.5f,18);
                    effects.PetardSmoke(smoke,at,6,.6f);
                    return;
                }
                if(kind=="thump")
                {
                    Play(thump,at,.75f,30);
                    effects.PetardSnow(snow,at);
                    effects.PetardSmoke(smoke,at,5,.5f);
                    Flash(at,1.4f);
                    return;
                }
                var clip=bangs.Length>0?bangs[Random.Range(0,bangs.Length)]:null;
                Play(clip,at,.95f,75,Random.Range(.94f,1.06f));
                // The slap off walls: later and duller the farther the walls are; under the hall's roof, sooner.
                bool indoors=Physics.Raycast(at+Vector3.up*.3f,Vector3.up,12,~0,QueryTriggerInteraction.Ignore);
                Echo(clip,at,indoors?.35f:.24f,indoors?.07f:.16f+Random.Range(0,.05f));
                Flash(at,5f);
                effects.PetardBang(sparks,embers,shreds,smoke,flash,at);
                Scorch(at);
                // Hearing dulls for a second for whoever was right by it (gentle: a low-pass, no whistle).
                // Knocked down by it (in one's hand or close by): the most, scaled by how close; deaf a little longer.
                if(near<3.2f||mine||downedMe){earsAge=mine||downedMe?-Mathf.Lerp(.45f,.15f,Mathf.Clamp01(near/1.6f)):Mathf.Lerp(0,.6f,near/3.2f);EnsureEars();}
                if(mine)Soot(.62f);else if(downedMe)Soot(Mathf.Lerp(.58f,.36f,Mathf.Clamp01(near/1.6f)));else if(shovedMe||near<1.2f)Soot(.3f);
            }
            void Flash(Vector3 at,float intensity)
            {
                var l=lights[nextLight];lightAge[nextLight]=0;nextLight=(nextLight+1)%lights.Length;
                l.transform.position=at+Vector3.up*.25f;l.intensity=intensity;l.enabled=true;
            }
            void Scorch(Vector3 at)
            {
                if(!Physics.Raycast(at+Vector3.up*.25f,Vector3.down,out var hit,.7f,~0,QueryTriggerInteraction.Ignore))return;
                if(hit.rigidbody&&!hit.rigidbody.isKinematic)return; // not on a prop that moves
                int i=nextScorch;nextScorch=(nextScorch+1)%scorches.Length;
                var go=scorches[i];
                if(!go)
                {
                    go=scorches[i]=new GameObject("Firecracker scorch");go.transform.SetParent(owner,false);
                    go.AddComponent<MeshFilter>().sharedMesh=quad;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=scorchMat;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
                }
                go.transform.SetPositionAndRotation(hit.point+hit.normal*.006f,Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(0,Random.Range(0,360f),0));
                go.transform.localScale=Vector3.one*Random.Range(.42f,.55f);
                go.SetActive(true);scorchAge[i]=0;Tint(go,1);
            }
            static readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
            static void Tint(GameObject go,float a){block.Clear();block.SetColor("_Color",new Color(1,1,1,a));go.GetComponent<MeshRenderer>().SetPropertyBlock(block);}
            void EnsureEars()
            {
                var listener=Object.FindObjectOfType<AudioListener>();if(!listener)return;
                if(!ears||ears.gameObject!=listener.gameObject)ears=listener.GetComponent<AudioLowPassFilter>()??listener.gameObject.AddComponent<AudioLowPassFilter>();
                ears.enabled=true;
            }
            void Soot(float strength)
            {
                if(!soot)
                {
                    var root=new GameObject("Firecracker soot",typeof(RectTransform),typeof(Canvas));root.transform.SetParent(owner,false);
                    var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=12;
                    soot=new GameObject("Soot",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();soot.transform.SetParent(root.transform,false);
                    var r=soot.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
                    soot.texture=SootTexture(owned);soot.raycastTarget=false;
                }
                soot.color=new Color(1,1,1,Mathf.Max(strength,soot.color.a));sootAge=0;soot.transform.parent.gameObject.SetActive(true);
            }
            static Texture2D SootTexture(List<Object> owned)
            {
                const int w=128,h=72;var px=new Color32[w*h];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    float u=(x+.5f)/w*2-1,v=(y+.5f)/h*2-1,r=Mathf.Sqrt(u*u*.8f+v*v);
                    float blot=.5f+.5f*Mathf.PerlinNoise(x*.09f,y*.09f);
                    float a=Mathf.Clamp01((r-.62f)*2.4f)*blot;
                    px[y*w+x]=new Color32(28,22,18,(byte)(a*255));
                }
                var t=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Firecracker soot",wrapMode=TextureWrapMode.Clamp};t.SetPixels32(px);t.Apply(false,true);owned.Add(t);return t;
            }
            internal void Frame()
            {
                float dt=Time.deltaTime;
                for(int i=0;i<lights.Length;i++)
                {
                    if(!lights[i].enabled)continue;
                    lightAge[i]+=dt;
                    // Full for ~2-3 frames, gone by a tenth of a second and a half.
                    float k=lightAge[i]<.045f?1:Mathf.Clamp01(1-(lightAge[i]-.045f)/.11f);
                    if(k<=0)lights[i].enabled=false;else if(lightAge[i]>=.045f)lights[i].intensity*=Mathf.Lerp(.55f,1,k);
                }
                for(int i=0;i<scorches.Length;i++)
                {
                    if(!scorches[i]||!scorches[i].activeSelf)continue;
                    scorchAge[i]+=dt;
                    if(scorchAge[i]>30)scorches[i].SetActive(false);else if(scorchAge[i]>22)Tint(scorches[i],1-(scorchAge[i]-22)/8);
                }
                if(ears&&ears.enabled)
                {
                    earsAge+=dt;
                    ears.cutoffFrequency=Mathf.Lerp(650,22000,Mathf.SmoothStep(0,1,earsAge/1.1f));
                    if(earsAge>1.1f){ears.cutoffFrequency=22000;ears.enabled=false;}
                }
                if(soot&&soot.transform.parent.gameObject.activeSelf)
                {
                    sootAge+=dt;var c=soot.color;c.a=Mathf.Max(0,c.a-dt*(sootAge<.6f?.15f:.55f));soot.color=c;
                    if(c.a<=0)soot.transform.parent.gameObject.SetActive(false);
                }
            }
            internal void Clear()
            {
                foreach(var l in lights)if(l)l.enabled=false;
                foreach(var s in scorches)if(s)s.SetActive(false);
                foreach(var v in voices)if(v){v.Stop();v.clip=null;}
                if(ears){ears.cutoffFrequency=22000;ears.enabled=false;}
                if(soot)soot.transform.parent.gameObject.SetActive(false);
                foreach(var ps in new[]{sparks,embers,shreds,smoke,snow,flash})ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    internal sealed partial class FestiveEffects
    {
        static readonly Color32 Soot=new Color32(150,146,140,255), Paper=new Color32(214,44,36,255), Kraft=new Color32(236,220,182,255);
        internal (ParticleSystem sparks,ParticleSystem embers,ParticleSystem shreds,ParticleSystem smoke,ParticleSystem snow,ParticleSystem flash) PetardLayers(Transform owner)
        {
            var sparks=Layer(owner,"Firecracker sparks",360);var embers=Layer(owner,"Firecracker embers",64);
            PrepareSparks(sparks,embers);
            var shreds=Layer(owner,"Firecracker paper",220);Dress(shreds,Ink.Paper,.55f,.22f);
            // Shreds come down and lie on the ground until they fade (one raycast a particle a few times a second).
            var c=shreds.collision;c.enabled=true;c.type=ParticleSystemCollisionType.World;c.mode=ParticleSystemCollisionMode.Collision3D;
            c.quality=ParticleSystemCollisionQuality.Low;c.dampen=.85f;c.bounce=.08f;c.lifetimeLoss=0;c.collidesWith=~0;
            var smoke=Layer(owner,"Firecracker smoke",96);Dress(smoke,Ink.Steam,-.03f,.12f);
            var r=smoke.GetComponent<ParticleSystemRenderer>();r.maxParticleSize=1.2f;
            var snow=Layer(owner,"Firecracker snow",80);Dress(snow,Ink.Flake,.5f,.2f);
            var flash=SparkCore(owner);flash.GetComponent<ParticleSystemRenderer>().maxParticleSize=2;
            var m=flash.main;m.simulationSpace=ParticleSystemSimulationSpace.World;m.maxParticles=16;
            return (sparks,embers,shreds,smoke,snow,flash);
        }
        // The fuse: fine sparks spitting off its burning front and a thread of smoke; a small glow on the front.
        internal void PetardFuse(ParticleSystem sparks,ParticleSystem smoke,ParticleSystem glow,Vector3 tip,float burn,ref float carry,ref float puff,Vector3 last)
        {
            float dt=Mathf.Min(Time.deltaTime,.1f);
            // In one's own hand (by the camera) the stretched sparks read as long streaks: there they are slower, shorter-lived
            // and do not inherit the swing of the hand (2.25 pass 2); in flight they still draw its path.
            var cam=Camera.main;bool close=cam&&(cam.transform.position-tip).sqrMagnitude<1.6f*1.6f;
            var inherit=dt>0&&!close?Vector3.ClampMagnitude((tip-last)/Mathf.Max(dt,.001f),10)*.4f:Vector3.zero;
            carry+=dt*Mathf.Lerp(42,70,burn);
            while(carry>=1)
            {
                carry--;
                // Trailing behind a cracker in flight, they draw its path.
                Emit(sparks,close?tip:Vector3.Lerp(last,tip,Random.value),Random.onUnitSphere*(close?R(.15f,.5f):R(.25f,1.1f))+Vector3.up*.25f+inherit,
                    Random.value<.7f?Color.white:Ivory,close?R(.003f,.005f):R(.004f,.008f),close?R(.05f,.11f):R(.07f,.2f));
            }
            puff+=dt*7;
            while(puff>=1){puff--;Emit(smoke,tip,Disk(.05f,R(.12f,.25f),.05f),new Color(.72f,.70f,.68f,.35f),R(.035f,.06f),R(.6f,1.1f),R(-40,40));}
            float pulse=.75f+.25f*Mathf.Sin(Time.time*31)*Mathf.Sin(Time.time*17);
            Emit(glow,tip,Vector3.zero,Color.Lerp(Amber,Color.white,.4f),R(.022f,.03f)*pulse,.05f);
        }
        internal void PetardBang(ParticleSystem sparks,ParticleSystem embers,ParticleSystem shreds,ParticleSystem smoke,ParticleSystem flash,Vector3 at)
        {
            Emit(flash,at,Vector3.zero,new Color(1,.93f,.78f),R(.65f,.8f),.07f);
            Emit(flash,at,Vector3.zero,Amber,R(.9f,1.1f),.12f);
            for(int i=0;i<90;i++)Emit(sparks,at,Random.onUnitSphere*R(1.8f,6.2f)+Vector3.up*.9f,Random.value<.6f?Color.white:Foil,R(.012f,.022f),R(.14f,.4f));
            for(int i=0;i<16;i++)Emit(embers,at,Random.onUnitSphere*R(.8f,2.6f)+Vector3.up*1.2f,Amber,R(.008f,.013f),R(.4f,.9f));
            PetardShreds(shreds,at,46,1f);
            PetardSmoke(smoke,at,13,1f);
        }
        internal void PetardShreds(ParticleSystem shreds,Vector3 at,int n,float power)
        {
            for(int i=0;i<n;i++)
                Emit(shreds,at+Random.insideUnitSphere*.03f,(Random.onUnitSphere+Vector3.up*.8f)*R(.6f,2.8f)*power,
                    i%5<3?Paper:i%5==3?Kraft:new Color32(40,34,30,255),R(.028f,.055f),R(6f,9f),R(-400,400));
        }
        internal void PetardSmoke(ParticleSystem smoke,Vector3 at,int n,float power)
        {
            // Drifts off with the night's breeze (the snowfall's way, east), rising and opening.
            var wind=new Vector3(.32f,0,.12f);
            for(int i=0;i<n;i++)
                Emit(smoke,at+Random.insideUnitSphere*.12f*power,Disk(.35f,R(.15f,.55f),.35f)*power+wind,
                    // Powder smoke is a dirty grey-brown: on white snow a pale puff disappears.
                    new Color(.36f,.33f,.30f,R(.55f,.75f)),R(.45f,.8f)*power,R(2.4f,4f),R(-30,30));
        }
        internal void PetardSnow(ParticleSystem snow,Vector3 at)
        {
            for(int i=0;i<34;i++)Emit(snow,at,(Random.onUnitSphere+Vector3.up*1.2f)*R(.6f,2f),i%3==0?Ice:Frost,R(.04f,.09f),R(.8f,1.6f),R(-90,90));
        }
    }
}
