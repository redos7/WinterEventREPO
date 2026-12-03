using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace StarlightCabaret
{
    // The DJ's music: files from a folder next to the mod's settings (ogg, mp3, wav), played into the hall
    // through the same voice channel the DJ's microphone uses, at the music bitrate and without the speech
    // gate. One track at a time; the next one follows by itself. The DJ hears it too, quietly, from here:
    // nobody is sent their own voice back.
    internal static class DjDeck
    {
        internal sealed class Track { internal string Path, Title; internal float Seconds; }
        internal static readonly List<Track> Tracks = new List<Track>();
        internal static int Playing = -1;
        internal static string Status = "";
        static float scanned = -100, startedAt; static AudioClip clip; static Coroutine loading; static int loadingIndex = -1;
        internal static string Folder => Path.Combine(BepInEx.Paths.ConfigPath, "StarlightCabaret", "Music");
        internal static bool Busy => Playing >= 0 || loading != null;
        internal static float Position => Playing >= 0 ? Time.unscaledTime - startedAt : 0;
        internal static float Length => Playing >= 0 && clip ? clip.length : 0;

        internal static void Scan(bool now = false)
        {
            if (!now && Time.unscaledTime - scanned < 3) return;
            scanned = Time.unscaledTime;
            try
            {
                Directory.CreateDirectory(Folder);
                var files = Directory.GetFiles(Folder).Where(f => new[] { ".ogg", ".mp3", ".wav" }.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
                string current = Playing >= 0 && Playing < Tracks.Count ? Tracks[Playing].Path : null;
                if (files.SequenceEqual(Tracks.Select(t => t.Path))) return;
                var known = Tracks.ToDictionary(t => t.Path, t => t.Seconds);
                Tracks.Clear();
                foreach (var f in files) Tracks.Add(new Track { Path = f, Title = Path.GetFileNameWithoutExtension(f), Seconds = known.TryGetValue(f, out float s) ? s : 0 });
                Playing = current == null ? -1 : Tracks.FindIndex(t => t.Path == current);
            }
            catch (Exception e) { Status = "Папка с музыкой недоступна: " + e.GetType().Name; }
        }

        internal static void Play(int index)
        {
            var voice = NativeCabaretVoice.Current;
            if (!voice) { Status = "Голос ещё не подключён"; return; }
            if (index < 0 || index >= Tracks.Count) return;
            if (loading != null) { voice.StopCoroutine(loading); loading = null; }
            loadingIndex = index; loading = voice.StartCoroutine(Load(voice, index));
        }
        internal static void Next() { if (Tracks.Count > 0) Play(((Playing >= 0 ? Playing : loadingIndex) + 1 + Tracks.Count) % Tracks.Count); }

        static IEnumerator Load(NativeCabaretVoice voice, int index)
        {
            var track = Tracks[index]; Status = "Открываю: " + track.Title;
            string ext = Path.GetExtension(track.Path).ToLowerInvariant();
            var kind = ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".wav" ? AudioType.WAV : AudioType.MPEG;
            AudioClip loaded = null;
            using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(track.Path).AbsoluteUri, kind))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) { try { loaded = DownloadHandlerAudioClip.GetContent(request); } catch (Exception) { loaded = null; } }
            }
            loading = null; loadingIndex = -1;
            if (!loaded || loaded.length < .5f || !voice) { Status = "Не удалось открыть: " + track.Title; if (loaded) UnityEngine.Object.Destroy(loaded); yield break; }
            loaded.name = track.Title; track.Seconds = loaded.length;
            if (!voice.Music(loaded)) { Status = "Музыку можно включить только диджею за пультом"; UnityEngine.Object.Destroy(loaded); yield break; }
            Retire(clip);
            clip = loaded; Playing = index; startedAt = Time.unscaledTime; Status = "В эфире: " + track.Title;
        }

        // The recorder goes on reading a track for a frame or two after it is told to stop (it restarts on its own
        // next update), so a track is not destroyed under it: it is kept a couple of seconds and then let go.
        static readonly List<(AudioClip clip, float at)> retired = new List<(AudioClip, float)>();
        static void Retire(AudioClip old) { if (old) retired.Add((old, Time.unscaledTime + 2)); }

        /// Back to the microphone.
        internal static void Stop(string why = "")
        {
            var voice = NativeCabaretVoice.Current;
            if (loading != null && voice) voice.StopCoroutine(loading);
            loading = null; loadingIndex = -1;
            if (Playing < 0 && !clip) { if (why.Length > 0) Status = why; return; }
            Playing = -1; if (voice) voice.Music(null);
            Retire(clip); clip = null;
            Status = why;
        }

        /// Every frame from the voice connection: the next track when this one has ended; the music stops when
        /// the DJ leaves the desk or loses the role.
        internal static void Tick(bool atDesk)
        {
            for (int i = retired.Count - 1; i >= 0; i--) if (Time.unscaledTime >= retired[i].at) { if (retired[i].clip) UnityEngine.Object.Destroy(retired[i].clip); retired.RemoveAt(i); }
            if (!Busy) return;
            if (!atDesk) { Stop("Музыка остановлена: диджей отошёл от пульта"); return; }
            if (Playing >= 0 && clip && Time.unscaledTime - startedAt > clip.length + .25f) { if (Tracks.Count > 1) Next(); else Stop(); }
        }
    }
}
