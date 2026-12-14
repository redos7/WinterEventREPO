using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;
using Props = ExitGames.Client.Photon.Hashtable;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // Things to do along the Frost Line (2.25). The places and rules are the world's (Server/src/route.rs, route_world.rs, the same
    // numbers here): this draws them. A passenger does everything with the game's own verbs (the owner, 10 Dec): no keys of its own.
    // - Snow crates on each coach's end walls: looking at one, holding the use key packs a snowball out of it (as on snowy
    //   ground); the ball lies on the crate riding with the coach, taken with the stock grabber (left mouse) and thrown.
    // - The whistle cord: a handle hanging under each coach's canopy, a prop held with the stock grabber; drawn down it blows the
    //   engine's whistle for everybody. Drawn while the engine runs along the western bank, the village below it answers with
    //   fireworks, for everybody at the same moment.
    // - The mail crane before the campfire: the bag hangs on its hook, a prop; taken by hand from a passing coach it is one's to
    //   carry, set down or throw. Those about are told who caught it and how many bags have been caught.
    // - Bell boards by the line in the north-east: a snowball that bursts on one rings it, for everybody, and is counted; thrown
    //   from the moving train it pays the thrower a coin (three a ride at most, each board once), shown as coins are.
    // - The snow shed in the south: the engine whistles as it goes in, and inside it the train's sounds ring as in a tunnel.
    // - The village of Ledyanka beyond the western bank: lit windows, smoking chimneys, people at their doors who wave when the
    //   train goes by.
    // Everything is shown only near where one is (the village within 110 m of the camera, the crane and boards within 70 m);
    // what moves is driven by the train's position and the server's stamps, so all see the same moment.
    [DefaultExecutionOrder(15660)]
    internal sealed class RouteSights : MonoBehaviour
    {
        // Server/src/route.rs
        internal static readonly Vector2 VillageWindow = new Vector2(104, 160);
        internal const float MailS = 204, MailSide = -1.35f, MailUp = 1.95f, MailReach = 2.6f;
        internal static readonly Vector3[] Targets = { new Vector3(221, -5.2f, 1.6f), new Vector3(229, 5.4f, 1.9f), new Vector3(237, -5.6f, 1.7f), new Vector3(245, 5.0f, 1.8f) };
        const float ShedFrom = 64, ShedTo = 82;
        internal static readonly Vector3 VillageAt = new Vector3(-49, 0, -24);
        // route.rs: CRATES (where a packed ball lies, coach frame), CRATE_REACH, CORD (the handle at rest), CORD_GIVE.
        internal static readonly Vector3[] Crates = { new Vector3(.58f, 1.70f, -2.02f), new Vector3(-.58f, 1.70f, 2.02f) };
        const float CrateReach = 3.3f, CordGive = .42f, CordTop = 3.47f, HoldToPack = .45f; const int CoinsARide = 3;
        internal static readonly Vector3 Cord = new Vector3(.75f, 2.6f, 0);
        const string P = "StarlightCabaret.route.";
        internal static string Hint { get; private set; } = "";
        internal static RouteSights Instance { get; private set; }
        internal static int Built { get; private set; }

        internal ExcursionTrain train; internal ScenicTrack track; internal Transform root; internal RouteModels models;
        internal readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Dictionary<string, Material> palette;
        GameObject crane; internal GameObject village; readonly Transform[] bells = new Transform[4]; readonly GameObject[] boards = new GameObject[4];
        readonly List<(Transform arm, Transform neck, float phase)> wavers = new List<(Transform, Transform, float)>();
        ParticleSystem sparks, smoke; Light flash; AudioSource boom, ding, hand; AudioClip boomClip, dingClip, crackleClip, coinClip, cordClip, mailClip;
        AudioReverbZone shed;
        int seenWhistle = -1, seenShow = -1, seenMail = -1; readonly int[] seenRing = { -1, -1, -1, -1 };
        float lastS, shedWhistleAt = -100; bool built;
        // The route's props (route_world.rs): a cord handle a coach, then the bag; dressed once the props are there.
        int firstProp = -1; readonly Transform[] handles = new Transform[5]; readonly LineRenderer[] ropes = new LineRenderer[5];
        readonly Transform[] crateBoxes = new Transform[5]; Transform bagModel; ParticleSystem puff;
        int seenCoin = -1, ridesCoins, coinRun; float holdFrom = -1, nextMake, stoppedSince;

        internal void Bind(ExcursionTrain locomotive, VenueModel hall)
        {
            train = locomotive; root = hall.Root.transform; track = new ScenicTrack(hall.ExpressPath, hall.ExpressSouthIndex); Instance = this;
        }
        void Start()
        {
            try { Build(); built = true; }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route sights unavailable: " + e.GetType().Name + " " + e.Message + " " + e.StackTrace); }
        }
        void OnDestroy() { if (models != null) foreach (var o in models.Owned) if (o) Destroy(o); foreach (var o in owned) if (o) Destroy(o); owned.Clear(); if (Instance == this) Instance = null; Hint = ""; }

        // A point beside the line: `s` along it, `side` to the right of the way of travel, `up` over the rail (root's measure).
        internal Vector3 Beside(float s, float side, float up) => track.At(s) + track.Frame(s) * new Vector3(-side, up, 0);
        internal Quaternion Yaw(float s) => track.Frame(s);
        /// The use key held, on either of the game's input paths (as QuestConsole reads its keys): the legacy one, and
        /// the input system's keyboard device the game itself reads (and the stand's probe presses through).
        static bool KeyHeld(KeyCode key)
        {
            if (Input.GetKey(key)) return true;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && Enum.TryParse(key.ToString(), out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None && kb[k].isPressed;
        }
        /// A bell board's turn (route.rs board_yaw): square to the line, then BoardTurn toward the coaches coming at it,
        /// so that a passenger sees its face, not its edge, as he lets go 7-13 m before it.
        internal const float BoardTurn = 35f;
        internal Quaternion BoardRot(int i)
        {
            var t = Targets[i]; var at = Beside(t.x, t.y, t.z); var coming = (Beside(t.x - 10f, 0, t.z) - at).normalized;
            Quaternion a = Yaw(t.x) * Quaternion.Euler(0, BoardTurn, 0), b = Yaw(t.x) * Quaternion.Euler(0, -BoardTurn, 0);
            return Mathf.Abs(Vector3.Dot(a * Vector3.right, coming)) >= Mathf.Abs(Vector3.Dot(b * Vector3.right, coming)) ? a : b;
        }
        internal float Ground(Vector3 local, float fallback)
        {
            var world = root.TransformPoint(local);
            foreach (var hit in Physics.RaycastAll(world + Vector3.up * 30, Vector3.down, 60, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!hit.collider.GetComponentInParent<Rigidbody>()) return root.InverseTransformPoint(hit.point).y;
            return fallback;
        }
        internal Material Snow() => Paint("Fresh snow");
        Material Paint(string name, params string[] instead)
        {
            foreach (var n in new[] { name }.Concat(instead)) if (palette.TryGetValue(n, out var m)) return m;
            return palette.TryGetValue("Fresh snow", out var s) ? s : palette.Values.First();
        }
        internal GameObject Show(string name, Shape shape, Transform parent, Vector3 at, Quaternion turn)
        {
            var order = shape.T.Keys.ToList(); var mesh = shape.Bake(name, order); owned.Add(mesh); Built += order.Sum(n => shape.T[n].Count) / 3;
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localRotation = turn;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = order.Select(n => Paint(n, "Oak")).ToArray(); r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        void Build()
        {
            try { models = new RouteModels(); Built += models.Triangles; Debug.Log("[Starlight Cabaret] Route sights: models' darks lifted, " + (models.LitShare * 100).ToString("F2") + " % of the atlas glows as lit lamps and windows"); }
            catch (Exception e) { models = null; Debug.LogWarning("[Starlight Cabaret] Route models unavailable, the simple shapes stand in: " + e.GetType().Name + " " + e.Message); }
            palette = new Dictionary<string, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            // The mail crane: a post on the trestle's side, an arm over the line, the bag on its hook.
            {
                var s = new Shape(); float yRail = 0;
                var post = Beside(MailS, MailSide - .75f, 0); float foot = Ground(post, post.y - 3f); float h = post.y - foot;
                s.Box("Iron", new Vector3(0, -h / 2 + (MailUp + .8f) / 2, 0), new Vector3(.14f, h + MailUp + .8f, .14f));
                s.Box("Iron", new Vector3(.38f, MailUp + .72f, 0), new Vector3(.86f, .07f, .07f));
                s.Box("Iron", new Vector3(.20f, MailUp + .48f, 0), new Vector3(.05f, .5f, .05f));
                s.Box("Brass", new Vector3(.75f, MailUp + .55f, 0), new Vector3(.03f, .30f, .03f));
                s.Box("Cranberry", new Vector3(-.02f, MailUp - .2f, 0), new Vector3(.46f, .22f, .15f));
                crane = Show("Route mail crane", s, transform, post, Yaw(MailS) * Quaternion.Euler(0, MailSide < 0 ? 180 : 0, 0)); yRail = post.y;
                // «ПОЧТА» on the red plate, both faces, in the estate's enamel lettering (2.25 signs).
                try { foreach (float f in new[] { 1f, -1f }) FestiveLettering.Plaque(crane.transform, "mail crane " + f, Treatment.Enamel, new Vector3(-.02f, MailUp - .2f, f * .075f), new Vector3(0, 0, f), new Vector2(.42f, .18f), "ПОЧТА", "Route mail crane lettering", deco: Ornament.None); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route sights: crane lettering unavailable: " + e.Message); }
                var col = crane.AddComponent<BoxCollider>(); col.center = new Vector3(0, (MailUp * .5f - .6f), 0); col.size = new Vector3(.16f, MailUp + 1.4f, .16f);
                // (The bag itself is the world's prop, dressed in DressProps: a hook on the arm holds it.)
                s = new Shape(); s.Ring("Iron", Vector3.zero, Vector3.forward, .035f, .06f, .015f, 10);
                Show("Route mail hook", s, crane.transform, new Vector3(.75f, MailUp + .38f, 0), Quaternion.identity);
            }
            // The bell boards: a round target on a post, a brass bell over it.
            for (int i = 0; i < Targets.Length; i++)
            {
                var t = Targets[i]; var at = Beside(t.x, t.y, t.z); var footAt = Beside(t.x, t.y, -2.4f); float foot = footAt.y; // as the world has it (route.rs)
                var s = new Shape(); float faceSide = t.y > 0 ? -1 : 1; // the face looks at the line
                var normal = new Vector3(faceSide, 0, 0);
                bool modelled = models != null && models.Has("route_bell_board");
                if (!modelled)
                {
                    s.Ring("Cranberry", new Vector3(faceSide * .061f, 0, 0), normal, .30f, .42f, .02f, 24);
                    s.Ring("Fresh snow", new Vector3(faceSide * .061f, 0, 0), normal, .16f, .30f, .02f, 24);
                    s.Ring("Cranberry", new Vector3(faceSide * .061f, 0, 0), normal, 0, .16f, .02f, 24);
                    s.Box("Oak", Vector3.zero, new Vector3(.12f, .84f, .84f));
                }
                s.Box("Iron", new Vector3(0, (foot - at.y - .42f) / 2, 0), new Vector3(.12f, at.y - foot - .42f, .12f));
                s.Box("Iron", new Vector3(0, .52f, 0), new Vector3(.05f, .22f, .05f));
                boards[i] = Show("Route bell board " + i, s, transform, at, BoardRot(i));
                // The painted target with its garland and bells (Meshy), its face to the line.
                if (modelled) models.Place("route_bell_board", boards[i].transform, Vector3.zero, Quaternion.Euler(0, faceSide > 0 ? 90 : -90, 0), Vector3.one);
                var c = boards[i].AddComponent<BoxCollider>(); c.size = new Vector3(.12f, .84f, .84f);
                var pc = boards[i].AddComponent<BoxCollider>(); pc.center = new Vector3(0, (foot - at.y - .42f) / 2, 0); pc.size = new Vector3(.12f, Mathf.Max(.2f, at.y - foot - .42f), .12f);
                var b = new Shape(); b.Block("Brass", Vector3.zero, new Vector2(.20f, .20f), new Vector2(.07f, .07f), -.16f, 0); b.Ring("Brass", new Vector3(0, -.17f, 0), Vector3.down, 0, .035f, .03f, 8);
                bells[i] = Show("Route bell " + i, b, boards[i].transform, new Vector3(0, .78f, 0), Quaternion.identity).transform;
            }
            BuildVillage();
            VillageSign();
            BuildCrates();
            DressEngine();
            gameObject.AddComponent<RouteExtras>().Bind(this);
            // Fireworks, smoke and the echo of the shed.
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(x => x && x.isSupported);
            if (shader)
            {
                var dot = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Route spark", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 7.5f, y - 7.5f).magnitude / 7.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d * d)); }
                dot.Apply(false, true);
                sparks = Particles("Route fireworks", dot, shader, 700, village.transform);
                var main = sparks.main; main.gravityModifier = .22f;
                var fade = sparks.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.85f, .55f), new GradientAlphaKey(0, 1) }); fade.color = g;
                var drag = sparks.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 1.1f;
                smoke = Particles("Route chimney smoke", dot, shader, 60, village.transform);
                main = smoke.main; main.gravityModifier = -.04f;
                fade = smoke.colorOverLifetime; fade.enabled = true; g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.35f, .2f), new GradientAlphaKey(0, 1) }); fade.color = g;
                var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .4f), new Keyframe(1, 2.2f)));
            }
            var lightGo = new GameObject("Route fireworks flash"); lightGo.transform.SetParent(village.transform, false); lightGo.transform.localPosition = Vector3.up * 22;
            flash = lightGo.AddComponent<Light>(); flash.type = LightType.Point; flash.range = 38; flash.intensity = 0; flash.shadows = LightShadows.None;
            boom = Voice(village.transform, Vector3.up * 20, 25, 190, .55f); ding = Voice(transform, Vector3.zero, 4, 45, .5f);
            hand = Voice(transform, Vector3.zero, 2, 25, .7f); coinClip = Clip("route-coin-reward"); cordClip = Clip("route-cord-pull"); mailClip = Clip("route-mail-grab");
            boomClip = Synth(0); crackleClip = Synth(1); dingClip = Synth(2); owned.Add(boomClip); owned.Add(crackleClip); owned.Add(dingClip);
            var shedGo = new GameObject("Route snow shed echo"); shedGo.transform.SetParent(transform, false); shedGo.transform.localPosition = track.At((ShedFrom + ShedTo) / 2);
            shed = shedGo.AddComponent<AudioReverbZone>(); shed.reverbPreset = AudioReverbPreset.StoneCorridor; shed.minDistance = 7; shed.maxDistance = 11;
            lastS = train.TravelDistance;
            Debug.Log("[Starlight Cabaret] Route sights: mail crane at " + MailS + " m, " + Targets.Length + " bell boards, village of " + houses + " houses with " + wavers.Count + " people at their doors, " + Built + " triangles in all; fireworks " + (sparks ? "ready" : "without a shader"));
        }
        int houses;

        Transform MakeBag(Transform parent, Vector3 at)
        {
            var s = new Shape();
            s.Block("Oak", Vector3.zero, new Vector2(.30f, .22f), new Vector2(.34f, .26f), -.50f, -.15f);
            s.Block("Oak", Vector3.zero, new Vector2(.34f, .26f), new Vector2(.10f, .08f), -.15f, -.04f);
            s.Box("Cranberry", new Vector3(0, -.06f, 0), new Vector3(.12f, .04f, .10f));
            s.Box("Iron", new Vector3(0, 0, 0), new Vector3(.03f, .10f, .03f));
            s.Box("Brass", new Vector3(0, -.32f, -.13f), new Vector3(.12f, .08f, .01f));
            return Show("Route mail bag", s, parent, at, Quaternion.identity).transform;
        }

        // Ledyanka: a few log houses with snow on their roofs and lit windows, a chapel, people at their doors.
        // The village's name on a carved board on two posts at its edge toward the line, read from the coach (2.25 signs).
        void VillageSign()
        {
            try
            {
                var at = new Vector3(6.5f, 0, -6f); at.y = Ground(village.transform.localPosition + at, village.transform.localPosition.y) - village.transform.localPosition.y;
                var s = new Shape();
                foreach (float z in new[] { -.8f, .8f }) { s.Box("Oak", new Vector3(0, .95f, z), new Vector3(.12f, 1.9f, .12f)); s.Box("Fresh snow", new Vector3(0, 1.93f, z), new Vector3(.16f, .06f, .16f)); }
                s.Box("Oak", new Vector3(.08f, 1.38f, 0), new Vector3(.05f, .56f, 1.9f)); s.Box("Fresh snow", new Vector3(.08f, 1.69f, 0), new Vector3(.12f, .07f, 1.94f));
                var sign = Show("Route village sign", s, village.transform, at, Quaternion.identity);
                FestiveLettering.Plaque(sign.transform, "village Ledyanka", Treatment.Carved, new Vector3(.105f, 1.38f, 0), Vector3.right, new Vector2(1.7f, .46f), "ЛЕДЯНКА", "Route village sign lettering");
                // A lamp over it, warm, so that it reads at night (emissive, no light of its own).
                var lamp = new Shape();
                lamp.Box("Iron", new Vector3(.08f, 1.81f, 0), new Vector3(.05f, .40f, .05f));
                lamp.Box("Iron", new Vector3(.28f, 2f, 0), new Vector3(.45f, .04f, .04f));
                lamp.Box("Iron", new Vector3(.48f, 1.97f, 0), new Vector3(.085f, .07f, .085f));
                Show("Route village sign arm", lamp, sign.transform, Vector3.zero, Quaternion.identity);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(bulb.GetComponent<Collider>()); bulb.name = "Route village sign lamp"; bulb.transform.SetParent(sign.transform, false);
                bulb.transform.localPosition = new Vector3(.48f, 1.9f, 0); bulb.transform.localScale = Vector3.one * .14f; bulb.GetComponent<MeshRenderer>().sharedMaterial = Warm();
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route sights: village sign unavailable: " + e.Message); }
        }
        // Warm light lying on the snow round a lamp or a lit window: a soft disc drawn over the ground (no light of its own),
        // all of one place's in one mesh, one draw. Each disc is a 4x4 grid laid on the ground where it is.
        static Texture2D poolTex; Material poolMat;
        internal GameObject Pools(Transform parent, string name, List<(Vector3 at, float radius, float strength)> pools)
        {
            if (pools.Count == 0) return null;
            if (!poolTex)
            {
                poolTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Route light pool", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[64 * 64];
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float dx = (x + .5f) / 32 - 1, dy = (y + .5f) / 32 - 1, fall = Mathf.Clamp01(1 - (dx * dx + dy * dy)); px[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * fall * fall)); }
                poolTex.SetPixels32(px); poolTex.Apply(false, true);
            }
            if (!poolMat) { poolMat = new Material(Shader.Find("Sprites/Default")) { name = "Route light pools", mainTexture = poolTex, renderQueue = 3001 }; owned.Add(poolMat); }
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>(); const int G = 4;
            foreach (var (at, radius, strength) in pools)
            {
                int b = v.Count;
                // (Each vertex on the ground under it, but within 0.35 m of the ground at the pool's middle: a ray that met a
                // lamp post or a bough stood the pool up as a slanted slab of light by the pond, c8.)
                var mid = root.InverseTransformPoint(parent.TransformPoint(at)); float midG = Ground(mid, mid.y);
                for (int j = 0; j <= G; j++) for (int i = 0; i <= G; i++)
                    {
                        var p = at + new Vector3((i / (float)G * 2 - 1) * radius, 0, (j / (float)G * 2 - 1) * radius);
                        var world = parent.TransformPoint(p); float g = Mathf.Clamp(Ground(root.InverseTransformPoint(world), midG), midG - .35f, midG + .35f);
                        p.y = parent.InverseTransformPoint(root.TransformPoint(new Vector3(root.InverseTransformPoint(world).x, g, root.InverseTransformPoint(world).z))).y + .04f;
                        v.Add(p); uv.Add(new Vector2(i / (float)G, j / (float)G)); col.Add(new Color(1f, .74f, .42f, strength));
                    }
                for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) { int a = b + j * (G + 1) + i; tri.AddRange(new[] { a, a + G + 1, a + G + 2, a, a + G + 2, a + 1 }); }
            }
            var mesh = new Mesh { name = name }; owned.Add(mesh); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(col); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = poolMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go;
        }
        Light firebox;
        Material warm;
        internal Material Warm()
        {
            if (warm) return warm;
            warm = new Material(WardrobeModels.LitShader()) { name = "Route warm lamp" }; owned.Add(warm); var c = new Color(1f, .78f, .42f);
            if (warm.HasProperty("_Color")) warm.SetColor("_Color", c); if (warm.HasProperty("_BaseColor")) warm.SetColor("_BaseColor", c);
            warm.EnableKeyword("_EMISSION"); if (warm.HasProperty("_EmissionColor")) warm.SetColor("_EmissionColor", c * 2.4f); return warm;
        }
        readonly List<(Vector3, float, float)> villagePools = new List<(Vector3, float, float)>();
        // All the village's lit window panes in one mesh (village space): a flat quad on a model's wall, facing `normal` (its frame).
        readonly Shape windows = new Shape();
        void Pane(Transform model, Vector3 centre, Vector3 normal, float w, float h, string paint)
        {
            var right = Vector3.Cross(normal, Vector3.up).normalized * (w / 2); var up = Vector3.up * (h / 2); // (right as seen from outside: clockwise, the face Unity draws)
            Vector3 V(Vector3 p) => village.transform.InverseTransformPoint(model.TransformPoint(p));
            // Give each layer a return into the logs or the frame below it.
            var corners = new[] { centre - right - up, centre - right + up, centre + right + up, centre + right - up };
            windows.Quad(paint, V(corners[0]), V(corners[1]), V(corners[2]), V(corners[3]));
            var depth = normal * (paint == "Oak" && w > .5f ? .34f : .035f);
            for (int i = 0; i < 4; i++)
            {
                var a = corners[i]; var b = corners[(i+1)%4];
                windows.Quad(paint, V(b), V(a), V(a - depth), V(b - depth));
            }
        }
        void BuildVillage()
        {
            village = new GameObject("Route village Ledyanka"); village.transform.SetParent(transform, false);
            float baseY = Ground(VillageAt, -2.5f); village.transform.localPosition = new Vector3(VillageAt.x, baseY, VillageAt.z);
            // The creek crosses at z=-26. The cedar grove and moraine occupy
            // (-48,-42) and (-53,-35). Leave their silhouettes and the brook clear.
            var spots = new (Vector3 at,float turn,float w,float d,float h)[] {
                (new Vector3(-4,0,6),    -4,4.6f,4,2.8f),
                (new Vector3(-4,0,13),    2,4.8f,4,2.8f),
                (new Vector3(-4,0,20),   -3,4.5f,4,2.8f),
                (new Vector3(-4,0,-25),   5,4.7f,4,2.8f),
                (new Vector3(-11,0,9.5f), 0,4.7f,4,2.8f),
                (new Vector3(-11,0,16.5f),3,4.4f,4,2.8f),
                (new Vector3(-11,0,-10), -2,4.5f,4,2.8f),
                (new Vector3(-11,0,-17),  5,4.7f,4,2.8f),
                (new Vector3(-11,0,-24), -3,4.5f,4,2.8f)
            };
            // The collision plain ends at x=-55. Seat the far street on a snow
            // shelf under the creek and out to the recessed mountain foot.
            var shelf=new Shape();
            shelf.Box("Fresh snow",new Vector3(-16,-.42f,0),new Vector3(21,.8f,89));
            Show("Snow banks under far street",shelf,village.transform,Vector3.zero,Quaternion.identity);
            foreach (var (at, turn, w, d, h) in spots)
            {
                float y0 = Ground(village.transform.localPosition + at, baseY) - baseY - .2f;
                var q = Quaternion.Euler(0, turn, 0); var house = new Shape();
                house.Block("Oak", Vector3.zero, new Vector2(w, d), new Vector2(w, d), y0, y0 + h);
                // Roof: a gable along the house's width, snow on both slopes.
                float ridge = y0 + h + 1.6f;
                Vector3 A(float x, float y, float z) => new Vector3(x, y, z);
                house.Quad("Cranberry", A(-w / 2 - .3f, y0 + h - .1f, -d / 2 - .3f), A(-w / 2 - .3f, ridge, 0), A(w / 2 + .3f, ridge, 0), A(w / 2 + .3f, y0 + h - .1f, -d / 2 - .3f));
                house.Quad("Cranberry", A(w / 2 + .3f, y0 + h - .1f, d / 2 + .3f), A(w / 2 + .3f, ridge, 0), A(-w / 2 - .3f, ridge, 0), A(-w / 2 - .3f, y0 + h - .1f, d / 2 + .3f));
                house.Quad("Fresh snow", A(-w / 2 - .3f, y0 + h + .02f, -d / 2 - .32f), A(-w / 2 - .3f, ridge + .14f, 0), A(w / 2 + .3f, ridge + .14f, 0), A(w / 2 + .3f, y0 + h + .02f, -d / 2 - .32f));
                house.Quad("Fresh snow", A(w / 2 + .3f, y0 + h + .02f, d / 2 + .32f), A(w / 2 + .3f, ridge + .14f, 0), A(-w / 2 - .3f, ridge + .14f, 0), A(-w / 2 - .3f, y0 + h + .02f, d / 2 + .32f));
                foreach (float x in new[] { -w / 2, w / 2 }) house.Tri("Oak", A(x, y0 + h, -d / 2), A(x, ridge, 0), A(x, y0 + h, d / 2));
                house.Box("Iron", new Vector3(w * .25f, ridge + .1f, d * .2f), new Vector3(.45f, 1.2f, .45f));
                // Lit windows on the long sides, a lit door on the side that faces the line (+x after the turn below).
                foreach (float z in new[] { -d / 2 - .02f, d / 2 + .02f }) foreach (float x in new[] { -w * .27f, w * .27f })
                        house.Box("Filament honey", new Vector3(x, y0 + 1.45f, z), new Vector3(.7f, .6f, .04f));
                house.Box("Filament honey", new Vector3(w / 2 + .02f, y0 + 1.05f, 0), new Vector3(.04f, 1.9f, .9f));
                if (models != null && models.Has("route_house"))
                {
                    // The log house (Meshy) its door to the line, a lamp by the door.
                    float k = Mathf.Clamp(w / 4.81f, .9f, 1.2f); var b = models.BoundsOf("route_house");
                    var placed = models.Place("route_house", village.transform, at + Vector3.up * (y0 + .15f), q * Quaternion.Euler(0, 90, 0), Vector3.one * k);
                    // Close the gap beneath the sill where a snowbank drops away.
                    var plinth=new Shape();
                    plinth.Box("Oak",new Vector3(0,-.24f,0),new Vector3(4.01f,.57f,3.61f));
                    Show("House foundation",plinth,placed.transform,Vector3.zero,Quaternion.identity);
                    // Lit windows: the model has none painted lit (no warm texel in the atlas), so panes in oak frames are
                    // laid on its two log walls (x = ±2.03 at window height, measured from the mesh), two each, glowing.
                    foreach (float sx in new[] { -1f, 1f }) foreach (float wz in new[] { -.95f, .95f })
                        {
                            Pane(placed.transform, new Vector3(sx * 2.06f, 1.25f, wz), new Vector3(sx, 0, 0), .62f, .66f, "Oak");
                            Pane(placed.transform, new Vector3(sx * 2.09f, 1.25f, wz), new Vector3(sx, 0, 0), .46f, .5f, "Filament honey");
                            Pane(placed.transform, new Vector3(sx * 2.095f, 1.25f, wz), new Vector3(sx, 0, 0), .038f, .51f, "Oak");
                            Pane(placed.transform, new Vector3(sx * 2.096f, 1.25f, wz), new Vector3(sx, 0, 0), .47f, .037f, "Oak");
                            villagePools.Add((village.transform.InverseTransformPoint(placed.transform.TransformPoint(new Vector3(sx * 3.1f, 0, wz))), 1.5f, .26f));
                        }
                    var lamp = new Shape(); lamp.Box("Filament honey", Vector3.zero, new Vector3(.16f, .22f, .16f)); lamp.Box("Iron", new Vector3(0, .13f, 0), new Vector3(.2f, .05f, .2f));
                    lamp.Box("Iron", new Vector3(-.51f, .13f, 0), new Vector3(1.02f, .05f, .055f));
                    Show("Route village door lamp", lamp, village.transform, at + q * new Vector3(b.max.z * k - .25f, y0 + 2.1f, .9f), q);
                    villagePools.Add((at + q * new Vector3(b.max.z * k + 1.2f, 0, .9f), 2.6f, .38f));
                    if (smokeSpots.Count < 6) smokeSpots.Add(at + q * Quaternion.Euler(0, 90, 0) * new Vector3(b.min.x * k * .55f, y0 + b.max.y * k + .5f, b.min.z * k * .3f));
                }
                else
                {
                    Show("Route village house", house, village.transform, at, q);
                    if (smokeSpots.Count < 6) smokeSpots.Add(at + q * new Vector3(w * .25f, ridge + .8f, d * .2f));
                }
                // Somebody at the door who waves when the train goes by.
                if (wavers.Count < 5)
                {
                    var dark = "Iron"; GameObject p; GameObject armGo;
                    if (models != null && models.Has("route_villager"))
                    {
                        // A villager (Meshy) by the door, her right arm (shoulder from RouteModels.json) waving.
                        var feet=at+q*new Vector3(w/2+.88f,0,.47f);
                        feet.y=Ground(village.transform.localPosition+feet,baseY)-baseY;
                        p=models.Place("route_villager",village.transform,feet,q*Quaternion.Euler(0,90,0),Vector3.one*(.95f+.05f*(wavers.Count%3)));
                        armGo=GetComponent<EstateLife>().Sleeve(p.transform,wavers.Count).gameObject;
                    }
                    else
                    {
                        var person = new Shape();
                        person.Block(dark, Vector3.zero, new Vector2(.42f, .32f), new Vector2(.30f, .24f), 0, 1.15f);
                        person.Block(dark, new Vector3(0, 0, 0), new Vector2(.22f, .22f), new Vector2(.18f, .18f), 1.15f, 1.45f);
                        person.Block("Cranberry", Vector3.zero, new Vector2(.24f, .24f), new Vector2(.04f, .04f), 1.44f, 1.68f);
                        p = Show("Route villager", person, village.transform, at + q * new Vector3(w / 2 + .9f, y0, .5f), q * Quaternion.Euler(0, 90, 0));
                        var arm = new Shape(); arm.Box(dark, new Vector3(0, -.28f, 0), new Vector3(.09f, .56f, .09f));
                        armGo = Show("Route villager arm", arm, p.transform, new Vector3(.22f, 1.12f, 0), Quaternion.identity);
                    }
                    wavers.Add((armGo.transform, p.transform.Find("Neck"), wavers.Count * 1.3f));
                }
                houses++;
            }
            // The chapel: a small tower with a lit window and a gilt dome.
            var chapel = new Shape(); float cy = Ground(village.transform.localPosition + new Vector3(-11, 0, 4), baseY) - baseY - .2f;
            chapel.Block("Oak", Vector3.zero, new Vector2(3.4f, 3.4f), new Vector2(3.4f, 3.4f), cy, cy + 6.5f);
            chapel.Block("Fresh snow", Vector3.zero, new Vector2(3.8f, 3.8f), new Vector2(.3f, .3f), cy + 6.5f, cy + 8.6f);
            chapel.Block("Brass", Vector3.zero, new Vector2(1.1f, 1.1f), new Vector2(.05f, .05f), cy + 8.4f, cy + 10.2f);
            chapel.Box("Filament honey", new Vector3(1.72f, cy + 4.6f, 0), new Vector3(.04f, 1.1f, .6f));
            if (models != null && models.Has("route_chapel"))
            {
                var placedChapel = models.Place("route_chapel", village.transform, new Vector3(-11, cy + .1f, 4), Quaternion.Euler(0, 90, 0), Vector3.one);
                // Its tall windows lit (on its long walls, z = ±2.9 at 1.2 m, measured from the mesh), as the houses'.
                foreach (float sz in new[] { -1f, 1f }) { Pane(placedChapel.transform, new Vector3(0, 1.4f, sz * 2.93f), new Vector3(0, 0, sz), .6f, 1.1f, "Oak"); Pane(placedChapel.transform, new Vector3(0, 1.4f, sz * 2.96f), new Vector3(0, 0, sz), .44f, .94f, "Filament honey"); villagePools.Add((village.transform.InverseTransformPoint(placedChapel.transform.TransformPoint(new Vector3(0, 0, sz * 4.2f))), 2.2f, .3f)); }
            }
            else Show("Route village chapel", chapel, village.transform, new Vector3(-11, 0, 4), Quaternion.identity);
            houses++;
            if (windows.V.Count > 0) Show("Route village lit windows", windows, village.transform, Vector3.zero, Quaternion.identity);
            var pools = Pools(village.transform, "Route village light on the snow", villagePools);
            Debug.Log("[Starlight Cabaret] Route sights: village lit, " + villagePools.Count + " pools of light on the snow (" + (pools ? pools.GetComponent<MeshFilter>().sharedMesh.vertexCount : 0) + " vertices, one draw)");
        }
        readonly List<Vector3> smokeSpots = new List<Vector3>();

        internal ParticleSystem Particles(string name, Texture2D dot, Shader shader, int most, Transform parent)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = most; main.startSpeed = 0;
            var emission = system.emission; emission.enabled = false; var shape = system.shape; shape.enabled = false;
            var paint = new Material(shader) { name = name, mainTexture = dot }; owned.Add(paint);
            var renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = paint; renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.shadowCastingMode = ShadowCastingMode.Off;
            system.Play(); return system;
        }
        internal AudioSource Voice(Transform parent, Vector3 at, float near, float far, float volume)
        {
            var go = new GameObject("Route voice"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var a = go.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = near; a.maxDistance = far; a.volume = volume; return a;
        }
        internal static AudioClip Synth(int kind)
        {
            const int hz = 22050; int n = kind == 0 ? hz * 2 : kind == 1 ? hz : hz * 3 / 2; var x = new float[n]; var rnd = new System.Random(31 + kind); float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / hz, w = (float)rnd.NextDouble() * 2 - 1;
                if (kind == 0) { lp = .93f * lp + .07f * w; x[i] = (lp * 3.2f + .4f * Mathf.Sin(2 * Mathf.PI * 52 * t)) * Mathf.Exp(-t * 2.6f) * Mathf.Min(1, t * 400); }
                else if (kind == 1) { x[i] = (rnd.NextDouble() < .006 * Mathf.Exp(-t * 2) ? 1 : 0) * w * 1.6f + x[Math.Max(0, i - 1)] * .55f; }
                else x[i] = (.45f * Mathf.Sin(2 * Mathf.PI * 1568 * t) + .25f * Mathf.Sin(2 * Mathf.PI * 3920 * t) + .15f * Mathf.Sin(2 * Mathf.PI * 2350 * t)) * Mathf.Exp(-t * 3.2f) * Mathf.Min(1, t * 2000);
            }
            var clip = AudioClip.Create(kind == 0 ? "Firework boom" : kind == 1 ? "Firework crackle" : "Route bell", n, 1, hz, false); clip.SetData(x, 0); return clip;
        }

        static int Read(string key) => CabaretNetwork.Online && CabaretNetwork.Room != null && CabaretNetwork.Room.CustomProperties[P + key] is int v ? v : 0;
        static bool Served => NativeCabaretClient.Active && CabaretNetwork.Online && CabaretNetwork.Room != null && CabaretNetwork.Room.CustomProperties.ContainsKey(P + "whistle");
        /// A sound of the mod's own (Audio/*.wav, embedded as CabaretAudio.*), or null.
        internal AudioClip Clip(string name)
        {
            using var stream = typeof(RouteSights).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav"); if (stream == null) return null;
            using var reader = new System.IO.BinaryReader(stream, System.Text.Encoding.UTF8); var clip = EventFoley.ReadPcm(reader, name); owned.Add(clip); return clip;
        }
        static float Age(int stamp) => stamp == 0 ? float.PositiveInfinity : PostRules.Age(CabaretNetwork.Timestamp, stamp);
        static void Send(string key, int value) { var room = CabaretNetwork.Room; room.SetCustomProperties(new Props { { P + key, value } }, new Props { { P + key, Read(key) } }); }

        /// The coach (0 = behind the engine) a player is in, seated or standing on its deck, or -1.
        int CoachOf(Vector3 world)
        {
            var car = ExcursionTrain.CarNear(world); if (!car) return -1;
            var local = car.InverseTransformPoint(world);
            if (Mathf.Abs(local.x) > 1.1f || Mathf.Abs(local.z) > 2.45f || local.y < -.2f || local.y > 3.4f) return -1;
            var name = car.name; int n = name.LastIndexOf(' ');
            return name.StartsWith("Guided passenger carriage ") && int.TryParse(name.Substring(n + 1), out int k) ? k - 1 : 0;
        }
        internal float CoachS(int coach) => track.Wrap(train.TravelDistance - 5.30f - coach * 4.9f);
        internal float Speed => TrainRoute.Speed;

        void Update()
        {
            Hint = "";
            if (!built || train == null) return;
            if (firebox) firebox.intensity = 1.2f + .35f * Mathf.PerlinNoise(Time.time * 3.1f, .37f);
            var cam = Camera.main; var eye = cam ? root.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            float s = train.TravelDistance;
            // What is drawn: the village within 110 m, the crane and boards within 70 m of the eye.
            bool nearVillage = ProbeShowAll || (new Vector2(eye.x, eye.z) - new Vector2(village.transform.localPosition.x, village.transform.localPosition.z)).sqrMagnitude < 110 * 110;
            if (village.activeSelf != nearVillage) village.SetActive(nearVillage);
            bool nearCrane = ProbeShowAll || (eye - crane.transform.localPosition).sqrMagnitude < 70 * 70; if (crane.activeSelf != nearCrane) crane.SetActive(nearCrane);
            for (int i = 0; i < boards.Length; i++) { bool near = ProbeShowAll || (eye - boards[i].transform.localPosition).sqrMagnitude < 70 * 70; if (boards[i].activeSelf != near) boards[i].SetActive(near); }
            Shed(s); lastS = s;
            if (nearVillage) Village(s);
            if (!Served) return;
            DressProps();
            React();
            Passenger();
        }

        // The engine whistles as it goes into the snow shed (each client at the same point of the line).
        void Shed(float s)
        {
            if (Speed > .6f && track.Delta(lastS, s) > 0 && track.Delta(lastS, ShedFrom - 3) >= 0 && track.Delta(s, ShedFrom - 3) < 0 && Time.time - shedWhistleAt > 10)
            { shedWhistleAt = Time.time; var sounds = root.GetComponentInChildren<TrainSounds>(); if (sounds) sounds.Blow(); }
        }

        float waveUntil;
        void Village(float s)
        {
            float t = Time.time;
            bool passing = Speed > .4f && s > VillageWindow.x - 15 && s < VillageWindow.y + 10;
            if (passing) waveUntil = t + 4;
            foreach (var (arm, neck, phase) in wavers)
            {
                if (neck) neck.localRotation=Quaternion.Euler(3*Mathf.Sin(t*1.37f+phase),t<waveUntil ? 24*Mathf.Sin(t*.77f+phase) : 10*Mathf.Sin(t*.63f+phase),0);
                if (!arm) continue; float target = t < waveUntil ? 134 + 26 * Mathf.Sin(t * 7 + phase) : 6;
                var e = arm.localEulerAngles; float z = Mathf.LerpAngle(e.z, target, 1 - Mathf.Exp(-6 * Time.deltaTime)); arm.localRotation = Quaternion.Euler(0, 0, z);
            }
            if (smoke && Time.frameCount % 20 == 0) foreach (var spot in smokeSpots) smoke.Emit(new ParticleSystem.EmitParams { position = village.transform.TransformPoint(spot), velocity = new Vector3(.35f, .7f, .15f), startSize = .8f, startLifetime = 5f, startColor = new Color(.55f, .58f, .65f, .5f) }, 1);
            // Fireworks: eight rockets on the server's stamp, the same for everybody.
            float age = Age(Read("show"));
            if (sparks && age < 12)
            {
                int stamp = Read("show");
                for (int k = 0; k < 8; k++)
                {
                    float at = .6f + k * 1.15f + ((stamp >> (k % 8)) & 3) * .2f;
                    if (age >= at && age - Time.deltaTime < at)
                    {
                        var rnd = new System.Random(stamp + k * 977); var where = new Vector3(-10 - (float)rnd.NextDouble() * 12, 6.5f + (float)rnd.NextDouble() * 3.5f, -18 + (float)rnd.NextDouble() * 36);
                        var colors = new[] { new Color(1f, .78f, .35f), new Color(1f, .35f, .35f), new Color(.5f, .85f, 1f), new Color(.7f, 1f, .6f), new Color(1f, .6f, .95f) };
                        var c = colors[rnd.Next(colors.Length)]; var world = village.transform.TransformPoint(where);
                        for (int q = 0; q < 80; q++) sparks.Emit(new ParticleSystem.EmitParams { position = world, velocity = Vector3.Scale(UnityEngine.Random.onUnitSphere, new Vector3(1.25f, .8f, 1.25f)) * (7f + (float)rnd.NextDouble() * 2), startSize = .6f, startLifetime = 1.6f + (float)rnd.NextDouble() * .8f, startColor = c }, 1);
                        flash.color = Color.Lerp(c, Color.white, .5f); flash.intensity = 2.2f; flash.transform.position = world;
                        if (boom) { boom.transform.position = world; boom.PlayOneShot(boomClip); boom.PlayOneShot(crackleClip, .5f); }
                    }
                    // The rocket going up before it bursts.
                    if (age >= at - .55f && age < at && Time.frameCount % 2 == 0)
                    {
                        var rnd = new System.Random(stamp + k * 977); var where = new Vector3(-10 - (float)rnd.NextDouble() * 12, 6.5f + (float)rnd.NextDouble() * 3.5f, -18 + (float)rnd.NextDouble() * 36);
                        var up = village.transform.TransformPoint(Vector3.Lerp(new Vector3(where.x, 2, where.z), where, (age - at + .55f) / .55f));
                        sparks.Emit(new ParticleSystem.EmitParams { position = up, velocity = Vector3.down * .5f, startSize = .2f, startLifetime = .5f, startColor = new Color(1f, .85f, .5f) }, 1);
                    }
                }
            }
            if (flash) flash.intensity = Mathf.MoveTowards(flash.intensity, 0, Time.deltaTime * 9);
        }

        // What the server says happened: whistle, fireworks, the bag, the bells.
        void React()
        {
            int whistle = Read("whistle");
            if (whistle != seenWhistle) { if (seenWhistle >= 0 && Age(whistle) < 1.5f && hand && cordClip && firstProp >= 0) { int c = Mathf.Clamp(Aboard(), 0, 4); if (handles[c]) { hand.transform.position = handles[c].position; hand.PlayOneShot(cordClip, .8f); } }
                if (seenWhistle >= 0 && Age(whistle) < 1.5f) { var sounds = root.GetComponentInChildren<TrainSounds>(); if (sounds) sounds.Blow(); } seenWhistle = whistle; }
            int show = Read("show");
            if (show != seenShow) { if (seenShow >= 0 && Age(show) < 2 && Aboard() >= 0) SemiFunc.UIFocusText("Ледянка отвечает фейерверком!", Color.white, new Color(1f, .85f, .45f), 3f); seenShow = show; }
            int mail = Read("mail");
            if (mail != seenMail)
            {
                if (mail != 0 && seenMail >= 0 && Age(mail) < 3)
                {
                    int by = Read("mailBy"), count = Read("mails"); string name = Name(by);
                    var pc = PlayerController.instance; bool about = Aboard() >= 0 || (pc && (root.InverseTransformPoint(pc.transform.position) - crane.transform.localPosition).magnitude < 30);
                    if (hand && mailClip && firstProp >= 0) { var b = NativeProps.Claim(firstProp + 5, out _); if (b) { hand.transform.position = b.position; hand.PlayOneShot(mailClip); } }
                    if (about) SemiFunc.UIFocusText((by == CabaretNetwork.Actor ? "Мешок с почтой у вас в руках!" : name + " снимает мешок с почтой!") + "   Всего мешков: " + count, Color.white, new Color(1f, .85f, .45f), 3.5f);
                    Debug.Log("[Starlight Cabaret] Route: the mail bag was taken by " + by + " (" + count + " in all)");
                }
                seenMail = mail;
            }
            // A coin for a bell rung from the moving train: the thrower is told (the coin stack shows it as every coin), a
            // glint of gold goes up from the bell for everybody near.
            int coin = Read("coin");
            if (coin != seenCoin)
            {
                if (seenCoin >= 0 && coin != 0 && Age(coin) < 3)
                {
                    int by = Read("coinBy"), board = Mathf.Clamp(Read("coinBoard"), 0, 3);
                    if (by == CabaretNetwork.Actor)
                    {
                        ridesCoins++; var me = Camera.main; if (hand && coinClip && me) { hand.transform.position = me.transform.position; hand.PlayOneShot(coinClip, .9f); }
                        SemiFunc.UIFocusText("+1 монетка за колокол!   (" + Mathf.Min(ridesCoins, CoinsARide) + " из " + CoinsARide + " за поездку)", Color.white, new Color(1f, .82f, .3f), 3f);
                    }
                    if (sparks && bells[board] && boards[board].activeInHierarchy)
                        for (int q = 0; q < 26; q++) sparks.Emit(new ParticleSystem.EmitParams { position = bells[board].position + Vector3.up * .1f, velocity = Vector3.up * 2.2f + UnityEngine.Random.insideUnitSphere * 1.4f, startSize = .16f, startLifetime = 1.1f, startColor = new Color(1f, .82f, .3f) }, 1);
                    if (ding && boards[board].activeInHierarchy) { ding.transform.position = bells[board].position; ding.pitch = 1.9f; ding.PlayOneShot(dingClip, .6f); }
                    Debug.Log("[Starlight Cabaret] Route: a coin to " + by + " for bell " + board + " (" + Read("coins") + " paid)");
                }
                seenCoin = coin;
            }
            for (int i = 0; i < bells.Length; i++)
            {
                int ring = Read("ring" + i);
                if (ring != seenRing[i]) { if (seenRing[i] >= 0 && Age(ring) < 2 && ding && boards[i].activeInHierarchy) { ding.transform.position = bells[i].position; ding.pitch = 1 + i * .09f; ding.PlayOneShot(dingClip); } seenRing[i] = ring; }
                float age = Age(ring);
                if (bells[i] && age < 3) bells[i].localRotation = Quaternion.Euler(0, 0, 28 * Mathf.Sin(age * 14) * Mathf.Exp(-age * 1.6f));
            }
        }
        // The coaches, found once by name (looked up every frame by the cords, it cost a millisecond a frame at a full house).
        readonly Transform[] cars = new Transform[5];
        Transform CarTransform(int coach)
        {
            if (coach < 0 || coach >= cars.Length) return null; if (cars[coach]) return cars[coach];
            var name = coach == 0 ? "Guided passenger carriage" : "Guided passenger carriage " + (coach + 1);
            foreach (Transform child in root) if (child.name == name) return cars[coach] = child; return null;
        }
        static string Name(int actor)
        {
            var room = PhotonNetwork.CurrentRoom; if (room != null && room.Players.TryGetValue(actor, out var p) && !string.IsNullOrEmpty(p.NickName)) return p.NickName;
            return "Пассажир";
        }
        int Aboard() { var pc = PlayerController.instance; if (!pc || !pc.rb) return -1; return train.OccupiedBy(CabaretNetwork.Actor) ? Mathf.Max(0, CoachOf(pc.rb.position)) : CoachOf(pc.rb.position); }

        // What a passenger is told: the cord, the bag, the bells; all with the game's own hands and the use key.
        void Passenger()
        {
            if (QuestRooms.NightRun) return;
            if (Mathf.Abs(Speed) < .05f) { if (Time.time - stoppedSince > 3) ridesCoins = 0; } else stoppedSince = Time.time;
            int coach = Aboard(); if (coach < 0 || Speed < .4f) return;
            float cs = CoachS(coach), toCrane = track.Delta(cs, MailS);
            if (Read("mail") == 0 && toCrane > -3 && toCrane < 12) { Hint = "Мешок с почтой на кране — схватите его (ЛКМ)!"; return; }
            var at = cs; bool near = Targets.Any(t => { float d = track.Delta(at, t.x); return d > -6 && d < 26; });
            if (near) { Hint = (NativeProps.InHand >= 0 && NativeProps.KindOf(NativeProps.InHand) == "snow_lump" ? "В колокол!" : "Колокола: снежок из ящика (держать E), взять — ЛКМ") + "   •   монетки " + Mathf.Min(ridesCoins, CoinsARide) + "/" + CoinsARide; return; }
            if (cs > VillageWindow.x - 20 && cs < VillageWindow.y) { Hint = "Ледянка внизу — потяните шнур свистка (ЛКМ)"; return; }
        }

        /// The use key aboard, looking at a coach's snow crate: held a moment, it packs a snowball out of it (route_world.rs).
        internal static bool Use(PlayerController pc, KeyCode key, out string hint)
        {
            hint = ""; var me = Instance;
            if (!me || !me.built || !Served || QuestRooms.NightRun || !pc || !pc.rb || !NativeCabaretClient.Implements("snow")) return false;
            if (!me.LookingAtCrate(pc, out _)) { me.holdFrom = -1; return false; }
            var grabber = PhysGrabber.instance; if ((grabber && grabber.grabbed) || NativeProps.InHand >= 0) return false;
            if (Time.unscaledTime - NativeCabaretClient.LastErrorAt < 2.5f)
            {
                string e = NativeCabaretClient.LastError;
                if (e == "crate_full") { hint = "На ящике уже три снежка — берите их рукой (ЛКМ)"; return true; }
                if (e == "no_snow_left") { hint = "Снега на снежок не осталось: возьмите те, что лежат"; return true; }
            }
            if (Time.unscaledTime < me.nextMake) { hint = "Снежок на ящике — возьмите его рукой (ЛКМ)"; me.holdFrom = -1; return true; }
            if (!KeyHeld(key)) { me.holdFrom = -1; hint = "Держать " + key + "   Слепить снежок из ящика"; return true; }
            if (me.holdFrom < 0) me.holdFrom = Time.unscaledTime;
            float k = (Time.unscaledTime - me.holdFrom) / HoldToPack;
            hint = "Лепим снежок " + new string('•', Mathf.Clamp(Mathf.CeilToInt(k * 5), 1, 5));
            if (k >= 1) me.Pack();
            return true;
        }
        void Pack()
        {
            NativeCabaretClient.PropAction(new Newtonsoft.Json.Linq.JObject { { "action", "snow_make" } });
            nextMake = Time.unscaledTime + 1.6f; holdFrom = -1;
            var pc = PlayerController.instance; if (pc && LookingAtCrate(pc, out var crate) && puff)
                for (int q = 0; q < 14; q++) puff.Emit(new ParticleSystem.EmitParams { position = crate + UnityEngine.Random.insideUnitSphere * .12f, velocity = Vector3.up * .8f + UnityEngine.Random.insideUnitSphere * .5f, startSize = .07f, startLifetime = .7f, startColor = new Color(.93f, .96f, 1f, .9f) }, 1);
            Debug.Log("[Starlight Cabaret] Route: snowball packed from a crate at s " + train.TravelDistance.ToString("F1") + " speed " + Speed.ToString("F2"));
        }
        /// Whether one aboard is within reach of one of his coach's crates and looks at it (where its ball would lie).
        bool LookingAtCrate(PlayerController pc, out Vector3 at)
        {
            at = default; int coach = Aboard(); if (coach < 0) return false;
            var car = CarTransform(coach); var cam = Camera.main; if (!car || !cam) return false;
            float best = float.MaxValue;
            foreach (var c in Crates)
            {
                var w = car.TransformPoint(c - Vector3.up * .08f); var d = w - pc.rb.position; d.y = 0; if (d.magnitude > CrateReach) continue;
                var to = w - cam.transform.position; float angle = Vector3.Angle(cam.transform.forward, to), allowed = Mathf.Clamp(Mathf.Atan2(.38f, to.magnitude) * Mathf.Rad2Deg, 9, 30);
                if (angle < allowed && angle < best) { best = angle; at = w; }
            }
            return best < float.MaxValue;
        }

        // The engine (Meshy): its body in place of the old one, on the old wheels and rods (they turn with the train,
        // TrainVisuals); the steam goes up out of its chimney.
        void DressEngine()
        {
            if (models == null || !models.Has("route_loco")) return;
            var engine = root.Find("Noel Express rigidbody"); var old = engine ? engine.Find("Excursion engine") : null; if (!old) return;
            var scale = new Vector3(1.10f, 1.12f, 1f); var turn = Quaternion.Euler(0, 180, 0);
            var body = models.Place("route_loco", engine, engine.InverseTransformPoint(old.position) - Vector3.up * Vector3.Dot(engine.InverseTransformPoint(old.position), Vector3.up), turn, scale, true);
            foreach (var r in old.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            // The chimney's top: the highest point of the front third of the body.
            var mesh = body.GetComponent<MeshFilter>().sharedMesh; var top = turn * Vector3.Scale(models.Chimney, scale);
            var stack = engine.Find("Chimney exhaust"); if (stack) stack.localPosition = body.transform.localPosition + new Vector3(0, top.y + .05f, top.z);
            // At night under the platform lamps: its headlamp lit (emissive, on the smokebox front) and the firebox glowing out of the
            // open cab (an ember-coloured plate and one small flickering light, 2.5 m, no shadows).
            try
            {
                var b = mesh.bounds; var lampAt = new Vector3(0, Mathf.Lerp(b.min.y, b.max.y, .62f), b.max.z + .02f);
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(head.GetComponent<Collider>()); head.name = "Route engine headlamp"; head.transform.SetParent(body.transform, false);
                head.transform.localPosition = lampAt; head.transform.localScale = new Vector3(.26f, .26f, .1f); head.GetComponent<MeshRenderer>().sharedMaterial = Warm();
                var ember = new Material(WardrobeModels.LitShader()) { name = "Route firebox" }; owned.Add(ember); var ec = new Color(1f, .42f, .12f);
                if (ember.HasProperty("_Color")) ember.SetColor("_Color", ec); ember.EnableKeyword("_EMISSION"); if (ember.HasProperty("_EmissionColor")) ember.SetColor("_EmissionColor", ec * 2.6f);
                var plate = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(plate.GetComponent<Collider>()); plate.name = "Route firebox door"; plate.transform.SetParent(body.transform, false);
                plate.transform.localPosition = new Vector3(0, Mathf.Lerp(b.min.y, b.max.y, .38f), b.min.z + .55f); plate.transform.localRotation = Quaternion.Euler(0, 180, 0); plate.transform.localScale = new Vector3(.5f, .38f, 1);
                plate.GetComponent<MeshRenderer>().sharedMaterial = ember;
                var glow = new GameObject("Route firebox light").AddComponent<Light>(); glow.transform.SetParent(body.transform, false); glow.transform.localPosition = plate.transform.localPosition + new Vector3(0, .2f, -.35f);
                glow.type = LightType.Point; glow.range = 2.5f; glow.intensity = 1.4f; glow.color = ec; glow.shadows = LightShadows.None; firebox = glow;
                // (2.25 int, fire/API.md) The shared flame look in the open firebox: low stove tongues and embers over the plate,
                // driving the same light; the old flicker then leaves the light to it. Off the Windows/D3D11 player: as before.
                var fx = FireFx.Create(body.transform, body.transform.TransformPoint(plate.transform.localPosition + new Vector3(0, -.12f, -.05f)), FireLook.Stove, .16f, 31, false, glow);
                if (fx) { fx.transform.localScale = Vector3.one * .8f; fx.Level = 1f; firebox = null; }
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route: engine lamps unavailable: " + e.Message); }
            Debug.Log("[Starlight Cabaret] Route: the engine's body is the generated one (" + mesh.GetIndexCount(0) / 3 + " triangles), chimney top at " + top.ToString("F2"));
        }

        // The crates: a wooden box of snow on each end wall of every coach (a heap of snow in it), as the world has them.
        void BuildCrates()
        {
            var s = new Shape();
            s.Box("Oak", new Vector3(0, 1.545f, 0), new Vector3(.34f, .15f, .24f));
            s.Box("Iron", new Vector3(0, 1.60f, .121f), new Vector3(.36f, .025f, .01f)); s.Box("Iron", new Vector3(0, 1.60f, -.121f), new Vector3(.36f, .025f, .01f));
            s.Block("Fresh snow", Vector3.zero, new Vector2(.32f, .22f), new Vector2(.20f, .12f), 1.62f, 1.66f);
            s.Block("Fresh snow", Vector3.zero, new Vector2(.20f, .12f), new Vector2(.08f, .05f), 1.66f, 1.69f);
            for (int c = 0; c < 5; c++)
            {
                var car = CarTransform(c); if (!car) continue;
                var go = new GameObject("Route snow crates"); go.transform.SetParent(car, false); crateBoxes[c] = go.transform;
                foreach (var at in Crates) Show("Route snow crate", s, go.transform, new Vector3(at.x, 0, at.z - Mathf.Sign(at.z) * .06f), Quaternion.identity);
            }
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(x => x && x.isSupported);
            if (shader)
            {
                var dot = new Texture2D(8, 8, TextureFormat.RGBA32, false) { name = "Route snow puff", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 3.5f, y - 3.5f).magnitude / 3.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d)); }
                dot.Apply(false, true); puff = Particles("Route crate puffs", dot, shader, 60, transform); var main = puff.main; main.gravityModifier = .6f;
            }
        }

        // The route's props as the world sends them: each cord's handle (a turned wooden grip on a brass ferrule, its cord up to
        // the canopy) and the mail bag.
        void DressProps()
        {
            if (firstProp >= 0 || NativeProps.Count == 0) return;
            int first = -1; for (int i = 0; i < NativeProps.Count; i++) if (NativeProps.KindOf(i) == "route_cord") { first = i; break; }
            if (first < 0 || first + 5 >= NativeProps.Count || NativeProps.KindOf(first + 5) != "route_mail") return;
            var grip = new Shape();
            grip.Block("Oak", Vector3.zero, new Vector2(.05f, .05f), new Vector2(.065f, .065f), -.10f, .03f);
            grip.Block("Oak", Vector3.zero, new Vector2(.065f, .065f), new Vector2(.04f, .04f), .03f, .07f);
            grip.Box("Brass", new Vector3(0, .085f, 0), new Vector3(.035f, .03f, .035f));
            grip.Box("Cranberry", new Vector3(0, -.105f, 0), new Vector3(.03f, .02f, .03f));
            var lineShader = new[] { "Sprites/Default", "Universal Render Pipeline/Unlit" }.Select(Shader.Find).FirstOrDefault(x => x && x.isSupported);
            for (int c = 0; c < 5; c++)
            {
                var root = NativeProps.Claim(first + c, out _); if (!root) return;
                handles[c] = Show("Route cord handle", grip, root, Vector3.zero, Quaternion.identity).transform;
                var rope = new GameObject("Route whistle cord").AddComponent<LineRenderer>(); rope.transform.SetParent(transform, false); owned.Add(rope.gameObject);
                rope.positionCount = 2; rope.widthMultiplier = .012f; rope.numCapVertices = 0; rope.shadowCastingMode = ShadowCastingMode.Off; rope.receiveShadows = false;
                if (lineShader) { var m = new Material(lineShader) { name = "Route cord" }; m.color = new Color(.78f, .70f, .52f); owned.Add(m); rope.sharedMaterial = m; }
                ropes[c] = rope;
            }
            var bagRoot = NativeProps.Claim(first + 5, out _); if (!bagRoot) return;
            bagModel = models != null && models.Has("route_mail_bag") ? models.Place("route_mail_bag", bagRoot, Vector3.zero, Quaternion.identity, Vector3.one).transform : MakeBag(bagRoot, new Vector3(0, .26f, 0));
            firstProp = first;
            Debug.Log("[Starlight Cabaret] Route: cords and mail bag dressed (props " + first + ".." + (first + 5) + ")");
        }
        // The cord drawn from under the canopy to its handle; the handle drawn where the world has it, within the cord's give of
        // its rest on this client's coach (the prop's own picture runs a little ahead or behind the coach at speed).
        void LateUpdate()
        {
            if (firstProp < 0) return;
            for (int c = 0; c < 5; c++)
            {
                var car = CarTransform(c); var handle = handles[c]; if (!car || !handle || !ropes[c]) continue;
                var rest = car.TransformPoint(Cord); var prop = handle.parent.position; var off = prop - rest;
                bool mine = NativeProps.InHand == firstProp + c;
                if (!mine) off -= Vector3.Project(off, car.forward) * .8f;
                off = Vector3.ClampMagnitude(off, CordGive); if (off.y > .04f) off.y = .04f;
                var at = rest + off; handle.position = at; handle.rotation = car.rotation;
                ropes[c].SetPosition(0, car.TransformPoint(new Vector3(Cord.x, CordTop, Cord.z))); ropes[c].SetPosition(1, at + Vector3.up * .1f);
            }
        }

        // ---- for the stand's probe (RouteViewChecks): what a passenger could do here, and where his hands and eyes go. The
        // probe does it with the game's own grabber (OverrideGrab), the use key's own call (Pack) and the throw (PropThrow).
        internal static string ProbePlan(float s)
        {
            var me = Instance; if (me == null || !Served || me.firstProp < 0) return "";
            int coach = me.Aboard(); if (coach < 0 || me.Speed < .4f) return "";
            float cs = me.CoachS(coach), toCrane = me.track.Delta(cs, MailS), toBoard = me.track.Delta(cs, Targets[1].x);
            if (Read("mail") == 0 && toCrane > -.5f && toCrane < 2.5f) return "mail";
            if (s > VillageWindow.x + 12 && s < VillageWindow.y - 20) return "cord-village";
            if (s > 30 && s < 50) return "cord";
            if (me.track.Delta(cs, Targets[3].x) > 20 && me.track.Delta(cs, Targets[3].x) < 36) return "snow";
            return "";
        }
        /// The index of the prop the probe takes for `what` ("cord": the own coach's handle, "mail": the bag), or -1.
        internal static int ProbeIndex(string what)
        {
            var me = Instance; if (me == null || me.firstProp < 0) return -1; int coach = Mathf.Max(0, me.Aboard());
            return what.StartsWith("cord") ? me.firstProp + coach : what == "mail" ? me.firstProp + 5 : -1;
        }
        /// Where the own coach's nearer crate's ball lies (world), for the eyes before the use key.
        internal static Vector3 ProbeCrate()
        {
            var me = Instance; var pc = PlayerController.instance; if (me == null || !pc) return Vector3.zero;
            var car = me.CarTransform(Mathf.Max(0, me.Aboard())); if (!car) return Vector3.zero;
            return Crates.Select(c => car.TransformPoint(c)).OrderBy(w => (w - pc.rb.position).sqrMagnitude).First();
        }
        internal static bool ProbePack() { var me = Instance; if (me == null) return false; me.Pack(); return true; }
        /// Where to look to throw from `from` at `pace` (the train's speed added by the world) so as to meet bell board 1.
        internal static Vector3 ProbeLead(Vector3 from, float pace, int target)
        {
            // As the world flies it (route_tests.rs lead): gravity, the round ball's free damping 0.2 at 50 Hz, the coach's
            // pace on top; and a ball still behind the eye leaves from the hand in front (route_world.rs route_thrown).
            var me = Instance; var cam = Camera.main; if (me == null || !cam) return Vector3.forward; var t = Targets[target]; var board = me.root.TransformPoint(me.Beside(t.x, t.y, t.z));
            int coach = Mathf.Max(0, me.Aboard()); var carry = me.root.TransformDirection(me.track.Heading(me.CoachS(coach))).normalized * me.Speed; var eye = cam.transform.position;
            Vector3 start = from, way = Solve(start, carry, pace, board);
            for (int k = 0; k < 4; k++) if (Vector3.Dot(from - eye, way) < .35f) { start = eye + way * .55f - Vector3.up * .12f; way = Solve(start, carry, pace, board); }
            return way;
        }
        static Vector3 Solve(Vector3 from, Vector3 carry, float pace, Vector3 board)
        {
            var aim = board;
            for (int i = 0; i < 40; i++) { var way = (aim - from).normalized; aim += board - Nearest(from, way * pace + carry, board); }
            return (aim - from).normalized;
        }
        static Vector3 Nearest(Vector3 from, Vector3 v, Vector3 board)
        {
            const float dt = .02f; var p = from; var best = from; float d0 = float.MaxValue;
            for (int i = 1; i < 250; i++) { v += Vector3.down * 9.81f * dt; v *= 1f / (1f + .2f * dt); p += v * dt; float d = (p - board).magnitude; if (d < d0) { d0 = d; best = p; } else if (d > d0 + 2f) break; }
            return best;
        }
        /// For the probe's close-ups: everything drawn wherever the eye is, the fox standing still beside the line.
        internal static bool ProbeShowAll;
        /// Close-up viewpoints of the route's things: name, from, to (world).
        internal static List<(string, Vector3, Vector3)> ProbeViews()
        {
            var me = Instance; var list = new List<(string, Vector3, Vector3)>(); if (me == null) return list;
            Vector3 W(float s, float side, float up) => me.root.TransformPoint(me.Beside(s, side, up));
            var engine = me.root.Find("Noel Express rigidbody"); var coach = me.CarTransform(0);
            if (engine) { list.Add(("loco-front", engine.position - engine.forward * -6.5f + engine.right * 3.5f + Vector3.up * 2.2f, engine.position + Vector3.up * 1.6f)); list.Add(("loco-side", engine.position + engine.right * -6f + Vector3.up * 1.8f, engine.position + Vector3.up * 1.4f)); }
            if (coach) { list.Add(("coach-crate-cord", coach.TransformPoint(new Vector3(-.4f, 2.6f, .9f)), coach.TransformPoint(new Vector3(.4f, 2.0f, -1.9f)))); list.Add(("coach-rear-crate", coach.TransformPoint(new Vector3(.3f, 2.5f, 0)), coach.TransformPoint(Crates[1]))); }
            list.Add(("mail-crane", W(MailS - 2.4f, -3.6f, 2.3f), W(MailS, MailSide - .3f, MailUp)));
            var t = Targets[1]; list.Add(("bell-board", W(t.x - 3f, t.y * .35f, 2.2f), W(t.x, t.y, t.z)));
            var v = me.village.transform; list.Add(("village", v.TransformPoint(new Vector3(16, 7, 0)), v.TransformPoint(new Vector3(-3, 1, 0))));
            var house = v.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Route model route_house"); if (house) list.Add(("village-house", house.TransformPoint(new Vector3(7.5f, 2.0f, 1.5f)), house.TransformPoint(new Vector3(2f, 1.3f, 0))));
            // On foot (1.65 m over the ground): a bell board, the crane, the village's sign and its lit houses.
            Vector3 F(float s, float side) { var l = me.Beside(s, side, 0); return me.root.TransformPoint(new Vector3(l.x, me.Ground(l, l.y) + 1.65f, l.z)); }
            list.Add(("foot-bell-board", F(Targets[0].x - 4, Targets[0].y * 1.6f), W(Targets[0].x, Targets[0].y, Targets[0].z)));
            list.Add(("foot-mail-crane", F(MailS + 4, MailSide - 3.5f), W(MailS, MailSide, MailUp)));
            var sign = v.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Route village sign");
            if (sign) list.Add(("foot-village-sign", sign.TransformPoint(new Vector3(5, 0, 1.5f)) + Vector3.up * 1.65f, sign.TransformPoint(new Vector3(0, 1.3f, 0))));
            list.Add(("foot-village-houses", v.TransformPoint(new Vector3(14, 0, -8)) + Vector3.up * (1.65f + me.Ground(v.localPosition + new Vector3(14, 0, -8), 0) - v.localPosition.y), v.TransformPoint(new Vector3(0, 1.5f, -10))));
            list.Add(("village-from-line-night", W(110, 4, 4.4f), v.TransformPoint(new Vector3(0, 1.5f, -12))));
            list.AddRange(RouteExtras.ProbeViews());
            return list;
        }
        internal static Vector3 ProbeBoardAt(int target) { var me = Instance; if (me == null) return Vector3.zero; var t = Targets[target]; return me.root.TransformPoint(me.Beside(t.x, t.y, t.z)); }
        internal static float ProbeToBoard(int target) { var me = Instance; if (me == null) return 999; var t = Targets[target]; var board = me.root.TransformPoint(me.Beside(t.x, t.y, t.z)); var cam = Camera.main; return cam ? (board - cam.transform.position).magnitude : 999; }
    }
}
