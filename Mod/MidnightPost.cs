using System;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class MidnightPost
    {
        const string Prefix="StarlightCabaret.post.";
        static readonly string[] Keys={"letter","tag","atlas","lock","music","bearing","sky"};
        static readonly string[] Buttons={"pine","bell","moon"};
        static readonly string[] Evidence={
            "The archivist’s letter says the noon mailbag carried a pine seal.",
            "The sleigh tag records a bell seal on the first delivery at dawn.",
            "The astronomer signed the midnight dispatch with a moon seal."
        };
        static readonly string[] Labels={"Read the archivist’s letter","Examine the sleigh tag","Study the astronomer’s atlas"};
        static readonly string[] Bearings={"Hearth","Crown","Comet"};
        static readonly int[] Tune={0,1,2,1,0,2,3,2,1,2,0,3};
        readonly VenueModel hall;
        readonly int[] solo=new int[7];
        readonly Transform lid, carousel, tube;
        readonly Vector3 carouselBase;
        readonly Transform[] meteors;
        readonly Vector3[] origins;
        readonly MeshRenderer[] trails;
        readonly MeshRenderer carouselRenderer;
        bool journal;
        int lastBeat=-1, lastMusic;
        float noteUntil, turn;
        string note="";
        static bool Online => PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode;
        static int Clock => Online?PhotonNetwork.ServerTimestamp:Environment.TickCount;
        public MidnightPost(VenueModel hall)
        {
            this.hall=hall;
            var root=hall.Root.transform;
            lid=root.Find("Music chest lid");carousel=root.Find("Clockwork carousel");tube=root.Find("Turning telescope");
            meteors=Enumerable.Range(0,9).Select(i=>root.Find("Meteor "+i)).ToArray();
            if(!lid || !carousel || !tube || meteors.Any(t=>!t))throw new InvalidOperationException("Missing animated post mechanism");
            origins=meteors.Select(t=>t.localPosition).ToArray();
            trails=meteors.Select(t=>t.GetComponent<MeshRenderer>()).ToArray();
            carouselBase=carousel.localPosition;carouselRenderer=carousel.GetComponent<MeshRenderer>();
        }

        public static void Defaults(Props defaults,Props current)
        {
            foreach(string key in Keys)if(!current.ContainsKey(Prefix+key))defaults[Prefix+key]=0;
        }
        int Read(int id)=>Online?(PhotonNetwork.CurrentRoom.CustomProperties[Prefix+Keys[id]] as int? ?? 0):solo[id];
        void Write(int id,int value,int expected,int timer=-1)
        {
            int now=Clock;
            if(now==0)now=1;
            if(!Online)
            {
                if(solo[id]!=expected)return;
                solo[id]=value;
                if(timer>=0)solo[timer]=now;
                return;
            }
            string key=Prefix+Keys[id];
            var edit=new Props{{key,value}};
            if(timer>=0)edit[Prefix+Keys[timer]]=now;
            PhotonNetwork.CurrentRoom.SetCustomProperties(edit,new Props{{key,expected}});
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
            turn=Mathf.MoveTowardsAngle(turn,(Read(5)-2)*36,110*Time.deltaTime);
            tube.localRotation=Quaternion.Euler(0,turn,0);
            float sky=PostRules.Age(clock,Read(6));
            for(int i=0;i<meteors.Length;i++)
            {
                float elapsed=sky-.24f-i*.78f;
                bool active=elapsed>=0 && elapsed<1.65f;
                trails[i].enabled=active;
                if(active)
                {
                    float t=elapsed/1.65f;
                    meteors[i].localPosition=origins[i]+new Vector3(5.6f*t,-3.4f*t,0);
                    meteors[i].localScale=Vector3.one*Mathf.Min(1,Mathf.Min(t*8,(1-t)*8));
                }
            }
        }

        public bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            if(Vector3.Distance(pos,new Vector3(-24.44f,1.81f,-12.80f))<1.55f)
            {
                hint=key+"   Read the night clerk’s duplicate ledger";
                if(pressed){if(Read(0)==0)Write(0,1,0);Say("Noon manifest • The clerk copied a pine seal beside the archivist’s signature.");}
                return true;
            }
            for(int i=0;i<hall.PostClues.Length;i++)
            {
                if(Vector3.Distance(pos,hall.PostClues[i])>1.60f)continue;
                hint=key+"   "+Labels[i];
                if(pressed){if(Read(i)==0)Write(i,1,0);Say(Evidence[i]);}
                return true;
            }
            if(Vector3.Distance(pos,hall.Telescope)<1.9f)
            {
                int bearing=Read(5),next=(bearing+1)%3;
                bool shower=PostRules.Age(Clock,Read(6))<8.2f;
                hint=shower?"Meteor watch   •   Look north through the glass or from the garden":key+"   Turn telescope to "+Bearings[next];
                if(pressed && !shower)
                {
                    Write(5,next,bearing,next==2?6:-1);
                    Say(next==2?"Comet transit! A shower is crossing the northern sky.":"The brass tube turns toward "+Bearings[next]+".");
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
                hint=PostRules.Age(Clock,old)<7?"The clockwork carousel is playing":key+"   Wind the music box again";
                if(pressed && PostRules.Age(Clock,old)>=7)Write(4,Clock==0?1:Clock,old);
                return true;
            }
            if(Read(0)+Read(1)+Read(2)<3)
            {
                hint="Three missing dispatches   •   Search the archive, sleigh and star atlas";return true;
            }
            hint=key+"   Stamp "+Buttons[button]+"   •   "+new[]{"Dawn","Noon","Midnight"}[progress]+" dispatch";
            if(pressed)
            {
                int next=PostRules.Stamp(progress,button);
                Write(3,next,progress,next==3?4:-1);
                Say(next==0?"The latch slipped. Begin again with the dawn dispatch.":next<3?"The seal fits. The next latch is ready.":"The last latch opens.");
            }
            return true;
        }
        public void Draw(KeyCode journalKey)
        {
            if(journal)
            {
                GUILayout.BeginArea(new Rect(20,24,Mathf.Min(440,Screen.width-40),255),GUI.skin.box);
                GUILayout.Label("THE MIDNIGHT POST   •   Dispatch journal");
                GUILayout.Space(7);
                for(int i=0;i<Evidence.Length;i++)
                    GUILayout.Label(Read(i)==1?Evidence[i]:new[]{"Missing: the archive letter","Missing: the sleigh tag","Missing: the star atlas"}[i]);
                GUILayout.Space(7);
                GUILayout.Label(Read(3)==3?"The lost music box has been recovered.":"Archive lock order: dawn, noon, midnight.");
                GUILayout.Label(journalKey+"   Close journal");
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
