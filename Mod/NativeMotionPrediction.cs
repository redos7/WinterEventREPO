using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Speculative presentation ONLY. The authoritative position/capsule remains in Rust.
    // Reconcile every acknowledged motion frame, then replay only unacknowledged input.
    internal sealed class NativeMotionPrediction
    {
        struct Sample { internal uint Seq; internal Vector2 Move; internal float Dt; internal bool Jump,Crouch,Sprint; }
        internal delegate bool CollisionQuery(Vector3 center,float half,Vector3 delta,out RaycastHit hit);
        readonly CollisionQuery query;
        internal NativeMotionPrediction(CollisionQuery query=null){this.query=query;}
        readonly List<Sample> history=new List<Sample>(128);
        readonly RaycastHit[] hits=new RaycastHit[24];
        internal Vector3 Position,Velocity;
        internal bool Crouched,Ready;
        Vector3 correction;
        // Rendering continuity is separate from the corrected simulation. Do not
        // snap the camera on each30/20Hz ACK or smooth the player's own input.
        internal Vector3 VisualPosition => Position+correction;
        uint highestSent;
        int actor;
        internal void Reset(){history.Clear();Ready=false;highestSent=0;correction=Vector3.zero;}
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
            for(int i=0;i<count;i++)if(!Own(hits[i].collider)&&Vector3.Dot(hits[i].normal,direction)<-.0001f&&hits[i].distance<best){best=hits[i].distance;closest=hits[i];}
            return best<float.PositiveInfinity;
        }
        void Step(Sample s)
        {
            if(s.Crouch!=Crouched)
            {
                // Check only the newly occupied head space when expanding, not the floor.
                bool blocked=!s.Crouch&&Cast(Position+Vector3.up*.20f,0f,Vector3.up*.7f,out _);
                if(!blocked){Position+=Vector3.up*(s.Crouch?-.35f:.35f);Crouched=s.Crouch;}
            }
            float half=Crouched?.20f:.55f;
            bool grounded=Cast(Position,half,Vector3.down*.10f,out var floor)&&floor.normal.y>.5f;
            float speed=Crouched?1f:s.Sprint?5f:3f;
            Velocity.x=s.Move.x*speed;Velocity.z=s.Move.y*speed;
            Velocity.y=grounded&&Velocity.y<=0?0:Velocity.y-9.81f*s.Dt;
            if(s.Jump&&grounded)Velocity.y=5f;
            var remaining=Velocity*s.Dt;
            for(int attempt=0;attempt<3&&remaining.sqrMagnitude>.0000001f;attempt++)
            {
                if(!Cast(Position,half,remaining,out var hit)){Position+=remaining;break;}
                float distance=remaining.magnitude;float allowed=Mathf.Max(0,hit.distance-.015f);
                Position+=remaining/distance*Mathf.Min(distance,allowed);
                remaining=Vector3.ProjectOnPlane(remaining*(1-Mathf.Min(1,allowed/distance)),hit.normal);
                Velocity=Vector3.ProjectOnPlane(Velocity,hit.normal);
            }
        }
        internal void Advance(uint seq,Vector2 move,float dt,bool jump,bool crouch,bool sprint)
        {
            if(!Ready)return;
            highestSent=seq;
            var sample=new Sample{Seq=seq,Move=Vector2.ClampMagnitude(move,1),Dt=Mathf.Clamp(dt,0,.05f),Jump=jump,Crouch=crouch,Sprint=sprint};
            if(history.Count>=128)history.RemoveAt(0);
            history.Add(sample);Step(sample);
            correction*=Mathf.Exp(-12f*sample.Dt);
        }
        internal void Authoritative(int player,Vector3 position,Vector3 velocity,bool crouch,ushort ack,bool seated)
        {
            bool reset=!Ready||player!=actor;var visible=VisualPosition;
            if(reset){history.Clear();actor=player;Ready=true;}
            // Expand the low16 sequence inside the bounded <128-input history window.
            uint expanded=(highestSent&0xffff0000u)|ack;
            if(expanded>highestSent&&expanded-highestSent>32768u)expanded-=65536u;
            if(highestSent>expanded&&highestSent-expanded>32768u)expanded+=65536u;
            history.RemoveAll(s=>s.Seq<=expanded);
            Position=position;Velocity=velocity;Crouched=crouch;
            if(seated){history.Clear();correction=Vector3.zero;return;}
            foreach(var sample in history)Step(sample);
            var error=visible-Position;
            correction=reset||error.sqrMagnitude>2.25f?Vector3.zero:Vector3.ClampMagnitude(error,.5f);
        }
    }
}
