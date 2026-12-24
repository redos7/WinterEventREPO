using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // Keep my request and the running order visible even when I'm browsing a different page.
    internal sealed class KaraokeCard : MonoBehaviour
    {
        const float W=644,H=358,Left=16,LibraryW=386,Right=414,QueueW=W-Right-16,MarksLeft=W-16-277;
        MenuPagePopUp popup;
        MenuPage page;
        DeskKit kit;
        KRows songs,queue;
        DeskField search;
        TextMeshProUGUI now,request,queueTitle,feedback;
        KBadge mine,phase;
        KPlate withdraw,clear;
        readonly List<KPlate> votes=new List<KPlate>(),marks=new List<KPlate>();
        DeskPlate back;
        float nextRefresh,requestAt=-100;
        int lastSong;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> CurrentPage=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");

        internal static void Open()
        {
            MenuManager.instance.PagePopUp(L.T("Караоке"),Color.white,"",L.T("Назад"),false);
            var popup=MenuPagePopUp.instance;
            var card=popup.gameObject.AddComponent<KaraokeCard>();
            card.popup=popup;
            card.Arrange();
            card.Refresh();
            card.page.WireVerticalNavigation();
            var pad=PadPage.On(popup);pad.Start=()=>card.songs.Area;pad.Turn=by=>(DeskKit.Over(card.queue.Area)?card.queue:card.songs).Page(by);
            pad.Back=()=>{if(card.ask.Asked==null)return false;card.ask.Clear();card.Refresh();return true;};
        }

        void Arrange()
        {
            page=popup.GetComponent<MenuPage>();
            CabaretMenuPointer.OwnPage(page);
            kit=new DeskKit(page,popup.okButton,popup.bodyTextMesh.font);
            popup.bodyTextMesh.text="";
            popup.bodyTextMesh.raycastTarget=false;
            var panel=popup.transform.Find("Panel") as RectTransform;
            if(panel)
            {
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);
            }
            var header=page.menuHeader;
            header.transform.localScale=Vector3.zero;
            var layer=DeskKit.Node("Karaoke card",popup.transform,0,0,W,H);
            layer.anchorMin=layer.anchorMax=new Vector2(.5f,.5f);
            layer.anchoredPosition=new Vector2(-W/2,H/2);
            KUi.Framed("Card plate",layer,0,0,W,H,KUi.Panel,new Color(.32f,.26f,.20f,1));
            DeskKit.Box("Card rule",layer,0,0,W,3,KUi.PanelEdge);
            var title=kit.Text("Card title",layer,Left,21,140,22,21,Color.white);
            title.font=header.font;
            title.text=L.T("КАРАОКЕ");
            phase=new KBadge(kit,layer,"Card now badge",17,12);
            now=kit.Text("Card now",layer,Left,46,LibraryW,17,14,DeskKit.Ink);
            KUi.Framed("My request",layer,Right-4,9,QueueW+8,49,KUi.Card,KUi.CardEdge);
            mine=new KBadge(kit,layer,"Card mine",16,12);
            request=kit.Text("Requested song",layer,Right+4,45,QueueW-8,14,12,DeskKit.Ink);
            withdraw=new KPlate(kit,layer,L.T("Отозвать"),Withdraw,76,KUi.SectionScale,17,DeskPlate.Kind.Danger);
            withdraw.At(W-96,23);

            DeskKit.Box("Header rule",layer,Left,64,W-32,1,DeskKit.Faded(KUi.PanelEdge,.45f));
            search=new DeskField(kit,layer,"Karaoke search",L.T("Поиск по названию или исполнителю"),Left,73,238,20,80,_=>{songs.From=0;Refresh();});
            clear=new KPlate(kit,layer,"×",()=>{search.Set("");songs.From=0;Refresh();},22,KUi.SectionScale,18);
            clear.At(Left+242,83);
            songs=new KRows(kit,layer,"Karaoke card songs",Left,100,LibraryW,7,30,21,13,false){PlateH=19,PlateScale=KUi.SectionScale};
            songs.Pager(layer,Left+LibraryW,83);
            queueTitle=kit.Text("Running order",layer,Right,83,QueueW-112,15,12,KUi.Gold);
            queueTitle.fontStyle=FontStyles.Bold;
            queue=new KRows(kit,layer,"Running order rows",Right,100,QueueW,7,30,21,12.5f,false){Empty=L.T("Очередь пуста"),Slide=true};
            queue.Pager(layer,W-16,83);
            DeskKit.Box("Column rule",layer,Right-6,74,1,236,DeskKit.Line);
            DeskKit.Box("Footer rule",layer,Left,317,W-32,1,DeskKit.Line);
            for(int i=1;i<=5;i++)
            {
                int stars=i;
                var vote=new KPlate(kit,layer,i+"★",()=>{Karaoke.Vote(stars);Refresh();},38,KUi.SectionScale,19);
                vote.Plate.On=()=>Karaoke.VoteFor(Karaoke.RunN)==stars;
                vote.At(Right+(i-1)*44,337);
                votes.Add(vote);
            }
            for(int i=1;i<=10;i++)
            {
                int mark=i;
                var plate=new KPlate(kit,layer,i.ToString(),()=>{Karaoke.Vote(mark);Refresh();},25,KUi.SectionScale,19);
                plate.Plate.On=()=>Karaoke.VoteFor(Karaoke.RunN)==mark;
                plate.At(MarksLeft+(i-1)*28,337);
                marks.Add(plate);
            }
            feedback=kit.Text("Action hint",layer,110,337,W-126,16,12,DeskKit.Dim,TextAlignmentOptions.Right);
            var button=popup.okButton;
            button.transform.SetParent(layer,false);
            button.maxWidth=float.PositiveInfinity;
            button.transform.localScale=Vector3.one*.6f;
            KUi.Bare(button);
            back=new DeskPlate(button,kit.Font){Height=19,Pad=10};
            kit.Place(button,Left+back.Pad,337);
            back.Fit(10f,-337);
        }

        // (2.34.30) A place the host has approved is lost for good (asking again starts at the end): asked once more.
        readonly TwoPress ask=new TwoPress();bool approved;
        void Withdraw(){if(!approved||ask.Press("withdraw")){ask.Clear();Send(new JObject{{"op","withdraw"}});}Refresh();}
        void Send(JObject command)
        {
            requestAt=Time.unscaledTime;
            Karaoke.Send(command);
        }

        void OnDisable()=>search?.Focus(false);
        void Update()
        {
            if(!popup||!MenuManager.instance||CurrentPage(MenuManager.instance)!=page)return;
            search.Frame();
            songs.Frame();
            queue.Frame();
            clear.Frame();
            withdraw.Frame();
            back.Frame();
            foreach(var vote in votes)vote.Frame();
            foreach(var mark in marks)mark.Frame();
            if(!QuestConsole.Typing)
            {
                int dir=Input.GetKeyDown(KeyCode.PageDown)?1:Input.GetKeyDown(KeyCode.PageUp)?-1:0;
                if(dir!=0)(DeskKit.Over(queue.Area)?queue:songs).Page(dir);
            }
            if(!DeskKit.Held&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.25f;Refresh();}
            if(kit.NavigationChanged){kit.NavigationChanged=false;page.WireVerticalNavigation();}
        }

        void Refresh()
        {
            var state=Karaoke.State;
            var asks=(state?["asks"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            var list=(state?["songs"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            int at=asks.FindIndex(a=>(int?)a["actor"]==Karaoke.Me);
            var my=at>=0?asks[at]:null;
            int picked=(int?)my?["song"]??0;
            bool admitted=(bool?)my?["ok"]==true;
            var run=Karaoke.Run;
            string stage=Karaoke.Phase;
            bool voting=stage=="voting"&&!Karaoke.IAmSinger;
            phase.Set(Karaoke.PhaseLabel(stage),Karaoke.PhaseColour(stage),164,21);
            DeskKit.Say(now,state==null?L.T("Этот сервер ещё не умеет караоке"):
                run==null?L.T("Выберите песню. Ведущий позовёт вас на сцену."):
                (Karaoke.IAmSinger?L.T("Вы"):(string)run["name"])+"  ·  "+Karaoke.Title(Karaoke.RunSong));
            mine.Set(my==null?Karaoke.OnStageMe?L.T("Вы на сцене"):L.T("Вы не записаны"):
                "#"+(at+1)+"  ·  "+(admitted?L.T("Вы приняты"):L.T("На проверке")),
                admitted||Karaoke.OnStageMe?KUi.Ready:my==null?KUi.Muted:KUi.Wait,Right+4,23);
            DeskKit.Say(request,my!=null?Karaoke.Title(Karaoke.Song(picked)):
                Karaoke.OnStageMe?Karaoke.Amplified(Karaoke.Me)?L.T("Микрофон активен"):L.T("Подойдите к микрофону"):L.T("Ваша песня появится здесь"));
            approved=my!=null&&admitted;if(!approved)ask.Clear();bool asking=ask.Asked!=null;
            withdraw.Show(my!=null);withdraw.Say(asking?L.T("Точно?"):L.T("Отозвать"));
            string filter=search.Value.Trim();
            clear.Show(search.Value.Length>0);
            songs.Empty=list.Count==0?L.T("Ведущий ещё не составил список песен"):L.T("По вашему запросу песен нет");
            var rows=new List<KRows.Item>();
            foreach(var song in list)
            {
                int id=(int)song["id"];
                var notes=song["notes"] as JObject;
                string title=Karaoke.Title(song),artist=(string)notes?["artist"]??"";
                if((title+" "+artist).IndexOf(filter,StringComparison.OrdinalIgnoreCase)<0)continue;
                bool chosen=picked==id,ready=Karaoke.Ready(song);
                string info=ScreenConsole.SourceTag((string)song["source"])+"  ·  "+Karaoke.MediaLabel(song);
                if(artist.Length>0)info+="  ·  "+artist;
                var row=new KRows.Item{Key="s"+id,Lead=(rows.Count+1)+".",Text=title,Detail=info,Selected=chosen};
                if(chosen)row.Badges=new[]{(L.T("Записан"),KUi.Ready)};
                else if(ready)
                    row.Acts=new[]{new KRows.Act{Label=my==null?L.T("Хочу спеть"):L.T("Сменить песню"),
                        Do=()=>Send(new JObject{{"op","ask"},{"song",id}}),Width=KUi.StateW,Look=DeskPlate.Kind.Primary}};
                else row.Colour=(string)song["state"]=="preparing"?KUi.Wait:KUi.Bad;
                rows.Add(row);
            }
            songs.Set(rows);
            var order=new List<KRows.Item>();
            foreach(var a in asks)
            {
                bool ok=(bool?)a["ok"]==true;
                order.Add(new KRows.Item{Key="a"+a["actor"],Lead=(order.Count+1).ToString(),Text=(string)a["name"],Title=Titles.Of((int?)a["actor"]??0),
                    Detail=Karaoke.Title(Karaoke.Song((int)a["song"])),Selected=order.Count==at,
                    Badges=new[]{ok?(L.T("принят"),KUi.Ready):(L.T("ждёт"),KUi.Wait)}});
            }
            queue.Set(order);
            DeskKit.Say(queueTitle,L.T("ОЧЕРЕДЬ · ")+asks.Count);
            if(picked>0&&picked!=lastSong)
            {
                queue.Reveal(at);
                songs.Reveal(rows.FindIndex(r=>r.Key=="s"+picked));
                songs.FlashKey("s"+picked);
            }
            lastSong=picked;
            bool juror=Karaoke.IAmJuror;
            foreach(var v in votes)v.Show(voting&&!juror);
            foreach(var m in marks)m.Show(voting&&juror);
            feedback.rectTransform.sizeDelta=new Vector2((voting?(juror?MarksLeft:Right)-10:W-16)-110,28);
            string error=NativeCabaretClient.LastErrorAt>=requestAt&&Time.unscaledTime-requestAt<4?
                Karaoke.Refusal(NativeCabaretClient.LastError):null;
            DeskKit.Tint(feedback,asking?KUi.Gold:error!=null?KUi.Bad:voting?KUi.Gold:DeskKit.Dim);
            if(asking){DeskKit.Say(feedback,L.T("Ещё раз «Точно?» — место уже одобрено, записываться придётся заново, в конец очереди"));return;}
            DeskKit.Say(feedback,error??(voting?L.T("Оцените выступление")+"  ·  "+Karaoke.VoteSeconds()+L.T(" с"):
                Karaoke.OnStageMe?L.T("Закройте меню, чтобы видеть слова песни"):
                my!=null?L.T("Можно сменить песню без потери места в очереди"):Pad.On?L.T("В зале: ")+Pad.Word("dpad/down")+L.T(" — аплодисменты, браво, оценка"):L.T("B — аплодисменты   ·   V — браво   ·   1–5 — оценка")));
        }
    }
}
