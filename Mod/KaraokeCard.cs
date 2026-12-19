using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// (2.31) Esc → «Караоке» for everybody on a world with karaoke: the host's song list with «Хочу спеть» on each, where
    /// I am in the queue (waiting for the host, or let on), «Передумал», and who sings now. The host lets people on at the
    /// desk; nobody pastes their own link here. (2.30.3) On the estate's panel: a gold-ruled header, my place as a status
    /// badge, the songs as rows with their source badge and one state button of fixed width, the keys as key caps.
    internal sealed class KaraokeCard:MonoBehaviour
    {
        const float W=560,H=340,Top=34,Foot=H-30;
        MenuPagePopUp popup;MenuPage page;DeskKit kit;RectTransform layer;KRows songs;TextMeshProUGUI title,now;KBadge mine,nowBadge;KPlate withdraw;MenuButton back;DeskPlate backPlate;float nextRefresh;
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
            // The estate's panel: near-black wine, a gold rule on top and under the header.
            KUi.Framed("Card plate",layer,0,0,W,H,KUi.Panel,new Color(.32f,.26f,.20f,1));DeskKit.Box("Card rule",layer,0,0,W,3,KUi.PanelEdge);
            title=kit.Text("Card title",layer,16,19,200,20,21,Color.white);title.font=header.font;title.text=L.T("КАРАОКЕ");
            nowBadge=new KBadge(kit,layer,"Card now badge",16,12f);
            now=kit.Text("Card now",layer,16,Top+12,W-32,14,12.5f,DeskKit.Ink);
            DeskKit.Box("Card header rule",layer,16,Top,W-32,1,DeskKit.Faded(KUi.PanelEdge,.45f));
            mine=new KBadge(kit,layer,"Card mine",18,12f);
            withdraw=new KPlate(kit,layer,L.T("Передумал"),()=>Karaoke.Send(new JObject{{"op","withdraw"}}),KUi.StateW,KUi.SectionScale,KUi.SectionH,DeskPlate.Kind.Danger);withdraw.At(W-16-KUi.StateW,Top+33);
            DeskKit.Box("Split",layer,16,Top+46,W-32,1,DeskKit.Line);
            songs=new KRows(kit,layer,"Karaoke card songs",14,Top+52,W-28,9,22,22,12.5f){Empty=L.T("Ведущий ещё не составил список песен"),PlateH=KUi.SectionH,PlateScale=KUi.SectionScale};
            // The keys, as key caps.
            float x=16,y=Foot-13;
            x+=KKey.Cap(kit,layer,x,y,"B",L.T("аплодисменты"))+14;x+=KKey.Cap(kit,layer,x,y,"V",L.T("«браво!»"))+14;x+=KKey.Cap(kit,layer,x,y,"1–5",L.T("оценка после песни"))+14;
            var phones=kit.Text("Card phones",layer,x,y,W-16-x,14,12,DeskKit.Dim);phones.text=L.T("Поют в наушниках");
            back=popup.okButton;back.transform.SetParent(layer,false);back.maxWidth=float.PositiveInfinity;back.transform.localScale=Vector3.one*.6f;KUi.Bare(back);
            backPlate=new DeskPlate(back,kit.Font){Height=19,Pad=10};float bw=kit.Place(back,16+backPlate.Pad,Foot+14);backPlate.Fit(10f,-(Foot+14));
        }
        void Update()
        {
            if(!popup||!MenuManager.instance||CurrentPage(MenuManager.instance)!=page)return;
            songs.Frame();withdraw.Frame();backPlate.Frame();
            // (2.41) Signed up: the status badge pops (and the song's row flashed gold in Refresh).
            if(mine!=null){var mr=mine.Rect;float s=KaraokeFx.Pop(Time.unscaledTime-mineAt,.4f,.28f);if(mr&&Mathf.Abs(mr.localScale.x-s)>.001f)mr.localScale=Vector3.one*s;}
            if(!DeskKit.Held&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.3f;Refresh();}
        }
        void Refresh()
        {
            var k=Karaoke.State;if(k==null){DeskKit.Say(now,L.T("Этот сервер ещё не умеет караоке"));songs.Set(new List<KRows.Item>());withdraw.Show(false);mine.Hide();nowBadge.Hide();return;}
            var asks=(k["asks"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();int me=Karaoke.Me;
            int at=asks.FindIndex(a=>(int?)a["actor"]==me);var my=at>=0?asks[at]:null;
            var run=Karaoke.Run;string phase=Karaoke.Phase;
            // Who is on: a badge by the title (its phase), and the line under the header.
            float tw=Mathf.Ceil(title.GetPreferredValues(title.text).x);
            if(run==null)nowBadge.Set(L.T("сейчас никто не поёт"),KUi.Muted,16+tw+12,19);
            else nowBadge.Set(phase=="called"?L.T("на сцену"):phase=="singing"?L.T("поёт"):phase=="voting"?L.T("голосование"):L.T("итог"),phase=="called"?KUi.Wait:phase=="singing"?KUi.Ready:phase=="voting"?KUi.Vk:KUi.Gold,16+tw+12,19);
            DeskKit.Say(now,run==null?L.T("Выберите песню и нажмите «Хочу спеть» — ведущий позовёт на сцену"):(Karaoke.IAmSinger?L.T("Ваша очередь: "):(string)run["name"]+" · ")+"«"+Karaoke.Title(Karaoke.RunSong)+"»");
            // My place: a status badge.
            if(my==null)mine.Set(L.T("Вы не записаны"),KUi.Muted,16,Top+33);
            else mine.Set(L.T("Вы записаны · ")+(at+1)+L.T("-й в очереди · ")+((bool?)my["ok"]==true?L.T("ведущий пустил"):L.T("ждём ответа ведущего")),(bool?)my["ok"]==true?KUi.Ready:KUi.Wait,16,Top+33);
            bool signed=my!=null;int okNow=(bool?)my?["ok"]==true?1:0;
            if(refreshed&&(signed&&!wasSigned||signed&&okNow>wasOk)){mineAt=Time.unscaledTime;flashSong=(int?)my["song"]??0;}
            wasSigned=signed;wasOk=okNow;refreshed=true;
            int mySong=(int?)my?["song"]??0;var list=(k["songs"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            withdraw.Show(my!=null&&list.All(s=>(int?)s["id"]!=mySong));
            var rows=new List<KRows.Item>();int n=0;
            foreach(var s in list)
            {
                int id=(int)s["id"];n++;bool chosen=mySong==id;bool notes=s["notes"] is JObject;
                var badges=new List<(string,Color)>{(string)s["source"]=="vk"?("VK",KUi.Vk):("YouTube",KUi.YouTube)};
                if(notes)badges.Add((L.T("по нотам"),KUi.Gold));
                if(chosen)badges.Add((L.T("Записан"),KUi.Ready));
                var act=chosen?new KRows.Act{Label=L.T("Передумал"),Do=()=>Karaoke.Send(new JObject{{"op","withdraw"}}),Width=KUi.StateW,Look=DeskPlate.Kind.Danger}
                    :new KRows.Act{Label=L.T("Хочу спеть"),Do=()=>Karaoke.Send(new JObject{{"op","ask"},{"song",id}}),Width=KUi.StateW,Look=DeskPlate.Kind.Primary};
                rows.Add(new KRows.Item{Key="s"+id,Lead=n+".",Text=Karaoke.Title(s),Badges=badges.ToArray(),Selected=chosen,Acts=new[]{act}});
            }
            songs.Set(rows);
            if(flashSong>0){songs.FlashKey("s"+flashSong);flashSong=0;}
        }
        bool refreshed,wasSigned;int wasOk,flashSong;float mineAt=-10;
    }
}
