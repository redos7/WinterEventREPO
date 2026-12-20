// Room-pair observer. The native client is the only source of room, actor and prop data.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public partial class Check
{
    const BindingFlags QMembers=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    const int QWidth=1024,QHeight=640,QLayer=26;
    MonoBehaviour qRooms,qProps,qSnow;
    object qTrain,qHall;
    Array qViews,qItems;
    JObject qDefs,qPlayer,qRun;
    JArray qFull;
    object qView;
    Transform qCoach;
    int qIndex=-1,qAim=-1,qAimFrame=-1;
    bool qPlaying;
    Camera qPhoto;
    string qRoom;
    int[] qLive;
    object QStatic(string type,string method,params object[] args)=>T(type).GetMethod(method,QMembers).Invoke(null,args);
    MonoBehaviour QPart(string name){
        var part=(MonoBehaviour)root.AddComponent(T(name));
        part.enabled=false;
        return part;
    }

    IEnumerator BuildWing(){
        root.SetActive(true);
        var wing=QPart("QuestWing");
        var load=(IEnumerator)Call(wing,"Load");
        while(load.MoveNext())yield return load.Current;
        if(!(bool)Call(wing,"get_Ready"))throw new InvalidOperationException("Quest wing did not finish loading");
        qRooms=QPart("QuestRooms");
        qProps=QPart("NativeProps");
        // The travelling lock is attached to the nearest real coach. The quest
        // snowman uses the same snow and shared lump pool as the estate.
        var grounds=new GameObject("Quest train and estate");
        grounds.transform.SetParent(root.transform,false);grounds.SetActive(false);
        qHall=Activator.CreateInstance(T("VenueModel"),QMembers,null,new object[]{grounds},null);
        qTrain=Activator.CreateInstance(T("ExcursionTrain"),QMembers,null,new object[]{qHall,null},null);
        qCoach=grounds.transform.Find("Guided passenger carriage");
        Call(grounds.AddComponent(T("TrainVisuals")),"Bind",qTrain);
        grounds.SetActive(true);
        if(Get(mod,"Foley")==null)
            Put(mod,"Foley",Activator.CreateInstance(T("EventFoley"),QMembers,null,new object[]{qHall},null));
        qSnow=QPart("Snowmen");Call(qSnow,"Bind",qHall);
        cam.enabled=true;cam.tag="MainCamera";
        cam.nearClipPlane=.025f;cam.farClipPlane=65;cam.aspect=(float)QWidth/QHeight;
        cam.transform.position=new Vector3(220,1.6f,-68);
        qPhoto=new GameObject("Quest readback").AddComponent<Camera>();
        qPhoto.transform.SetParent(root.transform,false);qPhoto.enabled=false;
        qPhoto.nearClipPlane=.025f;qPhoto.farClipPlane=65;qPhoto.aspect=cam.aspect;
        qPhoto.allowHDR=false;qPhoto.allowMSAA=false;
        qPhoto.clearFlags=CameraClearFlags.SolidColor;qPhoto.backgroundColor=new Color(.11f,.14f,.19f);
        qPhoto.cullingMask=1<<QLayer;
        RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.36f,.37f,.44f);
        Log("WING loaded native assets, train, snow and quest audio");
        yield return null;
    }

    void QBuildLive(JObject defs){
        var rooms=(JArray)defs["rooms"];
        var peer=(Photon.Realtime.LoadBalancingClient)Get(native,"client");
        var source=peer.CurrentRoom.CustomProperties["native_prop_defs"] as string;
        if(string.IsNullOrEmpty(source))throw new InvalidDataException("Missing native_prop_defs");
        var props=JArray.Parse(source);
        if(qItems==null){
            // Keep the native wire indices intact for event 188. Unused estate
            // props need slots but no renderers. Avoid starting stock grab and
            // Photon callbacks in an observer with no stock player controller.
            var ids=new HashSet<int>(rooms.SelectMany(r=>r["props"].Values<int>()));
            var itemType=T("NativeProps").GetNestedType("Item",QMembers);
            qItems=Array.CreateInstance(itemType,props.Count);
            for(int i=0;i<props.Count;i++){
                if((string)props[i]["kind"]=="snow_lump")ids.Add(i);
                if(!ids.Contains(i)){qItems.SetValue(Activator.CreateInstance(itemType,true),i);continue;}
                var item=Call(qProps,"Create",i,(JObject)props[i]);
                var shell=(GameObject)Get(item,"Root");
                var go=new GameObject(shell.name);go.SetActive(false);go.transform.SetParent(root.transform,false);
                while(shell.transform.childCount>0){
                    var child=shell.transform.GetChild(0);
                    foreach(var behaviour in child.GetComponentsInChildren<PhysGrabObjectCollider>(true))DestroyImmediate(behaviour);
                    child.SetParent(go.transform,false);
                }
                Put(item,"Root",go);qItems.SetValue(item,i);
                // Keep the original stock body inert. All poses are supplied
                // by the live full snapshot and subsequent native samples.
                go.SetActive(true);
            }
            qLive=ids.OrderBy(i=>i).ToArray();
            Put(qProps,"items",qItems);
            Call(qProps,"Dress");
        }
        Call(qRooms,"Build",defs);
        qViews=(Array)Get(qRooms,"views");qDefs=defs;
        if(qViews.Length!=rooms.Count)throw new InvalidDataException("Mismatch in quest view count");
        Log($"WING joined rooms={qViews.Length} items={qItems.Length} renderedProps={qLive.Length}");
    }

    void QPoseProps(){
        var full=World["props"] as JArray;
        if(full==null||full.Count!=qItems.Length)throw new InvalidDataException("Missing or mismatched native prop snapshot");
        if(!ReferenceEquals(full,qFull)){
            ulong tick=(ulong?)World["props_tick"]??(ulong)World["tick"];
            foreach(int i in qLive){
                var p=(JArray)full[i];int flags=(int)p[8];
                var turn=new Quaternion((float)p[3],(float)p[4],(float)p[5],(float)p[6]).normalized;
                Call(qProps,"Accept",i,Vec(p),turn,(int)p[7],flags>>1,(flags&1)!=0,tick);
            }
            qFull=full;
        }
        // Do not call SyncGrab: a menu observer has no PhysGrabber and
        // would ask the server to drop whatever the test actor is carrying.
        Call(qProps,"Present");
        foreach(int i in qLive){
            var tag=(Transform)Get(qItems.GetValue(i),"Tag");
            if(tag)tag.rotation=Quaternion.LookRotation(tag.position-cam.transform.position,Vector3.up);
        }
        Call(qSnow,"Update");
    }

    ulong checkedBeat;
    void ShowQuest(string room){
        var defs=(JObject)QStatic("NativeCabaretClient","get_QuestDefs");
        var quest=World?["quest"] as JObject;
        if(defs==null||!(quest?["rooms"] is JArray runs))throw new InvalidDataException("Missing live native quest");
        if(!ReferenceEquals(qDefs,defs))QBuildLive(defs);
        if(runs.Count!=qViews.Length)throw new InvalidDataException("Quest state room count mismatch");
        qPlayer=(JObject)World["players"].First(p=>(int)p["actor"]==Actor);
        int here=qPlayer["wing"]?.Type==JTokenType.Integer?(int)qPlayer["wing"]:-1;
        bool staff=((string)qPlayer["role"]?["kind"]??"guest")!="guest";
        bool Member(int id)=>id>0&&quest["teams"]?.Any(t=>(int)t["id"]==id&&t["members"].Any(p=>(int)p==Actor))==true;
        if(here<0)for(int i=0;i<runs.Count;i++)
            if((string)defs["rooms"][i]["id"]=="voyage"&&Member((int?)runs[i]["team"]??0))here=i;
        qIndex=Array.FindIndex(defs["rooms"].ToArray(),r=>(string)r["id"]==room);
        if(qIndex<0)throw new InvalidDataException("Unknown quest room "+room);
        qView=qViews.GetValue(qIndex);qRun=(JObject)runs[qIndex];
        var body=Vec(qPlayer["position"])-Vector3.up*.9f;
        if(room=="loom" && here==qIndex) {
            // Feed presentation the on-foot position replicated by the server.
            var pc=PlayerController.instance;
            var centre=Vec(qPlayer["position"]);
            body=centre-Vector3.up*(pc && pc.Crouching?.2125f:.85f);
        }
        if(room=="voyage")Call(qTrain,"FixedStep");
        if(qRoom!=room){
            qRoom=room;qAim=-1;
            Log($"ROOM {room} actor={Actor} wing={here} team={qRun["team"]} tick={World["tick"]} staff={staff}");
        }
        QPointCamera(room,"");
        if(room=="voyage"){
            var center=Rider(Vec(qPlayer["position"]));
            body=center-Vector3.up*.9f;
            cam.transform.position=center+Vector3.up*.63f;
        }
        QPoseProps();
        // The camera may be surveying a room other than the actor's. Only
        // the real assigned room and staff role control disclosure of clues.
        if(MenuManager.instance&&here>=0&&((string)defs["rooms"][here]["id"]=="belfry"||room=="loom"))
            Put(MenuManager.instance,"currentMenuPage",null);
        bool finish=here==qIndex && qRun["finale"] is JObject && checkedBeat!=(ulong)qRun["begun"];
        var eye=Camera.main;
        Vector3 savedEye=eye?eye.transform.position:body;
        // Exercise the distant camera case on client D for the one-shot dispatch.
        if(finish && role=="D" && eye)eye.transform.position=Vector3.zero;
        Vector3 beatCentre=(Vector3)Get(qView,"Centre");
        float separation=finish?Vector3.Distance(eye?eye.transform.position:body,beatCentre):0;
        for(int i=0;i<runs.Count;i++)Call(qRooms,"Present",qViews.GetValue(i),(JObject)runs[i],quest,staff,i==here,body);
        if(finish){
            if(eye && role=="D")eye.transform.position=savedEye;
            checkedBeat=(ulong)qRun["begun"];
            var fx=GameObject.Find("Quest payoff "+room);
            var light=fx?fx.GetComponent<Light>():null;
            Log($"BEAT {room} {checkedBeat} {separation:F1} {fx!=null} {light!=null&&light.enabled} {eye==cam}");
        }
        var local=here>=0&&here<runs.Count?qViews.GetValue(here):null;
        var run=local==null?null:(JObject)runs[here];
        int team=(int?)run?["team"]??0;
        bool playing=team!=0&&(Member(team)||Member((int?)run["state"]?["rival"]??0));
        qPlaying=playing&&here==qIndex;
        Call(qRooms,"RoomSound",playing?local:null,playing?run:null);
        var keeper=Get(qRooms,"keeper");
        if(playing){
            if(keeper!=null)Call(keeper,"Place",Get(local,"Rail"));
            if(!(run["finale"] is JObject))Call(qRooms,"Cue",local,run);
        }else{
            if(keeper!=null)Call(keeper,"Hide");
            Put(qRooms,"cueRun",null);
        }
        Call(qRooms,"LateUpdate");
        if(room=="floor")ObserveFloor(here==qIndex,body,staff);
        if(room=="scales"&&qPlaying){
            string Trace(int n){
                int id=(int)defs["rooms"][qIndex]["props"][n];
                var item=qItems.GetValue(id);
                var raw=(Vector3)Get(item,"ToPosition");
                var shown=((GameObject)Get(item,"Root")).transform.position;
                var offset=(Vector3)Get(item,"Offset");
                var speed=(Vector3)Get(item,"Velocity");
                return FormattableString.Invariant($"id={id} tick={Get(item,"Tick")} raw={raw.y:F5} actual={shown.y:F5} offset={offset.y:F5} vy={speed.y:F5}");
            }
            var scales=Get(qView,"Scales");
            var lift=(float)Get(scales,"lift");
            var decks=(Transform[])Get(scales,"decks");
            var beam=(Transform)Get(scales,"beam");
            var angle=Mathf.DeltaAngle(0,beam.eulerAngles.z);
            Log(FormattableString.Invariant($"PAN {World["tick"]} lift={lift:F5} {Trace(0)} {Trace(1)} left={decks[0].position.y:F5} right={decks[1].position.y:F5} angle={angle:F5}"));
        }
    }

    object observedFloor;
    Renderer[] chalkRenderers,glowRenderers;
    JObject floorReport;
    void ObserveFloor(bool inside,Vector3 body,bool staff){
        if((int?)qRun["team"]<=0 || !(qRun["state"] is JObject s) || !(s["safe"] is JArray safe)){
            floorReport=null;return;
        }
        var floor=Get(qView,"Floor");
        if(!ReferenceEquals(observedFloor,floor)){
            observedFloor=floor;
            var tiles=(Array)Get(floor,"tiles");
            chalkRenderers=tiles.Cast<object>().Select(t=>(Renderer)Get(t,"Chalk")).ToArray();
            glowRenderers=tiles.Cast<object>().Select(t=>(Renderer)Get(t,"Glow")).ToArray();
        }
        JArray Shown(Renderer[] marks){
            var result=new JArray();
            for(int i=0;i<marks.Length;i++){
                var r=marks[i];
                if(r&&r.enabled&&r.gameObject.activeInHierarchy&&!r.forceRenderingOff)result.Add(i);
            }
            return result;
        }
        var spot=(Light)Get(floor,"lamp");
        var cone=(GameObject)Get(floor,"lampCone");
        var mesh=cone?cone.GetComponent<Renderer>():null;
        bool light=spot&&spot.isActiveAndEnabled;
        bool bulb=cone&&cone.activeInHierarchy&&mesh&&mesh.enabled&&!mesh.forceRenderingOff;
        bool gallery=inside&&(bool)QStatic("QuestRooms","OnGallery",qView,body);
        bool awaiting=(bool)Get(floor,"AwaitingRole");
        int chalk=(int)Call(floor,"get_Chalked"),first=(int)Get(floor,"lampRow"),count=(int)Get(floor,"litRows");
        int cols=(int)Get(floor,"cols"),expected=0;
        if(!awaiting&&(staff||gallery||(inside&&(bool?)s["solo"]==true)))
            for(int i=0;i<safe.Count;i++)
                if((int)safe[i]==1&&(first<0||(i/cols>=first&&i/cols<first+count)))expected++;
        // Sample every frame, including frames whose quest object hasn't been replaced.
        // Rendering can advance with the motion clock while its last wire lamp stays still.
        floorReport=new JObject{
            {"actor",Actor},{"level",qRun["level"]},{"begun",qRun["begun"]},{"half",s["half"]},
            {"inside",inside},{"gallery",gallery},{"staff",staff},{"awaiting",awaiting},{"slots",s["slots"]},
            {"lamp_started",s["lamp_started"]},{"lamp_waiting",s["lamp_waiting"]},{"wire_lamp",s["lamp"]},{"wire_lamp_rows",s["lamp_rows"]},
            {"lamp",first},{"lamp_rows",count},{"light",light},{"bulb",bulb},
            {"chalk",chalk},{"expected_chalk",expected},{"chalk_tiles",Shown(chalkRenderers)},{"glow_tiles",Shown(glowRenderers)},
            {"arrived",s["arrived"]},{"mistakes",qRun["mistakes"]},{"finale",qRun["finale"] is JObject},
            {"direction",(string)QStatic("QuestRooms","Direction",qView,s,qRun,body)},
            {"clock",(double)Get(floor,"lampTick")},{"sweep_clock",SweepTick()},{"tick",World["tick"]},{"client_tick",(ulong)QStatic("NativeCabaretClient","get_FestiveTick")},
            {"server_tick",(ulong)Get(native,"serverTick")},{"motion_tick",(ulong)Get(native,"motionTick")},
            {"motor_tick",(ulong)Get(native,"lastMotorTick")},{"reliable_tick",(ulong)Get(native,"lastFullTick")},
            {"safe",safe},{"cols",cols},{"frame",Time.frameCount}
        };
        Log("FLOOR "+floorReport.ToString(Newtonsoft.Json.Formatting.None));
    }

    Vector3 Rider(Vector3 fallback){
        object[] a={Actor,Vector3.zero};
        return (bool)Call(qTrain,"NativeRiderCenter",a)?(Vector3)a[1]:fallback;
    }
    bool AimQuest(string room,int button){
        if(qRoom!=room||qPlayer==null)ShowQuest(room);
        qAim=-1;qAimFrame=Time.frameCount;
        var pts=(Vector3[])Get(qView,"Points");
        if(!qPlaying||button<0||button>=pts.Length||!(qRun["state"] is JObject state)||qRun["finale"] is JObject){
            Log($"AIM {room} actor={Actor} button={button} unavailable playing={qPlaying} points={pts.Length}");return false;
        }
        var body=Vec(qPlayer["position"]);if(room=="voyage")body=Rider(body);
        var eye=body+Vector3.up*.63f;
        var to=pts[button];
        if(room=="memory"){
            var label=((Array)Get(qView,"Marks")).GetValue(button);
            to=((Component)Get(label,"Text")).transform.position;
        }
        if(room=="belfry")to-=(Vector3)QStatic("QuestRooms","Facing",to,(Vector3)Get(qView,"Centre"))*.52f;
        cam.transform.position=eye;cam.transform.LookAt(to);cam.fieldOfView=70;
        if(room=="loom"){
            var pc=PlayerController.instance;
            var hip=(Vector3)QStatic("QuestRooms","LoomCentre",body-Vector3.up*.85f);
            if(Vector3.Distance(body,hip)>.15f)throw new Exception($"Controller centre {hip} vs actor {body}");
            body=hip;
        }
        var best=(int)QStatic("QuestRooms","Target",qView,state,body,cam.transform);
        var owners=Get(qView,"Owners") as JArray;
        var owner=owners!=null&&button<owners.Count?(int)owners[button]:0;
        bool ok=best==button&&(owner==0||owner==Actor);
        if(ok){qAim=best;Call(qRooms,"MarkTarget",qView,best,cam.transform);}
        Log(FormattableString.Invariant($"AIM {room} actor={Actor} button={button} target={best} owner={owner} range={Vector3.Distance(pts[button],body):F3} ok={ok} tick={World["tick"]}"));
        return ok;
    }

    void QPointCamera(string room,string job){
        if(job.EndsWith("-aim",StringComparison.Ordinal)&&qAimFrame==Time.frameCount&&qAim>=0)return;
        var def=qDefs["rooms"][qIndex];var c=Vec(def["center"]);var size=Vec(def["size"]);
        var at=c+new Vector3(0,1.56f,-size.z*.37f);var target=c+new Vector3(0,1.35f,size.z*.37f);
        float fov=62;
        void View(float x,float y,float z,float tx,float ty,float tz,float angle=62){
            at=c+new Vector3(x,y,z);target=c+new Vector3(tx,ty,tz);fov=angle;
        }
        switch(room){
            case "wardrobe": View(-.12f,1.67f,-2.71f,0,1.45f,3.6f,62);break;
            case "telegraph":case "photolab":View(.6f,1.56f,.08f,4.9f,1.3f,0,64);break;
            case "loom":
                if(job.EndsWith("-cloth") && role=="D")View(0,3.27f,-2f,0,3.04f,3.8f,67);
                else if(job.EndsWith("-hall"))View(.0f,2.26f,-4.45f,0,2.03f,2.14f,76);
                else if(job.EndsWith("-rear"))View(3.6f,1.62f,2.4f,-2.7f,1.7f,-3.7f,74);
                else if(role=="A")View(0f,2.18f,-4.54f,0f,2.15f,2.15f,78);
                else if(role=="D")View(5.55f,3.34f,-3.95f,-1.25f,1.55f,1.79f,76);
                else {
                    at=Vec(qPlayer["position"])+Vector3.up*.63f;
                    target=at+Vector3.forward*1.4f;
                    fov=70;
                }
                break;
            case "chest":View(-2.18f,2.78f,-6.35f,.18f,.92f,-.65f,68);break;
            case "warehouse":View(0,1.56f,2.9f,-.5f,3.37f,-3.8f,69);break;
            case "boiler":View(.1f,1.58f,-3.1f,0,1.36f,2.5f,70);break;
            case "floor":View(-.08f,4.26f,-4.58f,.04f,0,-.69f,78);break;
            case "memory":View(.04f,1.56f,-.13f,0,1.35f,3.28f,63);break;
            case "mirrors":View(.6f,3.46f,4.56f,-.3f,1.39f,-1.5f,67);break;
            case "bridge":View(-1.78f,3.3f,-5.71f,.1f,.38f,.2f,68);break;
            case "greenhouse":View(.04f,1.56f,-.13f,0,1.48f,3.62f,58);break;
            case "kitchen":View(.2f,3.61f,-3.66f,0,.32f,-.82f,78);break;
            case "library":View(.16f,3.86f,-3.53f,0,0,1.2f,73);break;
            case "range":View(-.65f,2.52f,-6.28f,0,0,-1.26f,66);break;
            case "cellar":View(.55f,2.06f,-.1f,-2.3f,.95f,-2.48f,69);break;
            case "belfry":View(0,1.56f,-3.7f,0,1.35f,3.7f,63);break;
            case "voyage":
                var car=(Transform)QStatic("ExcursionTrain","CarNear",Vec(qPlayer["position"]));
                if(!car)car=qCoach;
                at=car.TransformPoint(new Vector3(.04f,2.32f,1.78f));
                target=car.TransformPoint(new Vector3(0,1.8f,0));fov=67;break;
            case "mailrush":View(-5.3f,2.19f,-3.12f,-8.5f,1.14f,0,64);break;
            case "scales":View(-2.7f,4.89f,-6.28f,-.14f,2.48f,1.04f,73);break;
            case "safe":View(-3.06f,1.4f,.05f,-5.3f,1.34f,0,63);break;
            case "snowman":View(-3.8f,2.98f,-3.5f,.24f,1.05f,.44f,70);break;
            case "curling":View(-1.77f,2.5f,-12.67f,.35f,.32f,-5.23f,51);break;
        }
        if(room!="voyage"){
            if(job.EndsWith("-wide",StringComparison.Ordinal)||job.EndsWith("-reverse",StringComparison.Ordinal)){
                float side=job.EndsWith("-wide",StringComparison.Ordinal)?-1:1;
                View(size.x*.375f*side,Mathf.Min(3.8f,size.y*.71f),size.z*.37f*side,0,1.25f,0,74);
            }
            if(job.EndsWith("-board",StringComparison.Ordinal)){
                target=(Vector3)Get(qView,"BoardAt");
                at=target+(Vector3)Get(qView,"BoardNormal")*3.15f-Vector3.up*.37f;fov=43;
            }
        }
        cam.transform.position=at;cam.transform.LookAt(target);cam.fieldOfView=fov;
    }

    void CaptureQuest(string room,string job){
        if(room=="loom" && qPlaying && qRun["state"] is JObject loom && !(qRun["finale"] is JObject)){
            var centre=Vec(qPlayer["position"]);
            var p=(Vector3)QStatic("QuestRooms","LoomCentre",centre-Vector3.up*.85f);
            var ribbon=Get(qView,"Ribbon");
            string call=((TMPro.TMP_Text)Get(ribbon,"call")).text;
            Log($"HUD {job} centre={p} authoritative={centre} label={call}");
            if(Vector3.Distance(centre,p)>.15f)throw new Exception($"Controller centre {p} vs actor {centre}");
        }
        if(qRoom!=room||qView==null)ShowQuest(room);
        if((string)qRun["id"]!=room)throw new InvalidDataException("Quest run id differs from the live definition");
        QPointCamera(room,job);
        qPhoto.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
        qPhoto.fieldOfView=cam.fieldOfView;
        var hud=root.GetComponentsInChildren<Canvas>().FirstOrDefault(k=>k.name=="Choir score"||k.name=="Aurora Loom score");
        var old=RenderTexture.active;
        var target=RenderTexture.GetTemporary(QWidth,QHeight,24,RenderTextureFormat.ARGB32);
        Texture2D image=null;
        try{
            qPhoto.targetTexture=target;
            if(hud){
                hud.renderMode=RenderMode.ScreenSpaceCamera;hud.worldCamera=qPhoto;hud.planeDistance=.08f;
                Canvas.ForceUpdateCanvases();
            }
            // Isolate the readback from the game's menu camera and any canvases
            // it activates between network messages. Include recently spawned VFX.
            var renderers=root.GetComponentsInChildren<Renderer>();
            foreach(var r in renderers)if(!r.GetComponent<Collider>())r.gameObject.layer=QLayer;
            // Keep all live physics layers intact, including grab targets.
            foreach(var r in renderers)if(r.enabled)qPhoto.cullingMask|=1<<r.gameObject.layer;
            if(hud)foreach(var t in hud.GetComponentsInChildren<Transform>())t.gameObject.layer=QLayer;
            qPhoto.Render();
            RenderTexture.active=target;
            image=new Texture2D(QWidth,QHeight,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,QWidth,QHeight),0,0,false);image.Apply(false);
            int lo=255,hi=0;
            var pixels=image.GetPixels32();
            for(int i=0;i<pixels.Length;i+=11){
                var p=pixels[i];int y=(54*p.r+183*p.g+19*p.b)>>8;
                lo=Math.Min(lo,y);hi=Math.Max(hi,y);
            }
            if(hi-lo<12)throw new InvalidDataException($"Blank quest frame {room}/{job}: luminance {lo}..{hi}");
            var bytes=image.EncodeToJPG(94);
            File.WriteAllBytes(Path.Combine(folder,role+"-"+job+".jpg"),bytes);
            var clips=root.GetComponentsInChildren<AudioSource>().Where(a=>a.isPlaying)
                .Select(a=>a.name+"/"+(a.clip?a.clip.name:"oneshot")).Distinct().ToArray();
            var planes=GeometryUtility.CalculateFrustumPlanes(qPhoto);
            int visible=renderers.Count(r=>r.enabled&&!r.forceRenderingOff&&GeometryUtility.TestPlanesAABB(planes,r.bounds));
            var props=new JArray();
            foreach(int i in qDefs["rooms"][qIndex]["props"]){
                var item=qItems.GetValue(i);
                var go=(GameObject)Get(item,"Root");var pos=go.transform.position;
                var raw=(Vector3)Get(item,"ToPosition");
                props.Add(new JObject{{"index",i},{"kind",(string)Get(item,"Kind")},{"tick",(ulong)Get(item,"Tick")},
                    {"holders",(int)Get(item,"Holders")},{"position",new JArray(pos.x,pos.y,pos.z)},
                    {"server",new JArray(raw.x,raw.y,raw.z)},
                    {"rendered",go.GetComponentsInChildren<Renderer>().Any(r=>r.enabled&&!r.forceRenderingOff&&GeometryUtility.TestPlanesAABB(planes,r.bounds))}});
            }
            var beam=(LineRenderer)Get(qView,"Beam");
            var report=new JObject{
                {"room",room},{"actor",Actor},{"tick",(ulong)World["tick"]},{"team",(int?)qRun["team"]??0},
                {"playing",qPlaying},{"position",qPlayer["position"]},{"wing",qPlayer["wing"]},
                {"controls",((Vector3[])Get(qView,"Points")).Length},{"board",(string)Get(Get(qView,"Board"),"Last")},
                {"props",props},{"beamPoints",beam?beam.positionCount:0},{"choir",hud&&hud.isActiveAndEnabled},
                {"audio",new JArray(clips)},{"visible",visible},{"luma",new JArray(lo,hi)},{"bytes",bytes.Length}
            };
            if(room=="floor"&&floorReport!=null){report["floor"]=floorReport;}
            Log("VISUAL "+job+" "+report.ToString(Newtonsoft.Json.Formatting.None));
        }catch(Exception ex){
            Log("RENDER ERROR "+room+" "+job+" "+ex.ToString().Replace("\n"," "));throw;
        }finally{
            if(hud){hud.renderMode=RenderMode.ScreenSpaceOverlay;hud.worldCamera=null;}
            RenderTexture.active=old;qPhoto.targetTexture=null;
            RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);
        }
    }
}
