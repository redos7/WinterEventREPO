using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace StarlightCabaret
{
    internal sealed class StagePropModels : IDisposable
    {
        static readonly string[] Files={"DjBooth","Microphone","Speaker"};
        readonly Mesh[] meshes=new Mesh[3];readonly Material[][] finishes=new Material[3][];readonly StaticGltf[] sources=new StaticGltf[3];
        readonly List<Object> assets=new List<Object>();
        readonly Dictionary<string,Mesh> fittings=new Dictionary<string,Mesh>();

        // Authoring/stage_finishes.py supplies the matching cabinets, stand and
        // lamp housings. Keep the existing speaker object names and mount points.
        internal void Fitting(string name, Transform mount)
        {
            if (!meshes[2]) Load(2);
            if (!fittings.TryGetValue(name, out var mesh))
            {
                mesh = KitNodes.Mesh(sources[2], name);
                if (!mesh) throw new InvalidDataException("Missing stage fitting " + name);
                assets.Add(mesh);
                fittings.Add(name, mesh);
            }
            var go = new GameObject(name);
            go.transform.SetParent(mount, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = finishes[2][0];
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        internal GameObject Create(int index,Transform parent)
        {
            if(!meshes[index])Load(index);
            var go=new GameObject("Tripo stage • "+Files[index]);go.transform.SetParent(parent,false);
            // Place exported bases on their mount regardless of source pivot.
            go.transform.localPosition=Vector3.up*(-meshes[index].bounds.min.y);
            go.AddComponent<MeshFilter>().sharedMesh=meshes[index];var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=finishes[index];renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
            var night=new SphericalHarmonicsL2();night.AddAmbientLight(new Color(.055f,.045f,.075f));var block=new MaterialPropertyBlock();block.CopySHCoefficientArraysFrom(new[]{night});renderer.lightProbeUsage=LightProbeUsage.CustomProvided;renderer.SetPropertyBlock(block);
            return go;
        }
        void Load(int index)
        {
            var source=sources[index]=new StaticGltf("StageProps."+(index==2?"CabaretPA":Files[index])+".glb");var doc=source.Document;
            var mesh=new Mesh();assets.Add(mesh);source.FillMesh(mesh,0,false);mesh.UploadMeshData(true);meshes[index]=mesh;
            var materials=new List<Material>();
            foreach(var primitive in doc["meshes"][0]["primitives"])
            {
                var definition=doc["materials"][(int)primitive["material"]];var pbr=definition["pbrMetallicRoughness"];
                var mat=new Material(WardrobeModels.LitShader()){name=Files[index]+" finish",enableInstancing=true};assets.Add(mat);materials.Add(mat);
                var image=doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=Files[index]+" atlas",filterMode=FilterMode.Trilinear,anisoLevel=2,wrapMode=TextureWrapMode.Clamp};assets.Add(tex);
                if(!ImageConversion.LoadImage(tex,source.ImageBytes(image),false))throw new InvalidDataException("Invalid stage prop atlas");
                if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",tex);if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
                // A small amount of reflected warmth keeps the dark veneers
                // and the mixer readable between cues. All PA parts share it.
                if(index!=1 && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap",tex);
                    mat.SetColor("_EmissionColor",Color.white*(index==2?.43f:.15f));
                }
                if(mat.HasProperty("_Color"))mat.SetColor("_Color",Color.white);if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",Color.white);
                if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",index==1?.7f:.12f);
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",index==1?.7f:.45f);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",index==1?.7f:.45f);
            }
            finishes[index]=materials.ToArray();
        }
        // The booth of 2.17 (Authoring/kit217/build.py) carries what moves as meshes of their own: each is made on the
        // body that Create returned, at its pivot, in the body's finish. Null when the model has no such part.
        internal Transform Part(int index,string name,GameObject body)
        {
            if(!meshes[index])Load(index);var mesh=KitNodes.Mesh(sources[index],name);var at=KitNodes.At(sources[index],name);if(!mesh||!at.HasValue)return null;assets.Add(mesh);
            var go=new GameObject(name);go.transform.SetParent(body.transform,false);go.transform.localPosition=at.Value;go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();var like=body.GetComponent<MeshRenderer>();renderer.sharedMaterial=finishes[index][0];renderer.reflectionProbeUsage=like.reflectionProbeUsage;renderer.lightProbeUsage=like.lightProbeUsage;
            var block=new MaterialPropertyBlock();like.GetPropertyBlock(block);if(!block.isEmpty)renderer.SetPropertyBlock(block);
            return go.transform;
        }
        internal Vector3? Marker(int index,string name){if(!meshes[index])Load(index);return KitNodes.At(sources[index],name);}
        public void Dispose(){foreach(var asset in assets)if(asset)Object.Destroy(asset);assets.Clear();}
    }
}
