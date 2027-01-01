// The year that is shown, and the year on the printed sheets.
//   dotnet run --project ci/year-tests                                    the rule
//   python3 ci/year-tests/prints.py [DIR]                                 the sheets too: each place as the mod composes it, against the same printed in one go (wants Chrome)
using System;
using System.IO;
using Newtonsoft.Json.Linq;
using StarlightCabaret;

static class Program
{
    static int bad;
    static void Is<T>(T got, T wanted, string what) { if (Equals(got, wanted)) return; bad++; Console.WriteLine("WRONG " + what + ": " + got + " instead of " + wanted); }
    static DateTime Moscow(int y, int m, int d, int h = 0, int min = 0, int s = 0) => new DateTime(y, m, d, h, min, s, DateTimeKind.Utc).AddHours(-3);
    static int Main(string[] args)
    {
        if (args.Length > 0) return Prints(args[0], args[1..]);
        foreach (int y in new[] { 2026, 2027, 2028, 2031, 2032, 2098 })
        {
            Is(YearRule.ByClock(Moscow(y, 1, 2)), y, "2 January"); Is(YearRule.ByClock(Moscow(y, 7, 1)), y, "July"); Is(YearRule.ByClock(Moscow(y, 11, 30, 23, 59, 59)), y, "30 November"); Is(YearRule.ByClock(Moscow(y, 12, 1)), y + 1, "1 December");
            Is(YearRule.ByClock(Moscow(y, 12, 31, 23, 59, 59)), y + 1, "31 December before the stroke"); Is(YearRule.ByClock(Moscow(y + 1, 1, 1)), y + 1, "and after it"); Is(YearRule.ByClock(Moscow(y + 1, 1, 1, 12)), y + 1, "half a day after");
        }
        Is(YearRule.ByClock(Moscow(2028, 2, 29)), 2028, "29 February"); Is(YearRule.ByClock(Moscow(2100, 1, 1)), 2100, "the clock itself knows no end");
        var july = Moscow(2027, 7, 14); JArray Told(params object[] a) => new JArray(a);
        // A world that says it is believed, whatever this computer's clock says.
        Is(YearRule.Shown(Told(900UL, 2028, true, 0, false, 1.8e9, "", 2031), 9e6, july), 2031, "told"); Is(YearRule.Shown(Told(900UL, 2028, true, 0, true, 1.8e9, "", 2028), 50, july), 2028, "told, a test");
        // One of 2.38.1: this computer's clock, in Moscow's time; its greeting's year near the moment and in a test run.
        JArray Old(bool test, int year = 2028) => Told(900UL, year, true, 0, test, 1.83e9, "");
        Is(YearRule.Shown(Old(false), 9e6, july), 2027, "old world, July"); Is(YearRule.Shown(Old(true), 80, july), 2028, "old world, a test run in July"); Is(YearRule.Shown(Old(false), 110, july), 2028, "old world, the moment is near"); Is(YearRule.Shown(Old(false), -3600, july), 2028, "old world, an hour after"); Is(YearRule.Shown(Old(false), 121, july), 2027, "old world, not near yet");
        Is(YearRule.Shown(Old(false), 31e6, Moscow(2027, 1, 1, 12)), 2027, "old world aims at the next one in January: not shown"); Is(YearRule.Shown(Old(false), 2e6, Moscow(2027, 12, 5)), 2028, "old world, December");
        Is(YearRule.Shown(Told(0UL, 0, true, 0), 0, july), 2027, "a world that knows no moment yet"); Is(YearRule.Shown(null, 0, Moscow(2045, 12, 1)), 2046, "no world");
        Is(YearRule.Shown(Told(0UL, 0, true, 0, false, 0, "", 2150), 0, july), 2099, "two digits are all that is drawn");
        // Whose ball it is.
        foreach (var (name, shown, word) in new[] { ("2027", 2027, true), ("2027", 2028, true), ("2028", 2028, true), ("2031", 2028, false), ("2007", 2028, false), ("1999", 2028, false), ("20 27", 2028, false), ("RED", 2028, false), ("", 2028, false), ("20270", 2028, false) }) Is(YearRule.IsWord(name, shown), word, name + " in " + shown);
        Is(YearRule.IsWord(null, 2027), false, "nobody"); Console.WriteLine(bad == 0 ? "the year: all as it should be" : bad + " wrong"); return bad;
    }
    /// Raw pictures (int32 width, height, then three bytes a pixel) in, raw pictures out: prints.py turns and compares them.
    static YearPrints.Pixels Raw(string path) { var b = File.ReadAllBytes(path); var p = new YearPrints.Pixels { Wide = BitConverter.ToInt32(b, 0), Tall = BitConverter.ToInt32(b, 4), Deep = 3 }; p.B = b[8..]; return p; }
    static int Prints(string dir, string[] years)
    {
        var prints = new YearPrints(File.ReadAllText(Path.Combine(dir, "year.json")), Raw(Path.Combine(dir, "year.raw")), YearPrints.Unpacked(File.ReadAllBytes(Path.Combine(dir, "year-ink.bin")))); var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (string y in years) foreach (var p in prints.Places.Values) foreach (string s in p.Sheets) { var o = prints.Made(p.Name, s, int.Parse(y)); using var f = new BinaryWriter(File.Create(Path.Combine(dir, y + "-" + p.Name + "-" + Path.GetFileNameWithoutExtension(s) + ".raw"))); f.Write(o.Wide); f.Write(o.Tall); f.Write(o.B); }
        Console.WriteLine(years.Length + " years in " + clock.ElapsedMilliseconds + " ms"); return Tubes(dir, years);
    }
    /// The glasses out of show.bin (Mod/ShowPieces.cs reads it in the game) with other years' digits: written out part by part for prints.py.
    static int Tubes(string dir, string[] years)
    {
        var data = File.ReadAllBytes(Path.Combine(dir, "show.bin")); int head = BitConverter.ToInt32(data, 4), start = 8 + head; var doc = JObject.Parse(System.Text.Encoding.UTF8.GetString(data, 8, head)); var tubes = new YearTubes(JObject.Parse(File.ReadAllText(Path.Combine(dir, "year.json")))["glasses"]); var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var e in doc["meshes"])
        {
            string name = (string)e["name"]; if (!name.StartsWith("Glasses") || name == "GlassesFar") continue; int n = (int)e["n"]; var subs = (JArray)e["subs"]; var from = new YearTubes.Shape(subs.Count); int black = 0; float F(string k, int i) => BitConverter.ToSingle(data, start + (int)e[k] + i * 4);
            for (int i = 0; i < n * 3; i++) { from.At.Add(F("pos", i)); from.Nrm.Add((sbyte)data[start + (int)e["nrm"] + i] / 127f); } for (int i = 0; i < n * 2; i++) from.Uv.Add(F("uv", i)); for (int i = 0; i < n * 4; i++) from.Col.Add(data[start + (int)e["col"] + i]);
            for (int s = 0; s < subs.Count; s++) { if ((string)subs[s]["finish"] == "black") black = s; for (int i = 0; i < (int)subs[s]["count"]; i++) from.Tri[s].Add(BitConverter.ToUInt16(data, start + (int)subs[s]["at"] + i * 2)); }
            foreach (string y in years) { var o = tubes.Made(name, from, int.Parse(y), black); using var f = new BinaryWriter(File.Create(Path.Combine(dir, y + "-" + name + ".mesh"))); f.Write(o.Count); foreach (float v in o.At) f.Write(v); foreach (float v in o.Nrm) f.Write(v); foreach (float v in o.Uv) f.Write(v); foreach (byte v in o.Col) f.Write(v); f.Write(o.Tri.Length); foreach (var t in o.Tri) { f.Write(t.Count); foreach (int v in t) f.Write(v); } }
        }
        Console.WriteLine("glasses of " + years.Length + " years in " + clock.ElapsedMilliseconds + " ms"); return 0;
    }
}
