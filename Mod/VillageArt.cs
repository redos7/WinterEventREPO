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

        void LoadPlaceArt(string resource)
        {
            var shader=Shader.Find("Unlit/Texture");
            bool unlit=shader && shader.isSupported;
            if (!unlit) shader=WardrobeModels.LitShader();
            var prefix=resource=="songbird"?"Songbird":"Winter Places";
            using var packed=typeof(Places).Assembly.GetManifestResourceStream("Places."+resource);
            using var stream=new GZipStream(packed,CompressionMode.Decompress);
            using var file=new BinaryReader(new BufferedStream(stream,65536));
            int sheets=file.ReadInt32();
            for (int page=0; page<sheets; page++)
            {
                var label=resource+" atlas "+page;
                var tex=new Texture2D(2,2,TextureFormat.RGB24,false) {
                    name=label, wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear, ignoreMipmapLimit=true };
                owned.Add(tex);
                if (!ImageConversion.LoadImage(tex,file.ReadBytes(file.ReadInt32()),true)) throw new InvalidDataException(label);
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
                int count=file.ReadInt32();
                for(int j=0;j<count;j++)
                {
                    string name=file.ReadString();
                    int size=file.ReadInt32();
                    var mesh=new Mesh { name=prefix+" "+name, indexFormat=size>65535?IndexFormat.UInt32:IndexFormat.UInt16 };
                    owned.Add(mesh);
                    bool swimming = name=="whale";
                    if (swimming) mesh.MarkDynamic();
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
                        var extra=new Mesh { name=name+" clockwork", indexFormat=mesh.indexFormat };
                        owned.Add(extra);
                        var points=new Vector3[moving.Count];
                        var coords=new Vector2[moving.Count];
                        for(int i=0;i<moving.Count;i++)
                        {
                            points[i]=p[moving[i]];
                            coords[i]=uv[moving[i]];
                            moving[i]=i;
                        }
                        extra.vertices=points; extra.uv=coords; extra.SetTriangles(moving,0);
                        if (!unlit) extra.RecalculateNormals();
                        extra.UploadMeshData(true);
                        packedPieces.Add(name+"Gate",(extra,paint));
                        indices=rest.ToArray();
                    }
                    if (name=="abyssSky")
                    {
                        // Keep the original vault within the old clock lens's
                        // 52 m far plane. Only the walkable cavern needs extra depth.
                        var lens=new Mesh { name="Clock sky", vertices=p, uv=uv, triangles=indices };
                        owned.Add(lens);
                        if (!unlit) lens.RecalculateNormals();
                        lens.UploadMeshData(true);
                        packedPieces.Add("clockSky",(lens,paint));

                        // moon_abyss.vault shares the 29 m perimeter between
                        // its ceiling, wall and base. Leave the 1.406 m opening
                        // concentric with the spiral and extend only the far wall.
                        for (int i=0;i<p.Length;i++)
                            if (p[i].z>0 && p[i].x*p[i].x+p[i].z*p[i].z>28*28)
                                p[i].z*=4;
                    }
                    mesh.vertices=p;mesh.uv=uv;mesh.triangles=indices;
                    if (!unlit) mesh.RecalculateNormals();
                    if (!swimming) mesh.UploadMeshData(true);
                    packedPieces.Add(name,(mesh,paint));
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
