using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// (2.37) The videos the guests suggest for the stage screen, as the world has them (Server/src/screen_wishes.rs, `screen_wishes`).
    /// The host sees all of them (QuestConsole «Сцена»: DeskWishes.cs), a guest their own on the device in the hand
    /// (EveningWishes.cs), nobody anybody else's. A world without "screen_wishes" has none of it, and nothing here shows.
    internal static class ScreenWishes
    {
        internal sealed class Row
        {
            internal int N; internal string Id, Source, State, Error; internal double Duration; internal bool Poster, Mine; internal int Votes; internal string[] Who; string title, author;
            internal static Row Of(JObject w, int me)
            {
                var by = (w["by"] as JArray)?.Select(a => (int)a).ToArray() ?? Array.Empty<int>();
                return new Row { N = (int)w["n"], Id = (string)w["id"] ?? "", Source = (string)w["source"], State = (string)w["state"] ?? "", Error = (string)w["error"] ?? "", Duration = (double?)w["duration"] ?? 0, Poster = (bool?)w["poster"] == true,
                    Mine = me > 0 && Array.IndexOf(by, me) >= 0, Votes = by.Length, Who = (w["who"] as JArray)?.Select(x => (string)x ?? "").ToArray() ?? Array.Empty<string>(), title = Line((string)w["title"]), author = Line((string)w["author"]) };
            }
            internal bool Waiting => State == "waiting";
            /// The title, or whose video it is while (or because) there is none.
            internal string Title => title.Length > 0 ? title : Nameless(Source);
            internal string Author => author;
            /// Its picture's id for VideoPosters; null: there is none.
            internal string Picture => Poster ? Id : null;
            /// «Аня +2»: who suggested it and how many more want it.
            internal string By => PlayerList.Short(Who.Length > 0 ? PlayerList.DisplayName(0, Who[0]) : "?", 14) + (Votes > 1 ? " +" + (Votes - 1) : "");
            internal string Everybody => string.Join(", ", Who.Select(w => PlayerList.DisplayName(0, w))) + (Votes > Who.Length ? L.T(" и ещё ") + (Votes - Who.Length) : "");
        }
        internal static bool Supported => NativeCabaretClient.Implements("screen_wishes") && NativeCabaretClient.World?["screen_wishes"] is JObject;
        internal static bool Host => (string)StageRoles.Mine?["role"]?["kind"] == "host";
        static JToken parsed; static int parsedFor; static List<Row> rows = new();
        internal static List<Row> All
        {
            get
            {
                var list = Supported ? NativeCabaretClient.World["screen_wishes"]["list"] : null; int me = CabaretNetwork.Actor; if (ReferenceEquals(list, parsed) && me == parsedFor && list != null) return rows;
                parsed = list; parsedFor = me; return rows = (list as JArray)?.OfType<JObject>().Select(w => Row.Of(w, me)).ToList() ?? new List<Row>();
            }
        }
        internal static bool Open => (bool?)NativeCabaretClient.World?["screen_wishes"]?["on"] != false;
        /// For the host: undecided ones, in the order they came; more than a page of them: the most wanted first.
        internal static List<Row> Waiting(int page)
        {
            if (!Host) return new List<Row>(); var all = All.Where(w => w.Waiting).ToList(); return all.Count > page ? all.OrderByDescending(w => w.Votes).ThenBy(w => w.N).ToList() : all;
        }
        internal static int Count => Host ? All.Count(w => w.Waiting) : 0;
        /// One's own, the newest first.
        internal static List<Row> Mine => All.Where(w => w.Mine).OrderBy(w => w.State is "waiting" or "queued" or "screen" ? 0 : 1).ThenByDescending(w => w.N).ToList();
        internal static string Nameless(string source) => source == "vk" ? L.T("Видео VK") : L.T("Видео YouTube");
        /// Foreign words on one line, without what would act as a mark-up or cannot be seen.
        internal static string Line(string s)
        {
            if (string.IsNullOrEmpty(s)) return ""; var b = new System.Text.StringBuilder(s.Length);
            // (Small pictures in the text have no letter in any of our faces.)
            foreach (char c in s) { var k = char.GetUnicodeCategory(c); if (c >= '\ufe00' && c <= '\ufe0f') continue; if (char.IsControl(c) || char.IsSurrogate(c) || k == System.Globalization.UnicodeCategory.Format || k == System.Globalization.UnicodeCategory.LineSeparator || k == System.Globalization.UnicodeCategory.ParagraphSeparator) b.Append(' '); else b.Append(c); }
            return System.Text.RegularExpressions.Regex.Replace(b.ToString(), " {2,}", " ").Trim();
        }

        // ---- the commands
        static void Do(string what, int n = 0) { var c = new JObject { { "do", what } }; if (n != 0) c["n"] = n; Send(c); }
        static void Send(JObject command) => NativeCabaretClient.AnyAction(new JObject { { "action", "screen" }, { "command", command } });
        internal static void Queue(int n) => Do("wish_queue", n);
        internal static void Show(int n) => Do("wish_show", n);
        internal static void No(int n) => Do("wish_no", n);
        internal static void Clear() => Do("wish_clear");
        internal static void Take(bool on) => Send(new JObject { { "do", "wishes" }, { "on", on } });
        internal static void Back(int n) { sentAt = Time.unscaledTime; Do("wish_back", n); }
        static float sentAt = -100, errorSeen; static int before = -1;
        /// The link of the clipboard goes to the world. Anything else in there stays here: null and why not.
        internal static string Suggest()
        {
            string link = Clipboard(); if (link == null) return ScreenConsole.TakesVk ? L.T("Скопируйте ссылку YouTube или VK") : L.T("Скопируйте ссылку YouTube");
            sentAt = Time.unscaledTime; before = All.Count(w => w.Mine && w.Waiting); Send(new JObject { { "do", "wish" }, { "link", link } }); return null;
        }
        static readonly string[] Places = { "youtube.com/", "youtu.be/", "vk.com/", "vk.ru/", "vkvideo.ru/" };
        internal static string Clipboard()
        {
            string s = (GUIUtility.systemCopyBuffer ?? "").Trim(); if (s.Length == 0 || s.Length > 300 || s.Any(c => c <= ' ' || c > '~')) return null;
            string low = s.ToLowerInvariant(); if (low.StartsWith("https://")) low = low.Substring(8); else if (low.StartsWith("http://")) low = low.Substring(7);
            int slash = low.IndexOf('/'); if (slash < 0) return null; string host = low.Substring(0, slash + 1); return Places.Any(p => host == p || host.EndsWith("." + p)) ? s : null;
        }
        /// It is in the world's list: said once after Suggest.
        internal static bool Arrived() { if (before < 0 || All.Count(w => w.Mine && w.Waiting) <= before) return false; before = -1; return true; }
        /// The world would not have it: why, once.
        internal static string Refused()
        {
            string e = NativeCabaretClient.LastError; float at = NativeCabaretClient.LastErrorAt; if (e == null || at == errorSeen || at < sentAt - .1f || Time.unscaledTime - at > 2) return null;
            string why = Refusal(e) ?? (e is "invalid_link" or "already_queued" ? ScreenConsole.Refusal(e) : null); if (why == null) return null; errorSeen = at; before = -1; return why;
        }
        internal static string Refusal(string code)
        {
            if (code != null && code.StartsWith("wish_wait:", StringComparison.Ordinal)) return L.T("Следующее видео — через ") + code.Substring(10) + L.T(" с");
            switch (code)
            {
                case "wish_most": return L.T("Три ваших видео уже ждут ведущего");
                case "wishes_full": return L.T("Предложений уже много — попробуйте позже");
                case "wish_yours": return L.T("Это видео вы уже предложили");
                case "wish_declined": return L.T("Это видео сегодня не покажут");
                case "wish_refused": return L.T("Это видео показать нельзя");
                case "wishes_closed": case "wishes_off": return L.T("Ведущий сейчас не принимает предложения");
                case "unknown_wish": case "not_yours": return L.T("Этого предложения уже нет");
                case "wish_decided": return L.T("Ведущий уже решил");
                default: return null;
            }
        }
        /// What became of it, for the one who suggested it.
        internal static string Fate(Row w) => w.State switch
        {
            "waiting" => L.T("ждёт ведущего"), "queued" => L.T("в очереди"), "screen" => L.T("на экране"), "declined" => L.T("не сегодня"), "refused" => ScreenConsole.Why(w.Error), _ => L.T("показали")
        };

        // ---- told: the host that there are some, a guest what became of theirs
        static string evening; static int heard; static float next, quietUntil; static readonly Dictionary<int, string> fates = new();
        internal static void Tick()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .5f; VideoPosters.Tick(); if (!Supported) return;
            string now = NativeCabaretClient.RoomKey + "|" + NativeCabaretClient.World["epoch"]; if (evening != now) { evening = now; heard = 0; fates.Clear(); }
            if (Host)
            {
                int fresh = 0, last = heard; foreach (var w in All) if (w.Waiting && w.N > heard) { fresh++; last = Mathf.Max(last, w.N); }
                if (QuestConsole.WishesSeen) heard = last;
                else if (fresh > 0 && Time.unscaledTime >= quietUntil) { heard = last; quietUntil = Time.unscaledTime + 60; NoticeCards.Show(NoticeIcon.Stage, L.T("Гости предложили ") + L.N(fresh, L.T("новое видео|новых видео|новых видео")), L.T("«Сцена» → «Предложения»"), NoticeSound.None, "wishes"); }
            }
            foreach (var w in All)
            {
                if (!w.Mine) continue; bool known = fates.TryGetValue(w.N, out string was); fates[w.N] = w.State; if (!known || was == w.State || Host) continue;
                if (w.State is "queued" or "screen" && was == "waiting") NoticeCards.Show(NoticeIcon.Stage, w.State == "queued" ? L.T("Ваше видео в очереди") : L.T("Ваше видео на экране"), w.Title, NoticeSound.None, "wish" + w.N);
                else if (w.State == "refused") NoticeCards.Show(NoticeIcon.Trouble, L.T("Ваше видео не показать"), ScreenConsole.Why(w.Error), NoticeSound.None, "wish" + w.N);
            }
        }
    }
}
