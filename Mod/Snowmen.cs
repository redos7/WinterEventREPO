using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Snow one can take in the hands (2.17). The server keeps a number of lumps of snow as things of the world
    // (Server/src/snow.rs): a guest packs a snowball out of doors, throws it, or rolls it over the snow until it is
    // a lump as high as the knee; lumps set on each other stick and are a snowman; a snowman run into, thrown at
    // or picked apart falls to lumps again. The estate's own snowmen are made of the same lumps.
    //
    // A lump is a prop like any other, held by the game's own grabber (NativeProps). This draws it: a ball of
    // packed snow of the size the server says, in the estate's own snow. What stands as a snowman gets a face of
    // coal and a carrot, twigs for arms, buttons, and, when it is three lumps high, a hat and a scarf. Where
    // snow bursts there is a puff of it, and whoever a snowball caught gets it in the face. A lump thrown or
    // dropped hard breaks (2.18) as the game's fragile things break: the stock shatter (PhysObjectParticles, the
    // bits frozen a moment and flying on) in the colours of snow, the stock break and destroy sounds of the
    // game's block of ice and the ground's own impact, with the puff of snow.
    [DefaultExecutionOrder(15510)]
    internal sealed class Snowmen : MonoBehaviour
    {
        // The radius the server describes a lump with (SNOW_BASE): the prop's plain shape is that big.
        const float Base = .25f;
        sealed class Lump
        {
            internal Transform Root, Body, Model; internal float Shown; internal int State = -1; internal Vector3 Last; internal bool Seen; internal float Spray;
        }
        sealed class Dressed { internal GameObject Go; internal Mesh Mesh; internal string Key; internal Vector3[] Built; internal float Due; }

        static Snowmen instance;
        VenueModel hall; Lump[] lumps = Array.Empty<Lump>(); readonly Dictionary<int, Dressed> men = new Dictionary<int, Dressed>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Mesh[] shapes; Material snow; Material[] trims, accents; MeshRenderer like; MaterialPropertyBlock bounce; bool ready, failed;
        ParticleSystem puffs; AudioClip thump; int serial = -1; float nextMake; int first = -1;
        // What a break is made of: the game's own break particles, and the sounds of its block of ice (loaded in the background).
        const string IceBlock = "valuables/05 wide/valuable arctic ice block";
        GameObject shatter; ResourceRequest iceLoad; PhysAudio iceAudio; float icePitch = 1; bool iceTried, shatterFailed; Gradient snowBits;
        readonly Materials.MaterialTrigger ground = new Materials.MaterialTrigger();
        List<GameObject> stood; bool stoodShown = true;
        /// For the checks: lumps on show, snowmen dressed, puffs seen, snow in one's own face.
        internal static int Shown { get; private set; }
        internal static int Standing => instance ? instance.men.Count : 0;
        internal static int Puffs { get; private set; }
        internal static int Faces { get; private set; }
        /// For the checks: lumps seen breaking, and of those the ones shown with the stock shatter and with the stock sound;
        /// the last one's place, level, the time it was shown and the sounds it made.
        internal static int Breaks { get; private set; }
        internal static int Shattered { get; private set; }
        internal static int Sounded { get; private set; }
        internal static Vector3 LastBreak { get; private set; }
        internal static int LastLevel { get; private set; }
        internal static float LastBreakAt { get; private set; }
        internal static string LastSounds { get; private set; } = "";

        internal void Bind(VenueModel venue) { hall = venue; }
        void Awake() { instance = this; Shown = Puffs = Faces = Breaks = Shattered = Sounded = 0; }
        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (var m in men.Values) { if (m.Go) Destroy(m.Go); if (m.Mesh) Destroy(m.Mesh); }
            men.Clear(); foreach (var o in owned) if (o) Destroy(o); owned.Clear();
        }

        // ---- what it is made of
        void Prepare()
        {
            if (ready || failed) return;
            try
            {
                foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                {
                    var found = renderer.sharedMaterials.FirstOrDefault(m => m && m.name == "Fresh snow");
                    if (found) { snow = found; like = renderer; break; }
                }
                if (!snow) throw new InvalidOperationException("the estate has no snow to make it of");
                bounce = new MaterialPropertyBlock(); like.GetPropertyBlock(bounce);
                shapes = new[] { LumpMesh(3), LumpMesh(11), LumpMesh(29) };
                var lit = WardrobeModels.LitShader();
                Material Paint(string name, Color colour, float gloss)
                {
                    var m = new Material(lit) { name = "Snowman " + name, color = colour }; owned.Add(m);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0);
                    // (Enough of its own colour not to go black under the night sky, as the grounds' models have.)
                    if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", colour * .09f * NightLevels.Glow); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                    return m;
                }
                trims = new[]
                {
                    Paint("coal", new Color(.055f, .055f, .065f), .35f), Paint("carrot", new Color(.93f, .43f, .10f), .25f), Paint("twig", new Color(.30f, .20f, .12f), .1f),
                    Paint("felt", new Color(.075f, .075f, .09f), .18f), null, Paint("wool", new Color(.90f, .87f, .80f), .08f),
                };
                accents = new[]
                {
                    Paint("scarlet", new Color(.70f, .10f, .11f), .1f), Paint("fir", new Color(.08f, .36f, .22f), .1f), Paint("petrol", new Color(.12f, .30f, .46f), .1f),
                    Paint("mustard", new Color(.80f, .60f, .18f), .1f), Paint("plum", new Color(.44f, .15f, .38f), .1f),
                };
                var spark = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
                if (spark)
                {
                    var dot = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Snow puff", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
                    for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 7.5f, y - 7.5f).magnitude / 7.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d * d)); }
                    dot.Apply(false, true);
                    var go = new GameObject("Snow puffs"); go.transform.SetParent(transform, false);
                    puffs = go.AddComponent<ParticleSystem>(); puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = puffs.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 500; main.startSpeed = 0; main.gravityModifier = .85f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, 1.1f); main.startSize = new ParticleSystem.MinMaxCurve(.05f, .2f); main.startColor = new Color(.90f, .94f, 1f, .8f);
                    var emission = puffs.emission; emission.enabled = false; var shape = puffs.shape; shape.enabled = false;
                    var fade = puffs.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(.5f, .5f), new GradientAlphaKey(0, 1) }); fade.color = g;
                    var slow = puffs.limitVelocityOverLifetime; slow.enabled = true; slow.drag = 1.6f; slow.limit = 30f;
                    var paint = new Material(spark) { name = "Snow puff", mainTexture = dot }; owned.Add(paint);
                    var drawn = go.GetComponent<ParticleSystemRenderer>(); drawn.sharedMaterial = paint; drawn.renderMode = ParticleSystemRenderMode.Billboard; drawn.shadowCastingMode = ShadowCastingMode.Off;
                    puffs.Play();
                }
                thump = Thump();
                // The snowmen the grounds used to stand up as models: these are of lumps now, where the server has them so.
                stood = new List<GameObject>(); foreach (Transform child in transform) if (child.name.StartsWith("Grounds Snowman", StringComparison.Ordinal)) stood.Add(child.gameObject);
                ready = true;
                Debug.Log("[Starlight Cabaret] Snow: lumps of the estate's own snow in " + shapes.Length + " shapes, " + stood.Count + " modelled snowmen give way to built ones" + (puffs ? "" : " (no puffs: no particle shader)"));
            }
            catch (Exception e) { failed = true; Debug.LogWarning("[Starlight Cabaret] Snow unavailable: " + e.GetType().Name + " " + e.Message); }
        }

        // A ball of packed snow: not quite round, a little flat, in facets softened at the edges like the drifts.
        Mesh LumpMesh(int seed)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int pass = 0; pass < 2; pass++)
            {
                var mid = new Dictionary<long, int>(); var next = new List<int>(f.Count * 4);
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (mid.TryGetValue(key, out int at)) return at;
                    v.Add(((v[a] + v[b]) * .5f).normalized); return mid[key] = v.Count - 1;
                }
                for (int i = 0; i < f.Count; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
                f = next;
            }
            var round = v.ToArray();
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i]; float lumpy = Mathf.PerlinNoise(p.x * 1.9f + seed * 3.17f, p.y * 1.9f + p.z * 1.3f + seed) + .5f * Mathf.PerlinNoise(p.z * 4.1f + seed, p.x * 4.1f - p.y * 3.3f + seed * 1.7f);
                p *= 1 + (lumpy / 1.5f - .5f) * .13f; p.y *= .955f; v[i] = p;
            }
            var points = new List<Vector3>(f.Count); var normals = new List<Vector3>(f.Count); var triangles = new List<int>(f.Count);
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2]; var flat = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
                if (Vector3.Dot(flat, v[a] + v[b] + v[c]) < 0) { int swap = b; b = c; c = swap; flat = -flat; }
                foreach (int k in new[] { a, b, c }) { triangles.Add(points.Count); points.Add(v[k]); normals.Add(Vector3.Slerp(flat, round[k], .45f).normalized); }
            }
            var mesh = new Mesh { name = "Snow lump " + seed }; mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds(); owned.Add(mesh);
            return mesh;
        }

        // Snow falling apart: a soft thud with a hiss after it.
        AudioClip Thump()
        {
            const int Rate = 44100; int n = (int)(Rate * .5f); var data = new float[n]; var random = new System.Random(2171); float low = 0, lower = 0;
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)Rate, white = (float)random.NextDouble() * 2 - 1;
                low += (white - low) * Mathf.Lerp(.32f, .05f, Mathf.Clamp01(time / .3f)); lower += (low - lower) * .08f;
                float body = Mathf.Sin(2 * Mathf.PI * (95f - 60f * time) * time) * Mathf.Exp(-time * 26f) * .7f;
                data[i] = Mathf.Clamp((low * 1.5f + lower * 2.2f) * Mathf.Clamp01(time / .004f) * Mathf.Exp(-time * 11f) + body, -1, 1);
            }
            var clip = AudioClip.Create("Snow thump", n, 1, Rate, false); clip.SetData(data, 0); owned.Add(clip); return clip;
        }

        // ---- every frame
        void Update()
        {
            var state = NativeCabaretClient.Active && NativeCabaretClient.Implements("snow") ? NativeCabaretClient.World?["snow"] as JObject : null;
            if (state == null || !(state["lumps"] is JArray list))
            {
                // A server without snow of this kind: its snowmen stand as they did, as models.
                if (ready && !stoodShown) { foreach (var s in stood) if (s) s.SetActive(true); stoodShown = true; }
                if (hall != null) hall.SnowmenStandBuilt(false);
                if (men.Count > 0) Undress(null); serial = -1; Shown = 0; return;
            }
            Prepare(); if (!ready) return;
            if (stoodShown) { foreach (var s in stood) if (s) s.SetActive(false); stoodShown = false; }
            hall.SnowmenStandBuilt(true);
            int from = (int?)state["first"] ?? -1; if (from < 0) return;
            if (lumps.Length != list.Count || first != from) { lumps = Enumerable.Range(0, list.Count).Select(_ => new Lump()).ToArray(); first = from; Undress(null); }
            float dt = Mathf.Max(Time.deltaTime, .0001f); int shown = 0;
            for (int i = 0; i < lumps.Length; i++)
            {
                var wire = list[i] as JArray; if (wire == null || wire.Count < 3) continue;
                float radius = Mathf.Clamp((int)wire[0] * .01f, .05f, 1f); int now = (int)wire[1]; var lump = lumps[i];
                if (!lump.Root)
                {
                    lump.Root = NativeProps.Claim(first + i, out _); if (!lump.Root) continue;
                    lump.Body = lump.Root.Find("Body"); lump.State = -1; lump.Seen = false;
                    var model = new GameObject("Snow"); model.transform.SetParent(lump.Root, false); model.transform.localRotation = Quaternion.Euler(i * 47f, i * 113f, i * 71f);
                    model.AddComponent<MeshFilter>().sharedMesh = shapes[i % shapes.Length]; var drawn = model.AddComponent<MeshRenderer>(); drawn.sharedMaterial = snow;
                    drawn.shadowCastingMode = ShadowCastingMode.On; drawn.receiveShadows = true; drawn.lightProbeUsage = like.lightProbeUsage; drawn.reflectionProbeUsage = ReflectionProbeUsage.Off; if (!bounce.isEmpty) drawn.SetPropertyBlock(bounce);
                    lump.Model = model.transform;
                }
                // Taken out of stock it is at once the size it is; after that it grows as one watches.
                bool fresh = lump.State <= 0 && now > 0; lump.Shown = fresh || lump.State < 0 ? radius : Mathf.MoveTowards(lump.Shown, radius, dt * .35f); lump.State = now;
                // (The plain shape is the collider the grabber aims at: it is as big as the lump too.)
                if (lump.Body) lump.Body.localScale = Vector3.one * (lump.Shown * 2);
                lump.Model.localScale = Vector3.one * lump.Shown;
                bool out_ = now > 0 && lump.Root.gameObject.activeSelf; if (lump.Model.gameObject.activeSelf != (now > 0)) lump.Model.gameObject.SetActive(now > 0);
                // What stands in a snowman stands fast: one does not walk through it as through a thing one could shove.
                NativeProps.Firm(first + i, now == 2);
                if (!out_) { lump.Seen = false; continue; }
                shown++;
                var at = lump.Root.position;
                // Rolled over the snow it throws a little of it up.
                if (lump.Seen && now == 1 && puffs && lump.Shown > .13f)
                {
                    var moved = at - lump.Last; moved.y = 0; float pace = moved.magnitude / dt;
                    if (pace > .7f && pace < 12f && hall.Snowy(at - Vector3.up * lump.Shown))
                    {
                        lump.Spray += dt * Mathf.Min(pace, 4f) * 5f;
                        while (lump.Spray >= 1)
                        {
                            lump.Spray--; var side = Vector3.Cross(Vector3.up, moved.normalized) * UnityEngine.Random.Range(-1f, 1f);
                            puffs.Emit(new ParticleSystem.EmitParams { position = at + Vector3.down * (lump.Shown * .85f) + side * lump.Shown * .6f, velocity = side * UnityEngine.Random.Range(.3f, .9f) + Vector3.up * UnityEngine.Random.Range(.4f, 1.1f) - moved.normalized * .3f, startSize = UnityEngine.Random.Range(.04f, .11f), startLifetime = UnityEngine.Random.Range(.3f, .6f) }, 1);
                        }
                    }
                }
                lump.Last = at; lump.Seen = true;
            }
            Shown = shown;
            Dress(state["men"] as JArray, list);
            LoadBreakSound();
            // A puff where snow has burst since the last look (not for what burst before one came). A 2.18 server tells
            // the last few, each numbered: every one not seen yet is shown, a lump broken as the stock break.
            int told = (int?)state["serial"] ?? 0;
            if (serial >= 0 && told > serial && state["puffs"] is JArray recent)
            {
                foreach (var p in recent.OfType<JObject>())
                {
                    int n = (int?)p["n"] ?? 0; if (n <= serial || n > told || !(p["at"] is JArray w) || w.Count < 3) continue;
                    var at = new Vector3((float)w[0], (float)w[1], (float)w[2]); float size = Mathf.Clamp((float?)p["size"] ?? .2f, .08f, .7f); int kind = (int?)p["kind"] ?? 0;
                    var v = p["v"] is JArray u && u.Count >= 3 ? new Vector3((float)u[0], (float)u[1], (float)u[2]) : Vector3.zero;
                    bool me = p["hit"] is JArray hit && hit.Any(h => (int)h == CabaretNetwork.Actor);
                    if (kind > 0) Break(at, size, Mathf.Clamp(kind, 1, 3), v, me); else Puff(at, size, me, 1);
                }
            }
            else if (serial >= 0 && told != serial && state["puff"] is JArray where && where.Count >= 4)
            {
                var at = new Vector3((float)where[0], (float)where[1], (float)where[2]); float size = Mathf.Clamp((float)where[3], .08f, .7f);
                bool me = state["hit"] is JArray hit && hit.Any(h => (int)h == CabaretNetwork.Actor);
                Puff(at, size, me, 1);
            }
            serial = told;
        }

        // A lump broken on a blow (`level` 1 to 3: light, medium, heavy, as the stock game grades a break).
        void Break(Vector3 at, float size, int level, Vector3 velocity, bool inTheFace)
        {
            Breaks++; LastBreak = at; LastLevel = level; LastBreakAt = Time.unscaledTime; LastSounds = "";
            bool shattered = Shatter(at, size, velocity), sounded = BreakSound(at, level);
            if (shattered) Shattered++; if (sounded) Sounded++;
            // The stock break's shake, by how hard (the destroy's own, ten, is for things of value).
            try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.ShakeDistance(level == 3 ? 5 : level == 2 ? 3 : 1, 1, 6, at, .1f); } catch (Exception) { }
            // With it the snow's own puff, lighter where the stock bits fly, and its thud under the stock sound.
            Puff(at, size, inTheFace, shattered ? .6f : 1, sounded ? .55f : 1);
        }

        // The stock shatter, as a fragile thing's DestroyObject makes it: the game's own break particles, shaped by what
        // broke (here a ball of the lump's size, for the moment it takes), the bits frozen a moment and then flying on
        // with the way it went, a puff of the stock smoke where it struck; coloured as snow.
        bool Shatter(Vector3 at, float size, Vector3 velocity)
        {
            if (shatterFailed) return false;
            GameObject shape = null;
            try
            {
                if (!shatter) { shatter = Resources.Load<GameObject>("Phys Object Particles"); if (!shatter) throw new InvalidOperationException("the game has no Phys Object Particles"); }
                var go = Instantiate(shatter, at, Quaternion.identity); go.name = "Snow lump broken"; Destroy(go, 6f);
                var bits = go.GetComponent<PhysObjectParticles>(); if (!bits) throw new InvalidOperationException("Phys Object Particles has no PhysObjectParticles");
                if (snowBits == null)
                {
                    snowBits = new Gradient();
                    snowBits.SetKeys(new[] { new GradientColorKey(new Color(.97f, .98f, 1f), 0), new GradientColorKey(new Color(.82f, .88f, .97f), .45f), new GradientColorKey(new Color(.93f, .95f, 1f), 1) },
                        new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                }
                bits.gradient = snowBits;
                // (Its smoke is the dust of broken things, grey: of snow it is powder snow.)
                if (bits.particleSystemSmoke)
                {
                    var smoke = bits.particleSystemSmoke.main; var was = smoke.startColor;
                    smoke.startColor = new Color(.88f, .92f, .98f, was.mode == ParticleSystemGradientMode.Color ? was.color.a : was.colorMax.a);
                    var fade = bits.particleSystemSmoke.colorOverLifetime;
                    if (fade.enabled && fade.color.mode == ParticleSystemGradientMode.Gradient && fade.color.gradient != null)
                    {
                        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, fade.color.gradient.alphaKeys); fade.color = g;
                    }
                }
                shape = new GameObject("Snow lump shape"); shape.transform.position = at; var ball = shape.AddComponent<SphereCollider>(); ball.isTrigger = true; ball.radius = size;
                bits.colliderTransforms = new List<Transform> { shape.transform };
                bits.DestroyParticles(velocity, Vector3.one, true);
                // (Its volume as the stock detector measures it: the bounds in cubic centimetres, a ball's a little over half.)
                float d = size * 200; bits.ImpactSmoke(5, at, d * d * d * .55f / 200000f);
                return true;
            }
            catch (Exception e) { shatterFailed = true; Debug.LogWarning("[Starlight Cabaret] Snow: no stock shatter (" + e.GetType().Name + " " + e.Message + "): puffs only"); return false; }
            finally { if (shape) DestroyImmediate(shape); }
        }

        void LoadBreakSound()
        {
            if (iceTried) return;
            try
            {
                if (iceLoad == null) { iceLoad = Resources.LoadAsync<GameObject>(IceBlock); return; }
                if (!iceLoad.isDone) return;
                iceTried = true;
                var valuable = iceLoad.asset is GameObject block ? block.GetComponent<ValuableObject>() : null;
                if (valuable && valuable.audioPreset) { iceAudio = valuable.audioPreset; icePitch = valuable.audioPresetPitch; }
                Debug.Log("[Starlight Cabaret] Snow: " + (iceAudio ? "breaks sound as the game's " + iceAudio.name : "no stock break sound (" + IceBlock + " not found): the thud only"));
            }
            catch (Exception e) { iceTried = true; Debug.LogWarning("[Starlight Cabaret] Snow: no stock break sound: " + e.GetType().Name + " " + e.Message); }
        }

        // The stock break's sounds: the thing's own break of that level and its destroy, and the ground's impact under it.
        bool BreakSound(Vector3 at, int level)
        {
            bool played = false;
            try
            {
                if (iceAudio)
                {
                    var hit = level == 3 ? iceAudio.breakHeavy : level == 2 ? iceAudio.breakMedium : iceAudio.breakLight;
                    foreach (var sound in new[] { hit, iceAudio.destroy })
                    {
                        if (sound == null || sound.Sounds == null || sound.Sounds.Length == 0) continue;
                        var voice = sound.Play(at); if (voice) { voice.pitch *= icePitch; played = true; LastSounds += (LastSounds.Length > 0 ? ", " : "") + (voice.clip ? voice.clip.name : "?"); }
                    }
                }
                if (Materials.Instance) Materials.Instance.Impulse(at + Vector3.up * .1f, Vector3.down, level == 3 ? Materials.SoundType.Heavy : level == 2 ? Materials.SoundType.Medium : Materials.SoundType.Light, false, false, ground, Materials.HostType.Enemy);
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow: break sound failed: " + e.GetType().Name + " " + e.Message); }
            return played;
        }

        void Puff(Vector3 at, float size, bool inTheFace, float flakesBy, float loud = 1)
        {
            Puffs++;
            if (puffs)
            {
                int flakes = Mathf.RoundToInt((14 + size * 70) * flakesBy);
                for (int i = 0; i < flakes; i++)
                {
                    var way = UnityEngine.Random.onUnitSphere; way.y = Mathf.Abs(way.y) * .9f + .1f;
                    puffs.Emit(new ParticleSystem.EmitParams { position = at + way * size * UnityEngine.Random.Range(.2f, .9f), velocity = way * UnityEngine.Random.Range(.8f, 2.6f) * (.7f + size), startSize = UnityEngine.Random.Range(.05f, .12f + size * .35f), startLifetime = UnityEngine.Random.Range(.45f, .8f + size) }, 1);
                }
                var eye = Camera.main ? Camera.main.transform : null;
                if (inTheFace && eye)
                {
                    Faces++;
                    for (int i = 0; i < 34; i++)
                    {
                        var off = eye.right * UnityEngine.Random.Range(-.34f, .34f) + eye.up * UnityEngine.Random.Range(-.24f, .22f) + eye.forward * UnityEngine.Random.Range(.32f, .6f);
                        puffs.Emit(new ParticleSystem.EmitParams { position = eye.position + off, velocity = eye.up * UnityEngine.Random.Range(-.5f, .1f) + eye.right * UnityEngine.Random.Range(-.25f, .25f), startSize = UnityEngine.Random.Range(.05f, .16f), startLifetime = UnityEngine.Random.Range(.5f, 1.1f) }, 1);
                    }
                    try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.Shake(1.2f, .1f); } catch (Exception) { }
                }
            }
            if (thump)
            {
                var voice = new GameObject("Snow thump").AddComponent<AudioSource>(); voice.transform.SetParent(transform, true); voice.transform.position = at;
                voice.clip = thump; voice.spatialBlend = inTheFace ? .2f : 1; voice.minDistance = 1.5f; voice.maxDistance = 22; voice.rolloffMode = AudioRolloffMode.Linear;
                voice.volume = Mathf.Clamp(.35f + size * 1.1f, .35f, .9f) * loud; voice.pitch = UnityEngine.Random.Range(.9f, 1.12f) * Mathf.Lerp(1.25f, .8f, Mathf.InverseLerp(.1f, .6f, size));
                var mixed = PlayerAvatar.instance ? PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true) : null; if (mixed) voice.outputAudioMixerGroup = mixed.outputAudioMixerGroup;
                voice.Play(); Destroy(voice.gameObject, thump.length + .2f);
            }
        }

        // ---- what a snowman wears
        void Undress(int? one)
        {
            foreach (var key in men.Keys.ToList())
            {
                if (one.HasValue && key != one.Value) continue;
                var m = men[key]; if (m.Go) Destroy(m.Go); if (m.Mesh) Destroy(m.Mesh); men.Remove(key);
            }
        }
        void Dress(JArray standing, JArray list)
        {
            if (standing == null) { if (men.Count > 0) Undress(null); return; }
            foreach (var key in men.Keys.ToList()) if (key >= standing.Count || !(standing[key] is JObject)) Undress(key);
            for (int index = 0; index < standing.Count; index++)
            {
                if (!(standing[index] is JObject man) || !(man["lumps"] is JArray of) || of.Count < 2) { if (men.ContainsKey(index)) Undress(index); continue; }
                var which = of.Select(l => (int)l).ToArray(); if (which.Any(l => l < 0 || l >= lumps.Length || !lumps[l].Root || !lumps[l].Root.gameObject.activeSelf)) continue;
                var centres = which.Select(l => lumps[l].Root.position).ToArray(); var radii = which.Select(l => lumps[l].Shown).ToArray();
                float yaw = (float?)man["yaw"] ?? 0; int authored = (int?)man["authored"] ?? -1;
                string key = string.Join(",", which) + "|" + yaw.ToString("F0") + "|" + authored + "|" + string.Join(",", radii.Select(r => Mathf.RoundToInt(r * 100)));
                men.TryGetValue(index, out var had);
                bool same = had != null && had.Key == key && had.Built.Length == centres.Length && !centres.Where((c, k) => (c - had.Built[k]).sqrMagnitude > .0009f).Any();
                if (same) continue;
                // (Its lumps are still coming to rest in the picture: dress it when they have.)
                if (had != null && had.Key == key) { if (had.Due == 0) had.Due = Time.unscaledTime + .25f; if (Time.unscaledTime < had.Due) continue; }
                Undress(index);
                men[index] = Tailor(index, key, centres, radii, yaw, authored);
            }
        }

        Dressed Tailor(int index, string key, Vector3[] centres, float[] radii, float yaw, int authored)
        {
            var turn = Quaternion.Euler(0, yaw, 0); var back = Quaternion.Inverse(turn); var foot = centres[0];
            var c = centres.Select(p => back * (p - foot)).ToArray(); int top = c.Length - 1, chest = Mathf.Max(0, top - 1);
            // One somebody built three lumps high is dressed like the estate's own.
            bool finery = authored >= 0 || c.Length >= 3; int look = authored >= 0 ? authored : index + 3;
            var cut = new Cut();
            float r = radii[top]; var head = c[top];
            foreach (int side in new[] { -1, 1 }) cut.Ball(0, head + new Vector3(side * .36f, .30f, .88f).normalized * (r * .97f), Mathf.Max(.02f, r * .115f));
            cut.Tube(1, head + new Vector3(0, .02f, .93f) * r, head + new Vector3(0, .02f, .93f) * r + new Vector3(0, -.05f, 1f).normalized * Mathf.Max(.14f, r * 1.05f), r * .16f, 0, 7, false, false);
            for (int a = -2; a <= 2; a++) cut.Ball(0, head + new Vector3(.17f * a, -.38f + .04f * a * a, .86f).normalized * (r * .97f), Mathf.Max(.013f, r * .062f));
            // Buttons and arms on the lump under the head.
            float rc = radii[chest]; var body = c[chest];
            if (chest != top)
            {
                foreach (float lift in new[] { 30f, 2f, -26f }) cut.Ball(0, body + Quaternion.Euler(-lift, 0, 0) * Vector3.forward * (rc * .97f), Mathf.Max(.018f, rc * .08f));
                foreach (int side in new[] { -1, 1 })
                {
                    var from = body + new Vector3(side * .80f, .30f, .05f) * rc; var along = new Vector3(side, .46f + .12f * ((look + side) % 3), .14f).normalized; float reach = rc * 1.45f + .16f;
                    cut.Tube(2, from, from + along * reach, .017f + rc * .022f, .010f, 5, false, true);
                    var fork = from + along * (reach * .66f);
                    cut.Tube(2, fork, fork + new Vector3(side * .5f, 1f, -.32f).normalized * (reach * .30f), .010f, .005f, 4, false, true);
                    cut.Tube(2, fork + along * (reach * .14f), fork + along * (reach * .14f) + new Vector3(side * .9f, -.12f, .55f).normalized * (reach * .22f), .009f, .005f, 4, false, true);
                }
            }
            if (finery)
            {
                // A scarf round the neck, its end hanging down the front.
                float drop = r * .78f, round = Mathf.Sqrt(Mathf.Max(.01f, r * r - drop * drop)) + .035f, thick = Mathf.Max(.03f, r * .19f); var neck = head + Vector3.down * drop;
                cut.Ring(4, neck, round, thick, 14, 6);
                var knot = neck + new Vector3(Mathf.Sin(-.6f) * round, 0, Mathf.Cos(-.6f) * round);
                cut.Tube(4, knot, knot + new Vector3(-.10f, -1f, .22f).normalized * (r * 1.25f), thick * .95f, thick * .7f, 4, true, true);
                var up = new Vector3(look % 2 == 0 ? .12f : -.10f, 1f, -.08f).normalized;
                if (look % 2 == 0)
                {
                    // A tall felt hat with a band.
                    var brim = head + up * (r * .80f);
                    cut.Tube(3, brim, brim + up * (r * .07f), r * .96f, r * .96f, 12, true, true);
                    cut.Tube(3, brim + up * (r * .07f), brim + up * (r * .92f), r * .60f, r * .65f, 12, false, true);
                    cut.Tube(4, brim + up * (r * .07f), brim + up * (r * .25f), r * .625f, r * .635f, 12, false, false);
                }
                else
                {
                    // A knitted cap with a bobble.
                    var rim = head + up * (r * .52f);
                    cut.Tube(5, rim, rim + up * (r * .16f), r * .93f, r * .90f, 12, true, false);
                    cut.Tube(4, rim + up * (r * .16f), rim + up * (r * .44f), r * .86f, r * .70f, 12, false, false);
                    cut.Tube(4, rim + up * (r * .44f), rim + up * (r * .66f), r * .70f, r * .30f, 12, false, true);
                    cut.Ball(5, rim + up * (r * .76f), r * .17f);
                }
            }
            var mesh = cut.Bake("Snowman " + index, out var paints); var go = new GameObject("Snowman's things " + index); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(foot, turn);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var drawn = go.AddComponent<MeshRenderer>();
            drawn.sharedMaterials = paints.Select(p => p == 4 ? accents[((look % accents.Length) + accents.Length) % accents.Length] : trims[p]).ToArray();
            drawn.shadowCastingMode = ShadowCastingMode.On; drawn.receiveShadows = true; drawn.lightProbeUsage = like.lightProbeUsage; drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return new Dressed { Go = go, Mesh = mesh, Key = key, Built = centres };
        }

        // Little solids in a handful of paints, one mesh a snowman.
        sealed class Cut
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly SortedDictionary<int, List<int>> t = new SortedDictionary<int, List<int>>();
            List<int> Of(int paint) { if (!t.TryGetValue(paint, out var list)) t[paint] = list = new List<int>(); return list; }
            void Face(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { var p = b; b = c; c = p; p = nb; nb = nc; nc = p; }
                var list = Of(paint); int k = v.Count; v.Add(a); v.Add(b); v.Add(c); n.Add(na); n.Add(nb); n.Add(nc); list.Add(k); list.Add(k + 1); list.Add(k + 2);
            }
            /// A lump of coal, a bobble: twenty facets.
            internal void Ball(int paint, Vector3 at, float radius)
            {
                float g = (1 + Mathf.Sqrt(5)) / 2;
                var p = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
                int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
                for (int i = 0; i < f.Length; i += 3)
                {
                    Vector3 a = p[f[i]].normalized, b = p[f[i + 1]].normalized, c = p[f[i + 2]].normalized; var flat = (a + b + c).normalized;
                    Face(paint, at + a * radius, at + b * radius, at + c * radius, Vector3.Slerp(flat, a, .5f), Vector3.Slerp(flat, b, .5f), Vector3.Slerp(flat, c, .5f), flat);
                }
            }
            /// A carrot, a twig, a hat: round from one end to the other, each end of its own width.
            internal void Tube(int paint, Vector3 from, Vector3 to, float r0, float r1, int sides, bool capFrom, bool capTo)
            {
                var axis = (to - from).normalized; var across = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized; var other = Vector3.Cross(axis, across);
                float slope = (r0 - r1) / Mathf.Max(.0001f, (to - from).magnitude);
                Vector3 Round(int i) { float a = i * Mathf.PI * 2 / sides; return across * Mathf.Cos(a) + other * Mathf.Sin(a); }
                for (int i = 0; i < sides; i++)
                {
                    Vector3 d0 = Round(i), d1 = Round(i + 1), n0 = (d0 + axis * slope).normalized, n1 = (d1 + axis * slope).normalized, mid = (d0 + d1).normalized;
                    Vector3 a = from + d0 * r0, b = from + d1 * r0, c = to + d1 * r1, d = to + d0 * r1;
                    if (r0 > 0) Face(paint, a, b, c, n0, n1, n1, mid);
                    if (r1 > 0) Face(paint, a, c, d, n0, n1, n0, mid);
                    if (capFrom && r0 > 0) Face(paint, from, a, b, -axis, -axis, -axis, -axis);
                    if (capTo && r1 > 0) Face(paint, to, c, d, axis, axis, axis, axis);
                }
            }
            /// A scarf: a ring lying flat.
            internal void Ring(int paint, Vector3 centre, float radius, float thick, int around, int sides)
            {
                Vector3 At(int i, int j, out Vector3 normal)
                {
                    float a = i * Mathf.PI * 2 / around, b = j * Mathf.PI * 2 / sides; var outward = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    // (Squashed: a scarf is flatter than a tyre.)
                    normal = (outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b)).normalized; return centre + outward * (radius + thick * .75f * Mathf.Cos(b)) + Vector3.up * (thick * Mathf.Sin(b));
                }
                for (int i = 0; i < around; i++) for (int j = 0; j < sides; j++)
                {
                    var a = At(i, j, out var na); var b = At(i + 1, j, out var nb); var c = At(i + 1, j + 1, out var nc); var d = At(i, j + 1, out var nd);
                    Face(paint, a, b, c, na, nb, nc, na + nc); Face(paint, a, c, d, na, nc, nd, na + nc);
                }
            }
            internal Mesh Bake(string name, out int[] paints)
            {
                var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetNormals(n); paints = t.Keys.ToArray(); mesh.subMeshCount = paints.Length;
                for (int i = 0; i < paints.Length; i++) mesh.SetTriangles(t[paints[i]], i, false);
                mesh.RecalculateBounds(); return mesh;
            }
        }

        // ---- packing a snowball
        /// Out of doors, on snow, with empty hands and one's eyes on the ground: the use key packs a snowball.
        internal static bool Use(PlayerController pc, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; var self = instance;
            if (!self || !self.ready || self.hall == null || !pc || !pc.rb || !Camera.main || !NativeCabaretClient.Implements("snow")) return false;
            if (Camera.main.transform.forward.y > -.5f || !self.hall.Snowy(pc.rb.position)) return false;
            var grabber = PhysGrabber.instance; if ((grabber && grabber.grabbed) || NativeProps.InHand >= 0) return false;
            if (Time.unscaledTime < self.nextMake) return false;
            // (When every lump is out the server takes the one that has lain longest with nobody by; it says so when there is none.)
            if (NativeCabaretClient.LastError == "no_snow_left" && Time.unscaledTime - NativeCabaretClient.LastErrorAt < 5f) { hint = "Снега на снежок не осталось: возьмите те, что лежат"; return true; }
            hint = key + "   Слепить снежок";
            if (pressed) { NativeCabaretClient.PropAction(new JObject { { "action", "snow_make" } }); self.nextMake = Time.unscaledTime + 1.6f; }
            return true;
        }
    }
}
