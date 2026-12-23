using System;
using System.Threading;

namespace StarlightCabaret
{
    // The music as the light show reads it (2.35), one per source (the DJ's stream, the DJ's own desk, the screen's video): on
    // top of the held tempo and phase (HallTempo) it says which beat of the bar this is, how hard the kick and the backbeat
    // fall on each beat, and where the song is: a groove, a break, a build-up, the short dark before a drop, the drop itself.
    //
    // It is fed DjBeat's 20 ms windows and read at a time on their clock. A live stream is read at (or a little behind) its last
    // window; a decoded video is fed `Lead` seconds ahead of what is heard, so its beat is known before its first second is
    // played, a new song in it takes over where it really began, and the dark falls on the beat before a drop.
    // No Unity here: the tests feed it tracks (ci/tempo).
    internal sealed class HallBeat
    {
        internal readonly HallTempo Tempo = new HallTempo();
        /// Seconds the windows run ahead of what is heard (0 for a live stream).
        internal readonly float Lead;
        internal HallBeat(float lead = 0) { Lead = lead; ClearNow(); }

        // ---- one thread listens (HallEar), the frame reads
        readonly object gate = new object();
        struct Heard { internal float Onset, Rms, Low, Mid, Bass, Top, B0, B1, B2, B3, B4, B5, B6; internal bool Bands; }
        readonly Heard[] post = new Heard[256]; int posted, taken; volatile bool blank;
        /// Everything posted so far, seconds: the clock of a live stream, whether or not it has been worked through yet.
        internal double Posted => (base0 + Volatile.Read(ref posted)) / (double)HallTempo.Hz;
        long base0;
        /// There is something to settle: music lately, or windows to come.
        internal bool Busy => Volatile.Read(ref taken) != Volatile.Read(ref posted) || Tempo.Bpm > 0 || Tempo.Energy > 0;
        /// A window of a live stream, for the listening thread (null: silence).
        internal void Post(DjBeat from, int w)
        {
            int at = posted & 255; if (posted - Volatile.Read(ref taken) > 250) return; var h = new Heard();
            if (from != null) { int k = w & 255; var b = from.BandRing[k]; h = new Heard { Onset = from.OnsetRing[k], Rms = from.LevelRing[k], Low = from.LowRing[k], Mid = from.MidRing[k], Bass = from.BassRing[k], Top = from.TopRing[k], B0 = b[0], B1 = b[1], B2 = b[2], B3 = b[3], B4 = b[4], B5 = b[5], B6 = b[6], Bands = true }; }
            post[at] = h; Volatile.Write(ref posted, posted + 1); HallEar.Wake();
        }
        readonly float[] seven = new float[7];
        /// The listening thread: up to `most` of the posted windows; true while some are left.
        internal bool Work(int most)
        {
            if (blank) ClearNow();
            for (; most > 0 && taken != Volatile.Read(ref posted); most--)
            {
                var h = post[taken & 255]; seven[0] = h.B0; seven[1] = h.B1; seven[2] = h.B2; seven[3] = h.B3; seven[4] = h.B4; seven[5] = h.B5; seven[6] = h.B6;
                Window(h.Onset, h.Rms, h.Low, h.Mid, h.Bass, h.Top, h.Bands ? seven : null); Volatile.Write(ref taken, taken + 1);
            }
            return taken != Volatile.Read(ref posted);
        }
        /// Nothing learnt so far holds: readers have silence from now on, the listening thread starts afresh with its next window.
        internal void Blank() { blank = true; HallEar.Wake(); }

        // ---- what was known at each window, for reading behind the last one
        struct Moment { internal bool Music, Held; internal int Epoch; internal double Origin; internal float Period, Energy, Loud, Tension, Dark, Drive; internal double Offset; internal int Meter; }
        const int Kept = 512, Beats = 64;
        readonly Moment[] line = new Moment[Kept];
        // ---- the beats of this epoch: what fell on each
        readonly float[] low = new float[Beats], mid = new float[Beats], turn = new float[Beats]; readonly long[] stamp = new long[Beats];
        readonly float[] rl = new float[Kept], rm = new float[Kept], rloud = new float[Kept];
        readonly float[] tint = new float[7], tintWas = new float[7]; int tintCount; bool tintKnown;
        long windows, next, epochFrom; int epoch, count, offset, wanted, votes, waltz; int meter = 4;
        double loudFrom, bias; long biasAt;
        float lowRef = -90, lowNow = -90, progNow = -90, progSlow = -90, topNow = -90, topLeast = 0, quiet, dark, tension; bool broken; double brokenAt; double heldUntil = -100, musicSince = -1;
        float peakLow = .3f, peakMid = .3f;

        /// The bar's length in beats (4, or 3 for a waltz) and whether its first beat is known.
        internal int Meter => meter;
        internal bool BarKnown { get; private set; }
        internal double Clock => windows / (double)HallTempo.Hz;
        /// Drops so far, and when the last one fell (this clock).
        internal int Drops { get; private set; }
        internal double DropAt { get; private set; } = -100;
        internal double BreakAt => broken ? brokenAt : -100;

        /// A new song or a jump in this one: nothing learnt so far holds.
        internal void ClearNow() { lock (gate) { Clear(); blank = false; } }
        void Clear()
        {
            Tempo.ResetRhythm(); epoch = Tempo.Epoch; Array.Clear(line, 0, Kept); loudFrom = Clock;
            Array.Clear(rl, 0, Kept); Array.Clear(rm, 0, Kept); Array.Clear(rloud, 0, Kept);
            lowRef = lowNow = progNow = progSlow = topNow = -90; quiet = dark = tension = 0; broken = false; heldUntil = musicSince = -1; DropAt = -100; peakLow = peakMid = .3f;
            Forget();
        }
        void Forget()
        {
            for (int i = 0; i < Beats; i++) { low[i] = mid[i] = turn[i] = 0; stamp[i] = long.MinValue; }
            count = votes = waltz = 0; offset = wanted = 0; meter = 4; BarKnown = false; bias = 0; tintCount = 0; tintKnown = false; epochFrom = windows;
            next = (long)Math.Ceiling(Tempo.PaceBeats(Clock));
        }

        static float Db(float v) => 20f * (float)Math.Log10(Math.Max(1e-5f, v));
        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

        /// One window of a source (DjBeat's ring, `w` its number).
        internal void Window(DjBeat from, int w)
        {
            int k = w & 255; Window(from.OnsetRing[k], from.LevelRing[k], from.LowRing[k], from.MidRing[k], from.BassRing[k], from.TopRing[k], from.BandRing[k]);
        }
        internal void Silence() => Window(0, 0, 0, 0, 0, 0, null);
        void Window(float onset, float rms, float lowRise, float midRise, float bass, float top, float[] bands)
        {
            // The long part needs nobody else's numbers; the lock is held for the short one.
            Tempo.Weigh(onset, lowRise, midRise);
            lock (gate) Take(onset, rms, lowRise, midRise, bass, top, bands);
        }
        void Take(float onset, float rms, float lowRise, float midRise, float bass, float top, float[] bands)
        {
            int at = (int)(windows % Kept); rl[at] = lowRise; rm[at] = midRise; rloud[at] = rms;
            bool was = Tempo.Music;
            Tempo.Take(rms, bass); windows++;
            if (Tempo.Epoch != epoch) { epoch = Tempo.Epoch; Forget(); }
            if (rms < .0016f) quiet += 1 / HallTempo.Hz; else { if (quiet > .4f) loudFrom = Clock - .02; quiet = 0; }
            Song(lowRise, bass, rms, top);
            if (bands != null) { for (int i = 0; i < 7; i++) tint[i] += bands[i]; tintCount++; }
            if (Tempo.Locked) while (Tempo.PaceBeats(Clock - .07) >= next) Beat(next++);
            // Held: a song that had its beat for a while and now rests (a break, a bar of voice alone) keeps its clock, not its beats.
            if (Tempo.Music) { if (musicSince < 0) musicSince = Clock; if (Clock - musicSince > 5) heldUntil = Clock + 16; }
            else if (Tempo.Voice > .6f || Tempo.Talk >= 1) heldUntil = Math.Min(heldUntil, Clock + .3);
            if (!Tempo.Music) musicSince = -1;
            if (quiet > .9f || !Tempo.Playing) heldUntil = -1;
            var m = new Moment { Music = Tempo.Music, Held = Tempo.Music || Tempo.Playing && Tempo.Bpm > 0 && Clock < heldUntil, Epoch = epoch, Origin = Tempo.Origin, Period = Tempo.PacePeriod, Energy = Tempo.Energy, Loud = Tempo.Loud, Tension = tension, Dark = dark, Drive = Tempo.Drive, Offset = offset, Meter = meter };
            line[at] = m;
            // The beat was there before it was sure: what lies ahead of the playhead has it from the song's (or the new clock's) start.
            if (Lead > 0 && m.Music && !was)
            {
                double from = Math.Max(loudFrom, lastMusic + .3); for (long j = windows - 2; j >= 0 && j > windows - Kept && j / (double)HallTempo.Hz >= from && j >= windows - (long)((Lead + 1) * HallTempo.Hz); j--)
                { var o = line[j % Kept]; o.Music = o.Held = true; o.Epoch = epoch; o.Energy = Math.Max(o.Energy, m.Energy * .8f); line[j % Kept] = o; }
            }
            if (m.Music) lastMusic = Clock;
        }
        double lastMusic = -100;

        // What fell on beat b of this epoch, once its onsets are in.
        void Beat(long b)
        {
            double at = Tempo.PaceTime(b); long c = (long)Math.Round(at * HallTempo.Hz); float l = 0, m = 0;
            for (long j = c - 2; j <= c + 2; j++) if (j >= 0 && j < windows && j > windows - Kept) { l = Math.Max(l, rl[j % Kept]); m = Math.Max(m, rm[j % Kept]); }
            int i = (int)(b & (Beats - 1)); low[i] = l; mid[i] = m; turn[i] = 0; stamp[i] = b;
            peakLow = Math.Max(.3f, Math.Max(l, peakLow * .985f)); peakMid = Math.Max(.3f, Math.Max(m, peakMid * .985f));
            // The sound's colour over the beat that ended, against the one before: a chord or a bass note mostly changes on the one.
            if (tintCount > 0)
            {
                float d = 0; for (int k = 0; k < 7; k++) { float v = tint[k] / tintCount; d += Math.Abs(v - tintWas[k]); tintWas[k] = v; tint[k] = 0; }
                tintCount = 0; if (tintKnown && stamp[(int)((b - 1) & (Beats - 1))] == b - 1) turn[(int)((b - 1) & (Beats - 1))] = d; tintKnown = true;
            }
            count++; if (count >= 6) Bars(b);
        }

        static int Mod(long a, int m) => (int)((a % m + m) % m);
        readonly float[] s4 = new float[4], s3 = new float[3];
        // Which beat is the one: the kick and the change of chord on it, the snare on the beats between; three to the bar only when
        // that explains the beats clearly better for a while.
        void Bars(long last)
        {
            int n = Math.Min(count, 32); float ml = 0, mm = 0, mt = 0; for (long b = last - n + 1; b <= last; b++) { int i = (int)(b & (Beats - 1)); ml += low[i]; mm += mid[i]; mt += turn[i]; }
            ml /= n; mm /= n; mt /= n; float dl = .02f, dm = .02f, dt = .05f;
            for (long b = last - n + 1; b <= last; b++) { int i = (int)(b & (Beats - 1)); dl += Math.Abs(low[i] - ml) / n; dm += Math.Abs(mid[i] - mm) / n; dt += Math.Abs(turn[i] - mt) / n; }
            // A spread that is small beside the level is no accent, only noise.
            dl = Math.Max(dl, .12f * ml); dm = Math.Max(dm, .12f * mm); dt = Math.Max(dt, .15f * mt);
            float L(long b) => (low[(int)(b & (Beats - 1))] - ml) / dl; float M(long b) => (mid[(int)(b & (Beats - 1))] - mm) / dm; float T(long b) => (turn[(int)(b & (Beats - 1))] - mt) / dt;
            for (int k = 0; k < 4; k++)
            {
                float s = 0; int c = 0;
                for (long b = last - n + 1; b <= last; b++) { int q = Mod(b - k, 4); s += q == 0 ? L(b) + .7f * T(b) - .7f * M(b) : q == 2 ? .35f * L(b) - .5f * M(b) - .2f * T(b) : .6f * M(b) - .5f * L(b) - .2f * T(b); c++; }
                s4[k] = s * 4 / c;
            }
            for (int k = 0; k < 3; k++)
            {
                float s = 0; int c = 0;
                for (long b = last - n + 1; b <= last; b++) { int q = Mod(b - k, 3); s += q == 0 ? 1.1f * L(b) + .7f * T(b) - .7f * M(b) : .6f * M(b) - .5f * L(b) - .3f * T(b); c++; }
                s3[k] = s * 3 / c;
            }
            // A drop landed on a one: that counts for the next eight bars.
            if (last - biasAt < 32 && bias > 0) s4[Mod(biasAt, 4)] += 2.5f;
            int b4 = 0, b3 = 0; for (int k = 1; k < 4; k++) if (s4[k] > s4[b4]) b4 = k; for (int k = 1; k < 3; k++) if (s3[k] > s3[b3]) b3 = k;
            // Per beat of explanation: three-beat bars explain a waltz twice as well as four-beat ones do.
            bool three = n >= 9 && s3[b3] > s4[b4] * 1.2f + .4f; waltz = Math.Max(0, Math.Min(8, waltz + (three ? 1 : -1)));
            int m = meter == 4 ? waltz >= 5 ? 3 : 4 : waltz <= 2 ? 4 : 3;
            if (m != meter) { meter = m; BarKnown = false; votes = 0; }
            int best = meter == 4 ? b4 : b3; float now = meter == 4 ? s4[offset % 4] : s3[offset % 3], top = meter == 4 ? s4[b4] : s3[b3];
            if (top < .5f) return;
            if (!BarKnown) { offset = best; BarKnown = top > 1f; return; }
            if (best == offset || top < now + .5f) { votes = 0; return; }
            if (best == wanted) { if (++votes >= 4) { offset = best; votes = 0; } } else { wanted = best; votes = 1; }
        }

        // The song's shape: the bass gone for more than two beats of a held clock is a break, the top or the drum rolls rising in it a
        // build-up; its bass back at its old level on a beat is the drop.
        void Song(float lowRise, float bass, float rms, float top)
        {
            const float dt = 1 / HallTempo.Hz; float b = Db(bass), p = Db(rms), t = Db(top);
            lowNow += (b - lowNow) * (b > lowNow ? .5f : .055f); progNow += (p - progNow) * .3f; progSlow += (p - progSlow) * .018f; topNow += (t - topNow) * .03f;
            lowRef = Math.Max(lowNow, lowRef - .35f * dt);
            bool held = Tempo.Bpm > 0 && (Tempo.Music || Clock < heldUntil);
            if (!held) { broken = false; tension = Math.Max(0, tension - dt); dark = Math.Max(0, dark - 3 * dt); return; }
            float beat = 60f / Math.Max(50, Tempo.PaceBpm);
            if (!broken)
            {
                tension = Math.Max(0, tension - dt / .3f); dark = Math.Max(0, dark - dt / .06f);
                if (lowNow > lowRef - 10) gone = 0; else { gone += dt; if (gone > 2.4f * beat && lowRef > -44) { broken = true; brokenAt = Clock - gone; topLeast = topNow; } }
                return;
            }
            topLeast = Math.Min(topLeast, topNow);
            float rest = (float)(Clock - brokenAt), rise = Clamp01((topNow - topLeast - 2.5f) / 9f) * Clamp01((rest - 3 * beat) / (4 * beat));
            tension += (rise - tension) * .03f;
            bool gap = tension > .25f && progNow < progSlow - 9;
            dark = Math.Max(0, Math.Min(1, dark + (gap ? dt / .08f : -dt / .25f)));
            if (lowRise > .5f * peakLow && b > lowRef - 7)
            {
                broken = false; gone = 0;
                if (rest < 3.5f * beat || Clock - DropAt < 8 * beat) return;
                // On the beat it fell on.
                double n = Math.Round(Tempo.PaceBeats(Clock - .02)), at = Tempo.PaceTime(n); if (Math.Abs(at - Clock) > .4 * beat) at = Clock;
                DropAt = at; Drops++; bias = 1; biasAt = (long)n; if (meter == 4) { offset = Mod(biasAt, 4); BarKnown = true; votes = 0; }
                // Known ahead of the playhead: the last beat before it is dark (only after a build-up).
                if (Lead > beat && tension > .3f) for (long j = (long)((at - beat) * HallTempo.Hz); j < at * HallTempo.Hz && j < windows; j++) if (j >= 0) line[j % Kept].Dark = 1;
            }
        }
        float gone;

        // ---- reading
        internal struct Now
        {
            /// Music with a beat; Held: or its rest (a break), the clock running on.
            internal bool Music, Held;
            /// The beat clock (whole numbers are beats) and where in the bar it is (0 up to Meter), a count that only grows within an Epoch.
            internal double Beat, Bar; internal int Meter, Epoch;
            internal float Bpm, Energy, Loud, Tension, Dark, Drive;
        }
        /// The music at `at` (Clock seconds): between the last windows kept and a little past the last one.
        internal Now Read(double at) { if (blank) return default; lock (gate) return ReadNow(at); }
        Now ReadNow(double at)
        {
            long w = (long)Math.Floor(at * HallTempo.Hz); if (w > windows - 1) w = windows - 1; if (w < windows - Kept) w = windows - Kept;
            if (windows == 0 || w < 0) return default;
            var m = line[w % Kept]; var r = new Now { Music = m.Music, Held = m.Held, Energy = m.Energy, Loud = m.Loud, Tension = m.Tension, Dark = m.Dark, Drive = m.Drive, Epoch = m.Epoch };
            // The clock as it is known now, not as it was then, while it is the same one.
            double origin = m.Origin; float period = m.Period; double off = m.Offset; int met = m.Meter;
            if (m.Epoch == epoch) { origin = Tempo.Origin; period = Tempo.PacePeriod; off = offset; met = meter; }
            r.Meter = met < 3 ? 4 : met; if (period <= 0) { r.Music = r.Held = false; return r; }
            r.Beat = (at - origin) / period; r.Bpm = 60f / period; double q = (r.Beat - off) / r.Meter; r.Bar = q;
            return r;
        }
        /// 0..1: how hard the kick falls on beat b of the current epoch, as it fell (a beat already heard, or ahead of the
        /// playhead) or as it fell at this place of the bars before.
        internal float Kick(long b) { lock (gate) return Strength(low, peakLow, b); }
        /// 0..1: the same for the backbeat (snare, clap).
        internal float Snare(long b) { lock (gate) return Strength(mid, peakMid, b); }
        float Strength(float[] of, float peak, long b)
        {
            int i = (int)(b & (Beats - 1)); if (stamp[i] == b) return Clamp01(of[i] / peak);
            float s = 0, w = 0; for (int k = 1; k <= 3; k++) { long o = b - k * meter; int j = (int)(o & (Beats - 1)); if (stamp[j] == o) { s += of[j] / k; w += 1f / k; } }
            if (w > 0) return Clamp01(s / w / peak);
            for (int k = 1; k <= 2; k++) { int j = (int)((b - k) & (Beats - 1)); if (stamp[j] == b - k) { s += of[j]; w++; } }
            return w > 0 ? Clamp01(s / w / peak) : .6f;
        }
        internal int Epoch => epoch;
        internal int Offset => offset;
    }
}
