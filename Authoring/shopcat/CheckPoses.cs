#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Activity = StarlightCabaret.StallCatRoute.Activity;
using Pose = StarlightCabaret.StallCatRoute.Pose;

namespace StarlightCabaret
{
    // Whether a pose is one a cat's body could hold.
    public static partial class CheckMotion
    {
        public static void Poses()
        {
            var scene=new GameObject("Pose check");
            var owned=new List<Object>();
            var failures=new List<string>();
            var timer=System.Diagnostics.Stopwatch.StartNew();
            void Try(string name,Func<string> check)
            {
                long from=timer.ElapsedMilliseconds;
                try { Debug.Log($"PASS {name}, {check()} ({(timer.ElapsedMilliseconds-from)/1000f:F1} s)"); }
                catch (Exception e) { failures.Add(name); Debug.Log($"FAIL {name}: {e.Message}"); }
            }
            try
            {
                foreach (var h in Outdoors)
                    Try($"{h.act} keeps its legs in their sockets",()=>CheckSockets(scene.transform,owned,h.act));
                Try("legs stay in their sockets through a pivot cut short",()=>CheckCutPivot(scene.transform,owned));
                Try("legs stay in their sockets through a sprint",()=>CheckSprint(scene.transform,owned));
                foreach (var act in new[]{Activity.Greet,Activity.Wash,Activity.Scratch,Activity.Loaf})
                    Try($"{act} rests its rump and tail on the snow",()=>CheckSeat(scene.transform,owned,act));
                Try("a cat on its back lies on the snow with its neck whole",()=>CheckRollOver(scene.transform,owned));
                Try("the stall may face any way",()=>CheckAnyWay(scene.transform,owned));
                Try("a scratching leg reaches the neck around the outside",()=>CheckScratchReach(scene.transform,owned));
                Try("a swat stays in the air",()=>CheckSwatHeight(scene.transform,owned));
                Try("a tail curves up from the rump on the counter and the blanket",()=>CheckCounterTail(scene.transform,owned));
                Try("a tail curves up from a seat beside somebody's boots",()=>CheckBesideTail(scene.transform,owned));
                foreach (var act in new[]{Activity.Greet,Activity.Wash,Activity.Scratch,Activity.Loaf})
                    Try($"a tail unrolls gently as the cat gets up from {act}",()=>CheckTailRise(scene.transform,owned,act));
                Try("shoulders stay in their sockets through a nap",()=>CheckNapShoulders(scene.transform,owned));
                Try("the offline cat slows down before it stops",CheckOfflineHalt);
                Try("the offline cat moves over for somebody walking at it",CheckOfflineWay);
                Try("the offline cat follows around corners without stopping to turn",CheckOfflineCorner);
            }
            finally
            {
                Object.DestroyImmediate(scene);
                foreach (var asset in owned) Object.DestroyImmediate(asset);
            }
            if (failures.Count>0) throw new Exception($"{failures.Count} pose checks failed: {string.Join("; ",failures)}");
        }

        // Goods stand behind the cat, so a seated tail may reach back no
        // further than it does when the cat stands there.
        static string CheckCounterTail(Transform scene,List<Object> owned)
        {
            var rig=new StallCatRig(scene,owned);
            var route=new StallCatRoute();
            var tail=TailOf(rig);
            var rump=Named(rig,"Rump")[0];
            float bend=0, when=0, standing=0, seated=0;
            int seats=0, joint=0;
            for (int frame=0;frame<route.Period*60;frame++)
            {
                float time=frame/60f;
                var p=route.Sample(time);
                rig.Animate(p,time,1/60f,null,0,0,true);
                if (!p.OnCounter && !p.OnBlanket) continue;
                bool curled=p.Act==Activity.Blanket && p.Elapsed>.8f && p.Remaining>1.5f;
                float angle=SharpestBend(rump,tail,out int at);
                if (!curled && angle>bend) { bend=angle; when=time; joint=at; }
                if (!p.OnCounter || p.Jumping) continue;
                float reach=0;
                foreach (var bone in tail) reach=Mathf.Max(reach,-rig.Root.InverseTransformPoint(bone.position).z);
                if (p.Rest<.05f) standing=Mathf.Max(standing,reach);
                if (p.Rest<.95f || p.Act!=Activity.Greet && p.Act!=Activity.Wash) continue;
                seats++;
                seated=Mathf.Max(seated,reach);
            }
            string seen=$"sharpest bend {bend:F0} degrees in joint {joint} at {when:F2} s, {seats} seated frames, reaching back {seated*1000:F0} mm against {standing*1000:F0} standing";
            if (seats<200 || bend>62 || seated>standing || standing>.245f) throw new Exception(seen);
            return seen;
        }

        static float SharpestBend(Transform rump,Transform[] tail,out int joint)
        {
            float bend=0;
            joint=0;
            var last=-rump.forward;
            for (int i=0;i<11;i++)
            {
                var next=tail[i+1].position-tail[i].position;
                float angle=Vector3.Angle(last,next);
                if (angle>bend) { bend=angle; joint=i; }
                last=next;
            }
            return bend;
        }

        // It keeps the tail up and out from under their feet.
        static string CheckBesideTail(Transform scene,List<Object> owned)
        {
            string worst="";
            float most=0;
            foreach (var act in new[]{Activity.Greet,Activity.Wash,Activity.Scratch,Activity.Loaf})
            {
                Transform[] tail=null;
                Transform rump=null;
                Perform(scene,owned,act,1,.4f,rig=>
                {
                    rig.LegDistance=.4f;
                    tail=TailOf(rig);
                    rump=Named(rig,"Rump")[0];
                },(rig,p,time)=>
                {
                    float bend=SharpestBend(rump,tail,out int joint);
                    if (bend>most) { most=bend; worst=$"sharpest bend {bend:F0} degrees in joint {joint}, {time:F2} s into {act}"; }
                });
            }
            if (most>62) throw new Exception(worst);
            return worst;
        }

        static Transform[] TailOf(StallCatRig rig)
        {
            var tail=new Transform[12];
            for (int i=0;i<12;i++) tail[i]=Named(rig,"Tail"+i)[0];
            return tail;
        }

        // It gets up when its rest is over, or walks off in the middle of it.
        static string CheckTailRise(Transform scene,List<Object> owned,Activity act)
        {
            const int hz=60;
            string worst="";
            float most=0;
            foreach (float turn in new[]{0f,-60f,60f})
            {
                var rig=new StallCatRig(scene,owned);
                var tail=TailOf(rig);
                var was=new Vector3[12];
                var stand=Habit(Activity.Look,0,1,Vector2.zero,0,0,1,.5f);
                int cut=(int)stand["span"];
                var rest=Habit(act,cut,.5f,Vector2.zero,0,0,1,.4f);
                int end=cut+(int)rest["span"]-(turn==0 ? 0 : 60);
                var after=turn==0 ? Habit(Activity.Look,end,1,Vector2.zero,0,0,1,.5f)
                    : Leg("Explore",end,15,150,Vector2.zero,Along(turn,1.1f),0,turn);
                float fast=0, when=0, forward=1;
                Follow(rig,new List<JObject>{stand,rest,after},end/50f+1.1f,(p,time)=>
                {
                    float since=time-end/50f;
                    for (int i=0;i<12;i++)
                    {
                        var at=rig.Root.InverseTransformPoint(tail[i].position)*StallCatRig.Scale;
                        float speed=(at-was[i]).magnitude*hz;
                        if (since>-.8f && speed>fast) { fast=speed; when=since; }
                        was[i]=at;
                    }
                    forward=was[11].z;
                });
                string seen=$"{fast:F2} m/s at {when:F2} s with a turn of {turn}, its tip {-forward*1000:F0} mm behind the middle a second later";
                if (fast>1.5f || forward>-.1f) throw new Exception(seen);
                if (fast>most) { most=fast; worst=seen; }
                Object.DestroyImmediate(rig.Root.gameObject);
            }
            return worst;
        }

        static string CheckNapShoulders(Transform scene,List<Object> owned)
        {
            var rig=new StallCatRig(scene,owned);
            var route=new StallCatRoute();
            Sockets curl=new Sockets(rig), bow=new Sockets(rig);
            for (int frame=0;frame<11*60;frame++)
            {
                float time=frame/60f;
                var p=route.Sample(time);
                rig.Animate(p,time,1/60f,null,0,0,true);
                if (p.Act!=Activity.Blanket || p.Jumping) continue;
                (p.Elapsed>.9f && p.Remaining>2.5f ? curl : bow).Sample(time);
            }
            return "asleep "+curl.Judge("asleep",.016f,.02f)+", otherwise "+bow.Judge("arriving or stretching",.026f,.026f);
        }

        // A guest runs off with the cat behind, then turns back past it.
        static string CheckOfflineHalt()
        {
            var route=new StallCatRoute();
            float fastest=0, hardest=0;
            int follows=0;
            for (int run=0;run<24;run++)
            {
                var planner=new StallCatRoam();
                var at=new Vector3(-1.4f,.8f,-3.6f);
                var last=Vector3.zero;
                float before=0, turn=1.1f+.05f*run;
                for (int i=0;i<300;i++)
                {
                    float t=i*.02f;
                    var speed=Vector3.right*(t<3 ? 0 : t<3+turn ? 1.7f : t<4.6f+turn ? -.9f : 0);
                    at+=speed*.02f;
                    planner.BeginWalkers();
                    planner.Walker(at);
                    var p=planner.Local(route,run*route.Period+11.6+t,.02f,at,Vector3.back,speed,true,visitorId:3);
                    float pace=i==0 ? 0 : (p.At-last).magnitude*50;
                    last=p.At;
                    if (p.Mode==StallCatRoam.Intent.Follow) follows++;
                    // It may stop dead short of a boot.
                    bool close=Vector3.ProjectOnPlane(at-p.At,Vector3.up).magnitude<.55f;
                    if (pace<.05f && !close) hardest=Mathf.Max(hardest,before);
                    before=pace;
                    fastest=Mathf.Max(fastest,pace);
                }
            }
            string seen=$"{follows} frames of following, up to {fastest:F2} m/s, stopped dead from {hardest:F2} m/s";
            if (follows<500 || fastest<1.2f) throw new Exception("The cat hardly ran: "+seen);
            if (hardest>.3f) throw new Exception(seen);
            return seen;
        }

        static string CheckOfflineWay()
        {
            var route=new StallCatRoute();
            float nearest=9;
            int through=0, runs=48;
            for (int run=0;run<runs;run++)
            {
                var planner=new StallCatRoam();
                Vector3 at=new Vector3(9,.8f,-3.6f), dir=default;
                float gap=9;
                for (int i=0,walked=0;i<900 && walked<150;i++)
                {
                    float t=i*.02f;
                    bool walk=dir!=default;
                    if (walk) { at+=dir*.04f; planner.BeginWalkers(); planner.Walker(at,dir*2); }
                    // Nobody is about until it has settled on open snow.
                    var p=planner.Local(route,run*route.Period+11.6+t,.02f,walk ? at : (Vector3?)null,Vector3.back,dir*2,true,visitorId:3);
                    if (walk) walked++;
                    if (walk) gap=Mathf.Min(gap,Vector3.ProjectOnPlane(at-p.At,Vector3.up).magnitude);
                    else if (t>1 && planner.CanPlay && p.At.z<-2.9f && p.At.z>-4.4f && Mathf.Abs(p.At.x)<2.6f)
                    {
                        dir=Quaternion.Euler(0,run%2==0 ? 90+run-24 : -90+run-24,0)*Vector3.forward;
                        at=new Vector3(p.At.x,.8f,p.At.z)-dir*3;
                    }
                }
                if (dir==default) { runs--; continue; }
                nearest=Mathf.Min(nearest,gap);
                if (gap<.3f) through++;
            }
            string seen=$"{through} of {runs} walked through it, the nearest passing {nearest:F2} m from its middle";
            if (runs<16 || through>0) throw new Exception(seen);
            return seen;
        }

        static string CheckOfflineCorner()
        {
            var route=new StallCatRoute();
            int follows=0, stops=0;
            for (int run=0;run<24;run++)
            {
                var planner=new StallCatRoam();
                float way=run%2==0 ? 1 : -1, corner=(55+10*(run/2%4))*Mathf.Deg2Rad, straight=1+.1f*(run/8);
                var at=new Vector3(-1.5f*way,.8f,-3);
                Vector3 last=default;
                float pace=0;
                for (int i=0;i<(4.4f+straight)*50;i++)
                {
                    float t=i*.02f-3;
                    var speed=t<0 ? Vector3.zero : t<straight ? Vector3.right*way : new Vector3(way*Mathf.Cos(corner),0,-Mathf.Sin(corner));
                    speed*=1.6f;
                    at+=speed*.02f;
                    planner.BeginWalkers();
                    planner.Walker(at,speed);
                    var p=planner.Local(route,run*route.Period+11.6+i*.02f,.02f,at,Vector3.back,speed,true,visitorId:3);
                    float now=i==0 ? 0 : (p.At-last).magnitude*50;
                    last=p.At;
                    if (t>straight-.1f && p.Mode==StallCatRoam.Intent.Follow) follows++;
                    if (t>straight && pace>=.12f && now<.12f) stops++;
                    pace=now;
                }
            }
            string seen=$"{stops} stops in 24 corners and {follows} frames of following";
            if (follows<900 || stops>0) throw new Exception(seen);
            return seen;
        }

        // How far each thigh has come away from the hip or shoulder it is
        // skinned to. A shoulder blade slides, a hip hardly does.
        sealed class Sockets
        {
            readonly Transform[] thighs, trunks;
            readonly Vector3[] home=new Vector3[4];
            internal readonly float[] Worst=new float[4], When=new float[4];

            internal Sockets(StallCatRig rig)
            {
                thighs=Named(rig,"Thigh0","Thigh1","Thigh2","Thigh3");
                trunks=Named(rig,"Chest","Chest","Rump","Rump");
                var skin=rig.Root.GetComponent<SkinnedMeshRenderer>();
                var bind=skin.sharedMesh.bindposes;
                int Of(Transform t) => Array.IndexOf(skin.bones,t);
                for (int i=0;i<4;i++) home[i]=(bind[Of(trunks[i])]*bind[Of(thighs[i])].inverse).GetColumn(3);
            }

            internal void Sample(float time)
            {
                for (int i=0;i<4;i++)
                {
                    float gap=Vector3.Distance(trunks[i].TransformPoint(home[i]),thighs[i].position);
                    if (gap>Worst[i]) { Worst[i]=gap; When[i]=time; }
                }
            }

            internal string Judge(string name,float fore,float hind)
            {
                string seen=$"shoulders {Worst[0]*1000:F0} mm at {When[0]:F2} s and {Worst[1]*1000:F0} at {When[1]:F2}, "+
                    $"hips {Worst[2]*1000:F0} at {When[2]:F2} and {Worst[3]*1000:F0} at {When[3]:F2}";
                if (!(Mathf.Max(Worst[0],Worst[1])<fore && Mathf.Max(Worst[2],Worst[3])<hind)) throw new Exception($"{name}: {seen}");
                return seen;
            }
        }

        // The coat as drawn, by the bone that carries each vertex.
        sealed class Coat
        {
            readonly SkinnedMeshRenderer skin;
            readonly Transform root;
            readonly Mesh baked=new Mesh();
            readonly List<Vector3> points=new List<Vector3>();
            readonly string[] bone;

            internal Coat(StallCatRig rig,List<Object> owned)
            {
                root=rig.Root;
                skin=root.GetComponent<SkinnedMeshRenderer>();
                var src=new StaticGltf("Grounds.StallCat.glb");
                bone=Array.ConvertAll(src.SkinWeights(src.Document["meshes"][0]["primitives"][0]["attributes"]),
                    w=>skin.bones[w.boneIndex0].name);
                owned.Add(baked);
            }

            internal void Bake() { skin.BakeMesh(baked,true); baked.GetVertices(points); }

            internal float Lowest(string prefix)
            {
                float low=1;
                for (int i=0;i<bone.Length;i++)
                    if (bone[i].StartsWith(prefix)) low=Mathf.Min(low,root.TransformPoint(points[i]).y-root.position.y);
                return low;
            }

            internal float Nearest(string prefix,Vector3 at)
            {
                float near=1;
                for (int i=0;i<bone.Length;i++)
                    if (bone[i].StartsWith(prefix)) near=Mathf.Min(near,Vector3.Distance(root.TransformPoint(points[i]),at));
                return near;
            }
        }

        // Stand, play one habit, and stand again.
        static void Perform(Transform scene,List<Object> owned,Activity act,float side,float beat,Action<StallCatRig> begin,
            Action<StallCatRig,Pose,float> frame)
        {
            const int hz=60;
            var rig=new StallCatRig(scene,owned);
            begin(rig);
            var roam=new StallCatRoam();
            Pose p=default;
            var stand=Habit(Activity.Look,0,1,Vector2.zero,0,0,1,.5f);
            int cut=(int)stand["span"];
            float turn=act==Activity.Spin ? 430*side : 0;
            var plan=Habit(act,cut,.5f,Vector2.zero,0,turn,side,beat);
            int end=cut+(int)plan["span"]+(int)plan["turn"];
            var after=Habit(Activity.Look,end,1,Vector2.zero,turn,0,1,.5f);
            for (int f=0;f<(end+45)*hz/50;f++)
            {
                double t=f/(double)hz;
                p=roam.Sample(t*50<cut ? stand : t*50<end ? plan : after,t,1f/hz,p,f>0);
                rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                frame(rig,p,(float)t-cut/50f);
            }
            Object.DestroyImmediate(rig.Root.gameObject);
        }

        static string CheckSockets(Transform scene,List<Object> owned,Activity act)
        {
            string seen="";
            foreach (float side in new[]{-1f,1f})
                foreach (float beat in new[]{.15f,.8f})
                {
                    Sockets sockets=null;
                    Perform(scene,owned,act,side,beat,rig=>sockets=new Sockets(rig),(rig,p,time)=>sockets.Sample(time));
                    seen=sockets.Judge($"side {side}, beat {beat}",.034f,.026f);
                }
            return seen;
        }

        static JObject Leg(string mode,int start,int turn,int span,Vector2 from,Vector2 to,float yaw,float heading,bool rolling=false) =>
            new JObject {
                ["mode"]=mode,["start"]=start,["turn"]=turn,["span"]=span,
                ["from"]=new JArray(from.x,from.y),["to"]=new JArray(to.x,to.y),["yaw"]=yaw,["heading"]=heading,
                ["actor"]=1,["prop"]=-1,["side"]=0,["rolling"]=rolling
            };

        static Vector2 Along(float yaw,float distance) =>
            new Vector2(Mathf.Sin(yaw*Mathf.Deg2Rad),Mathf.Cos(yaw*Mathf.Deg2Rad))*distance;

        static void Follow(StallCatRig rig,List<JObject> plans,float seconds,Action<Pose,float> frame)
        {
            const int hz=60;
            var roam=new StallCatRoam();
            Pose p=default;
            int at=0;
            for (int f=0;f<seconds*hz;f++)
            {
                double t=f/(double)hz;
                while (at+1<plans.Count && t*50>=(int)plans[at+1]["start"]) at++;
                p=roam.Sample(plans[at],t,1f/hz,p,f>0);
                rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                frame(p,(float)t);
            }
        }

        // A guest moves as the cat arrives. It turns on the spot to follow,
        // then sits down before it has taken a step.
        static string CheckCutPivot(Transform scene,List<Object> owned)
        {
            string worst="";
            float most=0;
            foreach (float turn in new[]{-52f,38f,95f})
                for (int cut=34;cut<62;cut+=4)
                    foreach (int pause in new[]{8,15,20})
                    {
                        var rig=new StallCatRig(scene,owned);
                        var sockets=new Sockets(rig);
                        var walk=Leg("Follow",0,0,75,Vector2.zero,Along(0,1.15f),0,0);
                        var probe=new StallCatRoam();
                        probe.Prepare(walk);
                        var here=probe.Evaluate(cut/50d);
                        var at=new Vector2(here.At.x,here.At.z);
                        int pivot=Mathf.RoundToInt(50*(.09f+Mathf.Abs(turn)/300));
                        var veer=Leg("Follow",cut,pivot,34,at,at+Along(turn,.63f),0,turn);
                        probe=new StallCatRoam();
                        probe.Prepare(veer);
                        var stop=probe.Evaluate((cut+pause)/50d);
                        var rest=Habit(Activity.Greet,cut+pause,.3f,new Vector2(stop.At.x,stop.At.z),stop.Yaw,0,1,.5f);
                        Follow(rig,new List<JObject>{walk,veer,rest},2.6f,(p,time)=>sockets.Sample(time));
                        string seen=sockets.Judge($"turn {turn} after {cut} ticks, stopped after {pause}",.044f,.034f);
                        float top=Mathf.Max(Mathf.Max(sockets.Worst[0],sockets.Worst[1]),Mathf.Max(sockets.Worst[2],sockets.Worst[3]));
                        if (top>most) { most=top; worst=seen; }
                        Object.DestroyImmediate(rig.Root.gameObject);
                    }
            return worst;
        }

        static string CheckSprint(Transform scene,List<Object> owned)
        {
            string seen="";
            foreach (float pace in new[]{1.1f,1.5f,1.75f})
                foreach (float bend in new[]{0f,-.5f})
                {
                    var rig=new StallCatRig(scene,owned);
                    var sockets=new Sockets(rig);
                    float length=2.4f*(1+bend*bend/6);
                    int span=Mathf.RoundToInt(50*(length/pace+.26f));
                    var run=Leg("Explore",10,0,span,Vector2.zero,Along(0,2.4f),0,0);
                    run["bend"]=bend;
                    var wait=Habit(Activity.Look,0,0,Vector2.zero,0,0,1,.5f);
                    var rest=Habit(Activity.Look,10+span,1,Along(0,2.4f),0,0,1,.5f);
                    if (bend!=0) rest["yaw"]=rest["heading"]=-2*Mathf.Atan(bend)*Mathf.Rad2Deg;
                    if (bend!=0) run["heading"]=-Mathf.Atan(bend)*Mathf.Rad2Deg;
                    Follow(rig,new List<JObject>{wait,run,rest},(20+span)/50f+.7f,(p,time)=>sockets.Sample(time));
                    seen=sockets.Judge($"{pace} m/s, bend {bend}",.044f,.034f);
                    Object.DestroyImmediate(rig.Root.gameObject);
                }
            return seen;
        }

        static string CheckSeat(Transform scene,List<Object> owned,Activity act)
        {
            string seen="";
            foreach (float side in new[]{-1f,1f})
            {
                Coat coat=null;
                float rumpLow=1, rumpHigh=-1, tailLow=1, tailHigh=-1;
                Perform(scene,owned,act,side,.4f,rig=>coat=new Coat(rig,owned),(rig,p,time)=>
                {
                    bool settled=act==Activity.Scratch ? time>1 && p.Remaining>1 : time>(act==Activity.Loaf ? 2.2f : 1.3f) && p.Remaining>1.9f;
                    if (p.Act!=act || !settled) return;
                    coat.Bake();
                    float rump=Mathf.Min(coat.Lowest("Rump"),Mathf.Min(coat.Lowest("Thigh2"),coat.Lowest("Thigh3")));
                    float tail=coat.Lowest("Tail");
                    rumpLow=Mathf.Min(rumpLow,rump); rumpHigh=Mathf.Max(rumpHigh,rump);
                    tailLow=Mathf.Min(tailLow,tail); tailHigh=Mathf.Max(tailHigh,tail);
                });
                seen=$"side {side}, rump {rumpLow*1000:F0} to {rumpHigh*1000:F0} mm and tail {tailLow*1000:F0} to {tailHigh*1000:F0} mm from the snow";
                if (rumpHigh<0 && rumpLow>0 || !(rumpLow>-.008f && rumpHigh<.008f && tailLow>-.008f && tailHigh<.008f)) throw new Exception(seen);
            }
            return seen;
        }

        // The stall stands turned in the yard and on snow that slopes. The
        // same cat has to come out of both, seen from the stall.
        static string CheckAnyWay(Transform scene,List<Object> owned)
        {
            var turned=new GameObject("Turned stall").transform;
            turned.SetParent(scene,false);
            turned.localPosition=new Vector3(20.5f,-.3f,-93);
            turned.localRotation=Quaternion.Euler(0,90,0);
            var rigs=new[]{new StallCatRig(scene,owned),new StallCatRig(turned,owned)};
            var roams=new[]{new StallCatRoam(),new StallCatRoam()};
            var poses=new Pose[2];
            var bones=Array.ConvertAll(rigs,r=>r.Root.GetComponent<SkinnedMeshRenderer>().bones);
            float worst=0;
            foreach (var act in new[]{Activity.Roll,Activity.Wash,Activity.Loaf})
            {
                var plan=Habit(act,0,.3f,Vector2.zero,30,0,1,.5f);
                for (int f=0;f<(int)plan["span"]*60/50;f++)
                {
                    float t=f/60f;
                    var guest=new Vector3(.5f,.5f,.4f);
                    for (int k=0;k<2;k++)
                    {
                        rigs[k].Lie=new Vector3(.08f,1,-.05f).normalized;
                        poses[k]=roams[k].Sample(plan,t,1/60f,poses[k],f>0);
                        rigs[k].Animate(poses[k],t,1/60f,k==0 ? guest : turned.TransformPoint(guest),0,0,true);
                    }
                    for (int i=0;i<bones[0].Length;i++)
                        worst=Mathf.Max(worst,Vector3.Distance(bones[0][i].position,turned.InverseTransformPoint(bones[1][i].position)));
                }
            }
            if (worst>.0005f) throw new Exception($"A joint is {worst*1000:F1} mm off in a stall that is turned");
            return $"joints within {worst*1000:F2} mm";
        }

        // It used to tip its skull against the ribs without bending the neck,
        // which pulled the scarf open, and to bend a stifle over backwards.
        static string CheckRollOver(Transform scene,List<Object> owned)
        {
            const int hz=60;
            float backHigh=-1, backLow=1, skullHigh=-1, skullLow=1, neck=0, wrung=0, folded=0;
            string when="";
            foreach (float side in new[]{-1f,1f})
                foreach (float beat in new[]{.15f,.5f,.85f})
                    foreach (float across in new[]{0f,-.55f,.55f})
                    {
                        var rig=new StallCatRig(scene,owned);
                        var coat=new Coat(rig,owned);
                        var joints=Named(rig,"Chest","Head","Neck","Rump","Thigh2","Thigh3","Shin2","Shin3");
                        var roam=new StallCatRoam();
                        Pose p=default;
                        var plan=Habit(Activity.Roll,0,.4f,Vector2.zero,0,0,side,beat);
                        int end=(int)plan["span"];
                        for (int f=0;f<end*hz/50;f++)
                        {
                            float t=f/(float)hz;
                            p=roam.Sample(plan,t,1f/hz,p,f>0);
                            rig.Animate(p,t,1f/hz,across==0 ? (Vector3?)null : new Vector3(across,.55f,.3f),0,0,true);
                            if (rig.Tipped<.98f) continue;
                            // The skin follows two joints that each take half.
                            float turn=Quaternion.Angle(joints[0].rotation,joints[1].rotation);
                            float half=Quaternion.Angle(joints[0].rotation,joints[2].rotation);
                            if (turn>neck) { neck=turn; when=$"side {side}, beat {beat}, {t:F2} s"; }
                            if (Mathf.Abs(half-.5f*turn)>1) throw new Exception($"The scarf turns {half:F0} of {turn:F0} degrees");
                            for (int i=0;i<2;i++)
                            {
                                folded=Mathf.Max(folded,Quaternion.Angle(joints[3].rotation,joints[4+i].rotation));
                                // Both halves of a leg share one hinge.
                                var bend=Quaternion.Inverse(joints[4+i].rotation)*joints[6+i].rotation;
                                wrung=Mathf.Max(wrung,2*Mathf.Asin(Mathf.Min(1,Mathf.Sqrt(bend.y*bend.y+bend.z*bend.z)))*Mathf.Rad2Deg);
                            }
                            if (f%6!=0) continue;
                            coat.Bake();
                            float ground=p.At.y-rig.Root.position.y;
                            float back=Mathf.Min(coat.Lowest("Chest"),Mathf.Min(coat.Lowest("Rump"),coat.Lowest("TailRoot")))-ground;
                            float skull=coat.Lowest("Head")-ground;
                            backLow=Mathf.Min(backLow,back); backHigh=Mathf.Max(backHigh,back);
                            skullLow=Mathf.Min(skullLow,skull); skullHigh=Mathf.Max(skullHigh,skull);
                        }
                        Object.DestroyImmediate(rig.Root.gameObject);
                    }
            string seen=$"back {backLow*1000:F0} to {backHigh*1000:F0} mm and skull {skullLow*1000:F0} to {skullHigh*1000:F0} mm from the snow, "+
                $"neck turned {neck:F0} degrees at most ({when}), thighs {folded:F0}, shins wrung {wrung:F0}";
            if (!(backLow>-.03f && backHigh<.004f && skullLow>-.03f && skullHigh<.012f && neck<72 && folded<115 && wrung<8)) throw new Exception(seen);
            return seen;
        }

        static string CheckScratchReach(Transform scene,List<Object> owned)
        {
            const float scale=StallCatRig.Scale;
            string seen="";
            foreach (float side in new[]{-1f,1f})
            {
                Coat coat=null;
                Transform[] leg=null;
                float gap=1, outward=1;
                Perform(scene,owned,Activity.Scratch,side,.2f,rig=>
                {
                    coat=new Coat(rig,owned);
                    leg=side<0 ? Named(rig,"Shin2","Hock2","Paw2") : Named(rig,"Shin3","Hock3","Paw3");
                },(rig,p,time)=>
                {
                    if (p.Act!=Activity.Scratch || time<1.1f || p.Remaining<1) return;
                    coat.Bake();
                    gap=Mathf.Min(gap,coat.Nearest("Head",leg[2].position));
                    foreach (var joint in leg) outward=Mathf.Min(outward,side*rig.Root.InverseTransformPoint(joint.position).x);
                });
                seen=$"side {side}, paw {gap*1000:F0} mm from the head, leg {outward*1000*scale:F0} mm out from the middle";
                if (!(gap<.03f && outward>.08f)) throw new Exception(seen);
            }
            return seen;
        }

        static string CheckSwatHeight(Transform scene,List<Object> owned)
        {
            const float scale=StallCatRig.Scale;
            string seen="";
            foreach (float side in new[]{-1f,1f})
                foreach (float beat in new[]{.15f,.8f})
                {
                    Coat coat=null;
                    Transform paw=null;
                    float across=1, height=0, sunk=0;
                    Perform(scene,owned,Activity.Swat,side,beat,rig=>
                    {
                        coat=new Coat(rig,owned);
                        paw=Named(rig,side<0 ? "Paw0" : "Paw1")[0];
                    },(rig,p,time)=>
                    {
                        if (p.Act!=Activity.Swat) return;
                        coat.Bake();
                        sunk=Mathf.Max(sunk,-coat.Lowest("Paw"));
                        var at=rig.Root.InverseTransformPoint(paw.position);
                        if (side*at.x<across) { across=side*at.x; height=at.y; }
                    });
                    seen=$"side {side}, beat {beat}, paw {height*scale*1000:F0} mm up at the end of the swipe, {sunk*1000:F0} mm into the snow";
                    if (!(height>.13f && sunk<.004f)) throw new Exception(seen);
                }
            return seen;
        }
    }
}
#endif
