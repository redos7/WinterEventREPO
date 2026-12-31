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
        internal bool InLibrary;
        // On the high road or gliding from it (HighRoad.cs): its floors alone are met there, and no fall is a fast one.
        bool gliding,glidingAck,passing;bool OnHigh=>InLibrary&&Places.Aloft(Position);
        // All network poses and collision queries stay in the same world.
        // Only the motor's scalar speeds and input use the walking axes.
        Quaternion Axes => InLibrary ? LibraryGravity.Frame(Position) : Quaternion.identity;
        Vector3 Up => Axes*Vector3.up;
        bool hasDoor;
        // (2.36, Server/src/passives.rs) A jump that comes down gently. Whether, and for how much longer, is the world's word with
        // each answer; between two answers it goes on here by the same rule.
        internal bool Light;bool winged;float wings;
        const float Sink=5f,SinkSpan=.76f,AirGravity=Gravity+CustomGravity/BodyMass;
        bool Winged=>winged&&!InLibrary&&!gliding;
        float Sunk(float speed)=>wings>0&&speed<-.5f?Mathf.Min(speed,JumpImpulse/BodyMass-AirGravity*(SinkSpan-wings)):speed;
        void SinkGently(float before,float step)
        {
            if(wings<=0||grounded||!Winged){wings=0;return;}
            wings=Mathf.Max(0,wings-step);Velocity.y=Mathf.Max(Velocity.y,Mathf.Min(before,-Sink)+Gravity*step);
        }
        // (2.25) The world says "crawl": crouched is the stock body, 0.425 m tall (Server/src/world.rs LOW_HALF, the prefab's
        // "Collision Crouch" quarter-height scale), and crouched with no room to stand (the stock check, 0.10-1.80 m over the
        // feet) is crawling: the key is let go in vain and the camera goes lower still. The world's rows keep the 2.24
        // crouched middle, 0.50 over the feet; ours is WireLift under it.
        internal bool Low,Crawling,CrawlHop;
        float CrouchHalf=>Low?.2125f:.50f;float CrouchSeg=>Low?.0125f:.30f;
        internal float BodyScale => 1;
        internal const float LowLift=.2875f;
        internal float WireLift=>Low&&Crouched?LowLift:0f;
        internal bool HeadroomBlocked(Vector3 feet)
        {
            // Match headroom_blocked in world.rs, including props we could otherwise push
            // sideways and ceilings already overlapping the bottom of the test capsule.
            var bottom=feet+Up* .29f;
            if(query!=null)return query(bottom,0f,Up*(1.32f),out _);
            int count=Physics.OverlapCapsuleNonAlloc(bottom,feet+Up*(1.61f),.19f,touching,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(!Own(touching[i]))return true;
            return false;
        }
        // Same two clearance probes and launch speeds as world.rs::crawl_takeoff.
        // This includes pushable props, which the usual walking cast may ignore.
        bool HopClear(float lift)
        {
            var center=Position;
            if(query!=null)return !query(center,CrouchSeg,Up*lift,out _);
            center+=Up*lift;
            var cap=Up*(CrouchSeg);
            int count=Physics.OverlapCapsuleNonAlloc(center-cap,center+cap,.2f,touching,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(!Own(touching[i]))return false;
            return true;
        }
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
        internal Vector3 VisualPosition => Shown()+correction;
        // ---- On the express (2.25, a world that says "deck"; Server/src/motion.rs). Standing on one of its bodies the
        // legs go over that floor (the stock controller's platformVelocity): the world adds the floor's pace to what
        // they ask. Here the body is foreseen in that body's own frame: each frame it is put where it is in the carriage
        // as the carriage now stands, moved and stopped by what it meets there (the carriage too, where it now is), and
        // its place in the carriage kept; the world's answer says where in the carriage it is, and the picture is that
        // place on the carriage as drawn. So the carriage's way through the estate never reaches the foresight: no
        // drift, no pull back at every answer, nothing to put right when the train starts, turns or stops.
        internal bool Decks;internal int Deck=-1;Vector3 local;float deckAir;
        internal Func<int,Rigidbody> DeckBody;internal Func<Collider,int> DeckIndex;internal Func<int,Vector3,Vector3> DeckPace;
        // (The prediction harness has no colliders: what is underfoot, and the floor's pose, come from it.)
        internal Func<Vector3,int> DeckUnder;internal Func<int,Pose> DeckPose,DeckDrawn;
        bool DeckFrame(out Vector3 at,out Quaternion turn,bool drawn=false)
        {
            at=default;turn=Quaternion.identity;if(!Decks||Deck<0)return false;
            if(DeckPose!=null){var pose=drawn&&DeckDrawn!=null?DeckDrawn(Deck):DeckPose(Deck);at=pose.position;turn=pose.rotation;return true;}
            var rb=DeckBody?.Invoke(Deck);if(!rb){Deck=-1;return false;}
            if(drawn){at=rb.transform.position;turn=rb.transform.rotation;}else{at=rb.position;turn=rb.rotation;}
            return true;
        }
        // The pace over the floor turns with the carriage as the place in it does (2.25 b; Server/src/world.rs: the
        // world turns it with the body each step): walking in a carriage that goes round a curve is walking on still
        // ground in its frame, and how far the carriage has turned by the time the world runs a tick changes nothing.
        Quaternion leftTurn=Quaternion.identity;bool hasLeftTurn;
        void DeckEnter()
        {
            if(!DeckFrame(out var at,out var turn)){hasLeftTurn=false;return;}
            Position=at+turn*local;
            if(hasLeftTurn){var v=turn*new Quaternion(-leftTurn.x,-leftTurn.y,-leftTurn.z,leftTurn.w)*new Vector3(Velocity.x,0,Velocity.z);Velocity.x=v.x;Velocity.z=v.z;}
        }
        void DeckLeave()
        {
            if(!DeckFrame(out var at,out var turn)){hasLeftTurn=false;return;}
            local=new Quaternion(-turn.x,-turn.y,-turn.z,turn.w)*(Position-at);leftTurn=turn;hasLeftTurn=true;
        }
        // A view relative to one of the express's bodies (a command's DeckRel = index + 1): its heading as foreseen now.
        bool DeckYaw(int index,out float yaw)
        {
            yaw=0;if(!Decks||index<0)return false;Quaternion turn;
            if(DeckPose!=null)turn=DeckPose(index).rotation;
            else{var rb=DeckBody?.Invoke(index);if(!rb)return false;turn=rb.rotation;}
            var f=turn*Vector3.forward;yaw=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;return true;
        }
        // On a carriage the keys go to the world relative to it (Server/src/commands.rs, flag bits 3 and up): what is
        // forward in the carriage as the player sees it is forward in it when the world runs the tick, wherever in the
        // curve the world has the carriage by then.
        void ToDeck(ref Command c)
        {
            if(c.Fly||Deck<0||!DeckYaw(Deck,out float yaw))return;
            float sin=Mathf.Sin(yaw*Mathf.Deg2Rad),cos=Mathf.Cos(yaw*Mathf.Deg2Rad);
            c.Move=new Vector2(c.Move.x*cos-c.Move.y*sin,c.Move.x*sin+c.Move.y*cos);c.Yaw-=yaw;c.DeckRel=(byte)(Deck+1);
        }
        Vector3 Shown()=>DeckFrame(out var at,out var turn,true)?at+turn*local:Position;
        // A step onto another floor (or onto the ground): the pace over the old floor becomes the pace over the new one.
        void DeckSwitch(int next)
        {
            if(next==Deck)return;
            var was=Deck>=0&&DeckPace!=null?DeckPace(Deck,Position):Vector3.zero;var now=next>=0&&DeckPace!=null?DeckPace(next,Position):Vector3.zero;
            Velocity.x+=was.x-now.x;Velocity.z+=was.z-now.z;Deck=next;deckAir=0;
        }
        void DeckFooting(bool stood,int under)
        {
            if(!Decks)return;
            if(stood){DeckSwitch(under);deckAir=0;}
            else if(Deck>=0){deckAir+=NativeStockMotor.Step;if(deckAir>=2f-.0001f)DeckSwitch(-1);}
        }
        uint highestSent;
        int actor;
        internal void Reset(){winged=false;wings=0;gliding=glidingAck=passing=false;history.Clear();motor.Reset();walk.Reset();phase=0;grounded=false;launch=true;groundHold=groundOff=coyote=jumpBuffer=jumpCooldown=crouchHold=crouchRest=TumbleLock=0;Deck=-1;deckAir=0;hasLeftTurn=false;Ready=false;highestSent=0;correction=correctionVelocity=Vector3.zero;elapsed=consumedTime=0;hasAck=false;lastTick=0;Commands.Clear();pressPending=skipEnd=false;pushedBy.Clear();metAt.Clear();leaning.Clear();freePace.Clear();classified.Clear();answers.Clear();riderTick=0;}
        bool Own(Collider c)
        {
            var pc=PlayerController.instance;var avatar=PlayerAvatar.instance;
            return !c||c.isTrigger||NativeProps.OwnCup(c)||Places.OtherFloor(c,OnHigh)||passing||(pc&&(c==pc.col||c.transform.IsChildOf(pc.transform)))||(avatar&&c.transform.IsChildOf(avatar.transform));
        }
        bool Cast(Vector3 center,float half,Vector3 movement,out RaycastHit closest)
        {
            if(query!=null)return query(center,half,movement,out closest);
            closest=default;float distance=movement.magnitude;if(distance<.00001f)return false;var direction=movement/distance;
            float radius=Stock2?.19f:.29f;
            int count=Physics.CapsuleCastNonAlloc(center+Up*half,center-Up*half,radius,direction,hits,distance+.015f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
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
            Posture(s.Crouch);
            if(s.Jump)jumpBuffer=.25f;
            const float Step=NativeStockMotor.Step;
            while(dt>.000001f)
            {
                if(phase<=0)TickStart(s.Keys,s.Yaw,s.Sprint);
                float h=Mathf.Min(dt,Step-phase);phase+=h;dt-=h;
                TickMove(h);
                if(phase<Step-.000001f)continue;
                phase=0;
                TickEnd();
            }
        }

        // One crouches standing on something, not in the air; once down, half a second down; once up, half a second up.
        void Posture(bool crouch)
        {
            bool wanted=crouch&&grounded;
            Crawling=Low&&Crouched&&HeadroomBlocked(Position-Up*CrouchHalf);
            if(wanted!=Crouched&&!(wanted?crouchRest>0:crouchHold>0))
            {
                // (Standing up wants the room the standing capsule would take above the crouched one: up to 1.2 m over its middle;
                // the stock body, the stock check.)
                bool blocked=!wanted&&(Low?Crawling:Cast(Position+Up*.21f,0f,Up* .8f,out _));
                float down=.85f-CrouchHalf;
                if(!blocked){Position+=Up*(wanted?-down:down);Crouched=wanted;Crawling=false;if(wanted)crouchHold=.5f;else crouchRest=.5f;}
            }
        }
        // As a tick begins: the legs, a jump or the controller's own pull in the air, then the engine's gravity.
        void TickStart(Vector2 keys,float yaw,bool sprint)
        {
            const float Step=NativeStockMotor.Step;
            float feet=Crouched?CrouchHalf:.85f;
            // Ice is where the map says it is, for the server and for this alike.
            var turn=Axes;
            Velocity=Quaternion.Inverse(turn)*Velocity;
            Vector3 incoming=Velocity;
            bool spring=false;
            bool ice=grounded&&Ice!=null&&!(InLibrary&&Places.UnderIce(Position))&&Ice(Position-Up*feet);bool wasSliding=walk.Sliding;
            walk.S[4]=Velocity.x;walk.S[5]=Velocity.z;
            // Keep the wire input normalized. Only the active chaser gets the server's extra pace.
            walk.Tick(keys*PartyGame.Pace*Prison.Squeeze(Position),yaw,Crouched,sprint,grounded,ice);
            if(live&&walk.Sliding&&!wasSliding)SlideBegan=true;
            // Asked to go somewhere (or on ice), the body is given just that; asked nothing, it is given nothing and its
            // Idle material's grip stops it on the ground within the step.
            if(walk.S[8]<=0||ice){Velocity.x=walk.S[4];Velocity.z=walk.S[5];}
            else if(grounded){Velocity.x=0;Velocity.z=0;}
            bool clock=InLibrary && LibraryGravity.InClock(Position,Velocity.y,feet) &&
                       (!NativeCabaretClient.Active || NativeCabaretClient.Implements("clock_gravity"));
            jumpCooldown=Mathf.Max(0,jumpCooldown-Step);float before=Velocity.y;
            coyote=grounded&&launch?.25f:grounded?0:Mathf.Max(0,coyote-Step);
            if(jumpBuffer>0&&coyote>0&&jumpCooldown<=0&&(!Crawling||CrawlHop))
            {
                // The impulse builds on whatever the body is rising (or falling) at, no more than a steep ramp gives.
                float rise=Mathf.Min(Sunk(Velocity.y),2.5f);
                float speed=Crawling?(HopClear(.18f)?2.8f:HopClear(.055f)?1.3f:0):rise+(JumpImpulse-rise)/BodyMass;
                jumpBuffer=0;jumpCooldown=Crawling?.3f:.1f;
                if(!Crawling||speed>0)
                {
                    // A full jump at the inner bend could cross its axis.
                    if(InLibrary&&LibraryGravity.InStudy(Position))speed=Mathf.Min(speed,5.5f);
                    if(clock)speed=Mathf.Min(speed,LibraryGravity.ClockLaunch);
                    spring=grounded&&!Crawling;
                    Velocity.y=speed;coyote=0;grounded=false;groundHold=0;groundOff=.1f;wings=!Crawling&&Winged?SinkSpan:0;
                }
                else if(!grounded&&!clock)Velocity.y-=CustomGravity*Step/BodyMass;
                if(live)Jumped=true;
            }
            else if(!grounded&&!clock)Velocity.y-=CustomGravity*Step/BodyMass;
            jumpBuffer=Mathf.Max(0,jumpBuffer-Step);
            SinkGently(before,Step);
            Velocity.y-=(clock&&!grounded ? LibraryGravity.ClockGravity : Gravity)*Step;
            if(OnHigh||gliding)Places.EaseHigh(Position,feet,grounded,OnHigh,ref Velocity);
            if(InLibrary&&!grounded&&Places.InDawn(Position))Places.GardenWind(Position-Vector3.up*feet,incoming,spring,ref Velocity);
            if(turn.x==0)RiderContact(walk.S[8]>0&&!ice&&grounded);
            FloorContact(walk.S[8]>0&&!ice&&grounded);
            Velocity=turn*Velocity;
        }
        // ---- Other riders (2.25 c). In the world a player is a dynamic 2 kg capsule of radius 0.2 and so is everybody
        // else on foot: two that meet are a contact of PhysX's (Server/src/motion.rs, measure_two_riders_bumping_in_the_
        // carriage). As measured there, tick by tick: in contact (the capsules 0.02 or less apart as the step begins) and
        // closing, the two go on together along the line between them at half of what each was given that step, less
        // the Idle material's grip on the floor of whichever of them asks for nothing (0.27 m/s for the pair, never past
        // a standstill): a walk into somebody standing pushes him at 0.73 m/s on the first step (the world: 0.73), the
        // pace then settling where the legs, eased from it, keep it (on a moving carriage the floor gives the one
        // standing its pace back every step: 0.31 m/s for a walk, 1.30 for a sprint; the world: 0.31, 1.30); two
        // walking into each other stop; one brushing past somebody standing slides round him and leaves him where he
        // stands (his grip is more than half of what pushes him sideways). Somebody seated or on a berth is a body the
        // world holds (kinematic): he stops one like a wall. The others are where the world will have them at the step the world runs this tick:
        // where they were sent, carried on by the speed sent with them for that long (at most 0.3 s); one pushed is
        // carried on from where this foresight pushed him. Foreseen only on the express (the carriage's own frame, where
        // they stand still while it goes), and on the ground too if RidersOnGround.
        internal struct Rider
        {
            internal int Id,Deck;internal Vector3 At,Pace;internal ulong Tick;internal bool Fixed,Crouched,Low,InLibrary;
            internal float Segment=>Crouched?(Low?.0125f:.30f):.65f;
        }
        internal readonly List<Rider> Riders=new List<Rider>(8);
        // BepInEx "Motion"/"Foresee riders aboard" (default off): without it Riders stays empty (the 2.24 bumps).
        internal static bool ForeseeRiders;
        internal bool RidersOnGround;
        // (Counts for the diagnostics: steps that met a rider, rider words matched to the own answer of their step.)
        internal int RiderContacts,RidersMatched;
        // (The world's step the tick being foreseen will run at; 0: not known, no riders.)
        ulong riderTick;
        // How far this foresight has pushed each of them since the world's last answer, in their floor's frame.
        readonly Dictionary<int,Vector3> pushedBy=new Dictionary<int,Vector3>();
        // How each went along the line as the last step that met him ended (his legs start from that the next, closing
        // half the way to his own pace: the stock impulse, as the world's trace shows it: 0.73, then 1.37 asked).
        readonly Dictionary<int,(ulong tick,float along)> metAt=new Dictionary<int,(ulong,float)>();
        const float PairGrip=.27f,RiderAhead=.3f;
        bool RiderFrame(out Vector3 at,out Quaternion turn)
        {
            if(Deck>=0)return DeckFrame(out at,out turn);
            at=Vector3.zero;turn=Quaternion.identity;return RidersOnGround;
        }
        // Where one of them is (his middle, in the estate) as the step `riderTick` begins, and how he goes by his own.
        // (One pressed against this body when the world last told goes on as the push takes him: carried on by the speed
        // sent only up to the step the world answered for, from there by his own pace, what he did before they met,
        // and what this foresight pushes him.)
        bool RiderAt(Rider r,Vector3 at,Quaternion turn,bool touching,Vector3 own,out Vector3 middle,out Vector3 pace)
        {
            middle=pace=Vector3.zero;
            if(r.Deck!=Deck)return false;
            const float Step=NativeStockMotor.Step;
            ulong until=touching?Math.Min(riderTick,lastTick):riderTick;
            float ahead=r.Fixed?0:Mathf.Clamp(((long)until-(long)r.Tick)*Step,-.1f,RiderAhead),beyond=r.Fixed||!touching?0:Mathf.Clamp(((long)riderTick-(long)until)*Step,0,RiderAhead);
            var local=r.At+new Vector3(r.Pace.x,0,r.Pace.z)*ahead+new Vector3(own.x,0,own.z)*beyond;
            if(pushedBy.TryGetValue(r.Id,out var off))local+=off;
            middle=at+turn*local;pace=r.Fixed?Vector3.zero:turn*(touching?own:r.Pace);return true;
        }
        void RiderContact(bool ownIdle)
        {
            if(riderTick==0||Riders.Count==0||!RiderFrame(out var at,out var turn))return;
            const float Step=NativeStockMotor.Step;Classify();
            bool floorMoves=Deck>=0&&DeckPace!=null&&DeckPace(Deck,Position).sqrMagnitude>.0025f;
            var back=new Quaternion(-turn.x,-turn.y,-turn.z,turn.w);
            foreach(var r in Riders)
            {
                if(r.InLibrary!=InLibrary)continue;
                // Pressed against this body when the world last told (Classify): his own pace is what he did before
                // they met (standing: nothing, and he is pushed); his speed sent is the pair's.
                bool still=!r.Fixed&&new Vector2(r.Pace.x,r.Pace.z).sqrMagnitude<.09f&&Mathf.Abs(r.Pace.y)<1f;
                bool touching=!r.Fixed&&!still&&leaning.TryGetValue(r.Id,out bool lean)&&lean;
                var ownPace=touching&&freePace.TryGetValue(r.Id,out var free)?free:r.Pace;
                if(!RiderAt(r,at,turn,touching,ownPace,out var o,out var pace))continue;
                var d=Gap(o,Crouched?CrouchSeg:.65f,r.Segment,out float gap);
                bool idle=still||touching&&new Vector2(ownPace.x,ownPace.z).sqrMagnitude<.09f;
                float uA=Vector3.Dot(Velocity,d),own=idle?0:Vector3.Dot(pace,d);
                // What he goes at as the step begins (what the last step that met him left, else what was sent), and
                // what he is given: his legs close half the way from it to his own pace; asking for nothing, the floor
                // of a moving carriage gives him its pace (none over it), one at rest nothing.
                bool met=metAt.TryGetValue(r.Id,out var last)&&last.tick+1==riderTick;
                float now=met?last.along:Vector3.Dot(turn*r.Pace,d);
                float given=r.Fixed?0:idle?(floorMoves?0:now):now+(own-now)*.5f;
                bool held=r.Fixed;
                if(gap<ContactDistance&&gap<0){float out_=Mathf.Min(.05f,held?-gap:-gap*.5f);Position-=d*out_;if(!held)Push(r.Id,back*(d*out_));gap=0;}
                float allowed=Mathf.Max(0,gap)/Step;
                if(gap>=ContactDistance||uA-given<=allowed)
                {
                    // Not met this step: one the foresight met goes on as he was left (sliding to a stop on a floor at
                    // rest, the Idle grip alone on him; his legs taking him back to his pace).
                    if(met&&!r.Fixed){float next=idle?(floorMoves?0:Mathf.Max(0,given-2*PairGrip)):given;Push(r.Id,back*(d*((next-own)*Step)));if(Mathf.Abs(next-own)>.01f)metAt[r.Id]=(riderTick,next);}
                    continue;
                }
                if(held){Velocity+=d*(given+allowed-uA);continue;}
                float common=(uA+given)*.5f,grip=PairGrip*((idle?1:0)+(ownIdle?1:0));
                float vn=common>0?Mathf.Max(0,common-grip):Mathf.Min(0,common+grip);
                Velocity+=d*(vn-uA);RiderContacts++;
                Push(r.Id,back*(d*((vn-own)*Step)));metAt[r.Id]=(riderTick,vn);
            }
        }
        // Which of them the world's answer shows pressed against this body and going with it (at the very step it
        // answers for: in contact, the same pace along the line between them), and asking for nothing: what he did
        // before they met (standing: pushed; walking or running: his own legs). Decided once an answer, for the
        // foresight that follows it.
        // (The rider's word and the own answer of the same step come apart: the own as it comes, the others with the view.)
        readonly Dictionary<int,bool> leaning=new Dictionary<int,bool>();readonly Dictionary<int,Vector3> freePace=new Dictionary<int,Vector3>();
        readonly Dictionary<int,ulong> classified=new Dictionary<int,ulong>();
        readonly List<(ulong tick,int deck,Vector3 at,Vector3 pace)> answers=new List<(ulong,int,Vector3,Vector3)>(32);
        void Answered(ulong tick,Vector3 ownLocal,Vector3 ownPace){answers.Add((tick,Deck,ownLocal,ownPace));if(answers.Count>32)answers.RemoveAt(0);}
        void Classify()
        {
            foreach(var r in Riders)
            {
                if(r.Fixed||(classified.TryGetValue(r.Id,out var seen)&&seen==r.Tick))continue;
                int k=answers.FindLastIndex(a=>a.tick==r.Tick);
                if(k<0){if(answers.Count>0&&r.Tick<answers[answers.Count-1].tick)classified[r.Id]=r.Tick;continue;}
                classified[r.Id]=r.Tick;RidersMatched++;
                if(answers[k].deck!=r.Deck){leaning[r.Id]=false;continue;}
                Vector3 ownLocal=answers[k].at,ownPace=answers[k].pace;
                var d=new Vector3(r.At.x-ownLocal.x,0,r.At.z-ownLocal.z);float dist=d.magnitude;
                float ha=Crouched?CrouchSeg:.65f,hb=r.Segment;
                var other=r.At;
                const float reach=.4f;
                bool level=Mathf.Abs(other.y-ownLocal.y)<ha+hb;
                float pace=new Vector2(r.Pace.x,r.Pace.z).magnitude;
                if(level&&dist>1e-4f&&dist-reach<.03f&&Mathf.Abs(Vector3.Dot(r.Pace-ownPace,d/dist))<.25f&&Mathf.Abs(Vector3.Dot(r.Pace,d/dist))>.1f)
                {leaning[r.Id]=true;if(!freePace.ContainsKey(r.Id))freePace[r.Id]=pace<2.5f?Vector3.zero:r.Pace;}
                else{leaning[r.Id]=false;if(dist-reach>.05f)freePace[r.Id]=r.Pace;}
            }
        }
        void Push(int id,Vector3 by){pushedBy.TryGetValue(id,out var off);pushedBy[id]=off+by;}
        // From this body to another's capsule (both upright, `ha`/`hb` half their segments): the way to it and how far
        // apart the two surfaces are.
        Vector3 Gap(Vector3 o,float ha,float hb,out float gap)
        {
            // (Along the ground only: one wholly above the other's head meets nothing. The world never lets a jump from
            // the floor land on a head, feet rising 1.47 m to a head at 1.70: the jumper is pushed back and falls in front;
            // a foresight that stood him on a moving head put him a metre off.)
            var own=Position;
            const float reach=.4f;
            if(Mathf.Abs(o.y-own.y)>=ha+hb+reach){gap=float.PositiveInfinity;return Vector3.forward;}
            var d=new Vector3(o.x-Position.x,0,o.z-Position.z);float dist=d.magnitude;
            gap=dist-reach;
            if(dist<1e-4f){var f=new Vector3(Velocity.x,0,Velocity.z);return f.sqrMagnitude>1e-6f?f.normalized:Vector3.forward;}
            return d/dist;
        }
        // Standing on a head (2.25 train-d): the world does it. A plain jump from the floor rises 1.77 m and a head is
        // 1.70 m up, so one who walks in under a jumper, or under whom a jumper drifts back, carries him (stand: held
        // 1.1 s on a guest stopped there, and a foresight that let him fall through took 0.9 m of corrections). Foreseen
        // only on one who stands still (or sits): where a moving head will be a tenth of a second on is a guess, and a
        // foresight that stood a jumper on one put him a metre off.
        bool OnStillRider(Vector3 center,float feet)
        {
            if(riderTick==0||Riders.Count==0||Velocity.y>0||!RiderFrame(out var at,out var turn))return false;
            var foot=center+Vector3.down*feet;
            foreach(var r in Riders)
            {
                if(r.InLibrary!=InLibrary)continue;
                if(!r.Fixed&&new Vector2(r.Pace.x,r.Pace.z).sqrMagnitude>.01f)continue;
                if(!RiderAt(r,at,turn,false,r.Pace,out var o,out _))continue;
                float hb=r.Segment;
                const float reach=.35f;
                var p=new Vector3(o.x,Mathf.Clamp(foot.y,o.y-hb,o.y+hb),o.z);
                if((foot-p).sqrMagnitude<reach*reach&&foot.y>o.y+hb)return true;
            }
            return false;
        }
        // The floor as the engine meets it (PhysX, as Unity sets it up and Server/src/physics/physx.rs too: a contact
        // offset of 0.01 a shape). Whether the body touches the floor is decided as the step begins: further than the
        // two offsets (2 cm) above it, there is no contact for the whole step, and a fall of 8 m/s goes 8.6 cm into
        // the floor; in contact, the step closes four fifths of what it is in and the body is left with no speed
        // into it. (A jump pressed as one lands is so built on a fall the floor has not yet taken: the stock hop.)
        const float ContactDistance=.02f,Skin=.015f,Above=.3f;
        bool floorContact;float floorMove,floorLeft,floorDepth;Vector3 floorNormal=Vector3.up,floorGo;
        void FloorContact(bool gripped)
        {
            const float Step=NativeStockMotor.Step;
            float half=Crouched?CrouchSeg:.65f;floorContact=false;
            // A downward sweep starting inside a ceiling reports that ceiling as a floor.
            // Check just the top cap so slight penetration at the feet cannot hide the roof.
            float above=Above;
            if(Cast(Position+Up*half,0,Up*Above,out var roof))above=Mathf.Max(0,roof.distance-.01f);
            if(!Cast(Position+Up*above,half,-Up*(above+ContactDistance+.01f),out var floor)||Vector3.Dot(floor.normal,Up)<=.5f)return;
            float gap=floor.distance-above-Skin;if(gap>=ContactDistance)return;
            floorContact=true;floorDepth=Mathf.Max(0,-gap);
            // In it: four fifths of the way out this step; above it, no nearer than the floor.
            floorMove=gap<0?Mathf.Max(Velocity.y,-gap*.8f/Step):Mathf.Max(Velocity.y,-gap/Step);
            floorLeft=gap<0?Mathf.Max(Velocity.y,0):floorMove;
            // On a slope the contact is along the ground's own normal, as the engine solves it: what goes into the
            // slope is taken out along that normal and the rest goes on along the slope, down as well as up. Asked for
            // nothing, the Idle material's grip holds the body there: straight down, as before. So on the express and in the
            // library, whose floors the world levels in its own way.
            floorNormal=Vector3.up;floorGo=new Vector3(Velocity.x,floorMove,Velocity.z);
            var n=Quaternion.Inverse(Axes)*floor.normal;
            if(gripped||n.y>.9999f||InLibrary&&!OnHigh||Deck>=0)return;
            float apart=gap*n.y,into=Vector3.Dot(Velocity,n);
            floorNormal=n;
            floorGo=Velocity+n*(Mathf.Max(into,apart<0?-apart*.8f/Step:-apart/Step)-into);
            var left=Velocity+n*(Mathf.Max(into,apart<0?0:-apart/Step)-into);
            Velocity=left;floorMove=floorGo.y;floorLeft=left.y;
        }
        float falling;
        // Through the step the body goes at that velocity and is stopped by what it meets.
        void TickMove(float h)
        {
            Vector3 start=Position;
            var turn=Axes;
            Velocity=Quaternion.Inverse(turn)*Velocity;
            MoveCapsule(h,turn);
            // Transport the resolved velocity to the next tangent. This
            // also runs for partial ticks and replay after a server ACK.
            Velocity=Axes*Velocity;
            if(hasDoor) MoonDoor.Step(start,Crouched?CrouchHalf:.85f,ref Position,ref Velocity,ref InLibrary);
        }
        void MoveCapsule(float h,Quaternion turn)
        {
            float half=Crouched?CrouchSeg:.65f;
            bool Sweep(Vector3 movement,out RaycastHit hit)
            {
                if(!Cast(Position,half,turn*movement,out hit))return false;
                hit.normal=Quaternion.Inverse(turn)*hit.normal;
                return true;
            }
            falling=Velocity.y;var remaining=Velocity*h;
            if(floorContact)remaining=(floorNormal.y<1?floorGo:new Vector3(Velocity.x,floorMove,Velocity.z))*h;
            // In the floor: up and out (or down no further) without meeting it, and along the ground as from its top
            // (a cast that starts inside the floor meets it at once and would hold the body where it is).
            if(floorContact&&floorDepth>0)
            {
                float rise=remaining.y;remaining.y=0;
                var lift=Vector3.up*(floorDepth+.001f);Position+=turn*lift;
                for(int attempt=0;attempt<3&&remaining.sqrMagnitude>.0000001f;attempt++)
                {
                    if(!Sweep(remaining,out var hit)||hit.normal.y>.5f){Position+=turn*remaining;break;}
                    float distance=remaining.magnitude;float allowed=Mathf.Max(0,hit.distance-.015f);
                    Position+=turn*remaining/distance*Mathf.Min(distance,allowed);
                    remaining=Vector3.ProjectOnPlane(remaining*(1-Mathf.Min(1,allowed/distance)),hit.normal);remaining.y=0;
                    if(Vector3.Dot(Velocity,hit.normal)<0){var v=Vector3.ProjectOnPlane(Velocity,hit.normal);Velocity.x=v.x;Velocity.z=v.z;}
                }
                if(rise>lift.y&&Sweep(Vector3.up*(rise-lift.y),out var ceiling))
                {
                    rise=Mathf.Min(rise,lift.y+Mathf.Max(0,ceiling.distance-Skin));
                    Velocity.y=floorMove=floorLeft=0;
                }
                Position+=turn*(Vector3.up*rise-lift);floorDepth=Mathf.Max(0,floorDepth-rise);
                return;
            }
            for(int attempt=0;attempt<3&&remaining.sqrMagnitude>.0000001f;attempt++)
            {
                if(!Sweep(remaining,out var hit)){Position+=turn*remaining;break;}
                // (No contact with a floor this step: the body goes on into it.)
                if(!floorContact&&hit.normal.y>.5f&&remaining.y<0){Position+=turn*remaining;break;}
                float distance=remaining.magnitude;float allowed=Mathf.Max(0,hit.distance-.015f);
                Position+=turn*remaining/distance*Mathf.Min(distance,allowed);
                remaining=Vector3.ProjectOnPlane(remaining*(1-Mathf.Min(1,allowed/distance)),hit.normal);
                // What it meets stops it the way it meets it, as a contact does (the legs start from that next tick).
                if(Vector3.Dot(Velocity,hit.normal)<0)Velocity=Vector3.ProjectOnPlane(Velocity,hit.normal);
                // Later frame slices and TickEnd must not restore the takeoff velocity.
                if(floorContact&&hit.normal.y<-.5f&&floorMove>0)floorMove=floorLeft=Velocity.y;
            }
        }
        // As the tick ends: the stock footing (a ball of 0.15 round the feet) says whether it stands: true while something
        // is under the feet and for a tenth of a second after; not for a tenth of a second after a jump.
        void TickEnd()
        {
            // What the step leaves the body going at, against the floor (see FloorContact).
            if(floorContact)
            {
                var normal=Up;
                Velocity+=normal*(floorLeft-Vector3.Dot(Velocity,normal));
                floorContact=false;
            }
            const float Step=NativeStockMotor.Step;
            float half=Crouched?CrouchSeg:.65f,feet=Crouched?CrouchHalf:.85f;
            bool stood=Footing(Position,half,feet,out int under,out bool supported);
            if(!stood&&Axes.x==0&&OnStillRider(Position,feet)){stood=supported=true;under=Deck;}
            DeckFooting(stood,under);
            // (2.25 motion) No footing on the way up from a jump either, as the world (world.rs): brushing a fence's top
            // while rising stood the body at the ground's gravity, 0.3 m higher, and whether the ball reached the
            // corner went by millimetres between this sweep and the world's solver (stand: 47.6 cm of correction).
            float off=groundOff-Step;groundOff=groundOff>0&&Vector3.Dot(Velocity,Up)>0?Mathf.Max(off,Step*.5f):Mathf.Max(0,off);
            groundHold-=Step;bool was=grounded;
            if(groundOff<=0&&stood){groundHold=.1f;grounded=true;launch=supported;}
            if(groundHold<0)grounded=false;
            if(live&&grounded&&!was&&falling<-4f&&!gliding)Landed=-falling;
            if(hasDoor){Places.CrossHigh(Position,feet,grounded,ref InLibrary,ref gliding);passing=OnHigh&&Places.PassHigh(Position,feet,grounded);}
        }
        // ---- Movement by the tick (a world that says "tick_input"; Server/src/commands.rs). The client's own 20 ms ticks
        // are numbered and sent; the world runs exactly one of them a step, and its answer names the last it ran. That
        // answer is put back at the end of that very tick and the ticks after it are run again as they were asked: no
        // guess of how much of the input the world had time for (with the latest sample alone a jump reached the world
        // a frame or two after the picture had taken it, and every answer in the air pulled the picture back by that).
        internal bool Ticked;
        internal struct Command { internal uint Index; internal Vector2 Move,Keys; internal float Yaw,Vertical; internal bool Jump,Crouch,Sprint,Fly; internal byte DeckRel; }
        internal readonly List<Command> Commands=new List<Command>(256);
        uint tickIndex;bool pressPending,skipEnd;
        internal uint AckedCommand;
        /// Seated, riding or down: nothing is foreseen, but the ticks go on being numbered and sent (the keys that get
        /// a fallen body up, the press that leaves a seat).
        internal void Pace(Vector2 move,float dt,bool jump,bool crouch,bool sprint,bool fly,float vertical,Vector2 keys,float yaw)
        {
            if(!Ready||!Ticked)return;
            const float Step=NativeStockMotor.Step;
            dt=Mathf.Clamp(dt,0,5);if(jump)pressPending=true;
            while(dt>.000001f)
            {
                if(phase<=0){Commands.Add(new Command{Index=++tickIndex,Move=Wire3(Vector2.ClampMagnitude(move,1)),Keys=Vector2.ClampMagnitude(keys,1),Yaw=WireYaw(yaw),Vertical=Wire3(vertical),Jump=pressPending,Crouch=crouch,Sprint=sprint,Fly=fly});pressPending=false;if(Commands.Count>512)Commands.RemoveAt(0);}
                float h=Mathf.Min(dt,Step-phase);phase+=h;dt-=h;if(phase>=Step-.000001f)phase=0;
            }
        }
        void TickedAdvance(Sample s)
        {
            const float Step=NativeStockMotor.Step;
            float dt=s.Dt;if(s.Jump)pressPending=true;
            DeckEnter();
            try{
            while(dt>.000001f)
            {
                if(phase<=0)
                {
                    var c=new Command{Index=++tickIndex,Move=s.Move,Keys=s.Keys,Yaw=s.Yaw,Vertical=s.Vertical,Jump=pressPending,Crouch=s.Crouch,Sprint=s.Sprint,Fly=s.Fly};
                    // 2.25 int: turn into the carriage's frame first, then cut to the wire's precision (2.24), so the foreseen step runs on what is sent.
                    ToDeck(ref c);c.Move=Wire3(c.Move);c.Yaw=WireYaw(c.Yaw);c.Vertical=Wire3(c.Vertical);
                    pressPending=false;Commands.Add(c);if(Commands.Count>512)Commands.RemoveAt(0);
                    Begin(c);skipEnd=false;
                }
                float h=Mathf.Min(dt,Step-phase);phase+=h;dt-=h;
                Body(h);
                if(phase<Step-.000001f)continue;
                phase=0;
                if(skipEnd)skipEnd=false;else if(!flyingTick)TickEnd();
            }
            }finally{DeckLeave();}
        }
        bool flyingTick;
        // The world's step for one tick, as it begins (world.rs: the press, the posture, then the body).
        void Begin(Command c)
        {
            const float Step=NativeStockMotor.Step;
            if(hasDoor) {Places.PredictLibraryFloor(InLibrary);Places.PredictWaterFloor(InLibrary,Position);}
            flyingTick=c.Fly;
            riderTick=hasAck&&Ticked&&(Deck>=0||RidersOnGround)?lastTick+(ulong)Math.Max(1,(int)(c.Index-AckedCommand)):0;
            crouchHold=Mathf.Max(0,crouchHold-Step);crouchRest=Mathf.Max(0,crouchRest-Step);TumbleLock=Mathf.Max(0,TumbleLock-Step);
            if(c.Fly){Crouched=false;jumpBuffer=0;Velocity=Vector3.ClampMagnitude(new Vector3(c.Move.x,c.Vertical,c.Move.y),1)*6;return;}
            if(c.Jump)jumpBuffer=.25f;
            Posture(c.Crouch);
            float yaw=c.Yaw;if(c.DeckRel>0&&DeckYaw(c.DeckRel-1,out float deckYaw))yaw+=deckYaw;
            TickStart(c.Keys,yaw,c.Sprint);
        }
        void Body(float h)
        {
            if(!flyingTick){TickMove(h);GroundFence();return;}
            Position+=Velocity*h;Position=new Vector3(Mathf.Clamp(Position.x,FlightMin.x,FlightMax.x),Mathf.Clamp(Position.y,FlightMin.y,FlightMax.y),Mathf.Clamp(Position.z,FlightMin.z,FlightMax.z));HostHall.Fence(ref Position,ref Velocity,true);
        }
        static bool After(uint a,uint b)=>(int)(a-b)>0;
        uint Expand(uint low)
        {
            uint index=(tickIndex&~0xFFFFFu)|(low&0xFFFFFu);
            if((int)(index-tickIndex)>0x80000)index-=0x100000u;else if((int)(tickIndex-index)>0x80000)index+=0x100000u;
            return index;
        }
        /// The commands not yet acknowledged, oldest first, as runs of equal ones: [x, z, yaw, vertical, flags, count].
        /// (2.24 int: the newest ten, or what the last four packets made if more (NativeCabaretClient.SendWindow): each
        /// tick rides at least four packets in a row; the world cuts anything above sixteen waiting to three anyway. With 48 a packet at 2 % loss and 120 ms grew past one datagram and
        /// doubled the packets going up. Keys to 1/1000, look to 1/100 of a degree: what the world is sent is
        /// what this client runs, and equal ticks make one run.)
        internal const int MostSent=10;
        // (Toward zero: a direction never grows past the length the world takes.)
        internal static float Wire3(float x)=>(float)(Math.Truncate(x*1000.0)/1000.0);
        internal static Vector2 Wire3(Vector2 v)=>new Vector2(Wire3(v.x),Wire3(v.y));
        internal static float WireYaw(float x)=>(float)Math.Round(x,2);
        internal bool Unacknowledged(out uint first,List<float[]> runs,int most=MostSent)
        {
            runs.Clear();first=0;
            if(most<=0)return false;
            int oldest=Math.Max(0,Commands.Count-48);
            while(oldest<Commands.Count&&!After(Commands[oldest].Index,AckedCommand))oldest++;
            int from=Math.Max(oldest,Commands.Count-most);
            if(from>=Commands.Count)return false;
            // Cover a 300 ms outage plus a few packets of jitter at 50 Hz. Extend
            // the contiguous range so each press keeps its original tick for deduplication.
            for(int i=Math.Max(oldest,Commands.Count-20);i<from;i++)
                if(Commands[i].Jump){from=i;break;}
            first=Commands[from].Index;float[] run=null;
            for(int i=from;i<Commands.Count;i++)
            {
                var c=Commands[i];float flags=(c.Jump?1:0)+(c.Crouch?2:0)+(c.Sprint?4:0)+8*c.DeckRel;
                if(run!=null&&run[0]==c.Move.x&&run[1]==c.Move.y&&run[2]==c.Yaw&&run[3]==c.Vertical&&run[4]==flags){run[5]++;continue;}
                run=new[]{c.Move.x,c.Move.y,c.Yaw,c.Vertical,flags,1f};runs.Add(run);
            }
            return true;
        }
        readonly Collider[] touching=new Collider[16];
        // (Authoring/motion-audit, with `query`: the footing ball against its own shapes; null in the game.)
        internal Func<Vector3,float,bool> Ball;
        /// Anything within 0.15 of the feet (world.rs: the stock PlayerCollisionGrounded ball).
        bool Footing(Vector3 center,float half,float feet,out int under,out bool supported)
        {
            under=-1;supported=true;
            float radius=.15f;
            if(query!=null&&Ball!=null){bool b=Ball(center-Up*feet,radius);if(b&&DeckUnder!=null)under=DeckUnder(center-Up*feet);return b;}
            if(query!=null){bool on=Cast(center,half,-Up*.08f,out var floor)&&Vector3.Dot(floor.normal,Up)>.5f;if(on&&DeckUnder!=null)under=DeckUnder(center-Up*feet);return on;}
            int count=Physics.OverlapSphereNonAlloc(center-Up*feet,radius,touching,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool stood=false;supported=false;
            for(int i=0;i<count;i++)if(!Own(touching[i]))
            {
                stood=true;
                supported|=NativeProps.SupportsJump(touching[i]);
                if(under<0&&DeckIndex!=null)under=DeckIndex(touching[i]);
            }
            return stood;
        }
        void Step(Sample s)
        {
            if(hasDoor) {Places.PredictLibraryFloor(InLibrary);Places.PredictWaterFloor(InLibrary,Position);}
            if(Stock2&&!s.Fly){StockStep(s);GroundFence();return;}
            if(s.Fly){Crouched=false;Velocity=Vector3.ClampMagnitude(new Vector3(s.Move.x,s.Vertical,s.Move.y),1)*6;Position+=Velocity*s.Dt;Position=new Vector3(Mathf.Clamp(Position.x,FlightMin.x,FlightMax.x),Mathf.Clamp(Position.y,FlightMin.y,FlightMax.y),Mathf.Clamp(Position.z,FlightMin.z,FlightMax.z));HostHall.Fence(ref Position,ref Velocity,true);return;}
            if(s.Crouch!=Crouched)
            {
                // Check only the newly occupied head space when expanding, not the floor.
                bool blocked=!s.Crouch&&Cast(Position+Vector3.up*.20f,0f,Vector3.up*(.7f),out _);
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
            GroundFence();
        }
        // Held at the estate's edge a body keeps its speed into it (EstateEdge), but has not come that way.
        Vector3 Inside(Vector3 pace)
        {
            if(InLibrary||flyingTick)return pace;
            const float At=.002f;
            if(pace.x>0&&Mathf.Abs(Position.x-FlightMax.x)<At||pace.x<0&&Mathf.Abs(Position.x-FlightMin.x)<At)pace.x=0;
            if(pace.z>0&&Mathf.Abs(Position.z-FlightMax.z)<At||pace.z<0&&Mathf.Abs(Position.z-FlightMin.z)<At)pace.z=0;
            return pace;
        }
        // The estate (a quest room's wing, while in one) ends at a line the world holds everybody inside of (world.rs, after
        // the step: the place is put back, the speed is left), with no wall there to meet. The library's galleries go
        // beyond it and have an end of their own. A body far outside is somewhere these bounds do not speak of.
        void EstateEdge()
        {
            if(InLibrary)return;
            float x=Mathf.Clamp(Position.x,FlightMin.x,FlightMax.x),z=Mathf.Clamp(Position.z,FlightMin.z,FlightMax.z);
            if(Mathf.Abs(x-Position.x)<1&&Mathf.Abs(z-Position.z)<1){Position.x=x;Position.z=z;}
        }
        void GroundFence()
        {
            HostHall.Fence(ref Position,ref Velocity,false);
            EstateEdge();
            if(!PartyGame.AtPond)return;
            var origin=CabaretPlugin.Origin;
            var bounds=PartyGame.Pond;
            float x=Mathf.Clamp(Position.x,origin.x+bounds.xMin,origin.x+bounds.xMax);
            float z=Mathf.Clamp(Position.z,origin.z+bounds.yMin,origin.z+bounds.yMax);
            if(x!=Position.x){Position.x=x;Velocity.x=0;}
            if(z!=Position.z){Position.z=z;Velocity.z=0;}
        }
        internal void Advance(uint seq,Vector2 move,float dt,bool jump,bool crouch,bool sprint,bool fly=false,float vertical=0,Vector2 keys=default,float yaw=0)
        {
            if(!Ready)return;
            highestSent=seq;
            var sample=new Sample{Seq=seq,Move=Vector2.ClampMagnitude(move,1),Keys=Vector2.ClampMagnitude(keys,1),Yaw=yaw,Dt=Mathf.Clamp(dt,0,.25f),Jump=jump,Crouch=crouch,Sprint=sprint,Fly=fly,Vertical=vertical};
            elapsed+=sample.Dt;sample.End=elapsed;
            if(history.Count>=1024)history.RemoveAt(0);
            // (By the tick the frame's whole length counts, a long one too: the world's ticks went on through it, and a
            // client that dropped some would fall behind them for good.)
            history.Add(sample);live=true;if(Ticked&&Stock2){var whole=sample;whole.Dt=Mathf.Clamp(dt,0,5);TickedAdvance(whole);}else Integrate(sample);live=false;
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
        internal void Authoritative(int player,Vector3 position,Vector3 velocity,bool crouch,ushort ack,bool seated,ulong tick=0,float[] motorState=null,float[] deck=null,bool supported=true,bool? doorway=null,float[] lightStep=null)
        {
            bool reset=!Ready||player!=actor;bool wasGrounded=grounded;float wasFalling=Vector3.Dot(Velocity,Up);var visible=VisualPosition;var spring=correctionVelocity;var visibleVelocity=Velocity+spring;
            if(reset){history.Clear();actor=player;Ready=true;}
            bool ticked=Stock2&&motorState!=null&&motorState.Length==Wire+2;
            // By the tick, only the own frame with the world's whole step answers (event 185 carries the place alone).
            if(Ticked&&!reset&&!seated&&motorState==null)return;
            // (2.24 int) A step the world ran on a guess of a late tick, or with none at all, is not this client's tick:
            // the prediction goes on as it is until a step that ran its own (the flag after the number).
            if(ticked&&!reset&&motorState[Wire+1]==0)return;
            // Restore the space along with the authoritative pose, before replaying inputs.
            if(reset||doorway.HasValue){hasDoor=doorway.HasValue;InLibrary=doorway==true;}
            if(ticked)
            {
                const float Step=NativeStockMotor.Step;
                uint done=Expand((uint)motorState[Wire]);AckedCommand=done;
                // (A world that counts past this client's ticks, a flood cut short: the count goes on from the world's.)
                if(After(done,tickIndex))tickIndex=done;
                float present=phase;bool partial=present>0;
                Commands.RemoveAll(c=>!After(c.Index,done));pushedBy.Clear();metAt.Clear();
                Position=position;Velocity=velocity;Crouched=crouch;Position-=Up*WireLift;
                // On the express: where in it, and how fast over its floor (the world's row; none: on the ground).
                Deck=-1;
                if(Decks&&!seated&&deck!=null&&deck.Length==8&&deck[0]>=0)
                {
                    Deck=(int)deck[0];local=new Vector3(deck[1],deck[2]-WireLift,deck[3]);
                    // (The pace over the floor comes in the body's own axes.)
                    if(DeckFrame(out var at,out var turn)){Position=at+turn*local;Velocity=turn*new Vector3(deck[4],deck[5],deck[6]);deckAir=deck[7];}
                }
                if(Deck>=0)Answered(tick,local,new Vector3(deck[4],deck[5],deck[6]));else Answered(tick,Position,Velocity);
                int k=NativeStockMotor.Size;walk.Load(motorState);
                grounded=motorState[k]>0;groundHold=motorState[k+1];groundOff=motorState[k+2];coyote=motorState[k+3];jumpBuffer=motorState[k+4];jumpCooldown=motorState[k+5];
                crouchHold=motorState[k+7];crouchRest=motorState[k+8];TumbleLock=motorState[k+9];launch=supported;
                // Whether the world's own answer is of a guest coming down: this picture may have landed already.
                winged=lightStep!=null&&lightStep[0]>0;wings=lightStep!=null?lightStep[1]:0;
                gliding=glidingAck=!grounded&&(glidingAck||OnHigh);passing=OnHigh&&Places.PassHigh(Position,Crouched?CrouchHalf:.85f,grounded);
                phase=0;skipEnd=false;history.Clear();consumedTime=elapsed;lastTick=tick;hasAck=true;
                // (The ticks go on being counted from where the frame is in one.)
                if(seated){walk.Reset();correction=correctionVelocity=Vector3.zero;phase=present;Deck=-1;return;}
                if(Commands.Count==0)
                {
                    // The world has run the very tick the picture is in: its answer is where the body will be as that
                    // tick ends, so the picture goes on from where it is in it, and the tick's end is not taken twice.
                    if(partial&&done==tickIndex){Position-=Inside(Velocity)*(Step-present);phase=present;skipEnd=true;}
                }
                else for(int i=0;i<Commands.Count;i++)
                {
                    bool last=i==Commands.Count-1;Begin(Commands[i]);
                    Body(last&&partial?present:Step);
                    if(last&&partial)phase=present;else if(!flyingTick)TickEnd();
                }
                DeckLeave();
            }
            else
            {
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
                Position=position;Velocity=velocity;Crouched=crouch;Position-=Up*WireLift;
                if(StockMotor&&motorState!=null)motor.Load(motorState);
                if(Stock2&&motorState!=null&&motorState.Length==Wire)
                {
                    int k=NativeStockMotor.Size;walk.Load(motorState);
                    grounded=motorState[k]>0;groundHold=motorState[k+1];groundOff=motorState[k+2];coyote=motorState[k+3];jumpBuffer=motorState[k+4];jumpCooldown=motorState[k+5];
                    crouchHold=motorState[k+7];crouchRest=motorState[k+8];TumbleLock=motorState[k+9];launch=supported;
                    // (The server's body is at the end of a tick: the next one begins at once.)
                    phase=0;
                }
                if(seated){motor.Reset();walk.Reset();history.Clear();correction=correctionVelocity=Vector3.zero;consumedTime=elapsed;return;}
                foreach(var pending in history){var sample=pending;sample.Dt=Mathf.Min(sample.Dt,sample.End-consumedTime);Integrate(sample);}
            }
            // A landing that the server's answer brought (after a long frame the answer can be ahead of the picture)
            // is a landing all the same.
            if(Stock2&&!reset&&!wasGrounded&&grounded&&wasFalling<-4f)Landed=-wasFalling;
            var error=visible-Shown();
            bool snap=reset||error.sqrMagnitude>2.25f;
            correction=snap?Vector3.zero:error;
            // The spring carries the picture's speed over the correction only along the ground, and only a walk's worth
            // of it. A landing or a wall is a sudden stop that the picture and the answer take a frame apart: the whole
            // speed of the fall handed to the spring threw the picture a quarter of a metre back up off the floor.
            // (The spring's own motion is kept whole: an answer every frame would otherwise hold it still.)
            var carried=visibleVelocity-spring-Velocity;carried=Vector3.ProjectOnPlane(carried,Up);
            correctionVelocity=snap?Vector3.zero:spring+Vector3.ClampMagnitude(carried,2f);
        }
    }
}
