using System;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class WinterglassLine
    {
        const string Prefix="StarlightCabaret.rail.";
        static readonly string[] Keys={"ticket","west","north","east","trip","firstArrival","globe"};
        readonly int[] solo=new int[7];
        readonly Vector3[] stations;
        readonly Transform engine,screen,village;
        readonly Transform[] mirrors,beams;
        readonly MeshRenderer[] beamRenderers;
        readonly Vector3 engineHome,doorHome;
        int sounded;
        static bool Online=>PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode;
        static int Clock=>Online?PhotonNetwork.ServerTimestamp:Environment.TickCount;
        public WinterglassLine(VenueModel hall)
        {
            stations=hall.RailStations;
            Transform root=hall.Root.transform;
            engine=root.Find("Winterglass locomotive");screen=root.Find("Lost luggage screen");village=root.Find("Keepsake village");
            mirrors=Enumerable.Range(1,3).Select(i=>root.Find("Prism mirror "+i)).ToArray();
            beams=Enumerable.Range(0,4).Select(i=>root.Find("Moonbeam "+i)).ToArray();
            if(stations.Length!=6 || !engine || !screen || !village || mirrors.Any(t=>!t) || beams.Any(t=>!t))
                throw new InvalidOperationException("Incomplete Winterglass line");
            beamRenderers=beams.Select(t=>t.GetComponent<MeshRenderer>()).ToArray();
            engineHome=engine.localPosition;doorHome=screen.localPosition;
            var door=screen.gameObject.AddComponent<BoxCollider>();door.center=Vector3.up*1.39f;door.size=new Vector3(2.76f,2.78f,.71f);
        }
        public static void Defaults(Props pending,Props current)
        {
            foreach(string key in Keys)if(!current.ContainsKey(Prefix+key))pending[Prefix+key]=0;
        }
        int Read(int id)=>Online?(PhotonNetwork.CurrentRoom.CustomProperties[Prefix+Keys[id]] as int? ?? 0):solo[id];
        void Write(int id,int expected,int value,bool first=false)
        {
            if(!Online)
            {
                if(solo[id]!=expected)return;
                solo[id]=value;if(first)solo[5]=value;return;
            }
            string key=Prefix+Keys[id];
            var edit=new Props{{key,value}};
            var previous=new Props{{key,expected}};
            // Check signal state at the server as the bell and the mirrors can be used simultaneously.
            if(id>=1 && id<=3)previous[Prefix+Keys[5]]=0;
            if(first)
            {
                edit[Prefix+Keys[5]]=value;
                previous[Prefix+Keys[5]]=0;
                for(int i=0;i<=3;i++)previous[Prefix+Keys[i]]=1;
            }
            PhotonNetwork.CurrentRoom.SetCustomProperties(edit,previous);
        }
        public void RefreshGate()
        {
            int first=Read(5);
            float progress=first==0?0:Mathf.Clamp01((PostRules.Age(Clock,first)-4.5f)/1.4f);
            // Move the collider along with the luggage so other visitors see the same doorway.
            screen.localPosition=doorHome+Vector3.right*(3.05f*Mathf.SmoothStep(0,1,progress));
        }
        public void Tick(Action<int> play)
        {
            int now=Clock,trip=Read(4),first=Read(5);
            bool powered=Read(0)!=0;
            bool lit=powered;
            for(int i=0;i<4;i++)
            {
                // An incorrectly angled mirror sends real light to a dead end.
                beamRenderers[i].enabled=lit;
                if(i==0){beams[i].localScale=new Vector3(2.54f,1,1);continue;}
                bool correct=Read(i)==1;
                float incomingTurn=i==1?-90:i==2?0:90;
                float angle=correct?incomingTurn:incomingTurn+180;
                float length=correct?(i==1?3.3f:i==2?3f:4.58f):(i==1?2.25f:i==2?2.48f:1.59f);
                beams[i].localScale=new Vector3(length,1,1);
                beams[i].localRotation=Quaternion.Euler(0,angle,0);
                float face=i==3?45:-45;
                mirrors[i-1].localRotation=Quaternion.Euler(0,correct?face:face+90,0);
                lit=lit&&correct;
            }
            float age=PostRules.Age(now,trip);
            float distance=0;
            if(trip!=0)
            {
                float t=Mathf.Clamp01(age/5.1f);
                distance=5.70f*Mathf.SmoothStep(0,1,t);
                if(age>7)distance*=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-7)/5.1f));
                if(sounded!=trip && age<1.2f){play(2);sounded=trip;}
            }
            engine.localPosition=engineHome+Vector3.right*distance;
            int wind=Read(6);float elapsed=PostRules.Age(now,wind);
            if(first!=0 && wind!=0)village.localRotation=Quaternion.Euler(0,Mathf.Min(12,elapsed)*30,0);
        }
        public bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            int closest=-1;float best=1.85f;
            for(int i=0;i<stations.Length;i++)
            {
                float d=Vector3.Distance(pos,stations[i]);
                if(d<best){closest=i;best=d;}
            }
            if(closest<0)return false;
            int now=Clock;if(now==0)now=1;
            if(closest==0)
            {
                bool punched=Read(0)!=0;
                hint=punched?"Ticket punched   •   Follow the silver beam in the icehouse":key+"   Punch the last passenger’s ticket";
                if(pressed && !punched)Write(0,0,1);
            }
            else if(closest<=3)
            {
                bool live=Read(0)!=0;
                hint=Read(5)!=0?"The moonlight signal is locked":live?key+"   Turn the prism   •   Follow its reflection":"The projector is dark   •   Visit the ticket parlour";
                if(pressed && live && Read(5)==0){int old=Read(closest);Write(closest,old,1-old);}
            }
            else if(closest==4)
            {
                bool ready=Read(5)!=0 || (Read(0)!=0 && Read(1)==1 && Read(2)==1 && Read(3)==1);
                int last=Read(4);
                bool moving=last!=0 && PostRules.Age(now,last)<12.3f;
                hint=!ready?"The departure signal is dark   •   Follow the icehouse beam":moving?"The last train is calling at Platform 03":key+"   Ring the departure bell";
                if(pressed && ready && !moving)Write(4,last,now,Read(5)==0);
            }
            else
            {
                if(Read(5)==0)return false;
                int last=Read(6);bool winding=last!=0 && PostRules.Age(now,last)<12;
                hint=winding?"Two lanterns stand beside the miniature cabaret. Someone waited here.":key+"   Wind the keeper’s snowglobe";
                if(pressed && !winding)Write(6,last,now);
            }
            return true;
        }
    }
}
