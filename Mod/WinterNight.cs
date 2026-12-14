using System;

namespace StarlightCabaret
{
    // Each channel has its own staggered window. A guest joining halfway through
    // can recover the entire event from the room clock without a network message.
    internal readonly struct WinterNight
    {
        internal readonly uint Seed;
        internal readonly float Age;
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
        // Randomise the start inside the window, always leaving time to fade out.
        internal WinterNight(int clock, uint channel, uint window = 65536)
        {
            uint time = unchecked((uint)clock + Mix(channel));
            Seed = Mix(time / window ^ Mix(channel + 71));
            Age = ((int)(time % window) - (int)(Seed % (window - 16000))) * .001f;
        }

        internal float Sample(uint index) => (Mix(unchecked(Seed + index)) >> 8) / 16777216f;
    }
}
