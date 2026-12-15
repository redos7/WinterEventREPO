using System;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // Present the cat at the same point in room time on fast and slow links.
    // The reserve covers short bursts of jitter, including a stroke that
    // arrives straight after a new movement plan. Inputs still go out at once.
    internal sealed class StallCatPlayback
    {
        const double Reserve = .10;
        readonly Queue<(double Tick, JObject State)> pending = new Queue<(double, JObject)>();
        JObject latest;
        double lastTick;
        internal JObject Current { get; private set; }

        internal void Reset()
        {
            pending.Clear();
            latest=Current=null;
            lastTick=0;
        }

        static long? Start(JObject cat) => (long?)(cat["roam"] as JObject)?["start"];

        internal double Sample(JObject snapshot, ulong received, double estimate, float hz)
        {
            // Before the first motion packet, and in older rooms without
            // server paths, use the original whole-tick clock.
            if (!(estimate>=0) || snapshot["house"]==null)
            {
                pending.Clear();
                latest=Current=snapshot;
                return lastTick=received;
            }
            // TickNow includes one-way transit. Limit extrapolation during a
            // connection stall and never apply that transit a second time.
            double now=Math.Max(0,Math.Min(Math.Max(received,estimate),received+.12*hz)-Reserve*hz);
            // A falling ping must not play the end of a stroke twice.
            if (now<lastTick && lastTick-now<hz*.5) now=lastTick;
            lastTick=now;
            if (latest==null) Current=snapshot;
            else if (snapshot!=latest)
            {
                if ((ulong)snapshot["until"]!=(ulong)latest["until"])
                {
                    double duration=(bool?)snapshot["playing"]==true ? StallCatReaction.Duration : 2.4;
                    pending.Enqueue(((ulong)snapshot["until"]-Math.Round(duration*hz),snapshot));
                }
                else if (Start(snapshot)!=Start(latest) || (long)snapshot["house"]!=(long)latest["house"])
                {
                    // Path starts exclude time spent petting or playing.
                    double at=Start(snapshot) is long start ? start+(double)snapshot["delay"] : received;
                    pending.Enqueue((at,snapshot));
                }
                else if (pending.Count==0) Current=snapshot;
            }
            latest=snapshot;
            while (pending.Count>0 && pending.Peek().Tick<=now)
                Current=pending.Dequeue().State;
            return now;
        }
    }

    // Metres in the cabin's axes. Paws stand on the blanket, station apron, counter or raised boards.
    // Times are multiples of one room tick. The server samples the same stops for reach and pauses.
    internal sealed class StallCatRoute
    {
        internal enum Activity { Blanket, Sniff, Greet, Wash, Look, Bell }
        sealed class Stop
        {
            internal Vector3 At;
            internal float Yaw, Hold, Travel;
            internal Activity Act;
        }
        readonly Stop[] stops;
        internal readonly double Period;
        internal StallCatRoute()
        {
            using var reader = new StreamReader(Packed.Open("Grounds.StallCat.json"));
            var route = JArray.Parse(reader.ReadToEnd());
            stops = new Stop[route.Count];
            for (int i = 0; i < stops.Length; i++)
            {
                var p = route[i]; var a = p["at"];
                stops[i] = new Stop {
                    At = new Vector3((float)a[0], (float)a[1], (float)a[2]),
                    Yaw = (float)p["yaw"], Hold = (float)p["hold"], Travel = (float)p["travel"],
                    Act = (Activity)Enum.Parse(typeof(Activity), (string)p["act"])
                };
                Period += (double)p["hold"] + (double)p["travel"];
            }
        }

        internal struct Pose
        {
            internal Vector3 At;
            internal float Yaw, ExitYaw, Walk, Stride, Hop, Pitch, Crouch, Rest, Elapsed, Remaining;
            internal float Turn, Flight, Push, Land, Gather, Height;
            internal StallCatFootwork Steps;
            internal StallCatGait Gait;
            internal StallCatRoam.Intent Mode;
            internal float Side, Progress, Run;
            internal int Falls;
            internal Activity Act;
            internal bool Jumping, Inside, OnCounter, AtCounterCentre;
        }

        static float Heading(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        internal static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
        internal static Vector3 CounterOffset(float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad;
            float side = Mathf.Sin(angle);
            return new Vector3(-.10f * Mathf.Abs(side), 0, .188f * Mathf.Max(0,-side) * Mathf.Max(0,-Mathf.Cos(angle)));
        }

        internal Pose Sample(double seconds)
        {
            float t = (float)(seconds % Period);
            int i = 0;
            while (i < stops.Length - 1 && t >= stops[i].Hold + stops[i].Travel)
            {
                t -= stops[i].Hold + stops[i].Travel;
                i++;
            }
            var a = stops[i]; var b = stops[(i + 1) % stops.Length];
            var prev = stops[(i + stops.Length - 1) % stops.Length];
            var delta = b.At - a.At;
            bool leap = Mathf.Abs(delta.y) > .01f;
            float heading = Heading(delta), left = a.Hold - t;
            var p = new Pose { At = a.At, Act = a.Act, Elapsed = t, Remaining = left,
                               Inside = a.At.z > 0, OnCounter = a.At.y == .75f, Yaw = heading, ExitYaw = heading };
            if (left >= 0)
            {
                float arrival = Heading(a.At-prev.At);
                float entry = Mathf.DeltaAngle(arrival,a.Yaw), exit = Mathf.DeltaAngle(a.Yaw,heading);
                float Duration(float angle, float other) =>
                    Mathf.Min(a.Hold*(Mathf.Abs(other)<1 ? .84f : .46f), .40f + Mathf.Abs(angle)*.00345f);
                float enterTime = Duration(entry,exit), exitTime = Duration(exit,entry);
                bool entering = t < enterTime;
                float uTurn = entering ? t/enterTime : 1-left/exitTime;
                float turn = entering ? entry : exit;
                float fraction = Ease(uTurn);
                p.Yaw = (entering ? arrival : a.Yaw) + turn*fraction;
                // Match the server's stop before the pivot shifts the rendered body.
                p.AtCounterCentre = p.OnCounter && a.At.x == 0;
                if (uTurn > 0 && uTurn < 1 && Mathf.Abs(turn) > .01f)
                {
                    p.Turn = Mathf.Clamp(turn/105,-1,1)*Mathf.Sin(Mathf.PI*uTurn);
                    p.Steps = new StallCatFootwork(fraction,0,turn,p.AtCounterCentre);
                }
                if (p.AtCounterCentre) p.At += CounterOffset(p.Yaw);
                // Finish planting the last paw before shifting into a seated or sleeping pose.
                p.Rest = Ease((t-enterTime+.04f)/.42f)*Ease((left-exitTime+.04f)/.44f);
                if (leap)
                {
                    p.Gather = Ease((.49f-left)/.34f)*Ease(left/.16f);
                    p.Push = Ease((.17f-left)/.17f);
                }
                if (prev.At.y != a.At.y)
                {
                    p.Land = 1-Ease(t/.18f);
                    p.Crouch = Ease(t/.091f)*(1-Ease((t-.091f)/.254f));
                }
                return p;
            }
            float u = Mathf.Clamp01(-left / a.Travel);
            if (leap)
            {
                p.Jumping = true;
                p.Flight = u;
                p.Height = delta.y;
                p.Push = 1-Ease(u/.41f);
                p.Land = Ease((u-.59f)/.41f);
                // Tuck the rear paws and clear the candy jar before coming down on the boards.
                p.OnCounter |= b.At.y == .75f;
                float along = a.At.z > 0 || b.At.z > 0 ? Ease(u) : u;
                p.At += delta * along;
                if (a.At.y == .75f && a.At.x == 0) p.At += CounterOffset(heading)*(1-along);
                if (b.At.y == .75f && b.At.x == 0) p.At += CounterOffset(heading)*along;
                // Constant gravity, with the peak shifted towards the higher surface.
                p.At.y += .5f * 9.81f * a.Travel * a.Travel * u * (1 - u);
                p.Hop = Mathf.Sin(Mathf.PI * u);
                p.Pitch = p.Hop * Mathf.Clamp(42 * (u - .5f) - 25 * delta.y, -28, 28);
            }
            else
            {
                // Ease over the first and last 15%. Integrate that speed for stride and position.
                float ramp = Mathf.Min(u, 1 - u);
                float travel = ramp < .15f ? ramp * ramp / .30f : ramp - .075f;
                travel /= .85f;
                if (u > .5f) travel = 1 - travel;
                if (p.OnCounter && a.At.x == 0)
                {
                    p.At.x -= .10f;
                    delta.x += .10f;
                }
                p.At += delta * travel;
                p.Walk = Mathf.Clamp01(ramp / .15f);
                p.Steps = new StallCatFootwork(travel,delta.magnitude);
                p.Stride = p.Steps.Phase;
            }
            return p;
        }
    }
}
