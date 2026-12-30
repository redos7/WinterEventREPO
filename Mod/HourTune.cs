using System;

namespace StarlightCabaret
{
    // The tune of the hour wheel: a ring, a note. Nothing of the engine in here, so that it can be listened to without it.
    //
    // Five bars of three, written for this place. The scale has five notes and no half-step in it, so the voice below and
    // the voice above agree wherever each of them happens to be; and both read the same from either end, so whoever goes
    // round the other way hears the same tune.
    internal static class HourTune
    {
        internal const int Rings = 15;
        internal const float First = 48, Apart = 3.12f;
        internal static float At(int ring) => First + ring * Apart;

        // Compare with the same float positions used to draw the rings. A step ending
        // on a ring and the following step must count that plane exactly once.
        internal static int Passed(float z)
        {
            int count = 0;
            while (count < Rings && z >= At(count)) count++;
            return count;
        }

        // Half-steps from the E over middle C's.
        static readonly int[] Below = { 0, 4, 7, 9, 7, 4, 2, 0, 2, 4, 7, 9, 7, 4, 0 };
        static readonly int[] Above = { -12, -5, 0, -3, -8, -15, -17, -12, -17, -15, -8, -3, 0, -5, -12 };
        internal static int Note(bool above, int ring) => (above ? Above : Below)[ring];

        internal const int Rate = 24000;
        /// Two bells, an octave apart, so that none is played far from where it was struck.
        internal const double High = 659.255, Low = 329.6276;
        internal static bool Deep(int note) => note < -6;
        internal static float Pitch(int note) => (float)Math.Pow(2, (note + (Deep(note) ? 12 : 0)) / 12.0);

        /// 0 at a walk (two metres a second), 1 at a run (five).
        internal static float Bright(float pace) { float t = Math.Max(0, Math.Min(1, (pace - 2.5f) / 2)); return t * t * (3 - 2 * t); }
        /// A ring's loudness: the lullaby is softer, and the more notes there are the less each of them is.
        internal static float Gain(float bright, int lately) => (.15f + .05f * bright) / (float)Math.Sqrt(Math.Max(1, lately));

        /// The soft one is a musical box under a hand: nearly all ground note, long. The bright one is a small bell.
        internal static float[] Bell(double root, bool bright)
        {
            var s = new float[(int)(Rate * (bright ? 1.9 : 2.8))];
            void Partial(double ratio, double level, double fall)
            {
                if (root * ratio > Rate * .3) return;
                double step = 2 * Math.PI * root * ratio / Rate, damp = Math.Exp(-fall / Rate), c = Math.Cos(step), k = Math.Sin(step), x = level, y = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    s[i] += (float)y;
                    double next = (x * c - y * k) * damp;
                    y = (y * c + x * k) * damp;
                    x = next;
                }
            }
            if (bright)
            {
                Partial(1, .36, 2.6); Partial(1 + .9 / root, .16, 3.1); Partial(2.003, .2, 4.4);
                Partial(3.01, .1, 7.5); Partial(4.07, .085, 11); Partial(5.43, .04, 24);
            }
            else
            {
                Partial(1, .5, 1.75); Partial(1 + .6 / root, .2, 2.1); Partial(2.002, .1, 3.6); Partial(3.01, .025, 9);
            }
            int rise = (int)(Rate * (bright ? .003 : .011)), end = (int)(Rate * .25);
            for (int i = 0; i < rise; i++) { double t = i / (double)rise; s[i] *= (float)(t * t * (3 - 2 * t)); }
            for (int i = 0; i < end; i++) { double t = i / (double)end; s[s.Length - 1 - i] *= (float)(t * t * (3 - 2 * t)); }
            return s;
        }
    }

    // How far round the wheel's belt a place is: along the floor, up the far bend, back over the ceiling, down the near one.
    // The world counts laps in the same way (Server/src/hour_wheel.rs).
    internal static class HourLoop
    {
        internal const float X = 4.5f, Middle = -22, Near = 40, Far = 93, Radius = 5;
        internal const float Run = Far - Near, Bend = (float)Math.PI * Radius, Length = 2 * (Run + Bend);

        // This passage overlaps the side of the wheel but belongs to the workshop (hour_wheel.rs).
        internal static bool Workshop(float x, float y, float z) =>
            x >= 5.91f && x <= 17 && z >= 51.5f && z <= 60 && y >= -28 && y <= -23;

        /// False off the belt. The way in, between the two lanes of the near bend, is its beginning.
        internal static bool At(float x, float y, float z, out float s)
        {
            s = 0;
            float side = Math.Abs(x - X), below = Middle - y;
            if (side > 5.4f || Math.Abs(below) > 5.9f || z < 30 || z > Far + 6 || Workshop(x, y, z)) return false;
            if (z > Far) s = Run + Radius * (float)Math.Atan2(z - Far, below);
            else if (z >= Near) s = below >= 0 ? z - Near : Run + Bend + (Far - z);
            else if (side > 2.4f) s = 2 * Run + Bend + Radius * (float)Math.Atan2(Near - z, -below);
            else if (below < 0) return false;
            return true;
        }
        /// The shorter way round from one place to another.
        internal static float Step(float from, float to)
        {
            float d = to - from;
            return d > Length / 2 ? d - Length : d < -Length / 2 ? d + Length : d;
        }
    }
}
