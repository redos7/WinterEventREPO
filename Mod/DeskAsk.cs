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
        // «Очки» → «Опрос и избранное»: a question to everybody (answered on the device, hold Tab), and the evening's favourite.
        // What is typed stays on this computer until it is asked, also over a closed desk.
        const int AskText=120,AskAnswer=32;
        static readonly string[] askDraft={"","","","",""};static int askSeconds=60;static string askSent;static float askSentAt=-10;
        MenuButton askOpen;readonly List<KPlate> askControls=new List<KPlate>();readonly DeskField[] askFields=new DeskField[5];
        KPlate askGo,askEnd,askLess,askMore,askStars;TextMeshProUGUI askState,askTime,askWho,askNote,askQuestion,askFavourite,askStarLine;
        readonly (Image back,Image bar,TextMeshProUGUI name,TextMeshProUGUI share)[] askRows=new (Image,Image,TextMeshProUGUI,TextMeshProUGUI)[4];
        void BuildAsk(RectTransform root)
        {
            KPlate Button(string label,UnityAction action,float x,float y,float width,DeskPlate.Kind kind=DeskPlate.Kind.Plain)
            {
                var control=new KPlate(kit,root,label,action,width,.46f,19,kind);control.At(x,Main+y);askControls.Add(control);return control;
            }
            kit.Text("Ask title",root,14,Main+10,200,16,15,DeskKit.Gold).text=L.T("Опрос и избранное");
            askWho=kit.Text("Ask who",root,214,Main+10,360,16,12,DeskKit.Dim);
            Button(L.T("← К очкам"),()=>Show(Section.Scores),584,10,104);
            // The question.
            KUi.Framed("Ask form",root,12,Main+27,330,243,new Color(.07f,.09f,.13f,.92f),DeskKit.Faded(DeskKit.Gold,.35f));
            kit.Text("Ask caption",root,22,Main+42,300,13,12,DeskKit.Gold).text=L.T("Вопрос всем гостям");
            // Ready ones, filled in with one press, and the last one asked.
            float rx=22;for(int i=0;i<4;i++){int k=i;float w=i==3?84:72;askReady[i]=Button(i==0?L.T("Что дальше?"):i==1?L.T("Во что играть?"):i==2?L.T("Как вам?"):L.T("Прошлый"),()=>ReadyAsk(k),rx,60,w);rx+=w+3;}
            for(int i=0;i<5;i++)
            {
                int k=i;float y=i==0?Main+72:Main+97+(i-1)*22;
                if(i>0)kit.Text("Ask number",root,24,y+9.5f,14,14,12,DeskKit.Dim).text=i.ToString();
                askFields[i]=new DeskField(kit,root,i==0?"Question":"Answer "+i,i==0?L.T("впишите вопрос…"):i<3?L.T("ответ…"):L.T("ответ, если нужен…"),i==0?22:40,y,i==0?310:292,19,i==0?AskText:AskAnswer,s=>{string t=Titles.Line(s,k==0?AskText:AskAnswer);if(t!=s)askFields[k].Set(t);askDraft[k]=t;RefreshAsk();});
                askFields[i].Set(askDraft[i]);
            }
            kit.Text("Ask time caption",root,22,Main+196,120,14,12,DeskKit.Ink).text=L.T("Время на ответ");
            askLess=Button("−",()=>{askSeconds=Mathf.Max(15,askSeconds-(askSeconds>60?30:15));RefreshAsk();},178,196,30);
            askTime=kit.Text("Ask time",root,208,Main+196,66,16,14,DeskKit.Gold,TextAlignmentOptions.Center);
            askMore=Button("+",()=>{askSeconds=Mathf.Min(600,askSeconds+(askSeconds>=60?30:15));RefreshAsk();},274,196,30);
            askNote=kit.Text("Ask note",root,22,Main+220,310,14,12,DeskKit.Dim);
            askGo=Button(L.T("Спросить всех"),SendAsk,22,246,310,DeskPlate.Kind.Primary);
            // How it goes.
            KUi.Framed("Ask result",root,352,Main+27,336,150,new Color(.07f,.09f,.13f,.92f),DeskKit.Line);
            askState=kit.Text("Ask state",root,362,Main+42,214,13,12,DeskKit.Dim);
            askEnd=Button(L.T("Закончить"),()=>EveningAsk.End(),584,42,96,DeskPlate.Kind.Danger);
            askQuestion=kit.Text("Ask question",root,362,Main+61,316,15,13,DeskKit.Ink);
            for(int i=0;i<4;i++)
            {
                float y=Main+74+i*25;var back=DeskKit.Box("Ask row",root,362,y,316,21,new Color(1,1,1,.05f));var bar=DeskKit.Box("Ask bar",back.transform,0,0,1,21,DeskKit.Faded(DeskKit.Go,.40f));
                askRows[i]=(back,bar,kit.Text("Ask answer",back.rectTransform,8,10.5f,220,14,12.5f,DeskKit.Ink),kit.Text("Ask share",back.rectTransform,226,10.5f,82,14,12.5f,DeskKit.Gold,TextAlignmentOptions.Right));
            }
            // The favourite.
            KUi.Framed("Ask stars",root,352,Main+185,336,85,new Color(.07f,.09f,.13f,.92f),DeskKit.Line);
            kit.Text("Star caption",root,362,Main+199,200,13,12,DeskKit.Gold).text=L.T("Любимец вечера");
            askStarLine=kit.Text("Star line",root,362,Main+217,316,14,12,DeskKit.Ink);
            askFavourite=kit.Text("Star winner",root,362,Main+246,316,18,15,DeskKit.Gold);
            askStars=Button(L.T("Объявить"),()=>Confirmed("askstars",L.T("объявить любимца: после этого избранное уже не поменять"),()=>EveningAsk.Announce()),362,246,316,DeskPlate.Kind.Primary);
        }
        readonly KPlate[] askReady=new KPlate[4];const string AskLast="StarlightCabaret.ask";
        static string[] LastAsk{get{var all=PlayerPrefs.GetString(AskLast,"").Split('\n');return all.Length>=3&&all.Length<=5?all:null;}}
        void ReadyAsk(int which)
        {
            var fill=which==0?new[]{L.T("Что делаем дальше?"),L.T("Караоке"),L.T("Фильм"),L.T("Игра"),L.T("Танцы")}:which==1?new[]{L.T("Во что играем?"),L.T("Прятки"),L.T("Салки"),L.T("Квест-комнаты"),L.T("Поиск предметов")}:
                which==2?new[]{L.T("Как вам вечер?"),L.T("Отлично"),L.T("Хорошо"),L.T("Хочется другого")}:LastAsk;
            if(fill==null)return;for(int i=0;i<5;i++){askDraft[i]=i<fill.Length?Titles.Line(fill[i],i==0?AskText:AskAnswer).TrimEnd():"";askFields[i].Set(askDraft[i]);}RefreshAsk();
        }
        string[] AskAnswers=>askDraft.Skip(1).Select(a=>a.Trim()).Where(a=>a.Length>0).ToArray();
        void SendAsk()
        {
            string text=askDraft[0].Trim();var answers=AskAnswers;if(text.Length==0||answers.Length<2||EveningAsk.Poll!=null&&!EveningAsk.Over)return;
            // A double click asks once.
            string what=text+"\n"+string.Join("\n",answers);if(what==askSent&&Time.unscaledTime-askSentAt<2)return;askSent=what;askSentAt=Time.unscaledTime;
            PlayerPrefs.SetString(AskLast,text+"\n"+string.Join("\n",answers));EveningAsk.Ask(text,answers,askSeconds);
        }
        void FrameAsk()
        {
            foreach(var control in askControls)control.Frame();
            bool open=EveningAsk.Poll==null||EveningAsk.Over;if(open)foreach(var field in askFields)field.Frame();else foreach(var field in askFields)field.Focus(false);
            if(kit.NavigationChanged){kit.NavigationChanged=false;Wire();}
        }
        void RefreshAsk()
        {
            if(askGo==null)return;
            var p=EveningAsk.Poll;bool on=EveningAsk.Supported,asked=p!=null&&!EveningAsk.Over;int able=EveningAsk.Able,guests=EveningAsk.Guests;
            DeskKit.Say(askWho,!on?L.T("Опросы недоступны на этом сервере"):L.F("Ответить могут {0} из {1}",able,guests)+(able<guests?" · "+L.T("у остальных старый мод"):""));DeskKit.Tint(askWho,able<guests?DeskKit.Busy:DeskKit.Dim);
            DeskKit.Say(askTime,Clock(askSeconds));askLess.Show(askSeconds>15&&!asked);askMore.Show(askSeconds<600&&!asked);
            string need=asked?L.T("Опрос идёт: новый можно задать после него"):askDraft[0].Trim().Length==0?L.T("Впишите вопрос"):AskAnswers.Length<2?L.T("Нужно хотя бы два ответа"):askDraft.Skip(1).Select(a=>a.Trim().ToLowerInvariant()).Where(a=>a.Length>0).GroupBy(a=>a).Any(g=>g.Count()>1)?L.T("Два ответа одинаковы"):"";
            DeskKit.Say(askNote,need.Length>0?need:L.T("Гости отвечают, держа Tab. Вы видите голоса сразу."));askGo.Show(on&&need.Length==0);for(int i=0;i<4;i++)askReady[i].Show(on&&!asked&&(i<3||LastAsk!=null));
            var answers=EveningAsk.Answers(p);var votes=EveningAsk.Votes(p);int sum=votes.Sum(),all=Mathf.Max(1,sum),most=votes.Length>0?votes.Max():0;
            DeskKit.Say(askState,p==null?L.T("Пока ничего не спрашивали"):asked?L.T("Ответили: ")+sum+" · "+L.T("осталось ")+Clock(Mathf.CeilToInt(EveningAsk.Left)):L.T("Итог · голосов: ")+sum);DeskKit.Tint(askState,asked?DeskKit.Go:DeskKit.Dim);
            DeskKit.Say(askQuestion,p==null?"":Titles.Plain((string)p["text"]));askEnd.Show(asked);
            for(int i=0;i<4;i++)
            {
                bool have=i<answers.Length&&i<votes.Length;DeskKit.Show(askRows[i].back,have);if(!have)continue;
                DeskKit.Say(askRows[i].name,answers[i]);DeskKit.Say(askRows[i].share,votes[i]+" · "+Mathf.RoundToInt(100f*votes[i]/all)+"%");
                DeskKit.Put(askRows[i].bar.rectTransform,0,0,Mathf.Max(1,316f*votes[i]/all),21);DeskKit.Tint(askRows[i].bar,DeskKit.Faded(EveningAsk.Over&&votes[i]==most&&sum>0?DeskKit.Gold:DeskKit.Go,.40f));
            }
            var result=EveningAsk.Result;int stars=EveningAsk.Stars;
            DeskKit.Say(askStarLine,!on?"":result!=null?L.T("Объявлено всем: ")+EveningAsk.StarsWord((int?)result["stars"]??0):stars==0?L.T("Гости ещё никого не добавили в избранное"):L.F("Выбрали избранное: {0}. Кого — узнают все сразу.",stars));
            DeskKit.Say(askFavourite,result!=null?EveningAsk.Names(EveningAsk.Winners):"");
            askStars.Show(on&&result==null&&stars>0);askStars.Say(Sure("askstars",L.T("Объявить любимца")));
        }
    }
}
