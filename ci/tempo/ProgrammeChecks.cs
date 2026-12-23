using System;

namespace StarlightCabaret
{
    static partial class Program
    {
        // Exercise the DSP callback, including rates and block sizes that split a window.
        static void ProgrammeChecks()
        {
            void Pulse(string name, int rate, int bpm, float hz, float gain, float right, bool swing = false, int least = 525)
            {
                var meter = new DjBeat(rate);
                var tracker = new HallTempo();
                var block = new float[2 * 513];
                int read = 0, locked = 0;
                for (int start = 0; start < rate*22; start += block.Length/2)
                {
                    for(int i=0;i<block.Length;i+=2)
                    {
                        double beat = (start + i/2) * (bpm / (60.0*rate));
                        double phase = beat - Math.Floor(beat);
                        double t = phase * 60 / bpm;
                        double note = Math.Sin(2*Math.PI*hz*t)*Math.Exp(-28*t);
                        if (swing && phase > .66) note += .24*Math.Cos(4*Math.PI*hz*t)*Math.Exp(-42*(phase-.66));
                        block[i] = (float)note*gain;
                        block[i+1] = right*block[i];
                    }
                    meter.Read(block, 2, 1);
                    for (;read<meter.Windows;read++)
                    {
                        { int k = read&255; tracker.Window(meter.OnsetRing[k], meter.LevelRing[k], meter.LowRing[k], meter.MidRing[k], meter.BassRing[k]); }
                        if (tracker.Clock>8 && tracker.Music && Near(tracker.Bpm,bpm)) locked++;
                    }
                }
                Console.WriteLine($"{name} {tracker.Bpm:F1} BPM, {locked}/700 windows, {meter.Hits} attacks, steady {tracker.Steady:F2} on the beat x{tracker.OnBeat:F1} voice {tracker.Voice:F2} drums {tracker.Drums}");
                Check(locked>=least && Near(tracker.Bpm,bpm), name+" missed the pulse");
                Check(meter.Hits>bpm*22/60*.7 && meter.Hits<bpm*22/60*1.4,name+" transient count");
                tracker.ResetRhythm();
                Check(!tracker.Music && !tracker.Locked && tracker.Bpm == 0, name+" inherited old tempo");
            }
            var steady = new DjBeat(48000);
            var tone = new float[960];
            for (int i=0; i<tone.Length; i++) tone[i] = .05f*(float)Math.Sin(2*Math.PI*450*i/48000);
            for (int j=0; j<200; j++) steady.Read(tone, 1, 1);
            Check(steady.Hits <= 1, "sustained note re-triggered");
            Pulse("stereo side",44100,120,110,.4f,-1);
            // Strokes with silence between them and no bass are what talk looks like too: the tempo is found, the lights take it late.
            Pulse("quiet keys",48000,90,660,.02f,1,false,0);
            Pulse("treble only",32000,132,3450,.22f,1,false,0);
            Pulse("swing",48000,106,430,.3f,0,true);
            Pulse("slow sparse",48000,64,220,.14f,1);
            Pulse("fast percussion",44100,180,1600,.28f,1,false,0);
        }
    }
}
