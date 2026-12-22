using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // 2.29 interface language. One string table (Mod/Lang/strings.json, embedded as "Lang.strings.json"): entries keyed by a stable id,
    // each with "ru" and "en". The Russian text is what the code passes (L.T("…")), so the sources stay readable; the table maps it
    // to the English. Ids for text that arrives from the server keyed by its own id (room titles, hints, hunt areas) are explicit
    // ("room.telegraph.title") and looked up with L.Id(id, serverText): the server's prose is the fallback.
    //
    // Language: [Interface] Language = auto | en | ru. auto = the game's own language (Unity Localization's selected locale), else the
    // system's; Russian only for Russian, English for everything else. Re-read whenever the main menu opens (L.Refresh), so a change in
    // the cfg applies on the next menu open; signs and boards built when the level loads change on the next level load (rejoin).
    //
    // What stays as typed: anything that is world state (team names the host types, room names on the server, player names).
    // Those never pass through L.T and are drawn as they arrive, the same for every player.
    //
    // Debug: [Interface] Log untranslated text = true (or env RED_LOC_DEBUG=1) logs «LOC UNTRANSLATED …» once for every Cyrillic string
    // drawn on a TextMeshPro text while the language is English, and «LOC MISSING …» for an L.T text with no table entry.
    internal static class L
    {
        static Dictionary<string, string> en;
        static Dictionary<string, (string ru, string en)> ids;
        static ConfigEntry<string> language;
        static ConfigEntry<bool> debugEntry;
        static bool russian, ready;
        internal static bool Debug;
        static readonly HashSet<string> reported = new HashSet<string>();
        internal static int Untranslated, Missing;

        internal static void Bind(ConfigFile config)
        {
            language = config.Bind("Interface", "Language", "auto", new ConfigDescription(
                "Interface language: auto (the game's language, else the system's; Russian only for Russian, otherwise English), en or ru. " +
                "Menus follow a change the next time they open; signs and boards in the venue on the next visit.",
                new AcceptableValueList<string>("auto", "en", "ru")));
            debugEntry = config.Bind("Interface", "Log untranslated text", false,
                "Debug: log every Russian text drawn while the interface is English (LOC UNTRANSLATED lines in the BepInEx log).");
            Refresh();
        }

        /// Re-read the setting (cfg Reload happens in the caller when wanted). Cheap; called when the main menu opens.
        internal static void Refresh()
        {
            Load();
            var v = (language?.Value ?? "auto").Trim().ToLowerInvariant();
            var env = Environment.GetEnvironmentVariable("RED_LANGUAGE");
            if (!string.IsNullOrEmpty(env)) v = env.Trim().ToLowerInvariant();
            russian = v == "ru" || (v != "en" && GameIsRussian());
            Debug = (debugEntry?.Value ?? false) || Environment.GetEnvironmentVariable("RED_LOC_DEBUG") == "1";
            var was = ready ? Code : null; ready = true;
            if (was != Code) UnityEngine.Debug.Log("[Starlight Cabaret] LOC language " + Code + " (setting " + v + ", table " + (en?.Count ?? 0) + (Debug ? ", debug" : "") + ")");
        }

        internal static bool Ru { get { if (!ready) Refresh(); return russian; } }
        internal static string Code => Ru ? "ru" : "en";
        internal static void ChooseLanguage(bool useRussian)
        {
            language.Value = useRussian ? "ru" : "en";
            russian = useRussian;
        }
        /// Quote marks around names in the interface: «…» in Russian, "…" in English.
        internal static string Open => Ru ? "«" : "\"";
        internal static string Close => Ru ? "»" : "\"";

        static bool GameIsRussian()
        {
            try
            {
                var settings = Type.GetType("UnityEngine.Localization.Settings.LocalizationSettings, Unity.Localization");
                var locale = settings?.GetProperty("SelectedLocale")?.GetValue(null);
                var id = locale?.GetType().GetProperty("Identifier")?.GetValue(locale);
                var code = id?.GetType().GetProperty("Code")?.GetValue(id) as string;
                if (!string.IsNullOrEmpty(code)) return code.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { }
            return Application.systemLanguage == SystemLanguage.Russian;
        }

        static void Load()
        {
            if (en != null) return;
            en = new Dictionary<string, string>(StringComparer.Ordinal);
            ids = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
            try
            {
                using var s = typeof(L).Assembly.GetManifestResourceStream("Lang.strings.json");
                if (s == null) { UnityEngine.Debug.LogWarning("[Starlight Cabaret] LOC no string table"); return; }
                using var r = new StreamReader(s, Encoding.UTF8);
                var root = JObject.Parse(r.ReadToEnd());
                foreach (var p in (JObject)root["strings"])
                {
                    var ru = (string)p.Value["ru"]; var e = (string)p.Value["en"];
                    if (ru == null || e == null) continue;
                    ids[p.Key] = (ru, e);
                    if (!en.ContainsKey(ru)) en[ru] = e;
                }
            }
            catch (Exception ex) { UnityEngine.Debug.LogWarning("[Starlight Cabaret] LOC table unreadable: " + ex.Message); }
        }

        /// The text in the interface language. `ru` is the Russian source text (also the table key).
        internal static string T(string ru)
        {
            if (ru == null || Ru) return ru;
            Load();
            if (en.TryGetValue(ru, out var e)) return e;
            if (ru.Length == 0 || !HasCyrillic(ru)) return ru;
            Missing++; bool first; lock (reported) first = reported.Add("M" + ru);
            if (first) UnityEngine.Debug.LogWarning("[Starlight Cabaret] LOC MISSING " + Clip(ru));
            return ru;
        }

        /// string.Format over the translated template ({0}, {1}… stay in both languages).
        internal static string F(string ru, params object[] args)
        {
            var t = T(ru);
            try { return string.Format(System.Globalization.CultureInfo.InvariantCulture, t, args); }
            catch (FormatException) { return t; }
        }

        /// Text keyed by an explicit id (e.g. what the server sends with a room id); `fallback` = the server's own text.
        internal static string Id(string id, string fallback)
        {
            Load();
            if (id != null && ids.TryGetValue(id, out var v)) return Ru ? v.ru : v.en;
            return fallback;
        }

        /// A count with its word: forms = "гость|гостя|гостей" (Russian one|few|many), its table entry "guest|guests".
        internal static string N(int n, string forms)
        {
            var f = T(forms).Split('|');
            string w;
            if (Ru || f.Length >= 3)
            {
                int a = Math.Abs(n) % 100, b = a % 10;
                w = f.Length < 3 ? f[0] : (a >= 11 && a <= 14) ? f[2] : b == 1 ? f[0] : (b >= 2 && b <= 4) ? f[1] : f[2];
            }
            else w = Math.Abs(n) == 1 || f.Length < 2 ? f[0] : f[1];
            return n + " " + w;
        }

        /// The word alone for a count (same forms as N).
        internal static string W(int n, string forms) { var s = N(n, forms); return s.Substring(s.IndexOf(' ') + 1); }

        /// Cyrillic letters the server uses in codes and serials (the Safe's serial: А Б В Г Д Е К М Н Р С Т) shown as Latin letters in
        /// the English interface. One fixed mapping on every English client and in every rule that names a letter (vowels stay vowels:
        /// А→A, Е→E), so the solution is the same in both languages.
        internal static string Letters(string s)
        {
            if (Ru || string.IsNullOrEmpty(s)) return s;
            var b = new StringBuilder(s.Length);
            foreach (var c in s) b.Append(Latin(c));
            return b.ToString();
        }
        internal static char Latin(char c)
        {
            switch (c)
            {
                case 'А': return 'A'; case 'Б': return 'B'; case 'В': return 'V'; case 'Г': return 'G'; case 'Д': return 'D';
                case 'Е': return 'E'; case 'К': return 'K'; case 'М': return 'M'; case 'Н': return 'N'; case 'Р': return 'R';
                case 'С': return 'S'; case 'Т': return 'T'; case 'О': return 'O'; case 'Л': return 'L'; case 'П': return 'P';
                default: return c;
            }
        }

        /// The quest definitions the server publishes (room titles and hints, photo spot names, hunt areas) in the interface
        /// language, by room id; anything the table does not know keeps the server's text.
        internal static JObject Quest(JObject defs)
        {
            if (defs == null || Ru) return defs;
            if (defs["rooms"] is JArray rooms)
                foreach (var r in rooms.OfType<JObject>())
                {
                    var id = (string)r["id"];
                    if (r["title"]?.Type == JTokenType.String) r["title"] = Id("room." + id + ".title", (string)r["title"]);
                    if (r["hint"]?.Type == JTokenType.String) r["hint"] = Id("room." + id + ".hint", (string)r["hint"]);
                    if (r["puzzle"]?["photo"]?["spots"] is JArray spots)
                        foreach (var sp in spots.OfType<JObject>())
                            if (sp["name"]?.Type == JTokenType.String) sp["name"] = T((string)sp["name"]);
                }
            if (defs["hunt"] is JArray hunt)
                foreach (var h in hunt.OfType<JObject>())
                    if (h["area"]?.Type == JTokenType.String) h["area"] = T((string)h["area"]);
            return defs;
        }

        internal static bool HasCyrillic(string s)
        {
            if (s == null) return false;
            foreach (var c in s) if (c >= '\u0400' && c <= '\u04FF') return true;
            return false;
        }
        static string Clip(string s) { s = s.Replace("\n", "\\n"); return s.Length > 90 ? s.Substring(0, 90) + "…" : s; }

        /// Debug net: every Cyrillic text set on a TextMeshPro text while the interface is English.
        internal static void Drawn(string value)
        {
            if (!Debug || Ru || value == null || !HasCyrillic(value)) return;
            if (reported.Count > 2000 || !reported.Add("U" + value)) return;
            Untranslated++;
            UnityEngine.Debug.LogWarning("[Starlight Cabaret] LOC UNTRANSLATED " + Clip(value));
        }
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter)]
    static class LocTextWatch
    {
        static void Postfix(string value) { if (L.Debug) L.Drawn(value); }
    }
}
