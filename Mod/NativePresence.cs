using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
namespace StarlightCabaret
{
    // One-shot server events, not roster differences: a late join never floods
    // the HUD with everybody already in the room.
    internal static class NativePresence
    {
        static ulong sequence;
        static readonly Dictionary<string,string> cards=new Dictionary<string,string>();
        internal static void Clear(){sequence=0;cards.Clear();NoticeCards.Clear();}
        internal static void Observe(string json,int localActor)
        {
            if(json.Length>1024)return;
            try {
                var e=JObject.Parse(json);ulong seq=(ulong)e["seq"];int actor=(int)e["actor"];string phase=(string)e["phase"];
                if(seq<=sequence||actor<=0||(phase!="joining"&&phase!="joined"&&phase!="left"))return;
                sequence=seq;if(actor==localActor)return;
                Show(actor,Clean((string)e["name"]),phase);
            }catch(Exception){ /* malformed notice is nonessential */ }
        }
        static string Clean(string raw)
        {
            var b=new StringBuilder();foreach(char c in raw??"") {if(b.Length>=32)break;if(!char.IsControl(c)&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format)b.Append(c);}
            return b.Length==0?L.T("Игрок"):b.ToString();
        }
        static void Show(int actor,string name,string phase)
        {
            // One card evolves from connecting to joined. A quick reconnect comes with
            // a new actor number: it takes over the card still showing for that name.
            string key="guest "+actor;
            if(!NoticeCards.Showing(key)&&cards.TryGetValue(name,out var earlier)&&NoticeCards.Showing(earlier))key=earlier;
            cards[name]=key;
            bool joined=phase=="joined",left=phase=="left";
            NoticeCards.Show(left?NoticeIcon.Leave:joined?NoticeIcon.Arrive:NoticeIcon.Wait,name,joined?L.T(" вошёл в комнату"):left?L.T(" вышел из комнаты"):L.T(" подключается…"),
                joined?NoticeSound.Arrive:left?NoticeSound.Leave:NoticeSound.None,key,passing:true);
        }
    }
}
