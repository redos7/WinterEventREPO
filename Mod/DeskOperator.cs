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
        // ======== the operator: a big ON AIR state, who the camera follows, flight and visibility along the top;
        // the rooms in play and the people under it, found by typing
        TextMeshProUGUI airState,airLine,followLine,flightLine;MenuButton air,release,fly,hideMe;DeskField cameraSearch;DeskRows cameraRows;Image airBack;
        static string cameraFilter="";
        void BuildOperatorBar()
        {
            airBack=DeskKit.Box("Air",layer,12,Top,250,Bar,DeskKit.Panel);
            airState=kit.Text("Air state",layer,22,Top+16,150,18,19,DeskKit.Dim);airState.font=page.menuHeader.font;
            airLine=kit.Text("Air line",layer,22,Top+37,236,10,9.5f,DeskKit.Dim);
            air=kit.Button(layer,L.T("В эфир"),()=>StageRoles.Flip("broadcast"),.56f);
            DeskKit.Box("Follow",layer,270,Top,230,Bar,DeskKit.Panel);
            kit.Text("Caption",layer,280,Top+9,200,9,8,DeskKit.Dim).text=L.T("КАМЕРА");
            followLine=kit.Text("Follow",layer,280,Top+25,210,13,12,DeskKit.Ink);
            release=kit.Button(layer,L.T("Отпустить"),()=>Role("role_follow",0),.5f);
            DeskKit.Box("Flight",layer,508,Top,W-12-508,Bar,DeskKit.Panel);
            kit.Text("Caption",layer,518,Top+9,160,9,8,DeskKit.Dim).text=L.T("ОПЕРАТОР");
            flightLine=kit.Text("Flight line",layer,518,Top+39,165,10,9,DeskKit.Dim);
            fly=kit.Button(layer,L.T("Взлететь"),()=>StageRoles.Flip("flight"),.5f);hideMe=kit.Button(layer,L.T("Скрыться"),()=>StageRoles.Flip("primary"),.5f);
        }
        void FrameOperatorBar(){}
        void RefreshOperatorBar()
        {
            var world=NativeCabaretClient.World;int me=CabaretNetwork.Actor;var mine=StageRoles.Mine;int shown=(int?)world?["stage_roles"]?["broadcast"]??0;
            int following=(int?)mine?["role"]?["follow"]??0;bool flying=(bool?)mine?["role"]?["flying"]==true,hidden=(bool?)mine?["role"]?["hidden"]==true;
            DeskKit.Say(hall,L.T("в зале ")+Players.Length);
            bool onAir=shown==me;string room=RoomTitle(mine?["wing"]);
            DeskKit.Say(airState,onAir?L.T("В ЭФИРЕ"):L.T("НЕ В ЭФИРЕ"));DeskKit.Tint(airState,onAir?DeskKit.Hot:DeskKit.Dim);DeskKit.Tint(airBack,onAir?new Color(1f,.3f,.25f,.16f):DeskKit.Panel);
            DeskKit.Say(airLine,onAir?L.T("экран сцены показывает вас · ")+(room!=null?L.Open+room+L.T("» · зал слышит комнату"):L.T("усадьба")):ScreenConsole.OnScreen?L.T("на экране видео ведущего — эфир после него"):shown>0?L.T("в эфире ")+Short(Name(shown),20):L.T("экран сцены свободен"));
            DeskKit.Enable(air,!(shown>0&&shown!=me)&&!(ScreenConsole.OnScreen&&!onAir));DeskKit.Relabel(air,onAir?L.T("Снять с эфира"):L.T("В эфир"));
            kit.Place(air,262-8-CabaretPauseMenu.Fit(air,kit.Type)*.56f,Top+16);
            DeskKit.Say(followLine,following>0?L.T("слежу за ")+Name(following):L.T("свободна"));DeskKit.Tint(followLine,following>0?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Enable(release,following>0);kit.Place(release,500-8-CabaretPauseMenu.Fit(release,kit.Type)*.5f,Top+37);
            DeskKit.Relabel(fly,flying?L.T("Приземлиться"):L.T("Взлететь"));DeskKit.Relabel(hideMe,hidden?L.T("Показаться"):L.T("Скрыться"));
            float x=518;x+=kit.Place(fly,x,Top+23)+12;kit.Place(hideMe,x,Top+23);
            DeskKit.Say(flightLine,(flying?L.T("летаю"):L.T("на ногах"))+" · "+(hidden?L.T("меня не видно"):L.T("меня видно"))+(Pad.On?"":" · F/Q/R"));
        }
        void BuildCamera(RectTransform root)
        {
            cameraSearch=new DeskField(kit,root,"Camera search",L.T("Найти по имени — просто начните печатать"),12,Main,230,18,40,s=>{cameraFilter=s;cameraRows.From=0;Refresh(true);});cameraSearch.Set(cameraFilter);
            kit.Text("Camera hint",root,252,Main+9,W-264,10,9,DeskKit.Dim).text=L.T("сначала комнаты в игре — там картинка · «Следить» ведёт камеру за игроком");
            cameraRows=new DeskRows(kit,root,"Cameras",12,Main+24,W-24,13,19,11,.46f,84,2){Changed=Wire};
        }
        void FrameCamera()
        {
            cameraSearch.Frame();cameraRows.Frame();
            if(DeskField.Typing==null&&SemiFunc.NoTextInputsActive())
            {
                string typed=Input.inputString;
                if(!RoleDesk.Held&&!string.IsNullOrEmpty(typed)&&char.IsLetter(typed[0])){cameraSearch.Focus(true);cameraSearch.Set(cameraSearch.Value+new string(typed.Where(char.IsLetter).ToArray()));cameraFilter=cameraSearch.Value;cameraRows.From=0;Refresh(true);}
            }
        }
        void RefreshCamera(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var teams=Teams;var players=Players;int me=CabaretNetwork.Actor;
            int following=(int?)StageRoles.Mine?["role"]?["follow"]??0;
            string Where(JObject p)=>RoomTitle(p?["wing"])??L.T("усадьба");
            var items=new List<DeskRows.Item>();
            if(quest!=null&&defs!=null&&cameraFilter.Length==0)
            {
                var going=(JArray)quest["rooms"];var places=(JArray)defs["rooms"];
                for(int i=0;i<places.Count&&i<going.Count;i++)
                {
                    int playing=(int?)going[i]["team"]??0;if(playing==0)continue;
                    var members=teams.FirstOrDefault(t=>(int)t["id"]==playing)?["members"] as JArray;
                    int lead=members==null?0:members.Select(m=>(int)m).FirstOrDefault(a=>players.Any(p=>(int)p["actor"]==a&&p["wing"]!=null&&p["wing"].Type==JTokenType.Integer&&(int)p["wing"]==i));
                    if(lead==0)continue;int l=lead;
                    items.Add(new DeskRows.Item{Text=L.T("Идёт: ")+(string)places[i]["title"]+" — "+TeamLabel(teams,playing),Tag=Clock((int?)going[i]["remaining"]??0),Colour=DeskKit.Gold,
                        Buttons=new (string,UnityAction)[]{(L.T("К команде"),()=>Role("role_goto",l)),(L.T("Следить"),()=>Role("role_follow",l))}});
                }
            }
            foreach(var p in players.Where(p=>Matches(Name((int)p["actor"]),cameraFilter)).OrderBy(p=>RoomTitle(p["wing"])!=null?0:1).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase))
            {
                int actor=(int)p["actor"];if(actor==me)continue;int current=TeamOf(teams,actor);string kind=(string)p["role"]?["kind"]??"guest";
                string tag=(kind=="host"?L.T("ведущий"):kind=="dj"?L.T("диджей"):kind=="operator"?L.T("оператор"):kind=="jury"?L.T("жюри"):kind=="bartender"?L.T("бармен"):current>0?TeamLabel(teams,current):L.T("гость"))+" · "+Short(Where(p),10);
                items.Add(new DeskRows.Item{Text=Name(actor),Title=Titles.Of(actor),Tag=tag,Swatch=current>0?DeskKit.TeamColour(current):(Color?)null,Selected=actor==following,Buttons=new (string,UnityAction)[]{(L.T("К нему"),()=>Role("role_goto",actor)),(L.T("Следить"),()=>Role("role_follow",actor))}});
            }
            cameraRows.Empty=cameraFilter.Length>0?L.T("Никого с именем «")+cameraFilter+L.Close:L.T("В зале никого, кроме вас");
            cameraRows.Set(items);
        }
    }
}
