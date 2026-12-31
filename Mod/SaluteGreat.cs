using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The three great ones: the snow star, the galaxy, the salvo. Bodies in space: from every side of the yard they are whole.

    /// A burst of white and blue flies out and freezes, with a crack, into a star of ice as wide as the sky over the yard. Light runs
    /// out along its arms, small ones of its kind hang round it; it breaks, and comes down as glittering snow round the guests.
    internal sealed class FlakeLook : SaluteLook
    {
        const float Rise = 1.95f, Freezes = .55f, Grows = .95f, Stands = 9.4f, Wide = 15.5f; internal override float Seconds => Fuse + Rise + Stands + 11; internal override float Leaves => Fuse; readonly Shell flight, snow; readonly Vector3 top; readonly float yaw; MeshRenderer star; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); internal override Shell Flight => flight;
        internal FlakeLook(Transform parent, Vector3 foot, float yaw, int seed) : base(parent, foot, seed)
        {
            this.yaw = yaw; var from = foot + Vector3.up * .38f; top = foot + new Vector3((chance - .5f) * 4, 28.5f, (.5f - chance) * 4); float at = Fuse + Rise; flight = Add(Shell.Climb(from, top, Fuse, Rise, Shell.Ice, 1.1f, .26f, foot.y)); flight.Mix = .25f; flight.S0 = Shell.Ice; flight.S1 = new Color(.9f, 1.15f, 1.4f); flight.LightTint = new Color(.4f, .75f, 1.3f); var frost = new Color(.75f, 1.05f, 1.5f);
            Add(new Shell { Shape = "Flower", Joints = 14, At = at, Over = 8, Centre = top, Fly = new Vector4(37, 2.25f, 1.4f, .4f), Last = new Vector4(.98f, .24f, .62f, .5f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.085f, .04f, 26, .6f), Burn = new Vector4(1.5f, .9f, 2.0f, .22f), Turn = new Vector4(.15f, .6f, 99, 100), T0 = Shell.Pearl, T1 = new Color(.30f, .74f, 1.6f), T2 = frost, Mix = .05f, PuffCount = 20, Puff = new Vector4(15, 8, 7, .045f), Flash = frost, FlashPower = 1.7f, FlashReach = 8, LightTint = frost, LightPower = 4.0f, LightReach = 16, LightSoft = .15f, Light = t => Mathf.Exp(-2.2f * t) });
            snow = Add(new Shell { Shape = null, SparkCount = 6000, SparkKind = 2, At = at, Over = Stands + 11, Centre = top, Fly = new Vector4(Freezes + .2f, 0, 0, .5f), Last = new Vector4(20, 0, 0, 0), Hold = new Vector4(Stands, 0, .7f, foot.y), Grain = new Vector4(.055f, 1, .55f, 3.3f), SparkBurn = new Vector4(1.1f, 0, 0, 0), S0 = new Color(.24f, .56f, 1.2f), S1 = new Color(1.1f, 1.35f, 1.6f),
                LightTint = new Color(.34f, .72f, 1.45f), LightPower = 2.3f, LightReach = 17, LightSoft = .45f, Light = t => (Span(Freezes, Freezes + Grows, t) * (.74f + .26f * Mathf.Pow(.5f + .5f * Mathf.Sin((t - Freezes) * 3.307f), 3)) + 1.1f * Mathf.Exp(-Mathf.Abs(t - Stands) * 5)) * (1 - .6f * Span(Stands + .2f, Stands + 2, t)) * (1 - Span(Stands + 4, Stands + 9, t)), Where = t => top + Vector3.down * Mathf.Max(0, t - Stands) * 2.6f });
            Cue(Fuse, "salute_lift", from, .7f, 1.12f, t => flight.Head(Mathf.Min(t, Rise))); Cue(at, "salute_boom", top, 1, 1.12f); Cue(at + Freezes, "salute_ice_break", top, .8f, 1.18f); Cue(at + Freezes + .1f, "salute_ice_grow", top, .85f); Cue(at + Stands, "salute_ice_break", top, 1); Cue(at + Stands + .5f, "salute_ice_fall", foot + Vector3.up * 9, .6f);
        }
        protected override void Frame(float since, Vector3 eye, float share)
        {
            float age = since - Fuse - Rise; bool on = age > Freezes && age < Stands + 3.4f; if (age > 0 && age < Stands + 11)
            {
                // It turns as a heavy thing does, and stands still from the moment it breaks (what falls knows where it was).
                float t = Mathf.Min(age, Stands); var q = Quaternion.Euler(0, yaw + 19 * t, 0) * Quaternion.Euler(14 + 5 * t, 0, 9); float size = Wide * (1 + .012f * Mathf.Sin(t * 1.7f)); var x = q * Vector3.right * size; var y = q * Vector3.up * size; var z = q * Vector3.forward * size; snow.Face(x, y, z);
                if (on) { if (!star) star = SaluteArt.Draw(Root.transform, "Snow star", SaluteArt.Flake(), SaluteArt.Paint("SaluteFlake", "flake", m => m.SetVector("_Grow", new Vector4(Grows, .15f, .78f, 0)))); block.SetVector("_At", new Vector4(top.x, top.y, top.z, age - Freezes)); block.SetVector("_AxisX", x); block.SetVector("_AxisY", y); block.SetVector("_AxisZ", z); block.SetVector("_Hold", new Vector4(Stands - Freezes, 0, .7f, foot.y)); star.SetPropertyBlock(block); }
            }
            if (star) star.enabled = on;
        }
    }

    /// A small whirligig spins up on the snow, tears itself loose, climbs in a helix of sparks and opens into a galaxy: a thick, tilted
    /// disc with a bulge of gold and arms that wind out into blue and violet. In the end its own middle draws it in; dark; one great burst.
    internal sealed class GalaxyLook : SaluteLook
    {
        internal const float Whirls = 1.7f, Climbs = 2.35f, Opens = Whirls + Climbs, Turns = 10.8f, Falls = 1.75f, Dark = .5f, Last = Opens + Turns + Falls + Dark, High = 31; internal override float Seconds => Fuse + Last + 8.2f;
        static readonly Vector4[] push = { new Vector4(0, 1.5f, 38, 0), new Vector4(90, 1, 0, 0), new Vector4(90, 1, 0, 0), new Vector4(90, 1, 0, 0) }; readonly Shell flight; internal override Shell Flight => flight; internal override float Leaves => Fuse + Whirls;
        readonly Vector3 top; readonly float yaw; Vector3 x, y, z; MeshRenderer whirl, disc; readonly MaterialPropertyBlock a = new MaterialPropertyBlock(), b = new MaterialPropertyBlock(), card = new MaterialPropertyBlock(); readonly MeshRenderer heart;
        /// How far the whirligig has turned.
        internal static float Turned(float t) { float k = Mathf.Clamp01(t / 1.5f); return 38 * 1.5f * (k * k * k - .5f * k * k * k * k) + 38 * Mathf.Max(0, t - 1.5f); }
        internal GalaxyLook(Transform parent, Vector3 foot, float yaw, int seed) : base(parent, foot, seed)
        {
            var from = foot + Vector3.up * .24f; top = foot + Vector3.up * High; float at = Fuse + Whirls, open = Fuse + Opens; this.yaw = yaw; var violet = new Color(.72f, .38f, 1.6f); heart = Shell.Card(Root.transform, "Its heart", 0);
            // Two strands wind round its way up, gold and blue, and it rides between them.
            flight = Add(Shell.Climb(from, top, at, Climbs, Shell.Gold, .9f, .0f, foot.y));
            for (int k = 0; k < 2; k++) { var s = Add(Shell.Climb(from, top, at, Climbs, k == 0 ? Shell.Gold : new Color(.35f, .62f, 1.6f), 1.0f, 3.1f, foot.y)); s.Fly.z = 1.55f; s.Form.w = k * Mathf.PI / 40; s.Last.z = 1.25f; s.Joints = 44; s.Shape = "Comet"; s.Mix = .35f; s.PuffCount = 0; s.LightPower = 0; s.Halo = 0; }
            Add(new Shell { Shape = "Ball", Joints = 9, At = open, Over = 4, Centre = top, Fly = new Vector4(30, 2.6f, 1, .3f), Last = new Vector4(.75f, .3f, .4f, .4f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.07f, .03f, 30, .5f), Burn = new Vector4(1.4f, 1.4f, 1.8f, .2f), T0 = Shell.Gold, T1 = violet, T2 = violet, Turn = new Vector4(.1f, .5f, 99, 100), Mix = .1f, Flash = Shell.Pearl, FlashPower = 1.5f, FlashReach = 7, LightTint = Shell.Gold, LightPower = 3.4f, LightReach = 15, Light = t => Mathf.Exp(-3 * t) });
            // What the middle has swallowed comes back all at once.
            Add(new Shell { Shape = "Flower", Joints = 16, At = Fuse + Last, Over = 8, Centre = top, Fly = new Vector4(44, 2.1f, 2.3f, .6f), Last = new Vector4(3.0f, .36f, 1.7f, .9f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.09f, .045f, 26, .7f), Burn = new Vector4(1.6f, .5f, 1.9f, .25f), Turn = new Vector4(.3f, 1.0f, 1.3f, 2.4f), T0 = Shell.Pearl, T1 = violet, T2 = Shell.Gold, Mix = .1f, SparkCount = 2200, Grain = new Vector4(.055f, 1.4f, .8f, 2), SparkBurn = new Vector4(.95f, .55f, 1.4f, 0), S0 = Shell.Gold, S1 = Shell.Pearl, PuffCount = 26, Puff = new Vector4(18, 8.5f, 8, .05f), Flash = Shell.Pearl, FlashPower = 2.4f, FlashReach = 10, LightPower = 5.2f, LightReach = 16, LightSoft = .15f, Light = t => (1 - Mathf.Exp(-18 * t)) * Mathf.Exp(-.75f * t), Tone = t => Color.Lerp(Color.Lerp(Shell.Pearl, violet, Span(.3f, 1, t)), Shell.Gold, Span(1.3f, 2.4f, t)) });
            Cue(at, "salute_thump", from, .8f, 1.15f); Cue(at, "salute_lift", from, .6f, 1.05f, t => flight.Head(Mathf.Min(t, Climbs))); Cue(at + .1f, "salute_whistle", from + Vector3.up * 2, .34f, .8f, t => flight.Head(Mathf.Min(t + .1f, Climbs))); Cue(open, "salute_boom", top, .85f, 1.08f); Cue(Fuse + Opens + Turns, "salute_draw", top, .9f); Cue(Fuse + Last, "salute_boom", top, 1, .86f); Cue(Fuse + Last + .9f, "salute_glitter", top + Vector3.down * 4, .42f);
            Loops.Add(new SaluteLoop { Clip = "salute_howl", Now = t => { float v = t - Fuse; return (v < Whirls ? from : flight.Head(v - Whirls), .55f * Span(0, .8f, v) * (1 - Span(Opens - .5f, Opens, v)), .9f + .9f * Span(0, Whirls, v)); } }); Loops.Add(new SaluteLoop { Clip = "salute_veil", Now = t => { float v = t - Fuse - Opens; return (top, .55f * Span(.3f, 2.5f, v) * (1 - Span(Turns, Turns + 1.2f, v)), .75f); } });
        }
        protected override void Frame(float since, Vector3 eye, float share)
        {
            float t = since - Fuse, v = t - Opens; bool spins = t > 0 && t < Whirls + 1.6f, stars = v > 0 && v < Turns + Falls;
            if (spins && !whirl) { whirl = SaluteArt.Draw(Root.transform, "Whirl of sparks", SaluteArt.WheelSparks(2600), SaluteArt.Paint("SaluteWheel")); a.SetVector("_Hub", new Vector4(foot.x, foot.y + .20f, foot.z, .12f)); a.SetVector("_Right", Vector3.right); a.SetVector("_Ahead", Vector3.up); a.SetVectorArray("_Push", push); a.SetVector("_JetA", new Vector4(.05f, Whirls + .1f, 6.5f, 0)); a.SetVector("_JetB", new Vector4(.6f, Whirls + .1f, 4.5f, 0)); a.SetVector("_JetC", new Vector4(98, 99, 1, 0)); a.SetVector("_ToneA", (Vector4)Shell.Gold); a.SetVector("_ToneB", new Vector4(.5f, .7f, 1.6f, 1)); a.SetFloat("_Floor", foot.y); a.SetFloat("_Burn", .9f); }
            if (whirl) { whirl.enabled = spins; if (spins) { a.SetFloat("_Now", t); a.SetFloat("_Share", share); whirl.SetPropertyBlock(a); } } if (t > 0 && t < Whirls) SaluteSky.Shine(foot + Vector3.up * .45f, Shell.Gold, 1.3f * Span(0, .7f, t) * (.88f + .12f * Mathf.Sin(t * 41)), 2.2f);
            if (stars && !disc) disc = SaluteArt.Draw(Root.transform, "Galaxy", SaluteArt.Galaxy(9000), SaluteArt.Paint("SaluteGalaxy")); if (disc) disc.enabled = stars; float fall = Mathf.Clamp01((v - Turns) / Falls); fall *= fall;
            // It leans a little, and the way it leans goes slowly round: from below, everybody sees it as a disc, and as a deep one.
            if (stars) { var q = Quaternion.Euler(0, yaw + 14 * v, 0) * Quaternion.Euler(13, 0, 0) * Quaternion.Euler(0, -yaw - 14 * v, 0); x = q * Vector3.right; y = q * Vector3.up; z = q * Vector3.forward; b.SetVector("_At", top); b.SetVector("_AxisX", x); b.SetVector("_AxisY", y); b.SetVector("_AxisZ", z); b.SetFloat("_Now", v); b.SetVector("_Disc", new Vector4(22, 4.2f, .30f, 2.1f)); b.SetFloat("_Fall", fall); b.SetFloat("_Burn", 1.55f); b.SetFloat("_Share", share); disc.SetPropertyBlock(b); }
            float glow = stars ? Span(0, 1.2f, v) * (1 + 1.4f * fall) * (1 - Mathf.Clamp01((fall - .86f) / .14f)) : 0; Shell.Glow(heart, card, top, new Color(1.5f, .85f, .42f), .34f * glow, 4.2f * (1 - .6f * fall), 0, since, chance);
            if (glow > 0) { SaluteSky.Shine(top, new Color(1.4f, .95f, .75f), 1.7f * glow, 17, .5f); SaluteSky.Shine(top + x * 9, new Color(.45f, .6f, 1.6f), .9f * glow * (1 - fall), 15, .6f); }
        }
    }

    /// Eight mortars in a crate, one fuse, one blow: eight balls of the chrysanthemum's size open over the yard within four tenths of a
    /// second, from the middle outwards, each its own colour, and melt together into a rain of gold.
    internal sealed class VolleyLook : SaluteLook
    {
        internal const int Shells = 8; const float Rise = 1.75f; internal override float Seconds => Fuse + Rise + 9.6f; internal readonly float[] Fired = new float[Shells]; readonly Vector3[] tops = new Vector3[Shells]; readonly float[] burst = new float[Shells];
        static readonly Color[] first = { Shell.Rose, Shell.Lemon, Shell.Ice, Shell.Violet, Shell.Mint, Shell.Pink, Shell.Turquoise, Shell.Amber };
        static readonly Color[] then = { new Color(.42f, .42f, 1.6f), Shell.Rose, Shell.Pearl, Shell.Turquoise, Shell.Lemon, Shell.Violet, Shell.Mint, Shell.Pearl };
        internal VolleyLook(Transform parent, Vector3 foot, float yaw, int seed) : base(parent, foot, seed)
        {
            var q = Quaternion.Euler(0, yaw, 0); var right = q * Vector3.right; var ahead = q * Vector3.forward; var box = foot + Vector3.up * .30f; float all = 0;
            for (int k = 0; k < Shells; k++)
            {
                // Four before and four behind, those in the middle highest; the ripple runs from the middle outwards.
                int row = k % 2; float side = (k / 2 - 1.5f) * 2 + (row == 0 ? -.5f : .5f), wide = side / 3.5f; tops[k] = foot + right * (wide * 27) + ahead * ((row == 0 ? 8.5f : -8.5f) + 2.5f * Mathf.Sin(k * 2.7f)) + Vector3.up * (29.5f - 8.5f * wide * wide + (row == 0 ? 2.2f : -2.2f)); burst[k] = Fuse + Rise + .40f * Mathf.Abs(wide) + .02f * row; Fired[k] = Fuse + .02f + .09f * Mathf.Abs(wide); all += burst[k];
                var from = box + right * ((k / 2 - 1.5f) * .078f) + ahead * ((row - .5f) * .078f); var c = Add(Shell.Climb(from, tops[k], Fired[k], burst[k] - Fired[k], Color.Lerp(first[k], Shell.Gold, .5f), 1.1f, .22f, foot.y)); c.SparkCount = 200; c.PuffCount = 0; c.LightPower = k == 3 || k == 4 ? 1.6f : 0; c.Halo = 0; var tone = first[k]; var next = then[k];
                Add(new Shell { Shape = "Flower", Joints = 15, At = burst[k], Over = 9, Centre = tops[k], Fly = new Vector4(36 - 3 * Mathf.Abs(wide), 2.1f, 2.5f, .7f), Last = new Vector4(3.7f, .36f, 2.1f, 1.0f), Form = new Vector4(0, 1, 1, k * .11f), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.085f, .045f, 26, .72f), Burn = new Vector4(1.12f, .46f, 1.6f, .24f), Turn = new Vector4(.55f, 1.35f, 1.7f, 2.8f), T0 = tone, T1 = next, T2 = Shell.Gold, Mix = .12f, Flash = Color.Lerp(tone, Shell.Pearl, .5f), FlashPower = 1.15f, FlashReach = 6 });
            }
            // One glitter and one bank of smoke for all.
            Add(new Shell { Shape = "Flower", Joints = 2, At = Fuse + Rise + .2f, Over = 9.4f, Centre = foot + Vector3.up * 26, X = right * 1.65f, Y = Vector3.up * .9f, Z = ahead * 1.2f, Fly = new Vector4(33, 2.1f, 2.5f, .7f), Last = new Vector4(4.6f, .4f, .01f, 1), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.001f, 0, 1, 0), Burn = Vector4.zero, SparkCount = 5200, Grain = new Vector4(.055f, 1.7f, 2.6f, 2.2f), SparkBurn = new Vector4(1, .55f, 1.7f, 0), S0 = Shell.Gold, S1 = Shell.Pearl, PuffCount = 34, Puff = new Vector4(20, 9, 8.5f, .06f) });
            Cue(Fuse, "salute_thump", box, 1, .82f); Cue(Fuse + .05f, "salute_thump", box, .9f, 1.0f); Cue(Fuse + .02f, "salute_lift", box, .85f, .92f); Cue(Fuse + .09f, "salute_lift", box + Vector3.up * 6, .6f, 1.12f); Cue(Fuse + .3f, "salute_whistle", box + Vector3.up * 14, .30f, .85f); Cue(Fuse + Rise, "salute_volley", foot + Vector3.up * 28, 1); Cue(Fuse + Rise + 1.5f, "salute_glitter", foot + Vector3.up * 20, .5f, .9f); Cue(Fuse + Rise + 2.6f, "salute_glitter", foot + Vector3.up * 14 + right * 8, .4f, 1.1f);
        }
        protected override void Frame(float since, Vector3 eye, float share)
        {
            // Its eight balls light the yard as three: left, middle, right.
            float t = since - Fuse - Rise; if (t <= 0 || t > 8) return; for (int g = 0; g < 3; g++)
            {
                var at = Vector3.zero; var tint = Color.black; float n = 0; for (int k = 0; k < Shells; k++) { if ((k < 3 ? 0 : k < 5 ? 1 : 2) != g) continue; float age = since - burst[k]; if (age <= 0) continue; at += tops[k]; tint += Color.Lerp(Color.Lerp(first[k], then[k], Span(.55f, 1.35f, age)), Shell.Gold, Span(1.7f, 2.8f, age)) * ((1 - Mathf.Exp(-16 * age)) * (Mathf.Exp(-.62f * age) + 1.2f * Mathf.Exp(-8 * age))); n++; }
                if (n > 0) SaluteSky.Shine(at / n + Vector3.down * 1.2f * t, tint, 2.4f, 15, .22f);
            }
        }
    }
}
