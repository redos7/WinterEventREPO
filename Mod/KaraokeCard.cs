using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    /// (2.31) Esc → «Караоке» for everybody on a world with karaoke: the host's song list with «Хочу спеть» on each, where
    /// I am in the queue (waiting for the host, or let on), «Передумал», and who sings now. The host lets people on at the
    /// desk; nobody pastes their own link here.
    internal sealed class KaraokeCard:MonoBehaviour
    {
        const float W=560,H=340,Top=34,Foot=H-30;
        MenuPagePopUp popup;MenuPage page;DeskKit kit;RectTransform layer;DeskRows songs;TextMeshProUGUI title,mine,now,keys;MenuButton withdraw,back;float nextRefresh;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> CurrentPage=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        internal static void Open()
        {
            MenuManager.instance.PagePopUp(L.T("Караоке"),Color.white,"",L.T("Назад"),false);
            var popup=MenuPagePopUp.instance;var card=popup.gameObject.AddComponent<KaraokeCard>();card.popup=popup;card.Arrange();card.Refresh();
        }
        void Arrange()
        {
            page=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(page);
            kit=new DeskKit(page,popup.okButton,popup.bodyTextMesh.font);popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var panel=popup.transform.Find("Panel") as RectTransform;
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            var header=page.menuHeader;header.transform.localScale=Vector3.zero;
            layer=new GameObject("Karaoke card",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=layer.pivot=new Vector2(.5f,.5f);layer.sizeDelta=new Vector2(W,H);layer.pivot=new Vector2(0,1);layer.anchoredPosition=new Vector2(-W/2,H/2);
            title=kit.Text("Card title",layer,16,17,W-32,20,21,Color.white);title.font=header.font;title.text=L.T("КАРАОКЕ");
            now=kit.Text("Card now",layer,16,Top+12,W-32,14,12.5f,DeskKit.Ink);
            mine=kit.Text("Card mine",layer,16,Top+30,W-150,14,12.5f,new Color(1f,.92f,.75f));
            withdraw=kit.Button(layer,L.T("Передумал"),()=>Karaoke.Send(new JObject{{"op","withdraw"}}),.46f);kit.Place(withdraw,W-110,Top+30);
            DeskKit.Box("Split",layer,16,Top+44,W-32,1,DeskKit.Line);
            songs=new DeskRows(kit,layer,"Karaoke card songs",14,Top+52,W-28,10,19,11,.46f){Empty=L.T("Ведущий ещё не составил список песен")};
            keys=kit.Text("Card keys",layer,16,Foot-12,W-32,12,10.5f,DeskKit.Dim);keys.text=L.T("Пока кто-то поёт: B — аплодисменты, V — «браво!». После песни: 1–5 — оценка. Поют в наушниках.");
            back=popup.okButton;back.transform.SetParent(layer,false);back.maxWidth=float.PositiveInfinity;back.transform.localScale=Vector3.one*.74f;kit.Place(back,16,Foot+14);
        }
        void Update()
        {
            if(!popup||!MenuManager.instance||CurrentPage(MenuManager.instance)!=page)return;
            songs.Frame();
            if(!DeskKit.Held&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.3f;Refresh();}
        }
        void Refresh()
        {
            var k=Karaoke.State;if(k==null){DeskKit.Say(now,L.T("Этот сервер ещё не умеет караоке"));songs.Set(new List<DeskRows.Item>());DeskKit.Show(withdraw,false);return;}
            var asks=(k["asks"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();int me=Karaoke.Me;
            int at=asks.FindIndex(a=>(int?)a["actor"]==me);var my=at>=0?asks[at]:null;
            var run=Karaoke.Run;string phase=Karaoke.Phase;
            DeskKit.Say(now,run==null?L.T("Сейчас никто не поёт"):(Karaoke.IAmSinger?L.T("Ваша очередь: "):"<color=#ffd76a>"+(string)run["name"]+"</color> · ")+"«"+Karaoke.Title(Karaoke.RunSong)+"» · "+(phase=="called"?L.T("на сцену"):phase=="singing"?L.T("поёт"):phase=="voting"?L.T("голосование"):L.T("итог")));
            DeskKit.Say(mine,my==null?L.T("Выберите песню — ведущий решит, кто поёт"):L.T("Вы записаны: «")+Karaoke.Title(Karaoke.Song((int?)my["song"]??0))+L.T("» · ")+(at+1)+L.T("-й в очереди · ")+((bool?)my["ok"]==true?L.T("ведущий пустил"):L.T("ждём ответа ведущего")));
            DeskKit.Show(withdraw,my!=null);
            var rows=new List<DeskRows.Item>();int n=0;
            foreach(var s in (k["songs"] as JArray)?.OfType<JObject>()??Enumerable.Empty<JObject>())
            {
                int id=(int)s["id"];n++;bool chosen=(int?)my?["song"]==id;bool notes=s["notes"] is JObject;
                rows.Add(new DeskRows.Item{Key="s"+id,Text=n+". "+Karaoke.Title(s)+"  <color=#aab4c4><size=85%>"+((string)s["source"]=="vk"?"VK":"YouTube")+(notes?L.T(" · по нотам"):"")+"</size></color>",Selected=chosen,
                    Buttons=new(string,UnityEngine.Events.UnityAction)[]{(chosen?L.T("Записан"):L.T("Хочу спеть"),()=>{if(!chosen)Karaoke.Send(new JObject{{"op","ask"},{"song",id}});})}});
            }
            songs.Set(rows);
        }
    }
}
