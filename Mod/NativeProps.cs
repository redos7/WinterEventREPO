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
            internal Vector3 FromPosition,ToPosition;internal Quaternion FromRotation=Quaternion.identity,ToRotation=Quaternion.identity;
            internal float Arrived,Span=.05f;internal ulong Tick;internal int Holder,Holders;internal bool Asleep,Placed;internal LineRenderer Beam;
            internal string Kind;internal Vector3 Size;internal Renderer Plain;internal bool Modelled;internal Transform Tag;
            internal Vector3 Position(float now)=>Vector3.Lerp(FromPosition,ToPosition,Mathf.Clamp01((now-Arrived)/Span));
            internal Quaternion Rotation(float now)=>Quaternion.Slerp(FromRotation,ToRotation,Mathf.Clamp01((now-Arrived)/Span));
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
        string built;ulong appliedFull;JArray appliedFrom;int sent=-1;float sentAt,nextDrop;
        internal static int Count=>instance?instance.items.Length:0;
        /// The prop the local player holds and the server agrees they hold, or -1.
        internal static int InHand=>instance&&instance.sent>=0&&Mine()==instance.sent?instance.sent:-1;
        /// A prop that brings its own model (a drink): where it is, how tall, and its plain shape put out of sight.
        internal static Transform Claim(int index,out float height)
        {
            height=0;if(!instance||index<0||index>=instance.items.Length||!instance.items[index].Root)return null;
            var item=instance.items[index];item.Modelled=true;if(item.Plain)item.Plain.enabled=false;height=item.Size.y;return item.Root.transform;
        }
        /// A prop that stands fast for now (a lump of snow in a snowman): prediction treats it as a wall, not as a thing to shove aside.
        internal static void Firm(int index,bool firm){if(instance&&index>=0&&index<instance.items.Length)instance.items[index].Pushable=!firm;}
        /// Where the prop of a kind closest to a point is right now.
        internal static bool Nearest(string kind,Vector3 to,out Vector3 at)
        {
            at=default;if(!instance)return false;float best=float.MaxValue;
            foreach(var item in instance.items){if(item.Kind!=kind||!item.Root)continue;float d=(item.Root.transform.position-to).sqrMagnitude;if(d<best){best=d;at=item.Root.transform.position;}}
            return best<float.MaxValue;
        }
        /// Prediction walks through the sides of pushable props: the server lets a walking player shove them aside, so treating them as walls would stall the local view until the correction arrives. Their tops still carry weight.
        internal static bool Yields(Collider collider,Vector3 normal)=>instance&&collider&&normal.y<.5f&&instance.byCollider.TryGetValue(collider,out var item)&&item.Pushable;
        void Awake(){instance=this;}
        void OnDestroy(){if(instance==this)instance=null;Clear();}
        void Clear()
        {
            foreach(var item in items)if(item.Root)Destroy(item.Root);
            foreach(var o in owned)if(o)Destroy(o);
            owned.Clear();items=Array.Empty<Item>();byCollider.Clear();impacts.Clear();built=null;sent=-1;appliedFull=0;appliedFrom=null;
        }
        void Build(string source)
        {
            Clear();built=source;
            // (As many as the prop stream can name: an index is one byte there.)
            var defs=JArray.Parse(source);if(defs.Count>255)throw new InvalidOperationException("Too many props");
            var list=new List<Item>();
            for(int i=0;i<defs.Count;i++)list.Add(Create(i,(JObject)defs[i]));
            items=list.ToArray();
        }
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
            var renderer=visual.GetComponent<Renderer>();renderer.sharedMaterial=Look(kind,index,scale);renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            var grab=root.AddComponent<PhysGrabObject>();var impact=root.AddComponent<PhysGrabObjectImpactDetector>();
            // A prefab would carry these serialized; a component added in code has null events and throws on its first contact.
            foreach(var field in typeof(PhysGrabObjectImpactDetector).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic))
                if(field.FieldType==typeof(UnityEngine.Events.UnityEvent)&&field.GetValue(impact)==null)field.SetValue(impact,new UnityEngine.Events.UnityEvent());
            var item=new Item{Root=root,Body=body,Grab=grab,Collider=collider,Pushable=(bool?)def["pushable"]!=false,Kind=kind,Size=scale,Plain=renderer};
            if(type=="capsule")item.Size=new Vector3(scale.x,scale.y*2,scale.z);else if(type=="cylinder")item.Size=new Vector3(scale.x,scale.y*2,scale.z);
            // A weight says what it weighs: the scale puzzle is arithmetic, not guesswork.
            if(kind=="weight")
            {
                var tag=new GameObject("Mass").AddComponent<TMPro.TextMeshPro>();tag.transform.SetParent(root.transform,false);tag.transform.localPosition=Vector3.up*(item.Size.y/2+.16f);
                var font=Resources.FindObjectsOfTypeAll<TMPro.TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);if(font)tag.font=font;
                tag.rectTransform.sizeDelta=new Vector2(.7f,.22f);tag.alignment=TMPro.TextAlignmentOptions.Center;tag.enableAutoSizing=true;tag.fontSizeMin=.3f;tag.fontSizeMax=2.2f;tag.color=new Color(1f,.9f,.6f);tag.text=((float?)def["mass"]??1).ToString("0.0")+" кг";item.Tag=tag.transform;
            }
            // The cellar's one lantern is the room's light: it is carried, set down and fought over.
            if(kind=="lantern")
            {
                var flame=new GameObject("Lantern flame").AddComponent<Light>();flame.transform.SetParent(root.transform,false);flame.transform.localPosition=Vector3.up*.05f;
                flame.type=LightType.Point;flame.color=new Color(1f,.74f,.42f);flame.range=6.5f;flame.intensity=2.1f;flame.shadows=LightShadows.None;
            }
            byCollider[collider]=item;impacts.Add(impact);
            var beam=new GameObject("Holder beam").AddComponent<LineRenderer>();beam.transform.SetParent(root.transform,false);beam.useWorldSpace=true;beam.positionCount=2;beam.startWidth=.035f;beam.endWidth=.012f;beam.material=BeamMaterial();beam.enabled=false;beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;item.Beam=beam;
            return item;
        }
        Material beamMaterial;
        Material BeamMaterial(){if(!beamMaterial){beamMaterial=new Material(Shader.Find("Sprites/Default")){color=new Color(1f,.62f,.18f,.55f)};owned.Add(beamMaterial);}return beamMaterial;}
        static readonly Dictionary<string,(string asset,Color tint)> Models=new Dictionary<string,(string,Color)>
        {
            {"gift",("gift_parcel",Color.white)},{"trunk",("travel_trunk",Color.white)},{"chest",("travel_trunk",Color.white)},{"keg",("oak_keg",Color.white)},{"crate",("wooden_crate",Color.white)},
            {"weight",("brass_weight",Color.white)},{"plank",("wooden_plank",Color.white)},
            {"gear_1",("brass_gear",Color.white)},{"gear_2",("brass_gear",Color.white)},{"gear_3",("brass_gear",Color.white)},{"gear_4",("brass_gear",Color.white)},
            {"food_cheese",("cheese_wheel",Color.white)},{"food_bread",("bread_loaf",Color.white)},{"food_pumpkin",("pumpkin",Color.white)},{"food_fish",("fish_board",Color.white)},{"food_flour",("flour_sack",Color.white)},
            {"book_red",("book_stack",new Color(1f,.42f,.38f))},{"book_green",("book_stack",new Color(.5f,.95f,.55f))},{"book_blue",("book_stack",new Color(.5f,.65f,1f))},{"book_gold",("book_stack",new Color(1f,.85f,.4f))},
            {"lantern",("storm_lantern",Color.white)},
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
            }
        }
        // Wrapped parcels, snowballs, kegs, banded trunks and crates; anything else is plain brass-grey.
        Material Look(string kind,int index,Vector3 scale)
        {
            var material=new Material(Shader.Find("Standard"));owned.Add(material);
            Color main=new Color(.55f,.53f,.5f);float smooth=.25f;Color ribbon=Color.clear;
            if(kind=="gift"){main=Wrapping[index%Wrapping.Length];ribbon=index%2==0?new Color(.86f,.72f,.32f):new Color(.92f,.92f,.9f);smooth=.45f;}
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
            if(item.Placed&&tick<=item.Tick)return;
            float now=Time.unscaledTime;
            if(!item.Placed||Vector3.Distance(item.ToPosition,position)>2){item.FromPosition=position;item.FromRotation=rotation;item.Span=.001f;}
            else{item.FromPosition=item.Position(now);item.FromRotation=item.Rotation(now);item.Span=asleep?.05f:Mathf.Clamp(now-item.Arrived,.04f,.12f);}
            item.ToPosition=position;item.ToRotation=rotation;item.Arrived=now;item.Tick=tick;item.Holder=holder;item.Holders=holders;item.Asleep=asleep;item.Placed=true;
        }
        /// Event188 NP01: moving props between full snapshots.
        internal static void Observe(byte[] frame,ulong epoch)
        {
            var self=instance;if(!self||frame.Length<22||BitConverter.ToUInt32(frame,0)!=0x3130504e||BitConverter.ToUInt64(frame,4)!=epoch)return;
            int count=frame[21];if(count>40||frame.Length!=22+count*24||frame[20]!=self.items.Length)return;
            ulong tick=BitConverter.ToUInt64(frame,12);
            for(int o=22;o<frame.Length;o+=24)
            {
                var position=new Vector3(BitConverter.ToSingle(frame,o+4),BitConverter.ToSingle(frame,o+8),BitConverter.ToSingle(frame,o+12));
                var rotation=new Quaternion(BitConverter.ToInt16(frame,o+16)/32767f,BitConverter.ToInt16(frame,o+18)/32767f,BitConverter.ToInt16(frame,o+20)/32767f,BitConverter.ToInt16(frame,o+22)/32767f);
                float norm=rotation.x*rotation.x+rotation.y*rotation.y+rotation.z*rotation.z+rotation.w*rotation.w;
                if(float.IsNaN(position.x+position.y+position.z)||float.IsInfinity(position.x+position.y+position.z)||norm<.9f||norm>1.1f)return;
                self.Accept(frame[o],position,rotation.normalized,BitConverter.ToUInt16(frame,o+2),frame[o+1]>>1,(frame[o+1]&1)!=0,tick);
            }
        }
        void Update()
        {
            if(!NativeCabaretClient.Active){if(items.Length>0)Clear();return;}
            string source=NativeCabaretClient.Client.CurrentRoom.CustomProperties["native_prop_defs"] as string;
            if(source!=built)
            {
                try{if(string.IsNullOrEmpty(source))Clear();else Build(source);}
                catch(Exception e){Debug.LogWarning("[Native Cabaret] Props unavailable: "+e.GetType().Name+" "+e.Message);Clear();built=source;}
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
            SyncGrab();Dress();
            if(Camera.main)foreach(var item in items)if(item.Tag)item.Tag.rotation=Quaternion.LookRotation(item.Tag.position-Camera.main.transform.position,Vector3.up);
            float now=Time.unscaledTime;int me=CabaretNetwork.Actor;
            foreach(var item in items)
            {
                bool remote=item.Holders>0&&item.Holder!=me&&item.Root.activeSelf;var mount=remote?NativeCabaretClient.FindGuest(item.Holder):null;
                item.Beam.enabled=mount;
                if(mount){item.Beam.SetPosition(0,mount.position+mount.rotation*new Vector3(.18f,1.05f,.25f));item.Beam.SetPosition(1,item.Root.transform.position);}
            }
        }
        // The stock body would otherwise simulate locally the moment the level finished generating.
        void FixedUpdate()
        {
            float now=Time.unscaledTime;
            foreach(var item in items)
            {
                if(!item.Root)continue;
                if(item.Placed&&!item.Root.activeSelf){item.Root.transform.SetPositionAndRotation(item.ToPosition,item.ToRotation);item.Root.SetActive(true);}
                if(!item.Root.activeSelf)continue;
                item.Grab.OverrideKinematic(.5f);item.Body.isKinematic=true;
                var position=item.Position(now);var rotation=item.Rotation(now);
                if(Vector3.Distance(item.Body.position,position)>2){item.Body.position=position;item.Body.rotation=rotation;}
                else{item.Body.MovePosition(position);item.Body.MoveRotation(rotation);}
            }
        }
        // Mirror the stock grabber's state to the server, and the server's refusal back to the grabber.
        void SyncGrab()
        {
            var grabber=PhysGrabber.instance;int held=-1;
            if(grabber&&grabber.grabbed)
            {
                var target=Grabbed(grabber);
                if(target)for(int i=0;i<items.Length;i++)if(items[i].Grab==target){held=i;break;}
            }
            if(held!=sent)
            {
                if(sent>=0&&Mine()==sent){NativeCabaretClient.PropAction(new JObject{{"action","prop_release"}});nextDrop=Time.unscaledTime+.4f;}
                if(held>=0){var point=grabber.physGrabPoint.position;NativeCabaretClient.PropAction(new JObject{{"action","prop_grab"},{"prop",held},{"point",new JArray(point.x,point.y,point.z)}});sentAt=Time.unscaledTime;}
                sent=held;
            }
            // The server refused or ended the hold (out of reach from its point of view, too many holders, prop returned home): let go locally too.
            else if(held>=0&&Time.unscaledTime-sentAt>.75f&&Mine()!=held){grabber.ReleaseObject(-1);sent=-1;}
            // The reverse: nothing in hand here, but the server still has a hold (a tap released before the grab was confirmed). Drop it there.
            if(held<0&&Mine()>=0&&Time.unscaledTime>=nextDrop){NativeCabaretClient.PropAction(new JObject{{"action","prop_release"}});nextDrop=Time.unscaledTime+.4f;}
        }
        static int Mine(){var own=StageRoles.Mine;return own?["grab"]!=null&&own["grab"].Type==JTokenType.Integer?(int)own["grab"]:-1;}
        /// The stock grabber's pull point and target orientation for the prop held by the local player.
        internal static bool Aim(out Vector3 pull,out Quaternion turn)
        {
            pull=default;turn=Quaternion.identity;var self=instance;var grabber=PhysGrabber.instance;
            if(!self||self.sent<0||!grabber||!grabber.grabbed||!grabber.playerAvatar||!grabber.playerAvatar.localCamera)return false;
            var view=grabber.playerAvatar.localCamera.GetOverrideTransform();if(!view)return false;
            pull=grabber.physGrabPointPullerPosition;
            // Same target the stock object would turn itself toward: its orientation at grab time relative to the camera, plus rotation input.
            var twist=Turned(grabber);var forward=view.TransformDirection(twist*grabber.cameraRelativeGrabbedForward);var up=view.TransformDirection(twist*grabber.cameraRelativeGrabbedUp);
            if(forward.sqrMagnitude<1e-6f||up.sqrMagnitude<1e-6f)return false;
            turn=Quaternion.LookRotation(forward,up);
            return !(float.IsNaN(pull.x+pull.y+pull.z)||float.IsNaN(turn.x+turn.y+turn.z+turn.w));
        }
    }
    // The body is moved by the server, so contacts seen by the local copy are not
    // real impacts. The stock detector stays attached because the grabber reads it,
    // but its damage, break and impact effects must not run from those contacts
    // (they also assume prefab data a prop built in code does not have).
    [HarmonyPatch(typeof(PhysGrabObjectImpactDetector),"OnCollisionStay")]
    internal static class NativePropImpacts{static bool Prefix(PhysGrabObjectImpactDetector __instance)=>!NativeProps.Owns(__instance);}
}
