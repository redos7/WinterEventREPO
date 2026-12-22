using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The hour wheel, for whoever goes round it. Every ring has a note (HourTune.cs) and gives it as somebody goes through;
    // and from the second lap one's own last lap runs alongside. Both come from where people are seen to be, so nothing is
    // sent for either. Those whose place is nobody's business (hide and seek, staff out of sight) sound no ring.
    internal sealed partial class Places
    {
        HourBells hourBells;

        sealed class HourBells
        {
            readonly Places room;
            readonly Vector3 lip;
            readonly GearTunnel wheel;
            Vector3 Here(Vector3 world) => room.doorFrame.InverseTransformPoint(world) - lip;

            internal HourBells(Places places, Vector3 at, GearTunnel tunnel) { room = places; lip = at; wheel = tunnel; }

            // ---- the notes
            const int Voices = 8;
            const float Reach = 34;
            sealed class Walker { internal float Z, S, Pace, NextLook; internal bool Known, Secret; internal int Frame; }
            readonly Dictionary<int, Walker> walkers = new();
            readonly List<int> gone = new();
            readonly AudioSource[] voices = new AudioSource[Voices];
            readonly float[] until = new float[Voices];
            readonly float[,] rang = new float[2, HourTune.Rings];
            readonly Queue<float> lately = new();
            readonly AudioClip[] bells = new AudioClip[4]; // low soft, low bright, high soft, high bright
            Task<float[][]> cast;
            GameObject belfry;
            internal int Rung { get; private set; }

            bool Ready()
            {
                if (bells[3]) return true;
                cast ??= HallWork.Run(HallWork.Drawn, () => new[]
                {
                    HourTune.Bell(HourTune.Low, false), HourTune.Bell(HourTune.Low, true), HourTune.Bell(HourTune.High, false), HourTune.Bell(HourTune.High, true)
                });
                if (!cast.IsCompleted || cast.IsFaulted) return false;
                for (int i = 0; i < bells.Length; i++)
                {
                    if (bells[i]) continue;
                    var wave = cast.Result[i];
                    var clip = AudioClip.Create("Hour ring", wave.Length, 1, HourTune.Rate, false);
                    clip.SetData(wave, 0);
                    room.owned.Add(clip);
                    bells[i] = clip;
                    return false; // one a frame
                }
                return false;
            }

            void Belfry()
            {
                belfry = new GameObject("Hour rings");
                belfry.transform.SetParent(room.doorFrame, false);
                belfry.transform.localPosition = lip;
                for (int i = 0; i < Voices; i++)
                {
                    var go = new GameObject("Hour ring");
                    go.transform.SetParent(belfry.transform, false);
                    var v = go.AddMapSound(MapBus.Effects);
                    v.spatialBlend = 1; v.reverbZoneMix = 1; v.dopplerLevel = 0;
                    v.rolloffMode = AudioRolloffMode.Linear;
                    v.minDistance = 3; v.maxDistance = Reach; v.priority = 150;
                    voices[i] = v;
                }
            }

            void Ring(bool above, int ring, float pace, bool own, Vector3 eye)
            {
                float now = Time.unscaledTime;
                int side = above ? 1 : 0;
                if (now - rang[side, ring] < .25f) return; // two shoulder to shoulder are one stroke
                rang[side, ring] = now;
                wheel.Strike(above, ring);
                var at = new Vector3(HourLoop.X, above ? -19 : -25, HourTune.First + ring * HourTune.Apart);
                if ((at - eye).sqrMagnitude > Reach * Reach || !Ready()) return;
                if (!belfry) Belfry();
                while (lately.Count > 0 && now - lately.Peek() > 1) lately.Dequeue();
                lately.Enqueue(now);
                // The one that has rung longest gives its place.
                int pick = 0;
                for (int i = 1; i < Voices; i++) if (until[i] < until[pick]) pick = i;
                var voice = voices[pick];
                if (!voice || !voice.isActiveAndEnabled) return;
                until[pick] = now;
                int note = HourTune.Note(above, ring), low = HourTune.Deep(note) ? 0 : 2;
                float bright = HourTune.Bright(pace), gain = HourTune.Gain(bright, lately.Count) * (own ? 1 : .8f);
                voice.Stop();
                voice.transform.localPosition = at;
                voice.pitch = HourTune.Pitch(note);
                voice.volume = 1;
                if (bright < .99f) voice.PlayOneShot(bells[low], gain * (1 - bright));
                if (bright > .01f) voice.PlayOneShot(bells[low + 1], gain * bright);
                Rung++;
            }

            /// As far as a body can seem to go in one frame: on a slow machine a frame is long, and the world puts one right after it.
            internal static float Longest() => 2.5f + 12 * Mathf.Min(Time.unscaledDeltaTime, .6f);

            void Follow(int actor, Vector3 feet, float dt, Vector3 eye)
            {
                if (!walkers.TryGetValue(actor, out var w)) walkers.Add(actor, w = new Walker());
                w.Frame = Time.frameCount;
                bool own = actor == CabaretNetwork.Actor;
                if (Time.unscaledTime >= w.NextLook)
                {
                    w.NextLook = Time.unscaledTime + .4f;
                    var row = NativeCabaretClient.PlayerRow(actor);
                    w.Secret = PartyGame.Concealed(actor) || !own && (row == null || (bool?)row["role"]?["hidden"] == true) || (bool?)row?["role"]?["flying"] == true;
                }
                var q = Here(feet);
                if (w.Secret || !HourLoop.At(q.x, q.y, q.z, out float s)) { w.Known = false; return; }
                float moved = w.Known ? HourLoop.Step(w.S, s) : 0, z = w.Z;
                bool stride = w.Known && Mathf.Abs(moved) < Longest();
                w.Pace = stride ? Mathf.Lerp(w.Pace, dt > 0 ? Mathf.Abs(moved) / dt : 0, 1 - Mathf.Exp(-7 * dt)) : 0;
                w.S = s; w.Z = q.z; w.Known = true;
                if (!stride || q.z == z) return;
                float lo = Mathf.Min(z, q.z), hi = Mathf.Max(z, q.z);
                int ring = Mathf.CeilToInt((lo - HourTune.First) / HourTune.Apart);
                float plane = HourTune.First + ring * HourTune.Apart;
                if (ring >= 0 && ring < HourTune.Rings && plane > lo && plane <= hi) Ring(q.y > HourLoop.Middle, ring, w.Pace, own, eye);
            }

            /// Once a frame while the camera is in the abyss (eye: from the well's lip).
            internal void Tick(Vector3 eye)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                bool near = LibraryGravity.TunnelEnabled && eye.z > 12 && eye.y > -31 && eye.y < -13;
                if (!near) { if (walkers.Count > 0) walkers.Clear(); echo?.Leave(); return; }
                Ready();
                var guests = NativeCabaretClient.Guests;
                if (guests != null)
                    foreach (var pair in guests)
                        if (pair.Value && pair.Value.Valid && pair.Value.InsideNow) Follow(pair.Key, pair.Value.transform.position, dt, eye);
                var pc = PlayerController.instance;
                if (pc && pc.rb && room.inLibrary) Follow(CabaretNetwork.Actor, pc.rb.position, dt, eye);
                foreach (var pair in walkers) if (pair.Value.Frame != Time.frameCount) gone.Add(pair.Key);
                foreach (int actor in gone) walkers.Remove(actor);
                gone.Clear();
                echo ??= new Echo(room, lip);
                echo.Tick(eye, pc && pc.rb && room.inLibrary && !PartyGame.Playing ? pc.rb : null, dt);
            }
            Echo echo;
            internal void Shine(LibraryLight pen) => echo?.Shine(pen);
            internal string Tell => "rung " + Rung + " " + (echo?.Tell ?? "");
        }

        // One's own last lap, beside one. It is kept as it was gone: where the feet were, which way they faced, how fast,
        // how low; and played again from the moment the next lap begins, so it can be outrun, or not. Only the one who made
        // it ever sees it.
        sealed class Echo
        {
            struct Pose { internal float T, Pace; internal Vector3 At, Ahead, Up; internal bool Low; }
            sealed class Lap { internal readonly List<Pose> Poses = new(1200); internal float Long; }
            sealed class Figure { internal bool On; internal Pose Now; internal float Shown, Phase, Glow; internal Vector3 Eyes, Across; internal Color Tint; internal Vector3 Drawn; }

            const float Every = .1f, Longest = 120, Aside = .95f;
            readonly Places room;
            readonly Vector3 lip;
            readonly Figure own = new(), guest = new();
            Lap making = new(), kept, playing;
            float begun, began, next, u, furthest;
            float? last;
            int way;
            Mesh mesh; MeshRenderer draw; Vector3[] points; Color32[] ink;
            internal bool Visible => own.Shown > .01f;
            internal string Tell => "way " + way + " u " + u.ToString("F1") + " echo " + own.Shown.ToString("F2") + " at " + own.Drawn.ToString("F2") + " guest " + guest.Shown.ToString("F2");

            internal Echo(Places places, Vector3 at) { room = places; lip = at; }

            internal void Leave()
            {
                making.Poses.Clear(); kept = playing = null; last = null; way = 0; u = furthest = 0;
                own.On = guest.On = false; own.Shown = guest.Shown = 0;
                if (draw) draw.forceRenderingOff = true;
            }

            void Restart(float now, int direction) { way = direction; u = furthest = 0; began = now; next = now; making.Poses.Clear(); }

            internal void Tick(Vector3 eye, Rigidbody body, float dt)
            {
                float now = Time.time;
                float s = 0;
                Vector3 q = default;
                bool on = false;
                if (body)
                {
                    q = room.doorFrame.InverseTransformPoint(body.position) - lip;
                    on = HourLoop.At(q.x, q.y, q.z, out s);
                }
                if (!on) Leave();
                else
                {
                    float moved = last is float before ? HourLoop.Step(before, s) : 0;
                    if (last == null || Mathf.Abs(moved) > HourBells.Longest()) { Leave(); Restart(now, 0); }
                    else u += moved;
                    last = s;
                    if (way == 0 && Mathf.Abs(u) > 4) way = u > 0 ? 1 : -1;
                    furthest = Mathf.Max(furthest, u * way);
                    // Turned back: that was not a lap. The one before it goes on to its end.
                    if (way != 0 && furthest - u * way > 9) Restart(now, -way);
                    if (now >= next && making.Poses.Count < Longest / Every)
                    {
                        next = Mathf.Max(next + Every, now);
                        making.Poses.Add(Take(body, q, now - began));
                    }
                    if (way != 0 && u * way >= HourLoop.Length)
                    {
                        bool whole = now - began < Longest && making.Poses.Count > 20;
                        making.Long = now - began;
                        var spare = kept;
                        kept = whole ? making : null;
                        making = spare ?? new Lap();
                        playing = kept; begun = now;
                        int direction = way; float over = u - way * HourLoop.Length;
                        Restart(now, direction); u = over;
                    }
                }
                own.On = playing != null && now - begun < playing.Long;
                if (own.On) { Play(playing, now - begun, ref own.Now); own.Tint = Mine(); }
                Earlier(now);
                Draw(eye, dt);
            }

            // ---- somebody who was here before: the world keeps a few such laps, of nobody in particular
            // One passes now and then, in the same moment for everybody, and never a fresh one: ten minutes old at the least.
            const string LapsKey = "StarlightCabaret.hour.laps";
            const int Marks = 33, Size = 3 + Marks, Every4 = 240;
            void Earlier(float now)
            {
                guest.On = false;
                if (PartyGame.Playing || !(CabaretNetwork.Room?.CustomProperties[LapsKey] is int[] told) || told.Length < Size) return;
                int clock = WinterNight.Clock, slot = clock / 1000 / Every4;
                float into = (clock - slot * (Every4 * 1000)) * .001f - 20 - Mathf.Abs(slot * 7919 % 60);
                int first = Mathf.Abs(slot * 31 % (told.Length / Size)) * Size;
                if (into < 0 || unchecked(clock - told[first]) < 600000) return;
                float t = into * 10;
                if (t >= told[first + Size - 1] >> 8) return;
                int k = 0;
                while (k < Marks - 2 && told[first + 4 + k] >> 8 <= t) k++;
                int a = told[first + 3 + k], b = told[first + 4 + k];
                float part = Mathf.InverseLerp(a >> 8, b >> 8, t), step = HourLoop.Length / (Marks - 1);
                int way = told[first + 1] >> 8 != 0 ? 1 : -1;
                float s = told[first + 2] * .1f + way * step * (k + part), x = Mathf.Lerp((a & 255) - 128, (b & 255) - 128, part) * .1f;
                guest.On = true;
                guest.Now = Place(s, x, way);
                guest.Now.Pace = step / Mathf.Max(.1f, ((b >> 8) - (a >> 8)) * .1f);
                guest.Tint = Color.Lerp(StarThreads.Tint(told[first + 1] & 255), Color.white, .25f);
            }
            static Pose Place(float s, float side, int way)
            {
                s = Mathf.Repeat(s, HourLoop.Length);
                const float r = HourLoop.Radius;
                float x = HourLoop.X + side, a;
                Vector3 at, up;
                if (s < HourLoop.Run) (at, up) = (new Vector3(x, HourLoop.Middle - r, HourLoop.Near + s), Vector3.up);
                else if ((s -= HourLoop.Run) < HourLoop.Bend) { a = s / r; up = new Vector3(0, Mathf.Cos(a), -Mathf.Sin(a)); at = new Vector3(x, HourLoop.Middle, HourLoop.Far) - up * r; }
                else if ((s -= HourLoop.Bend) < HourLoop.Run) (at, up) = (new Vector3(x, HourLoop.Middle + r, HourLoop.Far - s), Vector3.down);
                else { a = (s - HourLoop.Run) / r; up = new Vector3(0, -Mathf.Cos(a), Mathf.Sin(a)); at = new Vector3(x, HourLoop.Middle, HourLoop.Near) - up * r; }
                return new Pose { At = at, Up = up, Ahead = Vector3.Cross(Vector3.right, up) * way };
            }

            Color mine; float mineAt = -1;
            Color Mine()
            {
                if (Time.unscaledTime < mineAt) return mine;
                mineAt = Time.unscaledTime + 1;
                return mine = StarThreads.Tint(NativeGuestView.ColourAt((string)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["colors"], false));
            }

            Vector3 taken; float takenAt;
            Pose Take(Rigidbody body, Vector3 q, float t)
            {
                var up = LibraryGravity.Frame(body.position) * Vector3.up;
                var camera = Camera.main;
                var ahead = Vector3.ProjectOnPlane(camera ? camera.transform.forward : Vector3.forward, up);
                if (ahead.sqrMagnitude < 1e-4f) ahead = LibraryGravity.Frame(body.position) * Vector3.forward;
                float dt = Time.time - takenAt, pace = dt > .01f && dt < .6f ? (q - taken).magnitude / dt : 0;
                taken = q; takenAt = Time.time;
                return new Pose { T = t, At = q, Up = up, Ahead = ahead.normalized, Pace = pace, Low = (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["crouched"] == true };
            }

            static void Play(Lap lap, float t, ref Pose at)
            {
                var all = lap.Poses;
                int lo = 0, hi = all.Count - 1;
                while (lo + 1 < hi) { int m = (lo + hi) / 2; if (all[m].T <= t) lo = m; else hi = m; }
                Pose a = all[lo], b = all[hi];
                float k = Mathf.InverseLerp(a.T, b.T, t);
                at = new Pose { T = t, At = Vector3.Lerp(a.At, b.At, k), Up = Vector3.Slerp(a.Up, b.Up, k), Ahead = Vector3.Slerp(a.Ahead, b.Ahead, k), Pace = Mathf.Lerp(a.Pace, b.Pace, k), Low = k < .5f ? a.Low : b.Low };
                // In the lane beside the one it was gone in, clear of the rail.
                float side = at.At.x - HourLoop.X, lane = Mathf.Abs(side) > 2.4f ? Mathf.Sign(side) * 3.8f : 0;
                at.At.x = HourLoop.X + Mathf.Clamp(side + (side > lane ? -Aside : Aside), lane - 1.15f, lane + 1.15f);
            }

            // ---- drawn: a robot of light. Its edge glows and its middle is nearly clear, so it cannot be taken for a guest.
            static Vector3[] form, normal; static byte[] part; static int[] corners;
            static readonly Vector3[] Joint = { default, new(-.12f,.38f,0), new(.12f,.38f,0), new(-.325f,.86f,0), new(.325f,.86f,0) };
            static void Shape()
            {
                if (form != null) return;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var p = new List<byte>(); var t = new List<int>();
                void Turned(int which, float x, float z, int sides, params (float y, float r)[] rings)
                {
                    int first = v.Count;
                    for (int k = 0; k < rings.Length; k++)
                    {
                        var (lo, hi) = (rings[Mathf.Max(k - 1, 0)], rings[Mathf.Min(k + 1, rings.Length - 1)]);
                        for (int i = 0; i < sides; i++)
                        {
                            float a = 2 * Mathf.PI * i / sides;
                            var side = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                            v.Add(new Vector3(x, rings[k].y, z) + side * rings[k].r);
                            n.Add((side * (hi.y - lo.y + 1e-4f) - Vector3.up * (hi.r - lo.r)).normalized);
                            p.Add((byte)which);
                        }
                    }
                    for (int k = 0; k + 1 < rings.Length; k++) for (int i = 0; i < sides; i++)
                    {
                        int a = first + k * sides + i, b = first + k * sides + (i + 1) % sides;
                        t.Add(a); t.Add(a + sides); t.Add(b); t.Add(b); t.Add(a + sides); t.Add(b + sides);
                    }
                }
                Turned(0, 0, 0, 20, (.31f,0), (.315f,.12f), (.35f,.2f), (.43f,.25f), (.6f,.28f), (.8f,.28f), (.94f,.25f), (1.01f,.19f), (1.03f,.1f));
                Turned(0, 0, 0, 20, (1.04f,.1f), (1.055f,.2f), (1.1f,.245f), (1.2f,.26f), (1.3f,.24f), (1.385f,.18f), (1.435f,.1f), (1.45f,0));
                for (int side = -1; side <= 1; side += 2)
                {
                    Turned(side < 0 ? 1 : 2, side * .12f, 0, 10, (0,0), (.01f,.075f), (.06f,.092f), (.13f,.07f), (.3f,.066f), (.38f,.05f));
                    Turned(side < 0 ? 3 : 4, side * .325f, .02f, 10, (.42f,0), (.43f,.04f), (.48f,.062f), (.6f,.052f), (.8f,.05f), (.87f,.034f), (.89f,0));
                }
                form = v.ToArray(); normal = n.ToArray(); part = p.ToArray(); corners = t.ToArray();
            }

            void Make()
            {
                Shape();
                int n = form.Length;
                points = new Vector3[n * 2]; ink = new Color32[n * 2];
                var t = new int[corners.Length * 2];
                for (int f = 0; f < 2; f++) for (int i = 0; i < corners.Length; i++) t[f * corners.Length + i] = f * n + corners[i];
                mesh = new Mesh { name = "An earlier lap" };
                mesh.MarkDynamic();
                mesh.SetVertices(points); mesh.SetColors(ink); mesh.SetTriangles(t, 0, false);
                mesh.bounds = new Bounds(new Vector3(HourLoop.X, HourLoop.Middle, 66), new Vector3(16, 16, 80));
                room.owned.Add(mesh);
                var go = new GameObject("An earlier lap");
                go.transform.SetParent(room.doorFrame, false);
                go.transform.localPosition = lip;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                draw = go.AddComponent<MeshRenderer>();
                var paint = new Material(Shader.Find("Sprites/Default")) { name = "An earlier lap", renderQueue = 3050 };
                room.owned.Add(paint);
                draw.sharedMaterial = paint;
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.receiveShadows = false;
                draw.forceRenderingOff = true;
                room.below.Add(draw);
            }

            void Draw(Vector3 eye, float dt)
            {
                bool any = false;
                for (int f = 0; f < 2; f++)
                {
                    var who = f == 0 ? own : guest;
                    who.Shown = Mathf.MoveTowards(who.Shown, who.On ? 1 : 0, dt * 1.1f);
                    any |= who.Shown > .003f;
                }
                if (!any) { if (draw) draw.forceRenderingOff = true; return; }
                if (!draw) Make();
                int n = form.Length;
                for (int f = 0; f < 2; f++)
                {
                    var who = f == 0 ? own : guest;
                    if (who.Shown <= .003f) { Array.Clear(points, f * n, n); Array.Clear(ink, f * n, n); continue; }
                    who.Drawn = who.Now.At;
                    Stand(who, f * n, eye, dt);
                }
                mesh.SetVertices(points, 0, points.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                mesh.SetColors(ink);
                draw.forceRenderingOff = false;
            }

            /// Never in anybody's face: it thins away as one comes up to it.
            static float Near(Figure who, Vector3 eye) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.45f, 1.05f, (who.Now.At + who.Now.Up * .9f - eye).magnitude)) * Mathf.SmoothStep(0, 1, who.Shown);

            void Stand(Figure who, int first, Vector3 eye, float dt)
            {
                var pose = who.Now;
                float go = Mathf.Clamp01(pose.Pace / 2.2f), seen = Near(who, eye);
                who.Phase += Mathf.Min(pose.Pace, 6) * dt * 3.4f;
                float swing = Mathf.Sin(who.Phase) * .75f * go, sin = Mathf.Sin(swing), cos = Mathf.Cos(swing);
                Vector3 up = pose.Up.normalized, z = Vector3.ProjectOnPlane(pose.Ahead, up).normalized, x = Vector3.Cross(up, z);
                var at = pose.At + up * (.03f * go * Mathf.Abs(Mathf.Cos(who.Phase)));
                float tall = pose.Low ? .68f : 1;
                for (int k = 0; k < form.Length; k++)
                {
                    Vector3 p = form[k], m = normal[k];
                    int which = part[k];
                    if (which > 0)
                    {
                        var j = Joint[which];
                        float turn = which == 1 || which == 4 ? sin : -sin, dy = p.y - j.y, dz = p.z - j.z;
                        p.y = j.y + dy * cos - dz * turn;
                        p.z = j.z + dy * turn + dz * cos;
                        (m.y, m.z) = (m.y * cos - m.z * turn, m.y * turn + m.z * cos);
                    }
                    var place = at + x * p.x + up * (p.y * tall) + z * p.z;
                    points[first + k] = place;
                    float edge = 1 - Mathf.Abs(Vector3.Dot((x * m.x + up * m.y + z * m.z), (eye - place).normalized));
                    edge *= edge;
                    var c = Color.Lerp(who.Tint, Color.white, .12f + .5f * edge);
                    // Fainter towards the feet: it does not quite touch the ground.
                    c.a = seen * (.035f + .62f * edge) * Mathf.Lerp(.3f, 1, p.y * 1.4f);
                    ink[first + k] = c;
                }
                who.Eyes = at + up * (1.2f * tall) + z * .235f; who.Across = x * .092f;
                who.Glow = seen;
            }

            internal void Shine(LibraryLight pen)
            {
                for (int f = 0; f < 2; f++)
                {
                    var who = f == 0 ? own : guest;
                    if (who.Shown <= .003f) continue;
                    var up = who.Now.Up.normalized;
                    pen.Glow(lip + who.Now.At + up * .8f, 1.2f, who.Tint, .2f * who.Glow, false);
                    foreach (int side in new[] { -1, 1 })
                    {
                        pen.Glow(lip + who.Eyes + who.Across * side, .12f, Color.white, .62f * who.Glow, false);
                        pen.Glow(lip + who.Eyes + who.Across * side, .055f, Color.white, .8f * who.Glow, false);
                    }
                }
            }
        }
    }
}
