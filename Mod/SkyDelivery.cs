using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const string AirPrefix="StarlightCabaret.skyRide.", PilotKey=AirPrefix+"pilot",
            LaunchKey=AirPrefix+"start", ParcelKey=AirPrefix+"gifts", CrownKey=AirPrefix+"finish";
        const float SkyHeight=40, Circuit=32, CatchWindow=1.55f, Fall=.93f;
        static readonly Vector2[] SkyPath={
            new(-10.85f,2),new(-7.27f,-2.36f),new(-4.3f,-5.5f),new(-1.3f,-6.7f),
            new(1.75f,-5.39f),new(4.67f,-2.36f),new(6.2f,3.6f),new(-2,6.9f)
        };

        sealed class SkyPost
        {
            internal Transform Root, Ticket, Sled, Driver, Stag, Head;
            internal readonly Transform[] Deer=new Transform[3], Rope=new Transform[3],
                Signs=new Transform[3], Rings=new Transform[3], Complete=new Transform[3],
                Presents=new Transform[3], Sparks=new Transform[42];
            internal readonly Vector3[] Targets=new Vector3[3];
            internal Vector3 Release, Landing;
            internal AudioSource Wind, Chord, Song;
            internal int SoloPilot, SoloLaunch, SoloMask, SoloCrown, Selected, LastLaunch,
                Dropped=-1, LastMask, Result=-1;
            internal float Offset, Released=-10, Changed=-10, Bad=-10;
            internal bool Seated, Finale, Hit;
            internal Camera Lens;
            internal Vector3 SavedPosition;
            internal Quaternion SavedRotation;
            internal float SavedFov;
        }
        readonly SkyPost air=new SkyPost();
        int SkyPilot => ReadRail(PilotKey,air.SoloPilot);
        int SkyStart => ReadRail(LaunchKey,air.SoloLaunch);
        internal static bool Piloting => instance && instance.SkyPilot==Visitor && instance.SkyStart!=0;
        int Delivered => ReadRail(ParcelKey,air.SoloMask)&7;
        int CrownStart => ReadRail(CrownKey,air.SoloCrown);

        // The train station has a low ice vault. This open-sky layer shares the
        // village mesh and XZ frame. The seat itself is moved by the room.
        static Vector3 SkySeat(float age,float finale)
        {
            float lane=age*.25f;
            int i=Mathf.FloorToInt(lane);
            float t=lane-i;
            Vector2 a=SkyPath[(i+7)%8], b=SkyPath[i%8], c=SkyPath[(i+1)%8], d=SkyPath[(i+2)%8];
            Vector2 v=b+.5f*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
            var pos=new Vector3(v.x,SkyHeight+3.1f+.29f*Mathf.Cos(lane*Mathf.PI),v.y);
            return Vector3.Lerp(pos,new Vector3(-1.3f,SkyHeight+3.15f,2.25f),Sweep(finale,1,6));
        }

        static float SkyFinale(float age,int mask,int end) =>
            mask!=7 ? -1 : end==0 ? age-21 : MailAge(end);

        Vector3 PilotPosition()
        {
            float age=Mathf.Max(0,MailAge(SkyStart));
            return SkySeat(age,SkyFinale(age,Delivered,CrownStart));
        }

        static bool LandDue(int start,int mask,int end)
        {
            float age=MailAge(start);
            return mask==7 ? SkyFinale(age,mask,end)>=17 : age>=2*Circuit;
        }

        static void SkyDefaults(Props defaults,Props current)
        {
            foreach (var k in new[]{PilotKey,LaunchKey,ParcelKey,CrownKey})
                if (!current.ContainsKey(k)) defaults[k]=0;
            int owner=current[PilotKey] as int? ?? 0;
            var room=CabaretNetwork.Room;
            if (owner==0 || room==null) return;
            int start=current[LaunchKey] as int? ?? 0;
            if (!room.Players.ContainsKey(owner) || LandDue(start,current[ParcelKey] as int? ?? 0,current[CrownKey] as int? ?? 0))
                room.SetCustomProperties(new Props{{PilotKey,0},{LaunchKey,0},{CrownKey,0}},
                    new Props{{PilotKey,owner},{LaunchKey,start}});
        }

        void Pilot(bool board)
        {
            int old=board ? 0 : Visitor;
            if (SkyPilot!=old || board && OwlDeer!=3) return;
            int next=board ? Visitor : 0;
            if (!CabaretNetwork.Online)
            {
                air.SoloPilot=next;
                air.SoloLaunch=board ? Stamp() : 0;
                air.SoloCrown=0;
                return;
            }
            var edit=new Props{{PilotKey,next}};
            var before=new Props{{PilotKey,old}};
            if (!NativeCabaretClient.Active)
            {
                edit[LaunchKey]=board ? Stamp() : 0;
                edit[CrownKey]=0;
                before[LaunchKey]=SkyStart;
            }
            CabaretNetwork.Room?.SetCustomProperties(edit,before);
        }

        void SendParcel(int id)
        {
            int mask=Delivered, next=mask|(1<<id);
            if (next==mask) return;
            if (!CabaretNetwork.Online)
            {
                air.SoloMask=next;
                if (next==7) air.SoloCrown=Stamp();
                return;
            }
            var edit=new Props{{ParcelKey,NativeCabaretClient.Active ? id : next}};
            var before=new Props{{ParcelKey,mask}};
            if (!NativeCabaretClient.Active)
            {
                before[PilotKey]=Visitor;
                before[LaunchKey]=SkyStart;
                if (next==7) edit[CrownKey]=Stamp();
            }
            CabaretNetwork.Room?.SetCustomProperties(edit,before);
        }

        bool UseBoardingGift(Vector3 at,Vector3 body,Vector3 forward,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            if (OwlDeer!=3 || !air.Ticket || body.z< -23.37f ||
                (body-concert.Frame.localPosition).sqrMagnitude>4) return false;
            var target=concert.Frame.localPosition+air.Ticket.localPosition;
            if (Vector3.Dot(forward,(target-at).normalized)<.987f) return false;
            hint=SkyPilot==0 ? key+L.T("   Лететь над деревней   •   Звёздные сани") : L.T("Сани уже в полёте");
            if (pressed && SkyPilot==0) Pilot(true);
            return true;
        }

        static int Passing(float age)
        {
            float lane=Mathf.Repeat(age,Circuit);
            for (int i=0;i<3;i++) if (Mathf.Abs(lane-(4+i*8))<=CatchWindow) return i;
            return -1;
        }

        static int ParcelCount(int n) => (n&1)+((n>>1)&1)+((n>>2)&1);

        void ChooseGift()
        {
            var a=air;
            for (int i=0;i<3;i++)
            {
                a.Selected=(a.Selected+1)%3;
                if (Delivered==7 || (Delivered&(1<<a.Selected))==0) break;
            }
            PostSound(a.Chord,"places-pin",.35f,.86f+.12f*a.Selected);
        }

        string ControlSky(bool pressed,bool change,bool leave,KeyCode key)
        {
            var a=air;
            float age=Mathf.Max(0,MailAge(SkyStart));
            var back=key==KeyCode.Q ? KeyCode.X : KeyCode.Q;
            string exit="     "+back+L.T("   Вернуться");
            if (leave)
            {
                Pilot(false);
                return L.T("Возвращаемся к лавке");
            }
            int mask=Delivered, over=Passing(age);
            float finale=SkyFinale(age,mask,CrownStart);
            if (finale>=1) return L.T("Тайна открыта   •   Северный олень")+exit;
            float falling=age-a.Released;
            if (falling<Fall) return L.T("Подарок в пути")+exit;
            if (change) ChooseGift();
            if (pressed)
            {
                int id=a.Dropped=a.Selected;
                a.Released=age;
                a.Hit=over==id && (mask==7 || (mask&(1<<id))==0);
                a.Release=SkySeat(age,-1)-Vector3.up*(SkyHeight+.38f);
                a.Landing=a.Hit ? a.Targets[id] : SkySeat(age+Fall,-1)-Vector3.up*(SkyHeight+4.17f);
                if (!a.Hit) a.Landing+=Vector3.forward*1.22f;
                PostSound(a.Chord,"places-toss",.54f);
                if (a.Hit) SendParcel(id);
                else a.Bad=age;
            }
            if (age-a.Bad<2.28f) return L.T("Мимо   •   Совместите подарок и знак на трубе")+exit;
            string cargo=(key==KeyCode.T ? KeyCode.Y : KeyCode.T)+L.T("   Сменить   •   ")+AddressName(a.Selected);
            string chute=over>=0 ? "   "+key+L.T("   Бросить   •   ")+AddressName(over) : L.T("   Ищите золотое кольцо");
            return cargo+chute+"   "+ParcelCount(mask)+"/3"+exit;
        }

        string SkyKeys(bool pressed,KeyCode key)
        {
            return ControlSky(pressed,WorldKeys.Down(key==KeyCode.T ? KeyCode.Y : KeyCode.T),
                WorldKeys.Down(key==KeyCode.Q ? KeyCode.X : KeyCode.Q),key);
        }

        internal static bool RideSky(PlayerController pc,bool input,bool pressed,KeyCode key,
            System.Action<Vector3,Quaternion> travel,out string hint)
        {
            hint="";
            var p=instance;
            if (!p || !p.air.Root) return false;
            var a=p.air;
            if (p.SkyPilot!=Visitor || p.SkyStart==0)
            {
                if (!a.Seated) return false;
                a.Seated=false;
                if (!NativeCabaretClient.Active)
                    travel(p.transform.TransformPoint(new Vector3(21.16f,.98f,-21.82f))-Vector3.up*a.Offset,Quaternion.Euler(0,180,0));
                return true;
            }
            if (!a.Seated)
            {
                a.Seated=true;
                if (!NativeCabaretClient.Active)
                {
                    a.Offset=pc.col && pc.col.enabled ? pc.col.bounds.center.y-pc.rb.position.y : 0;
                    travel(p.transform.TransformPoint(p.PilotPosition())-Vector3.up*a.Offset,Quaternion.identity);
                    pc.Kinematic(.1f);
                }
            }
            pc.MoveMult(0,.15f);
            pc.CrouchOverride(.15f);
            if (input) hint=p.SkyKeys(pressed,key);
            return true;
        }
    }
}
