using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // The picked player's row of buttons as the prison changes it: «В тюрьму…» asks for how long, and whoever sits has the
    // time left, «Выпустить» and a look in.
    internal sealed partial class QuestConsole
    {
        static readonly int[] JailMinutes = { 1, 3, 5, 10, 20, 30 };
        // A world before 2.34.95 takes ten minutes at most.
        static bool JailTakes(int minutes) => minutes <= 10 || NativeCabaretClient.Implements("jail_long");
        MenuButton pickJail, pickFree, pickLook, jailBack, escape, wipe;
        readonly List<MenuButton> jailFor = new List<MenuButton>();
        TextMeshProUGUI jailLine, drawnBy;
        int jailAsked;
        // The world serves a press's number once, as with coins.
        static uint jailPress = (uint)UnityEngine.Random.Range(1, int.MaxValue / 2);
        string jailLaid = "";

        void BuildJail(RectTransform root)
        {
            pickJail = kit.Button(root, L.T("В тюрьму…"), () => { jailAsked = picked; Refresh(true); }, .5f);
            pickFree = kit.Button(root, L.T("Выпустить"), () => { if (picked != 0) Do(new JObject { { "do", "jail_free" }, { "actor", picked } }); }, .5f);
            pickLook = kit.Button(root, L.T("Заглянуть"), () =>
            {
                if (Visiting == RoomCount) { GoHome(); return; }
                visitWanted = RoomCount; visitAsked = Time.unscaledTime; homeWanted = false;
                Do(new JObject { { "do", "visit" }, { "room", "prison" } });
            }, .5f);
            jailBack = kit.Button(root, L.T("Отмена"), () => { jailAsked = 0; Refresh(true); }, .5f);
            foreach (int minutes in JailMinutes)
            {
                int m = minutes;
                jailFor.Add(kit.Button(root, m == 1 ? L.T("1 мин") : m.ToString(), () =>
                {
                    if (picked == 0) return;
                    Do(new JObject { { "do", "jail" }, { "actor", picked }, { "seconds", m * 60 }, { "press", unchecked(++jailPress) } });
                    jailAsked = 0; Refresh(true);
                }, .5f));
            }
            // For the whole evening, so it stands with what is for everybody.
            escape = kit.Button(root, L.T("Побег: нельзя"), () => { if (!PrisonEscape.Used || PrisonEscape.Allowed) PrisonEscape.Allow(!PrisonEscape.Allowed); }, .5f);
            wipe = kit.Button(root, L.T("Стереть рисунки"), () => { Prison.WipeSlate(); Refresh(true); }, .5f);
            drawnBy = kit.Text("Drawn by", root, 0, Main + 176, 200, 11, 10, DeskKit.Dim);
            jailLine = kit.Text("Jail line", root, 0, Main + 176, 90, 12, 11, DeskKit.Gold);
        }
        /// After the row's other buttons have been set for whoever is picked.
        void RefreshJail(JObject me, float px, float pw)
        {
            bool can = me != null && host && Prison.Known && picked != CabaretNetwork.Actor, sits = can && Prison.Sentence(picked, out _, out _);
            bool send = can && !sits && (string)me["role"]?["kind"] != "host", asks = send && jailAsked == picked;
            if (!asks) jailAsked = 0;
            DeskKit.Enable(pickJail, send && !asks); DeskKit.Enable(pickFree, sits); DeskKit.Enable(pickLook, sits); DeskKit.Enable(jailBack, asks);
            for (int i = 0; i < jailFor.Count; i++) DeskKit.Enable(jailFor[i], asks && JailTakes(JailMinutes[i]));
            DeskKit.Show(jailLine, sits || asks);
            if (sits || asks) { DeskKit.Enable(pickHome, false); DeskKit.Show(pickGift, false); }
            if (asks) DeskKit.Enable(pickRemove, false);
            if (sits) DeskKit.Relabel(pickLook, Visiting == RoomCount ? L.T("Назад в зал") : L.T("Заглянуть"));
            if (asks) DeskKit.Say(jailLine, L.T("на сколько?"));
            bool ways = host && PrisonEscape.Known;
            // Beside «Собрать всех», wherever that stands now.
            var home = me == null ? roots[Section.People] : pickRoot;
            if (escape.transform.parent != home) { escape.transform.SetParent(home, false); jailLaid = ""; }
            DeskKit.Enable(escape, ways);
            if (ways)
            {
                bool on = PrisonEscape.Allowed, over = PrisonEscape.Used;
                DeskKit.Relabel(escape, over ? on && PrisonEscape.Running ? L.T("Остановить побег") : L.T("Побег уже был") : on ? L.T("Побег: можно") : L.T("Побег: нельзя"));
                DeskKit.Colour(escape, over && !PrisonEscape.Running ? DeskKit.Dim : on ? DeskKit.Go : new Color(.7f, .76f, .82f));
                float call = CabaretPauseMenu.Fit(gather, kit.Type) * .5f + 14, wide = CabaretPauseMenu.Fit(escape, kit.Type) * .5f;
                if (me == null) kit.Place(escape, W - 12 - call - wide, Main + 9); else kit.Place(escape, px + pw - 8 - call - wide, Main + 202);
            }

            // Only while something is drawn: a wipe, and who it was (nobody but a host is told).
            if (host) Prison.AskNames();
            bool drawn = host && Prison.SlateDrawn; DeskKit.Enable(wipe, drawn); DeskKit.Show(drawnBy, drawn);
            if (drawn)
            {
                if (wipe.transform.parent != home) { wipe.transform.SetParent(home, false); drawnBy.transform.SetParent(home, false); jailLaid = ""; }
                // Under the row that is full already: beside the list's caption, or over «Все сразу».
                float right = me == null ? W - 12 : px + pw - 8, half = CabaretPauseMenu.Fit(wipe, kit.Type) * .5f, high = Main + (me == null ? 29 : 189);
                kit.Place(wipe, right - half, high); DeskKit.Put(drawnBy.rectTransform, right - half * 2 - 8 - 170, high - 9, 170, 18); drawnBy.alignment = TextAlignmentOptions.Right;
                DeskKit.Say(drawnBy, L.F("рисовал: {0}", Prison.SlateBy));
            }

            float x = px + 8, y = Main + 176;
            void Next(MenuButton b, float gap) { if (!b || !b.gameObject.activeSelf) return; kit.Place(b, x, y); x += CabaretPauseMenu.Fit(b, kit.Type) * .5f + gap; }
            if (sits || asks) { DeskKit.Put(jailLine.rectTransform, x, y - 9, asks ? 62 : 34, 18); x += asks ? 66 : 38; }
            Next(pickHome, 14); Next(pickGift, 14); Next(pickJail, 14);
            foreach (var b in jailFor) Next(b, 12);
            Next(jailBack, 0); Next(pickFree, 14); Next(pickLook, 0);
            string laid = picked + "|" + send + asks + sits + ways + drawn + pickRemove.gameObject.activeSelf + DeskKit.Label(pickLook);
            if (laid != jailLaid) { jailLaid = laid; Wire(); }
        }
        void FrameJail()
        {
            if (jailLine && jailLine.gameObject.activeSelf && Prison.Sentence(picked, out ulong until, out _))
                DeskKit.Say(jailLine, PrisonEscape.Runs(picked) ? L.T("в бегах") : PrisonRules.Clock(PrisonRules.Left(until, Prison.Now, NativeCabaretClient.TickHz)));
        }
        internal static string JailRefusal(string code) => code switch
        {
            "cannot_jail_host" => L.T("Ведущего в тюрьму не посадить"),
            "jail_full" => L.T("В тюрьме больше нет мест"),
            "invalid_seconds" => L.T("Такого срока нет"),
            "escape_used" => L.T("Побег сегодня уже был"),
            "escape_running" => L.T("Сейчас побег: подождите минуту"),
            "not_jailed" => L.T("Этот игрок уже не в тюрьме"),
            "already_jailed" => L.T("Вы уже в тюрьме"),
            "in_a_room" => L.T("Сначала закончите комнату"),
            "not_of_own_accord" => L.T("Вас посадил ведущий: выпустит он или время"),
            "not_now" => L.T("Не сейчас"),
            "jailed" => L.T("Игрок сейчас в тюрьме"),
            "no_pick" => L.T("Нужна кирка: они висят слева от угля"),
            "hands_full" => L.T("Руки заняты: сначала положите, что несёте"),
            "hopper_not_full" => L.T("Бункер ещё не полон"),
            _ => null
        };
    }
}
