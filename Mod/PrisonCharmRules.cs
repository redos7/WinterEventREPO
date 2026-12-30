using System;

namespace StarlightCabaret
{
    /// The charms on a pick as the world counts them (Server/src/prison_charms.rs), without Unity (ci/prison-tests): one's own
    /// blows answer at once and must come to the same row the world comes to.
    internal static class CharmRules
    {
        internal const int Bell = 0, Magnet = 1, Fox = 2, Fork = 3, Spark = 4, Ring = 5, Mittens = 6, Icicle = 7, Tail = 8, Star = 9, Count = 10;
        /// Both glints of a clean blow within this many seconds of it.
        internal const double Breath = 2.8;
        internal const float SparkRuns = .16f, MagnetFlies = .6f, GlimmerReach = .25f;
        static readonly double Lasts = 6;

        internal enum Blow { Miss, Lit, Forgiven, Carried }
        internal sealed class Row
        {
            bool forgiven;
            double last = -99, since = -99;
            /// How many of the two glints are hit (-1: there are not two).
            int twins = -1;
            internal int Count { get; private set; }
            /// `half`: with how many a row goes on from a friend's glimmer (0: this blow is not on one).
            internal Blow Strike(bool fork, bool lit, int half, double now)
            {
                bool runs = now <= last + Lasts; last = now;
                if (half > 0 && (!runs || Count < half)) { Count = half; return Blow.Carried; }
                if (lit && runs) { Count++; return Blow.Lit; }
                if (fork && Count > 0 && runs && !forgiven) { forgiven = true; return Blow.Forgiven; }
                Over(); return Blow.Miss;
            }
            /// True: with this one both were hit in a breath, and sparks run.
            internal bool Sparks(bool has, bool clean, bool lit, double now)
            {
                if (!has) { twins = -1; return false; }
                if (twins >= 0 && lit && now <= since + Breath) { bool both = ++twins == 2; if (both) twins = -1; return both; }
                twins = clean ? 0 : -1; since = now; return false;
            }
            /// Two are lit, one of them is still to be hit, in how much of the breath (1..0).
            internal bool Twins => twins >= 0;
            internal float Left(double now) => twins < 0 ? 0 : (float)Math.Clamp(1 - (now - since) / Breath, 0, 1);
            /// The whole scale: the fork is as good as new.
            internal void Charged() => forgiven = false;
            internal void Over() { Count = 0; forgiven = false; }
            internal void Used() { Over(); twins = -1; }
        }
        /// The bell calls after every so many glints: its ring sounds about a second after that blow, on the tune's sixteenth nearest to it, and whoever's
        /// next blow falls on it has a golden one more. `next`: how long to the tune's next sixteenth (below 0: no tune).
        internal const int BellEvery = 4;
        internal static double RingAfter(double next, double sixteenth) => next < 0 ? .96 : next + sixteenth * Math.Round((.96 - next) / sixteenth);
        /// `since`: from that blow to this one. Never where a full blow cannot be yet (.9), nor where a held key falls by itself (Swing: 1.2).
        /// `frame`: how long the last frame took: a slow game sees the key let go late, half of that is given back.
        internal static bool OnRing(double since, double ring, double frame = 0)
        {
            double meant = since - Math.Min(.04, frame / 2);
            return since >= .90 && since < 1.195 && meant >= ring - .12 && meant <= Math.Min(1.17, ring + .14);
        }
        /// How warm the fox gets, 0..1, by how far along the wall the nearest hidden thing is, metres.
        internal static float Warm(float off) => off < .9f ? 1 : Math.Clamp(1 - (off - .9f) / 6.2f, 0, 1) * .8f;
    }
}
