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
        enum View{Rooms,Teams,Players,Camera}
        MenuPagePopUp popup;MenuButton template,more,second,third;View view;int page,team=1,size=4;string signature;float nextRefresh,confirmUntil;string confirming;
        readonly List<GameObject> rows=new List<GameObject>();
        const float RowHeight=30f;
        internal static void Open(string role)
        {
            bool host=role=="host";
            MenuManager.instance.PagePopUp(host?"Квест":"Камера",Color.white,"","Назад",false);
            var popup=MenuPagePopUp.instance;var console=popup.gameObject.AddComponent<QuestConsole>();
            console.popup=popup;console.template=popup.okButton;console.view=host?View.Rooms:View.Camera;
            console.more=console.Extra(1);console.second=console.Extra(2);console.third=console.Extra(3);
            console.Refresh(true);
        }
        MenuButton Extra(int slot)
        {
            var button=Instantiate(popup.okButton,popup.okButton.transform.parent,false);
            ((RectTransform)button.transform).anchoredPosition+=Vector2.right*(((RectTransform)popup.okButton.transform).rect.width+12f)*slot;
            return button;
        }
        static void Do(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        static void Role(string action,int actor)=>NativeCabaretClient.QuestAction(new JObject{{"action",action},{"actor",actor}});
        static string Clock(int seconds)=>(seconds/60)+":"+(seconds%60).ToString("00");
        static string Name(int actor){string name=NativeCabaretClient.NameFor(actor);return string.IsNullOrWhiteSpace(name)?"Игрок "+actor:name;}
        void Update()
        {
            if(!popup)return;
            if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.35f;Refresh(false);}
        }
        // A destructive command asks once more on the same button instead of opening another page.
        void Confirmed(string key,Action action){if(confirming==key&&Time.unscaledTime<confirmUntil){confirming=null;action();}else{confirming=key;confirmUntil=Time.unscaledTime+3;}Refresh(true);}
        void Bottom(MenuButton button,string label,UnityAction action)
        {
            bool shown=label!=null;button.gameObject.SetActive(shown);var element=button.GetComponent<MenuSelectableElement>();if(element)element.interactable=shown;
            if(shown)CabaretPauseMenu.SetAction(button,label,action);
        }
        void Refresh(bool force)
        {
            var quest=NativeCabaretClient.Quest;var defs=NativeCabaretClient.QuestDefs;var world=NativeCabaretClient.World;
            if(quest==null||defs==null||world==null){popup.bodyTextMesh.text="Квест недоступен на этом сервере";return;}
            var players=((JArray)world["players"]).Cast<JObject>().ToArray();var teams=((JArray)quest["teams"]).Cast<JObject>().ToArray();
            if(teams.Length>0&&teams.All(t=>(int)t["id"]!=team))team=(int)teams[0]["id"];
            string now=view+"|"+page+"|"+team+"|"+size+"|"+confirming+"|"+quest.ToString(Newtonsoft.Json.Formatting.None).GetHashCode()+"|"+string.Join(",",players.Select(p=>(int)p["actor"]+":"+(string)p["role"]?["kind"]+":"+p["role"]?["follow"]));
            if(!force&&now==signature)return;signature=now;
            foreach(var row in rows)if(row){row.SetActive(false);Destroy(row);}
            rows.Clear();popup.bodyTextMesh.text="";
            var area=popup.bodyTextMesh.rectTransform;int capacity=Mathf.Max(3,Mathf.FloorToInt(area.rect.height/RowHeight));
            var lines=new List<(string text,(string label,UnityAction action)[] buttons)>();
            string header;
            switch(view)
            {
                case View.Rooms:
                    header="Квест · часы "+(int)quest["minutes"]+"/"+((int?)defs["goal"]??12)+" · комнаты";
                    lines.Add(("Запускать: "+TeamLabel(teams,team),new (string,UnityAction)[]{("Другая",()=>{team=NextTeam(teams,team);Refresh(true);})}));
                    var runs=(JArray)quest["rooms"];var roomDefs=(JArray)defs["rooms"];
                    for(int i=0;i<roomDefs.Count&&i<runs.Count;i++)
                    {
                        string id=(string)roomDefs[i]["id"],title=(string)roomDefs[i]["title"];var run=(JObject)runs[i];int playing=(int?)run["team"]??0;
                        if(playing==0)lines.Add((title+" — свободна",new (string,UnityAction)[]{("Старт",()=>Do(new JObject{{"do","start"},{"team",team},{"room",id}}))}));
                        else lines.Add((title+" — "+TeamLabel(teams,playing)+" · "+Clock((int?)run["remaining"]??0)+" · ош. "+((int?)run["mistakes"]??0),new (string,UnityAction)[]{("Подсказка",()=>Do(new JObject{{"do","hint"},{"room",id}})),("Пропуск",()=>Confirmed("skip"+id,()=>Do(new JObject{{"do","skip"},{"room",id}})))}));
                    }
                    break;
                case View.Teams:
                    header="Квест · команды";
                    lines.Add(("Раздать гостей по "+size,new (string,UnityAction)[]{("−",()=>{size=Mathf.Max(1,size-1);Refresh(true);}),("+",()=>{size=Mathf.Min(8,size+1);Refresh(true);}),(confirming=="deal"?"Точно?":"Раздать",()=>Confirmed("deal",()=>Do(new JObject{{"do","deal"},{"size",size}})))}));
                    foreach(var t in teams)
                    {
                        int id=(int)t["id"];string place=(string)t["place"];string where=place=="hall"?"зал":place=="train"?"поезд":((JArray)defs["rooms"]).FirstOrDefault(r=>(string)r["id"]==place)?["title"]?.ToString()??place;
                        lines.Add((TeamLabel(teams,id)+" ("+((JArray)t["members"]).Count+") · "+where,new (string,UnityAction)[]{("В зал",()=>Do(new JObject{{"do","send"},{"team",id},{"place","hall"}})),("На поезд",()=>Do(new JObject{{"do","send"},{"team",id},{"place","train"}}))}));
                    }
                    var results=(JArray)quest["results"];
                    foreach(var r in results.Reverse().Take(4))lines.Add(("  "+TeamLabel(teams,(int)r["team"])+" · "+(((JArray)defs["rooms"]).FirstOrDefault(x=>(string)x["id"]==(string)r["room"])?["title"])+" · "+((string)r["outcome"]=="solved"?"решено":(string)r["outcome"]=="timeout"?"время":"пропуск")+" · "+Clock((int)r["seconds"]),Array.Empty<(string,UnityAction)>()));
                    break;
                case View.Players:
                    header="Квест · игроки";
                    foreach(var p in players.OrderBy(p=>(int)p["actor"]))
                    {
                        int actor=(int)p["actor"];string role=(string)p["role"]?["kind"]??"guest";int current=TeamOf(teams,actor);
                        string tag=role=="guest"?(current==0?"без команды":"команда "+current):role=="host"?"ведущий":role=="operator"?"оператор":"диджей";
                        lines.Add((Name(actor)+" — "+tag,new (string,UnityAction)[]{("−",()=>Do(new JObject{{"do","assign"},{"actor",actor},{"team",Mathf.Max(0,current-1)}})),("+",()=>Do(new JObject{{"do","assign"},{"actor",actor},{"team",Mathf.Min(8,current+1)}}))}));
                    }
                    break;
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
            int pages=Mathf.Max(1,Mathf.CeilToInt((float)lines.Count/capacity));page%=pages;
            popup.GetComponent<MenuPage>().menuHeader.text=pages==1?header:header+" ("+(page+1)+"/"+pages+")";
            int index=0;
            foreach(var line in lines.Skip(page*capacity).Take(capacity))Row(area,index++,line.text,line.buttons);
            // Bottom row: Back (the page's own button), the next view, and what the view needs.
            if(view==View.Camera){Bottom(more,pages>1?"Далее":null,()=>{page++;Refresh(true);});Bottom(second,null,null);Bottom(third,null,null);}
            else
            {
                Bottom(more,view==View.Rooms?"Команды":view==View.Teams?"Игроки":"Комнаты",()=>{view=view==View.Rooms?View.Teams:view==View.Teams?View.Players:View.Rooms;page=0;Refresh(true);});
                Bottom(second,pages>1?"Далее":view==View.Teams?(confirming=="reset"?"Точно?":"Сброс"):null,pages>1?(UnityAction)(()=>{page++;Refresh(true);}):()=>Confirmed("reset",()=>Do(new JObject{{"do","reset"}})));
                Bottom(third,view==View.Rooms?(confirming=="finale"?"Точно?":"Полночь"):null,()=>Confirmed("finale",()=>Do(new JObject{{"do","finale"}})));
            }
            popup.GetComponent<MenuPage>().WireVerticalNavigation();
        }
        static int TeamOf(JObject[] teams,int actor){foreach(var t in teams)if(((JArray)t["members"]).Any(m=>(int)m==actor))return (int)t["id"];return 0;}
        static int NextTeam(JObject[] teams,int current){if(teams.Length==0)return 1;var ids=teams.Select(t=>(int)t["id"]).OrderBy(x=>x).ToArray();int at=Array.IndexOf(ids,current);return ids[(at+1)%ids.Length];}
        static string TeamLabel(JObject[] teams,int id){string name=(string)teams.FirstOrDefault(t=>(int)t["id"]==id)?["name"];return string.IsNullOrEmpty(name)?"команда "+id:name;}
        void Row(RectTransform area,int index,string text,(string label,UnityAction action)[] buttons)
        {
            var row=new GameObject("Quest row",typeof(RectTransform));row.transform.SetParent(area,false);rows.Add(row);
            var rect=(RectTransform)row.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1f);rect.sizeDelta=new Vector2(area.rect.width,RowHeight);rect.anchoredPosition=new Vector2(0,-(index+.5f)*RowHeight);
            var label=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();label.transform.SetParent(row.transform,false);
            var body=popup.bodyTextMesh;label.font=body.font;label.fontSize=17;label.color=new Color(.87f,.90f,.92f,1);label.raycastTarget=false;label.richText=false;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;label.alignment=TextAlignmentOptions.MidlineLeft;label.text=text;
            float right=0;
            // Buttons sit at the right end of the row, right to left; the text takes what is left.
            foreach(var entry in buttons.Reverse())
            {
                var button=Instantiate(template,row.transform,false);CabaretPauseMenu.SetAction(button,entry.label,entry.action);
                var b=(RectTransform)button.transform;b.anchorMin=b.anchorMax=new Vector2(1,.5f);b.pivot=new Vector2(1,.5f);b.localScale=Vector3.one*.72f;b.anchoredPosition=new Vector2(-right,0);
                right+=b.rect.width*.72f+8;
            }
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=Vector2.zero;label.rectTransform.offsetMax=new Vector2(-right-6,0);
        }
    }
}
