using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // What is seen of it from the winter: a circle of clear dark ice with somebody's reflection in it, warm lights that
        // go about under the ice when anybody is down there, flowers frozen in, and at the end a ring of gold.
        sealed partial class Water
        {
            Transform ice;
            Material well, skin, ringPaint;
            Mesh glowMesh;
            const int Glowing = 48, FlowerMost = 120;
            readonly Vector3[] glowAt = new Vector3[Glowing * 4];
            readonly Color[] glowTint = new Color[Glowing * 4];
            readonly Transform[] risen = new Transform[7];
            readonly Material[] risenPaper = new Material[7];
            readonly List<Transform> drifting = new();
            MeshRenderer flowers;
            Mesh flowerMesh;
            readonly int[] flowerSeen = new int[FlowerMost];
            int flowerCount = -1;
            float opened;

            IEnumerator BuildIce()
            {
                ice = new GameObject("Dark ice").transform; ice.SetParent(room.transform, false);
                ice.localPosition = new Vector3(WaterAt.x, IceTop + .021f, WaterAt.z); made.Add(ice.gameObject);
                var disc = Disc(2.1f);
                well = Paint("StillWell", "Deep"); skin = Paint("StillIce", "Dark ice", 2600);
                Put("Deep", ice, disc, well); Put("Skin", ice, disc, skin);
                // Leaves of the far side, seen from below: they are where the summer has them, nearly.
                drifting.Clear();
                var pale = Paint("StillUnder", "Leaves under the ice"); pale.SetFloat("_Level", CabaretPlugin.Origin.y + IceTop); pale.SetFloat("_Murk", .75f); pale.SetFloat("_Cull", 0); pale.SetFloat("_Painted", 1); pale.SetColor(TintId, new Color(1.1f, 1.5f, 1.25f, 1));
                for (int i = 0; i < 5; i++) { var l = Put("Leaf below", ice, shapes["RingLeaf"], pale).transform; l.localScale = Vector3.one * (.45f + .13f * i); drifting.Add(l); }
                yield return null;
                var uv = new Vector2[Glowing * 4]; var tri = new int[Glowing * 6];
                for (int i = 0; i < Glowing; i++)
                {
                    uv[4 * i + 1] = Vector2.up; uv[4 * i + 2] = Vector2.one; uv[4 * i + 3] = Vector2.right; int a = 4 * i, t = 6 * i;
                    tri[t] = a; tri[t + 1] = a + 1; tri[t + 2] = a + 2; tri[t + 3] = a; tri[t + 4] = a + 2; tri[t + 5] = a + 3;
                }
                glowMesh = new Mesh { name = "Lights below", vertices = glowAt, uv = uv, triangles = tri, bounds = new Bounds(Vector3.zero, new Vector3(20, 1, 14)) }; glowMesh.MarkDynamic(); made.Add(glowMesh);
                Put("Lights below", ice, glowMesh, Paint("StillGlow", "Lights below", 2650), new Vector3(0, .004f, 0));
                ringPaint = Paint("StillGlow", "Golden ring", 2651); ringPaint.SetFloat("_Gain", 0);
                Put("Golden ring", ice, Hoop(), ringPaint, new Vector3(0, .006f, 0));
                for (int k = 0; k < 7; k++)
                {
                    var f = risen[k] = new GameObject("Lantern come up").transform; f.SetParent(ice, false); f.localPosition = new Vector3(ringAt[k].x, -1, -ringAt[k].z);
                    Put("Frame", f, shapes["RingFrame"], land); risenPaper[k] = Paint("StillLand", "Risen paper"); Put("Paper", f, shapes["RingPaper"], risenPaper[k]); f.gameObject.SetActive(false);
                }
                yield return null;
                flowerMesh = new Mesh { name = "Flowers in the ice", indexFormat = IndexFormat.UInt32 }; made.Add(flowerMesh);
                var frozen = Paint("StillUnder", "Flowers in the ice", 2640); frozen.SetFloat("_Write", 0); frozen.SetFloat("_Level", CabaretPlugin.Origin.y + IceTop + .05f); frozen.SetFloat("_Murk", 0); frozen.SetFloat("_Cull", 0);
                flowers = Put("Flowers in the ice", ice, flowerMesh, frozen, new Vector3(0, .003f, 0)); flowerCount = -1;
                yield return null;
                var crowd = new GameObject("Skaters far off").transform; crowd.SetParent(room.transform, false); made.Add(crowd.gameObject);
                beyond = new GuestsAfar(crowd);
                BuildTwin();
            }
            Mesh Disc(float r)
            {
                const int N = 40; var v = new Vector3[N + 1]; var t = new int[N * 3];
                for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; v[i + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); t[3 * i] = 0; t[3 * i + 1] = 1 + (i + 1) % N; t[3 * i + 2] = 1 + i; }
                var m = new Mesh { name = "Dark ice", vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); made.Add(m); return m;
            }
            Mesh Hoop()
            {
                const int N = 72; var v = new Vector3[N * 2 + 2]; var u = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[N * 6];
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2 / N; for (int k = 0; k < 2; k++) { float w = k == 0 ? -.62f : .62f; v[2 * i + k] = new Vector3(Mathf.Cos(a) * (5.35f + w), 0, Mathf.Sin(a) * (3.1f + w * .9f)); u[2 * i + k] = new Vector2(.5f, k); c[2 * i + k] = new Color(1, .58f, .17f, 1); }
                    if (i < N) { int q = 6 * i, b = 2 * i; t[q] = b; t[q + 1] = b + 2; t[q + 2] = b + 1; t[q + 3] = b + 1; t[q + 4] = b + 2; t[q + 5] = b + 3; }
                }
                var m = new Mesh { name = "Golden ring", vertices = v, uv = u, colors = c, triangles = t }; m.RecalculateBounds(); made.Add(m); return m;
            }

            void Ice(float far, bool here)
            {
                if (!ice) return;
                Frozen();
                Mirror(far, here);
                bool above = !Inside;
                foreach (Transform part in ice) if (part.name != "Flowers in the ice" && part.name != "Lantern come up" && part.gameObject.activeSelf != above) part.gameObject.SetActive(above);
                float finale = Finale; bool rising = finale < 75;
                for (int k = 0; k < 7; k++)
                {
                    WickChanged(k);
                    float up = rising ? Mathf.SmoothStep(0, 1, (finale - 6 - k * .25f) / 4.5f) * Mathf.SmoothStep(0, 1, (73 - finale) / 4) : 0; bool on = up > 0;
                    if (risen[k].gameObject.activeSelf != on) { risen[k].gameObject.SetActive(on); if (on && finale - 6 - k * .25f < .8f) RingSound(risen[k].position, k + 2); }
                    if (!on) continue;
                    risen[k].localPosition = new Vector3(ringAt[k].x, -.62f + 1.35f * up + .04f * Mathf.Sin(Time.time * 1.2f + k), -ringAt[k].z);
                    risen[k].localRotation = Quaternion.Euler(3 * Mathf.Sin(Time.time * .7f + k), 20 * Time.time + 51 * k, 3 * Mathf.Cos(Time.time * .8f + k));
                    risenPaper[k].SetColor(TintId, Gold * (1.1f + .08f * Mathf.Sin(Time.time * 3 + k)));
                }
                if (!above) return;
                well.SetFloat("_Warm", .25f + .75f * opened); skin.SetFloat("_Open", opened);
                ringPaint.SetFloat("_Gain", rising ? 1.15f * Mathf.SmoothStep(0, 1, (finale - 4) / 4) * Mathf.SmoothStep(0, 1, (75 - finale) / 5) * (.92f + .08f * Mathf.Sin(Time.time * 1.7f)) : 0);
                float now = Time.time;
                for (int i = 0; i < drifting.Count; i++)
                {
                    float a = i * 1.26f + now * .02f, r = i % 2 == 0 ? 1.28f : .95f + .07f * i; // round whoever stands there, not before them
                    drifting[i].localPosition = new Vector3(r * Mathf.Cos(a), -.55f - .11f * i, r * Mathf.Sin(a)); drifting[i].localRotation = Quaternion.Euler(180, i * 77 + now * 3, 0);
                }
                int g = 0;
                void Card(float x, float z, float size, Color tint) { if (g >= Glowing) return; int a = 4 * g++; glowAt[a] = new Vector3(x - size, 0, z - size); glowAt[a + 1] = new Vector3(x - size, 0, z + size); glowAt[a + 2] = new Vector3(x + size, 0, z + size); glowAt[a + 3] = new Vector3(x + size, 0, z - size); for (int q = 0; q < 4; q++) glowTint[a + q] = tint; }
                // A light that goes by under the ice now and then, the same for everybody: from bank to bank, on the room's clock.
                double t = EstateCue.Clock / 41000d; int round = (int)System.Math.Floor(t); float u = (float)((t - round) * 41 / 15);
                if (u > 0 && u < 1)
                {
                    float a = round * 2.4f, b = a + 2.5f + Mathf.Sin(round * 1.7f) * .5f; Vector2 from = new(6.6f * Mathf.Cos(a), 3.7f * Mathf.Sin(a)), to = new(6.6f * Mathf.Cos(b), 3.7f * Mathf.Sin(b));
                    var p = Vector2.Lerp(from, to, u) + new Vector2(.4f * Mathf.Sin(now * .9f), .3f * Mathf.Sin(now * 1.3f)); float k = Mathf.Sin(u * Mathf.PI); Card(p.x, p.y, 1.05f, new Color(1, .52f, .17f, .34f * k)); Card(p.x, p.y, .30f, new Color(1, .74f, .38f, .55f * k));
                }
                for (int k = 0; k < 7; k++)
                {
                    var p = ringAt[k];
                    float on = ringLight[k];
                    if (on > 0)
                    {
                        float f = .9f + .1f * Mathf.PerlinNoise(now * 2, k * 5);
                        Card(p.x, -p.z, .95f, new Color(1, .48f, .15f, .42f * on * f));
                        Card(p.x, -p.z, .26f, new Color(1, .72f, .34f, .75f * on * f));
                    }
                    if (!Wicks(k, out var offset, out var ember, out var frost)) continue;
                    Card(p.x + offset.x, -p.z - offset.z, .19f, ember);
                    if (frost.a > 0) Card(p.x - offset.x, -p.z + offset.z, .19f, frost);
                }
                // Under every step taken down there the ice is warm.
                var guests = NativeCabaretClient.Guests; var hub = CabaretPlugin.Origin + WaterAt;
                if (guests != null) foreach (var pair in guests)
                {
                    var v = pair.Value; if (!v || !v.gameObject.activeInHierarchy || !Below(v.transform.position)) continue;
                    var p = v.transform.position - hub; if (!OnWater(p) || !LeavesTrace(pair.Key, true)) continue;
                    Card(p.x, p.z, .62f, new Color(1, .56f, .22f, .36f));
                }
                while (g < Glowing) Card(0, 0, 0, Color.clear);
                glowMesh.vertices = glowAt; glowMesh.colors = glowTint;
            }

            // ---- a flower in the ice for everybody who has seen the ring finished, in their robot's colour, and no name
            static Vector2 FlowerAt(int spot) { float u = Mathf.Sqrt((spot + .5f) / FlowerMost), a = spot * 2.399963f; return new Vector2((2.05f + 4.7f * u) * Mathf.Cos(a), (2.0f + 1.95f * u) * Mathf.Sin(a)); }
            void Frozen()
            {
                var list = NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.water.flowers"] as int[]; int n = list?.Length ?? 0;
                // The full pond replaces the oldest flower without changing the count.
                if (!flowerMesh || n > FlowerMost) return;
                if (n == flowerCount && list.AsSpan().SequenceEqual(flowerSeen.AsSpan(0, n))) return;
                if (n > 0) list.CopyTo(flowerSeen, 0);
                flowerCount = n; flowerMesh.Clear(); if (n == 0) return;
                var palette = MetaManager.instance ? MetaManager.instance.colors : null;
                var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var t = new List<int>();
                void Tri(Vector3 a, Vector3 b, Vector3 d, Color x, Color y, Color z) { int k = v.Count; v.Add(a); v.Add(b); v.Add(d); c.Add(x); c.Add(y); c.Add(z); for (int q = 0; q < 3; q++) { uv.Add(Vector2.zero); t.Add(k + q); } }
                foreach (int row in list)
                {
                    int spot = row >> 8, tone = row & 255; if (spot < 0 || spot >= FlowerMost) continue;
                    var at = FlowerAt(spot); var hue = palette != null && tone < palette.Count && palette[tone] ? palette[tone].color : Color.white; hue.a = 1; Color.RGBToHSV(hue, out float h, out float s, out float b); hue = Color.HSVToRGB(h, s * .85f, Mathf.Max(b, .55f));
                    var middle = new Vector3(at.x, 0, at.y); float turn = spot * 1.9f, size = .15f + .04f * Mathf.Sin(spot * 3.1f); var halo = new Color(.72f, .85f, .97f, .32f); var none = new Color(.72f, .85f, .97f, 0);
                    Vector3 P(float a, float r, float y) => middle + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    for (int k = 0; k < 10; k++) { float a = k * .6283f, d = a + .6283f; Tri(middle, P(d, size * 1.7f, 0), P(a, size * 1.7f, 0), halo, none, none); }
                    for (int k = 0; k < 6; k++)
                    {
                        float a = turn + k * 1.0472f; Color root = hue * .55f, tip = Color.Lerp(hue, Color.white, .28f); root.a = .85f; tip.a = .95f;
                        Tri(P(a, size * .12f, .001f), P(a - .36f, size * .72f, .001f), P(a, size, .001f), root, hue, tip); Tri(P(a, size * .12f, .001f), P(a, size, .001f), P(a + .36f, size * .72f, .001f), root, tip, hue);
                    }
                    for (int k = 0; k < 6; k++) { float a = k * 1.0472f, d = a + 1.0472f; var heart = new Color(1, .78f, .28f, 1); Tri(middle + Vector3.up * .002f, P(d, size * .2f, .002f), P(a, size * .2f, .002f), heart, heart, heart); }
                }
                flowerMesh.SetVertices(v); flowerMesh.SetColors(c); flowerMesh.SetUVs(0, uv); flowerMesh.SetTriangles(t, 0); flowerMesh.RecalculateBounds();
            }

            void ClearIce() { beyond?.Clear(); beyond = null; ice = null; well = skin = ringPaint = null; glowMesh = flowerMesh = null; flowers = null; drifting.Clear(); flowerCount = -1; for (int k = 0; k < 7; k++) { risen[k] = null; risenPaper[k] = null; } ClearTwin(); }
        }
    }
}
