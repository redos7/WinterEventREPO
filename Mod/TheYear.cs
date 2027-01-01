using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The one year everything with a year on it shows: the great tree, the battery's digits in the sky, the glasses, a ball, the postcard, labels, names. The world tells it
    /// (Server/src/new_year.rs: from 1 December in Moscow the coming one; in a test run that of its greeting), so nowhere are there two different numbers.
    /// The models and sheets are made with 2027. Another year is laid over what of them is there already (Follow), a little in each frame: behind the loading
    /// picture as a rule, and unnoticed where a server runs over 1 December or somebody tests the New Year.
    internal static class TheYear
    {
        internal const int Modelled = 2027;
        internal static int Shown { get; private set; } = YearRule.Shown(null, 0, DateTime.UtcNow);
        internal static string Word => Shown.ToString();
        /// What a ball says: the word on that of a guest without a name is a year, and then it is this one.
        internal static string OnBall(string name) => YearRule.IsWord(name, Shown) ? Word : name;
        static readonly int Tree = Shader.PropertyToID("_TreeYear"); static JToken from; static float look; static int lit;

        /// Once a frame (NewYearNight). Without a world it stays what it was.
        internal static void Look(MonoBehaviour host, double left)
        {
            var world = NativeCabaretClient.Active ? NativeCabaretClient.World : null; var told = world?["new_year"] as JArray;
            if (world != null ? !ReferenceEquals(told, from) || Time.unscaledTime > look : from == null && Time.unscaledTime > look)
            {
                from = told; look = Time.unscaledTime + 1; int year = YearRule.Shown(told, left, DateTime.UtcNow);
                if (year != Shown) { Debug.Log("[Starlight Cabaret] The year that is shown: " + year + " instead of " + Shown); Shown = year; BaubleNames.Again(); }
            }
            // (The tree's digits are a number for its shader: they turn in this very frame.)
            if (lit != Shown) { lit = Shown; Shader.SetGlobalVector(Tree, new Vector4(Shown / 10 % 10 + 1, Shown % 10 + 1, 0, 0)); }
            if (!busy && Behind) { busy = true; host.StartCoroutine(Following()); }
        }

        // ---- what is made with a year on it
        /// One sheet of an atlas with one or more places for the year.
        sealed class Print
        {
            internal string Name; internal string[] Places; internal bool Linear, Whole; internal Func<Texture2D> Now; internal Func<byte[]> File; internal Texture2D On, Kept; internal int Has = Modelled;
            /// The sheet is there, and shows another year than it should. (One that was read anew shows 2027.)
            internal bool Behind { get { var t = Now(); if (!t) return false; if (t != On) { On = t; Has = Modelled; if (Kept) Object.Destroy(Kept); Kept = null; } return Has != Shown; } }
        }
        static Print Of(string name, string place, bool linear, bool fire = false) => new Print { Name = name, Places = new[] { place }, Linear = linear, Now = () => fire ? SaluteBody.Loaded(name) : ShowArt.Loaded(name) };
        static readonly Print[] prints =
        {
            Of("label.jpg", "fountain", false), Of("label-f.jpg", "fountain", true), Of("label-n.jpg", "fountain", true), Of("labels.jpg", "battery", false, true), Of("labels-f.jpg", "battery", true, true), Of("labels-n.jpg", "battery", true, true),
            // (Its height is no multiple of four, so it is not packed: it is read anew as a whole.)
            new Print { Name = "card-back.jpg", Places = new[] { "stamp", "postmark" }, Whole = true, Now = () => ShowArt.Loaded("card-back.jpg"), File = () => ShowArt.Bytes("card-back.jpg") },
        };
        sealed class Part { internal string Name; internal Mesh On; internal YearTubes.Shape Model; internal int Has = Modelled, Black; internal bool Behind { get { var m = ShowArt.Shaped(Name); if (!m) return false; if (m != On) { On = m; Model = null; Has = Modelled; } return Has != Shown; } } }
        static readonly Part[] glasses = new[] { "Glasses", "GlassesGas", "GlassesGlass", "GlassesAura", "GlassesGasFar", "GlassesAuraFar" }.Select(n => new Part { Name = n }).ToArray();
        /// The shop's and the bag's pictures of the things that bear the year.
        static readonly int[] pictured = { Goods.Fountain, Goods.Glasses, SaluteTime.Battery }; static readonly Dictionary<int, int> taken = new Dictionary<int, int>();
        internal static void Taken(int kind) => taken[kind] = Shown;
        static bool Stale(int kind) => Goods.Picture(kind) && (taken.TryGetValue(kind, out int y) ? y : Modelled) != Shown;
        /// Something that is there still shows another year (its pictures do not count).
        internal static bool Undressed { get { if (gaveUp) return false; foreach (var p in prints) if (p.Behind) return true; foreach (var p in glasses) if (p.Behind) return true; return false; } }
        static bool Behind { get { if (gaveUp) return false; if (Undressed) return true; foreach (int k in pictured) if (Stale(k)) return GoodsStage.Instance; return false; } }
        static bool busy, gaveUp; static YearPrints painter; static YearTubes bender;

        /// What could not be done is said once and left as it was; all the rest still turns.
        static IEnumerator Following()
        {
            float began = Time.realtimeSinceStartup; string slow = ""; var clock = new System.Diagnostics.Stopwatch(); int year = Shown;
            foreach (var (what, steps, failed) in Jobs())
                while (true)
                {
                    bool more; clock.Restart(); try { more = steps.MoveNext(); } catch (Exception e) { failed(); more = false; Failed++; Debug.LogError("[Starlight Cabaret] The year " + Shown + " cannot be put on " + what + ": " + e); }
                    // (After a step that one might feel, two frames in which nothing is done.)
                    double took = clock.Elapsed.TotalMilliseconds; if (took > 8) slow += (slow == "" ? "" : ", ") + what + " " + took.ToString("F0"); if (took > 3) { yield return null; yield return null; } if (!more) break; yield return steps.Current;
                }
            Debug.Log("[Starlight Cabaret] The year " + year + " is on everything after " + (Time.realtimeSinceStartup - began).ToString("F1") + " s" + (slow == "" ? "" : "; steps over 8 ms: " + slow)); busy = false;
        }
        internal static int Failed { get; private set; }
        static IEnumerable<(string, IEnumerator, Action)> Jobs()
        {
            if (painter == null) yield return ("anything", Reading(), () => gaveUp = true); if (gaveUp) yield break; yield return ("the sky", Sky(), () => { }); yield return ("the balls", Balls(), () => { });
            foreach (var p in prints) if (p.Behind) yield return (p.Name, Lay(p), () => p.Has = Shown); if (glasses.Any(p => p.Behind)) yield return ("the glasses", Bend(), () => { foreach (var p in glasses) p.Has = Shown; });
            // Then their pictures anew, one in a few frames.
            foreach (int kind in pictured) if (!Undressed && Stale(kind) && GoodsStage.Instance) yield return ("the picture of " + kind, Pictured(kind), () => Taken(kind));
        }
        static IEnumerator Reading()
        {
            string told = System.Text.Encoding.UTF8.GetString(ShowArt.Bytes("year.json")); var packed = ShowArt.Bytes("year-ink.bin"); var t = new Texture2D(2, 2, TextureFormat.RGB24, false); ImageConversion.LoadImage(t, ShowArt.Bytes("year.jpg"), false); int w = t.width, h = t.height, deep = t.format == TextureFormat.RGB24 ? 3 : 4; var raw = t.GetRawTextureData(); Object.Destroy(t); yield return null;
            var reading = Task.Run(() =>
            {
                // (Unity's rows begin at the bottom.)
                var pieces = new YearPrints.Pixels { Wide = w, Tall = h, Deep = deep, B = new byte[w * h * deep] }; for (int y = 0; y < h; y++) Buffer.BlockCopy(raw, (h - 1 - y) * w * deep, pieces.B, y * w * deep, w * deep);
                return (new YearPrints(told, pieces, YearPrints.Unpacked(packed)), new YearTubes(JObject.Parse(told)["glasses"]));
            });
            while (!reading.IsCompleted) yield return null; (painter, bender) = reading.Result;
        }
        /// The battery's digits, if its bursts are made already.
        static IEnumerator Sky() { foreach (int d in Digits().Distinct()) { SaluteArt.Write(d); yield return null; } }
        /// (Their names are written one a frame while some hang on the tree: here also for one that is only in a hand.)
        static IEnumerator Balls() { while (BaubleNames.Waiting) { BaubleNames.Tick(); yield return null; } }
        static IEnumerator Pictured(int kind) { for (int i = 0; i < 4; i++) yield return null; if (!GoodsStage.Instance) yield break; var taking = GoodsStage.Instance.Again(kind); while (taking.MoveNext()) yield return null; yield return null; BagBar.Again(kind); }
        internal static int[] Digits() => new[] { Shown / 1000 % 10, Shown / 100 % 10, Shown / 10 % 10, Shown % 10 };

        // ---- sheets
        static IEnumerator Lay(Print p)
        {
            var on = p.On; int year = Shown;
            if (p.Whole)
            {
                var made = year == Modelled ? null : Task.Run(() => p.Places.Select(k => painter.Made(k, p.Name, year)).ToArray()); while (made != null && !made.IsCompleted) yield return null; if (!on) yield break;
                var t2 = new Texture2D(2, 2, TextureFormat.RGB24, true, p.Linear); ImageConversion.LoadImage(t2, p.File(), false); yield return null; if (!on) { Object.Destroy(t2); yield break; }
                if (made != null) for (int k = 0; k < p.Places.Length; k++) { var at = painter.Places[p.Places[k]]; t2.SetPixels32(at.X, t2.height - at.Y - at.H, at.W, at.H, Turned(made.Result[k])); } t2.Apply(true, true); Graphics.CopyTexture(t2, on); Object.Destroy(t2); p.Has = year; yield return null; yield break;
            }
            // The place as it was printed is kept, block for block, and comes back for 2027.
            var place = painter.Places[p.Places[0]]; int half = on.width < 2048 ? 2 : 1, x = place.X / half, w = place.W / half, h = place.H / half, y = on.height - place.Y / half - h, levels = half == 2 ? 4 : 5;
            void Copy(Texture a, int ax, int ay, Texture b, int bx, int by) { for (int m = 0; m < levels; m++) Graphics.CopyTexture(a, 0, m, ax >> m, ay >> m, w >> m, h >> m, b, 0, m, bx >> m, by >> m); }
            if (!p.Kept) { p.Kept = new Texture2D(w, h, on.format, levels, p.Linear) { name = "Show year " + p.Name }; p.Kept.Apply(false, true); Copy(on, x, y, p.Kept, 0, 0); }
            if (year == Modelled) { Copy(p.Kept, 0, 0, on, x, y); p.Has = year; yield return null; yield break; }
            var work = Task.Run(() => Turned(painter.Made(p.Places[0], p.Name, year))); while (!work.IsCompleted) yield return null; if (!on) yield break;
            var t = new Texture2D(w, h, TextureFormat.RGB24, levels, p.Linear); t.SetPixels32(work.Result); t.Apply(true, false); if (on.format != TextureFormat.RGB24) t.Compress(true); t.Apply(false, true); Copy(t, 0, 0, on, x, y); Object.Destroy(t); p.Has = year; yield return null;
        }
        static Color32[] Turned(YearPrints.Pixels p) { var o = new Color32[p.Wide * p.Tall]; for (int y = 0; y < p.Tall; y++) for (int x = 0; x < p.Wide; x++) { int i = ((p.Tall - 1 - y) * p.Wide + x) * 3; o[y * p.Wide + x] = new Color32(p.B[i], p.B[i + 1], p.B[i + 2], 255); } return o; }

        // ---- the glasses: the meshes themselves are filled anew, so every pair in the house turns with them
        static IEnumerator Bend()
        {
            int year = Shown; var to = glasses.Where(p => p.Behind).ToArray();
            foreach (var p in to) if (p.Model == null) { p.Model = Shape(p.On); p.Black = Math.Max(0, Array.IndexOf(ShowArt.Finishes(p.Name), "black")); yield return null; }
            var bent = Task.Run(() => to.Select(p => Filled(year == Modelled ? p.Model : bender.Made(p.Name, p.Model, year, p.Black))).ToArray()); while (!bent.IsCompleted) yield return null;
            // (All of a pair in one frame, or for a moment the glass would be another digit than its gas.)
            for (int i = 0; i < to.Length; i++) { var m = to[i].On; if (!m) continue; var f = bent.Result[i]; m.Clear(); m.SetVertices(f.At); m.SetNormals(f.Nrm); m.SetUVs(0, f.Uv); m.SetColors(f.Col); m.subMeshCount = f.Tri.Length; for (int s = 0; s < f.Tri.Length; s++) m.SetIndices(f.Tri[s], MeshTopology.Triangles, s, false); if (to[i].Name == "Glasses") m.RecalculateTangents(); m.RecalculateBounds(); to[i].Has = year; } yield return null;
        }
        sealed class Mould { internal Vector3[] At, Nrm; internal Vector2[] Uv; internal Color32[] Col; internal int[][] Tri; }
        static Mould Filled(YearTubes.Shape s)
        {
            int n = s.Count; var m = new Mould { At = new Vector3[n], Nrm = new Vector3[n], Uv = new Vector2[n], Col = new Color32[n], Tri = s.Tri.Select(t => t.ToArray()).ToArray() };
            for (int i = 0; i < n; i++) { m.At[i] = new Vector3(s.At[i * 3], s.At[i * 3 + 1], s.At[i * 3 + 2]); m.Nrm[i] = new Vector3(s.Nrm[i * 3], s.Nrm[i * 3 + 1], s.Nrm[i * 3 + 2]); m.Uv[i] = new Vector2(s.Uv[i * 2], s.Uv[i * 2 + 1]); m.Col[i] = new Color32(s.Col[i * 4], s.Col[i * 4 + 1], s.Col[i * 4 + 2], s.Col[i * 4 + 3]); } return m;
        }
        static YearTubes.Shape Shape(Mesh m)
        {
            var o = new YearTubes.Shape(m.subMeshCount, m.vertexCount); foreach (var v in m.vertices) { o.At.Add(v.x); o.At.Add(v.y); o.At.Add(v.z); } foreach (var v in m.normals) { o.Nrm.Add(v.x); o.Nrm.Add(v.y); o.Nrm.Add(v.z); } foreach (var v in m.uv) { o.Uv.Add(v.x); o.Uv.Add(v.y); } foreach (var c in m.colors32) { o.Col.Add(c.r); o.Col.Add(c.g); o.Col.Add(c.b); o.Col.Add(c.a); }
            for (int s = 0; s < o.Tri.Length; s++) o.Tri[s].AddRange(m.GetIndices(s)); return o;
        }
    }
}
