using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    /// What stands on the device's screen (the device itself, its keys and its motion: EveningDevice.cs). A strip of tabs with
    /// the two keys that turn them at its ends, one page under it, one line at the bottom. Written five times a second; while a
    /// page is turned the two pages only move.
    internal sealed partial class EveningDevice
    {
        const int Wide = 512;                       // the picture's own units
        // The stock map's own inks: its green, the truck's cyan, the cart's orange.
        internal static readonly Color Back = new(.004f, .016f, .006f), Lit = new(.34f, 1f, .26f), Mid = new(.20f, .74f, .17f), Dim = new(.12f, .50f, .11f), Warm = new(1f, .56f, .16f), Cool = new(.30f, .92f, .90f), Bar = new(.03f, .17f, .035f),
            Chosen = new(.055f, .29f, .062f), Share = new(.07f, .36f, .06f), Won = new(.46f, .25f, .06f), Spent = new(.29f, .165f, .05f);
        // One size of words in the list, on the plates, under the list and in the last line (a unit is about 0.66 of a pixel at 1280x720).
        const float Words = 28, Tab = 30, Letter = 23, KeyWide = 44, KeyHigh = 30, Edge = 28, Side = 20, Full = Wide - Side * 2, Inner = Wide - Edge * 2; const int Lines = 7;
        const float Top = 73, Row = 36, Panel = Top + Row * Lines + 6; float Foot => High - 57;
        const TextAlignmentOptions ToRight = TextAlignmentOptions.Right, Middle = TextAlignmentOptions.Center;
        static string TabName(Page p) => p switch { Page.People => L.T("ГОСТИ"), Page.Stage => L.T("СЦЕНА"), Page.Bar => L.T("БАР"), _ => L.T("ОПРОС") };

        // ---- hints: always the same frame, in it a letter, an arrow or a mouse
        const string LeftB = "mouse0", RightB = "mouse1", Back4 = "mouse4", Ahead5 = "mouse5", ToTheRight = ">", ToTheLeft = "<";
        /// The key of a deed: 1 find, 2 call, 3 the favourite, 4 not to hear. While something is held by the grab button, the other key that does the same.
        static string KeyOf(int n) => Pad.On ? n == 1 ? ByButton ? Pad.Word("buttonWest") : Pad.Word("rightTrigger") : n == 2 ? Pad.Word("leftTrigger") : n == 3 ? ToTheRight : ToTheLeft : n == 1 ? RightB : n == 2 ? ByButton ? "R" : LeftB : n == 3 ? "F" : "M";
        static void Hint(EveningSheet s, string key, float x, float y, Color c)
        {
            s.Frame(x, y, c); float mid = y + KeyHigh / 2;
            if (key == ToTheLeft || key == ToTheRight) s.Arrow(x + 15, mid - 8, key == ToTheLeft, c);
            else if (key == LeftB || key == RightB) s.Mouse(key[5] - '0', x + 14.5f, mid - 10.5f, c);
            // A side button: the mouse and its number.
            else if (key.StartsWith("mouse")) { string number = key.Substring(5); float w = s.Measure(number, Letter), left = x + (KeyWide - 15 - 5 - w) / 2; s.Mouse(2, left, mid - 10.5f, c); s.Text(number, left + 20, mid, w + 4, Letter, c); }
            else s.Text(key, x, mid, KeyWide, Letter, c, Middle);
        }

        // ---- the strip and the last line
        void Bands(EveningSheet s)
        {
            // The slow bands of the stock screen.
            float roll = Now * 6 % 34; for (float y = roll - 34; y < High; y += 34) s.Plate(0, y, Wide, 12, new Color(.10f, .5f, .10f, .08f));
        }
        // Where each tab begins; the last one is the end. Alike as long as the longest name has room so; else (four of them) each gets what its name needs and an even share of the rest, in one size.
        readonly float[] tabs = new float[5];
        float Tabs(int count, float from, float end)
        {
            float room = end - from, w = room / count, type = Tab; bool even = true; for (int i = 0; i < count; i++) even &= ink.Measure(TabName(PageAt(i)), type) <= w - 2;
            float all = 0; if (!even) for (; ; type -= 1) { all = 0; for (int i = 0; i < count; i++) all += ink.Measure(TabName(PageAt(i)), type); if (all + count * 10 <= room || type <= 20) break; }
            tabs[0] = from; for (int i = 0; i < count; i++) tabs[i + 1] = tabs[i] + (even ? w : ink.Measure(TabName(PageAt(i)), type) + (room - all) / count); return type;
        }
        float Edges(float at, int count) { int i = Mathf.Clamp((int)at, 0, count - 1); return Mathf.Lerp(tabs[i], tabs[i + 1], at - i); }
        void Strip(EveningSheet s, float at)
        {
            // The device's rim stands before the upper corners of the glass: seen from the hand, at this height all left of 52 and right of
            // 460 is behind it. So the two keys stand inside of that.
            const float key = 60, x0 = key + KeyWide + 8; string back = TurnKey(-1), ahead = TurnKey(1); if (back.Length > 0) Hint(s, back, key, 30, Cool); if (ahead.Length > 0) Hint(s, ahead, Wide - key - KeyWide, 30, Cool);
            int count = Pages; float end = Wide - x0, u = Mathf.Repeat(at, count); float type = Tabs(count, x0, end);
            s.Plate(Side, 65, Full, 2, Dim);
            // The lit plate goes round as the pages do: out at one end, in at the other.
            float x = Edges(u, count), past = u + 1 - count; s.Plate(x, 20, (past > 0 ? end : Edges(u + 1, count)) - x, 46, Lit); if (past > .001f) s.Plate(x0, 20, Edges(past, count) - x0, 46, Lit);
            for (int i = 0; i < count; i++)
            {
                var page = PageAt(i); float off = Mathf.Abs(i - u); bool on = Mathf.Min(off, count - off) < .5f, asked = !on && page == Page.Poll && EveningAsk.Waiting, called = !on && i == 0 && EveningAsk.Caller != 0 && EveningAsk.Caller != Picked; float tx = tabs[i], w = tabs[i + 1] - tx;
                s.Text(TabName(page) + (called ? "!" : ""), tx - 4, 44, w + 8, type, on ? Back : asked || called ? Warm : Mid, Middle);
                if (called) s.Plate(tx + 6, 61, w - 12, 4, Warm);
                // What is asked waits so long: the line runs out with it.
                if (asked) { s.Plate(tx + 6, 61, w - 12, 4, Spent); s.Plate(tx + 6, 61, (w - 12) * EveningAsk.Share, 4, Warm); }
            }
        }
        /// The last line: what just came of a key, else what one may do; a key stands behind the words.
        void Footer(EveningSheet s, string words, Color c, string key = null)
        {
            const float side = 20; float mid = Foot + 25; s.Plate(Edge + 14, Foot, Wide - (Edge + 14) * 2, 2, Dim); if (key == null) { s.Text(words, side, mid, Wide - side * 2, Words, c, Middle); return; }
            float w = Mathf.Min(Wide - side * 2 - KeyWide - 10, s.Measure(words, Words) + 2), x = (Wide - w - KeyWide - 10) / 2; s.Text(words, x, mid, w, Words, c); Hint(s, key, x + w + 10, mid - KeyHigh / 2, Cool);
        }
        bool Answered(EveningSheet s)
        {
            string words = Now - saidAt < 3.2f ? saidShort.Length > 0 && s.Measure(said, Words) > Wide - 40 ? saidShort : said : EveningTrail.Said.Length > 0 && Now - EveningTrail.SaidAt < 3.2f ? EveningTrail.Said : null;
            if (words == null) return false; Footer(s, words, Warm); return true;
        }
        void LastLine(EveningSheet s, Page page) { if (page == Page.People) PeopleLine(s); else if (page == Page.Stage) StageLine(s); else if (page == Page.Bar) BarLine(s); else PollLine(s); }

        // ---- the guests
        int first;
        void People(EveningSheet s)
        {
            var all = Rows(); var teams = PlayerList.Teams; int me = CabaretNetwork.Actor, count = all.Count + 1;
            int at = Picked == 0 ? 0 : all.FindIndex(r => (int)r["actor"] == Picked) + 1; if (at == 0) Picked = 0;
            // The rows stand still; the list moves only when the picked one would leave it (one row of what comes is kept in sight).
            first = Mathf.Clamp(first, Mathf.Max(0, at - Lines + 2), Mathf.Max(0, at - 1)); first = Mathf.Clamp(first, 0, Mathf.Max(0, count - Lines));
            bool more = count > Lines; float right = Wide - Edge - (more ? 16 : 0);
            for (int i = 0; i < Lines && first + i < count; i++)
            {
                int n = first + i; float y = Top + i * Row, mid = y + 17; bool on = n == at;
                if (on) { s.Plate(Side, y, right - Side + 8, Row - 2, Chosen); s.Plate(Side, y, 5, Row - 2, Lit); }
                Color Ink(Color c) => on && c == Mid ? Lit : c;
                if (n == 0) { s.Text(L.T("Все гости"), Edge + 28, mid, 260, Words, Ink(Mid)); s.Text(all.Count.ToString(), right - 90, mid, 90, Words, Ink(Mid), ToRight); continue; }
                var row = all[n - 1]; int actor = (int)row["actor"]; string kind = RoleOf(row);
                // "!" has called me, a lit block speaks.
                if (actor == EveningAsk.Caller) s.Text("!", Edge, mid, 24, Words, Warm, Middle); else if (Speaks(actor)) s.Plate(Edge + 7, y + 8, 12, 19, Cool);
                string score = PlayerList.Points(actor)?.ToString() ?? "", side = kind == "guest" ? PlaceOf(row) : RoleWord(kind);
                const float sw = 54; s.Text(score, right - sw, mid, sw, Words, Ink(Mid), ToRight);
                float pw = side.Length > 0 ? Mathf.Min(156, s.Measure(side, Words) + 4) : 0; if (pw > 0) s.Text(side, right - sw - pw, mid, pw, Words, kind == "guest" ? Ink(Mid) : Warm, ToRight);
                float x = Edge + 28, room = right - sw - pw - 10 - x; if (EveningAsk.Star == actor) { s.Star(x + 11, mid, 12, Warm); x += 31; room -= 31; }
                string you = actor == me ? " (" + L.T("вы") + ")" : ""; float yw = you.Length > 0 ? s.Measure("." + you, Words) - s.Measure(".", Words) + 3 : 0; string name = NameOf(row); float nw = Mathf.Min(room - yw, s.Measure(name, Words) + 3);
                var c = actor == me ? Cool : kind != "guest" ? Warm : Ink(Mid); s.Text(name, x, mid, nw, Words, c); if (yw > 0) s.Text(you, x + nw - 3, mid, yw, Words, c);
            }
            if (more) { float h = Row * Lines - 4, w = Mathf.Max(22, h * Lines / count); s.Plate(Wide - Edge - 5, Top, 6, h, Bar); s.Plate(Wide - Edge - 5, Top + (h - w) * first / Mathf.Max(1, count - Lines), 6, w, Lit); }
            // Under the list, always at the same place: the picked one, and what may be done.
            s.Plate(Side, Panel, Full, 2, Dim); float under = Panel + 24;
            if (at == 0) s.Text(L.T("Кого ищете?"), Side + 2, under, Full, Words, Lit);
            else
            {
                var row = all[at - 1]; string kind = RoleOf(row), name = NameOf(row); int team = PlayerList.TeamOf(teams, Picked); var title = Titles.Of(Picked);
                float nw = Mathf.Min(s.Measure(name, Words) + 3, Full * .62f), room = Full - 4 - nw - 18; string about = "";
                // As much of what is said of them as the line holds, whole words of it.
                foreach (string word in new[] { PlaceOf(row), kind != "guest" ? RoleWord(kind) : "", title != null ? "«" + title.Text + "»" : "", team != 0 ? PlayerList.TeamLabel(teams, team) : "" })
                {
                    if (word.Length == 0) continue; string longer = about.Length > 0 ? about + " · " + word : word; if (about.Length == 0 || s.Measure(longer, Words) + 3 <= room) about = longer;
                }
                s.Text(name, Side + 2, under, nw, Words, Lit); if (about.Length > 0) s.Text(about, Wide - Side - 2 - room, under, room, Words, Mid, ToRight);
            }
            Deeds(s, at == 0, at != 0 && Picked == me);
        }
        /// Four plates, the upper two brighter: the left finger's and the right one's; each deed always at its own place. What came
        /// of a press is told on the plate itself. What cannot be done now is dim; a guest who is nowhere to be found is not dimmed
        /// before one has asked: the one sentence says it, whatever the reason.
        const float Half = 233, High4 = 36, Upper = Panel + 45, Under4 = Upper + 39, OnTheRight = Side + Full - Half;
        void Deeds(EveningSheet s, bool nobody, bool myself)
        {
            if (myself)
            {
                if (!Prison.OwnKnown || Hosting) { s.Text(L.T("это вы: друзья видят вас в этом списке"), Side + 2, Upper + 18, Full, Words, Mid); return; }
                bool sits = Prison.Sits(CabaretNetwork.Actor), own = sits && Prison.Own(CabaretNetwork.Actor);
                Deed(s, 1, OnTheRight, Upper, sits ? L.T("на свободу") : AskedIn ? L.T("точно?") : L.T("в тюрьму"), sits && !own || PartyGame.Running, true, AskedIn); s.Text(L.T("это вы"), Side + 2, Upper + 18, Half - 8, Words, Mid); return;
            }
            bool quiet = PartyGame.Running || EveningAsk.ShutHere != null, atBars = Prison.AtTheBars, visit = !nobody && Prison.Visitable(Picked), led = EveningTrail.On && (nobody || EveningTrail.Goal == Picked);
            if (EveningAsk.Supported)
            {
                bool all = nobody && Hosting; int wait = nobody && !Hosting ? 0 : EveningAsk.CallWait(Picked);
                Deed(s, 2, Side, Upper, wait <= 0 ? all ? L.T("позвать всех") : L.T("позвать") : (EveningAsk.Called(Picked) ? L.T("позвали") : L.T("позвать")) + " · " + wait + L.T(" с"), quiet || nobody && !Hosting, true, false, wait > 0 ? EveningAsk.CallFilled(Picked) : -1);
            }
            bool refused = !nobody && sought == Picked && EveningTrail.Said == L.T("Сейчас не найти") && Now - EveningTrail.SaidAt < 3.2f;
            if (led && !atBars) Deed(s, 1, OnTheRight, Upper, EveningTrail.Thinking ? L.T("ищу дорогу…") : L.T("идём · ") + Mathf.RoundToInt(EveningTrail.Left) + L.T(" м"), false, true, true);
            else Deed(s, 1, OnTheRight, Upper, atBars ? L.T("вернуться") : visit ? L.T("навестить") : L.T("найти"), !atBars && (nobody || PartyGame.Running || quiet && !visit || refused), true);
            if (!EveningAsk.Supported) return;
            Deed(s, 3, Side, Under4, L.T("избранное"), nobody || EveningAsk.Result != null, false, !nobody && EveningAsk.Star == Picked, -1, true);
            // Only somebody who has called can be unheard: else there is nothing here.
            if (!nobody && EveningAsk.HasCalled(Picked)) Deed(s, 4, OnTheRight, Under4, EveningAsk.Muted(Picked) ? L.T("снова слышать") : L.T("не слышать"), false);
        }
        void Deed(EveningSheet s, int key, float x, float y, string word, bool off, bool chief = false, bool on = false, float filled = -1, bool star = false)
        {
            // Just pressed: the plate gives way for a moment.
            bool waits = filled >= 0 && !off, give = pressed == key && Now - pressedAt < Give; if (give) y += 2; x += Shaken(key); Color Bright(Color c) => give ? Color.Lerp(c, on ? Warm : Lit, .25f) : c;
            s.Plate(x, y, Half, High4, Bright(on ? Spent : chief && !off && !waits ? Chosen : Bar)); if (waits) s.Plate(x, y, Half * Mathf.Clamp01(filled), High4, Bright(Chosen));
            var c = on ? Warm : off ? Dim : waits ? Mid : Lit; Hint(s, KeyOf(key), x + 5, y + 3, off || waits ? Dim : Cool); float wx = x + KeyWide + 17, mid = y + High4 / 2;
            if (star) { s.Star(wx + 11, mid, 12, c, !on); wx += 31; } s.Text(word, wx, mid, x + Half - 4 - wx, Words, c);
        }
        void PeopleLine(EveningSheet s)
        {
            if (Answered(s)) return;
            if (EveningTrail.Thinking) Footer(s, L.T("Ищу дорогу…"), Mid);
            else if (EveningTrail.On) Footer(s, L.T("идите за звездой") + (EveningTrail.Goal == Picked ? "" : " · " + Mathf.RoundToInt(EveningTrail.Left) + L.T(" м")), Warm);
            else if (PartyGame.Running) Footer(s, L.T("Идёт игра: искать и звать нельзя"), Mid);
            else if (EveningAsk.Caller != 0 && EveningAsk.Caller == Picked) Footer(s, L.T("Зовёт ") + EveningPlaces.Towards(EveningAsk.CallPlace), Warm, KeyOf(1));
            else if (EveningAsk.Result != null && Picked != 0) Footer(s, L.T("Избранное уже подсчитано"), Mid);
            else { var all = Rows(); int at = Picked == 0 ? 0 : all.FindIndex(r => (int)r["actor"] == Picked) + 1; Footer(s, (Pad.On ? L.T("крестовина: выбрать гостя") : L.T("колесо: выбрать гостя")) + (at > 0 ? " · " + at + L.T(" из ") + all.Count : ""), Mid); }
        }
        static string RoleWord(string kind) => kind == "host" ? L.T("ведущий") : kind == "dj" ? L.T("диджей") : kind == "operator" ? L.T("оператор") : kind == "jury" ? L.T("жюри") : kind == "bartender" ? L.T("бармен") : "";

        // ---- the stage: who and what is on, and what comes
        static List<JObject> Asks => (Karaoke.State?["asks"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        static string FilmTitle(int item) { var q = (NativeCabaretClient.World?["screen"]?["queue"] as JArray)?.OfType<JObject>().FirstOrDefault(x => (int?)x["item"] == item); string t = (string)q?["title"]; return string.IsNullOrEmpty(t) ? L.T("видео") : t; }
        void Stage(EveningSheet s)
        {
            if (Wishing) { Wishes(s); return; }
            float y = Top + 5; string who = null, what = L.T("Сцена пока свободна"); double at = 0, whole = 0; var run = Karaoke.Run; var play = ScreenConsole.Play;
            if (run != null)
            {
                who = Karaoke.Title(Karaoke.RunSong); what = (string)run["name"] + " · " + Karaoke.PhaseLabel(Karaoke.Phase);
                if (Karaoke.Phase == "singing") { whole = (double?)Karaoke.RunSong?["duration"] ?? 0; at = Karaoke.ResultAge; }
            }
            else if (play != null) { who = FilmTitle((int?)play["item"] ?? 0); what = (bool?)play["playing"] == true ? L.T("на экране зала") : L.T("на экране · пауза"); at = ScreenConsole.Position(play); whole = (double?)play["duration"] ?? 0; }
            else
            {
                var dj = Rows().FirstOrDefault(r => RoleOf(r) == "dj");
                if (dj != null) { who = NameOf(dj); what = L.T("за пультом диджея"); }
            }
            const float huge = 54, big = 40; var asks = Asks; int film = ScreenConsole.NextItem;
            // Singers wait and a film as well: both are said (a song's own video in the queue is the song, not a film).
            if (asks.Count > 0 && film != 0 && ((Karaoke.State?["songs"] as JArray)?.Any(q => (int?)q["item"] == film) ?? false)) film = 0;
            if (who != null)
            {
                s.Text(L.T("СЕЙЧАС"), Edge, y + 14, Inner, Words, Mid); y += 32;
                // A long title gets smaller, a longer one takes two lines, but leaves the queue its room.
                float size = s.Measure(who, huge) <= Inner ? huge : s.Measure(who, 44) <= Inner ? 44 : 0; if (size > 0) { s.Text(who, Edge, y + 31, Inner, size, Lit); y += 64; }
                else { size = s.Height(who, big, Inner, -26) <= 90 ? big : 34; s.Lines(who, Edge, y, Inner, 84, size, Lit, TextAlignmentOptions.Left, -26); y += 88; }
                s.Text(what, Edge, y + 19, Inner, 34, Warm); y += 45;
            }
            else { s.Text(what, Edge, y + 40, Inner, 48, Lit, Middle); s.Text(L.T("Спойте первым: Esc, «Караоке»"), Side, y + 92, Full, Words, Mid, Middle); y += 134; }
            if (whole > 0)
            {
                s.Plate(Edge, y, Inner, 16, Bar * 1.5f); s.Plate(Edge, y, Inner * Mathf.Clamp01((float)(at / whole)), 16, Lit); y += 18;
                s.Text(Karaoke.Clock(Math.Min(at, whole)), Edge, y + 17, 150, Words, Lit); s.Text(L.T("осталось ") + Karaoke.Clock(Math.Max(0, whole - at)), Edge, y + 17, Inner, Words, Mid, ToRight); y += 38;
            }
            s.Plate(Side, y, Full, 2, Dim); y += 5; s.Text(L.T("ДАЛЬШЕ"), Edge, y + 15, Inner, Words, Mid);
            if (asks.Count == 0) { string next = film != 0 ? FilmTitle(film) : L.T("пока ничего"); s.Text(next, Edge, y + 54, Inner, s.Measure(next, big) <= Inner ? big : Words, Lit); return; }
            // The next three who sing, then a film for the screen; with a long title above and all of that waiting the film stands beside the word.
            int singers = Mathf.Min(3, asks.Count), rows = singers + (film != 0 ? 1 : 0); float space = Foot - 3 - (y + 32), high = Mathf.Min(Row, space / rows); bool beside = high < 29; if (beside) high = Mathf.Min(Row, space / singers);
            if (beside && film != 0) { float left = Edge + s.Measure(L.T("ДАЛЬШЕ"), Words) + 18; s.Text(L.T("на экран: ") + FilmTitle(film), left, y + 15, Wide - Edge - left, Words, Mid, ToRight); }
            y += 32;
            void Next(string number, string name, string song, bool mine)
            {
                float mid = y + (high - 2) / 2, x = Edge; if (mine) s.Plate(Side, y, Full, high - 2, Chosen); if (number.Length > 0) { s.Text(number, x, mid, 26, Words, mine ? Cool : Mid); x += 28; }
                // The name is whole as long as the song has a third of the line.
                float nw = Mathf.Min(s.Measure(name, Words) + 3, Inner * .56f), sx = x + nw + 14; s.Text(name, x, mid, nw, Words, mine ? Cool : Mid); s.Text(song, sx, mid, Wide - Edge - sx, Words, mine ? Lit : Mid, ToRight); y += high;
            }
            for (int i = 0; i < singers; i++)
            {
                bool mine = (int?)asks[i]["actor"] == CabaretNetwork.Actor; string name = PlayerList.DisplayName(0, (string)asks[i]["name"]);
                Next((i + 1).ToString(), name + (mine ? " (" + L.T("вы") + ")" : ""), Karaoke.Title(Karaoke.Song((int?)asks[i]["song"] ?? 0)), mine);
            }
            if (film != 0 && !beside) Next("", L.T("на экран: ").TrimEnd(), FilmTitle(film), false);
        }
        void StageLine(EveningSheet s)
        {
            if (Wishing) { WishLine(s); return; }
            var asks = Asks; int mine = asks.FindIndex(a => (int?)a["actor"] == CabaretNetwork.Actor);
            // (Who sings next stands in the list above; one's own place is said with it.)
            if (MayWish) { int own = ScreenWishes.Mine.Count; Footer(s, mine >= 0 ? L.T("Караоке: вы ") + (mine + 1) + L.T("-й из ") + asks.Count + " · " + L.T("видео") : own > 0 ? L.T("Мои видео: ") + own : L.T("предложить видео"), mine >= 0 ? Warm : Mid, KeyOf(2)); return; }
            Footer(s, mine >= 0 ? L.T("Караоке: вы ") + (mine + 1) + L.T("-й из ") + asks.Count : asks.Count > 0 ? L.T("В очереди караоке: ") + asks.Count : L.T("Очередь караоке пуста"), mine >= 0 ? Warm : Mid);
        }

        // ---- the question
        void Poll(EveningSheet s)
        {
            var p = EveningAsk.Poll;
            if (p == null) { s.Lines(EveningAsk.Result != null ? L.T("Любимец вечера: ") + EveningAsk.Names(EveningAsk.Winners) : L.T("Ведущий пока ни о чём не спрашивает"), Edge, Top + 40, Inner, 220, 48, EveningAsk.Result != null ? Warm : Mid, Middle); return; }
            var answers = EveningAsk.Answers(p); var votes = EveningAsk.Votes(p); int n = answers.Length; if (n == 0 || votes.Length != n) return;
            bool see = EveningAsk.Shares, over = EveningAsk.Over; int sum = votes.Sum(), all = Mathf.Max(1, sum), most = votes.Max(), my = EveningAsk.Mine; string ask = Titles.Plain((string)p["text"]);
            // A short question on one line, a long one on two or three; the answers share the rest, all of them in one size.
            bool one = s.Measure(ask, 48) <= Inner; float room = one ? 70 : 100, line = Mathf.Min(92, (Foot - 4 - Top - room) / n); room = Foot - 4 - Top - line * n;
            if (one) s.Text(ask, Edge, Top + room / 2 - 2, Inner, 48, Lit); else { float q = 40; while (q > Words && s.Height(ask, q, Inner, -26) > room - 2) q -= 6; s.Lines(ask, Edge, Top - 2, Inner, room, Mathf.Max(q, Words), Lit, TextAlignmentOptions.Left, -26); }
            float word = 40, wide = Wide - Side - 12 - (Side + 14 + KeyWide + 14) - (see ? 96 : 0); if (answers.Any(a => s.Measure(a, word) > wide)) word = 32;
            // At the end the one with the most votes is on top.
            var rows = Enumerable.Range(0, n).ToArray(); if (over) rows = rows.OrderByDescending(i => votes[i]).ToArray(); float y = Top + room;
            foreach (int i in rows)
            {
                bool mine = my == i, won = over && votes[i] == most && sum > 0, on = i == answer && EveningAsk.MayVote; float share = (float)votes[i] / all, high = line - (n > 3 ? 8 : 12), mid = y + high / 2; var c = mine ? Warm : Lit;
                s.Plate(Side, y, Full, high, on ? Chosen : Bar); if (see) s.Plate(Side, y, Full * share, high, won ? Won : Share); if (on || mine) s.Plate(Side, y, 5, high, mine ? Warm : Lit);
                if (won) s.Star(Side + 14 + KeyWide / 2, mid, 16, Warm); else Hint(s, (i + 1).ToString(), Side + 14, mid - KeyHigh / 2, mine ? Warm : EveningAsk.MayVote ? Cool : Mid);
                s.Text(answers[i], Side + 14 + KeyWide + 14, mid, wide, word, c); if (see) s.Text(Mathf.RoundToInt(share * 100) + "%", Wide - Side - 12 - 110, mid, 110, word, c, ToRight);
                y += line;
            }
        }
        void PollLine(EveningSheet s)
        {
            var p = EveningAsk.Poll; var answers = EveningAsk.Answers(p); if (p == null || answers.Length == 0) { Footer(s, "", Mid); return; }
            string clock = Karaoke.Clock(Mathf.CeilToInt(EveningAsk.Left)); int my = EveningAsk.Mine, sum = EveningAsk.Votes(p).Sum();
            if (EveningAsk.Over) Footer(s, L.T("Итог · голосов: ") + sum + (my >= 0 && my < answers.Length ? " · " + L.T("ваш: ") + answers[my] : ""), Warm);
            else if (!EveningAsk.MayVote) Footer(s, L.T("Ответили: ") + sum + " · " + L.T("осталось ") + clock, Mid);
            else if (my >= 0 && my < answers.Length) Footer(s, L.T("Ваш ответ: ") + answers[my] + " · " + clock, Warm);
            else Footer(s, clock + " · " + (Pad.On ? L.T("крестовина и") : L.T("цифра или колесо и")), Warm, KeyOf(Pad.On ? 1 : 2));
        }
    }
}
