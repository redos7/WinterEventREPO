using System;
using UnityEngine;
using P = StarlightCabaret.FoxPose;

namespace StarlightCabaret
{
    /// What she does on the spot, as postures over time. `Beat` 0..1 varies the same act, `Side` is -1 or 1.
    internal static class FoxActs
    {
        const float Tau = 6.2831853f;
        internal static float S(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        internal static float Bump(float a, float peak, float b, float x) => x < peak ? S(a, peak, x) : 1 - S(peak, b, x);
        static float Sin(float x) => Mathf.Sin(x * Tau);
        static float Cos(float x) => Mathf.Cos(x * Tau);
        const int FL = 0, FR = 1, HL = 2, HR = 3;

        // ---- the postures the rest is made of
        internal static P Stand(P p) { p.Neutral(); return p; }
        internal static P Sit(P p)
        {
            p.Neutral(); p[P.HipY] = -.238f; p[P.HipZ] = .028f; p[P.HipP] = -47; p[P.SpP] = 17; p[P.NeckP] = -10; p[P.HeadP] = 2;
            for (int s = 0; s < 2; s++) { float x = s == 0 ? -1 : 1; p.Put(s, new Vector3(.045f * x, 0, .180f)); p.Put(2 + s, new Vector3(.104f * x, 0, -.034f), -82); }
            p[P.TailP] = -4; p[P.TailC] = 0; p[P.TailT] = 38; p[P.TailS] = 23; return p;
        }
        internal static P Lie(P p)
        {
            p.Neutral(); p[P.HipY] = -.262f; p[P.HipZ] = .02f; p[P.HipP] = -14; p[P.SpP] = 9; p[P.NeckP] = 4; p[P.HeadP] = 4; p[P.Blade] = 6;
            for (int s = 0; s < 2; s++) { float x = s == 0 ? -1 : 1; p.Put(s, new Vector3(.058f * x, 0, .372f), -84); p.Put(2 + s, new Vector3(.112f * x, 0, -.070f), -84); }
            p[P.TailP] = 0; p[P.TailC] = 0; p[P.TailT] = 24; p[P.TailS] = 21; return p;
        }
        /// Asleep, nose under the brush.
        internal static P Curl(P p, float side)
        {
            p.Neutral(); p[P.HipY] = -.266f; p[P.HipZ] = .06f; p[P.HipX] = -.05f * side; p[P.HipP] = -6; p[P.HipT] = -38 * side; p[P.HipR] = -30 * side; p[P.SpT] = 104 * side; p[P.SpP] = 8; p[P.SpR] = 22 * side; p[P.NeckP] = 44; p[P.NeckT] = 60 * side; p[P.HeadP] = 24; p[P.HeadT] = 34 * side; p[P.HeadR] = 12 * side; p[P.Gaze] = 0;
            p[P.TailP] = -2; p[P.TailC] = 0; p[P.TailT] = -40 * side; p[P.TailS] = -21 * side; p[P.Ear] = .45f; p[P.EarO] = .2f; p[P.Lid] = 1; p[P.Blade] = 4;
            // Feet drawn in under her; she lies on them.
            p[P.Tuck] = 1; for (int s = 0; s < 2; s++) { float x = s == 0 ? -1 : 1; p.Put(s, new Vector3(.052f * x, 0, .30f), -80); p.Put(2 + s, new Vector3(.100f * x, 0, -.050f), -84); } return p;
        }
        internal static P Low(P p)
        {
            p.Neutral(); p[P.HipY] = -.118f; p[P.HipP] = 2; p[P.SpP] = 1; p[P.NeckP] = 30; p[P.HeadP] = 6; p[P.Blade] = 7; p[P.TailP] = -28; p[P.TailC] = 5; p.Move(FL, 0, 0, .03f); p.Move(FR, 0, 0, -.015f); p.Move(HL, 0, 0, .05f); p.Move(HR, 0, 0, .02f); return p;
        }
        static readonly P a = new P(), b = new P();

        /// How long an act takes when nobody says otherwise, seconds. The world has the same numbers.
        internal static P Pose(string act, float t, float span, float side, float beat, float clock, P p)
        {
            float left = span - t;
            switch (act)
            {
                default: Stand(p); Idle(p, clock, side); break;
                case "paw":
                {
                    // Stopped in mid step, one paw in the air: a fox that has heard something.
                    Stand(p); int leg = side < 0 ? FL : FR; float k = S(0, .22f, t) * S(0, .25f, left); p.Move(leg, 0, .092f * k, .035f * k, 62 * k); p[P.HipX] = -.008f * side * k; p[P.HipZ] = -.010f * k; p[P.NeckP] = -9 * k; p[P.HeadP] = 2; p[P.Ear] = -.35f * k; p[P.TailP] += 9 * k; break;
                }
                case "sit": Sit(p); Breathe(p, clock, 1); p[P.TailW] = 5 * beat * (.5f + .5f * Sin(clock * .11f)); break;
                case "lie": Lie(p); Breathe(p, clock, 1.2f); p[P.Lid] = .18f + .5f * S(3, 7, t) * (.5f + .5f * Sin(clock * .045f)); p[P.HeadP] += 7 * S(3, 7, t); p[P.EarO] = .25f * S(2, 5, t); break;
                case "curl":
                {
                    // Turns once on the spot (the plan's own yaw), lets herself down, tucks the nose in.
                    Lie(a); Curl(b, side); Stand(p); float down = S(0, .75f, t), tuck = S(.55f, 1.9f, t), wake = S(0, .9f, left); p.Mix(a, down).Mix(b, tuck * wake); p[P.Lid] = S(1.2f, 2.8f, t) * wake; Breathe(p, clock * .62f, 2.4f); p[P.EarO] += .12f * Bump(0, .06f, .3f, Mathf.Repeat(clock + beat * 5, 7.3f)); break;
                }
                case "sniff":
                {
                    Stand(p); float k = S(0, .45f, t) * S(0, .4f, left); a.Copy(p); a[P.HipP] = 5; a[P.SpP] = 13; a[P.HipY] = -.030f; a[P.HipZ] = .012f; a[P.NeckP] = 70; a[P.HeadP] = 47; a[P.Blade] = 9; a[P.Gaze] = .12f; a.Move(side < 0 ? FL : FR, 0, 0, .045f); a.Move(side < 0 ? FR : FL, 0, 0, -.02f); a[P.Ear] = .15f; a[P.TailP] = -26; p.Mix(a, k);
                    p[P.NeckT] += k * (14 * Sin(clock * .31f + beat) + 5 * Sin(clock * .83f)); p[P.HeadP] += k * 3.5f * Sin(clock * 1.7f); break;
                }
                case "listen":
                {
                    // Something runs under the snow. She stands like a post; only the head turns from ear to ear.
                    Stand(p); float k = S(0, .5f, t); p[P.HipZ] = .020f * k; p[P.HipP] = 3 * k; p[P.SpP] = 4 * k; p[P.NeckP] = 24 * k; p[P.HeadP] = 36 * k; p[P.Gaze] = .1f; p[P.Ear] = -.55f * k; p[P.TailP] = Mathf.Lerp(-58, -16, k); p[P.TailC] = 2; float q = t * .72f + beat; float turn = Step(q); p[P.HeadR] = 21 * turn * k * side; p[P.NeckT] = 7 * turn * k * side; p[P.HeadT] = 6 * turn * k * side; break;
                }
                case "crouch":
                {
                    // Gathers herself: hind feet under the belly, a wiggle of the rump, then everything holds its breath.
                    Low(p); float k = S(0, .35f, t), g = S(.25f, span * .8f, t), wig = S(.3f, .5f, t) * S(.12f, .3f, left); a.Copy(p); Stand(p); p.Mix(a, k); p[P.HipY] -= .030f * g; p[P.HipZ] -= .045f * g; p.Move(HL, 0, 0, .055f * g).Move(HR, 0, 0, .075f * g); p[P.HipT] = 6.5f * Mathf.Sin(t * 27) * wig; p[P.HipX] = .007f * Mathf.Sin(t * 27) * wig; p[P.NeckP] = 16; p[P.HeadP] = 24; p[P.Gaze] = .15f; p[P.Ear] = -.6f; p[P.TailP] = -14; p[P.TailW] = 7 * wig; break;
                }
                case "dive":
                {
                    // Head first in the drift up to the hips: the hind legs row in the air, find the snow, slip, row again.
                    p.Neutral(); float work = S(.10f, .45f, t), tug = S(-.1f, .5f, .9f - left); float wave = Sin(t * 1.55f), hard = .6f + .4f * Sin(t * .47f + beat); p[P.Rel] = 1; p[P.HipP] = 70 + 8 * wave * work * hard - 4 * tug; p[P.HipY] = -.030f + .026f * Mathf.Max(0, Sin(t * 1.55f + .2f)) * work; p[P.HipZ] = .085f - .030f * tug; p[P.SpP] = 6 + 10 * Sin(t * 1.55f + .18f) * work; p[P.SpT] = 13 * Sin(t * .83f) * work; p[P.HipT] = -8 * Sin(t * .83f) * work; p[P.HipR] = 9 * Sin(t * .83f + .1f) * work; p[P.NeckP] = 20 + 9 * wave * work; p[P.HeadP] = 14; p[P.Gaze] = 0; p[P.Ear] = 1; p[P.Lid] = 1;
                    p.Put(FL, new Vector3(-.05f, -.24f, .27f)); p.Put(FR, new Vector3(.05f, -.24f, .27f)); float air = work * (1 - tug) * S(.15f, .55f, .5f + .5f * Sin(t * .52f + .15f));
                    for (int i = 0; i < 2; i++) { float x = i == 0 ? -1 : 1, q = Mathf.Repeat(t * 2.7f + (i == 0 ? 0 : .46f) + beat, 1), kick = Bump(0, .30f, .85f, q); p.Put(2 + i, new Vector3(x * (.082f + .030f * kick * work), air * (.075f + .125f * kick) + (1 - air) * .045f * kick * work, -.200f - .035f * air - .120f * kick * work), 22 + 26 * air + 48 * kick * work); }
                    p[P.TailP] = 34 + 20 * Sin(t * 1.55f + .35f) * work; p[P.TailC] = 5 + 3 * wave; p[P.TailT] = 24 * Sin(t * .83f + .2f) * work; p[P.TailW] = 10 * work; break;
                }
                case "out":
                {
                    // Pulls: once, not yet; a second time, and out she comes, sits back on her haunches, snow on the nose. A sneeze. A shake of the head.
                    a.Copy(Pose("dive", 3f, 3.1f, side, beat, clock, p)); Stand(b); float first = Bump(0, .28f, .52f, t), k = S(.52f, .92f, t), back = Bump(.70f, .98f, 1.45f, t); b[P.HipP] = -3 - 13 * back; b[P.HipY] = -.045f - .055f * back; b[P.HipZ] = -.050f * back; b[P.NeckP] = -4; b.Move(HL, 0, 0, .05f).Move(HR, 0, 0, .05f); a[P.HipP] -= 12 * first; a[P.HipZ] -= .055f * first; a[P.HipY] -= .02f * first; p.Copy(a).Mix(b, k); float sn = t - 1.45f, sneeze = Bump(0, .30f, .42f, sn), blow = Bump(.36f, .44f, .82f, sn); p[P.HeadP] += -26 * sneeze * k + 38 * blow; p[P.NeckP] += -9 * sneeze + 25 * blow; p[P.SpP] += 6 * blow; p[P.HipY] -= .012f * blow; p[P.Lid] = Mathf.Max(Mathf.Max(1 - S(.85f, 1.1f, t), blow), .85f * sneeze); p[P.Jaw] = 15 * blow + 6 * sneeze; p[P.Nose] = sneeze; p[P.Ear] = (1 - S(.75f, 1.1f, t)) + .8f * blow; p[P.Gaze] = S(2.7f, 3.1f, t); p[P.Lick] = Bump(2.35f, 2.5f, 2.75f, t); if (blow <= 0 && sneeze <= 0) p[P.Jaw] = 5 * p[P.Lick];
                    float sh = S(2.80f, 2.92f, t) * (1 - S(3.3f, 3.6f, t)); p[P.HeadR] = 29 * Mathf.Sin(t * 33) * sh; p[P.HeadT] = 8 * Mathf.Cos(t * 33) * sh; p[P.EarO] = .7f * sh; p[P.Lid] = Mathf.Max(p[P.Lid], sh); break;
                }
                case "dig":
                {
                    Stand(p); float k = S(0, .35f, t) * S(0, .4f, left); a.Copy(p); a[P.HipP] = 13; a[P.SpP] = 17; a[P.HipY] = -.03f; a[P.HipZ] = -.012f; a[P.NeckP] = 62; a[P.HeadP] = 54; a[P.Gaze] = .1f; a[P.TailP] = 4; a[P.TailW] = 5; a[P.Blade] = 8; a.Move(HL, -.012f, 0, -.02f).Move(HR, .012f, 0, -.02f); p.Mix(a, k);
                    for (int i = 0; i < 2; i++) { float q = Mathf.Repeat(t * 3.3f + i * .5f, 1), pull = q < .55f ? q / .55f : 1 - (q - .55f) / .45f; float up = q < .55f ? 0 : Mathf.Sin((q - .55f) / .45f * Mathf.PI); p.Move(i, 0, (-.030f * (1 - up) + .055f * up) * k, (.105f - .17f * pull) * k, (q < .55f ? 24 : 58 * up) * k); }
                    p[P.HipX] = .006f * Sin(t * 3.3f) * k; p[P.SpR] = 5 * Sin(t * 3.3f + .25f) * k; p[P.HeadT] = 5 * Sin(t * 3.3f) * k; break;
                }
                case "bury":
                {
                    // Lays the thing down, then shoves snow over it with her nose, stroke by stroke, and looks round.
                    Stand(p); float k = S(0, .5f, t) * S(.0f, .5f, left); a.Copy(p); a[P.HipP] = 11; a[P.SpP] = 18; a[P.HipY] = -.035f; a[P.NeckP] = 74; a[P.HeadP] = 58; a[P.Gaze] = 0; a[P.TailP] = -18; a[P.Blade] = 9; a.Move(FL, 0, 0, .02f).Move(FR, 0, 0, -.03f); p.Mix(a, k); float q = Mathf.Repeat(Mathf.Max(0, t - .9f) * 1.35f, 1), shove = t > .9f && left > .5f ? Bump(0, .45f, 1, q) : 0; p[P.HipZ] += .034f * shove * k; p[P.HeadP] += -26 * shove * k; p[P.NeckP] += -5 * shove * k; p[P.NeckT] = 9 * k * (((int)(t * 1.35f)) % 2 == 0 ? 1 : -1) * (1 - shove); break;
                }
                case "shake":
                {
                    // From the nose to the tip of the brush, one after the other.
                    Stand(p); p[P.HipY] = -.03f; for (int i = 0; i < 4; i++) p.Move(i, i % 2 == 0 ? -.014f : .014f, 0, 0); float f = t * 31; float E(float d) => S(d, d + .16f, t) * (1 - S(d + .62f, d + .95f, t)); p[P.HeadR] = 34 * Mathf.Sin(f) * E(0); p[P.HeadP] = 12 * E(0); p[P.NeckP] = 14 * E(0); p[P.HeadT] = 8 * Mathf.Cos(f) * E(0); p[P.SpR] = 21 * Mathf.Sin(f - 1.6f) * E(.16f); p[P.HipR] = 11 * Mathf.Sin(f - 3f) * E(.30f); p[P.TailW] = 30 * E(.42f); p[P.TailP] = Mathf.Lerp(-58, -12, E(.4f)); p[P.EarO] = .9f * E(0); p[P.Lid] = E(-.05f); p[P.Gaze] = 1 - E(-.1f); p[P.Puff] = E(.1f) + .7f * S(.7f, 1.2f, t) * S(0, .3f, left); break;
                }
                case "roll":
                {
                    // Shoulder first into the snow, over on the back, wriggling with the legs in the air, and up again.
                    Lie(a); p.Copy(Stand(b)); float down = S(0, .5f, t), over = S(.45f, 1.05f, t) * S(.5f, 1.15f, left), up = S(0, .6f, left); p.Mix(a, down * up); if (over > 0)
                    {
                        b.Neutral(); b[P.HipY] = -.262f; b[P.HipR] = 168 * side; b[P.SpP] = -5; b[P.Rel] = 1; b[P.Air] = 1; b[P.NeckP] = 12; b[P.HeadP] = 20; b[P.HeadR] = 8 * side; b[P.TailP] = 6; b[P.TailC] = 2; b[P.Ear] = .5f; b[P.EarO] = .4f; b[P.Lid] = .75f; b[P.Gaze] = 0; b[P.Jaw] = 9; b[P.Lick] = .5f;
                        float w = t * 1.9f; b[P.SpT] = 21 * Sin(w); b[P.HipT] = -11 * Sin(w); b[P.SpR] = 12 * Sin(w + .2f); b[P.TailW] = 12; for (int i = 0; i < 4; i++) b.Put(i, P.Stand[i] + new Vector3((i % 2 == 0 ? -.02f : .02f), .085f + .035f * Sin(w * 1.5f + i * .29f), (i < 2 ? .02f : .06f) + .035f * Sin(w * 1.5f + i * .37f)), 48 + 14 * Sin(w * 1.5f + i * .3f)); p.Mix(b, over);
                    }
                    break;
                }
                case "stretch":
                {
                    // Down in front with the rump up and a yawn, then forward with the hind legs trailing.
                    Stand(p); float one = Bump(0, .75f, 1.75f, t), two = Bump(1.45f, 2.1f, 2.9f, t); Bow(a); a[P.TailW] = 0; a[P.TailP] = -6; a[P.TailC] = 12; a[P.NeckP] = -4; a[P.HeadP] = -10; a[P.Gaze] = .1f; p.Mix(a, one); p[P.Jaw] = 36 * Bump(.45f, .95f, 1.45f, t); p[P.Lick] = 1.1f * Bump(.6f, 1f, 1.45f, t); p[P.Lid] = Bump(.35f, .9f, 1.5f, t); p[P.EarO] = .7f * one; p[P.HipZ] += .085f * two; p[P.HipY] += -.02f * two; p[P.HipP] += -9 * two; p[P.SpP] += 6 * two; p[P.NeckP] += -16 * two; p[P.HeadP] += -10 * two; p.Move(side < 0 ? HL : HR, 0, .012f * two, -.115f * two, 40 * two); p[P.TailP] += 14 * two; break;
                }
                case "yawn":
                {
                    Sit(p); float y = Bump(.1f, .85f, 1.5f, t); p[P.HeadP] = 2 - 22 * y; p[P.NeckP] += -6 * y; p[P.Jaw] = 41 * y; p[P.Lick] = 1.3f * Bump(.3f, .95f, 1.35f, t) + .8f * Bump(1.6f, 1.75f, 2.0f, t); p[P.Lid] = Bump(0, .7f, 1.7f, t); p[P.EarO] = .75f * y; p[P.Ear] = .3f * y; p[P.Gaze] = 1 - .8f * y; Breathe(p, clock, 1); break;
                }
                case "chase":
                {
                    // Her own tail, of all things. The turning itself is the plan's yaw.
                    Stand(p); float k = S(0, .3f, t) * S(0, .35f, left); p[P.HipY] = -.04f * k - .014f; p[P.SpT] = 62 * side * k; p[P.HipT] = -16 * side * k; p[P.NeckT] = 72 * side * k; p[P.HeadT] = 30 * side * k; p[P.HeadP] = 16 * k; p[P.NeckP] = 22 * k; p[P.Gaze] = 1 - k; p[P.TailT] = -36 * side * k; p[P.TailS] = -9 * side * k; p[P.TailP] = -14; p[P.Jaw] = 9 * k * Mathf.Max(0, Sin(t * 2.4f)); p[P.Ear] = -.2f * k; break;
                }
                case "shame":
                {
                    // Nobody saw that. She sits, looks somewhere else, licks her nose, and peeps.
                    Sit(p); float k = S(.2f, .7f, t), peep = Bump(span * .52f, span * .60f, span * .74f, t); p[P.Ear] = .75f * k; p[P.EarO] = .35f * k; p[P.HeadT] = 58 * side * k * (1 - .85f * peep); p[P.HeadP] = 16 * k; p[P.NeckP] = 4; p[P.Gaze] = 0; p[P.Lick] = Bump(.8f, 1.0f, 1.25f, t) + Bump(span * .8f, span * .85f, span * .92f, t); p[P.Jaw] = 5 * p[P.Lick]; p[P.Lid] = .35f * k * (1 - peep); break;
                }
                case "bow":
                {
                    Stand(p); Bow(a); float k = S(0, .22f, t) * S(0, .22f, left); float hop = Mathf.Abs(Sin(t * 1.55f)) * S(.4f, .6f, t); p.Mix(a, k); p[P.HipY] += .022f * hop * k; p[P.HipX] = .012f * Sin(t * 1.55f) * k; p[P.HeadR] = 9 * Sin(t * .8f + beat) * k; break;
                }
                case "sing":
                {
                    // Nose to the northern lights.
                    Sit(p); float k = S(0, .8f, t) * S(0, .8f, left), call = Call(t, beat); p[P.NeckP] = Mathf.Lerp(-10, -34, k); p[P.HeadP] = Mathf.Lerp(2, -46, k) - 7 * call; p[P.Gaze] = 1 - k; p[P.Ear] = .55f * k; p[P.Lid] = .72f * k; p[P.Jaw] = 21 * call; p[P.TailW] = 2; Breathe(p, clock, 1); break;
                }
                case "reach":
                {
                    // All neck: the hind feet stay ready to be gone. Takes it with the very tips of her teeth.
                    Stand(p); float k = S(0, .9f, t) * S(.0f, .35f, left), hes = Bump(.9f, 1.15f, 1.5f, t); p[P.HipY] = -.05f * k - .014f; p[P.HipZ] = .055f * k - .045f * hes; p[P.HipP] = 5 * k; p[P.SpP] = -3 * k; p[P.NeckP] = 38 * k; p[P.HeadP] = 6 * k; p[P.Gaze] = .55f; p[P.Blade] = 5 * k; p.Move(side < 0 ? FL : FR, 0, 0, .06f * k); p.Move(HL, 0, 0, -.03f * k).Move(HR, 0, 0, -.045f * k); p[P.Ear] = .28f * k + .3f * hes; p[P.TailP] = -30; p[P.Jaw] = 13 * Bump(1.55f, 1.75f, 1.95f, t); break;
                }
                case "eat":
                {
                    Stand(p); float k = S(0, .4f, t) * S(0, .4f, left); p[P.HipP] = 4 * k; p[P.SpP] = 9 * k; p[P.NeckP] = 52 * k; p[P.HeadP] = 38 * k; p[P.Blade] = 6 * k; float toss = Bump(1.0f, 1.12f, 1.4f, Mathf.Repeat(t, 1.7f)); p[P.HeadP] -= 26 * toss * k; p[P.NeckP] -= 9 * toss * k; p[P.Jaw] = k * (9 * Mathf.Max(0, Sin(t * 3.1f)) + 11 * toss); p[P.Gaze] = .1f; p[P.Ear] = .2f; p[P.Lick] = .8f * Bump(span - .7f, span - .5f, span - .2f, t); break;
                }
                case "pet":
                {
                    // Under a hand she trusts: leans in, the eyes close, ears aside.
                    Sit(p); float k = S(0, .35f, t) * S(0, .5f, left); float push = Sin(t * .55f + .1f); p[P.HeadR] = 13 * side * k; p[P.HeadP] = -7 * k + 5 * push * k; p[P.HeadT] = 9 * side * k; p[P.NeckP] += -4 * k; p[P.Gaze] = 1 - .85f * k; p[P.Lid] = .93f * S(.25f, .8f, t) * S(0, .5f, left); p[P.EarO] = .85f * k; p[P.Ear] = .3f * k; p[P.SpR] = 5 * side * k; p[P.TailW] = 7 * k; p[P.Puff] = .5f * k; Breathe(p, clock, 1.4f); break;
                }
                case "snap":
                {
                    // A bubble, a snowflake: watches, up on her hind legs almost, and the teeth close on nothing.
                    Stand(p); float go = Bump(.34f, .55f, 1.05f, t), load = Bump(0, .3f, .5f, t); p[P.HipP] = -20 * go + 4 * load; p[P.HipY] = -.04f * load - .014f; p[P.SpP] = -9 * go; p[P.NeckP] = 10 * load - 30 * go; p[P.HeadP] = -22 * go - 9 * load; p.Move(FL, 0, .13f * go, .03f * go, 55 * go).Move(FR, 0, .10f * go, .05f * go, 48 * go); p[P.Jaw] = 30 * Bump(.36f, .50f, .56f, t); p[P.Lid] = .8f * Bump(.5f, .58f, .8f, t); p[P.TailP] = -20 - 14 * go; p[P.Gaze] = 1 - .7f * go; p[P.Lick] = .9f * Bump(1.2f, 1.35f, 1.6f, t); break;
                }
                case "tilt":
                {
                    Sit(p); float q = t * .55f + beat, turn = Step(q); p[P.HeadR] = 25 * turn * side * S(0, .3f, t); p[P.HeadP] = 5; p[P.Ear] = -.5f; Breathe(p, clock, 1); break;
                }
                case "gift":
                {
                    // Puts it down, pushes it nearer with her nose, steps back and looks up.
                    Stand(p); float k = Bump(0, .7f, 1.9f, t); p[P.HipP] = 9 * k; p[P.SpP] = 17 * k; p[P.NeckP] = 72 * k; p[P.HeadP] = 52 * k; p[P.HipY] -= .02f * k; p[P.HipZ] = .03f * Bump(.9f, 1.25f, 1.7f, t); p[P.Jaw] = 14 * Bump(.55f, .7f, 1.0f, t); p[P.Gaze] = 1 - k; float up = S(1.7f, 2.2f, t); p[P.HeadR] = 12 * side * up * (.5f + .5f * Sin(t * .3f)); p[P.TailW] = 9 * up; p[P.Ear] = -.4f * up; break;
                }
                case "lick":
                {
                    // Suddenly very busy with her own shoulder.
                    Sit(p); float k = S(0, .4f, t) * S(0, .4f, left); p[P.SpT] = 26 * side * k; p[P.NeckT] = 72 * side * k; p[P.HeadT] = 34 * side * k; p[P.NeckP] = 18 * k; p[P.HeadP] = 44 * k + 11 * Sin(t * 1.9f) * k; p[P.Lick] = k * (.7f + .7f * Sin(t * 1.9f + .2f)); p[P.Jaw] = 7 * k; p[P.Lid] = .7f * k; p[P.Gaze] = 1 - k; break;
                }
                case "scratch":
                {
                    // Curls round to the paw, since the paw will not come all the way to the ear.
                    Sit(p); float k = S(0, .45f, t) * S(0, .45f, left); int leg = side < 0 ? HL : HR; float beatIt = Mathf.Sin(t * 38), thump = beatIt * S(.4f, .6f, t) * S(.35f, .6f, left); p[P.HipR] = 15 * side * k; p[P.HipT] = -12 * side * k; p[P.SpT] = 58 * side * k; p[P.SpP] = 21 * k + 17 * (1 - k); p[P.SpR] = -8 * side * k; p[P.NeckP] = 30 * k - 10 * (1 - k); p[P.NeckT] = 24 * side * k; p[P.HeadR] = -40 * side * k + 3 * thump; p[P.HeadT] = 14 * side * k; p[P.HeadP] = 26 * k; p[P.Lid] = .85f * k; p[P.Gaze] = 1 - k; p[P.EarO] = .25f * k;
                    p.Move(leg, .040f * side * k, (.315f + .024f * thump) * k, (.185f + .026f * thump) * k, 38 * k + 9 * thump); p[P.Ear] = .3f * k + .12f * thump; break;
                }
            }
            return p;
        }

        internal static P Bow(P p)
        {
            p.Neutral(); p[P.HipP] = 25; p[P.SpP] = -6; p[P.HipY] = -.002f; p[P.HipZ] = -.055f; p[P.NeckP] = -8; p[P.HeadP] = -2; p[P.Ear] = -.45f; p[P.TailP] = 40; p[P.TailC] = 5; p[P.TailW] = 21; p[P.Blade] = 8; p[P.Jaw] = 9;
            for (int s = 0; s < 2; s++) { float x = s == 0 ? -1 : 1; p.Put(s, new Vector3(.068f * x, 0, .330f), -78); p.Put(2 + s, new Vector3(.080f * x, 0, -.245f)); } return p;
        }
        /// Holds, then goes over quickly to the other side.
        static float Step(float q) { int i = Mathf.FloorToInt(q); float u = S(.72f, 1f, q - i); float A(int n) => ((n * 7 + 3) % 5 - 2) * .5f; return Mathf.Lerp(A(i), A(i + 1), u); }
        /// The shape of her song: three calls, each a little longer.
        internal static float Call(float t, float beat) { float q = t - 1.1f, r = 0; float at = 0; for (int i = 0; i < 4; i++) { float len = .55f + .28f * i; r = Mathf.Max(r, Bump(at, at + len * .3f, at + len, q)); at += len + .62f + .2f * beat; } return r; }
        static void Breathe(P p, float clock, float much) { float b = Sin(clock * .42f); p[P.SpP] += .9f * b * much; p[P.HipY] += .0012f * b * much; p[P.NeckP] -= .6f * b * much; }
        static float Hash(int n) { unchecked { uint x = (uint)n * 747796405u + 2891336453u; x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u; return ((x >> 22) ^ x) / 4294967296f; } }
        /// Stays with something for a while, then changes to something else: the way an animal rests, never a swing to and fro.
        static float Moods(float clock, float every, int kind) { float q = clock / every + kind * .37f; int n = Mathf.FloorToInt(q); return Mathf.Lerp(Hash(n * 7 + kind * 131), Hash(n * 7 + 7 + kind * 131), S(.80f + .10f * Hash(n * 7 + 3), 1, q - n)); }
        static void Idle(P p, float clock, float side)
        {
            // One hip carries, the other leg rests on its toes; after a while they change. The head has its own affairs, the tip of the brush too.
            Breathe(p, clock, .8f); float w = Moods(clock, 4.7f, 1) * 2 - 1, rest = S(.35f, .8f, Mathf.Abs(w)); p[P.HipX] = .013f * w; p[P.HipR] = 2.6f * w; p[P.SpR] = -2.0f * w; p[P.HipY] -= .004f * rest; p.Move(w > 0 ? HL : HR, 0, 0, .022f * rest, 13 * rest); p[P.SpT] = 3 * (Moods(clock, 6.1f, 2) - .5f); p[P.NeckT] = 26 * (Moods(clock, 3.9f, 3) - .5f); p[P.HeadP] = 9 * (Moods(clock, 3.1f, 4) - .55f); p[P.HeadR] = 9 * (Moods(clock, 5.3f, 5) - .5f); p[P.NeckP] = 7 * (Moods(clock, 7.3f, 6) - .4f);
            p[P.TailW] = 1.5f; p[P.TailT] = 22 * (Moods(clock, 5.9f, 7) - .5f); p[P.TailC] += 3.2f * Bump(.62f, .70f, .86f, Mathf.Repeat(clock / 6.7f, 1));
        }

        // ---- on the move: phase = strides done, pace = 0..1 of the gait's own speed
        internal static P Go(FoxGait g, float phase, float pace, float seconds, float left, bool from, bool to, P p)
        {
            p.Neutral(); float k = Mathf.Clamp01(.25f + .75f * pace) * (from ? 1 : S(0, .22f, seconds)) * (to ? 1 : S(0, .25f, left)); float c = phase;
            // Turn and roll of the hips and of the shoulders, each on its own legs' beat; the back takes what lies between.
            void Girdles(float hipTurn, float hipRoll, float hipBeat, float chestTurn, float chestRoll, float chestBeat)
            {
                float ht = hipTurn * Sin(c - hipBeat + .25f), hr = -hipRoll * Sin(c - hipBeat - .05f), ct = chestTurn * Sin(c - chestBeat + .25f), cr = -chestRoll * Sin(c - chestBeat - .05f);
                p[P.HipT] = ht * k; p[P.HipR] = hr * k; p[P.SpT] = (ct - ht) * k; p[P.SpR] = (cr - hr) * k; p[P.NeckT] = -ct * .6f * k; p[P.HeadR] = -cr * .35f * k;
            }
            if (g == FoxGait.Walk)
            {
                // Hips and shoulders seesaw; the head nods into every step of a fore leg.
                Girdles(4.6f, 4.2f, 0, 4.0f, 3.6f, .25f); p[P.HipY] = -.020f + .0062f * Cos(2 * (c - .30f)) * k; p[P.HipP] = 1.8f * Cos(2 * (c - .30f)) * k; p[P.HipX] = -.0085f * Sin(c - .05f) * k; p[P.NeckP] = (19 + 3.6f * Cos(2 * (c - .36f))) * k; p[P.HeadP] = (8 + 2.2f * Cos(2 * (c - .44f))) * k; p[P.TailP] = -58 + 13 * k; p[P.TailC] = 5.5f; p[P.TailW] = 3; p[P.TailT] = 7 * Sin(c + .42f) * k;
            }
            else if (g == FoxGait.Trot)
            {
                // Floats: down on each diagonal pair, up between them; the head stays where it is and the brush streams out level.
                Girdles(4.2f, 2.4f, 0, 3.6f, 2.0f, .5f); float down = Cos(2 * (c - .185f)); p[P.HipY] = (-.030f - .0135f * down) * k; p[P.HipP] = (1.5f + 1.2f * Cos(2 * (c - .25f))) * k; p[P.NeckP] = (17 - 1.5f * down) * k; p[P.HeadP] = (7 - 1.6f * down) * k; p[P.TailP] = Mathf.Lerp(-58, -16 + 3.5f * Cos(2 * (c - .33f)), k); p[P.TailC] = 2.4f; p[P.TailW] = 2.5f; p[P.TailT] = 5 * Sin(c + .3f) * k; p[P.Blade] = 2; p[P.Ear] = (.10f + .05f * down) * k; p[P.EarO] = .05f * (1 + down) * k; p[P.Jaw] = 1.5f * k;
            }
            else if (g == FoxGait.Run)
            {
                // Hind feet, long flight, fore feet, gathered flight: the back opens and closes like a bow.
                float gather = Cos(c - .87f), fly = -Cos(2 * (c - .12f)), rock = Cos(c - .14f); p[P.HipY] = (-.034f + .026f * fly) * k; p[P.HipP] = (-3 - 14 * gather - 5 * rock) * k; p[P.SpP] = (5 + 27 * gather) * k; p[P.HipZ] = .022f * gather * k; p[P.NeckP] = (32 - 8 * gather + 5 * rock) * k; p[P.HeadP] = (11 - 4 * gather + 2 * rock) * k; p[P.TailP] = Mathf.Lerp(-58, -7 + 13 * Cos(c - .05f), k); p[P.TailC] = (.8f + 3.4f * Cos(c - .22f)) * k; p[P.Ear] = .72f * k; p[P.Blade] = 4 * k; p[P.Jaw] = 6 * k; p[P.Frown] = .3f * k; p[P.HipR] = 3 * Sin(c) * k;
            }
            else if (g == FoxGait.Bound)
            {
                float rock = Cos(c - .13f), over = Cos(c - .36f), gather = Cos(c - .86f); p[P.HipY] = (-.034f + .056f * over) * k; p[P.HipP] = (-1 - 17 * rock) * k; p[P.SpP] = (1 + 13 * gather) * k; p[P.NeckP] = (17 + 15 * rock) * k; p[P.HeadP] = (9 + 8 * rock) * k; p[P.TailP] = Mathf.Lerp(-58, -4 + 25 * Cos(c - .04f), k); p[P.TailC] = (2 + 5 * Cos(c - .22f)) * k; p[P.Ear] = (.2f + .25f * over) * k; p[P.Smile] = .5f * k; p[P.Jaw] = 5 * k; p[P.HipZ] = .02f * gather * k;
            }
            else if (g == FoxGait.Slink) { Low(a); a.Move(FL, 0, 0, -.03f).Move(FR, 0, 0, .015f).Move(HL, 0, 0, -.05f).Move(HR, 0, 0, -.02f); p.Mix(a, .85f * (from && to ? 1 : k > .3f ? 1 : k / .3f)); p[P.HipY] += .004f * Sin(c * 2) * k; p[P.HipT] = 3 * Sin(c + .3f) * k; p[P.SpT] = -5 * Sin(c + .3f) * k; p[P.TailP] = -66; p[P.TailC] = 8; p[P.Ear] = .45f; }
            else { Low(a); a.Move(FL, 0, 0, -.03f).Move(FR, 0, 0, .015f).Move(HL, 0, 0, -.05f).Move(HR, 0, 0, -.02f); a[P.HipY] = -.128f; a[P.HipP] = 3; a[P.NeckP] = 40; a[P.HeadP] = 12; p.Mix(a, from ? 1 : S(0, .4f, seconds)); p[P.HipT] = 2.4f * Sin(c + .3f) * k; p[P.SpT] = -4 * Sin(c + .3f) * k; p[P.Blade] = 9; p[P.TailP] = -24; p[P.TailC] = 3; p[P.Ear] = -.55f; p[P.TailW] = 2; }
            return p;
        }

        /// The ice has other plans: four legs go four ways, she sits down hard, turns a little as she slides, and looks as if she had meant it.
        internal static P Slip(float u, float t, float side, P p)
        {
            p.Neutral(); float go = S(0, .10f, u), down = S(.10f, .30f, u), row = go * (1 - S(.26f, .42f, u)), calm = S(.72f, 1, u); Sit(a); p[P.HipY] = -.05f * go; p[P.HipP] = -9 * go; p.Mix(a, down); p[P.Air] = 1 - calm; float w = Mathf.Sin(t * 21) * row;
            for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? -1 : 1; p.Move(i, x * (.045f + .025f * w * (i < 2 ? 1 : -1)) * go * (1 - calm), .030f * Mathf.Max(0, w * x) * row, (i < 2 ? .10f : .08f) * go * (1 - calm) + .05f * w * (i < 2 ? 1 : -1), (i < 2 ? -30 : 0) * go * (1 - calm)); }
            p[P.HipT] = 34 * side * S(.18f, .95f, u); p[P.SpT] = -14 * side * go * (1 - calm); p[P.HipR] = 11 * side * Mathf.Sin(t * 8) * row; p[P.NeckP] -= 9 * go * (1 - down); p[P.HeadP] -= 7 * row; p[P.Ear] = .75f * go * (1 - calm) + .1f; p[P.Brow] = go * (1 - calm); p[P.Jaw] = 7 * row; p[P.TailP] = Mathf.Lerp(p[P.TailP], 24, go * (1 - down)); p[P.TailT] += 40 * side * Mathf.Sin(t * 9) * row; p[P.Gaze] = .4f; return p;
        }
        /// The high leap, u 0..1 through the air: nose up, over the top, straight down.
        internal static P Leap(float u, float side, P p)
        {
            p.Neutral(); p[P.Air] = 1; p[P.Rel] = S(.45f, .8f, u); float up = 1 - S(0, .5f, u), down = S(.42f, .95f, u); p[P.HipY] = 0; p[P.HipP] = -46 * up + 64 * down; p[P.SpP] = 9 * up + 15 * down - 20 * Bump(.05f, .3f, .6f, u); p[P.NeckP] = Mathf.Lerp(0, 52, S(.1f, .6f, u)) * (1 - down) + 12 * down; p[P.HeadP] = Mathf.Lerp(8, 60, S(.05f, .5f, u)) * (1 - down) + 8 * down; p[P.Gaze] = 0; p[P.Ear] = -.5f + 1.5f * down; p[P.Lid] = S(.88f, 1, u);
            for (int i = 0; i < 2; i++) { float x = i == 0 ? -1 : 1; p.Put(i, new Vector3(.045f * x, .10f * (1 - down) + .05f * down, .245f + .09f * down), 62 * (1 - down) + 8 * down); float tr = 1 - S(.3f, .75f, u); p.Put(2 + i, new Vector3(.070f * x, .02f + .10f * down, -.30f * tr + -.20f * (1 - tr) - .06f * Bump(0, .12f, .4f, u)), 62 * tr + 34 * (1 - tr)); }
            p[P.TailP] = Mathf.Lerp(-30, 26, S(.2f, .8f, u)); p[P.TailC] = 4; p[P.TailT] = 9 * side * Bump(.1f, .4f, .8f, u); return p;
        }
    }
}
