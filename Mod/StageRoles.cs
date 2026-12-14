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
  StageEntranceLight entrance;
  bool atMicrophone;
  float nextPerformerCheck;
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
  internal static bool Amplified(int actor){var p=Player(actor);if(p==null)return false;string role=(string)p["role"]?["kind"];Vector3 pos=V(p["position"]);var stage=NativeCabaretClient.World?["stage_roles"];
   if(role=="dj")return Vector3.Distance(pos,V(stage?["dj_position"]))<1.5f;
   if(role!="host")return false;if((int?)stage?["microphone"]==actor)return true;
   if((int?)stage?["microphone"]>0)return false;return Vector3.Distance(pos,CabaretPlugin.Origin+new Vector3(0,1.98f,4.95f))<1.4f;
  }
  internal void Bind(VenueModel venue){hall=venue;curtains=new StageCurtains(transform);entrance=new StageEntranceLight(transform,hall.Mic);props=new StageProps(transform);
   screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Cabaret projection screen";Destroy(screen.GetComponent<Collider>());screen.transform.SetParent(transform,false);screen.transform.localPosition=new Vector3(0,2.48f,7.18f);screen.transform.localScale=new Vector3(6.6f,3.71f,1);
   picture=new RenderTexture(1280,720,16,RenderTextureFormat.ARGB32){name="Operator broadcast",antiAliasing=1};picture.Create();
   screenMaterial=new Material(Shader.Find("Unlit/Texture")??Shader.Find("Sprites/Default"));screenMaterial.mainTexture=picture;screen.GetComponent<Renderer>().sharedMaterial=screenMaterial;screen.SetActive(false);
   var go=new GameObject("Operator projector camera");go.transform.SetParent(transform,false);go.AddComponent<StageBroadcastCamera>();broadcastCamera=go.AddComponent<Camera>();broadcastCamera.enabled=false;
  }
  void LateUpdate(){if(hall==null||!screen)return;props.Frame();int actor=(int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0;var p=Player(actor);bool showing=NativeCabaretClient.Viewing&&actor>0&&p!=null;
   if(Time.unscaledTime>=nextPerformerCheck){
    atMicrophone=hall.StageLight.enabled && PerformerAtMicrophone();
    nextPerformerCheck=Time.unscaledTime+.12f;
   }
   bool open=showing || atMicrophone;
   curtains.Tick(open);
   entrance.Tick(open,curtains.Aperture,Time.unscaledDeltaTime);
   screen.SetActive(showing);if(!showing||!Camera.main||Time.unscaledTime<nextFrame)return;nextFrame=Time.unscaledTime+1f/20;
   broadcastCamera.CopyFrom(Camera.main);broadcastCamera.enabled=false;broadcastCamera.targetTexture=picture;broadcastCamera.aspect=16f/9;bool live=Pose(actor,out float livePitch,out float liveFov);broadcastCamera.fieldOfView=live?liveFov:(float?)p["fov"]>0?(float)p["fov"]:75;broadcastCamera.cullingMask&=~(1<<5);broadcastCamera.depth=-20;
   Vector3 position=V(p["position"])+Vector3.up*.65f;Quaternion rotation=Quaternion.Euler(live?livePitch:(float?)p["pitch"]??0,(float?)p["yaw"]??0,0);
   if(actor==CabaretNetwork.Actor){position=Camera.main.transform.position;rotation=Camera.main.transform.rotation;}
   broadcastCamera.transform.SetPositionAndRotation(position,rotation);
   // Do not recurse into the projector image in its own camera.
   var renderer=screen.GetComponent<Renderer>();renderer.enabled=false;try{broadcastCamera.Render();}finally{renderer.enabled=true;}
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
    foreach(var player in players){
     if((bool?)player["role"]?["hidden"]!=true && AtMark(V(player["position"])))return true;
    }
    return false;
   }
   var local=PlayerAvatar.instance;
   if(local && AtMark(local.transform.position))return true;
   if(GameDirector.instance)foreach(var avatar in SemiFunc.PlayerGetAll()){
    if(avatar && avatar.isActiveAndEnabled && AtMark(avatar.transform.position))return true;
   }
   return false;
  }
  void Update(){string role=NativeCabaretClient.Viewing&&Supported?(string)Mine?["role"]?["kind"]:"guest";string help=role=="operator"?"Operator · F: invisible · Q: fly · R: broadcast · Space/Ctrl: up/down":role=="dj"?"DJ · F: desk / return":role=="host"?"Host · F: take / return microphone":"";
   if(!helpLabel&&help.Length>0){var go=new GameObject("Stage role controls",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=5;var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);var text=new GameObject("Controls",typeof(RectTransform),typeof(TextMeshProUGUI));text.layer=5;text.transform.SetParent(go.transform,false);helpLabel=text.GetComponent<TextMeshProUGUI>();var template=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().FirstOrDefault(t=>t!=helpLabel&&t.font);if(template)helpLabel.font=template.font;helpLabel.fontSize=18;helpLabel.color=new Color(.9f,.83f,.65f);helpLabel.raycastTarget=false;var rect=helpLabel.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.zero;rect.anchoredPosition=new Vector2(24,64);rect.sizeDelta=new Vector2(1000,32);}
   if(helpLabel){helpLabel.text=help;helpLabel.enabled=help.Length>0;}
  }
  void OnDestroy(){props?.Dispose();entrance?.Dispose();curtains?.Dispose();if(picture){picture.Release();Destroy(picture);}if(screenMaterial)Destroy(screenMaterial);own=null;ownActor=0;poseActor=0;poseAt=-10;}
 }
}
