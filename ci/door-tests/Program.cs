// dotnet run -c Release --project ci/door-tests       the bar's swinging doors: pushed open, swinging through, falling shut
using System;
using System.Collections.Generic;
using System.Linq;
using StarlightCabaret;

int checks = 0; void Check(bool ok, string what) { checks++; if (!ok) throw new InvalidOperationException(what); }
float Deg(float a) => a * 180 / MathF.PI;
// The hall's door as it hangs: two wings of .896 m in an opening of 1.8 m, into the bar is +x.
BarSwing[] Hall() => new[] { new BarSwing((0, .9f), (0, -1), (1, 0), .896f, 14, 2.2f, 100, 82), new BarSwing((0, -.9f), (0, 1), (1, 0), .896f, 14, 2.2f, 100, 82) };
// Somebody walks along x at `speed`, `z` beside the middle; the pictures come `fps` a second. Gives the first wing's angle over time.
List<(float t, float a, float b, float x)> Walk(BarSwing[] w, float speed, float z, float fps, float secs, float from = -2, Func<float, float> way = null)
{
    var all = new List<(float, float, float, float)>(); float left = 0, was = from; for (float t = 0; t < secs; t += 1 / fps) { float x = way != null ? way(t) : from + speed * t; BarSwing.Frame(w, new List<BarSwing.Body> { new() { Id = 1, X0 = was, Z0 = z, X1 = x, Z1 = z, R = .24f } }, 1 / fps, ref left); was = x; all.Add((t, Deg(w[0].Angle), Deg(w[1].Angle), x)); } return all;
}
string Swings(List<(float t, float a, float b, float x)> l) { var s = new List<string>(); for (int k = 1; k + 1 < l.Count; k++) if (Math.Abs(l[k].a) > .4f && (l[k].a - l[k - 1].a) * (l[k + 1].a - l[k].a) <= 0 && Math.Abs(l[k].a) > Math.Abs(l[k - 1].a) - .001f) s.Add(l[k].a.ToString("0")); return string.Join(", ", s.Distinct()); }
float RestsAt(List<(float t, float a, float b, float x)> l) { for (int k = l.Count - 1; k >= 0; k--) if (l[k].a != 0 || l[k].b != 0) return l[k].t; return 0; }
foreach (var (name, speed) in new[] { ("strolling", 1.2f), ("walking", 2.2f), ("running", 5f) })
{
    var l = Walk(Hall(), speed, 0, 60, 9); float top = l.Max(q => q.a), through = l.First(q => q.x > .75f).t; Check(top > 25 && top <= 100, name + " opens to " + top); Check(l.All(q => Math.Abs(q.a - q.b) < .5f), "through the middle both wings alike"); Check(l.Min(q => q.a) < -2, name + ": swings through to the other side"); Check(l[^1].a == 0, name + ": shut at last");
    Console.WriteLine($"{name} ({speed} m/s): opens to {top:0} degrees, turning points {Swings(l)}; at rest {RestsAt(l) - through:0.0} s after he is through");
    foreach (float fps in new[] { 15f, 30f, 144f }) { var m = Walk(Hall(), speed, 0, fps, 9); Check(Math.Abs(m.Max(q => q.a) - top) < 6, $"{name} at {fps} pictures a second opens to {m.Max(q => q.a)}, not {top}"); Check(m[^1].a == 0, "shut at last"); }
    var back = Walk(Hall(), speed, 0, 60, 9, 2, t => 2 - speed * t); Check(back.Min(q => q.a) < -25, name + " outwards opens it outwards"); Check(back[^1].a == 0, "shut at last");
}
Check(Walk(Hall(), 2.2f, 0, 60, 9).Max(q => q.a) < Walk(Hall(), 5, 0, 60, 9).Max(q => q.a) - 10, "who runs throws it open further");
// Never through him: at every moment the wing keeps its distance from the body.
foreach (float z in new[] { 0f, .3f, .55f, -.45f }) foreach (float speed in new[] { .8f, 2.2f, 5f })
{
    var w = Hall(); foreach (var q in Walk(w, speed, z, 30, 6)) foreach (var (a, h) in new[] { (q.a, .9f), (q.b, -.9f) })
    {
        float r = a / 180 * MathF.PI, ex = MathF.Sin(r), ez = -MathF.Sign(h) * MathF.Cos(r), px = q.x, pz = z - h, along = Math.Clamp(px * ex + pz * ez, 0, .896f), d = MathF.Sqrt(MathF.Pow(px - along * ex, 2) + MathF.Pow(pz - along * ez, 2)); Check(d > .24f - .03f || Math.Abs(a) > 81, $"a wing cuts him: {d:0.000} m at x {q.x:0.00}, z {z}, {a:0} degrees, {speed} m/s");
    }
}
// Who stands in the doorway keeps it open on him, and it is quiet; when he goes it falls shut.
{ var w = Hall(); var l = Walk(w, 0, 0, 60, 12, -2, t => t < 1.2f ? -2 + 2 * t : t < 7 ? .4f : .4f + 2 * (t - 7)); var stands = l.Where(q => q.t > 4 && q.t < 6.9f).ToList(); Check(stands.Min(q => q.a) > 15 && stands.Max(q => q.a) - stands.Min(q => q.a) < .05f, "it rests on him: " + stands.Min(q => q.a) + " to " + stands.Max(q => q.a)); Check(l[^1].a == 0, "and falls shut behind him"); Console.WriteLine($"on somebody who stands in the doorway it rests at {stands[0].a:0} degrees"); }
// Two who meet from both sides at one wing: it stands still between them.
{ var w = Hall(); float left = 0, was = 0; bool calm = true; float x0 = -2, x1 = 2; for (float t = 0; t < 5; t += 1 / 60f) { float p = Math.Min(-.25f, -2 + 1.5f * t), q = Math.Max(.25f, 2 - 1.5f * t); BarSwing.Frame(w, new List<BarSwing.Body> { new() { Id = 1, X0 = x0, Z0 = .3f, X1 = p, Z1 = .3f, R = .24f }, new() { Id = 2, X0 = x1, Z0 = .3f, X1 = q, Z1 = .3f, R = .24f } }, 1 / 60f, ref left); x0 = p; x1 = q; if (t > 2.5f) calm &= Math.Abs(w[0].Angle - was) < .002f; was = w[0].Angle; } Check(calm, "between two it does not tremble"); }
// A crowd walking about: always a number, always within its limits.
{ var r = new Random(5); var w = Hall(); float left = 0; var at = Enumerable.Range(0, 20).Select(_ => (x: (float)r.NextDouble() * 4 - 2, z: (float)r.NextDouble() * 1.4f - .7f)).ToArray(); for (int f = 0; f < 20000; f++) { var b = new List<BarSwing.Body>(); for (int k = 0; k < at.Length; k++) { var o = at[k]; at[k] = (Math.Clamp(o.x + ((float)r.NextDouble() - .5f) * .2f, -2, 2), Math.Clamp(o.z + ((float)r.NextDouble() - .5f) * .2f, -.7f, .7f)); b.Add(new() { Id = k, X0 = o.x, Z0 = o.z, X1 = at[k].x, Z1 = at[k].z, R = .24f }); } BarSwing.Frame(w, b, 1 / 30f, ref left); foreach (var one in w) Check(float.IsFinite(one.Angle) && Deg(one.Angle) <= 100.01f && Deg(one.Angle) >= -82.01f, "within its limits: " + Deg(one.Angle)); } }
var watch = System.Diagnostics.Stopwatch.StartNew(); { var w = Hall(); float left = 0; var b = Enumerable.Range(0, 60).Select(k => new BarSwing.Body { Id = k, X0 = 1, X1 = 1.02f, Z0 = k * .01f, Z1 = k * .01f, R = .24f }).ToList(); for (int f = 0; f < 1000; f++) BarSwing.Frame(w, b, 1 / 60f, ref left); } Console.WriteLine($"{checks} checks passed; two wings with sixty about them take {watch.Elapsed.TotalMilliseconds / 1000:0.000} ms a frame");
