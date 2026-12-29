using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The prison's striped robe. The world says who has it on and which number is on it (Server/src/prison_life.rs, `robe`); it is
    // drawn instead of whatever they have chosen, and that stays chosen. To everything that draws a costume it is one more
    // costume, a number of its own for every number on the chest: so a picture of a prisoner has the right one too.
    internal static class PrisonRobe
    {
        /// Its costume numbers, by the number on the chest; a hundred further on the plain one, until the real one is read.
        const int First = 1000, Plain = 100;
        const int Suit = HostSuits.First + HostSuits.Robe;
        internal static bool Is(int preset) => preset > First && preset < First + 2 * Plain;
        /// The costume to draw for this row, or 0: none on.
        internal static int On(JObject row) => (int?)row?["robe"] is int n && n > 0 && n < 100 ? First + n + (HostSuits.Ready(Suit) ? 0 : Plain) : 0;
        internal static bool Mine => On(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)) > 0;

        static readonly List<Object> owned = new List<Object>();
        static readonly Dictionary<int, Material> numbers = new Dictionary<int, Material>();
        static Material cloth, wool;
        static Mesh gown, sleeve, cap, bobble, patch;

        internal static GameObject[] Attach(int preset, Func<string, Transform> mountFor, Transform body, bool own)
        {
            int n = (preset - First) % Plain;
            if (preset < First + Plain && HostSuits.Ready(Suit))
            {
                var made = HostSuits.Attach(Suit, mountFor, body, own);
                foreach (var root in made) { root.name = "Prison robe • " + root.transform.parent.name; if (root.transform.parent.name == "Cosmetic Parent - Body Top") Numbers(root, n); }
                PrisonBauble.Hang(made, body, own, HostSuits.Model(HostSuits.Robe).Words);
                return made;
            }
            Make();
            var roots = new List<GameObject>(); int layer = LayerMask.NameToLayer("PlayerVisuals");
            GameObject Root(string socket)
            {
                var mount = mountFor("Cosmetic Parent - " + socket); if (!mount) return null;
                var go = new GameObject("Prison robe • " + socket) { layer = layer }; go.transform.SetParent(mount, false); roots.Add(go); return go;
            }
            void Part(GameObject to, Mesh shape, Material paint, Vector3 at, Quaternion turn)
            {
                if (!to) return; var go = new GameObject(shape.name) { layer = layer }; go.transform.SetParent(to.transform, false); go.transform.localPosition = at; go.transform.localRotation = turn;
                go.AddComponent<MeshFilter>().sharedMesh = shape; go.AddComponent<MeshRenderer>().sharedMaterial = paint;
            }
            var trunk = Root("Body Top");
            Part(trunk, gown, cloth, Vector3.zero, Quaternion.identity);
            var number = Number(n);
            Part(trunk, patch, number, new Vector3(-.13f, .06f, .375f), Quaternion.Euler(6, 180, 0)); Part(trunk, patch, number, new Vector3(0, .02f, -.42f), Quaternion.Euler(6, 0, 0));
            foreach (var side in new[] { "Arm Left", "Arm Right" }) Part(Root(side), sleeve, cloth, Vector3.zero, Quaternion.identity);
            var head = Root("Head Top");
            Part(head, cap, cloth, new Vector3(0, .36f, .27f), Quaternion.Euler(-9, 0, 0)); Part(head, bobble, wool, new Vector3(0, .60f, .10f), Quaternion.identity);
            return roots.ToArray();
        }

        // ---- the patches with the number: where they lie comes with the robe's own file
        static Mesh[] patches;
        static void Numbers(GameObject trunk, int n)
        {
            if (patches == null)
            {
                var made = new List<Mesh>(); var told = JObject.Parse(HostSuits.Model(HostSuits.Robe).Words)["number"];
                foreach (var side in new[] { "chest", "back" })
                {
                    if (!(told?[side] is JObject p)) continue;
                    Vector3[] Three(string key) => ((JArray)p[key]).Select(q => new Vector3((float)q[0], (float)q[1], (float)q[2])).ToArray();
                    var m = new Mesh { name = "Number " + side }; owned.Add(m); m.vertices = Three("at"); m.normals = Three("normal"); m.uv = ((JArray)p["uv"]).Select(q => new Vector2((float)q[0], (float)q[1])).ToArray();
                    m.triangles = ((JArray)p["triangles"]).SelectMany(q => q is JArray three ? three.Select(i => (int)i) : new[] { (int)q }).ToArray(); m.RecalculateBounds(); made.Add(m);
                }
                patches = made.ToArray();
            }
            Renderer front = null, back = null;
            foreach (var m in patches) { var go = new GameObject(m.name) { layer = trunk.layer }; go.transform.SetParent(trunk.transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Painted(n) ?? Number(n); r.shadowCastingMode = ShadowCastingMode.Off; if (!front) front = r; else back = r; }
            if (back) trunk.AddComponent<PrisonNumbers>().Begin(front, back);
        }

        /// The two digits as paint on the patch: nothing but them is drawn.
        static readonly Dictionary<int, Material> painted = new Dictionary<int, Material>(); static Color32[] digits;
        static Material Painted(int n)
        {
            if (painted.TryGetValue(n, out var made) && made) return made;
            const int w = 96, h = 128; var standard = Shader.Find("Standard"); if (!standard || !standard.isSupported) return null;
            if (digits == null)
            {
                using var s = typeof(PrisonRobe).Assembly.GetManifestResourceStream("HostSuits.digits.png"); if (s == null) return null;
                using var m = new System.IO.MemoryStream(); s.CopyTo(m); var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false); ImageConversion.LoadImage(sheet, m.ToArray(), false);
                if (sheet.width != w * 10 || sheet.height != h) { Object.Destroy(sheet); return null; }
                digits = sheet.GetPixels32(); Object.Destroy(sheet);
            }
            var t = new Texture2D(w * 2, h, TextureFormat.RGBA32, true) { name = "Prison digits " + n, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; owned.Add(t); var px = new Color32[w * 2 * h];
            for (int d = 0; d < 2; d++) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w * 2 + d * w + x] = new Color(.11f, .105f, .11f, digits[y * w * 10 + (d == 0 ? n / 10 : n % 10) * w + x].a / 255f);
            t.SetPixels32(px); t.Apply(true, true);
            made = new Material(standard) { name = "Prison digits", mainTexture = t }; owned.Add(made);
            made.SetFloat("_Mode", 1); made.SetOverrideTag("RenderType", "TransparentCutout"); made.SetFloat("_Cutoff", .45f); made.SetInt("_SrcBlend", (int)BlendMode.One); made.SetInt("_DstBlend", (int)BlendMode.Zero); made.SetInt("_ZWrite", 1);
            made.EnableKeyword("_ALPHATEST_ON"); made.DisableKeyword("_ALPHABLEND_ON"); made.DisableKeyword("_ALPHAPREMULTIPLY_ON"); made.SetFloat("_Glossiness", .05f); made.SetFloat("_Metallic", 0); made.renderQueue = (int)RenderQueue.AlphaTest;
            return painted[n] = made;
        }

        // ---- the grey stand-in, until the real one is there
        static void Make()
        {
            if (cloth) return;
            var stripes = new Texture2D(4, 64, TextureFormat.RGB24, true) { name = "Prison stripes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; owned.Add(stripes);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) stripes.SetPixel(x, y, y / 16 % 2 == 0 ? new Color(.80f, .74f, .62f) : new Color(.12f, .11f, .115f));
            stripes.Apply(true);
            cloth = Paint(Color.white, stripes, new Color(.16f, .16f, .16f)); wool = Paint(new Color(.74f, .72f, .68f), null, new Color(.10f, .10f, .10f));
            gown = Loft("Gown", new[] { (.33f, .17f, .17f), (.30f, .30f, .30f), (.10f, .36f, .36f), (-.15f, .40f, .40f), (-.42f, .47f, .46f), (-.44f, .45f, .44f) }, .24f);
            sleeve = Loft("Sleeve", new[] { (.10f, .11f, .11f), (-.02f, .13f, .13f), (-.22f, .14f, .14f), (-.23f, .12f, .12f) }, .24f);
            cap = Loft("Cap", new[] { (.0f, .255f, .27f), (.06f, .265f, .28f), (.13f, .24f, .25f), (.20f, .16f, .17f), (.23f, .02f, .02f) }, .16f);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); bobble = Object.Instantiate(ball.GetComponent<MeshFilter>().sharedMesh); Object.Destroy(ball); owned.Add(bobble); bobble.name = "Bobble";
            var v = bobble.vertices; for (int i = 0; i < v.Length; i++) v[i] *= .11f; bobble.vertices = v; bobble.RecalculateBounds();
            patch = new Mesh { name = "Number" }; owned.Add(patch);
            patch.vertices = new[] { new Vector3(-.09f, -.07f), new Vector3(.09f, -.07f), new Vector3(.09f, .07f), new Vector3(-.09f, .07f) }; patch.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            patch.triangles = new[] { 0, 2, 1, 0, 3, 2 }; patch.RecalculateNormals(); patch.RecalculateBounds();
        }
        static Material Paint(Color colour, Texture picture, Color glow)
        {
            var m = QuestReplaceKit.Lit(colour, 0, .08f, glow, owned); if (picture) { m.mainTexture = picture; if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", picture); }
            return m;
        }
        /// Rings of (height, half width, half depth) from the top down, open at both ends, the stripes going round.
        static Mesh Loft(string name, (float y, float x, float z)[] rings, float stripe)
        {
            const int n = 28; var at = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var (y, x, z) in rings) for (int i = 0; i <= n; i++) { float a = Mathf.PI * 2 * i / n; at.Add(new Vector3(Mathf.Sin(a) * x, y, Mathf.Cos(a) * z)); uv.Add(new Vector2((float)i / n, y / stripe)); }
            for (int r = 0; r + 1 < rings.Length; r++) for (int i = 0; i < n; i++)
            {
                int a = r * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                // Both sides: one looks up under the hem of whoever tumbles.
                tris.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
            }
            var m = new Mesh { name = name }; owned.Add(m); m.SetVertices(at); m.SetUVs(0, uv); m.SetTriangles(tris, 0); 
            var normals = new Vector3[at.Count]; for (int i = 0; i < at.Count; i++) normals[i] = new Vector3(at[i].x, .12f, at[i].z).normalized; m.normals = normals; m.RecalculateBounds(); return m;
        }
        static readonly int[][] Seven = { new[] { 7, 5, 5, 5, 7 }, new[] { 2, 6, 2, 2, 7 }, new[] { 7, 1, 7, 4, 7 }, new[] { 7, 1, 7, 1, 7 }, new[] { 5, 5, 7, 1, 1 }, new[] { 7, 4, 7, 1, 7 }, new[] { 7, 4, 7, 5, 7 }, new[] { 7, 1, 2, 2, 2 }, new[] { 7, 5, 7, 5, 7 }, new[] { 7, 5, 7, 1, 7 } };
        /// Two digits on a patch of cloth.
        static Material Number(int n)
        {
            if (numbers.TryGetValue(n, out var made) && made) return made;
            const int w = 90, h = 70, s = 9; var t = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "Prison number " + n, wrapMode = TextureWrapMode.Clamp }; owned.Add(t);
            var px = Enumerable.Repeat(new Color(.80f, .77f, .69f), w * h).ToArray();
            for (int d = 0; d < 2; d++) { var rows = Seven[d == 0 ? n / 10 : n % 10]; for (int r = 0; r < 5; r++) for (int c = 0; c < 3; c++) if ((rows[r] >> (2 - c) & 1) == 1) for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) px[(h - 1 - (12 + r * s + y)) * w + 14 + d * 35 + c * s + x] = new Color(.10f, .10f, .11f); }
            t.SetPixels(px); t.Apply(true); return numbers[n] = Paint(Color.white, t, new Color(.2f, .2f, .2f));
        }
        // ---- off again: it is thrown up in the air over the one who is free, turns once and is gone in a puff
        static readonly Dictionary<int, bool> worn = new Dictionary<int, bool>();
        static float nextLook;
        /// Several times a second, wherever one is. Whoever was in it when one came in is no news.
        internal static void Tick()
        {
            if (Time.unscaledTime < nextLook) return; nextLook = Time.unscaledTime + .1f;
            if (!(NativeCabaretClient.World?["players"] is JArray all)) { worn.Clear(); return; }
            foreach (var row in all)
            {
                int actor = (int)row["actor"]; bool on = On(row as JObject) > 0; bool known = worn.TryGetValue(actor, out bool was); worn[actor] = on;
                if (known && was && !on) Flies(actor);
                if (known && !was && on) Prison.Dress(actor);
            }
        }
        static readonly Dictionary<int, float> flew = new Dictionary<int, float>();
        /// The robe flies off somebody, wherever they stand now. Asked twice for the same moment it flies once.
        internal static void Flies(int actor)
        {
            if (flew.TryGetValue(actor, out float at) && Time.unscaledTime - at < 3) return;
            flew[actor] = Time.unscaledTime; var go = new GameObject("Robe flies off"); go.AddComponent<PrisonRobeFlight>().Begin(actor);
        }
        internal static (Mesh gown, Mesh cap, Material cloth) Thrown { get { Make(); return (gown, cap, cloth); } }
        internal static void Dispose() { worn.Clear(); flew.Clear(); foreach (var o in owned) if (o) Object.Destroy(o); owned.Clear(); numbers.Clear(); cloth = null; patches = null; painted.Clear(); digits = null; PrisonBauble.Dispose(); }
    }

    /// Its cloth hangs and swings as the drive of all suits has it; it has nothing of its own beside that.
    internal sealed class PrisonRobePart : HostSuitPart { internal override void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block) { } }

    /// Of the two numbers only the one that looks this way is drawn.
    internal sealed class PrisonNumbers : MonoBehaviour
    {
        Renderer chest, back; float next;
        internal void Begin(Renderer front, Renderer rear) { chest = front; back = rear; }
        void LateUpdate()
        {
            if (Time.unscaledTime < next || !chest || !back) return; next = Time.unscaledTime + .08f;
            // (Mirrors and other lenses, the operator's too, look from elsewhere: near by and from afar both stay.)
            var eye = Camera.main; if (!eye) return; var to = eye.transform.position - transform.position; float far = to.magnitude, side = far > .01f ? Vector3.Dot(to / far, transform.forward) : 0;
            bool all = far < 2.5f || far > 16; chest.enabled = all || side > -.2f; back.enabled = all || side < .2f;
        }
    }

    internal sealed class PrisonRobeFlight : MonoBehaviour
    {
        int actor; float began = -1, asked; Transform gown, cap; Vector3 from, side; Material speck; Texture2D soft; ParticleSystem dust;
        internal void Begin(int whose) { actor = whose; asked = Time.time; }
        Vector3? Where()
        {
            if (actor == CabaretNetwork.Actor) { var pc = PlayerController.instance; return pc && pc.rb ? pc.rb.position + Vector3.up * .35f : (Vector3?)null; }
            var guest = NativeCabaretClient.FindGuest(actor); return guest && guest.gameObject.activeInHierarchy ? guest.position + Vector3.up * .75f : (Vector3?)null;
        }
        void Update()
        {
            float t = Time.time;
            if (began < 0)
            {
                // They have just been set down somewhere else: from there.
                if (t - asked < .30f) return; if (t - asked > 4) { Destroy(gameObject); return; }
                if (!(Where() is Vector3 at)) return; began = t; from = at; Throw(); return;
            }
            float age = t - began, k = age / .95f; if (age > 2.2f) { Destroy(gameObject); return; }
            bool there = k < 1; if (gown.gameObject.activeSelf != there) { gown.gameObject.SetActive(there); cap.gameObject.SetActive(there); if (!there) Puff(from + Vector3.up * 1.15f + side * .55f, 16, .9f); }
            if (!there) return;
            float up = 1.9f * k - .75f * k * k, shrink = 1 - .35f * k;
            gown.position = from + Vector3.up * up + side * .55f * k; gown.rotation = Quaternion.Euler(200 * k, 260 * k, 70 * Mathf.Sin(k * 5)); gown.localScale = new Vector3(shrink * (1 + .22f * Mathf.Sin(age * 21)), shrink * (1 - .15f * Mathf.Sin(age * 17)), shrink * (1 + .22f * Mathf.Cos(age * 19)));
            cap.position = from + Vector3.up * (.55f + 2.1f * k - 1.1f * k * k) - side * .5f * k; cap.rotation = Quaternion.Euler(-420 * k, 90 * k, 0); cap.localScale = Vector3.one * shrink;
        }
        void Throw()
        {
            var (robe, hat, cloth) = PrisonRobe.Thrown; side = Quaternion.Euler(0, actor * 67, 0) * Vector3.right;
            Transform Piece(Mesh shape) { var go = new GameObject(shape.name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = shape; go.AddComponent<MeshRenderer>().sharedMaterial = cloth; return go.transform; }
            gown = Piece(robe); cap = Piece(hat);
            soft = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Robe dust", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float a = (x - 15.5f) / 16, b = (y - 15.5f) / 16; soft.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1.25f * Mathf.Exp(-3.6f * (a * a + b * b)) - .1f))); }
            soft.Apply(true, true); speck = new Material(Shader.Find("Sprites/Default")) { name = "Robe dust", mainTexture = soft };
            dust = gameObject.AddComponent<ParticleSystem>(); dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60; main.startSpeed = 0; main.gravityModifier = .01f; var emission = dust.emission; emission.enabled = false; var shape2 = dust.shape; shape2.enabled = false;
            var slow = dust.limitVelocityOverLifetime; slow.enabled = true; slow.drag = 2.6f; slow.limit = 20; var grow = dust.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .5f, 1, 1.8f));
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(0, 1) }); var fade = dust.colorOverLifetime; fade.enabled = true; fade.color = g;
            var r = GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = speck; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; dust.Play();
            Puff(from, 14, 1.2f); Prison.Sound(actor == CabaretNetwork.Actor ? .8f : .6f, from);
        }
        void Puff(Vector3 at, int count, float pace)
        {
            for (int i = 0; i < count; i++)
            {
                var way = UnityEngine.Random.onUnitSphere; way.y = Mathf.Abs(way.y) * .6f;
                dust.Emit(new ParticleSystem.EmitParams { position = at + way * .25f, velocity = way * pace * UnityEngine.Random.Range(.5f, 1.2f), startSize = UnityEngine.Random.Range(.16f, .34f), startLifetime = UnityEngine.Random.Range(.6f, 1.1f), startColor = new Color(.62f, .60f, .57f, UnityEngine.Random.Range(.18f, .34f)), rotation = UnityEngine.Random.Range(0, 360) }, 1);
            }
        }
        void OnDestroy() { if (speck) Destroy(speck); if (soft) Destroy(soft); }
    }
}
