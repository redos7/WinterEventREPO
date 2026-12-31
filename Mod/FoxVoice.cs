using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    /// What one hears of her: paws, the bell, a sneeze, yips, her song far off. All from the room's clock and the plan.
    internal sealed class FoxVoice
    {
        readonly AudioSource throat, near; readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); long plan; float beat, ring; int paws;
        internal FoxVoice(Transform root)
        {
            AudioSource Make(string name, float least, float most) { var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(0, .5f, .3f); var s = go.AddMapSound(); s.playOnAwake = false; s.spatialBlend = 1; s.dopplerLevel = 0; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = least; s.maxDistance = most; return s; }
            throat = Make("Fox voice", 2.2f, 46); near = Make("Fox steps", 1.1f, 9);
        }
        AudioClip Clip(string name) { if (clips.TryGetValue(name, out var c) && c) return c; return clips[name] = CabaretPlugin.Active?.Foley?.WinterCue(name); }
        void Say(string name, float gain, float pitch = 1) { var c = Clip(name); if (!c || !throat.isActiveAndEnabled) return; throat.pitch = pitch; throat.PlayOneShot(c, gain); }
        void Near(string name, float gain, float pitch = 1) { var c = Clip(name); if (!c || !near.isActiveAndEnabled) return; near.pitch = pitch; near.PlayOneShot(c, gain); }
        internal void Hush() { if (throat) throat.Stop(); if (near) near.Stop(); }

        internal void Step(Fox fox, float far, float dt)
        {
            var p = fox.Plan; float t = fox.Age, room = fox.Room; if (plan != p.Id) { plan = p.Id; beat = -.001f; if (t > .5f) beat = t; } bool Cross(float at) => beat < at && t >= at; float v = .93f + .14f * p.Beat;
            switch (p.Act)
            {
                case "hop": if (Cross(.03f)) Say("fox-yip", .55f, 1.12f * v); break;
                case "bow": if (Cross(.45f)) Say("fox-yip", .42f, 1.05f * v); if (Cross(1.0f) && p.Beat > .45f) Say("fox-chatter", .38f, v); break;
                case "out": if (Cross(1.84f)) Say("fox-sneeze", .55f, v); break;
                case "sing": for (int i = 0; i < 3; i++) { float at = 1.12f; for (int k = 0; k < i; k++) at += .55f + .28f * k + .62f + .2f * p.Beat; if (Cross(at)) Say("fox-song-" + (i + 1), .8f, v); } break;
                case "sniff": if (Cross(.6f) || Cross(1.5f)) Near("fox-sniff", .5f, v); break;
                case "listen": break;
                case "yawn": case "stretch": if (Cross(.55f)) Say("fox-yawn", .32f, v); break;
                case "pet": if (Cross(.7f)) Say("fox-murmur", .34f, v); break;
                case "eat": if (Cross(.35f)) Near("fox-chew", .55f, v); break;
                case "dig": case "bury": if (Mathf.Repeat(t, .30f) < dt && t > .4f && t < p.Seconds - .4f) Near("snow-0" + (1 + (int)(room * 7) % 6), .20f, 1.5f * v); break;
                case "dive": if (Cross(.02f)) { Near("snow-02", .75f, .8f); Near("snow-05", .6f, .7f); } break;
                case "run": if (Cross(p.Turn + .5f) && fox.Rig.Cheeky > .5f && fox.Mouth != 0) Say("fox-chatter", .30f, 1.1f * v); break;
                case "shake": if (Cross(.12f)) Near("fox-shake", .5f, v); break;
            }
            if (p.Way != null && far < 9) for (int i = 0; i < 4; i++) if (Mathf.Abs(fox.Rig.Fell[i] - room) < dt * .75f + .001f && (p.Act != "trot" || i < 2)) Near(++paws % 2 == 0 ? "stall-cat-snow1" : "stall-cat-snow2", p.Act == "stalk" || p.Act == "slink" ? .07f : p.Act == "run" || p.Act == "bound" ? .30f : .16f, (.82f + .05f * (paws % 5)) * v);
            // The bell speaks when it is thrown about, and hardly at all when she creeps.
            ring -= dt; float swing = fox.Coat.Body.BellSwing; if (ring <= 0 && swing > 4.5f && far < 9) { ring = Mathf.Lerp(.42f, .13f, Mathf.InverseLerp(4.5f, 13, swing)); Near("stall-cat-charm", Mathf.Lerp(.04f, .17f, Mathf.InverseLerp(4.5f, 14, swing)), 1.18f + .07f * Mathf.Sin(room * 9)); }
            beat = t;
        }
    }
}
