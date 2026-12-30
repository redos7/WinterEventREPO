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
    // (2.35) The town behind the glass. Server/src/winter_glass.rs says who is in it, when the key turned and whose
    // snowmen stand by the house; this draws it. Nothing of it exists until a guest comes near the globe, and it is
    // taken away a while after the last look. A server without it never lets anybody in, and then nothing is built.
    internal sealed partial class Places
    {
        internal static readonly Vector3 GlassAt = new(-230, -60, 0), GlobeAt = new(0, 1.65f, -38.99f);
        const float GlassScale = 18, GlassFloor = -.45f; // the miniature's floor under the middle of its glass
        Town town;

        /// In the town's part of the map. The library's flag is on there as well: this tells the two apart.
        internal static bool BehindGlass(Vector3 world) => FarWest(world) && !InFilm(world) && !InDawn(world) && !InMidnight(world);
        internal static bool FarWest(Vector3 world) => world.x - CabaretPlugin.Origin.x < -150;
        internal static bool InTown => instance && instance.town != null && instance.town.Inside;
        internal static bool TownBounds(Vector3 local) => InTown && (local - GlassAt).sqrMagnitude < 25 * 25;
        /// The use key inside, and at the globe for whoever stands by it.
        internal static bool UseTown(bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.town != null && instance.town.Use(pressed, key, out hint);
        }

        sealed partial class Town
        {
            readonly Places room;
            readonly List<UnityEngine.Object> made = new();
            Transform root, key, pendulum, shelfTrain;
            Dictionary<string, Mesh> parts;
            readonly Transform[] gears = new Transform[3], hands = new Transform[8];
            readonly List<Light> lamps = new();
            Material paint, yard, warm;
            bool building, ready;
            float usedAt = -999;
            JObject plan;
            MeshCollider underfoot;
            Vector3 keyAt, hearthAt, exitAt;
            internal bool Inside { get; private set; }
            internal bool Ready => ready;

            internal Town(Places places) { room = places; Camera.onPreCull += Before; Camera.onPostRender += After; }
            internal void Dispose() { Camera.onPreCull -= Before; Camera.onPostRender -= After; Clear(); }

            static bool Known => NativeCabaretClient.Implements("winter_glass");
            static int Stamp(int i) => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties["StarlightCabaret.glass"] is int[] a && a.Length > i ? a[i] : 0;
            static float Since(int i) => Stamp(i) == 0 ? float.PositiveInfinity : PostRules.Age(EstateCue.Clock, Stamp(i));

            internal void Tick()
            {
                var pc = PlayerController.instance;
                if (!pc || !pc.rb || !Known) { if (Inside) Go(false); if (ready) Clear(); return; }
                var body = pc.rb.position;
                bool inside = NativeCabaretClient.InDoorway && BehindGlass(body);
                if (inside != Inside) Go(inside);
                var off = body - CabaretPlugin.Origin - GlobeAt;
                float far = Mathf.Abs(off.y) > 3 ? 99 : new Vector2(off.x, off.z).magnitude;
                if (inside || far < 6) usedAt = Time.unscaledTime;
                if (!ready && !building && Time.unscaledTime - usedAt < 1) room.StartCoroutine(Guarded());
                if (ready && Time.unscaledTime - usedAt > 60) { Clear(); return; }
                Linger(body, far);
                Drift();
                if (ready) Figures(far < 14 || inside);
                if (ready) Weather(far < 9);
                if (inside && ready) { Live(); Run(); }
            }

            // ---- coming in: whoever stays by the wound globe until its last flake
            const float Whirl = 8.6f, Fallen = 11f;
            int winding;
            float stayed, askedAt = -9, white, whiteTo;
            void Linger(Vector3 body, float far)
            {
                int wound = Prop("StarlightCabaret.rail.globe");
                if (wound != winding) { winding = wound; stayed = 0; }
                float age = wound == 0 ? 99 : PostRules.Age(EstateCue.Clock, wound);
                var eye = Camera.main;
                bool here = !NativeCabaretClient.InDoorway && eye && age < 13 && far < 2.9f && !PartyGame.Playing && !StageRoles.Flying;
                if (here && age > 2.5f)
                {
                    var to = CabaretPlugin.Origin + GlobeAt - eye.transform.position;
                    here = to.magnitude < 3.2f && Vector3.Dot(to.normalized, eye.transform.forward) > .7f;
                }
                stayed = here ? stayed + Time.unscaledDeltaTime : 0;
                bool taken = ready && stayed > 6 && age > Whirl;
                whirl = Mathf.MoveTowards(whirl, taken ? Mathf.Clamp01((age - Whirl) / (Fallen - Whirl)) : 0, Time.unscaledDeltaTime * (taken ? .8f : 1.6f));
                if (taken && age > Fallen && Time.unscaledTime - askedAt > 1.5f)
                {
                    askedAt = Time.unscaledTime;
                    NativeCabaretClient.SendGlass("enter");
                }
            }

            // The flakes that come out to meet the guest, and the white between the two sizes. No flashes: it swells and fades.
            float whirl;
            ParticleSystem flakes;
            MeshRenderer mist;
            void Drift()
            {
                whiteTo = Inside ? 0 : Mathf.SmoothStep(0, 1, (whirl - .55f) / .45f);
                white = Mathf.MoveTowards(white, whiteTo, Time.unscaledDeltaTime * (whiteTo > white ? 1.6f : .75f));
                var eye = Camera.main;
                bool any = eye && ready && (white > .002f || whirl > .002f);
                if (mist) mist.enabled = any && white > .002f;
                if (flakes && flakes.gameObject.activeSelf != any) { flakes.gameObject.SetActive(any); if (any) Rouse(flakes); }
                if (!any) return;
                if (!mist) MakeMist();
                var t = eye.transform;
                mist.transform.SetPositionAndRotation(t.position + t.forward * .12f, t.rotation);
                mist.sharedMaterial.color = new Color(.86f, .92f, 1, white);
                for (int i = 0; i < specks.Length; i++)
                {
                    var s = seeds[i];
                    float a = s.x * 6.283f + Time.time * (.5f + s.y), near = Mathf.Lerp(2.1f, .55f, whirl) * (.4f + s.z);
                    var at = new Vector3(Mathf.Cos(a) * near, Mathf.Repeat(s.w * 3 - Time.time * (.25f + .3f * s.y), 3) - 1.5f, Mathf.Sin(a) * near);
                    specks[i].position = t.position + at;
                    specks[i].startSize = (.012f + .03f * s.y) * (1 + 1.4f * whirl);
                    specks[i].startColor = new Color(.93f, .97f, 1, .85f * Mathf.Clamp01(whirl * 2.2f + white));
                    specks[i].startLifetime = specks[i].remainingLifetime = 1;
                }
                flakes.SetParticles(specks, specks.Length);
            }
            readonly ParticleSystem.Particle[] specks = new ParticleSystem.Particle[160];
            readonly Vector4[] seeds = new Vector4[160];
            void MakeMist()
            {
                var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(sheet.GetComponent<Collider>());
                sheet.name = "Frost before the eyes";
                sheet.transform.SetParent(room.transform, false);
                sheet.transform.localScale = new Vector3(.9f, .6f, 1);
                var m = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3990, color = Color.clear }; made.Add(m);
                mist = sheet.GetComponent<MeshRenderer>();
                mist.sharedMaterial = m; mist.shadowCastingMode = ShadowCastingMode.Off; mist.receiveShadows = false;
                made.Add(sheet);
                var go = new GameObject("Flakes round the guest"); go.transform.SetParent(room.transform, false); go.transform.position = Vector3.zero; made.Add(go);
                flakes = go.AddComponent<ParticleSystem>();
                flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = flakes.main; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.maxParticles = specks.Length; main.playOnAwake = false;
                var emission = flakes.emission; emission.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = Speck(), renderQueue = 3985 }; made.Add(r.sharedMaterial);
                r.shadowCastingMode = ShadowCastingMode.Off;
                Rouse(flakes);
                var dice = new System.Random(6);
                for (int i = 0; i < seeds.Length; i++) seeds[i] = new Vector4((float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble());
            }
            Texture2D speck;
            Texture2D Speck()
            {
                if (speck) return speck;
                speck = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Soft flake", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                {
                    float a = (x - 15.5f) / 16, b = (y - 15.5f) / 16;
                    speck.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1.25f * Mathf.Exp(-3.6f * (a * a + b * b)) - .1f)));
                }
                speck.Apply(true, true); made.Add(speck);
                return speck;
            }

            void Go(bool inside)
            {
                Inside = inside;
                ResetWatch();
                white = 1; whirl = 0; stayed = 0;
                if (inside) Hush();
                else
                {
                    Wake();
                    if (chuff) chuff.Stop();
                    if (whistle) whistle.Stop();
                }
            }

            // ---- what can be done
            internal bool Use(bool pressed, KeyCode use, out string hint)
            {
                hint = "";
                if (!Inside || !ready || !Camera.main) return false;
                var eye = Camera.main.transform;
                if (UseTrain(pressed, use, eye, out hint))
                {
                    if (Riding || pressed) watchReady = Time.unscaledTime + .95f;
                    return true;
                }
                // Only visible from the cottage side of the brass arch. Walking through is enough.
                var door = CabaretPlugin.Origin + GlassAt + exitAt - eye.position;
                if (door.z < 0 && door.sqrMagnitude < 3.4f * 3.4f && Vector3.Dot(door.normalized, eye.forward) > .68f)
                {
                    watchReady = Time.unscaledTime + .45f;
                    hint = L.T("К станции через низкую дверь");
                    return true;
                }
                var to = root.TransformPoint(keyAt / GlassScale + new Vector3(0, .06f, -.045f)) - eye.position;
                if (to.magnitude > 2.3f || Vector3.Dot(to.normalized, eye.forward) < .6f)
                {
                    if (door.sqrMagnitude > 1.25f * 1.25f) UseWatch(pressed, use, eye, out hint);
                    return true;
                }
                if (Stamp(0) != 0)
                {
                    if (Stamp(2) == 0)
                        hint = L.F("Останьтесь в шаре • Часы сами пробьют через {0} с", Mathf.Max(1, Mathf.CeilToInt(20 - Since(0))));
                    return true;
                }
                hint = use + L.T("   Повернуть ключ");
                if (pressed) { watchReady = Time.unscaledTime + .95f; NativeCabaretClient.SendGlass("turn"); }
                return true;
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
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Small town: " + e); Clear(); building = false; usedAt = -999; yield break; }
                    yield return now;
                }
                building = false; ready = true;
            }

            static JObject ReadPlan()
            {
                using var stream = typeof(Places).Assembly.GetManifestResourceStream("WinterGlass.plan");
                using var file = new StreamReader(stream);
                return JObject.Parse(file.ReadToEnd());
            }

            IEnumerator Build()
            {
                var reading = Task.Run(() =>
                {
                    var g = new StaticGltf("WinterGlass.town.glb");
                    var all = new Dictionary<string, (Vector3[] v, Vector3[] n, Vector2[] u, int[] t)>();
                    var list = (JArray)g.Document["meshes"];
                    for (int i = 0; i < list.Count; i++)
                    {
                        string name = (string)list[i]["name"]; var (v, n, u, t) = g.MeshArrays(i);
                        var quarters = MeshCut.Quarters(v, t, 26000);
                        if (quarters == null) { all[name] = (v, n, u, t); continue; }
                        // "Town", "Town 1", "Town 2"...: put up together.
                        for (int q = 0; q < quarters.Count; q++) { var (from, own) = quarters[q]; all[q == 0 ? name : name + " " + q] = (MeshCut.Pick(v, from), MeshCut.Pick(n, from), MeshCut.Pick(u, from), own); }
                    }
                    return (g, all, ReadPlan());
                });
                while (!reading.IsCompleted) yield return null;
                var (gltf, shapes, data) = reading.Result;
                plan = data;
                Vector3 At(string id) => new((float)plan[id][0], (float)plan[id][1], (float)plan[id][2]);
                keyAt = At("key"); hearthAt = At("hearth");
                exitAt = At("door") + Vector3.up * ((float)plan["door"][4] * .5f);
                root = new GameObject("Small town").transform;
                root.SetParent(room.transform, false);
                root.localPosition = GlassAt;
                root.localScale = Vector3.one * GlassScale;
                made.Add(root.gameObject);
                Texture2D Sheet(int i, string name)
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    made.Add(t);
                    if (!HallPictures.Load(t, gltf.ImageBytes(gltf.Document["images"][i]), true)) throw new InvalidDataException(name);
                    return t;
                }
                paint = new Material(FestiveShaders.Find("StarlightCabaret/TownPaint", Shader.Find("Standard"))) { name = "Town enamel", mainTexture = Sheet(0, "Town enamel") }; made.Add(paint);
                yield return null;
                paint.EnableKeyword("_EMISSION");
                paint.SetTexture("_EmissionMap", Sheet(1, "Town lamps"));
                paint.SetColor("_EmissionColor", Color.white * 1.05f);
                if (paint.HasProperty("_Glossiness")) { paint.SetFloat("_Glossiness", .16f); paint.SetFloat("_Metallic", .04f); }
                if (paint.HasProperty("_Rows")) paint.SetFloat("_Rows", paint.mainTexture.height / 16);
                // Out of doors there is frost on everything.
                yard = new Material(paint) { name = "Town enamel, frosted" }; made.Add(yard);
                if (yard.HasProperty("_Dust")) yard.SetFloat("_Dust", 1);
                yield return null;
                var meshes = parts = new Dictionary<string, Mesh>();
                foreach (var pair in shapes)
                {
                    var (v, n, u, t) = pair.Value;
                    var m = new Mesh { name = pair.Key, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    m.vertices = v; m.normals = n; m.uv = u; m.triangles = t; m.RecalculateBounds(); m.UploadMeshData(true);
                    made.Add(m); meshes[pair.Key] = m;
                    yield return null;
                }
                Transform Put(string name, Vector3 at, bool shade = false)
                {
                    var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = at;
                    go.AddComponent<MeshFilter>().sharedMesh = meshes[name];
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = name.StartsWith("Town", StringComparison.Ordinal) || name == "Rails" ? yard : paint; r.receiveShadows = true;
                    r.shadowCastingMode = shade ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    return go.transform;
                }
                var floor = new Vector3(0, GlassFloor, 0);
                foreach (string name in new List<string>(meshes.Keys))
                {
                    bool town = name.StartsWith("Town", StringComparison.Ordinal);
                    if (town || name.StartsWith("Cottage", StringComparison.Ordinal)) { Put(name, floor, town); yield return null; }
                }
                var ware = Put("Glassware", floor).GetComponent<MeshRenderer>();
                ware.sharedMaterial = new Material(FestiveShaders.Find("StarlightCabaret/TownGlass", Shader.Find("Sprites/Default"))) { name = "Small glasses" }; made.Add(ware.sharedMaterial); ware.receiveShadows = false;
                shelfTrain = Put("ShelfTrain", floor + new Vector3(.007f, .2135f, -.1635f));
                var works = keyAt / GlassScale;
                key = Put("Key", works + new Vector3(0, .06f, 0));
                gears[0] = Put("GearWide", works + new Vector3(0, .06f, .032f));
                gears[1] = Put("GearSmall", works + new Vector3(.085f, .083f, .032f));
                gears[2] = Put("GearSmall", works + new Vector3(-.052f, .135f, .032f));
                var well = new Vector3((float)plan["tower"][0], 0, (float)plan["tower"][2]) / GlassScale;
                pendulum = Put("Pendulum", well + new Vector3(0, .24f, 0));
                yield return null;
                BuildFloor();
                yield return null;
                BuildLamps(shapes, well);
                yield return null;
                BuildPane();
                yield return null;
                BuildTrain((name, at) => Put(name, at));
                yield return null;
                BuildWeather();
                yield return null;
                BuildFigures();
                yield return null;
                BuildTwins();
            }

            void BuildFloor()
            {
                var ground = new GameObject("Small town footing");
                ground.transform.SetParent(room.transform, false);
                ground.transform.localPosition = GlassAt;
                ground.layer = room.gameObject.layer;
                made.Add(ground);
                foreach (var row in plan["solids"])
                {
                    float N(int i) => (float)row[i];
                    var part = new GameObject("Small town solid") { layer = ground.layer };
                    part.transform.SetParent(ground.transform, false);
                    part.transform.localPosition = new Vector3(N(0), N(1), N(2));
                    part.transform.localRotation = Quaternion.Euler(N(7), N(6), 0);
                    var box = part.AddComponent<BoxCollider>();
                    box.size = new Vector3(N(3), N(4), N(5));
                    CabaretGround.Mark(box, room.transform, global::Materials.Type.Wood);
                }
                var points = (JArray)plan["points"]; var faces = (JArray)plan["faces"];
                var v = new Vector3[points.Count]; var t = new int[faces.Count * 3];
                for (int i = 0; i < v.Length; i++) v[i] = new Vector3((float)points[i][0], (float)points[i][1], (float)points[i][2]);
                for (int i = 0; i < faces.Count; i++) for (int k = 0; k < 3; k++) t[3 * i + k] = (int)faces[i][k];
                var mesh = new Mesh { name = "Small town snow", vertices = v, triangles = t }; made.Add(mesh);
                var snow = new GameObject("Small town snow") { layer = ground.layer };
                snow.transform.SetParent(ground.transform, false);
                var c = underfoot = snow.AddComponent<MeshCollider>(); c.sharedMesh = mesh;
                CabaretGround.Mark(c, room.transform, global::Materials.Type.Snow);
            }

            void Clear()
            {
                ResetWatch();
                dials = null;
                watchChime = null;
                Wake();
                ready = false;
                if (lens) lens.targetTexture = null;
                if (view) view.Release();
                view = null;
                foreach (var o in made) if (o) Destroy(o);
                made.Clear(); lamps.Clear();
                root = key = pendulum = shelfTrain = null; parts = null; yard = null; mist = null; flakes = null; speck = null; paint = warm = null;
                ClearFigures();
                winding = 0; stayed = whirl = white = gale = drift = 0; askedAt = -9;
            }
        }
    }
}
