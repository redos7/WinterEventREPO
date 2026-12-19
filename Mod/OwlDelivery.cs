using Newtonsoft.Json.Linq;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string SortKey="StarlightCabaret.owl.sorted", SendKey="StarlightCabaret.owl.sent",
                     ReplyKey="StarlightCabaret.owl.reply";
        const float MailArrives=15f, FlightEnd=19f;
        static readonly int[] Address={2,0,1};
        sealed class Delivery
        {
            internal Vector3 Perch, Box;
            internal readonly Vector3[] Tray=new Vector3[3], Slot=new Vector3[3];
            internal readonly Transform[] Letters=new Transform[3], Wings=new Transform[2], Drops=new Transform[3];
            internal readonly float[] Filed={-10,-10,-10};
            internal Transform Body, Lid, Stars;
            internal AudioSource Desk, Music, Flight;
            internal int SoloSorted, SoloSent, SoloReply, LastMask=-1, LastReply, Selected=-1;
            internal int Reject=-1, LastFlight, LastDrop, LastBeat;
            internal float Shake=-10, WatchUntil=-10;
            internal KeyCode UseKey;
            internal Note Reply;
            internal bool Reading;
        }
        Delivery mail;
        int SortedMail => ReadRail(SortKey,mail.SoloSorted);
        int OwlSent => ReadRail(SendKey,mail.SoloSent);
        int OwlReply => ReadRail(ReplyKey,mail.SoloReply);
        static float MailAge(int stamp)
        {
            if (stamp==0) return -1;
            int ms=unchecked(WinterNight.Clock-stamp);
            return ms < -2000 ? 60 : Mathf.Max(0,ms*.001f);
        }
        static string AddressName(int i) => i==0 ? L.T("Пекарня") :
            i==1 ? L.T("Часовщик") : L.T("Почта");

        void BuildDelivery(Transform root,OwlPost post,JToken data)
        {
            var d=mail=new Delivery { Perch=post.Head.localPosition, Box=V(data["boxAt"]) };
            BuildStamp(root,data["stamp"]);
            d.Body=DrawParts(root,"Owl courier",data["body"]);
            d.Body.localPosition=d.Perch-new Vector3(0,.582f,-.029f);
            post.Head.SetParent(d.Body,true);
            for (int k=0;k<2;k++)
            {
                var wing=d.Wings[k]=DrawParts(d.Body,"Flight feathers "+k,data["wings"][k]);
                wing.localPosition=new Vector3(k==0 ? -.166f : .166f,.414f,.023f);
                wing.gameObject.SetActive(false);
            }
            for (int i=0;i<3;i++)
            {
                int slot=Address[i];
                d.Tray[i]=V(data["letters"][i]);
                d.Slot[i]=V(data["slots"][i]);
                d.Letters[i]=DrawParts(root,"Outgoing letter "+i,data["envelopes"][slot]);
                d.Letters[i].localPosition=d.Tray[i];
            }
            d.Desk=Emitter(root,d.Perch+Vector3.right*.652f,1.35f,6);
            d.Flight=Emitter(d.Body,Vector3.up*.29f,2,12);
        }

        void BuildVillagePost(Transform root,JToken data)
        {
            var d=mail;
            if (d==null) return;
            for (int i=0;i<3;i++)
            {
                var letter=d.Drops[i]=DrawParts(root,"Delivered letter "+i,data["envelopes"][i]);
                letter.gameObject.SetActive(false);
            }
            DrawParts(root,"Star postbox",data["box"]).localPosition=d.Box;
            d.Lid=DrawParts(root,"Snowy postbox lid",data["lid"]);
            d.Lid.localPosition=d.Box+new Vector3(0,.219f,.201f);
            d.Stars=DrawParts(root,"The Keeper of Letters",data["stars"]);
            d.Stars.gameObject.SetActive(false);
            d.Music=Emitter(root,d.Box,2.5f,13);
            d.Reply=new Note {Text=L.T("Кузьма,\nВсе три письма дошли. На твоём я написала «Домой». В подзорную трубу на крыше посмотри выше и правее планет. Начни с золотого хвоста совы. Обведи левое крыло, оба ушка, правое крыло и вернись к хвосту. Поверни ключ у трубы.\nВаря")};
        }

        void PostSound(AudioSource source,string name,float volume,float pitch=1)
        {
            if (source && source.isActiveAndEnabled && clips.TryGetValue(name,out var clip))
            {
                source.pitch=pitch;
                source.PlayOneShot(clip,volume);
            }
        }

        void WriteMail(string field,int before,int after,int request)
        {
            if (!CabaretNetwork.Online)
            {
                if (field==SortKey) mail.SoloSorted=after;
                else if (field==SendKey) mail.SoloSent=after;
                else if (field==ReplyKey) mail.SoloReply=after;
                else if (field==TraceKey) work.SoloTrace=after;
                else if (field==WindKey) work.SoloWind=after;
                else if (field==CarouselKey) concert.SoloShow=after;
                else if (field==DeerKey)
                {
                    flight.SoloTeam=after;
                    flight.SoloCue=Stamp();
                }
                else if (field==SleighKey) flight.SoloCue=after;
                else if (field==NotesKey)
                {
                    concert.SoloNotes=after;
                    if (after==concert.Notes.Length) concert.SoloShow=Stamp();
                }
                return;
            }
            var changes=new Props {{field,NativeCabaretClient.Active ? request : after}};
            // Native applies the last note and clock atomically. Do the same in PUN.
            if (!NativeCabaretClient.Active && field==NotesKey && after==concert.Notes.Length)
                changes[CarouselKey]=Stamp();
            if (!NativeCabaretClient.Active && field==DeerKey) changes[SleighKey]=Stamp();
            CabaretNetwork.Room?.SetCustomProperties(changes,new Props {{field,before}});
        }

        bool TryPost(Vector3 at,Vector3 body,Transform eye,bool pressed,KeyCode key,out string hint)
        {
            var d=mail;
            hint="";
            if (d==null) return false;
            var direction=transform.InverseTransformDirection(eye.forward);
            float Aim(Vector3 p) => Vector3.Dot(direction,(p-at).normalized);
            int sent=OwlSent;
            float age=MailAge(sent);
            if ((body-d.Box).sqrMagnitude<=1.95f*1.95f && body.z<=4.48f && TicketStep==5 &&
                Mathf.Max(Aim(d.Box),Aim(d.Box+Vector3.up*.31f))>.865f)
            {
                int reply=OwlReply;
                if (sent==0) hint=L.T("Пусто. Отправьте три письма с Совиной почты.");
                else if (age<MailArrives) hint=L.T("Сова уже в пути");
                else if (reply!=0 && MailAge(reply)<9) hint=L.T("Тайна открыта   •   Хранительница писем");
                else
                {
                    hint=key+(reply==0 ? L.T("   Открыть звёздный ящик") : L.T("   Снова зажечь созвездие"));
                    if (pressed) WriteMail(ReplyKey,reply,Stamp(),1);
                }
                return true;
            }
            if (body.z> -19.47f || body.x<36.76f || body.x>40.94f || body.y<5.05f ||
                (body-d.Perch).sqrMagnitude>10) return false;
            int mask=SortedMail;
            float best=.966f;
            int pick=-1;
            void Target(Vector3 point,int id)
            {
                if ((body-point).sqrMagnitude>2.32f*2.32f) return;
                float score=Aim(point);
                if (score>best) {best=score;pick=id;}
            }
            Target(d.Perch,6);
            Target(d.Perch-Vector3.up*.241f,6);
            if (mask!=7)
            {
                for (int i=0;i<3;i++)
                {
                    if ((mask&(1<<Address[i]))==0) Target(d.Letters[i].localPosition,i);
                    Target(d.Slot[i],3+i);
                }
            }
            else if ((body-d.Perch).sqrMagnitude<=2.32f*2.32f && Aim(d.Perch)>.89f) pick=6;
            if (pick<0)
            {
                if (mask!=7 || sent!=0 || Mathf.Max(Aim(d.Tray[1]),Aim(d.Slot[1]))<.78f) return false;
                hint=L.T("Все письма на месте   •   Посмотрите на сову");
                return true;
            }
            if (mask==7)
            {
                if (sent==0)
                {
                    hint=key+L.T("   Отправить сову в деревню");
                    if (pressed)
                    {
                        d.UseKey=key;
                        d.WatchUntil=Time.unscaledTime+4;
                        WriteMail(SendKey,0,Stamp(),1);
                    }
                }
                else if (age<FlightEnd)
                {
                    hint=key+L.T("   Следить за совой");
                    if (pressed) WatchOwl(key);
                }
                else hint=OwlReply!=0 ? L.T("Хранительница писем   •   Все письма доставлены") :
                    L.T("Ответ в ящике справа от перрона в снежной деревне");
                return true;
            }
            string count="   "+((mask&1)+((mask>>1)&1)+((mask>>2)&1))+"/3";
            int held=d.Selected;
            if (pick==6) hint=L.T("Разложите письма по знакам на ячейках справа")+count;
            else if (pick<3)
            {
                hint=key+(held==pick ? L.T("   Положить обратно") : L.T("   Взять письмо"))+
                    "   •   "+AddressName(Address[pick])+count;
                if (pressed)
                {
                    d.Selected=held==pick ? -1 : pick;
                    PostSound(d.Desk,"stall-paper-rustle",.55f,held==pick ? .88f : 1.14f);
                }
            }
            else
            {
                int slot=pick-3;
                bool match=held>=0 && Address[held]==slot;
                if (held<0) hint=L.T("Возьмите письмо с подставки под ячейками")+count;
                else if (match)
                {
                    hint=key+L.T("   Опустить письмо")+"   •   "+AddressName(slot)+count;
                    if (pressed) WriteMail(SortKey,mask,mask|(1<<slot),10*(held+1)+slot);
                }
                else
                {
                    hint=L.T("Нужна другая ячейка")+"   •   "+AddressName(Address[held])+count;
                    if (pressed)
                    {
                        d.Shake=Time.unscaledTime;
                        d.Reject=held;
                        PostSound(d.Desk,"wood-06",.41f,.71f);
                    }
                }
            }
            return true;
        }
    }
}
