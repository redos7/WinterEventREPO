using System;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed class CandlelightEncore
    {
        static readonly string[] Keys={"StarlightCabaret.encore.front","StarlightCabaret.encore.middle","StarlightCabaret.encore.back","StarlightCabaret.encore.show"};
        readonly int[] solo=new int[4], touched=new int[3];
        readonly VenueModel hall;
        readonly float[] baseLight;
        int nextAttempt;
        static bool Online=>PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode;
        static int Now=>Online?PhotonNetwork.ServerTimestamp:Environment.TickCount;
        public CandlelightEncore(VenueModel hall)
        {
            this.hall=hall;baseLight=hall.TableLights.Select(l=>l.intensity).ToArray();
        }
        public static void Defaults(Props defaults,Props current)
        {
            foreach(string key in Keys)if(!current.ContainsKey(key))defaults[key]=0;
        }
        int Read(int i)=>Online?(PhotonNetwork.CurrentRoom.CustomProperties[Keys[i]] as int? ?? 0):solo[i];
        void Write(int i,int value,int old)
        {
            if(value==0)value=1;
            if(Online)PhotonNetwork.CurrentRoom.SetCustomProperties(new Props{{Keys[i],value}},new Props{{Keys[i],old}});
            else if(solo[i]==old)solo[i]=value;
        }
        static bool Fresh(int now,int stamp,int show)
        {
            return stamp!=0 && (show==0 || unchecked(stamp-show)>0) && PostRules.Age(now,stamp)<25;
        }
        public void Tick()
        {
            int now=Now,show=Read(3),ready=0;
            for(int i=0;i<3;i++){touched[i]=Read(i);if(Fresh(now,touched[i],show))ready++;}
            if(ready==3 && (nextAttempt==0 || unchecked(now-nextAttempt)>=0))
            {
                // Any visiting peer may start the wave. CAS selects one clock for the whole room.
                Write(3,now,show);nextAttempt=unchecked(now+600);
            }
            float age=PostRules.Age(now,show);
            for(int i=0;i<hall.Tables.Count;i++)
            {
                int row=i/4;
                float t=age-((2-row)*.83f+(i%4)*.14f);
                float wave=t>=0 && t<6.5f?Mathf.Sin(t*Mathf.PI/6.5f):0;
                var star=hall.AudienceStars[i];
                bool armed=Fresh(now,touched[row],show);
                star.enabled=armed || wave>.025f;
                if(star.enabled)
                {
                    star.transform.localPosition=hall.Tables[i].localPosition+Vector3.up*(1.38f+wave*.85f);
                    star.transform.localScale=Vector3.one*(armed?.55f:wave*1.4f);
                    star.transform.localRotation=Quaternion.Euler(0,(now%90000)*.052f+i*13,0);
                }
                hall.TableLights[i].intensity=baseLight[i]*(1+(armed?.37f:0)+wave*2.3f)*VenuePracticalLights.Candle(Time.time,i);
            }
        }
        public bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint)
        {
            hint="";
            int closest=-1;float best=1.55f;
            for(int i=0;i<hall.Tables.Count;i++)
            {
                float d=Vector3.Distance(pos,hall.Tables[i].localPosition+Vector3.up*.75f);
                if(d<best){best=d;closest=i;}
            }
            if(closest<0)return false;
            int now=Now,show=Read(3),row=closest/4;
            if(PostRules.Age(now,show)<9){hint="Candlelight encore";return true;}
            int lit=0;foreach(int stamp in touched)if(Fresh(now,stamp,show))lit++;
            hint=Fresh(now,touched[row],show)?"This row is ready   •   "+lit+"/3 rows":key+"   Raise this row’s lanterns   •   "+lit+"/3 rows";
            if(pressed)Write(row,now,touched[row]);
            return true;
        }
    }
}
