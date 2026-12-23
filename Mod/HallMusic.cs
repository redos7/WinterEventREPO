using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The music on the hall's speakers as the hall's lights hear it (2.30): which source, its beat (HallBeat), the show it gives
    // (HallMoves), and the DJ's or the host's «Свет под музыку: спокойно / живо / выкл», which the world keeps for everybody
    // (Server/src/hall_lights.rs: snapshot key `hall_music`, set by the `hall_lights` action's `music`; a world before 2.30 has
    // none: calm, and nobody can change it).
    //
    // Two things play music in the hall, and each is followed on its own all the time it plays, so that going from one to the
    // other finds its beat already held:
    //  - the DJ: the mix as it reaches the speakers, or the DJ's own at the desk, while the world says a deck plays;
    //  - the video on the stage screen (2.35; until then it moved nothing: only a deck counted as music). ScreenVideo hands over
    //    the sound it decodes, before the host's volume, three seconds ahead of the playhead.
    // The one that is heard has the lights; when both are, the DJ. A change of hands waits for a second and a half.
    // Speech has no part in it: neither the microphones nor a room on the air come here, and a voice in a video has no beat.
    //
    // Every client works the beat out by itself from the same sound: the tempo, the bars and the changes on them agree to within
    // the voice's delay (about a tenth of a second), for a video to within its sync (30 ms); the mode, the scene and whether a
    // track plays come from the world. Cost: about 0.1 ms per 20 ms of sound and source, the rest a few dozen operations a frame.
    internal static class HallMusic
    {
        internal static readonly string[] ModeIds = { "calm", "lively", "off" };
        internal static readonly string[] ModeNames = { L.T("Спокойно"), L.T("Живо"), L.T("Выкл") };
        internal static readonly string ModeLabel = L.T("Свет под музыку");

        static readonly HallBeat dj = new HallBeat(), video = new HallBeat(VideoLead);
        static HallBeat now = dj;
        /// What the lights follow now, and where in its sound the ear is.
        internal static HallBeat Music => now;
        internal static double At { get; private set; }
        internal static HallTempo Tempo => now.Tempo;
        internal static readonly HallMoves Moves = new HallMoves();

        /// The mode as the world has it ("calm" on a world without one).
        internal static string Mode { get; private set; } = "calm";
        internal static int ModeIndex => Math.Max(0, Array.IndexOf(ModeIds, Mode));
        /// The world keeps a mode (and lets the DJ set it and the scene): the capability `hall_lights_dj`.
        internal static bool ModeSupported => NativeCabaretClient.Implements("hall_lights_dj");
        internal static bool CanSetMode => ModeSupported && (Role == "host" || Role == "dj");
        internal static string AskedMode => asked != null && Time.unscaledTime - askedAt < 3 && asked != Mode ? asked : null;
        internal static float Bpm => Tempo.Bpm;
        internal static bool Locked => heard.Music;
        internal static float Energy => heard.Energy;
        /// The music at the ear now.
        internal static HallBeat.Now Heard => heard;
        static HallBeat.Now heard;
        internal static bool FromScreen => now == video;
        /// The garlands' extra glow, 0..HallMoves.GlowMax (FestiveLights).
        internal static float Glow => Moves.Glow;
        internal static string Role => (string)(StageRoles.Mine?["role"] as JObject)?["kind"] ?? "guest";

        static object room;
        static string asked; static int attempts; static float askedAt = -100, lastSent = -100;
        /// Ask the world for a mode (the host or the DJ). One a second; a quicker press is sent when the second is up.
        internal static void RequestMode(string id)
        {
            if (!CanSetMode || Array.IndexOf(ModeIds, id) < 0) return;
            asked = id; askedAt = Time.unscaledTime; attempts = 0;
        }
        static void Send()
        {
            if (asked == null) return;
            if (!CanSetMode || Time.unscaledTime - askedAt > 3 || (asked == Mode && attempts > 0)) { asked = null; return; }
            if (Time.unscaledTime - lastSent < 1.25f || attempts >= 2) return;
            if (asked == Mode) { asked = null; return; }
            lastSent = Time.unscaledTime; attempts++;
            // In the hall lights' action (the adapter passes only the actions it knows), on its own.
            NativeCabaretClient.AnyAction(new JObject { { "action", "hall_lights" }, { "music", asked } });
        }

        // ---- the DJ's stream
        static DjBeat source, heardNow; static int heardRank, readWindow; static float silenceOwed, lastFed = -100; static int tickFrame = -1;
        /// Called every frame for each stream on the hall's speakers: rank 3 my own desk mix, 2 the DJ's stream, 1 anyone else.
        /// The highest rank of the frame is listened to.
        internal static void Hear(DjBeat beat, int rank)
        {
            if (beat == null) return;
            if (heardNow == null || rank > heardRank) { heardNow = beat; heardRank = rank; }
        }

        // ---- the screen's video
        /// How far ahead of the playhead its sound is listened to.
        internal const float VideoLead = 3f;
        static DjBeat videoBeat; static int videoRead; static double videoFrom; static bool videoPlays; static float videoHeardAt = -100;
        /// The next sound of the video wanted, seconds of its time (the lead is ScreenVideo's to keep).
        internal static double VideoNext => videoFrom + (videoBeat == null ? 0 : videoSamples / 48000.0);
        static long videoSamples;
        /// Another video, or a jump in this one: listen afresh from `at`.
        internal static void VideoBegin(double at) { videoBeat = new DjBeat(48000); videoRead = 0; videoSamples = 0; video.Clear(); videoFrom = at; videoBase = video.Clock; videoHeardAt = -100; }
        static double videoBase;
        internal static void VideoEnd() { if (videoBeat == null) return; videoBeat = null; video.Clear(); videoPlays = false; }
        internal static bool VideoOn => videoBeat != null;
        /// Its sound as the file has it (mono, before the volume), in order from VideoNext on.
        internal static void VideoSound(float[] mono)
        {
            if (videoBeat == null) return;
            videoBeat.Read(mono, 1, 1); videoSamples += mono.Length;
            for (int have = videoBeat.Windows; videoRead < have; videoRead++) video.Window(videoBeat, videoRead);
        }
        /// Every frame: where the video is at the loudspeakers, whether it runs, and whether the host has it on at all.
        internal static void VideoAt(double media, bool runs, bool audible) { videoMedia = media; videoPlays = runs && audible; }
        static double videoMedia;

        // How long a sound just mixed takes to the ear: the blocks the engine keeps ready. The light of a beat waits for it.
        static double latency = -1;
        internal static double OutputLatency
        {
            get
            {
                if (latency >= 0) return latency;
                AudioSettings.GetDSPBufferSize(out int length, out int count); int rate = Math.Max(8000, AudioSettings.outputSampleRate);
                return latency = Math.Min(.12, Math.Max(0, (count - 1.5) * length / rate));
            }
        }

        static HallBeat wantedNext; static float wantedSince;
        static float djLoudAt = -100;
        /// Once a frame (HallLightScenes and FestiveLights both call it; the second call does nothing).
        internal static void Tick()
        {
            if (tickFrame == Time.frameCount) return;
            tickFrame = Time.frameCount;
            var world = NativeCabaretClient.Viewing ? NativeCabaretClient.World : null;
            var current = NativeCabaretClient.Client?.CurrentRoom;
            if (room != current)
            {
                room = current; asked = null; lastSent = -100;
                source = null; dj.Clear(); now = dj;
            }
            string mode = (string)world?["hall_music"];
            Mode = Array.IndexOf(ModeIds, mode) >= 0 ? mode : "calm";
            Send();
            float t = Time.unscaledTime;
            // The world says whether a deck plays (stage_roles.dj_track, 2.19); a world that does not say is not asked.
            var stage = world?["stage_roles"] as JObject;
            bool playing = world != null && (stage == null || !stage.ContainsKey("dj_track") || ((int?)(stage["dj_track"] as JObject)?["decks"] ?? 0) != 0);
            if (dj.Tempo.Playing && !playing) dj.Clear();
            dj.Tempo.Playing = playing;
            var stream = heardNow; heardNow = null; heardRank = 0;
            // Keep the cursor over a missed frame. On a new stream include its first DSP
            // block, without replaying a long backlog from an earlier visit to the desk.
            if (!playing || (stream == null && t - lastFed > .15f)) source = null;
            if (playing && stream != null && stream != source)
            {
                source = stream;
                readWindow = Math.Max(0, source.Windows - 3);
            }
            if (source != null && stream != null)
            {
                int have = source.Windows;
                if (have - readWindow > 200) readWindow = have - 200;
                if (readWindow < have) { lastFed = t; silenceOwed = 0; }
                for (; readWindow < have; readWindow++) { dj.Window(source, readWindow); if (source.LevelRing[readWindow & 255] > .003f) djLoudAt = t; }
            }
            // Nothing on the speakers: silence, window by window as the time passes (no beat, the lights settle).
            if (t - lastFed > .1f)
            {
                silenceOwed = Math.Min(silenceOwed + Time.unscaledDeltaTime * HallTempo.Hz, 50);
                for (; silenceOwed >= 1; silenceOwed--) dj.Silence();
            }
            // Between two windows the beat clock runs on with the frame's time (at most a tenth of a second).
            double djAt = dj.Clock + Math.Min(.1f, Math.Max(0, t - lastFed)) - OutputLatency;
            double videoClock = videoBase + (videoMedia - videoFrom) - OutputLatency;
            if (videoBeat == null || !videoPlays) videoHeardAt = -100; else if (video.Read(videoClock).Loud > .02f) videoHeardAt = t;

            // Whose lights they are.
            bool djHeard = playing && t - djLoudAt < 1.5f, videoHeard = videoPlays && t - videoHeardAt < 1.5f;
            var want = djHeard ? dj : videoHeard ? video : now == video && !videoPlays ? dj : now;
            if (want == now) wantedNext = null;
            else
            {
                if (wantedNext != want) { wantedNext = want; wantedSince = t; }
                bool idle = now == video ? !videoPlays : !playing;
                if (idle || t - wantedSince > 1.5f) { now = want; wantedNext = null; Debug.Log("[Starlight Cabaret] Hall music: the lights follow " + (now == video ? "the screen's video" : "the DJ")); }
            }
            // A video that stands still (a pause, everybody waiting) leaves the hall at rest; its beat is kept for when it goes on.
            bool still = now == video && !videoPlays;
            At = now == video ? videoClock : djAt;
            heard = still ? default : now.Read(At);
            Moves.Advance(Time.unscaledDeltaTime, still ? null : now, At, ModeIndex);
            if (t >= nextLog) { nextLog = t + 10; if (Moves.Activity > 0 || logged) Log(); }
        }
        static float nextLog; static bool logged;
        static void Log()
        {
            logged = Moves.Activity > 0;
            Debug.Log("[Starlight Cabaret] Hall music: " + (now == video ? "screen" : "DJ") + ", " + Mode + ", " + (heard.Bpm > 0 ? heard.Bpm.ToString("F1") + " BPM in " + heard.Meter : "no tempo") + (heard.Music ? ", music" : heard.Held ? ", a break" : ", rest") +
                ", activity " + Moves.Activity.ToString("F2") + ", energy " + heard.Energy.ToString("F2") + ", beats lit " + Moves.BeatsLit + ", drops " + now.Drops);
        }
        /// For the probe: one line of the state now.
        internal static string Census() => Mode + "|" + (now == video ? "screen" : "dj") + "|" + heard.Bpm.ToString("F1") + "|" + (heard.Music ? 1 : 0) + "|" + (heard.Held ? 1 : 0) + "|" + Moves.Activity.ToString("F2") + "|" + heard.Energy.ToString("F2") + "|" + Moves.BeatsLit + "|" + Moves.HueStep + "|" + heard.Tension.ToString("F2") + "|" + heard.Dark.ToString("F2") + "|" + now.Drops;
    }
}
