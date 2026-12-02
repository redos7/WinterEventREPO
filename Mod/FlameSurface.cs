using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    internal static class FlameSurface
    {
        const int Columns = 8, Rows = 6;

        internal static Texture2D LoadTexture(string name, ICollection<Object> owned, bool repeat = false)
        {
            using var source = typeof(FlameSurface).Assembly.GetManifestResourceStream("FireArt." + name + ".png")
                ?? throw new InvalidDataException("Missing fire texture " + name);
            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, repeat) {
                name = name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = repeat ? FilterMode.Trilinear : FilterMode.Bilinear };
            owned.Add(texture);
            if (!ImageConversion.LoadImage(texture, buffer.ToArray(), true))
                throw new InvalidDataException("Unreadable fire texture " + name);
            return texture;
        }

        internal static Material CreateMaterial(bool candle, ICollection<Object> owned)
        {
            // Both shaders are present in the shipped player. They read vertex colour and
            // texture alpha, draw both sides, depth-test against the grate, and receive no lights.
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (!shader || !shader.isSupported) return null;
            var mat = new Material(shader) { name = candle ? "Wick radiance" : "Fire radiance" };
            owned.Add(mat);
            mat.mainTexture = LoadTexture(candle ? "Candle" : "Wood", owned);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(.5f, .5f, .5f, .5f));
            return mat;
        }

        internal static void ShapeVenueFlame(Mesh mesh, bool candle)
        {
            // Retain the centre, ellipticity and sweep at every authored height.
            var rings = mesh.vertices.GroupBy(v => v.y).OrderBy(g => g.Key).ToArray();
            var centers = new Vector3[rings.Length];
            var radii = new Vector2[rings.Length];
            var heights = new float[rings.Length];
            var bounds = mesh.bounds;
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = new Bounds(rings[i].First(), Vector3.zero);
                foreach (var v in rings[i]) ring.Encapsulate(v);
                centers[i] = ring.center;
                radii[i] = new Vector2(ring.extents.x, ring.extents.z) * (candle ? 1.27f : 1.40f);
                heights[i] = (ring.center.y - bounds.min.y) / bounds.size.y;
            }
            SetRibbons(mesh, centers, radii, heights, 0f);
        }

        internal static void SetRibbons(Mesh mesh, Vector3[] centers, Vector2[] radii, float[] heights, float startAngle)
        {
            const int sheets = 3, columns = 3;
            int rows = heights.Length;
            var vertices = new Vector3[sheets * rows * columns];
            var uv = new Vector2[vertices.Length];
            var colors = new Color32[vertices.Length];
            var triangles = new int[sheets * (rows - 1) * (columns - 1) * 6];
            int face = 0;
            for (int sheet = 0; sheet < sheets; sheet++)
            {
                for (int row = 0; row < rows; row++)
                {
                    float h = heights[row];
                    float angle = startAngle + sheet * Mathf.PI / sheets + .62f * h;
                    float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                    Vector3 across = new Vector3(x * radii[row].x, 0, z * radii[row].y);
                    Vector3 bow = new Vector3(-z * radii[row].x, 0, x * radii[row].y) * .30f;
                    int v = (sheet * rows + row) * columns;
                    vertices[v] = centers[row] - across;
                    vertices[v + 1] = centers[row] + bow;
                    vertices[v + 2] = centers[row] + across;
                    for (int col = 0; col < columns; col++)
                    {
                        uv[v + col] = new Vector2(col * .5f, h);
                        colors[v + col] = new Color32(255, 255, 255, 255);
                        if (row == rows - 1 || col == columns - 1) continue;
                        int a = v + col;
                        triangles[face++] = a; triangles[face++] = a + columns; triangles[face++] = a + 1;
                        triangles[face++] = a + 1; triangles[face++] = a + columns; triangles[face++] = a + columns + 1;
                    }
                }
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.uv = uv;
            mesh.triangles = triangles;
        }

        // The built-in sprite shader reads mesh UVs directly. Cache a complete set once
        // per tongue so animation works with either shader and allocates nothing per tick.
        internal sealed class Flipbook
        {
            readonly Mesh mesh;
            readonly Vector2[][] tiles = new Vector2[Columns * Rows][];
            readonly int first;
            readonly float rate;
            int current = -1;

            internal Flipbook(Mesh mesh, int index, Texture atlas)
            {
                this.mesh = mesh;
                first = (index * 19) % tiles.Length;
                rate = 19f + (index % 7) * 1.17f;
                var uv = mesh.uv;
                float padX = .5f / atlas.width, padY = .5f / atlas.height;
                for (int f = 0; f < tiles.Length; f++)
                {
                    var tile = new Vector2[uv.Length];
                    float x = (float)(f % Columns) / Columns + padX;
                    float y = 1f - (1 + f / Columns) / (float)Rows + padY;
                    for (int i = 0; i < uv.Length; i++)
                        tile[i] = new Vector2(x + uv[i].x * (1f / Columns - 2f * padX),
                                              y + uv[i].y * (1f / Rows - 2f * padY));
                    tiles[f] = tile;
                }
                Animate(0f);
            }

            internal void Animate(float time)
            {
                int frame = (Mathf.FloorToInt(time * rate) + first) % tiles.Length;
                if (frame == current) return;
                mesh.SetUVs(0, tiles[frame]);
                current = frame;
            }
        }
    }
}
