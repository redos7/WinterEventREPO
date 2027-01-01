using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json.Linq;

namespace StarlightCabaret
{
    /// The year on printed sheets (the fountain's label, the battery's, the postcard's stamp and postmark): one place of a sheet as it is with any year of
    /// 2000 to 2099. Made at Authoring/StallShow/year.py: the place without a digit and the place inked all over; a digit is the one seen through the other.
    /// Nothing but numbers in here, no Unity: it runs beside the game, and ci/year-tests holds it against sheets that were printed with that year in one go.
    internal sealed class YearPrints
    {
        /// A picture of bytes, `Deep` of them a pixel, the top row first.
        internal sealed class Pixels { internal int Wide, Tall, Deep; internal byte[] B; }
        internal sealed class Place
        {
            internal string Name; internal string[] Sheets; internal int X, Y, W, H, Cell, Rows, Up, Less, Fine; internal int[] Ink; internal float Mid, Foot, Blur, Raised; internal float[][] Begins; internal float[] Stretch; internal Dictionary<string, int[]> Pieces = new Dictionary<string, int[]>();
        }
        /// The strips of digits: width and height, then a byte a pixel, deflated.
        internal static Pixels Unpacked(byte[] file) { var p = new Pixels { Wide = BitConverter.ToInt32(file, 0), Tall = BitConverter.ToInt32(file, 4), Deep = 1 }; using var s = new DeflateStream(new MemoryStream(file, 8, file.Length - 8), CompressionMode.Decompress); using var o = new MemoryStream(p.Wide * p.Tall); s.CopyTo(o); p.B = o.ToArray(); return p; }
        internal readonly Dictionary<string, Place> Places = new Dictionary<string, Place>(); readonly Pixels pieces, ink; readonly int pad;

        internal YearPrints(string told, Pixels pieces, Pixels ink)
        {
            this.pieces = pieces; this.ink = ink; var all = JObject.Parse(told); pad = (int)all["pad"];
            foreach (var one in (JObject)all["places"])
            {
                var t = one.Value; var at = t["at"]; var p = new Place { Name = one.Key, Sheets = t["sheets"].ToObject<string[]>(), X = (int)at[0], Y = (int)at[1], W = (int)at[2], H = (int)at[3], Cell = (int)t["cell"], Rows = (int)t["tall"], Up = (int)t["up"], Less = (int)t["less"], Fine = (int)t["fine"], Ink = t["ink"].ToObject<int[]>(), Mid = (float)t["mid"], Foot = (float)t["foot"], Blur = (float)t["blur"], Raised = (float)t["raised"], Begins = t["begins"].ToObject<float[][]>(), Stretch = t["stretch"].ToObject<float[]>() };
                foreach (var piece in (JObject)t["pieces"]) p.Pieces[piece.Key] = piece.Value.ToObject<int[]>(); Places[one.Key] = p;
            }
        }

        /// How much of one lettering (its fill, or its dark edge) lies on each pixel of the place.
        float[] Inked(Place p, int kind, int year)
        {
            var o = new float[p.W * p.H]; year -= p.Less; int n = (year % 100 + 100) % 100; var begins = p.Begins[n]; float stretch = p.Stretch.Length > 0 ? p.Stretch[n] : 1, one = 1f / p.Fine; string word = (2000 + n).ToString(); word = word.Substring(4 - begins.Length);
            float At(int cell, float u, float v)
            {
                // (Between four pixels of the strip; outside the digit's own cell there is none.)
                u -= .5f; v -= .5f; int x = (int)Math.Floor(u), y = (int)Math.Floor(v); float f = u - x, g = v - y; float One(int a, int b) => a < 0 || b < 0 || a >= p.Cell || b >= p.Rows ? 0 : ink.B[((p.Ink[kind] + b) * ink.Wide + cell * p.Cell + a) * ink.Deep];
                return (One(x, y) * (1 - f) + One(x + 1, y) * f) * (1 - g) + (One(x, y + 1) * (1 - f) + One(x + 1, y + 1) * f) * g;
            }
            for (int k = 0; k < begins.Length; k++)
            {
                float from = p.Mid + begins[k] - p.X; int cell = word[k] - '0', a = Math.Max(0, (int)Math.Floor(from - pad * one * stretch)), b = Math.Min(p.W, (int)Math.Ceiling(from + (p.Cell - pad) * one * stretch)), c = Math.Max(0, (int)Math.Floor(p.Foot - p.Y - p.Up)), d = Math.Min(p.H, (int)Math.Ceiling(p.Foot - p.Y - p.Up + p.Rows * one));
                for (int y = c; y < d; y++) for (int x = a; x < b; x++)
                {
                    // The strip is so many times as large: four of its pixels, or sixteen, make one.
                    float sum = 0; for (int j = 0; j < p.Fine; j++) for (int q = 0; q < p.Fine; q++) sum += At(cell, (x + (q + .5f) * one - from) / stretch * p.Fine + pad, (y + (j + .5f) * one - (p.Foot - p.Y)) * p.Fine + p.Up * p.Fine);
                    int i = y * p.W + x; o[i] = Math.Max(o[i], sum / (p.Fine * p.Fine * 255f));
                }
            }
            return o;
        }
        static float[] Halved(float[] a, int w, int h) { var o = new float[w / 2 * (h / 2)]; for (int y = 0; y < h / 2; y++) for (int x = 0; x < w / 2; x++) { int i = y * 2 * w + x * 2; o[y * (w / 2) + x] = (a[i] + a[i + 1] + a[i + w] + a[i + w + 1]) * .25f; } return o; }
        static float[] Blurred(float[] a, int w, int h, float by)
        {
            int r = (int)Math.Ceiling(by * 3); var k = new float[r + 1]; float all = 0; for (int i = 0; i <= r; i++) { k[i] = (float)Math.Exp(-i * i / (2 * by * by)); all += i == 0 ? k[i] : 2 * k[i]; } var t = new float[a.Length]; var o = new float[a.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float s = a[y * w + x] * k[0]; for (int i = 1; i <= r; i++) s += (a[y * w + Math.Max(0, x - i)] + a[y * w + Math.Min(w - 1, x + i)]) * k[i]; t[y * w + x] = s / all; }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float s = t[y * w + x] * k[0]; for (int i = 1; i <= r; i++) s += (t[Math.Max(0, y - i) * w + x] + t[Math.Min(h - 1, y + i) * w + x]) * k[i]; o[y * w + x] = s / all; }
            return o;
        }
        float Piece(int[] at, int x, int y, int c) => pieces.B[((at[1] + y) * pieces.Wide + at[0] + x) * pieces.Deep + c];

        /// The place on one of its sheets with that year, three bytes a pixel, the top row first.
        internal Pixels Made(string place, string sheet, int year)
        {
            var p = Places[place]; var fill = Inked(p, 0, year); var edge = p.Ink.Length > 1 ? Inked(p, 1, year) : null; var bare = p.Pieces[sheet]; int w = bare[2], h = bare[3]; var o = new Pixels { Wide = w, Tall = h, Deep = 3, B = new byte[w * h * 3] }; bool half = w < p.W;
            int[] Of(string kind) => p.Pieces.TryGetValue(sheet + " " + kind, out var q) ? q : null; var inked = Of("ink"); var dark = Of("edge"); byte Round(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v + .5f)));
            if (inked != null)
            {
                if (half) { fill = Halved(fill, p.W, p.H); edge = edge == null ? null : Halved(edge, p.W, p.H); }
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) { int i = y * w + x; float v = Piece(bare, x, y, c); if (edge != null && edge[i] > 0) v += (Piece(dark, x, y, c) - v) * edge[i]; v += (Piece(inked, x, y, c) - v) * fill[i]; o.B[i * 3 + c] = Round(v); }
                return o;
            }
            // The relief: the gold stands out a little, with a soft rim; what slopes there already stays (under the dark edge: that of the edge). Where the gold is worn
            // through it does not stand out (the finish sheet's blue says where; the battery's is whole).
            if (edge == null) { var worn = p.Pieces[p.Sheets[1] + " ink"]; for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) fill[y * p.W + x] *= Piece(worn, x / 2, y / 2, 2) / 255f; } else edge = Halved(edge, p.W, p.H);
            var high = Blurred(fill, p.W, p.H, p.Blur); var right = new float[high.Length]; var down = new float[high.Length];
            for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) { int i = y * p.W + x; right[i] = (high[y * p.W + Math.Min(p.W - 1, x + 1)] - high[y * p.W + Math.Max(0, x - 1)]) * .5f * p.Raised; down[i] = (high[Math.Min(p.H - 1, y + 1) * p.W + x] - high[Math.Max(0, y - 1) * p.W + x]) * .5f * p.Raised; }
            right = Halved(right, p.W, p.H); down = Halved(down, p.W, p.H);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                (float, float) Slope(int[] at) { float a = Piece(at, x, y, 0) / 127.5f - 1, b = Piece(at, x, y, 1) / 127.5f - 1, c = Math.Max(.1f, Piece(at, x, y, 2) / 127.5f - 1); return (a / c, b / c); }
                int i = y * w + x; var (sx, sy) = Slope(bare); if (edge != null && edge[i] > 0) { var (ex, ey) = Slope(dark); sx += (ex - sx) * edge[i]; sy += (ey - sy) * edge[i]; }
                sx -= right[i]; sy += down[i]; float n = (float)Math.Sqrt(sx * sx + sy * sy + 1); o.B[i * 3] = Round((sx / n + 1) * 127.5f); o.B[i * 3 + 1] = Round((sy / n + 1) * 127.5f); o.B[i * 3 + 2] = Round((1 / n + 1) * 127.5f);
            }
            return o;
        }
    }
}
