using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The escape as the estate sees it: a snowdrift in the courtyard that stirs, bursts and lets people out, the bell, and the
    // minute in which they are caught or not. Server/src/prison_escape.rs decides all of it; the hole itself is in PrisonHole.cs.
    internal sealed partial class PrisonEscape : MonoBehaviour
    {
        const float Start = 6, Snowed = .55f, Heavy = .96f;
        static PrisonEscape instance;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        // ---- what others ask
        static JObject Way => Prison.State?["escape"] as JObject;
        static JObject Run => Way?["run"] as JObject;
        static JArray Runner(int actor) => Run?["who"]?[actor.ToString()] as JArray;
        /// Outside just now, and not free yet.
        internal static bool Runs(int actor) => Runner(actor) != null;
        /// Nothing says where a fugitive is, no name over him, no trail of lights, no figure in the small estate: only his robe,
        /// his bauble and his breath do. Fugitives know of one another.
        internal static bool Secret(int actor) => Runs(actor) && !Held(actor) && !Runs(CabaretNetwork.Actor);
        /// Caught: held where one stands until the mine closes again.
        internal static bool Held(int actor) => Runner(actor) is JArray r && r.Count > 2 && (ulong)r[2] != 0;
        /// Held on one's feet. First one goes head over heels into the snow, and that is the world's to say, as every tumble.
        internal static bool Stands(int actor) => Held(actor) && (bool?)NativeCabaretClient.PlayerRow(actor)?["tumbling"] != true;
        /// What a fugitive's legs are worth (Jail::pace).
        internal static float Pace
        {
            get
            {
                if (!(Runner(CabaretNetwork.Actor) is JArray r)) return 1;
                double now = Prison.Now;
                return now >= (ulong)r[0] && now < (ulong)r[1] ? Snowed : Heavy;
            }
        }
        internal static bool Allowed => (bool?)Way?["on"] == true;
        internal static bool Used => (bool?)Way?["used"] == true;
        internal static bool Known => Way != null;
        internal static bool Running => Run != null;
        internal static void Allow(bool on) => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_escape" }, { "on", on } } } });
        /// What it costs to be caught out there, for everybody to read (a world that adds nothing says nothing).
        static string Failed => L.T("побег не удался") + (((int?)Way?["adds"] ?? 0) >= 60 ? L.F(" • +{0} мин", (int)Way["adds"] / 60) : "");
        /// The news of an escape's end; false for any other.
        internal static bool Told(string kind, string name)
        {
            if (Way?["fates"] != null && (kind == "fled" || kind == "caught")) return true;   // (told together, Fates)
            if (kind == "fled") NoticeCards.Show(NoticeIcon.Arrive, L.F("{0} — на свободе", name), L.T("побег удался"));
            else if (kind == "caught") NoticeCards.Show(NoticeIcon.Barred, L.F("{0} — снова в тюрьме", name), Failed);
            else return false;
            return true;
        }

        void Awake() => instance = this;
        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (root) Destroy(root);
            foreach (var o in owned) if (o) Destroy(o);
            owned.Clear();
        }

        // ---- how it ended: whoever gets away in the same moment is one card and not twelve
        int fatesSeen; ulong stopSeen; float fateAt = -1; readonly List<(string how, string name)> fates = new List<(string, string)>();
        void Fates(JObject way, bool news)
        {
            var rows = way["fates"] as JArray; int have = rows?.Count ?? 0; if (have < fatesSeen) fatesSeen = have;
            for (; fatesSeen < have; fatesSeen++)
            {
                var r = rows[fatesSeen]; if (!news || (int)r[3] == CabaretNetwork.Actor) continue;
                fates.Add(((string)r[1], (string)r[2])); fateAt = Time.unscaledTime;
            }
            ulong stop = (ulong?)way["stopped"] ?? 0; if (stop != stopSeen) { stopSeen = stop; if (news && stop != 0) NoticeCards.Show(NoticeIcon.Barred, L.T("Побег остановлен"), L.T("ведущий закрыл лаз")); }
            if (fates.Count == 0 || Time.unscaledTime - fateAt < .3f) return;
            foreach (var how in new[] { "caught", "fled" })
            {
                var who = fates.FindAll(f => f.how == how).ConvertAll(f => f.name); if (who.Count == 0) continue;
                string list = string.Join(", ", who.GetRange(0, Mathf.Min(who.Count, 4))) + (who.Count > 4 ? " …" : "");
                if (how == "fled") NoticeCards.Show(NoticeIcon.Arrive, who.Count == 1 ? L.F("{0} — на свободе", who[0]) : L.F("На свободе: {0}", L.N(who.Count, L.T("беглец|беглеца|беглецов"))), who.Count == 1 ? L.T("побег удался") : list);
                else NoticeCards.Show(NoticeIcon.Barred, who.Count == 1 ? L.F("{0} — снова в тюрьме", who[0]) : L.F("Снова в тюрьме: {0}", L.N(who.Count, L.T("беглец|беглеца|беглецов"))), who.Count == 1 ? Failed : list);
            }
            fates.Clear();
        }

        // ---- the drift
        static Vector3 Drift => CabaretPlugin.Origin + new Vector3((float)Prison.WayOut["drift"][0], (float)Prison.WayOut["drift"][1], (float)Prison.WayOut["drift"][2]);
        Transform drift, whole, opened;
        SphereCollider solid;
        ParticleSystem plume, chunks, breath;
        AudioSource boom, bell;
        readonly AudioSource[] calls = new AudioSource[3];
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        bool built;
        void Build()
        {
            built = true;
            drift = new GameObject("Escape drift").transform; drift.SetParent(transform, false); drift.position = Drift;
            float ball = (float)Prison.WayOut["drift_ball"], sunk = (float)Prison.WayOut["drift_sunk"];
            var body = new GameObject("Escape drift collision"); body.transform.SetParent(drift, false); body.transform.localPosition = Vector3.down * sunk;
            solid = body.AddComponent<SphereCollider>(); solid.radius = ball; solid.enabled = false;
            CabaretGround.Mark(solid, transform, global::Materials.Type.Snow);
            var paint = QuestReplaceKit.Lit(new Color(.82f, .89f, .98f), 0, .16f, new Color(.04f, .045f, .055f), owned);
            whole = new GameObject("Drift whole (grey)").transform; whole.SetParent(drift, false);
            QuestReplaceKit.Block(whole, PrimitiveType.Sphere, Vector3.down * sunk, Vector3.one * ball * 2, Quaternion.identity, paint);
            opened = new GameObject("Drift open (grey)").transform; opened.SetParent(drift, false);
            for (int i = 0; i < 11; i++)
            {
                float a = i / 11f * Mathf.PI * 2, r = 1.25f + .18f * Mathf.Sin(i * 2.7f);
                QuestReplaceKit.Block(opened, PrimitiveType.Sphere, new Vector3(Mathf.Sin(a) * r, .02f, Mathf.Cos(a) * r), new Vector3(.95f, .5f + .22f * Mathf.Sin(i * 1.9f), .8f), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0), paint);
            }
            QuestReplaceKit.Block(opened, PrimitiveType.Cylinder, new Vector3(0, .035f, 0), new Vector3(1.1f, .02f, 1.1f), Quaternion.identity, QuestReplaceKit.Lit(new Color(.06f, .045f, .035f), 0, 0, Color.black, owned));
            whole.gameObject.SetActive(false); opened.gameObject.SetActive(false);
            BuildPlume(paint); BuildYard(paint);
            StartCoroutine(Ready());
            if (Packed.Has("PrisonDrift.glb")) StartCoroutine(Sculpted());
            boom = Voice("Escape burst", 6, 95); bell = Voice("Escape bell", 30, 400); bell.spatialBlend = .35f;
            for (int i = 0; i < calls.Length; i++) calls[i] = Voice("Escape call", 3, 45);
        }
        /// What the burst needs, a piece a frame while there is time: the moment itself must not stutter.
        System.Collections.IEnumerator Ready()
        {
            yield return null;
            Clip("prison-burst", () => QuestReplaceKit.Rumble); yield return null;
            Clip("prison-alarm", Whistle); yield return null;
            Clip("prison-whistle-1", Whistle); yield return null;
            Clip("prison-hatch-bang", () => QuestReplaceKit.Slam); yield return null;
            Clip("prison-ride-crash", () => QuestReplaceKit.Rumble); yield return null;
            if (!root) Screen();
        }
        /// The drift as the art has made it, in place of the grey one: its sheet is the shade of its hollows, its colour the yard's own snow.
        System.Collections.IEnumerator Sculpted()
        {
            var reading = HallWork.Run(9, () => Prison.Read("PrisonDrift.glb"));
            while (!reading.IsCompleted) yield return null;
            if (reading.IsFaulted) { Debug.LogWarning("[Starlight Cabaret] Escape drift: " + reading.Exception?.InnerException?.Message); yield break; }
            var (g, pictures) = reading.Result;
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "Escape drift", filterMode = FilterMode.Trilinear, anisoLevel = 6, wrapMode = TextureWrapMode.Clamp }; owned.Add(picture);
            if (pictures[0] != null) WorkerTexture.Fill(picture, pictures[0]); else HallPictures.Load(picture, g.ImageBytes(g.Document["images"][0]), true);
            yield return null;
            var snow = QuestReplaceKit.Lit((NightLevels.PackedSnow * 1.45f).gamma, 0, .12f, Color.black, owned); snow.mainTexture = picture;
            var lumps = new List<Mesh>();
            foreach (var node in (JArray)g.Document["nodes"])
            {
                if (node["mesh"] == null) continue;
                string name = (string)node["name"]; var shape = new Mesh { name = name }; owned.Add(shape); g.FillMesh(shape, (int)node["mesh"], false);
                if (name.StartsWith("Drift.chunk", StringComparison.Ordinal))
                {
                    // One size for all: the cloud gives each its own.
                    var at = shape.vertices; float r = shape.bounds.extents.magnitude; for (int i = 0; i < at.Length; i++) at[i] *= .82f / r; shape.vertices = at; shape.RecalculateBounds(); lumps.Add(shape); continue;
                }
                var home = name == "Drift.whole" ? whole : name == "Drift.open" ? opened : null; if (!home) continue;
                foreach (Transform grey in home) Destroy(grey.gameObject);
                var part = new GameObject(name); part.transform.SetParent(home, false); part.AddComponent<MeshFilter>().sharedMesh = shape;
                var drawn = part.AddComponent<MeshRenderer>(); drawn.sharedMaterial = snow; drawn.shadowCastingMode = ShadowCastingMode.On; drawn.receiveShadows = true;
                yield return null;
            }
            if (lumps.Count > 0) { var cloud = chunks.GetComponent<ParticleSystemRenderer>(); cloud.SetMeshes(lumps.GetRange(0, Mathf.Min(4, lumps.Count)).ToArray()); cloud.sharedMaterial = snow; }
        }
        AudioClip Whistle() => EventFoley.Effect("whistle", owned);
        AudioSource Voice(string name, float near, float far)
        {
            var go = new GameObject(name); go.transform.SetParent(drift, false); go.transform.localPosition = Vector3.up;
            var s = go.AddMapSound(); s.spatialBlend = 1; s.dopplerLevel = 0; s.minDistance = near; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear; s.playOnAwake = false;
            return s;
        }
        AudioClip Clip(string name, Func<AudioClip> like)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            c = typeof(EventFoley).Assembly.GetManifestResourceInfo("CabaretAudio.foley-" + name + ".wav") != null ? EventFoley.Effect(name, owned) : like();
            return clips[name] = c;
        }
        /// The bauble's sounds are made for one's own ankle; across the yard they have to carry.
        AudioClip Tinkle()
        {
            string name = "prison-bauble-" + UnityEngine.Random.Range(1, 6), key = name + " far"; if (clips.TryGetValue(key, out var made)) return made;
            var near = Clip(name, Whistle); var data = new float[near.samples * near.channels]; if (!near.GetData(data, 0)) return clips[key] = near;
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i] * 5, -.9f, .9f);
            var far = AudioClip.Create(key, near.samples, near.channels, near.frequency, false); far.SetData(data, 0); owned.Add(far); return clips[key] = far;
        }
        // Two clouds of the burst's own: powder thrown as high as a house, and lumps of packed snow that rain down.
        void BuildPlume(Material packed)
        {
            var soft = new Texture2D(48, 48, TextureFormat.RGBA32, true) { name = "Escape powder", wrapMode = TextureWrapMode.Clamp }; owned.Add(soft);
            for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++)
            {
                float d = Mathf.Clamp01(1 - new Vector2(x - 23.5f, y - 23.5f).magnitude / 23.5f), grain = .72f + .4f * Mathf.PerlinNoise(x * .17f + 3, y * .17f + 9);
                soft.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(d * d * (3 - 2 * d) * grain)));
            }
            soft.Apply(true, true);
            var paint = new Material(Shader.Find("Sprites/Default")) { name = "Escape powder", mainTexture = soft }; owned.Add(paint);
            ParticleSystem Cloud(string name, Material m, int most, float gravity)
            {
                var go = new GameObject(name); go.transform.SetParent(drift, false);
                var s = go.AddComponent<ParticleSystem>(); s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = s.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = most; main.startSpeed = 0; main.gravityModifier = gravity; main.playOnAwake = true; main.loop = true; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // (it goes up while whoever flies out of it is still elsewhere)
                var emission = s.emission; emission.enabled = false; var shape = s.shape; shape.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off;
                return s;
            }
            plume = Cloud("Escape plume", paint, 760, .32f);
            var fade = plume.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.9f, 0), new GradientAlphaKey(.75f, .25f), new GradientAlphaKey(.3f, .65f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var grow = plume.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .5f, 1, 2.1f));
            var slow = plume.limitVelocityOverLifetime; slow.enabled = true; slow.drag = 1.9f; slow.limit = 40;
            var turn = plume.rotationOverLifetime; turn.enabled = true; turn.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            // Breath hangs in the cold, opens out and drifts away with the little wind there is: out from behind whatever hides one.
            breath = Cloud("Escape breath", paint, 160, -.018f);
            var fades = breath.colorOverLifetime; fades.enabled = true; var gone = new Gradient(); gone.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.6f, .5f), new GradientAlphaKey(0, 1) }); fades.color = gone;
            var opens = breath.sizeOverLifetime; opens.enabled = true; opens.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .35f, 1, 2.4f));
            var hangs = breath.limitVelocityOverLifetime; hangs.enabled = true; hangs.drag = 1.1f; hangs.limit = 10;
            var drifts = breath.velocityOverLifetime; drifts.enabled = true; drifts.space = ParticleSystemSimulationSpace.World; drifts.x = new ParticleSystem.MinMaxCurve(.30f); drifts.y = new ParticleSystem.MinMaxCurve(.10f); drifts.z = new ParticleSystem.MinMaxCurve(-.16f);
            var rolls = breath.rotationOverLifetime; rolls.enabled = true; rolls.z = new ParticleSystem.MinMaxCurve(-.4f, .4f);
            chunks = Cloud("Escape chunks", packed, 160, 1.15f);
            var rr = chunks.GetComponent<ParticleSystemRenderer>(); rr.renderMode = ParticleSystemRenderMode.Mesh; rr.SetMeshes(new[] { Clod(1), Clod(2), Clod(3) }); rr.alignment = ParticleSystemRenderSpace.World; rr.receiveShadows = true;
            var cm = chunks.main; cm.startRotation3D = true;
            var hit = chunks.collision; hit.enabled = true; hit.type = ParticleSystemCollisionType.World; hit.bounce = .16f; hit.dampen = .5f; hit.quality = ParticleSystemCollisionQuality.Medium; hit.collidesWith = 1; hit.radiusScale = .6f;
            var spin = chunks.rotationBySpeed; spin.enabled = true; spin.separateAxes = true; spin.range = new Vector2(0, 7);
            spin.x = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 8)); spin.y = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 5)); spin.z = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, 7));
            var small = chunks.sizeOverLifetime; small.enabled = true; small.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.8f, 1), new Keyframe(1, 0)));
        }
        /// A lump of packed snow: a ball of 80 facets, knocked about.
        Mesh Clod(int seed)
        {
            var random = new System.Random(seed * 977); float Off(float by) => ((float)random.NextDouble() * 2 - 1) * by;
            float g = (1 + Mathf.Sqrt(5)) / 2; var at = new List<Vector3> { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            var faces = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int i = 0; i < at.Count; i++) at[i] = at[i].normalized * (.5f + Off(.10f)) + new Vector3(Off(.05f), Off(.05f), Off(.05f));
            var middles = new Dictionary<(int, int), int>(); var fine = new List<int>();
            int Middle(int a, int b) { var k = a < b ? (a, b) : (b, a); if (middles.TryGetValue(k, out int m)) return m; at.Add(((at[a] + at[b]) / 2).normalized * (.47f + Off(.07f))); return middles[k] = at.Count - 1; }
            for (int i = 0; i < faces.Count; i += 3) { int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a); fine.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }); }
            // Facets with corners of their own: broken snow has edges.
            var flat = new Vector3[fine.Count]; var order = new int[fine.Count]; for (int i = 0; i < fine.Count; i++) { flat[i] = at[fine[i]]; order[i] = i; }
            var mesh = new Mesh { name = "Clod " + seed, vertices = flat, uv = new Vector2[flat.Length], triangles = order }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
            return mesh;
        }
        static Vector3 Any(float by) => UnityEngine.Random.insideUnitSphere * by;
        void Plume(Vector3 at, Vector3 way, int count, float pace, float size, float life, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                var to = (way + Any(.42f)).normalized * pace * UnityEngine.Random.Range(.25f, 1.1f); float tone = UnityEngine.Random.Range(.80f, 1f);
                plume.Emit(new ParticleSystem.EmitParams { position = at + Any(.55f), velocity = to, startSize = size * UnityEngine.Random.Range(.5f, 1.3f), startLifetime = life * UnityEngine.Random.Range(.6f, 1.25f), startColor = new Color(tone * .93f, tone * .97f, tone, alpha * UnityEngine.Random.Range(.5f, 1)), rotation = UnityEngine.Random.Range(0, 360f) }, 1);
            }
        }
        void Glitter(Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
                plume.Emit(new ParticleSystem.EmitParams { position = at + new Vector3(UnityEngine.Random.Range(-2.6f, 2.6f), UnityEngine.Random.Range(.4f, 5.5f), UnityEngine.Random.Range(-3.4f, 2.2f)), velocity = Any(1.6f) + Vector3.up * UnityEngine.Random.Range(1f, 5), startSize = UnityEngine.Random.Range(.022f, .075f), startLifetime = UnityEngine.Random.Range(1.6f, 4), startColor = new Color(.95f, .98f, 1, 1) }, 1);
        }
        void Chunks(Vector3 at, int count, float pace)
        {
            for (int i = 0; i < count; i++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2, r = UnityEngine.Random.Range(.75f, 1.5f);
                chunks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(Mathf.Sin(a), .3f, Mathf.Cos(a)) * r, velocity = new Vector3(Mathf.Sin(a) * UnityEngine.Random.Range(1f, 4), pace * UnityEngine.Random.Range(.45f, 1.1f), Mathf.Cos(a) * UnityEngine.Random.Range(1f, 4)),
                    startSize3D = new Vector3(UnityEngine.Random.Range(.7f, 1.2f), UnityEngine.Random.Range(.6f, 1f), UnityEngine.Random.Range(.7f, 1.2f)) * (.07f + .30f * Mathf.Pow(UnityEngine.Random.value, 2.4f)), startLifetime = UnityEngine.Random.Range(3.5f, 7), startColor = Color.white, rotation3D = Any(180)
                }, 1);
            }
        }

        // ---- every frame
        ulong ranFrom, seenFrom; float whiteAt = -9, bannerFrom = -9, bannerUntil = -9, stirred, slideAt; string banner; bool first = true, wasMine, wasOpen;
        readonly Dictionary<int, float> grabbing = new Dictionary<int, float>();
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        readonly HashSet<int> caught = new HashSet<int>(); readonly HashSet<int> slowed = new HashSet<int>();
        void Update()
        {
            var way = Way;
            if (way == null) { if (built && drift.gameObject.activeSelf) drift.gameObject.SetActive(false); first = true; Minute(null, 0, 0); return; }
            bool lies = (bool?)way["drift"] == true, burst = (bool?)way["used"] == true; Fates(way, !first);
            if (!built) { if (!lies && !burst) { first = false; return; } Build(); }
            if (!drift.gameObject.activeSelf) drift.gameObject.SetActive(true);
            if (solid.enabled != lies) solid.enabled = lies;
            if (whole.gameObject.activeSelf != lies) whole.gameObject.SetActive(lies);
            bool stone = Prison.WayNow <= 0; if (opened.gameObject.activeSelf != (burst && stone)) opened.gameObject.SetActive(burst && stone);
            double now = Prison.Now; float hz = NativeCabaretClient.TickHz, t = Time.time;
            Stirs(stone ? (ulong?)way["gather"] ?? 0 : 0, now, hz, t); Yard(way, burst, now, hz, t);

            var run = way["run"] as JObject; ulong from = (ulong?)run?["from"] ?? 0;
            if (from != 0 && from != ranFrom)
            {
                ranFrom = from; caught.Clear(); slowed.Clear(); grabbing.Clear();
                // Who comes in the middle of it hears of it, but the snow has long come down.
                if (!first || (now - from) / hz < 2) Bursts(Runs(CabaretNetwork.Actor), run["who"] as JObject);
                else Say(L.T("ПОБЕГ!"), 2.5f);
            }
            first = false;
            bool mine = Runs(CabaretNetwork.Actor);
            if (run?["who"] is JObject who) foreach (var pair in who) if (int.TryParse(pair.Key, out int actor) && pair.Value is JArray r) { Runners(actor, r, now); if ((ulong)r[2] == 0) Betrays(actor, (float)((now - from) / hz), t); }
            if (wasMine && !mine && !Prison.Sentence(CabaretNetwork.Actor, out _, out _) && from != 0 | ranFrom != 0) { Say(L.T("СВОБОДА!"), 2.6f); Call("whistle", Whistle, Me(), .5f, 1.2f); }
            wasMine = mine;
            // By the two other ways one is still in the dark when the bell goes: the snow is before one's eyes when one is out.
            bool still = mine && Runner(CabaretNetwork.Actor) is JArray own && own.Count > 4 && (int)own[4] != 0; if (outYet && mine && !still) ComesOut(); outYet = still;
            if (titleAt > 0 && Time.unscaledTime >= titleAt) { titleAt = 0; Say(L.T("ПОБЕГ!"), 2.6f); }
            Minute(run, now, hz);
            // Snow comes off whoever has just flown out of it.
            float since = Time.unscaledTime - whiteAt;
            if (since < 1.5f && Camera.main && t > slideAt) { slideAt = t + .03f; var eye = Camera.main.transform; for (int i = 0; i < 4; i++) plume.Emit(new ParticleSystem.EmitParams { position = eye.position + eye.forward * UnityEngine.Random.Range(.9f, 2.6f) + Any(1.1f) + Vector3.up * .5f, velocity = Any(1.1f) + Vector3.up * UnityEngine.Random.Range(-.5f, 2f), startSize = i == 0 ? UnityEngine.Random.Range(.16f, .4f) : UnityEngine.Random.Range(.015f, .05f), startLifetime = UnityEngine.Random.Range(.7f, 1.6f), startColor = new Color(.95f, .98f, 1, (i == 0 ? .5f : 1) * (1 - since / 1.5f)) }, 1); }
        }
        static Vector3 Me() => Camera.main ? Camera.main.transform.position : Drift;
        void Say(string what, float seconds) { if (!root) Screen(); banner = what; bannerFrom = Time.unscaledTime; bannerUntil = bannerFrom + seconds; big.text = what; }

        /// Somebody is under it: now and then it settles, a little snow slides, breath steams out. Who watches can tell.
        void Stirs(ulong gather, double now, float hz, float t)
        {
            if (gather == 0 || !whole.gameObject.activeSelf) { whole.localPosition = Vector3.zero; return; }
            float near = 1 - Mathf.Clamp01((float)((gather - now) / hz) / 6);
            whole.localPosition = new Vector3(Mathf.Sin(t * 43), Mathf.Abs(Mathf.Sin(t * 37)), Mathf.Sin(t * 51)) * .012f * near * near;
            if (t < stirred) return;
            stirred = t + Mathf.Lerp(.9f, .12f, near);
            Plume(Drift + Vector3.up * .95f, Vector3.up, 1 + (int)(3 * near), .7f + near, .16f + .14f * near, 1.4f, .35f);
        }
        void Bursts(bool mine, JObject who)
        {
            // (By the cart the trucks run at the doors first: the word comes when these fly open.)
            if (Prison.WayNow > 0) { Opens(); titleAt = Time.unscaledTime + (Prison.WayNow == 2 ? PrisonRules.Under.Doors : 0); return; }
            var at = Drift + Vector3.up * .5f;
            Plume(at, Vector3.up, 150, 13, .85f, 2.9f, .85f); Plume(at, Vector3.up * .6f, 90, 7, 1.1f, 3.6f, .7f);
            for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2; Plume(at + new Vector3(Mathf.Sin(a), -.2f, Mathf.Cos(a)) * 1.1f, new Vector3(Mathf.Sin(a), .28f, Mathf.Cos(a)), 2, 6.5f, .8f, 2.2f, .6f); }
            Chunks(at, 70, 10);
            // A jet that overtakes whoever flies out of it, and what hangs in the air after it and comes down glittering.
            Plume(at, Vector3.up, 46, 24, .6f, 2.4f, .8f); Glitter(at, 190);
            boom.clip = Clip("prison-burst", () => QuestReplaceKit.Rumble); boom.volume = 1; boom.Play();
            bell.clip = Clip("prison-alarm", Whistle); bell.volume = .8f; bell.PlayDelayed(.9f);
            try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.ShakeDistance(9, 3, 30, at, .25f); } catch (Exception) { }
            Say(L.T("ПОБЕГ!"), 2.6f);
            if (mine) whiteAt = Time.unscaledTime;
        }
        void Runners(int actor, JArray r, double now)
        {
            if (r.Count < 4) return;
            if (EveningTrail.Goal == actor && Secret(actor)) EveningTrail.Stop("");
            if (now >= (ulong)r[0] && now < (ulong)r[1]) { if (slowed.Add(actor) && Where(actor) is Vector3 hitAt) Plume(hitAt + Vector3.down * .6f, Vector3.up * .3f, 10, 1.6f, .34f, 1.1f, .6f); } else slowed.Remove(actor);
            if ((ulong)r[2] == 0) Touches(actor, now);
            if ((ulong)r[2] == 0 || caught.Contains(actor)) return;
            int by = (int)r[3];
            // The world has stopped them; the whistle waits for the hand on the shoulder, which on this screen may still be on its way.
            if (!grabbing.TryGetValue(actor, out float since)) grabbing[actor] = since = Time.time;
            if (Time.time - since < .4f && Where(actor) is Vector3 one && Where(by) is Vector3 two && Flat(one - two) > 1.15f) return;
            caught.Add(actor); grabbing.Remove(actor);
            if (Where(actor) is Vector3 at)
            {
                Plume(at + Vector3.down * .5f, Vector3.up * .4f, 34, 3, .5f, 1.6f, .7f);
                Call("prison-whistle-1", Whistle, at, .8f, 1);
            }
            if (actor == CabaretNetwork.Actor) Say(L.T("ПОЙМАН!"), 1.7f);
            else if (by == CabaretNetwork.Actor) Say(L.T("ЕСТЬ!"), 1.4f);
        }
        // ---- a touch: the two bodies meet on this screen. The world has them elsewhere by a moment, and looks whether it can be.
        const float Body = .82f;
        readonly Dictionary<int, float> claimed = new Dictionary<int, float>();
        void Touches(int actor, double now)
        {
            if (actor == CabaretNetwork.Actor || Runs(CabaretNetwork.Actor) || !(Run is JObject run) || now < (ulong)run["start"] || now >= (ulong)run["until"]) return;
            if (claimed.TryGetValue(actor, out float at) && Time.time - at < .12f) return;
            var body = PlayerController.instance ? PlayerController.instance.rb : null; var guest = NativeCabaretClient.FindGuest(actor); if (!body || !guest) return;
            var off = guest.position - body.position; if (Flat(off) > Body || Mathf.Abs(off.y) > 1.5f) return;
            claimed[actor] = Time.time;
            NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_work" }, { "k", new JObject { { "op", "catch" }, { "who", actor } } } } } });
        }

        // ---- what gives them away
        /// Nobody wins by standing behind a tree: the bauble on the chain tinkles and the breath steams, now and then at first,
        /// more and more often and further off towards the end. Whoever runs hears that they are heard.
        const float Seldom = 7.5f, Often = 1.9f, Near = 11, Far = 36;
        readonly Dictionary<int, float> betrayed = new Dictionary<int, float>();
        readonly AudioSource[] tinkles = new AudioSource[4]; int tinkling;
        void Betrays(int actor, float since, float t)
        {
            if (since < Start) { betrayed[actor] = t + 1 + Mathf.Abs(actor * .37f) % 2; return; }
            if (betrayed.TryGetValue(actor, out float due) && t < due) return;
            float late = Mathf.Clamp01((since - Start) / (60 - Start)), far = Mathf.Lerp(Near, Far, late * late); bool mine = actor == CabaretNetwork.Actor;
            betrayed[actor] = t + Mathf.Lerp(Seldom, Often, late) * UnityEngine.Random.Range(.8f, 1.2f);
            if (!(Where(actor) is Vector3 at) || !Camera.main) return;
            float off = (at - Camera.main.transform.position).magnitude;
            if (off < 60)
            {
                var guest = mine ? null : NativeCabaretClient.FindGuest(actor); var way = guest ? guest.forward : Camera.main.transform.forward; way.y = 0;
                // Before one's own eyes only a wisp, lower down.
                Breathes(at + way.normalized * (mine ? .55f : .30f) + Vector3.down * (mine ? .3f : .02f), way.normalized, mine ? 2 : 10 + (int)(6 * late), mine ? .15f : .34f + .16f * late, mine ? 1.2f : 2.6f + 1.1f * late, mine ? .10f : .62f + .28f * late);
            }
            if (off > far) return;
            var s = tinkles[tinkling = (tinkling + 1) % tinkles.Length]; if (!s) s = tinkles[tinkling] = Voice("Escape bauble", 2, Far);
            s.transform.position = at + Vector3.down * 1.1f; s.maxDistance = far; s.clip = Tinkle(); s.volume = mine ? .3f : .6f + .4f * late; s.pitch = UnityEngine.Random.Range(.96f, 1.05f); s.Play();
        }
        void Breathes(Vector3 at, Vector3 way, int count, float size, float life, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                float k = i / (float)count;
                breath.Emit(new ParticleSystem.EmitParams { position = at + Any(.05f), velocity = (way + Any(.25f) + Vector3.up * .25f) * (1.3f - .8f * k), startSize = size * UnityEngine.Random.Range(.7f, 1.2f), startLifetime = life * UnityEngine.Random.Range(.75f, 1.15f), startColor = new Color(.88f, .94f, 1, alpha * UnityEngine.Random.Range(.6f, 1)), rotation = UnityEngine.Random.Range(0, 360f) }, 1);
            }
        }
        static Vector3? Where(int actor)
        {
            if (actor == CabaretNetwork.Actor) return Camera.main ? Camera.main.transform.position : (Vector3?)null;
            var guest = NativeCabaretClient.FindGuest(actor); return guest ? guest.position + Vector3.up * .8f : (Vector3?)null;
        }
        int calling;
        void Call(string name, Func<AudioClip> like, Vector3 at, float loud, float pitch)
        {
            if (!built) Build();
            var s = calls[calling = (calling + 1) % calls.Length]; s.transform.position = at; s.clip = Clip(name, like); s.volume = loud; s.pitch = pitch; s.Play();
        }

        // ---- on the screen: the snow one flies out of, and how much of the minute is left
        GameObject root; Image white; TextMeshProUGUI clock, big, where; CanvasGroup clockGroup; int shownLeft = -1; string shownText = "";
        void Screen()
        {
            root = new GameObject("Escape minute", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)) { layer = 5 };
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 43;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 1;
            var sheet = new GameObject("Snow in the eyes", typeof(RectTransform)) { layer = 5 }; sheet.transform.SetParent(root.transform, false);
            var r = (RectTransform)sheet.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero;
            white = sheet.AddComponent<Image>(); white.raycastTarget = false; white.color = Color.clear;
            var go = new GameObject("Left", typeof(RectTransform), typeof(CanvasGroup)) { layer = 5 }; go.transform.SetParent(root.transform, false); clockGroup = go.GetComponent<CanvasGroup>(); clockGroup.alpha = 0;
            var c = (RectTransform)go.transform; c.anchorMin = c.anchorMax = c.pivot = new Vector2(.5f, 1); c.anchoredPosition = new Vector2(0, -26); c.sizeDelta = new Vector2(600, 46);
            clock = go.AddComponent<TextMeshProUGUI>(); var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            if (sample) { clock.font = DjHud.Alphabet(sample.font); clock.fontSharedMaterial = sample.fontSharedMaterial; }
            clock.fontSize = 32; clock.fontStyle = FontStyles.Bold; clock.alignment = TextAlignmentOptions.Center; clock.raycastTarget = false; clock.richText = true; clock.textWrappingMode = TextWrappingModes.NoWrap;
            var line = new GameObject("Where", typeof(RectTransform)) { layer = 5 }; line.transform.SetParent(go.transform, false);
            var l = (RectTransform)line.transform; l.anchorMin = l.anchorMax = l.pivot = new Vector2(.5f, 1); l.anchoredPosition = new Vector2(0, -40); l.sizeDelta = new Vector2(900, 30);
            where = line.AddComponent<TextMeshProUGUI>(); if (sample) { where.font = clock.font; where.fontSharedMaterial = clock.fontSharedMaterial; }
            where.fontSize = 25; where.alignment = TextAlignmentOptions.Center; where.raycastTarget = false; where.textWrappingMode = TextWrappingModes.NoWrap; where.color = Color.clear;
            var word = new GameObject("Word", typeof(RectTransform)) { layer = 5 }; word.transform.SetParent(root.transform, false);
            var w = (RectTransform)word.transform; w.anchorMin = w.anchorMax = w.pivot = new Vector2(.5f, .5f); w.anchoredPosition = new Vector2(0, 150); w.sizeDelta = new Vector2(1000, 120);
            big = word.AddComponent<TextMeshProUGUI>(); if (sample) { big.font = clock.font; big.fontSharedMaterial = clock.fontSharedMaterial; }
            big.fontSize = 92; big.fontStyle = FontStyles.Bold; big.characterSpacing = 6; big.alignment = TextAlignmentOptions.Center; big.raycastTarget = false; big.textWrappingMode = TextWrappingModes.NoWrap; big.color = Color.clear;
        }
        void Minute(JObject run, double now, float hz)
        {
            bool shown = run != null; float blind = Time.unscaledTime - whiteAt;
            if (!root) { if (!shown) return; Screen(); }
            float cover = blind < .10f ? 1 : Mathf.Pow(Mathf.Clamp01(1 - (blind - .10f) / .55f), 1.6f);
            white.color = new Color(.90f, .95f, 1, cover); if (white.enabled != cover > .003f) white.enabled = cover > .003f;
            float word = Time.unscaledTime - bannerFrom, ends = bannerUntil - Time.unscaledTime; bool said = ends > 0;
            if (big.enabled != said) big.enabled = said;
            if (said) { float pop = Mathf.Clamp01(word / .16f), shown_ = pop * Mathf.Clamp01(ends / .35f); big.rectTransform.localScale = Vector3.one * (1.9f - .9f * (1 - (1 - pop) * (1 - pop)) + .02f * word); var gold = DeskKit.Gold; gold.a = shown_; big.color = gold; }
            // Whoever sits in a room, a ride or the mine reads the word once and is left in peace.
            bool mine = Runs(CabaretNetwork.Actor); var row = shown ? NativeCabaretClient.PlayerRow(CabaretNetwork.Actor) : null; bool part = mine || row != null && row["wing"]?.Type != JTokenType.Integer && Camera.main && !Prison.Contains(Camera.main.transform.position);
            // (A fugitive's own train with the sentence on it draws away first.)
            bool leaves = mine && (now - (ulong)run["from"]) / hz < 2.8;
            clockGroup.alpha = Mathf.MoveTowards(clockGroup.alpha, shown && part && !leaves && !QuestConsole.DeskOpen ? 1 : 0, Time.unscaledDeltaTime * 4);
            if (!shown) return;
            // Where to and what for, for as long as it takes to reach the door.
            float told = (float)((now - (ulong)run["from"]) / hz), tone = mine ? 0 : Mathf.Clamp01((told - .8f) / .4f) * Mathf.Clamp01((10 - told) / .8f); var pale = new Color(.93f, .95f, 1, tone);
            if (tone > 0 && where.text != Whither) where.text = Whither; where.color = pale; if (where.enabled != tone > 0) where.enabled = tone > 0;
            float left = Mathf.Max(0, (float)(((ulong)run["until"] - now) / hz)); int second = Mathf.CeilToInt(left), out_ = (run["who"] as JObject)?.Count ?? 0;
            string text = PrisonRules.Clock(left) + (Runs(CabaretNetwork.Actor) ? "" : "   " + L.N(out_, L.T("беглец|беглеца|беглецов")));
            if (text != shownText) { shownText = text; clock.text = text; }
            clock.color = second <= 10 ? Color.Lerp(DeskKit.Gold, new Color(1, .35f, .2f), .5f + .5f * Mathf.Cos(Time.time * 9)) : DeskKit.Gold;
            if (second <= 10 && second != shownLeft && second > 0 && Runs(CabaretNetwork.Actor)) Call("tick", () => QuestReplaceKit.Tick, Me(), .35f, second % 2 == 0 ? 1 : .88f);
            shownLeft = second;
        }
    }
}
