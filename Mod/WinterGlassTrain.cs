using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The small train at the size of its passengers. It goes by the room's clock alone (Server/src/winter_glass.rs has
        // the same numbers): eighteen seconds before the house, then a slow lap. Sitting down is the only thing to ask for.
        sealed partial class Town
        {
            const int Lap = 66000, Stand = 18000, Coaches = 3;
            const float Track = .852f, Apart = 17.4f, Front = 6;
            readonly Transform[] cars = new Transform[Coaches + 1];
            readonly List<Transform> axles = new();
            AudioSource chuff, whistle;
            bool stood = true;

            static float Gone(out bool standing)
            {
                int t = (int)(((long)EstateCue.Clock % Lap + Lap) % Lap);
                standing = t < Stand;
                float u = standing ? 0 : (t - Stand) / (float)(Lap - Stand);
                return 360 * u * u * (3 - 2 * u);
            }
            static Vector3 OnTrack(float degrees, float r) =>
                new(r * Mathf.Sin(degrees * Mathf.Deg2Rad), GlassFloor + .142f, r * Mathf.Cos(degrees * Mathf.Deg2Rad));

            void BuildTrain(System.Func<string, Vector3, Transform> put)
            {
                put("Rails", new Vector3(0, GlassFloor, 0));
                axles.Clear();
                for (int i = 0; i <= Coaches; i++)
                {
                    cars[i] = put(i == 0 ? "Engine" : "Coach", default);
                    foreach (float x in new[] { -.074f, .074f })
                    {
                        var w = put("Wheelset", default); w.SetParent(cars[i], false); w.localPosition = new Vector3(x, .031f, 0);
                        axles.Add(w);
                    }
                }
                AudioSource Voice(string name, Transform at, float volume, float reach)
                {
                    var s = new GameObject(name).AddMapSound(); s.transform.SetParent(at, false);
                    s.playOnAwake = false; s.spatialBlend = 1; s.dopplerLevel = 0; s.minDistance = 2; s.maxDistance = reach; s.rolloffMode = AudioRolloffMode.Linear; s.volume = volume;
                    return s;
                }
                chuff = Voice("Small train", cars[0], .5f, 24); whistle = Voice("Small train whistle", cars[0], .5f, 34);
                chuff.clip = EventFoley.Effect("clock", made); chuff.loop = true;
                whistle.clip = CabaretPlugin.Active?.Foley?.WinterCue("winter-room-pipe2");
            }

            void Run()
            {
                float gone = Gone(out bool standing), t = Time.time;
                for (int i = 0; i <= Coaches; i++)
                {
                    float a = gone + Front - Apart * i;
                    cars[i].localPosition = OnTrack(a, Track);
                    cars[i].localRotation = Quaternion.Euler(0, a, 0);
                }
                // Wheels of 31 mm on a circle of 852: 27.5 turns a lap.
                var roll = Quaternion.Euler(0, 0, -gone * Track / .031f);
                foreach (var w in axles) w.localRotation = roll;
                if (standing != stood)
                {
                    stood = standing;
                    if (whistle && whistle.clip) { whistle.pitch = standing ? .84f : 1; whistle.Play(); }
                }
                if (chuff && chuff.clip)
                {
                    if (!standing && !chuff.isPlaying) chuff.Play();
                    if (standing && chuff.isPlaying) chuff.Stop();
                }
                Steam(t, standing);
            }

            bool Riding => (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["riding"] == true;
            /// The coach one stands beside while it stands, or the seat one has.
            bool UseTrain(bool pressed, KeyCode use, Transform eye, out string hint)
            {
                hint = "";
                if (Riding)
                {
                    hint = use + L.T("   Сойти");
                    if (pressed) NativeCabaretClient.SendGlass("ride", 0);
                    return true;
                }
                Gone(out bool standing);
                if (!standing || !cars[1]) return false;
                for (int i = 1; i <= Coaches; i++)
                {
                    var to = cars[i].TransformPoint(new Vector3(0, .09f, 0)) - eye.position;
                    if (to.magnitude > 3.4f || Vector3.Dot(to.normalized, eye.forward) < .55f) continue;
                    hint = use + (WatchRunning ? L.T("   Войти в вагон • Часы забудут место") : L.T("   Войти в вагон"));
                    if (pressed) NativeCabaretClient.SendGlass("ride");
                    return true;
                }
                return false;
            }
        }
    }
}
