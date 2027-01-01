using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    // A gift from the host (Server/src/festive_gifts.rs) lands in the recipient's own stock inventory, slots 1–3
    // (the game's keys 1–2–3), the way a stored purchase sits there: an icon in the slot, no prop in the world.
    // Taking it out (the slot key) asks the world for a prop from the host's gift pool and grabs it, as taking a
    // stored purchase out does. Gift kinds: 0–3 the stall's goods, 4–9 its six drinks.
    internal sealed partial class FestiveShop
    {
        internal const int GiftDrink=4,GiftKinds=GiftDrink+6;
        internal static bool GiftSlots=>NativeCabaretClient.Implements("gift_slots");
        internal static string GiftName(int kind)=>Goods.Name(kind)??(kind>=0&&kind<GiftDrink?Names[kind]:kind>=GiftDrink&&kind<GiftKinds?CabaretDrinks.Russian[kind-GiftDrink]:L.T("подарок"));
        internal static Texture2D GiftPicture(int kind)=>kind>=Goods.First||Goods.Picture(kind)?Goods.Picture(kind):kind<GiftDrink?Picture(kind):CabaretDrinks.DrinkPicture(kind-GiftDrink);
        // The gift in one of my slots: its kind and whether it is toasted, or -1.
        internal static int GiftInSlot(int slot,int actor,out bool toasted)
        {
            toasted=false;
            if(NativeCabaretClient.Festive?["gift_slots"] is JArray rows)
                foreach(var r in rows)if((int)r[0]==actor&&(int)r[1]==slot){toasted=(int)r[3]!=0;return (int)r[2];}
            return -1;
        }
        // How many of an actor's three slots are free (stored purchases and gifts both fill one).
        internal static int FreeSlots(JObject festive,int actor)
        {
            if(!Older)return 3; // (one bag has room for everything)
            int used=0;
            if(festive?["items"] is JArray items)used+=items.Count(i=>(int)i["owner"]==actor&&(int)i["slot"]>=0);
            if(festive?["gift_slots"] is JArray rows)used+=rows.Count(r=>(int)r[0]==actor);
            return Mathf.Max(0,3-used);
        }
        /// (2.36.1) A sparkler always comes out of its slot: when no prop is free or none has room in a crowd, straight into the
        /// hand like one out of the bag. And a gift of them finds a place always: past the three slots in the bag.
        internal static bool FreeGiftSparklers=>NativeCabaretClient.Implements("free_gift_sparklers");
        /// Whether a gift of this kind has a place with this guest.
        internal static bool GiftFits(int kind,int freeSlots)=>!Older||kind>=Goods.First||freeSlots>0||kind==1&&FreeGiftSparklers;
        /// The newer goods ask by themselves (Goods.cs); a refusal is told with the shop's own.
        internal static void Asked(){if(shop)shop.requestAt=Time.unscaledTime;}
        internal static void HandFull(){if(shop)shop.Notice(L.T("Сначала освободите руку"));}
        int takeBag=-1; // sparklers in my bag when one was asked for out of a slot (-1: none was)
        // It has come into the hand or the bag instead of the air before me: nothing to catch any more.
        bool CameToHand(JObject state)
        {
            var bag=MyBag(state);if(takeBag<0||Units(bag,1)<=takeBag)return false;
            takeBag=-1;if(Held(bag)!=1)Notice(L.T("Бенгальский огонь в сумке  •  7  взять в руку"));return true;
        }
        /// A drink is on its way out of the bag: its cup is taken hold of as soon as the world says which one it is.
        internal static void ExpectCup(){if(!shop)return;shop.takeGiftSlot=99;shop.takeGiftAt=Time.unscaledTime;shop.takeGiftTick=NativeCabaretClient.FestiveTick;shop.takeBag=-1;}
        int takeGiftSlot=-1,tookProp=-1;float takeGiftAt;ulong takeGiftTick,tookTick;
        internal static void TakeGift(int slot,int kind)
        {
            if(!shop||!GiftSlots||slot<0||slot>=3)return;
            if(PhysGrabber.instance&&PhysGrabber.instance.grabbed){shop.Notice(L.T("Сначала освободите руку"));return;}
            shop.takeGiftSlot=slot;shop.takeGiftAt=Time.unscaledTime;shop.takeGiftTick=NativeCabaretClient.FestiveTick;shop.requestAt=Time.unscaledTime;shop.takeBag=kind==1?Count(1):-1;
            NativeCabaretClient.PropAction(new JObject{{"action","festive_use"},{"mode","take"},{"kind",kind},{"slot",slot}});
        }
        // The world says which prop it handed me; grab it like a stored purchase taken out.
        int keptCup=-1,servedCup=-1;float keptAt,keptLost,servedAt=-9;bool keptSeen,servedDown;
        /// The use key sets it on the counter: when the world takes it out of the hand now, that is no hitch and no word on its way, and the grabber opens
        /// with it. (Else it asked for the glass again at once, and what had been served came back.) Refused, it stays in the hand as it was.
        internal static void CupServed(){if(!shop)return;shop.servedCup=shop.keptCup;shop.servedAt=Time.unscaledTime;shop.servedDown=NativeProps.InHand>=0&&SemiFunc.InputHold(InputKey.Grab);}
        bool Served=>servedCup>=0&&Time.unscaledTime-servedAt<2;
        /// The game's grabber lets go of what it was made to hold after a moment unless the button is held. A digit is a digit for
        /// everything in the bar: the cup stays, until its digit is pressed again, it is thrown, or one takes hold of it oneself.
        void KeepCup()
        {
            // (Served with the grab button still down: the stock grabber would catch it off the counter again a tenth of a second later. It stays open until the button is let go.)
            if(servedDown){if(!SemiFunc.InputHold(InputKey.Grab))servedDown=false;else if(PhysGrabber.instance&&!PhysGrabber.instance.grabbed)PhysGrabber.instance.OverrideGrabDisable(.2f);}
            if(keptCup<0)return;bool held=NativeProps.InHand==keptCup;keptSeen|=held;keptLost=held?0:keptLost+Mathf.Min(Time.unscaledDeltaTime,.1f);
            // (A hitch, or a word of the world's on its way, is no letting go: for half a second it is taken back, a long frame counted as a short one.)
            bool gone=!held&&(keptSeen?keptLost>.6f||Served&&servedCup==keptCup:Time.unscaledTime-keptAt>3);
            // (The world holds it already; if our own grabber cannot get there, it is set down again.)
            if(!held&&!keptSeen&&Time.unscaledTime-keptAt>3)NativeCabaretClient.PropAction(new JObject{{"action","prop_release"}});
            if(SemiFunc.InputHold(InputKey.Grab)||Cursor.visible||!PlayerAvatar.instance||SemiFunc.IsSpectating()||gone||!NativeProps.Hold(keptCup))LetCup();
        }
        /// The world has put this cup into my hand, and the game's own grabber is still on its way to it.
        internal static bool CupComing(int prop)=>shop&&!(shop.Served&&shop.servedCup==prop)&&(shop.takeGiftSlot==99||shop.keptCup==prop);
        /// It came out of the bag and is held by itself: no mouse button has it.
        internal static bool KeepsItself(int prop)=>shop&&prop>=0&&shop.keptCup==prop;
        /// From here on the game's own rule holds again: what no button holds is let go.
        internal static void LetCup(){if(shop)shop.keptCup=-1;if(PhysGrabber.instance)PhysGrabber.instance.OverrideGrab(null,0);}
        void GiftTakeFrame(JObject state)
        {
            KeepCup();
            if(takeGiftSlot<0)return;
            if(CameToHand(state)){takeGiftSlot=-1;return;}
            // (The one just served is still leaving the grabber: the next one waits for that, it is not given up.)
            if(takeGiftSlot==99&&Served&&Time.unscaledTime<takeGiftAt+1&&PhysGrabber.instance&&PhysGrabber.instance.grabbed)return;
            if(Time.unscaledTime>takeGiftAt+3||Cursor.visible||Cursor.lockState!=CursorLockMode.Locked||!PlayerAvatar.instance||SemiFunc.IsSpectating()||PhysGrabber.instance&&PhysGrabber.instance.grabbed)
            {Debug.Log("[Cabaret] GIFT TAKE gave up: late "+(Time.unscaledTime>takeGiftAt+3)+" cursor "+Cursor.lockState+" grabbed "+(PhysGrabber.instance&&PhysGrabber.instance.grabbed)+" handed "+state?["handed"]?.ToString(Newtonsoft.Json.Formatting.None));takeGiftSlot=-1;return;}
            if(!(state?["handed"] is JArray handed))return;
            int me=CabaretNetwork.Actor;
            // (The newest of mine alone, and none twice: the list still names the one before, which may stand on the counter by now.)
            JToken h=null;foreach(var one in handed)if((int)one[0]==me)h=one;if(h==null||(int)h[1]==tookProp&&(ulong)h[2]==tookTick)return;
            if((ulong)h[2]+(ulong)NativeCabaretClient.TickHz>=takeGiftTick&&NativeProps.GrabRetrieved((int)h[1])){tookProp=(int)h[1];tookTick=(ulong)h[2];Debug.Log("[Cabaret] GIFT TAKE grabbing prop "+h[1]);if(takeGiftSlot==99){keptCup=(int)h[1];servedCup=-1;keptAt=Time.unscaledTime;keptSeen=false;keptLost=0;NativeProps.Hold(keptCup);}takeGiftSlot=-1;return;}
        }
        readonly HashSet<ulong> giftsSeen=new HashSet<ulong>();
        void GiftNotices(JObject state)
        {
            GiftTakeFrame(state);
            if(!(state?["gifts"] is JArray notes))return;
            ulong tick=NativeCabaretClient.FestiveTick;int me=CabaretNetwork.Actor;
            foreach(var note in notes)
            {
                ulong id=(ulong)note["id"];if(!giftsSeen.Add(id))continue;
                // A note seen late (the hall just loaded) is not news any more.
                if(tick>(ulong)note["tick"]+(ulong)(NativeCabaretClient.TickHz*3))continue;
                int kind=(int)note["kind"],count=(int)note["count"];if(kind<0||kind>=GiftKinds&&Goods.Of(kind)==null)continue;
                bool got=((JArray)note["given"]).Any(a=>(int)a==me),full=((JArray)note["full"]).Any(a=>(int)a==me);
                string from=(int)note["by"]==me?L.T("Подарок себе"):L.T("Ведущий подарил вам");
                bool slots=GiftSlots;
                if(!Older||kind>=Goods.First)
                {
                    string digit=BagBar.DigitOf(kind);if(got)NoticeCards.Show(NoticeIcon.Gift,from,GiftName(kind)+(count>1?" ×"+count:"")+(Pad.On||digit.Length==0?L.T(" · в инвентаре"):L.T(" · в инвентаре, клавиша ")+digit));
                    continue;
                }
                if(got)
                {
                    int mine=0;for(int s=0;s<3;s++)if(GiftInSlot(s,me,out _)==kind)mine++;
                    NoticeCards.Show(NoticeIcon.Gift,from,GiftName(kind)+(count>1&&mine>1?" ×"+mine:"")+(slots&&(mine>0||kind!=1)?Pad.On?L.T(" · в инвентаре, крестовина"):L.T(" · в инвентаре, клавиши 1–3"):"")+
                        // (Sparklers past the slots are in the bag.)
                        (!slots||kind==1&&FreeSlots(state,me)==0&&Count(1)>0?Pad.On?L.T(" · в сумке"):L.T(" · клавиша ")+(kind+6):""));
                }
                else if(full)
                {
                    string why=slots?L.T("в вашем инвентаре нет места (3 из 3)"):L.T("ваша сумка полна (6 из 6)");
                    NoticeCards.Show(NoticeIcon.Trouble,char.ToUpper(why[0])+why.Substring(1),L.T("Ведущий раздал «")+GiftName(kind)+L.Close,NoticeSound.Trouble);
                }
            }
            if(giftsSeen.Count>256)giftsSeen.Clear();
        }
    }
}
