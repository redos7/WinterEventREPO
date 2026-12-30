using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // (2.35) The islands' threads and the guests' lights on the tree. The world decides (Server/src/moon_threads.rs) and
    // tells two lists of whole numbers; everything here is drawn from them and the world's clock, so whoever comes in
    // late sees it as it stands. On a world without them the islands stay as they were.
    // Nothing flashes: every change of light takes the better part of a second at the least.
    internal sealed partial class Places
    {
        const string ThreadsKey = "StarlightCabaret.moon.threads", LightsKey = "StarlightCabaret.moon.lights";
        const float ThreadKeep = 300, FinaleTime = 50, CeilingOver = 7.626f;
        // Where each island's thread stands: clear of the houses, the tree, the bells and the sculptures between.
        static readonly Vector2[] ThreadAt =
        {
            new(.85f,-8.75f), new(8.75f,-9.05f), new(8.75f,1f), new(8.75f,9.05f),
            new(.95f,8.75f), new(-8.75f,9.05f), new(-8.75f,2.55f), new(-8.75f,-9.05f)
        };
        static readonly Vector3 TreeFoot = new(0, CeilingOver, -11.05f);
        static readonly Vector3 IslandsAt = new(0, ArchiveFloor - AbyssDepth, WellZ);

        StarThreads threads;

        sealed class StarThreads
        {
            readonly Places room;
            readonly int[] told = new int[25];
            readonly float[] age = new float[25]; // seconds since each was lit; below zero: dark
            readonly Mesh lights;
            readonly MeshRenderer draw;
            int[] lightsSeen, threadsSeen;
            readonly List<(Vector3 at, Color tint, int spot)> hung = new();
            bool awake, heard;
            ulong epoch;
            float bellAt;
            int bell;
            internal float Wheel { get; private set; }

            internal StarThreads(Places places)
            {
                room = places;
                var go = new GameObject("Guests' lights");
                go.transform.SetParent(places.doorFrame, false);
                go.transform.localPosition = IslandsAt;
                lights = new Mesh { name = "Guests' lights" };
                places.owned.Add(lights);
                go.AddComponent<MeshFilter>().sharedMesh = lights;
                draw = go.AddComponent<MeshRenderer>();
                var paint = new Material(Shader.Find("Sprites/Default")) { name = "Small lights" };
                places.owned.Add(paint);
                draw.sharedMaterial = paint;
                draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.receiveShadows = false;
                draw.forceRenderingOff = true;
                places.below.Add(draw);
            }

            internal static bool Known => NativeCabaretClient.Implements("moon_threads");
            static int[] Told(string key) => CabaretNetwork.Room?.CustomProperties[key] as int[];

            void Forget()
            {
                heard = false;
                threadsSeen = lightsSeen = hungFrom = null;
                bell = 0; bellAt = 0;
                for (int i = 0; i < told.Length; i++) { told[i] = 0; age[i] = -1; }
                if (hung.Count > 0) { hung.Clear(); lights.Clear(); }
            }

            /// Once a frame while somebody is in the abyss: what the world says now, and what is new in it.
            internal void Read(Vector3 eye)
            {
                var list = Known ? Told(ThreadsKey) : null;
                awake = list != null && list.Length >= told.Length;
                Wheel = 0;
                if (epoch != NativeCabaretClient.Epoch || !awake && heard)
                {
                    epoch = NativeCabaretClient.Epoch;
                    Forget();
                }
                if (!awake) return;
                int now = WinterNight.Clock;
                bool fresh = !ReferenceEquals(list, threadsSeen);
                threadsSeen = list;
                for (int i = 0; i < told.Length; i++)
                {
                    age[i] = list[i] == 0 ? -1 : Mathf.Max(0, unchecked(now - list[i]) * .001f);
                    // Refreshes and a new guest's first snapshot arrive silently.
                    bool lit = fresh && heard && list[i] != 0 && told[i] == 0 && age[i] < 3;
                    told[i] = list[i];
                    if (lit && i < 24) Sound(i);
                }
                heard = true;
                float finale = age[24];
                Wheel = finale < 0 ? 0 : Ease(finale, 1.5f, 8) * Ease(finale, FinaleTime, FinaleTime - 8);
                Bells(finale);
                var marks = Told(LightsKey);
                if (marks != null && !ReferenceEquals(marks, lightsSeen) && eye.y < IslandsAt.y + 16) { lightsSeen = marks; if (!Same(marks)) Hang(marks); }
            }

            // ---- sounds: a scale of five notes round the ring, so any order of islands is a tune
            static readonly float[] Scale = { .5f, .5625f, .625f, .75f, .8333f, 1, 1.125f, 1.25f };
            void Sound(int i)
            {
                int isle = i % 8;
                var at = IslandsAt + new Vector3(ThreadAt[isle].x, i < 8 ? .5f : i < 16 ? 7 : 3.8f, ThreadAt[isle].y);
                if (i < 16) room.libraryAcoustics?.Note(at, Scale[isle], .075f, false);
                else { room.libraryAcoustics?.Note(at, Scale[isle], .19f, false); room.libraryAcoustics?.Note(at, Scale[isle] * 1.5f, .1f, false); }
            }
            static readonly int[] Peal = { 0, 3, 5, 7, 4, 2, 5, 3, 0, 2, 4, 5, 7, 5, 3, 0 };
            void Bells(float finale)
            {
                if (finale < 0) { bell = 0; bellAt = 0; return; }
                // Whoever comes in the middle of it hears it from there on.
                while (bell < Peal.Length && bellAt + .6f < finale - 1.4f) { bell++; bellAt += Step(bell); }
                if (bell >= Peal.Length || finale < bellAt + 1.4f) return;
                var at = IslandsAt + new Vector3(0, 3.7f, 11.6f);
                room.libraryAcoustics?.Note(at, Scale[Peal[bell]] * 1.5f, .3f, true);
                if (bell % 4 == 0) room.libraryAcoustics?.Note(at, .75f, .24f, true);
                bell++;
                bellAt += Step(bell);
            }
            static float Step(int i) => i % 4 == 0 ? 2.1f : 1.05f;

            // ---- the tree
            static readonly float[] Bough = { .546f, .477f, .405f, .329f, .25f, .169f };
            static readonly int[] OnBough = { 60, 53, 45, 36, 28, 18 };
            /// A place on the tree's branches, from the islands' middle. The tree hangs: its top is down.
            static Vector3 Branch(int spot)
            {
                int tier = 0;
                while (tier < 5 && spot >= OnBough[tier]) spot -= OnBough[tier++];
                float a = 2 * Mathf.PI * (spot + .37f * tier) / OnBough[tier], wave = Mathf.Sin(spot * 2.4f + tier);
                float r = (Bough[tier] * (.88f + .05f * wave) + .03f) * 1.86f;
                float h = (.437f + tier * .239f + .125f + .045f * Mathf.Sin(spot * 1.9f) - .065f) * 1.86f;
                return TreeFoot + new Vector3(r * Mathf.Sin(a), -h, r * Mathf.Cos(a));
            }
            internal static Color Tint(int index)
            {
                var palette = MetaManager.instance ? MetaManager.instance.colors : null;
                var semi = palette != null && index < palette.Count ? palette[index] : null;
                Color c = semi ? semi.color : new Color(1, .8f, .5f);
                // A light: as bright as lights are, the hue left as it is. A black robot's is a warm white.
                float most = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                c = most < .12f ? new Color(1, .9f, .74f) : c / most;
                c = Color.Lerp(c, Color.white, .2f);
                c.a = 1;
                return c;
            }
            void Hang(int[] marks)
            {
                hungFrom = marks;
                hung.Clear();
                var v = new List<Vector3>(marks.Length * 6); var paint = new List<Color32>(marks.Length * 6); var t = new List<int>(marks.Length * 24);
                foreach (int mark in marks)
                {
                    int spot = mark >> 8;
                    if (spot < 0 || spot >= 240) continue;
                    var at = Branch(spot);
                    var tint = Tint(mark & 255);
                    hung.Add((at, tint, spot));
                    int n = v.Count;
                    const float r = .036f;
                    v.Add(at + Vector3.up*r*1.35f); v.Add(at + Vector3.down*r*1.35f);
                    v.Add(at + Vector3.right*r); v.Add(at + Vector3.forward*r); v.Add(at + Vector3.left*r); v.Add(at + Vector3.back*r);
                    Color32 core = Color.Lerp(tint, Color.white, .55f), rim = tint;
                    paint.Add(core); paint.Add(core);
                    for (int i = 0; i < 4; i++) paint.Add(rim);
                    for (int i = 0; i < 4; i++)
                    {
                        int a = n + 2 + i, b = n + 2 + (i + 1) % 4;
                        t.Add(n); t.Add(a); t.Add(b); t.Add(n + 1); t.Add(b); t.Add(a);
                    }
                }
                lights.Clear();
                lights.SetVertices(v); lights.SetColors(paint); lights.SetTriangles(t, 0);
            }

            // Every whole state brings the list anew, nearly always the same one.
            int[] hungFrom;
            bool Same(int[] marks)
            {
                if (hungFrom == null || hungFrom.Length != marks.Length) return false;
                for (int i = 0; i < marks.Length; i++) if (hungFrom[i] != marks[i]) return false;
                return true;
            }

            int Mine => (int?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["moon_light"] ?? -1;

            /// The one thing here that is done by hand: a light of one's own on the tree.
            internal bool Touch(Vector3 body, Transform eye, bool pressed, KeyCode key, out string hint)
            {
                hint = "";
                if (!Known || !room.inLibrary) return false;
                var q = body - IslandsAt - MoonDoor.Local - TreeFoot;
                if (Mathf.Abs(q.y) > 2.4f || new Vector2(q.x, q.z).magnitude > 2.5f || Mine >= 0) return false;
                var middle = room.doorFrame.TransformPoint(IslandsAt + TreeFoot + Vector3.down * 1.5f);
                if (Vector3.Dot(eye.forward, (middle - eye.position).normalized) < .6f) return false;
                hint = key + L.T("   Оставить огонёк");
                if (pressed) NativeCabaretClient.TouchTree();
                return true;
            }

            // ---- light: into the mesh the library's lamps already draw
            static readonly Color Ice = new(.34f,.84f,1f), Pearl = new(1f,.92f,.66f), Violet = new(.7f,.49f,1f);
            static Color Hue(int isle) => isle % 3 == 0 ? Ice : isle % 3 == 1 ? Pearl : Violet;

            // A single seal sends a little falling star towards its missing
            // partner. Gravity follows the lit side, even on the ceiling.
            static void CallAcross(LibraryLight pen, Vector3 foot, Color hue, bool below, float lit)
            {
                float strength = Ease(lit, .15f, 1.1f) * Ease(lit, 240, 232);
                if (strength < .01f) return;
                var from = below ? foot : foot + Vector3.up * CeilingOver;
                var across = (below ? Vector3.up : Vector3.down) * CeilingOver;
                float beat = Mathf.Repeat(lit, 4.8f);
                for (int i = 0; i < 3; i++)
                {
                    float u = (beat - .14f * i) / 3.2f;
                    if (u <= 0 || u >= 1) continue;
                    float fall = Mathf.SmoothStep(0, 1, u);
                    float light = Mathf.Sin(u * Mathf.PI) * strength;
                    var at = from + across * fall;
                    pen.Glow(at, .23f - i * .045f, i == 0 ? Pearl : hue, light * (.95f - i * .25f), i == 0);
                }
                float reply = Ease(beat, 2.2f, 3.2f) * Ease(beat, 4.7f, 3.2f);
                var seal = from + across * .994f;
                pen.Flat(seal, .86f + .26f * reply, hue, strength * (.14f + .31f * reply), 0, 0);
                pen.Glow(seal - across * .06f, .25f, Pearl, strength * reply * .86f, true);
            }

            internal void Shine(LibraryLight pen, Vector3 eye, float time)
            {
                if (!awake || eye.y > IslandsAt.y + 24) return;
                float finale = age[24], glory = Wheel;
                for (int i = 0; i < 8; i++)
                {
                    var foot = IslandsAt + new Vector3(ThreadAt[i].x, 0, ThreadAt[i].y);
                    float breath = .5f + .5f * Mathf.Sin(time * .9f + i);
                    var hue = Hue(i);
                    for (int side = 0; side < 2; side++)
                    {
                        float lit = age[side * 8 + i], on = lit < 0 ? 0 : Ease(lit, 0, .9f);
                        var seal = foot + Vector3.up * (side == 0 ? .03f : CeilingOver - .03f);
                        pen.Flat(seal, .62f + .16f * on, hue, .1f + .05f * breath + .3f * on, 0, 0);
                        pen.Flat(seal, .5f + .1f * on, Pearl, .13f + .06f * breath + .42f * on, 2, time * (side == 0 ? 9 : -9));
                    }
                    float up = age[16 + i];
                    if (up < 0)
                    {
                        bool below = age[i] >= 0;
                        if (below != (age[i + 8] >= 0))
                            CallAcross(pen, foot, hue, below, below ? age[i] : age[i + 8]);
                        continue;
                    }
                    // It grows from both ends and meets in the middle; at the last it thins away.
                    float grown = Ease(up, .1f, 1.7f), left = finale >= 0 ? Ease(finale, FinaleTime, FinaleTime - 5) : Ease(up, ThreadKeep, ThreadKeep - 9);
                    pen.Thread(foot, CeilingOver, grown, hue, (.62f + .1f * breath + .28f * glory) * left, i, time);
                    if (up > 1 && up < 2.7f)
                    {
                        float pulse = Ease(up, 1, 1.7f) * Ease(up, 2.7f, 1.7f);
                        var join = foot + Vector3.up * (CeilingOver * .5f);
                        pen.Glow(join, .78f * pulse, hue, .55f * pulse, false);
                        pen.Glow(join, .43f * pulse, Pearl, .94f * pulse, true);
                    }
                }
                if (glory > .003f) { Wreath(pen, time, finale, glory); Snow(pen, eye, time, glory); }
                if ((eye - IslandsAt - TreeFoot).sqrMagnitude > 17*17) return;
                int mine = Mine;
                foreach (var (at, tint, spot) in hung)
                {
                    float slow = .8f + .2f * Mathf.Sin(time * .7f + spot * 1.7f);
                    pen.Glow(IslandsAt + at, spot == mine ? .3f : .21f, tint, .72f * slow, false);
                    pen.Glow(IslandsAt + at, .06f, Color.white, .5f * slow, false);
                    if (spot == mine) pen.Glow(IslandsAt + at, .17f + .02f * slow, Pearl, .55f * slow, true);
                }
            }

            // From thread to thread, half-way up, a wreath closes round the whole ring, and a slow light goes about it.
            static void Wreath(LibraryLight pen, float time, float finale, float glory)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 a = new(ThreadAt[i].x, CeilingOver * .5f, ThreadAt[i].y), b = new(ThreadAt[(i + 1) % 8].x, CeilingOver * .5f, ThreadAt[(i + 1) % 8].y);
                    // One arc after another, over the first seconds.
                    float drawn = Ease(finale, 1.5f + i * .7f, 3.4f + i * .7f);
                    if (drawn <= 0) continue;
                    const int steps = 8;
                    Vector3 At(float t) => IslandsAt + Vector3.Lerp(a, b, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .9f * Mathf.Sin(time * .4f + i * Mathf.PI));
                    for (int k = 0; k < steps; k++)
                    {
                        float t0 = k * drawn / steps, t1 = (k + 1) * drawn / steps, round = (i + t0) / 8;
                        float wave = Mathf.Pow(.5f + .5f * Mathf.Cos(2 * Mathf.PI * (round * 2 - time * .05f)), 4);
                        pen.Ribbon(At(t0), At(t1), .3f, Hue(i), (.3f + .3f * wave) * glory);
                        pen.Ribbon(At(t0), At(t1), .07f, Pearl, (.45f + .5f * wave) * glory);
                    }
                }
            }

            // The snow leaves the town's streets' sky and falls home: up, for whoever stands on the islands.
            static void Snow(LibraryLight pen, Vector3 eye, float time, float glory)
            {
                const int flakes = 460;
                var middle = eye - IslandsAt;
                for (int i = 0; i < flakes; i++)
                {
                    float a = i * .754878f, b = i * .569840f, speed = .55f + .3f * Mathf.Repeat(i * .3819f, 1);
                    float h = Mathf.Repeat(i * .618034f + time * speed / 10.5f, 1);
                    // A box of flakes that goes along with the viewer; each keeps its own place in the world.
                    float x = middle.x + Mathf.Repeat(a * 19 - middle.x + 9.5f, 19) - 9.5f, z = middle.z + Mathf.Repeat(b * 19 - middle.z + 9.5f, 19) - 9.5f;
                    var p = IslandsAt + new Vector3(x + .22f * Mathf.Sin(time * .8f + i), -2.6f + h * 10.2f, z + .22f * Mathf.Cos(time * .7f + i * 1.3f));
                    float fade = Mathf.Min(1, Mathf.Min(h, 1 - h) * 9) * Ease(new Vector2(x - middle.x, z - middle.z).magnitude, 9.4f, 7);
                    pen.Glow(p, .062f + .05f * Mathf.Repeat(i * .27f, 1), Color.white, fade * glory, i % 9 == 0);
                }
            }
        }
    }
}
