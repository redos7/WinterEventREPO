using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The coal mine under the estate, where a host sends people for a few minutes. Server/src/prison.rs says who is inside and
    // for how long, prison_work.rs what is dug, thrown, knocked and cracked there; this draws it and asks for what one does.
    // Nothing of it is drawn for a camera that is not in it. Places are counted from the middle of the mine's floor.
    internal sealed partial class Prison : MonoBehaviour
    {
        internal static readonly Vector3 Centre = new Vector3(278, 0, 12);
        static Prison instance;
        readonly List<Object> owned = new List<Object>();
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        readonly Dictionary<string, (Mesh mesh, Material paint)> props = new Dictionary<string, (Mesh, Material)>();
        JObject plan;
        Transform place, room;
        PrisonGuard guard;
        PrisonMouse mouse;
        bool loading, ready, failed;
        float seenAt = -9, seenSince = -9;

        internal static bool Known => NativeCabaretClient.Implements("jail");
        internal static JObject State => Known ? NativeCabaretClient.World?["jail"] as JObject : null;
        internal static Vector3 Middle => CabaretPlugin.Origin + Centre;
        internal static bool Contains(Vector3 world)
        {
            var p = world - Middle;
            return p.x > -15.6f && p.x < 9.5f && Mathf.Abs(p.z) < 8.5f && p.y > -3 && p.y < 9 || p.y <= -3 && p.y > -20 && p.x > -24 && p.x < 28 && Mathf.Abs(p.z) < 8.5f;
        }
        /// For the checks: what is loaded and drawn.
        internal static bool Ready => instance && instance.ready;
        internal static bool Drawn => instance && instance.room && instance.room.gameObject.activeSelf;
        /// When somebody's sentence ends and how long it was, in ticks; false for whoever is not inside.
        internal static bool Sentence(int actor, out ulong until, out ulong total)
        {
            until = total = 0;
            if (!(State?["inside"]?[actor.ToString()] is JArray row) || row.Count < 2) return false;
            until = (ulong)row[0]; total = (ulong)row[1];
            return true;
        }
        /// (2.37) Of one's own accord: in for five minutes, and out when one likes.
        internal const int OwnMinutes = 5;
        internal static bool OwnKnown => NativeCabaretClient.Implements("jail_self");
        internal static bool Own(int actor) => State?["inside"]?[actor.ToString()] is JArray row && row.Count > 2 && (bool)row[2];
        internal static bool Sits(int actor) => Sentence(actor, out _, out _);
        internal static void GoIn() => NativeCabaretClient.AnyAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_me" }, { "seconds", OwnMinutes * 60 } } } });
        internal static void GoOut() => NativeCabaretClient.AnyAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "jail_out" } } } });
        /// What a number one past the last quest room is called.
        internal static string Title(JToken wing)
            => Known && wing != null && wing.Type == JTokenType.Integer && (int)wing == ((NativeCabaretClient.QuestDefs?["rooms"] as JArray)?.Count ?? -1) ? L.T("Тюрьма") : null;

        void Awake() => instance = this;
        void Start()
        {
            try
            {
                using var stream = typeof(Prison).Assembly.GetManifestResourceStream("Prison.plan");
                using var file = new StreamReader(stream);
                plan = JObject.Parse(file.ReadToEnd());
                place = new GameObject("Mine").transform;
                place.SetParent(transform, false);
                place.localPosition = Centre;
                BuildWalls();
                BuildRail();
                gameObject.AddComponent<PrisonEscape>();
                Camera.onPreCull += Cull;
            }
            catch (Exception e) { failed = true; Debug.LogWarning("[Starlight Cabaret] Prison unavailable: " + e); }
        }
        void OnDestroy()
        {
            Camera.onPreCull -= Cull;
            foreach (var pair in fars) if (pair.Key && pair.Key.farClipPlane == Farthest) pair.Key.farClipPlane = pair.Value;
            if (instance == this) instance = null;
            foreach (var o in owned) if (o) Destroy(o);
            owned.Clear();
        }
        const float Farthest = 46;
        readonly Dictionary<Camera, float> fars = new Dictionary<Camera, float>();
        void Cull(Camera cam)
        {
            if (!room || !cam) return;
            // Other cameras (the HUD's, the avatar's) stand elsewhere and draw every frame: they must not put the room out.
            bool here = Contains(cam.transform.position);
            if (here) seenAt = Time.unscaledTime;
            // The whole estate lies behind the rock, 278 m off, and was drawn whenever one looked that way: from in here one sees
            // as far as the mine goes.
            if (here && !cam.orthographic && cam.farClipPlane > Farthest) { fars[cam] = cam.farClipPlane; cam.farClipPlane = Farthest; }
            else if (!here && fars.TryGetValue(cam, out float far)) { fars.Remove(cam); if (cam.farClipPlane == Farthest) cam.farClipPlane = far; }
            bool wanted = Time.unscaledTime - seenAt < .5f;
            if (room.gameObject.activeSelf != wanted) { room.gameObject.SetActive(wanted); if (wanted) seenSince = Time.time; }
        }

        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);
        // The server's own boxes, there before the pictures are: whoever is sent here stands on something at once.
        void BuildWalls()
        {
            var walls = new GameObject("Mine walls").transform;
            walls.SetParent(place, false);
            var rows = HoleIn((JArray)plan["solids"]);
            BuildPassage(walls);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var part = new GameObject("Mine box " + i);
                part.transform.SetParent(walls, false);
                part.transform.localPosition = V(row);
                var box = part.AddComponent<BoxCollider>();
                box.size = new Vector3((float)row[3], (float)row[4], (float)row[5]);
                bool wood = (float)row[1] < 1.7f && (float)row[4] < 1.2f || (float)row[3] < .3f && (float)row[5] < .3f;
                CabaretGround.Mark(box, transform, wood ? global::Materials.Type.Wood : i == Bars ? global::Materials.Type.Metal : global::Materials.Type.Gravel);
            }
        }
        const int Bars = 6;

        // ---- loading: read and unpacked on workers, put up a piece a frame
        sealed class Ahead
        {
            internal readonly List<(StaticGltf model, Dictionary<int, WorkerTexture.Prepared> pictures)> Files = new List<(StaticGltf, Dictionary<int, WorkerTexture.Prepared>)>();
            internal PrisonFigure.Read Guard, Mouse;
            internal PrisonKing.Read King; internal KingVoice Voice;
        }
        internal static (StaticGltf, Dictionary<int, WorkerTexture.Prepared>) Read(string file)
        {
            var model = new StaticGltf(file); var pictures = new Dictionary<int, WorkerTexture.Prepared>();
            var images = (JArray)model.Document["images"];
            for (int i = 0; i < images.Count; i++) pictures[i] = WorkerTexture.Prepare(model.ImageBytes(images[i]), (w, h) => true, true);
            return (model, pictures);
        }
        static Ahead Fetch(bool life, bool way, bool two, bool ways, bool grown)
        {
            var a = new Ahead { Guard = PrisonFigure.Parse("Prison.guard"), Mouse = PrisonFigure.Parse("Prison.mouse"), King = PrisonKing.Parse() };
            try { a.Voice = KingVoice.Read(L.Ru); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] The king is mute: " + e.Message); }
            a.Files.Add(Read("Prison.glb")); a.Files.Add(Read("PrisonMine.glb")); if (life) a.Files.Add(Read("PrisonLife.glb"));
            if (way) a.Files.Add(Read("PrisonEscape.glb"));
            if (two) a.Files.Add(Read("PrisonDuo.glb"));
            if (ways) a.Files.Add(Read("PrisonWays.glb")); if (grown) a.Files.Add(Read("PrisonGrowth.glb"));
            return a;
        }
        IEnumerator Guarded()
        {
            loading = true;
            var steps = Load();
            while (true)
            {
                object now;
                try { if (!steps.MoveNext()) break; now = steps.Current; }
                catch (Exception e)
                {
                    failed = true; loading = false;
                    if (room) Destroy(room.gameObject);
                    Debug.LogWarning("[Starlight Cabaret] Prison unavailable: " + e);
                    yield break;
                }
                yield return now;
            }
            loading = false; ready = true;
        }
        IEnumerator Load()
        {
            float began = Time.realtimeSinceStartup;
            bool life = Life, way = NativeCabaretClient.Implements("escape") && Packed.Has("PrisonEscape.glb"), two = (Chalks || Pairs) && Packed.Has("PrisonDuo.glb"), ways = NativeCabaretClient.Implements("ways") && Packed.Has("PrisonWays.glb"), grown = Charmed && Growing && Packed.Has("PrisonGrowth.glb");
            var reading = HallWork.Run(9, () => Fetch(life, way, two, ways, grown));
            while (!reading.IsCompleted) yield return null;
            var ahead = reading.Result;
            room = new GameObject("Mine room").transform;
            room.SetParent(place, false);
            room.gameObject.SetActive(false);
            foreach (var (model, pictures) in ahead.Files) foreach (var step in PutUp(model, pictures)) yield return step;
            BuildLights();
            yield return null;
            BuildFx();
            yield return null;
            BuildWork();
            BuildDig();
            BuildCart();
            BuildFinds(); BuildEvents(); BuildCollapse(); BuildHeart(); BuildEscape(); BuildWays(); BuildChalk(); BuildPair(); BuildCharms(); BuildGrowth();
            yield return null;
            guard = new PrisonGuard(new PrisonFigure("Nutcracker", ahead.Guard, room, .26f, owned)) { Heard = GuardHeard };
            guard.Figure.Root.localPosition = V2(plan["guard"]["door"]);
            HangLamp();
            yield return null;
            mouse = new PrisonMouse(new PrisonFigure("Mouse King", ahead.Mouse, room, .32f, owned)) { Heard = (what, loud) => Play(what, MouseAt + Vector3.up * .4f, loud) };
            mouse.Figure.Root.localPosition = MouseAt;
            GiveMug();
            BuildBubble();
            yield return null;
            BuildKing(ahead.King, ahead.Voice);
            yield return null;
            foreach (var step in LoadSounds()) yield return step;
            foreach (var step in EscapeSounds()) yield return step;
            Debug.Log("[Starlight Cabaret] Prison ready: " + parts.Count + " parts, " + props.Count + " props in " + (Time.realtimeSinceStartup - began).ToString("F1") + " s");
        }
        /// The first mine's sheet of coal stood right behind the wall, where now one looks through at the heart: it goes.
        static void Unveil(Mesh rest)
        {
            var at = rest.vertices; var tris = rest.triangles; var keep = new List<int>(tris.Length);
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = at[tris[i]], b = at[tris[i + 1]], c = at[tris[i + 2]];
                bool sheet = a.z > 6.45f && b.z > 6.45f && c.z > 6.45f && Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > .40f && Mathf.Abs(a.x) < 8.6f && Mathf.Abs(b.x) < 8.6f && Mathf.Abs(c.x) < 8.6f;
                if (!sheet) { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }
            }
            rest.SetTriangles(keep, 0);
        }
        /// One file of the mine: its pictures, its parts in their places, and the shapes that are carried about.
        IEnumerable PutUp(StaticGltf g, Dictionary<int, WorkerTexture.Prepared> pictures, bool seen = true)
        {
            var paints = new Dictionary<int, Material>(); Material drift = null;
            var materials = (JArray)g.Document["materials"];
            for (int m = 0; m < materials.Count; m++)
            {
                string name = (string)materials[m]["name"] ?? "";
                var look = materials[m]["pbrMetallicRoughness"];
                if (look?["baseColorTexture"] is JObject used)
                {
                    int image = (int)g.Document["textures"][(int)used["index"]]["source"];
                    var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = name, filterMode = FilterMode.Trilinear, anisoLevel = 6, wrapMode = TextureWrapMode.Clamp };
                    owned.Add(picture);
                    if (pictures[image] != null) WorkerTexture.Fill(picture, pictures[image]); else HallPictures.Load(picture, g.ImageBytes(g.Document["images"][image]), true);
                    paints[m] = Baked(name, picture, Lit(name));
                    if (name == "PrisonRock") drift = Baked("PrisonSnow", picture, new Color(.70f, .76f, .87f));
                    yield return null;
                }
                else paints[m] = Glowing(name);
            }
            var nodes = (JArray)g.Document["nodes"];
            var parents = new Dictionary<int, int>();
            for (int n = 0; n < nodes.Count; n++) if (nodes[n]["children"] is JArray children) foreach (var c in children) parents[(int)c] = n;
            int put = 0;
            for (int n = 0; n < nodes.Count; n++)
            {
                if (nodes[n]["mesh"] == null) continue;
                string name = (string)nodes[n]["name"];
                int mesh = (int)nodes[n]["mesh"];
                var shape = new Mesh { name = name };
                owned.Add(shape);
                g.FillMesh(shape, mesh, false);
                if (name == "Rest") Unveil(shape); else if (name == "Rock") Pierce(shape);
                Survey(name, shape);
                shape.UploadMeshData(name != "Prop.Lump0" && name != "Ride.tunnel" && !name.StartsWith("Prop.Pick", StringComparison.Ordinal));
                var paint = name == "Snow" ? drift : paints[(int)g.Document["meshes"][mesh]["primitives"][0]["material"]];
                if (name.StartsWith("Prop.", StringComparison.Ordinal)) props[name.Substring(5)] = (shape, paint);
                else
                {
                    var part = new GameObject(name).transform;
                    part.SetParent(room, false);
                    if (nodes[n]["translation"] is JArray t) part.localPosition = new Vector3((float)t[0], (float)t[1], -(float)t[2]);
                    Show(part.gameObject, shape, paint);
                    if (!seen) part.gameObject.SetActive(false);
                    parts[name] = part;
                }
                if (++put % 6 == 0) yield return null;
            }
        }
        static Vector3 V2(JToken t) => new Vector3((float)t[0], 0, (float)t[1]);
        Vector3 MouseAt => V(plan["mouse"]) - Vector3.up * .02f;

        static MeshRenderer Show(GameObject go, Mesh shape, Material paint, bool casts = false)
        {
            go.AddComponent<MeshFilter>().sharedMesh = shape;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }
        // As the quest rooms' baked shells: the lit shader glowing with its own picture, and a dim copy for the lamps that move.
        // The game grades its picture darker and cooler than the bake is.
        static readonly Color Warmed = new Color(1.22f, 1.13f, 1);
        /// How much of its own picture a thing glows with: what is carried about lives in the lamps' light, what stands was baked in it.
        static Color Lit(string name) => name switch { "PrisonProps" => Color.white * .55f, "PrisonMineFinds" or "PrisonGrowthCharms" => Color.white * .95f, "PrisonMineThings" or "PrisonGrowthThings" => new Color(.80f, .75f, .68f), "PrisonLifeThings" => new Color(.92f, .84f, .74f), "PrisonDuoBlock" => Color.white, "PrisonDuoThings" => new Color(.62f, .58f, .52f), "PrisonDuoBig" => new Color(.92f, .84f, .74f), "PrisonWall0" => new Color(.90f, .94f, 1.06f), "PrisonWall2" => new Color(.98f, .96f, .94f), "PrisonWall3" => new Color(.88f, .73f, .56f), _ => Warmed };
        readonly List<(Material paint, Color glow)> baked = new List<(Material, Color)>();
        Material Baked(string name, Texture2D picture, Color glow)
        {
            var m = new Material(WardrobeModels.LitShader()) { name = name };
            owned.Add(m); baked.Add((m, glow));
            void Set(string key, float value) { if (m.HasProperty(key)) m.SetFloat(key, value); }
            Set("_Glossiness", 0); Set("_Smoothness", 0); Set("_Metallic", 0);
            Set("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            Set("_GlossyReflections", 0); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            Set("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            foreach (string key in new[] { "_MainTex", "_BaseMap", "_EmissionMap" }) if (m.HasProperty(key)) m.SetTexture(key, picture);
            var dim = new Color(.4f, .4f, .4f);
            if (m.HasProperty("_Color")) m.SetColor("_Color", dim);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", dim);
            m.SetColor("_EmissionColor", glow);
            m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }
        Material Glowing(string name)
        {
            // One flame's paint for all the files: they flicker as one.
            if (name.StartsWith("Glow.", StringComparison.Ordinal) && glows.TryGetValue(name.Substring(5), out var had)) return had.paint;
            var glow = name switch
            {
                "Glow.lantern" or "Glow.wall" => new Color(1.25f, .86f, .46f), "Glow.flame" => new Color(1.35f, .92f, .42f), "Glow.ember" => new Color(1.2f, .36f, .07f),
                "Glow.sky" => new Color(.40f, .54f, .86f), "Glow.ice" => new Color(.34f, .45f, .60f), "Dark" => Color.black,
                "Glow.red" => new Color(1.3f, .16f, .08f), "Glow.green" => new Color(.14f, 1.1f, .26f), "Glow.gold" => new Color(1.3f, .82f, .22f), "Glow.blue" => new Color(.2f, .5f, 1.35f),
                "Glow.joint" => new Color(1.5f, .92f, .30f), "Glow.hay" => new Color(.52f, .37f, .13f), _ => CrackGlow
            };
            var m = QuestReplaceKit.Lit(name == "Glow.hay" ? new Color(.52f, .38f, .15f) : Color.black, 0, 0, glow, owned);
            m.name = name; m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            if (m.HasProperty("_GlossyReflections")) { m.SetFloat("_GlossyReflections", 0); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); }
            if (name.StartsWith("Glow.", StringComparison.Ordinal)) glows[name.Substring(5)] = (m, glow);
            return m;
        }

        // ---- every frame
        internal static double Now
        {
            get { double smooth = NativeCabaretClient.QuestClock; return smooth > 0 ? smooth : NativeCabaretClient.FestiveTick; }
        }
        readonly PrisonRules.Serials serials = new PrisonRules.Serials();
        JObject jail;
        void Update()
        {
            jail = State; PrisonRobe.Tick(); if (jail != null && Life) Handed();
            if (jail == null) { serials.Forget(); return; }
            LifeWalls(); SlateSolid(); BenchSolid();
            if (!ready)
            {
                if (!loading && !failed && QuestWing.Instance && QuestWing.Instance.Ready) StartCoroutine(Guarded());
                return;
            }
            Told();
            bool watched = Time.unscaledTime - seenAt < .3f;
            if (watched && !deeperAsked && Deep) StartCoroutine(FetchDeeper());
            if (!watched) { Hush(); return; }
            if (Life && !lifeUp) BuildLife();
            double now = Now;
            float hz = NativeCabaretClient.TickHz, dt = Mathf.Min(Time.deltaTime, .1f);
            if (jail["guard"] is JArray k && k.Count >= 8)
            {
                int target = (int)k[3];
                guard.Tick(new PrisonGuard.Now
                {
                    State = (string)k[0], From = (ulong)k[1], Until = (ulong)k[2],
                    At = new Vector3((float)k[4], 0, (float)k[5]), To = new Vector3((float)k[6], 0, (float)k[7])
                }, now, hz, target == Hatch ? L3("shelf") + Vector3.up * .05f : target == LooksIn ? CartNose : target == Listens ? ShelfMouth : target == LooksRound ? Round(now, (ulong)k[1], (ulong)k[2]) : target != 0 ? Eyes(target) : Nearest((string)k[0]), dt);
                Open((string)k[0] == "door" ? (float)((now - (ulong)k[1]) / hz) : -1);
            }
            if (jail["mouse"] is JArray q && q.Count >= 4) Mousing(q, now, hz, dt);
            if (lifeUp) Lively(Time.time, dt);
            Working(now, hz, dt);
            Slating(Time.time, dt);
            Pairing(now, hz, Time.time, dt); Belongings(Time.time, dt);
            Escaping(now, hz, Time.time, dt); Waying(now, hz, Time.time, dt); Charming(Time.time, dt); Growth(Time.time, dt);
            Effects(now, dt);
        }
        /// Somebody's eyes, in the mine; null when they are not in it.
        Vector3? Eyes(int actor)
        {
            Vector3 at;
            if (actor == CabaretNetwork.Actor) { if (!Camera.main) return null; at = Camera.main.transform.position; }
            else { var guest = NativeCabaretClient.FindGuest(actor); if (!guest) return null; at = guest.position + Vector3.up * .9f; }
            return Contains(at) ? at - Middle : (Vector3?)null;
        }
        Vector3? Nearest(string state)
        {
            if (state == "nod" || state == "crack") return null;
            Vector3? best = null; float least = 99;
            var from = guard.Figure.Root.localPosition;
            if (jail["inside"] is JObject inside) foreach (var row in inside)
                if (int.TryParse(row.Key, out int actor) && Eyes(actor) is Vector3 at && (at - from).magnitude < least) { least = (at - from).magnitude; best = at; }
            return best;
        }
        readonly List<(uint serial, string kind, Vector3 at, int actor, int row)> fresh = new List<(uint, string, Vector3, int, int)>();
        void Told()
        {
            if (!(jail["events"] is JArray told) || serials.Old(told.Count, told.Count > 0 ? (uint)told[told.Count - 1][0] : 0)) return;
            var few = serials.Fresh(told.Select(e => (uint)e[0]));
            fresh.Clear();
            foreach (uint serial in few)
            {
                var e = told.First(x => (uint)x[0] == serial);
                fresh.Add((serial, (string)e[2], new Vector3((float)e[3], (float)e[4], (float)e[5]), (int)e[6], e.Count() > 7 ? (int)e[7] : 0));
            }
            if (Time.unscaledTime - seenAt < .3f) foreach (var e in fresh) Happened(e.kind, e.at, e.actor, e.row);
        }
    }
}
