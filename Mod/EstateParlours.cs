using System;
using System.Collections.Generic;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // One clock and one choice per toy, with the same layout in Server/src/parlour.rs.
        // All poses are functions of elapsed room time, including when re-entering a room.
        enum Toy { Drums, Parcel, Mantel, Mail, Stars, Stamp, Bird, Organ, Wheel }
        static readonly Vector3[] contacts = {
            V(3.52f,1.21f,-12.80f), V(-12.12f,1.13f,-9.56f), V(11.76f,1.04f,-9.13f),
            V(-13.39f,1.38f,-12.99f), V(20.51f,1.13f,-10.75f), V(-5.39f,1.16f,-34.02f),
            V(-3.12f,1.14f,-35.04f), V(9f,1.08f,-35.04f), V(3.56f,1.13f,-38.55f)
        };
        static readonly int[] choices = {2,3,4,3,3,3,2,5,3};
        static readonly string[] sounds = {"march","silk","pipe3","paper","sky","stamp","cuckoo","pipe","wheel"};
        readonly List<Parlour> parlours = new List<Parlour>();
        internal static void ParlourDefaults(ExitGames.Client.Photon.Hashtable pending,ExitGames.Client.Photon.Hashtable current=null)
            => EstateAction.Defaults(pending,current,contacts.Length);

        sealed class Parlour : EstateAction
        {
            internal readonly Toy Id;
            internal Parlour(Toy id):base(((int)id).ToString(),choices[(int)id]) => Id=id;
            internal Transform Stage;
            internal Transform[] Buttons;
            internal Light Lamp;
            internal AudioSource Voice;
            internal AudioSource[] Pipes;
            internal Action<float,int> Animate;
            internal int Heard;
            internal int Mode;
            internal float Age = 60;
        }

        // Independent of render culling so sleeping props keep their support.
        // Solid bodies match Server/src/parlour.rs. All moving parts are ornamental.
        void ParlourCases()
        {
            void Case(Vector3 at,Vector3 size)
            {
                var box=Child(transform,"Parlour case",at).gameObject.AddComponent<BoxCollider>();
                box.size=size;
            }
            Case(V(3.52f, 1.34f, -13.52f), V(0.77f, 2.68f, 0.79f));
            Case(V(3.52f, 1.22f, -13.14f), V(0.56f, 0.32f, 0.58f));
            Case(V(-3.52f, 1.34f, -13.52f), V(0.77f, 2.68f, 0.79f));
            Case(V(-3.52f, 1.22f, -13.14f), V(0.56f, 0.32f, 0.58f));
            Case(V(-12.12f, 1.15f, -9.26f), V(0.67f, 0.94f, 0.53f));
            Case(V(-13.24f, 1.05f, -12.99f), V(0.32f, 1.91f, 1.32f));
            Case(V(20.78f, 1.35f, -10.75f), V(0.48f, 2.7f, 2.52f));
            Case(V(-5.25f, 1.45f, -34.02f), V(0.36f, 2.52f, 1.79f));
            Case(V(-3.12f, 1.54f, -35.28f), V(1.71f, 2.68f, 0.44f));
            Case(V(9.0f, 0.84f, -35.20f), V(2.87f, 0.89f, 0.24f));
            Case(V(7.31f, 1.24f, -34.87f), V(0.76f, 2.23f, 0.39f));
            Case(V(6.62f, 0.95f, -35.11f), V(0.69f, 1.65f, 0.4f));
            Case(V(10.69f, 1.24f, -34.87f), V(0.76f, 2.23f, 0.39f));
            Case(V(11.38f, 0.95f, -35.11f), V(0.69f, 1.65f, 0.4f));
            Case(V(3.79f, 1.54f, -38.55f), V(0.25f, 2.69f, 5.1f));
            Case(V(3.53f, 1.77f, -38.55f), V(0.38f, 2.17f, 2.09f));
        }

        // (2.34.33) a step per part and per room: built under the hall's frame budget, not in one 1-3 s frame
        System.Collections.IEnumerator BuildParlours()
        {
            ParlourCases(); yield return null;
            yield return MakeFinishes(); yield return null;
            yield return MakeCabinets(); yield return null;
            MakeTextiles(); yield return null;
            for(int i=0;i<contacts.Length;i++)
            {
                var id=(Toy)i;HallStaging.Part=id.ToString();
                var stage=Room("Christmas • "+id,contacts[i]);
                float yaw=id==Toy.Mantel || id==Toy.Parcel ? 180 : id==Toy.Drums || id==Toy.Bird || id==Toy.Organ ? 0 : -90;
                stage.localRotation=Quaternion.Euler(0,yaw,0);
                var p=new Parlour(id){Stage=stage};
                parlours.Add(p);
                p.Animate=id switch {
                    Toy.Drums => ToyGuard(stage), Toy.Parcel => SilkWorks(stage),
                    Toy.Mantel => MantelClock(stage), Toy.Mail => AirMail(stage),
                    Toy.Stars => SkyTheatre(stage), Toy.Stamp => Postcards(stage),
                    Toy.Bird => AlpineClock(stage), Toy.Organ => CrystalChoir(stage),
                    _ => SnowWheel(stage)
                };
                yield return null;
                p.Buttons=new Transform[id==Toy.Organ ? 5 : id==Toy.Drums ? 2 : 1];
                var basePlate=new Shape();
                for(int k=0;k<p.Buttons.Length;k++)
                {
                    var at=X*(id==Toy.Organ ? (k-2)*.58f : -7.04f*k);
                    if(id==Toy.Mantel)at=V(-.38f,0,.117f);
                    if(id==Toy.Parcel){
                        // Put the key ahead of the projecting worktop, on a brass boss.
                        at=V(0,-.067f,.153f);
                        Rod(basePlate,Gold,at-Z*.216f,at-Z*.083f,.133f,-1,20);
                    }
                    basePlate.Ring(Gold,at-Z*.084f,Z,0,.141f,.055f,20);
                    basePlate.Ring(Ink,at-Z*.029f,Z,0,.121f,.02f,20);
                    var button=new Shape();
                    button.Ring(id==Toy.Organ ? GlacierShade : Red,-Z*.025f,Z,0,.10f,.04f,20);
                    Star(button,Lit,Z*.02f,.087f,6);
                    p.Buttons[k]=EnamelToy(stage,"Star key",at,button);
                }
                EnamelToy(stage,"Key bezels",O,basePlate);
                p.Lamp=PoolOfLight(stage,id==Toy.Stars || id==Toy.Organ ? Glacier : Candle,2.95f);
                p.Lamp.transform.localPosition=Y*.64f+Z*.74f;
                p.Voice=WinterSource("Parlour • "+id,stage.localPosition,.36f);
                p.Voice.maxDistance=7;
                // Give each pipe its own playhead so transit time never decides
                // whether another note's release is allowed to finish.
                if(id==Toy.Organ){
                    p.Pipes=new AudioSource[p.Buttons.Length];
                    p.Pipes[0]=p.Voice;
                    for(int k=1;k<p.Pipes.Length;k++){
                        p.Pipes[k]=WinterSource("Pipe "+(k+1),stage.localPosition,.36f);
                        p.Pipes[k].maxDistance=7;
                    }
                }
                yield return null;
                DressRoom(stage,id);
                yield return null;
                if(id!=Toy.Wheel)p.Animate=LightCabinet(p);
                yield return null;
                p.Animate+=ReflectedLight(p);
                p.Animate(60,0);
                Show(stage,false);
                yield return null;
            }
        }
        // Sample once for the whole room. Keep trigonometry precise even
        // with a long-running Photon timestamp or a signed counter wrap.
        int roomTick;
        float RoomPhase(double rate) => (float)((unchecked((uint)roomTick)*.001*rate)%(Math.PI*2));
        float RoomDegrees(double rate) => (float)((unchecked((uint)roomTick)*.001*rate)%360);
        float RoomSeconds => unchecked((uint)roomTick)%3600000*.001f;

        static void PlayToy(Parlour p,int button)
        {
            if(p.Id==Toy.Drums || p.Id==Toy.Organ)p.Press(button,(_,__)=>button);
            else if(p.Id==Toy.Mantel)
                p.Press(button,(mode,age)=>mode!=1 || age>=5 ? 1 : age<1.8f ? 2 : age<3.2f ? 3 : 4);
            else p.Press(button);
        }
        static string ToyHint(Parlour p,int button)
        {
            switch(p.Id)
            {
                case Toy.Drums:return button==1?L.T("Сыграть марш щелкунчиков"):L.T("Сыграть барабанную дробь");
                case Toy.Parcel:return p.Mode==1?L.T("Завязать мятный бант"):p.Mode==2?L.T("Завязать золотой бант"):L.T("Завязать алый бант");
                case Toy.Mantel:
                    if(p.Mode==1 && p.Age<5)
                        return p.Age<1.8f ? L.T("Выбрать лазурный перезвон") : p.Age<3.2f ? L.T("Выбрать золотой перезвон") : L.T("Выбрать рубиновый перезвон");
                    return L.T("Завести каминные часы");
                case Toy.Mail:return L.T("Отправить крылатое письмо");
                case Toy.Stars:return p.Mode==1?L.T("Зажечь созвездие зайца"):p.Mode==2?L.T("Зажечь созвездие ели"):L.T("Зажечь созвездие оленя");
                case Toy.Stamp:return L.T("Напечатать зимнюю открытку");
                case Toy.Bird:return L.T("Разбудить кукушку");
                case Toy.Organ:return L.T("Ледяной орган") + "  •  " + (button switch {1=>"A",2=>"G",3=>"E",4=>"D",_=>"C"});
                default:return p.Mode==1 ? L.T("Ускорить колесо") : p.Mode==2 ? L.T("Пустить колесо назад") : L.T("Завести снежное колесо");
            }
        }
        bool UseParlour(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            if(pos.y<.1f || pos.y>2.6f)return false;
            foreach(var p in parlours)
            {
                if(!p.Stage.gameObject.activeSelf)continue;
                // Check the adjacent wall as well as the front of each stand.
                if(p.Id switch {
                    Toy.Drums or Toy.Bird => Mathf.Abs(pos.x)>=5,
                    Toy.Parcel => pos.x<=-13, Toy.Mantel => pos.x>=13,
                    Toy.Mail => pos.z<=-14, Toy.Stamp => pos.z<=-35.5f,
                    Toy.Wheel => pos.x>=4, _ => false
                })continue;
                var offset=Quaternion.Inverse(p.Stage.localRotation)*(pos-p.Stage.localPosition);
                if(offset.z<.05f || offset.z>2.3f)continue;
                Transform eye=null;
                float best=.83f;int selected=0;
                for(int k=0;k<p.Buttons.Length;k++)
                {
                    var button=p.Buttons[k];
                    if((offset-button.localPosition).sqrMagnitude>2.30f*2.30f)continue;
                    if(!eye){var cam=Camera.main;if(!cam)return false;eye=cam.transform;}
                    var ray=button.position-eye.position;
                    float dot=Vector3.Dot(eye.forward,ray.normalized);
                    if(dot<=best || ray.sqrMagnitude>2.7f*2.7f)continue;
                    best=dot;selected=k+1;
                }
                if(selected==0 || !p.Available)continue;
                hint=key+"   "+ToyHint(p,selected);
                if(pressed)PlayToy(p,selected);
                return true;
            }
            return false;
        }
        Vector3 lightEye;
        void TickParlours(Vector3 pos)
        {
            int now=roomTick=EstateCue.Clock;
            var camera=Camera.main;
            lightEye=camera?transform.InverseTransformPoint(camera.transform.position):pos;
            foreach(var p in parlours)
            {
                float d=(pos-p.Stage.localPosition).sqrMagnitude;
                bool near=hall.Visible && d<15*15;
                Show(p.Stage,near);
                if(!near){
                    if(p.Pipes!=null){
                        foreach(var pipe in p.Pipes)if(pipe.isPlaying)pipe.Stop();
                    }else if(p.Voice.isPlaying)p.Voice.Stop();
                    p.Heard=0;
                    continue;
                }
                var state=p.State;
                int mode=p.Mode=state[0];
                float age=p.Age=mode==0?60:Mathf.Min(60,PostRules.Age(now,state[1]));
                int active=p.Buttons.Length>1 ? Mathf.Max(0,mode-1) : 0;
                var source=p.Buttons[active].position;
                if(p.Heard!=state[1])
                {
                    p.Heard=state[1];
                    if(p.Pipes!=null)p.Voice=p.Pipes[active];
                    if(mode>0 && age<60 && CabaretPlugin.Active && p.Voice.isActiveAndEnabled)
                    {
                        string cue=sounds[(int)p.Id];
                        if(p.Id==Toy.Mantel && mode>1)cue="pipe"+(mode==2?5:mode==3?4:2);
                        if(p.Id==Toy.Drums && mode==2)cue="roll";
                        if(p.Id==Toy.Organ)cue+=6-mode;
                        var clip=CabaretPlugin.Active.Foley?.WinterCue("winter-room-"+cue);
                        if(clip && age<clip.length)
                        {
                            p.Voice.transform.position=source;
                            p.Voice.clip=clip;
                            p.Voice.time=age;
                            p.Voice.Play();
                        }
                    }
                }
                for(int k=0;k<p.Buttons.Length;k++)
                {
                    float push=k==active?Pulse(age,.35f):0;
                    p.Buttons[k].localScale=Vector3.one*(1+.09f*Wave(RoomPhase(4)+k)+.47f*push);
                    p.Buttons[k].localRotation=Quaternion.Euler(0,0,60*Mathf.SmoothStep(0,1,age/.4f));
                }
                p.Lamp.transform.position=source+p.Stage.forward*.74f+Y*.64f;
                p.Lamp.intensity=.14f+Pulse(age,.63f)*.50f+.14f*Window(age,4,.3f,.9f);
                p.Animate(age,mode);
                // Follow the animated lamp, including the second drum across the gallery.
                float distance=(lightEye-transform.InverseTransformPoint(p.Lamp.transform.position)).magnitude;
                p.Lamp.enabled=distance<8.45f;
                p.Lamp.intensity*=Mathf.SmoothStep(0,1,(8.45f-distance)*.75f);
            }
        }
    }
}
