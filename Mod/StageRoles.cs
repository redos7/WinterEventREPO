using System.Collections.Generic;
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
  StageVeil veil;
  VenueModel hall;Camera broadcastCamera;RenderTexture picture;GameObject screen;Material screenMaterial;float nextFrame;
  internal static bool Supported=>NativeCabaretClient.World?["stage_roles"]!=null;
  internal static JObject Player(int actor)=>NativeCabaretClient.World?["players"]?.FirstOrDefault(p=>(int)p["actor"]==actor) as JObject;
  internal static JObject Mine=>ownActor==CabaretNetwork.Actor&&own!=null?own:Player(CabaretNetwork.Actor);
  internal static bool Flying=>Supported&&(bool?)Mine?["role"]?["flying"]==true;
  internal static void ObserveOwn(JObject p){if((bool?)p?["role"]?["at_desk"]==true&&(bool?)own?["role"]?["at_desk"]!=true&&PlayerController.instance)PlayerController.instance.OverrideTurnRotation(Quaternion.Euler(0,180,0),.12f);if(own!=null&&(bool?)own["role"]?["flying"]!=(bool?)p?["role"]?["flying"])NativeCabaretClient.ResetRolePrediction();own=p;ownActor=(int?)p?["actor"]??0;}
  internal static Vector3 V(JToken p)=>p is JArray a&&a.Count==3?new Vector3((float)a[0],(float)a[1],(float)a[2]):Vector3.zero;
  // When a role key was last pressed: a refusal soon after it is said on the help line (the desk may be closed).
  static float KeyAt=-100;
  internal static void Keys(bool accepting){if(!Supported||!accepting||EveningDevice.Open||Time.unscaledTime<nextKey)return;string role=(string)Mine?["role"]?["kind"]??"guest";string action=null;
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
  internal void Bind(VenueModel venue){if(hall!=null)return;hall=venue;HallStaging.Each("stage roles",()=>entrance=new StageEntranceLight(transform,hall.Mic),()=>curtains=new StageCurtains(transform),()=>props=new StageProps(transform),()=>props.Rest(),()=>StageCard.Cloth(),BindScreen,()=>gameObject.AddComponent<ScreenVideo>().Bind(transform),()=>gameObject.AddComponent<HallFireworks>());}
  void BindScreen(){
   screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Cabaret projection screen";Destroy(screen.GetComponent<Collider>());screen.transform.SetParent(transform,false);screen.transform.localPosition=new Vector3(0,StageScreen.Middle,7.18f);screen.transform.localScale=new Vector3(StageScreen.Wide,StageScreen.High,1);
   // (Mip levels: from the tables the screen is a few hundred pixels wide, and thin lines and small letters in it crawled.)
   picture=StageScreen.Sheet("Operator broadcast",16,1,true);picture.Create();
   screenMaterial=new Material(Shader.Find("Unlit/Texture")??Shader.Find("Sprites/Default"));screenMaterial.mainTexture=picture;screen.GetComponent<Renderer>().sharedMaterial=screenMaterial;screen.SetActive(false);
   var go=new GameObject("Operator projector camera");go.transform.SetParent(transform,false);go.AddComponent<StageBroadcastCamera>();broadcastCamera=go.AddComponent<Camera>();broadcastCamera.enabled=false;
   veil=new StageVeil(transform);
  }
  void LateUpdate(){if(hall==null||!screen)return;props.Frame();HallAcoustics.Tick();int actor=(int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0;var p=Player(actor);bool showing=NativeCabaretClient.Viewing&&actor>0&&p!=null;
   // The host's video (ScreenVideo, 2.19) has the screen while it is on: its picture, or its loading card in front.
   bool video=ScreenVideo.OnScreen&&!showing;
   bool scoring=Scores(showing||video);
   if(Time.unscaledTime>=nextPerformerCheck){atMicrophone=hall.StageLight.enabled&&PerformerAtMicrophone();nextPerformerCheck=Time.unscaledTime+.12f;}
   // While the singer's song is voted on the screen says so (it showed the window for the 20 s).
   bool voting=!showing&&!scoring&&!video&&NativeCabaretClient.Viewing&&Karaoke.Supported&&Karaoke.Phase=="voting"&&!Places.FilmWay;
   bool open=Showing=showing||scoring||video||voting||atMicrophone;open|=Places.FilmWay;
   curtains.Tick(open);entrance.Tick(open,curtains.Aperture,Time.unscaledDeltaTime);
   // One thing after another, each out of the dark (StageVeil): what was up stays till it is dark, a film by its last frame.
   string want=showing?"cast":video?(ScreenVideo.Picture?"video ":"card ")+ScreenVideo.Item:scoring?"board":voting?"vote "+Karaoke.RunN:"";
   veil.Tick(want,curtains.Aperture,Time.unscaledDeltaTime,open);
   bool cast=StageVeil.Now=="cast",film=StageVeil.Has("video"),runs=film&&ScreenVideo.Picture&&StageVeil.Now=="video "+ScreenVideo.Item;
   if(screen.activeSelf!=(cast||film))screen.SetActive(cast||film);
   // (While it goes dark a film that is still there runs on; one that is over stands at its last frame.)
   var wanted=film?runs?ScreenVideo.Picture:ScreenVideo.Last:picture;if(wanted&&screenMaterial.mainTexture!=wanted)screenMaterial.mainTexture=wanted;
   if(StageScreen.Levels&&runs&&wanted is RenderTexture levels&&levels.useMipMap&&!levels.autoGenerateMips)levels.GenerateMips();
   if(board){bool scores=StageVeil.Now=="board";if(board.activeSelf!=scores)board.SetActive(scores);if(scores)for(int i=0;i<boardLines.Length;i++)StageVeil.Dim(boardLines[i],boardFull[i]);}
   Ballot();
   if(showing&&actor!=CabaretNetwork.Actor)OwnBody.Want();
   if(!showing||!Camera.main){eyeOf=0;return;}
   bool live=Pose(actor,out float livePitch,out float liveFov);
   Eye(actor,p,live?livePitch:(float?)p["pitch"]??0,live?liveFov:(float?)p["fov"]>0?(float)p["fov"]:75);
   // (Counted on from the time the last one was due, not from when it was drawn: a game at 30 frames a second showed 15 pictures.)
   if(Time.unscaledTime<nextFrame)return;nextFrame+=CastEvery;if(nextFrame<Time.unscaledTime)nextFrame=Time.unscaledTime+CastEvery;
   broadcastCamera.CopyFrom(Camera.main);broadcastCamera.enabled=false;broadcastCamera.targetTexture=picture;broadcastCamera.aspect=16f/9;broadcastCamera.fieldOfView=eyeFov;broadcastCamera.cullingMask&=~(1<<5);broadcastCamera.depth=-20;
   Vector3 position=eyeAt;Quaternion rotation=eyeTurn;
   if(actor==CabaretNetwork.Actor){position=Camera.main.transform.position;rotation=Camera.main.transform.rotation;}
   broadcastCamera.transform.SetPositionAndRotation(position,rotation);
   // Do not recurse into the projector image in its own camera.
   // A quest room has no sky: the moon is put out for the picture taken there.
   bool roofed=actor!=CabaretNetwork.Actor&&p["wing"]!=null&&p["wing"].Type==JTokenType.Integer;
   var renderer=screen.GetComponent<Renderer>();renderer.enabled=false;if(roofed)MoonLight.Indoors(true);try{if(actor!=CabaretNetwork.Actor)OwnBody.Render(broadcastCamera,NativeCabaretClient.Guests is {} seen&&seen.TryGetValue(actor,out var filming)?filming:null);else broadcastCamera.Render();}finally{renderer.enabled=true;if(roofed)MoonLight.Indoors(false);}
  }
  // The operator's eye as this client shows it. His place comes in steps, message by message, and the picture jerked with them; his body
  // is eased for everybody (NativeGuestView), but stands still while he is hidden, and that is how he films. So the eye is eased here
  // every frame, led by his speed so that it does not trail behind; put down at once when he is somewhere else.
  internal static float CastEvery=1f/20;const float EyeRate=12;int eyeOf;Vector3 eyeAt;Quaternion eyeTurn;float eyeFov=75;
  void Eye(int actor,JObject p,float pitch,float fov){
   var at=V(p["position"])+Vector3.up*.65f;var turn=Quaternion.Euler(pitch,(float?)p["yaw"]??0,0);
   if(actor!=eyeOf||(eyeAt-at).sqrMagnitude>9){eyeOf=actor;eyeAt=at;eyeTurn=turn;eyeFov=fov;return;}
   float k=1-Mathf.Exp(-EyeRate*Mathf.Min(Time.unscaledDeltaTime,.1f));
   eyeAt=Vector3.Lerp(eyeAt,at+V(p["velocity"])/EyeRate,k);eyeTurn=Quaternion.Slerp(eyeTurn,turn,k);eyeFov=Mathf.Lerp(eyeFov,fov,k);
  }
  StageCard ballot;float ballotNext;
  void Ballot(){
   bool on=StageVeil.Has("vote");if(!on&&ballot==null)return;ballot??=new StageCard(transform,"Karaoke vote card");ballot.Show(on);if(!on)return;
   if(Karaoke.Phase=="voting"&&(Time.unscaledTime>=ballotNext||StageVeil.Open<=0)){ballotNext=Time.unscaledTime+.2f;int left=Karaoke.VoteSeconds();
    ballot.Say(L.T("Голосуем"),Karaoke.Title(Karaoke.RunSong),(string)Karaoke.Run?["name"]??"",left/20f,L.F("Осталось {0} с",left),false);}
   ballot.Tick(true);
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
   else if(role=="bartender")return BarWorld.Supported?L.T("Бармен · за стойкой: карта коктейлей"):"";
   else return role=="jury"&&Karaoke.Supported?L.T("Жюри · после каждой песни поставьте оценку от 1 до 10"):"";
   float since=Time.unscaledTime-NativeCabaretClient.LastErrorAt;
   if(NativeCabaretClient.LastErrorAt>=KeyAt&&NativeCabaretClient.LastErrorAt-KeyAt<3&&since<4)line+="\n<color=#FF8C66>"+Clean(QuestConsole.Refusal(NativeCabaretClient.LastError))+"</color>";
   return line;}
  float nextHelp;string help="";
  void Update(){string role=NativeCabaretClient.Viewing&&Supported?(string)Mine?["role"]?["kind"]:"guest";
   if(role!="dj"&&Time.unscaledTime>=nextHelp){nextHelp=Time.unscaledTime+.2f;help=Pad.Once(Pad.Hint(Help(role),true));}else if(role=="dj")help=L.T("Диджей");
   bool mixes=NativeCabaretClient.Viewing&&BarHud.Wanted(role);
   if(!helpLabel&&(help.Length>0||role=="dj"||mixes)){var go=new GameObject("Stage role controls",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=5;var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;var text=new GameObject("Controls",typeof(RectTransform),typeof(TextMeshProUGUI));text.layer=5;text.transform.SetParent(go.transform,false);helpLabel=text.GetComponent<TextMeshProUGUI>();var prompt=ItemInfoUI.instance?ItemInfoUI.instance.GetComponent<TextMeshProUGUI>():null;var template=prompt&&prompt.font?prompt:Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t!=helpLabel&&t.font);if(template)helpLabel.font=DjHud.Alphabet(template.font);helpLabel.fontSize=18;helpLabel.color=new Color(.9f,.83f,.65f);helpLabel.raycastTarget=false;var rect=helpLabel.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;rect.anchoredPosition=new Vector2(24,64);rect.sizeDelta=new Vector2(490,96);helpLabel.enableAutoSizing=true;helpLabel.fontSizeMin=11;helpLabel.fontSizeMax=18;helpLabel.alignment=TextAlignmentOptions.BottomLeft;helpLabel.textWrappingMode=TextWrappingModes.NoWrap;helpLabel.overflowMode=TextOverflowModes.Overflow;}
   // The DJ's help line and level are their HUD's (DjHud); the other roles keep the line here.
   bool dj=role=="dj";
   if(dj&&hud==null&&helpLabel)hud=new DjHud(helpLabel);
   // (The DJ may read the bar's page as well: its panel stands where theirs does.)
   hud?.Frame(dj&&!BarHud.Stands);
   // The bartender's panel; whoever mixes for himself has it too.
   if(mixes&&barHud==null&&helpLabel)barHud=new BarHud(helpLabel);
   barHud?.Frame();
   if(dj&&BarHud.Stands&&helpLabel)helpLabel.enabled=false;
   // (While the desk is open its own rows say all this, and its «Назад» sits where the line is; the desks for the bauble and the card have theirs there too.)
   if(helpLabel&&!dj){helpLabel.text=help;helpLabel.enabled=help.Length>0&&!BarHud.Stands&&!QuestConsole.DeskOpen&&!BaubleDesk.Shown&&!PostcardDesk.Shown;}
  }
  DjHud hud;BarHud barHud;
  internal static float MeterShown{get;set;}
  // ---- the evening's scores on the stage screen, when the host asks for them
  // Eight rows in letters one can read from the last table (0.38 m: 9 of the 423 lines the game draws); who else has points is
  // counted below. One's own row is always among them: each game writes the board itself.
  const int Rows=8;const float RowCapital=.38f,Column=2.64f,RowTop=.87f,RowPitch=.47f;int laid=-1;float column=Column;
  TextMeshPro[] boardLines;float[] boardFull;readonly List<UnityEngine.Object> boardMade=new List<UnityEngine.Object>();GameObject board;TextMeshPro boardTitle,boardNote;readonly TextMeshPro[,] cells=new TextMeshPro[Rows,3];float boardNext;
  internal static string BoardText{get;private set;}="";
  void BuildBoard(){
   board=new GameObject("Cabaret score board");board.transform.SetParent(transform,false);board.transform.localPosition=new Vector3(0,StageScreen.Middle,7.165f);
   boardMade.Add(StageCard.Panel(board.transform));StageCard.Bulbs(board.transform,boardMade);
   var font=StageScreen.Face;
   TextMeshPro Line(string name,Vector3 at,float wide,float capital,Color colour,TextAlignmentOptions align){var go=new GameObject(name);go.transform.SetParent(board.transform,false);go.transform.localPosition=at+Vector3.back*.02f;var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.rectTransform.sizeDelta=new Vector2(wide,.6f);
    t.enableAutoSizing=false;t.fontSize=capital/StageScreen.Capital(t.font);t.color=colour;t.alignment=align;t.richText=true;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;t.text="";return t;}
   boardTitle=Line("Title",new Vector3(0,1.33f,0),5.4f,.32f,new Color(1f,.82f,.35f),TextAlignmentOptions.Center);boardTitle.rectTransform.sizeDelta=new Vector2(5.4f,.56f);boardTitle.enableAutoSizing=true;boardTitle.fontSizeMin=.5f;boardTitle.fontSizeMax=5.2f;FestiveLettering.Restyle(boardTitle,Treatment.Marquee,FestiveLettering.Seed("score board"),false);
   boardNote=Line("Note",Vector3.zero,4.4f,NoteCapital,new Color(.8f,.84f,.9f),TextAlignmentOptions.Center);
   for(int i=0;i<Rows;i++){
    cells[i,0]=Line("Place "+i,Vector3.zero,.34f,RowCapital,new Color(.56f,.64f,.78f),TextAlignmentOptions.BaselineRight);
    cells[i,1]=Line("Name "+i,Vector3.zero,2,RowCapital,Color.white,TextAlignmentOptions.BaselineLeft);cells[i,1].rectTransform.pivot=new Vector2(0,.5f);
    cells[i,2]=Line("Points "+i,Vector3.zero,1,RowCapital,new Color(1f,.82f,.35f),TextAlignmentOptions.BaselineRight);}
   laid=-1;Lay(0);
   boardLines=board.GetComponentsInChildren<TextMeshPro>(true);boardFull=boardLines.Select(t=>t.alpha).ToArray();board.SetActive(false);
  }
  const float NoteCapital=.20f;
  /// How the rows stand. 0: two columns of four; 1: one in the middle, for up to five, with room for whole names; 2: the room
  /// records, a room on the left, its team on the right. The DJ's desk hides the left third of the screen up to 1.45 m from
  /// the tables in the middle: the fourth row stands above it, the fifth and the small line beside it.
  /// (On their baselines: the Russian letters come from another face than the Latin ones and the digits, and centred they hung lower.)
  void Lay(int kind){
   if(laid==kind)return;laid=kind;column=kind==1?3.7f:Column;
   for(int i=0;i<Rows;i++){bool right=kind!=1&&i>=Rows/2;float left=kind==1?-1.85f:right?.16f:-StageScreen.Free,y=RowTop-RowCapital/2-(kind==1?i*.45f:i%(Rows/2)*RowPitch);
    cells[i,0].transform.localPosition=new Vector3(left+.17f,y,-.02f);cells[i,1].transform.localPosition=new Vector3(kind!=2?left+.44f:right?TeamAt:-2.68f,y,-.02f);cells[i,2].transform.localPosition=new Vector3(left+column-.5f,y,-.02f);}
   boardNote.transform.localPosition=kind==1?new Vector3(0,-1.36f,-.02f):new Vector3(.62f,-1.2f,-.02f);
  }
  const float TeamAt=-.1f;
  readonly Dictionary<string,float> lengths=new Dictionary<string,float>();
  readonly Dictionary<(string,int),string> cut=new Dictionary<(string,int),string>();
  /// As much of a name as fits, in letters of the full height: a long one stands closer first (Narrow), then it is cut.
  const float Narrow=.82f;
  void Fit(int slot,string name,float room,Color colour,string worn=""){
   var t=cells[slot,1];string shown=name.Length==0?"":Cut(name,room/Narrow);float w=Length(shown),k=w>room?Mathf.Max(Narrow,room/w):1;
   var scale=new Vector3(k,1,1);if(t.transform.localScale!=scale)t.transform.localScale=scale;Put(t,k<1?shown:shown+worn,colour);}
  string Cut(string name,float wide){
   name=(name??"").Trim();var key=(name,(int)(wide*100));if(cut.TryGetValue(key,out var have))return have;if(cut.Count>200)cut.Clear();
   float Width(string s)=>cells[0,1].GetPreferredValues(s,float.PositiveInfinity,float.PositiveInfinity).x;string safe=Clean(name),fit=safe;
   for(int n=safe.Length-1;n>0&&Width(fit)>wide;n--)fit=safe.Substring(0,n).TrimEnd()+"…";
   return cut[key]=fit;
  }
  // (Kept: measured anew for every row twice a second it was a hitch.)
  float Length(string s){if(s.Length==0)return 0;if(lengths.TryGetValue(s,out float w))return w;if(lengths.Count>300)lengths.Clear();return lengths[s]=cells[0,1].GetPreferredValues(s,float.PositiveInfinity,float.PositiveInfinity).x;}
  static void Put(TMP_Text t,string text,Color? colour=null){if(t.text!=text)t.text=text;if(colour is Color c){c.a=t.alpha;if(t.color!=c)t.color=c;}}
  /// One row: its place, a name (with the title worn, where there is room for it), the points.
  void Row(int slot,string place,string name,Titles.Title title,string points,bool own=false){
   float room=column-.44f-.12f-Length(points);Put(cells[slot,0],place);Put(cells[slot,2],points);
   Fit(slot,name,room,own?new Color(1f,.90f,.55f):Color.white,title==null?"":Titles.Inline(title,(int)((room-Length(Clean(name)))/(RowCapital*.27f)),58));
  }
  bool Scores(bool broadcasting){
   var quest=NativeCabaretClient.Quest;bool wanted=NativeCabaretClient.Viewing&&!broadcasting&&quest!=null&&(bool?)quest["board"]==true;
   if(wanted&&!board)BuildBoard();if(!board)return false;
   if(!wanted||Time.unscaledTime<boardNext)return wanted;boardNext=Time.unscaledTime+.5f;
   var rows=((JArray)quest["scores"]).Where(e=>(bool?)e["here"]!=false||(int)e["points"]!=0).ToArray();
   string title=L.T("ОЧКИ ВЕЧЕРА"),more="";
   var hunt=quest["hunt"] as JObject;int goal=(int?)NativeCabaretClient.QuestDefs?["goal"]??12;
   string note=hunt!=null&&(bool?)hunt["running"]==true?L.T("Поиск: ")+QuestRooms.HuntKind(hunt).name+L.T(" · найдено ")+((JArray)hunt["found"]).Count+L.T(" из ")+(int)hunt["count"]+" · "+((int?)hunt["remaining"]??0)/60+":"+(((int?)hunt["remaining"]??0)%60).ToString("00"):quest["solved"]!=null?((ulong?)quest["struck"]??0)!=0?L.T("Полночь пробила"):L.T("До полуночи: решено ")+(int)quest["solved"]+L.T(" комнат из ")+((int?)quest["goal"]??goal):L.T("Часы усадьбы: ")+((int?)quest["minutes"]??0)+L.T(" из ")+goal;
   // The board turns its pages every eight seconds: the scores, the room records (2.25, four a page), «Меткий стрелок» (2.25 hits).
   // (Not while a hunt runs: then the board is the hunt's.)
   bool hunting=hunt!=null&&(bool?)hunt["running"]==true;
   var marks=QuestConsole.Marks();var records=hunting?null:quest["records"] as JObject;bool hasMarks=!hunting&&marks!=null&&marks.Count>0;
   var solved=records==null?new JToken[0]:(NativeCabaretClient.QuestDefs?["rooms"] as JArray??new JArray()).Where(d=>records[(string)d["id"]] is JObject).ToArray();
   int recordPages=(solved.Length+3)/4,pages=1+recordPages+(hasMarks?1:0),page=((int)(Time.unscaledTime/8f))%pages;
   // The first eight; one's own row in the last place when it stands lower.
   void List(int count,Func<int,int> actorOf,Func<int,string> nameOf,Func<int,string> pointsOf){
    Lay(count<=5?1:0);
    int mine=-1;for(int i=0;i<count;i++)if(actorOf(i)==CabaretNetwork.Actor){mine=i;break;}
    for(int s=0;s<Rows;s++){int i=s==Rows-1&&mine>=Rows?mine:s;if(i>=count){Row(s,"","",null,"");continue;}
     int who=actorOf(i);string name=nameOf(i);if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+who;Row(s,(i+1).ToString(),name,Titles.Of(who,name),pointsOf(i),i==mine);}
    if(count>Rows)more=L.F("и ещё {0}",count-Rows);
   }
   if(hasMarks&&page==pages-1)
   {
    title=L.T("МЕТКИЙ СТРЕЛОК");note=L.T("попаданий снежками за вечер: ")+marks.Sum(m=>m.hits);
    List(marks.Count,i=>marks[i].actor,i=>NativeCabaretClient.NameFor(marks[i].actor),i=>marks[i].hits.ToString());
   }
   else if(page>0&&page<=recordPages)
   {
    title=L.T("РЕКОРДЫ КОМНАТ");note=L.T("сл — на сложном · лг — на лёгком · * — рекорд за всё время");var all=quest["alltime"] as JObject;
    Lay(2);
    for(int s=0;s<Rows/2;s++)
    {
     int i=(page-1)*4+s;if(i>=solved.Length){Row(s,"","",null,"");Row(s+4,"","",null,"");continue;}
     var d=solved[i];var r=(JObject)records[(string)d["id"]];string team=(string)r["name"];if(string.IsNullOrWhiteSpace(team))team=L.T("Команда ")+(int)r["team"];int sec=(int)r["seconds"];
     string lvl=(string)r["level"]=="hard"?L.T(" <color=#FF8A6A>сл</color>"):(string)r["level"]=="easy"?L.T(" <color=#8FA3C8>лг</color>"):"";bool ever=all!=null&&JToken.DeepEquals(all[(string)d["id"]],r);
     Put(cells[s,0],"");Fit(s,(string)d["title"]??"",2.68f+TeamAt-.15f,Color.white);Put(cells[s,2],"");
     string time=sec/60+":"+(sec%60).ToString("00")+(lvl.Length>0||ever?"<size=55%>"+lvl+(ever?" *":"")+"</size>":"");
     Put(cells[s+4,0],"");Fit(s+4,team,StageScreen.Free-TeamAt-.12f-Length(time),new Color(.8f,.84f,.9f));Put(cells[s+4,2],time);
    }
   }
   else if(rows.Length==0){Lay(1);for(int s=0;s<Rows;s++)Row(s,"","",null,"");note=L.T("Пока никто не заработал очков");}
   else List(rows.Length,i=>(int)rows[i]["actor"],i=>(string)rows[i]["name"],i=>((int)rows[i]["points"]).ToString());
   Put(boardTitle,title);string small=more.Length>0?more+" · "+note:note;
   if(boardNote.text!=small){float most=NoteCapital/StageScreen.Capital(boardNote.font),wide=laid==1?3.6f:4.15f;boardNote.fontSize=most;float w=boardNote.GetPreferredValues(small,float.PositiveInfinity,float.PositiveInfinity).x;if(w>wide)boardNote.fontSize=most*wide/w;boardNote.text=small;}
   BoardText=title+" | "+note+" | "+string.Join(" / ",Enumerable.Range(0,Rows).Select(s=>(cells[s,0].text+" "+cells[s,1].text+" "+cells[s,2].text).Trim()))+(more.Length>0?" | "+more:"");
   return true;
  }
  void OnDestroy(){veil?.Dispose();ballot?.Dispose();foreach(var o in boardMade)if(o)Destroy(o);props?.Dispose();entrance?.Dispose();curtains?.Dispose();if(picture){picture.Release();Destroy(picture);}if(screenMaterial)Destroy(screenMaterial);own=null;ownActor=0;poseActor=0;poseAt=-10;}
 }
}
