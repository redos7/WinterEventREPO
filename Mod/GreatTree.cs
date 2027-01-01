using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The great tree of the estate in the game: where it stands, and what the room says its lights do (Server/src/great_tree.rs).
    // It is grown once the hall stands, a little a frame. A world that does not know it leaves the place as empty as it was.
    //
    // For others (fireworks, the fox, baubles): GreatTree.Foot and GreatTree.Top are its foot and its star in the world, null
    // while there is no tree; GreatTree.Phase and GreatTree.Since say how far the moment of the lighting is.
    [DefaultExecutionOrder(15620)]
    internal sealed partial class GreatTree : MonoBehaviour
    {
        /// Where it stands, in the estate's own metres (as Server/data/cabaret.json counts).
        internal static Vector3 Place { get { var a = GreatTreeStand.Plan["at"]; return new Vector3((float)a[0], (float)a[1], (float)a[2]); } }
        /// Its foot is on a stage of oak.
        internal const float Stage = .42f;
        internal const byte Lit = 0, Hush = 1, Lever = 2, Count = 3, Climb = 4;
        internal const float HushSeconds = 6, CountSeconds = 10, ClimbSeconds = TreeFinale.Whole, Melt = 5;
        static readonly float[] Paces = { .5f, .75f, 1, 1.3f, 1.6f }, Levels = { .35f, .6f, 1, 1.2f, 1.4f };

        internal static GreatTree Instance { get; private set; }
        internal static bool Supported => NativeCabaretClient.Implements("great_tree");
        internal static Vector3? Foot => Instance && Instance.look != null && Instance.look.Ready ? Instance.look.Root.transform.position : (Vector3?)null;
        internal static Vector3? Top => Foot is { } f ? f + Vector3.up * (GreatTreeForm.Tall + .5f) : (Vector3?)null;
        /// Close enough to the lever to lay hands on it.
        internal static bool AtLever { get { var cam = Camera.main; if (!cam || Foot is not { } f) return false; var to = f + GreatTreeStand.LeverAt - cam.transform.position; to.y = 0; return to.magnitude < 2.3f; } }
        /// Mine are on it (until it is over, or I walk away).
        internal static bool Pushing { get; private set; }
        internal static void LayHands(bool on) { if (on == Pushing) return; Pushing = on; Push(on); }
        /// How far the moment is, and for how many seconds.
        internal static byte Phase { get; private set; }
        internal static float Since { get; private set; }

        internal static GreatTreeHoist Hoist { get; private set; } Material cord;
        /// Whoever stands in the basket on the rope is held where it hangs on this very frame (CabaretPlugin.NativeRiderCenter).
        internal static bool Rides(int actor, out Vector3 center) { center = default; return Hoist != null && Instance && Instance.look != null && Instance.look.Root.activeSelf && Hoist.Rides(actor, out center); }
        /// What stood on the square before the tree did (the plan's `moved`): whether this spot of the estate is one of those places.
        internal static bool OnSquare(Vector2 at) { foreach (var m in GreatTreeStand.Plan["moved"]) if ((new Vector2((float)m[1], (float)m[2]) - at).sqrMagnitude < .3f * .3f) return true; return false; }
        readonly System.Collections.Generic.List<(Transform What, Vector3 Way, Vector2 Round, float Turn)> gone = new(); bool cleared; int found;
        /// Spruces, bench and lamp go to the rim, with all that belongs to them, or back to where the map has them.
        void Clear(bool square)
        {
            if (square == cleared || !hall.Root) return; cleared = square;
            if (gone.Count == 0)
            {
                var root = hall.Root.transform; var all = new System.Collections.Generic.List<(Transform T, Vector2 At, float Wide)>(); Vector2 In(Vector3 w) { var l = root.InverseTransformPoint(w); return new Vector2(l.x, l.z); }
                foreach (var r in hall.Root.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(look.Root.transform)) all.Add((r.transform, In(r.bounds.center), Mathf.Max(r.bounds.size.x, r.bounds.size.z)));
                foreach (var c in hall.Root.GetComponentsInChildren<BoxCollider>(true)) if (!solid || !c.transform.IsChildOf(solid.transform)) all.Add((c.transform, In(c.transform.TransformPoint(c.center)), Mathf.Max(c.size.x, c.size.z))); foreach (var l in hall.Root.GetComponentsInChildren<Light>(true)) if (l.type != LightType.Directional && !l.transform.IsChildOf(look.Root.transform)) all.Add((l.transform, In(l.transform.position), 0)); foreach (var s in hall.Seats) if (s) all.Add((s, In(s.position), 0));
                var taken = new System.Collections.Generic.HashSet<Transform>();
                foreach (var m in GreatTreeStand.Plan["moved"]) { var from = new Vector2((float)m[1], (float)m[2]); var way = new Vector3((float)m[3] - from.x, 0, (float)m[4] - from.y); float reach = (string)m[0] == "Grounds Bench" ? .75f : .55f; foreach (var a in all) if (a.Wide < 4.6f && (a.At - from).sqrMagnitude < reach * reach && taken.Add(a.T)) gone.Add((a.T, way, from, (float)m[5])); }
                foreach (var m in GreatTreeStand.Plan["gone"]) { var from = new Vector2((float)m[1], (float)m[2]); foreach (var a in all) if (a.T.name == (string)m[0] + " collision" && (a.At - from).sqrMagnitude < .04f && taken.Add(a.T)) gone.Add((a.T, Vector3.down * 60, from, 0)); }
                // What hangs under something that goes already goes with it.
                gone.RemoveAll(g => { for (var p = g.What.parent; p; p = p.parent) if (taken.Contains(p)) return true; return false; }); found = gone.Count; Debug.Log("[Starlight Cabaret] The great tree's square: " + found + " things go to its rim");
            }
            // Turned round where it stood, then carried over; and the other way about when it goes back.
            var up = hall.Root.transform.up; foreach (var p in posts) if (p) p.SetActive(square); foreach (var g in ground) { /* (the library's own cut stays while one is down there) */ if (g.Seen && Ours(g.Seen.sharedMesh, g.Whole, g.Level)) g.Seen.sharedMesh = square ? g.Level : g.Whole; if (g.Felt && Ours(g.Felt.sharedMesh, g.Whole, g.Level)) g.Felt.sharedMesh = square ? g.Level : g.Whole; } foreach (var g in gone) if (g.What) { var pivot = hall.Root.transform.TransformPoint(new Vector3(g.Round.x, 0, g.Round.y)); var way = hall.Root.transform.TransformVector(g.Way); if (!square) g.What.position -= way; if (g.Turn != 0) g.What.RotateAround(pivot, up, square ? g.Turn : -g.Turn); if (square) g.What.position += way; }
        }
        // ---- level ground: the drifts on the square and the foot of the railway's bank, with and without them
        readonly System.Collections.Generic.List<(MeshFilter Seen, MeshCollider Felt, Mesh Whole, Mesh Level)> ground = new();
        /// The level copy of a sheet of the grounds, if there is one; and the sheet as it lies now: level while the tree stands. (The secret library lays the drifts back whenever one looks away
        /// from its door or comes out of it, and the bar presses them down under its floor: whoever lays one of them asks here, or the old drifts would cover the square again.)
        internal static Mesh LevelOf(Mesh whole) { if (Instance) foreach (var g in Instance.ground) if (g.Whole == whole) return g.Level; return null; }
        internal static Mesh Lies(Mesh whole) => Instance && Instance.cleared && LevelOf(whole) is { } level && level ? level : whole;
        static bool Ours(Mesh lies, Mesh whole, Mesh level) => !lies || lies == whole || lies == level;
        IEnumerator Level()
        {
            foreach (var cut in GreatTreeStand.Plan["cut"])
            {
                string name = (string)cut["part"]; MeshFilter seen = null; MeshCollider felt = null; foreach (var f in hall.Root.GetComponentsInChildren<MeshFilter>(true)) if (f.name == name) seen = f; foreach (var c in hall.Root.GetComponentsInChildren<MeshCollider>(true)) if (c.name == name + " collision") felt = c;
                if (!seen || !felt || !seen.sharedMesh.isReadable) { Debug.LogWarning("[Starlight Cabaret] The great tree's square is not level: no " + name); continue; }
                int laid = Bar.Laid; var whole = seen.sharedMesh; var v = new System.Collections.Generic.List<Vector3>(whole.vertices); var n = whole.normals; int old = v.Count; var t = whole.triangles; var gone = new System.Collections.Generic.HashSet<int>(); foreach (var k in cut["gone"]) gone.Add((int)k); var left = new System.Collections.Generic.List<int>(t.Length); for (int k = 0; k < t.Length / 3; k++) if (!gone.Contains(k)) { left.Add(t[k * 3]); left.Add(t[k * 3 + 1]); left.Add(t[k * 3 + 2]); }
                var held = new System.Collections.Generic.HashSet<int>(); foreach (var p in cut["vertices"]) { var at = new Vector3((float)p[0], (float)p[1], (float)p[2]); if (GreatTreeStand.Behind(ref at)) held.Add(v.Count); v.Add(at); }
                foreach (var f in cut["triangles"]) { int a = old + (int)f[0], b = old + (int)f[1], c = old + (int)f[2]; if (held.Contains(a) && held.Contains(b) && held.Contains(c)) continue; left.Add(a); left.Add(b); left.Add(c); } yield return null;
                var level = new Mesh { name = name + ", level under the great tree", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; level.SetVertices(v); level.SetTriangles(left, 0); level.RecalculateNormals(); var made = level.normals; if (n.Length == old) System.Array.Copy(n, made, old); level.normals = made; level.RecalculateBounds(); yield return null;
                int id = level.GetInstanceID();
                while (true)
                {
                    var cooking = System.Threading.Tasks.Task.Run(() => Physics.BakeMesh(id, false)); while (!cooking.IsCompleted) yield return null; if (laid == Bar.Laid) break;
                    // (The bar has pressed the same drifts, or let them go, while this copy was being made: its corners come first in it and in the same order.)
                    laid = Bar.Laid; var now = whole.vertices; var corners = level.vertices; System.Array.Copy(now, corners, old); level.vertices = corners;
                }
                ground.Add((seen, felt, whole, level));
            }
        }
        /// A signpost of the grounds' own make where the ways to the pond and to the south door part: «Ёлка».
        readonly System.Collections.Generic.List<GameObject> posts = new();
        IEnumerator Post()
        {
            var root = hall.Root.transform; var at = GreatTreeStand.Plan["post"]; float x = (float)at[0], z = (float)at[1]; var to = Place; var had = new System.Collections.Generic.HashSet<Transform>(); foreach (Transform t in root) had.Add(t);
            var like = root.GetComponentInChildren<MeshRenderer>(true); var letter = Signposts.Letter(root, new System.Collections.Generic.List<(float, float, (string, float)[])> { (x, z, new[] { ("tree", Mathf.Repeat(Mathf.Atan2(to.x - x, to.z - z) * Mathf.Rad2Deg, 360)) }) }, (a, b) => Place.y, like);
            while (true) { bool more; try { more = letter.MoveNext(); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] The great tree has no signpost: " + e.GetType().Name + " " + e.Message); break; } if (!more) break; yield return null; }
            foreach (Transform t in root) if (!had.Contains(t) && (t.name.StartsWith("Signpost", StringComparison.Ordinal) || t.name.StartsWith("Merged lettering", StringComparison.Ordinal))) posts.Add(t.gameObject);
        }
        /// Nobody sees it from the hall, and nothing of it is drawn there: from its middle to a step inside the southern door.
        static bool InHall(Vector3 local) => Mathf.Abs(local.x) < 7.4f && local.z > -6.9f && local.z < 7.5f && local.y < 6 && local.y > -1.5f;
        VenueModel hall; GameObject solid; GreatTreeLook look; bool growing, failed; double now; internal static int TreeHands { get; private set; } JToken from, hungFrom; int hung; readonly ulong[] ticks = new ulong[4]; readonly int[] n = new int[7]; float pushed; byte told; ulong toldAt;
        internal static GreatTreeLook Look => Instance ? Instance.look : null;
        internal void Bind(VenueModel venue) { hall = venue; Instance = this; }

        IEnumerator Grow()
        {
            growing = true; var made = new GreatTreeLook(transform); made.Root.transform.localPosition = Place + Vector3.up * Stage; made.Root.SetActive(false); var steps = made.Raise();
            var watch = new System.Diagnostics.Stopwatch(); long longest = 0, whole = 0; int stretch = 0, slowest = 0; while (true) { watch.Restart(); try { if (!steps.MoveNext()) break; } catch (Exception e) { made.Missing += e.GetType().Name + ": " + e.Message; break; } long took = watch.ElapsedMilliseconds; whole += took; stretch++; if (took > longest) { longest = took; slowest = stretch; } yield return null; }
            if (!made.Ready) { growing = false; failed = true; Debug.LogWarning("[Starlight Cabaret] The great tree cannot be shown: " + made.Missing); made.Drop(); yield break; }
            var level = Level(); while (level.MoveNext()) yield return level.Current;
            var post = Post(); while (post.MoveNext()) yield return post.Current;
            // Solid here as in the world, or the two would pull against each other; only with a world that has them.
            solid = new GameObject("Great tree, solid"); solid.transform.SetParent(transform, false); solid.transform.localPosition = Place; solid.layer = gameObject.layer; foreach (var g in GreatTreeStand.Plan["colliders"]) { var o = new GameObject((string)g["name"]) { layer = gameObject.layer }; o.transform.SetParent(solid.transform, false); var c = g["center"]; var z = g["size"]; o.transform.localPosition = new Vector3((float)c[0], (float)c[1], (float)c[2]); o.transform.localRotation = Quaternion.Euler(0, (float)g["yaw"], 0); o.AddComponent<BoxCollider>().size = new Vector3((float)z[0], (float)z[1], (float)z[2]); }
            { /* The pond before it (Grounds/layout.json, "pond"; its ice lies three centimetres over the plain, Grounds.Pond). */ var at = Place; made.Ice(new Vector3(2f - at.x, .03f - Stage, -49.8f - at.z), new Vector2(8.7f, 4.75f)); }
            cord = new Material(Shader.Find("Sprites/Default")) { name = "Great tree rope" }; Hoist = new GreatTreeHoist(made.Root.transform, made.Solid, cord, made.Hold); look = made; growing = false; StartCoroutine(TreeSound.Load("tree_hush", "tree_count", "tree_finale", "tree_show", "tree_lever")); StartCoroutine(TreeSky.Warm()); /* (only now: while the ground was being levelled a second tree began to grow) */ Debug.Log("[Starlight Cabaret] The great tree: " + GreatTreeForm.Boughs.Count + " boughs, " + GreatTreeForm.CardCount + " cards, " + made.Triangles + " triangles, " + GreatTreeLook.Bulbs + " lights; grown in " + stretch + " frames, " + whole + " ms, the longest " + longest + " ms (" + slowest + ")");
        }

        void LateUpdate()
        {
            bool here = hall != null && hall.Visible && Supported;
            if (solid && solid.activeSelf != here) solid.SetActive(here); if (!here && cleared && hall != null) Clear(false);
            if (!here) { if (look != null && look.Root.activeSelf) look.Root.SetActive(false); if (yard.Count > 0) Bright(); if (bed && bed.isPlaying) bed.Stop(); Fin = 0; Phase = Lit; Unbow(); return; }
            if (look == null) { if (!growing && !failed) StartCoroutine(Grow()); return; }
            Clear(true); var view = Camera.main; bool shown = !(view && InHall(hall.Root.transform.InverseTransformPoint(view.transform.position))); if (look.Root.activeSelf != shown) look.Root.SetActive(shown);
            double room = NativeCabaretClient.FestiveTick / (double)NativeCabaretClient.TickHz; now += Time.unscaledDeltaTime; double off = room - now; now = Math.Abs(off) > .35 ? room : now + off * Mathf.Min(1, Time.unscaledDeltaTime * 3);
            Read(); ticks[3] = toldAt; Phase = NewYearNight.Step(told, ref ticks[3]); if (Pushing && (Phase != Lever || !AtLever)) { Pushing = false; if (Phase == Lever) Push(false); }
            var ornaments = NativeCabaretClient.World?["ornaments"]; if (!ReferenceEquals(ornaments, hungFrom) && ornaments is JArray list) { hungFrom = ornaments; hung = list.Count; look.Hang(list); }
            Hear(); Lean(); Give(); Mark(); Hoist.Keys(); Hoist.Draw(now, Time.unscaledDeltaTime, (float)(now % 4096)); Yard(); var cam = Camera.main; if (!cam) return;
            int clock = NativeCabaretClient.Timestamp; var wind = new EstateWind(clock, Quaternion.identity, Spindrift.Gust); var show = Now(); Fire(cam.transform.position); Lights(cam.transform.position); look.Watch(Time.unscaledDeltaTime, Fin > 0 || Showing >= 0 || Phase == Count, NewYearNight.Near ? 50 : 10); Rehearse(cam.transform.position, shown);
            // One gust for snow, dust and tree (EstateWind is worked out from the room's clock, so that the last three seconds of it are known). It lies down while it is counted
            // and until the star wakes; in the finale it is half a breath.
            lull = Mathf.MoveTowards(lull, Fin > 0 ? Fin < TreeFinale.Star ? 0 : .5f : Phase != Lit || show.Is == 13 ? 0 : 1, Time.unscaledDeltaTime * .4f); for (int k = 0; k < look.Gusts.Length; k++) look.Gusts[k] = lull * GreatTreeLook.Felt(new EstateWind(unchecked(clock - (int)(k * GreatTreeLook.GustStep * 1000)), Quaternion.identity, Spindrift.Gust).Gust);
            look.Draw(now, Time.unscaledDeltaTime, show, cam.transform.position, new Vector4(wind.Direction.x, 0, wind.Direction.z, wind.Gust));
        }
        void Read()
        {
            var t = NativeCabaretClient.World?["tree"]; if (ReferenceEquals(t, from) || t is not JArray a || a.Count < 15) return; from = t;
            n[0] = (int)a[0]; n[1] = (int)a[1]; ticks[0] = (ulong)a[2]; n[2] = (int)a[3]; n[3] = (int)a[4]; ticks[1] = (ulong)a[5]; ticks[2] = (ulong)a[6]; n[4] = Mathf.Clamp((int)a[7], 0, 4); n[5] = Mathf.Clamp((int)a[8], 0, 4); told = (byte)(int)a[10]; ticks[3] = toldAt = (ulong)a[11]; pushed = (float)a[12]; TreeHands = (int)a[13];
        }
        /// Seconds of the finale, whoever began it (0: none); and whether it is midnight's.
        internal static float Fin { get; private set; }
        /// Seconds of the small show (less than nothing: none).
        internal static float Showing { get; private set; } = -1; float kindled = -1;
        float swell; bool lately;
        float After(ulong tick) => Mathf.Max(0, (float)(now - tick / (double)NativeCabaretClient.TickHz));
        float lull = 1; bool played;
        TreeShow Now()
        {
            float pace = Paces[n[4]]; Since = After(ticks[3]); float after = lately && Phase == Lit ? Since : 1000; if (Phase == Climb) lately = Since > TreeFinale.Whole - 3; /* (one that was broken off, a test run stopped, leaves neither paper nor embers) */ else if (Phase != Lit) lately = false;
            var s = new TreeShow { Was = n[0], WasPaint = n[1], WasAge = After(ticks[0]) * pace, Is = n[2], Paint = n[3], Age = After(ticks[1]) * pace, Come = Mathf.Clamp01(After(ticks[2]) / Melt), Bright = Levels[n[5]] * (1 + .15f * Mathf.Clamp01(hung / 200f)), Climb = 1, Edge = .05f };
            // To the music of the stage: its own beat and how loud it is; without music a slow swell, so that the pattern never stands dead.
            var music = HallMusic.Heard; if (music.Music) { s.Beat = 1 - Mathf.Repeat((float)(music.Beat - Math.Floor(music.Beat)), 1); swell = Mathf.Lerp(swell, Mathf.Clamp01(.25f + .75f * music.Loud), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 5)); }
            else { s.Beat = 1 - (float)(now / 3.2 % 1); swell = Mathf.Lerp(swell, .42f + .22f * Mathf.Sin((float)(now % 4096) * .7f), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 1.5f)); } s.Bass = swell;
            // The finale: after the count, and at midnight, when twelve strikes, by itself. Whoever comes late sees and hears the rest of it.
            float twelve = Phase == Lit && GoodsStage.Instance ? ShowTime.Struck(GoodsStage.Instance) : -1; Fin = Phase == Climb ? Mathf.Max(.001f, Since) : twelve >= 0 && twelve < TreeFinale.Whole ? Mathf.Max(.001f, twelve) : 0; s.Dark = 1; s.Wash = .10f;
            if (Fin > 0) { s.Fin = Fin; s.Was = s.Is = 14; s.WasAge = s.Age = Fin; s.Come = 1; s.Bright = 1; return s; }
            // A minute of snow of light over the yard afterwards.
            float gone = twelve >= TreeFinale.Whole ? twelve - TreeFinale.Whole : after; s.Fall = Mathf.Clamp01(1 - gone / 60); s.Paper = Fin > 0 ? Fin : gone < GreatTreeLook.RibbonStays ? TreeFinale.Whole + gone : 0; /* (the paper lies there when the piece is over) */
            // From the last chord into the evening light by light, not at a stroke.
            if (gone < 4) { s.Was = 14; s.WasAge = TreeFinale.Whole + gone; s.Come = Mathf.Clamp01(gone / 4); }
            // When a pattern begins anew the star flashes and all bulbs with it.
            float turned = After(ticks[2]); if (Phase == Lit && ticks[2] > 0) s.Flash = Mathf.Exp(-turned * 1.5f) * Mathf.Clamp01(turned * 6);
            // Before it has been lit for the first time this evening it stands at a third of its light; then, whoever lit it, it wakes over eight seconds.
            bool lit = from is JArray f0 && f0.Count > 14 && (bool)f0[14]; kindled = kindled < 0 ? lit ? 1 : .34f : Mathf.MoveTowards(kindled, lit || Phase != Lit ? 1 : .34f, Time.unscaledDeltaTime / 12); s.Bright *= kindled;
            Showing = -1; if (Phase == Lit)
            {
                // At the end of every phrase something small happens over the yard; every ten minutes a small show, for everybody at the same moment.
                var (what, ago) = GreatTreeLook.Turn(s.Is, s.Age); if (what == 0 && ago < 7.2f) { s.RingAge = ago; s.RingPower = .55f * kindled; } s.Wash = Mathf.Lerp(.12f, .30f, kindled);
                float show = (float)(now % TreeFinale.ShowEvery); if (show > TreeFinale.ShowEnd + GreatTreeLook.RibbonStays) played = false; else if (played && s.Paper <= 0) { s.Paper = show; s.Few = true; }
                if (lit && show < TreeFinale.ShowWhole && gone > 90 && turned > 6)
                {
                    Showing = show; played = true; float leave = Mathf.Clamp01((TreeFinale.ShowWhole - show) / 4); s.Was = s.Is; s.WasPaint = s.Paint; s.WasAge = s.Age; s.Is = 15; s.Age = show; s.Come = Mathf.Min(Mathf.Clamp01(show / 2.6f), leave); s.Fount = TreeFinale.ShowFountains(show); s.Flash = TreeFinale.ShowFlash(show); s.Fall = 1; s.Wash = .26f; s.RingAge = show > TreeFinale.ShowEnd ? show - TreeFinale.ShowEnd : show > TreeFinale.ShowStar ? show - TreeFinale.ShowStar : 0; s.RingPower = s.RingAge > 0 && s.RingAge < 7.2f ? .9f : 0;
                }
            }
            switch (Phase)
            {
                // The light goes down to the foot, as if it were drawn into the snow.
                case Hush: { float k = Mathf.Clamp01(Since / (HushSeconds - 1.5f)); s.Climb = 1 - k * k * (3 - 2 * k); s.Edge = .22f; break; }
                // What the hands have done so far shows as a glow at the foot.
                case Lever: s.Climb = .012f + .05f * pushed; s.Edge = .05f; s.Bright *= .30f + .5f * pushed; break;
                // It counts itself, in its own bulbs, for the whole yard to read.
                case Count: s.Was = s.Is = 13; s.Come = 1; s.Own = Mathf.Clamp(CountSeconds - Mathf.Floor(Since), 1, 10); s.WasAge = s.Age = Since - Mathf.Floor(Since); s.Bright = Mathf.Max(1, s.Bright); break;
            }
            // The last minute before New Year it tells the seconds, 59 to 11, softly, while the yard grows dark as well; then the loud ten. (Only the number is
            // given here: how it stands on the tree is GreatTree.cginc's.)
            int still = Fin > 0 || Phase == Count || Phase == Climb ? 0 : NewYearNight.Seconds;
            if (still > 0) { float left = (float)NewYearNight.Left; s.Was = n[2]; s.WasPaint = n[3]; s.WasAge = After(ticks[1]) * pace; s.Is = 13; s.Own = still; s.Age = 1 - Mathf.Repeat(left, 1); s.Come = Mathf.Clamp01((60 - left) / 2.5f); s.Climb = 1; s.Edge = .05f; s.Bright = Mathf.Max(.8f, s.Bright); s.Flash = s.RingPower = 0; s.Fount = Vector4.zero; Showing = -1; }
            // While it waits and counts the whole yard sinks; at three, two, one it dips with every stroke.
            if (Phase == Hush || Phase == Lever || Phase == Count) { float k = dark * dark * (3 - 2 * dark); s.Dark = Mathf.Lerp(1, .52f, k) * (Phase == Count && Since > 7 ? 1 - .30f * Mathf.Exp(-(Since % 1) * 4) : 1); s.Wash = Phase == Count ? .05f : 0; }
            return s;
        }

        // ---- the yard goes dark for it
        /// A lamp of the yard: `own` is what its master wants of it at this moment, `put` what we made of that.
        sealed class Lamp { internal Light Light; internal float Own, Put, Share, Far; internal bool Sky; }
        readonly System.Collections.Generic.List<Lamp> yard = new(); float dark;
        /// The yard's garlands and lanterns outdoors ask here how much of their light they may show (FestiveLights): black after the count, back where the ring has passed.
        internal static bool Dims => Instance && Instance.look != null && Instance.look.Root.activeSelf && (Fin > 0 && Fin < 12 || Instance.dark > .01f);
        internal static float YardAt(Vector3 at) { var f = Instance.look.Root.transform.position; float far = new Vector2(at.x - f.x, at.z - f.z).magnitude, k = Instance.dark; if (far > 75) return 1; return Fin > 0 ? TreeFinale.Yard(Fin, far, Mathf.Repeat(at.x * 3.7f + at.z * 5.3f, 1)) : 1 - k * k * (3 - 2 * k) * .72f; }
        void Yard()
        {
            bool fin = Fin > 0 && Fin < 12, waits = Phase == Hush || Phase == Lever || Phase == Count, wanted = waits || fin;
            if (wanted && yard.Count == 0)
                foreach (var l in hall.Root.GetComponentsInChildren<Light>(true))
                {
                    if (l.transform.IsChildOf(look.Root.transform)) continue; bool sky = l.type == LightType.Directional; float far = sky ? 0 : Vector3.Distance(l.transform.position, look.Root.transform.position); if (far > 62) continue;
                    // The moon stays, only lower: nobody shall stumble. Lamps far off go down less, so that the dark lies round the tree.
                    yard.Add(new Lamp { Light = l, Own = l.intensity, Put = l.intensity, Far = far, Sky = sky, Share = sky ? .45f : Mathf.Lerp(.92f, .55f, Mathf.InverseLerp(14, 42, far)) });
                }
            dark = fin ? 0 : Mathf.MoveTowards(dark, waits ? 1 : 0, Time.unscaledDeltaTime / (waits ? 4.5f : 7)); if (yard.Count == 0) return; float k = dark * dark * (3 - 2 * dark);
            foreach (var l in yard) { if (!l.Light) continue; if (Mathf.Abs(l.Light.intensity - l.Put) > .0005f) l.Own = l.Light.intensity; l.Put = l.Own * (fin ? l.Sky ? Mathf.Lerp(.12f, 1, (Fin - TreeFinale.Blow) / 2.4f) : TreeFinale.Yard(Fin, l.Far, Mathf.Repeat(l.Far * 7.3f, 1)) : 1 - k * l.Share); l.Light.intensity = l.Put; }
            if (!wanted && dark <= 0) { Bright(); }
        }
        void Bright() { foreach (var l in yard) if (l.Light && Mathf.Abs(l.Light.intensity - l.Put) < .0005f) l.Light.intensity = l.Own; yard.Clear(); dark = 0; }

        // ---- what one hears of the lighting, all over the yard; whoever comes in the middle of it hears it from the next step on
        AudioSource voice, hands, bed; AudioLowPassFilter dull; TreeLoud loudly; float astray; int tenths = -1; float hallNow;
        AudioSource Voice(string name, float reach, bool loop) { var go = new GameObject(name); go.transform.SetParent(look.Root.transform, false); go.transform.localPosition = Vector3.up * 3; var v = go.AddMapSound(); v.playOnAwake = false; v.loop = loop; v.spatialBlend = 1; v.dopplerLevel = 0; v.rolloffMode = AudioRolloffMode.Linear; v.minDistance = 9; v.maxDistance = reach; return v; }
        static AudioClip Clip(string name) => GoodsStage.Instance ? GoodsStage.Instance.Clip(name) : null;
        // ---- boughs that give way under what is hung or touched there, and find their height again
        readonly System.Collections.Generic.Dictionary<int, (float At, float Deep)> dips = new(); readonly System.Collections.Generic.List<int> still = new();
        internal static void Dip(int seat, float share = 1) { if (Instance && (uint)seat < GreatTreeForm.SeatCount) Instance.dips[GreatTreeForm.Seats[seat].Bough] = (Time.unscaledTime + (share == 1 ? .9f : 0), share); }
        void Give()
        {
            if (dips.Count == 0) return; still.Clear();
            foreach (var d in dips) { float t = Time.unscaledTime - d.Value.At; if (t < 0) continue; if (t > 2) { still.Add(d.Key); look.Bough(d.Key, 0, 1); continue; } look.Bough(d.Key, d.Value.Deep * .16f * Mathf.Exp(-t * 3.6f) * Mathf.Sin(t * 5.2f + .25f) + d.Value.Deep * .035f * Mathf.Exp(-t * 2.6f), 1); }
            foreach (int k in still) dips.Remove(k);
        }
        // ---- the free place one looks at, while one holds something to hang
        void Mark() { var stage = GoodsStage.Instance; var hand = GoodsStage.Active ? GoodsStage.Mine.Hand : null; bool holds = hand != null && (hand.Kind == Goods.Ornament || hand.Kind == Goods.Bauble && hand.Phase == BaubleKind.Chosen); look.Show(holds && stage && BaubleTree.AtTree(stage) ? BaubleTree.Free(stage) : -1); }

        float pulled, jerk;
        /// It gives way in jerks, tooth by tooth, goes over at the end with its own weight, and rises again when the tree is lit.
        void Lean()
        {
            float to = Phase == Lever ? Mathf.Floor(pushed * 14) / 14 * .86f : Phase == Count || Phase == Climb ? 1 : 0; jerk = Mathf.Lerp(jerk, (to - pulled) * (Phase == Lit ? 1.2f : 16), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 14)); pulled = Mathf.Clamp(pulled + jerk * Time.unscaledDeltaTime, 0, 1.03f); look.Pull(pulled);
        }
        /// Count and finale: one piece in two ears, always at the room's own second, so that whoever comes late or steps out of the hall is at the right place in it.
        /// Near the tree it stands all round one; farther off it comes from the tree and grows darker; in the hall it is a quarter as loud.
        /// How far the piece is from the room's second now (for the probe; -1: nothing plays).
        internal static float Astray => Instance && Instance.bed && Instance.bed.isPlaying && Instance.bed.clip && Fin > 0 ? Mathf.Abs(Instance.bed.time - Fin) : -1;
        void Bed()
        {
            string want = null; float t = 0, loud = 1; if (Fin > 0) (want, t) = ("tree_finale", Fin); else if (Phase == Hush) (want, t) = ("tree_hush", Since); else if (Phase == Count) (want, t) = ("tree_count", Since); else if (Showing >= 0) (want, t) = ("tree_show", Showing);
            var clip = want == null ? null : TreeSound.Get(want); if (!clip || t > clip.length - .08f) { if (bed && bed.isPlaying && want == null && !(Phase == Lit && bed.clip && bed.clip == TreeSound.Get("tree_finale") && bed.time > TreeFinale.Whole - 3)) /* (the last chord rings out; a finale that was broken off does not play on) */ { bed.volume = Mathf.MoveTowards(bed.volume, 0, Time.unscaledDeltaTime * 2); if (bed.volume <= 0) bed.Stop(); } return; }
            if (!bed) { var go = new GameObject("Great tree, count and finale"); go.transform.SetParent(transform, false); bed = go.AddMapSound(); bed.playOnAwake = false; bed.dopplerLevel = 0; bed.rolloffMode = AudioRolloffMode.Linear; bed.minDistance = 900; bed.maxDistance = 1000; bed.priority = 8; dull = go.AddComponent<AudioLowPassFilter>(); loudly = go.AddComponent<TreeLoud>(); }
            var eye = Camera.main; if (!eye) return; var foot = look.Root.transform.position + Vector3.up * 5; bed.transform.position = foot; var to = eye.transform.position - foot; float far = new Vector2(to.x, to.z).magnitude; bool away = far > 150 || Mathf.Abs(to.y) > 45; var within = hall.Root.transform.InverseTransformPoint(eye.transform.position); hallNow = Mathf.MoveTowards(hallNow, InHall(within) || Bar.Indoors(within) > 0 ? 1 : 0, Time.unscaledDeltaTime * 3);
            /* (the small show is for those who stand by it: from thirty-five metres on, and in the hall, one hears nothing of it) */ loud *= want == "tree_show" ? (1 - Mathf.InverseLerp(12, 35, far)) * (1 - hallNow) * .8f : away ? 0 : Mathf.Lerp(1, .30f, Mathf.Pow(Mathf.InverseLerp(9, 70, far), .75f)) * Mathf.Lerp(1, .42f, hallNow); bed.volume = loud; loudly.Gain = want == "tree_show" ? 2.2f : want == "tree_finale" ? 2.3f : 3.6f; bed.spatialBlend = Mathf.Lerp(.32f, .80f, Mathf.InverseLerp(8, 45, far)); bed.spread = Mathf.Lerp(180, 50, Mathf.InverseLerp(8, 45, far)); dull.cutoffFrequency = Mathf.Lerp(22000, 6500, Mathf.InverseLerp(10, 60, far)) * Mathf.Lerp(1, .32f, hallNow); dull.enabled = dull.cutoffFrequency < 21000;
            // New Year is for whoever stays in the hall too: ten decibels under what one hears beside the tree.
            if (hallNow > 0 && !away && want != "tree_show" && NewYearNight.Near) bed.volume = Mathf.Lerp(loud, .316f, hallNow);
            // It starts at the room's second (the place is told after Play: told before, a source that already sounds begins again at nought) and is only brought back
            // when it has been off for a while: a long frame puts the two clocks apart for a moment and together again.
            float at = Mathf.Clamp(t, 0, clip.length - .05f), off = Mathf.Abs(bed.time - at); if (bed.clip != clip || !bed.isPlaying) { bed.Stop(); bed.clip = clip; bed.Play(); bed.time = at; astray = 0; } else if (off < .22f) astray = 0; else if ((astray += Time.unscaledDeltaTime) > (off > 1.5f ? .25f : .8f)) { bed.time = at; astray = 0; }
        }
        /// While it is counted and lit everything else of the estate bows: fires, lamps, snow, steps, the hall's music and the stage by eight decibels, and all of
        /// it is silent in the second before the blow. The guests' voices do not (they pass over the listener's own volume), nor the tree.
        static float bowed = 1, given = 1; static bool bows; float asked;
        /// It is hushed, counted or lit just now: whoever plays music elsewhere is quiet (BarMusic).
        internal static bool Stills { get; private set; }
        void Bow()
        {
            Stills = Fin > 0 && Fin < TreeFinale.Whole || Phase == Hush || Phase == Count;
            float to = Fin > 0 ? Fin < TreeFinale.Blow ? 0 : Fin < TreeFinale.Whole - 3 ? .40f : 1 : Phase == Hush ? .55f : Phase == Lever ? .60f : Phase == Count ? .32f : 1; if (!bows && to >= 1) return;
            if (!bows) { bows = true; given = AudioListener.volume; bowed = 1; asked = 0; } bowed = Mathf.MoveTowards(bowed, to, Time.unscaledDeltaTime * (to <= 0 ? 7 : to < bowed ? .9f : Fin > 0 ? 3 : .35f)); AudioListener.volume = given * bowed; if (bed) bed.ignoreListenerVolume = true; if (hands) hands.ignoreListenerVolume = true;
            if ((asked -= Time.unscaledDeltaTime) <= 0) { asked = 1; NativeCabaretVoice.OverBow(true); } if (bowed >= 1 && to >= 1) Unbow();
        }
        static void Unbow() { if (!bows) return; bows = false; bowed = 1; AudioListener.volume = given; NativeCabaretVoice.OverBow(false); }
        // ---- the fire over the estate, as long as the finale lasts, for whoever is outdoors and has not switched fireworks off
        float outdoors;
        /// Once an evening, when somebody has been outdoors for half a minute and nothing is going on; whoever comes later than that gets it while the yard hushes.
        void Rehearse(Vector3 eye, bool shown)
        {
            bool calm = Fin <= 0 && (Phase == Lit && Showing < 0 || Phase == Hush || Phase == Lever || NewYearNight.Seconds > 15); if (calm && (look.Rehearsed || !shown)) Ahead(); /* (in the hall one hears the sky as well) */
            if (look.Rehearsed) return; outdoors = shown ? outdoors + Mathf.Min(.1f, Time.unscaledDeltaTime) : 0; bool soon = Phase == Hush || Phase == Lever || NewYearNight.Seconds > 15;
            if (shown && Fin <= 0 && (Phase == Lit && Showing < 0 && outdoors > 25 || soon && outdoors > 1)) look.Rehearse(eye, SaluteTime.Share);
        }
        void Fire(Vector3 eye)
        {
            float strength = SaluteTime.Strength, f = look.Root.activeSelf ? Fin > 0 ? Fin : Phase == Lit && lately && Since < 9 ? TreeFinale.Whole + Since : 0 : 0; look.Fire(f, eye, SaluteTime.Share * strength);
        }
        void Hear()
        {
            if (!voice) { voice = Voice("The tree's voice", 75, false); hands = Voice("The great lever", 26, true); }
            void Play(string name, float loud) { var clip = Clip(name); if (clip) voice.PlayOneShot(clip, loud); }
            Bed(); Shots();
// (Soft oak and rope; gone within a third of a second when the last hand lets go, and nothing of it under the count.)
            bool work = Phase == Lever && TreeHands > 0; if (work && !hands.isPlaying) { hands.clip = TreeSound.Get("tree_lever"); if (hands.clip) hands.Play(); } hands.volume = Mathf.MoveTowards(hands.volume, work ? .70f : 0, Time.unscaledDeltaTime * (work ? 3 : 3.4f)); if (!work && hands.isPlaying && (hands.volume <= 0 || Phase == Climb)) hands.Stop(); Bow();
            // At every tenth ornament it answers; and the fuller it hangs the fuller it shines.
            if (tenths >= 0 && hung / 10 > tenths) Play("tree_tenth", .8f); tenths = hung / 10;
        }

        // ---- what the host's desk sends
        static void Send(JObject k) => NativeCabaretClient.QuestAction(new JObject { ["action"] = "quest", ["command"] = new JObject { ["do"] = "tree", ["k"] = k } });
        internal static void Pattern(int k) => Send(new JObject { ["op"] = "pattern", ["n"] = k });
        internal static void Paint(int k) => Send(new JObject { ["op"] = "paint", ["n"] = k });
        internal static void Pace(int k) => Send(new JObject { ["op"] = "pace", ["n"] = k });
        internal static void Bright(int k) => Send(new JObject { ["op"] = "bright", ["n"] = k });
        internal static void Programme(bool on) => Send(new JObject { ["op"] = "programme", ["on"] = on });
        internal static void LightNow() => Send(new JObject { ["op"] = "light" });
        internal static void CallOff() => Send(new JObject { ["op"] = "off" });
        internal static void ByItself(bool on) => Send(new JObject { ["op"] = "new_year", ["on"] = on });
        internal static void Clear(int? seat) { var k = new JObject { ["op"] = "clear" }; if (seat is { } s) k["seat"] = s; Send(k); }
        internal static void TakeFrom(int basket, int which) => Send(new JObject { ["op"] = "basket", ["what"] = basket, ["v"] = which });
        internal static void Board() => Send(new JObject { ["op"] = "board" });
        internal static void Alight() => Send(new JObject { ["op"] = "alight" });
        internal static void Wind(int way) => Send(new JObject { ["op"] = "wind", ["way"] = way });
        internal static void Push(bool on) => Send(new JObject { ["op"] = "push", ["on"] = on });

        void OnDisable() { Bright(); Unbow(); Quiet(); }
        void OnDestroy() { Stills = false; if (Instance == this) Hoist = null; if (cord) Destroy(cord); foreach (var g in ground) if (g.Level) Destroy(g.Level); ground.Clear(); look?.Drop(); look = null; if (Instance == this) Instance = null; }
    }
}
