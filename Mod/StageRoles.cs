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
  StageCurtains curtains;StageProps props;
  VenueModel hall;Camera broadcastCamera;RenderTexture picture;GameObject screen;Material screenMaterial;float nextFrame;
  internal static bool Supported=>NativeCabaretClient.World?["stage_roles"]!=null;
  internal static JObject Player(int actor)=>NativeCabaretClient.World?["players"]?.FirstOrDefault(p=>(int)p["actor"]==actor) as JObject;
  internal static JObject Mine=>ownActor==CabaretNetwork.Actor&&own!=null?own:Player(CabaretNetwork.Actor);
  internal static bool Flying=>Supported&&(bool?)Mine?["role"]?["flying"]==true;
  internal static void ObserveOwn(JObject p){if((bool?)p?["role"]?["at_desk"]==true&&(bool?)own?["role"]?["at_desk"]!=true&&PlayerController.instance)PlayerController.instance.OverrideTurnRotation(Quaternion.Euler(0,180,0),.12f);if(own!=null&&(bool?)own["role"]?["flying"]!=(bool?)p?["role"]?["flying"])NativeCabaretClient.ResetRolePrediction();own=p;ownActor=(int?)p?["actor"]??0;}
  internal static Vector3 V(JToken p)=>p is JArray a&&a.Count==3?new Vector3((float)a[0],(float)a[1],(float)a[2]):Vector3.zero;
  internal static void Keys(bool accepting){if(!Supported||!accepting||Time.unscaledTime<nextKey)return;string role=(string)Mine?["role"]?["kind"]??"guest";string action=null;
   if(role!="guest"&&Input.GetKeyDown(KeyCode.F))action="role_primary";
   if(role=="operator"&&Input.GetKeyDown(KeyCode.Q))action="role_flight";
   if(role=="operator"&&Input.GetKeyDown(KeyCode.R))action="role_broadcast";
   if(action!=null){nextKey=Time.unscaledTime+.25f;NativeCabaretClient.RoleAction(action);}
  }
  /// Somebody in the quest room that the operator is showing on the stage screen: the hall hears that room
  /// through its speakers (the server sends the hall that room's voices only while it is shown).
  internal static bool OnAir(int actor){var stage=NativeCabaretClient.World?["stage_roles"];int shown=(int?)stage?["broadcast"]??0;if(shown<=0||actor<=0)return false;
   var camera=Player(shown);var p=Player(actor);if(camera==null||p==null)return false;var there=camera["wing"];var here=p["wing"];
   return there!=null&&here!=null&&there.Type==JTokenType.Integer&&here.Type==JTokenType.Integer&&(int)there==(int)here;}
  internal static bool Amplified(int actor){var p=Player(actor);if(p==null)return false;string role=(string)p["role"]?["kind"];Vector3 pos=V(p["position"]);var stage=NativeCabaretClient.World?["stage_roles"];
   if(role=="dj")return Vector3.Distance(pos,V(stage?["dj_position"]))<1.5f;
   if(role!="host")return false;if((int?)stage?["microphone"]==actor)return true;
   if((int?)stage?["microphone"]>0)return false;return Vector3.Distance(pos,CabaretPlugin.Origin+new Vector3(0,1.98f,4.95f))<1.4f;
  }
  internal void Bind(VenueModel venue){hall=venue;curtains=new StageCurtains(transform);props=new StageProps(transform);
   screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Cabaret projection screen";Destroy(screen.GetComponent<Collider>());screen.transform.SetParent(transform,false);screen.transform.localPosition=new Vector3(0,2.48f,7.18f);screen.transform.localScale=new Vector3(6.6f,3.71f,1);
   picture=new RenderTexture(1280,720,16,RenderTextureFormat.ARGB32){name="Operator broadcast",antiAliasing=1};picture.Create();
   screenMaterial=new Material(Shader.Find("Unlit/Texture")??Shader.Find("Sprites/Default"));screenMaterial.mainTexture=picture;screen.GetComponent<Renderer>().sharedMaterial=screenMaterial;screen.SetActive(false);
   var go=new GameObject("Operator projector camera");go.transform.SetParent(transform,false);go.AddComponent<StageBroadcastCamera>();broadcastCamera=go.AddComponent<Camera>();broadcastCamera.enabled=false;
  }
  void LateUpdate(){if(hall==null||!screen)return;props.Frame();HallAcoustics.Tick();int actor=(int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0;var p=Player(actor);bool showing=NativeCabaretClient.Viewing&&actor>0&&p!=null;
   bool scoring=Scores(showing);
   curtains.Tick(showing||scoring);screen.SetActive(showing);if(!showing||!Camera.main||Time.unscaledTime<nextFrame)return;nextFrame=Time.unscaledTime+1f/20;
   broadcastCamera.CopyFrom(Camera.main);broadcastCamera.enabled=false;broadcastCamera.targetTexture=picture;broadcastCamera.aspect=16f/9;bool live=Pose(actor,out float livePitch,out float liveFov);broadcastCamera.fieldOfView=live?liveFov:(float?)p["fov"]>0?(float)p["fov"]:75;broadcastCamera.cullingMask&=~(1<<5);broadcastCamera.depth=-20;
   Vector3 position=V(p["position"])+Vector3.up*.65f;Quaternion rotation=Quaternion.Euler(live?livePitch:(float?)p["pitch"]??0,(float?)p["yaw"]??0,0);
   if(actor==CabaretNetwork.Actor){position=Camera.main.transform.position;rotation=Camera.main.transform.rotation;}
   broadcastCamera.transform.SetPositionAndRotation(position,rotation);
   // Do not recurse into the projector image in its own camera.
   // A quest room has no sky: the moon is put out for the picture taken there.
   bool roofed=actor!=CabaretNetwork.Actor&&p["wing"]!=null&&p["wing"].Type==JTokenType.Integer;
   var renderer=screen.GetComponent<Renderer>();renderer.enabled=false;if(roofed)MoonLight.Indoors(true);try{broadcastCamera.Render();}finally{renderer.enabled=true;if(roofed)MoonLight.Indoors(false);}
  }
  void Update(){string role=NativeCabaretClient.Viewing&&Supported?(string)Mine?["role"]?["kind"]:"guest";string help=role=="operator"?"Оператор · F: невидимость · Q: полёт · R: трансляция на экран · Пробел/Ctrl: выше/ниже · Esc → Оператор":role=="dj"?(Amplified(CabaretNetwork.Actor)?"Диджей за пультом · [E] пульт · [Пробел] пуск/пауза · [N] следующий · [M] микрофон · [Стрелки] кроссфейдер / музыка · [F] отойти":"Диджей · [E] у пульта: пульт · [F] за пульт"):role=="host"?"Ведущий · F: взять / вернуть микрофон · Esc → Квест":"";
   if(!helpLabel&&help.Length>0){var go=new GameObject("Stage role controls",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=5;var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);var text=new GameObject("Controls",typeof(RectTransform),typeof(TextMeshProUGUI));text.layer=5;text.transform.SetParent(go.transform,false);helpLabel=text.GetComponent<TextMeshProUGUI>();var template=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t!=helpLabel&&t.font);if(template)helpLabel.font=template.font;helpLabel.fontSize=18;helpLabel.color=new Color(.9f,.83f,.65f);helpLabel.raycastTarget=false;var rect=helpLabel.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;rect.anchoredPosition=new Vector2(24,64);rect.sizeDelta=new Vector2(1000,32);}
   if(helpLabel){helpLabel.text=help;helpLabel.enabled=help.Length>0&&!DjDesk.Shown;}
   // At the desk the DJ sees what the hall is getting from the microphone.
   bool desk=role=="dj"&&Amplified(CabaretNetwork.Actor);
   if(desk&&!meter&&helpLabel)BuildMeter(helpLabel.transform.parent,helpLabel.font);
   // The desk's page has its own meter; over the game the DJ keeps this one.
   bool showMeter=desk&&!DjDesk.Shown;
   if(meter){if(meter.activeSelf!=showMeter)meter.SetActive(showMeter);if(showMeter)DriveMeter();}
  }
  GameObject meter;RectTransform meterFill,meterPeak;Image meterColour;TextMeshProUGUI meterValue;float meterShown,meterHeld,meterHeldAt;
  internal static float MeterShown{get;private set;}
  const float MeterWidth=300;
  void BuildMeter(Transform canvas,TMP_FontAsset font){
   RectTransform Box(string name,Transform parent,Vector2 at,Vector2 size,Color colour){var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.layer=5;go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=at;r.sizeDelta=size;var image=go.GetComponent<Image>();image.color=colour;image.raycastTarget=false;return r;}
   TextMeshProUGUI Label(string name,Transform parent,Vector2 at,Vector2 size,float points,TextAlignmentOptions align){var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent,false);var t=go.GetComponent<TextMeshProUGUI>();if(font)t.font=font;t.fontSize=points;t.color=new Color(.9f,.83f,.65f);t.raycastTarget=false;t.alignment=align;t.textWrappingMode=TextWrappingModes.NoWrap;var r=t.rectTransform;r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=at;r.sizeDelta=size;return t;}
   var panel=Box("DJ level",canvas,new Vector2(24,100),new Vector2(MeterWidth+24,52),new Color(0,0,0,.55f));meter=panel.gameObject;
   Label("Title",panel,new Vector2(12,28),new Vector2(200,20),15,TextAlignmentOptions.MidlineLeft).text="ГРОМКОСТЬ В ЗАЛ";
   meterValue=Label("Value",panel,new Vector2(MeterWidth-168,28),new Vector2(180,20),15,TextAlignmentOptions.MidlineRight);
   Box("Track",panel,new Vector2(12,10),new Vector2(MeterWidth,12),new Color(.16f,.16f,.18f,1));
   // Where it starts to be too much.
   Box("Loud",panel,new Vector2(12+MeterWidth*.85f,10),new Vector2(MeterWidth*.15f,12),new Color(.35f,.1f,.08f,1));
   meterFill=Box("Fill",panel,new Vector2(12,10),new Vector2(0,12),Color.green);meterColour=meterFill.GetComponent<Image>();
   meterPeak=Box("Peak",panel,new Vector2(12,8),new Vector2(3,16),new Color(1f,.95f,.8f,1));
  }
  void DriveMeter(){
   // At the desk what goes out is the desk's mix (DjMixer): its level after the limiter, as the voice sends it.
   var voice=NativeCabaretVoice.Current;bool live=voice&&voice.Live;var mix=DjMixer.Live;bool desk=mix!=null&&voice&&voice.PlayingMusic||mix!=null&&mix.Busy;
   float level=live?(desk?mix.OutPeak:NativeVoicePresentation.LocalLevel):0;
   // The meter reads in decibels below full scale: -54 dB is the left end, 0 dB the right.
   float db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
   meterShown=Mathf.Max(now,meterShown-Time.unscaledDeltaTime*.8f);if(meterShown>=meterHeld||Time.unscaledTime-meterHeldAt>1.2f){meterHeld=meterShown;meterHeldAt=Time.unscaledTime;}
   MeterShown=meterShown;
   meterFill.sizeDelta=new Vector2(MeterWidth*meterShown,12);meterPeak.anchoredPosition=new Vector2(12+MeterWidth*meterHeld-1.5f,8);
   meterColour.color=meterShown>.85f?new Color(1f,.28f,.2f):meterShown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f);
   string say=!voice?"НЕТ ГОЛОСОВОЙ СВЯЗИ":!voice.HasMicrophone&&!desk?"НЕТ МИКРОФОНА":!live?(desk?"ТИШИНА":"МИКРОФОН ВЫКЛЮЧЕН"):db<-70?"тишина":Mathf.RoundToInt(db)+" дБ"+(mix!=null&&Time.unscaledTime-mix.ClippedAt<1.5f?" · ПИК":"");
   if(meterValue.text!=say)meterValue.text=say;meterValue.color=live?new Color(.9f,.83f,.65f):new Color(1f,.5f,.4f);
  }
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
   boardTitle=Line("Title",new Vector3(0,1.42f,-.02f),new Vector2(6.2f,.62f),5.2f,new Color(1f,.82f,.35f),TextAlignmentOptions.Center);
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
   string Row(int i){var e=rows[i];string name=(string)e["name"];if(string.IsNullOrWhiteSpace(name))name="Игрок "+(int)e["actor"];if(name.Length>17)name=name.Substring(0,16)+"…";
    return "<color=#8FA3C8>"+(i+1)+".</color><pos=11%>"+name.Replace("<","‹")+"<pos=84%><color=#FFD15A>"+(int)e["points"]+"</color>";}
   string title="ОЧКИ ВЕЧЕРА",left=string.Join("\n",Enumerable.Range(0,Mathf.Min(8,rows.Length)).Select(Row)),right=string.Join("\n",Enumerable.Range(8,Mathf.Max(0,rows.Length-8)).Select(Row));
   var hunt=quest["hunt"] as JObject;int goal=(int?)NativeCabaretClient.QuestDefs?["goal"]??12;
   string note=hunt!=null&&(bool?)hunt["running"]==true?"Поиск: "+QuestRooms.HuntKind(hunt).name+" · найдено "+((JArray)hunt["found"]).Count+" из "+(int)hunt["count"]+" · "+((int?)hunt["remaining"]??0)/60+":"+(((int?)hunt["remaining"]??0)%60).ToString("00"):"Часы усадьбы: "+((int?)quest["minutes"]??0)+" из "+goal;
   if(rows.Length==0)left="<color=#8FA3C8>Пока никто не заработал очков</color>";
   if(boardTitle.text!=title)boardTitle.text=title;if(boardNote.text!=note)boardNote.text=note;if(boardLeft.text!=left)boardLeft.text=left;if(boardRight.text!=right)boardRight.text=right;
   BoardText=title+" | "+note+" | "+left.Replace("\n"," / ")+" | "+right.Replace("\n"," / ");
   return true;
  }
  void OnDestroy(){props?.Dispose();curtains?.Dispose();if(picture){picture.Release();Destroy(picture);}if(screenMaterial)Destroy(screenMaterial);own=null;ownActor=0;poseActor=0;poseAt=-10;}
 }
}
