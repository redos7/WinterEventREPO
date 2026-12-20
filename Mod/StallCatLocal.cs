using UnityEngine;
using Pose = StarlightCabaret.StallCatRoute.Pose;

namespace StarlightCabaret
{
    // Standalone visits and rooms without a cat snapshot use the visible
    // visitors and props. They never submit cat actions to an older server.
    internal sealed partial class StallCatRoam
    {
        System.Random random=new System.Random();
        readonly System.Collections.Generic.List<Vector3> walkers=new System.Collections.Generic.List<Vector3>(4);
        internal void BeginWalkers() => walkers.Clear();
        internal void Walker(Vector3 at) => walkers.Add(Ground(at));
        double localHouse=double.NaN, check, home, nextRub, nextChase, ignoreUntil;
        Vector3 toy, toySpeed;
        Vector3? approachCentre;
        Vector3 approachFacing;
        int approachActor;
        int toyIndex=-1;
        float toyTime=-10, toyRadius;
        static Vector3 Ground(Vector3 p) => new Vector3(p.x,.016f,p.z);
        static bool Open(Vector3 p,float pad=0) => Mathf.Abs(p.x)<=3.46f-pad && p.z>=-5.3f+pad && p.z<=3.35f-pad &&
            (p.x<=-2.56f-pad || p.x>=2.76f+pad || p.z>=2.17f+pad || p.z<=(p.x>1.39f-pad?-2.23f:-1.87f)-pad);
        bool Clear(Vector3 a,Vector3 b,float pad=0)
        {
            // Keep the centre line clear of both feet, including on a chase.
            // When someone steps onto the cat allow a step out, never through.
            var path=b-a;
            float radius=.39f+pad;
            foreach (var person in walkers)
            {
                float u=Mathf.Clamp01(Vector3.Dot(person-a,path)/Mathf.Max(.000001f,path.sqrMagnitude));
                if ((a+path*u-person).sqrMagnitude<radius*radius && (pad>0 || u>0 || (b-person).sqrMagnitude<radius*radius))
                    return false;
            }
            int steps=Mathf.CeilToInt(Vector3.Distance(a,b)/.04f);
            if (pad>0) pad+=.02f; // Cover the gap between samples on a curve.
            for (int i=1;i<=steps;i++) if (!Open(Vector3.Lerp(a,b,i/(float)steps),pad)) return false;
            return Open(b,pad);
        }

        bool ClearArc(Vector3 a,Vector3 b,float slope)
        {
            // As in cat_bend, pad each sub-chord by its maximum deviation.
            float pad=Mathf.Abs(slope)*Vector3.Distance(a,b)/256;
            if (!Open(a,pad+.02f)) return false;
            var previous=a;
            for (int i=1;i<=8;i++)
            {
                var next=Arc(a,b,slope,i/8f);
                if (!Clear(previous,next,pad)) return false;
                previous=next;
            }
            return true;
        }

        float Bend(Intent kind,Vector3 a,Vector3 b,float angle,bool moving)
        {
            float length=Vector3.Distance(a,b);
            if (length<.85f || kind!=Intent.Explore && kind!=Intent.Follow && kind!=Intent.Home) return 0;
            bool wander=kind==Intent.Explore && !moving;
            float limit=Mathf.Min(kind==Intent.Explore?.8f:.5f,2.16f/length);
            float slope=-Mathf.Sign(angle)*Mathf.Min(limit,Mathf.Tan(Mathf.Min(Mathf.Abs(angle),39)*Mathf.Deg2Rad));
            if (Mathf.Abs(slope)<.04f) return 0;
            if (ClearArc(a,b,slope)) return slope;
            if (Mathf.Abs(slope)*.45f>=.04f && ClearArc(a,b,.45f*slope)) return .45f*slope;
            return wander && ClearArc(a,b,-slope) ? -slope : 0;
        }

        internal void Rolling(int index, Vector3 point, Vector3 speed)
        {
            if (!Open(point) || point.y<0 || point.y>.41f || speed.sqrMagnitude>42) return;
            // Falling vertically or being packed is not a rolling target.
            speed.y=0;
            if (speed.sqrMagnitude<.048f && (index!=toyIndex || !Hunting)) return;
            toyRadius=Mathf.Clamp(point.y-.015f,.08f,.29f);
            toy=Ground(point); toySpeed=new Vector3(speed.x,0,speed.z); toyIndex=index; toyTime=Time.time;
        }

        // A visitor can stand on the line back to the counter. Try the
        // shortest open way around them before taking a corner of the hut.
        Vector3 Waypoint(Vector3 at, Vector3 goal, bool aroundShop=true)
        {
            if (Clear(at,goal)) return goal;
            Vector3 best=at;
            float cost=float.PositiveInfinity;
            void Try(Vector3 via)
            {
                float length=Vector3.Distance(at,via)+Vector3.Distance(via,goal);
                if (length>=cost || !Clear(at,via) || !Clear(via,goal)) return;
                best=via; cost=length;
            }
            foreach (var person in walkers)
            {
                if ((person-at).sqrMagnitude>12) continue;
                for (int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI*.25f;
                    Try(person+.66f*new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)));
                }
            }
            if (best!=at || !aroundShop) return best;
            // When behind the hut, first clear its rear corner.
            float x=at.x>0?3.04f:-2.9f;
            var corner=new Vector3(x,.016f,at.z>2.17f && Mathf.Abs(at.x)<2.8f ? 2.52f : -2.58f);
            return Clear(at,corner) && (at-corner).sqrMagnitude>.01f ? corner : at;
        }

        void Go(Intent kind, Pose p, Vector3 dest, double now, float pace=0, float hold=2, float flank=0)
        {
            Vector3 d=dest-p.At;
            float angle=d.sqrMagnitude<.0001f?0:Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
            // Evaluate returns an unanimated pose. Carry velocity from the
            // outgoing segment instead of restarting a walk on every retarget.
            double oldAge=now-start-pivot;
            bool moving=pace>0 && Outside && (to-from).sqrMagnitude>.01f && oldAge>.12 && oldAge<duration-.06f;
            bend=Bend(kind,p.At,dest,angle,moving);
            entrySlope=Mathf.Atan(bend)*Mathf.Rad2Deg;
            if (bend!=0) angle=Mathf.DeltaAngle(0,angle+entrySlope);
            rolling=moving && Mathf.Abs(angle)<38;
            pivot=rolling || Mathf.Abs(angle)<4?0:.09f+Mathf.Abs(angle)/300;
            start=now; from=p.At; to=dest; yaw=p.Yaw; heading=yaw+angle; side=flank; lead=0;
            float length=d.magnitude*(rolling && kind==Intent.Explore ? Mathf.Sqrt(1+bend*bend) : 1+bend*bend/6);
            duration=pace>0?Mathf.Max(.36f,length/pace+(rolling?.13f:.26f)):hold;
            scent=0;
            if (kind==Intent.Explore && !rolling && duration>=2.25f && random.Next(2)==0)
            {
                scent=.32f+.36f*(float)random.NextDouble();
                duration+=.56f;
            }
            Prop=kind==Intent.Chase || kind==Intent.Pounce?toyIndex:-1;
            Mode=kind;
            check=now+(kind==Intent.Follow || kind==Intent.Chase?.34:.12);
        }

        internal void Stay(double now,bool playing)
        {
            if (Outside && Mode!=Intent.Home) home=System.Math.Max(home,now+(playing ? 9 : 5));
        }

        void Choose(double now,Pose p,Vector3? visitor, Vector3 facing, Vector3 velocity,int visitorId)
        {
            check=now+.1;
            var anchor=approachCentre;
            approachCentre=null;
            bool done=now>=start+pivot+duration;
            if (Mode==Intent.Pounce && !done) return;
            if (Mode!=Intent.Home && now<home && visitor.HasValue)
            {
                var toward=p.At-Ground(visitor.Value);
                var dir=Vector3.ProjectOnPlane(velocity,Vector3.up).normalized;
                var side=Vector3.Cross(Vector3.up,dir);
                float offset=Vector3.Dot(toward,side);
                if (toward.sqrMagnitude<6.25f && Vector3.Dot(toward,velocity)>2.45f*toward.magnitude && Mathf.Abs(offset)<.74f)
                {
                    for (int i=0;i<2;i++)
                    {
                        var goal=p.At+dir*.33f+side*((i==0?.97f:-.97f)*Mathf.Sign(offset));
                        if (!Clear(p.At,goal)) continue;
                        Go(Intent.Explore,p,goal,now,1.62f);
                        check=now+pivot+duration;
                        nextRub=now+4;
                        return;
                    }
                }
            }
            if (Mode==Intent.Rub && !done && (!visitor.HasValue || velocity.sqrMagnitude>.12f ||
                Vector3.Distance(p.At,Ground(visitor.Value))>.60f))
            {
                Go(Intent.Rest,p,p.At,now,hold:.34f);
                ignoreUntil=0;
                return;
            }
            // Finish an accepted return trip even if another guest moves
            // nearby. Recheck a blocked segment before taking the next step.
            var gate=new Vector3(-.04f,.016f,-2.28f);
            bool coasting=p.Remaining>=.26f && p.Remaining<=.38f;
            if (Mode==Intent.Home && !done && Clear(p.At,to))
            {
                if (coasting && to!=gate && Vector3.Distance(p.At,gate)>.85f && Clear(p.At,gate))
                {
                    float angle=Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(gate.x-p.At.x,gate.z-p.At.z)*Mathf.Rad2Deg);
                    float slope=Bend(Intent.Home,p.At,gate,angle,true);
                    if (Mathf.Abs(angle+Mathf.Atan(slope)*Mathf.Rad2Deg)<16) Go(Intent.Home,p,gate,now,.84f);
                }
                return;
            }
            if (Mode!=Intent.Home && now>=nextChase && Time.time-toyTime<.35f && Vector3.Distance(p.At,toy)<4.45f)
            {
                float rangeToBall=Vector3.Distance(p.At,toy);
                float stop=toyRadius+.277f;
                var away=(p.At-toy).normalized;
                float closing=Mathf.Clamp(Vector3.Dot(toySpeed,away),0,1.5f);
                float cushion=Mathf.Min(.38f,closing*.48f);
                var retreat=toy+away*(stop+cushion);
                if (rangeToBall<stop+cushion-.018f && Clear(p.At,retreat))
                {
                    if (done || Mode!=Intent.Chase || Vector3.Distance(to,retreat)>.035f)
                    {
                        Go(Intent.Chase,p,retreat,now,Mathf.Min(closing+.55f,1.7f));
                        pivot=0;
                        heading=yaw+Mathf.DeltaAngle(yaw,Mathf.Atan2(-away.x,-away.z)*Mathf.Rad2Deg);
                    }
                    return;
                }
                if (rangeToBall<stop+.047f && rangeToBall>stop-.018f && toySpeed.magnitude<.1f)
                {
                    Go(Intent.Pounce,p,p.At,now,hold:1.35f);
                    heading=yaw+Mathf.DeltaAngle(yaw,Quaternion.LookRotation(toy-p.At+Vector3.forward*.001f).eulerAngles.y);
                    pivot=Mathf.Abs(heading-yaw)/360;
                    nextChase=now+3.7;
                    return;
                }
                Vector3 projected=toy+.48f*toySpeed;
                var aim=projected+stop*(p.At-projected).normalized;
                if (!Clear(p.At,aim)) aim=Waypoint(p.At,aim,false);
                if ((aim-p.At).sqrMagnitude>.001f && Clear(p.At,aim))
                {
                    if (done || Mode!=Intent.Chase || Vector3.Distance(aim,to)>.095f)
                        Go(Intent.Chase,p,aim,now,1.83f);
                    return;
                }
            }
            bool walking=velocity.sqrMagnitude>.12f;
            if (walking) ignoreUntil=0;
            if (Mode!=Intent.Home && visitor.HasValue && now>=ignoreUntil && now<home)
            {
                var g=Ground(visitor.Value);
                float range=Vector3.Distance(g,p.At);
                if (!walking && !done && Mode==Intent.Rub) return;
                if (!walking && now>=nextRub)
                {
                    // A player looking down can rotate the view every frame.
                    // Do not switch boots until they move away from this spot.
                    if (Mode==Intent.Follow && approachActor==visitorId && anchor.HasValue &&
                        (g-anchor.Value).sqrMagnitude<.06f*.06f)
                    {
                        g=anchor.Value;
                        facing=approachFacing;
                    }
                    var ahead=Vector3.ProjectOnPlane(facing,Vector3.up).normalized;
                    if (ahead.sqrMagnitude<.5f) ahead=Vector3.forward;
                    var right=Vector3.Cross(Vector3.up,ahead);
                    float sign=Mathf.Sign(Vector3.Dot(p.At-g,right));
                    var leg=g+right*sign*.403f;
                    float dir=-Mathf.Sign(Vector3.Dot(p.At-g,ahead));
                    var a=leg-.264f*dir*ahead;
                    var b=leg+.264f*dir*ahead;
                    if (Clear(p.At,a) && Clear(a,b))
                    {
                        if (Vector3.Distance(p.At,a)<.018f)
                        {
                            Go(Intent.Rub,p,b,now,.295f,flank:-dir*sign);
                            nextRub=now+9+9*random.NextDouble();
                        }
                        else
                        {
                            approachCentre=g;
                            approachFacing=ahead;
                            approachActor=visitorId;
                            if (done || Mode!=Intent.Follow || Vector3.Distance(a,to)>.18f)
                                Go(Intent.Follow,p,a,now,range<1.4f?.69f:1.32f);
                        }
                        return;
                    }
                }
                if (Mode==Intent.Rub && done) ignoreUntil=now+7;
                var behind=walking ? -Vector3.ProjectOnPlane(velocity,Vector3.up).normalized : (p.At-g).normalized;
                var target=g+behind*(walking?.68f:.52f);
                if (walking) target+=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(p.At-g,behind)*.4f,.45f);
                // Complete the braking ramp instead of cutting off the
                // final stride as soon as the visitor is within reach.
                if (!walking && Mode==Intent.Follow && !done && range<=.69f && Clear(p.At,to)) return;
                if (range>.69f && Clear(p.At,target))
                {
                    if (done || Mode!=Intent.Follow || Vector3.Distance(target,to)>.2f)
                        Go(Intent.Follow,p,target,now,walking?1.46f:.78f);
                    return;
                }
            }
            // Flow through an open patch of snow before the braking ramp.
            // Match the tangent and pace, and only extend a stroll once.
            if (Mode==Intent.Explore && !rolling && scent==0 && coasting && now+4<home)
            {
                float speed=Vector3.Distance(p.At,Evaluate(now-.02).At)*50;
                float turn=(random.Next(2)==0?-1:1)*(18+16*(float)random.NextDouble());
                float distance=1.15f+1.1f*(float)random.NextDouble();
                for (int i=0;i<2;i++,turn=-turn)
                {
                    var goal=p.At+Quaternion.Euler(0,p.Yaw+turn,0)*Vector3.forward*distance;
                    if (!Clear(p.At,goal) || !ClearArc(p.At,goal,-Mathf.Tan(turn*Mathf.Deg2Rad))) continue;
                    Go(Intent.Explore,p,goal,now,speed);
                    return;
                }
            }
            if (!done && Mode!=Intent.Home && Mode!=Intent.Follow && Mode!=Intent.Chase && Mode!=Intent.Rub) return;
            if (now>=home)
            {
                if (Vector3.Distance(p.At,gate)<.03f) { Reset(true); localHouse=now-18.3; return; }
                var next=Waypoint(p.At,gate);
                if (next==p.At) Go(Intent.Home,p,p.At,now,hold:.5f);
                else Go(Intent.Home,p,next,now,.84f);
                return;
            }
            if (Mode==Intent.Rest || Mode==Intent.Sniff)
            {
                for (int i=0;i<24;i++)
                {
                    var aim=new Vector3((float)random.NextDouble()*6.8f-3.4f,.016f,(float)random.NextDouble()*8.5f-5.2f);
                    if (Vector3.Distance(p.At,aim)>.8f && Clear(p.At,aim))
                    {
                        // Let a self-initiated walk start before reconsidering
                        // the same idle visitor. Motion or a ball can interrupt.
                        if (!walking && visitor.HasValue) ignoreUntil=System.Math.Max(ignoreUntil,now+1.4);
                        Go(Intent.Explore,p,aim,now,.55f+.28f*(float)random.NextDouble());
                        return;
                    }
                }
            }
            if (Mode==Intent.Explore && random.Next(4)==0)
                Go(Intent.Rest,p,p.At,now,hold:.95f+(float)random.NextDouble()*.6f);
            else Go(random.Next(2)==0?Intent.Rest:Intent.Sniff,p,p.At,now,hold:2.4f+(float)random.NextDouble()*2);
        }

        internal Pose Local(StallCatRoute route,double now,float dt,Vector3? visitor,Vector3 facing,Vector3 velocity,
                            bool network=false,bool paused=false,int visitorId=0)
        {
            // Start legacy rooms on the public clock, even on a late join.
            if (double.IsNaN(localHouse)) localHouse=network ? 0 : now;
            if (!Outside)
            {
                double phase=(now-localHouse)%route.Period;
                // Match the room's wake distance and closing speed. A quiet
                // spectator beyond the blanket can stay through a full nap.
                if (!paused && phase>1.5 && phase<6.5)
                {
                    var bed=Ground(route.Sample(phase).At);
                    var offset=visitor.HasValue ? bed-Ground(visitor.Value) : Vector3.zero;
                    float range=offset.magnitude;
                    bool approach=visitor.HasValue && (range<.85f || range<2.8f && Vector3.Dot(velocity,offset)>1.6f*range);
                    if (approach || Time.time-toyTime<.35f && Vector3.Distance(bed,toy)<4.45f)
                    {
                        localHouse-=8.12-phase;
                        phase=8.12;
                    }
                }
                // Skip the trip behind the till at the same seated pose
                // as the server when a guest waits at the counter.
                if (!paused && phase>=26.50 && phase<26.68 && visitor.HasValue && velocity.sqrMagnitude<.16f)
                {
                    var delta=Ground(visitor.Value)-Ground(route.Sample(phase).At);
                    if (delta.z<0 && delta.sqrMagnitude<1.55f*1.55f)
                    {
                        localHouse-=39.22-phase;
                        phase=39.22;
                    }
                }
                if (phase<11.54 || phase>=12.36) return Indoor(route,phase,dt);
                var step=route.Sample(11.54);
                Go(Intent.Sniff,step,step.At,now);
                Continue(route.Sample(phase));
                if (network) random=new System.Random((int)System.Math.Round(now/5));
                home=now+32+random.NextDouble()*24;
            }
            if (!paused && now>=check) Choose(now,Evaluate(now),visitor,facing,velocity,visitorId);
            if (!Outside) return Indoor(route,now-localHouse,dt);
            Pose pose=Evaluate(now);
            gait.Apply(ref pose,dt,this,now);
            return pose;
        }
    }
}
