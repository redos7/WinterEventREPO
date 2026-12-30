using Newtonsoft.Json.Linq;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string PointsKey = "StarlightCabaret.moonPoints";
        const string RunKey = "StarlightCabaret.miniRun";
        const string FirstKey = "StarlightCabaret.firstRun";
        const int Lap = 12000, DetourLap = 18000, UnlockPoints = 15000;
        const float Arrival = 4.8f, ShutterTravelTime = 1.8f;

        sealed class MoonLine
        {
            internal Transform Lever, Bell, Arm, Red, Green, Station, Door, Markers, Hand;
            internal readonly Transform[] Blades = new Transform[2];
            internal AudioSource Switch, Chime, Arrival;
            internal Vector3 Home, Platform;
            internal float Radius, Curve, Lead, Travel, Throw, Lift, RingAt = -10;
            internal int SoloPoints, SoloRun, SoloFirst, PreviousRun, PreviousPoints;
            internal bool Ready, Arrived, PassageOpen;
        }
        MoonLine line;

        static int ReadRail(string key, int fallback) => CabaretNetwork.Online ?
            CabaretNetwork.Room?.CustomProperties[key] as int? ?? 0 : fallback;
        int Points => ReadRail(PointsKey,line.SoloPoints);
        int Departure => ReadRail(RunKey,line.SoloRun);
        int FirstTrain => ReadRail(FirstKey,line.SoloFirst);
        static int SinceRun(int now, int run) => run==0 ? int.MaxValue : unchecked(now-run);
        static bool OnBranch(int now, int run) => SinceRun(now,run)<UnlockPoints;

        void BuildMoonLine(Transform root, JObject data)
        {
            var layout = data["lock"]["stars"]["line"];
            var parts = data["miniature"];
            Transform Part(string name, string id, Vector3 pos)
            {
                var part = DrawParts(root,name,parts[id]);
                part.localPosition = pos;
                return part;
            }
            var m = line = new MoonLine {
                Radius = (float)parts["radius"], Curve = (float)parts["curve"], Lead = (float)parts["lead"],
                Home = V(layout["wall"]), Travel = (float)layout["travel"], Platform = V(parts["platform"]),
                Hand = Part("Platform clock","hand",V(parts["clockAt"])),
                Door = Part("Moon shutter","mural",V(layout["wall"])),
                Lever = Part("Brass points","handle",V(layout["lever"])),
                Bell = Part("Departure bell","chime",V(layout["bell"])),
                Arm = Part("Semaphore","arm",V(parts["mast"])),
                Red = Part("Signal stop","stop",V(parts["mast"])),
                Green = Part("Signal clear","clear",V(parts["mast"])),
                Markers = Part("Siding lamps","markers",Vector3.zero),
                Station = Part("Moon Halt","depot",V(parts["platform"])),
                Switch = Emitter(root,V(layout["lever"]),1.3f,6),
                Chime = Emitter(root,V(layout["bell"]),1.5f,7),
                Arrival = Emitter(root,V(layout["wall"]),2,10)
            };
            m.Door.gameObject.layer = gameObject.layer;
            m.Door.gameObject.AddComponent<BoxCollider>().size = V(layout["size"]);
            for (int i=0; i<2; ++i)
                m.Blades[i] = Part("Switch rail "+i,"blade",puzzle.Railway+new Vector3((2*i-1)*m.Radius,-.041f,0));
            m.Station.localPosition = m.Platform - Vector3.up*1.13f;
            m.Green.gameObject.SetActive(false);
            m.Markers.gameObject.SetActive(false);
            BuildSpecial(root,layout,parts);
        }

        void SelectLine(int old)
        {
            if (!CabaretNetwork.Online) line.SoloPoints = 1-old;
            else CabaretNetwork.Room?.SetCustomProperties(new Props {{PointsKey,1-old}},new Props {{PointsKey,old}});
        }

        // Reach the facing points at an exact lap boundary. Before the first
        // dispatch the train starts at the back, nine seconds from the switch.
        static int Schedule(int now, int opened, int last)
        {
            int next = unchecked(last==0 ? opened+9000 : last+DetourLap);
            int wait = unchecked(now+800-next);
            if (wait>0) next = unchecked(next+(int)(((long)wait+Lap-1)/Lap*Lap));
            return next==0 ? 1 : next;
        }

        void Dispatch(int old)
        {
            int next = Schedule(WinterNight.Clock,Opened,old);
            if (!CabaretNetwork.Online)
            {
                line.SoloRun = next;
                if (old==0) line.SoloFirst=next;
                return;
            }
            // The native world receives only a request and supplies the clock.
            var edit = new Props {{RunKey,NativeCabaretClient.Active ? 1 : next}};
            var expected = new Props {{RunKey,old}};
            if (!NativeCabaretClient.Active)
            {
                expected[PointsKey] = 1;
                if (old==0) edit[FirstKey]=next;
            }
            CabaretNetwork.Room?.SetCustomProperties(edit,expected);
        }

        void UpdateMoonLine(bool near, int now, float t)
        {
            var m=line;
            int points=Points, run=Departure, first=FirstTrain;
            bool busy=OnBranch(now,run);
            float firstAge=first==0 ? -1 : SinceRun(now,first)*.001f;
            bool arrived=firstAge>=Arrival;
            float drop = Mathf.SmoothStep(0,1,(firstAge-Arrival)/ShutterTravelTime);
            m.Door.localPosition=m.Home-Vector3.up*(m.Travel*drop);
            m.PassageOpen=drop>=1;
            if (m.Ready && near)
            {
                if (m.PreviousPoints!=points && clips.TryGetValue("places-points",out var click))
                    m.Switch.PlayOneShot(click,.43f);
                if (m.PreviousRun!=run && busy)
                {
                    m.RingAt=t;
                    if (clips.TryGetValue("places-departure",out var bell)) m.Chime.PlayOneShot(bell,.43f);
                }
                if (!m.Arrived && arrived && clips.TryGetValue("places-arrival",out var music))
                    m.Arrival.PlayOneShot(music,.54f);
            }
            m.Ready=true;
            m.PreviousRun=run;
            m.PreviousPoints=points;
            m.Arrived=arrived;
            float amount=m.Throw=!near ? points : Mathf.MoveTowards(m.Throw,points,Time.unscaledDeltaTime*3.7f);
            m.Lever.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-37,37,amount));
            m.Blades[0].localRotation=Quaternion.Euler(0,10*(1-amount),0);
            m.Blades[1].localRotation=Quaternion.Euler(0,-10*(1-amount),0);
            float ring=t-m.RingAt;
            m.Bell.localRotation=Quaternion.Euler(0,0,ring<2 ? 41*Mathf.Sin(18*ring)*Mathf.Exp(-2.7f*ring) : 0);
            bool green=busy && SinceRun(now,run)<3300;
            if (green!=m.Green.gameObject.activeSelf)
            {
                m.Green.gameObject.SetActive(green);
                m.Red.gameObject.SetActive(!green);
                m.Arm.localRotation=Quaternion.Euler(0,0,green ? -52 : 0);
            }
            if (m.Markers.gameObject.activeSelf!=(points!=0)) m.Markers.gameObject.SetActive(points!=0);
            // The counterweighted model rises as the lever moves. Keep the
            // discovered station above the table on subsequent services.
            float raised=arrived ? 1 : points;
            m.Lift=near ? Mathf.MoveTowards(m.Lift,raised,Time.unscaledDeltaTime*1.13f) : raised;
            m.Station.localPosition=m.Platform-Vector3.up*(1.13f*(1-Mathf.SmoothStep(0,1,m.Lift)));
            if (!near) return;
            float speed=m.Radius*Mathf.PI/6;
            float half=m.Lead+m.Curve*Mathf.PI/2+(m.Radius-m.Curve);
            float time=SinceRun(now,run)*.001f;
            float along;
            if (run==0 || time<0 || time>=15)
            {
                int elapsed=unchecked(run==0 ? now-Opened-9000 : now-run-(time>=15 ? DetourLap : 0));
                along=(elapsed%Lap)*.001f*speed;
                for(int i=0;i<3;i++) MainTrack(puzzle.Train[i],(along-i*.65f)/m.Radius-Mathf.PI/2);
                return;
            }
            // Brake with constant deceleration, dwell for 2.4 s, then follow
            // the mirrored curve. All cars use distance behind the engine.
            float brake=2*(Arrival-half/speed);
            float Outbound(float seconds)
            {
                float remaining=Arrival-seconds;
                return remaining>=brake ? seconds*speed : half-.5f*speed*remaining*remaining/brake;
            }
            along=time<Arrival ? Outbound(time) : time<12-Arrival ? half :
                time<12 ? 2*half-Outbound(12-time) : 2*half+(time-12)*speed;
            for(int i=0;i<3;i++) Siding(puzzle.Train[i],along-i*.65f,half);
        }

        void MainTrack(Transform car, float a)
        {
            car.localPosition=puzzle.Railway+line.Radius*new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            car.localRotation=Quaternion.Euler(0,90+a*Mathf.Rad2Deg,0);
        }

        void Siding(Transform car, float distance, float half)
        {
            if (distance<0) { MainTrack(car,distance/line.Radius-Mathf.PI/2); return; }
            if (distance>2*half) { MainTrack(car,(distance-2*half)/line.Radius+Mathf.PI/2); return; }
            bool outbound=distance<=half;
            float d=outbound ? distance : 2*half-distance;
            float a=Mathf.Clamp((d-line.Lead)/line.Curve,0,Mathf.PI/2);
            float run=Mathf.Max(0,d-line.Lead-line.Curve*Mathf.PI/2);
            float x=line.Radius-line.Curve+line.Curve*Mathf.Cos(a)-run;
            float z=Mathf.Min(d,line.Lead)+line.Curve*Mathf.Sin(a);
            car.localPosition=puzzle.Railway+new Vector3(outbound ? -x : x,0,z);
            car.localRotation=Quaternion.Euler(0,outbound ? a*Mathf.Rad2Deg : 180-a*Mathf.Rad2Deg,0);
        }

        bool TryMoonLine(Vector3 at, Vector3 body, Transform eye, bool pressed, KeyCode key, out string hint)
        {
            hint="";
            if (line==null || Observed!=puzzle.Target || TurnAge(WinterNight.Clock,Opened)<StarDelay+StarTravelTime) return false;
            float Score(Transform control)
            {
                var pos=control.localPosition;
                if (body.z>pos.z+.4f || (body-pos).sqrMagnitude>1.8f*1.8f) return -1;
                return Vector3.Dot(eye.forward,transform.TransformDirection((pos-at).normalized));
            }
            float left=Score(line.Lever), right=Score(line.Bell);
            if (Mathf.Max(left,right)<.79f) return false;
            int run=Departure, points=Points;
            if (OnBranch(WinterNight.Clock,run))
            {
                hint=key+L.T("   Следить за поездом");
                if (line.Arrived) hint+=line.PassageOpen ? L.T("    Проход с луной открыт") : "    "+L.T("Панно с луной опускается");
                if (pressed)
                {
                    if (scope==null) scope=MakeScope();
                    scope.Console=scope.Reference=false;
                    scope.Follow=true;
                    ScopeFrame(key);
                    scope.Overlay.gameObject.SetActive(true);
                    ControlTrain(body,false);
                    hint="";
                }
            }
            else if (left>right)
            {
                hint=key+(points==0 ? L.T("   Перевести стрелку к Луне") : L.T("   Вернуть стрелку на круг    Звонок справа"));
                if (pressed) SelectLine(points);
            }
            else if (points==0) hint=L.T("Сначала переведите стрелку слева к Луне");
            else
            {
                hint=key+L.T("   Позвонить и отправить поезд к Луне");
                if (pressed) Dispatch(run);
            }
            return true;
        }

        void ControlTrain(Vector3 body, bool pressed)
        {
            int ms=SinceRun(WinterNight.Clock,Departure);
            if (pressed || WorldKeys.Down(KeyCode.Escape) || ms>=UnlockPoints ||
                (body-puzzle.Railway).sqrMagnitude>3.8f*3.8f || Observed!=puzzle.Target)
            {
                CloseScope();
                return;
            }
            ScopeFrame();
            if (scope.Status) scope.Status.text=ms<0 ?
                L.T("До стрелки, с") + "  " + Mathf.CeilToInt(-ms*.001f) :
                ms<Arrival*1000 ? L.T("Поезд идёт к Лунной станции") :
                line.PassageOpen ? L.T("За панно с луной открылся тайный зал") : L.T("Панно с луной опускается");
        }

        void RenderTrain(Camera lens)
        {
            Vector3 engine=puzzle.Train[0].localPosition;
            float back=Mathf.SmoothStep(0,1,(engine.z-puzzle.Railway.z-.95f)/1.09f);
            var from=new Vector3(engine.x,-1.324f,engine.z-.51f-.43f*back);
            var target=engine+new Vector3(0,.18f,.08f*back);
            lens.nearClipPlane=.245f;
            lens.fieldOfView=64+back*7;
            lens.transform.SetPositionAndRotation(transform.TransformPoint(from),
                Quaternion.LookRotation(transform.TransformDirection(target-from),transform.up));
            lens.Render();
        }
    }
}
