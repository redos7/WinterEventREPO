using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Where a guest's name stands: right over the top of the costume, above the body and not the head. The head tips back
    // with every word spoken, nods, turns and leans, and the hat with it; none of that is the guest going anywhere. So the
    // costume's height over the neck is measured once, with the head level, and put on the height the neck has in the
    // stance the guest is in. What is left to follow is the body itself: walking, jumping, sitting down, falling over.
    internal sealed class GuestCrown
    {
        // The stock rig's neck over its soles, in its own metres, measured on the stand: 1.236 standing, breathing by a
        // centimetre about that. Crouched (and seated) and crawling it is at .54, bent forward: the costume tops out lower.
        const float Standing = 1.236f, Crouched = .46f, Crawling = .46f;
        // Fallen over there is no up and down of a costume: a little over the middle of the body, however it rolls.
        const float Fallen = .55f, Middle = .45f;
        // A bare robot's crown over its eyes, and the air over any costume.
        const float Skull = .28f, Air = .055f;
        const float Settle = 11;

        // By costume, in the rig's metres: the height of its top over the neck.
        static readonly Dictionary<int, float> Known = new Dictionary<int, float>();

        float height, over, settled, next;
        int costume = int.MinValue, frame = -1;
        bool measured, placed;
        Vector3 at, last, slip;
        bool wasDown;

        internal struct Body
        {
            internal Transform rig;
            internal NativeGuestPose pose;
            internal Transform jaw;
            internal List<MeshRenderer> hat;
            internal int costume, stance;
            internal bool dressed;
            internal float scale;
            /// The soles, or where they would be under a body rolling about; and the way up.
            internal Vector3 feet, up;
        }

        internal Vector3 Over(in Body body)
        {
            if (frame == Time.frameCount) return at;
            if (body.costume != costume) { costume = body.costume; measured = false; over = Skull; settled = Time.unscaledTime + 1.2f; next = 0; }
            // A costume just put on takes a moment to stand as it will: hair and plumes rise. The highest it was seen in its first
            // second, standing, counts from then on for everybody who wears it.
            if (!measured)
            {
                if (Known.TryGetValue(costume, out float known)) { over = known; measured = true; }
                else if (body.dressed && Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + .15f;
                    over = Mathf.Max(over, Measure(body));
                    if (body.stance != 0) settled = Time.unscaledTime + .5f;
                    else if (Time.unscaledTime >= settled) { Known[costume] = over; measured = true; }
                }
            }
            bool down = body.stance == 3;
            float wants = down ? Fallen + Middle : (body.stance == 2 ? Crawling : body.stance == 1 ? Crouched : Standing) + over;
            float dt = Time.unscaledDeltaTime, ease = 1 - Mathf.Exp(-Settle * dt);
            height = placed ? Mathf.Lerp(height, wants, ease) : wants;
            // Going down and getting up change what the body is measured from: carried over, not jumped.
            if (placed && down != wasDown && (last - body.feet).sqrMagnitude < 4) slip = last - body.feet;
            wasDown = down;
            slip *= 1 - ease;
            last = body.feet + slip;
            placed = true;
            frame = Time.frameCount;
            return at = last + body.up * ((height + Air) * body.scale);
        }

        // With every steering joint and the jaw at rest, as the game's own animator leaves them.
        static float Measure(in Body body)
        {
            using var rest = body.pose.Rest(body.jaw);
            var neck = body.pose.HeadPivot;
            var up = body.rig.up;
            float unit = 1 / Mathf.Max(.01f, body.scale);
            float top = Vector3.Dot(body.pose.Head - neck, up) * unit + Skull;
            foreach (var part in body.hat)
            {
                if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                var box = part.localBounds;
                var place = part.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) * .5f - 1));
                    top = Mathf.Max(top, Vector3.Dot(place.MultiplyPoint3x4(corner) - neck, up) * unit);
                }
            }
            // (No costume is taller than this; a part still flying in from somewhere would be.)
            return Mathf.Min(top, 1.6f);
        }
    }
}
