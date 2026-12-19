using System;
using System.Collections.Generic;
using System.Diagnostics;
using Newtonsoft.Json.Linq;
using Photon.Voice;
using UnityEngine;
using Debug=UnityEngine.Debug;
namespace StarlightCabaret
{
    /// (2.31) The singer's microphone while they sing. The voice goes out through the player's own recorder as for the DJ
    /// (NativeCabaretVoice: the source is this one, a factory, for the song): Unity's microphone read here (DjMic) in
    /// blocks of 20 ms at 48 kHz mono, with no voice gate (quiet notes and tails are not cut) and a music bitrate. The same
    /// blocks feed the pitch detector (Yin, KaraokeCore.cs) and, for a song with notes, the scorer, whose finished lines go to
    /// the world (karaoke op "pitch"); the world caps each line and keeps the sum. Only the singer's client does any of this.
    ///
    /// Honest limits: a modified client can report any points up to each line's most (the world cannot hear the voice);
    /// the audience's vote is the check on that, and the host sees both numbers.
    internal static class KaraokeMic
    {
        internal const int Rate=48000,Block=960;
        /// How long after the singer sings the capture arrives here (Unity's microphone plus our 30 ms start), and half
        /// the detector's window: the tone heard now was sung about this long ago.
        internal const double Lag=.07;
        static readonly DjMic mic=new DjMic();static float micTried=-10;static string device;
        static Action<float[]> sink;static ObjectFactory<float[],int> buffers;static object owner;
        static readonly Stopwatch clock=Stopwatch.StartNew();static double produced;static bool running;
        static readonly float[] block=new float[Block];
        static readonly Yin yin=new Yin(Rate);static KScorer scorer;static int scorerRun,scorerSong;static KSong scorerNotes;
        static readonly Queue<(int line,int points)> outbox=new Queue<(int,int)>();static float nextSend;
        /// For the HUD: the tone last heard (MIDI, folded onto the note), at which beat, whether it hit, the score.
        internal static double Folded=double.NaN,HeardBeat;internal static float HeardAt=-10;internal static bool Hit;internal static int Score;internal static string Rating="";
        /// (2.41) For the show: the note sung now, how much of each note sung so far was hit (0..1), the streak of notes hit
        /// (at least half of each), a serial that moves when a line is rated (and its share of its most).
        internal static KNote Note;internal static readonly Dictionary<KNote,float> NoteHit=new Dictionary<KNote,float>();internal static int Combo,BestCombo,ComboSerial,RatingSerial;internal static float RatingPart;
        static KNote noteOn;static int noteBlocks,noteHits;
        /// Every analysed block (its beat, the tone folded onto the note or NaN, hit, golden), newest at Heard[(HeardCount-1)%Ring]:
        /// the HUD draws them all, so the trail is as dense at 5 fps as at 60.
        internal struct Sample{internal double Beat,Tone;internal bool Hit,Gold;}
        internal const int HeardRing=128;internal static readonly Sample[] Heard=new Sample[HeardRing];internal static int HeardCount;
        static void NoteDone(){if(noteOn!=null&&noteOn.Scored&&noteBlocks>0){float f=noteHits/(float)noteBlocks;NoteHit[noteOn]=f;if(f>=.5f){Combo++;if(Combo>BestCombo)BestCombo=Combo;}else Combo=0;ComboSerial++;}noteOn=null;noteBlocks=noteHits=0;}
        /// The moment of the video the block being made belongs to (NaN when the song's video is not on).
        internal static double BlockTime=double.NaN;
        /// Cost: the detector's time per block (ms), the blocks analysed, the most.
        internal static double DetectMs,DetectMaxMs;internal static int Detects;internal static int Sent,Underruns;

        internal static void Attach(object o,Action<float[]> callback,ObjectFactory<float[],int> factory){owner=o;sink=callback;buffers=factory;}
        internal static void Detach(object o){if(owner==o){sink=null;buffers=null;owner=null;}}
        internal static void MicDevice(string name){if((!mic.Recording||device!=name)&&Time.unscaledTime-micTried>1){micTried=Time.unscaledTime;device=name;mic.Start(name);}}
        internal static void Stop(){mic.Stop();running=false;}
        /// One block of the singer's microphone (mono, 48 kHz); false when there is none. The probe stands a sung signal in here.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool Input(float[] into)=>mic.Take(into);

        /// Every frame while I sing (NativeCabaretVoice.Update): the blocks that are due, out to the recorder and into the detector.
        internal static void Pump()
        {
            if(!Karaoke.SingingMe){if(running)End();return;}
            if(!running){running=true;produced=clock.ElapsedTicks*(double)Rate/Stopwatch.Frequency-Block;yin.Clear();Debug.Log("[Starlight Cabaret] Karaoke: singing, microphone to the hall (no gate)");}
            mic.Poll();
            double due=clock.ElapsedTicks*(double)Rate/Stopwatch.Frequency;
            if(due-produced>Rate/2)produced=due-Block;
            Scorer();
            // A slow frame makes several blocks at once: each is its own 20 ms of the song, the oldest first (the
            // microphone's queue gives the oldest samples first), so each is scored at its own moment of the video.
            int count=(int)((due-produced)/Block),index=0;double now=Karaoke.VideoTime;
            while(due-produced>=Block)
            {
                produced+=Block;
                BlockTime=double.IsNaN(now)?double.NaN:now-(count-1-index)*(Block/(double)Rate);index++;
                if(!Input(block)){Array.Clear(block,0,Block);Underruns++;}
                if(sink!=null)
                {
                    try{var buf=buffers!=null?buffers.New(Block):new float[Block];if(buf.Length!=Block)buf=new float[Block];Array.Copy(block,buf,Block);sink(buf);Sent++;}
                    catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Karaoke: the voice refused a block: "+e.GetType().Name);sink=null;}
                }
                Analyse();
            }
            Flush();
        }
        static void Scorer()
        {
            var notes=Karaoke.Notes;int run=Karaoke.RunN,song=(int?)Karaoke.Run?["song"]??0;
            if(notes==null){scorer=null;scorerNotes=null;return;}
            if(scorer==null||run!=scorerRun||song!=scorerSong||!ReferenceEquals(notes,scorerNotes)){scorer=new KScorer(notes);scorerRun=run;scorerSong=song;scorerNotes=notes;Score=0;Rating="";outbox.Clear();NoteHit.Clear();Combo=BestCombo=0;noteOn=null;noteBlocks=noteHits=0;Note=null;}
        }
        static void Analyse()
        {
            yin.Push(block,0,Block);
            var t0=Stopwatch.GetTimestamp();double hz=yin.Detect();double ms=(Stopwatch.GetTimestamp()-t0)*1000.0/Stopwatch.Frequency;
            DetectMs+=ms;Detects++;if(ms>DetectMaxMs)DetectMaxMs=ms;
            double midi=hz>0?KPitch.Midi(hz):double.NaN;
            if(scorer==null)return;
            double t=BlockTime;if(double.IsNaN(t))return;
            double at=t-Lag;
            foreach(var (line,points) in scorer.Frame(at,Block/(double)Rate,midi))Done(line,points);
            HeardAt=Time.unscaledTime;HeardBeat=scorerNotes.BeatAt(at);Hit=scorer.Hit;Folded=scorer.Note!=null?scorer.Folded:double.NaN;Score=scorer.Score;
            if(scorer.Note!=noteOn){NoteDone();noteOn=scorer.Note;}
            Note=scorer.Note;if(noteOn!=null&&noteOn.Scored){noteBlocks++;if(scorer.Hit)noteHits++;}
            Heard[HeardCount%HeardRing]=new Sample{Beat=HeardBeat,Tone=double.IsNaN(Folded)?double.NaN:Folded-60,Hit=Hit,Gold=Note!=null&&Note.Golden};HeardCount++;
        }
        static void Done(int line,int points)
        {
            outbox.Enqueue((line,points));Score=scorer.Score;
            int most=scorerNotes.Lines[line].Max;if(most<=0)return;float part=points/(float)most;
            Rating=part>=.85f?L.T("Отлично!"):part>=.6f?L.T("Хорошо"):part>=.3f?L.T("Неплохо"):L.T("Мимо нот");RatingPart=part;RatingSerial++;
        }
        /// The finished lines go to the world, one every 0.15 s (each is one small action).
        static void Flush()
        {
            if(outbox.Count==0||Time.unscaledTime<nextSend)return;nextSend=Time.unscaledTime+.15f;
            var (line,points)=outbox.Dequeue();
            Karaoke.Send(new JObject{{"op","pitch"},{"run",scorerRun},{"line",line},{"points",points}});
        }
        /// The song is over for me: what is left of the lines goes too (the world takes them for a few seconds more).
        static void End()
        {
            running=false;NoteDone();Note=null;
            if(scorer!=null){foreach(var (line,points) in scorer.Finish())if(scorer.LinePoints[line]>=0)Done(line,points);}
            while(outbox.Count>0){var (line,points)=outbox.Dequeue();Karaoke.Send(new JObject{{"op","pitch"},{"run",scorerRun},{"line",line},{"points",points}});}
            Debug.Log("[Starlight Cabaret] Karaoke: song over; score "+Score+", detector "+(Detects>0?DetectMs/Detects:0).ToString("F3")+" ms avg, "+DetectMaxMs.ToString("F2")+" ms max over "+Detects+" blocks; sent "+Sent+", silent blocks "+Underruns);
            scorer=null;
        }
    }

    /// The recorder's source while I sing (a factory, as the DJ's desk: DjVoiceSource).
    internal sealed class KaraokeVoiceSource:IAudioPusher<float>
    {
        public int SamplingRate=>KaraokeMic.Rate;public int Channels=>1;public string Error=>null;
        public void SetCallback(Action<float[]> callback,ObjectFactory<float[],int> bufferFactory)=>KaraokeMic.Attach(this,callback,bufferFactory);
        public void Dispose()=>KaraokeMic.Detach(this);
    }
}
