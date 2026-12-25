using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// (2.30) The host's two hall switches (Server/src/host_hall.rs): the hall's voices turned down («делать тише всех,
    /// кто в главном зале») and the stage locked to the host and the DJ. The world decides both and says so in
    /// state.host_hall ({hush, stage_locked, stage_roles}); its absence (a world before 2.30) hides the desk's row.
    /// Hush: the world marks each hushed player's row with `hushed` (percent); every client turns that voice down here,
    /// with the host's own per-player gain (NativeCabaretVoice). Lock: the world keeps a kept-out body off the stage;
    /// the prediction runs the same fence (Fence, from NativeMotionPrediction), so nobody is pulled back at the edge.
    internal static class HostHall
    {
        static JObject State=>NativeCabaretClient.World?["host_hall"] as JObject;
        internal static bool Supported=>State!=null;
        internal static int Hush=>(int?)State?["hush"]??100;
        internal static bool Locked=>(bool?)State?["stage_locked"]==true;
        /// May I be on a locked stage (the world's STAGE_ALLOWED, sent along: host and DJ)?
        internal static bool Allowed(int actor){var roles=State?["stage_roles"] as JArray;string role=(string)StageRoles.Player(actor)?["role"]?["kind"]??"guest";return roles!=null&&roles.Any(r=>(string)r==role);}
        internal static bool KeptOut=>Supported&&Locked&&!Allowed(CabaretNetwork.Actor)&&!Karaoke.OnStageMe&&!PassMe;
        // (2.34.29) The host's stage passes (host_hall.rs stage_pass): host_hall.stage_passes, [{name, actor}] (actor null
        // while that one is away); absent on an older world, which hides the desk's pass controls.
        internal static JArray Passes=>State?["stage_passes"] as JArray;
        internal static bool PassesSupported=>Passes!=null;
        internal static bool Passed(int actor)=>actor!=0&&Passes?.Any(p=>p["actor"]!=null&&p["actor"].Type==JTokenType.Integer&&(int)p["actor"]==actor)==true;
        /// On the closed stage by a pass alone (not by a role, not as the singer): the pass taken back sets them down in the hall.
        internal static bool HeldByPass(int actor)
        {
            if(!Locked||!Passed(actor)||Allowed(actor)||(int?)Karaoke.Run?["actor"]==actor)return false;
            var p=StageRoles.Player(actor);if(p==null||p["wing"]!=null&&p["wing"].Type==JTokenType.Integer)return false;
            var at=StageRoles.V(p["position"])-CabaretPlugin.Origin;return at.y>-1&&at.y<HallTop&&OnStage(new Vector2(at.x,at.z));
        }
        internal static bool PassMe=>Passed(CabaretNetwork.Actor);
        internal static void Pass(int actor,bool on){if(!PassesSupported||actor==0)return;NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","stage_pass"},{"actor",actor},{"on",on}}}});}
        internal static void Unpass(string name){if(!PassesSupported||string.IsNullOrEmpty(name))return;NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","stage_pass"},{"name",name},{"on",false}}}});}
        // From the full row (snapshots and patches), not StageRoles.Mine: the adapter's own-state event 186 carries only a
        // fixed list of keys to compact clients, and `hushed` is not among them.
        // A row's `hushed` counts only while the hall is turned down: patches never remove a key, so a stale value stays
        // on the row after the host puts the hall back to 100 (the world then leaves the key out).
        internal static int HushOf(int actor)=>Hush>=100?100:(int?)StageRoles.Player(actor)?["hushed"]??100;
        internal static int MyHush=>HushOf(CabaretNetwork.Actor);
        internal static void Set(int level){if(!Supported)return;NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","hall_hush"},{"level",Mathf.Clamp(level,0,100)}}}});}
        internal static void Lock(bool on){if(!Supported)return;NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","stage_lock"},{"on",on}}}});}

        // ---- the voices: how loud a speaker is heard, gliding over a quarter of a second
        static readonly Dictionary<int,(float gain,float at)> heard=new Dictionary<int,(float,float)>();static float last;
        /// 1 as they are; the world's percent for somebody it has hushed (amplitude: 50 is -6 dB, 25 is -12 dB, 0 silent).
        /// Glides by the time since this speaker was last asked (a silent speaker is not asked every frame).
        internal static float VoiceGain(int actor)
        {
            float want=Mathf.Clamp01(HushOf(actor)*.01f),t=Time.unscaledTime;
            float now=heard.TryGetValue(actor,out var was)?Mathf.MoveTowards(was.gain,want,Mathf.Min(t-was.at,1f)*4f):want;heard[actor]=(now,t);
            if(t-last>30){last=t;foreach(var k in heard.Keys.ToArray())if(StageRoles.Player(k)==null)heard.Remove(k);}
            return now;
        }

        // ---- the stage: the same outline, margin and rule as host_hall.rs (STAGE_OUTLINE, stage_fence), map x/z
        internal static readonly Vector2[] Outline={
            new Vector2(-3.92f,7.33f),new Vector2(-3.92f,4.02f),new Vector2(-3.86f,3.838f),new Vector2(-3.68f,3.661f),new Vector2(-3.39f,3.495f),new Vector2(-3f,3.345f),new Vector2(-2.52f,3.216f),
            new Vector2(-1.96f,3.111f),new Vector2(-1.34f,3.033f),new Vector2(-.68f,2.986f),new Vector2(0f,2.97f),new Vector2(.68f,2.986f),new Vector2(1.34f,3.033f),new Vector2(1.96f,3.111f),
            new Vector2(2.52f,3.216f),new Vector2(3f,3.345f),new Vector2(3.39f,3.495f),new Vector2(3.68f,3.661f),new Vector2(3.86f,3.838f),new Vector2(3.92f,4.02f),new Vector2(3.92f,7.33f)};
        internal const float Margin=.3f;const float Back=7.33f,HallHalf=7.5f,HallTop=8f;
        static Vector2 Normal(int i){var d=Outline[i+1]-Outline[i];return new Vector2(d.y,-d.x).normalized;}
        static float Side(Vector2 p,int i)=>Vector2.Dot(p-Outline[i],Normal(i));
        internal static bool OnStage(Vector2 p){if(p.y>=Back)return false;for(int i=0;i<Outline.Length-1;i++)if(Side(p,i)>0)return false;return true;}
        internal static bool Fence(ref Vector2 p,ref Vector2 v)
        {
            bool moved=false;Vector2 n=Vector2.zero;
            if(OnStage(p)){int best=0;float s=float.MinValue;for(int i=0;i<Outline.Length-1;i++){float si=Side(p,i);if(si>s){s=si;best=i;}}n=Normal(best);p+=n*(Margin-s);moved=true;}
            float d=float.MaxValue;Vector2 c=Vector2.zero;
            for(int i=0;i<Outline.Length-1;i++){var a=Outline[i];var e=Outline[i+1]-a;float t=Mathf.Clamp01(Vector2.Dot(p-a,e)/e.sqrMagnitude);var q=a+e*t;float di=(p-q).magnitude;if(di<d){d=di;c=q;}}
            if(d<Margin-1e-4f&&d>1e-6f){n=(p-c)/d;p=c+n*Margin;moved=true;}
            if(!moved)return false;
            float inward=Vector2.Dot(v,n);if(inward<0)v-=n*inward;return true;
        }
        /// The prediction's fence for my own body (world position, its velocity): nothing unless the stage is locked
        /// to me and I am in the hall. A body already on the stage on foot is the world's to set down (a warp).
        internal static float PushedAt=-10;
        internal static void Fence(ref Vector3 position,ref Vector3 velocity,bool flying)
        {
            if(!KeptOut)return;var me=StageRoles.Mine;if(me==null||me["wing"]!=null&&me["wing"].Type!=JTokenType.Null||me["seat"]!=null&&me["seat"].Type!=JTokenType.Null||(bool?)me["riding"]==true)return;
            var local=position-CabaretPlugin.Origin;if(Mathf.Abs(local.x)>=HallHalf||Mathf.Abs(local.z)>=HallHalf||local.y<-1||local.y>=HallTop)return;
            var p=new Vector2(local.x,local.z);if(!flying&&OnStage(p))return;
            var v=new Vector2(velocity.x,velocity.z);if(!Fence(ref p,ref v))return;
            position=CabaretPlugin.Origin+new Vector3(p.x,local.y,p.y);velocity=new Vector3(v.x,velocity.y,v.y);PushedAt=Time.unscaledTime;
        }
    }

    /// What the two switches look like: the barrier round a locked stage (brass posts, red velvet rope, on the line where
    /// the world stops people), the badge for the hushed, and the game's own prompt line for the words at the rope.
    /// On the hall's root (map space). Two draw calls for the barrier, one small canvas for the badge.
    [DefaultExecutionOrder(16100)]
    internal sealed class HostHallView:MonoBehaviour
    {
        GameObject rope;readonly List<Object> owned=new List<Object>();float raised;Material brass,velvet;
        RectTransform badge;TextMeshProUGUI badgeText;CanvasGroup badgeFade;float badgeAlpha;int shownHush=100;
        int lastWarp=-1;bool wasNear;float nextPushWord;int passSeen=-1;float passLostAt=-10;
        /// The last word said on a card and when (the release probe reads them).
        internal static string LastNotice="";internal static float NoticeAt=-10;
        static readonly Color BrassGlow=new Color(.16f,.10f,.035f),VelvetGlow=new Color(.20f,.012f,.03f);
        void Update()
        {
            bool live=NativeCabaretClient.Viewing&&HostHall.Supported;
            bool locked=live&&HostHall.Locked;
            // The barrier rises out of the floor (0.45 s, eased) and sinks back.
            if(locked&&!rope)rope=BuildRope();
            if(rope)
            {
                raised=Mathf.MoveTowards(raised,locked?1:0,Time.unscaledDeltaTime/.45f);float e=raised*raised*(3-2*raised);
                if(rope.activeSelf!=(raised>0))rope.SetActive(raised>0);
                rope.transform.localScale=new Vector3(1,Mathf.Max(.001f,e),1);
                if(brass)brass.SetColor("_EmissionColor",BrassGlow*e);if(velvet)velvet.SetColor("_EmissionColor",VelvetGlow*e);
            }
            if(!live){if(badge)badge.gameObject.SetActive(false);shownHush=100;passSeen=-1;return;}
            // (2.34.29) My pass to the stage given or taken back: said once (not on the first state after a join).
            int pass=!HostHall.PassesSupported?-1:HostHall.PassMe?1:0;
            if(pass!=passSeen){if(passSeen==1&&pass==0)passLostAt=Time.unscaledTime;if(passSeen>=0&&pass>=0)Notice(pass==1?L.T("Ведущий пустил вас на сцену"):L.T("Ведущий забрал ваш пропуск на сцену"),pass==1?NoticeSound.News:NoticeSound.Trouble,"stage");passSeen=pass;}
            if(!badge)BuildBadge();
            // The badge: only for somebody the world has turned down, so nobody thinks their microphone broke. A change is
            // also said once on a card.
            int mine=HostHall.MyHush;
            if(mine!=shownHush)
            {
                if(mine<100)Notice(mine<=0?L.T("Ведущий выключил голоса в зале"):L.F("Ведущий сделал зал тише: голоса {0}%",mine),NoticeSound.News,"hush");
                else if(shownHush<100)Notice(L.T("Голоса в зале снова как обычно"),NoticeSound.News,"hush");
                shownHush=mine;
                badgeText.text=Karaoke.Phase=="singing"&&HostHall.Hush>=mine&&((int?)NativeCabaretClient.World?["host_hall"]?["host_hush"]??100)>mine?L.F("Караоке: зал тише, голоса {0}%",mine):mine<=0?L.T("Зал без голосов — так решил ведущий"):L.F("Ведущий приглушил зал: голоса {0}%",mine);
                badge.sizeDelta=new Vector2(badgeText.GetPreferredValues(badgeText.text).x+58,36);
            }
            badgeAlpha=Mathf.MoveTowards(badgeAlpha,mine<100&&!QuestConsole.DeskOpen?1:0,Time.unscaledDeltaTime*4);
            badgeFade.alpha=badgeAlpha;if(badge.gameObject.activeSelf!=(badgeAlpha>0))badge.gameObject.SetActive(badgeAlpha>0);
            // The words at the rope: pushing against it, or set down from the stage when it locked (or the role went).
            // (Whatever my role was a frame ago: the role and the set-down can come in one state.)
            var me=StageRoles.Mine;var at=StageRoles.V(me?["position"])-CabaretPlugin.Origin;var flat=new Vector2(at.x,at.z);var probe=flat;var still=Vector2.zero;
            int warp=(int?)me?["warp"]??-1;
            if(warp!=lastWarp){if(lastWarp>=0&&HostHall.KeptOut&&wasNear){Notice(Time.unscaledTime-passLostAt<2?L.T("Ведущий забрал ваш пропуск — вас проводили в зал"):L.T("Сцена закрыта ведущим — вас проводили в зал"),NoticeSound.Trouble,"stage");nextPushWord=Time.unscaledTime+4;}lastWarp=warp;}
            wasNear=me!=null&&Mathf.Abs(at.x)<7.5f&&Mathf.Abs(at.z)<7.5f&&(HostHall.OnStage(flat)||HostHall.Fence(ref probe,ref still));
            if(HostHall.KeptOut&&Time.unscaledTime-HostHall.PushedAt<.3f&&Time.unscaledTime>nextPushWord){Notice(L.T("Сцена закрыта ведущим"),NoticeSound.Trouble,"stage",3);nextPushWord=Time.unscaledTime+1.6f;}
        }
        static void Notice(string text,NoticeSound sound,string key,float seconds=5.5f)
        {
            LastNotice=text;NoticeAt=Time.unscaledTime;
            NoticeCards.Show(key=="hush"?NoticeIcon.Hush:sound==NoticeSound.Trouble?NoticeIcon.Barred:NoticeIcon.Stage,text,null,sound,key,seconds);
        }
        /// Top right, clear of the purse, the item slots and the prompt line: a dark plate, a speaker, one line.
        void BuildBadge()
        {
            var go=new GameObject("Host hall signs",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=5;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
            var plate=new GameObject("Hall hushed",typeof(RectTransform),typeof(Image),typeof(CanvasGroup));plate.layer=5;plate.transform.SetParent(go.transform,false);
            badge=(RectTransform)plate.transform;badge.anchorMin=badge.anchorMax=badge.pivot=new Vector2(1,1);badge.anchoredPosition=new Vector2(-18,-18);badge.sizeDelta=new Vector2(300,36);
            var back=plate.GetComponent<Image>();back.color=new Color(.07f,.05f,.09f,.78f);back.raycastTarget=false;
            badgeFade=plate.GetComponent<CanvasGroup>();badgeFade.alpha=0;badgeFade.blocksRaycasts=false;badgeFade.interactable=false;
            var edge=new GameObject("Edge",typeof(RectTransform),typeof(Image));edge.transform.SetParent(badge,false);var er=(RectTransform)edge.transform;
            er.anchorMin=new Vector2(0,0);er.anchorMax=new Vector2(0,1);er.pivot=new Vector2(0,.5f);er.sizeDelta=new Vector2(3,0);er.anchoredPosition=Vector2.zero;
            var ei=edge.GetComponent<Image>();ei.color=new Color(1f,.80f,.38f,.95f);ei.raycastTarget=false;
            var icon=new GameObject("Speaker",typeof(RectTransform),typeof(RawImage));icon.transform.SetParent(badge,false);var ir=(RectTransform)icon.transform;
            ir.anchorMin=ir.anchorMax=ir.pivot=new Vector2(0,.5f);ir.anchoredPosition=new Vector2(12,0);ir.sizeDelta=new Vector2(24,24);
            var raw=icon.GetComponent<RawImage>();raw.texture=SpeakerIcon();raw.color=new Color(1f,.86f,.5f);raw.raycastTarget=false;
            var text=new GameObject("Hall hushed text",typeof(RectTransform),typeof(TextMeshProUGUI));text.transform.SetParent(badge,false);var tr=(RectTransform)text.transform;
            tr.anchorMin=new Vector2(0,0);tr.anchorMax=new Vector2(1,1);tr.offsetMin=new Vector2(44,0);tr.offsetMax=new Vector2(-12,0);
            badgeText=text.GetComponent<TextMeshProUGUI>();var font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t.font)?.font;if(font)badgeText.font=font;
            badgeText.fontSize=19;badgeText.color=new Color(1f,.95f,.85f);badgeText.raycastTarget=false;badgeText.alignment=TextAlignmentOptions.MidlineLeft;
            badgeText.textWrappingMode=TextWrappingModes.NoWrap;badgeText.overflowMode=TextOverflowModes.Overflow;
            plate.SetActive(false);
        }
        /// A 32 px speaker with a slash, drawn once (the only texture the switches make).
        Texture2D SpeakerIcon()
        {
            const int n=32;var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Hall hushed speaker",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};owned.Add(tex);
            var px=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=x+.5f,v=y+.5f;bool on=false;
                if(u>=4&&u<=10&&v>=11&&v<=21)on=true;// the box
                if(u>=10&&u<=18&&Mathf.Abs(v-16)<=5+(u-10)*.85f)on=true;// the cone
                float r=Mathf.Sqrt((u-16)*(u-16)+(v-16)*(v-16));if(u>20&&r>=9&&r<=11.2f&&Mathf.Abs(v-16)<u-16)on=true;// one wave
                if(Mathf.Abs((u-3)-(v-3))<1.5f&&u>3&&u<29)on=true;// the slash
                px[y*n+x]=on?new Color32(255,255,255,255):new Color32(255,255,255,0);
            }
            tex.SetPixels32(px);tex.Apply(false,true);return tex;
        }
        /// Brass posts and a red velvet rope at waist height round the stage's front and sides, on the line where the
        /// world stops a body: the posts' centres 8 cm out from the lowest step, so a body held at the fence (centre 30 cm
        /// out, 20 cm wide) stands against them. A post at each end, at every bend of the steps' curve, ~1.2 m apart.
        GameObject BuildRope()
        {
            var root=new GameObject("Stage lock rope");root.transform.SetParent(transform,false);
            var line=new List<Vector3>();var o=HostHall.Outline;
            for(int i=0;i<o.Length;i++)
            {
                Vector2 n=i==0?Side(o[0],o[1]):i==o.Length-1?Side(o[i-1],o[i]):(Side(o[i-1],o[i])+Side(o[i],o[i+1])).normalized;
                var p=o[i]+n*.08f;if(i==0||i==o.Length-1)p.y=7.15f;line.Add(new Vector3(p.x,0,p.y));
            }
            float total=0;for(int i=1;i<line.Count;i++)total+=Vector3.Distance(line[i-1],line[i]);
            int spans=Mathf.Max(2,Mathf.RoundToInt(total/1.2f));var posts=new List<Vector3>();
            for(int k=0;k<=spans;k++)posts.Add(Along(line,total*k/spans));
            var postParts=new List<CombineInstance>();var ropeParts=new List<CombineInstance>();
            var cylinder=Primitive(PrimitiveType.Cylinder);var sphere=Primitive(PrimitiveType.Sphere);
            foreach(var p in posts)
            {
                postParts.Add(Part(cylinder,p+Vector3.up*.02f,Quaternion.identity,new Vector3(.26f,.02f,.26f)));// foot
                postParts.Add(Part(cylinder,p+Vector3.up*.07f,Quaternion.identity,new Vector3(.13f,.035f,.13f)));// collar
                postParts.Add(Part(cylinder,p+Vector3.up*.52f,Quaternion.identity,new Vector3(.065f,.45f,.065f)));// shaft
                postParts.Add(Part(cylinder,p+Vector3.up*.93f,Quaternion.identity,new Vector3(.11f,.03f,.11f)));// cup
                postParts.Add(Part(sphere,p+Vector3.up*1.0f,Quaternion.identity,Vector3.one*.12f));// knob
            }
            for(int k=0;k<spans;k++)
            {
                const int pieces=8;
                for(int j=0;j<pieces;j++)
                {
                    Vector3 Rope(float t){var q=Vector3.Lerp(posts[k],posts[k+1],t);q.y=.9f-.13f*4*t*(1-t);return q;}
                    var a=Rope(j/(float)pieces);var b=Rope((j+1)/(float)pieces);var mid=(a+b)*.5f;var d=b-a;
                    ropeParts.Add(Part(cylinder,mid,Quaternion.FromToRotation(Vector3.up,d.normalized),new Vector3(.055f,d.magnitude*.5f+.008f,.055f)));
                }
            }
            brass=QuestReplaceKit.Lit(new Color(.86f,.64f,.30f),.75f,.62f,BrassGlow,owned);
            velvet=QuestReplaceKit.Lit(new Color(.70f,.07f,.11f),0,.32f,VelvetGlow,owned);
            int tris=Merge(root.transform,"Posts",postParts,brass)+Merge(root.transform,"Velvet",ropeParts,velvet);
            Debug.Log("[Starlight Cabaret] Stage lock barrier: "+posts.Count+" posts, "+total.ToString("F1")+" m of rope, "+tris+" triangles, 2 draw calls");
            root.SetActive(false);return root;
        }
        static Vector2 Side(Vector2 a,Vector2 b){var d=b-a;return new Vector2(d.y,-d.x).normalized;}
        static Vector3 Along(List<Vector3> line,float at){for(int i=1;i<line.Count;i++){float l=Vector3.Distance(line[i-1],line[i]);if(at<=l||i==line.Count-1)return Vector3.Lerp(line[i-1],line[i],l>0?Mathf.Clamp01(at/l):0);at-=l;}return line[line.Count-1];}
        Mesh Primitive(PrimitiveType type){var go=GameObject.CreatePrimitive(type);var mesh=go.GetComponent<MeshFilter>().sharedMesh;Destroy(go);return mesh;}
        static CombineInstance Part(Mesh mesh,Vector3 at,Quaternion turn,Vector3 scale)=>new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(at,turn,scale)};
        int Merge(Transform parent,string name,List<CombineInstance> parts,Material material)
        {
            var mesh=new Mesh{name="Stage lock "+name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.CombineMeshes(parts.ToArray(),true,true);mesh.RecalculateBounds();owned.Add(mesh);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=true;
            return mesh.triangles.Length/3;
        }
        void OnDestroy(){foreach(var o in owned)if(o)Destroy(o);owned.Clear();}
    }
}
