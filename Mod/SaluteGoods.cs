using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The fireworks a guest buys and lights (Server/src/goods_salute.rs): what the keys say, the thing in the hand, and what
    // stands in the snow, flies and burns. The world says who, where, which way and since when; the rest follows from its clock.
    internal static class SaluteTime
    {
        internal const int Candle = 40, Bloom = 41, Willow = 42, Flake = 43, Bird = 44, Veil = 45, Galaxy = 46, Battery = 47, Volley = 48;
        internal static readonly GoodsKind[] Kinds =
        {
            new CandleKind(), new SaluteKind(Bloom, L.T("Ракета «Хризантема»"), L.T("огромный цветок меняет цвет")), new SaluteKind(Willow, L.T("«Золотая ива»"), L.T("золотые нити до самого снега")), new SaluteKind(Flake, L.T("«Снежинка»"), L.T("ледяной кристалл осыпается снегом")),
            new SaluteKind(Bird, L.T("«Жар-птица»"), L.T("облетит весь двор")), new SaluteKind(Veil, L.T("«Северное сияние»"), L.T("минута сияния над крышами")), new SaluteKind(Galaxy, L.T("«Галактика»"), L.T("взлетает волчком и раскрывается звёздами")), new SaluteKind(Battery, L.T("Батарея «2027»"), L.T("36 залпов и год в небе")),
            new SaluteKind(Volley, L.T("«Залп»"), L.T("восемь огромных шаров разом")),
        };
        /// The host's one switch for everything of the guests' that burns with powder (the world also stops the golden fountains).
        internal static bool Known => NativeCabaretClient.World?["salutes"] != null;
        internal static bool Allowed => (bool?)NativeCabaretClient.World?["salutes"] ?? true;
        internal static void Allow(bool allow) => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "salutes" }, { "allow", allow } } } });

        internal static readonly List<SaluteStand> Standing = new(); internal static int Burning, Balls; static bool surveyed, housed;
        /// The whole sky shares one budget of sparks: ten at once cost little more than four.
        internal static float Share => Mathf.Clamp(5f / Mathf.Max(1, Burning + Balls * .15f), .22f, 1);
        static float strength = 1;
        /// Dies away in a second and a half when the host switches them off.
        internal static float Strength => strength;
        /// Once a frame, after all of them have drawn (GoodsStage).
        internal static void Settle(float dt)
        {
            strength = Mathf.MoveTowards(strength, Allowed ? 1 : 0, dt / 1.5f); if (!SaluteArt.Ready) return; SaluteSky.Step = dt; bool busy = SaluteSky.Pending;
            if (busy && !housed) { housed = true; var o = CabaretPlugin.Origin; SaluteSky.House(o + new Vector3(0, 3.2f, 0), new Vector3(7.35f, 4, 7.45f), .16f); SaluteSky.House(o + new Vector3(0, 2.4f, -10.8f), new Vector3(5, 3.2f, 3.3f), .10f); }
            // Looked at while nobody minds a long frame: some seconds after everything of the estate stands. (With the first light in the sky it was one of a third of a second,
            // and on New Year's night the first light is the star on the great tree.) A spark deep under the ground has the light's own shaders made in the same frame.
            if (!surveyed && (busy || Settled(dt))) { surveyed = true; Survey(); if (!busy) SaluteSky.Shine(CabaretPlugin.Origin + Vector3.down * 60, Color.white, .005f, .1f); }
            SaluteSky.Settle(Camera.main);
        }
        static float settled;
        /// The great tree has grown and what stood on its square has gone to the rim (a world without it: at once); three seconds of that. If it cannot be shown, the first light has to do.
        static bool Settled(float dt) { settled = !GreatTree.Supported || GreatTree.Foot != null ? settled + Mathf.Min(dt, .25f) : 0; return settled > 3; }
        /// The shapes of roofs and firs for the shadows: looked at once from above, without the guests who happen to stand there.
        static void Survey()
        {
            var hidden = new List<Renderer>(); foreach (var g in Object.FindObjectsOfType<NativeGuestView>()) foreach (var r in g.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
            int mask = ~0; foreach (string name in new[] { "Player", "PlayerVisuals", "UI", "PlayerLocal", "PhysGrabObject" }) { int layer = LayerMask.NameToLayer(name); if (layer >= 0) mask &= ~(1 << layer); }
            try { SaluteSky.Survey(CabaretPlugin.Origin + new Vector3(-3.5f, 0, -16), 62, mask); } catch (System.Exception e) { Debug.LogWarning("[Starlight Cabaret] Heights for the fireworks: " + e.Message); } finally { foreach (var r in hidden) if (r) r.forceRenderingOff = false; }
        }
        internal static void Clear() { surveyed = housed = false; settled = 0; Standing.Clear(); Burning = Balls = 0; SaluteBody.Forget(); SaluteArt.Forget(); }
        internal static System.Collections.IEnumerator Warm(GoodsStage stage)
        {
            if (!SaluteArt.Ready) yield break; var bodies = SaluteBody.Warm(); while (bodies.MoveNext()) yield return null; foreach (var _ in SaluteArt.Warm()) yield return null;
            const string from = "CabaretAudio."; foreach (string name in typeof(SaluteTime).Assembly.GetManifestResourceNames()) if (name.StartsWith(from + "salute_")) { stage.Clip(name.Substring(from.Length, name.Length - from.Length - 4)); yield return null; }
        }
    }

    internal class SaluteKind : GoodsKind
    {
        readonly string line; internal SaluteKind(int kind, string name, string line) : base(kind, name) { this.line = line; }
        bool Stands => Kind >= SaluteTime.Galaxy;
        internal override string Line => line;
        internal override string Tap(GoodsOne s) => Stands ? L.T("Поставить и поджечь") : L.T("Воткнуть в снег и поджечь");
        internal override string Hold(GoodsOne s) => L.T("пока без огня");
        internal override string Offer(GoodsOne s) => L.T("Отдать: ") + Name;
        internal override bool GivesHeld(GoodsOne s) => true;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new SaluteInHand(parent, Kind);
        internal override Quaternion Portrait => Kind >= SaluteTime.Battery ? Quaternion.Euler(-24, 28, 0) : Kind == SaluteTime.Galaxy ? Quaternion.Euler(-38, 16, 0) : Quaternion.Euler(-4, 22, -16);
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Out && SaluteArt.Ready) d.View = new SaluteStand(stage, d, fresh); }
        /// One of them stands unlit within reach: anybody's match will do. (Said by the first of the kinds for all.)
        internal override string Near(GoodsStage stage) => Kind == SaluteTime.Bloom && SaluteStand.Unlit(stage) ? L.T("Поджечь фитиль") : null;
        internal override void DoNear() => Goods.Light();
    }
    internal sealed class CandleKind : SaluteKind
    {
        internal CandleKind() : base(SaluteTime.Candle, L.T("Римская свеча"), L.T("восемь огней — держать и целиться")) { }
        internal override string Tap(GoodsOne s) => s.Phase == 0 ? L.T("Поджечь свечу") : null;
        internal override string Hold(GoodsOne s) => null;
        internal override string Note(GoodsOne s) => s.Phase == 1 ? L.T("Цельтесь в небо") : null;
        internal override string Offer(GoodsOne s) => s.Phase == 0 ? L.T("Отдать свечу") : null;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new CandleInHand(parent);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = BallLook.Balls, Id = 1 };
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Out && SaluteArt.Ready) d.View = new CandleBall(stage, d, fresh); }
    }

    internal sealed class SaluteInHand : GoodsView
    {
        readonly int kind; SaluteBody body; internal SaluteInHand(Transform parent, int kind) { this.kind = kind; Root = new GameObject("Goods firework"); Root.transform.SetParent(parent, false); }
        internal override void Frame(in GoodsHand h)
        {
            if (!SaluteArt.Ready) return; if (body == null) { body = new SaluteBody(Root.transform, kind, false); body.Unlit(); }
            // Its face to whoever holds it.
            var turn = h.Actor < 0 ? h.Turn * Quaternion.Euler(0, 180, 0) : h.Turn * Quaternion.Euler(kind >= SaluteTime.Battery ? 8 : kind == SaluteTime.Galaxy ? 38 : -4, h.Own ? 180 - 16 : 16, 0); if (h.Actor < 0) body.Still(); body.Carry(h.Grip + (h.Own && kind >= SaluteTime.Galaxy ? h.Turn * new Vector3(-.02f, -.02f, .16f) : Vector3.zero), turn, SaluteBody.InHand(kind));
        }
        internal override void Dispose() { body?.Drop(); base.Dispose(); }
    }

    /// Held and aimed. The thump of each ball is felt: the tube kicks back into the hand, one's own view with it.
    internal sealed class CandleInHand : GoodsView
    {
        /// Where each guest's candle has its mouth: the ball leaves from there.
        internal static readonly Dictionary<int, (Vector3 at, int frame)> Mouths = new();
        SaluteBody body; float shot = -9; int had = -1; AudioSource hiss; float lastSince; readonly MaterialPropertyBlock glow = new(); MeshRenderer flame; const float Fuse = 1.5f;
        internal CandleInHand(Transform parent) { Root = new GameObject("Goods candle"); Root.transform.SetParent(parent, false); }
        internal override bool Lingers => Time.unscaledTime - shot < 1.6f;
        internal override void Frame(in GoodsHand h)
        {
            if (!SaluteArt.Ready) return; if (body == null) { body = new SaluteBody(Root.transform, SaluteTime.Candle, true); body.Unlit(); flame = Shell.Card(Root.transform, "Its mouth", 2); }
            float size = SaluteBody.InHand(SaluteTime.Candle); if (h.Actor < 0) { body.Carry(h.Grip, h.Turn * Quaternion.Euler(0, 180, 0), size); body.Still(); flame.gameObject.SetActive(false); return; }
            bool burning = One.Phase == 1; if (had >= 0 && One.Uses < had) { shot = Time.unscaledTime; if (h.Own) try { GameDirector.instance.CameraImpact.Shake(1.1f, .10f); } catch (System.Exception) { } } had = One.Uses;
            // Pointed where its guest looks, never flat (as the world has it); a kick up and back with each ball.
            float ago = Time.unscaledTime - shot, kick = Mathf.Exp(-ago * 11) * (1 - Mathf.Exp(-ago * 90)), since = burning ? Stage.Since(One.Since) : 0, up = burning ? ShowArt.Ease(since / .5f) : 0; Vector3 look = h.Own ? h.Face * Vector3.forward : h.Body * Quaternion.Euler(-Mathf.Asin(Mathf.Clamp(GoodsStage.LookUp(h.Actor), -1, 1)) * Mathf.Rad2Deg, 0, 0) * Vector3.forward;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(look.y, -1, 1)) * Mathf.Rad2Deg, 20, 85), yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg; var aim = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward; var rest = h.Turn * Quaternion.Euler(0, 180 - 14, 0); var turn = Quaternion.Slerp(rest, Quaternion.LookRotation(aim, -(h.Body * Vector3.forward) + Vector3.up * .01f) * Quaternion.Euler(90, 0, 0), up); turn = Quaternion.AngleAxis(-7 * kick, h.Body * Vector3.right) * turn;
            var grip = h.Grip - turn * Vector3.up * (.055f * kick) + (h.Own ? h.Body * new Vector3(-.01f, .015f, .02f) * up : Vector3.zero); body.Carry(grip, turn, size); var mouth = grip + turn * Vector3.up * (.37f * size); Mouths[h.Actor] = (mouth, Time.frameCount);
            if (burning && since < Fuse) body.Burn(Mathf.Clamp01(since / Fuse), ShowTime.Clock(Stage), h.Far); else if (burning || One.Uses < BallLook.Balls) body.Spend(.405f - .006f * (BallLook.Balls - One.Uses), burning ? 1 : Mathf.Exp(-ago), 0); else body.Unlit();
            // Between two balls golden sparks stand in its mouth.
            float fire = burning && since > Fuse ? .55f + .45f * Mathf.PerlinNoise(Time.unscaledTime * 17, Actor) : 0; Shell.Glow(flame, glow, mouth + turn * Vector3.up * .02f, new Color(1.5f, .8f, .3f), 1.5f * fire, .11f, 0, Time.unscaledTime % 60, .3f); if (fire > 0) SaluteSky.Shine(mouth + aim * .15f, new Color(1.5f, .75f, .28f), .9f * fire, .9f);
            ShowTime.Loop(Stage, ref hiss, body.Root.transform, "fx_petard_fuse_hiss", burning ? since < Fuse ? .32f : .20f : 0, 9, h.Far, since < Fuse ? 1.08f : .82f); if (ShowTime.Passed(lastSince, since, .05f)) Stage.Sound("fire_light", mouth, .30f, 1.2f); lastSince = since;
        }
        internal override void Dispose() { body?.Drop(); base.Dispose(); }
    }
    internal sealed class CandleBall : GoodsView
    {
        readonly BallLook look; readonly SaluteSound.Ear ear = new();
        internal CandleBall(GoodsStage stage, GoodsDid d, bool fresh)
        {
            Stage = stage; Actor = d.Actor; Root = new GameObject("Candle ball"); Root.transform.SetParent(stage.transform, false); var from = d.At; if (fresh && CandleInHand.Mouths.TryGetValue(d.Actor, out var m) && Time.frameCount - m.frame < 20 && (m.at - from).magnitude < 1.2f) from = m.at;
            look = new BallLook(Root.transform, from, d.Way, (int)(d.V & 0xff), from.y - 1.3f, (d.V >> 8) / 1000f); SaluteTime.Balls++;
        }
        internal override void Frame(in GoodsHand h) { }
        internal override void Stand(GoodsDid d, Vector3 eye) { float since = Stage.Since(d.Start); look.Draw(since, eye, SaluteTime.Share); SaluteSound.Follow(Stage, look, ear, since, SaluteTime.Strength); }
        internal override void Dispose() { SaluteTime.Balls--; SaluteSound.Leave(ear); look.Drop(); base.Dispose(); }
    }

    /// What was set into the snow: it comes out of the hand and down, its fuse burns, and then it is a firework.
    internal sealed class SaluteStand : GoodsView
    {
        const float Down = .55f; readonly int kind; readonly bool lit; readonly GoodsDid d; readonly SaluteBody body; readonly SaluteLook look; readonly SaluteSound.Ear ear = new(); readonly Vector3 slip; readonly Quaternion from; readonly float setting, yaw; AudioSource hiss; bool thud, busy, gone, scorched; readonly bool hard, fresh;
        internal SaluteStand(GoodsStage stage, GoodsDid d, bool fresh)
        {
            Stage = stage; Actor = d.Actor; this.d = d; kind = d.Kind; lit = (d.V & 1) != 0; yaw = (d.V >> 8 & 0xff) / 256f * 360; Root = new GameObject("Firework"); Root.transform.SetParent(stage.transform, false); hard = Hard(d.At);
            body = new SaluteBody(Root.transform, kind, true, hard); body.Unlit(); bool stood = false; foreach (var other in SaluteTime.Standing) if (other.d != d && (other.d.At - d.At).sqrMagnitude < .01f) stood = true;
            if (fresh && !stood && stage.Pose(d.Actor, out var h)) { slip = h.Grip - d.At; from = h.Turn * Quaternion.Euler(0, 180, 0); setting = Down; } thud = !fresh || setting == 0; if (fresh && lit && setting == 0) stage.Sound("fire_light", d.At + Vector3.up * .3f, .30f, 1.2f); this.fresh = fresh; if (lit) look = SaluteLook.Make(kind, Root.transform, d.At, yaw, (int)(d.At.x * 37 + d.At.z * 91), CabaretPlugin.Origin + new Vector3(0, 0, -12)); SaluteTime.Standing.Add(this);
        }
        static readonly RaycastHit[] hits = new RaycastHit[12];
        /// Whether the feet call it snow: then the stick goes in; on planks and stone a rocket gets a little stand.
        static bool Hard(Vector3 at)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * .8f, Vector3.down, hits, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); float near = float.MaxValue; Collider on = null; for (int i = 0; i < n; i++) if (hits[i].distance < near && !hits[i].rigidbody && hits[i].collider is not CharacterController) { near = hits[i].distance; on = hits[i].collider; }
            var ground = on ? on.GetComponent<CabaretGround>() : null; return ground && ground.At(at) != Materials.Type.Snow;
        }
        internal static bool Unlit(GoodsStage stage)
        {
            if (SaluteTime.Standing.Count == 0 || !stage.Pose(CabaretNetwork.Actor, out var h)) return false; var feet = h.Neck + Vector3.down * 1.2f; foreach (var s in SaluteTime.Standing) if (!s.lit && (s.d.At - feet).magnitude < 2.1f) return true; return false;
        }
        internal override void Frame(in GoodsHand h) { }
        internal override void Stand(GoodsDid d, Vector3 eye)
        {
            float clock = ShowTime.Clock(Stage), age = Stage.Since(d.Start), far = (d.At - eye).magnitude; var standing = Quaternion.Euler(0, yaw, 0);
            float k = setting > 0 ? Mathf.Clamp01(age / setting) : 1, e = 1 - (1 - k) * (1 - k);
            if (k < 1) { body.Carry(Vector3.Lerp(d.At + slip, d.At + standing * Vector3.up * .24f, e) + Vector3.up * (.12f * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(from, standing, e), Mathf.Lerp(SaluteBody.InHand(kind), 1, e)); if (kind >= 46) body.Root.transform.position = Vector3.Lerp(d.At + slip - Vector3.up * .2f, d.At, e) + Vector3.up * (.12f * Mathf.Sin(k * Mathf.PI)); }
            else { body.Root.transform.localScale = Vector3.one; body.Root.transform.SetPositionAndRotation(d.At, standing); }
            if (!thud && k >= 1) { thud = true; Stage.Sound(hard ? "stall-cat-land-wood" : "stall-cat-land-snow", d.At, .42f, kind >= 46 ? .8f : 1.05f); if (lit) Stage.Sound("fire_light", d.At + Vector3.up * .3f, .30f, 1.2f); }
            if (!lit) return; float burn = age < setting ? 0 : Mathf.Clamp01((age - setting + .02f) / (SaluteLook.Fuse - setting)); bool flown = look.Leaves > 0 && age >= look.Leaves;
            ShowTime.Loop(Stage, ref hiss, body.Root.transform, "fx_petard_fuse_hiss", burn > 0 && burn < 1 ? .36f : 0, 10, far, 1.0f + .12f * burn);
            if (burn < 1) body.Burn(burn, clock, far);
            else if (kind == SaluteTime.Galaxy && !flown) { body.Spend(9, 0, 0); body.Turn(GalaxyLook.Turned(age - SaluteLook.Fuse)); body.Kick(Vector3.zero, .5f * Mathf.Sin(age * 31)); }
            else if (flown) { var flight = look.Flight; float up = age - look.Leaves; bool aloft = flight != null && up < flight.Fly.x; body.Shown = aloft; if (aloft) { var tail = flight.Head(up); body.Fly(tail, flight.Head(up + .03f) - flight.Head(Mathf.Max(0, up - .03f)), up); } else if (!gone) { gone = true; body.Spend(9, 0, 0); body.Shown = false; } if (kind == SaluteTime.Galaxy) body.Spend(9, 0, ShowArt.Span(look.Seconds - 3, look.Seconds - .3f, age)); else if (hard) body.Ash(ShowArt.Span(look.Seconds - 3, look.Seconds - .3f, age)); }
            else if (look is VolleyLook crate) { float kick = 0; foreach (float f in crate.Fired) if (age > f && age < f + .7f) kick += Mathf.Exp(-11 * (age - f)) * (1 - Mathf.Exp(-140 * (age - f))); body.Kick(Vector3.down * (.016f * Mathf.Min(1, kick * .4f)), 1.4f * Mathf.Sin(age * 60) * Mathf.Min(1, kick * .4f)); body.Spend(Mathf.Lerp(9, .25f, ShowArt.Span(2.4f, 2.5f, age)), Mathf.Min(1, kick) + .3f * (1 - ShowArt.Span(4, 9, age)), ShowArt.Span(look.Seconds - 3, look.Seconds - .3f, age)); }
            else if (look is BatteryLook box) { float kick = 0; foreach (float f in box.Fired) if (age > f && age < f + .5f) kick += Mathf.Exp(-16 * (age - f)) * (1 - Mathf.Exp(-140 * (age - f))); body.Kick(Vector3.down * (.010f * kick), .9f * Mathf.Sin(age * 70) * kick); body.Spend(Mathf.Lerp(.21f, .150f, ShowArt.Span(3, 40, age)), Mathf.Min(1, .25f + kick) * (1 - ShowArt.Span(42, 47, age)), ShowArt.Span(BatteryLook.Story + 3, BatteryLook.Story + 6, age - SaluteLook.Fuse)); }
            // Whoever sees it leave sees the bowl its fire melts into the snow.
            if (fresh && !scorched && age > SaluteLook.Fuse + .05f) { scorched = true; if (!hard && age < SaluteLook.Fuse + 1) try { SnowPrints.Dent(d.At, kind >= SaluteTime.Battery ? .55f : .34f, SnowPrints.DentKind.Blast); } catch (System.Exception) { } }
            float share = SaluteTime.Share * SaluteTime.Strength; look.Draw(age, eye, Mathf.Max(.02f, share)); SaluteSound.Follow(Stage, look, ear, age, SaluteTime.Strength); bool now = age > SaluteLook.Fuse && age < look.Seconds; if (now != busy) { busy = now; SaluteTime.Burning += now ? 1 : -1; }
        }
        internal override void Dispose() { SaluteTime.Standing.Remove(this); if (busy) SaluteTime.Burning--; SaluteSound.Leave(ear); look?.Drop(); body.Drop(); base.Dispose(); }
    }
}
