using System;using System.Collections;using System.Collections.Generic;using System.IO;using System.Reflection;using System.Globalization;
using UnityEngine;using Newtonsoft.Json.Linq;using BepInEx;using BepInEx.Bootstrap;
[BepInPlugin("diagnostics.physics.sync","Prop trajectory comparison","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class Probe:BaseUnityPlugin {
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 bool done;Type t;JObject frames; List<string> rows=new List<string>();
 static object G(object o,string n)=>o.GetType().GetField(n,F).GetValue(o);
 static void S(object o,string n,object v)=>o.GetType().GetField(n,F).SetValue(o,v);
 static object M(object o,string n,params object[] a)=>o.GetType().GetMethod(n,F).Invoke(o,a);
 static Vector3 Pos(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
 static Quaternion Q(JToken a)=>new Quaternion((float)a[3],(float)a[4],(float)a[5],(float)a[6]).normalized;
 static string Num(float n)=>n.ToString("F5",CultureInfo.InvariantCulture);
 void Awake(){Application.wantsToQuit+=()=>done;}
 void Run(int which,bool reconcile){
   var initial=frames["0"][which];var start=Pos(initial);var turn=Q(initial);
   var owner=(MonoBehaviour)new GameObject().AddComponent(t);owner.enabled=false;
   var root=GameObject.CreatePrimitive(PrimitiveType.Cube);root.transform.position=start;root.transform.rotation=turn;root.transform.localScale=Vector3.one*.6f;
   var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(20,29.5f,-118);floor.transform.localScale=new Vector3(22,1,12);Physics.SyncTransforms();
   var it=t.GetNestedType("Item",F);var item=Activator.CreateInstance(it,true);var a=Array.CreateInstance(it,1);a.SetValue(item,0);S(owner,"items",a);
   S(item,"Root",root);S(item,"Collider",root.GetComponent<Collider>());S(item,"Size",Vector3.one*.6f);S(item,"Mass",2f);S(item,"Type","box");S(item,"Kind","crate");S(item,"Placed",true);S(item,"Tick",(ulong)1000);S(item,"ToPosition",start);S(item,"ToRotation",turn);
   var h=G(owner,"hand");M(h,"Begin",owner,item,0,start,start,turn,Vector3.zero,Vector3.zero);S(h,"held",false); // A release at rest with no kick.
   for(int n=1;n<=55;n++){
     uint seq=(uint)(300+n);ulong tick=(ulong)(1000+n);var snap=frames[n.ToString()][which];var target=Pos(snap);var targetQ=Q(snap);
     if((int)G(h,"Index")<0)break;
     M(h,"Sent",seq,false,Vector3.zero,Quaternion.identity);M(h,"Advance",owner,.02f);
     var predict=(Vector3)G(h,"p");var pq=(Quaternion)G(h,"q");float before=Vector3.Distance(predict,target),angle=Quaternion.Angle(pq,targetQ);
     if(reconcile){
       M(h,"Acked",tick,seq);M(owner,"Accept",0,target,targetQ,0,0,((int)snap[8]&1)!=0,tick);
     }
     rows.Add(string.Join(",",which,reconcile?1:0,n,Num(target.x),Num(target.y),Num(predict.x),Num(predict.y),Num(before),Num(angle),G(h,"corrected")));
   }
   DestroyImmediate(floor);DestroyImmediate(root);DestroyImmediate(owner.gameObject);
 }
 IEnumerator Start(){
  for(int i=0;i<30;i++)yield return null;
  try{t=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly.GetType("StarlightCabaret.NativeProps");frames=JObject.Parse(File.ReadAllText("WireFixture.json"));
   rows.Add("box,ack_each_tick,tick,server_x,server_y,predicted_x,predicted_y,error_m,error_deg,corrections");foreach(var i in new[]{0,1})foreach(var replay in new[]{false,true})Run(i,replay);
   File.WriteAllLines("ClientComparison.csv",rows.ToArray());File.WriteAllText("ClientComparison.status","PASS "+t.Assembly.GetName()+"; Unity "+Application.unityVersion);
  }catch(Exception e){File.WriteAllText("ClientComparison.status","FAIL "+e);}done=true;Application.Quit();
 }
}
