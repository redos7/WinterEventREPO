using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Speculative presentation ONLY. The authoritative position/capsule remains in Rust.
    // Reconcile every acknowledged motion frame, then replay only unacknowledged input.
    internal sealed class NativeMotionPrediction
    {
        struct Sample { internal uint Seq; internal Vector2 Move,Keys; internal float Dt,End,Vertical,Yaw; internal bool Jump,Crouch,Sprint,Fly; }
        internal delegate bool CollisionQuery(Vector3 center,float half,Vector3 delta,out RaycastHit hit);
        readonly CollisionQuery query;
        internal NativeMotionPrediction(CollisionQuery query=null){this.query=query;}
        readonly List<Sample> history=new List<Sample>(1024);
        readonly RaycastHit[] hits=new RaycastHit[24];
        internal Vector3 Position,Velocity;
        internal bool Crouched,Ready;
        internal float SprintProgress => Stock2?walk.SprintRamp:motor.Sprint;
        internal Vector3 FlightMin=new Vector3(-100,.9f,-200),FlightMax=new Vector3(100,65,100);
        internal bool StockMotor; readonly NativeMovementMotor motor=new NativeMovementMotor();
        // Whether feet at this place in the world stand on ice (set by the venue from the map's list).
        internal Func<Vector3,bool> Ice;
        // The Event Server of 2.15 moves as the stock controller does (Server/src/world.rs, `Room::step`): the motor
        // in the view's frame, the stock jump with its remembered press and ledge, the crouch's two half-seconds.
        // Everything below mirrors that step, and is set from the server's own numbers at every acknowledgement.
        internal bool Stock2; readonly NativeStockMotor walk=new NativeStockMotor();
        internal const int Wire=NativeStockMotor.Size+10;
        const float Gravity=9.81f,CustomGravity=30f,JumpImpulse=17f,BodyMass=2f;
        // How far into the world's current tick (of 20 ms) the body is.
        float phase;
        bool grounded,launch=true;float groundHold,groundOff,coyote,jumpBuffer,jumpCooldown,crouchHold,crouchRest;
        internal float TumbleLock;
        internal bool Grounded=>grounded;internal bool Sliding=>Stock2&&walk.Sliding;internal bool Sprinting=>Stock2&&walk.Sprinting;
        // What happened in the newest input only (not in a replay after an acknowledgement): for the camera and the sounds.
        internal bool Jumped,SlideBegan;internal float Landed;bool live;
        Vector3 correction,correctionVelocity;
        float elapsed,consumedTime;uint lastAck;ulong lastTick;bool hasAck;
        // Rendering continuity is separate from the corrected simulation. Do not
        // snap the camera on each30/20Hz ACK or smooth the player's own input.
        internal Vector3 VisualPosition => Position+correction;
        uint highestSent;
        int actor;
        internal void Reset(){history.Clear();motor.Reset();walk.Reset();phase=0;grounded=false;launch=true;groundHold=groundOff=coyote=jumpBuffer=jumpCooldown=crouchHold=crouchRest=TumbleLock=0;Ready=false;highestSent=0;correction=correctionVelocity=Vector3.zero;elapsed=consumedTime=0;hasAck=false;lastTick=0;}
        bool Own(Collider c)
        {
            var pc=PlayerController.instance;var avatar=PlayerAvatar.instance;
            return !c||c.isTrigger||(pc&&(c==pc.col||c.transform.IsChildOf(pc.transform)))||(avatar&&c.transform.IsChildOf(avatar.transform));
        }
        bool Cast(Vector3 center,float half,Vector3 movement,out RaycastHit closest)
        {
            if(query!=null)return query(center,half,movement,out closest);
            closest=default;float distance=movement.magnitude;if(distance<.00001f)return false;var direction=movement/distance;
            int count=Physics.CapsuleCastNonAlloc(center+Vector3.up*half,center-Vector3.up*half,Stock2?.19f:.29f,direction,hits,distance+.015f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;
            for(int i=0;i<count;i++)if(!Own(hits[i].collider)&&!NativeProps.Yields(hits[i].collider,hits[i].normal)&&Vector3.Dot(hits[i].normal,direction)<-.0001f&&hits[i].distance<best){best=hits[i].distance;closest=hits[i];}
            return best<float.PositiveInfinity;
        }
        // The world's own player (Server/src/world.rs, Room::step on foot), a 2 kg capsule of radius 0.2 at the world's
        // 50 ticks a second. As each tick begins the legs (the motor) decide the velocity the stock impulse gives the body
        // for the step, a jump or the controller's own pull in the air is added, then the engine's gravity; through the
        // 20 ms of the step the body goes at that velocity and is stopped by what it meets; as the tick ends the stock
        // footing (a ball of 0.15 round the feet) says whether it stands. A frame moves it on by its share of the step.
        void StockStep(Sample s)
        {
            float dt=s.Dt;
            crouchHold=Mathf.Max(0,crouchHold-dt);crouchRest=Mathf.Max(0,crouchRest-dt);TumbleLock=Mathf.Max(0,TumbleLock-dt);
            // One crouches standing on something, not in the air; once down, half a second down; once up, half a second up.
            bool wanted=s.Crouch&&grounded;
            if(wanted!=Crouched&&!(wanted?crouchRest>0:crouchHold>0))
            {
                // (Standing up wants the room the standing capsule would take above the crouched one: up to 1.2 m over its middle.)
                bool blocked=!wanted&&Cast(Position+Vector3.up*.21f,0f,Vector3.up*.8f,out _);
                if(!blocked){Position+=Vector3.up*(wanted?-.35f:.35f);Crouched=wanted;if(wanted)crouchHold=.5f;else crouchRest=.5f;}
            }
            if(s.Jump)jumpBuffer=.25f;
            const float Step=NativeStockMotor.Step;
            while(dt>.000001f)
            {
                // (The capsule's segment from its middle, and the feet under the middle: .85 standing, .50 crouched.)
                float half=Crouched?.30f:.65f,feet=Crouched?.50f:.85f;
                if(phase<=0)
                {
                    // Ice is where the map says it is, for the server and for this alike.
                    bool ice=grounded&&Ice!=null&&Ice(Position+Vector3.down*feet);bool wasSliding=walk.Sliding;
                    walk.S[4]=Velocity.x;walk.S[5]=Velocity.z;
                    walk.Tick(s.Keys,s.Yaw,Crouched,s.Sprint,grounded,ice);
                    if(live&&walk.Sliding&&!wasSliding)SlideBegan=true;
                    // Asked to go somewhere (or on ice), the body is given just that; asked nothing, it is given nothing and its
                    // Idle material's grip stops it on the ground within the step.
                    if(walk.S[8]<=0||ice){Velocity.x=walk.S[4];Velocity.z=walk.S[5];}
                    else if(grounded){Velocity.x=0;Velocity.z=0;}
                    jumpCooldown=Mathf.Max(0,jumpCooldown-Step);
                    coyote=grounded&&launch?.25f:grounded?0:Mathf.Max(0,coyote-Step);
                    if(jumpBuffer>0&&coyote>0&&jumpCooldown<=0)
                    {
                        // The impulse builds on whatever the body is rising (or falling) at, no more than a steep ramp gives.
                        float rise=Mathf.Min(Velocity.y,2.5f);
                        Velocity.y=rise+(JumpImpulse-rise)/BodyMass;
                        jumpBuffer=0;jumpCooldown=.1f;coyote=0;grounded=false;groundHold=0;groundOff=.1f;
                        if(live)Jumped=true;
                    }
                    else if(!grounded)Velocity.y-=CustomGravity*Step/BodyMass;
                    jumpBuffer=Mathf.Max(0,jumpBuffer-Step);
                    Velocity.y-=Gravity*Step;
                }
                float h=Mathf.Min(dt,Step-phase);phase+=h;dt-=h;
                float falling=Velocity.y;var remaining=Velocity*h;
                for(int attempt=0;attempt<3&&remaining.sqrMagnitude>.0000001f;attempt++)
                {
                    if(!Cast(Position,half,remaining,out var hit)){Position+=remaining;break;}
                    float distance=remaining.magnitude;float allowed=Mathf.Max(0,hit.distance-.015f);
                    Position+=remaining/distance*Mathf.Min(distance,allowed);
                    remaining=Vector3.ProjectOnPlane(remaining*(1-Mathf.Min(1,allowed/distance)),hit.normal);
                    // What it meets stops it the way it meets it, as a contact does (the legs start from that next tick).
                    if(Vector3.Dot(Velocity,hit.normal)<0)Velocity=Vector3.ProjectOnPlane(Velocity,hit.normal);
                }
                if(phase<Step-.000001f)continue;
                phase=0;
                // The stock footing: true while something is under the feet and for a tenth of a second after; not for a
                // tenth of a second after a jump.
                bool stood=Footing(Position,half,feet);
                groundOff=Mathf.Max(0,groundOff-Step);groundHold-=Step;bool was=grounded;
                if(groundOff<=0&&stood){groundHold=.1f;grounded=true;launch=true;}
                if(groundHold<0)grounded=false;
                if(live&&grounded&&!was&&falling<-4f)Landed=-falling;
            }
        }
        readonly Collider[] touching=new Collider[16];
        /// Anything within 0.15 of the feet (world.rs: the stock PlayerCollisionGrounded ball).
        bool Footing(Vector3 center,float half,float feet)
        {
            if(query!=null)return Cast(center,half,Vector3.down*.08f,out var floor)&&floor.normal.y>.5f;
            int count=Physics.OverlapSphereNonAlloc(center+Vector3.down*feet,.15f,touching,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(!Own(touching[i]))return true;
            return false;
        }
        void Step(Sample s)
        {
            if(Stock2&&!s.Fly){StockStep(s);return;}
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
        internal void Advance(uint seq,Vector2 move,float dt,bool jump,bool crouch,bool sprint,bool fly=false,float vertical=0,Vector2 keys=default,float yaw=0)
        {
            if(!Ready)return;
            highestSent=seq;
            var sample=new Sample{Seq=seq,Move=Vector2.ClampMagnitude(move,1),Keys=Vector2.ClampMagnitude(keys,1),Yaw=yaw,Dt=Mathf.Clamp(dt,0,.25f),Jump=jump,Crouch=crouch,Sprint=sprint,Fly=fly,Vertical=vertical};
            elapsed+=sample.Dt;sample.End=elapsed;
            if(history.Count>=1024)history.RemoveAt(0);
            history.Add(sample);live=true;Integrate(sample);live=false;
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
            bool reset=!Ready||player!=actor;bool wasGrounded=grounded;float wasFalling=Velocity.y;var visible=VisualPosition;var spring=correctionVelocity;var visibleVelocity=Velocity+spring;
            if(reset){history.Clear();actor=player;Ready=true;}
            // Expand the low16 sequence inside the bounded <1024-input history window.
            uint expanded=(highestSent&0xffff0000u)|ack;
            if(expanded>highestSent&&expanded-highestSent>32768u)expanded-=65536u;
            if(highestSent>expanded&&highestSent-expanded>32768u)expanded+=65536u;
            // A sequence identifies ONE render input sample, not every frame until
            // the next30Hz packet. A repeated ACK still advances server simulation.
            float through=consumedTime;
            foreach(var sample in history)if(sample.Seq<=expanded)through=Mathf.Max(through,sample.End);
            if(hasAck&&expanded==lastAck&&tick>lastTick)through=Mathf.Max(through,consumedTime+Mathf.Min(.3f,(tick-lastTick)/NativeCabaretClient.TickHz));
            consumedTime=Mathf.Min(elapsed,through);lastAck=expanded;lastTick=tick;hasAck=true;
            history.RemoveAll(s=>s.End<=consumedTime);
            Position=position;Velocity=velocity;Crouched=crouch;
            if(StockMotor&&motorState!=null)motor.Load(motorState);
            if(Stock2&&motorState!=null&&motorState.Length==Wire)
            {
                int k=NativeStockMotor.Size;walk.Load(motorState);
                grounded=motorState[k]>0;groundHold=motorState[k+1];groundOff=motorState[k+2];coyote=motorState[k+3];jumpBuffer=motorState[k+4];jumpCooldown=motorState[k+5];
                crouchHold=motorState[k+7];crouchRest=motorState[k+8];TumbleLock=motorState[k+9];launch=true;
                // (The server's body is at the end of a tick: the next one begins at once.)
                phase=0;
            }
            if(seated){motor.Reset();walk.Reset();history.Clear();correction=correctionVelocity=Vector3.zero;consumedTime=elapsed;return;}
            foreach(var pending in history){var sample=pending;sample.Dt=Mathf.Min(sample.Dt,sample.End-consumedTime);Integrate(sample);}
            // A landing that the server's answer brought (after a long frame the answer can be ahead of the picture)
            // is a landing all the same.
            if(Stock2&&!reset&&!wasGrounded&&grounded&&wasFalling<-4f)Landed=-wasFalling;
            var error=visible-Position;
            bool snap=reset||error.sqrMagnitude>2.25f;
            correction=snap?Vector3.zero:error;
            // The spring carries the picture's speed over the correction only along the ground, and only a walk's worth
            // of it. A landing or a wall is a sudden stop that the picture and the answer take a frame apart: the whole
            // speed of the fall handed to the spring threw the picture a quarter of a metre back up off the floor.
            // (The spring's own motion is kept whole: an answer every frame would otherwise hold it still.)
            var carried=visibleVelocity-spring-Velocity;carried.y=0;
            correctionVelocity=snap?Vector3.zero:spring+Vector3.ClampMagnitude(carried,2f);
        }
    }
}
