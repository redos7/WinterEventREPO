using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // What moves in the town and round it: the small figures in the globe, the lamps, the clockwork, the snow.
        sealed partial class Town
        {
            MiniatureGuests within, beyond;
            Transform globeVillage, farRoot;
            Mesh menMesh;
            MeshRenderer menHere, menThere;
            int menSeen = -1;

            void BuildFigures()
            {
                globeVillage = room.estate != null && room.estate.Root ? room.estate.Root.transform.Find("Keepsake village") : null;
                if (globeVillage)
                {
                    var small = new GameObject("Guests in the globe").transform;
                    small.SetParent(globeVillage, false);
                    made.Add(small.gameObject);
                    // In the miniature's own metres, a little larger than true or nobody would see them.
                    within = new MiniatureGuests(room, small, default)
                    {
                        Here = feet => BehindGlass(feet),
                        Where = feet => (feet - CabaretPlugin.Origin - GlassAt) / GlassScale - new Vector3(0, GlassFloor, 0),
                        Size = 1.45f / GlassScale, Shade = new Color(.5f, .52f, .6f)
                    };
                }
                farRoot = new GameObject("Guests at the back of the room").transform;
                farRoot.SetParent(room.transform, false);
                made.Add(farRoot.gameObject);
                beyond = new MiniatureGuests(room, farRoot, default)
                {
                    Who = actor => light.Contains(actor), Where = feet => feet - CabaretPlugin.Origin, Size = 1, Shade = new Color(.42f, .44f, .5f)
                };
            }
            // Whoever lives in the globe lives here too: the fox, the keeper and the hands of the clock, as they move there.
            readonly List<(Transform there, Transform here)> twins = new();
            void BuildTwins()
            {
                twins.Clear();
                if (!globeVillage) return;
                foreach (Transform one in globeVillage)
                {
                    if (one.name == "Guests in the globe" || one.name == "Small snowmen" || one.GetComponentInChildren<ParticleSystem>(true)) continue;
                    if (!one.GetComponentInChildren<MeshRenderer>(true) && !one.GetComponentInChildren<SkinnedMeshRenderer>(true)) continue;
                    var copy = Instantiate(one.gameObject, root).transform;
                    copy.name = "Town's " + one.name;
                    made.Add(copy.gameObject);
                    foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = false; r.receiveShadows = true; }
                    foreach (var r in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
                    foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    foreach (var s in copy.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(s);
                    var a = one.GetComponentsInChildren<Transform>(true); var b = copy.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < a.Length && i < b.Length; i++) twins.Add((a[i], b[i]));
                    copy.localPosition = one.localPosition + new Vector3(0, GlassFloor, 0);
                    if (one.name == "Lamplighter") Dress(copy);
                }
            }
            // The keeper as one meets him, not as one sees him through the glass: he moves as the small one does.
            void Dress(Transform keeper)
            {
                foreach (var f in keeper.GetComponentsInChildren<MeshFilter>(true))
                {
                    string part = f.name switch { "Painted coat" => "KeeperCoat", "Head" => "KeeperHead", "Glass eyes" => "KeeperEyes", "Waving arm" => "KeeperArm", _ => null };
                    if (part == null || parts == null || !parts.TryGetValue(part, out var mesh)) continue;
                    f.sharedMesh = mesh; f.GetComponent<MeshRenderer>().sharedMaterials = new[] { paint };
                }
            }
            void Mirror()
            {
                foreach (var (there, here) in twins)
                {
                    if (!there || !here) continue;
                    here.localPosition = there.parent == globeVillage ? there.localPosition + new Vector3(0, GlassFloor, 0) : there.localPosition;
                    here.localRotation = there.localRotation; here.localScale = there.localScale;
                    if (here.gameObject.activeSelf != there.gameObject.activeSelf) here.gameObject.SetActive(there.gameObject.activeSelf);
                }
            }
            void ClearFigures() { twins.Clear(); within?.Release(); beyond?.Release(); within = beyond = null; menHere = menThere = null; menMesh = null; menSeen = -1; }

            void Figures(bool near)
            {
                if (near && !Inside) within?.Draw(); else within?.Hide();
                if (Inside) { HushSome(); Sort(); if (light.Count > 0) beyond?.Draw(); else beyond?.Hide(); }
                else beyond?.Hide();
                Snowmen();
            }

            // ---- a snowman for everybody who heard the clock strike, in their robot's colour
            static readonly int Men = GuestMost;
            const int GuestMost = 96;
            // Places before the house and round it, the nearest to its door first; clear of the trees, the lamps, the
            // presents, the path, the fences, the track and whoever lives there. The world hands them out by strides of 89.
            static Vector3[] places;
            static Vector3 ManAt(int spot)
            {
                if (places == null)
                {
                    var stands = new (float x, float z, float r)[]
                    {
                        (-.585f, .29f, .2f), (-.53f, -.27f, .14f), (-.29f, -.499f, .13f), (.49f, -.382f, .12f), (.57f, .187f, .12f), (.122f, -.513f, .165f),
                        (-.24f, .481f, .045f), (.054f, .481f, .045f), (-.353f, .478f, .085f), (.269f, .437f, .085f), (.348f, .294f, .055f), (.412f, .34f, .055f), (.476f, .294f, .055f),
                        (.36f, .6f, .05f), (.25f, .66f, .05f), (-.36f, .6f, .05f), (-.25f, .66f, .05f), (.3f, .63f, .05f), (-.3f, .63f, .05f)
                    };
                    var free = new List<Vector3>();
                    for (int i = -18; i <= 18; i++) for (int k = -18; k <= 18; k++)
                    {
                        float x = i * .042f + (k & 1) * .021f, z = k * .038f, r = Mathf.Sqrt(x * x + z * z);
                        if (r > .77f || Mathf.Abs(x + .1f) < .085f && z > .2f) continue;
                        if (x > -.42f && x < .19f && z > -.26f && z < .29f || x > .1f && x < .55f && z > -.3f && z < .17f || x > -.3f && x < -.1f && z < -.2f && z > -.45f) continue;
                        bool clear = Mathf.Abs(z + .681f) > .05f;
                        foreach (var s in stands) if ((x - s.x) * (x - s.x) + (z - s.z) * (z - s.z) < s.r * s.r) clear = false;
                        if (clear) free.Add(new Vector3(x + .006f * Mathf.Sin(i * 7f + k), .156f, z + .006f * Mathf.Cos(k * 5f + i)));
                    }
                    free.Sort((a, b) => ((a - new Vector3(-.1f, .156f, .36f)).sqrMagnitude).CompareTo((b - new Vector3(-.1f, .156f, .36f)).sqrMagnitude));
                    places = free.ToArray();
                }
                return places[spot * 41 % GuestMost % places.Length];
            }
            void Snowmen()
            {
                var told = NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.glass.men"] as int[];
                int sum = told == null ? 0 : told.Length;
                if (told != null) foreach (int v in told) sum = unchecked(sum * 397 ^ v);
                if (sum == menSeen && menHere) return;
                menSeen = sum;
                if (!menHere)
                {
                    menMesh = new Mesh { name = "Small snowmen", indexFormat = IndexFormat.UInt32 }; made.Add(menMesh);
                    MenPaint();
                    MeshRenderer Show(Transform parent, Vector3 at)
                    {
                        var go = new GameObject("Small snowmen"); go.transform.SetParent(parent, false); go.transform.localPosition = at; made.Add(go);
                        go.AddComponent<MeshFilter>().sharedMesh = menMesh;
                        var r = go.AddComponent<MeshRenderer>();
                        r.sharedMaterial = menPaint;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        return r;
                    }
                    menHere = Show(root, new Vector3(0, GlassFloor, 0));
                    if (globeVillage) menThere = Show(globeVillage, default);
                }
                var p = new List<Vector3>(); var c = new List<Vector2>(); var q9 = new List<Vector3>(); var t = new List<int>();
                if (told != null) foreach (int v in told)
                {
                    int spot = v >> 8, hue = v & 255;
                    if (spot < 0 || spot >= Men) continue;
                    int tint = 3 + Mathf.Min(hue, menRows - 4);
                    var at = ManAt(spot);
                    if (underfoot && underfoot.Raycast(new Ray(root.TransformPoint(at + new Vector3(0, GlassFloor + .1f, 0)), Vector3.down), out var lie, 4))
                        at.y = root.InverseTransformPoint(lie.point).y - GlassFloor - .002f;
                    float turn = Mathf.Atan2(at.x, at.z) + .5f * Mathf.Sin(spot * 7.1f);
                    void Ball(Vector3 o, float r, int ink, float tall = 1)
                    {
                        int b = p.Count, N = r > .005f ? 13 : 7, M = r > .005f ? 7 : 4;
                        for (int j = 0; j <= M; j++) for (int i = 0; i < N; i++)
                        {
                            float u = Mathf.PI * j / M, w = 2 * Mathf.PI * i / N + turn;
                            var n = new Vector3(Mathf.Sin(u) * Mathf.Sin(w), Mathf.Cos(u) * tall, Mathf.Sin(u) * Mathf.Cos(w));
                            p.Add(at + o + n * r);
                            float shade = .62f + .26f * n.y + .16f * Mathf.Max(0, n.x * .5f + n.z * .8f);
                            c.Add(new Vector2((Mathf.Clamp01(shade) * 15 + .5f) / 16, (ink + .5f) / menRows)); q9.Add(new Vector3(n.x, n.y / tall, n.z).normalized);
                        }
                        for (int j = 0; j < M; j++) for (int i = 0; i < N; i++)
                        {
                            int q = b + j * N + i, s = b + j * N + (i + 1) % N;
                            t.Add(q); t.Add(q + N); t.Add(s); t.Add(s); t.Add(q + N); t.Add(s + N);
                        }
                    }
                    const int white = 0;
                    var face = new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)); var side = new Vector3(face.z, 0, -face.x);
                    Ball(new Vector3(0, .009f, 0), .0125f, white); Ball(new Vector3(0, .0245f, 0), .0092f, white); Ball(new Vector3(0, .037f, 0), .0066f, white);
                    Ball(new Vector3(0, .0308f, 0), .0074f, tint, .3f);                                      // scarf
                    Ball(new Vector3(0, .0428f, 0), .0064f, tint, .55f); Ball(new Vector3(0, .0472f, 0), .0022f, white); // hat
                    Ball(new Vector3(0, .0365f, 0) + face * .0074f, .0017f, 1);
                    foreach (int k in new[] { -1, 1 }) Ball(new Vector3(0, .0388f, 0) + face * .0058f + side * (.0024f * k), .001f, 2);
                    for (int k = 0; k < 3; k++) Ball(new Vector3(0, .0195f + .0045f * k, 0) + face * (.0093f - .0004f * k), .0009f, 2);
                    foreach (int k in new[] { -1, 1 }) for (int q = 1; q < 5; q++) Ball(new Vector3(0, .0262f + .0011f * q, 0) + side * (k * (.0072f + .0021f * q)), .0009f, 2); // twigs for arms
                }
                menMesh.Clear();
                menMesh.SetVertices(p); menMesh.SetNormals(q9); menMesh.SetUVs(0, c); menMesh.SetTriangles(t, 0);
                menMesh.RecalculateBounds();
            }

            // Solid and lit like everything round them: a row a colour, its shades along the row.
            Material menPaint;
            int menRows = 4;
            void MenPaint()
            {
                var colours = MetaManager.instance ? MetaManager.instance.colors : null;
                menRows = 3 + Mathf.Max(1, colours != null ? Mathf.Min(colours.Count, 200) : 1);
                var sheet = new Texture2D(16, menRows, TextureFormat.RGB24, false) { name = "Small snowmen", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < menRows; y++)
                {
                    Color ink = y == 0 ? new Color(.92f, .96f, 1) : y == 1 ? new Color(1, .5f, .14f) : y == 2 ? new Color(.07f, .08f, .13f)
                        : colours != null && colours.Count > y - 3 && colours[y - 3] ? colours[y - 3].color : Color.grey;
                    for (int x = 0; x < 16; x++) { float s = x / 15f; sheet.SetPixel(x, y, new Color(ink.r * s, ink.g * s, ink.b * Mathf.Min(1, s + .06f))); }
                }
                sheet.Apply(false, true); made.Add(sheet);
                menPaint = new Material(Shader.Find("Standard")) { name = "Small snowmen", mainTexture = sheet }; made.Add(menPaint);
                menPaint.EnableKeyword("_EMISSION");
                menPaint.SetTexture("_EmissionMap", sheet);
                menPaint.SetColor("_EmissionColor", Color.white * .3f);
                menPaint.SetFloat("_Glossiness", .1f);
            }

            // ---- light
            static readonly Color Candle = new(1, .70f, .38f), Night = new(.52f, .66f, 1);
            Light fire, sky;
            void BuildLamps(Dictionary<string, (Vector3[] v, Vector3[] n, Vector2[] u, int[] t)> shapes, Vector3 well)
            {
                Light Lamp(Vector3 at, Color tint, float power, float range)
                {
                    var l = new GameObject("Town lamp").AddComponent<Light>();
                    l.transform.SetParent(root, false); l.transform.localPosition = at + new Vector3(0, GlassFloor, 0);
                    l.type = LightType.Point; l.color = tint; l.intensity = power; l.range = range; l.shadows = LightShadows.None;
                    lamps.Add(l);
                    return l;
                }
                fire = Lamp(new Vector3(-.31f, .195f, .005f), new Color(1, .52f, .2f), 1.5f, 6.5f);
                Lamp(new Vector3(-.1f, .33f, .06f), Candle, 1.15f, 8);         // the room
                Lamp(new Vector3(-.06f, .262f, -.130f), new Color(1, .80f, .52f), 1.35f, 4.2f); // the bench
                Lamp(new Vector3(-.24f, .355f, .5f), Candle, 1.45f, 10); Lamp(new Vector3(.054f, .355f, .5f), Candle, 1.45f, 10); // before the door
                Lamp(new Vector3(-.5f, .5f, .36f), new Color(1, .76f, .5f), .8f, 9);   // the tree
                Lamp(well + new Vector3(0, .27f, 0), Candle, .85f, 5); Lamp(well + new Vector3(0, .46f, 0), Candle, .9f, 5); Lamp(well + new Vector3(0, .64f, 0), Candle, .85f, 5); Lamp(well + new Vector3(0, .93f, 0), Candle, 1.15f, 7); // the stair, the clock
                sky = Lamp(new Vector3(.3f, 1.25f, .5f), Night, .95f, 34);
            }

            void Live()
            {
                Mirror();
                float t = Time.time;
                fire.intensity = 1.4f + .22f * Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 3.1f) + .12f * Mathf.Sin(t * 13.7f);
                float turned = Since(0), finale = Since(2);
                pendulum.localRotation = Quaternion.Euler(9 * Mathf.Sin(t * 1.9f), 0, 0);
                if (shelfTrain) shelfTrain.localRotation = Quaternion.Euler(0, t * 38, 0);
                float wind = turned < 60 ? Mathf.SmoothStep(0, 1, turned / 1.6f) : 0, run = finale < 60 ? finale : 0;
                key.localRotation = Quaternion.Euler(0, 180, -180 * wind - 90 * Mathf.Min(run, 1));
                float spin = t * 6 + 160 * Mathf.Min(run, 20);
                gears[0].localRotation = Quaternion.Euler(0, 0, spin);
                gears[1].localRotation = Quaternion.Euler(0, 0, -2 * spin + 5);
                gears[2].localRotation = Quaternion.Euler(0, 0, -2 * spin + 3);
            }
        }
    }
}
