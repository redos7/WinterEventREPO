using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace StarlightCabaret
{
    // The bar's music: soft, always there while one is in the bar, from behind the counter. The pieces in Bar/lounge-1.ogg to -3.ogg if the package has them, one after the other with a breath between; else the
    // record of our own (BarRecord). Everybody hears the same place in it, by the room's clock. As in a bar, not as from a file (2.37, owner): small loudspeakers in a wooden room (Source), duller with the way,
    // the room's own answer beside them, and a barman who keeps it down while people talk.
    internal static class BarMusic
    {
        /// (Small loudspeakers have no bass: .46 through them is about as loud as .30 of the whole file was.) How loud it is with the hall's door shut, and what is left of it when that stands open and the hall's own music comes in; what of it is heard in the hall through the open door.
        internal static float Level = .46f, Under = .21f; const float Trace = .35f, Fade = 1.5f, Breath = .8f;
        static readonly List<AudioClip> pieces = new(); static Task<float[]> pressing; static bool ours; static AudioSource source; static float ducked, still = 1, astray;
        /// What plays, and where in it (for the checks).
        internal static string Now => source && source.isPlaying && source.clip ? source.clip.name + " at " + source.time.ToString("F1") + " s, volume " + source.volume.ToString("F3") : "nothing";

        /// Asked for whenever the bar is raised and it is not there yet (whoever left while it was read asks again): files are written out beside the game's own thread and unpacked by Unity's; nobody waits for them.
        /// Each game writes files of its own name, straight to their place, and takes them away once they are unpacked: nothing is renamed (2.37 look 6: a rename left nothing behind, and nobody was told), and
        /// two games of one PC never read each other's. Whatever goes wrong is said in the log, piece by piece; the others play all the same.
        internal static IEnumerator Load()
        {
            if (pieces.Count > 0) yield break; string folder = Application.temporaryCachePath, mine = "-" + System.Diagnostics.Process.GetCurrentProcess().Id + "-" + ++asks + ".ogg"; var files = new string[3]; var told = new List<string>(); var found = new List<AudioClip>();
            var writing = Task.Run(() =>
            {
                try { Directory.CreateDirectory(folder); foreach (string old in Directory.GetFiles(folder, "starlight-lounge-*")) if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(old)).TotalMinutes > 15) try { File.Delete(old); } catch (Exception) { } } catch (Exception e) { told.Add("its folder: " + e.Message); }
                for (int k = 0; k < 3; k++)
                    try
                    {
                        using var from = BarLook.Open("lounge-" + (k + 1) + ".ogg"); if (from == null) { told.Add("piece " + (k + 1) + " is not in the package"); continue; } string to = Path.Combine(folder, "starlight-lounge-" + (k + 1) + mine);
                        using (var o = File.Create(to)) from.CopyTo(o); long whole = new FileInfo(to).Length; if (whole != from.Length) told.Add("piece " + (k + 1) + ": " + whole + " of " + from.Length + " bytes written"); else files[k] = to;
                    }
                    catch (Exception e) { told.Add("piece " + (k + 1) + " not written: " + e.GetType().Name + " " + e.Message); }
            });
            while (!writing.IsCompleted) yield return null; if (writing.IsFaulted) told.Add(writing.Exception.GetBaseException().Message);
            for (int k = 0; k < 3; k++)
            {
                if (files[k] == null) continue; AudioClip clip = null; string why = null;
                foreach (string address in new[] { new Uri(files[k]).AbsoluteUri, "file:///" + files[k].Replace('\\', '/') })
                {
                    using var request = UnityWebRequestMultimedia.GetAudioClip(address, AudioType.OGGVORBIS); ((DownloadHandlerAudioClip)request.downloadHandler).compressed = true; yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success) { why = request.result + " " + request.error + " (" + address + ")"; continue; }
                    try { clip = DownloadHandlerAudioClip.GetContent(request); } catch (Exception e) { why = e.GetType().Name + " " + e.Message; } if (clip && clip.length >= 5) { why = null; break; } why ??= clip ? "only " + clip.length.ToString("F1") + " s" : "no sound in it"; clip = null;
                }
                try { File.Delete(files[k]); } catch (Exception) { }
                if (!clip) { told.Add("piece " + (k + 1) + " not read: " + why); continue; } clip.name = "lounge-" + (k + 1); clip.hideFlags = HideFlags.HideAndDontSave; found.Add(clip);
            }
            foreach (string t in told) Debug.LogWarning("[Starlight Cabaret] The bar's music: " + t);
            if (pieces.Count > 0) { foreach (var c in found) UnityEngine.Object.Destroy(c); yield break; }
            if (found.Count > 0) { ours = false; pieces.AddRange(found); }
            else { ours = true; pressing = Task.Run(BarRecord.Make); while (!pressing.IsCompleted) yield return null; if (pressing.IsFaulted) yield break; var s = pressing.Result; pressing = null; var record = AudioClip.Create("The bar's record", s.Length, 1, BarRecord.Rate, false); record.SetData(s, 0); record.hideFlags = HideFlags.HideAndDontSave; pieces.Add(record); }
            float all = 0; foreach (var p in pieces) all += p.length; Debug.Log("[Starlight Cabaret] The bar's music: " + pieces.Count + (ours ? " record of our own, " : " pieces, ") + all.ToString("F0") + " s");
        }
        static int asks;
        static AudioSource Voice(Bar bar, string name, Vector3 at, int priority) { var o = new GameObject(name); o.transform.SetParent(bar.transform, false); o.transform.localPosition = at; var s = o.AddMapSound(); s.spatialBlend = 1; s.dopplerLevel = 0; s.volume = 0; s.loop = false; s.priority = priority; s.maxDistance = 16; s.rolloffMode = AudioRolloffMode.Custom; return s; }
        static AudioSource Source(Bar bar)
        {
            if (source) return source; var p = Bar.Plan; source = Voice(bar, "Bar sound music", new Vector3(p.N("back", "mirror", "x") + .17f, 1.5f, p.N("room", "z", 1) - .6f), 60); source.minDistance = 1;
            // Full up to two and a half metres, by the hearth (nine) some nine decibels less, gone at sixteen; wide near by, so that it does not leap from ear to ear when one turns on a stool.
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0, 1, 0, 0), new Keyframe(2.5f / 16, 1, 0, 0), new Keyframe(5 / 16f, .68f, -1.7f, -1.7f), new Keyframe(9 / 16f, .355f, -.95f, -.95f), new Keyframe(1, 0, -.4f, 0)));
            source.SetCustomCurve(AudioSourceCurveType.Spread, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(2 / 16f, .20f), new Keyframe(5 / 16f, .15f), new Keyframe(1, .08f)));
            // Two small loudspeakers on the shelf: no real bass, a little swelling where it ends; the top goes with the way (Tick).
            var low = source.gameObject.AddComponent<AudioHighPassFilter>(); low.cutoffFrequency = 170; low.highpassResonanceQ = 1.25f; top = source.gameObject.AddComponent<AudioLowPassFilter>(); top.cutoffFrequency = cut = 9000;
            // What the wooden room makes of it: the same piece at the same moment, only its echo, from all round, as loud by the hearth as at the counter: there it is as much as the loudspeakers' own, here far less.
            // (The game's mixer has one reverberation more on everything, short and faint in here: HallAcoustics.Taproom.)
            air = Voice(bar, "Bar sound music, the room", new Vector3((p.N("room", "x", 0) + p.N("room", "x", 1)) / 2, 2, (p.N("room", "z", 0) + p.N("room", "z", 1)) / 2), 90); air.spatialBlend = .35f; air.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1)); air.spread = 180;
            var under = air.gameObject.AddComponent<AudioHighPassFilter>(); under.cutoffFrequency = 190; var dull = air.gameObject.AddComponent<AudioLowPassFilter>(); dull.cutoffFrequency = 3800;
            var room = air.gameObject.AddComponent<AudioReverbFilter>(); room.reverbPreset = AudioReverbPreset.User; room.dryLevel = -10000; room.room = 0; room.roomHF = -1300; room.roomLF = 0; room.decayTime = .92f; room.decayHFRatio = .5f; room.reflectionsLevel = -500; room.reflectionsDelay = .015f; room.reverbLevel = -200; room.reverbDelay = .012f; room.hfReference = 3000; room.lfReference = 250; room.diffusion = 100; room.density = 100; return source;
        }
        static AudioSource air; static AudioLowPassFilter top; static float cut, near, talked, asked; static bool talk;
        /// How much of the room there is beside the loudspeakers; how far they step back when somebody close by speaks.
        internal static float Room = .42f, Back = .75f;
        /// For the checks: how many samples the two stand apart at the most since they began, and how often they had to be brought together again.
        internal static int Apart { get; private set; } internal static int Joined { get; private set; } static float parted;
        internal static string Sounds => Now + ", room " + (air ? air.volume.ToString("F3") : "-") + ", top " + cut.ToString("F0") + " Hz, apart " + Apart + " samples, joined " + Joined + ", steps back " + near.ToString("F2");
        static void Begin(AudioClip clip, float t)
        {
            int at = Mathf.Clamp((int)(t * clip.frequency), 0, clip.samples - 1); double when = AudioSettings.dspTime + .08; Apart = 0; parted = 0;
            void One(AudioSource a) { a.Stop(); a.clip = clip; a.loop = ours; a.volume = 0; a.timeSamples = at; a.PlayScheduled(when); a.timeSamples = at; } One(source); One(air);
        }
        /// Whoever speaks within three metres (not oneself), asked ten times a second.
        static bool Talk(Vector3 eye)
        {
            if (Time.unscaledTime < asked) return talk; asked = Time.unscaledTime + .1f; talk = false; var voice = NativeCabaretVoice.Current; if (!voice || NativeCabaretClient.World?["players"] is not Newtonsoft.Json.Linq.JArray all) return false;
            for (int k = 0; k < all.Count && !talk; k++) { if (all[k]["position"] is not Newtonsoft.Json.Linq.JArray at || at.Count < 3) continue; float x = (float)at[0] - eye.x, z = (float)at[2] - eye.z; if (x * x + z * z > 9) continue; int actor = (int)all[k]["actor"]; talk = actor != CabaretNetwork.Actor && voice.LevelOf(actor) > .015f; } return talk;
        }
        /// How bright it still is after so many metres: air and people take the top.
        static float Bright(float far) => far < 2 ? 11000 : far < 5 ? Mathf.Lerp(11000, 6000, Mathf.Sqrt((far - 2) / 3)) : far < 9 ? Mathf.Lerp(6000, 4300, (far - 5) / 4) : Mathf.Lerp(4300, 3500, (far - 9) / 7);
        /// Every frame. `within`: one is in the bar; `open`: how far the hall's door stands open for the ear, `street` the other one; `eye`: where one is, in the estate's metres.
        internal static void Tick(Bar bar, bool within, float open, float street, Vector3 eye)
        {
            if (pieces.Count == 0) return; var s = Source(bar); float dt = Time.unscaledDeltaTime; ducked = Mathf.MoveTowards(ducked, HallMusic.Heard.Music ? open : 0, dt / .4f); still = Mathf.MoveTowards(still, GreatTree.Stills ? 0 : 1, dt / .7f);
            if (within && Talk(eye)) talked = Time.unscaledTime; near = Mathf.MoveTowards(near, within && Time.unscaledTime - talked < .5f ? 1 : 0, dt / (within && Time.unscaledTime - talked < .5f ? .3f : 1.2f));
            // (From outside only through a door that stands open, and only what is dull in it.)
            float door = eye.x > Bar.Plan.N("room", "x", 1) ? street : open, want = Mathf.Lerp(Level, Under, ducked) * still * Mathf.Lerp(1, Back, near) * (within ? 1 : Trace * door), whole01 = within ? Room : 0;
            float bright = within ? Bright((eye - s.transform.localPosition).magnitude) : 1200; cut = Mathf.Lerp(cut, bright, 1 - Mathf.Exp(-dt * 6)); if (Mathf.Abs(top.cutoffFrequency - cut) > 20) top.cutoffFrequency = cut;
            if (want <= .0005f) { s.volume = Mathf.MoveTowards(s.volume, 0, dt * 1.2f); air.volume = Mathf.Min(air.volume, s.volume * Room); if (s.volume <= 0 && s.isPlaying) { s.Stop(); air.Stop(); } return; }
            // Where the room is in it: all pieces and the breaths between them, round and round. (Our own record closes on itself: no breath, no fade.)
            double whole = 0; foreach (var p in pieces) whole += p.length + (ours ? 0 : Breath); double at = NativeCabaretClient.Timestamp / 1000.0 % whole; if (at < 0) at += whole; int which = 0; while (which < pieces.Count - 1 && at >= pieces[which].length + Breath) at -= pieces[which++].length + Breath; var now = pieces[which]; float t = (float)at;
            if (!ours) { if (t >= now.length - .06f) { if (s.isPlaying) { s.Stop(); air.Stop(); } s.volume = air.volume = 0; return; } want *= Mathf.Clamp01(Mathf.Min(t, now.length - t) / Fade); }
            if (s.clip != now || !s.isPlaying) { Begin(now, t); astray = 0; }
            else { float off = Mathf.Abs(s.time - t); if (ours) off = Mathf.Min(off, now.length - off); if (off < .25f) astray = 0; else if ((astray += dt) > 1.2f) { Begin(now, t); astray = 0; } }
            // The two stay together: the room's echo hides some hundredths of a second, not more.
            int apart = air.isPlaying && s.isPlaying ? Mathf.Abs(s.timeSamples - air.timeSamples) : 0; if (ours) apart = Mathf.Min(apart, Mathf.Abs(now.samples - apart)); if (apart > 1100) { if ((parted += dt) > .4f) { air.timeSamples = s.timeSamples; Joined++; parted = 0; } } else parted = 0; if (parted > .2f) Apart = Mathf.Max(Apart, apart); if (!air.isPlaying && s.isPlaying) { air.clip = now; air.loop = ours; air.Play(); air.timeSamples = s.timeSamples; Joined++; }
            s.volume = Mathf.MoveTowards(s.volume, want, dt * .9f); air.volume = Mathf.MoveTowards(air.volume, want * whole01, dt * .4f);
        }
    }
}
