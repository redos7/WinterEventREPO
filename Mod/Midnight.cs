using System;
using System.Collections;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        Midnight midnight;
        static readonly Vector3 MidnightAt = new(-230, -60, 210);
        internal static bool InMidnight(Vector3 world) => FarWest(world) && world.z - CabaretPlugin.Origin.z > 155;
        internal static bool OnDial => instance && instance.midnight is { Inside: true };

        internal bool MidnightStand(out Vector3 at, out Quaternion turn)
        {
            at = MidnightAt + new Vector3(4.4f, 0, -9.55f);
            turn = Quaternion.Euler(0, -75, 0);
            return midnight is { Inside: true, Ready: true };
        }

        internal static bool UseMidnight(Vector3 local, bool press, KeyCode key, out string hint)
        {
            hint = "";
            return instance && instance.midnight != null && instance.midnight.Use(local, press, key, out hint);
        }

        sealed partial class Midnight : EnamelRoom
        {
            const string Key = "StarlightCabaret.midnight";
            static readonly Vector3 Door = new(3.65f, .47f, 6.3f), Exit = new(-4.4f, 0, -9.55f);
            static readonly Vector3 Parcel = new(3.77f, .48f, 6.29f);
            static int[] Row => CabaretNetwork.Room?.CustomProperties[Key] as int[];
            static int Marks => NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["finery_progress"] is JArray { Count: > 6 } a ? (int)a[6] : 0;
            internal bool Inside { get; private set; }
            internal bool Ready { get; private set; }
            bool building, failed;
            float seen = -100;
            Transform doorGift, backGift, minute, hour;
            internal Midnight(Places owner) : base(owner) { }

            // Same clock as Server/src/midnight.rs. Avoid a floating-point phase
            // accumulator. Even a guest joining during the last turn sees the same hand.
            static int Age(int start) => start == 0 ? 0 : Math.Max(0, unchecked(EstateCue.Clock - start));
            static int Period(int ms) => ms < 8000 ? 4000 : ms < 20800 ? 3200 : 2600;
            static float Phase(int ms)
            {
                int since = ms < 8000 ? ms : ms < 20800 ? ms - 8000 : ms - 20800;
                return since % Period(ms) / (float)Period(ms);
            }
            static float Until(Vector3 q, int ms)
            {
                float spot = Mathf.Repeat(Mathf.Atan2(q.x, q.z) / (2 * Mathf.PI), 1);
                float phase = Phase(ms);
                // A jump at XII must be signalled before the change of tempo.
                int period = Period(ms);
                return .001f * (spot >= phase ? (spot - phase) * period :
                    (1 - phase) * period + spot * Period(ms + Mathf.RoundToInt((1 - phase) * period)));
            }
            static bool Near(Vector3 q, float r) => q.y > -.35f && q.y < 1.65f && q.x*q.x + q.z*q.z < r*r;

            internal bool Use(Vector3 local, bool press, KeyCode key, out string hint)
            {
                hint = "";
                if ((!Inside && !Near(local - Door, .97f)) || Row is not { Length: >= 5 } row || !NativeCabaretClient.Implements("midnight")) return false;
                int action = -1;
                if (!Inside)
                {
                    if (NativeCabaretClient.InDoorway || PartyGame.Playing || StageRoles.Flying) return false;
                    if (!Ready && !failed) hint = L.T("В коробке тикают часы…");
                    else if (failed) return false;
                    else if (!PlayerController.instance.Crouching) hint = L.T("Подарок тикает • Присядьте у банта");
                    else { action = 0; hint = key + L.T("   Потянуть за золотую ленту"); }
                }
                else
                {
                    var q = local - MidnightAt;
                    int score = row[1];
                    float r = Mathf.Sqrt(q.x*q.x + q.z*q.z);
                    if (Near(q - Exit, 1.65f)) { action = 1; hint = key + L.T("   Вернуться к ёлке в зале"); }
                    else if (row[4] != 0)
                    {
                        int age = Age(row[4]);
                        if (age < 4100) hint = L.T("С Новым годом! • Смотрите на небо");
                        else if (age < 18500) hint = FineryKin.Stands(5) == 1 && FineryKin.Promised(5)
                            ? L.T("Страж полуночи ваш • Заберите у цифры V") : L.T("С Новым годом!");
                        else hint = L.F("Новый круг через {0} с", Mathf.Max(1, (24999 - age) / 1000));
                    }
                    else if (r < 2.4f || r > 9.6f)
                        hint = FineryKin.Stands(5) == 1 && FineryKin.Promised(5)
                            ? L.T("Страж полуночи ваш • Заберите у цифры V")
                            : L.F("Бой курантов {0}/12 • Встаньте между золотыми кольцами", score);
                    else if (Until(q, Age(row[0])) <= .55f)
                        hint = L.F("Прыгайте! • Куранты {0}/12", score);
                    else if (row[2] != 0 && Age(row[2]) < 960 && row[3] == CabaretNetwork.Actor)
                        hint = L.F("Есть! • Куранты {0}/12 • Ваши прыжки {1}/2", score, Mathf.Min(Marks, 2));
                    else if (Time.unscaledTime - duet < 1.26f)
                        hint = L.F("Вместе! • Куранты {0}/12", score);
                    else if (FineryKin.Stands(5) != 0 || FineryKin.Owner || (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["finery_duplicate"] == true)
                        hint = L.F("Перепрыгните стрелку • Куранты {0}/12", score);
                    else hint = L.F("Перепрыгните стрелку • Куранты {0}/12 • Вы {1}/2", score, Mathf.Min(Marks, 2));
                }
                if (press && action >= 0 && Time.unscaledTime - crossing > .7f)
                {
                    crossing = Time.unscaledTime;
                    NativeCabaretClient.AskProperty(Key + ".use", action);
                }
                return true;
            }

            internal void Tick()
            {
                if (failed) return;
                var pc = PlayerController.instance;
                if (!pc || !pc.rb || !NativeCabaretClient.Implements("midnight") || Row is not { Length: >= 5 } row)
                {
                    if (Inside) Show(false);
                    if (doorGift) doorGift.gameObject.SetActive(false);
                    if (veil) veil.enabled = false;
                    crossing = -100; iris = 0;
                    if (Ready && Time.unscaledTime - seen > 60) Clear();
                    return;
                }
                var p = pc.rb.position;
                bool here = NativeCabaretClient.InDoorway && InMidnight(p);
                if (here != Inside)
                {
                    if (Time.unscaledTime - crossing < 3)
                    {
                        if (CameraAim.Instance) CameraAim.Instance.SetPlayerAim(Quaternion.Euler(here ? 4 : 0, here ? 0 : -120, 0), true);
                        iris = 1;
                    }
                    crossing = -100;
                    Show(here);
                }
                var local = p - CabaretPlugin.Origin;
                float distance = (local - Door).sqrMagnitude;
                if (here || distance < 16) seen = Time.unscaledTime;
                if (!Ready && !building && Time.unscaledTime - seen < 1) room.StartCoroutine(Prepare());
                if (!Ready) return;
                if (Time.unscaledTime - seen > 60) { Clear(); return; }
                Transition();
                doorGift.gameObject.SetActive(!Inside && distance < 24);
                var parcel = Inside ? backGift : doorGift;
                if (doorGift.gameObject.activeSelf && !ticking.isPlaying) ticking.Play();
                float tick = EstateCue.LightSeconds;
                float rock = Mathf.Repeat(tick, 2.4f);
                parcel.localRotation = Quaternion.Euler(0, Inside ? 21 : -24, 7 * Mathf.Sin(rock * 29) * Mathf.Exp(-rock * 5));
                if (Inside) Animate(local - MidnightAt, row, tick);
            }

            void Show(bool active)
            {
                if (!active) Dark();
                Inside = active;
                if (Ready) root.gameObject.SetActive(active);
                heardHit = heardFinale = 0;
                duet = -100;
                lastActor = lastCount = 0;
                cue = false;
            }

            internal void Clear()
            {
                Dark();
                ClearRoom();
                Ready = false;
                doorGift = null; backGift = null;
                points = null;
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
                        Debug.LogWarning("[Starlight Cabaret] Midnight: " + ex);
                        Clear(); building = false; failed = true; yield break;
                    }
                    yield return build.Current;
                }
                building = false; Ready = true;
                Show(Inside);
            }

            IEnumerator Build()
            {
                var loading = HallWork.Run(HallWork.Drawn, () => Unpack("Midnight.plaza"));
                var notes = HallWork.Run(HallWork.Drawn, Score);
                root = Node(room.transform, "Midnight Chimes", MidnightAt);
                made.Add(root.gameObject);
                root.gameObject.SetActive(false);
                bark = Paint(FestiveShaders.Find("StarlightCabaret/ClockEnamel", null) ? "ClockEnamel" : "StillLand", "Lacquer, brass and snow");
                bark.SetFloat("_Cull", 0); bark.SetFloat("_AirFar", 88); bark.SetFloat("_Glow", 1.55f);
                bark.SetColor("_Air", new Color(.11f,.15f,.34f));
                fire = Paint("HighGlow", "Fairy lights");
                night = Paint("StillUnder", "Midwinter blue");
                night.SetFloat("_Level", 500); night.SetFloat("_Murk", 0); night.SetFloat("_Cull", 0);
                night.renderQueue = 2420;
                while (!loading.IsCompleted) yield return null;
                foreach (var piece in loading.Result)
                {
                    Upload(piece);
                    if (piece.Name is not ("Gift" or "*Gift" or "Minute" or "Hour")) Put(piece.Name, root, Vector3.zero);
                    if (piece.P.Length > 10000) yield return null;
                }
                var hub = new Vector3(0, 6.8f, 25.36f);
                minute = Put("Minute", root, hub);
                hour = Put("Hour", root, hub + Vector3.forward * .04f);
                doorGift = Put("Gift", room.transform, Parcel);
                made.Add(doorGift.gameObject); doorGift.gameObject.SetActive(false);
                backGift = Put("Gift", root, Exit);
                Put("*Gift", backGift, Vector3.zero);
                Put("*Gift", doorGift, Vector3.zero);
                void Solid(string name, Vector3 at, float yaw, Vector3 size)
                {
                    var tr = Node(root, name, at);
                    tr.gameObject.layer = room.gameObject.layer;
                    tr.localRotation = Quaternion.Euler(0, yaw, 0);
                    var c = tr.gameObject.AddComponent<BoxCollider>();
                    c.size = size;
                    CabaretGround.Mark(c, room.transform, global::Materials.Type.Wood);
                }
                Solid("Dial", Vector3.down * .22f, 0, new Vector3(24, .44f, 24));
                for (int i = 0; i < 48; i++) Solid("Gallery", Radial(i/48f)*11.9f + Vector3.up*2, 360f*i/48,
                    new Vector3(1.64f, 4, .2f));
                MakeHand();
                yield return null;
                while (!notes.IsCompleted) yield return null;
                MakeSounds(notes.Result);
            }
        }
    }
}
