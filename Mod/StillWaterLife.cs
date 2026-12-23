using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // What moves over there: the seven lanterns, fireflies, moths at the lamps, frogs that will not be caught.
        sealed partial class Water
        {
            // ---- the ring. A lantern is lit by two at it, one on either side of the water; for one alone their own
            // reflection comes across the ice to stand there, and that takes it a while.
            readonly Vector3[] ringAt = new Vector3[7];
            readonly Transform[] ringFloat = new Transform[7];
            readonly Material[] ringPaper = new Material[7];
            readonly float[] ringLight = new float[7];
            readonly bool[] ringLit = new bool[7];
            static readonly Color Gold = new(1, .62f, .25f);

            void BuildRing()
            {
                int k = 0;
                foreach (var p in plan["lanterns"])
                {
                    ringAt[k] = new Vector3((float)p[0], 0, (float)p[1]);
                    var f = ringFloat[k] = new GameObject("Lantern of the ring").transform; f.SetParent(root, false); f.localPosition = ringAt[k];
                    f.localRotation = Quaternion.Euler(0, 51 * k, 0);
                    Put("Leaf", f, shapes["RingLeaf"], both); Put("Frame", f, shapes["RingFrame"], land);
                    ringPaper[k] = Paint("StillLand", "Ring paper"); Put("Paper", f, shapes["RingPaper"], ringPaper[k]);
                    ringLit[k] = Stamp(LitRow + k) != 0; ringLight[k] = ringLit[k] ? 1 : 0;
                    k++;
                }
            }
            internal static float Finale => Since(FinaleRow);
            /// How far a lantern has come: nothing, a glimmer that grows while somebody stands at it, lit.
            static float Kindled(int k)
            {
                if (Stamp(LitRow + k) != 0) return 1;
                int b = Stamp(BegunRow + k); if (b == 0) return 0;
                return Mathf.Clamp01(PostRules.Age(EstateCue.Clock, Mathf.Abs(b)) / (b < 0 ? 1.4f : 9f)) * .55f;
            }
            void Ring(Vector3 own)
            {
                float finale = Finale, sunk = finale < 75 ? Mathf.SmoothStep(0, 1, (finale - 2.2f) / 5) * Mathf.SmoothStep(0, 1, (72 - finale) / 4) : 0;
                if (surface) surface.SetFloat(RingId, finale < 75 ? Mathf.SmoothStep(0, 1, (finale - 4) / 4) * Mathf.SmoothStep(0, 1, (75 - finale) / 5) : 0);
                for (int k = 0; k < 7; k++)
                {
                    bool lit = Stamp(LitRow + k) != 0;
                    if (lit && !ringLit[k]) { RingSound(World(ringAt[k]), k); var w = World(ringAt[k]); steps[nextStep++ % steps.Length] = new Vector4(w.x, w.z, Time.timeSinceLevelLoad, 2.2f); }
                    ringLit[k] = lit;
                    float want = Kindled(k); ringLight[k] = Mathf.MoveTowards(ringLight[k], want, Time.deltaTime * (want > ringLight[k] ? .9f : .5f));
                    float flicker = .93f + .07f * Mathf.PerlinNoise(Time.time * 2.3f, k * 7), on = ringLight[k] * flicker;
                    ringPaper[k].SetColor(TintId, Color.Lerp(new Color(.50f, .41f, .38f), Gold * 1.15f, on));
                    float bob = .008f * Mathf.Sin(Time.time * 1.1f + k * 2);
                    // At the end they go down together and come up through the ice (StillWaterIce.cs).
                    ringFloat[k].localPosition = ringAt[k] + new Vector3(0, bob - .75f * sunk, 0);
                    ringFloat[k].localRotation = Quaternion.Euler(1.5f * Mathf.Sin(Time.time * .8f + k), 51 * k + 6 * Mathf.Sin(Time.time * .13f + k), 1.5f * Mathf.Cos(Time.time * .9f + k));
                    lampAt[k] = World(ringAt[k] + new Vector3(0, .3f - .5f * sunk, 0)); lampAt[k].w = 4.2f; lampGlow[k] = new Vector4(1, .55f, .20f, 0) * (1.9f * on * (1 - .8f * sunk));
                    shineAt[7 + k] = lampAt[k]; shineAt[7 + k].w = on > .02f ? 1 : 0; shineGlow[7 + k] = new Vector4(1, .60f, .25f, 0) * (on * (1 - sunk));
                }
            }
            /// The lantern somebody here stands at, if it is not lit yet.
            int RingNear(Vector3 own, float reach = 1.05f)
            {
                for (int k = 0; k < 7; k++) if (Stamp(LitRow + k) == 0 && (new Vector2(own.x, own.z) - new Vector2(ringAt[k].x, ringAt[k].z)).sqrMagnitude < reach * reach) return k;
                return -1;
            }
            void ClearRing() { for (int k = 0; k < 7; k++) { ringFloat[k] = null; ringPaper[k] = null; lampAt[k] = lampGlow[k] = Vector4.zero; } }

            // ---- small lights, all of them one mesh of cards turned to the eye
            const int Flies = 150, Moths = 21;
            Mesh sparkMesh;
            readonly Vector3[] sparkAt = new Vector3[(Flies + Moths + 24) * 4];
            readonly Color[] sparkTint = new Color[(Flies + Moths + 24) * 4];
            readonly Vector4[] flySeed = new Vector4[Flies];
            readonly Vector3[] flyHome = new Vector3[Flies];
            sealed class Hopper { internal Transform T; internal Vector3 At, From, To; internal float Hop = 1, Wait, Yaw; internal bool Wet; }
            readonly List<Hopper> frogs = new();
            readonly List<Vector3> lampHeads = new();

            void BuildLife()
            {
                var dice = new System.Random(9); float R() => (float)dice.NextDouble();
                int n = Flies + Moths + 24; var uv = new Vector2[n * 4]; var tri = new int[n * 6];
                for (int i = 0; i < n; i++)
                {
                    uv[4 * i] = new Vector2(0, 0); uv[4 * i + 1] = new Vector2(0, 1); uv[4 * i + 2] = new Vector2(1, 1); uv[4 * i + 3] = new Vector2(1, 0);
                    int a = 4 * i, t = 6 * i; tri[t] = a; tri[t + 1] = a + 1; tri[t + 2] = a + 2; tri[t + 3] = a; tri[t + 4] = a + 2; tri[t + 5] = a + 3;
                }
                sparkMesh = new Mesh { name = "Fireflies", vertices = sparkAt, uv = uv, triangles = tri, bounds = new Bounds(new Vector3(0, 2, 0), new Vector3(40, 10, 40)) }; sparkMesh.MarkDynamic(); made.Add(sparkMesh);
                Put("Fireflies", root, sparkMesh, Paint("StillGlow", "Fireflies"));
                for (int i = 0; i < Flies; i++)
                {
                    float a = R() * 6.283f, d = Mathf.Sqrt(R()); var p = new Vector3(15.6f * d * Mathf.Cos(a), 0, 13.6f * d * Mathf.Sin(a)); if (p.z < -8) p.z = -8 + R() * 3;
                    p.y = GroundAt(p.x, p.z) + .25f + 1.5f * R() * R(); flyHome[i] = p; flySeed[i] = new Vector4(R(), R(), R(), R());
                }
                lampHeads.Clear();
                foreach (var p in plan["lamps"]) { float x = (float)p[0], z = (float)p[1]; lampHeads.Add(new Vector3(x + (x > 0 ? -.55f : .55f), GroundAt(x, z) + 2.0f, z)); }
                foreach (var (x, z, yaw) in new[] { (-5.2f, 4.0f, 120f), (5.9f, 2.9f, 250f), (-6.7f, -2.6f, 60f), (3.3f, -4.5f, 330f), (6.9f, -1.9f, 280f) })
                {
                    var f = new Hopper { T = Put("Frog", root, shapes["Frog"], land).transform, At = new Vector3(x, Mathf.Max(.02f, GroundAt(x, z)), z), Yaw = yaw };
                    f.T.localScale = Vector3.one * 1.25f; f.T.localPosition = f.At; frogs.Add(f);
                }
            }

            void Life(Vector3 own)
            {
                var eye = Camera.main; if (!eye || !sparkMesh || !root) return;
                Vector3 right = root.InverseTransformDirection(eye.transform.right), up = root.InverseTransformDirection(eye.transform.up); float t = Time.time; int k = 0;
                void Card(Vector3 at, float size, Color tint) { int a = 4 * k++; var x = right * size; var y = up * size; sparkAt[a] = at - x - y; sparkAt[a + 1] = at - x + y; sparkAt[a + 2] = at + x + y; sparkAt[a + 3] = at + x - y; for (int q = 0; q < 4; q++) sparkTint[a + q] = tint; }
                for (int i = 0; i < Flies; i++)
                {
                    var s = flySeed[i]; float u = t * (.10f + .12f * s.x) + s.y * 40;
                    var at = flyHome[i] + new Vector3(1.4f * Mathf.Sin(u * 1.3f + s.z * 6) + .5f * Mathf.Sin(u * 3.1f), .35f * Mathf.Sin(u * 1.9f + s.w * 6), 1.4f * Mathf.Cos(u + s.x * 6) + .5f * Mathf.Cos(u * 2.7f));
                    // They make room for whoever walks through them.
                    var d = at - own - Vector3.up; float far = d.magnitude; if (far < 1.3f) at += d / Mathf.Max(far, .1f) * (1.3f - far) * .8f;
                    float beat = Mathf.Sin(t * (.55f + .5f * s.z) + s.w * 20), glow = Mathf.SmoothStep(0, 1, beat * 1.6f - .3f);
                    Card(at, .018f + .036f * glow, new Color(.75f, 1, .22f, .10f + 1.5f * glow));
                }
                for (int i = 0; i < Moths; i++)
                {
                    var lamp = lampHeads.Count > 0 ? lampHeads[i % lampHeads.Count] : Vector3.zero; float a = t * (2.1f + (i * 37 % 11) * .22f) + i * 2.4f, r = .36f + .16f * Mathf.Sin(t * 1.7f + i), flap = .55f + .45f * Mathf.Abs(Mathf.Sin(t * 21 + i));
                    Card(lamp + new Vector3(r * Mathf.Cos(a), .14f * Mathf.Sin(t * 2.9f + i * 1.7f), r * Mathf.Sin(a * 1.13f)), .021f * flap + .008f, new Color(1, .80f, .52f, .8f));
                }
                // Halos of the ring, and what rises off a lantern just lit.
                for (int i = 0; i < 7; i++) Card(ringFloat[i].localPosition + new Vector3(0, .24f, 0), .62f, new Color(1, .50f, .18f, .20f * ringLight[i]));
                foreach (var h in lampHeads) if (k < Flies + Moths + 13) Card(h, .85f, new Color(1, .48f, .17f, .13f));
                while (k < Flies + Moths + 24) Card(Vector3.down * 50, 0, Color.clear);
                sparkMesh.vertices = sparkAt; sparkMesh.colors = sparkTint;

                foreach (var f in frogs)
                {
                    if (f.Hop < 1)
                    {
                        f.Hop = Mathf.Min(1, f.Hop + Time.deltaTime / .62f);
                        f.At = Vector3.Lerp(f.From, f.To, f.Hop) + Vector3.up * (4 * .42f * f.Hop * (1 - f.Hop));
                        if (f.Hop >= 1) { f.Wait = Random.Range(3f, 7f); if (f.To.y < .03f) { var w = World(f.To); steps[nextStep++ % steps.Length] = new Vector4(w.x, w.z, Time.timeSinceLevelLoad, 1.6f); FrogSound(w, true); } }
                    }
                    else
                    {
                        f.Wait -= Time.deltaTime; var away = f.At - own; away.y = 0;
                        if (away.magnitude < 1.5f && f.Wait < 6.4f || f.Wait < -8)
                        {
                            // Off the way they are not wanted, and home again when it is quiet.
                            var way = away.magnitude < 1.5f ? away.normalized : Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward;
                            var to = f.At + way * Random.Range(.8f, 1.5f); if (new Vector2(to.x, to.z).magnitude < 2 || Mathf.Abs(to.x) > 9 || Mathf.Abs(to.z) > 7.4f) to = f.At + (new Vector3(to.x < 0 ? -5 : 5, 0, to.z < 0 ? -3.4f : 3.4f) - f.At).normalized;
                            to.y = OnWater(to) ? .012f : GroundAt(to.x, to.z); f.From = f.At; f.To = to; f.Hop = 0; f.Yaw = Mathf.Atan2(to.x - f.At.x, to.z - f.At.z) * Mathf.Rad2Deg; FrogSound(World(f.At), false);
                        }
                    }
                    f.T.localPosition = f.At; f.T.localRotation = Quaternion.Slerp(f.T.localRotation, Quaternion.Euler(f.Hop < 1 ? -26 * Mathf.Cos(f.Hop * Mathf.PI) : 0, f.Yaw, 0), 1 - Mathf.Exp(-12 * Time.deltaTime));
                    f.T.localScale = new Vector3(1.25f, 1.25f * (1 + (f.Hop < 1 ? .15f : .035f * Mathf.Sin(t * 5 + f.Yaw))), 1.25f);
                }
            }
            void ClearLife() { sparkMesh = null; frogs.Clear(); lampHeads.Clear(); }
        }
    }
}
