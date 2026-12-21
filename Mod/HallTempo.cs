using System;

namespace StarlightCabaret
{
    // The beat of the music on the hall's speakers, for the hall's lights (2.30). Up to 2.29 the lights took the loudness
    // of whoever was on the speakers frame by frame (times six, so nearly always at the top) and sped the movers up with it:
    // every syllable and every hi-hat moved them. This finds the tempo instead, locks to the beats and says when a change
    // may happen, so the lights move on the beat and at most a couple of times a second.
    //
    // Fed one 20 ms window at a time (DjBeat's: an onset strength and a level), never a frame: the result is the same at 4
    // and at 144 frames a second. No Unity here, so the tests feed it synthetic tracks (ci/tempo).
    //
    // Tempo: the onset envelope of the last 6.4 s, autocorrelated over 56-200 BPM every quarter second, the lag and its double
    // summed (a beat repeats a bar later too), with a soft preference for 80-150 BPM. A new tempo is taken only after it has
    // won for 2 s (4 s for the half or double of the current one), so it does not flip between octaves bar by bar.
    // Phase: a comb over the last 4 s finds where the beats fall; the beat clock is pulled a third of the way to it at each
    // look. Locked once three looks in a row agree within a tenth of a beat.
    // Music or not: loud enough, and the last 2 s have their onsets on the predicted beats (speech and noise do not), both
    // with hysteresis; silence drops it within 0.3 s, talking over a stopped track within about a second.
    internal sealed class HallTempo
    {
        internal const float Hz = 50f;
        const int N = 320, MinLag = 15, MaxLag = 54, Every = 12;
        /// No look changes faster than this (aim, colour), at any tempo and in any mode.
        internal const float MinStepSeconds = .34f;
        /// Intensity breathing: one pulse per beat up to this tempo, every other beat above it (always under 2.5 Hz).
        internal const float PulseMaxBpm = 150f;

        readonly float[] onset = new float[N];
        readonly float[] x = new float[N], ac = new float[4 * MaxLag + 2];
        long n;
        float fastDb = -90, peakDb = -90, slowDb = -90; double heard = -100;
        float period, candidate; int votes, octaveVotes, agree;
        double origin; bool phased;
        float conf, regular, predicted, density; int offBeat;
        readonly float[] comb = new float[2 * MaxLag + 4];
        bool loud, periodic;

        /// Seconds of audio analysed so far (the clock everything below is in).
        internal double Clock => n / (double)Hz;
        /// Beats per minute, 0 until a tempo was found.
        internal float Bpm => period > 0 ? 60f * Hz / period : 0;
        internal bool Locked => agree >= 3 && period > 0;
        /// Music with a beat on the speakers now (loud enough, periodic, locked).
        internal bool Music { get; private set; }
        /// 0..1, how loud the programme has been over the last seconds (-42 to -14 dBFS).
        internal float Energy { get; private set; }
        /// (2.30.2) The loudness over ~0.16 s on Energy's scale: the show rig's blinders hear a drop with it.
        internal float Loud => Clamp01((fastDb + 42f) / 28f);
        /// 0..1, how much the lights follow the music now: up over 1.5 s once a beat is found, down within 0.6 s.
        internal float Activity { get; private set; }
        /// Counts the look's changes; StepAt is when the last one began (Clock seconds).
        internal int Step { get; private set; }
        internal double StepAt { get; private set; } = -100;
        /// Beats between changes: 4 calm (one a bar), 2 lively; doubled while that would be quicker than MinStepSeconds.
        internal int StepBeats = 4;
        /// False when the world says no deck is playing (the DJ stopped the track, or there is no DJ): no beat, at once,
        /// whatever the speakers carry (the DJ or the host talking).
        internal bool Playing = true;
        internal float Confidence => conf;
        internal float Regularity => regular;
        internal float OnBeat => predicted;
        /// Onsets a second lately (a kick-snare ballad 3-4, a break or drum and bass with hats 6 and more).
        internal float Density => density;

        // A new deck or room should not inherit a previous track's phase or confidence.
        // Keep the absolute audio clock and step counter monotonic for HallMoves.
        internal void ResetRhythm()
        {
            Array.Clear(onset, 0, onset.Length);
            period = candidate = conf = regular = predicted = density = musicFor = 0;
            votes = octaveVotes = agree = offBeat = 0;
            paceX = 1;
            phased = loud = periodic = Music = Busy = false;
            fastDb = slowDb = peakDb = -90;
            heard = -100;
            Energy = Drive = 0;
        }

        /// One 20 ms window: onset strength (>= 0) and RMS level (linear, full scale 1).
        internal void Window(float onsetStrength, float rms)
        {
            onset[n % N] = float.IsNaN(onsetStrength) ? 0 : Math.Max(0, onsetStrength);
            n++;
            float db = 20f * (float)Math.Log10(Math.Max(1e-6f, rms));
            fastDb += (db - fastDb) * .12f;                       // ~0.16 s
            slowDb += (db - slowDb) * (db > slowDb ? .008f : .006f); // ~2.5-3 s
            Energy = Clamp01((slowDb + 42f) / 28f);
            // The loudest window lately, falling 20 dB a second: the gaps between a kick's hits are not a pause.
            peakDb = Math.Max(db, peakDb - 20f / Hz);
            if (db > -64f) heard = Clock;
            if (n % Every == 0) Look();
            // A sparse arrangement can be silent between notes. Bridge only a known
            // slow pulse, never a stopped deck or an unconfirmed rhythm.
            double gap = Locked && period > 32 ? Math.Min(1.13, period / Hz + .06) : .4;
            if (Clock - heard > gap) { Music = false; loud = false; }
            if (!Playing) { Music = false; periodic = false; }
            float target = Music ? 1 : 0;
            Activity = target > Activity ? Math.Min(target, Activity + 1 / (1.5f * Hz)) : Math.Max(target, Activity - 1 / (.6f * Hz));
            // Fast and loud (a pace of 110 BPM and up, rising to 140; the programme over -28 dBFS): the lights get busier, over
            // about two seconds, with hysteresis. Slow music never does, however loud.
            float drive = Music ? Clamp01((PaceBpm - 110f) / 30f) * Clamp01((Energy - .45f) / .3f) : 0;
            Drive += (drive - Drive) * (1 / (2f * Hz));
            if (Drive > .6f) Busy = true; else if (Drive < .4f) Busy = false;
            musicFor = Music ? musicFor + 1 / Hz : 0;
            // A beat held for a second before the first change: a moment of chance regularity in talk or noise changes nothing.
            if (Music && Locked && musicFor >= 1f)
            {
                double beats = PaceBeats(Clock);
                int each = StepBeats < 1 ? 1 : StepBeats;
                if (Busy && each > 1) each /= 2;
                float beat = 60f / PaceBpm;
                while (each * beat < MinStepSeconds) each *= 2;
                stepEach = each;
                // On a beat that ends a group of `each` (within one window), and never sooner than MinStepSeconds.
                double into = beats - Math.Floor(beats / each) * each;
                if (into < 1.2 / Hz * PaceBpm / 60 && Clock - StepAt >= Math.Max(MinStepSeconds, each * beat * .75f)) { Step++; StepAt = Clock; }
            }
        }

        /// The tempo the lights keep: the locked tempo, or twice it when the lock is a slow half (under 95) of a dense, fast
        /// groove (an amen break or jungle felt at half time: 3.5 onsets a beat and more).
        internal float PaceBpm => Bpm * paceX;
        internal double PaceBeats(double at) => Beats(at) * paceX;
        /// 0..1, fast and loud music lately (2 s); Busy: it is (hysteresis .6 / .4), the lights change twice as often.
        internal float Drive { get; private set; }
        internal bool Busy { get; private set; }
        int paceX = 1, stepEach = 4; float musicFor;
        /// The beat clock at `at` (Clock seconds): whole numbers are beats.
        internal double Beats(double at) => period > 0 ? (at - origin) * Hz / period : 0;
        /// 0..1, the breathing of the lights' intensity: 1 on the beat, a smooth cosine between (every other beat over
        /// PulseMaxBpm), so never faster than 2.5 Hz and never a flash.
        internal float Pulse(double at)
        {
            if (!Locked) return 0;
            int every = PaceBpm > PulseMaxBpm ? 2 : 1;
            double b = PaceBeats(at) / every; double f = b - Math.Floor(b);
            float c = .5f + .5f * (float)Math.Cos(2 * Math.PI * f);
            return c * c;
        }
        /// 0..1, the eased progress of the last change (smoothstep over up to 0.6 s), for blending the previous look to the new.
        internal float StepBlend(double at)
        {
            float len = Math.Min(.6f, Bpm > 0 ? stepEach * 60f / PaceBpm * .5f : .6f);
            float k = Clamp01((float)((at - StepAt) / Math.Max(.05f, len)));
            return k * k * (3 - 2 * k);
        }

        void Look()
        {
            int len = (int)Math.Min(n, N);
            if (len < 150) return;
            float mean = 0;
            // Smoothed over five windows (1 2 3 2 1), so a beat that falls between whole lags still lines up with itself.
            for (int k = 0; k < len; k++)
            {
                float v = 0;
                for (int d = -2; d <= 2; d++) { int j = Math.Min(len - 1, Math.Max(0, k + d)); v += (3 - Math.Abs(d)) * onset[(n - len + j) % N]; }
                x[k] = v / 9f; mean += x[k];
            }
            mean /= len;
            float a0 = 0;
            for (int k = 0; k < len; k++) { x[k] -= mean; a0 += x[k] * x[k]; }
            a0 /= len;
            if (a0 < 1e-9f) { conf = 0; regular = 0; Gate(); return; }
            int top = Math.Min(4 * MaxLag + 1, len - 40);
            for (int lag = MinLag / 2; lag <= top; lag++)
            {
                float s = 0; for (int k = lag; k < len; k++) s += x[k] * x[k - lag];
                ac[lag] = s / (len - lag) / a0;
            }
            // Every quarter of a window from MinLag to MaxLag, the multiples read between whole lags.
            float found = 0, bestScore = float.MinValue;
            for (float lag = MinLag; lag <= MaxLag; lag += .25f)
            {
                // The lag and its multiples: a beat repeats after two, three and four beats too, a lag of a beat and a half
                // (syncopation) mostly does not.
                float score = Ac(lag), weights = 1;
                for (int m = 2; m <= 4; m++) if (m * lag <= top) { float w = m == 3 ? .25f : .5f; score += w * Ac(m * lag); weights += w; }
                score /= weights;
                // A soft preference for 115 BPM; 140-180 is not forbidden (the octave check below decides it).
                double bpm = 60.0 * Hz / lag, o = Math.Log(bpm / 115.0, 2) / .9;
                score *= (float)(.55 + .45 * Math.Exp(-.5 * o * o));
                if (score > bestScore) { bestScore = score; found = lag; }
            }
            found = Octave(found, len);
            int best = (int)Math.Round(found);
            // The beat's own periodicity, or its bar's (two beats) where the octave check moved the lag off the autocorrelation's peak.
            conf = Math.Max(0, Math.Max(Ac(found), 2 * found <= top ? Ac(2 * found) : 0));
            // Onsets a second: peaks of the smoothed envelope over the mean plus half its spread, in the last 6.4 s.
            {
                float sd = (float)Math.Sqrt(a0), th = .5f * sd; int peaks = 0;
                for (int k = 1; k < len - 1; k++) if (x[k] > th && x[k] >= x[k - 1] && x[k] > x[k + 1]) peaks++;
                density += (peaks / (len / Hz) - density) * .3f;
                float perBeat = Bpm > 0 ? density / (Bpm / 60f) : 0;
                if (paceX == 1 && Bpm > 0 && Bpm < 95 && perBeat >= 3.5f) paceX = 2;
                else if (paceX == 2 && (Bpm >= 95 || perBeat < 3f)) paceX = 1;
            }
            if (conf > .08f) Adopt(found);
            if (period > 0) Phase();
            Gate();
        }

        // Where the onsets of the last 4 s fall on a comb of period `lag` (windows): how much the best phase stands out from
        // the average (`contrast`), and how strong the points half-way between its teeth are against the teeth (`mid`).
        void Comb(float lag, int len, out float contrast, out float mid)
        {
            float best = -1, sum = 0, bestMid = 0; int steps = 0;
            for (float phi = 0; phi < lag; phi += .5f, steps++)
            {
                float on = 0, half = 0;
                for (float at = phi; at < len - 2; at += lag) { on += Near(at); if (at + lag / 2 < len - 2) half += Near(at + lag / 2); }
                sum += on;
                if (on > best) { best = on; bestMid = half; }
            }
            contrast = sum > 1e-9f ? best / (sum / steps) : 0;
            mid = best > 1e-9f ? bestMid / best : 0;
        }
        // The strongest onset within a window either side of `at` windows ago.
        float Near(float at)
        {
            int i = (int)Math.Round(at); float m = 0;
            for (int j = Math.Max(0, i - 1); j <= i + 1; j++) m = Math.Max(m, onset[(n - 1 - j) % N]);
            return m;
        }
        // The autocorrelation's best lag may be a beat and a half (a syncopated kick), or twice or half the beat. A 2/3 lag
        // whose comb stands out nearly as well is the beat; then faster while the half-way points are nearly as strong as the
        // teeth (a snare on the off-beats of a half tempo, a click on every beat), slower while they are nearly empty.
        internal static Action<string> Trace;
        float Octave(float lag, int len)
        {
            if (len < 150) return lag;
            Comb(lag, len, out float c, out float m);
            if (Trace != null) { Comb(lag * 2 / 3, len, out float tc, out float tm); Comb(lag / 2, len, out float hc, out float hm); Comb(lag * 2, len, out float dc, out float dm); Trace($"ac {60 * Hz / lag:F1}: c {c:F2} m {m:F2} | 3/2 {60 * Hz / (lag * 2 / 3):F1}: c {tc:F2} m {tm:F2} | x2: c {hc:F2} m {hm:F2} | /2: c {dc:F2} m {dm:F2}"); }
            float two = lag * 2 / 3;
            if (two >= MinLag) { Comb(two, len, out float c2, out _); if (c2 >= .9f * c) { lag = two; Comb(lag, len, out c, out m); } }
            for (int k = 0; k < 2; k++)
            {
                if (lag / 2 >= MinLag && m >= .3f) { lag /= 2; Comb(lag, len, out c, out m); continue; }
                if (lag * 2 <= MaxLag) { Comb(lag * 2, len, out float c2, out float m2); if (m2 < .2f) { lag *= 2; c = c2; m = m2; continue; } }
                break;
            }
            return lag;
        }
        float Ac(float lag) { int i = (int)lag; float f = lag - i; return ac[i] * (1 - f) + ac[Math.Min(i + 1, ac.Length - 1)] * f; }
        void Adopt(float found)
        {
            if (period <= 0)
            {
                if (candidate > 0 && Math.Abs(found / candidate - 1) < .04f) { if (++votes >= 2) { period = found; phased = false; votes = 0; } }
                else { candidate = found; votes = 0; }
                return;
            }
            float ratio = found / period;
            if (Math.Abs(ratio - 1) < .04f) { Retime(period + .25f * (found - period)); votes = octaveVotes = 0; return; }
            bool octave = Math.Abs(ratio - 2) < .12f || Math.Abs(ratio - .5f) < .03f;
            if (candidate > 0 && Math.Abs(found / candidate - 1) < .04f) { if (octave) octaveVotes++; else votes++; }
            else { candidate = found; votes = octaveVotes = 0; }
            // A new track (the old tempo no longer finds its beats): 3 looks are enough.
            if (octaveVotes >= 16 || votes >= (periodic ? 8 : 3)) { Retime(found); agree = 0; votes = octaveVotes = 0; phased = false; }
        }
        // A new period keeps the beat count where it is now (no jump of the beat clock).
        void Retime(float next)
        {
            double now = Clock, beats = Beats(now);
            period = next;
            origin = now - beats * period / Hz;
        }

        void Phase()
        {
            int len = (int)Math.Min(n, 200);
            // At the pace's period when the lock is a half of a dense groove: on the full beat a break's backbeat outweighs
            // its syncopated kicks once the snare is half the kick, on the half beat only once it is louder than the kick.
            float p = period / paceX;
            float bestS = -1, sum = 0; int steps = 0;
            for (float phi = 0; phi < p && steps < comb.Length; phi += .5f, steps++)
            {
                float s = 0;
                for (float at = phi; at < len - 1; at += p)
                {
                    int i = (int)at; float f = at - i;
                    s += onset[(n - 1 - i) % N] * (1 - f) + onset[(n - 2 - i) % N] * f;
                }
                comb[steps] = s; sum += s;
                if (s > bestS) bestS = s;
            }
            // Of the phases nearly as strong as the best (a beat and its off-beat, a half tempo's two halves), the one nearest
            // the beat clock: a tie does not throw the lock from one to the other.
            float bestPhi = 0; double nearest = double.MaxValue;
            for (int k = 0; k < steps; k++)
            {
                if (comb[k] < .93f * bestS) continue;
                double e = phased ? PaceBeats((n - 1 - k * .5f) / Hz) : 0; e = Math.Abs(e - Math.Round(e));
                if (comb[k] == bestS && !phased) { bestPhi = k * .5f; break; }
                if (e < nearest) { nearest = e; bestPhi = k * .5f; }
            }
            float meanS = steps > 0 ? sum / steps : 0;
            // How strongly the onsets sit on one phase: about 1 for speech or noise, 2 and more for a beat.
            float ratio = meanS > 1e-9f ? bestS / meanS : 0;
            regular += (ratio - regular) * .5f;
            // The last 1.5 s against the beats as predicted (no best-of-many bias): talking over a stopped track drops it at once.
            if (phased)
            {
                float on = 0, all = 0; int beats = 0;
                for (int i = 0; i < 75; i++) all += onset[(n - 1 - i) % N];
                // On the pace's beats (twice the locked ones for a half lock): four or more in the 1.5 s, not two.
                double first = Math.Ceiling(PaceBeats((n - 75) / (double)Hz));
                for (double b = first; ; b++)
                {
                    double w = origin * Hz + b * period / paceX; long at = (long)Math.Round(w);
                    if (at > n - 1) break;
                    for (long j = at - 1; j <= at + 1; j++) if (j >= n - 75 && j <= n - 1) on += onset[j % N];
                    beats++;
                }
                predicted = all > 1e-9f && beats > 0 ? on / (3f * beats) / (all / 75f) : 0;
                Trace?.Invoke($"pred: first {first} beats {beats} on {on:F2} all {all:F2} origin {origin * Hz:F1} n {n} period {period:F2}");
            }
            double lastBeat = (n - 1 - bestPhi) / Hz;
            if (!phased) { origin = lastBeat; phased = true; agree = 0; return; }
            double ph = PaceBeats(lastBeat), err = ph - Math.Round(ph);
            Trace?.Invoke($"phase: best {bestS:F2} mean {meanS:F2} phi {bestPhi:F1}/{period:F1} err {err:F2} agree {agree} onbeat {predicted:F2}");
            origin += err * p / Hz * .35;
            agree = Math.Abs(err) < .1 ? agree + 1 : Math.Max(0, agree - 2);
        }

        void Gate()
        {
            bool strongPulse = Locked && conf > .4f && regular > 6 && predicted > 2.6f;
            if (peakDb > -45f || strongPulse && peakDb > -61f) loud = true;
            else if (peakDb < -52f && !strongPulse) loud = false;
            // Measured on synthetic tracks (ci/tempo): a beat gives conf .24-1 (an amen break .24) and regular 6-30; talking, noise and a pad with a
            // voice give conf .08-.14 and regular 2-5.
            // A groove held on the beat (locked, its onsets on the predicted beats) may have a modest autocorrelation (jungle .15).
            if ((conf > .2f && predicted >= 2.6f || conf > .1f && Locked && predicted >= 2.3f) && (regular > 5.5f || Locked && regular > 4.5f)) periodic = true;
            else if (conf < .07f || regular < 4f) periodic = false;
            // On the predicted beats less than 1.7 times the average for three looks running (0.75 s; a dense break sits near 2,
            // talk near 1.5 and never gets in: its regularity is under 4): not a beat any more.
            offBeat = predicted < 1.7f ? offBeat + 1 : 0;
            if (offBeat >= 3) periodic = false;
            Music = loud && periodic && Locked;
            Trace?.Invoke($"gate: loud {loud} periodic {periodic} locked {Locked} conf {conf:F2} regular {regular:F1} pred {predicted:F2} off {offBeat}");
        }

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
