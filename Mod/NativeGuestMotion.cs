using System;
using UnityEngine;

namespace StarlightCabaret
{
    /// Where another player on foot is drawn between two words from the world, and whether they are in the air.
    /// Compiled by the mod and by Authoring/motion-audit, which runs it against the real server.
    ///
    /// Drawn where the world has them by now, all but the last 20 ms: the newest place is carried on by the speed sent
    /// with it for as long as it is old by now, at most a fifth of a second. Slowing down they are carried on slowing at
    /// the rate seen. A new word is a new place to carry on from: the step from where the old one had got to is faded out.
    ///
    /// Whether they stand is read off the ground under the feet, as the stock game's own grounded flag is, never off
    /// the vertical speed: running down a slope is not falling, and the top of a jump is not standing.
    internal sealed class NativeGuestMotion
    {
        /// The ground straight down from a point of the frame the motion is in (a carriage's own, or the estate's).
        internal delegate bool GroundQuery(int deck, Vector3 from, Vector3 up, float length, out float distance, out Vector3 normal);

        const float MostAhead = .2f, Behind = .02f, Fade = .06f, Gravity = 9.81f, AirGravity = Gravity + 30f / 2;
        // The ray starts over the soles (under the lowest crawler's back) and looks this far under them.
        const float Over = .35f, Under = .45f;
        // A round foot on a slope stands a little over the point straight under it (Rest).
        // Off the ground: this far over it, or leaving it faster than any step or slope lifts a walker (a jump starts at 8 m/s).
        const float Clear = .3f, Leap = 3.5f, Touch = .06f, Rest = .03f;

        internal GroundQuery Ground;
        internal Func<ulong, float> Age;
        internal Func<Vector3, Quaternion> Frame;
        internal float TickHz = 50;

        internal int Deck { get; private set; } = -1;
        internal bool Active { get; private set; }
        /// In the air as drawn: from the leap until the drawn feet are back on the ground.
        internal bool Air { get; private set; }
        /// They left the ground by a jump, not off an edge.
        internal bool Leapt { get; private set; }
        /// The vertical speed as drawn.
        internal float Rise { get; private set; }

        Vector3 sent, speed, normal;
        ulong sentTick, quietSince;
        float brake, gap;
        bool leaping, hasGround, probed, known;
        Vector3 probedAt, knownAt;
        ulong probedTick;
        float knownAge;

        /// The place in the newest word.
        internal Vector3 Sent => sent;

        internal void Stop() { known = probed = false; Active = false; Air = false; leaping = false; }

        /// A new word from the world; false if it is the one already known.
        internal bool Word(int deck, Vector3 at, Vector3 pace, ulong tick)
        {
            if (Active && tick == sentTick && deck == Deck) return false;
            if (deck != Deck) { brake = 0; Active = false; leaping = probed = false; Deck = deck; }
            var up = UpAt(at);
            float before = Flat(speed, up).magnitude, now = Flat(pace, up).magnitude;
            float rate = (now - before) / Mathf.Max(1, (long)tick - (long)sentTick) * TickHz;
            // (Once slowing, slowing on at the rate seen while each word is slower than the last.)
            brake = Active && tick > sentTick && before - now >= .6f && rate < -2 ? rate : Active && brake < 0 && now < before ? brake : 0;
            sent = at; speed = pace; sentTick = tick;
            float rise = Vector3.Dot(pace, up);
            // (Somebody standing still is not looked under again at every word, only twice a second.)
            if (!probed || (at - probedAt).sqrMagnitude > 1e-6f || leaping || Mathf.Abs(rise) > .3f || tick >= probedTick + (ulong)(TickHz * .5f))
            {
                hasGround = Probe(at, up, out gap, out normal);
                probed = true; probedAt = at; probedTick = tick;
            }
            known = false;
            // How fast they leave the ground itself: on a slope the ground rises under them.
            float leaving = rise - (hasGround ? Climb(pace, up) : 0);
            if (!Active || Mathf.Abs(rise) > .5f) quietSince = tick;
            // Held up by something this client has no ground for (another player's head, a thing it draws elsewhere).
            bool held = tick >= quietSince + (ulong)(TickHz * .12f);
            if (leaping) leaping = !held && !(hasGround && gap < Touch && leaving < 1);
            else if (!held && (!hasGround || gap > Clear || leaving > Leap)) { leaping = true; Leapt = leaving > 1.2f; }
            Active = true;
            return true;
        }

        /// Where they are by now, in their frame (`Deck`).
        internal Vector3 Now()
        {
            // (Asked for more than once a frame.)
            float age = Age(sentTick);
            if (!known || age != knownAge) { knownAt = At(age); knownAge = age; known = true; }
            return knownAt;
        }

        Vector3 At(float age)
        {
            float t = Mathf.Min(age - Behind, MostAhead), ahead = Mathf.Max(t, 0);
            var up = UpAt(sent);
            float rise = Vector3.Dot(speed, up);
            var flat = Flat(speed, up);
            float pace = flat.magnitude, run = pace * t;
            if (brake < 0 && pace > .05f && t > 0) run = t < pace / -brake ? pace * t + brake * t * t / 2 : pace * pace / (-2 * brake);
            var at = pace > .05f ? sent + flat / pace * run : sent;
            float share = pace > .05f ? run / pace : 0;
            if (leaping)
            {
                float height = rise * ahead - AirGravity * ahead * ahead / 2;
                Rise = rise - AirGravity * ahead;
                Air = true;
                // (Looked for from as high as the fall began: a word a fifth of a second old falls through a storey.)
                float drop = Mathf.Max(0, -height);
                if (Rise <= 0 && Probe(at + up * height, up, out float over, out _, drop) && over <= .01f)
                {
                    // The world's next word will have them down: the picture lands where its own feet meet the ground.
                    height -= over;
                    Air = false;
                }
                return at + up * height;
            }
            Air = false; Rise = 0;
            if (!hasGround || pace <= .3f && Mathf.Abs(rise) <= .3f) return at;
            // On the ground they follow it, but come down no faster than a body falls: over the head of a slope or off
            // a step the world has them in the air for a moment too.
            float fall = rise * ahead - Gravity * ahead * ahead / 2, rest = Mathf.Min(gap, Rest), floor = Climb(flat, up) * share - (gap - rest);
            // (The plane under the last word ends somewhere: the ground at the new place is believed.)
            if (Probe(at + up * floor, up, out float off, out _)) floor -= off - rest;
            return at + up * Mathf.Max(floor, fall);
        }

        Vector3 UpAt(Vector3 at) => Deck >= 0 ? Vector3.up : Frame(at) * Vector3.up;
        static Vector3 Flat(Vector3 v, Vector3 up) => v - up * Vector3.Dot(v, up);
        // How fast the ground under them rises at this pace.
        float Climb(Vector3 pace, Vector3 up)
        {
            float upright = Vector3.Dot(normal, up);
            return upright > .5f ? -Vector3.Dot(normal, Flat(pace, up)) / upright : 0;
        }
        bool Probe(Vector3 feet, Vector3 up, out float over, out Vector3 face, float higher = 0)
        {
            over = 0; face = up;
            if (Ground == null || !Ground(Deck, feet + up * (Over + higher), up, Over + higher + Under, out float distance, out face)) return false;
            over = distance - Over - higher;
            return true;
        }
    }
}
