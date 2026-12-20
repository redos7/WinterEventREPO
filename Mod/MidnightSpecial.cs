using Newtonsoft.Json.Linq;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string MidnightPrefix = "StarlightCabaret.nightRide.";
        const string TicketKey = MidnightPrefix+"step", CallKey = MidnightPrefix+"call", TripKey = MidnightPrefix+"start";
        static readonly string[] PassengerKeys = { MidnightPrefix+"left", MidnightPrefix+"right" };

        sealed class Special
        {
            internal Vector3 Punch, Gate, Dock, Face;
            internal float Radius, Straight, Spacing, Boarding, Duration, Approach;
            internal Transform Hammer, Hour, Blind, Engine, Coach, Cavern, Drive, Link;
            internal readonly Transform[] Tickets=new Transform[2], Seals=new Transform[2];
            internal readonly Vector3[] Counter=new Vector3[2];
            internal AudioSource Press, Bell, Voice, Wheels;
            internal Light Head, Lamp;
            internal int SoloStep, SoloCall, SoloTrip, LastStep=-1, LocalSeat=-1;
            internal readonly int[] SoloSeats=new int[2];
            internal float Stamped=-10, Angle=270, Offset, Yaw;
            internal bool Rolling;
        }

        Special special;
        int TicketStep => ReadRail(TicketKey,special.SoloStep);
        int Summoned => ReadRail(CallKey,special.SoloCall);
        int TripStart => ReadRail(TripKey,special.SoloTrip);
        int Passenger(int slot) => ReadRail(PassengerKeys[slot],special.SoloSeats[slot]);
        static int Visitor => CabaretNetwork.Online ? CabaretNetwork.Actor : 1;
        static int Stamp() { int now=WinterNight.Clock; return now==0 ? 1 : now; }

        static void TrainDefaults(Props defaults, Props current)
        {
            if (!current.ContainsKey(TicketKey)) defaults[TicketKey]=0;
            if (!current.ContainsKey(CallKey)) defaults[CallKey]=0;
            if (!current.ContainsKey(TripKey)) defaults[TripKey]=0;
            if (!current.ContainsKey(RouteKey)) defaults[RouteKey]=0;
            if (!current.ContainsKey(BirdsKey)) defaults[BirdsKey]=0;
            if (!current.ContainsKey(MusicKey)) defaults[MusicKey]=0;
            var room=CabaretNetwork.Room;
            int start=current[TripKey] as int? ?? 0;
            var n=instance ? instance.special : null;
            var route=(NightRoute)(current[RouteKey] as int? ?? 0);
            bool returned=n!=null && start!=0 && TurnAge(WinterNight.Clock,start)>=BoardingTime(n,route)+RideTime(n,route);
            var edit=new Props();
            var expected=new Props {{TripKey,start}};
            foreach (string key in PassengerKeys)
            {
                if (!current.ContainsKey(key)) { defaults[key]=0; continue; }
                int owner=current[key] as int? ?? 0;
                if (owner!=0 && (returned || !room.Players.ContainsKey(owner)))
                {
                    edit[key]=0;
                    expected[key]=owner;
                }
            }
            if (returned)
            {
                expected[RouteKey]=(int)route;
                edit[TripKey]=0;
                edit[RouteKey]=(int)ArrivalRoute(route);
            }
            if (edit.Count>0) room.SetCustomProperties(edit,expected);
        }

        void BuildSpecial(Transform root,JToken layout,JToken data)
        {
            var track=layout["ride"];
            var kit=data["night"];
            Transform Part(string label,JToken parts,Vector3 at)
            {
                var tr=DrawParts(root,label,parts);
                tr.localPosition=at;
                return tr;
            }
            var n=special=new Special {
                Gate=V(track["platform"]), Dock=V(track["dock"]), Punch=V(track["punch"]), Face=V(track["clock"]),
                Straight=(float)track["straight"],Radius=(float)track["radius"],Spacing=(float)track["spacing"],
                Boarding=(float)track["boarding"],Duration=(float)track["duration"],Approach=(float)track["approach"]
            };
            n.Hammer=Part("Ticket punch",data["punch"],n.Punch);
            n.Hour=Part("Station hour hand",kit["hour"],n.Face);
            n.Blind=Part("Midnight shutter",kit["blind"],new Vector3(n.Gate.x,-2.38f,-13.51f));
            n.Cavern=ArtPart(root,"Aurora viaduct","route");
            n.Engine=ArtPart(root,"Crescent locomotive","engine");
            n.Coach=ArtPart(root,"Midnight carriage","coach");
            n.Drive=ArtPart(n.Engine,"Driving rods","rod");
            n.Link=ArtPart(n.Coach,"Coupling rods","rod");
            var steam=Smoke(n.Engine,new Vector3(1.067f,1.09f,0),16,.51f);
            if (steam)
            {
                var plume=steam.main;
                plume.startSize=new ParticleSystem.MinMaxCurve(.13f,.228f);
                plume.startColor=new Color(.75f,.875f,1,.48f);
                var nozzle=steam.shape;
                nozzle.radius=.117f;
            }
            for(int i=0;i<2;i++)
            {
                var item=data["tickets"][i];
                n.Counter[i]=V(item["at"]);
                n.Tickets[i]=Part("Moon ticket "+i,item["paper"],n.Counter[i]);
                n.Seals[i]=Part("Punch mark "+i,kit["seal"],n.Counter[i]);
                n.Seals[i].gameObject.SetActive(false);
            }
            BuildVillage(track["village"]);
            n.Press=Emitter(root,n.Punch,1.4f,5);
            n.Bell=Emitter(root,n.Face,2.2f,12);
            n.Voice=Emitter(n.Engine,Vector3.zero,3.7f,15);
            n.Wheels=Emitter(n.Coach,new Vector3(0,-.86f,0),1.8f,8);
            if (clips.TryGetValue("places-railbeat",out var loop)) n.Wheels.clip=loop;
            n.Wheels.loop=true;
            Light Glow(Transform parent,Vector3 at,float power,float range)
            {
                var light=new GameObject("Carriage lamp").AddComponent<Light>();
                light.transform.SetParent(parent,false);
                light.transform.localPosition=at;
                light.type=LightType.Point;
                light.color=new Color(1,.677f,.343f);
                light.range=range;
                light.intensity=power;
                return light;
            }
            n.Head=Glow(n.Engine,new Vector3(1.99f,-.19f,0),2.12f,4.5f);
            n.Lamp=Glow(n.Coach,new Vector3(0,.92f,0),1.51f,3.91f);
            n.Engine.gameObject.SetActive(false);
            n.Coach.gameObject.SetActive(false);
            n.Cavern.gameObject.SetActive(false);
        }

        void AdvanceClock(int step)
        {
            int stamp=Stamp();
            if (!CabaretNetwork.Online)
            {
                special.SoloStep=step+1;
                if (step==4) special.SoloCall=stamp;
                return;
            }
            var edit=new Props {{TicketKey,step+1}};
            if (step==4 && !NativeCabaretClient.Active) edit[CallKey]=stamp;
            CabaretNetwork.Room?.SetCustomProperties(edit,new Props {{TicketKey,step}});
        }

        void ChangePassenger(int slot,bool board)
        {
            int actor=Visitor;
            int value=board ? actor : 0;
            if (!CabaretNetwork.Online)
            {
                special.SoloSeats[slot]=value;
                special.SoloTrip=board ? Stamp() : 0;
                return;
            }
            string key=PassengerKeys[slot];
            var edit=new Props {{key,value}};
            var expected=new Props {{key,board ? 0 : actor}};
            if (!NativeCabaretClient.Active)
            {
                int start=TripStart;
                expected[TripKey]=start;
                expected[RouteKey]=(int)Journey;
                if (board && start==0) edit[TripKey]=Stamp();
                if (!board && Passenger(1-slot)==0)
                {
                    expected[PassengerKeys[1-slot]]=0;
                    edit[TripKey]=0;
                }
            }
            CabaretNetwork.Room?.SetCustomProperties(edit,expected);
        }

        // Distances along one closed oval. Both clocks use the same three-second
        // acceleration and braking ramps, including on native late joins.
        float SpecialDistance(int now)
        {
            var n=special;
            float arrival=Mathf.Clamp01(TurnAge(now,Summoned)/n.Approach);
            if (arrival<1) return -16*(1-arrival)*(1-arrival);
            var route=Journey;
            float duration=RideTime(n,route);
            float t=Mathf.Clamp(TurnAge(now,TripStart)-BoardingTime(n,route),0,duration);
            float left=duration-t;
            float area=t<3 ? t*t/6 : left<3 ? duration-3-left*left/6 : t-1.5f;
            float half=n.Straight+Mathf.PI*n.Radius;
            return (LeavingVillage(route) ? half : 0)+2*half*area/(n.Duration-3);
        }

        Vector3 RailPose(float distance,float along,out Quaternion facing)
        {
            var n=special;
            float half=n.Straight+Mathf.PI*n.Radius;
            float d=Mathf.Repeat(distance+n.Straight*.5f,2*half);
            int sign=d<half ? 1 : -1;
            if (sign<0) d-=half;
            float a=Mathf.Max(0,d-n.Straight)/n.Radius;
            float c=Mathf.Cos(a),s=Mathf.Sin(a);
            facing=Quaternion.Euler(0,(sign<0 ? 180 : 0)-a*Mathf.Rad2Deg,0);
            float x=Mathf.Min(d,n.Straight)-n.Straight*.5f+n.Radius*s+along*c;
            float z=-n.Radius*c+along*s;
            return n.Dock+new Vector3(sign*x,0,n.Radius+sign*z);
        }

        Vector3 NightSeat(int slot,int now)
        {
            return RailPose(SpecialDistance(now),(slot==0 ? -1 : 1)*special.Spacing,out _);
        }

        void UpdateSpecial(bool audible,Vector3 at,int now,float t)
        {
            var n=special;
            int step=TicketStep, call=Summoned, start=TripStart;
            bool moving=start!=0;
            float age=TurnAge(now,start);
            var route=Journey;
            if (moving && !CabaretNetwork.Online && age>=BoardingTime(n,route)+RideTime(n,route))
            {
                route=ArrivalRoute(route);
                village.SoloRoute=(int)route;
                n.SoloSeats[0]=n.SoloSeats[1]=n.SoloTrip=0;
                moving=false;
            }
            bool here=audible && (at-n.Gate).sqrMagnitude<100;
            bool visible=audible && call!=0 && (here || moving || at.z>n.Gate.z);
            // The postmaster's viewing lens can visit the village before the train is summoned.
            float flight=scope!=null && scope.Owl && scope.Open ? MailAge(OwlSent) : -1;
            bool showTown=visible || (flight>4.33f && flight<15.58f);
            if (showTown!=n.Cavern.gameObject.activeSelf)
            {
                n.Cavern.gameObject.SetActive(showTown);
                if (showTown) n.Cavern.GetComponent<Renderer>().enabled=true;
            }
            if (visible!=n.Coach.gameObject.activeSelf)
            {
                foreach (var tr in new[]{n.Engine,n.Coach})
                {
                    tr.gameObject.SetActive(visible);
                    if (visible) tr.GetComponent<Renderer>().enabled=true;
                }
                if (visible) n.Head.enabled=n.Lamp.enabled=true;
            }
            if (n.LastStep!=step)
            {
                if (n.LastStep>=0 && step>n.LastStep && here)
                {
                    if (step<=2)
                    {
                        n.Stamped=t;
                        if (clips.TryGetValue("places-punch",out var punch)) n.Press.PlayOneShot(punch,.59f);
                    }
                    else if (clips.TryGetValue(step==5 ? "places-twelve" : "places-dial",out var bell))
                        n.Bell.PlayOneShot(bell,step==5 ? .53f : .65f);
                }
                n.LastStep=step;
            }
            if (here || visible)
            {
                float phase=t-n.Stamped;
                float press=Mathf.Clamp01(1-Mathf.Abs(phase-.193f)/.094f);
                n.Hammer.localPosition=n.Punch+Vector3.up*(.098f-.098f*press);
                for(int i=0;i<2;i++)
                {
                    bool stamping=step==i+1 && phase<.386f;
                    float amount=stamping ? Mathf.SmoothStep(0,1,Mathf.Min(phase,.386f-phase)/.137f) : 0;
                    var ticket=Vector3.Lerp(n.Counter[i],n.Punch+Vector3.up*.004f,amount);
                    ticket.y+=.123f*Mathf.Sin(amount*Mathf.PI);
                    n.Tickets[i].localPosition=ticket;
                    n.Seals[i].localPosition=ticket;
                    bool marked=step>i && (!stamping || phase>=.193f);
                    if(n.Seals[i].gameObject.activeSelf!=marked) n.Seals[i].gameObject.SetActive(marked);
                }
                float target=270+30*Mathf.Max(0,step-2);
                n.Angle=Mathf.MoveTowards(n.Angle,target,Time.unscaledDeltaTime*135);
                line.Hand.localRotation=Quaternion.Euler(n.Angle,0,0);
                n.Hour.localRotation=Quaternion.Euler((n.Angle-360)/12,0,0);
                n.Blind.localPosition=new Vector3(n.Gate.x,-2.38f-2.69f*Mathf.SmoothStep(0,1,TurnAge(now,call)/1.84f),-13.51f);
            }
            if (showTown) UpdateVillage(now,t);
            if (!visible) { n.Rolling=false; return; }
            village.Lights.Draw(at,village,t,village.PreviousMask);
            float d=SpecialDistance(now);
            n.Coach.localPosition=RailPose(d,0,out var frame);
            n.Coach.localRotation=frame;
            n.Engine.localPosition=RailPose(d+4.08f,0,out frame);
            n.Engine.localRotation=frame;
            // One turn per wheel circumference. Both pairs use the same crank throw.
            float crank=d/.264f;
            n.Drive.localPosition=n.Link.localPosition=new Vector3(.113f*Mathf.Cos(crank),-1.127f-.113f*Mathf.Sin(crank),0);
            float run=age-BoardingTime(n,route);
            float duration=RideTime(n,route);
            bool rolling=moving && run>=0 && run<duration;
            float pace=rolling ? Mathf.Clamp01(Mathf.Min(run,duration-run)/3) : Mathf.Clamp01(1-TurnAge(now,call)/n.Approach);
            if (rolling && !n.Rolling && run<1 && clips.TryGetValue("places-whistle",out var whistle))
                n.Voice.PlayOneShot(whistle,.48f);
            n.Rolling=rolling;
            if (pace>0)
            {
                n.Wheels.pitch=.39f+.73f*pace;
                n.Wheels.volume=.041f+.263f*pace;
                if (!n.Wheels.isPlaying && n.Wheels.clip) n.Wheels.Play();
            }
            else if (n.Wheels.isPlaying) n.Wheels.Stop();
        }

        bool TrySpecial(Vector3 at,Vector3 body,Transform eye,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            var n=special;
            int now=WinterNight.Clock;
            if (!line.Arrived || SinceRun(now,FirstTrain)<6600) return false;
            if (body.z> -10 && TicketStep==5) return TryVillage(at,body,eye,pressed,key,out hint);
            if (body.x>1.08f || body.x< -3.05f) return false;
            float Score(Vector3 pos) => Vector3.Dot(eye.forward,transform.TransformDirection((pos-at).normalized));
            int step=TicketStep;
            float dx=body.x-n.Face.x, dz=body.z-n.Face.z;
            if (dx*dx+dz*dz<2.72f)
            {
                float clock=Score(n.Face);
                float punch=Mathf.Max(Score(n.Punch+Vector3.up*.22f),Score(n.Counter[Mathf.Min(step,1)]));
                if (Mathf.Max(clock,punch)>.85f)
                {
                    if (step>=5) hint=L.T("Полночь. Посадка справа от часов.");
                    else if (clock>punch && step<2) hint=L.T("Сначала пробейте оба билета на стойке");
                    else if (clock<=punch && step>=2) hint=L.T("Билеты готовы. Переведите часы на полночь.");
                    else
                    {
                        hint=key+(step==0 ? L.T("   Пробить первый билет") : step==1 ? L.T("   Пробить второй билет") :
                            L.T("   Перевести часы на пять минут") + "    23:"+(45+5*(step-2)));
                        if (pressed) AdvanceClock(step);
                    }
                    return true;
                }
            }
            return TryPlatform(false,body,Score(n.Gate+new Vector3(0,.61f,1.09f)),pressed,key,out hint);
        }

        int NightSlot(int actor)
        {
            if (special==null || actor<=0) return -1;
            return Passenger(0)==actor ? 0 : Passenger(1)==actor ? 1 : -1;
        }

        internal static bool OnSpecial(int actor) => instance && actor>0 &&
            (instance.SkyPilot==actor || instance.NightSlot(actor)>=0);

        internal static bool NightCenter(int actor,out Vector3 world)
        {
            world=default;
            var p=instance;
            if (!p) return false;
            if (actor>0 && actor==p.SkyPilot && p.SkyStart!=0)
            {
                world=p.transform.TransformPoint(p.PilotPosition());
                return true;
            }
            int slot=p.NightSlot(actor);
            if (slot<0) return false;
            world=p.transform.TransformPoint(p.NightSeat(slot,WinterNight.Clock));
            return true;
        }

        internal static void CarrySpecial()
        {
            var p=instance;
            if (!p || p.special==null || !p.estate.Visible || NativeCabaretClient.Active) return;
            var n=p.special;
            var pc=PlayerController.instance;
            if (!pc || !pc.rb || !pc.isActiveAndEnabled) return;
            if (p.air.Seated && p.SkyPilot==Visitor)
            {
                pc.Kinematic(.10f);
                pc.rb.MovePosition(p.transform.TransformPoint(p.PilotPosition())-Vector3.up*p.air.Offset);
                return;
            }
            if (n.LocalSeat<0 || p.NightSlot(Visitor)!=n.LocalSeat) return;
            var target=p.transform.TransformPoint(p.NightSeat(n.LocalSeat,WinterNight.Clock))-Vector3.up*n.Offset;
            pc.Kinematic(.10f);
            pc.rb.MovePosition(target);
        }

        internal static bool RideSpecial(PlayerController pc,bool pressed,KeyCode key,System.Action<Vector3,Quaternion> travel,out string hint)
        {
            hint="";
            var p=instance;
            if (!p || p.special==null) return false;
            var n=p.special;
            int slot=p.NightSlot(Visitor);
            if (slot<0)
            {
                if (n.LocalSeat>=0 && !NativeCabaretClient.Active)
                {
                    bool atVillage=LeavingVillage(p.Journey);
                    var gate=atVillage ? p.village.Gate : n.Gate;
                    var exit=gate+Vector3.right*((n.LocalSeat==0)!=atVillage ? -n.Spacing : n.Spacing);
                    travel(p.transform.TransformPoint(exit)-Vector3.up*n.Offset,Quaternion.Euler(0,180,0));
                }
                n.LocalSeat=-1;
                return false;
            }
            int now=WinterNight.Clock;
            p.RailPose(p.SpecialDistance(now),0,out var facing);
            float yaw=facing.eulerAngles.y;
            if (n.LocalSeat!=slot)
            {
                n.LocalSeat=slot;
                if (!NativeCabaretClient.Active)
                {
                    n.Offset=pc.col && pc.col.enabled ? pc.col.bounds.center.y-pc.rb.position.y : 0;
                    travel(p.transform.TransformPoint(p.NightSeat(slot,now))-Vector3.up*n.Offset,Quaternion.identity);
                    pc.Kinematic(.1f);
                }
                if (CameraAim.Instance) CameraAim.Instance.SetPlayerAim(facing,true);
            }
            else if (CameraAim.Instance)
            {
                // Apply only the turn since the last frame, preserving the rider's free look.
                CameraAim.Instance.AdditiveAimX(Mathf.DeltaAngle(n.Yaw,yaw));
            }
            n.Yaw=yaw;
            pc.MoveMult(0,.15f);
            pc.CrouchOverride(.15f);
            hint=p.OnBoard(slot,now,pressed,key);
            return true;
        }
    }
}
