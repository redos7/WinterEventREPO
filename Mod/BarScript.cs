using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace StarlightCabaret
{
    // The handwriting of the sign over the bar (Authoring/Bar/script.py bakes the letters, Bar/script.bin): lays a name out as strokes and bends the
    // glass along them. (The letters of this hand stand by themselves in a word too: only their distances have to be the font's own.) Nothing of Unity or of the game in here: it runs beside the game's own thread, and in ci/sign-tests.
    internal sealed class BarScript
    {
        /// Between the stars, metres; a star's way from the end of the name; the height a name may take; the least size (1: as large as «Полярная звезда» stood there first).
        internal const float Wide = 2.55f, Star = .345f, High = .41f, Least = .45f;
        /// More letters than this go into two lines, if there is a blank to break at.
        internal const int OneLine = 24;
        /// So many letters are looked at; nobody reads more on a sign.
        const int Most = 160;

        internal struct Spot { internal float X, Y; internal Spot(float x, float y) { X = x; Y = y; } }
        /// A name as it hangs there: strokes in metres round the sign's middle (x to the right of whoever looks at it), where the stars are, how large it is, what of the name is written.
        internal sealed class Laid { internal readonly List<List<Spot>> Strokes = new(); internal float Half, Size; internal string[] Lines; internal float Stars => Half + Star; }

        sealed class Letter { internal float Wide; internal List<Spot>[] Strokes; }
        readonly Dictionary<char, Letter> letters = new(); readonly Dictionary<int, float> pairs = new(); float metre, blank;
        internal int Count => letters.Count; internal bool Has(char c) => letters.ContainsKey(c);

        internal static BarScript Read(byte[] file)
        {
            if (file.Length < 9 || file[0] != 'S' || file[1] != 'C' || file[2] != 'R' || file[3] != '1') throw new InvalidDataException("script.bin");
            var body = new byte[BitConverter.ToInt32(file, 4)]; using (var z = new DeflateStream(new MemoryStream(file, 8, file.Length - 8), CompressionMode.Decompress)) for (int at = 0; at < body.Length;) { int n = z.Read(body, at, body.Length - at); if (n <= 0) throw new InvalidDataException("script.bin ends early"); at += n; }
            using var r = new BinaryReader(new MemoryStream(body)); var made = new BarScript(); float em = r.ReadUInt16(); made.metre = r.ReadSingle(); var order = new char[r.ReadUInt16()];
            for (int k = 0; k < order.Length; k++)
            {
                order[k] = (char)r.ReadUInt16(); var l = new Letter { Wide = r.ReadInt16() / em, Strokes = new List<Spot>[r.ReadByte()] };
                for (int s = 0; s < l.Strokes.Length; s++)
                {
                    int n = r.ReadUInt16(), x = r.ReadInt16(), y = r.ReadInt16(); var spots = new List<Spot>(n) { new(x / em, y / em) };
                    for (int i = 1; i < n; i++) { x += r.ReadSByte(); y += r.ReadSByte(); spots.Add(new(x / em, y / em)); }
                    l.Strokes[s] = spots;
                }
                made.letters[order[k]] = l;
            }
            made.blank = r.ReadInt16() / em; for (int k = r.ReadUInt16(); k > 0; k--) { char a = order[r.ReadUInt16()], b = order[r.ReadUInt16()]; made.pairs[a << 16 | b] = r.ReadInt16() / em; }
            return made;
        }

        // ---- the name
        /// What of a name can be written: blanks for line ends, nothing read as markup, letters the hand does not know left out; "" if nothing is left or more than a third would go.
        internal string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return ""; if (name.Length > Most) name = name.Substring(0, Most); name = Form(name, NormalizationForm.FormC); var s = new StringBuilder(); int all = 0, lost = 0;
            for (int k = 0; k < name.Length; k++)
            {
                char c = name[k]; if (letters.ContainsKey(c)) { s.Append(c); all++; continue; }
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { if (s.Length > 0 && s[s.Length - 1] != ' ') s.Append(' '); continue; }
                var kind = char.GetUnicodeCategory(c); if (kind == UnicodeCategory.Format || kind == UnicodeCategory.NonSpacingMark || kind == UnicodeCategory.EnclosingMark) continue;
                // (Letters in a costume, as people like them in names: bold, wide, ringed. The plain one is written, if there is one.)
                string one = char.IsHighSurrogate(c) && k + 1 < name.Length && char.IsLowSurrogate(name[k + 1]) ? name.Substring(k++, 2) : c.ToString(), plain = one.Length == 2 ? Plain(char.ConvertToUtf32(one, 0)) : Form(one, NormalizationForm.FormKC); bool known = plain.Length > 0; foreach (char p in plain) known &= letters.ContainsKey(p); all++; if (known) s.Append(plain); else lost++;
            }
            return lost * 3 > all ? "" : Single(s.ToString());
        }
        // (Unity's own Normalize does not know letters beyond the first 65 536: the mathematical alphabets are thirteen times A to Z and a to z, then five times 0 to 9.)
        static string Plain(int c) { if (c >= 0x1D400 && c < 0x1D6A4) { int k = (c - 0x1D400) % 52; return ((char)(k < 26 ? 'A' + k : 'a' + k - 26)).ToString(); } return c >= 0x1D7CE && c < 0x1D800 ? ((char)('0' + (c - 0x1D7CE) % 10)).ToString() : ""; }
        static string Form(string s, NormalizationForm form) { try { return s.Normalize(form); } catch (ArgumentException) { return s; } }
        static string Single(string s) { s = s.Trim(); while (s.Contains("  ")) s = s.Replace("  ", " "); return s; }

        internal Laid Lay(string name, string otherwise)
        {
            string text = Clean(name); if (text.Length == 0) text = Clean(otherwise); if (text.Length == 0) return new Laid { Lines = new string[0], Size = 1 };
            float most = Wide / metre, small = most / Least; var lines = new List<string> { text }; int letters = 0; foreach (char c in text) if (c != ' ') letters++;
            if (letters > OneLine && text.IndexOf(' ') > 0)
            {
                // Broken where the longer half is shortest; if even that would be too small to read, the first line takes what it holds and the second is cut.
                int best = -1; float least = float.MaxValue; for (int k = text.IndexOf(' '); k > 0; k = text.IndexOf(' ', k + 1)) { float w = Math.Max(Width(text.Substring(0, k)), Width(text.Substring(k + 1))); if (w < least) { least = w; best = k; } }
                if (least > small) { int last = -1; for (int k = text.IndexOf(' '); k > 0; k = text.IndexOf(' ', k + 1)) if (Width(text.Substring(0, k)) <= small) last = k; if (last > 0) best = last; }
                lines[0] = text.Substring(0, best); lines.Add(text.Substring(best + 1));
            }
            for (int k = 0; k < lines.Count; k++) lines[k] = Cut(lines[k], small);
            var rows = new List<List<List<Spot>>>(); foreach (var l in lines) { var row = Row(l); if (row.Count > 0) rows.Add(row); }
            // One under the other, as close as their tails and heads allow; together in the middle of the board.
            float wide = 0, y = 0; for (int k = 0; k < rows.Count; k++) { var (x0, x1, y0, y1) = Box(rows[k]); if (k > 0) y -= y1 + .05f; float down = k == 0 ? 0 : y; Move(rows[k], -(x0 + x1) / 2, down); wide = Math.Max(wide, x1 - x0); y = down + y0; }
            var whole = new List<List<Spot>>(); foreach (var r in rows) whole.AddRange(r); if (whole.Count == 0) return new Laid { Lines = new string[0], Size = 1 }; var (_, _, low, top) = Box(whole);
            float size = Math.Min(1, Math.Min(Wide / (wide * metre), High / ((top - low) * metre))); Move(whole, 0, -(low + top) / 2); var laid = new Laid { Size = size, Half = wide * metre * size / 2, Lines = lines.ToArray() }; float to = metre * size;
            foreach (var s in whole) { for (int i = 0; i < s.Count; i++) s[i] = new Spot(s[i].X * to, s[i].Y * to); laid.Strokes.Add(Sparse(s, .0003f, .06f)); }
            return laid;
        }
        float Width(string line) { float at = 0, x0 = float.MaxValue, x1 = float.MinValue; char before = '\0'; foreach (char c in line) { if (!letters.TryGetValue(c, out var l)) { at += blank; before = '\0'; continue; } at += Pair(before, c); foreach (var s in l.Strokes) foreach (var p in s) { x0 = Math.Min(x0, at + p.X); x1 = Math.Max(x1, at + p.X); } at += l.Wide; before = c; } return x1 > x0 ? x1 - x0 : 0; }
        float Pair(char a, char b) => pairs.TryGetValue(a << 16 | b, out float by) ? by : 0;
        string Cut(string line, float most) { if (Width(line) <= most) return line; string dots = letters.ContainsKey('…') ? "…" : "..."; for (int n = line.Length - 1; n > 0; n--) { string s = line.Substring(0, n).TrimEnd(' ', ',', '.', '-', ':') + dots; if (Width(s) <= most) return s; } return dots; }
        static (float X0, float X1, float Y0, float Y1) Box(List<List<Spot>> all) { float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue; foreach (var s in all) foreach (var p in s) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); } return (x0, x1, y0, y1); }
        static void Move(List<List<Spot>> all, float x, float y) { foreach (var s in all) for (int i = 0; i < s.Count; i++) s[i] = new Spot(s[i].X + x, s[i].Y + y); }

        // ---- one line, written
        List<List<Spot>> Row(string line)
        {
            var all = new List<List<Spot>>(); float at = 0; char last = '\0';
            foreach (char c in line)
            {
                if (!letters.TryGetValue(c, out var l)) { at += blank; last = '\0'; continue; }
                at += Pair(last, c); foreach (var s in l.Strokes) { var spots = new List<Spot>(s.Count); foreach (var p in s) spots.Add(new Spot(p.X + at, p.Y)); all.Add(spots); } last = c; at += l.Wide;
            }
            return all;
        }
        static float Far(Spot a, Spot b) { float x = a.X - b.X, y = a.Y - b.Y; return (float)Math.Sqrt(x * x + y * y); }
        static (Spot At, float Far) Nearest(Spot p, Spot a, Spot b) { float x = b.X - a.X, y = b.Y - a.Y, l = x * x + y * y, t = l > 0 ? Math.Max(0, Math.Min(1, ((p.X - a.X) * x + (p.Y - a.Y) * y) / l)) : 0; var q = new Spot(a.X + x * t, a.Y + y * t); return (q, Far(p, q)); }
        /// Points a straight piece does not need are left out.
        static List<Spot> Sparse(List<Spot> l, float off, float longest)
        {
            var kept = new List<Spot> { l[0] }; int from = 0; for (int k = 2; k < l.Count; k++) { bool leave = Far(l[from], l[k]) <= longest; for (int i = from + 1; leave && i < k; i++) leave = Nearest(l[i], l[from], l[k]).Far <= off; if (!leave) { from = k - 1; kept.Add(l[from]); } } kept.Add(l[l.Count - 1]); return kept;
        }

        // ---- the glass
        internal const byte Amber = 0, Blue = 1, Iron = 2, Brass = 3;
        /// Tubes and stars in one: places and normals (three numbers each), what each corner is made of, and the faces (as Unity counts them: seen from where their normal points).
        internal sealed class Glass
        {
            internal readonly List<float> P = new(), N = new(); internal readonly List<byte> Of = new(); internal readonly List<int> T = new();
            int Put(float x, float y, float z, float nx, float ny, float nz, byte of) { P.Add(x); P.Add(y); P.Add(z); N.Add(nx); N.Add(ny); N.Add(nz); Of.Add(of); return Of.Count - 1; }
            /// A rod along a line that lies flat at `z`; open ends are rounded.
            internal void Tube(List<Spot> l, float z, float r, int sides, bool closed, byte of)
            {
                int n = l.Count; if (n < 2) return; int first = Of.Count, rings = 0; float tx = 1, ty = 0;
                void Ring(float x, float y, float dx, float dy, float along, float wide) { rings++; for (int k = 0; k < sides; k++) { double a = k * 2 * Math.PI / sides; float c = (float)Math.Cos(a), s = (float)Math.Sin(a), flat = (float)Math.Sqrt(Math.Max(0, 1 - along * along)); Put(x - dy * c * r * wide, y + dx * c * r * wide, z + s * r * wide, -dy * c * flat + dx * along, dx * c * flat + dy * along, s * flat, of); } }
                for (int i = 0; i < n; i++)
                {
                    Spot p = closed ? l[(i + n - 1) % n] : l[Math.Max(0, i - 1)], q = closed ? l[(i + 1) % n] : l[Math.Min(n - 1, i + 1)]; float x = q.X - p.X, y = q.Y - p.Y, d = (float)Math.Sqrt(x * x + y * y); if (d > 1e-7f) { tx = x / d; ty = y / d; }
                    if (!closed && i == 0) { Ring(l[0].X - tx * r * .92f, l[0].Y - ty * r * .92f, tx, ty, -.93f, .38f); Ring(l[0].X - tx * r * .6f, l[0].Y - ty * r * .6f, tx, ty, -.6f, .8f); }
                    Ring(l[i].X, l[i].Y, tx, ty, 0, 1); if (!closed && i == n - 1) { Ring(l[i].X + tx * r * .6f, l[i].Y + ty * r * .6f, tx, ty, .6f, .8f); Ring(l[i].X + tx * r * .92f, l[i].Y + ty * r * .92f, tx, ty, .93f, .38f); }
                }
                for (int i = 0; i < (closed ? rings : rings - 1); i++) for (int k = 0; k < sides; k++) { int a = first + i * sides + k, b = first + i * sides + (k + 1) % sides, c = first + (i + 1) % rings * sides + k, d = first + (i + 1) % rings * sides + (k + 1) % sides; T.Add(a); T.Add(b); T.Add(d); T.Add(a); T.Add(d); T.Add(c); }
                if (closed) return; for (int e = 0; e < 2; e++) { int ring = e == 0 ? first : first + (rings - 1) * sides; for (int k = 1; k + 1 < sides; k++) { T.Add(ring); T.Add(ring + (e == 0 ? k + 1 : k)); T.Add(ring + (e == 0 ? k : k + 1)); } }
            }
            /// The estate's compass star, eight ridges raised towards whoever looks at the sign.
            internal void Raised(float x, float y, float z, float r, float thick)
            {
                var p = new Spot[16]; for (int k = 0; k < 16; k++) { double a = k * Math.PI / 8; float q = k % 4 == 0 ? r : k % 2 == 0 ? r * .55f : r * .17f * 1.35f; p[k] = new Spot((float)Math.Cos(a) * q, (float)Math.Sin(a) * q); }
                for (int k = 0; k < 16; k++) { Spot a = p[k], b = p[(k + 1) % 16]; float nx = -(a.Y * thick - b.Y * thick), ny = -(b.X * thick - a.X * thick), nz = -(a.X * b.Y - a.Y * b.X), d = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz); nx /= d; ny /= d; nz /= d; int i = Put(x + a.X, y + a.Y, z, nx, ny, nz, Brass); Put(x, y, z - thick, nx, ny, nz, Brass); Put(x + b.X, y + b.Y, z, nx, ny, nz, Brass); T.Add(i); T.Add(i + 1); T.Add(i + 2); }
            }
        }
        /// The sign as it hangs at (x, y), its glass at `z`, seen from the south: the name in amber with iron behind it, a star of brass and blue at either side.
        internal static Glass Bend(Laid laid, float x, float y, float z)
        {
            var g = new Glass(); float r = .0095f * (.55f + .45f * laid.Size); List<Spot> At(List<Spot> l, float by) { var o = new List<Spot>(l.Count); foreach (var p in l) o.Add(new Spot(p.X + x, p.Y + by)); return o; }
            foreach (var s in laid.Strokes) { var l = At(s, y - .01f); g.Tube(l, z, r, 8, false, Amber); g.Tube(l, z + .012f, r * .49f, 5, false, Iron); }
            for (int e = -1; e <= 1; e += 2)
            {
                float c = x + e * laid.Stars; g.Raised(c, y, z + .012f, .135f, .020f); var l = new List<Spot>(); for (int k = 0; k < 16; k++) { double a = k * Math.PI / 8; float q = k % 4 == 0 ? .150f : k % 2 == 0 ? .150f * .55f : .150f * .26f; l.Add(new Spot(c + (float)Math.Cos(a) * q, y + (float)Math.Sin(a) * q)); } g.Tube(l, z - .004f, .0075f, 7, true, Blue);
            }
            return g;
        }
    }
}
