using System;

namespace StarlightCabaret
{
    // The hall's light show from the music (2.30, redesigned in 2.35: guests did not see the beat in it), apart from Unity so the
    // tests run it (ci/tempo). HallLightScenes, HallShowRig and FestiveLights draw it. Every group of fixtures has a part of its own:
    //  - Kick: the floor spots and the heads over the stage: up at once on the beat, down like a drum, harder on the one;
    //  - Back: the ring round the mirror ball and the wall uplights answer on the snare's beats (two and four);
    //  - Bar: the slow swell of the washes; colours pass on at each bar (calm) or twice a bar (lively), spots move on with them;
    //  - the garlands run: their pattern takes a step on each beat and changes every eight bars (GarlandAt);
    //  - a break is calm (no beats, a slow drift), a build-up draws the spots in and brightens, the beat before the drop is dark
    //    and the drop opens everything (Burst; the rig's blinders swell with it).
    // calm: the same, soft (half the depth or so, slower rise, no dark); lively: all of it; off: the hall at rest (the 2.29 look).
    //
    // Light that repeats is a danger to some people. Beats of light, all groups taken together, are at least MinBeatSeconds
    // apart (under three a second; two beats of four above PulseMaxBpm), nothing goes to black and back on a beat, and no
    // fixture that beats is a pure red. ci/tempo counts the flashes of the whole field.
    // Everything is per second of the music's clock, not per frame.
    internal sealed class HallMoves
    {
        internal const int Calm = 0, Lively = 1, Off = 2, Movers = 4, Patterns = 5;
        internal const float RestRate = .32f, RestIntensity = .8f, GlowMax = .45f;
        /// Two beats of light are never closer than this, whatever the tempo and whichever groups they are of.
        internal const float MinBeatSeconds = .34f, PulseMaxBpm = 150f;
        static readonly float[] StepAngle = { .85f, 1.35f, 0 }, SpotSpeed = { 4f, 7f, 4f };
        static readonly float[] Floor = { .62f, .34f, 1 }, Rise = { .085f, .045f, .1f };

        float drift, offset, offsetFrom, offsetTo, activity, hueT = 1, hueLen = .5f, sinceBeat = 100, burst;
        long lastBeat = long.MinValue, lastBar = long.MinValue; int epoch = -1, drops = -1; double dropBar;
        float kickFrom, kickAge = 100, kickTo, backFrom, backAge = 100, backTo, spacing = .5f, chaseFrom, chaseTo, chaseT = 1, depth;
        readonly float[] sx = new float[Movers], sz = new float[Movers];
        bool placed;

        /// 0..1 each: the kick's and the backbeat's light now, the bar's swell, the drop's opening (2 s), the build-up's tension and
        /// the dark before a drop; how much the lights follow the music at all.
        internal float Kick, Back, Bar, Burst, Tension, Dark;
        internal float Activity => activity;
        /// Spread of the sweep (1 = at rest), saturation of the movers' colours, the floor spots' and the ring's intensity factors
        /// (RestIntensity and 1 at rest), the garlands' extra glow 0..GlowMax.
        internal float Widen = 1, Saturation = .82f, Intensity = RestIntensity, RingIntensity = 1, Glow;
        /// The garlands' pattern (0..Patterns-1), the one before it and how far it is through the change; its steps, eased.
        internal int Pattern, PatternWas; internal float PatternBlend = 1, Chase;
        /// What the garlands' light on the room is multiplied by (1 at rest), and the wide wash of the floor on the kick, 0..1.
        internal float Spill = 1, Wash;
        /// The movers' colours: mover i takes hue (i + HueStep) % 4, cross-faded from (i + HueStep - 1) by HueBlend.
        internal int HueStep;
        internal float HueBlend = 1;
        /// Which beat of the bar was last lit, and how many beats of light so far (the tests and the probe).
        internal int BeatOfBar, BeatsLit, Opened; internal bool LastWasBack;

        static float Smooth(float k) { k = k < 0 ? 0 : k > 1 ? 1 : k; return k * k * (3 - 2 * k); }
        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Envelope(float from, float to, float age, float rise, float fall) => age < rise ? from + (to - from) * Smooth(age / rise) : to * (float)Math.Exp(-(age - rise) / fall);

        /// `at`: where in the source's audio the ear is now (HallBeat's clock).
        internal void Advance(float dt, HallBeat music, double at, int mode)
        {
            if (dt <= 0) return;
            if (dt > .25f) dt = .25f;
            mode = mode < 0 || mode > Off ? Calm : mode;
            float rise = Rise[mode]; depth = mode == Lively ? 1 : .65f;
            var now = music != null && mode != Off ? music.Read(at) : default;
            // A light that takes `rise` to come up starts that much before the beat (and half a frame more, till it is on the
            // screen), so that it is up on it.
            var soon = now.Held ? music.Read(at + rise * .7 + .012) : now;
            float want = now.Music ? 1 : now.Held ? .6f : 0;
            activity = want > activity ? Math.Min(want, activity + dt / .7f) : Math.Max(want, activity - dt / (now.Held ? 2f : .6f));
            float a = activity, energy = now.Energy;
            Tension += ((mode == Lively ? now.Tension : .5f * now.Tension) - Tension) * (1 - (float)Math.Exp(-dt / .15f));
            Dark += ((mode == Lively ? now.Dark : 0) - Dark) * (1 - (float)Math.Exp(-dt / .05f));
            sinceBeat += dt; kickAge += dt; backAge += dt; hueT += dt; chaseT += dt;
            if (soon.Held)
            {
                if (soon.Epoch != epoch) { epoch = soon.Epoch; lastBeat = (long)Math.Floor(soon.Beat) - 1; lastBar = (long)Math.Floor(soon.Bar); drops = -1; }
                if (drops != music.Drops && at + rise >= music.DropAt) { if (drops >= 0 && at - music.DropAt < 1) { burst = 1; Opened++; dropBar = Math.Round(soon.Bar); lastBar = long.MinValue; } drops = music.Drops; }
                spacing = 60f / Math.Max(40, soon.Bpm);
                long b = (long)Math.Floor(soon.Beat);
                if (b > lastBeat) { lastBeat = b; OnBeat(music, soon, b, mode); }
            }
            float fall = spacing * (mode == Lively ? .42f : .55f) * (soon.Bpm > PulseMaxBpm ? 1.5f : 1);
            Kick = Envelope(kickFrom, kickTo, kickAge, rise, fall) * a; Back = Envelope(backFrom, backTo, backAge, rise, fall) * a;
            burst = Math.Max(0, burst - dt / 2.2f); Burst = Smooth(burst) * (mode == Lively ? 1 : .5f);
            double inBar = now.Bar - Math.Floor(now.Bar); Bar = now.Held ? a * (.5f + .5f * (float)Math.Cos(2 * Math.PI * inBar)) : 0;

            // The sweep: a slow drift, and with the music a move to the next place at each change, slew-limited below.
            drift += dt * RestRate * (1 - .6f * a);
            float k = Smooth(hueT / hueLen); offset = offsetFrom + (offsetTo - offsetFrom) * k; HueBlend = k;
            PatternBlend = Math.Min(1, PatternBlend + dt / 1.2f); Chase = chaseFrom + (chaseTo - chaseFrom) * Smooth(chaseT / Math.Min(.26f, spacing * .55f));
            if (!(now.Held && a > .05f)) { chaseTo += dt * .42f; chaseFrom += dt * .42f; }
            float wide = mode == Lively ? .3f : .15f;
            Widen = 1 + a * (-wide + 2 * wide * energy) - .55f * Tension + .25f * Burst;
            Saturation = .82f + a * (energy - .3f) * (mode == Lively ? .25f : .15f);
            // Beaten light: the floor between two beats, the whole on the beat; a little over the rest's level when loud.
            float floor = 1 + (Floor[mode] - 1) * a * (now.Music ? 1 : .35f), lift = (mode == Lively ? 1.32f : 1.08f) + .22f * energy;
            float room = (1 - .8f * Dark) * (1 + .35f * Tension + .25f * Burst);
            Intensity = RestIntensity * room * (floor + (lift - Floor[mode]) * Kick);
            RingIntensity = room * (floor + ((mode == Lively ? 1.55f : 1.25f) - Floor[mode]) * Back);
            Glow = Math.Min(GlowMax, a * (.12f * energy + (mode == Lively ? .34f : .18f) * Kick) + .2f * Burst) * (1 - Dark);
            Spill = (1 + a * ((mode == Lively ? -.35f : -.2f) + (mode == Lively ? 2.1f : 1.4f) * Kick) + .8f * Burst) * (1 - .8f * Dark); Wash = ((mode == Lively ? 1 : .55f) * Kick * (now.Music ? 1 : 0) + .7f * Burst) * (1 - Dark);
            float sweep = drift + offset, limit = SpotSpeed[mode] * dt;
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

        void OnBeat(HallBeat music, HallBeat.Now now, long b, int mode)
        {
            int meter = now.Meter; int q = (int)(((b - (long)Math.Round(now.Beat - now.Bar * meter)) % meter + meter) % meter);
            long bar = (long)Math.Floor(now.Bar + 1e-3); bool fast = now.Bpm > PulseMaxBpm, apart = 60f / Math.Max(40, now.Bpm) >= MinBeatSeconds;
            // Above PulseMaxBpm two beats of four are lit: the kick on the one and its answer on the snare right after it (on the
            // three, where that would be too close). That is every other beat on the whole, and still the two strokes one hears.
            bool one = q == 0, kick = !fast || one, back = meter == 3 ? !one && !fast : fast ? q == (apart ? 1 : 2) : (q & 1) == 1;
            // The garlands' step: on every beat, every other of a fast song; music or its rest.
            if (!fast || meter == 3 && one || meter == 4 && (q & 1) == 0) { chaseFrom = Chase; chaseTo = (float)Math.Floor(chaseTo + 1.001f); chaseT = 0; }
            if (chaseTo > 4000) { chaseTo -= 4000; chaseFrom -= 4000; }
            if (now.Music && (kick || back) && sinceBeat >= MinBeatSeconds - .012f)
            {
                float hit = music.Kick(b), snare = music.Snare(b);
                // A beat nobody plays is not lit as hard as a drummed one, but it is lit: the ear hears it too.
                if (kick) { kickFrom = Kick / Math.Max(.05f, activity); kickTo = (one ? 1f : .80f) * (.40f + .60f * (float)Math.Sqrt(hit)); kickAge = 0; }
                if (back) { backFrom = Back / Math.Max(.05f, activity); backTo = .35f + .65f * (float)Math.Sqrt(snare); backAge = 0; }
                sinceBeat = 0; BeatsLit++; BeatOfBar = q; LastWasBack = back && !kick;
            }
            // The change of place and colour: each bar, twice a bar in the lively mode (not twice in a second when fast).
            bool half = mode == Lively && meter == 4 && q == 2 && now.Music && 2 * 60f / now.Bpm > .68f;
            if (bar != lastBar && one || half)
            {
                if (bar != lastBar && one)
                {
                    lastBar = bar; long phrase = (long)Math.Floor((bar - dropBar) / 8 + 1e-6); int next = (int)((phrase % Patterns + Patterns) % Patterns);
                    if (next != Pattern) { PatternWas = Pattern; Pattern = next; PatternBlend = 0; }
                }
                float e = .5f + .5f * now.Energy, size = StepAngle[mode] * e * (1 + .4f * now.Drive) * activity;
                offsetFrom = offset; offsetTo = offset + size; hueT = 0; hueLen = Math.Min(mode == Lively ? .28f : .6f, 60f / now.Bpm); HueStep++;
            }
        }

        /// Where mover i's spot falls, from the middle of the dance floor (metres, the hall's x and z).
        internal void Spot(int i, out float x, out float z) { x = sx[i]; z = sz[i]; }

        // ---- the garlands
        /// 0..1: how lit a bulb is with the music: `place` its number along the wire, `order` its place in the hall (metres x .35).
        /// Each pattern moves one step a beat and keeps about the same number of bulbs lit, so the hall does not blink with it.
        internal float GarlandAt(int place, float order)
        {
            float swing = kickAge < 3 * spacing ? depth : 0;
            float v = OnePattern(Pattern, Chase, place, order);
            if (PatternBlend < 1) v = OnePattern(PatternWas, Chase, place, order) * (1 - PatternBlend) + v * PatternBlend;
            // The drop lights them all; the build-up fills them in; the dark takes them down to embers.
            v += (1 - v) * Math.Max(.85f * Burst, .5f * Tension);
            // The lit ones flare on the kick and sink between, the others stay embers.
            return v * (1 - .85f * Dark) * (1 - .34f * swing * (1 - Kick / Math.Max(.05f, activity)));
        }
        static float Wrap(float v, float m) { v %= m; return v < 0 ? v + m : v; }
        static float Lit(float distance, float width) => Smooth(1 - Math.Abs(distance) / width);
        internal static float OnePattern(int pattern, float step, int place, float order)
        {
            switch (pattern)
            {
                // Running lights: two of every six, one bulb on at each beat... seen across the hall as a wave along the wire.
                case 0: { float d = Wrap(place - step * 2, 6); return Math.Max(Lit(d - 1, 1.6f), Lit(d - 7, 1.6f)); }
                // Every other bulb, changing places.
                case 1: { float d = Wrap(place + step, 2); return Smooth(1 - Math.Abs(d - 1)); }
                // Garlands' colours in turn: the four circuits, two alight.
                case 2: { float d = Wrap(place - step, 4); return Math.Max(Lit(d - 1, 1.2f), Lit(d - 2, 1.2f)); }
                // A tide through the hall, half of it lit, a bar across.
                case 3: { float d = Wrap(order * .30f - step * .25f, 1); return Smooth(1.5f - Math.Abs(d - .5f) * 4 + .5f); }
                // Sparkle: a new third of the bulbs on every beat.
                default: { float s = (float)Math.Floor(step), f = step - s; return Spark(place, (int)s) * (1 - f) + Spark(place, (int)s + 1) * f; }
            }
        }
        static float Spark(int place, int step) { uint h = (uint)(place * 73856093) ^ (uint)(step * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h % 100 < 36 ? 1 : 0; }
    }
}
