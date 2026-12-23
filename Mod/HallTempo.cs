using System;

namespace StarlightCabaret
{
    // The beat of the music on the hall's speakers, for the hall's lights. Fed one 20 ms window at a time (DjBeat's), never a
    // frame: the result is the same at 4 and at 144 frames a second. No Unity here, so the tests feed it tracks (ci/tempo).
    //
    // 2.30 took the best lag of the onsets' autocorrelation, then looked for the phase: four seconds and more to a lock, five to
    // seven after a change of track, and a syncopated song (hip-hop, a break) could hold a lag of three quarters of a beat for
    // good. 2.35 keeps a probability for every bar the music could be in instead (a bar-pointer filter): each length of bar from
    // 60 to 190 BPM (four beats to it, and three), each place in it. A window moves every bar on by 20 ms and weighs it by what
    // was heard: a kick is likely on the one and the three, a snare on two and four, something on the eighths, little between.
    // Beside them stands «no beat at all», which explains talk and noise better than any bar does. So tempo, phase, the bar's
    // place and whether there is a beat come out together, after three or four beats, and a half or double tempo is told by
    // where kick and snare fall.
    //
    // Cost: one pass over 20 thousand numbers a window; nothing is allocated after the start. In the game it runs on a thread of
    // its own (HallBeat.Post), the frame only reads.
    internal sealed class HallTempo
    {
        internal const float Hz = 50f;
        // Bars of four beats, 63 to 200 windows long (190 to 60 BPM), and of three, 48 to 135: every length where a window is more
        // than a hundred-and-fortieth of the bar, every second and third above.
        const int Four0 = 63, Four1 = 200, Three0 = 48, Three1 = 135;
        static readonly int[] Fours = Lengths(Four0, Four1), Threes = Lengths(Three0, Three1); static readonly int Lines = Fours.Length + Threes.Length;
        static int[] Lengths(int from, int to) { var l = new System.Collections.Generic.List<int>(); for (int m = from; m <= to; m += m < 140 ? 1 : m < 170 ? 2 : 3) l.Add(m); return l.ToArray(); }
        internal sealed class Shape { internal int[] Start, Length, Beats; internal byte[] Class; internal float[] Prior, Even; internal float NoneEven; internal int States; }
        internal static Shape shape;
        internal static double Given = .4, None = 1.0, Temper = .68, OnAt = .66, OffAt = .45, Hit = 1.9, HitOff = 1.35, Bend = .7, Mid = .45; // SWEEP
        const int Classes = 10;
        // How likely something is heard at each place of a bar: the bass, the middle, anything. Places: the one, the three (two
        // later), the backbeat, an eighth, a sixteenth, between; the windows beside a beat; the one and the others of three.
        //                                    one   three  back   8th    16th   none   besideA besideB one/3  else/3
        static readonly float[] LowAt = {     .78f, .62f,  .36f,  .20f,  .12f,  .025f, .20f,   .10f,   .80f,  .22f };
        static readonly float[] MidAt = {     .36f, .36f,  .74f,  .20f,  .14f,  .025f, .10f,   .22f,   .50f,  .28f };
        static readonly float[] AnyAt = {     .85f, .80f,  .82f,  .28f,  .16f,  .035f, .26f,   .26f,   .85f,  .55f };
        readonly float[] p, sums = new float[Lines]; readonly int[] turned = new int[Lines]; readonly float[] edge = new float[4 * 400]; readonly float[] like = new float[Classes];
        float none = .5f, noneEven;

        static Shape Make()
        {
            var s = new Shape { Start = new int[Lines], Length = new int[Lines], Beats = new int[Lines], Even = new float[Lines] }; int at = 0, l = 0;
            for (; l < Lines; l++) { bool four = l < Fours.Length; int m = four ? Fours[l] : Threes[l - Fours.Length]; s.Start[l] = at; s.Length[l] = m; s.Beats[l] = four ? 4 : 3; at += m; }
            s.States = at; s.Class = new byte[at]; s.Prior = new float[at]; double all = 0;
            for (l = 0; l < Lines; l++)
            {
                int m = s.Length[l], n = s.Beats[l]; double beat = m / (double)n, bpm = 60 * Hz / beat, o = Math.Log(bpm / 128, 2) / .45, gap = m < 140 ? 1 : m < 170 ? 2 : 3, w = (Math.Exp(-.5 * o * o) / m / beat * (n == 3 ? 2 : 1) + 1e-7) * gap;
                for (int i = 0; i < m; i++)
                {
                    s.Prior[s.Start[l] + i] = (float)w; all += w;
                    double b = i / beat; int near = (int)Math.Round(b); double off = Math.Abs(b - near) * beat, e = b * 2, off8 = Math.Abs(e - Math.Round(e)) * beat / 2, x = b * 4, off16 = Math.Abs(x - Math.Round(x)) * beat / 4; int k = near % n; byte c;
                    if (off <= .75) c = (byte)(n == 3 ? k == 0 ? 8 : 9 : k == 0 ? 0 : k == 2 ? 1 : 2);
                    else if (off <= 1.75) c = (byte)(n == 3 ? k == 0 ? 6 : 7 : (k & 1) == 0 ? 6 : 7);
                    else if (off8 <= .75) c = 3; else if (off16 <= .75) c = 4; else c = 5;
                    s.Class[s.Start[l] + i] = c;
                }
            }
            for (int i = 0; i < at; i++) s.Prior[i] = (float)(s.Prior[i] / all);
            // Silence where a stroke may come counts against a bar, and a quick bar has more such places a second: without this
            // every plain four-on-the-floor would be taken at half its tempo. Most of the difference is given back.
            for (l = 0; l < Lines; l++)
            {
                double quiet = 0; for (int i = 0; i < s.Length[l]; i++) { int c = s.Class[s.Start[l] + i]; quiet += Math.Log((1 - LowAt[c]) * (1 - MidAt[c]) * (1 - AnyAt[c])); }
                s.Even[l] = (float)Math.Exp(-Temper * Given * quiet / s.Length[l]);
            }
            s.NoneEven = s.Even[Array.IndexOf(Fours, 100)];
            return s;
        }

        long n; double origin; float period; bool phased; int off; float peakLow, peakMid, peakAny, meanLow, meanMid, meanAny;
        float fastDb = -90, peakDb = -90, slowDb = -90; double heard = -100, sure = 0, unsure = 0;
        internal HallTempo() { shape = shape ?? Make(); p = new float[shape.States]; noneEven = (float)Math.Pow(shape.NoneEven, None); Start(); }
        void Start() { for (int i = 0; i < p.Length; i++) p[i] = .5f * shape.Prior[i]; Array.Clear(turned, 0, Lines); rescale = 1; none = .5f; peakLow = peakMid = .8f; peakAny = 1; meanLow = meanMid = meanAny = .08f; }

        /// Seconds of audio analysed so far (the clock everything below is in).
        internal double Clock => n / (double)Hz;
        /// Beats per minute, 0 until a tempo was found.
        internal float Bpm => period > 0 ? 60f * Hz / period : 0;
        internal bool Locked => phased;
        /// Music with a beat on the speakers now (loud enough, and a bar explains it better than none).
        internal bool Music { get; private set; }
        /// 0..1, how loud the programme has been over the last seconds (-42 to -14 dBFS).
        internal float Energy { get; private set; }
        /// (2.30.2) The loudness over ~0.16 s on Energy's scale.
        internal float Loud => Clamp01((fastDb + 42f) / 28f);
        /// Changes whenever the beat clock starts anew (another phase or tempo): beats counted before it mean nothing after.
        internal int Epoch { get; private set; }
        /// False when the world says nothing is playing: no beat, at once, whatever the speakers carry (somebody talking).
        internal bool Playing = true;
        /// 0..1: how much of the probability is on this beat (tempo and phase), against every other bar and no beat at all.
        internal float Confidence { get; private set; }
        /// 0..1: how much is on bars of three, and on beat k of the clock being the bar's first (HallBeat settles it with more).
        internal float Three { get; private set; }
        internal readonly float[] OneAt = new float[4]; float threes;
        /// The confidence over the last second: music's stays up, a voice's comes and goes with its syllables.
        internal float Steady { get; private set; }
        internal float NoBeat => none * rescale;
        double age;
        /// 0..1, fast and loud music lately (2 s).
        internal float Drive { get; private set; }

        // A new song or room should not inherit the previous one's beat. The audio clock runs on.
        internal void ResetRhythm()
        {
            Start(); period = 0; phased = false; Music = false; NewClock(); Confidence = Steady = 0; sure = unsure = 0;
            fastDb = slowDb = peakDb = -90; heard = -100; Energy = Drive = 0;
        }

        void NewClock() { Epoch++; age = 0; onSum = onN = 0; threes = .3f; }

        // Heard or not, as odds: how much likelier a rise this strong is when something was struck than when nothing was.
        static float Odds(float rise, ref float peak, ref float mean)
        {
            peak = Math.Max(peak * .9965f, rise); float a = (float)Math.Pow(rise / Math.Max(.6f, peak), Bend);
            mean += (Math.Min(1, a * 1.4f) - mean) * .012f;
            return Math.Min(22f, .06f + (float)Math.Exp(9.5 * (a - Mid)) * .9f);
        }

        // The filter's own numbers: nobody else reads them, so a reader need not wait for this part.
        float struck;
        internal void Weigh(float any, float low, float mid)
        {
            float al = Odds(Good(low), ref peakLow, ref meanLow), am = Odds(Good(mid), ref peakMid, ref meanMid); struck = Odds(Good(any), ref peakAny, ref meanAny); Step(al, am, struck);
        }
        /// One window, both parts (the tests).
        internal void Window(float any, float rms, float low, float mid, float bass) { Weigh(any, low, mid); Take(rms, bass); }
        /// One 20 ms window: onset strengths (all, the bass's, the middle's, >= 0) and RMS level (linear, full scale 1).
        internal void Take(float rms, float bass)
        {
            n++;
            float db = 20f * (float)Math.Log10(Math.Max(1e-6f, rms));
            fastDb += (db - fastDb) * .12f;                          // ~0.16 s
            slowDb += (db - slowDb) * (db > slowDb ? .012f : .006f); // ~1.7 s up, 3 s down
            Energy = Clamp01((slowDb + 42f) / 28f);
            peakDb = Math.Max(db, peakDb - 20f / Hz);
            if (db > -64f) heard = Clock;
            Struck(struck); Listen(rms, bass);
            if (n % 2 == 0) Look();
            double silent = Clock - heard;
            bool loud = peakDb > (Music ? -58f : -50f) && silent < Math.Max(.4, period > 0 ? 1.13 * period / Hz + .06 : 0);
            // Taken once it has been the likely story for half a second, dropped after a second of doubt; at once in silence.
            Steady += ((phased ? Confidence : 0) - Steady) * (1 / (.7f * Hz)); age += 1 / Hz;
            bool good = phased && (Music ? Steady > OffAt && OnBeat > (Drums ? HitOff : 2) && (Voice < .5f || Steady > .8f) : Steady > (Drums && OnBeat > 3.6f ? .5f : OnAt) && OnBeat > Hit && age > .8 && (Voice < .5f || Steady > .8f && OnBeat > 3.2f && age > 5) && (Drums || Steady > .75f && OnBeat > 3.2f && age > 2.5));
            if (good) { sure += 1 / Hz; unsure = 0; } else { unsure += 1 / Hz; if (unsure > .25) sure = 0; }
            if (!loud || !Playing) Music = false; else if (!Music) Music = sure > .4; else if (unsure > .6) Music = false;
            float drive = Music ? Clamp01((Bpm - 110f) / 30f) * Clamp01((Energy - .45f) / .3f) : 0;
            Drive += (drive - Drive) * (1 / (2f * Hz));
        }
        // The strokes against the clock as it stood before they came: how much more of them falls on its beats than anywhere, over
        // the last few seconds. Any run of syllables can be given a tempo after the fact; none keeps to it.
        void Struck(float odds)
        {
            float v = Math.Min(8, odds); const float keep = .991f; allSum = allSum * keep + v; allN = allN * keep + 1; onSum *= keep; onN *= keep;
            if (phased) { double b = ((n - .5) / Hz - origin) * Hz / period, off = Math.Abs(b - Math.Round(b)) * period; if (off < 1.6) { onSum += v; onN++; } }
            OnBeat = onN > 0 ? (onSum + 2.5f) / (onN + 2.5f) / Math.Max(.05f, (allSum + 6) / (allN + 6)) : 0;
        }
        float allSum, allN, onSum, onN;
        // Is this somebody talking? A drum track carries a third or more of its power in the bass, a voice a tenth to a quarter; and
        // a voice stops between its words, where the pads and strings of a song without drums do not. (Measured: ci/tempo, voices of
        // the system's speech and forty tracks. The two together part them all.)
        void Listen(float rms, float bass)
        {
            bassPower = bassPower * .993f + bass * bass; allPower = allPower * .993f + rms * rms; bassLate = bassLate * .97f + bass * bass; allLate = allLate * .97f + rms * rms;
            level += (rms - level) * .5f; levels[n % levels.Length] = level;
            if (n % 10 != 0) return;
            int len = (int)Math.Min(n, levels.Length); float mean = 0; for (int i = 0; i < len; i++) mean += levels[i]; mean /= len;
            int low = 0; for (int i = 0; i < len; i++) if (levels[i] < .35f * mean) low++;
            float share = allPower > 1e-9f ? bassPower / allPower : 0; Drums = share > .28f;
            float voice = Drums || len < 50 ? 0 : Clamp01((low / (float)len - .05f) / .08f); Voice += (voice - Voice) * .3f;
            // The last second alone: a song that ends in talk is let go of at once.
            int late = 0, tail = Math.Min(len, 60); for (int i = 0; i < tail; i++) if (levels[((n - i) % levels.Length + levels.Length) % levels.Length] < .35f * mean) late++;
            Talk = allLate > 1e-9f && bassLate / allLate < .24f && late > .08f * tail ? Math.Min(1, Talk + .25f) : Math.Max(0, Talk - .25f);
        }
        readonly float[] levels = new float[125]; float level, bassPower, allPower, bassLate, allLate;
        /// The bass is a drum track's; 0..1, how much this is like talk.
        internal bool Drums { get; private set; }
        internal float Voice { get; private set; }
        internal float Talk { get; private set; }
        /// How many times more is struck on the beats than on average (1: no beat; a drum track 3 and more).
        internal float OnBeat { get; private set; }
        static float Good(float v) => float.IsNaN(v) || v < 0 ? 0 : v;

        // Every bar a window on, weighed by what was heard. In place: a bar's start turns (`turned`) instead of its numbers moving,
        // and the sum of them all is put right with the next window's weights.
        float rescale = 1;
        void Step(float low, float mid, float any)
        {
            var s = shape;
            for (int c = 0; c < Classes; c++)
            {
                float l = (1 - LowAt[c] + LowAt[c] * low) * (1 - MidAt[c] + MidAt[c] * mid) * (1 - AnyAt[c] + AnyAt[c] * any);
                like[c] = (float)Math.Exp(Temper * Math.Log(l));   // the three hear much of the same
            }
            // No beat: the same number of strokes, anywhere.
            float ml = .03f + .9f * meanLow, mm = .03f + .9f * meanMid, ma = .04f + .9f * meanAny;
            float ln = (float)Math.Exp(Temper * Math.Log((1 - ml + ml * low) * (1 - mm + mm * mid) * (1 - ma + ma * any))) * noneEven;
            // A thousandth of it all starts again somewhere every window: that is how another song is found.
            const float leak = .0012f, toBeat = .0035f, toNone = .0012f; double total = 0;
            float was = none * rescale, fresh = leak + was * toBeat, keep = (1 - leak - toNone) * rescale;
            // What comes to each beat of every length, before anything is moved on.
            int four = Fours.Length;
            for (int l = 0; l < Lines; l++) { int at = s.Start[l], m = s.Length[l], n = s.Beats[l], t = turned[l]; for (int k = 0; k < n; k++) { int i = k * m / n - 1 - t; while (i < 0) i += m; edge[4 * l + k] = p[at + i]; } }
            for (int l = 0; l < Lines; l++)
            {
                int at = s.Start[l], m = s.Length[l], beats = s.Beats[l], t = turned[l] = (turned[l] + 1) % m;
                // At each beat a bar may turn out a window longer or shorter (a drummer, or a tempo between two lengths); the share
                // grows with the beat, so that no tempo loses more of itself a second than another.
                float turn = .0024f * m / beats; bool up = l > 0 && l != four, down = l < Lines - 1 && l != four - 1;
                for (int k = 0; k < beats; k++)
                {
                    int i = k * m / beats - t; if (i < 0) i += m;
                    p[at + i] = (1 - 2 * turn) * edge[4 * l + k] + turn * ((up ? edge[4 * (l - 1) + k] : 0) + (down ? edge[4 * (l + 1) + k] : 0));
                }
                // Place i of the bar is kept at i - t: two runs.
                float even = s.Even[l], add = fresh * s.Prior[at], sum = 0; var cls = s.Class;
                for (int k = 0; k < Classes; k++) weigh[k] = like[k] * even;
                for (int i = at + m - t, c = at, e = at + m; i < e; i++, c++) { float v = (p[i] * keep + add) * weigh[cls[c]]; p[i] = v; sum += v; }
                for (int i = at, c = at + t, e = at + m; c < e; i++, c++) { float v = (p[i] * keep + add) * weigh[cls[c]]; p[i] = v; sum += v; }
                sums[l] = sum; total += sum;
            }
            float no = (was * (1 - toBeat) + toNone * (1 - was)) * ln; total += no;
            rescale = (float)(1 / Math.Max(1e-30, total)); none = no;
            for (int l = 0; l < Lines; l++) sums[l] *= rescale;
        }
        readonly float[] weigh = new float[Classes];

        // The beat the bars agree on: for every length, how much of it stands at one place of the beat (a turn of the circle a beat, the
        // probabilities added up as arrows); the tempo whose arrows make the longest, three and four beats to the bar alike.
        readonly float[] ax = new float[Lines], ay = new float[Lines], bx = new float[Lines], by = new float[Lines];
        void Look()
        {
            var s = shape;
            for (int l = 0; l < Lines; l++)
            {
                ax[l] = ay[l] = bx[l] = by[l] = 0; if (sums[l] < 1e-4f) continue;
                int at = s.Start[l], m = s.Length[l]; double turn = 2 * Math.PI * s.Beats[l] / m; float cs = (float)Math.Cos(turn), sn = (float)Math.Sin(turn), a = 1, b = 0, cc = 0, zz = 0, dd = 0, yy = 0;
                for (int i = 0, r = turned[l] == 0 ? 0 : m - turned[l]; i < m; i++) { float v = p[at + r]; if (++r == m) r = 0; cc += v * a; zz += v * b; dd += v * (a * a - b * b); yy += v * 2 * a * b; float t = a * cs - b * sn; b = a * sn + b * cs; a = t; }
                ax[l] = cc * rescale; ay[l] = zz * rescale; bx[l] = dd * rescale; by[l] = yy * rescale;
            }
            // Even strokes held at half their tempo: every second one may as well be the beat, and the two stories cancel out. Their
            // half-beats agree all the same (the second arrow, twice round a beat): that is the beat.
            int best = -1; bool half = false; float top = 0;
            for (int l = 0; l < Lines; l++)
            {
                if (sums[l] < 1e-3f) continue; float x = 0, y = 0, x2 = 0, y2 = 0, beat = s.Length[l] / (float)s.Beats[l];
                for (int k = 0; k < Lines; k++) if (sums[k] >= 1e-4f && Math.Abs(s.Length[k] / (float)s.Beats[k] / beat - 1) <= .035f) { x += ax[k]; y += ay[k]; x2 += bx[k]; y2 += by[k]; }
                float one = x * x + y * y, two = beat / 2 >= Four0 / 4f ? .5f * (x2 * x2 + y2 * y2) : 0; if (one > top) { top = one; best = l; half = false; } if (two > top) { top = two; best = l; half = true; }
            }
            if (best < 0) return;
            // A waltz's beats go two at a time as well as any: held in threes and still finding its strokes, it is not given up for half.
            if (!half && phased && threes > .3f && OnBeat > 2.2f && Math.Abs(s.Length[best] / (float)s.Beats[best] / (2 * period) - 1) < .045f && bx[best] * bx[best] + by[best] * by[best] > .3f * sums[best] * sums[best]) half = true;
            double c = 0, z = 0, w = 0, len = 0; { float beat = s.Length[best] / (float)s.Beats[best]; for (int l = 0; l < Lines; l++) { float each = s.Length[l] / (float)s.Beats[l]; if (sums[l] < 1e-4f || Math.Abs(each / beat - 1) > .035f) continue; c += half ? bx[l] : ax[l]; z += half ? by[l] : ay[l]; w += sums[l]; len += each * sums[l]; } }
            double each1 = len / w / (half ? 2 : 1); Confidence = (float)Math.Sqrt(c * c + z * z);
            if (Confidence < .3f) return;
            double now = Math.Atan2(z, c) / (2 * Math.PI);   // beats past the last one, at this window
            // The window heard last covers the 20 ms before Clock; a rise shows in the window it falls in.
            double at0 = n - .5 + Bias;
            if (!phased || Math.Abs(each1 / period - 1) > .06)
            {
                if (Confidence < .45f) { return; }
                if (phased && ++off < 12) return;
                period = (float)each1; origin = (at0 - now * period) / Hz; phased = true; off = 0; NewClock();
            }
            else
            {
                double b = (at0 / Hz - origin) * Hz / period, err = now - b; err -= Math.Round(err);
                if (Math.Abs(err) > .2 && Confidence > .5f) { if (++off >= 12) { origin = (at0 - now * each1) / Hz; period = (float)each1; NewClock(); off = 0; } return; }
                if (off > 0) off--;
                // The clock is drawn to it, never set: about a third of a second for the phase, a second for the tempo.
                double count = b + err * .10; period += (float)(.04 * (each1 - period)); origin = at0 / Hz - count * period / Hz;
            }
            // Which beat of the clock the bars begin on.
            double nowB = (at0 / Hz - origin) * Hz / period; Three = 0; for (int k = 0; k < 4; k++) OneAt[k] = 0; float all = 0;
            for (int l = 0; l < Lines; l++)
            {
                float each = s.Length[l] / (float)s.Beats[l]; if (Math.Abs(each / period - 1) > .035f || sums[l] < 1e-5f) continue; all += sums[l];
                if (s.Beats[l] == 3) { Three += sums[l]; continue; }
                int at = s.Start[l], m = s.Length[l]; for (int i = 0, r = turned[l] == 0 ? 0 : m - turned[l]; i < m; i++) { float v = p[at + r] * rescale; if (++r == m) r = 0; if (v < 1e-6f) continue; long one = (long)Math.Round(nowB - i / (double)each); OneAt[(int)((one % 4 + 4) % 4)] += v; }
            }
            if (all > .05f) threes += (Three / all - threes) * .02f;
            if (all > 0) { Three /= all; for (int k = 0; k < 4; k++) OneAt[k] /= all; }
        }
        // Windows from a drum's stroke to where its rise is read (measured, ci/tempo).
        internal const float Bias = 0f;

        internal double Origin => origin;
        internal float PaceBpm => Bpm;
        /// A beat, seconds (0: none), when beat b falls, and the beat clock at `at` (Clock seconds): whole numbers are beats.
        internal float PacePeriod => period > 0 ? period / Hz : 0;
        internal double PaceTime(double b) => origin + b * PacePeriod;
        internal double PaceBeats(double at) => period > 0 ? (at - origin) * Hz / period : 0;

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
