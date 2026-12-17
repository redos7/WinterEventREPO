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
        internal static bool KeptOut=>Supported&&Locked&&!Allowed(CabaretNetwork.Actor);
        // From the full row (snapshots and patches), not StageRoles.Mine: the adapter's own-state event 186 carries only a
        // fixed list of keys to compact clients, and `hushed` is not among them.
        internal static int MyHush=>(int?)StageRoles.Player(CabaretNetwork.Actor)?["hushed"]??100;
        internal static void Set(int level){if(!Supported)return;NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","hall_hush"},{"level",Mathf.Clamp(level,0,100)}}}});}
        internal static void Lock(bool on){if(!Supported)return;NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","stage_lock"},{"on",on}}}});}

        // ---- the voices: how loud a speaker is heard, gliding over a quarter of a second
        static readonly Dictionary<int,float> heard=new Dictionary<int,float>();static float last;
        /// 1 as they are; the world's percent for somebody it has hushed (amplitude: 50 is -6 dB, 25 is -12 dB, 0 silent).
        internal static float VoiceGain(int actor)
        {
            int percent=(int?)StageRoles.Player(actor)?["hushed"]??100;float want=Mathf.Clamp01(percent*.01f);
            if(!heard.TryGetValue(actor,out float now))now=want;
            now=Mathf.MoveTowards(now,want,Time.unscaledDeltaTime*4f);heard[actor]=now;
            if(Time.unscaledTime-last>30){last=Time.unscaledTime;foreach(var k in heard.Keys.ToArray())if(StageRoles.Player(k)==null)heard.Remove(k);}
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

    /// What the two switches look like: the rope round a locked stage, the small sign for the hushed, the word at the
    /// rope. On the hall's root (map space). Two draw calls for the rope (brass posts, velvet), one canvas, two lines.
    [DefaultExecutionOrder(16100)]
    internal sealed class HostHallView:MonoBehaviour
    {
        GameObject rope;readonly List<Object> owned=new List<Object>();TextMeshProUGUI sign,word;float wordUntil;string wordText="";int lastWarp=-1;bool wasNear;
        void Update()
        {
            bool live=NativeCabaretClient.Viewing&&HostHall.Supported;
            bool locked=live&&HostHall.Locked;
            if(locked&&!rope)rope=BuildRope();
            if(rope&&rope.activeSelf!=locked)rope.SetActive(locked);
            if(!live){if(sign)sign.enabled=false;if(word)word.enabled=false;return;}
            if(!sign)BuildHud();
            // The sign: only for somebody the world has turned down, so nobody thinks their microphone broke.
            int mine=HostHall.MyHush;
            sign.text=mine>=100?"":mine<=0?L.T("Ведущий выключил голоса в зале"):L.F("Ведущий сделал зал тише: голоса {0}%",mine);
            sign.enabled=mine<100&&!QuestConsole.DeskOpen;
            // The word at the rope: pushing against it, or set down from the stage when it locked (or the role went).
            // (Whatever my role was a frame ago: the role and the set-down can come in one state.)
            var me=StageRoles.Mine;var at=StageRoles.V(me?["position"])-CabaretPlugin.Origin;var flat=new Vector2(at.x,at.z);var probe=flat;var still=Vector2.zero;
            int warp=(int?)me?["warp"]??-1;
            if(warp!=lastWarp){if(lastWarp>=0&&HostHall.KeptOut&&wasNear)Say(L.T("Сцена закрыта ведущим — вас проводили в зал"),4);lastWarp=warp;}
            wasNear=me!=null&&Mathf.Abs(at.x)<7.5f&&Mathf.Abs(at.z)<7.5f&&(HostHall.OnStage(flat)||HostHall.Fence(ref probe,ref still));
            if(HostHall.KeptOut&&Time.unscaledTime-HostHall.PushedAt<.3f&&Time.unscaledTime>wordUntil-1.2f)Say(L.T("Сцена закрыта ведущим"),2);
            word.text=wordText;word.enabled=Time.unscaledTime<wordUntil&&!QuestConsole.DeskOpen;
        }
        void Say(string text,float seconds){wordText=text;wordUntil=Time.unscaledTime+seconds;}
        void BuildHud()
        {
            var go=new GameObject("Host hall signs",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=5;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
            var font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t.font)?.font;
            sign=Label(go.transform,"Hall hushed",font,15,new Color(.9f,.83f,.65f,.85f),new Vector2(1,0),new Vector2(-24,116),TextAlignmentOptions.BottomRight);// above the purse's coins (bottom right, up to ~100)
            word=Label(go.transform,"Stage closed",font,20,new Color(1f,.86f,.62f),new Vector2(.5f,0),new Vector2(0,150),TextAlignmentOptions.Bottom);
        }
        static TextMeshProUGUI Label(Transform parent,string name,TMP_FontAsset font,float size,Color colour,Vector2 anchor,Vector2 at,TextAlignmentOptions align)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent,false);var t=go.GetComponent<TextMeshProUGUI>();
            if(font)t.font=font;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.alignment=align;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;
            t.outlineWidth=.18f;t.outlineColor=new Color32(0,0,0,200);
            var r=t.rectTransform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=at;r.sizeDelta=new Vector2(900,30);t.enabled=false;return t;
        }
        /// Brass posts and a sagging red velvet rope 15 cm outside the stage's lowest step, round its front and sides.
        GameObject BuildRope()
        {
            var root=new GameObject("Stage lock rope");root.transform.SetParent(transform,false);
            var line=new List<Vector3>();var o=HostHall.Outline;
            for(int i=0;i<o.Length;i++)
            {
                Vector2 n=i==0?Side(o[0],o[1]):i==o.Length-1?Side(o[i-1],o[i]):(Side(o[i-1],o[i])+Side(o[i],o[i+1])).normalized;
                var p=o[i]+n*.15f;if(i==0||i==o.Length-1)p.y=7.2f;line.Add(new Vector3(p.x,0,p.y));
            }
            // Posts about every 1.3 m along the edge, the ends included.
            float total=0;for(int i=1;i<line.Count;i++)total+=Vector3.Distance(line[i-1],line[i]);
            int spans=Mathf.Max(2,Mathf.RoundToInt(total/1.3f));var posts=new List<Vector3>();
            for(int k=0;k<=spans;k++)posts.Add(Along(line,total*k/spans));
            var postParts=new List<CombineInstance>();var ropeParts=new List<CombineInstance>();
            var cylinder=Primitive(PrimitiveType.Cylinder);var sphere=Primitive(PrimitiveType.Sphere);
            foreach(var p in posts)
            {
                postParts.Add(Part(cylinder,p+Vector3.up*.45f,Quaternion.identity,new Vector3(.05f,.45f,.05f)));
                postParts.Add(Part(cylinder,p+Vector3.up*.015f,Quaternion.identity,new Vector3(.2f,.015f,.2f)));
                postParts.Add(Part(sphere,p+Vector3.up*.93f,Quaternion.identity,Vector3.one*.085f));
            }
            for(int k=0;k<spans;k++)
            {
                const int pieces=6;
                for(int j=0;j<pieces;j++)
                {
                    Vector3 Rope(float t){var q=Vector3.Lerp(posts[k],posts[k+1],t);q.y=.84f-.2f*4*t*(1-t);return q;}
                    var a=Rope(j/(float)pieces);var b=Rope((j+1)/(float)pieces);var mid=(a+b)*.5f;var d=b-a;
                    ropeParts.Add(Part(cylinder,mid,Quaternion.FromToRotation(Vector3.up,d.normalized),new Vector3(.035f,d.magnitude*.5f+.006f,.035f)));
                }
            }
            Merge(root.transform,"Posts",postParts,QuestReplaceKit.Lit(new Color(.78f,.6f,.3f),.8f,.55f,Color.black,owned));
            Merge(root.transform,"Velvet",ropeParts,QuestReplaceKit.Lit(new Color(.42f,.04f,.07f),0,.18f,new Color(.05f,0,.005f),owned));
            return root;
        }
        static Vector2 Side(Vector2 a,Vector2 b){var d=b-a;return new Vector2(d.y,-d.x).normalized;}
        static Vector3 Along(List<Vector3> line,float at){for(int i=1;i<line.Count;i++){float l=Vector3.Distance(line[i-1],line[i]);if(at<=l||i==line.Count-1)return Vector3.Lerp(line[i-1],line[i],l>0?Mathf.Clamp01(at/l):0);at-=l;}return line[line.Count-1];}
        Mesh Primitive(PrimitiveType type){var go=GameObject.CreatePrimitive(type);var mesh=go.GetComponent<MeshFilter>().sharedMesh;Destroy(go);return mesh;}
        static CombineInstance Part(Mesh mesh,Vector3 at,Quaternion turn,Vector3 scale)=>new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(at,turn,scale)};
        void Merge(Transform parent,string name,List<CombineInstance> parts,Material material)
        {
            var mesh=new Mesh{name="Stage lock "+name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.CombineMeshes(parts.ToArray(),true,true);mesh.RecalculateBounds();owned.Add(mesh);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=true;
        }
        void OnDestroy(){foreach(var o in owned)if(o)Destroy(o);owned.Clear();}
    }
}
