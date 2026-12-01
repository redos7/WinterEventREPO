using System;
using System.Diagnostics;
using Photon.Voice;

namespace StarlightCabaret
{
    // Match the stock local preview's 1024-sample window. Recorder.LevelMeter
    // averages 500ms and is unsuitable for syllable-by-syllable presentation.
    // Observe the existing capture stream; never modify or recapture its audio.
    internal sealed class NativeSpeechMeter : IProcessor<float>, IProcessor<short>
    {
        readonly object sync = new object();
        readonly float[] samples = new float[1024];
        int position;
        double sum;
        long lastFrame;
        bool disposed;
        internal float Level { get { lock(sync) {
            if(disposed || lastFrame == 0 || Stopwatch.GetTimestamp()-lastFrame > Stopwatch.Frequency/4) return 0;
            return (float)(sum/samples.Length);
        } } }
        void Add(float value)
        {
            float amp=float.IsNaN(value)||float.IsInfinity(value)?0:Math.Min(1,Math.Abs(value));
            sum+=amp-samples[position];samples[position]=amp;position=(position+1)%samples.Length;
        }
        public float[] Process(float[] buffer)
        {
            lock(sync) { if(!disposed) { foreach(float value in buffer) Add(value);lastFrame=Stopwatch.GetTimestamp(); } }
            return buffer;
        }
        public short[] Process(short[] buffer)
        {
            lock(sync) { if(!disposed) { foreach(short value in buffer) Add(value/32768f);lastFrame=Stopwatch.GetTimestamp(); } }
            return buffer;
        }
        public void Dispose() { lock(sync) { disposed=true;lastFrame=0; } }
    }
}
