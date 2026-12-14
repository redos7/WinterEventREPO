using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class HallFireworks
    {
        // A handful of thick comet fronds, each followed by a sheaf of finer
        // sparks. The leading pearl splits at the end of its own arc.
        void Palm(Burst b, float t)
        {
            if (t > 2.1f) return;
            for (int branch = -4; branch <= 4; branch++)
            {
                int key = (int)(b.At * 1000) + branch * 97;
                float angle = branch * .34f + .17f * Mathf.Sign(b.Centre.x);
                var axis = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), .58f * Mathf.Sin(branch * 2.4f));
                var ray = axis * (b.Radius * (1.08f + .26f * Noise(key)));
                float life = .83f + .31f * Noise(key + 13);
                const float drag = 2.1f;
                if (t >= life)
                {
                    Scatter(b.Centre + Path(ray, life, Mathf.Exp(-drag * life)), t - life, b.Tint, key);
                    continue;
                }
                var tip = b.Centre + Path(ray, t, Mathf.Exp(-drag * t));
                Dot(tip, .57f, Pearl, 1);
                Dot(tip, 1.7f, b.Tint, .22f);
                Trail(b.Centre, ray, drag, t, Mathf.Min(t, .82f), .16f, b.Tint, .84f, 10);
                for (int j = 0; j < 6; j++)
                {
                    var strand = (ray + Sphere(j, 6) * .38f) * (.65f + .35f * Noise(key + j));
                    Embers(b.Centre, strand, drag, t, Mathf.Clamp01((life - t) * 4), key + j, true);
                }
            }
        }

        Vector3 Radial(float angle) => Vector3.right * Mathf.Sin(angle) + FigureUp * Mathf.Cos(angle);

        // Emit in a rotating direction. Released stars keep their initial
        // velocity, so the wheel unwinds and drops apart as the hub goes dark.
        void Spiral(Burst b, float t)
        {
            if (t > 2.4f) return;
            const int arms = 6, samples = 56;
            float spin = b.Centre.x > 0 ? -1 : 1;
            var hub = b.Centre + Path(Vector3.zero, t, 0);
            Haze(Mask.Flash, hub, 5, spin * t, Pearl, Mathf.Clamp01((.92f - t) * 3));
            for (int arm = 0; arm < arms; arm++)
            {
                Color tint = arm % 2 == 0 ? b.Tint : Gold;
                for (int i = 0; i < samples; i++)
                {
                    float u = i / (float)samples, born = .82f * u, age = t - born;
                    if (age < 0) break;
                    int key = arm * samples + i;
                    float seed = Noise(key);
                    float fade = Mathf.Clamp01((1.03f + .52f * seed - age) * 2.8f);
                    float a = arm * Mathf.PI / 3 + spin * u * 3.7f;
                    var ray = Radial(a) * (b.Radius * (1.18f - .82f * u));
                    ray.z += .8f * Mathf.Sin(3 * a);
                    var p = hub + ray * (1 - Mathf.Exp(-2.75f * age));
                    float drift = Mathf.Max(0, age - .63f);
                    p += Sphere(key, arms * samples) * (seed * drift * drift * 2.8f);
                    float flicker = .79f + .21f * Mathf.Sin(31 * t + 11 * key);
                    var colour = Color.Lerp(tint, Pearl, Mathf.Clamp01(1 - 5 * age));
                    var side = Radial(a + Mathf.PI / 2);
                    filaments.Pair(p, side * .11f, colour, .58f * fade, i != 0);
                    Dot(p, .33f + .22f * seed, colour, fade * flicker);
                    if (i % 3 == 0) Dot(p, 1.6f, tint, .15f * fade);
                    // A fine wake peels off each arm as its stars spread apart.
                    var wake = p - side * (spin * age * (.4f + seed)) - Vector3.up * (.66f * age * age);
                    Dot(wake, .18f + seed * .09f, Pearl, flicker * fade * Mathf.Clamp01(age * 2));
                    if (i % 12 == 0) Haze(Mask.Flash, p, 2.9f, a, Pearl, fade * flicker);
                }
            }
        }

        // Two five-point contours bloom in succession. The outer tips release
        // a small glitter shower as the outline breaks up in the wind.
        const float StarSplit = 1.12f;
        void Star(Burst b, float t)
        {
            if (t > 2.12f) return;
            const int steps = 16;
            for (int edge = 0; edge < 10; edge++)
            {
                Vector3 corner = Corner(edge), next = Corner(edge + 1);
                for (int j = 0; j < steps; j++)
                {
                    int key = edge * steps + j;
                    float seed = Noise(key);
                    var ray = Vector3.Lerp(corner, next, j / (float)steps) * b.Radius;
                    float fade = Mathf.Clamp01((1.25f + .5f * seed - t) * 3);
                    var p = b.Centre + Path(ray, t, Mathf.Exp(-3.65f * t));
                    float drift = Mathf.Max(0, t - .88f);
                    p += Sphere(key, steps * 10) * (drift * drift * 3.8f);
                    Dot(p, .42f, b.Tint, fade * (.83f + .17f * Mathf.Sin(23 * t + key * 31)));
                    if (j % 4 == 0)
                    {
                        Dot(p, 1.4f, b.Tint, .14f * fade);
                        Trail(b.Centre, ray, 3.65f, t, Mathf.Min(t, .32f), .07f, b.Tint, .4f * fade, 4);
                    }
                    if (t > .16f)
                    {
                        var inner = b.Centre + Path(ray * .67f, t, Mathf.Exp(-3.65f * (t - .16f)));
                        Dot(inner, .29f, Pearl, fade * .91f);
                    }
                    if (j != 0 || edge % 2 != 0) continue;
                    Dot(p, .68f, Pearl, fade);
                    Haze(Mask.Flash, p, 5.3f, edge, Pearl, fade);
                    if (t >= StarSplit)
                        Scatter(b.Centre + Path(ray, StarSplit, Mathf.Exp(-3.65f * StarSplit)), t - StarSplit, b.Tint, key);
                }
            }
            Vector3 Corner(int i) => Radial(i * Mathf.PI / 5) * (i % 2 == 0 ? 1 : .44f);
        }
    }
}
