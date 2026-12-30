using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Who is up there: a ring and a note under every step, the road brighter between two who walk together, a parachute of
        // light over whoever comes down, and from the ground a spark for each of them.
        sealed partial class Road
        {
            sealed class Walker { internal Vector3 At, Was, Foot, Heading = Vector3.forward; internal float Air, Seen, Canopy; internal bool Own; internal Silk Shade; internal float Clear = 1; }
            sealed class Silk { internal Transform T; internal MeshRenderer[] R; internal MaterialPropertyBlock B = new(); internal float Let = -1, Sway, Dim = 1; }
            readonly Dictionary<int, Walker> walkers = new();
            readonly Vector4[] steps = new Vector4[24], pairs = new Vector4[8];
            readonly float[] stepAt = new float[24];
            int nextStep; float lookAt; bool upNow;
            Mesh sparkMesh, shadeMesh, threadMesh; MeshRenderer sparks; Material silk;
            readonly List<Silk> letGo = new(), spare = new();
            readonly List<Vector3> sv = new(); readonly List<Vector2> su = new(), sw = new(); readonly List<Color> sc = new(); readonly List<int> st = new();

            /// Whether anybody else is up there (looked at four times a second).
            bool Up()
            {
                if (Time.unscaledTime < lookAt) return upNow;
                lookAt = Time.unscaledTime + .25f; upNow = false;
                var guests = NativeCabaretClient.Guests; if (guests == null) return false;
                foreach (var g in guests) if (g.Value && g.Value.gameObject.activeInHierarchy && Flagged(g.Key) && Aloft(g.Value.transform.position)) { upNow = true; break; }
                return upNow;
            }
            static bool Flagged(int actor, bool requireDoor = true)
            {
                var row = NativeCabaretClient.PlayerRow(actor);
                return row != null && (!requireDoor || (bool?)row["doorway"] == true) && (bool?)row["removed"] != true &&
                    (bool?)row["role"]?["hidden"] != true && (bool?)row["role"]?["flying"] != true && !PartyGame.Concealed(actor);
            }
            static Vector3 Local(Vector3 world) => world - CabaretPlugin.Origin;

            void Walkers()
            {
                float now = Time.unscaledTime, dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .1f);
                if (Inside) Follow(CabaretNetwork.Actor, Local(PlayerController.instance.rb.position), true, dt);
                else if (landingUntil > 0) FinishLanding(now);
                var guests = NativeCabaretClient.Guests;
                if (guests != null && Up())
                    foreach (var g in guests) if (g.Value && g.Value.gameObject.activeInHierarchy && Aloft(g.Value.transform.position) && Flagged(g.Key)) Follow(g.Key, Local(g.Value.transform.position), false, dt);
                List<int> left = null;
                foreach (var w in walkers)
                {
                    if (w.Value.Seen == now) continue;
                    // Keep the interpolation grace for a guest gliding back to the snow.
                    // A disconnected or hidden guest must leave no hovering light or silk.
                    if (!w.Value.Own && !Flagged(w.Key, requireDoor: false))
                    {
                        w.Value.Canopy = 0;
                        (left ??= new()).Add(w.Key);
                    }
                    else if (now - w.Value.Seen > .6f) (left ??= new()).Add(w.Key);
                }
                if (left != null) foreach (int k in left) { LetGo(walkers[k]); walkers.Remove(k); }
                Drift(dt);
                for (int i = 0; i < steps.Length; i++) steps[i].w = stepAt[i] == 0 ? 0 : (now - stepAt[i]) / 1.5f;
                System.Array.Clear(pairs, 0, pairs.Length); int n = 0;
                foreach (var a in walkers)
                {
                    foreach (var b in walkers)
                    {
                        if (b.Key <= a.Key || n >= pairs.Length) continue;
                        var d = a.Value.At - b.Value.At; if (Mathf.Abs(d.y) > 1.5f || d.sqrMagnitude > 9) continue;
                        var m = (a.Value.At + b.Value.At) * .5f; pairs[n++] = new Vector4(m.x, m.y, m.z, Mathf.Clamp01(1.6f - d.magnitude * .45f));
                    }
                }
                if (sheet && sheet.HasProperty(LiftId)) { sheet.SetVectorArray(StepsId, steps); sheet.SetVectorArray(PairsId, pairs); sheet.SetFloat("_Together", n); bool trod = false; foreach (var q in steps) trod |= q.w > 0 && q.w < 1; sheet.SetFloat("_Trod", trod ? 1 : 0); }
                Lamps(dt); Sparks(); Veil();
            }

            void Follow(int actor, Vector3 at, bool own, float dt)
            {
                if (!walkers.TryGetValue(actor, out var w)) walkers[actor] = w = new Walker { At = at, Was = at, Foot = at, Own = own };
                w.Seen = Time.unscaledTime; w.Was = w.At; w.At = at;
                var feet = at; float down = (w.Was.y - at.y) / dt;
                bool on = Plan.Room(feet, out float wide, out _) && wide > 0 && !Shut && Mathf.Abs(Height(feet) - feet.y) < .5f;
                w.Air = on ? 0 : w.Air + dt;
                var flat = at - w.Foot; flat.y = 0; var going = at - w.Was; going.y = 0; if (going.magnitude / dt > .8f) w.Heading = Vector3.Slerp(w.Heading, going.normalized, 1 - Mathf.Exp(-dt * 4)).normalized;
                if (on && flat.magnitude > .82f) { w.Foot = at; Step(feet, own); }
                bool falling = w.Air > .45f && down > .8f || w.Canopy > 0 && w.Air > .2f;
                if (!falling && w.Canopy > .5f) { LetGo(w); if ((!on || own) && w.Clear > 0) Touchdown(at, own); w.Canopy = 0; }
                w.Canopy = Mathf.MoveTowards(w.Canopy, falling ? 1 : 0, dt / (falling ? .9f : .35f));
                if (own && falling && w.Canopy > 0 && w.Canopy <= dt / .9f + .001f) OpenSound();
                w.Clear = Clearly(w); Shade(w);
            }
            float Height(Vector3 feet)
            {
                float best = -99;
                foreach (var p in Plan.Pads) if (new Vector2(feet.x - p.x, feet.z - p.z).sqrMagnitude < p.w * p.w && Mathf.Abs(p.y - feet.y) < Mathf.Abs(best - feet.y)) best = p.y;
                foreach (var s in Plan.Samples) if (s.w > 0 && new Vector2(feet.x - s.x, feet.z - s.z).sqrMagnitude < 3.2f && Mathf.Abs(s.y - feet.y) < Mathf.Abs(best - feet.y)) best = s.y;
                return best;
            }
            void Step(Vector3 feet, bool own)
            {
                int i = nextStep++ % steps.Length; steps[i] = new Vector4(feet.x, feet.y, feet.z, .001f); stepAt[i] = Time.unscaledTime;
                if (Inside || called > 0) StepNote(feet, own);
            }

            // ---- the parachute: silk of light that opens over whoever comes down, breathes, and at the ground lets go of them and floats away
            Silk Made()
            {
                Silk k; if (spare.Count > 0) { k = spare[^1]; spare.RemoveAt(spare.Count - 1); }
                else { var t = new GameObject("Parachute of light").transform; t.SetParent(root, false); k = new Silk { T = t, R = new[] { Put("Silk", t, shadeMesh, silk), Put("Threads", t, threadMesh, drawPaint) } }; }
                k.Let = -1; k.T.gameObject.SetActive(true); return k;
            }
            void Shade(Walker w)
            {
                if (!root || !silk || !drawPaint) return;
                if (w.Canopy <= 0) { LetGo(w); return; }
                w.Shade ??= Made(); float k = Mathf.SmoothStep(0, 1, w.Canopy), t = Time.time; var s = w.Shade;
                // It leans a very little after whoever steers; for its own guest less still, or the sky would seem to rock.
                var lean = w.Own ? 2.0f : 4; s.T.localPosition = w.At + Vector3.up * .42f; s.T.localRotation = Quaternion.Euler(lean * Mathf.Sin(t * .8f), t * 4 % 360, lean * Mathf.Cos(t * .63f));
                float full = 1 + .02f * Mathf.Sin(t * 1.9f); s.T.localScale = new Vector3((.25f + .75f * k) * full, .55f + .45f * k, (.25f + .75f * k) * full); s.Dim = w.Clear; Lit(s, k);
            }
            void Lit(Silk s, float k) { s.B.SetFloat(ShowId, k * s.Dim); foreach (var r in s.R) r.SetPropertyBlock(s.B); }
            void LetGo(Walker w) { if (w.Shade == null) return; if (w.Canopy > .3f) { w.Shade.Let = 0; letGo.Add(w.Shade); } else { w.Shade.T.gameObject.SetActive(false); spare.Add(w.Shade); } w.Shade = null; }
            void Drift(float dt)
            {
                for (int i = letGo.Count - 1; i >= 0; i--)
                {
                    var s = letGo[i]; s.Let += dt / 2.6f; if (s.Let >= 1) { s.T.gameObject.SetActive(false); spare.Add(s); letGo.RemoveAt(i); continue; }
                    s.T.localPosition += new Vector3(.25f, 1.1f + 1.6f * s.Let, .12f) * dt; s.T.localScale = new Vector3(1 + .35f * s.Let, 1 - .25f * s.Let, 1 + .35f * s.Let); Lit(s, (1 - s.Let) * (1 - s.Let));
                }
            }
            void Touchdown(Vector3 at, bool own) { Burst(at + Vector3.up * .05f, 1.15f, own ? 30 : 16); landedAt = at; landed = 1; if (own) LandSound(); }
            Vector3 landedAt; float landed;

            // ---- sparks thrown up from one place: a touch, a landing
            struct Thrown { internal Vector3 At, Way; internal float Since, Size; internal Color Tint; }
            readonly List<Thrown> thrown = new();
            void Burst(Vector3 at, float wide, int many)
            {
                var random = new System.Random(Time.frameCount); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                for (int i = 0; i < many && thrown.Count < 160; i++) { float a = i * 2.39996f; thrown.Add(new Thrown { At = at, Way = new Vector3(Mathf.Sin(a) * R(.6f, 1.5f) * wide, R(.7f, 2.3f), Mathf.Cos(a) * R(.6f, 1.5f) * wide), Since = Time.unscaledTime - R(0, .15f), Size = R(.05f, .12f), Tint = Color.Lerp(new Color(.45f, 1, .82f), new Color(.75f, .80f, 1), R(0, 1)) }); }
            }

            // ---- light on the guests: the road gives them some, or they would be black against the sky. A few lamps go to whoever is nearest
            // to the eye, on the side one sees; the hall has two of its own. None of them reaches the estate or casts a shadow.
            readonly List<Light> lamps = new(); readonly List<(float far, Walker w)> closest = new();
            void Lamps(float dt)
            {
                if (!ready || !root) return;
                if (lamps.Count == 0)
                    for (int i = 0; i < 8; i++) { var l = new GameObject("High light").AddComponent<Light>(); l.transform.SetParent(root, false); l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.bounceIntensity = 0; l.intensity = 0; l.enabled = false; lamps.Add(l); }
                void Set(int i, Vector3 at, Color c, float power, float reach, float ease = 6)
                {
                    var l = lamps[i]; if (!l) return; if (power > 0 && (l.intensity < .02f || (l.transform.localPosition - at).sqrMagnitude < 4)) l.transform.localPosition = at; else if (power > 0) power = 0;
                    l.intensity = Mathf.Lerp(l.intensity, power, 1 - Mathf.Exp(-dt * ease)); l.color = c; l.range = reach; bool on = l.intensity > .015f; if (l.enabled != on) l.enabled = on;
                }
                var eye = Camera.main ? Local(Camera.main.transform.position) : Vector3.zero; closest.Clear(); float t = Time.time;
                if (Inside) foreach (var w in walkers.Values) if (!w.Own) { float d = (w.At - eye).magnitude; if (d < 26) closest.Add((d, w)); }
                closest.Sort((a, b) => a.far.CompareTo(b.far)); var hall = (Vector3)Plan.Pads[1]; bool here = Inside && !Shut && (eye - hall).magnitude < 30;
                for (int i = 0; i < 4; i++)
                {
                    if (i >= closest.Count) { Set(i, Vector3.zero, Color.black, 0, 3); continue; }
                    var w = closest[i].w; var to = eye - w.At; to.y = 0; bool inHall = (w.At - hall).magnitude < 9.5f; Set(i, w.At + to.normalized * 1.25f + Vector3.up * .15f, new Color(.42f, .95f, .88f), inHall ? .9f : 1.6f, 3.6f, 9);
                }
                // One's own: what one holds and what is just before one's feet is lit by the road too; coming down, the light goes ahead and meets the snow.
                walkers.TryGetValue(CabaretNetwork.Actor, out var me); landed = Mathf.MoveTowards(landed, 0, dt / 1.8f);
                if (landed > 0) Set(4, landedAt + Vector3.up * .9f, new Color(.50f, 1, .85f), 1.7f * landed, 6, 14);
                else if (Inside && me != null && me.Canopy > 0) { float ground = Plan.Open(me.At.x, me.At.z, out _, out _), over = me.At.y - ground; Set(4, new Vector3(me.At.x, Mathf.Max(ground + 1.0f, me.At.y - 3), me.At.z), new Color(.45f, 1, .82f), 1.8f * me.Canopy * Mathf.Clamp01(1.3f - over / 14), 6.5f); }
                else if (Inside && me != null) Set(4, me.At + me.Heading * 1.1f + Vector3.up * .35f, new Color(.40f, .92f, .88f), .55f, 3.2f);
                else Set(4, Vector3.zero, Color.black, 0, 3);
                Set(5, hall + Vector3.up * 5.6f, new Color(.80f, .93f, 1), here ? 1.35f + .5f * iceGlow : 0, 13, 2); Set(6, hall + new Vector3(0, 1.2f, 0), new Color(.30f, .72f, .95f), here ? .75f : 0, 9.5f, 2);
                var foot = (Vector3)Plan.Samples[0]; bool low = Down && !Shut && (eye - foot).magnitude < 60; Set(7, foot + Vector3.up * 1.5f, new Color(.32f, 1, .80f), low ? show * Mathf.Clamp01(1.1f - lift) * (1.7f + .25f * Mathf.Sin(t * 1.3f) + 1.4f * Mathf.Clamp01(1 - (Time.unscaledTime - touchedAt) / 1.6f)) : 0, 9, 4);
            }
            void ClearWalkers() { walkers.Clear(); letGo.Clear(); spare.Clear(); lamps.Clear(); thrown.Clear(); landed = landingUntil = 0; shadeMesh = threadMesh = null; silk = null; leaps = null; }

            // ---- sparks, and the slow motes over the road
            void Sparks()
            {
                if (!sparks)
                {
                    // (Theirs apart from the road: whoever is far from it sees them too, and has nothing else of it.)
                    sparkMesh = new Mesh { name = "Sparks" }; sparkMesh.MarkDynamic();
                    sparkPaint = new Material(FestiveShaders.Find("StarlightCabaret/HighGlow", Shader.Find("Sprites/Default"))) { name = "Sparks", renderQueue = 3040 };
                    sparks = Put("Sparks", room.transform, sparkMesh, sparkPaint);
                }
                Begin();
                float t = Time.time; var eye = Camera.main ? Local(Camera.main.transform.position) : Vector3.zero;
                foreach (var w in walkers) if (!w.Value.Own)
                {
                    float far = (w.Value.At - eye).magnitude;
                    // Near by they are themselves; from far off a light with a slow beat.
                    float k = Mathf.Clamp01((far - 9) / 10) * (Inside ? 1 : called); if (k > 0) Glow(w.Value.At + Vector3.up * 1.05f, Mathf.Clamp(far * .020f, .35f, 1.5f), new Color(1, .82f, .45f) * (1.25f * k), 1);
                }
                if (Inside)
                    for (int i = 0; i < 70; i++)
                    {
                        var s = Plan.Samples[(i * 53 + 7) % Plan.Samples.Length]; if (s.w == 0) continue; var c = (Vector3)s; if ((c - eye).sqrMagnitude > 50 * 50) continue;
                        float p = i * 2.4f + t * .22f, up = Mathf.Repeat(i * .37f + t * .045f, 1); c += new Vector3(1.7f * Mathf.Sin(p), up * 4.2f - .2f, 1.7f * Mathf.Cos(p * .83f));
                        Glow(c, .06f + .05f * (i % 3), Color.Lerp(new Color(.45f, 1, .82f), new Color(.70f, .62f, 1), i % 4 / 3f) * (1.0f * Mathf.Sin(up * Mathf.PI)), i % 3 == 0 ? 1 : 0);
                    }
                for (int i = thrown.Count - 1; i >= 0; i--)
                {
                    var q = thrown[i]; float u = (Time.unscaledTime - q.Since) / 1.9f; if (u >= 1) { thrown.RemoveAt(i); continue; }
                    float g = 1 - (1 - u) * (1 - u); Glow(q.At + new Vector3(q.Way.x * g, q.Way.y * g - .5f * u * u, q.Way.z * g), q.Size * (1 - .4f * u), q.Tint * (1.9f * (1 - u) * Mathf.Clamp01(u * 12)), 1);
                }
                End(sparkMesh);
            }
            Material sparkPaint;
            void NoSparks() { Unveil(); if (sparkMesh && sparkMesh.vertexCount > 0) sparkMesh.Clear(); if (walkers.Count > 0) walkers.Clear(); }
            void ClearSparks()
            {
                foreach (var o in new Object[] { sparks ? sparks.gameObject : null, sparkMesh, sparkPaint }) if (o) Destroy(o);
                sparks = null; sparkMesh = null; sparkPaint = null;
            }
            void Begin() { sv.Clear(); su.Clear(); sw.Clear(); sc.Clear(); st.Clear(); }
            void Glow(Vector3 at, float half, Color tint, float star)
            {
                int k = sv.Count; tint.a = star;
                for (int i = 0; i < 4; i++) { sv.Add(at); su.Add(new Vector2(i % 3 == 0 ? -1 : 1, i < 2 ? -1 : 1)); sw.Add(new Vector2(half, 0)); sc.Add(tint); }
                st.Add(k); st.Add(k + 1); st.Add(k + 2); st.Add(k); st.Add(k + 2); st.Add(k + 3);
            }
            void End(Mesh m)
            {
                m.Clear(); m.SetVertices(sv); m.SetUVs(0, su); m.SetUVs(1, sw); m.SetColors(sc); m.SetTriangles(st, 0); m.bounds = new Bounds(new Vector3(0, 40, -20), Vector3.one * 500);
            }
            // ---- from the ground, while the road is not called: whoever is up there is out of sight with it, or they would be seen to walk on
            // air. One who comes down comes into sight over the last of the trees, parachute and all.
            readonly Dictionary<int, List<Renderer>> veiled = new(); readonly List<int> unveil = new(); readonly List<Renderer> parts = new(); float veilAt;
            float Clearly(Walker w)
            {
                if (w.Own || Inside || called > 0) return 1;
                // (A hop on the road is no coming down.)
                bool over = w.Canopy < .5f && Plan.Room(w.At, out float wide, out _) && wide > 0;
                return !over && (w.Canopy > 0 || w.Air > .45f) ? Mathf.Clamp01((14 - (w.At.y - Plan.Open(w.At.x, w.At.z, out _, out _))) / 5) : 0;
            }
            void Veil()
            {
                unveil.Clear(); foreach (int k in veiled.Keys) if (!walkers.TryGetValue(k, out var w) || w.Clear > 0) unveil.Add(k);
                foreach (int k in unveil) Unveil(k);
                bool again = Time.unscaledTime >= veilAt; if (again) veilAt = Time.unscaledTime + .25f;
                foreach (var w in walkers)
                {
                    if (w.Value.Clear > 0 || !again && veiled.ContainsKey(w.Key)) continue;
                    if (NativeCabaretClient.Guests is not { } guests || !guests.TryGetValue(w.Key, out var guest) || !guest) continue;
                    if (!veiled.TryGetValue(w.Key, out var off)) veiled[w.Key] = off = new();
                    Hush(w.Key, guest, off);
                }
            }
            readonly Dictionary<int, int> grown = new();
            void Hush(int actor, NativeGuestView guest, List<Renderer> off)
            {
                grown[actor] = guest.transform.hierarchyCount;
                guest.GetComponentsInChildren(true, parts); foreach (var r in parts) if (!r.forceRenderingOff) { r.forceRenderingOff = true; if (!off.Contains(r)) off.Add(r); }
            }
            /// Before any eye looks: whoever has put on something else up there is not to be seen by it.
            void Dressed()
            {
                var guests = NativeCabaretClient.Guests; if (guests == null) return;
                foreach (var pair in veiled) if (guests.TryGetValue(pair.Key, out var guest) && guest && (!grown.TryGetValue(pair.Key, out int was) || was != guest.transform.hierarchyCount)) Hush(pair.Key, guest, pair.Value);
            }
            void Unveil(int actor) { if (!veiled.TryGetValue(actor, out var off)) return; foreach (var r in off) if (r) r.forceRenderingOff = false; veiled.Remove(actor); grown.Remove(actor); }
            void Unveil() { if (veiled.Count == 0) return; foreach (var off in veiled.Values) foreach (var r in off) if (r) r.forceRenderingOff = false; veiled.Clear(); grown.Clear(); }
            internal bool Veiled(Vector3 head) { if (veiled.Count > 0) foreach (int k in veiled.Keys) if (walkers.TryGetValue(k, out var w) && (Local(head) - w.At).sqrMagnitude < 4) return true; return false; }
            void Leave() { landingUntil = 0; Unveil(); }
            // The server returns us to the estate 2.2 m above the snow. Keep the silk until our feet touch it.
            float landingUntil;
            void BeginLanding()
            {
                if (!walkers.TryGetValue(CabaretNetwork.Actor, out var w) || !w.Own) return;
                w.Seen = -9;
                if (w.Canopy > .5f) landingUntil = Time.unscaledTime + 1.5f;
            }
            void FinishLanding(float now)
            {
                if (now > landingUntil || NativeCabaretClient.InDoorway || !walkers.TryGetValue(CabaretNetwork.Actor, out var w)) { landingUntil = 0; return; }
                var feet = Local(PlayerController.instance.rb.position);
                if ((feet - w.At).sqrMagnitude > 4 * 4) { landingUntil = 0; return; } // a warp
                w.At = feet; Shade(w);
                if (!NativeCabaretClient.Grounded) { w.Seen = now; return; }
                Touchdown(feet, true);
                w.Seen = -9; landingUntil = 0;
            }
        }
    }
}
