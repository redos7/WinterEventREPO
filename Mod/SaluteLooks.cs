using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The rockets: chrysanthemum and golden willow; the ball of the Roman candle.

    /// An enormous flower: its colour runs from the heart to the tips of the petals, twice, and it melts into gold.
    internal sealed class BloomLook : SaluteLook
    {
        const float Rise = 1.95f; internal override float Seconds => Fuse + Rise + 13; internal override float Leaves => Fuse; readonly Shell flight; internal override Shell Flight => flight;
        internal BloomLook(Transform parent, Vector3 foot, int seed) : base(parent, foot, seed)
        {
            var from = foot + Vector3.up * .38f; var top = foot + new Vector3((chance - .5f) * 5, 28 + 2 * chance, (.5f - chance) * 4); float at = Fuse + Rise; flight = Add(Shell.Climb(from, top, Fuse, Rise, Shell.Gold, 1.2f, .30f, foot.y));
            Color Now(float t) => Color.Lerp(Color.Lerp(Shell.Rose, new Color(.42f, .42f, 1.5f), Span(.7f, 1.5f, t)), Shell.Gold, Span(1.8f, 2.8f, t));
            Add(new Shell { Shape = "Flower", Joints = 18, At = at, Over = 13, Centre = top, Fly = new Vector4(41, 2.1f, 2.3f, .7f), Last = new Vector4(4.3f, .34f, 2.4f, .9f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.085f, .045f, 26, .72f), Burn = new Vector4(1.45f, .42f, 1.7f, .22f), Turn = new Vector4(.55f, 1.45f, 1.7f, 2.9f),
                T0 = Shell.Rose, T1 = new Color(.34f, .36f, 1.7f), T2 = Shell.Gold, Mix = .12f, SparkCount = 3400, Grain = new Vector4(.055f, 1.5f, .8f, 2.0f), SparkBurn = new Vector4(.95f, .55f, 1.5f, 0), S0 = Shell.Gold, S1 = Shell.Pearl, PuffCount = 30, Puff = new Vector4(19, 8.5f, 11, .055f),
                Flash = new Color(1.4f, .9f, .75f), FlashPower = 1.5f, FlashReach = 8, LightPower = 4.4f, LightReach = 16, LightSoft = .15f, Light = t => (1 - Mathf.Exp(-14 * t)) * Mathf.Exp(-.62f * t) * (.95f + .05f * Mathf.Sin(t * 31)), Tone = Now, Halo = .10f });
            Add(new Shell { Shape = "Heart", Joints = 10, At = at, Over = 6, Centre = top, Fly = new Vector4(15, 2.0f, 2.3f, .7f), Last = new Vector4(2.9f, .3f, .9f, .9f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.095f, .03f, 26, .5f), Burn = new Vector4(1.5f, .8f, 2.2f, .35f), Turn = new Vector4(.45f, 1.1f, 1.5f, 2.4f), T0 = Shell.Lemon, T1 = Shell.Turquoise, T2 = Shell.Gold, Mix = .1f });
            Cue(Fuse, "salute_lift", from, .75f, 1, t => flight.Head(Mathf.Min(t, Rise))); Cue(at, "salute_boom", top, 1, .92f); Cue(at + .9f, "salute_glitter", top + Vector3.down * 4, .42f);
        }
    }

    /// It opens almost without a sound; threads of gold hang from the sky and sink till they nearly touch the snow.
    internal sealed class WillowLook : SaluteLook
    {
        const float Rise = 2.2f; internal override float Seconds => Fuse + Rise + 17; internal override float Leaves => Fuse; readonly Shell flight; internal override Shell Flight => flight;
        internal WillowLook(Transform parent, Vector3 foot, int seed) : base(parent, foot, seed)
        {
            var from = foot + Vector3.up * .38f; var top = foot + new Vector3((chance - .5f) * 4, 29.5f, (.5f - chance) * 4); float at = Fuse + Rise; flight = Add(Shell.Climb(from, top, Fuse, Rise, Shell.Amber, .85f, .16f, foot.y));
            Vector3 Sinks(float t) => new Vector3(top.x, Mathf.Max(foot.y + 3.5f, top.y + 1 - 2.7f * Mathf.Max(0, t - .7f)), top.z) + SaluteSky.Wind * (t * .5f);
            Add(new Shell { Shape = "Willow", Joints = 13, At = at, Over = 17, Centre = top, Fly = new Vector4(29, 1.62f, 4.5f, .55f), Last = new Vector4(9.2f, .42f, 3.4f, 1.1f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, foot.y + .1f), Size = new Vector4(.040f, .018f, 21, .92f), Burn = new Vector4(1.05f, .40f, .7f, .45f), T0 = Shell.Gold, T1 = Shell.Gold, T2 = Shell.Gold, Mix = .82f,
                SparkCount = 5200, Grain = new Vector4(.042f, 1.9f, .45f, 1.5f), SparkBurn = new Vector4(1.0f, .62f, 1.9f, 0), S0 = Shell.Gold, S1 = new Color(1.5f, 1.15f, .62f), PuffCount = 26, Puff = new Vector4(15, 8, 13, .055f),
                Flash = Shell.Amber, FlashPower = .7f, FlashReach = 7, LightPower = 2.6f, LightReach = 17, LightSoft = .55f, Light = t => Span(0, .9f, t) * (1 - Span(6.5f, 11.5f, t)) * (.90f + .06f * Mathf.Sin(t * 5.3f) + .04f * Mathf.Sin(t * 13.1f)), Tone = t => Color.Lerp(new Color(1.5f, .74f, .22f), new Color(1.5f, .42f, .07f), Span(2, 10, t)), Where = Sinks, Halo = .16f });
            Cue(Fuse, "salute_lift", from, .55f, .86f, t => flight.Head(Mathf.Min(t, Rise))); Cue(at, "salute_sigh", top, .85f); Loops.Add(new SaluteLoop { Clip = "salute_rustle", Now = t => (Sinks(t - at), .55f * Span(at + .3f, at + 2.5f, t) * (1 - Span(at + 7.5f, at + 12, t)), 1) });
        }
    }

    /// A ball of the Roman candle: thrown where its guest aims, it burns out in a small soft flower. (at, way: the world tells them.)
    internal sealed class BallLook : SaluteLook
    {
        internal const int Balls = 8; internal const float Speed = 17, Drag = .32f, Pull = 4.2f, Burns = 1.32f;
        static readonly Color[] tones = { Shell.Rose, Shell.Lemon, Shell.Mint, Shell.Ice, Shell.Violet, Shell.Amber, Shell.Pink, Shell.Pearl };
        internal override float Seconds => 5; readonly MeshRenderer core; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); readonly Shell ball; readonly Vector3 way; readonly Color tone; readonly MeshRenderer mouth;
        internal static Vector3 Path(Vector3 from, Vector3 way, float t) { float e = 1 - Mathf.Exp(-Drag * t), w = Pull / Drag; var v = way * Speed; var wind = SaluteSky.Wind * .2f; return from + new Vector3(wind.x * t + (v.x - wind.x) * e / Drag, (v.y + w) * e / Drag - w * t, wind.z * t + (v.z - wind.z) * e / Drag); }
        internal BallLook(Transform parent, Vector3 from, Vector3 way, int which, float floor, float ends) : base(parent, from, which * 37 + (int)(from.x * 10))
        {
            this.way = way = way.normalized; tone = tones[which % Balls]; ends = Mathf.Min(ends, Burns); var side = Shell.Side(way); var up = Vector3.Cross(side, way);
            ball = Add(new Shell { Shape = "One", Joints = 26, At = 0, Over = Burns + 1.2f, Centre = from, X = side, Y = up, Z = way, Fly = new Vector4(Speed, Drag / 1.0f, Pull, .2f), Last = new Vector4(ends, 0, .42f, .6f), Hold = new Vector4(99, 1, 0, floor), Size = new Vector4(.13f, .16f, 60, .55f), Burn = new Vector4(1.35f, 3.0f, 3.5f, .2f), T0 = tone, T1 = tone, T2 = tone, Mix = .12f, SparkCount = 90, Grain = new Vector4(.028f, .7f, 1.1f, 3), SparkBurn = new Vector4(1.1f, .3f, .55f, 0), S0 = tone, S1 = Shell.Pearl, PuffCount = 5, Puff = new Vector4(.35f, .55f, 3.5f, .10f),
                LightTint = tone, LightPower = 1.7f, LightReach = 4.2f, Light = t => t < ends ? Mathf.Clamp01(t * 20) : 0, Where = t => Path(from, way, Mathf.Min(t, ends)) }); ball.Fly.y = Drag;
            var end = Path(from, way, ends); Add(new Shell { Shape = "Puff", Joints = 9, At = ends, Over = 3.6f, Centre = end, Fly = new Vector4(9.5f, 3.0f, 2.6f, .5f), Last = new Vector4(1.15f, .5f, .42f, .8f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, floor), Size = new Vector4(.050f, .03f, 34, .6f), Burn = new Vector4(1.35f, 1.4f, 1.8f, .3f), Turn = new Vector4(.45f, .95f, 99, 100), T0 = tone, T1 = Color.Lerp(tone, Shell.Pearl, .75f), T2 = tone, Mix = .2f, SparkCount = 240, Grain = new Vector4(.03f, .8f, .8f, 2.2f), SparkBurn = new Vector4(.9f, .5f, .9f, 0), S0 = tone, S1 = Shell.Pearl, PuffCount = 7, Puff = new Vector4(1.6f, 1.5f, 3.5f, .10f), Flash = Color.Lerp(tone, Shell.Pearl, .5f), FlashPower = 1.1f, FlashReach = 2.2f, LightTint = tone, LightPower = 1.7f, LightReach = 6, Light = t => Mathf.Exp(-2.6f * t) });
            Add(new Shell { Shape = "Fan", Joints = 5, At = 0, Over = 3, Centre = from, X = side * .8f, Y = way, Z = up * .8f, Fly = new Vector4(8, 6, 3, .2f), Last = new Vector4(.24f, .5f, .14f, .4f), Form = new Vector4(0, 1, 1, chance), Hold = new Vector4(99, 1, 0, floor), Size = new Vector4(.011f, .02f, 60, .4f), Burn = new Vector4(1.6f, 3, 1, .3f), T0 = Shell.Gold, T1 = Shell.Gold, T2 = Shell.Gold, Mix = .8f, PuffCount = 6, Puff = new Vector4(.5f, .6f, 3, .07f), Flash = Color.Lerp(tone, Shell.Pearl, .6f), FlashPower = .55f, FlashReach = .20f, LightTint = Color.Lerp(tone, Shell.Gold, .4f), LightPower = 1.5f, LightReach = 2.0f, Light = t => Mathf.Exp(-11 * t) });
            core = Shell.Card(Root.transform, "Ball", 2); Cue(0, "salute_ball", from, .9f, .94f + .02f * which, t => Path(from, way, Mathf.Min(t, ends))); Cue(ends, "salute_puff", end, .62f, .92f + .035f * which); this.ends = ends;
        }
        readonly float ends; protected override void Frame(float since, Vector3 eye, float share) { float fade = since < ends ? Mathf.Clamp01(since * 25) : 0; Shell.Glow(core, block, Path(foot, way, Mathf.Min(since, ends)), tone, 2.4f * fade, Mathf.Lerp(.07f, .85f, Mathf.Clamp01(since * 2.2f)), 4.0f * Mathf.Clamp01(since * 6), since, chance); }
    }
}
