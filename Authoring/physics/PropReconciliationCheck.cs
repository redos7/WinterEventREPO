// BepInEx test plugin for a separate, offline game installation. The shipping mod has no dependency on this fixture.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using Newtonsoft.Json.Linq;
using UnityEngine;

[BepInPlugin("starlight.test.prop-reconciliation", "Prop reconciliation tests", "1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed partial class PropReconciliationCheck : BaseUnityPlugin
{
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static readonly Vector3 StartPosition = new Vector3(0,400,0);
    readonly List<string> output = new List<string>();
    Type propsType;
    MonoBehaviour owner;
    object item, hand;
    bool done;

    static object Read(object o,string field) => o.GetType().GetField(field,Members).GetValue(o);
    static void Set(object o,string field,object value) => o.GetType().GetField(field,Members).SetValue(o,value);
    static object Call(object o,string method,params object[] args) => o.GetType().GetMethod(method,Members).Invoke(o,args);
    void Static(string method,params object[] args) => propsType.GetMethod(method,Members).Invoke(null,args);
    int Compared => (int)Read(hand,"compared");
    int Corrected => (int)Read(hand,"corrected");
    int Index => (int)Read(hand,"Index");
    float X => ((Vector3)Read(hand,"p")).x;
    float Speed => ((Vector3)Read(hand,"v")).x;
    float Spin => ((Vector3)Read(hand,"w")).y;
    static void Require(bool ok,string description) { if(!ok)throw new Exception(description); }

    void Fresh()
    {
        owner=(MonoBehaviour)new GameObject("Isolated native props").AddComponent(propsType);
        owner.enabled=false;
        var itemType=propsType.GetNestedType("Item",Members);
        item=Activator.CreateInstance(itemType,true);
        var items=Array.CreateInstance(itemType,1);items.SetValue(item,0);Set(owner,"items",items);
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.transform.SetParent(owner.transform);go.transform.position=StartPosition;
        Set(item,"Root",go);Set(item,"Collider",go.GetComponent<Collider>());Set(item,"Kind","gift");Set(item,"Type","box");
        Set(item,"Mass",1f);Set(item,"Size",Vector3.one);Set(item,"Placed",true);Set(item,"Tick",99UL);Set(item,"ToPosition",StartPosition);
        hand=Read(owner,"hand");
        Call(hand,"Begin",owner,item,0,StartPosition,StartPosition,Quaternion.identity,Vector3.right*5,Vector3.zero);
        // Start in predicted free flight. Input seq 17 corresponds to step 0 and seq 18 to step 1.
        Set(hand,"held",false);
        Step(17);Step(18);
    }
    void Step(uint seq){Call(hand,"Sent",seq,(int)Read(hand,"k"));Call(hand,"Advance",owner,.02001f);}
    void Ack(ulong tick,uint seq)=>Static("Acked",tick,seq);
    void Pose(ulong tick,float x,byte flags=0,ushort holder=0)
    {
        using(var m=new MemoryStream())using(var w=new BinaryWriter(m))
        {
            w.Write(0x3130504eu);w.Write(5UL);w.Write(tick);w.Write((byte)1);w.Write((byte)1);
            w.Write((byte)0);w.Write(flags);w.Write(holder);w.Write(x);w.Write(StartPosition.y);w.Write(0f);
            w.Write((short)0);w.Write((short)0);w.Write((short)0);w.Write((short)32767);
            Static("Observe",m.ToArray(),5UL);
        }
    }
    void Exact(ulong tick,uint seq,float x,float vx,float wy=0,int flags=0,int holder=0,int id=0)
    {
        var motion=new JArray(id,x,StartPosition.y,0,0,0,0,1,vx,0,0,0,wy,0,holder,flags);
        Static("OwnerFrame",tick,seq,motion);
    }
    void Run(string scenario,Action test)
    {
        Fresh();
        try{test();output.Add("PASS "+scenario+" (comparisons="+Compared+", corrections="+Corrected+", x="+X.ToString("F3")+", vx="+Speed.ToString("F3")+")");}
        finally{UnityEngine.Object.DestroyImmediate(owner.gameObject);}
    }
    void Ahead(int lead,bool exact)
    {
        for(uint seq=19;seq<=25;seq++)Step(seq);
        Func<ulong,float> x=t=>-.04f*(t-99);
        for(ulong t=100;t<100UL+(ulong)lead;t++)Pose(t,x(t));
        for(ulong t=100;t<106;t++)
        {
            ulong newest=t+(ulong)lead;Pose(newest,x(newest));
            if(exact)Exact(t,(uint)(t-83),x(t),-3,2);else Ack(t,(uint)(t-83));
            Require(Compared==(int)t-99,"lost a match with a steady offset at tick "+t);
            Require((ulong)Read(item,"Tick")==newest&&Math.Abs(((Vector3)Read(item,"ToPosition")).x-x(newest))<.0001f,"historical correction rewound the world base");
            if(exact)Require(Speed< -2.9f&&Spin>1.9f,"historical owner velocities lost");
        }
        if(!exact)Require(Speed< -1.9f,"compatible pose velocities were not restored");
    }
    void Tests()
    {
        ContactTests();
        Run("NP01 after ACK",()=>{Ack(100,17);Pose(100,.60f);Require(Compared==1&&Math.Abs(X-.70f)<.01f,"legacy correction");});
        Run("NP01 before ACK and duplicate after ACK",()=>{Pose(100,.60f);Require(Compared==0,"premature comparison");Ack(100,17);Pose(100,.60f);Ack(100,17);Require(Compared==1&&Math.Abs(X-.70f)<.01f,"late ACK");});
        Run("missing ACK and stale ACK after a newer match",()=>{Pose(100,.60f);Ack(101,18);Pose(101,.70f);Ack(100,17);Require(Compared==1&&Math.Abs(X-.70f)<.01f,"rewound to stale pose");});
        Run("missing prop event and changed velocity only",()=>{Exact(100,17,.10f,-5,2);Require(Compared==1&&Corrected==1&&Speed< -4.9f&&Spin>1.9f&&Math.Abs(X)<.01f,"missing exact velocity");});
        Run("coarse then exact and same-tick duplicates",()=>{Pose(100,.10f);Exact(100,17,.10f,-5);Exact(100,17,.10f,-5);Pose(100,.10f);Require(Compared==1&&Corrected==1&&Speed< -4.9f,"coarse pose masked owner velocity");});
        Run("exact then coarse and stale owner frame",()=>{Exact(101,18,-.20f,-5);Pose(101,.40f);Exact(100,17,.60f,5);Require(Compared==1&&Math.Abs(X+.20f)<.001f&&Speed< -4.9f,"older pose overwrote owner");});
        Run("newest input arriving before its local step",()=>{Call(hand,"Sent",19u,(int)Read(hand,"k"));Exact(102,19,-.30f,-5);Require(Compared==0,"compared before local step");Call(hand,"Advance",owner,.02001f);Require(Compared==1&&Speed< -4.9f,"pending correction lost");});
        Run("legacy reversal after two consistent intervals",()=>{Step(19);Step(20);Step(21);Ack(100,17);Pose(100,-.10f);Ack(101,18);Pose(101,-.20f);Ack(102,19);Pose(102,-.30f);float x=X;Step(22);Require(X<x-.09f&&Math.Abs(x+.50f)<.015f,"continued past deflection");});
        Run("single large displacement is not a velocity",()=>{Ack(100,17);Pose(100,.60f);Require(Speed>4.9f&&Speed<5.1f,"turned one position error into a 30 m/s launch");});
        Run("legacy gaps cannot become a velocity",()=>{Ack(120,17);Pose(120,.60f);Require(Speed>4.9f&&Speed<5.1f,"long gap treated as velocity");});
        foreach(int lead in new[]{1,2})foreach(bool exact in new[]{false,true})
            Run("six consecutive matches while NP01 leads by "+lead+" tick(s), "+(exact?"owner frame":"legacy"),()=>Ahead(lead,exact));
        Run("late owner frame cannot resurrect a pre-sleep phase",()=>{Pose(100,.10f);Pose(101,.20f,1);Exact(100,17,-.20f,-5);Require(Compared==0&&Index==0&&(bool)Read(item,"Asleep"),"resurrected old flight");Ack(101,18);Require(Index<0,"current sleeping phase lost");});
        Run("late result after another player took ownership",()=>{Pose(100,.10f);Pose(101,.20f,2,15);Exact(100,17,.10f,-5);Require(Index<0&&Compared==0&&(int)Read(item,"Holder")==15,"resurrected lost hand");});
        Run("warp and late ACK",()=>{Pose(100,15f);Ack(100,17);Require(Index<0&&Compared==0,"replayed across map warp");});
        Run("other player takes prop",()=>{Pose(100,.10f,2,15);Ack(100,17);Require(Index<0&&Compared==0,"replayed another holder");});
        Run("server puts loose prop to sleep",()=>{Exact(100,17,.10f,0,0,1);Require(Index<0,"kept predicting a sleeping body");});
        Run("invalid exact velocity does not poison predictor",()=>{Exact(100,17,.10f,float.NaN);Require(Compared==0,"accepted invalid data");Pose(100,.60f);Require(Compared==1&&Math.Abs(X-.70f)<.01f,"legacy fallback after invalid frame");});
        Run("wrong owner index is ignored",()=>{Exact(100,17,.60f,-5,0,0,0,1);Require(Compared==0&&Math.Abs(X-.20f)<.01f,"wrong object corrected");});
        Run("lost ACKs across several new poses abandon loose prediction",()=>{for(ulong i=100;i<=112;i+=2)Pose(i,.20f);Require(Compared==0&&Index<0,"unbounded unmatched flight");});
    }
    void Awake(){Application.wantsToQuit+=()=>done;}
    IEnumerator Start()
    {
        for(int i=0;i<120;i++)yield return null;
        try{propsType=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly.GetType("StarlightCabaret.NativeProps");output.Add("Unity "+Application.unityVersion+" / "+propsType.Assembly.GetName());Tests();if(File.Exists("hand-impact.jsonl"))RecordedThrow();output.Add("PASS");}
        catch(Exception e){output.Add("FAIL "+e);}
        File.WriteAllLines("PropReconciliationResults.txt",output);done=true;Application.Quit(output[output.Count-1]=="PASS"?0:1);
    }
}
