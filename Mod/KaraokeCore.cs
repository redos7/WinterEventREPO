using System;
using System.Collections.Generic;
namespace StarlightCabaret
{
    // (2.31) The karaoke's arithmetic, free of Unity so the offline tests (ci/karaoke-tests) compile it as it is: the song's
    // notes as the world sends them (karaoke_notes, parsed from the host's UltraStar file by the world, karaoke.rs), the
    // beat at a moment of the video, our own YIN pitch detector, and the SingStar-like scorer that turns what the singer's
    // microphone heard into points line by line (each line's most comes from the world, which caps the reports to it).

    /// One note: kind 0 normal, 1 golden, 2 freestyle (not scored), 3 rap, 4 golden rap; pitch 0 is C4 (MIDI 60).
    internal sealed class KNote{public int Kind,Start,Len,Pitch;public string Text="";public bool Scored=>Kind!=2&&Len>0;public int Weight=>Kind==2?0:(Kind==1||Kind==4?2:1)*Math.Max(0,Len);public bool Rap=>Kind==3||Kind==4;public bool Golden=>Kind==1||Kind==4;}
    internal sealed class KLine{public int Start,End,Max;public KNote[] Notes=new KNote[0];}
    internal sealed class KSong
    {
        public double Bpm=300,Gap;public int OffsetMs;public KLine[] Lines=new KLine[0];
        /// A beat of an UltraStar file lasts 60 / (BPM * 4) s; beat 0 is GAP ms into the video, plus the host's offset.
        public double BeatSeconds=>60.0/(Bpm*4);
        public double BeatAt(double seconds)=>(seconds-(Gap+OffsetMs)/1000.0)/BeatSeconds;
        public double TimeOf(double beat)=>(Gap+OffsetMs)/1000.0+beat*BeatSeconds;
        public int TotalWeight{get{int w=0;foreach(var l in Lines)foreach(var n in l.Notes)w+=n.Weight;return w;}}
        /// The line to show at this beat: the one being sung, else the next one (from a little before it starts); -1 past the end.
        public int LineAt(double beat)
        {
            for(int i=0;i<Lines.Length;i++){if(beat<Lines[i].End)return i;}
            return -1;
        }
        /// The note sung at this beat in this line, or null between notes.
        public KNote NoteAt(int line,double beat)
        {
            if(line<0||line>=Lines.Length)return null;
            foreach(var n in Lines[line].Notes)if(beat>=n.Start&&beat<n.Start+n.Len)return n;
            return null;
        }
    }
    /// When each of the jury's marks is shown, in seconds after the vote closes; the total follows at Length.
    internal static class KReveal
    {
        const double First=.5,Rest=1;
        static double Gap(int marks)=>Math.Min(.9,3.2/Math.Max(1,marks-1));
        public static double At(int marks,int i)=>First+i*Gap(marks);
        /// The names after `lead`, as many as fit, the rest as a count.
        public static string Names(string lead,System.Collections.Generic.IList<string> names,Func<string,bool> fits)
        {
            for(int n=names.Count;n>0;n--)
            {
                string line=lead+string.Join(", ",System.Linq.Enumerable.Take(names,n))+(n<names.Count?" +"+(names.Count-n):"");
                if(n==1||fits(line))return line;
            }
            return "";
        }
        public static double Length(int marks)=>marks<=0?0:At(marks,marks-1)+Rest;
        public static int Shown(int marks,double age)=>marks<=0||age<First?0:Math.Min(marks,1+(int)((age-First)/Gap(marks)+1e-6));
    }
    internal static class KPitch
    {
        public static double Midi(double hz)=>69+12*Math.Log(hz/440.0,2);
        public static double Hz(double midi)=>440.0*Math.Pow(2,(midi-69)/12.0);
        /// How far a sung tone is from a note in semitones with the octave folded away (0 to 6): a man singing a woman's
        /// song an octave lower still hits.
        public static double Distance(double sungMidi,int notePitch){double d=(sungMidi-(notePitch+60))%12;if(d<0)d+=12;return d>6?12-d:d;}
        /// The sung tone moved by whole octaves to the note's own octave (for drawing the line on the notes).
        public static double Folded(double sungMidi,int notePitch){double target=notePitch+60;while(sungMidi-target>6)sungMidi-=12;while(target-sungMidi>6)sungMidi+=12;return sungMidi;}
    }

    /// The YIN pitch detector (de Cheveigné & Kawahara, 2002), our own implementation: the input (48 kHz mono) is taken
    /// down to 16 kHz by averaging three samples, the last 1024 of those are kept, and each detection looks at a 512-sample
    /// window (32 ms) for periods of 70 to 1100 Hz: difference function, cumulative mean normalisation, the first dip
    /// under the threshold, a parabola through it. Quiet input (RMS under the gate) is no pitch.
    internal sealed class Yin
    {
        public const int Decimate=3,Ring=1024,Window=512;
        public readonly int Rate;public readonly int TauMin,TauMax;public double Threshold=.15,Gate=.008;
        readonly float[] ring=new float[Ring];int head;int filled;float acc;int accN;
        readonly float[] frame=new float[Ring];readonly double[] diff;
        /// The last answer: frequency (0: none), how clear (1 - the dip's depth, 0..1), the window's loudness.
        public double Hz,Clarity,Rms;
        public Yin(int inputRate=48000){Rate=inputRate/Decimate;TauMin=Math.Max(2,Rate/1100);TauMax=Math.Min(Ring-Window-2,Rate/70);diff=new double[TauMax+2];}
        public void Push(float[] samples,int offset,int count)
        {
            for(int i=0;i<count;i++){acc+=samples[offset+i];if(++accN==Decimate){ring[head]=acc/Decimate;head=(head+1)%Ring;if(filled<Ring)filled++;acc=0;accN=0;}}
        }
        public void Clear(){Array.Clear(ring,0,Ring);filled=0;head=0;acc=0;accN=0;Hz=0;Clarity=0;Rms=0;}
        /// Look at the newest samples; returns the frequency in Hz, 0 for none.
        public double Detect()
        {
            Hz=0;Clarity=0;Rms=0;int need=Window+TauMax+1;if(filled<need)return 0;
            for(int i=0;i<need;i++)frame[i]=ring[(head-need+i+Ring)%Ring];
            double energy=0;for(int i=0;i<Window;i++)energy+=frame[i]*(double)frame[i];Rms=Math.Sqrt(energy/Window);
            if(Rms<Gate)return 0;
            diff[0]=1;double running=0;
            for(int tau=1;tau<=TauMax;tau++)
            {
                double sum=0;for(int j=0;j<Window;j++){double d=frame[j]-frame[j+tau];sum+=d*d;}
                running+=sum;diff[tau]=running>0?sum*tau/running:1;
            }
            int best=-1;
            for(int tau=TauMin;tau<TauMax;tau++)
            {
                if(diff[tau]<Threshold){while(tau+1<TauMax&&diff[tau+1]<diff[tau])tau++;best=tau;break;}
            }
            if(best<0)return 0;
            double x0=diff[best-1],x1=diff[best],x2=diff[best+1],den=x0-2*x1+x2;double shift=Math.Abs(den)>1e-12?.5*(x0-x2)/den:0;if(shift>1||shift<-1)shift=0;
            Clarity=Math.Max(0,1-x1);Hz=Rate/(best+shift);return Hz;
        }
    }

    /// The SingStar-like score of one singer on one song (0 to 10000): 9000 for the notes, shared by their length
    /// (golden notes count twice, freestyle not at all), 1000 line bonus shared over the lines. A moment of a note is hit
    /// when the voice is within `Tolerance` semitones of it in any octave (a rap note: when there is any voice). A note
    /// gives its share times the part of it that was hit; a line's bonus is its share times how much of the line was hit
    /// beyond `BonusFrom`, scaled to all at `BonusAll`. A line is closed (and reported once) when its end has passed.
    internal sealed class KScorer
    {
        public double Tolerance=1.0,BonusFrom=.2,BonusAll=.8;
        readonly KSong song;readonly double[] hit;readonly int total;readonly int scoredLines;int closed;
        public readonly int[] LinePoints;public int Score{get;private set;}
        /// The last frame: the note sung (or null), whether it was hit, the tone folded onto it.
        public KNote Note;public bool Hit;public double Folded;public int Line=-1;
        public KScorer(KSong s)
        {
            song=s;int notes=0;foreach(var l in s.Lines)notes+=l.Notes.Length;hit=new double[notes];total=s.TotalWeight;
            foreach(var l in s.Lines){int w=0;foreach(var n in l.Notes)w+=n.Weight;if(w>0)scoredLines++;}
            LinePoints=new int[s.Lines.Length];for(int i=0;i<LinePoints.Length;i++)LinePoints[i]=-1;
        }
        int Index(int line,int note){int k=0;for(int i=0;i<line;i++)k+=song.Lines[i].Notes.Length;return k+note;}
        /// One frame `dt` seconds long at `seconds` into the video (already moved back by the microphone's own lag), with
        /// the voice's tone (MIDI, NaN for none). Lines that end before this moment are closed: their (index, points) come
        /// back to be reported.
        public List<(int line,int points)> Frame(double seconds,double dt,double midi)
        {
            var done=new List<(int,int)>();double beat=song.BeatAt(seconds);
            while(closed<song.Lines.Length&&beat>=song.Lines[closed].End){int p=Close(closed);done.Add((closed,p));closed++;}
            Line=song.LineAt(beat);Note=null;Hit=false;Folded=double.NaN;
            if(Line<0)return done;
            var l=song.Lines[Line];
            for(int i=0;i<l.Notes.Length;i++)
            {
                var n=l.Notes[i];if(beat<n.Start||beat>=n.Start+n.Len)continue;
                Note=n;if(!double.IsNaN(midi))Folded=KPitch.Folded(midi,n.Pitch);
                if(!n.Scored)break;
                bool voiced=!double.IsNaN(midi);
                Hit=voiced&&(n.Rap||KPitch.Distance(midi,n.Pitch)<=Tolerance);
                if(Hit){int k=Index(Line,i);double length=n.Len*song.BeatSeconds;hit[k]=Math.Min(length,hit[k]+dt);}
                break;
            }
            return done;
        }
        /// Close every line left (the song is over).
        public List<(int line,int points)> Finish(){var done=new List<(int,int)>();while(closed<song.Lines.Length){done.Add((closed,Close(closed)));closed++;}return done;}
        int Close(int line)
        {
            var l=song.Lines[line];if(total<=0){LinePoints[line]=0;return 0;}
            double got=0;int weight=0;
            for(int i=0;i<l.Notes.Length;i++){var n=l.Notes[i];if(n.Weight==0)continue;weight+=n.Weight;double length=n.Len*song.BeatSeconds;got+=n.Weight*(length>0?Math.Min(1,hit[Index(line,i)]/length):0);}
            double notes=9000.0*got/total,bonus=0;
            if(weight>0&&scoredLines>0){double part=got/weight;bonus=1000.0/scoredLines*Math.Max(0,Math.Min(1,(part-BonusFrom)/(BonusAll-BonusFrom)));}
            int points=(int)Math.Floor(notes+bonus);if(l.Max>=0)points=Math.Min(points,l.Max);points=Math.Max(0,points);
            LinePoints[line]=points;Score+=points;return points;
        }
    }
}
