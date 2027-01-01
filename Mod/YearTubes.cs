using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace StarlightCabaret
{
    /// The glasses of any year: their frame and the first two digits stay as they were modelled (Authoring/StallShow/models.py), the last two are bent here along the
    /// same script's lines by the same rule: a tube of gas, the glass round it, the light about it, and a black boot on each end. No Unity in here (ci/year-tests
    /// holds 2027 against the model itself).
    internal sealed class YearTubes
    {
        /// What a mesh consists of, three numbers a corner (uv: two, colour: four bytes), and its triangles by sub-mesh.
        internal sealed class Shape
        {
            internal readonly List<float> At, Nrm, Uv; internal readonly List<byte> Col; internal readonly List<int>[] Tri; internal int Count => At.Count / 3;
            /// room: for so many corners.
            internal Shape(int subs, int room = 64) { At = new List<float>(room * 3); Nrm = new List<float>(room * 3); Uv = new List<float>(room * 2); Col = new List<byte>(room * 4); Tri = new List<int>[subs]; for (int i = 0; i < subs; i++) Tri[i] = new List<int>(); }
        }
        readonly double high, step; readonly double[][][] lines, bars; readonly int[][] boots;
        internal YearTubes(JToken told) { high = (double)told["high"]; step = (double)told["step"]; lines = told["lines"].ToObject<double[][][]>(); bars = told["bars"].ToObject<double[][][]>(); boots = told["boots"].ToObject<int[][]>(); }

        struct V { internal double X, Y, Z; internal V(double x, double y, double z) { X = x; Y = y; Z = z; } public static V operator +(V a, V b) => new V(a.X + b.X, a.Y + b.Y, a.Z + b.Z); public static V operator -(V a, V b) => new V(a.X - b.X, a.Y - b.Y, a.Z - b.Z); public static V operator *(V a, double k) => new V(a.X * k, a.Y * k, a.Z * k); internal static double Dot(V a, V b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z; internal static V Cross(V a, V b) => new V(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); internal V Unit { get { double l = Math.Max(1e-9, Math.Sqrt(Dot(this, this))); return new V(X / l, Y / l, Z / l); } } }
        /// Something drawn flat (x, y, how far before it) laid round the face.
        static V Wrap(double x, double y, double deep) { const double radius = .40, front = .139; double a = x / radius, d = radius + deep; return new V(Math.Sin(a) * d, y, Math.Cos(a) * d - radius + front); }
        /// A line of a digit where it stands on the brow: place 0 is the first digit, to the left of whoever reads it. (Each is flat and turned only a third as far as the brow; it leans a little outwards, but for the seven's bar.)
        V[] Stand(double[][] line, int place, bool leans)
        {
            double off = 1.5 - place, lift = .139 - .012 * (Math.Abs(place - 1.5) - .5), lean = leans ? off * -.035 : 0, yaw = off * step / .40 * .34; var foot = Wrap(off * step, lift, .006);
            return Array.ConvertAll(line, p => { double x = (.31 - p[0]) * high * .98, y = p[1] * high, u = x * Math.Cos(lean) - y * Math.Sin(lean), v = x * Math.Sin(lean) + y * Math.Cos(lean); return foot + new V(u * Math.Cos(yaw), v, -u * Math.Sin(yaw)); });
        }
        /// A tube along a path, round, its ends closed by a dome each.
        static void Sweep(Shape to, int sub, V[] p, Func<int, double> radius, int sides, V up, bool cap, byte red, byte[] open = null)
        {
            int n = p.Length, ring = sides + 1, first = to.Count; var t = new V[n]; var u = new V[n]; var w = new V[n]; for (int i = 0; i < n; i++) t[i] = (i == 0 ? p[1] - p[0] : i == n - 1 ? p[n - 1] - p[n - 2] : (p[i + 1] - p[i - 1]) * .5).Unit;
            u[0] = V.Cross(t[0], up).Unit; for (int i = 1; i < n; i++) u[i] = (u[i - 1] - t[i] * V.Dot(u[i - 1], t[i])).Unit; for (int i = 0; i < n; i++) w[i] = V.Cross(t[i], u[i]);
            var at = new List<V>(); var nrm = new List<V>(); var uv = new List<(double, double)>(); var tri = new List<int>(); double all = 0; var far = new double[n]; for (int i = 1; i < n; i++) { var d = p[i] - p[i - 1]; far[i] = all += Math.Sqrt(V.Dot(d, d)); }
            V Out(int i, int q) { double f = 2 * Math.PI * q / sides; return u[i] * Math.Cos(f) + w[i] * Math.Sin(f); }
            for (int i = 0; i < n; i++) for (int q = 0; q < ring; q++) { at.Add(p[i] + Out(i, q) * radius(i)); nrm.Add(default); uv.Add((far[i] / all, q / (double)sides)); }
            for (int i = 0; i < n - 1; i++) for (int q = 0; q < sides; q++) { int a = i * ring + q, c = a + ring; tri.AddRange(new[] { a, c, a + 1, a + 1, c, c + 1 }); }
            for (int k = 0; k < tri.Count; k += 3) { var f = V.Cross(at[tri[k + 1]] - at[tri[k]], at[tri[k + 2]] - at[tri[k]]); for (int j = 0; j < 3; j++) nrm[tri[k + j]] += f; }
            for (int i = 0; i < n; i++) { var seam = nrm[i * ring].Unit + nrm[i * ring + sides].Unit; nrm[i * ring] = nrm[i * ring + sides] = seam; for (int q = 0; q < ring; q++) nrm[i * ring + q] = nrm[i * ring + q].Unit; }
            // (Inside a sharp bend the wide shell of light folds over itself: there its normals look inwards, and it is dark. That is so in the model too.)
            double outward = 0; for (int i = 0; i < n; i++) for (int q = 0; q < ring; q++) outward += V.Dot(nrm[i * ring + q], Out(i, q)) * radius(i); if (outward < 0) for (int i = 0; i < nrm.Count; i++) nrm[i] = nrm[i] * -1;
            if (cap) for (int e = 0; e < 2; e++)
            {
                int end = e == 0 ? 0 : n - 1, before = end * ring; double sign = e == 0 ? -1 : 1;
                for (int k = 1; k <= 3; k++)
                {
                    double f = k / 3.0 * Math.PI / 2; int now = at.Count; for (int q = 0; q < ring; q++) { var d = Out(end, q) * Math.Cos(f) + t[end] * (sign * Math.Sin(f)); at.Add(p[end] + d * radius(end)); nrm.Add(d.Unit); uv.Add((far[end] / all, q / (double)sides)); }
                    for (int q = 0; q < sides; q++) tri.AddRange(new[] { before + q, now + q, before + q + 1, before + q + 1, now + q, now + q + 1 }); before = now;
                }
            }
            for (int k = 0; k < tri.Count; k += 3) { int a = tri[k], b = tri[k + 1], c = tri[k + 2]; if (V.Dot(V.Cross(at[b] - at[a], at[c] - at[a]), nrm[a] + nrm[b] + nrm[c]) < 0) (b, c) = (c, b); to.Tri[sub].Add(first + a); to.Tri[sub].Add(first + b); to.Tri[sub].Add(first + c); }
            for (int i = 0; i < at.Count; i++) { to.At.Add((float)at[i].X); to.At.Add((float)at[i].Y); to.At.Add((float)at[i].Z); to.Nrm.Add((float)nrm[i].X); to.Nrm.Add((float)nrm[i].Y); to.Nrm.Add((float)nrm[i].Z); to.Uv.Add((float)uv[i].Item1); to.Uv.Add((float)uv[i].Item2); to.Col.Add(open == null ? red : (byte)255); to.Col.Add(open == null ? (byte)0 : (byte)255); to.Col.Add(open == null ? (byte)0 : (byte)255); to.Col.Add(open == null ? (byte)255 : open[i % open.Length]); }
        }
        static V[] Thinned(V[] p) { int k = p.Length > 24 ? 3 : p.Length > 9 ? 2 : 1; var o = new List<V>(); for (int i = 0; i < p.Length; i += k) o.Add(p[i]); if ((p.Length - 1) % k != 0) o.Add(p[p.Length - 1]); return o.ToArray(); }

        /// What of the modelled glasses stays: all corners but those of the last two digits' tubes (told by the red of their colour) or boots (told by their numbers).
        Shape Bare(Shape from, bool solid, List<byte> open)
        {
            var o = new Shape(from.Tri.Length, from.Count + 1200); var now = new int[from.Count];
            for (int i = 0; i < from.Count; i++)
            {
                int tube = (from.Col[i * 4] * 8 + 127) / 255; bool away = solid ? i >= boots[2][0] && i < boots[2][0] + boots[2][1] || i >= boots[3][0] && i < boots[3][0] + boots[3][1] : tube == 2 || tube == 3; now[i] = away ? -1 : o.Count; if (away) { if (solid && i < boots[2][0] + boots[2][1]) open.Add(from.Col[i * 4 + 3]); continue; }
                for (int k = 0; k < 3; k++) { o.At.Add(from.At[i * 3 + k]); o.Nrm.Add(from.Nrm[i * 3 + k]); } for (int k = 0; k < 2; k++) o.Uv.Add(from.Uv[i * 2 + k]); for (int k = 0; k < 4; k++) o.Col.Add(from.Col[i * 4 + k]);
            }
            for (int s = 0; s < from.Tri.Length; s++) for (int k = 0; k < from.Tri[s].Count; k += 3) { int a = now[from.Tri[s][k]], b = now[from.Tri[s][k + 1]], c = now[from.Tri[s][k + 2]]; if (a >= 0 && b >= 0 && c >= 0) { o.Tri[s].Add(a); o.Tri[s].Add(b); o.Tri[s].Add(c); } } return o;
        }
        /// One part of the glasses ("Glasses": the frame; "GlassesGas", "GlassesGlass", "GlassesAura", and the two lighter ones with "Far") with another year's last two
        /// digits. `black`: the sub-mesh the boots belong to. The far frame has nothing of a digit.
        internal Shape Made(string part, Shape from, int year, int black)
        {
            bool solid = part == "Glasses", far = part.EndsWith("Far", StringComparison.Ordinal); var open = new List<byte>(); var o = Bare(from, solid, open); var up = new V(0, 1, .2); string kind = far ? part.Substring(0, part.Length - 3) : part;
            double thick = kind == "GlassesGas" ? .60 : kind == "GlassesGlass" ? 1 : 3.6; int sides = kind == "GlassesGas" ? 8 : kind == "GlassesGlass" ? 12 : 10;
            for (int place = 2; place < 4; place++)
            {
                int d = place == 2 ? year / 10 % 10 : year % 10;
                foreach (var (line, r, leans) in new[] { (lines[d], .0070, true), (bars[d], .0056, false) })
                {
                    if (line.Length == 0) continue; var p = Stand(line, place, leans);
                    if (!solid) { Sweep(o, 0, far ? Thinned(p) : p, _ => r * thick, far ? Math.Max(4, sides / 2) : sides, up, !far, (byte)(place / 8.0 * 255 + .5)); continue; }
                    // A black boot on each end.
                    foreach (var (end, into) in new[] { (0, 1), (p.Length - 1, p.Length - 2) }) { var way = (p[end] - p[into]).Unit; var q = new[] { -.0045, -.002, .003, .0045 }; var wide = new[] { 1.12, 1.22, 1.22, .7 }; Sweep(o, black, Array.ConvertAll(q, k => p[end] + way * k), i => r * wide[i], 12, new V(0, 0, 1), true, 0, open.ToArray()); }
                }
            }
            return o;
        }
    }
}
