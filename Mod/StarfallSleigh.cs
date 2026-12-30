using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string DeerKey="StarlightCabaret.owl.deer", SleighKey="StarlightCabaret.owl.sleigh";
        // Team order is the crest, read from the visitor's left. IDs are the
        // physical poles around the wheel. The room validates both the ID and phase.
        static readonly int[] Team={2,0,1};
        const float FirstStop=1.12f, Turn=2, Hold=1.46f, FlightLength=18;
        int OwlDeer => Mathf.Clamp(ReadRail(DeerKey,flight.SoloTeam),0,3);
        int OwlSleigh => ReadRail(SleighKey,flight.SoloCue);

        sealed class SleighStage
        {
            internal readonly Transform[] Pole=new Transform[3], Rim=new Transform[3], Reins=new Transform[3];
            internal readonly Transform[] Street=new Transform[6];
            internal Transform Plate, Peaks, Sky, Comet, Sleigh, Pilot;
            internal AudioSource Song, Chime, Leap;
            internal int SoloTeam, SoloCue, LastCue, Seen=-1;
            internal float Wrong=-20, Jump=-20;
            internal bool Open;
        }
        readonly SleighStage flight=new SleighStage();

        void BuildStarfall(JToken box)
        {
            var c=concert;
            var f=flight;
            var parts=box["flight"];
            var root=c.Frame;
            f.Plate=DrawParts(root,"Velvet landing",parts["plate"]);
            for (int i=0;i<3;i++)
            {
                var crest=DrawParts(root,"Sky sign "+i,parts["emblems"][i]);
                crest.localPosition=new Vector3((1-i)*.208f,.377f,.35f);
                f.Rim[i]=DrawParts(crest,"Lit sign "+i,parts["halo"]);
                f.Rim[i].gameObject.SetActive(false);
                // Independent shafts allow a captured deer to leave the wheel.
                var pole=f.Pole[i]=DrawParts(c.Wheel,"Sliding pole "+i,parts["post"]);
                pole.localPosition=Quaternion.Euler(0,Team[i]*120,0)*Vector3.forward*.143f;
                var animal=c.Deer[i]=DrawParts(root,"Porcelain reindeer "+i,box["deer"]);
                var medallion=DrawParts(animal,"Harness "+i,parts["emblems"][i]);
                medallion.localPosition=new Vector3(-.009f,.003f,.051f);
                medallion.localScale=Vector3.one*.77f;
                f.Reins[i]=DrawParts(root,"Gold rein "+i,parts["rein"]);
            }
            f.Peaks=DrawParts(root,"Starfall valley",parts["peaks"]);
            f.Sky=DrawParts(f.Peaks,"Silk aurora",parts["aurora"]);
            f.Comet=DrawParts(f.Peaks,"Wishing star",parts["comet"]);
            for (int i=0;i<f.Street.Length;i++)
                f.Street[i]=DrawParts(f.Peaks,"Hillside "+i,parts["village"][i%3]);
            f.Sleigh=DrawParts(root,"Starfall Sleigh",parts["sleigh"]);
            f.Pilot=DrawParts(f.Sleigh,"Owl driver",parts["pilot"]);
            f.Pilot.localPosition=new Vector3(.029f,.011f,0);
            f.Song=Emitter(root,Vector3.zero,2,9);
            f.Chime=Emitter(root,Vector3.zero,2,6);
            f.Leap=Emitter(root,Vector3.zero,2,7);
            HideStage();
        }

        static void SetPiece(Transform item,bool visible)
        {
            if (item.gameObject.activeSelf!=visible) item.gameObject.SetActive(visible);
        }

        void HideStage()
        {
            var f=flight;
            SetPiece(concert.Wheel,false);
            SetPiece(f.Peaks,false);
            SetPiece(f.Plate,false);
            SetPiece(f.Sleigh,false);
            for (int i=0;i<3;i++)
            {
                SetPiece(concert.Deer[i],false);
                SetPiece(f.Reins[i],false);
            }
            f.Open=false;
        }

        static string SkySign(int i) => i==0 ? L.T("Луна") : i==1 ? L.T("Звезда") : L.T("Солнце");
        static float Sweep(float t,float start,float duration) => Mathf.SmoothStep(0,1,(t-start)/duration);

        // The stopped model and interact prompt use exactly the same phase.
        static int FrontRider(float age,out float angle)
        {
            float turns=Mathf.Clamp((age-FirstStop)/Turn,0,6);
            int slot=Mathf.FloorToInt(turns);
            float local=(turns-slot)*Turn;
            angle=120*(slot+Sweep(local,Hold,Turn-Hold));
            return age<FirstStop || slot==6 || local>=Hold ? -1 : (3-slot%3)%3;
        }

        string UseStarfall(KeyCode key,bool pressed,int show)
        {
            var f=flight;
            int team=OwlDeer;
            int stamp=OwlSleigh;
            float cue=MailAge(stamp), age=MailAge(show);
            if (team==3 && cue>=0 && cue<FlightLength)
            {
                if (cue<3 || cue>16.25f) return L.T("Тайна открыта   •   Звёздные сани");
                if (pressed && cue-f.Jump>1.1f)
                {
                    f.Jump=cue;
                    PostSound(f.Leap,"places-leap",.46f);
                }
                return key+L.T("   Взлететь выше   •   Звёздные сани");
            }
            if (age>=15)
            {
                var replay=key==KeyCode.T ? KeyCode.Y : KeyCode.T;
                if (team==3) Pad.OfferSecond();
                if (pressed) WriteMail(CarouselKey,show,Stamp(),1);
                else if (team==3 && WorldKeys.Down(replay)) WriteMail(SleighKey,stamp,Stamp(),1);
                if (team==3) return key+L.T("   Карусель   •   ")+replay+L.T("   Сани   •   Подарок сверху — полёт");
                return key+L.T("   Завести карусель северного сияния")+
                    (team==0 ? "" : "   "+team+"/3");
            }
            if (team==3) return L.T("Карусель северного сияния");
            int rider=FrontRider(age,out _);
            int index=System.Array.IndexOf(Team,rider);
            if (pressed && index>=team)
            {
                if (index==team)
                {
                    f.Wrong=-20;
                    WriteMail(DeerKey,team,team+1,rider);
                }
                else
                {
                    f.Wrong=Time.unscaledTime;
                    PostSound(f.Chime,"wood-06",.34f,.87f);
                }
            }
            string count="    "+team+"/3";
            if (Time.unscaledTime-f.Wrong<1.12f && index!=team)
                return L.T("Сверьтесь с узором   •   ")+SkySign(team)+count;
            if (index<team) return L.T("Слева направо   •   Луна, звезда, солнце")+count;
            return key+L.T("   Остановить   •   ")+SkySign(index)+count;
        }

        void UpdateStarfall()
        {
            var c=concert;
            var f=flight;
            int show=OwlCarousel, stamp=OwlSleigh, team=OwlDeer;
            float age=MailAge(show), cue=MailAge(stamp);
            bool flying=team==3 && cue>=0 && cue<FlightLength;
            bool wheel=age>=0 && age<15;
            bool first=flying && age>=cue && age-cue<15;
            if (show!=c.LastShow)
            {
                if (wheel && age<.8f && !flying) PostSound(c.Waltz,"places-carousel",.54f);
                c.LastShow=show;
            }
            if (stamp!=f.LastCue)
            {
                if (cue>=0 && cue<.8f && team>0)
                {
                    if (team!=3 || first) PostSound(f.Chime,"places-catch",.59f,.86f+.16f*team);
                    if (flying)
                    {
                        c.Waltz.Stop();
                        PostSound(f.Song,"places-starfall",.57f);
                    }
                }
                f.Jump=-20;
                f.LastCue=stamp;
            }
            if (team!=f.Seen)
            {
                for (int i=0;i<3;i++) SetPiece(f.Rim[i],i<team);
                f.Seen=team;
            }
            if (!wheel && !flying && !f.Open) return;
            // The final latch holds the doors open even across the old 15 s closing time.
            float open=flying ? (first ? 1 : Sweep(cue,.10f,.97f))-Sweep(cue,16.87f,1.04f)
                : wheel ? Sweep(age,.12f,1.0f)-Sweep(age,13.89f,1.05f) : 0;
            c.Doors[0].localRotation=Quaternion.Euler(0,-116*open,0);
            c.Doors[1].localRotation=Quaternion.Euler(0,116*open,0);
            if (!wheel && !flying) { HideStage(); return; }
            f.Open=true;

            // After unlocking, winding the original show still gives all three riders.
            int stopped=team==3 && !flying ? 0 : team;
            float fold=flying ? (first ? Sweep(cue,.6f,1.08f) : 1) : 0;
            float tray=flying ? (first ? 1-Sweep(cue,2.32f,.66f) : 0) :
                team==3 ? 0 : Sweep(age,.72f,.45f)-Sweep(age,13.21f,.55f);
            SetPiece(f.Plate,tray>0);
            f.Plate.localPosition=new Vector3(0,-.261f,.226f+.157f*tray);
            f.Plate.localScale=new Vector3(1,1,tray);
            SetPiece(c.Wheel,fold<1);
            FrontRider(age,out float turn);
            c.Wheel.localRotation=Quaternion.Euler(0,turn+fold*240,0);
            c.Wheel.localPosition=Vector3.up*(.035f-.304f*fold);
            c.Wheel.localScale=Vector3.one*(.914f*(1-fold));
            float takeoff=flying ? (first ? Sweep(cue,1.64f,1.14f) : 1) : 0;
            float reveal=flying ? Sweep(cue,first ? 1.32f : .46f,.98f) : 0;
            float lift=0;
            SetPiece(f.Peaks,reveal>0);
            SetPiece(f.Sleigh,reveal>0);
            if (reveal>0) lift=Fly(cue,reveal);
            // Work forward from the sleigh so each rein uses this frame's positions.
            for (int i=2;i>=0;i--)
            {
                SetPiece(f.Pole[i],i>=stopped);
                Transform animal=c.Deer[i];
                SetPiece(animal,true);
                float y=-.029f+.017f*Mathf.Sin(age*5.66f+Team[i]*2.0944f);
                if (i>=stopped)
                {
                    var q=Quaternion.Euler(0,turn+Team[i]*120,0);
                    animal.localRotation=q;
                    // The inner cam drops the two rear poles below the active silhouette.
                    float back=Mathf.Clamp01((.83f-(q*Vector3.forward).z)*.93f);
                    animal.localPosition=q*new Vector3(0,y-.07f*back,.137f);
                    animal.localScale=Vector3.one*(1-.20f*back);
                }
                else
                {
                    // Only the most recently accepted rider is in transit. All earlier
                    // riders can be reconstructed directly when joining a room.
                    float dock=i==stopped-1 ? Sweep(cue,0,.59f) : 1;
                    float arc=Mathf.Sin(Mathf.PI*dock);
                    Vector3 gate=new Vector3(0,y,.137f);
                    Vector3 rest=f.Plate.localPosition+new Vector3((1-i)*.232f,.081f,0);
                    animal.localPosition=Vector3.Lerp(gate,rest,dock)+new Vector3(0,.037f*arc,.093f*arc);
                    animal.localRotation=Quaternion.Euler(0,0,-16*arc);
                    animal.localScale=Vector3.one*Mathf.Lerp(1,.72f*tray,dock);
                }
                SetPiece(f.Reins[i],takeoff>.57f && reveal>.8f);
                if (takeoff>0) Harness(i,takeoff,cue,lift,reveal);
            }
        }

        float Fly(float t,float rise)
        {
            var f=flight;
            float leap=t-f.Jump;
            float jump=leap<1.08f ? Mathf.Sin(leap*(Mathf.PI/1.08f)) : 0;
            float lift=.026f*Mathf.Sin(t*2.11f)+jump*.081f;
            f.Sleigh.localPosition=new Vector3(-.204f+.009f*Mathf.Sin(t*1.58f),
                -.018f+lift-(1-rise)*.223f,.076f);
            f.Sleigh.localRotation=Quaternion.Euler(0,0,4*Mathf.Cos(t*2.11f)+jump*8);
            f.Sleigh.localScale=Vector3.one*rise;
            f.Pilot.localRotation=Quaternion.Euler(6*Mathf.Sin(t*4),23+20*Mathf.Sin(t*2.64f),6*Mathf.Sin(t*2));
            f.Peaks.localPosition=Vector3.up*(-.277f*(1-rise));
            f.Peaks.localScale=new Vector3(1,rise,1);
            f.Sky.localPosition=new Vector3(.029f*Mathf.Sin(t*1.21f),.011f*Mathf.Sin(t*3.1f),-.127f);
            f.Sky.localRotation=Quaternion.Euler(0,0,5*Mathf.Sin(t*1.59f));
            float comet=Mathf.Repeat((t-2.25f)*.292f,1);
            f.Comet.localPosition=new Vector3(-.338f+.706f*comet,.256f-.162f*comet,-.084f);
            f.Comet.localScale=Vector3.one*Mathf.Sin(comet*Mathf.PI);
            f.Comet.localRotation=Quaternion.Euler(0,0,-13);
            for (int i=0;i<f.Street.Length;i++)
            {
                float x=Mathf.Repeat(.128f*i+.098f*t,.768f)-.384f;
                float size=Sweep(.384f-Mathf.Abs(x),0,.084f);
                f.Street[i].localScale=new Vector3(size,Mathf.Sqrt(size),1);
                f.Street[i].localPosition=new Vector3(x,-.256f-.054f*(1-size),-.023f+i%2*.034f);
            }
            return lift;
        }

        void Harness(int i,float travel,float t,float lift,float rise)
        {
            var f=flight;
            var animal=concert.Deer[i];
            float beat=t*6.38f-i*.94f;
            Vector3 to=new Vector3(.278f-.13f*i,.045f-i*.018f+lift+.015f*Mathf.Sin(beat),.087f);
            animal.localPosition=Vector3.Lerp(animal.localPosition,to,travel)+
                Vector3.up*(.069f*Mathf.Sin(Mathf.PI*travel));
            animal.localScale=Vector3.one*Mathf.Lerp(.72f,.49f*rise,travel);
            animal.localRotation=Quaternion.Euler(0,0,travel*(9+12*Mathf.Cos(beat)));
            if (!f.Reins[i].gameObject.activeSelf) return;
            Vector3 start=i==2 ? f.Sleigh.localPosition+new Vector3(.096f,.033f,.015f) :
                concert.Deer[i+1].localPosition+new Vector3(.033f,.005f,.014f);
            var line=f.Reins[i];
            var delta=animal.localPosition+new Vector3(-.034f,.007f,.014f)-start;
            line.localPosition=start;
            line.localRotation=Quaternion.LookRotation(delta);
            line.localScale=new Vector3(1,1,delta.magnitude);
        }
    }
}
