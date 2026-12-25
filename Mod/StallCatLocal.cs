using UnityEngine;
using Pose = StarlightCabaret.StallCatRoute.Pose;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // Standalone visits and rooms without a cat snapshot use the visible
    // visitors and props. They never submit cat actions to an older server.
    internal sealed partial class StallCatRoam
    {
        System.Random random=new System.Random();
        readonly System.Collections.Generic.List<Vector3> walkers=new System.Collections.Generic.List<Vector3>(4);
        readonly System.Collections.Generic.List<Vector3> strides=new System.Collections.Generic.List<Vector3>(4);
        internal void BeginWalkers() { walkers.Clear(); strides.Clear(); }
        internal void Walker(Vector3 at,Vector3 speed=default)
        {
            walkers.Add(Ground(at));
            strides.Add(new Vector3(speed.x,0,speed.z));
        }
        double localHouse=double.NaN, check, watch, home, nextRub, nextChase, ignoreUntil;
        Vector3 toy, toySpeed, guestPace;
        Vector3? approachCentre;
        Vector3 approachFacing;
        int approachActor;
        int toyIndex=-1;
        float toyTime=-10, toyRadius;

        // A short version of the room's CatMood, CatMemory and CatStay in
        // stall_cat_mood.rs, for one visitor. Keep the weights in step.
        StallCatRoute.Stay inside;
        float energy=.7f, trust, play=.35f, snow;
        double felt=double.NaN, rang=double.NegativeInfinity;
        bool bed;
        int dash, chain;
        bool joined;
        int? gift; // Whose yarn it is.
        internal int? Friend => act==Activity.Fetch || act==Activity.Dig ? gift : null;
        double fetchAfter, gaze;
        (Vector3 At,double Time)? seen, trace;
        (Activity Act,Vector3 At,Vector3 Toward)? errand;
        readonly System.Collections.Generic.HashSet<int> met=new System.Collections.Generic.HashSet<int>();
        readonly Activity?[] recent=new Activity?[3];
        readonly Vector3[] past=new Vector3[3];
        static readonly Vector3 Apron=new Vector3(-1.93f,.016f,-1.97f), Gate=new Vector3(-.04f,.016f,-2.28f);
        float Pick() => (float)random.NextDouble();

        void Feel(double now,Pose p)
        {
            float dt=double.IsNaN(felt) ? 0 : Mathf.Clamp((float)(now-felt),0,60);
            felt=now;
            float effort=p.Act==Activity.Blanket && !Outside ? .045f : p.Act==Activity.Loaf ? .014f : p.Act==Activity.Doze ? .01f :
                Outside && !CanPlay && Mode!=Intent.Pounce ? -.006f-.024f*Mathf.Clamp01(((to-from).magnitude/duration-.95f)/.65f) :
                Mode==Intent.Pounce ? -.015f : -.004f;
            trust*=Mathf.Exp(-dt/240);
            snow*=Mathf.Exp(-dt/90);
            play=Mathf.Min(1,play+dt*.006f*(.4f+.6f*energy));
            energy=Mathf.Clamp01(energy+dt*effort);
        }

        // A weighted draw. The last habit is out and the two before it are
        // unlikely.
        Activity Draw(params (Activity act,float weight)[] options)
        {
            float left=0;
            for (int i=0;i<options.Length;i++)
            {
                int seen=System.Array.IndexOf(recent,options[i].act);
                if (seen>=0) options[i].weight*=seen==0 ? 0 : .3f;
                left+=options[i].weight;
            }
            left*=Pick();
            var act=options[0].act;
            foreach (var option in options)
            {
                if (option.weight<=0) continue;
                act=option.act;
                left-=option.weight;
                if (left<0) break;
            }
            return act;
        }

        void Did(Activity act) { recent[2]=recent[1]; recent[1]=recent[0]; recent[0]=act; }

        Activity NextHabit(bool company)
        {
            float tired=(1-energy)*(1-energy), alone=company ? 0 : 1, idle=1-.7f*snow;
            float With(float single,float joined) => company ? joined : single;
            var last=recent[0];
            (Activity,float) Led(Activity act,float weight) => (act,weight*Leads(last,act));
            return Draw(Led(Activity.Look,.55f),Led(Activity.Greet,.6f+1.1f*tired+(company ? .7f : 0)),Led(Activity.Wash,.3f+2.2f*snow),
                Led(Activity.Loaf,.06f+1.9f*tired),Led(Activity.Scratch,.34f),Led(Activity.Stretch,.3f),Led(Activity.Shake,.08f+2.2f*snow),
                Led(Activity.Flick,.2f+1.3f*snow),Led(Activity.Swat,.12f+.6f*play),
                Led(Activity.Watch,With(.3f+.25f*energy,.15f)*idle),Led(Activity.Doze,With(1.5f,1.2f)*tired*idle),
                Led(Activity.Sneeze,.05f+.35f*snow),Led(Activity.Groom,With(.28f,.2f)+.7f*snow),
                Led(Activity.Roll,With(.35f*play+.2f*trust,.1f+1.1f*trust)*idle),Led(Activity.Spin,With(.45f,.2f)*play*energy*idle),
                Led(Activity.Rise,With(.22f,.25f+.9f*trust)*idle),Led(Activity.Sniff,.95f*alone),
                Led(Activity.Dig,(.2f+.7f*play)*(.25f+.75f*energy)*alone),Led(Activity.Stalk,1.3f*play*energy*alone));
        }

        // How much likelier one habit makes the next, as in cat_leads.
        static float Leads(Activity? last,Activity next) => (last,next) switch {
            (Activity.Dig,Activity.Sneeze) or (Activity.Loaf or Activity.Doze,Activity.Stretch) => 6,
            (Activity.Roll,Activity.Shake) => 5,
            (Activity.Sniff,Activity.Sneeze) => 4,
            (Activity.Dig or Activity.Stalk,Activity.Shake) or (Activity.Dig,Activity.Flick) => 3,
            (Activity.Scratch,Activity.Shake) or (Activity.Doze,Activity.Loaf) => 2.5f,
            (Activity.Stalk,Activity.Wash) or (Activity.Wash,Activity.Groom) => 2.2f,
            (Activity.Spin,Activity.Wash or Activity.Look) or (Activity.Sneeze,Activity.Wash or Activity.Shake) or (Activity.Watch,Activity.Stalk) => 2,
            (Activity.Sniff,Activity.Dig) or (Activity.Groom,Activity.Wash) => 1.8f,
            (Activity.Watch,Activity.Swat) or (Activity.Swat,Activity.Stalk) => 1.6f,
            (Activity.Stalk or Activity.Loaf or Activity.Doze or Activity.Stretch,Activity.Look) or (Activity.Roll,Activity.Stretch)
                or (Activity.Spin,Activity.Greet) or (Activity.Stretch,Activity.Scratch) => 1.5f,
            _ => 1
        };

        static (Intent mode,float least,float more) Length(Activity act) => act switch {
            Activity.Sniff => (Intent.Sniff,2.1f,3.2f), Activity.Dig => (Intent.Sniff,2,1.5f), Activity.Stalk => (Intent.Pounce,2.5f,.9f),
            Activity.Look => (Intent.Rest,.95f,.6f), Activity.Greet => (Intent.Rest,2.4f,3.2f), Activity.Wash => (Intent.Rest,4.2f,3.4f),
            Activity.Loaf => (Intent.Rest,6,8), Activity.Stretch => (Intent.Rest,2.4f,.5f), Activity.Scratch => (Intent.Rest,2.6f,1.2f),
            Activity.Shake => (Intent.Rest,1.3f,.2f), Activity.Flick => (Intent.Rest,1.4f,.4f),
            Activity.Watch => (Intent.Rest,3.2f,3.2f), Activity.Doze => (Intent.Rest,5,6), Activity.Sneeze => (Intent.Rest,1.5f,.4f),
            Activity.Groom => (Intent.Rest,3.4f,2.6f), Activity.Roll => (Intent.Rest,4.6f,2.4f), Activity.Spin => (Intent.Rest,1.2f,.6f),
            Activity.Rise => (Intent.Rest,2.4f,1.4f), Activity.Offer => (Intent.Rest,5,2), _ => (Intent.Rest,2.4f,1.2f)
        };

        bool Perform(Activity kind,Pose p,double now,Vector3? guest=null)
        {
            var (mode,least,more)=Length(kind);
            if (!Go(mode,p,p.At,now,hold:least+more*Pick())) return false;
            Prop=-1;
            joined=false;
            gift=null;
            act=kind;
            side=Pick()<.5f ? -1 : 1;
            beat=Pick();
            float turn=0;
            if (guest.HasValue)
            {
                var d=guest.Value-p.At;
                turn=Mathf.Clamp(Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg),-120,120);
            }
            else if (kind==Activity.Look || kind==Activity.Stalk || kind==Activity.Dig || kind==Activity.Swat || kind==Activity.Sniff)
                turn=side*(16+52*Pick());
            if (Mathf.Abs(turn)>12 && Pick()<.6f)
            {
                heading=yaw+turn;
                pivot=.09f+Mathf.Abs(turn)/300;
            }
            if (kind==Activity.Spin)
            {
                float round=360+180*Pick();
                heading=yaw+side*round;
                pivot=round/200;
            }
            switch (kind)
            {
                case Activity.Dig: snow=Mathf.Min(1,snow+.3f); break;
                case Activity.Stalk: snow=Mathf.Min(1,snow+.4f); play*=.72f; break;
                case Activity.Shake: snow*=.4f; break;
                case Activity.Flick: snow*=.7f; break;
                case Activity.Wash: snow*=.15f; break;
                case Activity.Groom: snow*=.4f; break;
                case Activity.Roll: snow=Mathf.Min(1,snow+.5f); play*=.8f; break;
                case Activity.Spin: play*=.75f; energy=Mathf.Max(0,energy-.04f); break;
            }
            return true;
        }

        // Something it means to do rather than a habit it falls into.
        bool Intend(Activity kind,Pose p,double now,Vector3? toward=null)
        {
            if (!Perform(kind,p,now)) return false;
            Did(kind);
            if (!toward.HasValue) return true;
            var d=toward.Value-from;
            float turn=Mathf.DeltaAngle(yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
            heading=yaw+turn;
            pivot=Mathf.Abs(turn)<4 ? 0 : .09f+Mathf.Abs(turn)/300;
            return true;
        }

        // The menu easel, the firewood and the lights over the counter.
        static readonly (Activity Act,Vector3 At,Vector3 Toward)[] Haunts={
            (Activity.Rise,new Vector3(2.05f,.016f,-2.64f),new Vector3(2.05f,.016f,-1.8f)),
            (Activity.Sniff,new Vector3(-1.1f,.016f,2.62f),new Vector3(-1.1f,.016f,1.8f)),
            (Activity.Watch,new Vector3(.55f,.016f,-2.75f),new Vector3(.55f,.016f,-1))
        };

        void Land(StallCatRoute route,double now,bool waiting)
        {
            var from=inside;
            float tired=1-energy;
            // The counter and the room behind it each appear twice.
            int Place(int stop) => stop==6 ? 4 : stop==7 ? 3 : stop;
            int place=Place(from.Next), at=place, next;
            Activity kind;
            float hold;
            switch (place)
            {
                case 0:
                    next=1;
                    kind=Pick()<.12f+1.3f*tired ? Activity.Blanket : Activity.Loaf;
                    hold=kind==Activity.Blanket ? 8.5f+14*tired+5*Pick() : 5+7*Pick();
                    break;
                case 1: case 2:
                    next=3-place;
                    kind=Pick()<.3f ? Activity.Look : Activity.Sniff;
                    hold=2.4f;
                    break;
                case 4:
                    kind=Activity.Look;
                    if (Place(from.At)==3 && Pick()<.62f) { next=5; hold=1.4f+.8f*Pick(); }
                    else { at=6; next=3; hold=1.5f+1.8f*Pick(); }
                    break;
                case 5: next=4; kind=Activity.Sniff; hold=2+2.6f*Pick(); break;
                case 8: next=9; kind=Activity.Look; hold=.76f; break;
                case 9:
                    next=0; kind=Activity.Bell; hold=4.4f+1.4f*Pick();
                    play*=.8f;
                    rang=now;
                    break;
                default:
                    kind=Draw((Activity.Look,.35f+.3f*play),(Activity.Greet,.6f+(waiting ? 1.2f+trust : 0)),
                        (Activity.Wash,.6f+1.6f*snow),(Activity.Loaf,.15f+1.4f*tired),(Activity.Watch,.3f),
                        (Activity.Doze,.9f*tired),(Activity.Groom,.25f+.8f*snow));
                    Did(kind);
                    at=kind==Activity.Wash ? 3 : 7;
                    bool blocked=walkers.Exists(w => (w-Gate).sqrMagnitude<.51f*.51f);
                    float room=.6f*(Place(from.At)==4 ? .15f : 1)*Pick();
                    float shelf=(.4f+.4f*play+.7f*tired)*Mathf.Clamp01((float)(now-rang)/120)*Pick();
                    float gate=blocked ? 0 : (.45f+.9f*play*energy)*Pick();
                    next=gate>room && gate>shelf ? 2 : shelf>room ? 8 : 4;
                    hold=kind==Activity.Wash ? 5.4f+3*Pick() : kind==Activity.Loaf ? 6.5f+(3+9*tired)*Pick() :
                        kind==Activity.Look ? 2.8f+2.4f*Pick() : kind==Activity.Doze ? 6+9*tired*Pick() : 3.8f+4.6f*Pick();
                    if (kind==Activity.Wash) snow*=.15f;
                    if (kind==Activity.Groom) snow*=.4f;
                    break;
            }
            inside=new StallCatRoute.Stay {
                Prev=from.At, At=at, Next=next, Act=kind, Start=now, Hold=hold, Travel=route.Leg(at,next),
                Side=Pick()<.5f ? -1 : 1, Beat=Pick()
            };
        }

        void Leave(StallCatRoute route,double now)
        {
            var step=route.Sample(inside,inside.Start+.98);
            Go(Length(step.Act).mode,step,step.At,now);
            var (_,least,more)=Length(step.Act);
            duration=least+more*Pick();
            act=step.Act; side=step.Side; beat=step.Beat;
            Did(act);
            Continue(route.Sample(inside,now));
            home=now+20+30*energy+12*play+20*Pick();
            chain=0;
        }

        Pose Routine(StallCatRoute route,double now,float dt,Vector3? visitor,Vector3 velocity,bool paused)
        {
            inside??=new StallCatRoute.Stay { Prev=9, At=0, Next=1, Act=Activity.Blanket, Start=now, Hold=10, Travel=route.Leg(0,1) };
            if (!paused)
            {
                bool slow=visitor.HasValue && velocity.sqrMagnitude<.16f, waiting=false;
                if (slow)
                {
                    var delta=Ground(visitor.Value)-new Vector3(0,.016f,-1.105f);
                    waiting=delta.z<0 && delta.sqrMagnitude<1.55f*1.55f;
                }
                // Keep the beat of the routine unless the game was asleep.
                while (now>=inside.End) Land(route,now<inside.End+1 ? inside.End : now,waiting);
                float age=(float)(now-inside.Start), left=inside.Hold-age;
                if (inside.Prev>=0 && (inside.At==1 || inside.At==2))
                {
                    if (age>=.979f) Leave(route,now);
                }
                else if (inside.At==0)
                {
                    // A quiet spectator beyond the blanket can stay through
                    // a full nap. A close footstep or a ball wakes the cat.
                    var bed=Ground(route.Sample(inside,now).At);
                    var offset=visitor.HasValue ? bed-Ground(visitor.Value) : Vector3.zero;
                    float range=offset.magnitude;
                    bool rushed=visitor.HasValue && (range<.85f || range<2.8f && Vector3.Dot(velocity,offset)>1.6f*range);
                    if (age>1.5f && left>3.5f && (rushed || Time.time-toyTime<.35f && Vector3.Distance(bed,toy)<4.45f))
                        inside.Hold=age+1.88f;
                }
                else if ((inside.At==3 || inside.At==7) && waiting && left>1.7f && left<2.3f && age<22+14*trust)
                {
                    inside.Hold+=3.2f+2.8f*Pick();
                    if (inside.Act!=Activity.Loaf) inside.Act=Activity.Greet;
                    trust=Mathf.Min(1,trust+.02f);
                }
            }
            return Outside ? default : Indoor(route.Sample(inside,now),dt);
        }

        static Vector3 Ground(Vector3 p) => new Vector3(p.x,.016f,p.z);
        internal static bool InYard(Vector3 p) => Mathf.Abs(p.x)<=3.7f && p.z>=-5.6f && p.z<=3.65f;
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

        // False when a running cat has to slow down first. It then runs out
        // its last strides and chooses again, as in StallCat::brake.
        bool Go(Intent kind, Pose p, Vector3 dest, double now, float pace=0, float hold=2, float flank=0, bool sudden=false)
        {
            Vector3 d=dest-p.At;
            float angle=d.sqrMagnitude<.0001f?0:Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
            // Evaluate returns an unanimated pose. Carry velocity from the
            // outgoing segment instead of restarting a walk on every retarget.
            double oldAge=now-start-pivot;
            bool stride=Outside && (to-from).sqrMagnitude>.01f && oldAge>.12 && oldAge<duration-.06f, moving=pace>0 && stride;
            float slope=Bend(kind,p.At,dest,angle,moving), entry=Mathf.Atan(slope)*Mathf.Rad2Deg;
            if (slope!=0) angle=Mathf.DeltaAngle(0,angle+entry);
            bool flows=moving && Mathf.Abs(angle)<38;
            if (kind==Intent.Follow && Outside && !flows && d.sqrMagnitude>.0001f && oldAge>0 && oldAge<duration)
            {
                float speed=(p.At-Evaluate(now-.02).At).magnitude*50;
                if (speed>.2f && Swing(p,dest+.4f*guestPace,out var bay,out float half))
                {
                    dest=bay; d=dest-p.At;
                    slope=-Mathf.Tan(half*Mathf.Deg2Rad); entry=-half; angle=0; flows=true;
                    pace=Mathf.Clamp(speed,.8f,1.25f)*(1+slope*slope/6)/Mathf.Sqrt(1+slope*slope);
                }
            }
            if (Outside && Mode!=Intent.Rub && !sudden && oldAge>0 && oldAge<duration && !(flows && d.sqrMagnitude>.0001f))
            {
                var speed=(p.At-Evaluate(now-.02).At)*50;
                bool Free(Vector3 stop) => Clear(p.At,stop) && (Mode!=Intent.Chase || Vector3.Distance(stop,toy)>toyRadius+.2f);
                if (speed.magnitude>.12f)
                {
                    if ((oldAge<=.12 || oldAge>duration-.45f) && Free(to)) return false;
                    foreach (float s in new[]{.28f,.2f,.14f})
                    {
                        if (!Free(p.At+speed*s)) continue;
                        bool carrying=act==Activity.Fetch;
                        Go(Mode,p,p.At+speed*s,now,speed.magnitude,flank:side,sudden:true);
                        if (carrying) act=Activity.Fetch;
                        return false;
                    }
                }
            }
            bend=slope;
            entrySlope=entry;
            rolling=flows;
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
            act=kind==Intent.Sniff ? Activity.Sniff : kind==Intent.Rest && duration>=1.6f ? Activity.Greet : Activity.Look;
            beat=.5f;
            if (side==0) side=-1;
            // Look again before a short leg starts to brake.
            check=now+(kind==Intent.Follow ? Mathf.Clamp(pivot+duration-.3f,.12f,.34f) : kind==Intent.Chase ? .34f : .12f);
            return true;
        }

        // A short arc from the present heading that ends facing the goal,
        // unless that lies inside the tightest circle. See StallCat::swing.
        bool Swing(Pose p,Vector3 goal,out Vector3 to,out float half)
        {
            float Bearing(Vector3 from) => Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(goal.x-from.x,goal.z-from.z)*Mathf.Rad2Deg);
            Vector3 Along(float angle,float reach) => p.At+Quaternion.Euler(0,p.Yaw+angle,0)*Vector3.forward*reach;
            float side=Mathf.Sign(Bearing(p.At));
            foreach (float chord in new[]{.62f,.5f,.4f})
            {
                float radius=chord/1.232f; // 2 sin 38°
                if (Vector3.Distance(goal,Along(90*side,radius))<radius) continue;
                half=38;
                for (int i=0;i<4;i++) half=Mathf.Clamp(Mathf.Repeat(Bearing(Along(side*half,chord))*side,360)*.5f,8,38);
                half*=side;
                to=Along(half,chord);
                if (ClearArc(p.At,to,-Mathf.Tan(half*Mathf.Deg2Rad))) return true;
            }
            to=p.At; half=0;
            return false;
        }

        // Somebody is about to tread on the cat. Take the smallest step that
        // gets it out from under them. See StallCat::make_way.
        void MakeWay(double now,Pose p)
        {
            double age=now-start-pivot;
            if (act==Activity.Hop && age<duration) return;
            // A stalking cat can still get up until it springs.
            if (Mode==Intent.Pounce && age<duration && (act!=Activity.Stalk || age>duration-Spring)) return;
            float Miss(System.Func<float,Vector3> cat,float seconds)
            {
                float least=1;
                for (int i=0;i<walkers.Count;i++)
                {
                    if (strides[i].sqrMagnitude<.1225f) continue;
                    float gap=float.PositiveInfinity;
                    for (float t=0;t<=seconds;t+=.06f) gap=Mathf.Min(gap,Vector3.Distance(cat(t),walkers[i]+strides[i]*t));
                    if (gap<Vector3.Distance(p.At,walkers[i])-.03f) least=Mathf.Min(least,gap);
                }
                return least;
            }
            var speed=(p.At-Evaluate(now-.02).At)*50;
            // On the run it takes longer to swerve than to step aside.
            float kept=Miss(t => Evaluate(now+t).At,speed.magnitude>.5f ? 1.1f : .7f);
            if (kept>.34f) return;
            bool moving=age>0 && age<duration && speed.magnitude>.12f;
            float best=float.NegativeInfinity, miss=0, pace=0;
            var goal=p.At;
            float hop=0;
            void Try(Vector3 to,float turn,float run,float spring=0)
            {
                if (!Clear(p.At,to)) return;
                bool flows=moving && turn<38;
                float wait=flows ? 0 : turn/420, reach=Vector3.Distance(p.At,to);
                float gap=Miss(t => {
                    t=Mathf.Max(0,t-wait);
                    return Vector3.MoveTowards(p.At,to,run*(flows ? t : t<.26f ? t*t/.52f : t-.13f));
                },1.2f);
                float score=5*Mathf.Min(gap,.46f)-.4f*turn/180-.3f*reach-(moving && !flows ? .8f : 0);
                if (score<=best) return;
                best=score; miss=gap; pace=run; goal=to; hop=spring;
            }
            for (int i=0;i<16;i++)
            {
                float turn=Mathf.DeltaAngle(0,22.5f*i);
                foreach (float reach in new[]{.45f,.62f,.8f})
                    Try(p.At+Quaternion.Euler(0,p.Yaw+turn,0)*Vector3.forward*reach,Mathf.Abs(turn),Mathf.Max(1.35f,speed.magnitude));
            }
            // Too close to turn round first. Spring sideways, clear of the boots.
            Vector3? under=null;
            for (int i=0;i<walkers.Count;i++)
                if (strides[i].sqrMagnitude>.81f && Vector3.Distance(p.At,walkers[i])<1.05f) under=walkers[i];
            if (under.HasValue && !moving)
                foreach (float turn in new[]{-105f,-78,78,105})
                    Try(p.At+Quaternion.Euler(0,p.Yaw+turn,0)*Vector3.forward*.44f,0,1.35f,Mathf.Sign(turn));
            if (moving)
            {
                foreach (float turn in new[]{-35f,-18,18,35})
                    Try(p.At+Quaternion.Euler(0,p.Yaw+turn,0)*Vector3.forward*1.25f,Mathf.Abs(turn),Mathf.Max(1,speed.magnitude));
                Try(p.At+.2f*speed,0,speed.magnitude);
            }
            if (miss<kept+.06f) return;
            bool carrying=act==Activity.Fetch;
            Go(Intent.Explore,p,goal,now,pace,sudden:true);
            if (pivot>0) pivot=Mathf.Abs(heading-yaw)/420;
            if (hop!=0)
            {
                heading=yaw; bend=entrySlope=pivot=0; duration=.42f;
                act=Activity.Hop; side=hop;
                errand=(Activity.Look,goal,under.Value);
            }
            else if (carrying) act=Activity.Fetch;
            check=now+pivot+duration;
        }

        internal void Stay(double now,bool playing)
        {
            if (Outside && Mode!=Intent.Home) home=System.Math.Max(home,now+(playing ? 9 : 5));
            trust=Mathf.Min(1,trust+.15f);
            if (!playing) return;
            play*=.55f;
            energy=Mathf.Max(0,energy-.08f);
        }

        void Choose(double now,Pose p,Vector3? visitor, Vector3 facing, Vector3 velocity,int visitorId)
        {
            check=now+.1;
            guestPace=Vector3.ProjectOnPlane(velocity,Vector3.up);
            // Somebody out of the yard has left. See Room::cat_visitor.
            if (visitor.HasValue && !InYard(visitor.Value)) visitor=null;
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
                        bool carrying=act==Activity.Fetch;
                        Go(Intent.Explore,p,goal,now,1.62f,sudden:true);
                        if (carrying) act=Activity.Fetch;
                        check=now+pivot+duration;
                        nextRub=now+4;
                        dash=0;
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
            if (Mode!=Intent.Home) bed=inside!=null && energy<.3f+.2f*Pick();
            var gate=bed ? Apron : Gate;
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
            if (Mode!=Intent.Home && act!=Activity.Fetch && now>=nextChase && Time.time-toyTime<.35f && Vector3.Distance(p.At,toy)<4.45f)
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
                        if (!Go(Intent.Chase,p,retreat,now,Mathf.Min(closing+.55f,1.7f))) return;
                        pivot=0;
                        heading=yaw+Mathf.DeltaAngle(yaw,Mathf.Atan2(-away.x,-away.z)*Mathf.Rad2Deg);
                    }
                    return;
                }
                if (rangeToBall<stop+.047f && rangeToBall>stop-.018f && toySpeed.magnitude<.1f)
                {
                    if (!Go(Intent.Pounce,p,p.At,now,hold:1.35f)) return;
                    heading=yaw+Mathf.DeltaAngle(yaw,Quaternion.LookRotation(toy-p.At+Vector3.forward*.001f).eulerAngles.y);
                    pivot=Mathf.Abs(heading-yaw)/360;
                    nextChase=now+3.7;
                    play*=.7f;
                    snow=Mathf.Min(1,snow+.35f);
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
            // It ends its own walk before it comes back to somebody waiting.
            if (walking || done && now>=ignoreUntil) ignoreUntil=0;
            // Back on its feet after a hop, it looks round at the boots.
            if (done && act==Activity.Hop && now<home && errand is var (glance,_,boots))
            {
                errand=null;
                Intend(glance,p,now,visitor.HasValue ? Ground(visitor.Value) : boots);
                gaze=now+pivot+.8;
                return;
            }
            if (Mode!=Intent.Home && (now<home || act==Activity.Fetch) && Bring(now,p,visitor,visitorId,walking,done)) return;
            // Nobody else can end its game with the yarn.
            if (!done && (now<gaze || act==Activity.Offer && gift!=visitorId)) return;
            if (Mode!=Intent.Home && visitor.HasValue && ignoreUntil==0 && now<home)
            {
                var g=Ground(visitor.Value);
                float range=Vector3.Distance(g,p.At);
                if (!walking && !done && Mode==Intent.Rub) return;
                // Finish what it is doing for a guest before going round their legs.
                if (!walking && !done && CanPlay && (gift.HasValue || joined && range<1.1f)) return;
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
                            if (Go(Intent.Rub,p,b,now,.295f,flank:-dir*sign)) nextRub=now+9+9*random.NextDouble();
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
            // Swing out of one leg of a run into the next at full tilt.
            if (Mode==Intent.Explore && dash>0 && coasting && now<home)
            {
                float speed=Vector3.Distance(p.At,Evaluate(now-.02).At)*50, sign=Pick()<.5f ? -1 : 1;
                for (int i=0;i<12;i++)
                {
                    float turn=sign*(i%2==0 ? 1 : -1)*(34-2.5f*i);
                    var goal=p.At+Quaternion.Euler(0,p.Yaw+turn,0)*Vector3.forward*(1.4f+.9f*Pick());
                    float slope=-Mathf.Tan(turn*Mathf.Deg2Rad);
                    if (Mathf.Abs(slope)>Mathf.Min(.8f,2.16f/Vector3.Distance(p.At,goal)) || !Clear(p.At,goal) || !ClearArc(p.At,goal,slope)) continue;
                    dash--;
                    Go(Intent.Explore,p,goal,now,speed);
                    return;
                }
            }
            // Flow through an open patch of snow before the braking ramp.
            // Match the tangent and pace, and only extend a stroll once.
            if (Mode==Intent.Explore && !rolling && scent==0 && coasting && dash==0 && now+4<home &&
                (!errand.HasValue || Vector3.Distance(errand.Value.At,to)>.1f))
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
                if (Vector3.Distance(p.At,gate)<.03f)
                {
                    Reset(true);
                    localHouse=now-18.3;
                    arrived=true;
                    return;
                }
                var next=Waypoint(p.At,gate);
                if (next==p.At) Go(Intent.Home,p,p.At,now,hold:.5f);
                else Go(Intent.Home,p,next,now,.84f);
                return;
            }
            if (seen.HasValue && !visitor.HasValue && now<seen.Value.Time+3 && (CanPlay || Mode==Intent.Follow))
            {
                // Sit and look after a friend who has just walked off.
                if (Intend(recent[0]==Activity.Greet ? Activity.Look : Activity.Greet,p,now,seen.Value.At)) seen=null;
                return;
            }
            bool still=CanPlay || Mode==Intent.Pounce;
            if (dash>0 || CanPlay && play*energy>.3f && Pick()<.34f)
            {
                if (dash==0)
                {
                    dash=2+random.Next(3);
                    play*=.6f;
                }
                dash--;
                for (int i=0;i<16;i++)
                {
                    var aim=Anywhere();
                    if (Vector3.Distance(p.At,aim)<1.5f || !Clear(p.At,aim)) continue;
                    if (!Go(Intent.Explore,p,aim,now,1.5f+.25f*Pick())) dash++;
                    else if (!walking && visitor.HasValue) ignoreUntil=System.Math.Max(ignoreUntil,now+3+5*Pick());
                    return;
                }
                dash=0;
            }
            bool company=visitor.HasValue && !walking && Vector3.Distance(p.At,Ground(visitor.Value))<1.1f;
            bool leads=recent[0] is Activity.Dig or Activity.Roll or Activity.Loaf or Activity.Doze or Activity.Spin;
            bool again=still && chain<2 && Pick()<.2f+.5f*snow+(leads ? .35f : 0);
            if (still && !again)
            {
                chain=0;
                float best=float.NegativeInfinity;
                var goal=p.At;
                if (Curious(now,p)) return;
                for (int i=0,found=0;i<24 && found<3;i++)
                {
                    var aim=Anywhere();
                    float range=Vector3.Distance(p.At,aim);
                    if (range<=.8f || !Clear(p.At,aim)) continue;
                    // Prefer somewhere it has not just been. A tired cat
                    // stays close.
                    float fresh=3;
                    foreach (var spot in past) fresh=Mathf.Min(fresh,Vector3.Distance(aim,spot));
                    float score=fresh-.8f*(1-energy)*range;
                    found++;
                    if (score<=best) continue;
                    best=score; goal=aim;
                }
                if (goal!=p.At)
                {
                    past[2]=past[1]; past[1]=past[0]; past[0]=goal;
                    if (!walking && visitor.HasValue) ignoreUntil=System.Math.Max(ignoreUntil,now+3+5*Pick());
                    Go(Intent.Explore,p,goal,now,(.5f+.33f*Pick())*(.84f+.3f*energy));
                    return;
                }
            }
            if (again) chain++;
            var plan=errand;
            errand=null;
            if (!still && plan is var (what,where,view) && Vector3.Distance(p.At,where)<.3f && recent[0]!=what)
            {
                Intend(what,p,now,view);
                return;
            }
            // A stranger's boots are sniffed before any other habit.
            if (company && recent[0]!=Activity.Sniff && met.Add(visitorId))
            {
                joined=Intend(Activity.Sniff,p,now,Ground(visitor.Value));
                if (!joined) met.Remove(visitorId);
                return;
            }
            var habit=NextHabit(company);
            if (!Perform(habit,p,now,company ? Ground(visitor.Value) : null)) return;
            Did(habit);
            joined=company;
        }

        // See who has been standing there, or go and look at an old haunt.
        bool Curious(double now,Pose p)
        {
            (Activity Act,Vector3 At,Vector3 Toward) plan;
            if (trace.HasValue && now>trace.Value.Time+3 && now<trace.Value.Time+45 && Pick()<.45f)
            {
                var spot=trace.Value.At;
                trace=null;
                plan=(Activity.Sniff,spot+(p.At-spot).normalized*.24f,spot);
            }
            else if (Pick()<.16f)
            {
                plan=Haunts[random.Next(Haunts.Length)];
                plan.At.x+=.3f*Pick()-.15f;
            }
            else return false;
            if (Vector3.Distance(p.At,plan.At)<.76f || !Clear(p.At,plan.At) || walkers.Exists(w => (w-plan.At).sqrMagnitude<.39f*.39f)) return false;
            past[2]=past[1]; past[1]=past[0]; past[0]=plan.At;
            errand=plan;
            Go(Intent.Explore,p,plan.At,now,(.5f+.33f*Pick())*(.84f+.3f*energy));
            ignoreUntil=System.Math.Max(ignoreUntil,now+pivot+duration+.5);
            return true;
        }

        // Where to put the yarn down. See cat_doorstep.
        Vector3? Doorstep(Vector3 at,Vector3 friend)
        {
            float bearing=Mathf.Atan2(at.x-friend.x,at.z-friend.z)*Mathf.Rad2Deg;
            foreach (float turn in new[]{0f,35,-35,70,-70,110,-110,150,-150})
            {
                var spot=friend+Quaternion.Euler(0,bearing+turn,0)*Vector3.forward*.68f;
                if (Open(spot) && walkers.TrueForAll(w => (w-spot).sqrMagnitude>=.39f*.39f)) return spot;
            }
            return null;
        }

        // Dig the yarn out of the snow and carry it to a friend. See cat_gift.
        bool Bring(double now,Pose p,Vector3? visitor,int visitorId,bool walking,bool done)
        {
            if (act!=Activity.Fetch && act!=Activity.Dig && (act!=Activity.Offer || done)) gift=null;
            bool carrying=act==Activity.Fetch, digging=act==Activity.Dig && gift.HasValue;
            var friend=now>=home || gift.HasValue && gift!=visitorId ? null : visitor;
            bool Alone()
            {
                if (!Intend(Activity.Offer,p,now)) return true;
                fetchAfter=now+60;
                return true;
            }
            if (!friend.HasValue)
            {
                if (digging && done) gift=null;
                return carrying ? Alone() : digging && !done;
            }
            var g=Ground(friend.Value);
            float near=Vector3.Distance(g,p.At);
            if (!walking) trace=(g,now);
            if (trust>.3f && near<4.5f) seen=(g+1.2f*guestPace,now);
            var spot=Doorstep(p.At,g);
            var next=spot.HasValue ? Waypoint(p.At,spot.Value,false) : p.At;
            bool way=Vector3.Distance(p.At,next)>.05f;
            if (carrying || digging && done)
            {
                if (!carrying) home=System.Math.Max(home,now+16);
                if (!walking && near<.9f && (done || spot.HasValue && Vector3.Distance(p.At,spot.Value)<.1f))
                {
                    if (!Intend(Activity.Offer,p,now,g)) return true;
                    joined=true;
                    gift=visitorId;
                    fetchAfter=now+90+90*Pick();
                    ignoreUntil=0;
                    return true;
                }
                if (!way) return !done || near<.9f || Alone();
                if (carrying && !done && Mode==Intent.Follow && Vector3.Distance(to,next)<.23f) return true;
                if (Go(Intent.Follow,p,next,now,walking ? 1.4f : .86f)) act=Activity.Fetch;
                return true;
            }
            bool idle=CanPlay || Mode==Intent.Explore && !errand.HasValue;
            if (!done || !idle || walking || trust<.3f || play<.3f || energy<.12f || near<1.2f || near>4.4f || now<fetchAfter) return false;
            fetchAfter=now+20;
            if (!way || recent[0]==Activity.Dig || Pick()>.55f) return false;
            if (Intend(Activity.Dig,p,now)) gift=visitorId;
            return true;
        }

        Vector3 Anywhere() => new Vector3(Pick()*6.8f-3.4f,.016f,Pick()*8.5f-5.2f);
        bool arrived;

        internal Pose Local(StallCatRoute route,double now,float dt,Vector3? visitor,Vector3 facing,Vector3 velocity,
                            bool network=false,bool paused=false,int visitorId=0)
        {
            // Start legacy rooms on the public clock, even on a late join.
            if (double.IsNaN(localHouse)) localHouse=network ? 0 : now;
            Pose Felt(Pose p)
            {
                if (!paused) Feel(now,p);
                p.Mood=Temper.Of(energy,trust,play,0);
                return p;
            }
            if (!Outside && !network)
            {
                var p=Routine(route,now,dt,visitor,velocity,paused);
                if (!Outside) return Felt(p);
            }
            // Visitors to an older room only share its clock. Follow the
            // fixed route there, or each would see the cat somewhere else.
            else if (!Outside)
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
                if (phase<11.54 || phase>=12.36) return Felt(Indoor(route,phase,dt));
                var step=route.Sample(11.54);
                Go(Intent.Sniff,step,step.At,now);
                Continue(route.Sample(phase));
                if (network) random=new System.Random((int)System.Math.Round(now/5));
                home=now+32+random.NextDouble()*24;
            }
            if (!paused && now>=watch)
            {
                watch=now+.1;
                MakeWay(now,Evaluate(now));
            }
            if (!paused && now>=check) Choose(now,Evaluate(now),visitor,facing,velocity,visitorId);
            if (arrived)
            {
                arrived=false;
                inside=network ? null : new StallCatRoute.Stay {
                    Prev=-1, At=bed ? 1 : 2, Next=bed ? 0 : 3, Act=Activity.Look, Start=now, Hold=2.16f, Travel=route.Leg(bed ? 1 : 2,bed ? 0 : 3)
                };
                bed=false;
            }
            if (!Outside) return Felt(inside!=null ? Indoor(route.Sample(inside,now),dt) : Indoor(route,now-localHouse,dt));
            Pose pose=Evaluate(now);
            gait.Apply(ref pose,dt,this,now);
            return Felt(pose);
        }
    }
}
