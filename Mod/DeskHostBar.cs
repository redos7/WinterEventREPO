using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== the bar along the top (host): the rooms, the screen, the light, the hall — on every section
        TextMeshProUGUI barQueue,barRooms,barRoomsSmall,barScreen,barLight,barLightSmall;MenuButton barPlay;DeskFader barTimeline,barVolume;RectTransform barRoomsArea,barLightArea;
        void BuildHostBar()
        {
            // A band of its own under the section names: a brighter panel with a line beneath it, so it never reads as part
            // of the section below.
            DeskKit.Box("Top bar",layer,12,Top,W-24,Bar,new Color(.55f,.68f,.9f,.10f));
            DeskKit.Box("Top bar line",layer,12,Top+Bar,W-24,1.5f,new Color(1f,.84f,.42f,.35f));
            barRoomsArea=DeskKit.Node("Bar rooms",layer,12,Top,226,Bar);
            kit.Text("Caption",barRoomsArea,10,10,100,12,11.5f,DeskKit.Dim).text=L.T("КОМНАТЫ");
            barRooms=kit.Text("Rooms",barRoomsArea,10,26,212,15,15,DeskKit.Ink);barRooms.fontStyle=FontStyles.Bold;
            barRoomsSmall=kit.Text("Rooms small",barRoomsArea,10,41,212,12,12,DeskKit.Dim);
            PadSpot.Make(barRoomsArea);
            DeskKit.Box("Split",layer,242,Top+6,1,Bar-12,DeskKit.Line);
            var screen=DeskKit.Node("Bar screen",layer,246,Top,330,Bar);
            kit.Text("Caption",screen,8,10,44,12,11.5f,DeskKit.Dim).text=L.T("ЭКРАН");
            barScreen=kit.Text("Screen",screen,52,10,214,13,13,DeskKit.Ink);
            barPlay=kit.Button(screen,L.T("Пауза"),()=>PlayPause(),.5f);
            barTimeline=new DeskFader(kit,screen,"Bar timeline","",8,26,196,12,0,0,()=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return d>0?(float)(ScreenConsole.Position(p)/d):0;},
                f=>{var p=ScreenConsole.Play;if(p==null)return;double d=(double?)p["duration"]??0;ScreenConsole.SeekTo(f*Math.Max(0,d-1),(int)p["item"]);},
                f=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return p==null?"":ScreenConsole.Clock(f*d)+" / "+ScreenConsole.Clock(d);},null,72);
            barTimeline.Live=()=>ScreenConsole.CanControl&&ScreenConsole.Play!=null;
            // The hall's volume: a slider like every other level (never buttons), its value beside it.
            barQueue=kit.Text("Queue",screen,8,32,196,12,11.5f,DeskKit.Dim);
            barVolume=new DeskFader(kit,screen,"Bar volume",L.T("звук"),212,26,114,12,30,20,()=>Volume/100f,f=>SetVolume(f),f=>Mathf.RoundToInt(f*100)+"%",null,34);
            barVolume.Live=()=>ScreenConsole.CanControl&&NativeCabaretClient.World?["screen"]!=null;
            DeskKit.Box("Split",layer,580,Top+6,1,Bar-12,DeskKit.Line);
            barLightArea=DeskKit.Node("Bar light",layer,584,Top,104,Bar);
            PadSpot.Make(barLightArea);
            kit.Text("Caption",barLightArea,8,10,90,12,11.5f,DeskKit.Dim).text=L.T("СВЕТ");
            barLight=kit.Text("Light",barLightArea,8,26,94,15,15,DeskKit.Ink);barLight.fontStyle=FontStyles.Bold;
            barLightSmall=kit.Text("Light small",barLightArea,8,41,94,12,12,DeskKit.Dim);
        }
        // Rooms solved toward midnight and how many strike it: the host's goal on a 2.25 world, the clock of 12 before.
        static int Solved(JObject quest)=>(int?)quest["solved"]??(int?)quest["minutes"]??0;
        static int Goal(JObject quest,JObject defs)=>(int?)quest["goal"]??(int?)defs?["goal"]??12;
        static int Volume=>(int?)NativeCabaretClient.World?["screen"]?["volume"]??80;
        static void SetVolume(float f)=>ScreenDo(new JObject{{"do","volume"},{"percent",Mathf.Clamp(Mathf.RoundToInt(f*100),0,100)}});
        static void ScreenDo(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","screen"},{"command",command}});
        static void PlayPause(){if(ScreenConsole.JustShown)return;var p=ScreenConsole.Play;if(p==null){ScreenConsole.Next();return;}ScreenDo(new JObject{{"do",Wanted.Not("playing "+p["item"],(bool?)p["playing"]==true)?"resume":"pause"}});}
        void FrameHostBar()
        {
            barTimeline.Frame();barVolume.Frame();
            if(DeskKit.Pressed&&!dragLive)
            {
                if(DeskKit.Over(barRoomsArea)&&(section!=Section.Rooms||roomPicked>=0)){kit.Click();if(section!=Section.Rooms)Show(Section.Rooms);else PickRoom(-1);}
                else if(DeskKit.Over(barLightArea)&&section!=Section.Stage){kit.Click();Show(Section.Stage);}
            }
        }
        void RefreshHostBar()
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var world=NativeCabaretClient.World;
            var players=Players;var teams=Teams;
            int guests=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest"),loose=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest"&&TeamOf(teams,(int)p["actor"])==0);
            DeskKit.Say(hall,L.T("в зале ")+players.Length+(teams.Length>0&&loose>0?L.T(" · без команды ")+loose:"")+(guests!=players.Length?L.T(" · гостей ")+guests:""));
            if(quest!=null&&defs!=null)
            {
                var running=((JArray)quest["rooms"]).Where(r=>((int?)r["team"]??0)>0).ToArray();
                int nearest=running.Length>0?running.Min(r=>(int?)r["remaining"]??0):0;
                DeskKit.Say(barRooms,running.Length>0?L.T("идут ")+running.Length+L.T(" · ближайшая ")+Clock(nearest):L.T("все свободны"));
                DeskKit.Tint(barRooms,running.Length>0?(nearest<30?DeskKit.Late:DeskKit.Gold):DeskKit.Ink);
                string hunt=quest["hunt"] is JObject h&&(bool?)h["running"]==true?L.T(" · поиск ")+((JArray)h["found"]).Count+"/"+(int)h["count"]:"";
                DeskKit.Say(barRoomsSmall,(quest["solved"]!=null?L.T("решено "):L.T("часы "))+Solved(quest)+L.T(" из ")+Goal(quest,defs)+(quest["difficulty"]!=null?" · "+LevelWords[LevelOf(quest["difficulty"])]:"")+hunt);
            }
            else{DeskKit.Say(barRooms,L.T("квест недоступен"));DeskKit.Say(barRoomsSmall,L.T("этот сервер не ведёт вечер"));}
            var play=ScreenConsole.Play;int shown=(int?)world?["stage_roles"]?["broadcast"]??0;
            if(play!=null)
            {
                bool run=(bool?)play["playing"]==true,wait=(bool?)play["waiting"]==true;string t=(string)play["title"];
                DeskKit.Say(barScreen,(string.IsNullOrWhiteSpace(t)?L.T("видео"):t)+(!run?L.T(" · пауза"):wait?L.T(" · загрузка"):""));DeskKit.Tint(barScreen,run?DeskKit.Gold:DeskKit.Ink);
                DeskKit.Enable(barPlay,true);DeskKit.Relabel(barPlay,run?L.T("Пауза"):L.T("Пуск"));
            }
            else
            {
                bool queued=ScreenConsole.NextItem!=0;
                DeskKit.Say(barScreen,shown>0?L.T("эфир оператора: ")+Short(Name(shown),22):queued?L.T("свободен · в очереди есть"):L.T("свободен"));DeskKit.Tint(barScreen,shown>0?DeskKit.Hot:DeskKit.Dim);
                DeskKit.Enable(barPlay,queued&&shown==0&&ScreenConsole.CanControl);DeskKit.Relabel(barPlay,L.T("Показать"));
            }
            kit.Place(barPlay,326-CabaretPauseMenu.Fit(barPlay,kit.Type)*.5f,10);barTimeline.Visible(play!=null);DeskKit.Show(barQueue,play==null);
            if(play==null){int waiting=((NativeCabaretClient.World?["screen"]?["queue"]) as JArray)?.Count??0;DeskKit.Say(barQueue,waiting>0?L.T("в очереди ")+waiting+L.T(" — «Показать» запустит"):L.T("очередь пуста — видео и фильмы в «Сцене»"));}
            if(HallLightScenes.Supported)
            {
                int at=Array.IndexOf(HallLightScenes.Ids,HallLightScenes.Scene);
                DeskKit.Say(barLight,at>=0?HallLightScenes.Names[at]:"—");DeskKit.Say(barLightSmall,L.T("яркость ")+HallLightScenes.Brightness+"%"+(HallLightScenes.ScreenAuto?L.T(" · авто"):""));
            }
            else{DeskKit.Say(barLight,"—");DeskKit.Say(barLightSmall,L.T("не управляется"));}
        }
    }
}
