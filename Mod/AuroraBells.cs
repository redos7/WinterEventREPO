using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string NotesKey="StarlightCabaret.owl.notes", CarouselKey="StarlightCabaret.owl.carousel";
        int OwlNotes => ReadRail(NotesKey,concert.SoloNotes);
        int OwlCarousel => ReadRail(CarouselKey,concert.SoloShow);

        sealed class RibbonBell
        {
            internal Transform Shell, Tongue, Jewel;
            internal Quaternion Rest;
            internal Vector3 Center;
            internal float Accepted=-20;
            internal float Size, Pitch, Ring=-20, Miss=-20;
            internal AudioSource Voice;
        }

        sealed class Concert
        {
            internal RibbonBell[] Bells;
            internal int[] Notes;
            internal float Beat, Listening=-20;
            internal int SoloNotes, SoloShow, Seen=-1, LastShow;
            internal AudioSource Listen, Waltz;
            internal Transform Frame, Wheel;
            internal readonly Transform[] Doors=new Transform[2], Deer=new Transform[3], Lamps=new Transform[6];
        }
        readonly Concert concert=new Concert();

        void BuildConcert(Transform root,JToken data,JToken cast)
        {
            var c=concert;
            c.Beat=(float)data["beat"];
            c.Notes=data["notes"].ToObject<int[]>();
            c.Listen=Emitter(root,work.Case,2.5f,7);
            var layout=(JArray)data["bells"];
            c.Bells=new RibbonBell[layout.Count];
            for (int i=0;i<layout.Count;i++)
            {
                var part=layout[i];
                var b=c.Bells[i]=new RibbonBell();
                b.Size=(float)part["scale"];
                b.Pitch=Mathf.Pow(2,((float)part["key"]-(float)layout[0]["key"])/12f);
                var hook=V(part["hook"]);
                b.Center=hook-Vector3.up*(.48f*b.Size);
                b.Shell=DrawParts(root,i==0 ? "Tea bell" : "Ribbon bell "+i,cast["bell"]);
                b.Shell.localPosition=hook;
                b.Shell.localScale=Vector3.one*b.Size;
                b.Tongue=DrawParts(b.Shell,"Ribbon pull",cast["tongue"]);
                b.Tongue.localPosition=Vector3.down*.334f;
                // The porch and gateway are approached diagonally along their railings.
                float turn=i==3 ? 63 : i==4 ? 28 : 0;
                b.Rest=Quaternion.Euler(0,turn+((int)part["face"]<0 ? 0 : 180),0);
                b.Shell.localRotation=b.Rest;
                var badge=DrawParts(b.Shell,"Pitch pearls",part["badge"]);
                badge.localRotation=Quaternion.Euler(0,180,0);
                b.Jewel=DrawParts(b.Shell,"Song pearl",data["box"]["gem"]);
                b.Jewel.localPosition=new Vector3(0,-.263f,-.071f);
                b.Jewel.gameObject.SetActive(false);
                b.Voice=Emitter(root,b.Center,2,11);
            }
            var box=data["box"];
            c.Frame=DrawParts(root,"Aurora music window",box["frame"]);
            c.Frame.localPosition=V(box["at"]);
            c.Waltz=Emitter(root,c.Frame.localPosition,2.3f,11);
            for (int i=0;i<2;i++)
            {
                var door=c.Doors[i]=DrawParts(c.Frame,"Owl shutter "+i,box["doors"][i]);
                door.localPosition=new Vector3(i==0 ? -.4f : .4f,0,.29f);
            }
            c.Wheel=DrawParts(c.Frame,"Aurora Carousel",box["wheel"]);
            BuildStarfall(box);
            BuildSkyRoute(box);
            c.Wheel.gameObject.SetActive(false);
            for (int i=0;i<c.Lamps.Length;i++)
            {
                c.Lamps[i]=DrawParts(c.Frame,"Song lamp "+i,box["gem"]);
                c.Lamps[i].localPosition=new Vector3((i-2.5f)*.132f,-.341f,.345f);
                c.Lamps[i].gameObject.SetActive(false);
            }
        }

        static readonly string[] Pitches={"D5","F#5","A5","D6","B5"};
        static string BellLabel(int i) => Pitches[i]+"   "+(i switch
        {
            0 => L.T("Чай на крыше"),
            1 => L.T("Часы на крыше"),
            2 => L.T("Снежная лавка"),
            3 => L.T("Крыльцо Совиной почты"),
            _ => L.T("Арка у лестницы почты")
        });

        void ListenAt(Vector3 at)
        {
            var c=concert;
            if (Time.unscaledTime-c.Listening<.32f) return;
            work.Tune.Stop();
            c.Listen.Stop();
            c.Listen.transform.localPosition=at;
            c.Listening=Time.unscaledTime;
            PostSound(c.Listen,"places-listen",.58f);
        }

        string ListeningHint(Vector3 at,KeyCode use,string prompt,bool atOwl=false)
        {
            var c=concert;
            var replay=use==KeyCode.T ? KeyCode.Y : KeyCode.T;
            Pad.OfferSecond();
            if (WorldKeys.Down(replay)) ListenAt(at);
            int beat=Mathf.FloorToInt((Time.unscaledTime-c.Listening)/c.Beat);
            if (beat>=0 && beat<c.Notes.Length)
            {
                string phrase="";
                for (int i=0;i<c.Notes.Length;i++)
                {
                    string note=Pitches[c.Notes[i]];
                    phrase+=i==beat ? "  ["+note+"]" : "  "+note;
                }
                return phrase+"     •     "+BellLabel(c.Notes[beat]);
            }
            return atOwl ? prompt : prompt+"     •     "+replay+L.T("   Слушать");
        }

        bool UseBell(Vector3 at,Vector3 body,Vector3 forward,bool pressed,KeyCode key,out string hint)
        {
            var c=concert;
            hint="";
            int score=OwlNotes;
            bool awake=OwlWind!=0;
            if (UseBoardingGift(at,body,forward,pressed,key,out hint)) return true;
            float now=Time.unscaledTime;
            float Aim(Vector3 target) => Vector3.Dot(forward,(target-at).normalized);
            for (int i=0;i<c.Bells.Length;i++)
            {
                var b=c.Bells[i];
                if ((body-b.Center).sqrMagnitude>4 || (i==2 && body.z< -23.4f) ||
                    (i==3 && body.z> -22.17f)) continue;
                var pull=transform.InverseTransformPoint(b.Tongue.TransformPoint(Vector3.down*.429f));
                if (Mathf.Max(Aim(pull),Aim(b.Center),Aim(b.Center+Vector3.up*(.29f*b.Size)))<.972f) continue;
                if (pressed)
                {
                    c.Listen.Stop();
                    c.Listening=-20;
                    StrikeBell(i,now,awake);
                    if (awake && score>=0 && score<c.Notes.Length)
                    {
                        if (c.Notes[score]==i)
                            WriteMail(NotesKey,score,score+1,i);
                        else
                        {
                            b.Miss=now;
                            c.Listen.transform.localPosition=b.Center;
                            PostSound(c.Listen,"wood-06",.23f,.74f);
                        }
                    }
                }
                if (!awake)
                    hint=key+(i==0 ? L.T("   Потянуть за ленту колокольчика") : L.T("   Позвонить   •   Разбудите Сову рассвета"));
                else if (score==c.Notes.Length && i==2)
                    hint=ListeningHint(b.Center,key,L.T("Тайна открыта   •   Загляните под окно лавки"));
                else
                {
                    string label=score>=0 && score<c.Notes.Length && now-b.Miss<2.2f ? L.T("Другая нота   •   Сыграйте ")+BellLabel(c.Notes[score])
                        : key+L.T("   Звон   •   ")+BellLabel(i);
                    hint=ListeningHint(b.Center,key,label+"     "+score+"/"+c.Notes.Length);
                }
                return true;
            }
            Vector3 box=c.Frame.localPosition;
            if (body.z< -23.37f || (body-box).sqrMagnitude>4 || Aim(box+Vector3.forward*.23f)<.932f)
                return false;
            int last=OwlCarousel;
            if (last==0)
            {
                hint=awake ? ListeningHint(box,key,L.T("Сыграйте мелодию Совы на колоколах   ")+score+"/6")
                           : L.T("На ставнях сова. Найдите ключ у подзорной трубы");
                if (pressed) PostSound(c.Waltz,"wood-06",.3f);
            }
            else hint=UseStarfall(key,pressed,last);
            return true;
        }

        void StrikeBell(int i,float now,bool tuned)
        {
            var b=concert.Bells[i];
            b.Ring=now;
            if (i==0 && !tuned) PostSound(b.Voice,"places-teabell",.55f);
            else PostSound(b.Voice,"places-bronze",.57f,b.Pitch);
        }

        void UpdateConcert(float now)
        {
            var c=concert;
            int count=OwlNotes;
            if (count!=c.Seen)
            {
                // A shared advance rings at the instrument for nearby listeners too.
                if (c.Seen>=0 && count==c.Seen+1 && count<=c.Notes.Length)
                {
                    int i=c.Notes[count-1];
                    c.Bells[i].Accepted=now;
                    if (now-c.Bells[i].Ring>.65f) StrikeBell(i,now,true);
                }
                for (int i=0;i<c.Lamps.Length;i++) c.Lamps[i].gameObject.SetActive(i<count);
                c.Seen=count;
            }
            foreach (var b in c.Bells)
            {
                float flash=now-b.Accepted;
                if (flash<1.9f)
                {
                    if (!b.Jewel.gameObject.activeSelf) b.Jewel.gameObject.SetActive(true);
                    b.Jewel.localScale=Vector3.one*((1+1.3f*Mathf.Exp(-flash*4))*
                        (1-Mathf.SmoothStep(0,1,(flash-1.4f)*2)));
                }
                else if (b.Jewel.gameObject.activeSelf) b.Jewel.gameObject.SetActive(false);
                float t=now-b.Ring;
                if (t>=6) continue;
                b.Shell.localRotation=b.Rest*Quaternion.Euler(-12*Swing(t,10,2),0,33*Swing(t,9,1.48f));
                b.Tongue.localRotation=Quaternion.Euler(0,0,-48*Swing(t,14,2.3f));
            }
            UpdateStarfall();
            UpdateSkyRoute();
        }
    }
}
