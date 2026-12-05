using System;using System.IO;using System.Reflection;using System.Text;using UnityEngine;using BepInEx;using BepInEx.Bootstrap;using HarmonyLib;using Newtonsoft.Json.Linq;using System.Collections.Generic;using Photon.Realtime;using ExitGames.Client.Photon;
[BepInPlugin("local.qa.pull.order","Offline grab target sampling","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
[DefaultExecutionOrder(-10000)]
public class PullProbe:BaseUnityPlugin{
 internal static PullProbe P; const BindingFlags F=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 internal int step;internal bool ready,done;
 PhysGrabber g;PlayerAvatar av;MethodInfo aim,pulling,logic,sample,flush,make;Type native;MonoBehaviour client;object hand;static readonly List<string> wire=new List<string>();static bool OfflineTransmit(JObject payload,bool reliable){wire.Add(payload["op"]+" "+reliable+" "+payload.ToString(Newtonsoft.Json.Formatting.None));return false;}MonoBehaviour props;float next,early,prior,live;bool sends;StringBuilder csv=new StringBuilder("frame,fps,send,beforeStock,afterStock,lateProbe,canonical\n");
 static void Set(object x,string key,object val)=>x.GetType().GetField(key,F).SetValue(x,val);
 void Awake(){P=this;Application.wantsToQuit+=()=>done;}
 void Init(){var t=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly.GetType("StarlightCabaret.NativeProps");
   var own=new GameObject("owner");props=(MonoBehaviour)own.AddComponent(t);props.enabled=false;Set(props,"sent",0);aim=t.GetMethod("Aim",F);pulling=t.GetMethod("Pulling",F);
   sample=t.GetMethod("SampleAim",F);
   hand=t.GetField("hand",F).GetValue(props);Set(hand,"held",true);Set(hand,"Index",0);
   native=t.Assembly.GetType("StarlightCabaret.NativeCabaretClient");var nc=new GameObject("offline client");nc.SetActive(false);client=(MonoBehaviour)nc.AddComponent(native);flush=native.GetMethod("FlushFrame",F);make=native.GetMethod("ThrowCommand",F);
   new Harmony("local.qa.sample.late").Patch(native.GetMethod("Transmit",F),prefix:new HarmonyMethod(typeof(PullProbe).GetMethod("OfflineTransmit",F)));
   var h=new GameObject("test stock components");h.SetActive(false);g=h.AddComponent<PhysGrabber>();av=h.AddComponent<PlayerAvatar>();
   av.PlayerVisionTarget=h.AddComponent<PlayerVisionTarget>();av.PlayerVisionTarget.VisionTransform=h.transform;
   av.localCamera=h.AddComponent<PlayerLocalCamera>();Set(av.localCamera,"playerAvatar",av);
   g.playerAvatar=av;PhysGrabber.instance=g;g.grabbed=true;g.physGrabPoint=h.transform;
   var p=new GameObject("stock puller");g.physGrabPointPuller=p.transform;
   g.cameraRelativeGrabbedForward=Vector3.forward;g.cameraRelativeGrabbedUp=Vector3.up;Set(g,"physRotation",Quaternion.identity);
   var grabState=typeof(PhysGrabber).GetField("grabState",F);grabState.SetValue(g,Enum.Parse(grabState.FieldType,"Climb"));Set(g,"physGrabBeamActive",true);
   logic=typeof(PhysGrabber).GetMethod("PhysGrabLogic",F);
   gameObject.AddComponent<StockStep>();gameObject.AddComponent<LateStep>();ready=true;
 }
 int n; void Update(){try{if(done)return;if(!ready){if(++n<100)return;Init();return;}step++;int fps=step<=120?60:25;
 float t=step<=120?step/60f:2+(step-120)/25f;prior=live;live=3*t;sends=t>=next;
 if(sends){next=Math.Max(next+.02f,t);object[] a={Vector3.zero,Quaternion.identity};if(!(bool)pulling.Invoke(props,a))throw new Exception("Pulling false");early=((Vector3)a[0]).x;}}catch(Exception e){Fail(e);}}
 internal void Publish(){try{if(!ready||done||step<=0)return;g.physGrabPointPuller.position=new Vector3(live,0,0);logic.Invoke(g,null);}catch(Exception e){Fail(e);}}
 internal void Measure(){try{if(!ready||done||step<=0)return;Set(hand,"k",step);sample.Invoke(props,null);if(((Vector3)hand.GetType().GetField("pull",F).GetValue(hand)).x!=live)throw new Exception("local aim stalled");
   Set(hand,"k",step+1);object[] outp={(uint)step,Vector3.zero,Quaternion.identity};if(!(bool)aim.Invoke(null,outp))throw new Exception("Aim false");object[] a={outp[1]};if(((int[])hand.GetType().GetField("sentStep",F).GetValue(hand))[(step-1)%256]!=step)throw new Exception("step moved");
 csv.AppendLine(step+","+(step<=120?60:25)+","+sends+","+early.ToString("R")+","+g.physGrabPointPullerPosition.x.ToString("R")+","+((Vector3)a[0]).x.ToString("R")+","+live.ToString("R"));if(step>=220){CheckTransport();File.WriteAllText("GrabOrder-fixed.csv",csv.ToString());File.WriteAllLines("GrabTransport-fixed.txt",wire);File.WriteAllText("GrabOrder-fixed.status","PASS Unity="+Application.unityVersion+" mod="+props.GetType().Assembly.GetName());done=true;Application.Quit(0);}}catch(Exception e){Fail(e);}}
 void CheckTransport(){
 var conn=new LoadBalancingClient(ConnectionProtocol.Udp);
 typeof(LoadBalancingClient).GetField("state",F).SetValue(conn,ClientState.Joined);
 var rc=typeof(Room).GetConstructors(F);foreach(var ctor in rc){var ps=ctor.GetParameters();if(ps.Length>=2&&ps[0].ParameterType==typeof(string)&&ps[1].ParameterType==typeof(RoomOptions)){var pp=new object[ps.Length];pp[0]="offline";pp[1]=new RoomOptions();for(int j=2;j<pp.Length;j++)pp[j]=ps[j].DefaultValue;conn.CurrentRoom=(Room)ctor.Invoke(pp);break;}}
 if(!conn.InRoom)throw new Exception("mock room unavailable");Set(client,"client",conn);Set(client,"active",true);native.GetField("Instance",F).SetValue(null,client);
 var actions=(List<JObject>)native.GetField("frameActions",F).GetValue(client);
 for(int i=0;i<2;i++){bool modern=i==1;Set(client,"state",new JObject{{"implemented",modern?new JArray("throw_aim"):new JArray()}});Set(client,"lastMotorTick",101ul);
 Set(client,"inputFrame",Time.frameCount);Set(client,"handEdge",true);Set(client,"throwAim",true);Set(client,"throwYaw",90f);Set(client,"throwPitch",-10f);Set(client,"inputCredit",2d);Set(client,"propsSupported",true);
 Set(client,"inputSequence",(uint)(20+i));native.GetMethod("ThrowProp",F).Invoke(null,new object[]{1f,0,90f,-10f});int n=wire.Count;flush.Invoke(client,null);flush.Invoke(client,null);
 if(wire.Count!=n+2||!wire[n].StartsWith("input True")||!wire[n+1].StartsWith("action True")||wire[n+1].Contains("aim")!=modern||!wire[n].Contains("\"yaw\":90"))throw new Exception("wrong action/input order");}
 var send=native.GetMethod("Send",F);var prop=native.GetMethod("PropAction",F);
 Action<string> game=a=>send.Invoke(client,new object[]{new JObject{{"op","action"},{"value",new JObject{{"action",a}}}}});
 Action<string> handAction=a=>prop.Invoke(null,new object[]{new JObject{{"action",a}}});
 int before=wire.Count;game("festive_buy");if(wire.Count!=before+1)throw new Exception("independent shop command delayed");
 Set(client,"inputFrame",Time.frameCount);Set(client,"inputCredit",2d);Set(client,"inputSequence",22u);
 handAction("prop_release");game("festive_use");game("drink_sip");game("drink_splash");handAction("snow_make");
 if(wire.Count!=before+1)throw new Exception("sensitive action sent early");
 flush.Invoke(client,null);
 string[] order={"input True","prop_release","festive_use","drink_sip","drink_splash","snow_make"};for(int j=0;j<order.Length;j++)if(!wire[before+1+j].Contains(order[j]))throw new Exception("bad order at "+j);
 Set(client,"inputFrame",Time.frameCount);Set(client,"inputCredit",0d);Set(client,"creditAt",Time.unscaledTimeAsDouble);handAction("prop_grab");before=wire.Count;flush.Invoke(client,null);if(wire.Count!=before||actions.Count!=1)throw new Exception("bucket burst");
 native.GetMethod("ResetFrame",F).Invoke(client,null);if(actions.Count!=0)throw new Exception("pending across reset");
 }
 void Fail(Exception e){File.WriteAllText("GrabOrder-fixed.status","FAIL "+e);done=true;Application.Quit(1);}
}
[DefaultExecutionOrder(0)]public class StockStep:MonoBehaviour{void Update(){PullProbe.P.Publish();}}
[DefaultExecutionOrder(15500)]public class LateStep:MonoBehaviour{void Update(){PullProbe.P.Measure();}}
