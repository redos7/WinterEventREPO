using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The normal out-of-bounds check still applies outside the ramp and
        // lighthouse. Allow the same clearance below the new walking surfaces.
        internal static float RecoveryHeight(Vector3 feet)
        {
            if (feet.x >= -34.2f && feet.x <= -26.2f && Mathf.Abs(feet.z + 30.85f) <= 4.5f)
                return -7f;
            if (feet.x >= -26.2f && feet.x <= -17.8f && Mathf.Abs(feet.z + 30.85f) <= 1.2f)
                return -4f + (feet.x + 17.8f) * (3f / 8.4f);
            return -4f;
        }

        sealed class Undertide
        {
            internal Renderer Room, Beacon;
            internal Painting[] Gates;
        }

        sealed class Painting
        {
            internal Vector3 Centre, Normal;
            internal Transform Left, Right, Orbit, Comets;
            internal AudioSource Chime;
            internal float Reach, Width, Opening, Target, Last = -10;
        }

        Undertide BuildCrossing(Transform root, JObject data)
        {
            var gates = (JArray)data["thresholds"];
            var crossing = new Undertide {
                Room = DrawParts(root, "Undertide", data["undertide"]).GetComponent<Renderer>(),
                Beacon = DrawParts(root, "Lighthouse beacon", data["beaconTurn"]).GetComponent<Renderer>(),
                Gates = new Painting[gates.Count]
            };
            crossing.Beacon.transform.localPosition = V(data["beaconAt"]);
            for (int i = 0; i < gates.Count; i++)
            {
                var gate = gates[i];
                var centre = V(gate["at"]);
                float width = (float)gate["width"];
                bool clock = (bool)gate["clock"];
                var facing = Quaternion.Euler(0, (float)gate["yaw"], 0);
                Transform Panel(int j)
                {
                    var panel = DrawParts(root, clock ? "Clock face" : "Painted passage", gate["panels"][j]);
                    panel.localRotation = facing;
                    panel.localPosition = centre + facing * Vector3.right * ((j - .5f) * width);
                    return panel;
                }
                var sound = Emitter(root, centre, 1.2f, 5);
                if (clips.TryGetValue(clock ? "places-teabell" : "places-dial", out var clip))
                    sound.clip = clip;
                sound.volume = .24f;
                var orbit = new GameObject("Portal rim").transform;
                orbit.SetParent(root, false);
                orbit.localPosition = centre;
                orbit.localRotation = facing;
                crossing.Gates[i] = new Painting {
                    Centre = centre, Width = width, Normal = facing * Vector3.forward,
                    Left = Panel(0), Right = Panel(1), Chime = sound, Reach = clock ? 2.85f : 1.64f,
                    Orbit = orbit, Comets = DrawParts(orbit, "Twin comets", data["comets"])
                };
            }
            return crossing;
        }

        // Only the paint contracts. The gap in each wall, the floor behind it
        // and everything seen through it are always in the same world space.
        static float Aperture(Painting gate, Vector3 at)
        {
            Vector3 delta = at - gate.Centre;
            if (Mathf.Abs(delta.y) > 1.65f) return 0;
            float across = Mathf.Abs(delta.x * gate.Normal.z - delta.z * gate.Normal.x);
            float distance = Mathf.Abs(Vector3.Dot(delta, gate.Normal));
            float edge = Mathf.Max(0, across - gate.Width * .5f);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(gate.Reach, .65f, distance + edge * 1.65f));
        }

        void VisitCrossing(Undertide crossing, bool underground, Vector3 eye, float t)
        {
            bool near = underground && eye.x < 1f && eye.z < -18f;
            // SetVisible toggles all active Renderers on the venue. Keep
            // these registered even while culling the interior from above.
            if (crossing.Room.forceRenderingOff == near)
            {
                crossing.Room.forceRenderingOff = crossing.Beacon.forceRenderingOff = !near;
            }
            if (near) crossing.Beacon.transform.localRotation = Quaternion.AngleAxis(t * 31, Vector3.up);
            foreach (var gate in crossing.Gates) gate.Target = near ? Aperture(gate, eye) : 0;

            // Show friends crossing too. A concealed guest in Hide and
            // Seek must never give away their hiding place via the wall.
            if (near && NativeCabaretClient.World?["players"] is JArray players)
            {
                foreach (var player in players)
                {
                    int actor = (int)player["actor"];
                    if (actor == CabaretNetwork.Actor || PartyGame.Concealed(actor) ||
                        (bool?)player["removed"] == true || (bool?)player["role"]?["hidden"] == true ||
                        (bool?)player["role"]?["flying"] == true || (bool?)player["doorway"] == true) continue;
                    var guest = NativeCabaretClient.FindGuest(actor);
                    if (!guest || !guest.gameObject.activeInHierarchy) continue;
                    var at = transform.InverseTransformPoint(guest.position);
                    foreach (var gate in crossing.Gates)
                        gate.Target = Mathf.Max(gate.Target, Aperture(gate, at));
                }
            }
            foreach (var gate in crossing.Gates)
            {
                float open = gate.Target;
                if (near)
                {
                    gate.Orbit.localScale = new Vector3(Mathf.Lerp(.37f, gate.Width*.48f, open),
                        Mathf.Lerp(.37f, 1.21f, open), 1);
                    // Carry the two trails across the sill without a 22 cm jump at the lens.
                    gate.Comets.localPosition = Vector3.forward * Mathf.Clamp(Vector3.Dot(eye - gate.Centre, gate.Normal), -.11f, .11f);
                    gate.Comets.localRotation = Quaternion.AngleAxis(-t * 58 - open * 135, Vector3.forward);
                }
                if (!near && gate.Chime.isPlaying) gate.Chime.Stop();
                if (gate.Opening == open) continue;
                if (open >= .5f && gate.Opening < .5f && t - gate.Last > 5 &&
                    (eye - gate.Centre).sqrMagnitude < 9 && gate.Chime.clip)
                {
                    gate.Last = t;
                    gate.Chime.Play();
                }
                gate.Opening = open;
                gate.Left.localScale = gate.Right.localScale = new Vector3(Mathf.Max(.001f, 1-open), 1, 1);
            }
        }
    }
}
