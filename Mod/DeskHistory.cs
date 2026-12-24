using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== (2.31) «История очков»: every change of points and where it came from (ScoreLedger, the world's
        // score_ledger.rs). Opened from «Очки» (the button, or a click on a player's line: that player's history);
        // newest first; filters by source, team and player; older lines are fetched a page at a time as it scrolls.
        DeskRows historyRows;TextMeshProUGUI historyCaption,historyNote;MenuButton historyBack,historyOlder,historyTeam,historyAll;
        readonly List<(string kind,MenuButton button)> historyKinds=new List<(string,MenuButton)>();
        string historyKind="",historyName="";int historyTeamId,historyVersion=-1;string historyShape="";
        const int HistoryVisible=12;
        void BuildHistory(RectTransform root)
        {
            historyCaption=kit.Text("History caption",root,14,Main+7,W-260,11,10.5f,DeskKit.Dim);
            historyBack=kit.Button(root,L.T("← К очкам"),()=>Show(Section.Scores),.44f);
            historyOlder=kit.Button(root,L.T("Загрузить старые"),()=>ScoreLedger.Older(historyName),.44f);
            float x=14;
            foreach(var (kind,label) in new[]{("",L.T("Все")),("quest",L.T("Комнаты")),("hunt",L.T("Находки")),("party",L.T("Игры")),("karaoke",L.T("Караоке")),("host",L.T("Ведущий")),("reset",L.T("Сбросы"))})
            {
                string k=kind;var b=kit.Button(root,label,()=>{historyKind=k;RefreshHistory(true);},.44f);x+=kit.Place(b,x,Main+26)+12;historyKinds.Add((k,b));
            }
            historyTeam=kit.Button(root,L.T("Команда: все"),()=>{historyTeamId=NextTeam(historyTeamId);RefreshHistory(true);},.44f);
            historyAll=kit.Button(root,L.T("Все игроки"),()=>{historyName="";RefreshHistory(true);},.44f);
            DeskKit.Box("Split",root,12,Main+36,W-24,1,DeskKit.Line);
            historyRows=new DeskRows(kit,root,"History",12,Main+42,W-24,HistoryVisible,18,11,.5f,330){Empty=L.T("Пока ни одного начисления")};
            historyNote=kit.Text("History note",root,14,Main+42+HistoryVisible*18+7,W-160,11,10f,DeskKit.Dim);
        }
        /// From «Очки»: everybody's history, or one player's.
        void OpenHistory(string name){historyName=name??"";historyKind="";historyTeamId=0;Show(Section.History);if(ScoreLedger.MoreOf(historyName))ScoreLedger.Older(historyName);}
        int NextTeam(int now)
        {
            var ids=Teams.Select(t=>(int)t["id"]).Concat(ScoreLedger.Newest(l=>l.Team>0).Select(l=>l.Team)).Distinct().OrderBy(i=>i).ToList();
            if(ids.Count==0)return 0;int at=ids.IndexOf(now);return at<0?ids[0]:at+1<ids.Count?ids[at+1]:0;
        }
        void FrameHistory()
        {
            historyRows.Frame();
            // Scrolled to the end and the world has older lines: fetch the next page.
            if(historyRows.Count>0&&historyRows.From+HistoryVisible>=historyRows.Count&&ScoreLedger.MoreOf(historyName)&&!ScoreLedger.Waiting(historyName))ScoreLedger.Older(historyName);
        }
        void RefreshHistory(bool force)
        {
            ScoreLedger.Pull();
            bool can=ScoreLedger.Supported;var teams=Teams;
            string shape=historyKind+"|"+historyName+"|"+historyTeamId;
            if(force||ScoreLedger.Version!=historyVersion||shape!=historyShape)
            {
                historyVersion=ScoreLedger.Version;historyShape=shape;
                var items=new List<DeskRows.Item>();
                foreach(var l in ScoreLedger.Newest(l=>(historyKind.Length==0||l.Kind==historyKind||historyKind=="reset"&&l.Kind=="restore"||historyKind=="host"&&(l.Kind=="coins"||l.Kind=="title"))&&(historyName.Length==0||l.Name==historyName)&&(historyTeamId==0||l.Team==historyTeamId)))
                {
                    string who=string.IsNullOrWhiteSpace(l.Name)?L.T("Игрок ")+l.Actor:l.Name.Replace('\n',' ');string name=l.Name;
                    items.Add(new DeskRows.Item{Key=l.Seq.ToString(),Text=ScoreLedger.When(l.At)+"   "+(ScoreLedger.IsTitle(l)?"":ScoreLedger.Change(l)+" → "+ScoreLedger.Made(l)+"   ")+PlayerList.Short(who,22),
                        Tag=ScoreLedger.Source(l)+(l.Team>0&&l.Kind!="quest"?" · "+TeamLabel(teams,l.Team):""),
                        Colour=ScoreLedger.DeltaColour(l.Delta),Swatch=ScoreLedger.KindColour(l.Kind),Selected=historyName.Length>0,
                        Select=()=>{historyName=historyName==name?"":name;RefreshHistory(true);}});
                }
                historyRows.Empty=!can?L.T("Этот сервер не ведёт историю очков"):historyName.Length>0?L.T("У этого игрока пока нет начислений"):L.T("Пока ни одного начисления");
                historyRows.Set(items);
                DeskKit.Say(historyCaption,L.T("ИСТОРИЯ ОЧКОВ · ")+items.Count+L.T(" записей")+(historyName.Length>0?L.T(" · игрок ")+PlayerList.Short(historyName,20):"")+L.T(" · новые сверху"));
            }
            foreach(var (kind,b) in historyKinds){DeskKit.Colour(b,kind==historyKind?DeskKit.Gold:DeskKit.Ink);DeskKit.Enable(b,can);}
            DeskKit.Relabel(historyTeam,historyTeamId==0?L.T("Команда: все"):L.T("Команда: ")+PlayerList.Short(TeamLabel(teams,historyTeamId),14));
            DeskKit.Colour(historyTeam,historyTeamId==0?DeskKit.Ink:DeskKit.Gold);DeskKit.Enable(historyTeam,can);
            DeskKit.Enable(historyAll,can&&historyName.Length>0);
            bool more=can&&ScoreLedger.MoreOf(historyName);DeskKit.Enable(historyOlder,more);
            DeskKit.Say(historyNote,!can?"":ScoreLedger.Waiting(historyName)?L.T("загружаю старые записи…"):more?L.T("есть старые записи — прокрутите вниз"):L.T("вся история вечера здесь · щелчок по строке — только этот игрок"));
            float rx=W-12;rx-=CabaretPauseMenu.Fit(historyBack,kit.Type)*.44f;kit.Place(historyBack,rx,Main+7);
            rx-=14+CabaretPauseMenu.Fit(historyOlder,kit.Type)*.44f;kit.Place(historyOlder,rx,Main+7);
            float tx=W-12-CabaretPauseMenu.Fit(historyAll,kit.Type)*.44f;if(historyName.Length>0)kit.Place(historyAll,tx,Main+26);else tx=W-12+14;
            kit.Place(historyTeam,tx-14-CabaretPauseMenu.Fit(historyTeam,kit.Type)*.44f,Main+26);
        }
    }
}
