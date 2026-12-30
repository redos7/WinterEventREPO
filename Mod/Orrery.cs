using Newtonsoft.Json.Linq;
using UnityEngine;
using Props = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Zero means the sky hasn't been sighted. Store all three eight-stop
        // drums in one compare-and-swap so simultaneous turns can't lose a dial.
        const string ChartKey = "StarlightCabaret.orrery";
        const string StarKey = "StarlightCabaret.starOpen";
        const float StarDelay = .55f, StarTravelTime = 1.9f;
        sealed class Orbitarium
        {
            internal int Start, Target, Solo, SoloOpen, Previous;
            internal Transform Model, Chart, Door;
            internal Vector3 Home, Railway;
            internal float Travel, Call = -30;
            internal readonly Transform[] Planets = new Transform[3], Train = new Transform[3];
            internal AudioSource Music, Tick, Whistle, Record;
            internal bool Inside;
            internal Light Headlamp;
            internal Renderer[] VehicleRenderers;
        }

        Orbitarium puzzle;
        int Observed => !CabaretNetwork.Online ? puzzle.Solo :
            CabaretNetwork.Room?.CustomProperties[ChartKey] as int? ?? 0;
        int Opened => !CabaretNetwork.Online ? puzzle.SoloOpen :
            CabaretNetwork.Room?.CustomProperties[StarKey] as int? ?? 0;
        static int Code(JToken stops) => 1 + (int)stops[0] + 8*(int)stops[1] + 64*(int)stops[2];
        static int Stop(int code, int dial) => ((code-1) >> (3*dial)) & 7;
        static Quaternion Heading(int code, int dial) => Quaternion.AngleAxis(-45*Stop(code,dial), Vector3.forward);

        void BuildOrrery(Transform root, JObject data)
        {
            var layout = data["lock"]["stars"];
            var centre = V(layout["centre"]);
            var o = puzzle = new Orbitarium {
                Start = Code(layout["start"]), Target = Code(layout["target"]),
                Home = V(layout["wall"]), Travel = (float)layout["travel"],
                Railway = V(data["railCentre"]),
                Model = DrawParts(root, "Orrery", data["hoops"]),
                Door = DrawParts(root, "Star door", data["starPanel"]),
                Music = Emitter(root, centre, 3, 10), Tick = Emitter(root, centre, 2, 5),
                Record = Emitter(root, V(layout["lens"]), 2, 6)
            };
            o.Model.localPosition = centre;
            o.Model.localRotation = Quaternion.Euler(0,90,0);
            o.Door.localPosition = o.Home;
            o.Door.gameObject.layer = gameObject.layer;
            o.Door.gameObject.AddComponent<BoxCollider>().size = V(layout["size"]);
            // Share the exact same meshes between the brass model and its image
            // in the lens. Only the objective camera sees this second instance.
            o.Chart = Instantiate(o.Model, root, false);
            o.Chart.name = "Celestial chart";
            o.Chart.gameObject.SetActive(false);
            var sun = DrawParts(o.Chart, "Solar disc", data["beacon"]);
            Instantiate(sun, o.Model, false);
            FitTracks(o.Model, o.Chart);
            var globe = GlobeMesh();
            for (int i=0; i<3; ++i)
            {
                var planet = o.Planets[i] = MakePlanet(o.Model,i,globe);
                TurnPlanet(planet,Heading(o.Start,i));
                TurnPlanet(Instantiate(planet, o.Chart, false),Heading(o.Target,i));
                o.Train[i] = i==0 ? DrawParts(root,"Midnight express",data["engine"]) :
                    i==1 ? DrawParts(root,"Snow coach",data["coach"]) : Instantiate(o.Train[1], root, false);
            }
            o.Whistle = Emitter(o.Train[0], Vector3.zero, 1.8f, 6);
            var headlamp = o.Headlamp = new GameObject("Headlight").AddComponent<Light>();
            headlamp.transform.SetParent(o.Train[0], false);
            headlamp.transform.localPosition = new Vector3(0,.23f,.412f);
            headlamp.color = new Color(1,.6f,.18f);
            headlamp.intensity = 1.56f;
            headlamp.range = 1.05f;
            var steam = Smoke(o.Train[0],new Vector3(0,.48f,.133f),8,.61f);
            if (steam)
            {
                var main=steam.main;
                main.startSize=new ParticleSystem.MinMaxCurve(.052f,.094f);
                main.startColor=new Color(.77f,.867f,1,.51f);
                var shape=steam.shape;
                shape.radius=.021f;
                var wind=steam.velocityOverLifetime;
                wind.enabled=false;
            }
            var visible = new System.Collections.Generic.List<Renderer>();
            foreach (var vehicle in o.Train) visible.AddRange(vehicle.GetComponentsInChildren<Renderer>(true));
            o.VehicleRenderers = visible.ToArray();
            // Never leave the three unpositioned meshes at the map origin.
            foreach (var vehicle in o.Train) vehicle.gameObject.SetActive(false);
            BuildMoonLine(root,data);
        }

        void SetChart(int old, int next)
        {
            int stamp = WinterNight.Clock;
            if (stamp==0) stamp=1;
            if (!CabaretNetwork.Online)
            {
                puzzle.Solo = next;
                if (next == puzzle.Target) puzzle.SoloOpen = stamp;
                return;
            }
            var edit = new Props {{ChartKey, next}};
            if (next == puzzle.Target && !NativeCabaretClient.Active) edit[StarKey] = stamp;
            CabaretNetwork.Room?.SetCustomProperties(edit, new Props {{ChartKey, old}});
        }

        void AdvancePlanet(int dial)
        {
            int code = Observed;
            if (code==0 || code==puzzle.Target || scope.Reference) return;
            int step = Stop(code,dial);
            SetChart(code,code+((((step+1)&7)-step) << (3*dial)));
        }

        void UpdateOrrery(bool audible, Vector3 at, int now, float t)
        {
            var o = puzzle;
            int code = Observed;
            bool solved = code == o.Target;
            float age = solved ? TurnAge(now,Opened) : 0;
            o.Door.localPosition = o.Home - Vector3.up*(o.Travel*Mathf.SmoothStep(0,1,(age-StarDelay)/StarTravelTime));
            for (int i=0; i<3; ++i)
            {
                var part = o.Planets[i];
                var dest = Heading(code==0 ? o.Start : code,i);
                if (part.localRotation != dest)
                    TurnPlanet(part,!audible || o.Previous==0 ? dest :
                        Quaternion.RotateTowards(part.localRotation,dest,196*Time.unscaledDeltaTime));
                if (audible && o.Previous!=0 && code!=0 && Stop(o.Previous,i)!=Stop(code,i)
                    && clips.TryGetValue("places-dial",out var click))
                {
                    o.Tick.pitch = i==0 ? 1.25f : i==1 ? 1 : .75f;
                    o.Tick.PlayOneShot(click,.65f);
                }
            }
            if (o.Previous!=code && code!=0)
            {
                if (o.Previous==0 && scope!=null && scope.Open && !scope.Console &&
                    clips.TryGetValue("places-midnight",out var bell)) o.Record.PlayOneShot(bell,.29f);
                if (solved && audible && age<2 && clips.TryGetValue("places-stars",out var music))
                    o.Music.PlayOneShot(music,.47f);
            }
            o.Previous = code;
            bool near = audible && solved && (at-o.Railway).sqrMagnitude < 100;
            bool inside = near && at.z > -20.32f && (at-o.Railway).sqrMagnitude < 18;
            if (o.Train[0].gameObject.activeSelf != near)
            {
                foreach (var vehicle in o.Train) vehicle.gameObject.SetActive(near);
                if (near)
                {
                    // A visibility change can disable the renderers before
                    // the cars are culled. Restore them on the next visit.
                    foreach (var renderer in o.VehicleRenderers) renderer.enabled = true;
                    o.Headlamp.enabled = true;
                }
            }
            if (inside && !o.Inside && t-o.Call>18 && clips.TryGetValue("places-whistle",out var toot))
            {
                o.Call=t;
                o.Whistle.PlayOneShot(toot,.33f);
            }
            o.Inside = inside;
            UpdateMoonLine(near,now,t);
            UpdateSpecial(audible,at,now,t);
        }

        bool TryOrrery(Vector3 at, Vector3 body, Transform eye, bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            Vector3 centre = puzzle.Model.localPosition;
            if ((body-centre).sqrMagnitude > 2.38f*2.38f ||
                Vector3.Dot(eye.forward,transform.TransformDirection((centre-at).normalized))<.72f) return false;
            int code = Observed;
            if (code==0) hint = L.T("Зарисуйте небо в подзорную трубу на крыше");
            else if (code==puzzle.Target) hint = StarDoorHint();
            else
            {
                hint = key + L.T("   Настроить планетарий");
                if (pressed)
                {
                    if (scope==null) scope = MakeScope();
                    scope.Follow = false;
                    scope.Console = true;
                    scope.Reference = false;
                    ScopeFrame(key);
                    scope.Overlay.gameObject.SetActive(true);
                    ChartCaption();
                    hint = "";
                }
            }
            return true;
        }

        string StarDoorHint() => TurnAge(WinterNight.Clock,Opened) < StarDelay + StarTravelTime ?
            L.T("Звёздная дверь опускается") : L.T("Звёздная дверь открыта");

        void ChartCaption()
        {
            if (scope.Status) scope.Status.text = Observed==puzzle.Target ? StarDoorHint() :
                scope.Reference ? (Pad.On ? L.T("Карта неба     ")+Pad.Word("buttonNorth")+L.T(" — вернуться к модели") : L.T("Карта неба     4 — вернуться к модели")) : L.T("Совместите планеты с картой неба");
        }

        void ControlOrrery(Vector3 body, bool pressed)
        {
            // A rebound Interact can also be one of the four controls shown inside the viewer.
            bool chart = WorldKeys.Down(KeyCode.Alpha4) || WorldKeys.Down(KeyCode.Keypad4);
            int dial = -1;
            for (int i=0; i<3; ++i)
                if (WorldKeys.Down(KeyCode.Alpha1+i) || WorldKeys.Down(KeyCode.Keypad1+i)) { dial=i; break; }
            if ((pressed && !chart && dial<0) || WorldKeys.Down(KeyCode.Escape) || (body-puzzle.Model.localPosition).sqrMagnitude>2.42f*2.42f ||
                Observed==0 || (Observed==puzzle.Target && TurnAge(WinterNight.Clock,Opened)>.74f))
            {
                CloseScope();
                return;
            }
            ScopeFrame();
            if (chart) scope.Reference = !scope.Reference;
            if (dial>=0) AdvancePlanet(dial);
            ChartCaption();
        }
    }
}
