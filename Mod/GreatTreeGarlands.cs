using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Where every light of the great tree hangs: draped swags in tiers, two garlands that wind up to the star with rows of glass lanterns
    // under them, swags deeper in the tree, strands like icicles under the tips, and a net of tiny points over the whole
    // mantle. (No line runs to the star.) How bright each is, is the pattern's affair alone
    // (GreatTree.cginc); how many there are is said by the numbers at the top. The same on every computer.
    internal static class GreatTreeGarlands
    {
        internal const int Tiers = 13, NetPoints = 8400, LowPoints = 1900, Globes = 58, Strands = 3; internal const float SwagStep = .165f, RopeTurns = 4.1f, RopeStep = .095f, LanternNear = 1.16f, LanternHigh = .60f, InnerStep = .17f, DropStep = .125f;
        internal const byte Swag = 0, Rope = 1, Inner = 2, Drop = 3, Net = 5, Lantern = 6, Globe = 7, Lamp = 8;
        internal struct Light { internal Vector3 At; internal byte Kind, String; internal float Along, Seed, Size, T; internal int Bough; }

        static float Env(float y) => GreatTreeForm.Envelope(y);
        static Vector3 Round(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        /// `lights` and the wires between them (numbers of lights in a row; what runs free is not wired).
        internal static IEnumerator Hang(List<Light> lights, List<List<int>> wires)
        {
            var chance = new System.Random(20270101); float R(float a, float b) => a + (float)chance.NextDouble() * (b - a); const float full = Mathf.PI * 2;
            int Put(Vector3 at, byte kind, int string_, float along, float size = 1) { lights.Add(new Light { At = at, Kind = kind, String = (byte)(string_ & 15), Along = Mathf.Clamp01(along), Seed = R(.01f, .98f), Size = size }); return lights.Count - 1; }
            // The tips one can hang something on, by height.
            var tips = new List<(float A, Vector3 P)>(); foreach (var b in GreatTreeForm.Boughs) if (!b.Inner) { var p = b.At(.96f); tips.Add((Mathf.Atan2(p.z, p.x), p)); }
            Vector3 Tip(float a, float y, float room) { float best = 1; var at = Round(a, Env(y) + .03f, y); foreach (var t in tips) { float da = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, t.A * Mathf.Rad2Deg)) * Mathf.Deg2Rad / room, dy = Mathf.Abs(t.P.y - y) / .42f, d = da * da + dy * dy; if (d < best) { best = d; at = t.P + new Vector3(t.P.x, 0, t.P.z).normalized * .05f + Vector3.up * .05f; } } return at; }
            // A string of lights along a line, evenly by length.
            void String(Func<float, Vector3> line, float step, byte kind, int number, Func<float, float> along, float offset, bool wired)
            {
                const int fine = 28; var run = new float[fine + 1]; for (int k = 1; k <= fine; k++) run[k] = run[k - 1] + (line(k / (float)fine) - line((k - 1) / (float)fine)).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(run[fine] / step)), q = 0; var wire = wired ? new List<int>() : null;
                for (int m = 0; m < n; m++) { float want = run[fine] * (m + offset) / n; while (q < fine - 1 && run[q + 1] < want) q++; float u = (q + Mathf.InverseLerp(run[q], run[q + 1], want)) / fine; int k = Put(line(u), kind, number, along(u)); wire?.Add(k); } if (wired) wires.Add(wire);
            }
            // Between two places a swag hangs by its own weight, but never into the boughs: it lies on their outline.
            Func<float, Vector3> Draped(Vector3 a, Vector3 b, float deep, float out_) => s =>
            {
                float a0 = Mathf.Atan2(a.z, a.x), turn = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(b.z, b.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad, y = Mathf.Lerp(a.y, b.y, s) - deep * 4 * s * (1 - s), r = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, s); return Round(a0 + turn * s, Mathf.Lerp(r, Mathf.Max(r, Env(y) + out_), Mathf.Min(1, 8 * s * (1 - s))), y);
            };
            float shift = 0; for (int i = 0; i < Tiers; i++)
            {
                float u = i / (Tiers - 1f), y = Mathf.Lerp(2.55f, 15.05f, u * (1.10f - .10f * u)), r = Env(y); int n = Mathf.Max(4, Mathf.RoundToInt(full * r / Mathf.Lerp(1.80f, .84f, u))); shift += .5f + R(-.08f, .08f); var hooks = new Vector3[n]; for (int k = 0; k < n; k++) hooks[k] = Tip((k + shift + R(-.10f, .10f)) * full / n, y + R(-.07f, .07f), full / n * .42f);
                for (int k = 0; k < n; k++)
                {
                    var a = hooks[k]; var b = hooks[(k + 1) % n]; float wide = (b - a).magnitude; float s0 = k / (float)n; /* a rope of light: three strands, twisted loosely round each other */ float deep_ = wide * R(.19f, .27f), twist = R(0, 6); var rope = Draped(a, b, deep_, .07f); for (int z = 0; z < Strands; z++) { int own = z; String(s => { var at = rope(s); float w = twist + own * full / Strands + s * wide * 3.4f; var o = new Vector3(at.x, 0, at.z).normalized; return at + o * (.070f * Mathf.Cos(w)) + Vector3.up * (.085f * Mathf.Sin(w)); }, SwagStep, Swag, i, s => (k + s) / n, .2f + .3f * z, z == 0); }
                    // Below every second tier strands of cold light hang from the tips, long and short.
                    if (i % 2 == 0 && i < Tiers - 1) { float long_ = Mathf.Lerp(i == 0 ? R(.25f, .40f) : R(.50f, 1.05f), R(.25f, .50f), u); var top = a + Vector3.down * .06f; String(s => top + Vector3.down * (long_ * s), DropStep, Drop, k, s => s, .5f, false); }
                }
                if (i < Tiers - 1)
                {
                    // Deeper in, set off by half a tier: seen through the gaps, they give the tree its inside.
                    float yi = y + Mathf.Lerp(.56f, .36f, u), ri = Env(yi) * .74f; int m = Mathf.Max(3, Mathf.RoundToInt(full * ri / Mathf.Lerp(1.9f, 1.0f, u))); for (int k = 0; k < m; k++) { float a0 = (k + shift + .3f) * full / m, a1 = (k + 1 + shift + .3f) * full / m; String(s => Round(Mathf.Lerp(a0, a1, s), ri, yi - .30f * 4 * s * (1 - s)), InnerStep, Inner, i, s => s, .5f, false); }
                }
                yield return null;
            }
            // Two garlands, half a turn apart, as steep above as below: wide sweeps at the foot, close ones under the star. The glass hangs under them.
            for (int g = 0; g < 2; g++)
            {
                const int parts = 420; var line = new Vector3[parts + 1]; float a = g * Mathf.PI + .35f, y = 2.95f; const float top = 15.25f; float goal = RopeTurns * full; float lean = 0; { float sum = 0; for (int k = 0; k < parts; k++) sum += 1 / (Env(Mathf.Lerp(y, top, (k + .5f) / parts)) + .9f); lean = goal / sum; }
                for (int k = 0; k <= parts; k++) { float yk = Mathf.Lerp(2.95f, top, k / (float)parts); line[k] = Round(a, Env(yk) + .12f, yk - .05f * Mathf.Abs(Mathf.Sin(a * 4.5f)) * Mathf.Min(1, Env(yk))); a += lean / (Env(yk) + .9f); }
                Vector3 On(float s) { float q = Mathf.Clamp01(s) * parts; int k = Mathf.Min(parts - 1, (int)q); return Vector3.Lerp(line[k], line[k + 1], q - k); }
                var run = new float[parts + 1]; for (int k = 1; k <= parts; k++) run[k] = run[k - 1] + (line[k] - line[k - 1]).magnitude; float Share(float metres, ref int q) { while (q < parts - 1 && run[q + 1] < metres) q++; return (q + Mathf.InverseLerp(run[q], run[q + 1], metres)) / parts; }
                int at = 0, lights_ = Mathf.RoundToInt(run[parts] / RopeStep); var wire = new List<int>(); for (int m = 0; m < lights_; m++) { float s = Share((m + .5f) * RopeStep, ref at); wire.Add(Put(On(s) + new Vector3(0, .012f * Mathf.Sin(m * 2.2f), 0), Rope, g, s)); } wires.Add(wire); yield return null;
                at = 0; int hung = 0; for (float metres = .2f; metres < run[parts] - .3f;) { float s = Share(metres, ref at); var p = On(s); float size = Mathf.Lerp(3.0f, 1.45f, p.y / 15f) * (hung % 5 == 3 ? .86f : 1); Put(p + new Vector3(p.x, 0, p.z).normalized * .05f + Vector3.down * .06f, Lantern, g, s, size); hung++; metres += Mathf.Lerp(LanternNear, LanternHigh, s); }
            }
            float basket = GreatTreeStand.Size("hoist") * Mathf.Deg2Rad;
            // Under the four lowest tiers and deep in them, where one looks up from the path and from the stage: swags on the inner boughs, lanterns under them.
            for (int i = 0; i < 5; i++)
            {
                float y = 2.35f + i * .85f, r = Env(y) * new[] { .80f, .52f, .66f, .42f, .60f }[i]; int m = Mathf.Max(5, Mathf.RoundToInt(full * r / 1.9f)); for (int k = 0; k < m; k++) { float a0 = (k + i * .37f) * full / m, a1 = (k + 1 + i * .37f) * full / m; if (Mathf.Abs(Mathf.DeltaAngle((a0 + a1) / 2 * Mathf.Rad2Deg, basket * Mathf.Rad2Deg)) < 16 && r > 3) continue; String(s => Round(Mathf.Lerp(a0, a1, s), r, y - .24f * 4 * s * (1 - s)), .15f, Inner, i, s => s, .5f, false); if (k % 2 == i % 2) Put(Round(a0, r, y - .04f), Lantern, k, Mathf.InverseLerp(2.95f, 15.25f, y) * .8f, 1.35f); }
            }
            yield return null;
            // The net: evenly over the whole mantle, and once more over its lower third, where the boughs stand widest apart. Too fine to be seen while it is dark.
            void Mesh_(int n, float foot, float top, float turn) { for (int k = 0; k < n; k++) { float u = (k + .5f) / n, y = foot + (top - foot) * (1 - Mathf.Sqrt(1 - u * .992f)), a = k * 2.39996323f + turn; Put(Round(a, Env(y) + R(-.05f, .06f), y + R(-.03f, .03f)), Net, k & 7, 0); } }
            Mesh_(NetPoints, 1.95f, 15.55f, 0); Mesh_(LowPoints, 1.80f, 9.5f, 1.3f);
            yield return null;
            // Globes of clear glass, each with its own small sun.
            var places = GreatTreeForm.Places(Globes, .88f, 1.6f, .41f); for (int k = 0; k < places.Length; k++) { var p = places[k]; Put(p.At + p.Out * .16f, Globe, k, 0, Mathf.Lerp(1.60f, .90f, p.At.y / GreatTreeForm.Tall) * (k % 3 == 0 ? 1.2f : k % 3 == 1 ? 1 : .8f)); }
            // The warm lanterns of the stage and of the rim (GreatTreeStand): their light too is one of these points, and stands in the ice with the others.
            foreach (var (at, big) in GreatTreeStand.Lit()) Put(at, Lamp, 0, 0, big);
            // Each goes with the bough whose tip is nearest.
            var outer = new List<GreatTreeForm.Bough>(); foreach (var b in GreatTreeForm.Boughs) if (!b.Inner) outer.Add(b); var tip = new Vector3[outer.Count]; for (int k = 0; k < tip.Length; k++) tip[k] = outer[k].At(.95f);
            for (int k = 0; k < lights.Count; k++) { var q = lights[k]; float best = float.MaxValue; for (int b = 0; b < tip.Length; b++) { float dy = tip[b].y - q.At.y; if (dy > 2.2f || dy < -2.2f) continue; float d = (tip[b] - q.At).sqrMagnitude; if (d < best) { best = d; q.Bough = outer[b].Number; } } q.T = q.Kind == Inner ? .7f : .95f; if (q.Kind == Lamp) q.T = 0; lights[k] = q; if (k % 1500 == 1499) yield return null; }
        }
    }
}
