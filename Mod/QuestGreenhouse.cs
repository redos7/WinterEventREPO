using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // Three shared castings rotate on brass seats. Inlet/outlet positions,
        // connectivity and water are entirely the server's.
        sealed class Greenhouse
        {
            readonly int columns;
            readonly float pitch;
            readonly Mesh[] pieces = new Mesh[3];
            readonly MeshFilter[] tiles;
            readonly MeshRenderer[] pipes;
            readonly MeshRenderer inlet, outlet;
            readonly Material dry, wet;
            bool live;

            internal Greenhouse(QuestRooms room, View view, Material brass, Material teal, Material amber)
            {
                var points = view.Points;
                columns = (int)view.Def["puzzle"]["cols"];
                pitch = Vector3.Distance(points[0], points[1]);
                float half = pitch/2;
                var normal = Facing(points[0], view.Centre);
                var rack = new GameObject("Greenhouse waterworks").transform;
                rack.SetParent(room.holder, false);
                rack.SetPositionAndRotation(points[0] + normal*.094f, Quaternion.LookRotation(-normal));
                dry = room.Metal(new Color(.88f,.5f,.19f), new Color(.35f,.125f,.034f));
                wet = room.Metal(new Color(.31f,.7f,.92f), new Color(.08f,.6f,1.2f));
                var trim = new QuestKit(); var backing = new QuestKit();
                var length = new Vector3(columns*pitch, points.Length/columns*pitch, 0);
                var centre = (length - new Vector3(pitch,pitch,0))/2;
                backing.Box(centre+Vector3.forward*.09f, length+new Vector3(.16f,.16f,.048f));
                for (int side = -1; side <= 1; side += 2)
                {
                    trim.Box(centre + new Vector3(0, side*(length.y/2+.036f), .052f), new Vector3(length.x+.12f,.037f,.053f));
                    trim.Box(centre + new Vector3(side*(length.x/2+.036f), 0, .052f), new Vector3(.037f,length.y+.12f,.053f));
                }
                for (int kind = 0; kind < pieces.Length; kind++)
                {
                    var pipe = new QuestKit();
                    void Arm(Vector3 dir)
                    {
                        var along = Quaternion.LookRotation(dir, Vector3.forward);
                        pipe.Cylinder(dir*(half*.5f), along, .058f, half-.002f, 10);
                        pipe.Cylinder(dir*(half-.044f), along, .078f, .043f, 10);
                    }
                    Arm(Vector3.right);
                    if (kind != 0) Arm(Vector3.up);
                    if (kind != 1) Arm(Vector3.left);
                    pipe.Cylinder(Vector3.back*.018f, Quaternion.identity, .105f, .14f, 12);
                    pieces[kind] = pipe.Build("Pipe " + kind);
                    room.owned.Add(pieces[kind]);
                }

                tiles = new MeshFilter[points.Length]; pipes = new MeshRenderer[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    var joint = new GameObject("Quest pipe").transform;
                    joint.SetParent(rack, false); joint.position = points[i] + normal*.094f;
                    tiles[i] = joint.gameObject.AddComponent<MeshFilter>(); tiles[i].sharedMesh = pieces[0];
                    pipes[i] = joint.gameObject.AddComponent<MeshRenderer>(); pipes[i].sharedMaterial = dry;
                    pipes[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var p = joint.localPosition;
                    trim.Cylinder(p+Vector3.back*.099f, Quaternion.identity, .045f, .024f, 6);
                    trim.Cylinder(p+Vector3.forward*.048f, Quaternion.identity, .129f, .018f, 16);
                    for (int side = -1; side <= 1; side += 2)
                        trim.Box(p + new Vector3(side*(half-.041f), half-.041f, .062f),
                            new Vector3(.037f,.037f,.013f), Quaternion.Euler(0,0,45));
                }
                backing.Make(rack, teal, "Glazed tile panel", room.owned);
                trim.Make(rack, brass, "Junction plates", room.owned);
                MeshRenderer Port(string name, int side)
                {
                    var body = new QuestKit(); var arrow = new QuestKit();
                    var axis = Quaternion.Euler(0,90,0);
                    body.Cylinder(Vector3.zero, axis, .083f, pitch*.7f, 12);
                    body.Cylinder(Vector3.right*(side*.15f), axis, .125f, .059f, 12);
                    var port = body.Make(rack, side < 0 ? wet : dry, name, room.owned);
                    for (int k = -1; k <= 1; k += 2)
                        arrow.Box(new Vector3(0,k*.047f,-.104f),new Vector3(.045f,.145f,.029f),Quaternion.Euler(0,0,k*50));
                    arrow.Make(port.transform, amber, "Direction", room.owned);
                    port.SetActive(false);
                    return port.GetComponent<MeshRenderer>();
                }
                inlet = Port("Quest pipe inlet", -1); outlet = Port("Quest pipe outlet", 1);
            }

            internal void Idle()
            {
                if (!live) return;
                for (int i = 0; i < tiles.Length; i++)
                {
                    tiles[i].transform.localRotation = Quaternion.identity;
                    tiles[i].sharedMesh = pieces[0]; pipes[i].sharedMaterial = dry;
                }
                live = false; inlet.gameObject.SetActive(false); outlet.gameObject.SetActive(false);
            }

            internal void Show(JObject state)
            {
                var shapes = (JArray)state["shape"]; var turns = (JArray)state["turn"]; var water = (JArray)state["wet"];
                for (int i = 0; i < tiles.Length; i++)
                {
                    var mesh = pieces[(int)shapes[i]%3];
                    if (tiles[i].sharedMesh != mesh) tiles[i].sharedMesh = mesh;
                    var turn = Quaternion.Euler(0,0,90*((int)turns[i]%4));
                    var t = tiles[i].transform;
                    t.localRotation = live ? Quaternion.RotateTowards(t.localRotation,turn,540*Time.deltaTime) : turn;
                    var finish = (int)water[i] == 1 ? wet : dry;
                    if (pipes[i].sharedMaterial != finish) pipes[i].sharedMaterial = finish;
                }
                if (!live) { live = true; inlet.gameObject.SetActive(true); outlet.gameObject.SetActive(true); }
                int first = (int)state["enter"] * columns, last = (int)state["leave"] * columns + columns-1;
                inlet.transform.localPosition = tiles[first].transform.localPosition + Vector3.left*(.85f*pitch);
                outlet.transform.localPosition = tiles[last].transform.localPosition + Vector3.right*(.85f*pitch);
                var colour = ((bool?)state["flowing"] ?? ((int)water[last] == 1)) ? wet : dry;
                if (outlet.sharedMaterial != colour) outlet.sharedMaterial = colour;
            }
        }
    }
}
