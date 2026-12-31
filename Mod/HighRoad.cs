using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // (2.35) The road of light over the estate. Server/src/high_road.rs has the rules and says when its foot is down; both
    // read the same plan (Server/data/sky_road.json) and work out alike how a body is held on it, how it glides from it and
    // where it comes down. Nothing of it exists until a guest comes near the belfry or somebody is up there.
    internal sealed partial class Places
    {
        Road road;

        /// For whoever has the library's flag: on the road or in the air about it.
        internal static bool Aloft(Vector3 world)
        {
            var p = world - CabaretPlugin.Origin;
            return p.y > .25f && (p.x > -23 || p.z < 0 || p.y > 9);
        }
        internal static bool OnHigh => instance && instance.road != null && instance.road.Inside;
        internal static string HighHint => OnHigh ? instance.road.Hint : "";
        /// What a foreseen step may meet: up there the road's floors and nothing else, down here everything but them.
        internal static bool OtherFloor(Collider c, bool aloft) => (instance && instance.road != null && c == instance.road.Floor) != aloft;
        internal static void EaseHigh(Vector3 position, float half, bool grounded, bool aloft, ref Vector3 velocity)
        {
            if (!aloft)
            {
                if (grounded) return;
                velocity.y = Mathf.Max(velocity.y, -RoadPlan.Glide);
                float k = Mathf.Min(2.4f / Mathf.Max(Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z), .001f), 1); velocity.x *= k; velocity.z *= k;
                return;
            }
            var r = instance ? instance.road : null; if (r?.Plan == null) return;
            r.Plan.Ease(position - Vector3.up * half - CabaretPlugin.Origin, grounded, !Road.Shut, ref velocity);
        }
        internal static bool PassHigh(Vector3 position, float half, bool grounded) => !grounded && instance && instance.road?.Plan != null && (Road.Shut || instance.road.Plan.Passes(position - Vector3.up * half - CabaretPlugin.Origin));
        /// Room::road_cross of the world: over the threshold at the foot, or low enough over open ground.
        internal static void CrossHigh(Vector3 position, float half, bool grounded, ref bool inside, ref bool gliding)
        {
            var r = instance ? instance.road : null;
            if (r?.Plan == null) { gliding = false; return; }
            var q = position - Vector3.up * half - CabaretPlugin.Origin;
            if (inside && Aloft(position))
            {
                gliding = !grounded;
                float ground = r.Plan.Open(q.x, q.z, out _, out float far);
                bool back = r.Plan.PastFoot(q, out float s) && s < 0;
                if (back || far < RoadPlan.Near && q.y < ground + RoadPlan.Down && !(!Road.Shut && r.Plan.Room(q, out float room, out _) && room > 0)) inside = false;
                return;
            }
            gliding &= !grounded && !inside;
            if (!inside && grounded && Road.Down && r.Welcome && r.Plan.PastFoot(q, out float past) && past > .35f) inside = true;
        }

        internal sealed class RoadPlan
        {
            internal const float Glide = 4, Hold = 9.5f, Pull = 4, Near = .95f, Down = 2.2f, Edge = .55f;
            internal Vector4[] Samples, Pads;
            internal Vector2[] Stars;
            string[] land, ground, barLand, barGround;
            int left, front, columns;

            internal static RoadPlan Read()
            {
                using var stream = typeof(Places).Assembly.GetManifestResourceStream("HighRoad.plan");
                using var file = new StreamReader(stream);
                var j = JObject.Parse(file.ReadToEnd());
                Vector4 Four(JToken t) => new((float)t[0], (float)t[1], (float)t[2], (float)t[3]);
                var p = new RoadPlan
                {
                    Samples = j["road"].Select(Four).ToArray(), Pads = j["pads"].Select(Four).ToArray(),
                    Stars = j["stars"].Select(t => new Vector2((float)t[0], (float)t[1])).ToArray(),
                    land = j["land"].Select(t => (string)t).ToArray(), ground = j["ground"].Select(t => (string)t).ToArray(),
                    left = (int)j["corner"][0], front = (int)j["corner"][1],
                };
                p.columns = p.ground[0].Length;
                // Where the bar stands nobody is put down (Server/src/bar_place.rs): the rows as they are with it.
                p.barLand = (string[])p.land.Clone(); p.barGround = (string[])p.ground.Clone(); foreach (var row in Bar.Plan["land"]) { p.barLand[(int)row[0]] = (string)row[1]; p.barGround[(int)row[0]] = (string)row[2]; }
                return p;
            }

            /// How much floor there is to the nearest side (negative: beside it), and the way out to that side.
            internal bool Room(Vector3 q, out float room, out Vector2 way)
            {
                float best = float.NegativeInfinity; var to = Vector2.zero; bool any = false;
                void Take(float r, float ox, float oz, float y)
                {
                    float up = q.y - y;
                    if (up < -.6f || up >= 4 || any && r <= best) return;
                    any = true; best = r; to = new Vector2(ox, oz);
                }
                foreach (var pad in Pads)
                {
                    float dx = q.x - pad.x, dz = q.z - pad.z, far = Mathf.Max(Mathf.Sqrt(dx * dx + dz * dz), .001f);
                    Take(pad.w - far, dx / far, dz / far, pad.y);
                }
                for (int i = 1; i < Samples.Length; i++)
                {
                    var a = Samples[i - 1]; var b = Samples[i];
                    if (a.w == 0 || b.w == 0) continue;
                    float ex = b.x - a.x, ez = b.z - a.z, lengthy = ex * ex + ez * ez, t = ((q.x - a.x) * ex + (q.z - a.z) * ez) / lengthy;
                    if (t < -.02f || t > 1.02f) continue;
                    float l = Mathf.Sqrt(lengthy), side = ((q.x - a.x) * ez - (q.z - a.z) * ex) / l, s = side < 0 ? -1 : 1;
                    Take(a.w - Mathf.Abs(side), s * ez / l, -s * ex / l, a.y + (b.y - a.y) * t);
                }
                room = best; way = to;
                return any;
            }
            /// RoadPlan::passes of the world: in the air with a floor over the feet and none under them, nothing is met.
            internal bool Passes(Vector3 q)
            {
                bool over = false, under = false;
                void Take(float r, float y) { float up = q.y - y; over |= r > -.35f && up > -2 && up < -.06f; under |= r > 0 && up >= -.06f && up < 4; }
                foreach (var p in Pads) Take(p.w - Mathf.Sqrt((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z)), p.y);
                for (int i = 1; i < Samples.Length; i++)
                {
                    var a = Samples[i - 1]; var b = Samples[i]; if (a.w == 0 || b.w == 0) continue;
                    float ex = b.x - a.x, ez = b.z - a.z, lengthy = ex * ex + ez * ez, t = ((q.x - a.x) * ex + (q.z - a.z) * ez) / lengthy; if (t < -.02f || t > 1.02f) continue;
                    Take(a.w - Mathf.Abs(((q.x - a.x) * ez - (q.z - a.z) * ex) / Mathf.Sqrt(lengthy)), a.y + (b.y - a.y) * t);
                }
                return over && !under;
            }
            /// The way to the nearest open ground and how far that is (0: right below); how high it is.
            internal float Open(float x, float z, out Vector2 way, out float far)
            {
                int cx = Mathf.FloorToInt(x) - left, cz = Mathf.FloorToInt(z) - front, c = Mathf.Clamp(cx, 0, columns - 1), r = Mathf.Clamp(cz, 0, land.Length - 1);
                int Letter(string s, int i) => s[i] == '~' ? '\\' : s[i];
                bool bar = Bar.Supported; string cells = (bar ? barLand : land)[r]; int a = Letter(cells, 2 * c) - 80, b = Letter(cells, 2 * c + 1) - 80;
                float height = (Letter((bar ? barGround : ground)[r], c) - 48) / 10f - .4f;
                way = Vector2.zero; far = 0;
                if (a == 0 && b == 0 && c == cx && r == cz) return height;
                float tx = left + c + .5f + a - x, tz = front + r + .5f + b - z;
                far = Mathf.Max(Mathf.Sqrt(tx * tx + tz * tz), .001f); way = new Vector2(tx / far, tz / far);
                return height;
            }
            internal bool PastFoot(Vector3 q, out float along)
            {
                var a = Samples[0]; var b = Samples[2];
                float ex = b.x - a.x, ez = b.z - a.z, l = Mathf.Sqrt(ex * ex + ez * ez);
                along = ((q.x - a.x) * ex + (q.z - a.z) * ez) / l;
                float side = ((q.x - a.x) * ez - (q.z - a.z) * ex) / l, y = a.y + (b.y - a.y) * along / l;
                return along > -1.6f && along < 2.6f && Mathf.Abs(side) < a.w && Mathf.Abs(q.y - y) < .5f;
            }
            /// RoadPlan::ease of the world, to the letter.
            internal void Ease(Vector3 q, bool grounded, bool solid, ref Vector3 v)
            {
                float room = 0; var side = Vector2.zero;
                bool on = solid && Room(q, out room, out side);
                if (grounded)
                {
                    if (!on) return;
                    float outward = v.x * side.x + v.z * side.y, most = Mathf.Clamp01((room - .12f) / Edge) * 5.5f;
                    if (outward > most) { v.x -= side.x * (outward - most); v.z -= side.y * (outward - most); }
                    return;
                }
                bool over = on && room > 0;
                Open(q.x, q.z, out var to, out float far);
                bool astray = !over && far > 0 && q.y < Hold + 6;
                if (astray)
                {
                    float pull = Mathf.Clamp01((Hold + 6 - q.y) / 6) * Mathf.Clamp(Mathf.Max(far / 2.5f, (Hold + 2 - q.y) / 2), .2f, 1);
                    float against = Mathf.Min(v.x * to.x + v.z * to.y, 0) * pull;
                    v.x -= to.x * against; v.x += (to.x * Pull - v.x) * .2f * pull;
                    v.z -= to.y * against; v.z += (to.y * Pull - v.z) * .2f * pull;
                }
                v.y = Mathf.Max(v.y, -(astray && far > Near ? Glide * Mathf.Clamp01((q.y - Hold) / 3) : Glide));
            }
        }

        sealed partial class Road
        {
            const string Key = "StarlightCabaret.high";
            readonly Places room;
            readonly List<UnityEngine.Object> made = new();
            Task<RoadPlan> reading;
            Transform root;
            bool building, ready;
            int saidFor = -1;
            ulong saidIn;
            float usedAt = -999, saidAt = -99;
            internal RoadPlan Plan { get; private set; }
            internal MeshCollider Floor { get; private set; }
            internal bool Inside { get; private set; }
            /// The world knows this client can see the road.
            internal bool Welcome { get; private set; }

            internal Road(Places places) { room = places; Camera.onPreCull += Before; }
            internal void Dispose() { Camera.onPreCull -= Before; Unveil(); Clear(); ClearFigure(); ClearSparks(); }

            static bool Known => NativeCabaretClient.Implements("high_road2");
            static int[] Row => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties[Key] as int[];
            static int Stamp(int i) => Row is int[] a && a.Length > i ? a[i] : 0;
            static float Since(int i) => Stamp(i) == 0 ? float.PositiveInfinity : PostRules.Age(EstateCue.Clock, Stamp(i));
            internal static bool Shut => Stamp(3) != 0;
            /// The foot is on the knoll.
            internal static bool Down => Stamp(1) != 0 && unchecked(EstateCue.Clock - Stamp(1)) < 0;
            static float Struck => Since(0);
            static float Flare { get { float t = Since(2) % 210; return !(t >= 0) || t > 50 ? 0 : Mathf.SmoothStep(0, 1, t / 5) * (1 - Mathf.SmoothStep(0, 1, (t - 43) / 7)); } }

            internal void Tick()
            {
                var pc = PlayerController.instance;
                if (!pc || !pc.rb || !Known) { if (Inside) Go(false); if (ready) Clear(); NoSparks(); called = 0; ClearFigure(); Welcome = false; return; }
                var body = pc.rb.position;
                bool inside = NativeCabaretClient.InDoorway && Aloft(body);
                if (inside != Inside) Go(inside);
                // The road is there for the ground from a strike that counts until its foot has gone up again, and not a moment besides.
                called = Mathf.MoveTowards(called, Down && !Shut ? 1 : 0, Mathf.Min(Time.unscaledDeltaTime, .1f) / (Down ? 1.2f : 3.5f));
                Figure(); Sky();
                if (Plan == null)
                {
                    reading ??= Task.Run(RoadPlan.Read);
                    if (!reading.IsCompleted) return;
                    if (reading.IsFaulted) return;
                    Plan = reading.Result;
                }
                var foot = CabaretPlugin.Origin + (Vector3)Plan.Samples[0];
                bool near = !NativeCabaretClient.InDoorway && (body - foot).sqrMagnitude < 46 * 46;
                bool others = Up();
                if (inside || near) usedAt = Time.unscaledTime;
                if (!ready && !building && Time.unscaledTime - usedAt < 1) room.StartCoroutine(Guarded());
                if (ready && Time.unscaledTime - usedAt > 60) { Clear(); return; }
                if (!ready) { if (others) Walkers(); else NoSparks(); return; }
                // (Said again now and then: the world may have started anew since, or this guest come back under another number.)
                if (saidFor != CabaretNetwork.Actor || saidIn != NativeCabaretClient.Epoch)
                {
                    saidFor = CabaretNetwork.Actor;
                    saidIn = NativeCabaretClient.Epoch;
                    Welcome = false;
                    ResetStars();
                }
                if (near && (!Welcome || Time.unscaledTime - saidAt > 12)) { saidAt = Time.unscaledTime; NativeCabaretClient.AskProperty("StarlightCabaret.high.ready", 1); Welcome = true; }
                bool solid = inside || Down && (body - foot).sqrMagnitude < 100;
                if (Floor && Floor.enabled != solid) Floor.enabled = solid;
                Light();
                Walkers();
                Listen();
                Observe();
                if (inside) { Thin(body); Sort(body); } else if (near) Foresee();
            }

            float edgeFor;
            /// Whoever stands pushing at the side for a while is told the one thing there is to know: down is soft.
            internal string Hint
            {
                get
                {
                    var pc = PlayerController.instance; var eye = Camera.main;
                    if (!Inside || !ready || Shut || !pc || !pc.rb || !eye || !NativeCabaretClient.Grounded) { edgeFor = 0; return ""; }
                    var forward = eye.transform.forward;
                    bool pushing = Plan.Room(Local(pc.rb.position), out float wide, out var way) && wide > 0 && wide < .45f && Vector2.Dot(new Vector2(forward.x, forward.z).normalized, way) > .45f;
                    edgeFor = pushing ? edgeFor + Time.unscaledDeltaTime : 0;
                    return edgeFor > .9f ? L.T("Прыгай: вниз лететь мягко") : "";
                }
            }

            void Go(bool inside)
            {
                Inside = inside; edgeFor = 0;
                if (inside) Leave(); else { Thick(); BeginLanding(); }
            }

            // ---- building, a piece a frame
            IEnumerator Guarded()
            {
                building = true;
                var steps = Build();
                while (true)
                {
                    object now;
                    try { if (!steps.MoveNext()) break; now = steps.Current; }
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] High road: " + e); Clear(); building = false; usedAt = -999; yield break; }
                    yield return now;
                }
                building = false; ready = true;
            }

            IEnumerator Build()
            {
                root = new GameObject("High road").transform;
                root.SetParent(room.transform, false);
                made.Add(root.gameObject);
                BuildFloor();
                yield return null;
                var look = BuildLook();
                while (look.MoveNext()) yield return look.Current;
                var hall = BuildHall();
                while (hall.MoveNext()) yield return hall.Current;
                // Drawn once each while nothing of it shows: the first sight of a cloud must not cost a stumble.
                silk = Paint("HighSilk", "Parachute of light", 3030); shadeMesh = Take(art.Canopy); threadMesh = Take(art.Threads); var first = Made(); Lit(first, 0);
                foreach (var m in new[] { sheet, hem, great, cloud, ice, deep, vale, coat, silk }) if (m && m.HasProperty(ShowId)) m.SetFloat(ShowId, 0);
                if (pool) pool.enabled = true;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r || !r.gameObject.activeInHierarchy) continue;
                    r.localBounds = new Bounds(Vector3.zero, Vector3.one * 4000);
                    yield return null; yield return null;
                    if (r) r.ResetLocalBounds(); // (not what they were: some of these meshes are empty as yet, and would be left out of every picture but one of the map's middle)
                }
                if (pool) pool.enabled = false;
                first.T.gameObject.SetActive(false); spare.Add(first);
                // The robot's parts are read back here, on the way to the belfry, and not at the first step up.
                yield return null; beyond ??= new GuestsAfar(root); GuestBody.Foresee();
            }

            void BuildFloor()
            {
                var v = new List<Vector3>(); var f = new List<int>();
                int first = 0;
                for (int i = 0; i < Plan.Samples.Length; i++)
                {
                    var r = Plan.Samples[i];
                    if (r.w == 0) { first = i + 1; continue; }
                    var side = Side(i) * r.w; int k = v.Count;
                    v.Add((Vector3)r - side); v.Add((Vector3)r + side);
                    if (i > first) f.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 });
                }
                foreach (var pad in Plan.Pads)
                {
                    int k = v.Count; v.Add(pad);
                    for (int i = 0; i < 40; i++)
                    {
                        float a = i * Mathf.PI / 20;
                        v.Add(new Vector3(pad.x + pad.w * Mathf.Sin(a), pad.y, pad.z + pad.w * Mathf.Cos(a)));
                        f.AddRange(new[] { k, k + 1 + i, k + 1 + (i + 1) % 40 });
                    }
                }
                // Facing up, all of it.
                for (int i = 0; i < f.Count; i += 3)
                    if (Vector3.Cross(v[f[i + 1]] - v[f[i]], v[f[i + 2]] - v[f[i]]).y < 0) (f[i + 1], f[i + 2]) = (f[i + 2], f[i + 1]);
                for (int i = 0; i < Plan.Samples.Length; i++)
                {
                    var r = Plan.Samples[i]; if (r.w == 0) continue;
                    bool head = i == 0 || Plan.Samples[i - 1].w == 0, tail = i + 1 == Plan.Samples.Length || Plan.Samples[i + 1].w == 0;
                    if (!head && !tail || r.y < 5 || Plan.Pads.Any(p => new Vector2(p.x - r.x, p.z - r.z).magnitude < p.w - .05f && Mathf.Abs(p.y - r.y) < .3f)) continue;
                    var side = Side(i) * r.w; int k = v.Count;
                    foreach (float hang in new[] { 0, 1.2f }) { v.Add((Vector3)r - side - Vector3.up * hang); v.Add((Vector3)r + side - Vector3.up * hang); }
                    f.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2, k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                }
                var mesh = new Mesh { name = "High road floor" }; mesh.SetVertices(v); mesh.SetTriangles(f, 0); mesh.RecalculateNormals(); made.Add(mesh);
                var go = new GameObject("High road floor") { layer = room.gameObject.layer };
                go.transform.SetParent(root, false);
                Floor = go.AddComponent<MeshCollider>(); Floor.sharedMesh = mesh; Floor.enabled = Inside;
                CabaretGround.Mark(Floor, room.transform, global::Materials.Type.Ice);
            }
            /// To the right of the road at one of its samples.
            Vector3 Side(int i) => HighRoadArt.Side(Plan.Samples, i);

            Material Paint(string shader, string name, int queue = -1, bool dark = true)
            {
                var m = new Material(FestiveShaders.Find("StarlightCabaret/" + shader, Shader.Find("Sprites/Default"))) { name = name };
                if (queue > 0) m.renderQueue = queue;
                if (dark && m.HasProperty(ShowId)) m.SetFloat(ShowId, 0); // (nothing of it shows while it is being built)
                made.Add(m);
                return m;
            }
            MeshRenderer Put(string name, Transform parent, Mesh mesh, Material material)
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return r;
            }

            void Clear()
            {
                Thick(); Unscout(); looked = 0;
                ready = Welcome = false;
                ClearSound(); ClearLook(); ClearHall(); beyond?.Clear(); beyond = null;
                foreach (var o in made) if (o) Destroy(o);
                made.Clear(); within = 0;
                root = null; Floor = null;
            }
        }
    }
}
