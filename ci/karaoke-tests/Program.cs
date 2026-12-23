using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
namespace StarlightCabaret
{
    // (2.31) The karaoke's offline tests: the pitch detector on synthetic signals at known notes (sines, a voice-like tone
    // with a weak fundamental and vibrato, octave errors, noise, silence), its cost, and the scorer (exact, an octave off,
    // off key, silent, half sung, golden notes, the world's line caps), end to end from a synthetic sung signal.
    // Run: dotnet run -c Release --project ci/karaoke-tests  (exit code = failed checks)
    static class Program
    {
        static int failed,passed;
        static void Check(bool ok,string what){if(ok)passed++;else failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+what);}
        const int Rate=48000;
        static readonly Random rng=new Random(7);
        delegate float Wave(double t,double hz);
        static float[] Signal(double seconds,Func<double,double> hzAt,Wave wave,double noise=0)
        {
            var x=new float[(int)(seconds*Rate)];double phase=0;
            for(int i=0;i<x.Length;i++){double t=i/(double)Rate,hz=hzAt(t);phase+=hz/Rate;x[i]=hz>0?wave(phase,hz):0;if(noise>0)x[i]+=(float)((rng.NextDouble()*2-1)*noise);}
            return x;
        }
        static float Sine(double p,double hz)=>(float)(.3*Math.Sin(2*Math.PI*p));
        /// A voice-like tone: six harmonics falling off, the fundamental weaker than the second (the classic octave trap).
        static float Voice(double p,double hz){double s=0;double[] a={.35,1,.6,.45,.25,.15};for(int k=0;k<a.Length;k++)if(hz*(k+1)<7500)s+=a[k]*Math.Sin(2*Math.PI*p*(k+1)+k*.7);return (float)(.12*s);}
        /// Detect along a signal every 20 ms; the tones found (MIDI, NaN for none).
        static List<double> Track(float[] x,out double msPerDetect)
        {
            var yin=new Yin(Rate);var found=new List<double>();int step=960;var clock=new Stopwatch();int n=0;
            for(int i=0;i+step<=x.Length;i+=step){yin.Push(x,i,step);clock.Start();double hz=yin.Detect();clock.Stop();n++;found.Add(hz>0?KPitch.Midi(hz):double.NaN);}
            msPerDetect=clock.Elapsed.TotalMilliseconds/Math.Max(1,n);return found;
        }
        static void Detector()
        {
            double worstCents=0;
            foreach(int midi in new[]{45,48,52,57,60,64,69,72,76,81})
            {
                double hz=KPitch.Hz(midi);var t=Track(Signal(1,_=>hz,Sine),out _).Skip(3).ToList();
                double cents=t.Max(m=>double.IsNaN(m)?999:Math.Abs(m-midi)*100);worstCents=Math.Max(worstCents,cents);
            }
            Check(worstCents<10,$"sines A2..A5: worst error {worstCents:F1} cents (< 10)");
            int frames=0,octave=0,miss=0;double voiceCents=0;
            foreach(int midi in new[]{43,48,53,57,62,67,72})
            {
                double baseHz=KPitch.Hz(midi);
                var t=Track(Signal(1.5,s=>baseHz*Math.Pow(2,.35*Math.Sin(2*Math.PI*5.5*s)/12),Voice),out _).Skip(3).ToList();
                foreach(var m in t){frames++;if(double.IsNaN(m)){miss++;continue;}double e=Math.Abs(m-midi);if(e>6)octave++;else voiceCents=Math.Max(voiceCents,e*100);}
            }
            Check(octave*100.0/frames<2,$"voice-like tones with vibrato, weak fundamental: octave errors {octave}/{frames} frames (< 2 %)");
            Check(miss*100.0/frames<3,$"voice-like tones: no pitch in {miss}/{frames} frames (< 3 %)");
            Check(voiceCents<60,$"voice-like tones: worst error {voiceCents:F0} cents within the ±35 cent vibrato (< 60)");
            var noise=Track(Signal(2,_=>0,Sine,.2),out _);int voiced=noise.Count(m=>!double.IsNaN(m));
            Check(voiced*100.0/noise.Count<5,$"white noise: a pitch in {voiced}/{noise.Count} frames (< 5 %)");
            var silence=Track(new float[Rate],out _);Check(silence.All(double.IsNaN),"silence: never a pitch");
            var noisy=Track(Signal(1.5,_=>KPitch.Hz(57),Voice,.05),out _).Skip(3).ToList();
            int good=noisy.Count(m=>!double.IsNaN(m)&&Math.Abs(m-57)<.5);
            Check(good*100.0/noisy.Count>90,$"voice-like A3 under noise (about 10 dB SNR): right in {good}/{noisy.Count} frames (> 90 %)");
            Track(Signal(5,_=>KPitch.Hz(57),Voice),out double ms);
            Check(ms<1.5,$"cost: {ms:F3} ms a detection (one each 20 ms; < 1.5 ms on this Mac, Mono in game is slower)");
            Console.WriteLine($"COST yin_ms_per_detect={ms:F3}");
        }
        /// The same small song the world's tests use (karaoke_tests.rs TEST_SONG), as the world sends it.
        static KSong TestSong()
        {
            var s=new KSong{Bpm=150,Gap=2000,OffsetMs=0};
            KNote N(int k,int st,int len,int p,string t)=>new KNote{Kind=k,Start=st,Len=len,Pitch=p,Text=t};
            s.Lines=new[]{new KLine{Start=0,End=18,Notes=new[]{N(0,0,4,0,"La"),N(0,4,4,2," la"),N(1,8,8,4,"LAA")}},new KLine{Start=20,End=36,Notes=new[]{N(0,20,4,7,"Do"),N(2,24,4,5,"~"),N(0,28,8,0,"re")}}};
            // The world's caps (karaoke_line_max): 9000 by weight + 1000 shared, the rounding to the last line.
            int total=s.TotalWeight,scored=s.Lines.Count(l=>l.Notes.Sum(n=>n.Weight)>0),sum=0;
            foreach(var l in s.Lines){int w=l.Notes.Sum(n=>n.Weight);l.Max=w==0?0:9000*w/total+1000/scored;sum+=l.Max;}
            s.Lines[s.Lines.Length-1].Max+=10000-sum;
            return s;
        }
        /// Sing the song: at each 20 ms of the video the tone `sung(note)` (MIDI, NaN: silent) for the note at that moment.
        static KScorer Sing(KSong s,Func<KNote,double,double> sung,double until=12)
        {
            var sc=new KScorer(s);
            for(double t=0;t<until;t+=.02){double beat=s.BeatAt(t);var n=s.NoteAt(s.LineAt(beat),beat);sc.Frame(t,.02,n==null?double.NaN:sung(n,t));}
            sc.Finish();return sc;
        }
        static void Scorer()
        {
            var s=TestSong();
            Check(s.Lines[0].Max==6500&&s.Lines[1].Max==3500,$"line caps as the world's: {s.Lines[0].Max} {s.Lines[1].Max}");
            Check(Math.Abs(s.BeatAt(2.0))<1e-9&&Math.Abs(s.BeatAt(2.1)-1)<1e-9,"beat 0 at GAP, 0.1 s a beat at BPM 150");
            var exact=Sing(s,(n,t)=>n.Pitch+60);Check(exact.Score>=9500&&exact.Score<=10000,$"sung exactly: {exact.Score} (9500..10000)");
            var octave=Sing(s,(n,t)=>n.Pitch+48);Check(octave.Score>=9500,$"an octave lower: {octave.Score} (>= 9500, octave tolerance)");
            var off=Sing(s,(n,t)=>n.Pitch+63);Check(off.Score==0,$"three semitones off key: {off.Score} (0)");
            var near=Sing(s,(n,t)=>n.Pitch+60.8);Check(near.Score>=9500,$"0.8 semitone flat: {near.Score} (counts as hit)");
            var silent=Sing(s,(n,t)=>double.NaN);Check(silent.Score==0,$"silent: {silent.Score}");
            var half=Sing(s,(n,t)=>{double into=s.BeatAt(t)-n.Start;return into<n.Len/2.0?n.Pitch+60:double.NaN;});
            Check(half.Score>3500&&half.Score<6000,$"the first half of each note: {half.Score} (3500..6000)");
            // Golden: hitting only the golden note gives twice the share of an equally long normal one.
            var gold=Sing(s,(n,t)=>n.Golden?n.Pitch+60:double.NaN);var other=Sing(s,(n,t)=>n.Start==28?n.Pitch+60:double.NaN);
            // Both lines' bonuses are the same (2/3 of each line hit), so the difference is the notes' share: 9000*16/36 - 9000*8/36 = 2000.
            Check(Math.Abs(gold.Score-other.Score-2000)<=30,$"golden note (8 beats) {gold.Score} vs a normal 8-beat note {other.Score}: twice the note share (difference 2000)");
            Check(exact.LinePoints.Zip(s.Lines,(p,l)=>p<=l.Max).All(b=>b),"each line within the world's cap");
            // The scorer closes a line once, in order, while the song goes on.
            var sc=new KScorer(s);var reported=new List<int>();for(double t=0;t<6;t+=.02)foreach(var (line,_) in sc.Frame(t,.02,double.NaN))reported.Add(line);
            Check(reported.SequenceEqual(new[]{0,1}),"lines reported once each, in order, after their ends");
            // The host's offset moves the notes later.
            var moved=new KSong{Bpm=150,Gap=2000,OffsetMs=500,Lines=s.Lines};Check(Math.Abs(moved.BeatAt(2.5))<1e-9,"offset +500 ms: beat 0 at 2.5 s");
        }
        /// End to end: a synthetic voice singing the song's notes (and singing them wrong) through the detector into the scorer,
        /// with the microphone lag the client allows for.
        static void EndToEnd()
        {
            var s=TestSong();
            foreach(var (name,shift,lowest,highest) in new[]{("right",0,9000,10000),("an octave down",-12,8500,10000),("four semitones sharp",4,0,500)})
            {
                Func<double,double> hz=t=>{double beat=s.BeatAt(t);var n=s.NoteAt(s.LineAt(beat),beat);return n==null||!n.Scored?0:KPitch.Hz(n.Pitch+60+shift);};
                var x=Signal(6,hz,Voice,.01);var yin=new Yin(Rate);var sc=new KScorer(s);
                for(int i=0;i+960<=x.Length;i+=960){yin.Push(x,i,960);double f=yin.Detect();double t=(i+960)/(double)Rate;sc.Frame(t-.032,.02,f>0?KPitch.Midi(f):double.NaN);}
                sc.Finish();Check(sc.Score>=lowest&&sc.Score<=highest,$"end to end, sung {name}: {sc.Score} ({lowest}..{highest})");
            }
        }
        /// The jury's marks one by one, all of them before the total, and the total before the world takes the result down.
        static void Reveal()
        {
            Check(KReveal.Length(0)==0&&KReveal.Shown(0,99)==0,"no jury: the total at once");
            foreach(int n in new[]{1,2,5,12,40})
            {
                int most=0,step=0;for(double t=0;t<KReveal.Length(n);t+=.01){int k=KReveal.Shown(n,t);step=Math.Max(step,k-most);most=Math.Max(most,k);}
                Check(KReveal.Shown(n,0)==0&&step==1&&most==n,$"{n} marks: from none, one at a time, all shown before the total");
                Check(KReveal.Shown(n,KReveal.Length(n)-.8)==n,$"{n} marks: the last stands a moment before the total");
                Check(KReveal.Length(n)<=5,$"{n} marks: {KReveal.Length(n):0.00} s, within the world's 5 s");
            }
            // The world's karaoke_hold_ticks (the same table in karaoke_tests.rs): when everybody may see the points.
            foreach(var (n,hold) in new[]{(1,1.0),(2,1.9),(3,2.8),(5,4.2),(12,4.2)})
                Check(KReveal.At(n,n-1)<hold&&hold<KReveal.Length(n),$"{n} marks: the points at {hold} s, after the last mark ({KReveal.At(n,n-1):0.00}) and before the total ({KReveal.Length(n):0.00})");
        }
        /// The jurors still to mark, as many names as the desk's line holds.
        static void Waiting()
        {
            string Line(int most,params string[] names)=>KReveal.Names("wait: ",names,s=>s.Length<=most);
            Check(Line(99,"Ann","Bob","Kim")=="wait: Ann, Bob, Kim","all the names when they fit");
            Check(Line(18,"Ann","Bob","Kim")=="wait: Ann, Bob +1","what does not fit is counted");
            Check(Line(13,"Ann","Bob","Kim")=="wait: Ann +2","one name and the count");
            Check(Line(3,"Ann","Bob")=="wait: Ann +1","one name at least, however narrow");
            Check(Line(99)=="","nobody to wait for: nothing");
        }
        static int Main()
        {
            Detector();Scorer();EndToEnd();Reveal();Waiting();
            Console.WriteLine($"RESULT {passed} passed, {failed} failed");return failed;
        }
    }
}
