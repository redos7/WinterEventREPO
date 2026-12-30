using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The coal face under the pick: where its surface is, the cracks that run from where one struck, the piece in the middle that
    // works loose and comes down, and the glint that asks for the next blow.
    internal sealed partial class Prison
    {
        /// The server knows glints, clean blows and where each went in.
        internal static bool Deep => NativeCabaretClient.Implements("mine2");
        int Tough => (int?)jail?["tough"] ?? 5;

        // ---- the surface, read from the pictures' own meshes
        sealed class Wall
        {
            internal bool New;
            const float Cell = .04f; const int Wide = 51, Tall = 63;
            readonly float[] depth = new float[Wide * Tall];
            internal Wall() { for (int i = 0; i < depth.Length; i++) depth[i] = .2f; }
            internal void Survey(Vector3[] at, int[] tris)
            {
                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 a = at[tris[t]], b = at[tris[t + 1]], c = at[tris[t + 2]];
                    float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                    if (Mathf.Abs(area) < 1e-7f) continue;
                    int x0 = Mathf.Max(0, Column(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(Wide - 1, Column(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1);
                    int y0 = Mathf.Max(0, Row(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(Tall - 1, Row(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1);
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        float px = (x - Wide / 2) * Cell, py = (y - Tall / 2) * Cell;
                        float u = ((b.x - px) * (c.y - py) - (c.x - px) * (b.y - py)) / area, v = ((c.x - px) * (a.y - py) - (a.x - px) * (c.y - py)) / area, w = 1 - u - v;
                        if (u < 0 || v < 0 || w < 0) continue;
                        float z = a.z * u + b.z * v + c.z * w;
                        if (z < depth[y * Wide + x]) depth[y * Wide + x] = z;
                    }
                }
            }
            static int Column(float x) => Mathf.FloorToInt(x / Cell) + Wide / 2;
            static int Row(float y) => Mathf.FloorToInt(y / Cell) + Tall / 2;
            /// How far the surface is from the middle of the place, along z (less is nearer to the digger).
            internal float At(float x, float y)
            {
                float a = Mathf.Clamp(x / Cell + Wide / 2, 0, Wide - 1.001f), b = Mathf.Clamp(y / Cell + Tall / 2, 0, Tall - 1.001f);
                int i = (int)a, j = (int)b; a -= i; b -= j;
                return Mathf.Lerp(Mathf.Lerp(depth[j * Wide + i], depth[j * Wide + i + 1], a), Mathf.Lerp(depth[(j + 1) * Wide + i], depth[(j + 1) * Wide + i + 1], a), b);
            }
            /// The nearest of the surface round a point: what is drawn there is not swallowed by a ridge beside it.
            internal float Over(float x, float y, float by) => Mathf.Min(At(x, y), Mathf.Min(Mathf.Min(At(x - by, y), At(x + by, y)), Mathf.Min(At(x, y - by), At(x, y + by))));
            internal Vector3 Out(float x, float y) => new Vector3((At(x + .06f, y) - At(x - .06f, y)) / .12f, (At(x, y + .06f) - At(x, y - .06f)) / .12f, -1).normalized;
        }
        // Four walls, one behind the other: coal, coal with crystals, ice, the golden heart. A place shows one of them at a time.
        const int Depths = 4;
        readonly Wall[,] surfaces = new Wall[Depths, 8];
        readonly int[] deep = new int[8];
        Wall Front(int face) => surfaces[deep[face], face] ?? surfaces[0, face];
        /// "Seam3.0" is today's coal, "Seam3.0.d2" the ice: which place, which piece of it, how deep; false for anything else.
        static bool Seam(string name, out int face, out int piece, out int depth)
        {
            face = piece = depth = 0;
            if (!name.StartsWith("Seam", StringComparison.Ordinal) || name.Length < 7 || !char.IsDigit(name[4])) return false;
            var said = name.Split('.'); face = name[4] - '0';
            piece = said[1] == "back" ? 3 : said[1] == "glow" ? 4 : said[1][0] - '0';
            if (said.Length > 2) depth = said[2][1] - '0';
            return piece >= 0 && piece < 5 && depth < Depths && face < 8;
        }
        void Survey(string name, Mesh shape)
        {
            if (!Seam(name, out int face, out int piece, out int depth) || piece > 2) return;
            // The new coal takes the place of today's, whichever came first.
            if (!name.Contains(".d") && surfaces[0, face]?.New == true) return;
            var wall = surfaces[depth, face]; if (wall == null || name.Contains(".d") && !wall.New) surfaces[depth, face] = wall = new Wall { New = name.Contains(".d") };
            wall.Survey(shape.vertices, shape.triangles);
        }
        readonly GameObject[,,] stones = new GameObject[Depths, 8, 5];
        void BuildSeams()
        {
            for (int i = 0; i < 8; i++) for (int k = 0; k < 5; k++) { seams[i, k] = new GameObject("Seam " + i + "." + k).transform; seams[i, k].SetParent(room, false); seams[i, k].localPosition = FaceAt(i); }
            Sort();
        }
        /// Every stone under the place it is of; called again when the deeper walls come.
        void Sort()
        {
            foreach (var pair in parts)
            {
                if (!Seam(pair.Key, out int face, out int piece, out int depth)) continue;
                bool made = pair.Key.Contains(".d");
                if (stones[depth, face, piece] == pair.Value.gameObject) continue;
                if (stones[depth, face, piece] && !made) { pair.Value.gameObject.SetActive(false); continue; }
                if (stones[depth, face, piece]) stones[depth, face, piece].SetActive(false);
                stones[depth, face, piece] = pair.Value.gameObject;
            }
            for (int i = 0; i < 8; i++)
            {
                for (int k = 0; k < 5; k++) for (int d = 0; d < Depths; d++) if (stones[d, i, k] && stones[d, i, k].transform.parent != seams[i, k]) { stones[d, i, k].transform.SetParent(seams[i, k], false); stones[d, i, k].transform.localPosition = Vector3.zero; }
                Deepen(i, deep[i]);
            }
        }
        /// A place shows the wall of a depth.
        void Deepen(int face, int depth)
        {
            if (!stones[depth, face, 0]) depth = 0;
            deep[face] = depth;
            for (int d = 0; d < Depths; d++) for (int k = 0; k < 5; k++) if (stones[d, face, k] && stones[d, face, k].activeSelf != (d == depth)) stones[d, face, k].SetActive(d == depth);
        }
        Vector3 FaceAt(int face) => V(plan["faces"][face]["at"]);
        /// Where a look from `from` meets the surface of a place, from the place's middle.
        Vector2 Struck(int face, Vector3 from, Vector3 way)
        {
            var at = FaceAt(face); float z = at.z - .1f; Vector3 p = at;
            for (int i = 0; i < 3; i++)
            {
                p = from + way * ((z - from.z) / Mathf.Max(.2f, way.z));
                z = at.z + Front(face).At(p.x - at.x, p.y - at.y);
            }
            return new Vector2(Mathf.Clamp(p.x - at.x, -.98f, .98f), Mathf.Clamp(p.y - at.y, -1.15f, 1.15f));
        }
        Vector3 OnWall(int face, Vector2 at, float off = .02f) => loose[face].Pose.MultiplyPoint3x4(new Vector3(at.x, at.y, Front(face).Over(at.x, at.y, .03f) - off));

        // ---- the piece in the middle: looser with every blow, then down
        sealed class Piece
        {
            internal float Part, Turn, Spin, Roll, RollSpin, Creak, Dribble, Broke = -99; internal bool Landed = true, Coming;
            internal Matrix4x4 Pose = Matrix4x4.identity;
            internal Vector3 Way; internal float Side, Low = 1, Hold;
        }
        readonly Piece[] loose = new Piece[8];
        // It lets go and is on the floor .42 s later, as its sound has it.
        const float Drops = .42f, Fills = .85f;
        static readonly Vector3 Foot = new Vector3(0, -.5f, .1f);
        /// Every frame for every place: what is seen of how loose it is.
        void Loosen(int i, float t, float dt)
        {
            var p = loose[i]; var at = FaceAt(i);
            float part = Mathf.Clamp01(dug[i] / (float)Tough);
            p.Part = Mathf.MoveTowards(p.Part, part, dt * 6);
            // A stiff spring that every blow sets off: the looser the piece, the further and longer it rocks.
            float stiff = Mathf.Lerp(3400, 900, p.Part), slow = Mathf.Lerp(26, 9, p.Part);
            for (int n = 0; n < 2; n++)
            {
                p.Spin += (-stiff * p.Turn - slow * p.Spin) * dt * .5f; p.Turn += p.Spin * dt * .5f;
                p.RollSpin += (-stiff * p.Roll - slow * p.RollSpin) * dt * .5f; p.Roll += p.RollSpin * dt * .5f;
            }
            p.Turn = Mathf.Clamp(p.Turn, -6, 6); p.Roll = Mathf.Clamp(p.Roll, -5, 5);
            float age = t - p.Broke, lean = 4.2f * p.Part * p.Part, hang = Mathf.Clamp01((p.Part - .72f) / .28f);
            lean += hang * (.35f * Mathf.Sin(t * 5.1f + i) + .2f * Mathf.Sin(t * 8.3f));
            var middle = seams[i, 0];
            if (age < Drops)
            {
                // It tips out over its foot and falls.
                float k = age / Drops, over = 34 * k * k + 10 * k;
                var turn = Quaternion.Euler(-over, p.Side * 14 * k, p.Side * 26 * k * k);
                middle.localPosition = at + Foot - turn * Foot + p.Way * age + Vector3.down * (4.9f * age * age * 1.05f * p.Low);
                middle.localScale = Vector3.one * Mathf.Lerp(1, p.Low < 1 ? .45f : .85f, k * k);
                middle.localRotation = turn; p.Landed = false;
            }
            else
            {
                if (!p.Landed) { p.Landed = true; middle.localScale = Vector3.one; if (p.Low == 1) Landed(i, at + p.Way * Drops + Vector3.down * .82f); }
                // What was behind it comes forward under the dust.
                float back = .34f * (1 - Mathf.SmoothStep(0, 1, (age - Drops - p.Hold) / Fills));
                if (p.Hold > 0) middle.localScale = age - Drops < p.Hold ? Vector3.zero : Vector3.one;
                var turn = Quaternion.Euler(-(lean + p.Turn), 0, p.Roll);
                middle.localRotation = turn;
                middle.localPosition = at + Foot - turn * Foot + new Vector3(0, 0, back - .035f * p.Part * p.Part);
            }
            p.Pose = age < Drops ? Matrix4x4.TRS(at, Quaternion.identity, Vector3.one) : Matrix4x4.TRS(middle.localPosition, middle.localRotation, Vector3.one);
            // What sits round it only shivers.
            var down = Slump(i, t, out float size);
            for (int k = 1; k < 3; k++) seams[i, k].localPosition = at + new Vector3(p.Roll * .0012f, p.Turn * .0010f, 0) / k + (k == 1 ? down : Vector3.zero);
            seams[i, 1].localScale = Vector3.one * size;
            // Crumbs run out of the cracks, more the looser it is.
            if (p.Part > .4f && cuts[i].Count > 0 && age > Drops)
            {
                p.Dribble += dt * (p.Part - .35f) * 7 * (1 + 3 * Mathf.Clamp01(1 - (t - cracked[i]) / .8f));
                while (p.Dribble > 1)
                {
                    p.Dribble -= 1;
                    var c = cuts[i][UnityEngine.Random.Range(0, cuts[i].Count)].At + UnityEngine.Random.insideUnitCircle * .12f;
                    chipDepth = deep[i]; Crumb(OnWall(i, c), UnityEngine.Random.Range(.006f, .016f)); chipDepth = 0;
                }
                if (p.Part > .55f && t > p.Creak) { p.Creak = t + UnityEngine.Random.Range(1.1f, 2.6f); Play("crumbs", OnWall(i, cuts[i][cuts[i].Count - 1].At), .22f + .2f * p.Part); }
            }
        }
        void Jar(int face, Vector2 at, float hard)
        {
            var p = loose[face];
            float k = hard * (.35f + 1.25f * p.Part);
            p.Spin += k * 46 * (UnityEngine.Random.value < .5f ? 1 : -.8f); p.RollSpin += k * 58 * Mathf.Clamp(-at.x / .4f, -1, 1) + k * UnityEngine.Random.Range(-14f, 14f);
            cracked[face] = Time.time;
        }
        void Comes(int face, bool golden, bool find = false, bool heard = true)
        {
            var p = loose[face]; var at = FaceAt(face); p.Coming = false;
            p.Broke = broke[face] = Time.time; p.Landed = false; p.Side = UnityEngine.Random.value < .5f ? -1 : 1; p.Way = new Vector3(p.Side * .25f, 0, -.75f); p.Low = 1; p.Hold = 0;
            // The cart is under it: it falls in there, and is only as big as what goes in.
            if (!golden && !find && Catches(face, out var into)) { p.Way = new Vector3((into.x - at.x) / Drops, 0, (into.z - at.z - .1f) / Drops); p.Low = .52f; }
            p.Turn = p.Spin = p.Roll = p.RollSpin = p.Part = 0; dug[face] = 0;
            cuts[face].Clear(); told[face] = null; Draw(face, 1);
            chipDepth = deep[face]; if (heard && !Play(Of("fall", face), at + Vector3.down * .5f, 1)) Play("break", at, .8f, .92f);
            Dust(at + Vector3.back * .1f, Vector3.back * .6f, 14, .40f, .5f, Powder, .34f, 2.2f); Chip(at + Vector3.back * .1f, Vector3.back, 9, .028f, 2f); chipDepth = 0;
            if (golden) { Play("bell", at, .8f, 1.5f); Spark(at + Vector3.back * .2f, Vector3.back, 40, 3, Gold, .02f); Flash(at + Vector3.back * .4f, Gold, 2.2f); }
        }
        /// The piece hits the ground: that is where its weight is felt.
        void Landed(int face, Vector3 at)
        {
            Shaken(at, .8f); Sway(at, .22f); KickNear(at, 2.4f, 6);
            Dust(at, Vector3.back * .8f + Vector3.up * .45f, 22, .55f, .6f, Powder, .36f, 2.8f);
            Dust(at + Vector3.down * .25f, Vector3.back * 1.5f, 8, .34f, .34f, null, .3f, 2.4f);
            chipDepth = deep[face];
            for (int i = 0; i < 26; i++) Crumb(at + new Vector3(UnityEngine.Random.Range(-.3f, .3f), UnityEngine.Random.Range(-.15f, .2f), UnityEngine.Random.Range(-.2f, .1f)), UnityEngine.Random.Range(.014f, .055f), new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), UnityEngine.Random.Range(.5f, 2.3f), UnityEngine.Random.Range(-2.6f, -.3f)));
            chipDepth = 0;
        }
        void Crumb(Vector3 at, float size, Vector3 way = default)
            => chips.Emit(new ParticleSystem.EmitParams { position = Middle + at, velocity = way + Scatter(.25f) + Vector3.back * .15f, startSize = size, startLifetime = UnityEngine.Random.Range(3f, 7f), startColor = Color.white, rotation3D = Scatter(180) }, 1);

        // ---- the cracks: each runs from where a blow went in
        struct Cut { internal Vector2 At; internal float From, Wide; }
        readonly List<Cut>[] cuts = new List<Cut>[8];
        readonly JToken[] told = new JToken[8];
        readonly Mesh[] cracking = new Mesh[8];
        readonly Transform[] cracks = new Transform[8];
        readonly float[] drawn = new float[8], sketched = new float[8];
        Material fissure;
        static readonly List<Vector3> points = new List<Vector3>(); static readonly List<Color> tints = new List<Color>(); static readonly List<Vector2> across = new List<Vector2>(); static readonly List<int> corners = new List<int>();
        const float Runs = .13f;
        void BuildDig()
        {
            fissure = new Material(Shader.Find("Sprites/Default")) { name = "Coal cracks", mainTexture = soft }; owned.Add(fissure);
            for (int i = 0; i < 8; i++)
            {
                loose[i] = new Piece(); cuts[i] = new List<Cut>();
                var node = new GameObject("Cracks " + i).transform; node.SetParent(room, false);
                cracking[i] = new Mesh { name = "Cracks " + i }; cracking[i].MarkDynamic(); owned.Add(cracking[i]);
                Show(node.gameObject, cracking[i], fissure); node.GetComponent<MeshRenderer>().receiveShadows = false;
                cracks[i] = node;
            }
            BuildGlint(); BuildEdge();
        }
        /// What the server tells of the cracks, with one's own blows it has not told of yet.
        void Cracking(int i, float t)
        {
            var list = jail["cuts"]?[i] as JArray;
            if (list != null && !ReferenceEquals(list, told[i]) && t - broke[i] > .3f && !loose[i].Coming)
            {
                told[i] = list;
                Vector2 Told(int k) => new Vector2((float)list[k][0], (float)list[k][1]) / 100;
                // One's own blow may not be in the list yet: only what has been missing for a while goes.
                for (int k = cuts[i].Count - 1; k >= 0; k--)
                {
                    bool known = t - cuts[i][k].From < 1.2f;
                    for (int n = 0; n < list.Count && !known; n++) known = (cuts[i][k].At - Told(n)).sqrMagnitude < .0004f;
                    if (!known) { cuts[i].RemoveAt(k); drawn[i] = t; }
                }
                for (int k = 0; k < list.Count; k++) Run(i, Told(k), t);
            }
            cracks[i].localPosition = seams[i, 0].localPosition; cracks[i].localRotation = seams[i, 0].localRotation;
            bool shown = t - broke[i] > Drops && cuts[i].Count > 0;
            if (cracks[i].gameObject.activeSelf != shown) cracks[i].gameObject.SetActive(shown);
            if (!shown) return;
            // Drawn anew every frame only while one is growing; its glow fades in a few steps, and then it rests.
            bool grows = false; foreach (var c in cuts[i]) grows |= t - c.From < Runs + .04f;
            bool fades = t - cracked[i] < .5f || drawn[i] > sketched[i];
            if (grows || fades && t - sketched[i] > .10f || cracked[i] + .5f > sketched[i] && t - cracked[i] >= .5f && sketched[i] > cracked[i]) { sketched[i] = t; Draw(i, t); }
        }
        /// A crack from here, unless one's own blow has drawn it already.
        void Run(int face, Vector2 at, float t, float wide = 1)
        {
            foreach (var c in cuts[face]) if ((c.At - at).sqrMagnitude < .0004f) return;
            if (cuts[face].Count < 12) cuts[face].Add(new Cut { At = at, From = t, Wide = wide });
            drawn[face] = t;
        }
        static float Dice(ref uint seed) { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xffffff) / 16777216f; }
        void Draw(int face, float t)
        {
            points.Clear(); tints.Clear(); across.Clear(); corners.Clear();
            bool bursts = t - burst[face] < .9f; float part = bursts ? 1.6f : Mathf.Clamp01(dug[face] / (float)Tough), hot = Mathf.Clamp01(1 - (t - cracked[face]) / .45f);
            var glow = Gleam(face, part, out float power);
            foreach (var c in cuts[face])
            {
                uint seed = (uint)(Mathf.RoundToInt(c.At.x * 100) * 7349 + Mathf.RoundToInt(c.At.y * 100) * 9151 + face * 131 + 99991) | 1;
                for (int k = 0; k < 4; k++) Dice(ref seed);
                float grown = Mathf.Clamp01((t - c.From) / Runs), way = Dice(ref seed) * Mathf.PI * 2; int arms = 3 + (int)(Dice(ref seed) * 2.99f);
                for (int a = 0; a < arms; a++)
                {
                    float turn = way + (a + (Dice(ref seed) - .5f) * .7f) * Mathf.PI * 2 / arms, far = (.17f + .24f * Dice(ref seed)) * (.75f + .75f * part);
                    Branch(face, c.At, turn, far * grown * c.Wide, far * c.Wide, (.014f + .013f * part) * c.Wide, ref seed, glow, power * (1 + .9f * hot), 0);
                }
            }
            var m = cracking[face];
            m.Clear(); m.SetVertices(points); m.SetColors(tints); m.SetUVs(0, across); m.SetTriangles(corners, 0, false); m.bounds = new Bounds(Vector3.zero, new Vector3(3, 4, 2));
        }
        void Branch(int face, Vector2 at, float way, float length, float whole, float wide, ref uint seed, Color glow, float power, int depth)
        {
            const float Step = .055f;
            int steps = Mathf.Max(2, Mathf.CeilToInt(whole / Step)); float gone = 0, kink = Dice(ref seed) < .5f ? 1 : -1;
            var was = at;
            for (int s = 0; s < steps; s++)
            {
                way += kink * (.25f + .75f * Dice(ref seed)); if (Dice(ref seed) < .8f) kink = -kink;
                bool forks = depth < 2 && s > 0 && Dice(ref seed) < .24f; float fork = Dice(ref seed), reach = Dice(ref seed);
                var now = was + new Vector2(Mathf.Cos(way), Mathf.Sin(way)) * Step;
                if (gone >= length || Mathf.Abs(now.x) > .97f || Mathf.Abs(now.y) > 1.15f) return;
                float k = Mathf.Min(1, (length - gone) / Step); now = Vector2.Lerp(was, now, k);
                float w0 = wide * (1 - .85f * gone / whole), w1 = wide * (1 - .85f * Mathf.Min(1, (gone + Step) / whole));
                Strip(face, was, now, w0 * 2.2f, w1 * 2.2f, .010f, new Color(.002f, .002f, .004f, .96f));
                Strip(face, was, now, w0 * .50f, w1 * .50f, .013f, new Color(glow.r, glow.g, glow.b, Mathf.Clamp01(power * (1 - .55f * gone / whole))));
                gone += Step;
                if (forks) Branch(face, now, way + (fork < .5f ? .9f : -.9f) + (fork - .5f) * .6f, (length - gone) * (.4f + .4f * reach), (whole - gone) * (.4f + .4f * reach), w1 * .75f, ref seed, glow, power * .8f, depth + 1);
                was = now;
            }
        }
        void Strip(int face, Vector2 a, Vector2 b, float w0, float w1, float off, Color tint)
        {
            var side = new Vector2(a.y - b.y, b.x - a.x).normalized; int at = points.Count; var wall = Front(face);
            void Put(Vector2 p, float v) { points.Add(new Vector3(p.x, p.y, wall.Over(p.x, p.y, .015f) - off)); tints.Add(tint); across.Add(new Vector2(.5f, v)); }
            Put(a - side * w0, .06f); Put(a + side * w0, .94f); Put(b + side * w1, .94f); Put(b - side * w1, .06f);
            corners.Add(at); corners.Add(at + 1); corners.Add(at + 2); corners.Add(at); corners.Add(at + 2); corners.Add(at + 3);
        }
        // ---- the glint: only one's own, a moment after the blow, somewhere else on the same place
        const float GlintReach = .17f, GlintComes = .20f, GlintStays = 5.6f;
        Transform star; SpriteLike starDrawn; Light starLight;
        int glintFace = -1, row; Vector2 glint; float glintFrom = -99, glintGone = -99;
        sealed class SpriteLike { internal Material Paint; internal MeshRenderer Drawn; }
        void BuildGlint()
        {
            const int N = 64;
            var picture = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Glint", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float a = (x - N / 2 + .5f) / (N / 2), b = (y - N / 2 + .5f) / (N / 2), r = Mathf.Sqrt(a * a + b * b);
                float rays = Mathf.Exp(-Mathf.Abs(a) * 26) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(b)), 2.2f) + Mathf.Exp(-Mathf.Abs(b) * 26) * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(a)), 2.2f);
                picture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(rays * .9f + 1.3f * Mathf.Exp(-r * r * 55) + .30f * Mathf.Exp(-r * r * 9) * Mathf.Clamp01(1 - r))));
            }
            picture.Apply(true, true); owned.Add(picture);
            starDrawn = Star("Glint", room, picture); star = starDrawn.Drawn.transform; starDrawn.Paint.renderQueue = 3200; // over the dust of the blow before
            tip = Star("Shine on the pick", room, picture);
            starLight = Shine("Glint light", room, Vector3.zero, new Color(1, .90f, .72f), 0, 1.0f);
        }
        SpriteLike Star(string name, Transform parent, Texture2D picture)
        {
            var paint = new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = picture }; owned.Add(paint);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(quad.GetComponent<Collider>());
            quad.name = name; quad.transform.SetParent(parent, false); quad.SetActive(false);
            var r = quad.GetComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return new SpriteLike { Paint = paint, Drawn = r };
        }
        /// Whether a blow there hits the glint; the row goes on or is over. Its place becomes the glint's.
        bool Glinted(int face, ref Vector2 at)
        {
            float age = Time.time - glintFrom;
            float reach = (TierOf(CabaretNetwork.Actor) > 0 ? 1.3f : 1) * GlintReach; bool there = Deep && face == glintFace && age > -.05f && age < GlintStays, hit = there && (at - glint).magnitude < reach;
            if (Charmed) hit = Rows(face, ref at, hit, there ? reach : 0); else if (hit) { at = glint; row++; } else row = 0;
            glintGone = Time.time; glintFace = -1;
            return hit;
        }
        void NextGlint(int face, Vector2 from, bool clean, bool lit)
        {
            if (!Deep) return;
            var (x, y) = PrisonRules.Glint(from.x, from.y, () => UnityEngine.Random.value);
            glint = new Vector2(x, y); glintFace = face; glintFrom = Time.time + GlintComes; if (Charmed) Twin(face, from, clean, lit);
        }
        void Glinting(float t, float dt)
        {
            float age = t - glintFrom, power = 0;
            if (glintFace >= 0 && age > GlintStays) { glintFace = -1; row = 0; streaks.Over(); }
            if (glintFace >= 0 && age > 0) power = Mathf.Clamp01(age / .10f) * Mathf.Clamp01((GlintStays - age) / .6f);
            bool shown = power > 0; if (star.gameObject.activeSelf != shown) star.gameObject.SetActive(shown);
            starLight.intensity = Mathf.MoveTowards(starLight.intensity, 1.1f * power, dt * 10);
            if (!shown) return;
            var eye = Camera.main; if (!eye) return;
            var at = OnWall(glintFace, glint, .05f);
            star.position = Middle + at; star.rotation = eye.transform.rotation * Quaternion.Euler(0, 0, 14 * Mathf.Sin(t * 1.3f));
            float pop = 1 + .9f * Mathf.Exp(-age * 9) , beat = 1 + .13f * Mathf.Sin(t * 7.3f) + .07f * Mathf.Sin(t * 12.7f);
            star.localScale = Vector3.one * (.31f * pop * beat);
            starDrawn.Paint.color = new Color(1, .95f, .82f, power * (.80f + .2f * beat));
            starLight.transform.localPosition = at + Vector3.back * .12f;
        }

        // ---- the pick: its edge warms with the glints in a row
        Material edge; SpriteLike tip;
        void BuildEdge()
        {
            edge = new Material(Shader.Find("Sprites/Default")) { name = "Hot edge", mainTexture = Texture2D.whiteTexture }; owned.Add(edge);
            heads[0] = Edge(props["Pick"].mesh);
        }
        Mesh Edge(Mesh whole)
        {
            var at = whole.vertices; var tris = whole.triangles;
            var keep = new List<int>(); for (int t = 0; t < tris.Length; t += 3) if (at[tris[t]].y > .24f && at[tris[t + 1]].y > .24f && at[tris[t + 2]].y > .24f) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
            // Corners that lie in one place go outwards together: pushed facet by facet the shell opens along every edge.
            var together = new Dictionary<Vector3Int, Vector3>(); Vector3Int Corner(Vector3 v) => Vector3Int.RoundToInt(v * 5000);
            var facets = whole.normals; for (int i = 0; i < at.Length; i++) { var k = Corner(at[i]); together[k] = (together.TryGetValue(k, out var sum) ? sum : Vector3.zero) + facets[i]; }
            var tint = new Color[at.Length]; var uv = new Vector2[at.Length]; var fat = new Vector3[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                float out_ = Mathf.Abs(at[i].z) / .335f;
                tint[i] = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (out_ - .25f) / .75f)); uv[i] = new Vector2(.5f, .5f); fat[i] = at[i] + together[Corner(at[i])].normalized * .0032f;
            }
            var head = new Mesh { name = "Edge of the pick", vertices = fat, colors = tint, uv = uv, triangles = keep.ToArray() }; head.RecalculateBounds(); owned.Add(head);
            return head;
        }
        static readonly int Tinted = Shader.PropertyToID("_Color");
        MaterialPropertyBlock heats;
        void HeatEdge(Swinger s, float dt, bool charged)
        {
            float wanted = charged ? 1 : Time.time - s.RowAt < 2.6f ? Mathf.Clamp01(s.Row / 7f) : 0; s.White = Mathf.MoveTowards(s.White, charged ? 1 : 0, dt * 3);
            s.Heat = Mathf.MoveTowards(s.Heat, wanted, dt * (wanted > s.Heat ? 2.4f : .7f));
            if (!s.Edge)
            {
                var go = new GameObject("Edge"); go.transform.SetParent(s.Pick, false); s.Edge = Show(go, heads[s.Tier] ??= Edge(s.Pick.GetComponent<MeshFilter>().sharedMesh), edge); s.Edge.receiveShadows = false;
            }
            bool shown = s.Heat > .02f; if (s.Edge.enabled != shown) s.Edge.enabled = shown;
            if (!shown) return;
            heats ??= new MaterialPropertyBlock();
            float h = s.Heat * (.92f + .08f * Mathf.Sin(Time.time * 9));
            heats.SetColor(Tinted, Color.Lerp(new Color(1, .16f + .62f * h * h, .03f + .34f * h * h * h, .25f + .7f * h), new Color(3.4f, 2.7f, 1.75f, .94f), s.White)); s.Edge.SetPropertyBlock(heats);
        }
    }
}
