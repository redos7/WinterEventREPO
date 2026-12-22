using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Each moving part retains its authored pivot. Separate sheets give close-up
        // objects more texture space than buildings and landscapes.
        readonly Dictionary<string,(Mesh mesh,Material paint)> packedPieces = new();

        // (2.34.19) The art packs are unzipped and read on a worker thread (pure data: positions, uvs, the gates cut out
        // of the soup, the sky's lens); the textures and meshes are then made one a step (HallStaging).
        sealed class ArtPiece
        {
            internal string Name; internal int Size; internal Vector3[] P; internal Vector2[] Uv; internal int[] Indices;
            internal Vector3[] GateP; internal Vector2[] GateUv; internal List<int> GateTriangles;
            internal Vector3[] LensP; internal int[] LensIndices;
        }
        sealed class ArtSheet { internal byte[] Image; internal WorkerImage Decoded; internal readonly List<ArtPiece> Pieces = new List<ArtPiece>(); }
        static readonly Dictionary<string, System.Threading.Tasks.Task<List<ArtSheet>>> artAhead = new Dictionary<string, System.Threading.Tasks.Task<List<ArtSheet>>>();
        static System.Threading.Tasks.Task<List<ArtSheet>> PlaceArtAhead(string resource)
        {
            lock (artAhead)
            {
                if (!artAhead.TryGetValue(resource, out var task)) artAhead[resource] = task = HallWork.Run(HallWork.Pictures, () => ReadPlaceArt(resource));
                return task;
            }
        }
        /// (a worker, PlacePages) the pages' packed pictures; reading the pack is shared with LoadPlaceArt
        internal static List<byte[]> PageImages(string resource)
        {
            var images = new List<byte[]>(); foreach (var sheet in PlaceArtAhead(resource).Result) images.Add(sheet.Image); return images;
        }
        static List<ArtSheet> ReadPlaceArt(string resource)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var sheets = new List<ArtSheet>();
            using var packed=typeof(Places).Assembly.GetManifestResourceStream("Places."+resource);
            using var stream=new GZipStream(packed,CompressionMode.Decompress);
            using var file=new BinaryReader(new BufferedStream(stream,65536));
            int pages=file.ReadInt32();
            for (int page=0; page<pages; page++)
            {
                var sheet=new ArtSheet { Image=file.ReadBytes(file.ReadInt32()) };
                sheets.Add(sheet);
                int count=file.ReadInt32();
                for(int j=0;j<count;j++)
                {
                    var piece=new ArtPiece { Name=file.ReadString() };
                    string name=piece.Name;
                    int size=piece.Size=file.ReadInt32();
                    var p=new Vector3[size]; var uv=new Vector2[size];var indices=new int[size];
                    for(int i=0;i<size;i++)
                    {
                        p[i]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
                        uv[i]=new Vector2(file.ReadSingle(),file.ReadSingle());
                        indices[i]=i;
                    }
                    // Separate the dial, stop rail and the hanging tracery
                    // crossing the new bridge from the baked triangle soup.
                    if (name=="paradox" || name=="flights" || name=="abyss")
                    {
                        var rest=new List<int>(size);
                        var moving=new List<int>();
                        for(int i=0;i<size;i+=3)
                        {
                            var v=(p[i]+p[i+1]+p[i+2])/3;
                            bool cut=name=="paradox" ? v.z>16.7f || (v.z>16.3f && Mathf.Abs(v.x-4.5f)<.4f)
                                : name=="flights" ? v.z>16.41f && v.y>-27 && v.y< -25 && Mathf.Abs(v.x-4.5f)<2.48f
                                : v.z>17.65f && v.y> -29 && v.y< -22.3f && Mathf.Abs(v.x-4.5f)<4;
                            var list=cut ? moving : rest;
                            list.Add(i); list.Add(i+1); list.Add(i+2);
                        }
                        var points=new Vector3[moving.Count];
                        var coords=new Vector2[moving.Count];
                        for(int i=0;i<moving.Count;i++)
                        {
                            points[i]=p[moving[i]];
                            coords[i]=uv[moving[i]];
                            moving[i]=i;
                        }
                        piece.GateP=points; piece.GateUv=coords; piece.GateTriangles=moving;
                        indices=rest.ToArray();
                    }
                    if (name=="abyssSky")
                    {
                        // Keep the original vault within the old clock lens's
                        // 52 m far plane. Only the walkable cavern needs extra depth.
                        piece.LensP=(Vector3[])p.Clone(); piece.LensIndices=indices;

                        // moon_abyss.vault shares the 29 m perimeter between
                        // its ceiling, wall and base. Leave the 1.406 m opening
                        // concentric with the spiral and extend only the far wall.
                        for (int i=0;i<p.Length;i++)
                            if (p[i].z>0 && p[i].x*p[i].x+p[i].z*p[i].z>28*28)
                                p[i].z*=4;
                    }
                    piece.P=p; piece.Uv=uv; piece.Indices=indices;
                    sheet.Pieces.Add(piece);
                }
            }
            LoadTrace.Note("art " + resource + " read " + watch.ElapsedMilliseconds + " ms");
            return sheets;
        }

        System.Collections.IEnumerator LoadPlaceArt(string resource)
        {
            var shader=Shader.Find("Unlit/Texture");
            bool unlit=shader && shader.isSupported;
            if (!unlit) shader=WardrobeModels.LitShader();
            var prefix=resource=="songbird"?"Songbird":"Winter Places";
            var reading=PlaceArtAhead(resource);
            yield return reading;
            lock (artAhead) artAhead.Remove(resource);
            var sheets=reading.Result;
            // (2.34.32) Each page is decoded on a worker, at most three ahead of the one being uploaded (a 4096² page is
            // 48 MB decoded); a page whose decode is not done is waited for by yielding it (frames go on meanwhile).
            var decodes=new System.Threading.Tasks.Task<WorkerImage>[sheets.Count];
            void Ahead(int i){ if(i<sheets.Count&&decodes[i]==null){ var bytes=sheets[i].Image; decodes[i]=HallWork.Run(HallWork.Early, ()=>WorkerImage.Decode(bytes)); } }
            for (int page=0; page<sheets.Count; page++)
            {
                var sheet=sheets[page];
                // (2.34.40) made ahead since the click (PlacePages); else decoded now, as before
                while (PlacePages.Pending(resource,page) is System.Threading.Tasks.Task painting) yield return painting;
                var ready=PlacePages.Take(resource,page);
                if (!ready)
                {
                for (int k=page; k<page+(HallStaging.Loading?1:3); k++) Ahead(k);
                while (!decodes[page].IsCompleted) yield return decodes[page];
                sheet.Decoded=decodes[page].Status==System.Threading.Tasks.TaskStatus.RanToCompletion?decodes[page].Result:null; decodes[page]=null;
                }
                var label=resource+" atlas "+page;
                var tex=ready?ready:new Texture2D(2,2,TextureFormat.RGB24,false) {
                    name=label, wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear, ignoreMipmapLimit=true };
                owned.Add(tex);
                // (2.34.32) decoded on the reading worker: here it is only uploaded
                if (!ready && !(sheet.Decoded != null && sheet.Decoded.Upload(tex, WorkerImage.Verify ? sheet.Image : null)) && !HallPictures.Load(tex,sheet.Image,true)) throw new InvalidDataException(label);
                sheet.Image=null; sheet.Decoded?.Dispose(); sheet.Decoded=null;
                var paint=new Material(shader){name=label};
                owned.Add(paint);
                paint.mainTexture=tex;
                if (!unlit)
                {
                    paint.color=Color.black;
                    paint.SetColor("_EmissionColor",Color.white);
                    paint.SetTexture("_EmissionMap",tex);
                    paint.EnableKeyword("_EMISSION");
                    if (paint.HasProperty("_Glossiness")) paint.SetFloat("_Glossiness",0);
                }
                yield return null;
                foreach (var piece in sheet.Pieces)
                {
                    string name=piece.Name; int size=piece.Size;
                    var mesh=new Mesh { name=prefix+" "+name, indexFormat=size>65535?IndexFormat.UInt32:IndexFormat.UInt16 };
                    owned.Add(mesh);
                    bool swimming = name=="whale";
                    if (swimming) mesh.MarkDynamic();
                    if (piece.GateP!=null)
                    {
                        var extra=new Mesh { name=name+" clockwork", indexFormat=mesh.indexFormat };
                        owned.Add(extra);
                        extra.vertices=piece.GateP; extra.uv=piece.GateUv; extra.SetTriangles(piece.GateTriangles,0);
                        if (!unlit) extra.RecalculateNormals();
                        extra.UploadMeshData(true);
                        packedPieces.Add(name+"Gate",(extra,paint));
                    }
                    if (piece.LensP!=null)
                    {
                        var lens=new Mesh { name="Clock sky", vertices=piece.LensP, uv=piece.Uv, triangles=piece.LensIndices };
                        owned.Add(lens);
                        if (!unlit) lens.RecalculateNormals();
                        lens.UploadMeshData(true);
                        packedPieces.Add("clockSky",(lens,paint));
                    }
                    mesh.vertices=piece.P;mesh.uv=piece.Uv;mesh.triangles=piece.Indices;
                    if (!unlit) mesh.RecalculateNormals();
                    if (!swimming) mesh.UploadMeshData(true);
                    packedPieces.Add(name,(mesh,paint));
                    yield return null;
                }
            }
            Debug.Log("[Starlight Cabaret] "+resource+" loaded, "+packedPieces.Count+" total meshes, "+shader.name);
        }

        Transform ArtPart(Transform parent,string name,string id)
        {
            var part=packedPieces[id];
            var o=new GameObject(name);
            o.transform.SetParent(parent,false);
            o.AddComponent<MeshFilter>().sharedMesh=part.mesh;
            var draw=o.AddComponent<MeshRenderer>();
            draw.sharedMaterial=part.paint;
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;
            Triangles+=(int)part.mesh.GetIndexCount(0)/3;
            Materials++;
            return o.transform;
        }
    }
}
