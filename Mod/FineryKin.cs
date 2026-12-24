using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The three that came after the first (Finery.cs; the world's side of all four is Server/src/finery.rs). Nobody has more
    // than one of the four. Each is read from the disk the first time somebody in the room has it on, or stands before it.
    internal static class FineryKin
    {
        internal const string Key = "StarlightCabaret.fineries";
        internal const int First = 50, Count = 3;
        sealed class Suit { internal FineryModel Model; internal JObject Words; internal Texture2D Portrait; internal bool Failed; }
        static readonly Suit[] suits = { new(), new(), new() };
        static readonly int[] covers = { 9, 8, 7 };
        /// How far what one looks through may fly from where it rests.
        internal static readonly float[] Loose = { 0, .9f, 2.6f };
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
            foreach (var s in suits) { s.Model?.Dispose(); s.Model = null; s.Failed = false; s.Words = null; if (s.Portrait) Object.Destroy(s.Portrait); }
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
            FloorId = Shader.PropertyToID("_Floor"), TuckId = Shader.PropertyToID("_Tuck"), LiveId = Shader.PropertyToID("_Live"), FillId = Shader.PropertyToID("_Fill"), RibId = Shader.PropertyToID("_Rib");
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
            if (kind == 2) { ribs = new Vector3[2 * Points]; was = new Vector3[2 * Points]; told = new Vector4[2 * Points]; }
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
            if (dt > 0) stir = Mathf.Clamp(stir + ((velocity - was_).magnitude * .16f + Mathf.Abs(spin) * dt * .10f), 0, 1);
            stir = Mathf.MoveTowards(stir, 0, dt / 5); flow += dt * (1 + 3.4f * stir);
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
            block.SetFloat(ClockId, Time.unscaledTime % 3600); block.SetFloat(FlowId, flow % 3600); block.SetFloat(LiveId, Live); block.SetFloat(FillId, Fill);
            block.SetVector(SwayId, new Vector4(sway.x, sway.y, sway.z, lag)); block.SetVector(HemId, new Vector4(hem.x, hem.y * .5f, hem.z, still ? .006f : .013f + .006f * Mathf.Min(along, 4)));
            block.SetVector(FloorId, ground); block.SetVector(TuckId, new Vector4(tuck * tuck * (3 - 2 * tuck), bell, .018f * rush, 0));
            if (kind == 2) { Fly(fresh, dt, up); block.SetVectorArray(RibId, told); }
            foreach (var r in distant ? far : near) if (r) r.SetPropertyBlock(block);
            // The fitting room has framed its picture by now, so the ribbons may have their room.
            if (worn >= 0 && (worn += dt) > 1) { worn = -1; float room = FineryKin.Loose[kind]; if (room > 0) foreach (var list in new[] { near, far }) foreach (var r in list) if (r && r.sharedMaterial == FineryKin.Model(kind)?.Clear) { var b = r.localBounds; b.Expand(room); r.localBounds = b; } }
        }

        // ---- two ribbons: ten points each, held at the shoulders, slowed by the air, drawn back to a loose arc
        const float Link = .122f;
        Vector3[] ribs, was; Vector4[] told; float left_;
        Vector3 Rest(int side, float u)
        {
            float x = side * 2 - 1, t = Time.unscaledTime, breath = Mathf.Sin(t * .9f + side * 2 + u * 3) * .05f * u;
            var p = new Vector3(x * (.355f + .40f * Mathf.Sin(u * 1.75f) + breath), 1.190f - .876f + .07f * Mathf.Sin(u * 4.2f) - .86f * Mathf.Pow(u, 1.7f), -.060f - .34f * u - .05f * Mathf.Sin(t * .7f + u * 5) * u);
            return tuck > 0 ? Vector3.Lerp(p, new Vector3(x * (.355f + .10f * u), .30f - .42f * u, -.08f - .16f * u), tuck) : p;
        }
        void Fly(bool fresh, float dt, float up)
        {
            // In the body's own frame when it stands on show; in the world's when somebody wears it.
            if (still || fresh) for (int i = 0; i < ribs.Length; i++) { ribs[i] = was[i] = still ? Rest(i / Points, i % Points / (Points - 1f)) : transform.TransformPoint(Rest(i / Points, i % Points / (Points - 1f))); }
            if (!still)
            {
                left_ = Mathf.Min(left_ + dt, .1f); const float h = 1 / 60f; var top = body.up; float air = Mathf.Abs(up) > 1 ? 1 : 0;
                for (; left_ >= h; left_ -= h)
                {
                    float t = Time.unscaledTime;
                    for (int s = 0; s < 2; s++)
                    {
                        int o = s * Points; ribs[o] = was[o] = transform.TransformPoint(Rest(s, 0));
                        for (int i = 1; i < Points; i++)
                        {
                            float u = i / (Points - 1f); var p = ribs[o + i]; var v = (p - was[o + i]) * .915f; was[o + i] = p;
                            var wind = transform.right * (Mathf.Sin(t * 1.9f + u * 6 + s * 2.4f) * .9f) + transform.forward * (Mathf.Sin(t * 1.3f + u * 5) * .7f);
                            ribs[o + i] = p + v + (wind * u + top * (air * 9 * u - .5f)) * (h * h) + (transform.TransformPoint(Rest(s, u)) - p) * (.015f - .0095f * u);
                        }
                        for (int pass = 0; pass < 3; pass++) for (int i = 1; i < Points; i++)
                        {
                            var d = ribs[o + i] - ribs[o + i - 1]; float l = d.magnitude; if (l < 1e-4f) continue;
                            var fix = d * ((l - Link) / l); if (i == 1) ribs[o + i] -= fix; else { ribs[o + i] -= fix * .5f; ribs[o + i - 1] += fix * .5f; }
                        }
                        for (int i = 1; i < Points; i++)
                        {
                            // Beside the body, over the ground.
                            var q = transform.InverseTransformPoint(ribs[o + i]); float r = Mathf.Sqrt(q.x * q.x + q.z * q.z), least = .40f + .05f * Mathf.Clamp01(-q.y * 2);
                            if (r < least && r > .01f) { q.x *= least / r; q.z *= least / r; ribs[o + i] = transform.TransformPoint(q); }
                            float low = Vector3.Dot(ribs[o + i] - body.position, top); if (low < .10f) ribs[o + i] += top * (.10f - low);
                        }
                    }
                }
                for (int s = 0; s < 2; s++) { var d = transform.TransformPoint(Rest(s, 0)) - ribs[s * Points]; for (int i = 0; i < Points; i++) { float k = 1 - i / (Points - 1f); ribs[s * Points + i] += d * k; was[s * Points + i] += d * k; } }
            }
            for (int i = 0; i < ribs.Length; i++) told[i] = still ? ribs[i] : transform.InverseTransformPoint(ribs[i]);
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
            };
            readonly Places room; int shown = -1; float live;
            Transform root; MeshRenderer form; GameObject[] suit; KinDrive drive; readonly List<GameObject> mounts = new();
            readonly Note taken = new(), other = new();
            internal KinStand(Places places) => room = places;

            int Here(Vector3 at)
            {
                if (room.town is { Inside: true, Ready: true }) return 0;
                if (room.water is { Inside: true, Ready: true }) return 1;
                return room.road is { Inside: true } && (at - CabaretPlugin.Origin - HallAt).sqrMagnitude < 34 * 34 ? 2 : -1;
            }
            internal void Tick()
            {
                var pc = PlayerController.instance;
                int here = FineryKin.Known && pc && pc.rb ? Here(pc.rb.position) : -1;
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
                if (shown < 0 || !eye || !root || !Aim(eye, new Vector3(0, .57f, .565f), 2.4f, 22)) return null;
                return FineryKin.Stands(shown) == 2 ? taken : FineryKin.Owner && !FineryKin.Promised(shown) ? other : null;
            }
        }
    }
}
