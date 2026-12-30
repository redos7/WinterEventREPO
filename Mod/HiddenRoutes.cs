using Newtonsoft.Json.Linq;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed class ServiceRoute
        {
            internal Transform Mechanism;
            internal Light[] Lamps;
            internal AudioSource Loop, Cue;
            internal bool Underground, Inside;
            internal BoilerLock Lock;
            internal Undertide Crossing;
            internal Vector3 Eyepiece, Aim;
            internal float Last = -20;
        }

        static Light[] PlaceLights(Transform root, JObject data)
        {
            var lamps = (JArray)data["lamps"];
            var lights = new Light[lamps.Count];
            for (int i = 0; i < lamps.Count; i++)
            {
                var source = lamps[i];
                var lamp = new GameObject("Place lantern").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = V(source["at"]);
                lamp.type = LightType.Point;
                lamp.shadows = LightShadows.None;
                lamp.range = (float)source["reach"];
                lamp.color = source["colour"] is JArray c ? new Color((float)c[0], (float)c[1], (float)c[2]) : new Color(1, .622f, .294f);
                lamp.intensity = (float)source["level"];
                lights[i] = lamp;
            }
            return lights;
        }

        ServiceRoute BuildRoute(Site site, JObject data)
        {
            var root = site.Root.transform;
            var at = V(data["pivot"]);
            var route = new ServiceRoute {
                Underground = site.Id == "boiler",
                Lamps = PlaceLights(root, data),
                Loop = root.GetComponentInChildren<AudioSource>()
            };
            if (data["eyepiece"] is JArray lens)
            {
                route.Eyepiece = V(lens);
                route.Aim = V(data["aim"]);
            }
            route.Mechanism = DrawParts(root, route.Underground ? "Pressure needle" : "Clockwork", data["moving"]);
            route.Mechanism.localPosition = at;
            route.Cue = Emitter(root, at, 2, 10);
            if (clips.TryGetValue((string)data["cue"], out var clip)) route.Cue.clip = clip;
            route.Cue.volume = route.Underground ? .47f : .34f;
            if (route.Underground)
            {
                boiler = route;
                route.Lock = BuildLock(root, data);
                route.Crossing = BuildCrossing(root, data);
            }
            else
            {
                rooftop = route;
                BuildClockwork(root,data);
            }
            return route;
        }

        void VisitRoute(ServiceRoute route, Transform eye, float t)
        {
            bool visible = eye && estate.Visible;
            var at = visible ? transform.InverseTransformPoint(eye.position) : Vector3.zero;
            var to = at - route.Mechanism.localPosition;
            // The pond's far side shares this depth. Don't relight the cellars
            // every frame after the underwater view has dimmed them.
            bool sameLevel = visible && (route.Underground ? at.y < .4f && !InWater : at.y > 3.3f);
            foreach (var lamp in route.Lamps)
            {
                var pos = lamp.transform.localPosition;
                bool outside = route.Underground ? pos.y > .5f : pos.y < 3.4f;
                bool on = (outside ? visible : sameLevel) && (pos-at).sqrMagnitude < 16*16;
                if (lamp.enabled != on) lamp.enabled = on;
            }
            if (route.Loop) route.Loop.SetAudible(sameLevel);
            if (route.Underground)
            {
                UpdateLock(route, sameLevel, at, t);
                VisitCrossing(route.Crossing, sameLevel, at, t);
            }
            if (!sameLevel && route.Cue.isPlaying) route.Cue.Stop();
            bool inside = sameLevel && to.sqrMagnitude < (route.Inside ? 16 : 9);
            if (!route.Underground && inside && !route.Inside && t - route.Last > 12 && route.Cue.clip)
            {
                route.Last = t;
                route.Cue.Play();
            }
            route.Inside = inside;
            if (!sameLevel || to.sqrMagnitude > 18*18) return;
            float age = t - route.Last;
            float angle = route.Underground
                ? -58 + 56*route.Lock.Pressure + 4*Mathf.Sin(t*2) + 23*Mathf.Exp(-age*1.5f)*Mathf.Sin(age*14)
                : -(Mathf.Floor(t*2) + Mathf.SmoothStep(0, 1, Mathf.Repeat(t*2, 1)*6))*7.5f;
            route.Mechanism.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }

        const string LeftValve = "StarlightCabaret.boiler.left";
        const string RightValve = "StarlightCabaret.boiler.right";
        ServiceRoute boiler, rooftop;

        sealed class BoilerLock
        {
            internal readonly Transform[] Wheels = new Transform[2];
            internal readonly int[] Solo = new int[2], Previous = new int[2];
            internal Transform Panel;
            internal Vector3 Home;
            internal float Travel, Pressure;
            internal AudioSource Rumble;
            internal bool Ready, Sliding, Open;
        }

        internal static void ValveDefaults(Props defaults, Props current)
        {
            TrainDefaults(defaults,current);
            SkyDefaults(defaults,current);
            foreach (string field in new[]{SortKey,SendKey,ReplyKey,TraceKey,WindKey,NotesKey,CarouselKey,DeerKey,SleighKey})
                if (!current.ContainsKey(field)) defaults[field]=0;
            if (!current.ContainsKey(PointsKey)) defaults[PointsKey] = 0;
            if (!current.ContainsKey(RunKey)) defaults[RunKey] = 0;
            if (!current.ContainsKey(FirstKey)) defaults[FirstKey] = 0;
            if (!current.ContainsKey(ChartKey)) defaults[ChartKey] = 0;
            if (!current.ContainsKey(StarKey)) defaults[StarKey] = 0;
            if (!current.ContainsKey(LeftValve)) defaults[LeftValve] = 0;
            if (!current.ContainsKey(RightValve)) defaults[RightValve] = 0;
        }

        BoilerLock BuildLock(Transform root, JObject data)
        {
            var layout = data["lock"];
            var gate = new BoilerLock {
                Home = V(layout["wall"]), Travel = (float)layout["travel"],
                Panel = DrawParts(root, "Sliding brickwork", data["panel"])
            };
            BuildOrrery(root, data);
            gate.Panel.localPosition = gate.Home;
            gate.Panel.gameObject.layer = gameObject.layer;
            gate.Panel.gameObject.AddComponent<BoxCollider>().size = V(layout["size"]);
            gate.Rumble = Emitter(root, gate.Home, 2, 8);
            if (clips.TryGetValue("places-wagon-groan", out var stone)) gate.Rumble.clip = stone;
            gate.Rumble.pitch = .69f;
            gate.Rumble.volume = .4f;
            for (int i=0; i<2; ++i)
            {
                var wheel = DrawParts(root, i==0 ? "Left valve" : "Right valve", data["wheel"]);
                wheel.localPosition = V(layout["valves"][i]);
                gate.Wheels[i] = wheel;
            }
            return gate;
        }

        static int ValveStamp(BoilerLock gate, int side)
        {
            if (!CabaretNetwork.Online) return gate.Solo[side];
            return CabaretNetwork.Room?.CustomProperties[side==0 ? LeftValve : RightValve] as int? ?? 0;
        }

        static void TurnValve(BoilerLock gate, int side)
        {
            int stamp = WinterNight.Clock;
            if (stamp == 0) stamp = 1;
            if (!CabaretNetwork.Online) { gate.Solo[side] = stamp; return; }
            string key = side==0 ? LeftValve : RightValve;
            CabaretNetwork.Room?.SetCustomProperties(new Props {{key, stamp}}, new Props {{key, 0}});
        }

        static float TurnAge(int now, int stamp)
        {
            if (stamp == 0) return 0;
            int ms = unchecked(now-stamp);
            // Don't replay old mechanisms across a signed timestamp wrap.
            return ms < -2000 ? 3 : Mathf.Max(0, ms*.001f);
        }

        void UpdateLock(ServiceRoute site, bool audible, Vector3 at, float t)
        {
            var gate = site.Lock;
            int now = WinterNight.Clock;
            float age = 3;
            gate.Pressure = 0;
            for (int i=0; i<2; ++i)
            {
                int stamp = ValveStamp(gate,i);
                float elapsed = TurnAge(now,stamp);
                age = Mathf.Min(age, elapsed);
                float amount = Mathf.SmoothStep(0,1,elapsed/.6f);
                gate.Pressure += amount;
                gate.Wheels[i].localRotation = Quaternion.AngleAxis(270*amount, Vector3.forward);
                if (gate.Ready && stamp != 0 && gate.Previous[i] == 0 && audible && elapsed < 2)
                {
                    site.Last = t;
                    site.Cue.transform.localPosition = gate.Wheels[i].localPosition;
                    site.Cue.pitch = i==0 ? .89f : 1.09f;
                    if (site.Cue.clip) site.Cue.Play();
                }
                gate.Previous[i] = stamp;
            }
            float slide = Mathf.SmoothStep(0,1,(age-.6f)/1.6f);
            gate.Panel.localPosition = gate.Home - Vector3.forward*(gate.Travel*slide);
            bool sliding = slide > 0 && slide < 1;
            if (sliding && !gate.Sliding && audible && gate.Rumble.clip) gate.Rumble.Play();
            if (!audible && gate.Rumble.isPlaying) gate.Rumble.Stop();
            gate.Ready = true;
            gate.Sliding = sliding;
            gate.Open = slide >= 1;
            UpdateOrrery(audible, at, now, t);
        }

        internal static bool UseRoute(Vector3 body, bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            var p = instance;
            if (!p || !p.isActiveAndEnabled || p.estate == null || !p.estate.Visible || !Camera.main) return false;
            var eye = Camera.main.transform;
            var at = p.transform.InverseTransformPoint(eye.position);
            var sill = at - MoonDoor.Local;
            if (Mathf.Abs(sill.x) <= MoonDoor.Width + .3f && sill.y > 0 && sill.y < MoonDoor.Height &&
                sill.z >= -2 && sill.z < .45f && !NativeCabaretClient.LibraryAvailable)
            {
                hint = L.T("Библиотека закрыта. Обновите сервер и карту.");
                return true;
            }
            if (p.SkyPilot==Visitor && p.SkyStart!=0)
            {
                hint=p.SkyKeys(pressed,key);
                return true;
            }
            if (p.scope != null && p.scope.Open)
            {
                if (p.scope.Owl) p.ControlOwl(body,pressed);
                else if (p.scope.Follow) p.ControlTrain(body, pressed);
                else if (p.scope.Console) p.ControlOrrery(body, pressed);
                else p.ControlScope(eye, body, pressed);
                return true;
            }
            if (p.threads != null && p.threads.Touch(body, eye, pressed, key, out hint)) return true;
            if (p.workshop != null && p.inLibrary && p.workshop.Take(eye, pressed, key, out hint)) return true;
            if (p.UseClockwork(at,body,eye,pressed,key,out hint)) return true;
            if (p.TryPost(at,body,eye,pressed,key,out hint)) return true;
            if (p.boiler != null && body.y < -.8f)
            {
                if (p.TrySpecial(at,body,eye,pressed,key,out hint)) return true;
                if (p.TryMoonLine(at, body, eye, pressed, key, out hint)) return true;
                if (p.TryOrrery(at, body, eye, pressed, key, out hint)) return true;
                var gate = p.boiler.Lock;
                int found = -1;
                float best = .869f;
                for (int i=0; i<2; ++i)
                {
                    Vector3 wheel = gate.Wheels[i].localPosition;
                    if (body.z > wheel.z+.1f || (wheel-body).sqrMagnitude > 2*2) continue;
                    float score = Vector3.Dot(eye.forward, p.transform.TransformDirection((wheel-at).normalized));
                    if (score > best) { best = score; found = i; }
                }
                if (found < 0) return false;
                bool other = ValveStamp(gate,1-found)!=0;
                if (ValveStamp(gate,found)!=0)
                    hint = !other ? L.T("Первый вентиль открыт. Поверните второй.") :
                        gate.Open ? L.T("Потайной ход открыт") : L.T("Стена справа от котла отодвигается");
                else
                {
                    hint = key + (other ? L.T("   Повернуть второй вентиль") : L.T("   Повернуть вентиль"));
                    if (pressed) TurnValve(gate,found);
                }
                return true;
            }
            if (p.rooftop == null || (body-p.rooftop.Eyepiece).sqrMagnitude > 1.85f*1.85f) return false;
            var aim = p.transform.TransformDirection(p.rooftop.Aim);
            var target = p.transform.TransformDirection(p.rooftop.Eyepiece+.38f*p.rooftop.Aim-at);
            if (Vector3.Dot(eye.forward,target.normalized)<.72f && Vector3.Dot(eye.forward,aim)<.86f) return false;
            hint = key + L.T("   Посмотреть в подзорную трубу");
            if (pressed) { p.OpenScope(eye, key); hint=""; }
            return true;
        }
    }
}
