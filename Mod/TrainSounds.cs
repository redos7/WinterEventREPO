using UnityEngine;

namespace StarlightCabaret
{
    // The cadence comes from measured wheel travel on both the physical host and remote replicas.
    internal sealed class TrainSounds : MonoBehaviour
    {
        AudioSource exhaust,whistle,bell;
        AudioClip puff,departure;
        internal AudioClip Whistle,Rolling,Bell;
        float secondRing=-1;
        /// The station bell before the train sets off by itself: rung twice, heard about the platform.
        internal void RingDeparture()
        {
            GetComponentInParent<TrainVisuals>()?.RingEngineBell();
            if(!Bell)return;
            if(!bell){bell=Source(.62f);bell.maxDistance=45;bell.minDistance=4;}
            bell.PlayOneShot(Bell);secondRing=Time.time+Mathf.Min(Bell.length,2.2f)+.15f;
        }
        float runningVolume;
        Vector3 previousPosition;
        float wheelTravel,quietTime;
        bool armed=true;

        void Awake()
        {
            exhaust=Source(.37f);whistle=Source(.46f);
            puff=EventFoley.Effect("puff");departure=EventFoley.Effect("whistle");
            previousPosition=transform.position;
            joints=Source(.30f);squeal=Source(0);clack=EventFoley.Effect("joint");screech=EventFoley.Effect("brake");
        }
        // 2.25: the rails. A joint every 12.5 m of line: each bogie's two axles strike it, at the engine and again at
        // the coach behind it, so the beat follows the speed. Braking hard the shoes squeal; the cord blows the whistle.
        AudioSource joints,squeal;AudioClip clack,screech;Transform coach;
        float jointTravel,decel,lastSpeed;readonly System.Collections.Generic.List<(float at,float pitch,bool rear)> clacks=new System.Collections.Generic.List<(float,float,bool)>();
        internal void Blow(){whistle.PlayOneShot(Whistle?Whistle:departure);var v=GetComponentInParent<TrainVisuals>();if(v)v.WhistleSteam();}
        void Rails(float travel,float dt)
        {
            if(!coach&&transform.parent)coach=transform.parent.Find("Guided passenger carriage");
            float speed=travel/dt;
            // Brakes: how fast it slows, smoothed; heard while it still rolls.
            decel=Mathf.Lerp(decel,(lastSpeed-speed)/dt,1-Mathf.Exp(-4*dt));lastSpeed=speed;
            float want=speed>.25f&&decel>.7f?Mathf.Clamp01((decel-.7f)*.9f)*.32f:0;
            squeal.volume=Mathf.MoveTowards(squeal.volume,want,dt*.8f);
            if(squeal.volume>.01f&&!squeal.isPlaying){squeal.clip=screech;squeal.loop=true;squeal.Play();}
            if(squeal.volume<=.01f&&squeal.isPlaying)squeal.Stop();
            if(squeal.isPlaying)squeal.pitch=.85f+.25f*Mathf.Clamp01(speed/3f);
            if(speed>.3f)
            {
                jointTravel+=travel;
                if(jointTravel>12.5f)
                {
                    jointTravel%=12.5f;float pitch=.9f+.15f*Mathf.Clamp01(speed/TrainMotion.Cruise);
                    // Each axle of a bogie, then the coach's (5.3 m behind the engine's point) a moment later.
                    foreach(float behind in new[]{0f,1.1f,3.3f,4.4f,5.6f,6.6f})clacks.Add((Time.time+behind/speed,pitch*(behind>5?.92f:1),behind>5));
                }
            }
            for(int i=clacks.Count-1;i>=0;i--)if(Time.time>=clacks[i].at)
            {
                var c=clacks[i];clacks.RemoveAt(i);
                if(c.rear&&coach){MapAudio.PlayAt(clack,coach.position+Vector3.down*.6f,.30f);}
                else{joints.pitch=c.pitch;joints.PlayOneShot(clack,.9f);}
            }
        }
        AudioSource Source(float volume)
        {
            var source=gameObject.AddMapSound();
            source.playOnAwake=false;source.spatialBlend=1;source.volume=volume;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1.8f;source.maxDistance=22;
            return source;
        }

        void Update()
        {
            if(secondRing>0&&Time.time>=secondRing){secondRing=-1;if(bell&&Bell)bell.PlayOneShot(Bell);}
            float travel=Vector3.Distance(transform.position,previousPosition);previousPosition=transform.position;
            float dt=Time.deltaTime;if(dt<=0 || travel>1f)return;
            Rails(travel,dt);
            if(Rolling)
            {
                var speed=Mathf.Clamp01(travel/dt/TrainMotion.Cruise);
                runningVolume=Mathf.MoveTowards(runningVolume,speed,dt*2.4f);
                exhaust.volume=.48f*Mathf.Sqrt(runningVolume);exhaust.pitch=.62f+.48f*runningVolume;
                if(runningVolume>.01f && !exhaust.isPlaying){exhaust.clip=Rolling;exhaust.loop=true;exhaust.Play();}
                if(runningVolume<=.01f && exhaust.isPlaying)exhaust.Stop();
            }
            if(travel/dt<.09f)
            {
                quietTime+=dt;
                if(quietTime>.65f)armed=true;
                return;
            }
            quietTime=0;
            if(armed){Blow();armed=false;}
            if(Rolling)return;
            wheelTravel+=travel;
            if(wheelTravel>.60f)
            {
                wheelTravel%=.60f;
                exhaust.pitch=.86f+.18f*Mathf.Clamp01(travel/dt/TrainMotion.Cruise);
                exhaust.PlayOneShot(puff);
            }
        }
        void OnDestroy()
        {
            if(puff)Destroy(puff);
            if(clack)Destroy(clack);if(screech)Destroy(screech);
            if(departure)Destroy(departure);
        }
    }
}
