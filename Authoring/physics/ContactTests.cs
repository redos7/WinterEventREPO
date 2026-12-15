using System;
using System.Collections;
using UnityEngine;

public sealed partial class PropReconciliationCheck
{
    void ThinWall(float x)
    {
        ((GameObject)Read(item,"Root")).transform.localScale=Vector3.one*.1f;
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetParent(owner.transform);
        wall.transform.position=StartPosition+Vector3.right*x;
        wall.transform.localScale=new Vector3(.02f,2,2);
        Physics.SyncTransforms();
        Call(hand,"Begin",owner,item,0,StartPosition,StartPosition,Quaternion.identity,Vector3.right*14,Vector3.zero);
        Set(hand,"held",false);
        Call(hand,"Advance",owner,.035f);
    }
    void ContactTests()
    {
        Run("hinge ignores camera torque and swings under gravity about its pin",()=>
        {
            var hinge=Activator.CreateInstance(propsType.GetNestedType("Hinge",Members),true);
            Set(hinge,"HomeP",StartPosition);Set(hinge,"HomeQ",Quaternion.identity);
            Set(hinge,"Min",-2f);Set(hinge,"Max",2f);Set(hinge,"At",StartPosition);Set(hinge,"Axis",Vector3.up);
            Set(item,"Pin",hinge);
            Call(hand,"Begin",owner,item,0,StartPosition,StartPosition,Quaternion.identity,Vector3.zero,Vector3.zero);
            Call(hand,"Target",StartPosition,Quaternion.Euler(0,90,0));Step(19);
            Require(Math.Abs(Spin)<.0001f,"camera twisted an upright hinge");
            Set(hand,"held",false);Set(hinge,"At",StartPosition-Vector3.right);Set(hinge,"Axis",Vector3.forward);
            Step(20);
            float expected=-9.81f*.02f/(1+1f/6);
            Require(Math.Abs(((Vector3)Read(hand,"w")).z-expected)<.0001f,"wrong gravitational torque");
        });
        Run("impact uses both materials and the bounce threshold",()=>
        {
            Set(item,"Restitution",.4f);
            var surface=Activator.CreateInstance(item.GetType(),true);
            Set(surface,"Restitution",.2f);
            var c=(Collider)Read(item,"Collider");
            ((IDictionary)Read(owner,"byCollider")).Add(c,surface);
            foreach(float speed in new[]{1f,10f})
            {
                object[] args={item,c,StartPosition,Vector3.up,Vector3.down*speed};
                Call(owner,"Respond",args);
                Require(Math.Abs(((Vector3)args[4]).y-(speed>2?3:0))<.0001f,"incorrect rebound");
            }
        });
        Run("no launch from held footing on the first tick after an owner frame",()=>
        {
            var type=propsType.Assembly.GetType("StarlightCabaret.NativeMotionPrediction");
            int wire=(int)type.GetField("Wire",Members).GetRawConstantValue();
            foreach(bool ticked in new[]{true,false})
            foreach(bool supported in new[]{true,false})
            {
                var prediction=Activator.CreateInstance(type,Members,null,new object[]{null},null);
                Set(prediction,"Stock2",true);Set(prediction,"Ticked",ticked);
                var motor=new float[wire+(ticked?2:0)];
                motor[wire-10]=1;motor[wire-9]=.1f;
                if(ticked)motor[wire+1]=1;
                Call(prediction,"Authoritative",1,StartPosition+Vector3.up*1.35f,Vector3.zero,false,(ushort)1,false,1UL,motor,null,supported);
                Set(prediction,"jumpBuffer",.25f);
                Call(prediction,"TickStart",Vector2.zero,0f,false);
                Require((((Vector3)Read(prediction,"Velocity")).y>1)==supported,"incorrect jump after ACK");
            }
        });
        Run("jump into low headroom stops within the takeoff step",()=>
        {
            // The gift is the floor. Leave 6 cm of clearance over the standing capsule.
            var roof=GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.SetParent(owner.transform);
            roof.transform.localScale=new Vector3(2,.1f,2);
            roof.transform.position=StartPosition+Vector3.up*2.31f;
            Physics.SyncTransforms();
            var type=propsType.Assembly.GetType("StarlightCabaret.NativeMotionPrediction");
            foreach(float depth in new[]{0f,.025f})
            {
                var prediction=Activator.CreateInstance(type,Members,null,new object[]{null},null);
                Set(prediction,"Stock2",true);
                Set(prediction,"Position",StartPosition+Vector3.up*(1.35f-depth));
                Set(prediction,"Velocity",Vector3.up*8);
                Call(prediction,"FloorContact");
                Call(prediction,"TickMove",.01f);Call(prediction,"TickMove",.01f);Call(prediction,"TickEnd");
                float rise=((Vector3)Read(prediction,"Position")).y-StartPosition.y-1.35f;
                Require(rise>.045f&&rise<=.061f&&((Vector3)Read(prediction,"Velocity")).y<=0,"ceiling missed, rise="+rise);
            }
        });
        Run("rendering a partial step before a thin wall",()=>
        {
            ThinWall(.4f);
            object[] pose={item,null,null};Call(owner,"Base",pose);
            Require(((Vector3)pose[1]).x<=.341f&&Speed>13,"visual pose crossed wall or changed simulation");
        });
        Run("first step through a thin wall",()=>
        {
            ThinWall(.14f);
            Require(X>0&&X<=.081f&&Speed<=0,"box crossed the wall or kept going");
            object[] pose={null,null};Call(hand,"Pose",pose);
            Require(((Vector3)pose[0]).x<=.081f,"render extrapolation crossed the wall");
        });
        Run("throw begins touching a wall",()=>
        {
            ThinWall(.06f);
            Require(X<=.001f&&Speed<=0,"initial contact was discarded");
        });
        Run("sliding fast over a floor retains tangential travel",()=>
        {
            ((GameObject)Read(item,"Root")).transform.localScale=Vector3.one*.1f;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(owner.transform);
            floor.transform.position=StartPosition-Vector3.up*.551f;
            floor.transform.localScale=new Vector3(3,1,3);
            Physics.SyncTransforms();
            Call(hand,"Begin",owner,item,0,StartPosition,StartPosition,Quaternion.identity,Vector3.right*14,Vector3.zero);
            Set(hand,"held",false);Step(19);
            Require(X>.27f&&Speed>13,"grazing contact stopped the slide");
        });
        Run("spin limited before integrating the turn",()=>
        {
            Set(hand,"w",Vector3.up*30);
            Step(19);
            float angle=Quaternion.Angle(Quaternion.identity,(Quaternion)Read(hand,"q"));
            Require(Math.Abs(Spin-20)<.001f&&Math.Abs(angle-20*.02f*Mathf.Rad2Deg)<.01f,"spin limit applied too late");
        });
        Run("loose, held and falling footing",()=>
        {
            var c=(Collider)Read(item,"Collider");
            ((IDictionary)Read(owner,"byCollider")).Add(c,item);
            bool CanJump()=>(bool)propsType.GetMethod("SupportsJump",Members).Invoke(null,new object[]{c});
            Require(CanJump(),"resting prop rejected");
            Set(item,"Holders",1);
            Require(!CanJump(),"held prop counted as support");
            Set(item,"Holders",0);Set(item,"Velocity",Vector3.down*3);
            Require(!CanJump(),"falling prop counted as support");
        });
        Run("a pushable box above a crawler blocks standing",()=>
        {
            var c=(Collider)Read(item,"Collider");
            ((IDictionary)Read(owner,"byCollider")).Add(c,item);
            Set(item,"Pushable",true);
            var type=propsType.Assembly.GetType("StarlightCabaret.NativeMotionPrediction");
            var prediction=Activator.CreateInstance(type,Members,null,new object[]{null},null);
            Set(prediction,"Low",true);Set(prediction,"Stock2",true);
            var feet=StartPosition-Vector3.up*1.25f;
            Physics.SyncTransforms();
            Require((bool)Call(prediction,"HeadroomBlocked",feet),"stood inside a box");
            Require(!(bool)Call(prediction,"HeadroomBlocked",feet+Vector3.right*2),"open ground blocked");
        });
    }
}
