using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const float CompassZ = 3.8f;
        static readonly Vector3 Zenith = new Vector3(0, 0, MoonDoor.Depth / 2);
        static readonly Vector3 MoonCentre = new Vector3(0, 3.466f, CompassZ);
        readonly List<MeshRenderer> heavens = new();
        Transform roofEast, roofWest, luna, chains, lowerGallery, upperGallery, stars, eclipse, whale;
        MeshRenderer skylight;
        Camera skyView;
        RenderTexture skyImage;
        Mesh whaleMesh;
        Vector3[] rest, stroke;
        Vector4[] weights;
        float revealStarted = -1, reveal;
        bool skyVisible;

        System.Collections.IEnumerator BuildStarTide()
        {
            Transform Pivot(string label, Vector3 centre)
            {
                var p = new GameObject(label).transform;
                p.SetParent(doorFrame, false);
                p.localPosition = centre;
                return p;
            }

            // Keep the original room coordinates for baking and place the
            // hinge at the actual spring of the arch, not the mesh centre.
            var room = new List<MeshRenderer>(interior);
            Transform Hinge(string id, Vector3 centre)
            {
                var hinge = Pivot(id + " pivot", centre);
                var part = ArtPart(hinge, id, id);
                part.localPosition = -centre;
                room.Add(part.GetComponent<MeshRenderer>());
                return hinge;
            }
            roofEast = Hinge("roofEast", new Vector3(MoonDoor.HalfRoom, 3.22f, 0));
            roofWest = Hinge("roofWest", new Vector3(-MoonDoor.HalfRoom, 3.22f, 0));
            room.Add(ArtPart(doorFrame, "The descending spiral", "spiral").GetComponent<MeshRenderer>());
            room.Add(GlassLanding());
            var archive = ArtPart(doorFrame, "Archive of Lost Tides", "archive");
            archive.localPosition = new Vector3(0, ArchiveFloor, CompassZ);
            room.Add(archive.GetComponent<MeshRenderer>());
            yield return null;
            yield return BuildAbyss(room);
            luna = Hinge("luna", MoonCentre);
            chains = Hinge("chains", new Vector3(0, 4.435f, CompassZ));
            interior = room.ToArray();

            Transform SkyPiece(Transform parent, string id)
            {
                var part = ArtPart(parent, id, id);
                var draw = part.GetComponent<MeshRenderer>();
                draw.forceRenderingOff = true;
                heavens.Add(draw);
                return part;
            }
            yield return null;
            var dome = Pivot("The Star Tide", Zenith);
            SkyPiece(dome, "sky");
            stars = SkyPiece(dome, "stars");
            eclipse = SkyPiece(dome, "eclipse");
            lowerGallery = Pivot("Gallery of lanterns", Zenith + Vector3.up * 5.9f);
            upperGallery = Pivot("Inverted gallery", Zenith + Vector3.up * 17.45f);
            for (int i = 0; i < 12; i++)
            {
                yield return null;
                var angle = Quaternion.Euler(0, i * 30, 0);
                SkyPiece(lowerGallery, "gallery").localRotation = angle;
                SkyPiece(upperGallery, "gallery").localRotation = angle;
            }
            whale = SkyPiece(doorFrame, "whale");
            yield return null;
            RigWhale(); yield return null;
            BuildSkylight(); yield return null;
        }

        MeshRenderer Pane(string label, Mesh mesh)
        {
            owned.Add(mesh);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            var pane = new GameObject(label);
            pane.transform.SetParent(doorFrame, false);
            pane.AddComponent<MeshFilter>().sharedMesh = mesh;
            var draw = pane.AddComponent<MeshRenderer>();
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.forceRenderingOff = true;
            var paint = new Material(library.sharedMaterial) { name = label };
            owned.Add(paint);
            draw.sharedMaterial = paint;
            return draw;
        }

        Camera Lens(string label, float pitch, int layer)
        {
            var lens = new GameObject(label).AddComponent<Camera>();
            lens.enabled = false;
            lens.transform.SetParent(doorFrame, false);
            lens.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(.026f, .052f, .121f);
            lens.cullingMask = 1 << layer;
            lens.useOcclusionCulling = lens.allowHDR = lens.allowMSAA = false;
            return lens;
        }

        RenderTexture ViewTexture(Camera lens, MeshRenderer pane, int width, int height)
        {
            var image = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) {
                name = pane.name, wrapMode = TextureWrapMode.Clamp };
            owned.Add(image);
            lens.targetTexture = image;
            var paint = pane.sharedMaterial;
            paint.mainTexture = image;
            if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", image);
            return image;
        }

        const float SkylightY = 3.2f;
        void BuildSkylight()
        {
            const float x = MoonDoor.HalfRoom, z = MoonDoor.Depth, h = SkylightY;
            skylight = Pane("Above the library", new Mesh {
                name = "Sky opening",
                vertices = new[] { new Vector3(-x,h,z), new Vector3(-x,h,0),
                                   new Vector3(x,h,0), new Vector3(x,h,z) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0,1,2, 0,2,3 }
            });
            skyView = Lens("Vault lens", -90, LibraryLayer);
        }

        void DrawHeavens(Camera cam, Vector3 eye)
        {
            // The galleries extend behind the front wall. When the exit is
            // in view, confine everything above the cornice to a horizontal
            // aperture. Otherwise the main camera draws the sky directly.
            GeometryUtility.CalculateFrustumPlanes(cam, doorPlanes);
            // When the eye crosses the sill the opening passes behind the
            // camera's near plane just before we leave. Keep the indoor
            // sky above the cornice even during that last frame.
            bool mask = eye.y < DoorTop && (eye.z <= cam.nearClipPlane + .1f ||
                GeometryUtility.TestPlanesAABB(doorPlanes, opening.bounds));
            if (mask && !GeometryUtility.TestPlanesAABB(doorPlanes, skylight.bounds)) return;
            foreach (var draw in heavens)
            {
                draw.gameObject.layer = mask ? LibraryLayer : 0;
                draw.forceRenderingOff = false;
            }
            skyVisible = true;
            if (!mask) return;
            if (!skyImage) skyImage = ViewTexture(skyView, skylight, 2048, 2048);
            float d = SkylightY - eye.y;
            skyView.transform.localPosition = eye;
            skyView.nearClipPlane = d;
            skyView.farClipPlane = d + 22;
            skyView.projectionMatrix = Matrix4x4.Frustum(-MoonDoor.HalfRoom - eye.x, MoonDoor.HalfRoom - eye.x,
                eye.z - MoonDoor.Depth, eye.z, d, d + 22);
            // The moon, birds and roof can straddle this plane as they rise.
            DrawInterior(true, LibraryLayer);
            try { skyView.Render(); }
            finally
            {
                foreach (var draw in heavens) draw.forceRenderingOff = true;
                DrawInterior(false);
            }
            skylight.forceRenderingOff = false;
        }

        static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, value));

        void PoseVault(float t)
        {
            reveal = Ease(t, 0, 4);
            roofEast.localRotation = Quaternion.Euler(0, 0, -116 * reveal);
            roofWest.localRotation = Quaternion.Euler(0, 0, 116 * reveal);
            float lift = Ease(t, .9f, 4.5f);
            luna.localPosition = MoonCentre + new Vector3(2.65f, 9.4f, 5.7f) * lift;
            luna.localRotation = Quaternion.Euler(-33 * lift, 19 * lift, -27 * lift);
            chains.localScale = new Vector3(1, 1 - .999f * Ease(t, 0, .68f), 1);
            cranes.transform.localPosition = new Vector3(0, 3.1f + .37f * lift, CompassZ);
            cranes.transform.localScale = Vector3.one * (1 + .24f * lift);
        }

        void StarTide(Camera cam, Vector3 eye)
        {
            if (revealStarted < 0)
            {
                float dz = eye.z - CompassZ;
                if (eye.y > 0 && eye.x * eye.x + dz * dz > 2.35f * 2.35f) return;
                revealStarted = Time.time;
                if (eye.y > 0) libraryAcoustics?.Note(MoonCentre, .75f, .12f, false);
            }
            float t = Time.time - revealStarted;
            PoseVault(t);
            if (eye.y < -1) DrawAbyss(cam, t, eye - new Vector3(0, ArchiveFloor, WellZ));
            if (eye.y < ArchiveFloor) return;
            lowerGallery.localRotation = Quaternion.Euler(0, 3.2f * t, 0);
            upperGallery.localRotation = Quaternion.Euler(0, 15 - 2.4f * t, 180);
            stars.localRotation = Quaternion.Euler(0, -5.8f * t, 0);
            eclipse.localRotation = Quaternion.Euler(0, 4.4f * t, 0);
            Swim(t);
            DrawHeavens(cam, eye);
        }

        void HideStarTide()
        {
            foreach (var piece in below) if (piece) piece.forceRenderingOff = true;
            orrery?.Guests.Hide();
            if (!skyVisible) return;
            foreach (var draw in heavens) if (draw) draw.forceRenderingOff = true;
            if (skylight) skylight.forceRenderingOff = true;
            skyVisible = false;
        }

        void CloseVault()
        {
            revealStarted = -1;
            PoseVault(0);
        }

        void RigWhale()
        {
            whaleMesh = whale.GetComponent<MeshFilter>().sharedMesh;
            rest = whaleMesh.vertices;
            stroke = new Vector3[rest.Length];
            weights = new Vector4[rest.Length];
            // A travelling vertical wave along the spine and a slower pair
            // of shoulder strokes. Precompute the spatial phase per vertex.
            for (int i = 0; i < rest.Length; i++)
            {
                var p = rest[i];
                float tail = Ease(-p.z, .12f, 3.25f);
                float fin = Ease(Mathf.Abs(p.x), .77f, 2.46f) * Ease(p.z, -2, -.95f);
                weights[i] = new Vector4(.73f * tail * Mathf.Cos(p.z * .94f),
                    .73f * tail * Mathf.Sin(p.z * .94f), tail, fin);
            }
            whaleMesh.bounds = new Bounds(Vector3.zero, new Vector3(5.3f, 3.6f, 7));
        }

        void Swim(float t)
        {
            float a = (t - 6) * .294f;
            float x = Mathf.Sin(a), z = Mathf.Cos(a);
            whale.localPosition = new Vector3(4.8f * x, 7.95f - .65f * Mathf.Cos(2*a)
                + .36f * Mathf.Sin(.91f*t), Zenith.z + 2.35f * z);
            whale.localRotation = Quaternion.LookRotation(new Vector3(4.8f * z, 0, -2.35f * x))
                * Quaternion.Euler(-6 * Mathf.Cos(t*.91f), 0, 12 * Mathf.Sin(t*.71f) + 8);
            float s = Mathf.Sin(2.55f*t), c = Mathf.Cos(2.55f*t), fin = Mathf.Sin(1.34f*t);
            for (int i = 0; i < rest.Length; i++)
            {
                var p = rest[i];
                var w = weights[i];
                float y = s*w.x + c*w.y;
                p.y += y + .61f * w.w * fin;
                p.z += .17f * y*y + .06f * w.z;
                p.x *= 1 - .045f * w.w * fin*fin;
                stroke[i] = p;
            }
            whaleMesh.SetVertices(stroke, 0, stroke.Length, MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
