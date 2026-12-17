using System;

namespace StarlightCabaret
{
    // How the hall's show lights move with the music (2.30), apart from Unity so the tests run it (ci/tempo). HallLightScenes
    // draws it: the dance scene's four movers (where their spots fall, their colours, their intensity), the garlands' glow and
    // their chase.
    //
    // At rest (no music, a pause, talking, the mode «выкл») this is the 2.29 look exactly: a slow drift over the floor, the
    // movers' own colours. With a beat: the drift slows and the spots move on with each change (one a bar calm, one per two
    // beats lively, never quicker than HallTempo.MinStepSeconds), eased over at most 0.6 s and slew-limited; the colours pass
    // on round the movers every other change (calm) or every change (lively), cross-faded; intensity breathes on the beat by
    // a few per cent. Energy (the programme's loudness over seconds) decides how wide and how saturated, never how fast.
    // Everything is per second, not per frame.
    internal sealed class HallMoves
    {
        internal const int Calm = 0, Lively = 1, Off = 2, Movers = 4;
        internal const float RestRate = .32f, RestIntensity = .8f;
        /// The breathing's depth on the movers' intensity (fraction of the light), calm and lively, up to 1.5 times it for fast
        /// loud music (HallTempo.Drive): at most ±20 % at under 2.5 Hz; the garlands' glow at most GlowMax.
        internal static readonly float[] PulseDepth = { .07f, .13f, 0 };
        internal const float GlowMax = .45f;
        static readonly float[] StepAngle = { .85f, 1.25f, 0 }, SpotSpeed = { 4f, 6f, 4f };

        float drift, offset, offsetFrom, offsetTo, activity;
        int seenStep = -1, steps;
        readonly float[] sx = new float[Movers], sz = new float[Movers];
        bool placed;

        /// Spread of the sweep (1 = the 2.29 look), saturation of the movers' colours, their intensity factor (the 2.29 rest
        /// level is RestIntensity), the garlands' extra glow 0..GlowMax and their chase speed in turns a second.
        internal float Widen = 1, Saturation = .82f, Intensity = RestIntensity, Glow, Chase = .42f;
        /// The movers' colours: mover i takes hue (i + HueStep) % 4, cross-faded from (i + HueStep - 1) by HueBlend.
        internal int HueStep;
        internal float HueBlend = 1;
        internal float Activity => activity;

        internal void Advance(float dt, HallTempo tempo, double at, int mode)
        {
            if (dt <= 0) return;
            if (dt > .25f) dt = .25f;
            mode = mode < 0 || mode > Off ? Calm : mode;
            activity = mode == Off || tempo == null ? Math.Max(0, activity - dt / .6f) : tempo.Activity;
            float energy = tempo?.Energy ?? 0, a = activity, drive = mode == Off || tempo == null ? 0 : tempo.Drive;
            bool busy = tempo != null && tempo.Busy && mode != Off;
            if (tempo != null) tempo.StepBeats = mode == Lively ? 2 : 4;
            drift += dt * RestRate * (1 - .55f * a);
            if (tempo != null && mode != Off && tempo.Step != seenStep)
            {
                bool first = seenStep < 0; seenStep = tempo.Step;
                if (!first && a > .05f)
                {
                    offsetFrom = offset; offsetTo = offset + StepAngle[mode] * (.5f + .5f * energy) * (1 + .6f * drive) * a;
                    steps++;
                    if (mode == Lively || busy || steps % 2 == 0) HueStep++;
                }
            }
            float k = tempo != null ? tempo.StepBlend(at) : 1;
            offset = offsetFrom + (offsetTo - offsetFrom) * k;
            HueBlend = k;
            float spread = (mode == Lively ? .2f : .15f) * (1 + .5f * drive);
            Widen = 1 + a * (-spread + 2 * spread * energy);
            Saturation = .82f + a * (energy - .5f) * (mode == Lively ? .3f : .2f);
            float pulse = tempo != null ? tempo.Pulse(at) : 0, depth = PulseDepth[mode] * (1 + .5f * drive);
            Intensity = RestIntensity * (1 + a * (.1f * energy + depth * (pulse - .5f) * 2));
            Glow = Math.Min(GlowMax, a * (.25f * energy + 1.6f * depth * pulse));
            float bars = tempo != null && tempo.Bpm > 0 ? Math.Min(.6f + .3f * drive, tempo.PaceBpm / 240f) : .42f;
            Chase = .42f + a * (bars - .42f);
            float sweep = drift + offset, limit = SpotSpeed[mode] * (1 + .5f * drive) * dt;
            for (int i = 0; i < Movers; i++)
            {
                float x = 4.2f * Widen * (float)Math.Sin(sweep * (1 + .17f * i) + i * 1.9f), z = 3.6f * Widen * (float)Math.Sin(sweep * (.73f + .11f * i) + i * 2.7f) - .6f;
                if (!placed) { sx[i] = x; sz[i] = z; continue; }
                float dx = x - sx[i], dz = z - sz[i], d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d > limit) { dx *= limit / d; dz *= limit / d; }
                sx[i] += dx; sz[i] += dz;
            }
            placed = true;
        }
        /// Where mover i's spot falls, from the middle of the dance floor (metres, the hall's x and z).
        internal void Spot(int i, out float x, out float z) { x = sx[i]; z = sz[i]; }
    }
}
