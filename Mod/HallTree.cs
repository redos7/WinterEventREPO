using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The Christmas tree of the hall. The map's own fir is a few flat skirts; this one is grown here:
    // a trunk, whorls of arching boughs (each a spray of three fronds, so it has depth from every side),
    // enamelled glass, gold pendants and a string of pearls under a scalloped satin
    // ribbon, a velvet skirt, parcels at the foot and a star on the leader. The map's fir and its lamp
    // spiral are hidden; FestiveLights takes the lamp seats from here.
    internal static class HallTree
    {
        internal const float Tall = 4.3f, Radius = 1.4f, Low = .62f;
        internal static bool Shown; internal static int Boughs, Ornaments, Triangles;

        sealed class Part
        {
            internal readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); internal readonly List<Vector2> U = new List<Vector2>(); internal readonly List<int> T = new List<int>();
            internal int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n); U.Add(uv); return V.Count - 1; }
            /// A triangle seen from both sides.
            internal void Leaf(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); T.Add(a); T.Add(c); T.Add(b); }
            internal void Face(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
        }

        /// How far the tips of the boughs stand from the trunk at a height above the floor.
        internal static float Envelope(float y) => y >= Tall ? .03f : Radius * Mathf.Pow(Mathf.Clamp01(1 - (y - Low) / (Tall - Low)), .86f) + .04f;

        /// Where lamp number k of n sits: evenly over the canopy, on the tips of the boughs.
        internal static Vector3 LampSeat(int k, int n)
        {
            float u = (k + .5f) / n, t = 1 - Mathf.Sqrt(1 - u), y = Low + .10f + t * (Tall - .10f - Low), a = k * 2.39996323f;
            float r = Envelope(y) * (1.005f + .032f * Mathf.Sin(k * 12.9898f));
            return new Vector3(r * Mathf.Cos(a), y + .04f, r * Mathf.Sin(a));
        }

        /// The middle of the star's head above the foot of the tree.
        internal static Vector3 Star => new Vector3(0, Tall + .27f, 0);

        /// (2.34.40) grown a part a step (HallStaging); grown(null) is not called when the map has no fir
        internal static System.Collections.IEnumerator Raise(Transform venue, List<UnityEngine.Object> owned, Action<Transform> grown)
        {
            Shown = false;
            var old = venue.Find("Noel decorated fir"); if (!old) yield break;
            var random = new System.Random(2412);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var root = new GameObject("Hall tree").transform; root.SetParent(venue, false); root.localPosition = new Vector3(old.localPosition.x, 0, old.localPosition.z);
            var block = new MaterialPropertyBlock(); var like = old.GetComponent<MeshRenderer>(); if (like) like.GetPropertyBlock(block);

            // ---- needles ------------------------------------------------------------------------
            var fir = new Part();
            // Dark mass inside, so the window never shows through the boughs.
            {
                const int sides = 14; int apex = fir.Add(new Vector3(0, Tall * .93f, 0), Vector3.up, new Vector2(.02f, .125f));
                for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2 / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); fir.Add(d * (Radius * .50f) + Vector3.up * (Low + .12f), (d + Vector3.up * .4f).normalized, new Vector2(.02f, .125f)); }
                for (int i = 0; i < sides; i++) fir.Face(apex, apex + 1 + (i + 1) % sides, apex + 1 + i);
            }
            const int levels = 16; int boughs = 0;
            for (int level = 0; level < levels; level++)
            {
                float t = level / (levels - 1f), height = Low + (Tall - .34f - Low) * Mathf.Pow(t, .93f), reach = Envelope(height);
                int count = Mathf.Max(5, Mathf.RoundToInt(Mathf.PI * 2 * reach / .50f)); float turn = R(0, Mathf.PI * 2);
                for (int pass = 0; pass < 2; pass++)
                {
                    // The second pass fills the canopy behind the tips with shorter boughs between the long ones.
                    int n = pass == 0 ? count : Mathf.Max(4, count * 3 / 4);
                    for (int i = 0; i < n; i++)
                    {
                        float a = turn + (i + (pass == 0 ? 0 : .5f) + R(-.22f, .22f)) * Mathf.PI * 2 / n;
                        float far = reach * (pass == 0 ? R(.90f, 1.05f) : R(.52f, .70f)), tipY = height + R(-.05f, .05f) + (pass == 0 ? 0 : .16f);
                        // Low boughs hang from higher on the trunk; the top ones reach up.
                        float rootY = Mathf.Clamp(tipY + Mathf.Lerp(.34f, -.52f, Mathf.Pow(t, 1.25f)) * (pass == 0 ? 1 : .8f), .78f, Tall - .16f);
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        Vector3 from = dir * .05f + Vector3.up * rootY, to = dir * far + Vector3.up * tipY;
                        Vector3 bend = from + dir * (far * Mathf.Lerp(.55f, .78f, t)) + Vector3.up * Mathf.Lerp(.10f + .10f * far, (tipY - rootY) * .2f, t);
                        float wide = Mathf.Clamp(.27f * far + .05f, .11f, .36f) * (pass == 0 ? 1 : .9f);
                        int steps = Mathf.Clamp(Mathf.RoundToInt(far / .12f), 4, 11);
                        float lean = R(-.2f, .2f);
                        if (pass == 0) { Frond(fir, from, bend, to, wide, steps, lean, R(0, 1)); Frond(fir, from, bend, to, wide * .9f, steps, lean + 1.02f, R(0, 1)); Frond(fir, from, bend, to, wide * .9f, steps, lean - 1.02f, R(0, 1)); }
                        else { Frond(fir, from, bend, to, wide, steps, lean + .35f, R(0, 1)); Frond(fir, from, bend, to, wide, steps, lean - 1.2f, R(0, 1)); }
                        boughs++;
                    }
                }
            }
            yield return null;
            // The leader.
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2 / 5 + .3f; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 from = Vector3.up * (Tall - .50f), to = dir * .05f + Vector3.up * (Tall - .02f);
                Frond(fir, from, from + dir * .10f + Vector3.up * .2f, to, .10f, 5, i * 1.3f, R(0, 1));
            }
            Boughs = boughs;
            var textures = new FestiveSurfaces(owned);
            var needles = textures.Map("fir_spruce", false);
            needles.wrapMode = TextureWrapMode.Clamp;
            var green = Paint(owned, "Hall fir", new Color(.56f, .71f, .76f), .08f, 0, needles, new Color(.095f, .16f, .18f));
            // Soft, matte needles behind the polished glass and metal.
            if (green.HasProperty("_SpecularHighlights"))
            {
                green.SetFloat("_SpecularHighlights", 0);
                green.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            if (green.HasProperty("_Cutoff"))
            {
                if (green.HasProperty("_Mode")) green.SetFloat("_Mode", 1);
                green.SetFloat("_Cutoff", .39f);
                green.SetOverrideTag("RenderType", "TransparentCutout");
                green.EnableKeyword("_ALPHATEST_ON");
                green.renderQueue = (int)RenderQueue.AlphaTest;
            }
            Show(root, owned, block, "Hall fir boughs", fir, green);

            yield return null;
            // ---- trunk and skirt ----------------------------------------------------------------
            var wood = new Part();
            Tube(wood, new[] { new Vector3(0, 0, 0), new Vector3(0, 1.2f, 0), new Vector3(0, Tall * .9f, 0) }, new[] { .115f, .095f, .02f }, 8);
            Show(root, owned, block, "Hall fir trunk", wood, Paint(owned, "Hall fir bark", new Color(.20f, .12f, .075f), .08f, 0, null, new Color(.02f, .012f, .008f)));
            var cloth = new Part(); const int folds = 40;
            {
                int top = cloth.V.Count;
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0; i <= folds; i++)
                    {
                        float a = i * Mathf.PI * 2 / folds, wave = Mathf.Sin(a * 10), r = ring == 0 ? .13f : ring == 1 ? .30f + .01f * wave : .48f + .025f * wave, y = ring == 0 ? .30f : ring == 1 ? .13f + .015f * wave : .025f + .012f * (1 + wave);
                        var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        cloth.Add(d * r + Vector3.up * y, (Vector3.up + d * (.35f + .3f * Mathf.Cos(a * 10))).normalized, new Vector2(ring * .5f, 5f * i / folds));
                    }
                for (int ring = 0; ring < 2; ring++) for (int i = 0; i < folds; i++) { int p = top + ring * (folds + 1) + i, q = p + folds + 1; cloth.Face(p, p + 1, q); cloth.Face(p + 1, q + 1, q); }
            }
            var silk = textures.Map("fir_ribbon", false);
            silk.wrapModeU = TextureWrapMode.Clamp;
            Show(root, owned, block, "Hall fir skirt", cloth, Paint(owned, "Hall fir velvet", Color.white*.72f, .22f, 0, silk, Color.white*.12f));

            yield return null;
            // ---- ornaments ----------------------------------------------------------------------
            // One scalloped path for both the satin and the pearls. Each loop
            // has a clear space beneath it for the hanging glass.
            var glass = new Part(); var gold = new Part(); var satin = new Part();
            // Tuck both ends against the windows behind the tree.
            const float turns = 5.04f, swags = 5.5f, start = 1.58f;
            Vector3 Garland(float turn, bool pearl)
            {
                float phase = Mathf.Repeat(turn * swags, 1);
                float sag = 4 * phase * (1 - phase), scale = 1 - .55f * turn / turns;
                float y = 1.10f + .598f * turn - scale * (.17f * sag + (pearl ? .035f + .119f * sag : 0));
                float depth = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(turn, turns-turn)*13));
                float r = (Envelope(y) + .056f * scale) * (.72f + .28f * depth);
                return Direction(start + turn * Mathf.PI * 2) * r + Vector3.up * y;
            }
            int prev = -1;
            float length = 0;
            var last = Garland(0, false);
            const int segments = 540;
            for (int i = 0; i <= segments; i++)
            {
                float turn = turns * i / segments;
                var p = Garland(turn, false);
                float scale = 1 - .45f * turn / turns;
                var outward = new Vector3(p.x, 0, p.z).normalized;
                var tangent = (Garland(turn + .001f, false) - Garland(turn - .001f, false)).normalized;
                var across = Vector3.Cross(tangent, outward).normalized;
                length += (p - last).magnitude; last = p;
                var normal = (outward + Vector3.up * .32f).normalized;
                // A rolled edge and a shallow ridge keep the satin from looking flat.
                int here = satin.V.Count;
                for (int j = -1; j <= 1; j++)
                {
                    var point = p + across * (j * .055f * scale) + normal * ((1 - j*j) * .012f);
                    satin.Add(point, (normal + across * (j * .32f)).normalized, new Vector2(.5f + .5f*j, length * 2.42f));
                }
                if (prev >= 0) Join(satin, prev, here);
                prev = here;
            }
            var beads = new List<(float turn, Vector3 point)>();
            for (float t = 0; t < turns;)
            {
                var p = Garland(t, true);
                float r = .020f * (1 - .37f*t/turns);
                Bead(gold, p, r); beads.Add((t, p));
                float step = .0005f;
                t += step * 2.02f * r / Mathf.Max(.0001f, (Garland(t + step, true) - p).magnitude);
            }
            for (int i = 1; i < turns*swags; i++)
            {
                float t = i / swags;
                var p = Garland(t, false);
                var d = new Vector3(p.x, 0, p.z).normalized;
                if (i % 2 == 1 && t < 4.45f) Bow(satin, gold, p + d*.038f, d, .184f * (1 - .54f*t/turns));
                else Bead(gold, p + d*.022f, .031f);
            }

            // Vary the spacing with circumference. Sample both neighbours at the
            // same azimuth, so a drop can never cut through the next loop.
            int hung = 0, bead = 0;
            int[] colours = { 0, 1, 3, 2, 0, 4, 1, 0, 2, 3, 4 };
            for (float t = .03f; t < turns-.07f;)
            {
                float angle = start + t * Mathf.PI * 2;
                var d = Direction(angle);
                while (bead + 1 < beads.Count && beads[bead+1].turn <= t) bead++;
                float above = beads[bead].point.y;
                float below = t < 1 ? .66f : Garland(t-1, false).y + .061f;
                float gap = above - below;
                float y = Mathf.Lerp(below, above, R(.35f, .65f));
                float r = Mathf.Lerp(.105f, .048f, t / turns) * R(.88f, 1.10f);
                float room = Mathf.Min(y-below, above-y) - .024f;
                var centre = d * (Envelope(y) + .63f*r) + Vector3.up * y;
                // Allow extra space for the knots and split tails at the pins.
                float pin = t*swags;
                bool knot = Mathf.RoundToInt(pin)%2 == 1 && Mathf.Abs(pin-Mathf.Round(pin)) < .16f;
                float lowerPin = (t-1)*swags;
                bool lowerKnot = t >= 1 && Mathf.RoundToInt(lowerPin)%2 == 1 && Mathf.Abs(lowerPin-Mathf.Round(lowerPin)) < .16f;
                if (gap > .145f && room > .042f && !(knot && above-y < 2.5f*r) && !(lowerKnot && y-below < 1.42f*r))
                {
                    r = Mathf.Min(r, room);
                    bool drop = hung%6 == 3 && room > 1.24f*r;
                    bool pendant = hung%6 == 1 && !drop;
                    float half = drop ? Mathf.Min(room, 1.76f*r) : r;
                    if (pendant) Pendant(gold, centre, d, r);
                    else if (drop) Drop(glass, centre, r*.50f, half);
                    else Ball(glass, centre, r, colours[hung%colours.Length], angle);
                    var top = centre + Vector3.up*half;
                    Cap(gold, top, r * (pendant ? .17f : .27f));
                    // Fasten each thread to a real bead, with a short vertical
                    // section over the cap before it bends back to the garland.
                    var join = Vector3.Lerp(top, beads[bead].point, .42f);
                    join = Vector3.Lerp(join, new Vector3(top.x, join.y, top.z), .65f);
                    Tube(gold, new[] { top, join, beads[bead].point }, new[] { .003f, .003f, .003f }, 4);
                    hung++;
                }
                t += R(3.03f, 3.80f)*r / (2*Mathf.PI*Envelope(y));
            }
            Ornaments = hung;

            // Seat the star inside a ring of small gold lights. The openwork is
            // double-sided so the crown still reads from the stage and window.
            var front = new Vector3(-.50f, 0, -.866f).normalized;
            var right = Vector3.Cross(Vector3.up, front);
            Bow(satin, gold, Vector3.up*4.12f + front*.14f, front, .243f);
            for (int i = 0; i <= 64; i++)
            {
                float a = 2*Mathf.PI*i/64;
                var radial = right*Mathf.Cos(a) + Vector3.up*Mathf.Sin(a);
                int j = gold.V.Count;
                gold.Add(Star + radial*.350f, front, Vector2.zero);
                gold.Add(Star + radial*.362f, front, Vector2.zero);
                if (i != 0) { gold.Leaf(j-2, j-1, j); gold.Leaf(j-1, j+1, j); }
            }
            for (int i = 0; i < 32; i++)
            {
                float a = 2*Mathf.PI*i/32;
                var radial = right*Mathf.Cos(a) + Vector3.up*Mathf.Sin(a);
                Bead(gold, Star + radial*.356f, i%4 == 0 ? .025f : .014f);
            }
            for (int i = 0; i < 150; i++)
            {
                float a = i * Mathf.PI * 2 / 150, wave = Mathf.Sin(a * 10);
                Bead(gold, Direction(a)*(.48f + .025f*wave) + Vector3.up*(.045f + .012f*(1+wave)), .018f);
            }
            var enamel = textures.Map("fir_enamel", false);
            enamel.wrapModeV = TextureWrapMode.Clamp;
            Show(root, owned, block, "Hall fir ornaments", glass, Paint(owned, "Hall fir enamel", Color.white, .81f, .20f, enamel, Color.white*.25f), true);
            yield return null;
            Show(root, owned, block, "Hall fir gold", gold, Paint(owned, "Hall fir gold", new Color(1f, .73f, .26f), .72f, .44f, null, new Color(.39f, .23f, .06f)), true);
            Show(root, owned, block, "Hall fir ribbon", satin, Paint(owned, "Hall fir satin", Color.white, .39f, .06f, silk, Color.white*.20f), true);

            yield return null;
            // ---- star and parcels ---------------------------------------------------------------
            try
            {
                var star = Model(root, owned, block, "TopperStar", .55f, .72f, new Color(.42f, .32f, .12f));
                star.localPosition = new Vector3(0, Tall - .40f, 0); star.localRotation = Quaternion.LookRotation(front); star.localScale = Vector3.one * 1.25f;
                foreach (var (angle, far, scale, yaw) in new[] { (55f, 1.08f, .78f, 110f), (127f, 1.08f, .75f, 300f) })
                {
                    var pile = Model(root, owned, block, "GiftPile", .05f, .35f, new Color(.07f, .07f, .07f));
                    float a = angle * Mathf.Deg2Rad; pile.localPosition = new Vector3(Mathf.Cos(a) * far, pile.localPosition.y * scale, Mathf.Sin(a) * far);
                    pile.localRotation = Quaternion.Euler(0, yaw, 0); pile.localScale = Vector3.one * scale;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Tree star and parcels unavailable: " + e.GetType().Name + " " + e.Message); }

            yield return null;
            // The map's fir and its lamp string give way; the lamps themselves are re-seated by FestiveLights.
            // (Not "enabled": showing the venue switches every renderer of it back on.)
            if (like) like.forceRenderingOff = true;
            var spiral = venue.Find("Cabaret tree light spiral"); var wire = spiral ? spiral.GetComponent<MeshRenderer>() : null; if (wire) wire.forceRenderingOff = true;
            Triangles = (fir.T.Count + wood.T.Count + cloth.T.Count + glass.T.Count + gold.T.Count + satin.T.Count) / 3;
            Shown = true;
            Debug.Log("[Starlight Cabaret] Hall tree: " + boughs + " boughs, " + hung + " ornaments, " + beads.Count + " beads, " + Triangles + " triangles");
            grown(root);
        }

        // One flat spray of a bough: twigs to both sides of a curved spine, long in the middle and short at the tip.
        static void Frond(Part part, Vector3 from, Vector3 bend, Vector3 to, float wide, int steps, float roll, float shade)
        {
            Vector3 At(float s) => (1 - s) * (1 - s) * from + 2 * s * (1 - s) * bend + s * s * to;
            Vector3 Tangent(float s) => (2 * (1 - s) * (bend - from) + 2 * s * (to - bend)).normalized;
            var outward = new Vector3(to.x - from.x, 0, to.z - from.z).normalized; if (outward.sqrMagnitude < .5f) outward = Vector3.right;
            // Choose a row of the spruce atlas by depth. Copying the spray's
            // full width across each triangle makes the silhouette feathered.
            float light = Mathf.Clamp01((to.y-Low)/(Tall-Low));
            float exposed = Mathf.Clamp01(new Vector2(to.x,to.z).magnitude / Envelope(to.y));
            float Row(float t) => .25f * (.5f + Mathf.Clamp(Mathf.Floor(3.48f*t*exposed + 1.62f*(shade-.5f) + .18f*light), 0, 3));
            for (int i = 0; i < steps; i++)
            {
                float s = i / (float)steps, mid = (i + .5f) / steps, next = Mathf.Min(1, (i + 1.15f) / steps);
                Vector3 tangent = Tangent(mid), flat = Vector3.Cross(Vector3.up, tangent).normalized, lift = Vector3.Cross(tangent, flat).normalized;
                Vector3 side = flat * Mathf.Cos(roll) + lift * Mathf.Sin(roll), face = Vector3.Cross(side, tangent).normalized; if (face.y < 0) face = -face;
                float reach = wide * (.22f + .78f * Mathf.Max(0, Mathf.Sin(Mathf.PI * (.08f + .92f * mid))));
                Vector3 a = At(s), b = At(Mathf.Min(1, s + .91f / steps));
                var normal = (outward * .55f + Vector3.up * .60f + face * .40f).normalized;
                float v = Row(mid);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var tip = At(next) + side * (sign * reach) + tangent * (reach * .42f) - Vector3.up * (reach * .16f);
                    part.Leaf(part.Add(a, normal, new Vector2(.01f, v-.12f)), part.Add(b, normal, new Vector2(.01f, v+.12f)), part.Add(tip, (normal + side * (sign * .35f)).normalized, new Vector2(.97f, v)));
                }
            }
            // The tip itself.
            {
                Vector3 tangent = Tangent(1), flat = Vector3.Cross(Vector3.up, tangent).normalized, lift = Vector3.Cross(tangent, flat).normalized, side = flat * Mathf.Cos(roll) + lift * Mathf.Sin(roll);
                var normal = (outward * .6f + Vector3.up * .7f).normalized; var back = At(1 - .7f / steps);
                part.Leaf(part.Add(back + side * (wide * .16f), normal, new Vector2(.01f, Row(1)-.12f)), part.Add(back - side * (wide * .16f), normal, new Vector2(.01f, Row(1)+.12f)), part.Add(to + tangent * (wide * .34f), normal, new Vector2(.97f, Row(1))));
            }
        }

        static void Tube(Part part, Vector3[] spine, float[] radius, int sides)
        {
            int first = part.V.Count;
            for (int k = 0; k < spine.Length; k++) for (int i = 0; i <= sides; i++) { float a = i * Mathf.PI * 2 / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); part.Add(spine[k] + d * radius[k], d, new Vector2(i / (float)sides, k)); }
            for (int k = 0; k + 1 < spine.Length; k++) for (int i = 0; i < sides; i++) { int p = first + k * (sides + 1) + i, q = p + sides + 1; part.Face(p, q, p + 1); part.Face(p + 1, q, q + 1); }
        }
        static void Ball(Part part, Vector3 centre, float r, int row, float angle, int around = 12, int rings = 8)
        {
            int first = part.V.Count;
            for (int j = 0; j <= rings; j++) for (int i = 0; i <= around; i++)
            {
                float lat = Mathf.PI * j / rings, lon = Mathf.PI * 2 * (i / (float)around - .125f) + angle; var n = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                part.Add(centre + n * r, n, new Vector2(i / (float)around, (row+.025f+.95f*j/rings)/6));
            }
            CloseOrnament(part, first, around, rings);
        }

        static void CloseOrnament(Part part, int first, int around, int rings)
        {
            for (int j = 0; j < rings; j++)
            for (int i = 0; i < around; i++)
            {
                int p = first + j * (around + 1) + i, q = p + around + 1;
                if (j != 0) part.Face(p, p + 1, q);
                if (j != rings - 1) part.Face(p + 1, q + 1, q);
            }
        }
        // A long glass drop: a spindle, fat a third of the way down.
        static void Drop(Part part, Vector3 centre, float r, float half)
        {
            const int around = 7; int first = part.V.Count; var profile = new[] { (1f, 0f), (.55f, .7f), (.15f, 1f), (-.45f, .55f), (-1f, 0f) };
            foreach (var (h, w) in profile) for (int i = 0; i <= around; i++) { float a = i * Mathf.PI * 2 / around; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); part.Add(centre + Vector3.up * (h * half) + d * (w * r), (d + Vector3.up * (h * .5f)).normalized, new Vector2(i / (float)around, (5.5f-h*.47f)/6)); }
            CloseOrnament(part, first, around, profile.Length-1);
        }
        static void Cap(Part part, Vector3 top, float r)
        {
            Tube(part, new[] { top - Vector3.up * (r * 1.3f), top + Vector3.up * (r * .25f), top + Vector3.up * (r * .9f) }, new[] { r, r, r * .25f }, 6);
        }
        static void Bead(Part part, Vector3 centre, float r)
        {
            int first = part.V.Count; var axes = new[] { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
            foreach (var axis in axes) part.Add(centre + axis * r, axis, new Vector2(.5f, .5f));
            for (int i = 0; i < 4; i++) { part.Face(first, first + 1 + (i + 1) % 4, first + 1 + i); part.Face(first + 5, first + 1 + i, first + 1 + (i + 1) % 4); }
        }

        static Vector3 Direction(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));

        static void Join(Part strip, int a, int b)
        {
            for (int j = 0; j < 2; j++)
            {
                strip.Leaf(a+j, b+j, a+j+1);
                strip.Leaf(b+j, b+j+1, a+j+1);
            }
        }

        // Two folded loops, two forked tails and a faceted knot. All the bows
        // are batched into the same two meshes as the ribbon and beads.
        static void Bow(Part silk, Part gold, Vector3 p, Vector3 normal, float radius)
        {
            var right = Vector3.Cross(Vector3.up, normal);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var side = right*sign;
                for (int piece = 0; piece < 2; piece++)
                {
                    int prev = -1;
                    for (int i = 0; i <= 12; i++)
                    {
                        float t = i/12f, a = Mathf.PI * 2*t;
                        var along = piece == 0
                            ? side * (.5f-.5f*Mathf.Cos(a)) + Vector3.up * (.15f-.15f*Mathf.Cos(a)+.27f*Mathf.Sin(a)) + normal*(.26f+.21f*Mathf.Sin(a))
                            : side*(.17f + .55f*t) - Vector3.up*(1.24f*t) + normal*(.12f+.39f*t+.115f*Mathf.Sin(a));
                        var across = piece == 0
                            ? (Vector3.up*.76f + normal*(.45f-.93f*Mathf.Cos(a))).normalized
                            : (side + .36f*Vector3.up).normalized;
                        int here = silk.V.Count;
                        for (int j = -1; j <= 1; j++)
                        {
                            var local = along + across*(j*(.145f+.10f*Mathf.Sin(t*Mathf.PI)));
                            if (j == 0) local += normal*.065f;
                            if (j == 0 && i == 12 && piece == 1) local += Vector3.up*.22f;
                            var n = (normal + across*(.52f*j) + Vector3.up*(piece == 0 ? .7f*Mathf.Cos(a) : .15f)).normalized;
                            silk.Add(p + local*radius, n, new Vector2(.5f+.5f*j, t*(piece == 0 ? 1.5f : .9f)));
                        }
                        if (prev >= 0) Join(silk, prev, here);
                        prev = here;
                    }
                }
            }
            Bead(gold, p + normal*(.37f*radius), .235f*radius);
        }

        static void Pendant(Part gold, Vector3 p, Vector3 normal, float r)
        {
            var right = Vector3.Cross(Vector3.up, normal);
            Vector3 Edge(int i)
            {
                float a = Mathf.PI*i/8;
                return p + (right*Mathf.Cos(a) + Vector3.up*Mathf.Sin(a)) * (r*(i%4 == 0 ? 1 : i%2 == 0 ? .69f : .36f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var tip = p + normal*(r*.31f*side);
                for (int i = 0; i < 16; i++)
                {
                    var a = Edge(i); var b = Edge(i+side);
                    var n = Vector3.Cross(a-tip, b-tip).normalized;
                    gold.Face(gold.Add(tip,n,Vector2.zero), gold.Add(a,n,Vector2.zero), gold.Add(b,n,Vector2.zero));
                }
            }
        }

        static Material Paint(List<UnityEngine.Object> owned, string name, Color colour, float gloss, float metal, Texture map, Color glow)
        {
            var paint = new Material(WardrobeModels.LitShader()) { name = name }; owned.Add(paint);
            if (map) { if (paint.HasProperty("_MainTex")) paint.SetTexture("_MainTex", map); if (paint.HasProperty("_BaseMap")) paint.SetTexture("_BaseMap", map); }
            if (paint.HasProperty("_Color")) paint.SetColor("_Color", colour); if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", colour);
            if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness", gloss); if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", gloss); if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", metal);
            // Lit from inside by its own lamps: never a black shape, whatever stands between it and a light.
            if (paint.HasProperty("_EmissionColor")) { if (map && paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", map); paint.SetColor("_EmissionColor", glow); paint.EnableKeyword("_EMISSION"); paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            return paint;
        }

        static void Show(Transform parent, List<UnityEngine.Object> owned, MaterialPropertyBlock block, string name, Part part, Material paint, bool shiny = false)
        {
            var mesh = new Mesh { name = name }; owned.Add(mesh); if (part.V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(part.V); mesh.SetNormals(part.N); mesh.SetUVs(0, part.U); mesh.SetTriangles(part.T, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Dress(go.AddComponent<MeshRenderer>(), paint, block, shiny);
        }
        static void Dress(MeshRenderer renderer, Material paint, MaterialPropertyBlock block, bool shiny)
        {
            renderer.sharedMaterial = paint; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.CustomProvided; renderer.reflectionProbeUsage = shiny ? ReflectionProbeUsage.BlendProbes : ReflectionProbeUsage.Off; renderer.SetPropertyBlock(block);
        }

        static readonly Dictionary<string, (Mesh mesh, Material paint)> models = new Dictionary<string, (Mesh, Material)>();
        static Transform Model(Transform parent, List<UnityEngine.Object> owned, MaterialPropertyBlock block, string file, float metal, float gloss, Color glow)
        {
            if (!models.TryGetValue(file, out var model) || !model.mesh || !model.paint)
            {
                var source = new StaticGltf("TreeDecor." + file + ".glb"); var doc = source.Document;
                var mesh = new Mesh(); owned.Add(mesh); source.FillMesh(mesh, 0, false); mesh.name = "Hall tree " + file; mesh.UploadMeshData(true);
                var pbr = doc["materials"][(int)doc["meshes"][0]["primitives"][0]["material"]]["pbrMetallicRoughness"];
                var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
                var map = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Hall tree " + file, filterMode = FilterMode.Trilinear, anisoLevel = 2, wrapMode = TextureWrapMode.Clamp }; owned.Add(map);
                if (!HallPictures.Load(map, source.ImageBytes(image), true)) throw new InvalidDataException("Invalid colour map in " + file);
                models[file] = model = (mesh, Paint(owned, "Hall tree " + file, Color.white, gloss, metal, map, glow));
            }
            var go = new GameObject("Hall tree " + file); go.transform.SetParent(parent, false); go.transform.localPosition = Vector3.up * (-model.mesh.bounds.min.y);
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh; Dress(go.AddComponent<MeshRenderer>(), model.paint, block, metal > .3f);
            return go.transform;
        }
    }
}
