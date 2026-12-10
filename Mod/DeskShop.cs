using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «Лавка»: the host's gifts from the stall (2.25, red/225-gift). A catalogue of tiles with the goods'
        // own icons; whom (everybody in the hall / a team, by its chip / the player picked in «Люди»), how many each, a
        // line that spells out what the press will do, one «Выдать» (pressed twice: «Точно?»), and what the last gift did.
        // The world checks the role, the room in the bags/slots and the press (Server/src/festive_gifts.rs).
        //
        // The data layer is kept to these few members so that the gift pass 2 (gifts into the game's 3 inventory slots,
        // drinks giftable, «1 / до 3») drops in by changing them only: GiftCatalog, GiftIcon, GiftCounts, GiftCountWord,
        // GiftNote, ShopRefusal.
        static bool ShopSupported=>NativeCabaretClient.Implements("stall_gifts");
        internal readonly struct GiftGood{internal readonly int Kind,Price;internal readonly string Name;internal readonly bool Drink;internal GiftGood(int kind,string name,int price,bool drink){Kind=kind;Name=name;Price=price;Drink=drink;}}
        static GiftGood[] GiftCatalog()
        {
            var prices=NativeCabaretClient.Festive?["prices"] as JArray;
            return FestiveShop.Names.Select((n,k)=>new GiftGood(k,n,prices!=null&&k<prices.Count?(int)prices[k]:0,false)).ToArray();
        }
        static Texture GiftIcon(int kind)=>FestiveShop.Picture(kind);
        static readonly int[] GiftCounts={1,3,5};
        static string GiftCountWord(int n)=>n+" шт.";
        /// What the host's last gift did, while the world keeps its note: «Выдано «Хлопушка» по 3 шт.: 40 чел. · сумка полна у 2».
        static string GiftNote()
        {
            var festive=NativeCabaretClient.Festive;var note=(festive?["gifts"] as JArray)?.LastOrDefault(n=>(int)n["by"]==CabaretNetwork.Actor);
            if(note==null||(ulong)note["until"]<=NativeCabaretClient.FestiveTick)return null;
            int kind=(int)note["kind"];string name=kind>=0&&kind<FestiveShop.Names.Length?FestiveShop.Names[kind]:"подарок";int full=((JArray)note["full"]).Count;
            return "Выдано «"+name+"» по "+(int)note["count"]+" шт.: "+((JArray)note["given"]).Count+" чел."+(full>0?" · сумка полна у "+full:"");
        }
        static string ShopRefusal(string code)
        {
            switch(code)
            {
                case "gift_too_soon":return "Подарки — не чаще раза в секунду";
                case "nobody_to_gift":return "Некому выдать: в команде сейчас никого нет";
                case "gift_bags_full":return "Не выдано: у всех получателей сумка полна";
                case "gift_slots_full":return "Не выдано: у всех получателей заняты все 3 слота инвентаря";
                case "gift_pool_busy":return "Сейчас все подарки этого вида в руках — подождите";
                case "invalid_count":return "Столько выдать нельзя";
                case "invalid_festive":return "Такого товара в лавке нет";
                case "invalid_team":return "Такой команды нет";
                default:return null;
            }
        }
        // ---- the panel
        enum GiftTo{All,Team,Player}
        static GiftTo giftTo=GiftTo.All;static int giftTeam,giftCount=1,giftKind;
        sealed class GiftTile{internal RectTransform Rect;internal Image Back,Edge;internal RawImage Icon;internal TextMeshProUGUI Name,Price;internal int Kind;}
        readonly List<GiftTile> giftTiles=new List<GiftTile>();readonly List<Chip> giftChips=new List<Chip>();string giftChipShape;
        TextMeshProUGUI shopWhom,shopNote,shopPreview,shopPicked;MenuButton toAll,toTeam,toPlayer,give,toPeople;readonly List<MenuButton> countButtons=new List<MenuButton>();
        const float ShopW=420;
        void BuildShop(RectTransform root)
        {
            var goods=GiftCatalog();int cols=goods.Length>6?5:4,rows=Math.Max(1,(goods.Length+cols-1)/cols);float tw=(ShopW-(cols-1)*8)/cols,th=Mathf.Min(180,(Foot-Main-46-(rows-1)*8)/rows);
            kit.Text("Shop caption",root,14,Main+7,ShopW,11,10.5f,DeskKit.Dim).text="ЧТО ПОДАРИТЬ — БЕСПЛАТНО, ИЗ ЛАВКИ";
            for(int i=0;i<goods.Length;i++)
            {
                var g=goods[i];var t=new GiftTile{Kind=g.Kind};
                t.Rect=DeskKit.Node("Quest row",root,12+(i%cols)*(tw+8),Main+16+(i/cols)*(th+8),tw,th);
                t.Back=DeskKit.Box("Tile",t.Rect,0,0,tw,th,DeskKit.Panel);t.Edge=DeskKit.Box("Edge",t.Rect,0,th-2,tw,2,Color.clear);
                // The title first: a probe reads a row by its first text.
                t.Name=kit.Text("Title",t.Rect,6,th-24,tw-12,12,11.5f,DeskKit.Ink,TextAlignmentOptions.Center);t.Name.text=g.Name;
                t.Price=kit.Text("Price",t.Rect,6,th-11,tw-12,10,9.5f,DeskKit.Dim,TextAlignmentOptions.Center);
                float icon=Mathf.Min(tw-20,th-36);var p=new GameObject("Gift icon",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(t.Rect,false);
                DeskKit.Put((RectTransform)p.transform,(tw-icon)/2,4,icon,icon);t.Icon=p.GetComponent<RawImage>();t.Icon.raycastTarget=false;
                giftTiles.Add(t);
            }
            kit.Text("Shop hint",root,14,Foot-14,ShopW,11,10,DeskKit.Dim).text="Нажмите подарок, выберите кому и сколько, затем «Выдать».";
            // Whom, how many, the press.
            float x=12+ShopW+10,w=W-12-x;
            DeskKit.Box("Give panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            kit.Text("Whom caption",root,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim).text="КОМУ";
            toAll=kit.Button(root,"Всем",()=>{giftTo=GiftTo.All;Refresh(true);},.5f);toTeam=kit.Button(root,"Команде",()=>{giftTo=GiftTo.Team;Refresh(true);},.5f);
            toPlayer=kit.Button(root,"Игроку",()=>{giftTo=GiftTo.Player;Refresh(true);},.5f);
            float bx=x+8;bx+=kit.Place(toAll,bx,Main+25)+16;bx+=kit.Place(toTeam,bx,Main+25)+16;kit.Place(toPlayer,bx,Main+25);
            shopWhom=kit.Text("Whom",root,x+8,Main+42,w-16,12,11.5f,DeskKit.Ink);
            shopPicked=kit.Text("Picked",root,x+8,Main+60,w-16,11,10.5f,DeskKit.Dim);
            toPeople=kit.Button(root,"Выбрать в «Людях»",()=>Show(Section.People),.46f);kit.Place(toPeople,x+8,Main+78);
            kit.Text("Count caption",root,x+8,Main+136,w-16,11,10.5f,DeskKit.Dim).text="СКОЛЬКО КАЖДОМУ";
            bx=x+8;foreach(int n in GiftCounts){int c=n;var b=kit.Button(root,GiftCountWord(n),()=>{giftCount=c;Refresh(true);},.5f);bx+=kit.Place(b,bx,Main+152)+16;countButtons.Add(b);}
            DeskKit.Box("Split",root,x+8,Main+166,w-16,1,DeskKit.Line);
            shopPreview=kit.Text("Preview",root,x+8,Main+180,w-16,12,11.5f,DeskKit.Gold);
            give=kit.Button(root,"Выдать",()=>{},.72f);kit.Place(give,x+8,Main+204);
            shopNote=kit.Text("Gift note",root,x+8,Main+230,w-16,12,11,DeskKit.Go);
        }
        void FrameShop()
        {
            if(DeskKit.Pressed&&dragged==null)
            {
                foreach(var t in giftTiles)if(t.Rect&&DeskKit.Over(t.Rect)){giftKind=t.Kind;kit.Click();Refresh(true);break;}
                foreach(var c in giftChips)if(c.Rect&&c.Rect.gameObject.activeInHierarchy&&DeskKit.Over(c.Rect)){giftTeam=c.Team;giftTo=GiftTo.Team;kit.Click();Refresh(true);break;}
            }
        }
        int[] GiftRecipients()
        {
            var here=Players.Select(p=>(int)p["actor"]).ToArray();
            if(giftTo==GiftTo.All)return here;if(giftTo==GiftTo.Player)return here.Contains(picked)?new[]{picked}:new int[0];
            var members=Teams.FirstOrDefault(t=>(int)t["id"]==giftTeam)?["members"] as JArray;return members==null?new int[0]:members.Select(m=>(int)m).Where(here.Contains).ToArray();
        }
        void RefreshShop(bool force)
        {
            var teams=Teams;var goods=GiftCatalog();
            if(teams.Length==0&&giftTo==GiftTo.Team)giftTo=GiftTo.All;if(giftTo==GiftTo.Team&&teams.All(t=>(int)t["id"]!=giftTeam))giftTeam=(int)teams[0]["id"];
            if(!GiftCounts.Contains(giftCount))giftCount=GiftCounts[0];if(goods.All(g=>g.Kind!=giftKind)&&goods.Length>0)giftKind=goods[0].Kind;
            foreach(var t in giftTiles)
            {
                var g=goods.FirstOrDefault(z=>z.Kind==t.Kind);bool on=t.Kind==giftKind;
                DeskKit.Say(t.Price,(g.Drink?"напиток · ":"")+(g.Price>0?"в лавке "+g.Price+" мон.":""));
                if(!t.Icon.texture){var icon=GiftIcon(t.Kind);if(icon){t.Icon.texture=icon;t.Icon.color=Color.white;}else t.Icon.color=new Color(1,1,1,.06f);}
                DeskKit.Tint(t.Back,on?new Color(1f,.84f,.42f,.20f):DeskKit.Panel);DeskKit.Tint(t.Edge,on?DeskKit.Gold:Color.clear);DeskKit.Tint(t.Name,on?DeskKit.Gold:DeskKit.Ink);
            }
            // Team chips (only while «Команде» is chosen), in the teams' colours.
            float x=12+ShopW+10,w=W-12-x;string shape=string.Join(",",teams.Select(t=>(int)t["id"]));
            if(shape!=giftChipShape)
            {
                giftChipShape=shape;foreach(var c in giftChips)if(c.Rect)Destroy(c.Rect.gameObject);giftChips.Clear();float cw=(w-16-6)/2;
                for(int i=0;i<teams.Length&&i<8;i++)
                {
                    int id=(int)teams[i]["id"];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Gift team",roots[Section.Shop],x+8+(i%2)*(cw+6),Main+54+(i/2)*19,cw,16);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,16,DeskKit.PanelHi);c.Swatch=DeskKit.Box("Team colour",c.Rect,0,0,4,16,DeskKit.TeamColour(id));
                    c.Button=kit.Button(c.Rect,"команда "+id,()=>{giftTeam=id;giftTo=GiftTo.Team;Refresh(true);},.44f);giftChips.Add(c);
                }
                Wire();
            }
            foreach(var c in giftChips)
            {
                DeskKit.Show(c.Rect,giftTo==GiftTo.Team);if(giftTo!=GiftTo.Team)continue;
                var t=teams.FirstOrDefault(z=>(int)z["id"]==c.Team);DeskKit.Relabel(c.Button,Short(TeamLabel(teams,c.Team),12)+" · "+(((JArray)t?["members"])?.Count??0));kit.Place(c.Button,8,8);
                DeskKit.Tint(c.Back,c.Team==giftTeam?new Color(1f,.84f,.42f,.26f):DeskKit.PanelHi);DeskKit.Colour(c.Button,c.Team==giftTeam?DeskKit.Gold:DeskKit.Ink);
            }
            var whom=GiftRecipients();
            string to=giftTo==GiftTo.All?"всем в зале: "+whom.Length+" чел.":giftTo==GiftTo.Team?TeamLabel(teams,giftTeam)+": "+whom.Length+" чел.":picked!=0&&whom.Length>0?Name(picked):"никто не выбран";
            DeskKit.Say(shopWhom,giftTo==GiftTo.Team?"":to);
            DeskKit.Show(shopPicked,giftTo==GiftTo.Player);DeskKit.Enable(toPeople,giftTo==GiftTo.Player);
            DeskKit.Say(shopPicked,whom.Length>0?"выбран в «Людях»":"выберите игрока в «Людях» и вернитесь");
            DeskKit.Colour(toAll,giftTo==GiftTo.All?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toTeam,giftTo==GiftTo.Team?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toPlayer,giftTo==GiftTo.Player?DeskKit.Gold:DeskKit.Ink);
            DeskKit.Enable(toTeam,teams.Length>0);
            for(int i=0;i<countButtons.Count&&i<GiftCounts.Length;i++)DeskKit.Colour(countButtons[i],GiftCounts[i]==giftCount?DeskKit.Gold:DeskKit.Ink);
            var good=goods.FirstOrDefault(g=>g.Kind==giftKind);int kind=giftKind,count=giftCount;
            string what="«"+good.Name+"» × "+GiftCountWord(count)+" — "+(giftTo==GiftTo.Team?TeamLabel(teams,giftTeam)+" ("+whom.Length+" чел.)":to);
            DeskKit.Say(shopPreview,whom.Length>0?what:"Некому выдать: "+to);DeskKit.Tint(shopPreview,whom.Length>0?DeskKit.Gold:Misfit);
            string key="gift"+kind+"|"+giftTo+"|"+giftTeam+"|"+picked+"|"+count;
            DeskKit.Relabel(give,Sure(key,"Выдать"));DeskKit.Enable(give,whom.Length>0&&goods.Length>0);
            DeskKit.Rebind(give,()=>Confirmed(key,"выдать "+what,()=>Give(kind,count)));
            DeskKit.Say(shopNote,GiftNote()??"");
        }
        void Give(int kind,int count)
        {
            var command=new JObject{{"do","gift"},{"kind",kind},{"count",count},{"to",giftTo==GiftTo.All?"all":giftTo==GiftTo.Team?"team":"player"},{"press",UnityEngine.Random.Range(1,int.MaxValue)}};
            if(giftTo==GiftTo.Team)command["team"]=giftTeam;if(giftTo==GiftTo.Player)command["actor"]=picked;
            Do(command);
        }
    }
}
