using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The work tune grows out of the blows: first a drum, then bass, melody and bells, for as long as somebody keeps digging; left
    // alone it falls asleep again. Everybody hears the blows of everybody, so it grows for all of them alike. Four layers of the
    // same eight bars for each depth, 100 beats a minute (Authoring/prison/dig_tune.py).
    internal sealed partial class Prison
    {
        const float Beat = .6f, Whole = 19.2f;
        static readonly string[] Layers = { "drum", "bass", "melody", "bells" };
        /// How lively the work must be for each layer, and how loud it is then.
        static readonly float[] From = { .16f, .34f, .56f, .82f }, Loud = { .50f, .46f, .40f, .30f };
        readonly AudioSource[,] band = new AudioSource[Depths, 4]; readonly float[,] bandAt = new float[Depths, 4];
        readonly bool[] bandAsked = new bool[Depths];
        /// While a horn or a bell of the mine sounds the whole band steps back, it does not stop.
        float aside = 1, asideUntil = -9;
        void StepAside(float seconds) => asideUntil = Mathf.Max(asideUntil, Time.time + seconds);
        bool TuneAwake => playing >= 0 && lively >= From[0];
        float lively; double downbeat = -1; int playing = -1;

        /// A blow was struck, by whoever.
        void Worked(bool full, int streak) => lively = Mathf.Min(1.12f, lively + (full ? .072f : .035f) + .008f * Mathf.Min(streak, 8));
        IEnumerator FetchBand(int depth)
        {
            bandAsked[depth] = true;
            for (int k = 0; k < 4; k++)
            {
                string name = "prison-tune" + depth + "-" + Layers[k]; if (!Have(name)) continue;
                var clip = Recording(name); if (!clip) continue;
                var s = new GameObject("Work tune " + depth + " " + Layers[k]).AddMapSound(MapBus.Music); s.transform.SetParent(place, false);
                s.clip = clip; s.loop = true; s.volume = 0; s.spatialBlend = 0; s.playOnAwake = false; s.priority = 40; band[depth, k] = s;
                yield return null;
            }
        }
        void Tuning(float dt)
        {
            // Two minutes of steady work alone keep it all awake; ten seconds of rest let it nod off.
            lively = Mathf.MoveTowards(lively, 0, dt * (.030f + .020f * lively));
            int want = deep[3]; aside = Mathf.MoveTowards(aside, Time.time < asideUntil ? .22f : 1, dt * (Time.time < asideUntil ? 9 : 1.6f));
            // While the heart stands open it alone is heard.
            if (Time.time < hushed) { lively = 0; for (int d = 0; d < Depths; d++) for (int k = 0; k < 4; k++) if (band[d, k]) band[d, k].volume = (bandAt[d, k] = Mathf.MoveTowards(bandAt[d, k], 0, dt * 1.6f)) * aside; return; }
            if (lively > .08f && !bandAsked[want]) StartCoroutine(FetchBand(want));
            double now = AudioSettings.dspTime;
            if (band[want, 0] == null) { if (playing < 0) return; want = playing; }
            // All layers of a depth begin together on a beat; a new depth takes over on a bar of the old one.
            if (playing != want && lively > From[0])
            {
                if (downbeat < 0) downbeat = now + .12;
                double bar = Beat * 4, at = downbeat + System.Math.Ceiling((now + .1 - downbeat) / bar) * bar, into = (at - downbeat) % Whole;
                for (int k = 0; k < 4; k++) if (band[want, k]) { var s = band[want, k]; s.Stop(); s.timeSamples = Mathf.Min(s.clip.samples - 1, (int)(into * s.clip.frequency + .5)); s.volume = bandAt[want, k] = 0; s.PlayScheduled(at); }
                playing = want;
            }
            bool any = false;
            for (int d = 0; d < Depths; d++) for (int k = 0; k < 4; k++)
            {
                var s = band[d, k]; if (!s) continue;
                float to = d == playing ? Loud[k] * Mathf.SmoothStep(0, 1, (lively - From[k]) / .14f) : 0;
                float had = bandAt[d, k]; bandAt[d, k] = had = Mathf.MoveTowards(had, to, dt * (to > had ? .30f : d == playing ? .09f : .35f)); s.volume = had * Dip * aside;
                if (d != playing && had <= 0 && s.isPlaying) s.Stop();
                any |= had > .002f;
            }
            if (!any && lively < From[0] * .5f && playing >= 0) Silence();
        }
        void Silence()
        {
            for (int d = 0; d < Depths; d++) for (int k = 0; k < 4; k++) if (band[d, k]) { band[d, k].Stop(); band[d, k].volume = bandAt[d, k] = 0; }
            playing = -1; downbeat = -1;
        }
        /// The ring over a blow waits for the next sixteenth of the tune, never the blow itself (seconds, below .15).
        float ToTheBeat()
        {
            if (playing < 0 || lively < From[0]) return 0;
            double sixteenth = Beat / 4, into = (AudioSettings.dspTime - downbeat) % sixteenth; if (into < 0) into += sixteenth;
            return into < .03 ? 0 : (float)(sixteenth - into);
        }
    }
}
