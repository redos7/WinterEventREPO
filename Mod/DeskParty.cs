using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // «Очки» → «Забавы вечера». The server keeps signups. Only the host's edits
        // to the starting list are local, and last until the desk or signup closes.
        static bool PartySupported => (bool?)NativeCabaretClient.QuestDefs?["party"]==true;
        static JObject PartyState => NativeCabaretClient.Quest?["party"] as JObject;
        static bool PartyBusy => PartyState!=null && (string)PartyState["phase"]!="over";
        MenuButton partyOpen;
        KRows partyRows;
        readonly List<KPlate> partyControls=new List<KPlate>();
        KPlate partyHide,partyTag,partyClassic,partyFreeze,partyLess,partyMore,partySignup,partyStart,partyStop,partyAll,partyVolunteers;
        TextMeshProUGUI partyStatus,partyClock,partyRound,partyDuration,partyTime,partyInfo,partyRule,partyTip,partyAward,partyNote,partyCount,partyFooter;
        string partyMode="hide",partyPhase;
        int partySeconds=240;
        readonly Dictionary<int,(string Name,bool Selected)> partyEdits=new Dictionary<int,(string,bool)>();
        readonly List<int> partyChosen=new List<int>();
        int[] partyGuests=Array.Empty<int>();

        void BuildParty(RectTransform root)
        {
            KPlate Button(string label,UnityAction action,float x,float y,float width,DeskPlate.Kind kind=DeskPlate.Kind.Plain)
            {
                var control=new KPlate(kit,root,label,action,width,.46f,19,kind);
                control.At(x,Main+y);
                partyControls.Add(control);
                return control;
            }
            kit.Text("Party title",root,14,Main+10,155,16,15,DeskKit.Gold).text=L.T("Прятки и салки");
            partyStatus=kit.Text("Party status",root,172,Main+10,404,16,13,DeskKit.Ink);
            Button(L.T("← К очкам"),()=>Show(Section.Scores),584,10,104);

            KUi.Framed("Party game",root,12,Main+27,302,243,new Color(.07f,.09f,.13f,.92f),DeskKit.Faded(DeskKit.Gold,.35f));
            partyHide=Button(L.T("Прятки"),()=>PickParty("hide"),22,46,138);
            partyTag=Button(L.T("Салки"),()=>PickParty(partyMode=="freeze"?"freeze":"tag"),166,46,138);
            partyClassic=Button(L.T("Классические"),()=>PickParty("tag"),22,71,138);
            partyFreeze=Button(L.T("Заморозки"),()=>PickParty("freeze"),166,71,138);
            partyHide.Plate.On=()=>partyMode=="hide";
            partyTag.Plate.On=()=>partyMode!="hide";
            partyClassic.Plate.On=()=>partyMode=="tag";
            partyFreeze.Plate.On=()=>partyMode=="freeze";
            partyClock=kit.Text("Party timer",root,22,Main+46,282,18,18,DeskKit.Gold,TextAlignmentOptions.Center);
            partyRound=kit.Text("Party round",root,22,Main+71,282,15,13,DeskKit.Ink,TextAlignmentOptions.Center);
            partyDuration=kit.Text("Party duration",root,22,Main+98,152,14,12,DeskKit.Ink);
            partyLess=Button("−",()=>StepParty(-15),178,98,30);
            partyTime=kit.Text("Party seconds",root,208,Main+98,66,16,14,DeskKit.Gold,TextAlignmentOptions.Center);
            partyMore=Button("+",()=>StepParty(15),274,98,30);
            DeskKit.Box("Party rule",root,22,Main+116,282,1,DeskKit.Line);
            partyInfo=kit.Text("Party area",root,22,Main+132,282,15,13,DeskKit.Cold);
            partyRule=kit.Text("Party goal",root,22,Main+153,282,14,12,DeskKit.Ink);
            partyTip=kit.Text("Party tip",root,22,Main+171,282,14,12,DeskKit.Ink);
            partyAward=kit.Text("Party award",root,22,Main+189,282,14,12,DeskKit.Go);
            DeskKit.Box("Party line",root,22,Main+205,282,1,DeskKit.Line);
            partyNote=kit.Text("Party note",root,22,Main+220,282,14,12,DeskKit.Dim);
            partySignup=Button(L.T("Открыть запись"),()=>Do(new JObject{{"do","party_open"},{"mode",partyMode},{"seconds",partySeconds}}),22,246,282,DeskPlate.Kind.Primary);
            partyStart=Button(L.T("Старт"),StartParty,22,246,138,DeskPlate.Kind.Primary);
            partyStop=Button(L.T("Стоп"),()=>Confirmed("partystop",L.T("закрыть запись или остановить игру"),
                ()=>Do(new JObject{{"do","party_stop"}})),166,246,138,DeskPlate.Kind.Danger);

            partyCount=kit.Text("Party count",root,328,Main+37,240,15,13,DeskKit.Ink);
            partyRows=new KRows(kit,root,"Party players",326,Main+51,362,10,19,0,12,false){Empty=L.T("Нет свободных гостей")};
            partyRows.Pager(root,688,Main+37);
            partyAll=Button(L.T("Выбрать всех"),()=>{foreach(int actor in partyGuests)partyEdits[actor]=(Name(actor),true);RefreshParty();},326,256,138);
            partyVolunteers=Button(L.T("Только записавшиеся"),()=>{partyEdits.Clear();RefreshParty();},470,256,218);
            partyFooter=kit.Text("Party roster note",root,328,Main+256,360,14,12,DeskKit.Dim);
        }

        void PickParty(string mode)
        {
            if(PartyBusy||partyMode==mode)return;
            partyMode=mode;
            partySeconds=mode=="hide"?240:mode=="tag"?60:120;
            RefreshParty();
        }
        void StepParty(int delta)
        {
            if(PartyBusy)return;
            int min=partyMode=="hide"?120:partyMode=="tag"?30:60;
            int max=partyMode=="hide"?360:partyMode=="tag"?120:240;
            partySeconds=Mathf.Clamp(partySeconds+delta,min,max);
            RefreshParty();
        }
        void StartParty()
        {
            // The desk repaints at 4 Hz and pauses while a button is pressed.
            // Include the latest signups, withdrawals and departures at release.
            var state=PartyState;
            if((string)state?["phase"]!="signup"||(string)state["mode"]!=partyMode||(int)state["seconds"]!=partySeconds)return;
            RefreshParty();
            if(partyChosen.Count<3||partyChosen.Count>(partyMode=="tag"?16:30))return;
            Do(new JObject{{"do","party_start"},{"actors",new JArray(partyChosen)}});
        }
        void FrameParty()
        {
            foreach(var control in partyControls)control.Frame();
            partyRows.Frame();
            if(kit.NavigationChanged){kit.NavigationChanged=false;Wire();}
        }
        void RefreshParty()
        {
            var state=PartyState;
            string phase=(string)state?["phase"];
            bool busy=PartyBusy,signup=phase=="signup",over=phase=="over";
            bool hunt=NativeCabaretClient.Quest?["hunt"] is JObject huntState && (bool?)huntState["running"]==true;
            if(phase!=partyPhase)
            {
                partyPhase=phase;
                partyEdits.Clear();
                partyRows.From=0;
                confirming=null;
            }
            if(busy){partyMode=(string)state["mode"];partySeconds=(int)state["seconds"];}
            bool hide=partyMode=="hide",classic=partyMode=="tag";
            int limit=classic?16:30;
            partyHide.Show(!busy);partyTag.Show(!busy);
            partyClassic.Show(!busy&&!hide);partyFreeze.Show(!busy&&!hide);
            partyLess.Show(!busy&&partySeconds>(hide?120:classic?30:60));
            partyMore.Show(!busy&&partySeconds<(hide?360:classic?120:240));
            DeskKit.Say(partyDuration,classic?L.T("Время раунда × 3"):L.T("Время игры"));
            DeskKit.Say(partyTime,Clock(partySeconds));
            DeskKit.Say(partyStatus,!PartySupported?L.T("Игры недоступны на этом сервере"):
                over?L.F("{0} · итоги",PartyGame.Title((string)state["mode"])):!busy?L.T("Выберите игру"):PartyGame.Title(partyMode));
            DeskKit.Say(partyClock,!busy?"":signup?L.T("Запись открыта"):Clock(PartyGame.Remaining(state)));
            DeskKit.Say(partyRound,!busy?(hide?L.T("Первые 30 секунд на укрытие"):""):
                signup?L.T("Гости записываются клавишей P"):phase=="break"?L.T("Приготовьтесь"):
                phase=="hiding"?L.T("Гости прячутся"):classic?L.F("Раунд {0} из 3",(int)state["round"]):hide?L.T("Идёт поиск"):L.T("Идут заморозки"));
            DeskKit.Say(partyInfo,hide?L.T("Усадьба · 3–30 игроков"):classic?L.T("Пруд · 3–16 игроков"):L.T("Пруд · 3–30 игроков"));
            DeskKit.Say(partyRule,hide?L.F("Наведитесь на гостя до 4 м и нажмите {0}.",CabaretPlugin.UseKey):classic?L.T("Коснитесь игрока, чтобы передать звезду."):L.T("Водящий замораживает касанием."));
            DeskKit.Say(partyTip,hide?L.T("Пойманные тоже начинают искать."):classic?L.T("У кого звезда в конце, тот проиграл."):L.T("Коснитесь товарища, чтобы отогреть его."));
            DeskKit.Say(partyAward,classic?L.T("За раунд без звезды на финише +2 очка"):L.T("Каждому победителю +5 очков"));

            RefreshPartyRoster(state,signup,busy,over,limit);
            bool canStart=partyChosen.Count>=3&&partyChosen.Count<=limit;
            partySignup.Show(!busy&&PartySupported&&!hunt);
            partyStart.Show(signup&&canStart);
            partyStop.Show(busy);
            partyStop.Say(Sure("partystop",signup?L.T("Отмена"):L.T("Стоп")));
            DeskKit.Say(partyNote,!PartySupported?"":hunt?L.T("Сначала завершите поиск предметов"):
                !busy?L.T("После записи можно изменить состав."):
                !signup?L.T("Очки попадут на табло вечера."):
                partyChosen.Count<3?L.T("Нужно хотя бы три игрока"):
                partyChosen.Count>limit?L.F("Оставьте не больше {0} игроков",limit):L.T("Нажмите имя, чтобы изменить состав."));
            DeskKit.Tint(partyNote,hunt||signup&&!canStart?DeskKit.Busy:DeskKit.Dim);
        }

        void RefreshPartyRoster(JObject state,bool signup,bool busy,bool over,int limit)
        {
            HashSet<int> Ids(string name)=>new HashSet<int>((state?[name] as JArray)?.Values<int>()??Enumerable.Empty<int>());
            var players=Ids("players");
            var winners=Ids("winners");
            var chasers=Ids("chasers");
            var frozen=Ids("frozen");
            bool results=over||busy&&!signup;
            partyGuests=results?players.OrderBy(id=>id).ToArray():Players.Where(PartyGame.CanJoin)
                .Select(p=>(int)p["actor"]).OrderBy(id=>id).ToArray();
            // Edits only override a differing signup. Once a guest catches up
            // with that choice, a later change made with P must take effect.
            // Forget the edit on departure, including a recycled actor number.
            foreach(var actor in partyEdits.Keys.ToArray())
                if(!partyGuests.Contains(actor)||partyEdits[actor].Name!=Name(actor)||partyEdits[actor].Selected==players.Contains(actor))
                    partyEdits.Remove(actor);
            partyChosen.Clear();
            var items=new List<KRows.Item>();
            foreach(int actor in partyGuests)
            {
                bool volunteer=players.Contains(actor);
                bool selected=signup&&(partyEdits.TryGetValue(actor,out var edit)?edit.Selected:volunteer);
                if(selected)partyChosen.Add(actor);
                string name=Name(actor);
                var item=new KRows.Item{Key=actor.ToString(),Text=name,Selected=selected};
                if(signup)
                {
                    void Toggle(){partyEdits[actor]=(name,!selected);RefreshParty();}
                    item.Select=Toggle;
                    item.Acts=new[]{new KRows.Act{Label=selected?"−":"+",Do=Toggle,Width=22}};
                    item.Badges=new[]{(volunteer?L.T("Записан"):L.T("Гость"),volunteer?DeskKit.Cold:DeskKit.Dim),
                        (selected?L.T("В игре"):L.T("Вне игры"),selected?DeskKit.Go:DeskKit.Dim)};
                }
                else if(over)
                {
                    if(winners.Contains(actor))item.Badges=new[]{(L.T("Победа"),DeskKit.Gold)};
                }
                else if(busy)
                {
                    bool chaser=chasers.Contains(actor),ice=frozen.Contains(actor);
                    item.Badges=new[]{(chaser?L.T("Водящий"):ice?L.T("Во льду"):partyMode=="hide"?L.T("Прячется"):L.T("Убегает"),
                        chaser?DeskKit.Hot:ice?DeskKit.Cold:DeskKit.Go)};
                }
                items.Add(item);
            }
            partyRows.Set(items);
            partyAll.Show(signup&&partyGuests.Length<=limit&&partyGuests.Length>0);
            partyVolunteers.Show(signup);
            DeskKit.Say(partyCount,signup?L.F("Выбрано {0} из {1}",partyChosen.Count,limit):results?L.F("Участники · {0}",players.Count):L.F("Свободные гости · {0}",items.Count));
            DeskKit.Say(partyFooter,signup?"":over?L.F("Победителей · {0}",winners.Count):
                !busy?L.T("Только гости пешком вне поезда и квест-комнат."):
                partyMode=="hide"?L.F("Осталось найти · {0}",players.Count-chasers.Count):
                partyMode=="freeze"?L.F("Во льду · {0}",frozen.Count):
                (int?)state["loser"]>0?L.F("Звезда в конце раунда у {0}",Name((int)state["loser"])):"");
        }
    }
}
