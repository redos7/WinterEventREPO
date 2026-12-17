using System;

namespace StarlightCabaret
{
    // Each channel has its own staggered window. A guest joining halfway through
    // can recover the entire event from the room clock without a network message.
    internal readonly struct WinterNight
    {
        internal readonly uint Seed;
        internal readonly uint Slot;
        internal readonly float Age;
        internal const uint Short = 65536;
        internal const uint Long = 131072;
        internal static int Clock => CabaretNetwork.Online ? CabaretNetwork.Timestamp : Environment.TickCount;

        static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352d;
                x ^= x >> 15; x *= 0x846ca68b;
                return x ^ (x >> 16);
            }
        }

        // Power-of-two windows tile the full unsigned clock, including its wrap.
        // Jitter over half a window. Even neighbouring slots at opposite extremes
        // leave at least 16 seconds between starts and never cut a scene short.
        internal WinterNight(int clock, uint channel, uint window = Long)
        {
            uint time = unchecked((uint)clock + Mix(channel));
            Slot = time / window;
            Seed = Mix(Slot ^ Mix(channel + 71));
            Age = ((int)(time % window) - (int)(Seed % (window / 2))) * .001f;
        }

        // Four outdoor scenes share one slot at a time, including the audio source.
        internal static WinterNight Outdoors(int clock) => new WinterNight(clock, 7, Long / 4);
        internal float Sample(uint index) => (Mix(unchecked(Seed + index)) >> 8) / 16777216f;
    }
}
