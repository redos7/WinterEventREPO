using System;
using Newtonsoft.Json.Linq;

namespace StarlightCabaret
{
    /// Which year everything with a year on it shows (TheYear.cs), worked out of what the world says and, for a world that does not say it, of this computer's clock.
    internal static class YearRule
    {
        /// From 1 December in Moscow (three hours before UTC, summer and winter) the coming year, else the one that runs.
        internal static int ByClock(DateTime utc) { var moscow = utc.AddHours(3); return moscow.Month == 12 ? moscow.Year + 1 : moscow.Year; }
        /// `told`: the world's `new_year` (Server/src/new_year.rs, year_told); the year that is shown is its eighth entry. A world of 2.38.1 or older has seven: then
        /// the rule by the clock here, but near the moment, and while a test run goes on, the very year its greeting says. `left`: seconds until the moment by the room's tick.
        internal static int Shown(JArray told, double left, DateTime utc)
        {
            if (told == null || told.Count < 2) return Kept(ByClock(utc)); if (told.Count > 7) return Kept((int)told[7]); bool knows = (ulong)told[0] > 0, test = told.Count > 4 && (bool)told[4];
            return Kept(knows && (test || left < 120 && left > -43200) ? (int)told[1] : ByClock(utc));
        }
        /// (The first two digits are drawn as 20 on everything that is printed.)
        static int Kept(int year) => Math.Max(2000, Math.Min(2099, year));
        /// The word on the ball of a guest without a name is the year in which he took it. Hung last year, it turns with all the rest.
        internal static bool IsWord(string name, int shown) => name != null && name.Length == 4 && name[0] == '2' && name[1] == '0' && char.IsDigit(name[2]) && char.IsDigit(name[3]) && int.Parse(name) is int y && y >= 2026 && y <= shown;
    }
}
