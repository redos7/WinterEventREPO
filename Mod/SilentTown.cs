using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The set and what is played on it. Everything moves by the film's clock alone, so everybody sees the same.
        sealed partial class Film
        {
            Transform gent, lady, girl, hatT, roseT, lampOn, lampOff, leverT, trainT, cardT, moonT;
            readonly MeshFilter[] walker = new MeshFilter[3];
            readonly Mesh[,] steps = new Mesh[3, 4];
            TextMeshPro words; TextMeshPro names;
            Material flat; Light lampLight;
            Vector3 roseNow;
            string said = "";
            Vector3 Stand(Vector3 own) => CabaretPlugin.Origin + FilmAt + own;
            Vector3 RoseAt => root ? Stand(roseNow) : Vector3.zero;
            Vector3 Spot(int k) => k switch { 0 => hatT.position, 1 => Stand(new Vector3(0, 2.2f, 2.2f)), 2 => Stand(new Vector3(4.9f, 1, .7f)), _ => RoseAt };
            /// film_hat of the world, to the letter.
            static Vector3 Hat(float t) { float k = Mathf.Clamp01(t / 6); return new Vector3(5.5f - 14.5f * k, 1.75f + .45f * Mathf.Sin(t * 2.3f), .6f - 5 * k + .8f * Mathf.Sin(t * 1.1f)); }
            Vector3 RepairAt(int k) => k switch
            {
                0 => Hat(at - Wrong[0, 0]),
                1 => new Vector3(0, 0, 2.2f),
                2 => new Vector3(4.9f, 0, .7f),
                _ => new Vector3(-3.9f, 0, .8f)
            };

            IEnumerator Build()
            {
                paper ??= Sheet.Read(); yield return null;
                var sky = Sheet.Load("sky.jpg"); var street = Sheet.Load("street.jpg", true); made.Add(sky); made.Add(street); yield return null;
                root = new GameObject("Film set").transform; root.SetParent(room.transform, false); root.localPosition = FilmAt; made.Add(root.gameObject);
                var shader = FestiveShaders.Find("StarlightCabaret/SilentFlat", Shader.Find("Unlit/Transparent Cutout"));
                Material Look(Texture t, float own, Color tint) { var m = new Material(shader) { mainTexture = t, color = tint }; if (m.HasProperty("_Own")) m.SetFloat("_Own", own); made.Add(m); return m; }
                flat = Look(paper.Paint, .66f, Color.white); var far = Look(sky, .8f, Color.white); var floor = Look(street, .34f, Color.white); var black = Look(null, 0, new Color(.03f, .03f, .04f)); var plain = Look(null, .5f, new Color(.62f, .5f, .4f)); var screen = Look(null, 1.5f, new Color(1, .98f, .93f));
                floor.mainTextureScale = new Vector2(12, 7);
                Transform Put(string name, Mesh mesh, Material m, Vector3 at_, float yaw = 0)
                {
                    var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = at_; go.transform.localRotation = Quaternion.Euler(0, yaw, 0); go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return go.transform;
                }
                Transform Flat(string name, float h, Vector3 at_, float yaw = 0) => Put(name, paper.Quad(name, h), flat, at_, yaw);
                Mesh Plane(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { var m = new Mesh { vertices = new[] { a, b, c, d }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 } }; m.RecalculateNormals(); m.RecalculateBounds(); made.Add(m); return m; }
                Put("Street", Plane(new(-18, 0, -11), new(18, 0, -11), new(18, 0, 11), new(-18, 0, 11)), floor, Vector3.zero);
                // The sky is a cloth hung round the back in a bow; over it and at the sides the dark of the studio.
                {
                    const int n = 24; var v = new Vector3[2 * n + 2]; var uv = new Vector2[v.Length]; var t = new int[6 * n];
                    for (int i = 0; i <= n; i++)
                    {
                        float k = i / (float)n, x = Mathf.Lerp(-19, 19, k), z = 10.6f - 2.4f * Mathf.Pow(Mathf.Abs(k * 2 - 1), 3);
                        v[2 * i] = new Vector3(x, -.1f, z); v[2 * i + 1] = new Vector3(x, 13.2f, z); uv[2 * i] = new Vector2(k, 0); uv[2 * i + 1] = new Vector2(k, 1);
                        if (i == n) break; int a = 2 * i, q = 6 * i; t[q] = a; t[q + 1] = a + 1; t[q + 2] = a + 2; t[q + 3] = a + 2; t[q + 4] = a + 1; t[q + 5] = a + 3;
                    }
                    var cloth = new Mesh { vertices = v, uv = uv, triangles = t }; cloth.RecalculateNormals(); cloth.RecalculateBounds(); made.Add(cloth); Put("Sky cloth", cloth, far, Vector3.zero);
                }
                // And round the sides, as far as one sees from where one comes in.
                foreach (int side in new[] { -1, 1 })
                {
                    var a = new Vector3(side * 18.3f, -.1f, 8.3f); var b = new Vector3(side * 17.6f, -.1f, -3.5f); var top = Vector3.up * 13.3f; var m = side < 0 ? Plane(b, a, a + top, b + top) : Plane(a, b, b + top, a + top);
                    m.uv = side < 0 ? new[] { new Vector2(.70f, 0), new Vector2(1, 0), Vector2.one, new Vector2(.70f, 1) } : new[] { Vector2.zero, new Vector2(.30f, 0), new Vector2(.30f, 1), Vector2.up }; Put("Sky cloth, side", m, far, Vector3.zero);
                }
                Put("Studio left", Plane(new(-18.4f, -1, -12), new(-18.4f, -1, 12), new(-18.4f, 16, 12), new(-18.4f, 16, -12)), black, Vector3.zero);
                Put("Studio right", Plane(new(18.4f, -1, 12), new(18.4f, -1, -12), new(18.4f, 16, -12), new(18.4f, 16, 12)), black, Vector3.zero);
                Put("Studio above", Plane(new(-19, 13.2f, 12), new(19, 13.2f, 12), new(19, 13.2f, -12), new(-19, 13.2f, -12)), black, Vector3.zero);
                Put("Studio behind", Plane(new(19, -1, -10.4f), new(-19, -1, -10.4f), new(-19, 16, -10.4f), new(19, 16, -10.4f)), black, Vector3.zero);
                // The way back is what the light comes from.
                Put("White picture", Plane(new(2.5f, 0, -10.3f), new(-2.5f, 0, -10.3f), new(-2.5f, 3.4f, -10.3f), new(2.5f, 3.4f, -10.3f)), screen, Vector3.zero);
                // What one stands on and cannot go through: the world's own boxes, or a slow picture would let its guest fall.
                foreach (var row in JObject.Parse(System.Text.Encoding.UTF8.GetString(Sheet.Bytes("plan")))["solids"])
                {
                    float N(int i) => (float)row[i];
                    var part = new GameObject("Film solid") { layer = room.gameObject.layer }; part.transform.SetParent(root, false); part.transform.localPosition = new Vector3(N(0), N(1), N(2)); part.transform.localRotation = Quaternion.Euler(N(7), N(6), 0);
                    var box = part.AddComponent<BoxCollider>(); box.size = new Vector3(N(3), N(4), N(5)); CabaretGround.Mark(box, room.transform, global::Materials.Type.Wood);
                }
                yield return null;
                float[] at = { -15.6f, -12.2f, -9.2f, -6.2f, -2.9f, .4f, 3.2f, 10.7f, 13.6f, 16.4f }; float[] tall = { 6.2f, 4.9f, 6.9f, 5.3f, 6.4f, 4.9f, 6.1f, 6.6f, 5.2f, 6.2f };
                for (int i = 0; i < at.Length; i++) Flat("house" + i % 6, tall[i], new Vector3(at[i], 0, 6.2f + .35f * (i % 3)), i < 2 ? -14 : i > 7 ? 14 : 0);
                Flat("house4", 7.4f, new Vector3(-16.4f, 0, 1.6f), -66); Flat("house1", 6.2f, new Vector3(16.6f, 0, 2f), 66);
                moonT = Flat("moon", 3.3f, new Vector3(5.9f, 7.3f, 7.4f)); foreach (float x in new[] { 4.9f, 6.9f }) Put("String", Plane(new(-.012f, 0, 0), new(.012f, 0, 0), new(.012f, 4, 0), new(-.012f, 4, 0)), black, new Vector3(x, 9.9f, 7.45f));
                Flat("bench", 1.3f, new Vector3(-3.1f, 0, 3.7f)); Flat("points", .62f, new Vector3(4.9f, 0, .95f));
                leverT = Flat("lever", 1.75f, new Vector3(4.9f, .2f, .88f));
                lampOn = Flat("lampon", 4.9f, new Vector3(0, 0, 2.5f)); lampOff = Flat("lampoff", 4.9f, new Vector3(0, 0, 2.5f));
                foreach (float x in new[] { -10.5f, 13.6f }) Flat("lampon", 4.7f, new Vector3(x, 0, 5.2f));
                // The rails: straight at whoever looks, and a branch that turns away.
                Mesh Rail(Func<float, Vector3> p, float side)
                {
                    const int n = 30; var v = new Vector3[2 * n + 2]; var t = new int[6 * n];
                    for (int i = 0; i <= n; i++) { var a = p(i / (float)n); var ahead = (p((i + .5f) / n) - a).normalized; var right = new Vector3(ahead.z, 0, -ahead.x); v[2 * i] = a + right * (side - .05f) + Vector3.up * .03f; v[2 * i + 1] = a + right * (side + .05f) + Vector3.up * .03f; if (i == n) break; int b = 2 * i, q = 6 * i; t[q] = b; t[q + 1] = b + 2; t[q + 2] = b + 1; t[q + 3] = b + 1; t[q + 4] = b + 2; t[q + 5] = b + 3; }
                    var m = new Mesh { vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); made.Add(m); return m;
                }
                foreach (float side in new[] { -.55f, .55f }) { Put("Rail", Rail(k => Track(k, false), side), plain, Vector3.zero); Put("Rail", Rail(k => Track(k, true), side), plain, new Vector3(0, .002f, 0)); }
                yield return null;
                string[] who = { "gent", "lady", "girl" }; float[] high = { 2.75f, 2.6f, 2.3f };
                for (int i = 0; i < 3; i++) for (int k = 0; k < 4; k++) steps[i, k] = paper.Quad(who[i] + k, high[i]);
                Transform Walker(int i) { var t = Put(who[i], steps[i, 1], flat, Vector3.zero); walker[i] = t.GetComponent<MeshFilter>(); return t; }
                gent = Walker(0); lady = Walker(1); girl = Walker(2);
                hatT = Flat("hat", .67f, Vector3.zero); roseT = Flat("rose", .85f, Vector3.zero); trainT = Flat("train", 4.4f, new Vector3(0, 0, 30));
                cardT = Flat("card", 3.1f, new Vector3(-3.7f, 13.4f, 4.4f));
                TextMeshPro Text(string name, Vector2 size, float most)
                {
                    var go = new GameObject(name); go.transform.SetParent(cardT, false); go.transform.localPosition = new Vector3(0, 1.55f, -.03f); var t = go.AddComponent<TextMeshPro>(); if (room.font) t.font = room.font;
                    t.rectTransform.sizeDelta = size; t.enableAutoSizing = true; t.fontSizeMin = .5f; t.fontSizeMax = most; t.alignment = TextAlignmentOptions.Center; t.color = new Color(.96f, .92f, .82f); t.textWrappingMode = TextWrappingModes.Normal; return t;
                }
                words = Text("Words", new Vector2(5.7f, 2.3f), 7);
                Light Lamp(Vector3 p, float power, float range, Color c) { var l = new GameObject("Film lamp").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = p; l.type = LightType.Point; l.color = c; l.intensity = power; l.range = range; l.shadows = LightShadows.None; return l; }
                Lamp(new Vector3(-8, 5, -5), 1.5f, 18, new Color(1, .95f, .86f)); Lamp(new Vector3(8, 5, -5), 1.5f, 18, new Color(1, .95f, .86f)); lampLight = Lamp(new Vector3(0, 3.1f, 1.7f), 1.6f, 8, new Color(1, .84f, .56f));
                yield return null;
                BuildReel(black, screen);
                BuildSquare();
                BuildMusic();
            }
            void ClearTown()
            {
                repairBoard = mark = trackLights = null;
                dial = null; dialFace = null; dialIndices = null;
                unlitFrame = litFrame = null;
                Array.Clear(splices, 0, splices.Length);
                Array.Clear(frames, 0, frames.Length);
                ClearLife(); gent = lady = girl = hatT = roseT = lampOn = lampOff = leverT = trainT = cardT = moonT = null; words = names = null; flat = null; lampLight = null; said = ""; if (paper != null && !lying) { paper.Dispose(); paper = null; } }

            static Vector3 Track(float k, bool away) { float z = Mathf.Lerp(8.4f, -10, k), bend = Mathf.Clamp01((k - .42f) / .58f); return new Vector3(6.9f + (away ? 8.4f * bend * bend : -3.4f * bend * bend), 0, z); }
            static float Ease(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

            void Walk(Transform t, int i, Vector3 to, bool toLeft, bool moves)
            {
                t.localPosition = to; t.localScale = new Vector3(toLeft ? -1 : 1, 1, 1);
                int k = moves ? gait[(int)(at0 * 7) & 3] : (at0 + i * 1.37f) % (3.4f + i * .6f) < .15f ? 3 : 1; if (walker[i].sharedMesh != steps[i, k]) walker[i].sharedMesh = steps[i, k];
                // Standing they breathe, and shift from one foot to the other.
                t.localRotation = Quaternion.Euler(0, 0, moves ? 1.6f * Mathf.Sin(at0 * 11) : .9f * Mathf.Sin(at0 * 1.1f + i * 2)); if (!moves) t.localScale = new Vector3(t.localScale.x, 1 + .009f * Mathf.Sin(at0 * 2.1f + i), 1);
                if (moves) t.localPosition += Vector3.up * (.035f * Mathf.Abs(Mathf.Sin(at0 * 11)));
            }
            float at0; static readonly int[] gait = { 0, 1, 2, 1 };
            // A strip of film hanging over the barrel organ. Read from the shared round,
            // so a guest arriving between two scenes sees every repair still in force.
            Transform repairBoard, mark, trackLights;
            Transform dial;
            Mesh dialFace;
            int[] dialIndices;
            const int Divisions = 24;
            int remaining;
            readonly Transform[] splices = new Transform[4];
            readonly MeshRenderer[] frames = new MeshRenderer[4];
            Material unlitFrame, litFrame;
            void BuildReel(Material black, Material ivory)
            {
                repairBoard = new GameObject("Four frames").transform;
                repairBoard.SetParent(root, false);
                repairBoard.localPosition = new Vector3(3.05f, 4.08f, 4.35f);
                var vertices = new List<Vector3>();
                var faces = new List<int>();
                void Tile(Vector3 centre, Vector3 right, Vector3 up)
                {
                    int n = vertices.Count;
                    vertices.Add(centre - right - up); vertices.Add(centre + right - up);
                    vertices.Add(centre + right + up); vertices.Add(centre - right + up);
                    faces.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                }
                void Box(float x, float y, float w, float h) =>
                    Tile(new Vector3(x, y, 0), Vector3.right * (w / 2), Vector3.up * (h / 2));
                Mesh Cut(string title)
                {
                    var mesh = new Mesh { name = title };
                    mesh.SetVertices(vertices); mesh.SetTriangles(faces, 0); mesh.RecalculateNormals();
                    vertices.Clear(); faces.Clear(); made.Add(mesh);
                    return mesh;
                }
                Box(0, 0, 3.4f, 1.06f);
                foreach (int side in new[] { -1, 1 }) Box(side * 1.36f, 3.25f, .022f, 5.5f);
                Hang("Film backing", Cut("Backing and wires"), black, repairBoard, Vector3.zero, Quaternion.identity);
                for (int i = 0; i < 16; i++)
                {
                    Box((i - 7.5f) * .208f, .435f, .108f, .07f);
                    Box((i - 7.5f) * .208f, -.435f, .108f, .07f);
                }
                Hang("Perforations", Cut("Perforations"), ivory, repairBoard, Vector3.back * .012f, Quaternion.identity);
                Box(0, 0, .748f, .69f);
                var frame = Cut("Frame");
                unlitFrame = new Material(ivory) { color = new Color(.28f, .23f, .19f) };
                made.Add(unlitFrame); litFrame = ivory;
                Tile(new Vector3(-.057f, -.016f, 0), new Vector3(.049f, -.049f, 0), new Vector3(.018f, .018f, 0));
                Tile(new Vector3(.051f, .008f, 0), new Vector3(.082f, .099f, 0), new Vector3(-.019f, .016f, 0));
                var tick = Cut("Splice check");
                string[] subjects = { "hat", "lampon", "lever", "rose" };
                for (int i = 0; i < subjects.Length; i++)
                {
                    var centre = new Vector3((i - 1.5f) * .82f, 0, -.018f);
                    frames[i] = Hang("Window", frame, unlitFrame, repairBoard, centre, Quaternion.identity);
                    float h = Mathf.Min(.58f, .6f / paper.Aspect(subjects[i]));
                    Hang("Picture", paper.Quad(subjects[i], h), flat, repairBoard, centre + new Vector3(0, -.5f * h, -.012f), Quaternion.identity);
                    splices[i] = Hang("Mended", tick, black, repairBoard, centre + new Vector3(.22f, -.2f, -.033f), Quaternion.identity).transform;
                }
                // Marks on the cobbles follow the flying hat, then the lamp, points and dropped rose.
                for (int i = 0; i < 20; i++)
                {
                    float a = Mathf.PI * i / 10;
                    var r = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    Tile(r, new Vector3(r.z, 0, -r.x) * .083f, r * (i % 5 == 0 ? .105f : .032f));
                }
                mark = Hang("Chalk marks", Cut("Chalk marks"), ivory, root, Vector3.zero, Quaternion.identity).transform;
                mark.gameObject.SetActive(false);

                // Perforated edges and three moving chevrons, all one ink on the cobbles.
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int j = -1; j <= 1; j++)
                        Tile(new Vector3(side * .095f, 0, j * .31f), new Vector3(side * .094f, 0, -.09f), new Vector3(.021f, 0, side * .022f));
                    for (int j = -3; j <= 3; j++)
                        Tile(new Vector3(.26f * side, 0, j * .139f), Vector3.right * .024f, Vector3.forward * .039f);
                }
                trackLights = Hang("Film leader", Cut("Perforated arrows"), ivory, root, default, Quaternion.identity).transform;
                trackLights.gameObject.SetActive(false);

                // The sector above the arrested prop counts down in perforations.
                // Two draws, the same two inks as the repair strip.
                vertices.Add(Vector3.zero);
                for (int i = 0; i <= Divisions; i++)
                {
                    float a = 2 * Mathf.PI * i / Divisions;
                    var r = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                    vertices.Add(.37f * r);
                    if (i > 0) { faces.Add(0); faces.Add(i); faces.Add(i + 1); }
                }
                dial = Hang("Stopped projector", Cut("Clock backing"), black, root, Vector3.zero, Quaternion.identity).transform;
                Box(-.067f, 0, .073f, .26f);
                Box(.067f, 0, .073f, .26f);
                for (int i = 0; i < Divisions; i++)
                {
                    float a = -2 * Mathf.PI * (i + .5f) / Divisions;
                    var r = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                    Tile(.285f * r, .022f * new Vector3(r.y, -r.x, 0), r * (i % 6 == 0 ? .046f : .029f));
                }
                dialFace = Cut("Four seconds");
                dialIndices = dialFace.triangles;
                remaining = Divisions;
                Hang("Stop and countdown", dialFace, ivory, dial, .012f * Vector3.back, Quaternion.identity);
                dial.gameObject.SetActive(false);
            }

            void ShowRepairs()
            {
                int fault = Fault();
                bool visible = !ending && !coloured;
                float release = (Time.unscaledTime - fixedAt) / .62f;
                bool mended = visible && fault < 0 && release < 1 && holdSpan > 0;
                if (repairBoard.gameObject.activeSelf != visible) repairBoard.gameObject.SetActive(visible);
                if (mark.gameObject.activeSelf != (fault >= 0 || mended)) mark.gameObject.SetActive(fault >= 0 || mended);
                bool counting = visible && fault >= 0 && holdLeft > 0;
                if (dial.gameObject.activeSelf != counting) dial.gameObject.SetActive(counting);
                if (!counting && trackLights.gameObject.activeSelf) trackLights.gameObject.SetActive(false);
                if (!visible) return;
                for (int i = 0; i < frames.Length; i++)
                {
                    bool fixedUp = Right(i);
                    if (splices[i].gameObject.activeSelf != fixedUp) splices[i].gameObject.SetActive(fixedUp);
                    var material = fixedUp || i == fault ? litFrame : unlitFrame;
                    if (frames[i].sharedMaterial != material) frames[i].sharedMaterial = material;
                    frames[i].transform.localScale = Vector3.one * (i == fault ? 1.035f + .045f * Mathf.Sin(at * 5) : 1);
                }
                if (mended)
                {
                    // The hat and rose have already changed hands. Close the chalk ring exactly
                    // where the guest caught them, leaving the board's check mark in place.
                    float r = 1 + .30f * Mathf.Sin(release * Mathf.PI) - Mathf.SmoothStep(0, 1, (release - .35f) / .65f);
                    mark.localScale = Vector3.one * r;
                    mark.localRotation = Quaternion.Euler(0, release * 110, 0);
                }
                if (fault < 0) return;
                float age = at - Wrong[fault, 0];
                Vector3 p = RepairAt(fault);
                p.y = .045f;
                mark.localPosition = p;
                float radius = fault == 0 ? .62f : fault == 3 ? .78f : 1.02f;
                mark.localScale = Vector3.one * (radius * Mathf.SmoothStep(0, 1, age * 4));
                mark.localRotation = Quaternion.Euler(0, age * 12, 0);
                if (!counting) return;
                var guest = PlayerController.instance.rb.position - Stand(default);
                guest.y = p.y + .012f;
                var along = p - guest;
                along.y = 0;
                float far = along.magnitude;
                bool guide = far > 2.9f;
                if (trackLights.gameObject.activeSelf != guide) trackLights.gameObject.SetActive(guide);
                if (guide)
                {
                    float f = Mathf.Repeat(heldFor * 1.35f, 1);
                    trackLights.localPosition = guest + along / far * Mathf.Lerp(1.26f, Mathf.Min(4.5f, far - 1.47f), f);
                    trackLights.localRotation = Quaternion.LookRotation(along);
                    trackLights.localScale = Vector3.one * Mathf.Sqrt(Mathf.Max(0, Mathf.Sin(f * Mathf.PI)));
                }
                p.y = fault switch { 0 => Hat(age).y + .92f, 1 => 3.91f, 2 => 2.06f, _ => 1.51f };
                dial.localPosition = p;
                var eye = Camera.main;
                if (eye)
                {
                    dial.rotation = eye.transform.rotation;
                    float range = (dial.position - eye.transform.position).magnitude;
                    // Keep the countdown legible from the wings and out of the way up close.
                    dial.localScale = Vector3.one * Mathf.Clamp(range * .19f, .05f, 1.46f);
                }
                int bars = Mathf.CeilToInt(Divisions * Mathf.Clamp01(holdLeft / holdSpan));
                if (bars != remaining)
                {
                    remaining = bars;
                    dialFace.SetTriangles(dialIndices, 0, 12 + bars * 6, 0, false);
                }
            }

            void Play()
            {
                if (!gent) return;
                float s = at;
                bool hatOk = Right(0), lampOk = Right(1), wayOk = Right(2), roseOk = Right(3), all = ending || coloured;
                at0 = SetTime % 1000;
                ShowRepairs();
                if (holdLeft <= 0 || !stopped)
                {
                    Living();
                    moonT.localRotation = Quaternion.Euler(0, 0, 3.5f * Mathf.Sin(SetTime * .7f));
                }
                bool shines = all || lampOk || s < 15 || s > 34.8f; lampOn.gameObject.SetActive(shines); lampOff.gameObject.SetActive(!shines); lampLight.enabled = shines;
                leverT.localRotation = Quaternion.Euler(0, 0, Mathf.MoveTowardsAngle(leverT.localEulerAngles.z, all || wayOk ? 24 : -24, Time.deltaTime * 160));
                if (all) { Together(); return; }
                // He
                bool chase = !hatOk && s >= 8 && s < 14; float gx = s < 8 ? Mathf.Lerp(14, 6, s / 8) : chase ? Mathf.Lerp(6, -1, (s - 8) / 6) : s < 16 ? Mathf.Lerp(hatOk ? 6 : -1, 1.3f, Ease(hatOk ? 8 : 14, 16, s)) : s < 35 ? 1.3f : Mathf.Lerp(1.3f, 14, (s - 35) / 5);
                Walk(gent, 0, new Vector3(gx, 0, 1.3f), s < 8 || chase || hatOk && s < 16, s < 16 || s > 35);
                var crown = gent.localPosition + new Vector3(0, 2.42f, -.02f); bool worn = hatOk || s < 8;
                hatT.gameObject.SetActive(worn || s < 14.6f);
                hatT.localPosition = worn ? crown + Vector3.up * (s >= 8 && s < 11 ? .07f * Mathf.Abs(Mathf.Sin(s * 9)) : 0) : Hat(s - 8) - Vector3.up * .25f; hatT.localRotation = worn ? Quaternion.identity : Quaternion.Euler(0, 0, (s - 8) * 95);
                hatT.localScale = Vector3.one * (worn ? 1 : 1.35f);
                // She: with the lamp lit she finds him, and waits; in the dark she goes by behind him.
                bool out_ = s >= 14; lady.gameObject.SetActive(out_);
                if (out_) { float lx = s < 20 ? Mathf.Lerp(-14, -1.4f, (s - 14) / 6) : lampOk ? s < 35 ? -1.4f : Mathf.Lerp(-1.4f, -14, (s - 35) / 5) : Mathf.Lerp(-1.4f, 14, (s - 20) / 9); Walk(lady, 1, new Vector3(lx, 0, lampOk ? 1.4f : 3.1f), lampOk && s > 35, s < 20 || !lampOk && s < 29 || lampOk && s > 35); }
                // The train
                bool runs = s >= 21.5f && s < 30; trainT.gameObject.SetActive(runs);
                if (runs) { float k = Mathf.Pow(Mathf.InverseLerp(21.5f, 29.5f, s), 1.5f) * 1.08f; trainT.localPosition = Track(k, wayOk) + new Vector3(0, .05f + .05f * Mathf.Abs(Mathf.Sin(at0 * 13)), 0); trainT.localScale = Vector3.one * (wayOk ? Mathf.Lerp(.8f, .95f, k) : Mathf.Lerp(.8f, 1.45f, k)); trainT.localRotation = Quaternion.Euler(0, wayOk ? Mathf.Lerp(0, -38, k) : 0, 2.2f * Mathf.Sin(at0 * 9)); }
                // The flower girl
                bool girlHere = s >= 24.5f && s < 37 || s < 5; girl.gameObject.SetActive(girlHere);
                float fx = s < 5 ? Mathf.Lerp(-4, -14, s / 5) : s < 30 ? Mathf.Lerp(-14, -3.7f, Mathf.InverseLerp(24.5f, 30, s)) : roseOk ? s < 33 ? Mathf.Lerp(-3.7f, -2.5f, (s - 30) / 3) : -2.5f : Mathf.Lerp(-3.7f, -14, (s - 30) / 6);
                if (girlHere) Walk(girl, 2, new Vector3(fx, 0, .9f), s < 5 || !roseOk && s > 30, s < 33 || !roseOk);
                bool dropped = !roseOk && s >= 29.4f;
                roseNow = dropped ? new Vector3(-3.9f, Mathf.Lerp(1.45f, .2f, Mathf.InverseLerp(29.4f, 30, s)), .7f) : girlHere ? girl.localPosition + new Vector3(girl.localScale.x * .69f, 1.55f, -.04f) : new Vector3(-13, 1.1f, .8f);
                roseT.gameObject.SetActive(girlHere || dropped && s < 38); roseT.localPosition = roseNow - Vector3.up * .62f; roseT.localRotation = Quaternion.Euler(0, 0, dropped ? 72 * Mathf.InverseLerp(29.4f, 30, s) : 0); if (dropped) roseT.localPosition = roseNow - new Vector3(-.58f, .06f, 0);
                if (holdLeft > 0)
                {
                    Card(Fault() switch
                    {
                        0 when RepairAt(0).y > 1.94f => L.T("СТОП-КАДР\nПодпрыгните за шляпой!"),
                        0 => L.T("СТОП-КАДР\nПоймайте шляпу!"),
                        1 => L.T("СТОП-КАДР\nПостойте у фонаря!"),
                        2 => L.T("СТОП-КАДР\nПостойте у стрелки!"),
                        _ => L.T("СТОП-КАДР\nПодберите розу!")
                    });
                    return;
                }
                Card(s < 4.2f ? L.T("ВСТРЕЧА\nдрама в одной части") : !hatOk && s >= 8.6f && s < 12 ? L.T("«Моя шляпа!»") : !lampOk && s >= 16 && s < 19.5f ? L.T("Погас фонарь…") : !lampOk && s >= 20.6f && s < 22.6f ? L.T("Они прошли мимо друг друга.")
                    : !wayOk && s >= 23.4f && s < 26.6f ? L.T("Не на тот путь!") : !roseOk && s >= 30.6f && s < 33.8f ? L.T("Последняя роза…") : s >= 36.2f ? L.T("И так каждый вечер.") : "");
            }

            /// They have met. She has the rose, the street its colours, and everybody who is here a name on the card.
            void Together()
            {
                float e = ending ? end : 60, come = Mathf.Clamp01(e / 2.2f), turn = e < 5 ? 0 : (e - 5) * .9f;
                var mid = new Vector3(0, 0, .7f); float r = Mathf.Lerp(1.6f, .66f, come);
                var a = mid + new Vector3(r * Mathf.Cos(turn), 0, .45f * Mathf.Sin(turn)); var b = mid - new Vector3(r * Mathf.Cos(turn), 0, .45f * Mathf.Sin(turn));
                gent.gameObject.SetActive(true); lady.gameObject.SetActive(true); girl.gameObject.SetActive(true); trainT.gameObject.SetActive(false); hatT.gameObject.SetActive(true); roseT.gameObject.SetActive(true);
                Walk(gent, 0, a, a.x > b.x, e < 2.2f || e > 5); Walk(lady, 1, b, b.x > a.x, e < 2.2f || e > 5); Walk(girl, 2, new Vector3(-4.4f, 0, 1.6f), false, false);
                hatT.localPosition = gent.localPosition + new Vector3(0, 2.42f, -.02f); hatT.localRotation = Quaternion.identity; hatT.localScale = Vector3.one;
                roseNow = Vector3.Lerp(mid + new Vector3(0, 1.8f, -.3f), lady.localPosition + new Vector3(.24f * lady.localScale.x, 1.8f, -.06f), Ease(3, 5, e)); roseT.localPosition = roseNow - Vector3.up * .62f; roseT.localRotation = Quaternion.Euler(0, 0, 8 * Mathf.Sin(Time.time * 1.3f));
                if (!ending) { Card(L.T("КОНЕЦ")); return; }
                if (e < 3.2f) { Card(""); return; }
                if (e < 10.5f) { Card(L.T("Они встретились.")); return; }
                Card(e > Finale - 4.5f ? L.T("КОНЕЦ") : Cast(e - 10.5f));
            }
            static JObject VisibleGuest(int actor)
            {
                var row = NativeCabaretClient.PlayerRow(actor);
                if (row == null || (bool?)row["removed"] == true || (bool?)row["role"]?["hidden"] == true ||
                    (bool?)row["role"]?["flying"] == true || PartyGame.Concealed(actor)) return null;
                return row;
            }

            readonly List<string> castNames = new();
            // Visibility can change while this card is up, even before the next cast update.
            string Cast(float t)
            {
                castNames.Clear();
                if (NativeCabaretClient.Client?.CurrentRoom?.CustomProperties[Key + ".cast"] is int[] who)
                    foreach (int actor in who)
                    {
                        var name = (string)VisibleGuest(actor)?["name"];
                        if (!string.IsNullOrEmpty(name)) castNames.Add(name);
                    }
                int count = castNames.Count;
                if (count == 0) return L.T("КОНЕЦ");
                int each = count <= 24 ? 6 : 12, pages = (count + each - 1) / each, page = Mathf.Min((int)(t / (19f / pages)), pages - 1);
                var text = new System.Text.StringBuilder("<size=62%>").Append(L.T("В РОЛЯХ")).Append("</size>");
                for (int i = page * each; i < Mathf.Min(count, (page + 1) * each); i++)
                {
                    text.Append(each == 12 && (i - page * each) % 2 == 1 ? "  ·  " : "\n").Append("<noparse>").Append(castNames[i].Replace("<", "‹")).Append("</noparse>");
                }
                return text.ToString();
            }
            void Card(string text)
            {
                bool show = text.Length > 0; var p = cardT.localPosition; p.y = Mathf.MoveTowards(p.y, show ? 4.0f : 13.4f, Time.unscaledDeltaTime * (show ? 11 : 9)); cardT.localPosition = p;
                cardT.localRotation = Quaternion.Euler(0, 0, 1.1f * Mathf.Sin(SetTime * 1.7f)); if (show && said != text) { said = text; words.text = text; }
                if (cardT.gameObject.activeSelf != p.y < 13.3f) cardT.gameObject.SetActive(p.y < 13.3f);
            }
        }
    }
}
