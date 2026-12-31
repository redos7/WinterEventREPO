using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The grove and the library share the very same floor. Only an approach
    // from the south into the opening changes which space the walker occupies.
    internal static class MoonDoor
    {
        internal static readonly Vector3 Local = new Vector3(-42.25f, -.31f, 24.35f);
        internal static readonly Rect SnowCut = new Rect(Local.x-1.64f, Local.z+3.8f-1.64f, 3.28f, 3.28f);
        internal const float Width = .95f, Height = 2.6f;
        internal const float OutsideScale = 1, EntranceHalfWidth = Width, EntryLimit = Width + .000002f;
        internal static float ScaleAt(Vector3 worldFeet) => 1;
        internal static Vector3 EyeAt(Vector3 worldFeet, Vector3 worldEye) => worldEye;

        internal const float HalfRoom = 3.75f, Depth = 7.9f, Shelf = .2f;
        const float Radius = .2f;
        internal static readonly Rect[] Furniture = ReadFurniture();
        static readonly Rect[] Contacts = System.Array.ConvertAll(Furniture, r => Rect.MinMaxRect(
            r.xMin - Radius, r.yMin - Radius, r.xMax + Radius, r.yMax + Radius));

        static Rect[] ReadFurniture()
        {
            using var resource = typeof(MoonDoor).Assembly.GetManifestResourceStream("MoonDoor.furniture");
            using var reader = new StreamReader(resource);
            var rows = JsonConvert.DeserializeObject<float[][]>(reader.ReadToEnd());
            return System.Array.ConvertAll(rows, row => Rect.MinMaxRect(row[0], row[1], row[2], row[3]));
        }

        static float Slide(float before, float target, float low, float high) =>
            before <= low ? Mathf.Min(low, target) : before >= high ? Mathf.Max(high, target) : target;

        // Use the crossing point, not the end of a diagonal movement tick.
        // Allow for rounding when subtracting the sill at either edge.
        internal static bool Enters(Vector3 before, Vector3 after, Vector3 sill)
        {
            if (before.z >= sill.z || after.z < sill.z) return false;
            float t = (sill.z - before.z) / (after.z - before.z);
            float x = before.x + (after.x - before.x) * t;
            return Mathf.Abs((float)x - sill.x) <= EntryLimit;
        }

        internal static bool Fits(float y, float half) => y - half >= -.25f && y + half <= Height;

        // Mirror Server/src/doorway.rs. At a crossing neither position nor
        // velocity changes. Only contact with a closed wall stops the walker.
        internal static void Step(Vector3 before, float half, ref Vector3 position, ref Vector3 velocity, ref bool inside)
        {
            if (inside && Places.Elsewhere(before)) return;
            var door = CabaretPlugin.Origin + Local;
            if (!inside && !Enters(before, position, door)) return;
            var p = position - door;
            bool open = (!inside || Mathf.Abs(p.x) <= EntryLimit) && Fits(p.y, half);
            if (open && (!inside || p.z < 0)) { inside = !inside; return; }
            if (!inside || p.y - half < -.25f) return;
            const float side = HalfRoom - Shelf - Radius;
            float x = Mathf.Clamp(position.x, door.x - side, door.x + side);
            float z = Mathf.Clamp(position.z, door.z + (open ? 0 : Radius), door.z + (Depth - Radius));
            // Resolve the two components in the same order on each replay.
            foreach (var r in Contacts)
                if (before.z > door.z + r.yMin && before.z < door.z + r.yMax)
                    x = Slide(before.x, x, door.x + r.xMin, door.x + r.xMax);
            foreach (var r in Contacts)
                if (x > door.x + r.xMin && x < door.x + r.xMax)
                    z = Slide(before.z, z, door.z + r.yMin, door.z + r.yMax);
            if (x != position.x) { position.x = x; velocity.x = 0; }
            if (z != position.z) { position.z = z; velocity.z = 0; }
        }
    }

    // Older adapters send the doorway flag only on the reliable room channel.
    // If motion gets there first, retain a crossing between two consecutive
    // server poses until a room update covers that tick. Never change a pose.
    internal struct MoonDoorHistory
    {
        Vector3? previous;
        ulong crossedAt;
        bool entered;

        internal bool? Resolve(bool? motor, bool? room, ulong tick, ulong roomTick,
            Vector3 position, bool crouched, bool walking)
        {
            if (motor.HasValue || !room.HasValue || !walking)
            {
                this = default;
                return motor ?? room;
            }
            if (roomTick >= crossedAt) crossedAt = 0;
            bool inside = crossedAt > 0 ? entered : room.Value;
            var door = CabaretPlugin.Origin + MoonDoor.Local;
            var p = position - door;
            if (tick > roomTick && previous is Vector3 from && (position - from).sqrMagnitude < 4 &&
                MoonDoor.Fits(p.y, crouched ? .5f : .85f) &&
                (inside ? from.z >= door.z && p.z < 0 && Mathf.Abs(p.x) <= MoonDoor.EntryLimit
                        : MoonDoor.Enters(from, position, door)))
            {
                crossedAt = tick;
                entered = inside = !inside;
            }
            previous = position;
            return inside;
        }
    }

    internal sealed partial class Places
    {
        const int LibraryLayer = 29;
        const float HalfDoor = MoonDoor.Width, DoorTop = MoonDoor.Height;
        Transform doorFrame, exteriorFrame;
        MeshRenderer library, cranes, opening;
        MeshRenderer[] interior;
        Transform minuteHand, hourHand, pendulum, redPlanet, bluePlanet;
        Camera throughDoor, doorViewer;
        LibraryAcoustics libraryAcoustics;
        RenderTexture doorImage;
        Vector3 previousVisitor;
        bool haveVisitor, inLibrary, eyeEntered;
        Vector3 previousEye;
        internal static bool UnderLibraryRoof => instance && instance.inLibrary;
        GameObject libraryWalls;
        readonly Plane[] doorPlanes = new Plane[6];
        readonly List<Renderer> guestPieces = new List<Renderer>();
        readonly List<(Renderer piece, int layer)> atSill = new();
        readonly List<Renderer> branches = new List<Renderer>();
        readonly List<(Renderer piece, int layer, bool off, ShadowCastingMode shadows)> changedPieces = new();

        System.Collections.IEnumerator BuildDoor()
        {
            yield return LoadPlaceArt("moondoor");
            doorFrame = new GameObject("Moon door").transform;
            doorFrame.SetParent(transform, false);
            doorFrame.localPosition = MoonDoor.Local;
            libraryAcoustics = new LibraryAcoustics(doorFrame);
            exteriorFrame = ArtPart(doorFrame, "Moon door surround", "frame");
            library = ArtPart(doorFrame, "Library of winter nights", "library").GetComponent<MeshRenderer>();
            cranes = ArtPart(doorFrame, "Paper cranes", "birds").GetComponent<MeshRenderer>();
            cranes.transform.localPosition = new Vector3(0, 3.1f, 3.8f);
            hourHand = ArtPart(doorFrame, "Hour hand", "hour");
            minuteHand = ArtPart(doorFrame, "Minute hand", "minute");
            pendulum = ArtPart(doorFrame, "Brass pendulum", "pendulum");
            hourHand.localPosition = new Vector3(2.74f, 1.89f, 7.048f);
            minuteHand.localPosition = new Vector3(2.74f, 1.89f, 7.016f);
            pendulum.localPosition = new Vector3(2.74f, 1.405f, 7.143f);
            redPlanet = ArtPart(doorFrame, "Inner planet", "vermilion");
            bluePlanet = ArtPart(doorFrame, "Outer planet", "azure");
            redPlanet.localPosition = bluePlanet.localPosition = new Vector3(.271f, 1.31666f, 7.07626f);
            var study = ArtPart(doorFrame, "Astronomer’s instruments and furnishings", "study");
            interior = new[] { library, study.GetComponent<MeshRenderer>(), cranes, hourHand.GetComponent<MeshRenderer>(),
                minuteHand.GetComponent<MeshRenderer>(), pendulum.GetComponent<MeshRenderer>(),
                redPlanet.GetComponent<MeshRenderer>(), bluePlanet.GetComponent<MeshRenderer>() };
            yield return BuildStarTide();
            libraryLight = new LibraryLight(this);
            DrawInterior(false);
            // The trees are separate renderers. Their trunks stay outdoors
            // but the two nearest crowns reach through the library wall.
            foreach (Transform child in transform)
                if (Grounds.IsTree(child) && child.TryGetComponent<MeshRenderer>(out var tree)
                    && tree.bounds.Intersects(library.bounds)) branches.Add(tree);

            // Offline visits use the game's rigidbody controller. The event
            // server and its client prediction have their own per-player walls.
            libraryWalls = new GameObject("Library walls");
            libraryWalls.transform.SetParent(doorFrame, false);
            libraryWalls.SetActive(false);
            void Wall(float x, float z, float width, float depth)
            {
                var box = libraryWalls.AddComponent<BoxCollider>();
                box.center = new Vector3(x, 2.5f, z);
                box.size = new Vector3(width, 5, depth);
            }
            const float side = MoonDoor.HalfRoom - MoonDoor.Shelf;
            Wall(0, MoonDoor.Depth + .1f, MoonDoor.HalfRoom * 2, .2f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Wall(sign * (side + .1f), MoonDoor.Depth / 2, .2f, MoonDoor.Depth);
                Wall(sign * (side + HalfDoor) / 2, -.1f, side - HalfDoor, .2f);
            }
            foreach (var r in MoonDoor.Furniture) Wall(r.center.x, r.center.y, r.width, r.height);
            yield return null;
            BuildStairs();
            yield return null;

            // A single opaque, depth-tested face at the opening. Its four
            // corners correspond exactly to the four rays of the off-axis view.
            var mesh = new Mesh { name = "Moon door aperture" };
            mesh.vertices = new[] { new Vector3(-HalfDoor,0,0), new Vector3(-HalfDoor,DoorTop,0),
                                    new Vector3(HalfDoor,DoorTop,0), new Vector3(HalfDoor,0,0) };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0,1,2, 0,2,3 };
            opening = Pane("Through the moon door", mesh);
            exteriorFrame.localScale = opening.transform.localScale = Vector3.one * MoonDoor.OutsideScale;
            throughDoor = Lens("Moon door lens", 0, LibraryLayer);
            Camera.onPreCull += LookThroughDoor;
            Camera.onPostRender += RestoreDoor;
        }

        void UnbindDoor()
        {
            libraryAcoustics?.Dispose();
            SetStairFloor(false);
            Unveil();
            Camera.onPreCull -= LookThroughDoor;
            Camera.onPostRender -= RestoreDoor;
            if (doorViewer) RestoreDoor(doorViewer);
            if (throughDoor) throughDoor.targetTexture = null;
            if (doorImage) doorImage.Release();
            if (skyView) skyView.targetTexture = null;
            if (skyImage) skyImage.Release();
        }

        void TrackVisitor(Vector3 eye)
        {
            bool online = NativeCabaretClient.Active;
            if (online) inLibrary = NativeCabaretClient.InLibrary;
            else
            {
                var pc = PlayerController.instance;
                // The menu and free cameras can have an unrelated controller
                // in the scene. Use the body only for a first-person view.
                var p = pc && pc.rb ? doorFrame.InverseTransformPoint(pc.rb.position) : eye;
                if ((eye - p).sqrMagnitude > 9) p = eye;
                if (!haveVisitor || (p - previousVisitor).sqrMagnitude > 4) inLibrary = false;
                else if (p.z < 0 && p.y >= -.25f) inLibrary = false;
                else if (MoonDoor.Enters(previousVisitor, p, Vector3.zero) && p.y >= -.25f && p.y <= DoorTop)
                    inLibrary = true;
                previousVisitor = p;
            }
            haveVisitor = !online;
            SetStairFloor(inLibrary);
            if (libraryWalls.activeSelf != (!online && inLibrary)) libraryWalls.SetActive(!online && inLibrary);
            // The eye can lead the capsule through the frame by a few cm.
            // Follow it only while straddling the sill, never on a walk round.
            if (eye.z < 0 || eye.z > .4f || Mathf.Abs(eye.x) > MoonDoor.EntryLimit || eye.y < 0 || eye.y > DoorTop)
                eyeEntered = false;
            else if ((eye - previousEye).sqrMagnitude < 1 && MoonDoor.Enters(previousEye, eye, Vector3.zero))
                eyeEntered = true;
            previousEye = eye;
        }

        bool WithinOpening(Camera cam, Vector3 eye)
        {
            const float half = MoonDoor.EntranceHalfWidth, top = DoorTop * MoonDoor.OutsideScale;
            if (eye.z >= 0 || eye.z < -1.5f || Mathf.Abs(eye.x) > MoonDoor.EntryLimit || eye.y <= 0 || eye.y > top) return false;
            if (-eye.z < cam.nearClipPlane * 1.6f) return true;
            // As the doorway fills the picture the texture would magnify.
            // Switch to the real room as soon as all four rays fit through.
            for (int i=0; i<4; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(i & 1, i >> 1, 0));
                var d = doorFrame.InverseTransformDirection(ray.direction);
                if (d.z <= 0) return false;
                var point = eye - d * (eye.z / d.z);
                if (Mathf.Abs(point.x) >= half || point.y <= 0 || point.y >= top) return false;
            }
            return true;
        }

        void DrawInterior(bool visible, int layer = 0)
        {
            foreach (var piece in interior)
                if (piece)
                {
                    if (piece.gameObject.layer != layer) piece.gameObject.layer = layer;
                    piece.forceRenderingOff = !visible;
                }
        }

        void LookThroughDoor(Camera cam)
        {
            if (!isActiveAndEnabled || cam == throughDoor || doorViewer || !doorFrame) return;
            if (cam != Camera.main) { UnveilFor(cam); return; }
            if (!opening.enabled || (estate != null && !estate.Visible)) { Unveil(); viewInside = false; return; }
            // Behind the globe's glass and under the ice there is no door to look through, wherever the eye passes.
            if (InWater || InTown || Filmed || InGarden || OnDial) { Unveil(); viewInside = eyeEntered = haveVisitor = false; return; }
            var eye = doorFrame.InverseTransformPoint(cam.transform.position);
            TrackVisitor(eye);
            if (!inLibrary && revealStarted >= 0) CloseVault();
            // An old world can share the base map hash but have no library floor.
            // Leave the view in the grove until the host has the doorway.
            if (!NativeCabaretClient.LibraryAvailable)
            {
                Unveil();
                viewInside = false;
                opening.forceRenderingOff = true;
                return;
            }
            bool insideView = (inLibrary && (eye.z >= 0 || eye.y < -.25f)) || eyeEntered;
            VeilEstate(cam, eye, insideView);
            viewInside = insideView;
            doorViewer = cam;
            // When the lens itself is in the opening the display surface
            // would be clipped. Draw the same meshes at full resolution here.
            bool direct = insideView || WithinOpening(cam, eye);
            bool window = !direct && eye.z < -.001f && eye.sqrMagnitude < 90 * 90;
            if (window)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, doorPlanes);
                window = GeometryUtility.TestPlanesAABB(doorPlanes, opening.bounds);
            }
            DoorGuests(direct, window);
            if (!direct && !window) return;
            cranes.transform.localRotation = Quaternion.Euler(0, Time.time * 13f, 0);
            var time = System.DateTime.Now.TimeOfDay;
            hourHand.localRotation = Quaternion.Euler(0, 0, -30 * (float)time.TotalHours);
            minuteHand.localRotation = Quaternion.Euler(0, 0, -6 * (float)time.TotalMinutes);
            // Small-angle pendulum with a 75 cm rod.
            pendulum.localRotation = Quaternion.Euler(0, 0, 7.2f * Mathf.Sin(Time.time * 3.61f));
            // The two brass ellipses on the star atlas are circular orbits
            // inclined by acos(.9) and acos(.3) to the viewer.
            redPlanet.localRotation = Quaternion.Euler(25.842f, 0, 128f + Time.time * 39f);
            bluePlanet.localRotation = Quaternion.Euler(72.542f, 0, -28f + Time.time * 17.7f);
            if (direct)
            {
                // The eye sees into the room a fraction before the body
                // crosses. Remove the snow from this view only.
                if (cutBank && drift) drift.sharedMesh = cutBank;
                OpenPlain(true);
                if (inLibrary) StarTide(cam, eye);
                libraryLight.Show(this, cam, eye, 0);
                DrawInterior(true);
                foreach (var tree in branches)
                    if (tree && !tree.forceRenderingOff)
                    {
                        // The snow through the exit stays in the shade of
                        // the same trees even when the branches are hidden.
                        var shadows = tree.shadowCastingMode;
                        changedPieces.Add((tree, tree.gameObject.layer, false, shadows));
                        if (shadows == ShadowCastingMode.Off) tree.forceRenderingOff = true;
                        else tree.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                return;
            }

            // Off-axis frustum with its near plane on the physical posts.
            if (!doorImage) doorImage = ViewTexture(throughDoor, opening, 768, 1024);
            throughDoor.transform.localPosition = eye;
            throughDoor.nearClipPlane = -eye.z;
            throughDoor.farClipPlane = 12 - eye.z;
            float half = HalfDoor;
            throughDoor.projectionMatrix = Matrix4x4.Frustum(-half - eye.x, half - eye.x,
                -eye.y, DoorTop - eye.y, -eye.z, 12 - eye.z);
            DrawInterior(true, LibraryLayer);
            try
            {
                libraryLight.Show(this, throughDoor, eye, LibraryLayer);
                throughDoor.Render();
            }
            finally
            {
                libraryLight.Hide();
                RestoreLensGuests();
                DrawInterior(false);
                foreach (var kept in changedPieces) if (kept.piece) kept.piece.forceRenderingOff = true;
            }
            opening.forceRenderingOff = false;
        }

        bool viewInside;
        /// Whether a guest's name belongs in this view. The door is a picture of another room at the same coordinates:
        /// across it, a name is shown only when the line to the head goes through the opening, and whoever stands on
        /// the snow behind the picture has none in it.
        internal static bool NameInView(Vector3 camera, Vector3 head, bool guestInside)
        {
            var p = instance;
            if (FarWest(camera) || FarWest(head)) return FarWest(camera) && FarWest(head) && InFilm(camera) == InFilm(head) && InDawn(camera) == InDawn(head) && InMidnight(camera) == InMidnight(head);
            if (!OnHigh && guestInside && p && p.road != null && p.road.Veiled(head)) return false;
            if (OnHigh || guestInside && Aloft(head)) return (head - camera).sqrMagnitude < (OnHigh ? 45 * 45 : 9 * 9);
            if (InWater || guestInside && UnderIce(head)) return InWater && (Below(head) || OwnWater(head).y < 0 && (OwnWater(head).x * OwnWater(head).x + OwnWater(head).z * OwnWater(head).z) < 64);
            if (!p || !p.doorFrame) return guestInside == NativeCabaretClient.InLibrary;
            Vector3 eye = p.doorFrame.InverseTransformPoint(camera), at = p.doorFrame.InverseTransformPoint(head);
            bool through = false;
            if (eye.z < 0 != at.z < 0)
            {
                var sill = Vector3.Lerp(eye, at, eye.z / (eye.z - at.z));
                through = Mathf.Abs(sill.x) < HalfDoor && sill.y > 0 && sill.y < DoorTop;
            }
            if (guestInside == p.viewInside) return p.viewInside || !(through && eye.z < 0);
            // Downstairs the study's floor is in between.
            return through && (guestInside ? at.y > 0 : at.z < 0);
        }

        // Interior visitors appear through the aperture. From inside, the
        // outside guests on the approach remain visible through the exit.
        void DoorGuests(bool direct, bool window)
        {
            var guests = NativeCabaretClient.Guests;
            if (guests == null) return;
            foreach (var pair in guests)
            {
                var guest = pair.Value;
                if (!guest || !guest.gameObject.activeInHierarchy) continue;
                bool inside = guest.ShownInside((bool?)NativeCabaretClient.PlayerRow(pair.Key)?["doorway"] == true, doorFrame.position);
                // Under the ice or behind the glass: the flag is the same, the library's door has nothing to do with them.
                if (inside && Elsewhere(guest.transform.position)) continue;
                var p = guest.transform.position - doorFrame.position;
                // Render both halves of a crossing. The door camera clips at
                // the sill and the opaque aperture depth-tests the snow side.
                bool split = window && Mathf.Abs(p.z) < .18f && Mathf.Abs(p.x) <= MoonDoor.EntryLimit
                    && Mathf.Abs(p.y) < .25f && (inside || p.z < 0);
                bool shut = direct && inside && BehindGate(guest.transform.position);
                if (!split && !shut && (inside == direct || (!inside && p.z < 0))) continue;
                guest.GetComponentsInChildren(true, guestPieces);
                foreach (var piece in guestPieces)
                {
                    if (split) atSill.Add((piece, piece.gameObject.layer));
                    else changedPieces.Add((piece, piece.gameObject.layer, piece.forceRenderingOff, piece.shadowCastingMode));
                    if (window) piece.gameObject.layer = LibraryLayer;
                    else piece.forceRenderingOff = true;
                }
            }
        }

        void RestoreLensGuests()
        {
            foreach (var saved in atSill)
                if (saved.piece) saved.piece.gameObject.layer = saved.layer;
            atSill.Clear();
        }

        void RestoreDoor(Camera cam)
        {
            if (cam != doorViewer) return;
            libraryLight?.Hide();
            RestoreLensGuests();
            doorViewer = null;
            foreach (var kept in changedPieces)
                if (kept.piece)
                {
                    kept.piece.gameObject.layer = kept.layer;
                    kept.piece.forceRenderingOff = kept.off;
                    if (kept.piece.shadowCastingMode != kept.shadows) kept.piece.shadowCastingMode = kept.shadows;
                }
            changedPieces.Clear();
            if (cutBank && drift && drift.sharedMesh == cutBank) drift.sharedMesh = GreatTree.Lies(fullBank);
            OpenPlain(false);
            HideStarTide();
            DrawInterior(false);
            if (opening) opening.forceRenderingOff = true;
        }
    }
}
