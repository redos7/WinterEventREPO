using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Water
        {
            // A gold wave from the diver and an icy one from the reflection.
            // Both faces of the pond use the same two server stamps. The optional
            // mask distinguishes a caught echo from an ordinary lighting.
            static int EchoMask => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.water.echo"] is int mask ? mask : -1;
            readonly Transform[,] ripples = new Transform[7, 2];
            readonly Material[] ripplePaint = new Material[7];
            readonly int[] sounded = new int[7], prepared = new int[7];

            // Four beats of the waltz. The server gives the crouch extra time to arrive.
            const float EchoPeriod = 2.5f, Meet = 1.6f, Part = 2.1f;
            static float EchoPhase(float age) => age < 3 * EchoPeriod ? Mathf.Repeat(age, EchoPeriod) : float.PositiveInfinity;
            static bool Meeting(float phase) => phase >= Meet && phase <= Part;
            static float Answer(int k)
            {
                int mask = EchoMask;
                return mask > 0 && (mask & (1 << k)) != 0 ? Since(LitRow + k) : float.PositiveInfinity;
            }
            int NearbyAnswer()
            {
                for (int k = 0; k < 7; k++)
                    if (Answer(k) < 1.2f && (ringAt[k] - ownAt).sqrMagnitude < 1.5f) return k;
                return -1;
            }

            string EchoHint()
            {
                if (EchoMask < 0 || way != Way.None || ownAt.y > .35f) return "";
                int k = RingNear(ownAt);
                if (k < 0) return NearbyAnswer() >= 0 ? L.T("Эхо зажгло фонарь") : "";
                int stamp = Stamp(BegunRow + k);
                if (stamp < 0) return L.T("Вас нашли на льду • Останьтесь у фонаря");
                if (stamp == 0) return "";
                float age = Since(BegunRow + k), phase = EchoPhase(age);
                if (age > 2 * EchoPeriod + Part) return "";
                // Don't tell the guest to stand up again while the server is
                // still processing a well-timed crouch.
                if (PlayerController.instance && PlayerController.instance.Crouching)
                    return phase >= Meet && phase < Part + .28f ? "" : L.T("Встаньте, чтобы поймать следующее эхо");
                return Meeting(phase) ? L.T("Кольца совпали • Присядьте сейчас!") :
                    L.T("Присядьте, когда кольца совпадут");
            }

            // A fine line and a soft halo, with eight bright points. Two meshes
            // shared by all seven wicks, with no geometry updates during play.
            Mesh Ripple(Color tint)
            {
                const int n = 96;
                var v = new Vector3[4*n]; var uv = new Vector2[v.Length];
                var colours = new Color[v.Length]; var triangles = new int[12*n];
                for (int i = 0; i < n; i++)
                {
                    float a = i * (2 * Mathf.PI / n);
                    var spoke = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float peak = i % 12 == 0 ? 1 : 0;
                    for (int j = 0; j < 2; j++)
                    {
                        float width = j == 0 ? .035f + .077f * peak : .125f + .08f * peak;
                        int b = 4*i + 2*j, next = (b + 4) % v.Length;
                        v[b] = spoke * (1 - width); v[b+1] = spoke * (1 + width);
                        uv[b] = new Vector2(.5f, 0); uv[b+1] = new Vector2(.5f, 1);
                        tint.a = j == 0 ? .86f + peak * .43f : .23f;
                        colours[b] = colours[b+1] = tint;
                        int q = i*12 + j*6;
                        triangles[q] = b; triangles[q+1] = next; triangles[q+2] = b+1;
                        triangles[q+3] = b+1; triangles[q+4] = next; triangles[q+5] = next+1;
                    }
                }
                var mesh = new Mesh { name = "Echo on the ice", vertices = v, uv = uv, colors = colours, triangles = triangles };
                mesh.RecalculateBounds(); made.Add(mesh); return mesh;
            }
            void BuildEchoes()
            {
                if (EchoMask < 0) return;
                var warm = Ripple(Gold);
                var cool = Ripple(new Color(.28f, .83f, 1));
                for (int k = 0; k < 7; k++)
                {
                    prepared[k] = sounded[k] = 0;
                    ripplePaint[k] = Paint("StillGlow", "Lantern echo", 3011);
                    for (int i = 0; i < 2; i++)
                    {
                        var f = Put("Lantern echo", room.transform, i == 0 ? warm : cool, ripplePaint[k]).transform;
                        ripples[k, i] = f;
                        f.gameObject.SetActive(false);
                        made.Add(f.gameObject);
                    }
                }
            }

            void Echo(int k, int begun)
            {
                if (!ripplePaint[k]) return;
                bool pair = begun < 0;
                float answer = paired[k] ? Since(LitRow + k) : Answer(k);
                float age = Since(BegunRow + k);
                float phase = EchoPhase(age);
                bool returning = answer < 1.2f, visible = returning || pair || age < 3 * EchoPeriod;
                for (int i = 0; i < 2; i++)
                {
                    var go = ripples[k, i].gameObject;
                    if (go.activeSelf != visible) go.SetActive(visible);
                }
                if (!visible) { prepared[k] = sounded[k] = 0; return; }

                float light, spin, gold, frost;
                if (returning)
                {
                    light = 1.3f * (1 - Smooth(.12f, 1.2f, answer));
                    spin = 45 + answer * 70;
                    float r = 1 - Mathf.Pow(1 - answer / 1.2f, 2);
                    gold = .86f + 1.95f * r;
                    frost = .86f + 1.30f * r;
                }
                else if (pair)
                {
                    // The skater takes over from the reflection. Two rings
                    // spiralling together on both faces, no crouch cue.
                    float u = Smooth(0, 1.4f, age);
                    spin = 45 * u;
                    gold = .86f - .51f * (1 - u);
                    frost = .86f + .51f * (1 - u);
                    light = .50f + .42f * u;
                    if (prepared[k] != begun && age < .25f)
                    {
                        prepared[k] = begun;
                        Say("note", World(ringAt[k]), .19f, Seven[k] * .75f);
                    }
                }
                else
                {
                    // The eight tips coincide exactly for the whole cue.
                    // Keep moving at the end so the lines stay distinct until
                    // the server's catch window has opened.
                    float u = Mathf.Clamp01((phase - .04f) / (Meet - .04f));
                    u = u * u * (2 - u);
                    float release = Smooth(Part, EchoPeriod, phase);
                    float spread = .55f * (1 - u + .7f * release);
                    gold = .86f - spread; frost = .86f + spread;
                    spin = 45 * (u + release);
                    float pulse = Smooth(Meet - .08f, Meet, phase) * (1 - Smooth(Meet, Part, phase));
                    light = (.38f + .38f * u + .27f * pulse) * Smooth(0, .22f, phase) * (1 - release);
                    int cue = unchecked(begun + Mathf.FloorToInt(age / EchoPeriod)*2500);
                    bool local = Inside && (ringAt[k] - ownAt).sqrMagnitude < 1.5f;
                    if (local && prepared[k] != cue && phase >= Meet - .45f && phase < Meet - .2f)
                    {
                        prepared[k] = cue;
                        Say("note", World(ringAt[k]), .14f, Seven[k] * .5f);
                    }
                    if (Meeting(phase) && sounded[k] != cue)
                    {
                        sounded[k] = cue;
                        Say("note", World(ringAt[k]), local ? .28f : .12f, Seven[k] * .75f);
                    }
                }
                ripplePaint[k].SetFloat("_Gain", light);
                var at = World(ringAt[k]);
                at.y += Inside ? -.065f : IceTop - WaterAt.y + .026f;
                for (int i = 0; i < 2; i++)
                {
                    var f = ripples[k, i];
                    f.position = at;
                    f.localScale = Vector3.one * (i == 0 ? gold : frost);
                    f.localRotation = Quaternion.Euler(0, i == 0 ? spin : -spin, 0);
                }
            }
        }
    }
}
