using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // How the road looks. Its shapes are worked out beside the game (HighRoadArt.cs) and handed over a piece a frame; all that
        // moves in them moves in their shaders (Authoring/HighRoad).
        sealed partial class Road
        {
            Material sheet, hem, great, cloud, vale, coat;
            // `within`: whether this guest is up there. From the ground one sees the lowest ribbon and no more: what it leads to is
            // for those who go.
            // `called`: how far the road has been let into the sight of those on the ground; `laid`: the light on the snow at its foot.
            float lift = 1, shake, show, called, laid, within, invite, touchedAt = -99;
            bool touched = true;
            Task<HighRoadArt.All> drawing;
            HighRoadArt.All art;
            Mesh cloudMesh, poolMesh;
            MeshRenderer pool, sheetDraw, hemDraw;
            Vector3 sortedFor;
            readonly List<int> order2 = new();
            readonly List<MeshRenderer> upper = new();
            readonly List<Color> poolTint = new();
            static readonly int LiftId = Shader.PropertyToID("_Lift"), ShowId = Shader.PropertyToID("_Show"), ShakeId = Shader.PropertyToID("_Shake"), FlareId = Shader.PropertyToID("_Flare"),
                StepsId = Shader.PropertyToID("_Steps"), PairsId = Shader.PropertyToID("_Pairs"), GaitId = Shader.PropertyToID("_Gait"), PhaseId = Shader.PropertyToID("_Phase"), NeckId = Shader.PropertyToID("_Neck"), LookId = Shader.PropertyToID("_Look"), JoyId = Shader.PropertyToID("_Joy");

            Texture2D Tile(string name, byte[] px, int size, bool mips)
            {
                var t = new Texture2D(size, size, TextureFormat.R8, mips, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = mips ? 4 : 1 };
                t.SetPixelData(px, 0); t.Apply(mips, true); made.Add(t); return t;
            }
            Mesh Take(HighRoadArt.Form f) { var m = f.Built(); made.Add(m); return m; }

            IEnumerator BuildLook()
            {
                var plan = Plan; drawing ??= Task.Run(() => new HighRoadArt.All(plan.Samples, plan.Pads));
                while (!drawing.IsCompleted) yield return null;
                art = drawing.Result;
                Shader.SetGlobalTexture("_HighNoise", Tile("High noise", art.Grain, 256, false)); Shader.SetGlobalTexture("_HighFrost", Tile("High frost", art.Frost, HighRoadArt.FrostSize, true));
                yield return null;
                lift = Down || Inside ? 0 : 1; touched = lift == 0; show = 0;
                sheet = Paint("HighRibbon", "High road sheet", 3020); hem = Paint("HighCurtain", "High road curtains", 3010); great = Paint("HighCurtain", "Great curtains", 2985);
                cloud = Paint("HighCloud", "High clouds", 2998); vale = Paint("HighVale", "Valley", 1100); coat = Paint("HighDeer", "Night reindeer", 2992); drawPaint = Paint("HighThread", "Drawing with light", 3034, false);
                if (great.HasProperty("_Big")) great.SetFloat("_Big", 1);
                sheetDraw = Put("High road sheet", root, Take(art.Sheet), sheet); yield return null;
                hemDraw = Put("High road curtains", root, Take(art.Hems), hem); yield return null;
                upper.Add(Put("Great curtains", root, Take(art.Greats), great)); yield return null;
                upper.Add(Put("Valley", root, Take(art.Vale), vale)); yield return null;
                cloudMesh = Take(art.Cloud); cloudMesh.MarkDynamic(); upper.Add(Put("High clouds", root, cloudMesh, cloud)); yield return null;
                Reindeer(); yield return null;
                Pool();
            }

            /// The light at the foot, laid over the snow as it lies there.
            void Pool()
            {
                const int N = 17; const float Half = 4.6f; var foot = (Vector3)Plan.Samples[0]; var f = new HighRoadArt.Form();
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    var o = new Vector2(x / (N - 1f) * 2 - 1, y / (N - 1f) * 2 - 1) * Half; var from = CabaretPlugin.Origin + foot + new Vector3(o.x, 1.5f, o.y); float at = foot.y - 1.2f; bool any = false;
                    foreach (var hit in Physics.RaycastAll(from, Vector3.down, 6, ~0, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.attachedRigidbody && hit.collider != Floor && hit.normal.y > .4f && !hit.collider.GetComponentInParent<NativeGuestView>() && !hit.collider.GetComponentInParent<PlayerAvatar>()) { float h = hit.point.y - CabaretPlugin.Origin.y; if (!any || h > at) at = h; any = true; }
                    f.Add(new Vector3(foot.x + o.x, at + .045f, foot.z + o.y), Vector3.up, any ? new Color(.35f, .95f, .85f, 1) : Color.clear, o, new Vector2(3, 0));
                }
                for (int y = 0; y < N - 1; y++) for (int x = 0; x < N - 1; x++) { int a = y * N + x; f.Quad(a, a + N, a + 1, a + N + 1); }
                poolTint.Clear(); poolTint.AddRange(f.C); poolMesh = Take(f); poolMesh.MarkDynamic(); poolPaint = Paint("HighThread", "Light on the snow", 2980); pool = Put("Light on the snow", root, poolMesh, poolPaint); pool.enabled = false;
            }
            Material poolPaint, drawPaint;

            void Light()
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), struck = Struck, now = Time.unscaledTime;
                bool low = Inside || Down;
                lift = Mathf.MoveTowards(lift, low ? 0 : 1, dt / 4.5f);
                if (!low) touched = false; else if (!touched && lift <= .03f) { touched = true; touchedAt = now; if (!Inside) { Burst((Vector3)Plan.Samples[0] + Vector3.up * .1f, 1.5f, 34); TouchSound(); } }
                shake = Mathf.MoveTowards(shake, struck < 7 ? Mathf.Exp(-struck * .5f) : 0, dt * 2);
                // From the ground there is nothing over the trees until it is let down. A strike at another time only makes it shiver into
                // sight for a moment: something is there that heard the bell.
                float want = Shut ? 0 : Inside || Down ? 1 : (.17f + .60f * shake) * Mathf.Clamp01(shake * 5);
                show = Mathf.MoveTowards(show, want, dt / (Shut ? 2.5f : shake > 0 && !low && want > show ? 1.1f : want > show || shake > 0 ? 1.8f : 4));
                foreach (var r in new[] { sheetDraw, hemDraw }) if (r && r.enabled != show > 0) r.enabled = show > 0;
                within = Mathf.MoveTowards(within, Inside && !Shut ? 1 : 0, dt / (Inside ? 1.6f : .8f));
                invite = Mathf.MoveTowards(invite, Down && !Shut && touched ? Inside ? .25f : 1 : 0, dt / 1.2f);
                float reach = Mathf.Lerp(Down ? 52 : 40, 420, within * within);
                float flare = Mathf.Max(Flare, Finale < 40 ? Mathf.SmoothStep(1, 0, (Finale - 30) / 10) : 0), smooth = Mathf.SmoothStep(0, 1, lift);
                foreach (var m in new[] { sheet, hem, great })
                {
                    if (!m || !m.HasProperty(LiftId)) continue;
                    m.SetFloat(LiftId, smooth); m.SetFloat(ShowId, show * (m == great ? within : 1)); m.SetFloat("_Reach", reach); m.SetFloat(ShakeId, shake); m.SetFloat(FlareId, flare);
                }
                if (sheet && sheet.HasProperty("_Invite")) sheet.SetFloat("_Invite", invite);
                var eye = Camera.main ? Local(Camera.main.transform.position) : Vector3.zero;
                if (cloud && cloud.HasProperty(ShowId)) cloud.SetFloat(ShowId, within);
                // Whoever comes over the tops of the mountains sees what is behind them.
                if (vale && vale.HasProperty(ShowId)) { vale.SetFloat(ShowId, within * Mathf.SmoothStep(0, 1, (eye.y - 3.5f) / 9)); vale.SetFloat(FlareId, flare); }
                foreach (var r in upper) if (r && r.enabled != within > 0) r.enabled = within > 0;
                if (within > 0 && (eye - sortedFor).sqrMagnitude > .8f && Time.frameCount % 6 == 0) { sortedFor = eye; HighRoadArt.Sorted(art.Heaps, order2, art.Tops, eye); cloudMesh.SetTriangles(order2, 0, false); }
                laid = Mathf.MoveTowards(laid, low && !Shut && touched ? 1 : 0, dt / (low ? .3f : 3));
                if (pool)
                {
                    bool on = laid > 0 && show > .01f; if (pool.enabled != on) pool.enabled = on;
                    if (on)
                    {
                        float age = Mathf.Clamp01((now - touchedAt) / 2.4f); for (int i = 0; i < poolTint.Count; i++) { var c = poolTint[i]; c.a = age; poolTint[i] = c; }
                        poolMesh.SetColors(poolTint); poolPaint.SetFloat(ShowId, laid * show * (Inside ? .7f : 1));
                    }
                }
                Herd(dt);
            }

            // ---- the herd on the cloud: two graze there and look up at whoever comes; three run through the air about it, and one of them
            // goes along with a guest on the last of the road
            sealed class Stag { internal Transform T; internal MeshRenderer R; internal MaterialPropertyBlock B = new(); internal Vector3 At, From, To, Speed; internal float Yaw, Phase, Gait, Neck, Look, Joy, Leap = -1, Size, Number; internal bool Grazes; internal int Perch; internal readonly Vector3[] Trail = new Vector3[16]; internal float TrailAt; internal int Mark; }
            readonly List<Stag> herd = new();
            readonly List<Vector3> perches = new();
            bool herdShown;
            void Reindeer()
            {
                var pad = Plan.Pads[0]; var mesh = Take(art.Deer);
                float Road(Vector3 at) { float best = 99; foreach (var q in Plan.Samples) if (q.w > 0 && Mathf.Abs(q.y - pad.y) < 2.2f) best = Mathf.Min(best, new Vector2(q.x - at.x, q.z - at.z).magnitude); return best; }
                // Where they stand: well away from the way over the cloud, and from one another.
                for (float r = 5.4f; r >= 3 && perches.Count < 4; r -= .6f) for (int i = 0; i < 24 && perches.Count < 4; i++)
                {
                    float a = i * Mathf.PI / 12 + .13f; var at = (Vector3)pad + new Vector3(r * Mathf.Sin(a), -.04f, r * Mathf.Cos(a)); if (Road(at) < 2.9f) continue;
                    // (The road's way over the cloud has no samples on it: from where it comes in to where it goes out.)
                    var p = (Vector3)Plan.Samples[363]; var q = (Vector3)Plan.Samples[365]; var d = q - p; d.y = 0; var o = at - p; o.y = 0; float u = Mathf.Clamp01(Vector3.Dot(o, d) / Mathf.Max(d.sqrMagnitude, .01f)); if ((o - d * u).magnitude < 2.6f) continue;
                    bool free = true; foreach (var e in perches) free &= (e - at).magnitude > 3.6f; if (free) perches.Add(at);
                }
                for (int i = 0; i < 5; i++)
                {
                    bool grazes = i < 2 && perches.Count > i; var r = Put("Night reindeer", root, mesh, coat); float size = new[] { 1.12f, .98f, 1.18f, 1.05f, .86f }[i];
                    herd.Add(new Stag { T = r.transform, R = r, Size = size, Number = i, Grazes = grazes, Perch = i, At = grazes ? perches[i] : (Vector3)pad + Vector3.up * 3, Yaw = i * 77, Phase = i * 1.9f }); r.transform.localScale = Vector3.one * size;
                    if (grazes) r.transform.localPosition = perches[i];
                }
                herdShown = true;
            }
            Walker Nearest(Vector3 at, out float far) { Walker best = null; far = 99; foreach (var w in walkers.Values) { float d = (w.At - at).magnitude; if (d < far) { far = d; best = w; } } return best; }
            void Herd(float dt)
            {
                bool there = within > 0 && !Shut; if (there != herdShown) { herdShown = there; foreach (var s in herd) if (s.R) s.R.enabled = there; }
                if (!there || !coat) return; coat.SetFloat(ShowId, within);
                var pad = (Vector3)Plan.Pads[0]; float t = Time.time; walkers.TryGetValue(CabaretNetwork.Actor, out var me);
                foreach (var s in herd)
                {
                    float gait, neck = 0, look = 0, joy = 0, yaw = s.Yaw; var was = s.At;
                    if (s.Grazes)
                    {
                        var who = Nearest(s.At, out float far); joy = Mathf.Clamp01(1.25f - far / 5); gait = 0;
                        if (s.Leap < 0 && far < 1.45f)
                        {
                            // Too close: up and over to another place, the one farthest from everybody.
                            int best = -1; float most = 2; for (int k = 0; k < perches.Count; k++) { bool taken = false; foreach (var e in herd) taken |= e.Grazes && e.Perch == k; if (taken) continue; Nearest(perches[k], out float free); if (free > most) { most = free; best = k; } }
                            if (best >= 0) { s.Leap = 0; s.From = s.At; s.To = perches[best]; s.Perch = best; Say("bells", CabaretPlugin.Origin + s.At, .30f, .95f + .1f * s.Number, false, 26); }
                        }
                        if (s.Leap >= 0)
                        {
                            s.Leap += dt / 2.3f; float u = Mathf.Clamp01(s.Leap), k = u * u * (3 - 2 * u); s.At = Vector3.Lerp(s.From, s.To, k) + Vector3.up * (2.3f * 4 * k * (1 - k)); gait = Mathf.Clamp01(Mathf.Min(u, 1 - u) * 6); var d = s.To - s.From; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; joy = 1;
                            if (u >= 1) { s.Leap = -1; Burst(s.To + Vector3.up * .1f, .7f, 14); }
                        }
                        else if (who != null && far < 8.5f)
                        {
                            var d = who.At - s.At; float to = Mathf.DeltaAngle(s.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); look = Mathf.Clamp(to * Mathf.Deg2Rad, -1.15f, 1.15f); if (Mathf.Abs(to) > 75) yaw = s.Yaw + Mathf.Sign(to) * (Mathf.Abs(to) - 60);
                            // One who stands still beside it is greeted with a nod.
                            neck = far < 2.8f ? .30f + .22f * Mathf.Sin(t * 1.4f) : -.06f;
                        }
                        else { float graze = Mathf.PerlinNoise(t * .11f + s.Number * 9, .5f); neck = Mathf.SmoothStep(0, 1.25f, (graze - .38f) / .16f) + .05f * Mathf.Sin(t * 1.9f + s.Number); look = .5f * (Mathf.PerlinNoise(t * .17f, s.Number * 5) - .5f); }
                    }
                    else
                    {
                        float a = t * .20f - (s.Number - 2) * .50f, r = 10.6f + .8f * Mathf.Sin(a * 3 + s.Number); var to = pad + new Vector3(r * Mathf.Sin(a), 2.3f + 1.2f * Mathf.Sin(a * 2 + .5f) + .5f * (s.Number - 3), r * Mathf.Cos(a));
                        if (s.Number == 2 && Inside && me != null && me.Canopy <= 0 && (me.At - pad).magnitude is > 9.5f and < 38 && (me.At - (Vector3)Plan.Pads[1]).magnitude > 11 && me.At.y > 22)
                        {
                            // Beside the road and a little before them, where they can see it.
                            var way = me.Heading; var side = new Vector3(way.z, 0, -way.x); if (Vector3.Dot(side, pad - me.At) < 0) side = -side; to = me.At + side * 4.6f + way * 4.2f + Vector3.up * (.5f + .35f * Mathf.Sin(t * 1.1f)); joy = .8f;
                        }
                        if ((s.At - to).sqrMagnitude > 90 * 90) s.At = to; else s.At = Vector3.SmoothDamp(s.At, to, ref s.Speed, .9f, 12, dt);
                        gait = 1; var v = s.At - was; v.y *= .6f; if (new Vector2(v.x, v.z).sqrMagnitude > 1e-7f) yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                        if (t > s.TrailAt) { s.TrailAt = t + .11f; s.Trail[s.Mark++ % s.Trail.Length] = s.At + Vector3.up * (.25f * s.Size); }
                    }
                    float turn = Mathf.DeltaAngle(s.Yaw, yaw); s.Yaw += turn * (1 - Mathf.Exp(-dt * (s.Grazes && s.Leap < 0 ? 1.6f : 5))); s.Gait = Mathf.MoveTowards(s.Gait, gait, dt * 2.5f); s.Phase += dt * 7.4f * Mathf.Max(s.Gait, .001f);
                    float ease = 1 - Mathf.Exp(-dt * 2.4f); s.Neck += (neck - s.Neck) * ease; s.Look += (look - s.Look) * ease; s.Joy += (joy - s.Joy) * ease;
                    float climb = dt > 0 ? Mathf.Clamp((s.At.y - was.y) / dt * 5, -22, 22) * s.Gait : 0; s.T.localPosition = s.At; s.T.localRotation = Quaternion.Euler(-climb, s.Yaw, Mathf.Clamp(-turn * .5f, -16, 16) * s.Gait);
                    s.B.SetFloat(GaitId, s.Gait); s.B.SetFloat(PhaseId, s.Phase); s.B.SetFloat(NeckId, s.Neck); s.B.SetFloat(LookId, s.Look); s.B.SetFloat(JoyId, s.Joy); s.R.SetPropertyBlock(s.B);
                }
            }
            /// What the runners leave behind them in the air.
            void Dust()
            {
                foreach (var s in herd) if (!s.Grazes) for (int i = 0; i < s.Trail.Length; i++) { int age = (s.Mark - 1 - i) % s.Trail.Length; if (s.Mark <= i) break; if (age < 0) age += s.Trail.Length; var p = s.Trail[age]; float k = 1 - i / (float)s.Trail.Length; Glow(p + new Vector3(.18f * Mathf.Sin(age * 9), -.02f * i, .18f * Mathf.Cos(age * 7)), .05f + .09f * k, new Color(.70f, .95f, 1) * (1.0f * k * within), 1); }
            }
            void ClearLook() { herd.Clear(); perches.Clear(); upper.Clear(); art = null; sheet = hem = great = cloud = vale = coat = drawPaint = poolPaint = null; cloudMesh = poolMesh = null; pool = sheetDraw = hemDraw = null; laid = 0; sortedFor = Vector3.zero; invite = 0; }
        }
    }
}
