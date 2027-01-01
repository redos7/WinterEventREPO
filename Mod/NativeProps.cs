using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using UnityEngine;
namespace StarlightCabaret
{
    // Server-simulated props, presented through the game's own grab system.
    //
    // Each prop is a stock PhysGrabObject, so the stock grabber aims at it, draws
    // its beam and runs push/pull and rotation input exactly as in any level. The
    // native room has no player host: the Rust server plays the part the host
    // plays in an ordinary multiplayer game. The local body is therefore kept
    // kinematic and follows the server's pose, like a non-host client's copy,
    // while the grabber's own grab point, pull point and target orientation are
    // reported to the server, which applies the stock forces itself.
    [DefaultExecutionOrder(15500)]
    internal sealed class NativeProps : MonoBehaviour
    {
        sealed class Item
        {
            internal GameObject Root;internal Rigidbody Body;internal PhysGrabObject Grab;internal Collider Collider;internal bool Pushable;
            // The newest pose the server sent, as of its tick; how fast it went and turned from the one before (Span seconds earlier).
            internal Vector3 ToPosition;internal Quaternion ToRotation=Quaternion.identity;internal ulong Tick;internal int Holder,Holders;internal bool Asleep,Placed;
            internal Vector3 Velocity,Spin,Raw;internal bool Falling,HandInterval;internal float Span;
            // Drawn: the base pose (Remote, or the Hand's own) plus what is left of the last correction, fading.
            internal Vector3 Offset,Shown;internal Quaternion Twist=Quaternion.identity,ShownRotation=Quaternion.identity;
            // Even repeated identical server poses can accumulate roundoff in
            // this product. A near-identity twist skips the smoothing step.
            internal void CorrectTurn(Quaternion before, Quaternion after)
            {
                Twist=(Twist*before*Quaternion.Inverse(after)).normalized;
            }
            internal int Index;internal bool Festive;internal string Kind,Type;internal Vector3 Size;internal float Mass;internal Renderer Plain;internal bool Modelled;internal Transform Tag;
            // A pin it turns on (Server/src/hinge.rs; the lodge's door, a hung lantern): its prediction keeps to it as the server does.
            internal Hinge Pin;
            internal float Friction=.6f,Restitution=.1f;
        }
        static NativeProps instance;
        static readonly AccessTools.FieldRef<PhysGrabber,PhysGrabObject> Grabbed=AccessTools.FieldRefAccess<PhysGrabber,PhysGrabObject>("grabbedPhysGrabObject");
        static readonly AccessTools.FieldRef<PhysGrabber,Quaternion> Turned=AccessTools.FieldRefAccess<PhysGrabber,Quaternion>("physRotation");
        static readonly Color[] Wrapping={new Color(.62f,.09f,.10f),new Color(.07f,.33f,.22f),new Color(.10f,.20f,.45f),new Color(.78f,.62f,.25f),new Color(.45f,.13f,.38f),new Color(.80f,.80f,.76f)};
        Item[] items=Array.Empty<Item>();
        readonly Dictionary<Collider,Item> byCollider=new Dictionary<Collider,Item>();
        readonly HashSet<PhysGrabObjectImpactDetector> impacts=new HashSet<PhysGrabObjectImpactDetector>();
        internal static bool Owns(PhysGrabObjectImpactDetector detector)=>instance&&instance.impacts.Contains(detector);
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        string built;ulong appliedFull;JArray appliedFrom;int sent=-1;bool sharedHold;float sentAt,nextDrop,throwing;
        internal static int Count=>instance?instance.items.Length:0;
        /// The prop the local player holds and the server agrees they hold, or -1.
        internal static int InHand=>instance&&instance.sent>=0&&Mine()==instance.sent?instance.sent:-1;
        /// A prop that brings its own model (a drink): where it is, how tall, and its plain shape put out of sight.
        internal static Transform Claim(int index,out float height)
        {
            height=0;if(!instance||index<0||index>=instance.items.Length||!instance.items[index].Root)return null;
            var item=instance.items[index];item.Modelled=true;if(item.Plain)item.Plain.enabled=false;height=item.Size.y;return item.Root.transform;
        }
        /// One of the bar's blank glasses has become a glass of this height and width (the world gives its body the same cylinder as it comes out).
        internal static void Shape(int index,float half,float radius)
        {
            if(!instance||(uint)index>=(uint)instance.items.Length)return;var item=instance.items[index];if(item.Kind!=BarGlasses.Prop||!item.Collider)return;
            var scale=new Vector3(radius*2,half,radius*2);if(item.Collider.transform.localScale==scale)return;item.Collider.transform.localScale=scale;item.Size=new Vector3(scale.x,scale.y*2,scale.z);
        }
        /// Where a prop is drawn, and whether it lies still. False: it is not to be seen.
        internal static bool Drawn(int index,out Transform at,out bool asleep,out int holder)
        {
            at=null;asleep=false;holder=0;if(!instance||(uint)index>=(uint)instance.items.Length)return false;var item=instance.items[index];if(!item.Placed||!item.Root||!item.Root.activeSelf)return false;
            at=item.Root.transform;asleep=item.Asleep;holder=item.Holders>0?item.Holder:0;return true;
        }
        /// Where a prop is drawn (null before the props are built): the mail rush letters its tags on it (2.25), the stall
        /// (StallDressing) feels things thrown into it.
        internal static Transform RootOf(int index)=>instance&&index>=0&&index<instance.items.Length&&instance.items[index].Root?instance.items[index].Root.transform:null;
        /// What kind of thing a prop is ("" before the props are built).
        /// Where a prop is drawn now (2.25: the curling stone whose turn it is).
        internal static bool Where(int index,out Vector3 at){at=default;if(!instance||index<0||index>=instance.items.Length||!instance.items[index].Root)return false;at=instance.items[index].Root.transform.position;return true;}
        internal static string KindOf(int index)=>instance&&index>=0&&index<instance.items.Length?instance.items[index].Kind??"":"";
        internal static bool HeldBy(int index,int actor)=>instance&&index>=0&&index<instance.items.Length&&instance.items[index].Holders>0&&instance.items[index].Holder==actor;
        internal static bool Held(int index)=>instance&&index>=0&&index<instance.items.Length&&instance.items[index].Holders>0;
        /// A lump of snow where it is drawn, its radius and whether somebody holds it (for the marks it leaves in the snow).
        internal static bool Lump(int index,out Vector3 at,out float radius,out bool held)
        {
            at=default;radius=0;held=false;if(!instance||index<0||index>=instance.items.Length)return false;var item=instance.items[index];
            if(item.Kind!="snow_lump"||!item.Placed||!item.Root||!item.Root.activeInHierarchy)return false;
            at=item.Root.transform.position;radius=instance.LumpRadius(index);held=item.Holders>0;return radius>0;
        }
        /// A prop that stands fast for now (a lump of snow in a snowman): prediction treats it as a wall, not as a thing to shove aside.
        internal static void Firm(int index,bool firm){if(instance&&index>=0&&index<instance.items.Length)instance.items[index].Pushable=!firm;}
        internal sealed class Hinge{internal Vector3 At,Axis,HomeP;internal Quaternion HomeQ;internal float Min,Max,Drag,Bounce;}
        static Hinge ReadHinge(JObject h)
        {
            if(h==null)return null;
            Vector3 V(JToken t)=>new Vector3((float)t[0],(float)t[1],(float)t[2]);
            var home=(JArray)h["home"];var turn=(JArray)h["home_rotation"];if(home==null||turn==null)return null;
            return new Hinge{At=V(h["anchor"]),Axis=V(h["axis"]).normalized,HomeP=V(home),HomeQ=new Quaternion((float)turn[0],(float)turn[1],(float)turn[2],(float)turn[3]).normalized,
                Min=(float)h["min"]*Mathf.Deg2Rad,Max=(float)h["max"]*Mathf.Deg2Rad,Drag=(float)h["drag"],Bounce=(float)h["bounce"]};
        }
        /// hinge.rs props_hinge: what a step left of the body's motion, reduced to the turn about the pin with the same angular
        /// momentum about it, kept within its range, and the pose and velocities set back on the circle round the pin.
        static void Pin(Hinge h,Vector3 inertia,float mass,ref Vector3 p,ref Quaternion q,ref Vector3 v,ref Vector3 w)
        {
            var u=h.Axis;var arm0=h.HomeP-h.At;var radial=arm0-u*Vector3.Dot(arm0,u);
            var local=Quaternion.Inverse(q)*u;float own=inertia.x*local.x*local.x+inertia.y*local.y*local.y+inertia.z*local.z*local.z;
            float total=Mathf.Max(own+mass*radial.sqrMagnitude,1e-4f);
            var rel=q*Quaternion.Inverse(h.HomeQ);float angle=2*Mathf.Atan2(Vector3.Dot(new Vector3(rel.x,rel.y,rel.z),u),rel.w);
            if(angle>Mathf.PI)angle-=2*Mathf.PI;else if(angle<-Mathf.PI)angle+=2*Mathf.PI;
            float spin=(own*Vector3.Dot(w,u)+mass*Vector3.Dot(Vector3.Cross(p-h.At,v),u))/total;
            // The server disables free fall on a hinge and applies gravity about the pin after contact.
            var lever=Quaternion.AngleAxis(angle*Mathf.Rad2Deg,u)*radial;
            float torque=Vector3.Dot(Vector3.Cross(lever,Gravity*mass),u);
            spin+=torque/total*Tick;
            spin*=Mathf.Max(0,1-h.Drag*Tick);
            if(angle<=h.Min){angle=h.Min;if(spin<0)spin=-spin*h.Bounce;}else if(angle>=h.Max){angle=h.Max;if(spin>0)spin=-spin*h.Bounce;}
            if(Mathf.Abs(spin)<.04f&&Mathf.Abs(torque)<.05f*mass)spin=0;
            var turn=Quaternion.AngleAxis(angle*Mathf.Rad2Deg,u);
            p=h.At+turn*arm0;q=(turn*h.HomeQ).normalized;v=Vector3.Cross(u*spin,turn*arm0);w=u*spin;
        }
        // The home pin identifies a fixture even at the end of its swing.
        // Before the first pose, every new prop overlaps the venue origin.
        internal Transform MountedAt(string kind,Vector3 anchor)
        {
            foreach(var item in items)
                if(item.Kind==kind && item.Placed && item.Root && item.Root.activeInHierarchy &&
                   item.Pin!=null && (item.Pin.At-anchor).sqrMagnitude<.01f*.01f)
                    return item.Root.transform;
            return null;
        }

        /// Where the prop of a kind closest to a point is right now.
        internal static bool Nearest(string kind,Vector3 to,out Vector3 at)
        {
            at=default;if(!instance)return false;float best=float.MaxValue;
            foreach(var item in instance.items){if(item.Kind!=kind||!item.Root)continue;float d=(item.Root.transform.position-to).sqrMagnitude;if(d<best){best=d;at=item.Root.transform.position;}}
            return best<float.MaxValue;
        }
        /// Prediction walks through the sides of pushable props: the server lets a walking player shove them aside, so treating them as walls would stall the local view until the correction arrives. Their tops still carry weight.
        internal static bool Yields(Collider collider,Vector3 normal)=>instance&&collider&&instance.byCollider.TryGetValue(collider,out var item)&&item.Pushable&&(normal.y<.5f||item.Pin!=null);
        // A loose plank can cover snow. Ignore the player's own body and
        // snow lumps, which probe the ground below themselves for tracks.
        internal static bool CoversGround(Collider collider)
            => instance && instance.byCollider.TryGetValue(collider, out var item) && item.Kind != "snow_lump";
        internal static bool SupportsJump(Collider collider)
        {
            if(!instance||!instance.byCollider.TryGetValue(collider,out var item))return true;
            return item.Holders==0&&instance.sent!=item.Index&&(item.Asleep||item.Velocity.y>=-1f);
        }
        // (Nor is anything on a pin stood on: a door's narrow top, met from inside it as one shoved through, lifted the walker on to it and on through the roof.)
        void Awake(){instance=this;}
        void OnDestroy(){if(instance==this)instance=null;Clear();}
        void Clear()
        {
            foreach(var item in items)if(item.Root)Destroy(item.Root);
            foreach(var o in owned)if(o)Destroy(o);
            owned.Clear();items=Array.Empty<Item>();byCollider.Clear();impacts.Clear();built=null;sent=-1;sharedHold=false;appliedFull=0;appliedFrom=null;hand.Reset();clocked=false;aimFrame=-1;
        }
        /// (2.34.40) The stock grab script puts whatever hangs under a prop on the props' layer as it starts. While the hall wakes
        /// a kind at a time (HallStaging) a prop's dress (a cup, a cord, a log) may come just after that: put there too.
        static readonly string[] DressNames={"Tripo drink","Model ","Route cord","Route model","Quest photo card"};
        internal static void SettleLayers()
        {
            if(!instance)return;int layer=LayerMask.NameToLayer("PhysGrabObject");
            foreach(Transform prop in instance.transform)
                if(prop.name.StartsWith("Native prop ",StringComparison.Ordinal))
                    foreach(Transform dress in prop)if(dress.gameObject.layer==0&&Array.Exists(DressNames,n=>dress.name.StartsWith(n,StringComparison.Ordinal)))dress.gameObject.layer=layer;
        }
        /// (2.34.40) a prop a step while the loading screen is up (HallStaging), all at once in play
        System.Collections.IEnumerator BuildSteps(string source)
        {
            Clear();built=source;
            // (As many as the prop stream can name: Observe.)
            var defs=Many(JArray.Parse(source));if(defs.Count>PropFrame.Most)throw new InvalidOperationException("Too many props");
            var list=new List<Item>();
            yield return null;
            for(int i=0;i<defs.Count;i++){list.Add(Create(i,(JObject)defs[i]));yield return null;}
            items=list.ToArray();
        }
        /// One that is said once for many alike (the bar's blank glasses: `times`), as many times.
        static List<JToken> Many(JArray said){var all=new List<JToken>();foreach(var d in said)for(int n=(int?)d["times"]??1;n>0;n--)all.Add(d);return all;}
        Item Create(int index,JObject def)
        {
            string kind=(string)def["kind"]??"prop";var shape=(JObject)def["shape"];string type=(string)shape["type"];
            // Inactive while assembled: the stock components read each other in Awake.
            var root=new GameObject("Native prop "+index+" • "+kind);root.SetActive(false);root.transform.SetParent(transform,false);
            var body=root.AddComponent<Rigidbody>();body.mass=Mathf.Clamp((float?)def["mass"]??1,.25f,500);body.isKinematic=true;body.useGravity=false;
            // The stock object expects both; it switches the transform view off by itself outside PUN rooms.
            root.AddComponent<PhotonView>();root.AddComponent<PhotonTransformView>();
            PrimitiveType primitive;Vector3 scale;
            if(type=="box"){var s=(JArray)shape["size"];primitive=PrimitiveType.Cube;scale=new Vector3((float)s[0],(float)s[1],(float)s[2]);}
            else if(type=="sphere"){primitive=PrimitiveType.Sphere;scale=Vector3.one*((float)shape["radius"]*2);}
            else if(type=="capsule"){float r=(float)shape["radius"],h=(float)shape["half_height"];primitive=PrimitiveType.Capsule;scale=new Vector3(r*2,h+r,r*2);}
            else if(type=="cylinder"){float r=(float)shape["radius"],h=(float)shape["half_height"];primitive=PrimitiveType.Cylinder;scale=new Vector3(r*2,h,r*2);}
            else throw new InvalidOperationException("Unknown prop shape "+type);
            var visual=GameObject.CreatePrimitive(primitive);visual.name="Body";visual.transform.SetParent(root.transform,false);visual.transform.localScale=scale;
            var collider=visual.GetComponent<Collider>();
            if(primitive==PrimitiveType.Cylinder){DestroyImmediate(collider);var mesh=visual.AddComponent<MeshCollider>();mesh.sharedMesh=visual.GetComponent<MeshFilter>().sharedMesh;mesh.convex=true;collider=mesh;}
            visual.layer=LayerMask.NameToLayer("PhysGrabObject");visual.tag="Phys Grab Object";visual.AddComponent<PhysGrabObjectCollider>();
            var renderer=visual.GetComponent<Renderer>();renderer.sharedMaterial=kind=="log"?FireWorld.Bark():Look(kind,index,scale); /* 2.25 firewood (fire.rs) */renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            // 2.25: the snowman's dressing and the curling stones carry a few more parts (QuestSnowman.cs, QuestCurling.cs).
            if(kind.StartsWith("snowman_",StringComparison.Ordinal))QuestSnowman.Decorate(kind,root.transform,scale,owned);
            else if(kind.StartsWith("curling_",StringComparison.Ordinal))QuestCurling.Decorate(kind,root.transform,scale,owned);
            var grab=root.AddComponent<PhysGrabObject>();var impact=root.AddComponent<PhysGrabObjectImpactDetector>();
            // A prefab would carry these serialized; a component added in code has null events and throws on its first contact.
            foreach(var field in typeof(PhysGrabObjectImpactDetector).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic))
                if(field.FieldType==typeof(UnityEngine.Events.UnityEvent)&&field.GetValue(impact)==null)field.SetValue(impact,new UnityEngine.Events.UnityEvent());
            var festive=kind.StartsWith("festive_",StringComparison.Ordinal);
            if(festive||kind=="snow_lump"||kind==BarGlasses.Prop)renderer.forceRenderingOff=true; // A collider only. FestiveItemArt / Snowmen / BarGlasses own the mesh.
            var item=new Item{Index=index,Festive=festive,Root=root,Body=body,Grab=grab,Collider=collider,Pushable=(bool?)def["pushable"]!=false,Kind=kind,Type=type,Size=scale,Mass=body.mass,Plain=renderer};item.Pin=ReadHinge(def["hinge"] as JObject);if(item.Pin!=null){item.Pin.At=transform.TransformPoint(item.Pin.At);item.Pin.HomeP=transform.TransformPoint(item.Pin.HomeP);item.Pin.Axis=transform.TransformDirection(item.Pin.Axis).normalized;item.Pin.HomeQ=transform.rotation*item.Pin.HomeQ;}
            if(def["mat"] is JArray mat&&mat.Count==2){item.Friction=(float)mat[0];item.Restitution=(float)mat[1];}
            else if(kind=="snow_lump"){item.Friction=.9f;item.Restitution=.02f;}
            if(type=="capsule"||type=="cylinder")item.Size=new Vector3(scale.x,scale.y*2,scale.z);
            // A weight says what it weighs: the scale puzzle is arithmetic, not guesswork.
            if(kind=="weight")
            {
                var tag=new GameObject("Mass").AddComponent<TMPro.TextMeshPro>();tag.transform.SetParent(root.transform,false);tag.transform.localPosition=Vector3.up*(item.Size.y/2+.16f);
                var font=Resources.FindObjectsOfTypeAll<TMPro.TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);if(font)tag.font=font;
                tag.rectTransform.sizeDelta=new Vector2(.7f,.22f);tag.alignment=TMPro.TextAlignmentOptions.Center;tag.enableAutoSizing=true;tag.fontSizeMin=.3f;tag.fontSizeMax=2.2f;tag.color=new Color(1f,.9f,.6f);tag.text=((float?)def["mass"]??1).ToString("0.0")+L.T(" кг");item.Tag=tag.transform;
            }
            // The cellar's one lantern is the room's light: it is carried, set down and fought over.
            if(kind=="lantern")
            {
                var flame=new GameObject("Lantern flame").AddComponent<Light>();flame.transform.SetParent(root.transform,false);flame.transform.localPosition=Vector3.up*.05f;
                flame.type=LightType.Point;flame.color=new Color(1f,.74f,.42f);flame.range=6.5f;flame.intensity=2.1f;flame.shadows=LightShadows.None;
            }
            byCollider[collider]=item;impacts.Add(impact);
            return item;
        }
        static readonly Dictionary<string,(string asset,Color tint)> Models=new Dictionary<string,(string,Color)>
        {
            {"gift",("gift_parcel",Color.white)},{"trunk",("travel_trunk",Color.white)},{"chest",("travel_trunk",Color.white)},{"keg",("oak_keg",Color.white)},{"crate",("wooden_crate",Color.white)},
            {"weight",("brass_weight",Color.white)},{"plank",("wooden_plank",Color.white)},
            {"gear_1",("brass_gear",Color.white)},{"gear_2",("brass_gear",Color.white)},{"gear_3",("brass_gear",Color.white)},{"gear_4",("brass_gear",Color.white)},
            {"food_cheese",("cheese_wheel",Color.white)},{"food_bread",("bread_loaf",Color.white)},{"food_pumpkin",("pumpkin",Color.white)},{"food_fish",("fish_board",Color.white)},{"food_flour",("flour_sack",Color.white)},
            {"book_red",("book_stack",new Color(1f,.42f,.38f))},{"book_green",("book_stack",new Color(.5f,.95f,.55f))},{"book_blue",("book_stack",new Color(.5f,.65f,1f))},{"book_gold",("book_stack",new Color(1f,.85f,.4f))},
            {"lantern",("storm_lantern",Color.white)},
            // 2.25: the curling stones are granite with coloured handles (generated models); the guard is a darkened red one.
            {"curling_red",("curling_stone_red",Color.white)},{"curling_blue",("curling_stone_blue",Color.white)},{"curling_guard",("curling_stone_red",new Color(.42f,.42f,.45f))},
            {"parcel_red",("mail_parcel",new Color(1f,.42f,.38f))},{"parcel_green",("mail_parcel",new Color(.5f,.95f,.55f))},{"parcel_blue",("mail_parcel",new Color(.5f,.65f,1f))},{"parcel_gold",("mail_parcel",new Color(1f,.85f,.4f))},
        };
        // The wing's model file is decoded a little after the level appears; swap the plain shapes for the generated models when it is there.
        void Dress()
        {
            var wing=QuestWing.Instance;if(!wing||!wing.Ready)return;
            foreach(var item in items)
            {
                if(item.Modelled||!item.Root)continue;item.Modelled=true;
                if(!Models.TryGetValue(item.Kind,out var model))continue;
                var fitted=wing.PropModel(model.asset,item.Size,item.Root.transform,model.tint);
                if(fitted&&item.Plain)item.Plain.enabled=false;
                if(fitted&&item.Kind.StartsWith("curling_",StringComparison.Ordinal))QuestCurling.FitStone(fitted,item.Size,item.Root.transform);
            }
        }
        // Wrapped parcels, snowballs, kegs, banded trunks and crates; anything else is plain brass-grey.
        Material Look(string kind,int index,Vector3 scale)
        {
            var material=new Material(Shader.Find("Standard"));owned.Add(material);
            Color main=new Color(.55f,.53f,.5f);float smooth=.25f;Color ribbon=Color.clear;
            if(kind=="gift"){main=Wrapping[index%Wrapping.Length];ribbon=index%2==0?new Color(.86f,.72f,.32f):new Color(.92f,.92f,.9f);smooth=.45f;}
            else if(kind.StartsWith("snowman_",StringComparison.Ordinal)){main=QuestSnowman.PropColor(kind);smooth=.25f;}
            else if(kind.StartsWith("curling_",StringComparison.Ordinal)){main=QuestCurling.PropColor(kind);smooth=.55f;}
            else if(kind.StartsWith("snow",StringComparison.Ordinal)){main=new Color(.93f,.95f,.98f);smooth=.1f;}
            else if(kind=="keg"||kind=="log"){main=new Color(.36f,.22f,.12f);smooth=.2f;}
            else if(kind=="crate"){main=new Color(.47f,.33f,.19f);ribbon=new Color(.30f,.20f,.11f);smooth=.15f;}
            else if(kind.StartsWith("book_",StringComparison.Ordinal)){main=kind=="book_red"?new Color(.7f,.12f,.1f):kind=="book_green"?new Color(.12f,.45f,.2f):kind=="book_blue"?new Color(.15f,.3f,.7f):new Color(.8f,.62f,.2f);smooth=.3f;}
            else if(kind.StartsWith("food_",StringComparison.Ordinal)){main=kind=="food_cheese"?new Color(.92f,.74f,.25f):kind=="food_pumpkin"?new Color(.9f,.45f,.1f):kind=="food_fish"?new Color(.6f,.68f,.72f):kind=="food_flour"?new Color(.86f,.82f,.72f):new Color(.7f,.48f,.25f);smooth=.15f;}
            else if(kind=="lantern"){main=new Color(.75f,.58f,.25f);smooth=.5f;}
            else if(kind=="trunk"){main=new Color(.20f,.11f,.08f);ribbon=new Color(.62f,.48f,.2f);smooth=.35f;}
            if(ribbon.a>0)
            {
                // A ribbon cross on every face of the parcel.
                var texture=new Texture2D(64,64,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,name="Prop wrapping"};owned.Add(texture);
                var pixels=new Color32[64*64];
                for(int y=0;y<64;y++)for(int x=0;x<64;x++){bool band=Mathf.Abs(x-31.5f)<5||Mathf.Abs(y-31.5f)<5;float shade=.92f+.08f*Mathf.Sin((x+y)*.9f);pixels[y*64+x]=band?(Color32)ribbon:(Color32)(main*shade);}
                texture.SetPixels32(pixels);texture.Apply(true);material.mainTexture=texture;material.color=Color.white;
            }
            else material.color=main;
            material.SetFloat("_Glossiness",smooth);material.SetFloat("_Metallic",0);
            return material;
        }
        void Accept(int index,Vector3 position,Quaternion rotation,int holder,int holders,bool asleep,ulong tick)
        {
            if(index<0||index>=items.Length)return;var item=items[index];
            if(item.Placed&&tick<=item.Tick)
            {
                // Reliable snapshots and independent streams can cross. An old pose must never move the
                // world base, but the hand can still match it to an unprocessed historical ACK.
                if(tick<item.Tick&&hand.Index==index)hand.Sample(this,new Motion(tick,position,rotation,Vector3.zero,Vector3.zero,holder,holders,asleep,false),false);
                return;
            }
            // What is on screen before this sample stays on screen; the difference fades (Present).
            bool shown=item.Placed&&hand.Index!=index;Vector3 wasAt=default;Quaternion wasTurned=Quaternion.identity;
            // An observer may receive several ticks after a long render frame. A stop should
            // converge from the last image that was actually drawn.
            bool stopped=shown&&asleep&&!item.Asleep&&item.Root&&item.Root.activeSelf;
            if(shown&&!stopped)Remote(item,out wasAt,out wasTurned);
            bool jump=!item.Placed||Vector3.Distance(item.ToPosition,position)>2;
            // A lump of snow on the move put away in an instant (back in stock, fixed under the ground) has broken: its burst is
            // shown with it going, not with the room's state a fifth of a second later (Snowmen.EarlyBreak; the server's own puff
            // for it is then not shown again). (One lain still a minute melts away the same way: that one was not moving.)
            if(jump&&item.Placed&&asleep&&!item.Asleep&&holders==0&&item.Holders==0&&item.Kind=="snow_lump"&&Snowmen.StateOf(index)==1)
            {
                // Only the server puff distinguishes a large lump bursting into
                // powder on a throw or sprint dive from a split into smaller lumps.
                float radius=LumpRadius(index);
                if(radius<.17f||!NativeCabaretClient.Implements("snow_impact"))
                    Snowmen.EarlyBreak(index,hand.Index==index?item.ToPosition:item.Shown,item.Velocity,radius,0,false);
            }
            // How fast it goes and turns, from this pose and the one before it: what carries the picture forward to now.
            // (Not across a long gap: the 1 s repetition of a prop at rest, or a pose from before a bounce.)
            Vector3 velocity=Vector3.zero,spin=Vector3.zero,raw=Vector3.zero;bool falling=false;float span=(tick-item.Tick)/NativeCabaretClient.TickHz;
            if(!jump&&!asleep&&span<=.2f)
            {
                // (A difference of two poses is the speed halfway between them; it is brought up to the newer one by how that
                // speed was changing from the pair before.)
                raw=(position-item.ToPosition)/span;bool paired=item.Raw!=Vector3.zero&&item.Span>0&&item.Span<=.2f;
                var change=paired?(raw-item.Raw)/((span+item.Span)/2):Vector3.zero;
                (rotation*Quaternion.Inverse(item.ToRotation)).ToAngleAxis(out float angle,out var axis);if(angle>180)angle-=360;
                if(Mathf.Abs(angle)>.01f&&!float.IsNaN(axis.x)&&!float.IsInfinity(axis.x))spin=axis*(angle*Mathf.Deg2Rad/span);
                // Thrown and in the air: it is drawn falling as it goes.
                falling=holders==0&&item.Holders==0&&!item.Asleep&&paired&&change.y<-6;
                velocity=raw+(falling?Gravity:Vector3.ClampMagnitude(change,20))*(span/2);
                // Settling, it is not carried anywhere: what is left is the millimetre the poses are rounded to.
                if(raw.sqrMagnitude<.0025f&&spin.sqrMagnitude<.0025f){velocity=spin=raw=Vector3.zero;falling=false;}
            }
            // NP01 and whole snapshots have no body velocity. Only infer it over a short, continuous interval
            // with the same holder(s). A grab, release, warp or long gap is not a velocity sample.
            bool continuous=!jump&&!asleep&&!item.Asleep&&span>0&&span<=.12f&&holder==item.Holder&&holders==item.Holders
                &&raw.sqrMagnitude<=PropMaxSpeed*PropMaxSpeed&&spin.sqrMagnitude<=PropMaxSpin*PropMaxSpin;
            // A lone displacement can be a teleport, snap or a contact inside the interval. Require a
            // second compatible interval before using a pose derivative as the authoritative velocity.
            bool infer=continuous&&item.HandInterval&&(raw-item.Raw).sqrMagnitude<=4&&(spin-item.Spin).sqrMagnitude<=4;
            item.HandInterval=continuous;
            item.ToPosition=position;item.ToRotation=rotation;item.Tick=tick;item.Holder=holder;item.Holders=holders;item.Asleep=asleep;item.Placed=true;
            item.Velocity=velocity;item.Spin=spin;item.Falling=falling;item.Span=span;item.Raw=raw;
            if(hand.Index==index){hand.Sample(this,new Motion(tick,position,rotation,raw,spin,holder,holders,asleep,infer),jump);return;}
            if(jump||!shown){item.Offset=Vector3.zero;item.Twist=Quaternion.identity;return;}
            if(stopped){item.Offset=item.Shown-position;item.Twist=(item.ShownRotation*Quaternion.Inverse(rotation)).normalized;return;}
            Remote(item,out var nowAt,out var nowTurned);
            item.Offset+=wasAt-nowAt;item.CorrectTurn(wasTurned,nowTurned);
        }
        /// Event188 NP01: moving props between full snapshots (the numbers past 255: PropFrame.cs).
        internal static void Observe(byte[] frame,ulong epoch)
        {
            var self=instance;if(!self||frame.Length<22||BitConverter.ToUInt32(frame,0)!=0x3130504e||BitConverter.ToUInt64(frame,4)!=epoch)return;
            int count=PropFrame.Entries(frame[21]);if(count>PropFrame.EntriesMost||frame.Length!=22+count*24||PropFrame.Props(frame[20],frame[21])!=self.items.Length)return;
            ulong tick=BitConverter.ToUInt64(frame,12);Clock(tick);
            for(int o=22;o<frame.Length;o+=24)
            {
                var position=new Vector3(BitConverter.ToSingle(frame,o+4),BitConverter.ToSingle(frame,o+8),BitConverter.ToSingle(frame,o+12));
                var rotation=new Quaternion(BitConverter.ToInt16(frame,o+16)/32767f,BitConverter.ToInt16(frame,o+18)/32767f,BitConverter.ToInt16(frame,o+20)/32767f,BitConverter.ToInt16(frame,o+22)/32767f);
                float norm=rotation.x*rotation.x+rotation.y*rotation.y+rotation.z*rotation.z+rotation.w*rotation.w;
                if(float.IsNaN(position.x+position.y+position.z)||float.IsInfinity(position.x+position.y+position.z)||norm<.9f||norm>1.1f)return;
                self.Accept(PropFrame.Index(frame[o],frame[o+1]),position,rotation.normalized,BitConverter.ToUInt16(frame,o+2),PropFrame.Holders(frame[o+1]),PropFrame.Asleep(frame[o+1]),tick);
            }
        }
        // The server's clock as seen from here: arrival time less the sample's tick, at its smallest (the sample that came
        // quickest). It creeps up 3 ms a second so that a drift of the two clocks or a slower route is followed too. The
        // server's ticks can also fall behind the wall clock for good (a room with nobody in it stops; a long stall drops
        // ticks): when every sample of two whole seconds came 30 ms or more after the estimate, it steps up to the
        // quickest of them. Begun again with every room (Clear): a room left empty for a while, or a restarted world,
        // would otherwise have everybody's props drawn the most ahead for hours.
        // (The motion datagrams, event 185, feed it too: the others on foot are drawn by it, NativeGuestView.)
        static double clock,clockAt,low=double.MaxValue,lowSince;static bool clocked;
        // The stage screen's clock (TickNow): the quickest arrival only, creeping 3 ms a second, raised only when a whole
        // 10 s went by later than it by a quarter second. The props' clock above follows each 2 s window, so a client whose
        // frames run slow for a while (a seek's decoding) draws the playhead up to a quarter second late (measured 270 ms).
        static double screenClock,screenClockAt,screenLow=double.MaxValue,screenLowSince;static bool screenClocked;
        // One-shot effects need actual packet dispatch times. A long frame can put
        // unscaledTime (frame start) tens of milliseconds before the packet arrived.
        static double eventClock,eventSample,eventLow,eventLowSince;
        // Props cap extrapolation at 100 ms of transit. A scheduled effect
        // must instead account for the trip the confirmation actually took.
        static double EventTransit(int roundTripMs)=>Math.Min(.30,Math.Max(0,roundTripMs)*.0005);
        static void ObserveEventClock(double arrival,double offset)
        {
            if(!clocked||arrival-eventSample>2)
            {
                eventClock=eventLow=offset;eventLowSince=arrival;
            }
            else
            {
                // Hold the fastest sample through a burst of queued frames. The
                // window below handles larger changes in the world's tick rate.
                eventClock=Math.Min(offset,eventClock+(arrival-eventSample)*.0005);
                eventLow=Math.Min(eventLow,offset);
                // When the world drops ticks, recover from a sustained shift.
                // A single queued batch after a local hitch cannot move the clock.
                if(arrival-eventLowSince>=2)
                {
                    if(eventLow>eventClock+.03)eventClock=eventLow;
                    eventLow=double.MaxValue;eventLowSince=arrival;
                }
            }
            eventSample=arrival;
        }
        internal static double PresentationTime(ulong tick,double buffer)
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if(!clocked||now-eventSample>2)return now;
            double transit=EventTransit(NativeCabaretClient.Client?.LoadBalancingPeer?.RoundTripTime??0);
            return Math.Min(now,eventClock+tick/(double)NativeCabaretClient.TickHz-transit)+buffer;
        }
        // Shared by the train and the stall cat. Filter arrival jitter once per
        // motion frame and include the estimated travel time to this client.
        static readonly StallCatClock motionClock=new StallCatClock();
        internal static double MotionTickNow()=>motionClock.Now(Time.realtimeSinceStartupAsDouble,NativeCabaretClient.TickHz);
        // The transport averages ping over many seconds. A change of link
        // would first shift the whole light show, then slide it back. Filter
        // fresh transit samples together with their arrivals for room effects.
        static double roomOffset,roomSample,roomJoined;
        internal static double RoomTickNow()=>clocked?(Time.realtimeSinceStartupAsDouble-roomOffset)*NativeCabaretClient.TickHz:-1;
        static void ObserveRoomClock(double now,double offset,int transitMs)
        {
            double target=offset-EventTransit(transitMs);
            double elapsed=now-roomSample, error=target-roomOffset;
            if(!clocked || elapsed>1 || Math.Abs(error)>.3){
                roomOffset=target;
                roomJoined=now;
            }else{
                // A new ping can trail a change in packet delay by a few frames.
                // Settle quickly on join, then correct at most 8 ms per second.
                double limit=elapsed*(now-roomJoined<1?.15:.008);
                roomOffset+=Math.Max(-limit,Math.Min(limit,error*(1-Math.Exp(-elapsed*3))));
            }
            roomSample=now;
        }
        internal static void ClockReset(){clocked=false;screenClocked=false;motionClock.Reset();if(instance)instance.hand.Reset();}
        internal static void Clock(ulong tick)
        {
            double arrival=Time.realtimeSinceStartupAsDouble;
            if(!clocked)motionClock.Reset();
            var peer=NativeCabaretClient.Client?.LoadBalancingPeer;
            int average=peer?.RoundTripTime??0, latest=peer?.LastRoundTripTime??0;
            motionClock.Observe(tick,arrival,NativeCabaretClient.TickHz,average);
            double offset=arrival-tick/(double)NativeCabaretClient.TickHz;
            // Zero is a valid measurement on a local network.
            ObserveRoomClock(arrival,offset,latest);
            ObserveEventClock(arrival,offset);
            double now=Time.unscaledTimeAsDouble,seen=now-tick/(double)NativeCabaretClient.TickHz,crept=clock+(now-clockAt)*.003;
            if(!clocked){low=double.MaxValue;lowSince=now;}
            clock=!clocked||seen<crept?seen:crept;clockAt=now;clocked=true;
            low=Math.Min(low,seen);
            if(now-lowSince>=2){if(low>clock+.03){clock=low;clockAt=now;}low=double.MaxValue;lowSince=now;}
            double screenCrept=screenClock+(now-screenClockAt)*.003;
            if(!screenClocked){screenLow=double.MaxValue;screenLowSince=now;}
            screenClock=!screenClocked||seen<screenCrept?seen:screenCrept;screenClockAt=now;screenClocked=true;
            screenLow=Math.Min(screenLow,seen);
            if(now-screenLowSince>=10){if(screenLow>screenClock+.25){screenClock=screenLow;screenClockAt=now;}screenLow=double.MaxValue;screenLowSince=now;}
        }
        /// How old the server's pose of this tick is by now: since the server had it, and the way here (half a round trip).
        internal static float Age(ulong tick)=>clocked?SampleDelay(tick)+Transit():0;
        static float Transit()=>Mathf.Clamp((NativeCabaretClient.Client?.LoadBalancingPeer?.RoundTripTime??0)/2000f,0,.1f);
        static float SampleDelay(ulong tick)
        {
            double now=Time.unscaledTimeAsDouble,crept=clock+(now-clockAt)*.003;
            return (float)Math.Max(0,now-crept-tick/(double)NativeCabaretClient.TickHz);
        }
        /// The server's tick now as far as this client can tell (fractional), -1 before the first sample: the stage
        /// screen's playhead runs on it (ScreenVideo).
        internal static double TickNow()
        {
            if(!screenClocked)return -1;double now=Time.unscaledTimeAsDouble,crept=screenClock+(now-screenClockAt)*.003;
            float rtt=NativeCabaretClient.Client?.LoadBalancingPeer?.RoundTripTime??0;
            return (now-crept+Mathf.Clamp(rtt/2000f,0,.1f))*NativeCabaretClient.TickHz;
        }
        const float MostAhead=.2f;
        /// Where the server has a prop now, as far as this client can tell: its newest pose carried forward by its speed and
        /// spin for as long as that pose is old (instead of drawn a sample behind it). A thrown one falls as it goes and stops
        /// at what it would hit. One at rest is exactly where the server has it.
        void Remote(Item item,out Vector3 position,out Quaternion rotation)
        {
            position=item.ToPosition;rotation=item.ToRotation;
            // The pans are kinematic. Their undersides travel through the floor
            // by design. Use the normal pose smoothing without predicting a
            // fall or pushing either pan out of its shaft during collision checks.
            if(item.Kind=="scale_pan"||item.Asleep||(item.Velocity==Vector3.zero&&item.Spin==Vector3.zero))return;
            // Compensate normal transit and one observed sample interval at full speed.
            // If the next sample is overdue, progressively limit additional travel to one interval.
            float interval=Mathf.Clamp(item.Span,Tick,.06f),delay=clocked?SampleDelay(item.Tick):0;
            if(delay>interval){float late=delay-interval;delay=interval+interval*late/(interval+late);}
            float t=clocked?Mathf.Min(Transit()+delay,MostAhead):0;
            var velocity=item.Velocity;
            if(item.Falling)position+=Gravity*(t*t/2);
            position+=velocity*t;
            float turn=Mathf.Min(item.Spin.magnitude*t*Mathf.Rad2Deg,25);
            if(turn>.01f)rotation=Quaternion.AngleAxis(turn,item.Spin.normalized)*rotation;
            if((position-item.ToPosition).sqrMagnitude>4e-6f){var none=Vector3.zero;position=Clear(item,item.ToPosition,position,rotation,ref none,out _);}
        }
        void Base(Item item,out Vector3 position,out Quaternion rotation)
        {
            if(hand.Index>=0&&items[hand.Index]==item)
            {
                hand.Pose(out position,out rotation);
                // Clip the fraction before the next simulation step without changing the hand.
                var none=Vector3.zero;
                if(item.Collider)Sweep(item,hand.Position,ref position,rotation,item.Collider.transform.lossyScale,Solids(),ref none);
            }
            else Remote(item,out position,out rotation);
        }
        // Draws every prop: its base pose plus what is left of the last correction (a tenth of a second to fade).
        void Present()
        {
            float movingFade=Mathf.Exp(-Time.unscaledDeltaTime/.1f),restFade=Mathf.Exp(-Time.unscaledDeltaTime/.035f);
            foreach(var item in items)
            {
                if(!item.Placed||!item.Root)continue;
                Base(item,out var position,out var rotation);
                float fade=item.Asleep&&(hand.Index<0||items[hand.Index]!=item)?restFade:movingFade;
                if(item.Offset!=Vector3.zero){item.Offset*=fade;if(item.Offset.sqrMagnitude<1e-8f)item.Offset=Vector3.zero;}
                if(item.Twist!=Quaternion.identity){item.Twist=Quaternion.Slerp(Quaternion.identity,item.Twist,fade);if(Quaternion.Angle(item.Twist,Quaternion.identity)<.01f)item.Twist=Quaternion.identity;}
                position+=item.Offset;rotation=(item.Twist*rotation).normalized;
                if(position==item.Shown&&rotation==item.ShownRotation)continue;
                item.Shown=position;item.ShownRotation=rotation;
                if(item.Root.activeSelf)item.Root.transform.SetPositionAndRotation(position,rotation);
            }
        }
        void Update()
        {
            if(!NativeCabaretClient.Active){if(items.Length>0)Clear();return;}
            string source=NativeCabaretClient.Client.CurrentRoom.CustomProperties["native_prop_defs"] as string;
            if(source!=built)
            {
                if(string.IsNullOrEmpty(source))Clear();
                else HallStaging.Run(BuildSteps(source),"props",e=>{Debug.LogWarning("[Native Cabaret] Props unavailable: "+e.GetType().Name+" "+e.Message);Clear();built=source;});
            }
            if(items.Length==0)return;
            // Whole snapshots carry every prop: the state for a late arrival and the repair for lost datagrams.
            // Each is applied once, and as of its own tick. (Patches move the room's tick on and leave this list
            // as the last whole snapshot had it: taken again with every patch, as it was, it put whatever had
            // moved since and come to rest back where that snapshot had it, until the prop stream's next
            // repetition, a second later, and then again.)
            var world=NativeCabaretClient.World;
            if(world?["props"] is JArray all&&all.Count==items.Length&&world["tick"]!=null)
            {
                if(!ReferenceEquals(all,appliedFrom))
                {
                    appliedFrom=all;ulong tick=(ulong?)world["props_tick"]??(ulong)world["tick"];
                    appliedFull=tick;
                    for(int i=0;i<all.Count;i++)
                    {
                        var p=(JArray)all[i];int flags=(int)p[8];
                        Accept(i,new Vector3((float)p[0],(float)p[1],(float)p[2]),new Quaternion((float)p[3],(float)p[4],(float)p[5],(float)p[6]).normalized,(int)p[7],flags>>1,(flags&1)!=0,tick);
                    }
                }
            }
            SyncGrab();
            SampleAim();
            hand.Advance(this,Time.unscaledDeltaTime);
            Present();Dress();
            if(Camera.main)foreach(var item in items)if(item.Tag)item.Tag.rotation=Quaternion.LookRotation(item.Tag.position-Camera.main.transform.position,Vector3.up);
        }
        // Each guest has its own grip, including when the local player holds the same object.
        // Follow the displayed pose, so smoothing a network correction moves both ends together.
        internal static bool TryGrip(int actor,int prop,out Vector3 worldPoint)
        {
            worldPoint=default;
            var self=instance;
            if(!self||(uint)prop>=(uint)self.items.Length)return false;
            var item=self.items[prop];
            if(!item.Placed||!item.Root||!item.Root.activeInHierarchy)return false;
            var player=NativeCabaretClient.PlayerRow(actor);
            if((int?)player?["grab"]!=prop)return false;
            // Older worlds report only the prop index. The centre is a safe fallback.
            var grip=StageRoles.V(player["grip"]);
            worldPoint=item.Root.transform.TransformPoint(grip);
            return true;
        }
        internal static bool Shared(int prop)=>instance&&(uint)prop<(uint)instance.items.Length&&instance.items[prop].Holders>1;
        // The stock body would otherwise simulate locally the moment the level finished generating. The picture itself
        // is placed every frame (Present); the kinematic body is kept with it for the grabber's aim and the walk.
        void FixedUpdate()
        {
            var snow=NativeCabaretClient.World?["snow"] as JObject;
            var lumps=snow?["lumps"] as JArray;
            int first=(int?)snow?["first"]??-1;
            foreach(var item in items)
            {
                if(!item.Root)continue;
                // Item ownership and transforms travel on separate channels. Wait for a pose at least
                // as new as the take or purchase before enabling a collider at its world location.
                var unit=item.Festive?FestiveShop.WorldItem(item.Index):null;
                int slot=item.Index-first;
                bool waiting=item.Kind=="snow_lump"&&(first<0||lumps==null||slot<0||slot>=lumps.Count||!SnowReady(item,lumps[slot] as JArray));
                waiting|=item.Kind==BarGlasses.Prop&&!(item.Placed&&BarGlasses.Out(item.Index,out ulong since)&&item.Tick>=since);
                if(waiting||item.Festive&&(unit==null||item.Tick<((ulong?)unit["world_tick"]??0)))
                {
                    if(item.Root.activeSelf)
                    {
                        var grabber=PhysGrabber.instance;
                        if(grabber&&grabber.grabbed&&Grabbed(grabber)==item.Grab)
                        {grabber.OverrideGrab(null,0f);grabber.ReleaseObject(-1);}
                        item.Root.SetActive(false);
                    }
                    continue;
                }
                if(item.Placed&&!item.Root.activeSelf)
                {
                    Base(item,out var position,out var rotation);item.Shown=position;item.ShownRotation=rotation.normalized;
                    item.Root.transform.SetPositionAndRotation(position,item.ShownRotation);item.Root.SetActive(true);
                    // PhysGrabObject.Awake enables interpolation. Present already draws the pose each frame.
                    item.Body.interpolation=RigidbodyInterpolation.None;
                }
                if(!item.Root.activeSelf)continue;
                item.Grab.OverrideKinematic(.5f);item.Body.isKinematic=true;
                if(Vector3.Distance(item.Body.position,item.Shown)>2){item.Body.position=item.Shown;item.Body.rotation=item.ShownRotation;}
                else{item.Body.MovePosition(item.Shown);item.Body.MoveRotation(item.ShownRotation);}
            }
        }
        // Mirror the stock grabber's state to the server, and the server's refusal back to the grabber.
        void SyncGrab()
        {
            LateSpare();
            var grabber=PhysGrabber.instance;int held=-1;
            if(grabber&&grabber.grabbed)
            {
                var target=Grabbed(grabber);
                if(target)for(int i=0;i<items.Length;i++)if(items[i].Grab==target){held=i;break;}
            }
            if(held!=sent)
            {
                // (A throw lets go on the server by itself.)
                if(sent>=0&&Mine()==sent&&Time.unscaledTime>throwing&&!FestiveShop.CupComing(sent)){NativeCabaretClient.PropAction(new JObject{{"action","prop_release"}});nextDrop=Time.unscaledTime+.4f;}
                // Let go: the throw the server will give it, given here too, and its flight followed (only if the server had it
                // in this hand: a grab it never confirmed has nothing to throw).
                if(sent>=0&&hand.Index==sent)hand.Release(this,!Shared(sent)&&(Mine()==sent||hand.Confirmed));
                sharedHold=held>=0&&items[held].Holders>0;
                if(held>=0)
                {
                    var point=grabber.physGrabPoint.position;NativeCabaretClient.PropAction(new JObject{{"action","prop_grab"},{"prop",held},{"point",new JArray(point.x,point.y,point.z)}});sentAt=Time.unscaledTime;
                    if(hand.Index>=0)hand.End(this,true);
                    // Taken in hand: from now on it is simulated here (unless somebody else has it too).
                    var item=items[held];
                    if(item.Root.activeSelf&&item.Holders==0)PredictHold(item,point);
                }
                sent=held;
                // Which way it faces, seen from its holder: a cup keeps that and nothing else of how it was taken (Pulling).
                if(held>=0&&IsCup(items[held])&&Camera.main)
                {
                    var turned=items[held].Root.transform.rotation;var face=turned*Vector3.forward;if(Mathf.Abs(face.y)>.8f)face=turned*Vector3.right;
                    cupPose=Quaternion.Euler(0,Mathf.DeltaAngle(Camera.main.transform.eulerAngles.y,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg),0);AtMouth=0;
                }
            }
            // The server refused or ended the hold (out of reach from its point of view, too many holders, prop returned home): let go locally too.
            // (A cup out of the bag is asked for once more first: after a frame of more than a second the world has put down what the silent hand held.)
            else if(held>=0&&Time.unscaledTime-sentAt>.75f&&Mine()!=held&&FestiveShop.CupComing(held))sent=-1;
            else if(held>=0&&Time.unscaledTime-sentAt>.75f&&Mine()!=held){grabber.ReleaseObject(-1);sent=-1;if(hand.Index==held)hand.End(this,true);}
            // Once the helpers let go, resume prediction from the last shared pose with this
            // player's own anchor. While sharing, all hands still send pull and rotation input.
            else if(held>=0&&Shared(held))
            {
                sharedHold=true;
                if(hand.Index==held)hand.End(this,true);
            }
            else if(sharedHold&&held>=0&&hand.Index<0&&items[held].Holders==1&&items[held].Holder==CabaretNetwork.Actor&&Mine()==held&&items[held].Root.activeSelf)
            {
                sharedHold=false;
                PredictHold(items[held],grabber.physGrabPoint.position);
            }
            // The reverse: nothing in hand here, but the server still has a hold (a tap released before the grab was confirmed). Drop it there.
            // (Not the cup out of the bag: the world gave it into the hand first, my grabber follows, also after a hitch.)
            if(held<0&&Mine() is var left&&left>=0&&!FestiveShop.CupComing(left)&&Time.unscaledTime>=nextDrop&&Time.unscaledTime>throwing){NativeCabaretClient.PropAction(new JObject{{"action","prop_release"}});nextDrop=Time.unscaledTime+.4f;}
        }
        void LateSpare(){try{Spare();}catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Cup and body: "+e.Message);}}
        void PredictHold(Item item,Vector3 point)
        {
            Base(item,out var position,out var rotation);
            hand.Begin(this,item,item.Index,point,position+item.Offset,item.Twist*rotation,
                item.Asleep?Vector3.zero:item.Velocity,item.Asleep?Vector3.zero:item.Spin);
            item.Offset=Vector3.zero;
            item.Twist=Quaternion.identity;
        }
        // Wait for both the confirmed take and its nearby physics pose. The normal stock override
        // also honours the user's auto-hold preference and leaves normal release input in charge.
        internal static bool GrabRetrieved(int index)
        {
            var self=instance;var grabber=PhysGrabber.instance;var eye=Camera.main;
            if(!self||index<0||index>=self.items.Length||!grabber||!eye||grabber.grabbed||!grabber.playerAvatar||!grabber.playerAvatar.localCamera)return false;
            var item=self.items[index];
            // (A festive good, or a host's gift cup just taken out of a slot: FestiveGifts.cs.)
            if(!(item.Festive||IsCup(item)||item.Kind=="snow_lump"&&Prison.TreatBites(index-((int?)NativeCabaretClient.World?["snow"]?["first"]??0))>=0)||!item.Placed||!item.Root.activeInHierarchy||item.Holders>=4||
                (item.Root.transform.position-eye.transform.position).sqrMagnitude>3f*3f)return false;
            grabber.OverrideGrab(item.Grab,.25f);return true;
        }
        /// Keep hold of what was taken out of the bag. False: another thing is in the hands, or it is gone.
        /// (For a second: the grabber takes the length of the frame off first and then looks, so that with a fifth of a second one long frame dropped the cup.)
        internal static bool Hold(int index)
        {
            var self=instance;var grabber=PhysGrabber.instance;if(!self||index<0||index>=self.items.Length||!grabber)return false;var item=self.items[index];
            if(!item.Placed||!item.Root.activeInHierarchy||grabber.grabbed&&InHand!=index&&InHand>=0)return false;grabber.OverrideGrab(item.Grab,1);return true;
        }
        static int Mine(){var own=StageRoles.Mine;return own?["grab"]!=null&&own["grab"].Type==JTokenType.Integer?(int)own["grab"]:-1;}
        // The stock grabber publishes its pull in Update. Feed the local hold on every
        // rendered frame, and retain the step preceding it for the input sent in LateUpdate.
        int aimFrame=-1,aimStep;
        bool hasAim;
        Vector3 framePull;Quaternion frameTurn;
        void SampleAim()
        {
            aimFrame=Time.frameCount;aimStep=hand.NextStep;
            hasAim=Pulling(out framePull,out frameTurn);
            if(hasAim)hand.Target(framePull,frameTurn);
        }
        /// The cup in this player's own hand: nothing to stand on or to walk into (the world: drinks.rs `close`).
        internal static bool OwnCup(Collider collider)=>instance&&instance.sent>=0&&collider&&instance.items[instance.sent].Collider==collider&&IsCup(instance.items[instance.sent]);
        // Nor does the game's own physics press the two apart, from the taking until it is out of the way again.
        Item spared;
        void Spare()
        {
            var pc=PlayerController.instance;if(!pc)return;var want=sent>=0&&IsCup(items[sent])?items[sent]:null;
            if(want==null&&spared!=null&&spared.Root&&(spared.Root.transform.position-pc.transform.position).magnitude<1.1f)want=spared;
            if(want==spared)return;
            if(spared!=null&&spared.Collider)Between(spared.Collider,pc,false);if(want!=null&&want.Collider)Between(want.Collider,pc,true);spared=want;
        }
        static void Between(Collider cup,PlayerController pc,bool ignore)
        {
            foreach(var c in pc.GetComponentsInChildren<Collider>(true))if(c&&c!=cup)Physics.IgnoreCollision(cup,c,ignore);
            var avatar=pc.playerAvatarScript;if(avatar)foreach(var c in avatar.GetComponentsInChildren<Collider>(true))if(c&&c!=cup)Physics.IgnoreCollision(cup,c,ignore);
        }
        /// A vessel with a drink in it: one of the six cups, or a glass of the bar.
        static bool IsCup(Item item)=>item.Kind!=null&&(item.Kind.StartsWith("drink_",StringComparison.Ordinal)||item.Kind==BarGlasses.Prop);
        /// How the cup in hand stands to its holder's heading: upright as it is taken, then as the player turns it.
        Quaternion cupPose=Quaternion.identity;
        /// The drinking pose of the cup in hand (CabaretDrinks): 0 carried, 1 at the mouth, and how far it is tipped there (degrees).
        internal static float AtMouth,MouthTip;
        internal static bool Aim(uint seq,out Vector3 pull,out Quaternion turn)
        {
            pull=default;turn=default;var self=instance;if(!self||self.aimFrame!=Time.frameCount)return false;
            self.hand.Sent(seq,self.aimStep);pull=self.framePull;turn=self.frameTurn;return self.hasAim;
        }
        bool Pulling(out Vector3 pull,out Quaternion turn)
        {
            pull=default;turn=Quaternion.identity;var grabber=PhysGrabber.instance;
            if(sent<0||!grabber||!grabber.grabbed||!grabber.playerAvatar||!grabber.playerAvatar.localCamera)return false;
            var view=grabber.playerAvatar.localCamera.GetOverrideTransform();if(!view)return false;
            pull=grabber.physGrabPointPullerPosition;
            // Same target the stock object would turn itself toward: its orientation at grab time relative to the camera, plus rotation input.
            var twist=Turned(grabber);var forward=view.TransformDirection(twist*grabber.cameraRelativeGrabbedForward);var up=view.TransformDirection(twist*grabber.cameraRelativeGrabbedUp);
            if(forward.sqrMagnitude<1e-6f||up.sqrMagnitude<1e-6f)return false;
            turn=Quaternion.LookRotation(forward,up);
            if(IsCup(items[sent]))
            {
                // A cup is carried upright, wherever its holder looks: the stock hold turns a thing with the eyes, up and down
                // too, and would pour it out over the first glance at the stars. What the player turns by hand counts in full: the game
                // writes that (the rotate key and the mouse) into the grabber's two directions, so they are read while it turns and
                // laid down again as the cup stands while it does not.
                var facing=Quaternion.Euler(0,view.eulerAngles.y,0);
                if(grabber.isRotating)cupPose=Quaternion.Inverse(facing)*turn;
                else
                {
                    turn=facing*cupPose;var bare=Quaternion.Inverse(twist);
                    grabber.cameraRelativeGrabbedForward=bare*view.InverseTransformDirection(turn*Vector3.forward);grabber.cameraRelativeGrabbedUp=bare*view.InverseTransformDirection(turn*Vector3.up);
                }
                // (Out of the bag and about to be set down on the counter: this side of the row, not in it.)
                if(BarGlasses.Clears>0&&items[sent].Kind==BarGlasses.Prop)pull=GlassHold.Clear(view.position,pull,BarWorld.Places[0].at.y,items[sent].Size.y*.5f,BarGlasses.Clears);
                if(AtMouth>0)
                {
                    float eased=AtMouth*AtMouth*(3-2*AtMouth);
                    // At the mouth, the lip toward it, as far over as what is left in it allows.
                    // Never nearer than its holder's own body allows (20 cm round the middle), however far it reaches out when it is tipped:
                    // a cup pressed into the body it belongs to throws the player into the air. A little below where one looks.
                    float tip=MouthTip*Mathf.Deg2Rad,half=items[sent].Size.y*.5f,wide=items[sent].Size.x*.5f;
                    float clear=.20f+.11f+Mathf.Sin(tip)*half+Mathf.Cos(tip)*wide,rise=Mathf.Clamp(-Mathf.DeltaAngle(0,view.eulerAngles.x)-17,-22,42)*Mathf.Deg2Rad;
                    var mouth=view.position+facing*new Vector3(0,Mathf.Tan(rise)*clear,clear);
                    pull=Vector3.Lerp(pull,mouth,eased);// (However it was turned before, it comes to the mouth standing, and goes back to that pose.)
                    var stands=turn*Vector3.up;turn=Quaternion.AngleAxis(-MouthTip*eased,facing*Vector3.right)*Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(stands,Vector3.up),eased)*turn;
                }
            }
            return !(float.IsNaN(pull.x+pull.y+pull.z)||float.IsNaN(turn.x+turn.y+turn.z+turn.w));
        }
        /// The server's acknowledgement in its own-motion frame (event 186): the input `ack` was the newest it had applied by `tick`.
        internal static void Acked(ulong tick,uint ack)=>OwnerFrame(tick,ack,null);
        internal static void OwnerFrame(ulong tick,uint ack,JToken prop)
        {
            var owner=instance;if(!owner)return;
            var h=owner.hand;h.Acked(tick,ack);
            if(h.Index>=0&&prop is JArray a&&ReadMotion(a,h.Index,tick,out var sample))
            {
                var it=owner.items[h.Index];
                // Also refresh the base used by the collider and when prediction ends if NP01 was lost. The
                // owner's record can supersede a same-tick pose-only record, never a fresher prop update.
                bool jump=false;
                if(!it.Placed||tick>=it.Tick)
                {
                    jump=it.Placed&&(sample.P-it.ToPosition).sqrMagnitude>4;
                    if(!it.Placed||tick>it.Tick){it.Span=0;it.Raw=Vector3.zero;it.HandInterval=false;}
                    it.ToPosition=sample.P;it.ToRotation=sample.Q;it.Tick=tick;it.Placed=true;it.Holder=sample.Holder;it.Holders=sample.Holders;it.Asleep=sample.Asleep;
                    it.Velocity=sample.V;it.Spin=sample.W;it.Falling=false;
                }
                h.Sample(owner,sample,jump);
            }
            h.TryPending(owner);
        }
        readonly struct Motion
        {
            internal readonly ulong Tick;
            internal readonly Vector3 P,V,W;internal readonly Quaternion Q;
            internal readonly int Holder,Holders;internal readonly bool Asleep,HasVelocity,Exact;
            internal Motion(ulong tick,Vector3 p,Quaternion q,Vector3 v,Vector3 w,int holder,int holders,bool asleep,bool velocity,bool exact=false)
            {Tick=tick;P=p;Q=q;V=v;W=w;Holder=holder;Holders=holders;Asleep=asleep;HasVelocity=velocity;Exact=exact;}
        }
        static bool ReadMotion(JArray a,int index,ulong tick,out Motion motion)
        {
            motion=default;
            if(a.Count!=16||a[0].Type!=JTokenType.Integer||(double)a[0]!=index||a[14].Type!=JTokenType.Integer||a[15].Type!=JTokenType.Integer)return false;
            double id=(double)a[14],flags=(double)a[15];if(id<0||id>65535||flags<0||flags>9)return false;
            for(int i=1;i<=13;i++){var type=a[i].Type;if(type!=JTokenType.Integer&&type!=JTokenType.Float)return false;float f=(float)a[i];if(float.IsNaN(f)||float.IsInfinity(f))return false;}
            var p=new Vector3((float)a[1],(float)a[2],(float)a[3]);var q=new Quaternion((float)a[4],(float)a[5],(float)a[6],(float)a[7]);
            var v=new Vector3((float)a[8],(float)a[9],(float)a[10]);var w=new Vector3((float)a[11],(float)a[12],(float)a[13]);
            float norm=Quaternion.Dot(q,q);if(norm<.9f||norm>1.1f||v.sqrMagnitude>(PropMaxSpeed+.1f)*(PropMaxSpeed+.1f)||w.sqrMagnitude>(PropMaxSpin+.1f)*(PropMaxSpin+.1f))return false;
            int holders=(int)flags>>1;bool asleep=((int)flags&1)!=0;
            if((holders==0)!=(id==0))return false;
            motion=new Motion(tick,p,q.normalized,asleep?Vector3.zero:v,asleep?Vector3.zero:w,(int)id,holders,asleep,true,true);return true;
        }
        /// The prop in hand has just been thrown (a prop_throw gone out): the server sets it going at this velocity and lets go
        /// of it, and so does this client's picture, at once. The grabber's own release that follows is then not a stock
        /// release: no prop_release goes out after it.
        internal static void Thrown(Vector3 velocity)
        {
            var self=instance;if(!self||self.sent<0)return;
            self.throwing=Time.unscaledTime+.5f;if(self.hand.Index==self.sent)self.hand.Thrown(velocity);
        }
        /// What the prop in this player's hand weighs on the server (a lump of snow by its size), or 0.
        internal static float HeldMass=>instance&&instance.sent>=0&&instance.hand.Index==instance.sent?instance.hand.Mass:0;
        /// For checks: how the prediction of the prop in hand agreed with the server.
        internal static string HandReport=>instance?instance.hand.Report():"";
        /// For checks: every comparison of the prediction with the server, in the log.
        internal static bool Trace=false;

        // ---- the prop in this player's own hand
        //
        // In the stock game the holder's own machine moves what it holds, so it follows the hand at once. Here the server
        // does, so the prop would trail the hand by a round trip and more. Instead this client simulates the prop it holds
        // exactly as the server does (props.rs props_hold: the stock grabber's spring, its limits, the turn toward the
        // grabber's orientation; then gravity, damping and contacts with what is around it) and draws that. The server's
        // poses still rule: each is compared with this simulation's own state at the same tick (the input acknowledgements
        // say which), and where they disagree by more than a hair, the simulation is set back to the server's pose at that
        // tick and run forward again over the inputs since; what that moves on screen fades. Let go, the prop's throw and
        // flight are simulated the same way until it comes to rest, and then it is drawn from the server's poses again.
        static readonly Vector3 Gravity=new Vector3(0,-9.81f,0);
        // One of the world's ticks (Server/src/physics, Unity's own step of 20 ms).
        const float ScaleHandKg=1.3f,Tick=.02f,HeldDamping=.5f,HoldMax=2.5f,GrabSpring=.9f,GrabDamping=.5f,GrabForceConstant=4,GrabForceMax=4,LightProp=1,PropMaxSpeed=40,PropMaxSpin=30;
        readonly Hand hand=new Hand();
        sealed class Hand
        {
            struct Step{internal int K;internal Vector3 P,V,W,F,T,Pull,Kick,Fling,Eye,PinAt;internal Quaternion Q,Turn;internal bool Held,Pulling,Standing,Flings,Pinned;}
            internal int Index=-1;internal bool Confirmed;
            Item item;Vector3 p,v,w,force,torque,local,inertia,size,pull,kick,flung,before;Quaternion q=Quaternion.identity,turn=Quaternion.identity,beforeTurn=Quaternion.identity;
            bool held,pulling,rolls,curling,contact,throwing,touched,thrownBall,flungKnown;float flungAt,mass,acc,loose,lift;int k,first,mismatch;
            readonly Step[] steps=new Step[128];
            readonly uint[] sentSeq=new uint[256];readonly int[] sentStep=new int[256];int sentNext,sentCount;
            readonly ulong[] ackTick=new ulong[64];readonly uint[] ackSeq=new uint[64];int ackNext,ackCount;
            readonly Motion[] pending=new Motion[16];int pendingCount;
            ulong processed,lastReceived,phaseStart,missingSince;
            int lastHolder,lastHolders;bool lastAsleep;
            // A lump of snow let go (2.24): the server's own rules for it, so that what it does is drawn when it does it, not a
            // round trip and a state later. Thrown hard onto something it breaks (snow.rs snow_step); set on a bigger one it
            // stays there (it sticks); over the snow it drags. `rest` counts the steps it has lain on another, `apartUntil` is
            // when one just taken off a snowman may stick again, `unstuck` that the server would not have it stick this time.
            bool snow,broke,grounded,unstuck,breakOnContact;float radius,apartUntil;int rest;
            internal void Reset(){Index=-1;item=null;pendingCount=0;sentNext=sentCount=ackNext=ackCount=0;processed=lastReceived=missingSince=0;}

            int compared,corrected;float worst,sum;
            internal string Report()=>"compared "+compared+" corrected "+corrected+" mean "+(compared>0?sum/compared*100:0).ToString("F1")+" cm worst "+(worst*100).ToString("F1")+" cm";
            // Every input that goes out (pull and turn while holding): the steps after it run on it, as the server's ticks after its arrival do.
            internal int NextStep=>k;
            internal void Sent(uint seq,int step)
            {
                sentSeq[sentNext]=seq;sentStep[sentNext]=step;sentNext=(sentNext+1)%sentSeq.Length;sentCount=Math.Min(sentCount+1,sentSeq.Length);
            }
            internal void Target(Vector3 pull,Quaternion turn)
            {
                if(Index>=0&&held){this.pull=pull;this.turn=turn;pulling=true;}
            }
            internal void Acked(ulong tick,uint seq){ackTick[ackNext]=tick;ackSeq[ackNext]=seq;ackNext=(ackNext+1)%ackTick.Length;ackCount=Math.Min(ackCount+1,ackTick.Length);}
            internal float Mass=>mass;
            internal Vector3 Position=>p;
            internal void Thrown(Vector3 velocity){if(Index<0)return;throwing=true;flung=velocity;flungAt=Time.unscaledTime;}
            internal void Pose(out Vector3 position,out Quaternion rotation)
            {
                // Between two steps it is carried on as the last step moved it, not held at that step: no step's lag on screen.
                // (Not by its speed after the step: that has the step's fall in it and not the next step's lift, and a thing
                // held still shook by half a centimetre thirty times a second.)
                float ahead=acc/Tick;position=contact?p+v*acc:p+(p-before)*ahead;rotation=Quaternion.SlerpUnclamped(beforeTurn,q,1+ahead);
            }
            internal void Begin(NativeProps owner,Item item,int index,Vector3 grabPoint,Vector3 position,Quaternion rotation,Vector3 velocity,Vector3 spin)
            {
                Index=index;this.item=item;p=before=position;q=beforeTurn=rotation;v=velocity;w=spin;force=torque=kick=flung=Vector3.zero;throwing=false;held=true;pulling=false;Confirmed=false;acc=loose=0;mismatch=0;first=k;processed=lastReceived=phaseStart=item.Tick;missingSince=0;pendingCount=0;sentNext=sentCount=0;
                lastHolder=item.Holder;lastHolders=item.Holders;lastAsleep=item.Asleep;
                var scale=item.Collider?item.Collider.transform.lossyScale:item.Size;
                snow=item.Kind=="snow_lump";mass=item.Mass;broke=unstuck=breakOnContact=false;grounded=true;rest=0;radius=0;apartUntil=0;
                if(snow){float r=owner.LumpRadius(index);if(r>0){mass=Snowmen.StateOf(index)==Snowmen.Coal?Mathf.Max(.4f,170*r*r*r):Mathf.Max(.3f,42*r*r*r);radius=r;}
                    // (Taken off a snowman, it and all above it do not stick again for three seconds: snow.rs snow_part.)
                    if(Snowmen.StateOf(index)==2)apartUntil=Time.unscaledTime+3;}
                rolls=item.Type!="box";curling=item.Kind.StartsWith("curling_",StringComparison.Ordinal);
                contact=false;inertia=Inertia(item.Type,scale,mass);
                // (2.28.1) props.rs scale_weight_lift: a scale weight held up pulls down as if it weighed at most ScaleHandKg.
                lift=item.Kind=="scale_weight"&&mass>ScaleHandKg?9.81f*(1-ScaleHandKg/mass):0;
                // (How big the stock grabber takes it to be: what its turn is weakened by.)
                size=Extent(item.Type,scale)*2;
                // The server holds a light thing (and a lump of snow) by its middle, anything else by the point the grab met, kept inside it.
                if(mass<LightProp||snow)local=Vector3.zero;
                else{var half=Extent(item.Type,scale)*(snow?.55f:1);local=Quaternion.Inverse(q)*(grabPoint-p);local=Vector3.Max(-half,Vector3.Min(half,local));}
                pull=p+q*local;turn=q;
                // The mine's coal is lent by the snow but neither sticks nor bursts (prison_work.rs).
                if(snow&&Snowmen.StateOf(index)==Snowmen.Coal)snow=false;
            }
            internal void Release(NativeProps owner,bool confirmed)
            {
                if(Index<0)return;
                if(!confirmed){End(owner,true);return;}
                // Stock release, as props.rs prop_release: the remaining pull becomes a small throw, at the middle.
                var eye=Eye();var point=p+q*local;var puller=eye+Vector3.ClampMagnitude(pull-eye,HoldMax+1);
                // (A throw counts for the release that follows it at once; a refused one's hand opens later, as a stock release.)
                if(throwing&&Time.unscaledTime-flungAt>.5f)throwing=false;
                // Only prop_throw arms this. A normal release can still roll or stack,
                // and a sprinting player's dive is resolved by the server.
                breakOnContact=throwing&&snow&&radius>0&&NativeCabaretClient.Implements("snow_impact");
                if(!throwing)kick+=Vector3.ClampMagnitude(puller-point,GrabForceMax)*Mathf.Max(mass*1.5f,1)*.5f/mass;
                held=false;loose=0;touched=false;thrownBall=false;flungKnown=false;
            }
            internal void End(NativeProps owner,bool smooth)
            {
                if(Index<0)return;var it=item;Pose(out var was,out var wasTurned);Index=-1;item=null;pendingCount=0;missingSince=0;
                if(!smooth||!it.Root)return;
                // (On screen it stays where it was, what was left of the last correction included.)
                owner.Remote(it,out var at,out var turned);
                // A thing the server has put somewhere else altogether (the host putting the props back) is simply there,
                // as others' props are (Accept): faded over a quarter second it would streak across the room.
                if((was-at).sqrMagnitude>4){it.Offset=Vector3.zero;it.Twist=Quaternion.identity;return;}
                it.Offset+=was-at;it.CorrectTurn(wasTurned,turned);
            }
            static Vector3 Eye(){var grabber=PhysGrabber.instance;var view=grabber&&grabber.playerAvatar&&grabber.playerAvatar.localCamera?grabber.playerAvatar.localCamera.GetOverrideTransform():null;return view?view.position:Camera.main?Camera.main.transform.position:Vector3.zero;}
            static readonly Collider[] near=new Collider[32];
            static bool Among(int count,Collider c){for(int i=0;i<count;i++)if(near[i]==c)return true;return false;}
            static bool Standing(Item item)
            {
                // props.rs: nobody lifts the thing they stand on: what touches a ball round the round end of the body and reaches
                // under it, to within 12 cm of the soles (not a thing carried low against the shins).
                var pc=PlayerController.instance;if(!pc||!pc.col||!item.Collider)return false;
                var b=pc.col.bounds;var feet=new Vector3(b.center.x,b.min.y,b.center.z);
                if(!Among(Physics.OverlapSphereNonAlloc(feet+Vector3.up*.2f,.22f,near,~0,QueryTriggerInteraction.Ignore),item.Collider))return false;
                return Among(Physics.OverlapBoxNonAlloc(feet+Vector3.up*.035f,new Vector3(.22f,.085f,.22f),near,Quaternion.identity,~0,QueryTriggerInteraction.Ignore),item.Collider);
            }
            internal void Advance(NativeProps owner,float dt)
            {
                if(Index<0)return;
                if(!item.Root||!item.Root.activeSelf){End(owner,false);return;}
                acc=Mathf.Min(acc+dt,.3f);
                bool standing=held&&Standing(item);
                while(acc>=Tick)
                {
                    acc-=Tick;
                    // (A throw sets it going in the first step after the hand let go, as prop_throw does between two ticks.)
                    bool flings=throwing&&!held;
                    var s=new Step{K=k,Held=held,Pulling=pulling,Pull=pull,Turn=turn,Standing=standing,Eye=held?Eye():default,Kick=kick,Flings=flings,Fling=flung};kick=Vector3.zero;if(flings)throwing=false;
                    if(snow&&radius>0&&!held&&!flings&&!breakOnContact)Stick(owner,ref s);
                    var lastV=v;
                    Simulate(owner,ref s,p,q,v,w,force,torque);
                    before=p;beforeTurn=q;p=s.P;q=s.Q;v=s.V;w=s.W;force=s.F;torque=s.T;steps[k%steps.Length]=s;k++;
                    if(!held)loose+=Tick;
                    // (2.36) Off somebody's glass (Passives.cs), as the world has it: it goes on from there.
                    if(snow&&radius>0&&!held&&!s.Pinned&&!touched&&(breakOnContact||thrownBall)&&Passives.Off(before,s.P,flings?flung:lastV,radius,out var off,out var back))
                    {touched=true;p=s.P=off;v=s.V=back;steps[(k-1)%steps.Length]=s;continue;}
                    if(breakOnContact)
                    {
                        // A slow toss can graze a wall on the very first tick. Use the
                        // actual contact, never the speed lost or proximity to the floor.
                        if(!HitsGuest(before,s.P,out var at)&&!contact)continue;
                        Snowmen.EarlyBreak(item.Index,at,flings?flung:lastV,radius,0,true,powderOnly:true);
                        broke=true;break;
                    }
                    // (2.30, snow.rs snow_thrown) A snowball that left the hand at a throw's pace, not along the ground, is thrown: it
                    // bursts on the first thing it meets. Told by the first step out of the hand, a little over the server's line
                    // (2.5 m/s) so that a near thing is left to the server; only against a world that does so (Implements).
                    if(snow&&radius>0&&!held&&!flungKnown){flungKnown=true;thrownBall=radius<.17f&&s.V.magnitude>=2.8f&&!owner.Grounded(item,p,radius,s.V)&&NativeCabaretClient.Implements("snow_shatter");}
                    // (2.25) Flying at somebody: drawn guests have no body here, so the server's test of whom it touched is made
                    // here too (SnowHits.Touch); one that comes at them hard enough to break breaks on them, as the server has it.
                    if(snow&&radius>0&&!held&&!s.Pinned&&!touched&&loose>=Tick*1.5f&&SnowHits.Touch(before,s.P,lastV,radius,out var direct)){touched=true;
                        float needed=5.5f*Mathf.Sqrt(.17f/Mathf.Max(radius,.17f)),pace=lastV.magnitude;
                        if(direct&&(pace>needed*1.06f||thrownBall)){Snowmen.EarlyBreak(item.Index,s.P,lastV*.4f,radius,1+(pace>needed*4/3f?1:0)+(pace>needed*5/3f?1:0),true);broke=true;break;}}
                    if(snow&&radius>0&&!held&&!s.Pinned&&Breaks(owner,lastV,s)){broke=true;break;}
                }
                // Broken: what is drawn of it now is its burst (Snowmen); the server's word on it is taken as it comes.
                if(broke){End(owner,false);return;}
                // Let go, it is followed until it lies still (as the server says) or for three seconds at most.
                if(!held&&loose>3)End(owner,true);else TryPending(owner);
            }
            // Guests have no local collider. Sample the same capsule path as
            // snow.rs path_to_body, including glances below the old hit speed.
            // EarlyBreak handles the hit effect and matching the server puff.
            bool HitsGuest(Vector3 from,Vector3 to,out Vector3 at)
            {
                at=to;
                if(!(NativeCabaretClient.World?["players"] is JArray players))return false;
                const int samples=5;
                const float body=.2f;
                int me=CabaretNetwork.Actor,first=samples;
                float reach=body+radius+.06f;
                foreach(var player in players)
                {
                    if(!(player is JObject))continue;
                    int actor=(int?)player["actor"]??0;
                    if(actor==0||actor==me||(bool?)player["role"]?["flying"]==true||
                       player["seat"]?.Type==JTokenType.Integer||player["wing"]?.Type==JTokenType.Integer)continue;
                    var guest=NativeCabaretClient.FindGuest(actor);if(!guest)continue;
                    bool fallen=(bool?)player["tumbling"]==true;
                    float half=.85f;
                    if(fallen)half=.30f;
                    else if((bool?)player["crouched"]==true)half=.50f-((bool?)player["low"]==true?NativeMotionPrediction.LowLift:0);
                    var centre=guest.position;if(!fallen)centre.y+=half;
                    for(int i=0;i<first;i++)
                    {
                        var point=Vector3.Lerp(from,to,(float)i/(samples-1));
                        var delta=point-centre;
                        delta.y-=Mathf.Clamp(delta.y,body-half,half-body);
                        if(delta.sqrMagnitude>=reach*reach)continue;
                        at=point;first=i;break;
                    }
                }
                return first<samples;
            }
            /// snow.rs snow_step, the break of a loose lump: a blow that took much of its pace at once (stopped short, or come
            /// down hard), faster than what breaks one of its size on what it met (snow gives: the ground's snow, another lump).
            /// Not one rolled along the ground. Shown at once, where it is drawn to meet what it met.
            bool Breaks(NativeProps owner,Vector3 last,Step s)
            {
                float r=radius,before=last.magnitude,speed=s.V.magnitude;bool aloft=!grounded;
                grounded=owner.Grounded(item,s.P,r,s.V);
                var blow=s.V-last-Gravity*Tick;
                bool below=blow.y>.7f*blow.magnitude,soft=below&&(Snowmen.SnowContact(s.P,r,item.Root.transform)||owner.LumpBelow(item,s.P,r));
                float needed=(soft?9f:5.5f)*Mathf.Sqrt(.17f/Mathf.Max(r,.17f));
                bool rolled=!aloft&&before<6,stopped=speed<before*.75f||!soft&&blow.magnitude>before*.45f;
                // (2.30) Thrown, a snowball bursts on whatever it meets, however slowly (snow.rs SNOW_FLUNG_BLOW .6 m/s; here .8).
                // (owner 20:16) and any snowball let go that comes down on something hard enough: snow.rs SNOW_LOOSE_BLOW 1.7 m/s; here 1.9.
                bool hit=loose>=Tick*1.5f&&(thrownBall&&(blow.magnitude>.8f||aloft&&grounded)||r<.17f&&aloft&&below&&blow.magnitude>1.9f&&NativeCabaretClient.Implements("snow_shatter"));
                // (A little over the server's line: a near thing is left to the server rather than drawn broken and back.)
                if(!hit&&(rolled||!stopped||before<needed*1.06f||loose<Tick*1.5f))return false;
                int level=1+(before>needed*4/3f?1:0)+(before>needed*5/3f?1:0);
                Snowmen.EarlyBreak(item.Index,s.P,s.V,r,level,true);
                return true;
            }
            /// snow.rs snow_step, a lump set on a bigger one: let go there slower than 1.2 m/s, on the upper part of the other
            /// (a lump lying loose and still, or the top of a snowman under four high), it stays: the server fixes it there after
            /// a fifth of a second, drawn a little toward the other's middle and pressed in. So it is held where it is from the
            /// first step until the server's word comes, instead of rolling off here and snapping back.
            /// (Within the three seconds after it was taken off a snowman only when set down in the first step out of the hand, as snow.rs.)
            void Stick(NativeProps owner,ref Step s)
            {
                if(unstuck||Time.unscaledTime<apartUntil&&rest==0&&loose>0||v.magnitude>=1.2f&&rest==0){rest=0;return;}
                if(!owner.Under(item,p,radius,out var other,out float reach)){rest=0;return;}
                // (Held where it was let go; where the server presses it in comes with the server's pose, faded.)
                rest++;s.Pinned=true;s.PinAt=p;
            }
            /// One server tick of the prop (World.step: props_hold, the physics step, props_settle), from the state given.
            void Simulate(NativeProps owner,ref Step s,Vector3 p,Quaternion q,Vector3 v,Vector3 w,Vector3 force,Vector3 torque)
            {
                if(s.Pinned){contact=true;s.P=s.PinAt;s.Q=q;s.V=s.W=s.F=s.T=Vector3.zero;return;}
                // props.rs prop_throw: what it leaves with replaces what the hold gave it; most of the hold's spin goes with the hand.
                if(s.Flings){v=s.Fling;w*=.3f;}
                v+=s.Kick;
                if(s.Held)
                {
                    // props.rs props_hold, the stock grabber's pull and turn (PhysGrabObject.PhysicsGrabbingManipulation). What it
                    // gives is taken up in the physics step; the speed and the spin it takes off are taken off now.
                    var eye=s.Eye;var point=p+q*local;var puller=eye+Vector3.ClampMagnitude(s.Pull-eye,HoldMax+1);
                    var offset=puller-point;
                    var pulled=Vector3.ClampMagnitude(Vector3.ClampMagnitude(offset,GrabForceMax)*10,GrabForceMax);
                    float gain=item.Pin==null?GrabForceConstant:2*GrabForceConstant;
                    var acceleration=Vector3.ClampMagnitude(pulled*GrabSpring-(v+Vector3.Cross(w,point-p))*GrabDamping,GrabForceMax)*2/mass*gain;
                    if(acceleration.y>0&&s.Standing)acceleration.y=0;
                    float near=Mathf.Min(offset.magnitude*10,1);acceleration*=near;
                    acceleration*=ForceScale(q,point-p,2*gain*near/mass);
                    var applied=Vector3.Lerp(force,acceleration,.8f);force=acceleration;
                    var twist=Vector3.Cross(point-p,applied*mass);
                    var target=s.Turn;var error=target*Quaternion.Inverse(q);if(error.w<0)error=new Quaternion(-error.x,-error.y,-error.z,-error.w);
                    error.ToAngleAxis(out float degrees,out var axis);
                    var off=float.IsNaN(axis.x)||float.IsInfinity(axis.x)?Vector3.zero:axis*(degrees*Mathf.Deg2Rad);
                    var turning=item.Pin==null?TurnToward(q,target):Vector3.zero;var eased=Vector3.Lerp(torque,turning,.9f);torque=turning;
                    var spin=Vector3.zero;
                    if(eased.magnitude>0){spin=Steady(q,w,eased,off,twist)*Tick;w*=.8f;}
                    if(acceleration.magnitude>0)v*=.98f;
                    // The pull's impulse at the grab point: a push and, off the middle, a twist; and the turn.
                    v+=applied*Tick;w+=spin+Inverse(q,Vector3.Cross(point-p,applied*mass*Tick));
                    if(lift>0&&!s.Standing)v.y+=lift*Tick;
                }
                else force=torque=Vector3.zero;
                // The physics step as PhysX takes it: gravity, then damping (the stock 0.5 of a held thing), then contacts, then
                // the move.
                float linear=s.Held?HeldDamping:curling?0:rolls?.2f:.05f,angular=s.Held?HeldDamping:rolls?1.5f:.05f;
                if(item.Pin==null)v+=Gravity*Tick;
                v*=Mathf.Max(0,1-Tick*linear);
                // PhysX limits spin after damping and before integrating orientation.
                w=Vector3.ClampMagnitude(w*Mathf.Max(0,1-Tick*angular),20f);
                var next=p+v*Tick;
                float turnBy=w.magnitude*Tick*Mathf.Rad2Deg;var nextTurn=turnBy>.0001f?(Quaternion.AngleAxis(turnBy,w.normalized)*q).normalized:q;
                next=owner.Clear(item,p,next,nextTurn,ref v,out contact,breakOnContact&&!s.Held);
                // snow.rs: let go on the snow a lump does not roll far (a slow one sits in it).
                if(snow&&radius>0&&!s.Held)
                {
                    float flat=new Vector2(v.x,v.z).magnitude;
                    if(flat>.02f&&Snowmen.SnowContact(next,radius,item.Root.transform)){float keep=Mathf.Pow(flat<.5f?.5f:.9f,Tick*30);v.x*=keep;v.z*=keep;w*=keep;}
                }
                if(item.Pin!=null)Pin(item.Pin,inertia,mass,ref next,ref nextTurn,ref v,ref w);
                v=Vector3.ClampMagnitude(v,PropMaxSpeed);w=Vector3.ClampMagnitude(w,PropMaxSpin);
                s.P=next;s.Q=nextTurn;s.V=v;s.W=w;s.F=force;s.T=torque;
            }
            /// PhysGrabObject.GrabForceScaleGet for one holder: less pull the harder the grab point is to move.
            float ForceScale(Quaternion q,Vector3 arm,float gain)
            {
                var r=Quaternion.Inverse(q)*arm;var k=new Vector3(inertia.x>0?mass/inertia.x:0,inertia.y>0?mass/inertia.y:0,inertia.z>0?mass/inertia.z:0);
                float a=r.y*r.y*k.z+r.z*r.z*k.y,b=r.x*r.x*k.z+r.z*r.z*k.x,c=r.x*r.x*k.y+r.y*r.y*k.x,d=r.x*r.y*k.z,e=r.x*r.z*k.y,f=r.y*r.z*k.x;
                float sum=a+b+c,squares=a*a+b*b+c*c+2*(d*d+e*e+f*f),stiff=1+.5f*(sum+Mathf.Sqrt(Mathf.Max(0,2*squares-sum*sum)));
                return 1/Mathf.Max(1,gain*stiff*(GrabDamping*Tick+GrabSpring*20*Tick*Tick));
            }
            static float Angle(Vector3 a,Vector3 b)=>Mathf.Atan2(Vector3.Cross(a,b).magnitude,Vector3.Dot(a,b))*Mathf.Rad2Deg;
            /// PhysGrabObject.GrabTorqueGet (grab strength 1, not turned by hand): an angular acceleration toward the target.
            Vector3 TurnToward(Quaternion q,Quaternion target)
            {
                Vector3 forward=q*Vector3.forward,up=q*Vector3.up,wantForward=target*Vector3.forward,wantUp=target*Vector3.up,sum=Vector3.zero;
                var across=Vector3.Cross(forward,wantForward);if(across.sqrMagnitude>0)sum+=across.normalized*Mathf.Min(Angle(forward,wantForward),60);
                across=Vector3.Cross(up,wantUp);if(across.sqrMagnitude>0)sum+=across.normalized*Mathf.Min(Angle(up,wantUp),60);
                sum=Vector3.ClampMagnitude(sum,60).normalized;
                float heft=Mathf.Clamp01(mass)*(mass>1?.9f:1),off=Angle(forward,wantForward)/180+Angle(up,wantUp)/180;
                sum*=off*15*heft*Tick*heft;
                var rest=target*Quaternion.Inverse(q);
                float left=2*Mathf.Atan2(new Vector3(rest.x,rest.y,rest.z).magnitude,Mathf.Abs(rest.w))*Mathf.Rad2Deg/30;
                var result=sum*11*Mathf.Min(left,1);
                float weight=Mathf.Max(mass*30,1)/7*mass*6/2,height=size.y*size.y;if(height>10)height*=2.5f;
                result/=(1+(height+size.x*size.x+size.z*size.z)*4)/2;
                return result*(6500/weight);
            }
            /// PhysGrabObject.GrabTorqueStableGet: what the body's own spin and the pull's twist will do over the step, taken off.
            Vector3 Steady(Quaternion q,Vector3 w,Vector3 turning,Vector3 error,Vector3 twist)
            {
                float keep=Mathf.Clamp01(1-HeldDamping*Tick),magnitude=turning.magnitude;
                if(keep<=.0001f||magnitude<=.0001f)return turning;
                float along=Mathf.Max(0,Vector3.Dot(error,turning/magnitude));
                var spinUp=Inverse(q,twist);
                float stiffness=2*magnitude/Mathf.Max(along,.0001f),damped=stiffness*Tick*Tick*keep;
                var coming=(w*.8f+spinUp*Tick)*keep;
                var correction=Quaternion.Inverse(q)*(coming*(stiffness*Tick));
                return (turning-q*correction)/(1+damped);
            }
            Vector3 Inverse(Quaternion q,Vector3 torque){var local=Quaternion.Inverse(q)*torque;return q*new Vector3(local.x/inertia.x,local.y/inertia.y,local.z/inertia.z);}
            internal void Sample(NativeProps owner,Motion sample,bool jump)
            {
                if(Index<0||sample.Tick<=processed||sample.Tick<phaseStart)return;
                bool samePhase=sample.Holder==lastHolder&&sample.Holders==lastHolders&&sample.Asleep==lastAsleep;
                if(sample.Tick>lastReceived)
                {
                    if(jump){item.Offset=Vector3.zero;item.Twist=Quaternion.identity;End(owner,false);return;}
                    if(sample.Holders>1||(sample.Holders==1&&sample.Holder!=CabaretNetwork.Actor)){End(owner,true);return;}
                    if(sample.Holders==1)Confirmed=true;
                    if(!samePhase){phaseStart=sample.Tick;pendingCount=0;missingSince=0;}
                    lastReceived=sample.Tick;lastHolder=sample.Holder;lastHolders=sample.Holders;lastAsleep=sample.Asleep;
                }
                else if(!samePhase)return; // a late record cannot resurrect a previous hold or a sleeping prop
                // In tick order, retain up to sixteen distinct samples of this hand phase. This lets a
                // steady lead of several prop updates match delayed ACKs without rewinding the world base.
                int slot=pendingCount;
                while(slot>0&&pending[slot-1].Tick>sample.Tick)slot--;
                if(slot>0&&pending[slot-1].Tick==sample.Tick)
                {
                    if(sample.Exact)pending[slot-1]=sample;
                }
                else
                {
                    if(pendingCount==pending.Length)
                    {
                        if(slot==0)return;
                        Array.Copy(pending,1,pending,0,--pendingCount);slot--;
                    }
                    Array.Copy(pending,slot,pending,slot+1,pendingCount-slot);pending[slot]=sample;pendingCount++;
                }
                TryPending(owner);
            }
            int MatchedStep(ulong tick)
            {
                ulong since=tick;uint seq=0;bool known=false;
                for(int i=0;i<ackCount;i++)if(ackTick[i]==tick){seq=ackSeq[i];known=true;break;}
                if(!known)return -1;
                for(int i=0;i<ackCount;i++)if(ackSeq[i]==seq&&ackTick[i]<since&&tick-ackTick[i]<8)since=ackTick[i];
                for(int j=0;j<sentCount;j++)if(sentSeq[j]==seq)return sentStep[j]+(int)(tick-since);
                return -1;
            }
            internal void TryPending(NativeProps owner)
            {
                if(Index<0||pendingCount==0)return;
                int selected=pendingCount-1,at=-1;
                for(;selected>=0;selected--)
                {
                    at=MatchedStep(pending[selected].Tick);
                    if(at>=first&&at<k&&k-at<steps.Length&&steps[at%steps.Length].K==at)break;
                }
                if(selected<0)
                {
                    // Don't replay a pose against an unrelated input after packet loss. If new poses keep
                    // arriving without a match, let the server render a loose prop instead of inventing its flight.
                    if(missingSince==0)missingSince=lastReceived;
                    if(!held&&lastReceived>=missingSince+12)End(owner,true);
                    return;
                }
                var it=item;var sample=pending[selected];ulong tick=sample.Tick;
                pendingCount-=selected+1;Array.Copy(pending,selected+1,pending,0,pendingCount);
                var s=steps[at%steps.Length];processed=tick;missingSince=0;
                if(s.Held!=(sample.Holders==1)){if(++mismatch>25)End(owner,true);return;}
                if(!held&&sample.Asleep){End(owner,true);return;}
                mismatch=0;
                var position=sample.P;var rotation=sample.Q;
                var error=position-s.P;float off=error.magnitude,turned=Quaternion.Angle(rotation,s.Q);
                compared++;sum+=off;worst=Mathf.Max(worst,off);
                if(Trace)Debug.Log("NATIVE PROPS hand tick "+tick+" step "+at+" of "+k+(s.Held?" held":" loose")+" off "+error.x.ToString("F3")+" "+error.y.ToString("F3")+" "+error.z.ToString("F3")+" turned "+turned.ToString("F1"));
                if(off>1.5f){it.Offset=Vector3.zero;it.Twist=Quaternion.identity;End(owner,false);return;}
                // Within a few centimetres it is left alone: that much comes of the server taking an input a tick early or late
                // (a frame of the game's that came late), and the spring that pulls both to the hand takes it out by itself.
                bool badVelocity=sample.HasVelocity&&((sample.V-s.V).sqrMagnitude>.5f*.5f||(sample.W-s.W).sqrMagnitude>1);
                if(off<.04f&&turned<5&&!badVelocity)return;
                corrected++;
                // Held on another here and not there: the server did not have it stick; it is drawn as the server has it.
                if(s.Pinned){unstuck=true;rest=0;}
                // Back to the server's pose at that tick, and forward again over every step since, with the inputs each had.
                Pose(out var was,out var wasTurned);
                s.P=position;s.Q=rotation;
                if(sample.HasVelocity){s.V=sample.V;s.W=sample.W;}
                steps[at%steps.Length]=s;
                var state=s;
                for(int n=at+1;n<k;n++)
                {
                    var next=steps[n%steps.Length];if(unstuck)next.Pinned=false;
                    Simulate(owner,ref next,state.P,state.Q,state.V,state.W,state.F,state.T);
                    steps[n%steps.Length]=next;state=next;
                }
                // (What the newest step moved it by, as replayed.)
                if(k-2>=first){var last=steps[(k-2)%steps.Length];before=last.P;beforeTurn=last.Q;}else{before=state.P;beforeTurn=state.Q;}
                p=state.P;q=state.Q;v=state.V;w=state.W;force=state.F;torque=state.T;
                Pose(out var now,out var nowTurned);
                it.Offset+=was-now;it.CorrectTurn(wasTurned,nowTurned);
            }
        }
        static Vector3 Extent(string type,Vector3 scale)=>type=="sphere"?Vector3.one*(scale.x/2):type=="cylinder"?new Vector3(scale.x/2,scale.y,scale.z/2):type=="capsule"?new Vector3(scale.x/2,scale.y,scale.z/2):scale/2;
        /// Principal moments about the local axes. A capsule's scale includes its two hemispheres.
        static Vector3 Inertia(string type,Vector3 scale,float mass)
        {
            if(type=="sphere"){float r=scale.x/2;return Vector3.one*(.4f*mass*r*r);}
            if(type=="cylinder"){float r=scale.x/2,h=scale.y;float side=mass*(3*r*r+4*h*h)/12;return new Vector3(side,mass*r*r/2,side);}
            if(type=="capsule")
            {
                float r=scale.x/2,h=Mathf.Max(0,scale.y-r);
                float caps=mass*(2*r)/(2*r+3*h),middle=mass-caps;
                float axial=(.4f*caps+.5f*middle)*r*r;
                float side=middle*(3*r*r+4*h*h)/12+caps*(.4f*r*r+h*h+.75f*h*r);
                return new Vector3(side,axial,side);
            }
            return new Vector3(mass*(scale.y*scale.y+scale.z*scale.z)/12,mass*(scale.x*scale.x+scale.z*scale.z)/12,mass*(scale.x*scale.x+scale.y*scale.y)/12);
        }
        /// snow.rs: whether a lump lies, rolls or slides on something (what comes at the ground faster than 1 m/s is coming down on it).
        // A board can be only 3 cm above a drift. Use the nearest solid
        // under the ball, including loose planks, and skip its own replica.
        static readonly RaycastHit[] ballHits = new RaycastHit[16];
        internal static bool BallSupport(Transform ball, Vector3 centre, float radius, out RaycastHit support)
        {
            // A fast landing can put a small ball's centre just inside the
            // floor. Match snow_step without extending the reach below it.
            const float lift = .05f;
            var origin = centre + Vector3.up * lift;
            float reach = lift + radius * 1.25f + .05f;
            var hits = ballHits;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, reach, Solids(), QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, Vector3.down, reach, Solids(), QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            support = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; ++i)
            {
                var h = hits[i];
                if (h.distance >= nearest || !SolidForProp(h.collider, ball)) continue;
                nearest = h.distance;
                support = h;
            }
            return support.collider;
        }

        bool Grounded(Item item,Vector3 p,float r,Vector3 v)
            => BallSupport(item.Root.transform,p,r,out var hit) && Vector3.Dot(v,hit.normal)>-1;
        /// snow.rs snow_lump_below: another lump (out of stock) under this one, touching.
        bool LumpBelow(Item self,Vector3 at,float r)
        {
            foreach(var o in items)
            {
                if(o==self||o.Kind!="snow_lump"||Snowmen.StateOf(o.Index)<=0)continue;
                float ro=LumpRadius(o.Index);var q=o.Shown;
                if(ro>0&&q.y<at.y&&Vector3.Distance(q,at)<(r+ro)*1.15f)return true;
            }
            return false;
        }
        /// snow.rs snow_step: the lump a lump let go here would stick on (not one held or rolling; the top of a snowman under
        /// four high), its middle and the two radii together.
        bool Under(Item self,Vector3 at,float r,out Vector3 other,out float reach)
        {
            other=default;reach=0;bool found=false;
            foreach(var o in items)
            {
                if(o==self||o.Kind!="snow_lump"||!o.Placed)continue;
                int state=Snowmen.StateOf(o.Index);float ro=LumpRadius(o.Index);
                if(state<=0||ro<r*.95f)continue;
                if(state==1&&(o.Holders>0||!o.Asleep&&o.Velocity.magnitude>.2f))continue;
                if(state==2&&!Snowmen.Stackable(o.Index))continue;
                var q=o.ToPosition;float d=Vector3.Distance(at,q),both=r+ro;
                if(d>both*.7f&&d<both*1.08f&&at.y-q.y>both*.5f){other=q;reach=both;found=true;}
            }
            return found;
        }
        // The pose stream and the snow list can arrive in either order. Initial placements and older servers have three fields.
        static bool SnowReady(Item item,JArray row)=>item.Placed&&row!=null&&row.Count>=3&&
            ((int)row[1]==1||(int)row[1]==2||(int)row[1]==Snowmen.Coal)&&(row.Count<4||item.Tick>=(ulong)row[3]);
        internal static bool SnowVisible(int index,JArray row)
        {
            if(!instance||(uint)index>=(uint)instance.items.Length)return false;
            var item=instance.items[index];
            return item.Kind=="snow_lump"&&SnowReady(item,row)&&item.Root&&item.Root.activeInHierarchy;
        }
        float LumpRadius(int index)
        {
            var snow=NativeCabaretClient.World?["snow"] as JObject;int first=(int?)snow?["first"]??-1;
            if(first<0||index<first||!(snow["lumps"] is JArray lumps)||index-first>=lumps.Count||!(lumps[index-first] is JArray lump))return 0;
            return (int)lump[0]*.01f;
        }
        // What a prop moved by this client (held, thrown, or carried forward to now) cannot pass through: the world and other
        // props, as the server has them. Not players: the server has those where this client does not yet know.
        static readonly Collider[] around=new Collider[32];static int solids=-1;
        static int Solids()
        {
            if(solids!=-1)return solids;int layer=LayerMask.NameToLayer("PhysGrabObject"),mask=0;
            for(int l=0;l<32;l++)if(layer<0||!Physics.GetIgnoreLayerCollision(layer,l))mask|=1<<l;
            return solids=mask;
        }
        bool Solid(Collider c,Item self) => c!=self.Collider && SolidForProp(c,self.Root.transform);
        static bool SolidForProp(Collider c,Transform self)
        {
            if(!c||c.isTrigger||(self&&c.transform.IsChildOf(self)))return false;
            var pc=PlayerController.instance;var avatar=PlayerAvatar.instance;
            if(pc&&(c==pc.col||c.transform.IsChildOf(pc.transform)))return false;
            return !(avatar&&c.transform.IsChildOf(avatar.transform));
        }
        // Fast throws and extrapolated observer poses can clear a whole wall between overlap tests.
        // Sweep the translation first. For cylinders use an inscribed capsule, then the actual convex
        // mesh for the overlap pass. Never let the prop's own kinematic copy stop its flight.
        readonly RaycastHit[] sweepHits=new RaycastHit[32];
        bool Sweep(Item item,Vector3 from,ref Vector3 to,Quaternion q,Vector3 scale,int mask,ref Vector3 velocity,bool firstHit=false)
        {
            var half=Extent(item.Type,scale);
            float radius=Mathf.Min(half.x,Mathf.Min(half.y,half.z));
            bool contact=false;
            for(int pass=0;pass<3;pass++)
            {
                var delta=to-from;
                if(delta.sqrMagnitude<=(firstHit?1e-10f:radius*radius))break;
                float distance=delta.magnitude;var dir=delta/distance;
                int count;
                if(item.Type=="box")count=Physics.BoxCastNonAlloc(from,half,dir,sweepHits,q,distance,mask,QueryTriggerInteraction.Ignore);
                else if(half.y>radius)
                {
                    var axis=q*Vector3.up*(half.y-radius);
                    count=Physics.CapsuleCastNonAlloc(from+axis,from-axis,radius,dir,sweepHits,distance,mask,QueryTriggerInteraction.Ignore);
                }
                else count=Physics.SphereCastNonAlloc(from,radius,dir,sweepHits,distance,mask,QueryTriggerInteraction.Ignore);
                Collider nearest=null;var normal=Vector3.zero;
                for(int i=0;i<count;i++)
                {
                    var hit=sweepHits[i];var other=hit.collider;
                    if(hit.distance>distance||!Solid(other,item))continue;
                    var away=hit.normal;
                    // At zero distance the cast reports -dir, even for a parallel floor.
                    // Sample 1 mm ahead to distinguish a throw into a wall from one leaving it.
                    if(hit.distance<=0&&!Physics.ComputePenetration(item.Collider,from+dir*.001f,q,other,
                        other.transform.position,other.transform.rotation,out away,out _))continue;
                    if(Vector3.Dot(away,dir)>=-.0001f)continue;
                    nearest=other;distance=hit.distance;normal=away;
                }
                if(!nearest)break;
                contact=true;
                from+=dir*distance;
                if(firstHit){to=from;return true;}
                Respond(item,nearest,from,normal,ref velocity);
                // Continue along the surface. Sweep again in case the slide also meets a wall.
                to=from+Vector3.ProjectOnPlane(to-from,normal);
            }
            return contact;
        }
        void Respond(Item item,Collider other,Vector3 p,Vector3 normal,ref Vector3 v)
        {
            float incoming=-Vector3.Dot(v,normal);if(incoming<=0)return;
            byCollider.TryGetValue(other,out var surface);
            // The world's default floor has friction 0.7 and no bounce. PhysX averages the pair
            // and suppresses restitution below the host's 2 m/s bounce threshold.
            float bounce=incoming>2?(item.Restitution+(surface?.Restitution??0))*.5f:0;
            v+=normal*(incoming*(1+bounce));
            if(item.Type!="box")return;
            float mu=(item.Friction+(surface?.Friction??.7f))*.5f;
            if(CabaretPlugin.Active&&CabaretPlugin.Active.Icy(p+Vector3.down*.1f))mu=Mathf.Min(.03f,surface?.Friction??.7f);
            var along=Vector3.ProjectOnPlane(v,normal);
            v-=Vector3.ClampMagnitude(along,incoming*(1+bounce)*mu);
        }
        Vector3 Clear(Item item,Vector3 from,Vector3 p,Quaternion q,ref Vector3 v,out bool contact,bool firstHit=false)
        {
            contact=false;var c=item.Collider;if(!c)return p;var s=c.transform.lossyScale;int n,mask=Solids();
            contact=Sweep(item,from,ref p,q,s,mask,ref v,firstHit);
            if(contact&&firstHit)return p;
            switch(item.Type)
            {
                // snow.rs uses a 2 cm contact tolerance after the physics step.
                case "sphere":n=Physics.OverlapSphereNonAlloc(p,s.x/2+(firstHit?.02f:.01f),around,mask,QueryTriggerInteraction.Ignore);break;
                case "capsule":{float r=s.x/2;var axis=q*Vector3.up*Mathf.Max(0,s.y-r);n=Physics.OverlapCapsuleNonAlloc(p+axis,p-axis,r+.01f,around,mask,QueryTriggerInteraction.Ignore);break;}
                case "cylinder":n=Physics.OverlapBoxNonAlloc(p,new Vector3(s.x/2+.01f,s.y+.01f,s.z/2+.01f),around,q,mask,QueryTriggerInteraction.Ignore);break;
                default:n=Physics.OverlapBoxNonAlloc(p,s/2+Vector3.one*.01f,around,q,mask,QueryTriggerInteraction.Ignore);break;
            }
            for(int pass=0;pass<3;pass++)
            {
                bool moved=false;
                for(int i=0;i<n;i++)
                {
                    var other=around[i];if(!Solid(other,item))continue;
                    if(firstHit){contact=true;return p;}
                    if(!Physics.ComputePenetration(c,p,q,other,other.transform.position,other.transform.rotation,out var away,out float depth)||depth<=0)continue;
                    p+=away*depth;moved=contact=true;
                    Respond(item,other,p,away,ref v);
                }
                if(!moved)break;
            }
            return p;
        }
    }
    // The body is moved by the server, so contacts seen by the local copy are not
    // real impacts. The stock detector stays attached because the grabber reads it,
    // but its damage, break and impact effects must not run from those contacts
    // (they also assume prefab data a prop built in code does not have).
    [HarmonyPatch(typeof(PhysGrabObjectImpactDetector),"OnCollisionStay")]
    internal static class NativePropImpacts{static bool Prefix(PhysGrabObjectImpactDetector __instance)=>!NativeProps.Owns(__instance);}
}
