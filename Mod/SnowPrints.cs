using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Marks in the snow everywhere the ground says it is snow (CabaretGround: the courtyard, the fields, the drifts, the
    // embankment, the gallery deck, whatever else is marked so), for the own player and every other one. A foot is put down
    // where the stock avatar's own animation puts it down (its LeftFootDown/RightFootDown events, read off its leg bones), so
    // the trail has the semibot's stride and stance at every gait; landing presses both feet in deeper, a slide ploughs a
    // furrow, a tumbling body leaves a rolled trough, turning on the spot scuffs a patch, a rolled lump of snow leaves its
    // track and a dropped one a dent. Stepping off the snow onto a floor leaves a few wet prints. Skaters cut the ice.
    // Each mark is one quad of a shared atlas (column: the kind of mark; row: how far the snow has filled it in), lit as the
    // game's own surfaces are (Standard, blended, with a relief map), in chunks of the map drawn once each; the oldest mark
    // of a full chunk is taken first. Cosmetic and local: nothing goes over the network, a late joiner starts with none.
    [HarmonyPatch]
    internal sealed class SnowPrints : MonoBehaviour
    {
        internal enum Kind { Foot, Land, Scuff, Slide, Body, Roll, Dent, Blade, Wet }
        const int Kinds = 9, Stages = 8, Cell = 64, Columns = 16;
        const float ChunkSize = 16f, Sample = 1f / 15, Reach = 85f;
        const int PerChunk = 256, MaxChunks = 20;           // at most 5120 marks
        internal const int Cap = PerChunk * MaxChunks;
        // How long a mark lasts where no snow falls (seconds); under the estate's snowfall (always, out of doors) it fills in
        // up to half as fast again: a walker's trail reads for about four minutes.
        static readonly float[] Life = { 360, 360, 240, 300, 300, 360, 360, 45, 35 };
        // The semibot's foot, its stance and how it stands (metres; from the stock avatar, see Feet()).
        // A print's cell: the hole (about 11 cm across, 15 long at a walk) with its lip and scrape. The legs stand 25 cm apart.
        internal static float FootLength = .26f, FootWidth = .2f, Stance = .123f;
        internal static int Events, Strides;

        internal static SnowPrints Instance;
        Transform venue;
        Material material;
        Texture2D albedo, relief;
        bool lit;

        sealed class Chunk
        {
            internal long Key; internal Mesh Mesh; internal GameObject Go; internal MeshRenderer Renderer;
            internal readonly Vector3[] V = new Vector3[PerChunk * 4];
            internal readonly Vector3[] N = new Vector3[PerChunk * 4];
            internal readonly Vector4[] T = new Vector4[PerChunk * 4];
            internal readonly Vector2[] UV = new Vector2[PerChunk * 4];
            internal readonly float[] Fill = new float[PerChunk], Rate = new float[PerChunk];
            internal readonly byte[] Of = new byte[PerChunk], Stage = new byte[PerChunk];
            internal readonly bool[] Mirror = new bool[PerChunk];
            internal int Cursor, Live; internal float Used, Low = float.MaxValue, High = float.MinValue; internal bool Dirty, UvDirty;
        }
        readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
        readonly List<Chunk> all = new List<Chunk>();
        int[] triangles;

        sealed class Walker
        {
            internal Transform Body, Visual; internal Transform LeftFoot, RightFoot; internal bool Looked;
            internal Vector3 Last, Velocity, Forward = Vector3.forward, BladeEnd, BladeSide, Through;
            internal float Phase, Seen, TurnStep = -10, LastEvent = -10, AirSince, Fall, Landed = -10, Turned, ScuffAt = -10, Yaw;
            internal bool Left, Air, Crouch, Sprint, Sliding, Tumbling, Skates, Bladed, Fresh = true;
            internal int Wet;
        }
        readonly Dictionary<int, Walker> walkers = new Dictionary<int, Walker>();
        readonly List<int> gone = new List<int>();
        sealed class Lump { internal Vector3 Last, Rolled; internal float Vy, Seen; internal bool Air; }
        readonly Dictionary<int, Lump> lumps = new Dictionary<int, Lump>();
        float nextSample, nextFill, lastFill, nextNote = 30; int noted;
        internal static int Stamped, Recycled;

        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Disabled = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Tumbling = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isTumbling");
        static readonly AccessTools.FieldRef<PlayerAvatar, bool> AvatarSliding = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isSliding");
        static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> TumbleOf = AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");

        internal static void Install(Transform venue)
        {
            if (!venue || venue.GetComponentInChildren<SnowPrints>(true)) return;
            var obj = new GameObject("Snow prints");
            obj.transform.SetParent(venue, false);
            var prints = obj.AddComponent<SnowPrints>();
            prints.venue = venue;
            prints.Initialize();
        }

        void Initialize()
        {
            Instance = this;
            triangles = new int[PerChunk * 6];
            for (int i = 0; i < PerChunk; i++)
            {
                int p = i * 4, t = i * 6;
                triangles[t] = p; triangles[t + 1] = p + 1; triangles[t + 2] = p + 2;
                triangles[t + 3] = p; triangles[t + 4] = p + 2; triangles[t + 5] = p + 3;
            }
            var standard = GraphicsSettings.currentRenderPipeline ? null : Shader.Find("Standard");
            lit = standard && standard.isSupported;
            MakeAtlas(lit, out albedo, out relief);
            if (lit)
            {
                // The Standard shader as its own inspector sets it to Fade: lit by the moon and every lamp, bumped by the relief.
                material = new Material(standard) { name = "Snow prints (pressed snow)", mainTexture = albedo };
                material.SetTexture("_BumpMap", relief); material.SetFloat("_BumpScale", 1); material.EnableKeyword("_NORMALMAP");
                material.SetFloat("_Mode", 2); material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0); material.DisableKeyword("_ALPHATEST_ON"); material.EnableKeyword("_ALPHABLEND_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.SetFloat("_Glossiness", .06f); material.SetFloat("_Metallic", 0); material.renderQueue = 2990;
            }
            else
            {
                var sprite = Shader.Find("Sprites/Default");
                if (!sprite || !sprite.isSupported) { enabled = false; return; }
                material = new Material(sprite) { name = "Snow prints (shaded)", mainTexture = albedo };
            }
        }

        // ---------------------------------------------------------------- the atlas
        // Height (metres, below the snow negative) and how much of the cell is mark, for a point of a cell: u across (-1..1),
        // v along (-1 heel/back .. 1 toe/front). 'fill' is how far new snow has filled it (0 fresh .. 1 gone).
        static float Height(Kind kind, float u, float v, float fill, out float cover)
        {
            float grain = Mathf.PerlinNoise(u * 7.3f + (int)kind * 3.1f, v * 7.3f + 11) - .5f;
            float deep = Mathf.Pow(1 - fill, 1.3f), rim = (1 - fill) * (1 - fill);
            float h = 0; cover = 0;
            switch (kind)
            {
                case Kind.Foot: case Kind.Land: case Kind.Wet:
                {
                    // The semibot has no feet: each leg is a horn that narrows to a rounded tip. It goes into the snow tip
                    // first and leaves a round, funnel-shaped hole, a little long the way it was going, a lip of snow heaped
                    // round it (most behind, where the leg pushes off) and a short scrape behind where the tip is pulled out.
                    bool land = kind == Kind.Land;
                    float c = .12f, ax = land ? .66f : .55f, by = land ? .62f : .54f;
                    float x = u / ax, y = (v - c) / by;
                    float r = Mathf.Sqrt(x * x + y * y) + grain * .06f;
                    float pit = Mathf.Clamp01(1 - r);
                    // a funnel with a rounded bottom (the tip is not sharp)
                    float funnel = pit * pit * (3 - 2 * pit) * .55f + pit * .45f;
                    h = -(land ? .075f : .05f) * deep * funnel;
                    float behind = Mathf.Clamp01(-y);
                    h += (land ? .016f : .010f) * rim * Mathf.Exp(-Mathf.Pow((r - 1.18f) / (land ? .26f : .2f), 2)) * (1 + .9f * behind) * (1 + grain);
                    // the scrape: a shallow groove running back from the hole, narrowing
                    float back = c - by * .85f, along = Mathf.Clamp01((back - v) / (back + .95f));
                    float groove = Mathf.Exp(-Mathf.Pow(u / (.34f * (1 - along) + .08f), 2)) * (1 - along) * Mathf.SmoothStep(0, 1, (back + .08f - v) / .16f);
                    h -= .013f * deep * groove;
                    cover = Mathf.Max(Mathf.Clamp01((1.55f - r) / .35f), Mathf.Clamp01(groove * 2.2f));
                    if (kind == Kind.Wet) { h = 0; cover = Mathf.Clamp01((1.05f - r) / .2f) + .4f * Mathf.Clamp01(groove * 2); }
                    break;
                }
                case Kind.Scuff:
                {
                    // turning on the spot: the two legs' holes trodden over and over, round in a ring, the middle pressed
                    float r = Mathf.Sqrt(u * u + v * v) + grain * .2f, a = Mathf.Atan2(v, u);
                    float holes = 0;
                    for (int k = 0; k < 7; k++) { float b = k * .8976f + .5f * Mathf.Sin(k * 2.3f), d = .42f + .12f * Mathf.Sin(k * 1.7f); float dx = u - d * Mathf.Cos(b), dy = v - d * Mathf.Sin(b); holes = Mathf.Max(holes, Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) / (.26f + .04f * Mathf.Sin(b * 3)))); }
                    h = -.010f * deep * Mathf.SmoothStep(0, 1, (.9f - r) / .5f) - .022f * deep * holes * holes * (3 - 2 * holes);
                    h += .007f * rim * Mathf.Exp(-Mathf.Pow((r - .98f) / .14f, 2)) * (1 + .5f * Mathf.Sin(a * 3));
                    cover = Mathf.Clamp01((1.15f - r) / .25f);
                    break;
                }
                case Kind.Slide: case Kind.Body: case Kind.Roll:
                {
                    // A trough along v, overlapping its neighbours; the slide has the two legs' grooves in it.
                    // The same section all along, so that a row of them overlapping is one smooth furrow; only how much of
                    // it is drawn fades at its two ends (the first and last of a row fade out softly).
                    float ends = 1, across = Mathf.Abs(u) + (Mathf.PerlinNoise(u * 5.1f + (int)kind, 3.7f) - .5f) * .05f;
                    float trough = kind == Kind.Roll ? Mathf.Sqrt(Mathf.Clamp01(1 - across * across / .72f)) : Mathf.SmoothStep(0, 1, (.86f - across) / .5f);
                    float depth = kind == Kind.Slide ? .022f : kind == Kind.Body ? .03f : .028f;
                    h = -depth * deep * trough * ends;
                    // (its two legs, a quarter of a metre apart, plough two grooves in the floor of the furrow)
                    if (kind == Kind.Slide) h -= .014f * deep * ends * (Mathf.Exp(-Mathf.Pow((Mathf.Abs(u) - .56f) / .12f, 2)));
                    if (kind == Kind.Roll) h += .002f * deep * (Mathf.PerlinNoise(u * 9, 1.3f) - .5f) * trough;
                    h += .010f * rim * ends * Mathf.Exp(-Mathf.Pow((across - .93f) / .11f, 2));
                    cover = Mathf.Clamp01((1.08f - across) / .16f) * Mathf.SmoothStep(0, 1, (1 - Mathf.Abs(v)) / .1f);
                    break;
                }
                case Kind.Dent:
                {
                    float r = Mathf.Sqrt(u * u + v * v) + grain * .05f;
                    h = -.05f * deep * Mathf.Sqrt(Mathf.Clamp01(1 - (r / .82f) * (r / .82f)));
                    h += .014f * rim * Mathf.Exp(-Mathf.Pow((r - .9f) / .12f, 2));
                    cover = Mathf.Clamp01((1.12f - r) / .2f);
                    break;
                }
                case Kind.Blade:
                {
                    float cut = u + .06f * Mathf.Sin(v * 8) + .08f * grain;
                    h = -.004f * deep * Mathf.Exp(-30 * cut * cut) + .002f * rim * Mathf.Exp(-24 * (cut - .3f) * (cut - .3f));
                    cover = Mathf.Clamp01(Mathf.Exp(-6 * cut * cut) * 1.3f) * Mathf.SmoothStep(0, 1, (1 - Mathf.Abs(v)) / .2f);
                    break;
                }
            }
            cover *= 1 - fill * fill * .9f;
            return h;
        }
        // The size of a cell on the ground (width, length, metres), for slopes in the relief map.
        static Vector2 CellSize(Kind kind) => kind switch
        {
            Kind.Foot or Kind.Land or Kind.Wet => new Vector2(FootWidth, FootLength),
            Kind.Scuff => new Vector2(.42f, .42f), Kind.Slide => new Vector2(.44f, .36f), Kind.Body => new Vector2(.5f, .42f),
            Kind.Roll => new Vector2(.4f, .25f), Kind.Dent => new Vector2(.5f, .5f), _ => new Vector2(.06f, .3f)
        };

        static void MakeAtlas(bool lit, out Texture2D albedo, out Texture2D relief)
        {
            int w = Columns * Cell, hgt = Stages * Cell;
            var colour = new Color32[w * hgt]; var bumps = lit ? new Color32[w * hgt] : null;
            var heights = new float[(Cell + 2) * (Cell + 2)]; var covers = new float[Cell * Cell];
            var snow = lit ? new Color(.27f, .29f, .33f) : new Color(.84f, .89f, .96f); var packed = lit ? new Color(.16f, .18f, .23f) : new Color(.55f, .62f, .74f); var wet = new Color(.16f, .17f, .19f);
            var sun = new Vector3(-.35f, .8f, -.45f).normalized;
            for (int k = 0; k < Kinds; k++)
            {
                var kind = (Kind)k; var size = CellSize(kind);
                for (int s = 0; s < Stages; s++)
                {
                    float fill = s / (float)Stages;
                    for (int y = -1; y <= Cell; y++)
                    for (int x = -1; x <= Cell; x++)
                    {
                        // two texels of margin inside the cell: nothing bleeds into the next one at a distance
                        float u = ((x + .5f) / Cell * 2 - 1) * 1.08f, v = ((y + .5f) / Cell * 2 - 1) * 1.08f;
                        float h = Height(kind, u, v, fill, out float c);
                        heights[(y + 1) * (Cell + 2) + x + 1] = h;
                        if (x >= 0 && y >= 0 && x < Cell && y < Cell) covers[y * Cell + x] = c;
                    }
                    for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        float h = heights[(y + 1) * (Cell + 2) + x + 1];
                        float dx = (heights[(y + 1) * (Cell + 2) + x + 2] - heights[(y + 1) * (Cell + 2) + x]) / (2 * size.x / Cell * 1.08f);
                        float dy = (heights[(y + 2) * (Cell + 2) + x + 1] - heights[y * (Cell + 2) + x + 1]) / (2 * size.y / Cell * 1.08f);
                        var n = new Vector3(-dx, -dy, 1).normalized;
                        float c = covers[y * Cell + x];
                        bool edge = x < 2 || y < 2 || x >= Cell - 2 || y >= Cell - 2;
                        if (edge) c = 0;
                        float depth = Mathf.Clamp01(-h / .035f), raised = Mathf.Clamp01(h / .01f);
                        Color col;
                        if (kind == Kind.Wet) col = new Color(wet.r, wet.g, wet.b, .5f * c);
                        else if (kind == Kind.Blade) col = Color.Lerp(new Color(.13f, .27f, .40f), new Color(.77f, .89f, .95f), raised);
                        else col = Color.Lerp(Color.Lerp(snow, packed, depth * .8f), snow * 1.25f, raised * .5f);
                        if (!lit)
                        {
                            // no lights to shade it: the relief is drawn in, lit from the moon's side
                            float shade = Mathf.Clamp(Vector3.Dot(new Vector3(n.x, n.z, n.y), sun) / sun.y, .45f, 1.3f);
                            col = new Color(col.r * shade, col.g * shade, col.b * shade);
                            c *= Mathf.Clamp01(Mathf.Abs(shade - 1) * 2.2f + depth * .7f + .15f);
                        }
                        col.a = kind == Kind.Wet ? col.a : c * (kind == Kind.Blade ? .85f : 1);
                        int px = (s * Cell + y) * w + k * Cell + x;
                        colour[px] = col;
                        if (bumps != null)
                        {
                            // (D3D11 reads a plain RGBA relief map as x = r*a, y = g)
                            var m = Vector3.Lerp(Vector3.forward, n, c > 0 ? 1 : 0).normalized;
                            bumps[px] = new Color(m.x * .5f + .5f, m.y * .5f + .5f, m.z * .5f + .5f, 1);
                        }
                    }
                }
            }
            albedo = new Texture2D(w, hgt, TextureFormat.RGBA32, true) { name = "Snow prints", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            albedo.SetPixels32(colour); albedo.Apply(true, true);
            relief = null;
            if (bumps != null)
            {
                relief = new Texture2D(w, hgt, TextureFormat.RGBA32, true, true) { name = "Snow prints relief", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                relief.SetPixels32(bumps); relief.Apply(true, true);
            }
        }

        // ---------------------------------------------------------------- the ground
        internal enum Ground { None, Snow, Ice, Hard }
        static readonly RaycastHit[] hits = new RaycastHit[12];
        // What is under a point (the first thing that is not a body or a prop), within a metre below it.
        internal Ground Under(Vector3 at, out Vector3 point, out Vector3 normal)
        {
            point = at; normal = Vector3.up;
            int count = Physics.RaycastNonAlloc(at + Vector3.up * .45f, Vector3.down, hits, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue; Collider found = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || hit.collider.attachedRigidbody) continue;
                nearest = hit.distance; found = hit.collider; point = hit.point; normal = hit.normal;
            }
            if (!found) return Ground.None;
            var ground = found.GetComponent<CabaretGround>();
            if (!ground) return Ground.Hard;
            var type = ground.At(point);
            if (type == Materials.Type.Ice) return Ground.Ice;
            if (type != Materials.Type.Snow) return Ground.Hard;
            // The courtyard's paved walks lie in its snow slab: three north–south lanes and a cross walk.
            if (found.name == "Courtyard floor collision" && venue)
            {
                var p = venue.InverseTransformPoint(point);
                float lane = Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(Mathf.Abs(p.x) - 9f));
                if ((lane < .86f && p.z < -14.04f && p.z > -26.63f) || (Mathf.Abs(p.x) < 8.47f && p.z < -19.96f && p.z > -21.36f)) return Ground.Hard;
            }
            return Ground.Snow;
        }

        // ---------------------------------------------------------------- marks
        internal void Stamp(Kind kind, Vector3 point, Vector3 normal, Vector3 forward, float width, float length, bool mirror = false)
        {
            if (!material) return;
            // Snow too steep to keep a mark keeps none (the side of a drift): a leg's hole up to 55 degrees, the larger
            // marks, whose quad would stand off a curved bank, up to 37.
            bool small = kind == Kind.Foot || kind == Kind.Land || kind == Kind.Wet || kind == Kind.Blade;
            if (normal.y < (small ? .57f : .8f)) return;
            var f = forward - normal * Vector3.Dot(forward, normal);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(normal, Vector3.right);
            f.Normalize();
            var r = Vector3.Cross(normal, f);
            var p = point + normal * (kind == Kind.Blade ? .018f : .014f);
            var chunk = ChunkAt(p);
            int i = chunk.Cursor; chunk.Cursor = (chunk.Cursor + 1) % PerChunk;
            if (chunk.Fill[i] < 1 && chunk.Rate[i] > 0) Recycled++; else chunk.Live++;
            var hl = f * (length * .5f); var hw = r * (width * .5f);
            int q = i * 4;
            chunk.V[q] = p - hl - hw; chunk.V[q + 1] = p + hl - hw; chunk.V[q + 2] = p + hl + hw; chunk.V[q + 3] = p - hl + hw;
            var t = mirror ? new Vector4(-r.x, -r.y, -r.z, 1) : new Vector4(r.x, r.y, r.z, -1);
            for (int j = 0; j < 4; j++) { chunk.N[q + j] = normal; chunk.T[q + j] = t; }
            chunk.Of[i] = (byte)kind; chunk.Mirror[i] = mirror; chunk.Fill[i] = 0; chunk.Rate[i] = 1 / Life[(int)kind]; chunk.Stage[i] = 0;
            Rows(chunk, i);
            chunk.Low = Mathf.Min(chunk.Low, p.y - .1f); chunk.High = Mathf.Max(chunk.High, p.y + .1f);
            chunk.Dirty = true; chunk.Used = Time.time; Stamped++; made[(int)kind]++;
        }
        static void Rows(Chunk chunk, int i)
        {
            const float W = Columns * Cell, H = Stages * Cell;
            int col = chunk.Of[i], row = chunk.Stage[i]; int q = i * 4;
            float u0 = (col * Cell + 1) / W, u1 = ((col + 1) * Cell - 1) / W, v0 = (row * Cell + 1) / H, v1 = ((row + 1) * Cell - 1) / H;
            if (chunk.Mirror[i]) (u0, u1) = (u1, u0);
            chunk.UV[q] = new Vector2(u0, v0); chunk.UV[q + 1] = new Vector2(u0, v1); chunk.UV[q + 2] = new Vector2(u1, v1); chunk.UV[q + 3] = new Vector2(u1, v0);
        }
        Chunk ChunkAt(Vector3 p)
        {
            long key = ((long)Mathf.FloorToInt(p.x / ChunkSize) << 32) ^ (uint)Mathf.FloorToInt(p.z / ChunkSize);
            if (chunks.TryGetValue(key, out var chunk)) return chunk;
            if (all.Count >= MaxChunks)
            {
                // the chunk least lately trodden is cleared and moved here
                chunk = all[0]; foreach (var c in all) if (c.Used < chunk.Used) chunk = c;
                chunks.Remove(chunk.Key); Recycled += chunk.Live;
                Array.Clear(chunk.V, 0, chunk.V.Length); Array.Clear(chunk.Rate, 0, PerChunk); chunk.Live = 0; chunk.Cursor = 0; chunk.Low = float.MaxValue; chunk.High = float.MinValue;
            }
            else
            {
                chunk = new Chunk();
                // (not under the venue: its vertices are world points, whatever the venue's own scale)
                chunk.Go = new GameObject("Snow prints chunk");
                chunk.Mesh = new Mesh { name = "Snow prints" }; chunk.Mesh.MarkDynamic();
                chunk.Mesh.vertices = chunk.V; chunk.Mesh.normals = chunk.N; chunk.Mesh.tangents = chunk.T; chunk.Mesh.uv = chunk.UV; chunk.Mesh.triangles = triangles;
                chunk.Go.AddComponent<MeshFilter>().sharedMesh = chunk.Mesh;
                chunk.Renderer = chunk.Go.AddComponent<MeshRenderer>(); chunk.Renderer.sharedMaterial = material;
                chunk.Renderer.shadowCastingMode = ShadowCastingMode.Off; chunk.Renderer.receiveShadows = false;
                chunk.Renderer.lightProbeUsage = LightProbeUsage.Off; chunk.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                all.Add(chunk);
            }
            chunk.Key = key; chunks[key] = chunk;
            return chunk;
        }
        // The chunk's transform stays at the world's origin; its vertices are world points (the venue does not move).
        void Upload(Chunk c)
        {
            if (c.Dirty)
            {
                c.Mesh.vertices = c.V; c.Mesh.normals = c.N; c.Mesh.tangents = c.T; c.Mesh.uv = c.UV;
                var lo = new Vector3((float)(int)(c.Key >> 32) * ChunkSize, c.Low, (int)(uint)c.Key * ChunkSize);
                var b = new Bounds(); b.SetMinMax(lo - Vector3.one, lo + new Vector3(ChunkSize + 1, c.High - c.Low + 1, ChunkSize + 1));
                c.Mesh.bounds = b;
            }
            else if (c.UvDirty) c.Mesh.uv = c.UV;
            c.Dirty = c.UvDirty = false;
        }
        // New snow fills the marks in: a stage of the atlas at a time; a mark filled to the top is taken away.
        void FillIn(float now)
        {
            float dt = now - lastFill; lastFill = now; if (dt <= 0 || dt > 5) return;
            float falling = 1 + .5f * Mathf.Clamp01(Snowfall.Falling / 1500f);
            var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            foreach (var c in all)
            {
                if (c.Live > 0)
                    for (int i = 0; i < PerChunk; i++)
                    {
                        if (c.Rate[i] <= 0) continue;
                        float fill = c.Fill[i] += c.Rate[i] * dt * (c.Of[i] == (byte)Kind.Wet ? 1 : falling);
                        if (fill >= 1)
                        {
                            c.Rate[i] = 0; c.Live--; int q = i * 4;
                            c.V[q + 1] = c.V[q + 2] = c.V[q + 3] = c.V[q]; c.Dirty = true; continue;
                        }
                        byte stage = (byte)Mathf.Min(Stages - 1, (int)(fill * Stages));
                        if (stage != c.Stage[i]) { c.Stage[i] = stage; Rows(c, i); c.UvDirty = true; }
                    }
                // far chunks are not drawn at all
                var centre = new Vector3(((int)(c.Key >> 32) + .5f) * ChunkSize, eye.y, ((int)(uint)c.Key + .5f) * ChunkSize);
                c.Renderer.enabled = c.Live > 0 && (centre - eye).sqrMagnitude < (Reach + ChunkSize) * (Reach + ChunkSize);
            }
        }
        internal string Stats()
        {
            int live = 0, drawn = 0; foreach (var c in all) { live += c.Live; if (c.Renderer.enabled) drawn++; }
            return "prints live " + live + " chunks " + all.Count + " drawn " + drawn + " stamped " + Stamped + " recycled " + Recycled + " walkers " + walkers.Count + " footfalls " + Events + " strides " + Strides + " lit " + lit + " cap " + Cap + " by kind " + string.Join(",", made) + " calls " + Calls + " unknown " + Unknown + Own();
        }

        static string Own()
        {
            var v = PlayerAvatar.instance ? PlayerAvatar.instance.playerAvatarVisuals : null; var a = v ? v.GetComponent<Animator>() : null;
            if (!a) return " own: no animator";
            var clips = a.GetCurrentAnimatorClipInfo(0); string clip = clips.Length > 0 ? clips[0].clip.name : "-";
            return " own: " + (a.enabled && a.gameObject.activeInHierarchy ? "on" : "off") + " " + a.cullingMode + " events " + a.fireEvents + " speed " + a.speed.ToString("F2") + " clip " + clip;
        }
        // ---------------------------------------------------------------- walkers
        Walker WalkerOf(int key, Transform body, Transform visual)
        {
            if (!walkers.TryGetValue(key, out var w)) walkers.Add(key, w = new Walker());
            w.Body = body;
            if (visual && w.Visual != visual) { w.Visual = visual; w.Looked = false; }
            if (!w.Looked && w.Visual) Look(w);
            return w;
        }
        // The stock avatar's ankles (or the lowest bone of each leg) as its animation moves them.
        static void Look(Walker w)
        {
            w.Looked = true; w.LeftFoot = w.RightFoot = null;
            foreach (var t in w.Visual.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "mesh_leg_l") w.LeftFoot = t; else if (t.name == "mesh_leg_r") w.RightFoot = t;
            }
        }
        // The tip of a leg: its mesh hangs 0.55 m below its pivot and ends in a rounded point.
        static Vector3 Tip(Transform leg) => leg.TransformPoint(0, -.5f, 0);
        readonly Dictionary<Transform, int> keyOfVisual = new Dictionary<Transform, int>();
        Transform ownVisual;
        static readonly int[] made = new int[Kinds];

        void LateUpdate()
        {
            float now = Time.time;
            if (now >= nextFill) { nextFill = now + .5f; FillIn(now); }
            if (now >= nextNote && Stamped != noted) { nextNote = now + 60; noted = Stamped; Debug.Log("[Starlight Cabaret] snow prints: " + Stats()); }
            if (now >= nextSample)
            {
                nextSample = now + Sample;
                try { Walkers(now); Lumps(now); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] snow prints: " + e.GetType().Name + " " + e.Message); nextSample = now + 2; }
            }
            foreach (var c in all) if (c.Dirty || c.UvDirty) Upload(c);
        }

        void Walkers(float now)
        {
            var mod = CabaretPlugin.Active;
            if (!GameDirector.instance || mod?.Wardrobe == null) return;
            var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            var local = PlayerAvatar.instance; var pc = PlayerController.instance;
            float pivotToSole = pc && pc.col && pc.col.enabled ? pc.transform.position.y - pc.col.bounds.min.y : 0;
            if (local) Avatar(local, pivotToSole, pc, now, eye);
            if (!NativeCabaretClient.Active)
            {
                foreach (var avatar in SemiFunc.PlayerGetAll())
                    if (avatar && avatar != local) Avatar(avatar, pivotToSole, null, now, eye);
            }
            else if (NativeCabaretClient.World?["players"] is JArray guests)
            {
                for (int g = 0; g < guests.Count; g++)
                {
                    var guest = guests[g];
                    int actor = (int?)guest["actor"] ?? 0;
                    if (actor == CabaretNetwork.Actor) continue;
                    var rig = NativeCabaretClient.FindGuest(actor);
                    if (!rig || !rig.gameObject.activeInHierarchy || !Visible(guest)) continue;
                    if ((rig.position - eye).sqrMagnitude > Reach * Reach) continue;
                    int key = rig.GetInstanceID();
                    Walker w;
                    if (!walkers.TryGetValue(key, out w) || !w.Visual)
                    {
                        var animator = rig.GetComponentInChildren<Animator>();
                        w = WalkerOf(key, rig, animator ? animator.transform : rig);
                        // (the guest's picture has its animation events switched off, having no scripts to take them: they
                        // are switched on with a receiver for every one of them)
                        if (animator && !animator.GetComponent<StepEvents>()) { animator.gameObject.AddComponent<StepEvents>(); animator.fireEvents = true; }
                        keyOfVisual[w.Visual] = key;
                    }
                    bool tumbling = (bool?)guest["tumbling"] == true;
                    var at = guest["position"] as JArray;
                    float centre = at != null && at.Count == 3 ? (float)at[1] : rig.position.y + .85f;
                    bool crouched = (bool?)guest["crouched"] == true;
                    var sole = rig.position; sole.y = centre - (crouched ? .50f : .85f);
                    var body = tumbling && at != null ? new Vector3((float)at[0], centre, (float)at[2]) : sole;
                    Step(w, sole, body, rig.forward, crouched, false, false, tumbling, HasSkates((int?)guest["costume"] ?? 0), now, true);
                }
            }
            foreach (var entry in walkers) if (now - entry.Value.Seen > 1.5f) gone.Add(entry.Key);
            foreach (int key in gone) { if (walkers[key].Visual) keyOfVisual.Remove(walkers[key].Visual); walkers.Remove(key); }
            gone.Clear();
        }

        static bool Visible(JToken p) => p?["seat"]?.Type != JTokenType.Integer && (bool?)p?["riding"] != true &&
            (bool?)p?["role"]?["hidden"] != true && (bool?)p?["role"]?["flying"] != true;

        static bool HasSkates(int preset) => preset > 0 && preset <= ChristmasWardrobe.Options.Count &&
            ChristmasWardrobe.Options[preset - 1].Model == "Yelena";

        void Avatar(PlayerAvatar avatar, float pivotToSole, PlayerController pc, float now, Vector3 eye)
        {
            var mod = CabaretPlugin.Active;
            if (!avatar.isActiveAndEnabled || Disabled(avatar) || mod.Seated(avatar) ||
                (avatar == PlayerAvatar.instance && StageRoles.Supported && !Visible(StageRoles.Mine))) return;
            var sole = avatar.transform.position - Vector3.up * pivotToSole;
            if ((sole - eye).sqrMagnitude > Reach * Reach) return;
            var visual = avatar.playerAvatarVisuals ? avatar.playerAvatarVisuals.transform : avatar.transform;
            // The own avatar is drawn for no camera, so its animator is culled and sends no footfalls: it is kept animating.
            if (avatar == PlayerAvatar.instance && visual != ownVisual)
            {
                ownVisual = visual;
                var animator = avatar.playerAvatarVisuals ? avatar.playerAvatarVisuals.GetComponent<Animator>() : null;
                if (animator) { animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.fireEvents = true; }
            }
            int key = avatar.GetInstanceID();
            var w = WalkerOf(key, avatar.transform, visual);
            keyOfVisual[visual] = key;
            bool tumbling = Tumbling(avatar);
            var tumble = tumbling ? TumbleOf(avatar) : null;
            var body = tumble ? tumble.transform.position : sole;
            bool crouch = pc ? pc.Crouching : false, sprint = pc ? pc.sprinting : false;
            bool slide = AvatarSliding(avatar);
            int preset = avatar == PlayerAvatar.instance ? mod.Wardrobe.Selected :
                avatar.photonView && avatar.photonView.Owner?.CustomProperties["StarlightCabaret.Wardrobe.v1"] is int remote ? remote : 0;
            Step(w, sole, body, avatar.transform.forward, crouch, sprint, slide, tumbling, HasSkates(ChristmasWardrobe.GuestPreset(preset)), now, false);
        }

        // One sample of a walker: what it is doing over what ground, and the marks that are not footfalls.
        void Step(Walker w, Vector3 sole, Vector3 body, Vector3 facing, bool crouch, bool sprint, bool slide, bool tumbling, bool skates, float now, bool guest)
        {
            float dt = now - w.Seen;
            bool fresh = w.Fresh || dt > .6f;
            w.Seen = now; w.Fresh = false;
            var move = fresh ? Vector3.zero : sole - w.Last;
            w.Velocity = fresh ? Vector3.zero : Vector3.Lerp(w.Velocity, move / Mathf.Max(dt, 1e-3f), .6f);
            w.Last = sole;
            var flat = new Vector3(w.Velocity.x, 0, w.Velocity.z); float pace = flat.magnitude;
            if (pace > .4f) w.Forward = flat / pace; else if (facing.sqrMagnitude > .01f) w.Forward = new Vector3(facing.x, 0, facing.z).normalized;
            w.Crouch = crouch; w.Sprint = sprint || pace > 3.2f; w.Skates = skates;
            // guests slide as the stock avatar is drawn sliding: crouched and still fast
            w.Sliding = !tumbling && (slide || (crouch && pace > 2.6f));
            if (fresh) { w.Air = false; w.Tumbling = tumbling; w.Through = body; w.Bladed = false; return; }

            var ground = Under(tumbling ? body : sole, out var point, out var normal);
            float above = (tumbling ? body.y - .25f : sole.y) - point.y;
            // (a tumbling body's middle is its own height above the snow: up to a body's length still lies on it)
            bool air = ground == Ground.None || above > (tumbling ? .8f : .3f);
            if (air && !w.Air) { w.AirSince = now; w.Fall = 0; }
            if (air) w.Fall = Mathf.Min(w.Fall, w.Velocity.y);
            if (!air && w.Air && now - w.AirSince > .25f && ground == Ground.Snow)
            {
                // Landed: both feet go in deeper, wider apart, toes a little out.
                float hard = Mathf.Clamp01((-w.Fall - 1.5f) / 5f);
                var side = Vector3.Cross(Vector3.up, w.Forward);
                if (tumbling) Stamp(Kind.Dent, point, normal, w.Forward, .55f + .2f * hard, .55f + .2f * hard);
                else for (int f = -1; f <= 1; f += 2)
                {
                    var at = sole + side * (f * Stance * 1.25f);
                    if (Under(at, out var p2, out var n2) == Ground.Snow)
                        Stamp(Kind.Land, p2, n2, Quaternion.AngleAxis(f * 8, Vector3.up) * w.Forward, FootWidth * (1 + .2f * hard), FootLength * (1 + .15f * hard), f < 0);
                }
                w.Landed = now;
            }
            w.Air = air;
            if (air) { w.Tumbling = tumbling; w.Through = body; return; }

            if (ground == Ground.Snow) w.Wet = 4;

            if (tumbling)
            {
                // A tumbling body rolls a trough of its own width.
                if (!w.Tumbling) w.Through = body;
                var d = body - w.Through; d.y = 0;
                if (d.magnitude > .22f && ground == Ground.Snow) { Stamp(Kind.Body, point, normal, d, .5f, .42f); w.Through = body; }
                w.Tumbling = true; return;
            }
            w.Tumbling = false;
            if (w.Sliding)
            {
                var d = sole - w.Through; d.y = 0;
                if (d.magnitude > .2f && ground == Ground.Snow) { Stamp(Kind.Slide, point, normal, d, .44f, .36f); w.Through = sole; }
                return;
            }
            w.Through = sole;

            // Skates on ice: two thin cuts.
            if (ground == Ground.Ice && skates)
            {
                var d = point - w.BladeEnd; d.y = 0;
                if (!w.Bladed || d.magnitude > 1.05f) { w.BladeEnd = point; w.Bladed = true; w.BladeSide = Vector3.zero; }
                else if (d.magnitude >= .14f)
                {
                    var side = Vector3.Cross(Vector3.up, d.normalized);
                    for (int f = -1; f <= 1; f += 2)
                    {
                        var mid = w.BladeEnd + d * .5f + side * (.11f * f);
                        Stamp(Kind.Blade, new Vector3(mid.x, point.y, mid.z), normal, d, .06f, d.magnitude + .03f);
                    }
                    w.BladeEnd = point;
                }
                return;
            }
            w.Bladed = false;

            // Standing and turning on the spot scuffs the snow under the feet.
            float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            float turned = Mathf.Abs(Mathf.DeltaAngle(w.Yaw, yaw)); w.Yaw = yaw;
            if (pace < .35f) { w.Turned = Mathf.Max(0, w.Turned - 40 * dt) + turned; } else w.Turned = 0;
            if (w.Turned > 120 && now - w.ScuffAt > 1.2f && ground == Ground.Snow) { Stamp(Kind.Scuff, point, normal, facing, .42f, .42f); w.ScuffAt = now; w.Turned = 0; }

            // A walker whose animation sends no footfalls (the own avatar, which the stock game does not animate walking for
            // its owner; a guest out of its animator's reach): the stock clip's own footfalls on the same beat, the left
            // and right foot-down of "Stand Move" (0.833 s), "Sprint" (0.417 s) or "Crouch Move" (1.333 s) as the cycle runs.
            if (now - w.LastEvent > .9f && pace > .4f)
            {
                float cycle = w.Sprint ? .417f : w.Crouch ? 1.333f : .833f;
                float leftAt = w.Sprint ? .64f : w.Crouch ? .40f : .38f, rightAt = w.Sprint ? .08f : w.Crouch ? .90f : .86f;
                float before = w.Phase; w.Phase += dt / cycle;
                for (int turn = 0; turn < 2; turn++)
                {
                    bool left = turn == 0; float at = left ? leftAt : rightAt;
                    float next = Mathf.Floor(before - at) + 1 + at;
                    if (next <= w.Phase) { Strides++; Foot(w, left, sole + w.Forward * .1f, now, true); }
                }
                if (w.Phase > 1000) w.Phase -= 1000;
            }
            else if (pace <= .4f) w.Phase = w.Crouch ? .2f : w.Sprint ? .9f : .2f;
        }

        // A foot put down (the animation's event, or the stride above).
        void Foot(Walker w, bool left, Vector3 fallback, float now, bool stride)
        {
            if (w.Air || w.Tumbling || w.Sliding || now - w.Landed < .2f) return;
            var side = Vector3.Cross(Vector3.up, w.Forward);
            var bone = left ? w.LeftFoot : w.RightFoot;
            Vector3 at = !stride && bone ? Tip(bone) : fallback + side * (left ? -Stance : Stance);
            var ground = Under(at, out var point, out var normal);
            var forward = Quaternion.AngleAxis(left ? -6 : 6, Vector3.up) * w.Forward;
            if (ground == Ground.Snow)
            {
                float stretch = w.Sprint ? 1.12f : 1;
                Stamp(Kind.Foot, point, normal, forward, FootWidth, FootLength * stretch, left);
            }
            else if (ground == Ground.Hard && w.Wet > 0)
            {
                w.Wet--;
                Stamp(Kind.Wet, point, normal, forward, FootWidth * .8f, FootLength * .8f, left);
            }
        }

        internal static int Calls, Unknown;
        internal void FootDown(Transform visual, bool left)
        {
            Calls++;
            if (!visual || !keyOfVisual.TryGetValue(visual, out int key) || !walkers.TryGetValue(key, out var w)) { Unknown++; return; }
            float now = Time.time;
            if (now - w.Seen > .5f) return;
            w.LastEvent = now; w.Left = !left; Events++;
            // (standing, the stock animation steps only while it turns on the spot: those steps press in too, a few a second)
            var flat = new Vector3(w.Velocity.x, 0, w.Velocity.z);
            if (flat.magnitude < .25f && now - w.TurnStep < .2f) return;
            if (flat.magnitude < .25f) w.TurnStep = now;
            Foot(w, left, w.Last, now, false);
        }

        // ---------------------------------------------------------------- lumps of snow
        void Lumps(float now)
        {
            int n = NativeProps.Count;
            var cam = Camera.main; var eye = cam ? cam.transform.position : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                if (!NativeProps.Lump(i, out var at, out float r, out bool held)) { lumps.Remove(i); continue; }
                if ((at - eye).sqrMagnitude > Reach * Reach) continue;
                if (!lumps.TryGetValue(i, out var l)) { lumps.Add(i, new Lump { Last = at, Rolled = at, Seen = now }); continue; }
                float dt = now - l.Seen; l.Seen = now;
                if (dt <= 0 || dt > .6f || held) { l.Last = l.Rolled = at; l.Air = held; continue; }
                l.Vy = (at.y - l.Last.y) / dt; l.Last = at;
                var ground = Under(at - Vector3.up * (r - .05f), out var point, out var normal);
                bool touching = ground != Ground.None && at.y - r - point.y < .08f;
                if (!touching) { l.Air = true; l.Rolled = at; continue; }
                if (l.Air && ground == Ground.Snow && r > .08f) Stamp(Kind.Dent, point, normal, Vector3.forward, r * 2.3f, r * 2.3f);
                l.Air = false;
                var d = at - l.Rolled; d.y = 0;
                if (d.magnitude > Mathf.Max(.08f, r * .5f) && ground == Ground.Snow) { Stamp(Kind.Roll, point, normal, d, r * 1.8f, Mathf.Max(.12f, r * 1.1f)); l.Rolled = at; }
            }
        }

        // ---------------------------------------------------------------- the animation's footfalls
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "LeftFootDown"), HarmonyPostfix] static void LeftDown(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, true);
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "RightFootDown"), HarmonyPostfix] static void RightDown(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, false);
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "LeftFootDownSlow"), HarmonyPostfix] static void LeftDownSlow(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, true);
        [HarmonyPatch(typeof(PlayerAvatarVisuals), "RightFootDownSlow"), HarmonyPostfix] static void RightDownSlow(PlayerAvatarVisuals __instance) => Instance?.FootDown(__instance.transform, false);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            keyOfVisual.Clear();
            foreach (var c in all) { if (c.Mesh) Destroy(c.Mesh); if (c.Go) Destroy(c.Go); }
            if (material) Destroy(material);
            if (albedo) Destroy(albedo);
            if (relief) Destroy(relief);
        }
    }

    // A guest's picture keeps the stock avatar's animator but none of its scripts: its animation events land here.
    internal sealed class StepEvents : MonoBehaviour
    {
        void LeftFootDown() => SnowPrints.Instance?.FootDown(transform, true);
        void RightFootDown() => SnowPrints.Instance?.FootDown(transform, false);
        void LeftFootDownSlow() => SnowPrints.Instance?.FootDown(transform, true);
        void RightFootDownSlow() => SnowPrints.Instance?.FootDown(transform, false);
        void LeftFootUp() { } void RightFootUp() { } void LeftFootUpSlow() { } void RightFootUpSlow() { }
        void FootstepLight() { } void FootstepMedium() { } void FootstepHeavy() { }
        void StandToCrouch() { } void CrouchToStand() { } void CrouchToCrawl() { } void CrawlToCrouch() { }
    }
}
