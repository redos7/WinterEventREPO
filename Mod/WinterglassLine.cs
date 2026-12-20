using System;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class WinterglassLine
    {
        const string Prefix="StarlightCabaret.rail.";
        static readonly string[] Keys={"ticket","west","north","east","trip","firstArrival","globe","tap"};
        static readonly string[] RoomKeys=Keys.Select(key=>Prefix+key).ToArray();
        readonly int[] solo=new int[Keys.Length];
        readonly Vector3[] stations;
        readonly Transform venue;
        internal static int SaleStamp=>(int?)NativeCabaretClient.Festive?["ticket_at"]??0;
        internal static float SaleAge=>PostRules.Age(Clock,SaleStamp);
        readonly Transform engine,screen,village;
        readonly Transform[] mirrors,beams;
        readonly MeshRenderer[] beamRenderers;
        readonly Vector3 engineHome,doorHome;
        internal Transform Engine=>engine;
        internal Transform Village=>village;
        internal int Illuminated {get;private set;}
        readonly EstateCue[] turns={new EstateCue("rail0"),new EstateCue("rail1"),new EstateCue("rail2"),new EstateCue("rail3")};
        internal float PrintAge=>turns[0].Age;
        internal float SemaphoreAngle {get;private set;}
        int sounded;
        // The eddy has its own clock. A new winding clears it atomically.
        internal int TapStamp=>Read(7);
        internal float TapAge=>PostRules.Age(Clock,TapStamp);
        static bool Online=>CabaretNetwork.Online;
        static int Clock=>EstateCue.Clock;
        public WinterglassLine(VenueModel hall)
        {
            stations=hall.RailStations;
            Transform root=venue=hall.Root.transform;
            engine=root.Find("Winterglass locomotive");screen=root.Find("Lost luggage screen");village=root.Find("Keepsake village");
            mirrors=Enumerable.Range(1,3).Select(i=>root.Find("Prism mirror "+i)).ToArray();
            beams=Enumerable.Range(0,4).Select(i=>root.Find("Moonbeam "+i)).ToArray();
            if(stations.Length!=6 || !engine || !screen || !village || mirrors.Any(t=>!t) || beams.Any(t=>!t))
                throw new InvalidOperationException("Incomplete Winterglass line");
            beamRenderers=beams.Select(t=>t.GetComponent<MeshRenderer>()).ToArray();
            engineHome=engine.localPosition;doorHome=screen.localPosition;
            var door=screen.gameObject.AddComponent<BoxCollider>();door.center=Vector3.up*1.39f;door.size=new Vector3(2.76f,2.78f,.71f);
        }
        public static void Defaults(Props pending,Props current)
        {
            foreach(string key in Keys)if(!current.ContainsKey(Prefix+key))pending[Prefix+key]=0;
        }
        internal float Age(int id)=>PostRules.Age(Clock,Read(id));
        internal int Read(int id)=>Online?(CabaretNetwork.Room.CustomProperties[RoomKeys[id]] as int? ?? 0):solo[id];
        void Write(int id,int expected,int value,bool first=false)
        {
            if(!Online)
            {
                if(solo[id]!=expected)return;
                if(id<4)turns[id].Mark(null,Clock);
                if(id==6)solo[7]=0;
                solo[id]=value;if(first)solo[5]=value;return;
            }
            string key=Prefix+Keys[id];
            var edit=new Props{{key,value}};
            if(NativeCabaretClient.Active){
                // A first departure also edits firstArrival on Photon. The native
                // server derives this timestamp and accepts only the trip intent.
                CabaretNetwork.Room.SetCustomProperties(edit,new Props{{key,expected}});
                return;
            }
            if(id<4)turns[id].Mark(edit,Clock);
            if(id==6)edit[RoomKeys[7]]=0;
            var previous=new Props{{key,expected}};
            // Check signal state at the server as the bell and the mirrors can be used simultaneously.
            if(id>=1 && id<=3)previous[Prefix+Keys[5]]=0;
            if(first)
            {
                edit[Prefix+Keys[5]]=value;
                previous[Prefix+Keys[5]]=0;
                for(int i=0;i<=3;i++)previous[Prefix+Keys[i]]=1;
            }
            CabaretNetwork.Room.SetCustomProperties(edit,previous);
        }
        void Tap(int winding,int now)
        {
            int old=TapStamp;
            if(PostRules.Age(now,old)<.65f)return;
            if(!Online){solo[7]=now;return;}
            string key=RoomKeys[7];
            // Native accepts only an intent for this winding. In Photon,
            // compare both clocks so a delayed tap cannot cross a rewind.
            var expected=new Props{{key,old}};
            if(!NativeCabaretClient.Active)expected[RoomKeys[6]]=winding;
            CabaretNetwork.Room.SetCustomProperties(new Props{{key,NativeCabaretClient.Active?winding:now}},expected);
        }
        public void RefreshGate()
        {
            int first=Read(5);
            float progress=first==0?0:Mathf.Clamp01((PostRules.Age(Clock,first)-4.5f)/1.4f);
            // Move the collider along with the luggage so other visitors see the same doorway.
            screen.localPosition=doorHome+Vector3.right*(3.05f*Mathf.SmoothStep(0,1,progress));
        }
        public void Tick(Action<int> play)
        {
            int now=Clock,trip=Read(4),first=Read(5);
            bool powered=Read(0)!=0;
            Illuminated=powered?0:-1;
            bool lit=powered;
            float lastTurn=float.PositiveInfinity;
            int correctCount=0;
            for(int i=0;i<4;i++)
            {
                // An incorrectly angled mirror sends real light to a dead end.
                beamRenderers[i].enabled=lit;
                if(i==0){beams[i].localScale=new Vector3(2.54f,1,1);continue;}
                bool correct=Read(i)==1;
                float incomingTurn=i==1?-90:i==2?0:90;
                float angle=correct?incomingTurn:incomingTurn+180;
                float length=correct?(i==1?3.3f:i==2?3f:4.58f):(i==1?2.25f:i==2?2.48f:1.59f);
                beams[i].localScale=new Vector3(length,1,1);
                beams[i].localRotation=Quaternion.Euler(0,angle,0);
                float face=i==3?45:-45;
                var target=Quaternion.Euler(0,correct?face:face+90,0);
                var mirror=mirrors[i-1];
                var from=Quaternion.Euler(0,correct?face+90:face,0);
                float turnAge=turns[i].Age;
                lastTurn=Mathf.Min(lastTurn,turnAge);
                if(correct)correctCount++;
                mirror.localRotation=Quaternion.RotateTowards(from,target,315*Mathf.Min(1,turnAge));
                bool settled=Quaternion.Angle(mirror.localRotation,target)<.1f;
                beamRenderers[i].enabled=lit && settled;
                if(lit)Illuminated=i;
                lit=lit&&correct&&settled;
            }
            if(lit)Illuminated=4;
            // A newly lined-up signal waits for its last mirror to seat.
            SemaphoreAngle=first!=0?50:correctCount==3 && powered?
                Mathf.Clamp((lastTurn-90f/315)*120,0,50):0;
            float age=PostRules.Age(now,trip);
            float distance=0;
            if(trip!=0)
            {
                float t=Mathf.Clamp01(age/5.1f);
                distance=5.70f*Mathf.SmoothStep(0,1,t);
                if(age>7)distance*=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-7)/5.1f));
                if(sounded!=trip && age<1.2f){play(2);sounded=trip;}
            }
            engine.localPosition=engineHome+Vector3.right*distance;
            int wind=Read(6);float elapsed=PostRules.Age(now,wind);
            if(first!=0 && wind!=0){
                float u=Mathf.Clamp01(elapsed/12);
                village.localRotation=Quaternion.Euler(0,360*Mathf.SmoothStep(0,1,u),0);
            }
        }
        // The green clerk stands beside the separate free story punch.
        // Use the same reach and customer side of the counter as train_ticket.rs.
        internal static bool AtWindow(Vector3 pos,Vector3 press)
        {
            var clerk=press-Vector3.right*.74f;
            return pos.z>clerk.z-.15f && (pos-clerk).sqrMagnitude<=1.85f*1.85f;
        }
        internal static bool AimingAtClerk(Vector3 eye,Vector3 forward,Vector3 press)
        {
            var ray=press+new Vector3(-.71f,.37f,-.78f)-eye;
            float along=Vector3.Dot(ray,forward);
            return along>0 && (ray-forward*along).sqrMagnitude<=.29f*.29f;
        }
        public bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            bool window=AtWindow(pos,stations[0])&&NativeCabaretClient.Implements("train_ticket");
            if(window&&Camera.main)
            {
                var eye=Camera.main.transform;
                if(AimingAtClerk(venue.InverseTransformPoint(eye.position),venue.InverseTransformDirection(eye.forward),stations[0]))
                {
                    hint=key+L.T("   Купить билет на поезд   •   1 монета");
                    if(pressed)FestiveShop.Order(FestiveShop.TrainTicket);
                    return true;
                }
            }
            int closest=-1;float best=float.PositiveInfinity;
            for(int i=0;i<stations.Length;i++)
            {
                float d=Vector3.Distance(pos,stations[i]);
                // The bowl and pedestal are wider than the other machines.
                if(d<best && d<(i==5 ? 2.25f : 1.85f)){closest=i;best=d;}
            }
            if(closest<0)
            {
                if(window)hint=L.T("Посмотрите на кассира   •   Билет на поезд за 1 монету");
                return window;
            }
            int now=Clock;if(now==0)now=1;
            if(closest==0)
            {
                bool punched=Read(0)!=0;
                hint=punched?key+L.T("   Получить копию   •   ")+(Read(5)!=0?L.T("Путь к хранителю открыт"):L.T("Следуйте за лучом в леднике")):key+L.T("   Пробить билет последнего пассажира");
                if(window)hint+=L.T("   •   Билеты на поезд у кассира");
                if(pressed)Write(0,punched?1:0,1);
            }
            else if(closest<=3)
            {
                bool live=Read(0)!=0;
                hint=Read(5)!=0?L.T("Лунный сигнал закреплён"):live?key+L.T("   Повернуть призму   •   Следите за отражением"):L.T("Проектор не горит   •   Загляните в кассу");
                if(pressed && live && Read(5)==0){int old=Read(closest);Write(closest,old,1-old);}
            }
            else if(closest==4)
            {
                bool ready=Read(5)!=0 || (Read(0)!=0 && Read(1)==1 && Read(2)==1 && Read(3)==1);
                int last=Read(4);
                bool moving=last!=0 && PostRules.Age(now,last)<12.3f;
                hint=!ready?L.T("Сигнал отправления не горит   •   Идите за лучом в леднике"):moving?L.T("Последний поезд подходит к платформе 3"):key+L.T("   Дать звонок к отправлению");
                if(pressed && ready && !moving)Write(4,last,now,Read(5)==0);
            }
            else
            {
                if(Read(5)==0)return false;
                int last=Read(6);bool winding=last!=0 && PostRules.Age(now,last)<12;
                hint=winding?L.T("У маленького кабаре стоят два фонаря. Здесь кого-то ждали."):key+L.T("   Завести снежный шар смотрителя");
                if(winding && PostRules.Age(now,last)<10.3f){
                    hint=key+L.T("   Встряхнуть снег")+"  •  "+hint;
                    if(pressed)Tap(last,now);
                }
                else if(pressed && !winding)Write(6,last,now);
            }
            return true;
        }
    }
}
