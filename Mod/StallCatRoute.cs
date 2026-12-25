using System;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // Motion samples carry the room tick. Use their actual dispatch times so
    // a long render frame cannot move the clock forward by that frame's length.
    internal sealed class StallCatClock
    {
        bool ready;
        double origin, last;

        internal void Reset() => ready=false;

        internal void Observe(ulong tick, double arrival, float hz, int roundTripMs)
        {
            double transit=Math.Min(.30,Math.Max(0,roundTripMs)*.0005);
            double sample=arrival-tick/(double)hz-transit;
            double elapsed=arrival-last;
            // Drop the old anchor after a break or a backlog during room load.
            // Bound the influence of a retransmit or a burst of queued packets.
            if (!ready || elapsed>1 || sample<origin-.4)
                origin=sample;
            else
                origin+=Math.Max(-.08,Math.Min(.04,sample-origin))*(1-Math.Exp(-elapsed*3));
            ready=true;
            last=arrival;
        }

        internal double Now(double now, float hz) => ready ? (now-origin)*hz : -1;
    }

    // Present the cat at the same point in room time on fast and slow links.
    // The reserve covers short bursts of jitter, including a stroke that
    // arrives straight after a new movement plan. Inputs still go out at once.
    internal sealed class StallCatPlayback
    {
        internal const double Reserve = .26;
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

        // A stay that is cut short or extended keeps its start. `made` is
        // the tick of the decision, which is when it takes effect.
        static long? Start(JObject cat) => cat["roam"] is JObject path ? (long?)path["start"]
            : (long?)(cat["stay"] as JObject)?["made"];

        internal double Sample(JObject snapshot, ulong received, double estimate, float hz, StallCatRoam feet=null,
                               StallCatRoute route=null)
        {
            // Before the first motion packet, and in older rooms without
            // server paths, use the original whole-tick clock.
            if (!(estimate>=0) || snapshot["house"]==null)
            {
                pending.Clear();
                latest=Current=snapshot;
                return lastTick=received;
            }
            // During a brief gap keep playing the confirmed segment. Clamping
            // to the latest datagram alone can freeze a paw halfway through a
            // rub. Stop at the endpoint if the next decision has not arrived.
            double limit=received+.10*hz;
            if (estimate>limit+Reserve*hz)
            {
                double end=(double)snapshot["until"];
                if (snapshot["roam"] is JObject path)
                {
                    if (path["span"]!=null)
                        end=Math.Max(end,(double)path["start"]+(double)path["turn"]+(double)path["span"]+(double)snapshot["delay"]);
                }
                else if (snapshot["stay"] is JObject stay)
                    end=Math.Max(end,(double)stay["start"]+(double)stay["hold"]+(double)stay["travel"]+(double)snapshot["delay"]);
                else end=Math.Max(end,received+hz);
                limit=Math.Max(limit,Math.Min(end,received+1.5*hz));
            }
            double now=Math.Max(0,Math.Min(Math.Max(received,estimate)-Reserve*hz,limit));
            // A falling ping must not play the end of a stroke twice.
            if (now<lastTick && lastTick-now<hz*2) now=lastTick;
            lastTick=now;
            Receive(snapshot,received,hz);
            while (pending.Count>0 && pending.Peek().Tick<=now)
            {
                var next=pending.Dequeue().State;
                // A burst may replace a whole path before a frame presents it.
                // The next stride still needs that segment's last footholds.
                if (Current["roam"] is JObject path && Start(Current)!=Start(next))
                    feet?.Prepare(path,route,((long?)Current["house"]??0)/(double)hz,Current["stay"] as JObject);
                Current=next;
            }
            return now;
        }

        internal void Receive(JObject snapshot, ulong received, float hz)
        {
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
                    // The room resumes the indoor greeting at phase 18.3 s.
                    // Schedule the handoff relative to that origin.
                    double at=Start(snapshot) is long start ? start+(double)snapshot["delay"] :
                        Start(latest)!=null ? (long)snapshot["house"]+(double)snapshot["delay"]+Math.Round(18.3*hz) : received;
                    pending.Enqueue((at,snapshot));
                }
                else if (pending.Count==0) Current=snapshot;
            }
            latest=snapshot;
        }
    }

    // Metres in the cabin's axes. Paws stand on the blanket, station apron, counter or raised boards.
    // Times are multiples of one room tick. The server samples the same stops for reach and pauses.
    internal sealed class StallCatRoute
    {
        internal enum Activity { Blanket, Sniff, Greet, Wash, Look, Bell, Loaf, Stretch, Dig, Scratch, Shake, Flick, Swat, Stalk,
                                  Watch, Doze, Sneeze, Groom, Roll, Spin, Rise, Fetch, Offer, Hop }
        sealed class Stop
        {
            internal Vector3 At;
            internal float Yaw, Hold, Travel;
            internal Activity Act;
        }
        // One visit to a stop, with the way in and the way out. The room
        // chooses these as the cat goes along. Prev is negative on arriving
        // from the snow on foot.
        internal sealed class Stay
        {
            internal int Prev, At, Next;
            internal Activity Act;
            internal double Start;
            internal float Hold, Travel, Side=-1, Beat=.5f;
            internal double End => Start+Hold+Travel;
        }
        // The body language of a mood. All zero is an ordinary day.
        internal struct Temper
        {
            internal float Weary, Fond, Lively, Wary;
            internal static Temper From(JToken t)
            {
                return t==null ? default : Of((float)t[0]/100,(float)t[1]/100,(float)t[2]/100,(float)t[3]/100);
            }
            internal static Temper Of(float energy,float trust,float play,float fear)
            {
                return new Temper {
                    Weary=Ease((.42f-energy)/.36f), Fond=Mathf.Clamp01(trust*1.5f),
                    Lively=Mathf.Clamp01((play-.35f)*1.7f)*Mathf.Clamp01(energy*1.6f), Wary=Ease(fear/.8f)
                };
            }
            internal static Temper Lerp(Temper a,Temper b,float t) => new Temper {
                Weary=Mathf.Lerp(a.Weary,b.Weary,t), Fond=Mathf.Lerp(a.Fond,b.Fond,t),
                Lively=Mathf.Lerp(a.Lively,b.Lively,t), Wary=Mathf.Lerp(a.Wary,b.Wary,t)
            };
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
            internal float Turn, LookAhead, TrailSniff, Flight, Push, Land, Gather, Height, Rhythm;
            internal float BellBeat => 1.46f+1.04f*Rhythm;
            internal StallCatFootwork Steps;
            internal StallCatGait Gait;
            internal StallCatRoam.Intent Mode;
            internal float Side, Beat, Progress, Run, PathAge;
            internal Temper Mood;
            internal int Falls;
            internal Activity Act;
            internal bool Jumping, Inside, OnCounter, AtCounterCentre, OnBlanket, Arriving;
        }

        static float Heading(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        internal static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
        internal static Vector3 CounterOffset(float yaw)
        {
            float angle = yaw * Mathf.Deg2Rad;
            float side = Mathf.Sin(angle);
            // Ease into the forward shift from zero. A plain clamp stopped
            // the body dead as a fast pivot swung through side-on.
            float back = Mathf.Max(0,-Mathf.Cos(angle));
            back = 1.1f * back * back / (back + .1f);
            return new Vector3(-.10f * Mathf.Abs(side), 0, .188f * Mathf.Max(0,-side) * back);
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
            var p=Sample(stops[(i + stops.Length - 1) % stops.Length],stops[i],stops[(i + 1) % stops.Length],
                stops[i].Act,stops[i].Hold,stops[i].Travel,t);
            p.Side=-1;
            p.Beat=.5f;
            return p;
        }

        JObject read;
        Stay stay;
        internal Pose Sample(JObject plan,double seconds)
        {
            if (plan!=read)
            {
                float hz=NativeCabaretClient.TickHz;
                stay=new Stay {
                    Prev=(int)plan["prev"], At=(int)plan["at"], Next=(int)plan["next"],
                    Act=Known((string)plan["act"],Activity.Look),
                    Start=(double)plan["start"]/hz, Hold=(float)plan["hold"]/hz, Travel=(float)plan["travel"]/hz,
                    Side=(float)plan["side"], Beat=(float)plan["beat"]
                };
                read=plan;
            }
            return Sample(stay,seconds);
        }

        internal Pose Sample(Stay s,double seconds)
        {
            var p=Sample(s.Prev<0 ? null : stops[s.Prev],stops[s.At],stops[s.Next],s.Act,s.Hold,s.Travel,
                Mathf.Max(0,(float)(seconds-s.Start)));
            p.Side=s.Side;
            p.Beat=s.Beat;
            return p;
        }

        internal Stay At(double seconds)
        {
            double t=seconds%Period, start=seconds-t;
            int i=0;
            while (i<stops.Length-1 && t>=stops[i].Hold+stops[i].Travel)
            {
                t-=stops[i].Hold+stops[i].Travel;
                start+=stops[i].Hold+stops[i].Travel;
                i++;
            }
            return new Stay {
                Prev=(i+stops.Length-1)%stops.Length, At=i, Next=(i+1)%stops.Length,
                Act=stops[i].Act, Start=start, Hold=stops[i].Hold, Travel=stops[i].Travel
            };
        }

        // Each leg has clearance both ways, along the same curve.
        internal float Leg(int a,int b)
        {
            for (int i=0;i<stops.Length;i++)
            {
                var from=stops[i].At; var to=stops[(i+1)%stops.Length].At;
                if (from==stops[a].At && to==stops[b].At || from==stops[b].At && to==stops[a].At) return stops[i].Travel;
            }
            throw new ArgumentException($"No leg from stop {a} to {b}");
        }

        // A newer room may name a habit that this version does not have.
        internal static Activity Known(string name,Activity otherwise) =>
            Enum.TryParse(name,out Activity act) ? act : otherwise;

        static Pose Sample(Stop prev,Stop a,Stop b,Activity act,float hold,float travelTime,float t)
        {
            var delta = b.At - a.At;
            bool leap = Mathf.Abs(delta.y) > .01f;
            float heading = Heading(delta), left = hold - t;
            var p = new Pose { At = a.At, Act = act, Elapsed = t, Remaining = left, OnBlanket = a.At.y == .384f,
                               Inside = a.At.z > 0, OnCounter = a.At.y == .75f, Yaw = heading, ExitYaw = heading };
            if (left >= 0)
            {
                // On foot the cat has already turned towards the jump.
                float arrival = prev==null ? heading : Heading(a.At-prev.At);
                float facing = prev==null ? heading : a.Yaw;
                float entry = Mathf.DeltaAngle(arrival,facing), exit = Mathf.DeltaAngle(facing,heading);
                float Duration(float angle, float other) =>
                    Mathf.Min(hold*(Mathf.Abs(other)<1 ? .84f : .46f), .40f + Mathf.Abs(angle)*.00345f);
                float enterTime = Duration(entry,exit), exitTime = Duration(exit,entry);
                bool entering = t < enterTime;
                float uTurn = entering ? t/enterTime : 1-left/exitTime;
                float turn = entering ? entry : exit;
                float fraction = Ease(uTurn);
                p.Yaw = (entering ? arrival : facing) + turn*fraction;
                // Look into the next turn before the paws start to pivot.
                // Include the end of the entry turn on short stops.
                float ahead=arrival+entry*Ease((t+.23f)/enterTime)+exit*Ease(1-(left-.23f)/exitTime);
                p.LookAhead=Mathf.DeltaAngle(p.Yaw,ahead);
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
                if (prev==null)
                {
                    p.Arriving = true;
                    p.Rest = 0;
                }
                else if (prev.At.y != a.At.y)
                {
                    p.Land = 1-Ease(t/.18f);
                    p.Crouch = Ease(t/.091f)*(1-Ease((t-.091f)/.254f));
                }
                return p;
            }
            float u = Mathf.Clamp01(-left / travelTime);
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
                p.At.y += .5f * 9.81f * travelTime * travelTime * u * (1 - u);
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
