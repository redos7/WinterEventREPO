using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The blown glass figures of the great tree: fourteen of them, painted, each with its brass cap and loop (GreatTree/toys.*, made by
    // Authoring/GreatTree/toys/toys.py out of one drawing). The house hangs some hundred and twenty on the outer boughs, never two alike beside each other;
    // the guests find them in the basket of glass. With them comes what winds between the garlands: a chain of gold and pearls, a ribbon of velvet, lanterns of
    // stained glass, cut drops round the lamps. All of it is drawn with TreeToy.shader.
    internal static class GreatTreeToys
    {
        /// The one switch: false, and the tree stands with its plain balls and onion lanterns as before, none of this is made or loaded.
        internal static readonly bool On = true;
        internal const int Kinds = 14; /// One unit of a mould (a figure's height, loop and all) in metres: in a hand, and on the tree below and under the star.
        internal const float InHand = .19f, Below = .66f, Above = .37f; internal const int Most = 90; internal static float Larger = 1;
        internal static readonly string[] Names = { "Паровозик", "Лисичка", "Щелкунчик", "Месяц", "Робот", "Без пяти двенадцать", "Микрофон", "Маска", "Домик в шаре", "Воздушный шар", "Шишка", "Сосулька", "Рубиновый шар", "Полуночный шар" }; // loc:keep (L.T where shown)
        internal const byte Gold = 1, Bead = 5, Pearl = 6, Velvet = 7, Chain = 8, Pane = 9, Iron = 10, Drop = 11;

        sealed class Mould { internal Vector3[] V, N, X; internal Vector2[] U; internal byte[] K; internal ushort[] T; internal float[] W; }
        static readonly Mould[,] moulds = new Mould[2, Kinds]; internal static Vector4 Globe { get; private set; } /// They can be had: moulds, sheet and shader are there.
        internal static bool Here { get; set; }
        /// Their shader has a small bundle of its own beside the tree's (Authoring/GreatTree/build.py --toys).
        static Shader glass; internal static Shader Glass()
        {
            if (glass) return glass; using var s = GreatTreeLook.Open("toys-d3d11"); if (s == null) return null; using var copy = new MemoryStream(); s.CopyTo(copy); var bundle = AssetBundle.LoadFromMemory(copy.ToArray()); if (!bundle) return null; foreach (var shader in bundle.LoadAllAssets<Shader>()) if (shader && shader.isSupported && shader.name == "StarlightCabaret/TreeToy") glass = shader; bundle.Unload(false); return glass;
        }
        internal static bool Load()
        {
            if (moulds[0, 0] != null) return true; using var s = GreatTreeLook.Open("toys.bin"); if (s == null) return false; using var r = new BinaryReader(s); if (r.ReadUInt32() != 0x31594F54) return false; float F() => r.ReadSingle(); Globe = new Vector4(F(), F(), F(), F()); F(); F(); F();
            for (int fine = 0; fine < 2; fine++) for (int k = 0; k < Kinds; k++)
            {
                int n = r.ReadUInt16(), t = r.ReadUInt16(); var m = new Mould { V = new Vector3[n], N = new Vector3[n], X = new Vector3[n], U = new Vector2[n], T = new ushort[t * 3], W = new float[n] }; Vector3 Way() { float x = r.ReadSByte(), y = r.ReadSByte(), z = r.ReadSByte(); return new Vector3(x, y, z) / 127f; }
                for (int i = 0; i < n; i++) { float x = r.ReadInt16(), y = r.ReadInt16(), z = r.ReadInt16(); m.V[i] = new Vector3(x, y, z) / 16000f; } for (int i = 0; i < n; i++) m.N[i] = Way().normalized; for (int i = 0; i < n; i++) m.X[i] = Way(); for (int i = 0; i < n; i++) { float u = r.ReadUInt16(), v = r.ReadUInt16(); m.U[i] = new Vector2(u, v) / 65535f; } m.K = r.ReadBytes(n); for (int i = 0; i < t * 3; i++) m.T[i] = r.ReadUInt16();
                for (int i = 0; i < n; i++) m.W[i] = Vector3.Cross(m.N[i], m.X[i]).y < 0 ? -1 : 1; if (m.K.Length < n) return false; moulds[fine, k] = m;
            }
            return true;
        }

        /// What is drawn in one go: corners of figures, beads, ribbon, lanterns. `rest`, `of`: where the thing hangs, on which bough, how it swings, which lamp is in it.
        internal sealed class Net
        {
            internal readonly List<Vector3> V = new(), N = new(); internal readonly List<Vector4> X = new(), U = new(), Rest = new(), Of = new(); internal readonly List<int> T = new(); internal Vector4 At, By = new Vector4(0, 0, -1, 0);
            internal int Add(Vector3 v, Vector3 n, Vector3 x, float w, Vector4 u) { V.Add(v); N.Add(n); X.Add(new Vector4(x.x, x.y, x.z, w)); U.Add(u); Rest.Add(At); Of.Add(By); return V.Count - 1; }
            internal void Hangs(Vector3 at, int bough, float t, float swing, int lamp = -1, float near = 0) { At = new Vector4(at.x, at.y, at.z, t); By = new Vector4(bough + 1, swing, lamp, near); }
            internal void Stands() { At = default; By = new Vector4(0, 0, -1, 0); }
            internal void Face(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
            /// Something turned round `up`: (radius, height) from above downwards.
            internal void Turned(Vector3 at, Quaternion q, int sides, byte of, float seed, params (float r, float y)[] line)
            {
                int start = V.Count, w = sides + 1; for (int k = 0; k < line.Length; k++) { var a = line[Mathf.Max(0, k - 1)]; var b = line[Mathf.Min(line.Length - 1, k + 1)]; var slope = new Vector2(a.y - b.y, b.r - a.r).normalized; if (slope == Vector2.zero) slope = Vector2.right; for (int s = 0; s <= sides; s++) { float c = s * Mathf.PI * 2 / sides; var o = new Vector3(Mathf.Cos(c), 0, Mathf.Sin(c)); Add(at + q * (o * line[k].r + Vector3.up * line[k].y), q * (o * slope.x + Vector3.up * slope.y), q * new Vector3(-o.z, 0, o.x), 1, new Vector4(line[k].y, c, of, seed)); } }
                for (int k = 0; k + 1 < line.Length; k++) for (int s = 0; s < sides; s++) { int i = start + k * w + s; if (line[k].r > 0) Face(i, i + 1, i + w); if (line[k + 1].r > 0) Face(i + 1, i + w + 1, i + w); }
            }
            /// A thin cord along points, metres along it in uv0.x; `hold` says before every corner where it hangs.
            internal void Cord(IReadOnlyList<Vector3> p, float r, int sides, byte of, Action<int> hold = null)
            {
                int start = V.Count, w = sides + 1; float run = 0; for (int k = 0; k < p.Count; k++) { hold?.Invoke(k); var way = (p[Mathf.Min(p.Count - 1, k + 1)] - p[Mathf.Max(0, k - 1)]).normalized; var x = Vector3.Cross(way, Vector3.up).normalized; if (x == Vector3.zero) x = Vector3.right; var y = Vector3.Cross(x, way); if (k > 0) run += (p[k] - p[k - 1]).magnitude; for (int s = 0; s <= sides; s++) { float c = s * Mathf.PI * 2 / sides; var o = x * Mathf.Cos(c) + y * Mathf.Sin(c); Add(p[k] + o * r, o, way, 1, new Vector4(run, c, of, 0)); } }
                for (int k = 0; k + 1 < p.Count; k++) for (int s = 0; s < sides; s++) { int i = start + k * w + s; Face(i, i + w, i + 1); Face(i + 1, i + w, i + w + 1); }
            }
            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, byte of, float seed) { var n = Vector3.Cross(b - a, d - a).normalized; var x = (b - a).normalized; int i = Add(a, n, x, 1, new Vector4(-1, -1, of, seed)); Add(b, n, x, 1, new Vector4(1, -1, of, seed)); Add(c, n, x, 1, new Vector4(1, 1, of, seed)); Add(d, n, x, 1, new Vector4(-1, 1, of, seed)); Face(i, i + 1, i + 2); Face(i, i + 2, i + 3); }
            internal Mesh Bake(string name) { var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(V); m.SetNormals(N); m.SetTangents(X); m.SetUVs(0, U); m.SetUVs(1, Rest); m.SetUVs(2, Of); m.SetTriangles(T, 0); m.RecalculateBounds(); return m; }
        }
        /// One figure under its loop: the loop's top is `at`, its face looks along +z of `q`.
        internal static void Make(Net s, int kind, Vector3 at, Quaternion q, float size, bool fine, float seed)
        {
            var m = moulds[fine ? 0 : 1, kind]; int start = s.V.Count; for (int i = 0; i < m.V.Length; i++) s.Add(at + q * (m.V[i] * size), q * m.N[i], q * m.X[i], m.W[i], new Vector4(m.U[i].x, m.U[i].y, m.K[i], seed)); for (int i = 0; i < m.T.Length; i += 3) s.Face(start + m.T[i], start + m.T[i + 1], start + m.T[i + 2]);
        }
        /// For a hand: how large each is there.
        internal static Mesh One(uint v) { var s = new Net(); Make(s, (int)(v % Kinds), Vector3.zero, Quaternion.identity, InHand, true, v); return s.Bake("Glass figure in a hand"); }

        /// The guests' own on the boughs (null: none of them hangs).
        internal static Mesh Hung(Newtonsoft.Json.Linq.JArray told)
        {
            var s = new Net(); foreach (var r in told)
            {
                if (r is not Newtonsoft.Json.Linq.JArray a || a.Count < 4) continue; int seat = (int)a[0]; if ((uint)seat >= GreatTreeForm.SeatCount || (int)a[1] != 1) continue; var p = GreatTreeForm.Seats[seat]; s.Hangs(p.At, p.Bough, p.T, 1);
                Make(s, (int)((uint)a[2] % Kinds), p.At + Vector3.down * .004f, Quaternion.LookRotation(p.Out) * Quaternion.Euler(0, 34 * (GreatTreeLook.GreatHash(seat * 1.9f) - .5f), 0), InHand, told.Count < 60, seat);
            }
            if (s.V.Count == 0) return null; var m = s.Bake("Glass figures on the great tree"); m.bounds = new Bounds(Vector3.up * (GreatTreeForm.Tall * .5f), new Vector3(15, 18, 15)); return m;
        }

        // ---- what the house hangs
        /// Where the house's balls hung: the figures take these places (GreatTreeOrnaments.House).
        internal static readonly List<GreatTreeForm.Seat> Places = new(); /// What else of the house hangs there already, and how far round it nothing of glass shall hang.
        internal static readonly List<(Vector3 At, float Wide)> Taken = new(); static readonly float hoist = GreatTreeStand.Size("hoist");
        /// How near a place is to the way of the basket on the rope: metres round the tree.
        static float FromHoist(Vector3 p) => Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg, hoist)) * Mathf.Deg2Rad * new Vector2(p.x, p.z).magnitude;
        internal static IEnumerator House(List<GreatTreeGarlands.Light> lights, List<List<int>> strung, Action<Mesh, Mesh> done, Action<Mesh, float[]> drops)
        {
            var near = new Net(); var afar = new Net(); var luck = new System.Random(14); float R(float a, float b) => a + (float)luck.NextDouble() * (b - a);
            int told = 0; var hangs = new List<(GreatTreeForm.Seat P, Vector3 At, float Size)>(); var there = new List<(Vector3 At, float Wide)>(); foreach (var l in lights) if (l.Kind == GreatTreeGarlands.Lantern || l.Kind == GreatTreeGarlands.Globe) Taken.Add((l.At + Vector3.down * (.175f * l.Size), (l.Kind == GreatTreeGarlands.Globe ? .055f : .06f) * l.Size));
            var all = new List<GreatTreeForm.Seat>(Places); all.AddRange(GreatTreeForm.Places(230, .90f, 1.6f, .29f)); yield return null; { var order = new List<(int, float, GreatTreeForm.Seat)>(); for (int k = 0; k < all.Count; k++) order.Add((k < Places.Count ? 0 : 1, GreatTreeLook.GreatHash(k * 5.3f + 1) * Mathf.Lerp(.45f, 1, (all[k].At.y - 3) / 5) /* (most where one stands beside them) */, all[k])); order.Sort((a, b) => a.Item1 != b.Item1 ? a.Item1 - b.Item1 : a.Item2.CompareTo(b.Item2)); for (int k = 0; k < all.Count; k++) all[k] = order[k].Item3; } foreach (var p in all)
            {
                if (hangs.Count >= Most) break; float high = p.At.y / GreatTreeForm.Tall, size = Mathf.Lerp(Below, Above, high) * Larger * R(.96f, 1.04f), clear = FromHoist(p.At); var at = p.At + p.Out * (clear < 1.1f ? .06f : .14f + .24f * size) + Vector3.down * .02f; size = Mathf.Min(size, (at.y - 2.02f) / 1.14f); /* (nobody's head touches one) */ if (size < .36f * Larger) continue;
                // With air round it: each is read against dark needles.
                var middle = at + Vector3.down * (size * .52f); bool room = true; foreach (var o in there) if ((o.At - middle).sqrMagnitude < Square((o.Wide + size) * .5f + Mathf.Lerp(.40f, .16f, high))) { room = false; break; } if (room) foreach (var o in Taken) if (Beside(o.At, middle) < Square(o.Wide + size * .5f + .03f)) { room = false; break; } if (!room) continue; there.Add((middle, size)); hangs.Add((p, at, size));
            }
            // Every kind as often as the others; then two of them change places wherever that brings like ones farther apart.
            var kinds = new int[hangs.Count]; for (int k = 0; k < kinds.Length; k++) kinds[k] = k % Kinds; float Crowd(int i, int kind, int but) { float sum = 0; for (int k = 0; k < kinds.Length; k++) if (k != i && k != but && kinds[k] == kind) { float d = (there[k].At - there[i].At).sqrMagnitude; sum += 1 / (d * d + .01f); } return sum; }
            for (int n = 0; n < 12000; n++) { int a = luck.Next(kinds.Length), b = luck.Next(kinds.Length); if (kinds[a] != kinds[b] && Crowd(a, kinds[b], b) + Crowd(b, kinds[a], a) < Crowd(a, kinds[a], b) + Crowd(b, kinds[b], a)) (kinds[a], kinds[b]) = (kinds[b], kinds[a]); if (n % 3000 == 2999) yield return null; }
            // The lowest nutcracker had a wire of the garlands right across his face: he hangs so much farther out that it passes behind him.
            {
                int low = -1; for (int k = 0; k < kinds.Length; k++) if (kinds[k] == 2 && (low < 0 || hangs[k].At.y - hangs[k].Size < hangs[low].At.y - hangs[low].Size)) low = k;
                if (low >= 0) { var (p, at, size) = hangs[low]; float mine = new Vector2(at.x, at.z).magnitude, need = 0; foreach (var l in lights) if (l.Kind < GreatTreeGarlands.Net && Beside(l.At, there[low].At) < Square(size * .55f)) need = Mathf.Max(need, new Vector2(l.At.x, l.At.z).magnitude + .17f * size - mine); need = Mathf.Min(need, .32f); hangs[low] = (p, at + p.Out * need, size); there[low] = (there[low].At + p.Out * need, there[low].Wide); }
            }
            for (int k = 0; k < kinds.Length; k++)
            {
                var (p, at, size) = hangs[k]; int best = kinds[k]; float high = p.At.y / GreatTreeForm.Tall; if (best >= 12) size *= 1.07f;
                var face = Quaternion.LookRotation(p.Out) * Quaternion.Euler(Mathf.Lerp(0, 15, high * 1.4f), R(-20, 20), R(-3, 3)); foreach (var s in new[] { near, afar }) { s.Hangs(p.At, p.Bough, p.T, 1); s.Cord(new[] { p.At, Vector3.Lerp(p.At, at, .55f) + Vector3.up * .015f, at + Vector3.down * (.012f * size) }, .0034f, 3, Bead); Make(s, best, at, face, size, s == near && at.y < 8.4f, told * 1.7f); } if (++told % 6 == 0) yield return null;
            }
            static float Square(float x) => x * x; /// How far two places are from one another as one sees them from outside (squared): nothing hangs right before a figure.
            static float Beside(Vector3 p, Vector3 q) => Square(Mathf.DeltaAngle(Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg, Mathf.Atan2(q.z, q.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad * (new Vector2(p.x, p.z).magnitude + new Vector2(q.x, q.z).magnitude) * .5f) + Square(p.y - q.y);
            Hung_ = told; Alike = 99; for (int a = 0; a < kinds.Length; a++) for (int b = 0; b < a; b++) if (kinds[a] == kinds[b]) Alike = Mathf.Min(Alike, (there[a].At - there[b].At).magnitude); Heights.Clear(); foreach (var o in there) Heights.Add(o.At.y); Ribbon(near, 1, there); yield return null; Ribbon(afar, 2, there); yield return null;
            // The chain: gold beads as fine as a thread, a pearl every foot, in long bows between the tiers of light. From twelve metres on nobody sees it.
            for (int i = 0; i < 6; i++)
            {
                float u = (i + .55f) / (GreatTreeGarlands.Tiers - 1f), y = Mathf.Lerp(2.55f, 15.05f, u * (1.10f - .10f * u)) + .12f, r = GreatTreeForm.Envelope(y); int n = Mathf.Max(5, Mathf.RoundToInt(Mathf.PI * 2 * r / 2.3f)); float shift = R(0, 6);
                // The whole ring first: where a figure hangs before it, it lies behind that figure, and it glides there and out again (never more than .14 m to a step of some .16).
                const int parts = 14; int whole = n * parts; var deep = new float[n]; for (int k = 0; k < n; k++) deep[k] = R(.24f, .42f); var ring = new Vector3[whole]; var way = new Vector3[whole]; var back = new float[whole];
                for (int m = 0; m < whole; m++)
                {
                    float t = m % parts / (float)parts, a = (m / (float)parts + shift) * Mathf.PI * 2 / n, yq = y - deep[m / parts] * 4 * t * (1 - t), out_ = GreatTreeForm.Envelope(yq) + .10f + .05f * Mathf.Sin(t * Mathf.PI); way[m] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); ring[m] = way[m] * out_ + Vector3.up * yq;
                    foreach (var o in there) if (Beside(o.At, ring[m]) < Square(o.Wide * .56f + .08f)) back[m] = Mathf.Max(back[m], Mathf.Min(.50f, out_ - new Vector2(o.At.x, o.At.z).magnitude + o.Wide * .56f + .04f));
                }
                for (int m = 1; m < whole * 2; m++) back[m % whole] = Mathf.Max(back[m % whole], back[(m - 1) % whole] - .14f); for (int m = whole * 2 - 2; m >= 0; m--) back[m % whole] = Mathf.Max(back[m % whole], back[(m + 1) % whole] - .14f);
                for (int k = 0; k < n; k++)
                {
                    var line = new Vector3[parts + 1]; for (int q = 0; q <= parts; q++) { int m = (k * parts + q) % whole; line[q] = ring[m] - way[m] * back[m]; }
                    if (line[parts / 2].y < 2.2f || FromHoist(line[parts / 2]) < 1.5f && y < 5) continue; var on = new int[parts + 1]; for (int q = 0; q <= parts; q++) on[q] = Next(line[q]); near.Cord(line, .0056f, 4, Chain, q => near.Hangs(line[q], on[q], .95f, 0)); float run = 0, from = .06f; for (int q = 1; q <= parts; q++) { float l = (line[q] - line[q - 1]).magnitude; while (from < run + l) { var at = Vector3.Lerp(line[q - 1], line[q], (from - run) / l); near.Hangs(at, on[q], .95f, 0); float big = (int)(from / .22f + .5f) % 3 == 0 ? .0145f : .0095f; near.Turned(at, Quaternion.identity, 4, Pearl, from, (0, big), (big * .87f, big * .5f), (big * .87f, -big * .5f), (0, -big)); from += .22f; } run += l; }
                }
                yield return null;
            }
            // Gold beads along the wires of the outer garlands: the cut drops hang on them.
            foreach (var wire in strung) { var on = new List<int>(); void Beads() { if (on.Count > 1) { var line = new Vector3[on.Count]; for (int q = 0; q < line.Length; q++) line[q] = lights[on[q]].At + Vector3.up * .006f; near.Cord(line, .0050f, 3, Chain, q => { var l = lights[on[q]]; near.Hangs(l.At, l.Bough, l.T, 0); }); } on.Clear(); } foreach (int k in wire) { if (k < lights.Count && lights[k].Kind == GreatTreeGarlands.Swag && lights[k].At.y < 7.5f) { if (on.Count > 0 && (lights[on[on.Count - 1]].At - lights[k].At).sqrMagnitude > .25f) Beads(); on.Add(k); } else Beads(); } Beads(); }
            yield return null;
            // The clear globes of the garlands were black mirrors at night: each of their lamps is in a large cut drop instead.
            for (int k = 0; k < lights.Count; k++) { var l = lights[k]; if (l.Kind != GreatTreeGarlands.Globe) continue; float big = 1.9f * l.Size; var top = l.At + Vector3.down * (.170f * l.Size - .030f * big); foreach (var s in new[] { near, afar }) { s.Hangs(l.At, l.Bough, l.T, 1, k); s.Cord(new[] { l.At, top }, .0028f * l.Size, 3, Bead); Cut(s, top, Quaternion.Euler(0, l.Seed * 360, 0), big, l.Seed); } }
            // Lanterns of stained glass where the garlands' lamps in glass hung: a square house for the lamp under a little roof.
            int nth = 0; for (int k = 0; k < lights.Count; k++) { var l = lights[k]; if (l.Kind != GreatTreeGarlands.Lantern) continue; near.Hangs(l.At, l.Bough, l.T, 1, k); if (nth++ % 3 == 1) { afar.Hangs(l.At, l.Bough, l.T, 1, k); /* (every third lamp is not in a house but in one large drop, so that the figures have air) */ foreach (var s in new[] { near, afar }) { float big = 1.6f * l.Size; s.Cord(new[] { l.At, l.At + Vector3.down * (.175f * l.Size - .030f * big) }, .0028f * l.Size, 3, Bead); Cut(s, l.At + Vector3.down * (.175f * l.Size - .030f * big), Quaternion.Euler(0, l.Seed * 360, 0), big, l.Seed); } continue; } Lantern(near, l.At, l.Size, k, true); afar.Hangs(l.At, l.Bough, l.T, 1, k); Lantern(afar, l.At, l.Size, k, false); if (k % 1500 == 1499) yield return null; }
            yield return null; var bounds = new Bounds(Vector3.up * (GreatTreeForm.Tall * .5f), new Vector3(15, 18, 15)); var m0 = near.Bake("Glass figures and garlands"); m0.bounds = bounds; yield return null; var m1 = afar.Bake("Glass figures and garlands far off"); m1.bounds = bounds; done(m0, m1); yield return null;
            // The drops, in their order round the tree, so that those before the eye are one stretch of the list (it is there one and a half times over).
            var row = new List<(float A, int K)>(); foreach (var wire in strung) foreach (int k in wire) { if (k >= lights.Count) continue; var l = lights[k]; /* (of the three strands twisted together the one that hangs on a wire) */ if (l.Kind == GreatTreeGarlands.Swag && l.At.y < 7.5f) row.Add((Mathf.Repeat(Mathf.Atan2(l.At.z, l.At.x) / (Mathf.PI * 2), 1), k)); } row.Sort((a, b) => a.A.CompareTo(b.A)); var cut = new Net(); var starts = new float[row.Count + 1]; for (int q = 0; q < row.Count; q++)
            {
                int k = row[q].K; var l = lights[k]; starts[q] = row[q].A; float s = 1.05f + .35f * l.Seed; cut.Hangs(l.At, l.Bough, l.T, 1, k, 1); Cut(cut, l.At, Quaternion.Euler(6 * (l.Seed - .5f), l.Seed * 360, 5 * (l.Seed - .4f)), s, l.Seed); if (q % 400 == 399) yield return null;
            }
            starts[row.Count] = row.Count > 0 ? cut.T.Count / row.Count : 0; int half = row.Count / 2 * (int)starts[row.Count]; cut.T.AddRange(cut.T.GetRange(0, half)); var m2 = cut.Bake("Cut drops"); m2.bounds = bounds; drops(m2, starts);
        }
        /// A drop of cut glass in its cap, `at` just under the cap: six facets above its waist, six below.
        static void Cut(Net s, Vector3 at, Quaternion turn, float big, float seed)
        {
            s.Turned(at + Vector3.up * (.012f * big), turn, 5, Bead, 0, (0, 0), (.0085f * big, -.013f * big)); int start = s.V.Count; for (int c = 0; c < 6; c++) { float a = c * Mathf.PI / 3; var o = turn * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); s.Add(at + o * (.0070f * big) + turn * Vector3.down * (.002f * big), o, turn * Vector3.up, 1, new Vector4(0, 0, Drop, seed)); } for (int c = 0; c < 6; c++) { float a = (c + .5f) * Mathf.PI / 3; var o = turn * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); s.Add(at + o * (.0195f * big) + turn * Vector3.down * (.022f * big), o, turn * Vector3.up, 1, new Vector4(0, .4f, Drop, seed)); } int tip = s.Add(at + turn * Vector3.down * (.066f * big), Vector3.down, turn * Vector3.right, 1, new Vector4(0, 1, Drop, seed));
            for (int c = 0; c < 6; c++) { int a = start + c, b = start + (c + 1) % 6, d = start + 6 + c, e = start + 6 + (c + 1) % 6; s.Face(a, b, d); s.Face(b, e, d); s.Face(d, e, tip); }
        }
        internal static int Hung_ { get; private set; } internal static readonly List<float> Heights = new(); /// How near the two nearest of one kind hang (metres).
        internal static float Alike { get; private set; }
        /// The bough next to a place, for all that winds round the tree.
        static (Vector3 At, int Bough)[] tips; static int Next(Vector3 at)
        {
            if (tips == null) { var l = new List<(Vector3, int)>(); foreach (var b in GreatTreeForm.Boughs) if (!b.Inner) l.Add((b.At(.95f), b.Number)); tips = l.ToArray(); } float best = float.MaxValue; int found = 0; foreach (var t in tips) { float dy = t.At.y - at.y; if (dy > 1.6f || dy < -1.6f) continue; float dx = t.At.x - at.x, dz = t.At.z - at.z, d = dx * dx + dy * dy + dz * dz; if (d < best) { best = d; found = t.Bough; } } return found;
        }

        /// A ribbon of velvet that goes once up the tree against the way of the garlands, laid loosely over the boughs: it sinks between them and turns in itself.
        static void Ribbon(Net s, int coarse, List<(Vector3 At, float Wide)> there)
        {
            const int parts = 720; const float turns = 3.15f, foot = 2.75f, top = 14.7f; float a = 2.2f, sum = 0; for (int k = 0; k < parts; k++) sum += 1 / (GreatTreeForm.Envelope(Mathf.Lerp(foot, top, (k + .5f) / parts)) + 1.1f); float lean = -turns * Mathf.PI * 2 / sum; var mid = new Vector3[parts + 1]; var out_ = new Vector3[parts + 1]; float run = 0; var along = new float[parts + 1];
            for (int k = 0; k <= parts; k++) { float y = Mathf.Lerp(foot, top, k / (float)parts), wave = Mathf.Sin(run * 3.7f) * .45f + Mathf.Sin(run * 1.61f + 1) * .55f, yy = y - .30f * (.5f + .5f * wave) * Mathf.Min(1, GreatTreeForm.Envelope(y) * .5f); out_[k] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var at = out_[k] * (GreatTreeForm.Envelope(yy) + .12f + .09f * Mathf.Cos(run * 2.6f)) + Vector3.up * yy; if (FromHoist(at) < 1.1f && yy < 13) at -= out_[k] * .22f * Mathf.Clamp01((1.1f - FromHoist(at)) * 3); foreach (var o in there) { float off = (o.At - at).magnitude, wide = o.Wide * .55f + .24f; if (off < wide) at -= out_[k] * (.42f * Mathf.SmoothStep(0, 1, (wide - off) / .30f)); } mid[k] = at; if (k > 0) run += (mid[k] - mid[k - 1]).magnitude; along[k] = run; a += lean / (GreatTreeForm.Envelope(y) + 1.1f); }
            float[] across = coarse == 1 ? new[] { -1f, -.80f, 0, .80f, 1f } : new[] { -1f, 0, 1f };
            foreach (int side in new[] { 1, -1 })
            {
                int start = s.V.Count, rows = 0; for (int k = 0; k <= parts; k += coarse)
                {
                    var way = (mid[Mathf.Min(parts, k + 1)] - mid[Mathf.Max(0, k - 1)]).normalized; float half = Mathf.Lerp(.090f, .044f, k / (float)parts) * Mathf.Min(1, Mathf.Lerp(.25f, 1, Mathf.Min(k, parts - k) / 5f)), turn = .62f * Mathf.Sin(along[k] * 2.7f) + .46f * Mathf.Sin(along[k] * 1.13f + 2) + .12f; { const float each = 3.3f; float m = Mathf.Floor(along[k] / each); turn += Mathf.PI * (m + Mathf.SmoothStep(0, 1, (along[k] - m * each - 1.5f) / .55f)); } /* (every three metres it is folded over) */ var n = (out_[k] - way * Vector3.Dot(out_[k], way)).normalized; var wide = Vector3.Cross(way, n).normalized; if (wide.y < 0) wide = -wide; var w = wide * Mathf.Cos(turn) - n * Mathf.Sin(turn); var face = Vector3.Cross(w, way).normalized; if (Vector3.Dot(face, n * Mathf.Cos(turn) + wide * Mathf.Sin(turn)) < 0) face = -face;
                    s.Hangs(mid[k], Next(mid[k]), .95f, 0);
                    for (int q = 0; q < across.Length; q++) { float x = across[q]; s.Add(mid[k] + w * (x * half) + face * (half * (.16f * (1 - x * x)) + side * .0015f), (face * side + w * (side * x * .30f)).normalized, way, 1, new Vector4(along[k], x, Velvet, 0)); } rows++;
                }
                // (Which way round a face is looked at from outside is asked of the first one.)
                int c = across.Length; for (int r = 0; r + 1 < rows; r++) for (int q = 0; q + 1 < c; q++) { int i = start + r * c + q; if (Vector3.Dot(Vector3.Cross(s.V[i + 1] - s.V[i], s.V[i + c] - s.V[i]), s.N[i]) > 0) { s.Face(i, i + 1, i + c); s.Face(i + 1, i + c + 1, i + c); } else { s.Face(i, i + c, i + 1); s.Face(i + 1, i + c, i + c + 1); } }
            }
        }
        /// Four panes in lead under a brass roof with snow on it; the lamp's light stands where it stood (GreatTreeLook.Hangs).
        static void Lantern(Net s, Vector3 at, float size, int k, bool fine)
        {
            var q = Quaternion.LookRotation(new Vector3(at.x, 0, at.z)) * Quaternion.Euler(0, 30 * (GreatTreeLook.GreatHash(k * 1.3f) - .5f), 0); const float small = .40f; var hook = at; at += Vector3.down * ((.175f - .1885f * small) * size); if (fine) s.Cord(new[] { hook, at }, .004f * size, 3, Bead); size *= small; Vector3 P(float x, float y, float z) => at + q * new Vector3(x * size, y * size, z * size); const float w = .078f, foot = .066f, top = -.105f, low = -.272f; int seed = k % 7;
            for (int side = 0; side < 4; side++)
            {
                float a = side * Mathf.PI / 2, c = Mathf.Cos(a), e = Mathf.Sin(a); Vector3 O(float x, float y, float z) => P(x * c + z * e, y, -x * e + z * c); s.Quad(O(foot, low, foot), O(w, top, w), O(-w, top, w), O(-foot, low, foot), Pane, seed + side); { int i = s.V.Count - 4; var u = new[] { new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1) }; for (int n = 0; n < 4; n++) s.U[i + n] = new Vector4(u[n].x, u[n].y, Pane, seed + side); }
                s.Quad(O(.100f, top - .002f, .100f), O(.020f, -.045f, .020f), O(-.020f, -.045f, .020f), O(-.100f, top - .002f, .100f), Iron, seed); s.Quad(O(.074f, low - .020f, .074f), O(.074f, low + .004f, .074f), O(-.074f, low + .004f, .074f), O(-.074f, low - .020f, .074f), Iron, seed); if (!fine) continue;
                s.Quad(O(.100f, top - .016f, .100f), O(.100f, top - .002f, .100f), O(-.100f, top - .002f, .100f), O(-.100f, top - .016f, .100f), Iron, seed); s.Cord(new[] { O(-foot, low, foot), O(-w, top, w) }, .0075f * size, 3, Iron);
            }
            s.Quad(P(-.074f, low - .020f, -.074f), P(.074f, low - .020f, -.074f), P(.074f, low - .020f, .074f), P(-.074f, low - .020f, .074f), Pane, seed + 5); if (!fine) return;
            s.Quad(P(-.100f, top - .016f, -.100f), P(.100f, top - .016f, -.100f), P(.100f, top - .016f, .100f), P(-.100f, top - .016f, .100f), Iron, seed); s.Turned(at, q, 5, Bead, 0, (.006f * size, .004f * size), (.013f * size, -.012f * size), (.010f * size, -.030f * size), (.026f * size, -.046f * size)); s.Turned(at + Vector3.up * ((low - .020f) * size), q, 5, Bead, 0, (.030f * size, 0), (.012f * size, -.014f * size), (.015f * size, -.024f * size), (0, -.040f * size));
        }
        /// The basket of glass, heaped with them.
        internal static Mesh Heap()
        {
            var s = new Net(); s.Stands(); var at = GreatTreeOrnaments.Basket(1); for (int k = 0; k < 13; k++) { float a = k * 2.4f, f = k == 0 ? 0 : .05f + .12f * Mathf.Sqrt(k / 13f); var tip = Quaternion.Euler(0, k * 77, 0) * Quaternion.Euler(-48 - 26 * GreatTreeLook.GreatHash(k * 7 + 1), 0, 24 * (GreatTreeLook.GreatHash(k * 3 + 5) - .5f)); int kind = k * 5 % Kinds; Make(s, kind, at + new Vector3(Mathf.Cos(a) * f, .335f + .03f * GreatTreeLook.GreatHash(k + 9), Mathf.Sin(a) * f) + tip * Vector3.up * (InHand * .5f), tip, InHand, true, k); } return s.Bake("The basket of glass");
        }
    }

    internal sealed partial class GreatTreeLook
    {
        Material toy; MeshFilter toysShape; Mesh toysNear, toysFar, dropsMesh, hungToysMesh; MeshRenderer dropsSeen; MeshFilter hungToys; float[] dropsRow; int dropsFrom = -1, dropsMany = -1; List<GreatTreeGarlands.Light> hangs; List<List<int>> strung;
        internal Material Toy => toy;
        /// Before anything else of the tree is made: with the figures at hand the plain balls and the onion lanterns stay away.
        void Toys()
        {
            GreatTreeToys.Here = false; if (!GreatTreeToys.On) return; var s = Shade("TreeToy"); if (!s) s = GreatTreeToys.Glass(); if (!s || !GreatTreeToys.Load()) { Debug.LogWarning("[Starlight Cabaret] The great tree has its plain balls only: " + (s ? "no moulds" : "the figures' shader is missing")); return; }
            toy = Own(new Material(s) { name = "Great tree glass figures" }); toy.SetTexture("_Picture", Sheet("toys.jpg", false)); toy.SetTexture("_Slopes", Sheet("toys-n.jpg", true)); toy.SetVector("_Globe", GreatTreeToys.Globe); GreatTreeToys.Here = true;
        }
        IEnumerator HangToys()
        {
            if (!toy) yield break; toy.SetTexture("_Levels", levels); toy.SetTexture("_Glow", glow); toy.SetTexture("_Boughs", boughs); var grow = GreatTreeToys.House(hangs, strung, (a, b) => { toysNear = Own(a); toysFar = Own(b); }, (m, row) => { dropsMesh = Own(m); dropsRow = row; }); while (grow.MoveNext()) yield return null;
            toysShape = Part("Glass figures", toysNear, toy, false).GetComponent<MeshFilter>(); dropsSeen = Part("Cut drops", dropsMesh, toy, false).GetComponent<MeshRenderer>(); Part("The basket of glass", Own(GreatTreeToys.Heap()), toy, true); Triangles += (int)(toysNear.GetIndexCount(0) / 3); hangs = null; strung = null;
            Debug.Log("[Starlight Cabaret] The great tree's glass: " + GreatTreeToys.Hung_ + " figures (like ones at least " + GreatTreeToys.Alike.ToString("F1") + " m apart), " + toysNear.GetIndexCount(0) / 3 + " triangles near, " + toysFar.GetIndexCount(0) / 3 + " far, " + (dropsRow.Length - 1) + " drops of " + dropsRow[dropsRow.Length - 1] / 3);
        }
        void HangToys(Newtonsoft.Json.Linq.JArray told)
        {
            if (!toy) return; if (hungToysMesh) Object.Destroy(hungToysMesh); hungToysMesh = GreatTreeToys.Hung(told); if (!hungToys) { if (!hungToysMesh) return; hungToys = Part("Guests' glass figures", null, toy, true).GetComponent<MeshFilter>(); } hungToys.sharedMesh = hungToysMesh; hungToys.gameObject.SetActive(hungToysMesh);
        }
        void DrawToys(float time, Vector4 wind, float far, Vector3 eye)
        {
            if (!toy || !toysShape) return; toy.SetFloat(Room, time); toy.SetVector(Wind, wind); toy.SetFloatArray(GustsId, Gusts); toy.SetVector(LampsId, solid.GetVector(LampsId)); toy.SetVector(FootId, Root.transform.position);
            var shape = far > (toysShape.sharedMesh == toysFar ? 6.4f : 7f) ? toysFar : toysNear; if (toysShape.sharedMesh != shape) toysShape.sharedMesh = shape;
            // Only the drops on the side one stands on: a stretch of the list, wide enough for whoever stands under the tree.
            bool seen = far < 9; if (dropsSeen.enabled != seen) dropsSeen.enabled = seen; int n = dropsRow.Length - 1; if (!seen || n < 8) return; var p = Root.transform.InverseTransformPoint(eye); float r = new Vector2(p.x, p.z).magnitude, turn = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2), 1), wide = r < 3.2f ? .25f : Mathf.Min(.25f, .25f * 3.4f / Mathf.Max(3.4f, r * .72f)); int per = (int)dropsRow[n]; int First(float a) { int lo = 0, hi = n; while (lo < hi) { int m = (lo + hi) / 2; if (dropsRow[m] < a) lo = m + 1; else hi = m; } return lo; }
            int from = First(Mathf.Repeat(turn - wide, 1)), to = First(Mathf.Repeat(turn + wide, 1)); if (to < from) to += n; from = from / 16 * 16; int many = Mathf.Min((to - from + 31) / 16 * 16, n + n / 2 - from); if (from == dropsFrom && many == dropsMany) return; dropsFrom = from; dropsMany = many; dropsMesh.SetSubMesh(0, new SubMeshDescriptor(from * per, many * per), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }
    }
}
