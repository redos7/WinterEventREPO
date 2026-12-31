using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// The poll, the star and the call, as the world has them (Server/src/evening.rs, `evening`). The world tells totals only:
    /// one's own answer and one's own star are remembered here. A world without "evening_tab" has none of the three, and the
    /// device leaves them out.
    internal static class EveningAsk
    {
        internal static bool Supported => NativeCabaretClient.Implements("evening_tab");
        static JObject State => Supported ? NativeCabaretClient.World?["evening"] as JObject : null;
        static int Me => CabaretNetwork.Actor;
        static bool Host => (string)StageRoles.Mine?["role"]?["kind"] == "host";
        static void Send(JObject e) => NativeCabaretClient.AnyAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "evening" }, { "e", e } } } });
        static float Seconds(ulong until) { ulong now = NativeCabaretClient.FestiveTick; return until > now ? (until - now) / NativeCabaretClient.TickHz : 0; }
        static float Age(JToken tick) { ulong now = NativeCabaretClient.FestiveTick, at = (ulong?)tick ?? 0; return now > at ? (now - at) / NativeCabaretClient.TickHz : 0; }
        /// This evening of this room: another one knows nothing of the last one's answers.
        static string Evening => NativeCabaretClient.RoomKey + "|" + NativeCabaretClient.World?["epoch"];

        // ---- the poll
        internal static JObject Poll => State?["poll"] as JObject;
        internal static int PollN => (int?)Poll?["n"] ?? 0;
        internal static bool Over => (bool?)Poll?["over"] == true;
        internal static string[] Answers(JObject p) => (p?["answers"] as JArray)?.Select(a => Titles.Plain((string)a)).ToArray() ?? Array.Empty<string>();
        internal static int[] Votes(JObject p) => (p?["votes"] as JArray)?.Select(v => (int)v).ToArray() ?? Array.Empty<int>();
        internal static float Left => Poll == null ? 0 : Seconds((ulong?)Poll["until"] ?? 0);
        /// How much of its time an open question still has (1 .. 0): of the longest I have seen it have, the world tells only its end.
        internal static float Share => whole > 0 && wholeOf == PollN ? Mathf.Clamp01(Left / whole) : 1;
        static float whole; static int wholeOf;
        static string votedIn; static int votedN, voted = -1;
        internal static int Mine => votedN == PollN && votedN != 0 && votedIn == Evening ? voted : -1;
        /// The shares are for whoever has answered, for the host, and for everybody at the end.
        internal static bool Shares => Over || Host || Mine >= 0;
        internal static bool MayVote => Poll != null && !Over && !Host;
        /// Something is asked that waits for my answer.
        internal static bool Waiting => MayVote && Mine < 0;
        internal static void Vote(int i)
        {
            if (!MayVote || i < 0 || i >= Answers(Poll).Length || Mine == i) return;
            votedIn = Evening; votedN = PollN; voted = i; Send(new JObject { { "op", "vote" }, { "n", votedN }, { "answer", i } });
        }
        internal static void Ask(string text, IEnumerable<string> answers, int seconds) => Send(new JObject { { "op", "ask" }, { "text", text }, { "answers", new JArray(answers) }, { "seconds", seconds } });
        internal static void End() { if (PollN != 0) Send(new JObject { { "op", "ask_end" }, { "n", PollN } }); }
        internal static int Able => (int?)State?["able"] ?? 0;
        internal static int Guests => (int?)State?["guests"] ?? 0;

        // ---- the star
        static string starIn, starName; static int starTo; static float starAt = -100;
        internal static int Stars => (int?)State?["stars"] ?? 0;
        internal static JObject Result => State?["result"] as JObject;
        /// Whom mine is with: by connection, else (they left and came back) by name.
        internal static int Star
        {
            get
            {
                if (starName == null || starIn != Evening) return 0;
                if ((string)NativeCabaretClient.PlayerRow(starTo)?["name"] == starName) return starTo;
                var row = (NativeCabaretClient.World?["players"] as JArray)?.OfType<JObject>().FirstOrDefault(p => (string)p["name"] == starName);
                return row == null ? 0 : starTo = (int)row["actor"];
            }
        }
        internal static bool Give(int actor)
        {
            if (Result != null) return false;
            bool back = actor == 0 || Star == actor; starIn = Evening; starAt = Time.unscaledTime;
            starTo = back ? 0 : actor; starName = back ? null : (string)NativeCabaretClient.PlayerRow(actor)?["name"];
            Send(new JObject { { "op", "star" }, { "actor", starTo } }); return true;
        }
        internal static void Announce() => Send(new JObject { { "op", "star_announce" } });
        internal static string[] Winners => (Result?["names"] as JArray)?.Select(n => PlayerList.DisplayName(0, (string)n)).ToArray() ?? Array.Empty<string>();
        internal static string Names(string[] all) => all.Length < 2 ? string.Concat(all) : string.Join(", ", all.Take(all.Length - 1)) + L.T(" и ") + all[all.Length - 1];

        // ---- the calls
        internal const float CallLasts = 60;
        static readonly HashSet<string> calledMe = new(), muted = new();
        static JObject last; static string lastIn;
        /// The latest call to me that I still may follow; 0: none.
        internal static int Caller => last != null && !Shut(Me) && lastIn == Evening && !PartyGame.Running && Age(last["tick"]) < CallLasts && !Muted((int)last["by"]) && NativeCabaretClient.PlayerRow((int)last["by"]) != null ? (int)last["by"] : 0;
        internal static string CallPlace => EveningPlaces.Named((string)last?["place"]);
        /// In the prison mine: nobody finds them there, calls them, or is called by them.
        internal static bool Shut(int actor) => Prison.Sentence(actor, out _, out _);
        static string RawName(int actor) => (string)NativeCabaretClient.PlayerRow(actor)?["name"];
        internal static bool HasCalled(int actor) => RawName(actor) is string n && calledMe.Contains(n);
        internal static bool Muted(int actor) => RawName(actor) is string n && muted.Contains(n);
        internal static bool Mute(int actor)
        {
            string n = RawName(actor); if (n == null) return false; bool on = !muted.Contains(n); if (on) muted.Add(n); else muted.Remove(n);
            Send(new JObject { { "op", "mute" }, { "actor", actor }, { "on", on } }); return on;
        }
        /// Seconds until I may call them (0: everybody) again, as far as my own calls and the world's answers tell.
        internal static int CallWait(int actor) { float now = Time.unscaledTime, until = Longest(actor).until; return until > now ? Mathf.CeilToInt(until - now) : 0; }
        /// How much of that wait is over (0 .. 1).
        internal static float CallFilled(int actor) { var (from, until) = Longest(actor); return until > from ? Mathf.Clamp01((Time.unscaledTime - from) / (until - from)) : 1; }
        static (float from, float until) Longest(int actor) { var one = actor == 0 ? nextAll : nextOne.TryGetValue(actor, out var t) ? t : default; return one.until > nextAny.until ? one : nextAny; }
        static (float from, float until) nextAny, nextAll; static readonly Dictionary<int, (float from, float until)> nextOne = new(); static int calledLast;
        /// My own call to them is out, and the world has not refused it.
        internal static bool Called(int actor) => called.Contains(actor) && (actor == 0 ? nextAll : nextOne.TryGetValue(actor, out var t) ? t : default).until > Time.unscaledTime;
        static readonly HashSet<int> called = new();
        static void Wait(int actor, float until) { called.Remove(actor); var was = actor == 0 ? nextAll : nextOne.TryGetValue(actor, out var t) ? t : default; var now = (was.until > Time.unscaledTime ? was.from : Time.unscaledTime, until); if (actor == 0) nextAll = now; else nextOne[actor] = now; }
        /// For what is seen of a call in the world (CallSignal): I call (an actor; 0: everybody), somebody calls me (the world's own row:
        /// n, by, to, place, tick); whoever is not heard is not told.
        internal static event Action<int> Calling; internal static event Action<JObject> CalledMe;
        internal static void Call(int actor) { calledLast = actor; called.Add(actor); float now = Time.unscaledTime; nextAny = (now, now + 20); if (actor == 0) nextAll = (now, now + 120); else nextOne[actor] = (now, now + 60); sentAt = Time.unscaledTime; Send(new JObject { { "op", "call" }, { "actor", actor } }); Calling?.Invoke(actor); CallSignal.Rang(actor); }
        /// Why one can neither call nor look for anybody from where one stands oneself, in the world's own words (evening.rs evening_shut);
        /// null: one can. One's own place is no secret to oneself; of the other one's place nothing is ever said.
        internal static string ShutHere
        {
            get
            {
                var me = StageRoles.Mine; if (me == null || (bool?)me["role"]?["hidden"] == true || StageRoles.Flying) return null; var wing = me["wing"];
                if (Shut(Me) || Prison.Title(wing) != null) return "prison"; if ((bool?)me["riding"] == true) return "train";
                if (wing != null && wing.Type != JTokenType.Null) return "room"; if ((bool?)me["doorway"] == true) return "secret";
                return EveningPlaces.Public(me) ? null : "away";
            }
        }
        /// The same said to the guest: what is wrong, and what to do.
        internal static string WhyNot(string code, bool call) => code switch
        {
            "prison" => call ? L.T("Из тюрьмы никого не позвать") : L.T("Из тюрьмы никого не найти"),
            "train" => call ? L.T("Из поезда не позвать: сначала сойдите") : L.T("Из поезда не найти: сначала сойдите"),
            "room" => call ? L.T("Из комнаты не позвать: выйдите к гостям") : L.T("Из комнаты не найти: выйдите к гостям"),
            "secret" => call ? L.T("Место тайное: позвать отсюда нельзя") : L.T("Место тайное: найти отсюда нельзя"),
            _ => call ? L.T("Здесь не позвать: выйдите во двор или в зал") : L.T("Здесь не найти: выйдите во двор или в зал")
        };
        /// The world would not have the call after all: whoever shows it takes it back.
        internal static event Action<int> NotCalled;
        /// The world would not have it: why, once.
        static float sentAt = -100, errorSeen;
        internal static string Refused()
        {
            string e = NativeCabaretClient.LastError; float at = NativeCabaretClient.LastErrorAt;
            if (e == null || at == errorSeen || at < Mathf.Max(sentAt, starAt) - .1f || Time.unscaledTime - at > 2) return null;
            errorSeen = at;
            if (e.StartsWith("call_wait:", StringComparison.Ordinal) && int.TryParse(e.Substring(10), out int wait)) Wait(calledLast, at + wait);
            if (e.StartsWith("call_wait:", StringComparison.Ordinal)) return L.T("Позвать снова через ") + e.Substring(10) + L.T(" с");
            if (e == "call_busy") Wait(calledLast, at + 15);
            if (e == "call_busy") return L.T("Гостя уже зовут");
            // (From where I stand it cannot be called: no wait has begun, neither there nor here.)
            bool from = e.StartsWith("call_from:", StringComparison.Ordinal); if (from) { nextAny = default; if (calledLast == 0) nextAll = default; else nextOne.Remove(calledLast); }
            if (from || e == "call_unreachable" || e == "party_running") called.Remove(calledLast); if (from || e.StartsWith("call_", StringComparison.Ordinal) || e == "party_running") NotCalled?.Invoke(calledLast);
            if (from) return WhyNot(e.Substring(10), true);
            if (e == "call_unreachable") return L.T("Сейчас не найти");
            if (e == "party_running") return L.T("Пока идёт игра, никого не зовут");
            if (e == "stars_announced") { starName = null; return L.T("Избранное уже подсчитано"); }
            return null;
        }

        // ---- told to me: a question, its result, a call, the favourite
        static string heardIn; static int heardPoll, heardOver, heardCall, heardResult; static string greeted; static bool tabSaid;
        internal static void Tick(bool open)
        {
            var s = State; if (s == null || Me <= 0) { greeted = null; return; }
            string who = Evening + "|" + Me;
            if (greeted != who) { greeted = who; tabSaid = false; Send(new JObject { { "op", "hello" } }); foreach (string quiet in muted) if ((NativeCabaretClient.World["players"] as JArray)?.FirstOrDefault(p => (string)p["name"] == quiet) is JObject row) Send(new JObject { { "op", "mute" }, { "actor", (int)row["actor"] }, { "on", true } }); }
            if (open != tabSaid) { tabSaid = open; Send(new JObject { { "op", "tab" }, { "on", open } }); }
            bool first = heardIn != Evening; heardIn = Evening; if (first) heardPoll = heardOver = heardCall = heardResult = 0;
            // The host has begun another evening: nobody has given a star in it.
            if (starName != null && Stars == 0 && Time.unscaledTime - starAt > 4) starName = null;
            var p = Poll; int n = PollN; if (wholeOf != n || Left > whole) { wholeOf = n; whole = Left; }
            if (p != null && n != heardPoll) { heardPoll = n; if (!Over && MayVote) NoticeCards.Show(NoticeIcon.Stage, L.T("Ведущий спрашивает"), EveningDevice.KeyName + L.T(" — ответить"), key: "ask", seconds: 8); else if (Over) heardOver = n; }
            if (p != null && Over && n != heardOver)
            {
                heardOver = n; var votes = Votes(p); int all = votes.Sum(), most = votes.Length > 0 ? votes.Max() : 0; var answers = Answers(p);
                if (!first && all > 0) NoticeCards.Show(NoticeIcon.Solved, L.T("Итог опроса: ") + Names(answers.Where((_, i) => votes[i] == most).ToArray()), Mathf.RoundToInt(100f * most / all) + "% · " + L.T("голосов: ") + all, key: "ask", seconds: 8);
            }
            var r = Result; int rn = (int?)r?["n"] ?? 0;
            if (rn != heardResult)
            {
                heardResult = rn;
                if (rn != 0 && Age(r["tick"]) < 10 && (ulong?)r["tick"] > 0)
                {
                    var names = Winners; int stars = (int?)r["stars"] ?? 0;
                    NoticeCards.Show(NoticeIcon.Title, (names.Length > 1 ? L.T("Любимцы вечера: ") : L.T("Любимец вечера: ")) + Names(names), StarsWord(stars), key: "favourite", seconds: 14);
                }
            }
            foreach (var c in (s["calls"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
            {
                int cn = (int)c["n"], by = (int)c["by"], to = (int)c["to"]; if (cn <= heardCall && !first) continue; heardCall = Mathf.Max(heardCall, cn);
                if (by == Me || to != 0 && to != Me || RawName(by) == null || Shut(Me)) continue;
                calledMe.Add(RawName(by)); if (Muted(by)) continue;
                last = c; lastIn = Evening; if (Age(c["tick"]) > 8) continue; CalledMe?.Invoke(c);
                NoticeCards.Show(NoticeIcon.Mail, PlayerList.DisplayName(by, RawName(by)) + L.T(" зовёт ") + EveningPlaces.Towards(CallPlace), EveningDevice.KeyName + L.T(" — показать дорогу"), key: "call" + by, seconds: 8);
            }
        }
        internal static string StarsWord(int n) => L.T("в избранном у ") + L.N(n, L.T("гостя|гостей|гостей"));
    }
}
