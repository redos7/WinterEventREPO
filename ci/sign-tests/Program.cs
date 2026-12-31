// dotnet run -c Release --project ci/sign-tests                       the sign over the bar bears the server's name: layout, sizes, glass
// dotnet run -c Release --project ci/sign-tests -- <out dir> <name>...    and writes each name's glass for Authoring/Bar/still.py (0.sign, 1.sign, ...)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarlightCabaret;

string root = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(root, "Mod/Bar/script.bin"))) root = Path.GetDirectoryName(root) ?? throw new Exception("run it inside the repository");
var hand = BarScript.Read(File.ReadAllBytes(Path.Combine(root, "Mod/Bar/script.bin")));
const string House = "Полярная звезда"; int checks = 0;
void Check(bool ok, string what) { checks++; if (!ok) throw new InvalidOperationException(what); }
string Read(string name) => string.Join("|", hand.Lay(name, House).Lines);
void Is(string name, string written) { string got = Read(name); Check(got == written, $"«{name}» is written «{got}», not «{written}»"); }
(float X0, float X1, float Y0, float Y1) Box(BarScript.Laid l) { var p = l.Strokes.SelectMany(s => s).ToList(); return (p.Min(q => q.X), p.Max(q => q.X), p.Min(q => q.Y), p.Max(q => q.Y)); }

// ---- every letter a name is likely to have
foreach (char c in "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяЄІЇҐєіїґABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,!?-_'\"&+#:()") Check(hand.Has(c), "the hand does not know " + c);

// ---- what is written
Is("Новогодний вечер", "Новогодний вечер"); Is("  Snow\r\nNative\tTest ", "Snow Native Test"); Is("Кіт і Ко", "Кіт і Ко"); Is("У ёлки", "У ёлки");
foreach (var empty in new[] { null, "", "   ", "\r\n", "🎄🎄🎄", "日本語サーバー", "\ud83c" }) Is(empty, House);
Check(string.Join("|", hand.Lay("", "Polar Star").Lines) == "Polar Star", "the name of the house in English");
Is("🎄 Ёлка 🎄", "Ёлка"); Is("🎄 До 🎄", House); Is("Ёлка ❤️ BAR", "Ёлка BAR"); Is("и\u0306", "й"); Is("𝓡𝓔𝓓 Ｓｅｒｖｅｒ", "RED Server"); Is("𝐁𝐚𝐫 𝟐𝟎𝟐𝟕", "Bar 2027"); Is("🅱🅰🆁", House); Is("RED\u200b\u200dBAR", "REDBAR");
// Markup and escapes are letters like all others.
if (hand.Has('<') && hand.Has('/') && hand.Has('\\')) { Is("<b>RED</b>", "<b>RED</b>"); Is("RED\\nBAR", "RED\\nBAR"); Is("<color=#f00>Бар", "<color=#f00>Бар"); } else Check(!Read("<b>RED</b>").Contains('\n'), "markup");

// ---- how large, and where
var first = hand.Lay(House, ""); var box = Box(first); Check(Math.Abs(box.X1 - box.X0 - 2.55f) < .06f && first.Size > .97f, $"«{House}» is as wide as it was: {box.X1 - box.X0:0.000} m");
foreach (var name in new[] { "Я", "У ёлки", "Кіт і Ко", "Новогодний вечер", "Snow Native Test", "Щщщщщщщщщщщщщщщщщщщщщщщ", "Самый длинный новогодний сервер на свете", "ЁЙЇ gjpq|", new string('W', 90), "Очень-очень-очень-очень-очень-очень-длинное-слово", string.Join(" ", Enumerable.Repeat("слово", 30)), "Щ " + new string('щ', 80) })
{
    var l = hand.Lay(name, House); var b = Box(l); Check(l.Size <= 1 && l.Size >= BarScript.Least - .02f || l.Lines.Length == 2 && l.Size > .36f, $"«{name}»: size {l.Size}"); Check(b.X1 - b.X0 <= BarScript.Wide + .002f && b.Y1 - b.Y0 <= BarScript.High + .002f, $"«{name}» stays between the stars and on the board: {b}"); Check(Math.Abs(b.X0 + b.X1) < .004f && Math.Abs(b.Y0 + b.Y1) < .004f, $"«{name}» hangs in the middle: {b}"); Check(l.Stars - b.X1 > .15f && l.Stars <= 1.6201f, $"«{name}»: the stars {l.Stars}");
    Check(l.Strokes.All(s => s.Count > 1 && s.All(p => float.IsFinite(p.X + p.Y))), $"«{name}»: strokes");
}
Check(hand.Lay("У ёлки", House).Size == 1 && hand.Lay("У ёлки", House).Stars < 1, "a short name keeps its size, the stars come nearer");
Check(hand.Lay("Щщщщщщщщщщщщщщщщщщщщщщщ", House) is { Lines: { Length: 1 }, Size: < .9f }, "a longer one shrinks");
var two = hand.Lay("Самый длинный новогодний сервер на свете", House); Check(two.Lines.Length == 2 && string.Join(" ", two.Lines) == "Самый длинный новогодний сервер на свете", "two lines, nothing lost: " + string.Join("|", two.Lines));
Check(Read(new string('W', 90)).EndsWith("…") && Read(new string('W', 90)).Length is > 10 and < 40, "no blank to break at: cut"); Check(hand.Lay(string.Join(" ", Enumerable.Repeat("слово", 30)), House) is var many && many.Lines.Length == 2 && many.Lines[1].EndsWith("…") && !many.Lines[0].EndsWith("…"), "far too long: the second line is cut");
Check(Read("Щ " + new string('щ', 80)).EndsWith("…"), "a long word after a short one is cut");

// ---- the font's own distances: letters stand as in a word written at once, some pairs closer
float Wide(string s) { var b = Box(hand.Lay(s, "")); return b.X1 - b.X0; }
Check(Wide("АVA".Replace('А', 'A')) < 2 * Wide("A") + Wide("V") && Wide("Тата") < Wide("Нана") + .2f && Wide("Та") - Wide("Т") < Wide("На") - Wide("Н"), "pairs stand closer"); Check(Wide("и и") > Wide("ии") + .05f, "a blank is a blank");

// ---- the glass
foreach (var name in new[] { House, "Новогодний вечер", "Самый длинный новогодний сервер на свете", "i" })
{
    var g = BarScript.Bend(hand.Lay(name, House), 12.13f, 3.10f, 3.665f); int n = g.Of.Count; Check(g.P.Count == 3 * n && g.N.Count == 3 * n && g.T.Count % 3 == 0 && g.T.All(t => t >= 0 && t < n) && n < 65536, $"«{name}»: {n} corners");
    int wrong = 0; for (int f = 0; f < g.T.Count; f += 3) { float P(int c, int a) => g.P[3 * g.T[f + c] + a]; float ux = P(1, 0) - P(0, 0), uy = P(1, 1) - P(0, 1), uz = P(1, 2) - P(0, 2), vx = P(2, 0) - P(0, 0), vy = P(2, 1) - P(0, 1), vz = P(2, 2) - P(0, 2), nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, s = 0; for (int c = 0; c < 3; c++) { int i = 3 * g.T[f + c]; s += nx * g.N[i] + ny * g.N[i + 1] + nz * g.N[i + 2]; } if (s < -1e-12f) wrong++; }
    Check(wrong * 200 < g.T.Count / 3, $"«{name}»: {wrong} of {g.T.Count / 3} faces look the wrong way"); for (int i = 0; i < n; i++) Check(Math.Abs(g.N[3 * i] * g.N[3 * i] + g.N[3 * i + 1] * g.N[3 * i + 1] + g.N[3 * i + 2] * g.N[3 * i + 2] - 1) < .02f, "normals");
    Console.WriteLine($"{name}: {string.Join(" | ", hand.Lay(name, House).Lines)}, size {hand.Lay(name, House).Size:0.00}, {n} corners, {g.T.Count / 3} triangles, {wrong} turned");
}
var watch = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 20; k++) BarScript.Bend(hand.Lay("Самый длинный новогодний сервер на свете", House), 0, 0, 0); Console.WriteLine($"{checks} checks passed; {hand.Count} letters; a long name takes {watch.ElapsedMilliseconds / 20f:0.0} ms");

if (args.Length > 1)
{
    Directory.CreateDirectory(args[0]); for (int k = 1; k < args.Length; k++) { var l = hand.Lay(args[k], House); var g = BarScript.Bend(l, 12.13f, 3.10f, 3.665f); using var w = new BinaryWriter(File.Create(Path.Combine(args[0], k - 1 + ".sign"))); w.Write(g.Of.Count); w.Write(g.T.Count); g.P.ForEach(w.Write); g.N.ForEach(w.Write); g.Of.ForEach(w.Write); g.T.ForEach(w.Write); Console.WriteLine($"{k - 1}: {string.Join(" | ", l.Lines)}, size {l.Size:0.00}, stars at {l.Stars:0.00}"); }
}
