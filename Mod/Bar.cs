using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The bar «Полярная звезда» beside the hall: where it stands, what makes room for it, its doors, lamps and seats, and when it is drawn (Authoring/Bar/plan.py has every measure;
    // Server/src/bar_place.rs does the same to the world's map). A world that does not know it leaves the hall's glass whole and the plot as it was.
    //
    // For others: Bar.Look.Tools (the bartender's tools by name), Bar.Look.Fold (the grille), Bar.Within(point), Bar.Behind(point), all in the estate's own metres.
    [DefaultExecutionOrder(15630)]
    internal sealed class Bar : MonoBehaviour
    {
        internal static Bar Instance { get; private set; }
        internal static bool Supported => NativeCabaretClient.Implements("bar");
        static BarLook.Plan plan; internal static BarLook.Plan Plan => plan ??= BarLook.Read();
        internal static BarLook Look => Instance && Instance.stands && Instance.look != null && Instance.look.Ready ? Instance.look : null;
        /// The seats of the map itself; those of the bar come after them (SEATS_BEFORE_BAR in the world).
        internal const int SeatsBefore = 51;
        static float N(params object[] way) => Plan.N(way);
        static bool In(JToken r, float x, float z, float by) => x >= (float)r["x"][0] - by && x <= (float)r["x"][1] + by && z >= (float)r["z"][0] - by && z <= (float)r["z"][1] + by;
        /// In the room or its passage (the estate's metres).
        internal static bool Within(Vector3 p) => p.y > -.7f && p.y < 3.8f && (In(Plan["room"], p.x, p.z, 0) || In(Plan["passage"], p.x, p.z, 0));
        internal static bool Behind(Vector3 p) => p.y > -.3f && p.y < 2.5f && In(Plan["counter"]["behind"], p.x, p.z, 0);
        /// Whether one looks at something to sit on in here: then the key is the seat's, whatever else stands behind it (the card on the counter, the jar).
        internal static bool Seat()
        {
            var cam = Camera.main; if (!Instance || !Instance.stands || !cam || Behind(Instance.hall.Root.transform.InverseTransformPoint(cam.transform.position)) || !Physics.Raycast(cam.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out var hit, 2.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            return Instance.hall.SeatHits.TryGetValue(hit.collider, out int seat) ? seat >= SeatsBefore : Instance.hall.SeatSets.TryGetValue(hit.collider, out var some) && some.Length > 0 && some[0] >= SeatsBefore;
        }
        /// How far the doors of the prison's cellar way went to make room (PrisonYard).
        internal static Vector3 CellarBy => V(Plan["cellar"]["by"]);
        /// Whether something of the grounds stood here (the plan's `moved`).
        internal static bool OnPlot(Vector2 at) { foreach (var m in Plan["moved"]) if ((new Vector2((float)m[1], (float)m[2]) - at).sqrMagnitude < .09f) return true; return false; }
        /// For the hall's loudspeakers: whoever is in here hears them through the passage's door, as far as it stands open, and hardly through the wall.
        internal static bool Hears(Vector3 p, out Vector3 door, out float open) { door = Door(false); open = 0; if (!Instance || !Instance.stands || !Within(p)) return false; open = Instance.hallHeard; return true; }
        /// 1 for ears in here, for whatever asks whether one is indoors (fireworks, the great tree).
        internal static float Indoors(Vector3 p) => Instance && Instance.stands && Within(p) ? 1 : 0;
        /// Between somebody in here and somebody out there is a wall with a door in it: how far that door stands open (0 to 1), and where it is. To the hall the passage's door, to the grounds whichever of
        /// the two lets more through. False: both are on the same side.
        internal static bool Between(Vector3 a, Vector3 b, out float open, out Vector3 door)
        {
            open = 1; door = default; if (!Instance || !Instance.stands) return false; bool here = Within(a); if (here == Within(b)) return false; var other = here ? b : a;
            bool street = !(StagePA.Inside(other) > .5f || StagePA.InLobby(other)) && (Instance.streetHeard >= Instance.hallHeard || other.x > N("room", "x", 1)); open = Ease(street ? Instance.streetHeard : Instance.hallHeard); door = Door(street); return true;
        }
        static Vector3 Door(bool street) => street ? new Vector3(N("room", "x", 1) + .09f, 1.2f, (N("street", "z", 0) + N("street", "z", 1)) / 2) : new Vector3(N("room", "x", 0) - .09f, 1.2f, (N("passage", "z", 0) + N("passage", "z", 1)) / 2);

        // ---- while the venue is built (VenueModel): seats and boxes, asleep until the world has the bar
        internal static readonly List<BoxCollider> Solid = new();
        internal static void Lay(VenueModel hall, Func<string, GameObject> child)
        {
            Solid.Clear(); if (hall.Seats.Length != SeatsBefore) throw new InvalidOperationException("The bar's seats follow " + SeatsBefore + " others, not " + hall.Seats.Length);
            var named = new List<(string Name, BoxCollider Box)>(); foreach (var g in Plan["colliders"]) { var o = child((string)g["name"] + " collision"); o.transform.localPosition = V(g["center"]); o.transform.localRotation = Quaternion.Euler(0, (float)g["yaw"], 0); var c = o.AddComponent<BoxCollider>(); c.size = V(g["size"]); o.SetActive(false); Solid.Add(c); named.Add(((string)g["name"], c)); }
            var seats = (JArray)Plan["seats"]; Array.Resize(ref hall.Seats, SeatsBefore + seats.Count); var bench = new List<int>();
            for (int k = 0; k < seats.Count; k++)
            {
                var s = seats[k]; int index = SeatsBefore + k; string on = (string)s["on"]; var o = child("Seat " + (index + 1)); o.transform.localPosition = V(s["position"]); o.transform.localRotation = Quaternion.Euler(0, (float)s["face"] + 180, 0); hall.Seats[index] = o.transform; hall.SeatKinds[index] = on; if (on == "BarBench") { bench.Add(index); continue; }
                foreach (string part in on == "BarStool" ? new[] { "Bar stool" } : new[] { "Bar chair", "Bar chair back" }) { var near = named.Where(n => n.Name == part).OrderBy(n => Flat(n.Box.transform.localPosition - o.transform.localPosition)).First(); if (Flat(near.Box.transform.localPosition - o.transform.localPosition) > .3f) throw new InvalidOperationException("No box for seat " + index); hall.SeatHits[near.Box] = index; }
            }
            foreach (var n in named) if (n.Name == "Bar bench" || n.Name == "Bar bench back") hall.SeatSets[n.Box] = bench.ToArray();
        }
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        static Vector3 V(JToken a) => new((float)a[0], (float)a[1], (float)a[2]);
        /// What one sits on, in words; null for a seat that is not of the bar.
        internal static string Seat(string kind) => kind == "BarStool" ? L.T("табурет у стойки") : kind == "BarChair" ? L.T("стул") : kind == "BarBench" ? L.T("диван") : null;

        VenueModel hall; BarLook look; bool grown, posted, stands; readonly Light[] lamps = new Light[3]; float[] power; float hallDoor, streetDoor, hallHeard, streetHeard, search, named; readonly List<(Transform At, Vector3 Was)> people = new(); readonly List<Vector4> guests = new(); readonly List<Vector3> paces = new();
        internal void Bind(VenueModel venue) { hall = venue; Instance = this; }
        internal float StreetOpen => Ease(streetDoor); internal float HallHeard => Ease(hallHeard);

        // Raised behind the loading screen, after all that the hall itself queued (its walls, drifts and lamps have to be there), a step at a time under the hall's own budget of milliseconds: a slow
        // machine has a few long frames in which much is done, not a thousand with one step in each. Whether the world has a bar at all is known later than this: only Stand asks for it.
        void Start()
        {
            StartCoroutine(BarMusic.Load());
            if (HallStaging.Loading) HallStaging.Last(Grow(), "bar", e => { Debug.LogWarning("[Starlight Cabaret] The bar: " + e.GetType().Name + " " + e.Message); grown = true; });
            else StartCoroutine(Spread(Grow()));
        }
        /// Without a loading screen: steps until a third of what a frame lasts is used, 8 ms at least and 60 at most.
        static IEnumerator Spread(IEnumerator routine)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); double budget() => Mathf.Clamp(Time.unscaledDeltaTime * 300, 8, 60); double most = budget();
            while (routine.MoveNext()) if (ReferenceEquals(routine.Current, HallStaging.NextFrame) || clock.Elapsed.TotalMilliseconds >= most) { yield return null; clock.Restart(); most = budget(); }
        }
        IEnumerator Grow()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); int steps = 0, from = Time.frameCount; look = new BarLook(transform, Plan); look.Root.SetActive(false); var rise = look.Raise();
            while (true) { try { if (!rise.MoveNext()) break; } catch (Exception e) { look.Missing += e.GetType().Name + ": " + e.Message; break; } steps++; yield return rise.Current is Task { IsCompleted: false } ? HallStaging.NextFrame : null; }
            // (Without its picture it stands all the same: doorway, walls and seats are the world's, and a guest must not meet walls his own game does not know.)
            if (!look.Ready) { Debug.LogWarning("[Starlight Cabaret] The bar cannot be shown: " + look.Missing); look.Drop(); look = null; }
            double picture = clock.Elapsed.TotalSeconds; foreach (var part in new[] { Cut(), Press() }) while (true) { try { if (!part.MoveNext()) break; } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] The bar's doorway or its snow: " + e); break; } steps++; yield return null; }
            int q = 0; power = new float[3]; if (look != null) foreach (var l in Plan["real"]) { var o = new GameObject("Bar lamp " + (string)l[0]); o.transform.SetParent(look.Root.transform, false); o.transform.localPosition = new Vector3((float)l[1], (float)l[2], (float)l[3]); var light = o.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color((float)l[4][0], (float)l[4][1], (float)l[4][2]).gamma; light.range = (float)l[6]; light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel; light.enabled = false; power[q] = (float)l[5]; lamps[q++] = light; }
            Roof(); grown = true; Debug.Log("[Starlight Cabaret] The bar: " + (look?.Triangles ?? 0) + " triangles, " + panes.Count + " pieces of the hall's wall opened, " + drifts.Count + " drifts to press; raised in " + clock.Elapsed.TotalSeconds.ToString("F2") + " s (its picture " + picture.ToString("F2") + "), " + steps + " steps over " + (Time.frameCount - from) + " frames");
        }

        /// No snow falls in here: the roofs of house, passage and porch go onto the snowfall's own plan of them (which is drawn long before the bar stands).
        void Roof()
        {
            float o = N("roof", "over"), w = N("room", "wall"); var v = new List<Vector3>(); var t = new List<int>(); void Flat4(float x0, float x1, float z0, float z1, float y) { int i = v.Count; v.Add(new Vector3(x0, y, z0)); v.Add(new Vector3(x0, y, z1)); v.Add(new Vector3(x1, y, z1)); v.Add(new Vector3(x1, y, z0)); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            Flat4(N("room", "x", 0) - w - o, N("room", "x", 1) + w + o, N("room", "z", 0) - w - o, N("room", "z", 1) + w + o, N("room", "eaves") + .2f); Flat4(N("passage", "x", 0) - .1f, N("passage", "x", 1), N("passage", "z", 0) - .2f, N("passage", "z", 1) + .2f, N("passage", "high") + .3f); Flat4(N("porch", "x", 0), N("porch", "x", 1) + .25f, N("porch", "z", 0) - .2f, N("porch", "z", 1) + .2f, 2.6f);
            roof = new Mesh { name = "Roof of the bar" }; roof.SetVertices(v); roof.SetTriangles(t, 0); Snowfall.Also(roof, () => stands);
        }
        Mesh roof;
        /// A signpost of the grounds' own make out where the ways meet: «Бар».
        readonly List<GameObject> posts = new();
        IEnumerator Post()
        {
            var root = hall.Root.transform; var at = Plan["post"]; float x = (float)at[0], z = (float)at[1]; var to = Door(true) + Vector3.right * 1.6f; var had = new HashSet<Transform>(); foreach (Transform t in root) had.Add(t);
            var letter = Signposts.Letter(root, new List<(float, float, (string, float)[])> { (x, z, new[] { ("bar", Mathf.Repeat(Mathf.Atan2(to.x - x, to.z - z) * Mathf.Rad2Deg, 360)) }) }, (a, b) => N("room", "ground"), root.GetComponentInChildren<MeshRenderer>(true));
            while (true) { bool more; try { more = letter.MoveNext(); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] The bar has no signpost: " + e.GetType().Name + " " + e.Message); break; } if (!more) break; yield return null; }
            foreach (Transform t in root) if (!had.Contains(t) && (t.name.StartsWith("Signpost", StringComparison.Ordinal) || t.name.StartsWith("Merged lettering", StringComparison.Ordinal))) { t.gameObject.SetActive(stands); posts.Add(t.gameObject); }
        }
        // ---- the doorway: what of the hall's own meshes lies in it is cut away, and put back for a world without the bar
        readonly List<(MeshFilter Seen, Mesh Whole, Mesh Open)> panes = new(); readonly List<BoxCollider> split = new(); BoxCollider glass;
        // The curtain beside it, the garland over it, the floor and what glows stay as they are.
        static readonly string[] Kept = { "01 |", "05 |", "14 |", "Table", "Seat", "Moon", "Aurora", "Passing" };
        static Bounds Around(Bounds b, Matrix4x4 into) { var c = into.MultiplyPoint3x4(b.center); var e = b.extents; Vector3 r = default; for (int k = 0; k < 3; k++) r[k] = Mathf.Abs(into[k, 0]) * e.x + Mathf.Abs(into[k, 1]) * e.y + Mathf.Abs(into[k, 2]) * e.z; return new Bounds(c, r * 2); }
        static bool Meets(Bounds b, Vector3 lo, Vector3 hi) { Vector3 p = b.min, q = b.max; for (int k = 0; k < 3; k++) if (q[k] < lo[k] - .001f || p[k] > hi[k] + .001f) return false; return true; }
        IEnumerator Cut()
        {
            var o = Plan["opening"]; Vector3 lo = new((float)o["x"][0], .004f, (float)o["z"][0]), hi = new((float)o["x"][1], (float)o["y"][1], (float)o["z"][1]); var root = hall.Root.transform;
            var clear = Plan["clear"].Select(c => ((string)c["part"], new Vector3((float)c["x"][0], (float)c["y"][0], (float)c["z"][0]), new Vector3((float)c["x"][1], (float)c["y"][1], (float)c["z"][1]))).ToArray(); int seen = 0;
            foreach (var f in hall.Root.GetComponentsInChildren<MeshFilter>(true))
            {
                // (Of the hall's thousands of shapes a handful reaches the doorway: that is told by their bounds, before a corner of them is read.)
                if ((++seen & 255) == 0) yield return null; if (!f) continue; var m = f.sharedMesh; if (!m) continue; var into = root.worldToLocalMatrix * f.transform.localToWorldMatrix; var b = Around(m.bounds, into); bool here = Meets(b, lo, hi); if (!here) foreach (var (_, from, to) in clear) here |= Meets(b, from, to);
                if (!here || !m.isReadable || look != null && f.transform.IsChildOf(look.Root.transform)) continue; string name = f.name; if (Kept.Any(k => name.StartsWith(k, StringComparison.Ordinal))) continue; yield return null;
                var open = Meets(b, lo, hi) ? BarCut.Outside(m, into, lo, hi) : null; foreach (var (part, from, to) in clear) if (name == part) { var more = BarCut.Outside(open ? open : m, into, from, to); if (more) { if (open) Destroy(open); open = more; } } if (open) panes.Add((f, m, open)); yield return null;
            }
            foreach (var c in hall.Root.GetComponentsInChildren<BoxCollider>(true)) if (c.name == "Side glass collision" && c.transform.localPosition.x > 7) glass = c; if (!glass) yield break; Vector3 at = glass.transform.localPosition, size = glass.size; float y0 = at.y - size.y / 2, y1 = at.y + size.y / 2, z0 = at.z - size.z / 2, z1 = at.z + size.z / 2;
            foreach (var (a, b, c, d) in new[] { (y0, y1, z0, lo.z), (y0, y1, hi.z, z1), (hi.y, y1, lo.z, hi.z) }) { var piece = new GameObject("Side glass collision beside the bar's door") { layer = glass.gameObject.layer }; piece.transform.SetParent(root, false); piece.transform.localPosition = new Vector3(at.x, (a + b) / 2, (c + d) / 2); var box = piece.AddComponent<BoxCollider>(); box.size = new Vector3(size.x, b - a, d - c); piece.SetActive(false); split.Add(box); }
        }
        // ---- the snow under the floor: every corner of a drift that lies there and higher is pressed down (the world's lay_bar has the same rule)
        readonly List<(Mesh Of, MeshCollider Felt, List<(int At, Vector3 Was, Vector3 Now)> Moved)> drifts = new(); readonly HashSet<int> pressed = new();
        IEnumerator Press()
        {
            var level = (JArray)Plan["level"]; foreach (var felt in hall.Root.GetComponentsInChildren<MeshCollider>(true))
            {
                var m = felt.sharedMesh; if (!m || !Grounds.IsSnowSurface(felt) || !m.isReadable) continue; var into = hall.Root.transform.worldToLocalMatrix * felt.transform.localToWorldMatrix; if (!Meets(Around(m.bounds, into), new Vector3(7, -50, -7), new Vector3(20, 50, 5)) || !pressed.Add(m.GetInstanceID())) continue; var v = m.vertices; var back = into.inverse; var moved = new List<(int, Vector3, Vector3)>();
                for (int k = 0; k < v.Length; k++) { var p = into.MultiplyPoint3x4(v[k]); if (p.x < 7 || p.x > 20 || p.z < -7 || p.z > 5) continue; foreach (var l in level) if (p.y > (float)l["y"] && In(l, p.x, p.z, 0)) { moved.Add((k, v[k], back.MultiplyPoint3x4(new Vector3(p.x, (float)l["y"], p.z)))); break; } } if (moved.Count > 0) drifts.Add((m, felt, moved)); yield return null;
            }
        }
        /// How often the drifts have been pressed or let go (GreatTree.Level makes its copy of the same drifts).
        internal static int Laid { get; private set; }
        IEnumerator Snow(bool down)
        {
// (All of them at once: until it is done one's own game feels the drift where the world has the bar's floor.)
            var ids = new List<int>(); foreach (var d in drifts) foreach (var m in new[] { d.Of, GreatTree.LevelOf(d.Of) }) { if (!m) continue; var v = m.vertices; foreach (var (at, was, now) in d.Moved) v[at] = down ? now : was; m.vertices = v; ids.Add(m.GetInstanceID()); } if (ids.Count == 0) yield break; Laid++;
            var cooking = Task.Run(() => { foreach (int id in ids) Physics.BakeMesh(id, false); }); while (!cooking.IsCompleted) yield return null; if (cooking.IsFaulted) Debug.LogWarning("[Starlight Cabaret] The bar's drifts: " + cooking.Exception.GetBaseException().Message); foreach (var d in drifts) if (d.Of && d.Felt) { var lies = d.Felt.sharedMesh; if (lies && (lies == d.Of || lies == GreatTree.LevelOf(d.Of))) { d.Felt.sharedMesh = null; d.Felt.sharedMesh = lies; } }
        }
        // ---- what stood on the plot goes beside it, with all that belongs to it
        readonly List<(Transform What, Vector3 Way, Vector2 Round, float Turn)> gone = new(); bool looked;
        void Aside(bool away)
        {
            if (!looked)
            {
                looked = true; var root = hall.Root.transform; Vector2 Of(Vector3 w) { var l = root.InverseTransformPoint(w); return new Vector2(l.x, l.z); } var all = new List<(Transform T, Vector2 At, float Wide)>(); bool Mine(Transform t) => look != null && t.IsChildOf(look.Root.transform) || t.name.StartsWith("Bar ", StringComparison.Ordinal);
                foreach (var r in hall.Root.GetComponentsInChildren<Renderer>(true)) if (!Mine(r.transform)) all.Add((r.transform, Of(r.bounds.center), Mathf.Max(r.bounds.size.x, r.bounds.size.z))); foreach (var c in hall.Root.GetComponentsInChildren<BoxCollider>(true)) if (!Mine(c.transform)) all.Add((c.transform, Of(c.transform.TransformPoint(c.center)), Mathf.Max(c.size.x, c.size.z))); foreach (var l in hall.Root.GetComponentsInChildren<Light>(true)) if (l.type == LightType.Point && !Mine(l.transform)) all.Add((l.transform, Of(l.transform.position), 0)); for (int k = VenueModel.Chairs; k < SeatsBefore; k++) if (hall.Seats[k]) all.Add((hall.Seats[k], Of(hall.Seats[k].position), 0)); var taken = new HashSet<Transform>();
                void Take(Vector2 from, Vector2 to, float turn, float reach) { foreach (var a in all) if (a.Wide < 4.6f && (a.At - from).sqrMagnitude < reach * reach && taken.Add(a.T)) gone.Add((a.T, new Vector3(to.x - from.x, 0, to.y - from.y), from, turn)); }
                foreach (var m in Plan["moved"]) Take(new Vector2((float)m[1], (float)m[2]), new Vector2((float)m[3], (float)m[4]), (float)m[5], (string)m[0] == "Grounds Bench" ? .75f : .55f); var s = Plan["snowman"]; Take(new Vector2((float)s[0], (float)s[1]), new Vector2((float)s[2], (float)s[3]), 0, .45f);
                gone.RemoveAll(g => { for (var p = g.What.parent; p; p = p.parent) if (taken.Contains(p)) return true; return false; }); Debug.Log("[Starlight Cabaret] The bar's plot: " + gone.Count + " things go beside it");
            }
            var up = hall.Root.transform.up; foreach (var g in gone) if (g.What) { var pivot = hall.Root.transform.TransformPoint(new Vector3(g.Round.x, 0, g.Round.y)); var way = hall.Root.transform.TransformVector(g.Way); if (!away) g.What.position -= way; if (g.Turn != 0) g.What.RotateAround(pivot, up, away ? g.Turn : -g.Turn); if (away) g.What.position += way; }
        }
        void Stand(bool here)
        {
            if (here == stands) return; stands = here; foreach (var c in Solid) if (c) c.gameObject.SetActive(here); foreach (var p in panes) if (p.Seen) p.Seen.sharedMesh = here ? p.Open : p.Whole; if (glass) glass.gameObject.SetActive(!here); foreach (var b in split) if (b) b.gameObject.SetActive(here); foreach (var p in posts) if (p) p.SetActive(here); Aside(here); if (isActiveAndEnabled) StartCoroutine(Snow(here)); if (look != null) look.Root.SetActive(here); if (!here) foreach (var l in lamps) if (l) l.enabled = false;
            if (here && !posted && isActiveAndEnabled) { posted = true; StartCoroutine(Post()); } Debug.Log("[Starlight Cabaret] The bar " + (here ? "stands" : "is gone") + (HallStaging.Loading ? ", behind the loading screen" : ""));
        }

        // ---- a frame
        void LateUpdate()
        {
            bool here = hall != null && hall.Visible && Supported; if (!here) { if (stands) Stand(false); return; } if (!grown) return; Stand(true); if (look == null) return; if (Time.unscaledTime >= named) { named = Time.unscaledTime + .5f; look.Sign(CabaretLobbyCaption.LobbyName(), L.T("Полярная звезда")); }
            float dt = Time.unscaledDeltaTime, now = (float)(NativeCabaretClient.Timestamp / 1000.0 % 4096); var cam = Camera.main; if (!cam) return; var root = hall.Root.transform; var eye = root.InverseTransformPoint(cam.transform.position); People(root, dt);
            // Both doors are pushed open by whoever walks through them, swing to and fro behind him and fall shut (BarSwing).
            Swing(dt);
            bool within = Within(eye), front = eye.x > N("room", "x", 1) - .2f; float smoothHall = Ease(hallDoor), smoothStreet = Ease(streetDoor); Vector3 at = Door(false), gate = Door(true);
            // The room is drawn for whoever is in it, or can look in by an open door; nothing of it for the hall behind its shut door.
            bool looksIn = hallDoor > .004f && eye.x < at.x && eye.x > at.x - 14 && Mathf.Abs(eye.z - at.z) < 1.2f + (at.x - eye.x) * 1.1f || streetDoor > .004f && front && (eye - gate).magnitude < 16; bool show = within || looksIn, house = !within || hallDoor > .01f || streetDoor > .01f; float far = Flat(eye - new Vector3((N("room", "x", 0) + N("room", "x", 1)) / 2, 0, (N("room", "z", 0) + N("room", "z", 1)) / 2));
            float burn = 1 + .16f * (Mathf.PerlinNoise(now * 2.1f, 3.7f) * 2 - 1) + .09f * (Mathf.PerlinNoise(now * 7.3f, 8.1f) * 2 - 1); for (int k = 0; k < 3; k++) { var l = lamps[k]; bool on = (show || smoothStreet > 0) && far < 26; if (l.enabled != on) l.enabled = on; if (on) l.intensity = power[k] * BarLook.Lamps * (k == 2 ? burn : 1); }
            Behind(cam, eye); look.Draw(new BarShow { Time = now, Fire = burn, Neon = Neon(now), Steam = Steam(now), Haze = 1, StreetDoor = smoothStreet, HallDoor = smoothHall, Within = show, Mirror = eye.z < N("room", "z", 1) - .3f && Vector3.Dot(cam.transform.forward, root.forward) > -.35f, House = house, Guests = guests, Paces = paces, Swing = turned, Figures = figures }, dt); if (show) { var t = DateTime.Now; look.Tell(t.Hour + t.Minute / 60f); Breathe(root, eye, cam.transform.forward, dt); }
            Mirrored(cam, eye, show && within && eye.z < N("room", "z", 1) - .5f); BarSound.Tick(this, eye, now, Steam(now));
        }
        static float Ease(float k) => k * k * (3 - 2 * k);
        // ---- the doors: every wing a pendulum of its own, worked out here for my own eyes and ears from where everybody is
        BarSwing[] wings; float[] turned; float stepLeft; readonly List<BarSwing.Body> bodies = new(); /// From here on a door counts as open (degrees): who stands in it holds it at some forty.
        const float Wide = 50;
        /// For the ear a door is open sooner (degrees): whoever stands in it often holds it at twenty to thirty only, and one hears the hall as through an open one.
        const float Ajar = 33;
        void Swing(float dt)
        {
            if (wings == null)
            {
                wings = new BarSwing[look.Wings.Count]; turned = new float[wings.Length]; for (int k = 0; k < wings.Length; k++)
                {
                    var (wing, shut, way, street) = look.Wings[k]; var h = wing.localPosition; var d = Quaternion.Euler(0, shut, 0) * Vector3.right; var i = Quaternion.Euler(0, shut + way * 90, 0) * Vector3.right; float wide = street ? (N("street", "z", 1) - N("street", "z", 0)) / 2 : (N("passage", "z", 1) - N("passage", "z", 0)) / 2;
                    // (Into the passage a wing stops before its panels, over the porch before the casing; the street door is the heavier one.)
                    wings[k] = new BarSwing((h.x, h.z), (d.x, d.z), (i.x, i.z), wide - .004f, street ? 11 : 14, street ? 2.6f : 2.2f, 96, street ? 88 : 82);
                }
            }
            bodies.Clear(); var mine = PlayerController.instance ? PlayerController.instance.transform : null; Vector3 hallAt = Door(false), streetAt = Door(true);
            foreach (var (t, p, before) in near) { if (t == mine && StageRoles.Flying || p.y < -.6f || p.y > 2.2f || Flat(p - hallAt) > 2.4f && Flat(p - streetAt) > 2.4f) continue; var from = (p - before).sqrMagnitude > 4 ? p : before; bodies.Add(new BarSwing.Body { Id = t.GetInstanceID(), X0 = from.x, Z0 = from.z, X1 = p.x, Z1 = p.z, R = t == mine ? .27f : .24f }); }
            BarSwing.Frame(wings, bodies, dt, ref stepLeft); float hall = 0, gate = 0, hallFast = 0, gateFast = 0, hallPass = 0, gatePass = 0, hallKnock = 0, gateKnock = 0;
            for (int k = 0; k < wings.Length; k++)
            {
                var w = wings[k]; turned[k] = w.Angle * Mathf.Rad2Deg; float open = Mathf.Clamp01(Mathf.Abs(turned[k]) / Wide), fast = Mathf.Abs(w.Speed); if (look.Wings[k].Street) { gate = Mathf.Max(gate, open); gateFast = Mathf.Max(gateFast, fast); gatePass = Mathf.Max(gatePass, w.Passed); gateKnock = Mathf.Max(gateKnock, w.Knocked); } else { hall = Mathf.Max(hall, open); hallFast = Mathf.Max(hallFast, fast); hallPass = Mathf.Max(hallPass, w.Passed); hallKnock = Mathf.Max(hallKnock, w.Knocked); } w.Passed = w.Knocked = 0;
            }
            BarSound.Door(this, false, hallDoor, hall, hallFast, hallPass, hallKnock); BarSound.Door(this, true, streetDoor, gate, gateFast, gatePass, gateKnock); hallDoor = hall; streetDoor = gate;
            // (What is heard through a door glides a little, so that it does not flutter with the wings.)
            float glide = 1 - Mathf.Exp(-dt / .07f); hall = Mathf.Min(1, hall * Wide / Ajar); gate = Mathf.Min(1, gate * Wide / Ajar); hallHeard = hall == 0 && hallHeard < .004f ? 0 : Mathf.Lerp(hallHeard, hall, glide); streetHeard = gate == 0 && streetHeard < .004f ? 0 : Mathf.Lerp(streetHeard, gate, glide);
        }
        readonly List<(Transform At, Vector3 Now, Vector3 Before)> near = new();
        /// A tube that has burnt for a hundred years: now and then it trembles.
        static float Neon(float t) { float k = Mathf.Floor(t / 23), when = 23 * (k + .2f + .6f * Mathf.PerlinNoise(k * 7.7f, 1.3f)), since = t - when; return since > 0 && since < .55f ? .35f + .65f * Mathf.Round(Mathf.PerlinNoise(t * 31, 5)) : .97f + .03f * Mathf.Sin(t * 47); }
        /// The boiler lets off steam three times in two minutes.
        internal static float Steam(float t) { float s = t % 41; return .16f + .84f * Mathf.Clamp01(s / .4f) * Mathf.Clamp01((6 - s) / 3); }
        /// Whoever is near the mirror is seen in it, oneself too (OwnBody: as the others see one); eight at most, the nearest.
        readonly List<(GameObject Who, Vector3 At)> twins = new();
        void Mirrored(Camera cam, Vector3 eye, bool on)
        {
            twins.Clear(); if (on) { OwnBody.Want(); var own = OwnBody.View; if (own) twins.Add((own.gameObject, eye + Vector3.down * 1.4f)); var glass = new Vector3(N("back", "mirror", "x"), 1, N("room", "z", 1)); foreach (var (t, at) in people.Where(p => p.At && p.At.gameObject.activeInHierarchy && Within(p.Was) && p.At.GetComponent<NativeGuestView>()).OrderBy(p => (p.Was - glass).sqrMagnitude).Take(8)) if (!own || t != own.transform) twins.Add((t.gameObject, at)); } look.Twins(cam, twins);
        }
        float breath; void Breathe(Transform root, Vector3 eye, Vector3 way, float dt) { breath += dt; if (breath < .25f) return; breath = 0; var d = root.InverseTransformDirection(way); float e = N("room", "x", 1) + .07f, s = N("room", "z", 0) - .07f; if (d.x > .3f && e - eye.x < .75f) look.Breathe(eye + d * ((e - eye.x) / d.x)); else if (d.z < -.3f && eye.z - s < .75f) look.Breathe(eye + d * ((s - eye.z) / d.z)); }
        void People(Transform root, float dt)
        {
            if (Time.unscaledTime >= search) { search = Time.unscaledTime + .5f; var seen = new HashSet<Transform>(people.Select(p => p.At)); people.RemoveAll(p => !p.At); foreach (var g in FindObjectsOfType<NativeGuestView>()) if (g && seen.Add(g.transform)) people.Add((g.transform, root.InverseTransformPoint(g.transform.position))); var me = PlayerController.instance; if (me && seen.Add(me.transform)) people.Add((me.transform, root.InverseTransformPoint(me.transform.position))); }
            guests.Clear(); paces.Clear(); near.Clear(); coming.Clear(); Vector3 hallAt = Door(false), gateAt = Door(true); for (int k = 0; k < people.Count; k++) { var (t, before) = people[k]; if (!t || !t.gameObject.activeInHierarchy) continue; var p = root.InverseTransformPoint(t.position); people[k] = (t, p); if (BarLook.Shadow > 0 && p.y > -1 && p.y < 2.4f) { float way = Mathf.Min(Flat(p - hallAt), Flat(p - gateAt)); if (way < 4.2f) coming.Add((way, new Vector4(p.x, p.y, p.z, 1.6f), t)); } if (p.x < 6.5f || p.x > 21 || p.z < -7.5f || p.z > 5.5f || p.y < -1 || p.y > 4 || guests.Count >= 60) continue; near.Add((t, p, before)); guests.Add(new Vector4(p.x, p.y, p.z, 1.6f)); paces.Add(dt > 0 ? (p - before) / dt : Vector3.zero); }
            coming.Sort((a, b) => a.Way.CompareTo(b.Way)); figures.Clear(); for (int k = 0; k < coming.Count && k < 6; k++) figures.Add(coming[k].Who);
        }
        readonly List<(float Way, Vector4 Who, Transform T)> coming = new(); readonly List<Vector4> figures = new();
        /// Who stands behind a door from where I am is seen in its frosted glass, he himself, soft (BarLook.Folk): the six nearest within four metres of it, if the doorway lets one see them at all.
        readonly List<GameObject> behind = new();
        void Behind(Camera cam, Vector3 eye)
        {
            behind.Clear(); if (coming.Count > 0)
            {
                var ahead = hall.Root.transform.InverseTransformDirection(cam.transform.forward); Vector3 a = Door(false), b = Door(true); float x = N("opening", "x", 0), z0 = N("passage", "z", 0) - .3f, z1 = N("passage", "z", 1) + .3f; bool Seen(Vector3 door) { var d = door - eye; return d.sqrMagnitude < 4 || d.sqrMagnitude < 256 && Vector3.Dot(d.normalized, ahead) > .1f; } bool one = Seen(a), two = Seen(b);
                foreach (var (_, p, t) in coming)
                {
                    bool here = one && (p.x - a.x) * (eye.x - a.x) < 0; if (here && Mathf.Min(p.x, eye.x) < x) { float z = Mathf.Lerp(p.z, eye.z, Mathf.InverseLerp(p.x, eye.x, x)); here = z > z0 && z < z1; }
                    if ((here || two && (p.x - b.x) * (eye.x - b.x) < 0) && t && t.GetComponent<NativeGuestView>()) behind.Add(t.gameObject); if (behind.Count == 6) break;
                }
            }
            look.Folk(cam, behind);
        }
        void OnDestroy() { if (Instance == this) Instance = null; if (roof) Destroy(roof); foreach (var p in panes) if (p.Open) Destroy(p.Open); look?.Drop(); look = null; Solid.Clear(); }
    }

    /// Cuts a box out of a mesh: faces that run into it are parted at its sides, what lies within goes.
    internal static class BarCut
    {
        struct Corner { internal Vector3 P, L, N; internal Vector4 T; internal Vector2 U, W; internal Color C; }
        static Corner Mix(in Corner a, in Corner b, float k) => new() { P = Vector3.Lerp(a.P, b.P, k), L = Vector3.Lerp(a.L, b.L, k), N = Vector3.Lerp(a.N, b.N, k), T = Vector4.Lerp(a.T, b.T, k), U = Vector2.Lerp(a.U, b.U, k), W = Vector2.Lerp(a.W, b.W, k), C = Color.Lerp(a.C, b.C, k) };
        /// The mesh without what of it lies between `lo` and `hi` (measured in the space `into` leads to); null if nothing of it does.
        internal static Mesh Outside(Mesh m, Matrix4x4 into, Vector3 lo, Vector3 hi)
        {
            var v = m.vertices; var l = new Vector3[v.Length]; for (int k = 0; k < v.Length; k++) l[k] = into.MultiplyPoint3x4(v[k]); bool Meets(int a, int b, int c) { for (int x = 0; x < 3; x++) { float p = Mathf.Min(l[a][x], Mathf.Min(l[b][x], l[c][x])), q = Mathf.Max(l[a][x], Mathf.Max(l[b][x], l[c][x])); if (q <= lo[x] || p >= hi[x]) return false; } return true; }
            var sets = new int[m.subMeshCount][]; bool any = false; for (int s = 0; s < sets.Length; s++) { sets[s] = m.GetTriangles(s); if (!any) for (int k = 0; k < sets[s].Length; k += 3) if (Meets(sets[s][k], sets[s][k + 1], sets[s][k + 2])) { any = true; break; } } if (!any) return null;
            var n = m.normals; var t = m.tangents; var u = m.uv; var w = m.uv2; var c = m.colors; var all = new List<Corner>(v.Length + 256); for (int k = 0; k < v.Length; k++) all.Add(new Corner { P = v[k], L = l[k], N = n.Length > 0 ? n[k] : Vector3.up, T = t.Length > 0 ? t[k] : default, U = u.Length > 0 ? u[k] : default, W = w.Length > 0 ? w[k] : default, C = c.Length > 0 ? c[k] : Color.white });
            var made = new List<int>[sets.Length]; for (int s = 0; s < sets.Length; s++)
            {
                var left = made[s] = new List<int>(sets[s].Length); for (int k = 0; k < sets[s].Length; k += 3)
                {
                    int a = sets[s][k], b = sets[s][k + 1], d = sets[s][k + 2]; if (!Meets(a, b, d)) { left.Add(a); left.Add(b); left.Add(d); continue; } var rest = new List<Corner> { all[a], all[b], all[d] };
                    for (int side = 0; side < 6 && rest.Count > 2; side++)
                    {
                        int x = side >> 1; float edge = (side & 1) == 0 ? lo[x] : hi[x], sign = (side & 1) == 0 ? 1 : -1; var inner = new List<Corner>(); var outer = new List<Corner>();
                        for (int i = 0; i < rest.Count; i++) { var p = rest[i]; var q = rest[(i + 1) % rest.Count]; float dp = (p.L[x] - edge) * sign, dq = (q.L[x] - edge) * sign; (dp >= 0 ? inner : outer).Add(p); if (dp >= 0 != dq >= 0) { var cut = Mix(p, q, dp / (dp - dq)); inner.Add(cut); outer.Add(cut); } }
                        if (outer.Count > 2) { int first = all.Count; all.AddRange(outer); for (int i = 1; i + 1 < outer.Count; i++) { left.Add(first); left.Add(first + i); left.Add(first + i + 1); } } rest = inner;
                    }
                }
            }
            var o = new Mesh { name = m.name + ", open to the bar", indexFormat = all.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : m.indexFormat }; o.SetVertices(all.ConvertAll(q => q.P)); if (n.Length > 0) o.SetNormals(all.ConvertAll(q => q.N)); if (t.Length > 0) o.SetTangents(all.ConvertAll(q => q.T)); if (u.Length > 0) o.SetUVs(0, all.ConvertAll(q => q.U)); if (w.Length > 0) o.SetUVs(1, all.ConvertAll(q => q.W)); if (c.Length > 0) o.SetColors(all.ConvertAll(q => q.C)); o.subMeshCount = sets.Length; for (int s = 0; s < sets.Length; s++) o.SetTriangles(made[s], s, false); o.RecalculateBounds(); return o;
        }
    }
}
