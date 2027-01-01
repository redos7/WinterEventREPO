using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    /// A sound of a firework: when it leaves its place. How long it is on its way to an ear is the listener's affair (SaluteSound.cs).
    internal struct SaluteCue { internal float At, Level, Pitch; internal string Clip; internal Vector3 From; /** Of what flies: where it is so many seconds after it began to sound. */ internal Func<float, Vector3> Way; }
    /// One that lasts: where it is, how loud, how high, at any moment.
    internal sealed class SaluteLoop { internal string Clip; internal Func<float, (Vector3 at, float level, float pitch)> Now; }

    // One burst (or one climbing star): its numbers are given to the chip once, after that only its age. Its draws exist only
    // while it can be seen.
    internal sealed class Shell
    {
        internal string Shape; internal int Joints = 8, SparkCount, PuffCount; internal float At, Over = 4;
        internal Vector3 Centre, X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        internal Vector4 Fly = new Vector4(10, 2, 2, .6f), Last = new Vector4(1.4f, .3f, .6f, 1), Form = new Vector4(0, 1, 1, 0), Hold = new Vector4(99, 1, 0, -100), Size = new Vector4(.06f, .04f, 40, .7f), Burn = new Vector4(1, 1, 1, .2f), Turn = new Vector4(99, 100, 99, 100);
        internal Color T0 = Color.white, T1 = Color.white, T2 = Color.white; internal float Mix = .4f;
        internal float SparkKind; internal Vector4 Grain = new Vector4(.05f, 1, 1.2f, 2.4f), SparkBurn = new Vector4(1, .4f, 1.3f, 0); internal Color S0 = new Color(1, .7f, .35f), S1 = new Color(1, .92f, .75f);
        internal Vector4 Puff; internal Color Flash; internal float FlashPower, FlashReach = 4, Halo;
        internal Color LightTint = Color.white; internal float LightPower, LightReach = 12, LightSoft; internal Func<float, float> Light; internal Func<float, Color> Tone; internal Func<float, Vector3> Where;
        MeshRenderer stars, sparks, puffs, flash, halo; MaterialPropertyBlock a, b, c; readonly MaterialPropertyBlock card = new MaterialPropertyBlock(); bool drawn; float shareSet = -1;
        static int Id(string n) => Shader.PropertyToID(n);
        static readonly int AtId = Id("_At"), XId = Id("_AxisX"), YId = Id("_AxisY"), ZId = Id("_AxisZ"), FlyId = Id("_Fly"), LastId = Id("_Last"), FormId = Id("_Form"), HoldId = Id("_Hold"), SizeId = Id("_Size"), BurnId = Id("_Burn"), TurnId = Id("_Turn"), T0Id = Id("_Tone0"), T1Id = Id("_Tone1"), T2Id = Id("_Tone2"), MixId = Id("_Mix"), KindId = Id("_Kind"), GrainId = Id("_Grain"), PuffId = Id("_Puff"),
            ReachId = Id("_Reach"), LevelId = Id("_Level"), AgeId = Id("_Age"), SeedId = Id("_Seed"), ModeId = Id("_Mode");
        internal static int Drawn;

        // (w 1: few tails, so none has to be dimmed where they meet.)
        Vector4 Up4(Vector3 y) => new Vector4(y.x, y.y, y.z, Shape is "One" or "Fan" or "Palm" or "Ring" ? 1 : 0);
        MaterialPropertyBlock Block() { var m = new MaterialPropertyBlock(); m.SetVector(XId, X); m.SetVector(YId, Up4(Y)); m.SetVector(ZId, Z); m.SetVector(FlyId, Fly); m.SetVector(LastId, Last); m.SetVector(HoldId, Hold); return m; }
        internal static MeshRenderer Card(Transform root, string name, int mode) => ShowCard(root, name, SaluteArt.Paint("SaluteGlow", "glow " + mode, m => m.SetFloat(ModeId, mode)));
        static MeshRenderer ShowCard(Transform root, string name, Material paint) { var r = ShowArt.Card(root, name, paint, 400); r.enabled = false; return r; }
        internal static void Glow(MeshRenderer r, MaterialPropertyBlock block, Vector3 at, Color tint, float level, float reach, float dots, float age, float seed)
        {
            bool on = level > .003f; if (r.enabled != on) r.enabled = on; if (!on) return; r.transform.position = at; block.SetColor(T0Id, tint); block.SetFloat(LevelId, level); block.SetVector(ReachId, new Vector4(reach, dots, 0, 0)); block.SetFloat(AgeId, age); block.SetFloat(SeedId, seed); r.SetPropertyBlock(block);
        }
        void Begin(Transform root)
        {
            drawn = true; if (Shape != null) { stars = SaluteArt.Draw(root, Shape, SaluteArt.Stars(Shape, Joints), SaluteArt.Paint("SaluteStars")); a = Block(); a.SetVector(SizeId, Size); a.SetVector(BurnId, Burn); a.SetVector(TurnId, Turn); a.SetVector(T0Id, T0); a.SetVector(T1Id, T1); a.SetVector(T2Id, T2); a.SetFloat(MixId, Mix); }
            if (SparkCount > 0) { sparks = SaluteArt.Draw(root, "Sparks", SaluteArt.Sparks(Shape ?? "Crystal", SparkCount), SaluteArt.Paint("SaluteSparks")); b = Block(); b.SetFloat(KindId, SparkKind); b.SetVector(GrainId, Grain); b.SetVector(BurnId, SparkBurn); b.SetVector(T0Id, S0); b.SetVector(T1Id, S1); }
            if (PuffCount > 0) { puffs = SaluteArt.Draw(root, "Smoke", SaluteArt.Puffs(PuffCount), SaluteArt.Paint("SaluteSmoke")); c = Block(); c.SetVector(PuffId, Puff); }
            if (FlashPower > 0) flash = Card(root, "Flash", 1); if (Halo > 0) halo = Card(root, "Halo", 0);
        }
        void End() { drawn = false; shareSet = -1; foreach (var r in new[] { stars, sparks, puffs, flash, halo }) if (r) { r.gameObject.SetActive(false); if (Application.isPlaying) UnityEngine.Object.Destroy(r.gameObject); else UnityEngine.Object.DestroyImmediate(r.gameObject); } stars = sparks = puffs = flash = halo = null; }
        /// Changed after it began (digits turn to whoever looks).
        internal void Face(Vector3 x, Vector3 y, Vector3 z) { X = x; Y = y; Z = z; foreach (var m in new[] { a, b, c }) if (m != null) { m.SetVector(XId, x); m.SetVector(YId, Up4(y)); m.SetVector(ZId, z); } }
        internal Vector3 Head(float age)
        {
            if (Form.x > 2.5f) { float u = Mathf.Clamp01(age / Fly.x), s = u * (1.62f - .62f * u), w = age * Fly.z * 6.2832f + Form.w * 40, y = Fly.y * u * (1 - .4f * u); return Centre + X * s + (Y * Mathf.Cos(w) + Z * Mathf.Sin(w)) * y; } return Where != null ? Where(age) : Centre;
        }
        internal void Draw(Transform root, float since, float share)
        {
            float age = since - At; if (age <= 0 || age > Over) { if (drawn) End(); return; } if (!drawn) Begin(root);
            var at = new Vector4(Centre.x, Centre.y, Centre.z, age); bool told = share != shareSet; shareSet = share; var form = new Vector4(Form.x, Form.y, Form.z * share, Form.w); float lives = Last.x * (1 + Last.y * .5f) + Last.z; 
            if (stars) { bool on = age < lives; stars.enabled = on; if (on) { a.SetVector(AtId, at); if (told) a.SetVector(FormId, form); stars.SetPropertyBlock(a); Drawn++; } }
            if (sparks) { bool on = SparkKind > 1.5f || age < lives + 2; sparks.enabled = on; if (on) { b.SetVector(AtId, at); if (told) b.SetVector(FormId, form); sparks.SetPropertyBlock(b); Drawn++; } }
            if (puffs) { puffs.enabled = true; c.SetVector(AtId, at); if (told) c.SetVector(FormId, form); puffs.SetPropertyBlock(c); Drawn++; }
            var head = Head(age); float light = Light != null ? Light(age) : Mathf.Exp(-3.2f * age), burst = Mathf.Exp(-9 * age); var tone = Tone != null ? Tone(age) : LightTint;
            if (flash) Glow(flash, card, Centre, Flash, FlashPower * burst, FlashReach * (.75f + 1.4f * age), 0, age, Form.w); if (halo) Glow(halo, card, head, tone, light * Halo, LightReach * 1.1f, 0, age, Form.w);
            SaluteSky.Shine(head, tone, LightPower * light, LightReach, LightSoft); if (FlashPower > 0) SaluteSky.Shine(Centre, Flash, LightPower * 1.6f * burst, LightReach * 1.15f, LightSoft * .5f);
        }
        internal void Drop() { if (drawn) End(); }
        internal static Vector3 Side(Vector3 v) { var s = Vector3.Cross(v, Vector3.up); return s.sqrMagnitude > 1e-4f ? s.normalized : Vector3.right; }

        // ---- the makers of what is needed again and again
        internal static readonly Color Gold = new Color(1.45f, .68f, .17f), Pearl = new Color(1.3f, 1.12f, .85f), Rose = new Color(1.5f, .10f, .26f), Ice = new Color(.22f, .75f, 1.5f), Mint = new Color(.12f, 1.35f, .50f), Violet = new Color(.62f, .22f, 1.55f), Amber = new Color(1.5f, .42f, .06f), Turquoise = new Color(.06f, 1.15f, 1.05f), Lemon = new Color(1.35f, 1.2f, .22f), Pink = new Color(1.5f, .36f, .78f);
        internal static Shell Climb(Vector3 from, Vector3 to, float at, float seconds, Color tone, float power, float wobble, float floor)
        {
            var way = to - from; var y = Side(way); return new Shell
            {
                Shape = "Comet", Joints = 34, At = at, Over = seconds + 6, Centre = from, X = way, Y = y, Z = Vector3.Cross(way.normalized, y), Fly = new Vector4(seconds, wobble, 1.4f, .5f), Last = new Vector4(seconds, 0, .85f, 1.1f), Form = new Vector4(3, .4f, 1, ShowArt.Hash(from.x + at)), Hold = new Vector4(99, 1, 0, floor), Size = new Vector4(.055f, .16f, 70, .9f) * Mathf.Sqrt(power),
                Burn = new Vector4(1.7f, 1.5f, 3, .3f), T0 = tone, T1 = tone, T2 = tone, Mix = .85f, SparkCount = 520, Grain = new Vector4(.032f, .95f, 1.0f, 3.2f), SparkBurn = new Vector4(1.1f, .25f, .9f, 0), S0 = Color.Lerp(tone, Color.white, .4f), S1 = Pearl, PuffCount = 16, Puff = new Vector4(.9f, 1.7f, 6.5f, .07f),
                LightTint = Color.Lerp(tone, new Color(1, .62f, .3f), .5f), LightPower = 1.1f * power, LightReach = 5.5f, Light = t => t < seconds ? Mathf.Clamp01(t * 6) * (.85f + .15f * Mathf.Sin(t * 57)) : Mathf.Exp(-14 * (t - seconds)), Halo = .22f
            };
        }
    }

    // A firework that a guest has lit: a function of the seconds since the match, nothing else.
    internal abstract class SaluteLook
    {
        internal const float Fuse = 2.4f;
        internal readonly GameObject Root; internal readonly List<SaluteCue> Cues = new List<SaluteCue>(); internal readonly List<SaluteLoop> Loops = new List<SaluteLoop>(); protected readonly List<Shell> shells = new List<Shell>(); protected readonly Vector3 foot; protected readonly float chance;
        /// Seconds from the match until nothing of it is left.
        internal abstract float Seconds { get; }
        /// The rocket is gone from its stick after this (0: it stays where it stands).
        internal virtual float Leaves => 0;
        internal virtual Shell Flight => null;
        protected SaluteLook(Transform parent, Vector3 foot, int seed) { Root = new GameObject("Salute"); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0; this.foot = foot; chance = ShowArt.Hash(seed * .731f + 3); }
        protected Shell Add(Shell s) { shells.Add(s); return s; }
        protected void Cue(float at, string clip, Vector3 from, float level, float pitch = 1, Func<float, Vector3> way = null) => Cues.Add(new SaluteCue { At = at, Clip = clip, From = from, Level = level, Pitch = pitch, Way = way });
        internal void Draw(float since, Vector3 eye, float share) { Frame(since, eye, share); foreach (var s in shells) s.Draw(Root.transform, since, share); }
        protected virtual void Frame(float since, Vector3 eye, float share) { }
        internal virtual void Drop() { foreach (var s in shells) s.Drop(); if (!Root) return; /* (whoever leaves the level finds it gone already) */ Root.SetActive(false); if (Application.isPlaying) UnityEngine.Object.Destroy(Root); else UnityEngine.Object.DestroyImmediate(Root); }
        protected static float Ease(float x) => ShowArt.Ease(x);
        protected static float Span(float a, float b, float x) => ShowArt.Span(a, b, x);
        internal static SaluteLook Make(int kind, Transform parent, Vector3 foot, float yaw, int seed, Vector3 middle) => kind switch
        {
            41 => new BloomLook(parent, foot, seed), 42 => new WillowLook(parent, foot, seed), 43 => new FlakeLook(parent, foot, yaw, seed), 44 => new BirdLook(parent, foot, seed, middle), 45 => new VeilLook(parent, foot, seed, middle), 46 => new GalaxyLook(parent, foot, yaw, seed), 47 => new BatteryLook(parent, foot, yaw, seed), 48 => new VolleyLook(parent, foot, yaw, seed), _ => null
        };
    }
}
