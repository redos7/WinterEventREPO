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
        static readonly int[] JailMinutes = { 1, 3, 5, 10 };
        MenuButton pickJail, pickFree, pickLook, jailBack;
        readonly List<MenuButton> jailFor = new List<MenuButton>();
        TextMeshProUGUI jailLine;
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
            jailLine = kit.Text("Jail line", root, 0, Main + 176, 90, 12, 11, DeskKit.Gold);
        }
        /// After the row's other buttons have been set for whoever is picked.
        void RefreshJail(JObject me, float px, float pw)
        {
            bool can = me != null && host && Prison.Known && picked != CabaretNetwork.Actor, sits = can && Prison.Sentence(picked, out _, out _);
            bool send = can && !sits && (string)me["role"]?["kind"] != "host", asks = send && jailAsked == picked;
            if (!asks) jailAsked = 0;
            DeskKit.Enable(pickJail, send && !asks); DeskKit.Enable(pickFree, sits); DeskKit.Enable(pickLook, sits); DeskKit.Enable(jailBack, asks);
            foreach (var b in jailFor) DeskKit.Enable(b, asks);
            DeskKit.Show(jailLine, sits || asks);
            if (sits || asks) { DeskKit.Enable(pickHome, false); DeskKit.Show(pickGift, false); }
            if (asks) DeskKit.Enable(pickRemove, false);
            if (sits) DeskKit.Relabel(pickLook, Visiting == RoomCount ? L.T("Назад в зал") : L.T("Заглянуть"));
            if (asks) DeskKit.Say(jailLine, L.T("на сколько?"));

            float x = px + 8, y = Main + 176;
            void Next(MenuButton b, float gap) { if (!b || !b.gameObject.activeSelf) return; kit.Place(b, x, y); x += CabaretPauseMenu.Fit(b, kit.Type) * .5f + gap; }
            if (sits || asks) { DeskKit.Put(jailLine.rectTransform, x, y - 9, asks ? 62 : 34, 18); x += asks ? 66 : 38; }
            Next(pickHome, 14); Next(pickGift, 14); Next(pickJail, 14);
            foreach (var b in jailFor) Next(b, 12);
            Next(jailBack, 0); Next(pickFree, 14); Next(pickLook, 0);
            string laid = picked + "|" + send + asks + sits + pickRemove.gameObject.activeSelf + DeskKit.Label(pickLook);
            if (laid != jailLaid) { jailLaid = laid; Wire(); }
        }
        void FrameJail()
        {
            if (jailLine && jailLine.gameObject.activeSelf && Prison.Sentence(picked, out ulong until, out _))
                DeskKit.Say(jailLine, PrisonRules.Clock(PrisonRules.Left(until, Prison.Now, NativeCabaretClient.TickHz)));
        }
        internal static string JailRefusal(string code) => code switch
        {
            "cannot_jail_host" => L.T("Ведущего в тюрьму не посадить"),
            "jail_full" => L.T("В тюрьме больше нет мест"),
            "invalid_seconds" => L.T("Такого срока нет"),
            "not_jailed" => L.T("Этот игрок уже не в тюрьме"),
            "jailed" => L.T("Игрок сейчас в тюрьме"),
            "no_pick" => L.T("Нужна кирка: они висят слева от угля"),
            "hands_full" => L.T("Руки заняты: сначала положите, что несёте"),
            "hopper_not_full" => L.T("Бункер ещё не полон"),
            "too_soon" or "out_of_reach" or "invalid_face" or "invalid_pipe" or "invalid_mark" => "",
            _ => null
        };
    }
}
