using System; using System.Collections; using System.Reflection; using System.IO; using UnityEngine; using BepInEx; using BepInEx.Bootstrap;
[BepInPlugin("recheck.prop.motion","Motion check","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class Probe: BaseUnityPlugin {
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 static void Set(object o,string name,object val)=>o.GetType().GetField(name,F).SetValue(o,val);
 static void SetS(Type t,string name,object val)=>t.GetField(name,F).SetValue(null,val);
 bool busy=true,ok;void Awake(){Application.wantsToQuit+=()=>!busy;}
 void Note(string s){File.AppendAllText("PropMotionRepeat.txt",s+"\n");}
 IEnumerator Check(){
 QualitySettings.vSyncCount=0; Application.targetFrameRate=100; for(int warmup=0;warmup<130;warmup++)yield return null;
 var mod=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly; Note("Assembly: "+mod.GetName());
 var t=mod.GetType("StarlightCabaret.NativeProps"); var nt=t.GetNestedType("Item",F);
 var owner=(MonoBehaviour)new GameObject().AddComponent(t);owner.enabled=false;
 var items=Array.CreateInstance(nt,4);string[] names={"box","sphere","cylinder","constantMotionControl"}; GameObject[] roots=new GameObject[4];
 for(int i=0;i<4;i++){var item=Activator.CreateInstance(nt,true);items.SetValue(item,i);var go=roots[i]=GameObject.CreatePrimitive(i==1?PrimitiveType.Sphere:i==2?PrimitiveType.Cylinder:PrimitiveType.Cube); go.name=names[i];Set(item,"Collider",go.GetComponent<Collider>());go.transform.position=new Vector3(0,400+10*i,0);Set(item,"Root",go);Set(item,"Type",i==3?"box":names[i]);Set(item,"Placed",true);Set(item,"ToPosition",go.transform.position);Set(item,"Tick",(ulong)1000);Set(item,"Velocity",6*Vector3.right);Set(item,"Raw",6*Vector3.right);Set(item,"Span",.04f);}
 Set(owner,"items",items);
 // Last position arrived at tick 1000. A delayed sample for tick 1002 arrives when tick 1007 would be due.
 double now=Time.unscaledTimeAsDouble;SetS(t,"clocked",true);SetS(t,"clock",now-20-.14);SetS(t,"clockAt",now);
 var acc=t.GetMethod("Accept",F);var draw=t.GetMethod("Present",F);draw.Invoke(owner,null);
 float before=roots[0].transform.position.x;Note("before stop: "+before+" m; last authoritative x=0.00; v=6 m/s; sample 140 ms old");
 for(int i=0;i<4;i++)acc.Invoke(owner,new object[]{i,new Vector3(.24f,400+10*i,0),Quaternion.identity,0,0,i<3,(ulong)1002});
 for(int i=0;i<4;i++){var off=(Vector3)nt.GetField("Offset",F).GetValue(items.GetValue(i));Note(names[i]+" authoritative x=0.24 m; correction offset="+off.x+" m");if(Math.Abs(off.x-(i<3?.6f:0f))>.005f)throw new Exception("unexpected correction");}
 float start=Time.unscaledTime;bool first=false;
 while(Time.unscaledTime-start<.30f){yield return null;draw.Invoke(owner,null);if(!first&&Time.unscaledTime-start>=.1f){first=true;Note("display after "+(Time.unscaledTime-start)+" s: "+roots[0].transform.position.x+" m");}}
 float after=roots[0].transform.position.x;Note("display after "+(Time.unscaledTime-start)+" s: "+after+" m");if(before<.83||after>.30||after<.239)throw new Exception("unexpected draw");ok=true; Note("PASS");
 }
 IEnumerator Start(){var e=Check();for(;;){bool b;try{b=e.MoveNext();}catch(Exception ex){Note("FAIL "+ex);break;}if(!b)break;yield return e.Current;}busy=false;Application.Quit(ok?0:1);}
}
