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
        // The data layer is the gift pass 2 API (Mod/StallGifts.cs): gifts land in the game's own three inventory slots
        // (keys 1–3), the four goods and the six drinks, one press gives 1 or «as many as fit, up to 3».
        static bool ShopSupported=>StallGifts.Supported;
        static StallGifts.Good[] GiftCatalog()=>StallGifts.Catalog();
        static Texture GiftIcon(int kind)=>FestiveShop.GiftPicture(kind);
        static string ShopRefusal(string code)=>code=="gift_pool_busy"?L.T("Сейчас все подарки этого вида в руках у гостей — подождите, пока их используют"):StallGifts.Refusal(code);
        /// The last gift in the desk's words: «Выдано «Хлопушка», до 3: 44 игрокам · не у всех было 3 места — положили сколько влезло (44) · нет места у 2».
        static string GiftNote()
        {
            var note=(NativeCabaretClient.Festive?["gifts"] as JArray)?.LastOrDefault(n=>(int)n["by"]==CabaretNetwork.Actor);
            if(note==null||(ulong)note["until"]<=NativeCabaretClient.FestiveTick)return null;
            int given=((JArray)note["given"]).Count,full=((JArray)note["full"]).Count,shortOf=(int?)note["short"]??0;bool fill=(int)note["count"]>1;
            return StallGifts.Once(L.T("Выдано «")+FestiveShop.GiftName((int)note["kind"])+L.Close)+(fill?L.T(", до 3"):"")+": "+StallGifts.People(given)+(fill&&shortOf>0?L.T(" · меньше 3 — у ")+shortOf+L.T(" (не хватило слотов)"):"")+(full>0?L.T(" · нет места у ")+full:"");
        }
        // ---- the panel
        static int giftKind,shopDepartment;static bool shopMe;
        /// The stall's own three departments (CabaretStallMenu.Stock). All the goods on one sheet left each tile a line of text without its picture, and nobody found the fireworks.
        static int DepartmentOf(int gift)=>gift<3?2:gift<Goods.First?0:CabaretStallMenu.DepartmentOf(gift);
        sealed class GiftTile{internal RectTransform Rect;internal Image Back,Edge;internal RawImage Icon;internal TextMeshProUGUI Name;internal int Kind,Department;}
        readonly List<GiftTile> giftTiles=new List<GiftTile>();readonly List<Chip> giftChips=new List<Chip>();string giftChipShape;
        TextMeshProUGUI barLine,shopWhom,shopNote,shopPreview,shopPicked,shopRoom,shopHint;string shopWords;readonly MenuButton[] shopTabs=new MenuButton[3];MenuButton barSwitch,toAll,toTeam,toPlayer,toMe,give,toPeople,giveOne,giveFill;
        const float ShopW=420;
        void BuildShop(RectTransform root)
        {
            var goods=GiftCatalog();var here=new int[3];int most=goods.Length==0?1:goods.GroupBy(g=>DepartmentOf(g.Kind)).Max(d=>d.Count()),cols=5,rows=Math.Max(3,(most+cols-1)/cols);const float Shelf=Main+42;float tw=(ShopW-(cols-1)*8)/cols,th=(Foot-20-Shelf-(rows-1)*7)/rows;
            kit.Text("Shop caption",root,14,Main+7,ShopW,11,10.5f,DeskKit.Dim).text=L.T("ЧТО ПОДАРИТЬ — БЕСПЛАТНО, ИЗ ЛАВКИ");
            // The bar: with no bartender the bottles are behind the grille, unless the host lets everybody mix.
            barLine=kit.Text("Bar line",root,14+ShopW-215,Main+7,150,11,10.5f,DeskKit.Dim,TextAlignmentOptions.MidlineRight);barSwitch=kit.Button(root,L.T("Разрешить"),()=>BarWorld.LetAll(Wanted.Not("bar",BarWorld.SelfService)),.44f);
            string[] sections={L.T("Напитки и угощения"),L.T("Для вечера"),L.T("Фейерверки")};float sx=14;
            for(int d=0;d<3;d++){int which=d;shopTabs[d]=kit.Button(root,sections[d],()=>{shopDepartment=which;var all=GiftCatalog();if(all.Any(g=>DepartmentOf(g.Kind)==which)&&DepartmentOf(giftKind)!=which)giftKind=all.First(g=>DepartmentOf(g.Kind)==which).Kind;Refresh(true);},.54f);sx+=kit.Place(shopTabs[d],sx,Main+24)+20;}
            for(int i=0;i<goods.Length;i++)
            {
                var g=goods[i];var t=new GiftTile{Kind=g.Kind,Department=DepartmentOf(g.Kind)};int at=here[t.Department]++;
                t.Rect=DeskKit.Node("Quest row",root,12+(at%cols)*(tw+8),Shelf+(at/cols)*(th+7),tw,th);
                t.Back=DeskKit.Box("Tile",t.Rect,0,0,tw,th,DeskKit.Panel);t.Edge=DeskKit.Box("Edge",t.Rect,0,th-2,tw,2,Color.clear);
                // The title first: a probe reads a row by its first text.
                // Two lines for the long drink names («Какао с маршмеллоу» in a fifth of the panel).
                t.Name=kit.Text("Title",t.Rect,3,th-24,tw-6,22,10f,DeskKit.Ink,TextAlignmentOptions.Center);t.Name.text=g.Name;t.Name.textWrappingMode=TextWrappingModes.Normal;t.Name.lineSpacing=-18;
                float icon=Mathf.Max(16,Mathf.Min(tw-20,th-28));var p=new GameObject("Gift icon",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(t.Rect,false);
                DeskKit.Put((RectTransform)p.transform,(tw-icon)/2,3,icon,icon);t.Icon=p.GetComponent<RawImage>();t.Icon.raycastTarget=false;
                giftTiles.Add(t);PadSpot.Make(t.Rect);
            }
            shopHint=kit.Text("Shop hint",root,14,Foot-14,ShopW,11,10,DeskKit.Dim);shopWords=!FestiveShop.Older?L.T("Подарок ложится в инвентарь к каждому, монеты не тратятся."):Pad.On?L.T("Подарок ложится в свободный слот инвентаря, монеты не тратятся."):L.T("Подарок ложится в свободный слот инвентаря (клавиши 1–3), монеты не тратятся.");
            // Whom, how many, the room they have, the press.
            float x=12+ShopW+10,w=W-12-x;
            DeskKit.Box("Give panel",root,x,Main,w,Foot-Main-6,DeskKit.Panel);
            kit.Text("Whom caption",root,x+8,Main+9,w-16,11,10.5f,DeskKit.Dim).text=L.T("КОМУ");
            toAll=kit.Button(root,L.T("Всем"),()=>{shopMe=false;StallGifts.Target=StallGifts.To.All;Refresh(true);},.5f);toTeam=kit.Button(root,L.T("Команде"),()=>{shopMe=false;StallGifts.Target=StallGifts.To.Team;Refresh(true);},.5f);
            toPlayer=kit.Button(root,L.T("Игроку"),()=>{shopMe=false;StallGifts.Target=StallGifts.To.Player;Refresh(true);},.5f);toMe=kit.Button(root,L.T("Себе"),()=>{shopMe=true;StallGifts.Target=StallGifts.To.Player;Refresh(true);},.5f);
            float bx=x+8;bx+=kit.Place(toAll,bx,Main+25)+12;bx+=kit.Place(toTeam,bx,Main+25)+12;bx+=kit.Place(toPlayer,bx,Main+25)+12;kit.Place(toMe,bx,Main+25);
            shopWhom=kit.Text("Whom",root,x+8,Main+44,w-16,12,12f,DeskKit.Ink);
            shopPicked=kit.Text("Picked",root,x+8,Main+62,w-16,11,10.5f,DeskKit.Dim);
            toPeople=kit.Button(root,L.T("Выбрать в «Людях»"),()=>Show(Section.People),.46f);kit.Place(toPeople,x+8,Main+80);
            kit.Text("Count caption",root,x+8,Main+136,w-16,11,10.5f,DeskKit.Dim).text=L.T("СКОЛЬКО КАЖДОМУ");
            giveOne=kit.Button(root,L.T("По 1"),()=>{StallGifts.Fill=false;Refresh(true);},.5f);giveFill=kit.Button(root,FestiveShop.Older?L.T("Сколько влезет, до 3"):L.T("По 3"),()=>{StallGifts.Fill=true;Refresh(true);},.5f);
            bx=x+8;bx+=kit.Place(giveOne,bx,Main+152)+18;kit.Place(giveFill,bx,Main+152);
            DeskKit.Box("Split",root,x+8,Main+168,w-16,1,DeskKit.Line);
            kit.Text("Room caption",root,x+8,Main+176,w-16,11,10.5f,DeskKit.Dim).text=FestiveShop.Older?L.T("СВОБОДНЫЕ СЛОТЫ У ПОЛУЧАТЕЛЕЙ"):L.T("МЕСТО У ПОЛУЧАТЕЛЕЙ");
            shopRoom=kit.Text("Room",root,x+8,Main+190,w-16,12,11f,DeskKit.Ink);
            shopPreview=kit.Text("Preview",root,x+8,Main+208,w-16,12,11.5f,DeskKit.Gold);
            give=kit.Button(root,L.T("Выдать"),()=>{},.72f);kit.Place(give,x+8,Main+228);
            shopNote=kit.Text("Gift note",root,x+8,Main+252,w-16,12,11,DeskKit.Go);
        }
        void FrameShop()
        {
            if(DeskKit.Pressed&&dragged==null)
            {
                foreach(var t in giftTiles)if(t.Rect&&DeskKit.Over(t.Rect)){giftKind=t.Kind;kit.Click();Refresh(true);break;}
                foreach(var c in giftChips)if(c.Rect&&c.Rect.gameObject.activeInHierarchy&&DeskKit.Over(c.Rect)){StallGifts.Team=c.Team;StallGifts.Target=StallGifts.To.Team;kit.Click();Refresh(true);break;}
            }
        }
        void RefreshShop(bool force)
        {
            var teams=Teams;var goods=GiftCatalog();
            int chosen=shopMe?CabaretNetwork.Actor:picked;StallGifts.Player=chosen;
            if(teams.Length==0&&StallGifts.Target==StallGifts.To.Team)StallGifts.Target=StallGifts.To.All;
            if(StallGifts.Target==StallGifts.To.Team&&teams.All(t=>(int)t["id"]!=StallGifts.Team))StallGifts.Team=(int)teams[0]["id"];
            if(goods.All(g=>g.Kind!=giftKind)&&goods.Length>0){giftKind=goods[0].Kind;shopDepartment=DepartmentOf(giftKind);}
            for(int d=0;d<3;d++){int which=d;DeskKit.Show(shopTabs[d],giftTiles.Any(t=>t.Department==which));DeskKit.Colour(shopTabs[d],d==shopDepartment?DeskKit.Gold:DeskKit.Ink);}
            DeskKit.Say(shopHint,shopDepartment==2?L.T("Фейерверк ставят на улице: возьмите его в руку, дальше подскажет экран. Монеты не тратятся."):shopWords);
            foreach(var t in giftTiles)
            {
                DeskKit.Show(t.Rect,t.Department==shopDepartment);if(t.Department!=shopDepartment)continue;bool on=t.Kind==giftKind;
                if(!t.Icon.texture){var icon=GiftIcon(t.Kind);if(icon){t.Icon.texture=icon;t.Icon.color=Color.white;}else t.Icon.color=new Color(1,1,1,.06f);}
                DeskKit.Tint(t.Back,on?new Color(1f,.84f,.42f,.20f):DeskKit.Panel);DeskKit.Tint(t.Edge,on?DeskKit.Gold:Color.clear);DeskKit.Tint(t.Name,on?DeskKit.Gold:DeskKit.Ink);if(t.Kind>=Goods.First)DeskKit.Say(t.Name,Goods.Name(t.Kind)); /* (some bear the year) */
            }
            // Team chips (only while «Команде» is chosen), in the teams' colours.
            bool toTeams=StallGifts.Target==StallGifts.To.Team,toOne=StallGifts.Target==StallGifts.To.Player;
            float x=12+ShopW+10,w=W-12-x;string shape=string.Join(",",teams.Select(t=>(int)t["id"]));
            if(shape!=giftChipShape)
            {
                giftChipShape=shape;foreach(var c in giftChips)if(c.Rect)Destroy(c.Rect.gameObject);giftChips.Clear();float cw=(w-16-6)/2;
                for(int i=0;i<teams.Length&&i<8;i++)
                {
                    int id=(int)teams[i]["id"];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Gift team",roots[Section.Shop],x+8+(i%2)*(cw+6),Main+46+(i/2)*20,cw,17);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,17,DeskKit.PanelHi);c.Swatch=DeskKit.Box("Team colour",c.Rect,0,0,4,17,DeskKit.TeamColour(id));
                    c.Button=kit.Button(c.Rect,L.T("команда ")+id,()=>{StallGifts.Team=id;StallGifts.Target=StallGifts.To.Team;Refresh(true);},.44f);giftChips.Add(c);
                }
                Wire();
            }
            foreach(var c in giftChips)
            {
                DeskKit.Show(c.Rect,toTeams);if(!toTeams)continue;
                var t=teams.FirstOrDefault(z=>(int)z["id"]==c.Team);DeskKit.Relabel(c.Button,Short(TeamLabel(teams,c.Team),12)+" · "+(((JArray)t?["members"])?.Count??0));kit.Place(c.Button,8,8);
                DeskKit.Tint(c.Back,c.Team==StallGifts.Team?new Color(1f,.84f,.42f,.26f):DeskKit.PanelHi);DeskKit.Colour(c.Button,c.Team==StallGifts.Team?DeskKit.Gold:DeskKit.Ink);
            }
            var whom=StallGifts.Recipients(teams);
            string to=StallGifts.Target==StallGifts.To.All?L.T("все в зале — ")+whom.Length+L.T(" чел."):toOne?(whom.Length>0?Name(chosen):L.T("никто не выбран")):"";
            DeskKit.Say(shopWhom,to);DeskKit.Tint(shopWhom,toOne&&whom.Length>0?DeskKit.Gold:DeskKit.Ink);
            DeskKit.Show(shopPicked,toOne&&!shopMe);DeskKit.Show(toPeople,toOne&&!shopMe);
            DeskKit.Say(shopPicked,whom.Length>0?(FestiveShop.Older?L.T("выбран в «Людях» · свободных слотов: ")+StallGifts.FreeSlots(picked)+L.T(" из 3"):L.T("выбран в «Людях»")):L.T("выберите игрока в «Людях» — он появится здесь"));
            DeskKit.Colour(toAll,StallGifts.Target==StallGifts.To.All?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toTeam,toTeams?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toPlayer,toOne&&!shopMe?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(toMe,toOne&&shopMe?DeskKit.Gold:DeskKit.Ink);
            DeskKit.Enable(toTeam,teams.Length>0);
            DeskKit.Colour(giveOne,!StallGifts.Fill?DeskKit.Gold:DeskKit.Ink);DeskKit.Colour(giveFill,StallGifts.Fill?DeskKit.Gold:DeskKit.Ink);
            // How much room the recipients have: «3 слота — 30 · 2 — 5 · 1 — 4 · нет места — 5».
            var free=new int[4];foreach(int a in whom)free[Mathf.Clamp(StallGifts.FreeSlots(a),0,3)]++;
            string room=whom.Length==0?"—":string.Join(" · ",new[]{(3,L.T("все 3")),(2,"2"),(1,"1")}.Where(z=>free[z.Item1]>0).Select(z=>z.Item2+" — "+free[z.Item1]+L.T(" чел.")));
            if(whom.Length>0&&free[0]>0)room=(room.Length>0?room+" · ":"")+L.T("нет места — ")+free[0]+L.T(" чел.");
            int kind=giftKind;bool nowhere=whom.Length>0&&free[0]==whom.Length&&!FestiveShop.GiftFits(kind,0);
            // The newer goods go into the bag, past the slots; the rule of three out at once is the same.
            // One place for everything, and room in it for everybody: only how many may be out at once is worth a word.
            if(!FestiveShop.Older&&whom.Length>0)room=kind==Classic.Sparkler?L.T("место есть у всех"):Classic.IsDrink(kind)?L.T("место есть у всех · на руках в зале сразу до двух"):L.T("место есть у всех · на руках в зале сразу до трёх");
            DeskKit.Say(shopRoom,room);DeskKit.Tint(shopRoom,nowhere?Misfit:DeskKit.Ink);
            string what=StallGifts.Preview(kind,teams,id=>TeamLabel(teams,id));
            bool can=whom.Length>0&&goods.Length>0&&!nowhere;
            DeskKit.Say(shopPreview,whom.Length==0?(toOne?L.T("Сначала выберите игрока"):L.T("Некому выдать: в команде сейчас никого нет")):nowhere?L.T("Некуда класть: у всех заняты все 3 слота"):char.ToUpper(what[0])+what.Substring(1));
            DeskKit.Tint(shopPreview,can?DeskKit.Gold:Misfit);
            string key="gift"+kind+"|"+StallGifts.Target+"|"+StallGifts.Team+"|"+chosen+"|"+StallGifts.Fill;
            DeskKit.Relabel(give,Sure(key,L.T("Выдать")));DeskKit.Enable(give,can);
            DeskKit.Rebind(give,()=>Confirmed(key,what,()=>StallGifts.Give(kind)));
            DeskKit.Say(shopNote,GiftNote()??"");
            bool bar=BarWorld.Supported,self=BarWorld.SelfService;DeskKit.Show(barLine,bar);DeskKit.Show(barSwitch,bar);DeskKit.Say(barLine,L.T("Самообслуживание в баре"));DeskKit.Tint(barLine,self?DeskKit.Go:DeskKit.Dim);DeskKit.Relabel(barSwitch,self?L.T("Запретить"):L.T("Разрешить"));kit.Place(barSwitch,14+ShopW-CabaretPauseMenu.Fit(barSwitch,kit.Type)*.44f-2,Main+4);
        }
    }
}
