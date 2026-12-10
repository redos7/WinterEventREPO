using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // All contacts share one scene-owned draw call. Reuse the oldest quad when the room is busy.
    internal sealed class CourtyardTracks : MonoBehaviour
    {
        const int Capacity = 1024;
        const float Interval = .075f, Stride = .47f;
        const float SnowLife = 20f, IceLife = 13f;
        enum Surface { None, Snow, Ice }

        sealed class Walker
        {
            internal Surface Floor;
            internal Vector3 Previous, BladeEnd, BladeSide;
            internal float Remaining, LastSeen;
            internal bool Left;
        }

        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Disabled = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
        static readonly AccessTools.FieldRef<PlayerAvatar, bool> Tumbling = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isTumbling");
        readonly Dictionary<int, Walker> walkers = new();
        readonly List<int> departed = new();
        readonly Vector3[] vertices = new Vector3[Capacity * 4];
        readonly Vector2[] uvs = new Vector2[Capacity * 4];
        readonly Color32[] colors = new Color32[Capacity * 4];
        readonly float[] expiry = new float[Capacity];
        Bounds snow, ice;
        Mesh mesh;
        Texture2D atlas;
        Material material;
        int cursor;
        float nextSample;
        bool changed;

        internal static void Install(Transform venue, BoxCollider court, BoxCollider icehouse)
        {
            if (!venue || !court || !icehouse || venue.GetComponentInChildren<CourtyardTracks>(true)) return;
            var obj = new GameObject("Courtyard footprints and skate cuts");
            obj.transform.SetParent(venue, false);
            var tracks = obj.AddComponent<CourtyardTracks>();
            tracks.snow = new Bounds(court.transform.localPosition + court.center, court.size);
            tracks.ice = new Bounds(icehouse.transform.localPosition + icehouse.center, icehouse.size);
            tracks.Initialize();
        }

        void Initialize()
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) { enabled = false; return; }
            atlas = MakeAtlas();
            material = new Material(shader) { name = "Compacted snow and scored ice", mainTexture = atlas };
            mesh = new Mesh { name = "Winter ground marks" };
            mesh.MarkDynamic();
            var triangles = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int p = i * 4, t = i * 6;
                triangles[t] = p; triangles[t + 1] = p + 1; triangles[t + 2] = p + 2;
                triangles[t + 3] = p; triangles[t + 4] = p + 2; triangles[t + 5] = p + 3;
            }
            mesh.vertices = vertices; mesh.colors32 = colors; mesh.uv = uvs; mesh.triangles = triangles;
            var bounds = snow; bounds.Encapsulate(ice); bounds.Expand(.25f); mesh.bounds = bounds;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static Texture2D MakeAtlas()
        {
            // Left half: separated heel and forefoot, angled tread and a soft ridge of displaced powder.
            // Right half: dark scored ice, a thin white lip and fine breaks along the blade cut.
            const int size = 64;
            var pixels = new Color32[2 * size * size];
            var shade = new Color(.17f, .21f, .27f);
            var frost = new Color(.56f, .63f, .70f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) * 2 / size - 1, v = (y + .5f) * 2 / size - 1;
                float grain = Mathf.PerlinNoise(x * .43f, y * .43f);
                float center = u - .09f * (v + .3f);
                float width = Mathf.Lerp(.55f, .78f, Mathf.SmoothStep(0, 1, (v + .48f) * 1.7f));
                float tip = Mathf.Max(0, Mathf.Max((v - .49f) / .42f, (-v - .66f) / .24f));
                width *= Mathf.Sqrt(Mathf.Clamp01(1 - tip * tip));
                if (center > 0) width -= .29f * Mathf.Exp(-26f * (v + .22f) * (v + .22f));
                float edge = Mathf.Min(width - Mathf.Abs(center), .91f - Mathf.Abs(v)) + (grain - .5f) * .06f;
                float tread = Mathf.SmoothStep(0, 1, (Mathf.Cos(v * 32f - Mathf.Abs(center) * 4f) - .47f) * 2f);
                float rim = Mathf.Clamp01(1 - Mathf.Abs(edge - .035f) * 8f) * Mathf.Clamp01(.48f - .53f * u - v * .22f);
                var sole = Color.Lerp(shade, frost, rim);
                float heelGap = Mathf.Clamp01((Mathf.Abs(v + .39f) - .01f) * 17f);
                sole.a = Mathf.Clamp01(edge * 7f + .42f) * (.62f - .19f * tread + .12f * grain) * Mathf.Lerp(.13f, 1, heelGap);
                pixels[y * 2 * size + x] = sole;

                float cut = u + .03f * Mathf.Sin(v * 8f) + .04f * (grain - .5f);
                float lip = Mathf.Exp(-20f * (cut - .25f) * (cut - .25f));
                var blade = Color.Lerp(new Color(.13f, .27f, .40f), new Color(.77f, .89f, .95f), lip);
                blade.a = Mathf.Max(.79f * Mathf.Exp(-16f * cut * cut), lip * (.65f + .25f * grain));
                pixels[y * 2 * size + size + x] = blade;
            }
            var texture = new Texture2D(size * 2, size, TextureFormat.RGBA32, true)
            {
                name = "Boot tread and skate blade", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            texture.SetPixels32(pixels); texture.Apply(true, true);
            return texture;
        }

        void LateUpdate()
        {
            float now = Time.time;
            if (now < nextSample) return;
            nextSample = now + Interval;
            if (GameDirector.instance && CabaretPlugin.Active?.Wardrobe != null)
            {
                var local = PlayerAvatar.instance;
                var pc = PlayerController.instance;
                float pivotToSole = pc && pc.col && pc.col.enabled ? pc.transform.position.y - pc.col.bounds.min.y : 0;
                if (local) SampleAvatar(local, pivotToSole, now);
                if (!NativeCabaretClient.Active)
                {
                    foreach (var avatar in SemiFunc.PlayerGetAll())
                        if (avatar && avatar != local) SampleAvatar(avatar, pivotToSole, now);
                }
                else if (NativeCabaretClient.World?["players"] is JArray guests)
                {
                    foreach (var guest in guests)
                    {
                        int actor = (int)guest["actor"];
                        if (actor == CabaretNetwork.Actor) continue;
                        var rig = NativeCabaretClient.FindGuest(actor);
                        if (!rig) continue;
                        if (!rig.gameObject.activeInHierarchy || !OnFoot(guest)) { walkers.Remove(rig.GetInstanceID()); continue; }
                        var sole = rig.position;
                        // Server positions are capsule centres, independent of the smoothed visual rig.
                        sole.y = (float)guest["position"][1] - ((bool?)guest["crouched"] == true ? .50f : .85f);
                        Sample(rig.GetInstanceID(), sole, HasSkates((int?)guest["costume"] ?? 0), now);
                    }
                }
            }
            foreach (var entry in walkers)
                if (now - entry.Value.LastSeen > 1) departed.Add(entry.Key);
            foreach (int key in departed) walkers.Remove(key);
            departed.Clear();
            Upload(now);
        }

        static bool OnFoot(JToken p) => p?["seat"]?.Type != JTokenType.Integer && (bool?)p?["riding"] != true &&
            (bool?)p?["tumbling"] != true && (bool?)p?["role"]?["hidden"] != true && (bool?)p?["role"]?["flying"] != true;

        static bool HasSkates(int preset) => preset > 0 && preset <= ChristmasWardrobe.Options.Count &&
            ChristmasWardrobe.Options[preset - 1].Model is "Yelena" or "Mochi";

        void SampleAvatar(PlayerAvatar avatar, float pivotToSole, float now)
        {
            var sole = avatar.transform.position - Vector3.up * pivotToSole;
            var p = transform.InverseTransformPoint(sole);
            if ((!Touches(snow, p) && !Touches(ice, p)) || !avatar.isActiveAndEnabled || Disabled(avatar) || Tumbling(avatar) ||
                CabaretPlugin.Active.Seated(avatar) || (avatar == PlayerAvatar.instance && StageRoles.Supported &&
                !OnFoot(StageRoles.Mine)))
            {
                walkers.Remove(avatar.GetInstanceID());
                return;
            }
            int preset = avatar == PlayerAvatar.instance ? CabaretPlugin.Active.Wardrobe.Selected :
                avatar.photonView && avatar.photonView.Owner?.CustomProperties["StarlightCabaret.Wardrobe.v1"] is int remote ? remote : 0;
            Sample(avatar.GetInstanceID(), sole, HasSkates(ChristmasWardrobe.GuestPreset(preset)), now);
        }

        static bool Touches(Bounds slab, Vector3 p)
        {
            return Mathf.Abs(p.y - slab.max.y) < .115f && Mathf.Abs(p.x - slab.center.x) < slab.extents.x - .12f &&
                Mathf.Abs(p.z - slab.center.z) < slab.extents.z - .12f;
        }

        void Sample(int id, Vector3 worldSole, bool skates, float now)
        {
            var p = transform.InverseTransformPoint(worldSole);
            var surface = Touches(snow, p) ? Surface.Snow : skates && Touches(ice, p) ? Surface.Ice : Surface.None;
            if (surface == Surface.None) { walkers.Remove(id); return; }
            // The icehouse tile faces sit 13 mm above their collision slab. Snow pavers rise above these marks.
            p.y = surface == Surface.Snow ? snow.max.y + .004f : ice.max.y + .018f;
            if (!walkers.TryGetValue(id, out var walker)) walkers.Add(id, walker = new Walker());
            var delta = p - walker.Previous;
            float distance = delta.magnitude;
            if (walker.Floor != surface || distance > 1.05f || now - walker.LastSeen > .30f)
            {
                walker.Floor = surface; walker.Remaining = Stride * .52f;
                walker.BladeEnd = p; walker.BladeSide = Vector3.zero;
            }
            else if (distance > .003f)
            {
                if (surface == Surface.Snow)
                {
                    var direction = delta / distance;
                    float at = walker.Remaining;
                    for (; at <= distance; at += Stride)
                    {
                        Print(walker.Previous + direction * at, direction, walker.Left, now);
                        walker.Left = !walker.Left;
                    }
                    walker.Remaining = at - distance;
                }
                else if ((p - walker.BladeEnd).sqrMagnitude >= .14f * .14f)
                {
                    var side = Vector3.Cross(Vector3.up, (p - walker.BladeEnd).normalized);
                    if (Vector3.Dot(side, walker.BladeSide) < 0) side = -side;
                    var before = walker.BladeSide == Vector3.zero ? side : walker.BladeSide;
                    for (int foot = -1; foot <= 1; foot += 2)
                    {
                        var a = walker.BladeEnd + before * (.11f * foot);
                        var b = p + side * (.11f * foot);
                        Quad(a - before * .027f, b - side * .027f, b + side * .027f, a + before * .027f, true, false, now);
                    }
                    walker.BladeEnd = p; walker.BladeSide = side;
                }
            }
            walker.Previous = p; walker.LastSeen = now;
        }

        void Print(Vector3 p, Vector3 direction, bool left, float now)
        {
            var side = Vector3.Cross(Vector3.up, direction);
            p += side * (left ? -.105f : .105f);
            // The north–south paving runs in three lanes. A second stone walk crosses the courtyard.
            float lane = Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(Mathf.Abs(p.x) - 9f));
            if ((lane < .86f && p.z < -14.04f && p.z > -26.63f) ||
                (Mathf.Abs(p.x) < 8.47f && p.z < -19.96f && p.z > -21.36f)) return;
            var along = Quaternion.AngleAxis(left ? -7f : 7f, Vector3.up) * direction;
            side = Vector3.Cross(Vector3.up, along) * .12f;
            along *= .19f;
            Quad(p - along - side, p + along - side, p + along + side, p - along + side, false, !left, now);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool blade, bool mirror, float now)
        {
            int p = cursor * 4;
            vertices[p] = a; vertices[p + 1] = b; vertices[p + 2] = c; vertices[p + 3] = d;
            float left = blade ? .504f : .004f, right = blade ? .996f : .496f;
            if (mirror) (left, right) = (right, left);
            uvs[p] = new Vector2(left, 0); uvs[p + 1] = new Vector2(left, 1);
            uvs[p + 2] = new Vector2(right, 1); uvs[p + 3] = new Vector2(right, 0);
            expiry[cursor] = now + (blade ? IceLife : SnowLife);
            cursor = (cursor + 1) % Capacity; changed = true;
        }

        void Upload(float now)
        {
            bool fading = false;
            for (int i = 0; i < Capacity; i++)
            {
                if (expiry[i] <= 0) continue;
                float remaining = expiry[i] - now;
                byte alpha = (byte)(255f * Mathf.SmoothStep(0, 1, remaining / 7f));
                int p = i * 4;
                if (remaining <= 0)
                {
                    expiry[i] = 0;
                    for (int j = 1; j < 4; j++) vertices[p + j] = vertices[p];
                    changed = true;
                }
                if (colors[p].a == alpha) continue;
                var tint = new Color32(255, 255, 255, alpha);
                for (int j = 0; j < 4; j++) colors[p + j] = tint;
                fading = true;
            }
            if (changed) { mesh.vertices = vertices; mesh.uv = uvs; changed = false; }
            if (fading) mesh.colors32 = colors;
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
            if (atlas) Destroy(atlas);
        }
    }
}
