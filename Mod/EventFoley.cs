using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed class EventFoley : IDisposable
    {
        readonly Dictionary<Materials.Type,MaterialPreset> presets=new Dictionary<Materials.Type,MaterialPreset>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        AudioSource chimes, music, questMusic, questEffects;
        public EventFoley(VenueModel hall) { }
        /// (2.34.40) Its clips and the ground's sounds, a part a step while the hall is built behind the loading screen.
        internal System.Collections.IEnumerator Fill(VenueModel hall)
        {
            var assembly=typeof(EventFoley).Assembly;
            var clipWatch=System.Diagnostics.Stopwatch.StartNew();
            foreach(var name in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("CabaretAudio.")))
            {
                var key=Path.GetFileNameWithoutExtension(name.Substring("CabaretAudio.".Length));
                // The shop loads and owns its spatial clips (including archived fallback clips).
                if(key.StartsWith("stall-cat-",StringComparison.Ordinal) || key.StartsWith("foley-",StringComparison.Ordinal))continue;
                if(key.StartsWith("fx_festive_",StringComparison.Ordinal)||key.StartsWith("shop-",StringComparison.Ordinal)||key.StartsWith("fire_",StringComparison.Ordinal))continue; // fire_: FireKit (2.25)
                using var source=assembly.GetManifestResourceStream(name);
                using var reader=new BinaryReader(source,Encoding.UTF8);
                var clip=ReadPcm(reader,key);
                owned.Add(clip);clips.Add(key,clip);
                yield return null;
            }
            LoadTrace.Note("foley clips "+clips.Count+" in "+clipWatch.ElapsedMilliseconds+" ms");
            HallStaging.Run(CabaretGround.Install(hall),"ground sounds",HallStaging.Rethrow);
            yield return null;
            chimes=hall.Root.AddMapSound();
            chimes.playOnAwake=false;chimes.spatialBlend=0;
            var visuals=hall.Root.GetComponent<TrainVisuals>();
            if(visuals && clips.TryGetValue("crossing",out var crossing))visuals.CrossingBell=crossing;
            var train=hall.Root.GetComponentInChildren<TrainSounds>(true);
            if(train && clips.TryGetValue("whistle",out var whistle))train.Whistle=whistle;
            if(train && clips.TryGetValue("rolling",out var rolling))train.Rolling=rolling;
            if(train && clips.TryGetValue("crossing",out var stationBell))train.Bell=stationBell;
            if(clips.TryGetValue("bells",out var bells))
            {
                music=hall.Root.AddMapSound(MapBus.Music);
                music.playOnAwake=false;music.clip=bells;music.loop=true;music.volume=.095f;music.Play();   // heard, not listened to: about -45 dB on the game's music slider
            }
            questMusic=hall.Root.AddMapSound(MapBus.Music);
            questMusic.loop=true;
            questMusic.volume=0;
            questEffects=hall.Root.AddMapSound();
            questEffects.playOnAwake=false;
            if(clips.TryGetValue("fire",out var fire))
            {
                foreach(var name in new[]{"Hearth fire","Courtyard fire"})
                {
                    var emitter=hall.Root.transform.Find(name).gameObject.AddMapSound();
                    emitter.playOnAwake=false;emitter.loop=true;emitter.spatialBlend=1;emitter.minDistance=1.5f;
                    emitter.maxDistance=14;emitter.rolloffMode=AudioRolloffMode.Linear;emitter.volume=.46f;
                    emitter.clip=fire;emitter.time=name=="Hearth fire"?0:fire.length*.43f;emitter.Play();
                }
            }
        }
        // The voyage has its own score. In the belfry even the gaps between notes
        // are part of the puzzle. The remaining rooms share four original loops.
        static string QuestScore(string room) => room switch
        {
            "wardrobe" or "memory" or "order" or "sort" => "quest_cabinet",
            "sequence" or "reach" or "pipes" or "boiler" or "scales" or "safe" or "mailrush" => "quest_clockwork",
            "loom" or "mirrors" or "cellar" or "relay" or "floor" or "gather" => "quest_aurora",
            "snowman" or "curling" or "toss" or "deliver" => "quest_skates",
            _ => null
        };

        float nextCue,duckUntil;
        string scoredRoom;
        internal void QuestMix(bool playing, bool listening, string room=null, float elapsed=0)
        {
            float dt=Time.unscaledDeltaTime;
            if(music)
                music.volume=Mathf.MoveTowards(music.volume,playing ? 0 : .095f,dt*(listening?.32f:.11f));
            if(!questMusic)return;
            AudioClip score=null;
            if(playing && !listening && QuestScore(room) is string key)
                clips.TryGetValue(key,out score);

            // Seek only on entry. A late join uses the team's unpenalised run clock,
            // then the audio thread can loop the PCM without frame or network jitter.
            if(score && !questMusic.isPlaying && questMusic.isActiveAndEnabled)
            {
                scoredRoom=room;
                questMusic.volume=0;
                questMusic.clip=score;
                questMusic.time=elapsed%score.length;
                questMusic.Play();
            }
            float gain=score && room==scoredRoom ? .125f : 0;
            if(room=="safe" || Time.unscaledTime<duckUntil)gain*=.55f;
            questMusic.volume=Mathf.MoveTowards(questMusic.volume,gain,dt*(listening?.6f:gain<questMusic.volume?.32f:.16f));
            if(questMusic.volume<=0 && questMusic.isPlaying)questMusic.Stop();
        }
        internal void QuestExit()
        {
            if(music)music.volume=.095f;
            if(questMusic){questMusic.Stop();questMusic.volume=0;}
            if(questEffects)questEffects.Stop();
            scoredRoom=null;
            nextCue=duckUntil=0;
        }
        internal bool QuestCue(bool good)
        {
            if(!questEffects || !questEffects.isActiveAndEnabled ||
               !clips.TryGetValue(good ? "quest_step" : "quest_slip",out var clip))return false;
            // Bursts of duplicate button presses shouldn't stack identical attacks.
            float now=Time.unscaledTime;
            if(now<nextCue)return true;
            nextCue=now+.15f;
            duckUntil=now+.58f;
            questEffects.PlayOneShot(clip,good ? 1f : .66f);
            return true;
        }
        internal AudioClip Firework(string cue) => clips.TryGetValue("fireworks_"+cue, out var clip) ? clip : null;
        internal AudioClip WinterCue(string name) => clips.TryGetValue(name, out var clip) ? clip : null;
        internal void PlayNote(int index,float volume)
        {
            if(clips.TryGetValue("note-"+index,out var note))chimes.PlayOneShot(note,Mathf.Clamp01(volume*1.4f));
        }
        // A train or quest can initialise before the venue bank. Load its
        // recordings on demand and give the calling owner their lifetime.
        internal static AudioClip Effect(string name,List<UnityEngine.Object> owner=null)
        {
            string key="foley-"+name;
            using var stream=typeof(EventFoley).Assembly.GetManifestResourceStream("CabaretAudio."+key+".wav")
                ?? throw new InvalidDataException("Missing recording "+key);
            using var reader=new BinaryReader(stream,Encoding.UTF8);
            var clip=ReadPcm(reader,key);
            owner?.Add(clip);
            return clip;
        }
        internal static AudioClip ReadPcm(BinaryReader r,string label)
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            bool early=TakePcm(label,r.BaseStream.Length,out var pcm);
            if(!early)pcm=ParsePcm(r,label);
            var clip=AudioClip.Create(label,pcm.samples.Length,1,pcm.rate,false);
            clip.SetData(pcm.samples,0);
            if(LoadTrace.Running&&watch.ElapsedMilliseconds>=20)LoadTrace.Note("pcm "+label+(early?" (ready)":"")+" "+watch.ElapsedMilliseconds+" ms");
            return clip;
        }
        /// The samples of a 16-bit mono WAV, gain applied: no Unity call, so it may run on a worker thread.
        static (int rate,float[] samples) ParsePcm(BinaryReader r,string label)
        {
            string Four()=>Encoding.ASCII.GetString(r.ReadBytes(4));
            if(Four()!="RIFF")throw new InvalidDataException(label);
            r.ReadUInt32();if(Four()!="WAVE")throw new InvalidDataException(label);
            int rate=0;
            while(r.BaseStream.Position+8<=r.BaseStream.Length)
            {
                string id=Four();int size=r.ReadInt32();long next=r.BaseStream.Position+size+(size&1);
                if(size<0 || next>r.BaseStream.Length)throw new InvalidDataException(label);
                if(id=="fmt ")
                {
                    if(size<16 || r.ReadUInt16()!=1 || r.ReadUInt16()!=1)throw new InvalidDataException(label);
                    rate=r.ReadInt32();r.ReadUInt32();r.ReadUInt16();
                    if(r.ReadUInt16()!=16 || rate<8000 || rate>96000)throw new InvalidDataException(label);
                }
                else if(id=="data" && rate>0)
                {
                    var samples=new float[size/2];
                    if(samples.Length==0 || size%2!=0)throw new InvalidDataException(label);
                    float gain=EffectLevels.ClipGain(label);
                    for(int i=0;i<samples.Length;i++)samples[i]=r.ReadInt16()*(gain/32768f);
                    if(gain>1)EffectLevels.Limit(samples,rate);
                    return (rate,samples);
                }
                r.BaseStream.Position=next;
            }
            throw new InvalidDataException(label);
        }
        // (2.34.19) The recordings are decoded ahead on a worker thread from the join's click on (by name and length:
        // a clip read under the same name from a stream of the same length takes the decoded samples).
        static readonly Dictionary<string,(long length,System.Threading.Tasks.Task<(int,float[])> task)> pcmAhead=new Dictionary<string,(long,System.Threading.Tasks.Task<(int,float[])>)>();
        internal static void PrefetchAudio()
        {
            var assembly=typeof(EventFoley).Assembly;
            var names=assembly.GetManifestResourceNames().Where(n=>n.StartsWith("CabaretAudio.",StringComparison.Ordinal)&&n.EndsWith(".wav",StringComparison.Ordinal)).ToArray();
            var queue=new List<(string label,System.Threading.Tasks.TaskCompletionSource<(int,float[])> done,string resource)>();
            lock(pcmAhead)foreach(var name in names)
            {
                var label=name.Substring("CabaretAudio.".Length,name.Length-"CabaretAudio.".Length-4);
                if(pcmAhead.ContainsKey(label))continue;
                long length;using(var s=assembly.GetManifestResourceStream(name))length=s.Length;
                var done=new System.Threading.Tasks.TaskCompletionSource<(int,float[])>();
                pcmAhead[label]=(length,done.Task);queue.Add((label,done,name));
            }
            if(queue.Count==0)return;
            System.Threading.Tasks.Task.Run(()=>
            {
                foreach(var (label,done,resource) in queue)
                {
                    lock(pcmAhead)if(!pcmAhead.ContainsKey(label)){done.TrySetCanceled();continue;}
                    try{using var s=assembly.GetManifestResourceStream(resource);using var r=new BinaryReader(s,Encoding.UTF8);done.TrySetResult(ParsePcm(r,label));}
                    catch(Exception ex){done.TrySetException(ex);}
                }
            });
        }
        static bool TakePcm(string label,long length,out (int rate,float[] samples) pcm)
        {
            pcm=default;System.Threading.Tasks.Task<(int,float[])> task;
            lock(pcmAhead)
            {
                if(!pcmAhead.TryGetValue(label,out var entry)||entry.length!=length)return false;
                pcmAhead.Remove(label);task=entry.task;
            }
            // Not decoded yet: decoding here is no slower than waiting.
            if(!task.IsCompleted||task.Status!=System.Threading.Tasks.TaskStatus.RanToCompletion)return false;
            pcm=task.Result;return true;
        }
        internal static void ForgetAudio(){lock(pcmAhead)pcmAhead.Clear();}
        public MaterialPreset Footstep(Materials.Type kind)
        {
            if(presets.TryGetValue(kind,out var cached))return cached;
            if(!Materials.Instance || Materials.Instance.MaterialList==null)return null;
            var stock=Materials.Instance.MaterialList.FirstOrDefault(p=>p && p.Type==kind);
            if(!stock)return null;
            string prefix=kind.ToString().ToLowerInvariant()+"-";
            var takes=clips.Where(p=>p.Key.StartsWith(prefix,StringComparison.Ordinal)).Select(p=>p.Value).ToArray();
            var preset=stock;
            if(takes.Length>0)
            {
                preset=UnityEngine.Object.Instantiate(stock);owned.Add(preset);
                preset.FootstepLight.Sounds=takes;preset.FootstepMedium.Sounds=takes;preset.FootstepHeavy.Sounds=takes;
                preset.RareFootstepLightMax=preset.RareFootstepMediumMax=preset.RareFootstepHeavyMax=0;
                // (2.25 steps-d: the snow takes, recorded on the stand, rose only 2-6 dB over the estate's wind and music:
                // +6 dB (steps-e re-record: +4 left the own walk only ~7 dB over the music near the station), so the own steps are heard)
                if(kind==Materials.Type.Snow)foreach(var sound in new[]{preset.FootstepLight,preset.FootstepMedium,preset.FootstepHeavy})if(sound!=null)sound.Volume*=2f;
            }
            presets.Add(kind,preset);return preset;
        }
        // (2.25 steps-c) Snow underfoot as it is there: loose snow on a drift or a bank crunches lower and fuller, a
        // trodden path squeaks higher and drier, the level fields keep the plain takes (SnowPrints.FeelAt).
        readonly Dictionary<(Materials.Type,int),MaterialPreset> felt=new Dictionary<(Materials.Type,int),MaterialPreset>();
        public MaterialPreset Footstep(Materials.Type kind,int feel)
        {
            var plain=Footstep(kind);
            if(feel==0||!plain)return plain;
            if(felt.TryGetValue((kind,feel),out var cached))return cached;
            var preset=UnityEngine.Object.Instantiate(plain);owned.Add(preset);
            float pitch=feel==1?.75f:1.45f,volume=feel==1?1.25f:.9f;
            foreach(var sound in new[]{preset.FootstepLight,preset.FootstepMedium,preset.FootstepHeavy})
                if(sound!=null){sound.Pitch*=pitch;sound.Volume*=volume;}
            felt.Add((kind,feel),preset);return preset;
        }
        public void Dispose(){foreach(var o in owned)if(o)UnityEngine.Object.Destroy(o);owned.Clear();}
    }
}
