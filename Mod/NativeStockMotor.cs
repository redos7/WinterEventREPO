using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The stock game's walking as the Event Server does it (Server/src/motor.rs, of which this is the
    // port, number for number): intent in fixed 20 ms steps whatever the frame rate, two smoothings in
    // the frame of the view (they turn with the mouse at once), an impulse on a body of mass 2 (the only
    // inertia in the world), a sprint that ramps from 2 to 5 m/s, and a slide when one crouches out of it.
    // The state travels with every acknowledgement, so the client goes on from exactly where the server is.
    internal sealed class NativeStockMotor
    {
        internal const float Step = .02f;
        // On ice (ours, not the stock game's): this much of the gap closed a step instead of half, and with
        // nothing asked this much of the speed kept a step instead of none.
        internal const float IceGain = .035f, IceGlide = .985f;
        internal const int Size = 18;
        // 0,1 intent and 2,3 filtered (view's frame: x right, z forward); 4,5 velocity (world); 6 sprint
        // ramp; 7 phase; 8 idle; 9,10 slide as it began, 11,12 as it fades; 13 slide time left; 14 time since
        // sprinting left; 15 can slide; 16 sprinting; 17 time before a body nothing drives stops "moving".
        internal readonly float[] S = new float[Size];
        internal NativeStockMotor() { S[8] = 1; }
        internal void Reset() { Array.Clear(S, 0, Size); S[8] = 1; }
        internal void Load(float[] wire) { Array.Copy(wire, S, Size); }
        internal bool Sliding => S[13] > 0;
        internal bool Sprinting => S[16] > 0;
        internal float SprintRamp => S[6];
        internal Vector2 Speed => new Vector2(S[4], S[5]);

        /// Advances by `dt`; returns how far the body is carried over the ground (world x, z).
        internal Vector2 Advance(Vector2 keys, float yaw, bool crouch, bool sprint, bool grounded, float dt, bool ice = false)
        {
            var displacement = Vector2.zero; float turn = yaw * (Mathf.PI / 180f), sin = Mathf.Sin(turn), cos = Mathf.Cos(turn); var s = S;
            while (dt > .000001f)
            {
                float h = Mathf.Min(dt, Step - s[7]);
                displacement.x += s[4] * h; displacement.y += s[5] * h; s[7] += h; dt -= h;
                if (s[7] < Step - .000001f) continue;
                s[7] = 0;
                Update(keys, sin, cos, crouch, sprint, grounded, ice);
            }
            return displacement;
        }
        /// One of the world's ticks of the legs (motor.rs, one fixed step), given the body's velocity in S[4], S[5]: the
        /// velocity the stock impulse gives the body for the step to come (in S[4], S[5]).
        internal void Tick(Vector2 keys, float yaw, bool crouch, bool sprint, bool grounded, bool ice = false)
        {
            float turn = yaw * (Mathf.PI / 180f);
            Update(keys, Mathf.Sin(turn), Mathf.Cos(turn), crouch, sprint, grounded, ice);
        }
        void Update(Vector2 keys, float sin, float cos, bool crouch, bool sprint, bool grounded, bool ice)
        {
            var s = S;
            {
                bool pressed = keys.x * keys.x + keys.y * keys.y > .01f;
                float speed = Mathf.Sqrt(s[4] * s[4] + s[5] * s[5]);
                if (sprint && !crouch) { if (speed > .01f) { s[16] = 1; s[14] = .5f; } }
                else
                {
                    if (s[14] > 0) { s[14] -= Step; if (s[14] <= 0) { s[14] = 0; s[15] = 0; } }
                    s[6] = 0; s[16] = 0;
                }
                if (crouch) s[16] = 0;
                if (!pressed) s[6] = 0;
                float wantX = 0, wantZ = 0;
                if (s[16] > 0)
                {
                    float pace = 2 + 3 * s[6]; s[6] = Mathf.Min(1, s[6] + 10 * Step);
                    wantX = keys.x * pace; wantZ = keys.y * pace; s[9] = s[11] = wantX; s[10] = s[12] = wantZ; s[15] = 1; s[13] = 0;
                }
                else if (crouch)
                {
                    if (s[15] > 0) { s[15] = 0; s[13] = .5f; }
                    if (s[13] > 0) { wantX += s[11]; wantZ += s[12]; s[11] -= s[9] * Step; s[12] -= s[10] * Step; s[13] = Mathf.Max(0, s[13] - Step); }
                    wantX += keys.x; wantZ += keys.y;
                }
                else { wantX = keys.x * 2; wantZ = keys.y * 2; s[13] = 0; }
                if (s[8] > 0) { s[0] = wantX; s[1] = wantZ; } else { s[0] += (wantX - s[0]) * .2f; s[1] += (wantZ - s[1]) * .2f; }
                if (s[0] * s[0] + s[1] * s[1] > .01f)
                {
                    s[8] = 0; s[2] += (s[0] - s[2]) * .2f; s[3] += (s[1] - s[3]) * .2f;
                    float worldX = s[2] * cos + s[3] * sin, worldZ = -s[2] * sin + s[3] * cos;
                    float gain = ice && grounded ? IceGain : .5f;
                    s[4] += (worldX - s[4]) * gain; s[5] += (worldZ - s[5]) * gain; s[17] = .1f;
                }
                else
                {
                    s[8] = 1; s[2] = 0; s[3] = 0;
                    if (grounded && ice) { s[4] *= IceGlide; s[5] *= IceGlide; if (s[4] * s[4] + s[5] * s[5] < .0025f) { s[4] = 0; s[5] = 0; } }
                    else if (grounded) { s[4] = 0; s[5] = 0; }
                    if (s[17] > 0) { s[17] -= Step; if (s[17] <= 0) { s[17] = 0; s[16] = 0; } }
                }
            }
        }
    }
}
