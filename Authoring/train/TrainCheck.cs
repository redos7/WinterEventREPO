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
        var mod=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance;
        try
        {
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
            Attach("RouteSights",train,hall);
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
        // Give Unity a frame to release the scene's meshes, materials and lights.
        yield return null;
        Finish(error);
    }

    // Same platform framing across builds, plus a view from the other side in low light.
    void Photograph(Transform engine)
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
        cam.farClipPlane=30;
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
                cam.Render();
                RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                shot.Apply();
                File.WriteAllBytes(file,shot.EncodeToJPG(94));
            }
            Capture("TrainCheck.jpg");
            light.intensity=.3f;
            light.color=new Color(.58f,.71f,1f);
            light.transform.rotation=Quaternion.Euler(33,-36,0);
            RenderSettings.ambientLight=new Color(.14f,.18f,.32f);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.026f,.057f,.12f);
            cam.transform.position=engine.TransformPoint(5.7f,2.1f,-4.9f);
            cam.transform.LookAt(engine.TransformPoint(0,1.60f,0));
            Capture("TrainDusk.jpg");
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
        float south=(float)Read(track,"South");
        float length=Bind<Func<float>>(track,"get_Length")();
        float travel=0;
        foreach(int order in new[]{-1,1})
        {
            Write(train,"soloDirection",order);
            float target=order<0?south:0;
            int settled=0;
            for(int i=0;i<100*hz && settled<hz;i++)
            {
                float before=progress();
                step();
                Physics.Simulate(Time.fixedDeltaTime);
                travel+=delta(before,progress());
                settled=Mathf.Abs(delta(progress(),target))<.055f && engine.linearVelocity.magnitude<.01f?settled+1:0;
            }
            Require(settled==hz && Mathf.Abs(travel-(order<0?south:length))<.15f,$"{hz} Hz missed stop {target} after {travel} m");
            results.Add($"{hz} Hz stop {target:F2} m, error {Mathf.Abs(delta(progress(),target)):F3} m, trip {travel:F2} m");
        }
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
            const float start=121;
            Write(native,"received",Time.unscaledTime);
            room.CustomProperties["StarlightCabaret.loop.motion"]=new[]{1,(int)(start*1000),4600,1};
            room.CustomProperties["StarlightCabaret.loop.seat19"]=7;
            step();
            Physics.Simulate(.02f);
            Call(root.GetComponent(train.GetType().Assembly.GetType("StarlightCabaret.TrainVisuals")),"LateUpdate");
            var decks=Bind<Func<int,Rigidbody>>(train,"CarBody");
            float maxRise=0;
            for(int c=0;c<5;c++)
            {
                var car=decks(c);
                float s=start-5.3f-c*4.9f;
                var expected=root.transform.position+at(s);
                Require(car.gameObject.activeInHierarchy && Vector3.Distance(car.position,expected)<.002f,"wrong car "+c);
                Require(car.linearVelocity.magnitude<.01f && (car.rotation*Vector3.up-Vector3.up).sqrMagnitude<1e-6f,"late join swept or tipped car "+c);
                float rise=at(s+1.52f).y-at(s-1.52f).y;
                maxRise=Mathf.Max(maxRise,Mathf.Abs(rise));
                var gear=car.transform.Find("Running gear");
                float tilt=gear.Find("Coach wheel 0").position.y-gear.Find("Coach wheel 2").position.y;
                Require(Mathf.Abs(tilt-rise)<.002f,"wheels off grade on coach "+c);
            }
            Require(maxRise>.02f,"expected a slope on the test section");
            var args=new object[]{7,Vector3.zero};
            Require((bool)Call(train,"NativeRiderCenter",args),"last rider missing");
            var last=decks(4).transform;
            Require(Vector3.Distance((Vector3)args[1],last.TransformPoint(.48f,2.15f,1.03f))<.002f,"last berth misaligned");
            results.Add($"Mid-lap join, five level coaches, axle rise up to {maxRise:F3} m, rear passenger in berth 19");
        }
        finally { Write(native,"active",false);Write(native,"client",null); }
    }
    void Finish(Exception error)
    {
        results.Add(error==null?"PASS":"FAIL "+error);
        checking=false;
        Application.wantsToQuit-=AllowQuit;
        File.WriteAllLines("TrainCheck.txt",results);
        Application.Quit(error==null?0:1);
    }
}
