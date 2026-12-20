using System;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    // An action that already has a gameplay property carries its presentation
    // clock in the same transaction. Native worlds originate these clocks in
    // Activities::intent; the client never submits its own time to the server.
    internal sealed class EstateCue
    {
        readonly string key;
        int solo;
        internal EstateCue(string name) => key="StarlightCabaret.cue."+name;
        // Cache one phase for every animation, light and effect in a frame.
        static int frame=-1, sample;
        internal static int Clock
        {
            get
            {
                if(!NativeCabaretClient.Active)
                    return CabaretNetwork.Online ? CabaretNetwork.Timestamp : Environment.TickCount;
                int current=UnityEngine.Time.frameCount;
                if(frame==current)return sample;
                int received=CabaretNetwork.Timestamp;
                double tick=NativeProps.RoomTickNow();
                if(tick<0)return received;
                int estimate=unchecked((int)(long)(tick*1000/NativeCabaretClient.TickHz));
                // Respect the world's extrapolation limit during a packet gap.
                int lead=unchecked(estimate-received);
                sample=unchecked(received+Math.Max(-80,Math.Min(250,lead)));
                frame=current;
                return sample;
            }
        }
        internal static float LightSeconds => CabaretNetwork.Online
            ? unchecked((uint)Clock)%3520000u*.001f : UnityEngine.Time.time;
        internal static int Stamp(int now) => now==0?1:now;
        internal int Start => CabaretNetwork.Online ? CabaretNetwork.Room.CustomProperties[key] as int? ?? 0 : solo;
        internal float Age => PostRules.Age(Clock,Start);
        internal void Mark(Props edit,int now)
        {
            if(!CabaretNetwork.Online)solo=Stamp(now);
            else if(!NativeCabaretClient.Active)edit[key]=Stamp(now);
        }
    }

    // Persistent choice plus a replayable start time. In Photon, initialize
    // the scalar compare-and-swap key before the first player can press.
    internal class EstateAction
    {
        const string Prefix="StarlightCabaret.parlour.";
        static readonly int[] idle=new int[2];
        readonly string key,stamp;
        readonly int count;
        internal int[] Solo=new int[2];
        internal EstateAction(string name,int choices)
        {
            key=Prefix+name;
            stamp=key+".at";
            count=choices;
        }
        internal static void Defaults(Props pending,Props current,int count)
        {
            for(int i=0;i<count+2;i++)
            {
                string key=Prefix+(i==count?"dial":i==count+1?"fox":i.ToString());
                var state=current?[key] as int[];
                if(state==null || state.Length!=2){
                    pending[key]=new int[2];
                    pending[key+".at"]=0;
                }else if(!(current[key+".at"] is int)){
                    pending[key+".at"]=state[1];
                }
            }
        }
        internal int[] State
        {
            get
            {
                if(!CabaretNetwork.Online)return Solo;
                var props=CabaretNetwork.Room.CustomProperties;
                if(!(props[key] is int[] a) || a.Length!=2 || a[0]<0 || a[0]>count)return idle;
                if(!NativeCabaretClient.Active && (!(props[stamp] is int at) || at!=a[1]))return idle;
                return a;
            }
        }
        internal bool Available => !ReferenceEquals(State,idle);
        internal void Press(int button,Func<int,float,int> select=null,string actorKey=null)
        {
            var old=State;
            int now=EstateCue.Clock;
            float age=PostRules.Age(now,old[1]);
            if(ReferenceEquals(old,idle) || age<.25f)return;
            if(NativeCabaretClient.Active)
            {
                CabaretNetwork.Room.SetCustomProperties(new Props{{key,button}},new Props{{key,old}});
                return;
            }
            int mode=select==null ? old[0]%count+1 : select(old[0],age);
            int[] next={mode,EstateCue.Stamp(now)};
            if(!CabaretNetwork.Online)Solo=next;
            else {
                var changes=new Props{{key,next},{stamp,next[1]}};
                if(actorKey!=null)changes[actorKey]=CabaretNetwork.Actor;
                CabaretNetwork.Room.SetCustomProperties(changes,new Props{{stamp,old[1]}});
            }
        }
    }
}
