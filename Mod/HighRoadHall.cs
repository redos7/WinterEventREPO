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
            Material ice, starLight, lineLight, skyStars, skyLines;
            Mesh starMesh, lineMesh, skyStarMesh, skyLineMesh;
            Transform sky;
            string drawn = "", figureDrawn = "";
            int stoodBefore, linesBefore = -1;
            float iceGlow = .5f;
            readonly float[] warm = new float[12];
            static float Finale => Since(5);
            static int[] FigureRow => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.high.figure"] as int[];

            IEnumerator BuildHall()
            {
                ice = Paint("HighIce", "Hall of ice", 2995);
                var pad = Plan.Pads[1]; var middle = (Vector3)pad;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
                void Tri(Vector3 a, Vector3 b, Vector3 d, Color ca, Color cb, Color cd) { var m = Vector3.Cross(b - a, d - a).normalized; int k = v.Count; v.Add(a); v.Add(b); v.Add(d); n.Add(m); n.Add(m); n.Add(m); c.Add(ca); c.Add(cb); c.Add(cd); t.Add(k); t.Add(k + 1); t.Add(k + 2); }
                Color Ice(float h, float s, float a) { var q = Color.HSVToRGB(h, s, 1); q.a = a; return q; }
                // A crystal: six sides, leaning a little, with a point; light at its foot.
                void Crystal(Vector3 foot, float r, float tall, Vector3 lean, float hue, float glow)
                {
                    var low = Ice(hue, .45f, glow); var high = Ice(hue + .08f, .25f, .05f); float point = r * 2.1f;
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 P(int k, float up, float w) { float a = k * Mathf.PI / 3 + foot.x; return foot + lean * up + new Vector3(Mathf.Sin(a) * r * w, up, Mathf.Cos(a) * r * w); }
                        var a0 = P(i, -.4f, 1); var b0 = P(i + 1, -.4f, 1); var a1 = P(i, tall, .78f); var b1 = P(i + 1, tall, .78f); var top = foot + lean * (tall + point) + Vector3.up * (tall + point);
                        Tri(a0, b0, a1, low, low, high); Tri(b0, b1, a1, low, high, high); Tri(a1, b1, top, high, high, Ice(hue, .1f, .55f));
                    }
                }
                float gate = Mathf.Atan2(Plan.Samples[^1].x - pad.x, Plan.Samples[^1].z - pad.z);
                var random = new System.Random(9);
                for (int i = 0; i < 26; i++)
                {
                    float a = gate + 2 * Mathf.PI * (i + .5f) / 26, off = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, gate * Mathf.Rad2Deg)); if (off < 24) continue;
                    float far = Mathf.Abs(off - 180), tall = (i % 3 == 0 ? 4.4f : i % 3 == 1 ? 1.6f : 2.7f) * (1 + .85f * Mathf.InverseLerp(120, 0, far)); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    // Low in front of the finest view, over the estate, so that it is never shut out.
                    if (Vector3.Dot(d, (new Vector3(0, 0, -10) - new Vector3(pad.x, 0, pad.z)).normalized) > .55f) tall = .5f + .25f * (i % 2);
                    Crystal(middle + d * (pad.w - .15f + .25f * (i % 2)), .30f + .16f * (i % 3 == 0 ? 1 : (float)random.NextDouble()), tall, d * .05f, .46f + .20f * (i % 4) / 4f, .95f);
                }
                yield return null;
                // Six thin arches meet over the middle: a dome one sees the stars through.
                for (int k = 0; k < 6; k++)
                {
                    float a = gate + Mathf.PI / 6 + k * Mathf.PI / 3; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var side = new Vector3(d.z, 0, -d.x);
                    for (int i = 0; i < 18; i++)
                    {
                        Vector3 At(int q, float w, float inner) { float u = Mathf.PI * .5f * q / 18; return middle + d * (Mathf.Cos(u) * (7.7f - inner)) + Vector3.up * (Mathf.Sin(u) * (6.6f - inner) - .1f) + side * w; }
                        float w0 = Mathf.Lerp(.17f, .05f, i / 18f), w1 = Mathf.Lerp(.17f, .05f, (i + 1) / 18f); var col = Ice(.47f + .2f * i / 18, .4f, .30f + .5f * i / 18);
                        foreach (var (p, q) in new[] { ((-1, 0f), (1, 0f)), ((1, 0f), (0, .26f)), ((0, .26f), (-1, 0f)) })
                        { var a0 = At(i, p.Item1 * w0, p.Item2); var b0 = At(i, q.Item1 * w0, q.Item2); var a1 = At(i + 1, p.Item1 * w1, p.Item2); var b1 = At(i + 1, q.Item1 * w1, q.Item2); Tri(a0, a1, b0, col, col, col); Tri(b0, a1, b1, col, col, col); }
                    }
                }
                // The floor: twelve panes and a dark mirror's edge.
                for (int i = 0; i < 48; i++)
                {
                    Vector3 P(int k, float r) { float a = k * Mathf.PI / 24; return middle + new Vector3(Mathf.Sin(a) * r, .012f, Mathf.Cos(a) * r); }
                    foreach (var (r0, r1, g) in new[] { (0f, 2.2f, .10f), (2.2f, 4.6f, .03f), (4.6f, 7.4f, .07f), (7.4f, 7.62f, .8f) })
                    { var col = Ice(.60f + .03f * (i / 4 % 2), .62f, g * .5f + .02f * (i / 4 % 2)); if (g < .5f) { col.r *= .20f; col.g *= .20f; col.b *= .26f; } Tri(P(i, r0), P(i, r1), P(i + 1, r1), col, col, col); if (r0 > 0) Tri(P(i, r0), P(i + 1, r1), P(i + 1, r0), col, col, col); }
                }
                var m = new Mesh { name = "Hall of ice", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); made.Add(m);
                upper.Add(Put("Hall of ice", root, m, ice));
                yield return null;
                starMesh = new Mesh { name = "Stars in the floor" }; starMesh.MarkDynamic(); made.Add(starMesh); starLight = Paint("HighGlow", "Stars in the floor", 3035); Put("Stars in the floor", root, starMesh, starLight);
                lineMesh = new Mesh { name = "Lines in the floor" }; made.Add(lineMesh); lineLight = Thread("Lines in the floor", 3034); Put("Lines in the floor", root, lineMesh, lineLight);
                drawn = ""; linesBefore = -1;
            }
            Material Thread(string name, int queue)
            {
                var shader = Shader.Find("Legacy Shaders/Particles/Additive"); if (!shader || !shader.isSupported) shader = Shader.Find("Sprites/Default");
                return new Material(shader) { name = name, renderQueue = queue };
            }

            static Color Robot(int index)
            {
                var palette = MetaManager.instance ? MetaManager.instance.colors : null;
                var c = palette != null && index < palette.Count && palette[index] ? palette[index].color : Color.white;
                Color.RGBToHSV(c, out float h, out float s, out _); return Color.HSVToRGB(h, Mathf.Min(s, .62f), 1);
            }
            Vector3 StarAt(int k) => (Vector3)Plan.Pads[1] + new Vector3(Plan.Stars[k].x, .05f, Plan.Stars[k].y);

            static void Strip(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Vector3 across, float half, Color tint)
            {
                // Bright in the middle and nothing at its sides.
                int k = v.Count; var none = tint; none.a = 0; none.r = none.g = none.b = 0;
                foreach (var p in new[] { a, b }) { v.Add(p - across * half); c.Add(none); v.Add(p); c.Add(tint); v.Add(p + across * half); c.Add(none); }
                foreach (int q in new[] { 0, 1 }) t.AddRange(new[] { k + q, k + 3 + q, k + q + 1, k + q + 1, k + 3 + q, k + q + 4 });
            }

            void Observe()
            {
                if (!starMesh) return;
                var row = Row; int stood = Stamp(StoodRow); float t = Time.time, dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                int lines = row == null ? 0 : Mathf.Max(0, row.Length - FirstLine);
                string now = row == null ? "" : string.Join(",", new System.ArraySegment<int>(row, Mathf.Min(FirstLine, row.Length), lines));
                bool shown = Inside && (Local(PlayerController.instance.rb.position) - (Vector3)Plan.Pads[1]).sqrMagnitude < 60 * 60;
                for (int k = 0; k < 12; k++) if ((stood >> k & 1) != 0 && (stoodBefore >> k & 1) == 0 && shown) StarNote(CabaretPlugin.Origin + StarAt(k), k);
                stoodBefore = stood;
                if (now != drawn)
                {
                    drawn = now;
                    var v = new List<Vector3>(); var c = new List<Color>(); var tr = new List<int>();
                    for (int i = 0; i < lines; i++)
                    {
                        int l = row[FirstLine + i]; var a = StarAt(l >> 16 & 15); var b = StarAt(l >> 8 & 15); var d = (b - a).normalized; var tint = Robot(l & 255);
                        Strip(v, c, tr, a + d * .5f, b - d * .5f, new Vector3(d.z, 0, -d.x), .16f, tint); Strip(v, c, tr, a + d * .5f + Vector3.up * .004f, b - d * .5f + Vector3.up * .004f, new Vector3(d.z, 0, -d.x), .04f, Color.white * .8f);
                    }
                    lineMesh.Clear(); lineMesh.SetVertices(v); lineMesh.SetColors(c); lineMesh.SetTriangles(tr, 0); lineMesh.RecalculateBounds();
                    if (linesBefore >= 0 && lines > linesBefore && shown) LineSound(lines);
                    linesBefore = lines;
                }
                float up = Finale;
                iceGlow = Mathf.MoveTowards(iceGlow, .42f + .07f * lines + (up < 30 ? .5f : 0) + .05f * Mathf.Sin(t * .7f), dt * .5f);
                if (ice && ice.HasProperty("_Glow")) { ice.SetFloat("_Glow", iceGlow); ice.SetFloat(ShowId, within); }
                if (!shown)
                {
                    // From afar the hall is a light on its cloud.
                    if (within > .3f) { Begin(); Halo(); End(starMesh); } else if (starMesh.vertexCount > 0) starMesh.Clear();
                    return;
                }
                Begin();
                Halo();
                for (int k = 0; k < 12; k++)
                {
                    bool on = (stood >> k & 1) != 0; warm[k] = Mathf.MoveTowards(warm[k], on ? 1 : 0, dt * 1.6f);
                    // An empty star breathes, each in its turn round the ring: that is where one goes.
                    float wave = Mathf.Pow(.5f + .5f * Mathf.Sin(t * .9f - k * .7f), 3); var c = Color.Lerp(new Color(.45f, .85f, 1), new Color(1, .86f, .55f), warm[k]) * (1.15f + .9f * wave + 1.3f * warm[k]);
                    Glow(StarAt(k) + Vector3.up * .16f, .62f + .10f * wave + .38f * warm[k], c, 1);
                    // The same stars hang in the dome, small.
                    var high = Plan.Stars[k]; Glow((Vector3)Plan.Pads[1] + new Vector3(high.x * .62f, 5.3f - .10f * new Vector2(high.x, high.y).magnitude, high.y * .62f), .20f + .15f * warm[k], c * .8f, 1);
                }
                if (up < 1 && !rose) { rose = true; RiseSound(); } else if (up > 3) rose = false;
                // At the end the figure goes up: every star of it, out through the dome and into the sky.
                if (up > 0 && up < 9 && row != null)
                    for (int k = 0; k < 12; k++)
                    {
                        bool part = false; for (int i = FirstLine; i < row.Length; i++) part |= (row[i] >> 16 & 15) == k || (row[i] >> 8 & 15) == k;
                        if (!part) continue;
                        float u = Mathf.Clamp01((up - .4f - k * .12f) / 6.5f); u = u * u * (3 - 2 * u); if (u <= 0 || u >= 1) continue;
                        var from = StarAt(k); var to = SkyAt + SkyWay(k); var mid = from + Vector3.up * 34; var p = Vector3.Lerp(Vector3.Lerp(from, mid, u), Vector3.Lerp(mid, to, u), u);
                        for (int q = 0; q < 5; q++) { float z = Mathf.Max(0, u - q * .012f); var w = Vector3.Lerp(Vector3.Lerp(from, mid, z), Vector3.Lerp(mid, to, z), z); Glow(w, Mathf.Lerp(1.3f, 8.5f, z) * (1 - q * .15f), new Color(1, .9f, .66f) * (1.7f - q * .28f), 1); }
                    }
                End(starMesh);
            }

            void Halo()
            {
                var middle = (Vector3)Plan.Pads[1]; float t = Time.time, soft = .8f + .2f * Mathf.Sin(t * .6f);
                float near = Mathf.Clamp01(((Camera.main ? Local(Camera.main.transform.position) : middle) - middle).magnitude / 14 - .75f);
                Glow(middle + Vector3.up * 2.6f, 15, new Color(.20f, .62f, .70f) * (.55f * soft * near), 0);
                for (int i = 0; i < 9; i++) { float a = i * 2 * Mathf.PI / 9 + .35f; Glow(middle + new Vector3(7.9f * Mathf.Sin(a), .55f + .06f * Mathf.Sin(t * 1.3f + i), 7.9f * Mathf.Cos(a)), 1.05f, new Color(1, .70f, .36f) * (.75f * (.85f + .15f * Mathf.Sin(t * 2.1f + i * 1.7f))), 0); }
                Glow(middle + Vector3.up * 6.75f, 1.3f, new Color(.8f, 1, .95f) * soft, 1);
            }

            // ---- the evening's figure over the estate: two draws, there for everybody, whether or not the road is built
            // (Square to whoever stands in the middle of the estate.)
            static readonly Vector3 SkyRight = Vector3.Cross(Vector3.up, SkyAt.normalized).normalized, SkyUp = Vector3.Cross(SkyAt.normalized, SkyRight);
            Vector3 SkyWay(int k) => (SkyRight * Plan.Stars[k].x + SkyUp * Plan.Stars[k].y) * SkySize;
            void Figure()
            {
                var f = FigureRow; string now = f == null || f.Length == 0 || Plan == null ? "" : string.Join(",", f);
                float up = Finale;
                // While the stars are still on their way, the sky waits for them.
                bool wait = up < 7.2f;
                if (now != figureDrawn && !(wait && now != ""))
                {
                    figureDrawn = now;
                    if (now == "") ClearFigure();
                    else DrawFigure(f);
                }
                if (!sky) return;
                float born = Mathf.Clamp01(up == float.PositiveInfinity ? 1 : (up - 7.2f) / 2.5f), beat = .82f + .18f * Mathf.Sin(Time.time * .5f), feast = up < 60 ? 1 + .8f * Mathf.SmoothStep(1, 0, (up - 24) / 30) : 1;
                if (skyStars && skyStars.HasProperty(ShowId)) skyStars.SetFloat(ShowId, born * Mathf.Min(feast, 1.7f));
                if (skyLines) { var c = Color.white * Mathf.Min(1, .62f * born * beat * feast); // (alpha too: this shader covers with what does not shine)
                    if (skyLines.HasProperty("_TintColor")) skyLines.SetColor("_TintColor", c); else skyLines.color = c; }
            }
            void DrawFigure(int[] f)
            {
                ClearFigureMeshes();
                if (!sky)
                {
                    sky = new GameObject("Evening figure").transform; sky.SetParent(room.transform, false); sky.localPosition = SkyAt;
                    var shader = FestiveShaders.Find("StarlightCabaret/HighGlow", Shader.Find("Sprites/Default"));
                    skyStars = new Material(shader) { name = "Evening figure", renderQueue = 2900 }; skyLines = Thread("Evening figure lines", 2899);
                    skyStarMesh = new Mesh { name = "Evening figure" }; skyLineMesh = new Mesh { name = "Evening figure lines" };
                    Put("Evening figure stars", sky, skyStarMesh, skyStars); Put("Evening figure lines", sky, skyLineMesh, skyLines);
                }
                var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var stars = new HashSet<int>(); var tint = new Dictionary<int, Color>();
                foreach (int l in f)
                {
                    int a = l >> 16 & 15, b = l >> 8 & 15; stars.Add(a); stars.Add(b); var col = Robot(l & 255); tint[a] = tint[b] = col;
                    var p = SkyWay(a); var q = SkyWay(b); var d = (q - p).normalized; var across = Vector3.Cross(d, SkyAt.normalized).normalized;
                    Strip(v, c, t, p + d * 1.7f, q - d * 1.7f, across, 1.15f, col); Strip(v, c, t, p + d * 1.7f, q - d * 1.7f, across, .28f, Color.white);
                }
                skyLineMesh.SetVertices(v); skyLineMesh.SetColors(c); skyLineMesh.SetTriangles(t, 0); skyLineMesh.RecalculateBounds();
                Begin();
                foreach (int k in stars) Glow(SkyWay(k), 6.2f, Color.Lerp(Color.white, tint[k], .45f) * 1.5f, 1);
                End(skyStarMesh);
                NightSky.Surge(1);
            }
            void ClearFigureMeshes() { if (skyStarMesh) skyStarMesh.Clear(); if (skyLineMesh) skyLineMesh.Clear(); }
            void ClearFigure()
            {
                figureDrawn = ""; if (!sky) return;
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
            void ClearHall() { if (lineLight) Destroy(lineLight); ice = starLight = lineLight = null; starMesh = lineMesh = null; shadeMesh = null; silk = null; walkers.Clear(); drawn = ""; }
        }
    }
}
