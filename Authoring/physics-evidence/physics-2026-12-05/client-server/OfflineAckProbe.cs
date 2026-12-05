using System;using System.Collections;using System.IO;using System.Reflection;using System.Collections.Generic;using BepInEx;using BepInEx.Bootstrap;using UnityEngine;
[BepInPlugin("recheck.prop.ackordering","ACK ordering probe","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class Probe:BaseUnityPlugin {
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 readonly List<string> report=new List<string>();Type t; bool done;
 void Awake(){Application.wantsToQuit+=()=>done;}
 static object G(object o,string name)=>o.GetType().GetField(name,F).GetValue(o);
 static void S(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
 static object M(object o,string n,params object[] args)=>o.GetType().GetMethod(n,F).Invoke(o,args);
 object St(string n,params object[] args)=>t.GetMethod(n,F).Invoke(null,args);
 static byte[] Frame(ulong tick,Vector3 p){using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){w.Write((uint)0x3130504e);w.Write((ulong)5);w.Write(tick);w.Write((byte)1);w.Write((byte)1);w.Write((byte)0);w.Write((byte)0);w.Write((ushort)0);w.Write(p.x);w.Write(p.y);w.Write(p.z);w.Write((short)0);w.Write((short)0);w.Write((short)0);w.Write((short)32767);return m.ToArray();}}
 void Check(string mode){
 var owner=(MonoBehaviour)new GameObject("ACK ordering test").AddComponent(t);owner.enabled=false;
 var itemType=t.GetNestedType("Item",F);var items=Array.CreateInstance(itemType,1);var item=Activator.CreateInstance(itemType,true);items.SetValue(item,0);S(owner,"items",items);
 var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.transform.position=new Vector3(0,400,0);var start=go.transform.position;S(item,"Root",go);S(item,"Collider",go.GetComponent<Collider>());S(item,"Kind","gift");S(item,"Type","box");S(item,"Mass",1f);S(item,"Size",Vector3.one);S(item,"Placed",true);S(item,"Tick",(ulong)99);S(item,"ToPosition",start);
 var h=G(owner,"hand");M(h,"Begin",owner,item,0,start,start,Quaternion.identity,Vector3.right*5,Vector3.zero);S(h,"held",false);
 // A locally predicted loose prop, history of two real simulation steps.
 M(h,"Sent",(uint)17,false,Vector3.zero,Quaternion.identity);M(h,"Advance",owner,.0202f);
 M(h,"Sent",(uint)18,false,Vector3.zero,Quaternion.identity);M(h,"Advance",owner,.02f);
 if(mode=="replay_reversal"){
 for(int i=0;i<3;i++){M(h,"Sent",(uint)(19+i),false,Vector3.zero,Quaternion.identity);M(h,"Advance",owner,.02f);}
 for(int i=0;i<3;i++){ulong tick=(ulong)(100+i);St("Acked",tick,(uint)(17+i));St("Observe",Frame(tick,start+Vector3.left*(.1f*(i+1))),(ulong)5);
 report.Add("reversal step "+i+" compared="+G(h,"compared")+" corrected="+G(h,"corrected")+" item.rawVel.x="+((Vector3)G(item,"Raw")).x.ToString("F3")+" hand.v.x="+((Vector3)G(h,"v")).x.ToString("F3")+" hand.p.x="+((Vector3)G(h,"p")).x.ToString("F3")+" actual same-now x=-0.500");
 if(!((Vector3)G(h,"v")).x.Equals(((Vector3)G(h,"v")).x)||(int)G(h,"compared")!=i+1||(int)G(h,"corrected")!=i+1||((Vector3)G(h,"v")).x<4||((Vector3)G(item,"Raw")).x>-4) throw new Exception("unexpected reversal");
 }
 var beforeX=((Vector3)G(h,"p")).x;M(h,"Advance",owner,.02f);float delta=((Vector3)G(h,"p")).x-beforeX;report.Add("first tick after last correction dx="+delta.ToString("F4")+" actual dx=-0.1000");if(delta<.09f)throw new Exception("unexpected replay direction");UnityEngine.Object.DestroyImmediate(owner.gameObject);return;
 }
 var steps=(Array)G(h,"steps");var s0=G(steps.GetValue(0),"P");var s1=G(steps.GetValue(1),"P");
 var f=Frame(100,(Vector3)s0+Vector3.right*.50f);float before=((Vector3)G(h,"p")).x;
 if(mode=="ack_first")St("Acked",(ulong)100,(uint)17);
 St("Observe",f,(ulong)5);
 if(mode=="ack_late"||mode=="ack_late_repeated")St("Acked",(ulong)100,(uint)17);
 if(mode=="ack_late_repeated")St("Observe",f,(ulong)5);
 int compared=(int)G(h,"compared"), corrected=(int)G(h,"corrected");float after=((Vector3)G(h,"p")).x;
 report.Add(mode+" before="+before.ToString("F4")+" after="+after.ToString("F4")+" compared="+compared+" corrected="+corrected+" accepted prop tick="+G(item,"Tick"));
 if(compared!=(mode=="ack_first"?1:0) || corrected!=compared || Math.Abs(after-before-(mode=="ack_first"?.5f:0))>.001f) throw new Exception("unexpected comparison");
 if(mode!="ack_first"){St("Acked",(ulong)101,(uint)18);St("Observe",Frame(101,(Vector3)s1+Vector3.right*.50f),(ulong)5);report.Add(mode+" next matched tick compared="+G(h,"compared")+" new pose="+((Vector3)G(h,"p")).x.ToString("F4"));if((int)G(h,"compared")!=1)throw new Exception("next tick not compared");}
 UnityEngine.Object.DestroyImmediate(owner.gameObject);
 }
 IEnumerator Start(){for(int i=0;i<120;i++)yield return null;try{
 t=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly.GetType("StarlightCabaret.NativeProps");
 report.Add("Unity "+Application.unityVersion+" mod "+t.Assembly.GetName());
 foreach(var mode in new[]{"ack_first","ack_late","ack_late_repeated","ack_lost","replay_reversal"}) Check(mode);
 report.Add("PASS");
 }catch(Exception e){report.Add("FAIL "+e);}
 File.WriteAllLines("AckOrderResults.txt",report);done=true;Application.Quit(report[report.Count-1]=="PASS"?0:1);}
}
