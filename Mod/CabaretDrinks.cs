using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    [DefaultExecutionOrder(15600)]
    internal sealed class DrinkPresentation : MonoBehaviour { internal CabaretDrinks Drinks;void LateUpdate(){Drinks?.Frame();} }
    // The drinks on the tables. On the Event Server each is a thing of the world (Server/src/drinks.rs): taken
    // with the game's own grab, carried, set down, knocked over, thrown. This only shows what the server says:
    // the vessel rides the server's prop, what is in it goes down sip by sip (a liquid: DrinkLiquid), and a drink
    // that leaves its cup (poured out, knocked over, or thrown at somebody) is seen and heard to.
    internal sealed class CabaretDrinks : IDisposable
    {
        internal static readonly string[] Names={"Cocoa with marshmallows","Heart latte","Lemon tea","Mulled wine","Sparkling wine","Cranberry cocktail"};
        internal static readonly string[] Russian={L.T("Какао с маршмеллоу"),L.T("Латте"),L.T("Чай с лимоном"),L.T("Глинтвейн"),L.T("Игристое"),L.T("Клюквенный коктейль")};
        // What is in each: its colour, how high it stands in the vessel and how wide (metres, the model's own), and where the vessel's axis is.
        static readonly Color[] Liquid={new Color(.33f,.20f,.13f),new Color(.70f,.53f,.37f),new Color(.74f,.47f,.12f),new Color(.42f,.05f,.10f),new Color(.93f,.84f,.52f),new Color(.72f,.09f,.24f)};
        static readonly Vector3[] Surface={new Vector3(.002f,.136f,.055f),new Vector3(-.021f,.147f,.105f),new Vector3(-.017f,.123f,.080f),new Vector3(-.001f,.134f,.047f),new Vector3(-.001f,.222f,.029f),new Vector3(0,.158f,.054f)};
        readonly VenueModel hall;
        readonly Transform[] places;
        readonly Vector3[] homes;
        readonly Quaternion[] rotations;
        readonly GameObject[] vessels;DrinkLiquid[] liquids;
        readonly int[] riding,spilt;
        struct PendingSpill
        {
            internal ulong Tick;
            internal double Lead,Due;
            internal float Amount;
            internal Spill Prepared;
        }
        PendingSpill[] pendingSpill;
        readonly DrinkModels models=new DrinkModels();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly List<Spill> spills=new List<Spill>();
        AudioClip splashSound,pourSound;
        float held=-1;double wetUntil;int wetKind;bool thrown;
        // The stall's stock: one cup of each kind after the tables' thirty (Server/src/drinks.rs).
        internal const int Stock=6;readonly Texture2D[] pictures=new Texture2D[Stock];int boughtKind=-1;float boughtAt=-10;
        // The host's gift cups follow the stall's: two of each kind (Server/src/festive_gifts.rs), shown only while out.
        internal const int GiftCups=12;static CabaretDrinks live;
        Transform[] thirds=Array.Empty<Transform>();int Later=>places.Length+Stock+GiftCups;
        Transform Home(int i)=>i<places.Length?places[i]:thirds[i-Later];
        /// A vessel of its own, full (for its picture in the bar: BagBar.cs).
        internal static GameObject Vessel(int kind,Transform parent)=>live?.models.Create(kind,parent);
        /// Which of the six drinks this prop is a cup of, or -1.
        internal static int KindOfProp(int prop){var state=NativeCabaretClient.Drinks;if(prop<0||state==null)return -1;for(int i=0;i<state.Count;i++)if((int?)state[i]?["prop"]==prop)return i%6;return -1;}
        internal static Texture2D DrinkPicture(int kind)=>live!=null&&kind>=0&&kind<Stock?live.Picture(kind):null;
        internal CabaretDrinks(VenueModel hall)
        {
            this.hall=hall;
            places=hall.Root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Place ",StringComparison.Ordinal)).OrderBy(t=>t.name).ToArray();
            if(places.Length!=30)throw new InvalidOperationException("Expected thirty tabletop drinks");
            homes=places.Select(t=>t.position).ToArray();rotations=places.Select(t=>t.rotation).ToArray();vessels=new GameObject[places.Length+Stock+GiftCups+hall.ThirdCups.Length];
            riding=Enumerable.Repeat(-1,vessels.Length).ToArray();spilt=Enumerable.Repeat(-1,vessels.Length).ToArray();
            // (Here, not at the end of Fill: news of the cups comes in while the hall is still being built, and failed the join.)
            pendingSpill=new PendingSpill[vessels.Length];
        }
        /// (2.34.40) The cups themselves, one a step while the hall is built behind the loading screen.
        internal System.Collections.IEnumerator Fill()
        {
            live=this;
            for(int i=0;i<places.Length;i++) {vessels[i]=models.Create(i%6,places[i]);places[i].GetComponent<MeshFilter>().sharedMesh=null;places[i].GetComponent<Renderer>().enabled=false;yield return null;}
            // The stall's cups have no place of their own here: they are shown where the server has them, and not at all without it.
            for(int k=0;k<Stock+GiftCups;k++){vessels[places.Length+k]=models.Create(k%6,hall.Root.transform);vessels[places.Length+k].SetActive(false);yield return null;}
            // (2.34.46) The third chairs' cups are the last in the list. An earlier server has none, and then none is shown.
            thirds=new Transform[hall.ThirdCups.Length];
            for(int k=0;k<thirds.Length;k++)
            {
                thirds[k]=new GameObject("Third chair cup place "+(k+1)).transform;thirds[k].SetParent(hall.Root.transform,false);thirds[k].localPosition=hall.ThirdCups[k];
                vessels[Later+k]=models.Create(k%6,thirds[k]);vessels[Later+k].SetActive(!NativeCabaretClient.Active);yield return null;
            }
            yield return null;
            liquids=vessels.Select(v=>v.GetComponent<DrinkLiquid>()).ToArray();
            yield return null;
            // Build shared resources during venue setup. On a long route there
            // can be less than one frame left to prepare the very first pour.
            try
            {
                streams=new DrinkStreams(hall.Root.transform,SpillPaint(),models.Pouring);DrinkLiquid.Runs=RunsOver;DrinkLiquid.Falls=(from,mesh,skin,at,turn,pace)=>streams?.Drop(mesh,skin,at,turn,pace);
                DrinkLiquid.LookOf=models.Look;
                running=new DrinkSounds(hall.Root.transform,owned);
                splashSound=EventFoley.Effect("splash",owned);
                pourSound=EventFoley.Effect("pour",owned);
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Drink effects: "+e.Message);}
        }
        // Use the reliable update's tick, before faster motion packets advance the room tick.
        // Repeated snapshots must not postpone a spill. The first snapshot is just a baseline.
        const double SpillDelay=.12,MaxSpillDelay=.64;
        internal static void Receive(JArray before,JArray after,ulong tick)
        {
            if(live==null||before==null||after==null)return;
            int n=Math.Min(live.pendingSpill.Length,Math.Min(before.Count,after.Count));
            for(int i=0;i<n;i++)
            {
                int previous=(int?)before[i]["spilt"]??0;
                if(((int?)after[i]["spilt"]??0)<=previous)continue;
                // A baseline, sip and spill can all arrive before the first render.
                // Only an observed increment is a new event for this client.
                if(live.spilt[i]<0)live.spilt[i]=previous;
                float poured=live.liquids?[i]?live.liquids[i].Remaining:Mathf.Clamp((int?)before[i]["sips"]??0,0,3)/3f;
                // A reliable patch may be sent several ticks after the release.
                // Keep the server's deadline, including negative lead on a late patch.
                var at=after[i]["spill_at"];
                double lead=at?.Type==JTokenType.Integer
                    ? Math.Min(MaxSpillDelay,((double)at-tick)/NativeCabaretClient.TickHz) : SpillDelay;
                live.pendingSpill[i].Prepared?.Dispose();
                live.pendingSpill[i]=new PendingSpill{Tick=tick,Lead=lead,Amount=poured};
            }
        }
        // ---- what the server says, shown
        internal void Frame()
        {
            // Only the cups whose thirds do not say it all are listed (pour.rs cup_rows).
            var told=NativeCabaretClient.Cups;if(!ReferenceEquals(told,amountsFrom)){amountsFrom=told;amounts.Clear();if(told!=null)foreach(var r in told)amounts[(int)r[0]]=r;}
            float way=(NativeCabaretClient.Client?.LoadBalancingPeer?.RoundTripTime??0)/2000f+.03f;
            var state=NativeCabaretClient.Drinks;bool live=state!=null&&state.Count>=places.Length&&state[0] is JObject first&&first["prop"]!=null;
            for(int i=0;i<vessels.Length;i++)
            {
                var vessel=vessels[i];if(!vessel)continue;
                var d=live&&i<state.Count?state[i]:null;int prop=(int?)d?["prop"]??-1;
                float height=0;var root=prop>=0?NativeProps.Claim(prop,out height):null;
                if(root)
                {
                    // The vessel stands in the server's cylinder: its foot on the cylinder's foot, its axis on the cylinder's.
                    if(riding[i]!=prop||vessel.transform.parent!=root)
                    {
                        riding[i]=prop;float foot=vessel.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;var s=Surface[i%6];
                        vessel.transform.SetParent(root,false);vessel.transform.localPosition=new Vector3(-s.x,-height/2-foot,0);vessel.transform.localRotation=Quaternion.identity;
                    }
                    vessel.SetActive(root.gameObject.activeInHierarchy);
                }
                else if(i>=places.Length&&(i<Later||NativeCabaretClient.Active)){if(vessel.activeSelf)vessel.SetActive(false);riding[i]=-1;}
                else if(vessel.transform.parent!=Home(i))
                {
                    // No server (a visit hosted by a player) or the props are not there yet: the cup stands at its place.
                    riding[i]=-1;float foot=vessel.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;
                    vessel.transform.SetParent(Home(i),false);vessel.transform.localPosition=Vector3.up*(-.01f-foot);vessel.transform.localRotation=Quaternion.identity;vessel.SetActive(true);
                }
                int count=(int?)d?["spilt"]??0;
                int sips=(int?)d?["sips"]??3;
                bool newSpill=d!=null&&spilt[i]>=0&&count>spilt[i]&&sips==0;
                // Gate the empty glass, garnish, burst, sound and hit feedback together.
                // A refill or disconnect cancels any pending presentation.
                ref var pending=ref pendingSpill[i];
                if(newSpill)
                {
                    // Resolve only after queued motion samples have updated the clock.
                    // Do the collision queries and mesh construction before the visible frame.
                    if(pending.Due==0)pending.Due=pending.Tick==0&&pending.Lead==0
                        ? Time.realtimeSinceStartupAsDouble : NativeProps.PresentationTime(pending.Tick,pending.Lead);
                    if(pending.Prepared==null&&d["spill"] is JArray where&&where.Count==6)
                    {
                        float poured=pending.Amount>0?pending.Amount:liquids[i].Remaining;
                        pending.Prepared=Prepare(i%6,where,(bool?)d["thrown"]==true,
                            unchecked(i*397^count),poured>0?Mathf.Clamp01(poured):1f,pending.Due,d["gulp"]);
                    }
                    // Present on the nearest frame. Never use half a hitch as the
                    // tolerance and never move the flight's original start time.
                    double halfFrame=Math.Min(1.0/120,Time.unscaledDeltaTime*.5);
                    if(Time.realtimeSinceStartupAsDouble+halfFrame<pending.Due)continue;
                }
                else pending.Prepared?.Dispose();
                // Older worlds have the event counter but no cause for an already-empty cup.
                bool emptyBySpill=(bool?)d?["spilled_empty"]??(sips==0&&(newSpill||liquids[i].SpilledEmpty));
                amounts.TryGetValue(i,out var row);
                liquids[i].SetContents(sips==0?0:row!=null?(int)row[1]/1000f:sips/3f,emptyBySpill,d!=null&&spilt[i]<0,newSpill,way);
                if(d!=null&&sips>0)liquids[i].Toppings(row is JArray told4&&told4.Count>3?(int)told4[3]:~0,false,!liquids[i].RanLately);
                liquids[i].Strangers(row is JArray told5&&told5.Count>4&&sips>0?told5[4] as JArray:null);
                if(liquids[i].Sipped)
                {
                    // Somebody else drinks: heard and seen at their mouth.
                    liquids[i].Sipped=false;int who=(int?)d?["owner"]??0;
                    if(who!=0&&who!=CabaretNetwork.Actor)swallows.Add(new Swallow{Actor=who,Left=1,Next=Time.realtimeSinceStartupAsDouble+.12});
                }
                if(((int?)d?["owner"]??0)!=0)liquids[i].SteadyUntil=Time.time+1.5f;
                liquids[i].Held=root&&prop>=0&&prop==NativeProps.InHand;
                // As with the Martini, only the host can empty a glass. A predicted hand pose can
                // cross the limit and be corrected without a spill. Play each confirmed event once.
                if(newSpill&&pending.Prepared!=null)
                {
                    if(spills.Count>=12){spills[0].Dispose();spills.RemoveAt(0);}
                    pending.Prepared.Show();
                    spills.Add(pending.Prepared);
                    var hit=d["hit"] as JArray;
                    double age=Time.realtimeSinceStartupAsDouble-pending.Due;
                    // What went into somebody's mouth is swallowed, and is not in their face.
                    int drinker=(int?)d["gulp"]?["actor"]??0,into=(int?)d["gulp"]?["sips"]??0;
                    if(into>0&&age<1.6)swallows.Add(new Swallow{Actor=drinker,Left=into,Next=pending.Due+.24});
                    bool clean=drinker==CabaretNetwork.Actor&&into>=((int?)d["gulp"]?["of"]??9);
                    if(age<1.6&&!clean&&hit!=null&&hit.Any(a=>(int)a==CabaretNetwork.Actor))
                    {
                        wetUntil=pending.Due+1.6;wetKind=i%6;
                        if(age<.35)try{GameDirector.instance.CameraShake.Shake(2.5f,.35f);GameDirector.instance.CameraImpact.Shake(1.5f,.1f);}catch(Exception){}
                    }
                }
                pending=default;
                if(d!=null)spilt[i]=count;else spilt[i]=-1;
            }
            // In the face: the world goes the colour of the drink for a moment.
            if(Time.realtimeSinceStartupAsDouble<wetUntil){try{var c=Liquid[wetKind];PostProcessing.Instance.VignetteOverride(new Color(c.r*.6f,c.g*.6f,c.b*.6f),.75f,.35f,3f,2f,.1f,hall.Root);}catch(Exception){}}
            Swallows();
            streams?.Frame(Mathf.Min(Time.deltaTime,.05f));running?.Frame();RunsCost=(float)runs.Elapsed.TotalMilliseconds;runs.Reset();
            for(int k=spills.Count-1;k>=0;k--)if(!spills[k].Tick()){spills[k].Dispose();spills.RemoveAt(k);}
            models.Frame();
        }
        // ---- a drink running over a lip (DrinkLiquid says from where and how much)
        readonly Dictionary<int,JToken> amounts=new Dictionary<int,JToken>();JArray amountsFrom;DrinkStreams streams;DrinkSounds running;
        Color ColourOf(int i)
        {
            if(!amounts.TryGetValue(i,out var r)||!(r is JArray a)||a.Count<3||!(a[2] is JArray mix)||mix.Count!=6)return Liquid[i%6];
            var c=Color.clear;float all=0;for(int k=0;k<6;k++){float part=(int)mix[k];c+=Liquid[k]*part;all+=part;}
            // (2.38: and of the bar's cocktails, if any were poured in: [[kind, hundredths]...].)
            if(a.Count>5&&a[5] is JArray bar)foreach(var m in bar){float part=(int)m[1];var one=BarGlasses.Runny((int)m[0],0);one.a=1;c+=one*part;all+=part;}
            return all>0?c/all:Liquid[i%6];
        }
        // A mouth the stream passes close by, its holder's first (mouthful.rs: MOUTH_WIDE, and one's own wider the further one looks up).
        static int HolderOf(int cup){var state=NativeCabaretClient.Drinks;return (int?)(state!=null&&cup<state.Count?state[cup]["owner"]:null)??0;}
        bool Lips(int holder,Vector3 a,Vector3 b,out Vector3 lips,out int who)
        {
            lips=default;who=0;
            bool Near(int actor,float wide,out Vector3 at)
            {
                if(!Mouth(actor,out at))return false;
                var run=b-a;var close=a+run*Mathf.Clamp01(Vector3.Dot(at-a,run)/Mathf.Max(run.sqrMagnitude,1e-8f));return (close-at).sqrMagnitude<wide*wide;
            }
            if(holder!=0&&Near(holder,.19f+(holder==CabaretNetwork.Actor?.27f*Mathf.Clamp01(-NativeCabaretClient.InputPitch/50f):.12f),out lips)){who=holder;return true;}
            if(holder!=CabaretNetwork.Actor&&Near(CabaretNetwork.Actor,.19f,out lips)){who=CabaretNetwork.Actor;return true;}
            var guests=NativeCabaretClient.Guests;if(guests!=null)foreach(var g in guests)if(g.Key!=holder&&g.Value&&(g.Value.transform.position-a).sqrMagnitude<4&&Near(g.Key,.19f,out lips)){who=g.Key;return true;}
            return false;
        }
        float swallowed;
        void Drunk(int who,float part)
        {
            swallowed+=part;if(swallowed<.14f)return;swallowed=0;
            swallows.Add(new Swallow{Actor=who,Left=1,Next=Time.realtimeSinceStartupAsDouble+.15});
        }
        // Where the stream of a cup ends, looked for eight times a second: a mouth, a cup, or neither (then it finds its own ground).
        sealed class Aim{internal float Asked=-9;internal int Cup=-1,Glass=-1,Who;internal bool Mouth;}
        readonly Dictionary<int,Aim> aims=new Dictionary<int,Aim>();internal static float RunsCost;static readonly System.Diagnostics.Stopwatch runs=new System.Diagnostics.Stopwatch();
        void RunsOver(DrinkLiquid from,Vector3 lip,Vector3 pace,float part,float dt)
        {
            int i=Array.IndexOf(liquids,from);if(i<0||streams==null)return;runs.Start();
            float volume=part*DrinkPour.Of(i%6).Full,full=-1;Vector3? into=null;
            if(!aims.TryGetValue(i,out var aim))aims[i]=aim=new Aim();
            if(Time.time-aim.Asked>.12f){aim.Asked=Time.time;Find(i,-1,HolderOf(i),lip,pace,aim);}
            into=Into(aim,part,volume,ref full);
            var colour=ColourOf(i);colour.a=i%6==0||i%6==1?1:i%6==4?.45f:.82f;streams.Run(i,lip,pace,volume,colour,dt,into);
            running?.Hear(i,into??lip,volume/Mathf.Max(dt,.004f),full,vessels[i].transform.up.y<.1f);
            runs.Stop();
        }
        /// Where a stream ends, and what it does there.
        Vector3? Into(Aim aim,float part,float volume,ref float full)
        {
            if(aim.Mouth&&Mouth(aim.Who,out var lips)){Drunk(aim.Who,part);return lips;}
            if(aim.Cup>=0&&vessels[aim.Cup])
            {
                liquids[aim.Cup].TakeIn(volume/DrinkPour.Of(aim.Cup%6).Full);full=liquids[aim.Cup].Remaining;
                var k=LiquidShape.Kinds[aim.Cup%6];return vessels[aim.Cup].transform.TransformPoint(new Vector3(k.Axis,k.Lip-.02f,0));
            }
            if(aim.Glass>=0&&BarGlasses.TakeIn(aim.Glass,volume,out var at,out full))return at;
            return null;
        }
        /// A glass of the bar runs over (BarGlasses.cs): `part` of a full one, `volume` in m³.
        internal static void GlassRuns(int prop,int holder,Vector3 lip,Vector3 pace,float part,float volume,Color colour,float dt,bool lying)
        {
            var c=live;if(c==null||c.streams==null||c.liquids==null)return;int source=3000+prop;float full=-1;
            if(!c.aims.TryGetValue(source,out var aim))c.aims[source]=aim=new Aim();
            if(Time.time-aim.Asked>.12f){aim.Asked=Time.time;c.Find(-1,prop,holder,lip,pace,aim);}
            var into=c.Into(aim,part,volume,ref full);c.streams.Run(source,lip,pace,volume,colour,dt,into);c.running?.Hear(source,into??lip,volume/Mathf.Max(dt,.004f),full,lying);
        }
        internal static Color ColourOfKind(int kind)=>Liquid[Mathf.Clamp(kind,0,5)];
        // ---- a bottle poured by somebody (GoodsWine.cs; the world: goods_wine.rs): where it goes is what its holder looks at
        internal static bool Wine(int actor,Vector3 eye,Vector3 look,Vector3 lip,Vector3 pace,float volume,float dt,out bool own)
        {
            own=false;var c=live;if(c==null||c.streams==null||c.liquids==null)return false;
            Vector3? into=null;float best=.24f,full=-1;int cup=-1,who=0;
            float Off(Vector3 at){var to=at-eye;float along=Vector3.Dot(to,look);return along<.35f||along>2.3f?9:(to-look*along).magnitude;}
            if(look.y>.242f){own=true;if(Mouth(actor,out var lips)){into=lips;who=actor;}}
            else
            {
                for(int j=0;j<c.liquids.Length;j++)
                {
                    var v=c.vessels[j];if(!v||!v.activeInHierarchy||v.transform.up.y<.8f||(v.transform.position-eye).sqrMagnitude>7)continue;
                    var k=LiquidShape.Kinds[j%6];float d=Off(v.transform.TransformPoint(new Vector3(k.Axis,k.Lip,0)));if(d<best){best=d;cup=j;}
                }
                var guests=NativeCabaretClient.Guests;if(guests!=null)foreach(var g in guests)if(g.Key!=actor&&g.Value&&(g.Value.transform.position-eye).sqrMagnitude<9&&Mouth(g.Key,out var at)){float d=Off(at);if(d<best){best=d;cup=-1;who=g.Key;into=at;}}
                if(actor!=CabaretNetwork.Actor&&Mouth(CabaretNetwork.Actor,out var mine)){float d=Off(mine);if(d<best){cup=-1;who=CabaretNetwork.Actor;into=mine;}}
                if(cup>=0){var t=c.vessels[cup].transform;var k=LiquidShape.Kinds[cup%6];into=t.TransformPoint(new Vector3(k.Axis,k.Lip-.02f,0));c.liquids[cup].TakeIn(volume/DrinkPour.Of(cup%6).Full);full=c.liquids[cup].Remaining;who=0;}
            }
            if(who!=0)c.Drunk(who,volume/DrinkPour.Of(4).Full);
            var colour=Liquid[4];colour.a=.45f;c.streams.Run(1000+actor,lip,pace,volume,colour,dt,into);c.running?.Hear(1000+actor,into??lip,volume/Mathf.Max(dt,.004f),full,true);
            return cup>=0||who!=0;
        }
        /// Foam out of a neck: `strong` of a shaken bottle.
        internal static void Foam(int actor,Vector3 lip,Vector3 pace,float volume,float dt){live?.streams?.Run(2000+actor,lip,pace,volume,new Color(1f,.965f,.88f,1f),dt,null);}
        internal static void Cork(Mesh mesh,Material skin,Vector3 at,Quaternion turn,Vector3 pace,float shaken){live?.streams?.Drop(mesh,skin,at,turn,pace);live?.running?.Pop(at,shaken);}
        readonly List<int> nearCups=new List<int>();
        void Find(int i,int glass,int holder,Vector3 lip,Vector3 pace,Aim aim)
        {
            aim.Mouth=false;aim.Cup=aim.Glass=-1;nearCups.Clear();
            for(int j=0;j<liquids.Length;j++)
            {
                if(j==i||!vessels[j]||!vessels[j].activeInHierarchy)continue;var at=vessels[j].transform.position;float x=at.x-lip.x,z=at.z-lip.z;if(x*x+z*z<.8f&&at.y<lip.y)nearCups.Add(j);
            }
            var a=lip;var v=pace;
            for(int n=0;n<40;n++)
            {
                v+=Vector3.down*(9.81f*.02f);var b=a+v*.02f;
                if(n<26&&Lips(holder,a,b,out _,out int who)){aim.Mouth=true;aim.Who=who;return;}
                foreach(int j in nearCups)
                {
                    var t=vessels[j].transform;var k=LiquidShape.Kinds[j%6];var mouth=t.TransformPoint(new Vector3(k.Axis,k.Lip,0));float above=Vector3.Dot(a-mouth,t.up),below=Vector3.Dot(b-mouth,t.up);
                    if(t.up.y<.35f||above<0||below>=0)continue;var at=Vector3.Lerp(a,b,above/(above-below));if((at-mouth).magnitude<=k.Wall[k.Wall.Length-1]){aim.Cup=j;return;}
                }
                if((aim.Glass=BarGlasses.Catch(glass,a,b))>=0)return;
                a=b;
            }
        }
        // ---- a drink into a mouth (the server says whose and how much: mouthful.rs)
        sealed class Swallow{internal int Actor,Left;internal double Next;}
        readonly List<Swallow> swallows=new List<Swallow>();AudioClip swallowSound;AudioSource[] throats;int throat;
        /// Where a guest's mouth is as drawn here (one's own: under the camera).
        static bool Mouth(int actor,out Vector3 at)
        {
            at=default;
            if(actor==CabaretNetwork.Actor){var eye=Camera.main;if(!eye)return false;var t=eye.transform;at=t.position-t.up*.11f+t.forward*.07f;return true;}
            var guests=NativeCabaretClient.Guests;if(guests==null||!guests.TryGetValue(actor,out var g)||!g||!g.Valid)return false;
            at=g.Mouth;return true;
        }
        void Swallows()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            for(int k=swallows.Count-1;k>=0;k--)
            {
                var s=swallows[k];
                if(NativeCabaretClient.Guests!=null&&NativeCabaretClient.Guests.TryGetValue(s.Actor,out var guest)&&guest&&now>s.Next-.24)guest.Gape(.1f);
                if(now<s.Next)continue;
                s.Next=now+.34;s.Left--;
                if(Mouth(s.Actor,out var at))
                    try
                    {
                        if(!swallowSound)using(var file=typeof(CabaretDrinks).Assembly.GetManifestResourceStream("CabaretAudio.drink_swallow.wav"))using(var reader=new System.IO.BinaryReader(file)){swallowSound=EventFoley.ReadPcm(reader,"drink_swallow");owned.Add(swallowSound);}
                        throats??=new AudioSource[4];var v=throats[throat=(throat+1)%4];
                        if(!v){v=throats[throat]=new GameObject("Swallow").AddMapSound();v.transform.SetParent(hall.Root.transform,true);v.playOnAwake=false;v.spatialBlend=1;v.minDistance=.7f;v.maxDistance=9;v.rolloffMode=AudioRolloffMode.Linear;}
                        v.transform.position=at;v.clip=swallowSound;v.volume=.55f;v.pitch=UnityEngine.Random.Range(.93f,1.08f);v.Play();
                    }
                    catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Swallow: "+e.Message);}
                if(s.Left<=0)swallows.RemoveAt(k);
            }
        }
        // ---- a drink out of its cup: drops in the air, a splash to hear, a puddle that dries
        // A drink leaving its cup: drops that fly as streaks, come down where the world is (floor, table, wall,
        // snow), stay there as spatter round a pool, and dry. One mesh; it moves for a second and a half and
        // then only fades.
        sealed class Spill
        {
            const int MaxDrops=96,Pools=7,Rings=3;const float Life=26f,Flight=1.7f;
            readonly int drops,quads;
            readonly GameObject root;readonly Mesh mesh;
            readonly Vector3[] from,way,landed,normal,at;readonly float[] size,lands,turn;readonly bool[] stays;readonly Color32[] tint;
            readonly double born;double settled;readonly Color32 head,tail;Color stain;float life=Life;
            readonly AudioSource voice;
            readonly float[] delay;
            internal Spill(CabaretDrinks owner,Color colour,Vector3 origin,Vector3 velocity,bool flung,int seed,float amount,double due,Vector3? mouth=null,float drunk=0)
            {
                // In the air a liquid catches the light; lying, it is darker than it was in the cup.
                // (Drawn unlit: as dark as the lit room makes a drink of that colour, not as bright as its paint.)
                var wet=Color.Lerp(colour,Color.white,.19f)*.9f;wet.a=.94f;head=wet;
                wet=colour*.72f;wet.a=.36f;tail=wet;stain=colour*.46f;stain.a=1;
                float pace=velocity.magnitude,spread=flung?.16f:.3f;
                drops=Mathf.RoundToInt(MaxDrops*amount);quads=drops+Pools;
                from=new Vector3[drops];way=new Vector3[drops];landed=new Vector3[quads];normal=new Vector3[quads];
                size=new float[quads];lands=new float[quads];turn=new float[quads];stays=new bool[quads];delay=new float[drops];
                at=new Vector3[(quads+Rings)*4];tint=new Color32[at.Length];
                var random=new System.Random(seed);float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
                Vector3 pool=Vector3.zero;var ground=new int[drops];int pooled=0;bool snow=false;
                for(int i=0;i<drops;i++)
                {
                    // One short burst at the lip, even if the player immediately rights the cup.
                    delay[i]=i%6==0?0:R(0,.06f);
                    from[i]=origin+(flung?new Vector3(R(-.03f,.03f),R(-.015f,.03f),R(-.03f,.03f)):new Vector3(R(-.006f,.006f),R(-.004f,.004f),R(-.006f,.006f)));
                    // It goes on with the velocity it left with (the cup's): most of it in one body, a third breaking off round it.
                    bool spray=i%3==1;
                    float wide=(spray?spread*1.7f:spread*.6f)*Mathf.Max(pace,.8f);
                    way[i]=velocity*R(.82f,1.06f)+new Vector3(R(-wide,wide),R(-wide*.5f,wide*.7f),R(-wide,wide));
                    size[i]=(flung?R(.010f,.03f):R(.005f,.012f))*(spray?.6f:1f);turn[i]=R(0,6.283f);
                    // What is drunk runs into the mouth and is gone there; only the rest reaches the floor.
                    if(mouth is Vector3 lips&&i%12<drunk*12-.01f)
                    {
                        var to=lips-from[i];float run=Mathf.Clamp(to.magnitude/Mathf.Max(pace,1.6f)*R(.8f,1.1f),.10f,.6f);
                        way[i]=(to+Vector3.up*(.5f*9.81f*run*run))/run+new Vector3(R(-.06f,.06f),0,R(-.06f,.06f));
                        lands[i]=delay[i]+run;landed[i]=lips;normal[i]=Vector3.up;continue;
                    }
                    // Where it comes down: along its own arc, against whatever is there. A drop that meets
                    // something that moves (a player, a prop) is gone; on the world it stays as a spot.
                    lands[i]=delay[i]+Flight;landed[i]=Arc(i,Flight);normal[i]=Vector3.up;
                    const float step=.07f;var a=from[i];
                    for(float t=step;t<=Flight+.001f;t+=step)
                    {
                        var b=Arc(i,t);var d=b-a;float far=d.magnitude;
                        // (Leaving with its cup, it does not land on the cup it left: a thing that moves is no obstacle at first.)
                        if(far>1e-4f&&Physics.Raycast(a,d/far,out var hit,far,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!(hit.rigidbody&&t<.25f))
                        {
                            lands[i]=delay[i]+t-step+step*(hit.distance/far);landed[i]=hit.point+hit.normal*.012f;normal[i]=hit.normal;stays[i]=!hit.rigidbody;
                            if(stays[i]&&!snow&&hit.collider.GetComponent<CabaretGround>() is CabaretGround g&&g.At(hit.point)==Materials.Type.Snow)snow=true;
                            if(stays[i]&&hit.normal.y>.6f){pool+=landed[i];ground[pooled++]=i;}
                            break;
                        }
                        a=b;
                    }
                }
                // Grow each blot from a real impact at its own time. The main one is nearest
                // the centre of the spray, even where it straddles a table edge and the floor.
                if(pooled>0)
                {
                    pool/=pooled;int centre=0;
                    for(int j=1;j<pooled;j++)
                        if((landed[ground[j]]-pool).sqrMagnitude<(landed[ground[centre]]-pool).sqrMagnitude)centre=j;
                    pool=landed[ground[centre]];
                    // Area follows how much actually landed. Pick distinct drops for the outer blots.
                    float scale=Mathf.Sqrt(pooled/(float)MaxDrops);
                    for(int k=0;k<Pools&&k<pooled;k++)
                    {
                        int pick=k==0?centre:random.Next(k,pooled),hit=ground[pick],i=drops+k;
                        ground[pick]=ground[k];
                        stays[i]=true;normal[i]=normal[hit];landed[i]=landed[hit]-normal[i]*(.002f+k*.0006f);
                        lands[i]=lands[hit];
                        size[i]=scale*(k==0?(flung?.25f:.18f):flung?R(.13f,.22f):R(.10f,.16f));
                        turn[i]=R(0,6.283f);
                    }
                }
                // On snow a drink does not lie as a pool: it soaks in and melts a tinted mark, darker and duller, that
                // lasts longer than a pool on a floor takes to dry.
                if(snow){stain=Color.Lerp(colour,new Color(.42f,.46f,.56f),.3f);stain.a=1;life=Life*1.8f;}
                root=new GameObject("Spilt drink");root.SetActive(false);root.transform.SetParent(owner.hall.Root.transform,true);
                // One shared atlas and one draw. Sprites/Default already draws both faces.
                var paint=owner.SpillPaint();
                var uv=new Vector2[at.Length];var tris=new int[(quads+Rings)*6];
                for(int i=0;i<quads+Rings;i++)
                {
                    int v=i*4,t=i*6;
                    var tile=i<drops?Vector2.zero:i<quads?new Vector2(.5f,0):new Vector2(0,.5f);
                    uv[v]=tile;uv[v+1]=tile+Vector2.right*.5f;uv[v+2]=tile+Vector2.one*.5f;uv[v+3]=tile+Vector2.up*.5f;
                    tris[t]=v;tris[t+1]=v+2;tris[t+2]=v+1;tris[t+3]=v;tris[t+4]=v+3;tris[t+5]=v+2;
                }
                mesh=new Mesh{name="Drink drops"};mesh.MarkDynamic();mesh.vertices=at;mesh.uv=uv;mesh.colors32=tint;mesh.triangles=tris;mesh.bounds=new Bounds(origin,Vector3.one*30);
                var sprayMesh=new GameObject("Drops");sprayMesh.transform.SetParent(root.transform,false);sprayMesh.AddComponent<MeshFilter>().sharedMesh=mesh;var dr=sprayMesh.AddComponent<MeshRenderer>();dr.sharedMaterial=paint;dr.shadowCastingMode=ShadowCastingMode.Off;dr.receiveShadows=false;
                // Named for whoever looks for it (where the pool lies); the pool is part of the same mesh.
                Count=pooled;
                if(pooled>0)
                {
                    Landed=pool;
                    var named=new GameObject("Puddle").transform;named.SetParent(root.transform,false);named.position=pool;
                }
                voice=owner.PrepareVoice(root.transform,origin,flung,amount);
                born=due;
                // Warm the first drop geometry and graphics buffers while hidden.
                // A late confirmation goes directly to its current flight age.
                if(due-Time.realtimeSinceStartupAsDouble>1.0/60)
                {
                    Tick();
                    mesh.UploadMeshData(false);
                }
            }
            internal void Show()
            {
                root.SetActive(true);
                if(!voice)return;
                UnityEngine.Object.Destroy(voice.gameObject,1.5f);
                // Resume a late pour in phase. An expired clip stays silent.
                float offset=(float)(Time.realtimeSinceStartupAsDouble-born)*voice.pitch;
                if(!voice.clip||offset>=voice.clip.length)return;
                if(offset>.02f)voice.time=offset;
                voice.Play();
            }
            /// Where the pool lies, if any of it reached the ground, and how many drops did.
            internal readonly Vector3? Landed;internal readonly int Count;
            Vector3 Arc(int i,float t)=>from[i]+way[i]*t+Vector3.down*(.5f*9.81f*t*t);
            void Flat(int i,float half,Color c,int quad=-1)
            {
                // A spot lying on what it hit, turned its own way.
                var n=normal[i];var x=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized;var y=Vector3.Cross(n,x);
                float cs=Mathf.Cos(turn[i]),sn=Mathf.Sin(turn[i]);var u=(x*cs+y*sn)*half;var w=(y*cs-x*sn)*half;int v=(quad<0?i:quad)*4;var p=landed[i];
                at[v]=p-u-w;at[v+1]=p+u-w;at[v+2]=p+u+w;at[v+3]=p-u+w;Color32 c32=c;tint[v]=tint[v+1]=tint[v+2]=tint[v+3]=c32;
            }
            void Gone(int i){int v=i*4;at[v]=at[v+1]=at[v+2]=at[v+3]=Vector3.zero;}
            internal bool Tick()
            {
                // Follow the same real-time deadline after a hitch. Scaled game time
                // may lose part of a long frame and leave one player's spray behind.
                double now=Time.realtimeSinceStartupAsDouble;
                float age=Mathf.Max(0,(float)(now-born));if(age>life||!root)return false;
                float dry=Mathf.Clamp01((life-age)/9f);
                // Once everything lies, it only dries: the mesh is touched four times a second.
                if(age>Flight+.9f){if(now<settled)return true;settled=now+.25;}
                var cam=Camera.main;Vector3 eye=cam?cam.transform.position:Vector3.zero;
                for(int i=0;i<drops;i++)
                {
                    if(age<delay[i]){Gone(i);continue;}
                    if(age>=lands[i])
                    {
                        if(!stays[i]){Gone(i);continue;}
                        // The spot spreads for a moment as the drop flattens.
                        float spread=Mathf.Clamp01((age-lands[i])/.12f);Flat(i,size[i]*(1f+1.2f*spread),new Color(stain.r,stain.g,stain.b,.5f*dry));continue;
                    }
                    // A bright bead with a tapering trail. Keep the head round even coming
                    // straight at the camera, and never stretch the tail back through the cup.
                    float elapsed=age-delay[i];var p=Arc(i,elapsed);var velocity=way[i]+Vector3.down*(9.81f*elapsed);
                    var view=eye-p;
                    // (Poured into one's own mouth it runs past right under the eyes: not a curtain before them.)
                    if(view.sqrMagnitude<.05f&&(i%3!=0||view.sqrMagnitude<.012f)){Gone(i);continue;}var side=Vector3.Cross(velocity,view);
                    if(side.sqrMagnitude<1e-8f)side=cam?cam.transform.right:Vector3.right;
                    side=side.normalized*size[i];var radius=Vector3.Cross(view,side).normalized*size[i];
                    var front=p+radius;var back=p-radius-velocity*Mathf.Min(.013f,elapsed);
                    int v=i*4;at[v]=back-side*.65f;at[v+1]=back+side*.65f;at[v+2]=front+side;at[v+3]=front-side;
                    tint[v]=tint[v+1]=tail;tint[v+2]=tint[v+3]=head;
                }
                for(int i=drops;i<quads;i++)
                {
                    if(!stays[i]||age<lands[i]){Gone(i);continue;}
                    float since=age-lands[i],grown=Mathf.Clamp01(since/.7f);grown=1-(1-grown)*(1-grown);
                    Flat(i,size[i]*grown,new Color(stain.r,stain.g,stain.b,.76f*dry));
                    // A short expanding glint on wet ground. Snow soaks the drink up.
                    int ring=i-drops;
                    if(ring<Rings&&life==Life)
                    {
                        float phase=since/.43f;
                        if(phase>=1)Gone(quads+ring);
                        else Flat(i,size[i]*grown*(.5f+.65f*phase),new Color(1,.9f,.78f,.45f*(1-phase)),quads+ring);
                    }
                }
                mesh.vertices=at;mesh.colors32=tint;
                return true;
            }
            internal void Dispose(){if(root)UnityEngine.Object.Destroy(root);if(mesh)UnityEngine.Object.Destroy(mesh);}
        }
        Material spillPaint;
        Material SpillPaint()
        {
            if(spillPaint)return spillPaint;
            const int N=64,W=N*2;
            var tex=new Texture2D(W,W,TextureFormat.RGBA32,true){name="Drink splash",wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[W*W];
            for(int y=0;y<N;y++)for(int x=0;x<N;x++)
            {
                int i=y*W+x;
                float u=(2*x+1f)/N-1,v=(2*y+1f)/N-1,r=Mathf.Sqrt(u*u+v*v),a=Mathf.Atan2(v,u);
                float shine=.8f+.2f*Mathf.Clamp01(v-u);
                px[i]=new Color(shine,shine,shine,Mathf.Clamp01((.95f-r)*5));
                float edge=.845f-r+.055f*Mathf.Sin(3*a)+.035f*Mathf.Cos(5*a)+.018f*Mathf.Sin(9*a);
                float tone=.82f+.15f*v+.16f*Mathf.Clamp01(1-14*Mathf.Abs(edge-.08f));
                px[i+N]=new Color(tone,tone,tone,Mathf.Clamp01(edge*14));
                float arc=Mathf.Clamp01(.65f+.6f*Mathf.Sin(2*a));
                px[i+N*W]=new Color(1,1,1,arc*Mathf.Clamp01(1-15*Mathf.Abs(r-.8f)));
            }
            tex.SetPixels32(px);tex.Apply(true,true);owned.Add(tex);
            spillPaint=new Material(Shader.Find("Sprites/Default")){mainTexture=tex,renderQueue=3010};
            owned.Add(spillPaint);return spillPaint;
        }
        // A splash and a pour, made here: a burst of noise through a closing filter, and a thinner trickle.

        Spill Prepare(int kind,JArray where,bool flung,int seed,float amount,double due,JToken gulp=null)
        {
            try
            {
                var at=new Vector3((float)where[0],(float)where[1],(float)where[2]);
                var way=new Vector3((float)where[3],(float)where[4],(float)where[5]);
                // Older worlds and explicit splash actions send a unit direction.
                var velocity=Mathf.Abs(way.sqrMagnitude-1f)<.001f?way*(flung?5.4f:1.2f):way;
                Vector3? mouth=gulp!=null&&Mouth((int)gulp["actor"],out var lips)?lips:(Vector3?)null;
                return new Spill(this,Liquid[kind],at,velocity,flung,seed,amount,due,mouth,mouth.HasValue?(int)gulp["sips"]/(float)Mathf.Max(1,(int)gulp["of"]):0);
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Drink splash: "+e.Message);return null;}
        }
        AudioSource PrepareVoice(Transform parent,Vector3 at,bool flung,float amount)
        {
            try
            {
                var voice=new GameObject("Drink splash").AddMapSound();voice.playOnAwake=false;
                voice.transform.SetParent(parent,true);voice.transform.position=at;
                voice.clip=flung?splashSound:pourSound;voice.spatialBlend=1;voice.minDistance=1.2f;voice.maxDistance=16;voice.rolloffMode=AudioRolloffMode.Linear;
                voice.volume=(flung?.75f:.5f)*Mathf.Sqrt(amount);voice.pitch=UnityEngine.Random.Range(.92f,1.1f)+.1f*(1-amount);
                return voice;
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Drink sound: "+e.Message);return null;}
        }
        // Looking up and holding the key one drinks, gulp after gulp, for as long as it is held and there is something left: the
        // cup comes to the mouth and leans as far as what is left in it asks for. Begun so, it never turns into a throw.
        const float LooksUp=-14f,GulpEvery=.5f;const float GulpPart=1f/6;
        bool keyWas,toMouth,atIt;float keyAt,nextGulp;int drinkFrame=-9;
        bool Drinks(bool input,KeyCode key,int mine,int sips,out string hint)
        {
            hint="";if(Time.frameCount-drinkFrame>1){keyWas=toMouth=atIt=false;NativeProps.AtMouth=0;}
            drinkFrame=Time.frameCount;
            bool down=PropThrow.Down(input,key),up=NativeCabaretClient.InputPitch<LooksUp;
            if(down&&!keyWas){keyAt=Time.unscaledTime;toMouth=atIt=false;}
            float held=Time.unscaledTime-keyAt;
            // (Looked up just after the press: still a wish to drink, as long as no throw is being gathered.)
            if(down&&!toMouth&&up&&sips>0&&held<SipWindow)toMouth=true;
            var liquid=liquids[mine];
            if(down&&toMouth&&!atIt&&held>.2f){atIt=true;nextGulp=Time.unscaledTime+.3f;}
            if(down&&atIt&&sips>0&&Time.unscaledTime>=nextGulp)
            {
                nextGulp=Time.unscaledTime+GulpEvery;NativeCabaretClient.Gulp(mine);liquid.Swallow(GulpPart);
                swallows.Add(new Swallow{Actor=CabaretNetwork.Actor,Left=1,Next=Time.realtimeSinceStartupAsDouble+.06});
            }
            bool drinks=down&&toMouth;
            // Two degrees short of running over: it touches the lip and is drunk, not poured.
            float tip=Mathf.Clamp(liquid.Vessel.Lean(Mathf.Max(.02f,liquid.Remaining))*Mathf.Rad2Deg-2f,6f,82f);
            float soft=1-Mathf.Exp(-Time.unscaledDeltaTime*9);
            NativeProps.AtMouth=Mathf.MoveTowards(NativeProps.AtMouth,drinks&&atIt?1:0,Time.unscaledDeltaTime*(drinks&&atIt?2.8f:2.6f));
            NativeProps.MouthTip=Mathf.Lerp(NativeProps.MouthTip,atIt&&drinks&&NativeProps.AtMouth>.7f?tip:0,soft);
            bool tapped=!down&&keyWas&&toMouth&&!atIt;keyWas=down;
            if(tapped&&sips>0){NativeCabaretClient.Drink("drink_sip",mine);liquid.Swallow(1f/3);}
            if(!down&&!tapped&&!(up&&sips>0)){toMouth=false;return false;}
            if(down&&!toMouth)return false;
            PropThrow.Leave();if(!down)toMouth=false;
            hint=sips>0?key+"   "+L.T("Глоток")+" ("+sips+")   •   "+L.T("удерживать — ")+L.T("пить"):L.T("Пусто");
            return true;
        }
        // A tap takes a sip. Holding the key throws the cup, whose tilt and speed can spill it.
        // On 2.17 worlds the same hold throws the contents directly.
        const float SipWindow=.45f;
        internal bool Use(PlayerController pc,bool input,bool pressed,KeyCode key,out string hint)
        {
            hint="";var state=NativeCabaretClient.Drinks;
            if(state==null||state.Count<places.Length||!input){held=-1;return false;}
            int hand=NativeProps.InHand,mine=-1;
            if(hand>=0)for(int i=0;i<state.Count&&i<vessels.Length;i++)if((int?)state[i]["prop"]==hand){mine=i;break;}
            if(mine<0){held=-1;return false;}
            int sips=(int?)state[mine]["sips"]??0;
            if(PropThrow.Available)
            {
                if(Drinks(input,key,mine,sips,out hint))return true;
                var gesture=PropThrow.Hand(input,key,sips>0?SipWindow:0);
                if(gesture==PropThrow.Gesture.Tap&&sips>0){NativeCabaretClient.Drink("drink_sip",mine);liquids[mine].Swallow(1f/3);}
                // (The same form as every hint of a thing in the hand: GoodsKeys.cs.)
                hint=gesture==PropThrow.Gesture.Gathering?PropThrow.Gathering(key):(sips>0?key+"   "+L.T("Глоток")+" ("+sips+")":L.T("Пусто"))+"   •   "+L.T("удерживать — ")+(sips>0?L.T("бросить, глядя вверх — пить"):L.T("бросить"));
                return true;
            }
            hint=Russian[mine%6]+(sips>0?"  •  "+key+L.T(": глоток (осталось ")+sips+L.T(")  •  держать ")+key+L.T(": выплеснуть"):L.T("  •  пусто — на столе наполнится снова"));
            if(sips<=0){held=-1;return true;}
            if(Pad.KeyDown(key)){held=Time.unscaledTime;thrown=false;}
            if(held>=0&&!thrown&&Pad.KeyHeld(key)&&Time.unscaledTime-held>.45f){thrown=true;NativeCabaretClient.Drink("drink_splash",mine);}
            if(held>=0&&Pad.KeyUp(key)){if(!thrown)NativeCabaretClient.Drink("drink_sip",mine);held=-1;}
            return true;
        }
        // ---- the market stall: a token for a cup of one's choice, set on the counter
        internal bool StallCupInHand(int kind){var state=NativeCabaretClient.Drinks;int i=places.Length+kind;return state!=null&&i<state.Count&&((int?)state[i]["owner"]??0)!=0;}
        internal void Bought(int kind){boughtKind=kind;boughtAt=Time.unscaledTime;}
        internal bool Stall(PlayerController pc,bool pressed,KeyCode key,out string hint)
        {
            hint="";var state=NativeCabaretClient.Drinks;
            if(!hall.Stall.HasValue||state==null||state.Count<places.Length+Stock||!Camera.main||!NativeCabaretClient.Implements("stall"))return false;
            var counter=hall.Root.transform.TransformPoint(hall.Stall.Value);var hut=hall.Root.transform.TransformPoint(hall.StallHut);
            var to=counter-pc.rb.position;to.y=0;if(to.magnitude>2.3f)return false;
            // Facing the stall, not walking past with one's back to it.
            var eye=Camera.main.transform;var toward=hut-eye.position;toward.y=0;var looking=eye.forward;looking.y=0;
            if(Vector3.Dot(looking.normalized,toward.normalized)<.45f)return false;
            if(Time.unscaledTime-boughtAt<6f&&boughtKind>=0){hint=Russian[boughtKind]+L.T(" — на прилавке, берите");return true;}
            int tokens=NativeCabaretClient.Tokens;
            hint=key+L.T("   Лавка: напитки и праздник   •   у вас ")+MapCoins.Count(tokens);
            if(pressed&&!CabaretStallMenu.Shown)CabaretStallMenu.Open(this);
            return true;
        }
        // A picture of a vessel for the stall's bill of fare, taken once from the model itself.
        internal Texture2D Picture(int kind)
        {
            if(pictures[kind])return pictures[kind];
            GameObject stage=null;RenderTexture target=null;var before=RenderTexture.active;
            try
            {
                stage=new GameObject("Stall picture stage");stage.transform.position=hall.Root.transform.position+Vector3.down*300f;
                var vessel=models.Create(kind,stage.transform);var bounds=vessel.GetComponent<MeshFilter>().sharedMesh.bounds;var centre=vessel.transform.TransformPoint(bounds.center);
                var lamp=new GameObject("Lamp").AddComponent<Light>();lamp.transform.SetParent(stage.transform,false);lamp.type=LightType.Directional;lamp.intensity=1.5f;lamp.color=new Color(1f,.93f,.82f);lamp.shadows=LightShadows.None;lamp.transform.rotation=Quaternion.Euler(38,-32,0);
                var cam=new GameObject("Camera").AddComponent<Camera>();cam.transform.SetParent(stage.transform,false);cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(0,0,0,0);
                cam.orthographic=true;cam.orthographicSize=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z)*.62f;cam.nearClipPlane=.02f;cam.farClipPlane=4;cam.allowHDR=false;cam.allowMSAA=false;
                cam.transform.position=centre+new Vector3(.38f,.34f,-.86f).normalized*1.5f;cam.transform.LookAt(centre);
                target=RenderTexture.GetTemporary(192,192,24,RenderTextureFormat.ARGB32);cam.targetTexture=target;cam.Render();
                RenderTexture.active=target;var picture=new Texture2D(192,192,TextureFormat.RGBA32,false){name="Stall picture "+kind,wrapMode=TextureWrapMode.Clamp};
                picture.ReadPixels(new Rect(0,0,192,192),0,0);picture.Apply();cam.targetTexture=null;owned.Add(picture);pictures[kind]=picture;
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Stall picture "+kind+": "+e.GetType().Name+" "+e.Message);}
            finally{RenderTexture.active=before;if(target)RenderTexture.ReleaseTemporary(target);if(stage)UnityEngine.Object.DestroyImmediate(stage);}
            return pictures[kind];
        }
        public void Dispose(){if(live==this){live=null;DrinkLiquid.Runs=null;DrinkLiquid.Falls=null;DrinkLiquid.LookOf=null;}streams?.Dispose();running?.Dispose();models.Dispose();if(pendingSpill!=null)foreach(var p in pendingSpill)p.Prepared?.Dispose();foreach(var s in spills)s.Dispose();spills.Clear();foreach(var o in owned)if(o)UnityEngine.Object.Destroy(o);owned.Clear();}
    }
}
