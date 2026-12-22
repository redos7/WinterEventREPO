using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Let the courier disappear into the snowy sky between the two map layers.
        // The three village waypoints line up with the brass doorposts.
        static readonly Vector3[] AirRoute={
            new Vector3(-8.09f,-2.29f,2.534f), new Vector3(-6.406f,-2.418f,.995f),
            new Vector3(-3.856f,-2.31f,-.294f), new Vector3(-1.2f,-2.435f,-3.774f),
            new Vector3(1.98f,-2.243f,-.51f), new Vector3(5.534f,-2.379f,1.03f),
            new Vector3(3.776f,-2.223f,2.28f), new Vector3(1.424f,-2.154f,3.389f)
        };
        static Vector3 FlightPath(Vector3 rest,float age)
        {
            if (age<0 || age>=FlightEnd) return rest;
            if (age<4.5f || age>=15.4f)
            {
                float u=age<4.5f ? age/4.5f : (FlightEnd-age)/3.6f;
                float v=u*u*(3-2*u);
                return rest+new Vector3((38.85f-rest.x)*Mathf.SmoothStep(0,1,u*3),
                    .51f*Mathf.SmoothStep(0,1,u*4)+1.95f*Mathf.Pow(Mathf.Max(0,2*u-1),2),-8.48f*v);
            }
            float segment=Mathf.Min(6.999f,(age-4.5f)/1.56f);
            int i=(int)segment;
            float t=segment-i;
            // Slow the courier as it reaches each doorstep.
            t+=.63f*t*(1-t)*(i%2==0 ? t : t-1);
            Vector3 a=AirRoute[Mathf.Max(0,i-1)], b=AirRoute[i], c=AirRoute[i+1], e=AirRoute[Mathf.Min(i+2,7)];
            return b+.5f*t*(c-a+t*(2*a-5*b+4*c-e+t*(3*b-a-3*c+e)));
        }

        void UpdateDelivery(OwlPost post,Vector3 at,bool visible)
        {
            var d=mail;
            if (d==null) return;
            float t=Time.unscaledTime;
            int mask=SortedMail, sent=OwlSent, reply=OwlReply;
            float age=MailAge(sent);
            bool flying=age>=0 && age<FlightEnd;
            bool nearby=visible && (at-d.Perch).sqrMagnitude<10;
            if (!nearby || (d.Selected>=0 && (mask&(1<<Address[d.Selected]))!=0))
                d.Selected=-1;
            for(int i=0;i<3;i++)
            {
                int k=Address[i], bit=1<<k;
                var envelope=d.Letters[i];
                bool filed=(mask&bit)!=0;
                if (filed && d.LastMask>=0 && (d.LastMask&bit)==0)
                {
                    d.Filed[i]=t;
                    PostSound(d.Desk,"places-punch",.42f,.88f+.14f*k);
                    if (mask==7) PostSound(post.Call,"places-owl",.43f);
                }
                float u=Mathf.SmoothStep(0,1,(t-d.Filed[i])/.49f);
                bool show=!filed || u<1 || sent==0;
                if (show!=envelope.gameObject.activeSelf) envelope.gameObject.SetActive(show);
                if (show)
                {
                    bool held=d.Selected==i;
                    float jiggle=d.Reject==i ? Mathf.Exp(-9*(t-d.Shake))*Mathf.Sin(48*(t-d.Shake)) : 0;
                    Vector3 lifted=new Vector3(jiggle*.079f,.114f+.015f*Mathf.Sin(5*t),-.172f);
                    var pos=d.Tray[i]+(held||filed ? lifted : Vector3.zero);
                    if (filed)
                    {
                        pos=Vector3.Lerp(pos,d.Slot[k]+new Vector3(0,-.101f,-.015f),u);
                        pos.y+=.207f*Mathf.Sin(u*Mathf.PI);
                    }
                    envelope.localPosition=pos;
                    envelope.localScale=Vector3.one*(filed ? 1-.604f*u : held ? 1.09f : 1);
                    envelope.localRotation=Quaternion.Euler(held ? -17 : 0,0,(held ? Mathf.Sin(t*3)*4 : 0)+jiggle*22);
                }
            }
            d.LastMask=mask;
            if (sent!=0 && sent!=d.LastFlight)
            {
                d.LastFlight=sent;
                d.LastDrop=d.LastBeat=0;
                if (age<2)
                {
                    PostSound(d.Flight,"places-wings",.66f);
                    if (nearby && t<d.WatchUntil) WatchOwl(d.UseKey);
                }
            }
            var rest=d.Perch-new Vector3(0,.582f,-.029f);
            float spread=flying ? Mathf.Clamp01(Mathf.Min(age,FlightEnd-age)*3.8f) : 0;
            float phase=age*18.65f;
            var body=d.Body;
            body.localPosition=FlightPath(rest,age)+Vector3.up*(.048f*spread*Mathf.Cos(phase));
            if (flying)
            {
                var tangent=FlightPath(rest,age+.025f)-FlightPath(rest,age-.025f);
                if (Mathf.Min(Mathf.Abs(age-4.5f),Mathf.Abs(age-15.4f))<.03f)
                    tangent=age<4.5f ? Vector3.back : age>=15.4f ? Vector3.forward : Vector3.right;
                float yaw=Mathf.Atan2(-tangent.x,-tangent.z)*Mathf.Rad2Deg;
                if (age>15.4f) yaw=180*Mathf.SmoothStep(0,1,(FlightEnd-age)/.66f);
                body.localRotation=Quaternion.Euler(-21*spread,yaw,spread*9*Mathf.Sin(age*3.45f));
                post.Head.localRotation=Quaternion.Euler(18*spread,0,0);
            }
            else body.localRotation=Quaternion.identity;
            for(int k=0;k<2;k++)
            {
                var w=d.Wings[k];
                if (w.gameObject.activeSelf!=flying) w.gameObject.SetActive(flying);
                if (!flying) continue;
                float sign=k==0 ? -1 : 1;
                float door=Mathf.Clamp01(Mathf.Abs(body.localPosition.z+22.1f)*1.5f);
                w.localScale=new Vector3(spread*(.67f+.33f*door),1,1);
                w.localRotation=Quaternion.Euler(15+12*Mathf.Cos(phase),sign*6,
                    sign*Mathf.Lerp(-73,45*Mathf.Sin(phase)-5,spread));
            }
            if (flying && age>=4.5f)
            {
                int beat=age>=15.4f ? 4 : Mathf.Min(3,1+(int)((age-4.5f)/3.12f));
                if (d.LastBeat<beat)
                {
                    d.LastBeat=beat;
                    PostSound(d.Flight,"places-wings",.49f);
                    if (beat<4 && scope!=null && scope.Owl) PostSound(d.Desk,"places-wings",.27f);
                }
            }
            if (d.Lid) UpdateVillageMail(d,reply,age,at,visible);
        }

        void UpdateVillageMail(Delivery d,int reply,float age,Vector3 at,bool visible)
        {
            for(int i=0;i<3;i++)
            {
                var tr=d.Drops[i];
                float dt=age-(5.96f+3.12f*i);
                bool active=dt>=0;
                if (active!=tr.gameObject.activeSelf) tr.gameObject.SetActive(active);
                if (!active) continue;
                var stop=village.Shelves[i]+new Vector3(.937f,-.096f,3.805f);
                float u=Mathf.SmoothStep(0,1,dt/.783f);
                tr.localPosition=Vector3.Lerp(AirRoute[1+i*2],stop,u)+Vector3.up*(.157f*Mathf.Sin(Mathf.PI*u));
                tr.localRotation=Quaternion.Euler(0,180,10*Mathf.Sin(u*Mathf.PI*2));
                if (d.LastDrop<=i && dt<.75f)
                {
                    d.LastDrop=i+1;
                    PostSound(d.Flight,"stall-paper-rustle",.49f,1+i*.12f);
                    if (scope!=null && scope.Owl) PostSound(d.Desk,"stall-paper-rustle",.46f,1+i*.12f);
                }
            }
            float elapsed=MailAge(reply);
            if (reply!=d.LastReply && elapsed>=0 && elapsed<1.7f)
                PostSound(d.Music,"places-starpost",.61f);
            d.LastReply=reply;
            float opened=Mathf.SmoothStep(0,1,elapsed/.84f);
            d.Lid.localRotation=Quaternion.Euler(106*opened,0,0);
            bool revealed=elapsed>.31f;
            if (d.Stars.gameObject.activeSelf!=revealed) d.Stars.gameObject.SetActive(revealed);
            if (revealed)
            {
                float rise=Mathf.SmoothStep(0,1,(elapsed-.3f)/1.42f);
                float sparkle=Mathf.Sin(Time.time*2.1f);
                d.Stars.localPosition=d.Box+new Vector3(.086f*rise,.163f+rise*(.866f+.026f*sparkle),-.246f);
                d.Stars.localScale=Vector3.one*rise*(.603f+.013f*sparkle);
                float spin=Mathf.SmoothStep(-360,0,(Time.unscaledTime-work.Spin)/1.17f);
                d.Stars.localRotation=Quaternion.Euler(0,Mathf.SmoothStep(-360,0,rise)+9*sparkle+spin,0);
            }
            d.Reading=visible && elapsed>2.25f && (at-d.Box).sqrMagnitude<4.6f &&
                Vector3.Dot(Camera.main.transform.forward,transform.TransformDirection((d.Box-at).normalized))>.934f;
        }

        void WatchOwl(KeyCode key)
        {
            if (scope==null) scope=MakeScope();
            scope.Follow=scope.Console=scope.Reference=false;
            scope.Owl=true;
            scope.Frame=Time.frameCount;
            scope.Overlay.gameObject.SetActive(true);
            if (scope.Help) scope.Help.text=(Pad.On?Pad.Word("buttonEast"):key.ToString())+L.T(" — отойти");
            ControlOwl(mail.Perch,false);
        }

        // Cut to the centre cottage only once the owl has cleared the carousel canopy.
        static int CottageView(float age) => age<8.34f ? 0 : age<10.09f ? 1 : 2;

        void ControlOwl(Vector3 body,bool pressed)
        {
            float age=MailAge(OwlSent);
            if (age<0 || age>=FlightEnd || pressed || WorldKeys.Down(KeyCode.Escape) ||
                (body-mail.Perch).sqrMagnitude>9)
            {
                CloseScope();
                return;
            }
            scope.Frame=Time.frameCount;
            if (scope.Status)
                scope.Status.text=age<4.5f ? L.T("Сова летит в снежную деревню") :
                    age<13.125f ? AddressName(CottageView(age)) :
                    L.T("Ответ в ящике справа от перрона в снежной деревне");
        }

        void RenderOwl(Camera lens)
        {
            float age=MailAge(OwlSent);
            bool inTown=age>=4.5f && age<15.4f;
            Vector3 aim=mail.Body.localPosition+Vector3.up*.39f;
            Vector3 camera;
            if (inTown)
            {
                int i=CottageView(age);
                camera=age>13.125f ? new Vector3(.024f,-1.955f,1.26f) :
                    i==0 ? new Vector3(-5.384f,-2.115f,2.674f) :
                    i==1 ? new Vector3(Mathf.SmoothStep(-.422f,-2.17f,(age-8.59f)/1.24f),-2.183f,-2.446f) :
                    new Vector3(4.426f,-2.177f,3.035f);
                if (age<=13.125f)
                {
                    float offset=age-(6.06f+3.12f*i);
                    float weight=.05f+.55f*Mathf.Clamp01(1-Mathf.Abs(offset-.55f)*1.47f);
                    aim=Vector3.Lerp(aim,AirRoute[1+i*2],weight);
                }
                village.Lights.Draw(camera,village,Time.time,Wound);
            }
            else if (age>=15.4f)
                camera=age<17.95f ? aim+new Vector3(.226f,.031f,2.186f) :
                    new Vector3(37.587f,6.522f,-20.166f);
            else if (age<1.415f)
                camera=new Vector3(38.726f,6.61f,-22.922f);
            else camera=aim+new Vector3(.34f,.128f,-2.142f);
            lens.transform.SetPositionAndRotation(transform.TransformPoint(camera),
                Quaternion.LookRotation(transform.TransformDirection(aim-camera)));
            lens.fieldOfView=inTown ? 73 : 60;
            lens.nearClipPlane=.065f;
            lens.Render();
        }
    }
}
