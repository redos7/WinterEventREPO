using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Dawn
        {
            sealed class Bud
            {
                internal readonly Transform[] Petals = new Transform[16];
                internal Transform Heart, Light, Sparks, Guide, Trail, Constellation;
                internal MeshRenderer Halo;
                internal Vector3 At;
                internal float Echo = -100;
                internal int Heard;
            }

            int lastMarks = -1, heardDawn;
            static readonly int Lamps = Shader.PropertyToID("_StillLamps"), Radiance = Shader.PropertyToID("_StillGlow");
            static readonly float[] Heights = { .72f, .28f, 1.35f, .28f, .72f };

            void MakeFlower(int i)
            {
                var p = buds[i];
                var at = p - new Vector3(p.x, 0, p.z).normalized * 1.72f + Vector3.up * Heights[i];
                var b = flowers[i] = new Bud { At = at };
                b.Heart = Put("Heart", root, at);
                b.Light = Put("*Halo", root, at);
                b.Halo = b.Light.GetComponent<MeshRenderer>();
                b.Guide = Put("*Spark", root, at);
                b.Sparks = Put("*Fireflies", root, at);
                b.Trail = Put("*Ember trail", root, at);
                b.Constellation = Put("*Vane" + i, root, Vector3.zero, dust);
                for (int j = 0; j < b.Petals.Length; j++)
                {
                    var petal = b.Petals[j] = Put(j < 8 ? "Petal" + i : "Sepal", root, at);
                    petal.localScale = Vector3.one * (j >= 8 ? 1.04f : .92f);
                }
            }

            static void FloatKey(Transform key, Vector3 at, float yaw, float t)
            {
                key.localPosition = at + Vector3.up * (.054f * Mathf.Sin(1.74f * t));
                key.localRotation = Quaternion.Euler(0, yaw + 28 * Mathf.Sin(t), -20 + 9 * Mathf.Cos(1.3f * t));
            }
            void Lamp(int i, Vector3 p, float r, Vector3 tint)
            {
                p = root.TransformPoint(p);
                sources[i] = new Vector4(p.x, p.y, p.z, r);
                colours[i] = tint;
            }
            static float Ease(float u) => Mathf.SmoothStep(0, 1, u);

            void Animate(float t, int clock, int[] row, int personal)
            {
                int next = Next(row);
                float age = row[5] == 0 ? -1 : PostRules.Age(clock, row[5]);
                float dawn = Ease((age - 1) / 10);
                Procession(t, clock, row, next, age, dawn);
                morning.SetColor("_Tint", new Color(1, 1, 1, dawn));
                bark.SetColor("_Air", Color.Lerp(new Color(.115f, .135f, .32f), new Color(.62f, .29f, .36f), dawn));
                bark.SetColor("_Tint", Color.Lerp(new Color(.82f,.93f,1), new Color(1.12f,1.06f,.98f), dawn));
                dust.SetFloat("_Show", 1 - .81f * dawn);
                sun.gameObject.SetActive(age >= 0);
                sun.localPosition = new Vector3(-22, Mathf.Lerp(-23, 35, dawn), 59);
                stars.localRotation = Quaternion.Euler(0, t * .18f, 0);
                cloud.localRotation = Quaternion.Euler(0, -t * .44f, 0);
                pollen.localRotation = Quaternion.Euler(0, t * 2.3f, 0);
                pollen.localPosition = Vector3.up * (1.51f * Mathf.Sin(.47f * t));
                warmth.intensity = 1.08f + dawn * 1.25f;
                FloatKey(returnLow, spawn + new Vector3(0,.58f,-1.31f), 0, t);
                FloatKey(returnHigh, exit + new Vector3(0,.53f,-.43f), -15, t);
                calling.gameObject.SetActive(next == 5 && age < 0);
                calling.localPosition = summit + Vector3.up * (.17f + .06f * Mathf.Sin(t*2));
                Lamp(0, summit + Vector3.up, 5.8f, new Vector3(.28f, .105f, .036f) * (next == 5 ? 2 : .4f));
                for (int i = 0; i < 5; i++)
                {
                    var b = flowers[i];
                    bool mine = (personal & (1 << i)) != 0;
                    float opened = row[i] == 0 ? -1 : PostRules.Age(clock, row[i]);
                    // One confirmation even when our own mark and the shared bloom arrive together.
                    if (lastMarks >= 0 && ((row[i] != b.Heard && opened >= 0 && opened < 2) ||
                        (mine && (lastMarks & (1 << i)) == 0)))
                    {
                        b.Echo = Time.unscaledTime;
                        Note(i, b.At);
                    }
                    b.Heard = row[i];
                    float pause = t * 2.13f + i, pulse = .5f + .5f * Mathf.Sin(pause);
                    float open = Ease(opened / 1.28f), flash = Mathf.Clamp01(1 - (Time.unscaledTime - b.Echo) / 1.5f);
                    float bright = opened >= 0 ? .7f + .12f * pulse : i == next ? .48f + .30f * pulse : .02f;
                    b.Light.localPosition = b.At + Vector3.up * Mathf.Lerp(.71f, .34f, open);
                    // HighGlow takes its size from the mesh. Drive brightness per flower.
                    emission.SetFloat(ShowId, bright * .78f + flash * .43f);
                    b.Halo.SetPropertyBlock(emission);
                    b.Heart.localScale = Vector3.one * (.48f + open * .57f + .22f * flash);
                    b.Guide.gameObject.SetActive(i == next || opened >= 0 && !mine);
                    b.Guide.localPosition = b.At + Vector3.up * (1.07f + .12f * pulse);
                    bool trail = opened > .38f && opened < 3.98f;
                    b.Trail.gameObject.SetActive(trail);
                    b.Constellation.gameObject.SetActive(opened > 3.7f);
                    if (trail)
                    {
                        float u = (opened - .38f) / 3.6f;
                        var from = b.At + Vector3.up;
                        var toSky = from + from.normalized * 19 + Vector3.up * 26;
                        var curl = Vector3.Cross(Vector3.up, from).normalized * 5;
                        b.Trail.localPosition = Vector3.Lerp(from, toSky, u) + curl * Mathf.Sin(u * Mathf.PI);
                        b.Trail.localRotation = Quaternion.LookRotation(toSky - from + curl * (Mathf.PI * Mathf.Cos(u * Mathf.PI)));
                        b.Trail.localScale = Vector3.one * (Ease(u * 5) * Ease((1 - u) * 6) * 2);
                    }
                    b.Sparks.gameObject.SetActive(flash > 0);
                    if (flash > 0)
                    {
                        b.Sparks.localScale = Vector3.one * (1.7f * (1 - flash * flash));
                        b.Sparks.localPosition = b.At + Vector3.up * (1.6f * (1 - flash));
                        b.Sparks.localRotation = Quaternion.Euler(0, flash * 93, 0);
                    }
                    for (int j = 0; j < b.Petals.Length; j++)
                    {
                        float u = Ease((opened - .037f * (j % 4)) / (j < 8 ? 1.25f : .79f));
                        b.Petals[j].localRotation = Quaternion.Euler(Mathf.Lerp(-39, j < 8 ? 8 : 28, u) +
                            3 * Mathf.Sin(pause + j * .79f), j * 45 + (j < 8 ? 0 : 22.5f), 0);
                    }
                    Lamp(i+1, b.Light.localPosition, 4.6f, lightOf[i] * (.48f * bright + .73f * flash));
                    ReleaseLanterns(i, t, opened);
                    bool rides = mine && NativeCabaretClient.Implements("dawn_wind");
                    if (circles[i].gameObject.activeSelf != rides) circles[i].gameObject.SetActive(rides);
                    if (rides)
                    {
                        circles[i].localScale = Vector3.one * (1.30f + .06f * pulse);
                        var route = Landing(i) - buds[i];
                        var cross = Vector3.Cross(Vector3.up, route).normalized;
                        for (int j = 0; j < 3; ++j)
                        {
                            float u = Mathf.Repeat(t * .59f - j * .057f + i * .31f, 1);
                            var p = buds[i] + route * u + Vector3.up * (.23f + 6.25f * Mathf.Sin(u * Mathf.PI));
                            wisps[i,j].position = root.TransformPoint(p + cross * (.32f * Mathf.Sin(u * 14)));
                            wisps[i,j].localScale = Vector3.one * ((.92f - .24f*j) * Ease((1-u)*6));
                        }
                    }
                }
                Lamp(11, spawn + Vector3.up, 5.5f, new Vector3(.39f,.11f,.045f));
                bark.SetVectorArray(Lamps, sources); bark.SetVectorArray(Radiance, colours);
                bird.Tick(t, age);
                Sound(age, row[5]);
                lastMarks = personal;
            }
        }
    }
}
