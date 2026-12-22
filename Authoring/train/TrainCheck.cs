// Offline regression fixture. Only run in a separate batch-mode player with --train-check.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using Photon.Realtime;
using UnityEngine;

[BepInPlugin("starlight.test.train", "Express checks", "1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class TrainCheck : BaseUnityPlugin
{
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    readonly List<string> results = new List<string>();
    object train, track, hall;
    GameObject root;
    bool checking;
    Action step;
    Func<float> progress;
    Func<float,Vector3> at;
    Func<float,float,float> delta;
    static object Read(object o,string key) => o.GetType().GetField(key,Members).GetValue(o);
    static void Write(object o,string key,object value) => o.GetType().GetField(key,Members).SetValue(o,value);
    static object Call(object o,string name,params object[] args) => o.GetType().GetMethod(name,Members).Invoke(o,args);
    static T Bind<T>(object o,string name) where T:Delegate => (T)o.GetType().GetMethod(name,Members).CreateDelegate(typeof(T),o);
    static void Require(bool test,string message) { if(!test)throw new Exception(message); }

    void Awake()
    {
        checking=Application.isBatchMode && Array.Exists(Environment.GetCommandLineArgs(),x=>x=="--train-check");
        // In an offline copy the game's Steam bootstrap can request an early exit.
        if(checking)Application.wantsToQuit+=AllowQuit;
    }
    bool AllowQuit()=>!checking;
    IEnumerator Start()
    {
        if(!checking)yield break;
        yield return new WaitForSecondsRealtime(2);
        BaseUnityPlugin mod;
        try
        {
            mod=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance;
            // Mirror the railway portion of PrepareVenue in isolation from the main menu.
            Type Model(string name)=>mod.GetType().Assembly.GetType("StarlightCabaret."+name,true);
            object Create(string name,params object[] args)=>Activator.CreateInstance(Model(name),args);
            void Attach(string name,params object[] args)=>Call(root.AddComponent(Model(name)),"Bind",args);
            root=new GameObject("Starlight Cabaret");
            root.SetActive(false);
            root.transform.position=(Vector3)mod.GetType().GetField("Origin",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            hall=Create("VenueModel",root);
            train=Create("ExcursionTrain",hall,new Action<Vector3,Quaternion>((p,q)=>{}));
            track=Read(train,"track");
            Attach("TrainVisuals",train);
            Attach("TrainRoute",train,hall);
            Model("RouteSights").GetField("ProbeShowAll",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,true);
            Attach("RouteSights",train,hall);
            Attach("Grounds",hall);
            Attach("EstateLife",hall,Create("WinterglassLine",hall),Create("MidnightPost",hall));
            root.SetActive(true);
            Call(hall,"SetVisible",false);
            Physics.SyncTransforms();
            step=Bind<Action>(train,"FixedStep");
            progress=Bind<Func<float>>(train,"get_TravelDistance");
            at=Bind<Func<float,Vector3>>(track,"At");
            delta=Bind<Func<float,float,float>>(track,"Delta");
        }
        catch(Exception ex){Finish(ex);yield break;}
        // Allow Start on the route scenery, then reproduce the venue visibility transition.
        yield return null;
        yield return null;
        Exception error=null;
        var mode=Physics.simulationMode;
        float dt=Time.fixedDeltaTime;
        try
        {
            Call(hall,"SetVisible",true);
            Physics.SyncTransforms();
            Photograph(root.transform.Find("Noel Express rigidbody"));
            CheckModels();
            Physics.simulationMode=SimulationMode.Script;
            foreach(int hz in new[]{50,40,30,60})Lap(hz);
            CheckNative(mod);
            Call(hall,"Dispose");
        }
        catch(Exception ex){error=ex;}
        Physics.simulationMode=mode;
        Time.fixedDeltaTime=dt;
        // Finish on the measurement frame. Unity retires the scene on exit.
        Finish(error);
    }

    // Same platform framing across builds, plus a view from the other side in low light.
    void Photograph(Transform engine,string view=null)
    {
        var light=new GameObject("Inspection light").AddComponent<Light>();
        light.type=LightType.Directional;
        light.intensity=1.35f;
        light.transform.rotation=Quaternion.Euler(39,49,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=Color.white*.58f;
        RenderSettings.fog=false;
        var cam=new GameObject("Inspection camera").AddComponent<Camera>();
        cam.enabled=false;
        cam.nearClipPlane=.06f;
        cam.farClipPlane=100;
        cam.fieldOfView=38;
        cam.transform.position=engine.TransformPoint(-5.6f,2.35f,-4.65f);
        cam.transform.LookAt(engine.TransformPoint(0,1.55f,0));
        var prior=RenderTexture.active;
        var target=RenderTexture.GetTemporary(1120,680,24);
        var shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture=target;
            void Capture(string file)
            {
                cam.Render(); // Warm the materials before reading the inspection frame.
                cam.Render();
                RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                shot.Apply();
                File.WriteAllBytes(file,shot.EncodeToJPG(94));
            }
            if(view==null)Capture("TrainCheck.jpg");
            light.intensity=.3f;
            light.color=new Color(.58f,.71f,1f);
            light.transform.rotation=Quaternion.Euler(33,-36,0);
            RenderSettings.ambientLight=new Color(.14f,.18f,.32f);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.026f,.057f,.12f);
            cam.transform.position=engine.TransformPoint(5.7f,2.1f,-4.9f);
            cam.transform.LookAt(engine.TransformPoint(0,1.60f,0));
            if(view==null)Capture("TrainDusk.jpg");
            else
            {
                light.intensity=.68f;
                RenderSettings.ambientLight=new Color(.32f,.38f,.55f);
                cam.fieldOfView=48;
                Vector3 eye=view=="Crossing"?new Vector3(12,4.2f,8):new Vector3(39,13,-63);
                Vector3 aim=view=="Crossing"?new Vector3(3.5f,1.25f,0):new Vector3(26.8f,1.4f,-52);
                cam.transform.position=engine.TransformPoint(eye);
                cam.transform.LookAt(engine.TransformPoint(aim));
                Capture(view+".jpg");
            }
        }
        finally
        {
            cam.targetTexture=null;
            RenderTexture.active=prior;
            RenderTexture.ReleaseTemporary(target);
            Destroy(shot);
            Destroy(cam.gameObject);
            Destroy(light.gameObject);
        }
    }

    void CheckModels()
    {
        var engine=root.transform.Find("Noel Express rigidbody");
        Require(engine.Find("Excursion engine").GetComponentInChildren<Renderer>().enabled,"missing fitted engine");
        Require(!engine.Find("Route model route_loco"),"two locomotive bodies");
        Require(engine.Find("Route firebox door") && engine.Find("Chimney exhaust"),"missing firebox or steam");
        var steam=engine.Find("Chimney exhaust").position;
        Require(Vector3.Distance(steam,engine.Find("Express chimney sparks").position)<.1f,"sparks outside the stack");
        var chassis=engine.Find("Express fitted chassis").GetComponent<MeshFilter>();
        var rim=chassis.transform.InverseTransformPoint(steam);
        var lip=chassis.sharedMesh.vertices;
        Require(Array.Exists(lip,v=>Mathf.Abs(v.y-rim.y)<.002f && Mathf.Abs(v.x-rim.x)<.002f &&
            Mathf.Abs(v.z-rim.z-.27f)<.002f),"exhaust does not line up with the brass rim");
        Require(Vector3.Distance(engine.Find("Express headlamp").localPosition,new Vector3(0,2.242f,-2.235f))<.002f,
            "headlamp behind the glass");
        var count=engine.Find("Excursion engine").GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3;
        results.Add($"Tripo body {count} triangles, flue and forward lamp aligned");
        var dresses=root.GetComponentsInChildren(train.GetType().Assembly.GetType("StarlightCabaret.TrainDress"),true);
        Require(dresses.Length==5,"missing coach");
        foreach(var d in dresses)
            foreach(var field in new[]{"pivot","lamp"})
                Require(Read(d,field) is Transform t && t.IsChildOf(d.transform),d.name+" missing "+field);
        results.Add("One fitted locomotive, aligned exhaust, five independent lanterns");
    }

    void Lap(int hz)
    {
        Time.fixedDeltaTime=1f/hz;
        var engine=(Rigidbody)Read(train,"body");
        float length=Bind<Func<float>>(track,"get_Length")();
        float travel=0,bend=0,home=0,cruise=0,peak=0,slowest=99;
        var speed=Bind<Func<float>>(train,"get_Speed");
        // One order, one whole lap: there is no stop but the platform it leaves.
        foreach(int order in new[]{-2})
        {
            Write(train,"soloDirection",order);
            float target=0;
            int settled=0;
            for(int i=0;i<100*hz && settled<hz;i++)
            {
                float before=progress();
                step();
                Physics.Simulate(Time.fixedDeltaTime);
                travel+=delta(before,progress());
                float s=progress(),pace=speed();
                peak=Mathf.Max(peak,pace);
                if(s>30 && s<37)bend=Mathf.Max(bend,pace);
                if(s>15 && s<length-15)slowest=Mathf.Min(slowest,pace);
                if(s>260 && s<271)home=Mathf.Max(home,pace);
                if(s>80 && s<100)cruise=Mathf.Max(cruise,pace);
                settled=travel>length/2 && Mathf.Abs(delta(progress(),target))<.055f && engine.linearVelocity.magnitude<.01f?settled+1:0;
            }
            Require(settled==hz && Mathf.Abs(travel-length)<.15f,$"{hz} Hz missed stop {target} after {travel} m");
            results.Add($"{hz} Hz stop {target:F2} m, error {Mathf.Abs(delta(progress(),target)):F3} m, trip {travel:F2} m");
        }
        results.Add($"{hz} Hz peak speeds in m/s, south bend {bend:F2}, open line {cruise:F2}, home bend {home:F2}, whole lap {peak:F2}");
        Require(peak<4.7f,"unexpected surge during lap");
        Require(slowest>2.5f,"the train stopped or crept on the open line");
        Require(Mathf.Abs(bend-2.65f)<.06f && Mathf.Abs(home-3.1f)<.06f && Mathf.Abs(cruise-4.6f)<.06f,"unexpected line speeds");
    }

    // Synthetic room state only. No transport or service connection is started.
    sealed class LocalRoom : Room { public LocalRoom():base("train-check",new RoomOptions(),true){} }
    void CheckNative(BaseUnityPlugin mod)
    {
        var native=mod.GetComponent(train.GetType().Assembly.GetType("StarlightCabaret.NativeCabaretClient"));
        Require(Read(native,"client")==null,"expected an offline player");
        var client=new LoadBalancingClient();
        var room=new LocalRoom();
        typeof(LoadBalancingClient).GetProperty("CurrentRoom",Members).SetValue(client,room);
        typeof(LoadBalancingClient).GetProperty("State",Members).SetValue(client,ClientState.Joined);
        Require(client.InRoom,"offline room setup failed");
        Time.fixedDeltaTime=.02f;
        Write(native,"client",client);
        Write(native,"active",true);
        try
        {
            Write(native,"received",Time.unscaledTime);
            room.CustomProperties["StarlightCabaret.loop.seat19"]=7;
            var visuals=root.GetComponent(train.GetType().Assembly.GetType("StarlightCabaret.TrainVisuals"));
            var extras=root.GetComponent(train.GetType().Assembly.GetType("StarlightCabaret.RouteExtras"));
            var decks=Bind<Func<int,Rigidbody>>(train,"CarBody");
            var frame=Bind<Func<float,Quaternion>>(track,"Frame");
            var drivers=(Transform[,])Read(visuals,"wheels");
            var axleOffsets=(float[])Read(visuals,"driverZ");
            float maxRise=0,worst=0;
            // Reproduce a first packet at either station, on each sharp bend, on
            // the grade, and while the rear of a braked train occupies the road.
            foreach(float start in new[]{25.6f,31.1f,39.3f,73f,270f,0f,121f})
            {
                Write(train,"netStamp",0);
                room.CustomProperties["StarlightCabaret.loop.motion"]=new[]{1,Mathf.RoundToInt(start*1000),start==121?4600:0,1};
                step();
                Physics.Simulate(.02f);
                Call(visuals,"LateUpdate");
                // Each synthetic join starts with an uninitialised crossing.
                // Carrying the preceding join's animation samples a moving gate.
                Write(extras,"armPhase",-1f);
                Call(extras,"Update");
                if(start==39.3f)Photograph(root.transform,"Bend");
                if(start==73f)Photograph(root.transform.Find("Route level crossing"),"Crossing");
                if(start==25.6f || start==73f)
                {
                    var gates=(Transform[])Read(extras,"arms");
                    for(int k=0;k<2;k++)
                    {
                        // Probe the striped arm pointing across the road, not its counterweight.
                        float towardRoad=k==0?-1f:1f;
                        var tip=gates[k].TransformPoint(0,0,towardRoad*4);
                        var local=gates[k].parent.parent.InverseTransformPoint(tip);
                        Require(start==73f ? towardRoad*local.z>1.6f : tip.y-gates[k].position.y>3.9f,"gate "+k+" at "+start);
                    }
                }
                for(int i=0;i<4;i++)
                {
                    float ax=start-axleOffsets[i];
                    for(int side=0;side<2;side++)
                    {
                        var wanted=at(ax)+frame(ax)*new Vector3(side==0?-.59f:.59f,.615f,0);
                        worst=Mathf.Max(worst,Vector3.Distance(drivers[side,i].position,root.transform.TransformPoint(wanted)));
                    }
                }
                for(int c=0;c<5;c++)
                {
                    var car=decks(c);
                    float s=start-5.3f-c*5.65f;
                    var front=at(s+1.52f);var rear=at(s-1.52f);
                    var expected=(front+rear)*.5f;expected.y=at(s).y;
                    Require(car.gameObject.activeInHierarchy && Vector3.Distance(car.position,root.transform.TransformPoint(expected))<.002f,"wrong car "+c+" at "+start);
                    Require(car.linearVelocity.magnitude<.01f && (car.rotation*Vector3.up-Vector3.up).sqrMagnitude<1e-6f,"late join swept or tipped car "+c);
                    maxRise=Mathf.Max(maxRise,Mathf.Abs(front.y-rear.y));
                    var gear=car.transform.Find("Running gear");
                    for(int i=0;i<4;i++)
                    {
                        float ax=s+(i<2?1.52f:-1.52f);
                        var wheel=gear.Find("Coach wheel "+i);
                        var wanted=at(ax)+frame(ax)*new Vector3(i%2==0?-.59f:.59f,.511f,0);
                        worst=Mathf.Max(worst,Vector3.Distance(wheel.position,root.transform.TransformPoint(wanted)));
                    }
                }
            }
            Require(worst<.002f,"wheel offset "+worst);
            results.Add($"Seven join positions, 28 wheels within {worst*1000:F2} mm of their targets, both crossing gates checked");
            Require(maxRise>.02f,"expected a slope on the test section");
            var args=new object[]{7,Vector3.zero};
            Require((bool)Call(train,"NativeRiderCenter",args),"last rider missing");
            var last=decks(4).transform;
            Require(Vector3.Distance((Vector3)args[1],last.TransformPoint(.48f,2.15f,1.03f))<.002f,"last berth misaligned");
            results.Add($"Mid-lap join, five level coaches, axle rise up to {maxRise:F3} m, rear passenger in berth 19");

            // Before the room clock has been established, the cold fallback
            // must stop extrapolating at the shared clock's 250 ms limit.
            var speed=Bind<Func<float>>(train,"get_Speed");
            var controlSpeed=Bind<Func<float>>(train,"get_ControlSpeed");
            room.CustomProperties["StarlightCabaret.loop.direction"]=1;
            Write(native,"serverTick",200UL);
            Write(native,"received",Time.unscaledTime-1);
            room.CustomProperties["StarlightCabaret.loop.motion"]=new[]{4000,70000,4600,1};
            step();Physics.Simulate(.02f);
            Require(speed()==0 && Mathf.Abs(progress()-71.15f)<.003f,"stale train kept moving");
            Require(controlSpeed()>4.59f,"frozen display offered boarding instead of the brake");
            Require((float)Read(train,"projectedSpeed")>4.59f,"outage lost the takeover speed");
            // A late sample describes a position behind the one already drawn.
            // The correction must slow the coach without reversing it.
            float before=progress();
            Write(native,"serverTick",210UL);
            Write(native,"received",Time.unscaledTime);
            room.CustomProperties["StarlightCabaret.loop.motion"]=new[]{4200,70920,4600,1};
            step();Physics.Simulate(.02f);
            float advance=delta(before,progress());
            Require(advance>=.0735f && advance<=.0921f,"late sample pulled the carriage backwards");
            // A short blackout left the guest about 1.8 m behind the host
            // in the live trial. Recover without a single-frame jump.
            before=progress();
            Write(native,"serverTick",233UL);
            room.CustomProperties["StarlightCabaret.loop.motion"]=new[]{4660,73036,4600,1};
            step();Physics.Simulate(.02f);
            float catchUp=delta(before,progress());
            Require(catchUp>.092f&&catchUp<=.129f,"short loss caused a jump instead of bounded catch-up");
            Write(native,"serverTick",250UL);
            Write(native,"received",Time.unscaledTime);
            room.CustomProperties["StarlightCabaret.loop.motion"]=new[]{5000,74600,4600,1};
            step();Physics.Simulate(.02f);
            Require(Mathf.Abs(speed()-4.6f)<.001f && Mathf.Abs(progress()-74.6f)<.003f,"train failed to resume");
            Require(decks(0).linearVelocity.magnitude<.01f,"recovery swept the coach through the gap");
            results.Add($"Outage preserves braking and takeover speed, late step {advance:F4} m, catch-up step {catchUp:F4} m, long gap without sweep");

            // The general clock has already stopped advancing during a 320 ms
            // gap. The filtered motion clock still knows the age of the sample.
            var props=train.GetType().Assembly.GetType("StarlightCabaret.NativeProps",true);
            const BindingFlags statics=BindingFlags.Static|BindingFlags.NonPublic;
            var reset=props.GetMethod("ClockReset",statics);
            var observe=props.GetMethod("Clock",statics);
            try
            {
                Write(native,"received",Time.unscaledTime-.32f);
                reset.Invoke(null,null);
                observe.Invoke(null,new object[]{266UL});
                before=progress();
                step();Physics.Simulate(.02f);
                Require(speed()>4.59f&&delta(before,progress())>.07f,"320 ms gap froze the express");
                reset.Invoke(null,null);
                observe.Invoke(null,new object[]{300UL});
                step();Physics.Simulate(.02f);
                before=progress();
                step();Physics.Simulate(.02f);
                Require(speed()==0&&Mathf.Abs(delta(before,progress()))<.001f,"expired motion kept drifting");
                results.Add("A 320 ms gap keeps the express moving, a one-second outage holds position");
            }
            finally { reset.Invoke(null,null); }

            // Half a second of constant-speed projection would put this train
            // beyond the old halt of a server from before 2.34.42 (this room announces no "train_round"). Follow its curve.
            var approach=new object[]{25.50f,.57f,.50f,-2,5.30f};
            float stop=(float)Call(train,"ProjectMotion",approach);
            Require(stop>=25.54f&&stop<=25.60f&&(float)approach[1]<.001f,"late sample overshot the old halt");
            var stopped=new object[]{stop,0f,.50f,1,5.30f};
            Require((float)Call(train,"ProjectMotion",stopped)==stop,"old stationary packet started moving");
            results.Add("Delayed approach stops at "+stop.ToString("F3")+" m and waits for motion before departing");
        }
        finally { Write(native,"active",false);Write(native,"client",null); }
    }
    void Finish(Exception error)
    {
        results.Add(error==null?"PASS":"FAIL "+error);
        checking=false;
        Application.wantsToQuit-=AllowQuit;
        try { File.WriteAllLines("TrainCheck.txt",results); }
        catch(Exception ex){Logger.LogError(ex);error=ex;}
        Application.Quit(error==null?0:1);
    }
}
