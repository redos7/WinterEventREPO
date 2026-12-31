using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class FestiveShop
    {
        internal const int CatTreat = 7;
        internal static int TreatPrice => (int?)NativeCabaretClient.Festive?["cat_treat_price"] ?? 0;
        internal static Texture2D TreatIcon => Picture(Names.Length+1);
        static int Treats(JToken bag) => (int?)bag?["treats"] ?? 0;
        internal static bool HasTreat => !Older ? GoodsStage.Mine.Bag.ContainsKey(Classic.Treat) : Treats(MyBag(NativeCabaretClient.Festive)) > 0;
        const int Confetti=2, Marshmallow=3;
        const float FireReach=2.22f, RoastSeconds=3f;

        // Old rooms have only three prices and consume directly from the bag on 6/7/8.
        internal static int StockKinds => Mathf.Min(Names.Length,(NativeCabaretClient.Festive?["prices"] as JArray)?.Count??0);
        static JToken MyBag(JObject state)=>state?["bags"]?.FirstOrDefault(b=>(int)b["actor"]==CabaretNetwork.Actor);
        static int Units(JToken bag,int kind)=>bag?["counts"] is JArray a && kind>=0 && kind<a.Count ? (int)a[kind] : 0;
        internal static int Count(int kind)=>Units(MyBag(NativeCabaretClient.Festive),kind);
        internal static bool BagFull
        {
            get
            {
                // (Sparklers take no room in a world without limits on them.)
                var bag=MyBag(NativeCabaretClient.Festive);
                return Kits(bag)+Treats(bag)+(bag?["counts"] is JArray a ? a.Sum(x=>(int)x) : 0)-(FreeSparklers?Units(bag,1):0)>=6;
            }
        }
        static int Held(JToken bag)=>(int?)bag?["held"]??-1;
        static bool Toasted(JToken bag)=>(bool?)bag?["toasted"]??false;
        static int Cooked(JToken bag)=>(int?)bag?["cooked"]??0;
        static ulong? RoastStart(JToken bag)=>(ulong?)bag?["roast_start"];
        static float RoastProgress(ulong tick,ulong start)=>Mathf.Clamp01((tick>=start?tick-start:0)/(NativeCabaretClient.TickHz*RoastSeconds));
        static Vector3 Vec(JToken t)=>new Vector3((float)t[0],(float)t[1],(float)t[2]);

        sealed class HandView
        {
            internal int Kind;
            internal GameObject Model;
            internal bool Toasted;
            internal float Colour=-1,Steam;
            internal int Seen,CookedCount;
        }
        readonly Dictionary<int,HandView> hands=new Dictionary<int,HandView>();
        readonly List<int> gone=new List<int>();
        string bagNotice;float noticeUntil;int useFrame=-1,useKind;

        /// A world of before the one bag (2.36.1 and older): only there do the list at the upper right, its keys 5 to 0 and the stock slots of
        /// FestiveStockSlots.cs still work, for a mod may be newer than the world for an evening. To be taken out with the next world.
        internal static bool Older=>!NativeCabaretClient.Implements("one_bag");

        // ---- the bag on a gamepad (2.34.34): its lines are walked with the bumpers and the chosen one is pressed, instead of a
        // digit for each. A line is a key and whether Shift goes with it.
        static readonly List<(KeyCode key,bool shift,string text)> bagLines=new List<(KeyCode,bool,string)>();static int bagAt,bagHeld=-1;
        static void ReadBag(JObject state)
        {
            bagLines.Clear();var bag=MyBag(state);int stock=StockKinds;
            for(int k=0;k<stock;k++)
            {
                int count=Units(bag,k);if(count==0)continue;bool held=Held(bag)==k;
                bagLines.Add((KeyCode.Alpha6+k,false,(held?L.T("Убрать: "):"")+Names[k]+" ×"+count+(k==Marshmallow&&Cooked(bag)>0?L.T(" (готово: ")+Cooked(bag)+")":"")));
                if(k==Marshmallow&&Cooked(bag)>0&&Cooked(bag)<count&&!Toasted(bag))bagLines.Add((KeyCode.Alpha6+k,true,L.T("Взять поджаренный")));
            }
            if(FreeSparklers){if(shop&&shop.OwnSparkInHand)bagLines.Add((KeyCode.Alpha7,Units(bag,1)>0,L.T("Поставить горящий огонь")));}
            else if(HandSparklers&&Held(bag)!=1&&Units(bag,1)==0&&OwnHandSparkler(state))bagLines.Add((KeyCode.Alpha7,false,L.T("Потушить бенгальский огонь")));
            if(Treats(bag)>0)bagLines.Add((KeyCode.Alpha5,false,L.T("Угостить кота")+" ×"+Treats(bag)));
            if(Kits(bag)>0)bagLines.Add((KeyCode.Alpha0,false,L.T("Развести костёр (5 мин)")+" ×"+Kits(bag)));
            // What has just come to the hand is what the next press puts away.
            int now=Held(bag);if(now!=bagHeld){bagHeld=now;int at=bagLines.FindIndex(l=>l.key==KeyCode.Alpha6+now&&!l.shift);if(now>=0&&at>=0)bagAt=at;}
            bagAt=Mathf.Clamp(bagAt,0,Mathf.Max(0,bagLines.Count-1));
        }
        static void PadWalk(JObject state)
        {
            if(!Pad.On||!Older)return;ReadBag(state);if(bagLines.Count<2||Karaoke.CanVote)return;
            int by=Pad.Down(PadKey.BagNext)?1:Pad.Down(PadKey.BagPrev)?-1:0;if(by!=0)bagAt=(bagAt+by+bagLines.Count)%bagLines.Count;
        }
        /// The chosen line of the bag was pressed on the pad, and this is its key.
        internal static bool BagPress(KeyCode key,bool shift=false)=>bagLines.Count>0&&bagLines[bagAt].key==key&&bagLines[bagAt].shift==shift&&Pad.Down(PadKey.Bag);
        /// The chosen line, for the pad's card (null: the bag is empty).
        internal static string PadBag=>Older&&Pad.On&&bagLines.Count>0?bagLines[bagAt].text:null;

        string BagLabel(JObject state)
        {
            if(Pad.On)
            {
                ReadBag(state);var list=new StringBuilder();
                for(int i=0;i<bagLines.Count;i++)list.Append(i==bagAt?"→ ":"     ").Append(bagLines[i].text).Append('\n');
                if(bagLines.Count>0)list.Append(Pad.Word("dpad/down")).Append(": ").Append(Pad.Word("leftShoulder")).Append('/').Append(Pad.Word("rightShoulder")).Append(L.T(" — выбрать, ")).Append(Pad.Word("buttonWest")).Append(L.T(" — взять или убрать\n"));
                if(Time.unscaledTime<noticeUntil)list.Append(bagNotice);
                return list.ToString();
            }
            var bag=MyBag(state); var text=new StringBuilder(); int stock=StockKinds;
            for(int k=0;k<stock;k++)
            {
                int count=Units(bag,k);
                if(count==0)continue;
                text.Append(k+6).Append("  ").Append(Names[k]).Append(" ×").Append(count);
                if(k==Marshmallow&&Cooked(bag)>0)text.Append(L.T(" (готово: ")).Append(Cooked(bag)).Append(')');
                if(Held(bag)==k)text.Append(k==Marshmallow&&!Toasted(bag)&&!RoastStart(bag).HasValue?L.T("  •  поднесите к огню"):L.T("  •  в руке"));
                text.Append('\n');
                if(k==Marshmallow&&Cooked(bag)>0&&Cooked(bag)<count&&!Toasted(bag))
                    text.Append(L.T("Shift+9  Взять поджаренный\n"));
            }
            if(!Older){}else if(FreeSparklers){if(OwnSparkInHand)text.Append(Units(bag,1)>0?"Shift+7  ":"7  ").Append(L.T("Поставить горящий огонь")).Append('\n');}
            else if(HandSparklers&&Held(bag)!=1&&OwnHandSparkler(state))text.Append(L.T("7  Потушить бенгальский огонь\n"));
            if(Treats(bag)>0)text.Append(L.T("5  Угостить кота")).Append(" ×").Append(Treats(bag)).Append('\n');
            if(Kits(bag)>0)text.Append(L.T("0  Развести костёр (5 мин)")).Append(" ×").Append(Kits(bag)).Append('\n');
            if(Time.unscaledTime<noticeUntil)text.Append(bagNotice);
            return text.ToString();
        }
        void Notice(string msg){if(!Older&&BagBar.Mine){BagBar.Say(msg);return;}bagNotice=msg;noticeUntil=Time.unscaledTime+2;}

        void Hotkeys(JObject state)
        {
            if(!WorldKeys.Live||MenuManager.instance&&Current(MenuManager.instance)||
               !PlayerController.instance||!PlayerController.instance.isActiveAndEnabled||!PlayerAvatar.instance||SemiFunc.IsSpectating()||Time.unscaledTime<nextKey)return;
            if(!Older)return;var bag=MyBag(state);int stock=StockKinds;
            PadWalk(state);if(Karaoke.Judging)return;
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            if(Kits(bag)>0 && (BagPress(KeyCode.Alpha0)||Input.GetKeyDown(KeyCode.Alpha0)||Input.GetKeyDown(KeyCode.Keypad0)||
                keyboard!=null&&(keyboard.digit0Key.wasPressedThisFrame||keyboard.numpad0Key.wasPressedThisFrame)))
            {
                if(StageRoles.Flying)Notice(L.T("Сначала завершите полёт"));
                else if(Held(bag)>=0 || NativeProps.InHand>=0 || PhysGrabber.instance&&PhysGrabber.instance.grabbed)
                    Notice(L.T("Сначала освободите руку"));
                else
                {
                    nextKey=Time.unscaledTime+.55f;
                    placementAt=Time.unscaledTime;
                    NativeCabaretClient.FestiveAction("festive_use",Bonfire,"use");
                }
                return;
            }
            // With none left in the bag, or with Shift, the sparkler key sticks the burning one in the snow or puts it down.
            if(FreeSparklers)
            {
                bool bare=Input.GetKeyDown(KeyCode.Alpha7),shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
                if((bare&&(shift||Units(bag,1)==0)||BagPress(KeyCode.Alpha7,Units(bag,1)>0))&&OwnSparkInHand){PlantSpark();return;}
            }
            // An older world: the sparkler key puts out the hand sparkler burning (unless an unlit one is in the hand to stow).
            if(stock>Marshmallow&&(Input.GetKeyDown(KeyCode.Alpha7)||BagPress(KeyCode.Alpha7))&&Held(bag)!=1&&OwnHandSparkler(state)&&HandSparklers&&!FreeSparklers)
            {
                requestAt=Time.unscaledTime;NativeCabaretClient.FestiveAction("festive_use",1,"stow");
                nextKey=Time.unscaledTime+.25f;return;
            }
            for(int k=0;k<stock;k++)
            {
                if(!(Input.GetKeyDown(KeyCode.Alpha6+k)||BagPress(KeyCode.Alpha6+k)||BagPress(KeyCode.Alpha6+k,true))||Units(bag,k)==0)continue;
                bool pickCooked=k==Marshmallow&&Cooked(bag)>0&&Cooked(bag)<Units(bag,k)&&!Toasted(bag)&&
                    (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)||BagPress(KeyCode.Alpha6+k,true));
                bool stow=Held(bag)==k&&!pickCooked;
                if(stock<=Marshmallow)NativeCabaretClient.FestiveAction("festive_use",k);
                else if(!stow&&StageRoles.Flying)Notice(L.T("Сначала завершите полёт"));
                else if(k==Confetti&&Held(bag)>=0)Notice(L.T("Сначала уберите предмет из руки"));
                else if(!stow && (NativeProps.InHand>=0 || PhysGrabber.instance&&PhysGrabber.instance.grabbed))Notice(L.T("Сначала освободите руку"));
                else if(k==Confetti)Activate(k);
                else NativeCabaretClient.FestiveAction("festive_use",k,stow?"stow":pickCooked?"equip_cooked":"equip");
                nextKey=Time.unscaledTime+.25f;
                break;
            }
        }
        static bool OwnSparklerBurning(JObject state,bool handOnly=false)
        {
            if(state?["events"] is JArray events)
                foreach(var e in events)
                    if((int)e["kind"]==1&&(int)e["actor"]==CabaretNetwork.Actor&&(ulong)e["until"]>NativeCabaretClient.FestiveTick&&(!handOnly||e["prop"]==null))return true;
            return false;
        }
        static bool OwnHandSparkler(JObject state)=>OwnSparklerBurning(state,true);
        // Whether a burning hand sparkler's tip (anyone's, drawn where its holder holds it) is this near.
        internal bool HandSparklerNear(JObject state,Vector3 at,float reach)
        {
            if(FreeSparklers)return SparkNear(at,reach);
            if(state?["events"] is JArray events)
                foreach(var e in events)
                {
                    if((int)e["kind"]!=1||e["prop"]!=null||(ulong)e["until"]<=NativeCabaretClient.FestiveTick)continue;
                    if(HandSparklerTip((int)e["actor"],out var tip)&&(tip-at).magnitude<reach)return true;
                }
            return false;
        }
        void Activate(int kind)
        {
            if(kind==1&&HandSparklers)
            {
                requestAt=Time.unscaledTime;askedKind=1;
                NativeCabaretClient.FestiveAction("festive_use",kind,"use");
                return;
            }
            if(kind!=Marshmallow&&NativeCabaretClient.Festive?["events"] is JArray events)
            {
                // A burning sparkler is not a cooldown (2.34.28): only the paper goods wait for their own burst.
                var cooling=kind==1?null:events.FirstOrDefault(e=>(int)e["actor"]==CabaretNetwork.Actor&&(int)e["kind"]!=1&&(ulong)e["until"]>NativeCabaretClient.FestiveTick);
                if(cooling!=null){Notice(L.T("Дождитесь окончания эффекта"));return;}
            }
            NativeCabaretClient.FestiveAction("festive_use",kind,"use");
        }
        static bool ClosestFire(JObject state,Vector3 at,out Vector3 fire)
        {
            float best=float.PositiveInfinity;fire=default;
            if(state?["fires"] is JArray fires)foreach(var entry in fires)
            {
                if(!(entry is JArray xyz)||xyz.Count!=3)continue;
                var p=Vec(xyz);float d=(p-at).sqrMagnitude;
                if(d<best){best=d;fire=p;}
            }
            if(state?["bonfires"] is JArray pits)foreach(var pit in pits.OfType<JObject>())
            {
                if(!(pit["at"] is JArray xyz)||xyz.Count!=3)continue;
                var p=Vec(xyz)+Vector3.up*.5f;float d=(p-at).sqrMagnitude;
                if(d<best){best=d;fire=p;}
            }
            return best<=FireReach*FireReach;
        }

        // Only an owned item can claim the venue's interaction key. With empty hands the fires have no action.
        internal bool Use(bool input,bool pressed,KeyCode key,out string hint)
        {
            hint="";if(!input||StockKinds<=Marshmallow||StageRoles.Flying||QuestRooms.PromptFrame>=Time.frameCount-1)return false;
            if(PhysicalStock&&PhysicalUse(input,pressed,key,out hint))return true;
            if(!Older)return false;var state=NativeCabaretClient.Festive;var bag=MyBag(state);int held=Held(bag);
            if(held!=0&&held!=1&&held!=Marshmallow)return false;
            if(held==Marshmallow&&!Toasted(bag))
            {
                ulong? start=RoastStart(bag);
                if(start.HasValue){int pct=Mathf.FloorToInt(100*RoastProgress(NativeCabaretClient.FestiveTick,start.Value));hint=L.T("Маршмеллоу жарится  ")+pct+L.T("%   •   9  Убрать");return true;}
                // The server measures reach from its capsule centre in world space.
                var own=NativeCabaretClient.FestivePlayers?.FirstOrDefault(p=>(int)p["actor"]==CabaretNetwork.Actor);
                if(!(own?["position"] is JArray pos)||!ClosestFire(state,Vec(pos),out _))return false;
                hint=key+L.T("   Поджарить маршмеллоу   •   9  Убрать");
            }
            else if(held==1&&HandSparklers)
            {
                bool near=TryHandPose(CabaretNetwork.Actor,out var grip,out var facing)&&NearFlame(state,grip+facing*Vector3.up*.3f);
                hint=(near?key+L.T("   Зажечь от огня"):key+"   "+L.T("Зажечь бенгальский огонь"))+"   •   7"+L.T("  Убрать");
            }
            else hint=key+"   "+(held==0?L.T("Дёрнуть хлопушку"):held==1?L.T("Зажечь бенгальский огонь"):L.T("Съесть поджаренный маршмеллоу"))+"   •   "+(held+6)+L.T("  Убрать");
            if(pressed&&Time.unscaledTime>=nextKey){useFrame=Time.frameCount;useKind=held;}
            return true;
        }

        /// Where a burning hand sparkler is: in the other hand while this hand holds something (2.34.28), else in this one.
        bool LitHandPose(int actor,out Vector3 grip,out Quaternion rotation)
        {
            bool busy=(GoodsStage.Active?GoodsStage.Has(actor).Hand!=null:Held(MyBagOf(actor))>=0)||actor==CabaretNetwork.Actor&&(NativeProps.InHand>=0||PhysGrabber.instance&&PhysGrabber.instance.grabbed);
            return !busy||!HandSparklers?TryHandPose(actor,out grip,out rotation):LeftHandPose(actor,out grip,out rotation);
        }
        bool LeftHandPose(int actor,out Vector3 grip,out Quaternion rotation)
        {
            grip=default;rotation=Quaternion.identity;
            if(actor==CabaretNetwork.Actor)
            {
                var eye=Camera.main;if(!eye||!PlayerController.instance||!PlayerAvatar.instance||SemiFunc.IsSpectating())return false;
                var t=eye.transform;grip=t.TransformPoint(-.22f,-.24f,.44f);rotation=t.rotation*Quaternion.Euler(20,0,-12);
                return true;
            }
            if(!TryHandPose(actor,out var right,out _))return false;
            var guest=NativeCabaretClient.FindGuest(actor);
            var local=guest.InverseTransformPoint(right);local.x=-local.x;
            grip=guest.TransformPoint(local);rotation=guest.rotation*Quaternion.Euler(20,0,-12);
            return true;
        }
        static JToken MyBagOf(int actor)=>NativeCabaretClient.Festive?["bags"]?.FirstOrDefault(b=>(int)b["actor"]==actor);
        bool HandSparklerTip(int actor,out Vector3 tip)
        {
            tip=default;
            if(!LitHandPose(actor,out var grip,out var rotation))return false;
            tip=grip+rotation*Vector3.up*.25f;return true;
        }
        bool TryHandPose(int actor,out Vector3 grip,out Quaternion rotation)
        {
            grip=default;rotation=Quaternion.identity;
            if(GoodsStage.Active&&GoodsStage.Instance.Pose(actor,out var held,true)){grip=held.Grip-held.Turn*Vector3.up*.05f;rotation=held.Turn;return true;} // (where the one bag shows it: GoodsClassics.cs)
            if(actor==CabaretNetwork.Actor)
            {
                var eye=Camera.main;if(!eye||!PlayerController.instance||!PlayerAvatar.instance||SemiFunc.IsSpectating())return false;
                var t=eye.transform;grip=t.TransformPoint(.20f,-.24f,.46f);
                rotation=t.rotation*Quaternion.Euler(20,0,12);
                return true;
            }
            var guest=NativeCabaretClient.FindGuest(actor);
            if(!guest||!guest.gameObject.activeInHierarchy)return false;
            var rig=guest.GetComponent<NativeGuestView>();
            grip=rig?rig.FestiveGrip():guest.TransformPoint(.27f,.45f,.27f);
            rotation=guest.rotation*Quaternion.Euler(20,0,12);
            return true;
        }
        void LateUpdate()
        {
            if(!active||!hall.Visible||!(NativeCabaretClient.Festive is JObject state))return;
            poppers?.Tick();
            if(PhysicalStock)PhysicalFrame(state);
            if(PhysicalStock)PetardFrame(state);
            if(!(state["bags"] is JArray bags))return;
            // QuestRooms publishes its prompt late in Update. It owns even the very first frame looking at a puzzle.
            if(useFrame==Time.frameCount && QuestRooms.PromptFrame!=useFrame && Held(MyBag(state))==useKind)
            {Activate(useKind);nextKey=Time.unscaledTime+.3f;}
            ulong tick=NativeCabaretClient.FestiveTick;
            foreach(var bag in bags)
            {
                int actor=(int)bag["actor"],kind=Held(bag);
                hands.TryGetValue(actor,out var view);
                if(view!=null && view.Kind!=kind)
                {
                    // Stowing keeps cooked stock intact. Only a confirmed bite makes the eating sound.
                    if(view.Kind==Marshmallow&&view.Toasted&&Cooked(bag)<view.CookedCount&&view.Model.activeSelf)art.CookSound(view.Model.transform.TransformPoint(0,.29f,0),true);
                    RemoveHand(actor);view=null;
                }
                if(kind!=0&&kind!=1&&kind!=Marshmallow)continue;
                if(view==null){hands[actor]=view=new HandView{Kind=kind,Model=art.Model(kind,transform),Toasted=Toasted(bag)};if(actor==CabaretNetwork.Actor)OwnShadow.Carry(view.Model);}
                view.Seen=Time.frameCount;
                bool shown=TryHandPose(actor,out var grip,out var rotation);
                view.Model.SetActive(shown);
                bool toasted=Toasted(bag);
                if(shown)
                {
                    var start=RoastStart(bag);
                    if(start.HasValue&&kind==Marshmallow)
                    {
                        ClosestFire(state,grip,out var fire);
                        var to=fire-grip;
                        if(to.sqrMagnitude>.001f)rotation=Quaternion.FromToRotation(rotation*Vector3.up,to.normalized)*rotation;
                    }
                    view.Model.transform.SetPositionAndRotation(grip,rotation);
                    if(kind==Marshmallow)
                    {
                        float progress=toasted?1:start.HasValue?RoastProgress(tick,start.Value):0;
                        if(progress!=view.Colour){art.Toast(view.Model,progress);view.Colour=progress;}
                        if(start.HasValue)art.RoastSteam(view.Model,progress,ref view.Steam);
                        if(toasted&&!view.Toasted&&Cooked(bag)>view.CookedCount)art.CookSound(view.Model.transform.TransformPoint(0,.29f,0),false);
                    }
                }
                view.Toasted=toasted;view.CookedCount=Cooked(bag);
            }
            gone.Clear();
            foreach(var pair in hands)if(pair.Value.Seen!=Time.frameCount)gone.Add(pair.Key);
            foreach(int actor in gone)RemoveHand(actor);
        }
        /// What a guest holds out of the bag, as drawn (null: nothing); for the small ones (GuestLikeness.cs).
        internal static Transform InHandOf(int actor)=>GoodsStage.Active?GoodsStage.InHand(actor):shop&&shop.hands.TryGetValue(actor,out var view)&&view.Model&&view.Model.activeInHierarchy?view.Model.transform:null;
        void RemoveHand(int actor)
        {
            var go=hands[actor].Model;go.SetActive(false);Destroy(go);hands.Remove(actor);
        }
        void ClearHands(){ClearPhysicalViews();ClearPetards();foreach(var hand in hands.Values){hand.Model.SetActive(false);Destroy(hand.Model);}hands.Clear();noticeUntil=0;}
    }
}
