using UnityEngine;

namespace StarlightCabaret
{
    // Sample an entire run of footprints analytically. A paused room, a late join and
    // a high refresh rate all give the same stance without storing four world anchors.
    internal readonly struct StallCatFootwork
    {
        readonly int cycles;
        readonly float distance, span, progress, turn;
        readonly bool counter;
        internal float Phase => progress + .34f;

        internal StallCatFootwork(float fraction, float metres, float angle = 0, bool onCounter = false)
        {
            distance = metres / StallCatRig.Scale;
            turn = angle;
            counter = onCounter;
            cycles = angle != 0 ? Mathf.CeilToInt(Mathf.Abs(angle)/81)
                : Mathf.Max(1, Mathf.RoundToInt(distance/.35f + .68f));
            // Shorter first and last cycles let the paws leave and return to a square stance.
            span = cycles == 1 ? 1 : cycles - .68f;
            progress = fraction * span;
        }

        float Centre(int cycle, float beat)
        {
            if (cycles == 1) return beat;
            if (cycle == 0) return beat * .66f;
            if (cycle == cycles-1) return span - (1-beat)*.66f;
            // Vary print spacing within a straight crossing. Both paws on
            // a side keep the same timing offset and each print stays fixed.
            float shift=turn==0 ? .047f*Mathf.Sin(1.83f*cycle+distance) : 0;
            return cycle - .34f + beat + shift;
        }

        // Midpoints between lifts are the planted positions. Move only during
        // the return stroke. The landing index also drives the contact sounds.
        float Step(int paw, out float swing, out int landed)
        {
            // Lead a pivot with the inside forepaw and the opposite hind paw.
            bool first = turn<0 ? paw==0 || paw==3 : paw==1 || paw==2;
            float beat = turn != 0 ? (first ? .25f : .75f)
                : (paw < 2 ? .32f : .18f) + (paw%2)*.5f;
            int k = Mathf.Clamp(Mathf.RoundToInt(Phase-beat), 0, cycles-1);
            // The end cycles compress toward the edges. Choose the closer lift there.
            if (k>0 && 2*progress < Centre(k-1,beat)+Centre(k,beat)) k--;
            else if (k<cycles-1 && 2*progress > Centre(k,beat)+Centre(k+1,beat)) k++;
            float centre = Centre(k,beat);
            float from = k == 0 ? 0 : (Centre(k-1,beat)+centre)*.5f;
            float to = k == cycles-1 ? span : (centre+Centre(k+1,beat))*.5f;
            // The first and last cycles are compressed too. Leaving their
            // swings full length took both diagonals off the floor at once.
            bool end=cycles>1 && (k==0 || k==cycles-1);
            float half = turn == 0 ? (end ? .20f : .24f) : (end ? .165f : .25f);
            swing = Mathf.InverseLerp(Mathf.Max(0,centre-half), Mathf.Min(span,centre+half),progress);
            landed = k + (swing >= 1 ? 1 : 0);
            return Mathf.Lerp(from,to,StallCatRoute.Ease(swing));
        }

        internal int Contacts(int paw)
        {
            if (cycles == 0) return 0;
            Step(paw,out _,out int count);
            return count;
        }

        internal static float SwingHeight(bool front,float run) =>
            front ? .042f+.019f*run : .034f+.009f*run;

        // The wrist folds early, passes under the elbow, then opens for
        // a soft landing. The hind ankle follows a lower, later arc.
        internal static Vector3 Swing(int paw,float u,float lift,float run,out float toe)
        {
            bool front=paw<2;
            float open=StallCatRoute.Ease((u-(front?.305f:.245f))/.525f);
            toe=lift*Mathf.Lerp(front?54:34,front?-15:-10,open)*(1-.41f*run);
            float height=SwingHeight(front,run);
            float peak=front ? 1.34f-.68f*u : 1.08f-.16f*u;
            float outward=(paw%2==0 ? -1 : 1)*(front?.005f:.011f);
            return new Vector3(outward*lift,height*lift*peak,0);
        }

        internal Vector3 Offset(int paw, Vector3 foot, float yaw, out float twist, out float toe)
        {
            twist = toe = 0;
            if (cycles == 0) return Vector3.zero;
            float position = Step(paw,out float swing,out _);
            float advance = (position-progress)/span;
            float lift = 4*swing*(1-swing);
            lift *= lift;
            if (turn == 0)
            {
                var offset=Swing(paw,swing,lift*Mathf.Min(1,distance*4),0,out toe);
                offset.z=distance*advance;
                return offset;
            }
            twist = turn*advance;
            float amplitude = Mathf.Min(1,Mathf.Abs(turn)/45);
            var rotated = Quaternion.Euler(0,twist,0)*foot;
            if (counter)
            {
                var shift = StallCatRoute.CounterOffset(yaw+twist)-StallCatRoute.CounterOffset(yaw);
                rotated += Quaternion.Euler(0,-yaw,0)*shift/StallCatRig.Scale;
            }
            return rotated-foot + Vector3.up*(.044f*amplitude*lift);
        }
    }
}
