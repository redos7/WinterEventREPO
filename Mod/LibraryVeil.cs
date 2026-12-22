using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace StarlightCabaret
{
    // (2.34.42) The library shares its coordinates with the estate, so a guest inside had the whole estate drawn behind
    // the walls: up to four thousand draws nobody could see. While the exit is out of sight the estate's still models are
    // not drawn at all.
    //   * Hidden a few at a time, over some frames: it is out of sight either way, so nobody sees it go.
    //   * Shown all at once, before the very frame in which the exit comes into view. The list is kept, so this is one
    //     flag for each and no search.
    //   * Only what this class hid is shown again. Guests and anything thrown or lit are never on the list.
    //   * A prop is hidden while it lies out on the estate. One near the door or below is always drawn: it may be carried
    //     in at any moment. Each is looked at again every few frames.
    //   * Another camera that looks at the estate (the operator's broadcast, the host's pictures, a reflection) gets it
    //     whole, and it stays for a second after.
    internal sealed partial class Places
    {
        const float VeilDelay = 1.2f, OtherCamera = 1f, ListAge = 45f, SliceMs = .7f;
        readonly List<Renderer> veiled = new List<Renderer>(), candidates = new List<Renderer>(), looked = new List<Renderer>();
        readonly Stopwatch veilWatch = new Stopwatch();
        sealed class Lying { internal Transform At; internal readonly List<Renderer> Pieces = new List<Renderer>(); internal bool Off; }
        readonly List<Lying> lying = new List<Lying>();
        Transform estateRoot;
        int nextLying;
        int nextChild, nextPiece;
        bool listed, veiling;
        float exitSeenAt = -9, otherSeenAt = -9, listedAt = -999;
        internal static int Veiled => instance ? instance.veiled.Count : 0;
        internal static double UnveilMs; // what the last showing took (for the stand's checks)

        // From deeper than this the stairwell's edge covers the whole opening (moon_stairs.py: radius 1.64 round z 3.8).
        const float ExitDepth = -4f;

        bool ExitInSight(Camera cam, Vector3 eye)
        {
            if (eye.y < ExitDepth) return false;
            GeometryUtility.CalculateFrustumPlanes(cam, doorPlanes);
            var around = opening.bounds; around.Expand(.16f);
            return GeometryUtility.TestPlanesAABB(doorPlanes, around);
        }

        /// Before the main camera draws: whether this frame needs the estate.
        void VeilEstate(Camera cam, Vector3 eye, bool inside)
        {
            float now = Time.unscaledTime;
            if (!inside || ExitInSight(cam, eye)) exitSeenAt = now;
            if (now == exitSeenAt || now - otherSeenAt < OtherCamera) { Unveil(); return; }
            if (now - exitSeenAt < VeilDelay) return;
            veiling = true;
            veilWatch.Restart();
            if (!listed && !ListEstate()) return;
            for (int i = 0; i < 10 && lying.Count > 0; i++)
            {
                var prop = lying[nextLying++ % lying.Count];
                if (!prop.At) continue;
                var at = doorFrame.InverseTransformPoint(prop.At.position);
                bool off = at.y > -.6f && at.x * at.x + at.z * at.z > 14 * 14;
                if (off != prop.Off) Hide(prop, off);
            }
            while (nextPiece < candidates.Count && veilWatch.Elapsed.TotalMilliseconds < SliceMs)
                for (int i = 0; i < 32 && nextPiece < candidates.Count; i++)
                {
                    var piece = candidates[nextPiece++];
                    if (!piece || piece.forceRenderingOff) continue;
                    piece.forceRenderingOff = true;
                    veiled.Add(piece);
                }
        }

        static void Hide(Lying prop, bool off)
        {
            prop.Off = off;
            foreach (var piece in prop.Pieces) if (piece) piece.forceRenderingOff = off;
        }

        /// A camera of somebody else's is about to look at the estate.
        void UnveilFor(Camera cam)
        {
            if (!veiling) return;
            if ((cam.cullingMask & 1) == 0 || VenueSky.PortraitCamera(cam)) return;
            otherSeenAt = Time.unscaledTime;
            Unveil();
        }

        void Unveil()
        {
            if (!veiling && veiled.Count == 0) return;
            if (veiled.Count > 0) veilWatch.Restart();
            foreach (var piece in veiled) if (piece) piece.forceRenderingOff = false;
            if (veiled.Count > 0) UnveilMs = veilWatch.Elapsed.TotalMilliseconds;
            veiled.Clear();
            foreach (var prop in lying) if (prop.Off) Hide(prop, false);
            veiling = false;
            nextPiece = 0;
            // What the evening has built or taken away since is looked up afresh, on the next long stay.
            if (listed && Time.unscaledTime - listedAt > ListAge) { listed = false; nextChild = 0; }
        }

        /// The estate's still models, one branch of the hall after another. True when the list is whole.
        bool ListEstate()
        {
            if (!estateRoot) estateRoot = estate != null && estate.Root ? estate.Root.transform : transform;
            if (nextChild == 0) { candidates.Clear(); lying.Clear(); }
            while (nextChild < estateRoot.childCount)
            {
                if (veilWatch.Elapsed.TotalMilliseconds > SliceMs) return false;
                Branch(estateRoot.GetChild(nextChild++));
            }
            listed = true;
            listedAt = Time.unscaledTime;
            nextPiece = 0;
            return true;
        }

        void Branch(Transform branch)
        {
            // The door itself, whatever the guests are, and whatever they can carry in with them.
            if (branch == doorFrame) return;
            if (branch.name.StartsWith("Native prop ", System.StringComparison.Ordinal))
            {
                var prop = new Lying { At = branch };
                branch.GetComponentsInChildren(true, looked);
                // What is off already belongs to somebody else (a body whose picture is drawn elsewhere).
                foreach (var piece in looked) if (piece is MeshRenderer && !piece.forceRenderingOff) prop.Pieces.Add(piece);
                looked.Clear();
                if (prop.Pieces.Count > 0) lying.Add(prop);
                return;
            }
            if (Loose(branch)) return;
            if (doorFrame.IsChildOf(branch))
            {
                for (int i = 0; i < branch.childCount; i++) Branch(branch.GetChild(i));
                if (branch.TryGetComponent<MeshRenderer>(out var own)) candidates.Add(own);
                return;
            }
            branch.GetComponentsInChildren(true, looked);
            foreach (var piece in looked)
                if (piece is MeshRenderer && !Loose(piece.transform)) candidates.Add(piece);
            looked.Clear();
        }

        static bool Loose(Transform piece)
        {
            for (var t = piece; t; t = t.parent)
            {
                if (t.name.StartsWith("Native ", System.StringComparison.Ordinal) || t.name.StartsWith("Festive ", System.StringComparison.Ordinal) ||
                    t.name == "Snow hits" || t.name == "Snow bursts") return true;
                if (instance && t == instance.estateRoot) return false;
            }
            return false;
        }
    }
}
