using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The New Year's sky, what is heard of it and what stays. Every shell over the estate is heard from its own place in the sky, wherever one stands and
    // looks; and when the last chord rings out the northern lights fly up from behind the tree, over everybody's heads and the hall, and stay for a minute.
    internal sealed partial class GreatTree
    {
        /// As loud against the piece as RED has heard and approved them (31 Dec, finale_sounds.py; measured for a guest between the tree and the far shore).
        const float ShotsRaised = 4.6f, LightsRaised = 1.1f; // (2.6 was 9 dB over the last chord and over full scale: proof game 2)
        List<SaluteCue> shots; SaluteSound.Ear hears; float heardUntil;
        void Shots()
        {
            var stage = GoodsStage.Instance; bool on = Fin > 0 && Fin < TreeFinale.Whole + 4 && stage && look != null;
            if (!on) { if (hears != null && heardUntil < TreeFinale.Whole - 1.5f) SaluteSound.HushRaised(); hears = null; return; }
            if (hears != null && Fin < heardUntil - 2) hears = null; shots ??= TreeSky.Sounds(look.Root.transform.position + Vector3.down * .42f); hears ??= new SaluteSound.Ear(); heardUntil = Fin; SaluteSound.Follow(stage, shots, null, hears, Fin, SaluteTime.Strength, ShotsRaised);
        }

        /// Its match burns before anybody sees it: the comet leaves the snow as the last chord has opened (42.5 s).
        const float LightsAt = 43.1f - SaluteLook.Fuse;
        VeilLook lights; SaluteSound.Ear lightsHeard; float lightsFrom, lightsSeen; bool lightsDone;
        void Lights(Vector3 eye)
        {
            if (Fin <= 0 && lights == null) { lightsDone = false; return; }
            if (lights == null)
            {
                if (lightsDone || Fin < LightsAt || Fin >= TreeFinale.Whole || !GoodsStage.Instance || !SaluteArt.Ready || SaluteTime.Strength <= .01f) return;
                if (waiting != null && waiting.Whole) lights = waiting; else { waiting?.Drop(); lights = NewLights(); } waiting = null; lightsHeard = new SaluteSound.Ear(); lightsDone = true;
            }
            // The room's second while the finale runs, one's own clock after it. Called off in the middle, they go with everything else.
            if (Fin > 0) { lightsFrom = Time.unscaledTime - (Fin - LightsAt); lightsSeen = Fin; } float since = Time.unscaledTime - lightsFrom;
            if (Fin <= 0 && lightsSeen < TreeFinale.Whole - 1.5f || since > lights.Seconds || since < 0 || SaluteTime.Strength <= .01f) { NoLights(); return; }
            bool shown = look.Root.activeSelf; if (lights.Root.activeSelf != shown) lights.Root.SetActive(shown); float share = SaluteTime.Share * SaluteTime.Strength; if (shown) lights.Draw(since, eye, Mathf.Max(.02f, share * (.3f + .7f * look.Brake)));
            if (GoodsStage.Instance) SaluteSound.Follow(GoodsStage.Instance, lights, lightsHeard, since, SaluteTime.Strength, LightsRaised);
        }
        VeilLook NewLights() => new VeilLook(null, look.Root.transform.position + Vector3.down * .42f + TreeSky.Behind * 6 + TreeSky.Right * 3, 2027, CabaretPlugin.Origin + new Vector3(0, 0, -12));

        // What the finale needs besides its pictures (GreatTreeLook.Rehearse) and would else make in the middle of it, for the first time and at the last chord nearly all at
        // once: every shell's sound and the comet's read, the voices they speak with, the northern lights, which then wait here unseen. A small piece every third frame.
        IEnumerator ahead; GoodsStage aheadFor; VeilLook waiting; int aheadTurn;
        void Ahead()
        {
            var stage = GoodsStage.Instance; if (!stage || !SaluteArt.Ready) return;
            if (!ReferenceEquals(aheadFor, stage)) { waiting?.Drop(); waiting = null; aheadFor = stage; ahead = Pieces(stage); }
            if (ahead != null && ++aheadTurn % 3 == 0 && !ahead.MoveNext()) ahead = null;
        }
        IEnumerator Pieces(GoodsStage stage)
        {
            shots ??= TreeSky.Sounds(look.Root.transform.position + Vector3.down * .42f); var clips = new HashSet<string>(); foreach (var c in shots) clips.Add(c.Clip); yield return null;
            waiting = NewLights(); waiting.Root.SetActive(false); foreach (var c in waiting.Cues) clips.Add(c.Clip); foreach (var l in waiting.Loops) clips.Add(l.Clip); yield return null;
            waiting?.Weave(); yield return null; /* (a finale that came in between has taken them) */
            foreach (var name in clips) { stage.Clip(name); yield return null; }
            while (SaluteSound.Ahead(stage)) yield return null;
            Debug.Log("[Starlight Cabaret] The great tree has its sky ready: " + clips.Count + " sounds, the voices, the northern lights");
        }
        void NoLights() { lights?.Drop(); lights = null; if (lightsHeard != null) SaluteSound.Leave(lightsHeard); lightsHeard = null; }
        void Quiet() { if (hears != null || lights != null) SaluteSound.HushRaised(); hears = null; NoLights(); waiting?.Drop(); waiting = null; ahead = null; aheadFor = null; }
    }
}
