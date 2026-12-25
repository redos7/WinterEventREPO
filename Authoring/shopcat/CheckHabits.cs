#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Activity = StarlightCabaret.StallCatRoute.Activity;
using Pose = StarlightCabaret.StallCatRoute.Pose;
using Stay = StarlightCabaret.StallCatRoute.Stay;

namespace StarlightCabaret
{
    // Which way it goes, what it does there and how it feels about it.
    public static partial class CheckMotion
    {
        public static void Habits()
        {
            var scene=new GameObject("Habit check");
            var owned=new List<Object>();
            try { CheckHabits(scene.transform,owned,new StallCatRoute()); }
            finally
            {
                Object.DestroyImmediate(scene);
                foreach (var asset in owned) Object.DestroyImmediate(asset);
            }
        }

        static readonly (Activity act,string mode,float least,float more)[] Outdoors={
            (Activity.Sniff,"Sniff",2.1f,3.2f),(Activity.Dig,"Sniff",2,1.5f),(Activity.Stalk,"Pounce",2.5f,.9f),
            (Activity.Look,"Rest",.95f,.6f),(Activity.Greet,"Rest",2.4f,3.2f),(Activity.Wash,"Rest",4.2f,3.4f),
            (Activity.Loaf,"Rest",6,8),(Activity.Stretch,"Rest",2.4f,.5f),(Activity.Scratch,"Rest",2.6f,1.2f),
            (Activity.Shake,"Rest",1.3f,.2f),(Activity.Flick,"Rest",1.4f,.4f),(Activity.Swat,"Rest",2.4f,1.2f),
            (Activity.Watch,"Rest",3.2f,3.2f),(Activity.Doze,"Rest",5,6),(Activity.Sneeze,"Rest",1.5f,.4f),(Activity.Groom,"Rest",3.4f,2.6f),
            (Activity.Roll,"Rest",4.6f,2.4f),(Activity.Spin,"Rest",1.2f,.6f),(Activity.Rise,"Rest",2.4f,1.4f),(Activity.Offer,"Rest",5,2)
        };

        static JObject Habit(Activity act,int start,float length,Vector2 at,float yaw,float turn,float side,float beat)
        {
            var h=Array.Find(Outdoors,o=>o.act==act);
            return new JObject {
                ["mode"]=h.mode,["act"]=act.ToString(),["start"]=start,["span"]=Mathf.RoundToInt(50*(h.least+h.more*length)),
                ["turn"]=turn==0 ? 0 : Mathf.RoundToInt(50*(act==Activity.Spin ? Mathf.Abs(turn)/200 : .09f+Mathf.Abs(turn)/300)),
                ["from"]=new JArray(at.x,at.y),["to"]=new JArray(at.x,at.y),["yaw"]=yaw,["heading"]=yaw+turn,
                ["actor"]=0,["prop"]=-1,["side"]=side,["beat"]=beat,["rolling"]=false
            };
        }

        static void Smooth(string name,Teleports pops)
        {
            if (!(pops.Worst<.0005f)) throw new Exception($"{name}: {pops.Where} jumped {pops.Worst*1000:F2} mm");
        }

        static Transform[] Named(StallCatRig rig,params string[] names)
        {
            var bones=rig.Root.GetComponent<SkinnedMeshRenderer>().bones;
            return Array.ConvertAll(names,name=>Array.Find(bones,b=>b.name==name));
        }

        static Stay Visit(StallCatRoute route,int prev,int at,int next,Activity act,double start,float hold,float side=-1,float beat=.5f) =>
            new Stay { Prev=prev,At=at,Next=next,Act=act,Start=start,Hold=hold,Travel=route.Leg(at,next),Side=side,Beat=beat };

        static void CheckHabits(Transform scene,List<Object> owned,StallCatRoute route)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var failures=new List<string>();
            void Try(string name,Action check)
            {
                long from=timer.ElapsedMilliseconds;
                try { check(); Debug.Log($"PASS {name} ({(timer.ElapsedMilliseconds-from)/1000f:F1} s)"); }
                catch (Exception e) { failures.Add(name); Debug.Log($"FAIL {name}: {e.Message}"); }
            }
            Try("a stay follows the fixed route exactly",()=>CheckFixed(route));
            Try("every way through the stall at 600 Hz",()=>CheckWays(scene,owned,route));
            Try("waking, leaving early and lingering at 600 Hz",()=>CheckInterruptions(scene,owned,route));
            Try("both doors onto the snow at 600 Hz",()=>CheckDoors(scene,owned,route));
            Try("changes of mind in mid-stride and the leap home at 600 Hz",()=>CheckTakeover(scene,owned,route));
            foreach (var h in Outdoors)
                Try($"{h.act} looks like itself, on both sides",()=>CheckShape(scene,owned,h.act));
            for (int part=0;part<4;part++)
                Try($"every habit into every other at 600 Hz, part {part+1} of 4",()=>CheckPairs(scene,owned,part));
            foreach (int hz in new[]{60,600})
                foreach (string how in new[]{"walk","hop","stroke","play"})
                    Try($"habits cut short by a {how} at {hz} Hz",()=>CheckCuts(scene,owned,hz,how));
            Try("moods show and change smoothly",()=>CheckMoods(scene,owned,route));
            Try("habits throw snow and make their sounds",()=>CheckHabitCues());
            Try("a friend is brought the yarn",()=>CheckGift(scene,owned,route));
            Try("a friend who leaves is looked after, or leaves the cat to play alone",()=>CheckDeparture(route));
            Try("standalone cat varies its way and its habits",()=>CheckRoutine(scene,owned,route));
            if (failures.Count>0) throw new Exception($"{failures.Count} habit checks failed: {string.Join("; ",failures)}");
        }

        static void CheckFixed(StallCatRoute route)
        {
            for (double t=0;t<2*route.Period;t+=.037)
            {
                var a=route.Sample(t);
                var b=route.Sample(route.At(t),t);
                if ((a.At-b.At).sqrMagnitude>1e-6f || Mathf.Abs(Mathf.DeltaAngle(a.Yaw,b.Yaw))>.2f || a.Act!=b.Act ||
                    Mathf.Abs(a.Remaining-b.Remaining)>.002f || a.Jumping!=b.Jumping)
                    throw new Exception($"Different pose at {t}");
            }
        }

        // Every counter pose with each way in and out, then the rest of the
        // room at the shortest stays the shop allows.
        static void CheckWays(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=600;
            var counter=new[]{(Activity.Look,2.8f),(Activity.Greet,3.8f),(Activity.Wash,5.4f),(Activity.Loaf,6.5f),
                (Activity.Watch,4.6f),(Activity.Doze,7f),(Activity.Groom,4.6f)};
            int way=0;
            foreach (var (act,hold) in counter)
                foreach (bool back in new[]{false,true})
                    foreach (int exit in new[]{4,8,2})
                    {
                        way++;
                        float side=way%2==0 ? 1 : -1, beat=way*.37f%1;
                        var tour=new List<Stay>();
                        double clock=0;
                        void Add(int prev,int at,int next,Activity a,float h)
                        {
                            tour.Add(Visit(route,prev,at,next,a,clock,h,side,beat));
                            clock=tour[tour.Count-1].End;
                        }
                        if (back) Add(3,6,3,Activity.Look,1.5f);
                        else Add(-1,2,3,Activity.Look,2.16f);
                        Add(back ? 6 : 2,act==Activity.Wash ? 3 : 7,exit,act,hold);
                        if (exit==4)
                        {
                            Add(7,4,5,Activity.Look,1.4f);
                            Add(4,5,4,Activity.Sniff,2);
                            Add(5,6,3,Activity.Look,1.5f);
                        }
                        else if (exit==8)
                        {
                            Add(7,8,9,Activity.Look,.76f);
                            Add(8,9,0,Activity.Bell,4.4f);
                            Add(9,0,1,back ? Activity.Loaf : Activity.Blanket,back ? 5 : 8.5f);
                        }
                        Tour(scene,owned,route,$"{act} from {(back ? "inside" : "the gate")} to stop {exit}",tour,hz);
                    }
            Tour(scene,owned,route,"apron to blanket",new List<Stay> {
                Visit(route,-1,1,0,Activity.Look,0,2.16f), Visit(route,1,0,1,Activity.Loaf,2.16f+route.Leg(1,0),5)
            },hz);
        }

        static void Tour(Transform scene,List<Object> owned,StallCatRoute route,string name,List<Stay> tour,int hz)
        {
            var rig=new StallCatRig(scene,owned);
            var pops=new Teleports(rig);
            double end=tour[tour.Count-1].Start+tour[tour.Count-1].Hold;
            int i=0;
            for (int frame=0;frame<end*hz;frame++)
            {
                double t=frame/(double)hz;
                while (t>=tour[i].End) i++;
                rig.Animate(route.Sample(tour[i],t),(float)t,1f/hz,null,0,0,true);
                pops.Sample(t);
            }
            Smooth(name,pops);
            Object.DestroyImmediate(rig.Root.gameObject);
        }

        static void CheckInterruptions(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=600;
            void Cut(string name,Stay stay,double at,Action<Stay> change)
            {
                var rig=new StallCatRig(scene,owned);
                var pops=new Teleports(rig);
                bool done=false;
                for (int frame=0;frame/(double)hz<stay.Hold+stay.Travel;frame++)
                {
                    double t=frame/(double)hz;
                    if (!done && t>=at) { change(stay); done=true; }
                    rig.Animate(route.Sample(stay,t),(float)t,1f/hz,null,0,0,true);
                    pops.Sample(t);
                }
                Smooth($"{name} at {at:F2} s",pops);
                Object.DestroyImmediate(rig.Root.gameObject);
            }
            foreach (float at in new[]{1.52f,2.4f,5.1f})
                Cut("wake",Visit(route,9,0,1,Activity.Blanket,0,20),at,s=>s.Hold=at+1.88f);
            Cut("wake from a loaf",Visit(route,9,0,1,Activity.Loaf,0,12),3,s=>s.Hold=4.88f);
            foreach (var act in new[]{Activity.Look,Activity.Greet,Activity.Wash,Activity.Loaf,Activity.Watch,Activity.Doze,Activity.Groom})
            {
                foreach (var (at,next) in new[]{(1.12f,4),(3.3f,2)})
                    Cut($"leave during {act}",Visit(route,2,act==Activity.Wash ? 3 : 7,8,act,0,9,1,.7f),at,
                        s=>{ s.Next=next; s.Travel=route.Leg(s.At,next); s.Hold=at+1.6f; });
                foreach (float left in new[]{2.28f,1.72f})
                    Cut($"linger during {act}",Visit(route,2,act==Activity.Wash ? 3 : 7,4,act,0,7),7-left,
                        s=>{ s.Hold+=3.2f; if (act!=Activity.Loaf) s.Act=Activity.Greet; });
            }
        }

        // The room hands over at .98 s, part-way through whatever the cat
        // is doing on the step.
        static void CheckDoors(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=600;
            foreach (var (prev,door,x,z,yaw) in new[]{(0,1,-1.93f,-1.97f,125f),(3,2,-.04f,-2.28f,175f)})
                foreach (var act in new[]{Activity.Look,Activity.Sniff})
                    foreach (var (side,beat) in new[]{(-1f,.08f),(1f,.5f),(1f,.93f)})
                    {
                        var stay=new JObject { ["start"]=0,["made"]=0,["prev"]=prev,["at"]=door,["next"]=3-door,["act"]=act.ToString(),
                            ["hold"]=120,["travel"]=155,["side"]=side,["beat"]=beat };
                        var plan=Habit(act,49,beat,new Vector2(x,z),yaw,0,side,beat);
                        var rig=new StallCatRig(scene,owned);
                        var pops=new Teleports(rig);
                        var roam=new StallCatRoam();
                        Pose p=default;
                        float worst=0;
                        for (int frame=0;frame<hz*(.98f+(int)plan["span"]/50f);frame++)
                        {
                            double t=frame/(double)hz;
                            float before=p.Elapsed;
                            p=t<.98 ? roam.Indoor(route.Sample(stay,t),1f/hz) : roam.Sample(plan,t,1f/hz,p,frame>0,route,0,stay);
                            if (frame>0) worst=Mathf.Max(worst,Mathf.Abs(p.Elapsed-before-1f/hz));
                            rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                            pops.Sample(t);
                        }
                        Smooth($"{act} at door {door}, side {side}, beat {beat}",pops);
                        if (worst>.02f) throw new Exception($"{act} restarted at door {door}, clock moved {worst} s");
                        Object.DestroyImmediate(rig.Root.gameObject);
                    }
        }

        // Follow a guest who keeps moving, stop, set off again in high
        // spirits, then go home. Each plan arrives as it does from a room,
        // on its own tick with the paws anywhere in their swing.
        static void CheckTakeover(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=600;
            float worst=0;
            string where="";
            for (int run=0;run<12;run++)
            {
                var rig=new StallCatRig(scene,owned);
                var pops=new Teleports(rig);
                var roam=new StallCatRoam();
                var plans=new List<JObject>();
                JObject Walk(string mode,int start,int span,Vector3 from,Vector3 to,float yaw,bool rolling)
                {
                    var way=to-from;
                    float turn=Mathf.DeltaAngle(yaw,Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg);
                    return new JObject {
                        ["mode"]=mode,["act"]="Look",["start"]=start,["span"]=span,["turn"]=rolling ? 0 : Mathf.RoundToInt(50*(.09f+Mathf.Abs(turn)/300)),
                        ["from"]=new JArray(from.x,from.z),["to"]=new JArray(to.x,to.z),["yaw"]=yaw,["heading"]=yaw+turn,
                        ["actor"]=0,["prop"]=-1,["side"]=0,["beat"]=.5f,["rolling"]=rolling
                    };
                }
                var gate=new Vector3(-.04f,.016f,-2.28f);
                plans.Add(Walk("Explore",0,150,new Vector3(-1.6f,.016f,-3.9f),new Vector3(.6f,.016f,-3.6f),70,false));
                Pose p=default;
                var lively=StallCatRoute.Temper.From(new JArray(95,60,95,0));
                int next=37+run, stage=0, home=0;
                JObject stay=null;
                for (int frame=0;home==0 || frame<(home+150)*(hz/50);frame++)
                {
                    int tick=frame/(hz/50);
                    if (frame%(hz/50)==0 && tick==next && stay==null)
                    {
                        var at=roam.Evaluate(tick/50.0);
                        stage++;
                        if (stage<5) { plans.Add(Walk("Follow",tick,90,at.At,new Vector3(.5f+.13f*stage,.016f,-3.6f+.12f*stage),at.Yaw,true)); next+=17; }
                        else if (stage==5) { plans.Add(Habit(Activity.Look,tick,.3f,new Vector2(at.At.x,at.At.z),at.Yaw,0,1,.5f)); next+=(int)plans[plans.Count-1]["span"]; }
                        else if (stage==6) { plans.Add(Walk("Home",tick,105,at.At,gate,at.Yaw,false)); next+=(int)plans[plans.Count-1]["span"]+(int)plans[plans.Count-1]["turn"]; }
                        else
                        {
                            home=tick;
                            stay=new JObject { ["start"]=tick,["made"]=tick,["prev"]=-1,["at"]=2,["next"]=3,["act"]="Look",["hold"]=108,["travel"]=36,["side"]=1,["beat"]=.5f };
                            roam.Reset(true);
                        }
                    }
                    double t=frame/(double)hz;
                    p=stay!=null ? roam.Indoor(route.Sample(stay,t),1f/hz) : roam.Sample(plans[plans.Count-1],t,1f/hz,p,frame>0,route);
                    p.Mood=lively;
                    rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                    pops.Sample(t);
                }
                if (pops.Worst>worst) { worst=pops.Worst; where=$"{pops.Where} of run {run}, home at {home/50f:F2} s"; }
                Object.DestroyImmediate(rig.Root.gameObject);
            }
            if (!(worst<.005f)) throw new Exception($"{where} jumped {worst*1000:F2} mm");
            Debug.Log($"PASS re-aimed walks, largest jump {worst*1000:F2} mm");
        }

        // One circuit through all ordered pairs, so each habit starts from
        // the tail end of each other one.
        static void CheckPairs(Transform scene,List<Object> owned,int part)
        {
            const int hz=600;
            int n=Outdoors.Length;
            var left=new List<int>[n];
            for (int i=0;i<n;i++)
            {
                left[i]=new List<int>();
                for (int k=1;k<n;k++) left[i].Add((i+k*7)%n);
                left[i].RemoveAll(j=>j==i);
                for (int j=0;j<n;j++) if (j!=i && !left[i].Contains(j)) left[i].Add(j);
            }
            var circuit=new List<int>();
            var stack=new Stack<int>();
            stack.Push(0);
            while (stack.Count>0)
            {
                int v=stack.Peek();
                if (left[v].Count==0) { circuit.Add(stack.Pop()); continue; }
                stack.Push(left[v][0]);
                left[v].RemoveAt(0);
            }
            if (circuit.Count!=n*(n-1)+1) throw new Exception($"Circuit of {circuit.Count} habits");
            var random=new System.Random(12+part);
            var rig=new StallCatRig(scene,owned);
            var pops=new Teleports(rig);
            var roam=new StallCatRoam();
            Pose p=default;
            float yaw=20;
            int start=0, frame=0, length=(circuit.Count-1)/4, first=part*length;
            for (int i=first;i<=first+length;i++)
            {
                float turn=random.Next(3)==0 ? (random.Next(2)==0 ? 1 : -1)*(16+52*(float)random.NextDouble()) : 0;
                int side=random.Next(2)*2-1;
                if (Outdoors[circuit[i]].act==Activity.Spin) turn=side*(360+180*(float)random.NextDouble());
                var plan=Habit(Outdoors[circuit[i]].act,start,.4f*(float)random.NextDouble(),new Vector2(.6f,-3.6f),yaw,turn,
                    side,(float)random.NextDouble());
                yaw+=turn;
                start+=(int)plan["span"]+(int)plan["turn"];
                float worst=pops.Worst;
                for (;frame<start*(hz/50);frame++)
                {
                    double t=frame/(double)hz;
                    p=roam.Sample(plan,t,1f/hz,p,frame>0);
                    rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                    pops.Sample(t);
                }
                if (pops.Worst>worst) worst=pops.Worst;
                if (!(worst<.0005f))
                    Smooth($"{(i>first ? Outdoors[circuit[i-1]].act.ToString() : "nothing")} into {Outdoors[circuit[i]].act}, turn {turn:F0}, beat {plan["beat"]:F2}, begun at {(int)plan["start"]/50f:F2} s",pops);
            }
        }

        // Somebody walks up, strokes it, offers the yarn or treads on it at
        // any point of a habit.
        static void CheckCuts(Transform scene,List<Object> owned,int hz,string how)
        {
            float worst=0;
            string where="";
            var guest=new Vector3(.5f,.6f,.5f);
            var acts=new List<Activity>{Activity.Fetch};
            foreach (var h in Outdoors) acts.Add(h.act);
            foreach (var act in acts)
                    for (int n=0;n<5;n++)
                    {
                        float side=n%2==1 ? -1 : 1, turn=act==Activity.Spin ? side*430 : 0;
                        var plan=act==Activity.Fetch ? Leg("Follow",0,25,95,Vector2.zero,Along(120*side,1.4f),0,120*side) :
                            Habit(act,0,.3f,Vector2.zero,0,turn,side,(.25f+.32f*n)%1);
                        plan["act"]=act.ToString();
                        int length=act==Activity.Fetch ? 25 : (int)plan["span"]+(int)plan["turn"], cut=Mathf.RoundToInt(length*new[]{.22f,.5f,.8f,.36f,.65f}[n]);
                        if (act==Activity.Stalk && length-cut<68) continue; // Nothing stops a spring.
                        if (how=="play" && (act is Activity.Roll or Activity.Stalk or Activity.Fetch || cut<(int)plan["turn"])) continue;
                        var rig=new StallCatRig(scene,owned);
                        var pops=new Teleports(rig);
                        var roam=new StallCatRoam();
                        JObject next=null;
                        Pose p=default;
                        float paused=0, pause=how=="stroke" ? 2.4f : how=="play" ? StallCatReaction.Duration : 0;
                        for (int frame=0;frame<(cut/50f+pause+2.4f)*hz;frame++)
                        {
                            double t=frame/(double)hz;
                            bool halt=t*50>=cut && paused<pause;
                            if (halt) paused+=1f/hz;
                            double clock=t-paused;
                            if (next==null && pause==0 && t*50>=cut)
                            {
                                float yaw=roam.Evaluate(cut/50.0).Yaw, off=(how=="hop" ? yaw+95*side : yaw+70*side)*Mathf.Deg2Rad;
                                float reach=how=="hop" ? .44f : 1.4f;
                                next=new JObject {
                                    ["mode"]=how=="hop" ? "Explore" : "Follow",["act"]=how=="hop" ? "Hop" : "Look",["start"]=cut,["span"]=how=="hop" ? 21 : 95,
                                    ["turn"]=how=="hop" ? 0 : 16,["from"]=new JArray(0,0),["to"]=new JArray(reach*Mathf.Sin(off),reach*Mathf.Cos(off)),
                                    ["yaw"]=yaw,["heading"]=how=="hop" ? yaw : yaw+70*side,["actor"]=0,["prop"]=-1,["side"]=side,["beat"]=.5f,["rolling"]=false
                                };
                            }
                            p=roam.Sample(next ?? plan,clock,1f/hz,p,frame>0);
                            p.Rhythm=next==null ? .2f : .85f;
                            var kind=how=="play" ? StallCatReaction.Kind.Play : StallCatReaction.Kind.Stroke;
                            rig.Animate(p,(float)t,1f/hz,halt ? guest : (Vector3?)null,halt && how=="stroke" ? 1 : 0,0,true,0,0,
                                halt ? new StallCatReaction(kind,paused) : default);
                            pops.Sample(t);
                        }
                        if (hz==600 && pops.Worst>.002f) Debug.Log($"NOTE {act} {how} {n} {pops.Where} {pops.Worst*1000:F2} mm");
                        if (pops.Worst>worst) { worst=pops.Worst; where=$"{act} cut by a {how} at {cut/50f:F2} s, side {side}: {pops.Where}"; }
                        Object.DestroyImmediate(rig.Root.gameObject);
                    }
            if (!(worst<(hz==600 ? .003f : .08f))) throw new Exception($"{where} jumped {worst*1000:F2} mm");
        }

        // Compare a habit with the same cat looking around in the same spot.
        static void CheckShape(Transform scene,List<Object> owned,Activity act)
        {
            const int hz=120;
            const float scale=StallCatRig.Scale;
            foreach (float side in new[]{-1f,1f})
                foreach (float beat in new[]{.15f,.8f})
                {
                    var rig=new StallCatRig(scene,owned);
                    var paws=Named(rig,"Paw0","Paw1","Paw2","Paw3");
                    var bones=Named(rig,"Chest","Rump");
                    var roam=new StallCatRoam();
                    Pose p=default;
                    var stand=Habit(Activity.Look,0,1,Vector2.zero,0,0,1,.5f);
                    int cut=(int)stand["span"];
                    var plan=Habit(act,cut,.5f,Vector2.zero,0,act==Activity.Spin ? 430*side : 0,side,beat);
                    int end=cut+(int)plan["span"]+(int)plan["turn"];
                    float chest=0, rump=0, chestLow=1, chestHigh=0, rumpLow=1, rumpHigh=0, sway=0, flight=0, hover=0, sunk=0, lastRoll=0;
                    var top=new float[4];
                    var lifts=new int[4];
                    var down=new bool[4];
                    int rolls=0, near=side>0 ? 1 : 0;
                    for (int frame=0;frame<end*hz/50;frame++)
                    {
                        double t=frame/(double)hz;
                        bool on=t*50>=cut;
                        p=roam.Sample(on ? plan : stand,t,1f/hz,p,frame>0);
                        rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                        float floor=p.At.y+.026f*scale, ch=bones[0].position.y-p.At.y, ru=bones[1].position.y-p.At.y;
                        if (!on) { chest=ch; rump=ru; continue; }
                        chestLow=Mathf.Min(chestLow,ch); chestHigh=Mathf.Max(chestHigh,ch);
                        rumpLow=Mathf.Min(rumpLow,ru); rumpHigh=Mathf.Max(rumpHigh,ru);
                        sway=Mathf.Max(sway,Mathf.Abs(bones[1].position.x));
                        float lowest=1;
                        for (int i=0;i<4;i++)
                        {
                            float h=paws[i].position.y-floor;
                            lowest=Mathf.Min(lowest,h);
                            sunk=Mathf.Max(sunk,-h);
                            top[i]=Mathf.Max(top[i],h);
                            if (h<.006f) down[i]=true;
                            else if (h>.016f && down[i]) { lifts[i]++; down[i]=false; }
                        }
                        if (act==Activity.Stalk || act==Activity.Roll) flight=Mathf.Max(flight,lowest);
                        else hover=Mathf.Max(hover,lowest);
                        float roll=Mathf.DeltaAngle(0,rig.Head.localEulerAngles.z);
                        if (Mathf.Abs(roll)>7 && roll*lastRoll<=0) { rolls++; lastRoll=roll; }
                    }
                    string seen=$"side {side}, beat {beat}: chest {chest:F3} [{chestLow:F3},{chestHigh:F3}], rump {rump:F3} [{rumpLow:F3},{rumpHigh:F3}], sway {sway:F3}, "+
                        $"paws up {top[0]:F3} {top[1]:F3} {top[2]:F3} {top[3]:F3}, lifts {lifts[0]} {lifts[1]} {lifts[2]} {lifts[3]}, rolls {rolls}, flight {flight:F3}, hover {hover:F4}";
                    if (hover>.0015f) throw new Exception("No paw on the ground, "+seen);
                    if (sunk>.0015f) throw new Exception($"Paw {sunk*1000:F1} mm into the snow, "+seen);
                    bool good=act switch {
                        Activity.Loaf => chestLow<chest-.05f*scale && rumpLow<rump-.05f*scale && top[0]<.05f && top[1]<.05f,
                        Activity.Stretch => chestLow<rumpLow-.03f*scale && chestLow<chest-.03f*scale,
                        Activity.Dig => lifts[0]>=3 && lifts[1]>=3 && top[near]>.02f*scale,
                        Activity.Scratch => top[2+near]>.1f*scale && top[3-near]<.03f && rolls<3,
                        Activity.Shake => rolls>=5 && Mathf.Max(Mathf.Max(top[0],top[1]),Mathf.Max(top[2],top[3]))<.02f,
                        Activity.Flick => top[near]>.045f*scale && (beat<.42f)==(top[1-near]<.03f*scale),
                        Activity.Swat => top[near]>.1f*scale && top[1-near]<.02f,
                        Activity.Stalk => sway>.008f && flight>.02f && chestLow<chest-.015f*scale,
                        Activity.Wash => top[near]>.1f*scale && top[1-near]<.03f && rumpLow<rump-.03f*scale,
                        Activity.Roll => (beat<.3f || flight>.05f) && chestLow<chest-.08f*scale && rumpLow<rump-.06f*scale,
                        Activity.Spin => lifts[0]>=2 && lifts[1]>=2 && lifts[2]>=2 && lifts[3]>=2,
                        Activity.Rise => top[0]>.13f*scale && top[1]>.13f*scale && top[2]<.02f && top[3]<.02f && chestHigh>chest+.06f*scale,
                        Activity.Offer => chestLow<chest-.035f*scale && top[near]>.03f*scale && top[1-near]<.02f,
                        Activity.Look when beat>.6f => top[near]>.025f*scale && top[1-near]<.02f && Mathf.Abs(rumpLow-rump)<.02f,
                        Activity.Greet or Activity.Watch or Activity.Doze or Activity.Groom => rumpLow<rump-.03f*scale && top[0]<.03f && top[1]<.03f,
                        Activity.Sniff => beat<.3f ? top[0]<.02f && top[1]<.02f : top[near]>.03f*scale && top[1-near]<.02f,
                        _ => top[0]<.02f && top[1]<.02f && Mathf.Abs(rumpLow-rump)<.02f
                    };
                    if (!good) throw new Exception(seen);
                    Object.DestroyImmediate(rig.Root.gameObject);
                }
        }

        static void CheckMoods(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=600;
            StallCatRoute.Temper Of(int energy,int trust,int play,int fear) =>
                StallCatRoute.Temper.From(new JArray(energy,trust,play,fear));
            var calm=Of(70,0,35,0);
            if (calm.Weary+calm.Fond+calm.Lively+calm.Wary>.02f) throw new Exception("An ordinary day already shows");
            var moods=new[]{("ordinary",calm),("tired",Of(4,0,30,0)),("fond",Of(70,80,35,0)),("lively",Of(95,10,95,0)),("wary",Of(60,-20,30,90))};
            var walk=new JObject {
                ["mode"]="Explore",["act"]="Look",["start"]=0,["span"]=300,["turn"]=0,["from"]=new JArray(-1.5f,-3.6f),["to"]=new JArray(2,-3.6f),
                ["yaw"]=90,["heading"]=90,["actor"]=0,["prop"]=-1,["side"]=0,["beat"]=.5f,["rolling"]=false
            };
            var tails=new Dictionary<string,float>();
            var heads=new Dictionary<string,float>();
            foreach (var (name,mood) in moods)
            {
                var rig=new StallCatRig(scene,owned);
                var tail=Named(rig,"Tail5")[0];
                var roam=new StallCatRoam();
                Pose p=default;
                float high=0, head=0;
                for (int i=0;i<250;i++)
                {
                    p=roam.Sample(walk,i*.02,.02f,p,i>0);
                    p.Mood=mood;
                    rig.Animate(p,i*.02f,.02f,null,0,0,true);
                    if (i<150) continue;
                    high+=(tail.position.y-p.At.y)/100;
                    head+=(rig.Head.position.y-p.At.y)/100;
                }
                tails[name]=high; heads[name]=head;
                Object.DestroyImmediate(rig.Root.gameObject);
            }
            string seen=string.Join(", ",Array.ConvertAll(moods,m=>$"{m.Item1} tail {tails[m.Item1]:F3} head {heads[m.Item1]:F3}"));
            if (!(tails["wary"]<tails["ordinary"]-.02f && tails["tired"]<tails["ordinary"]-.01f && tails["fond"]>tails["ordinary"]+.004f &&
                  heads["wary"]<heads["ordinary"]-.008f && heads["tired"]<heads["ordinary"]-.004f)) throw new Exception(seen);
            Debug.Log($"PASS {seen}");

            // A new mood arrives with a plan or a stay, all at once.
            foreach (bool indoors in new[]{false,true})
            {
                var rig=new StallCatRig(scene,owned);
                var pops=new Teleports(rig);
                var roam=new StallCatRoam();
                Pose p=default;
                for (int frame=0;frame<6*hz;frame++)
                {
                    double t=frame/(double)hz;
                    p=indoors ? route.Sample(21+t) : roam.Sample(walk,t,1f/hz,p,frame>0);
                    p.Mood=moods[(int)(t/.75)%moods.Length].Item2;
                    rig.Animate(p,(float)t,1f/hz,null,0,0,true);
                    pops.Sample(t);
                }
                Smooth(indoors ? "mood changes at the counter" : "mood changes on a walk",pops);
                Object.DestroyImmediate(rig.Root.gameObject);
            }
        }

        static void CheckHabitCues()
        {
            foreach (int fps in new[]{30,60,144})
                foreach (float side in new[]{-1f,1f})
                {
                    (int left,int right,int thrown,int shaken,int sounds) Watch(Activity act,float beat)
                    {
                        var cues=new StallCatCues();
                        int sounds=0;
                        cues.Play=(sound,volume)=>sounds++;
                        var plan=Habit(act,0,.5f,Vector2.zero,0,0,side,beat);
                        var roam=new StallCatRoam();
                        Pose p=default;
                        int left=0, right=0, thrown=0, shaken=0;
                        for (int i=0;i<(int)plan["span"]*fps/50;i++)
                        {
                            double t=i/(double)fps;
                            p=roam.Sample(plan,t,1f/fps,p,i>0);
                            cues.Step(p,t,(float)t+50,false,false,false,false,false);
                            if ((cues.SnowPaws&1)!=0) left++;
                            if ((cues.SnowPaws&2)!=0) right++;
                            if (cues.Thrown) thrown++;
                            if (cues.Shaken) shaken++;
                        }
                        return (left,right,thrown,shaken,sounds);
                    }
                    var dig=Watch(Activity.Dig,.5f);
                    if (dig.left<3 || dig.right<3 || dig.thrown<6 || dig.sounds<6) throw new Exception($"Dig at {fps} fps {dig}");
                    var shake=Watch(Activity.Shake,.5f);
                    if (shake.shaken!=1 || shake.thrown!=0 || shake.sounds<1) throw new Exception($"Shake at {fps} fps {shake}");
                    var scoop=Watch(Activity.Sniff,.6f);
                    if ((side<0 ? scoop.left : scoop.right)!=1 || (side<0 ? scoop.right : scoop.left)!=0) throw new Exception($"Scoop at {fps} fps {scoop}");
                    var plain=Watch(Activity.Sniff,.1f);
                    if (plain.left+plain.right!=0) throw new Exception($"Sniff without a scoop threw snow {plain}");
                    foreach (var act in new[]{Activity.Scratch,Activity.Flick,Activity.Swat})
                        if (Watch(act,.5f) is var seen && (seen.sounds<1 || seen.left+seen.right+seen.shaken>0)) throw new Exception($"{act} at {fps} fps {seen}");
                    foreach (var act in new[]{Activity.Sneeze,Activity.Groom,Activity.Watch,Activity.Rise,Activity.Offer})
                        if (Watch(act,.7f) is var seen && (seen.sounds<1 || seen.thrown+seen.shaken>0)) throw new Exception($"{act} at {fps} fps {seen}");
                    var twice=Watch(Activity.Sneeze,.7f);
                    var once=Watch(Activity.Sneeze,.3f);
                    if (twice.sounds!=2*once.sounds) throw new Exception($"Sneezes at {fps} fps {once} {twice}");
                    var roll=Watch(Activity.Roll,.5f);
                    if (roll.shaken!=1 || roll.sounds<2) throw new Exception($"Roll at {fps} fps {roll}");
                    var doze=Watch(Activity.Doze,.7f);
                    if (doze.sounds+doze.left+doze.right>0) throw new Exception($"Doze at {fps} fps {doze}");
                }
        }

        static readonly System.Reflection.BindingFlags Hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;

        // A planner that behaves the same way every time.
        static StallCatRoam Seeded(int seed)
        {
            var planner=new StallCatRoam();
            typeof(StallCatRoam).GetField("random",Hidden).SetValue(planner,new System.Random(seed));
            return planner;
        }

        // A friend stands about for four minutes. Sooner or later the cat
        // digs up the yarn, carries it over and offers it.
        static void CheckGift(Transform scene,List<Object> owned,StallCatRoute route)
        {
            const int hz=60;
            int offers=0, stays=0, carried=0;
            float farthest=0, widest=0, worst=0;
            string where="";
            for (int seed=0;seed<8;seed++)
            {
                var planner=Seeded(seed);
                var rig=new StallCatRig(scene,owned);
                var pops=new Teleports(rig);
                Pose last=default;
                Vector3? planned=null;
                var order=new List<Activity>();
                var friend=new Vector3(.9f,.016f,-3.4f);
                for (int i=0;i<240*hz;i++)
                {
                    float t=i/(float)hz;
                    foreach (var (name,value) in new[]{("trust",.8f),("play",.8f),("energy",.8f)})
                        typeof(StallCatRoam).GetField(name,Hidden).SetValue(planner,value);
                    var p=planner.Local(route,11.54+t,1f/hz,friend,Vector3.forward,Vector3.zero);
                    if (i>0 && (p.At-last.At).magnitude>(p.Jumping || last.Jumping ? .09f : .0355f)) throw new Exception($"Jumped {(p.At-last.At).magnitude} m at {t} s, seed {seed}");
                    // The gait hides a plan that starts somewhere else.
                    Vector3? plan=planner.Outside ? planner.Evaluate(11.54+t).At : null;
                    if (plan is { } now && planned is { } then && (now-then).magnitude>.0355f) throw new Exception($"The plan jumped {(now-then).magnitude} m at {t} s, seed {seed}");
                    planned=plan;
                    rig.LegDistance=Vector3.ProjectOnPlane(friend-p.At,Vector3.up).magnitude;
                    rig.Animate(p,t,1f/hz,friend+.7f*Vector3.up,0,0,true);
                    pops.Sample(t);
                    if (p.Mode!=StallCatRoam.Intent.None && (order.Count==0 || p.Act!=last.Act))
                    {
                        order.Add(p.Act);
                        int n=order.Count;
                        if (p.Act==Activity.Fetch) carried++;
                        if (p.Act==Activity.Fetch && (n<2 || order[n-2]!=Activity.Dig)) throw new Exception($"Yarn out of thin air after {(n<2 ? "nothing" : order[n-2].ToString())}, seed {seed}");
                        if (p.Act==Activity.Offer) offers++;
                    }
                    if (p.Act==Activity.Offer && p.Rest>.99f)
                    {
                        var d=friend-p.At;
                        farthest=Mathf.Max(farthest,d.magnitude);
                        widest=Mathf.Max(widest,Mathf.Abs(Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg)));
                    }
                    last=p;
                }
                if (order.Contains(Activity.Offer)) stays++;
                if (pops.Worst>worst) { worst=pops.Worst; where=$"seed {seed}: {pops.Where}"; }
                Object.DestroyImmediate(rig.Root.gameObject);
            }
            string seen=$"{offers} offers in {stays} of 8 stays, {carried} carried over, from {farthest:F2} m and {widest:F0} degrees off at most, worst jolt {worst*1000:F0} mm, {where}";
            if (stays<6 || carried<offers || offers>24 || farthest>1.15f || widest>40 || worst>.08f) throw new Exception(seen);
            Debug.Log($"PASS {seen}");
        }

        // The friend walks off for good, once while the yarn is on its way to
        // them and once in the middle of an ordinary visit.
        static void CheckDeparture(StallCatRoute route)
        {
            int alone=0, watched=0;
            foreach (bool gift in new[]{true,false})
                for (int seed=0, more=8;seed<40 && more>0;seed++)
                {
                    var planner=Seeded(seed);
                    void Set(string name,object value) => typeof(StallCatRoam).GetField(name,Hidden).SetValue(planner,value);
                    if (!gift) Set("fetchAfter",1e9);
                    var friend=new Vector3(.9f,.016f,-3.4f);
                    var away=new Vector3(seed%2==0 ? 1 : -1,0,-1).normalized;
                    float left=-1;
                    Pose last=default;
                    for (int i=0;i<240*50;i++)
                    {
                        float t=i*.02f;
                        foreach (string name in new[]{"trust","play","energy"}) Set(name,.8f);
                        bool gone=(friend-last.At).magnitude>6;
                        var p=planner.Local(route,11.54+t,.02f,gone ? null : friend,Vector3.forward,left<0 ? Vector3.zero : 3*away);
                        if (left<0 && (gift ? p.Act==Activity.Fetch && p.Walk>.3f : t>20+2*seed && p.Mode!=StallCatRoam.Intent.None && (friend-p.At).magnitude<1.5f)) { left=t; more--; }
                        if (left>=0)
                        {
                            friend+=.06f*away;
                            if (gift && last.Act==Activity.Fetch && p.Act!=Activity.Fetch)
                            {
                                if (p.Act!=Activity.Offer) throw new Exception($"Dropped the yarn for {p.Act}, seed {seed}");
                                alone++;
                                break;
                            }
                            var d=friend-p.At;
                            bool outside=Mathf.Abs(friend.x)>3.7f || friend.z<-5.6f;
                            if (!gift && outside && p.Mode==StallCatRoam.Intent.Rest && p.Act is Activity.Greet or Activity.Look && p.PathAge>.9f &&
                                Mathf.Abs(Mathf.DeltaAngle(p.Yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg))<30) { watched++; break; }
                            if (t-left>9) break;
                        }
                        last=p;
                    }
                }
            string seen=$"{alone} games alone and {watched} long looks in 8 departures each";
            if (alone<8 || watched<5) throw new Exception(seen);
            Debug.Log($"PASS {seen}");
        }

        // Without a room the visitor's own game decides.
        static void CheckRoutine(Transform scene,List<Object> owned,StallCatRoute route)
        {
            var orders=new HashSet<string>();
            var habits=new Dictionary<Activity,int>();
            var ways=new Dictionary<string,int>();
            int stops=0, repeats=0;
            for (int visit=0;visit<12;visit++)
            {
                var planner=Seeded(visit);
                Pose last=default;
                Vector3? planned=null;
                string order="";
                Activity previous=Activity.Bell;
                double from=1000*visit;
                for (int i=0;i<300*50;i++)
                {
                    var p=planner.Local(route,from+i*.02,.02f,null,Vector3.forward,Vector3.zero);
                    if (i>0 && (p.At-last.At).magnitude>(p.Jumping || last.Jumping ? .1f : .042f)) throw new Exception($"Jumped {(p.At-last.At).magnitude} m at {i*.02f} s");
                    Vector3? plan=planner.Outside ? planner.Evaluate(from+i*.02).At : null;
                    if (plan is { } now && planned is { } then && (now-then).magnitude>.042f) throw new Exception($"The plan jumped {(now-then).magnitude} m at {i*.02f} s");
                    planned=plan;
                    bool still=p.Mode==StallCatRoam.Intent.Rest || p.Mode==StallCatRoam.Intent.Sniff || p.Mode==StallCatRoam.Intent.Pounce;
                    if (still && (last.Mode!=p.Mode || p.PathAge<last.PathAge))
                    {
                        stops++;
                        if (p.Act==previous) repeats++;
                        previous=p.Act;
                        habits[p.Act]=(habits.TryGetValue(p.Act,out int n) ? n : 0)+1;
                    }
                    if (p.Mode==StallCatRoam.Intent.None && !p.Jumping && p.Walk==0 && last.Jumping)
                    {
                        string place=p.OnBlanket ? "B" : p.OnCounter ? "C" : p.Inside ? "I" : "S";
                        order+=place;
                    }
                    if (p.Mode==StallCatRoam.Intent.Home) previous=Activity.Bell;
                    if (p.Mode==StallCatRoam.Intent.None && last.Mode==StallCatRoam.Intent.Home) order+="|";
                    last=p;
                }
                foreach (var part in order.Split('|')) ways[part]=(ways.TryGetValue(part,out int k) ? k : 0)+1;
                orders.Add(order);
            }
            int most=0;
            foreach (var n in habits.Values) most=Mathf.Max(most,n);
            string seen=$"{stops} stops of {habits.Count} kinds, at most {most} alike, {repeats} repeats, {orders.Count} different visits, ways {string.Join(" ",ways.Keys)}";
            if (habits.Count<19 || most>.35f*stops || repeats>0 || ways.Count<3 || orders.Count<3) throw new Exception(seen);
            Debug.Log($"PASS {seen}");

            // Visitors to a room without a cat share only its clock.
            var a=new StallCatRoam();
            var b=new StallCatRoam();
            for (double t=0;t<11.5;t+=.02)
            {
                var p=a.Local(route,7*route.Period+t,.02f,null,Vector3.forward,Vector3.zero,true);
                var q=b.Local(route,7*route.Period+t,.02f,null,Vector3.forward,Vector3.zero,true);
                if ((p.At-q.At).sqrMagnitude>0 || p.Act!=q.Act || (p.At-route.Sample(t).At).sqrMagnitude>1e-5f)
                    throw new Exception($"Two visitors disagree at {t}");
            }
        }
    }
}
#endif
