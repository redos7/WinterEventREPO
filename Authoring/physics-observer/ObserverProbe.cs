using System;
using System.Collections;
using System.Reflection;
using System.IO;
using UnityEngine;
using BepInEx;
using BepInEx.Bootstrap;

[BepInPlugin("winterevent.offline.observer2214", "Offline observer check", "1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class ObserverProbe : BaseUnityPlugin
{
    const BindingFlags F = BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    const string Report = "Observer2214.txt";
    bool done, passed;
    static void Set(object o, string n, object v) => o.GetType().GetField(n,F).SetValue(o,v);
    static T Get<T>(object o, string n) => (T)o.GetType().GetField(n,F).GetValue(o);
    static void Check(bool test, string msg) { if (!test) throw new Exception(msg); }
    static void Line(string msg) => File.AppendAllText(Report,msg+"\n");
    static void Age(Type t, double seconds)
    {
        double now=Time.unscaledTimeAsDouble;
        t.GetField("clocked",F).SetValue(null,true);
        t.GetField("clockAt",F).SetValue(null,now);
        t.GetField("clock",F).SetValue(null,now-20-seconds);
    }
    void Awake() { Application.wantsToQuit+=()=>done; }
    IEnumerator Run()
    {
        QualitySettings.vSyncCount=0; Application.targetFrameRate=100;
        for(int i=0;i<130;i++) yield return null;
        var t=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly.GetType("StarlightCabaret.NativeProps");
        File.WriteAllText(Report,"Unity "+Application.unityVersion+" / "+t.Assembly.GetName()+"\n");
        bool baseline=t.Assembly.GetName().Version.ToString()=="2.21.3.0";
        var owner=(MonoBehaviour)new GameObject("Offline activation test").AddComponent(t); owner.enabled=false;
        string def="{\"kind\":\"crate\",\"mass\":1,\"shape\":{\"type\":\"box\",\"size\":[0.2,0.2,0.2]}}";
        t.GetMethod("Build",F).Invoke(owner,new object[]{"["+def+","+def+"]"});
        var actual=Get<Array>(owner,"items"); var a=actual.GetValue(0); var b=actual.GetValue(1);
        var raw=Get<GameObject>(a,"Root"); raw.SetActive(true);
        var stock=raw.GetComponent<Rigidbody>().interpolation;
        Set(b,"Placed",true);Set(b,"Asleep",true);Set(b,"ToPosition",new Vector3(30,400,0));
        t.GetMethod("FixedUpdate",F).Invoke(owner,null);var body=Get<Rigidbody>(b,"Body");
        Check(stock==RigidbodyInterpolation.Interpolate&&body.interpolation==(baseline?RigidbodyInterpolation.Interpolate:RigidbodyInterpolation.None)&&body.isKinematic,"activation");
        Line("Activation stock="+stock+" synchronized="+body.interpolation+" kinematic="+body.isKinematic);
        raw.SetActive(false); body.gameObject.SetActive(false);
        for(int i=0;i<100;i++) yield return null;
        var nt=t.GetNestedType("Item",F);var items=Array.CreateInstance(nt,5);
        PrimitiveType[] shapes={PrimitiveType.Cube,PrimitiveType.Sphere,PrimitiveType.Cylinder,PrimitiveType.Cube,PrimitiveType.Cube};
        string[] names={"box","sphere","cylinder","box","box"};var roots=new GameObject[5];
        for(int i=0;i<items.Length;i++) {
            var row=Activator.CreateInstance(nt,true);items.SetValue(row,i);var go=roots[i]=GameObject.CreatePrimitive(shapes[i]);var pos=new Vector3(0,500+5*i,0);
            go.transform.position=pos;Set(row,"Root",go);Set(row,"Collider",go.GetComponent<Collider>());Set(row,"Placed",true);
            Set(row,"Type",names[i]);Set(row,"Tick",1000UL);Set(row,"ToPosition",pos);Set(row,"Raw",6*Vector3.right);Set(row,"Velocity",6*Vector3.right);Set(row,"Span",.04f);
        }
        Set(owner,"items",items);var acc=t.GetMethod("Accept",F);var draw=t.GetMethod("Present",F);
        Age(t,.04);draw.Invoke(owner,null);
        float regular=roots[3].transform.position.x;
        acc.Invoke(owner,new object[]{3,new Vector3(.24f,515,0),Quaternion.identity,0,0,false,1002UL});
        float control=Get<Vector3>(items.GetValue(3),"Offset").x;
        Check(Mathf.Abs(regular-.24f)<.001f&&Mathf.Abs(control)<.001f,"normal cadence adds lag");
        Line("40ms regular cadence at 6m/s, x="+regular.ToString("F5")+"m, correction="+control.ToString("F5")+"m");
        Age(t,.14);draw.Invoke(owner,null);
        for(int i=0;i<3;i++) {
            float seen=roots[i].transform.position.x;
            acc.Invoke(owner,new object[]{i,new Vector3(.24f,500+i*5,0),Quaternion.identity,0,0,true,1002UL});
            float corr=Get<Vector3>(items.GetValue(i),"Offset").x;
            Line(names[i]+" 140ms stale, before stop x="+seen.ToString("F5")+"m, correction="+corr.ToString("F5")+"m");
            Check(Mathf.Abs(corr-(baseline?.60f:.17143f))<.001f&&Mathf.Abs(seen-(baseline?.84f:.41143f))<.001f,"stale sample");
        }
        var prev=new Vector3(.12f,520,0);Set(items.GetValue(4),"Shown",prev);roots[4].transform.position=prev;
        acc.Invoke(owner,new object[]{4,new Vector3(.24f,520,0),Quaternion.identity,0,0,true,1002UL});
        float batched=Get<Vector3>(items.GetValue(4),"Offset").x;
        Check(Mathf.Abs(batched-(baseline?.60f:-.12f))<.001f,"undrawn pose overshoot");
        Line("Stop between renders, last drawn x=0.12m, correction="+batched.ToString("F5")+"m");
        var start=Time.unscaledTime;
        while(Time.unscaledTime-start<.1f){yield return null;draw.Invoke(owner,null);}
        float err=roots[0].transform.position.x-.24f;
        Line("Residual after "+(1000*(Time.unscaledTime-start)).ToString("F1")+"ms = "+(100*err).ToString("F2")+"cm");
        Check(Mathf.Abs(err)<=(baseline?.223f:.011f),"rest convergence");
        Line("PASS");passed=true;
    }
    IEnumerator Start() {
        var routine=Run();
        for(;;) {bool next;try {next=routine.MoveNext();}catch(Exception e){Line("FAIL "+e);break;} if(!next)break;yield return routine.Current;}
        done=true;Application.Quit(passed?0:1);
    }
}
