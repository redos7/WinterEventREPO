using System;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;
using UnityEngine.LowLevel;
using System.Linq;
[BepInPlugin("local.qa.body.order","Cabaret physics ordering probe","1.0.0")]
[DefaultExecutionOrder(15500)]
public class BodyProbe:BaseUnityPlugin {
 Rigidbody[] bs=new Rigidbody[4];
 Renderer[] rs=new Renderer[4];
 bool done,started; int frame,fix;
 float start,shown=-1000,desired;
 Camera cam;
 StringBuilder sb=new StringBuilder();
 void Awake(){Application.wantsToQuit+=()=>done;DontDestroyOnLoad(this); }
 void EndFrame(){Read('E');}
 void Begin(){
 var loop=PlayerLoop.GetCurrentPlayerLoop();for(int j=0;j<loop.subSystemList.Length;j++)if(loop.subSystemList[j].type == typeof(UnityEngine.PlayerLoop.PostLateUpdate)){var post=loop.subSystemList[j];post.subSystemList=post.subSystemList.Concat(new []{new PlayerLoopSystem{type=typeof(BodyProbe),updateDelegate=EndFrame}}).ToArray();loop.subSystemList[j]=post;}PlayerLoop.SetPlayerLoop(loop);
   for(int i=0;i<4;i++){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);DontDestroyOnLoad(go);go.transform.position=new Vector3(0,-1000,i*3);bs[i]=go.AddComponent<Rigidbody>();bs[i].useGravity=false;bs[i].isKinematic=true;bs[i].interpolation=(i==0||i==3)?RigidbodyInterpolation.Interpolate:RigidbodyInterpolation.None; rs[i]=go.GetComponent<Renderer>();}
   var c=new GameObject("probe cam");DontDestroyOnLoad(c);cam=c.AddComponent<Camera>();cam.transform.position=new Vector3(0,-1000,-50);cam.depth=-100;cam.cullingMask=0;Camera.onPreCull+=Pre;
   Time.timeScale=1;Time.captureFramerate=75;Time.fixedDeltaTime=.02f; QualitySettings.vSyncCount=0; Application.targetFrameRate=80;start=Time.unscaledTime;
   sb.AppendLine("stage,frame,fixed,t,target,mixed_interp,mixed_none,update_only,fixed_only,renderer");started=true;
 }
 void FixedUpdate(){
    if(!started||done||shown < -900)return;fix++;
    for(int i=0;i<4;i++)if(i!=2){var t=new Vector3(shown,-1000,i*3);if(Vector3.Distance(bs[i].position,t)>2){bs[i].position=t;bs[i].rotation=Quaternion.identity;}else {bs[i].MovePosition(t);bs[i].MoveRotation(Quaternion.identity);}}
 }
 void Read(char phase){if(!started||done)return;sb.Append(phase+","+frame+","+fix+","+(Time.unscaledTime-start).ToString("R")+","+desired.ToString("R"));foreach(var b in bs)sb.Append(","+b.transform.position.x.ToString("R"));sb.AppendLine(","+rs[0].localToWorldMatrix.m03.ToString("R"));}
 void Update(){ if(done)return;if(!started)Begin();frame++;
   float t=Time.unscaledTime-start;int n=frame-80;int h=n<0?0:n%75;float height=n<225?1f:4f;desired=h<25?height*h/25f:h<40?height:h<65?height*(65-h)/25f:0f;Read('U');
   for(int i=0;i<3;i++)if(shown!=desired)bs[i].transform.SetPositionAndRotation(new Vector3(desired,-1000,i*3),Quaternion.identity);
   shown=desired;
   if(frame>=680){File.WriteAllText("BodyOrder.csv",sb.ToString());File.WriteAllText("BodyOrder.status","unity="+Application.unityVersion+" fixed="+Time.fixedDeltaTime+" autoSync="+Physics.autoSyncTransforms+" frames="+frame+" fixed steps="+fix);done=true;Application.Quit(0);}
 }
 void LateUpdate(){Read('L');}
 void Pre(Camera which){if(which==cam)Read('C');}
}
