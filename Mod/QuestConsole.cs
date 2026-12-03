using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
namespace StarlightCabaret
{
    // The host's control desk and the operator's camera list, built from the
    // game's own pop-up page and menu buttons so they look and navigate like the
    // rest of the menu. Opened from the pause menu (Esc) by a player who has the
    // role; the server checks the role again on every command.
    internal sealed class QuestConsole : MonoBehaviour
    {
        enum View{Rooms,Teams,Players,Scores,Camera}
        static readonly HarmonyLib.AccessTools.FieldRef<MenuPage,MenuPage> Under=HarmonyLib.AccessTools.FieldRefAccess<MenuPage,MenuPage>("pageUnderThisPage");
        MenuPagePopUp popup;MenuButton template,more,second,third;RectTransform list;TextMeshProUGUI notice;float opened,type;CanvasGroup beneath;float beneathAlpha;Vector3 buttonsHome;
        View view;int page,team=1,size=4,hide=3;string signature;float nextRefresh,confirmUntil;string confirming;
        readonly List<GameObject> rows=new List<GameObject>();
        // The pop-up page is laid out for one sentence. A control desk needs a full list, so the
        // header goes up, the buttons go down and twelve compact rows take the middle of the screen
        // (menu units: the menu canvas is about 667 by 375).
        const float RowHeight=21f,ListWidth=430f,HeaderUp=66f,ListUp=70f,ButtonsDown=96f;const int Capacity=12;
        internal static void Open(string role)
        {
            bool host=role=="host";
            MenuManager.instance.PagePopUp(host?"Квест":"Камера",Color.white,"","Назад",false);
            var popup=MenuPagePopUp.instance;var console=popup.gameObject.AddComponent<QuestConsole>();
            console.popup=popup;console.template=popup.okButton;console.view=host?View.Rooms:View.Camera;
            console.Arrange();
            console.Refresh(true);
        }
        void Arrange()
        {
            var pageRoot=popup.GetComponent<MenuPage>();var area=popup.bodyTextMesh.rectTransform;
            list=new GameObject("Quest list",typeof(RectTransform)).GetComponent<RectTransform>();list.SetParent(area,false);
            list.anchorMin=list.anchorMax=new Vector2(.5f,1f);list.pivot=new Vector2(.5f,1f);list.sizeDelta=new Vector2(ListWidth,Capacity*RowHeight);list.anchoredPosition=new Vector2(0,ListUp);
            // A one-sentence pop-up can afford a huge title; over a list it would cover the first row.
            var title=pageRoot.menuHeader;title.rectTransform.anchoredPosition+=Vector2.up*HeaderUp;title.enableAutoSizing=false;title.fontSize*=.62f;title.textWrappingMode=TextWrappingModes.NoWrap;
            buttonsHome=popup.okButton.transform.localPosition+Vector3.down*ButtonsDown;
            var sample=popup.okButton.GetComponentInChildren<TextMeshProUGUI>(true);type=sample.enableAutoSizing?sample.fontSizeMax:sample.fontSize;
            more=Instantiate(popup.okButton,popup.okButton.transform.parent,false);second=Instantiate(popup.okButton,popup.okButton.transform.parent,false);third=Instantiate(popup.okButton,popup.okButton.transform.parent,false);
            // The stock button shrinks a long label into a fixed width; here every label keeps the same size.
            foreach(var b in new[]{popup.okButton,more,second,third})b.maxWidth=float.PositiveInfinity;
            // Why a command did nothing, in words, under the list.
            notice=new GameObject("Quest notice",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();notice.transform.SetParent(list,false);
            notice.font=popup.bodyTextMesh.font;notice.fontSize=14;notice.color=new Color(1f,.55f,.4f,1);notice.raycastTarget=false;notice.richText=false;notice.alignment=TextAlignmentOptions.Center;notice.textWrappingMode=TextWrappingModes.NoWrap;notice.text="";
            notice.rectTransform.anchorMin=new Vector2(0,0);notice.rectTransform.anchorMax=new Vector2(1,0);notice.rectTransform.pivot=new Vector2(.5f,1);notice.rectTransform.sizeDelta=new Vector2(0,18);notice.rectTransform.anchoredPosition=new Vector2(0,-3);
            opened=Time.unscaledTime;
            // The page underneath is only dimmed by the game; a full list over it would be unreadable.
            var under=Under(pageRoot);beneath=under?under.GetComponent<CanvasGroup>():null;
            if(beneath){beneathAlpha=beneath.alpha;beneath.alpha=0;}
        }
        void OnDestroy(){if(beneath)beneath.alpha=beneathAlpha;}
        static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        static void Role(string action,int actor)=>NativeCabaretClient.QuestAction(new JObject{{"action",action},{"actor",actor}});
        static string Refusal(string code)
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
                case "operator_required":return "Нужна роль оператора";
                case "target_not_joined":case "not_joined":return "Игрок уже вышел";
                default:return "Сервер отказал: "+code;
            }
        }
        static string Clock(int seconds)=>(seconds/60)+":"+(seconds%60).ToString("00");
        static string Name(int actor){string name=NativeCabaretClient.NameFor(actor);return string.IsNullOrWhiteSpace(name)?"Игрок "+actor:name;}
        void Update()
        {
            if(!popup)return;
            if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.35f;Refresh(false);}
            float since=Time.unscaledTime-NativeCabaretClient.LastErrorAt;
            string say=NativeCabaretClient.LastErrorAt>opened&&since<5?Refusal(NativeCabaretClient.LastError):"";
            if(notice&&notice.text!=say)notice.text=say;
        }
        // A destructive command asks once more on the same button instead of opening another page.
        void Confirmed(string key,Action action){if(confirming==key&&Time.unscaledTime<confirmUntil){confirming=null;action();}else{confirming=key;confirmUntil=Time.unscaledTime+3;}Refresh(true);}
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
            const float gap=22f;float total=shown.Sum(r=>r.sizeDelta.x)+gap*(shown.Length-1),x=buttonsHome.x-total/2;
            foreach(var r in shown){CabaretPauseMenu.Pin(r,new Vector3(x+r.pivot.x*r.sizeDelta.x,buttonsHome.y,buttonsHome.z));x+=r.sizeDelta.x+gap;}
        }
        void Refresh(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var world=NativeCabaretClient.World;
            if(quest==null||defs==null||world==null){popup.bodyTextMesh.text="Квест недоступен на этом сервере";return;}
            var players=((JArray)world["players"]).Cast<JObject>().ToArray();var teams=((JArray)quest["teams"]).Cast<JObject>().ToArray();
            if(teams.Length>0&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];
            string now=view+"|"+page+"|"+team+"|"+size+"|"+hide+"|"+confirming+"|"+quest.ToString(Newtonsoft.Json.Formatting.None).GetHashCode()+"|"+string.Join(",",players.Select(p=>(int)p["actor"]+":"+(string)p["role"]?["kind"]+":"+p["role"]?["follow"]));
            if(!force&&now==signature)return;signature=now;
            foreach(var row in rows)if(row){row.SetActive(false);Destroy(row);}
            rows.Clear();popup.bodyTextMesh.text="";
            var area=list;int capacity=Capacity;
            var lines=new List<(string text,(string label,UnityAction action)[] buttons)>();
            string header;
            switch(view)
            {
                case View.Rooms:
                    header="Комнаты · "+(int)quest["minutes"]+"/"+((int?)defs["goal"]??12);
                    var runs=(JArray)quest["rooms"];var roomDefs=(JArray)defs["rooms"];
                    for(int i=0;i<roomDefs.Count&&i<runs.Count;i++)
                    {
                        string id=(string)roomDefs[i]["id"],title=(string)roomDefs[i]["title"];var run=(JObject)runs[i];int playing=(int?)run["team"]??0;
                        int least=(int?)roomDefs[i]["min"]??1;
                        if(playing==0)lines.Add((title+" — свободна"+(least>1?" · от "+least+" игроков":""),new (string,UnityAction)[]{("Старт",()=>Do(new JObject{{"do","start"},{"team",team},{"room",id}}))}));
                        else lines.Add((title+" — "+TeamLabel(teams,playing)+" · "+Clock((int?)run["remaining"]??0)+" · ош. "+((int?)run["mistakes"]??0),new (string,UnityAction)[]{("Подсказка",()=>Do(new JObject{{"do","hint"},{"room",id}})),(confirming=="skip"+id?"Точно?":"Пропуск",()=>Confirmed("skip"+id,()=>Do(new JObject{{"do","skip"},{"room",id}})))}));
                    }
                    break;
                case View.Teams:
                    header="Команды";
                    lines.Add(("Раздать гостей по "+size,new (string,UnityAction)[]{("−",()=>{size=Mathf.Max(1,size-1);Refresh(true);}),("+",()=>{size=Mathf.Min(8,size+1);Refresh(true);}),(confirming=="deal"?"Точно?":"Раздать",()=>Confirmed("deal",()=>Do(new JObject{{"do","deal"},{"size",size}})))}));
                    foreach(var t in teams)
                    {
                        int id=(int)t["id"];string place=(string)t["place"];string where=place=="hall"?"зал":place=="train"?"поезд":((JArray)defs["rooms"]).FirstOrDefault(r=>(string)r["id"]==place)?["title"]?.ToString()??place;
                        lines.Add((TeamLabel(teams,id)+" ("+((JArray)t["members"]).Count+") · "+where,new (string,UnityAction)[]{("Имя",()=>Rename(id,(string)t["name"])),("В зал",()=>Do(new JObject{{"do","send"},{"team",id},{"place","hall"}})),("На поезд",()=>Do(new JObject{{"do","send"},{"team",id},{"place","train"}}))}));
                    }
                    var results=(JArray)quest["results"];
                    foreach(var r in results.Reverse().Take(3))lines.Add(("  "+TeamLabel(teams,(int)r["team"])+" · "+(((JArray)defs["rooms"]).FirstOrDefault(x=>(string)x["id"]==(string)r["room"])?["title"])+" · "+((string)r["outcome"]=="solved"?"решено":(string)r["outcome"]=="timeout"?"время":"пропуск")+" · "+Clock((int)r["seconds"]),Array.Empty<(string,UnityAction)>()));
                    break;
                case View.Players:
                    header="Игроки";
                    foreach(var p in players.OrderBy(p=>(int)p["actor"]))
                    {
                        int actor=(int)p["actor"];string role=(string)p["role"]?["kind"]??"guest";int current=TeamOf(teams,actor);
                        string tag=role=="guest"?(current==0?"без команды":"команда "+current):role=="host"?"ведущий":role=="operator"?"оператор":"диджей";
                        lines.Add((Name(actor)+" — "+tag,new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","assign"},{"actor",actor},{"team",Mathf.Max(0,current-1)}})),("+",()=>Do(new JObject{{"do","assign"},{"actor",actor},{"team",Mathf.Min(8,current+1)}}))}));
                    }
                    break;
                case View.Scores:
                {
                    header="Очки";var hunt=quest["hunt"] as JObject;bool running=hunt!=null&&(bool?)hunt["running"]==true;bool board=(bool?)quest["board"]==true;
                    if(defs["hunt"]==null)lines.Add(("Этот сервер ещё не умеет вести очки",Array.Empty<(string,UnityAction)>()));
                    else
                    {
                        if(running)lines.Add(("Поиск: "+QuestRooms.HuntKind(hunt).name+" · найдено "+((JArray)hunt["found"]).Count+" из "+(int)hunt["count"]+" · "+Clock((int?)hunt["remaining"]??0),new (string,UnityAction)[]{("Подсказка",()=>Do(new JObject{{"do","hunt_hint"}})),(confirming=="huntstop"?"Точно?":"Стоп",()=>Confirmed("huntstop",()=>Do(new JObject{{"do","hunt_stop"}})))}));
                        else lines.Add(("Поиск предмета · спрятать "+hide,new (string,UnityAction)[]{("−",()=>{hide=Mathf.Max(1,hide-1);Refresh(true);}),("+",()=>{hide=Mathf.Min(8,hide+1);Refresh(true);}),("Спрятать",()=>Do(new JObject{{"do","hunt"},{"count",hide}}))}));
                        lines.Add(("Экран сцены: очки "+(board?"показаны":"скрыты"),new (string,UnityAction)[]{(board?"Убрать":"Показать",()=>Do(new JObject{{"do","board"},{"show",!board}}))}));
                        int rank=0;
                        foreach(var entry in (JArray)quest["scores"])
                        {
                            int actor=(int)entry["actor"];rank++;string name=(string)entry["name"];if(string.IsNullOrWhiteSpace(name))name="Игрок "+actor;
                            lines.Add((rank+". "+name+" — "+(int)entry["points"]+" оч. · находок "+(int)entry["finds"]+" · комнат "+(int)entry["rooms"]+((bool?)entry["here"]==false?" · вышел":""),new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",-1}})),("+",()=>Do(new JObject{{"do","score"},{"actor",actor},{"delta",1}}))}));
                        }
                    }
                    break;
                }
                default:
                    header="Камера";int me=CabaretNetwork.Actor;int following=(int?)StageRoles.Mine?["role"]?["follow"]??0;
                    lines.Add((following==0?"Свободный полёт":"Слежу за: "+Name(following),following==0?Array.Empty<(string,UnityAction)>():new (string,UnityAction)[]{("Отпустить",()=>Role("role_follow",0))}));
                    foreach(var p in players.OrderBy(p=>(int)p["actor"]))
                    {
                        int actor=(int)p["actor"];if(actor==me)continue;int current=TeamOf(teams,actor);
                        string where=p["wing"]!=null&&p["wing"].Type==JTokenType.Integer?(string)((JArray)defs["rooms"])[(int)p["wing"]]["title"]:"усадьба";
                        lines.Add((Name(actor)+(current>0?" · к"+current:"")+" · "+where,new (string,UnityAction)[]{("К нему",()=>Role("role_goto",actor)),("Следить",()=>Role("role_follow",actor))}));
                    }
                    break;
            }
            // The rooms view has no bottom button to spare, so its page turn is the last row of the list.
            bool inline=(view==View.Rooms||view==View.Scores)&&lines.Count>capacity;if(inline)capacity--;
            int pages=Mathf.Max(1,Mathf.CeilToInt((float)lines.Count/capacity));page%=pages;
            popup.GetComponent<MenuPage>().menuHeader.text=pages==1?header:header+" ("+(page+1)+"/"+pages+")";
            int index=0;
            foreach(var line in lines.Skip(page*capacity).Take(capacity))Row(area,index++,line.text,line.buttons);
            if(inline)Row(area,capacity,"Страница "+(page+1)+" из "+pages,new (string,UnityAction)[]{("Далее",()=>{page++;Refresh(true);})});
            // Bottom row: Back (the page's own button), the next view, and what the view needs.
            if(view==View.Camera){Bottom(more,pages>1?"Далее":null,()=>{page++;Refresh(true);});Bottom(second,null,null);Bottom(third,null,null);}
            else
            {
                Bottom(more,view==View.Rooms?"Команды":view==View.Teams?"Игроки":view==View.Players?"Очки":"Комнаты",()=>{view=view==View.Rooms?View.Teams:view==View.Teams?View.Players:view==View.Players?View.Scores:View.Rooms;page=0;Refresh(true);});
                // Rooms: which team the start buttons send, and midnight. Teams: reset. Players: next page.
                if(view==View.Rooms)Bottom(second,teams.Length==0?null:"Играет: "+TeamLabel(teams,team),()=>{team=NextTeam(teams,team);Refresh(true);});
                else if(view==View.Scores)Bottom(second,confirming=="scores"?"Точно?":"Обнулить",()=>Confirmed("scores",()=>Do(new JObject{{"do","scores_reset"}})));
                else Bottom(second,pages>1?"Далее":view==View.Teams?(confirming=="reset"?"Точно?":"Сброс"):null,pages>1?(UnityAction)(()=>{page++;Refresh(true);}):()=>Confirmed("reset",()=>Do(new JObject{{"do","reset"}})));
                Bottom(third,view==View.Rooms?(confirming=="finale"?"Точно?":"Полночь"):null,()=>Confirmed("finale",()=>Do(new JObject{{"do","finale"}})));
            }
            LayBottom();
            popup.GetComponent<MenuPage>().WireVerticalNavigation();
        }
        // The game's own text prompt, on top of this page; confirming returns here.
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
        void Row(RectTransform area,int index,string text,(string label,UnityAction action)[] buttons)
        {
            var row=new GameObject("Quest row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);
            var rect=(RectTransform)row.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1f);rect.sizeDelta=new Vector2(area.rect.width,RowHeight);rect.anchoredPosition=new Vector2(0,-(index+.5f)*RowHeight);
            var label=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();label.transform.SetParent(row.transform,false);
            var body=popup.bodyTextMesh;label.font=body.font;label.fontSize=15;label.color=new Color(.87f,.90f,.92f,1);label.raycastTarget=false;label.richText=false;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;label.alignment=TextAlignmentOptions.MidlineLeft;label.text=text;
            const float scale=.62f;float right=0;
            // Buttons sit at the right end of the row, right to left; the text takes what is left.
            foreach(var entry in buttons.Reverse())
            {
                var button=Instantiate(template,row.transform,false);button.maxWidth=float.PositiveInfinity;CabaretPauseMenu.SetAction(button,entry.label,entry.action);
                var b=(RectTransform)button.transform;b.localScale=Vector3.one*scale;float width=CabaretPauseMenu.Fit(button,type)*scale;
                CabaretPauseMenu.Pin(b,new Vector3(area.rect.width/2-right-(1-b.pivot.x)*width,(b.pivot.y-.5f)*b.sizeDelta.y*scale,0));
                right+=width+12;
            }
            // Taller than the row: a glyph from a fallback font (the dash) is higher than the line and would otherwise count as overflow and cut the text.
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=new Vector2(0,-12);label.rectTransform.offsetMax=new Vector2(-right-6,12);
        }
    }
}
