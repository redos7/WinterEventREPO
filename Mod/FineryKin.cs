using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The four that came after the first (Finery.cs; the world's side of all five is Server/src/finery.rs). Nobody has more
    // than one of the five. Each is read from the disk the first time somebody in the room has it on, or stands before it.
    internal static class FineryKin
    {
        internal const string Key = "StarlightCabaret.fineries";
        internal const int First = 50, Count = 4;
        sealed class Suit { internal FineryModel Model; internal JObject Words; internal Texture2D Portrait; internal bool Failed; internal Texture2D Frames; }
        static readonly Suit[] suits = { new(), new(), new(), new() };
        static readonly int[] covers = { 9, 8, 7, 5 };
        /// How far what one looks through may fly from where it rests.
        internal static readonly float[] Loose = { 0, .9f, 3.4f, 0 };
        static bool shaders;

        internal static bool Is(int preset) => preset >= First && preset < First + Count;
        /// Any of the four.
        internal static bool Any(int preset) => preset == Finery.Preset || Is(preset);
        internal static bool Known => NativeCabaretClient.Implements("fineries");
        static int Told(JObject row) => Known ? (int?)row?["fineries"] ?? 0 : 0;
        static int Me => Told(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor));
        internal static int Stands(int kind) => CabaretNetwork.Room?.CustomProperties[Key] is int[] a && a.Length > kind ? a[kind] : 0;
        internal static bool Promised(int kind) => (Me >> kind & 1) != 0;
        internal static bool Mine(int preset) => Is(preset) && Promised(preset - First) && Stands(preset - First) != 1;
        /// Theirs, of whichever kind: the first one counts too.
        internal static bool Owner => (Me & 15) != 0 || Finery.Promised;
        /// The preset somebody has on, or 0.
        internal static int On(JObject row) { int k = (Told(row) >> 4) - 1; return k >= 0 && k < Count && Ready(k) ? First + k : 0; }
        internal static int Worn => On(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor));

        internal static string Text(int kind, string key) => Ready(kind) ? (string)suits[kind].Words?[key]?[L.Code == "ru" ? "ru" : "en"] ?? "" : "";
        internal static string Name(int preset) => preset == Finery.Preset ? Finery.Name : Text(preset - First, "name");
        internal static string Role(int preset) => preset == Finery.Preset ? Finery.Role : Text(preset - First, "role");
        internal static string Card(int preset) => preset == Finery.Preset ? Finery.Card : Text(preset - First, "card");
        internal static Texture2D Portrait(int preset)
        {
            if (preset == Finery.Preset) return Finery.Portrait;
            var suit = suits[preset - First];
            if (suit.Portrait) return suit.Portrait;
            suit.Portrait = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Finery portrait", wrapMode = TextureWrapMode.Clamp };
            using var s = typeof(FineryKin).Assembly.GetManifestResourceStream("FineryKin.portrait" + (preset - First + 1));
            if (s != null) { using var m = new MemoryStream(); s.CopyTo(m); ImageConversion.LoadImage(suit.Portrait, m.ToArray(), true); }
            return suit.Portrait;
        }
        internal static bool IsPortrait(Texture t) { if (!t) return false; if (Finery.IsPortrait(t)) return true; foreach (var s in suits) if (ReferenceEquals(t, s.Portrait)) return true; return false; }

        internal static bool Ready(int kind)
        {
            var suit = suits[kind];
            if (suit.Model != null) return true;
            if (suit.Failed) return false;
            try
            {
                if (!shaders) { shaders = true; FestiveShaders.Late("CabaretShaders.fineryKin"); }
                Shader S(string n) { var s = FestiveShaders.Find("StarlightCabaret/" + n, null); return s ? s : throw new InvalidDataException("surface " + n); }
                using var packed = typeof(FineryKin).Assembly.GetManifestResourceStream("FineryKin.suit" + (kind + 1));
                suit.Model = new FineryModel(packed, null, S("FineryKin"), S("FineryKin"), S("FineryKinClear"));
                // Snow that falls behind the glass is not drawn over it.
                if (kind == 0) suit.Model.Clear.SetFloat("_Solid", 1);
                if (kind == 3)
                {
                    // The pictures that run down the cape.
                    using var s = typeof(FineryKin).Assembly.GetManifestResourceStream("FineryKin.frames"); using var m = new MemoryStream(); s.CopyTo(m);
                    suit.Frames = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Finery frames", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; ImageConversion.LoadImage(suit.Frames, m.ToArray(), true); suit.Model.Lit.SetTexture("_Frames", suit.Frames);
                }
                suit.Words = JObject.Parse(suit.Model.Words);
                return true;
            }
            catch (Exception e) { suit.Failed = true; suit.Model = null; Debug.LogWarning("[Starlight Cabaret] finery: " + e.Message); return false; }
        }
        internal static FineryModel Model(int kind) => Ready(kind) ? suits[kind].Model : null;
        internal static int Cover(int preset) => preset == Finery.Preset ? Finery.Cover : covers[preset - First];
        internal static bool Drawable(int preset) => preset == Finery.Preset ? Finery.Ready : Ready(preset - First);

        internal static GameObject[] Attach(int preset, Func<string, Transform> mountFor, Transform body, bool own, bool still = false)
        {
            if (preset == Finery.Preset) return Finery.Attach(mountFor, body, own, still);
            var near = new List<Renderer>(); var far = new List<Renderer>(); var model = suits[preset - First].Model;
            var roots = model.Attach(mountFor, LayerMask.NameToLayer("PlayerVisuals"), near, far);
            // The glass is worn on the shoulders, and a name belongs over it as over a hat.
            if (preset == First) foreach (var list in new[] { near, far }) foreach (var r in list) if (r.sharedMaterial == model.Clear) r.name = Hat;
            foreach (var root in roots)
                if (root.transform.parent.name == "Cosmetic Parent - Body Top")
                    root.AddComponent<KinDrive>().Configure(preset - First, body, near, far, own, still);
            return roots;
        }
        const string Hat = "Finery hat";
        internal static void Hats(GameObject[] outfit, List<MeshRenderer> hats)
        {
            foreach (var part in outfit) if (part) foreach (var r in part.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == Hat) hats.Add(r);
        }

        // ---- asked of the world
        static float asked; static string hello;
        internal static void BeginVisit() => hello = null;
        internal static void Wear(int preset, bool on)
        {
            if (preset == Finery.Preset) { Finery.Wear(on); return; }
            if (Time.unscaledTime < asked) return;
            asked = Time.unscaledTime + .4f; NativeCabaretClient.AskProperty(Key, 10 * (preset - First + 1) + (on ? 3 : 0));
        }
        internal static void Take(int kind) { if (Time.unscaledTime < asked) return; asked = Time.unscaledTime + .6f; NativeCabaretClient.AskProperty(Key, 10 * (kind + 1) + 1); }
        /// Several times a second. Once a visit: if one was on when they left, on again.
        internal static void Tick()
        {
            if (!Known) { hello = null; return; }
            var visit = CabaretNetwork.Actor.ToString();
            if (hello != visit && NativeCabaretClient.PlayerRow(CabaretNetwork.Actor) != null) { hello = visit; NativeCabaretClient.AskProperty(Key, 2); }
        }
        internal static void Dispose()
        {
            foreach (var s in suits) { s.Model?.Dispose(); s.Model = null; s.Failed = false; s.Words = null; if (s.Portrait) Object.Destroy(s.Portrait); if (s.Frames) Object.Destroy(s.Frames); s.Frames = null; }
            hello = null;
        }
    }

    /// Keeps one of them going: the cloth, the snow in the glass, the two ribbons.
    [DefaultExecutionOrder(520)]
    internal sealed class KinDrive : MonoBehaviour
    {
        const float FarAt = 13;
        const int Points = 10;
        static readonly int ClockId = Shader.PropertyToID("_Clock"), FlowId = Shader.PropertyToID("_Flow"), SwayId = Shader.PropertyToID("_Sway"), HemId = Shader.PropertyToID("_Hem"),
            FloorId = Shader.PropertyToID("_Floor"), TuckId = Shader.PropertyToID("_Tuck"), LiveId = Shader.PropertyToID("_Live"), FillId = Shader.PropertyToID("_Fill"), RibId = Shader.PropertyToID("_Rib"), FanId = Shader.PropertyToID("_Fan");
        List<Renderer> near, far;
        Transform body; int kind;
        MaterialPropertyBlock block;
        bool own, still, sampled, distant, gathered, looked;
        float flow, stir, tuck, lag, lagging, asked, bell, belling, rush, worn;
        Vector3 last, velocity, sway, swing, hem, trailing, ahead;
        NativeGuestView guest;
        internal float Live = 1, Fill;

        internal void Configure(int which, Transform wearer, List<Renderer> close, List<Renderer> away, bool local, bool standing)
        {
            (kind, body, near, far, own, still) = (which, wearer, close, away, local, standing);
            block = new MaterialPropertyBlock(); flow = Mathf.Repeat(GetInstanceID() * .37f, 60);
            if (kind == 2) { told = new Vector4[2 * Points]; fan = new Vector4[2 * Points]; if (!still && !GetComponentInParent<CabaretFittingPreview>()) ribbons = new KinRibbons(); }
            foreach (var r in far) r.enabled = false;
        }
        void OnEnable() => sampled = false;

        static void Spring(ref Vector3 at, ref Vector3 speed, Vector3 to, float stiff, float damp, float dt) { speed += ((to - at) * stiff - speed * damp) * dt; at += speed * dt; }

        void LateUpdate()
        {
            if (!body || block == null) return;
            float dt = Time.unscaledDeltaTime;
            var at = body.position; var step = at - last; last = at; var facing = transform.forward; var was_ = velocity; bool fresh = false;
            if (!sampled || dt <= 0 || dt > .25f || step.magnitude > Mathf.Max(.8f, 14 * dt)) { sampled = fresh = true; velocity = was_ = default; ahead = facing; dt = Mathf.Clamp(dt, 0, .05f); }
            else velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(step / dt, 9), 1 - Mathf.Exp(-12 * dt));
            float up = Vector3.Dot(velocity, body.up), along = (velocity - body.up * up).magnitude;
            float spin = dt > 0 ? Vector3.SignedAngle(ahead, facing, transform.up) * Mathf.Deg2Rad / dt : 0; ahead = facing;
            // A jump, a landing or a quick turn shakes the ball, and it takes a while to settle.
            if (dt > 0) stir = Mathf.Min(stir + ((velocity - was_).magnitude * .16f + Mathf.Abs(spin) * dt * .10f), Mathf.Max(stir, 1));
            stir = Mathf.MoveTowards(stir, 0, dt / 5); flow += dt * (kind == 3 ? 1 + 1.7f * along : 1 + 3.4f * stir); // (the reel: quicker when they run)
            var here = transform.InverseTransformDirection(velocity);
            for (float left = still ? 0 : dt; left > 0; left -= .012f)
            {
                float h = Mathf.Min(left, .012f);
                var pull = new Vector3(-here.x * .055f, Mathf.Clamp(-here.y * .03f, -.05f, .10f), -here.z * (here.z > 0 ? .115f : .05f)); pull = Vector3.ClampMagnitude(pull, .38f);
                // Up: it is left behind and fills. Down: it opens like a bell. Fur and leaves are heavier than the first one's cloth.
                float open = gathered ? 0 : here.y > .6f ? Mathf.Min((here.y - .6f) * .16f, .40f) : here.y < -.6f ? Mathf.Min((-here.y - .6f) * .20f, .62f) : 0;
                belling += ((open - bell) * (open > bell ? 85 : 62) - belling * (open > bell ? 11 : 7.5f)) * h; bell += belling * h;
                if (here.y > .6f) pull.z -= Mathf.Min(here.y * .05f, .20f);
                Spring(ref sway, ref swing, pull, 70, 9, h); Spring(ref hem, ref trailing, sway * .75f, 42, 6.5f, h);
                lagging += ((Mathf.Clamp(spin * .16f, -.7f, .7f) - lag) * 60 - lagging * 8) * h; lag += lagging * h;
            }
            bell = Mathf.Clamp(bell, -.3f, .75f); rush = Mathf.Lerp(rush, still || gathered ? 0 : Mathf.Clamp01((-here.y - 1.5f) / 5), 1 - Mathf.Exp(-8 * dt));
            sway = Vector3.ClampMagnitude(sway, .44f); hem = Vector3.ClampMagnitude(hem, .32f); lag = Mathf.Clamp(lag, -.8f, .8f);
            if (!still && Time.unscaledTime > asked) { asked = Time.unscaledTime + .2f; gathered = Low(); }
            tuck = Mathf.MoveTowards(tuck, gathered ? 1 : 0, dt * 4);

            var eye = Camera.main; float away = eye ? Vector3.Distance(eye.transform.position, transform.position) : 0;
            bool now = !own && !still && away > FarAt + (distant ? -1 : 1);
            if (now != distant) { distant = now; foreach (var r in near) if (r) r.enabled = !now; foreach (var r in far) if (r) r.enabled = now; }

            var ground = new Vector4(0, 1, 0, 9);
            if (!still && !gathered) { var n = transform.InverseTransformDirection(body.up); ground = n; ground.w = -Vector3.Dot(n, transform.InverseTransformPoint(at)); }
            block.Clear();
            block.SetFloat(ClockId, Time.unscaledTime % 3600); block.SetFloat(FlowId, flow % 3600); block.SetFloat(LiveId, kind == 2 && !still && Passives.Glowing > 0 ? Live * (1 + .30f * Passives.Glowing) : Live); block.SetFloat(FillId, Fill);
            block.SetVector(SwayId, new Vector4(sway.x, sway.y, sway.z, lag)); block.SetVector(HemId, new Vector4(hem.x, hem.y * .5f, hem.z, still ? .006f : .013f + .006f * Mathf.Min(along, 4)));
            block.SetVector(FloorId, ground); block.SetVector(TuckId, new Vector4(tuck * tuck * (3 - 2 * tuck), bell, .018f * rush, 0));
            if (kind == 2) { Fly(fresh || unseen, dt, step); block.SetVectorArray(RibId, told); block.SetVectorArray(FanId, fan); }
            foreach (var r in distant ? far : near) if (r) r.SetPropertyBlock(block);
            // The fitting room has framed its picture by now, so the ribbons may have their room.
            if (worn >= 0 && (worn += dt) > 1) { worn = -1; float room = FineryKin.Loose[kind]; if (room > 0) foreach (var list in new[] { near, far }) foreach (var r in list) if (r && r.sharedMaterial == FineryKin.Model(kind)?.Clear) { var b = r.localBounds; b.Expand(room); r.localBounds = b; } }
        }

        /// (2.36, Passives.cs) What a snowball at the glass stirs up: the thickest there is, for a moment.
        internal void Whirl() { stir = 1.9f; }
        /// The film star's rose, in the world; false for the others.
        internal bool Rose(out Vector3 at) { at = transform.TransformPoint(new Vector3(-.196f, 1.075f - .876f, .345f)); return kind == 3; }
        // Off the ground in a jump: from before its top until the feet are down. (Nothing but a jump goes up so fast.)
        float wings; bool leaps; int actor = -1;
        float Wings(float dt)
        {
            float rise = Vector3.Dot(velocity, body.up);
            if (rise > 3.6f && !leaps)
            {
                if (actor < 0) { if (!guest && !looked) Low(); actor = guest ? guest.Actor : own && !GetComponentInParent<CabaretFittingPreview>() ? CabaretNetwork.Actor : 0; }
                leaps = Passives.Of(own ? CabaretNetwork.Actor : actor) >= Passives.Lights; level = 0;
            }
            else if (leaps && rise > -.9f && wings > .35f && fell || gathered) leaps = fell = false;
            // (A slow picture can miss the fall itself. Nobody hangs in the air for a quarter of a second: they stand.)
            level = leaps && Mathf.Abs(rise) < 1.1f ? level + dt : 0; if (level > .25f) leaps = fell = false;
            fell |= leaps && rise < -2; bool out_ = leaps && (rise < 5.2f || wings > 0);
            wings = Mathf.MoveTowards(wings, out_ ? 1 : 0, dt / (out_ ? .16f : .55f)); return wings * wings * (3 - 2 * wings);
        }
        bool fell; float level;

        // ---- two ribbons, ten points each: a loose arc on show, KinRibbons on somebody who wears them
        KinRibbons ribbons; Vector4[] told, fan; bool unseen;
        Vector3 Rest(int side, float u)
        {
            float x = side * 2 - 1, t = Time.unscaledTime, breath = Mathf.Sin(t * .9f + side * 2 + u * 3) * .05f * u;
            var p = new Vector3(x * (.355f + .40f * Mathf.Sin(u * 1.75f) + breath), 1.190f - .876f + .07f * Mathf.Sin(u * 4.2f) - .86f * Mathf.Pow(u, 1.7f), -.060f - .34f * u - .05f * Mathf.Sin(t * .7f + u * 5) * u);
            return p;
        }
        void Fly(bool fresh, float dt, Vector3 step)
        {
            if (ribbons == null) { for (int i = 0; i < told.Length; i++) told[i] = Rest(i / Points, i % Points / (Points - 1f)); return; }
            // Nobody looks (no mirror either): they stay as they were, and go on from there.
            bool seen = false; foreach (var r in distant ? far : near) if (r && r.isVisible) { seen = true; break; }
            if (guest && Time.frameCount - guest.SmallAt < 3) seen = true; unseen = !seen; if (unseen && worn < 0) return;
            // (Somebody small has small ribbons.)
            float size = Mathf.Max(transform.lossyScale.y, .05f); var pose = new KinRibbons.Pose { At = (transform.position - body.position) / size, Right = transform.right, Up = transform.up, Ahead = transform.forward, Sky = LibraryGravity.Frame(body.position) * Vector3.up };
            float free = 1 - .85f * tuck;
            ribbons.Step(fresh, dt, pose, step / size, tuck, sway * free, hem * free, bell, Wings(dt));
            for (int i = 0; i < told.Length; i++)
            {
                told[i] = pose.In(ribbons.P[i]); var b = ribbons.Broad[i];
                fan[i] = new Vector4(Vector3.Dot(b, pose.Right), Vector3.Dot(b, pose.Up), Vector3.Dot(b, pose.Ahead), 1);
            }
        }

        /// Sitting, riding or fallen: the cloth is gathered in.
        bool Low()
        {
            if (!guest && !looked) { looked = true; guest = GetComponentInParent<NativeGuestView>(); }
            if (guest) return guest.Gathered;
            if (!own || !PlayerAvatar.instance || !PlayerAvatar.instance.playerAvatarVisuals || body != PlayerAvatar.instance.playerAvatarVisuals.transform) return false;
            var row = NativeCabaretClient.PlayerRow(CabaretNetwork.Actor); if (row == null) return false;
            return row["seat"] is JValue seat && seat.Type != JTokenType.Null || (bool?)row["riding"] == true || (bool?)row["tumbling"] == true;
        }
    }

    // Where each waits: by the house behind the glass, on the bank before the summer's station, at the far side of the high
    // hall. It is made for whoever is in the place, and gone with them. Somebody who has one of the four already finds it
    // standing there all the same: it stirs for them, and has nothing to give.
    internal sealed partial class Places
    {
        KinStand kin;
        internal static string FineryClue => instance && instance.kin != null
            ? instance.film?.StripClue ?? instance.kin.Clue
            : "";
        internal static bool UseKin(bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.kin != null && instance.kin.Take(pressed, key, out hint);
        }

        sealed class KinStand
        {
            static readonly Vector3 HallAt = new(33.2f, 38, -53.4f);
            /// From the map's middle: on the snow of the yard, on the grass, on the ice.
            static readonly (Vector3 At, Quaternion Turn)[] spots =
            {
                (GlassAt + new Vector3(3.6f, -5.34f, 5.7f), Quaternion.Euler(0, 12, 0)),
                (WaterAt + new Vector3(3.1f, -.36f, 7.35f), Over * Quaternion.Euler(0, -14, 0)),
                (HallAt + new Vector3(5.45f, .02f, -4.65f), Quaternion.Euler(0, -49.5f, 0)),
                (FilmAt + new Vector3(-9.2f, 0, 3.6f), Quaternion.Euler(0, 152, 0)),
            };
            readonly Places room; int shown = -1; float live;
            Transform root; MeshRenderer form; GameObject[] suit; KinDrive drive; readonly List<GameObject> mounts = new();
            readonly Note taken = new(), other = new();
            internal KinStand(Places places) => room = places;

            // The workshop is row zero. The four later stands follow it in costume order.
            static bool Quests => NativeCabaretClient.Implements("finery_quests");
            static int Stand(int place)
            {
                // An absent snapshot is not evidence that the stand was free.
                int slot = place == 0 ? 0 : place - 1;
                return CabaretNetwork.Room?.CustomProperties[place == 0 ? Finery.Key : FineryKin.Key] is int[] a && a.Length > slot ? a[slot] : -1;
            }
            static bool Promised(int place) => place == 0 ? Finery.Promised : FineryKin.Promised(place - 1);
            static bool Duplicate => (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["finery_duplicate"] == true;
            static string InUseHint => NativeCabaretClient.UsesWardrobeProfiles
                ? L.T("Профиль занят • Завершите другую сессию и войдите снова")
                : L.T("Имя занято • Для заданий на костюмы войдите под другим именем");
            static int Progress(int place)
            {
                var marks = NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["finery_progress"] as JArray;
                if (marks == null || place >= marks.Count || marks[place].Type != JTokenType.Integer) return 0;
                return Mathf.Clamp((int)marks[place], 0, place == 0 ? 3 : place is 2 or 3 ? 2 : 1);
            }
            const int Reserved = -1, NextShow = -2, InUse = -3, Won = -4, Credits = -5, Workbench = -6, Wheel = 10;
            static string FilmWait => L.T("Все кадры целы • Дождитесь чёрно-белого сеанса");
            static string FilmCredits => L.T("Все четыре кадра целы • Дождитесь титров");
            int DisplayMark(int place)
            {
                int mark = Progress(place);
                // A lone repairer still has work to do until all four frames are intact.
                if (place == 4 && room.film is { RepairsClosed: true }) return mark == 0 ? NextShow : Credits;
                return mark;
            }

            // A short line on entering or when this guest's work changes. The interaction
            // prompt has first refusal, including during the dive and while reading the tag.
            int visiting = -1, lastMark;
            object visitRoom;
            ulong visitEpoch;
            int visitor;
            float clueAt, timeLeft;
            bool toldLimit; // Once across all five stands for this visit to the cabaret.
            string clue = "";
            internal string Clue
            {
                get
                {
                    float elapsed = Time.unscaledTime - clueAt;
                    if (visiting < 0 || elapsed < 0 || elapsed > 15 || timeLeft <= 0) return "";
                    // Count only time in a free prompt slot. Mention the limit once per visit.
                    timeLeft -= Time.unscaledDeltaTime;
                    if (timeLeft > 0 || toldLimit || lastMark is Won or InUse) return clue;
                    toldLimit = true;
                    timeLeft = 3.5f;
                    return clue = L.T("Пять редких костюмов • Гостю достанется только один");
                }
            }

            void Notice(int place)
            {
                if (place < 0 || !Quests || NativeCabaretClient.PlayerRow(CabaretNetwork.Actor) == null)
                {
                    visiting = -1; clue = ""; return;
                }
                bool same = visiting == place && visitor == CabaretNetwork.Actor && visitEpoch == NativeCabaretClient.Epoch &&
                    ReferenceEquals(visitRoom, CabaretNetwork.Room);
                int state = Stand(place), mark;
                if (state == 0 && !FineryKin.Owner) mark = Duplicate ? InUse : DisplayMark(place);
                // Only an observed free-to-reserved transition for this guest can win.
                // Keep the same timer while it waits on the stand, including when the prompt is busy.
                else if (state == 1 && same && lastMark != InUse && !Duplicate && Promised(place)) mark = Won;
                else { visiting = -1; clue = ""; return; }
                // Give the direction at the wheel itself, before the workshop tag is reachable.
                if (place == 0 && mark >= 0 && mark != 2 && room.workshop is { } workshop)
                {
                    if (workshop.Open && mark < 2) mark = Workbench;
                    else if (!workshop.Open && workshop.WheelLap >= 0) mark = Wheel + workshop.WheelLap;
                }
                if (same && mark == lastMark) return;
                visitRoom = CabaretNetwork.Room; visitor = CabaretNetwork.Actor; visitEpoch = NativeCabaretClient.Epoch;
                clueAt = Time.unscaledTime + (same ? .2f : place == 2 ? 2.6f : 1.3f);
                timeLeft = 4.8f;
                visiting = place; lastMark = mark;
                clue = (place, mark) switch
                {
                    (_, Won) => L.T("Костюм ваш • Заберите со стойки или получите при выходе"),
                    (_, InUse) => InUseHint,
                    (0, Workbench) => L.T("Ворота открыты • Возьмите шестерёнку с верстака в мастерской"),
                    (0, Wheel) => L.T("Три круга против стрелок • На потолок по боковой дорожке"),
                    (0, Wheel + 3) => L.T("Три круга • После 13 ударов откроются ворота на нижней дорожке"),
                    (0, >= Wheel) => L.F("Против стрелок • Кругов {0}/3", mark - Wheel),
                    (0, 0) => L.T("Костюм хранителя • Огонёк на перевёрнутой ёлке и шестерёнка"),
                    (0, 1) => L.T("Огонёк горит • За шестерёнкой пройдите три круга против стрелок"),
                    (0, 2) => L.T("Шестерёнка у вас • Повесьте свой огонёк на перевёрнутую ёлку"),
                    (0, 3) => L.T("Огонёк и шестерёнка на месте • Загляните в мастерскую"),
                    (1, 0) => L.T("Снежный костюм • Сами поверните ключ на башне"),
                    (1, 1) => L.T("Останьтесь в шаре • Часы пробьют через 20 с после поворота"),
                    (2, 0) => L.T("Костюм лета • Зажгите снизу два фонаря, в одиночку по 9 с"),
                    (2, 1) => L.T("Ваши фонари 1/2 • Стойте у другого фонаря, пока не вспыхнет"),
                    (2, 2) => L.T("Ваши фонари 2/2 • Зажгите все семь и останьтесь подо льдом"),
                    (3, 0) => L.T("Сияние • В одиночку 2 с на первой звезде, по 5 с на новых"),
                    (3, 1) => L.T("Ваши линии 1/2 • Перейдите на новую звезду и дождитесь нити"),
                    (3, 2) => L.T("Ваши линии 2/2 • Доведите узор до семи и дождитесь его восхода"),
                    (4, 0) => L.T("Фрак кинозвезды • Ловите шляпу в меловом круге на снижении"),
                    (4, 1) => L.T("Кадр исправлен • Следуйте за кругами, пока все четыре не целы"),
                    (4, NextShow) => FilmWait,
                    (4, Credits) => FilmCredits,
                    _ => ""
                };
            }

            // The reader compares notes by identity. Replace a tag only when its
            // text changes, including while a guest keeps looking at the stand.
            (int place, int mark, bool ru, bool profiles) written;
            Note tag;
            internal Note Tag(int place)
            {
                if (!Quests || FineryKin.Owner) return null;
                int state = Stand(place);
                if (state < 0 || state == 2) return null;
                int mark = state == 1 ? Reserved : Duplicate ? InUse : DisplayMark(place);
                if (tag != null && written == (place, mark, L.Ru, NativeCabaretClient.UsesWardrobeProfiles)) return tag;
                written = (place, mark, L.Ru, NativeCabaretClient.UsesWardrobeProfiles);
                string title = place == 0 ? Finery.Name : FineryKin.Name(FineryKin.First + place - 1);
                if (mark == Reserved) return tag = new Note { Title = title, Text = L.T("Этот костюм уже отложен для другого гостя.") };
                if (mark == InUse) return tag = new Note { Title = title, Text = InUseHint };
                string rule = L.T("В комнате по одному костюму каждого вида. Гостю достанется только один из пяти.");
                if (mark == NextShow) return tag = new Note { Title = title, Text = FilmWait + "\n\n" + rule };
                if (mark == Credits) return tag = new Note { Title = title, Text = FilmCredits + "\n\n" + rule };
                string task = place switch
                {
                    0 => L.T("Оставьте свой огонёк на перевёрнутой ёлке Луны. Пройдите три круга против стрелок. После 13 ударов войдите в мастерскую и возьмите шестерёнку с верстака. Если огонёк зажгли позже, вернитесь сюда."),
                    1 => L.T("Сами поверните ключ на часовой башне. Останьтесь в городке до боя часов. Через 20 секунд они пробьют сами. Друг может ускорить бой, если заведёт шар снаружи."),
                    2 => L.T("За один круг зажгите снизу хотя бы два разных фонаря. В одиночку стойте у каждого по 9 секунд до вспышки. Друг прямо над вами ускорит дело. Зажгите все семь и останьтесь подо льдом до финала."),
                    3 => L.T("Проведите хотя бы две линии в одном узоре. В одиночку стойте 2 секунды на первой звезде и по 5 на каждой новой. Вдвоём встаньте на разные звёзды до появления нити. Доведите узор до семи линий и дождитесь его восхода в верхнем зале."),
                    _ => L.T("Следуйте за меловыми кругами. Ловите шляпу на снижении, постойте по секунде у фонаря и рычага, подойдите к упавшей розе. Исправьте все кадры, хотя бы один лично. Каждый продержится ещё три показа по 40 секунд. Дождитесь титров.")
                };
                string record = place switch
                {
                    0 => L.F("Огонёк {0}/1   •   Шестерёнка {1}/1", mark & 1, mark >> 1),
                    1 => L.F("Поворот ключа {0}/1", mark),
                    2 => L.F("Ваши фонари в этом круге {0}/2", mark),
                    3 => L.F("Ваши линии в этом узоре {0}/2", mark),
                    _ => L.F("Ваш вклад в фильм {0}/1", mark)
                };
                return tag = new Note { Title = title, Text = task + "\n\n" + record + "\n" + rule };
            }

            int Here(Vector3 at)
            {
                if (room.film is { Inside: true, Ready: true }) return 3;
                if (room.town is { Inside: true, Ready: true }) return 0;
                if (room.water is { Inside: true, Ready: true }) return 1;
                return room.road is { Inside: true } && (at - CabaretPlugin.Origin - HallAt).sqrMagnitude < 34 * 34 ? 2 : -1;
            }
            internal void Tick()
            {
                var pc = PlayerController.instance;
                int here = FineryKin.Known && pc && pc.rb ? Here(pc.rb.position) : -1;
                Notice(here >= 0 ? here + 1 : room.inLibrary && Finery.Known && NativeCabaretClient.InLibrary ? 0 : -1);
                if (here >= 0 && !FineryKin.Ready(here)) here = -1;
                if (here != shown) { Clear(); shown = here; if (here >= 0) Build(here); }
                if (here < 0) return;
                Dress(FineryKin.Stands(here) < 2);
                float close = Mathf.InverseLerp(5.5f, 2.2f, Vector3.Distance(pc.rb.position, root.TransformPoint(Vector3.up)));
                // It knows whom it is waiting for; for a guest who has one it only stirs.
                live = Mathf.MoveTowards(live, FineryKin.Promised(here) ? .6f + .4f * close : .45f + .3f * close, Time.unscaledDeltaTime / 1.6f);
                if (drive) { drive.Live = live; drive.Fill = .8f + .5f * live; }
            }
            void Build(int here)
            {
                root = new GameObject("Stand").transform; root.SetParent(room.transform, false);
                root.localPosition = spots[here].At; root.localRotation = spots[here].Turn;
                var go = new GameObject("Form"); go.transform.SetParent(root, false); var model = FineryKin.Model(here);
                go.AddComponent<MeshFilter>().sharedMesh = model.Stand; form = go.AddComponent<MeshRenderer>(); form.sharedMaterial = model.Lit; form.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var b = new MaterialPropertyBlock(); b.SetFloat("_Live", 1); b.SetFloat("_Fill", .9f); form.SetPropertyBlock(b);
                taken.Text = FineryKin.Text(here, "plate"); other.Text = FineryKin.Text(here, "other"); live = .3f;
            }
            void Dress(bool on)
            {
                if (on == (suit != null)) return;
                if (!on) { Strip(); return; }
                var model = FineryKin.Model(shown);
                suit = FineryKin.Attach(FineryKin.First + shown, name =>
                {
                    if (!model.Rest.TryGetValue(name, out var pose)) return null;
                    var t = new GameObject(name).transform; mounts.Add(t.gameObject); t.SetParent(root, false); t.localPosition = pose.At + Vector3.up * .10f; t.localRotation = pose.Turn; return t;
                }, root, false, true);
                foreach (var part in suit) { var d = part.GetComponent<KinDrive>(); if (d) drive = d; }
            }
            void Strip() { if (suit != null) foreach (var part in suit) if (part) Object.Destroy(part); foreach (var m in mounts) if (m) Object.Destroy(m); suit = null; mounts.Clear(); drive = null; }
            internal void Clear() { Strip(); if (root) Object.Destroy(root.gameObject); root = null; shown = -1; }

            bool Aim(Transform eye, Vector3 local, float reach, float angle) { var to = root.TransformPoint(local) - eye.position; return to.sqrMagnitude < reach * reach && Vector3.Angle(eye.forward, to) < angle; }
            internal bool Take(bool pressed, KeyCode key, out string hint)
            {
                hint = ""; var eye = Camera.main;
                if (shown < 0 || suit == null || !eye || FineryKin.Stands(shown) != 1 || !FineryKin.Promised(shown) || !Aim(eye.transform, new Vector3(0, 1.25f, 0), 2.8f, 24)) return false;
                hint = key + "   " + FineryKin.Text(shown, "take"); if (pressed) FineryKin.Take(shown); return true;
            }
            internal Note Looked(Transform eye)
            {
                if (shown < 0 || !eye || !root) return null;
                bool plate = Aim(eye, new Vector3(0, .57f, .565f), 2.4f, 22);
                if (suit != null && (plate || Aim(eye, new Vector3(0, 1.25f, 0), 2.6f, 14)) && Tag(shown + 1) is Note label) return label;
                if (!plate) return null;
                return FineryKin.Stands(shown) == 2 ? taken : FineryKin.Owner && !FineryKin.Promised(shown) ? other : null;
            }
        }
    }
}
