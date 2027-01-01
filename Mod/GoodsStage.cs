using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Draws the newer goods of the stall for everybody here: what each guest holds and wears, how it comes to the hand and
    // leaves it, what flies, what is handed over; and the keys for one's own. What a thing looks like and does is in its own
    // GoodsKind and GoodsView. Nothing is counted out here: a hall of sixty with one each has sixty views.
    [DefaultExecutionOrder(15530)]
    internal sealed partial class GoodsStage : MonoBehaviour
    {
        static GoodsStage me;
        internal static GoodsStage Instance => me;
        VenueModel hall;
        internal void Bind(VenueModel venue) { hall = venue; me = this; GoodsArt.Ready(); }
        internal static bool Active => me && me.hall != null && me.hall.Visible && Goods.Supported;

        // ---- what everybody has, read once for every row the world sends
        readonly Dictionary<int, GoodsOf> guests = new();
        readonly HashSet<int> here = new(); readonly List<int> gone = new();
        static readonly GoodsOf Nothing = new();
        internal static GoodsOf Has(int actor) => me && me.guests.TryGetValue(actor, out var g) ? g : Nothing;
        internal static GoodsOf Mine => Has(CabaretNetwork.Actor);
        void ReadGuests()
        {
            here.Clear();
            if (NativeCabaretClient.FestivePlayers is { } rows)
                foreach (var row in rows)
                {
                    int actor = (int)row["actor"]; here.Add(actor); var told = row["goods"];
                    if (!guests.TryGetValue(actor, out var g)) guests[actor] = g = new GoodsOf();
                    if (!ReferenceEquals(told, g.Told)) g.Read(told);
                }
            gone.Clear(); foreach (int a in guests.Keys) if (!here.Contains(a)) gone.Add(a);
            foreach (int a in gone) guests.Remove(a);
        }

        // ---- the clock: the world's ticks in seconds, without the little steps of its messages
        double now; internal double Now => now;
        void Clock()
        {
            double told = NativeCabaretClient.FestiveTick / (double)NativeCabaretClient.TickHz; now += Time.unscaledDeltaTime;
            double off = told - now; now = Math.Abs(off) > .35 ? told : now + off * Mathf.Min(1, Time.unscaledDeltaTime * 3);
        }
        internal static double Seconds(ulong tick) => tick / (double)NativeCabaretClient.TickHz;
        /// Seconds since a tick of the world, never less than nothing.
        internal float Since(ulong tick) => tick == 0 ? 0 : Mathf.Max(0, (float)(now - Seconds(tick)));

        // ---- the views
        sealed class Shown
        {
            internal GoodsView View; internal GoodsOne One; internal int Actor; internal bool Worn, Left; internal float LeftAt, CameAt; internal Vector3 CameFrom; internal bool Away; internal int Seen;
            internal Vector3 Grip; internal Quaternion Turn;
        }
        readonly Dictionary<(int actor, ulong id), Shown> views = new(); readonly List<(int, ulong)> over = new();
        const float ComeSeconds = .42f, GoSeconds = .3f;

        void Update()
        {
            if (!Active) { if (views.Count > 0 || told.Count > 0) Clear(); guests.Clear(); return; }
            Clock(); ReadGuests(); Keys();
        }
        void LateUpdate()
        {
            if (!Active) return;
            Events(); int frame = Time.frameCount;
            foreach (var pair in guests)
            {
                if (pair.Value.Hand != null) Show(pair.Key, pair.Value.Hand, false, frame);
                foreach (var w in pair.Value.Worn) Show(pair.Key, w, true, frame);
            }
            over.Clear();
            foreach (var pair in views)
            {
                var s = pair.Value;
                if (s.Seen != frame && !s.Left) { s.Left = true; s.LeftAt = Time.unscaledTime; s.Away = Has(s.Actor).Bag.ContainsKey(s.One.Kind) || s.One.Uses > 1; }
                bool there = Pose(s.Actor, out var h, !s.Worn && (!s.Left || s.Away && Time.unscaledTime - s.LeftAt < GoSeconds)) && Draw(s, ref h);
                if (s.Left && (!there || Time.unscaledTime - s.LeftAt > (s.View.Lingers ? 6 : s.Away ? GoSeconds : 0))) over.Add(pair.Key);
                else if (s.View.Root && s.View.Root.activeSelf != there) s.View.Root.SetActive(there);
            }
            foreach (var key in over) { views[key].View.Dispose(); views.Remove(key); }
            BubblesAbout.Tick(this, hall); BaubleTree.Tick(this, hall); CocktailGlow.Tick(this); BarTop.Tick(this); BarGlasses.Tick(this); BarMix.Tick(this); ShowTime.Settle(Time.unscaledDeltaTime); SaluteTime.Settle(Time.unscaledDeltaTime);
        }
        readonly HashSet<int> broken = new();
        void Show(int actor, GoodsOne one, bool worn, int frame)
        {
            var key = (actor, one.Id);
            if (!views.TryGetValue(key, out var s))
            {
                var kind = Goods.Of(one.Kind); if (kind == null) return;
                GoodsView view = null;
                if (!broken.Contains(one.Kind)) try { view = kind.View(this, transform, one); } catch (Exception e) { broken.Add(one.Kind); Debug.LogError("[Starlight Cabaret] Goods: kind " + one.Kind + " cannot be drawn: " + e); }
                view ??= new PlainGoods(transform, "stand-in", GoodsArt.Mesh("stand-in", () => GoodsArt.Ball(.035f)), GoodsArt.Plain("stand-in", new Color(.7f, .55f, .4f), .3f), Goods.Whole(one.Kind));
                view.Stage = this; view.Actor = actor; view.One = one;
                views[key] = s = new Shown { View = view, Actor = actor, CameAt = one.From <= GreatTreePresents.From ? Time.unscaledTime + GreatTreePresents.Leaves - Since(one.Since) : Since(one.Since) < 1 && one.Phase == 0 || one.From != 0 && Since(one.Since) < 1 ? Time.unscaledTime : -9 };
                s.CameFrom = one.From <= GreatTreePresents.From ? GreatTreePresents.Hover(GreatTreePresents.From - one.From) : one.From == -1 && hall.Stall is { } ? CounterNear(actor) : one.From > 0 && Pose(one.From, out var giver) ? giver.Grip : Vector3.zero;
                if (actor == CabaretNetwork.Actor && view.Root) OwnShadow.Carry(view.Root);
            }
            s.One = s.View.One = one; s.Worn = worn; s.Seen = frame; s.Left = false;
        }
        bool Draw(Shown s, ref GoodsHand h)
        {
            if (Time.unscaledTime < s.CameAt) return false; // (still on its way out of a present: GreatTreePresents.cs)
            if (!s.Worn)
            {
                // It comes from the counter, from a friend's hand, or up out of the bag; and goes back down into it.
                var bag = h.Neck + h.Body * new Vector3(.26f, -.55f, .05f);
                float came = Mathf.Clamp01((Time.unscaledTime - s.CameAt) / ComeSeconds), eased = 1 - Mathf.Pow(1 - came, 3);
                if (came < 1)
                {
                    var from = s.CameFrom == Vector3.zero ? bag : s.CameFrom; var to = h.Grip;
                    h.Grip = Vector3.Lerp(from, to, eased) + Vector3.up * (Mathf.Sin(eased * Mathf.PI) * (s.CameFrom == Vector3.zero ? .02f : .12f));
                    h.Turn = Quaternion.Slerp(h.Turn * Quaternion.Euler(-50, 0, 30), h.Turn, eased);
                }
                else if (s.Left && s.Away)
                {
                    float go = Mathf.Clamp01((Time.unscaledTime - s.LeftAt) / GoSeconds); go *= go;
                    h.Grip = Vector3.Lerp(h.Grip, bag, go); h.Turn = Quaternion.Slerp(h.Turn, h.Turn * Quaternion.Euler(-60, 0, 20), go);
                }
            }
            s.Grip = h.Grip; s.Turn = h.Turn; s.View.Frame(h); return true;
        }
        Vector3 CounterNear(int actor)
        {
            var stall = StallDressing.Instance; if (!stall || !Pose(actor, out var h)) return Vector3.zero;
            var at = stall.transform.position; var to = (at - h.Grip); to.y = 0; return h.Grip + Vector3.ClampMagnitude(to, .8f) + Vector3.down * .12f;
        }
        /// Where this guest's hand, mouth and neck are. False: not here to be seen. `holds`: there is a thing in that hand
        /// (who only asks must not lift a guest's arm by it: everybody about me stood there with an arm stretched out).
        internal bool Pose(int actor, out GoodsHand h, bool holds = false)
        {
            h = new GoodsHand { Actor = actor, Own = actor == CabaretNetwork.Actor, Now = now, Dt = Time.unscaledDeltaTime }; var cam = Camera.main;
            if (h.Own)
            {
                if (!cam || !PlayerController.instance || !PlayerAvatar.instance || SemiFunc.IsSpectating()) return false;
                var t = cam.transform; var flat = Vector3.ProjectOnPlane(t.forward, Vector3.up); h.Face = t.rotation;
                h.Body = Quaternion.LookRotation(flat.sqrMagnitude > .01f ? flat : t.up, Vector3.up);
                h.Grip = t.TransformPoint(.165f, -.150f, .42f); h.Turn = t.rotation * Quaternion.Euler(12, 0, 8); h.Mouth = t.TransformPoint(0, -.105f, .15f); h.Lips = t.TransformPoint(0, -.120f, .19f); h.Scale = 1; h.Neck = t.position + h.Body * new Vector3(0, -.225f, -.02f);
                return true;
            }
            var guest = NativeCabaretClient.FindGuest(actor); if (!guest || !guest.gameObject.activeInHierarchy) return false;
            var rig = guest.GetComponent<NativeGuestView>(); if (!rig) return false;
            h.Mouth = rig.Mouth; h.Body = guest.rotation; h.Turn = guest.rotation * Quaternion.Euler(14, 0, 8); h.Grip = holds ? rig.FestiveGrip() : rig.GripAt;
            var up = rig.BodyUp; h.Scale = Mathf.Clamp(rig.VisualScale, .3f, 2); h.Neck = rig.Head - up * (.222f * h.Scale); h.Face = Quaternion.AngleAxis(Mathf.Clamp(rig.LookPitch * .8f, -70, 55), guest.right) * guest.rotation; h.Lips = rig.Head - up * (.115f * h.Scale) + h.Face * Vector3.forward * (.285f * h.Scale);
            h.Far = cam ? (cam.transform.position - h.Grip).magnitude : 0; return true;
        }
        /// For a bite or a handing over: where the thing of this guest is right now.
        internal bool ThingAt(int actor, int kind, out Vector3 at, out Quaternion turn)
        {
            foreach (var s in views.Values) if (s.Actor == actor && s.One.Kind == kind) { at = s.Grip; turn = s.Turn; return true; }
            at = default; turn = Quaternion.identity; return false;
        }
        /// The thing in this guest's hand, as drawn (null: none).
        internal static Transform InHand(int actor) { if (me) foreach (var s in me.views.Values) if (s.Actor == actor && !s.Worn && !s.Left && s.View.Root && s.View.Root.activeInHierarchy) return s.View.Root.transform; return null; }
        /// Where a guest's mouth and hand are, for whoever else wants to know (the fox).
        internal static bool At(int actor, out GoodsHand h) { h = default; return me && me.Pose(actor, out h); }
        /// The kind of thing in my own hand, if any.
        internal static int? InMyHand => Active && Mine.Hand is { } s ? s.Kind : (int?)null;
        /// Where something that is under way (a lantern aloft, a fountain) is now, in the world.
        internal static Vector3? Marvel(long id) => me && me.told.TryGetValue((ulong)id, out var d) && d.View?.Root ? d.View.Root.transform.position : (Vector3?)null;
        internal static void Gape(int actor, float seconds) { var g = NativeCabaretClient.FindGuest(actor); if (g && g.GetComponent<NativeGuestView>() is { } v && v) v.Gape(seconds); }

        // ---- what happens
        readonly Dictionary<ulong, GoodsDid> told = new(); readonly List<ulong> past = new(); JToken eventsFrom, lastingFrom;
        void Events()
        {
            // (What lasts is told in a list of its own, `goods_out`: it is not sent again with every bite.)
            var list = NativeCabaretClient.World?["goods"]; var lasting = NativeCabaretClient.World?["goods_out"];
            if (!ReferenceEquals(list, eventsFrom) || !ReferenceEquals(lasting, lastingFrom))
            {
                bool first = eventsFrom == null; eventsFrom = list; lastingFrom = lasting; var live = new HashSet<ulong>();
                foreach (var part in new[] { list as JArray, lasting as JArray }) if (part != null)
                    foreach (var r in part)
                    {
                        if (r is not JArray a || a.Count < 8) continue; ulong id = (ulong)a[0]; live.Add(id); if (told.ContainsKey(id)) continue;
                        var d = GoodsDid.Read(a); told[id] = d; bool fresh = !first && Since(d.Start) < 1.2f || Since(d.Start) < .3f; Begin(d, fresh);
                    }
                past.Clear(); foreach (ulong id in told.Keys) if (!live.Contains(id)) past.Add(id);
                foreach (ulong id in past) { told[id].View?.Dispose(); told.Remove(id); }
            }
            var eye = Camera.main ? Camera.main.transform.position : Vector3.zero;
            foreach (var d in told.Values) if (d.View != null) { if (d.What == GoodsDid.Fly) Fly(d); else if (d.What == GoodsDid.Out || d.What == GoodsDid.Burst) d.View.Stand(d, eye); }
        }
        void Begin(GoodsDid d, bool fresh)
        {
            var kind = Goods.Of(d.Kind); if (kind == null) return;
            if (d.What == GoodsDid.Cue && fresh && kind.Heard(this, d)) return;
            if (d.What == GoodsDid.Bite || d.What == GoodsDid.Cue)
            {
                if (!fresh) return; Shown best = null;
                foreach (var s in views.Values) if (s.Actor == d.Actor && s.One.Kind == d.Kind && (best == null || s.One.Id > best.One.Id)) best = s;
                best?.View.Did(d); if (d.What == GoodsDid.Bite) { Gape(d.Other, .55f); Bites++; }
                return;
            }
            if (d.What == GoodsDid.Fly)
            {
                if (!fresh) return; d.View = kind.View(this, transform, null); d.View.Stage = this; d.View.Actor = 0;
                var one = kind.Sample; one.Id = d.Id; one.Phase = (int)(d.V & 0xff); one.Uses = (int)(d.V >> 8 & 0xff); if (d.V >> 16 != 0) one.Which = d.V >> 16; d.View.One = one; Sound("goods_throw", d.At, .3f, UnityEngine.Random.Range(.95f, 1.08f)); return;
            }
            kind.World(this, d, fresh);
        }
        /// The same arc the world reckons, turning over.
        void Fly(GoodsDid d)
        {
            float t = Since(d.Start); var g = Physics.gravity.sqrMagnitude > .1f ? Physics.gravity : Vector3.down * 9.81f; var at = d.At + d.Way * t + g * (.5f * t * t);
            var axis = Vector3.Cross(Vector3.up, d.Way.normalized); var h = new GoodsHand { Actor = 0, Grip = at, Turn = Quaternion.AngleAxis(t * 540, axis.sqrMagnitude > .01f ? axis.normalized : Vector3.right), Now = now, Dt = Time.unscaledDeltaTime, Mouth = at, Neck = at, Face = Quaternion.identity, Body = Quaternion.identity };
            var cam = Camera.main; h.Far = cam ? (cam.transform.position - at).magnitude : 0; d.View.Frame(h);
        }

        // ---- sounds: of a crowd the nearest are heard
        readonly Dictionary<string, AudioClip> clips = new(); readonly List<AudioSource> voices = new(); const int Voices = 14;
        internal AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            using var s = typeof(GoodsStage).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav");
            if (s != null) { using var r = new BinaryReader(s); c = EventFoley.ReadPcm(r, name); }
            return clips[name] = c;
        }
        internal static int Sounds, Bites;
        internal AudioSource Sound(string name, Vector3 at, float volume, float pitch = 1)
        {
            var clip = Clip(name); if (!clip) return null; var ear = Camera.main; float far = ear ? (ear.transform.position - at).magnitude : 0; if (far > 14) return null;
            AudioSource free = null; float worst = far;
            foreach (var v in voices) if (!v.isPlaying) { free = v; break; }
            if (!free && voices.Count < Voices) { free = new GameObject("Goods voice").AddMapSound(); free.transform.SetParent(transform, false); free.playOnAwake = false; FestiveItemArt.ConfigureSound(free); voices.Add(free); }
            if (!free) foreach (var v in voices) { float d = ear ? (ear.transform.position - v.transform.position).magnitude : 0; if (d > worst) { worst = d; free = v; } }
            if (!free) return null; Sounds++;
            free.Stop(); free.clip = clip; free.loop = false; free.volume = volume; free.pitch = pitch; free.transform.position = at; free.Play(); return free;
        }

        /// A voice of one's own that goes on until its owner destroys it (its volume begins at nothing).
        internal AudioSource Looped(string name, Vector3 at)
        {
            var clip = Clip(name); if (!clip) return null; var v = new GameObject("Goods loop").AddMapSound(); v.transform.SetParent(transform, false); v.transform.position = at; v.playOnAwake = false; FestiveItemArt.ConfigureSound(v); v.clip = clip; v.loop = true; v.volume = 0; v.Play(); Sounds++; return v;
        }
        /// How far up another guest looks, -1..1.
        internal static float LookUp(int actor) { var g = NativeCabaretClient.FindGuest(actor); return g && g.GetComponent<NativeGuestView>() is { } v && v ? Mathf.Sin(-v.LookPitch * Mathf.Deg2Rad) : 0; }

        void Clear()
        {
            ClearBits();
            foreach (var s in views.Values) s.View.Dispose(); views.Clear(); foreach (var d in told.Values) d.View?.Dispose(); told.Clear(); eventsFrom = lastingFrom = null; BubblesAbout.Clear(); BaubleTree.Clear(); CocktailGlow.Clear(); BarTop.Clear(); BarGlasses.Clear(); BarMix.Clear(); foreach (var v in voices) if (v) v.Stop();
        }
        void OnDestroy()
        {
            Clear(); foreach (var c in clips.Values) if (c) Destroy(c); foreach (var t in pictures.Values) if (t) Destroy(t); pictures.Clear(); DropBits(); GoodsArt.Drop(); ShowArt.Forget(); Classic.Forget(); SaluteTime.Clear(); if (me == this) me = null;
        }

        // ---- pictures of the real things, one a frame, for the stall and the host's desk
        static readonly Dictionary<int, Texture2D> pictures = new();
        internal static Texture2D Picture(int kind) => pictures.TryGetValue(kind, out var t) ? t : null;
        void Start() => HallStaging.Run(Pictures(), "goods pictures", HallStaging.Rethrow);
        System.Collections.IEnumerator Pictures()
        {
            // The sheets first, one a frame: nobody waits for them with the first mandarin in the hand.
            foreach (string sheet in new[] { "peel", "flesh", "dough", "fibre", "rooster", "stain" }) { GoodsModels.Sheet(sheet); yield return null; }
            GoodsModels.Sheet("cone", true); yield return null; GoodsModels.Get("mandarin");
            // (What cannot be read costs its own picture, not everybody's.)
            foreach (var warm in new System.Collections.IEnumerator[] { ShowArt.Warm(), SaluteTime.Warm(this) })
                while (true) { bool more = false; try { more = warm.MoveNext(); } catch (Exception e) { Debug.LogError("[Starlight Cabaret] Goods, the show's shapes: " + e.Message); } if (!more) break; yield return null; }
            // (And what bears the year has it on by then: TheYear.cs.)
            float till = Time.unscaledTime + 20; while ((FestiveShop.Art == null || TheYear.Undressed) && Time.unscaledTime < till) yield return null;
            foreach (var kind in Goods.All) { yield return null; if (!pictures.ContainsKey(kind.Kind)) try { pictures[kind.Kind] = Photograph(kind, 256); TheYear.Taken(kind.Kind); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] picture of " + kind.Kind + ": " + e.Message); } }
        }
        /// Another year: its picture is taken anew, onto the same sheet (whoever shows it need not know).
        internal System.Collections.IEnumerator Again(int kind)
        {
            if (!pictures.TryGetValue(kind, out var old) || !old) yield break; TheYear.Taken(kind); Texture2D t = null; var taking = Photographing(Goods.Of(kind), old.width, true, made => t = made); while (taking.MoveNext()) yield return null; if (!t) yield break; yield return null;
            if (old) { old.SetPixels32(t.GetPixels32()); old.Apply(true); } Destroy(t);
        }
        internal Texture2D Photograph(GoodsKind kind, int size) { Texture2D t = null; var taking = Photographing(kind, size, false, made => t = made); while (taking.MoveNext()) { } return t; }
        /// slowly: in small steps: set up, held still, looked at, then each time it is taken. Between them the studio is dark and the world has its own sun.
        System.Collections.IEnumerator Photographing(GoodsKind kind, int size, bool slowly, Action<Texture2D> take)
        {
            var studio = new GameObject("Goods studio"); studio.transform.position = Vector3.down * 420; const int Layer = 30; GoodsView view = null; RenderTexture rt = null; var active = RenderTexture.active; var sun = RenderSettings.sun; Light key = null;
            void Dark() { RenderSettings.sun = sun; RenderTexture.active = active; studio.SetActive(false); }
            bool Lit() { if (!studio) return false; /* (the hall was left) */ studio.SetActive(true); sun = RenderSettings.sun; active = RenderTexture.active; RenderSettings.sun = key; return true; }
            try
            {
                // (An eye of its own: the thing hangs on the studio, and would move along with it.)
                var cam = new GameObject("Eye").AddComponent<Camera>(); cam.transform.SetParent(studio.transform, false); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.orthographic = true; cam.nearClipPlane = .01f; cam.farClipPlane = 4; cam.cullingMask = 1 << Layer; cam.allowHDR = false;
                var lamps = new List<Light>(); Light Lamp(Vector3 turn, Color c, float power) { var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(studio.transform, false); l.type = LightType.Directional; l.transform.localRotation = Quaternion.Euler(turn); l.color = c; l.intensity = power; l.cullingMask = 1 << Layer; l.renderMode = LightRenderMode.ForcePixel; lamps.Add(l); return l; }
                key = RenderSettings.sun = Lamp(new Vector3(34, 24, 0), new Color(1, .95f, .88f), 1.35f); Lamp(new Vector3(-14, -52, 0), new Color(.82f, .9f, 1), .5f); Lamp(new Vector3(10, 170, 0), new Color(1, .8f, .55f), .7f);
                view = kind.View(this, studio.transform, kind.Sample); view.Stage = this; view.Actor = -1; view.One = kind.Sample;
                for (int round = 0; round < 40; round++) { if (slowly && round % 10 == 0) { Dark(); yield return null; if (!Lit()) yield break; } view.Frame(new GoodsHand { Actor = -1, Dt = .02f, Grip = studio.transform.position + Vector3.forward * 1.5f, Turn = kind.Portrait, Mouth = studio.transform.position, Neck = studio.transform.position + Vector3.forward * 1.5f, Face = Quaternion.identity, Body = kind.Portrait, Now = now }); }
                if (slowly) { Dark(); yield return null; if (!Lit()) yield break; }
                var ambient = new SphericalHarmonicsL2(); ambient.AddAmbientLight(new Color(.34f, .34f, .34f)); Bounds all = default; bool any = false;
                foreach (var r in view.Root.GetComponentsInChildren<Renderer>())
                {
                    r.gameObject.layer = Layer; if (r is ParticleSystemRenderer) { r.enabled = false; continue; } if (!r.enabled) continue; // (what is not drawn does not count for the frame: the wand's bubble that is not blown yet is two metres wide)
                    r.lightProbeUsage = LightProbeUsage.CustomProvided; var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block); block.CopySHCoefficientArraysFrom(new[] { ambient }); r.SetPropertyBlock(block);
                    if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; }
                }
                cam.transform.position = new Vector3(all.center.x, all.center.y, studio.transform.position.z); cam.orthographicSize = Mathf.Max(all.extents.x, all.extents.y) * 1.1f;
                rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4); cam.targetTexture = rt; var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Goods " + kind.Kind, wrapMode = TextureWrapMode.Clamp };
                // The picture has no eye that gets used to the light: whatever comes out burnt is taken again with the lamps turned down.
                for (int again = 0; ; again++)
                {
                    if (slowly) { Dark(); yield return null; if (!Lit()) yield break; }
                    cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); int solid = 0, burnt = 0;
                    foreach (var c in tex.GetPixels32()) if (c.a > 200) { solid++; if ((c.r > 249 ? 1 : 0) + (c.g > 249 ? 1 : 0) + (c.b > 249 ? 1 : 0) >= 2) burnt++; }
                    if (again == 5 || burnt <= solid * .03f) break; foreach (var l in lamps) l.intensity *= .74f;
                    foreach (var r in view.Root.GetComponentsInChildren<Renderer>()) { if (r is ParticleSystemRenderer) continue; var dim = new SphericalHarmonicsL2(); dim.AddAmbientLight(Color.white * (.34f * Mathf.Pow(.80f, again + 1))); var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block); block.CopySHCoefficientArraysFrom(new[] { dim }); r.SetPropertyBlock(block); }
                }
                tex.Apply(true); cam.targetTexture = null; take(tex);
            }
            finally { RenderSettings.sun = sun; RenderTexture.active = active; if (rt) RenderTexture.ReleaseTemporary(rt); view?.Dispose(); DestroyImmediate(studio); }
        }
    }
}
