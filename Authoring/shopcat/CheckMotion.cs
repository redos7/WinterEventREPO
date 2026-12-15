#if UNITY_EDITOR
using System;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // Editor-only motion regression check. See README for the runtime files to sample.
    public static class CheckMotion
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

        public static void Run()
        {
            CheckPlayback();
            CheckSharedSteps();
            var scene = new GameObject("Motion check");
            var owned = new List<Object>();
            try
            {
                var rig = new StallCatRig(scene.transform, owned);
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

                var local=new StallCatRoam();
                var g=new Vector3(-1.25f,.8f,-3.17f);
                local.Local(route,0,.02f,null,Vector3.right,Vector3.zero);
                bool followed=false, brushed=false, hunted=false, pounced=false;
                Array.Clear(planted,0,planted.Length);
                int contacts=0;
                float slide=0;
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
                            slide=Mathf.Max(slide,Vector3.ProjectOnPlane(at-previous[j],Vector3.up).magnitude);
                        }
                        previous[j]=at;
                        planted[j]=down;
                    }
                }
                if(contacts<300 || slide>.001f) throw new Exception($"Outdoor contacts {contacts}, slide {slide} m");
                Debug.Log($"PASS {contacts} outdoor contacts, worst horizontal drift {slide*1000:F3} mm");
                if(!followed || !brushed || !hunted || !pounced) throw new Exception("Standalone interaction sequence");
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
