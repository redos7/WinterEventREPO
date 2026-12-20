// Offline player check. Compile as a separate netstandard2.1 BepInEx plugin against the game's
// UnityEngine, BepInEx, Harmony and Newtonsoft.Json assemblies and install in a disposable profile.
// Use the supervised commands in ../UnityAudit/README.md for shader and fallback mesh checks.
// The check exits the player and writes DrinkPlayerCheck.json in the game folder.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

[BepInPlugin("starlight.test.drink.player", "Drink player check", "1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class DrinkPlayerCheck : BaseUnityPlugin
{
    const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
    const string PatchId = "starlight.test.drink.snapshots";
    static JArray snapshot;
    readonly JObject report = new JObject();
    readonly JArray readings = new JArray();
    readonly JArray successes = new JArray();
    readonly JArray failures = new JArray();
    Assembly mod;
    GameObject root;
    object drinks;
    bool running;

    Type T(string name) => mod.GetType("StarlightCabaret." + name, true);
    static object Field(object obj, string name) => obj.GetType().GetField(name, Flags).GetValue(obj);
    static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Flags).Invoke(obj, args);
    static bool Snapshot(ref JArray __result) { __result = snapshot; return false; }
    void Awake()
    {
        if(!Application.isBatchMode)return;
        running=true;
        Application.wantsToQuit+=AllowQuit;
    }
    bool AllowQuit()=>!running;
    void Check(bool ok, string description) => (ok ? successes : failures).Add(description);

    // Integrate horizontal cross sections using the measured wall profile and a plane taken
    // from the shader parameters or the fallback mesh, independent of the client's volume solver.
    static double MeasuredVolume(float[] wall, Vector3 normal, float distance)
    {
        const int steps = 1024;
        double sum = 0, b = wall[0], h = (wall[wall.Length-2] - b) / steps;
        double slope = Math.Sqrt(normal.x*normal.x + normal.z*normal.z);
        int j = 0;
        for (int i = 0; i < steps; i++)
        {
            double y = b + (i + .5) * h;
            while (j < wall.Length-4 && y >= wall[j+2]) j += 2;
            double r = wall[j+1] + (wall[j+3]-wall[j+1]) * (y-wall[j]) / (wall[j+2]-wall[j]);
            double cutoff = distance-normal.y*y;
            if (cutoff >= r*slope) sum += Math.PI*r*r*h;
            else if (cutoff > -r*slope) { double k = cutoff/(r*slope); sum += (Math.Acos(-k)+k*Math.Sqrt(1-k*k))*r*r*h; }
        }
        return sum;
    }
    void Measure(GameObject vessel, string phase, int sips)
    {
        var liquid = vessel.GetComponent(T("DrinkLiquid"));
        var kind = Field(Field(liquid,"shape"),"K");
        var renderer = vessel.transform.Find("Liquid").GetComponent<MeshRenderer>();
        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        Vector3 n;
        float distance;
        bool gpu=(bool)Field(liquid,"gpu");
        if(gpu)
        {
            var block=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            var plane=block.GetVector("_Plane");
            n=new Vector3(plane.x,plane.y,plane.z);
            distance=plane.w;
        }
        else
        {
            n=mesh.normals[0];
            var centre=mesh.vertices[0]-Vector3.right*(float)Field(kind,"Axis");
            distance=Vector3.Dot(centre,n);
        }
        var wall = (float[])Field(kind,"Wall");
        double full = MeasuredVolume(wall,Vector3.up,(float)Field(kind,"Level"));
        double actual = MeasuredVolume(wall,n,distance)/full;
        string label = Field(kind,"Name") + " " + phase;
        Check(renderer.enabled && mesh.GetIndexCount(0)>0 && Math.Abs(actual-sips/3.0)<.012, label+" visible volume");
        readings.Add(new JObject{["case"]=label,["gpu"]=gpu,["volumeFraction"]=actual,["target"]=sips/3.0});
    }
    static JArray NewSnapshot()
    {
        var entries = new JArray();
        for(int i=0;i<30;i++) entries.Add(new JObject{["prop"]=-1,["spilt"]=0,["sips"]=3,["spilled_empty"]=false});
        return entries;
    }
    void Tick() => Call(drinks,"Frame");
    void CheckMotion(GameObject vessel)
    {
        var liquid=vessel.GetComponent(T("DrinkLiquid"));
        var start=vessel.transform.localPosition;
        float minPeak=90,maxPeak=0;
        foreach(int hz in new[]{30,60,144})
        {
            vessel.transform.localPosition=start;
            Call(liquid,"SetContents",3,false,true);
            float peak=0,lean=0;
            // Move right 10 cm over 1/6 s and stop. Read the rendered normal in the upright glass.
            for(int frame=1;frame<=hz*4;frame++)
            {
                vessel.transform.localPosition=start+Vector3.right*Mathf.Min(.1f,.6f*frame/hz);
                Call(liquid,"Step",1f/hz,Vector3.zero,frame);
                var normal=(Vector3)Field(liquid,"Normal");
                lean=Mathf.Atan2(normal.x,normal.y)*Mathf.Rad2Deg;
                if(frame==hz/10)Check(lean>1,"liquid trails the moving glass at "+hz+" Hz");
                peak=Mathf.Max(peak,Mathf.Abs(lean));
            }
            minPeak=Mathf.Min(minPeak,peak);maxPeak=Mathf.Max(maxPeak,peak);
            Check(Mathf.Abs(lean)<.15f,"liquid settles at "+hz+" Hz");
            vessel.transform.localPosition=start+Vector3.right*5;
            Call(liquid,"Step",1f/hz,Vector3.zero,0);
            Check(Vector3.Angle((Vector3)Field(liquid,"Normal"),Vector3.up)<.15f,"teleport stays calm at "+hz+" Hz");
        }
        Check(maxPeak-minPeak<2,"peak lean within two degrees across frame rates");
        vessel.transform.localPosition=start;
        Call(liquid,"SetContents",3,false,true);
    }
    void CheckEmpty(GameObject v, bool spilled)
    {
        string key = v.name + (spilled?" spilled":" last sip");
        Check(!v.transform.Find("Liquid").GetComponent<MeshRenderer>().enabled,key+" hides liquid");
        var raft=v.transform.Find("Garnish");
        if(raft) Check(raft.gameObject.activeSelf!=spilled,key+" garnish");
        Check(v.transform.Find("Empty").gameObject.activeSelf!=spilled,key+" dregs");
        var steam=v.transform.Find("Steam"); if(steam) Check(!steam.GetComponent<ParticleSystem>().emission.enabled,key+" steam");
        var bubbles=v.transform.Find("Bubbles"); if(bubbles) Check(!bubbles.GetComponent<MeshRenderer>().enabled,key+" bubbles");
    }
    // Work from the actual child transforms, not the poses requested by the solver.
    static float Clearance(object shape, Vector3 point)
    {
        float height=point.y-(float)Field(shape,"Bottom");
        if(height<0)return height;
        float x=point.x-(float)Field(Field(shape,"K"),"Axis");
        float room=(float)Call(shape,"R",point.y)-Mathf.Sqrt(x*x+point.z*point.z);
        return Mathf.Min(room,height);
    }
    void CheckGarnish(GameObject cup)
    {
        var raft=cup.transform.Find("Garnish");
        if(!raft)return;
        var liquid=cup.GetComponent(T("DrinkLiquid"));
        var shape=Field(liquid,"shape");
        var hull=(Vector3[])Field(Field(shape,"Raft"),"Hull");
        var original=cup.transform.localRotation;
        float clearance=float.PositiveInfinity,minScale=1;
        foreach(int sips in new[]{3,2,1,0})
        foreach(int tilt in new[]{0,41,76})
        for(int yaw=0;yaw<360;yaw+=20)
        {
            cup.transform.localRotation=Quaternion.Euler(0,0,tilt)*Quaternion.Euler(0,yaw,0);
            Call(liquid,"SetContents",sips,false,true);
            minScale=Mathf.Min(minScale,raft.localScale.x);
            foreach(var q in hull)
            {
                var p=raft.localPosition+raft.localRotation*Vector3.Scale(q,raft.localScale);
                clearance=Mathf.Min(clearance,Clearance(shape,p));
            }
        }
        Check(clearance>=0 && minScale>.99f,cup.name+" garnish stays inside at full size");
        readings.Add(new JObject{["case"]=cup.name+" garnish",["clearanceMm"]=1000*clearance,["minScale"]=minScale});
        cup.transform.localRotation=original;
        Call(liquid,"SetContents",3,false,true);
    }
    void CheckSpill(object spill,int sips,bool overFloor)
    {
        var drops=((Vector3[])Field(spill,"way")).Count(v=>v.sqrMagnitude>0);
        var stays=(bool[])Field(spill,"stays");
        var normal=(Vector3[])Field(spill,"normal");
        var landed=(Vector3[])Field(spill,"landed");
        var lands=(float[])Field(spill,"lands");
        var pools=Enumerable.Range(drops,stays.Length-drops).Where(i=>stays[i]).ToArray();
        Check(drops==32*sips,"spray amount for "+sips+"/3 cup");
        Check(pools.Any()==overFloor && pools.All(i=>Enumerable.Range(0,drops).Any(j=>
            stays[j]&&normal[j].y>.6f&&lands[j]==lands[i]&&Vector3.Distance(landed[i],landed[j])<.006f)),
            "pools only grow at actual impact points and times");
    }
    // Capture the same cranberry glass in all three states. Isolate its renderers so the
    // surrounding menu cannot get into the picture. The drink uses its real game materials.
    const int Width=436,Height=400,Layer=29;
    Camera photo;
    Texture2D strip;
    RenderTexture target;
    void Photograph(GameObject vessel,int column)
    {
        if(!photo)
        {
            strip=new Texture2D(Width*3,Height,TextureFormat.RGB24,false);
            target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            photo=new GameObject("Drinks check camera").AddComponent<Camera>();photo.enabled=false;
            photo.clearFlags=CameraClearFlags.SolidColor;photo.backgroundColor=new Color(.29f,.34f,.40f);
            photo.targetTexture=target;photo.aspect=(float)Width/Height;photo.cullingMask=1<<Layer;
            photo.orthographic=true;photo.orthographicSize=.145f;photo.nearClipPlane=.03f;photo.farClipPlane=5;
            photo.allowHDR=false;
            foreach(var pose in new[]{new Vector3(45,35,0),new Vector3(15,170,0)})
            {
                var key=new GameObject("Drinks check light").AddComponent<Light>();
                key.type=LightType.Directional;key.intensity=pose.y<100?2f:1.2f;
                key.cullingMask=1<<Layer;key.transform.rotation=Quaternion.Euler(pose);
                key.transform.SetParent(root.transform,true);
            }
        }
        foreach(var r in vessel.GetComponentsInChildren<Renderer>(true))r.gameObject.layer=Layer;
        var centre=vessel.GetComponent<Renderer>().bounds.center;
        photo.transform.position=centre+new Vector3(.025f,.21f,-.65f);photo.transform.LookAt(centre);
        photo.Render();
        var previous=RenderTexture.active;RenderTexture.active=target;
        strip.ReadPixels(new Rect(0,0,Width,Height),column*Width,0);RenderTexture.active=previous;
        if(column==2){strip.Apply();File.WriteAllBytes("DrinkPlayerCheck.png",strip.EncodeToPNG());}
    }
    IEnumerator Audit()
    {
        for(int i=0;i<100 && !MenuManager.instance;i++) yield return null;
        var plugin = Chainloader.PluginInfos["winterevent.starlightcabaret"];
        mod = plugin.Instance.GetType().Assembly;
        report["version"]=plugin.Metadata.Version.ToString();
        root = new GameObject("Drink player fixture");
        for(int i=0;i<30;i++)
        {
            var place=new GameObject("Place "+i.ToString("D2"),typeof(MeshFilter),typeof(MeshRenderer));
            place.transform.SetParent(root.transform,false);place.transform.localPosition=new Vector3(i*.4f,1,0);
        }
        // Only these service points of the full venue are needed by CabaretDrinks.
        object venue=FormatterServices.GetUninitializedObject(T("VenueModel"));
        T("VenueModel").GetField("Root",Flags).SetValue(venue,root);
        bool cpu=Environment.GetCommandLineArgs().Contains("-drinkCheckCpu");
        if(cpu)T("LiquidShaders").GetField("attempted",Flags).SetValue(null,true);
        drinks=Activator.CreateInstance(T("CabaretDrinks"),Flags,null,new[]{venue},null);
        var vessels=(GameObject[])Field(drinks,"vessels");
        Check(vessels.Take(6).All(v=>(bool)Field(v.GetComponent(T("DrinkLiquid")),"gpu")!=cpu),
            cpu?"all six fallback meshes":"all six liquid shaders");
        T("DrinkLiquid").GetField("Unculled",Flags).SetValue(null,true);
        var harmony=new Harmony(PatchId);
        harmony.Patch(T("NativeCabaretClient").GetProperty("Drinks",Flags).GetGetMethod(true),
            prefix:new HarmonyMethod(typeof(DrinkPlayerCheck).GetMethod(nameof(Snapshot),Flags)));
        snapshot=NewSnapshot();Tick();CheckMotion(vessels[5]);
        foreach(var cup in vessels.Take(6))CheckGarnish(cup);
        Photograph(vessels[5],0);
        for(int i=0;i<6;i++) { Measure(vessels[i],"upright",3); vessels[i].transform.localRotation=Quaternion.Euler(0,0,65); }
        Tick();
        for(int i=0;i<6;i++) Measure(vessels[i],"65 deg",3);
        Photograph(vessels[5],1);
        for(int frame=0;frame<60;frame++){yield return null;Tick();}
        for(int i=0;i<6;i++)Measure(vessels[i],"held at 65 deg",3);
        report["vesselsWithFloatingGarnish"]=vessels.Take(6).Count(v=>v.transform.Find("Garnish"));
        var flute=vessels[4];var original=flute.transform.position;
        flute.transform.position=Camera.main?Camera.main.transform.position+Camera.main.transform.forward:Vector3.forward;
        foreach(var r in flute.GetComponentsInChildren<Renderer>(true))r.gameObject.layer=Layer;
        photo.transform.position=flute.transform.position-Vector3.forward;
        photo.transform.rotation=Quaternion.identity;photo.enabled=true;
        var fizz=flute.transform.Find("Bubbles").GetComponent<MeshFilter>();
        var bowl=Field(flute.GetComponent(T("DrinkLiquid")),"shape");
        float worst=0;int pairs=0;bool inside=true;
        Vector3[] previous=null;Color32[] previousColours=null;
        foreach(int sips in new[]{2,1,0})
        {
            for(int i=0;i<6;i++) snapshot[i]["sips"]=sips;
            Time.timeScale=1;Time.captureDeltaTime=1f/60f;
            for(int i=0;i<26;i++)
            {
                yield return null;Tick();
                if(!fizz.GetComponent<Renderer>().enabled)continue;
                var v=fizz.sharedMesh.vertices;var colours=fizz.sharedMesh.colors32;
                for(int j=0;j<v.Length;j+=4)
                {
                    if(colours[j].a==0)continue;
                    var centre=(v[j]+v[j+2])*.5f;
                    inside&=Clearance(bowl,centre)>=-.00005f;
                    // Every fourth bubble rides the moving surface. The others rise at most 48 mm/s.
                    if(j%16==0||previous==null||previousColours[j].a==0)continue;
                    worst=Mathf.Max(worst,Mathf.Abs(centre.y-(previous[j].y+previous[j+2].y)*.5f));pairs++;
                }
                previous=v;previousColours=colours;
            }
            for(int i=0;i<6;i++) { if(sips!=0)Measure(vessels[i],"sips "+sips,sips);else CheckEmpty(vessels[i],false); }
        }
        Check(inside&&pairs>0,"visible bubbles stay inside leaning flute");
        Check(worst<=.00081f&&pairs>0,"rising bubbles move continuously during sips");
        readings.Add(new JObject{["case"]="fizz",["pairs"]=pairs,["maxStepMm"]=1000*worst});
        photo.enabled=false;flute.transform.position=original;
        var rebuilt=T("DrinkLiquid").GetField("Rebuilt",Flags);
        int before=(int)rebuilt.GetValue(null);
        foreach(var v in vessels.Take(6))Call(v.GetComponent(T("DrinkLiquid")),"Step",1f/60,Vector3.zero,0);
        Check(before==(int)rebuilt.GetValue(null),"empty cups do not rebuild");
        snapshot=NewSnapshot();for(int i=0;i<48;i++) { yield return null;Tick(); }
        int effects() => ((IList)Field(drinks,"spills")).Count;
        Check(effects()==0,"no splash for regular sips or refill");
        var floor=root.AddComponent<BoxCollider>();
        floor.center=new Vector3(101,99.9f,100);floor.size=new Vector3(5,.2f,5);
        Physics.SyncTransforms();
        for(int i=0;i<6;i++)snapshot[i]["sips"]=1+i%3;
        Tick();
        for(int i=0;i<6;i++)
        {
            snapshot[i]["sips"]=0;snapshot[i]["spilled_empty"]=true;snapshot[i]["spilt"]=1;
            snapshot[i]["spill"]=new JArray(100+i*.4f,102,i==5?120:100,0,-1,0);
        }
        Tick();
        for(int i=0;i<6;i++) CheckEmpty(vessels[i],true);
        Photograph(vessels[5],2);
        Check(effects()==6,"one splash per spill");
        for(int i=0;i<effects();i++)CheckSpill(((IList)Field(drinks,"spills"))[i],1+i%3,i!=5);
        Check(((IList)Field(drinks,"spills")).Cast<object>().All(s=>((float[])Field(s,"delay")).Max()<=.061f),
            "all drops leave in one burst");
        var sounds=root.GetComponentsInChildren<AudioSource>().Length;
        Check(sounds==6,"one sound per spill");
        Tick();Tick();
        Check(effects()==6 && root.GetComponentsInChildren<AudioSource>().Length==sounds,"repeated snapshot creates no splash or sound");
        // Reset the presentation's snapshot baseline as a disconnect would, then deliver a
        // late observer's first state. Reuse the same scene to count only newly created FX.
        var saved=snapshot;snapshot=null;Tick();snapshot=saved;Tick();
        for(int i=0;i<6;i++) CheckEmpty(vessels[i],true);
        Check(effects()==6 && root.GetComponentsInChildren<AudioSource>().Length==sounds,"late observer hears and sees no old splash");
        for(int i=0;i<6;i++) {snapshot[i]["sips"]=3;snapshot[i]["spilled_empty"]=false;}
        Tick();
        for(int i=0;i<6;i++)
        {
            Measure(vessels[i],"refill after spill",3);
            var raft=vessels[i].transform.Find("Garnish");if(raft) Check(raft.gameObject.activeSelf,vessels[i].name+" restored garnish");
        }
        // An actual increment between reliable packets is different from joining an
        // already-spilled room, even when no frame was rendered between the packets.
        snapshot=null;Tick();
        var prior=NewSnapshot();prior[0]["sips"]=1;
        snapshot=NewSnapshot();snapshot[0]["sips"]=0;snapshot[0]["spilt"]=1;
        snapshot[0]["spilled_empty"]=true;snapshot[0]["spill"]=new JArray(100,102,100,0,-1,0);
        Call(drinks,"Receive",prior,snapshot,0UL);Tick();Tick();
        Check(effects()==7,"one confirmed spill between baseline and first frame");
        if(effects()==7)CheckSpill(((IList)Field(drinks,"spills"))[6],1,true);

        // A future deadline must hide the prepared mesh and sound. Repeating
        // the reliable snapshot cannot restart it, and a refill cancels it.
        var props=T("NativeProps");
        void Clock(ulong tick)
        {
            props.GetMethod("ClockReset",Flags).Invoke(null,null);
            props.GetMethod("Clock",Flags).Invoke(null,new object[]{tick});
        }
        object Pending() => ((Array)Field(drinks,"pendingSpill")).GetValue(1);
        void SendSpill(ulong tick,ulong due)
        {
            var previous=(JArray)snapshot.DeepClone();
            var cup=snapshot[1];
            cup["sips"]=0;cup["spilled_empty"]=true;cup["spilt"]=(int)cup["spilt"]+1;
            cup["spill_at"]=due;cup["spill"]=new JArray(100,102,100,0,-1,0);
            Call(drinks,"Receive",previous,snapshot,tick);Tick();
        }
        double Transit(int ms)=>(double)props.GetMethod("EventTransit",Flags).Invoke(null,new object[]{ms});
        Check(Math.Abs(Transit(280)-.14)<1e-6&&Math.Abs(Transit(42)-.021)<1e-6,
            "spill clock compensates the long Photon trip");
        Check(Transit(-1)==0&&Transit(9999)==.30,"spill transit is bounded");
        Clock(200);
        void Sample(double at,double offset)=>props.GetMethod("ObserveEventClock",Flags).Invoke(null,new object[]{at,offset});
        double Origin()=>(double)props.GetField("eventClock",Flags).GetValue(null);
        // Use exact second boundaries. Adding two seconds to a fractional
        // start across a power of two can round the interval below 2.0.
        double start=Math.Ceiling(Time.realtimeSinceStartupAsDouble)+3;
        Sample(start,10);Sample(start+1,10.36);Sample(start+2,10);
        Check(Math.Abs(Origin()-10)<1e-6,"queued motion after one hitch does not shift spills");
        Sample(start+3,10.30);Sample(start+4,10.32);
        Check(Math.Abs(Origin()-10.30)<1e-6,"spill clock recovers when the world drops ticks");
        Clock(200);
        SendSpill(200,232);
        Check(Math.Abs((double)Field(Pending(),"Lead")-.64)<1e-6,"combined stall and transit reserve");
        var prepared=Field(Pending(),"Prepared");
        double due=(double)Field(Pending(),"Due");
        Check(prepared!=null&&(double)Field(prepared,"born")==due&&
            ((Vector3[])Field(prepared,"at")).Any(v=>v!=Vector3.zero),
            "drop geometry prepared before the visible frame");
        Check(prepared!=null&&!((GameObject)Field(prepared,"root")).activeInHierarchy
            &&vessels[1].transform.Find("Liquid").GetComponent<Renderer>().enabled&&effects()==7,
            "future burst and sound hidden while cup still full");
        Call(drinks,"Receive",snapshot,snapshot,205UL);Tick();
        Check(ReferenceEquals(prepared,Field(Pending(),"Prepared"))&&due==(double)Field(Pending(),"Due"),
            "repeated patch keeps prepared spill and deadline");
        snapshot[1]["sips"]=3;snapshot[1]["spilled_empty"]=false;Tick();
        Check(effects()==7&&Field(Pending(),"Prepared")==null,"refill cancels pending splash");
        Clock(250);SendSpill(250,278);
        saved=snapshot;snapshot=null;Tick();
        Check(effects()==7&&Field(Pending(),"Prepared")==null,"disconnect cancels pending splash");
        snapshot=saved;Tick();
        Check(effects()==7,"rejoin during scheduled spill stays silent");
        snapshot[1]["sips"]=3;snapshot[1]["spilled_empty"]=false;Tick();
        Clock(400);SendSpill(400,300);
        Check(effects()==8&&Time.realtimeSinceStartupAsDouble-(double)Field(((IList)Field(drinks,"spills"))[7],"born")>=1.99,
            "late patch joins original flight timeline");
        CheckEmpty(vessels[1],true);
        props.GetMethod("ClockReset",Flags).Invoke(null,null);
    }
    IEnumerator Start()
    {
        if(!running)yield break;
        var run=Audit();
        using(run as IDisposable)
        while(true)
        {
            bool next;
            try {next=run.MoveNext();} catch(Exception e) {failures.Add(e.ToString());break;}
            if(!next)break;yield return run.Current;
        }
        try { Cleanup(); }
        catch(Exception e){failures.Add(e.ToString());}
        running=false;
        Application.wantsToQuit-=AllowQuit;
        try
        {
            report["readings"]=readings;report["passed"]=successes;report["failed"]=failures;
            File.WriteAllText("DrinkPlayerCheck.json",report.ToString());
            Logger.LogInfo("Drink player check "+successes.Count+" passed, "+failures.Count+" failed");
        }
        catch(Exception e){failures.Add(e.ToString());Logger.LogError(e);}
        Application.Quit(failures.Count==0?0:1);
    }

    void Cleanup()
    {
        Time.captureDeltaTime=0;
        if(mod!=null) T("DrinkLiquid").GetField("Unculled",Flags).SetValue(null,false);
        new Harmony(PatchId).UnpatchSelf();
        if(drinks!=null)((IDisposable)drinks).Dispose();
        if(photo) Destroy(photo.gameObject);if(target){target.Release();Destroy(target);}if(strip)Destroy(strip);
        if(root) Destroy(root);
    }
}
