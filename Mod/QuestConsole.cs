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
    // The host's control desk and the operator's camera list, built from the
    // game's own pop-up page and menu buttons so they look and navigate like the
    // rest of the menu. Opened from the pause menu (Esc) by a player who has the
    // role; the server checks the role again on every command.
    internal sealed class QuestConsole : MonoBehaviour
    {
        enum View{Rooms,Teams,Players,Scores,Camera,Lights,Screen,Films}
        static readonly HarmonyLib.AccessTools.FieldRef<MenuPage,MenuPage> Under=HarmonyLib.AccessTools.FieldRefAccess<MenuPage,MenuPage>("pageUnderThisPage");
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        MenuPagePopUp popup;MenuButton template,more,second,third;RectTransform list,chrome;TextMeshProUGUI notice;float opened,type;CanvasGroup beneath;float beneathAlpha;Vector3 buttonsHome;
        bool host;readonly List<(View view,MenuButton button)> tabs=new List<(View,MenuButton)>();
        View view;int page,team=1,size=4,hide=3;string signature;float nextRefresh,confirmUntil;string confirming,confirmWhat;
        // Reopened, the desk comes back where the host left it: the same tab, the same page of it, the same search.
        static View lastHostView=View.Rooms;static readonly Dictionary<View,int> lastPages=new Dictionary<View,int>();
        static string playerFilter="",cameraFilter="";
        // What is going on right now, whichever tab is open: rooms and their time, the screen, the camera.
        TextMeshProUGUI status;float nextStatus,wheelAt;int pagesNow=1;
        readonly List<GameObject> rows=new List<GameObject>();
        readonly List<TextMeshProUGUI> rowTexts=new List<TextMeshProUGUI>();readonly List<List<MenuButton>> rowButtons=new List<List<MenuButton>>();string rowShape;TextMeshProUGUI inlineRow;
        // The pop-up page is laid out for one sentence. A control desk needs a full list, so the
        // header goes up, the buttons go down and twelve compact rows take the middle of the screen
        // (menu units: the menu canvas is about 667 by 375).
        const float RowHeight=19f,ListWidth=590f;const int Capacity=12;
        internal static void Open(string role)
        {
            bool host=role=="host";
            MenuManager.instance.PagePopUp(host?"Квест":"Оператор",Color.white,"","Назад",false);
            var popup=MenuPagePopUp.instance;var console=popup.gameObject.AddComponent<QuestConsole>();Shown=console;
            console.host=host;console.popup=popup;console.template=popup.okButton;console.view=host?lastHostView:View.Camera;console.page=lastPages.TryGetValue(console.view,out int left)?left:0;
            console.Arrange();
            console.Refresh(true);
        }
        void Arrange()
        {
            var pageRoot=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(pageRoot);
            list=new GameObject("Quest list",typeof(RectTransform)).GetComponent<RectTransform>();list.SetParent(popup.transform,false);
            list.anchorMin=list.anchorMax=new Vector2(.5f,.5f);list.pivot=new Vector2(.5f,1f);list.sizeDelta=new Vector2(ListWidth,Capacity*RowHeight);list.anchoredPosition=new Vector2(0,104);
            // A one-sentence pop-up can afford a huge title; over a list it would cover the first row.
            var title=pageRoot.menuHeader;((RectTransform)title.transform.parent).anchoredPosition=Vector2.up*173;title.enableAutoSizing=false;title.fontSize*=.62f;title.textWrappingMode=TextWrappingModes.NoWrap;
            chrome=new GameObject("Console navigation",typeof(RectTransform)).GetComponent<RectTransform>();chrome.SetParent(popup.transform,false);chrome.anchorMin=chrome.anchorMax=chrome.pivot=new Vector2(.5f,.5f);chrome.sizeDelta=Vector2.zero;chrome.anchoredPosition=Vector2.zero;
            popup.okButton.transform.SetParent(chrome,false);
            buttonsHome=new Vector3(0,-174,0);
            var panel=popup.transform.Find("Panel") as RectTransform;if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,640/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,396/panel.localScale.y);}
            popup.bodyTextMesh.raycastTarget=false;
            var sample=popup.okButton.GetComponentInChildren<TextMeshProUGUI>(true);type=sample.enableAutoSizing?sample.fontSizeMax:sample.fontSize;
            more=Instantiate(popup.okButton,popup.okButton.transform.parent,false);second=Instantiate(popup.okButton,popup.okButton.transform.parent,false);third=Instantiate(popup.okButton,popup.okButton.transform.parent,false);
            // The stock button shrinks a long label into a fixed width; here every label keeps the same size.
            foreach(var b in new[]{popup.okButton,more,second,third})b.maxWidth=float.PositiveInfinity;
            // Why a command did nothing, in words, under the list.
            notice=new GameObject("Quest notice",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();notice.transform.SetParent(list,false);
            notice.font=popup.bodyTextMesh.font;notice.fontSize=14;notice.color=new Color(1f,.55f,.4f,1);notice.raycastTarget=false;notice.richText=false;notice.alignment=TextAlignmentOptions.Center;notice.textWrappingMode=TextWrappingModes.NoWrap;notice.text="";
            notice.rectTransform.anchorMin=new Vector2(0,0);notice.rectTransform.anchorMax=new Vector2(1,0);notice.rectTransform.pivot=new Vector2(.5f,1);notice.rectTransform.sizeDelta=new Vector2(0,44);notice.rectTransform.anchoredPosition=new Vector2(0,10);notice.overflowMode=TextOverflowModes.Ellipsis;
            // Taller than the line, as the rows are: a fallback glyph («», –) is higher than the font and would count as overflow and cut the whole line.
            status=new GameObject("Quest status",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();status.transform.SetParent(popup.transform,false);
            status.font=popup.bodyTextMesh.font;status.fontSize=14;status.color=new Color(1f,.84f,.42f,1);status.raycastTarget=false;status.richText=false;status.alignment=TextAlignmentOptions.Center;status.textWrappingMode=TextWrappingModes.NoWrap;status.overflowMode=TextOverflowModes.Ellipsis;
            status.rectTransform.anchorMin=status.rectTransform.anchorMax=status.rectTransform.pivot=new Vector2(.5f,.5f);status.rectTransform.sizeDelta=new Vector2(ListWidth,44);status.rectTransform.anchoredPosition=new Vector2(0,117);status.text="";
            BuildTabs();
            opened=Time.unscaledTime;
            // The page underneath is only dimmed by the game; a full list over it would be unreadable.
            var under=Under(pageRoot);beneath=under?under.GetComponent<CanvasGroup>():null;
            if(beneath){beneathAlpha=beneath.alpha;beneath.alpha=0;}
        }
        void BuildTabs()
        {
            var choices=host?new[]{(View.Rooms,"Комнаты"),(View.Teams,"Команды"),(View.Players,"Игроки"),(View.Scores,"Очки"),(View.Lights,"Свет"),(View.Screen,"Экран"),(View.Films,"Фильмы")}:new[]{(View.Camera,"Камеры")};
            float width=ListWidth/choices.Length;
            for(int i=0;i<choices.Length;i++)
            {
                var choice=choices[i];var b=Instantiate(template,chrome,false);b.maxWidth=float.PositiveInfinity;
                CabaretPauseMenu.SetAction(b,choice.Item2,()=>Show(choice.Item1));
                b.transform.localScale=Vector3.one*.65f;CabaretPauseMenu.Fit(b,type);
                CabaretPauseMenu.Pin((RectTransform)b.transform,new Vector3(-ListWidth/2+width*(i+.5f),137,0));tabs.Add((choice.Item1,b));
            }
        }
        void Show(View next){view=next;page=lastPages.TryGetValue(next,out int left)?left:0;confirming=null;Refresh(true);}
        void Turn(int step){if(pagesNow<2)return;page=(page+step+pagesNow)%pagesNow;Refresh(true);}
        /// The desk on screen (null once closed): the role help line steps aside for it (its bottom row starts at «Назад»,
        /// bottom left, where the line is).
        internal static QuestConsole Shown;
        internal static bool DeskOpen=>Shown&&Shown.isActiveAndEnabled;
        void OnDestroy(){if(beneath)beneath.alpha=beneathAlpha;}
        static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        static void Role(string action,int actor)=>NativeCabaretClient.QuestAction(new JObject{{"action",action},{"actor",actor}});
        // A line whose words change many times a second (the DJ's level, the track's clock) is rewritten in place:
        // rebuilding the rows would take the button from under the pointer.
        TextMeshProUGUI live;Func<string> liveText;ScreenTimeline timeline;
        internal static string Refusal(string code)
        {
            switch(code)
            {
                case "team_too_small":return "В команде слишком мало игроков для этой комнаты";
                case "team_too_large":return "Команда не помещается в эту комнату";
                case "empty_team":return "В этой команде никого нет";
                case "room_busy":return "Комната занята";
                case "team_is_playing":return "Команда сейчас в комнате";
                case "train_full":return "В поезде не хватает мест";
                case "train_away":return "Поезд не на перроне — дождитесь его";
                case "voyage_running":return "Идёт «Ночной рейс» — поезд занят";
                case "hunt_running":return "Поиск уже идёт";
                case "hunt_idle":return "Поиск сейчас не идёт";
                case "no_hiding_places":return "Сейчас некуда прятать — попробуйте ещё раз";
                case "too_many_teams":return "Получается больше восьми команд — увеличьте размер";
                case "host_required":return "Нужна роль ведущего";
                case "invalid_score":return "Очки — от 0 до 9999";
                case "operator_required":return "Нужна роль оператора";
                case "target_not_joined":case "not_joined":return "Игрок уже вышел";
                default:return HallLightScenes.Refusal(code)??ScreenConsole.Refusal(code)??"Сервер отказал: "+code;
            }
        }
        static string RecordTeam(JObject[] teams,JObject r){string name=(string)r["name"];return string.IsNullOrWhiteSpace(name)?"Команда "+(int)r["team"]:name;}
        static string Clock(int seconds)=>(seconds/60)+":"+(seconds%60).ToString("00");
        static string Name(int actor){string name=NativeCabaretClient.NameFor(actor);return string.IsNullOrWhiteSpace(name)?"Игрок "+actor:name;}
        // The evening's level, in the order −/+ steps through it; a server without levels says nothing of it.
        static readonly string[] Levels={"easy","normal","hard"};
        static readonly string[] LevelWords={"лёгкий","обычный","сложный"};
        static int LevelOf(JToken level){int at=Array.IndexOf(Levels,(string)level);return at<0?1:at;}
        // What a room line or a result adds when it is not played at normal.
        static string LevelTag(JToken level)=>level==null||LevelOf(level)==1?"":" · "+LevelWords[LevelOf(level)];
        void Update()
        {
            if(!popup)return;
            if(Current(MenuManager.instance)!=popup.GetComponent<MenuPage>())return;
            if(timeline)timeline.Frame();
            if(confirming!=null&&Time.unscaledTime>=confirmUntil&&!Input.GetMouseButton(0)){confirming=null;Refresh(true);}
            if(!Input.GetMouseButton(0)&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.35f;Refresh(false);}
            // Pages by the wheel and PgUp/PgDn, tabs by the number keys: the list need not be clicked through.
            if(!Input.GetMouseButton(0))
            {
                // The game reads its input through the Input System; the old Input is asked too (either may be the live one).
                var keys=UnityEngine.InputSystem.Keyboard.current;var mouse=UnityEngine.InputSystem.Mouse.current;
                float wheel=Input.mouseScrollDelta.y;if(mouse!=null&&Mathf.Abs(wheel)<.01f)wheel=mouse.scroll.ReadValue().y;
                bool Down(KeyCode legacy,UnityEngine.InputSystem.Key key)=>Input.GetKeyDown(legacy)||keys!=null&&keys[key].wasPressedThisFrame;
                if(Time.unscaledTime>=wheelAt)
                {
                    if(Down(KeyCode.PageDown,UnityEngine.InputSystem.Key.PageDown)||wheel<-.01f){Turn(1);wheelAt=Time.unscaledTime+.15f;}
                    else if(Down(KeyCode.PageUp,UnityEngine.InputSystem.Key.PageUp)||wheel>.01f){Turn(-1);wheelAt=Time.unscaledTime+.15f;}
                }
                if(SemiFunc.NoTextInputsActive())for(int i=0;i<tabs.Count&&i<9;i++)if(tabs.Count>1&&(Down(KeyCode.Alpha1+i,UnityEngine.InputSystem.Key.Digit1+i)||Down(KeyCode.Keypad1+i,UnityEngine.InputSystem.Key.Numpad1+i))&&tabs[i].view!=view){Show(tabs[i].view);break;}
            }
            float since=Time.unscaledTime-NativeCabaretClient.LastErrorAt;
            string say=NativeCabaretClient.LastErrorAt>opened&&since<5?Refusal(NativeCabaretClient.LastError):"";
            if((view==View.Screen||view==View.Films)&&Time.unscaledTime<ScreenConsole.InputErrorUntil)say=ScreenConsole.InputError;
            // Nothing went wrong: a pending confirmation says what it will do, otherwise the line says how to get about.
            Color tone=new Color(1f,.55f,.4f,1);
            if(say.Length==0&&confirming!=null&&Time.unscaledTime<confirmUntil){say="Ещё раз «Точно?» — "+confirmWhat+" ("+Mathf.CeilToInt(confirmUntil-Time.unscaledTime)+" с)";tone=new Color(1f,.84f,.42f,1);}
            else if(say.Length==0){say=Idle();tone=new Color(.6f,.66f,.74f,1);}
            if(notice&&notice.text!=say)notice.text=say;if(notice&&notice.color!=tone)notice.color=tone;
            if(status&&Time.unscaledTime>=nextStatus){nextStatus=Time.unscaledTime+.35f;string line=Status();if(status.text!=line)status.text=line;}
            if(live&&liveText!=null){string now=liveText();if(live.text!=now)live.text=now;}
        }
        // A destructive command asks once more on the same button instead of opening another page.
        void Confirmed(string key,string what,Action action){if(confirming==key&&Time.unscaledTime<confirmUntil){confirming=null;action();}else{confirming=key;confirmWhat=what;confirmUntil=Time.unscaledTime+4;}Refresh(true);}
        // The grey line under the list when there is nothing to warn about: what «Старт» sends, how to move about.
        string Idle()
        {
            string keys=(pagesNow>1?"колесо или PgUp/PgDn — страницы · ":"")+(tabs.Count>1?"1–"+tabs.Count+" — вкладки":"Esc — закрыть");
            if(view==View.Rooms)
            {
                var teams=(NativeCabaretClient.Quest?["teams"] as JArray)?.Cast<JObject>().ToArray();
                if(teams==null||teams.Length==0)return "Команд ещё нет — раздайте гостей на вкладке «Команды» · "+keys;
                var t=teams.FirstOrDefault(x=>(int)x["id"]==team);
                return "«Старт» отправит: "+TeamLabel(teams,team)+(t==null?"":" ("+((JArray)t["members"]).Count+")")+" · сменить — кнопкой «Старт: …» внизу";
            }
            return keys;
        }
        static string Short(string text,int most)=>text==null?"":text.Length<=most?text:text.Substring(0,most-1)+"…";
        string Status()
        {
            var world=NativeCabaretClient.World;var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;if(world==null)return "";
            var parts=new List<string>();int me=CabaretNetwork.Actor;int shown=(int?)world["stage_roles"]?["broadcast"]??0;
            if(!host)
            {
                var role=StageRoles.Mine?["role"];int following=(int?)role?["follow"]??0;
                parts.Add(shown==me?"ВЫ В ЭФИРЕ":ScreenConsole.OnScreen?"не в эфире · на экране видео ведущего":shown>0?"не в эфире · в эфире "+Short(Name(shown),18):"не в эфире · экран свободен");
                parts.Add(following>0?"слежу за "+Short(Name(following),18):"камера свободна");
                if((bool?)role?["flying"]==true)parts.Add("полёт");
                if((bool?)role?["hidden"]==true)parts.Add("невидим");
            }
            if(quest!=null&&defs!=null)
            {
                var running=((JArray)quest["rooms"]).Where(r=>((int?)r["team"]??0)>0).ToArray();
                if(running.Length>0)parts.Add("идут комнаты: "+running.Length+" · ближайшая кончится через "+Clock(running.Min(r=>(int?)r["remaining"]??0)));
                else if(host)parts.Add("комнаты свободны");
                if(quest["hunt"] is JObject hunt&&(bool?)hunt["running"]==true)parts.Add("поиск "+((JArray)hunt["found"]).Count+"/"+(int)hunt["count"]);
            }
            if(host)
            {
                var play=ScreenConsole.Play;
                if(play!=null){bool run=(bool?)play["playing"]==true,wait=(bool?)play["waiting"]==true;string title=(string)play["title"];parts.Add("экран: "+Short(string.IsNullOrWhiteSpace(title)?"видео":title,26)+" "+ScreenConsole.Clock(ScreenConsole.Position(play))+(!run?" (пауза)":wait?" (загрузка)":""));}
                else parts.Add(shown>0?"экран: эфир оператора "+Short(Name(shown),16):"экран свободен");
                if(HallLightScenes.Supported){int at=Array.IndexOf(HallLightScenes.Ids,HallLightScenes.Scene);if(at>=0)parts.Add("свет: "+HallLightScenes.Names[at]);}
            }
            return string.Join(" · ",parts);
        }
        // The game's own text prompt for a search; an empty answer shows everything again.
        internal static void Ask(string title,string current,Action<string> done)
        {
            MenuManager.instance.PagePopUpTextInput(title,null,Color.white,title,null,current??"","Найти",null,false,40,true,text=>done((text??"").Trim()),null);
            var prompt=MenuPagePopUpTextInput.instance;if(!prompt||!prompt.backButton)return;
            foreach(var localizer in prompt.backButton.GetComponentsInChildren<LocalizationChangedEvent>(true))DestroyImmediate(localizer);
            prompt.backButton.buttonTextString="Назад";prompt.backButton.GetComponentInChildren<TextMeshProUGUI>(true).text="Назад";
        }
        static bool Matches(string name,string filter)=>filter.Length==0||(name??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
        void Bottom(MenuButton button,string label,UnityAction action)
        {
            bool shown=label!=null;button.gameObject.SetActive(shown);var element=button.GetComponent<MenuSelectableElement>();if(element)element.interactable=shown;
            if(shown)CabaretPauseMenu.SetAction(button,label,action);
        }
        // Back, then whatever the view offers, side by side and centred under the list.
        void LayBottom()
        {
            foreach(var b in new[]{popup.okButton,more,second,third})if(b.gameObject.activeSelf)CabaretPauseMenu.Fit(b,type);
            var shown=new[]{popup.okButton,more,second,third}.Where(b=>b.gameObject.activeSelf).Select(b=>(RectTransform)b.transform).ToArray();
            const float gap=34f;float total=shown.Sum(r=>r.sizeDelta.x)+gap*(shown.Length-1),x=buttonsHome.x-total/2;
            foreach(var r in shown){CabaretPauseMenu.Pin(r,new Vector3(x+r.pivot.x*r.sizeDelta.x,buttonsHome.y,buttonsHome.z));x+=r.sizeDelta.x+gap;}
        }
        void Refresh(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var world=NativeCabaretClient.World;
            if(quest==null||defs==null||world==null){popup.bodyTextMesh.text="Квест недоступен на этом сервере";return;}
            var players=((JArray)world["players"]).Cast<JObject>().ToArray();var teams=((JArray)quest["teams"]).Cast<JObject>().ToArray();
            if(teams.Length>0&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];
            string now=view+"|"+page+"|"+team+"|"+size+"|"+hide+"|"+confirming+"|"+quest.ToString(Newtonsoft.Json.Formatting.None).GetHashCode()+"|"+string.Join(",",players.Select(p=>(int)p["actor"]+":"+(string)p["role"]?["kind"]+":"+p["role"]?["follow"]+":"+p["wing"]))
                +"|"+world["stage_roles"]?["broadcast"]+"|"+playerFilter+"|"+cameraFilter+"|"+StageRoles.Mine?["role"]?.ToString(Newtonsoft.Json.Formatting.None)+(view==View.Lights?"|"+HallLightScenes.Signature:"")+((view==View.Screen||view==View.Films)?"|"+ScreenConsole.Signature(world):"");
            if(!force&&now==signature)return;signature=now;
            popup.bodyTextMesh.text="";int liveRow=-1;Func<string> freshLive=null;
            var area=list;int capacity=Capacity;
            var lines=new List<(string text,(string label,UnityAction action)[] buttons)>();
            string header;int pinned=0;
            string RoomTitle(JToken wing)=>wing!=null&&wing.Type==JTokenType.Integer&&(int)wing<((JArray)defs["rooms"]).Count?(string)((JArray)defs["rooms"])[(int)wing]["title"]:null;
            switch(view)
            {
                case View.Rooms:
                    // The level the start buttons send teams in at (said only when it is not normal).
                    // Solved rooms toward midnight, of the host's goal (2.25; a 2.24 world: its clock of 12).
                    int solvedCount=(int?)quest["solved"]??(int)quest["minutes"],goal=(int?)quest["goal"]??(int?)defs["goal"]??12;
                    header="Комнаты · "+solvedCount+"/"+goal+LevelTag(quest["difficulty"]);
                    var runs=(JArray)quest["rooms"];var roomDefs=(JArray)defs["rooms"];
                    for(int i=0;i<roomDefs.Count&&i<runs.Count;i++)
                    {
                        string id=(string)roomDefs[i]["id"],title=(string)roomDefs[i]["title"];var run=(JObject)runs[i];int playing=(int?)run["team"]??0;
                        int least=(int?)roomDefs[i]["min"]??1,most=(int?)roomDefs[i]["max"]??0;
                        // Whether the team the start buttons send fits this room, said before the press rather than refused after it.
                        int sending=((teams.FirstOrDefault(t=>(int)t["id"]==team)?["members"]) as JArray)?.Count??0;
                        string fit=playing!=0||sending==0?"":most>0&&sending>most?" · не войдёт: в команде "+sending+", мест "+most:sending<least?" · мало: в команде "+sending:"";
                        // Without teams a start is refused (the line under the list says to deal first); the button stays where it always is.
                        if(playing==0)lines.Add((title+" — свободна"+(fit.Length>0?fit:least>1?" · от "+least+" игроков":""),new (string,UnityAction)[]{("Старт",()=>Do(new JObject{{"do","start"},{"team",team},{"room",id}}))}));
                        // The beat after the end (2.25): the team still stands in the room, the room is busy.
                        else if(run["finale"] is JObject fin)lines.Add((title+" — "+TeamLabel(teams,playing)+" · финал · "+((string)fin["outcome"]=="solved"?"+"+(int)fin["points"]+((bool?)fin["record"]==true?" · рекорд":""):"время вышло"),new (string,UnityAction)[]{(confirming=="skip"+id?"Точно?":"В зал",()=>Confirmed("skip"+id,"вернуть команду в зал сейчас",()=>Do(new JObject{{"do","skip"},{"room",id}})))}));
                        // 2.25: a curling room nobody has thrown in yet takes a second team: the match.
                        else if((string)roomDefs[i]["puzzle"]?["type"]=="curling"&&((int?)run["state"]?["rival"]??0)==0&&((int?)run["state"]?["delivered"]??0)==0&&team!=playing&&sending>0)
                            lines.Add((title+" — "+TeamLabel(teams,playing)+" ждёт соперника",new (string,UnityAction)[]{("Соперник",()=>Do(new JObject{{"do","start"},{"team",team},{"room",id}}))}));
                        else lines.Add((title+" — "+TeamLabel(teams,playing)+" · "+Clock((int?)run["remaining"]??0)+" · ош. "+((int?)run["mistakes"]??0)+LevelTag(run["level"]),new (string,UnityAction)[]{("Подсказка",()=>Do(new JObject{{"do","hint"},{"room",id}})),(confirming=="skip"+id?"Точно?":"Пропуск",()=>Confirmed("skip"+id,"пропустить «"+title+"» для "+TeamLabel(teams,playing),()=>Do(new JObject{{"do","skip"},{"room",id}})))}));
                    }
                    break;
                case View.Teams:
                    header="Команды";
                    int guests=players.Count(p=>((string)p["role"]?["kind"]??"guest")=="guest"),made=(guests+size-1)/Math.Max(1,size);
                    int roomMost=((JArray)defs["rooms"]).Select(r=>(int?)r["max"]??0).Where(m=>m>0).DefaultIfEmpty(0).Min();
                    // What a deal will make, before it is made: more than eight teams is refused, a team bigger than a room fits only the train.
                    lines.Add(("Раздать "+guests+" гостей по "+size+" → "+made+" команд"+(made>8?" · больше 8, не выйдет":roomMost>0&&size>roomMost?" · в комнаты до "+roomMost:""),new (string,UnityAction)[]{("−",()=>{size=Mathf.Max(1,size-1);Refresh(true);}),("+",()=>{size=Mathf.Min(8,size+1);Refresh(true);}),(confirming=="deal"?"Точно?":"Раздать",()=>Confirmed("deal","раздать всех гостей заново по "+size+(teams.Length>0?" (нынешние команды распадутся)":""),()=>Do(new JObject{{"do","deal"},{"size",size}})))}));
                    // The level of the rooms started from now on; a room already running keeps its own.
                    if(quest["difficulty"]!=null)
                    {
                        int level=LevelOf(quest["difficulty"]);
                        lines.Add(("Уровень сложности: "+LevelWords[level],new (string,UnityAction)[]{("−",()=>{if(level>0)Do(new JObject{{"do","difficulty"},{"level",Levels[level-1]}});}),("+",()=>{if(level<2)Do(new JObject{{"do","difficulty"},{"level",Levels[level+1]}});})}));
                    }
                    // Midnight (2.25): after how many solved rooms, the host's number (the header of «Комнаты» shows it too).
                    solvedCount=(int?)quest["solved"]??(int)quest["minutes"];goal=(int?)quest["goal"]??(int?)defs["goal"]??12;
                    if(quest["goal"]!=null&&((ulong?)quest["struck"]??0)==0)
                    {
                        // The midnight goal: − / + and the suggestion for this many teams; «Точно?» only when the new goal strikes at once.
                        int suggested=(int?)quest["goal_suggested"]??12;
                        void SetGoal(int rooms){rooms=Mathf.Clamp(rooms,1,60);if(rooms<=solvedCount)Confirmed("goal"+rooms,"полночь сразу: решено уже "+solvedCount,()=>Do(new JObject{{"do","goal"},{"rooms",rooms}}));else Do(new JObject{{"do","goal"},{"rooms",rooms}});}
                        var goalButtons=new List<(string,UnityAction)>{(confirming=="goal"+(goal-1)?"Точно?":"−",()=>SetGoal(goal-1)),("+",()=>SetGoal(goal+1))};
                        if(suggested!=goal)goalButtons.Add((confirming=="goal"+suggested?"Точно?":"= "+suggested,()=>SetGoal(suggested)));
                        lines.Add(("Полночь после "+goal+" решённых · решено "+solvedCount+(suggested!=goal?" · совет "+suggested:""),goalButtons.ToArray()));
                    }
                    foreach(var t in teams)
                    {
                        int id=(int)t["id"];string place=(string)t["place"];string where=place=="hall"?"зал":place=="train"?"поезд":((JArray)defs["rooms"]).FirstOrDefault(r=>(string)r["id"]==place)?["title"]?.ToString()??place;
                        lines.Add((TeamLabel(teams,id)+" ("+((JArray)t["members"]).Count+") · "+where,new (string,UnityAction)[]{("Имя",()=>Rename(id,(string)t["name"])),("В зал",()=>Do(new JObject{{"do","send"},{"team",id},{"place","hall"}})),("На поезд",()=>Do(new JObject{{"do","send"},{"team",id},{"place","train"}}))}));
                    }
                    var results=(JArray)quest["results"];
                    foreach(var r in results.Reverse().Take(3))lines.Add(("  "+TeamLabel(teams,(int)r["team"])+" · "+(((JArray)defs["rooms"]).FirstOrDefault(x=>(string)x["id"]==(string)r["room"])?["title"])+" · "+((string)r["outcome"]=="solved"?"решено":(string)r["outcome"]=="timeout"?"время":"пропуск")+" · "+Clock((int)r["seconds"])+LevelTag(r["level"]),Array.Empty<(string,UnityAction)>()));
                    break;
                case View.Players:
                    header="Игроки · "+players.Length;
                    // A search that stays on every page; the list is staff first, then by team, then by name.
                    lines.Add((playerFilter.Length>0?"Поиск: «"+playerFilter+"»":"Найти игрока по имени",playerFilter.Length>0?new (string,UnityAction)[]{("Найти…",()=>Ask("Найти игрока",playerFilter,s=>{playerFilter=s;lastPages[View.Players]=0;page=0;})),("Сбросить",()=>{playerFilter="";page=0;Refresh(true);})}:new (string,UnityAction)[]{("Найти…",()=>Ask("Найти игрока",playerFilter,s=>{playerFilter=s;lastPages[View.Players]=0;page=0;}))}));pinned=1;
                    int Rank(JObject p){string k=(string)p["role"]?["kind"]??"guest";return k=="host"?0:k=="operator"?1:k=="dj"?2:3;}
                    var shownPlayers=players.Where(p=>Matches(Name((int)p["actor"]),playerFilter)).OrderBy(Rank).ThenBy(p=>{int t=TeamOf(teams,(int)p["actor"]);return t==0?99:t;}).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase).ToArray();
                    if(shownPlayers.Length==0)lines.Add(("  Никого с таким именем",Array.Empty<(string,UnityAction)>()));
                    foreach(var p in shownPlayers)
                    {
                        int actor=(int)p["actor"];string role=(string)p["role"]?["kind"]??"guest";int current=TeamOf(teams,actor);
                        string tag=role=="guest"?(current==0?"без команды":TeamLabel(teams,current)):role=="host"?"ведущий":role=="operator"?"оператор":"диджей";
                        // Where they are, and a way to call them back: somebody lost in the grounds is one press away.
                        string room=RoomTitle(p["wing"]);string where=room!=null?"в «"+room+"»":"";
                        lines.Add((Name(actor)+" — "+tag+(where.Length>0?" · "+where:""),new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","assign"},{"actor",actor},{"team",Mathf.Max(0,current-1)}})),("+",()=>Do(new JObject{{"do","assign"},{"actor",actor},{"team",Mathf.Min(8,current+1)}})),("В зал",()=>Do(new JObject{{"do","home"},{"actor",actor}}))}));
                    }
                    break;
                case View.Scores:
                {
                    header="Очки";var hunt=quest["hunt"] as JObject;bool running=hunt!=null&&(bool?)hunt["running"]==true;bool board=(bool?)quest["board"]==true;
                    if(defs["hunt"]==null)lines.Add(("Этот сервер ещё не умеет вести очки",Array.Empty<(string,UnityAction)>()));
                    else
                    {
                        if(running)lines.Add(("Поиск: "+QuestRooms.HuntKind(hunt).name+" · найдено "+((JArray)hunt["found"]).Count+" из "+(int)hunt["count"]+" · "+Clock((int?)hunt["remaining"]??0),new (string,UnityAction)[]{("Подсказка",()=>Do(new JObject{{"do","hunt_hint"}})),(confirming=="huntstop"?"Точно?":"Стоп",()=>Confirmed("huntstop","остановить поиск предметов",()=>Do(new JObject{{"do","hunt_stop"}})))}));
                        else lines.Add(("Поиск предмета · спрятать "+hide,new (string,UnityAction)[]{("−",()=>{hide=Mathf.Max(1,hide-1);Refresh(true);}),("+",()=>{hide=Mathf.Min(8,hide+1);Refresh(true);}),("Спрятать",()=>Do(new JObject{{"do","hunt"},{"count",hide}}))}));
                        lines.Add(("Экран сцены: очки "+(board?"показаны":"скрыты"),new (string,UnityAction)[]{(board?"Убрать":"Показать",()=>Do(new JObject{{"do","board"},{"show",!board}}))}));
                        // Room records (2.25): the evening's best of each room, and the all-time one when it is another.
                        if(quest["records"] is JObject records&&records.Count>0)
                        {
                            var all=quest["alltime"] as JObject;
                            lines.Add(("Рекорды комнат · за вечер"+(all!=null?" (за всё время)":""),new (string,UnityAction)[]{(confirming=="scoresall"?"Точно?":"Сбросить и рекорды",()=>Confirmed("scoresall","сбросить очки всех и все рекорды комнат, и за всё время",()=>Do(new JObject{{"do","scores_reset"},{"records",true}}))) }));
                            foreach(var room in (JArray)defs["rooms"])
                            {
                                string id=(string)room["id"];if(!(records[id] is JObject r))continue;var ever=all?[id] as JObject;
                                string Line(JObject x)=>RecordTeam(teams,x)+" · "+Clock((int)x["seconds"])+LevelTag(x["level"])+((int)x["mistakes"]==0?" · без ошибок":"");
                                lines.Add(("  "+(string)room["title"]+" — "+Line(r)+(ever!=null&&!JToken.DeepEquals(ever,r)?"  ("+Line(ever)+")":""),Array.Empty<(string,UnityAction)>()));
                            }
                        }
                        int rank=0;
                        foreach(var entry in (JArray)quest["scores"])
                        {
                            int actor=(int)entry["actor"];rank++;string name=(string)entry["name"];if(string.IsNullOrWhiteSpace(name))name="Игрок "+actor;
                            lines.Add((rank+". "+name+" — "+(int)entry["points"]+" оч. · находок "+(int)entry["finds"]+" · комнат "+(int)entry["rooms"]+((bool?)entry["here"]==false?" · вышел":""),new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",-1}})),("+",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",1}})),("Задать",()=>SetScore(actor,name,(int)entry["points"]))}));
                        }
                    }
                    break;
                }
                case View.Lights:
                    // The hall's lighting scenes (HallLightScenes).
                    header=HallLightScenes.Page(lines,()=>Refresh(true));
                    break;
                case View.Screen:
                case View.Films:
                    header=ScreenConsole.Fill(lines,out liveRow,out freshLive,view==View.Films);
                    break;
                default:
                {
                    // The operator's desk: the stage screen, flight, and where to take the camera.
                    header="Камеры · "+players.Length+" в зале";int me=CabaretNetwork.Actor;var mine=StageRoles.Mine;int following=(int?)mine?["role"]?["follow"]??0;
                    bool flying=(bool?)mine?["role"]?["flying"]==true,hidden=(bool?)mine?["role"]?["hidden"]==true;int shown=(int?)world["stage_roles"]?["broadcast"]??0;
                    string Where(JObject p)=>p?["wing"]!=null&&p["wing"].Type==JTokenType.Integer?(string)((JArray)defs["rooms"])[(int)p["wing"]]["title"]:"усадьба";
                    // The screen, flight, the camera and the search stay at the top of every page; the people below page.
                    pinned=4;
                    if(ScreenConsole.OnScreen&&shown!=me)lines.Add(("Экран сцены: видео ведущего — трансляция после него",Array.Empty<(string,UnityAction)>()));
                    else lines.Add((shown==me?"ЭКРАН СЦЕНЫ: В ЭФИРЕ · "+Where(mine)+(mine?["wing"]!=null&&mine["wing"].Type==JTokenType.Integer?" · зал слышит комнату":""):shown>0?"Экран сцены занят: "+Name(shown):"Экран сцены: выключен",
                        shown>0&&shown!=me?Array.Empty<(string,UnityAction)>():new (string,UnityAction)[]{(shown==me?"Снять с эфира":"В эфир",()=>NativeCabaretClient.RoleAction("role_broadcast"))}));
                    lines.Add(("Полёт: "+(flying?"включён":"выключен")+" · меня "+(hidden?"не видно":"видно"),new (string,UnityAction)[]{(hidden?"Показаться":"Скрыться",()=>NativeCabaretClient.RoleAction("role_primary")),(flying?"Приземлиться":"Взлететь",()=>NativeCabaretClient.RoleAction("role_flight"))}));
                    lines.Add((following==0?"Камера свободна":"Слежу за: "+Name(following),following==0?Array.Empty<(string,UnityAction)>():new (string,UnityAction)[]{("Отпустить",()=>Role("role_follow",0))}));
                    lines.Add((cameraFilter.Length>0?"Поиск: «"+cameraFilter+"»":"Найти игрока по имени",cameraFilter.Length>0?new (string,UnityAction)[]{("Найти…",()=>Ask("Найти игрока",cameraFilter,s=>{cameraFilter=s;lastPages[View.Camera]=0;page=0;})),("Сбросить",()=>{cameraFilter="";page=0;Refresh(true);})}:new (string,UnityAction)[]{("Найти…",()=>Ask("Найти игрока",cameraFilter,s=>{cameraFilter=s;lastPages[View.Camera]=0;page=0;}))}));
                    // Rooms in play first: that is where the picture is.
                    var going=(JArray)quest["rooms"];var places=(JArray)defs["rooms"];
                    for(int i=0;i<places.Count&&i<going.Count;i++)
                    {
                        int playing=(int?)going[i]["team"]??0;if(playing==0)continue;
                        var members=teams.FirstOrDefault(t=>(int)t["id"]==playing)?["members"] as JArray;int lead=members==null?0:members.Select(m=>(int)m).FirstOrDefault(a=>players.Any(p=>(int)p["actor"]==a&&p["wing"]!=null&&p["wing"].Type==JTokenType.Integer&&(int)p["wing"]==i));
                        if(lead==0)continue;
                        lines.Add(("Идёт: "+(string)places[i]["title"]+" — "+TeamLabel(teams,playing)+" · "+Clock((int?)going[i]["remaining"]??0),new (string,UnityAction)[]{("К команде",()=>Role("role_goto",lead)),("Следить",()=>Role("role_follow",lead))}));
                    }
                    foreach(var p in players.Where(p=>Matches(Name((int)p["actor"]),cameraFilter)).OrderBy(p=>p["wing"]!=null&&p["wing"].Type==JTokenType.Integer?0:1).ThenBy(p=>Name((int)p["actor"]),StringComparer.CurrentCultureIgnoreCase))
                    {
                        int actor=(int)p["actor"];if(actor==me)continue;int current=TeamOf(teams,actor);string kind=(string)p["role"]?["kind"]??"guest";
                        lines.Add((Name(actor)+(kind=="host"?" · ведущий":kind=="dj"?" · диджей":kind=="operator"?" · оператор":current>0?" · "+TeamLabel(teams,current):"")+" · "+Where(p),new (string,UnityAction)[]{("К нему",()=>Role("role_goto",actor)),("Следить",()=>Role("role_follow",actor))}));
                    }
                    break;
                }
            }
            // The rooms and scores views have no bottom button to spare, so their page turn is the last row of the list.
            bool media=view==View.Screen||view==View.Films;
            if(media)pinned=ScreenConsole.OnScreen?4:0;
            bool inline=(view==View.Rooms||view==View.Scores)&&lines.Count>capacity;if(inline)capacity--;
            var starts=new List<int>{pinned};
            float used=0,budget=(capacity-pinned)*RowHeight;
            for(int i=pinned;i<lines.Count;i++){
                float h=view==View.Films&&ScreenConsole.Poster(lines[i].text)!=null?36f:RowHeight;
                if(used+h>budget){starts.Add(i);used=0;}used+=h;
            }
            int pages=starts.Count;page=((page%pages)+pages)%pages;pagesNow=pages;lastPages[view]=page;if(host)lastHostView=view;
            int first=starts[page],count=(page+1<pages?starts[page+1]:lines.Count)-first;
            popup.GetComponent<MenuPage>().menuHeader.text=(host?"ВЕДУЩИЙ · ":"ОПЕРАТОР · ")+(pages==1?header:header+" ("+(page+1)+"/"+pages+")");
            foreach(var tab in tabs){var text=tab.button.GetComponentInChildren<TextMeshProUGUI>(true);tab.button.customColors=true;tab.button.colorNormal=tab.view==view?new Color(1f,.84f,.42f):new Color(.7f,.76f,.82f);tab.button.colorHover=Color.white;tab.button.colorClick=new Color(1f,.84f,.42f);text.color=tab.button.colorNormal;}
            // Only words changed (a room's clock, a name, a percentage): the rows stay and their text is rewritten, so the
            // button under the pointer is not taken away a second after it was reached. Anything else rebuilds the page.
            var onPage=lines.Take(pinned).Concat(lines.Skip(first).Take(count)).ToList();
            string shape=view+"|"+page+"|"+pages+"|"+inline+"|"+pinned+"|"+confirming+"|"+string.Join(";",onPage.Select(l=>(l.text=="@screen-timeline"?"@":ScreenConsole.Poster(l.text)!=null?"P"+l.text:"")+string.Join(",",l.buttons.Select(x=>x.label))));
            if(!force&&shape==rowShape&&rowTexts.Count==onPage.Count)
            {
                for(int i=0;i<onPage.Count;i++)if(rowTexts[i]&&rowTexts[i].text!=onPage[i].text)rowTexts[i].text=onPage[i].text;
                // The buttons keep their place; what they do is the new line's (the same labels, the newest values).
                for(int i=0;i<onPage.Count;i++){var row=rowButtons[i];for(int k=0;k<row.Count&&k<onPage[i].buttons.Length;k++){var e=onPage[i].buttons[onPage[i].buttons.Length-1-k];var ui=row[k].GetComponent<Button>();ui.onClick=new Button.ButtonClickedEvent();ui.onClick.AddListener(e.action);}}
                if(inline&&inlineRow)inlineRow.text="Страница "+(page+1)+" из "+pages;
            }
            else
            {
            foreach(var row in rows)if(row){row.SetActive(false);Destroy(row);}
            rows.Clear();rowTexts.Clear();rowButtons.Clear();timeline=null;live=null;liveText=null;rowShape=shape;inlineRow=null;
            liveText=freshLive;
            int index=0;rowOffset=0;
            for(int i=0;i<pinned;i++){var line=lines[i];var label=Row(area,index++,line.text,line.buttons);rowTexts.Add(label);if(i==liveRow)live=label;}
            foreach(var line in lines.Skip(first).Take(count)){var label=Row(area,index,line.text,line.buttons);rowTexts.Add(label);if(first+index-pinned==liveRow)live=label;index++;}
            if(inline)inlineRow=Row(area,capacity,"Страница "+(page+1)+" из "+pages,pages>2?new (string,UnityAction)[]{("←",()=>Turn(-1)),("Далее",()=>Turn(1))}:new (string,UnityAction)[]{("Далее",()=>Turn(1))});
            rowButtons.RemoveRange(onPage.Count,rowButtons.Count-onPage.Count);
            }
            // Bottom row: Back (the page's own button), then the page turns where the view pages, then what the view needs.
            // The order is the same on every tab: back, ← page, page →, the view's own (and destructive) action last.
            bool turns=pages>1&&!inline;
            Bottom(more,turns?"← Страница":null,()=>Turn(-1));
            if(view==View.Rooms)Bottom(second,teams.Length==0?null:"Старт: "+TeamLabel(teams,team),()=>{team=NextTeam(teams,team);Refresh(true);});
            // «Сбросить очки» (2.25, owner): nothing else clears points or records. Two scopes, each with its own «Точно?».
            else if(view==View.Scores)Bottom(second,confirming=="scores"?"Точно?":"Сбросить очки",()=>Confirmed("scores","сбросить очки всех игроков (рекорды комнат останутся)",()=>Do(new JObject{{"do","scores_reset"},{"records",false}})));
            else Bottom(second,turns?"Страница →":media&&!ScreenConsole.OnScreen&&ScreenConsole.CanControl&&ScreenConsole.HasShowable(view==View.Films)?"Показать первое":null,turns?(UnityAction)(()=>Turn(1)):ScreenConsole.Next);
            if(view==View.Camera)Bottom(third,null,null);
            // Players: everybody who has wandered off (not playing a room, not in the hall) comes back to the hall.
            else if(view==View.Players)Bottom(third,confirming=="gather"?"Точно?":"Собрать всех в зал",()=>Confirmed("gather","вернуть в зал всех, кто не в комнате квеста",()=>Do(new JObject{{"do","gather"}})));
            else if(media)Bottom(third,ScreenConsole.OnScreen?(confirming=="screenoff"?"Точно?":"Снять с экрана"):null,()=>Confirmed("screenoff","снять видео с экрана сцены",ScreenConsole.Stop));
            // Teams: the whole evening again (rooms stop, everybody to the hall, teams and the clock cleared), reachable on every page.
            else if(view==View.Teams)Bottom(third,confirming=="reset"?"Точно?":"Сброс вечера",()=>Confirmed("reset","сбросить вечер: комнаты остановятся, команды и часы обнулятся, все вернутся в зал",()=>Do(new JObject{{"do","reset"}})));
            else Bottom(third,view==View.Rooms?(confirming=="finale"?"Точно?":"Полночь"):null,()=>Confirmed("finale","пробить полночь — финал вечера",()=>Do(new JObject{{"do","finale"}})));
            LayBottom();
            popup.GetComponent<MenuPage>().WireVerticalNavigation();
        }
        // The game's own text prompt, on top of this page; confirming returns here.
        /// Set one player's points (0..9999) by typing them.
        static void SetScore(int actor,string name,int now)
        {
            MenuManager.instance.PagePopUpTextInput("Очки: "+name,null,Color.white,"Очки: "+name,null,now.ToString(),"Готово",null,false,4,true,text=>{if(int.TryParse((text??"").Trim(),out int points)&&points>=0&&points<=9999)Do(new JObject{{"do","score_set"},{"actor",actor},{"points",points}});},null);
        }
        static void Rename(int team,string current)
        {
            MenuManager.instance.PagePopUpTextInput("Название команды "+team,null,Color.white,"Название команды "+team,null,current??"","Готово",null,false,24,true,text=>Do(new JObject{{"do","rename"},{"team",team},{"name",(text??"").Trim()}}),null);
            var prompt=MenuPagePopUpTextInput.instance;if(!prompt||!prompt.backButton)return;
            foreach(var localizer in prompt.backButton.GetComponentsInChildren<LocalizationChangedEvent>(true))DestroyImmediate(localizer);
            prompt.backButton.buttonTextString="Назад";prompt.backButton.GetComponentInChildren<TextMeshProUGUI>(true).text="Назад";
        }
        static int TeamOf(JObject[] teams,int actor){foreach(var t in teams)if(((JArray)t["members"]).Any(m=>(int)m==actor))return (int)t["id"];return 0;}
        static int NextTeam(JObject[] teams,int current){if(teams.Length==0)return 1;var ids=teams.Select(t=>(int)t["id"]).OrderBy(x=>x).ToArray();int at=Array.IndexOf(ids,current);return ids[(at+1)%ids.Length];}
        static string TeamLabel(JObject[] teams,int id){string name=(string)teams.FirstOrDefault(t=>(int)t["id"]==id)?["name"];return string.IsNullOrEmpty(name)?"команда "+id:name;}
        float rowOffset;
        TextMeshProUGUI Row(RectTransform area,int index,string text,(string label,UnityAction action)[] buttons)
        {
            var row=new GameObject("Quest row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);var made=new List<MenuButton>();rowButtons.Add(made);
            var rect=(RectTransform)row.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1f);float rowHeight=view==View.Films&&ScreenConsole.Poster(text)!=null?36f:RowHeight;rect.sizeDelta=new Vector2(area.rect.width,rowHeight);rect.anchoredPosition=new Vector2(0,-rowOffset-rowHeight/2);rowOffset+=rowHeight;
            if(text=="@screen-timeline"){
                timeline=row.AddComponent<ScreenTimeline>();timeline.Build(popup.bodyTextMesh.font);return null;
            }
            var shade=new GameObject("Row shade",typeof(RectTransform),typeof(Image));shade.transform.SetParent(row.transform,false);var shadeRect=(RectTransform)shade.transform;shadeRect.anchorMin=Vector2.zero;shadeRect.anchorMax=Vector2.one;shadeRect.offsetMin=shadeRect.offsetMax=Vector2.zero;var image=shade.GetComponent<Image>();image.color=new Color(.6f,.72f,.9f,index%2==0?.055f:.02f);image.raycastTarget=false;
            var label=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();label.transform.SetParent(row.transform,false);
            var body=popup.bodyTextMesh;label.font=body.font;label.fontSize=15;label.color=new Color(.87f,.90f,.92f,1);label.raycastTarget=false;label.richText=false;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;label.alignment=TextAlignmentOptions.MidlineLeft;label.text=text;
            // What is live stands out: the operator on air, the video playing, the light scene that is on.
            if(text.StartsWith("ЭКРАН СЦЕНЫ: В ЭФИРЕ"))label.color=new Color(1f,.45f,.38f,1);else if(text.StartsWith("▶ "))label.color=new Color(1f,.84f,.42f,1);
            const float scale=.62f;float right=0;
            // Buttons sit at the right end of the row, right to left; the text takes what is left.
            foreach(var entry in Enumerable.Reverse(buttons))
            {
                var button=Instantiate(template,row.transform,false);button.maxWidth=float.PositiveInfinity;CabaretPauseMenu.SetAction(button,entry.label,entry.action);made.Add(button);
                var b=(RectTransform)button.transform;b.localScale=Vector3.one*scale;float width=CabaretPauseMenu.Fit(button,type)*scale;
                CabaretPauseMenu.Pin(b,new Vector3(area.rect.width/2-right-(1-b.pivot.x)*width,(b.pivot.y-.5f)*b.sizeDelta.y*scale,0));
                right+=width+12;
            }
            // Taller than the row: a glyph from a fallback font (the dash) is higher than the line and would otherwise count as overflow and cut the text.
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=new Vector2(8,-12);label.rectTransform.offsetMax=new Vector2(-right-6,12);
            string poster=view==View.Films?ScreenConsole.Poster(text):null;
            if(poster!=null){
                var picture=new GameObject("Film poster",typeof(RectTransform),typeof(RawImage),typeof(FilmPoster));picture.transform.SetParent(row.transform,false);
                var pr=(RectTransform)picture.transform;pr.anchorMin=pr.anchorMax=new Vector2(0,.5f);pr.pivot=new Vector2(0,.5f);pr.sizeDelta=new Vector2(22,32);pr.anchoredPosition=new Vector2(8,0);
                var raw=picture.GetComponent<RawImage>();raw.color=new Color(.2f,.22f,.25f);raw.raycastTarget=false;label.rectTransform.offsetMin=new Vector2(40,-12);
                picture.GetComponent<FilmPoster>().Load(poster);
            }
            return label;
        }
    }
}
