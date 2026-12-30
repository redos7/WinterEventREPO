using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // (2.35) The far side of the pond's ice. Server/src/still_water.rs says who is there, which lanterns are lit and whose
    // flowers are in the ice; this draws it. It is the estate turned over about the ice, so the real estate shows through
    // its water just where a reflection would be, and nothing has to be drawn twice. Nothing of it exists until a guest
    // comes near the middle of the pond, and it is taken away a while after the last look.
    internal sealed partial class Places
    {
        /// Own upright metres hang from here, turned over about x: own (x, h, z) is the estate's (2 + x, -.42 - h, -49.8 - z).
        internal static readonly Vector3 WaterAt = new(2, -.42f, -49.8f);
        static readonly Quaternion Over = new(1, 0, 0, 0);
        const float IceTop = -.28f;
        Water water;

        /// In the far side's part of the map, for whoever has the library's flag.
        internal static bool UnderIce(Vector3 world) => world.x - CabaretPlugin.Origin.x > -22 && !Aloft(world);
        /// The library and nothing else that has its flag.
        internal static bool Elsewhere(Vector3 world) => FarWest(world) || UnderIce(world) || Aloft(world);
        internal static Vector3 OwnWater(Vector3 world) { var p = world - CabaretPlugin.Origin - WaterAt; return new Vector3(p.x, -p.y, -p.z); }
        /// Whether a body there stands the other way up. Told by the place alone, as everywhere in the library: soles are
        /// 11 cm apart, and where the estate has cellars at these heights nobody can stand on the far side.
        internal static bool Below(Vector3 world)
        {
            var q = OwnWater(world);
            return q.y > -.055f && q.y < 14 && q.x * q.x + q.z * q.z < 17.5f * 17.5f && q.z > -14.2f && !(q.x < -10.6f && q.z < -8.1f);
        }
        internal static bool InWater => instance && instance.water != null && instance.water.Inside;
        internal static bool WaterBounds(Vector3 local) => InWater && (local - WaterAt).sqrMagnitude < 26 * 26;
        internal static bool UseWater(bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.water != null && instance.water.Use(pressed, key, out hint);
        }
        /// For the prediction, before every step: what is solid on the side it is on.
        internal static void PredictWaterFloor(bool flagged, Vector3 at) { if (instance) instance.water?.Footing(flagged && UnderIce(at)); }

        sealed partial class Water
        {
            readonly Places room;
            readonly List<UnityEngine.Object> made = new();
            Transform root, ground;
            bool building, ready;
            float usedAt = -999;
            JObject plan;
            internal bool Inside { get; private set; }
            internal bool Ready => ready;

            internal Water(Places places) { room = places; Camera.onPreCull += Before; }
            internal void Dispose() { Camera.onPreCull -= Before; Clear(); }

            static bool Known => NativeCabaretClient.Implements("still_water");
            static int[] Row => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.water"] as int[];
            static int Stamp(int i) => Row is int[] a && a.Length > i ? a[i] : 0;
            static float Since(int i) => Stamp(i) == 0 ? float.PositiveInfinity : PostRules.Age(EstateCue.Clock, Mathf.Abs(Stamp(i)));
            const int LitRow = 0, BegunRow = 7, FinaleRow = 14, KindRow = 15;

            internal void Tick()
            {
                var pc = PlayerController.instance;
                if (!pc || !pc.rb || !Known) { if (Inside) Go(false); if (ready) Clear(); return; }
                var body = pc.rb.position;
                bool inside = NativeCabaretClient.InDoorway && UnderIce(body);
                if (inside != Inside) Go(inside);
                var off = body - CabaretPlugin.Origin - WaterAt;
                float far = Mathf.Abs(off.y) > 4 ? 99 : new Vector2(off.x, off.z).magnitude;
                bool here = inside || far < (Finale < 78 ? 70 : 13) && !NativeCabaretClient.InDoorway;
                if (here) usedAt = Time.unscaledTime;
                if (!ready && !building && Time.unscaledTime - usedAt < 1) room.StartCoroutine(Guarded());
                if (ready && Time.unscaledTime - usedAt > 60) { Clear(); return; }
                if (inside)
                {
                    // The server tests the soles. Here they are the highest point of the inverted
                    // capsule. The native fallback pivot is .85 - .40 m above its soles in either stance.
                    ownAt = OwnWater(body);
                    if (pc.col && pc.col.enabled && pc.col.gameObject.activeInHierarchy)
                        ownAt.y = CabaretPlugin.Origin.y + WaterAt.y - pc.col.bounds.max.y;
                    else ownAt.y -= .45f;
                }
                Dive(far);
                if (!ready) return;
                Listen();
                Ice(far, here);
                if (inside) { HushSome(); Sort(); Live(ownAt); }
            }

            void Go(bool inside)
            {
                Inside = inside;
                trod.Clear();
                before.Clear();
                Footing(inside);
                if (root) root.gameObject.SetActive(inside);
                if (inside) Hush(); else { Wake(); Surface(); }
                Turned(inside);
            }

            // ---- what is solid: the estate's snow hangs into the first steps of the far side, so one or the other counts
            readonly List<Collider> estateGround = new();
            bool footing;
            internal void Footing(bool below)
            {
                if (!ground || below == footing) return;
                footing = below;
                ground.gameObject.SetActive(below);
                if (below)
                {
                    estateGround.Clear();
                    var middle = CabaretPlugin.Origin + WaterAt + new Vector3(0, -8.02f, 0);
                    foreach (var c in Physics.OverlapBox(middle, new Vector3(19, 8, 19), Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    {
                        if (!c.enabled || c.attachedRigidbody || c.transform.IsChildOf(ground) || c.GetComponentInParent<NativeGuestView>() || PlayerAvatar.instance && c.transform.IsChildOf(PlayerAvatar.instance.transform)
                            || PlayerController.instance && c.transform.IsChildOf(PlayerController.instance.transform)) continue;
                        c.enabled = false; estateGround.Add(c);
                    }
                }
                else
                {
                    foreach (var c in estateGround) if (c) c.enabled = true;
                    estateGround.Clear();
                }
            }

            internal bool Use(bool pressed, KeyCode use, out string hint)
            {
                // At the end of the jetty: the one thing nobody should have to guess is the way home.
                bool edge = Inside && ready && way == Way.None && ownAt.y > .25f && new Vector2(ownAt.x, ownAt.z).magnitude < 3.2f;
                hint = edge ? L.T("Прыгни в воду") : Inside && ready ? EchoHint() : "";
                return Inside;
            }

            // ---- building, a piece a frame
            IEnumerator Guarded()
            {
                building = true;
                var steps = Build();
                while (true)
                {
                    object now;
                    try { if (!steps.MoveNext()) break; now = steps.Current; }
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Still water: " + e); Clear(); building = false; usedAt = -999; yield break; }
                    yield return now;
                }
                building = false; ready = true;
            }

            IEnumerator Build()
            {
                var reading = Task.Run(() =>
                {
                    using var stream = typeof(Places).Assembly.GetManifestResourceStream("StillWater.plan");
                    using var file = new StreamReader(stream);
                    return JObject.Parse(file.ReadToEnd());
                });
                while (!reading.IsCompleted) yield return null;
                plan = reading.Result;
                root = Holder("Still water");
                ground = Holder("Still water footing");
                ground.gameObject.layer = room.gameObject.layer;
                root.gameObject.SetActive(Inside);
                ground.gameObject.SetActive(false); footing = false;
                BuildFloor();
                yield return null;
                var garden = BuildGarden();
                while (garden.MoveNext()) yield return garden.Current;
                var under = BuildIce();
                while (under.MoveNext()) yield return under.Current;
                // Prediction may already have switched sides while the garden was being built.
                // Repeating the switch would lose the list of estate colliders to restore.
                if (Inside) Footing(true);
            }

            Transform Holder(string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(room.transform, false);
                t.localPosition = WaterAt; t.localRotation = Over;
                made.Add(t.gameObject);
                return t;
            }
            Material Paint(string shader, string name, int queue = -1)
            {
                var m = new Material(FestiveShaders.Find("StarlightCabaret/" + shader, Shader.Find("Sprites/Default"))) { name = name };
                if (queue > 0) m.renderQueue = queue;
                made.Add(m);
                return m;
            }
            MeshRenderer Put(string name, Transform parent, Mesh mesh, Material material, Vector3 at = default)
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return r;
            }

            void BuildFloor()
            {
                foreach (var row in plan["solids"])
                {
                    float N(int i) => (float)row[i];
                    var part = new GameObject("Still water solid") { layer = ground.gameObject.layer };
                    part.transform.SetParent(ground, false);
                    part.transform.localPosition = new Vector3(N(0), N(1), N(2));
                    part.transform.localRotation = Quaternion.Euler(N(7), N(6), 0);
                    var box = part.AddComponent<BoxCollider>(); box.size = new Vector3(N(3), N(4), N(5));
                    CabaretGround.Mark(box, room.transform, N(1) < 0 ? global::Materials.Type.Water : global::Materials.Type.Wood);
                }
                var mesh = Land(); made.Add(mesh);
                var lawn = new GameObject("Still water lawn") { layer = ground.gameObject.layer };
                lawn.transform.SetParent(ground, false);
                var c = lawn.AddComponent<MeshCollider>(); c.sharedMesh = mesh;
                CabaretGround.Mark(c, room.transform, global::Materials.Type.Grass);
            }
            Mesh Land()
            {
                var points = (JArray)plan["points"]; var faces = (JArray)plan["faces"];
                var v = new Vector3[points.Count]; var t = new int[faces.Count * 3];
                for (int i = 0; i < v.Length; i++) v[i] = new Vector3((float)points[i][0], (float)points[i][1], (float)points[i][2]);
                for (int i = 0; i < faces.Count; i++) for (int k = 0; k < 3; k++) t[3 * i + k] = (int)faces[i][k];
                // The world's contacts want them the other way round.
                if (Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).y < 0) for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                var mesh = new Mesh { name = "Still water lawn", vertices = v, triangles = t };
                mesh.RecalculateNormals();
                return mesh;
            }

            void Clear()
            {
                Footing(false);
                Wake();
                ready = false;
                ClearSound(); ClearIce(); ClearGarden();
                foreach (var o in made) if (o) Destroy(o);
                made.Clear();
                root = ground = null; veil = null;
                way = Way.None;
                at = dark = warm = crouched = hold = 0;
            }
        }
    }
}
