using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The music on the hall's speakers as the hall's lights hear it (2.30): which stream, its beat (HallTempo), the motion it
    // gives the lights (HallMoves), and the DJ's or the host's «Свет под музыку: спокойно / живо / выкл», which the world keeps
    // for everybody (Server/src/hall_lights.rs: snapshot key `hall_music`, set by the `hall_lights` action's `music`; a world before 2.30 has none: calm, and nobody can change it).
    //
    // Every client hears the same stream (the DJ's mix as it reaches the speakers, or the DJ's own deck mix at the desk) and
    // works the beat out of it by itself: the tempo, the changes on the beats and their count agree to within the voice's
    // delay (about a tenth of a second); the mode, the scene and whether a track plays come from the world. Fed by 20 ms audio
    // windows, never by frames. Cost: per window a few multiplications; four times a second an autocorrelation of 320
    // windows over 160 lags (about 0.1 ms on a weak CPU), the rest per frame is a few dozen operations.
    internal static class HallMusic
    {
        internal static readonly string[] ModeIds = { "calm", "lively", "off" };
        internal static readonly string[] ModeNames = { L.T("Спокойно"), L.T("Живо"), L.T("Выкл") };
        internal static readonly string ModeLabel = L.T("Свет под музыку");

        internal static readonly HallTempo Tempo = new HallTempo();
        internal static readonly HallMoves Moves = new HallMoves();

        /// The mode as the world has it ("calm" on a world without one).
        internal static string Mode { get; private set; } = "calm";
        internal static int ModeIndex => Math.Max(0, Array.IndexOf(ModeIds, Mode));
        /// The world keeps a mode (and lets the DJ set it and the scene): the capability `hall_lights_dj`.
        internal static bool ModeSupported => NativeCabaretClient.Implements("hall_lights_dj");
        internal static bool CanSetMode => ModeSupported && (Role == "host" || Role == "dj");
        internal static string AskedMode => asked != null && Time.unscaledTime - askedAt < 3 && asked != Mode ? asked : null;
        internal static float Bpm => Tempo.Bpm;
        internal static bool Locked => Tempo.Locked && Tempo.Music;
        internal static float Energy => Tempo.Energy;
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

        // ---- the stream
        static DjBeat source, heardNow; static int heardRank, readWindow; static float silenceOwed, lastFed = -100; static int tickFrame = -1;
        /// Called every frame for each stream on the hall's speakers: rank 3 my own desk mix, 2 the DJ's stream, 1 anyone else.
        /// The highest rank of the frame is listened to.
        internal static void Hear(DjBeat beat, int rank)
        {
            if (beat == null) return;
            if (heardNow == null || rank > heardRank) { heardNow = beat; heardRank = rank; }
        }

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
                source = null; Tempo.ResetRhythm();
            }
            string mode = (string)world?["hall_music"];
            Mode = Array.IndexOf(ModeIds, mode) >= 0 ? mode : "calm";
            Send();
            // The world says whether a deck plays (stage_roles.dj_track, 2.19); a world that does not say is not asked.
            var stage = world?["stage_roles"] as JObject;
            bool playing = world != null && (stage == null || !stage.ContainsKey("dj_track") || ((int?)(stage["dj_track"] as JObject)?["decks"] ?? 0) != 0);
            if (Tempo.Playing && !playing) Tempo.ResetRhythm();
            Tempo.Playing = playing;
            float now = Time.unscaledTime;
            var heard = heardNow; heardNow = null; heardRank = 0;
            // Keep the cursor over a missed frame. On a new stream include its first DSP
            // block, without replaying a long backlog from an earlier visit to the desk.
            if (!playing || (heard == null && now - lastFed > .15f)) source = null;
            if (playing && heard != null && heard != source)
            {
                source = heard;
                readWindow = Math.Max(0, source.Windows - 3);
            }
            if (source != null && heard != null)
            {
                int have = source.Windows;
                if (have - readWindow > 200) readWindow = have - 200;
                if (readWindow < have) { lastFed = now; silenceOwed = 0; }
                for (; readWindow < have; readWindow++) Tempo.Window(source.OnsetRing[readWindow & 255], source.LevelRing[readWindow & 255]);
            }
            // Nothing on the speakers: silence, window by window as the time passes (no beat, the lights settle).
            if (now - lastFed > .1f)
            {
                silenceOwed = Math.Min(silenceOwed + Time.unscaledDeltaTime * HallTempo.Hz, 50);
                for (; silenceOwed >= 1; silenceOwed--) Tempo.Window(0, 0);
            }
            // Between two windows the beat clock runs on with the frame's time (at most a tenth of a second).
            double at = Tempo.Clock + Math.Min(.1f, Math.Max(0, now - lastFed));
            Moves.Advance(Time.unscaledDeltaTime, Tempo, at, ModeIndex);
            if (now >= nextLog) { nextLog = now + 10; if (Tempo.Activity > 0 || logged) Log(); }
        }
        static float nextLog; static bool logged;
        static void Log()
        {
            logged = Tempo.Activity > 0;
            Debug.Log("[Starlight Cabaret] Hall music: " + Mode + ", " + (Tempo.Bpm > 0 ? Tempo.Bpm.ToString("F1") + " BPM" : "no tempo") + (Tempo.Locked ? " locked" : "") + (Tempo.Music ? ", music" : ", rest") +
                (Tempo.Playing ? "" : " (no deck playing)") + ", activity " + Tempo.Activity.ToString("F2") + ", energy " + Tempo.Energy.ToString("F2") + ", changes " + Tempo.Step);
        }
        /// For the probe: one line of the state now.
        internal static string Census() => Mode + "|" + Tempo.Bpm.ToString("F1") + "|" + (Tempo.Locked ? 1 : 0) + "|" + (Tempo.Music ? 1 : 0) + "|" + Tempo.Activity.ToString("F2") + "|" + Tempo.Energy.ToString("F2") + "|" + Tempo.Step + "|" + Moves.HueStep;
    }
}
