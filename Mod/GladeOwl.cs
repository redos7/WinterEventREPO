using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // One of the Owl Post's owls, out on an errand of its own: over the firs from the dark hills, quietly round the
    // glade, down onto the frame that stands in the snow, a while there, and away over the hills again. It comes to those
    // who sit quietly by the glade's fire (Server/src/glade_owl.rs decides); from when it set off, by the world's clock,
    // every guest sees the same bird in the same place.
    // It is the post's own courier (OwlDelivery.cs): the same models, drawn a second time. Nothing is loaded for it.
    internal sealed partial class Places
    {
        GladeOwl gladeOwl;

        internal sealed class GladeOwl
        {
            const float Pace = 4.6f, Sit = 44, Size = 1.42f;
            // Estate metres. Both ends are far out over the hills, in the dark, where it is too small to see.
            static readonly Vector3 Frame = MoonDoor.Local + new Vector3(.64f, 2.985f, .02f);
            static readonly Vector3[] Coming =
            {
                new(-78, 17, 58), new(-62, 13.5f, 46), new(-49, 10.2f, 36), new(-39, 8.6f, 29), new(-30, 7.4f, 23), new(-22, 5.9f, 20.4f),
                new(-14.6f, 5f, 19.6f), new(-8.6f, 4.8f, 21.6f), new(-7.2f, 5.1f, 25.6f), new(-11.4f, 5.5f, 28.4f), new(-18, 6f, 26.4f),
                new(-25.5f, 6.8f, 23f), new(-33, 7.4f, 20.2f), new(-39.5f, 6.9f, 18f), new(-43.6f, 5.3f, 18.6f), new(-43f, 3.7f, 21.4f), Frame
            };
            static readonly Vector3[] Going =
            {
                Frame, new(-42.6f, 3.9f, 21.6f), new(-45.2f, 5.4f, 20.6f), new(-48, 7.2f, 24f), new(-52, 9.6f, 32), new(-63, 13.5f, 45), new(-78, 17, 58)
            };
            readonly Transform body, head, halo;
            readonly Transform[] wings = new Transform[2];
            readonly MeshRenderer[] drawn;
            readonly AudioSource voice;
            readonly AudioClip call;
            readonly float[] comes, goes; // metres along each way, at each of its samples
            readonly float arrives, leaves; // seconds
            const int Samples = 10;
            float yaw, turned;
            int called;
            internal bool Out { get; private set; }
            internal bool Perched { get; private set; }
            internal Vector3 At => body.localPosition;
            internal static int Duration;

            internal GladeOwl(Places room)
            {
                Transform Copy(Transform of, Transform parent, string name)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = of.GetComponent<MeshFilter>().sharedMesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = plumage;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.forceRenderingOff = true;
                    return go.transform;
                }
                var post = room.mail;
                // In the moonlight rather than by the post's lamps.
                plumage = new Material(post.Body.GetComponent<MeshRenderer>().sharedMaterial) { name = "Owl by moonlight" };
                if (plumage.HasProperty("_EmissionColor")) plumage.SetColor("_EmissionColor", new Color(1.12f, 1.22f, 1.42f));
                room.owned.Add(plumage);
                body = Copy(post.Body, room.transform, "Owl abroad");
                body.localScale = Vector3.one * Size;
                var keeper = post.Body.Find("Snowy owl");
                head = Copy(keeper, body, "Owl's head");
                head.localPosition = keeper.localPosition;
                for (int k = 0; k < 2; k++)
                {
                    wings[k] = Copy(post.Wings[k], body, "Owl's wing " + k);
                    wings[k].localPosition = post.Wings[k].localPosition;
                }

                // Moonlight on the feathers, and the eyes: one small additive piece on the head, turned with it.
                var glow = new Mesh { name = "Owl's eyes" };
                var points = new Vector3[12]; var uv = new Vector2[12]; var tint = new Color32[12]; var t = new int[18];
                void Quad(int i, Vector3 at, float r, Color32 c)
                {
                    points[i*4] = at + new Vector3(-r,-r); points[i*4+1] = at + new Vector3(-r,r); points[i*4+2] = at + new Vector3(r,r); points[i*4+3] = at + new Vector3(r,-r);
                    uv[i*4] = Vector2.zero; uv[i*4+1] = Vector2.up; uv[i*4+2] = Vector2.one; uv[i*4+3] = Vector2.right;
                    for (int k = 0; k < 4; k++) tint[i*4+k] = c;
                    int[] order = { 0,1,2, 0,2,3 };
                    for (int k = 0; k < 6; k++) t[i*6+k] = i*4 + order[k];
                }
                Quad(0, Vector3.zero, .95f, new Color32(150, 186, 255, 44));
                Quad(1, new Vector3(-.082f, .03f, -.2f), .075f, new Color32(255, 196, 84, 235));
                Quad(2, new Vector3(.082f, .03f, -.2f), .075f, new Color32(255, 196, 84, 235));
                glow.vertices = points; glow.uv = uv; glow.colors32 = tint; glow.triangles = t;
                room.owned.Add(glow);
                var lamp = new GameObject("Owl's eyes");
                halo = lamp.transform;
                halo.SetParent(head, false);
                lamp.AddComponent<MeshFilter>().sharedMesh = glow;
                var shine = lamp.AddComponent<MeshRenderer>();
                shine.sharedMaterial = room.GlowPaint();
                shine.shadowCastingMode = ShadowCastingMode.Off;
                shine.forceRenderingOff = true;
                drawn = new[] { body.GetComponent<MeshRenderer>(), head.GetComponent<MeshRenderer>(), shine, wings[0].GetComponent<MeshRenderer>(), wings[1].GetComponent<MeshRenderer>() };

                room.clips.TryGetValue("places-owl", out call);
                voice = room.Emitter(room.transform, Coming[3], 9, 72);
                voice.clip = call;

                comes = Measure(Coming); goes = Measure(Going);
                arrives = comes[comes.Length-1] / Pace + Settle * .5f;
                leaves = goes[goes.Length-1] / Pace + Settle * .5f;
                Duration = (int)((arrives + Sit + leaves) * 1000);
            }
            readonly Material plumage;

            static float[] Measure(Vector3[] way)
            {
                var length = new float[(way.Length - 1) * Samples + 1];
                for (int i = 1; i < length.Length; i++) length[i] = length[i-1] + Vector3.Distance(Along(way, (i-1) / (float)Samples), Along(way, i / (float)Samples));
                return length;
            }
            // A Catmull-Rom curve through the way's points; k counts the points.
            static Vector3 Along(Vector3[] way, float k)
            {
                int i = Mathf.Clamp((int)k, 0, way.Length - 2);
                float t = k - i;
                Vector3 b = way[i], c = way[i+1], a = i > 0 ? way[i-1] : 2*b - c, d = i + 2 < way.Length ? way[i+2] : 2*c - b;
                return .5f * (2*b + (c-a)*t + (2*a - 5*b + 4*c - d)*(t*t) + (3*b - a - 3*c + d)*(t*t*t));
            }
            static Vector3 After(Vector3[] way, float[] length, float metres)
            {
                metres = Mathf.Clamp(metres, 0, length[length.Length-1]);
                int i = System.Array.BinarySearch(length, metres);
                if (i < 0) i = ~i;
                i = Mathf.Clamp(i, 1, length.Length - 1);
                return Along(way, (i - 1 + Mathf.InverseLerp(length[i-1], length[i], metres)) / Samples);
            }
            // It slows evenly over this long before the frame, and gathers way as evenly from it.
            const float Settle = 2.4f;
            static float Slowed(float left) => left >= Settle ? Pace * (left - Settle * .5f) : Pace * left * left / (2 * Settle);

            const string Key = "StarlightCabaret.moon.owl";
            /// When the owl set off, by the world's clock; 0: it is at home, or the world knows of no owl.
            static int Told() => NativeCabaretClient.Implements("glade_owl") ? CabaretNetwork.Room?.CustomProperties[Key] as int? ?? 0 : 0;
            /// Whoever was not here when it set off does not see half an outing.
            static bool Fresh(int since) => since < 4000;
            int following;
            int Into(int clock)
            {
                int set = Told();
                if (set == 0) { following = 0; return -1; }
                int since = unchecked(clock - set);
                if (since < 0) since = 0;
                if (following != set)
                {
                    if (!Fresh(since)) return -1;
                    following = set;
                }
                return since < Duration ? since : -1;
            }

            internal void Fly(int clock, Transform eye)
            {
                int into = eye ? Into(clock) : -1;
                if (Out != into >= 0)
                {
                    Out = !Out;
                    foreach (var r in drawn) r.forceRenderingOff = !Out;
                    if (Out) turned = 0;
                }
                if (!Out) { called = 0; return; }
                float t = into * .001f, dt = Mathf.Min(Time.deltaTime, .1f);
                bool coming = t < arrives, sits = !coming && t < arrives + Sit;
                Vector3 at, pace, turn = default;
                if (sits) { at = Frame; pace = Vector3.zero; }
                else
                {
                    var way = coming ? Coming : Going; var length = coming ? comes : goes;
                    float whole = length[length.Length-1], metres = coming ? whole - Slowed(arrives - t) : Slowed(t - arrives - Sit);
                    at = After(way, length, metres);
                    Vector3 ahead = After(way, length, metres + .8f), behind = After(way, length, metres - .8f);
                    pace = ahead - behind; turn = ahead - 2*at + behind;
                }
                Perched = sits;
                // How far its wings are out: half a second on landing and on leaving.
                float spread = sits ? 0 : Mathf.SmoothStep(0, 1, (coming ? arrives - t : t - arrives - Sit) * 1.9f);
                float landing = coming ? Mathf.SmoothStep(0, 1, 1 - (arrives - t) / 1.7f) : sits ? 0 : Mathf.SmoothStep(0, 1, 1 - (t - arrives - Sit) / 1.2f);
                // Slow, soft beats, two or three and then a long glide; harder while climbing and to land.
                float climb = pace.sqrMagnitude > 1e-4f ? pace.normalized.y : 0;
                float effort = Mathf.Clamp01(.15f + climb * 2.6f + .95f * Mathf.SmoothStep(0, 1, Mathf.Sin(t * 1.05f) * 1.6f) + landing);
                float phase = t * Mathf.Lerp(9.4f, 15, landing);
                float beat = Mathf.Sin(phase) * effort;
                at.y += -.05f * spread * effort * Mathf.Cos(phase);
                body.localPosition = at;

                // The model looks along its own -Z.
                float to = sits ? 0 : pace.x * pace.x + pace.z * pace.z > 1e-5f ? Mathf.Atan2(-pace.x, -pace.z) * Mathf.Rad2Deg : yaw;
                // On the frame it sits with its face to whoever comes out of the glade (south: straight ahead).
                yaw = turned == 0 ? to : Mathf.LerpAngle(yaw, to, 1 - Mathf.Exp(-(sits ? 2.6f : 7) * dt));
                turned = 1;
                float bank = 0;
                if (!sits) bank = Mathf.Clamp(Vector3.Dot(turn, Vector3.Cross(Vector3.up, pace.normalized)) * 70, -30, 30) * spread;
                float lean = -20 * spread + 34 * landing * spread;
                body.localRotation = Quaternion.Euler(lean, yaw, bank);

                for (int k = 0; k < 2; k++)
                {
                    float sign = k == 0 ? -1 : 1;
                    bool open = spread > .02f;
                    if (drawn[3+k].forceRenderingOff == open) drawn[3+k].forceRenderingOff = !open;
                    if (!open) continue;
                    wings[k].localScale = new Vector3(spread * 1.18f, 1, 1.1f);
                    wings[k].localRotation = Quaternion.Euler(15 + 11 * Mathf.Cos(phase) * effort, sign * 6, sign * Mathf.Lerp(-73, 40 * beat + 7 * (1 - effort) - 3, spread));
                }
                Watch(eye, t, sits, lean, dt);
                Hoot(eye, t);
            }

            float look, nod;
            // On the wing it looks where it goes. On the frame it looks about, and at whoever has come near.
            void Watch(Transform eye, float t, bool sits, float lean, float dt)
            {
                float wantYaw = 0, wantNod = 0;
                if (sits)
                {
                    var at = body.InverseTransformPoint(eye.position) - head.localPosition;
                    if (at.sqrMagnitude < 100 && at.sqrMagnitude > .05f)
                    {
                        wantYaw = Mathf.Clamp(Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg, -150, 150);
                        wantNod = Mathf.Clamp(-Mathf.Atan2(-at.y, new Vector2(at.x, at.z).magnitude) * Mathf.Rad2Deg, -42, 30);
                    }
                    // A look about in jerks, as owls do: somewhere else every few seconds.
                    else { float k = Mathf.Floor(t / 3.1f); wantYaw = 95 * Mathf.Sin(k * 2.4f); wantNod = 8 * Mathf.Sin(k * 5.1f); }
                }
                else wantNod = -lean;
                float quick = 1 - Mathf.Exp(-(sits ? 5.5f : 8) * dt);
                look = Mathf.LerpAngle(look, wantYaw, quick);
                nod = Mathf.Lerp(nod, wantNod, quick);
                head.localRotation = Quaternion.Euler(0, look, 0) * Quaternion.Euler(nod, 0, 0);
            }

            // Once, from over the firs as it comes: lower and further off than the call at the post's own counter. Not into
            // a game, nor to somebody indoors or by the hall's music.
            void Hoot(Transform eye, float t)
            {
                if (called != 0 || t < 7.5f) return;
                called = 1;
                if (!call || t > 9.5f || PartyGame.Playing || UnderLibraryRoof) return;
                if ((body.parent.InverseTransformPoint(eye.position) - MoonDoor.Local).sqrMagnitude > 62 * 62) return;
                voice.transform.localPosition = body.localPosition;
                voice.pitch = .8f;
                voice.volume = .3f;
                voice.Play();
            }
        }
    }
}
