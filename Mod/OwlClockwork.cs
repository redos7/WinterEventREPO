using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string TraceKey="StarlightCabaret.owl.trace", WindKey="StarlightCabaret.owl.wind";
        const int TailClosed=9;
        int OwlTrace => ReadRail(TraceKey,work.SoloTrace);
        int OwlWind => ReadRail(WindKey,work.SoloWind);

        // The sky and winding key belong to the room. Small taps use local time and
        // fixed pivots so their motion never pushes an avatar or changes the map.
        sealed class Clockwork
        {
            internal Transform Cover, Key, Bird, Head, Stamp, Seal;
            internal readonly Transform[] Wing=new Transform[2];
            internal Vector3 Case, Pad, Card;
            internal AudioSource Tune, Click, Paper;
            internal int SoloTrace, SoloWind, LastWind, LastPin=-1;
            internal float Tap=-20, Print=-20, Spin=-20, Joined=-20, Missed=-20;
            internal bool Printed;
        }
        readonly Clockwork work=new Clockwork();

        void BuildClockwork(Transform root,JToken data)
        {
            var c=work;
            var box=data["clockOwl"];
            c.Case=V(box["at"]);
            c.Cover=DrawParts(root,"Hinged atlas",box["lid"]);
            c.Cover.localPosition=c.Case+new Vector3(0,.022f,-.296f);
            c.Key=DrawParts(root,"Winding key",box["key"]);
            c.Key.localPosition=c.Case+new Vector3(0,-.033f,.174f);
            c.Bird=DrawParts(root,"The Dawn Owl",box["body"]);
            c.Head=DrawParts(c.Bird,"Moonstone mask",box["head"]);
            c.Head.localPosition=new Vector3(0,.334f,.008f);
            for (int i=0;i<2;i++)
            {
                c.Wing[i]=DrawParts(c.Bird,"Enamel fan "+i,box["wings"][i]);
                c.Wing[i].localPosition=new Vector3(i==0 ? -.082f : .082f,.215f,0);
            }
            c.Bird.gameObject.SetActive(false);
            c.Tune=Emitter(root,c.Case,2.1f,10);
            c.Click=Emitter(root,c.Case,2,6);
            BuildConcert(root,data["concert"],data["chime"]);
        }

        void BuildStamp(Transform root,JToken stamp)
        {
            work.Pad=V(stamp["at"]);
            work.Card=V(stamp["label"]);
            work.Stamp=DrawParts(root,"Postal seal",stamp["handle"]);
            work.Stamp.localPosition=work.Pad;
            work.Seal=DrawParts(root,"Owl in sealing wax",stamp["wax"]);
            work.Seal.localPosition=work.Card;
            work.Seal.gameObject.SetActive(false);
            work.Paper=Emitter(root,work.Pad,1.6f,5);
        }

        bool UseClockwork(Vector3 at,Vector3 body,Transform eye,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            var c=work;
            if (!c.Key || mail==null) return false;
            Vector3 forward=transform.InverseTransformDirection(eye.forward);
            float Aim(Vector3 p) => Vector3.Dot(forward,(p-at).normalized);
            float now=Time.unscaledTime;
            if ((body-c.Pad).sqrMagnitude<3.82f && body.z<=-19.47f &&
                Mathf.Max(Aim(c.Pad+Vector3.up*.124f),Aim(c.Card))>.989f)
            {
                hint=key+L.T("   Поставить совиную печать");
                if (pressed && now-c.Print>1.08f)
                {
                    c.Print=now;
                    c.Printed=false;
                    PostSound(c.Paper,"stall-paper-rustle",.39f,1.26f);
                }
                return true;
            }
            if (UseBell(at,body,forward,pressed,key,out hint)) return true;
            if (OwlReply!=0 && MailAge(OwlReply)>2 && (body-mail.Box).sqrMagnitude<=3.8f &&
                Aim(mail.Stars.localPosition)>.932f && Aim(mail.Stars.localPosition)>Aim(mail.Box+Vector3.up*.31f))
            {
                hint=key+L.T("   Закрутить звёздную сову");
                if (pressed && now-c.Spin>1.2f)
                {
                    c.Spin=now;
                    PostSound(mail.Music,"places-pin",.48f);
                }
                return true;
            }
            if ((body-c.Case).sqrMagnitude>1.95f*1.95f ||
                Mathf.Max(Mathf.Max(Aim(c.Case),Aim(c.Key.localPosition+Vector3.forward*.091f)),
                    c.Bird.gameObject.activeSelf ? Aim(c.Head.localPosition+c.Bird.localPosition) : -1)<.957f)
                return false;
            bool locked=OwlTrace!=TailClosed;
            int last=OwlWind;
            if (locked)
            {
                hint=OwlReply==0 ? L.T("На замке знак Совиной почты. Найдите ответ Вари.") :
                    L.T("В подзорной трубе ищите сову выше и правее планет");
                if (pressed)
                {
                    c.Tap=now;
                    PostSound(c.Click,"wood-06",.39f,.84f);
                }
            }
            else
            {
                bool playing=last!=0 && MailAge(last)<10;
                if (!playing && pressed)
                {
                    concert.Listen.Stop();
                    concert.Listening=-20;
                    WriteMail(WindKey,last,Stamp(),1);
                }
                hint=key+(last==0 ? L.T("   Завести ключ на звёздной карте") : L.T("   Снова завести Сову рассвета"));
                if (last!=0)
                {
                    if (playing && pressed) ListenAt(c.Case);
                    hint=ListeningHint(c.Case,key,playing ?
                        key+L.T("   Послушать шесть нот   •   Повторите их на пяти колоколах") : hint,playing);
                }
            }
            return true;
        }

        void UpdateClockwork()
        {
            var c=work;
            if (!c.Key || !c.Stamp) return;
            UpdateTrace();
            float now=Time.unscaledTime;
            UpdateConcert(now);
            float print=now-c.Print;
            if (print<2 || !c.Printed && c.Print>=0)
            {
                float distance=Mathf.SmoothStep(0,1,print/.45f)-Mathf.SmoothStep(0,1,(print-.56f)/.49f);
                float lift=Mathf.Sin(distance*Mathf.PI);
                c.Stamp.localPosition=Vector3.Lerp(c.Pad,c.Card,distance)+Vector3.up*(lift*.195f);
                c.Stamp.localRotation=Quaternion.Euler(lift*18,0,lift*-8);
                if (!c.Printed && print>=.441f)
                {
                    c.Printed=true;
                    PostSound(c.Paper,"places-punch",.61f,.78f);
                }
                if (c.Seal.gameObject.activeSelf!=c.Printed) c.Seal.gameObject.SetActive(c.Printed);
            }
            float tapped=now-c.Tap;
            int wound=OwlWind;
            float t=MailAge(wound);
            bool playing=t>=0 && t<10;
            if (wound!=c.LastWind)
            {
                if (playing && t<.8f) PostSound(c.Tune,"places-dawn",.6f);
                c.LastWind=wound;
            }
            float step=playing ? t : 0;
            float open=Mathf.SmoothStep(0,1,(step-.45f)/.84f)-Mathf.SmoothStep(0,1,(step-9.1f)/.78f);
            float rise=Mathf.SmoothStep(0,1,(step-1.18f)/.83f)-Mathf.SmoothStep(0,1,(step-8.14f)/.83f);
            float click=Swing(tapped,41,6);
            float ready=OwlTrace==TailClosed && !playing ? 8*Mathf.Sin(now*3) : 0;
            c.Key.localRotation=Quaternion.Euler(0,0,ready-720*Mathf.SmoothStep(0,1,step/.91f)+18*click);
            c.Cover.localRotation=Quaternion.Euler(-104*open-3*Mathf.Abs(click),0,0);
            if (c.Bird.gameObject.activeSelf!=(rise>0)) c.Bird.gameObject.SetActive(rise>0);
            if (rise<=0) return;
            c.Bird.localScale=Vector3.one*rise;
            c.Bird.localPosition=c.Case+new Vector3(0,.052f*Mathf.Sin(Mathf.PI*rise)-.001f,-.039f);
            c.Bird.localRotation=Quaternion.Euler(0,18*Mathf.Sin(2.19f*t),0);
            c.Head.localRotation=Quaternion.Euler(6*Mathf.Cos(t*4),24*Mathf.Sin(t*2.75f),9*Mathf.Sin(4.4f*t));
            for (int k=0;k<2;k++)
                c.Wing[k].localRotation=Quaternion.Euler(0,0,(k==0 ? -1 : 1)*Mathf.Lerp(-61,13+24*Mathf.Sin(t*6.25f),rise));
        }
        static float Swing(float t,float speed,float drag) => Mathf.Sin(speed*t)*Mathf.Exp(-drag*t);
    }
}
