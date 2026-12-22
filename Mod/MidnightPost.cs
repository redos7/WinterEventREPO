using System;
using Photon.Pun;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class MidnightPost
    {
        internal const float ShowerDuration = 8.2f; // Server/src/activities.rs
        const string Prefix="StarlightCabaret.post.";
        static readonly string[] Keys={"letter","tag","atlas","lock","music","bearing","sky"};
        static readonly string[] Buttons={L.T("ель"),L.T("колокол"),L.T("луна")};
        static readonly string[] Evidence={
            L.T("В письме архивариуса сказано: полуденный мешок шёл под печатью с елью."),
            L.T("На бирке саней отмечена печать с колоколом — первая доставка, на рассвете."),
            L.T("Полуночную депешу астроном скрепил печатью с луной.")
        };
        static readonly string[] Labels={L.T("Прочесть письмо архивариуса"),L.T("Осмотреть бирку на санях"),L.T("Изучить атлас астронома")};
        static readonly string[] Bearings={L.T("Очаг"),L.T("Корону"),L.T("Комету")};
        static readonly int[] Tune={0,1,2,1,0,2,3,2,1,2,0,3};
        readonly VenueModel hall;
        readonly int[] solo=new int[7];
        readonly Transform lid, carousel, tube;
        readonly Vector3 carouselBase;
        readonly MeshRenderer carouselRenderer;
        internal readonly EstateCue Letter=new EstateCue("letter");
        internal readonly EstateCue[] Seals={new EstateCue("seal0"),new EstateCue("seal1"),new EstateCue("seal2")};
        readonly EstateCue scope=new EstateCue("scope");
        internal float Bearing=>turn;
        bool journal;
        int lastBeat=-1, lastMusic;
        float noteUntil, turn;
        string note="";
        static bool Online => CabaretNetwork.Online;
        static int Clock => WinterNight.Clock;
        public MidnightPost(VenueModel hall)
        {
            this.hall=hall;
            var root=hall.Root.transform;
            lid=root.Find("Music chest lid");carousel=root.Find("Clockwork carousel");tube=root.Find("Turning telescope");
            if(!lid || !carousel || !tube)throw new InvalidOperationException("Missing animated post mechanism");
            // The standalone GLB has its own baked shower. The game draws the
            // same cue on the camera-centred star shell, even after SetVisible.
            for(int i=0;i<9;i++)root.Find("Meteor "+i)?.gameObject.SetActive(false);
            carouselBase=carousel.localPosition;carouselRenderer=carousel.GetComponent<MeshRenderer>();
        }

        // TextMeshPro needs an active parent when it sizes the first line.
        // Seat the plaque on the header above the letter slots, clear of the garland.
        internal void HangSign()
        {
            try{
                var sign=FestiveLettering.Plaque(hall.Root.transform,"midnight post",Treatment.Gilt,
                    new Vector3(-17.5f,3.69f,-8.34f),Vector3.back,new Vector2(3.85f,.49f),
                    L.T("ПОЛНОЧНАЯ ПОЧТА"),"Midnight Post plaque");
                sign.fontSizeMax=3.5f;
                sign.ForceMeshUpdate();
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Post plaque: "+e.Message);}
        }

        public static void Defaults(Props defaults,Props current)
        {
            foreach(string key in Keys)if(!current.ContainsKey(Prefix+key))defaults[Prefix+key]=0;
        }
        internal float Age(int id)=>PostRules.Age(Clock,Read(id));
        internal int Read(int id)=>Online?(CabaretNetwork.Room.CustomProperties[Prefix+Keys[id]] as int? ?? 0):solo[id];
        void Write(int id,int value,int expected,int timer=-1,EstateCue cue=null)
        {
            int now=Clock;
            if(now==0)now=1;
            if(!Online)
            {
                if(solo[id]!=expected)return;
                cue?.Mark(null,now);
                solo[id]=value;
                if(timer>=0)solo[timer]=now;
                return;
            }
            string key=Prefix+Keys[id];
            var edit=new Props{{key,value}};
            cue?.Mark(edit,now);
            if(timer>=0)edit[Prefix+Keys[timer]]=now;
            CabaretNetwork.Room.SetCustomProperties(edit,new Props{{key,expected}});
        }
        void Say(string text)
        {
            note=text;noteUntil=Time.unscaledTime+4;
        }
        public void Visit()
        {
            journal=false;noteUntil=0;lastBeat=-1;
            turn=(Read(5)-2)*36;lastMusic=Read(4);
        }
        public void Tick(bool openJournal,Action<int> play)
        {
            if(openJournal)journal=!journal;
            int music=Read(4),clock=Clock;
            float age=PostRules.Age(clock,music);
            bool solved=Read(3)==3;
            float open=solved?Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.9f)):0;
            // The lid hinges on its rear edge. The little carousel rises after it clears the lid.
            lid.localRotation=Quaternion.Euler(79*open,0,0);
            float rise=solved?Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.35f)/.95f)):0;
            carouselRenderer.enabled=solved && rise>.015f;
            carousel.localPosition=carouselBase+Vector3.up*(rise*.14f-(1-rise)*.64f);
            carousel.localRotation=Quaternion.Euler(0,solved?Mathf.Min(age,10)*67:0,0);
            if(music!=lastMusic){lastBeat=-1;lastMusic=music;}
            if(solved && age>=.65f && age<.65f+.46f*Tune.Length)
            {
                int beat=(int)((age-.65f)/.46f);
                if(beat!=lastBeat){play(Tune[beat]);lastBeat=beat;}
            }
            int bearing=Read(5);
            float angle=(bearing-2)*36;
            turn=Mathf.MoveTowards(((bearing+2)%3-2)*36,angle,110*Mathf.Min(scope.Age,1));
            tube.localRotation=Quaternion.Euler(0,turn,0);
        }

        public bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            if(Vector3.Distance(pos,new Vector3(-24.44f,1.81f,-12.80f))<1.55f)
            {
                hint=key+L.T("   Прочесть копию книги ночного писаря");
                if(pressed){Write(0,1,Read(0),cue:Letter);Say(L.T("Полуденная ведомость • Рядом с подписью архивариуса писарь оттиснул печать с елью."));}
                return true;
            }
            for(int i=0;i<hall.PostClues.Length;i++)
            {
                float distance=Vector3.Distance(pos,hall.PostClues[i]);
                if(distance>1.60f || (i==2 && Vector3.Distance(pos,hall.Telescope)<distance))continue;
                hint=key+"   "+Labels[i];
                if(pressed){if(i==0)Write(0,1,Read(0),cue:Letter);else if(Read(i)==0)Write(i,1,0);Say(Evidence[i]);}
                return true;
            }
            if(Vector3.Distance(pos,hall.Telescope)<1.9f)
            {
                int bearing=Read(5),next=(bearing+1)%3;
                bool shower=PostRules.Age(Clock,Read(6))<ShowerDuration;
                hint=shower?L.T("Звездопад   •   Смотрите на север сквозь стекло или из сада"):key+L.T("   Навести телескоп на ")+Bearings[next];
                if(pressed && !shower)
                {
                    Write(5,next,bearing,next==2?6:-1,scope);
                    Say(next==2?L.T("Комета! Над северным небом идёт звездопад."):L.T("Латунная труба поворачивается: теперь в ней ")+new[]{L.T("Очаг"),L.T("Корона"),L.T("Комета")}[next]+".");
                }
                return true;
            }
            int button=-1;float best=1.67f;
            for(int i=0;i<hall.SealButtons.Length;i++)
            {
                float d=Vector3.Distance(pos,hall.SealButtons[i]);
                if(d<best){best=d;button=i;}
            }
            if(button<0)return false;
            int progress=Read(3);
            if(progress==3)
            {
                int old=Read(4);
                hint=PostRules.Age(Clock,old)<7?L.T("Заводная карусель играет"):key+L.T("   Завести музыкальную шкатулку ещё раз");
                if(pressed && PostRules.Age(Clock,old)>=7)Write(4,Clock==0?1:Clock,old);
                return true;
            }
            if(Read(0)+Read(1)+Read(2)<3)
            {
                hint=L.T("Три пропавшие депеши   •   Ищите в архиве, на санях и в звёздном атласе");return true;
            }
            hint=key+L.T("   Печать: ")+Buttons[button]+L.T("   •   депеша: ")+new[]{L.T("рассвет"),L.T("полдень"),L.T("полночь")}[progress];
            if(pressed)
            {
                int next=PostRules.Stamp(progress,button);
                Write(3,next,progress,next==3?4:-1,Seals[button]);
                Say(next==0?L.T("Защёлка соскочила. Начните снова с рассветной депеши."):next<3?L.T("Печать подошла. Следующая защёлка готова."):L.T("Последняя защёлка открыта."));
            }
            return true;
        }
        public void Draw(KeyCode journalKey)
        {
            if(journal)
            {
                GUILayout.BeginArea(new Rect(20,24,Mathf.Min(440,Screen.width-40),255),GUI.skin.box);
                GUILayout.Label(L.T("ПОЛУНОЧНАЯ ПОЧТА   •   Журнал депеш"));
                GUILayout.Space(7);
                for(int i=0;i<Evidence.Length;i++)
                    GUILayout.Label(Read(i)==1?Evidence[i]:new[]{L.T("Не найдено: письмо из архива"),L.T("Не найдено: бирка с саней"),L.T("Не найдено: звёздный атлас")}[i]);
                GUILayout.Space(7);
                GUILayout.Label(Read(3)==3?L.T("Пропавшая музыкальная шкатулка найдена."):L.T("Порядок на замке архива: рассвет, полдень, полночь."));
                GUILayout.Label(Pad.Hint(journalKey+L.T("   Закрыть журнал")));
                GUILayout.EndArea();
            }
            if(Time.unscaledTime<noteUntil)
            {
                float w=Mathf.Min(680,Screen.width-24);
                GUI.Box(new Rect((Screen.width-w)/2,Screen.height-125,w,31),note);
            }
        }
    }
}
