using System; using System.Collections; using System.Reflection; using System.IO; using UnityEngine; using BepInEx; using BepInEx.Bootstrap;
[BepInPlugin("recheck.prop.activation","Prop activation check","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class Probe : BaseUnityPlugin {
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 bool done; void Awake(){Application.wantsToQuit+=()=>done;}
 IEnumerator Start(){
 for(int i=0;i<120;i++)yield return null;
 string text="";
 try{
 var t=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly.GetType("StarlightCabaret.NativeProps");
 var owner=(MonoBehaviour)new GameObject("test props").AddComponent(t);owner.enabled=false;
 string def="{\"kind\":\"crate\",\"mass\":1,\"shape\":{\"type\":\"box\",\"size\":[0.2,0.2,0.2]}}";
 t.GetMethod("Build",F).Invoke(owner,new object[]{"["+def+","+def+"]"});
 var items=(Array)t.GetField("items",F).GetValue(owner);
 var a=items.GetValue(0);var b=items.GetValue(1);var it=a.GetType();
 var raw=(GameObject)it.GetField("Root",F).GetValue(a);raw.SetActive(true);var control=raw.GetComponent<Rigidbody>().interpolation;
 it.GetField("Placed",F).SetValue(b,true);it.GetField("Asleep",F).SetValue(b,true);it.GetField("ToPosition",F).SetValue(b,new Vector3(30,400,0));
 t.GetMethod("FixedUpdate",F).Invoke(owner,null);var corrected=(Rigidbody)it.GetField("Body",F).GetValue(b);
 text="Unity "+Application.unityVersion+"; mod "+t.Assembly.GetName()+"\nStock Awake on same native prop: "+control+"\nNewly activated by patched NativeProps.FixedUpdate: "+corrected.interpolation+"; kinematic="+corrected.isKinematic+"\n";
 if(control!=RigidbodyInterpolation.Interpolate || corrected.interpolation!=RigidbodyInterpolation.None || !corrected.isKinematic)throw new Exception("Unexpected modes");
 text+="PASS\n";}catch(Exception ex){text+="FAIL "+ex+"\n";}File.WriteAllText("PropMotionActivation.txt",text);done=true;Application.Quit(text.EndsWith("PASS\n")?0:1);
 }
}
