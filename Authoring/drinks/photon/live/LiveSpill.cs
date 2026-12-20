// Test-only BepInEx plugin for a disposable two-player loopback Photon/Luxon room.
// It suppresses the menu boot coroutine. Real 180/185/188/189/190 traffic drives the native client.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Realtime;
using ExitGames.Client.Photon;
using UnityEngine;

[BepInPlugin("starlight.test.spill.live","Live spill timing check","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class LiveSpill : BaseUnityPlugin
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    const string RoomName="SpillLab";
    static readonly int[] Order={5,0,1,2,3,4};
    static object Get(object o,string key)=>o.GetType().GetField(key,F).GetValue(o);
    static void Put(object o,string key,object val)=>o.GetType().GetField(key,F).SetValue(o,val);
    static D Bind<D>(object o,string name) where D:Delegate=>(D)o.GetType().GetMethod(name,F).CreateDelegate(typeof(D),o);
    static IEnumerator Empty(){yield break;}
    static bool SkipBoot(ref IEnumerator __result){__result=Empty();return false;}
    static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
    static long Wall=>DateTime.UtcNow.Ticks/10000;
    static double Now=>Time.realtimeSinceStartupAsDouble;
    static string Arg(string key,string fallback=null)
    {
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,key);
        return i>=0&&i+1<args.Length?args[i+1]:fallback;
    }

    bool enabledProbe,finished,driver,joined,hello,ready,running,warm,complete;
    long previousFrame;
    int port,gamePort,stall,sequence,phase,turn,received,empty,shown,rendered,visible;
    int motions,poses,whole,patches,eventsIn,bytesIn,actions;
    double started,begin,nextInput,nextStep,nextPing;
    string folder,trace,role,version;
    Exception eventFault;
    object native,drinks;
    LoadBalancingClient conn;
    Action<EventData> dispatch;
    Action<JObject,bool> transmit;
    Action renderDrinks;
    GameObject root;
    GameObject[] vessels;
    readonly Renderer[] liquids=new Renderer[6];
    readonly int[] prop=new int[6],counts=new int[6];
    readonly ulong[] poseTicks=new ulong[6],spillTicks=new ulong[6];
    readonly double[] deadlines=new double[6];
    readonly StringBuilder log=new StringBuilder(12288);
    IList spills;
    Camera cameraProbe;
    JObject State=>Get(native,"state") as JObject;
    int Rtt=>conn.LoadBalancingPeer.RoundTripTime;
    void Record(long stamp,string line)=>log.Append(stamp).Append(' ').AppendLine(line);
    void Log(string line)=>Record(Wall,line);
    void Flush(){if(log.Length==0)return;File.AppendAllText(trace,log.ToString());log.Clear();}
    void Awake()
    {
        role=Arg("-spillActor");
        if(!Application.isBatchMode||role==null||Environment.GetCommandLineArgs().Contains("-spillRelay"))return;
        folder=Paths.GameRootPath;
        trace=Path.Combine(folder,"events.txt");
        Application.wantsToQuit+=()=>finished;
        Application.quitting+=()=>File.AppendAllText(Path.Combine(folder,"shutdown.log"),"QUITTING\n");
        Application.runInBackground=true;
        enabledProbe=true;
        started=Now;
    }
    IEnumerator Start()
    {
        if(!enabledProbe)yield break;
        yield return new WaitForSecondsRealtime(2);
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            port=int.Parse(Arg("-spillPort","38930"));gamePort=int.Parse(Arg("-spillGamePort","0"));
            stall=int.Parse(Arg("-spillStallMs","0"));driver=role=="A";
            Require((driver||role=="B")&&stall>=0&&stall<=1000&&(!driver||stall==0),"invalid probe arguments");
            Require(port>=1024&&port<=65533&&(gamePort==0||gamePort>=1024&&gamePort<=65535),"invalid loopback port");
            File.WriteAllText(trace,"");
            Log($"INIT {role} NameServer={port} GameServer={gamePort} stall={stall}");Flush();
            QualitySettings.vSyncCount=0;Application.targetFrameRate=90;
            var plugin=Chainloader.PluginInfos["winterevent.starlightcabaret"];
            version=plugin.Metadata.Version.ToString();
            var mod=plugin.Instance;
            Type T(string name)=>mod.GetType().Assembly.GetType("StarlightCabaret."+name,true);
            var t=T("NativeCabaretClient");
            native=mod.GetComponent(t);
            Require(native!=null&&Get(native,"client")==null,"native client missing or already in use");
            ((Behaviour)native).enabled=false;
            new Harmony("starlight.test.spill.live").Patch(t.GetMethod("Boot",F),prefix:new HarmonyMethod(typeof(LiveSpill),"SkipBoot"));
            Put(native,"mapHash",t.GetMethod("GetNativeMapHash",F).Invoke(null,null));
            dispatch=Bind<Action<EventData>>(native,"OnEvent");
            transmit=Bind<Action<JObject,bool>>(native,"Transmit");
            root=new GameObject("Live drink fixture");DontDestroyOnLoad(root);
            for(int i=0;i<30;i++)
            {
                var place=new GameObject("Place "+i.ToString("D2"),typeof(MeshFilter),typeof(MeshRenderer));
                place.transform.SetParent(root.transform,false);
                place.transform.localPosition=new Vector3(i*.4f,1,0);
            }
            var venue=FormatterServices.GetUninitializedObject(T("VenueModel"));
            T("VenueModel").GetField("Root",F).SetValue(venue,root);
            drinks=Activator.CreateInstance(T("CabaretDrinks"),F,null,new[]{venue},null);
            vessels=(GameObject[])Get(drinks,"vessels");
            for(int i=0;i<6;i++)liquids[i]=vessels[i].transform.Find("Liquid").GetComponent<Renderer>();
            T("DrinkLiquid").GetField("Unculled",F).SetValue(null,true);
            spills=(IList)Get(drinks,"spills");renderDrinks=Bind<Action>(drinks,"Frame");
            cameraProbe=new GameObject("Spill camera").AddComponent<Camera>();
            cameraProbe.enabled=false;cameraProbe.targetTexture=new RenderTexture(480,320,24);
            cameraProbe.clearFlags=CameraClearFlags.SolidColor;cameraProbe.backgroundColor=Color.gray;
            cameraProbe.transform.SetParent(root.transform,false);
            cameraProbe.transform.position=new Vector3(0,1,-76);cameraProbe.nearClipPlane=.03f;
            Connect();
        }
        catch(Exception e){Finish(e);}
    }
    void Connect()
    {
        conn=new LoadBalancingClient(ConnectionProtocol.Udp);
        Put(native,"client",conn);
        conn.NickName="SpillGuest"+role;conn.AuthValues=new AuthenticationValues(Guid.NewGuid().ToString("N"));
        conn.LoadBalancingPeer.DisconnectTimeout=30000;
        conn.AddressRewriter=(address,kind)=>{
            int target=kind==ServerConnection.NameServer?port:kind==ServerConnection.GameServer?(gamePort==0?port+2:gamePort):port+1;
            Log($"ROUTE {kind} 127.0.0.1:{target}");
            return "127.0.0.1:"+target;
        };
        conn.StateChanged+=(old,next)=>{Log("NET "+next);if(!running)Flush();};
        conn.OpResponseReceived+=o=>{if(o.ReturnCode!=0)eventFault=new Exception($"Photon operation {o.OperationCode} code {o.ReturnCode} {o.DebugMessage}");};
        conn.EventReceived+=e=>{
            if(eventFault!=null||e.Sender!=0)return;
            try{Receive(e);}catch(Exception exc){eventFault=exc;}
        };
        var app=Photon.Pun.PhotonNetwork.PhotonServerSettings.AppSettings;
        Require(conn.ConnectUsingSettings(new AppSettings{
            Server="127.0.0.1",Port=(ushort)port,UseNameServer=true,FixedRegion="europe",
            AppIdRealtime=app.AppIdRealtime,AppVersion="v0.5.4.net3.native1",
            Protocol=ConnectionProtocol.Udp,AuthMode=AuthModeOption.Auth,EnableProtocolFallback=false}),"connect failed");
    }
    void Pump()
    {
        while(conn.LoadBalancingPeer.DispatchIncomingCommands())if(eventFault!=null)throw eventFault;
        if(eventFault!=null)throw eventFault;
        if(conn.State==ClientState.Disconnected)throw new Exception("disconnected "+conn.DisconnectedCause);
        if(!joined&&conn.State==ClientState.ConnectedToMasterServer)
        {
            joined=true;
            Require(conn.OpJoinRoom(new EnterRoomParams{RoomName=RoomName}),"could not request room");
        }
        if(conn.InRoom&&!hello)
        {
            hello=true;
            var p=conn.CurrentRoom.CustomProperties;
            Require(conn.CurrentRoom.Name==RoomName&&p["native_protocol"] is int protocol&&protocol==1,"wrong native room");
            Require((string)p["native_map_sha256"]==(string)Get(native,"mapHash"),"map hash mismatch");
            Log($"HELLO actor={conn.LocalPlayer.ActorNumber} motor={p["native_motor"]} tickHz={p["native_tick_hz"]} patch={p["native_patch"]}");
            Flush();
            Bind<Action>(native,"OnJoinedRoom")();
        }
        Require(!ready||conn.InRoom&&((bool)Get(native,"active")),"lost native state");
    }
    void Pose(int i,ulong tick,Vector3 position,Quaternion rotation)
    {
        if(tick<poseTicks[i])return;
        poseTicks[i]=tick;
        vessels[i].transform.parent.SetPositionAndRotation(position-Vector3.up*.08f,rotation.normalized);
    }
    void Props(byte[] b)
    {
        if(!ready||b.Length<22||BitConverter.ToUInt32(b,0)!=0x3130504e||BitConverter.ToUInt64(b,4)!=(ulong)Get(native,"epoch"))return;
        ulong tick=BitConverter.ToUInt64(b,12);
        Require(b.Length==22+24*b[21],"invalid prop payload");
        for(int o=22;o<b.Length;o+=24)
        {
            int i=Array.IndexOf(prop,(int)b[o]);if(i<0)continue;
            Pose(i,tick,new Vector3(BitConverter.ToSingle(b,o+4),BitConverter.ToSingle(b,o+8),BitConverter.ToSingle(b,o+12)),
                new Quaternion(BitConverter.ToInt16(b,o+16)/32767f,BitConverter.ToInt16(b,o+18)/32767f,BitConverter.ToInt16(b,o+20)/32767f,BitConverter.ToInt16(b,o+22)/32767f));
        }
    }
    void Receive(EventData e)
    {
        int code=e.Code;
        if(code==181)throw new Exception("native refusal "+e.CustomData);
        if(code!=185&&code!=186&&code!=187&&code!=188&&code!=189&&code!=190)return;
        eventsIn++;
        if(e.CustomData is byte[] buf)bytesIn+=buf.Length;
        if(code==185||code==186||code==187||code==188)
        {
            dispatch(e);
            if(code==185)motions++;
            if(code==188){poses++;Props((byte[])e.CustomData);}
            return;
        }
        long captured=Wall;
        var data=(byte[])e.CustomData;
        var packet=JObject.Parse(Encoding.UTF8.GetString(data));
        var tick=(ulong)packet["tick"];
        var cups=(code==190?packet["drinks"]:packet["set"]?["drinks"]) as JArray;
        int index=-1;
        if(code==190)whole++;else patches++;
        if(ready&&cups!=null)
        {
            for(int i=0;i<6;i++)
            {
                int counter=(int)cups[i]["spilt"];
                if(counter<=counts[i])continue;
                Require(index<0&&counter==counts[i]+1,"lost or coalesced spill");
                index=i;
            }
        }
        if(index>=0)
        {
            Require(running&&received<6&&Order[received]==index,"unexpected spill for cup "+index);
            Record(captured,$"captured {tick} {stall} cup={index} code={code} rtt={Rtt} bytes={data.Length}");
            if(stall>0)
            {
                long began=Wall;Thread.Sleep(stall);Log($"stall {tick} {Wall-began}");
            }
        }
        dispatch(e);
        if(code==190)
        {
            Require((bool)Get(native,"active"),"whole snapshot rejected");
            for(int i=0;i<6;i++)
            {
                prop[i]=(int)cups[i]["prop"];
                var p=packet["props"][prop[i]];
                Pose(i,tick,new Vector3((float)p[0],(float)p[1],(float)p[2]),new Quaternion((float)p[3],(float)p[4],(float)p[5],(float)p[6]));
                if(!ready)
                {
                    counts[i]=(int)cups[i]["spilt"];
                    Require((int)cups[i]["sips"]==3,"test world must start full");
                }
            }
            if(!ready)
            {
                ready=true;nextInput=Now;
                Log($"READY {version} actor={conn.LocalPlayer.ActorNumber} tick={tick} epoch={packet["epoch"]} rtt={Rtt}");
                Flush();
            }
        }
        if(index>=0)
        {
            var cup=State["drinks"][index];
            Require((int)cup["spilt"]==counts[index]+1&&(int)cup["sips"]==0,"confirmed update not applied");
            Require((bool)cup["thrown"]==(index%2==1),"wrong release for cup "+index);
            counts[index]++;
            spillTicks[received]=tick;
            long due=(long?)cup["spill_at"]??-1;
            Log($"received {tick} cup={index} count={counts[index]} due={due} leadTicks={(due>=0?due-(long)tick:-1)} rtt={Rtt} motion={Get(native,"motionTick")} thrown={cup["thrown"]}");
            received++;
        }
    }
    void InputPacket(bool hand,bool tipped,bool reliable)
    {
        var input=new JObject{["seq"]=++sequence,["direction"]=new JArray(0,0),["yaw"]=0,["pitch"]=0};
        if(hand)
        {
            int i=Order[turn];
            double a=(tipped?95:0)*Math.PI/360;
            input["pull"]=new JArray((i-2.5)*.34,1.1,-73.4);
            input["turn"]=new JArray(0,0,Math.Sin(a),Math.Cos(a));
        }
        transmit(new JObject{["op"]="input",["input"]=input},reliable);
    }
    void Act(string op)
    {
        int i=Order[turn],id=prop[i];
        var value=new JObject{["action"]=op};
        if(op=="prop_grab")value["prop"]=id;
        if(op=="prop_throw")
        {
            value["strength"]=.6;
            value["aim"]=new JObject{["prop"]=id,["tick"]=(ulong)Get(native,"serverTick"),["yaw"]=0,["pitch"]=-10};
        }
        Log($"action {op} cup={i} tick={Get(native,"serverTick")} seq={sequence}");
        transmit(new JObject{["op"]="action",["value"]=value},true);actions++;
    }
    void Drive()
    {
        double now=Now;
        // Match PlayerList.Tick while the normal venue update loop is disabled.
        if(now>=nextPing&&Rtt>0)
        {
            var command=new JObject{["do"]="ping",["ms"]=Rtt};
            var value=new JObject{["action"]="quest",["command"]=command};
            transmit(new JObject{["op"]="action",["value"]=value},true);
            Log($"ping {Rtt}");nextPing=now+3;
        }
        if(!running&&File.Exists(Path.Combine(folder,"go")))
        {
            running=true;begin=now;nextStep=now+1;
            Log($"GO actor={conn.LocalPlayer.ActorNumber} motion={motions} rtt={Rtt}");
        }
        if(running&&!driver&&!warm&&stall>0&&now>=begin+.2)
        {
            warm=true;long began=Wall;Thread.Sleep(stall);Log("warmup_stall "+(Wall-began));now=Now;
        }
        if(running&&driver&&turn<6&&now>=nextStep)
        {
            var i=Order[turn];
            switch(phase)
            {
                case 0:
                    Require((int)State["drinks"][i]["sips"]==3,"empty before grab");
                    InputPacket(true,false,true);Act("prop_grab");phase=1;nextStep=now+.50;break;
                case 1:
                    Require((int)State["drinks"][i]["sips"]==3,"premature spill");
                    if(i%2==1)
                    {
                        InputPacket(true,false,true);Act("prop_throw");phase=3;nextStep=now+.45;
                    }
                    else
                    {
                        InputPacket(true,true,false);phase=2;nextStep=now+.65;
                    }
                    break;
                case 2:
                    InputPacket(true,true,true);Act("prop_release");phase=3;nextStep=now+.45;break;
                case 3:
                    Require(received>turn,"no authoritative spill for cup "+i);
                    turn++;phase=0;nextStep=now;
                    if(turn<6){Drive();return;}
                    InputPacket(false,false,false);
                    break;
            }
            nextInput=now+.02;
        }
        else if(now>=nextInput)
        {
            InputPacket(driver&&(phase==1||phase==2),driver&&phase==2,false);
            nextInput=Math.Max(now,nextInput+.02);
        }
    }
    static double Birth(object burst)
    {
        var born=Get(burst,"born");
        // The earlier client stamped scaled frame time. Only use that clock for its diagnostic.
        return born is float scaled?Wall-(Time.time-scaled)*1000.0:Wall-(Now-(double)born)*1000.0;
    }
    void Draw()
    {
        renderDrinks();
        cameraProbe.Render();
        long renderedAt=Wall;
        int count=0;
        for(int i=0;i<6;i++)if(!liquids[i].enabled)count++;
        if(count>empty)
        {
            Require(count==empty+1&&count<=received&&!liquids[Order[empty]].enabled,"wrong empty glass");
            empty=count;Log($"empty {empty} tick={spillTicks[empty-1]} cup={Order[empty-1]}");
        }
        if(spills.Count>shown)
        {
            Require(shown+1==spills.Count&&spills.Count<=received,"unexpected burst count");
            deadlines[shown]=Birth(spills[shown]);shown++;
            Log($"effect {shown} tick={spillTicks[shown-1]} dueWallMs={deadlines[shown-1]:F2} offsetMs={renderedAt-deadlines[shown-1]:F2} rtt={Rtt}");
        }
        if(rendered<shown)
        {
            var geo=(Vector3[])Get(spills[rendered],"at");
            bool inView=false,nonzero=false;
            foreach(var point in geo)
            {
                if(point==Vector3.zero)continue;
                nonzero=true;var p=cameraProbe.WorldToViewportPoint(point);
                if(p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1){inView=true;break;}
            }
            if(nonzero&&visible<shown){visible++;Log($"visible {visible} tick={spillTicks[visible-1]}");}
            if(inView)
            {
                rendered++;Record(renderedAt,$"rendered {rendered} tick={spillTicks[rendered-1]} cup={Order[rendered-1]} dueWallMs={deadlines[rendered-1]:F2} offsetMs={renderedAt-deadlines[rendered-1]:F2} rtt={Rtt}");
            }
        }
        if(!complete&&rendered==6&&empty==6&&(!driver||turn==6))
        {
            Require(motions>0&&poses>0&&patches>0&&whole>0,"incomplete transport evidence");
            complete=true;
            Log($"COMPLETE observed={shown} motions={motions} props={poses} patches={patches} wholes={whole}");
            Flush();File.WriteAllText(Path.Combine(folder,"complete"),"6");
        }
    }
    void Update()
    {
        if(!enabledProbe||finished||conn==null)return;
        try
        {
            var start=Wall;
            if(previousFrame!=0&&start-previousFrame>25)Log("frame_gap "+(start-previousFrame));
            previousFrame=start;
            Time.timeScale=1;
            if(File.Exists(Path.Combine(folder,"stop"))){Finish(null);return;}
            Require(Now-started<210,"timeout waiting for stop");
            Require(!running||complete||Now-begin<22,"trial did not complete");
            Pump();
            if(ready)Drive();
            while(conn.LoadBalancingPeer.SendOutgoingCommands()){}
            if(ready)Draw();
        }
        catch(Exception e){Finish(e);}
    }
    void Finish(Exception failure)
    {
        if(finished)return;
        finished=true;
        if(!complete&&failure==null)failure=new InvalidOperationException("Stopped before six confirmed spills");
        Log($"traffic inputs={sequence} actions={actions} events={eventsIn} bytes={bytesIn} motion={motions} props={poses} patches={patches} wholes={whole}");
        try{if(conn!=null){conn.Disconnect();conn.Service();}}
        catch(Exception e){failure=failure??e;}
        failure=failure??eventFault;
        bool saved=false;
        try
        {
            if(failure!=null)Log("ERROR "+failure);
            Log("DONE "+(failure==null?shown:-1));
            Flush();
            File.WriteAllText(Path.Combine(folder,"shutdown.log"),(failure==null?"SAVED":"FAILED")+"\nREQUEST_QUIT\n");
            saved=failure==null;
        }
        finally{Application.Quit(saved?0:1);}
    }
}
