using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StarlightCabaret
{
    // After the count: forty-seven seconds in which the whole estate changes. One timetable for light (GreatTree.cginc has the same numbers), sound
    // (Authoring/GreatTree/finale_sounds.py), sparks and fire; all of it is worked out from the room's seconds, so that everybody sees and hears the same
    // and a late comer the rest of it. Black and silence; the blow, and a ring of light that races over the snow and brings the yard's lamps back; three comets
    // that light the tree tier by tier; half a breath of nothing; the star; four pictures to four times a tune, the sky full of fire; a last chord.
    internal static class TreeFinale
    {
        internal const float Blow = 1.0f, Rise = 1.3f, Top = 9.8f, Star = 10.35f, Music = 12.4f, Beat = .47f, Part = 16 * Beat, Last = Music + 4 * Part, Whole = 47, /* how far a wave gets, and how it slows down on its way */ WaveReach = 31, WaveSlow = 2.6f;
        internal static float Pulse(float t) => t < Music || t > Last ? 0 : Mathf.Exp(-Mathf.Repeat((t - Music) / Beat, 1) * 3);
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        static float Span(float a, float b, float x) => Ease((x - a) / (b - a));
        /// When the light races out over the yard, and how strong.
        static readonly (float At, float Power)[] rings = { (Blow, 1.9f), (Star, 1.5f), (Music + Part, .8f), (Music + 2 * Part, .9f), (Music + 3 * Part, 1.1f), (Last, 1.8f) };
        internal static (float Age, float Power) RingAt(float t) { var best = (-1f, 0f); foreach (var r in rings) if (t >= r.At && t < r.At + 7.5f) best = (t - r.At, r.Power); return best; }
        /// The two waves that run now: x age and y strength of the newest, z and w of the one before it.
        internal static Vector4 WavesAt(float t) { var w = new Vector4(-1, 0, -1, 0); foreach (var r in rings) if (t >= r.At && t < r.At + 7.5f) w = new Vector4(t - r.At, r.Power, w.x, w.y); return w; }
        internal static Vector4 Fountains(float t) { /* (they do not breathe with the beat: a real fountain burns evenly) */ const float beat = .94f; float end = 1 - Span(Last + .4f, Last + 2.4f, t), one = Span(Music - .3f, Music + .9f, t) * end * beat, two = Span(Music + Part - .3f, Music + Part + .9f, t) * end * beat; float grown = Mathf.Lerp(.48f, 1, Span(Music + 2 * Part - .5f, Music + 2 * Part + 1.5f, t) * .5f + .5f * Span(Music + 3 * Part - .5f, Music + 3 * Part + 1.5f, t)); return new Vector4(one * grown, one * grown, two * grown, two * grown); }
        internal static float StarFlash(float t) => t < Star ? 0 : .8f * Burst(t) + .12f * Pulse(t);
        /// The lamp in the star grows, at its waking and with the last chord: up within a second and a half, back over three.
        static float Swell(float x) => Ease(x / .9f) * (1 - Ease((x - 1.5f) / 3));
        internal static float Burst(float t) => t < Star ? 0 : t < Last ? Swell(t - Star) : .85f * Swell(t - Last);
        /// Lamps and garlands of the yard: black after the count, then they wake where the wave has passed, each with a small delay of its own, for a moment brighter
        /// than before; those beyond its reach follow at once.
        internal static float Yard(float t, float far, float own = 0) { if (t <= 0 || t > 12) return 1; float since = t - Blow - Mathf.Min(2.2f, -WaveSlow * Mathf.Log(Mathf.Max(.015f, 1 - far / WaveReach))) - .45f * own; return since < 0 ? 0 : 1 + .9f * Mathf.Exp(-since * 1.8f); }
        // ---- the small show, forty seconds every ten minutes (sound: tree_show): two of the fountains, the waterfall, three of the pictures
        internal const float ShowEvery = 600, ShowWhole = 40, ShowStar = 3.4f, ShowEnd = 28.56f;
        internal static Vector4 ShowFountains(float t) { float k = Span(5.6f, 7, t) * (1 - Span(ShowEnd + .4f, ShowEnd + 2.4f, t)) * .74f; return new Vector4(k, k, 0, 0); }
        internal static float ShowFlash(float t) => (t > ShowStar ? .9f * Mathf.Exp(-(t - ShowStar) * 1.1f) : 0) + (t > ShowEnd ? 1.1f * Mathf.Exp(-(t - ShowEnd) * .9f) : 0);
        internal static Color Hue(Color c, float least) { float most = Mathf.Max(c.r, Mathf.Max(c.g, c.b), .0001f); return c * Mathf.Min(1.6f, Mathf.Max(least, most) / most); }
    }

    /// The sky over the estate, a display with a score (the shells' flight and light are the guests' fireworks'): low fans on the bar's first
    /// beats; always the same shell left and right, in the family of tones the tree has at that moment: ruby and gold, the blue night, gold alone, then a family to a bar; with the last
    /// chord one great golden crown that hangs until the music has ended. Everything opens beside or behind the tree, seen from the pond, never on it. Every
    /// shell is heard from where it is (Sounds; the voices: finale_sounds.shell); the piece steps back under each.
    internal sealed class TreeSky : SaluteLook
    {
        internal override float Seconds => TreeFinale.Whole + 6;
        // (seconds, kind, metres to the right as seen from the pond, up, behind the tree, colour, the colour it turns to or its heart's, size; a fan's number, half its spread, its lean)
        static readonly (float At, string Kind, float X, float Y, float Z, string A, string B, float Size, int Many, float Wide, float Lean)[] score =
        {
            (10.35f, "fan", -9f, 0.4f, 5f, "gold", "gold", 0.933f, 7, 0.5f, 0f), (10.35f, "fan", 9f, 0.4f, 5f, "gold", "gold", 0.933f, 7, 0.5f, 0f), (12.4f, "fan", -10f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (12.4f, "fan", 10f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f),
            (13.34f, "ball", -17f, 16f, 9f, "gold", "champagne", 0.62f, 0, 0f, 0f), (13.34f, "ball", 17f, 16f, 9f, "gold", "champagne", 0.62f, 0, 0f, 0f), (14.28f, "fan", -15f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (14.28f, "fan", 15f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f),
            (15.22f, "flower", -12f, 20f, 9f, "ruby", "gold", 0.7f, 0, 0f, 0f), (15.22f, "flower", 12f, 20f, 9f, "ruby", "gold", 0.7f, 0, 0f, 0f), (16.16f, "ball", -21f, 18f, 9f, "champagne", "gold", 0.66f, 0, 0f, 0f), (16.16f, "ball", 21f, 18f, 9f, "champagne", "gold", 0.66f, 0, 0f, 0f),
            (17.1f, "fan", -10f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (17.1f, "fan", 10f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (17.335f, "flower", -23f, 16f, 9f, "gold", "champagne", 0.66f, 0, 0f, 0f), (17.335f, "flower", 23f, 16f, 9f, "gold", "champagne", 0.66f, 0, 0f, 0f),
            (18.04f, "double", -14f, 21f, 9f, "ruby", "gold", 0.82f, 0, 0f, 0f), (18.04f, "double", 14f, 21f, 9f, "ruby", "gold", 0.82f, 0, 0f, 0f), (19.92f, "flower", -14f, 20f, 9f, "sapphire", "ice", 0.88f, 0, 0f, 0f), (19.92f, "flower", 14f, 20f, 9f, "sapphire", "ice", 0.88f, 0, 0f, 0f),
            (20.86f, "ball", -22f, 16f, 9f, "ice", "pearl", 0.66f, 0, 0f, 0f), (20.86f, "ball", 22f, 16f, 9f, "ice", "pearl", 0.66f, 0, 0f, 0f), (21.8f, "fan", -11f, 0.4f, 5f, "ice", "gold", 1f, 5, 0.55f, 0f), (21.8f, "fan", 11f, 0.4f, 5f, "ice", "gold", 1f, 5, 0.55f, 0f),
            (22.27f, "ball", -10f, 24f, 14f, "pearl", "ice", 0.58f, 0, 0f, 0f), (22.27f, "ball", 10f, 24f, 14f, "pearl", "ice", 0.58f, 0, 0f, 0f), (22.975f, "double", -19f, 20f, 9f, "violet", "ice", 0.88f, 0, 0f, 0f), (22.975f, "double", 19f, 20f, 9f, "violet", "ice", 0.88f, 0, 0f, 0f),
            (24.15f, "flower", -13f, 22f, 12f, "ice", "sapphire", 0.86f, 0, 0f, 0f), (24.15f, "flower", 13f, 22f, 12f, "ice", "sapphire", 0.86f, 0, 0f, 0f), (25.09f, "ball", -23f, 17f, 9f, "pearl", "ice", 0.62f, 0, 0f, 0f), (25.09f, "ball", 23f, 17f, 9f, "pearl", "ice", 0.62f, 0, 0f, 0f),
            (25.56f, "fan", -11f, 0.4f, 5f, "ice", "gold", 1f, 5, 0.55f, 0f), (25.56f, "fan", 11f, 0.4f, 5f, "ice", "gold", 1f, 5, 0.55f, 0f), (25.795f, "double", -15f, 21f, 9f, "sapphire", "pearl", 0.92f, 0, 0f, 0f), (25.795f, "double", 15f, 21f, 9f, "sapphire", "pearl", 0.92f, 0, 0f, 0f),
            (26.5f, "ball", -8f, 26f, 15f, "violet", "ice", 0.62f, 0, 0f, 0f), (26.5f, "ball", 8f, 26f, 15f, "violet", "ice", 0.62f, 0, 0f, 0f), (27.44f, "willow", -15f, 21f, 9f, "gold", "amber", 1.05f, 0, 0f, 0f), (27.44f, "willow", 15f, 21f, 9f, "gold", "amber", 1.05f, 0, 0f, 0f),
            (28.85f, "ball", -24f, 17f, 9f, "champagne", "gold", 0.55f, 0, 0f, 0f), (28.85f, "ball", 24f, 17f, 9f, "champagne", "gold", 0.55f, 0, 0f, 0f), (30.26f, "ball", -9f, 26f, 15f, "champagne", "gold", 0.5f, 0, 0f, 0f), (30.26f, "ball", 9f, 26f, 15f, "champagne", "gold", 0.5f, 0, 0f, 0f),
            (31.2f, "willow", -21f, 18f, 9f, "gold", "amber", 1f, 0, 0f, 0f), (31.2f, "willow", 21f, 18f, 9f, "gold", "amber", 1f, 0, 0f, 0f), (32.14f, "willow", 0f, 28f, 17f, "champagne", "gold", 0.85f, 0, 0f, 0f), (33.08f, "flower", -12f, 22f, 12f, "champagne", "gold", 0.72f, 0, 0f, 0f),
            (33.08f, "flower", 12f, 22f, 12f, "champagne", "gold", 0.72f, 0, 0f, 0f), (34.02f, "fan", 0f, 0.4f, 5f, "gold", "gold", 1.067f, 3, 0.2f, 0f), (34.16f, "fan", -8f, 0.4f, 5f, "gold", "gold", 1.067f, 3, 0.2f, 0f), (34.16f, "fan", 8f, 0.4f, 5f, "gold", "gold", 1.067f, 3, 0.2f, 0f),
            (34.3f, "fan", -16f, 0.4f, 5f, "gold", "gold", 1.067f, 3, 0.2f, 0f), (34.3f, "fan", 16f, 0.4f, 5f, "gold", "gold", 1.067f, 3, 0.2f, 0f), (34.96f, "double", -14f, 20f, 9f, "ruby", "gold", 0.95f, 0, 0f, 0f), (34.96f, "fan", -9f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f),
            (34.96f, "fan", 9f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (34.96f, "double", 14f, 20f, 9f, "ruby", "gold", 0.95f, 0, 0f, 0f), (35.665f, "flower", -22f, 17f, 9f, "gold", "champagne", 0.9f, 0, 0f, 0f), (35.665f, "flower", 22f, 17f, 9f, "gold", "champagne", 0.9f, 0, 0f, 0f),
            (36.37f, "ball", -10f, 25f, 14f, "ruby", "gold", 0.7f, 0, 0f, 0f), (36.37f, "ball", 10f, 25f, 14f, "ruby", "gold", 0.7f, 0, 0f, 0f), (36.84f, "flower", -16f, 21f, 9f, "sapphire", "ice", 1f, 0, 0f, 0f), (36.84f, "fan", -9f, 0.4f, 5f, "ice", "gold", 1f, 5, 0.55f, 0f),
            (36.84f, "fan", 9f, 0.4f, 5f, "ice", "gold", 1f, 5, 0.55f, 0f), (36.84f, "flower", 16f, 21f, 9f, "sapphire", "ice", 1f, 0, 0f, 0f), (37.31f, "double", -24f, 18f, 9f, "ice", "pearl", 0.92f, 0, 0f, 0f), (37.31f, "double", 24f, 18f, 9f, "ice", "pearl", 0.92f, 0, 0f, 0f),
            (37.78f, "flower", -9f, 26f, 15f, "pearl", "ice", 0.74f, 0, 0f, 0f), (37.78f, "flower", 9f, 26f, 15f, "pearl", "ice", 0.74f, 0, 0f, 0f), (38.25f, "ball", -19f, 24f, 13f, "sapphire", "ice", 0.8f, 0, 0f, 0f), (38.25f, "ball", 19f, 24f, 13f, "sapphire", "ice", 0.8f, 0, 0f, 0f),
            (38.72f, "double", -13f, 21f, 9f, "violet", "rose", 1f, 0, 0f, 0f), (38.72f, "fan", -9f, 0.4f, 5f, "champagne", "gold", 1f, 5, 0.55f, 0f), (38.72f, "fan", 9f, 0.4f, 5f, "champagne", "gold", 1f, 5, 0.55f, 0f), (38.72f, "double", 13f, 21f, 9f, "violet", "rose", 1f, 0, 0f, 0f),
            (39.19f, "flower", -23f, 17f, 9f, "rose", "champagne", 0.95f, 0, 0f, 0f), (39.19f, "flower", 23f, 17f, 9f, "rose", "champagne", 0.95f, 0, 0f, 0f), (39.542f, "ball", -9f, 26f, 15f, "champagne", "rose", 0.74f, 0, 0f, 0f), (39.542f, "ball", 9f, 26f, 15f, "champagne", "rose", 0.74f, 0, 0f, 0f),
            (39.895f, "flower", -18f, 24f, 13f, "violet", "rose", 0.92f, 0, 0f, 0f), (39.895f, "flower", 18f, 24f, 13f, "violet", "rose", 0.92f, 0, 0f, 0f), (40.248f, "ball", -26f, 20f, 9f, "rose", "champagne", 0.8f, 0, 0f, 0f), (40.248f, "ball", 26f, 20f, 9f, "rose", "champagne", 0.8f, 0, 0f, 0f),
            (40.6f, "flower", -15f, 21f, 9f, "gold", "champagne", 1f, 0, 0f, 0f), (40.6f, "fan", -9f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (40.6f, "fan", 9f, 0.4f, 5f, "gold", "gold", 1f, 5, 0.55f, 0f), (40.6f, "flower", 15f, 21f, 9f, "gold", "champagne", 1f, 0, 0f, 0f),
            (40.953f, "flower", -24f, 18f, 9f, "ruby", "gold", 0.98f, 0, 0f, 0f), (40.953f, "flower", 24f, 18f, 9f, "ruby", "gold", 0.98f, 0, 0f, 0f), (41.305f, "double", -10f, 26f, 15f, "champagne", "gold", 0.86f, 0, 0f, 0f), (41.305f, "double", 10f, 26f, 15f, "champagne", "gold", 0.86f, 0, 0f, 0f),
            (41.54f, "fan", 0f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.65f, "fan", -5f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.65f, "fan", 5f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.657f, "flower", -19f, 24f, 13f, "gold", "ruby", 0.92f, 0, 0f, 0f),
            (41.657f, "flower", 19f, 24f, 13f, "gold", "ruby", 0.92f, 0, 0f, 0f), (41.76f, "fan", -10f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.76f, "fan", 10f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.87f, "fan", -15f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f),
            (41.87f, "fan", 15f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.98f, "fan", -20f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (41.98f, "fan", 20f, 0.4f, 5f, "gold", "gold", 1.133f, 3, 0.16f, 0f), (42.48f, "fan", -15f, 0.4f, 5f, "gold", "gold", 1.133f, 7, 0.5f, 0f),
            (42.48f, "fan", -7f, 0.4f, 5f, "gold", "gold", 1.133f, 7, 0.5f, 0f), (42.48f, "crown", 0f, 25f, 18f, "gold", "amber", 1.55f, 0, 0f, 0f), (42.48f, "fan", 7f, 0.4f, 5f, "gold", "gold", 1.133f, 7, 0.5f, 0f), (42.48f, "fan", 15f, 0.4f, 5f, "gold", "gold", 1.133f, 7, 0.5f, 0f),
            (42.51f, "flower", -12f, 26f, 13f, "champagne", "gold", 1.02f, 0, 0f, 0f), (42.51f, "flower", 12f, 26f, 13f, "champagne", "gold", 1.02f, 0, 0f, 0f), (42.58f, "double", -20f, 21f, 10f, "ruby", "gold", 1.08f, 0, 0f, 0f), (42.58f, "double", 20f, 21f, 10f, "ruby", "gold", 1.08f, 0, 0f, 0f),
            (42.65f, "flower", -27f, 15.5f, 9f, "gold", "champagne", 1f, 0, 0f, 0f), (42.65f, "flower", 27f, 15.5f, 9f, "gold", "champagne", 1f, 0, 0f, 0f), (43.78f, "willow", -20f, 22f, 11f, "gold", "amber", 0.95f, 0, 0f, 0f), (43.78f, "willow", 20f, 22f, 11f, "gold", "amber", 0.95f, 0, 0f, 0f),
            (44.13f, "willow", -9f, 24f, 14f, "champagne", "gold", 0.85f, 0, 0f, 0f), (44.13f, "willow", 9f, 24f, 14f, "champagne", "gold", 0.85f, 0, 0f, 0f)
        };
        /// The tones of the tree's own pictures (GreatTree.cginc), a little brighter: the sky takes the family of the picture under it.
        static Color Tone(string n) => n switch { "gold" => new Color(1.22f, .50f, .088f), "champagne" => new Color(1.24f, .75f, .32f), "amber" => new Color(1.176f, 0.302f, 0.034f), "ruby" => new Color(1.03f, 0.028f, 0.05f), "rose" => new Color(1.03f, 0.224f, 0.291f), "pearl" => new Color(1.12f, 1.008f, 0.851f), "ice" => new Color(0.47f, 0.851f, 1.232f), "sapphire" => new Color(.030f, .14f, 1.02f), _ => new Color(.27f, .10f, .98f) };
        const float Climbs = 1.15f, Pond = -.26f;
        internal static readonly Vector3 Right = new Vector3(-Mathf.Sin(Pond), 0, Mathf.Cos(Pond)), Behind = new Vector3(-Mathf.Cos(Pond), 0, -Mathf.Sin(Pond));
        /// How loud each kind is against the others (finale_sounds.STRONG), and what that is measured by.
        static float Strong(string kind) => kind switch { "ball" => 1.02f, "flower" => 1.10f, "double" => 1.18f, "crown" => 1.45f, "fan" => .40f, _ => 1.25f }; internal const float Loudest = 1.75f;
        /// The rule for any firework (RED, 31 Dec): it is heard where it is. The tube's hiss climbs with its shell, the report comes from where that opens.
        internal static List<SaluteCue> Sounds(Vector3 foot)
        {
            var all = new List<SaluteCue>(); int n = 0; foreach (var b in score)
            {
                float luck = ++n * .137f % 1, q = luck * 2 - 1; var at = foot + Right * b.X + Vector3.up * b.Y + Behind * b.Z; if (b.Kind == "fan") { all.Add(new SaluteCue { At = b.At, Clip = "salute_sky_fan", From = at, Level = Strong(b.Kind) * b.Size / Loudest, Pitch = 1 + .08f * q }); continue; }
                if (b.Kind != "crown") { var from = foot + Right * (b.X * .8f + 2 * (luck - .5f)) + Behind * b.Z; all.Add(new SaluteCue { At = b.At - Climbs, Clip = "salute_sky_lift", From = from, Level = .18f / Loudest, Pitch = 1 + .09f * q, Way = t => { float u = Mathf.Clamp01(t / Climbs); return Vector3.Lerp(from, at, u * (1.62f - .62f * u)); } }); }
                all.Add(new SaluteCue { At = b.At, Clip = "salute_sky_" + b.Kind, From = at, Level = Strong(b.Kind) * Mathf.Sqrt(b.Size) / Loudest, Pitch = b.Kind == "crown" ? 1 : 1 + .06f * q });
            }
            return all;
        }
        internal TreeSky(Vector3 foot) : base(null, foot, 2027)
        {
            Vector3 right = Right, behind = Behind; int n = 0;
            foreach (var b in score)
            {
                var at = foot + right * b.X + Vector3.up * b.Y + behind * b.Z; Color one = Tone(b.A), two = Tone(b.B); float s = b.Size, chance_ = ++n * .137f % 1;
                Shell Star(string shape, int joints, float speed, float drag, float fall, float lasts, float tail, float size, Color t0, Color t1, float mix = .12f) => Add(new Shell { Shape = shape, Joints = joints, At = b.At, Over = lasts * 1.5f + tail + 1, Centre = at, X = right, Y = Vector3.up, Z = behind, Fly = new Vector4(speed, drag, fall, .7f), Last = new Vector4(lasts, .32f, tail, .9f), Form = new Vector4(0, 1, 1, chance_), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(size, size * .5f, 26, .7f), Burn = new Vector4(1.45f, .75f, 1.7f, .25f), Turn = new Vector4(lasts * .25f, lasts * .6f, 99, 100), T0 = t0, T1 = t1, T2 = t1, Mix = mix, LightTint = t0, LightReach = 17, LightSoft = .2f });
                if (b.Kind == "fan") { var f = Star("Row" + b.Many + (b.Lean > 0 ? "+" : b.Lean < 0 ? "-" : b.Wide < .3f ? "|" : ""), 12, 17 * s, .75f, 6, 1.5f, .42f, .13f, one, two); f.LightPower = .8f; f.LightReach = 9; f.Light = t => Mathf.Exp(-2.4f * t); continue; }
                // It climbs as a thin thread of gold.
                if (b.Kind != "crown") { var c = Add(Shell.Climb(foot + right * (b.X * .8f + 2 * (chance_ - .5f)) + behind * b.Z, at, b.At - Climbs, Climbs, Shell.Gold, .5f, .14f, foot.y)); c.SparkCount = 50; c.PuffCount = 0; c.Halo = 0; c.LightPower = 0; c.Joints = 18; c.Over = Climbs + .45f; c.Burn = new Vector4(.8f, 1.5f, 3, .3f); }
                Shell main; switch (b.Kind)
                {
                    case "ball": main = Star("Ball", 7, 19 * s, 2.1f, 2.1f, 1.8f, .35f, .105f, one, two); break;
                    case "flower": main = Star("Flower", 10, 20 * s, 2.1f, 2.2f, 2.3f, .90f, .080f, one, two); break;
                    case "double": main = Star("Flower", 9, 20 * s, 2.1f, 2.2f, 2.1f, .60f, .080f, one, Color.Lerp(one, two, .35f)); Star("Ball", 6, 10 * s, 2.1f, 2.0f, 2.0f, .35f, .105f, two, two); break;
                    case "crown": main = Star("Flower", 18, 24 * s, 1.75f, 2.7f, 6.2f, 3.0f, .062f, one, Shell.Gold, .80f); Star("Heart", 18, 17 * s, 1.75f, 2.7f, 6.4f, 3.2f, .070f, two, Shell.Gold, .80f); break;
                    default: main = Star("Flower", 15, 17 * s, 1.65f, 3.4f, 4.4f, 2.5f, .052f, one, Shell.Gold, .80f); break;
                }
                bool long_ = b.Kind is "willow" or "crown"; main.LightPower = (long_ ? 1.5f : 2.2f) * s; main.Light = long_ ? t => Mathf.Exp(-.45f * t) : t => Mathf.Exp(-1.2f * t) + Mathf.Exp(-8 * t); main.Flash = one; main.FlashPower = .55f * s; main.FlashReach = 1.5f; /* (it opens in its own colour, no white blot) */
            }
        }
        /// Every shape once, a piece a frame, before anybody needs them: the first shot must not be a hitch.
        internal static IEnumerator Warm() { if (!SaluteArt.Ready) yield break; foreach (var (shape, joints) in new[] { ("Ball", 7), ("Flower", 10), ("Flower", 9), ("Ball", 6), ("Flower", 18), ("Heart", 18), ("Flower", 15), ("Comet", 18), ("Row5", 12), ("Row7", 12), ("Row3|", 12) }) { SaluteArt.Stars(shape, joints); yield return null; } SaluteArt.Sparks("Comet", 50); }
    }

    internal sealed partial class GreatTreeLook
    {
        Material spark, ring, dark; MeshRenderer ringOn, darkOn; TreeSky sky; Color washed;
        static readonly int FinId = Shader.PropertyToID("_Fin"), FountId = Shader.PropertyToID("_Fount"), HueId = Shader.PropertyToID("_Hue"), RingId = Shader.PropertyToID("_Ring"), WashId = Shader.PropertyToID("_Wash"), WaveId = Shader.PropertyToID("_Wave"), RingHueId = Shader.PropertyToID("_RingHue"), DarkId = Shader.PropertyToID("_Dark"), BurstId = Shader.PropertyToID("_Burst");
        /// What flies and what runs over the yard: made with the tree, silent until it is wanted.
        void Wings()
        {
            Material Make(string name) { var s = Shade(name); if (!s) { Debug.LogWarning("[Starlight Cabaret] The great tree goes without " + name); return null; } return Own(new Material(s) { name = "Great tree " + name }); }
            spark = Make("TreeSpark"); ring = Make("TreeRing"); dark = Make("TreeDark"); Own(Sparks()); if (spark) Part("Sparks", flying, spark, false);
            var yard = Own(Box(new Vector3(-66, -6, -66), new Vector3(66, 26, 66), "Great tree yard")); if (ring) { ringOn = Part("Light over the yard", yard, ring, false).GetComponent<MeshRenderer>(); ringOn.enabled = false; } if (dark) { darkOn = Part("Dark over the yard", yard, dark, false).GetComponent<MeshRenderer>(); darkOn.enabled = false; }
        }
        static Mesh Box(Vector3 a, Vector3 b, string name) { var m = new Mesh { name = name }; var v = new Vector3[8]; for (int k = 0; k < 8; k++) v[k] = new Vector3((k & 1) == 0 ? a.x : b.x, (k >> 1 & 1) == 0 ? a.y : b.y, (k >> 2 & 1) == 0 ? a.z : b.z); m.vertices = v; m.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }; m.RecalculateBounds(); return m; }
        /// Sorted by how soon each may be left out (flown), evenly among all their kinds: the first so many of the mesh are always the whole picture, only thinner.
        float[] flown; Mesh flying;
        Mesh Sparks()
        {
            var all = new List<(float When, int Of, float Chance)>(); foreach (var (of, many) in new[] { (0, 3), (1, 760), (3, 2400), (4, 3600), (5, 900), (6, 90) }) for (int k = 0; k < many; k++)
            {
                float s = (k + .5f) / many, when = of == 0 ? 0 : k * .618034f % 1;
                // The wave's breath of snow (the shader's own words for it: a2 < .62) lies in large soft squares: a third of them is never missed, and they are the first to go.
                if (of == 4 && GreatHash(s * 331.9f + 7) < .62f) { if (when > .667f) continue; when = Mathf.Pow(when / .667f, .62f); }
                all.Add((when, of, s));
            }
            all.Sort((x, y) => x.When.CompareTo(y.When)); flown = all.ConvertAll(q => q.When).ToArray();
            // What is soft (kinds 4 to 6) has faded to a twentieth at three quarters of its square: the rest of the square would cost light nobody sees.
            var v = new List<Vector3>(); var a = new List<Vector4>(); var t = new List<int>(); foreach (var (_, of, s) in all) { float wide = of >= 4 ? .75f : 1; int q = v.Count; for (int c = 0; c < 4; c++) { v.Add(Vector3.zero); a.Add(new Vector4(of, s, (c % 2 * 2 - 1) * wide, (c / 2 * 2 - 1) * wide)); } t.Add(q); t.Add(q + 2); t.Add(q + 1); t.Add(q + 1); t.Add(q + 2); t.Add(q + 3); }
            var m = Simple("Sparks", v, null, a, a, t); m.bounds = new Bounds(Vector3.zero, new Vector3(120, 80, 120)); return flying = m;
        }
        // ---- a brake, for the finale and the small show only: when it makes this machine clearly slower than the evening was just before (in a yard full of guests everybody is slow, and
        // shall see all of it). `usual`: the middle frame of the last minute before New Year's count, or of the last ten seconds before any other show. If the middle one of fifteen frames
        // is a third above that (and over forty-five milliseconds), three fifths of the sparks and of the shells' stars fly; at nearly twice (and over seventy) a third. It glides, down
        // quickly and up again slowly, so that nobody sees it work. Count, music, star, digits and tree know nothing of it.
        readonly float[] took = new float[15], ranked = new float[15], before = new float[2048], when = new float[2048]; int turn, heard; float brake = 1, spared = 1, aim = 1, least = 1, worst, longest, usual, one = 45, two = 70, hours; bool runs;
        /// How much of what flies is drawn now (1 all of it).
        internal float Brake => spared;
        static float Middle(float[] v, int many) { Array.Sort(v, 0, many); return v[many / 2]; }
        /// What it went like over the last `span` seconds (too little seen of it: nought, then only the fixed bounds count).
        float Usual(float span) { var v = new float[before.Length]; int many = 0; for (int k = 0; k < Mathf.Min(heard, before.Length); k++) if (hours - when[k] <= span) v[many++] = before[k]; return many < 40 ? 0 : Middle(v, many); }
        internal void Watch(float seconds, bool matters, float span)
        {
            float ms = Mathf.Min(seconds, .5f) * 1000; hours += seconds; took[turn++ % took.Length] = ms;
            if (matters && !runs) { usual = Usual(span); one = Mathf.Max(45, usual * 1.35f); two = Mathf.Max(70, usual * 1.8f); }
            if (!matters) { if (runs) { Debug.Log("[Starlight Cabaret] The great tree's show: usual frame before it " + usual.ToString("F0") + " ms, bounds " + one.ToString("F0") + " and " + two.ToString("F0") + "; the slowest middle frame " + worst.ToString("F0") + " ms, of what flies at least " + least.ToString("0.00") + " was drawn"); least = 1; worst = 0; } aim = 1; before[heard % before.Length] = ms; when[heard++ % when.Length] = hours; }
            else if (turn >= took.Length) { Array.Copy(took, ranked, took.Length); float middle = Middle(ranked, ranked.Length); aim = middle > two || middle > two * .9f && aim < .5f ? .35f : middle > one || middle > one * .9f && aim < 1 ? .6f : 1; worst = Mathf.Max(worst, middle); least = Mathf.Min(least, spared); }
            runs = matters;
            brake = Mathf.MoveTowards(brake, aim, Mathf.Min(seconds, .1f) * (aim < brake ? .8f : .08f)); float step = Mathf.Ceil(brake * 20 - .01f) / 20; if (step == spared) return; spared = step; if (!flying) return;
            int many = Array.BinarySearch(flown, step); if (many < 0) many = ~many; if (step >= 1) many = flown.Length; flying.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, many * 6), UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
        }
        // ---- the rehearsal. What a graphics card has never drawn it must first prepare, and so must we: the sky's list, every kind of shell, the paper, the light on the roofs (the first
        // shell of an evening has the whole estate surveyed from above). All of that once, long before, a piece every few frames: the same sky, six hundred metres under the ground.
        TreeSky trial, ready; VeilLook lights; MeshRenderer gleam; readonly MaterialPropertyBlock gleams = new(); int rehearsed; static readonly float[] cues = { 10.6f, 12.6f, 13.6f, 15.6f, 18.4f, 27.8f, 34.4f, 42.7f, 43.2f }; const int Between = 5;
        internal bool Rehearsed => rehearsed > (cues.Length + 1) * Between;
        /// One frame of it.
        internal void Rehearse(Vector3 eye, float share)
        {
            if (!Ready || Rehearsed) return; int k = rehearsed / Between, at = rehearsed++ % Between; if (rehearsed > 1) longest = Mathf.Max(longest, Time.unscaledDeltaTime); if (!SaluteArt.Ready) { rehearsed = int.MaxValue / 2; return; }
            if (k < cues.Length) { trial ??= new TreeSky(Root.transform.position + Vector3.down * 600); if (at < 2) trial.Draw(cues[k], eye, share); }
            else { var deep = Root.transform.position + Vector3.down * 600; lights ??= new VeilLook(null, deep, 5, deep + Vector3.forward * 9); if (at < 2) { lights.Draw(SaluteLook.Fuse + 4, eye, share); if (!gleam) { gleam = Shell.Card(lights.Root.transform, "Glow", 1); gleam.localBounds = new Bounds(Vector3.zero, Vector3.one * 1600); /* (a small card: so far down it would be left out as unseen, and never prepared) */ } Shell.Glow(gleam, gleams, deep, Color.white, 1, 1, 0, 0, 0); } }
            if (Rehearsed) { trial?.Drop(); trial = null; lights?.Drop(); lights = null; ready = new TreeSky(Root.transform.position + Vector3.down * GreatTree_.Stage); Debug.Log("[Starlight Cabaret] The great tree has rehearsed its finale in " + rehearsed + " frames, the longest " + (longest * 1000).ToString("F0") + " ms"); }
        }
        bool Rehearsing => rehearsed > 0 && !Rehearsed;
        void Fly(in TreeShow s, float time, Vector4 wind, float show)
        {
            float f = s.Fin > 0 ? s.Fin : -1; var foot = Root.transform.position; bool on = f > 0; float pulse = TreeFinale.Pulse(f);
            var fin = on ? new Vector4(f, 0, Mathf.Clamp01((f - TreeFinale.Star) * .8f), f > TreeFinale.Star ? 1 : 0) : new Vector4(-1, 0, Mathf.Max(s.Fall, .32f * show), .55f * show); var founts = on ? TreeFinale.Fountains(f) : s.Fount; var hue = TreeFinale.Hue(air, .8f);
            var waves = on ? TreeFinale.WavesAt(f) : s.RingPower > 0 ? new Vector4(s.RingAge, s.RingPower, -1, 0) : new Vector4(-1, 0, -1, 0); if (spark) { spark.SetFloat(Room, time); spark.SetVector(Wind, wind); spark.SetVector(FinId, fin); spark.SetVector(FountId, founts); spark.SetVector(WaveId, waves); spark.SetVector(FootId, foot); spark.SetColor(HueId, hue); }
            // The wash: the star's and the blow's gold, then whatever colour the lights have at this moment, beating with the tune.
            var (age, power) = on ? TreeFinale.RingAt(f) : (s.RingAge, s.RingPower); Color wash = Color.black; if (on) { if (f > TreeFinale.Blow) wash += new Color(1, .56f, .20f) * (1.1f * Mathf.Exp(-(f - TreeFinale.Blow) * 1.5f)); if (f > TreeFinale.Rise && f < TreeFinale.Top) wash += new Color(1, .56f, .20f) * (.30f * (f - TreeFinale.Rise) / 8.5f); wash += new Color(1, .72f, .40f) * (.34f * TreeFinale.Burst(f)); if (f > TreeFinale.Music) wash += hue * (.13f + .06f * pulse); } else wash = hue * s.Wash;
            if (frost && iced.enabled) { frost.SetVector(FootId, foot); frost.SetColor(Air, air); frost.SetColor(WashId, wash); frost.SetVector(WaveId, waves); frost.SetVector(StarId, new Vector4(show, 0, 0, 0)); frost.SetFloat(GainId, 1.5f / Mathf.Pow(Mathf.Clamp(on ? 1 : s.Bright, .30f, 1), .75f)); frost.SetFloat(LitId, on ? f < TreeFinale.Blow ? .05f : Mathf.Clamp01(TreeFinale.Yard(f, 20)) : s.Dark); }
            washed = wash; if (ringOn) { bool lit = power > 0 && age >= 0 && age < 6.6f || wash.maxColorComponent > .015f; /* (a layer over the whole picture: only while one could tell it from none) */ ringOn.enabled = lit; if (lit) { ring.SetVector(FootId, new Vector4(foot.x, foot.y, foot.z, GreatTreeForm.Wide)); ring.SetVector(RingId, new Vector4(age, power * .13f, 0, 0)); ring.SetColor(RingHueId, hue); ring.SetColor(WashId, wash); } }
            if (darkOn) { float stays = on && f < TreeFinale.Blow ? Mathf.Lerp(s.Dark, .05f, Mathf.Clamp01(f * 9)) : on ? .05f : s.Dark, back = on ? (f - TreeFinale.Blow) * 21 : 0; bool want = on ? f < TreeFinale.Blow + 3.2f : s.Dark < .995f || Rehearsing; darkOn.enabled = want; if (want) { dark.SetVector(FootId, foot); dark.SetVector(DarkId, new Vector4(stays, back, on ? Mathf.Clamp01((f - TreeFinale.Blow) * .7f) : 0, 0)); } }
        }
        /// The fire over the estate (only for whoever is outdoors; heard by everybody: GreatTree.Shots).
        internal void Fire(float f, Vector3 eye, float share)
        {
            bool want = f > TreeFinale.Star - 1.5f && f < TreeFinale.Whole + 6 && share > .01f && SaluteArt.Ready; if (!want) { Unfire(); return; }
            if (sky == null) { sky = ready ?? new TreeSky(Root.transform.position + Vector3.down * GreatTree_.Stage); ready = null; } sky.Draw(f, eye, share * (.3f + .7f * Brake)); SaluteSky.Ceiling = Brake > .7f ? SaluteSky.Most : Brake > .45f ? 5 : 3;
        }
        void Unfire() { if (sky == null) return; sky.Drop(); sky = null; SaluteSky.Ceiling = SaluteSky.Most; }
        /// (The studio has no GreatTree; its stage is as high.)
        static class GreatTree_ { internal const float Stage = .42f; }
    }

    /// The game's mixer takes some thirteen decibels off every effect: a piece that has to be heard over a yard full of guests is raised before it gets there
    /// (measured in the game's own film, 31 Dec), rounded where it would go over the top.
    internal sealed class TreeLoud : MonoBehaviour
    {
        internal volatile float Gain = 1;
        void OnAudioFilterRead(float[] data, int channels) { float g = Gain; if (g == 1) return; for (int k = 0; k < data.Length; k++) { float x = data[k] * g, a = x < 0 ? -x : x; data[k] = a <= 2.6f ? x : (x < 0 ? -1 : 1) * (2.6f + (a - 2.6f) / (1 + (a - 2.6f))); } }
    }
    /// The tree's own sounds, in two ears and 48 kHz (the estate's loader knows one ear only): read on a worker, handed to the ear when they are ready.
    internal static class TreeSound
    {
        static readonly Dictionary<string, AudioClip> clips = new();
        internal static AudioClip Get(string name) => clips.TryGetValue(name, out var c) ? c : null;
        internal static IEnumerator Load(params string[] names)
        {
            foreach (var name in names)
            {
                if (clips.ContainsKey(name)) continue; var work = System.Threading.Tasks.Task.Run(() => { using var s = GreatTreeLook.Open(name + ".wav"); if (s == null) return default((int, int, float[])); using var r = new BinaryReader(s); r.ReadBytes(12); int rate = 0, ears = 0; while (r.BaseStream.Position + 8 <= r.BaseStream.Length) { int id = r.ReadInt32(), size = r.ReadInt32(); long next = r.BaseStream.Position + size + (size & 1); if (id == 0x20746d66) { r.ReadUInt16(); ears = r.ReadUInt16(); rate = r.ReadInt32(); } else if (id == 0x61746164) { var raw = r.ReadBytes(size); var x = new float[size / 2]; for (int k = 0; k < x.Length; k++) x[k] = (short)(raw[k * 2] | raw[k * 2 + 1] << 8) / 32768f; return (rate, ears, x); } r.BaseStream.Position = next; } return default; });
                while (!work.IsCompleted) yield return null; if (work.IsFaulted || work.Result.Item3 == null) { Debug.LogWarning("[Starlight Cabaret] The great tree has no sound " + name); clips[name] = null; continue; } var (hz, two, data) = work.Result; var clip = AudioClip.Create("Great tree " + name, data.Length / two, two, hz, false); clip.SetData(data, 0); clips[name] = clip; yield return null;
            }
        }
    }
}
