using System;
using System.Collections.Generic;
using System.Linq;

namespace StarlightCabaret
{
    /// The slate in the mine, without Unity (ci/prison-tests): the pen, what goes over the wire, what the rag takes away.
    /// Places are units of 2 mm from the lower left corner. Server/src/prison_chalk.rs reckons the same way.
    internal static class ChalkRules
    {
        internal const float Unit = .002f, RagReach = 28;
        internal const int LinePoints = 64;
        internal readonly struct Spot : IEquatable<Spot>
        {
            internal readonly short X, Y;
            internal Spot(int x, int y) { X = (short)x; Y = (short)y; }
            public bool Equals(Spot o) => X == o.X && Y == o.Y;
            public override bool Equals(object o) => o is Spot s && Equals(s);
            public override int GetHashCode() => X << 16 ^ Y;
            public override string ToString() => X + "," + Y;
        }

        internal static byte[] Bytes(IReadOnlyList<Spot> points)
        {
            var data = new byte[1 + 2 * points.Count]; int whole = points[0].X << 12 | points[0].Y & 4095;
            data[0] = (byte)(whole >> 16); data[1] = (byte)(whole >> 8); data[2] = (byte)whole;
            for (int i = 1; i < points.Count; i++) { data[1 + 2 * i] = (byte)(sbyte)(points[i].X - points[i - 1].X); data[2 + 2 * i] = (byte)(sbyte)(points[i].Y - points[i - 1].Y); }
            return data;
        }
        internal static string Text(IReadOnlyList<Spot> points) => Convert.ToBase64String(Bytes(points));
        static List<Spot> Points(byte[] data, int from, int count)
        {
            var points = new List<Spot>(count); int whole = data[from] << 16 | data[from + 1] << 8 | data[from + 2], x = whole >> 12, y = whole & 4095;
            points.Add(new Spot(x, y));
            for (int i = 1; i < count; i++) { x += (sbyte)data[from + 1 + 2 * i]; y += (sbyte)data[from + 2 + 2 * i]; points.Add(new Spot(x, y)); }
            return points;
        }

        /// One line as it is known here. `Left`: what the rag in one's own hand has left of it, until the server says so too.
        internal sealed class Line
        {
            internal uint Id; internal int By, Colour; internal bool Piece; internal List<Spot> Points; internal List<List<Spot>> Left;
            /// How many of its points have been shown so far: others' lines grow before one's eyes.
            internal float Shown;
        }
        internal struct Hand { internal int Actor, Tool; internal Spot At; }
        /// The slate as the answers make it.
        internal sealed class Known
        {
            internal readonly Dictionary<uint, Line> Lines = new Dictionary<uint, Line>();
            internal uint Count; internal int Room, Mine = -1; internal uint Stroke, Taken;
            internal readonly List<Hand> Hands = new List<Hand>();
            /// What the last answer changed: new or grown, and gone.
            internal readonly List<Line> Fresh = new List<Line>(), Gone = new List<Line>(); internal bool Whole;
            internal void Forget() { Gone.Clear(); Gone.AddRange(Lines.Values); Fresh.Clear(); Lines.Clear(); Hands.Clear(); Count = 0; }
            /// False when it is not an answer of the slate's.
            internal bool Take(string text)
            {
                if (text == null || !text.StartsWith("slate:", StringComparison.Ordinal)) return false;
                var part = text.Split(':'); if (part.Length != 10) return true;
                try
                {
                    var hands = Convert.FromBase64String(part[7]); var gone = Convert.FromBase64String(part[8]); var data = Convert.FromBase64String(part[9]);
                    Fresh.Clear(); Gone.Clear(); Hands.Clear(); Whole = part[2] == "1";
                    var had = Whole ? new Dictionary<uint, Line>(Lines) : null; if (Whole) Lines.Clear();
                    for (int i = 0; i + 3 <= gone.Length; i += 3) { uint id = (uint)(gone[i] << 16 | gone[i + 1] << 8 | gone[i + 2]); if (Lines.TryGetValue(id, out var was)) { Gone.Add(was); Lines.Remove(id); } }
                    for (int i = 0; i + 9 <= data.Length;)
                    {
                        uint id = (uint)(data[i] << 16 | data[i + 1] << 8 | data[i + 2]); int count = data[i + 5]; if (count == 0 || i + 7 + 2 * count > data.Length) break;
                        var points = Points(data, i + 6, count);
                        if (!Lines.TryGetValue(id, out var line)) { if (had == null || !had.TryGetValue(id, out line)) line = new Line { Id = id }; else had.Remove(id); Lines[id] = line; }
                        line.By = data[i + 3]; line.Colour = data[i + 4] & 127; line.Piece = data[i + 4] > 127; line.Points = points; line.Left = null; Fresh.Add(line);
                        i += 7 + 2 * count;
                    }
                    if (had != null) Gone.AddRange(had.Values);
                    for (int i = 0; i + 8 <= hands.Length; i += 8)
                    {
                        int whole = hands[i + 5] << 16 | hands[i + 6] << 8 | hands[i + 7];
                        Hands.Add(new Hand { Actor = hands[i] << 24 | hands[i + 1] << 16 | hands[i + 2] << 8 | hands[i + 3], Tool = hands[i + 4], At = new Spot(whole >> 12, whole & 4095) });
                    }
                    Count = uint.Parse(part[1]); Room = int.Parse(part[3]); Mine = int.Parse(part[4]); Stroke = uint.Parse(part[5]); Taken = uint.Parse(part[6]);
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is OverflowException) { }
                return true;
            }
        }

        /// Follows the eye and keeps as few points as show the same line: one more only where it bends.
        internal sealed class Pen
        {
            const float Still = 1.5f, Off = .9f; const int Far = 90;
            readonly List<(float x, float y)> since = new List<(float, float)>();
            /// The stroke as it will be on the slate; the eye is at Tip, a little further on.
            internal readonly List<Spot> Points = new List<Spot>(); internal (float x, float y) Tip; internal bool Down;
            internal void Begin(float x, float y) { Points.Clear(); since.Clear(); Points.Add(Round(x, y)); Tip = (x, y); Down = true; }
            static Spot Round(float x, float y) => new Spot((int)MathF.Round(x), (int)MathF.Round(y));
            internal void Move(float x, float y)
            {
                if (!Down) return;
                var last = Points[Points.Count - 1]; float dx = x - Tip.x, dy = y - Tip.y, step = MathF.Sqrt(dx * dx + dy * dy);
                if (step < Still) return;
                // A quick turn of the head: the step is taken in pieces that fit into a byte each.
                int pieces = (int)MathF.Ceiling(step / Far); var from = Tip;
                for (int i = 1; i <= pieces; i++) One(from.x + dx * i / pieces, from.y + dy * i / pieces);
            }
            void One(float x, float y)
            {
                var last = Points[Points.Count - 1]; float far = MathF.Sqrt((x - last.X) * (x - last.X) + (y - last.Y) * (y - last.Y)); bool bends = far > Far;
                foreach (var p in since) if (Away(p.x, p.y, last.X, last.Y, x, y) > Off) { bends = true; break; }
                if (bends && since.Count > 0) { Put(Tip.x, Tip.y); since.Clear(); }
                since.Add((x, y)); Tip = (x, y);
            }
            void Put(float x, float y) { var p = Round(x, y); if (!p.Equals(Points[Points.Count - 1])) Points.Add(p); }
            /// What is not in the points yet goes in: for sending, and at the end.
            internal void Settle() { if (since.Count > 0) { Put(Tip.x, Tip.y); since.Clear(); } }
            internal void End() { Settle(); Down = false; }
        }

        internal static float Away(float x, float y, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l = dx * dx + dy * dy, k = l > 0 ? Math.Clamp(((x - ax) * dx + (y - ay) * dy) / l, 0, 1) : 0;
            x -= ax + dx * k; y -= ay + dy * k; return MathF.Sqrt(x * x + y * y);
        }
        /// What is left of a line after the rag has gone along `way`; null: it was not touched.
        internal static List<List<Spot>> Wiped(IReadOnlyList<Spot> line, IReadOnlyList<Spot> way)
        {
            int ax = int.MaxValue, ay = ax, bx = int.MinValue, by = bx, cx = ax, cy = ax, ex = bx, ey = bx;
            foreach (var p in line) { ax = Math.Min(ax, p.X); ay = Math.Min(ay, p.Y); bx = Math.Max(bx, p.X); by = Math.Max(by, p.Y); }
            foreach (var p in way) { cx = Math.Min(cx, p.X); cy = Math.Min(cy, p.Y); ex = Math.Max(ex, p.X); ey = Math.Max(ey, p.Y); }
            if (bx < cx - RagReach || ax > ex + RagReach || by < cy - RagReach || ay > ey + RagReach) return null;
            var fine = new List<(Spot at, bool own)> { (line[0], true) };
            for (int i = 1; i < line.Count; i++)
            {
                float dx = line[i].X - line[i - 1].X, dy = line[i].Y - line[i - 1].Y; int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy) / 8));
                for (int s = 1; s <= steps; s++) { float k = s / (float)steps; fine.Add((new Spot(line[i - 1].X + (int)MathF.Round(dx * k, MidpointRounding.AwayFromZero), line[i - 1].Y + (int)MathF.Round(dy * k, MidpointRounding.AwayFromZero)), s == steps)); }
            }
            bool Near(Spot p)
            {
                if (way.Count == 1) return Away(p.X, p.Y, way[0].X, way[0].Y, way[0].X, way[0].Y) < RagReach;
                for (int i = 1; i < way.Count; i++) if (Away(p.X, p.Y, way[i - 1].X, way[i - 1].Y, way[i].X, way[i].Y) < RagReach) return true;
                return false;
            }
            var keep = fine.Select(f => !Near(f.at)).ToArray(); if (keep.All(k => k)) return null;
            var left = new List<List<Spot>>();
            for (int i = 0; i < fine.Count; i++)
            {
                if (!keep[i]) continue;
                if (i == 0 || !keep[i - 1]) left.Add(new List<Spot> { fine[i].at });
                else if (fine[i].own || i + 1 == fine.Count || !keep[i + 1]) left[left.Count - 1].Add(fine[i].at);
            }
            left.RemoveAll(l => l.Count < 2); return left;
        }
        /// The round line through the points: some between them where it bends.
        internal static void Round(IReadOnlyList<Spot> p, int count, (float x, float y)? tip, List<(float x, float y)> to)
        {
            to.Clear(); int n = count + (tip != null ? 1 : 0); if (n == 0) return;
            (float x, float y) At(int i) { i = Math.Clamp(i, 0, n - 1); return i < count ? (p[i].X, p[i].Y) : tip.Value; }
            to.Add(At(0));
            for (int i = 0; i + 1 < n; i++)
            {
                var (a, b, c, d) = (At(i - 1), At(i), At(i + 1), At(i + 2)); float bx = c.x - b.x, by = c.y - b.y, l = MathF.Sqrt(bx * bx + by * by);
                if (l < .01f) continue;
                float bend = Math.Max(Turn(b.x - a.x, b.y - a.y, bx, by), Turn(bx, by, d.x - c.x, d.y - c.y)); int parts = l < 5 || bend < .10f ? 1 : bend < .45f ? 2 : bend < 1.5f ? 4 : 1;
                // A sharp corner stays one.
                float la = Turn(b.x - a.x, b.y - a.y, bx, by) > 1.5f ? 0 : 1, lb = Turn(bx, by, d.x - c.x, d.y - c.y) > 1.5f ? 0 : 1;
                float mx = la > 0 ? (c.x - a.x) * .5f : bx, my = la > 0 ? (c.y - a.y) * .5f : by, ox = lb > 0 ? (d.x - b.x) * .5f : bx, oy = lb > 0 ? (d.y - b.y) * .5f : by;
                (mx, my) = Held(mx, my, l); (ox, oy) = Held(ox, oy, l);
                for (int s = 1; s <= parts; s++)
                {
                    float t = s / (float)parts, t2 = t * t, t3 = t2 * t, h0 = 2 * t3 - 3 * t2 + 1, h1 = t3 - 2 * t2 + t, h2 = -2 * t3 + 3 * t2, h3 = t3 - t2;
                    to.Add((h0 * b.x + h1 * mx + h2 * c.x + h3 * ox, h0 * b.y + h1 * my + h2 * c.y + h3 * oy));
                }
            }
        }
        static (float, float) Held(float x, float y, float most) { float l = MathF.Sqrt(x * x + y * y); return l <= most || l < .001f ? (x, y) : (x * most / l, y * most / l); }
        static float Turn(float ax, float ay, float bx, float by) => ax == 0 && ay == 0 || bx == 0 && by == 0 ? 0 : MathF.Abs(MathF.Atan2(ax * by - ay * bx, ax * bx + ay * by));
    }
}
