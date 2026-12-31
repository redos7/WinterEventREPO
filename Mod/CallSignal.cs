using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// «Позвать» as it is seen and heard: the caller raises an arm and rings a small hand bell (everybody near sees that); for the
    /// one who is called a star rises from it and hangs over the place as long as the call lasts, and the edge of the view on
    /// that side catches its light. Answered with «найти», that star comes down and is the guiding star (EveningTrail, GuideStar).
    /// The host's call to all is larger and runs over the snow once as a ring of light. It draws both, for this player's eyes only.
    ///
    /// Where a secret place is, none of it may tell. The star hangs where the bell was rung and never follows the caller: a star
    /// that followed would stop at the edge of such a place. Whoever leaves the public ground: their star goes out where it hangs.
    [DefaultExecutionOrder(15710)]
    internal sealed class CallSignal : MonoBehaviour
    {
        const int Most = 4; const float Meet = 2.6f;
        static CallSignal instance;
        readonly GuideAir air = new GuideAir(); readonly GuideGround ground = new GuideGround(); readonly GuideGleam gleam = new GuideGleam(); GuideStar star;
        void Awake()
        {
            instance = this; star = new GuideStar(air, ground, Floor); bool late = false;
            GuideArt.Shade = name => { if (!late) { late = true; FestiveShaders.Late("CabaretShaders.guide"); } return FestiveShaders.Find("StarlightCabaret/" + name, null); };
        }
        void OnDestroy() { Clear(); if (instance == this) instance = null; }

        static BepInEx.Configuration.ConfigEntry<bool> calm;
        /// Config "Graphics / Calm call light" (default off; read live).
        internal static bool Calm
        {
            get
            {
                if (calm == null && CabaretPlugin.Active != null)
                    try { calm = CabaretPlugin.Active.Config.Bind("Graphics", "Calm call light", false, "When somebody calls you: no shine at the edge of the view, and the star over them hangs still instead of breathing."); }
                    catch { }
                return calm != null && calm.Value;
            }
        }

        // ---- the guiding star, for EveningTrail
        internal static GuideStar Star => instance && GuideArt.Ready ? instance.star : null;
        static Signal lent;
        /// Somebody is looked for: out of the hand, or, if they have called me, the star that hangs over them comes down.
        internal static void Begin(int actor)
        {
            if (Star == null) return; lent = null; foreach (var s in instance.signals) if (s.Star.By == actor && !s.Star.Over && !s.Star.Falls && !s.Hidden && s.Star.Power > .2f) lent = s;
            if (lent != null) { lent.Star.Lent = true; instance.star.Begin(lent.Star.At, lent.Star.Size, true); if (instance.latest == lent) instance.answered = Time.unscaledTime; } else instance.star.Begin(instance.Hand(), 0, false);
            instance.Play(instance.way, lent != null ? lent.Star.At : instance.Hand(), .32f, 26);
        }
        /// The trail has ended: one is there, or it went out (whatever the reason, it looks the same); a call that still lasts has its star back.
        internal static void End(Vector3? friend, Vector3 me)
        {
            if (Star == null) return; var s = lent; lent = null; if (s != null) s.Star.Lent = false;
            if (friend.HasValue) { instance.star.Arrive(friend.Value, me, s != null); if (s != null) s.Star.Over = true; }
            else if (s != null && s.Lasts && instance.star.Shows) { s.Star.Return(instance.star.At, GuideStar.Size); instance.star.Hand(); }
            else { if (s != null) s.Star.Over = true; instance.star.Leave(); }
        }
        Vector3 Hand() { var cam = Camera.main; return cam ? cam.transform.TransformPoint(-.19f, -.10f, .52f) : Vector3.zero; }
        static readonly RaycastHit[] hits = new RaycastHit[12];
        /// The ground there and whether it is hard: boards, tiles, ice.
        static bool Floor(Vector3 near, out float height, out bool hard)
        {
            height = 0; hard = false; int n = Physics.RaycastNonAlloc(near + Vector3.up * .3f, Vector3.down, hits, 5, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), best = -1;
            for (int i = 0; i < n; i++) if (hits[i].normal.y > .6f && (best < 0 || hits[i].distance < hits[best].distance) && EveningTrail.Fixed(hits[i].collider)) best = i;
            if (best < 0) return false; height = hits[best].point.y; var g = hits[best].collider.GetComponent<CabaretGround>(); hard = g ? g.At(hits[best].point) is not (Materials.Type.Snow or Materials.Type.Gravel or Materials.Type.Rug) : !Grounds.IsSnowSurface(hits[best].collider); return true;
        }

        // ---- the calls as the world tells them
        sealed class Signal { internal CallStar Star; internal int To; internal float Heard; internal bool Hidden, Lasts = true, Waved, Own; internal Vector3 Foot; internal bool Inside; }
        readonly List<Signal> signals = new List<Signal>(); readonly List<(int n, ulong tick)> known = new List<(int, ulong)>(); Signal latest; float answered = -100;
        static int Me => CabaretNetwork.Actor;
        static bool Horizontal(Vector3 a, Vector3 b, float reach) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z < reach * reach && Mathf.Abs(a.y - b.y) < 2.5f; }
        static bool Inside(Vector3 p) { p -= CabaretPlugin.Origin; return Mathf.Abs(p.x) <= 7.5f && Mathf.Abs(p.z) <= 7.5f; }
        /// Somebody who may be shown calling from where they stand: on public ground, not out of sight, not in prison.
        static bool Open(JObject row) => row != null && (bool?)row["removed"] != true && !EveningDevice.Behind(row) && EveningPlaces.Public(row) && !EveningAsk.Shut((int)row["actor"]);
        void Hear(float t)
        {
            if (!(NativeCabaretClient.World?["evening"]?["calls"] is JArray calls)) return; ulong now = NativeCabaretClient.FestiveTick;
            for (int i = 0; i < calls.Count; i++)
            {
                var c = calls[i]; int n = (int)c["n"]; ulong tick = (ulong)c["tick"]; bool old = false; for (int k = 0; k < known.Count; k++) if (known[k].n == n && known[k].tick == tick) old = true; if (old) continue;
                if (known.Count > 24) known.RemoveAt(0); known.Add((n, tick)); float age = now > tick ? (now - tick) / NativeCabaretClient.TickHz : 0; int by = (int)c["by"], to = (int)c["to"];
                // Whoever comes in later finds the card's own rule: old calls are no news.
                if (by == Me || age > 3 || EveningAsk.Muted(by)) continue; var row = NativeCabaretClient.PlayerRow(by); if (!Open(row)) continue;
                bool mine = to == 0 || to == Me; if (mine && EveningAsk.Shut(Me)) mine = false; var foot = EveningPlaces.Local(row) + CabaretPlugin.Origin; foot.y -= .75f; if (Floor(foot + Vector3.up, out float h, out _)) foot.y = h;
                if (!Away) rings.Add(new Ring(this, by, foot, t - Mathf.Min(age, .3f), mine));
                if (!mine) continue; var s = new Signal { To = to, Heard = t, Foot = foot, Inside = Inside(foot), Star = null }; s.Star = new CallStar(n, by, to == 0, foot + Vector3.up * 1.7f, CallStar.High) { Age = -GuideBell.Leaves + Mathf.Min(age, .3f) }; signals.Add(s); latest = s; answered = -100;
                while (signals.Count > Most) { signals[0].Star.Over = true; signals.RemoveAt(0); }
            }
        }
        /// I am somewhere from which no direction would be true, or which is nobody's business: only the card, as ever.
        static bool Away => PartyGame.Running || EveningTrail.Kept(StageRoles.Mine) || SemiFunc.IsSpectating();

        // ---- my own ringing: once the world has not said no. It takes the same while whether the other one can hear me or not.
        float asked = -100; int askedFor; bool waiting; int calling; float callingSince = -100;
        /// (EveningAsk.Call) I have called somebody (0: everybody).
        internal static void Rang(int actor) { if (!instance) return; instance.asked = Time.unscaledTime; instance.askedFor = actor; instance.waiting = true; }
        bool Refused => NativeCabaretClient.LastErrorAt >= asked && NativeCabaretClient.LastError is string e && (e.StartsWith("call", StringComparison.Ordinal) || e.StartsWith("party", StringComparison.Ordinal) || e == "target_not_joined" || e == "host_required");
        void Own(float t)
        {
            if (waiting && Refused) waiting = false;
            if (waiting && t - asked > .30f) { waiting = false; if (!Away && !EveningAsk.Shut(Me)) { rings.Add(new Ring(this, Me, EveningTrail.Feet, t, false)); calling = askedFor; callingSince = t; if (askedFor == 0) { wave = t + GuideBell.Leaves; waveAt = EveningTrail.Feet; } Rise(t); } }
            if (t - asked < 2 && Refused) { foreach (var r in rings) if (r.Actor == Me) r.Stop(t); foreach (var o in signals) if (o.Own) o.Star.Leave(); calling = 0; if (askedFor == 0) wave = -100; }
            // The friend I have called comes to me: my star falls over both.
            if (calling == 0) return; if (t - callingSince > EveningAsk.CallLasts) { calling = 0; return; } if (t - callingSince < 5 || Away) return;
            var row = NativeCabaretClient.PlayerRow(calling); if (row == null || !EveningDevice.Findable(row)) return; var at = Standing(calling, row); if (!Horizontal(at, EveningTrail.Feet, Meet)) return;
            calling = 0; foreach (var o in signals) if (o.Own && !o.Hidden && !o.Star.Over && !o.Star.Falls && o.Star.Power > .2f) { o.Star.Meet(GuideAir.Over(EveningTrail.Feet, at)); return; }
            var s = new Signal { Star = new CallStar(-1, 0, false, at + Vector3.up * 6.5f, 0) { Age = 9, Size = .3f, Power = .01f }, Heard = t }; s.Star.Meet(GuideAir.Over(EveningTrail.Feet, at)); signals.Add(s);
        }
        /// (RED, 31 Dec) The caller sees the star as well: it leaves the own bell and hangs over oneself, so that one knows the call is out. No gleam
        /// at the edge and no way to it, those are for the one who is called. A second call takes the first one's star down.
        void Rise(float t)
        {
            foreach (var o in signals) if (o.Own) o.Star.Leave(); while (signals.Count >= Most) { signals[0].Star.Over = true; signals.RemoveAt(0); }
            var foot = EveningTrail.Feet; signals.Add(new Signal { Own = true, Waved = true, To = askedFor, Heard = t, Foot = foot, Inside = Inside(foot), Star = new CallStar(-2, Me, askedFor == 0, foot + Vector3.up * 1.7f, CallStar.High) { Age = -GuideBell.Leaves } });
        }
        /// Where a guest is drawn (their feet), else where the world has them.
        internal static Vector3 Standing(int actor, JObject row) { var g = NativeCabaretClient.FindGuest(actor); if (g && g.gameObject.activeInHierarchy) return g.position; var p = EveningPlaces.Local(row) + CabaretPlugin.Origin; p.y -= .75f; return p; }

        sealed class Ring
        {
            internal readonly int Actor; readonly CallSignal scene; readonly float start; readonly bool own, forMe; readonly AudioSource source; readonly AudioLowPassFilter dull; GuideBell bell; NativeGuestView view; int struck; float ended = -1, listen; Vector3 foot; float walls;
            internal Ring(CallSignal scene, int actor, Vector3 foot, float start, bool forMe)
            {
                this.scene = scene; Actor = actor; this.start = start; this.foot = foot; this.forMe = forMe; own = actor == Me; var go = new GameObject("Call bell sound"); go.transform.position = foot + Vector3.up * 1.6f; source = go.AddMapSound(); source.clip = scene.ring; source.spatialBlend = 1; source.dopplerLevel = 0; source.spread = 20;
                dull = go.AddComponent<AudioLowPassFilter>(); dull.cutoffFrequency = 16000; dull.lowpassResonanceQ = .8f; Listen(); source.Play(); float age = Time.unscaledTime - start; if (age > .02f) source.time = Mathf.Min(age, scene.ring.length - .1f);
            }
            /// Near: at the bell itself. The one who is called hears it from anywhere, from the caller's side, softer and duller with the way and the walls.
            void Listen()
            {
                var ears = StagePA.Ears(); if (!ears) return; var from = bell != null && !own ? bell.Root.transform.position : foot + Vector3.up * 1.6f; if (own) { source.transform.position = ears.TransformPoint(-.35f, -.15f, .5f); source.minDistance = 4; source.maxDistance = 20; source.volume = .34f; return; }
                var to = from - ears.position; float far = to.magnitude; if (Time.unscaledTime > listen) { listen = Time.unscaledTime + .3f; int n = far > .5f ? Physics.RaycastNonAlloc(ears.position, to / far, hits, far - .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) : 0; int w = 0; for (int i = 0; i < n; i++) if (EveningTrail.Fixed(hits[i].collider)) w++; walls = Mathf.Min(w, 3) / 3f; }
                float way = Mathf.Clamp01(far / 70); dull.cutoffFrequency = Mathf.Lerp(15000, 3400, Mathf.Sqrt(way)) * Mathf.Lerp(1, .42f, walls);
                if (forMe) { source.transform.position = ears.position + (far > .1f ? to / far : Vector3.forward) * Mathf.Min(far, 7); source.minDistance = 8; source.maxDistance = 60; source.volume = Mathf.Lerp(.80f, .40f, way) * Mathf.Lerp(1, .72f, walls); }
                else { source.transform.position = from; source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 2; source.maxDistance = 26; source.volume = .60f * Mathf.Lerp(1, .5f, walls); }
            }
            internal void Stop(float t) { if (ended < 0) ended = t; }
            internal bool Tick(float t, float dt)
            {
                float age = t - start, up = age < 0 ? 0 : GuideBell.Up(age); if (ended >= 0) { float gone = Mathf.Clamp01((t - ended) / .25f); up *= 1 - gone; source.volume *= 1 - gone; if (gone >= 1) return false; } else Listen();
                if (up > .01f && age < GuideBell.Lasts)
                {
                    if (own) { var cam = Camera.main; if (cam && !SemiFunc.IsSpectating()) { if (bell == null) { bell = new GuideBell(scene.transform); bell.Root.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; OwnShadow.Carry(bell.Root); } var c = cam.transform; bell.Pose(c.TransformPoint(-.275f - .03f * (1 - up), -.44f + .30f * up, .50f), c.rotation * Quaternion.Euler(-10, 14, -16), age, .92f, dt); } }
                    else
                    {
                        if (!view) { var g = NativeCabaretClient.FindGuest(Actor); view = g ? g.GetComponent<NativeGuestView>() : null; }
                        if (view && view.gameObject.activeInHierarchy && view.RaiseLeft(up, GuideBell.Swing(age) * .25f, out var hand, out var turn)) { if (bell == null) bell = new GuideBell(scene.transform); bell.Pose(hand, turn, age, view.VisualScale, dt); } else bell?.Root.SetActive(false);
                    }
                    if (bell != null) { bell.Root.SetActive(true); if (struck < GuideBell.Blows.Length && age >= GuideBell.Blows[struck]) { struck++; for (int k = 0; k < 3; k++) scene.air.Shed(bell.Mouth, (bell.Root.transform.up + GuideArt.Any() * .8f) * .8f, .005f, .45f, 1.6f, true, .8f); } }
                }
                else { bell?.Root.SetActive(false); if (view && age >= GuideBell.Lasts) view.RaiseLeft(0, 0, out _, out _); }
                return age < scene.ring.length + .1f;
            }
            internal Vector3? Mouth => bell != null && bell.Root.activeSelf ? bell.Mouth : (Vector3?)null;
            internal void Drop() { if (view) view.RaiseLeft(0, 0, out _, out _); bell?.Drop(); bell = null; if (source) Destroy(source.gameObject); }
        }
        readonly List<Ring> rings = new List<Ring>(); AudioClip ring, chime, way; float wave = -100; Vector3 waveAt; Light lamp; bool dirty;
        void Play(AudioClip clip, Vector3 at, float volume, float reach) { if (!clip) return; var go = new GameObject("Guide " + clip.name); go.transform.position = at; var s = go.AddMapSound(); s.clip = clip; s.spatialBlend = 1; s.dopplerLevel = 0; s.minDistance = 3; s.maxDistance = reach; s.volume = volume; s.Play(); Destroy(go, clip.length + .2f); }

        void Clear()
        {
            foreach (var r in rings) r.Drop(); rings.Clear(); signals.Clear(); known.Clear(); latest = lent = null; calling = 0; waiting = false; wave = -100; star?.Off(); air.Clear(); ground.Clear(); gleam.Forget(); if (lamp) lamp.enabled = false; dirty = false;
        }
        internal static int Shown => instance ? instance.signals.Count : 0;
        void LateUpdate()
        {
            var pc = PlayerController.instance; if (!EveningDevice.Here || !pc || !pc.rb) { if (dirty) Clear(); return; }
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime; bool calls = EveningAsk.Supported; if (!calls && !EveningTrail.On && !star.Shows && !dirty) return;
            if (!ring) { var kept = new List<UnityEngine.Object>(); ring = EventFoley.Effect("callbell", kept); chime = EventFoley.Effect("guidechime", kept); way = EventFoley.Effect("guideway", kept); } dirty = true;
            if (calls) { Hear(t); Own(t); }
            // Nothing is on: nothing is done.
            if (rings.Count == 0 && signals.Count == 0 && !star.Busy && air.Live == 0 && t - wave > GuideGround.WaveLasts) { if (lamp && lamp.enabled) lamp.enabled = false; return; }
            var cam = Camera.main; if (!cam) return; var eye = cam.transform.position; var me = EveningTrail.Feet; bool away = Away, calm = Calm;

            for (int i = rings.Count - 1; i >= 0; i--) if (!rings[i].Tick(t, dt)) { rings[i].Drop(); rings.RemoveAt(i); }
            for (int i = signals.Count - 1; i >= 0; i--)
            {
                var s = signals[i]; var c = s.Star; bool fell = c.By == 0;
                if (!fell)
                {
                    // Gone, out of sight, in a place that is nobody's business, not to be heard any more: the star goes out where it hangs.
                    var row = NativeCabaretClient.PlayerRow(c.By); s.Lasts = t - s.Heard < EveningAsk.CallLasts && !EveningAsk.Muted(c.By) && !EveningAsk.Shut(Me) && Open(row); if (!s.Lasts) c.Leave(); s.Hidden = away;
                    if (c.Age < 0) { foreach (var r in rings) if (r.Actor == c.By && r.Mouth is Vector3 m) c.Foot = m; if (c.Age + dt >= 0) c = s.Star = new CallStar(c.N, c.By, c.All, c.Foot, CallStar.High); else { c.Age += dt; continue; } }
                    // Under the hall's roof for one who is in there too, over it for everybody else.
                    float high = s.Inside ? Inside(me) ? 4.5f : 10.8f : c.All ? 11.5f : CallStar.High; c.Top = Vector3.Lerp(c.Top, s.Foot + Vector3.up * high, 1 - Mathf.Exp(-dt * 1.5f));
                    if (!s.Own && s.Lasts && !away && !c.Lent && c.Age > CallStar.Rises + 1.2f && !c.Falls) { var at = Standing(c.By, row); if (Horizontal(at, me, Meet)) c.Meet(GuideAir.Over(me, at)); }
                    if (c.All && !s.Waved) { s.Waved = true; wave = t; waveAt = s.Foot; }
                }
                bool was = c.Lent; if (s.Hidden) { c.Age += dt; if (!s.Lasts) c.Over = true; } else c.Tick(air, 1 + i % 5, t, dt, eye, calm); if (c.Burst) { c.Burst = false; Play(chime, c.At, .5f, 30); } if (c.Over && !was) { signals.RemoveAt(i); if (latest == s) latest = null; }
            }
            star.Tick(new GuideStar.Walker { Feet = me, Eye = eye, Look = cam.transform.forward, Hand = Hand(), Held = EveningDevice.Open }, EveningTrail.Friend, t, dt); if (star.Burst) Play(chime, star.Lamp, .5f, 30);

            // The latest call only; once it is answered the edge grows dark.
            float age = latest == null || away || calm ? -1 : t - latest.Heard - .1f; if (age >= 0 && answered > 0) age = Mathf.Max(age, GuideGleam.Lasts - 1.2f + (t - answered)); if (latest != null) gleam.Draw(cam, latest.Foot + Vector3.up * 5, age, GuideBell.Beat(t - latest.Heard), t, dt); else gleam.Forget();
            if (!away && t >= wave && t - wave < GuideGround.WaveLasts) { float front = GuideGround.WaveAt(t - wave, out float p); ground.Run(waveAt, front, p); }

            // One lamp for all of it: at the guiding star, else at a call's star as long as it is near the ground.
            float power = star.LampPower; var place = star.Lamp; if (power < .02f) foreach (var s in signals) if (!s.Hidden && !s.Star.Lent && s.Star.At.y - me.y < 5 && (s.Star.At - me).sqrMagnitude < 400) { float p = s.Star.Power * (1 - Mathf.Clamp01((s.Star.At.y - me.y) / 5)); if (p > power) { power = p; place = s.Star.At; } }
            if (power > .02f) { if (!lamp) { lamp = new GameObject("Guide lamp").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.color = new Color(1, .60f, .24f); lamp.range = 3.6f; lamp.shadows = LightShadows.None; lamp.renderMode = LightRenderMode.ForcePixel; } lamp.transform.position = place + Vector3.up * .05f; lamp.intensity = 1.05f * Mathf.Min(power, 1) * (.94f + .06f * Mathf.Sin(t * 7)); } if (lamp) lamp.enabled = power > .02f;
            if (GuideArt.Ready) { if ((cam.depthTextureMode & DepthTextureMode.Depth) == 0 && (star.Shows || signals.Count > 0 || air.Live > 0)) cam.depthTextureMode |= DepthTextureMode.Depth; air.Draw(cam, t, dt); ground.Draw(cam, t); }
        }
    }
}
