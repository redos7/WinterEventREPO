using System.Text;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // The slate of the day (Server/src/prison_growth.rs, "day"): most blocks, longest row, heaviest collapse, with names, in chalk. It hangs
    // on the back of the workbench, beside the picks, and looks into the room and to the bars. Honour only.
    internal sealed partial class Prison
    {
        TextMeshPro dayWords; JToken dayTold; string dayText = ""; float dayWritten = -99; int dayFrom, dayLetters; bool dayKnown;
        static readonly Color DayChalk = new Color(.86f, .85f, .79f);
        static readonly Vector3 DayAt = new Vector3(0, 1.41f, -.162f);

        void BuildDay()
        {
            if (benchRoom == null) return; var frame = Plain(new Color(.30f, .20f, .12f)); var slate = Plain(new Color(.085f, .105f, .10f)); var white = Plain(new Color(.70f, .69f, .64f));
            void Box(Vector3 at, Vector3 by, Material paint) => QuestReplaceKit.Block(benchRoom, PrimitiveType.Cube, at, by, Quaternion.identity, paint, "Slate of the day");
            Box(DayAt, new Vector3(.82f, .56f, .014f), slate); foreach (float y in new[] { -.29f, .29f }) Box(DayAt + new Vector3(0, y, -.004f), new Vector3(.88f, .035f, .030f), frame); foreach (float x in new[] { -.425f, .425f }) Box(DayAt + new Vector3(x, 0, -.004f), new Vector3(.035f, .60f, .030f), frame);
            Box(DayAt + new Vector3(.27f, -.262f, -.026f), new Vector3(.07f, .014f, .014f), white);
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            dayWords = QuestReplaceKit.Text(place, "Slate of the day", Middle + BenchAt + BenchTurn * (DayAt + new Vector3(0, 0, -.012f)), BenchTurn, new Vector2(.76f, .50f), .95f, DayChalk, sample ? DjHud.Alphabet(sample.font) : null, owned);
            dayWords.transform.SetParent(room, true); dayWords.alignment = TextAlignmentOptions.Left; dayWords.lineSpacing = -8;
        }
        /// A name as somebody would write it on a slate: short, and never read as markup.
        static string Chalked(string name) { name = (name ?? "").Replace("<", "‹").Replace("\n", " ").Trim(); return "<noparse>" + (name.Length > 15 ? name.Substring(0, 14).TrimEnd() + "…" : name) + "</noparse>"; }
        static string DayLines(JArray day)
        {
            var text = new StringBuilder("<align=center><size=112%>").Append(L.T("Лучшие сегодня")).Append("</size></align>");
            for (int i = 0; i < 3; i++)
            {
                var one = i < day.Count ? day[i] as JArray : null; string who = one == null ? "" : (string)one[0]; int much = one == null ? 0 : (int)one[1];
                text.Append("\n<size=74%><color=#9FB0AE>").Append(i == 0 ? L.T("больше всех глыб") : i == 1 ? L.T("самый длинный ряд") : L.T("самый тяжёлый обвал")).Append("</color></size>\n");
                if (string.IsNullOrEmpty(who) || much <= 0) text.Append("—"); else text.Append(Chalked(who)).Append("  ").Append(much).Append(i == 2 ? L.T(" кг") : "");
            }
            return text.ToString();
        }
        void DayBoard(float t)
        {
            if (!dayWords || jail == null) return; var told = jail["day"];
            if (!ReferenceEquals(told, dayTold) && told is JArray day)
            {
                dayTold = told; string now = DayLines(day);
                if (now != dayText)
                {
                    // Only what is new is written, letter by letter, with the chalk's scratch; what stood there when one came in simply stands.
                    int same = 0; while (same < now.Length && same < dayText.Length && now[same] == dayText[same]) same++;
                    dayText = now; dayWords.text = now; dayWords.ForceMeshUpdate(); dayLetters = dayWords.textInfo.characterCount; dayFrom = dayLetters;
                    if (dayKnown) { for (int i = 0; i < dayLetters; i++) if (dayWords.textInfo.characterInfo[i].index >= same) { dayFrom = i; break; } dayWritten = t; int n = Mathf.Min(5, 1 + (dayLetters - dayFrom) / 5); for (int i = 0; i < n; i++) Soon(.19f * i, () => Play("chalk", BenchAt + BenchTurn * DayAt, .26f, 1.7f)); }
                }
                dayKnown = true;
            }
            dayWords.maxVisibleCharacters = Mathf.Min(dayLetters, dayFrom + Mathf.FloorToInt((t - dayWritten) * 26)); dayWords.color = DayChalk * (1 - .82f * dark) + new Color(0, 0, 0, 1);
        }
    }
}
