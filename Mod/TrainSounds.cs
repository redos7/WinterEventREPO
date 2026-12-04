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
            puff=Synthesize(false);departure=Synthesize(true);
            previousPosition=transform.position;
        }
        AudioSource Source(float volume)
        {
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;source.spatialBlend=1;source.volume=volume;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1.8f;source.maxDistance=22;
            return source;
        }
        static AudioClip Synthesize(bool whistle)
        {
            const int hz=22050;
            var samples=new float[whistle?20620:3080];
            var random=new System.Random(1947);float noise=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/hz,progress=(float)i/samples.Length;
                noise=.69f*noise+.31f*((float)random.NextDouble()*2-1);
                if(whistle)
                {
                    float phase=2*Mathf.PI*(t+.0045f*Mathf.Sin(2*Mathf.PI*t*.9f));
                    float chord=.34f*Mathf.Sin(396*phase)+.19f*Mathf.Sin(498*phase)+.10f*Mathf.Sin(597*phase);
                    float envelope=Mathf.Min(1,t*9)*Mathf.Clamp01((1-progress)*5);
                    samples[i]=(chord+.085f*noise)*envelope;
                }
                else samples[i]=noise*Mathf.Min(1,t*230)*Mathf.Exp(-t*24);
            }
            var clip=AudioClip.Create(whistle?"Noël departure whistle":"Cylinder exhaust",samples.Length,1,hz,false);
            clip.SetData(samples,0);return clip;
        }
        void Update()
        {
            if(secondRing>0&&Time.time>=secondRing){secondRing=-1;if(bell&&Bell)bell.PlayOneShot(Bell);}
            float travel=Vector3.Distance(transform.position,previousPosition);previousPosition=transform.position;
            float dt=Time.deltaTime;if(dt<=0 || travel>1f)return;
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
            if(armed){whistle.PlayOneShot(Whistle?Whistle:departure);armed=false;}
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
            if(departure)Destroy(departure);
        }
    }
}
