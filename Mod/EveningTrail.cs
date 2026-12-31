using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// Places in words, for the device in the hand (EveningDevice): the public ones only. Whoever is anywhere else (the
    /// library, the workshop, the roofs, the cellars…) is simply out of doors: the words never tell that there is more.
    internal static class EveningPlaces
    {
        /// Where the signposts point (Signposts fills it): hall, station, market, booth, pond; in the venue's own metres.
        internal static readonly Dictionary<string, Vector2> Spots = new();
        internal static Vector3 Local(JObject row)
        {
            var at = row?["position"] as JArray;
            var o = NativeCabaretClient.World?["map"]?["origin"] as JArray;
            if (at == null || at.Count < 3) return Vector3.positiveInfinity;
            var p = new Vector3((float)at[0], (float)at[1], (float)at[2]);
            return o != null && o.Count >= 3 ? p - new Vector3((float)o[0], (float)o[1], (float)o[2]) : p - CabaretPlugin.Origin;
        }
        /// On the estate's open ground or in the hall, where anybody may be named and led to.
        internal static bool Public(JObject row) => row != null && (bool?)row["doorway"] != true && Open(Local(row));
        internal static bool Open(Vector3 p)
        {
            if (float.IsInfinity(p.x) || p.x < -46 || p.x > 49 || p.z < -70 || p.z > 33 || p.y < -1.1f || p.y > 3.4f) return false;
            // The places one finds by oneself: near them a trail neither ends nor passes.
            foreach (var s in Found) if ((new Vector2(p.x, p.z) - s).sqrMagnitude < 3.6f * 3.6f) return false;
            return true;
        }
        internal static readonly Vector2[] Found = { new(-42.25f, 24.35f), new(36.8f, -59.2f), new(-39.4f, -63.5f), new(-24, -63.2f), new(39.1f, -28.2f) };

        internal static string Word(JObject row)
        {
            string wing = PlayerList.RoomName(row?["wing"]);
            if (wing != null) return wing;
            if ((bool?)row?["riding"] == true && !PrisonEscape.Runs((int?)row["actor"] ?? 0)) return L.T("поезд");
            if (!Public(row)) return L.T("на улице");
            return Of(Local(row));
        }
        internal static string Of(Vector3 p)
        {
            if (Mathf.Abs(p.x) <= 7.5f && Mathf.Abs(p.z) <= 7.5f) return L.T("зал");
            if (Bar.Supported && Bar.Within(p)) return L.T("бар");
            if (PartyGame.Pond.Contains(new Vector2(p.x, p.z))) return L.T("пруд");
            string best = null; float near = 10;
            foreach (var s in Spots)
            {
                float d = Vector2.Distance(s.Value, new Vector2(p.x, p.z)), reach = s.Key == "booth" ? 4 : s.Key == "hall" ? 0 : 9;
                if (d < reach && d < near) { near = d; best = s.Key; }
            }
            return best == "station" ? L.T("вокзал") : best == "market" ? L.T("рынок") : best == "booth" ? L.T("фотобудка") : L.T("на улице");
        }
        /// The world's own word for where a call came from (evening.rs evening_place).
        internal static string Named(string code) => code == "hall" ? L.T("зал") : code == "bar" ? L.T("бар") : code == "pond" ? L.T("пруд") : code == "station" ? L.T("вокзал") : code == "market" ? L.T("рынок") : code == "booth" ? L.T("фотобудка") : L.T("на улице");
        /// "К пруду": where a call comes from.
        internal static string Towards(string place) =>
            place == L.T("зал") ? L.T("в зал") : place == L.T("бар") ? L.T("в бар") : place == L.T("пруд") ? L.T("к пруду") : place == L.T("вокзал") ? L.T("на вокзал") :
            place == L.T("рынок") ? L.T("на рынок") : place == L.T("фотобудка") ? L.T("к фотобудке") : L.T("к себе");
    }

    /// The way to a friend: seen by the one who asked for it and by nobody else. It is looked for on the estate's own
    /// colliders, a little every frame, on foot only (steps, no jumps); a guiding star leads along it (GuideStar, drawn by CallSignal).
    [DefaultExecutionOrder(15700)]
    internal sealed class EveningTrail : MonoBehaviour
    {
        const float Cell = .5f, Budget = .0025f, Reach = 26, Gap = .62f;
        const int Most = 40000;
        static EveningTrail instance;
        internal static int Goal { get; private set; }
        internal static string Said { get; private set; } = "";
        internal static float SaidAt { get; private set; } = -100;
        internal static bool On => Goal != 0;
        /// Not a guest but a place: the great tree, a few steps before its stage on the side one comes from.
        internal const int Tree = -1; static Vector3 spot;
        internal static float Length => instance ? instance.length : 0;
        internal static bool Ready => instance && instance.way.Count > 1;
        /// Metres still to go from where I am, along the way.
        internal static float Left => Ready ? Mathf.Max(0, instance.length - instance.gone) : Length;
        /// Where the friend stands to whom I am being led; nobody as long as there is no way.
        internal static Vector3? Friend => Ready && !instance.refused && Goal == Tree ? spot : Ready && !instance.refused && NativeCabaretClient.PlayerRow(Goal) is JObject row && EveningDevice.Findable(row) ? CallSignal.Standing(Goal, row) : (Vector3?)null;

        internal static void To(int actor)
        {
            if (!instance) { var go = new GameObject("Evening trail"); DontDestroyOnLoad(go); instance = go.AddComponent<EveningTrail>(); }
            if (Goal == actor) { Stop(""); return; }
            if (actor == Tree) { if (GreatTree.Foot is not { } foot || !PlayerController.instance || !PlayerController.instance.rb) return; var side = Feet - foot; side.y = 0; spot = foot + Vector3.down * GreatTree.Stage + (side.sqrMagnitude > 1 ? side.normalized : Vector3.right) * 7.5f; }
            Stop(""); Goal = actor; instance.refused = false; instance.asked = Time.unscaledTime; CallSignal.Begin(actor); instance.Begin();
        }
        /// Every «no» sounds the same and takes the same while to come, whatever the reason: an operator, a train, a quest
        /// room, no way on foot, or a place nobody is to hear of. So the answer tells nothing.
        const float Thinks = 2.4f;
        void Refuse()
        {
            searching = false; way.Clear(); refused = true; CallSignal.Star?.Lose(); if (drawn) drawn.enabled = false;
            if (Time.unscaledTime - asked >= Thinks) Stop(L.T("Сейчас не найти"));
        }
        bool refused; float asked;
        internal static bool Thinking => instance && Goal != 0 && instance.way.Count == 0;
        internal static void Stop(string why, bool there = false)
        {
            if (Goal != 0) CallSignal.End(there && Goal == Tree ? spot : there && NativeCabaretClient.PlayerRow(Goal) is JObject row ? CallSignal.Standing(Goal, row) : (Vector3?)null, PlayerController.instance && PlayerController.instance.rb ? Feet : Vector3.zero);
            Goal = 0; Said = why; SaidAt = Time.unscaledTime;
            if (instance) { instance.way.Clear(); instance.open.Clear(); instance.searching = false; instance.length = 0; if (instance.drawn) instance.drawn.enabled = false; }
        }

        // ---- the search
        readonly struct Key : IEquatable<Key>
        {
            internal readonly int X, Z, H;
            internal Key(int x, int z, int h) { X = x; Z = z; H = h; }
            public bool Equals(Key o) => X == o.X && Z == o.Z && H == o.H;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode() => (X * 73856093) ^ (Z * 19349663) ^ (H * 83492791);
        }
        sealed class Node { internal Vector3 At; internal float Cost; internal Key From; internal bool Done; }
        readonly Dictionary<Key, Node> nodes = new();
        readonly List<(float rank, Key key)> open = new();
        readonly List<Vector3> way = new();
        static readonly RaycastHit[] hits = new RaycastHit[24];
        static readonly Collider[] touch = new Collider[24];
        bool searching; float begun, nearest, sightCost = -1; Key sightKey; int nearestAt; Key nearestKey; Vector3 start, goal; float again, length, planned, gone; int looked;

        internal static Vector3 Feet
        {
            get
            {
                var pc = PlayerController.instance;
                var p = pc.rb.position;
                return pc.col && pc.col.enabled ? new Vector3(p.x, pc.col.bounds.min.y, p.z) : p;
            }
        }
        internal static bool Fixed(Collider c) => !c.attachedRigidbody && !c.GetComponentInParent<PlayerController>() && !c.GetComponentInParent<PlayerAvatar>();
        /// The ground a guest can stand on there, near the height they come from.
        static bool Stand(Vector3 p, float feet, out float ground)
        {
            ground = float.MinValue;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, feet + .62f, p.z), Vector3.down, hits, 1.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (hits[i].normal.y > .6f && hits[i].point.y > ground && Fixed(hits[i].collider)) ground = hits[i].point.y;
            if (ground == float.MinValue) return false;
            n = Physics.OverlapCapsuleNonAlloc(new Vector3(p.x, ground + .68f, p.z), new Vector3(p.x, ground + 1.0f, p.z), .27f, touch, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Fixed(touch[i])) return false;
            return true;
        }
        /// The same, remembered: every cell is asked for by up to eight neighbours.
        readonly Dictionary<Key, float> grounds = new();
        bool Ground(int x, int z, float feet, out float ground)
        {
            var k = new Key(x, z, Mathf.RoundToInt((feet - start.y) / .3f));
            if (!grounds.TryGetValue(k, out ground)) { if (!Stand(new Vector3(start.x + x * Cell, feet, start.z + z * Cell), feet, out ground)) ground = float.MinValue; grounds[k] = ground; }
            return ground > float.MinValue;
        }
        /// From one cell to the next on foot: level, or by stairs, where the ground between them is half-way up.
        static bool Steps(Vector3 a, Vector3 b)
        {
            float rise = Mathf.Abs(b.y - a.y); if (rise <= .30f) return true; if (rise > .62f) return false;
            var m = (a + b) * .5f; return Stand(m, Mathf.Min(a.y, b.y) + rise * .5f, out float mid) && Mathf.Abs(mid - a.y) <= .36f && Mathf.Abs(b.y - mid) <= .36f;
        }
        static bool Sees(Vector3 feet, Vector3 friend)
        {
            Vector3 a = feet + Vector3.up * 1.1f, way = friend + Vector3.up * .5f - a; int n = Physics.RaycastNonAlloc(a, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Fixed(hits[i].collider)) return false;
            return true;
        }
        bool Target(out Vector3 at)
        {
            if (Goal == Tree) { at = spot; return true; }
            var row = NativeCabaretClient.PlayerRow(Goal); at = default;
            if (row == null || (bool?)row["removed"] == true) { Stop(L.T("Гость ушёл")); return false; }
            if (!EveningDevice.Findable(row)) { Refuse(); return false; }
            at = EveningPlaces.Local(row) + CabaretPlugin.Origin; return true;
        }
        /// Whoever is not on the open ground or in the hall themselves (the train, a quest room, the mine) is led nowhere.
        internal static bool Kept(JObject mine) => mine != null && (!EveningPlaces.Public(mine) || PlayerList.RoomName(mine["wing"]) != null || (bool?)mine["riding"] == true);
        void Begin()
        {
            if (!Target(out goal)) return;
            var mine = StageRoles.Mine;
            if (Kept(mine)) { Refuse(); return; }
            start = Feet; begun = Time.unscaledTime; grounds.Clear(); nodes.Clear(); open.Clear(); looked = nearestAt = 0; nearest = float.MaxValue; sightCost = -1; searching = true;
            var k = new Key(0, 0, 0); nodes[k] = new Node { At = start, From = k }; Push(Rank(start), k);
        }
        float Rank(Vector3 p) { float x = Mathf.Abs(p.x - goal.x), z = Mathf.Abs(p.z - goal.z); return Mathf.Max(x, z) + .414f * Mathf.Min(x, z); }
        void Push(float rank, Key key)
        {
            open.Add((rank, key)); int i = open.Count - 1;
            while (i > 0) { int up = (i - 1) / 2; if (open[up].rank <= open[i].rank) break; (open[up], open[i]) = (open[i], open[up]); i = up; }
        }
        Key Pop()
        {
            var top = open[0].key; int last = open.Count - 1; open[0] = open[last]; open.RemoveAt(last); int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < open.Count && open[l].rank < open[m].rank) m = l;
                if (r < open.Count && open[r].rank < open[m].rank) m = r;
                if (m == i) return top; (open[m], open[i]) = (open[i], open[m]); i = m;
            }
        }
        void Search()
        {
            float until = Time.realtimeSinceStartup + Budget;
            while (Time.realtimeSinceStartup < until)
            {
                // A friend behind a counter or among the instruments: as near to them as one can walk.
                bool near = nearest < 5;
                if (open.Count == 0 || looked > Most || looked - nearestAt > (near ? 3000 : 16000) || way.Count == 0 && Time.unscaledTime - asked > (looked > 6000 ? Thinks : Thinks * 3))
                {
                    if (near) { Trace(nearestKey); return; }
                    searching = false; Debug.Log("[Starlight Cabaret] Evening trail: no way, " + looked + " cells looked at in " + (Time.unscaledTime - begun).ToString("F1") + " s");
                    if (way.Count == 0) Refuse(); return;
                }
                var k = Pop(); var node = nodes[k]; if (node.Done) continue; node.Done = true; looked++;
                var d = node.At - goal;
                float left = Mathf.Sqrt(d.x * d.x + d.z * d.z) + Mathf.Max(0, Mathf.Abs(d.y) - 1.2f) * 3; if (left < nearest - .2f) { nearest = left; nearestAt = looked; nearestKey = k; }
                // In plain sight a few steps off, on the stage or over a rail: that is there. No long way round to stand beside them.
                if (sightCost < 0 && left < 4 && Sees(node.At, goal)) { sightCost = node.Cost; sightKey = k; }
                if (sightCost >= 0 && node.Cost > sightCost * 1.8f + 10) { Trace(sightKey); return; }
                if (d.x * d.x + d.z * d.z < 1.3f * 1.3f && Mathf.Abs(d.y) < 2.2f) { Trace(k); return; }
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        var p = new Vector3(start.x + (k.X + dx) * Cell, node.At.y, start.z + (k.Z + dz) * Cell);
                        if (!EveningPlaces.Open(p - CabaretPlugin.Origin) || !Ground(k.X + dx, k.Z + dz, node.At.y, out float g) || !Steps(node.At, new Vector3(p.x, g, p.z))) continue;
                        // Round a corner, not across it.
                        if (dx != 0 && dz != 0 && (!Ground(k.X + dx, k.Z, node.At.y, out _) || !Ground(k.X, k.Z + dz, node.At.y, out _))) continue;
                        p.y = g; var next = new Key(k.X + dx, k.Z + dz, Mathf.RoundToInt((g - start.y) / 1.2f));
                        float cost = node.Cost + (dx != 0 && dz != 0 ? 1.414f : 1) * Cell + Mathf.Abs(g - node.At.y) * .6f;
                        if (nodes.TryGetValue(next, out var was)) { if (was.Done || was.Cost <= cost) continue; was.Cost = cost; was.From = k; was.At = p; }
                        else nodes[next] = new Node { At = p, Cost = cost, From = k };
                        Push(cost + Rank(p) * 1.25f, next);
                    }
            }
        }
        void Trace(Key k)
        {
            searching = false; planned = Time.unscaledTime; way.Clear();
            var back = new List<Vector3>();
            for (int i = 0; i < 4000; i++) { var n = nodes[k]; back.Add(n.At); if (n.From.Equals(k)) break; k = n.From; }
            back.Reverse();
            // The staircase of the cells drawn out into a line a person would walk.
            for (int round = 0; round < 3; round++) for (int i = 1; i < back.Count - 1; i++) { var m = (back[i - 1] + back[i + 1] + back[i] * 2) * .25f; m.y = back[i].y; back[i] = m; }
            way.AddRange(back); length = 0; for (int i = 1; i < way.Count; i++) length += Vector3.Distance(way[i - 1], way[i]);
            nodes.Clear(); open.Clear(); CallSignal.Star?.Way(way);
            Debug.Log("[Starlight Cabaret] Evening trail: " + length.ToString("F1") + " m, " + looked + " cells looked at in " + (Time.unscaledTime - begun).ToString("F1") + " s");
        }

        // ---- the way as plain sparks: only where the star's own shaders cannot be had
        MeshRenderer drawn; Mesh mesh; Material paint; Texture2D soft;
        readonly List<Vector3> verts = new(); readonly List<Color> inks = new(); readonly List<Vector2> uvs = new(); readonly List<int> tris = new();
        void Awake()
        {
            instance = this;
            soft = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Trail spark", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[64 * 64];
            for (int i = 0; i < px.Length; i++) { float x = (i % 64 - 31.5f) / 32, y = (i / 64 - 31.5f) / 32, r = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)); px[i] = new Color(1, 1, 1, Mathf.Clamp01(r * r * .55f + Mathf.SmoothStep(0, 1, (r - .62f) * 5) * .9f)); }
            soft.SetPixels32(px); soft.Apply(true, true);
            paint = new Material(Shader.Find("Sprites/Default")) { name = "Evening trail", mainTexture = soft, renderQueue = 3005 };
            mesh = new Mesh { name = "Evening trail" }; mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; drawn = gameObject.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = paint; drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; drawn.receiveShadows = false; drawn.enabled = false;
        }
        void OnDestroy() { Destroy(soft); Destroy(paint); Destroy(mesh); if (instance == this) { instance = null; Goal = 0; } }
        void LateUpdate()
        {
            if (Goal == 0) return;
            if (!NativeCabaretClient.Active || !PlayerController.instance || !PlayerController.instance.rb) { Stop(""); return; }
            if (PartyGame.Running) { Stop(L.T("Пока идёт игра, никого не ищут")); return; }
            var me = Feet;
            if (refused) { if (Time.unscaledTime - asked >= Thinks) Stop(L.T("Сейчас не найти")); return; }
            if (Kept(StageRoles.Mine)) { Refuse(); return; }
            if (!Target(out var now)) return;
            if ((new Vector2(now.x, now.z) - new Vector2(me.x, me.z)).sqrMagnitude < 2.2f * 2.2f && Mathf.Abs(now.y - me.y) < 2.5f) { Stop(L.T("Вы на месте"), true); return; }
            if (!searching && way.Count > 0 && (way[way.Count - 1] - me).sqrMagnitude < 1 && (now - goal).sqrMagnitude < 4) { Stop(L.T("Вы на месте"), true); return; }
            if (searching) Search();
            if (Goal == 0) return;
            float off = float.MaxValue; int at = 0;
            for (int i = 0; i < way.Count; i++) { float q = (way[i] - me).sqrMagnitude; if (q < off) { off = q; at = i; } }
            if (!searching && way.Count > 0 && Time.unscaledTime > again && ((now - goal).sqrMagnitude > 4 || off > 6)) { again = Time.unscaledTime + 1; Begin(); if (Goal == 0) return; }
            gone = 0; for (int i = 1; i <= at && i < way.Count; i++) gone += Vector3.Distance(way[i - 1], way[i]);
            if (CallSignal.Star == null) Draw(at, me);
        }
        void Draw(int at, Vector3 me)
        {
            var cam = Camera.main; drawn.enabled = way.Count > 1 && cam; if (!drawn.enabled) return;
            verts.Clear(); inks.Clear(); uvs.Clear(); tris.Clear();
            Vector3 right = cam.transform.right, up = cam.transform.up; float gone = 0, next = 1.1f, t = Time.unscaledTime, born = Mathf.Clamp01((t - planned) * 1.5f);
            for (int i = at + 1; i < way.Count && gone < Reach; i++)
            {
                var a = way[i - 1]; var b = way[i]; float step = Vector3.Distance(a, b);
                while (next <= gone + step && next < Reach)
                {
                    var p = Vector3.Lerp(a, b, step > 0 ? (next - gone) / step : 0);
                    // A wave runs on ahead, towards the friend: the way to go is seen at a glance.
                    float wave = Mathf.Pow(.5f + .5f * Mathf.Cos((next * .9f - t * 4.2f)), 3), fade = Mathf.Clamp01((Reach - next) / 8) * Mathf.Clamp01((next - .7f) * 2) * born;
                    var gold = Color.Lerp(new Color(1f, .72f, .30f), new Color(1f, .93f, .70f), wave);
                    gold.a = fade * (.75f + .25f * wave);
                    float size = .10f + .08f * wave; var c = p + Vector3.up * (.16f + .05f * Mathf.Sin(next * 2.1f + t * 1.7f));
                    Quad(c - right * size - up * size, c + right * size - up * size, c + right * size + up * size, c - right * size + up * size, gold);
                    var pool = new Color(1f, .74f, .36f, fade * (.22f + .38f * wave)); float w = .42f; c = p + Vector3.up * .035f;
                    Quad(c + new Vector3(-w, 0, -w), c + new Vector3(w, 0, -w), c + new Vector3(w, 0, w), c + new Vector3(-w, 0, w), pool);
                    next += Gap;
                }
                gone += step;
            }
            mesh.Clear(); if (verts.Count == 0) return;
            mesh.SetVertices(verts); mesh.SetColors(inks); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.bounds = new Bounds(me, Vector3.one * 80);
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ink)
        {
            int n = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int i = 0; i < 4; i++) inks.Add(ink);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); tris.Add(n); tris.Add(n + 3); tris.Add(n + 2);
        }
    }
}
