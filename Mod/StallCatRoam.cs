using Pose = StarlightCabaret.StallCatRoute.Pose;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // A decision travels in the ordinary festive snapshot. Evaluate its position at
    // the render tick, even on clients joining halfway through a turn or a pursuit.
    internal sealed partial class StallCatRoam
    {
        internal enum Intent { None, Explore, Sniff, Rest, Follow, Rub, Chase, Pounce, Home }
        internal Intent Mode { get; private set; }
        internal int Actor { get; private set; }
        internal int Prop { get; private set; } = -1;
        internal bool Hunting => Mode==Intent.Chase || Mode==Intent.Pounce;
        internal bool CanPlay => Mode==Intent.Rest || Mode==Intent.Sniff;
        // It cannot jump at a toy from its back or while it spins.
        internal bool Playable(Pose p) => CanPlay && p.PathAge>=.35f && act!=Activity.Roll && (act!=Activity.Spin || p.PathAge>=pivot);
        internal bool Outside => Mode!=Intent.None;
        readonly StallCatGait gait = new StallCatGait();
        JObject source;
        Vector3 from, to, correction;
        double start;
        float pivot, duration, yaw, heading, side, yawError, lead, leadRest;
        float bend, scent, entrySlope, beat;
        Activity act;
        float blendDuration, angleOffset, spinOffset, redirect;
        Vector3 positionOffset, speedOffset;
        bool rolling, loaded;

        bool atCounter;
        float arrivalYaw, arrivalTime;

        internal void Reset(bool returning=false)
        {
            atCounter=returning && Mode==Intent.Home;
            if (atCounter)
            {
                arrivalYaw=gait.Yaw;
                arrivalTime=0;
            }
            else gait.Reset();
            through=lastPresented=-1;
            source=null;
            loaded=false;
            blendDuration=0;
            Mode=Intent.None;
            Actor=0;
            Prop=-1;
        }

        // Preserve the last outdoor footholds. Turn straight towards the
        // jump instead of greeting the snow and immediately reversing.
        internal Pose Indoor(StallCatRoute route,double phase,float dt,bool sharedReturn=false)
        {
            var p=route.Sample(phase);
            p.Arriving=p.Act==Activity.Greet && !p.OnCounter && !p.Jumping;
            return Indoor(p,dt,sharedReturn);
        }

        internal Pose Indoor(Pose p,float dt,bool sharedReturn=false)
        {
            if (!atCounter)
            {
                // A client arriving after the Home path has no approach yaw.
                // The room resumes Greet facing the jump, skipping its greeting.
                if (sharedReturn && p.Arriving)
                {
                    p.Yaw=p.ExitYaw;
                    p.Rest=p.Turn=p.LookAhead=0;
                    p.Steps=default;
                }
                return p;
            }
            if (!p.Arriving)
            {
                atCounter=false;
                gait.Reset();
                return p;
            }
            float turn=Mathf.DeltaAngle(arrivalYaw,p.ExitYaw);
            arrivalTime+=dt;
            p.Yaw=arrivalYaw+turn*Ease(arrivalTime/(.22f+Mathf.Abs(turn)/225));
            p.LookAhead=Mathf.DeltaAngle(p.Yaw,p.ExitYaw);
            p.Rest=0;
            gait.Apply(ref p,dt);
            return p;
        }

        void Read(JObject plan,StallCatRoute route,double house,JObject stay)
        {
            Vector3 At(string key) => new Vector3((float)plan[key][0],.016f,(float)plan[key][1]);
            float rate=NativeCabaretClient.TickHz;
            start=(double)plan["start"]/rate;
            pivot=(float)plan["turn"]/rate;
            duration=(float)plan["span"]/rate;
            yaw=(float)plan["yaw"];
            heading=(float)plan["heading"];
            // Older rooms send only the chord. In a curved plan the
            // body turns onto its tangent, then turns with each footfall.
            bend=(float?)plan["bend"]??0;
            scent=(float?)plan["scent"]??0;
            entrySlope=Mathf.Atan(bend)*Mathf.Rad2Deg;
            if (bend!=0) heading=yaw+Mathf.DeltaAngle(yaw,heading+entrySlope);
            side=(float)plan["side"];
            rolling=(bool)plan["rolling"];
            from=At("from"); to=At("to");
            Actor=(int)plan["actor"]; Prop=(int)plan["prop"];
            Mode=System.Enum.Parse<Intent>((string)plan["mode"]);
            // Rooms from before the habits only tell a sniff from a rest.
            // Stay on all four paws for a quick look around.
            act=Known((string)plan["act"],Mode==Intent.Sniff ? Activity.Sniff :
                Mode==Intent.Rest && duration>=1.6f ? Activity.Greet : Activity.Look);
            beat=(float?)plan["beat"]??.5f;
            if (side==0) side=-1;
            // The room leaves the indoor route part-way through the sniff on
            // the apron. Continue that stop's clock, so the scoop already in
            // progress finishes once instead of snapping back and repeating.
            lead=0;
            if (route!=null && CanPlay && from==to)
            {
                var stop=stay!=null ? route.Sample(stay,start) : route.Sample(start-house);
                if (stop.Act==act && stop.Remaining>=0 && (stop.At-from).sqrMagnitude<.000001f)
                    Continue(stop);
            }
        }

        void Continue(Pose stop)
        {
            lead=stop.Elapsed;
            leadRest=stop.Rest;
        }

        static Vector3 Arc(Vector3 a,Vector3 b,float slope,float t) =>
            Vector3.Lerp(a,b,t)+new Vector3(b.z-a.z,0,a.x-b.x)*(slope*t*(1-t));

        // Integrate the ease-in and brake ramps used by CatPath.sample. Preserve
        // momentum when a moving guest or a rolling ball shifts the destination.
        internal Pose Evaluate(double clock)
        {
            float age=Mathf.Max(0,(float)(clock-start));
            float u=Mathf.Clamp01((age-pivot)/duration);
            float ramp=Mathf.Min(.26f/duration,.46f);
            float rise=rolling?0:ramp;
            float area=1-(rise+ramp)*.5f;
            float distance=u<rise ? u*u/(2*rise) : u>1-ramp ? area-(1-u)*(1-u)/(2*ramp) : u-.5f*rise;
            // A rolling change of direction has no stationary pivot. Distribute
            // that turn over the first steps of the new segment.
            float steer=rolling ? .08f+Mathf.Abs(heading-yaw)/325 : Mathf.Max(pivot,.035f);
            float angle=Mathf.Lerp(yaw,heading,Steer(age,steer,Mathf.Abs(heading-yaw)));
            float fraction=distance/area;
            float noseDown=0;
            if (scent>0)
            {
                // Match CatPath.sample, including when petting freezes the
                // clock. Follow the scent without stopping to scoop snow.
                float seconds=area*duration;
                float t=Mathf.Clamp01(.5f+(fraction-scent)*seconds/1.44f);
                fraction=(fraction*seconds-.56f*Ease(t))/(seconds-.56f);
                noseDown=4*t*(1-t);
            }
            Vector3 position=Arc(from,to,bend,fraction);
            float gaze=heading;
            if (bend!=0)
            {
                float Tangent(float t) => Mathf.Atan(bend*(1-2*t))*Mathf.Rad2Deg-entrySlope;
                angle+=Tangent(fraction);
                gaze+=Tangent(Mathf.Min(1,fraction+.44f/(duration*area)));
            }
            if (age<blendDuration)
            {
                // Cubic Hermite residual. Enter with the old position and
                // velocity, then meet the exact new path with zero error.
                float fade=1-age/blendDuration;
                // After a missing turn the previous plan may still be a sit.
                // Transfer weight first, then accelerate into the new heading.
                float carry=fade*fade*age;
                position+=Ease(fade)*positionOffset+carry*speedOffset;
                position+=redirect*age*carry*(3*positionOffset+2*blendDuration*speedOffset)/(blendDuration*blendDuration);
                angle+=Ease(fade)*angleOffset+age*fade*fade*spinOffset;
            }
            float elapsed=Mathf.Max(0,age-pivot);
            float remaining=Mathf.Max(0,duration-elapsed);
            float rest=CanPlay ? Ease(elapsed/.55f)*Ease(remaining/.47f) : 0;
            if (lead>0)
            {
                rest=Mathf.Lerp(leadRest,1,Ease(age/.3f))*Ease(remaining/.47f);
                elapsed+=lead;
            }
            // The crouch before a pounce runs up to the spring at zero.
            if (act==Activity.Stalk) elapsed-=Mathf.Max(0,duration-Spring);
            return new Pose {
                At=position, Yaw=angle, LookAhead=Mathf.DeltaAngle(angle,gaze), Mode=Mode, Side=side, Beat=beat,
                TrailSniff=noseDown*noseDown,
                Elapsed=elapsed, Remaining=remaining, Progress=u, PathAge=age,
                Rest=rest, Act=act
            };
        }

        static float Steer(float age,float seconds,float degrees)
        {
            // Keep the usual ease for gentle turns. For a tight pivot reserve
            // time to brake instead of hitting the angular speed cap at the end.
            float cruise=degrees/305;
            if (cruise<=seconds/1.5f) return Ease(age/seconds);
            seconds=Mathf.Max(seconds,cruise+.075f);
            float ramp=seconds-cruise;
            float t=Mathf.Max(0,Mathf.Min(age,seconds-age));
            float part=t<ramp ? t*t/(2*ramp) : t-.5f*ramp;
            return age<seconds*.5f ? part/cruise : 1-part/cruise;
        }

        // Keep a short history in room ticks. A new path often reaches two
        // players on different frames. Replay from the same last foothold
        // instead of integrating each client's render-time corrections.
        const int History=80;
        sealed class StepFrame
        {
            internal long Tick=-1;
            internal Pose Pose;
            internal readonly StallCatGait Feet=new StallCatGait();
        }
        readonly StepFrame[] steps=new StepFrame[History];
        long through=-1, lastPresented=-1, firstTick;

        void AdvanceFeet(long target)
        {
            double hz=NativeCabaretClient.TickHz;
            if (through<0 || target-through>History)
            {
                // Warm up a late join from the current segment. Bound the work
                // if a suspended game wakes up on a stale room clock.
                through=System.Math.Max(firstTick,target-(long)(hz*12))-1;
                if (through>=0 && steps[through%History]!=null) steps[through%History].Tick=-1;
            }
            while (through<target)
            {
                var prior=through<0?null:steps[through%History];
                long tick=++through;
                var frame=steps[tick%History]??=new StepFrame();
                frame.Tick=tick;
                frame.Pose=Evaluate(tick/hz);
                if (prior!=null && prior.Tick==tick-1) frame.Feet.CopyFrom(prior.Feet);
                else frame.Feet.Reset();
                frame.Feet.Apply(ref frame.Pose,(float)(1/hz),this,tick/hz);
            }
        }

        void SharedFeet(ref Pose p,double clock)
        {
            // The interpolated clock can still be just behind the new plan.
            double now=System.Math.Max(firstTick,clock*NativeCabaretClient.TickHz);
            long tick=(long)System.Math.Floor(now);
            // An accepted pet freezes travel, sometimes a tick behind the
            // last frame. Reuse those contacts, including the preceding path.
            if (through>tick+1 && (steps[tick%History]?.Tick!=tick || steps[(tick+1)%History]?.Tick!=tick+1))
                through=-1;
            // Bracket each footfall with its two neighbouring samples so
            // velocity stays continuous between 50 Hz poses. Prepare rewinds
            // speculative samples when a different plan arrives.
            AdvanceFeet(tick+2);
            var a=steps[tick%History];
            var b=steps[(tick+1)%History];
            float u=(float)(now-tick);
            var prior=tick>0 ? steps[(tick-1)%History] : null;
            gait.Interpolate(prior?.Tick==tick-1 ? prior.Feet : a.Feet,
                a.Feet,b.Feet,steps[(tick+2)%History].Feet,u);
            p.Gait=gait;
            // The count starts again as the cat sets off. Only its fraction
            // matters, so take the short way round.
            p.Stride=a.Pose.Stride+u*(Mathf.Repeat(b.Pose.Stride-a.Pose.Stride+.5f,1)-.5f);
            p.Walk=Mathf.Lerp(a.Pose.Walk,b.Pose.Walk,u);
            p.Run=Mathf.Lerp(a.Pose.Run,b.Pose.Run,u);
            p.Turn=Mathf.Lerp(a.Pose.Turn,b.Pose.Turn,u);
            if (lastPresented>=0 && tick-lastPresented<History-1)
                for(long n=lastPresented+1;n<=tick;n++)
                    if (steps[n%History] is StepFrame s && s.Tick==n) p.Falls|=s.Pose.Falls;
            if (tick>lastPresented || lastPresented-tick>=History) lastPresented=tick;
        }

        const float Spring=1.35f;

        internal bool Prepare(JObject plan,StallCatRoute route=null,double house=0,JObject stay=null)
        {
            if (plan==source) return false;
            source=plan;
            long first=(long)plan["start"];
            bool changed=!loaded || first!=firstTick;
            bool handover=loaded && changed && first>firstTick;
            Pose before=default, earlier=default;
            float step=1f/NativeCabaretClient.TickHz;
            if (handover)
            {
                double time=first/(double)NativeCabaretClient.TickHz;
                before=Evaluate(time);
                earlier=Evaluate(time-step);
            }
            if (loaded && changed)
            {
                // The frames before the change have already led the feet up
                // to its first tick. Carry on from there.
                long prior=first;
                if (prior>through) AdvanceFeet(prior);
                else through=prior>=0 && steps[prior%History]?.Tick==prior ? prior : -1;
            }
            firstTick=first;
            Read(plan,route,house,stay);
            if (changed) blendDuration=0;
            if (handover)
            {
                // Use room ticks, not arrival times. Every observer that saw
                // the preceding route gets the same transition into this one.
                var next=Evaluate(start+step);
                positionOffset=before.At-from;
                angleOffset=Mathf.DeltaAngle(yaw,before.Yaw);
                speedOffset=(before.At-earlier.At-(next.At-from))/step;
                spinOffset=(Mathf.DeltaAngle(earlier.Yaw,before.Yaw)-Mathf.DeltaAngle(yaw,next.Yaw))/step;
                redirect=Ease((Mathf.Abs(angleOffset)-80)/85)*Ease(positionOffset.magnitude/.36f);
                if (positionOffset.sqrMagnitude<.64f)
                    blendDuration=.16f+Mathf.Min(.2f,.55f*positionOffset.magnitude+Mathf.Abs(angleOffset)/850)+.14f*redirect;
            }
            loaded=true;
            return changed;
        }

        internal Pose Sample(JObject plan, double clock, float dt, Pose previous, bool ready,
                             StallCatRoute route=null, double house=0, JObject stay=null)
        {
            atCounter=false;
            if (Prepare(plan,route,house,stay))
            {
                if (ready && (clock-dt>=start || previous.Gait==null))
                {
                    Pose next=Evaluate(clock-dt);
                    // Correct only the residual between plans. An on-time handover
                    // should have no extra lag, even while changing direction.
                    Pose prior=previous;
                    correction=Vector3.ClampMagnitude(prior.At-next.At,.55f);
                    yawError=Mathf.DeltaAngle(next.Yaw,prior.Yaw);
                }
                else { correction=Vector3.zero; yawError=0; }
            }
            var pose=Evaluate(clock);
            SharedFeet(ref pose,clock);
            pose.At=gait.Position;
            pose.Yaw=gait.Yaw;
            correction*=Mathf.Exp(-13*dt);
            yawError=Mathf.MoveTowards(yawError,0,Mathf.Min(Mathf.Abs(yawError)*12,445)*dt);
            pose.At+=correction;
            pose.Yaw+=yawError;
            if (ready && previous.Gait!=null && (pose.At-previous.At).sqrMagnitude<.64f)
            {
                // A burst of late snapshots must not consume a whole stride on
                // one frame. Catch up at a fast trot, including through a pivot.
                pose.At=Vector3.MoveTowards(previous.At,pose.At,2.08f*dt);
                pose.Yaw=Mathf.MoveTowardsAngle(previous.Yaw,pose.Yaw,305*Mathf.Min(dt,.04f));
            }
            return pose;
        }
    }

    // Outdoor steps can change direction between two footfalls. Each paw keeps
    // its own stall-space contact until lift-off, then lands ahead of the body.
    internal sealed class StallCatGait
    {
        struct Foot
        {
            internal Vector3 Plant, Start, End, Offset, LandingSpeed;
            internal float Swing, Duration, Twist, Toe, Angle, StartAngle, Spread, Lift;
        }
        readonly Foot[] feet=new Foot[4];
        Vector3 last, velocity;
        float yaw, spin, phase, hindPhase, pace;
        bool moving, pivoting, ready;
        internal void CopyFrom(StallCatGait other)
        {
            last=other.last; yaw=other.yaw; spin=other.spin; phase=other.phase;
            hindPhase=other.hindPhase; moving=other.moving; pivoting=other.pivoting;
            pace=other.pace; ready=other.ready; velocity=other.velocity;
            System.Array.Copy(other.feet,feet,feet.Length);
        }

        internal void Interpolate(StallCatGait prior,StallCatGait a,StallCatGait b,StallCatGait next,float u)
        {
            // Monotone Hermite slopes stop at the top of the swing and at
            // contact. Interpolate in stall space so a planted foot has zero
            // velocity even while the shoulders turn over it.
            static float Slope(float x,float y) => x*y<=0 ? 0 : 2*x*y/(x+y);
            float Curve(float w,float x,float y,float z)
            {
                float delta=y-x;
                return x+delta*Ease(u)+u*(1-u)*((1-u)*Slope(x-w,delta)-u*Slope(delta,z-y));
            }
            CopyFrom(a);
            last=Vector3.Lerp(a.last,b.last,u);
            velocity=Vector3.Lerp(a.velocity,b.velocity,u);
            yaw=Mathf.LerpAngle(a.yaw,b.yaw,u);
            Quaternion inverse=Quaternion.Euler(0,-yaw,0);
            for (int i=0;i<feet.Length;i++)
            {
                ref Foot f=ref feet[i];
                var w=prior.feet[i]; var x=a.feet[i]; var y=b.feet[i]; var z=next.feet[i];
                // Indoors the gait goes on from this frame, not from the
                // tick before it. Finish a step from where it is shown.
                if (x.Duration>0 && y.Swing>x.Swing)
                {
                    f.Swing=Mathf.Lerp(x.Swing,y.Swing,u);
                    f.End=Vector3.Lerp(x.End,y.End,u);
                    f.Angle=Mathf.LerpAngle(x.Angle,y.Angle,u);
                }
                f.Plant=new Vector3(Curve(w.Plant.x,x.Plant.x,y.Plant.x,z.Plant.x),last.y,
                                    Curve(w.Plant.z,x.Plant.z,y.Plant.z,z.Plant.z));
                f.Offset=inverse*(f.Plant-last)/StallCatRig.Scale-Neutral(i);
                f.Offset.x+=Curve(w.Spread,x.Spread,y.Spread,z.Spread);
                f.Offset.y=Curve(w.Offset.y,x.Offset.y,y.Offset.y,z.Offset.y);
                if (x.Duration==0 && y.Duration>0 && y.Offset.y>0)
                {
                    // The step began within this tick. Early in a swing the
                    // height grows as its square.
                    f.Start=y.Start; f.StartAngle=y.StartAngle;
                    f.End=y.End; f.Duration=y.Duration; f.Lift=y.Lift;
                    f.Swing=y.Swing*Mathf.Sqrt(Mathf.Clamp01(f.Offset.y/y.Offset.y));
                }
                f.Twist=Curve(w.Twist,x.Twist,y.Twist,z.Twist);
                f.Toe=Curve(w.Toe,x.Toe,y.Toe,z.Toe);
            }
        }
        internal float Yaw => yaw;
        internal Vector3 Position => last;
        internal Vector3 Travel => Quaternion.Euler(0,-yaw,0)*velocity;
        internal void Reset() => ready=false;
        static Vector3 Neutral(int i) => new Vector3(i%2==0?-.056f:.056f,0,i<2?.104f:-.093f);
        internal Vector3 Offset(int i,out float twist,out float toe)
        {
            Foot f=feet[i];
            twist=f.Twist; toe=f.Toe;
            return f.Offset;
        }
        internal void Apply(ref Pose p,float dt,StallCatRoam path=null,double clock=0)
        {
            const float scale=StallCatRig.Scale;
            // Bound corrections in client-planned rooms too. In particular a
            // ball rolling toward the cat can reverse the intended stride.
            if (ready && (p.At-last).sqrMagnitude<.64f)
            {
                p.At=Vector3.MoveTowards(last,p.At,2.08f*dt);
                p.Yaw=Mathf.MoveTowardsAngle(yaw,p.Yaw,305*Mathf.Min(dt,.04f));
            }
            var rotation=Quaternion.Euler(0,p.Yaw,0);
            if (!ready || Vector3.Distance(last,p.At)>.25f)
            {
                last=p.At; yaw=p.Yaw; velocity=Vector3.zero; spin=pace=phase=0;
                moving=pivoting=false; hindPhase=.185f;
                for(int i=0;i<4;i++) feet[i]=new Foot {Plant=p.At+rotation*Neutral(i)*scale,Angle=yaw};
                ready=true;
            }
            float rate=1/Mathf.Max(.001f,dt);
            float delta=Mathf.DeltaAngle(yaw,p.Yaw);
            float smooth=1-Mathf.Exp(-24*dt);
            spin=Mathf.Lerp(spin,delta*rate,smooth);
            velocity=Vector3.Lerp(velocity,Vector3.ClampMagnitude((p.At-last)*rate,2.2f),smooth);
            last=p.At; yaw=p.Yaw;
            // Phase follows distance. At a walk the hind paw starts just before
            // its forepaw. Gradually bring it level with the opposite forepaw
            // for a two-beat trot, without jumping over a lift on a speed change.
            float speed=velocity.magnitude;
            float drive=Mathf.Max(speed,Mathf.Abs(spin)*.00255f);
            pace=Mathf.Lerp(pace,Mathf.Clamp01(drive/.54f),smooth);
            float run=Ease((speed-.63f)/.77f);
            // Pivot with short diagonal steps. A long stride lets the
            // trailing foot rotate into the path of the one stepping across.
            float cadence=Mathf.Max(speed/Mathf.Lerp(.316f,.36f,run),Mathf.Abs(spin)/72);
            // A relaxed walk alternates longer, reaching steps with shorter
            // ones. Vary the interval and predicted print together, fading
            // the variation through pivots, sprints and stops.
            float stroll=(1-run)*Ease((speed-.22f)/.26f)*(1-Ease(Mathf.Abs(spin)/60));
            float rhythm=.056f*Mathf.Sin(phase*1.73f+.7f)+.029f*Mathf.Sin(phase*3.52f);
            float frequency=Mathf.Clamp(cadence*(1+stroll*rhythm),1.24f,4.9f);
            float advance=dt*frequency*Ease(drive/.086f);
            bool pivot=Mathf.Abs(spin)*.00255f>speed;
            // Leave a pivot on the free diagonal. Waiting for the next beat
            // can otherwise exhaust the reach of all four legs together.
            bool depart=moving && pivoting && !pivot && speed>.075f;
            if (depart)
                foreach (var foot in feet)
                    if ((1-foot.Swing)*foot.Duration>.035f) depart=false;
            bool starting=drive>.035f && (!moving || pivot && !pivoting && speed<.18f || depart);
            moving=drive>.035f;
            pivoting=pivot;
            if (depart)
            {
                phase=(Mathf.Floor(phase*2)+1)*.5f+.095f;
                hindPhase=phase+.5f;
            }
            else if (starting || drive<.005f && p.Rest>.85f)
            {
                phase=!starting ? 0 : !pivot ? .94f : spin>0 ? .56f : .06f;
                hindPhase=phase+(pivot?.5f:.185f);
            }
            float previous=starting && (pivot || depart) ? Mathf.Floor(phase*2)*.5f-.001f : phase;
            float previousHind=starting ? Mathf.Floor(hindPhase*2)*.5f-.001f : hindPhase;
            phase+=advance;
            float diagonal=pivot?1:Mathf.Max(run,Ease((Mathf.Abs(spin)-55)/135));
            hindPhase=Mathf.MoveTowards(hindPhase+advance,phase+Mathf.Lerp(.185f,.5f,diagonal),advance*.225f);
            p.Stride=phase;
            p.Walk=pace;
            p.Turn=Mathf.Clamp(spin/285,-1,1);
            p.Gait=this;
            p.Run=run;
            float period=Mathf.Lerp(.427f,.565f,run)/frequency;
            Quaternion inverse=Quaternion.Inverse(rotation);
            for(int i=0;i<4;i++)
            {
                ref Foot f=ref feet[i];
                bool front=i<2;
                Vector3 neutral=Neutral(i);
                Vector3 home=p.At+rotation*neutral*scale;
                float beat=(i%2)*.5f;
                float now=(front?phase:hindPhase)-beat;
                float prior=(front?previous:previousHind)-beat;
                bool lift=moving && Mathf.Floor(now)>Mathf.Floor(prior);
                Vector3 motion=velocity+Vector3.Cross(Vector3.up,home-p.At)*(spin*Mathf.Deg2Rad);
                Vector3 lag=home-f.Plant;
                // Ease the last few millimetres into a repeatable resting
                // stance before another guest can join the next walk, and
                // before the leap home.
                float tolerance=p.Rest>0 || p.Arriving?.0005f:.008f;
                bool settle=!moving && lag.sqrMagnitude>tolerance*tolerance && feet[i^1].Duration==0;
                // A paw in front of the body has just landed. Only a trailing
                // paw can need a recovery step when the path changes suddenly.
                float limit=Mathf.Lerp(front?.109f:.123f,front?.112f:.136f,run);
                bool trailing=lag.sqrMagnitude>limit*limit && Vector3.Dot(lag,motion)>0;
                float elapsed=dt;
                if (f.Duration==0 && (settle || lift || trailing))
                {
                    f.Start=f.Plant;
                    f.StartAngle=p.Yaw+Mathf.Clamp(Mathf.DeltaAngle(p.Yaw,f.Angle),-36,36);
                    f.Duration=settle?.15f:period;
                    f.Swing=0;
                    f.Lift=settle ? Mathf.Lerp(.16f,1,lag.magnitude/.058f) : 1;
                    // Preserve the fraction of the tick after toe-off. Compress
                    // the first hind step when leaving a square standing pose.
                    if (lift)
                    {
                        if (starting) f.Duration*=pivot ? .86f : depart ? .64f : .57f;
                        else elapsed*=Mathf.Clamp01((now-Mathf.Floor(now))/(now-prior));
                    }
                }
                float arc=0;
                if (f.Duration>0)
                {
                    // Finish an early recovery a little later to meet the
                    // next diagonal pair. Do not rush the following plant.
                    float remaining=Mathf.Ceil(now)-now;
                    if (trailing && !lift && f.Swing==0 && remaining<.25f)
                        f.Duration+=remaining/frequency;
                    f.Duration=Mathf.Min(f.Duration,period*1.32f);
                    bool first=f.Swing==0;
                    float until=(1-f.Swing)*f.Duration-elapsed;
                    f.Swing=Mathf.Min(1,f.Swing+Mathf.Min(.68f,elapsed/f.Duration));
                    Vector3 landing=moving ? Landing(neutral,until) : home;
                    // Where the shoulder or hip will be at touchdown. A leg
                    // can only reach so far from there, whatever the plan
                    // that aimed this step has turned into since.
                    Vector3 socket=home;
                    if (path!=null)
                    {
                        var contact=path.Evaluate(clock+Mathf.Max(until,0));
                        socket=contact.At+Quaternion.Euler(0,contact.Yaw,0)*neutral*scale;
                    }
                    else if (moving) socket+=motion*Mathf.Max(until,0);
                    float stretch=(front ? .1f : .09f)+.012f*run;
                    landing=Vector3.MoveTowards(socket,landing,stretch);
                    if (first)
                    {
                        f.End=landing;
                        f.LandingSpeed=Vector3.zero;
                    }
                    else
                    {
                        // A new plan can arrive half way through a step. Bend
                        // the swing over time, then commit before touching down.
                        var aim=Vector3.SmoothDamp(f.End,landing,ref f.LandingSpeed,.042f,1.9f,dt);
                        f.End=Vector3.Lerp(f.End,aim,Ease((1-f.Swing)/.39f));
                    }
                    // A stride aimed at a fast path can become unreachable
                    // when the next plan slows. Shorten it before touchdown.
                    var withinReach=Vector3.MoveTowards(socket,f.End,stretch+.02f);
                    f.End=Vector3.Lerp(f.End,withinReach,Ease((.97f-f.Swing)/.25f));
                    float u=f.Swing;
                    arc=4*u*(1-u);
                    arc*=arc;
                    arc*=f.Lift;
                    f.Plant=Vector3.Lerp(f.Start,f.End,Ease(u));
                    float heading=p.Yaw+Mathf.Clamp(spin*(until+.05f),-32,32);
                    // Turn the paw while it is clear of the snow. Preserve
                    // the planted heading through the first fraction of lift.
                    f.Angle=Mathf.MoveTowardsAngle(f.Angle,Mathf.LerpAngle(f.StartAngle,heading,Ease(u)),dt*855);
                    if (f.Swing>=1) {f.Duration=0; p.Falls|=1<<i;}
                }
                f.Twist=Mathf.Clamp(Mathf.DeltaAngle(p.Yaw,f.Angle),-36,36);
                f.Offset=inverse*(f.Plant-home)/scale;
                float height=arc*Mathf.Lerp(.51f,1,pace);
                var swing=StallCatFootwork.Swing(i,f.Swing,height,run,out f.Toe);
                // A pivot clears the ground with short steps. Let the
                // toes turn with the pad without a full running curl.
                f.Toe*=1-.66f*Ease((Mathf.Abs(spin)-45)/170);
                f.Spread=swing.x;
                f.Offset+=swing;
            }
            // A hind paw approaches the forepaw's old print. During a change
            // of pace, shorten the airborne stride so the pads clear one
            // another. Once a pad takes weight its print stays in stall space.
            float span=.093f+.011f*run;
            Separate(0,2,Vector3.forward,span,rotation,p.Falls);
            Separate(1,3,Vector3.forward,span,rotation,p.Falls);
            Separate(1,0,Vector3.right,.076f,rotation,p.Falls);
            Separate(3,2,Vector3.right,.076f,rotation,p.Falls);

            // Plant under the predicted midpoint of the next stance. Look
            // through the end of a pivot and the braking ramp using only the
            // current plan, limiting reach when the target suddenly changes.
            Vector3 Landing(Vector3 neutral,float until)
            {
                float ahead=Mathf.Max(0,until+.5f*(1/frequency-period));
                Vector3 centre=last+velocity*ahead;
                float heading=yaw+Mathf.Clamp(spin*ahead,-58,58);
                if (path!=null)
                {
                    var sample=path.Evaluate(clock+ahead);
                    float reach=Mathf.Min(.1f+Mathf.Max(0,until)*1.95f,ahead*(speed+.6f));
                    centre=Vector3.MoveTowards(last,sample.At,reach);
                    heading=Mathf.MoveTowardsAngle(yaw,sample.Yaw,Mathf.Min(60,305*ahead));
                }
                // The shoulders reach forward at speed while the rear paws
                // push off farther back and track outside the front ones.
                bool front=neutral.z>0;
                var track=neutral*scale;
                float length=Mathf.Min(speed/.55f,1)*(.013f+.009f*run);
                track.z+=(front?1.1f:-.9f)*length;
                track.x+=(front?-.009f:.007f)*Mathf.Sign(neutral.x)*run;
                return centre+Quaternion.Euler(0,heading,0)*track;
            }
        }

        void Separate(int i,int j,Vector3 axis,float span,Quaternion rotation,int falls)
        {
            ref Foot firstFoot=ref feet[i];
            ref Foot secondFoot=ref feet[j];
            float a=(falls & (1<<i))!=0 ? .001f : firstFoot.Offset.y;
            float b=(falls & (1<<j))!=0 ? .001f : secondFoot.Offset.y;
            if (a+b<=0) return;
            var direction=rotation*axis;
            float overlap=span-Vector3.Dot(firstFoot.Plant-secondFoot.Plant,direction);
            if (overlap<=0) return;
            // Ease in before the edges of the pads meet. Split the adjustment
            // in proportion to each paw's lift above the surface.
            float shift=overlap*overlap/(overlap+.015f);
            float first=shift*a/(a+b);
            Adjust(ref firstFoot,first);
            Adjust(ref secondFoot,first-shift);
            void Adjust(ref Foot foot,float amount)
            {
                var move=direction*amount;
                foot.Plant+=move;
                // Commit the corrected print on the way down, so a neighbour
                // lifting at the same time cannot pull a loaded paw back.
                foot.End+=move*Ease((foot.Swing-.42f)/.32f);
                foot.Offset+=axis*(amount/StallCatRig.Scale);
            }
        }
    }
}
