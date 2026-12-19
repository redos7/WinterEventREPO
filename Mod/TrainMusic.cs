using UnityEngine;

namespace StarlightCabaret
{
    // The original sixteen bars, performed on sampled music-box notes at export.
    internal sealed class TrainMusic : MonoBehaviour
    {
        AudioSource source;
        void Awake()
        {
            source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;source.loop=true;source.spatialBlend=1;source.volume=.3f;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=4;source.maxDistance=30;source.dopplerLevel=0;
            source.clip=EventFoley.Effect("waltz");
            source.Play();
        }
        void OnDestroy(){if(source && source.clip)Destroy(source.clip);}
    }
}
