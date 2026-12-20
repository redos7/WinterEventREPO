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
