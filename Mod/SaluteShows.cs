using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The firebird, the northern lights and the box of 36 shots.

    internal sealed class BirdLook : SaluteLook
    {
        internal const float Rise = 3.2f, Round = 15.5f, Leave = 3.6f, Flight_ = Rise + Round + Leave; internal override float Seconds => Fuse + Flight_ + 4; internal override float Leaves => Fuse;
        readonly Vector4[] way = new Vector4[32]; MeshRenderer bird, embers; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(), dust = new MaterialPropertyBlock(), card = new MaterialPropertyBlock(); readonly MeshRenderer halo;
        internal const float Cry = Fuse + Rise + 6.6f;
        internal BirdLook(Transform parent, Vector3 foot, int seed, Vector3 middle) : base(parent, foot, seed)
        {
            // Once round the yard it was lit in: the ring goes through a point near the guest who lit it.
            var rel = new Vector3(foot.x - middle.x, 0, foot.z - middle.z); float far = rel.magnitude, ring = Mathf.Clamp(far, 15, 21); var dir = far > 1 ? rel / far : Quaternion.Euler(0, chance * 360, 0) * Vector3.forward; var hub = new Vector3(foot.x, 0, foot.z) - dir * ring; if (far < 34) hub = Vector3.Lerp(hub, new Vector3(middle.x, 0, middle.z), .5f);
            float high = foot.y + 11.5f, start = Mathf.Atan2(dir.x, dir.z), hand = chance < .5f ? -1 : 1; Vector3 On(float a) => hub + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * ring;
            for (int i = 0; i < 32; i++)
            {
                float t = i / 31f * Flight_; Vector3 p; float roll;
                if (t < Rise) { float u = t / Rise, e = u * u * (1.6f - .6f * u); var a0 = foot + Vector3.up * .8f; var to = On(start + hand * .10f); var c = Vector3.Lerp(a0, to, e); float s = (1 - u) * u * 7; p = new Vector3(c.x, 0, c.z) + new Vector3(Mathf.Cos(start) * hand, 0, -Mathf.Sin(start) * hand) * -s; p.y = a0.y + (high - a0.y) * (1 - (1 - u) * (1 - u) * (1 - .15f * u)); roll = -hand * .35f * u; }
                else if (t < Rise + Round) { float u = (t - Rise) / Round; p = On(start + hand * (.10f + u * 6.45f)); p.y = high - 2.6f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * Mathf.PI) + 1.1f * Mathf.Sin(u * 9.4f); roll = -hand * (.35f + .22f * Mathf.Sin(u * 12.5f)); }
                else { float u = (t - Rise - Round) / Leave; p = On(start + hand * (6.55f + u * .75f)); p.y = high + .4f + 8 * u * u; roll = -hand * .35f * (1 - u); }
                way[i] = new Vector4(p.x, p.y, p.z, roll);
            }
            halo = Shell.Card(Root.transform, "Its light", 0); var mouth = foot + Vector3.up * .5f;
            Add(new Shell { Shape = "Fan", Joints = 8, At = Fuse, Over = 6, Centre = mouth, Fly = new Vector4(13, 2.2f, 5, .4f), Last = new Vector4(1.3f, .6f, .5f, 1), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.03f, .03f, 50, .8f), Burn = new Vector4(1.6f, 1.4f, 1, .3f), T0 = Shell.Amber, T1 = Shell.Amber, T2 = Shell.Amber, Mix = .9f, SparkCount = 700, Grain = new Vector4(.03f, 1.2f, 1.6f, 3), SparkBurn = new Vector4(1, .4f, 1, 0), S0 = Shell.Gold, S1 = Shell.Pearl, PuffCount = 12, Puff = new Vector4(1.6f, 1.6f, 6, .14f), Flash = Shell.Gold, FlashPower = 1.6f, FlashReach = 3, LightTint = Shell.Gold, LightPower = 2.4f, LightReach = 5, Light = t => Mathf.Exp(-1.8f * t) });
            Cue(Fuse, "salute_bird_rise", mouth, .9f, 1, At); Cue(Cry, "salute_bird_cry", At(Cry - Fuse), 1, 1, t => At(Cry - Fuse + t)); Cue(Fuse + Rise + Round + .3f, "salute_bird_gone", At(Rise + Round + .3f), .7f, 1, t => At(Rise + Round + .3f + t)); Loops.Add(new SaluteLoop { Clip = "salute_bird_wings", Now = t => (At(t - Fuse), .62f * Span(Fuse + .6f, Fuse + 2, t) * (1 - Span(Fuse + Rise + Round, Fuse + Flight_ - .8f, t)), 1) });
        }
        /// Where it is: the same bend through the same points as in the shader.
        internal Vector3 At(float t)
        {
            float k = Mathf.Clamp01(t / Flight_) * 31, f = k - Mathf.Floor(k); int i = (int)k; Vector3 P(int n) => way[Mathf.Clamp(n, 0, 31)]; Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2); return .5f * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f * f * f);
        }
        protected override void Frame(float since, Vector3 eye, float share)
        {
            float t = since - Fuse; bool on = t > 0 && t < Flight_ + 3; if (!on) { if (bird) bird.enabled = embers.enabled = halo.enabled = false; return; }
            if (!bird) { bird = SaluteArt.Draw(Root.transform, "Firebird", SaluteArt.Bird(), SaluteArt.Paint("SaluteBird", "bird")); embers = SaluteArt.Draw(Root.transform, "Embers", SaluteArt.Embers("bird", 3600), SaluteArt.Paint("SaluteBird", "embers", m => m.SetFloat("_Shed", 1))); }
            float open = Span(.25f, 2.2f, t), size = 1.3f * Mathf.Lerp(.25f, 1, Span(0, 1.9f, t)), gone = 1.25f * Span(Rise + Round, Flight_ - .2f, t), cry = Mathf.Exp(-Mathf.Abs(since - Cry - .4f) * 2.2f), bright = Span(0, .5f, t) * (1 + .7f * cry);
            foreach (var (b, r) in new[] { (block, bird), (dust, embers) }) { b.SetVectorArray("_Way", way); b.SetVector("_WayTime", new Vector4(Flight_, 0, 0, 0)); b.SetFloat("_Now", t); b.SetVector("_Wing", new Vector4(.95f, .52f, open, size)); b.SetVector("_Tail", new Vector4(1.15f, 1.15f, 0, 0)); b.SetFloat("_Gone", gone); b.SetFloat("_Burn", bright * (r == bird ? 1.15f : 1.2f)); b.SetFloat("_Floor", foot.y); b.SetFloat("_Share", share); r.SetPropertyBlock(b); r.enabled = true; } bird.enabled = gone < 1.24f;
            var at = At(t); float glow = bright * (1 - Span(Rise + Round + 1, Flight_, t)) * (.9f + .1f * Mathf.Sin(t * 5.97f)); var tone = new Color(1.5f, .62f, .16f); Shell.Glow(halo, card, at, tone, .055f * glow, 8, 0, t, chance); SaluteSky.Shine(at + Vector3.down * .5f, tone, 2.5f * glow, 7.5f, .10f);
        }
    }

    internal sealed class VeilLook : SaluteLook
    {
        internal const float Draws = 8.5f, Breathes = 62; internal override float Seconds => Fuse + Breathes + 1; internal override float Leaves => Fuse; readonly Vector4[] way = new Vector4[32]; MeshRenderer veil, embers; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(), dust = new MaterialPropertyBlock(), card = new MaterialPropertyBlock(); readonly MeshRenderer head, halo;
        internal VeilLook(Transform parent, Vector3 foot, int seed, Vector3 middle) : base(parent, foot, seed)
        {
            // Up from the snow, then in long bends over the estate: from where it was lit across the middle and beyond.
            var to = new Vector3(middle.x - foot.x, 0, middle.z - foot.z); var d = to.magnitude > 6 ? to.normalized : Quaternion.Euler(0, chance * 360, 0) * Vector3.forward; var n = new Vector3(d.z, 0, -d.x) * (chance < .5f ? 1 : -1); float reach = Mathf.Clamp(to.magnitude + 46, 62, 92);
            for (int i = 0; i < 32; i++) { float u = i / 31f, w = Mathf.Clamp01((u - .10f) / .90f), up = 1 - Mathf.Pow(1 - Mathf.Clamp01(u / .24f), 2.2f); var p = foot + d * (reach * w - 6 * Mathf.Sin(w * Mathf.PI)) + n * (19 * Mathf.Sin(w * 6.9f) * (.35f + .65f * w)); p.y = foot.y + .8f + 23.5f * up + 2.2f * Mathf.Sin(w * 8); way[i] = new Vector4(p.x, p.y, p.z, 0); }
            head = Shell.Card(Root.transform, "Comet", 2); halo = Shell.Card(Root.transform, "Its light", 0); var mouth = foot + Vector3.up * .5f; Cue(Fuse, "salute_comet", mouth, 1, 1, At);
            // The veil hums where it is being drawn, then its hum wanders along it, to one end and back.
            Loops.Add(new SaluteLoop { Clip = "salute_veil", Now = t => (At(t - Fuse < .92f * Draws ? t - Fuse : Draws * (.50f + .42f * Mathf.Cos((t - Fuse - .92f * Draws) * .16f))) + Vector3.up * 2, .5f * Span(Fuse + 2, Fuse + 9, t) * (1 - Span(Fuse + Breathes - 9, Fuse + Breathes - 1, t)), 1) });
        }
        Vector3 At(float t) { float k = Mathf.Clamp01(t / Draws) * 31, f = k - Mathf.Floor(k); int i = (int)k; Vector3 P(int m) => way[Mathf.Clamp(m, 0, 31)]; Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2); return .5f * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f * f * f); }
        /// Curtain and dust: when the comet rises, or long before that by whoever knows when it will (the great tree). Unseen until then.
        internal void Weave()
        {
            if (!veil) veil = SaluteArt.Draw(Root.transform, "Northern lights", SaluteArt.Veil(), SaluteArt.Paint("SaluteVeil", "veil", m => { m.SetColor("_Low", Low); m.SetColor("_Mid", Mid); m.SetColor("_High", High); m.SetVector("_Sheet", new Vector4(11.5f, 2.7f, .85f, 0)); }));
            if (!embers) embers = SaluteArt.Draw(Root.transform, "Its dust", SaluteArt.Embers("comet", 900), SaluteArt.Paint("SaluteBird", "embers", m => m.SetFloat("_Shed", 1)));
        }
        /// Still fit to be shown (its meshes and paints go when the goods' stage does).
        internal bool Whole => Root && veil && embers && veil.sharedMaterial && embers.sharedMaterial && veil.GetComponent<MeshFilter>().sharedMesh && embers.GetComponent<MeshFilter>().sharedMesh;
        internal static readonly Color Low = new Color(.16f, 1, .42f), Mid = new Color(.03f, .66f, .82f), High = new Color(.50f, .14f, 1);
        protected override void Frame(float since, Vector3 eye, float share)
        {
            float t = since - Fuse; bool on = t > 0 && t < Breathes; if (!on) { if (veil) veil.enabled = embers.enabled = head.enabled = halo.enabled = false; return; }
            Weave();
            float fade = Span(Breathes - 10, Breathes, t); block.SetVectorArray("_Way", way); block.SetVector("_WayTime", new Vector4(Draws, 0, 0, 0)); block.SetFloat("_Now", t); block.SetFloat("_Fade", fade); veil.SetPropertyBlock(block); veil.enabled = true;
            bool dusty = t < Draws + 2.6f; embers.enabled = dusty; if (dusty) { dust.SetVectorArray("_Way", way); dust.SetVector("_WayTime", new Vector4(Draws, 0, 0, 0)); dust.SetFloat("_Now", t); dust.SetVector("_Wing", new Vector4(0, 0, 1, 1)); dust.SetFloat("_Gone", 0); dust.SetFloat("_Burn", 1.3f); dust.SetFloat("_Floor", foot.y); dust.SetFloat("_Share", share); embers.SetPropertyBlock(dust); }
            var at = At(t); float comet = t < Draws ? Mathf.Clamp01(t * 5) * (1 - Span(Draws - .7f, Draws, t)) : 0; var tone = Color.Lerp(new Color(.55f, 1.4f, 1.0f), Shell.Pearl, .3f); Shell.Glow(head, card, at, tone, 2.6f * comet, .95f, 4, t, chance); Shell.Glow(halo, card, at, Turquoise, .30f * comet, 9, 0, t, chance); SaluteSky.Shine(at, Turquoise, 2.0f * comet, 7);
            for (int k = 0; k < 3; k++) { float when = Draws * (.30f + .27f * k), born = Span(when, when + 5, t) * (1 - fade); var hem = At(when); float breath = .72f + .28f * Mathf.Sin(t * .55f + k * 2.1f + when) * Mathf.Sin(t * .31f + k); SaluteSky.Shine(hem + Vector3.up * 2, Color.Lerp(Low, k == 1 ? High : Mid, .30f + .28f * Mathf.Sin(t * .21f + k * 1.7f)), .85f * born * breath, 17, .85f); }
        }
        static readonly Color Turquoise = new Color(.25f, 1.25f, 1.0f);
    }

    // Thirty-six shots that tell a small story in forty seconds: two who call to one another, a row of whistling dancers, the
    // crackle of a fire they meet at, a fan of all colours, three great flowers, and the new year written in the sky.
    internal sealed class BatteryLook : SaluteLook
    {
        internal const int Shots = 36; internal const float Story = 40, High = 25f; internal override float Seconds => Fuse + Story + 6; readonly List<Shell> digits = new List<Shell>(), rises = new List<Shell>(); readonly Vector3 box, right, ahead; Vector3 seen;
        /// When each tube goes off (the box shakes with it).
        internal readonly List<float> Fired = new List<float>();
        internal BatteryLook(Transform parent, Vector3 foot, float yaw, int seed) : base(parent, foot, seed)
        {
            var q = Quaternion.Euler(0, yaw, 0); right = q * Vector3.right; ahead = q * Vector3.forward; box = foot + Vector3.up * .22f; int n = 0; float t0 = Fuse + .2f;
            Vector3 Up(float lean, float high, float deep = 0) => box + right * Mathf.Sin(lean * Mathf.Deg2Rad) * high + Vector3.up * Mathf.Cos(lean * Mathf.Deg2Rad) * high + ahead * deep;
            // A tube: thump, comet, and what it carries bursts at the top.
            Vector3 Tube(float at, float lean, float high, float rise, Color tone, float power, float deep = 0) { var from = box + right * ((n % 6 - 2.5f) * .042f) + ahead * ((n / 6 - 2.5f) * .042f); var to = Up(lean, high, deep); n++; Fired.Add(t0 + at); var c = Add(Shell.Climb(from, to, t0 + at, rise, tone, power, .10f, foot.y)); c.SparkCount = 200; c.PuffCount = 5; Cue(t0 + at, "salute_thump", box, .8f, .92f + .02f * (n % 7)); Add(new Shell { Shape = "Fan", Joints = 4, At = t0 + at, Over = 1, Centre = from, X = right * .5f, Y = (to - from).normalized, Z = ahead * .5f, Fly = new Vector4(11, 6, 3, .2f), Last = new Vector4(.24f, .5f, .14f, .4f), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.012f, .02f, 60, .4f), Burn = new Vector4(1.5f, 3, 1, .3f), T0 = Shell.Gold, T1 = Shell.Gold, T2 = Shell.Gold, Mix = .8f, Flash = Shell.Pearl, FlashPower = 1.0f, FlashReach = .9f, LightTint = Shell.Gold, LightPower = 2.0f, LightReach = 2.6f, Light = t => Mathf.Exp(-9 * t) }); return to; }
            void Peony(float at, Vector3 c, Color tone, Color then, float size, float loud, string clip = "salute_pop") { Add(new Shell { Shape = "Ball", Joints = 9, At = t0 + at, Over = 7, Centre = c, Fly = new Vector4(size * 2.4f, 2.4f, 2.2f, .6f), Last = new Vector4(1.7f, .4f, .5f, .9f), Form = new Vector4(0, 1, 1, at % 1), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.07f, .04f, 30, .6f), Burn = new Vector4(1.4f, 1.1f, 1.8f, .25f), Turn = new Vector4(.5f, 1.1f, 99, 100), T0 = tone, T1 = then, T2 = then, Mix = .2f, SparkCount = 420, Grain = new Vector4(.045f, 1, 1, 2.2f), SparkBurn = new Vector4(.9f, .45f, 1.1f, 0), S0 = then, S1 = Shell.Pearl, PuffCount = 12, Puff = new Vector4(size * .9f, 4.5f, 8, .08f), Flash = Color.Lerp(tone, Shell.Pearl, .4f), FlashPower = 1.7f, FlashReach = 5, LightPower = 2.3f, LightReach = 10, Light = t => Mathf.Exp(-1.9f * t), Tone = t => Color.Lerp(tone, then, Span(.5f, 1.2f, t)) }); Cue(t0 + at, clip, c, loud, 1.1f - size * .02f); }
            void Crackle(float at, Vector3 c, Color tone) { Add(new Shell { Shape = "Palm", Joints = 16, At = t0 + at, Over = 7, Centre = c, Fly = new Vector4(20, 1.9f, 3.2f, .6f), Last = new Vector4(1.25f, .3f, .8f, 1.2f), Form = new Vector4(0, 1, 1, at % 1), Hold = new Vector4(99, 1, 0, foot.y), Size = new Vector4(.10f, .10f, 40, .85f), Burn = new Vector4(1.5f, .9f, 1.8f, .3f), T0 = tone, T1 = tone, T2 = tone, Mix = .7f, SparkCount = 520, SparkKind = 1, Grain = new Vector4(.09f, 1, 2.6f, 2), SparkBurn = new Vector4(1.3f, 1, 1, 0), S0 = tone, S1 = Shell.Pearl, PuffCount = 12, Puff = new Vector4(8, 5, 8, .08f), Flash = tone, FlashPower = 1.1f, FlashReach = 4, LightTint = Color.Lerp(tone, Shell.Pearl, .4f), LightPower = 2.0f, LightReach = 10, Light = t => Mathf.Exp(-2.4f * t) + (t > 1.05f && t < 1.9f ? .55f * Mathf.PerlinNoise(t * 60, at) : 0) }); Cue(t0 + at, "salute_pop", c, .55f, 1.15f); Cue(t0 + at + 1.05f, "salute_crackle", c, .8f); }
            // 1. Two voices, left and right.
            for (int k = 0; k < 6; k++) { float at = .4f + k * 1.15f, side = k % 2 == 0 ? -1 : 1; var tone = k % 2 == 0 ? Shell.Rose : Shell.Ice; var to = Tube(at, side * (25 - k * 1.5f), 18 + k * .7f, 1.0f, tone, .8f); Peony(at + 1.0f, to, tone, k % 2 == 0 ? Shell.Gold : Shell.Pearl, 6.2f, .62f); }
            // 2. Seven dancers go off one after another and whistle.
            for (int k = 0; k < 7; k++) { float at = 8.2f + k * .24f, lean = -30 + k * 10; var way = Quaternion.AngleAxis(-lean, ahead) * Vector3.up; var from = box; n++; Fired.Add(t0 + at); Add(new Shell { Shape = "One", Joints = 44, At = t0 + at, Over = 4.2f, Centre = from, X = right, Y = Shell.Side(way), Z = way, Fly = new Vector4(27, 1.05f, 5, .4f), Last = new Vector4(2.1f, 0, .75f, .7f), Form = new Vector4(1, 1, 1, k * .13f), Hold = new Vector4(1.25f, 2.4f, 0, foot.y), Size = new Vector4(.075f, .08f, 60, .75f), Burn = new Vector4(2.0f, 1.2f, 3, .2f), T0 = Shell.Pearl, T1 = Shell.Lemon, T2 = Shell.Lemon, Turn = new Vector4(.5f, 1.6f, 99, 100), Mix = .3f, SparkCount = 260, Grain = new Vector4(.032f, .9f, .9f, 2.6f), SparkBurn = new Vector4(1.1f, .4f, .8f, 0), S0 = Shell.Pearl, S1 = Shell.Pearl, LightTint = Shell.Pearl, LightPower = .8f, LightReach = 6, Light = t => t < 2 ? 1 : 0, Where = t => from + way * (27 / 1.05f * (1 - Mathf.Exp(-1.05f * t))) + Vector3.down * t * t }); Cue(t0 + at, "salute_whistle", from + way * 9, .42f, .92f + .055f * k); Cue(t0 + at, "salute_thump", box, .5f, 1.1f); }
            // 3. The fire they meet at.
            for (int k = 0; k < 5; k++) { float at = 13.4f + k * 1.3f; var to = Tube(at, new[] { -16f, 14, 0, -25, 24 }[k], 19.5f + (k == 2 ? 3 : 0), 1.0f, Shell.Amber, .9f); Crackle(at + 1.0f, to, k % 2 == 0 ? Shell.Amber : Shell.Gold); }
            // 4. A fan of all colours, back from right to left, faster and faster.
            for (int k = 0; k < 7; k++) { float at = 21.2f + 2.1f * (1 - Mathf.Pow(1 - k / 6f, 1.35f)) ; var tone = new[] { Shell.Violet, Shell.Ice, Shell.Turquoise, Shell.Mint, Shell.Lemon, Shell.Amber, Shell.Rose }[k]; var to = Tube(at, 36 - k * 12, 19, .9f, tone, .75f); Peony(at + .9f, to, tone, Color.Lerp(tone, Shell.Pearl, .35f), 4.6f, .45f); }
            // 5. Three great flowers, the last the greatest.
            for (int k = 0; k < 3; k++) { float at = 25.6f + k * 1.25f; var to = Tube(at, new[] { -19f, 19, 0 }[k], 22 + (k == 2 ? 4 : 0), 1.1f, Shell.Gold, 1); Peony(at + 1.1f, to, new[] { Shell.Pink, Shell.Turquoise, Shell.Pearl }[k], new[] { Shell.Violet, Shell.Ice, Shell.Gold }[k], k == 2 ? 12f : 9f, .9f, "salute_boom"); }
            // 6. Four pairs of comets take one another by the hand, and what they leave in the sky is the year.
            for (int k = 0; k < 4; k++) { float at = 30.4f + k * .16f; Tube(at, -45 + k * 30, 15, .8f, k % 2 == 0 ? Shell.Rose : Shell.Mint, .8f); }
            var year = TheYear.Digits();
            for (int k = 0; k < 4; k++)
            {
                float at = 31.5f + k * .34f; var c = Up(0, High) + right * ((k - 1.5f) * 6.6f); Tube(at, 0, High, 1.05f, Shell.Gold, .9f); rises.Add(shells[shells.Count - 2]); var tone = Color.Lerp(Shell.Gold, Shell.Pearl, .55f);
                var d = Add(new Shell { Shape = SaluteArt.DigitShape(year[k]), Joints = 6, At = t0 + at + 1.05f, Over = 9, Centre = c, Fly = new Vector4(1, 4.2f, 0, .12f), Last = new Vector4(6.2f - k * .34f, .12f, .11f, .8f), Form = new Vector4(2, .25f, 1, k * .2f), Hold = new Vector4(5.0f - k * .34f, 2.6f, .6f, foot.y), Size = new Vector4(.15f, .03f, 26, .1f), Burn = new Vector4(1.5f, 1.0f, 2.0f, .22f), T0 = Shell.Pearl, T1 = tone, T2 = Shell.Gold, Turn = new Vector4(.15f, .7f, 2.8f, 3.8f), Mix = .15f, SparkCount = 700, Grain = new Vector4(.05f, 1.2f, .5f, 1.7f), SparkBurn = new Vector4(.9f, .5f, 1.4f, 0), S0 = Shell.Gold, S1 = Shell.Pearl, Flash = Color.Lerp(tone, Shell.Pearl, .5f), FlashPower = 1.6f, FlashReach = 5, LightPower = 1.5f, LightReach = 12, LightSoft = .2f, Light = t => Mathf.Lerp(1, .55f, Span(0, .5f, t)) * (1 - Span(4.4f, 6.5f, t)), Tone = t => Color.Lerp(tone, Shell.Gold, Span(2.8f, 3.8f, t)) });
                digits.Add(d); Cue(t0 + at + 1.05f, "salute_boom", c, .85f, 1.0f + .04f * k); if (k == 3) Cue(t0 + at + 2.2f, "salute_glitter", c, .5f);
            }
        }
        protected override void Frame(float since, Vector3 eye, float share)
        {
            // The year stands square to each guest's own look: straight and upright, from whichever side of the yard and however near.
            var mid = box + Vector3.up * High; var z = mid - eye; if (z.sqrMagnitude < 1) return; z.Normalize(); var x = Vector3.Cross(Vector3.up, z); if (x.sqrMagnitude < .01f) return; x.Normalize(); if ((x - seen).sqrMagnitude < 1e-6f) return; seen = x; var up = Vector3.Cross(z, x); const float tall = 10.5f;
            for (int k = 0; k < digits.Count; k++) { var d = digits[k]; d.Centre = mid + x * ((k - 1.5f) * tall * .80f); d.Face(x * tall, up * tall, z * tall); rises[k].Face(d.Centre - rises[k].Centre, rises[k].Y, rises[k].Z); }
        }
    }
}
