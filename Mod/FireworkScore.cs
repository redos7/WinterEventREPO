using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class HallFireworks
    {
        enum Shape { Peony, Rings, Willow, Crackle, Palm, Spiral, Star }
        static readonly Color Copper = new Color(1, .29f, .048f), Pearl = new Color(1, .91f, .69f),
            Gold = new Color(1, .61f, .12f), Ice = new Color(.085f, .54f, 1),
            Rose = new Color(1, .055f, .24f), Mint = new Color(.045f, 1, .44f), Violet = new Color(.51f, .13f, 1);

        sealed class Burst
        {
            internal readonly Shape Form;
            internal readonly float Launch, At, Radius;
            internal readonly Vector3 Start, Centre;
            internal readonly Color Tint;
            internal Burst(float at, Shape form, float x, float height, float z, float radius, Color tint)
            {
                // Store the rounded time once for both the visibility and sound tests.
                Launch = at - Ascent;
                At = at; Form = form; Radius = radius; Tint = tint;
                // The stage glass is at z=7.42. Fan out from the strip directly beyond it.
                Start = new Vector3(x * .38f, .25f, 10.5f);
                Centre = new Vector3(x, height, z);
            }
        }

        // Eight-second phrases. Keep low accents to the sides so the tall figures
        // have a clear patch of sky even while the previous shower is falling.
        static readonly Burst[] Opening = {
            new Burst(1.56f, Shape.Palm,   -13, 15, 16, 6, Gold),
            new Burst(1.76f, Shape.Palm,    13, 15, 16, 6, Gold),
            new Burst(2.85f, Shape.Peony,   -7, 20, 17, 8, Rose),
            new Burst(3.52f, Shape.Peony,    8, 19, 17, 8.5f, Ice),
            new Burst(4.65f, Shape.Rings,    0, 21, 17, 10, Violet),
            new Burst(5.58f, Shape.Crackle,-14, 16, 16, 6.8f, Mint),
            new Burst(5.82f, Shape.Crackle, 14, 16, 16, 6.8f, Rose),
            new Burst(6.62f, Shape.Spiral,  -2, 23, 16, 9.5f, Ice),
            new Burst(7.48f, Shape.Palm,   -15, 13, 16, 6, Rose),
            new Burst(7.66f, Shape.Palm,    15, 13, 16, 6, Mint),
            new Burst(8.04f, Shape.Willow,   2, 19, 16, 10.5f, Gold)
        };
        static readonly Burst[] Interlude = {
            new Burst(1.62f, Shape.Spiral,-12, 18, 17, 7, Ice),
            new Burst(1.86f, Shape.Spiral, 12, 18, 17, 7, Mint),
            new Burst(2.78f, Shape.Star,    0, 22, 18, 10, Rose),
            new Burst(3.69f, Shape.Palm,   -9, 13, 16, 6, Violet),
            new Burst(3.88f, Shape.Palm,    9, 13, 16, 6, Violet),
            new Burst(4.69f, Shape.Crackle, 0, 20, 16, 9, Gold),
            new Burst(5.66f, Shape.Peony, -13, 18, 16, 7, Mint),
            new Burst(6.02f, Shape.Peony,  13, 18, 16, 7, Violet),
            new Burst(6.96f, Shape.Spiral,  0, 21, 17, 10, Rose),
            new Burst(8.04f, Shape.Palm,  -11, 14, 16, 7, Ice),
            new Burst(8.28f, Shape.Palm,   11, 14, 16, 7, Ice)
        };
        static readonly Burst[] Finale = {
            new Burst(1.55f, Shape.Rings,  -13, 17, 17, 7, Ice),
            new Burst(1.78f, Shape.Rings,   13, 17, 17, 7, Rose),
            new Burst(2.24f, Shape.Star,     0, 25, 16, 10, Gold),
            new Burst(3.12f, Shape.Palm,   -10, 12, 16, 5.5f, Mint),
            new Burst(3.28f, Shape.Palm,    10, 12, 16, 5.5f, Rose),
            new Burst(3.55f, Shape.Peony,    0, 21, 18, 9, Violet),
            new Burst(4.04f, Shape.Crackle,-14, 18, 16, 7, Rose),
            new Burst(4.26f, Shape.Crackle, 14, 18, 16, 7, Mint),
            new Burst(4.60f, Shape.Willow,   0, 20, 16, 12.5f, Gold)
        };

        Burst[] Score;
        static Burst[] Arrange(int seconds)
        {
            var result = new List<Burst>();
            // Work back from the final willow. Only the first phrase can be
            // partial. Never time-stretch a launch, a sound or a falling trail.
            const int phrase = 8;
            int ending = seconds - phrase;
            for (int block = (seconds - 1) / phrase; block >= 0; block--)
            {
                var bars = block == 0 ? Finale : block % 2 == 1 ? Opening : Interlude;
                foreach (var b in bars)
                {
                    float at = ending - block * phrase + b.At;
                    if (at < Ascent + .15f) continue;
                    float x = block > 0 && (block - 1) % 4 >= 2 ? -b.Centre.x : b.Centre.x;
                    result.Add(new Burst(at, b.Form, x, b.Centre.y, b.Centre.z, b.Radius, b.Tint));
                }
            }
            return result.ToArray();
        }
    }
}
