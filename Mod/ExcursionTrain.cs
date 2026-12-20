using System;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Props=ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class ExcursionTrain
    {
        const string Prefix="StarlightCabaret.loop.", Command=Prefix+"direction", Snapshot=Prefix+"motion", DueKey=Prefix+"departure";
        const int TourViaFrost=-2;
        // (2.25 reg) BepInEx "Motion"/"Carry the drawn express on" (NativeCabaretClient.Install); default on.
        internal static bool CarryDrawnTrain=true;
        const float DwellSeconds=4;
        float dwellSince=-1;
        bool sentContinuation;
        const float Wheelbase=5.30f;
        // On the Event Server the train has five carriages (twenty places): the first is boarded from the platform,
        // the host seats waiting quest teams in the rest. Player-hosted visits keep the single carriage.
        const int Cars=5;const float CarSpacing=5.65f;
        readonly Rigidbody[] trailing=new Rigidbody[Cars-1];
        readonly GameObject firstCar;readonly Transform venue;
        readonly Transform music;
        static int Slots=>NativeCabaretClient.Active?Cars*4:Berths.Length;
        internal static float CarOffset(int car)=>Wheelbase+car*CarSpacing;
        internal float CarPosition(int car)=>track.Wrap(progress-CarOffset(car));
        internal float TailDistance=>CarOffset(NativeCabaretClient.Active?Cars-1:0)+2.48f;
        Pose CarPose(float s)=>track.Coach(s,!NativeCabaretClient.Active);
        // The trailing carriages are copies of the first, made once it is fully dressed
        // (TrainVisuals hangs its lantern, fairy lights and wheels on it), so each copy has them too.
        internal Transform[] Couple()
        {
            var made=new Transform[trailing.Length];
            for(int i=0;i<trailing.Length;i++)
            {
                var copy=UnityEngine.Object.Instantiate(firstCar,venue,false);copy.name="Guided passenger carriage "+(i+2);
                var dress=copy.GetComponent<TrainDress>();
                if(dress)dress.CoachIndex=i+1;
                var pose=CarPose(CarPosition(i+1));
                copy.transform.SetLocalPositionAndRotation(pose.position,pose.rotation);
                trailing[i]=copy.GetComponent<Rigidbody>();copy.SetActive(false);made[i]=copy.transform;
            }
            return made;
        }
        Rigidbody CarBody(int car)=>car==0?coachBody:trailing[car-1];
        // The bodies one can stand on, counted as the world's player row counts them ("deck": Server/src/motion.rs):
        // the engine, the first carriage, the carriages behind it.
        internal static Rigidbody DeckBody(int index)
        {
            var train=current;if(train==null||index<0)return null;
            var rb=index==0?train.body:index-1<Cars?train.CarBody(index-1):null;
            return rb&&rb.gameObject.activeInHierarchy?rb:null;
        }
        internal static int DeckIndex(Collider c)
        {
            var rb=c?c.attachedRigidbody:null;if(!rb||current==null)return -1;
            for(int i=0;i<=Cars;i++)if(DeckBody(i)==rb)return i;
            return -1;
        }
        /// Which of them a place sent by the world is in (or -1), at the express's place in the same word, and the place and
        /// the speed over the floor in that body's own frame.
        internal static int ToDeck(Vector3 at,Vector3 speed,out Vector3 local,out Vector3 over)
        {
            local=at;over=speed;var train=current;var room=Current;
            if(train==null||!NativeCabaretClient.Active||room==null||!(room.CustomProperties[Snapshot] is int[] packet)||packet.Length!=4)return -1;
            float p=train.track.Wrap(packet[1]*.001f),pace=packet[2]*.001f;
            for(int i=0;i<=Cars;i++)
            {
                if(!DeckBody(i))continue;
                float s=i==0?p:train.track.Wrap(p-CarOffset(i-1));
                var pose=train.track.Deck(s,i==0);
                var turn=Quaternion.Inverse(pose.rotation);var l=turn*(at-train.origin-pose.position);
                if(Mathf.Abs(l.x)>1.0f||Mathf.Abs(l.z)>(i==0?3.0f:2.4f)||l.y<-.3f||l.y>3.6f)continue;
                local=l;over=turn*(speed-train.track.FloorVelocity(s,pace,l,NativeCabaretClient.TickHz,i==0,pose));return i;
            }
            return -1;
        }
        /// How fast the floor of one of them goes at a point, along the ground (a step onto it or off it).
        internal static Vector3 DeckPace(int index,Vector3 at)
        {
            var train=current;if(train==null||index<0||index>Cars)return Vector3.zero;
            float s=index==0?train.progress:train.CarPosition(index-1);
            var pose=train.track.Deck(s,index==0);
            var local=Quaternion.Inverse(pose.rotation)*(at-train.origin-pose.position);
            var v=train.track.FloorVelocity(s,train.Speed,local,NativeCabaretClient.TickHz,index==0,pose);v.y=0;return v;
        }
        static ExcursionTrain current;
        /// The carriage a point is in (or closest to): the quest's night-run lock hangs in the rider's own carriage.
        internal static Transform CarNear(Vector3 point)
        {
            var train=current;if(train==null||!train.coachBody)return null;Transform best=null;float least=float.MaxValue;
            for(int car=0;car<Cars;car++){var body=train.CarBody(car);if(!body||!body.gameObject.activeInHierarchy)continue;float d=(body.position-point).sqrMagnitude;if(d<least){least=d;best=body.transform;}}
            return best;
        }
        internal readonly ScenicTrack track;
        readonly Rigidbody coachBody;
        float progress,stepTravel;
        public float TravelDistance=>progress;
        // Interpolated rigidbodies draw between the last two fixed ticks. Use the
        // same fraction for the wheels, including when crossing the lap seam.
        internal float DrawnDistance=>track.Wrap(progress-stepTravel*(1-Mathf.Clamp01(
            (float)((Time.timeAsDouble-Time.fixedTimeAsDouble)/Time.fixedDeltaTime))));
        // A hosted locomotive advances under force during the tick that guides
        // the coach. Its interpolated body can be one tick ahead of the coach.
        internal float DrawnEngine(float s)=>simulating?track.Project(body.transform.position-origin,s):s;
        // Opposing oak benches, with two places on each side of the open aisle.
        static readonly Vector3[] Berths={
            new Vector3(-.48f,1.25f,-1.03f),new Vector3(-.48f,1.25f,1.03f),
            new Vector3(.48f,1.30f,-1.03f),new Vector3(.48f,1.30f,1.03f)};
        readonly Vector3 origin;
        readonly Rigidbody body;
        readonly Transform controller;
        readonly Transform[] platformButtons=new Transform[2];
        readonly Vector3[] buttonBases=new Vector3[2];
        readonly float[] buttonTimes={-10f,-10f};
        float showOrderUntil;
        string order="";
        static readonly int[] Ends={1,-1};
        readonly Action<Vector3,Quaternion> travel;
        bool simulating, riding, pendingThrottle, sentMoving;
        float throttlePressed;
        float publishTime,lastSent=float.NaN,footHeight,claimUntil,remoteSpeed,projectedSpeed;
        int soloDirection,berth=-1,actor,netStamp;
        Room claimRoom,sampleRoom;
        PlayerController rider;
        static Room Current=>CabaretNetwork.Online ? CabaretNetwork.Room : null;
        // Native rooms use every carriage. Hosted rooms use the first four keys.
        static readonly string[] BerthKeys = Enumerable.Range(0, Cars * 4).Select(i => Prefix + "seat" + i).ToArray();
        static string Slot(int index)=>BerthKeys[index];
        internal static int Passenger(int car,int place)=>Current?.CustomProperties[Slot(car*4+place)] as int? ?? 0;
        internal static Vector3 SeatOffset(int place)=>Berths[place];
        public static bool NeedsHost=>!NativeCabaretClient.Active && Current!=null && PhotonNetwork.IsMasterClient &&
            (Current.CustomProperties.ContainsKey(Snapshot) || (Current.CustomProperties[Command] as int? ?? 0)!=0);
        int NextStop=>track.Ahead(progress,track.South) < track.Ahead(progress,0) ? -1:1;
        int Departure=>Mathf.Abs(track.Delta(progress,0))<.35f?-1:Mathf.Abs(track.Delta(progress,track.South))<.35f?1:NextStop;
        float Speed=>body.isKinematic?remoteSpeed:Vector3.Dot(body.linearVelocity,track.Heading(progress));
        // A frozen display is not confirmation that the train stopped. Keep
        // offering the brake until the server reports a safe boarding speed.
        float ControlSpeed=>body.isKinematic&&Current?.CustomProperties[Snapshot] is int[] p&&p.Length==4
            ?Mathf.Abs(p[2]*.001f):Mathf.Abs(Speed);
        static bool Change(Room room,string key,int oldValue,int newValue)=>
            room.SetCustomProperties(new Props{{key,newValue}},new Props{{key,oldValue}});

        public ExcursionTrain(VenueModel hall,Action<Vector3,Quaternion> travel)
        {
            this.travel=travel;
            var root=hall.Root.transform;
            origin=root.position;track=new ScenicTrack(hall.ExpressPath,hall.ExpressSouthIndex);
            var go=new GameObject("Noel Express rigidbody");
            go.transform.SetParent(root,false);
            go.transform.localPosition=track.At(0);
            root.Find("Excursion engine").SetParent(go.transform,true);
            var coach=new GameObject("Guided passenger carriage");
            coach.transform.SetParent(root,false);
            coach.transform.localPosition=track.At(-Wheelbase);
            var carriage=root.Find("Excursion carriage");
            carriage.SetParent(coach.transform,false);carriage.localPosition=Vector3.up*.171f;carriage.localRotation=Quaternion.identity;
            coachBody=coach.AddComponent<Rigidbody>();coachBody.isKinematic=true;
            coachBody.interpolation=RigidbodyInterpolation.Interpolate;
            var headlamp=root.Find("Express headlamp");
            headlamp.SetParent(go.transform,true);
            headlamp.localRotation=Quaternion.Euler(8,180,0);
            var light=headlamp.GetComponent<Light>();light.type=LightType.Spot;light.spotAngle=52;
            platformButtons[0]=root.Find("Express platform button NOEL EXPRESS");
            platformButtons[1]=root.Find("Express platform button FROST HALT");
            for(int i=0;i<platformButtons.Length;i++)buttonBases[i]=platformButtons[i].localPosition;
            controller=root.Find("Express reverser handle");
            controller.SetParent(go.transform,true);
            root.Find("Express reverser pedestal").SetParent(go.transform,true);
            body=go.AddComponent<Rigidbody>();
            body.mass=2400;body.useGravity=false;body.isKinematic=true;
            body.constraints=RigidbodyConstraints.FreezeRotation;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            go.AddComponent<TrainSounds>();
            AddBox(go,0,1.08f,-.24f,1.40f,1.68f,4.97f);
            AddBox(go,0,2.12f,1.59f,1.43f,1.03f,1.50f);
            AddBox(coach,0,.94f,0,1.62f,.30f,4.42f);
            foreach(float side in new[]{-.59f,.59f})AddBox(coach,side,1.23f,0,.36f,.29f,3.64f);
            foreach(float end in new[]{-2.14f,2.14f})AddBox(coach,0,1.25f,end,1.62f,.42f,.095f);
            AddBox(coach,0,.43f,0,1.30f,.70f,4.0f);// (2.25 crawl) the running gear: nobody crawls under the floor (Server/src/world.rs)
            firstCar=coach;venue=root;current=this;
            // One music box for the whole train, carried in the middle of it.
            var box=new GameObject("Carriage music");box.transform.SetParent(root,false);box.AddComponent<TrainMusic>();music=box.transform;
            // The articulated drawbar is visual, as on the server. A rigid box
            // here hits the guided coach on the return curve and shoves the cab.
            // This is a guided rail vehicle. Constrain it to the running line so a loaded
            // coach cannot bottom out on its deck or fight undriven tyre contacts.
            body.centerOfMass=new Vector3(0,.96f,2.12f);
        }
        static void AddBox(GameObject obj,float x,float y,float z,float w,float h,float d)
        {
            var c=obj.AddComponent<BoxCollider>();c.center=new Vector3(x,y,z);c.size=new Vector3(w,h,d);
        }
        public static void ResetMotion(Props props)
        {
            props[Command]=0;
            props[Snapshot]=new[]{CabaretNetwork.Timestamp,0,0,1};
        }
        public static void Maintain(Room room,Props props)
        {
            if(!room.CustomProperties.ContainsKey(Command))props[Command]=0;
            for(int i=0;i<Berths.Length;i++)
            {
                string key=Slot(i);
                if(!room.CustomProperties.ContainsKey(key))props[key]=0;
                else if(room.CustomProperties[key] is int owner && owner!=0 &&
                    (!room.Players.TryGetValue(owner,out var player)||player.IsInactive))Change(room,key,owner,0);
            }
        }
        void Request(int direction)
        {
            var room=Current;
            order=direction==TourViaFrost?L.T("Круг по Морозной линии через полустанок"):direction<0?L.T("Отправление на Морозный полустанок"):direction>0?L.T("Отправление к кабаре"):L.T("Тормоз включён");
            showOrderUntil=Time.unscaledTime+1.4f;
            if(room==null)soloDirection=direction;
            else room.SetCustomProperties(new Props{{Command,direction}});
        }
        void DepartFor(int station)=>Request(station<0?TourViaFrost:station);
        void PlatformDwell(Room room,int command,float left,float speed)
        {
            if(command!=TourViaFrost || left>.055f || Mathf.Abs(speed)>.05f)
            {
                dwellSince=-1;sentContinuation=false;return;
            }
            if(dwellSince<0)dwellSince=Time.unscaledTime;
            if(sentContinuation || Time.unscaledTime-dwellSince<DwellSeconds)return;
            if(room==null){soloDirection=1;sentContinuation=true;}
            else sentContinuation=Change(room,Command,TourViaFrost,1);
        }
        // The train's own timetable (2.18.3, kept by the Event Server): standing idle it sets off by itself on the Frost
        // Line round. Half a minute before, the station bell rings at the engine and whoever is about the train (or in
        // it) is told; one who comes in later is told the seconds that are left. Riders see the count in their hint.
        int announced;float departureLeft=-1;
        /// Seconds until the timetable sends the train off by itself (-1: none due); the level crossing closes ahead of it.
        internal float DepartureLeft=>departureLeft;
        internal const float NoticeSeconds=30,NoticeRange=60;
        void Timetable()
        {
            var room=Current;int due=NativeCabaretClient.Active&&room!=null?room.CustomProperties[DueKey] as int? ?? 0:0;
            if(due==0){departureLeft=-1;return;}
            float left=unchecked(due-CabaretNetwork.Timestamp)*.001f;departureLeft=left;
            if(left>NoticeSeconds+.5f||left<=.5f||announced==due)return;
            announced=due;var sounds=body.GetComponent<TrainSounds>();if(sounds)sounds.RingDeparture();
            var pc=PlayerController.instance;var wing=StageRoles.Mine?["wing"];bool inWing=wing!=null&&wing.Type==Newtonsoft.Json.Linq.JTokenType.Integer;
            // Told: a rider, or one about the train outside the hall (in the hall a show may be on: the bell is heard there, no text).
            bool near=pc&&!inWing&&(OccupiedBy(CabaretNetwork.Actor)||(StagePA.Inside(pc.transform.position-CabaretPlugin.Origin)<.5f&&Vector3.Distance(pc.transform.position,body.position)<NoticeRange));
            int seconds=Mathf.Clamp(Mathf.RoundToInt(left),1,(int)NoticeSeconds);
            if(near)SemiFunc.UIFocusText(L.T("Поезд отправляется через ")+seconds+L.T(" с"),Color.white,new Color(1f,.85f,.45f),4f);
            Debug.Log("[Starlight Cabaret] train: sets off by itself in "+seconds+" s; bell rung"+(near?", notice shown":", too far for the notice"));
        }
        void Guide(Rigidbody vehicle,float s,bool snap)
        {
            var pose=vehicle==body?track.Deck(s,true):CarPose(s);
            var at=origin+pose.position;
            var turn=pose.rotation;
            // Joining mid-ride must not sweep the kinematic colliders across the map.
            if(snap){vehicle.position=at;vehicle.rotation=turn;}
            else {vehicle.MovePosition(at);vehicle.MoveRotation(turn);}
        }
        float DistanceToStop(float s,int command)
        {
            float stop=command<0?track.South:0;
            return Mathf.Abs(track.Delta(s,stop))<.055f?0:track.Ahead(s,stop);
        }
        // Follow the authority's braking curve between packets. Extrapolating
        // at constant speed overshoots both platforms. Never start a stationary
        // train on the strength of a command alone.
        float ProjectMotion(float s,ref float velocity,float age,int command,float lastCoach)
        {
            while(age>0&&velocity>0)
            {
                float dt=Mathf.Min(.02f,age);
                float left=command==0?0:DistanceToStop(s,command);
                float desired=TrainMotion.TargetSpeed(track,s,lastCoach,left);
                velocity+=Mathf.Clamp(desired-velocity,-TrainMotion.Brake*dt,TrainMotion.Traction*dt);
                s=track.Wrap(s+velocity*dt);
                age-=dt;
            }
            return s;
        }
        public void FixedStep()
        {
            Timetable();
            var room=Current;
            if(room!=sampleRoom){sampleRoom=room;netStamp=0;remoteSpeed=projectedSpeed=0;}
            bool authority=!NativeCabaretClient.Active && (room==null || PhotonNetwork.IsMasterClient);
            int[] packet=room?.CustomProperties[Snapshot] as int[];
            bool hasSample=packet!=null && packet.Length==4;
            float dt=Time.fixedDeltaTime,previous=progress;
            bool snap=false;
            if(authority)
            {
                if(!simulating)
                {
                    body.isKinematic=false;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    if(hasSample)
                    {
                        // A newly elected host has already advanced this sample
                        // on its own clock. Reapplying the old position would
                        // pull the occupied coach backwards for one tick.
                        snap=netStamp==0;
                        if(snap)progress=track.Wrap(packet[1]*.001f);
                        body.position=origin+track.At(progress);
                        // The floor may have frozen while the election ran.
                        body.linearVelocity=track.Heading(progress)*(snap?packet[2]*.001f:projectedSpeed);
                    }
                    netStamp=0;lastSent=float.NaN;publishTime=0;
                }
                progress=track.Project(body.position-origin,progress);
                var heading=track.Heading(progress);float velocity=Speed;
                int command=room==null?soloDirection:room.CustomProperties[Command] as int? ?? 0;
                float left=DistanceToStop(progress,command);
                PlatformDwell(room,command,left,velocity);
                if(command==0)left=0;
                float desired=TrainMotion.TargetSpeed(track,progress,Wheelbase,left);
                float drive=Mathf.Clamp((desired-velocity)/dt,-TrainMotion.Brake,TrainMotion.Traction);
                var error=origin+track.At(progress)-body.position;
                var sideVelocity=body.linearVelocity-heading*velocity;
                body.AddForce(heading*drive+error*125f-sideVelocity*19f,ForceMode.Acceleration);
                body.MoveRotation(track.GradedFrame(progress));
                // Confirm the stop even if the last millimetre rounds away.
                bool moving=Mathf.Abs(velocity)>.004f;
                if(room!=null && Time.unscaledTime>=publishTime &&
                    (float.IsNaN(lastSent)||moving||sentMoving||Mathf.Abs(track.Delta(progress,lastSent))>.001f))
                {
                    room.SetCustomProperties(new Props{{Snapshot,new[]{CabaretNetwork.Timestamp,
                        Mathf.RoundToInt(progress*1000),Mathf.RoundToInt(velocity*1000),1}}});
                    sentMoving=moving;lastSent=progress;publishTime=Time.unscaledTime+.15f;
                }
            }
            else
            {
                if(simulating){body.collisionDetectionMode=CollisionDetectionMode.Discrete;body.isKinematic=true;}
                if(hasSample)
                {
                    bool native=NativeCabaretClient.Active;
                    int? directionSent=room.CustomProperties[Command] as int?;
                    // The general receipt clock clamps at 250 ms. A confirmed
                    // route can coast through a longer gap because we know its
                    // braking curve. Measure both travel and expiry on the same
                    // filtered clock, keeping the short fallback for cold joins.
                    int now=CabaretNetwork.Timestamp;
                    float horizon=native?NativeCabaretClient.ClockLimit:.75f;
                    if(native&&netStamp!=0&&directionSent.HasValue)
                    {
                        double tick=NativeProps.MotionTickNow();
                        if(tick>=0)
                        {
                            now=unchecked((int)(long)(tick*(1000.0/NativeCabaretClient.TickHz)));
                            horizon=.75f;
                        }
                    }
                    float age=Mathf.Min(horizon,PostRules.Age(now,packet[0]));
                    bool expired=age>=horizon;
                    float s=packet[1]*.001f,velocity=packet[2]*.001f;
                    float target=directionSent.HasValue
                        ?ProjectMotion(s,ref velocity,age,directionSent.Value,native?CarOffset(Cars-1):Wheelbase)
                        :track.Wrap(s+age*velocity);
                    projectedSpeed=velocity;
                    remoteSpeed=expired?0:velocity;
                    bool carry=netStamp!=0&&CarryDrawnTrain;
                    if(carry&&!expired)progress=track.Wrap(progress+remoteSpeed*dt);
                    float delta=track.Delta(progress,target);
                    bool running=carry&&velocity>.1f;
                    // Recover up to half a second of missed travel at cruise.
                    // A join or a larger gap still needs a direct placement
                    // so the kinematic colliders never sweep across the map.
                    snap=netStamp==0||delta<-.9f||delta>(running ? .5f*TrainMotion.Cruise : .9f);
                    if(snap)progress=target;
                    else if(running)
                    {
                        // Limit ordinary corrections to 20% of the pace.
                        // Catch up faster after loss and never roll back when
                        // the clock reaches the end of its prediction window.
                        float trim=.2f*velocity;
                        float catchUp=Mathf.Clamp(2*delta,trim,.4f*TrainMotion.Cruise);
                        float correction=delta*(1-Mathf.Exp(-6*dt));
                        if(!expired||netStamp!=packet[0])
                            progress=track.Wrap(progress+Mathf.Clamp(correction,expired?0:-trim*dt,catchUp*dt));
                    }
                    else progress=track.Wrap(progress+delta*(1-Mathf.Exp(-18*dt)));
                    Guide(body,progress,snap);
                    netStamp=packet[0];
                }
            }
            stepTravel=snap?0:track.Delta(previous,progress);
            Guide(coachBody,CarPosition(0),snap);
            for(int i=0;i<trailing.Length;i++)
            {
                if(!trailing[i])continue;
                bool shown=NativeCabaretClient.Active,changed=trailing[i].gameObject.activeSelf!=shown;
                if(changed)trailing[i].gameObject.SetActive(shown);
                if(shown)Guide(trailing[i],CarPosition(i+1),snap||changed);
            }
            if(music)music.position=origin+track.At(CarPosition(NativeCabaretClient.Active?2:0))+Vector3.up*1.6f;
            for(int i=0;i<platformButtons.Length;i++)
            {
                float phase=Mathf.Clamp((Time.unscaledTime-buttonTimes[i])/.26f,0,1);
                platformButtons[i].localPosition=buttonBases[i]-Vector3.up*(.053f*Mathf.Sin(phase*Mathf.PI));
            }
            var direction=room==null?soloDirection:room.CustomProperties[Command] as int? ?? 0;
            controller.localRotation=Quaternion.Euler(Math.Sign(direction)*31,0,0);
            simulating=authority;
            if(!NativeCabaretClient.Active && riding && rider && rider.rb && rider.isActiveAndEnabled)
            {
                var anchor=RiderPoint();
                if((rider.rb.position-anchor).sqrMagnitude>5){Release();return;}
                rider.Kinematic(.10f);rider.rb.MovePosition(anchor);
            }
        }
        // Render a server-assigned rider in the same interpolated carriage frame.
        // Network pose remains authoritative; this is only the displayed anchor.
        internal bool NativeRiderCenter(int id,out Vector3 center)
        {
            center=default;var room=Current;if(!NativeCabaretClient.Active||room==null)return false;
            for(int i=0;i<Slots;i++)if(room.CustomProperties[Slot(i)] is int owner&&owner==id)
            {
                var car=CarBody(i/4);
                if(!car||!car.gameObject.activeInHierarchy)return false;
                center=car.transform.TransformPoint(Berths[i%4])+Vector3.up*.85f;return true;
            }
            return false;
        }
        Vector3 RiderPoint()
        {
            var pose=CarPose(CarPosition(berth/4));
            return origin+pose.position+pose.rotation*(Vector3.up*footHeight+Berths[berth%4]);
        }
        public bool OccupiedBy(int id)
        {
            var session=Current;
            if(session==null)return riding && actor==id;
            for(int i=0;i<Slots;i++)if(session.CustomProperties[Slot(i)] is int owner && owner==id)return true;
            return false;
        }
        public void Release()
        {
            // Native ownership is released only by an explicit disembark or by the
            // server. A stale local claim must not eject a newly assigned rider.
            if(!NativeCabaretClient.Active && berth>=0 && claimRoom!=null && claimRoom==Current)
                Change(claimRoom,Slot(berth),actor,0);
            berth=-1;riding=false;pendingThrottle=false;rider=null;claimRoom=null;
        }
        bool ClearAisle(PlayerController pc,Vector3 floor)
        {
            foreach(var c in Physics.OverlapCapsule(floor+Vector3.up*.39f,floor+Vector3.up*1.39f,.30f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!c.transform.IsChildOf(pc.transform)&&!c.transform.IsChildOf(PlayerAvatar.instance.transform))return false;
            return true;
        }
        public bool Use(PlayerController pc,bool input,bool pressed,KeyCode key,out string hint)
        {
            hint="";var room=Current;var local=pc.rb.position-origin;
            // A place given by the server (the host seats waiting teams) is taken up here like one the player chose.
            if(berth<0&&NativeCabaretClient.Active&&room!=null)
                for(int i=0;i<Slots;i++)if(room.CustomProperties[Slot(i)] is int seated&&seated==CabaretNetwork.Actor){berth=i;actor=seated;claimRoom=room;claimUntil=Time.unscaledTime+3;riding=false;break;}
            float carAt=CarPosition(berth>=0?berth/4:0);
            var car=CarPose(carAt);
            var coach=car.position;
            var frame=car.rotation;
            var offsetInCoach=Quaternion.Inverse(frame)*(local-coach);
            if(berth>=0)
            {
                if(room!=claimRoom){Release();return false;}
                int owner=room==null?actor:room.CustomProperties[Slot(berth)] as int? ?? 0;
                if(!riding)
                {
                    hint=L.T("Посадка в вагон…");
                    // A berth the Event Server says is this player's is simply taken up. The night run seats its team and
                    // moves off in the same tick, and the body is put into the berth a moment after the seat is seen here:
                    // left to the claim's tests (standing train, body by the berth) such a seat was given up, the client
                    // asked to get off again and again while the train ran, and a rider let off was not aboard for the lock.
                    bool given=NativeCabaretClient.Active&&owner==actor;
                    if((owner!=0 && owner!=actor)||(!given&&(ControlSpeed>.12f||Time.unscaledTime>claimUntil||
                       Mathf.Abs(offsetInCoach.z)>2.9f || Mathf.Abs(offsetInCoach.x)>2.8f))){Release();return true;}
                    if(owner!=actor)return true;
                    footHeight=pc.col && pc.col.enabled?Mathf.Clamp(pc.rb.position.y-pc.col.bounds.min.y,0,1.1f):.10f;
                    rider=pc;riding=true;
                    var facing=Quaternion.LookRotation(frame*(Berths[berth%4].x>0?Vector3.left:Vector3.right));
                    travel(RiderPoint(),facing);
                    if(CameraAim.Instance)CameraAim.Instance.SetPlayerAim(facing,true);
                    pc.Kinematic(.10f);
                }
                if(owner!=actor || rider!=pc){Release();return false;}
                pc.MoveMult(0,.15f);pc.CrouchOverride(.15f);
                // On the quest's night run the express drives itself and the use key belongs to the lock in the carriage.
                if(QuestRooms.NightRun){pendingThrottle=false;hint=L.T("Ночной рейс   •   знаки над путями вводятся на замке");return true;}
                if(input)
                {
                    if(Input.GetKeyDown(KeyCode.Space))Request(0);
                    else if(Input.GetKeyDown(KeyCode.W))Request(-1);
                    else if(Input.GetKeyDown(KeyCode.S))Request(1);
                }
                bool moving=ControlSpeed>.10f;
                int departure=Departure;
                string action=moving?L.T("Затормозить"):departure<0?L.T("Поехать по Морозной линии"):L.T("Отправиться к кабаре");
                hint=key+"   "+action+L.T("     •     Держать ")+key+L.T(" или Q — сойти");
                if(!input)pendingThrottle=false;
                if(pressed)
                {
                    if(moving)Request(0);
                    else {pendingThrottle=true;throttlePressed=Time.unscaledTime;}
                }
                bool dismount=input && Input.GetKeyDown(KeyCode.Q);
                if(pendingThrottle)
                {
                    if(Input.GetKey(key) && Time.unscaledTime-throttlePressed>=.65f)
                    {pendingThrottle=false;dismount=true;}
                    else if(!Input.GetKey(key))
                    {pendingThrottle=false;if(!dismount)DepartFor(departure);}
                }
                if(Time.unscaledTime<showOrderUntil)hint=order+"   •   "+hint;
                else if(!moving&&departureLeft>0&&departureLeft<=NoticeSeconds+.5f)hint=L.T("Отправление через ")+Mathf.CeilToInt(departureLeft)+L.T(" с   •   ")+hint;
                if(dismount)
                {
                    // Leaving at Frost Halt must not cancel the rest of the trip.
                    pendingThrottle=false;
                    if(moving){Request(0);hint=L.T("Тормозим   •   Q — сойти после остановки");return true;}
                    if(NativeCabaretClient.Active){Change(room,Slot(berth),actor,0);return true;}
                    float beside=carAt-Berths[berth%4].z;
                    Vector3 Landing(float s)=>origin+track.At(s)+track.Frame(s)*new Vector3(-1.88f,.10f,0);
                    var nearest=Landing(beside);
                    // On the inside of a bend these points bunch up. Match the
                    // server's search along the path while staying near the seat.
                    foreach(float offset in new[]{0f,.82f,-.82f,1.60f,-1.60f,2f,-2f,2.4f,-2.4f,2.8f,-2.8f})
                    {
                        float exit=beside+offset;
                        var floor=Landing(exit);
                        if(Vector3.Distance(nearest,floor)>1.75f||!ClearAisle(pc,floor))continue;
                        Release();travel(floor+Vector3.up*(footHeight+.025f),Quaternion.LookRotation(track.Frame(exit)*Vector3.left));return true;
                    }
                    hint=L.T("На перроне нет места");
                }
                return true;
            }

            foreach(int end in Ends)
            {
                float station=end>0?0:track.South;
                var stop=track.At(station-Wheelbase);
                if(Mathf.Abs(local.x-(stop.x-3.23f))>1.1f || Mathf.Abs(local.z-stop.z)>1.2f || Mathf.Abs(local.y-stop.y)>3f)continue;
                bool docked=Mathf.Abs(track.Delta(progress,station))<.38f && ControlSpeed<.10f;
                hint=key+(docked?L.T("   Дать звонок к отправлению"):L.T("   Вызвать Ноэль-экспресс"));
                if(pressed)
                {
                    buttonTimes[end>0?0:1]=Time.unscaledTime;
                    if(docked)DepartFor(-end);else Request(end);
                }
                if(Time.unscaledTime<showOrderUntil)hint=order+"   •   "+hint;
                return true;
            }
            var lever=controller.position;
            if(Vector3.Distance(pc.rb.position,lever)<1.55f)
            {
                bool moving=ControlSpeed>.10f;
                hint=key+(moving?L.T("   Дёрнуть тормоз"):L.T("   Перевести реверс паровоза"));
                if(pressed){if(moving)Request(0);else DepartFor(Departure);}
                return true;
            }
            if(Mathf.Abs(offsetInCoach.x)<2.5f && Mathf.Abs(offsetInCoach.z)<2.38f && Mathf.Abs(offsetInCoach.y)<3.5f && ControlSpeed<.10f)
            {
                int best=-1;float distance=float.MaxValue;
                for(int i=0;i<Berths.Length;i++)
                {
                    if(room!=null && !(room.CustomProperties[Slot(i)] is int who && who==0))continue;
                    float d=(offsetInCoach-Berths[i]).sqrMagnitude;
                    if(d<distance){best=i;distance=d;}
                }
                hint=best<0?L.T("Вагон полон или готовится"):key+L.T("   Сесть в Ноэль-экспресс");
                if(pressed && best>=0)
                {
                    actor=room==null?1:CabaretNetwork.Actor;
                    if(room==null || Change(room,Slot(best),0,actor)){berth=best;claimRoom=room;claimUntil=Time.unscaledTime+3;}
                }
                return true;
            }
            return false;
        }
    }
}
