using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // What moves over there: the seven lanterns, fireflies, moths at the lamps, frogs that will not be caught, a cat who
        // would rather not, two old machines dancing in the large room to a record, fish, dragonflies, petals.
        sealed partial class Water
        {
            // ---- the ring. A lantern is lit by two at it, one on either side of the water; for one alone their own
            // reflection comes across the ice to stand there, and that takes it a while.
            readonly Vector3[] ringAt = new Vector3[7];
            readonly Transform[] ringFloat = new Transform[7];
            readonly Material[] ringPaper = new Material[7];
            readonly float[] ringLight = new float[7];
            readonly bool[] ringLit = new bool[7], paired = new bool[7];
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
                    paired[k] = false;
                    ringLit[k] = Stamp(LitRow + k) != 0; ringLight[k] = ringLit[k] ? 1 : 0;
                    k++;
                }
                BuildEchoes();
            }
            internal static float Finale => Since(FinaleRow);
            static float Progress(int begun) => begun == 0 ? 0 :
                Mathf.Clamp01(PostRules.Age(EstateCue.Clock, Mathf.Abs(begun)) / (begun < 0 ? 1.4f : 9f));
            // Seen from either side of the ice. One warm light circles a waiting wick.
            // A second, cool light meets it when the skater above is in place.
            bool Wicks(int k, out Vector3 offset, out Color ember, out Color frost)
            {
                offset = default; ember = frost = default;
                int begun = Stamp(BegunRow + k);
                float age = Since(LitRow + k);
                if (begun == 0 && age >= 1.2f) return false;
                bool lit = age < 1.2f;
                float progress = lit ? 1 : Progress(begun);
                float release = lit ? age / 1.2f : 0;
                float a = k * 2.4f + (progress + release * .45f) * (2 * Mathf.PI);
                float radius = Mathf.Lerp(.88f, .29f, progress) + release * .64f;
                offset = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                ember = new Color(1, .64f, .18f, 1 - release);
                if (paired[k]) frost = new Color(.48f, .89f, 1, 1 - release);
                return true;
            }

            // Listen above as well as below. Don't play a chord of old notes on a late dive.
            void WickChanged(int k)
            {
                bool lit = Stamp(LitRow + k) != 0;
                int begun = Stamp(BegunRow + k);
                if (!lit) paired[k] = begun < 0;
                Echo(k, begun);
                if (lit && !ringLit[k] && Since(LitRow + k) < .8f)
                {
                    var w = World(ringAt[k]);
                    RingSound(w, k);
                    if (Answer(k) < .8f) Say("step", w, .36f, .85f);
                    if (Inside) steps[nextStep++ % steps.Length] = new Vector4(w.x, w.z, Time.timeSinceLevelLoad, 2.2f);
                }
                ringLit[k] = lit;
                float want = lit ? 1 : .55f * Progress(begun);
                ringLight[k] = Inside ? Mathf.MoveTowards(ringLight[k], want, Time.deltaTime * (want > ringLight[k] ? .9f : .5f)) : want;
            }

            void Ring()
            {
                float finale = Finale, sunk = finale < 75 ? Mathf.SmoothStep(0, 1, (finale - 2.2f) / 5) * Mathf.SmoothStep(0, 1, (72 - finale) / 4) : 0;
                if (surface) surface.SetFloat(RingId, finale < 75 ? Mathf.SmoothStep(0, 1, (finale - 4) / 4) * Mathf.SmoothStep(0, 1, (75 - finale) / 5) : 0);
                for (int k = 0; k < 7; k++)
                {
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
            void ClearRing()
            {
                for (int k = 0; k < 7; k++)
                {
                    ringFloat[k] = ripples[k, 0] = ripples[k, 1] = null;
                    ringPaper[k] = ripplePaint[k] = null;
                    lampAt[k] = lampGlow[k] = Vector4.zero;
                }
            }

            // ---- small lights, all of them one mesh of cards turned to the eye
            const int Flies = 150, Moths = 21, Cards = Flies + Moths + 13 + 14 + 14 + 26;
            Mesh sparkMesh;
            readonly Vector3[] sparkAt = new Vector3[Cards * 4];
            readonly Color[] sparkTint = new Color[Cards * 4];
            readonly Vector4[] flySeed = new Vector4[Flies];
            readonly Vector3[] flyHome = new Vector3[Flies];
            sealed class Hopper { internal Transform T; internal Vector3 At, From, To; internal float Hop = 1, Wait, Yaw; internal bool Wet; }
            readonly List<Hopper> frogs = new();
            readonly List<Vector3> lampHeads = new();

            void BuildLife()
            {
                var dice = new System.Random(9); float R() => (float)dice.NextDouble();
                int n = Cards; var uv = new Vector2[n * 4]; var tri = new int[n * 6];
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
                for (int i = 0; i < 7; i++)
                {
                    if (!Wicks(i, out var offset, out var ember, out var frost)) continue;
                    var centre = ringFloat[i].localPosition + Vector3.up * (.24f + .39f * ringLight[i]);
                    Card(centre + offset, .115f, ember);
                    if (frost.a > 0) Card(centre - offset, .115f, frost);
                }
                // At the end of the jetty a few fireflies trace the rim of the way home.
                float rim = Mathf.SmoothStep(0, 1, (5 - new Vector2(own.x, own.z).magnitude) / 2.5f);
                if (rim > 0) for (int i = 0; i < 14; i++)
                {
                    float a = i * (Mathf.PI / 7) + .17f * t, pulse = .65f + .35f * Mathf.Sin(3 * a - t * 1.7f);
                    var p = new Vector3(Mathf.Cos(a) * DeepRadius, .10f + .035f * Mathf.Sin(5 * a + t), Mathf.Sin(a) * DeepRadius);
                    Card(p, .045f + .025f * pulse, new Color(1, .79f, .32f, rim * pulse));
                }
                Petals(t, Card);
                while (k < Cards) Card(Vector3.down * 50, 0, Color.clear);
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
            // ---- petals let go by the tree by the glasshouse
            static readonly Vector3 Blossom = new(-13, 0, -3.4f);
            void Petals(float t, System.Action<Vector3, float, Color> card)
            {
                for (int i = 0; i < 26; i++)
                {
                    float a = i * 2.399f, u = Mathf.Repeat(t * (.075f + .02f * (i % 5)) + i * .37f, 1), r = .5f + 1.9f * Mathf.Repeat(i * .618f, 1), h = 3.5f * (1 - u);
                    var at = Blossom + new Vector3(r * Mathf.Cos(a) + .8f * u + .22f * Mathf.Sin(t * 1.9f + i), h + .28f, r * Mathf.Sin(a) + .5f * u + .22f * Mathf.Cos(t * 1.5f + i * 2));
                    float turn = Mathf.Abs(Mathf.Sin(t * 2.7f + i * 1.3f));
                    card(at, .016f + .016f * turn, new Color(1, .74f, .78f, .75f * Mathf.Sin(u * Mathf.PI)));
                }
            }

            // ---- in the large room, and on the bench before it
            const float Bar = 1.875f;       // of the waltz (StillWaterSound.cs)
            Transform dancers, record, catHead, catTail, catBody;
            static readonly Vector3 CatSeat = new(5.22f, 0, -6.02f);
            float catYaw, catPitch, purrs;
            sealed class Dart { internal Transform T, Left, Right; internal Vector3 At, To; internal float Wait; }
            readonly List<Dart> darts = new();
            Transform fish; float leaps = 6, leapt = 9; Vector3 leapAt, leapTo;

            void BuildCompany()
            {
                dancers = Put("Dancers", root, shapes["Dancers"], land, new Vector3(0, .33f, -11.3f)).transform;
                record = Put("Record", root, shapes["Record"], land, new Vector3(-1.45f, 1.138f, -9.2f)).transform;
                var seat = CatSeat + new Vector3(0, GroundAt(CatSeat.x, CatSeat.z) + .467f, 0);
                catBody = Put("Cat", root, shapes["Cat"], land, seat).transform; catBody.localRotation = Quaternion.Euler(0, 24, 0);
                catHead = Put("Cat's head", catBody, shapes["CatHead"], land, new Vector3(0, .235f, .035f)).transform;
                catTail = Put("Cat's tail", catBody, shapes["CatTail"], land, new Vector3(-.05f, .05f, -.12f)).transform;
                fish = Put("Fish", root, shapes["Fish"], both, Vector3.down * 40).transform; fish.localScale = Vector3.one * 1.5f;
                foreach (var home in new[] { new Vector3(-5.6f, .7f, 2.2f), new Vector3(5.7f, .8f, 2.0f), new Vector3(3.4f, .6f, -3.0f) })
                {
                    var d = new Dart { T = Put("Dragonfly", root, shapes["Dragonfly"], land, home).transform, At = home, To = home };
                    d.Right = Put("Wings", d.T, shapes["Wing"], both, new Vector3(.004f, .006f, 0)).transform; d.Left = Put("Wings", d.T, shapes["Wing"], both, new Vector3(-.004f, .006f, 0)).transform;
                    d.T.localScale = Vector3.one * 1.5f; darts.Add(d);
                }
            }
            void Company(Vector3 own)
            {
                if (!dancers) return;
                float t = Time.time, beat = waltz && waltz.isPlaying && waltz.clip ? waltz.time / Bar : t / Bar;
                // Once round in four bars, a slow circle over the carpet, a rise on every first beat.
                float turn = beat * 90, path = beat * 360 / 16 * Mathf.Deg2Rad, rise = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
                dancers.localPosition = new Vector3(1.75f * Mathf.Sin(path), .33f + .022f * rise, -10.9f + .78f * Mathf.Cos(path));
                dancers.localRotation = Quaternion.Euler(2.2f * Mathf.Sin(beat * Mathf.PI * 2), turn, 2.6f * Mathf.Sin(beat * Mathf.PI));
                record.localRotation = Quaternion.Euler(0, t * 200, 0);

                // It looks at whoever is near, blinks and purrs at whoever is nearer, and says nothing.
                var to = own + new Vector3(0, 1.1f, 0) - (catBody.localPosition + new Vector3(0, .25f, 0)); float far = to.magnitude;
                float yaw = far < 6 ? Mathf.Clamp(Mathf.DeltaAngle(24, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -78, 78) : 26 * Mathf.Sin(t * .23f) * Mathf.Sin(t * .11f), pitch = far < 6 ? Mathf.Clamp(-Mathf.Asin(to.y / Mathf.Max(far, .1f)) * Mathf.Rad2Deg, -42, 12) : 4 * Mathf.Sin(t * .31f);
                float ease = 1 - Mathf.Exp(-3.2f * Time.deltaTime); catYaw = Mathf.Lerp(catYaw, yaw, ease); catPitch = Mathf.Lerp(catPitch, pitch, ease);
                catHead.localRotation = Quaternion.Euler(catPitch, catYaw, 3 * Mathf.Sin(t * .6f));
                catTail.localRotation = Quaternion.Euler(8 * Mathf.Sin(t * 1.1f), 0, 16 * Mathf.Sin(t * 1.4f) * (.5f + .5f * Mathf.Sin(t * .37f)));
                catBody.localScale = new Vector3(1, 1 + .012f * Mathf.Sin(t * 2.4f), 1);
                purrs -= Time.deltaTime; if (far < 1.7f && purrs <= 0) { purrs = 2.35f; Say("purr", World(catBody.localPosition), .5f); }

                foreach (var d in darts)
                {
                    d.Wait -= Time.deltaTime;
                    var fled = d.At - own - Vector3.up; bool shy = fled.magnitude < 1.3f && d.Wait < 1.2f;
                    if (d.Wait <= 0 || shy)
                    {
                        d.Wait = Random.Range(1.4f, 4f);
                        float a = Random.Range(0, 6.283f), r = Random.Range(.62f, 1.02f);
                        d.To = new Vector3(7.4f * r * Mathf.Cos(a), Random.Range(.35f, 1.25f), 4.4f * r * Mathf.Sin(a));
                        if ((d.To - d.At).magnitude > 4.5f) d.To = d.At + (d.To - d.At).normalized * 3.2f;
                    }
                    var step = d.To - d.At; d.At += step * (1 - Mathf.Exp(-4.5f * Time.deltaTime));
                    d.T.localPosition = d.At + new Vector3(0, .02f * Mathf.Sin(t * 3.1f + d.Wait), 0);
                    if (step.sqrMagnitude > .01f) d.T.localRotation = Quaternion.Slerp(d.T.localRotation, Quaternion.LookRotation(new Vector3(step.x, step.y * .3f, step.z)), 1 - Mathf.Exp(-9 * Time.deltaTime));
                    float flap = 24 * Mathf.Sin(t * 62 + d.Wait * 7);
                    d.Right.localRotation = Quaternion.Euler(0, 0, flap); d.Left.localRotation = Quaternion.Euler(0, 180, flap) * Quaternion.Euler(0, 0, 0);
                }

                leaps -= Time.deltaTime; leapt += Time.deltaTime / .78f;
                if (leaps <= 0)
                {
                    leaps = Random.Range(9f, 21f); leapt = 0; float a = Random.Range(0, 6.283f), r = Random.Range(.45f, .8f), way = Random.Range(0, 6.283f);
                    leapAt = new Vector3(7.2f * r * Mathf.Cos(a), 0, 4.2f * r * Mathf.Sin(a)); if (Mathf.Abs(leapAt.x) < 1.3f && leapAt.z > 0) leapAt.x = 2.2f;
                    leapTo = leapAt + new Vector3(Mathf.Cos(way), 0, Mathf.Sin(way)) * .75f; Splash(leapAt, 1.2f);
                }
                if (leapt < 1)
                {
                    fish.localPosition = Vector3.Lerp(leapAt, leapTo, leapt) + Vector3.up * (4 * .46f * leapt * (1 - leapt) - .03f); var d = leapTo - leapAt;
                    fish.localRotation = Quaternion.LookRotation(new Vector3(d.x, 1.84f * (1 - 2 * leapt), d.z)) * Quaternion.Euler(0, 9 * Mathf.Sin(leapt * 30), 0);
                }
                else if (fish.localPosition.y > -10) { fish.localPosition = Vector3.down * 40; if (leapt < 2) Splash(leapTo, 2); }
            }
            void Splash(Vector3 own, float much) { var w = World(own); steps[nextStep++ % steps.Length] = new Vector4(w.x, w.z, Time.timeSinceLevelLoad, much); FrogSound(w, true); }
            void ClearLife() { sparkMesh = null; frogs.Clear(); lampHeads.Clear(); darts.Clear(); dancers = record = catHead = catTail = catBody = fish = null; }
        }
    }
}
