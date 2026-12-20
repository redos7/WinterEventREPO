// Isolated multiplayer test only. Command files specify inputs and points of view, never network state.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Realtime;
using ExitGames.Client.Photon;
using UnityEngine;
using UnityEngine.Rendering;
[BepInPlugin("starlight.test.twinrooms","Room pair","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public partial class Check:BaseUnityPlugin
{
    const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    object native;BaseUnityPlugin mod;
    Type T(string s)=>mod.GetType().Assembly.GetType("StarlightCabaret."+s,true);
    static object Get(object o,string key)=>o.GetType().GetField(key,All).GetValue(o);
    static void Put(object o,string key,object data)=>o.GetType().GetField(key,All).SetValue(o,data);
    static object Call(object o,string key,params object[] args)=>o.GetType().GetMethod(key,All).Invoke(o,args);
    static bool SkipMenu(ref IEnumerator __result){__result=Empty();return false;}
    static IEnumerator Empty(){yield break;}
    static long Utc()=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    int Actor=>client.LocalPlayer.ActorNumber;
    JObject World=>Get(native,"state") as JObject;
    LoadBalancingClient client; GameObject root; Camera cam;
    bool join,hello,ready,done,disconnecting;
    string folder,role;
    StreamWriter writer;
    int generation;
    long connectAt;
    void Log(string message){writer?.WriteLine(Utc()+" "+message);}
    void Fail(Exception error)=>Finish(error);
    void Finish(Exception error){
        if(done)return;
        done=true;
        try {
            client?.Disconnect();
        }catch(Exception ex){if(error==null)error=ex;}
        try {
            using(writer) Log(error==null?"END "+motion+" "+patches:"FAIL "+error.ToString().Replace("\n"," "));
        }catch(Exception ex){error=ex;}
        writer=null;
        if(error!=null){File.WriteAllText(Path.Combine(folder,role+".failed"),error.ToString());Debug.LogError("ROOM FAIL "+error);}
        Application.Quit(error==null?0:1);
    }
    IEnumerator Start(){
        if(!Application.isBatchMode || !File.Exists("check-task"))yield break;
        folder=File.ReadAllText("check-task").Trim();role=Path.GetFileName(Directory.GetCurrentDirectory());
        writer=new StreamWriter(Path.Combine(folder,role+".log"),false,Encoding.UTF8){AutoFlush=true};
        guided=File.Exists(Path.Combine(folder,"guided"));Log("START");
        var worker=Setup();
        while(true){
            try{if(!worker.MoveNext())break;}catch(Exception e){Fail(e);yield break;}
            yield return worker.Current;
        }
    }
    IEnumerator Setup(){
        mod=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance;
        for(int i=0;i<20 || Time.realtimeSinceStartup<4;i++){
            foreach(var k in FindObjectsByType<InputManager>(FindObjectsSortMode.None))k.enabled=false;
            yield return null;
        }
        var nt=T("NativeCabaretClient");native=mod.GetComponent(nt);
        // Menu changes in a batch player must not dispose the simulated venue's foley.
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged-=(UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,UnityEngine.SceneManagement.Scene>)Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,UnityEngine.SceneManagement.Scene>),mod,mod.GetType().GetMethod("SceneChanged",All));
        if(Get(native,"client")!=null)throw new Exception("unexpected session");
        ((Behaviour)native).enabled=false;
        new Harmony("starlight.test.twinrooms").Patch(nt.GetMethod("Boot",All),prefix:new HarmonyMethod(typeof(Check),"SkipMenu"));
        Put(native,"mapHash",nt.GetMethod("GetNativeMapHash",All).Invoke(null,null));
        Time.timeScale=1;QualitySettings.vSyncCount=0;Application.targetFrameRate=42;
        foreach(var l in FindObjectsByType<Light>(FindObjectsSortMode.None))l.enabled=false;
        foreach(var c in Camera.allCameras){c.enabled=false;if(c.CompareTag("MainCamera"))c.tag="Untagged";}
        foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))r.enabled=false;
        cam=new GameObject("Twin rooms").AddComponent<Camera>();cam.tag="MainCamera";cam.enabled=false;
        cam.nearClipPlane=.04f;cam.farClipPlane=360;cam.allowHDR=false;cam.allowMSAA=false;
        cam.aspect=16f/9;cam.targetTexture=new RenderTexture(896,504,24,RenderTextureFormat.ARGB32);
        root=new GameObject("Starlight Cabaret");root.transform.position=new Vector3(0,0,-68);root.SetActive(false);
        DontDestroyOnLoad(root);DontDestroyOnLoad(cam.gameObject);
        var wing=BuildWing();while(wing.MoveNext())yield return wing.Current;
        Log("BUILT");
        Connect();
    }
    void Connect(){
        generation++;connectAt=Utc();join=hello=ready=disconnecting=false;
        Put(native,"active",false);Put(native,"state",null);Put(native,"lastFullTick",0UL);
        Put(native,"serverTick",0UL);Put(native,"motionTick",0UL);Put(native,"epoch",0UL);Put(native,"lastMotorTick",0UL);
        var c=client=new LoadBalancingClient(ConnectionProtocol.Udp);
        Put(native,"client",c);
        c.NickName="WinterGuest"+role;c.AuthValues=new AuthenticationValues(Guid.NewGuid().ToString("N"));
        int port=44300+10*(role[0]-'A');
        c.AddressRewriter=(addr,k)=>{
            int original=int.Parse(addr.Substring(addr.LastIndexOf(':')+1));
            if(original>=port&&original<=port+2)return "127.0.0.1:"+original;
            int off=original-42850;
            if(off<0||off>2)throw new Exception("Unexpected audit port "+original);
            Log("ROUTE "+original+" via "+(port+off));
            return "127.0.0.1:"+(port+off);
        };
        c.StateChanged+=(old,next)=>Log("NET "+next);
        c.OpResponseReceived+=o=>{if(o.ReturnCode!=0)Log("RESPONSE "+o.OperationCode+" "+o.ReturnCode+" "+o.DebugMessage);};
        c.EventReceived+=e=>{
            if(e.Sender!=0 || c!=client || disconnecting)return;
            if(e.Code==181)Log("REJECT "+e.CustomData);
            if(e.Code==181 || e.Code==185 || e.Code==186 || e.Code==188 || e.Code==189 || e.Code==190){
                Call(native,"OnEvent",e);
                if(e.Code==185)motion++;
                if(e.Code==189)patches++;
                if(e.Code==190 && !ready && (bool)Get(native,"active")){
                    ready=true;Log("JOIN "+Actor+" "+World["tick"]+" "+World["players"].Count()+" "+World["epoch"]);
                }
            }
        };
        if(!c.ConnectUsingSettings(new AppSettings{Server="127.0.0.1",Port=port,UseNameServer=true,FixedRegion="europe",AppIdRealtime=File.ReadAllText(Path.Combine(folder,"app-id")).Trim(),AppVersion=File.ReadAllText(Path.Combine(folder,"app-version")).Trim(),Protocol=ConnectionProtocol.Udp,EnableProtocolFallback=false}))throw new Exception("connect");
    }
    int motion,patches;
    bool guided;
    void Pump(){
        client.Service();
        if(disconnecting)return;
        if(!ready&&!join&&Utc()-connectAt>20000){
            if(generation>=4)throw new TimeoutException("Failed four connection attempts");
            Log("RETRY connection "+client.State);
            client.Disconnect();
            Connect();
            return;
        }
        if(!join && client.State==ClientState.ConnectedToMasterServer){
            join=true;if(!client.OpJoinRoom(new EnterRoomParams{RoomName="WinterCheck"}))throw new Exception("join");
        }
        if(!hello && client.InRoom){hello=true;Call(native,"OnJoinedRoom");}
    }
    static Vector3 Vec(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
JObject input=new JObject{{"direction",new JArray(0,0)},{"yaw",0},{"pitch",0}};
    long nextInput;
    uint seq;
    void Control(bool reliable){
        input["seq"]=++seq;
        Call(native,"Transmit",new JObject{{"op","input"},{"input",input.DeepClone()}},reliable);
        nextInput=Utc()+38;
    }
    string prev,room;
    long nextPoll;
    void Update(){
        if(client==null || done)return;
        try{Run();}catch(Exception e){Fail(e);}
    }
    void ResultChecks(){
        var log=World["quest"]?["results"] as JArray;
        if(log==null||log.Count!=2||(string)log[0]["room"]!="curling")return;
        var first=(JObject)log[0];
        var method=T("QuestConsole").GetMethod("OutcomeLabel",All);
        var match=T("QuestRooms").GetMethod("CurlingMatch",All);
        bool Test(JArray rows)=>(bool)match.Invoke(null,new object[]{rows[0],null,rows,0});
        string Describe(JToken r)=>(string)method.Invoke(null,new object[]{r,"win"});
        string label=Describe(first),win=Describe(log[1]);
        if(!Test(log)||Test(new JArray(first.DeepClone()))||!label.StartsWith("0")||
            !win.StartsWith(log[1]["points"].ToString())||
            Describe(new JObject{{"room","boiler"},{"outcome","solved"},{"points",1}})!="win")
            throw new Exception("round results display");
        Log("CURL_RESULTS loser="+label+" winner="+win+" expiredFinale=true solo=false");
    }
    long aimStart;
    string lastPilot;
    double lastClock;
    long lastClockAt;
    JObject delayed;
    double SweepTick()=>(double)T("NativeCabaretClient").GetProperty("QuestClock",All).GetValue(null);
    JObject pending;
    void Run(){
        Pump();var now=Utc();JObject cue=null;
        if(now>=nextPoll){
            nextPoll=now+12;var path=Path.Combine(folder,"cue");
            if(File.Exists(path)){
                var contents=File.ReadAllText(path);
                if(contents!=prev){
                    cue=JObject.Parse(contents);
                    if((string)cue["name"]=="stop"){Finish(null);return;}
                    if(ready && client.InRoom && World!=null){
                        prev=contents;room=(string)cue["room"];
                    }else cue=null;
                }
            }
        }
        if(ready && !client.InRoom)throw new Exception("Lost network session: "+client.State);
        if(!ready || !client.InRoom || World==null)return;
        double nowTick=SweepTick();
        if(nowTick<lastClock-1e-5)throw new Exception($"rewound from {lastClock} to {nowTick}");
        lastClock=nowTick;
        if(now-lastClockAt>=100){lastClockAt=now;Log($"TIME {nowTick:F4} {World["tick"]} {Get(native,"lastMotorTick")} {client.LoadBalancingPeer.RoundTripTime}");}
        bool active=room!=null && World["quest"]?["rooms"]?.Any(r=>(string)r["id"]==room)==true;
        if(active)ShowQuest(room);
        if(cue==null && pending!=null)cue=pending;
        var controller=Path.Combine(folder,"pilot");
        if(File.Exists(controller)){
            string data=File.ReadAllText(controller);
            if(data!=lastPilot){
                lastPilot=data;
                var moves=JObject.Parse(data);
                if(moves[Actor.ToString()] is JObject move){
                    input=move;
                    if(now>=nextInput || move["jump"]?.Value<bool>()==true)Control(false);
                }
            }
        }
        if(cue!=null){
            string name=(string)cue["name"];
            if(cue["walk"] is JArray walk){
                input["direction"]=walk.DeepClone();
                input["yaw"]=(int?)cue["yaw"]??0;
                Control(false);
            }
            if((int?)cue["replay"]==Actor){
                if(delayed==null)throw new Exception("Missing delayed press");
                Log("DELAYED "+delayed.ToString(Newtonsoft.Json.Formatting.None));
                T("NativeCabaretClient").GetMethod("QuestAction",All).Invoke(null,new object[]{delayed.DeepClone()});
            }
            var cmd=cue["act"] as JObject;
            if(cmd!=null && (int)cue["actor"]==Actor){
                string op=(string)cmd["action"];
                if(op=="input"){
                    cmd.Remove("action");input.Merge(cmd,new JsonMergeSettings{MergeArrayHandling=MergeArrayHandling.Replace});Control(true);
                }else{
                    if(op=="quest_press" && active){
                        if(pending==null)aimStart=now;
                        if(room=="loom"){
                            var sweep=qRun["state"];
                            if(sweep is not JObject || (int)sweep["attempt"]<(int)cue["attempt"] || nowTick<(double)cue["when"]){
                                if(now-aimStart<6200){pending=cue;if(now>=nextInput)Control(false);return;}
                                throw new Exception("Clock not ready for "+name);
                            }
                            if((int)sweep["attempt"]!=(int)cue["attempt"] || (ulong)qRun["begun"]!=(ulong)cue["begun"]){
                                pending=null;Log("STALE "+name);
                                File.WriteAllText(Path.Combine(folder,role+".ack"),name);
                                return;
                            }
                            cmd=(JObject)QStatic("QuestRooms","PressMessage",qView,qRun,(int)cmd["button"]);
                            delayed=(JObject)cmd.DeepClone();
                            Log("PRESS "+name+" "+nowTick.ToString("F3")+" "+cmd.ToString(Newtonsoft.Json.Formatting.None));
                        }
                        var valid=AimQuest(room,(int)cmd["button"]);
                        if(!valid && now-aimStart<950){pending=cue;if(now>=nextInput)Control(false);return;}
                        pending=null;
                        Log("TARGET "+name+" "+valid);
                        if(!valid){
                            File.WriteAllText(Path.Combine(folder,role+".ack"),name);
                            return;
                        }
                    }
                    if(!guided)Control(true);
                    T("NativeCabaretClient").GetMethod("QuestAction",All).Invoke(null,new object[]{cmd});
                }
                Log("ACT "+name+" "+Actor+" "+cmd.ToString(Newtonsoft.Json.Formatting.None));
            }
            if((bool?)cue["capture"]==true && active)CaptureQuest(room,name);
            if((bool?)cue["defs"]==true){
                var defs=(JObject)T("NativeCabaretClient").GetProperty("QuestDefs",All).GetValue(null);
                if(defs==null)throw new Exception("No quest definitions on connection");
                File.WriteAllText(Path.Combine(folder,role+"-defs.json"),defs.ToString(Newtonsoft.Json.Formatting.None));
            }
            if((bool?)cue["state"]==true){

                var view=new JObject{{"actor",Actor},{"peers",new JArray(client.CurrentRoom.Players.Keys.OrderBy(a=>a))},{"seq",seq},{"clock",nowTick},{"motorTick",(ulong)Get(native,"lastMotorTick")},{"motionTick",(ulong)Get(native,"motionTick")},{"tick",World["tick"]},{"quest",World["quest"]},{"players",World["players"]}};
                File.WriteAllText(Path.Combine(folder,role+"-"+name+".json"),view.ToString(Newtonsoft.Json.Formatting.None));
            }
            File.WriteAllText(Path.Combine(folder,role+".ack"),name);
            Log("ACK "+name+" "+World["tick"]+" "+(active?room:"-"));
        }
        if(!guided && now>=nextInput)Control(false);
    }
}
