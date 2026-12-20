using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // A handwheel sits at the exact press point. The stem and gauge are
        // behind it, facing into the room from each of the four corners.
        sealed class Boiler
        {
            sealed class Valve
            {
                internal Transform Needle, Wheel, Signal;
                internal ParticleSystem Steam;
                internal float Pressure, Shown, TurnLeft;
            }

            readonly Valve[] valves;
            readonly Mesh scale;
            readonly Vector3 dial = new Vector3(0, .71f, .066f);
            float low = -1, high;
            bool live;
            static Quaternion Angle(float reading) => Quaternion.Euler(0, 0, (50 - reading) * 2.3f);

            internal Boiler(QuestRooms room, View view, Material brass, Material teal, Material gold)
            {
                var owned = room.owned;
                var iron = room.Metal(new Color(.14f, .16f, .20f), new Color(.019f, .021f, .028f));
                var enamel = room.Metal(new Color(.025f, .08f, .12f), new Color(.004f, .012f, .022f));
                var polished = room.Metal(new Color(.9f,.65f,.29f), new Color(.37f,.17f,.045f));
                var scarlet = room.Metal(new Color(.92f, .115f, .065f), new Color(.29f, .012f, .003f));
                var ivory = room.Metal(new Color(.97f, .94f, .81f), new Color(.9f, .78f, .54f));
                var colours = new Material(Shader.Find("Sprites/Default")); owned.Add(colours);
                var mist = QuestKit.Particles(new Color(.9f, .96f, 1f, .17f), owned);
                scale = new Mesh { name = "Boiler pressure limits" }; owned.Add(scale);
                Band((JArray)view.Def["puzzle"]["band"]);

                var stand = new QuestKit(); var trim = new QuestKit(); var pipe = new QuestKit();
                var upright = Quaternion.Euler(-90, 0, 0); var flat = Quaternion.identity;
                Vector3 Stem(float y) => new Vector3(0, y, .175f);
                stand.Cylinder(Stem(-1.01f), upright, .257f, .08f, 12);
                pipe.Cylinder(Stem(-.34f), upright, .085f, 1.24f);
                stand.Cylinder(Stem(-.91f), upright, .15f, .15f);
                stand.Cylinder(Stem(0), upright, .136f, .29f);
                foreach (float y in new[] { -.956f, -.837f, -.76f, -.2f, -.143f, .143f, .28f, .345f })
                    trim.Cylinder(Stem(y), upright, y < -.8f || Mathf.Abs(y) < .15f ? .166f : .111f, .035f, 12);
                for (int i = 0; i < 6; i++)
                    trim.Cylinder(Stem(-.963f) + Quaternion.Euler(0, i*60, 0) * Vector3.right*.206f, upright, .024f, .026f, 6);
                trim.Cylinder(new Vector3(0, 0, .087f), flat, .068f, .16f);
                trim.Tube(new[] { Stem(-.48f), Stem(-.48f)+Vector3.right*.225f, Stem(-.41f)+Vector3.right*.295f,
                    Stem(.16f)+Vector3.right*.295f, Stem(.245f)+Vector3.right*.38f }, .032f, 10);
                foreach (float y in new[] { -.33f, .08f })
                    stand.Cylinder(Stem(y) + Vector3.right*.295f, upright, .054f, .07f);
                var outlet = Stem(.245f) + Vector3.right*.38f;
                var jet = Quaternion.LookRotation(Vector3.up + Vector3.right);
                trim.Cylinder(outlet, jet, .053f, .07f);
                stand.Cylinder(outlet + jet*Vector3.forward*.035f, jet, .034f, .005f);
                trim.Cylinder(Stem(.35f), upright, .092f, .16f, 8);
                stand.Cylinder(dial + Vector3.forward*.115f, flat, .363f, .182f, 40);
                trim.Cylinder(dial + Vector3.forward*.03f, flat, .374f, .055f, 40);
                trim.Ring(dial, flat, .347f, .018f, 40);
                var face = new QuestKit(); face.Cylinder(dial, flat, .34f, .016f, 40);
                var tick = new QuestKit();
                for (int i = 0; i <= 20; i++)
                {
                    var turn = Angle(i*5);
                    tick.Box(dial + turn*new Vector3(0, .221f, -.014f),
                        new Vector3(i%5 == 0 ? .014f : .008f, i%5 == 0 ? .046f : .023f, .006f), turn);
                }
                var needle = new QuestKit();
                needle.Box(Vector3.up*.108f, new Vector3(.018f, .33f, .013f));
                needle.Cylinder(Vector3.down*.056f, flat, .024f, .014f);
                trim.Cylinder(dial + Vector3.back*.043f, flat, .038f, .03f, 8);
                var wheel = new QuestKit(); var handle = new QuestKit(); var cue = new QuestKit();
                wheel.Ring(Vector3.zero, flat, .216f, .029f, 32, 8);
                for (int i = 0; i < 3; i++)
                    wheel.Box(Vector3.zero, new Vector3(.038f, .41f, .026f), Quaternion.Euler(0, 0, 60*i));
                wheel.Cylinder(Vector3.zero, flat, .064f, .078f);
                handle.Cylinder(Vector3.back*.046f, flat, .042f, .035f, 6);
                handle.Cylinder(new Vector3(0, .215f, -.049f), flat, .037f, .089f);
                // Two downward chevrons point from the instrument to the wheel.
                foreach (float y in new[] { 0, .054f })
                foreach (int side in new[] { -1, 1 })
                    cue.Box(new Vector3(side*.044f, y, 0), new Vector3(.104f, .023f, .014f), Quaternion.Euler(0, 0, side*24));

                valves = new Valve[view.Points.Length];
                view.Marks = new Label[valves.Length];
                for (int i = 0; i < valves.Length; i++)
                {
                    var p = view.Points[i];
                    var normal = Vector3.ProjectOnPlane(view.Centre - p, Vector3.up).normalized;
                    var root = new GameObject("Boiler valve " + (i+1)).transform;
                    root.SetParent(room.holder, false);
                    root.SetPositionAndRotation(p, Quaternion.LookRotation(-normal));
                    var v = valves[i] = new Valve();
                    stand.Make(root, iron, "Cast iron pedestal", owned);
                    trim.Make(root, brass, "Brass fittings", owned);
                    pipe.Make(root, teal, "Riser", owned);
                    face.Make(root, enamel, "Enamel dial", owned);
                    tick.Make(root, ivory, "Graduations", owned);
                    var arc = new GameObject("Working range"); arc.transform.SetParent(root, false);
                    arc.transform.localPosition = dial + Vector3.back*.014f;
                    arc.AddComponent<MeshFilter>().sharedMesh = scale;
                    arc.AddComponent<MeshRenderer>().sharedMaterial = colours;
                    v.Needle = needle.Make(root, ivory, "Pressure needle", owned).transform;
                    v.Needle.localPosition = dial + Vector3.back*.026f;
                    v.Wheel = wheel.Make(root, scarlet, "Vent wheel", owned).transform;
                    handle.Make(v.Wheel, polished, "Crank", owned);
                    v.Signal = cue.Make(root, gold, "Release", owned).transform;
                    v.Signal.gameObject.SetActive(false);
                    view.Marks[i] = room.Text("Manometer", root.TransformPoint(dial + Vector3.down*.173f), normal,
                        new Vector2(.39f, .189f), 1.32f, Color.white);
                    var port = new GameObject("Relief port").transform; port.SetParent(root, false);
                    port.localPosition = outlet; port.localRotation = jet;
                    var steam = v.Steam = port.gameObject.AddComponent<ParticleSystem>();
                    steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = steam.main; main.playOnAwake = false; main.loop = false; main.maxParticles = 30;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.28f, .52f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(.42f, 1.85f); main.gravityModifier = -.15f;
                    main.startSize = new ParticleSystem.MinMaxCurve(.075f, .18f);
                    var emission = steam.emission; emission.enabled = false;
                    var shape = steam.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.radius = .018f; shape.angle = 19;
                    var size = steam.sizeOverLifetime; size.enabled = true;
                    size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
                    steam.GetComponent<ParticleSystemRenderer>().sharedMaterial = mist;
                }
            }

            // One scale mesh shared by all four instruments. The ends of the
            // green arc track the server's actual limits on every difficulty.
            void Band(JArray band)
            {
                if (low == (float)band[0] && high == (float)band[1]) return;
                low = (float)band[0]; high = (float)band[1];
                QuestKit.Dial(scale, .254f, .312f, -115,
                    ((low - 50)*2.3f, new Color(.32f, .65f, 1f)),
                    ((high - 50)*2.3f, new Color(.16f, .96f, .54f)),
                    (115, new Color(1f, .29f, .15f)));
            }

            internal void Idle()
            {
                if (!live) return;
                live = false;
                foreach (var v in valves)
                {
                    v.Needle.localRotation = v.Wheel.localRotation = Quaternion.identity;
                    v.Signal.gameObject.SetActive(false);
                    v.Steam.Clear();
                }
            }

            internal void Show(View view, JObject state)
            {
                Band((JArray)(state["band"] ?? view.Def["puzzle"]["band"]));
                var pressure = (JArray)state["pressure"]; var rates = state["rate"] as JArray;
                float vent = (float?)state["vent"] ?? 14;
                bool paired = (bool?)state["paired"] == true;
                view.Owners = state["owners"] as JArray;
                for (int i = 0; i < valves.Length && i < pressure.Count; i++)
                {
                    var v = valves[i]; float value = (float)pressure[i];
                    float rate = rates != null && i < rates.Count ? (float)rates[i] : 4;
                    if (!live) { v.Shown = value; v.TurnLeft = 0; }
                    // The handwheel responds to accepted drops for every viewer.
                    // A pressure reset from 100 to 50 isn't a turn of the wheel.
                    else if (value < v.Pressure)
                    {
                        bool reset = v.Pressure > 90 && Mathf.Abs(value-50) < 3;
                        if (!reset) v.TurnLeft += 112;
                        v.Steam.Emit(reset ? 25 : 12);
                    }
                    v.Pressure = value;
                    float rise = Mathf.Max(Mathf.Max(15, rate*2), (value - v.Shown)*10);
                    v.Shown = Mathf.MoveTowards(v.Shown, value, Time.deltaTime * (v.Shown > value ? 105 : rise));
                    v.Needle.localRotation = Angle(v.Shown);
                    // Queue turns in the same direction even on rapid presses.
                    if (v.TurnLeft > 0)
                    {
                        float step = Mathf.Min(v.TurnLeft, 390*Time.deltaTime);
                        v.Wheel.Rotate(0, 0, step);
                        v.TurnLeft -= step;
                    }
                    bool hot = value > high, cold = value < low;
                    // Give the stoker time to react without ever asking for a
                    // drop that would take this gauge below its lower limit.
                    // With two stokers the second gauge is across a 5.2 m aisle.
                    // Signal as soon as one turn leaves a safe margin for the walk.
                    bool due = paired ? value >= Mathf.Max(50, low + vent + 1)
                                      : value-vent >= low+.5f && value+rate*1.25f >= high;
                    if (due != v.Signal.gameObject.activeSelf) v.Signal.gameObject.SetActive(due);
                    if (due) v.Signal.localPosition = new Vector3(0, .287f + .012f*Mathf.Sin(Time.time*9), -.04f);
                    int number = hot ? Mathf.CeilToInt(value) : cold ? Mathf.FloorToInt(value) : Mathf.RoundToInt(value);
                    Set(view.Marks[i], number + (hot ? " +" : cold ? " −" : "") + OwnerTag(view.Owners, i),
                        hot ? new Color(1f,.36f,.2f) : cold ? new Color(.5f,.73f,1f) : due ? Gold : Green);
                }
                live = true;
            }
        }
    }
}
