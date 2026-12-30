using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The hall of ice at the end of the road. Twelve stars lie in its floor. Two guests on two of them, and a line of light
        // joins them; seven lines are a figure, and it goes up into the sky over the estate and stays there for the evening.
        sealed partial class Road
        {
            const int Lines = 7, StoodRow = 7, FirstLine = 8;
            static readonly Vector3 SkyAt = new(-64, 92, 34);
            const float SkySize = 6.6f;
            Material ice, deep, starLight, skyStars, skyLines;
            Mesh starMesh, drawMesh, skyStarMesh, skyLineMesh;
            Transform sky, hangs;
            int[] figureDrawn;
            int stoodBefore, linesBefore = -1, ownLast = -1, answered;
            float iceGlow = .5f;
            readonly float[] warm = new float[12], bloom = new float[Lines], drawnAt = new float[Lines];
            readonly HighRoadArt.Form pen = new();
            static float Finale => Since(5);
            static int[] FigureRow => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.high.figure"] as int[];
            const float Hangs = 7.35f;

            IEnumerator BuildHall()
            {
                ice = Paint("HighIce", "Hall of ice", 2995); deep = Paint("HighDeep", "Floor of the hall", 2990); var middle = (Vector3)Plan.Pads[1];
                upper.Add(Put("Hall of ice", root, Take(art.Hall), ice)); yield return null;
                var floor = Put("Floor of the hall", root, Take(art.Floor), deep); floor.transform.localPosition = middle + Vector3.up * .012f; upper.Add(floor);
                var star = Put("Star of the hall", root, Take(art.Star), ice); hangs = star.transform; hangs.localPosition = middle + Vector3.up * Hangs; upper.Add(star); yield return null;
                starMesh = new Mesh { name = "Lights of the hall" }; starMesh.MarkDynamic(); made.Add(starMesh); starLight = Paint("HighGlow", "Lights of the hall", 3035, false); Put("Lights of the hall", root, starMesh, starLight);
                drawMesh = new Mesh { name = "Drawing with light" }; drawMesh.MarkDynamic(); made.Add(drawMesh); Put("Drawing with light", root, drawMesh, drawPaint);
                ResetStars();
            }

            void ResetStars()
            {
                linesBefore = ownLast = ownNow = -1;
                stoodBefore = answered = 0;
                rose = false;
                for (int i = 0; i < Lines; i++) drawnAt[i] = -99;
                System.Array.Clear(bloom, 0, bloom.Length);
                System.Array.Clear(warm, 0, warm.Length);
            }

            static Color Robot(int index)
            {
                var palette = MetaManager.instance ? MetaManager.instance.colors : null;
                var c = palette != null && index < palette.Count && palette[index] ? palette[index].color : Color.white;
                Color.RGBToHSV(c, out float h, out float s, out _); return Color.HSVToRGB(h, Mathf.Min(s, .62f), 1);
            }
            Vector3 StarAt(int k) => (Vector3)Plan.Pads[1] + new Vector3(Plan.Stars[k].x, .035f, Plan.Stars[k].y);

            void Observe()
            {
                if (!starMesh) return;
                var row = Row; int stood = Stamp(StoodRow); float t = Time.time, dt = Mathf.Min(Time.unscaledDeltaTime, .1f), up = Finale;
                int lines = row == null ? 0 : Mathf.Clamp(row.Length - FirstLine, 0, Lines);
                bool shown = Inside && !Shut && (Local(PlayerController.instance.rb.position) - (Vector3)Plan.Pads[1]).sqrMagnitude < 60 * 60;
                bool initial = linesBefore < 0;
                if (initial) stoodBefore = stood;
                if (shown && stood != stoodBefore)
                    for (int k = 0; k < 12; k++) if ((stood & ~stoodBefore & (1 << k)) != 0) StarNote(CabaretPlugin.Origin + StarAt(k), k);
                stoodBefore = stood;
                answered &= stood;
                if (lines != linesBefore)
                {
                    if (lines < linesBefore) { ownLast = ownNow = -1; answered = 0; }
                    // Two pairs may finish a tenth of a second apart. Keep both strokes
                    // moving, but never replay a room's previous links to a new arrival.
                    if (!initial && lines > linesBefore)
                    {
                        float since = Since(4);
                        for (int i = linesBefore; i < lines; i++)
                        {
                            drawnAt[i] = Time.unscaledTime - since;
                            int link = row[FirstLine + i];
                            answered |= stood & ((1 << (link >> 16 & 15)) | (1 << (link >> 8 & 15)));
                        }
                        if (shown && since < 1.1f) LineSound(lines);
                    }
                    linesBefore = lines;
                }
                iceGlow = Mathf.MoveTowards(iceGlow, .42f + .06f * lines + (up < 30 ? .45f : 0) + .05f * Mathf.Sin(t * .7f), dt * .5f);
                foreach (var m in new[] { ice, deep }) if (m && m.HasProperty("_Glow")) { m.SetFloat("_Glow", iceGlow); m.SetFloat(ShowId, within); }
                if (hangs) { hangs.localRotation = Quaternion.Euler(0, t * 5 % 360, 0); hangs.localScale = Vector3.one * (1 + .03f * Mathf.Sin(t * .8f)); }
                pen.Clear(); Begin();
                if (within > .02f || called > 0) Way();
                if (within > .3f) { Halo(); Dust(); }
                if (shown) { Drawn(row, stood, lines, up, dt, t); }
                if (up < 1 && !rose) { rose = true; if (shown) RiseSound(); } else if (up > 3) rose = false;
                if (up > 0 && up < 9 && row != null && shown)
                {
                    // A star can rise through the guest standing on it. Fade each part of
                    // the trail close to the eye and limit its apparent size as it passes.
                    var camera = Camera.main;
                    var eye = Local(camera ? camera.transform.position : PlayerController.instance.rb.position);
                    for (int k = 0; k < 12; k++)
                    {
                        if (!PartOf(row, k)) continue;
                        float u = Mathf.Clamp01((up - .4f - k * .12f) / 6.5f);
                        u = u * u * (3 - 2 * u);
                        if (u <= 0 || u >= 1) continue;
                        var from = StarAt(k); var to = SkyAt + SkyWay(k); var mid = from + Vector3.up * 34;
                        for (int q = 0; q < 12; q++)
                        {
                            float z = u - q * .010f;
                            if (z <= 0) break;
                            float l = 1 - q / 12f;
                            var w = Vector3.Lerp(Vector3.Lerp(from, mid, z), Vector3.Lerp(mid, to, z), z);
                            float distance = Vector3.Distance(w, eye);
                            if (distance <= .8f) continue;
                            float fade = Mathf.SmoothStep(0, 1, (distance - .8f) / 2.2f);
                            float size = Mathf.Lerp(.9f, 7.0f, z) * (.35f + .65f * l);
                            Glow(w, Mathf.Min(size, distance * .19f), new Color(1, .9f, .66f) * (1.5f * l * l * fade), q == 0 ? 1 : 0);
                        }
                    }
                }
                End(starMesh); pen.Into(drawMesh); drawMesh.bounds = new Bounds(new Vector3(0, 20, -20), Vector3.one * 300);
            }
            static bool PartOf(int[] row, int k) { for (int i = FirstLine; i < row.Length; i++) if ((row[i] >> 16 & 15) == k || (row[i] >> 8 & 15) == k) return true; return false; }

            // What lies in the floor: a cut star at each of the twelve places, the lines between them, dots that lead from whoever stands
            // on one to where the next may be, and in the middle a snow crystal with an arm for every line.
            void Drawn(int[] row, int stood, int lines, float up, float dt, float t)
            {
                var middle = (Vector3)Plan.Pads[1]; bool open = lines < Lines && up > 90;
                int own = -1; var me = Local(PlayerController.instance.rb.position) - middle; if (Mathf.Abs(me.y) < 2.5f) for (int k = 0; k < 12; k++) if ((Plan.Stars[k] - new Vector2(me.x, me.z)).sqrMagnitude < .64f) own = k;
                for (int k = 0; k < 12; k++)
                {
                    bool on = (stood >> k & 1) != 0; warm[k] = Mathf.MoveTowards(warm[k], on ? 1 : 0, dt * 1.6f); var c = Color.Lerp(new Color(.42f, .86f, 1), new Color(1, .80f, .46f), warm[k]) * (up < 30 ? 1.5f : 1.05f); c.a = warm[k];
                    HighRoadArt.Mark(pen, StarAt(k), Vector3.right, Vector3.forward, .92f, c, 1, k);
                    // A few sparks go round whoever stands on it, low, past their feet and not over them.
                    if (warm[k] > 0) for (int i = 0; i < 5; i++) { float a = i * 1.2566f + t * .9f, h = Mathf.Repeat(t * .35f + i * .2f, 1); Glow(StarAt(k) + new Vector3(.78f * Mathf.Sin(a), .05f + .75f * h, .78f * Mathf.Cos(a)), .07f, new Color(1, .84f, .55f) * (1.6f * warm[k] * (1 - h)), 1); }
                    // The same stars hang in the vault, small.
                    var high = Plan.Stars[k]; float far = new Vector2(high.x, high.y).magnitude; Glow(middle + new Vector3(high.x * .80f, 7.6f - .34f * far, high.y * .80f), .16f + .12f * warm[k], c * .75f, 1);
                }
                bool Joined(int a, int b) { for (int i = 0; i < lines; i++) { int l = row[FirstLine + i], p = l >> 16 & 15, q = l >> 8 & 15; if (p == a && q == b || p == b && q == a) return true; } return false; }
                void Line(int a, int b, Color tint, float kind, float half, float part = 1)
                {
                    var p = StarAt(a); var q = StarAt(b); var d = (q - p).normalized; p += d * .84f; q -= d * .84f; var across = new Vector3(d.z, 0, -d.x);
                    if (part >= 1) { HighRoadArt.Line(pen, p, q, across, half, tint, kind); return; }
                    var m = (p + q) / 2; HighRoadArt.Line(pen, p, Vector3.Lerp(p, m, part), across, half, tint, kind); HighRoadArt.Line(pen, q, Vector3.Lerp(q, m, part), across, half, tint, kind);
                }
                for (int i = 0; i < lines; i++)
                {
                    int l = row[FirstLine + i], a = l >> 16 & 15, b = l >> 8 & 15;
                    var tint = Robot(l & 255) * (up < 30 ? 1.35f : 1.05f); tint.a = 1;
                    float age = Time.unscaledTime - drawnAt[i], grown = Mathf.SmoothStep(0, 1, age / 1.1f);
                    Line(a, b, tint, 0, .30f, Mathf.Max(.02f, grown));
                    if (age < 1.55f) Meeting(a, b, tint, age, grown);
                }
                if (open)
                {
                    // Each guest earns one line per stay. Quiet the dots on a
                    // newly joined pair until their feet lift from the stars.
                    int waiting = stood & ~answered;
                    int others = 0; for (int k = 0; k < 12; k++) if ((waiting >> k & 1) != 0) for (int j = k + 1; j < 12; j++) if ((waiting >> j & 1) != 0 && !Joined(k, j) && others < 4) { others++; Line(k, j, new Color(1, .86f, .55f, 1) * 1.1f, 2, .22f); }
                    if (own >= 0)
                    {
                        // Alone: a line comes slowly from the star one was on before. With nobody else on a star, dots lead on to the nearest three.
                        if (others == 0 && (answered & (1 << own)) == 0 && ownLast >= 0 && ownLast != own && !Joined(own, ownLast)) Line(ownLast, own, new Color(1, .86f, .55f, 1) * 1.1f, 2, .22f);
                        else if (others == 0) for (int n = 0, done = -1; n < 3; n++) { int best = -1; float most = 99; for (int j = 0; j < 12; j++) { if (j == own || (done >= 0 && (done >> j & 1) != 0) || Joined(own, j)) continue; float d = (Plan.Stars[j] - Plan.Stars[own]).magnitude; if (d < most) { most = d; best = j; } } if (best < 0) break; done = (done < 0 ? 0 : done) | 1 << best; Line(own, best, new Color(.42f, .88f, 1, .6f), 2, .20f); }
                        if (warm[own] >= 1) ownNow = own;
                    }
                    else if (ownNow >= 0) { ownLast = ownNow; ownNow = -1; }
                }
                for (int n = 0; n < Lines; n++) { bloom[n] = Mathf.MoveTowards(bloom[n], n < lines ? 1 : 0, dt * .8f); var c = n < lines ? Color.Lerp(Robot(row[FirstLine + n] & 255), new Color(.55f, .88f, 1), .35f) : new Color(.40f, .80f, 1); c *= up < 30 ? 1.2f : 1; c.a = bloom[n]; HighRoadArt.Petal(pen, middle + Vector3.up * .028f, n, c); }
            }
            int ownNow = -1;

            // Two low sparks run along the new cut in the ice. One small
            // star opens at the join, in the colour of the finished line.
            void Meeting(int a, int b, Color tint, float age, float grown)
            {
                var p = StarAt(a); var q = StarAt(b);
                var along = (q - p).normalized * .84f;
                var mid = (p + q) * .5f + Vector3.up * .12f;
                var pearl = Color.Lerp(tint, new Color(1, .9f, .66f), .56f);
                float run = Mathf.Sin(grown * Mathf.PI);
                if (run > .01f)
                {
                    var rise = Vector3.up * (.08f + .12f * run);
                    Glow(Vector3.Lerp(p + along + rise, mid, grown), .22f, pearl * (1.5f * run), 1);
                    Glow(Vector3.Lerp(q - along + rise, mid, grown), .22f, pearl * (1.5f * run), 1);
                }
                float shine = Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .78f) / .77f));
                if (shine <= .01f) return;
                Glow(mid, .52f * shine, tint * (.7f * shine), 0);
                Glow(mid, .28f * shine, pearl * (1.8f * shine), 1);
            }

            // The gap: a string of sparks shows the leap before it is taken, and a bright line where each floor ends.
            Vector3[] leaps, lips;
            void Way()
            {
                var eye = Camera.main ? Local(Camera.main.transform.position) : Vector3.zero; float t = Time.time;
                if (leaps == null)
                {
                    var s = Plan.Samples; var small = (Vector3)Plan.Pads[2]; int g = System.Array.FindIndex(s, q => q.w == 0); var a = (Vector3)s[g - 1]; var b = (Vector3)s[g + 1]; var list = new List<Vector3>();
                    foreach (var (p, q) in new[] { (a, small + (a - small).normalized * .5f), (small + (b - small).normalized * .5f, b) }) for (int i = 0; i <= 7; i++) { float u = i / 7f; list.Add(Vector3.Lerp(p, q, u) + Vector3.up * (.25f + 3.0f * u * (1 - u))); }
                    leaps = list.ToArray(); var ra = HighRoadArt.Side(s, g - 1) * s[g - 1].w * .86f; var rb = HighRoadArt.Side(s, g + 1) * s[g + 1].w * .86f; lips = new[] { a - ra, a + ra, b - rb, b + rb };
                }
                float near = within * Mathf.Clamp01((44 - (eye - leaps[8]).magnitude) / 14);
                if (near > 0)
                {
                    for (int i = 0; i < leaps.Length; i++) { float run = Mathf.Pow(.5f + .5f * Mathf.Sin(t * 2.4f - i * .55f), 3); Glow(leaps[i], .09f + .07f * run, new Color(1, .86f, .52f) * (near * (.45f + 1.0f * run)), 1); }
                    for (int i = 0; i < 4; i += 2) { var d = (lips[i + 1] - lips[i]).normalized; HighRoadArt.Line(pen, lips[i] - d * .2f + Vector3.up * .02f, lips[i + 1] + d * .2f + Vector3.up * .02f, new Vector3(d.z, 0, -d.x), .24f, new Color(1, .88f, .60f, 1) * near, 0); }
                }
                // While its foot comes down and until somebody has gone up, a thin breath of light stands over it: seen over the trees.
                float beam = called > 0 ? called * show * Mathf.Clamp01(1.6f - lift * 1.2f) * (Inside ? 0 : 1) * Mathf.Clamp01(((eye - (Vector3)Plan.Samples[0]).magnitude - 2.5f) / 5) : 0;
                if (beam > 0)
                {
                    var foot = (Vector3)Plan.Samples[0]; var look = foot - eye; look.y = 0; var across = Vector3.Cross(Vector3.up, look.normalized); float[] h = { -.1f, 3.5f, 11, 24 }, a = { .75f, .60f, .25f, 0 }; int k = pen.V.Count;
                    for (int i = 0; i < 4; i++) foreach (int e in new[] { -1, 1 }) pen.Add(foot + Vector3.up * h[i] + across * (e * (1.5f + .05f * h[i])), Vector3.up, new Color(.30f, .95f, .80f, a[i] * beam), new Vector2(e, h[i]), new Vector2(4, 3));
                    for (int i = 0; i < 3; i++) pen.Quad(k + 2 * i, k + 2 * i + 2, k + 2 * i + 1, k + 2 * i + 3);
                    for (int i = 0; i < 16; i++) { float p = Mathf.Repeat(i * .37f + t * .10f, 1), q = i * 2.4f + t * .3f; Glow(foot + new Vector3(1.15f * Mathf.Sin(q), 6.5f * p, 1.15f * Mathf.Cos(q)), .06f + .03f * (i % 3), new Color(.60f, 1, .88f) * (1.3f * beam * Mathf.Sin(p * Mathf.PI)), 1); }
                }
            }

            void Halo()
            {
                var middle = (Vector3)Plan.Pads[1]; float t = Time.time, soft = .85f + .15f * Mathf.Sin(t * .6f), gate = HighRoadArt.Gate(Plan.Samples, Plan.Pads[1]);
                float near = Mathf.Clamp01(((Camera.main ? Local(Camera.main.transform.position) : middle) - middle).magnitude / 14 - .75f);
                Glow(middle + Vector3.up * 3.4f, 15, new Color(.16f, .50f, .62f) * (.42f * soft * near * within), 0);
                // A small warm light at the foot of every column.
                for (int i = 0; i < HighRoadArt.Bays; i++) { float a = gate + (i + .5f) * 2 * Mathf.PI / HighRoadArt.Bays; Glow(middle + new Vector3(7.95f * Mathf.Sin(a), .42f, 7.95f * Mathf.Cos(a)), .62f, new Color(1, .68f, .34f) * (.62f * within * (.88f + .12f * Mathf.Sin(t * 1.7f + i * 1.7f))), 0); }
                Glow(middle + Vector3.up * Hangs, 2.3f, new Color(1, .90f, .66f) * (.62f * soft * within), 1);
            }

            // ---- the evening's figure over the estate: two draws, there for everybody, whether or not the road is built
            // (Square to whoever stands in the middle of the estate.)
            static readonly Vector3 SkyRight = Vector3.Cross(Vector3.up, SkyAt.normalized).normalized, SkyUp = Vector3.Cross(SkyAt.normalized, SkyRight);
            Vector3 SkyWay(int k) => (SkyRight * Plan.Stars[k].x + SkyUp * Plan.Stars[k].y) * SkySize;
            void Figure()
            {
                var f = Plan == null ? null : FigureRow;
                float up = Finale;
                // While the stars are still on their way, the sky waits for them.
                if (f == null || f.Length == 0)
                {
                    if (figureDrawn != null) ClearFigure();
                }
                else if (up >= 7.2f && !f.AsSpan().SequenceEqual(figureDrawn))
                {
                    // NativeCabaretClient.ApplyProperties replaces each array with a fresh snapshot.
                    figureDrawn = f;
                    DrawFigure(f);
                }
                if (!sky) return;
                float born = Mathf.Clamp01(up == float.PositiveInfinity ? 1 : (up - 7.2f) / 2.5f), beat = .82f + .18f * Mathf.Sin(Time.time * .5f), feast = up < 60 ? 1 + .8f * Mathf.SmoothStep(1, 0, (up - 24) / 30) : 1;
                if (skyStars && skyStars.HasProperty(ShowId)) skyStars.SetFloat(ShowId, born * Mathf.Min(feast, 1.7f));
                if (skyLines && skyLines.HasProperty(ShowId)) skyLines.SetFloat(ShowId, .90f * born * beat * Mathf.Min(feast, 1.6f));
            }
            void DrawFigure(int[] f)
            {
                ClearFigureMeshes();
                if (!sky)
                {
                    sky = new GameObject("Evening figure").transform; sky.SetParent(room.transform, false); sky.localPosition = SkyAt;
                    var shader = FestiveShaders.Find("StarlightCabaret/HighGlow", Shader.Find("Sprites/Default"));
                    skyStars = new Material(shader) { name = "Evening figure", renderQueue = 2900 }; skyLines = new Material(FestiveShaders.Find("StarlightCabaret/HighThread", Shader.Find("Sprites/Default"))) { name = "Evening figure lines", renderQueue = 2899 }; if (skyLines.HasProperty("_Size")) skyLines.SetFloat("_Size", SkySize);
                    skyStarMesh = new Mesh { name = "Evening figure" }; skyLineMesh = new Mesh { name = "Evening figure lines" };
                    Put("Evening figure stars", sky, skyStarMesh, skyStars); Put("Evening figure lines", sky, skyLineMesh, skyLines);
                }
                var form = new HighRoadArt.Form(); var stars = new Dictionary<int, int>(); var tint = new Dictionary<int, Color>(); var random = new System.Random(f[0] ^ f.Length * 977); float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                // First a pale breath along every line, wide enough to run together: there is somebody in it, for whoever looks long enough.
                for (int pass = 0; pass < 2; pass++) foreach (int l in f)
                {
                    int a = l >> 16 & 15, b = l >> 8 & 15; var col = Robot(l & 255); if (pass == 0) { stars[a] = stars.TryGetValue(a, out int m) ? m + 1 : 1; stars[b] = stars.TryGetValue(b, out m) ? m + 1 : 1; tint[a] = tint[b] = col; }
                    var p = SkyWay(a); var q = SkyWay(b); var d = (q - p).normalized; var across = Vector3.Cross(d, SkyAt.normalized).normalized;
                    if (pass == 1) { var c = Color.Lerp(col, new Color(.42f, .84f, 1), .55f); c.a = 1; HighRoadArt.Line(form, p + d * 1.5f, q - d * 1.5f, across, 2.6f, c, 0); continue; }
                    int k = form.V.Count; float lengthy = (q - p).magnitude; var pale = Color.Lerp(col, new Color(.20f, .60f, .85f), .65f) * .70f;
                    foreach (var (u, a2) in new[] { (-.22f, 0f), (.12f, .8f), (.5f, 1f), (.88f, .8f), (1.22f, 0f) }) foreach (int e in new[] { -1, 1 }) { var c = pale; c.a = a2; form.Add(Vector3.LerpUnclamped(p, q, u) + across * (e * 13), Vector3.up, c, new Vector2(e, u * lengthy), new Vector2(4, a)); }
                    for (int i = 0; i < 4; i++) form.Quad(k + 2 * i, k + 2 * i + 2, k + 2 * i + 1, k + 2 * i + 3);
                }
                form.Into(skyLineMesh);
                Begin();
                // The more lines meet in a star, the greater it is; and small ones that were always there, near them.
                foreach (var (k, n) in stars) { var c = Color.Lerp(Color.white, tint[k], .42f); Glow(SkyWay(k), 4.4f + 1.9f * Mathf.Min(n, 4), c * (1.0f + .18f * n), 1); Glow(SkyWay(k), 11 + 3 * Mathf.Min(n, 4), c * .30f, 0); }
                foreach (int l in f) for (int i = 0; i < 4; i++) { var p = Vector3.Lerp(SkyWay(l >> 16 & 15), SkyWay(l >> 8 & 15), R(.05f, .95f)) + SkyRight * R(-7, 7) + SkyUp * R(-7, 7); Glow(p, R(.7f, 1.5f), Color.Lerp(new Color(.75f, .86f, 1), new Color(1, .90f, .75f), R(0, 1)) * R(.5f, 1), .6f); }
                End(skyStarMesh);
                NightSky.Surge(1);
            }
            void ClearFigureMeshes() { if (skyStarMesh) skyStarMesh.Clear(); if (skyLineMesh) skyLineMesh.Clear(); }
            void ClearFigure()
            {
                figureDrawn = null; if (!sky) return;
                foreach (var o in new UnityEngine.Object[] { sky.gameObject, skyStars, skyLines, skyStarMesh, skyLineMesh }) if (o) Destroy(o);
                sky = null; skyStars = skyLines = null; skyStarMesh = skyLineMesh = null;
            }
            float surgeAt;
            bool rose;
            /// The aurora of the estate's own sky flares when the road may be let down: that is all the hint there is.
            void Sky()
            {
                if (Time.time < surgeAt) return; surgeAt = Time.time + .5f;
                if (!Shut && Flare > .05f) NightSky.Surge(.35f + .5f * Flare);
                if (Finale < 25) NightSky.Surge(1);
            }
            void ClearHall() { ice = deep = starLight = null; starMesh = drawMesh = null; hangs = null; ClearWalkers(); }
        }
    }
}
