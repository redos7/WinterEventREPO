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
        internal static string GiftName(int kind)=>kind>=0&&kind<GiftDrink?Names[kind]:kind>=GiftDrink&&kind<GiftKinds?CabaretDrinks.Russian[kind-GiftDrink]:L.T("подарок");
        internal static Texture2D GiftPicture(int kind)=>kind<GiftDrink?Picture(kind):CabaretDrinks.DrinkPicture(kind-GiftDrink);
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
            int used=0;
            if(festive?["items"] is JArray items)used+=items.Count(i=>(int)i["owner"]==actor&&(int)i["slot"]>=0);
            if(festive?["gift_slots"] is JArray rows)used+=rows.Count(r=>(int)r[0]==actor);
            return Mathf.Max(0,3-used);
        }
        int takeGiftSlot=-1;float takeGiftAt;ulong takeGiftTick;
        internal static void TakeGift(int slot,int kind)
        {
            if(!shop||!GiftSlots||slot<0||slot>=3)return;
            if(PhysGrabber.instance&&PhysGrabber.instance.grabbed){shop.Notice(L.T("Сначала освободите руку"));return;}
            shop.takeGiftSlot=slot;shop.takeGiftAt=Time.unscaledTime;shop.takeGiftTick=NativeCabaretClient.FestiveTick;shop.requestAt=Time.unscaledTime;
            NativeCabaretClient.PropAction(new JObject{{"action","festive_use"},{"mode","take"},{"kind",kind},{"slot",slot}});
        }
        // The world says which prop it handed me; grab it like a stored purchase taken out.
        void GiftTakeFrame(JObject state)
        {
            if(takeGiftSlot<0)return;
            if(Time.unscaledTime>takeGiftAt+3||Cursor.visible||Cursor.lockState!=CursorLockMode.Locked||!PlayerAvatar.instance||SemiFunc.IsSpectating()||PhysGrabber.instance&&PhysGrabber.instance.grabbed)
            {Debug.Log("[Cabaret] GIFT TAKE gave up: late "+(Time.unscaledTime>takeGiftAt+3)+" cursor "+Cursor.lockState+" grabbed "+(PhysGrabber.instance&&PhysGrabber.instance.grabbed)+" handed "+state?["handed"]?.ToString(Newtonsoft.Json.Formatting.None));takeGiftSlot=-1;return;}
            if(!(state?["handed"] is JArray handed))return;
            int me=CabaretNetwork.Actor;
            foreach(var h in handed)
                if((int)h[0]==me&&(ulong)h[2]+(ulong)NativeCabaretClient.TickHz>=takeGiftTick&&NativeProps.GrabRetrieved((int)h[1])){Debug.Log("[Cabaret] GIFT TAKE grabbing prop "+h[1]);takeGiftSlot=-1;return;}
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
                int kind=(int)note["kind"],count=(int)note["count"];if(kind<0||kind>=GiftKinds)continue;
                bool got=((JArray)note["given"]).Any(a=>(int)a==me),full=((JArray)note["full"]).Any(a=>(int)a==me);
                string from=(int)note["by"]==me?L.T("Подарок себе"):L.T("Ведущий подарил вам");
                bool slots=GiftSlots;
                if(got)
                {
                    int mine=0;for(int s=0;s<3;s++)if(GiftInSlot(s,me,out _)==kind)mine++;
                    string text=from+": "+GiftName(kind)+(count>1&&mine>1?" ×"+mine:"");
                    SemiFunc.UIFocusText(text,Color.white,new Color(1f,.85f,.3f),5f);
                    Notice(text+(slots?Pad.On?L.T(" · в инвентаре, крестовина"):L.T(" · в инвентаре, клавиши 1–3"):Pad.On?L.T(" · в сумке"):L.T(" · клавиша ")+(kind+6)));
                }
                else if(full){string text=L.T("Ведущий раздал «")+GiftName(kind)+L.T("», но ")+(slots?L.T("в вашем инвентаре нет места (3 из 3)"):L.T("ваша сумка полна (6 из 6)"));SemiFunc.UIFocusText(text,Color.white,new Color(1f,.6f,.45f),5f);Notice(text);}
            }
            if(giftsSeen.Count>256)giftsSeen.Clear();
        }
    }
}
