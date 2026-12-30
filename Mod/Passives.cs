using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // A small thing each of the costumes (Finery.cs, FineryKin.cs) does while its owner has it on, and plays nothing just now.
    // The world alone says who (`passive` on a row, Server/src/passives.rs); here it is only drawn, from what everybody sees
    // of that guest, so it is the same for all at the same moment. There is one of each skin, so one of each thing here.
    // Nothing is made before the first of them is needed, and four looks a second at the rows are all it costs without one.
    [DefaultExecutionOrder(15760)] // before the snowfall, which asks whether it is to stand still
    internal sealed partial class Passives : MonoBehaviour
    {
        internal const int Clock = 1, Globe = 2, Summer = 3, Lights = 4, LightsDim = 5;
        static Passives instance;
        internal static bool Known => NativeCabaretClient.Implements("passives");
        internal static int Of(JObject row) => row != null && Known ? (int?)row["passive"] ?? 0 : 0;
        internal static int Of(int actor) => Of(NativeCabaretClient.PlayerRow(actor));
        internal static int Mine => Of(CabaretNetwork.Actor);

        sealed class Owner
        {
            internal int Actor, Kind; internal Transform Body; internal bool Own;
            internal Vector3 At, Up = Vector3.up, Pace; internal float Still, Rise, Level; internal bool Low, Inside, Fresh = true, Leapt, Fell;
        }
        readonly Owner[] owners = new Owner[PlumeSlot + 1];
        float looked; bool any; Material flake, light; Mesh quads; readonly List<Object> made = new();

        void Awake() => instance = this;
        void OnDestroy()
        {
            if (instance == this) { instance = null; Glowing = 0; SilentPicture.SpotCount = 0; }
            thaw?.Dispose(); foreach (var o in made) if (o) Destroy(o); made.Clear();
        }
        T Keep<T>(T o) where T : Object { made.Add(o); return o; }

        // ---- who
        void Look()
        {
            looked = Time.unscaledTime + .25f; any = false;
            for (int k = 1; k < owners.Length; k++) if (owners[k] != null) owners[k].Kind = 0;
            if (Known && NativeCabaretClient.World?["players"] is JArray rows)
                foreach (var one in rows)
                {
                    if (one is not JObject row) continue;
                    bool plume = (int?)row["plume"] == 1 && (bool?)row["role"]?["hidden"] != true;
                    bool reel = HasReel(row);
                    int kind = plume ? Plume : reel ? Reel : (int?)row["passive"] ?? 0;
                    if (kind < 1 || kind > LightsDim && !plume && !reel) continue;
                    int slot = plume ? PlumeSlot : reel ? ReelSlot : Mathf.Min(kind, Lights), actor = (int?)row["actor"] ?? 0;
                    if (owners[slot] is { Kind: > 0 }) continue;
                    bool own = actor == CabaretNetwork.Actor;
                    var body = own ? OwnBody() : NativeCabaretClient.FindGuest(actor); if (!body) continue;
                    var o = owners[slot];
                    if (o == null || o.Actor != actor || o.Body != body) owners[slot] = o = new Owner { Actor = actor, Body = body, Own = own };
                    o.Kind = kind; any = true; o.Inside = (bool?)row["doorway"] == true;
                    o.Low = row["seat"] is JValue seat && seat.Type != JTokenType.Null || (bool?)row["riding"] == true || (bool?)row["tumbling"] == true;
                }
            for (int k = 1; k < owners.Length; k++) if (owners[k] is { Kind: 0 }) owners[k] = null;
        }
        static Transform OwnBody() { var a = PlayerAvatar.instance; return a && a.playerAvatarVisuals ? a.playerAvatarVisuals.transform : null; }

        void LateUpdate()
        {
            if (Time.unscaledTime >= looked) Look();
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (any) for (int k = 1; k < owners.Length; k++) if (owners[k] != null) Follow(owners[k], dt);
            Hang(owners[Clock]); Shower(owners[Globe], dt); Thaw(owners[Summer], dt); Ring(owners[Lights]); Glow(owners[Lights], dt); Project(owners[ReelSlot]); Accompany(owners[ReelSlot], dt);
            Scatter(owners[PlumeSlot]);
        }

        void Follow(Owner o, float dt)
        {
            if (!o.Body) { looked = 0; o.Kind = 0; return; }
            var at = o.Body.position; var step = at - o.At; o.At = at; o.Up = o.Body.up;
            // Put somewhere else: nothing goes along.
            if (o.Fresh || dt <= 0 || step.magnitude > Mathf.Max(.9f, 16 * dt)) { o.Fresh = false; o.Pace = default; o.Still = 0; o.Leapt = o.Fell = false; return; }
            o.Pace = Vector3.Lerp(o.Pace, step / dt, 1 - Mathf.Exp(-24 * dt));
            o.Rise = Vector3.Dot(o.Pace, o.Up); var flat = o.Pace - o.Up * o.Rise;
            o.Still = flat.magnitude < .22f && Mathf.Abs(o.Rise) < .35f ? o.Still + dt : 0;
        }
        /// In one of the places that are not on the estate. (Where they are says so only of whoever has gone in: `doorway`.)
        static bool Away(Owner o) => o.Inside && Places.Elsewhere(o.At);

        /// Whether the sparks of a sparkler somebody has lit fall slowly.
        internal static bool Slowly(int actor) => instance && instance.owners[Clock] is { } o && o.Actor == actor;
        // ---- 1: the snow that falls round them stands still while they do
        const float HangAfter = .9f, HangRound = 2.5f;
        float hung;
        void Hang(Owner o)
        {
            bool want = o != null && o.Still > HangAfter && !o.Low && !o.Inside;
            if (!want && hung <= 0) return;
            hung = Mathf.MoveTowards(hung, want ? 1 : 0, Time.unscaledDeltaTime / (want ? .7f : .35f));
            Snowfall.Still(o != null ? o.At + o.Up * 1.1f : Vector3.zero, HangRound, hung, want);
        }
        /// How soon the ones that are always about them (FineryTrail) do.
        internal static float HangsAfter(float usual) => instance && instance.owners[Clock] != null ? HangAfter : usual;

        // ---- 2: a snowball off the glass
        const float DomeDown = .2f, DomeRadius = .33f, DomeKeeps = .22f, DomeHop = 1.3f, DomeHead = .32f;
        const int Flakes = 150, Inside = 54; const float ShowerLife = 6;
        int chimed = -1; float showered = -99; int showerOf; Renderer ball; AudioClip note; AudioSource rings; MeshRenderer shower; Mesh showerMesh; Vector3[] points; Color32[] tints;
        internal static int Chimes { get; private set; }

        /// The state's own word of them (Snowmen.cs reads the rest of it).
        internal static void Told(JObject snow)
        {
            var self = instance; if (!self) return;
            if (snow?["chimes"] is not JArray list) { if (self.chimed < 0) self.chimed = 0; return; }
            int last = Mathf.Max(self.chimed, 0);
            foreach (var one in list)
            {
                int n = (int?)one["n"] ?? 0; last = Mathf.Max(last, n);
                // (What was before one came is over.)
                if (self.chimed < 0 || n <= self.chimed || one["at"] is not JArray a || a.Count < 3) continue;
                self.Chime((int?)one["actor"] ?? 0, new Vector3((float)a[0], (float)a[1], (float)a[2]));
            }
            // A world begun anew counts from one again.
            self.chimed = last;
        }
        void Chime(int actor, Vector3 at)
        {
            Chimes++;
            if (!note) note = Keep(Glass());
            if (!rings)
            {
                var go = new GameObject("Glass note"); go.transform.SetParent(transform, false);
                rings = go.AddMapSound(); rings.playOnAwake = false; rings.spatialBlend = 1; rings.minDistance = 1.6f; rings.maxDistance = 24; rings.rolloffMode = AudioRolloffMode.Linear; rings.clip = note;
            }
            rings.transform.position = at; rings.volume = .5f; rings.Stop(); rings.Play();
            var body = actor == CabaretNetwork.Actor ? OwnBody() : NativeCabaretClient.FindGuest(actor);
            if (body) foreach (var suit in body.GetComponentsInChildren<KinDrive>()) suit.Whirl();
            ball = null; var glass = FineryKin.Model(0)?.Clear;
            if (body && glass) foreach (var r in body.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial == glass && r.enabled) { ball = r; break; }
            showered = Time.unscaledTime; showerOf = actor;
        }
        /// A clear glass, struck once: high and thin, its two nearly equal tones beating slowly.
        static AudioClip Glass()
        {
            const int rate = 32000; const float length = 2.6f; var data = new float[(int)(rate * length)]; float peak = 0;
            var parts = new[] { (1f, .60f, 1.05f), (1.0026f, .34f, .95f), (2.32f, .20f, .42f), (4.25f, .10f, .20f), (6.63f, .05f, .09f) };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, s = 0;
                foreach (var (ratio, gain, tail) in parts) s += gain * Mathf.Exp(-t * 2.6f / tail) * Mathf.Sin(6.2831853f * 1174.66f * ratio * t);
                data[i] = s * Mathf.Clamp01(t * 700) * Mathf.Clamp01((length - t) * 5); peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < data.Length; i++) data[i] *= .7f / peak;
            var clip = AudioClip.Create("Glass", data.Length, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        static float Hash(int i, int k) { float x = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.5453f; return x - Mathf.Floor(x); }

        /// Light snow round them for a few seconds, wherever they are; it goes where they go.
        void Shower(Owner o, float dt)
        {
            float age = Time.unscaledTime - showered;
            if (age > ShowerLife || o == null || o.Actor != showerOf) { if (shower && shower.enabled) shower.enabled = false; if (o == null) showered = -99; return; }
            var eye = Camera.main; if (!eye) return;
            if (!shower)
            {
                showerMesh = Keep(new Mesh { name = "Passing snow" }); showerMesh.MarkDynamic(); points = new Vector3[Flakes * 4]; tints = new Color32[Flakes * 4]; Quads(showerMesh, points, Flakes);
                var go = new GameObject("Passing snow"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = showerMesh;
                shower = go.AddComponent<MeshRenderer>(); shower.sharedMaterial = Flake(); Plain(shower);
            }
            shower.enabled = true; shower.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Vector3 r = eye.transform.right, u = eye.transform.up, side = Vector3.Cross(o.Up, Mathf.Abs(o.Up.y) > .7f ? Vector3.forward : Vector3.up).normalized, deep = Vector3.Cross(o.Up, side);
            for (int i = 0; i < Flakes; i++)
            {
                // From over the head to the ground, begun one after another.
                int v = i * 4;
                if (i < Inside)
                {
                    // In the ball: thrown up off its floor, round and round, and settling again.
                    float left = 1 - Mathf.Clamp01((age - .9f) / 3.4f), spin = age * Mathf.Lerp(5.5f, 1.2f, Mathf.Clamp01(age / 3.4f)) * (.7f + .6f * Hash(i, 1)); if (!ball || left <= 0 || o.Own) { points[v] = points[v + 1] = points[v + 2] = points[v + 3] = o.At; continue; }
                    var room = ball.bounds; float wide_ = room.extents.x * .70f, high = Mathf.Lerp(-.62f, .78f * Hash(i, 2) + .1f, Mathf.Clamp01(age * 3.2f) * left) + .05f * Mathf.Sin(age * 5 + i), ring_ = Mathf.Sqrt(Mathf.Max(.02f, 1 - high * high)) * Mathf.Sqrt(Hash(i, 3)), way = Hash(i, 4) * 6.283f + spin, s_ = Mathf.Lerp(.009f, .017f, Hash(i, 5));
                    var q = room.center + side * (Mathf.Cos(way) * ring_ * wide_) + deep * (Mathf.Sin(way) * ring_ * wide_) + o.Up * (high * wide_);
                    points[v] = q - (r + u) * s_; points[v + 1] = q + (r - u) * s_; points[v + 2] = q + (r + u) * s_; points[v + 3] = q + (u - r) * s_;
                    tints[v] = tints[v + 1] = tints[v + 2] = tints[v + 3] = new Color(1, 1, 1, Mathf.Clamp01(age * 8) * Mathf.Clamp01(left * 2.5f)); continue;
                }
                float speed = Mathf.Lerp(.42f, .72f, Hash(i, 1)), from = Hash(i, 2) * 2.4f, t = age - from, down = 2.45f - speed * t, a = Hash(i, 3) * 6.283f + .35f * t, wide = Mathf.Lerp(.30f, .95f, Mathf.Sqrt(Hash(i, 4))), size = Mathf.Lerp(.015f, .029f, Hash(i, 5) * Hash(i, 6));
                float alpha = t < 0 ? 0 : Mathf.Clamp01(t * 4) * Mathf.Clamp01(down * 4) * Mathf.Clamp01((ShowerLife - age) * 1.2f) * .95f;
                var p = o.At + side * (Mathf.Cos(a) * wide + .06f * Mathf.Sin(t * 1.7f + i)) + deep * (Mathf.Sin(a) * wide) + o.Up * down;
                // (Never close before anybody's eyes: there one flake is a pale disc.)
                alpha *= Mathf.Clamp01(((p - eye.transform.position).magnitude - .62f) * 2.2f); if (alpha <= 0) { points[v] = points[v + 1] = points[v + 2] = points[v + 3] = o.At; continue; }
                points[v] = p - (r + u) * size; points[v + 1] = p + (r - u) * size; points[v + 2] = p + (r + u) * size; points[v + 3] = p + (u - r) * size;
                tints[v] = tints[v + 1] = tints[v + 2] = tints[v + 3] = new Color(.95f, .97f, 1, alpha);
            }
            showerMesh.vertices = points; showerMesh.colors32 = tints; showerMesh.bounds = new Bounds(o.At + o.Up, Vector3.one * 5);
        }
        static void Quads(Mesh mesh, Vector3[] at, int count)
        {
            var uv = new Vector2[count * 4]; var t = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int v = i * 4, k = i * 6; uv[v + 1] = Vector2.right; uv[v + 2] = Vector2.one; uv[v + 3] = Vector2.up;
                t[k] = v; t[k + 1] = v + 2; t[k + 2] = v + 1; t[k + 3] = v; t[k + 4] = v + 3; t[k + 5] = v + 2;
            }
            mesh.vertices = at; mesh.uv = uv; mesh.triangles = t;
        }
        static void Plain(MeshRenderer r) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
        Material Flake()
        {
            if (flake) return flake;
            const int n = 32; var soft = Keep(new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Soft", wrapMode = TextureWrapMode.Clamp }); var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f; px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 2.4f)); }
            soft.SetPixels32(px); soft.Apply(true, true);
            return flake = Keep(new Material(Shader.Find("Sprites/Default")) { name = "Soft flakes", mainTexture = soft, renderQueue = 3020 });
        }

        /// The thrower's own picture of a ball on its way (NativeProps.cs), by the world's test: whether it is off a glass, from
        /// where and how fast then. Without this it would be drawn into the head until the world had answered.
        internal static bool Off(Vector3 from, Vector3 to, Vector3 v, float r, out Vector3 at, out Vector3 back)
        {
            at = to; back = v; var o = instance ? instance.owners[Globe] : null;
            if (o == null || o.Own || !o.Body || r >= .17f || NativeCabaretClient.PlayerRow(o.Actor) is not JObject row || Of(row) != Globe || (bool?)row["tumbling"] == true || row["seat"] is JValue s && s.Type != JTokenType.Null) return false;
            float tall = (bool?)row["crouched"] == true ? (bool?)row["low"] == true ? .425f : 1f : 1.7f; var feet = o.Body.position; var top = feet + Vector3.up * tall; var on = to; float near = float.MaxValue;
            for (int k = 0; k <= 4; k++)
            {
                var p = Vector3.Lerp(from, to, k / 4f); float d = Vector3.Distance(p, new Vector3(feet.x, Mathf.Clamp(p.y, feet.y + .2f, top.y - .2f), feet.z)); if (d < near) (near, on) = (d, p);
            }
            var flat = new Vector3(from.x - feet.x, 0, from.z - feet.z);
            if (near > .2f + r + .06f || on.y <= top.y - DomeHead || Vector3.Dot(v, flat) > 0 && v.y >= 0) return false;
            var middle = top + Vector3.down * DomeDown; var side = flat.sqrMagnitude > 1e-4f ? flat.normalized : -v.normalized;
            var hit = new Vector3(feet.x, Mathf.Clamp((from.y + to.y) * .5f, feet.y + .1f, top.y - .05f), feet.z) + side * .2f;
            var out_ = (hit - middle).normalized; out_.y = Mathf.Max(out_.y, .15f); out_.Normalize();
            at = middle + out_ * (DomeRadius + r); back = (v - out_ * (2 * Mathf.Min(Vector3.Dot(v, out_), 0))) * DomeKeeps + Vector3.up * DomeHop; return true;
        }

        // ---- 3: where they walk on snow it thaws for a while
        ThawedGround thaw;
        void Thaw(Owner o, float dt)
        {
            if (thaw == null && o == null) return;
            thaw ??= new ThawedGround(transform);
            bool on = o != null && !o.Low && !o.Inside && Mathf.Abs(o.Rise) < 1.2f;
            thaw.Tick(on, o != null ? o.At : default, o?.Still ?? 0, dt);
        }

        // ---- 4: light runs out from where they land; and they glow a little where it is dark
        MeshRenderer ring; Mesh ringMesh; float rang = -99; Vector3 ringAt, ringUp; Vector3[] rim; Color32[] rimTint; const int Rim = 64;
        internal static int Rings { get; private set; }
        const float RingLife = 1.15f, RingWide = 1.9f;
        void Ring(Owner o)
        {
            if (o != null && !o.Low)
            {
                // (Nothing but a jump goes up so fast: a stair at a run is under three.)
                if (o.Rise > 4) (o.Leapt, o.Fell, o.Level) = (true, false, 0);
                else if (o.Leapt && o.Rise < -2) o.Fell = true;
                else if (o.Leapt && o.Fell && o.Rise > -1.6f)
                {
                    o.Leapt = o.Fell = false;
                    if (Ground(o.At, o.Up, out var hit)) { rang = Time.unscaledTime; ringAt = hit.point; ringUp = hit.normal; Rings++; }
                }
            }
            else if (o != null) o.Leapt = false;
            // (A slow picture can miss the fall: whoever has been level for a quarter of a second stands, and that jump is over.)
            if (o != null) { o.Level = o.Leapt && Mathf.Abs(o.Rise) < 1.1f ? o.Level + Time.unscaledDeltaTime : 0; if (o.Level > .25f) o.Leapt = o.Fell = false; }
            float age = (Time.unscaledTime - rang) / RingLife;
            if (age >= 1 || o == null && !ring) { if (ring && ring.enabled) ring.enabled = false; return; }
            if (!ring)
            {
                rim = new Vector3[Rim * 3]; rimTint = new Color32[Rim * 3]; ringMesh = Keep(new Mesh { name = "Ring of light" }); ringMesh.MarkDynamic(); ringMesh.vertices = rim; ringMesh.uv = Halves(); var t = new int[Rim * 24]; int n = 0;
                for (int i = 0; i < Rim; i++) for (int k = 0; k < 2; k++)
                {
                    int a = i * 3 + k, b = a + 1, c = (i + 1) % Rim * 3 + k, d = c + 1;
                    foreach (int q in new[] { a, c, b, b, c, d, a, b, c, b, d, c }) t[n++] = q;
                }
                ringMesh.triangles = t; var go = new GameObject("Ring of light"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = ringMesh; ring = go.AddComponent<MeshRenderer>(); ring.sharedMaterial = Bright(); Plain(ring);
            }
            ring.enabled = true; ring.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            float open = 1 - (1 - age) * (1 - age), r = Mathf.Lerp(.18f, RingWide, open), wide = Mathf.Lerp(.06f, .17f, age), much = (1 - age) * (1 - age) * Mathf.Clamp01(age * 14) * .85f;
            var x = Vector3.Cross(ringUp, Mathf.Abs(ringUp.y) > .7f ? Vector3.forward : Vector3.up).normalized; var z = Vector3.Cross(ringUp, x);
            for (int i = 0; i < Rim; i++)
            {
                float a = i * 6.2831853f / Rim; var way = x * Mathf.Cos(a) + z * Mathf.Sin(a); float breath = 1 + .010f * Mathf.Sin(a * 3 + age * 6);
                Color c = Color.Lerp(Aurora(a * 2 + age * 2), Color.white, .28f), none = c; c.a = much; none.a = 0; int v = i * 3; var middle = ringAt + ringUp * .035f;
                rim[v] = middle + way * (r * breath - wide * 1.6f); rim[v + 1] = middle + way * (r * breath); rim[v + 2] = middle + way * (r * breath + wide * .7f);
                rimTint[v] = rimTint[v + 2] = none; rimTint[v + 1] = c;
            }
            ringMesh.vertices = rim; ringMesh.colors32 = rimTint; ringMesh.bounds = new Bounds(ringAt, Vector3.one * 5);
        }
        static Vector2[] Halves() { var u = new Vector2[Rim * 3]; for (int i = 0; i < u.Length; i++) u[i] = new Vector2(.5f, .5f); return u; }
        Material Bright()
        {
            if (light) return light;
            // (The game has no additive particle shader: light laid over the ground, thinning out to nothing at both edges.)
            return light = Keep(new Material(Shader.Find("Sprites/Default")) { name = "Light on the ground", mainTexture = Texture2D.whiteTexture, renderQueue = 3010 });
        }
        /// Green, now and then blue or violet: the colours of the ribbons.
        static Color Aurora(float t) => Color.Lerp(new Color(.26f, .95f, .62f), Color.Lerp(new Color(.24f, .62f, .95f), new Color(.62f, .42f, .95f), .5f + .5f * Mathf.Sin(t * .37f + 2)), .5f + .5f * Mathf.Sin(t));
        static readonly RaycastHit[] hits = new RaycastHit[10];
        static bool Ground(Vector3 feet, Vector3 up, out RaycastHit best)
        {
            best = default; bool any = false; int n = Physics.RaycastNonAlloc(feet + up * .6f, -up, hits, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if ((!any || hits[i].distance < best.distance) && !hits[i].collider.GetComponentInParent<PlayerAvatar>() && Vector3.Dot(hits[i].normal, up) > .6f) { best = hits[i]; any = true; }
            return any;
        }

        const float GlowMost = 1.25f, GlowRange = 6;
        Light glow; float glows, wanted, asked; Light[] lamps = Array.Empty<Light>(); float lampsAt = -99;
        /// How much of it there is now, 0 to 1, and how light it was where they stand.
        internal static float Glowing { get; private set; }
        /// The light itself while it is on: it lies on the snow too (SnowShed.cs).
        internal static Light Pool => instance && instance.glow && instance.glow.enabled ? instance.glow : null;
        internal static float Lit { get; private set; }
        void Glow(Owner o, float dt)
        {
            if (!glow && (o == null || o.Kind != Lights)) return;
            float want = 0;
            if (o != null && o.Kind == Lights && !Away(o))
            {
                if (Time.unscaledTime > asked) { asked = Time.unscaledTime + .3f; Lit = Lightness(o.At + o.Up * 1.1f); wanted = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.10f, .32f, Lit)); }
                want = wanted;
            }
            glows = Mathf.MoveTowards(glows, want, dt / 1.8f); Glowing = glows;
            if (!glow)
            {
                if (glows <= 0) return;
                glow = new GameObject("Northern glow").AddComponent<Light>(); glow.transform.SetParent(transform, false); glow.type = LightType.Point; glow.range = GlowRange; glow.shadows = LightShadows.None; glow.renderMode = LightRenderMode.ForcePixel; glow.bounceIntensity = 0;
            }
            glow.enabled = glows > .004f; if (!glow.enabled || o == null) return;
            float t = Time.unscaledTime; var c = Aurora(t * .16f); glow.color = Color.Lerp(c, Color.white, .35f); glow.intensity = GlowMost * glows * (.94f + .06f * Mathf.Sin(t * .8f));
            // Over and a little before the shoulders, so that it lies on the ground and on who stands by, not on one's own back.
            glow.transform.position = o.At + o.Up * 1.55f + o.Body.forward * .35f;
        }
        /// The light the lamps and the moon give at a place, roughly: a room with its lamps on is .4 and more, the dark side of a shed .05.
        float Lightness(Vector3 at)
        {
            if (Time.unscaledTime - lampsAt > 8) { lampsAt = Time.unscaledTime; lamps = Object.FindObjectsOfType<Light>(); }
            float sum = 0;
            foreach (var l in lamps)
            {
                if (!l || l == glow || !l.isActiveAndEnabled || l.intensity < .01f || (l.cullingMask & 1) == 0) continue;
                float much = l.intensity * l.color.linear.maxColorComponent;
                if (l.type == LightType.Directional)
                {
                    // (From round about them too: in the shadow of one trunk it is not dark.)
                    int open = 0; for (int k = 0; k < 5; k++) if (!Physics.Raycast(at + (k == 0 ? Vector3.zero : Quaternion.Euler(0, k * 90, 0) * Vector3.forward * 1.6f), -l.transform.forward, 60, Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player", "PlayerVisuals", "PhysGrabObject"), QueryTriggerInteraction.Ignore)) open++;
                    sum += much * .45f * Mathf.Clamp01(open / 3f); continue;
                }
                var to = at - l.transform.position; float d2 = to.sqrMagnitude, r2 = l.range * l.range; if (d2 >= r2) continue;
                if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, to) > l.spotAngle * .5f) continue;
                float f = 1 - d2 / r2; sum += much * f * f / (1 + 6 * d2 / r2);
            }
            return sum;
        }
    }

    /// Bare ground, grass and a few flowers where the snow has drawn back for a moment. The spots are the world's own, half a metre
    /// apart: the same tufts come up at the same place for everybody. Each is fitted to the snow it lies on.
    internal sealed class ThawedGround : IDisposable
    {
        const float Apart = .52f, Round = .60f, Life = 4.2f, Open = .7f, Close = 1.5f, MeadowRound = 1.35f, MeadowAfter = .7f;
        const int Most = 44, Grid = 9, Tufts = 34, Blooms = 5;
        sealed class Spot
        {
            internal long Key; internal GameObject Go; internal Transform Plants; internal Mesh Earth, Grass; internal MeshRenderer Soil, Green; internal Material Paint; internal float Until, Shown; internal bool Live;
        }
        readonly Transform root; readonly List<Spot> pool = new(); readonly Dictionary<long, Spot> live = new(); readonly HashSet<long> refused = new();
        readonly List<Object> made = new(); Material soil, leaf; bool failed; float forget; Butterfly fly;
        readonly Vector3[] ground = new Vector3[Grid * Grid], normal = new Vector3[Grid * Grid]; readonly float[] bare = new float[Grid * Grid];
        readonly List<Vector3> v = new(), n = new(); readonly List<Vector2> u = new(); readonly List<int> t = new();
        internal static int Shown { get; private set; }
        internal static int Refused { get; private set; }
        internal ThawedGround(Transform parent) { root = new GameObject("Thawed ground").transform; root.SetParent(parent, false); }

        static float Hash(long k, int i) { ulong h = (ulong)(k * 73856093L + i * 19349663L + 83492791L); h ^= h >> 29; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 32; h *= 0x94D049BB133111EBUL; h ^= h >> 29; return (h & 0xFFFFFF) / 16777216f; }
        static long Key(int i, int j) => ((long)i << 24) ^ (j & 0xFFFFFF);

        internal void Tick(bool on, Vector3 feet, float still, float dt)
        {
            float now = Time.unscaledTime; int about = 0;
            if (on && !failed && SnowPrints.Instance)
            {
                // Every spot underfoot; and, standing, the ones about them, nearest first.
                float reach = .34f + (still > MeadowAfter ? (MeadowRound - .34f) * Mathf.SmoothStep(0, 1, (still - MeadowAfter) / 2.6f) : 0); var origin = CabaretPlugin.Origin; float x = feet.x - origin.x, z = feet.z - origin.z; int span = Mathf.CeilToInt(reach / Apart) + 1, ci = Mathf.RoundToInt(x / Apart), cj = Mathf.RoundToInt(z / Apart), fresh = 0;
                for (int i = ci - span; i <= ci + span; i++) for (int j = cj - span; j <= cj + span; j++)
                {
                    long key = Key(i, j); float px = (i + (Hash(key, 1) - .5f) * .5f) * Apart, pz = (j + (Hash(key, 2) - .5f) * .5f) * Apart; if ((px - x) * (px - x) + (pz - z) * (pz - z) > reach * reach) continue;
                    if (live.TryGetValue(key, out var spot)) { spot.Until = now + Life; about++; continue; }
                    // One a frame is laid out: each asks the ground at some eighty points.
                    if (fresh > 0 || refused.Contains(key)) continue;
                    fresh++; Lay(key, new Vector3(origin.x + px, feet.y, origin.z + pz), now);
                }
            }
            if (now > forget) { forget = now + 3; refused.Clear(); }
            int shown = 0; List<long> gone = null;
            foreach (var (key, s) in live)
            {
                bool stays = now < s.Until - Close; s.Shown = Mathf.MoveTowards(s.Shown, stays ? 1 : 0, dt / (stays ? Open : Close));
                if (s.Shown <= 0 && !stays) { (gone ??= new()).Add(key); continue; }
                shown++; float k = s.Shown * s.Shown * (3 - 2 * s.Shown), up = Mathf.Clamp01(k * 1.35f - .35f);
                var c = Earth; c.a = k; s.Paint.color = c; s.Plants.localScale = new Vector3(1, Mathf.Max(up, .001f), 1); s.Green.enabled = up > .01f;
            }
            if (gone != null) foreach (long key in gone) { var s = live[key]; live.Remove(key); s.Live = false; s.Go.SetActive(false); }
            Shown = shown;
            if (on && still > 2.2f && about > 5) { fly ??= new Butterfly(root, made); fly.Come(feet); }
            fly?.Tick(on && still > 0 && about > 0, dt);
        }
        static readonly Color Earth = new(.30f, .43f, .17f, 1);

        void Lay(long key, Vector3 at, float now)
        {
            if (!Ready()) return;
            var prints = SnowPrints.Instance; int count = 0; float turn = Hash(key, 3) * 6.283f, size = Round * Mathf.Lerp(.9f, 1.15f, Hash(key, 4));
            if (prints.Under(at, out var middle, out var up) != SnowPrints.Ground.Snow || up.y < .8f) { refused.Add(key); Refused++; return; }
            for (int j = 0; j < Grid; j++) for (int i = 0; i < Grid; i++)
            {
                float x = (i / (Grid - 1f) * 2 - 1) * size, z = (j / (Grid - 1f) * 2 - 1) * size; int k = j * Grid + i; var p = new Vector3(middle.x + x, middle.y, middle.z + z);
                // Only snow that is of a piece with the middle: not over a step, onto a path or a plank.
                bool snow = prints.Under(p, out var hit, out var way) == SnowPrints.Ground.Snow && Mathf.Abs(hit.y - middle.y) < .34f && way.y > .72f;
                ground[k] = snow ? hit : p; normal[k] = snow ? way : up; float r = Mathf.Sqrt(x * x + z * z) / size, a = Mathf.Atan2(z, x) + turn, edge = .88f + .09f * Mathf.Sin(a * 3) + .05f * Mathf.Sin(a * 5 + turn);
                bare[k] = snow ? Mathf.Clamp01((edge - r) / .42f) : 0; if (bare[k] > 0) count++;
            }
            if (count < 14) { refused.Add(key); Refused++; return; }
            var s = Take(); if (s == null) return;
            (s.Key, s.Live, s.Shown, s.Until) = (key, true, 0, now + Life); live[key] = s; s.Go.transform.position = middle; s.Go.SetActive(true);
            v.Clear(); n.Clear(); u.Clear(); t.Clear(); var tint = new List<Color32>(Grid * Grid);
            for (int k = 0; k < Grid * Grid; k++) { v.Add(ground[k] - middle + normal[k] * .012f); n.Add(normal[k]); u.Add(new Vector2(ground[k].x, ground[k].z) * .9f); tint.Add(new Color32(255, 255, 255, (byte)(255 * bare[k]))); }
            for (int j = 0; j < Grid - 1; j++) for (int i = 0; i < Grid - 1; i++)
            {
                int a = j * Grid + i; if (bare[a] + bare[a + 1] + bare[a + Grid] + bare[a + Grid + 1] <= 0) continue;
                t.Add(a); t.Add(a + Grid); t.Add(a + 1); t.Add(a + 1); t.Add(a + Grid); t.Add(a + Grid + 1);
            }
            s.Earth.Clear(); s.Earth.SetVertices(v); s.Earth.SetNormals(n); s.Earth.SetUVs(0, u); s.Earth.SetColors(tint); s.Earth.SetTriangles(t, 0); s.Earth.RecalculateTangents(); s.Earth.RecalculateBounds();
            Sow(key, size, middle, s.Grass);
        }

        // ---- what grows: blades and a flower or two, both sides of each, coloured from a strip of paint
        const int Paints = 16;
        void Sow(long key, float size, Vector3 middle, Mesh mesh)
        {
            v.Clear(); n.Clear(); u.Clear(); t.Clear();
            for (int k = 0; k < Tufts; k++)
            {
                float a = Hash(key, 10 + k) * 6.283f, r = Mathf.Sqrt(Hash(key, 40 + k)) * size * .80f, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r; int i = Mathf.RoundToInt((x / size + 1) * .5f * (Grid - 1)), j = Mathf.RoundToInt((z / size + 1) * .5f * (Grid - 1)), g = j * Grid + i;
                if (bare[g] < .34f) continue;
                var foot = new Vector3(x, ground[g].y - middle.y, z); bool blooms = k < Blooms && Hash(key, 70 + k) < .6f; float tall = Mathf.Lerp(.08f, .19f, Hash(key, 100 + k)) * Mathf.Lerp(.55f, 1.1f, bare[g]);
                for (int b = 0; b < 4; b++)
                {
                    float w = Hash(key, 200 + k * 8 + b) * 6.283f, lean = tall * Mathf.Lerp(.15f, .6f, Hash(key, 400 + k * 8 + b)), high = tall * Mathf.Lerp(.65f, 1.1f, Hash(key, 600 + k * 8 + b)); var way = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); var side = new Vector3(-way.z, 0, way.x) * .0115f; var at = foot + way * .022f;
                    float paint = (Hash(key, 800 + k * 8 + b) * 5 + .5f) / Paints; Blade(at, side, at + way * (lean * .4f) + Vector3.up * (high * .62f), at + way * lean + Vector3.up * high, paint);
                }
                if (blooms) Bloom(foot, tall + .035f, (6 + (int)(Hash(key, 90) * 2.99f + k % 2 * 1.01f) % 4 + .5f) / Paints, key, k);
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        }
        void Face(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(b); }
        int Point(Vector3 at, float paint, float light) { v.Add(at); n.Add(Vector3.up); u.Add(new Vector2(paint, light)); return v.Count - 1; }
        void Blade(Vector3 foot, Vector3 side, Vector3 mid, Vector3 tip, float paint)
        {
            int a = Point(foot - side, paint, .12f), b = Point(foot + side, paint, .12f), c = Point(mid - side * .8f, paint, .6f), d = Point(mid + side * .8f, paint, .6f), e = Point(tip, paint, .95f);
            Face(a, c, b); Face(b, c, d); Face(c, e, d);
        }
        void Bloom(Vector3 foot, float tall, float paint, long key, int k)
        {
            float lean = (Hash(key, 950 + k) - .5f) * .05f; var top = foot + new Vector3(lean, tall, -lean * .6f); Blade(foot, new Vector3(.0035f, 0, 0), (foot + top) * .5f, top, 1.5f / Paints);
            float size = Mathf.Lerp(.030f, .044f, Hash(key, 960 + k)), spin = Hash(key, 970 + k) * 6.283f; const int petals = 5; int heart = Point(top + Vector3.up * .003f, 10.5f / Paints, .9f);
            for (int p = 0; p < petals; p++)
            {
                float a = spin + p * 6.2831853f / petals; Vector3 W(float q, float r, float h) => top + new Vector3(Mathf.Cos(q) * r * size, h * size, Mathf.Sin(q) * r * size);
                int i = Point(W(a, .22f, .05f), paint, .45f), l = Point(W(a - .46f, .82f, .30f), paint, .85f), m = Point(W(a, 1.08f, .22f), paint, .95f), q2 = Point(W(a + .46f, .82f, .30f), paint, .85f); Face(i, l, m); Face(i, m, q2);
                int h1 = Point(W(a, .26f, .16f), 10.5f / Paints, .8f), h2 = Point(W(a + 1.2566f, .26f, .16f), 10.5f / Paints, .8f); Face(heart, h1, h2);
            }
        }

        Spot Take()
        {
            foreach (var s in pool) if (!s.Live) return s;
            if (pool.Count >= Most) return null;
            var one = new Spot { Go = new GameObject("Thawed spot"), Earth = Keep(new Mesh { name = "Bare earth" }), Grass = Keep(new Mesh { name = "Grass" }), Paint = Keep(new Material(soil)) }; one.Go.transform.SetParent(root, false); one.Go.SetActive(false);
            one.Go.AddComponent<MeshFilter>().sharedMesh = one.Earth; one.Soil = one.Go.AddComponent<MeshRenderer>(); one.Soil.sharedMaterial = one.Paint;
            one.Plants = new GameObject("Grass").transform; one.Plants.SetParent(one.Go.transform, false); one.Plants.gameObject.AddComponent<MeshFilter>().sharedMesh = one.Grass; one.Green = one.Plants.gameObject.AddComponent<MeshRenderer>(); one.Green.sharedMaterial = leaf;
            foreach (var r in new[] { one.Soil, one.Green }) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.reflectionProbeUsage = ReflectionProbeUsage.Off; Snowmen.LitAsSnow(r); }
            pool.Add(one); return one;
        }
        T Keep<T>(T o) where T : Object { made.Add(o); return o; }
        bool Ready()
        {
            if (soil) return true; if (failed) return false;
            var look = SnowSplats.Decal; var plain = Shader.Find("Standard"); if (!look || !plain) { failed = true; return false; }
            // Clods, small stones and old leaves: how much of the ground shows through, never a hole.
            const int size = 64; var grain = Keep(new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Bare earth", wrapMode = TextureWrapMode.Repeat }); var px = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { float a = Mathf.PerlinNoise(x * .16f + 3, y * .16f + 7), b = Mathf.PerlinNoise(x * .45f + 31, y * .45f + 11); px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(.80f + .28f * a + .14f * b)); }
            grain.SetPixels32(px); grain.Apply(true, true);
            soil = Keep(new Material(look) { name = "Bare earth", mainTexture = grain, renderQueue = 2492 }); if (soil.HasProperty("_Rim")) soil.SetFloat("_Rim", 0); if (soil.HasProperty("_Glossiness")) soil.SetFloat("_Glossiness", .22f); if (soil.HasProperty("_Shade")) soil.SetColor("_Shade", new Color(1, 1.05f, .95f, 1)); if (soil.HasProperty("_EmissionColor")) soil.SetColor("_EmissionColor", new Color(.050f, .078f, .040f, 1));
            Color[] tones = { new(.20f, .36f, .10f), new(.27f, .43f, .12f), new(.17f, .32f, .12f), new(.35f, .46f, .15f), new(.24f, .39f, .16f), new(.31f, .41f, .13f), new(.93f, .93f, .88f), new(.88f, .52f, .62f), new(.55f, .52f, .88f), new(.95f, .80f, .36f), new(.94f, .70f, .18f) };
            var strip = Keep(new Texture2D(Paints, 8, TextureFormat.RGBA32, false) { name = "Grass and flowers", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }); var q = new Color32[Paints * 8];
            for (int y = 0; y < 8; y++) for (int x = 0; x < Paints; x++) { var c = tones[Mathf.Min(x, tones.Length - 1)] * Mathf.Lerp(.42f, 1.12f, y / 7f); c.a = 1; q[y * Paints + x] = c; }
            strip.SetPixels32(q); strip.Apply(false, true);
            leaf = Keep(new Material(plain) { name = "Grass and flowers", mainTexture = strip, enableInstancing = false }); leaf.SetFloat("_Glossiness", .08f); leaf.SetFloat("_Metallic", 0);
            // As with the snow: just enough of its own not to go black at night.
            leaf.EnableKeyword("_EMISSION"); leaf.SetTexture("_EmissionMap", strip); leaf.SetColor("_EmissionColor", new Color(.40f, .44f, .43f)); return true;
        }
        public void Dispose() { foreach (var o in made) if (o) Object.Destroy(o); made.Clear(); if (root) Object.Destroy(root.gameObject); Shown = 0; }

        /// Comes to whoever stands in the grass, goes round them, sits on a flower's height for a moment, and is off when they go.
        sealed class Butterfly
        {
            readonly Transform body, left, right; readonly MeshRenderer[] drawn; Vector3 home, at, to; float here, wait, sat; bool coming;
            internal Butterfly(Transform root, List<Object> made)
            {
                body = new GameObject("Butterfly").transform; body.SetParent(root, false); var wing = new Mesh { name = "Wing" }; made.Add(wing);
                // Two rounded lobes, the front one larger; out along x, the head along z.
                var v = new List<Vector3> { new(0, 0, .006f), new(.022f, 0, .034f), new(.040f, 0, .030f), new(.043f, 0, .013f), new(.030f, 0, -.002f), new(.034f, 0, -.016f), new(.024f, 0, -.030f), new(.010f, 0, -.026f), new(0, 0, -.010f) }; var t = new List<int>(); var c = new List<Color32>();
                for (int i = 0; i < v.Count; i++) { float r = v[i].magnitude / .046f; c.Add(Color.Lerp(new Color(1, .86f, .48f), new Color(.93f, .52f, .20f), r)); if (i > 0 && i < v.Count - 1) { t.Add(0); t.Add(i); t.Add(i + 1); t.Add(0); t.Add(i + 1); t.Add(i); } }
                wing.SetVertices(v); wing.SetTriangles(t, 0); wing.SetColors(c); wing.RecalculateBounds(); var paint = new Material(Shader.Find("Sprites/Default")) { name = "Butterfly", mainTexture = Texture2D.whiteTexture, color = new Color(.85f, .85f, .88f, 1) }; made.Add(paint);
                Transform Wing(string name) { var w = new GameObject(name).transform; w.SetParent(body, false); w.gameObject.AddComponent<MeshFilter>().sharedMesh = wing; var r = w.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; Plain(r); return w; }
                left = Wing("Left"); right = Wing("Right"); drawn = new[] { left.GetComponent<MeshRenderer>(), right.GetComponent<MeshRenderer>() }; body.gameObject.SetActive(false);
            }
            internal void Come(Vector3 feet) { if (!coming && here <= 0) { at = feet + new Vector3(2.2f, 1.9f, 1.4f); wait = 0; body.gameObject.SetActive(true); } home = feet; coming = true; }
            internal void Tick(bool stays, float dt)
            {
                if (!body.gameObject.activeSelf) return; float now = Time.unscaledTime;
                if (!stays) coming = false;
                here = Mathf.MoveTowards(here, coming ? 1 : 0, dt / (coming ? .8f : 1.6f)); if (here <= 0 && !coming) { body.gameObject.SetActive(false); return; }
                wait -= dt; sat -= dt;
                if (wait <= 0)
                {
                    // By the room's clock: it is in the same place for everybody.
                    int k = (int)(unchecked((uint)WinterNight.Clock) / 2300u); float a = Hash(k, 5) * 6.283f, r = Mathf.Lerp(.55f, 1.05f, Hash(k, 6)); bool low = Hash(k, 7) < .4f; wait = 2.3f - unchecked((uint)WinterNight.Clock) % 2300u * .001f; sat = low ? wait : 0;
                    to = coming ? home + new Vector3(Mathf.Cos(a) * r, low ? .17f : Mathf.Lerp(.7f, 1.5f, Hash(k, 8)), Mathf.Sin(a) * r) : at + new Vector3(Mathf.Cos(a), 1.2f, Mathf.Sin(a)) * 1.6f;
                }
                var step = to - at; bool rests = sat > 0 && step.magnitude < .05f; at += step * (1 - Mathf.Exp(-1.9f * dt)); float air = rests ? 0 : Mathf.Clamp01(step.magnitude * 3);
                body.position = at + new Vector3(.05f * Mathf.Sin(now * 3.7f), .06f * Mathf.Sin(now * 5.3f), .05f * Mathf.Cos(now * 3.1f)) * air; var flat = new Vector3(step.x, 0, step.z); if (flat.sqrMagnitude > .002f) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(flat) * Quaternion.Euler(-14, 0, 0), 1 - Mathf.Exp(-5 * dt));
                float flap = rests ? 38 + 30 * Mathf.Sin(now * 2.1f) : 24 + 52 * Mathf.Sin(now * 27); right.localRotation = Quaternion.Euler(0, 0, flap); left.localScale = new Vector3(-1, 1, 1); left.localRotation = Quaternion.Euler(0, 0, -flap); body.localScale = Vector3.one * (1.7f * Mathf.SmoothStep(0, 1, here));
            }
            static void Plain(MeshRenderer r) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
        }
    }
}
