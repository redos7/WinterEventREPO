using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        Dawn dawn;
        static readonly Vector3 DawnAt = new(-230, -60, -110);
        internal static bool InDawn(Vector3 world) => FarWest(world) && world.z - CabaretPlugin.Origin.z < -55;
        internal static bool InGarden => instance && instance.dawn is { Inside: true };

        internal static void GardenWind(Vector3 feet, Vector3 incoming, bool launch, ref Vector3 velocity)
        {
            if (instance && instance.dawn is { Ready: true } d && NativeCabaretClient.Implements("dawn_wind"))
                d.Wind(feet - CabaretPlugin.Origin - DawnAt, incoming, launch, ref velocity);
        }

        internal bool DawnStand(out Vector3 at, out Quaternion turn)
        {
            at = DawnAt + (dawn?.Stand ?? Vector3.zero);
            turn = Quaternion.Euler(0, -109, 0);
            return dawn is { Inside: true, Ready: true };
        }

        internal static bool UseDawn(Vector3 local, bool press, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.dawn != null && instance.dawn.Use(local, press, key, out hint);
        }

        // Heights in the plan are at the soles. Only the door is in the estate frame.
        // Server/src/dawn.rs owns the petals, the dawn and the guest's personal marks.
        sealed partial class Dawn : EnamelRoom
        {
            const string Key = "StarlightCabaret.dawn";
            Vector3 entry, spawn, exit, summit, bend;
            Vector3[] buds;
            JObject plan;
            internal Vector3 Stand { get; private set; }
            internal bool Ready { get; private set; }
            internal bool Inside { get; private set; }
            bool building, failed;
            float seen = -100, arrived, summoned = -100;
            Transform feather, sun, stars, pollen, cloud, calling, returnLow, returnHigh;
            Material morning, dust;
            DawnBird bird;
            Light warmth;
            readonly Vector4[] sources = new Vector4[12], colours = new Vector4[12];
            readonly Bud[] flowers = new Bud[5];

            internal Dawn(Places owner) : base(owner) { }
            static int[] Row => CabaretNetwork.Room?.CustomProperties[Key] as int[];
            static int Personal => (int?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["dawn_buds"] ?? 0;
            Vector3 Landing(int i) => i == 4 ? bend : buds[i+1];

            // Keep the launch bounds and trajectory in sync with DawnGarden::wind.
            internal void Wind(Vector3 feet, Vector3 incoming, bool launch, ref Vector3 velocity)
            {
                const float speed = 9f, dt = NativeStockMotor.Step;
                int marks = Personal;
                for (int i = 0; i < buds.Length; ++i)
                {
                    if ((marks & (1 << i)) == 0) continue;
                    var q = feet - buds[i];
                    var delta = Landing(i) - buds[i];
                    var axis = new Vector3(delta.x, 0, delta.z);
                    float length = axis.magnitude;
                    axis /= length;
                    float along = Vector3.Dot(q, axis);
                    var side = new Vector3(q.x, 0, q.z) - axis * along;
                    if (launch)
                    {
                        if (q.x*q.x + q.z*q.z > 1.15f*1.15f || Mathf.Abs(q.y) > .4f) continue;
                    }
                    else if (Vector3.Dot(incoming, axis) < 7.5f || along < -1.2f || along >= length ||
                             side.sqrMagnitude > 2 || q.y < -.5f || q.y >= 13) continue;
                    float u = Mathf.Clamp01((along + 1.2f + speed * dt) / (length + 1.2f));
                    float height = delta.y * u + 6.25f * Mathf.Sin(Mathf.PI * u);
                    velocity = length - along <= .85f ? Vector3.down * 4 :
                        axis * speed - side * 3 + Vector3.up * Mathf.Clamp((height - q.y) / dt, -14, 19);
                    return;
                }
            }
            static int Next(int[] row)
            {
                int i = 0;
                while (i < 5 && row[i] != 0) i++;
                return i;
            }
            static bool Near(Vector3 off, float r, float height = 1.6f) =>
                off.y > -.25f && off.y < height && off.x * off.x + off.z * off.z < r * r;

            internal bool Use(Vector3 local, bool press, KeyCode key, out string hint)
            {
                hint = "";
                if (plan == null || failed || Row is not { Length: >= 6 } row) return false;
                int action = -1;
                if (!Inside)
                {
                    if (!Near(local - entry, .95f) || NativeCabaretClient.InDoorway || PartyGame.Playing || StageRoles.Flying) return false;
                    if (!Ready) hint = L.T("В листве что-то шевелится…");
                    else if (!PlayerController.instance.Crouching) hint = L.T("Под лимонным деревом мерцает перо • Присядьте");
                    else { action = 0; hint = key + L.T("   Коснуться тёплого пера"); }
                }
                else
                {
                    var q = local - DawnAt;
                    int next = Next(row);
                    if (!Ready || Time.unscaledTime - arrived < 2.1f && Near(q - spawn, 3))
                        hint = L.T("Сад первого солнца • Идите за огоньками");
                    else if (Near(q - spawn, 1.65f) || Near(q - exit, 1.65f))
                    { action = 7; hint = key + L.T("   Вернуться в оранжерею"); }
                    else if (Near(q - summit, 1.65f))
                    {
                        if (next < 5) hint = L.F("Ещё спит бутон {0} • Вернитесь по мостам", next + 1);
                        else if (row[5] == 0) { action = 6; hint = key + L.T("   Позвать Жар-птицу"); }
                        else if (PostRules.Age(EstateCue.Clock, row[5]) < 3) hint = L.T("Смотрите на гнездо");
                    }
                    else for (int i = 0; i < 5; i++)
                    {
                        if (!Near(q - buds[i], 1.65f, i == 2 ? 3.1f : 1.6f)) continue;
                        if (i > next) hint = L.F("Ещё спит бутон {0} • Вернитесь по мостам", next + 1);
                        else if ((Personal & (1 << i)) != 0 && NativeCabaretClient.Implements("dawn_wind"))
                            hint = Near(q - buds[i], 1.15f) ? L.T("Прыгните • Ветер перенесёт вас через арку") : L.T("Встаньте в золотой круг и прыгните");
                        else if ((Personal & (1 << i)) != 0) hint = next == 5 ? L.T("Все пять цветов раскрылись • Поднимитесь к гнезду") : L.F("Сад просыпается • Цветы {0}/5", next);
                        else
                        {
                            action = i + 1;
                            hint = key + (i == 2 ? L.T("   Коснуться цветка в прыжке") :
                                i == 1 || i == 3 ? L.T("   Присесть и коснуться цветка") : L.T("   Коснуться цветка"));
                        }
                        break;
                    }
                }
                if (press && action >= 0)
                {
                    if (action == 0 || action == 7) crossing = Time.unscaledTime;
                    if (action == 6) summoned = Time.unscaledTime;
                    NativeCabaretClient.AskProperty(Key + ".use", action);
                }
                return hint.Length > 0;
            }

            internal void Tick()
            {
                var pc = PlayerController.instance;
                if (!pc || !pc.rb || !NativeCabaretClient.Implements("dawn") || Row is not { Length: >= 6 } row)
                {
                    if (Inside) Show(false);
                    if (veil) veil.enabled = false;
                    crossing = summoned = -100;
                    iris = 0;
                    if (feather) feather.gameObject.SetActive(false);
                    if (Ready && Time.unscaledTime - seen > 60) Clear();
                    return;
                }
                if (failed) return;
                if (plan == null) ReadPlan();
                var p = pc.rb.position;
                bool here = NativeCabaretClient.InDoorway && InDawn(p);
                if (Inside != here)
                {
                    if (Time.unscaledTime - crossing < 3)
                    {
                        if (CameraAim.Instance) CameraAim.Instance.SetPlayerAim(Quaternion.Euler(here ? -12 : 0, here ? 0 : 90, 0), true);
                        iris = 1;
                    }
                    crossing = -100;
                    Show(here);
                }
                var off = p - CabaretPlugin.Origin - entry;
                if (here || Near(off, 5.4f, 3)) seen = Time.unscaledTime;
                if (!Ready && !building && Time.unscaledTime - seen < 1) room.StartCoroutine(Prepare());
                if (!Ready) return;
                if (Time.unscaledTime - seen > 60) { Clear(); return; }
                Transition();
                if (Inside && row[5] != 0 && Time.unscaledTime - summoned < 3)
                {
                    // The last bridge arrives side-on. Face the egg once for the caller.
                    var look = root.TransformPoint(new Vector3(0, 28, 0)) - p;
                    if (CameraAim.Instance && look.sqrMagnitude > 1) CameraAim.Instance.SetPlayerAim(Quaternion.LookRotation(look), true);
                    summoned = -100;
                }
                float t = EstateCue.LightSeconds;
                feather.gameObject.SetActive(!Inside && Near(off, 4.7f, 2.8f));
                if (feather.gameObject.activeSelf)
                    FloatKey(feather, entry + new Vector3(-.55f, .44f, .18f), -73, t);
                if (Inside) Animate(t, EstateCue.Clock, row, Personal);
            }

            void Show(bool active)
            {
                Inside = active;
                if (active) arrived = Time.unscaledTime;
                if (Ready) root.gameObject.SetActive(active);
                if (feather) feather.gameObject.SetActive(false);
                lastMarks = -1;
            }

            internal void Clear()
            {
                ClearRoom();
                Ready = false;
                feather = null; bird = null;
                unfurled = false;
                summoned = -100;
                Array.Clear(flowers, 0, flowers.Length);
                lastMarks = -1;
            }

            static Stream Resource(string name) => typeof(Places).Assembly.GetManifestResourceStream("Dawn." + name)
                ?? throw new InvalidDataException("Missing dawn " + name);
            void ReadPlan()
            {
                using var read = new StreamReader(Resource("plan"));
                plan = JObject.Parse(read.ReadToEnd());
                entry = V(plan["entry"]); spawn = V(plan["spawn"]); exit = V(plan["exit"]);
                bend = V(plan["walk"][6]);
                Stand = V(plan["stand"]); summit = V(plan["summit"]); buds = plan["buds"].Select(V).ToArray();
            }

            IEnumerator Prepare()
            {
                building = true;
                var build = Build();
                while (true)
                {
                    try { if (!build.MoveNext()) break; }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[Starlight Cabaret] Dawn garden: " + ex);
                        Clear(); building = false; failed = true; yield break;
                    }
                    yield return build.Current;
                }
                building = false; Ready = true;
                Show(Inside);
            }

            IEnumerator Build()
            {
                var loading = HallWork.Run(HallWork.Drawn, () => Unpack("Dawn.garden"));
                var music = HallWork.Run(HallWork.Drawn, Compose);
                root = Node(room.transform, "Garden of the First Sun", DawnAt);
                made.Add(root.gameObject);
                root.gameObject.SetActive(false);
                foreach (var row in plan["solids"])
                {
                    float D(int i) => (float)row[i];
                    var solid = Node(root, "Branch", V(row));
                    solid.gameObject.layer = room.gameObject.layer;
                    solid.localRotation = Quaternion.Euler(D(7), D(6), 0);
                    var c = solid.gameObject.AddComponent<BoxCollider>();
                    c.size = new Vector3(D(3), D(4), D(5));
                    CabaretGround.Mark(c, room.transform, global::Materials.Type.Wood);
                }
                bark = Paint("StillLand", "Enamel and sandalwood");
                bark.SetFloat("_Cull", 0); bark.SetFloat("_AirFar", 80);
                fire = Paint("HighGlow", "Golden fruit");
                dust = Paint("HighGlow", "Embers of the night");
                night = Paint("StillUnder", "Indigo");
                night.SetFloat("_Level", 500); night.SetFloat("_Murk", 0); night.SetFloat("_Cull", 0);
                night.renderQueue = 2420;
                morning = new Material(night) { name = "The hour of the sun", renderQueue = 2421 };
                made.Add(morning);
                while (!loading.IsCompleted) yield return null;
                foreach (var p in loading.Result)
                {
                    Upload(p);
                    if (p.P.Length > 10000) yield return null;
                }
                foreach (var name in new[] { "Bridges", "Bowers", "Heartwood", "Canopy", "Hanging palaces", "@Midnight", "*Lantern light" })
                    Put(name, root, Vector3.zero);
                Put("@Sunrise", root, Vector3.zero, morning);
                sun = Put("@Sun", root, Vector3.zero);
                Put("*Sun fire", sun, Vector3.zero);
                stars = Put("*Stars", root, Vector3.zero, dust);
                pollen = Put("*Pollen", root, Vector3.zero);
                cloud = Put("@Clouds", root, Vector3.zero);
                calling = Put("*Halo", root, summit);
                feather = Put("Key", room.transform, entry);
                made.Add(feather.gameObject); feather.gameObject.SetActive(false);
                feather.localScale = Vector3.one * .54f;
                Put("*Motes", feather, Vector3.zero);
                Put("*Spark", feather, Vector3.up * .83f);
                returnLow = Put("Key", root, spawn); returnHigh = Put("Key", root, exit);
                foreach (var tr in new[] { returnLow, returnHigh }) Put("*Halo", tr, Vector3.up * .46f);
                for (int i = 0; i < buds.Length; i++) MakeFlower(i);
                MakeProcession();
                warmth = Node(root, "Sunlight", summit + Vector3.up * 4).gameObject.AddComponent<Light>();
                warmth.type = LightType.Point; warmth.shadows = LightShadows.None;
                warmth.range = 18; warmth.color = new Color(1, .65f, .38f);
                yield return null;
                bird = new DawnBird(Node(root, "The golden nest", new Vector3(0, 25, 0)), made);
                while (!music.IsCompleted) yield return null;
                Voices(music.Result);
            }
        }
    }
}
