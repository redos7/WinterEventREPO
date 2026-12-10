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
        DeskField peopleSearch;DeskRows peopleRows;readonly MenuButton[] whoButtons=new MenuButton[4];
        TextMeshProUGUI pickName,pickLine,pickHint;readonly List<Chip> assignChips=new List<Chip>();string assignShape;
        MenuButton pickHome,pickRemove,gather;DeskFader pickGain;RectTransform pickPanel;
        const float PeopleW=420;
        void BuildPeople(RectTransform root)
        {
            peopleSearch=new DeskField(kit,root,"Player search","Найти по имени — просто начните печатать",12,Main,190,18,40,s=>{peopleFilter=s;peopleRows.From=0;Refresh(true);});peopleSearch.Set(peopleFilter);
            string[] words={"Все","Без команды","В комнатах","Не в зале"};float x=212;
            for(int i=0;i<4;i++){var w=(Who)i;whoButtons[i]=kit.Button(root,words[i],()=>{who=w;peopleRows.From=0;Refresh(true);},.46f);x+=kit.Place(whoButtons[i],x,Main+9)+10;}
            peopleRows=new DeskRows(kit,root,"Players",12,Main+24,PeopleW,13,19,11,.46f,150){Empty="Никого",Changed=Wire};
            peopleRows.BeginDrag=(o,label)=>BeginDrag(o,label);
            // The one picked: where they are, their team (a chip each: one press puts them in), their voice, the hall.
            float px=12+PeopleW+10,pw=W-12-px;
            pickPanel=DeskKit.Box("Pick panel",root,px,Main,pw,Foot-Main-6,DeskKit.Panel).rectTransform;
            pickName=kit.Text("Pick name",root,px+8,Main+12,pw-16,14,14,DeskKit.Ink);
            pickLine=kit.Text("Pick line",root,px+8,Main+28,pw-16,10,10,DeskKit.Dim);
            kit.Text("Team caption",root,px+8,Main+46,pw-16,10,9,DeskKit.Dim).text="КОМАНДА — нажмите или перетащите строку";
            pickHint=kit.Text("Pick hint",root,px+8,Main+132,pw-16,10,9,DeskKit.Dim);
            pickGain=new DeskFader(kit,root,"Voice gain","Голос",px+8,Main+148,pw-16,14,44,20,()=>Gain(picked)/100f,f=>{if(picked!=0)Do(new JObject{{"do","gain"},{"actor",picked},{"gain",Mathf.RoundToInt(f*100)}});},f=>{int g=Mathf.RoundToInt(f*100);return g==0?"заглушён":g==100?"как есть":"всем "+g+"%";});
            pickGain.Live=()=>picked!=0&&Players.Any(p=>(int)p["actor"]==picked)&&picked!=CabaretNetwork.Actor;
            pickHome=kit.Button(root,"В зал",()=>{if(picked!=0)Do(new JObject{{"do","home"},{"actor",picked}});},.5f);
            pickRemove=kit.Button(root,"Выгнать",()=>{int a=picked;Confirmed("remove"+a,"выгнать "+Name(a)+" с сервера (может зайти снова)",()=>Do(new JObject{{"do","remove"},{"actor",a}}));},.5f);
            kit.Place(pickHome,px+8,Main+176);kit.Place(pickRemove,px+pw-60,Main+176);
            DeskKit.Box("Split",root,px+8,Main+196,pw-16,1,DeskKit.Line);
            kit.Text("All caption",root,px+8,Main+208,pw-16,10,9,DeskKit.Dim).text="ВСЕ СРАЗУ";
            gather=kit.Button(root,"Собрать всех в зал",()=>Confirmed("gather","вернуть в зал всех, кто бродит вне зала и не в комнате квеста",()=>Do(new JObject{{"do","gather"}})),.5f);
            kit.Place(gather,px+8,Main+226);
        }
        static int Gain(int actor)=>(int?)StageRoles.Player(actor)?["gain"]??100;
        void FramePeople()
        {
            peopleSearch.Frame();peopleRows.Frame();pickGain.Frame();
            // The first letter typed anywhere on the section starts the search (digits stay the section keys).
            if(DeskField.Typing==null&&SemiFunc.NoTextInputsActive())
            {
                string typed=Input.inputString;
                if(!string.IsNullOrEmpty(typed)&&char.IsLetter(typed[0])){peopleSearch.Focus(true);peopleSearch.Set(peopleSearch.Value+typed.Where(char.IsLetter).Aggregate("",(s,c)=>s+c));peopleFilter=peopleSearch.Value;peopleRows.From=0;Refresh(true);}
            }
            var over=DropOver;
            foreach(var c in assignChips)if(c.Rect)DeskKit.Tint(c.Back,c.Rect==over?new Color(1f,.84f,.42f,.30f):c.Team==TeamOf(Teams,picked)&&picked!=0?new Color(1f,.84f,.42f,.18f):DeskKit.PanelHi);
        }
        sealed class PlayerDrag{internal int Actor;}
        void RefreshPeople(bool force)
        {
            var teams=Teams;var players=Players;var quest=NativeCabaretClient.Quest;
            for(int i=0;i<4;i++)DeskKit.Colour(whoButtons[i],(int)who==i?DeskKit.Gold:new Color(.7f,.76f,.82f));
            int Rank(JObject p){string k=(string)p["role"]?["kind"]??"guest";return k=="host"?0:k=="operator"?1:k=="dj"?2:3;}
            bool InRoom(JObject p)=>RoomTitle(p["wing"])!=null;
            // «Не в зале»: on foot outside the hall and not playing a room (the ones «Собрать всех» brings back).
            bool Away(JObject p){var at=p["position"] as JArray;return !InRoom(p)&&at!=null&&at.Count>=3&&!InHall((float)at[0],(float)at[2]);}
            var shown=players.Where(p=>Matches(Name((int)p["actor"]),peopleFilter))
                .Where(p=>who==Who.All||who==Who.Loose&&((string)p["role"]?["kind"]??"guest")=="guest"&&TeamOf(teams,(int)p["actor"])==0||who==Who.Rooms&&InRoom(p)||who==Who.Away&&Away(p))
                .OrderBy(Rank).ThenBy(p=>{int t=TeamOf(teams,(int)p["actor"]);return t==0?99:t;}).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase).ToArray();
            var items=new List<DeskRows.Item>();
            foreach(var p in shown)
            {
                int actor=(int)p["actor"];string role=(string)p["role"]?["kind"]??"guest";int current=TeamOf(teams,actor);
                string tag=role=="guest"?(current==0?"без команды":TeamLabel(teams,current)):role=="host"?"ведущий":role=="operator"?"оператор":"диджей";
                string room=RoomTitle(p["wing"]);if(room!=null)tag+=" · «"+Short(room,14)+"»";else if(Away(p))tag+=" · вне зала";
                int a=actor;
                items.Add(new DeskRows.Item{Key=actor.ToString(),Text=Name(actor),Tag=tag,Colour=role=="guest"?(Color?)null:DeskKit.Gold,Selected=actor==picked,Select=()=>{picked=a;Refresh(true);},Drag=role=="guest"?new PlayerDrag{Actor=a}:null,
                    Buttons=new (string,UnityAction)[]{("В зал",()=>Do(new JObject{{"do","home"},{"actor",a}}))}});
            }
            peopleRows.Empty=peopleFilter.Length>0?"Никого с именем «"+peopleFilter+"»":who==Who.Loose?"Все гости в командах":who==Who.Rooms?"Никто не играет комнату":who==Who.Away?"Все в зале":"Никого";
            peopleRows.Set(items);
            // The team chips of the picked one (and the drop targets for a dragged row): «без команды» and every team.
            string shape=string.Join(",",teams.Select(t=>(int)t["id"]));
            float px=12+PeopleW+10,pw=W-12-px;
            if(shape!=assignShape)
            {
                assignShape=shape;foreach(var c in assignChips)if(c.Rect)Destroy(c.Rect.gameObject);assignChips.Clear();targets.RemoveAll(t=>t.rect==null||t.rect.name=="Assign chip");
                float cw=(pw-16-2*5)/3;var ids=new List<int>{0};ids.AddRange(teams.Select(t=>(int)t["id"]).Take(8));
                for(int i=0;i<ids.Count;i++)
                {
                    int id=ids[i];var c=new Chip{Team=id};c.Rect=DeskKit.Node("Assign chip",roots[Section.People],px+8+(i%3)*(cw+5),Main+56+(i/3)*22,cw,19);
                    c.Back=DeskKit.Box("Chip",c.Rect,0,0,cw,19,DeskKit.PanelHi);
                    c.Button=kit.Button(c.Rect,id==0?"без команды":"команда "+id,()=>{if(picked!=0)Do(new JObject{{"do","assign"},{"actor",picked},{"team",id}});},.46f);
                    Target(c.Rect,o=>o is PlayerDrag,o=>{var d=(PlayerDrag)o;picked=d.Actor;Do(new JObject{{"do","assign"},{"actor",d.Actor},{"team",id}});});
                    assignChips.Add(c);
                }
                Wire();
            }
            foreach(var c in assignChips){DeskKit.Relabel(c.Button,c.Team==0?"без команды":Short(TeamLabel(teams,c.Team),12));kit.Place(c.Button,5,9.5f);}
            var me=players.FirstOrDefault(p=>(int)p["actor"]==picked);if(me==null)picked=0;
            if(me!=null)
            {
                string role=(string)me["role"]?["kind"]??"guest";int current=TeamOf(teams,picked);string room=RoomTitle(me["wing"]);
                DeskKit.Say(pickName,Name(picked));
                DeskKit.Say(pickLine,(role=="guest"?(current==0?"без команды":TeamLabel(teams,current)):NativeRosterRow.RoleName(role))+" · "+(room!=null?"в «"+room+"»":"в усадьбе")+(Gain(picked)<100?" · голос "+Gain(picked)+"%":""));
                DeskKit.Say(pickHint,role!="guest"?"У ролей нет команды: роль даёт хозяин сервера":teams.Length==0?"Команд пока нет — раздайте гостей в «Вечере»":"");
                foreach(var c in assignChips)DeskKit.Colour(c.Button,c.Team==current?DeskKit.Gold:new Color(.7f,.76f,.82f));
            }
            else
            {
                DeskKit.Say(pickName,"Никто не выбран");DeskKit.Say(pickLine,"нажмите строку в списке");
                DeskKit.Say(pickHint,teams.Length>0?"или тяните строку на команду":"Команд пока нет — раздайте гостей в «Вечере»");
                foreach(var c in assignChips)DeskKit.Colour(c.Button,new Color(.7f,.76f,.82f));
            }
            pickGain.Visible(me!=null&&picked!=CabaretNetwork.Actor);DeskKit.Enable(pickHome,me!=null);DeskKit.Enable(pickRemove,me!=null&&picked!=CabaretNetwork.Actor);
            DeskKit.Relabel(pickRemove,Sure("remove"+picked,"Выгнать"));kit.Place(pickRemove,px+pw-8-CabaretPauseMenu.Fit(pickRemove,kit.Type)*.5f,Main+176);
            DeskKit.Relabel(gather,Sure("gather","Собрать всех в зал"));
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
