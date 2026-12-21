using System;
using System.Collections.Generic;
using System.Linq;

namespace StarlightCabaret
{
    // Synthetic tracks through the hall lights' music chain, 2.29 against 2.30 (see TempoCheck.csproj).
    //   2.29: whoever is on the hall's speakers -> the voice's average amplitude (Photon's half-second mean of |x|) x6 ->
    //         FestiveLights.Beat -> HallLightScenes' `music` -> the movers' sweep = t * (.32 + .25 * music), intensity
    //         .8 + .35 * music. DjBeat's Hits (the desk lamps, the staff's glow) are reported too.
    //   2.30: DjBeat's onset windows -> HallTempo -> HallMoves (the code the game runs).
    // Exit code 1 when a check fails. `--table` prints only the before/after table.
    static partial class Program
    {
        const int Rate = 48000;
        static int Seed = 0; static double Vib = .006;
        static int failures;
        static void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }

        sealed class Track
        {
            public string Name; public float Bpm; public float Seconds; public Func<double, float> At; public List<double> Beats = new List<double>();
            public double MusicUntil = double.MaxValue, StopsAt = double.MaxValue;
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
              var sv = Sung(76, 2.2f, 9); var tr = new Track { Name = "house>ballad76", Bpm = 76, Seconds = 60, At = t => t < 24 ? h.At(t) : pb.At(t) + .7f * Piano(t, 76, false) + sv(t) };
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
            return list;
        }

        sealed class Result
        {
            public string Name; public float True;
            public double HitsPerSec, HitsOnBeat, OldSpeed, OldTurns, OldSwings, OldDepth;
            public double AimMax; public float Bpm, Pace; public double Lock = -1, InTempo, Steps, MaxSteps1s, StepErr, NewSpeed, NewTurns, NewSwings, NewDepth, Settle = -1, HueChanges, ActivityEnd;
        }

        static Result Run(Track tr, double eveningAt, float fps, int mode)
        {
            var res = new Result { Name = tr.Name, True = tr.Bpm };
            var beat = new DjBeat(Rate); var tempo = new HallTempo(); var moves = new HallMoves();
            int traced = 0; string tn = Environment.GetEnvironmentVariable("TEMPO_TRACE");
            HallTempo.Trace = tn != null && tr.Name == tn ? (Action<string>)(x => { if (x.StartsWith(Environment.GetEnvironmentVariable("TEMPO_TRACE_KIND") ?? "") && traced++ % 4 == 0) Console.WriteLine("  trace " + x); }) : null;
            int block = 1024; var buf = new float[block * 2]; int total = (int)(tr.Seconds * Rate);
            // 2.29 chain state.
            var half = new Queue<float>(); double absSum = 0; float festive = 0, festiveShown = 0, music = 0;
            int hits = 0, hitsOnBeat = 0, lastHits = 0, lastWindows = 0;
            double frameDt = 1.0 / fps, nextFrame = 0;
            var oldSpot = new List<(double t, float x, float z, float i)>(); var newSpot = new List<(double t, float x, float z, float i)>();
            double dDen = 0, dbg = 0, dConf = 0, dReg = 0, dMusic = 0, dLock = 0;
            var stepTimes = new List<double>(); var aims = new List<(double t, double x, double y, double z)>(); int lastStep = 0, lastHue = 0, hueChanges = 0; double inTempo = 0, counted = 0;
            for (int s0 = 0; s0 < total; s0 += block)
            {
                int len = Math.Min(block, total - s0);
                for (int i = 0; i < len; i++)
                {
                    float v = tr.At((s0 + i) / (double)Rate); buf[2 * i] = buf[2 * i + 1] = v;
                    float a = Math.Abs(v); half.Enqueue(a); absSum += a; if (half.Count > Rate / 2) absSum -= half.Dequeue();
                }
                beat.Read(len == block ? buf : buf.Take(len * 2).ToArray(), 2, 1);
                double now = (s0 + len) / (double)Rate;
                // DjBeat's hits against the true beats.
                for (; lastHits < beat.Hits; lastHits++) { hits++; if (tr.Beats.Any(b => Math.Abs(b - now) < .06)) hitsOnBeat++; }
                for (; lastWindows < beat.Windows; lastWindows++) tempo.Window(beat.OnsetRing[lastWindows & 255], beat.LevelRing[lastWindows & 255]);
                if (tempo.Step != lastStep) { lastStep = tempo.Step; stepTimes.Add(tempo.StepAt); }
                while (nextFrame <= now)
                {
                    float dt = (float)frameDt; double t = nextFrame; nextFrame += frameDt;
                    // 2.29: NativeCabaretVoice, FestiveLights.LateUpdate, HallLightScenes.LateUpdate in that order.
                    float avg = half.Count > 0 ? (float)(absSum / half.Count) : 0;
                    festive = Math.Max(festive, Math.Min(1, avg * 6));
                    festiveShown = festive > festiveShown ? Lerp(festiveShown, festive, 1 - (float)Math.Exp(-dt * 30)) : Lerp(festiveShown, festive, 1 - (float)Math.Exp(-dt * 4));
                    festive = Math.Max(0, festive - dt * 2.5f);
                    music = festive > music ? Lerp(music, festive, 1 - (float)Math.Exp(-dt * 25)) : Lerp(music, festive, 1 - (float)Math.Exp(-dt * 3));
                    double tt = eveningAt + t; float sweep = (float)(tt * (.32 + .25 * music));
                    oldSpot.Add((t, 4.2f * (float)Math.Sin(sweep), 3.6f * (float)Math.Sin(sweep * .73f) - .6f, .8f + .35f * music));
                    tempo.Playing = t < tr.StopsAt;
                    moves.Advance(dt, tempo, tempo.Clock, mode);
                    moves.Spot(0, out float nx, out float nz); newSpot.Add((t, nx, nz, moves.Intensity));
                    // Mover 0 hangs at (-3.4, 5.55, 0.7) from the dance floor's middle: its aim's turn rate, in audio time.
                    { double dx = nx + 3.4, dy = -5.55, dz = nz - .7, l = Math.Sqrt(dx * dx + dy * dy + dz * dz); aims.Add((t, dx / l, dy / l, dz / l)); }
                    if (moves.HueStep != lastHue) { lastHue = moves.HueStep; hueChanges++; }
                    if (t > 5) { dbg++; dConf += tempo.Confidence; dReg += tempo.OnBeat; dDen += tempo.Density; if (tempo.Music) dMusic++; if (tempo.Locked) dLock++; }
                    if (t > 10 && t < tr.MusicUntil && tr.Bpm > 0) { counted++; if (Near(tempo.Bpm, tr.Bpm) || Near(tempo.PaceBpm, tr.Bpm)) inTempo++; }
                    if (res.Lock < 0 && tempo.Music && tr.Bpm > 0 && (Near(tempo.Bpm, tr.Bpm) || Near(tempo.PaceBpm, tr.Bpm))) res.Lock = t;
                    if (tr.MusicUntil < 1e6 && t > tr.MusicUntil && res.Settle < 0 && moves.Activity < .05f) res.Settle = t - tr.MusicUntil;
                }
            }
            if (Environment.GetEnvironmentVariable("TEMPO_DEBUG") != null) Console.WriteLine($"  dbg {tr.Name}: conf {dConf / dbg:F2} onbeat {dReg / dbg:F2} music {dMusic / dbg:P0} locked {dLock / dbg:P0} density {dDen / dbg:F1}");
            double secs = tr.Seconds;
            res.HitsPerSec = hits / secs; res.HitsOnBeat = hits > 0 ? hitsOnBeat / (double)hits : 0;
            (res.OldSpeed, res.OldTurns, res.OldSwings, res.OldDepth) = Motion(oldSpot, 2);
            (res.NewSpeed, res.NewTurns, res.NewSwings, res.NewDepth) = Motion(newSpot, 2);
            res.Bpm = tempo.Bpm; res.Pace = tempo.PaceBpm; res.InTempo = counted > 0 ? inTempo / counted : 0;
            var steady = stepTimes.Where(x => x > 2 && x < tr.MusicUntil).ToList();
            res.Steps = steady.Count / Math.Max(1, secs - 2);
            res.MaxSteps1s = steady.Count == 0 ? 0 : steady.Max(x => steady.Count(y => y >= x && y < x + 1));
            res.StepErr = steady.Count == 0 || tr.Beats.Count == 0 ? 0 : steady.Average(x => tr.Beats.Min(b => Math.Abs(b - x))) * 1000;
            if (Environment.GetEnvironmentVariable("TEMPO_DEBUG") != null && steady.Count > 0 && tr.Beats.Count > 0) Console.WriteLine("  steps " + tr.Name + ": " + string.Join(" ", steady.Take(12).Select(x => { var b = tr.Beats.OrderBy(y => Math.Abs(y - x)).First(); return $"{x:F2}({(x - b) * 1000:F0})"; })));
            res.HueChanges = hueChanges / secs;
            // The fastest turn over any quarter second (degrees a second).
            for (int i = 0, j = 0; i < aims.Count; i++)
            {
                while (j < aims.Count && aims[j].t < aims[i].t + .25) j++;
                if (j >= aims.Count) break;
                double ang = 0; for (int k = i + 1; k <= j; k++) { var a = aims[k - 1]; var b = aims[k]; ang += Math.Acos(Math.Min(1, a.x * b.x + a.y * b.y + a.z * b.z)); }
                res.AimMax = Math.Max(res.AimMax, ang * 180 / Math.PI / (aims[j].t - aims[i].t));
            } res.ActivityEnd = moves.Activity;
            return res;
        }
        // Right, or half of it above 150 BPM (drum and bass is felt at 87 as often as at 174: one change a bar either way).
        static bool Near(float bpm, float truth) => bpm > 0 && (Math.Abs(bpm / truth - 1) < .04 || truth > 150 && Math.Abs(bpm * 2 / truth - 1) < .04);
        static float Lerp(float a, float b, float k) => a + (b - a) * k;

        // Mean spot speed (m/s), aim turns a second (the spot's path bending > 45° within 0.1 s at > 0.3 m/s), intensity swings a
        // second (extrema more than 3 % apart) and the median peak-to-peak intensity depth over one-second windows (fraction).
        static (double, double, double, double) Motion(List<(double t, float x, float z, float i)> s, double from)
        {
            var v = s.Where(p => p.t >= from).ToList(); if (v.Count < 20) return (0, 0, 0, 0);
            double dist = 0; for (int i = 1; i < v.Count; i++) dist += Math.Sqrt(Sq(v[i].x - v[i - 1].x) + Sq(v[i].z - v[i - 1].z));
            double span = v[v.Count - 1].t - v[0].t;
            int turns = 0; (double x, double z)? last = null;
            var tenth = new List<(double x, double z)>(); double next = v[0].t;
            foreach (var p in v) if (p.t >= next) { tenth.Add((p.x, p.z)); next += .1; }
            for (int i = 1; i < tenth.Count; i++)
            {
                double dx = tenth[i].x - tenth[i - 1].x, dz = tenth[i].z - tenth[i - 1].z, sp = Math.Sqrt(dx * dx + dz * dz) / .1;
                if (sp < .3) { continue; }
                if (last.HasValue) { var (lx, lz) = last.Value; double c = (lx * dx + lz * dz) / (Math.Sqrt(lx * lx + lz * lz) * Math.Sqrt(dx * dx + dz * dz)); if (c < .707) turns++; }
                last = (dx, dz);
            }
            int swings = 0; float ext = v[0].i; int dir = 0;
            foreach (var p in v)
            {
                if (dir >= 0 && p.i > ext) ext = p.i; else if (dir <= 0 && p.i < ext) ext = p.i;
                if (dir >= 0 && p.i < ext * .97f) { swings++; dir = -1; ext = p.i; } else if (dir <= 0 && p.i > ext * 1.03f) { swings++; dir = 1; ext = p.i; }
            }
            var depths = new List<double>();
            for (double w = v[0].t; w + 1 <= v[v.Count - 1].t; w += 1) { var win = v.Where(p => p.t >= w && p.t < w + 1).Select(p => (double)p.i).ToList(); if (win.Count > 2) depths.Add((win.Max() - win.Min()) / win.Average()); }
            depths.Sort();
            return (dist / span, turns / span, swings / span, depths.Count > 0 ? depths[depths.Count / 2] : 0);
        }
        static double Sq(double a) => a * a;

        static int Main(string[] args)
        {
            bool table = args.Contains("--table");
            if (!table && !args.Contains("--cost")) ProgrammeChecks();
            if (args.Contains("--programme")) return failures;
            if (args.Contains("--cost"))
            {
                // 10 minutes of windows (a 124 BPM onset pattern) through HallTempo, and 36000 frames of HallMoves.
                var tp = new HallTempo(); var mv = new HallMoves(); var sw = System.Diagnostics.Stopwatch.StartNew(); int windows = 50 * 600;
                for (int w = 0; w < windows; w++) { tp.Window(w % 24 == 0 ? 3f : .05f, .1f); }
                double tempoMs = sw.Elapsed.TotalMilliseconds; sw.Restart();
                for (int f = 0; f < 36000; f++) mv.Advance(1 / 60f, tp, tp.Clock, 0);
                double movesMs = sw.Elapsed.TotalMilliseconds;
                Console.WriteLine($"cost: HallTempo {tempoMs / 600:F3} ms per second of audio ({tempoMs / windows * 1000:F1} us/window avg); HallMoves {movesMs / 36000 * 1000:F2} us/frame");
                return 0;
            }
            int si = Array.IndexOf(args, "--seed"); if (si >= 0) Seed = int.Parse(args[si + 1]);
            int mode = args.Contains("--lively") ? HallMoves.Lively : HallMoves.Calm;
            float fps = args.Contains("--fps20") ? 20 : 60;
            Console.WriteLine($"mode {(mode == 0 ? "calm" : "lively")}, {fps} fps, 2.29 chain taken 30 min into the evening");
            Console.WriteLine("track            true | DjBeat hits/s onbeat | 2.29 spot m/s turns/s swings/s depth | 2.30 bpm/pace inTempo lock_s steps/s max/1s err_ms hue/s | spot m/s turns/s swings/s depth settle_s");
            var results = new List<Result>();
            foreach (var tr in Tracks())
            {
                var r = Run(tr, 1800, fps, mode); results.Add(r);
                Console.WriteLine($"{r.Name,-16} {r.True,4:F0} | {r.HitsPerSec,5:F2} {r.HitsOnBeat,4:P0} | {r.OldSpeed,5:F1} {r.OldTurns,5:F2} {r.OldSwings,5:F2} {r.OldDepth,5:F2} | {r.Bpm,5:F1}/{r.Pace,5:F1} {r.InTempo,5:P0} {r.Lock,5:F1} {r.Steps,5:F2} {r.MaxSteps1s,3:F0} {r.StepErr,4:F0} {r.HueChanges,5:F2} | {r.NewSpeed,4:F1} {r.NewTurns,5:F2} {r.NewSwings,5:F2} {r.NewDepth,5:F2} {r.Settle,5:F2} aim<={r.AimMax,4:F0}");
            }
            if (table) return 0;
            foreach (var r in results)
            {
                Check(r.MaxSteps1s <= 3, r.Name + ": more than three changes in a second");
                Check(r.NewDepth <= .4, r.Name + ": intensity depth over 40 %");
                Check(r.AimMax <= 120, r.Name + $": the aim turns {r.AimMax:F0} deg/s over a quarter second (cap 120)");
                Check(r.NewSwings <= 2 * 2.5 + .2, r.Name + ": intensity swings faster than 2.5 Hz");
            }
            foreach (var name in new[] { "click80", "click100", "click128", "click174", "house124", "house124-20dB", "house124+6dB+lim", "breaks100", "house124+vocal", "ballad76+loudvoice", "probeBallad76", "piano72+voice", "guitar85+brush+voice", "soft95+piano+voice", "voice70+quietpiano", "piano80arp+voice",
                "dnb172", "dnb174roll", "jungle165amen", "breakbeat136amen", "hardstyle150", "techno140", "trance138", "rock170", "pop160" })
            {
                var r = results.First(x => x.Name == name);
                if (name != "breaks100") Check(r.Lock >= 0 && r.Lock < 10, name + $": locked at {r.Lock:F1} s");
                Check(r.InTempo > .8, name + $": tempo right only {r.InTempo:P0} of the time (bpm {r.Bpm:F1})");
                // A break with its bass on the off-beat may lock on the "and" (changes regular, half a beat late) or not lock at
                // all (the lights keep their rest look): reported, not failed. Everything else lands on the beat.
                if (name == "breaks100") { Console.WriteLine($"note breaks100: {(r.Steps == 0 ? "no lock, rest look" : r.StepErr < 80 ? "on the beat" : "on the off-beat")} ({r.StepErr:F0} ms)"); continue; }
                Check(r.StepErr < 80, name + $": changes {r.StepErr:F0} ms off the beat");
                Check(r.Steps > 0, name + ": no changes with music");
            }
            Check(results.First(x => x.Name == "noise").HitsPerSec < .05, "steady noise caused repeated attacks");
            var ch = results.First(x => x.Name == "change100>128"); Check(ch.Bpm > 122 && ch.Bpm < 134, "tempo change: ends at " + ch.Bpm);
            foreach (var name in new[] { "talking", "noise", "silence", "ambient" })
            {
                var r = results.First(x => x.Name == name);
                Check(r.Steps < .02 && r.ActivityEnd < .05, name + $": lights follow a beat that is not there ({r.Steps:F2} changes/s, activity {r.ActivityEnd:F2})");
            }
            foreach (var (name, limit) in new[] { ("music>talk", 4.0), ("music>pause", 1.1), ("music>talk+world", 1.1) })
            {
                var r = results.First(x => x.Name == name);
                Check(r.Settle >= 0 && r.Settle < limit, name + $": settled after {r.Settle:F2} s");
            }
            Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
            return failures == 0 ? 0 : 1;
        }
    }
}
