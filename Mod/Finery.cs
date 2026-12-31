using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // A thing there is one of (Server/src/finery.rs). Whoever has it finds it among their costumes; for everybody else it is
    // not there until they see it worn. Read from the disk the first time somebody in the room has it.
    internal static class Finery
    {
        internal const int Preset = 44, Cover = 5;
        internal const string Key = "StarlightCabaret.finery";
        static FineryModel model;
        static JObject texts;
        static Texture2D portrait;
        static bool failed;

        internal static bool Known => NativeCabaretClient.Implements("finery");
        static int Told(JObject row) => Known ? (int?)row?["finery"] ?? 0 : 0;
        internal static bool Mine => Told(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)) > 0 && Stands != 1;
        internal static bool Promised => Told(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)) > 0;
        internal static bool On => Told(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)) > 1;
        /// 0 nobody's yet, 1 somebody's and still standing, 2 gone.
        internal static int Stands => CabaretNetwork.Room?.CustomProperties[Key] is int[] a && a.Length > 1 ? a[0] : 0;
        static int BellAt => CabaretNetwork.Room?.CustomProperties[Key] is int[] a && a.Length > 1 ? a[1] : 0;
        /// Seconds since the bell, or a very long time.
        internal static float SinceBell { get { int at = Known ? BellAt : 0; return at == 0 ? 1e6f : Mathf.Abs(unchecked(WinterNight.Clock - at) * .001f); } }

        /// The costume to draw on somebody.
        internal static int Shown(JObject row) => PrisonRobe.On(row) is > 0 and var robe ? robe : Chosen(row);
        /// What they have chosen, whatever is over it now (their picture in the lists).
        internal static int Chosen(JObject row) => Told(row) > 1 && Ready ? Preset : FineryKin.On(row) is > 0 and var kin ? kin : HostSuits.On(row) is > 0 and var suit ? suit : HostSuits.Drawn((int?)row?["costume"] ?? 0);
        internal static string Name => Text("name");
        internal static string Card => Text("card");
        internal static string Role => Text("role");
        internal static string Plate => Text("plate");
        internal static string Hint => Text("take");
        static string Text(string key) => Ready ? (string)texts?[key]?[L.Code == "ru" ? "ru" : "en"] ?? "" : "";
        internal static Texture2D Portrait
        {
            get
            {
                if (portrait) return portrait;
                portrait = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Finery portrait", wrapMode = TextureWrapMode.Clamp };
                var bytes = Bytes("Finery.portrait"); if (bytes != null) ImageConversion.LoadImage(portrait, bytes, true);
                return portrait;
            }
        }

        internal static bool IsPortrait(Texture t) => t && ReferenceEquals(t, portrait);
        static byte[] Bytes(string name)
        {
            using var s = typeof(Finery).Assembly.GetManifestResourceStream(name);
            if (s == null) return null;
            using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
        }
        internal static bool Ready
        {
            get
            {
                if (model != null) return true;
                if (failed) return false;
                try
                {
                    var none = (Shader)null;
                    Shader S(string n) { var s = FestiveShaders.Find("StarlightCabaret/" + n, none); return s ? s : throw new InvalidDataException("surface " + n); }
                    using var suit = typeof(Finery).Assembly.GetManifestResourceStream("Finery.suit");
                    model = new FineryModel(suit, Bytes("Finery.art"), S("Finery"), S("FineryGlow"));
                    texts = JObject.Parse(model.Words);
                    return true;
                }
                catch (Exception e) { failed = true; model = null; Debug.LogWarning("[Starlight Cabaret] finery: " + e.Message); return false; }
            }
        }

        internal static GameObject[] Attach(Func<string, Transform> mountFor, Transform body, bool own, bool still = false)
        {
            var near = new List<Renderer>(); var far = new List<Renderer>();
            var roots = model.Attach(mountFor, LayerMask.NameToLayer("PlayerVisuals"), near, far);
            foreach (var root in roots)
                if (root.transform.parent.name == "Cosmetic Parent - Body Top")
                    root.AddComponent<FineryDrive>().Configure(model, body, near, far, own, still);
            return roots;
        }
        internal static FineryModel Model => Ready ? model : null;

        // ---- asked of the world
        static float asked; static string hello;
        internal static void BeginVisit() => hello = null;
        internal static void Wear(bool on)
        {
            if (Time.unscaledTime < asked) return;
            asked = Time.unscaledTime + .4f;
            if (on) NativeCabaretClient.Costume(Preset); else NativeCabaretClient.AskProperty(Key, 0);
        }
        internal static void Take() { if (Time.unscaledTime < asked) return; asked = Time.unscaledTime + .6f; NativeCabaretClient.AskProperty(Key, 1); }

        internal static void RequestRestore()
        {
            if (!Known) { hello = null; return; }
            // Once a visit: if it was on when they left, on again. Silence for everybody else.
            var visit = CabaretNetwork.Actor.ToString();
            if (hello != visit && NativeCabaretClient.PlayerRow(CabaretNetwork.Actor) != null) { hello = visit; NativeCabaretClient.AskProperty(Key, 2); }
        }

        /// Several times a second, wherever one is.
        internal static void Tick()
        {
            RequestRestore();
            if (!Known) return;
            int at = BellAt;
            if (at != 0 && at != heard && SinceBell < 5) FineryBell.Strike();
            heard = at;
        }
        static int heard;

        internal static void Dispose()
        {
            model?.Dispose(); model = null; failed = false; hello = null;
            if (portrait) Object.Destroy(portrait);
        }
    }

    /// One low bell for everybody on the estate, made here: a hum, a prime, a flat third, a fifth and their slow beating.
    static class FineryBell
    {
        static AudioClip clip;
        internal static void Strike()
        {
            if (!clip)
            {
                const int rate = 22050; const float length = 11;
                var data = new float[(int)(rate * length)];
                var parts = new[] { (.5f, .55f, 9f), (1f, .50f, 6.5f), (1.003f, .28f, 6f), (1.19f, .34f, 4.6f), (1.5f, .20f, 3.4f), (2f, .30f, 2.8f), (2.52f, .13f, 1.6f), (2.67f, .11f, 1.3f), (3.01f, .10f, 1f), (4.1f, .06f, .6f) };
                float peak = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate, s = 0;
                    foreach (var (ratio, gain, tail) in parts) s += gain * Mathf.Exp(-t * 3.2f / tail) * Mathf.Sin(6.2831853f * 82.4f * ratio * t);
                    s *= Mathf.Clamp01(t * 90) * Mathf.Clamp01((length - t) * .8f); data[i] = s; peak = Mathf.Max(peak, Mathf.Abs(s));
                }
                for (int i = 0; i < data.Length; i++) data[i] *= .8f / peak;
                clip = AudioClip.Create("Low bell", data.Length, 1, rate, false); clip.SetData(data, 0);
            }
            var go = new GameObject("Low bell"); var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.spatialBlend = 0; a.volume = .42f; a.priority = 32; a.Play();
            Object.Destroy(go, 12);
        }
    }

    /// Keeps one suit going: its sand, its cloak, and what it leaves around itself.
    [DefaultExecutionOrder(520)]
    internal sealed class FineryDrive : MonoBehaviour
    {
        const float FarAt = 13, TrailTo = 26, Turning = 4.8f, Hour = 3600;
        static readonly int ClockId = Shader.PropertyToID("_Clock"), FlowId = Shader.PropertyToID("_Flow"), GlassId = Shader.PropertyToID("_Glass"), SwayId = Shader.PropertyToID("_Sway"),
            HemId = Shader.PropertyToID("_Hem"), FloorId = Shader.PropertyToID("_Floor"), TuckId = Shader.PropertyToID("_Tuck"), LiveId = Shader.PropertyToID("_Live"), FillId = Shader.PropertyToID("_Fill");
        List<Renderer> near, far;
        Transform body; FineryModel model;
        MaterialPropertyBlock block;
        bool own, still, sampled, distant, gathered;
        float flow, pace = 1, idle, tuck, lag, lagging, asked, bell, belling, rush;
        Vector3 last, velocity, sway, swing, hem, trailing, ahead;
        FineryTrail trail;
        internal float Live = 1, Fill;

        internal void Configure(FineryModel suit, Transform wearer, List<Renderer> close, List<Renderer> away, bool local, bool standing)
        {
            (model, body, near, far, own, still) = (suit, wearer, close, away, local, standing);
            block = new MaterialPropertyBlock(); flow = Mathf.Repeat(GetInstanceID() * .37f, 60);
            foreach (var r in far) r.enabled = false;
        }
        void OnEnable() => sampled = false;
        void OnDisable() { if (trail) trail.Clear(); }
        void OnDestroy() { if (trail) Destroy(trail.gameObject); }

        /// The moon's age now, 0 new, .5 full.
        internal static float MoonAge => (float)(((DateTime.UtcNow - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays / 29.530588853 % 1 + 1) % 1);
        /// Seconds into the room's own hour: the same for everybody in it.
        static float IntoHour => unchecked((uint)WinterNight.Clock) % 3600000u * .001f;

        static void Spring(ref Vector3 at, ref Vector3 speed, Vector3 to, float stiff, float damp, float dt) { speed += ((to - at) * stiff - speed * damp) * dt; at += speed * dt; }

        void LateUpdate()
        {
            if (model == null || !body) return;
            float dt = Time.unscaledDeltaTime;
            var at = body.position; var step = at - last; last = at; var facing = transform.forward;
            if (!sampled || dt <= 0 || dt > .25f || step.magnitude > Mathf.Max(.8f, 14 * dt)) { sampled = true; velocity = default; ahead = facing; trail?.Break(); dt = Mathf.Clamp(dt, 0, .05f); step = default; }
            else velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(step / dt, 9), 1 - Mathf.Exp(-12 * dt));
            float up = Vector3.Dot(velocity, body.up), along = (velocity - body.up * up).magnitude;
            // The sand rises; while its keeper is off the ground it hangs where it is.
            pace = Mathf.MoveTowards(pace, still ? Live : Mathf.Abs(up) > 1.1f ? 0 : 1, dt * 9); flow += dt * pace;
            float spin = dt > 0 ? Vector3.SignedAngle(ahead, facing, transform.up) * Mathf.Deg2Rad / dt : 0; ahead = facing;
            var here = transform.InverseTransformDirection(velocity);
            // In short steps, or the springs run away when the picture stutters.
            for (float left = still ? 0 : dt; left > 0; left -= .012f)
            {
                float h = Mathf.Min(left, .012f);
                var pull = new Vector3(-here.x * .060f, Mathf.Clamp(-here.y * .03f, -.05f, .10f), -here.z * (here.z > 0 ? .135f : .06f)); pull = Vector3.ClampMagnitude(pull, .44f);
                // Up: it is left behind and fills. Down: it opens like a bell. Then it closes, a little too far, and hangs.
                float open = gathered ? 0 : here.y > .6f ? Mathf.Min((here.y - .6f) * .20f, .52f) : here.y < -.6f ? Mathf.Min((-here.y - .6f) * .26f, .82f) : 0;
                belling += ((open - bell) * (open > bell ? 85 : 62) - belling * (open > bell ? 11 : 7.5f)) * h; bell += belling * h;
                if (here.y > .6f) pull.z -= Mathf.Min(here.y * .05f, .20f);
                Spring(ref sway, ref swing, pull, 70, 9, h); Spring(ref hem, ref trailing, sway * .75f, 42, 6.5f, h);
                lagging += ((Mathf.Clamp(spin * .16f, -.75f, .75f) - lag) * 60 - lagging * 8) * h; lag += lagging * h;
            }
            bell = Mathf.Clamp(bell, -.3f, .92f); rush = Mathf.Lerp(rush, still || gathered ? 0 : Mathf.Clamp01((-here.y - 1.5f) / 5), 1 - Mathf.Exp(-8 * dt));
            sway = Vector3.ClampMagnitude(sway, .50f); hem = Vector3.ClampMagnitude(hem, .36f); lag = Mathf.Clamp(lag, -.9f, .9f);
            if (!still && Time.unscaledTime > asked) { asked = Time.unscaledTime + .2f; gathered = Low(); }
            tuck = Mathf.MoveTowards(tuck, gathered ? 1 : 0, dt * 4);

            // Once an hour the glass is turned over, and light runs down the cloak. Also at the bell.
            float into = IntoHour, turned = 0, run = into / Hour, wave = -1;
            if (!still && Finery.Stands == 2 && Finery.SinceBell < Turning + 2) { into = Finery.SinceBell; }
            // An even turn with a short ease at both ends.
            if (into < Turning) { run = 1; float e = Mathf.Clamp01((into - .15f) / (Turning - .3f)); const float soft = .22f; turned = Mathf.PI * (e < soft ? e * e / (2 * soft) : e > 1 - soft ? 1 - soft - (1 - e) * (1 - e) / (2 * soft) : e - soft * .5f) / (1 - soft); }
            if (into > .9f && into < 4.3f) wave = (into - .9f) / 3.4f;

            var eye = Camera.main;
            float away = eye ? Vector3.Distance(eye.transform.position, transform.position) : 0;
            bool now = !own && !still && away > FarAt + (distant ? -1 : 1);
            if (now != distant) { distant = now; foreach (var r in near) if (r) r.enabled = !now; foreach (var r in far) if (r) r.enabled = now; }

            var ground = new Vector4(0, 1, 0, 9);
            if (!still && !gathered) { var n = transform.InverseTransformDirection(body.up); ground = n; ground.w = -Vector3.Dot(n, transform.InverseTransformPoint(at)); }
            block.Clear();
            block.SetFloat(ClockId, Time.unscaledTime % 3600); block.SetFloat(FlowId, flow % 3600); block.SetFloat(LiveId, Live); block.SetFloat(FillId, Fill);
            block.SetVector(GlassId, new Vector4(turned, run, wave, MoonAge));
            block.SetVector(SwayId, new Vector4(sway.x, sway.y, sway.z, lag)); block.SetVector(HemId, new Vector4(hem.x, hem.y * .5f, hem.z, still ? .006f : .014f + .007f * Mathf.Min(along, 4)));
            block.SetVector(FloorId, ground); block.SetVector(TuckId, new Vector4(tuck * tuck * (3 - 2 * tuck), bell, .022f * rush, 0));
            foreach (var r in distant ? far : near) if (r) r.SetPropertyBlock(block);

            if (still) return;
            bool stands = Vector3.Dot(transform.up, body.up) > .72f && !gathered;
            idle = along < .18f && Mathf.Abs(up) < .3f && stands ? idle + dt : 0;
            // Nothing is left behind while people hide from one another.
            bool shown = away < TrailTo && !PartyGame.Playing && (own || Visible());
            if (shown && !trail) trail = FineryTrail.Make(model, gameObject.layer);
            if (trail) trail.Tick(body, velocity, along, stands && Mathf.Abs(up) < 1.4f, idle, shown, gameObject.layer, eye, dt);
        }
        /// Sitting, riding or fallen: the cloak is gathered in.
        bool Low()
        {
            if (!guest && !looked) { looked = true; guest = GetComponentInParent<NativeGuestView>(); }
            if (guest) return guest.Gathered;
            if (!own || !PlayerAvatar.instance || !PlayerAvatar.instance.playerAvatarVisuals || body != PlayerAvatar.instance.playerAvatarVisuals.transform) return false;
            var row = NativeCabaretClient.PlayerRow(CabaretNetwork.Actor); if (row == null) return false;
            return row["seat"] is JValue seat && seat.Type != JTokenType.Null || (bool?)row["riding"] == true || (bool?)row["tumbling"] == true;
        }
        NativeGuestView guest; bool looked;
        bool Visible() { foreach (var r in distant ? far : near) if (r) return r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy; return false; }
    }

    /// Golden dust where the feet were, for a couple of seconds, and flakes that hang still beside whoever stands still. One small mesh.
    internal sealed class FineryTrail : MonoBehaviour
    {
        const int Marks = 6, Each = 4, Flakes = 10, Slots = Marks * Each + Flakes, Flake = 0, Spot = 1, Grain = 2;
        const float Life = 2.6f;
        struct Mark { internal Vector3 At, Ahead, Side, Up; internal float Born, Seed; }
        readonly Mark[] marks = new Mark[Marks]; int next;
        readonly Vector3[] flakes = new Vector3[Flakes]; readonly float[] fall = new float[Flakes];
        readonly Vector3[] points = new Vector3[Slots * 4]; readonly Color32[] colours = new Color32[Slots * 4]; readonly Vector2[] uv = new Vector2[Slots * 4];
        static readonly RaycastHit[] hits = new RaycastHit[10];
        Mesh mesh; MeshRenderer drawn; float walked, hang; bool left, hung;

        internal static FineryTrail Make(FineryModel model, int layer)
        {
            var go = new GameObject("Finery trail") { layer = layer };
            var t = go.AddComponent<FineryTrail>();
            t.mesh = new Mesh { name = "Finery trail" }; t.mesh.MarkDynamic(); t.mesh.vertices = t.points;
            var index = new int[Slots * 6];
            for (int i = 0; i < Slots; i++) { int v = i * 4, k = i * 6; index[k] = v; index[k + 1] = v + 1; index[k + 2] = v + 2; index[k + 3] = v; index[k + 4] = v + 2; index[k + 5] = v + 3; }
            t.mesh.triangles = index;
            go.AddComponent<MeshFilter>().sharedMesh = t.mesh; t.drawn = go.AddComponent<MeshRenderer>(); t.drawn.sharedMaterial = model.Glow;
            t.drawn.shadowCastingMode = ShadowCastingMode.Off; t.drawn.receiveShadows = false; t.drawn.enabled = false;
            for (int i = 0; i < Marks; i++) t.marks[i].Born = -99;
            return t;
        }
        void OnDestroy() { if (mesh) Destroy(mesh); }
        internal void Break() { walked = 0; }
        /// The wearer is not drawn any more: neither is this, and none of it comes back later.
        internal void Clear()
        {
            walked = hang = 0; hung = false; drawn.enabled = false;
            for (int i = 0; i < Marks; i++) marks[i].Born = -99;
        }

        static float Even(int i, int k) { float x = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.5453f; return x - Mathf.Floor(x); }
        void Sprite(int slot, int sprite, Vector3 at, Vector3 side, Vector3 top, Color32 c)
        {
            int v = slot * 4; const float s = 1 / 3f; float x = sprite * s;
            points[v] = at - side - top; points[v + 1] = at - side + top; points[v + 2] = at + side + top; points[v + 3] = at + side - top;
            uv[v] = new Vector2(x, 0); uv[v + 1] = new Vector2(x, 1); uv[v + 2] = new Vector2(x + s, 1); uv[v + 3] = new Vector2(x + s, 0);
            colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c;
        }
        void Nothing(int slot) { int v = slot * 4; for (int i = 0; i < 4; i++) { points[v + i] = transform.position; colours[v + i] = default; } }

        internal void Tick(Transform body, Vector3 velocity, float along, bool feet, float idle, bool shown, int layer, Camera eye, float dt)
        {
            if (gameObject.layer != layer) gameObject.layer = layer;
            float now = Time.unscaledTime; var up = body.up;
            var lookRight = eye ? eye.transform.right : Vector3.right; var lookUp = eye ? eye.transform.up : Vector3.up;
            if (feet && shown) walked += along * dt; else walked = 0;
            if (walked > .62f)
            {
                walked = 0; left = !left;
                var ahead = Vector3.ProjectOnPlane(velocity, up).normalized; var side = Vector3.Cross(up, ahead);
                var from = body.position + up * .55f + side * (left ? -.13f : .13f);
                int n = Physics.RaycastNonAlloc(from, -up, hits, 1.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); int best = -1;
                for (int i = 0; i < n; i++) if (!hits[i].rigidbody && (best < 0 || hits[i].distance < hits[best].distance)) best = i;
                if (best >= 0 && Vector3.Dot(hits[best].normal, up) > .6f)
                {
                    var plane = hits[best].normal; ahead = Vector3.ProjectOnPlane(ahead, plane).normalized;
                    marks[next] = new Mark { At = hits[best].point + plane * .022f, Ahead = ahead, Side = Vector3.Cross(plane, ahead), Up = plane, Born = now, Seed = UnityEngine.Random.value * 6.28f };
                    next = (next + 1) % Marks;
                }
            }
            bool any = false;
            for (int i = 0; i < Marks; i++)
            {
                ref var m = ref marks[i]; float age = now - m.Born; int slot = i * Each;
                if (age > Life || !shown) { for (int k = 0; k < Each; k++) Nothing(slot + k); continue; }
                any = true; float a = Mathf.Clamp01(age * 8) * Mathf.Pow(1 - age / Life, 1.2f), spread = 1 + .35f * age;
                // A footprint of light, and three grains that go up from it.
                Sprite(slot, Spot, m.At, m.Side * (.155f * spread), m.Ahead * (.25f * spread), new Color(1, .58f, .12f, a));
                for (int k = 1; k < Each; k++)
                {
                    float r = m.Seed + k * 2.1f, size = .072f - .010f * k;
                    var p = m.At + m.Side * (Mathf.Sin(r) * .11f) + m.Ahead * (Mathf.Cos(r * 1.7f) * .13f) + m.Up * (.03f + age * (.09f + .05f * k));
                    Sprite(slot + k, Grain, p, lookRight * size, lookUp * size, new Color(1, .74f, .28f, a));
                }
            }
            // Snow beside them stops in the air, and lets go when they do.
            bool want = shown && idle > Passives.HangsAfter(2.4f);
            if (want && !hung)
            {
                // (The same ones for everybody who looks: by the world's axes, not by a throw of dice.)
                hung = true; var side = Vector3.Cross(up, Mathf.Abs(up.y) > .7f ? Vector3.forward : Vector3.up).normalized; var deep = Vector3.Cross(up, side);
                for (int i = 0; i < Flakes; i++)
                {
                    float a = (i + Even(i, 1) * .7f) * Mathf.PI * 2 / Flakes * 3, r = .72f + .50f * Even(i, 2);
                    flakes[i] = body.position + side * (Mathf.Sin(a) * r) + deep * (Mathf.Cos(a) * r) + up * (.25f + 1.8f * Even(i, 3)); fall[i] = 0;
                }
            }
            hang = Mathf.MoveTowards(hang, want ? 1 : 0, dt / (want ? 1.4f : .8f)); if (hang <= 0) hung = false;
            for (int i = 0; i < Flakes; i++)
            {
                int slot = Marks * Each + i;
                if (hang <= 0 || !hung) { Nothing(slot); continue; }
                any = true; if (!want) { fall[i] += dt * 1.6f; flakes[i] -= up * (fall[i] * dt); }
                float turn = i * 1.7f, glint = .75f + .25f * Mathf.Sin(now * (.5f + i * .06f) + i * 2.1f), size = .040f + .012f * (i % 3);
                float s = Mathf.Sin(turn), c0 = Mathf.Cos(turn); var side = (lookRight * c0 + lookUp * s) * size; var top = (lookUp * c0 - lookRight * s) * size;
                Sprite(slot, Flake, flakes[i], side, top, new Color(.42f, .52f, .66f, hang * glint));
            }
            if (drawn.enabled != any) drawn.enabled = any;
            if (!any) return;
            // The points are in the world's own frame.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh.vertices = points; mesh.uv = uv; mesh.colors32 = colours; mesh.bounds = new Bounds(body.position + up, Vector3.one * 9);
        }
    }

    // Where it waits (HourWorkshop builds the room): the far corner, on a form of dark wood.
    internal sealed class FineryStand
    {
        readonly Transform root; readonly MeshRenderer form; GameObject[] suit; FineryDrive drive; float live;
        readonly List<GameObject> mounts = new(); readonly Vector3 plateAt;
        internal static readonly Vector3 At = new(15.7f, -27, 53);

        internal FineryStand(Transform frame, Vector3 lip)
        {
            root = new GameObject("Stand").transform; root.SetParent(frame, false);
            root.localPosition = lip + At; root.localRotation = Quaternion.Euler(0, -56, 0);
            var model = Finery.Model; var go = new GameObject("Form"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = model.Stand; form = go.AddComponent<MeshRenderer>(); form.sharedMaterial = model.Lit; form.shadowCastingMode = ShadowCastingMode.Off;
            plateAt = new Vector3(0, .57f, .49f);
        }
        void Dress(bool on)
        {
            if (on == (suit != null)) return;
            if (!on) { foreach (var part in suit) if (part) Object.Destroy(part); foreach (var m in mounts) if (m) Object.Destroy(m); suit = null; mounts.Clear(); drive = null; return; }
            suit = Finery.Attach(name =>
            {
                if (!Finery.Model.Rest.TryGetValue(name, out var pose)) return null;
                var t = new GameObject(name).transform; mounts.Add(t.gameObject); t.SetParent(root, false); t.localPosition = pose.At + Vector3.up * .10f; t.localRotation = pose.Turn; return t;
            }, root, false, true);
            foreach (var part in suit) { var d = part.GetComponent<FineryDrive>(); if (d) drive = d; }
        }
        /// Every frame the workshop is drawn; `visible` false once when it is not.
        internal void Draw(bool visible, Vector3 eye)
        {
            bool stands = Finery.Known && Finery.Stands < 2;
            if (visible) Dress(stands);
            form.forceRenderingOff = !visible || !Finery.Known;
            float close = Mathf.InverseLerp(5.5f, 2.2f, Vector3.Distance(eye, At + Vector3.up));
            // It knows whom it is waiting for.
            live = Mathf.MoveTowards(live, Finery.Promised ? .55f + .45f * close : .45f, Time.unscaledDeltaTime / 1.6f);
            if (drive) { drive.Live = live; drive.Fill = .55f + .35f * live; }
            var b = new MaterialPropertyBlock(); b.SetFloat("_Live", 1); b.SetFloat("_Fill", 1.5f); form.SetPropertyBlock(b);
            if (suit != null) foreach (var part in suit) foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !visible;
        }
        internal bool Aim(Transform eye, Vector3 local, float reach, float angle)
        {
            var to = root.TransformPoint(local) - eye.position; return to.sqrMagnitude < reach * reach && Vector3.Angle(eye.forward, to) < angle;
        }
        internal bool Take(Transform eye, bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            if (!Finery.Known || Finery.Stands != 1 || !Finery.Promised || suit == null || !Aim(eye, new Vector3(0, 1.25f, 0), 2.7f, 24)) return false;
            hint = key + "   " + Finery.Hint; if (pressed) Finery.Take(); return true;
        }
        /// For a guest who has another of the four: it waits for somebody else.
        internal bool Waits(Transform eye) => Finery.Known && Finery.Stands < 2 && !Finery.Promised && FineryKin.Owner && Aim(eye, plateAt, 2.3f, 12);
        internal bool Examined(Transform eye) => suit != null && (Aim(eye, plateAt, 2.3f, 12) || Aim(eye, new Vector3(0, 1.25f, 0), 2.6f, 14));
        internal bool Reads(Transform eye) => Finery.Known && Finery.Stands == 2 && (Aim(eye, plateAt, 2.3f, 12));
    }
}
