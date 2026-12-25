using System.Collections.Generic;
using System.Runtime.CompilerServices;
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
        const float Skull = .28f, Air = .03f;
        // A costume ends where next to nothing of it is left above: the last tips of a plume, a spike or an antler, and the clear
        // corners of what is painted on a card, are thin air to whoever looks. So much of its surface may stand over that height,
        // so much is added again for the tips, and further than that the name never comes down below the very highest point.
        const float Tips = .02f, Tip = .045f, Deepest = .06f;
        const float Settle = 11;

        // Where the surface of a head part lies, from its real corners: learned while its mesh is read, for its box says little of
        // a slanting plume. Each slice holds the highest corner in it.
        readonly struct Slice { internal readonly Vector3 At; internal readonly float Area; internal Slice(Vector3 at, float area) { At = at; Area = area; } }
        static readonly ConditionalWeakTable<Mesh, Slice[]> Slices = new ConditionalWeakTable<Mesh, Slice[]>();
        static readonly List<(float height, float area)> found = new List<(float, float)>();
        internal static bool OfHead(string socket) => socket != null && socket.EndsWith("Head Top", System.StringComparison.Ordinal);
        internal static void Learn(Mesh mesh, Vector3[] at, int[] index)
        {
            if (!mesh || at.Length == 0 || index.Length < 3) return;
            float low = float.MaxValue, high = float.MinValue; foreach (var p in at) { low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y); }
            const int n = 64; var top = new Vector3[n]; var area = new float[n]; float step = Mathf.Max(high - low, 1e-4f) / n;
            for (int i = 0; i + 2 < index.Length; i += 3)
            {
                Vector3 a = at[index[i]], b = at[index[i + 1]], c = at[index[i + 2]]; float size = Vector3.Cross(b - a, c - a).magnitude * .5f; if (size <= 0) continue;
                var tip = a.y >= b.y && a.y >= c.y ? a : b.y >= c.y ? b : c; int k = Mathf.Clamp((int)(((a.y + b.y + c.y) / 3 - low) / step), 0, n - 1);
                if (area[k] == 0 || tip.y > top[k].y) top[k] = tip; area[k] += size;
            }
            int count = 0; foreach (var x in area) if (x > 0) count++;
            var slices = new Slice[count]; for (int k = 0, o = 0; k < n; k++) if (area[k] > 0) slices[o++] = new Slice(top[k], area[k]);
            Slices.Remove(mesh); Slices.Add(mesh, slices);
        }

        // By costume, in the rig's metres: the height of its top over the neck.
        static readonly Dictionary<int, float> Known = new Dictionary<int, float>();

        /// Of the last costume measured, for the probe: its very highest point, and what counts.
        internal static float Corner, Seen;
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
            float bare = Vector3.Dot(body.pose.Head - neck, up) * unit + Skull, highest = float.MinValue, all = 0; found.Clear();
            foreach (var part in body.hat)
            {
                if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                var place = part.transform.localToWorldMatrix; var filter = part.GetComponent<MeshFilter>(); var mesh = filter ? filter.sharedMesh : null;
                float Height(Vector3 p) => Vector3.Dot(place.MultiplyPoint3x4(p) - neck, up) * unit;
                if (mesh && Slices.TryGetValue(mesh, out var slices))
                {
                    float size = part.transform.lossyScale.y * unit; size *= size;
                    foreach (var slice in slices) { float h = Height(slice.At), of = slice.Area * size; found.Add((h, of)); all += of; highest = Mathf.Max(highest, h); }
                    continue;
                }
                var box = part.localBounds;
                for (int i = 0; i < 8; i++) highest = Mathf.Max(highest, Height(box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) * .5f - 1))));
            }
            float top = highest;
            if (all > 0)
            {
                found.Sort((a, b) => b.height.CompareTo(a.height)); float over = 0, seen = highest;
                foreach (var (height, area) in found) { seen = height; over += area; if (over > all * Tips) break; }
                top = Mathf.Clamp(seen + Tip, highest - Deepest, highest);
            }
            Corner = highest; Seen = top; top = Mathf.Max(top, bare);
            // (No costume is taller than this; a part still flying in from somewhere would be.)
            return Mathf.Min(top, 1.6f);
        }
    }
}
