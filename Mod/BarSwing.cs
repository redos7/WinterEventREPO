using System;
using System.Collections.Generic;

namespace StarlightCabaret
{
    // One wing of the bar's doors: a pendulum on hinges that swing both ways. Whoever walks against it turns it as far and as fast as he goes; let go it falls shut, swings through to the other side and comes
    // to rest. Everybody works it out for himself from where the guests are, nothing of it is sent. No Unity in here (ci/door-tests runs it).
    internal sealed class BarSwing
    {
        /// A step of the pendulum (seconds), and how many of them a frame may take at most: a long frame changes nothing in how it swings.
        internal const float Step = 1 / 120f; internal const int Most = 24;
        /// Half the wing's thickness; the fastest a body may turn it (radians a second); how much of its speed it keeps when it strikes the limit.
        const float Thick = .024f, Fastest = 9, Bounce = .3f;
        /// Somebody near the doorway: where he was at the last picture and where he is now (metres, x east, z north), how thick he is.
        internal struct Body { internal int Id; internal float X0, Z0, X1, Z1, R; }

        readonly float hx, hz, dx, dz, ix, iz, length, pull, brake, most, least; readonly Dictionary<int, int> sides = new();
        /// Its angle (radians: 0 shut, more than 0 into the bar) and speed.
        internal float Angle { get; private set; } internal float Speed { get; private set; }
        /// The hardest it went through shut, and against its limit, since this was last asked (radians a second).
        internal float Passed, Knocked;
        internal bool Rests => Angle == 0 && Speed == 0;
        /// Hinge; which way the wing points when shut, and which way is into the bar (both of length one); how long it is; how hard it is pulled shut and braked; how far it opens inwards and outwards (degrees).
        internal BarSwing((float x, float z) hinge, (float x, float z) shut, (float x, float z) into, float length, float pull, float brake, float inwards, float outwards) { (hx, hz) = hinge; (dx, dz) = shut; (ix, iz) = into; this.length = length; this.pull = pull; this.brake = brake; most = inwards * (float)Math.PI / 180; least = -outwards * (float)Math.PI / 180; }

        /// One step; `part` how far the bodies are between their two places, `time` what lies between those (seconds).
        internal void Move(List<Body> bodies, float part, float time)
        {
            float low = float.MinValue, high = float.MaxValue, fastLow = 0, fastHigh = 0;
            foreach (var b in bodies)
            {
                float x = b.X0 + (b.X1 - b.X0) * part - hx, z = b.Z0 + (b.Z1 - b.Z0) * part - hz, far = (float)Math.Sqrt(x * x + z * z), reach = b.R + Thick; if (far < .04f || far > length + reach) { sides.Remove(b.Id); continue; }
                float at = (float)Math.Atan2(x * ix + z * iz, x * dx + z * dz); if (Math.Abs(at) > 2.6f) { sides.Remove(b.Id); continue; }
                // How far the wing's line has to keep from him, as an angle: beside the wing, or past its free edge.
                float keep = (float)(far * far <= length * length + reach * reach ? Math.Asin(Math.Min(1, reach / far)) : Math.Acos(Math.Max(-1, Math.Min(1, (far * far + length * length - reach * reach) / (2 * far * length)))));
                // (On which side of it he is stays as it was when he came near: nobody slips through a wing.)
                if (!sides.TryGetValue(b.Id, out int side)) sides[b.Id] = side = at >= Angle ? 1 : -1; // (The wing gets no faster than he is: where it slips off past its edge the line alone would fling it.)
                float fast = (float)Math.Sqrt((b.X1 - b.X0) * (b.X1 - b.X0) + (b.Z1 - b.Z0) * (b.Z1 - b.Z0)) / Math.Max(1e-4f, time) / Math.Max(.3f, far); fast = Math.Min(Fastest, fast);
                if (side > 0) { if (at - keep < high) { high = at - keep; fastHigh = fast; } } else if (at + keep > low) { low = at + keep; fastLow = fast; }
            }
            float was = Angle; if (was == 0 && Speed == 0 && low <= 0 && high >= 0) return; Speed += (-pull * Angle - brake * Speed) * Step; float a = Angle + Speed * Step;
            if (low > high) { a = (low + high) / 2; Speed = 0; }                       // between two who push from both sides it stands still
            else if (a < low) { a = low; Speed = Math.Max(Speed, Math.Max(0, Math.Min(fastLow, (a - was) / Step))); }
            else if (a > high) { a = high; Speed = Math.Min(Speed, Math.Min(0, Math.Max(-fastHigh, (a - was) / Step))); }
            if (a > most) { a = most; if (Speed > 0) { Knocked = Math.Max(Knocked, Speed); Speed *= -Bounce; } } else if (a < least) { a = least; if (Speed < 0) { Knocked = Math.Max(Knocked, -Speed); Speed *= -Bounce; } }
            if (was * a < 0) Passed = Math.Max(Passed, Math.Abs(Speed)); if (Math.Abs(a) < .007f && Math.Abs(Speed) < .04f && low <= 0 && high >= 0) { a = 0; Speed = 0; } Angle = a;
        }
        /// A frame of `dt` seconds for several wings; `left` is what of the time did not make a whole step.
        internal static void Frame(IReadOnlyList<BarSwing> wings, List<Body> bodies, float dt, ref float left)
        {
            left += dt; int n = Math.Min(Most, (int)(left / Step)); left = n == Most ? 0 : left - n * Step; if (n == 0) return; for (int k = 1; k <= n; k++) foreach (var w in wings) w.Move(bodies, k / (float)n, n * Step);
        }
    }
}
