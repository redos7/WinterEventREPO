// Companion to StockSlotPlayerCheck.cs. Exercises the same NativeProps.Build/Accept/FixedUpdate path as drinks.
using System;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;

public sealed partial class StockSlotPlayerCheck
{
    void CheckPhysics(Assembly asm, MonoBehaviour shop, GameObject root)
    {
        Type T(string name)=>asm.GetType("StarlightCabaret."+name,true);
        var type=T("NativeProps");
        object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,F).Invoke(obj,args);
        var physics=(MonoBehaviour)root.AddComponent(type);physics.enabled=false;
        var art=Activator.CreateInstance(T("FestiveItemArt"),F,null,new object[]{root.transform,null,null,null},null);
        shop.GetType().GetField("art",F).SetValue(shop,art);
        var defs=new JArray();
        string[] names={"popper","sparkler","confetti","marshmallow"};
        for(int i=0;i<4;i++)defs.Add(new JObject{["kind"]="festive_"+names[i],["shape"]=new JObject{
            ["type"]="box",["size"]=new JArray(.12f,.28f,.08f)},["mass"]=.3f,["pushable"]=true});
        Call(physics,"Build",defs.ToString());
        GameObject Body(int i)=>(GameObject)root.transform.Find("Native prop "+i+" • festive_"+names[i]).gameObject;
        Transform Model(int i)=>(Transform)Call(shop,"PhysicalFestiveModel",i);
        void Draw(){Call(physics,"FixedUpdate");Call(shop,"PhysicalFrame",snapshot);Physics.SyncTransforms();}
        void Pose(int i,Vector3 at,ulong tick)=>Call(physics,"Accept",i,at,Quaternion.identity,0,0,true,tick);
        Items();
        for(int i=0;i<4;i++)Pose(i,new Vector3(i,455,0),20);
        Draw();
        for(int i=0;i<4;i++)Need(!Body(i).activeSelf,"reserved prop inactive "+i);

        Items(Unit(0,0,0,-1), Unit(1,1,0,-1), Unit(2,2,0,-1), Unit(3,3,0,-1));Draw();
        for(int i=0;i<4;i++)
        {
            var body=Body(i);var m=Model(i);
            var collider=body.GetComponentInChildren<Collider>();
            Need(m&&body.activeInHierarchy&&m.parent==body.transform&&m.GetComponent<MeshFilter>().sharedMesh.vertexCount>100,"physical model "+i);
            Need(body.GetComponent<Rigidbody>().isKinematic&&body.GetComponent<PhysGrabObject>()&&
                collider&&collider.attachedRigidbody==body.GetComponent<Rigidbody>()&&collider.GetComponent<PhysGrabObjectCollider>()&&
                collider.gameObject.layer==LayerMask.NameToLayer("PhysGrabObject"),"stock grabber collider "+i);
            Ray ray=new Ray(body.transform.position+Vector3.forward,Vector3.back);
            Need(collider.Raycast(ray,out var hit,2f)&&hit.collider==collider,"ray hits physical item "+i);
            Need(!collider.GetComponent<Renderer>().enabled&&m.GetComponent<Renderer>().enabled,"visible model replaces collider mesh "+i);
        }
        Items(Unit(0,0,1,0),Unit(1,1,2,1));Draw();
        for(int i=0;i<4;i++)
        {
            var b=Body(i);var col=b.GetComponentInChildren<Collider>(true);
            Need(!b.activeSelf&&!b.activeInHierarchy,"parked body disabled "+i);
            Need(!Model(i),"parked item has no visible model "+i);
            // GetComponentInChildren can still find an enabled child on a deactivated root.
            // The player's actual raycast must no longer hit that collider.
            Need(col&&!col.gameObject.activeInHierarchy,"parked collider inactive "+i);
            Need(!Physics.Raycast(b.transform.position+Vector3.forward,Vector3.back,out var hit,2f,
                    LayerMask.GetMask("PhysGrabObject"),QueryTriggerInteraction.Ignore)||hit.collider!=col,
                "stock ray misses parked prop "+i);
        }
        var taken=Unit(0,0,0,-1);taken["world_tick"]=24;Items(taken);Draw();
        Need(!Body(0).activeSelf&&!Model(0),"take metadata does not awaken collider at old pose");
        var where=new Vector3(8,455,0); Pose(0,where,24);
        Pose(0,where+Vector3.up*6,22);Draw();
        Need(Model(0)&&Model(0).parent==Body(0).transform&&Vector3.Distance(Body(0).transform.position,where)<.001f,"take uses newest pose");
        Items();Draw();Need(!Body(0).activeSelf&&!Model(0),"consumption clears physical view");
    }
}
