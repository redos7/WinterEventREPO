using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Speculative presentation ONLY. The authoritative position/capsule remains in Rust.
    // Reconcile every acknowledged motion frame, then replay only unacknowledged input.
    internal sealed class NativeMotionPrediction
    {
        struct Sample { internal uint Seq; internal Vector2 Move; internal float Dt,End,Vertical; internal bool Jump,Crouch,Sprint,Fly; }
        internal delegate bool CollisionQuery(Vector3 center,float half,Vector3 delta,out RaycastHit hit);
        readonly CollisionQuery query;
        internal NativeMotionPrediction(CollisionQuery query=null){this.query=query;}
        readonly List<Sample> history=new List<Sample>(1024);
        readonly RaycastHit[] hits=new RaycastHit[24];
        internal Vector3 Position,Velocity;
        internal bool Crouched,Ready;
        internal float SprintProgress => motor.Sprint;
        internal Vector3 FlightMin=new Vector3(-100,.9f,-200),FlightMax=new Vector3(100,65,100);
        internal bool StockMotor; readonly NativeMovementMotor motor=new NativeMovementMotor();
        Vector3 correction,correctionVelocity;
        float elapsed,consumedTime;uint lastAck;ulong lastTick;bool hasAck;
        // Rendering continuity is separate from the corrected simulation. Do not
        // snap the camera on each30/20Hz ACK or smooth the player's own input.
        internal Vector3 VisualPosition => Position+correction;
        uint highestSent;
        int actor;
        internal void Reset(){history.Clear();motor.Reset();Ready=false;highestSent=0;correction=correctionVelocity=Vector3.zero;elapsed=consumedTime=0;hasAck=false;lastTick=0;}
        bool Own(Collider c)
        {
            var pc=PlayerController.instance;var avatar=PlayerAvatar.instance;
            return !c||c.isTrigger||(pc&&(c==pc.col||c.transform.IsChildOf(pc.transform)))||(avatar&&c.transform.IsChildOf(avatar.transform));
        }
        bool Cast(Vector3 center,float half,Vector3 movement,out RaycastHit closest)
        {
            if(query!=null)return query(center,half,movement,out closest);
            closest=default;float distance=movement.magnitude;if(distance<.00001f)return false;var direction=movement/distance;
            int count=Physics.CapsuleCastNonAlloc(center+Vector3.up*half,center-Vector3.up*half,.29f,direction,hits,distance+.015f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;
            for(int i=0;i<count;i++)if(!Own(hits[i].collider)&&!NativeProps.Yields(hits[i].collider,hits[i].normal)&&Vector3.Dot(hits[i].normal,direction)<-.0001f&&hits[i].distance<best){best=hits[i].distance;closest=hits[i];}
            return best<float.PositiveInfinity;
        }
        void Step(Sample s)
        {
            if(s.Fly){Crouched=false;Velocity=Vector3.ClampMagnitude(new Vector3(s.Move.x,s.Vertical,s.Move.y),1)*6;Position+=Velocity*s.Dt;Position=new Vector3(Mathf.Clamp(Position.x,FlightMin.x,FlightMax.x),Mathf.Clamp(Position.y,FlightMin.y,FlightMax.y),Mathf.Clamp(Position.z,FlightMin.z,FlightMax.z));return;}
            if(s.Crouch!=Crouched)
            {
                // Check only the newly occupied head space when expanding, not the floor.
                bool blocked=!s.Crouch&&Cast(Position+Vector3.up*.20f,0f,Vector3.up*.7f,out _);
                if(!blocked){Position+=Vector3.up*(s.Crouch?-.35f:.35f);Crouched=s.Crouch;}
            }
            float half=Crouched?.20f:.55f;
            bool grounded=Cast(Position,half,Vector3.down*.10f,out var floor)&&floor.normal.y>.5f;
            float speed=Crouched?1f:s.Sprint?5f:3f;
            Vector2 displacement=Vector2.zero;
            if(StockMotor){displacement=motor.Advance(s.Move,Crouched,s.Sprint,s.Dt);Velocity.x=motor.Speed.x;Velocity.z=motor.Speed.y;}
            else {Velocity.x=s.Move.x*speed;Velocity.z=s.Move.y*speed;}
            Velocity.y=grounded&&Velocity.y<=0?0:Velocity.y-9.81f*s.Dt;
            if(s.Jump&&grounded)Velocity.y=5f;
            var remaining=Velocity*s.Dt;
            if(StockMotor){remaining.x=displacement.x;remaining.z=displacement.y;}
            for(int attempt=0;attempt<3&&remaining.sqrMagnitude>.0000001f;attempt++)
            {
                if(!Cast(Position,half,remaining,out var hit)){Position+=remaining;break;}
                float distance=remaining.magnitude;float allowed=Mathf.Max(0,hit.distance-.015f);
                Position+=remaining/distance*Mathf.Min(distance,allowed);
                remaining=Vector3.ProjectOnPlane(remaining*(1-Mathf.Min(1,allowed/distance)),hit.normal);
                Velocity=Vector3.ProjectOnPlane(Velocity,hit.normal);
            }
        }
        internal void Advance(uint seq,Vector2 move,float dt,bool jump,bool crouch,bool sprint,bool fly=false,float vertical=0)
        {
            if(!Ready)return;
            highestSent=seq;
            var sample=new Sample{Seq=seq,Move=Vector2.ClampMagnitude(move,1),Dt=Mathf.Clamp(dt,0,.25f),Jump=jump,Crouch=crouch,Sprint=sprint,Fly=fly,Vertical=vertical};
            elapsed+=sample.Dt;sample.End=elapsed;
            if(history.Count>=1024)history.RemoveAt(0);
            history.Add(sample);Integrate(sample);
            // Critically damped error spring preserves both position AND velocity
            // at an ACK. An exponential offset preserves only position: each packet
            // instantly changes its derivative, visibly pumping walking speed.
            float decay=Mathf.Exp(-12f*sample.Dt);
            var change=(correctionVelocity+12f*correction)*sample.Dt;
            correction=(correction+change)*decay;
            correctionVelocity=(correctionVelocity-12f*change)*decay;
        }
        void Integrate(Sample sample)
        {
            // Same collision/gravity resolution at30/60/144FPS, including long frames.
            int steps=Math.Max(1,(int)Math.Ceiling(sample.Dt/(1f/120)));
            sample.Dt/=steps;
            for(int i=0;i<steps;i++){Step(sample);sample.Jump=false;}
        }
        internal void Authoritative(int player,Vector3 position,Vector3 velocity,bool crouch,ushort ack,bool seated,ulong tick=0,float[] motorState=null)
        {
            bool reset=!Ready||player!=actor;var visible=VisualPosition;var visibleVelocity=Velocity+correctionVelocity;
            if(reset){history.Clear();actor=player;Ready=true;}
            // Expand the low16 sequence inside the bounded <1024-input history window.
            uint expanded=(highestSent&0xffff0000u)|ack;
            if(expanded>highestSent&&expanded-highestSent>32768u)expanded-=65536u;
            if(highestSent>expanded&&highestSent-expanded>32768u)expanded+=65536u;
            // A sequence identifies ONE render input sample, not every frame until
            // the next30Hz packet. A repeated ACK still advances server simulation.
            float through=consumedTime;
            foreach(var sample in history)if(sample.Seq<=expanded)through=Mathf.Max(through,sample.End);
            if(hasAck&&expanded==lastAck&&tick>lastTick)through=Mathf.Max(through,consumedTime+Mathf.Min(.3f,(tick-lastTick)/30f));
            consumedTime=Mathf.Min(elapsed,through);lastAck=expanded;lastTick=tick;hasAck=true;
            history.RemoveAll(s=>s.End<=consumedTime);
            Position=position;Velocity=velocity;Crouched=crouch;
            if(StockMotor&&motorState!=null)motor.Load(motorState);
            if(seated){motor.Reset();history.Clear();correction=correctionVelocity=Vector3.zero;consumedTime=elapsed;return;}
            foreach(var pending in history){var sample=pending;sample.Dt=Mathf.Min(sample.Dt,sample.End-consumedTime);Integrate(sample);}
            var error=visible-Position;
            bool snap=reset||error.sqrMagnitude>2.25f;
            correction=snap?Vector3.zero:error;
            correctionVelocity=snap?Vector3.zero:visibleVelocity-Velocity;
        }
    }
}
