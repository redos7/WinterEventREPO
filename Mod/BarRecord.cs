using System;

namespace StarlightCabaret
{
    // The record on the bar's gramophone: thirty-two bars of slow minor swing, ours from the first note to the last (nothing is taken from anywhere), played by arithmetic: a plucked bass that
    // walks, a soft piano, a vibraphone with a tune that comes back, brushes; then what a shellac disc does to it. No Unity in here: it is made on a worker thread, once.
    internal static class BarRecord
    {
        internal const int Rate = 22050; const double Beat = 60 / 86.0; internal const int Bars = 32;
        // Root (semitones over F) and the notes of the chord over it; sixteen bars, twice, the second half with another tune over the same way home.
        static readonly (int Root, int[] Of)[] Way =
        {
            (0, M7), (0, M7), (5, M7), (5, M7), (2, Half), (7, Dom), (0, M7), (7, Dom), (3, Maj), (8, Maj), (2, Half), (7, Dom), (0, M6), (9, Half), (2, Half), (0, M6)
        };
        static int[] M7 => new[] { 3, 7, 10, 14 }; static int[] M6 => new[] { 3, 7, 9, 14 }; static int[] Half => new[] { 3, 6, 10, 12 }; static int[] Dom => new[] { 4, 10, 13, 15 }; static int[] Maj => new[] { 4, 7, 11, 14 };
        // The tune, two bars a line: eighths from the line's beginning, semitones over F (above middle C), how many eighths long. Lines: a, b (its answer), c (the bridge), d (the way home).
        static readonly (int At, int Note, int Long)[][] Tune =
        {
            new[] { (1, 12, 1), (2, 15, 1), (3, 17, 3), (6, 15, 1), (7, 12, 3), (11, 10, 1), (12, 12, 4) }, new[] { (1, 17, 1), (2, 18, 1), (3, 17, 2), (5, 15, 2), (7, 12, 2), (10, 10, 1), (11, 8, 1), (12, 7, 4) },
            new[] { (0, 19, 3), (3, 20, 1), (4, 19, 2), (7, 15, 3), (11, 17, 1), (12, 15, 1), (13, 12, 3) }, new[] { (1, 14, 1), (2, 12, 1), (3, 10, 2), (6, 7, 1), (7, 8, 1), (8, 10, 1), (9, 7, 1), (10, 12, 6) }
        };
        static readonly int[] Order = { 0, 1, 0, 3, 2, 2, 0, 3 };
        static double Hz(double semitones) => 174.614 * Math.Pow(2, semitones / 12);      // from the F under middle C
        /// When an eighth falls: long and short, as one swings at this pace.
        static double Eighth(double e) { double whole = Math.Floor(e / 2), rest = e - whole * 2; return (whole + (rest >= 1 ? .64 + (rest - 1) * .36 : rest * .64)) * Beat; }

        internal static float[] Make()
        {
            double bar = Beat * 4; int n = (int)(Bars * bar * Rate); var y = new double[n]; var rng = new Random(1925); double R() => rng.NextDouble() * 2 - 1;
            void Note(double at, double seconds, Func<double, double> play) { int from = (int)(at * Rate), count = (int)(seconds * Rate); for (int k = 0; k < count; k++) y[((from + k) % n + n) % n] += play(k / (double)Rate); }
            for (int b = 0; b < Bars; b++)
            {
                var (root, of) = Way[b % 16]; var next = Way[(b + 1) % 16]; double t0 = b * bar;
                // The bass walks: root, a note of the chord, another, and a step that leans on what comes.
                int low = root > 6 ? root - 24 : root - 12; int[] walk = { low, low + of[b % 2 == 0 ? 0 : 1], low + of[1], (next.Root > 6 ? next.Root - 24 : next.Root - 12) + (b % 3 == 0 ? 1 : -1) };
                for (int q = 0; q < 4; q++) { double f = Hz(walk[q]), late = .010 + .006 * R(), loud = .30 * (q % 2 == 0 ? 1 : .88); Note(t0 + q * Beat + late, .62, t => { double a = Math.Min(1, t * 160) * Math.Exp(-t * 3.4) * Math.Min(1, (.62 - t) * 40); return loud * a * (Math.Sin(2 * Math.PI * f * t) + .42 * Math.Exp(-t * 6) * Math.Sin(4 * Math.PI * f * t) + .16 * Math.Exp(-t * 14) * Math.Sin(6 * Math.PI * f * t)); }); }
                // The piano says little: short chords beside the beat, now and then one that stays.
                var hits = (b % 4) switch { 0 => new[] { (0.0, 1.1), (3.0, .35) }, 1 => new[] { (3.0, .9) }, 2 => new[] { (1.0, .3), (4.0, .8) }, _ => new[] { (0.0, .3), (5.0, 1.0) } };
                foreach (var (e, hold) in hits) for (int k = 0; k < of.Length; k++) { double f = Hz(root > 6 ? root - 12 + of[k] : root + of[k]), at = t0 + Eighth(e) + .004 * k + .006 * R(), loud = .050 * (1 + .25 * R()); Note(at, hold + .5, t => { double a = Math.Min(1, t * 220) * Math.Exp(-t * 2.6) * (t > hold ? Math.Exp(-(t - hold) * 16) : 1); return loud * a * (Math.Sin(2 * Math.PI * f * t) + .5 * Math.Exp(-t * 3) * Math.Sin(2 * Math.PI * 2.001 * f * t) + .22 * Math.Exp(-t * 7) * Math.Sin(2 * Math.PI * 3.003 * f * t)); }); }
                // Brushes: a wide stroke on every beat, a tap on two and four, the cymbal's long and short.
                for (int q = 0; q < 4; q++) { double s = 0, h = 0; int beat = q; Note(t0 + q * Beat, Beat, t => { double x = R(); s += (x - s) * .35; h = x - s; double u = t / Beat; return .020 * h * Math.Sin(Math.PI * u) * (beat % 2 == 0 ? .8 : 1.15); }); if (q % 2 == 1) { double p = 0; Note(t0 + q * Beat, .16, t => { double x = R(); p += (x - p) * .5; return .085 * p * Math.Exp(-t * 34); }); } foreach (double e in q % 2 == 1 ? new[] { 0.0, 1.0 } : new[] { 0.0 }) { double last = 0; Note(t0 + Eighth(q * 2 + e), .22, t => { double x = R(), d = x - last; last = x; return .013 * d * Math.Exp(-t * 17); }); } }
            }
            // The vibraphone: a soft mallet, two partials, its fans turning slowly.
            for (int l = 0; l < Bars / 2; l++) foreach (var (at, note, wide) in Tune[Order[l % Order.Length]])
            {
                // The second time round it leaves some notes out and leans on others.
                if (l >= 8 && (l * 7 + at * 3) % 11 == 0) continue; double f = Hz(note + (l >= 8 && at == 3 ? 12 : 0)), when = l * 2 * bar + Eighth(at) + .012 * R(), hold = Eighth(at + wide) - Eighth(at), loud = .105 * (1 + .2 * R());
                Note(when, hold + 1.1, t => { double a = Math.Min(1, t * 260) * Math.Exp(-t * 1.5) * (t > hold ? Math.Exp(-(t - hold) * 5) : 1); return loud * a * (1 + .16 * Math.Sin(2 * Math.PI * 4.6 * (when + t))) * (Math.Sin(2 * Math.PI * f * t) + .28 * Math.Exp(-t * 4.5) * Math.Sin(2 * Math.PI * 3.98 * f * t) + .05 * Math.Exp(-t * 26) * Math.Sin(2 * Math.PI * 9.8 * f * t)); });
            }
            // The disc: a hole a hair beside the middle (the pitch sways once a turn), a horn that knows neither deep nor high, dust in the groove.
            var made = new float[n]; double lowPass = 0, lowPass2 = 0, deep = 0, most = 0, turn = 60 / 78.0, dust = 0; int turns = (int)Math.Round(Bars * bar / turn); double w = 2 * Math.PI * turns / n;
            for (int pass = 0; pass < 2; pass++) for (int k = 0; k < n; k++)
            {
                double at = k + 9 * Math.Sin(w * k) + 3 * Math.Sin(2 * w * k + 1); int i = (int)Math.Floor(at); double f = at - i, x = y[((i % n) + n) % n] * (1 - f) + y[(((i + 1) % n) + n) % n] * f; deep += (x - deep) * .062; x -= deep; x = Math.Tanh(x * 1.5) / 1.5; lowPass += (x - lowPass) * .62; lowPass2 += (lowPass - lowPass2) * .70; dust *= .72; double r = rng.NextDouble(); if (r < .00030) dust += (rng.NextDouble() - .5) * .10; else if (r > .99995) dust += (rng.NextDouble() - .5) * .30; double o = lowPass2 + dust + .0028 * R(); if (pass == 1) { made[k] = (float)o; most = Math.Max(most, Math.Abs(o)); }
            }
            float up = (float)(.80 / Math.Max(most, 1e-6)); for (int k = 0; k < n; k++) made[k] *= up; return made;
        }
    }
}
