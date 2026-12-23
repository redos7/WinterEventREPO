using System;
using System.Threading;
using UnityEngine;

namespace StarlightCabaret
{
    // The lights' listening is done here, on a thread of its own, so that the frame never waits for it (2.35): the DJ's 20 ms
    // windows as they are posted (HallBeat.Post), and the sound of the screen's video, decoded, measured and followed up to
    // HallMusic.VideoLead ahead of the playhead. The thread sleeps while there is no music.
    internal static class HallEar
    {
        static Thread worker; static readonly AutoResetEvent wake = new AutoResetEvent(false); static HallBeat live; static volatile Film film;
        internal static void Follow(HallBeat beat) { live = beat; }
        internal static void Wake()
        {
            if (worker == null) { worker = new Thread(Run) { IsBackground = true, Name = "Cabaret light ear", Priority = System.Threading.ThreadPriority.BelowNormal }; worker.Start(); }
            wake.Set();
        }
        static void Run()
        {
            while (true)
            {
                bool more = false;
                try { more = live != null && live.Work(8); var f = film; if (f != null) more |= f.Work(); }
                catch (Exception e) { film = null; Debug.LogWarning("[Starlight Cabaret] The lights' ear: " + e); }
                if (!more) wake.WaitOne(500);
            }
        }

        // ---- the screen's video
        internal static bool Watching => film != null;
        /// Another video (or none): its segments, listened to from wherever `At` says the playhead is.
        internal static void Begin(ScreenStream stream, double seg, double duration, HallBeat into) { film?.Leave(); film = new Film(stream, seg, duration, into); }
        internal static void End() { film?.Leave(); film = null; }
        /// Every frame: where the playhead is.
        internal static void At(double media) { var f = film; if (f == null) return; f.Media = media; Wake(); }
        /// The clock of the video's HallBeat at a moment of the video.
        internal static double Clock(double media) { var f = film; return f == null ? 0 : f.Clock(media); }

        sealed class Film
        {
            const int Rate = 48000, Block = 960;
            readonly ScreenStream stream; readonly double seg, duration; readonly HallBeat beat; ScreenDecoder decoder; DjBeat meter; readonly float[] ear = new float[Block];
            double from, clockAtFrom; long samples; int read; bool begun; volatile bool left; long media; readonly object gate = new object();
            internal Film(ScreenStream s, double seconds, double length, HallBeat into) { stream = s; seg = seconds; duration = length; beat = into; }
            internal double Media { get => BitConverter.Int64BitsToDouble(Interlocked.Read(ref media)); set => Interlocked.Exchange(ref media, BitConverter.DoubleToInt64Bits(value)); }
            internal double Clock(double at) { lock (gate) return clockAtFrom + (at - from); }
            internal void Leave() { left = true; beat.Blank(); Wake(); }
            double Next => from + samples / (double)Rate;
            void Start(double at)
            {
                decoder = decoder ?? new ScreenDecoder(stream); meter = new DjBeat(Rate); read = 0; samples = 0; beat.ClearNow();
                lock (gate) { from = Math.Max(0, at); clockAtFrom = beat.Clock; } begun = true;
            }
            /// A tenth of a second of sound at most; true while there is more to do now.
            internal bool Work()
            {
                if (left) { decoder?.Dispose(); decoder = null; if (film == this) film = null; return false; }
                double at = Media;
                // The start, a seek, a late arrival: from where the video is now.
                if (!begun || at < Next - HallMusic.VideoLead - 1.5 || at > Next + .5) Start(at);
                for (int n = 0; n < 5; n++)
                {
                    double next = Next; if (left || next > at + HallMusic.VideoLead || next >= duration) return false;
                    // A segment not here yet is waited for, never taken for silence; one that failed for good is a hole.
                    int k = (int)Math.Floor(next / seg), k2 = (int)Math.Floor((next + .021) / seg);
                    if (stream.SoundOf(k) == null || k2 != k && k2 * seg < duration - .05 && stream.SoundOf(k2) == null) { if (!stream.Lost(k) && !stream.Lost(k2) || next > at + .2) return false; Array.Clear(ear, 0, Block); }
                    else decoder.Read((long)Math.Round(next * Rate), ear, 0, Block);
                    meter.Read(ear, 1, 1); samples += Block;
                    for (; read < meter.Windows; read++) beat.Window(meter, read);
                }
                return true;
            }
        }
    }
}
