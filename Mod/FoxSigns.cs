using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// What goes with her: the thing between her teeth, flying snow, breath in the cold, the places where she dug, her den.
    internal sealed class FoxSigns
    {
        readonly Transform parent; readonly FoxCoat coat; readonly Func<float, float, float> ground; readonly List<Object> owned; readonly ParticleSystem powder, breath; readonly Mesh mound, hollow, twig; readonly Material snow, dark, bark, bush;
        readonly Dictionary<int, Transform> mounds = new Dictionary<int, Transform>(); readonly Dictionary<int, int> whose = new Dictionary<int, int>(); readonly Dictionary<int, GameObject> held = new Dictionary<int, GameObject>(); GameObject inMouth, den; int carried; long plan; float beat, puff; JToken cachesFrom; bool first = true;
        internal ParticleSystem Powder => powder; internal ParticleSystem Breath => breath;
        ParticleSystem.EmitParams e; readonly System.Random dice = new System.Random(7); float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        internal FoxSigns(Transform parent, FoxCoat coat, Func<float, float, float> ground, List<Object> owned)
        {
            this.parent = parent; this.coat = coat; this.ground = ground; this.owned = owned; var lit = WardrobeModels.LitShader();
            Material Solid(string name, Color c, float smooth, float glow) { var m = new Material(lit) { name = name }; owned.Add(m); foreach (var k in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(k)) m.SetColor(k, c); foreach (var k in new[] { "_Glossiness", "_Smoothness" }) if (m.HasProperty(k)) m.SetFloat(k, smooth); if (glow > 0 && m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", c * glow); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; } return m; }
            snow = Solid("Fox snow", new Color(.70f, .76f, .86f), .18f, NightLevels.Glow); dark = Solid("Fox den", new Color(.020f, .022f, .030f), 0, 0); bark = Solid("Fox twigs", new Color(.17f, .115f, .08f), .08f, NightLevels.Glow); bush = Solid("Fox keepsake", new Color(.62f, .12f, .10f), .35f, NightLevels.Glow);
            mound = Heap("Fox mound", .21f, .075f, 5, 0); hollow = Heap("Fox bank", .62f, .30f, 11, .42f); twig = GoodsArt.Lathe(new[] { new Vector2(0, 0), new Vector2(.012f, 0), new Vector2(.009f, .5f), new Vector2(0, 1) }, 6); owned.Add(twig);
            var dot = Soft(); powder = Particles("Fox powder", dot, 700, .95f, 0, new Color(.90f, .94f, 1, .92f)); breath = Particles("Fox breath", dot, 60, -.02f, .55f, new Color(.80f, .86f, .95f, .16f));
        }
        Texture2D Soft() { var t = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Fox dot", wrapMode = TextureWrapMode.Clamp }; owned.Add(t); var c = new Color32[1024]; for (int j = 0; j < 32; j++) for (int i = 0; i < 32; i++) { float x = (i - 15.5f) / 15.5f, y = (j - 15.5f) / 15.5f, a = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)); c[j * 32 + i] = new Color32(255, 255, 255, (byte)(255 * a * a * (3 - 2 * a))); } t.SetPixels32(c); t.Apply(true, true); return t; }
        ParticleSystem Particles(string name, Texture2D dot, int most, float gravity, float grow, Color colour)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); var p = go.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var m = p.main; m.playOnAwake = false; m.loop = false; m.maxParticles = most; m.gravityModifier = gravity; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startColor = colour; m.useUnscaledTime = true; var em = p.emission; em.enabled = false; var sh = p.shape; sh.enabled = false;
            var fade = p.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(grow > 0 ? 0 : 1, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) }); fade.color = g; if (grow > 0) { var s = p.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .35f, 1, 1)); }
            var slow = p.limitVelocityOverLifetime; slow.enabled = true; slow.dampen = grow > 0 ? .06f : .035f; slow.limit = .4f; var mat = new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = dot, renderQueue = 3050 }; owned.Add(mat); var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; p.Play(); return p;
        }
        /// A little hill of snow; with a mouth in it when it is her den.
        Mesh Heap(string name, float r, float h, int seed, float mouth)
        {
            const int n = 26, k = 9; var v = new List<Vector3> { new Vector3(0, h, 0) }; var t = new List<int>(); for (int j = 1; j <= k; j++) for (int i = 0; i < n; i++) { float a = i * 6.2831853f / n, q = j / (float)k, w = 1 + .10f * Mathf.Sin(a * 3 + seed) + .06f * Mathf.Sin(a * 5 + seed * 2), y = h * Mathf.Pow(Mathf.Cos(q * 1.5708f), 1.35f) * (1 + .12f * Mathf.Sin(a * 4 + q * 7 + seed)); var p = new Vector3(Mathf.Cos(a) * r * q * w, y - (j == k ? .03f : 0), Mathf.Sin(a) * r * q * w); if (mouth > 0) { float d = Mathf.Exp(-(p.x * p.x + (p.z - r * .60f) * (p.z - r * .60f)) / (.05f)); p.y *= 1 - .9f * d; } v.Add(p); }
            for (int i = 0; i < n; i++) t.AddRange(new[] { 0, 1 + (i + 1) % n, 1 + i }); for (int j = 0; j < k - 1; j++) for (int i = 0; i < n; i++) { int a = 1 + j * n + i, b = 1 + j * n + (i + 1) % n, c = a + n, d = b + n; t.AddRange(new[] { a, b, c, b, d, c }); }
            var m = new Mesh { name = name, vertices = v.ToArray(), triangles = t.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); owned.Add(m); return m;
        }
        static Transform Put(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion turn, Vector3 size) { var go = new GameObject(name); var t = go.transform; t.SetParent(parent, false); t.localPosition = at; t.localRotation = turn; t.localScale = size; go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat; return t; }

        // ---- where she has buried something, and where she lives
        internal void Caches(JArray list, JToken home)
        {
            if (!den && home is JArray d) Den(new Vector2((float)d[0] / 100, (float)d[1] / 100)); if (ReferenceEquals(list, cachesFrom)) return; cachesFrom = list; var live = new HashSet<int>();
            if (list != null) foreach (var c in list)
            {
                int id = (int)c[0]; live.Add(id); whose[id] = (int)c[3]; if (mounds.ContainsKey(id)) continue; float x = (float)c[1] / 100, z = (float)c[2] / 100; var m = Put(parent, "Fox cache", mound, snow, new Vector3(x, ground(x, z), z), Quaternion.Euler(0, id * 47 % 360, 0), Vector3.one * .02f); mounds[id] = m;
            }
            foreach (var id in new List<int>(mounds.Keys)) if (!live.Contains(id)) { var m = mounds[id]; if (!first) Burst(parent.TransformPoint(m.localPosition), 34, 1.1f, 1.9f, .013f); Object.Destroy(m.gameObject); mounds.Remove(id); whose.Remove(id); }
            first = false;
        }
        internal void Dug(int id) { if (mounds.TryGetValue(id, out var m)) Burst(parent.TransformPoint(m.localPosition), 16, .8f, 1.4f, .011f); }
        /// A place where she has dug, before the one who looks.
        internal bool Under(Transform eye, out int id, out int owner)
        {
            id = owner = 0; float best = .84f; foreach (var kv in mounds) { var to = parent.TransformPoint(kv.Value.localPosition) - eye.position; float far = to.magnitude; if (far > 2.4f) continue; float look = Vector3.Dot(eye.forward, to / far); if (look > best) { best = look; id = kv.Key; owner = whose[kv.Key]; } } return id != 0;
        }
        void Den(Vector2 at)
        {
            // Beside the roots: a bank with a dark mouth, and before it what she has carried home over the years.
            den = new GameObject("Fox den"); den.transform.SetParent(parent, false); den.transform.localPosition = new Vector3(at.x + .52f, ground(at.x + .52f, at.y + .42f) - .01f, at.y + .42f); den.transform.localRotation = Quaternion.Euler(0, 232, 0); Put(den.transform, "Bank", hollow, snow, Vector3.zero, Quaternion.identity, Vector3.one); Put(den.transform, "Mouth", mound, dark, new Vector3(0, -.012f, .36f), Quaternion.identity, new Vector3(.78f, 1.5f, .72f));
            for (int i = 0; i < 7; i++) { float a = -70 + i * 23; Put(den.transform, "Root", twig, bark, new Vector3(Mathf.Sin(a * .5f * Mathf.Deg2Rad) * .30f, .02f + .02f * (i % 3), .42f - .03f * (i % 2)), Quaternion.Euler(12 + 5 * (i % 3), a * .6f, -a * .9f), new Vector3(1, .34f + .07f * (i % 3), 1)); }
            var ball = GoodsArt.Ball(.028f); var ring = GoodsArt.Ring(.022f, .006f); owned.Add(ball); owned.Add(ring); Put(den.transform, "Lost bauble", ball, bush, new Vector3(.27f, .026f, .50f), Quaternion.identity, Vector3.one); Put(den.transform, "Ring of bread", ring, Tint(new Color(.66f, .40f, .16f)), new Vector3(-.24f, .012f, .55f), Quaternion.Euler(4, 20, 3), Vector3.one * 1.2f); Put(den.transform, "Old bell", ball, Tint(new Color(.72f, .50f, .16f)), new Vector3(-.12f, .018f, .62f), Quaternion.identity, Vector3.one * .62f); Put(den.transform, "Mitten", ball, Tint(new Color(.16f, .30f, .20f)), new Vector3(.10f, .014f, .60f), Quaternion.Euler(0, 40, 0), new Vector3(1.3f, .45f, 2.1f));
        }
        readonly Dictionary<Color, Material> tints = new Dictionary<Color, Material>();
        Material Tint(Color c) { if (tints.TryGetValue(c, out var m)) return m; m = new Material(bush) { name = "Fox find" }; owned.Add(m); foreach (var k in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(k)) m.SetColor(k, c); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * NightLevels.Glow); return tints[c] = m; }

        // ---- between her teeth
        GameObject Held(int kind)
        {
            if (held.TryGetValue(kind, out var g) && g) return g; g = new GameObject("Carried " + kind); g.transform.SetParent(coat.Bone("Head"), false); g.transform.localPosition = new Vector3(0, -.062f, .172f); Mesh Ball(float r, float f = 1) { var m = GoodsArt.Ball(r, f); owned.Add(m); return m; } Mesh Ring(float r, float t) { var m = GoodsArt.Ring(r, t); owned.Add(m); return m; }
            void Add(Mesh m, Color c, Vector3 at, Quaternion q, Vector3 s) => Put(g.transform, "Part", m, Tint(c), at, q, s); var I = Quaternion.identity; var one = Vector3.one;
            switch (kind)
            {
                case 20: Add(Ball(.030f, .9f), new Color(.86f, .24f, .02f), Vector3.zero, I, one); Add(Ball(.006f), new Color(.10f, .24f, .06f), new Vector3(0, .027f, 0), I, one); break;
                case 21: Add(Ball(.026f, .62f), new Color(.74f, .46f, .16f), Vector3.zero, Quaternion.Euler(0, 0, 14), new Vector3(1.25f, 1, .8f)); break;
                case 22: Add(Ball(.026f), new Color(.72f, .05f, .03f), new Vector3(.055f, 0, 0), I, new Vector3(1, 1, .45f)); Add(GoodsArt.Lathe(new[] { new Vector2(.003f, 0), new Vector2(.003f, .13f) }, 6), new Color(.78f, .66f, .46f), new Vector3(.03f, 0, 0), Quaternion.Euler(0, 0, 90), one); break;
                case 23: for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad; Add(Ring(.016f, .0055f), new Color(.66f, .40f, .16f), new Vector3(Mathf.Cos(a) * .036f, -.034f + Mathf.Sin(a) * .036f, 0), Quaternion.Euler(80 + i * 13, i * 60, i * 31), one); } break;
                case 24: Add(Ball(.015f, .85f), new Color(.20f, .07f, .02f), Vector3.zero, I, one); break;
                case 28: Add(GoodsArt.Lathe(new[] { new Vector2(0, 0), new Vector2(.05f, 0), new Vector2(.05f, .002f), new Vector2(0, .002f) }, 4), new Color(.80f, .76f, .66f), new Vector3(0, 0, .03f), Quaternion.Euler(8, 45, 0), new Vector3(1.2f, 1, 1.2f)); break;
                case 200: Add(Ball(.017f, .8f), new Color(.30f, .24f, .20f), Vector3.zero, I, new Vector3(1.6f, 1, 1)); Add(Ball(.007f), new Color(.52f, .30f, .28f), new Vector3(.030f, .004f, 0), I, one); Add(GoodsArt.Lathe(new[] { new Vector2(.0022f, 0), new Vector2(.0008f, .07f) }, 5), new Color(.42f, .26f, .24f), new Vector3(-.024f, 0, 0), Quaternion.Euler(0, 0, 118), one); break;
                case 201: Add(Ball(.034f), new Color(.70f, .10f, .13f), Vector3.zero, I, one); for (int i = 0; i < 3; i++) Add(Ring(.034f, .0028f), new Color(.80f, .22f, .22f), Vector3.zero, Quaternion.Euler(40 * i, 55 * i, 0), one); break;
                case 202: Add(Ring(.017f, .004f), new Color(.80f, .56f, .18f), Vector3.zero, Quaternion.Euler(75, 0, 12), one); Add(Ball(.016f, .18f), new Color(.80f, .56f, .18f), Vector3.zero, Quaternion.Euler(75, 0, 12), one); break;
                default: Add(Ball(.016f, .7f), new Color(.60f, .38f, .18f), Vector3.zero, I, new Vector3(1.3f, 1, 1)); break;
            }
            g.SetActive(false); return held[kind] = g;
        }

        // ---- flying snow, breath
        void Burst(Vector3 world, int n, float out_, float up, float size)
        {
            for (int i = 0; i < n; i++) { float a = R(0, 6.28f), s = out_ * Mathf.Sqrt(R(0, 1)); e.position = world + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(0, .10f); e.velocity = new Vector3(Mathf.Cos(a) * s, up * R(.3f, 1), Mathf.Sin(a) * s); e.startSize = size * R(.45f, 1.5f); e.startLifetime = R(.45f, 1.0f); powder.Emit(e, 1); }
        }
        internal void Step(FoxPlan now, FoxRig rig, float t, int mouth, float room, float dt, float far)
        {
            var b = coat.Body; if (mouth != carried) { if (inMouth) inMouth.SetActive(false); inMouth = mouth != 0 ? Held(mouth) : null; if (inMouth) inMouth.SetActive(true); carried = mouth; }
            foreach (var m in mounds.Values) { float g = m.localScale.x; if (g < 1) m.localScale = Vector3.one * Mathf.MoveTowards(g, 1, dt * .6f); }
            if (far > 30) return; Vector3 W(Vector3 p) => parent.TransformPoint(p); bool fresh = plan != now.Id; if (fresh) { plan = now.Id; beat = 0; }
            // Each foot that comes down hard throws a little snow; deep snow a lot.
            if (now.Way != null && far < 18) for (int i = 0; i < 4; i++) if (Mathf.Abs(rig.Fell[i] - room) < dt * .75f + .001f) { float v = now.Way.SpeedAt(t - now.Turn); if (now.Act == "bound") Burst(W(rig.Soles[i]), 13, .9f, 1.7f, .016f); else if (v > 2.6f) Burst(W(rig.Soles[i]), 7, .8f, 1.2f, .011f); else if (v > 1.2f) Burst(W(rig.Soles[i]), 2, .3f, .5f, .008f); }
            bool Cross(float at) { bool hit = beat < at && t >= at; return hit; } float end = now.Seconds; var nose = b.P[b.NoseB] + b.G[b.NoseB] * new Vector3(0, 0, .02f);
            switch (now.Act)
            {
                case "leap": if (Cross(.02f)) Burst(W(b.P[b.Hips] + Vector3.down * .25f), 24, 1.1f, 1.5f, .013f); break;
                case "dive": if (Cross(.02f)) { Burst(W(rig.Place + Quaternion.Euler(0, rig.Yaw, 0) * new Vector3(0, .02f, .30f)), 130, 1.8f, 3.1f, .019f); } if (Mathf.Repeat(t, .37f) < dt) Burst(W(rig.Place + Quaternion.Euler(0, rig.Yaw, 0) * new Vector3(0, .03f, .28f)), 12, .9f, 1.5f, .014f); break;
                case "out": if (Cross(.55f)) Burst(W(rig.Place + Quaternion.Euler(0, rig.Yaw, 0) * new Vector3(0, .03f, .30f)), 60, 1.1f, 2.1f, .016f); if (t < 1.4f && t > .6f && Mathf.Repeat(t, .1f) < dt) Burst(W(nose), 2, .2f, .1f, .010f); if (Cross(1.86f)) Burst(W(nose), 22, .9f, .4f, .009f); if (t > 2.8f && t < 3.4f) Burst(W(b.P[b.Head]), 2, 1.3f, .9f, .010f); break;
                case "dig": if (t > .4f && t < end - .4f && Mathf.Repeat(t, .15f) < dt) { var back = Quaternion.Euler(0, rig.Yaw, 0) * Vector3.back; for (int i = 0; i < 9; i++) { e.position = W(rig.Place + Quaternion.Euler(0, rig.Yaw, 0) * new Vector3(R(-.06f, .06f), .03f, .26f)); e.velocity = parent.TransformDirection(back * R(.8f, 2.2f) + new Vector3(R(-.4f, .4f), R(.7f, 1.7f), R(-.3f, .3f))); e.startSize = R(.008f, .022f); e.startLifetime = R(.4f, .8f); powder.Emit(e, 1); } } break;
                case "bury": if (t > 1 && t < end - .6f && Mathf.Repeat(t * 1.35f, 1) < dt * 1.35f) Burst(W(nose), 9, .5f, .5f, .012f); break;
                case "shake": if (t > .1f && t < 1.25f) { var part = t < .5f ? b.P[b.Head] : t < .8f ? b.P[b.Spine2] : b.P[b.Tail[3]]; Burst(W(part), 3 + (int)(5 * rig.Shown[FoxPose.Puff]), 1.7f, 1.2f, .010f); } break;
                case "roll": if (t > .7f && t < end - .9f && Mathf.Repeat(t, .13f) < dt) Burst(W(b.P[b.Spine1]), 5, .9f, .7f, .013f); break;
                case "slip": if (Mathf.Repeat(t, .06f) < dt && t < end * .7f) Burst(W(rig.Place), 2, .5f, .4f, .007f); break;
            }
            beat = t;
            // Breath: out through the nose, faster after a run; a cloud with each call.
            float rate = now.Act == "run" || now.Act == "bound" ? 1.5f : now.Act == "curl" ? .23f : .42f; puff += dt * rate; float jaw = rig.Shown[FoxPose.Jaw]; if (far < 14 && now.Act != "dive" && (puff > 1 || jaw > 14 && Mathf.Repeat(room, .09f) < dt))
            { puff = puff > 1 ? 0 : puff; var ahead = b.G[b.Head] * Vector3.forward; int n = jaw > 14 ? 1 : 3; for (int i = 0; i < n; i++) { e.position = W(nose + ahead * .02f + Vector3.down * .01f); e.velocity = parent.TransformDirection(ahead * R(.16f, .34f) + new Vector3(R(-.03f, .03f), R(.01f, .07f), R(-.03f, .03f))); e.startSize = R(.09f, .20f); e.startLifetime = R(.9f, 1.7f); breath.Emit(e, 1); } }
        }
    }
}
