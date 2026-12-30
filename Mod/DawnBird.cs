using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // One bird for everyone. The shell, flight, wing beats and even the wake
    // are functions of the room clock, including for guests arriving mid-flight.
    // Authoring/dawn_bird.py draws the vanes and builds the skin in its rest pose.
    internal sealed class DawnBird
    {
        const float Turn = Mathf.PI * 2;
        readonly Transform stage, shell, bird, throat, head, bill, crown;
        readonly Transform[] quills;
        readonly Transform[] petals = new Transform[10];
        readonly Transform[] trains = new Transform[11], ends = new Transform[11];
        readonly Transform[] eyes = new Transform[2], arms = new Transform[2], wrists = new Transform[2], tips = new Transform[2];
        readonly Material enamel;
        readonly Mesh sparks;
        readonly List<Vector3> centres = new(1344);
        readonly List<Vector2> sizes = new(1344), corners = new(1344);
        readonly List<Color> colours = new(1344);
        readonly List<int> indices = new(2016);
        static readonly Color Flame = new(1, .25f, .039f), Sun = new(1, .62f, .171f), Jade = new(.075f, .87f, .78f);
        static readonly int Tint = Shader.PropertyToID("_Tint");

        static Transform Child(Transform parent, string name)
        {
            var obj = new GameObject(name) { layer = parent.gameObject.layer };
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        static void Paint(Renderer r, Material paint)
        {
            r.sharedMaterial = paint;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal DawnBird(Transform parent, List<Object> owned)
        {
            stage = parent;
            shell = Child(stage, "The first egg");
            bird = Child(stage, "Firebird");
            using var stream = typeof(DawnBird).Assembly.GetManifestResourceStream("Dawn.bird")
                ?? throw new InvalidDataException("Missing Dawn.bird");
            using var r = new BinaryReader(stream);
            if (r.ReadUInt32() != 0x324e5553) throw new InvalidDataException("Invalid SUN2 skin");
            var atlas = new Texture2D(2, 2, TextureFormat.RGB24, true)
                { name = "Silk and gold leaf", filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            owned.Add(atlas);
            if (!ImageConversion.LoadImage(atlas, r.ReadBytes(r.ReadInt32()), true))
                throw new InvalidDataException("Dawn.bird atlas");

            // The double-sided, vertex-painted pass used for the garden below the ice.
            // A zero extinction coefficient leaves the plumage luminous at any distance.
            var fallback = Shader.Find("Sprites/Default");
            enamel = new Material(FestiveShaders.Find("StarlightCabaret/StillUnder", fallback))
                { name = "Bird of dawn", mainTexture = atlas, renderQueue = 2050 };
            owned.Add(enamel);
            if (enamel.HasProperty("_Murk"))
            {
                enamel.SetFloat("_Level", 10000);
                enamel.SetFloat("_Murk", 0);
                enamel.SetFloat("_Cull", 0);
            }

            var named = new Dictionary<string, Transform>();
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Vector3 Point() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            Mesh Read(string title, Transform frame, out Transform[] bones)
            {
                int count = r.ReadInt32(), faces = r.ReadInt32(), joints = r.ReadInt32();
                var p = new Vector3[count];
                var uv = new Vector2[count];
                var c = new Color32[count];
                var weights = new BoneWeight[count];
                bones = new Transform[joints];
                var binds = new Matrix4x4[joints];
                var at = new Vector3[joints];
                for (int i = 0; i < joints; i++)
                {
                    var name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                    int up = r.ReadInt32();
                    at[i] = Point();
                    binds[i] = Matrix4x4.Translate(-at[i]);
                    var bone = Child(up < 0 ? frame : bones[up], name);
                    bone.localPosition = up < 0 ? at[i] : at[i] - at[up];
                    bones[i] = named[name] = bone;
                }
                for (int i = 0; i < count; i++)
                {
                    p[i] = Point();
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    var col = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    c[i] = linear ? (Color32)((Color)col).linear : col;
                    int a = r.ReadByte(), b = r.ReadByte(), t = r.ReadByte();
                    if (t > 127) { (a, b) = (b, a); t = 255 - t; }
                    weights[i] = new BoneWeight { boneIndex0 = a, boneIndex1 = b, weight0 = (255 - t) / 255f, weight1 = t / 255f };
                }
                var tri = new ushort[faces];
                for (int i = 0; i < faces; i++) tri[i] = r.ReadUInt16();
                var m = new Mesh { name = title, vertices = p, uv = uv, colors32 = c };
                owned.Add(m);
                if (joints > 0) { m.bindposes = binds; m.boneWeights = weights; }
                m.SetTriangles(tri, 0);
                return m;
            }
            Transform[] Skin(string title, Transform frame, Bounds bounds)
            {
                var skin = Child(frame, title).gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = Read(title, frame, out var bones);
                skin.bones = bones;
                skin.rootBone = frame;
                skin.quality = SkinQuality.Bone2;
                skin.localBounds = bounds;
                Paint(skin, enamel);
                return bones;
            }
            Skin("Feather mantle", bird, new Bounds(Vector3.zero, Vector3.one * 24));
            throat = named["Throat"]; head = named["Head"]; bill = named["Bill"]; crown = named["Crown"];
            for (int i = 0; i < 2; i++)
            {
                int side = i * 2 - 1;
                eyes[i] = named["Eye" + side]; arms[i] = named["Arm" + side];
                wrists[i] = named["Wrist" + side]; tips[i] = named["Tip" + side];
            }
            for (int i = 0; i < trains.Length; i++)
            {
                trains[i] = named["Train" + (i - 5)];
                ends[i] = named["Tassel" + (i - 5)];
            }
            var petal = Read("Gilded shell", shell, out _);
            for (int i = 0; i < petals.Length; i++)
            {
                var panel = petals[i] = Child(shell, "Shell feather");
                panel.gameObject.AddComponent<MeshFilter>().sharedMesh = petal;
                Paint(panel.gameObject.AddComponent<MeshRenderer>(), enamel);
            }
            quills = Skin("Falling feathers", stage, new Bounds(new Vector3(10, 6, 0), new Vector3(50, 22, 42)));
            var light = new Material(FestiveShaders.Find("StarlightCabaret/HighGlow", fallback))
                { name = "Firebird sparks", renderQueue = 3040 };
            owned.Add(light);
            sparks = new Mesh { name = "Trailing embers" };
            owned.Add(sparks);
            sparks.MarkDynamic();
            var air = Child(parent, "Afterglow");
            air.gameObject.AddComponent<MeshFilter>().sharedMesh = sparks;
            Paint(air.gameObject.AddComponent<MeshRenderer>(), light);
            Tick(0, -1);
        }

        static float Ease(float from, float to, float t) => Mathf.SmoothStep(0, 1, (t - from) / (to - from));
        static float Bow(float cycle) => Ease(8.43f, 8.84f, cycle) * (1 - Ease(9.01f, 9.44f, cycle));

        // A narrow approach takes the bird directly over the balcony. It then
        // circles wide, banks back around the tree, and brakes over the flower.
        static Vector3 Flight(float cycle, out float yaw, out float flight)
        {
            float u = Mathf.Clamp01(cycle / 9.1f);
            float angle = Turn * Mathf.SmoothStep(0, 1, u);
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            flight = Ease(0, .24f, u) * (1 - Ease(.75f, 1, u));
            yaw = -Mathf.Atan2(11 * s * (1 - c), 12 * c) * Mathf.Rad2Deg;
            return new Vector3(5.5f * (1 - c) * (1 - c), 4.4f + flight * (5.6f - .66f * s), -12 * s);
        }

        internal void Tick(float t, float age)
        {
            float open = Ease(.2f, 1.77f, age);
            float reveal = Ease(.72f, 2.42f, age);
            float flare = Ease(.25f, .89f, age) * (1 - Ease(.9f, 2.3f, age));
            float windup = Ease(0, .18f, age) * (1 - Ease(.18f, .51f, age));
            float pulse = Mathf.Sin(t * 1.91f);
            if (enamel.HasProperty(Tint))
            {
                // The shell and the hatchling share one paint. Hand the flash
                // over to the departing sparks before the face comes into view.
                float light = .91f + .23f * open + .085f * pulse + .42f * flare * (1 - Ease(.62f, 1.37f, age));
                enamel.SetColor(Tint, new Color(light, light, light, 1));
            }
            shell.localRotation = Quaternion.Euler(0, t * 6.4f + open * 50 - 8 * windup, 0);
            shell.localScale = Vector3.one * (1 + .014f * pulse - .42f * reveal - .036f * windup);
            for (int i = 0; i < petals.Length; i++)
            {
                float u = age - .086f * (i % 3);
                float rebound = Ease(1.28f, 1.67f, u) * (1 - Ease(1.67f, 2.14f, u));
                float angle = -Ease(.2f, 1.68f, u) * (44 + 2 * (i % 2)) - 5 * rebound;
                petals[i].localRotation = Quaternion.Euler(angle, i * 36, 0);
            }
            bool awake = age >= .63f;
            if (bird.gameObject.activeSelf != awake) bird.gameObject.SetActive(awake);
            float cycle = age < 2.4f ? 0 : Mathf.Repeat(age - 2.4f, 18);
            var centre = Flight(cycle, out float yaw, out float flight);
            if (awake)
            {
                float beat = age * 3.98f;
                // Brake with the shoulders, bow to the balcony, then let the
                // crest catch up. The whole gesture resolves before the gift.
                float bow = Bow(cycle), nod = Bow(cycle - .08f);
                float crest = Bow(cycle - .19f);
                float bob = .15f * Mathf.Sin(beat + 1.84f) + .12f * Mathf.Sin(age * 1.32f);
                centre.y = Mathf.Lerp(1.57f, centre.y + bob - .28f * bow, reveal);
                float dive = 34 * flight;
                bird.localPosition = centre;
                bird.localScale = Vector3.one * (.074f + .926f * reveal);
                bird.localRotation = Quaternion.Euler(-dive + 1.6f * Mathf.Cos(beat) - 3 * bow, yaw + 3 * pulse,
                    -flight * 23 + 2 * Mathf.Sin(age * 1.27f));

                // Gaze drops towards the people beneath the bill. The nod,
                // the crown and the vanes all follow the breast with a delay.
                float call = Ease(1.48f, 1.9f, age) * (1 - Ease(2.03f, 2.52f, age));
                throat.localRotation = Quaternion.Euler(-9 + dive * .42f - 18 * (1 - reveal) - 11 * bow, 4 * pulse * (1 - bow), 0);
                head.localRotation = Quaternion.Euler(-11 + dive * .28f + 14 * call + 3 * Mathf.Sin(beat - .4f) - 6 * nod,
                    11 * Mathf.Sin(age * .92f) * (1 - nod), 4 * Mathf.Cos(age * 1.53f));
                crown.localRotation = Quaternion.Euler(7 * Mathf.Sin(beat - .91f) + dive * .58f + 13 * (nod - crest), 0, pulse * 6);
                bill.localRotation = Quaternion.Euler(-19 * call, 0, 0);
                float blink = Ease(0, .12f, Mathf.Abs(Mathf.Repeat(age + .5f, 4.66f) - 2.33f));
                float sweep = (1 - reveal) * 48 - 9 * Ease(1.14f, 1.63f, age) * (1 - Ease(1.72f, 2.18f, age));
                float lift = 8 + (7 + 18 * flight) * Mathf.Sin(beat) + sweep + 5 * bow;
                for (int i = 0; i < arms.Length; i++)
                {
                    int side = 2 * i - 1;
                    eyes[i].localScale = new Vector3(1, .08f + .92f * blink, 1);
                    // Raise the shoulder first, turn the wrist into the air,
                    // then let the outmost flight feathers yield under load.
                    arms[i].localRotation = Quaternion.Euler(dive, 0, 0)
                        * Quaternion.Euler(33 * flight, -side * (sweep + 4 * flight), lift * side);
                    wrists[i].localRotation = Quaternion.Euler(-5 * flight, -side * sweep,
                        side * (Mathf.Sin(beat - .93f) * (8 + 11 * flight) - 6 + sweep - 3 * nod));
                    tips[i].localRotation = Quaternion.Euler(0, -side * sweep,
                        side * (Mathf.Sin(beat - 1.6f) * (4 + 5 * flight) - 4 - 6 * crest));
                }
                for (int i = 0; i < trains.Length; i++)
                {
                    float fan = (i - 5) * .2f;
                    float wave = beat * .59f - Mathf.Abs(fan);
                    trains[i].localRotation = Quaternion.Euler(-7 * flight + 5 * Mathf.Sin(wave),
                        -fan * (9 + flight * 18), 4 * Mathf.Cos(wave) - 16 * fan * (1 - reveal));
                    ends[i].localRotation = Quaternion.Euler(11 * Mathf.Sin(wave - .92f), 5 * Mathf.Sin(wave),
                        6 * Mathf.Cos(wave - .91f) + fan * 6);
                }
            }
            Wake(t, age, open, flare, centre, cycle);
        }

        // One reused billboard mesh carries the corona, shell glints, escaping
        // sparks, and a trail sampled at the actual positions of earlier beats.
        void Glow(Vector3 p, float radius, Color c, float star = 0)
        {
            int k = centres.Count;
            c.a = star;
            for (int i = 0; i < 4; i++)
            {
                centres.Add(p);
                corners.Add(new Vector2(i == 0 || i == 3 ? -1 : 1, i < 2 ? -1 : 1));
                sizes.Add(new Vector2(radius, 0));
                colours.Add(c);
            }
            indices.Add(k); indices.Add(k + 1); indices.Add(k + 2);
            indices.Add(k); indices.Add(k + 2); indices.Add(k + 3);
        }

        // A line of light runs along each moving vane to its point. Follow
        // the curved centre seam from egg() in Authoring/dawn_bird.py.
        void Kindle(float age)
        {
            for (int i = 0; i < petals.Length; i++)
            {
                float u = age - .049f * (i % 3);
                if (u <= 0 || u >= 1.6f) continue;
                float h = Ease(0, .79f, u);
                float radius = .13f + 1.078f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * h)), .852f) * (1.174f - .34f * h);
                var p = new Vector3(radius * Mathf.Sin(.44f * h), .086f + 2.91f * h, -radius * Mathf.Cos(.44f * h));
                float glint = Ease(0, .18f, u) * (1 - Ease(.85f, 1.6f, u));
                Glow(stage.InverseTransformPoint(petals[i].TransformPoint(p)), .24f + .23f * h, Sun * (.61f * glint), 1);
            }

            // The wash spreads across the nest, then curls up in ten tongues.
            // Keep the near edge low so the emerging bird stays in silhouette.
            float wave = (age - .36f) / 1.51f;
            if (wave <= 0 || wave >= 1) return;
            float power = Ease(0, .14f, wave) * (1 - Ease(.51f, 1, wave));
            float reach = .76f + 4.72f * wave * (2 - wave);
            for (int i = 0; i < 120; i++)
            {
                float a = Turn * i / 120 + .53f * wave;
                float curl = .5f + .5f * Mathf.Cos(Turn * (i % 12) / 12);
                var ray = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float height = .24f + wave * (.67f + 2.1f * curl * curl * (1 + .48f * ray.z));
                var p = ray * (reach + wave * .61f * curl) + Vector3.up * height;
                var heat = Color.Lerp(Flame, Sun, curl * curl) * (power * (.18f + .23f * curl));
                Glow(p, .38f + .32f * curl, heat, i % 12 == 0 ? 1 : 0);
            }
        }

        // Reuse the flight feathers before takeoff. Eight mirrored pairs peel
        // away on different arcs. Sample each arc again for a tapering tail.
        void Scatter(int i, float age)
        {
            var quill = quills[i];
            int pair = i / 2;
            float release = .46f + .035f * (pair % 5) + .02f * (i % 2);
            float u = (age - release) / (1.47f + .09f * ((pair * 3) % 4));
            if (u <= 0 || u >= 1)
            {
                quill.localScale = Vector3.one * .001f;
                return;
            }
            // Every fourth quill carries an eye. Send those to alternating sides.
            float side = (i + pair / 2) % 2 == 0 ? -1 : 1;
            float a = .41f + .26f * pair;
            var ray = new Vector3(side * Mathf.Sin(a), 0, Mathf.Cos(a));
            float rise = 4.65f + .97f * ((pair * 2) % 5);
            Vector3 Arc(float v) => ray * (.66f + 5.08f * v * (1.36f - .36f * v))
                + Vector3.up * (1.68f + v * (rise - (rise + 1.23f) * v));
            float spread = Ease(0, .19f, u) * (1 - Ease(.6f, 1, u));
            quill.localPosition = Arc(u);
            quill.localScale = Vector3.one * Mathf.Max(.001f, (.52f + .07f * (pair % 3)) * spread);
            quill.localRotation = Quaternion.Euler(32 * Mathf.Sin(i + 9 * u), i * 37 + u * 375, -side * (21 + 158 * u));
            var colour = i % 4 == 0 ? Jade : Sun;
            for (int k = 0; k < 6; k++)
            {
                float v = u - .025f * k;
                if (v <= 0) break;
                float f = 1 - k / 6f;
                Glow(Arc(v), .12f + .33f * f, Color.Lerp(Flame, colour, f) * (.48f * f * spread), k == 0 ? 1 : 0);
            }
        }

        void Wake(float t, float age, float open, float flare, Vector3 centre, float cycle)
        {
            centres.Clear(); corners.Clear(); colours.Clear(); sizes.Clear(); indices.Clear();
            bool hatching = age >= 0 && age < 2.4f;
            if (hatching) Kindle(age);
            Glow(Vector3.up * 1.33f, 3.2f + 2 * flare, Flame * (.12f + flare * .34f));
            if (age < .88f)
                Glow(Vector3.up * 3, .62f + .12f * Mathf.Sin(t * 2.7f), Sun * (1 - Ease(.3f, .88f, age)), 1);
            for (int i = 0; i < 48; i++)
            {
                float up = Mathf.Repeat(i * .618f + t * (.29f + .017f * (i % 4)), 1);
                float phase = t * .76f + i * 2.4f + up * 1.37f;
                float r = 1.31f + Mathf.Sin(up * 3.6f) * .51f + 3.64f * flare * up;
                Glow(new Vector3(r * Mathf.Sin(phase), up * (3.48f + 1.82f * flare - 1.58f * open), r * Mathf.Cos(phase)),
                    .071f + .021f * (i % 5), (i % 6 == 1 ? Jade : Sun) * (.85f * Mathf.Sin(up * Mathf.PI)), 1);
            }
            if (age > .72f)
            {
                float scale = bird.localScale.x;
                Glow(centre, 4.54f * scale, Flame * .069f);
                for (int i = 0; i < tips.Length; i++)
                {
                    var tip = tips[i].TransformPoint(new Vector3((i * 2 - 1) * 2.795f, 2.025f, .22f));
                    Glow(stage.InverseTransformPoint(tip), .89f * scale, Sun * .63f, 1);
                }
                Glow(stage.InverseTransformPoint(crown.TransformPoint(new Vector3(0, 1.47f, .54f))), .69f * scale, Sun * .82f, 1);
                Glow(stage.InverseTransformPoint(bird.TransformPoint(new Vector3(0, -.02f, -1.39f))), .46f * scale, Jade * .44f, 1);
            }
            // A feather remembers where it left the bird. While it drifts
            // down it turns on its own shaft, shedding one last glint.
            for (int i = 0; i < quills.Length; i++)
            {
                if (hatching) { Scatter(i, age); continue; }
                float u = Mathf.Repeat(age / 3.65f + i * .618034f, 1);
                float born = age - 3.65f * u;
                float lap = Mathf.Repeat(born - 2.4f, 18);
                if (born < 2.4f || lap > 9.1f && i % 7 != 0)
                {
                    quills[i].localScale = Vector3.one * .001f;
                    continue;
                }
                var origin = Flight(lap, out float direction, out float flying);
                float wind = u * Turn + i;
                float side = i % 2 == 0 ? 1 : -1;
                var drift = new Vector3(side * (2.1f + .56f * (i % 6)) + .91f * Mathf.Sin(wind),
                    -.65f - 3.45f * u + .36f * Mathf.Cos(wind * 2), .75f + .28f * (i % 3) + .73f * Mathf.Cos(wind));
                var p = origin + Quaternion.Euler(0, direction, 0) * drift;
                float size = (.51f + .53f * flying) * Ease(0, .16f, u) * (1 - Ease(.69f, 1, u));
                quills[i].localPosition = p;
                quills[i].localScale = Vector3.one * Mathf.Max(.001f, size);
                quills[i].localRotation = Quaternion.Euler(33 * Mathf.Sin(wind), wind * 95, 60 * side + 46 * Mathf.Cos(wind));
                Glow(p, .47f * size, Sun * (.42f * size), .57f);
            }
            if (cycle > 0 && cycle < 10.7f)
            {
                for (int i = 1; i <= 42; i++)
                {
                    float delay = i * .037f;
                    var p = Flight(cycle - delay, out float heading, out float then);
                    float strength = then * (1 - i / 43f);
                    if (strength < .01f) continue;
                    var side = Quaternion.Euler(0, heading, 0) * Vector3.right;
                    for (int k = -1; k < 2; k++)
                    {
                        float wave = Mathf.Sin((age - delay) * 4.32f + k);
                        var plume = p + side * (k * 2.78f + .24f * wave) + Vector3.up * (.68f * wave - 1.65f * delay - .32f);
                        Glow(plume, .48f + .48f * strength, (k == 0 ? Sun : Flame) * (.23f * strength));
                        Glow(plume + side * (.83f * wave + .28f) + Vector3.up * Mathf.Sin(i * 2.03f + t), .23f,
                            (i % 5 == 0 ? Jade : Sun) * strength, .9f);
                    }
                }
            }
            sparks.Clear();
            sparks.SetVertices(centres); sparks.SetColors(colours); sparks.SetUVs(0, corners); sparks.SetUVs(1, sizes);
            sparks.SetTriangles(indices, 0, false);
            sparks.bounds = new Bounds(new Vector3(10, 6, 0), new Vector3(50, 22, 42));
        }
    }
}
