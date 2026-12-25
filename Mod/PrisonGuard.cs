using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The Nutcracker. The server says what he does and since when (Server/src/prison_work.rs); how it looks is here. He is
    // turned wood on pins, so he goes stiffly, turns as a whole and claps his jaw.
    internal sealed class PrisonGuard
    {
        internal struct Now
        {
            internal string State;
            internal ulong From, Until;
            internal Vector3 At, To;
        }

        internal readonly PrisonFigure Figure;
        internal readonly Transform Hand;
        /// What is heard: which sound, where in the mine, how loud.
        internal Action<string, Vector3, float> Heard = (_, __, ___) => { };
        float yaw = 180, walked;
        int step, done;
        ulong from;

        internal PrisonGuard(PrisonFigure figure)
        {
            Figure = figure;
            Hand = new GameObject("Lamp hand").transform;
            Hand.SetParent(figure["foreR"], false);
            Hand.localPosition = new Vector3(.150f, -.262f, .02f);
        }

        static float Bump(float t, float at, float half) => Mathf.Max(0, 1 - Mathf.Abs(t - at) / half);
        static float Hold(float t, float a, float b, float ease = .25f) => Mathf.SmoothStep(0, 1, (t - a) / ease) * Mathf.SmoothStep(0, 1, (b - t) / ease);
        /// The beats of a gesture that have come since the last frame, each once.
        bool Beat(float t, params float[] at)
        {
            if (done >= at.Length || t < at[done]) return false;
            bool late = t > at[done] + .3f;
            done++;
            return !late;
        }

        internal void Tick(Now now, double tick, float hz, Vector3? look, float dt)
        {
            var f = Figure;
            float t = Mathf.Max(0, (float)((tick - now.From) / hz)), clock = Time.time;
            if (now.From != from) { from = now.From; done = 0; }
            var at = Vector3.Lerp(now.At, now.To, now.State == "walk" ? PrisonRules.Way(tick, now.From, now.Until) : 1);
            var before = f.Root.localPosition;
            float moved = Vector3.Distance(new Vector3(before.x, 0, before.z), at);
            bool walking = now.State == "walk" && moved > 1e-4f;
            float want = walking ? Mathf.Atan2(now.To.x - now.At.x, now.To.z - now.At.z) * Mathf.Rad2Deg : 0;
            if (now.State == "nod") want = 40;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 230 * dt);
            float face = 0;
            if (look is Vector3 seen)
            {
                face = Mathf.DeltaAngle(yaw, Mathf.Atan2(seen.x - at.x, seen.z - at.z) * Mathf.Rad2Deg);
                face = Mathf.Abs(face) > 115 ? 0 : Mathf.Clamp(face, -72, 72);
            }

            // Every step is the same length, whatever his pace: the feet do not slide.
            const float Pace = .58f;
            walked = moved > 1.5f ? 0 : walked + moved;
            float leg = walking ? (float)Math.Tanh(2.4f * Mathf.Sin(walked / Pace * Mathf.PI)) : 0;
            if (walking && Mathf.FloorToInt(walked / Pace + .5f) != step) { step = Mathf.FloorToInt(walked / Pace + .5f); Heard("step", at, .5f); }
            float lift = walking ? .028f * Mathf.Abs(Mathf.Cos(walked / Pace * Mathf.PI)) : 0;

            f.Ease = 1 - Mathf.Exp(-dt * 17);
            f.Root.localPosition = at;
            f.Root.localRotation = Quaternion.Euler(0, yaw, leg * 3.2f);
            Vector3 body = default, head = new Vector3(0, face, 0), armL = new Vector3(leg * -20, 0, 6), foreL = new Vector3(-12, 0, 0);
            Vector3 armR = new Vector3(-34 + leg * 6, 0, 0), foreR = new Vector3(-26, 0, 0);
            float jaw = 0, legL = leg * -24, legR = leg * 24, rise = lift;
            switch (now.State)
            {
                case "look":
                    body.y = face * .18f; head.y = face * .82f;
                    head.x = 5 + 2 * Mathf.Sin(clock * 1.3f);
                    jaw = 11 * Hold(t, 1.1f, 1.45f, .1f);
                    if (Beat(t, 1.3f)) Heard("clack", at, .35f);
                    break;
                case "nod":
                    float deep = Mathf.SmoothStep(0, 1, t / 3.5f), breath = Mathf.Sin(clock * 1.5f);
                    body.x = 9 * deep + 1.6f * breath; head = new Vector3(26 * deep + 4 * breath, -8 * deep, 12 * deep);
                    armL = new Vector3(-4, 0, 3); jaw = 7 * deep + 3 * breath * deep;
                    break;
                case "wake":
                    float start = Mathf.Exp(-t * 3.4f);
                    rise += .11f * Bump(t, .16f, .16f); body.x = -9 * start; head = new Vector3(-16 * start, 14 * Mathf.Sin(t * 17) * start, 0);
                    armL = new Vector3(-52 * start, 0, -34 * start); jaw = 24 * start;
                    if (Beat(t, .05f, .32f)) Heard(done == 1 ? "clack" : "step", at, .8f);
                    break;
                case "rap":
                    float raps = Bump(t, .34f, .16f) + Bump(t, .74f, .16f) + Bump(t, 1.14f, .16f);
                    armL = new Vector3(-74 - 26 * raps, 14, 0); foreL = new Vector3(-32 + 26 * raps, 0, 0);
                    body.x = 6; head.x = 7; jaw = 15 * raps;
                    if (Beat(t, .34f, .74f, 1.14f)) Heard("bars", at + new Vector3(-.3f, 1.5f, .6f), .8f);
                    break;
                case "stamp":
                    float up = Bump(t, .22f, .2f) + Bump(t, .66f, .2f) + Bump(t, 1.10f, .2f);
                    legR = -46 * up; body = new Vector3(-3 * up, 0, 4 * up); head.x = 8; jaw = 20 * up;
                    armL = new Vector3(12, 0, -16 * up);
                    if (Beat(t, .42f, .86f, 1.30f)) Heard("stomp", at, .9f);
                    break;
                case "salute":
                    float s = Hold(t, .1f, 2.2f, .2f);
                    armL = Vector3.Lerp(armL, new Vector3(-58, 0, -66), s); foreL = Vector3.Lerp(foreL, new Vector3(-96, 0, 34), s);
                    body.x = -4 * s; head.x = -3 * s; rise += .012f * s;
                    if (Beat(t, .22f, 2.2f)) Heard("clack", at, .6f);
                    break;
                case "door":
                    float key = Hold(t, .05f, 1.15f, .22f), swing = Hold(t, .95f, 2.5f, .3f);
                    armL = Vector3.Lerp(armL, new Vector3(-66, 20, 0), Mathf.Max(key, swing * .8f)); foreL = new Vector3(-18, 0, 38 * Mathf.Sin(t * 9) * key);
                    body.x = 7 * key; head = new Vector3(14 * key, -10 * key, 0);
                    if (Beat(t, .15f)) Heard("keys", at + Vector3.up, .8f);
                    break;
                case "crack":
                    float bite = Hold(t, .05f, 1.5f, .3f), after = t > 1.2f ? Mathf.Exp(-(t - 1.2f) * 4) : 0, laugh = Hold(t, 1.5f, 2.7f, .15f);
                    armL = Vector3.Lerp(armL, new Vector3(-70, 26, 0), bite); foreL = Vector3.Lerp(foreL, new Vector3(-82, 0, 0), bite);
                    head = new Vector3(-10 * bite + 24 * after, 0, 0); body.x = -5 * bite + 9 * after;
                    jaw = t < 1.2f ? 34 * Mathf.SmoothStep(0, 1, t / .7f) : 14 * laugh * Mathf.Abs(Mathf.Sin(t * 15));
                    rise += .05f * after;
                    if (Beat(t, 1.6f, 1.82f, 2.04f, 2.26f)) Heard("clack", at + Vector3.up * 1.6f, .5f);
                    break;
            }
            f.Shift("root", Vector3.up * rise);
            f.Turn("spine", body.x, body.y, body.z); f.Turn("head", head.x, head.y, head.z); f.Turn("jaw", jaw);
            f.Turn("armL", armL.x, armL.y, armL.z); f.Turn("foreL", foreL.x, foreL.y, foreL.z);
            f.Turn("armR", armR.x, armR.y, armR.z); f.Turn("foreR", foreR.x, foreR.y, foreR.z);
            f.Turn("legL", legL); f.Turn("legR", legR);
            // The lamp hangs, whatever the arm does.
            Hand.rotation = f.Root.rotation * Quaternion.Euler(3 * Mathf.Sin(clock * 2.1f) + leg * 7, 0, 2 * Mathf.Sin(clock * 1.7f));
        }
    }
}
