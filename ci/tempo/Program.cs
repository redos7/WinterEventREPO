using System;
using System.Collections.Generic;
using System.Linq;

namespace StarlightCabaret
{
    // Synthetic tracks for the hall lights' music chain (made here: no recordings). The chain and its checks are in ShowChecks.cs:
    // DjBeat's windows -> HallBeat (HallTempo's beat, the bar, the song's shape) -> HallMoves (the light), the code the game runs.
    static partial class Program
    {
        const int Rate = 48000;
        static int Seed = 0; static double Vib = .006;
        static int failures;
        static void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }

        sealed class Track
        {
            public string Name; public float Bpm; public float Seconds; public Func<double, float> At; public List<double> Beats = new List<double>();
            public double MusicUntil = double.MaxValue, StopsAt = double.MaxValue, DropAt = -1, BreakAt = -1; public int Meter = 4;
        }

        // A hardstyle kick: long, pitched, distorted.
        static float HardKick(double t) => t < 0 || t > .5 ? 0 : (float)(Math.Tanh(4 * Math.Exp(-t / .22) * Math.Sin(2 * Math.PI * (55 * t + 3 * (1 - Math.Exp(-t / .02))))) * .8);
        static bool hard;
        static float Kick(double t) => hard ? HardKick(t) : t < 0 || t > .4 ? 0 : (float)(Math.Exp(-t / .11) * Math.Sin(2 * Math.PI * (48 * t + 1.6 * (1 - Math.Exp(-t / .03)))) * .9);
        // A snare about as loud as the kick at its peak, as in a mixed record (it was half the kick until the 2.30 follow-up).
        static float Snare(double t, Random r) => t < 0 || t > .3 ? 0 : (float)((r.NextDouble() * 2 - 1) * Math.Exp(-t / .07) * .5 + Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t / .05) * .3);
        static float Hat(double t, Random r) => t < 0 || t > .08 ? 0 : (float)((r.NextDouble() * 2 - 1) * Math.Exp(-t / .015) * .12);
        // The in-game probe's voice (LightMusicViewChecks): syllables at 3.7 a second, wobbling.
        static float ProbeVoice(double t) { double s = t * 3.7 + Math.Sin(t * 1.3) * 1.5, ph = s - Math.Floor(s); if (ph > .6) return 0; double env = Math.Sin(Math.PI * ph / .6), phase = 140 * t - 30 / 2.1 * Math.Cos(t * 2.1), v = 0; for (int h = 1; h <= 8; h++) v += Math.Sin(2 * Math.PI * phase * h) / h; return (float)(v * env * .24); }
        // A sung line: legato notes of one or two beats from a little melody, vibrato, a breath between phrases (bar 4 of 4).
        static Func<double, float> Sung(float bpm, float gain, int seed)
        {
            var r = new Random(seed); int[] steps = { 0, 2, 4, 5, 7, 9, 7, 5, 4, 2 }; double beat = 60.0 / bpm;
            return t =>
            {
                double b = t / beat; int bar = (int)(b / 4), inBar = (int)(b - bar * 4);
                if (bar % 4 == 3 && inBar >= 2) return 0;
                int note = ((int)(b / (inBar % 2 == 0 ? 2 : 1)) * 7 + bar * 3) % steps.Length; double f0 = 196 * Math.Pow(2, steps[note] / 12.0), phase = f0 * t - f0 * Vib * Math.Cos(2 * Math.PI * 5.5 * t) / (2 * Math.PI * 5.5);
                double into = b - Math.Floor(b / (inBar % 2 == 0 ? 2 : 1)) * (inBar % 2 == 0 ? 2 : 1), env = Math.Min(1, into * beat / .06) * (.75 + .25 * Math.Exp(-into));
                double v = 0; for (int h = 1; h <= 8; h++) v += Math.Sin(2 * Math.PI * phase * h) / h * (h == 3 || h == 4 ? 1.5 : 1);
                return (float)(v * env * .12 * gain);
            };
        }
        // A piano chord struck on each beat (or eighth), decaying; a bass note on each bar.
        static float Piano(double t, float bpm, bool eighths)
        {
            double unit = 60.0 / bpm / (eighths ? 2 : 1); double into = t - Math.Floor(t / unit) * unit; int bar = (int)(t / (60.0 / bpm * 4));
            double root = new[] { 130.8, 110, 87.3, 98 }[bar % 4], env = Math.Exp(-into / .35) * Math.Min(1, into / .004) * (eighths && ((int)(t / unit)) % 2 == 1 ? .6 : 1), v = 0;
            foreach (var m in new[] { 1, 1.26, 1.5, 2 }) v += Math.Sin(2 * Math.PI * root * 2 * m * t) + .3 * Math.Sin(4 * Math.PI * root * 2 * m * t);
            double intoBar = t - bar * (60.0 / bpm * 4); v = v * env * .05 + Math.Sin(2 * Math.PI * root / 2 * t) * Math.Exp(-intoBar / 1.2) * .2;
            return (float)v;
        }
        // Strummed guitar: eighths, the down strokes on the beat louder.
        static float Guitar(double t, float bpm, Random r)
        {
            double unit = 60.0 / bpm / 2, into = t - Math.Floor(t / unit) * unit; bool down = ((int)(t / unit)) % 2 == 0;
            double env = Math.Exp(-into / .12) * Math.Min(1, into / .01) * (down ? 1 : .55), v = 0;
            foreach (var f in new[] { 98, 147, 196, 247, 294, 392 }) v += Math.Sin(2 * Math.PI * f * t);
            return (float)(v * env * .045 + (r.NextDouble() * 2 - 1) * env * .02);
        }
        static float Pad(double t) => (float)((Math.Sin(2 * Math.PI * 220 * t) + Math.Sin(2 * Math.PI * 277.2 * t) + Math.Sin(2 * Math.PI * 329.6 * t)) * .035 * (.8 + .2 * Math.Sin(t * .7)));
        // A voice: a glottal buzz at a gliding pitch, syllables at 3-6 a second with random spacing.
        static Func<double, float> Voice(int seed, float gain)
        {
            var r = new Random(seed); var starts = new List<(double at, double len)>(); double a = .1;
            while (a < 400) { double len = .08 + r.NextDouble() * .18; starts.Add((a, len)); a += len + .03 + r.NextDouble() * .25 + (r.NextDouble() < .12 ? .5 : 0); }
            return t =>
            {
                int i = starts.BinarySearch((t, 0), Comparer<(double, double)>.Create((p, q) => p.Item1.CompareTo(q.Item1))); if (i < 0) i = ~i - 1; if (i < 0) return 0;
                var (s, len) = starts[i]; double u = t - s; if (u > len) return 0;
                // The pitch glides 140 +- 30 Hz; its phase is the integral of the frequency (sin(2 pi f(t) t) would sweep by f'(t) t).
                double env = Math.Sin(Math.PI * u / len), ph = 140 * t - 30 / 2.1 * Math.Cos(t * 2.1);
                double v = 0; for (int h = 1; h <= 8; h++) v += Math.Sin(2 * Math.PI * ph * h) / h * (h == 3 || h == 4 ? 1.6 : 1);
                return (float)(v * env * .12 * gain);
            };
        }
        // A pattern: per beat, which of 16 sixteenths sound (kick, snare, hat), over a bar of four.
        static Track Pattern(string name, float bpm, float seconds, string kick, string snare, string hat, bool bass, bool pad, Func<double, float> voice = null, double start = 0)
        {
            var tr = new Track { Name = name, Bpm = bpm, Seconds = seconds }; var r = new Random(name.Sum(c => c) + Seed); bool isHard = name.StartsWith("hardstyle");
            // Breaks and drum and bass: a sustained sub bass (a new note each bar), not the off-beat stab of house.
            bool sub = name.StartsWith("dnb") || name.StartsWith("jungle") || name.StartsWith("breakbeat");
            double beat = 60.0 / bpm, six = beat / 4;
            for (double b = start; b < seconds + beat; b += beat) tr.Beats.Add(b);
            tr.At = t =>
            {
                double u = t - start; if (u < 0) return 0; hard = isHard;
                int s = (int)(u / six); double into = u - s * six; int k = s % 16;
                float v = 0;
                // The previous sixteenths still ringing.
                for (int back = 0; back < 6 && s - back >= 0; back++)
                {
                    int kk = (s - back) % 16; double dt = into + back * six;
                    if (kick[kk] == 'x') v += Kick(dt);
                    if (snare[kk] == 'x') v += Snare(dt, r); else if (snare[kk] == 'g') v += .4f * Snare(dt, r);
                    if (back < 2 && hat[kk] == 'x') v += Hat(dt, r) * (kk % 4 == 2 ? 1.3f : 1f);
                }
                if (bass && sub) { double bar = 16 * six, ub = u - Math.Floor(u / bar) * bar; v += (float)(Math.Sin(2 * Math.PI * (41 + 8 * ((int)(u / bar) % 3)) * t) * .3 * Math.Min(1, ub / .02)); }
                else if (bass && k % 4 == 2) v += (float)(Math.Sin(2 * Math.PI * 55 * t) * Math.Exp(-into / .09) * .35);
                if (pad) v += Pad(t);
                if (voice != null) v += voice(t);
                hard = false;
                return v;
            };
            return tr;
        }
        static Track Gain(Track t, float db, bool limiter = false, string name = null)
        {
            float g = (float)Math.Pow(10, db / 20); var at = t.At;
            return new Track { Name = name ?? t.Name + (db >= 0 ? "+" : "") + db + "dB" + (limiter ? "+lim" : ""), Bpm = t.Bpm, Seconds = t.Seconds, Beats = t.Beats, MusicUntil = t.MusicUntil,
                At = limiter ? x => (float)Math.Tanh(at(x) * g * 2.5) * .5f : x => at(x) * g };
        }

        const string Four = "x...x...x...x...", Back = "....x.......x...", Eighths = "x.x.x.x.x.x.x.x.", Off = "..x...x...x...x.", Sixteen = "xxxxxxxxxxxxxxxx";

        static List<Track> Tracks()
        {
            var house = Pattern("house124", 124, 40, Four, Back, Sixteen, true, true);
            var list = new List<Track>
            {
                Pattern("click80", 80, 30, Four, "................", "................", false, false),
                Pattern("click100", 100, 30, Four, "................", "................", false, false),
                Pattern("click128", 128, 30, Four, "................", "................", false, false),
                Pattern("click174", 174, 30, Four, "................", "................", false, false),
                house,
                Gain(house, -20), Gain(house, -32), Gain(house, 6, true),
                Pattern("ballad76", 76, 40, "x.......x.......", Back, Eighths, false, true, Voice(3, 1)),
                Pattern("ballad76+loudvoice", 76, 40, "x.......x.......", Back, Eighths, false, true, Voice(3, 2.2f)),
                Pattern("breaks100", 100, 40, "x.......x.x.....", "....x..x....x..x", Eighths, true, false),
                Pattern("dnb174", 174, 40, "x.........x.....", Back, Eighths, true, true),
                Pattern("house124+vocal", 124, 40, Four, Back, Off, true, true, Voice(5, 1.5f)),
            };
            // Slow songs with a dominant voice (2.30, second follow-up): what a DJ plays for the slow dance.
            { var pa = Pattern("x", 76, 40, "x.......x.......", Back, Eighths, false, true); list.Add(new Track { Name = "probeBallad76", Bpm = 76, Seconds = 40, At = t => pa.At(t) + ProbeVoice(t), Beats = pa.Beats }); }
            { var sv = Sung(72, 2.2f, 1); var pb = Pattern("x", 72, 40, "................", "................", "................", false, false); list.Add(new Track { Name = "piano72+voice", Bpm = 72, Seconds = 40, At = t => Piano(t, 72, false) + sv(t), Beats = pb.Beats }); }
            { var sv = Sung(85, 2.2f, 2); var gr = new Random(5); var pb = Pattern("x", 85, 40, "................", "....g.......g...", "................", false, false); list.Add(new Track { Name = "guitar85+brush+voice", Bpm = 85, Seconds = 40, At = t => Guitar(t, 85, gr) + .5f * pb.At(t) + sv(t), Beats = pb.Beats }); }
            { var sv = Sung(95, 2f, 3); var pb = Pattern("x", 95, 40, "x.......x.......", "....g.......g...", "................", false, false); list.Add(new Track { Name = "soft95+piano+voice", Bpm = 95, Seconds = 40, At = t => .5f * pb.At(t) + Piano(t, 95, true) + sv(t), Beats = pb.Beats }); }
            { var sv = Sung(70, 3f, 4); var pb = Pattern("x", 70, 40, "................", "................", "................", false, false); list.Add(new Track { Name = "voice70+quietpiano", Bpm = 70, Seconds = 40, At = t => .4f * Piano(t, 70, false) + sv(t), Beats = pb.Beats }); }
            { var sv = Sung(80, 2.2f, 6); var pb = Pattern("x", 80, 40, "................", "................", "................", false, false); list.Add(new Track { Name = "piano80arp+voice", Bpm = 80, Seconds = 40, At = t => Piano(t, 80, true) + sv(t), Beats = pb.Beats }); }
            // The DJ goes from a dance track to the slow dance (as the in-game probe does): the ballad must take over.
            { var h = Pattern("house", 124, 24, Four, Back, Sixteen, true, true); var pb = Pattern("x", 76, 60, "x.......x.......", Back, Eighths, false, true, null, 24);
              var sv = Sung(76, 2.2f, 9); var tr = new Track { Name = "house>ballad76", Bpm = 76, Seconds = 60, At = t => t < 24 ? h.At(t) : pb.At(t) + .7f * Piano(t - 24, 76, false) + sv(t - 24) };
              tr.Beats.AddRange(pb.Beats.Where(x => x >= 24)); list.Add(tr); }
            // Fast music (2.30 follow-up): drum and bass, jungle on the amen break, hardstyle, techno, trance, fast rock and pop.
            // The amen break: the snare on two and four, ghost notes (g, softer) between.
            const string AmenK = "x.x.......xx....", AmenS = "....x..g.g..x..g";
            list.Add(Pattern("dnb172", 172, 40, "x.........x.....", Back, Sixteen, true, true));
            list.Add(Pattern("dnb174roll", 174, 40, "x.........x.....", Back, Eighths, true, false));
            list.Add(Pattern("jungle165amen", 165, 40, AmenK, AmenS, Eighths, true, false));
            list.Add(Pattern("breakbeat136amen", 136, 40, AmenK, AmenS, Eighths, true, true));
            list.Add(Pattern("hardstyle150", 150, 40, Four, "................", Off, false, true));
            list.Add(Pattern("techno140", 140, 40, Four, "................", Off, true, false));
            list.Add(Pattern("trance138", 138, 40, Four, Back, Off, true, true));
            list.Add(Pattern("rock170", 170, 40, "x.....x.x.......", Back, Eighths, false, false));
            list.Add(Pattern("pop160", 160, 40, Four, Back, Eighths, true, true, Voice(13, 1)));
            // A tempo change: 100 BPM for 30 s, then 128.
            var a = Pattern("x", 100, 30, Four, Back, Off, true, false); var b = Pattern("y", 128, 60, Four, Back, Off, true, false, null, 30);
            var change = new Track { Name = "change100>128", Bpm = 128, Seconds = 60, At = t => t < 30 ? a.At(t) : b.At(t) };
            change.Beats.AddRange(a.Beats.Where(x => x < 30)); change.Beats.AddRange(b.Beats);
            list.Add(change);
            // No beat: a pad with slow swells and a voice; talking alone; steady noise; silence.
            var v = Voice(7, 1); list.Add(new Track { Name = "ambient", Seconds = 40, At = t => Pad(t) * (float)(1 + .8 * Math.Sin(t * .4)) + v(t) });
            var talk = Voice(11, 2); list.Add(new Track { Name = "talking", Seconds = 40, At = talk });
            var nr = new Random(1); list.Add(new Track { Name = "noise", Seconds = 40, At = t => (float)(nr.NextDouble() * 2 - 1) * .15f });
            list.Add(new Track { Name = "silence", Seconds = 30, At = t => 0 });
            // Music, then the DJ stops it and talks (the lights must settle within about a second).
            var stop = new Track { Name = "music>talk", Bpm = 124, Seconds = 45, MusicUntil = 25, At = t => t < 25 ? house.At(t) : talk(t) };
            stop.Beats.AddRange(house.Beats.Where(x => x < 25)); list.Add(stop);
            var pause = new Track { Name = "music>pause", Bpm = 124, Seconds = 35, MusicUntil = 25, At = t => t < 25 ? house.At(t) : 0 };
            pause.Beats.AddRange(house.Beats.Where(x => x < 25)); list.Add(pause);
            // The same with the world saying the track stopped (stage_roles.dj_track; reaches the listeners ~0.1 s later).
            var told = new Track { Name = "music>talk+world", Bpm = 124, Seconds = 45, MusicUntil = 25, StopsAt = 25.1, At = stop.At, Beats = stop.Beats }; list.Add(told);
            // 2.35: three to the bar; a drummer who drifts; swung, syncopated hip-hop; a quiet start; one song cut into another; a break,
            // a build-up and a drop.
            list.Add(Bars("waltz150", 150, 40, 3, "x...........", "....g...g...", "x...x...x...", pad: true));
            list.Add(Bars("waltz96", 96, 40, 3, "x...........", "....g...g...", "x...x...x...", pad: true));
            list.Add(Bars("live112", 112, 40, 4, "x.....x.x.......", Back, Eighths, drift: .02, jitter: .009));
            list.Add(Bars("hiphop92", 92, 40, 4, "x..x..x...x..g..", "....x.g.....x..g", Eighths, swing: .33, sub: true, pad: true));
            { var g = Bars("x", 118, 60, 4, Four, Back, Eighths, pad: true); var at0 = g.At; var q = new Track { Name = "quietIntro118", Bpm = 118, Seconds = 45, At = t => t < 12.2 ? Pad(t) * .5f : at0(t) }; q.Beats.AddRange(g.Beats.Where(b => b >= 12.1)); list.Add(q); }
            { var h = Bars("x", 92, 40, 4, "x..x..x...x..g..", "....x.g.....x..g", Eighths, swing: .33, sub: true, pad: true); var d = Bars("y", 174, 60, 4, "x.........x.....", Back, Eighths, sub: true, pad: true);
              var c = new Track { Name = "cut92>174", Bpm = 174, Seconds = 45, At = t => t < 20.87 ? h.At(t) : d.At(t - 20.87) }; c.Beats.AddRange(h.Beats.Where(b => b < 20.8)); c.Beats.AddRange(d.Beats.Select(b => b + 20.87)); list.Add(c); }
            list.Add(Song("song124", 124));
            return list;
        }
        // A pattern in bars of `meter` beats: swung sixteenths, a drummer's drift (a slow wander of the tempo) and jitter (seconds).
        static Track Bars(string name, float bpm, float seconds, int meter, string kick, string snare, string hat, double swing = 0, double drift = 0, double jitter = 0, bool sub = false, bool pad = false)
        {
            var r = new Random(name.Sum(c => c) + 5 + Seed); double step = 15.0 / bpm; int per = meter * 4; var tr = new Track { Name = name, Bpm = bpm, Seconds = seconds, Meter = meter }; var on = new List<(double at, char what, float v)>(); double t0 = 0;
            for (int i = 0; t0 < seconds + 2; i++)
            {
                double at = t0 + (i % 2 == 1 ? swing * step : 0) + jitter * (r.NextDouble() + r.NextDouble() - 1) * 1.6; int k = i % per; if (i % 4 == 0) tr.Beats.Add(t0); float v = jitter > 0 ? .8f + .4f * (float)r.NextDouble() : 1;
                if (kick[k] != '.') on.Add((at, 'k', kick[k] == 'g' ? .45f * v : v)); if (snare[k] != '.') on.Add((at, 's', snare[k] == 'g' ? .3f * v : v)); if (hat[k] != '.') on.Add((at, 'h', (k % 4 == 2 ? 1.2f : .8f) * v));
                t0 += step * (1 + drift * Math.Sin(2 * Math.PI * i / (per * 11.3)));
            }
            on.Sort((p, q) => p.at.CompareTo(q.at)); double bar = per * step;
            tr.At = t =>
            {
                float v = 0; int lo = 0, hi = on.Count; while (lo < hi) { int m = (lo + hi) / 2; if (on[m].at <= t) lo = m + 1; else hi = m; }
                for (int i = lo - 1; i >= 0 && on[i].at > t - .5; i--) { double dt = t - on[i].at; v += on[i].v * (on[i].what == 'k' ? Kick(dt) : on[i].what == 's' ? Snare(dt, r) : Hat(dt, r)); }
                double root = new[] { 55, 43.65, 65.4, 49 }[(int)(t / bar) % 4]; if (sub) v += (float)Math.Sin(2 * Math.PI * root * t) * .22f; if (pad) v += Chord(t, root * 4) * .8f; return v;
            };
            return tr;
        }
        static float Chord(double t, double f) => (float)((Math.Sin(2 * Math.PI * f * t) + Math.Sin(2 * Math.PI * f * 1.26 * t) + Math.Sin(2 * Math.PI * f * 1.5 * t)) * .035);
        // Eight bars of a groove, four without its drums and bass, four of a rising snare roll and noise with a beat of silence, the drop.
        static Track Song(string name, float bpm)
        {
            var groove = Bars("g", bpm, 90, 4, Four, Back, Sixteen, pad: true); double beat = 60.0 / bpm, bar = 4 * beat, off = 8 * bar, build = 12 * bar, drop = 16 * bar; var r = new Random(9); float held = 0;
            var tr = new Track { Name = name, Bpm = bpm, Seconds = (float)(28 * bar), DropAt = drop, BreakAt = off }; tr.Beats.AddRange(groove.Beats);
            tr.At = t =>
            {
                if (t < off || t >= drop) return groove.At(t); float v = Chord(t, 220) * 1.6f; if (t < build) return v; double k = (t - build) / (drop - build); if (t > drop - beat) return v * .03f;
                double unit = beat / (k < .25 ? 1 : k < .5 ? 2 : 4), into = t - Math.Floor(t / unit) * unit; held += ((float)(r.NextDouble() * 2 - 1) - held) * .5f; return v + (float)(.25 + .4 * k) * Snare(into, r) + (float)((r.NextDouble() * 2 - 1) - held) * (float)(.02 + .16 * k);
            };
            return tr;
        }
    }
}
