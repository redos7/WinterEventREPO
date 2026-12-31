using System; using System.Collections.Generic; using System.IO; using System.Linq; using Newtonsoft.Json.Linq; using UnityEngine;
namespace StarlightCabaret
{
    static class Bench
    {
        static FoxBody Skeleton(string file)
        {
            var l = File.ReadAllLines(file).Select(x => x.Split(' ')).ToArray(); return new FoxBody(l.Select(x => x[0]).ToArray(), l.Select(x => int.Parse(x[1])).ToArray(), l.Select(x => new Vector3(float.Parse(x[2]), float.Parse(x[3]), float.Parse(x[4]))).ToArray());
        }
        static Vector2 V2(JToken t) => new Vector2((float)t[0], (float)t[1]);
        internal static FoxPlan Plan(JToken j, long id)
        {
            var p = new FoxPlan { Id = id, Act = (string)j["act"], Start = (double?)j["start"] ?? 0, Turn = (float?)j["turn"] ?? 0, Span = (float?)j["span"] ?? 3, Side = (float?)j["side"] ?? 1, Beat = (float?)j["beat"] ?? .5f, High = (float?)j["high"] ?? 0 };
            if (j["yaw"] != null) { p.YawFrom = (float)j["yaw"][0]; p.YawTo = (float)j["yaw"][1]; } if (j["from"] != null) p.From = V2(j["from"]); p.To = j["to"] != null ? V2(j["to"]) : p.From;
            if (j["way"] is JArray w) { var pts = w.Select(V2).ToList(); p.From = pts[0]; p.Way = new FoxWay(pts, FoxGait.Of(p.Act), (float)j["v"][0], (float)j["v"][1], (float)j["v"][2], (float?)j["phase"] ?? 0); }
            return p;
        }
        static readonly string[] Acts = { "stand", "paw", "sit", "lie", "curl", "sniff", "listen", "crouch", "dig", "bury", "shake", "roll", "stretch", "yawn", "shame", "bow", "sing", "reach", "eat", "pet", "snap", "tilt", "gift", "lick", "scratch", "hop", "slip", "chase", "leap" };
        static List<FoxPlan> Chain(int seed, int n)
        {
            var r = new System.Random(seed); float R(float x, float y) => x + (y - x) * (float)r.NextDouble(); var l = new List<FoxPlan>(); Vector2 at = Vector2.zero; float yaw = 0, v = 0, phase = 0; double t = 0; string next = null;
            for (int i = 0; i < n; i++)
            {
                var p = new FoxPlan { Id = i + 1, Start = t, From = at, To = at, YawFrom = yaw, YawTo = yaw, Side = r.Next(2) == 0 ? -1 : 1, Beat = R(0, 1) }; bool go = next == null && (v > .1f || r.Next(5) < 2); Vector2 Dir(float y) => new Vector2(Mathf.Sin(y * Mathf.Deg2Rad), Mathf.Cos(y * Mathf.Deg2Rad));
                if (go)
                {
                    var g = new[] { FoxGait.Walk, FoxGait.Trot, FoxGait.Run, FoxGait.Bound, FoxGait.Slink, FoxGait.Stalk }[r.Next(6)]; var pts = new List<Vector2> { at }; float y = yaw + (v > .1f ? 0 : R(-150, 150)); if (v > .1f) pts.Add(at + Dir(yaw) * (.25f + .16f * v)); int k = r.Next(1, 5); for (int q = 0; q < k; q++) { if (q > 0 || v > .1f) y += R(-75, 75); pts.Add(pts[^1] + Dir(y) * R(.8f, 3.5f)); }
                    bool on = r.Next(3) == 0 && i < n - 1; float leave = on ? .6f * Mathf.Min(g.Speed, 1.9f) : 0; p.Act = g.Name; p.Way = new FoxWay(pts, g, Mathf.Min(v, g.Speed * 1.4f), g.Speed * R(.93f, 1.07f), leave, phase); if (v <= .1f) { float d = Mathf.DeltaAngle(yaw, Mathf.Atan2(pts[1].x - pts[0].x, pts[1].y - pts[0].y) * Mathf.Rad2Deg); p.Turn = Mathf.Abs(d) < 5 ? 0 : .12f + Mathf.Abs(d) / 190; p.YawTo = yaw + d; }
                    p.At(p.Seconds + 1, out at, out yaw, out _, out _, out _); v = leave; phase = p.Way.Phase(p.Way.Seconds) % 1;
                }
                else
                {
                    p.Act = next ?? Acts[r.Next(Acts.Length)]; next = null; v = 0; phase = 0; p.Span = R(1.6f, 4.2f); if (p.Act == "leap") { p.Span = .84f; p.High = .8f; p.To = at + Dir(yaw) * 1.6f; next = "dive"; } else if (p.Act == "hop") { p.Span = .34f; p.High = .19f; p.To = at - Dir(yaw) * .5f; } else if (p.Act == "slip") { p.Span = 1.4f; p.To = at + Dir(yaw) * 1.5f; } else if (p.Act == "dive") next = "out"; else if (p.Act == "out") p.Span = 3.8f; else if (p.Act == "chase") { p.Turn = 2.2f; p.Span = .3f; p.YawTo = yaw + 520 * p.Side; } else if (r.Next(2) == 0) { float d = R(-160, 160); p.YawTo = yaw + d; p.Turn = .12f + Mathf.Abs(d) / 190; }
                    yaw = p.YawTo; at = p.To;
                }
                l.Add(p); t += p.Seconds;
            }
            return l;
        }
        static int Check(string skel)
        {
            int bad = 0, dumps = 0, spins = 0; void Say(bool ok, string text) { Console.WriteLine((ok ? "PASS " : "FAIL ") + text); if (!ok) bad++; }
            var chain = Chain(11, 300); double end = chain[^1].Start + chain[^1].Seconds; var grounds = new (string, Func<float, float, float>)[] { ("level", (x, z) => 0), ("slope", (x, z) => .22f * x - .12f * z), ("steps", (x, z) => .09f * Mathf.Floor(z / 3.3f) + .05f * Mathf.Floor(x / 2.7f)), ("snow", (x, z) => .05f * Mathf.Sin(x * 2.1f) + .06f * Mathf.Sin(z * 1.7f)) };
            foreach (var (name, ground) in grounds)
            {
                var body = Skeleton(skel); var rig = new FoxRig(body) { Ground = ground }; float dt = 1 / 60f; int k = 0; var last = new Vector3[body.Names.Length]; var was = new Vector3[body.Names.Length]; var turned = new Quaternion[body.Names.Length]; bool first = true; float fast = 0, spin = 0, off = 0, slide = 0; string fastAt = "", spinAt = "", offAt = "", slideAt = ""; var fell = new bool[4]; bool nan = false; long steps = 0, over = 0, lifted = 0;
                for (double t = 0; t < end; t += dt)
                {
                    while (k + 1 < chain.Count && chain[k + 1].Start <= t) k++; var p = chain[k]; float own = (float)(t - p.Start); rig.Step(p, own, (float)t, dt, Mathf.Repeat((float)t, 9) < 5 ? new Vector3(rig.Place.x + 3 * Mathf.Sin((float)t * .4f), 1, rig.Place.z + 3 * Mathf.Cos((float)t * .4f)) : (Vector3?)null);
                    for (int b = 0; b < last.Length; b++) { var q = body.P[b]; if (float.IsNaN(q.x + q.y + q.z + body.G[b].w)) nan = true; if (!first) { float v = (q - last[b]).magnitude / dt, w = Quaternion.Angle(body.G[b], turned[b]) / dt; bool far = body.Names[b].StartsWith("Tail") || body.Names[b].StartsWith("Whisk"); if (!far && v > 14 && dumps++ < 4) Console.WriteLine($"  fast {body.Names[b]} {v:F1} plan {p.Act} own {own:F3} turn {p.Turn:F2} v {p.Way?.SpeedAt(0):F2} from {last[b]} to {q} soles {rig.Soles[0]} {rig.Soles[1]} {rig.Soles[2]} {rig.Soles[3]} down {rig.Down(0)} {rig.Down(1)} {rig.Down(2)} {rig.Down(3)} lead {string.Join(" ", p.Way == null ? new string[0] : p.Way.Feet.Select(z => z.Count > 0 ? z[0].On.ToString("F2") + "/" + z[0].Off.ToString("F2") + "@" + z[0].At : "-"))}"); if (w > 6000 && spins++ < 6) Console.WriteLine($"  spin {body.Names[b]} {w:F0} plan {p.Act} own {own:F3} air {rig.Shown[FoxPose.Air]:F2} rel {rig.Shown[FoxPose.Rel]:F2} hip {body.P[body.Bone(body.Names[b][^1] == 'L' ? (body.Names[b].StartsWith("Th") || body.Names[b].StartsWith("Sh") ? "ThighL" : "ArmL") : (body.Names[b].StartsWith("Th") || body.Names[b].StartsWith("Sh") ? "ThighR" : "ArmR"))]} joint {q} was {last[b]}"); if (!far && v > fast) { fast = v; fastAt = $"{body.Names[b]} {(k > 0 ? chain[k - 1].Act : "")}>{p.Act} {own:F2}s"; } if (w > spin && q.y > ground(q.x, q.z) - .04f && !body.Names[b].StartsWith("Lid") && !body.Names[b].StartsWith("Bell") && !body.Names[b].StartsWith("Ear")) { spin = w; spinAt = $"{body.Names[b]} {(k > 0 ? chain[k - 1].Act : "")}>{p.Act} {own:F2}s"; } } last[b] = q; turned[b] = body.G[b]; }
                    if (Environment.GetEnvironmentVariable("TRACE") is string tr && name == "level" && k > 0 && (chain[k - 1].Act + ">" + p.Act == tr && own < .05f || p.Act == tr.Split('>')[0] && k + 1 < chain.Count && chain[k + 1].Act == tr.Split('>')[1] && p.Seconds - own < .05f)) Console.WriteLine($"  TRACE {p.Act} {own:F3} yaw {rig.Yaw:F1} hipT {rig.Shown[FoxPose.HipT]:F1} hipP {rig.Shown[FoxPose.HipP]:F1} air {rig.Shown[FoxPose.Air]:F2} hip {body.P[body.Hips]} foot3 sole {rig.Feet[3].Sole} pitch {rig.Feet[3].Pitch:F0} yaw {rig.Feet[3].Yaw:F0} grip {rig.Feet[3].Grip:F2} knee {body.P[body.Bone("ShinR")]} hock {body.P[body.Bone("HockR")]}");
                    for (int i = 0; i < 4; i++) { var paw = body.P[body.PawBone(i)]; bool still = rig.Down(i) && rig.Shown[FoxPose.Air] < .05f && rig.Shown[FoxPose.Rel] < .3f && rig.Shown[FoxPose.Tuck] < .02f; if (still && fell[i]) { steps++; float s = new Vector2(paw.x - was[i].x, paw.z - was[i].z).magnitude; if (s > .006f) over++; if (s > .08f && dumps++ < 3) { Console.WriteLine($"  jump {s:F3} leg {i} plan {p.Act} own {own:F3} turn {p.Turn:F2} sec {p.Seconds:F2} v {p.Way?.SpeedAt(0):F2}->{p.Way?.SpeedAt(9999):F2} from {was[i]} to {paw} place {rig.Place}"); if (p.Way != null) foreach (var q in p.Way.Feet[i].Take(5)) Console.WriteLine($"    on {q.On:F3} off {q.Off:F3} at {q.At}"); } if (s > slide) { slide = s; slideAt = $"leg {i} {(k > 0 ? chain[k - 1].Act : "")}>{p.Act} {own:F2}s"; } float y = Mathf.Abs(paw.y - .030f - (rig.Soles[i].y)); if (y > .03f) lifted++; if (y > off) { off = y; offAt = $"leg {i} {p.Act} {own:F2}s"; } } was[i] = paw; fell[i] = still; }
                    first = false;
                }
                Say(!nan, $"{name}: every joint is somewhere"); Say(fast < 16, $"{name}: fastest joint {fast:F1} m/s ({fastAt})"); Say(spin < 6500, $"{name}: fastest turn {spin:F0} deg/s ({spinAt})"); Say(over < steps * .002f && slide < .06f, $"{name}: a standing paw moves {slide * 1000:F1} mm in a frame at worst ({slideAt}); more than 6 mm in {over} of {steps} frames"); Say(lifted < steps * .008f && off < .16f, $"{name}: a standing paw is more than 3 cm off the ground in {100.0 * lifted / steps:F2} of 100 frames, {off * 1000:F0} mm at worst ({offAt})");
            }
            // The same moment looks the same at any frame rate.
            var looks = new List<Vector3[]>(); foreach (int fps in new[] { 30, 60, 144 }) { var body = Skeleton(skel); var rig = new FoxRig(body); var short_ = chain.Take(60).ToList(); int k = 0; var all = new List<Vector3>(); int n = (int)((short_[^1].Start) * fps); double nextLook = .5; for (int f = 0; f < n; f++) { double t = f / (double)fps; while (k + 1 < short_.Count && short_[k + 1].Start <= t) k++; rig.Step(short_[k], (float)(t - short_[k].Start), (float)t, 1f / fps, null); if (t >= nextLook) { nextLook += .5; foreach (var b in new[] { body.Hips, body.Chest, body.Head, body.PawBone(0), body.PawBone(3), body.Tail[3] }) all.Add(body.P[b]); } } looks.Add(all.ToArray()); }
            foreach (int j in new[] { 0, 2 }) { int n = Math.Min(looks[1].Length, looks[j].Length); var d = Enumerable.Range(0, n).Select(i => (looks[j][i] - looks[1][i]).magnitude).OrderBy(x => x).ToArray(); Say(d[(int)(n * .95)] < .07f, $"{(j == 0 ? 30 : 144)} frames against 60: middle {d[n / 2] * 1000:F1} mm, 95 of 100 under {d[(int)(n * .95)] * 1000:F1} mm (a frame at 30 is 33 ms late)"); }
            Console.WriteLine(bad == 0 ? "ALL PASS" : bad + " FAILED"); return bad == 0 ? 0 : 1;
        }
        static int Main(string[] a)
        {
            if (a[0] == "numbers")
            {
                var w = new FoxWay(new[] { new Vector2(0, 0), new Vector2(2, 1), new Vector2(2.5f, 4), new Vector2(-1, 5.2f) }, FoxGait.Trot, .4f, 1.9f, .6f, .25f); var l = new List<float>(); foreach (var t in new[] { .5f, 1.3f, 2.6f, 4f }) { float s = w.Gone(t); var p = w.At(s); l.AddRange(new[] { s, p.x, p.y, w.Phase(t) }); }
                l.Add(w.Length); l.Add(w.Seconds); Console.WriteLine(string.Join(" ", l.Select(v => v.ToString("F5")))); return 0;
            }
            var body = Skeleton(a[1]);
            if (a[0] == "check") return Check(a[1]);
            if (a[0] == "film")
            {
                var j = JObject.Parse(File.ReadAllText(a[2])); float fps = (float?)j["fps"] ?? 30, from = (float?)j["t0"] ?? 0, to = (float)j["t1"]; int sub = (int?)j["sub"] ?? 4; var made = new List<FoxPlan>(); foreach (var x in j["plans"]) { var before = made.Count > 0 ? made[^1].Way : null; if (before != null && x["way"] != null) x["phase"] = before.Phase(before.Seconds) % 1; made.Add(Plan(x, made.Count + 1)); } var plans = made.ToArray(); double chain = 0; float phase = 0;
                foreach (var p in plans) if (p.Start < 0) { p.Start = chain; chain += p.Seconds; } else chain = p.Start + p.Seconds;
                var looks = (j["looks"] as JArray)?.ToArray() ?? new JToken[0]; var rig = new FoxRig(body); if (j["mood"] is JObject mo) { float M(string q) => (float?)mo[q] ?? 0; rig.Curious = M("curious"); rig.Playful = M("playful"); rig.Wary = M("wary"); rig.Sleepy = M("sleepy"); rig.Cheeky = M("cheeky"); rig.Content = M("content"); } if (j["slope"] != null) { float k = (float)j["slope"]; rig.Ground = (x, z) => k * z; } if (j["step"] != null) rig.Ground = (x, z) => z > (float)j["step"][0] ? (float)j["step"][1] : 0;
                using var o = new BinaryWriter(File.Create(a[3])); int n = body.Names.Length; float dt = 1 / (fps * sub), worst = 0, slide = 0, sum = 0; int count = 0; string at = ""; var was = new Vector3[4]; var pawWas = new Vector3[4]; var fell = new bool[4]; var log = new List<string>();
                for (int f = 0; ; f++)
                {
                    float t = f * dt; if (t > to) break; var plan = plans[0]; foreach (var p in plans) if (p.Start <= t + 1e-5) plan = p; Vector3? look = null; foreach (var l in looks) if (t >= (float)l["t0"] && t < (float)l["t1"]) look = new Vector3((float)l["at"][0], (float)l["at"][1], (float)l["at"][2]);
                    float own = (float)(t - plan.Start); rig.Step(plan, Mathf.Min(own, plan.Seconds), t + 20, dt, look);
                    if (body.Overreach > worst) { worst = body.Overreach; int L = Array.IndexOf(new[]{"ArmL","ArmR","ThighL","ThighR"}, body.Names[body.Over]); var hp = body.P[body.Over]; at = $"{plan.Act} {own:F2}s {body.Names[body.Over]} down {rig.Down(Math.Max(0,L))} foot-hip {(rig.Soles[Math.Max(0,L)]-hp).ToString()}"; }
                    for (int i = 0; i < 4; i++) { var paw = body.P[body.PawBone(i)]; if (rig.Down(i) && fell[i] && rig.Shown[FoxPose.Air] < .1f) { var d = paw - pawWas[i]; float v = d.magnitude; if (v > slide) { slide = v; log.Add($"slide {v * 1000:F1} mm leg {i} {plan.Act} {own:F2}s"); } sum += v; count++; } pawWas[i] = paw; fell[i] = rig.Down(i); }
                    if (f % sub != 0 || t < from) continue; o.Write(n); for (int b = 0; b < n; b++) { o.Write(body.G[b].x); o.Write(body.G[b].y); o.Write(body.G[b].z); o.Write(body.G[b].w); o.Write(body.P[b].x); o.Write(body.P[b].y); o.Write(body.P[b].z); } for (int i = 0; i < 4; i++) { o.Write(rig.Soles[i].x); o.Write(rig.Soles[i].y); o.Write(rig.Soles[i].z); o.Write(rig.Down(i) ? 1f : 0f); }
                }
                Console.WriteLine($"overreach {worst * 1000:F1} mm at {at}; paw drift while down: worst step {slide * 1000:F2} mm, mean {sum / Math.Max(1, count) * 1000:F3} mm a frame of {dt * 1000:F0} ms; seconds {string.Join(" ", plans.Select(p => p.Act + ":" + p.Seconds.ToString("F2")))}"); foreach (var l in log.TakeLast(4)) Console.WriteLine(l);
            }
            return 0;
        }
    }
}
