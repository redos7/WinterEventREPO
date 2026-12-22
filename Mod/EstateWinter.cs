using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Venue-local metres. The indoor and outdoor scores run independently.
        static readonly Vector3 Glade=V(-9,0,26), Grotto=V(-36.1f,-.31f,-59.85f);
        static readonly Vector3 Snowfield=V(38,-.31f,-24), FoyerCentre=V(3.12f,2.68f,-10.66f);
        Transform flock, organ, twister, courier, canopy;
        AudioSource winterVoice, musicBox;
        uint? sounding, playingBox;

        System.Collections.IEnumerator MakeWinterScenes()
        {
            MakeEnamel(); yield return null;
            flock=Child(transform,"Bullfinches",Glade);
            organ=Child(transform,"Singing ice",Grotto);
            twister=Child(transform,"Snow devil",Snowfield);
            canopy=Child(transform,"Foyer frost",FoyerCentre);
            courier=Child(transform,"Star post",O);
            MakeBirds(); yield return null;
            MakeIce(); yield return null;
            MakeMobile(); yield return null;
            MakeCourier(); yield return null;
            foreach(var item in new[]{flock,organ,twister,canopy,courier})Show(item,false);
            winterVoice=WinterSource("Winter passing",O,.21f);
            musicBox=WinterSource("Foyer music box",FoyerCentre,.13f);
        }

        AudioSource WinterSource(string name,Vector3 at,float volume)
        {
            var voice=Child(transform,name,at).gameObject.AddMapSound();
            voice.playOnAwake=false;
            voice.spatialBlend=1;
            voice.dopplerLevel=0;
            voice.minDistance=2;
            voice.rolloffMode=AudioRolloffMode.Linear;
            voice.volume=volume;
            return voice;
        }

        static void StopCue(AudioSource voice,ref uint? slot)
        {
            if(voice && voice.isPlaying)voice.Stop();
            slot=null;
        }
        void StopWinterSounds()
        {
            StopCue(winterVoice,ref sounding);
            StopCue(musicBox,ref playingBox);
        }
        // Seek on arrival or re-entry. Don't restart a finished clip in its slot.
        static void Cue(AudioSource voice,ref uint? slot,WinterNight e,string name,Vector3 at,float range)
        {
            voice.transform.localPosition=at;
            if(slot==e.Slot)return;
            StopCue(voice,ref slot);
            var plugin=CabaretPlugin.Active;
            var clip=plugin ? plugin.Foley?.WinterCue(name) : null;
            if(!clip || e.Age>=clip.length)return;
            voice.maxDistance=range;
            voice.clip=clip;
            voice.time=e.Age;
            voice.Play();
            slot=e.Slot;
        }

        void WinterScenes(WinterNight e)
        {
            int visit=e.Age>=0 && e.Age<14 ? (int)(e.Slot%4) : -1;
            Show(flock,visit==0); Show(twister,visit==1 && e.Age>0 && e.Age<12.8f); Show(organ,visit==2); Show(courier,visit==3);
            switch(visit)
            {
                case 0:
                    Bullfinches(e);
                    Cue(winterVoice,ref sounding,e,"winter-flock",Glade+birds[0].localPosition,17);
                    break;
                case 1:
                    SnowDevil(e);
                    Cue(winterVoice,ref sounding,e,"winter-wind",twister.localPosition+Y,17);
                    break;
                case 2:
                    SingingIce(e);
                    Cue(winterVoice,ref sounding,e,"winter-ice",Grotto+Y,18);
                    break;
                case 3:
                    StarPost(e);
                    Cue(winterVoice,ref sounding,e,"winter-sleigh",courier.localPosition,24);
                    break;
                default: StopCue(winterVoice,ref sounding); break;
            }
        }
    }
}
