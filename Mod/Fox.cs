using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The fox of the estate. What she does the world decides (Server/src/fox.rs); here it is worked out from the plan's tick, so
    /// that everybody sees the same animal at the same place. Without a world that knows her the figure by the sleigh stays.
    internal sealed class Fox : MonoBehaviour
    {
        const double Reserve = .26; const int Mouse = 200, Yarn = 201, Find = 202;
        static Fox me;
        /// Whether she lives here (and the old figure is put away).
        internal static bool Alive => me && me.coat != null && NativeCabaretClient.Implements("fox") && NativeCabaretClient.World?["fox"] is JObject;
        readonly List<Object> owned = new List<Object>(); FoxCoat coat; FoxRig rig; FoxTracks tracks; FoxSigns signs; FoxVoice voice; bool failed;
        readonly List<FoxPlan> plans = new List<FoxPlan>(); JToken lastPlan, lastTrail; double clock = -1; float room; FoxPlan now; float age; bool visible;
        int mouth, owner, who; JArray eye; readonly float[] mood = new float[5], shown = new float[5]; float snow, snowShown, fright; readonly Dictionary<long, FoxPlan> led = new Dictionary<long, FoxPlan>();
        internal static Fox Here => me; internal FoxRig Rig => rig; internal FoxCoat Coat => coat; internal FoxPlan Plan => now; internal float Age => age; internal float Room => room; internal int Mouth => mouth;

        internal static void Install(Transform estate) { if (me) Destroy(me); me = estate.gameObject.AddComponent<Fox>(); }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); if (coat != null && coat.Root) Destroy(coat.Root.gameObject); if (me == this) me = null; }

        /// The height of the ground in the estate's own metres: the very colliders the guests stand on. The courtyard's floor is at 0, all
        /// the rest 31 cm lower, with banks and drifts on it.
        static readonly RaycastHit[] under = new RaycastHit[12];
        float Ground(float x, float z)
        {
            float flat = x > -13.5f && x < 13.5f && z > -27.5f && z < -14 ? 0 : -.31f, best = float.NegativeInfinity; int n = Physics.RaycastNonAlloc(transform.TransformPoint(new Vector3(x, flat + .75f, z)), Vector3.down, under, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) { var h = under[i]; if (h.rigidbody || h.normal.y < .6f) continue; float y = transform.InverseTransformPoint(h.point).y; if (y > best) best = y; }
            return best > -2 ? best : flat;
        }
        void Build()
        {
            try
            {
                using (LoadTrace.Mark("build Fox")) { coat = new FoxCoat(transform, owned); rig = new FoxRig(coat.Body) { Ground = Ground }; tracks = new FoxTracks(transform, Ground, owned); signs = new FoxSigns(transform, coat, Ground, owned); voice = new FoxVoice(coat.Root); }
            }
            catch (Exception e) { failed = true; Debug.LogWarning("[Starlight Cabaret] The fox: " + e); coat = null; }
        }

        static Vector2 Cm(JToken t, int i = 0) => new Vector2((float)t[i] / 100, (float)t[i + 1] / 100);
        internal static FoxPlan Read(JToken j)
        {
            var p = new FoxPlan { Id = (long)j["n"], Act = (string)j["act"], Start = (double)j["t"], Turn = (float)j["turn"] / 50, Span = (float)j["span"] / 50, From = Cm(j["at"]), To = Cm(j["to"]), High = (float)j["high"] / 100, YawFrom = (float)j["yaw"][0], YawTo = (float)j["yaw"][1], Side = (float?)j["side"] ?? 1, Beat = (float?)j["beat"] ?? .5f };
            if (j["way"] is JArray w && w.Count >= 4 && FoxGait.Of(p.Act) is { } g) { var pts = new List<Vector2>(); for (int i = 0; i + 1 < w.Count; i += 2) pts.Add(Cm(w, i)); p.Way = new FoxWay(pts, g, (float)j["v"][0], (float)j["v"][1], (float)j["v"][2], (float?)j["beatat"] ?? 0); }
            return p;
        }
        void Receive(JObject fox)
        {
            if (fox["plan"] is JObject j && !ReferenceEquals(j, lastPlan))
            {
                lastPlan = j; long id = (long)j["n"]; if (plans.Count == 0 || plans[plans.Count - 1].Id != id) { try { var p = Read(j); plans.RemoveAll(q => q.Start >= p.Start); plans.Add(p); /* she changed her mind: what was announced and not begun is off */ } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] A plan of the fox: " + e.Message); } if (plans.Count > 12) plans.RemoveAt(0); }
            }
            mouth = (int?)fox["mouth"] ?? 0; owner = (int?)fox["owner"] ?? 0; who = (int?)fox["who"] ?? 0; eye = fox["eye"] as JArray; snow = ((float?)fox["coat"] ?? 0) / 100; if (fox["mood"] is JArray m) for (int i = 0; i < 5 && i < m.Count; i++) mood[i] = (float)m[i] / 100;
            if (!ReferenceEquals(fox["trail"], lastTrail))
            {
                lastTrail = fox["trail"]; var keep = new HashSet<long>(); if (lastTrail is JArray t) foreach (var row in t) { long id = (long)row["n"]; keep.Add(id); if (!led.ContainsKey(id)) try { led[id] = Read(row); } catch (Exception) { } }
                if (keep.Count == 0) { led.Clear(); tracks.Forget(); } else foreach (var id in led.Keys.Where(k => !keep.Contains(k)).ToArray()) led.Remove(id);
            }
            signs.Caches(fox["caches"] as JArray, fox["den"]);
        }

        void Update()
        {
            var fox = NativeCabaretClient.Implements("fox") ? NativeCabaretClient.World?["fox"] as JObject : null;
            if (fox == null || failed) { if (coat != null && visible) Hide(); return; }
            if (coat == null) { Build(); if (coat == null) return; }
            float hz = NativeCabaretClient.TickHz, dt = Mathf.Min(Time.unscaledDeltaTime, .25f); double estimate = NativeProps.MotionTickNow(); if (estimate < 0) { Hide(); return; }
            Receive(fox); if (plans.Count == 0) return;
            // A little behind the room, so that a decision is always here before it begins.
            double want = estimate - Reserve * hz, error = want - clock; if (clock < 0 || Math.Abs(error) > .8 * hz) { clock = want; rig.Reset(); } else clock += Math.Max(0, Math.Min(dt * hz + error * (1 - Math.Exp(-6 * dt)), error + dt * hz + 1));
            room = (float)(clock / hz % 36000); while (plans.Count > 1 && plans[1].Start <= clock) plans.RemoveAt(0); now = plans[0]; age = Mathf.Max(0, (float)((clock - now.Start) / hz));
            var cam = Camera.main; now.At(Mathf.Min(age, now.Seconds), out var at, out _, out _, out _, out _); var there = transform.TransformPoint(new Vector3(at.x, .3f, at.y)); float far = cam ? Vector3.Distance(cam.transform.position, there) : 0;
            if (far > 95) { if (visible) Hide(); Press(); return; }
            if (!visible) { visible = true; coat.Root.gameObject.SetActive(true); tracks.Shown = true; }
            for (int i = 0; i < 5; i++) shown[i] = Mathf.MoveTowards(shown[i], mood[i], dt * .45f); float up = mouth != 0 ? .5f : 0; rig.Curious = Mathf.Clamp01((shown[0] - .3f) * 1.5f); rig.Playful = Mathf.Clamp01((shown[1] - .3f) * 1.3f); rig.Wary = Mathf.Clamp01((shown[2] - .15f) * 1.3f); rig.Sleepy = Mathf.Clamp01((shown[3] - .35f) * 1.4f); rig.Cheeky = Mathf.Clamp01(shown[4] - .2f + up * .5f); rig.Content = now.Act == "pet" ? 1 : now.Act == "lie" && who != 0 ? .6f : 0;
            rig.Sniff = now.Act == "sniff" ? 1 : now.Act == "listen" ? .3f : .12f + .4f * rig.Curious; rig.Step(now, Mathf.Min(age, now.Seconds + (now.Way != null && now.Way.SpeedAt(now.Way.Seconds) > .1f ? .25f : 0)), room, visible ? dt : 0, Sight());
            // Something between her teeth holds the jaw a little open.
            coat.Show(rig.Place, rig.Yaw); coat.Fur(FoxCoat.StepFor(far)); snowShown = Mathf.MoveTowards(snowShown, snow, dt * .12f); fright = Mathf.MoveTowards(fright, now.Act == "hop" ? 1 : 0, dt * (now.Act == "hop" ? 9 : .8f)); coat.Dress(snowShown, Mathf.Clamp01(rig.Shown[FoxPose.Puff] + fright), Mathf.Clamp01(rig.Pupil * 1.25f + .1f), Mathf.Lerp(.9f, 2.4f, Mathf.InverseLerp(4, 25, far)), room, dt);
            Press(); tracks.Step(coat.Body, rig, room, rig.Shown[FoxPose.Air] > .5f ? .8f : 1); signs.Step(now, rig, age, mouth, room, dt, far); voice.Step(this, far, dt);
        }
        void Press() { if (now != null) tracks.Press(now, age, room, led.ContainsKey(now.Id)); foreach (var p in led.Values) if (now == null || p.Id != now.Id && p.Start < clock) tracks.Press(p, 9999, room, true); }
        void Hide() { visible = false; if (coat != null) coat.Root.gameObject.SetActive(false); if (tracks != null) tracks.Shown = false; voice?.Hush(); rig?.Reset(); clock = -1; plans.Clear(); lastPlan = null; }

        /// What she looks at, in the estate's metres.
        Vector3? Sight()
        {
            if (eye == null || eye.Count == 0) return null; Vector3 In(Vector3 w) => transform.InverseTransformPoint(w);
            switch ((int)eye[0])
            {
                case 1: { int a = (int)eye[1]; if (GoodsStage.At(a, out var h)) return In(h.Mouth + Vector3.up * .06f); var g = NativeCabaretClient.FindGuest(a); return g ? In(g.position + Vector3.up * .9f) : (Vector3?)null; }
                case 2: return StallCatAt is { } c ? In(c) : (Vector3?)null;
                case 3: return new Vector3((float)eye[1] / 100, (float)eye[2] / 100, (float)eye[3] / 100);
                case 4: return GoodsStage.Marvel((long)eye[1]) is { } m ? In(m) : (Vector3?)null;
            }
            return null;
        }
        internal static Vector3? StallCatAt;

        // ---- the one key
        float nextUse;
        static void Say(JObject k) => NativeCabaretClient.QuestAction(new JObject { { "action", "quest" }, { "command", new JObject { { "do", "fox" }, { "k", k } } } });
        /// 0 to 100, how much she trusts me.
        internal static int Trust { get { if (NativeCabaretClient.World?["fox"]?["trust"] is JArray t) foreach (var row in t) if ((int)row[0] == CabaretNetwork.Actor) return (int)row[1]; return 0; } }
        /// Looks at her from near, or at a place where she has dug.
        internal static bool Use(bool pressed, KeyCode key, out string hint, bool freeHands)
        {
            hint = ""; if (!Alive || !me.visible || StageRoles.Flying) return false; var cam = Camera.main; if (!cam) return false; var from = cam.transform; string k = key.ToString();
            if (freeHands && me.signs.Under(from, out int cache, out int whose))
            {
                hint = k + "   " + (whose == CabaretNetwork.Actor ? L.T("Откопать своё") : L.T("Разрыть снег")); if (pressed && Time.unscaledTime >= me.nextUse) { me.nextUse = Time.unscaledTime + .8f; me.signs.Dug(cache); Say(new JObject { { "op", "dig" }, { "id", cache } }); } return true;
            }
            var chest = me.coat.Root.TransformPoint(new Vector3(0, .42f, .1f)); var to = chest - from.position; float far = to.magnitude; if (far > 2.7f || Vector3.Dot(from.forward, to / Mathf.Max(.01f, far)) < .90f) return false; int trust = Trust; bool food = Food();
            if (food)
            {
                if (trust < 45) { hint = L.T("Она ещё не берёт с руки. Присядьте и не двигайтесь"); return true; }
                hint = k + "   " + L.T("Угостить лису"); if (pressed && Time.unscaledTime >= me.nextUse) { me.nextUse = Time.unscaledTime + 1; Say(new JObject { { "op", "feed" } }); } return true;
            }
            if (!freeHands || me.mouth != 0) return false;
            if (trust < 60) { hint = trust < 15 ? L.T("Лиса вас ещё не знает. Присядьте тихо") : trust < 45 ? L.T("Она привыкает к вам. Не спешите") : L.T("Гладить рано. Угостите её"); return true; }
            hint = k + "   " + L.T("Погладить лису"); if (pressed && Time.unscaledTime >= me.nextUse) { me.nextUse = Time.unscaledTime + .8f; Say(new JObject { { "op", "pet" } }); } return true;
        }
        static bool Food() => GoodsStage.InMyHand is { } kind ? kind == 20 || kind == 21 || kind == 23 || kind == 24 || kind == Classic.Treat : false;
    }
}
