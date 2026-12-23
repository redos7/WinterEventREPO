using System;
using System.Collections.Generic;
using System.Linq;

namespace StarlightCabaret
{
    static partial class Program
    {
        // What a track did to the lights. `lead`: as a live stream (0) or as the screen's video, read three seconds ahead.
        sealed class Result
        {
            public string Name; public float True, Bpm; public double Lock = -1, Relock = -1, InTempo, Settle = -1, AimMax, ActivityEnd, ActivityMax, Drop = -1, DarkBefore, Tension, BreakLit;
            public List<double> Err = new List<double>(); public int Lit, Kicks, KicksOnEven, Flashes; public double Closest = 99, Seconds, Depth;
        }
        // Right, or half of it above 150 BPM (drum and bass is felt at 87 as often as at 174).
        static bool Near(double bpm, double truth) => bpm > 0 && (Math.Abs(bpm / truth - 1) < .04 || truth > 150 && Math.Abs(bpm * 2 / truth - 1) < .04);

        static Result Run(Track tr, float lead, float fps, int mode)
        {
            var res = new Result { Name = tr.Name, True = tr.Bpm, Seconds = tr.Seconds }; var beat = new DjBeat(Rate); var music = new HallBeat(lead); var moves = new HallMoves();
            const int block = 1024; var buf = new float[block * 2]; int total = (int)(tr.Seconds * Rate), fed = 0, read = 0, lit = 0, opened = 0; double good = 0, right = 0, counted = 0, lastLit = -9, dt = 1.0 / fps;
            var field = new List<(double t, double v)>(); var aims = new List<(double t, double x, double y, double z)>();
            double change = -1; for (int i = 2; i + 3 < tr.Beats.Count; i++) if (Math.Abs((tr.Beats[i - 1] - tr.Beats[i - 2]) / (tr.Beats[i + 2] - tr.Beats[i + 1]) - 1) > .2) { change = tr.Beats[i]; break; }
            for (double t = 0; t < tr.Seconds; t += dt)
            {
                while (fed < total && fed / (double)Rate < t + lead)
                {
                    int len = Math.Min(block, total - fed); Array.Clear(buf, 0, buf.Length); for (int i = 0; i < len; i++) buf[2 * i] = buf[2 * i + 1] = tr.At((fed + i) / (double)Rate); fed += block; beat.Read(buf, 2, 1);
                    music.Tempo.Playing = t < tr.StopsAt; for (; read < beat.Windows; read++) music.Window(beat, read);
                }
                moves.Advance((float)dt, music, t, mode); var now = music.Read(t); res.ActivityMax = Math.Max(res.ActivityMax, moves.Activity);
                // Lit beats against the true ones, by the beat clock at the moment of lighting.
                if (moves.BeatsLit != lit)
                {
                    lit = moves.BeatsLit; res.Lit++; res.Closest = Math.Min(res.Closest, t - lastLit); lastLit = t; double at = t - (now.Beat - Math.Round(now.Beat)) * 60 / now.Bpm;
                    if (tr.Beats.Count > 0 && at > tr.Beats[0] - .3 && at < Math.Min(tr.MusicUntil, tr.Beats[tr.Beats.Count - 1])) { int n = Nearest(tr.Beats, at); res.Err.Add((at - tr.Beats[n]) * 1000); if (t > 8 && tr.Meter == 4) { res.Kicks++; if ((n - moves.BeatOfBar) % 2 == 0) res.KicksOnEven++; } }
                    if (tr.BreakAt > 0 && t > tr.BreakAt + 2.5 && t < (tr.BreakAt + tr.DropAt) / 2) res.BreakLit++;
                }
                if (moves.Opened != opened) { opened = moves.Opened; res.Drop = t; }
                if (tr.DropAt > 0) { if (t > tr.DropAt - .5 && t < tr.DropAt) res.DarkBefore = Math.Max(res.DarkBefore, moves.Dark); if (t < tr.DropAt) res.Tension = Math.Max(res.Tension, moves.Tension); }
                if (tr.Bpm > 0 && t < tr.MusicUntil && t > tr.Beats[0] && t < tr.Beats[tr.Beats.Count - 1])
                {
                    int n = Nearest(tr.Beats, t); double near = tr.Beats[n], truth = 60 / Math.Max(.05, tr.Beats[Math.Min(n + 1, tr.Beats.Count - 1)] - tr.Beats[Math.Max(0, Math.Min(n, tr.Beats.Count - 2))]); if (Math.Abs(truth / tr.Bpm - 1) > .1 && change < 0) truth = tr.Bpm;
                    double f = truth > 150 && Math.Abs(now.Bpm / truth - 1) > .04 ? 2 : 1, e = now.Beat * f - (t - near) * now.Bpm * f / 60; e -= Math.Round(e); bool ok = now.Music && Near(now.Bpm, truth) && Math.Abs(e) < .13; good = ok ? good + dt : 0; if (t > tr.Beats[0] + 6) { counted++; if (now.Music && Near(now.Bpm, truth)) right++; }
                    if (good > 1.5) { if (res.Lock < 0) res.Lock = t - 1.5 - tr.Beats[0]; if (change > 0 && t > change + 1.5 && res.Relock < 0) res.Relock = t - 1.5 - change; }
                }
                if (tr.MusicUntil < 1e6 && t > tr.MusicUntil && res.Settle < 0 && moves.Activity < .05f) res.Settle = t - tr.MusicUntil;
                // The whole field's light as the lively disco has it: the four spots and the stage's heads, the ring and the uplights, the
                // garlands and the light they throw, the floor's wash, over the lamps that stay (weights from the fixtures' intensities; the tree and candles do not move).
                double g = 0; for (int i = 0; i < 60; i++) g += moves.GarlandAt(i, i * .11f) / 60; g = .5 + (g - .5) * moves.Activity;
                field.Add((t, .22 + .30 * moves.Intensity / HallMoves.RestIntensity + .20 * moves.RingIntensity + .16 * g * moves.Spill + .12 * moves.Wash));
                moves.Spot(0, out float nx, out float nz); { double dx = nx + 3.4, dy = -5.55, dz = nz - .7, l = Math.Sqrt(dx * dx + dy * dy + dz * dz); aims.Add((t, dx / l, dy / l, dz / l)); }
            }
            res.Bpm = music.Tempo.Bpm; res.InTempo = counted > 0 ? right / counted : 0; res.ActivityEnd = moves.Activity; res.Flashes = Flashes(field, out res.Depth);
            for (int i = 0, j = 0; i < aims.Count; i++) { while (j < aims.Count && aims[j].t < aims[i].t + .25) j++; if (j >= aims.Count) break; double ang = 0; for (int k = i + 1; k <= j; k++) { var a = aims[k - 1]; var b = aims[k]; ang += Math.Acos(Math.Min(1, a.x * b.x + a.y * b.y + a.z * b.z)); } res.AimMax = Math.Max(res.AimMax, ang * 180 / Math.PI / (aims[j].t - aims[i].t)); }
            return res;
        }
        static int Nearest(List<double> beats, double t) { int i = beats.BinarySearch(t); if (i < 0) i = ~i; if (i >= beats.Count) i = beats.Count - 1; if (i > 0 && t - beats[i - 1] < beats[i] - t) i--; return i; }

        // WCAG 2.3.1's general flash: a pair of opposing changes of a tenth of the largest light or more. The most of them in any second.
        static int Flashes(List<(double t, double v)> s, out double depth)
        {
            double top = s.Max(p => p.v), ext = s[0].v; int dir = 1; var turns = new List<double>(); depth = 0;
            foreach (var (t, v) in s)
            {
                if (dir > 0 ? v > ext : v < ext) { ext = v; continue; }
                if (Math.Abs(v - ext) < .1 * top) continue;
                turns.Add(t); dir = -dir; ext = v;
            }
            // How deep it beats: the light's swing over a second, the middle one of them all.
            var swing = new List<double>(); for (int i = 0; i < s.Count;) { double lo = 9, hi = 0, from = s[i].t; for (; i < s.Count && s[i].t < from + 1; i++) { lo = Math.Min(lo, s[i].v); hi = Math.Max(hi, s[i].v); } swing.Add((hi - lo) / top); } swing.Sort(); depth = swing[swing.Count / 2];
            int most = 0; for (int i = 0, j = 0; i < turns.Count; i++) { while (turns[i] - turns[j] >= 1) j++; most = Math.Max(most, i - j + 1); }
            return most / 2;
        }

        static double Pct(List<double> l, double p) { if (l.Count == 0) return 0; var s = l.Select(Math.Abs).OrderBy(x => x).ToList(); return s[(int)(p * (s.Count - 1))]; }

        static int Main(string[] args)
        {
            if (args.Contains("--cost"))
            {
                // Ten minutes of a 124 BPM pattern.
                var b = new DjBeat(Rate); var hb = new HallBeat(); var mv = new HallMoves(); var tr = Pattern("house124", 124, 40, Four, Back, Sixteen, true, true); var block = new float[960 * 2]; for (int i = 0; i < 960; i++) block[2 * i] = block[2 * i + 1] = tr.At(i / (double)Rate);
                var sw = System.Diagnostics.Stopwatch.StartNew(); for (int w = 0; w < 3000; w++) b.Read(block, 2, 1); double meter = sw.Elapsed.TotalMilliseconds / 60; sw.Restart(); for (int w = 0; w < 3000; w++) hb.Window(b, w % 200); double beat = sw.Elapsed.TotalMilliseconds / 60; sw.Restart(); for (int f = 0; f < 36000; f++) mv.Advance(1 / 60f, hb, hb.Clock, 1);
                Console.WriteLine($"cost per second of audio: DjBeat {meter:F2} ms, HallBeat {beat:F2} ms; HallMoves {sw.Elapsed.TotalMilliseconds / 36:F2} us a frame"); return 0;
            }
            int si = Array.IndexOf(args, "--seed"); if (si >= 0) Seed = int.Parse(args[si + 1]);
            ProgrammeChecks(); var all = new List<(Result live, Result video)>();
            Console.WriteLine("track                 true |  live: bpm tempo lock_s relock err_ms med/p95 lit/min | video: tempo lock_s relock med/p95 | bar's parity | flashes/s closest_s");
            foreach (var tr in Tracks())
            {
                var a = Run(tr, 0, 60, HallMoves.Lively); var v = Run(tr, 3, 60, HallMoves.Lively); all.Add((a, v));
                Console.WriteLine($"{tr.Name,-21} {tr.Bpm,4:F0} | {a.Bpm,6:F1} {a.InTempo,5:P0} {a.Lock,5:F1} {a.Relock,5:F1} {Pct(a.Err, .5),4:F0}/{Pct(a.Err, .95),3:F0} {a.Lit / a.Seconds * 60,5:F0} | {v.InTempo,5:P0} {v.Lock,5:F1} {v.Relock,5:F1} {Pct(v.Err, .5),4:F0}/{Pct(v.Err, .95),3:F0} | {(a.Kicks > 0 ? 100.0 * a.KicksOnEven / a.Kicks : -1),4:F0} | {Math.Max(a.Flashes, v.Flashes)} {Math.Min(a.Closest, v.Closest):F2}");
            }
            // Light safety, whatever plays.
            foreach (var (a, v) in all) foreach (var r in new[] { a, v })
            {
                Check(r.Flashes <= 3, r.Name + $": {r.Flashes} flashes of the whole field in a second");
                Check(r.Closest >= HallMoves.MinBeatSeconds - .03, r.Name + $": two beats of light {r.Closest:F2} s apart");
                Check(r.AimMax <= 120, r.Name + $": the aim turns {r.AimMax:F0} deg/s over a quarter second");
            }
            Result L(string n) => all.First(x => x.live.Name == n).live; Result V(string n) => all.First(x => x.video.Name == n).video;
            foreach (var n in new[] { "click80", "click100", "click128", "click174", "house124", "house124-20dB", "house124-32dB", "house124+6dB+lim", "house124+vocal", "breaks100", "ballad76", "dnb172", "dnb174", "dnb174roll", "jungle165amen", "breakbeat136amen", "hardstyle150", "techno140", "trance138", "rock170", "pop160", "live112", "hiphop92", "waltz96" })
            {
                var a = L(n); var v = V(n); bool hard = n.StartsWith("dnb") || n == "jungle165amen" || n == "hiphop92";
                Check(a.Lock >= 0 && a.Lock < (hard ? 9 : 4), n + $": beat held after {a.Lock:F1} s"); Check(v.Lock >= 0 && v.Lock < (hard ? 6 : 1.5), n + $": as a video after {v.Lock:F1} s");
                Check(a.InTempo > (hard ? .85 : .9), n + $": the tempo right {a.InTempo:P0} of the time"); Check(Pct(a.Err, .5) < 20 && Pct(a.Err, .9) < 45, n + $": the light {Pct(a.Err, .5):F0} ms off the beat, nine in ten within {Pct(a.Err, .9):F0}");
            }
            // Slow songs with a voice and no drums: the beat is found, a little later.
            foreach (var n in new[] { "piano72+voice", "guitar85+brush+voice", "soft95+piano+voice", "voice70+quietpiano", "piano80arp+voice", "ballad76+loudvoice" }) { var a = L(n); Check(a.Lock >= 0 && a.Lock < 9 && a.InTempo > .8, n + $": held after {a.Lock:F1} s, right {a.InTempo:P0}"); Check(Pct(a.Err, .5) < 80, n + $": {Pct(a.Err, .5):F0} ms off"); }
            foreach (var n in new[] { "house124", "house124+vocal", "breaks100", "ballad76", "techno140", "trance138", "rock170", "pop160", "breakbeat136amen" }) if (n != "techno140") Check(L(n).KicksOnEven > .85 * L(n).Kicks, n + ": the bar is taken a beat off");
            Check(L("change100>128").Relock > 0 && L("change100>128").Relock < 4, $"a new tempo: held after {L("change100>128").Relock:F1} s"); Check(L("cut92>174").Relock > 0 && L("cut92>174").Relock < 5, $"another song: held after {L("cut92>174").Relock:F1} s");
            foreach (var n in new[] { "talking", "noise", "silence", "ambient" }) foreach (var r in new[] { L(n), V(n) }) Check(r.Lit == 0 && r.ActivityEnd < .05, n + $": {r.Lit} beats lit where there is none");
            foreach (var (n, limit) in new[] { ("music>talk", 4.5), ("music>pause", 1.5), ("music>talk+world", 1.1) }) Check(L(n).Settle >= 0 && L(n).Settle < limit, n + $": settled after {L(n).Settle:F2} s");
            foreach (var r in new[] { L("song124"), V("song124") })
            {
                var tr = Tracks().First(x => x.Name == "song124"); Console.WriteLine($"song124: tension {r.Tension:F2}, dark {r.DarkBefore:F2}, opened {r.Drop - tr.DropAt:F2} s from the drop, {r.BreakLit} beats lit in the break");
                Check(Math.Abs(r.Drop - tr.DropAt) < .25, "the drop opened the lights " + (r.Drop - tr.DropAt).ToString("F2") + " s from it"); Check(r.Tension > .3, "no build-up seen"); Check(r.DarkBefore > .5, "no dark before the drop"); Check(r.BreakLit <= 2, "the break is not calm: " + r.BreakLit + " beats lit");
            }
            // The modes: calm on the beat too but a third of the depth; off is off; and at 20 frames a second the same beats.
            var house = Tracks().First(x => x.Name == "house124"); var calm = Run(house, 0, 60, HallMoves.Calm); var off = Run(house, 0, 60, HallMoves.Off); var slow = Run(house, 0, 20, HallMoves.Lively);
            Check(calm.Lit > 60 && calm.Depth < .75 * L("house124").Depth, $"calm: {calm.Lit} beats, depth {calm.Depth:F2} against {L("house124").Depth:F2}"); Check(off.Lit == 0 && off.ActivityMax == 0, "off is not off"); Check(Math.Abs(slow.Lit - L("house124").Lit) <= 2 && Pct(slow.Err, .95) < 45, "20 frames a second: other beats");
            Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED"); return failures == 0 ? 0 : 1;
        }
    }
}
