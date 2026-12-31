using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // What the guiding star and a call look like (Authoring/GuideStar has the shaders). Nothing in here knows the world or the
    // server: the same code draws it in the game (EveningTrail, CallSignal) and in the studio it was made in. Whatever is meant
    // for one pair of eyes is drawn for one camera only, so no photo, no stage picture and no other lens ever shows it.
    // One draw for all in the air, one for all on the ground, one for the gleam, one a bell; one real lamp.
    internal static class GuideArt
    {
        /// Where a shader comes from: the game's bundle (CallSignal says so), the project's own in the studio.
        internal static Func<string, Shader> Shade = name => Shader.Find("StarlightCabaret/" + name);
        /// How a mesh gets into the picture of this one camera (the studio, which has no frames, does it in its own way).
        internal static Action<Mesh, Material, Camera> Put = (mesh, paint, cam) => Graphics.DrawMesh(mesh, Matrix4x4.identity, paint, 0, cam, 0, null, ShadowCastingMode.Off, false, null, LightProbeUsage.Off, null);
        internal static bool Ready => Shade("GuideAir") && Shade("GuideGround") && Shade("GuideGleam");
        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
        internal static Material Paint(string name)
        {
            if (paints.TryGetValue(name, out var m) && m) return m;
            var s = Shade(name); return s ? paints[name] = new Material(s) { name = "Guide • " + name, hideFlags = HideFlags.DontSave } : null;
        }
        // Chance of its own, so that nobody else's Random is moved.
        static uint dice = 2463534242;
        internal static float Next() { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; return (dice >> 8) / 16777216f; }
        internal static float Span(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        internal static Vector3 Any() { float y = Next() * 2 - 1, a = Next() * 6.2832f, r = Mathf.Sqrt(1 - y * y); return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }
    }

    /// Stars, what they shed, the beam over the friend: one mesh, one draw. Every bit of glitter lives here, not in the scene.
    internal sealed class GuideAir
    {
        internal const int Stars = 6, Flakes = 240;
        static readonly int StarId = Shader.PropertyToID("_Star"), StarBId = Shader.PropertyToID("_StarB"), FlakeId = Shader.PropertyToID("_Flake"), FlakeBId = Shader.PropertyToID("_FlakeB"), BeamId = Shader.PropertyToID("_Beam"), BeamBId = Shader.PropertyToID("_BeamB"), TimeId = Shader.PropertyToID("_T");
        readonly Vector4[] star = new Vector4[Stars], starB = new Vector4[Stars], flake = new Vector4[Flakes], flakeB = new Vector4[Flakes];
        struct Bit { internal Vector3 At, Go; internal float Age, Life, Size, Fall, Power; internal bool Spark; }
        readonly Bit[] bits = new Bit[Flakes]; int next, live; Vector4 beam, beamB; Mesh mesh; bool shining;
        internal int Live => live;

        /// `through`: how much of its glow walls let through; `reach`: how long its rays are (1 as it is).
        internal void Star(int slot, Vector3 at, float size, float power, float through, float turn, float reach = 1)
        {
            star[slot] = new Vector4(at.x, at.y, at.z, size); starB[slot] = new Vector4(power, through, turn, reach); if (power > .002f) shining = true;
        }
        /// A crystal or a spark, on its way from here; the oldest gives way.
        internal void Shed(Vector3 at, Vector3 go, float size, float life, float fall, bool spark, float power = 1)
        {
            bits[next] = new Bit { At = at, Go = go, Size = size, Life = life, Fall = fall, Spark = spark, Power = power }; next = (next + 1) % Flakes;
        }
        internal void Beam(Vector3 foot, float power, float height, float half, float through) { beam = new Vector4(foot.x, foot.y, foot.z, power); beamB = new Vector4(height, half, through, 0); if (power > .002f) shining = true; }
        /// Over two who have met: a little above their heads, nearer to the friend, so that it falls before one's eyes.
        internal static Vector3 Over(Vector3 self, Vector3 friend) => Vector3.Lerp(self, friend, .62f) + Vector3.up * 1.98f;
        /// A burst: sparks that fly and fall, and crystals that sink slowly over whoever stands there.
        internal void Burst(Vector3 at, int sparks, int crystals, float wide, float size = 1)
        {
            for (int i = 0; i < sparks; i++) { var d = GuideArt.Any(); d.y = d.y * .7f + .35f; Shed(at, d * (1.1f + 1.7f * GuideArt.Next()) * wide, .006f * size, .45f + .5f * GuideArt.Next(), 2.6f, true, 1); }
            for (int i = 0; i < crystals; i++) { var d = GuideArt.Any(); d.y *= .4f; Shed(at + d * .06f * wide, new Vector3(d.x * 1.5f, d.y + .5f, d.z * 1.5f) * (.45f + 1.25f * GuideArt.Next()) * wide, (.008f + .010f * GuideArt.Next()) * size, 2.2f + 1.7f * GuideArt.Next(), 1.15f + .7f * GuideArt.Next(), false, 1.3f); }
        }
        internal void Clear() { Array.Clear(bits, 0, Flakes); Array.Clear(starB, 0, Stars); beam = Vector4.zero; live = 0; shining = false; }

        /// Once a frame, after everybody has said where they shine: for this one camera, and only if there is anything.
        internal void Draw(Camera cam, float t, float dt)
        {
            live = 0;
            for (int i = 0; i < Flakes; i++)
            {
                ref var b = ref bits[i]; if (b.Life <= 0) { flakeB[i] = Vector4.zero; continue; }
                b.Age += dt; if (b.Age >= b.Life) { b.Life = 0; flakeB[i] = Vector4.zero; continue; }
                // Crystals are light: the air stops them, they drift; sparks fall as sparks do.
                b.Go *= Mathf.Exp(-dt * (b.Spark ? 1.1f : 2.4f)); b.Go.y -= b.Fall * dt; if (!b.Spark) { b.Go.x += .22f * Mathf.Sin(t * 1.9f + i) * dt; b.Go.z += .22f * Mathf.Cos(t * 1.6f + i * 2.1f) * dt; }
                b.At += b.Go * dt; float u = b.Age / b.Life, p = b.Power * Mathf.Min(1, u * 14) * (1 - u) * (b.Spark ? 1.2f : 1.5f); live++;
                flake[i] = new Vector4(b.At.x, b.At.y, b.At.z, b.Size); var s = b.Spark ? b.Go * .035f : Vector3.zero; flakeB[i] = new Vector4(s.x, s.y, s.z, p);
            }
            if (live == 0 && !shining) return; shining = false;
            var paint = GuideArt.Paint("GuideAir"); if (!paint || !cam) return; if (!mesh) mesh = Make();
            paint.SetFloat(TimeId, t); paint.SetVectorArray(StarId, star); paint.SetVectorArray(StarBId, starB); paint.SetVectorArray(FlakeId, flake); paint.SetVectorArray(FlakeBId, flakeB); paint.SetVector(BeamId, beam); paint.SetVector(BeamBId, beamB);
            GuideArt.Put(mesh, paint, cam);
            Array.Clear(starB, 0, Stars); beam = Vector4.zero;
        }
        static Mesh Make()
        {
            var at = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var what = new List<Vector4>(); var tri = new List<int>();
            void Quad(float kind, int i, float seed, float more, float from = -1) { int k = at.Count; for (int c = 0; c < 4; c++) { at.Add(Vector3.zero); nn.Add(Vector3.up); uv.Add(new Vector2((c & 1) * 2 - 1, (c >> 1) > 0 ? 1 : from)); what.Add(new Vector4(kind, i, seed, more)); } tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            // The shine first, the cut body over it. A star of Christmas: four long points round, a longer one up and down, small ones between.
            for (int i = 0; i < Stars; i++) Quad(1, i, i * .37f, 0);
            for (int i = 0; i < Stars; i++)
            {
                void Point(Vector3 way, float len, float wide)
                {
                    way.Normalize(); var a = Vector3.Cross(way, Mathf.Abs(way.y) > .9f ? Vector3.right : Vector3.up).normalized; var b = Vector3.Cross(way, a);
                    for (int k = 0; k < 4; k++) { var p = way * .14f + Quaternion.AngleAxis(k * 90, way) * (a + b) * wide * .7f; var q = way * .14f + Quaternion.AngleAxis(k * 90 + 90, way) * (a + b) * wide * .7f; var tip = way * len; var n = Vector3.Cross(q - p, tip - p).normalized; if (Vector3.Dot(n, p + q) < 0) n = -n; int v = at.Count; foreach (var x in new[] { p, q, tip }) { at.Add(x); nn.Add(n); uv.Add(Vector2.zero); what.Add(new Vector4(0, i, 0, 0)); } tri.AddRange(new[] { v, v + 1, v + 2 }); }
                }
                Point(Vector3.up, 1, .17f); Point(Vector3.down, 1.12f, .17f); foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }) Point(d, .78f, .17f);
                for (int k = 0; k < 8; k++) Point(new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1), .44f, .13f);
            }
            for (int i = 0; i < Flakes; i++) Quad(2, i, Fract(i * .61803f), Fract(i * .7549f));
            for (int i = 0; i < 12; i++) { int k = at.Count; for (int c = 0; c < 4; c++) { at.Add(Vector3.zero); nn.Add(Vector3.up); uv.Add(new Vector2((c & 1) * 2 - 1, (i + (c >> 1)) / 12f)); what.Add(new Vector4(3, 0, 0, 0)); } tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            var m = new Mesh { name = "Guide air", hideFlags = HideFlags.DontSave }; m.SetVertices(at); m.SetNormals(nn); m.SetUVs(0, uv); m.SetUVs(1, what); m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000); m.UploadMeshData(true); return m;
        }
        static float Fract(float x) => x - Mathf.Floor(x);
    }

    /// Everything that lies on the ground as light: one mesh of boxes, one draw (GuideGround.shader).
    internal sealed class GuideGround
    {
        internal const int Marks = 48, Pool = 44, Ring = 45, Wave = 46;
        static readonly int MarkId = Shader.PropertyToID("_Mark"), MarkBId = Shader.PropertyToID("_MarkB"), MarkCId = Shader.PropertyToID("_MarkC"), AtId = Shader.PropertyToID("_GuideAt"), TimeId = Shader.PropertyToID("_T");
        readonly Vector4[] a = new Vector4[Marks], b = new Vector4[Marks], c = new Vector4[Marks]; Vector4 star; bool any; Mesh mesh;
        internal void Step(int i, Vector3 at, Vector3 along, float length, float hard, float power, float kindled, float melted, float side) => Put(i, at, 0, along, length * .5f, hard, power, kindled, melted, side);
        internal void Glow(Vector3 at, float wide, float hard, float power, Vector3 from) { Put(Pool, at, 1, Vector3.forward, wide, hard, power, 0, 0, 0); star = new Vector4(from.x, from.y, from.z, power); }
        internal void Feet(Vector3 at, float wide, float hard, float power) => Put(Ring, at, 2, Vector3.forward, wide, hard, power, 0, 0, 0);
        internal void Run(Vector3 at, float front, float power) => Put(Wave, at, 3, Vector3.forward, 1, 0, power, 0, 0, front);
        void Put(int i, Vector3 at, float kind, Vector3 along, float half, float hard, float power, float u, float v, float w)
        {
            a[i] = new Vector4(at.x, at.y, at.z, kind); b[i] = new Vector4(along.x, along.z, half, hard); c[i] = new Vector4(power, u, v, w); if (power > .002f) any = true;
        }
        internal void Clear() { Array.Clear(c, 0, Marks); any = false; }
        /// The wave of a call to all: how far it has run and how bright it still is.
        internal const float WaveLasts = 3.4f;
        internal static float WaveAt(float run, out float power) { float u = Mathf.Clamp01(run / WaveLasts); power = GuideArt.Span(0, .06f, u) * Mathf.Pow(1 - u, .8f); return 46 * (1 - Mathf.Pow(1 - u, 1.7f)); }
        internal void Draw(Camera cam, float t)
        {
            if (!any) return; any = false; var paint = GuideArt.Paint("GuideGround"); if (!paint || !cam) return; if (!mesh) mesh = Make();
            paint.SetFloat(TimeId, t); paint.SetVectorArray(MarkId, a); paint.SetVectorArray(MarkBId, b); paint.SetVectorArray(MarkCId, c); paint.SetVector(AtId, star);
            GuideArt.Put(mesh, paint, cam); Array.Clear(c, 0, Marks);
        }
        static Mesh Make()
        {
            var at = new Vector3[Marks * 8]; var what = new Vector2[Marks * 8]; var tri = new int[Marks * 36]; int[] box = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            for (int i = 0; i < Marks; i++) { for (int k = 0; k < 8; k++) { at[i * 8 + k] = new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1); what[i * 8 + k] = new Vector2(i, 0); } for (int k = 0; k < 36; k++) tri[i * 36 + k] = i * 8 + box[k]; }
            var m = new Mesh { name = "Guide ground", hideFlags = HideFlags.DontSave, vertices = at, uv = what, triangles = tri }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000); m.UploadMeshData(true); return m;
        }
    }

    /// The shine at the edge of one's view, on the side somebody calls from.
    internal sealed class GuideGleam
    {
        internal const float Lasts = 4.2f; static readonly int GleamId = Shader.PropertyToID("_Gleam"), TimeId = Shader.PropertyToID("_T"); Mesh mesh; Vector2 at; bool placed;
        internal Vector4 Now { get; private set; }
        internal void Forget() { placed = false; Now = Vector4.zero; }
        /// Where on the edge that place is to be looked for. Behind: at the nearer side. It wanders there, it does not jump.
        internal static Vector2 Edge(Camera cam, Vector3 to, out float inside)
        {
            var d = cam.transform.InverseTransformPoint(to); float up = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), wide = up * cam.aspect; inside = 0;
            if (d.z > .1f) { var p = new Vector2(d.x / d.z / wide, d.y / d.z / up); float m = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)); inside = 1 - GuideArt.Span(.72f, 1.05f, m); if (m < 1) { if (Mathf.Abs(p.x) >= Mathf.Abs(p.y) * .6f) p.x = Mathf.Sign(p.x); else p.y = Mathf.Sign(p.y); return p; } }
            float around = Mathf.Atan2(d.x, d.z), high = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude); return new Vector2(around < 0 ? -1 : 1, Mathf.Clamp(high * 1.6f, -.55f, .6f) * (Mathf.Abs(around) > 2 ? .5f : 1));
        }
        internal void Draw(Camera cam, Vector3 to, float age, float beat, float t, float dt)
        {
            if (!cam || age < 0 || age > Lasts) { Forget(); return; } var paint = GuideArt.Paint("GuideGleam"); if (!paint) return;
            var want = Edge(cam, to, out float inside); if (!placed) { at = want; placed = true; } at = Vector2.Lerp(at, want, 1 - Mathf.Exp(-dt * 7)); float m = Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.y)); var e = m > .01f ? at / m : at;
            float power = GuideArt.Span(0, .45f, age) * (1 - GuideArt.Span(Lasts - 1.5f, Lasts, age)) * (.86f + .14f * Mathf.Sin(age * 3.1f)) * (1 - .8f * inside); Now = new Vector4(e.x, e.y, power, beat); if (power < .003f) return;
            if (!mesh) { mesh = new Mesh { name = "Guide gleam", hideFlags = HideFlags.DontSave, vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000); }
            paint.SetFloat(TimeId, t); paint.SetVector(GleamId, Now); GuideArt.Put(mesh, paint, cam);
        }
    }

    /// The hand bell: brass, a turned handle, a red ribbon; made here from its profile. Held by the handle, its mouth away from the hand (up).
    internal sealed class GuideBell
    {
        /// A ring: it comes up, is swung, goes down again. The blows are where the clapper meets the wall; the recording has them at the same moments (Authoring/GuideStar/sounds.py).
        internal const float Lasts = 1.9f, Rise = .30f, Until = 1.42f, Swings = 3.1f, Leaves = 1.05f;
        internal static readonly float[] Blows = { .38f, .54f, .70f, .86f, 1.02f, 1.18f, 1.36f };
        internal readonly GameObject Root; readonly Material paint; static Mesh shared; Vector3 last, sway, swayGo; bool started;
        static readonly int ClapId = Shader.PropertyToID("_Clap"), SwayId = Shader.PropertyToID("_Sway"), WarmId = Shader.PropertyToID("_Warm");
        internal GuideBell(Transform under)
        {
            Root = new GameObject("Call bell"); Root.transform.SetParent(under, false); Root.AddComponent<MeshFilter>().sharedMesh = Shape(); var s = GuideArt.Shade("GuideBell"); paint = new Material(s ? s : Shader.Find("Standard")) { name = "Call bell", hideFlags = HideFlags.DontSave };
            var r = Root.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off;
        }
        internal static float Up(float age) => GuideArt.Span(0, Rise, age) * (1 - GuideArt.Span(Until, Lasts - .1f, age));
        /// How far it is swung over at a moment, in degrees.
        internal static float Swing(float age) => 27 * Mathf.Sin((age - Blows[0]) * Mathf.PI * Swings * 2 + Mathf.PI * .5f) * GuideArt.Span(.18f, .42f, age) * (1 - GuideArt.Span(1.30f, 1.62f, age));
        /// How lately it was struck: 1 at the blow, dying away.
        internal static float Beat(float age) { float b = 0; foreach (float x in Blows) if (age >= x) b = Mathf.Exp(-(age - x) * 9); return b; }
        internal Vector3 Mouth => Root.transform.TransformPoint(0, .175f, 0);
        internal void Pose(Vector3 hand, Quaternion turn, float age, float scale, float dt)
        {
            var t = Root.transform; t.SetPositionAndRotation(hand, turn * Quaternion.Euler(0, 0, Swing(age))); t.localScale = Vector3.one * (scale * (age < 0 ? 1 : GuideArt.Span(0, .30f, Up(age))));
            var top = t.TransformPoint(0, .03f, 0); if (!started) { started = true; last = top; } var move = Vector3.ClampMagnitude(top - last, .06f); last = top; dt = Mathf.Max(dt, .001f); swayGo += (-move / dt * .9f - sway * 120 - swayGo * 9) * Mathf.Min(dt, .04f); sway = Vector3.ClampMagnitude(sway + swayGo * Mathf.Min(dt, .04f), .03f);
            paint.SetFloat(ClapId, -Mathf.Deg2Rad * .62f * Swing(age - .055f)); paint.SetVector(SwayId, t.InverseTransformVector(sway)); paint.SetFloat(WarmId, .15f + 1.5f * Beat(age));
        }
        internal void Drop() { if (Root) { Root.SetActive(false); if (Application.isPlaying) Object.Destroy(Root); else Object.DestroyImmediate(Root); } if (paint) { if (Application.isPlaying) Object.Destroy(paint); else Object.DestroyImmediate(paint); } }

        static Mesh Shape()
        {
            if (shared) return shared; var at = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var how = new List<Vector4>(); var tri = new List<int>();
            void Lathe(Vector2[] line, Color c, Vector4 h, int sides, bool clapper = false, Vector3 mid = default)
            {
                int k = at.Count, n = line.Length; for (int i = 0; i < n; i++) { var d = (line[Mathf.Min(i + 1, n - 1)] - line[Mathf.Max(i - 1, 0)]).normalized; for (int j = 0; j <= sides; j++) { float a = j * 2 * Mathf.PI / sides, x = Mathf.Cos(a), z = Mathf.Sin(a); at.Add(mid + new Vector3(line[i].x * x, line[i].y, line[i].x * z)); nn.Add(new Vector3(d.y * x, -d.x, d.y * z).normalized); uv.Add(new Vector2(j / (float)sides, i / (float)n)); col.Add(new Color(c.r, c.g, c.b, clapper ? 1 : 0)); how.Add(h); } }
                for (int i = 0; i < n - 1; i++) for (int j = 0; j < sides; j++) { int p = k + i * (sides + 1) + j, q = p + sides + 1; tri.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            }
            Vector2[] Curve(params float[] f) { var key = new Vector2[f.Length / 2]; for (int i = 0; i < key.Length; i++) key[i] = new Vector2(f[i * 2], f[i * 2 + 1]); var all = new List<Vector2>(); for (int i = 0; i < key.Length - 1; i++) { var a = key[Mathf.Max(i - 1, 0)]; var b = key[i]; var c = key[i + 1]; var d = key[Mathf.Min(i + 2, key.Length - 1)]; for (int s = 0; s < 4; s++) { float t = s / 4f; all.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t)); } } all.Add(key[key.Length - 1]); return all.ToArray(); }
            var brass = new Color(.93f, .66f, .27f); var wall = new Vector4(.90f, .78f, 1, 0); var wood = new Color(.33f, .145f, .068f);
            // Handle (the hand is at its middle, y 0), a brass ferrule, the bell's shoulder, waist and lip, its inside, the clapper.
            Lathe(Curve(.0005f, -.058f, .010f, -.056f, .0155f, -.046f, .013f, -.034f, .0105f, -.020f, .0125f, -.002f, .0140f, .014f, .0110f, .032f, .0085f, .044f, .0120f, .050f, .0120f, .055f), wood, new Vector4(0, .62f, 2, 0), 18);
            Lathe(Curve(.0125f, .053f, .0150f, .056f, .0135f, .061f, .0100f, .065f, .0125f, .069f, .0100f, .073f), brass, new Vector4(.92f, .84f, 0, 0), 20);
            Lathe(Curve(.0005f, .072f, .016f, .0725f, .0275f, .078f, .0335f, .088f, .0360f, .102f, .0378f, .118f, .0405f, .134f, .0455f, .150f, .0530f, .163f, .0590f, .171f, .0600f, .1745f, .0585f, .1765f), brass, wall, 44);
            Lathe(Curve(.0585f, .1765f, .0550f, .1735f, .0490f, .162f, .0420f, .149f, .0370f, .134f, .0345f, .118f, .0325f, .102f, .0295f, .089f, .0220f, .079f, .0005f, .0765f), brass * .8f, wall, 44);
            Lathe(Curve(.0022f, .078f, .0022f, .148f), new Color(.30f, .28f, .27f), new Vector4(.9f, .5f, 0, 0), 8, true); Lathe(Curve(.0005f, .143f, .0070f, .146f, .0100f, .153f, .0070f, .160f, .0005f, .163f), new Color(.45f, .40f, .36f), new Vector4(.95f, .65f, 0, 0), 14, true);
            // The ribbon: a band round the neck, two loops and two tails, of a silk that has two sides.
            var silk = new Color(.62f, .035f, .055f); Lathe(Curve(.0128f, .040f, .0148f, .044f, .0148f, .050f, .0125f, .054f), silk, new Vector4(0, .55f, 3, 0), 20);
            void Band(Func<float, Vector3> way, Func<float, float> width, Func<float, Vector3> across, Func<float, float> loose, int steps) { int k = at.Count; for (int i = 0; i <= steps; i++) { float u = i / (float)steps; var p = way(u); var d = (way(Mathf.Min(1, u + .02f)) - way(Mathf.Max(0, u - .02f))).normalized; var s = across(u).normalized; var n = Vector3.Cross(d, s).normalized; for (int j = 0; j < 2; j++) { at.Add(p + s * ((j * 2 - 1) * width(u) * .5f)); nn.Add(n); uv.Add(new Vector2(j, u)); col.Add(new Color(silk.r, silk.g, silk.b, 0)); how.Add(new Vector4(0, .55f, 3, loose(u))); } if (i < steps) tri.AddRange(new[] { k + i * 2, k + i * 2 + 2, k + i * 2 + 1, k + i * 2 + 1, k + i * 2 + 2, k + i * 2 + 3 }); } }
            foreach (float side in new[] { -1f, 1f })
            {
                Band(u => new Vector3(side * .030f * Mathf.Sin(u * Mathf.PI) * (1 + .15f * u), .047f + .017f * Mathf.Sin(u * 2 * Mathf.PI), -.0165f - .005f * Mathf.Sin(u * Mathf.PI)), u => .013f * (.65f + .35f * Mathf.Sin(u * Mathf.PI)), u => new Vector3(.12f * side, .25f, 1), u => .25f * Mathf.Sin(u * Mathf.PI), 14);
                Band(u => new Vector3(side * (.004f + .026f * u + .006f * Mathf.Sin(u * 5)), .046f - .072f * u, -.0170f - .010f * Mathf.Sin(u * 3.4f)), u => .012f + .003f * u, u => new Vector3(1, side * .35f, .25f * Mathf.Sin(u * 4)), u => u, 12);
            }
            shared = new Mesh { name = "Call bell", hideFlags = HideFlags.DontSave }; shared.SetVertices(at); shared.SetNormals(nn); shared.SetUVs(0, uv); shared.SetUVs(1, how); shared.SetColors(col); shared.SetTriangles(tri, 0); shared.RecalculateTangents(); var box = new Bounds(new Vector3(0, .06f, 0), new Vector3(.16f, .28f, .16f)); shared.bounds = box; return shared;
        }
    }
}
