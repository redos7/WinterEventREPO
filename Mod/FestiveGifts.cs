using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    // A gift from the host arrives in the bag (top right, keys 6–9) with the game's own focus line, as a coin does.
    internal sealed partial class FestiveShop
    {
        readonly HashSet<ulong> giftsSeen=new HashSet<ulong>();
        void GiftNotices(JObject state)
        {
            if(!(state?["gifts"] is JArray notes))return;
            ulong tick=NativeCabaretClient.FestiveTick;int me=CabaretNetwork.Actor;
            foreach(var note in notes)
            {
                ulong id=(ulong)note["id"];if(!giftsSeen.Add(id))continue;
                // A note seen late (the hall just loaded) is not news any more.
                if(tick>(ulong)note["tick"]+(ulong)(NativeCabaretClient.TickHz*3))continue;
                int kind=(int)note["kind"],count=(int)note["count"];if(kind<0||kind>=Names.Length)continue;
                bool got=((JArray)note["given"]).Any(a=>(int)a==me),full=((JArray)note["full"]).Any(a=>(int)a==me);
                string from=(int)note["by"]==me?"Подарок себе":"Ведущий подарил вам";
                if(got){string text=from+": "+Names[kind]+(count>1?" ×"+count:"")+" · клавиша "+(kind+6);SemiFunc.UIFocusText(text,Color.white,new Color(1f,.85f,.3f),5f);Notice(text);}
                else if(full){string text="Ведущий раздал «"+Names[kind]+"», но ваша сумка полна (6 из 6)";SemiFunc.UIFocusText(text,Color.white,new Color(1f,.6f,.45f),5f);Notice(text);}
            }
            if(giftsSeen.Count>256)giftsSeen.Clear();
        }
    }
}
