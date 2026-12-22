using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // One of the study's paper cranes goes out for some air now and then: over the firs, once round the glade, and home.
    // Where it is follows from the world's clock alone, so every guest sees the same bird and nothing is sent for it.
    internal sealed partial class Places
    {
        GladeCrane gladeCrane;

        internal sealed class GladeCrane
        {
            // One flight in each stretch of the clock, at a moment of its own within it.
            const int Every = 430000, Spread = 250000, Fold = 900;
            const float Pace = 3.15f, Scale = 1.15f;
            // Estate metres. It leaves and comes home through the opening, on the side one enters by.
            static readonly Vector3[] Way =
            {
                new(-42.25f, 1.45f, 24.32f), new(-42.3f, 1.75f, 22.9f), new(-43.2f, 3.6f, 20.8f), new(-42.4f, 6.4f, 18.4f),
                new(-37.4f, 7.6f, 18.8f), new(-30.5f, 7.0f, 20.4f), new(-23f, 5.2f, 20.6f), new(-15.5f, 4.1f, 19.7f),
                new(-9.4f, 3.9f, 21.6f), new(-7.4f, 4.3f, 25.6f), new(-11.4f, 4.8f, 28.4f), new(-17.5f, 5.5f, 26.4f),
                new(-24.5f, 6.5f, 23f), new(-32f, 7.6f, 21.4f), new(-38.6f, 7.5f, 19.4f), new(-43.4f, 5.5f, 19.2f),
                new(-43.6f, 3.1f, 21f), new(-42.4f, 1.75f, 22.8f), new(-42.25f, 1.45f, 24.32f)
            };
            readonly Transform body;
            readonly Mesh mesh, glowMesh;
            readonly MeshRenderer draw, halo;
            readonly Vector3[] rest, live;
            readonly bool[] wing;
            readonly float[] length; // along the way, at each of the samples
            const int Samples = 12;
            internal bool Flying { get; private set; }
            internal Vector3 At => body.localPosition;
            internal static int Duration;

            internal GladeCrane(Places room)
            {
                var go = new GameObject("Paper crane abroad");
                body = go.transform;
                body.SetParent(room.transform, false);
                mesh = Paper(out rest, out wing);
                live = (Vector3[])rest.Clone();
                room.owned.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                draw = go.AddComponent<MeshRenderer>();
                var paper = new Material(WardrobeModels.LitShader()) { name = "Lamplit paper", color = new Color(.96f, .86f, .66f) };
                if (paper.HasProperty("_Glossiness")) paper.SetFloat("_Glossiness", .08f);
                paper.EnableKeyword("_EMISSION");
                if (paper.HasProperty("_EmissionColor")) paper.SetColor("_EmissionColor", new Color(.62f, .43f, .2f));
                room.owned.Add(paper);
                draw.sharedMaterial = paper;
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.forceRenderingOff = true;

                glowMesh = new Mesh { name = "Crane glow", vertices = new[] { new Vector3(-1,-1), new Vector3(-1,1), new Vector3(1,1), new Vector3(1,-1) },
                    uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0,1,2, 0,2,3 } };
                var warm = new Color32(255, 190, 104, 74);
                glowMesh.colors32 = new[] { warm, warm, warm, warm };
                room.owned.Add(glowMesh);
                var light = new GameObject("Crane glow");
                light.transform.SetParent(body, false);
                light.AddComponent<MeshFilter>().sharedMesh = glowMesh;
                halo = light.AddComponent<MeshRenderer>();
                halo.sharedMaterial = room.GlowPaint();
                halo.shadowCastingMode = ShadowCastingMode.Off;
                halo.forceRenderingOff = true;

                length = new float[(Way.Length - 1) * Samples + 1];
                for (int i = 1; i < length.Length; i++)
                    length[i] = length[i-1] + Vector3.Distance(Along((i-1) / (float)Samples), Along(i / (float)Samples));
                Duration = (int)(length[length.Length-1] / Pace * 1000);
            }

            // Folded from one sheet: a keel, neck and tail, and two wings hinged along the back. Each fold has both faces.
            static Mesh Paper(out Vector3[] points, out bool[] wing)
            {
                var v = new List<Vector3>(); var w = new List<bool>(); var t = new List<int>();
                void Face(Vector3 a, Vector3 b, Vector3 c, bool flaps)
                {
                    int n = v.Count;
                    v.Add(a); v.Add(b); v.Add(c); v.Add(a); v.Add(c); v.Add(b);
                    for (int i = 0; i < 6; i++) { w.Add(flaps); t.Add(n + i); }
                }
                Vector3 breast = new(0,-.02f,.15f), back = new(0,.04f,-.02f), keel = new(0,-.12f,.01f), rump = new(0,-.02f,-.16f);
                Vector3 nape = new(0,.19f,.33f), beak = new(0,.13f,.45f), tail = new(0,.17f,-.42f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 side = new(s*.055f,-.03f,0);
                    Face(breast, side, back, false); Face(back, side, rump, false);
                    Face(breast, keel, side, false); Face(side, keel, rump, false);
                    Face(breast, nape, new Vector3(s*.022f,.02f,.17f), false);
                    Face(nape, beak, new Vector3(s*.016f,.155f,.32f), false);
                    Face(rump, tail, new Vector3(s*.026f,.02f,-.19f), false);
                    // The wing: broad at the back's fold, one crease along it, swept to a point.
                    Vector3 root = new(s*.012f,.035f,.12f), heel = new(s*.012f,.03f,-.14f), crease = new(s*.27f,.06f,-.01f), tip = new(s*.58f,.045f,-.13f);
                    Face(root, crease, heel, true); Face(root, tip, crease, true); Face(crease, tip, heel, true);
                }
                points = v.ToArray(); wing = w.ToArray();
                var mesh = new Mesh { name = "Paper crane", vertices = points };
                mesh.MarkDynamic();
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.5f);
                return mesh;
            }

            // A Catmull-Rom curve through the way's points; k counts the points.
            static Vector3 Along(float k)
            {
                int i = Mathf.Clamp((int)k, 0, Way.Length - 2);
                float t = k - i;
                Vector3 b = Way[i], c = Way[i+1], a = i > 0 ? Way[i-1] : 2*b - c, d = i + 2 < Way.Length ? Way[i+2] : 2*c - b;
                return .5f * (2*b + (c-a)*t + (2*a - 5*b + 4*c - d)*(t*t) + (3*b - a - 3*c + d)*(t*t*t));
            }

            Vector3 After(float metres)
            {
                metres = Mathf.Clamp(metres, 0, length[length.Length-1]);
                int i = System.Array.BinarySearch(length, metres);
                if (i < 0) i = ~i;
                i = Mathf.Clamp(i, 1, length.Length - 1);
                float part = Mathf.InverseLerp(length[i-1], length[i], metres);
                return Along((i - 1 + part) / Samples);
            }

            /// Milliseconds into the flight under way at this moment of the world's clock; below zero, none is.
            internal static int Into(int clock)
            {
                uint now = unchecked((uint)clock);
                uint stretch = now / Every;
                uint mix = stretch * 2654435761u; mix ^= mix >> 15; mix *= 0x846ca68bu; mix ^= mix >> 13;
                int since = (int)(now % Every) - (int)(mix % Spread);
                return since >= 0 && since < Duration ? since : -1;
            }

            internal void Fly(int clock, Transform eye)
            {
                int into = eye ? Into(clock) : -1;
                // It is hard to make out from further than the station; past that it is not drawn.
                bool shown = into >= 0 && (body.parent.InverseTransformPoint(eye.position) - new Vector3(-24, 0, 22)).sqrMagnitude < 95*95;
                if (Flying != shown)
                {
                    Flying = shown;
                    draw.forceRenderingOff = halo.forceRenderingOff = !shown;
                }
                if (!shown) return;
                float t = into * .001f, metres = t * Pace;
                Vector3 at = After(metres), ahead = After(metres + .9f), behind = After(metres - .9f);
                Vector3 pace = ahead - behind, turn = ahead - 2*at + behind;
                if (pace.sqrMagnitude < 1e-4f) pace = Vector3.back;
                // A climb is flapped, a descent is mostly glided, with a few beats now and then.
                float climb = Mathf.Clamp(pace.normalized.y * 2.4f + .35f, 0, 1);
                float effort = Mathf.Clamp01(climb + .55f * Mathf.SmoothStep(0, 1, Mathf.Sin(t * .83f)));
                float beat = Mathf.Sin(t * 9.2f), angle = Mathf.Lerp(9 + 3*Mathf.Sin(t*2.1f), 30*beat + 8, effort) * Mathf.Deg2Rad;
                at.y += .05f * effort * -Mathf.Cos(t * 9.2f) + .07f * Mathf.Sin(t * 1.3f);
                body.localPosition = at;
                var level = Vector3.Cross(Vector3.up, pace.normalized);
                float bank = Mathf.Clamp(-Vector3.Dot(turn, level) * 95, -34, 34);
                body.localRotation = Quaternion.LookRotation(pace) * Quaternion.Euler(0, 0, bank);
                // It unfolds in the opening and folds again there.
                float open = Mathf.SmoothStep(0, 1, Mathf.Min(into, Duration - into) / (float)Fold);
                body.localScale = Vector3.one * (Scale * Mathf.Max(.02f, open));
                float s = Mathf.Sin(angle), c = Mathf.Cos(angle), tipS = Mathf.Sin(angle * 1.45f - .22f * effort * Mathf.Cos(t * 9.2f)), tipC = Mathf.Cos(angle * 1.3f);
                for (int i = 0; i < rest.Length; i++)
                {
                    if (!wing[i]) continue;
                    var p = rest[i]; float x = Mathf.Abs(p.x), inner = Mathf.Min(x, .27f), outer = x - inner;
                    live[i] = new Vector3(Mathf.Sign(p.x) * (inner*c + outer*tipC), p.y + inner*s + outer*tipS, p.z);
                }
                mesh.SetVertices(live);
                mesh.RecalculateNormals();
                halo.transform.rotation = eye.rotation;
                halo.transform.localScale = Vector3.one * .78f;
            }
        }
    }
}
