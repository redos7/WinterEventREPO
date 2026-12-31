using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The four goods that are a show (Server/src/goods_show.rs): what the keys say, and where what they look like (SkyLanternLook,
    // FountainLook, GlassesLook, PostcardLook) stands in the hall. The world says who, where and since when; the rest follows
    // from its clock, so everybody sees the same flame and the same spark.
    internal static class ShowTime
    {
        /// The room's seconds, small enough for a float to tell a hundredth.
        internal static float Clock(GoodsStage stage) => (float)(stage.Now % 3600);
        /// Real lamps are few: of all these pieces the nearest and strongest burn one, the others keep the light painted for them.
        const int Most = 4;
        sealed class Lamp { internal Light Light; internal float Share, Worth; internal int Seen; }
        static readonly List<Lamp> lamps = new();
        internal static int Burning;
        internal static void Ask(Light light, float far)
        {
            if (!light) return; Lamp l = null; foreach (var one in lamps) if (one.Light == light) { l = one; break; } if (l == null) lamps.Add(l = new Lamp { Light = light });
            l.Seen = Time.frameCount; l.Worth = light.enabled ? light.intensity * light.range / (4 + far * far) * (l.Share > 0 ? 1.15f : 1) : 0;
        }
        internal static void Settle(float dt)
        {
            lamps.RemoveAll(l => !l.Light || l.Seen != Time.frameCount); if (lamps.Count > 1) lamps.Sort((a, b) => b.Worth.CompareTo(a.Worth)); Burning = 0;
            for (int i = 0; i < lamps.Count; i++) { var l = lamps[i]; l.Share = Mathf.MoveTowards(l.Share, i < Most && l.Worth > .004f ? 1 : 0, dt * 2.5f); l.Light.intensity *= l.Share; l.Light.enabled = l.Share > .01f && l.Light.intensity > .004f; if (l.Light.enabled) Burning++; }
        }
        /// A sound that lasts, of the thing's own; heard to `reach` metres, let go beyond.
        internal static AudioSource Loop(GoodsStage stage, ref AudioSource voice, Transform at, string clip, float volume, float reach, float far, float pitch = 1)
        {
            if (volume <= .002f || far > reach) { if (voice && voice.isPlaying) voice.Stop(); return voice; }
            if (!voice) { voice = new GameObject("Its voice").AddMapSound(); voice.transform.SetParent(at, false); voice.playOnAwake = false; FestiveItemArt.ConfigureSound(voice); voice.maxDistance = reach; voice.loop = true; }
            if (!voice.isPlaying) { voice.clip = stage.Clip(clip); if (!voice.clip) return voice; voice.timeSamples = Random.Range(0, voice.clip.samples); voice.Play(); }
            voice.volume = volume; voice.pitch = pitch; return voice;
        }
        internal static Vector3 Wind => Grounds.Wind.World;
        /// Seconds since twelve struck: the evening's own midnight, or New Year as the room has it (never a guest's own clock), whichever was the
        /// last. Less than nothing: neither.
        internal static float Midnight(GoodsStage stage)
        {
            float year = NewYearNight.Ago; ulong struck = (ulong?)NativeCabaretClient.Quest?["struck"] ?? 0; float ago = struck > 0 ? stage.Since(struck) : 99;
            return ago < 75 && (year < 0 || ago < year) ? ago : year;
        }
        /// Seconds since the evening's own midnight, if the tree plays its finale for it (NewYearNight.Strike: not beside the real one).
        internal static float Struck(GoodsStage stage) { ulong struck = NewYearNight.Strike; if (struck == 0) return -1; float ago = stage.Since(struck); return ago < 75 ? ago : -1; }
        /// Whether a moment has just gone by, and not long ago (nobody who comes in hears what is over).
        internal static bool Passed(float before, float now, float moment) => before < moment && now >= moment && now - moment < .6f;
    }

    internal sealed class LanternKind : GoodsKind
    {
        internal const float Pulls = 6; // LANTERN_PULLS
        internal LanternKind() : base(Goods.Lantern, L.T("Небесный фонарик")) { }
        internal override string Line => L.T("загадать желание и отпустить в небо");
        internal override string Tap(GoodsOne s) => s.Phase == 0 ? L.T("Зажечь фонарик") : GoodsStage.Instance.Since(s.Since) >= Pulls ? L.T("Отпустить с желанием") : null;
        internal override string Note(GoodsOne s) => s.Phase == 1 ? L.T("Загадайте желание…") : null;
        internal override string Offer(GoodsOne s) => s.Phase == 0 ? L.T("Отдать фонарик") : null;
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new LanternGoods(parent);
        internal override Quaternion Portrait => Quaternion.Euler(-6, 24, 4);
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Out) d.View = new LanternAloft(stage, d, fresh); }
    }
    internal sealed class LanternGoods : GoodsView
    {
        /// Where each guest's lantern was drawn last: it leaves from there.
        internal static readonly Dictionary<int, (Vector3 at, int frame)> Last = new();
        SkyLanternLook look; AudioSource warm; float before; internal LanternGoods(Transform parent) { Root = new GameObject("Goods lantern"); Root.transform.SetParent(parent, false); }
        internal override void Frame(in GoodsHand h)
        {
            look ??= new SkyLanternLook(Root.transform, (int)(One.Id & 0xffff), true); float clock = ShowTime.Clock(Stage);
            if (h.Actor < 0) { look.Hold(4, 30, h.Grip, h.Turn, 1); look.Still(); return; }
            float held = One.Phase == 1 ? Stage.Since(One.Since) : 0, up = ShowArt.Ease(held / .7f);
            var hoop = h.Neck + h.Body * new Vector3(0, -.58f, .50f); look.Hold(clock, held, Vector3.Lerp(h.Grip - h.Turn * Vector3.up * .02f, hoop, up), Quaternion.Slerp(h.Turn * Quaternion.Euler(-34, 0, 0), h.Body, up), h.Far); ShowTime.Ask(look.Lamp, h.Far);
            Last[h.Actor] = (look.Root.transform.position, Time.frameCount);
            if (ShowTime.Passed(before, held, .02f)) Stage.Sound("show_open", hoop, .45f, Random.Range(.96f, 1.05f)); if (ShowTime.Passed(before, held, SkyLanternLook.Lit)) Stage.Sound("fire_light", hoop, .34f, 1.12f); before = held;
            ShowTime.Loop(Stage, ref warm, look.Root.transform, "show_warm", .30f * ShowArt.Span(SkyLanternLook.Lit, 4, held), 7, h.Far);
        }
        internal override void Dispose() { look?.Drop(); base.Dispose(); }
    }
    internal sealed class LanternAloft : GoodsView
    {
        readonly SkyLanternLook look; readonly float full; readonly Vector3 from, wind; Vector3 slip; AudioSource warm;
        internal static int Aloft;
        internal LanternAloft(GoodsStage stage, GoodsDid d, bool fresh)
        {
            Stage = stage; Actor = d.Actor; Root = new GameObject("Lantern aloft"); Root.transform.SetParent(stage.transform, false); look = new SkyLanternLook(Root.transform, (int)(d.V >> 16), true); full = SkyLanternLook.Filled((d.V & 0xffff) / NativeCabaretClient.TickHz); from = d.At; Aloft++;
            if (fresh && LanternGoods.Last.TryGetValue(d.Actor, out var last) && Time.frameCount - last.frame < 30 && (last.at - from).magnitude < 2) slip = last.at - from;
            // The estate's wind, turned aside if a roof, a tree or a wall stands in its way before it is over them: the same for everybody, for these stand still.
            wind = d.Way; for (int k = 0; k < 8; k++) { var w = Quaternion.Euler(0, (k + 1) / 2 * 45 * (k % 2 == 0 ? -1 : 1), 0) * d.Way; if (!Clear(w)) continue; wind = w; break; }
            if (fresh) stage.Sound("show_go", from, .55f);
        }
        bool Clear(Vector3 w)
        {
            var at = SkyLanternLook.Way(0, look.Seed, from, w, out _); for (float age = 1; age <= 26; age += age < 8 ? .5f : 1.5f) { var to = SkyLanternLook.Way(age, look.Seed, from, w, out _); var step = to - at; if (step.y > .02f && Physics.SphereCast(at + Vector3.up * .3f, .3f, step.normalized, out var hit, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.rigidbody) return false; at = to; } return true;
        }
        internal override void Frame(in GoodsHand h) { }
        internal override void Stand(GoodsDid d, Vector3 eye)
        {
            float age = Stage.Since(d.Start), far = (look.Root.transform.position - eye).magnitude; look.Fly(ShowTime.Clock(Stage), age, full, from + slip * (1 - ShowArt.Span(0, 1.4f, age)), wind, far); ShowTime.Ask(look.Lamp, far);
            ShowTime.Loop(Stage, ref warm, look.Root.transform, "show_warm", .26f * (1 - ShowArt.Span(4, 9, age)), 9, far);
        }
        internal override void Dispose() { Aloft--; look.Drop(); base.Dispose(); }
    }

    internal sealed class FountainKind : GoodsKind
    {
        internal FountainKind() : base(Goods.Fountain, L.T("Золотой фонтан")) { }
        internal override string Line => L.T("поставить в снег и поджечь");
        internal override string Tap(GoodsOne s) => L.T("Поставить и поджечь");
        internal override string Hold(GoodsOne s) => L.T("пока без огня");
        internal override string Offer(GoodsOne s) => L.T("Отдать фонтан");
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new FountainGoods(parent);
        internal override Quaternion Portrait => Quaternion.Euler(-14, 170, 0);
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Out) d.View = new FountainStand(stage, d, fresh); }
        /// One that stands unlit within reach: anybody's match will do.
        internal override string Near(GoodsStage stage) => FountainStand.Unlit(stage) ? L.T("Поджечь фитиль") : null;
        internal override void DoNear() => Goods.Light();
    }
    internal sealed class FountainGoods : GoodsView
    {
        FountainLook look; internal FountainGoods(Transform parent) { Root = new GameObject("Goods fountain"); Root.transform.SetParent(parent, false); }
        internal override void Frame(in GoodsHand h) { look ??= new FountainLook(Root.transform, (int)One.Id, false, true); look.Carry(ShowTime.Clock(Stage), h.Grip - h.Turn * Vector3.up * .13f + (h.Own ? h.Turn * Vector3.forward * .12f : Vector3.zero), h.Actor < 0 ? h.Turn : h.Turn * Quaternion.Euler(0, 180, 0), h.Far); }
        internal override void Dispose() { look?.Drop(); base.Dispose(); }
    }
    internal sealed class FountainStand : GoodsView
    {
        static readonly List<FountainStand> all = new(); internal static int Standing => all.Count;
        readonly FountainLook look; readonly GoodsDid d; readonly bool lit; readonly Vector3 slip; readonly float setting; float before = -1; AudioSource rush, hiss; bool thud;
        const float Down = .55f;
        internal FountainStand(GoodsStage stage, GoodsDid d, bool fresh)
        {
            Stage = stage; Actor = d.Actor; this.d = d; lit = (d.V & 1) != 0; Root = new GameObject("Fountain"); Root.transform.SetParent(stage.transform, false); look = new FountainLook(Root.transform, (int)(d.At.x * 37 + d.At.z * 91), true, false);
            Sounding(d.At + Vector3.up * .3f, out _, out float hard); look.Place(d.At, d.Actor * 73 % 360, hard);
            // Out of the hand and down, unless it has been standing here and only its fuse was lit.
            bool stood = false; foreach (var other in all) if (other.d != d && (other.d.At - d.At).sqrMagnitude < .01f) stood = true;
            if (fresh && !stood && stage.Pose(d.Actor, out var h)) { slip = h.Grip + Vector3.down * .11f - d.At; setting = Down; }
            all.Add(this); thud = !fresh || setting == 0; if (fresh && lit && setting == 0) stage.Sound("fire_light", d.At + Vector3.up * .25f, .30f, 1.2f);
        }
        static readonly RaycastHit[] hits = new RaycastHit[16];
        /// The ground as the feet know it (CabaretGround): snow lets a spark hop once, wood and stone throw it back.
        static bool Sounding(Vector3 over, out float height, out float hard)
        {
            height = hard = 0; int n = Physics.RaycastNonAlloc(over + Vector3.up * 2.1f, Vector3.down, hits, 5.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); float near = float.MaxValue; Collider on = null;
            for (int i = 0; i < n; i++) { if (hits[i].distance >= near || hits[i].rigidbody || hits[i].collider is CharacterController) continue; near = hits[i].distance; on = hits[i].collider; height = hits[i].point.y; }
            if (!on) return false; var ground = on.GetComponent<CabaretGround>(); hard = ground ? ground.At(new Vector3(over.x, height, over.z)) == Materials.Type.Snow ? 0 : 1 : .8f; return true;
        }
        internal static bool Unlit(GoodsStage stage)
        {
            if (all.Count == 0 || !stage.Pose(CabaretNetwork.Actor, out var h)) return false; var feet = h.Neck + Vector3.down * 1.2f;
            foreach (var f in all) if (!f.lit && (f.d.At - feet).magnitude < 2.1f) return true; return false;
        }
        internal override void Frame(in GoodsHand h) { }
        internal override void Stand(GoodsDid d, Vector3 eye)
        {
            float clock = ShowTime.Clock(Stage), age = Stage.Since(d.Start), far = (d.At - eye).magnitude; look.Feel(Sounding, 40);
            // The match comes when it stands: the fuse makes up for the moment it took to set down.
            float since = !lit ? -1 : age < setting ? -1 : age < FountainLook.Fuse ? Mathf.Lerp(0, FountainLook.Fuse, (age - setting) / (FountainLook.Fuse - setting)) : age;
            float share = all.Count <= 6 ? 1 : Mathf.Max(.25f, 6f / all.Count); look.Draw(clock, since, ShowTime.Wind, far, share);
            if (setting > 0) { float k = Mathf.Clamp01(age / setting), e = 1 - (1 - k) * (1 - k); look.Root.transform.position = d.At + slip * (1 - e) + Vector3.up * (.10f * Mathf.Sin(k * Mathf.PI)); } ShowTime.Ask(look.Lamp, far);
            if (!thud && age >= setting) { thud = true; Stage.Sound(look.Hard > .5f ? "stall-cat-land-wood" : "stall-cat-land-snow", d.At, .40f, .9f); if (lit) Stage.Sound("fire_light", d.At + Vector3.up * .25f, .30f, 1.2f); }
            if (!lit) return; float flow = FountainLook.Flow(since), top = FountainLook.Fuse + FountainLook.Span; var mouth = d.At + Vector3.up * .3f;
            ShowTime.Loop(Stage, ref hiss, look.Root.transform, "fx_petard_fuse_hiss", since >= 0 && since < FountainLook.Fuse ? .34f : 0, 9, far, 1.08f); ShowTime.Loop(Stage, ref rush, look.Root.transform, "show_rain", .62f * Mathf.Sqrt(flow), 24, far, .90f + .18f * flow);
            if (ShowTime.Passed(before, since, FountainLook.Fuse)) Stage.Sound("show_burst", mouth, .70f, Random.Range(.96f, 1.04f)); if (ShowTime.Passed(before, since, FountainLook.Fuse + .77f * FountainLook.Span)) Stage.Sound("fireworks_glitter", mouth + Vector3.up * 1.6f, .34f); if (ShowTime.Passed(before, since, top - 2.2f)) Stage.Sound("show_dies", mouth, .45f); before = since;
        }
        internal override void Dispose() { all.Remove(this); look.Drop(); base.Dispose(); }
    }

    internal sealed class GlassesKind : GoodsKind
    {
        internal GlassesKind() : base(Goods.Glasses, L.T("Очки «2027»")) { }
        internal override string Line => L.T("светятся до конца вечера, а в полночь мигают");
        internal override string Tap(GoodsOne s) => L.T("Надеть очки");
        internal override string Offer(GoodsOne s) => L.T("Отдать очки");
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new GlassesGoods(parent);
        internal override Quaternion Portrait => Quaternion.Euler(3, 190, 0);
    }
    internal sealed class GlassesGoods : GoodsView
    {
        GlassesLook look, twin; Transform twinHead; readonly Transform stage; Transform head; Renderer skull; Renderer[] parts; float before = -1, looked = -9; bool worn;
        internal GlassesGoods(Transform parent) { stage = parent; Root = new GameObject("Goods glasses"); Root.transform.SetParent(parent, false); }
        /// The head they sit on: the guest's, or one's own body as mirrors and pictures show it.
        void FindHead(int actor)
        {
            looked = Time.unscaledTime; Transform rig = null; if (actor == CabaretNetwork.Actor) { var a = PlayerAvatar.instance; if (a && a.playerAvatarVisuals) rig = a.playerAvatarVisuals.transform; } else rig = NativeCabaretClient.FindGuest(actor); head = null; skull = null; if (!rig) return;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) if (t.name == "Cosmetic Parent - Head Top") { head = t; break; } if (head) foreach (var r in rig.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "mesh_head_top") { skull = r; break; }
        }
        internal override void Frame(in GoodsHand h)
        {
            look ??= new GlassesLook(Root.transform, (int)One.Id, true); parts ??= look.Root.GetComponentsInChildren<Renderer>(true); float clock = ShowTime.Clock(Stage); worn = GoodsStage.Has(Actor).Worn.Contains(One); var room = RenderSettings.ambientLight * .5f + new Color(.02f, .02f, .03f);
            if (h.Actor < 0) { look.Carry(3, h.Grip, h.Turn, room, 1); look.Still(); return; }
            if (!worn) { Settle(Root.transform, null); look.Carry(clock, h.Grip + h.Turn * Vector3.up * .02f, h.Turn * Quaternion.Euler(-10, h.Own ? 180 : 0, 0), room, h.Far); ShowTime.Ask(look.Lamp, h.Far); before = -1; return; }
            if (!head && Time.unscaledTime - looked > .5f) FindHead(h.Actor); look.Show(head); if (!head) return; Settle(head, skull);
            float on = Stage.Since(One.Since); float m = ShowTime.Midnight(Stage); look.Draw(clock, on, m, room, h.Far); ShowTime.Ask(look.Lamp, h.Own ? 99 : h.Far); if (h.Own && look.Lamp) look.Lamp.enabled = false; if (h.Own) Twin(clock, on, m, room);
            if (ShowTime.Passed(before, on, GlassesLook.PutOn - .08f)) Stage.Sound("show_on", h.Mouth, .34f); if (ShowTime.Passed(before, on, GlassesLook.PutOn)) Stage.Sound("show_neon", h.Mouth, h.Own ? .22f : .34f);
            // At midnight each digit has a note of its own as its turn comes.
            float was = m - h.Dt; if (m >= 0 && m < 75 && h.Far < 5) { int beat = Mathf.FloorToInt(m * 2); if (beat != Mathf.FloorToInt(was * 2) && beat % 24 < 12) Stage.Sound("show_digit", h.Mouth, .12f, Notes[beat % 4]); } before = on;
        }
        /// In the pictures of the hall one is drawn by a body of its own (OwnBody.cs): that one wears them too, while there is such a picture.
        void Twin(float clock, float on, float midnight, Color room)
        {
            var body = OwnBody.View; if (!body) { if (twin != null) { twin.Drop(); twin = null; twinHead = null; } return; }
            if (!twinHead) { twin?.Drop(); twin = null; foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (t.name == "Cosmetic Parent - Head Top") { twinHead = t; break; } if (!twinHead) return; }
            twin ??= new GlassesLook(twinHead, (int)One.Id, false); twin.Draw(clock, on, midnight, room, 1);
        }
        static readonly float[] Notes = { 1, 1.2599f, 1.4983f, 2 };
        // Drawn exactly as the head is: one's own only in pictures and the shadow. The photo booth turns on whatever is there for its
        // shadow alone, so the light in the tubes has to say that of itself as well (it throws none: its shader has no pass for it).
        void Settle(Transform on, Renderer like)
        {
            if (look.Root.transform.parent != on) look.Root.transform.SetParent(on, false); int layer = like ? like.gameObject.layer : 0; bool shadow = like && like.shadowCastingMode == ShadowCastingMode.ShadowsOnly;
            for (int i = 0; i < parts.Length; i++) { var r = parts[i]; if (r.gameObject.layer != layer) r.gameObject.layer = layer; var mode = shadow ? ShadowCastingMode.ShadowsOnly : i == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off; if (r.shadowCastingMode != mode) r.shadowCastingMode = mode; }
        }
        internal override void Dispose() { look?.Drop(); twin?.Drop(); base.Dispose(); }
    }
}
