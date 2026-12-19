using Newtonsoft.Json.Linq;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Shared with NightRoute in the native world. A call travels empty, without a boarding countdown.
        enum NightRoute { Loop, Stop, Return, FetchVillage, FetchHall }
        const string RouteKey=MidnightPrefix+"route", BirdsKey=MidnightPrefix+"birds", MusicKey=MidnightPrefix+"music";
        sealed class Village
        {
            internal Vector3 Gate, Globe;
            internal readonly Vector3[] Shelves=new Vector3[3];
            internal readonly Transform[] Birds=new Transform[3];
            internal readonly AudioSource[] Songs=new AudioSource[3];
            internal Transform Shade, Foxes, Bell;
            internal VillageLights Lights;
            internal AudioSource Chime, Box;
            internal int SoloRoute, SoloBirds, SoloMusic, PreviousMask=-1, PreviousTune;
            internal NightRoute PreviousRoute;
            internal float Rang=-5, Open;
        }

        Village village;
        NightRoute Journey => (NightRoute)ReadRail(RouteKey,village.SoloRoute);
        int Wound => ReadRail(BirdsKey,village.SoloBirds);
        int Tune => ReadRail(MusicKey,village.SoloMusic);
        static bool Fetching(NightRoute route) => route==NightRoute.FetchVillage || route==NightRoute.FetchHall;
        static bool LeavingVillage(NightRoute route) => route==NightRoute.Return || route==NightRoute.FetchHall;
        static NightRoute ArrivalRoute(NightRoute route) =>
            route==NightRoute.Stop || route==NightRoute.FetchVillage ? NightRoute.Return : NightRoute.Loop;
        static float RideTime(Special n,NightRoute route) => route==NightRoute.Loop ? n.Duration : (n.Duration+3)*.5f;
        static float BoardingTime(Special n,NightRoute route) => Fetching(route) ? 0 : n.Boarding;

        void BuildVillage(JToken layout)
        {
            var n=special;
            Transform Part(string name,string id,Vector3 position)
            {
                var tr=ArtPart(n.Cavern,name,id);
                tr.localPosition=position;
                return tr;
            }
            var v=village=new Village {Gate=V(layout["platform"]), Globe=V(layout["globe"])};
            Part("Songbird Square","town",Vector3.zero);
            v.Shade=Part("Moon cylinder","shade",v.Globe);
            v.Foxes=Part("Skating foxes","dance",v.Globe-Vector3.up*.32f);
            v.Bell=ArtPart(n.Coach,"Request bell","bell");
            v.Bell.localPosition=new Vector3(0,1.164f,.724f);
            v.Chime=Emitter(n.Coach,v.Bell.localPosition,1.83f,9);
            v.Box=Emitter(n.Cavern,v.Globe,3.21f,15);
            for (int i=0;i<3;i++)
            {
                var at=V(layout["birds"][i]);
                v.Shelves[i]=at;
                v.Birds[i]=ArtPart(n.Cavern,"Clockwork songbird "+i,"bird"+i);
                v.Birds[i].localPosition=at;
                v.Songs[i]=Emitter(n.Cavern,at,2.3f,7);
            }
            var sheet=new Mesh {name="Village lights"};
            owned.Add(sheet);
            v.Lights=new VillageLights(n.Cavern,GlowPaint(),sheet,v);
        }

        void Ring(NightRoute next)
        {
            if (!CabaretNetwork.Online)
            {
                village.SoloRoute=(int)next;
                if (Fetching(next)) special.SoloTrip=Stamp();
                return;
            }
            var edit=new Props {{RouteKey,(int)next}};
            var expected=new Props {{RouteKey,(int)Journey}};
            if (!NativeCabaretClient.Active)
            {
                expected[TripKey]=TripStart;
                if (Fetching(next)) edit[TripKey]=Stamp();
            }
            CabaretNetwork.Room?.SetCustomProperties(edit,expected);
        }

        void Wind(int i)
        {
            int before=Wound;
            int mask=before|(1<<i);
            if (!CabaretNetwork.Online)
            {
                village.SoloBirds=mask;
                return;
            }
            var edit=new Props {{BirdsKey,mask}};
            CabaretNetwork.Room?.SetCustomProperties(edit,new Props {{BirdsKey,before}});
        }

        void PlayBox()
        {
            if (!CabaretNetwork.Online) village.SoloMusic=Stamp();
            else CabaretNetwork.Room?.SetCustomProperties(new Props {{MusicKey,Stamp()}},new Props {{MusicKey,Tune}});
        }

        void UpdateVillage(int now,float t)
        {
            var v=village;
            int mask=Wound, tune=Tune;
            var route=Journey;
            if (route!=v.PreviousRoute)
            {
                if (route==NightRoute.Stop || Fetching(route))
                {
                    v.Rang=t;
                    if (clips.TryGetValue("places-bell",out var bell)) v.Chime.PlayOneShot(bell,.53f);
                }
                else if (v.PreviousRoute!=NightRoute.Loop && clips.TryGetValue("places-arrival",out var arrival))
                    v.Chime.PlayOneShot(arrival,.39f);
                v.PreviousRoute=route;
            }
            float ring=t-v.Rang;
            v.Bell.localRotation=Quaternion.Euler(0,0,31*Mathf.Sin(17*ring)*Mathf.Exp(-ring*2.7f));
            for (int i=0;i<3;i++)
            {
                bool active=(mask&(1<<i))!=0;
                if (active && v.PreviousMask>=0 && (v.PreviousMask&(1<<i))==0 &&
                    clips.TryGetValue("places-bird",out var clip))
                {
                    v.Songs[i].pitch=1+.122f*i;
                    v.Songs[i].PlayOneShot(clip,.52f);
                }
                float phase=t*3.3f+i*2.19f;
                v.Birds[i].localRotation=Quaternion.Euler(0,active ? -90+Mathf.Sin(phase)*32 : -36,active ? 7*Mathf.Cos(phase) : -6);
                v.Birds[i].localPosition=v.Shelves[i]+Vector3.up*(active ? .063f+.059f*Mathf.Sin(phase*2) : 0);
            }
            if (mask==7 && tune!=v.PreviousTune && TurnAge(now,tune)<1.2f && clips.TryGetValue("places-foxes",out var waltz))
                v.Box.PlayOneShot(waltz,.6f);
            v.PreviousMask=mask;
            v.PreviousTune=tune;
            v.Open=Mathf.MoveTowards(v.Open,mask==7 && tune!=0 ? 1 : 0,Time.deltaTime*.77f);
            float open=Mathf.SmoothStep(0,1,v.Open);
            v.Shade.localScale=new Vector3(1,1-.996f*open,1);
            v.Shade.localPosition=v.Globe+Vector3.up*(.41f+.69f*open);
            if (v.Foxes.gameObject.activeSelf!=(open>0)) v.Foxes.gameObject.SetActive(open>0);
            if (open>0)
            {
                float music=TurnAge(now,tune);
                v.Foxes.localRotation=Quaternion.Euler(0,-30*t-60*Mathf.Min(6,music),0);
            }
        }

        bool TryVillage(Vector3 at,Vector3 body,Transform eye,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            var v=village;
            float Score(Vector3 pos) => Vector3.Dot(eye.forward,transform.TransformDirection((pos-at).normalized));
            int mask=Wound;
            int count=(mask&1)+((mask>>1)&1)+((mask>>2)&1);
            string progress="    "+count+"/3";
            for (int i=0;i<3;i++)
            {
                Vector3 shelf=v.Shelves[i], delta=body-shelf;
                if (delta.x*delta.x+delta.z*delta.z>3.1f || delta.z<-.18f || Score(shelf)<.55f) continue;
                if ((mask&(1<<i))!=0)
                    hint=mask==7 ? L.T("Все три птицы поют. Откройте шкатулку на площади!") : L.T("Птичка уже поёт")+progress;
                else
                {
                    hint=key+L.T("   Завести певчую птичку")+progress;
                    if (pressed) Wind(i);
                }
                return true;
            }
            Vector3 box=body-v.Globe;
            if (box.x*box.x+box.z*box.z<4.44f && Score(v.Globe)>.54f)
            {
                if (mask!=7) hint=L.T("Заведите по одной птичке в каждом из трёх домиков")+progress;
                else if (Tune!=0 && TurnAge(WinterNight.Clock,Tune)<6) hint=L.T("Секрет открыт   •   Лисий вальс");
                else
                {
                    hint=key+(Tune==0 ? L.T("   Открыть музыкальную шкатулку") : L.T("   Сыграть лисий вальс"));
                    if (pressed) PlayBox();
                }
                return true;
            }
            if (TryPlatform(true,body,Score(v.Gate+new Vector3(0,.61f,1.09f)),pressed,key,out hint)) return true;
            if (body.z>2.14f && body.z<4.58f && Mathf.Abs(body.x-v.Gate.x)<2.24f)
            {
                hint=mail!=null && OwlReply==0 && MailAge(OwlSent)>=MailArrives ?
                    L.T("Ответ в ящике справа от перрона в снежной деревне") :
                    mask==7 ? L.T("Для посадки повернитесь к путям") :
                    L.T("Заведите по одной птичке в каждом из трёх домиков")+progress;
                return true;
            }
            return false;
        }

        bool TryPlatform(bool inVillage,Vector3 body,float aim,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            var n=special;
            var to=body-(inVillage ? village.Gate : n.Gate);
            if (to.x*to.x+to.z*to.z>2.36f || to.z>.88f || aim<.52f) return false;
            int now=WinterNight.Clock;
            var route=Journey;
            if (TicketStep<5) hint=L.T("Нужны два билета и полночь на часах");
            else if (Summoned==0 || TurnAge(now,Summoned)<n.Approach) hint=L.T("Подходит полуночный поезд");
            else if (TripStart!=0 && (LeavingVillage(route)!=inVillage || TurnAge(now,TripStart)>=BoardingTime(n,route)))
                hint=L.T("Поезд в пути. Дождитесь прибытия.");
            else if (LeavingVillage(route)!=inVillage)
            {
                hint=key+L.T("   Вызвать поезд к платформе");
                if (pressed) Ring(inVillage ? NightRoute.FetchVillage : NightRoute.FetchHall);
            }
            else
            {
                int seat=(to.x<=0)!=inVillage ? 0 : 1;
                if (Passenger(seat)!=0) seat=1-seat;
                if (Passenger(seat)!=0) hint=L.T("Оба места заняты");
                else
                {
                    hint=key+(inVillage ? L.T("   Вернуться на станцию") : L.T("   Сесть на полуночный поезд"));
                    if (pressed) ChangePassenger(seat,true);
                }
            }
            return true;
        }

        string OnBoard(int slot,int now,bool pressed,KeyCode key)
        {
            var n=special;
            float seconds=n.Boarding-TurnAge(now,TripStart);
            var route=Journey;
            if (seconds>0)
            {
                if (pressed) ChangePassenger(slot,false);
                return L.T("До отправления, с")+" "+Mathf.CeilToInt(seconds)+"     "+key+L.T("   Сойти");
            }
            float bellTime=RideTime(n,NightRoute.Stop)-3+seconds;
            if (route==NightRoute.Loop && bellTime>0)
            {
                if (pressed) Ring(NightRoute.Stop);
                return key+L.T("   Позвонить для остановки в деревне")+ "    "+Mathf.CeilToInt(bellTime);
            }
            int remaining=Mathf.CeilToInt(Mathf.Max(0,RideTime(n,route)+seconds));
            return (route==NightRoute.Stop ? L.T("Остановка заказана   •   До деревни, с") :
                L.T("Полуночный поезд    •    До станции, с"))+" "+remaining;
        }
    }
}
