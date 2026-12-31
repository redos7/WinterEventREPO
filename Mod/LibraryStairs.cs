using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        const float ArchiveFloor = -6.48f;
        const float WellZ = 6.92f, AbyssDepth = 45f;
        GameObject stairFloor, wheelFloor;
        BoxCollider clockStop;
        BoxCollider snowFloor;
        MeshCollider bank;
        MeshFilter drift;
        Mesh fullBank, cutBank;
        Grounds plain;

        internal static bool InArchiveBounds(Vector3 local)
        {
            var p = local - MoonDoor.Local;
            return UnderLibraryRoof && p.y > ArchiveFloor - AbyssDepth - 2 && p.y < 0 &&
                Mathf.Abs(p.x) < 18 && p.z-WellZ > -19.5f && (p.z-WellZ < 18 ||
                    (p.z-WellZ < 99 && (LibraryGravity.Wheel(p-new Vector3(0,ArchiveFloor,WellZ)) || LibraryGravity.Workshop(p-new Vector3(0,ArchiveFloor,WellZ)))));
        }

        static float[][] Plates(string id)
        {
            using var stream = typeof(Places).Assembly.GetManifestResourceStream("MoonDoor."+id);
            using var file = new StreamReader(stream);
            return JsonConvert.DeserializeObject<float[][]>(file.ReadToEnd());
        }

        void BuildStairs()
        {
            stairFloor = new GameObject("Archive footing");
            stairFloor.SetActive(false);
            stairFloor.transform.SetParent(doorFrame, false);
            wheelFloor = new GameObject("Hour wheel footing");
            wheelFloor.SetActive(false);
            wheelFloor.transform.SetParent(stairFloor.transform,false);
            wheelFloor.transform.localPosition = new Vector3(0,ArchiveFloor,WellZ);
            foreach (var row in Plates("stairs")) Add(row,stairFloor.transform);
            foreach (var row in Plates("wheel")) Add(row,wheelFloor.transform);
            foreach (var row in Plates("workshop")) Add(row,wheelFloor.transform);
            hourGate = wheelFloor.transform.GetChild(wheelFloor.transform.childCount-Plates("workshop").Length).GetComponent<BoxCollider>();

            void Add(float[] row, Transform parent)
            {
                var part = new GameObject("Archive stair and gallery");
                part.transform.SetParent(parent, false);
                part.transform.localPosition = new Vector3(row[0], row[1], row[2]);
                part.transform.localRotation = Quaternion.Euler(row[7], row[6], 0);
                var box = part.AddComponent<BoxCollider>();
                box.size = new Vector3(row[3], row[4], row[5]);
                if (row[0]==4.5f && row[1]==-32.32f && row[2]==23.42f) clockStop = box;
                if (row[4] <= .35f) CabaretGround.Mark(box, transform, global::Materials.Type.Wood);
            }
            plain = GetComponent<Grounds>();
            var cut = MoonDoor.SnowCut;
            // Leave the rest of the grounds intact. Use a second version of
            // the flat snow box with a small square missing at the opening.
            foreach (Transform child in transform)
            {
                if (child.name != "Outer snowfield collision" || !child.TryGetComponent(out BoxCollider floor)) continue;
                var c = child.localPosition + floor.center;
                var half = floor.size * .5f;
                float x = c.x-half.x, z = c.z-half.z, u = c.x+half.x, v = c.z+half.z;
                if (x > cut.xMin || z > cut.yMin || u < cut.xMax || v < cut.yMax) continue;
                snowFloor = floor;
                void Snow(float x0,float z0,float x1,float z1)
                {
                    var part = new GameObject("Outer snowfield collision");
                    part.transform.SetParent(stairFloor.transform, false);
                    part.transform.localPosition = new Vector3((x0+x1)/2,c.y,(z0+z1)/2) - MoonDoor.Local;
                    var piece = part.AddComponent<BoxCollider>();
                    piece.size = new Vector3(x1-x0,2*half.y,z1-z0);
                    CabaretGround.Mark(piece, transform, global::Materials.Type.Snow);
                }
                Snow(x,z,u,cut.yMin);
                Snow(x,cut.yMax,u,v);
                Snow(x,cut.yMin,cut.xMin,cut.yMax);
                Snow(cut.xMax,cut.yMin,u,cut.yMax);
                break;
            }
            // The edge of a snowdrift also crosses the first few stairs.
            // Preserve its original normals, UVs and collision everywhere else.
            drift = transform.Find("Grounds drifts")?.GetComponent<MeshFilter>();
            bank = transform.Find("Grounds drifts collision")?.GetComponent<MeshCollider>();
            if (!drift || !bank) return;
            fullBank = drift.sharedMesh;
            var points = fullBank.vertices;
            var indices = fullBank.triangles;
            var kept = new List<int>(indices.Length);
            for (int i = 0; i < indices.Length; i += 3)
            {
                var bounds = new Bounds(points[indices[i]], Vector3.zero);
                bounds.Encapsulate(points[indices[i+1]]);
                bounds.Encapsulate(points[indices[i+2]]);
                if (bounds.max.x < cut.xMin || bounds.min.x > cut.xMax ||
                    bounds.max.z < cut.yMin || bounds.min.z > cut.yMax)
                {
                    kept.Add(indices[i]);
                    kept.Add(indices[i+1]);
                    kept.Add(indices[i+2]);
                }
            }
            cutBank = Instantiate(fullBank);
            owned.Add(cutBank);
            cutBank.SetTriangles(kept,0);
        }

        // The snow over the stairwell, for one view: open from inside the library, whole for everybody else.
        void OpenPlain(bool open)
        {
            if (!plain || !plain.Plain || !plain.OpenPlain) return;
            var mesh = open ? plain.OpenPlain : plain.WholePlain;
            if (plain.Plain.sharedMesh != mesh) plain.Plain.sharedMesh = mesh;
        }

        void SetStairFloor(bool inside)
        {
            if (!stairFloor) return;
            if (inside && wheelFloor.activeSelf != LibraryGravity.TunnelEnabled)
            {
                wheelFloor.SetActive(LibraryGravity.TunnelEnabled);
                clockStop.enabled = !wheelFloor.activeSelf;
            }
            if (stairFloor.activeSelf == inside) return;
            stairFloor.SetActive(inside);
            if (snowFloor) snowFloor.enabled = !inside;
            if (cutBank && bank) bank.sharedMesh = inside ? cutBank : GreatTree.Lies(fullBank);
        }

        // A glazed sector covers the last part of the first revolution.
        // The supporting brass ribs and the walkable plates follow the
        // same 112.5 degree arc in moon_stairs.py.
        MeshRenderer GlassLanding()
        {
            const int spans = 60, bands = 5;
            var points = new Vector3[(spans+1)*bands];
            var tint = new Color32[points.Length];
            var triangles = new List<int>();
            var radii = new[] { .55f, .585f, .98f, 1.47f, 1.51f };
            for (int i=0; i<=spans; i++)
            {
                float a = Mathf.Lerp(-112.5f,0,i/(float)spans)*Mathf.Deg2Rad;
                for (int j=0; j<bands; j++)
                {
                    int n = i*bands+j;
                    points[n] = new Vector3(-radii[j]*Mathf.Cos(a),.02f,CompassZ+radii[j]*Mathf.Sin(a));
                    bool rim = j==0 || j==bands-1 || i%10==0;
                    tint[n] = new Color32(85,206,247,(byte)(rim?96:35));
                    if (i>0 && j>0)
                    {
                        int prev=n-bands;
                        triangles.Add(prev-1); triangles.Add(prev); triangles.Add(n);
                        triangles.Add(prev-1); triangles.Add(n); triangles.Add(n-1);
                    }
                }
            }
            var mesh = new Mesh { name="Glass landing", vertices=points, colors32=tint };
            mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            var paint = new Material(GlowPaint()) { name="Sea glass", mainTexture=Texture2D.whiteTexture };
            owned.Add(mesh);
            owned.Add(paint);
            var part=new GameObject("Glass landing");
            part.transform.SetParent(doorFrame,false);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=part.AddComponent<MeshRenderer>();
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;
            draw.sharedMaterial=paint;
            return draw;
        }

        // An acknowledged command can be replayed across the threshold
        // before the next camera callback. Use the floor for that command.
        internal static void PredictLibraryFloor(bool inside)
        {
            if (instance) instance.SetStairFloor(inside);
        }
    }
}
