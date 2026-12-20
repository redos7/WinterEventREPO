using System;
using System.Diagnostics;

namespace StarlightCabaret
{
    // Downlink loss on the adapter's unreliable owner frames. Their sequence
    // advances once per send to this player, independent of simulation ticks,
    // input acknowledgements and the other actors in a motion sample.
    internal static class PacketLoss
    {
        const int Capacity = 200, Warmup = 20;
        const double Window = 10, Stale = 3;
        static readonly (double time, bool received)[] samples = new (double, bool)[Capacity];
        static int head, count;
        static uint newest;
        static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        internal static int? Permille => Measure(Now);
        internal static void Observe(uint sequence) => Observe(sequence, Now);
        internal static void Reset() => count = 0;

        internal static void Observe(uint sequence, double now)
        {
            // Signed modular distance also handles uint wraparound.
            int advance = unchecked((int)(sequence - newest));
            if (count == 0 || now - samples[head].time >= Stale || advance > Capacity)
            {
                head = 0;
                count = 1;
            }
            else if (advance <= 0)
            {
                // A late arrival fills its original gap exactly once. Replaying
                // the same packet cannot keep a stale measurement alive.
                if (advance > -count) samples[(head + advance + Capacity) % Capacity].received = true;
                return;
            }
            else
            {
                for (int i = 0; i < advance; i++)
                {
                    head = (head + 1) % Capacity;
                    samples[head] = (now, false);
                }
                count = Math.Min(count + advance, Capacity);
            }
            newest = sequence;
            samples[head] = (now, true);
        }

        internal static int? Measure(double now)
        {
            if (count == 0 || now - samples[head].time >= Stale) return null;
            int total = 0, missing = 0;
            for (; total < count; total++)
            {
                var sample = samples[(head - total + Capacity) % Capacity];
                if (now - sample.time >= Window) break;
                if (!sample.received) missing++;
            }
            if (total < Warmup) return null;
            return (missing * 1000 + total / 2) / total;
        }
    }
}
