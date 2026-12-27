#if UNITY_EDITOR
using System;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Reaction = StarlightCabaret.StallCatReaction.Kind;

namespace StarlightCabaret
{
    // Editor-only motion regression check. See README for the runtime files to sample.
    public static partial class CheckMotion
    {
        static void CheckPlayback()
        {
            var fast=new StallCatPlayback();
            var slow=new StallCatPlayback();
            JObject State(int start,int delay=0,int until=0,bool play=false) => new JObject {
                ["house"]=800,["until"]=until,["playing"]=play,["delay"]=delay,
                ["roam"]=new JObject { ["start"]=start }
            };
            var follow=State(940);
            var chase=State(1000);
            var pet=State(1000,120,1122);
            var rest=State(1050,120,1122);
            var yarn=State(1050,330,1390,true);
            JObject Snapshot(int tick) => tick<1000 ? follow : tick<1002 ? chase :
                tick<1170 ? pet : tick<1180 ? rest : yarn;
            for(int t=970;t<1400;t++)
            {
                // The slow connection receives the same change 240 ms later.
                double a=fast.Sample(Snapshot(t),(ulong)t,t+.25,50);
                double b=slow.Sample(Snapshot(t-12),(ulong)(t-12),t+.25,50);
                if (a!=b || fast.Current!=slow.Current || fast.Current!=Snapshot((int)a))
                    throw new Exception($"Late link disagrees on the action at tick {t}");
            }
            Debug.Log("PASS different transit times, pet immediately after a retarget and delayed yarn");

            fast.Reset();
            if (fast.Sample(follow,700,-1,50)!=700 || fast.Current!=follow)
                throw new Exception("Stale plan on re-entry before the first motion update");
            double stalled=fast.Sample(follow,720,10000,50);
            if (stalled>725 || fast.Sample(follow,720,720,50)!=stalled)
                throw new Exception("A network stall advanced or rewound the cat");
            fast.Sample(chase,1000,1000,50);
            fast.Reset();
            if (fast.Sample(follow,300,301,50)!=301-50*StallCatPlayback.Reserve || fast.Current!=follow)
                throw new Exception("Queued chase survived a room change");
            Debug.Log("PASS bounded transit, falling ping and queued plan reset");

            var clock=new StallCatClock();
            foreach (int ping in new[] { 196, 340, 456 })
            {
                clock.Reset();
                if (clock.Now(0,50)!=-1) throw new Exception("Clock survived a room reset");
                for (ulong tick=1;tick<=500;tick++)
                {
                    if (tick%20==0) continue;
                    double arrival=tick*.02+ping*.0005+.012*Math.Sin(tick);
                    clock.Observe(tick,arrival,50,ping);
                    if (tick>100 && Math.Abs(clock.Now(arrival,50)-arrival*50)>.5)
                        throw new Exception($"Cat clock drift at {ping} ms RTT");
                }
            }
            Debug.Log("PASS cat clock through jitter, loss and high round-trip times");

            fast.Reset();
            var indoor=State(0);
            indoor.Remove("roam");
            fast.Sample(follow,1700,1705,50);
            fast.Sample(indoor,1721,1727,50);
            if (fast.Current!=follow) throw new Exception("Early counter handoff");
            fast.Sample(indoor,1722,1728,50);
            if (fast.Current!=indoor) throw new Exception("Counter handoff used arrival time");
        }

        // Replay one retarget at different display rates. The second client
        // receives the change late and the third joins during the pause.
        static void CheckSharedSteps()
        {
            JObject Path(string mode,long start,float x,float end,int span) => new JObject {
                ["mode"]=mode,["start"]=start,["span"]=span,["turn"]=0,["from"]=new JArray(x,-3.0),
                ["to"]=new JArray(end,-3.0),["yaw"]=90,["heading"]=90,["actor"]=1,
                ["prop"]=-1,["side"]=0,["rolling"]=mode=="Chase"
            };
            var paths=new[]{Path("Follow",1000,-2,-.13f,100),Path("Chase",1050,-1.065f,.55f,60),
                            Path("Rest",1110,.55f,.55f,50),Path("Follow",1160,.55f,2.24f,80)};
            var a=new StallCatRoam();
            var b=new StallCatRoam();
            var late=new StallCatRoam();
            StallCatRoute.Pose pa=default,pb=default,pc=default;
            float difference=0;
            int samples=0;
            for (int frame=0;frame<=288;frame++)
            {
                double now=20+frame/60.0;
                int index=frame<60?0:frame<132?1:frame<192?2:3;
                pa=a.Sample(paths[index],now,1f/60,pa,frame>0);
                if (frame%2!=0) continue;
                pb=b.Sample(paths[index==1 && frame<66?0:index],now,1f/30,pb,frame>0);
                if (frame>=174) pc=late.Sample(paths[index],now,1f/30,pc,frame>174);
                if (frame<12 || frame>=60 && frame<84) continue;
                for (int i=0;i<4;i++)
                {
                    Vector3 expected=pa.Gait.Offset(i,out _,out _);
                    difference=Mathf.Max(difference,Vector3.Distance(expected,pb.Gait.Offset(i,out _,out _)));
                    if (frame>=192)
                        difference=Mathf.Max(difference,Vector3.Distance(expected,pc.Gait.Offset(i,out _,out _)));
                    samples++;
                }
            }
            if (difference>.001f) throw new Exception($"Room gait differs by {difference} m");
            Debug.Log($"PASS {samples} foot offsets at 30/60 fps after a delayed plan and late join");

            // A rub continued locally through a one-second gap. Two retargets
            // then arrived together, before the next rendered frame.
            JObject Packet(JObject path) => new JObject {
                ["house"]=0,["delay"]=0,["until"]=0,["roam"]=path
            };
            var initial=Packet(paths[0]);
            var chase=Packet(paths[1]);
            var rest=Packet(paths[2]);
            var stream=new StallCatPlayback();
            var burst=new StallCatRoam();
            var reference=new StallCatRoam();
            pa=pb=default;
            for(int tick=1000;tick<=1118;tick++)
            {
                var path=paths[tick<1050 ? 0 : tick<1110 ? 1 : 2];
                pa=reference.Sample(path,tick/50.0,.02f,pa,tick>1000);
                if (tick==1110)
                {
                    stream.Receive(chase,1050,50);
                    stream.Receive(rest,1110,50);
                }
                var time=stream.Sample(tick<1110?initial:rest,(ulong)(tick<1110?1000:tick),tick+13,50,burst);
                if (tick<=1075 && time!=tick) throw new Exception("Confirmed motion froze during loss");
                if (tick==1100 && time>1075) throw new Exception("Movement continued through an unbounded stall");
                pb=burst.Sample((JObject)stream.Current["roam"],time/50,.02f,pb,tick>1000);
                if (tick<1110) continue;
                for (int foot=0;foot<4;foot++)
                    if (Vector3.Distance(pa.Gait.Offset(foot,out _,out _),pb.Gait.Offset(foot,out _,out _))>.001f)
                        throw new Exception("Lost foothold when retargets arrived in one frame");
            }
            Debug.Log("PASS bounded packet gap and multiple decisions on one frame");

            // A stroke can be accepted one tick behind the last rendered pose.
            // Rewind the stride through a segment boundary without losing it.
            var delayed=new StallCatRoam();
            var onTime=new StallCatRoam();
            pa=pb=default;
            for (int tick=1000;tick<=1090;tick++)
            {
                var path=paths[tick<1050 ? 0 : 1];
                if (tick==1080)
                    pa=delayed.Sample(path,(tick+1)/50.0,.02f,pa,true);
                pa=delayed.Sample(path,tick/50.0,.02f,pa,tick>1000);
                pb=onTime.Sample(path,tick/50.0,.02f,pb,tick>1000);
                if (Mathf.Abs(pa.Stride-pb.Stride)>.001f)
                    throw new Exception($"Stroke rewound stride at {tick} from {pb.Stride} to {pa.Stride}");
            }
            Debug.Log("PASS stroke rewinds a tick without dropping the previous path's stride");
        }

        // A constant root scale can still hide stretching in the animated
        // skeleton or in coat vertices shared by opposing legs.
        sealed class Proportions
        {
            readonly SkinnedMeshRenderer skin;
            readonly Mesh mesh=new Mesh();
            readonly List<Vector3> coat=new List<Vector3>();
            readonly List<(Transform a,Transform b,float length)> links=new List<(Transform,Transform,float)>();
            readonly List<(int a,int b,float length,float tolerance)> spans=new List<(int,int,float,float)>();
            float worstLink, worstSkin;

            internal Proportions(StallCatRig rig,List<Object> owned)
            {
                owned.Add(mesh);
                skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
                var bones=skin.bones;
                void Link(string from,string to)
                {
                    var a=Array.Find(bones,b=>b.name==from);
                    var b=Array.Find(bones,j=>j.name==to);
                    links.Add((a,b,Vector3.Distance(a.position,b.position)));
                }
                Link("Rump","Loin");
                Link("Loin","Chest");
                Link("Chest","Head");
                for (int i=0;i<4;i++)
                {
                    Link("Thigh"+i,"Shin"+i);
                    Link("Shin"+i,(i<2 ? "Paw" : "Hock")+i);
                    if (i>=2) Link("Hock"+i,"Paw"+i);
                }
                // Locate landmarks once in the bind pose and follow the same
                // vertices. A bounding box would include the tail and feet.
                Bake();
                int Nearest(Vector3 point)
                {
                    int id=0;
                    for(int i=1;i<coat.Count;i++)
                        if ((coat[i]-point).sqrMagnitude<(coat[id]-point).sqrMagnitude) id=i;
                    return id;
                }
                void Span(Vector3 a,Vector3 b,float tolerance)
                {
                    int i=Nearest(a), j=Nearest(b);
                    spans.Add((i,j,Distance(i,j),tolerance));
                }
                Span(new Vector3(0,.120f,0),new Vector3(0,.288f,0),.008f);
                Span(new Vector3(-.068f,.211f,0),new Vector3(.070f,.211f,0),.006f);
                Span(new Vector3(0,.135f,-.069f),new Vector3(0,.124f,.067f),.012f);
            }

            void Bake()
            {
                skin.BakeMesh(mesh,true);
                mesh.GetVertices(coat);
            }

            float Distance(int a,int b) => skin.transform.TransformVector(coat[a]-coat[b]).magnitude;

            internal void Check(bool checkCoat=false)
            {
                foreach(var link in links)
                {
                    float error=Mathf.Abs(Vector3.Distance(link.a.position,link.b.position)-link.length);
                    if (!(error<.0001f)) throw new Exception($"Changed length of {link.a.name} to {link.b.name} by {error} m");
                    worstLink=Mathf.Max(worstLink,error);
                }
                if (!checkCoat) return;
                Bake();
                foreach(var span in spans)
                {
                    float error=Mathf.Abs(Distance(span.a,span.b)-span.length);
                    if (!(error<span.tolerance)) throw new Exception($"Coat stretched by {error} m between {span.a} and {span.b}");
                    worstSkin=Mathf.Max(worstSkin,error);
                }
            }

            internal void Report() => Debug.Log($"PASS body proportions, {links.Count} links within {1000*worstLink:F3} mm of bind length, maximum coat deviation {1000*worstSkin:F1} mm");
        }

        // Exercise the actual paw bones, including the final world-space pin.
        // One long walk, a follow, a tight turn into pursuit, then the catch
        // and a turn in the opposite direction to leave the ball.
        // Same mirrored four-second walks as the room's scent test.
        static void CheckCurves(StallCatRig rig,Transform[] paws)
        {
            foreach (int fps in new[]{30,60,120})
            {
                int contacts=0;
                float slide=0;
                foreach (int sign in new[]{-1,1})
                {
                    var plan=new JObject {
                        ["mode"]="Explore",["start"]=0,["span"]=200,["turn"]=0,
                        ["from"]=new JArray(-1,-3.25),["to"]=new JArray(1,-3.25),
                        ["yaw"]=90+Mathf.Atan(sign*.6f)*Mathf.Rad2Deg,["heading"]=90,
                        ["actor"]=0,["prop"]=-1,["side"]=0,["rolling"]=false,["bend"]=sign*.6f,["scent"]=.5f
                    };
                    var roam=new StallCatRoam();
                    var previous=new Vector3[4];
                    var planted=new bool[4];
                    StallCatRoute.Pose p=default;
                    float head=0;
                    for (int i=0;i<=4*fps;i++)
                    {
                        double time=i/(double)fps;
                        p=roam.Sample(plan,time,1f/fps,p,i>0);
                        rig.Animate(p,(float)time,1f/fps,null,0,0,true);
                        if (i==fps) head=rig.Head.position.y;
                        if (i==2*fps)
                        {
                            var mid=new Vector3(0,.016f,-3.25f-sign*.3f);
                            float speed=Vector3.Distance(roam.Evaluate(2.02).At,roam.Evaluate(1.98).At)*25;
                            if (Vector3.Distance(mid,p.At)>.0001f || Mathf.Abs(p.Yaw-90)>.01f ||
                                p.LookAhead*sign>-3 || speed<.25f || speed>.28f || head-rig.Head.position.y<.02f)
                                throw new Exception($"Curve at {fps} fps, {p.At}, yaw {p.Yaw}, gaze {p.LookAhead}, speed {speed}, head drop {head-rig.Head.position.y}");
                        }
                        bool supported=false;
                        for (int j=0;j<4;j++)
                        {
                            var at=paws[j].position;
                            bool down=Mathf.Abs(at.y-p.At.y-.026f*StallCatRig.Scale)<.00024f;
                            supported|=down;
                            if (down && planted[j])
                            {
                                contacts++;
                                slide=Mathf.Max(slide,Vector3.ProjectOnPlane(at-previous[j],Vector3.up).magnitude);
                            }
                            previous[j]=at;
                            planted[j]=down;
                        }
                        if (!supported) throw new Exception($"Curve lost ground contact at {time}s");
                    }
                    if (Vector3.Distance(p.At,new Vector3(1,.016f,-3.25f))>.0001f || p.TrailSniff!=0)
                        throw new Exception("Curve missed its endpoint");
                }
                if (contacts<fps*8 || slide>.001f) throw new Exception($"Curve contacts {contacts}, slide {slide} m");
                Debug.Log($"PASS {fps} fps mirrored bends, gaze and moving sniff, {contacts} grounded samples, drift {slide*1000:F3} mm");
            }
        }

        static void CheckGaits(StallCatRig rig,Transform[] paws,Proportions proportions)
        {
            JObject Path(string mode,int start,int turn,int span,float x,float z,float endX,float endZ,float yaw,float heading) =>
                new JObject {
                    ["mode"]=mode,["start"]=start,["turn"]=turn,["span"]=span,
                    ["from"]=new JArray(x,z),["to"]=new JArray(endX,endZ),["yaw"]=yaw,["heading"]=heading,
                    ["actor"]=1,["prop"]=2,["side"]=0,["rolling"]=false
                };
            var paths=new[] {
                Path("Explore",0,0,210,-2.15f,-2.72f,.01f,-2.72f,90,90),
                Path("Follow",210,7,98,.01f,-2.72f,1.92f,-3.32f,90,107.44f),
                Path("Chase",315,32,119,1.92f,-3.32f,-1.99f,-3.32f,107.44f,270),
                Path("Pounce",466,0,69,-1.99f,-3.32f,-1.99f,-3.32f,270,270),
                Path("Explore",535,22,115,-1.99f,-3.32f,-.88f,-4.74f,270,142)
            };
            var ball=new Vector3(-2.377f,.126f,-3.32f);
            var baseline=new Vector3[13*30,4];
            var bones=rig.Root.GetComponent<SkinnedMeshRenderer>().bones;
            var chest=Array.Find(bones,b=>b.name=="Chest");
            var joints=new[]{paws[0],paws[1],paws[2],paws[3],
                Array.Find(bones,b=>b.name=="Hock2"),Array.Find(bones,b=>b.name=="Hock3")};
            foreach(int fps in new[]{30,60,120})
            {
                var roam=new StallCatRoam();
                StallCatRoute.Pose pose=default;
                float firstStride=0, cadence=0, disagreement=0;
                float lastStride=0, slowest=float.PositiveInfinity, fastest=0;
                float clearance=1, sideGap=1, high=0, low=1;
                int index=0, paired=0, chase=0, steps=0;
                var previousRotation=new Quaternion[joints.Length];
                float pivotRate=0, ankleRate=0;
                bool forepawUp=false;
                int swings=0, headDelay=0, noseDelay=0;
                int nextPaw=-1;
                Vector3 peaks=Vector3.zero;
                Vector3Int peakFrame=Vector3Int.zero;
                for(int frame=0;frame<13*fps;frame++)
                {
                    double time=frame/(double)fps;
                    if (index+1<paths.Length && frame*50>=(int)paths[index+1]["start"]*fps) index++;
                    pose=roam.Sample(paths[index],time,1f/fps,pose,frame>0);
                    if (time>1 && time<3)
                    {
                        float rate=(pose.Stride-lastStride)*fps;
                        slowest=Mathf.Min(slowest,rate);
                        fastest=Mathf.Max(fastest,rate);
                    }
                    lastStride=pose.Stride;
                    if (frame==fps) firstStride=pose.Stride;
                    if (frame==3*fps) cadence=(pose.Stride-firstStride)*.5f;
                    rig.Animate(pose,(float)time,1f/fps,roam.Hunting ? ball : (Vector3?)null,0,0,true);
                    proportions.Check(fps==30);
                    for(int j=0;j<joints.Length;j++)
                    {
                        var now=joints[j].rotation;
                        float rate=frame==0 ? 0 : fps*Quaternion.Angle(previousRotation[j],now);
                        previousRotation[j]=now;
                        if (j>=4 && pose.Run>.8f) ankleRate=Mathf.Max(ankleRate,rate);
                        if (j<4 && Mathf.Abs(pose.Turn)>.65f) pivotRate=Mathf.Max(pivotRate,rate);
                    }
                    int raised=0;
                    for(int i=0;i<4;i++)
                    {
                        var at=paws[i].position;
                        // Compare rendered bones at the same room times, including
                        // the release of each planted paw and the catch.
                        if (frame%(fps/30)==0)
                        {
                            int sample=frame/(fps/30);
                            if (fps==30) baseline[sample,i]=at;
                            else disagreement=Mathf.Max(disagreement,Vector3.Distance(baseline[sample,i],at));
                        }
                        if (at.y>pose.At.y+.026f*StallCatRig.Scale+.002f) raised|=1<<i;
                        for(int j=0;j<i;j++)
                        {
                            float gap=Vector3.Distance(at,paws[j].position);
                            clearance=Mathf.Min(clearance,gap);
                            if (i==j+2) sideGap=Mathf.Min(sideGap,gap);
                        }
                    }
                    if (time>.45 && time<3.9)
                    {
                        if (raised==15) throw new Exception($"Walk lost ground contact at {time}s");
                        for(int i=0;i<4;i++) if ((pose.Falls & (1<<i))!=0)
                        {
                            // A hind paw lands before its own forepaw, then
                            // the other side repeats the pair.
                            if (nextPaw>=0 && i!=nextPaw)
                                throw new Exception($"Walk at {time}s expected paw {nextPaw}, got {i}");
                            nextPaw=i>=2 ? i-2 : 3-i;
                            steps++;
                        }
                        // Compare peaks between consecutive forepaw lifts.
                        // Average complete steps to allow for frame rounding.
                        bool lifting=(raised&3)!=0;
                        if (lifting && !forepawUp)
                        {
                            if (swings>0)
                            {
                                headDelay+=peakFrame.y-peakFrame.x;
                                noseDelay+=peakFrame.z-peakFrame.y;
                            }
                            swings++;
                            peaks=Vector3.negativeInfinity;
                        }
                        forepawUp=lifting;
                        var sample=new Vector3(chest.position.y,rig.Head.position.y,rig.Head.forward.y);
                        for(int j=0;j<3;j++) if (sample[j]>peaks[j])
                        {
                            peaks[j]=sample[j];
                            peakFrame[j]=frame;
                        }
                    }
                    if (time>7.6 && time<9)
                    {
                        chase++;
                        if (raised==6 || raised==9) paired++;
                        high=Mathf.Max(high,rig.Head.position.y);
                        low=Mathf.Min(low,rig.Head.position.y);
                    }
                }
                float ms=1000f/(fps*(swings-1));
                float headMs=headDelay*ms, noseMs=noseDelay*ms;
                if (!(swings>=10 && headMs>8 && headMs<80 && noseMs>12 && noseMs<100 &&
                      ankleRate<2700 && pivotRate<1550))
                    throw new Exception($"Gait timing at {fps} fps, delays {headMs}/{noseMs} ms, peak ankle and paw speeds {ankleRate}/{pivotRate} deg/s");
                Debug.Log($"PASS {fps} fps head follows chest by {headMs:F1} ms, nose follows head by {noseMs:F1} ms, peak ankle {ankleRate:F0} and pivot paw {pivotRate:F0} deg/s");
                if (!(fastest-slowest>.08f && slowest>1.45f && fastest<2))
                    throw new Exception($"Unexpected walk variation at {fps} fps, {slowest} to {fastest} cycles/sec");
                if (!(cadence>1.55f && cadence<1.9f && disagreement<.004f))
                    throw new Exception($"Stride at {fps} fps, {cadence} cycles/sec, paw difference from 30 fps {disagreement} m");
                Debug.Log($"PASS {fps} fps steady walk {cadence:F2} cycles/sec ({slowest:F2} to {fastest:F2}), maximum paw difference from 30 fps {1000*disagreement:F1} mm");
                if (!(clearance>.055f && sideGap>.068f && steps>=20 && paired>.72f*chase && high-low<.02f))
                    throw new Exception($"Gait at {fps} fps, paw gaps {clearance}/{sideGap}, steps {steps}, diagonals {paired}/{chase}, head travel {high-low}");
                Debug.Log($"PASS {fps} fps walk, pivot, pursuit and catch. Minimum paw gap {1000*clearance:F1} mm, same side {1000*sideGap:F1} mm, diagonal trot {paired}/{chase}, head travel {1000*(high-low):F1} mm");
            }
        }

        // Bone pivots sit behind the toes. Sample the deformed coat against
        // the actual sphere, including a low ball and a much larger lump.
        static void CheckSnowContact(StallCatRig rig,List<Object> owned)
        {
            var skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
            var baked=new Mesh();
            owned.Add(baked);
            var points=new List<Vector3>();
            float worst=0;
            foreach (float radius in new[]{.085f,.11f,.145f,.21f,.28f})
            foreach (float gap in new[]{.26f,.277f,.318f})
            {
                var feet=new StallCatGait();
                var ball=new Vector3(0,radius+.016f,radius+gap);
                float closest=float.PositiveInfinity;
                for(int n=-10;n<=35;n++)
                {
                    float t=n*.02f;
                    var p=new StallCatRoute.Pose {
                        At=new Vector3(0,.016f,0), Elapsed=t,
                        Mode=n<0 ? StallCatRoam.Intent.Chase : StallCatRoam.Intent.Pounce
                    };
                    feet.Apply(ref p,.02f);
                    rig.Animate(p,t,.02f,ball,0,0,true);
                    if (n<18) continue;
                    skin.BakeMesh(baked,true);
                    baked.GetVertices(points);
                    var world=rig.Root.localToWorldMatrix;
                    foreach (var point in points)
                        closest=Mathf.Min(closest,(world.MultiplyPoint3x4(point)-ball).sqrMagnitude);
                }
                float error=Mathf.Sqrt(closest)-radius;
                if (!(Mathf.Abs(error)<.006f))
                    throw new Exception($"Pounce on radius {radius} at {gap} m missed by {error} m");
                worst=Mathf.Max(worst,Mathf.Abs(error));
            }
            Debug.Log($"PASS 15 snowball sizes and approach distances, worst contact error {1000*worst:F1} mm");
        }

        // A teleport moves a joint and leaves its velocity unchanged, which
        // shows as two opposite second differences in a row. A push-off or
        // a landing changes the velocity once and is not counted.
        sealed class Teleports
        {
            readonly Transform[] joints;
            readonly Vector3[] earlier, last, bend;
            int frames;
            internal float Worst;
            internal string Where="";

            internal Teleports(StallCatRig rig)
            {
                joints=Array.FindAll(rig.Root.GetComponent<SkinnedMeshRenderer>().bones,b=>b.name!="Yarn");
                earlier=new Vector3[joints.Length];
                last=new Vector3[joints.Length];
                bend=new Vector3[joints.Length];
            }

            internal void Sample(double time)
            {
                for (int i=0;i<joints.Length;i++)
                {
                    Vector3 at=joints[i].position;
                    if (frames>=2)
                    {
                        Vector3 now=at-2*last[i]+earlier[i];
                        float a=bend[i].magnitude, b=now.magnitude;
                        if (frames>=3 && Vector3.Dot(bend[i],now)<-.6f*a*b && Mathf.Min(a,b)>Worst)
                        {
                            Worst=Mathf.Min(a,b);
                            Where=$"{joints[i].name} at {time:F3} s";
                        }
                        bend[i]=now;
                    }
                    earlier[i]=last[i];
                    last[i]=at;
                }
                frames++;
            }
        }

        // Sample at 600 Hz, where a pose that snaps stands out from one
        // that moves quickly. Cover each handover between two sources of
        // the pose and every posture that used to end at a cut-off.
        static void CheckContinuity(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=600;
            const float dt=1f/hz;
            Transform[] Paws(StallCatRig rig)
            {
                var bones=rig.Root.GetComponent<SkinnedMeshRenderer>().bones;
                return Array.ConvertAll(new[]{"Paw0","Paw1","Paw2","Paw3"},name=>Array.Find(bones,b=>b.name==name));
            }
            float Lowest(Transform[] paws,StallCatRoute.Pose p)
            {
                float low=float.PositiveInfinity;
                foreach (var paw in paws) low=Mathf.Min(low,paw.position.y-p.At.y-.026f*StallCatRig.Scale);
                return low;
            }
            void Limit(string name,Teleports pops)
            {
                if (!(pops.Worst<.0005f)) throw new Exception($"{name}: {pops.Where} jumped {pops.Worst*1000:F2} mm");
                Debug.Log($"PASS {name}, largest single-frame jump {pops.Worst*1000:F2} mm");
            }
            JObject Still(string mode,int start,int span,float x,float z,float yaw) => new JObject {
                ["mode"]=mode,["start"]=start,["span"]=span,["turn"]=0,["from"]=new JArray(x,z),["to"]=new JArray(x,z),
                ["yaw"]=yaw,["heading"]=yaw,["actor"]=0,["prop"]=-1,["side"]=0,["rolling"]=false
            };

            var rig=new StallCatRig(scene,owned);
            var pops=new Teleports(rig);
            for (int frame=0;frame<=route.Period*hz;frame++)
            {
                float time=frame*dt;
                rig.Animate(route.Sample(time),time,dt,null,0,0,true);
                pops.Sample(time);
            }
            Limit("indoor route at 600 Hz",pops);

            // A stroke takes over immediately, even at the peak of a
            // flinch, sniff or shake. Check both the muzzle and the paws.
            rig=new StallCatRig(scene,owned);
            foreach (var (kind,cut) in new[] {
                (Reaction.Rush,.19f), (Reaction.Snow,.46f), (Reaction.Snow,1.04f),
                (Reaction.Visitor,.46f), (Reaction.Scent,.57f), (Reaction.Scent,1.09f), (Reaction.Track,.45f)
            })
            {
                var stop=route.Sample(17.2);
                var guest=stop.At+Quaternion.Euler(0,stop.Yaw,0)*new Vector3(.14f,.43f,.64f);
                int contact=Mathf.RoundToInt(cut*hz);
                int raisedPaw=kind==Reaction.Rush ? 1 : kind==Reaction.Snow && cut>1 ? 0 : -1;
                pops=new Teleports(rig);
                for (int frame=-hz;frame<=contact+hz/5;frame++)
                {
                    float time=frame*dt;
                    bool stroke=frame>=contact;
                    var response=stroke ? new StallCatReaction(Reaction.Stroke,time-cut) :
                        frame>=0 ? new StallCatReaction(kind,time) : default;
                    rig.Animate(stop,time+2,dt,guest,stroke ? 1 : 0,0,true,response:response);
                    if (frame>=0) pops.Sample(time);
                    if (raisedPaw<0) continue;
                    float height=rig.PawAt(raisedPaw).y-stop.At.y-.026f*StallCatRig.Scale;
                    if (frame==contact-1 && height<.05f || frame==contact+hz/5 && height>.001f)
                        throw new Exception($"{kind} paw at {time:F3} s, height {height:F4} m");
                }
                Limit($"stroke interrupts {kind} at {cut:F2} s",pops);
            }

            // A visitor pets the kitten at the apex of a pounce. Attention
            // changes from the ball to the face as the room pauses the path.
            rig=new StallCatRig(scene,owned);
            pops=new Teleports(rig);
            var snowFeet=new StallCatGait();
            var springPaws=Paws(rig);
            for (int frame=0;frame<4*hz;frame++)
            {
                float time=frame*dt;
                float age=time-.395f;
                bool stroke=age>=0 && age<2.4f;
                var p=new StallCatRoute.Pose {
                    Act=StallCatRoute.Activity.Look,At=Vector3.up*.016f,
                    Elapsed=time-Mathf.Clamp(age,0,2.4f),Mode=StallCatRoam.Intent.Pounce
                };
                snowFeet.Apply(ref p,dt);
                Vector3 target=stroke ? new Vector3(-.5f,.64f,.62f) : new Vector3(0,.126f,.402f);
                rig.Animate(p,time,dt,target,stroke ? 1 : 0,0,true,
                    response:stroke ? new StallCatReaction(Reaction.Stroke,age) : default);
                pops.Sample(time);
                if (frame==236 && Lowest(springPaws,p)<.01f) throw new Exception("Pounce never left the snow");
                if (age>.18f && Lowest(springPaws,p)>.001f) throw new Exception($"Pounce hovered or repeated at {time}");
                if (age>1 && age<2 && Vector3.Dot(rig.Head.forward,Vector3.up)<.08f)
                    throw new Exception("Pounce kept watching the snow through a stroke");
            }
            Limit("stroke at the apex of a snowball pounce",pops);

            // The planner and the room both start roaming part-way through
            // the indoor sniff, at its paw's furthest reach.
            rig=new StallCatRig(scene,owned);
            pops=new Teleports(rig);
            var local=new StallCatRoam();
            for (int frame=0;frame<2040;frame++)
            {
                double time=10.8+frame/(double)hz;
                var p=local.Local(route,time,dt,null,Vector3.forward,Vector3.zero,true);
                rig.Animate(p,(float)time,dt,null,0,0,true);
                pops.Sample(time);
            }
            Limit("planner leaves the apron sniff",pops);

            rig=new StallCatRig(scene,owned);
            pops=new Teleports(rig);
            var shared=new StallCatRoam();
            var opening=Still("Sniff",729,100,-1.93f,-1.97f,125);
            const double house=3;
            StallCatRoute.Pose pose=default;
            for (int frame=0;frame<1500;frame++)
            {
                double time=13.9+frame/(double)hz;
                bool indoors=time*50<729;
                float before=pose.Elapsed;
                pose=indoors ? shared.Indoor(route,time-house,dt,true) : shared.Sample(opening,time,dt,pose,true,route,house);
                if (frame>0 && Mathf.Abs(pose.Elapsed-before-dt)>.5f*dt)
                    throw new Exception($"Apron sniff restarted at {time} s, from {before} to {pose.Elapsed}");
                if (!indoors && pose.PathAge<.35f && pose.Elapsed<.98f) throw new Exception("Opening plan lost the indoor sniff");
                rig.Animate(pose,(float)time,dt,null,0,0,true);
                pops.Sample(time);
            }
            Limit("room plan leaves the apron sniff",pops);

            // First visible frame midway through a stroke, then a change
            // of location. There is no earlier stride to step home from.
            rig=new StallCatRig(scene,owned);
            foreach (var stop in new[]{route.Sample(17),route.Sample(40)})
            {
                var stroke=new StallCatReaction(Reaction.Stroke,1.3f);
                rig.Animate(stop,1.3f,1/60f,null,1,0,true,response:stroke);
                float floor=Lowest(Paws(rig),stop);
                if (!(Mathf.Abs(floor)<.001f && rig.Head.position.y-stop.At.y>.17f))
                    throw new Exception($"Invalid pose on joining a stroke at {stop.At}");
            }
            Debug.Log("PASS first pose during a stroke and relocation without prior paw contacts");

            // Yarn and strokes on open snow, where a sit follows its plan.
            var sit=Still("Rest",0,400,-.88f,-4.74f,142);
            foreach (bool yarn in new[]{true,false})
            {
                rig=new StallCatRig(scene,owned);
                pops=new Teleports(rig);
                var paws=Paws(rig);
                var roam=new StallCatRoam();
                float length=yarn ? StallCatReaction.Duration : 2.4f, hover=0;
                pose=default;
                for (int frame=0;frame<(3.4f+length)*hz;frame++)
                {
                    float time=frame*dt;
                    bool busy=time>=2 && time<2+length;
                    pose=roam.Sample(sit,Math.Min(time,2)+Math.Max(0,time-2-length),dt,pose,frame>0);
                    var response=busy ? new StallCatReaction(yarn ? StallCatReaction.Kind.Play : StallCatReaction.Kind.Stroke,time-2,false) : default;
                    rig.Animate(pose,time,dt,null,busy && !yarn ? 1 : 0,0,true,0,0,response);
                    pops.Sample(time);
                    if (time>=2) hover=Mathf.Max(hover,Lowest(paws,pose));
                }
                if (!yarn && hover>.001f) throw new Exception($"A stroke lifted all four paws {hover*1000:F1} mm off the snow");
                Limit(yarn ? "yarn during an outdoor sit" : "stroke during an outdoor sit",pops);
            }

            // A visitor calls the cat away at the height of a scoop, and
            // rushes a sitting cat just before its plan changes.
            foreach (string mode in new[]{"Sniff","Rest"})
            {
                rig=new StallCatRig(scene,owned);
                pops=new Teleports(rig);
                var roam=new StallCatRoam();
                var idle=Still(mode,0,200,-.88f,-4.74f,142);
                int cut=mode=="Sniff" ? 49 : 67;
                var away=new JObject {
                    ["mode"]="Follow",["start"]=cut,["span"]=118,["turn"]=19,["from"]=new JArray(-.88f,-4.74f),
                    ["to"]=new JArray(.3f,-3.9f),["yaw"]=142,["heading"]=54.55f,["actor"]=1,["prop"]=-1,["side"]=0,["rolling"]=false
                };
                pose=default;
                for (int frame=0;frame<3*hz;frame++)
                {
                    float time=frame*dt;
                    pose=roam.Sample(time*50<cut ? idle : away,time,dt,pose,frame>0);
                    var startled=mode=="Rest" && time>=1.1f && time*50<cut ? new StallCatReaction(StallCatReaction.Kind.Rush,time-1.1f) : default;
                    rig.Animate(pose,time,dt,null,0,0,true,0,0,startled);
                    pops.Sample(time);
                }
                Limit($"visitor interrupts an outdoor {mode.ToLower()}",pops);
            }

            // A stroke part-way through an outdoor walk. The gait finishes
            // the stride and steps the paws home, one at a time.
            rig=new StallCatRig(scene,owned);
            pops=new Teleports(rig);
            var feet=Paws(rig);
            var held=new Vector3[4];
            var trail=new Vector3[4];
            float lifted=0, slid=0, raised=0;
            {
                var roam=new StallCatRoam();
                var walk=new JObject {
                    ["mode"]="Explore",["start"]=0,["span"]=210,["turn"]=0,["from"]=new JArray(-2.15f,-2.72f),
                    ["to"]=new JArray(.01f,-2.72f),["yaw"]=90,["heading"]=90,["actor"]=0,["prop"]=-1,["side"]=0,["rolling"]=false
                };
                pose=default;
                for (int frame=0;frame<5.6f*hz;frame++)
                {
                    float time=frame*dt;
                    bool stroke=time>=1.7f && time<=4.1f;
                    pose=roam.Sample(walk,Math.Min(time,1.7f)+Math.Max(0,time-4.1f),dt,pose,frame>0);
                    rig.Animate(pose,time,dt,null,stroke ? 1 : 0,0,true,0,0,
                        stroke ? new StallCatReaction(StallCatReaction.Kind.Stroke,time-1.7f,false) : default);
                    pops.Sample(time);
                    if (time>=1.7f) lifted=Mathf.Max(lifted,Lowest(feet,pose));
                    if (time>=2.5f && stroke)
                        for (int i=2;i<4;i++) raised=Mathf.Max(raised,feet[i].position.y-pose.At.y-.026f*StallCatRig.Scale);
                    for (int i=0;i<4;i++)
                    {
                        Vector3 at=feet[i].position;
                        bool down=Mathf.Abs(at.y-pose.At.y-.026f*StallCatRig.Scale)<.00008f;
                        if (stroke && down) slid=Mathf.Max(slid,Vector3.ProjectOnPlane(at-held[i],Vector3.up).magnitude);
                        if (!stroke || !down) held[i]=at;
                    }
                }
                if (lifted>.002f || slid>.001f)
                    throw new Exception($"Stroke on a walk outdoors lifted every paw {lifted*1000:F1} mm, slid a planted paw {slid*1000:F1} mm");
                if (raised>.001f) throw new Exception($"A hind paw stayed {raised*1000:F1} mm in the air through a stroke outdoors");
                Limit("stroke during an outdoor walk",pops);
            }

            // The planner's own gait keeps stepping under a stroke and has
            // the paws home before the walk resumes.
            // At 60 Hz the body covers a centimetre between two frames.
            foreach (int rate in new[]{hz,60})
            {
                rig=new StallCatRig(scene,owned);
                pops=new Teleports(rig);
                feet=Paws(rig);
                lifted=0;
                var planner=new StallCatRoam();
                var visitor=new Vector3(-1.25f,.8f,-3.17f);
                float at=0, step=1f/rate;
                bool walking=false;
                pose=default;
                for (int frame=0;frame<5*rate;frame++)
                {
                    float time=frame*step;
                    bool stroke=time>=1.2f && time<=3.6f;
                    planner.BeginWalkers();
                    planner.Walker(visitor);
                    pose=planner.Local(route,11.2+Math.Min(time,1.2f)+Math.Max(0,time-3.6f),step,visitor,Vector3.right,Vector3.zero,true,stroke,3);
                    if (!stroke && time<1.2f) walking=pose.Walk>.5f;
                    rig.Animate(pose,time,step,visitor+Vector3.up*.3f,stroke ? 1 : 0,0,true,0,0,
                        stroke ? new StallCatReaction(StallCatReaction.Kind.Stroke,time-1.2f,false) : default);
                    pops.Sample(time);
                    // A trot has its own short flight later on.
                    if (time>=1.2f && time<4.2f && Lowest(feet,pose)>lifted)
                    {
                        lifted=Lowest(feet,pose);
                        at=time;
                    }
                }
                if (!walking) throw new Exception("The planner's cat was not walking when stroked");
                if (lifted>.002f)
                    throw new Exception($"Stroke on the planner's walk at {rate} Hz lifted every paw {lifted*1000:F1} mm at {at:F2} s");
                if (rate==hz) Limit("stroke while the planner walks",pops);
                else Debug.Log($"PASS stroke while the planner walks at {rate} Hz, a paw down throughout");
            }

            // A stroke part-way through an indoor walk.
            rig=new StallCatRig(scene,owned);
            pops=new Teleports(rig);
            feet=Paws(rig);
            lifted=slid=raised=0;
            var low=new float[4];
            float usual=0, skim=0;
            for (int frame=0;frame<4.6f*hz;frame++)
            {
                float time=frame*dt;
                bool stroke=time>=1 && time<=3.4f;
                var p=route.Sample(12.6+Math.Min(time,1)+Math.Max(0,time-3.4f));
                rig.Animate(p,time,dt,null,stroke ? 1 : 0,0,true,0,0,
                    stroke ? new StallCatReaction(StallCatReaction.Kind.Stroke,time-1,false) : default);
                pops.Sample(time);
                if (time>=1) lifted=Mathf.Max(lifted,Lowest(feet,p));
                if (time>=1.8f && stroke)
                    for (int i=2;i<4;i++) raised=Mathf.Max(raised,feet[i].position.y-p.At.y-.026f*StallCatRig.Scale);
                for (int i=0;i<4;i++)
                {
                    Vector3 at=feet[i].position;
                    bool down=Mathf.Abs(at.y-p.At.y-.026f*StallCatRig.Scale)<.00024f;
                    if (stroke && time>1.5f && down) slid=Mathf.Max(slid,Vector3.ProjectOnPlane(at-held[i],Vector3.up).magnitude);
                    if (!stroke || time<=1.5f || !down) held[i]=at;
                    // Distance covered within 3 mm of the floor, in an
                    // ordinary step and in the one that resumes the walk.
                    bool near=at.y-p.At.y-.026f*StallCatRig.Scale<.003f;
                    low[i]=near && frame>0 && !stroke ? low[i]+Vector3.ProjectOnPlane(at-trail[i],Vector3.up).magnitude : 0;
                    if (time<1) usual=Mathf.Max(usual,low[i]);
                    else skim=Mathf.Max(skim,low[i]);
                    trail[i]=at;
                }
            }
            // A landing paw and a lifting one cross about 1 mm up.
            if (lifted>.002f || slid>.001f)
                throw new Exception($"Stroke mid-walk lifted every paw {lifted*1000:F1} mm, slid a planted paw {slid*1000:F1} mm");
            if (raised>.001f) throw new Exception($"A hind paw stayed {raised*1000:F1} mm in the air through a stroke indoors");
            if (skim>2*usual)
                throw new Exception($"A paw skimmed {skim*1000:F0} mm of floor after a stroke, against {usual*1000:F0} mm in a step");
            Limit($"stroke during an indoor walk, resuming step {skim*1000:F0} mm near the floor against {usual*1000:F0} mm",pops);
        }

        static void CheckTreat(Transform scene,List<Object> owned,StallCatRoute route)
        {
            var rig=new StallCatRig(scene,owned);
            var biscuit=rig.Head.Find("Fish biscuit");
            var jaw=rig.Head.Find("Jaw");
            var pose=route.Sample(17.2);
            foreach (int fps in new[]{30,60,120})
            {
                var cues=new StallCatCues();
                int bites=0, hearts=0;
                bool open=false;
                float remaining=1;
                for (int frame=0; frame<=2.4f*fps; frame++)
                {
                    float age=frame/(float)fps;
                    var response=new StallCatReaction(Reaction.Treat,age,true);
                    rig.Animate(pose,17.2f+age,1f/fps,null,1,0,true,response:response);
                    cues.Step(pose,17.2,17.2f+age,true,true,true,false,false,response);
                    if (cues.Heart) hearts++;
                    bool eating=biscuit.gameObject.activeSelf;
                    if (eating!=(age<1.68f)) throw new Exception("Biscuit visibility at "+age);
                    if (age>.2f && eating)
                    {
                        if (biscuit.localScale.x>remaining+.001f) throw new Exception("Biscuit grew during a bite");
                        remaining=biscuit.localScale.x;
                    }
                    bool next=Quaternion.Angle(jaw.localRotation,Quaternion.identity)>7;
                    if (next && !open) bites++;
                    open=next;
                }
                if (bites!=3 || hearts!=1 || remaining>.01f)
                    throw new Exception($"Treat at {fps} fps: {bites} bites, {hearts} hearts, {remaining} left");
            }
            Debug.Log("PASS three bites, one heart and no biscuit left at 30, 60 and 120 fps");
        }

        static void CheckGestures(Transform scene,List<Object> owned,StallCatRoute route)
        {
            var rig=new StallCatRig(scene,owned);
            var skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
            Transform Bone(string name) => Array.Find(skin.bones,b=>b.name==name);
            var paws=new[]{Bone("Paw0"),Bone("Paw1"),Bone("Paw2"),Bone("Paw3")};
            var mouth=Bone("Mouth");
            var sit=route.Sample(17.2);
            foreach (int fps in new[]{30,60,120})
            foreach (int side in new[]{-1,1})
            {
                float dt=1f/fps;
                var near=sit.At+Quaternion.Euler(0,sit.Yaw,0)*new Vector3(.08f*side,.13f,.36f);
                foreach(var kind in new[]{Reaction.Gift,Reaction.Flakes})
                {
                    float lift=0, support=0;
                    int chosen=side<0 ? 0 : 1;
                    for(int frame=0;frame<=fps*2;frame++)
                    {
                        float age=frame*dt;
                        // Interrupt the gesture near full extension.
                        var response=age<(kind==Reaction.Gift?.55f:.92f) ?
                            new StallCatReaction(kind,age,side:side) : default;
                        rig.Animate(sit,age,dt,near,0,0,true,response:response);
                        float ground=sit.At.y+.026f*StallCatRig.Scale;
                        lift=Mathf.Max(lift,paws[chosen].position.y-ground);
                        support=Mathf.Max(support,Mathf.Abs(paws[1-chosen].position.y-ground));
                    }
                    if (!(lift>(kind==Reaction.Gift?.06f:.135f) && support<.001f &&
                        paws[chosen].position.y-sit.At.y<.023f))
                        throw new Exception($"{kind} paw on side {side} at {fps} fps, lift {lift}, support error {support}");
                }
                var ear=Bone(side<0 ? "Ear0" : "Ear1");
                // Hold the gaze fixed and sample between idle twitches. The
                // near ear leads the head, which then tilts towards the sound.
                var farEar=Bone(side<0 ? "Ear1" : "Ear0");
                var nearStart=ear.localRotation;
                var farStart=farEar.localRotation;
                for(int frame=0;frame<=fps/2;frame++)
                {
                    float age=frame*dt;
                    var listen=new StallCatReaction(Reaction.Listen,age,side:side);
                    rig.Animate(sit,1+age,dt,near,0,0,true,response:listen);
                    float tilt=-side*Mathf.DeltaAngle(0,rig.Head.localEulerAngles.z);
                    if (frame==fps/6 && (Quaternion.Angle(nearStart,ear.localRotation)<16 ||
                        Quaternion.Angle(farStart,farEar.localRotation)>6 || Mathf.Abs(tilt)>9))
                        throw new Exception($"Chime ear lead on side {side} at {fps} fps");
                    if (frame==fps*2/5 && tilt<15)
                        throw new Exception($"Chime tilt {tilt} on side {side} at {fps} fps");
                }
                // Both eyes close against a boot. As the cheek passes it,
                // the eyelid away from the contact opens first.
                var rub=sit;
                rub.Mode=StallCatRoam.Intent.Rub;
                rub.Side=side;
                float release=0;
                for(int frame=0;frame<=fps;frame++)
                {
                    rub.Progress=frame*dt;
                    rig.Animate(rub,4+rub.Progress,dt,null,0,0,true);
                    float left=skin.GetBlendShapeWeight(0), right=skin.GetBlendShapeWeight(1);
                    if (frame==fps/2 && Mathf.Min(left,right)<98)
                        throw new Exception($"Cheek contact left an eye open at {fps} fps");
                    if (frame>fps/2) release=Mathf.Max(release,side*(right-left));
                }
                if (release<3) throw new Exception($"Cheek release {release} on side {side} at {fps} fps");
                // The guest moves across the muzzle after contact. The
                // kitten should finish the original lean before swapping.
                for (int frame=0;frame<=fps;frame++)
                {
                    float age=frame*dt;
                    var hand=sit.At+Quaternion.Euler(0,sit.Yaw,0)*new Vector3((age<.25f?.3f:-.3f)*side,.55f,.78f);
                    rig.Animate(sit,5+age,dt,hand,1,0,true,response:new StallCatReaction(Reaction.Stroke,age,true));
                    if (frame==fps/2 && -side*Mathf.DeltaAngle(0,rig.Head.localEulerAngles.z)<21)
                        throw new Exception($"Changed cheeks during the stroke on side {side} at {fps} fps");
                }
                var nap=route.Sample(3);
                // Enter from the blanket landing so the prior gift loses
                // attention and both eyes close before the chime sounds.
                for(int frame=0;frame<3*fps;frame++)
                    rig.Animate(route.Sample(frame*dt),frame*dt,dt,null,0,0,true);
                var before=ear.localRotation;
                float swivel=0;
                for(int frame=0;frame<fps;frame++)
                {
                    var stir=new StallCatReaction(Reaction.Stir,frame*dt,side:side);
                    rig.Animate(nap,3+frame*dt,dt,null,0,0,true,response:stir);
                    swivel=Mathf.Max(swivel,Quaternion.Angle(before,ear.localRotation));
                    if (mouth.position.y-nap.At.y>.055f || skin.GetBlendShapeWeight(0)<98 || skin.GetBlendShapeWeight(1)<98)
                        throw new Exception("Chime woke the curled cat");
                }
                if (!(swivel>12)) throw new Exception("Chime did not turn the near ear");
            }
            var g=new StallCatGesture();
            var nearLight=new Vector3(.09f,.31f,.43f);
            g.Step(new StallCatReaction(Reaction.Gift,.55f),Vector3.forward*2,1,0,.02f,true);
            if (g.Right!=Vector3.zero) throw new Exception("Reached for a distant gift");
            g.Step(new StallCatReaction(Reaction.Spark,.54f),nearLight,1,0,.02f,true);
            if (!(g.Chest.z<-.03f && g.Blink>.55f && g.Right==Vector3.zero)) throw new Exception("Near spark response");
            g.Step(new StallCatReaction(Reaction.Pop,.12f),nearLight,1,0,.02f,true);
            if (!(g.Chest.y<-.04f && g.Pin>.8f)) throw new Exception("Missing popper duck");
            g.Step(new StallCatReaction(Reaction.Nuzzle,.63f),nearLight,1,0,.02f,true);
            if (!(g.Head.z<-20 && g.Blink>.95f)) throw new Exception("Missing cheek offer");
            g.Step(new StallCatReaction(Reaction.Steam,.76f),nearLight,1,0,.02f,true);
            if (!(g.Jaw>.45f && g.Head.x>25 && g.Blink>.8f)) throw new Exception("Missing sneeze");
            Debug.Log("PASS spark recoil, popper duck, cheek offer, sneeze and distant gift restraint");
            Debug.Log("PASS mirrored gift and flake reaches, interrupted paw recovery, directional chimes, cheek release, strokes and sleeping ear response at 30/60/120 fps");
        }

        static void CheckNap(Transform scene,List<Object> owned,StallCatRoute route)
        {
            foreach (int fps in new[]{30,60,120})
            {
                var rig=new StallCatRig(scene,owned);
                var skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
                var paws=Array.FindAll(skin.bones,b=>b.name.StartsWith("Paw"));
                var mouth=Array.Find(skin.bones,b=>b.name=="Mouth");
                var tail=Array.Find(skin.bones,b=>b.name=="Tail11");
                var chest=rig.Head.parent;
                var guest=route.Sample(3).At+Vector3.back*1.5f;
                var planner=new StallCatRoam();
                float dt=1f/fps,low=1,high=0,hover=0,peak=0;
                // A quiet spectator watches the nap, then rushes towards
                // the blanket. The route skips to waking in a single tick.
                for(int i=0;i<=6*fps;i++)
                {
                    float t=i*dt;
                    bool rush=i>=5*fps;
                    var p=planner.Local(route,i/(double)fps,dt,guest,Vector3.forward,
                        rush ? Vector3.forward*2 : Vector3.zero,true);
                    if ((!rush && Mathf.Abs(p.Elapsed-t)>.001f) || (i==5*fps && p.Elapsed<8))
                        throw new Exception($"Incorrect wake time {p.Elapsed} at {t}");
                    var before=rig.Head.rotation;
                    rig.Animate(p,t,dt,rush ? guest : (Vector3?)null,0,0,true);
                    float lowest=1;
                    foreach (var paw in paws) lowest=Mathf.Min(lowest,paw.position.y-p.At.y);
                    hover=Mathf.Max(hover,lowest-.026f*StallCatRig.Scale);
                    if (rush) peak=Mathf.Max(peak,Quaternion.Angle(before,rig.Head.rotation)*fps);
                    if (t<2.5f || rush) continue;
                    low=Mathf.Min(low,chest.position.y);
                    high=Mathf.Max(high,chest.position.y);
                    float chin=mouth.position.y-p.At.y;
                    if (!(chin>.025f && chin<.055f && Vector3.Distance(mouth.position,tail.position)<.064f &&
                          skin.GetBlendShapeWeight(0)>98 && skin.GetBlendShapeWeight(1)>98))
                        throw new Exception($"Blanket curl lost at {t} s");
                }
                if (!(high-low>.004f && hover<.001f && peak<370 && rig.Head.position.y-rig.Root.position.y>.19f))
                    throw new Exception($"Nap at {fps} fps, breath {high-low}, hover {hover}, wake speed {peak}");
                Debug.Log($"PASS {fps} fps blanket curl, chest travel {(high-low)*1000:F1} mm, hover {hover*1000:F2} mm, interrupted wake {peak:F0} deg/s");
            }
        }

        static void CheckScarf(Transform scene,List<Object> owned,StallCatRoute route)
        {
            var rig=new StallCatRig(scene,owned);
            var skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
            var bones=skin.bones;
            var scarf=Array.Find(bones,b=>b.name=="Scarf");
            var hem=Array.Find(bones,b=>b.name=="ScarfHem");
            var fringe=Array.Find(bones,b=>b.name=="Fringe");
            var chest=scarf.parent;
            var mesh=new Mesh();
            owned.Add(mesh);
            var points=new List<Vector3>();
            skin.BakeMesh(mesh,true);
            mesh.GetVertices(points);
            var src=new StaticGltf("Grounds.StallCat.glb");
            var weights=src.SkinWeights(src.Document["meshes"][0]["primitives"][0]["attributes"]);
            var coat=new List<int>();
            int tip=-1;
            bool Cloth(int i) => bones[i]==fringe || bones[i]==hem || bones[i]==scarf;
            for (int i=0;i<weights.Length;i++)
            {
                var w=weights[i];
                bool cloth=Cloth(w.boneIndex0);
                if (w.weight1>0 && Cloth(w.boneIndex1)!=cloth || w.weight2>0 && Cloth(w.boneIndex2)!=cloth
                    || w.weight3>0 && Cloth(w.boneIndex3)!=cloth)
                    throw new Exception($"Scarf and coat share weights at vertex {i}");
                if (!cloth) coat.Add(i);
                else if (tip<0 || points[i].y<points[tip].y) tip=i;
            }
            if (tip<0 || bones[weights[tip].boneIndex0]!=fringe) throw new Exception("Missing scarf tassels");
            float gap=1, lag=0, travel=0;
            Vector3 start=default;
            for (int frame=0;frame<=300;frame++)
            {
                float time=11+frame/60f;
                rig.Animate(route.Sample(time),time,1/60f,null,0,0,true);
                if (frame%6!=0) continue;
                skin.BakeMesh(mesh,true);
                mesh.GetVertices(points);
                Vector3 end=chest.InverseTransformPoint(rig.Root.TransformPoint(points[tip]));
                if (frame==0) start=end;
                travel=Mathf.Max(travel,Vector3.Distance(end,start)*StallCatRig.Scale);
                lag=Mathf.Max(lag,Quaternion.Angle(hem.localRotation,Quaternion.identity));
                foreach (int i in coat) gap=Mathf.Min(gap,(points[i]-points[tip]).sqrMagnitude);
            }
            gap=Mathf.Sqrt(gap)*StallCatRig.Scale;
            if (!(gap>.01f && travel>.012f && lag>3))
                throw new Exception($"Scarf tip gap {gap}, travel {travel}, hem bend {lag}");
            Debug.Log($"PASS free scarf, walking tip to nearest coat vertex {gap*1000:F1} mm, relative travel {travel*1000:F1} mm, hem bend {lag:F1} degrees");
        }

        static void CheckTracks(Transform scene,List<Object> owned,StallCatRoute route)
        {
            var rig=new StallCatRig(scene,owned);
            var cues=new StallCatCues();
            var tracks=new StallCatTracks(scene,Shader.Find("Sprites/Default"),owned);
            var layer=scene.Find("Tabby tracks").gameObject;
            var mesh=layer.GetComponent<MeshFilter>().sharedMesh;
            void Step(double clock)
            {
                var p=route.Sample(clock);
                cues.Step(p,clock,(float)clock,false,false,false,false,false);
                rig.Animate(p,(float)clock,1/60f,null,0,0,true);
                tracks.Step(rig,cues);
            }
            Step(3);
            if (layer.activeSelf) throw new Exception("Tracks on the blanket");
            for (int i=0;i<120;i++) Step(12.5+i/60.0);
            var print=mesh.vertices[0];
            byte alpha=mesh.colors32[0].a;
            if (!layer.activeSelf || alpha==0 || Mathf.Abs(print.y-.020f)>.0001f)
                throw new Exception("Missing track on the apron");
            // The renderer skips a mesh whose bounds are out of the picture.
            foreach (var corner in mesh.vertices)
                if (Mathf.Abs(corner.x-mesh.bounds.center.x)>.5f*mesh.bounds.size.x || Mathf.Abs(corner.z-mesh.bounds.center.z)>.5f*mesh.bounds.size.z)
                    throw new Exception($"A shadow at {corner} lies outside the bounds of its mesh");
            for (int i=0;i<60;i++) Step(14.5+i/60.0);
            if (mesh.vertices[0]!=print || mesh.colors32[0].a>=alpha)
                throw new Exception("A print followed the cat or failed to fade");
            Step(22);
            if (layer.activeSelf) throw new Exception("Stale tracks under the counter");
            Step(13);
            tracks.Clear();
            if (layer.activeSelf) throw new Exception("Hidden stall left a shadow");
            Debug.Log("PASS stationary prints, fading and clearing, no tracks on blanket or counter");
        }

        static void CheckEffects(StallCatRoute route)
        {
            var cues=new StallCatCues();
            int prints=0, hearts=0, hits=0;
            for (int frame=0;frame<route.Period*60;frame++)
            {
                double t=frame/60.0;
                var p=route.Sample(t);
                cues.Step(p,t,(float)t,false,false,false,false,false);
                if (cues.SnowPaws==0) continue;
                if (p.Jumping || p.Inside || p.OnCounter || p.Act==StallCatRoute.Activity.Blanket)
                    throw new Exception($"Snow on the wrong surface at {t}");
                prints++;
            }
            var stop=route.Sample(17);
            cues.Hide();
            foreach (var kind in new[]{Reaction.Stroke,Reaction.Play,Reaction.Nuzzle})
            for (int frame=0;frame<252;frame++)
            {
                float age=frame/60f;
                cues.Step(stop,17,age,true,true,kind==Reaction.Stroke,false,false,new StallCatReaction(kind,age));
                if (cues.Heart) hearts++;
                if (cues.YarnHit) hits++;
            }
            cues.Hide();
            cues.Step(stop,17,1,true,true,false,false,false,new StallCatReaction(Reaction.Play,1));
            if (prints<8 || hearts!=2 || hits!=3 || cues.YarnHit || cues.Heart || cues.SnowPaws!=0)
                throw new Exception($"Unexpected effect counts {prints}/{hearts}/{hits} or stale cue on rejoin");
            Debug.Log($"PASS {prints} snow contacts, one heart per stroke and nuzzle, three yarn hits and no replay on rejoin");

            // Both paws on a diagonal leave prints. Only the audio shares a cooldown.
            var steps=new StallCatCues();
            int sounds=0;
            steps.Play=(sound,gain)=>sounds++;
            var trot=new StallCatRoute.Pose {
                Act=StallCatRoute.Activity.Look, Gait=new StallCatGait(), Walk=1
            };
            void Land(int mask,float t)
            {
                trot.Stride+=.1f;
                trot.Falls=mask;
                steps.Step(trot,t,t,false,false,false,false,false);
            }
            Land(0,0);
            Land(9,.02f);
            if (steps.SnowPaws!=9 || steps.SnowLanding || sounds!=1)
                throw new Exception("Diagonal footfalls must share one sound and keep both prints");
            Land(4,.04f);
            if (steps.SnowPaws!=4 || sounds!=1) throw new Exception("A quiet footfall lost its print");
            Land(3,.10f);
            if (steps.SnowPaws!=3 || steps.SnowLanding || sounds!=2)
                throw new Exception("A pair of front prints counted as a jump");
            trot.Jumping=true;
            Land(0,.12f);
            trot.Jumping=false;
            Land(0,.14f);
            if (!steps.SnowLanding || steps.SnowPaws!=3) throw new Exception("Missing landing powder");
            Land(0,.16f);
            if (steps.SnowLanding || steps.SnowPaws!=0) throw new Exception("Landing powder repeated");

            var play=new StallCatCues();
            int greetings=0, chirps=0;
            play.Play=(sound,gain)=>{
                if (sound==StallCatCues.Sound.Hi) greetings++;
                if (sound==StallCatCues.Sound.Chirp) chirps++;
            };
            for (int frame=0;frame<252;frame++)
            {
                float age=frame/60f;
                play.Step(stop,17,age,age>=1.5f,true,false,false,false,new StallCatReaction(Reaction.Play,age));
            }
            if (greetings!=0 || chirps!=1) throw new Exception("A visitor interrupted the yarn chirp");
            Debug.Log("PASS paired prints, landing powder and uninterrupted yarn chirp");
        }

        // The two halves do not depend on each other.
        public static void Run() { Movement(); Habits(); Poses(); }

        public static void Movement()
        {
            CheckPlayback();
            CheckSharedSteps();
            var scene = new GameObject("Motion check");
            var owned = new List<Object>();
            try
            {
                var rig = new StallCatRig(scene.transform, owned);
                var proportions=new Proportions(rig,owned);
                var route = new StallCatRoute();
                if (!route.Sample(23).AtCounterCentre || !route.Sample(40).AtCounterCentre ||
                    route.Sample(43).AtCounterCentre || route.Sample(47).AtCounterCentre)
                    throw new Exception("Yarn access differs from the room's centre stop");
                Debug.Log("PASS counter play at both centre stops, excluding travel and the bell");
                var lateGreet=new StallCatRoam().Indoor(route,19.38,.02f,true);
                if (Mathf.Abs(Mathf.DeltaAngle(lateGreet.Yaw,lateGreet.ExitYaw))>.1f || lateGreet.Rest>0)
                    throw new Exception("A new arrival saw the cat turn away from the counter");
                Debug.Log("PASS late join faces the counter before jumping");
                var bones = rig.Root.GetComponent<SkinnedMeshRenderer>().bones;
                var paws = Array.ConvertAll(new[] { "Paw0", "Paw1", "Paw2", "Paw3" },
                    name => Array.Find(bones, joint => joint.name == name));
                var previous = new Vector3[4];
                var planted = new bool[4];
                int lastMode = 0;
                var sum = new double[3];
                var samples = new int[3];
                const int hz = 120;
                float separation = float.PositiveInfinity;
                for (int frame = 0; frame <= Math.Ceiling(route.Period * hz); frame++)
                {
                    float time = frame / (float)hz;
                    var p = route.Sample(time);
                    rig.Animate(p, time, 1f/hz, null, 0, 0, true);
                    proportions.Check();
                    int mode = p.Walk > .003f ? 1 : Mathf.Abs(p.Turn) > .003f ? 2 : 0;
                    float ground = p.At.y + .026f * StallCatRig.Scale;
                    for (int i = 0; i < paws.Length; i++)
                    {
                        Vector3 at = paws[i].position;
                        bool onFloor = !p.Jumping && Mathf.Abs(at.y - ground) < .00024f;
                        if (mode != 0 && lastMode == mode && planted[i] && onFloor)
                        {
                            sum[mode] += Vector3.Distance(previous[i], at) * hz;
                            samples[mode]++;
                        }
                        if (mode == 1 && i < 2)
                            separation = Mathf.Min(separation, Vector3.Distance(at, paws[i+2].position));
                        previous[i] = at;
                        planted[i] = onFloor;
                    }
                    lastMode = mode;
                }
                for (int i = 1; i <= 2; i++)
                {
                    double slip = sum[i] / samples[i];
                    string name = i == 1 ? "walk" : "turn";
                    if (samples[i] < 1000 || !(slip < .005))
                        throw new Exception($"Check {name} contacts. {samples[i]} samples, mean drift {slip} m/s");
                    Debug.Log($"PASS {name} paw drift {1000*slip:F2} mm/s over {samples[i]} grounded samples");
                }
                if (!(separation > .068f)) throw new Exception($"Same-side fore and hind paws too close at {separation} m");
                Debug.Log($"PASS minimum walking paw separation {separation*1000:F1} mm");
                var yarn = Array.Find(bones, joint => joint.name == "Yarn");
                foreach (bool mirrored in new[] { false, true })
                {
                    int first = mirrored ? 0 : 1;
                    void Contact(float age, int paw)
                    {
                        var play = new StallCatReaction(StallCatReaction.Kind.Play,age,mirrored);
                        rig.Animate(route.Sample(17.5),age,1f/hz,null,0,0,true,0,0,play);
                        float gap = Vector3.Distance(paws[paw].position,yarn.position);
                        // Distance between pivots, allowing for the paw pad and the 35 mm ball.
                        if (!(gap>.035f && gap<.068f)) throw new Exception($"Yarn contact at {age}s missed ({gap} m)");
                    }
                    Contact(StallCatReaction.First,first);
                    Contact(StallCatReaction.Second,1-first);
                    Contact(StallCatReaction.Catch,first);
                    // The strand at the bottom rolls up off the ground.
                    // Measure only its horizontal slip over this short arc.
                    var a=new StallCatReaction(Reaction.Play,0,mirrored).Ball(out var spin,out _);
                    for (int frame=1;frame<=hz*4;frame++)
                    {
                        float age=frame/(float)hz;
                        var b=new StallCatReaction(Reaction.Play,age,mirrored).Ball(out var next,out _);
                        var shift=b-a;
                        var slip=Vector3.ProjectOnPlane(shift+(next*Quaternion.Inverse(spin)*Vector3.down)*.041f,Vector3.up);
                        if (slip.magnitude>.0001f || age>3.3f && age<StallCatReaction.Release && shift.magnitude>.00001f)
                            throw new Exception($"Yarn skidded or slipped from under a paw at {age}s");
                        a=b;
                        spin=next;
                    }
                }
                rig.Animate(route.Sample(18),18,1f/hz,null,0,0,true);
                if (yarn.localScale.x>.002f) throw new Exception("Yarn still visible after play");
                Debug.Log("PASS both swipes, catch and release in both play directions");

                var left=Array.Find(bones,b=>b.name=="Iris0");
                var right=Array.Find(bones,b=>b.name=="Iris1");
                Vector3 reference=left.localPosition;
                var skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
                float excursion=0, stagger=0;
                if (!right || skin.sharedMesh.blendShapeCount!=2) throw new Exception("Missing eye controls");
                var watch=route.Sample(39.5);
                for(int i=0;i<360;i++)
                {
                    float t=i/(float)hz;
                    var target=watch.At+new Vector3(.6f*Mathf.Sin(t*7),.43f,-.71f);
                    rig.Animate(watch,t,1f/hz,target,0,0,true);
                    excursion=Mathf.Max(excursion,Vector3.Distance(reference,left.localPosition));
                    stagger=Mathf.Max(stagger,Mathf.Abs(skin.GetBlendShapeWeight(0)-skin.GetBlendShapeWeight(1)));
                }
                if (excursion<.004f || stagger<1) throw new Exception($"Eye excursion {excursion}, lid offset {stagger}");
                Debug.Log("PASS independent gaze and staggered blink");

                // A second observer arrives mid-fixation with a fresh rig.
                var newcomer=new StallCatRig(scene.transform,owned);
                var otherSkin=newcomer.Root.GetComponent<SkinnedMeshRenderer>();
                var otherEye=Array.Find(otherSkin.bones,b=>b.name=="Iris0");
                float eyeGap=0,lidGap=0;
                for(int i=0;i<=360;i++)
                {
                    float t=3471+i/60f;
                    rig.Animate(watch,t,1f/60,null,0,0,true);
                    if (i<72 || i%2!=0) continue;
                    newcomer.Animate(watch,t,1f/30,null,0,0,true);
                    if (i<132) continue;
                    eyeGap=Mathf.Max(eyeGap,Vector3.Distance(left.localPosition,otherEye.localPosition));
                    lidGap=Mathf.Max(lidGap,Mathf.Abs(skin.GetBlendShapeWeight(0)-otherSkin.GetBlendShapeWeight(0)));
                }
                if (eyeGap>.00045f || lidGap>13) throw new Exception($"Late gaze differs by {eyeGap} m, lids by {lidGap} points");
                Debug.Log($"PASS late gaze at 30/60 fps within {eyeGap*1000:F2} mm, lids within {lidGap:F1} points");

                var cues = new StallCatCues();
                int greetings = 0;
                cues.Play = (sound, gain) =>
                {
                    if (sound == StallCatCues.Sound.Yawn) throw new Exception("Skipped yawn played on wake");
                    if (sound == StallCatCues.Sound.Hi) greetings++;
                };
                cues.Step(route.Sample(1.5), 1.5, 1.5f, false, false, false, false, false);
                cues.Step(route.Sample(8.9), 1.52, 1.52f, true, true, false, false, false);
                float voice = cues.Step(route.Sample(9.26), 1.54, 1.88f, true, true, false, false, false);
                if (greetings!=1 || voice<.5f) throw new Exception("Missing wake greeting or jaw motion");
                var outdoors = new StallCatRoute.Pose { Mode = StallCatRoam.Intent.Chase };
                cues.Step(outdoors, 2, 23, false, false, false, false, false);
                cues.Step(outdoors, 2.02, 23.02f, true, true, false, false, false);
                if (greetings!=1) throw new Exception("Greeted a visitor mid-chase");
                outdoors.Mode = StallCatRoam.Intent.Rest;
                outdoors.Elapsed = .81f;
                cues.Step(outdoors, 3, 24, true, true, false, false, false);
                outdoors.Elapsed = .83f;
                cues.Step(outdoors, 3.02, 24.02f, true, true, false, false, false);
                if (greetings!=2) throw new Exception("Missing greeting after settling");
                Debug.Log("PASS wake, vocal timing and deferred greeting");

                var g=new Vector3(-1.25f,.8f,-3.17f);
                foreach (int seed in new[]{0,1,2,3,4,5,6,7,8,9,10,11})
                {
                var local=Seeded(seed);
                local.Local(route,0,.02f,null,Vector3.right,Vector3.zero);
                bool followed=false, brushed=false, hunted=false, pounced=false;
                Array.Clear(planted,0,planted.Length);
                int contacts=0;
                float slide=0;
                string slid="";
                var ball=new Vector3(.26f,.1f,-3.75f);
                for(int i=0;i<450;i++)
                {
                    if(i>220) local.Rolling(7,ball,i<237 ? Vector3.left : Vector3.zero);
                    var p=local.Local(route,11.54+i*.02,.02f,g,Vector3.right,Vector3.zero);
                    followed|=p.Mode==StallCatRoam.Intent.Follow;
                    brushed|=p.Mode==StallCatRoam.Intent.Rub;
                    hunted|=p.Mode==StallCatRoam.Intent.Chase;
                    pounced|=p.Mode==StallCatRoam.Intent.Pounce;
                    rig.LegDistance=Vector3.ProjectOnPlane(g-p.At,Vector3.up).magnitude;
                    rig.Animate(p,i*.02f,.02f,local.Hunting?ball:g,0,0,true);
                    for(int j=0;j<4;j++)
                    {
                        Vector3 at=paws[j].position;
                        bool down=Mathf.Abs(at.y-p.At.y-.026f*StallCatRig.Scale)<.00024f;
                        if (down && planted[j])
                        {
                            contacts++;
                            float slip=Vector3.ProjectOnPlane(at-previous[j],Vector3.up).magnitude;
                            if (slip>slide) { slide=slip; slid=$"paw {j}, {p.Mode} {p.Act} at {i*.02f:F2} s"; }
                        }
                        previous[j]=at;
                        planted[j]=down;
                    }
                }
                if(contacts<300 || slide>.001f) throw new Exception($"Outdoor contacts {contacts}, slide {slide} m, {slid}, seed {seed}");
                if(!followed || !brushed || !hunted || !pounced) throw new Exception($"Standalone interaction sequence, seed {seed}");
                }
                Debug.Log("PASS standalone approach, cheek pass and snowball switch");

                // In a room without a cat field, the open-ground planner
                // still sees the two players and their physical snowballs.
                var legacy = new StallCatRoam();
                var spectator = new Vector3(.72f,0,-4.65f);
                var visitor = new Vector3(-1.34f,0,-3.07f);
                var motion = Vector3.zero;
                bool pass=false, resumed=false;
                int escaped=-1;
                for(int i=0; i<410; i++)
                {
                    if (escaped>=0 && i-escaped<80)
                    {
                        motion = Vector3.left*.56f;
                        visitor += motion*.02f;
                    }
                    else motion = Vector3.zero;
                    legacy.BeginWalkers();
                    legacy.Walker(spectator);
                    legacy.Walker(visitor);
                    var p=legacy.Local(route,route.Period*3+11.54+i*.02,.02f,visitor,Vector3.right,motion,true);
                    if (p.Mode==StallCatRoam.Intent.Rub && p.Progress>.3f && !pass)
                    {
                        pass=true;
                        escaped=i;
                    }
                    if (pass && p.Mode==StallCatRoam.Intent.Follow) resumed=true;
                    if (p.Mode==StallCatRoam.Intent.Rub && i-escaped>10 && pass)
                        throw new Exception("Rub continued after the visitor left");
                }
                if (!pass || !resumed) throw new Exception("Missed leg contact or follow after interruption");
                Debug.Log("PASS two-visitor legacy room, interrupted cheek pass and renewed pursuit");
                bool returning=false, arrived=false;
                float gateYaw=0, rotated=0, worstGateSlip=0;
                int gateContacts=0;
                for(int i=410;i<4000;i++)
                {
                    legacy.BeginWalkers();
                    legacy.Walker(visitor);
                    var p=legacy.Local(route,route.Period*3+11.54+i*.02,.02f,visitor,Vector3.right,Vector3.zero,true);
                    returning|=p.Mode==StallCatRoam.Intent.Home;
                    if (returning && p.Mode==StallCatRoam.Intent.Follow)
                        throw new Exception("Oscillated between home and follow");
                    if (!returning) continue;
                    rig.Animate(p,i*.02f,.02f,null,0,0,true);
                    float facing=rig.Root.localEulerAngles.y;
                    if (p.Mode==StallCatRoam.Intent.None)
                    {
                        if (p.Jumping) { arrived=true; break; }
                        rotated+=Mathf.Abs(Mathf.DeltaAngle(gateYaw,facing));
                    }
                    gateYaw=facing;
                    for (int k=0;k<4;k++)
                    {
                        var foot=paws[k].position;
                        bool down=Mathf.Abs(foot.y-p.At.y-.026f*StallCatRig.Scale)<.00024f;
                        if (p.Mode==StallCatRoam.Intent.None && down && planted[k])
                        {
                            var delta=foot-previous[k];
                            delta.y=0;
                            worstGateSlip=Mathf.Max(worstGateSlip,delta.magnitude);
                            gateContacts++;
                        }
                        previous[k]=foot;
                        planted[k]=down;
                    }
                }
                if (!arrived) throw new Exception("Return to the counter stalled");
                Debug.Log("PASS uninterrupted return to the counter with a visitor nearby");
                if (rotated>181 || gateContacts<90 || worstGateSlip>.001f)
                    throw new Exception($"Counter pivot {rotated} degrees, drift {worstGateSlip} m, contacts {gateContacts}");
                Debug.Log($"PASS counter pivot {rotated:F1} degrees, {gateContacts} contacts, max drift {worstGateSlip*1000:F3} mm");

                var tracking=new StallCatRoam();
                var watchingGuest=new Vector3(-1.93f,0,-2.47f);
                bool reachedBoot=false;
                for (int i=0;i<275;i++)
                {
                    tracking.BeginWalkers();
                    tracking.Walker(watchingGuest);
                    var gaze=Quaternion.Euler(0,i/17%2==0?7:-7,0)*Vector3.forward;
                    var p=tracking.Local(route,11.54+i*.02,.02f,watchingGuest,gaze,Vector3.zero,true);
                    if (p.Mode==StallCatRoam.Intent.Rub) { reachedBoot=true; break; }
                }
                if (!reachedBoot) throw new Exception("Camera tracking kept switching the target leg");
                Debug.Log("PASS stationary visitor turns to watch without restarting approach");
                CheckTreat(scene.transform,owned,route);
                CheckGestures(scene.transform,owned,route);
                CheckNap(scene.transform,owned,route);
                CheckScarf(scene.transform,owned,route);
                CheckEffects(route);
                CheckTracks(scene.transform,owned,route);
                CheckCurves(rig,paws);
                CheckGaits(rig,paws,proportions);
                proportions.Report();
                CheckSnowContact(rig,owned);
                CheckContinuity(scene.transform,owned,route);
            }
            finally
            {
                Object.DestroyImmediate(scene);
                foreach (var asset in owned) Object.DestroyImmediate(asset);
            }
        }
    }
}
#endif
