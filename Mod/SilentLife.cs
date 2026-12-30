using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // What fills the square: set pieces near and far, painted on boards with their struts showing, and small things that live
        // among them. All of it by this client alone; only what one bumps into is the world's (Server/data/silent_film.json).
        sealed partial class Film
        {
            Material backs, wood;
            Transform signT, crankT, catT, passT; MeshFilter catFrame, passFrame; Mesh[] catMesh, passMesh, birdMesh;
            readonly List<Transform> puffs = new(); static readonly Vector3[] chimneys = { new(-8.55f, 6.6f, 6.5f), new(-2.3f, 6.1f, 6.7f), new(11.3f, 6.35f, 6.4f) };
            Mesh snowMesh; Vector3[] snowPoints; const int Bits = 34;
            sealed class Bird { internal Transform T; internal MeshFilter F; internal Vector3 Home, From, To; internal float Left, Span, Shy, Seed; internal bool Turned; }
            readonly List<Bird> birds = new(); float shyAt; readonly List<Vector3> feet = new();

            MeshRenderer Hang(string name, Mesh mesh, Material m, Transform parent, Vector3 at_, Quaternion turn)
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at_; go.transform.localRotation = turn; go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
            }
            /// A painted board: it has an edge, and from behind one sees plain wood and what holds it up.
            Transform Board(string name, float high, Vector3 at_, float yaw = 0)
            {
                var mesh = paper.Quad(name, high); var t = Hang("Film board " + name, mesh, flat, root, at_, Quaternion.Euler(0, yaw, 0)).transform;
                for (int i = 1; i < 4; i++) Hang("Edge", mesh, backs, t, new Vector3(0, 0, .018f * i), Quaternion.identity);
                float half = high * paper.Aspect(name) * .30f;
                foreach (float x in half > .5f ? new[] { -half, half } : new[] { 0f }) { Hang("Strut", strut ??= Stick(), wood, t, new Vector3(x, 0, .06f), Quaternion.identity).transform.localScale = new Vector3(1, high * .62f, high * .30f); }
                return t;
            }
            Mesh strut;
            /// From the foot of a board out over the floor and up to its back, one metre each way.
            Mesh Stick()
            {
                const float w = .045f; var v = new List<Vector3>(); var f = new List<int>();
                void Beam(Vector3 a, Vector3 b, Vector3 deep) { int k = v.Count; foreach (var p in new[] { a, b }) { v.Add(p + new Vector3(-w, 0, 0)); v.Add(p + new Vector3(w, 0, 0)); v.Add(p + new Vector3(w, 0, 0) + deep); v.Add(p + new Vector3(-w, 0, 0) + deep); } for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; f.AddRange(new[] { k + i, k + j, k + 4 + i, k + j, k + 4 + j, k + 4 + i }); } }
                Beam(new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, .05f, .05f)); Beam(new Vector3(0, .012f, 0), new Vector3(0, .012f, 1), new Vector3(0, .05f, 0));
                var m = new Mesh { name = "Film strut", vertices = v.ToArray(), triangles = f.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); made.Add(m); return m;
            }
            void Lay(string name, float wide, float x, float z, float yaw, int over)
            {
                float high = wide / paper.Aspect(name); var t = Hang("Film floor " + name, paper.Quad(name, high), flat, root, new Vector3(x, .008f + .004f * over, z), Quaternion.Euler(90, yaw, 0)).transform; t.localPosition -= t.localRotation * new Vector3(0, high * .5f, 0);
            }

            void BuildSquare()
            {
                backs = new Material(flat) { name = "Film boards, edge", color = new Color(.42f, .31f, .22f) }; wood = new Material(flat) { name = "Film struts", mainTexture = null, color = new Color(.46f, .34f, .24f) }; made.Add(backs); made.Add(wood); if (wood.HasProperty("_Own")) wood.SetFloat("_Own", .4f);
                // Near: what one goes round.
                Board("column", 4.1f, new Vector3(-6.3f, 0, 2.1f), 7); Board("cart", 2.7f, new Vector3(-11.2f, 0, -.6f), -34); Board("carriage", 3.4f, new Vector3(12.9f, 0, -2.8f), 40);
                // Between: beside the lovers, never before what goes wrong.
                Board("kiosk", 3.7f, new Vector3(9.5f, 0, 3.2f), 12); Board("organ", 1.8f, new Vector3(2.9f, 0, 2.9f), -6); Board("crates", 1.35f, new Vector3(1.4f, 0, 4.7f), 5); Board("crates", 1.15f, new Vector3(-13.4f, 0, 3.7f), -30); Board("column", 3.6f, new Vector3(-14.6f, 0, -5.6f), -58);
                // Far: another street, and a tower over it.
                Hang("Second street", paper.Quad("row", 6.4f), flat, root, new Vector3(-10.5f, .7f, 8.7f), Quaternion.Euler(0, -3, 0)); Hang("Second street", paper.Quad("row", 6.1f), flat, root, new Vector3(11.4f, .6f, 8.6f), Quaternion.Euler(0, 4, 0)); Hang("Tower", paper.Quad("church", 11.2f), flat, root, new Vector3(-4.5f, 0, 8.9f), Quaternion.identity);
                Lay("puddle", 1.7f, 1.9f, -1.0f, 12, 1); Lay("drain", .8f, -2.5f, -1.7f, 0, 0); Lay("paper", .62f, -.7f, -.5f, 27, 1); Lay("paper", .55f, 7.2f, 1.9f, -48, 0); Lay("drain", .8f, 9.8f, -.6f, 0, 0); Lay("puddle", 1.3f, -8.4f, -1.9f, -20, 1);
                // A sign over a shop, on its hooks.
                signT = new GameObject("Film sign").transform; signT.SetParent(root, false); signT.localPosition = new Vector3(-7.75f, 3.75f, 5.95f); Hang("Sign", paper.Quad("sign", .95f), flat, signT, new Vector3(0, -.95f, 0), Quaternion.identity);
                crankT = new GameObject("Film crank").transform; crankT.SetParent(root, false); crankT.localPosition = new Vector3(3.52f, .90f, 2.77f); Hang("Crank", paper.Quad("crank", .5f), flat, crankT, new Vector3(0, -.25f, 0), Quaternion.identity);
                catMesh = new[] { paper.Quad("cat0", .56f), paper.Quad("cat1", .56f) }; catT = Hang("Film cat", catMesh[0], flat, root, new Vector3(9.05f, 2.86f, 3.12f), Quaternion.Euler(0, 12, 0)).transform; catFrame = catT.GetComponent<MeshFilter>();
                passMesh = new[] { paper.Quad("passer0", 2.35f), paper.Quad("passer1", 2.35f) }; passT = Hang("Film passer-by", passMesh[0], flat, root, new Vector3(-40, 0, 5.2f), Quaternion.identity).transform; passFrame = passT.GetComponent<MeshFilter>();
                for (int i = 0; i < 9; i++) puffs.Add(Hang("Film smoke", paper.Quad("puff", .8f), flat, root, chimneys[i / 3], Quaternion.identity).transform);
                birdMesh = new[] { paper.Quad("pigeon0", .36f), paper.Quad("pigeon1", .36f), paper.Quad("pigeon2", .42f) };
                Vector3[] homes = { new(-1.7f, 0, .1f), new(-1.1f, 0, -.35f), new(-2.4f, 0, .45f), new(2.3f, 0, .2f), new(2.9f, 0, -.3f), new(-4.1f, 0, 2.6f), new(6.9f, 0, 3.6f), new(-7.6f, 0, .3f) };
                for (int i = 0; i < homes.Length; i++) { var t = Hang("Film pigeon", birdMesh[0], flat, root, homes[i], Quaternion.identity).transform; birds.Add(new Bird { T = t, F = t.GetComponent<MeshFilter>(), Home = homes[i], From = homes[i], To = homes[i], Span = 1, Seed = i * 1.71f, Turned = i % 2 == 0 }); }
                // Paper snow, thrown from the ladder over the set.
                snowPoints = new Vector3[Bits * 4]; var tri = new int[Bits * 6]; var n = new Vector3[Bits * 4]; var uv = new Vector2[Bits * 4];
                for (int i = 0; i < Bits; i++) { int k = 4 * i, q = 6 * i; for (int j = 0; j < 4; j++) n[k + j] = Vector3.back; tri[q] = k; tri[q + 1] = k + 2; tri[q + 2] = k + 1; tri[q + 3] = k; tri[q + 4] = k + 3; tri[q + 5] = k + 2; }
                snowMesh = new Mesh { name = "Paper snow", vertices = snowPoints, normals = n, uv = uv, triangles = tri, bounds = new Bounds(new Vector3(0, 5, 1), new Vector3(34, 12, 14)) }; snowMesh.MarkDynamic(); made.Add(snowMesh);
                var white = new Material(flat) { name = "Paper snow", mainTexture = null, color = new Color(.96f, .95f, .92f) }; made.Add(white); Hang("Paper snow", snowMesh, white, root, Vector3.zero, Quaternion.identity);
            }
            static float Chance(int i, int k) { float x = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.5453f; return x - Mathf.Floor(x); }

            void Living()
            {
                float t = Time.unscaledTime % 3600, dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                signT.localRotation = Quaternion.Euler(0, 0, 7 * Mathf.Sin(t * 1.3f) * (.6f + .4f * Mathf.Sin(t * .31f)));
                if (piano && piano.volume > .02f) crankT.localRotation *= Quaternion.Euler(0, 0, -150 * dt);
                var c = catMesh[t % 5.3f < .5f || t % 8.7f > 8.2f ? 1 : 0]; if (catFrame.sharedMesh != c) catFrame.sharedMesh = c;
                // Somebody goes by under the shops, one way and another time the other, and not every time.
                bool goes = round % 3 != 0 && at > 3 && at < 34; bool left = round % 3 == 2;
                if (goes) { float x = Mathf.Lerp(-17.5f, 17.5f, (at - 3) / 31); passT.localPosition = new Vector3(left ? -x : x, .02f * Mathf.Abs(Mathf.Sin(t * 8)), 5.35f); passT.localScale = new Vector3(left ? -1 : 1, 1, 1); var m = passMesh[(int)(t * 3.4f) & 1]; if (passFrame.sharedMesh != m) passFrame.sharedMesh = m; }
                if (passT.gameObject.activeSelf != goes) passT.gameObject.SetActive(goes);
                for (int i = 0; i < puffs.Count; i++) { float u = (t * .11f + i % 3 / 3f + i / 3 * .21f) % 1; puffs[i].localPosition = chimneys[i / 3] + new Vector3(.9f * u * u + .12f * Mathf.Sin(u * 9 + i), 2.3f * u, .02f * (i % 3)); puffs[i].localScale = Vector3.one * (Mathf.SmoothStep(0, 1, u * 4) * (.55f + .8f * u) * Mathf.SmoothStep(0, 1, (1 - u) * 3.5f)); }
                for (int i = 0; i < Bits; i++)
                {
                    float speed = .55f + .35f * Chance(i, 1), y = 9 - (t * speed + 9 * Chance(i, 2)) % 9, x = 31 * Chance(i, 3) - 15.5f + .5f * Mathf.Sin(t * .8f + i), z = 11 * Chance(i, 4) - 5, a = t * (1.5f + Chance(i, 5)) + i, s = .030f + .022f * Chance(i, 6);
                    var right = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * s; var up = new Vector3(0, s * (.35f + .65f * Mathf.Abs(Mathf.Sin(a * 1.3f))), 0); var p = new Vector3(x, y, z); int k = 4 * i;
                    snowPoints[k] = p - right - up; snowPoints[k + 1] = p + right - up; snowPoints[k + 2] = p + right + up; snowPoints[k + 3] = p - right + up;
                }
                snowMesh.vertices = snowPoints;
                Fly(t, dt);
            }
            /// Pigeons: they peck, hop off when a foot comes near, and are back when it has gone.
            void Fly(float t, float dt)
            {
                bool look = t > shyAt || shyAt - t > 5;
                if (look)
                {
                    shyAt = t + .15f; feet.Clear();
                    var pc = PlayerController.instance;
                    if (pc && pc.rb && VisibleGuest(CabaretNetwork.Actor) != null) feet.Add(root.InverseTransformPoint(pc.rb.position));
                    var guests = NativeCabaretClient.Guests;
                    if (guests != null) foreach (var pair in guests)
                    {
                        var guest = pair.Value;
                        if (!guest || !guest.isActiveAndEnabled || !InFilm(guest.transform.position) || VisibleGuest(pair.Key) == null) continue;
                        feet.Add(root.InverseTransformPoint(guest.transform.position));
                    }
                }
                foreach (var b in birds)
                {
                    if (b.Left > 0)
                    {
                        b.Left -= dt; float u = 1 - Mathf.Clamp01(b.Left / b.Span); b.T.localPosition = Vector3.Lerp(b.From, b.To, u) + Vector3.up * (4 * u * (1 - u) * (.35f + .12f * b.Span * 3)); b.F.sharedMesh = birdMesh[2]; b.T.localScale = new Vector3(b.Turned ? -1 : 1, .8f + .35f * Mathf.Abs(Mathf.Sin(t * 17 + b.Seed)), 1); continue;
                    }
                    b.Shy -= dt; if (look)
                    {
                        var off = Vector3.zero; foreach (var f in feet) { var d = b.To - f; d.y = 0; if (d.sqrMagnitude < 1.5f * 1.5f) off += d.normalized * (1.6f - d.magnitude); }
                        bool home = off == Vector3.zero && b.Shy < -6 && (b.To - b.Home).sqrMagnitude > .1f; if (home) foreach (var f in feet) { var d = b.Home - f; d.y = 0; if (d.sqrMagnitude < 2 * 2) home = false; }
                        if (off != Vector3.zero || home)
                        {
                            b.From = b.To; b.To = home ? b.Home : b.To + (off.normalized + new Vector3(.4f * Mathf.Sin(t * 3 + b.Seed), 0, .5f)).normalized * 1.9f; b.To = new Vector3(Mathf.Clamp(b.To.x, -14, 14), 0, Mathf.Clamp(b.To.z, -8, 5.2f));
                            b.Span = b.Left = home ? 1.3f : .75f; b.Shy = 0; b.Turned = b.To.x < b.From.x; continue;
                        }
                    }
                    bool pecks = Mathf.Sin(t * 1.9f + b.Seed * 3) > .35f && Mathf.Sin(t * 11 + b.Seed) > 0; b.F.sharedMesh = birdMesh[pecks ? 1 : 0]; b.T.localPosition = b.To; b.T.localScale = new Vector3(b.Turned ? -1 : 1, 1, 1);
                }
            }
            void ClearLife() { backs = wood = null; strut = null; signT = crankT = catT = passT = null; catFrame = passFrame = null; puffs.Clear(); birds.Clear(); feet.Clear(); snowMesh = null; }
        }
    }
}
