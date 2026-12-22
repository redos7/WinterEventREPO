using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The door shares world coordinates with the grove. Keep one small
    // zone around this client's ears only while they occupy the library.
    internal sealed class LibraryAcoustics : IDisposable
    {
        readonly struct Room
        {
            // Levels in millibels, delays and decay in seconds.
            internal readonly float Level, High, Decay, Ratio, Early, Delay, Tail, Density;
            internal Room(float level, float high, float decay, float ratio,
                          float early, float delay, float tail, float density)
            {
                Level = level; High = high; Decay = decay; Ratio = ratio;
                Early = early; Delay = delay; Tail = tail; Density = density;
            }

            internal Room Toward(Room b, float t)
            {
                if (t <= 0) return this;
                if (t >= 1) return b;
                return new Room(Mathf.Lerp(Level,b.Level,t), Mathf.Lerp(High,b.High,t),
                    Mathf.Lerp(Decay,b.Decay,t), Mathf.Lerp(Ratio,b.Ratio,t),
                    Mathf.Lerp(Early,b.Early,t), Mathf.Lerp(Delay,b.Delay,t),
                    Mathf.Lerp(Tail,b.Tail,t), Mathf.Lerp(Density,b.Density,t));
            }
        }

        static readonly Room Study   = new(-1420,-880, .72f,.61f, -810,.009f,-380,94);
        static readonly Room Vault   = new(-1180,-440,2.12f,.84f,-1430,.027f, 140,88);
        static readonly Room Stacks  = new(-1610,-1460,.47f,.49f, -630,.007f,-680,97);
        static readonly Room Abyss   = new(-1280,-940,3.92f,.66f,-1920,.077f, 240,62);
        static readonly Room Clock   = new(-1120,-270,2.36f,.96f, -760,.022f, 110,89);
        static readonly Room Sideways= new(-1380,-740,1.02f,.71f, -990,.013f,-180,94);
        static readonly Room Village = new(-1550,-710,1.52f,.78f,-1680,.038f, -90,76);
        static readonly Vector3 Lip = new(0,-6.48f,6.92f);

        static float Ease(float a, float b, float p) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,p));
        static Room At(Vector3 eye)
        {
            // The central reading circle opens into a much taller dome.
            float centre = new Vector2(eye.x,eye.z-3.8f).magnitude;
            var mix = Study.Toward(Vault, Mathf.Max(Ease(3,1.05f,centre), Ease(2,4,eye.y)));
            mix = mix.Toward(Stacks, Ease(-.4f,-3.8f,eye.y));
            var p = eye - Lip;
            mix = mix.Toward(Abyss, Ease(-.2f,-4,p.y));
            // The two branches are only one staircase turn apart. Use the
            // height and cross-corridor distance to exclude adjacent flights.
            // Keep the same room tone from the jetty to the far end of the
            // wall, even when the listener jumps along the new up axis.
            float side = Mathf.Max(Mathf.Abs(p.y+9.75f), Mathf.Abs(p.z+5.75f));
            float clock = Mathf.Max(Mathf.Abs(p.y+25.5f), Mathf.Abs(p.x-4.5f));
            mix = mix.Toward(Sideways, Ease(5.7f,11.7f,p.x)*Ease(5.7f,3.6f,side));
            mix = mix.Toward(Clock, LibraryGravity.Wheel(p) ? 1 : Ease(5.7f,11.7f,p.z)*Ease(4.8f,2.4f,clock));
            // Books and wood round one there, not the wheel's long pipe.
            if (LibraryGravity.Workshop(p)) return mix.Toward(Study, Ease(6,10,p.x));
            float ring = Ease(5.8f,8.4f,Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)));
            return mix.Toward(Village, Mathf.Max(Ease(-39,-43,p.y), ring*Ease(-33,-38,p.y)));
        }

        readonly Transform frame;
        readonly GameObject room;
        readonly AudioReverbZone zone;
        readonly List<Object> clips = new();
        readonly List<Emitter> emitters = new();
        readonly AudioSource[] chimes = new AudioSource[3];
        readonly AudioClip glass, bronze;
        readonly AudioSource[] notes = new AudioSource[6];
        int nextNote;
        readonly AudioSource air, choir;
        Room current;
        float presence, elapsed;

        internal LibraryAcoustics(Transform doorFrame)
        {
            frame = doorFrame;
            room = new GameObject("Moon library sounds");
            room.SetActive(false);
            room.transform.SetParent(frame,false);
            var field = new GameObject("Library reflections");
            field.transform.SetParent(room.transform,false);
            zone = field.AddComponent<AudioReverbZone>();
            zone.minDistance = 1;
            zone.maxDistance = 2;
            zone.reverbPreset = AudioReverbPreset.User;
            zone.roomLF = -250;
            zone.diffusion = 89;

            air = Atmosphere("tide-air");
            choir = Atmosphere("tide-glass");
            var brass = bronze = Tone("Tide clock",110,4.8f);
            for (int i=0; i<notes.Length; i++)
            {
                var voice = new GameObject("Island note");
                voice.transform.SetParent(room.transform,false);
                notes[i] = voice.AddMapSound(MapBus.Effects);
                notes[i].spatialBlend = 1;
                notes[i].reverbZoneMix = 1;
                notes[i].dopplerLevel = 0;
                notes[i].rolloffMode = AudioRolloffMode.Linear;
                notes[i].minDistance = 3;
                notes[i].maxDistance = 30;
            }
            glass = Tone("Star glass",659.255f,2.4f);
            for (int i=0; i<chimes.Length; i++)
            {
                var gate = new GameObject("Glass chime");
                gate.transform.SetParent(room.transform,false);
                gate.transform.localPosition = Lip + Places.ClockGate(i);
                var voice = gate.AddMapSound();
                voice.spatialBlend = 1;
                voice.reverbZoneMix = 1;
                voice.dopplerLevel = 0;
                voice.minDistance = 2;
                voice.maxDistance = 12;
                voice.pitch = i==0 ? .5f : i==1 ? .75f : 1;
                chimes[i] = voice;
            }
            var tick = EventFoley.Effect("clock",clips);
            var paper = EventFoley.Effect("page",clips);
            Add(tick,new Vector3(2.74f,1.41f,7.1f),.056f,4.7f,1,1);
            Add(glass,new Vector3(0,5.9f,3.8f),.096f,8.2f,16.3f,1);
            Add(paper,new Vector3(-4.6f,-5.25f,4.6f),.075f,6,14.7f,.94f);
            Add(paper,Lip+new Vector3(14.9f,-10.2f,-7.5f),.08f,6.4f,11.2f,.8f);
            Add(glass,Lip+new Vector3(0,-12,0),.084f,9,13.7f,.667f);
            Add(brass,Lip+new Vector3(4.5f,-25.17f,16.47f),.185f,14,12,1);
            Add(brass,Lip+new Vector3(4.5f,-22,40),.128f,18,8,1.5f);
            Add(tick,Lip+new Vector3(2,-25,62),.066f,15,1.5f,.75f);
            Add(tick,Lip+new Vector3(7,-19,81),.06f,15,1.2f,1.25f);
            Add(brass,Lip+new Vector3(4.5f,-22,93),.153f,16,6,.75f);
            Add(glass,Lip+new Vector3(0,-41.7f,-17.85f),.096f,8,10.2f,1.333f);
            Add(brass,Lip+new Vector3(0,-41,11.6f),.127f,10,17.1f,1.5f);
        }

        // A softly struck bell. Two nearly coincident modes beat slowly,
        // while the higher, inharmonic partials die away first.
        AudioClip Tone(string name, float root, float duration)
        {
            const int rate = 24000;
            var samples = Samples(root,duration,rate);
            var clip = AudioClip.Create(name,samples.Length,1,rate,false);
            clips.Add(clip);
            clip.SetData(samples,0);
            return clip;
        }

        static float[] Samples(float root, float duration, int rate)
        {
            var samples = new float[(int)(duration*rate)];
            void Partial(double ratio, double level, double fall)
            {
                double step = Math.PI*2*root*ratio/rate;
                double c = Math.Cos(step), s = Math.Sin(step);
                double damping = Math.Exp(-fall/samples.Length);
                double x = level, y = 0;
                for (int i=0; i<samples.Length; ++i)
                {
                    samples[i] += (float)y;
                    double next = (x*c-y*s)*damping;
                    y = (y*c+x*s)*damping;
                    x = next;
                }
            }
            Partial(1,.29,4.6);
            Partial(1+1.17/root,.17,5.8);
            Partial(2.006,.211,6.7);
            Partial(2.708,.083,10.3);
            Partial(4.136,.12,16);
            Partial(5.462,.061,42);
            for (int i=0; i<samples.Length; ++i)
                samples[i] *= Ease(0,rate*.008f,i)*Ease(samples.Length-1,samples.Length-rate*.23f,i);
            return samples;
        }

        sealed class Emitter
        {
            internal AudioSource Sound;
            internal Vector3 At;
            internal float Interval, Next, RangeSquared;
        }

        void Add(AudioClip clip, Vector3 at, float gain, float reach, float repeat, float pitch)
        {
            var body = new GameObject(clip.name);
            body.transform.SetParent(room.transform,false);
            body.transform.localPosition = at;
            var sound = body.AddMapSound(MapBus.Effects);
            sound.clip = clip;
            sound.spatialBlend = 1;
            sound.reverbZoneMix = 1;
            sound.dopplerLevel = 0;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 1.4f;
            sound.maxDistance = reach;
            sound.volume = gain;
            sound.pitch = pitch;
            sound.priority = 190;
            // Wait until the attack can be heard. At the outer edge of
            // linear attenuation an entire strike could pass in silence.
            emitters.Add(new Emitter { Sound=sound, At=at, Interval=repeat, RangeSquared=.56f*reach*reach });
        }

        AudioSource Atmosphere(string stem)
        {
            var source = room.AddMapSound();
            source.clip = EventFoley.Effect(stem,clips);
            source.loop = true;
            source.volume = 0;
            source.spatialBlend = 0;
            source.reverbZoneMix = 0;
            source.priority = 180;
            return source;
        }

        void Soundscape(Vector3 p, Vector3 world, float dt)
        {
            // Keep the room tone in the listener's frame so it cannot leak
            // out into the snow at the same world coordinates. The two loops
            // have different lengths and drift past one another.
            float depth = Ease(-.6f,-5.4f,p.y);
            if (depth<=0)
            {
                if (air.isPlaying) air.Stop();
                if (choir.isPlaying) choir.Stop();
                air.volume = choir.volume = 0;
                return;
            }
            if (!air.isPlaying) air.Play();
            if (!choir.isPlaying) choir.Play();
            float village = Ease(-33,-39,p.y);
            float inverted = (1-(LibraryGravity.Frame(world)*Vector3.up).y)*.5f;
            float bridge = Ease(4,7,p.z)*Ease(4.5f,2,Mathf.Max(Mathf.Abs(p.x-4.5f),Mathf.Abs(p.y+25.5f)));
            float wheel = LibraryGravity.Wheel(p) ? Ease(16.5f,32,p.z) : 0;
            choir.pitch = Mathf.Lerp(choir.pitch,1+wheel*(inverted*.5f-.125f),1-Mathf.Exp(-2*dt));
            bridge *= 1-wheel;
            float blend = 1-Mathf.Exp(-2.4f*dt);
            air.volume = Mathf.Lerp(air.volume, depth*(.133f-.051f*village-.022f*bridge),blend);
            choir.volume = Mathf.Lerp(choir.volume, depth*(.063f+.044f*village-.032f*bridge),blend);
            air.pitch = Mathf.Lerp(air.pitch,1-.18f*inverted,blend);
            float drift = .18f*Mathf.Sin(.23f*elapsed)+.28f*(1-2*inverted);
            air.panStereo = Mathf.Lerp(air.panStereo,drift,blend);
            choir.panStereo = -air.panStereo;
        }

        /// One note among the islands (StarThreads.cs), at a place in the door's frame.
        internal void Note(Vector3 at, float pitch, float gain, bool bell)
        {
            var voice = notes[nextNote++ % notes.Length];
            if (!voice || !voice.isActiveAndEnabled) return;
            voice.Stop();
            voice.transform.localPosition = at;
            voice.clip = bell ? bronze : glass;
            voice.pitch = bell ? pitch*2 : pitch;
            voice.volume = gain;
            voice.Play();
        }

        AudioClip clock;
        /// One tick of one clock, wherever it hangs.
        internal void Tock(Vector3 at, float pitch, float gain)
        {
            var voice = notes[nextNote++ % notes.Length];
            if (!voice || !voice.isActiveAndEnabled) return;
            voice.Stop();
            voice.transform.localPosition = at;
            voice.clip = clock ??= EventFoley.Effect("clock",clips);
            voice.pitch = pitch;
            voice.volume = gain;
            voice.Play();
        }

        internal void Chime(int index)
        {
            var voice = chimes[index];
            if (voice && voice.isActiveAndEnabled && !voice.isPlaying)
                voice.PlayOneShot(glass,.16f);
        }

        internal void Tick(bool inside, Transform listener)
        {
            if (!room) return;
            if (!inside || !listener)
            {
                if (room.activeSelf)
                {
                    air.volume = choir.volume = 0;
                    room.SetActive(false);
                }
                return;
            }
            var ear = frame.InverseTransformPoint(listener.position);
            var target = At(ear);
            if (!room.activeSelf)
            {
                current = target;
                presence = 0;
            }
            float dt = Time.unscaledDeltaTime;
            presence = Mathf.MoveTowards(presence,1,dt*3);
            current = current.Toward(target,1-Mathf.Exp(-4*dt));
            zone.transform.position = listener.position;
            zone.room = Mathf.RoundToInt(Mathf.Lerp(-5800,current.Level,presence));
            zone.roomHF = Mathf.RoundToInt(current.High);
            zone.decayTime = current.Decay;
            zone.decayHFRatio = current.Ratio;
            zone.reflections = Mathf.RoundToInt(current.Early);
            zone.reflectionsDelay = current.Delay;
            zone.reverb = Mathf.RoundToInt(current.Tail);
            zone.reverbDelay = current.Delay*.55f;
            zone.density = current.Density;
            if (!room.activeSelf) room.SetActive(true);

            elapsed += Time.deltaTime;
            Soundscape(ear-Lip,listener.position,dt);
            foreach (var e in emitters)
            {
                if (elapsed < e.Next || (ear-e.At).sqrMagnitude > e.RangeSquared) continue;
                e.Next = elapsed + e.Interval;
                if (!e.Sound.isPlaying) e.Sound.Play();
            }
        }

        public void Dispose()
        {
            if (room)
            {
                room.SetActive(false);
                Object.Destroy(room);
            }
            foreach (var clip in clips) if (clip) Object.Destroy(clip);
            clips.Clear();
        }
    }
}
