using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The Christmas tree of the hall. The map's own fir is a few flat skirts; this one is grown here:
    // a trunk, whorls of arching boughs (each a spray of three fronds, so it has depth from every side),
    // glass balls and drops hung from the tips, a string of gold beads and a red ribbon wound the other
    // way, a velvet skirt, parcels at the foot and a star on the leader. The map's fir and its lamp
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
            float u = (k + .5f) / n, t = 1 - Mathf.Sqrt(1 - u * .965f), y = Low + .10f + t * (Tall - .42f - Low), a = k * 2.39996323f;
            float r = Envelope(y) * (.93f + .05f * Mathf.Sin(k * 12.9898f));
            return new Vector3(r * Mathf.Cos(a), y + .04f, r * Mathf.Sin(a));
        }

        /// The middle of the star's head above the foot of the tree.
        internal static Vector3 Star => new Vector3(0, Tall + .27f, 0);

        internal static Transform Raise(Transform venue, List<UnityEngine.Object> owned)
        {
            Shown = false;
            var old = venue.Find("Noel decorated fir"); if (!old) return null;
            var random = new System.Random(2412);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var root = new GameObject("Hall tree").transform; root.SetParent(venue, false); root.localPosition = new Vector3(old.localPosition.x, 0, old.localPosition.z);
            var block = new MaterialPropertyBlock(); var like = old.GetComponent<MeshRenderer>(); if (like) like.GetPropertyBlock(block);

            // ---- needles ------------------------------------------------------------------------
            var fir = new Part(); var tips = new List<(Vector3 at, float level)>();
            // Dark mass inside, so the window never shows through the boughs.
            {
                const int sides = 14; int apex = fir.Add(new Vector3(0, Tall * .93f, 0), Vector3.up, new Vector2(.02f, .02f));
                for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2 / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); fir.Add(d * (Radius * .50f) + Vector3.up * (Low + .12f), (d + Vector3.up * .4f).normalized, new Vector2(.02f, .02f)); }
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
                        if (pass == 0) { Frond(fir, from, bend, to, wide, steps, lean, R(0, 1)); Frond(fir, from, bend, to, wide * .9f, steps, lean + 1.02f, R(0, 1)); Frond(fir, from, bend, to, wide * .9f, steps, lean - 1.02f, R(0, 1)); tips.Add((to, t)); }
                        else { Frond(fir, from, bend, to, wide, steps, lean + .35f, R(0, 1)); Frond(fir, from, bend, to, wide, steps, lean - 1.2f, R(0, 1)); }
                        boughs++;
                    }
                }
            }
            // The leader.
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2 / 5 + .3f; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 from = Vector3.up * (Tall - .50f), to = dir * .05f + Vector3.up * (Tall - .02f);
                Frond(fir, from, from + dir * .10f + Vector3.up * .2f, to, .10f, 5, i * 1.3f, R(0, 1));
            }
            Boughs = boughs;
            var needles = Needles(owned, random);
            var green = Paint(owned, "Hall fir", Color.white, .05f, 0, needles, new Color(.30f, .30f, .26f));
            Show(root, owned, block, "Hall fir boughs", fir, green);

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
                        cloth.Add(d * r + Vector3.up * y, (Vector3.up + d * (.35f + .3f * Mathf.Cos(a * 10))).normalized, new Vector2(i / (float)folds, ring * .5f));
                    }
                for (int ring = 0; ring < 2; ring++) for (int i = 0; i < folds; i++) { int p = top + ring * (folds + 1) + i, q = p + folds + 1; cloth.Face(p, p + 1, q); cloth.Face(p + 1, q + 1, q); }
            }
            Show(root, owned, block, "Hall fir skirt", cloth, Paint(owned, "Hall fir velvet", new Color(.46f, .035f, .06f), .22f, 0, null, new Color(.05f, .004f, .007f)));

            // ---- ornaments ----------------------------------------------------------------------
            var colours = new[] { new Color(.80f, .06f, .08f), new Color(.98f, .70f, .20f), new Color(.93f, .90f, .82f), new Color(.05f, .46f, .40f), new Color(.60f, .05f, .22f), new Color(.72f, .78f, .86f) };
            var glass = colours.Select(_ => new Part()).ToArray(); var gold = new Part(); int last = -1, hung = 0;
            foreach (var (at, level) in tips)
            {
                float roll = R(0, 1); if (roll > .74f || level > .93f) continue;
                int colour; do colour = random.Next(5); while (colour == last); last = colour;
                float size = Mathf.Lerp(.088f, .050f, level) * R(.88f, 1.12f);
                var hang = at + new Vector3(0, -.035f, 0) - new Vector3(at.x, 0, at.z).normalized * .05f;
                // Leave room under the bottom branches for parcels and their bows.
                if (hang.y - size * (roll > .60f ? 4.2f : 2f) < .67f) continue;
                if (roll > .60f) { Drop(glass[5], hang - Vector3.up * size * 2.1f, size * .55f, size * 2.1f); Cap(gold, hang, size * .30f); }
                else { Ball(glass[colour], hang - Vector3.up * size, size); Cap(gold, hang, size * .34f); }
                hung++;
            }
            // Beads one way round, a ribbon the other.
            var satin = new Part();
            Vector3 Along(float turns, float u, float start, float sag, float pegs, float outside)
            {
                float y = Mathf.Lerp(Low + .30f, Tall - .62f, u), a = start + u * turns * Mathf.PI * 2, swing = Mathf.Repeat(u * Mathf.Abs(turns) * pegs, 1), dip = 4 * swing * (1 - swing);
                float r = Envelope(y) * (outside - .05f * dip); y -= sag * dip * Mathf.Lerp(1, .45f, u);
                return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            }
            int beads = 0;
            for (float u = 0; u < 1;)
            {
                var p = Along(6.5f, u, .4f, .085f, 7, 1.0f); Bead(gold, p, .021f); beads++;
                float step = .0004f; var q = Along(6.5f, u + step, .4f, .085f, 7, 1.0f); u += step * .047f / Mathf.Max(.0005f, (q - p).magnitude);
            }
            {
                int prev = -1; float v = 0; Vector3 before = Along(-4.5f, 0, 2.1f, .13f, 6, 1.02f);
                for (float u = 0; u <= 1.0001f;)
                {
                    var p = Along(-4.5f, u, 2.1f, .13f, 6, 1.02f); var q = Along(-4.5f, u + .0005f, 2.1f, .13f, 6, 1.02f);
                    var along = (q - p).normalized; var outward = new Vector3(p.x, 0, p.z).normalized; var width = Vector3.Cross(along, outward).normalized * .036f;
                    v += (p - before).magnitude; before = p;
                    var normal = (outward + Vector3.up * .25f).normalized;
                    int now = satin.Add(p + width, normal, new Vector2(1, v * 3)); satin.Add(p - width, normal, new Vector2(0, v * 3));
                    if (prev >= 0) { satin.Leaf(prev, now, prev + 1); satin.Leaf(now, now + 1, prev + 1); }
                    prev = now; u += .0005f * .06f / Mathf.Max(.0005f, (q - p).magnitude);
                }
            }
            // A gold cord round the hem of the skirt.
            for (int i = 0; i < 150; i++) { float a = i * Mathf.PI * 2 / 150, wave = Mathf.Sin(a * 10); Bead(gold, new Vector3(Mathf.Cos(a) * (.48f + .025f * wave), .045f + .012f * (1 + wave), Mathf.Sin(a) * (.48f + .025f * wave)), .018f); }
            Ornaments = hung;
            var shine = new List<Material>();
            for (int i = 0; i < glass.Length; i++) shine.Add(Paint(owned, "Hall fir glass " + i, colours[i], .86f, .30f, null, colours[i] * .16f));
            var ornaments = new GameObject("Hall fir ornaments"); ornaments.transform.SetParent(root, false);
            for (int i = 0; i < glass.Length; i++) if (glass[i].V.Count > 0) Show(ornaments.transform, owned, block, "Hall fir glass " + i, glass[i], shine[i], true);
            Show(root, owned, block, "Hall fir gold", gold, Paint(owned, "Hall fir gold", new Color(1f, .74f, .26f), .80f, .55f, null, new Color(.20f, .13f, .03f)), true);
            Show(root, owned, block, "Hall fir ribbon", satin, Paint(owned, "Hall fir satin", new Color(.74f, .05f, .07f), .62f, .05f, null, new Color(.10f, .006f, .01f)), true);

            // ---- star and parcels ---------------------------------------------------------------
            var toHall = -new Vector3(root.localPosition.x, 0, root.localPosition.z).normalized;
            try
            {
                var star = Model(root, owned, block, "TopperStar", .55f, .72f, new Color(.42f, .32f, .12f));
                star.localPosition = new Vector3(0, Tall - .40f, 0); star.localRotation = Quaternion.LookRotation(toHall); star.localScale = Vector3.one * 1.25f;
                foreach (var (angle, far, scale, yaw) in new[] { (55f, 1.08f, .78f, 110f), (127f, 1.08f, .75f, 300f) })
                {
                    var pile = Model(root, owned, block, "GiftPile", .05f, .35f, new Color(.07f, .07f, .07f));
                    float a = angle * Mathf.Deg2Rad; pile.localPosition = new Vector3(Mathf.Cos(a) * far, pile.localPosition.y * scale, Mathf.Sin(a) * far);
                    pile.localRotation = Quaternion.Euler(0, yaw, 0); pile.localScale = Vector3.one * scale;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Tree star and parcels unavailable: " + e.GetType().Name + " " + e.Message); }

            // The map's fir and its lamp string give way; the lamps themselves are re-seated by FestiveLights.
            // (Not "enabled": showing the venue switches every renderer of it back on.)
            if (like) like.forceRenderingOff = true;
            var spiral = venue.Find("Cabaret tree light spiral"); var wire = spiral ? spiral.GetComponent<MeshRenderer>() : null; if (wire) wire.forceRenderingOff = true;
            Triangles = (fir.T.Count + wood.T.Count + cloth.T.Count + glass.Sum(g => g.T.Count) + gold.T.Count + satin.T.Count) / 3;
            Shown = true;
            Debug.Log("[Starlight Cabaret] Hall tree: " + boughs + " boughs, " + hung + " ornaments, " + beads + " beads, " + Triangles + " triangles");
            return root;
        }

        // One flat spray of a bough: twigs to both sides of a curved spine, long in the middle and short at the tip.
        static void Frond(Part part, Vector3 from, Vector3 bend, Vector3 to, float wide, int steps, float roll, float shade)
        {
            Vector3 At(float s) => (1 - s) * (1 - s) * from + 2 * s * (1 - s) * bend + s * s * to;
            Vector3 Tangent(float s) => (2 * (1 - s) * (bend - from) + 2 * s * (to - bend)).normalized;
            var outward = new Vector3(to.x - from.x, 0, to.z - from.z).normalized; if (outward.sqrMagnitude < .5f) outward = Vector3.right;
            float v0 = .06f + .1f * shade;
            for (int i = 0; i < steps; i++)
            {
                float s = i / (float)steps, mid = (i + .5f) / steps, next = Mathf.Min(1, (i + 1.15f) / steps);
                Vector3 tangent = Tangent(mid), flat = Vector3.Cross(Vector3.up, tangent).normalized, lift = Vector3.Cross(tangent, flat).normalized;
                Vector3 side = flat * Mathf.Cos(roll) + lift * Mathf.Sin(roll), face = Vector3.Cross(side, tangent).normalized; if (face.y < 0) face = -face;
                float reach = wide * (.22f + .78f * Mathf.Max(0, Mathf.Sin(Mathf.PI * (.08f + .92f * mid))));
                Vector3 a = At(s), b = At(Mathf.Min(1, s + .62f / steps));
                var normal = (outward * .55f + Vector3.up * .60f + face * .40f).normalized;
                float v = Mathf.Lerp(v0, .97f, mid);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var tip = At(next) + side * (sign * reach) + tangent * (reach * .42f) - Vector3.up * (reach * .16f);
                    part.Leaf(part.Add(a, normal, new Vector2(.03f, v)), part.Add(b, normal, new Vector2(.03f, v)), part.Add(tip, (normal + side * (sign * .35f)).normalized, new Vector2(.97f, v)));
                }
            }
            // The tip itself.
            {
                Vector3 tangent = Tangent(1), flat = Vector3.Cross(Vector3.up, tangent).normalized, lift = Vector3.Cross(tangent, flat).normalized, side = flat * Mathf.Cos(roll) + lift * Mathf.Sin(roll);
                var normal = (outward * .6f + Vector3.up * .7f).normalized; var back = At(1 - .7f / steps);
                part.Leaf(part.Add(back + side * (wide * .16f), normal, new Vector2(.03f, .97f)), part.Add(back - side * (wide * .16f), normal, new Vector2(.03f, .97f)), part.Add(to + tangent * (wide * .34f), normal, new Vector2(.97f, .99f)));
            }
        }

        static void Tube(Part part, Vector3[] spine, float[] radius, int sides)
        {
            int first = part.V.Count;
            for (int k = 0; k < spine.Length; k++) for (int i = 0; i <= sides; i++) { float a = i * Mathf.PI * 2 / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); part.Add(spine[k] + d * radius[k], d, new Vector2(i / (float)sides, k)); }
            for (int k = 0; k + 1 < spine.Length; k++) for (int i = 0; i < sides; i++) { int p = first + k * (sides + 1) + i, q = p + sides + 1; part.Face(p, q, p + 1); part.Face(p + 1, q, q + 1); }
        }
        static void Ball(Part part, Vector3 centre, float r, float stretch = 1, int around = 10, int rings = 7)
        {
            int first = part.V.Count;
            for (int j = 0; j <= rings; j++) for (int i = 0; i <= around; i++)
            {
                float lat = Mathf.PI * j / rings, lon = Mathf.PI * 2 * i / around; var n = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                part.Add(centre + new Vector3(n.x * r, n.y * r * stretch, n.z * r), n, new Vector2(i / (float)around, j / (float)rings));
            }
            for (int j = 0; j < rings; j++) for (int i = 0; i < around; i++) { int p = first + j * (around + 1) + i, q = p + around + 1; part.Face(p, p + 1, q); part.Face(p + 1, q + 1, q); }
        }
        // A long glass drop: a spindle, fat a third of the way down.
        static void Drop(Part part, Vector3 centre, float r, float half)
        {
            const int around = 7; int first = part.V.Count; var profile = new[] { (1f, 0f), (.55f, .7f), (.15f, 1f), (-.45f, .55f), (-1f, 0f) };
            foreach (var (h, w) in profile) for (int i = 0; i <= around; i++) { float a = i * Mathf.PI * 2 / around; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); part.Add(centre + Vector3.up * (h * half) + d * (w * r), (d + Vector3.up * (h * .5f)).normalized, new Vector2(i / (float)around, h)); }
            for (int j = 0; j + 1 < profile.Length; j++) for (int i = 0; i < around; i++) { int p = first + j * (around + 1) + i, q = p + around + 1; part.Face(p, p + 1, q); part.Face(p + 1, q + 1, q); }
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

        static Texture2D Needles(List<UnityEngine.Object> owned, System.Random random)
        {
            // u runs from the twig's stem to its tip, v from the trunk to the end of the bough.
            const int size = 64; var map = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "Hall fir needles", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(map);
            var px = new Color32[size * size]; var across = new float[size]; var along = new float[size];
            for (int i = 0; i < size; i++) { across[i] = (float)random.NextDouble(); along[i] = (float)random.NextDouble(); }
            Color deep = new Color(.012f, .060f, .036f), mid = new Color(.050f, .205f, .088f), tip = new Color(.170f, .400f, .150f);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float u = x / (size - 1f), v = y / (size - 1f), grain = .82f + .22f * across[x] + .14f * (along[y] - .5f);
                var c = u < .6f ? Color.Lerp(deep, mid, u / .6f) : Color.Lerp(mid, tip, (u - .6f) / .4f);
                c *= grain * (.50f + .50f * Mathf.SmoothStep(0, 1, v));
                px[y * size + x] = new Color(c.r, c.g, c.b, 1);
            }
            map.SetPixels32(px); map.Apply(true, true); return map;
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
                if (!ImageConversion.LoadImage(map, source.ImageBytes(image), true)) throw new InvalidDataException("Invalid colour map in " + file);
                models[file] = model = (mesh, Paint(owned, "Hall tree " + file, Color.white, gloss, metal, map, glow));
            }
            var go = new GameObject("Hall tree " + file); go.transform.SetParent(parent, false); go.transform.localPosition = Vector3.up * (-model.mesh.bounds.min.y);
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh; Dress(go.AddComponent<MeshRenderer>(), model.paint, block, metal > .3f);
            return go.transform;
        }
    }
}
