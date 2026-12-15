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
        internal bool Outside => Mode!=Intent.None;
        readonly StallCatGait gait = new StallCatGait();
        JObject source;
        Vector3 from, to, correction;
        double start;
        float pivot, duration, yaw, heading, side, yawError;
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
            Mode=Intent.None;
            Actor=0;
            Prop=-1;
        }

        // Preserve the last outdoor footholds. Turn straight towards the
        // jump instead of greeting the snow and immediately reversing.
        internal Pose Indoor(StallCatRoute route,double phase,float dt,bool sharedReturn=false)
        {
            var p=route.Sample(phase);
            if (!atCounter)
            {
                // A client arriving after the Home path has no approach yaw.
                // The room resumes Greet facing the jump, skipping its greeting.
                if (sharedReturn && p.Act==Activity.Greet && !p.OnCounter && !p.Jumping)
                {
                    p.Yaw=p.ExitYaw;
                    p.Rest=p.Turn=0;
                    p.Steps=default;
                }
                return p;
            }
            if (p.Jumping || p.OnCounter || p.Act!=Activity.Greet)
            {
                atCounter=false;
                gait.Reset();
                return p;
            }
            float turn=Mathf.DeltaAngle(arrivalYaw,p.ExitYaw);
            arrivalTime+=dt;
            p.Yaw=arrivalYaw+turn*Ease(arrivalTime/(.22f+Mathf.Abs(turn)/225));
            p.Rest=0;
            gait.Apply(ref p,dt,true);
            return p;
        }

        void Read(JObject plan)
        {
            Vector3 At(string key) => new Vector3((float)plan[key][0],.016f,(float)plan[key][1]);
            float rate=NativeCabaretClient.TickHz;
            start=(double)plan["start"]/rate;
            pivot=(float)plan["turn"]/rate;
            duration=(float)plan["span"]/rate;
            yaw=(float)plan["yaw"];
            heading=(float)plan["heading"];
            side=(float)plan["side"];
            rolling=(bool)plan["rolling"];
            from=At("from"); to=At("to");
            Actor=(int)plan["actor"]; Prop=(int)plan["prop"];
            Mode=System.Enum.Parse<Intent>((string)plan["mode"]);
        }

        // Integrate the ease-in and brake ramps used by CatPath.sample. Preserve
        // momentum when a moving guest or a rolling ball shifts the destination.
        Pose Evaluate(double clock)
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
            float angle=Mathf.Lerp(yaw,heading,Ease(age/steer));
            float elapsed=Mathf.Max(0,age-pivot);
            float remaining=Mathf.Max(0,duration-elapsed);
            return new Pose {
                At=Vector3.Lerp(from,to,distance/area), Yaw=angle, Mode=Mode, Side=side,
                Elapsed=elapsed, Remaining=remaining, Progress=u,
                Rest=CanPlay ? Ease(elapsed/.55f)*Ease(remaining/.47f) : 0,
                Act=Mode==Intent.Sniff ? Activity.Sniff : Mode==Intent.Rest ? Activity.Greet : Activity.Look
            };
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
                frame.Feet.Apply(ref frame.Pose,(float)(1/hz),true);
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
            AdvanceFeet(tick+1);
            var a=steps[tick%History];
            var b=steps[(tick+1)%History];
            float u=(float)(now-tick);
            gait.Interpolate(a.Feet,b.Feet,u);
            p.Gait=gait;
            p.Stride=Mathf.Lerp(a.Pose.Stride,b.Pose.Stride,u);
            p.Walk=Mathf.Lerp(a.Pose.Walk,b.Pose.Walk,u);
            p.Run=Mathf.Lerp(a.Pose.Run,b.Pose.Run,u);
            p.Turn=Mathf.Lerp(a.Pose.Turn,b.Pose.Turn,u);
            if (lastPresented>=0 && tick-lastPresented<History-1)
                for(long n=lastPresented+1;n<=tick;n++)
                    if (steps[n%History] is StepFrame s && s.Tick==n) p.Falls|=s.Pose.Falls;
            if (tick>lastPresented || lastPresented-tick>=History) lastPresented=tick;
        }

        internal bool Prepare(JObject plan)
        {
            if (plan==source) return false;
            source=plan;
            long first=(long)plan["start"];
            bool changed=!loaded || first!=firstTick;
            if (loaded && changed)
            {
                long prior=first-1;
                if (prior>through) AdvanceFeet(prior);
                else through=prior>=0 && steps[prior%History]?.Tick==prior ? prior : -1;
            }
            firstTick=first;
            Read(plan);
            loaded=true;
            return changed;
        }

        internal Pose Sample(JObject plan, double clock, float dt, Pose previous, bool ready)
        {
            atCounter=false;
            if (Prepare(plan))
            {
                if (ready)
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
            SharedFeet(ref pose,clock);
            return pose;
        }
    }

    // Outdoor steps can change direction between two footfalls. Each paw keeps
    // its own stall-space contact until lift-off, then lands ahead of the body.
    internal sealed class StallCatGait
    {
        struct Foot
        {
            internal Vector3 Plant, Start, End, Offset;
            internal float Swing, Duration, Twist, Toe, Angle;
        }
        readonly Foot[] feet=new Foot[4];
        Vector3 last, velocity;
        float yaw, spin, phase, pace;
        bool ready;
        internal void CopyFrom(StallCatGait other)
        {
            last=other.last; yaw=other.yaw; spin=other.spin; phase=other.phase;
            pace=other.pace; ready=other.ready; velocity=other.velocity;
            System.Array.Copy(other.feet,feet,feet.Length);
        }

        internal void Interpolate(StallCatGait a,StallCatGait b,float u)
        {
            CopyFrom(a);
            last=Vector3.Lerp(a.last,b.last,u);
            yaw=Mathf.LerpAngle(a.yaw,b.yaw,u);
            for (int i=0;i<feet.Length;i++)
            {
                ref Foot f=ref feet[i];
                f.Offset=Vector3.Lerp(f.Offset,b.feet[i].Offset,u);
                f.Twist=Mathf.Lerp(f.Twist,b.feet[i].Twist,u);
                f.Toe=Mathf.Lerp(f.Toe,b.feet[i].Toe,u);
            }
        }
        internal float Yaw => yaw;
        internal void Reset() => ready=false;
        static Vector3 Neutral(int i) => new Vector3(i%2==0?-.056f:.056f,0,i<2?.104f:-.093f);
        internal Vector3 Offset(int i,out float twist,out float toe)
        {
            Foot f=feet[i];
            twist=f.Twist; toe=f.Toe;
            return f.Offset;
        }
        internal void Apply(ref Pose p,float dt,bool local=false)
        {
            const float scale=StallCatRig.Scale;
            // Bound corrections in client-planned rooms too. In particular a
            // ball rolling toward the cat can reverse the intended stride.
            if (local && ready && (p.At-last).sqrMagnitude<.64f)
            {
                p.At=Vector3.MoveTowards(last,p.At,2.08f*dt);
                p.Yaw=Mathf.MoveTowardsAngle(yaw,p.Yaw,305*Mathf.Min(dt,.04f));
            }
            var rotation=Quaternion.Euler(0,p.Yaw,0);
            if (!ready || Vector3.Distance(last,p.At)>.25f)
            {
                last=p.At; yaw=p.Yaw; velocity=Vector3.zero; spin=pace=phase=0;
                for(int i=0;i<4;i++) feet[i]=new Foot {Plant=p.At+rotation*Neutral(i)*scale,Angle=yaw};
                ready=true;
            }
            float rate=1/Mathf.Max(.001f,dt);
            float delta=Mathf.DeltaAngle(yaw,p.Yaw);
            float smooth=1-Mathf.Exp(-24*dt);
            spin=Mathf.Lerp(spin,delta*rate,smooth);
            velocity=Vector3.Lerp(velocity,Vector3.ClampMagnitude((p.At-last)*rate,2.2f),smooth);
            last=p.At; yaw=p.Yaw;
            float speed=velocity.magnitude;
            float drive=Mathf.Max(speed,Mathf.Abs(spin)*.00235f);
            pace=Mathf.Lerp(pace,Mathf.Clamp01(drive/.54f),smooth);
            float run=Ease((speed-.72f)/.92f);
            float frequency=Mathf.Clamp(drive/Mathf.Lerp(.29f,.438f,run),1.48f,4.6f);
            // Begin the next walk together, even if one player joined
            // midway through the previous approach.
            if (drive<.005f && p.Rest>.85f) phase=0;
            float previous=phase;
            phase+=dt*frequency*Ease(drive/.095f);
            p.Stride=phase;
            p.Walk=pace;
            p.Turn=Mathf.Clamp(spin/285,-1,1);
            p.Gait=this;
            p.Run=run;
            for(int i=0;i<4;i++)
            {
                ref Foot f=ref feet[i];
                Vector3 neutral=Neutral(i);
                Vector3 home=p.At+rotation*neutral*scale;
                float beat=(i%2)*.5f+(i<2?Mathf.Lerp(.12f,.0f,run):Mathf.Lerp(-.06f,-.49f,run));
                bool lift=Mathf.Floor(phase-beat)>Mathf.Floor(previous-beat);
                float reach=Vector3.Distance(f.Plant,home);
                bool settle=drive<.075f && reach>.009f && feet[i^1].Duration==0;
                // Lift before exhausting reach. Include the velocity of the
                // shoulder about the turning axis, even during a standing pivot.
                Vector3 motion=velocity+Vector3.Cross(Vector3.up,home-p.At)*(spin*Mathf.Deg2Rad);
                float projected=(f.Plant-home-motion*Mathf.Min(.045f,dt+.016f)).magnitude;
                bool trailing=projected>.111f && projected>reach;
                if (f.Duration==0 && (settle || lift || trailing || reach>.119f))
                {
                    f.Start=f.Plant;
                    f.Duration=settle?.169f:.46f/frequency;
                    f.Swing=0;
                }
                float arc=0;
                if (f.Duration>0)
                {
                    // Accelerating into a chase can shorten a swing already in
                    // progress. Aim for touchdown PLUS half of the next stance.
                    f.Duration=Mathf.Min(f.Duration,.46f/frequency);
                    float until=(1-f.Swing)*f.Duration;
                    float ahead=until+.25f/frequency;
                    var future=Quaternion.Euler(0,p.Yaw+Mathf.Clamp(spin*ahead,-50,50),0);
                    Vector3 predicted=velocity*ahead+(future*neutral-rotation*neutral)*scale;
                    Vector3 landing=home+Vector3.ClampMagnitude(predicted,.106f+until*drive);
                    if (f.Swing==0) f.End=landing;
                    else f.End=Vector3.Lerp(f.End,landing,1-Mathf.Exp(-dt*34));
                    // Never skip the entire lift on a slow frame.
                    f.Swing=Mathf.Min(1,f.Swing+Mathf.Min(.68f,dt/f.Duration));
                    arc=4*f.Swing*(1-f.Swing);
                    arc*=arc;
                    f.Plant=Vector3.Lerp(f.Start,f.End,Ease(f.Swing));
                    f.Angle=Mathf.LerpAngle(f.Angle,p.Yaw,Mathf.Min(1,dt*22));
                    if (f.Swing>=1) {f.Duration=0; p.Falls|=1<<i;}
                }
                f.Twist=Mathf.Clamp(Mathf.DeltaAngle(p.Yaw,f.Angle),-36,36);
                f.Toe=arc*(20-45*f.Swing);
                // Only a lifted paw may change its ground projection. Limit
                // the airborne extension, leaving stance in stall coordinates.
                Vector3 displacement=f.Plant-home;
                if (arc>0) displacement=Vector3.ClampMagnitude(displacement,.125f);
                f.Offset=Quaternion.Inverse(rotation)*displacement/scale;
                f.Offset.y=arc*((i<2?.047f:.038f)+.022f*run)*Mathf.Lerp(.67f,1,pace);
            }
        }
    }
}
