using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // What one hears in the bar: the fire, the boiler, now and then ice and glass, the doors with their little bell, wind for as long as the street door stands open. Voices and steps are the
    // room's own affair (HallAcoustics), the hall's music comes through the passage's door (StagePA.Estate), the bar's own is BarMusic's. Everything by the room's clock, so that all hear the same clink.
    internal static class BarSound
    {
        sealed class Set { internal Bar Of; internal AudioSource Fire, Boiler, Glass, HallDoor, Street, HallCreak, StreetCreak, Wind; internal int Clink = -1; internal float Rung; }
        static Set set; static readonly Dictionary<string, AudioClip> clips = new();
        static AudioClip Clip(string name) { if (clips.TryGetValue(name, out var c) && c) return c; try { using var file = typeof(BarSound).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav") ?? throw new System.IO.FileNotFoundException(name); using var reader = new System.IO.BinaryReader(file, System.Text.Encoding.UTF8); c = EventFoley.ReadPcm(reader, name); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Bar sound " + name + ": " + e.Message); c = null; } return clips[name] = c; }
        static AudioSource Voice(Bar bar, string name, Vector3 at, float near, float far, string loop = null) { var o = new GameObject("Bar sound " + name); o.transform.SetParent(bar.transform, false); o.transform.localPosition = at; var s = o.AddMapSound(); s.spatialBlend = 1; s.dopplerLevel = 0; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = near; s.maxDistance = far; if (loop != null) { s.clip = Clip(loop); s.loop = true; s.volume = 0; } return s; }
        static Set For(Bar bar)
        {
            if (set != null && set.Of == bar) return set; var p = Bar.Plan; float hx = p.N("hearth", "x"), s0 = p.N("room", "z", 0), x0 = p.N("room", "x", 0), x1 = p.N("room", "x", 1); float zp = (p.N("passage", "z", 0) + p.N("passage", "z", 1)) / 2, zs = (p.N("street", "z", 0) + p.N("street", "z", 1)) / 2; set = new Set { Of = bar };
            set.Fire = Voice(bar, "fire", new Vector3(hx, .4f, s0 + .4f), 1.2f, 9, "fire_hearth_loop"); set.Boiler = Voice(bar, "boiler", new Vector3(9.7f, 1.3f, 3.5f), 1, 8); set.Glass = Voice(bar, "glass", new Vector3(12.3f, 1.2f, 2.2f), 1.5f, 10); set.HallDoor = Voice(bar, "hall door", new Vector3(x0, 1.2f, zp), 1.5f, 9); set.Street = Voice(bar, "street door", new Vector3(x1, 1.6f, zs), 1.5f, 11); set.HallCreak = Voice(bar, "hall door creaks", new Vector3(x0, 1.4f, zp), 1.5f, 9); set.StreetCreak = Voice(bar, "street door creaks", new Vector3(x1, 1.4f, zs), 1.5f, 11); set.HallCreak.volume = set.StreetCreak.volume = 0; set.Wind = Voice(bar, "wind", new Vector3(x1 + .3f, 1.4f, zs), 1.5f, 9, "places-wind-boards"); return set;
        }
        /// One of the two doors, by how it moves: it creaks as fast as it swings, thumps softly when the wings pass each other shut, knocks at the end of their way; the street door rings its little bell when it
        /// leaves its rest. `was` and `now`: how far it stands open; the others in radians a second.
        internal static void Door(Bar bar, bool street, float was, float now, float fast, float passed, float knocked)
        {
            if (was == 0 && now == 0 && fast == 0) return; var q = For(bar); var at = street ? q.Street : q.HallDoor; var creak = street ? q.StreetCreak : q.HallCreak;
            void Play(string name, float loud, float pitch) { var c = Clip(name); if (!c || !at || loud < .01f) return; at.pitch = pitch; at.PlayOneShot(c, loud); }
            if (street && was < .03f && now >= .03f && Time.unscaledTime > q.Rung) { q.Rung = Time.unscaledTime + 2.5f; Play("stall-bell-ring", .42f, 1.12f); }
            if (passed > .35f) Play("foley-thud", Mathf.Min(.30f, passed * .085f), street ? .85f : 1.05f); if (knocked > .6f) Play("foley-knock", Mathf.Min(.34f, knocked * .07f), street ? .8f : .95f);
            if (!creak) return; float want = Mathf.Clamp01((fast - .25f) / 3) * (street ? .30f : .22f); creak.volume = Mathf.MoveTowards(creak.volume, want, Time.unscaledDeltaTime * 3); creak.pitch = Mathf.Lerp(creak.pitch, .85f + .5f * Mathf.Clamp01(fast / 4), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8));
            if (want > .01f && !creak.isPlaying) { creak.clip = Clip(street ? "places-door-creak-2" : "places-door-creak-1"); if (creak.clip) { creak.time = 0; creak.Play(); } } else if (want <= 0 && creak.volume <= .002f && creak.isPlaying) creak.Stop();
        }
        internal static void Tick(Bar bar, Vector3 eye, float time, float steam)
        {
            var q = For(bar); bool within = Bar.Within(eye); float dt = Time.unscaledDeltaTime; void Hold(AudioSource s, float want) { s.volume = Mathf.MoveTowards(s.volume, want, dt * 1.6f); if (want > 0 && !s.isPlaying && s.clip) s.Play(); else if (want <= 0 && s.volume <= 0 && s.isPlaying) s.Stop(); }
            Hold(q.Fire, within ? .55f : 0);
            BarMusic.Tick(bar, within, bar.HallHeard, bar.StreetOpen, eye);
            Hold(q.Wind, bar.StreetOpen * .6f); if (!within) return;
            // A clink of ice or glass from behind the counter, about every nine seconds, by the clock's own numbers.
            int k = (int)(time / 3); if (k == q.Clink) return; bool first = q.Clink < 0; q.Clink = k; if (first) return; uint h = (uint)k * 2654435761u; h ^= h >> 15; if (h % 3 != 0) return; string[] names = { "ice-01", "ice-02", "ice-03", "ice-04", "ice-05", "ice-06", "stall-lid-clink" }; var c = Clip(names[h / 3 % (uint)names.Length]); if (c) { q.Glass.transform.localPosition = new Vector3(10.4f + h / 21 % 40 * .1f, 1.1f, 2.2f); q.Glass.pitch = .92f + h / 77 % 20 * .01f; q.Glass.PlayOneShot(c, .16f); }
        }
    }
}
