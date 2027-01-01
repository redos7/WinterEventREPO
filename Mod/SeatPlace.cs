using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// What somebody sits on, as clothes have to know it: where its back is and what of the cloth lies on the seat. For Дед Мороз and
    /// Снегурочка (HostFrost.cs), the Firebird and the Sentinel (FineryKin.cs). Measured from the meshes: the hall's chair
    /// (StarlightCabaret.glb), the garden bench (Grounds/Bench.glb), the train's benches (Excursion carriage), the bar's round chair and its
    /// sofa (Authoring/Bar/room.py).
    internal struct SeatPlace
    {
        /// Stool: nothing behind the sitter (a log, a bar stool). Other: carried by something, nobody has measured what.
        internal enum Is : byte { Nothing, Stool, Other, Chair, Bench, Train, Tub, Sofa }
        internal Is Kind { get; private set; }
        /// In the world: on the seat's surface under the middle of the body; the way the seat faces.
        internal Vector3 At { get; private set; } internal Vector3 Way { get; private set; } internal Vector3 Up { get; private set; }
        /// The ground under it.
        internal float Floor { get; private set; }
        int index; Transform car; Vector3 berth; float asked; bool on;
        internal bool Backed => Kind >= Is.Chair;
        /// Its back goes on to both sides of the sitter: nothing finds room beside it.
        internal bool Wide => Kind != Is.Chair && Kind != Is.Tub;
        /// Metres behind the sitter: y the back's middle at the seat's height, z what it leans by a metre, w how high it is, below 0 without wings.
        internal Vector4 Shape => Kind switch
        {
            Is.Chair => new Vector4(0, -.285f, -.25f, .47f),
            Is.Bench => new Vector4(0, -.286f, -.29f, -.51f),
            Is.Train => new Vector4(0, -.315f, 0, -.37f),
            Is.Tub => new Vector4(0, -.330f, -.07f, -.42f),
            Is.Sofa => new Vector4(0, -.265f, -.24f, -.66f),
            _ => new Vector4(0, -.300f, 0, -.60f)
        };
        /// Beside a chair cloth hangs down to the floor; a bench goes on to both sides, and it hangs over the front edge only.
        internal Vector4 Lay => Kind switch { Is.Chair => new Vector4(.22f, .36f, -.20f, -.02f), Is.Tub => new Vector4(.20f, .32f, -.20f, -.02f), Is.Bench => new Vector4(9, 10, .17f, .28f), Is.Sofa => new Vector4(9, 10, .06f, .17f), _ => new Vector4(9, 10, .09f, .21f) };
        /// A round back: its radius at the seat's height, what that grows by a metre, how far its middle is behind the sitter. 0: straight.
        internal Vector4 Round => Kind == Is.Tub ? new Vector4(.219f, .070f, -.110f, 1) : default;
        /// These four are broad behind, and not their cloth alone: on a garden bench and on the bar's round chairs they sit a hand's breadth further
        /// forward, or slats and back would be in their bodies. (Holding back only the cloth there would lay the robot bare.)
        static bool Broad(int preset) => HostSuits.Guests(preset) || preset == FineryKin.Firebird || preset == FineryKin.Sentinel;
        internal static Vector3 Forward(int preset, int seat, Vector3 at, Quaternion facing)
        {
            if (!Broad(preset) || !CabaretPlugin.Active) return at; var kind = Of(CabaretPlugin.Active.SeatKind(seat));
            return at + facing * Vector3.forward * (kind == Is.Bench ? .05f : kind == Is.Tub ? .07f : 0);
        }
        static Is Of(string what) => what switch { "Chair" => Is.Chair, "Bench" => Is.Bench, "BarChair" => Is.Tub, "BarBench" => Is.Sofa, _ => Is.Stool };

        internal void Left() => on = false;
        internal bool Find(NativeGuestView guest, bool own, int preset = HostSuits.Frost)
        {
            var plugin = CabaretPlugin.Active; int actor = guest ? guest.Actor : own ? CabaretNetwork.Actor : 0; if (!plugin || actor <= 0) return false;
            if (!on || Time.unscaledTime > asked)
            {
                asked = Time.unscaledTime + .2f; var row = NativeCabaretClient.PlayerRow(actor); if (row == null || (bool?)row["tumbling"] == true) return on = false;
                index = row["seat"] is JValue at && at.Type == JTokenType.Integer ? (int)at : -1; car = null; Kind = Is.Other;
                if (index >= 0) Kind = Of(plugin.SeatKind(index));
                else if ((bool?)row["riding"] == true) { if (plugin.TrainBench(actor, out car, out berth)) Kind = Is.Train; }
                else return on = false;
                on = true;
            }
            if (Kind == Is.Train) { if (!car) return on = false; At = car.TransformPoint(berth); Way = car.TransformDirection(new Vector3(-Mathf.Sign(berth.x), 0, 0)); Up = car.up; Floor = At.y - .38f; }
            else if (index >= 0) { if (!plugin.SeatPose(index, out var mark, out var facing, out float surface)) return on = false; mark = Forward(preset, index, mark, facing); Floor = mark.y; At = new Vector3(mark.x, surface, mark.z); Way = facing * Vector3.forward; Up = Vector3.up; }
            return true;
        }
        /// Nobody has measured what is behind him: as if there were something straight, a hand's breadth off, wherever he turns.
        internal void Guess(Transform body, Transform feet) { At = body.position; Up = feet.up; Way = Vector3.ProjectOnPlane(body.forward, Up).normalized; }
        /// The three directions as the shaders want them: metres to the right, up and forward from the seat.
        internal void Axes(out Vector4 right, out Vector4 up, out Vector4 way) { var at = At; Vector4 Of_(Vector3 a) => new(a.x, a.y, a.z, -Vector3.Dot(a, at)); right = Of_(Vector3.Cross(Up, Way)); up = Of_(Up); way = Of_(Way); }
    }
}
