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
        // ======== «Люди»: everybody in the hall, found by typing; the one picked is put in a team with one press
        enum Who{All,Loose,Rooms,Away}
        static Who who=Who.All;static string peopleFilter="";static int picked;
        DeskField peopleSearch;DeskRows peopleRows,rosterRows,mateRows;TextMeshProUGUI mateCaption;RectTransform pickRoot;TextMeshProUGUI rosterCaption;MenuButton pickClose;bool seekPicked;readonly MenuButton[] whoButtons=new MenuButton[4];
        TextMeshProUGUI pickName,pickLine,pickHint;readonly List<Chip> assignChips=new List<Chip>();string assignShape;
        MenuButton pickHome,pickGift,pickRemove,gather;DeskFader pickGain;RectTransform pickPanel;
        // (2.34.29) «Пускать на сцену»: the picked guest's pass to the stage (HostHall.Pass), on the line under the name.
        MenuButton pickPass;Image pickPassLamp,pickPassBack;
        const float PeopleW=420;
        void BuildPeople(RectTransform root)
        {
            peopleSearch=new DeskField(kit,root,"Player search",L.T("Найти по имени — просто начните печатать"),12,Main,190,18,40,s=>{peopleFilter=s;peopleRows.From=0;Refresh(true);});peopleSearch.Set(peopleFilter);
            string[] words={L.T("Все"),L.T("Без команды"),L.T("В комнатах"),L.T("Не в зале")};float x=212;
            for(int i=0;i<4;i++){var w=(Who)i;whoButtons[i]=kit.Button(root,words[i],()=>{who=w;peopleRows.From=0;Refresh(true);},.46f);x+=kit.Place(whoButtons[i],x,Main+9)+10;}
            // Nobody picked: everybody at once, a dense grid (team colour, where they are, the role); a press picks one.
            rosterCaption=kit.Text("Roster caption",root,14,Main+30,W-28,11,10.5f,DeskKit.Dim);
            rosterRows=new DeskRows(kit,root,"Roster",12,Main+38,W-24,10,17.5f,11,.46f,118,3){Empty=L.T("Никого"),Changed=Wire};
            rosterRows.BeginDrag=(o,label)=>BeginDrag(o,label);
            // Somebody picked: the list beside the picked one's panel.
            pickRoot=DeskKit.Node("Pick",root,0,0,W,H);
            peopleRows=new DeskRows(kit,pickRoot,"Players",12,Main+24,PeopleW,6,19,11,.46f,150){Empty=L.T("Никого"),Changed=Wire};
            // Under the list: the picked one's team (or everybody without a team), a press picks another.
            mateCaption=kit.Text("Mates caption",pickRoot,14,Main+156,PeopleW,11,10.5f,DeskKit.Dim);
            mateRows=new DeskRows(kit,pickRoot,"Teammates",12,Main+164,PeopleW,3,17.5f,10.5f,.46f,60,2){Empty="",Changed=Wire};
            mateRows.BeginDrag=(o,label)=>BeginDrag(o,label);
            peopleRows.BeginDrag=(o,label)=>BeginDrag(o,label);
            BuildHall(root);
            root=pickRoot;
            // The one picked: where they are, their team (a chip each: one press puts them in), their voice, the hall.
            float px=12+PeopleW+10,pw=W-12-px;
            pickPanel=DeskKit.Box("Pick panel",root,px,Main,pw,HallY-Main-6,DeskKit.Panel).rectTransform;
            pickName=kit.Text("Pick name",root,px+8,Main+12,pw-70,15,15,DeskKit.Ink);pickName.fontStyle=FontStyles.Bold;
            pickClose=kit.Button(root,L.T("Весь зал"),()=>{picked=0;Refresh(true);},.46f);kit.Place(pickClose,px+pw-8-CabaretPauseMenu.Fit(pickClose,kit.Type)*.46f,Main+12);
            pickLine=kit.Text("Pick line",root,px+8,Main+29,pw-16,11,11,DeskKit.Dim);
            pickPass=kit.Button(root,L.T("Пускать на сцену"),()=>{if(picked==0)return;int a=picked;bool has=HostHall.Passed(a);if(has&&HostHall.HeldByPass(a))Confirmed("passof"+a,L.T("забрать пропуск: ")+Name(a)+L.T(" сейчас на закрытой сцене и сразу окажется в зале"),()=>HostHall.Pass(a,false));else HostHall.Pass(a,Wanted.Not("pass "+a,has));},.42f);
            pickPassBack=DeskKit.Box("Pass toggle",root,0,Main+29-8,10,16,DeskKit.PanelHi);pickPassBack.transform.SetSiblingIndex(pickPass.transform.GetSiblingIndex());
            pickPassLamp=DeskKit.Box("Pass lamp",root,0,Main+29-4,8,8,DeskKit.Dim);
            pickTeamCaption=kit.Text("Team caption",root,px+8,Main+46,pw-16,11,10,DeskKit.Dim);pickTeamCaption.text=L.T("КОМАНДА — нажмите или перетащите строку");
            pickHint=kit.Text("Pick hint",root,px+8,Main+130,pw-16,11,10,DeskKit.Dim);
            BuildCoins(root,px,pw);BuildTitle(root);
            pickGain=new DeskFader(kit,root,"Voice gain",L.T("Голос"),px+8,Main+150,pw-16,12,44,20,()=>Gain(picked)/100f,f=>{if(picked!=0)Do(new JObject{{"do","gain"},{"actor",picked},{"gain",Mathf.RoundToInt(f*100)}});},f=>{int g=Mathf.RoundToInt(f*100);return g==0?L.T("заглушён"):g==100?"100%":g+"%";},null,70);
            pickGain.Live=()=>picked!=0&&Players.Any(p=>(int)p["actor"]==picked)&&picked!=CabaretNetwork.Actor;
            pickHome=kit.Button(root,L.T("В зал"),()=>{if(picked!=0)Do(new JObject{{"do","home"},{"actor",picked}});},.5f);
            pickRemove=kit.Button(root,L.T("Выгнать"),()=>{int a=picked;Confirmed("remove"+a,L.T("выгнать ")+Name(a)+(NativeCabaretClient.Implements("kick")?L.T(" с сервера (вернуться сможет через 5 минут)"):L.T(" с сервера (может зайти снова)")),()=>Do(new JObject{{"do","remove"},{"actor",a}}));},.5f);
            // «Подарить…»: the «Лавка» with this player as the one to give to (2.25 gifts).
            pickGift=kit.Button(root,L.T("Подарить…"),()=>{if(picked==0)return;shopMe=false;StallGifts.Target=StallGifts.To.Player;StallGifts.Player=picked;Show(Section.Shop);},.5f);
            kit.Place(pickHome,px+8,Main+176);kit.Place(pickGift,px+8+CabaretPauseMenu.Fit(pickHome,kit.Type)*.5f+18,Main+176);kit.Place(pickRemove,px+pw-60,Main+176);
            BuildJail(root);
            DeskKit.Box("Split",root,px+8,Main+190,pw-16,1,DeskKit.Line);
            kit.Text("All caption",root,px+8,Main+202,pw-16,11,10,DeskKit.Dim).text=L.T("ВСЕ СРАЗУ");
            gather=kit.Button(root,L.T("Собрать всех в зал"),()=>Confirmed("gather",L.T("вернуть в зал всех, кто бродит вне зала и не в комнате квеста"),()=>Do(new JObject{{"do","gather"}})),.5f);
            kit.Place(gather,px+pw-8-CabaretPauseMenu.Fit(gather,kit.Type)*.5f,Main+202);
        }
        static int Gain(int actor)=>(int?)StageRoles.Player(actor)?["gain"]??100;
        void FramePeople()
        {
            peopleSearch.Frame();peopleRows.Frame();rosterRows.Frame();mateRows.Frame();pickGain.Frame();FrameJail();FrameCoins();FrameTitle();
            // The first letter typed anywhere on the section starts the search (digits stay the section keys).
            if(DeskField.Typing==null&&SemiFunc.NoTextInputsActive())
            {
                string typed=Input.inputString;
                if(!RoleDesk.Held&&!string.IsNullOrEmpty(typed)&&char.IsLetter(typed[0])){peopleSearch.Focus(true);peopleSearch.Set(peopleSearch.Value+typed.Where(char.IsLetter).Aggregate("",(s,c)=>s+c));peopleFilter=peopleSearch.Value;peopleRows.From=0;Refresh(true);}
            }
            var over=DropOver;
            foreach(var c in assignChips)if(c.Rect)DeskKit.Tint(c.Back,c.Rect==over?new Color(1f,.84f,.42f,.30f):c.Team==TeamOf(Teams,picked)&&picked!=0?new Color(1f,.84f,.42f,.18f):DeskKit.PanelHi);
        }
        sealed class PlayerDrag{internal int Actor;}
        void RefreshPeople(bool force)
        {
            var teams=Teams;var players=Players;var quest=NativeCabaretClient.Quest;
            for(int i=0;i<4;i++)DeskKit.Colour(whoButtons[i],(int)who==i?DeskKit.Gold:new Color(.7f,.76f,.82f));
            int Rank(JObject p){string k=(string)p["role"]?["kind"]??"guest";return k=="host"?0:k=="operator"?1:k=="dj"?2:k=="jury"?3:k=="bartender"?4:5;}
            bool InRoom(JObject p)=>RoomTitle(p["wing"])!=null;
            // «Не в зале»: on foot outside the hall and not playing a room (the ones «Собрать всех» brings back).
            bool Away(JObject p){var at=p["position"] as JArray;return !InRoom(p)&&at!=null&&at.Count>=3&&!InHall((float)at[0],(float)at[2]);}
            var shown=players.Where(p=>Matches(Name((int)p["actor"]),peopleFilter))
                .Where(p=>who==Who.All||who==Who.Loose&&PlayerList.Plays(PlayerList.Role(p))&&TeamOf(teams,(int)p["actor"])==0||who==Who.Rooms&&InRoom(p)||who==Who.Away&&Away(p))
                .OrderBy(Rank).ThenBy(p=>{int t=TeamOf(teams,(int)p["actor"]);return t==0?99:t;}).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase).ToArray();
            var items=new List<DeskRows.Item>();
            foreach(var p in shown)
            {
                int actor=(int)p["actor"];string role=(string)p["role"]?["kind"]??"guest";int current=TeamOf(teams,actor);
                bool plays=PlayerList.Plays(role);string tag=plays?(role=="jury"?L.T("жюри")+" · ":role=="bartender"?L.T("бармен")+" · ":"")+(current==0?L.T("без команды"):TeamLabel(teams,current)):role=="host"?L.T("ведущий"):role=="operator"?L.T("оператор"):L.T("диджей");
                string room=RoomTitle(p["wing"]);if(room!=null)tag+=" · "+L.Open+Short(room,14)+L.Close;else if(Away(p))tag+=L.T(" · вне зала");
                int a=actor;
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=Name(actor),Tag=tag,Swatch=plays?DeskKit.TeamColour(current):DeskKit.Gold,Colour=role=="guest"?(Color?)null:plays?PlayerList.RoleColour(role):DeskKit.Gold,Selected=actor==picked,Title=Titles.Of(actor),Select=()=>{picked=a;Refresh(true);},Drag=plays?new PlayerDrag{Actor=a}:null,
                    Buttons=new (string,UnityAction)[]{(L.T("В зал"),()=>Do(new JObject{{"do","home"},{"actor",a}}))}});
            }
            var roster=new List<DeskRows.Item>();
            foreach(var p in shown)
            {
                int actor=(int)p["actor"];string role=(string)p["role"]?["kind"]??"guest";int current=TeamOf(teams,actor);int a=actor;
                string place=(string)teams.FirstOrDefault(t=>(int)t["id"]==current)?["place"];string room=RoomTitle(p["wing"]);
                string where=room!=null?L.Open+Short(room,9)+L.Close:place=="train"?L.T("поезд"):Away(p)?L.T("вне зала"):L.T("зал");
                bool plays=PlayerList.Plays(role);string tag=!plays?(role=="host"?L.T("ВЕДУЩИЙ"):role=="operator"?L.T("ОПЕРАТОР"):L.T("ДИДЖЕЙ")):(role=="jury"?L.T("ЖЮРИ")+" · ":role=="bartender"?L.T("БАРМЕН")+" · ":"")+(current==0?L.T("без команды"):Short(TeamLabel(teams,current),10))+" · "+where;
                // (2.30) The evening's points beside the place (the same number as «Очки» and the pause list).
                if(PlayerList.Points(actor) is int pts&&(plays||pts>0))tag+=" · "+pts;
                roster.Add(new DeskRows.Item{Key=actor.ToString(),Text=Name(actor),Title=Titles.Of(actor),Tag=tag,Swatch=plays?DeskKit.TeamColour(current):DeskKit.Gold,Colour=role=="guest"?(Color?)null:plays?PlayerList.RoleColour(role):DeskKit.Gold,
                    Select=()=>{picked=a;seekPicked=true;Refresh(true);PadMenu.Want(PadStart);},Drag=plays?new PlayerDrag{Actor=a}:null});
            }
            rosterRows.Empty=peopleFilter.Length>0?L.T("Никого с именем «")+peopleFilter+L.Close:who==Who.Loose?L.T("Все гости в командах"):who==Who.Rooms?L.T("Никто не играет комнату"):who==Who.Away?L.T("Все в зале"):L.T("Никого");
            rosterRows.Set(roster);
            int loose=players.Count(p=>PlayerList.Plays(PlayerList.Role(p))&&TeamOf(teams,(int)p["actor"])==0);
            DeskKit.Say(rosterCaption,L.T("ВСЕ ИГРОКИ · ")+shown.Length+(shown.Length!=players.Length?L.T(" из ")+players.Length:"")+(teams.Length>0?L.T(" · без команды ")+loose:"")+L.T(" · полоска — цвет команды · нажмите имя, чтобы выбрать"));
            peopleRows.Empty=peopleFilter.Length>0?L.T("Никого с именем «")+peopleFilter+L.Close:who==Who.Loose?L.T("Все гости в командах"):who==Who.Rooms?L.T("Никто не играет комнату"):who==Who.Away?L.T("Все в зале"):L.T("Никого");
            if(seekPicked){seekPicked=false;int at=items.FindIndex(i=>i.Key==picked.ToString());if(at>=0)peopleRows.From=Math.Max(0,at-5);}
            peopleRows.Set(items);
            // The team chips of the picked one (and the drop targets for a dragged row): «без команды» and every team.
            string shape=string.Join(",",teams.Select(t=>(int)t["id"]));
            float px=12+PeopleW+10,pw=W-12-px;
            if(shape!=assignShape)
            {
                // (2.34.34) The game's button is only ready where it is shown: teams dealt after a first look at this page had
                // their chips made under the hidden panel, and the page threw on every rewrite. (Hidden again below.)
                DeskKit.Show(pickRoot,true);
                assignShape=shape;foreach(var c in assignChips)if(c.Rect)Destroy(c.Rect.gameObject);assignChips.Clear();targets.RemoveAll(t=>t.rect==null||t.rect.name=="Assign chip");
                float cw=(pw-16-2*5)/3;var ids=new List<int>{0};ids.AddRange(teams.Select(t=>(int)t["id"]).Take(8));
                for(int i=0;i<ids.Count;i++)
                {
                    int id=ids[i];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Assign chip",pickRoot,px+8+(i%3)*(cw+5),Main+56+(i/3)*22,cw,19);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,19,DeskKit.PanelHi);c.Swatch=DeskKit.Box("Team colour",c.Rect,0,0,4,19,DeskKit.TeamColour(id));
                    c.Button=kit.Button(c.Rect,id==0?L.T("без команды"):L.T("команда ")+id,()=>{if(picked!=0)Do(new JObject{{"do","assign"},{"actor",picked},{"team",id}});},.46f);
                    Target(c.Rect,o=>o is PlayerDrag,o=>{var d=(PlayerDrag)o;picked=d.Actor;Do(new JObject{{"do","assign"},{"actor",d.Actor},{"team",id}});});
                    assignChips.Add(c);
                }
                Wire();
            }
            // A team in a room takes nobody (the world says «team_is_playing»): its chip says so.
            foreach(var c in assignChips){string place=(string)teams.FirstOrDefault(t=>(int)t["id"]==c.Team)?["place"];bool away=c.Team!=0&&place!=null&&place!="hall"&&place!="train";
                DeskKit.Relabel(c.Button,c.Team==0?L.T("без команды"):Short(TeamLabel(teams,c.Team),away?9:12)+(away?L.T(" · игра"):""));kit.Place(c.Button,8,9.5f);}
            var me=players.FirstOrDefault(p=>(int)p["actor"]==picked);if(me==null)picked=0;
            if(me!=null)
            {
                string role=PlayerList.Role(me);bool plays=PlayerList.Plays(role);int current=TeamOf(teams,picked);string room=RoomTitle(me["wing"]);
                DeskKit.Say(pickName,Name(picked));TitleTag.Set(pickName,Titles.Of(picked),.74f);
                DeskKit.Say(pickLine,(role=="guest"?"":NativeRosterRow.RoleName(role)+(plays?" · ":""))+(!plays?"":current==0?L.T("без команды"):TeamLabel(teams,current))+" · "+(Prison.Sentence(picked,out _,out _)?L.T("в тюрьме"):room!=null?L.T("в «")+room+L.Close:L.T("в усадьбе"))+(Gain(picked)<100?L.T(" · голос ")+Gain(picked)+"%":""));
                DeskKit.Say(pickHint,!plays?L.T("У ролей нет команды: роль даёт хозяин сервера"):teams.Length==0?L.T("Команд пока нет — раздайте гостей в «Комнатах»"):"");
                foreach(var c in assignChips){string place=(string)teams.FirstOrDefault(t=>(int)t["id"]==c.Team)?["place"];bool away=c.Team!=0&&place!=null&&place!="hall"&&place!="train";
                    DeskKit.Colour(c.Button,c.Team==current?DeskKit.Gold:away?new Color(.45f,.48f,.52f):new Color(.7f,.76f,.82f));}
                var mates=players.Where(p=>(int)p["actor"]!=picked&&PlayerList.Plays(PlayerList.Role(p))&&TeamOf(teams,(int)p["actor"])==current).OrderBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase).ToArray();
                DeskKit.Say(mateCaption,!plays?"":(current==0?L.T("ТОЖЕ БЕЗ КОМАНДЫ"):L.T("В ")+TeamLabel(teams,current).ToUpper())+" · "+mates.Length+(mates.Length>12?L.T(" (колесо)"):""));
                mateRows.Set(!plays?new List<DeskRows.Item>():mates.Select(p=>{int a=(int)p["actor"];string room=RoomTitle(p["wing"]);return new DeskRows.Item{Key=a.ToString(),Text=Name(a),Title=Titles.Of(a),Tag=room!=null?"«"+Short(room,8)+"»":"",Swatch=DeskKit.TeamColour(current),Select=()=>{picked=a;seekPicked=true;Refresh(true);},Drag=new PlayerDrag{Actor=a}};}).ToList());
            }
            else
            {
                DeskKit.Say(pickName,L.T("Никто не выбран"));TitleTag.Set(pickName,null);DeskKit.Say(pickLine,L.T("нажмите строку в списке"));
                DeskKit.Say(pickHint,teams.Length>0?L.T("или тяните строку на команду"):L.T("Команд пока нет — раздайте гостей в «Комнатах»"));
                foreach(var c in assignChips)DeskKit.Colour(c.Button,new Color(.7f,.76f,.82f));
            }
            RefreshCoins(me);
            bool shared=RefreshTitle(me);DeskKit.Show(mateCaption,!shared);DeskKit.Show(mateRows.Area,!shared||!titleTab);
            // The pass toggle: a guest (or the operator) picked, a world that has passes, my desk a host's.
            {
                string kind=(string)me?["role"]?["kind"]??"guest";
                bool on=me!=null&&host&&HostHall.PassesSupported&&picked!=CabaretNetwork.Actor&&(PlayerList.Plays(kind)||kind=="operator");
                DeskKit.Enable(pickPass,on);DeskKit.Show(pickPassBack,on);DeskKit.Show(pickPassLamp,on);
                float lineW=pw-16;
                if(on)
                {
                    bool has=HostHall.Passed(picked);DeskKit.Relabel(pickPass,Sure("passof"+picked,L.T("Пускать на сцену")));
                    DeskKit.Colour(pickPass,has?DeskKit.Gold:new Color(.7f,.76f,.82f));
                    float bw=CabaretPauseMenu.Fit(pickPass,kit.Type)*.42f,bx=px+pw-8-6-bw;kit.Place(pickPass,bx,Main+29);
                    DeskKit.Put(pickPassBack.rectTransform,bx-20,Main+29-8,bw+26,16);DeskKit.Tint(pickPassBack,has?new Color(1f,.84f,.42f,.26f):DeskKit.PanelHi);
                    DeskKit.Put(pickPassLamp.rectTransform,bx-14,Main+29-4,8,8);DeskKit.Tint(pickPassLamp,has?DeskKit.Go:new Color(.35f,.38f,.42f));
                    lineW=bx-20-6-(px+8);
                }
                DeskKit.Put(pickLine.rectTransform,px+8,Main+29-11/2f-6,lineW,23);
            }
            bool grid=me==null;DeskKit.Show(pickRoot,!grid);DeskKit.Show(rosterRows.Area,grid);DeskKit.Show(rosterCaption,grid);
            pickGain.Visible(me!=null&&picked!=CabaretNetwork.Actor);DeskKit.Enable(pickHome,me!=null);DeskKit.Show(pickGift,me!=null&&host&&ShopSupported);DeskKit.Enable(pickRemove,me!=null&&picked!=CabaretNetwork.Actor);
            DeskKit.Relabel(pickRemove,Sure("remove"+picked,L.T("Выгнать")));kit.Place(pickRemove,px+pw-8-CabaretPauseMenu.Fit(pickRemove,kit.Type)*.5f,Main+176);
            RefreshJail(me,px,pw);
            DeskKit.Relabel(gather,Sure("gather",L.T("Собрать всех в зал")));
            // «Собрать всех»: in the picked one's panel, or at the right of the search line over the grid.
            var home=grid?roots[Section.People]:pickRoot;if(gather.transform.parent!=home){gather.transform.SetParent(home,false);Wire();}
            if(grid)kit.Place(gather,W-12-CabaretPauseMenu.Fit(gather,kit.Type)*.5f,Main+9);else kit.Place(gather,px+pw-8-CabaretPauseMenu.Fit(gather,kit.Type)*.5f,Main+202);
            RefreshHall();
        }
        /// The hall's floor, roughly (the venue's main room around the origin): a guest outside it is «не в зале».
        /// (The world's own test for «Собрать всех»: within 7.5 m of the map's origin across and along.)
        static bool InHall(float x,float z)
        {
            var o=NativeCabaretClient.World?["map"]?["origin"] as JArray;float ox=o!=null&&o.Count>=3?(float)o[0]:0,oz=o!=null&&o.Count>=3?(float)o[2]:0;
            return Mathf.Abs(x-ox)<=7.5f&&Mathf.Abs(z-oz)<=7.5f;
        }
    }
}
