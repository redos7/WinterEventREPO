using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

public sealed partial class PropReconciliationCheck
{
    sealed class Flight
    {
        internal ulong Tick;
        internal uint Ack;
        internal JArray Body,Common;
        internal Vector3 Position=>Vec(Body,1);
        internal Quaternion Rotation=>new Quaternion((float)Body[4],(float)Body[5],(float)Body[6],(float)Body[7]).normalized;
        internal Vector3 Velocity=>Vec(Body,8);
        internal Vector3 Angular=>Vec(Body,11);
        internal int Index=>(int)Body[0];
        internal int Holder=>(int)Body[14];
        internal Flight(JObject row){Tick=(ulong)row["tick"];Ack=(uint)row["ack"];Body=(JArray)row["hand_prop"];Common=(JArray)row["props_entry"];}
        static Vector3 Vec(JArray x,int i)=>new Vector3((float)x[i],(float)x[i+1],(float)x[i+2]);
    }
    void BuildCup(Flight first)
    {
        owner=(MonoBehaviour)new GameObject("Recorded cocoa flight").AddComponent(propsType);owner.enabled=false;
        var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.SetParent(owner.transform);
        floor.transform.position=new Vector3(0,-.13f,-68);floor.transform.localScale=new Vector3(15,.26f,15);
        var root=new GameObject("Recorded cocoa");root.transform.SetParent(owner.transform);root.transform.SetPositionAndRotation(first.Position,first.Rotation);
        var visual=GameObject.CreatePrimitive(PrimitiveType.Cylinder);visual.transform.SetParent(root.transform,false);
        visual.transform.localScale=new Vector3(.128f,.08f,.128f);
        UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
        var collider=visual.AddComponent<MeshCollider>();collider.sharedMesh=visual.GetComponent<MeshFilter>().sharedMesh;collider.convex=true;
        // Leave the original 131-slot table and cup index intact, including the NP01 world-size byte.
        var type=propsType.GetNestedType("Item",Members);
        var props=Array.CreateInstance(type,131);
        for(int i=0;i<props.Length;i++)props.SetValue(Activator.CreateInstance(type,true),i);
        item=props.GetValue(first.Index);Set(owner,"items",props);
        Set(item,"Root",root);Set(item,"Collider",collider);Set(item,"Kind","drink_cocoa");Set(item,"Type","cylinder");Set(item,"Size",new Vector3(.128f,.16f,.128f));Set(item,"Mass",.30f);
        Set(item,"Placed",true);Set(item,"Tick",first.Tick);Set(item,"ToPosition",first.Position);Set(item,"ToRotation",first.Rotation);
        hand=Read(owner,"hand");Call(hand,"Begin",owner,item,first.Index,first.Position,first.Position,first.Rotation,first.Velocity,first.Angular);Set(hand,"held",false);
        Physics.SyncTransforms();
    }
    void RecordedPose(Flight f)
    {
        using(var m=new MemoryStream())using(var w=new BinaryWriter(m))
        {
            w.Write(0x3130504eu);w.Write(5UL);w.Write(f.Tick);w.Write((byte)131);w.Write((byte)1);
            w.Write((byte)f.Index);w.Write((byte)f.Common[8]);w.Write((ushort)(int)f.Common[7]);
            for(int i=0;i<3;i++)w.Write((float)f.Common[i]);
            for(int i=3;i<7;i++)w.Write((short)Math.Round(Math.Max(-1,Math.Min(1,(double)f.Common[i]))*32767,MidpointRounding.AwayFromZero));
            Static("Observe",m.ToArray(),5UL);
        }
    }
    struct ImpactError{internal float At,After,Spin;}
    ImpactError FlightRun(List<Flight> rows,int first,int impact,bool exact)
    {
        BuildCup(rows[first]);
        try
        {
            var result=new ImpactError();
            for(int i=first+1;i<=impact+2;i++)
            {
                var f=rows[i];
                // Only the recorded inputs' sequences are used here. A released prop has no further grab input.
                Step(f.Ack);
                if(i<=impact)
                {
                    if(exact)Static("OwnerFrame",f.Tick,f.Ack,f.Body);
                    else{Ack(f.Tick,f.Ack);RecordedPose(f);}
                }
                if(i==impact)
                {
                    var vel=(Vector3)Read(hand,"v");var spin=(Vector3)Read(hand,"w");
                    result.At=(vel-f.Velocity).magnitude;result.Spin=(spin-f.Angular).magnitude;
                    output.Add((exact?"owner 186":"pose-only ACK+NP01")+" tick "+f.Tick+" cup "+f.Index+" predicted v="+vel.ToString("F3")+" target="+f.Velocity.ToString("F3")+" angular="+spin.ToString("F3")+" target="+f.Angular.ToString("F3"));
                }
                if(i==impact+2)result.After=((Vector3)Read(hand,"p")-f.Position).magnitude;
                Require(Index==f.Index,"prediction lost the recorded cup");
            }
            output.Add((exact?"owner 186":"pose-only ACK+NP01")+" velocity error at impact="+result.At.ToString("F4")+" m/s, angular error="+result.Spin.ToString("F4")+" rad/s, position error 40ms later="+result.After.ToString("F4")+" m");
            return result;
        }
        finally{UnityEngine.Object.DestroyImmediate(owner.gameObject);}
    }
    void RecordedThrow()
    {
        var rows=File.ReadAllLines("hand-impact.jsonl").Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>new Flight(JObject.Parse(x))).ToList();
        int first=rows.FindIndex(x=>x.Holder==0);
        Require(first>0&&rows[first-1].Holder==1&&rows[first].Index==83,"fixture is not the recorded cocoa release");
        int impact=-1;
        for(int i=first+1;i<rows.Count-2;i++)if(rows[i-1].Velocity.y< -1&&rows[i].Velocity.y>=0){impact=i;break;}
        Require(impact>first,"recorded impact missing");
        for(int i=first+1;i<=impact+2;i++)Require(rows[i].Tick==rows[i-1].Tick+1&&rows[i].Ack!=rows[i-1].Ack,"expected contiguous ticks with distinct ACKs");
        output.Add("Recorded cocoa throw starts at "+rows[first].Tick+", impact at "+rows[impact].Tick+", initial velocity="+rows[first].Velocity.ToString("F3"));
        var old=FlightRun(rows,first,impact,false);var corrected=FlightRun(rows,first,impact,true);
        Require(corrected.At<.001f&&corrected.Spin<.001f&&old.At>1&&old.Spin>5,"impact velocity not restored by owner frame");
        Require(corrected.After<old.After,"owner state did not reduce position error after impact");
        output.Add("PASS recorded native-world throw, same floor and inputs, no NP01 on owner path");
    }
}
