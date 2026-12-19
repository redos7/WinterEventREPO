// Separate test-only BepInEx plugin. The local relay supplies the room's clock and reliable drink patches.
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Newtonsoft.Json.Linq;
using UnityEngine;

[BepInPlugin("cabaret.test.spill", "Spill timing check", "1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public class SpillCheck : BaseUnityPlugin
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static object Get(object o,string key)=>o.GetType().GetField(key,F).GetValue(o);
    static void Set(object o,string key,object val)=>o.GetType().GetField(key,F).SetValue(o,val);
    static object Call(object o,string key,params object[] args)=>o.GetType().GetMethod(key,F).Invoke(o,args);
    static int rtt;
    static bool Latency(ref int __result){__result=rtt;return false;}
    static long Now()=>DateTime.UtcNow.Ticks/10000;
    bool done;
    string dir;
    float expires;
    void Awake()
    {
        Application.wantsToQuit+=()=>done;
        Application.runInBackground=true;
        dir=Paths.GameRootPath+Path.DirectorySeparatorChar;
        expires=Time.realtimeSinceStartup+180;
    }
    // Keep filesystem operations out of the measured dispatch and render path.
    readonly StringBuilder events=new StringBuilder(8192);
    void Log(string line)=>events.Append(Now()).Append(' ').AppendLine(line);
    static int StallMs()
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-spillStallMs");
        if(i<0)return 0;
        if(i+1>=args.Length||!int.TryParse(args[i+1],out var ms)||ms<0||ms>1000)
            throw new ArgumentException("Expected -spillStallMs followed by 0 to 1000 milliseconds");
        return ms;
    }
    IEnumerator Start()
    {
        var it=Test();
        while(true)
        {
            try{if(!it.MoveNext())break;}
            catch(Exception e){Log("ERROR "+e);break;}
            yield return null;
        }
        File.AppendAllText(dir+"events.txt",events.ToString());
        done=true;Application.Quit();
    }
    IEnumerator Test()
    {
        for(int i=0;i<110&&!MenuManager.instance;i++)yield return null;
        QualitySettings.vSyncCount=0;Application.targetFrameRate=90;
        var plugin=Chainloader.PluginInfos["winterevent.starlightcabaret"];
        Type T(string name)=>plugin.Instance.GetType().Assembly.GetType("StarlightCabaret."+name,true);
        var native=T("NativeCabaretClient");
        var quiet=new GameObject("Test room");quiet.SetActive(false);DontDestroyOnLoad(quiet);
        var client=quiet.AddComponent(native);
        var conn=new LoadBalancingClient(ConnectionProtocol.Udp);
        Set(conn,"state",ClientState.Joined);
        var ctor=typeof(Room).GetConstructors(F).First(c=>c.GetParameters().Length>=2&&c.GetParameters()[1].ParameterType==typeof(RoomOptions));
        var args=ctor.GetParameters().Select(p=>p.DefaultValue).ToArray();
        args[0]="Spill";args[1]=new RoomOptions();conn.CurrentRoom=(Room)ctor.Invoke(args);
        if(!conn.InRoom)throw new Exception("No local room");
        new Harmony("cabaret.test.delay").Patch(typeof(PhotonPeer).GetProperty("RoundTripTime").GetGetMethod(),
            prefix:new HarmonyMethod(typeof(SpillCheck).GetMethod(nameof(Latency),F)));
        Set(client,"client",conn);
        var root=new GameObject("Drink test");DontDestroyOnLoad(root);
        for(int i=0;i<30;i++)
        {
            var place=new GameObject("Place "+i.ToString("D2"),typeof(MeshFilter),typeof(MeshRenderer));
            place.transform.SetParent(root.transform,false);place.transform.localPosition=new Vector3(i*.4f,1,0);
        }
        object venue=FormatterServices.GetUninitializedObject(T("VenueModel"));
        T("VenueModel").GetField("Root",F).SetValue(venue,root);
        var drinks=Activator.CreateInstance(T("CabaretDrinks"),F,null,new[]{venue},null);
        var vessels=(GameObject[])Get(drinks,"vessels");
        T("DrinkLiquid").GetField("Unculled",F).SetValue(null,true);
        var spills=(IList)Get(drinks,"spills");
        var watch=T("NativeProps").GetMethod("TickNow",F);
        var camera=new GameObject("Test camera").AddComponent<Camera>();
        camera.enabled=false;
        camera.targetTexture=new RenderTexture(480,320,24);
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=Color.gray;
        camera.transform.SetParent(root.transform,false);camera.transform.position=new Vector3(0,1,-76);camera.nearClipPlane=.03f;
        var state=JObject.Parse(@"{'players':[],'seats':[],'stamp':0,'map':{'origin':[0,0,-68]}}");
        Set(client,"state",state);Set(client,"active",true);
        var instance=native.GetField("Instance",F);
        var original=instance.GetValue(null);
        int seq=0,seen=0,empty=0,rendered=0;
        // Record the first completed camera pass with live droplet geometry in the frustum.
        void AfterRender(Camera cam)
        {
            if(cam!=camera||rendered==spills.Count)return;
            var spill=spills[spills.Count-1];
            var at=(Vector3[])Get(spill,"at");
            foreach(var v in at)
            {
                if(v==Vector3.zero)continue;
                var uv=camera.WorldToViewportPoint(v);
                if(uv.z>0&&uv.x>0&&uv.x<1&&uv.y>0&&uv.y<1)
                {
                    rendered=spills.Count;Log("rendered "+rendered);return;
                }
            }
        }

        var shown=new System.Collections.Generic.HashSet<object>();
        int stallMs=StallMs();
        bool pulse=Environment.GetCommandLineArgs().Contains("-spillPulse"),primed=false;
        File.WriteAllText(dir+"events.txt",Now()+" READY "+plugin.Metadata.Version+"\n");
        long previous=Now();
        while(Time.realtimeSinceStartup<expires&&!File.Exists(dir+"stop"))
        {
            long start=Now();
            if(start-previous>25)Log("frame_gap "+(start-previous));
            previous=start;
            Time.timeScale=1;
            instance.SetValue(null,client);
            while(File.Exists(dir+"msg"+seq))
            {
                var packet=JObject.Parse(File.ReadAllText(dir+"msg"+seq++));
                ulong tick=(ulong)packet["tick"],epoch=(ulong)packet["epoch"];
                bool spill=(bool)packet["spill"];
                if(spill)
                {
                    // Stop this player's main thread before either part of the packet
                    // reaches the mod. Later updates stay queued in their original order.
                    Log("captured "+tick+" "+stallMs);
                    if(stallMs>0)
                    {
                        long began=Now();
                        Thread.Sleep(stallMs);
                        Log("stall "+tick+" "+(Now()-began));
                    }
                }
                rtt=(int)packet["rtt"];Set(client,"epoch",epoch);
                var frame=new byte[37];
                BitConverter.GetBytes(epoch).CopyTo(frame,4);BitConverter.GetBytes(tick).CopyTo(frame,12);
                Call(client,"ApplyCompactMotion",frame);
                if(packet["set"]!=null)
                {
                    Call(client,"ApplyPatch",packet);
                    if(spill)Log("received "+tick+" "+watch.Invoke(null,null));
                }
                var pos=(JArray)packet["poses"];
                for(int i=0;i<pos.Count;i++)
                {
                    var p=pos[i];
                    var place=vessels[i].transform.parent;
                    place.position=new Vector3((float)p[0],(float)p[1]-.08f,(float)p[2]);
                    place.rotation=new Quaternion((float)p[3],(float)p[4],(float)p[5],(float)p[6]);
                }
            }
            if(seq>0)
            {
                Call(drinks,"Frame");
                camera.Render();
                AfterRender(camera);
                int now=vessels.Take(6).Count(v=>!v.transform.Find("Liquid").GetComponent<Renderer>().enabled);
                if(now!=empty){empty=now;Log("empty "+empty+" "+watch.Invoke(null,null));}
                if(spills.Count!=seen){seen=spills.Count;Log("effect "+seen+" "+watch.Invoke(null,null));}
                foreach(var s in spills)if(!shown.Contains(s)&&((Vector3[])Get(s,"at")).Any(v=>v!=Vector3.zero))
                {
                    shown.Add(s);Log("visible "+shown.Count+" "+watch.Invoke(null,null));
                }
                if(pulse)
                {
                    // The relay may only send an idle input if this client actually
                    // finished another frame. Include one hitch before the first throw.
                    File.WriteAllText(dir+"pulse","");
                    if(!primed&&seq>=10&&stallMs>0)
                    {
                        primed=true;
                        long began=Now();
                        Thread.Sleep(stallMs);
                        Log("warmup_stall "+(Now()-began));
                    }
                }
            }
            instance.SetValue(null,original);
            yield return null;
        }

        Log("DONE "+seen);
    }
}
