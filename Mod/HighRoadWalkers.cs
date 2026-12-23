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
            sealed class Walker { internal Vector3 At, Was, Foot; internal float Gone, Air, Seen, Canopy; internal bool Own; internal Transform Shade; }
            readonly Dictionary<int, Walker> walkers = new();
            readonly Vector4[] steps = new Vector4[24], pairs = new Vector4[8];
            readonly float[] stepAt = new float[24];
            int nextStep; float lookAt; bool upNow;
            Mesh sparkMesh, shadeMesh; MeshRenderer sparks; Material silk;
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
            static bool Flagged(int actor) => (bool?)NativeCabaretClient.PlayerRow(actor)?["doorway"] == true;
            static Vector3 Local(Vector3 world) => world - CabaretPlugin.Origin;

            void Walkers()
            {
                float now = Time.unscaledTime, dt = Mathf.Clamp(Time.unscaledDeltaTime, .001f, .1f);
                if (Inside) Follow(CabaretNetwork.Actor, Local(PlayerController.instance.rb.position), true, dt);
                var guests = NativeCabaretClient.Guests;
                if (guests != null && Up())
                    foreach (var g in guests) if (g.Value && g.Value.gameObject.activeInHierarchy && Aloft(g.Value.transform.position) && Flagged(g.Key)) Follow(g.Key, Local(g.Value.transform.position), false, dt);
                List<int> left = null;
                foreach (var w in walkers) if (now - w.Value.Seen > .6f) (left ??= new()).Add(w.Key);
                if (left != null) foreach (int k in left) { if (walkers[k].Shade) Destroy(walkers[k].Shade.gameObject); walkers.Remove(k); }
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
                Sparks();
            }

            void Follow(int actor, Vector3 at, bool own, float dt)
            {
                if (!walkers.TryGetValue(actor, out var w)) walkers[actor] = w = new Walker { At = at, Was = at, Foot = at, Own = own };
                w.Seen = Time.unscaledTime; w.Was = w.At; w.At = at;
                var feet = at; float down = (w.Was.y - at.y) / dt;
                bool on = Plan.Room(feet, out float wide, out _) && wide > 0 && !Shut && Mathf.Abs(Height(feet) - feet.y) < .5f;
                w.Air = on ? 0 : w.Air + dt;
                var flat = at - w.Foot; flat.y = 0;
                if (on && flat.magnitude > .82f) { w.Foot = at; Step(feet, own); }
                bool falling = w.Air > .45f && down > .8f || w.Canopy > 0 && w.Air > .2f;
                w.Canopy = Mathf.MoveTowards(w.Canopy, falling ? 1 : 0, dt / (falling ? .7f : .35f));
                if (own && falling && w.Canopy > 0 && w.Canopy <= dt / .7f + .001f) OpenSound();
                Shade(w);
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
                StepNote(feet, own);
            }

            // ---- the parachute: ten petals of light and as many threads
            void Shade(Walker w)
            {
                if (!root || !silk) return;
                if (w.Canopy <= 0) { if (w.Shade && w.Shade.gameObject.activeSelf) w.Shade.gameObject.SetActive(false); return; }
                if (!w.Shade)
                {
                    w.Shade = Put("Parachute of light", root, shadeMesh, silk).transform;
                }
                if (!w.Shade.gameObject.activeSelf) w.Shade.gameObject.SetActive(true);
                float k = Mathf.SmoothStep(0, 1, w.Canopy), t = Time.time;
                w.Shade.localPosition = w.At + Vector3.up * 1.4f; w.Shade.localRotation = Quaternion.Euler(3.5f * Mathf.Sin(t * 1.1f), t * 9 % 360, 3.5f * Mathf.Cos(t * .9f));
                w.Shade.localScale = new Vector3(k, .35f + .65f * k, k);
            }
            Mesh Canopy()
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); const int Petals = 10, Across = 4, Up = 6;
                for (int p = 0; p < Petals; p++)
                {
                    var tint = Color.HSVToRGB(Mathf.Repeat(.40f + .32f * Mathf.Abs(p / (float)Petals * 2 - 1), 1), .55f, 1); int k = v.Count;
                    for (int y = 0; y <= Up; y++) for (int x = 0; x <= Across; x++)
                    {
                        float a = Mathf.PI * .5f * y / Up, u = x / (float)Across, yaw = (p + u) * 2 * Mathf.PI / Petals, puff = 1 + .10f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(a);
                        var d = new Vector3(Mathf.Sin(a) * Mathf.Sin(yaw), Mathf.Cos(a) * .62f, Mathf.Sin(a) * Mathf.Cos(yaw)); v.Add(d * (1.55f * puff) + Vector3.up * 1.25f); n.Add(d.normalized); c.Add(new Color(tint.r, tint.g, tint.b, .30f + .5f * Mathf.Abs(u - .5f) * 2 + .25f * a));
                    }
                    for (int y = 0; y < Up; y++) for (int x = 0; x < Across; x++) { int a = k + y * (Across + 1) + x, b = a + Across + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
                    float at = p * 2 * Mathf.PI / Petals; var rim = new Vector3(1.55f * Mathf.Sin(at), 1.25f, 1.55f * Mathf.Cos(at)); var side = new Vector3(Mathf.Cos(at), 0, -Mathf.Sin(at)) * .0022f; int q = v.Count;
                    foreach (var e in new[] { rim - side, rim + side, rim * .22f - side + Vector3.up * -.75f, rim * .22f + side + Vector3.up * -.75f }) { v.Add(e); n.Add(Vector3.up); c.Add(new Color(.5f, .85f, .75f, .25f)); }
                    t.AddRange(new[] { q, q + 1, q + 2, q + 2, q + 1, q + 3 });
                }
                var m = new Mesh { name = "Parachute of light" }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); made.Add(m); return m;
            }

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
                    float k = Mathf.Clamp01((far - 9) / 10); if (k > 0) Glow(w.Value.At + Vector3.up * 1.05f, Mathf.Clamp(far * .020f, .35f, 1.5f), new Color(1, .82f, .45f) * (1.25f * k), 1);
                }
                if (Inside)
                    for (int i = 0; i < 46; i++)
                    {
                        var s = Plan.Samples[(i * 53 + 7) % Plan.Samples.Length]; if (s.w == 0) continue; var c = (Vector3)s; if ((c - eye).sqrMagnitude > 50 * 50) continue;
                        float p = i * 2.4f + t * .22f, up = Mathf.Repeat(i * .37f + t * .045f, 1); c += new Vector3(1.7f * Mathf.Sin(p), up * 4.2f - .2f, 1.7f * Mathf.Cos(p * .83f));
                        Glow(c, .10f, new Color(.45f, 1, .82f) * (.9f * Mathf.Sin(up * Mathf.PI)), 0);
                    }
                End(sparkMesh);
            }
            Material sparkPaint;
            void NoSparks() { if (sparkMesh && sparkMesh.vertexCount > 0) sparkMesh.Clear(); if (walkers.Count > 0) walkers.Clear(); }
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
            void Leave() { }
            void Landed() { foreach (var w in walkers.Values) if (w.Own) w.Seen = -9; }
        }
    }
}
