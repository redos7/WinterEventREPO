// Offline player check. Compile as a separate netstandard2.1 BepInEx plugin against the game's
// UnityEngine, BepInEx, Harmony and Newtonsoft.Json assemblies and install in a disposable profile.
// Run with -batchmode -force-d3d11, then add -drinkCheckCpu for the fallback mesh.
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
    bool running = true;

    Type T(string name) => mod.GetType("StarlightCabaret." + name, true);
    static object Field(object obj, string name) => obj.GetType().GetField(name, Flags).GetValue(obj);
    static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Flags).Invoke(obj, args);
    static bool Snapshot(ref JArray __result) { __result = snapshot; return false; }
    void Awake() { Application.wantsToQuit += () => !running; }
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
        snapshot=NewSnapshot();Tick();CheckMotion(vessels[5]);Photograph(vessels[5],0);
        for(int i=0;i<6;i++) { Measure(vessels[i],"upright",3); vessels[i].transform.localRotation=Quaternion.Euler(0,0,65); }
        Tick();
        for(int i=0;i<6;i++) Measure(vessels[i],"65 deg",3);
        Photograph(vessels[5],1);
        for(int frame=0;frame<60;frame++){yield return null;Tick();}
        for(int i=0;i<6;i++)Measure(vessels[i],"held at 65 deg",3);
        report["vesselsWithFloatingGarnish"]=vessels.Take(6).Count(v=>v.transform.Find("Garnish"));
        foreach(int sips in new[]{2,1,0})
        {
            for(int i=0;i<6;i++) snapshot[i]["sips"]=sips;
            Time.timeScale=1;Time.captureDeltaTime=1f/60f;
            for(int i=0;i<26;i++){ yield return null;Tick(); }
            for(int i=0;i<6;i++) { if(sips!=0)Measure(vessels[i],"sips "+sips,sips);else CheckEmpty(vessels[i],false); }
        }
        snapshot=NewSnapshot();for(int i=0;i<48;i++) { yield return null;Tick(); }
        int effects() => ((IList)Field(drinks,"spills")).Count;
        Check(effects()==0,"no splash for regular sips or refill");
        for(int i=0;i<6;i++)
        {
            snapshot[i]["sips"]=0;snapshot[i]["spilled_empty"]=true;snapshot[i]["spilt"]=1;
            snapshot[i]["spill"]=new JArray(i*.4f,1,0,0,-1,0);
        }
        Tick();
        for(int i=0;i<6;i++) CheckEmpty(vessels[i],true);
        Photograph(vessels[5],2);
        Check(effects()==6,"one splash per spill");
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
    }
    IEnumerator Start()
    {
        var run=Audit();
        while(true)
        {
            bool next;
            try {next=run.MoveNext();} catch(Exception e) {failures.Add(e.ToString());break;}
            if(!next)break;yield return run.Current;
        }
        Time.captureDeltaTime=0;
        if(mod!=null) T("DrinkLiquid").GetField("Unculled",Flags).SetValue(null,false);
        new Harmony(PatchId).UnpatchSelf();
        if(drinks!=null)((IDisposable)drinks).Dispose();
        if(photo) Destroy(photo.gameObject);if(target){target.Release();Destroy(target);}if(strip)Destroy(strip);
        if(root) Destroy(root);
        report["readings"]=readings;report["passed"]=successes;report["failed"]=failures;
        File.WriteAllText("DrinkPlayerCheck.json",report.ToString());
        Logger.LogInfo("Drink player check "+successes.Count+" passed, "+failures.Count+" failed");
        running=false;Application.Quit(failures.Count==0?0:1);
    }
}
