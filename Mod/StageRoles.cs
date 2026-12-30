using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
namespace StarlightCabaret {
 internal sealed class StageBroadcastCamera:MonoBehaviour {}
 [DefaultExecutionOrder(16000)]
 internal sealed class StageRoles:MonoBehaviour {
  static JObject own;static int ownActor;static float nextKey;
  // Newest event187 camera sample; snapshots remain the fallback when it is stale or absent.
  static int poseActor;static float posePitch,poseFov,poseAt=-10;static ulong poseTick;
  internal static void ObservePose(int actor,float pitch,float fov,ulong tick){if(actor==poseActor&&tick<=poseTick&&Time.unscaledTime-poseAt<1)return;poseActor=actor;posePitch=pitch;poseFov=fov;poseTick=tick;poseAt=Time.unscaledTime;}
  internal static bool Pose(int actor,out float pitch,out float fov){pitch=posePitch;fov=poseFov;return actor>0&&actor==poseActor&&Time.unscaledTime-poseAt<.5f;}
  TextMeshProUGUI helpLabel;
  /// Something is on: a video, the operator's picture, the scores, somebody at the microphone.
  internal static bool Showing{get;private set;}
  StageCurtains curtains;StageProps props;StageEntranceLight entrance;
  bool atMicrophone;float nextPerformerCheck;
  VenueModel hall;Camera broadcastCamera;RenderTexture picture;GameObject screen;Material screenMaterial;float nextFrame;
  internal static bool Supported=>NativeCabaretClient.World?["stage_roles"]!=null;
  internal static JObject Player(int actor)=>NativeCabaretClient.World?["players"]?.FirstOrDefault(p=>(int)p["actor"]==actor) as JObject;
  internal static JObject Mine=>ownActor==CabaretNetwork.Actor&&own!=null?own:Player(CabaretNetwork.Actor);
  internal static bool Flying=>Supported&&(bool?)Mine?["role"]?["flying"]==true;
  internal static void ObserveOwn(JObject p){if((bool?)p?["role"]?["at_desk"]==true&&(bool?)own?["role"]?["at_desk"]!=true&&PlayerController.instance)PlayerController.instance.OverrideTurnRotation(Quaternion.Euler(0,180,0),.12f);if(own!=null&&(bool?)own["role"]?["flying"]!=(bool?)p?["role"]?["flying"])NativeCabaretClient.ResetRolePrediction();own=p;ownActor=(int?)p?["actor"]??0;}
  internal static Vector3 V(JToken p)=>p is JArray a&&a.Count==3?new Vector3((float)a[0],(float)a[1],(float)a[2]):Vector3.zero;
  // When a role key was last pressed: a refusal soon after it is said on the help line (the desk may be closed).
  static float KeyAt=-100;
  internal static void Keys(bool accepting){if(!Supported||!accepting||Time.unscaledTime<nextKey)return;string role=(string)Mine?["role"]?["kind"]??"guest";string action=null;
   // The old Input and the game's Input System both: whichever is live on this machine.
   var keys=UnityEngine.InputSystem.Keyboard.current;bool Down(KeyCode legacy,UnityEngine.InputSystem.Key key)=>Input.GetKeyDown(legacy)||keys!=null&&keys[key].wasPressedThisFrame;
   bool powers=!PlayerList.Plays(role);if(powers&&Down(KeyCode.F,UnityEngine.InputSystem.Key.F))action="primary";
   if(role=="operator"&&!Places.Piloting&&Down(KeyCode.Q,UnityEngine.InputSystem.Key.Q))action="flight";
   if(role=="operator"&&Down(KeyCode.R,UnityEngine.InputSystem.Key.R))action="broadcast";
   if(powers&&Pad.Down(PadKey.Role))action="primary";else if(role=="operator")action=!Places.Piloting&&Pad.Down(PadKey.Leave)?"flight":Pad.Down(PadKey.Air)?"broadcast":action;
   if(action!=null){nextKey=Time.unscaledTime+.25f;KeyAt=Time.unscaledTime;Flip(action);}
  }
  /// How one of my role's switches stands: "primary" (the operator unseen, the DJ at the desk, the host holding the
  /// microphone), "flight", "broadcast".
  static bool Switch(string what){var r=Mine?["role"];var stage=NativeCabaretClient.World?["stage_roles"];int me=CabaretNetwork.Actor;
   if(what=="flight")return (bool?)r?["flying"]==true;if(what=="broadcast")return (int?)stage?["broadcast"]==me;
   string kind=(string)r?["kind"];return kind=="host"?(int?)stage?["microphone"]==me:(bool?)r?[kind=="dj"?"at_desk":"hidden"]==true;}
  /// (2.34.30) Turn one of them the other way: the world is told the state wanted, so a double press is one press. An older
  /// world only knows «flip»: there the second press of a double is not sent.
  internal static void Flip(string what){bool on=Wanted.Not("role "+what,Switch(what),out bool fresh);
   if(NativeCabaretClient.Implements("role_set"))NativeCabaretClient.AnyAction(new JObject{{"action","quest"},{"command",new JObject{{"do","role_set"},{"what",what},{"on",on}}}});
   else if(fresh)NativeCabaretClient.RoleAction("role_"+what);}
  /// Somebody in the quest room that the operator is showing on the stage screen: the hall hears that room
  /// through its speakers (the server sends the hall that room's voices only while it is shown).
  internal static bool OnAir(int actor){var stage=NativeCabaretClient.World?["stage_roles"];int shown=(int?)stage?["broadcast"]??0;if(shown<=0||actor<=0)return false;
   var camera=Player(shown);var p=Player(actor);if(camera==null||p==null)return false;var there=camera["wing"];var here=p["wing"];
   return there!=null&&here!=null&&there.Type==JTokenType.Integer&&here.Type==JTokenType.Integer&&(int)there==(int)here;}
  internal static bool Amplified(int actor){if(Karaoke.Amplified(actor))return true;var p=Player(actor);if(p==null)return false;string role=(string)p["role"]?["kind"];Vector3 pos=V(p["position"]);var stage=NativeCabaretClient.World?["stage_roles"];
   if(role=="dj")return Vector3.Distance(pos,V(stage?["dj_position"]))<1.5f;
   if(role!="host")return false;if((int?)stage?["microphone"]==actor)return true;
   if((int?)stage?["microphone"]>0)return false;return Vector3.Distance(pos,CabaretPlugin.Origin+new Vector3(0,1.98f,4.95f))<1.4f;
  }
  /// (2.34.40) a part a step while the hall is built behind the loading screen (HallStaging.Each)
  internal void Bind(VenueModel venue){if(hall!=null)return;hall=venue;HallStaging.Each("stage roles",()=>entrance=new StageEntranceLight(transform,hall.Mic),()=>curtains=new StageCurtains(transform),()=>props=new StageProps(transform),()=>props.Rest(),BindScreen,()=>gameObject.AddComponent<ScreenVideo>().Bind(transform),()=>gameObject.AddComponent<HallFireworks>());}
  void BindScreen(){
   screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Cabaret projection screen";Destroy(screen.GetComponent<Collider>());screen.transform.SetParent(transform,false);screen.transform.localPosition=new Vector3(0,2.48f,7.18f);screen.transform.localScale=new Vector3(6.6f,3.71f,1);
   picture=new RenderTexture(1280,720,16,RenderTextureFormat.ARGB32){name="Operator broadcast",antiAliasing=1};picture.Create();
   screenMaterial=new Material(Shader.Find("Unlit/Texture")??Shader.Find("Sprites/Default"));screenMaterial.mainTexture=picture;screen.GetComponent<Renderer>().sharedMaterial=screenMaterial;screen.SetActive(false);
   var go=new GameObject("Operator projector camera");go.transform.SetParent(transform,false);go.AddComponent<StageBroadcastCamera>();broadcastCamera=go.AddComponent<Camera>();broadcastCamera.enabled=false;
  }
  void LateUpdate(){if(hall==null||!screen)return;props.Frame();HallAcoustics.Tick();int actor=(int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0;var p=Player(actor);bool showing=NativeCabaretClient.Viewing&&actor>0&&p!=null;
   // The host's video (ScreenVideo, 2.19) has the screen while it is on: its picture, or its loading card in front.
   bool video=ScreenVideo.OnScreen&&!showing;
   bool scoring=Scores(showing||video);
   if(Time.unscaledTime>=nextPerformerCheck){atMicrophone=hall.StageLight.enabled&&PerformerAtMicrophone();nextPerformerCheck=Time.unscaledTime+.12f;}
   bool open=Showing=showing||scoring||video||atMicrophone;open|=Places.FilmWay;
   curtains.Tick(open);entrance.Tick(open,curtains.Aperture,Time.unscaledDeltaTime);
   screen.SetActive(showing||video&&ScreenVideo.Picture);
   var wanted=video&&ScreenVideo.Picture?ScreenVideo.Picture:picture;if(screenMaterial.mainTexture!=wanted)screenMaterial.mainTexture=wanted;
   if(showing&&actor!=CabaretNetwork.Actor)OwnBody.Want();
   if(!showing||!Camera.main||Time.unscaledTime<nextFrame)return;nextFrame=Time.unscaledTime+1f/20;
   broadcastCamera.CopyFrom(Camera.main);broadcastCamera.enabled=false;broadcastCamera.targetTexture=picture;broadcastCamera.aspect=16f/9;bool live=Pose(actor,out float livePitch,out float liveFov);broadcastCamera.fieldOfView=live?liveFov:(float?)p["fov"]>0?(float)p["fov"]:75;broadcastCamera.cullingMask&=~(1<<5);broadcastCamera.depth=-20;
   Vector3 position=V(p["position"])+Vector3.up*.65f;Quaternion rotation=Quaternion.Euler(live?livePitch:(float?)p["pitch"]??0,(float?)p["yaw"]??0,0);
   if(actor==CabaretNetwork.Actor){position=Camera.main.transform.position;rotation=Camera.main.transform.rotation;}
   broadcastCamera.transform.SetPositionAndRotation(position,rotation);
   // Do not recurse into the projector image in its own camera.
   // A quest room has no sky: the moon is put out for the picture taken there.
   bool roofed=actor!=CabaretNetwork.Actor&&p["wing"]!=null&&p["wing"].Type==JTokenType.Integer;
   var renderer=screen.GetComponent<Renderer>();renderer.enabled=false;if(roofed)MoonLight.Indoors(true);try{if(actor!=CabaretNetwork.Actor)OwnBody.Render(broadcastCamera,NativeCabaretClient.Guests is {} seen&&seen.TryGetValue(actor,out var filming)?filming:null);else broadcastCamera.Render();}finally{renderer.enabled=true;if(roofed)MoonLight.Indoors(false);}
  }
  bool PerformerAtMicrophone()
  {
   Vector3 mic=transform.TransformPoint(hall.Mic);
   float reach=atMicrophone?1.6f:1.15f;
   bool AtMark(Vector3 position){
    Vector3 d=position-mic;
    return d.y > -1.6f && d.y < 1.1f && d.x*d.x+d.z*d.z < reach*reach;
   }
   if(NativeCabaretClient.Viewing && NativeCabaretClient.World?["players"] is JArray players){
    int holder=(int?)NativeCabaretClient.World["stage_roles"]?["microphone"]??0;
    foreach(var player in players){
     if(holder>0 && (int?)player["actor"]!=holder)continue;
     if((bool?)player["role"]?["hidden"]==true || (bool?)player["role"]?["flying"]==true ||
        (bool?)player["tumbling"]==true || (bool?)player["riding"]==true || player["seat"]?.Type==JTokenType.Integer)continue;
     if(AtMark(V(player["position"])))return true;
    }
    return false;
   }
   var local=PlayerAvatar.instance;
   if(local && local.isActiveAndEnabled && AtMark(local.transform.position))return true;
   if(GameDirector.instance)foreach(var avatar in SemiFunc.PlayerGetAll()){
    if(avatar && avatar!=local && avatar.isActiveAndEnabled && AtMark(avatar.transform.position))return true;
   }
   return false;
  }
  internal static string Clean(string text)=>(text??"").Replace("<","‹");
  /// The role's line at the bottom left: its state first (on air, whom the camera follows, the microphone), then its keys,
  /// each saying what it will do now; a key the server refused says why for a few seconds.
  static string Help(string role){
   var r=Mine?["role"];int me=CabaretNetwork.Actor;var stage=NativeCabaretClient.World?["stage_roles"];string line;
   if(role=="operator"){int shown=(int?)stage?["broadcast"]??0,following=(int?)r?["follow"]??0;bool flying=(bool?)r?["flying"]==true,hidden=(bool?)r?["hidden"]==true;
    // Two short rows, the state over the keys: in one the line ran on under the inventory slots.
    line=L.T("Оператор")+(shown==me?L.T(" · <color=#FF6A5A>В ЭФИРЕ</color>"):"")+(following>0?L.T(" · слежу за ")+PlayerList.Short(Clean(NativeCabaretClient.NameFor(following)??(L.T("игроком ")+following)),16):"")+(flying?L.T(" · [Пробел/Ctrl] выше/ниже"):"")
     +"\n[F] "+(hidden?L.T("показаться"):L.T("скрыться"))+" · [Q] "+(flying?L.T("сесть"):L.T("полёт"))+" · [R] "+(shown==me?L.T("снять"):L.T("в эфир"))+" · "+RoleDesk.Hint(role);}
   else if(role=="host")line=L.T("Ведущий")+((int?)stage?["microphone"]==me?L.T(" · микрофон у вас · [F] вернуть"):L.T(" · [F] взять микрофон"))+" · "+RoleDesk.Hint(role);
   else return role=="jury"&&Karaoke.Supported?L.T("Жюри · после каждой песни поставьте оценку от 1 до 10"):"";
   float since=Time.unscaledTime-NativeCabaretClient.LastErrorAt;
   if(NativeCabaretClient.LastErrorAt>=KeyAt&&NativeCabaretClient.LastErrorAt-KeyAt<3&&since<4)line+="\n<color=#FF8C66>"+Clean(QuestConsole.Refusal(NativeCabaretClient.LastError))+"</color>";
   return line;}
  float nextHelp;string help="";
  void Update(){string role=NativeCabaretClient.Viewing&&Supported?(string)Mine?["role"]?["kind"]:"guest";
   if(role!="dj"&&Time.unscaledTime>=nextHelp){nextHelp=Time.unscaledTime+.2f;help=Pad.Once(Pad.Hint(Help(role),true));}else if(role=="dj")help=L.T("Диджей");
   if(!helpLabel&&(help.Length>0||role=="dj")){var go=new GameObject("Stage role controls",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=5;var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;var text=new GameObject("Controls",typeof(RectTransform),typeof(TextMeshProUGUI));text.layer=5;text.transform.SetParent(go.transform,false);helpLabel=text.GetComponent<TextMeshProUGUI>();var template=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t!=helpLabel&&t.font);if(template)helpLabel.font=template.font;helpLabel.fontSize=18;helpLabel.color=new Color(.9f,.83f,.65f);helpLabel.raycastTarget=false;var rect=helpLabel.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;rect.anchoredPosition=new Vector2(24,64);rect.sizeDelta=new Vector2(490,96);helpLabel.enableAutoSizing=true;helpLabel.fontSizeMin=11;helpLabel.fontSizeMax=18;helpLabel.alignment=TextAlignmentOptions.BottomLeft;helpLabel.textWrappingMode=TextWrappingModes.NoWrap;helpLabel.overflowMode=TextOverflowModes.Overflow;}
   // The DJ's help line and level are their HUD's (DjHud); the other roles keep the line here.
   bool dj=role=="dj";
   if(dj&&hud==null&&helpLabel)hud=new DjHud(helpLabel);
   hud?.Frame(dj);
   // (While the desk is open its own rows say all this, and its «Назад» sits where the line is.)
   if(helpLabel&&!dj){helpLabel.text=help;helpLabel.enabled=help.Length>0&&!QuestConsole.DeskOpen;}
  }
  DjHud hud;
  internal static float MeterShown{get;set;}
  // ---- the evening's scores on the stage screen, when the host asks for them
  GameObject board;TextMeshPro boardTitle,boardNote,boardLeft,boardRight;float boardNext;
  internal static string BoardText{get;private set;}="";
  void BuildBoard(){
   board=new GameObject("Cabaret score board");board.transform.SetParent(transform,false);board.transform.localPosition=new Vector3(0,2.48f,7.17f);
   var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);panel.name="Panel";Destroy(panel.GetComponent<Collider>());panel.transform.SetParent(board.transform,false);panel.transform.localScale=new Vector3(6.6f,3.71f,1);
   // Drawn with the solid things, before any text: as one more transparent sprite it is sorted by distance against the lines of text and paints over those further from the eye than its middle.
   var dark=new Material(Shader.Find("Sprites/Default")){color=new Color(.02f,.03f,.07f,1),renderQueue=2000};panel.GetComponent<Renderer>().sharedMaterial=dark;panel.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   var font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);
   TextMeshPro Line(string name,Vector3 at,Vector2 size,float points,Color colour,TextAlignmentOptions align){var go=new GameObject(name);go.transform.SetParent(board.transform,false);go.transform.localPosition=at;var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.rectTransform.sizeDelta=size;
    // Sized to its box, as the room boards are: a line too tall for its box would not be drawn at all.
    t.enableAutoSizing=true;t.fontSizeMin=.5f;t.fontSizeMax=points;t.color=colour;t.alignment=align;t.richText=true;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;return t;}
   boardTitle=Line("Title",new Vector3(0,1.42f,-.02f),new Vector2(6.2f,.62f),5.2f,new Color(1f,.82f,.35f),TextAlignmentOptions.Center);FestiveLettering.Restyle(boardTitle,Treatment.Marquee,FestiveLettering.Seed("score board"),false);
   boardNote=Line("Note",new Vector3(0,.98f,-.02f),new Vector2(6.2f,.36f),3.0f,new Color(.8f,.84f,.9f),TextAlignmentOptions.Center);
   boardLeft=Line("Left",new Vector3(-1.58f,-.5f,-.02f),new Vector2(2.9f,2.4f),3.0f,Color.white,TextAlignmentOptions.TopLeft);
   boardRight=Line("Right",new Vector3(1.58f,-.5f,-.02f),new Vector2(2.9f,2.4f),3.0f,Color.white,TextAlignmentOptions.TopLeft);
   board.SetActive(false);
  }
  bool Scores(bool broadcasting){
   var quest=NativeCabaretClient.Quest;bool wanted=NativeCabaretClient.Viewing&&!broadcasting&&quest!=null&&(bool?)quest["board"]==true;
   if(wanted&&!board)BuildBoard();if(!board)return false;if(board.activeSelf!=wanted)board.SetActive(wanted);
   if(!wanted||Time.unscaledTime<boardNext)return wanted;boardNext=Time.unscaledTime+.5f;
   var rows=((JArray)quest["scores"]).Where(e=>(bool?)e["here"]!=false||(int)e["points"]!=0).Take(16).ToArray();
   string Row(int i){var e=rows[i];string name=(string)e["name"];if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+(int)e["actor"];if(name.Length>17)name=name.Substring(0,16)+"…";
    // (The title has what the name leaves of its column: the points keep their place.)
    return "<color=#8FA3C8>"+(i+1)+".</color><pos=11%>"+name.Replace("<","‹")+Titles.Inline(Titles.Of((int)e["actor"],(string)e["name"]),(int)((17-name.Length)/.62f),58)+"<pos=84%><color=#FFD15A>"+(int)e["points"]+"</color>";}
   string title=L.T("ОЧКИ ВЕЧЕРА"),left=string.Join("\n",Enumerable.Range(0,Mathf.Min(8,rows.Length)).Select(Row)),right=string.Join("\n",Enumerable.Range(8,Mathf.Max(0,rows.Length-8)).Select(Row));
   var hunt=quest["hunt"] as JObject;int goal=(int?)NativeCabaretClient.QuestDefs?["goal"]??12;
   string note=hunt!=null&&(bool?)hunt["running"]==true?L.T("Поиск: ")+QuestRooms.HuntKind(hunt).name+L.T(" · найдено ")+((JArray)hunt["found"]).Count+L.T(" из ")+(int)hunt["count"]+" · "+((int?)hunt["remaining"]??0)/60+":"+(((int?)hunt["remaining"]??0)%60).ToString("00"):quest["solved"]!=null?((ulong?)quest["struck"]??0)!=0?L.T("Полночь пробила"):L.T("До полуночи: решено ")+(int)quest["solved"]+L.T(" комнат из ")+((int?)quest["goal"]??goal):L.T("Часы усадьбы: ")+((int?)quest["minutes"]??0)+L.T(" из ")+goal;
   if(rows.Length==0)left=L.T("<color=#8FA3C8>Пока никто не заработал очков</color>");
   // Room records (2.25): every other eight seconds the board shows the best solve of each room this evening.
   // The board turns its pages every eight seconds: the scores, the room records (2.25), «Меткий стрелок» (2.25 hits).
   // (Not while a hunt runs: then the board is the hunt's.)
   bool hunting=hunt!=null&&(bool?)hunt["running"]==true;
   var marks=QuestConsole.Marks();bool hasRecords=!hunting&&quest["records"] is JObject rec0&&rec0.Count>0,hasMarks=!hunting&&marks!=null&&marks.Count>0;
   int pages=1+(hasRecords?1:0)+(hasMarks?1:0),page=((int)(Time.unscaledTime/8f))%pages;
   if(hasMarks&&page==pages-1)
   {
    string Mark(int i){var (actor,hits)=marks[i];string name=NativeCabaretClient.NameFor(actor);if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+actor;if(name.Length>17)name=name.Substring(0,16)+"…";
     return (i+1)+". "+name.Replace("<","‹")+Titles.Inline(Titles.Of(actor),(int)((17-name.Length)/.62f),58)+"<pos=80%><color=#FFD15A>"+hits+"</color>";}
    title=L.T("МЕТКИЙ СТРЕЛОК");left=string.Join("\n",Enumerable.Range(0,Mathf.Min(8,marks.Count)).Select(Mark));right=string.Join("\n",Enumerable.Range(8,Mathf.Max(0,Mathf.Min(16,marks.Count)-8)).Select(Mark));
    note=L.T("попаданий снежками за вечер: ")+marks.Sum(m=>m.hits);
   }
   else if(hasRecords&&page==1&&quest["records"] is JObject records)
   {
    var defs=NativeCabaretClient.QuestDefs?["rooms"] as JArray;var all=quest["alltime"] as JObject;
    var recs=(defs??new JArray()).Where(d=>records[(string)d["id"]] is JObject).Select(d=>{var r=(JObject)records[(string)d["id"]];string team=(string)r["name"];if(string.IsNullOrWhiteSpace(team))team=L.T("Команда ")+(int)r["team"];if(team.Length>12)team=team.Substring(0,11)+"…";
     int sec=(int)r["seconds"];string lvl=(string)r["level"]=="hard"?L.T(" <color=#FF8A6A>сл</color>"):(string)r["level"]=="easy"?L.T(" <color=#8FA3C8>лг</color>"):"";bool ever=all!=null&&JToken.DeepEquals(all[(string)d["id"]],r);
     return (string)d["title"]+"<pos=46%>"+team.Replace("<","‹")+"<pos=82%><color=#FFD15A>"+sec/60+":"+(sec%60).ToString("00")+"</color>"+lvl+(ever?" <color=#FFD15A>*</color>":"");}).ToArray();
    title=L.T("РЕКОРДЫ КОМНАТ");left=string.Join("\n",recs.Take(8));right=string.Join("\n",recs.Skip(8).Take(8));
    note=L.T("сл — на сложном · лг — на лёгком · * — рекорд за всё время");
   }
   if(boardTitle.text!=title)boardTitle.text=title;if(boardNote.text!=note)boardNote.text=note;if(boardLeft.text!=left)boardLeft.text=left;if(boardRight.text!=right)boardRight.text=right;
   BoardText=title+" | "+note+" | "+left.Replace("\n"," / ")+" | "+right.Replace("\n"," / ");
   return true;
  }
  void OnDestroy(){props?.Dispose();entrance?.Dispose();curtains?.Dispose();if(picture){picture.Release();Destroy(picture);}if(screenMaterial)Destroy(screenMaterial);own=null;ownActor=0;poseActor=0;poseAt=-10;}
 }
}
