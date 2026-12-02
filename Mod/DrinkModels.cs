using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace StarlightCabaret
{
    internal sealed class DrinkModels : IDisposable
    {
        static readonly string[] Files={"Cocoa","Latte","Tea","MulledWine","Sparkling","Berry"};
        readonly Mesh[] meshes=new Mesh[6];readonly Material[][] finishes=new Material[6][];
        readonly List<Object> assets=new List<Object>();
        internal GameObject Create(int index,Transform parent)
        {
            if(!meshes[index])Load(index);
            var go=new GameObject("Tripo drink • "+Files[index]);go.transform.SetParent(parent,false);
            // Existing Place anchors sit 10 mm above the table; exported bases are zero.
            go.transform.localPosition=Vector3.up*(-.01f-meshes[index].bounds.min.y);
            go.AddComponent<MeshFilter>().sharedMesh=meshes[index];var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=finishes[index];renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
            var night=new SphericalHarmonicsL2();night.AddAmbientLight(new Color(.055f,.045f,.075f));var block=new MaterialPropertyBlock();block.CopySHCoefficientArraysFrom(new[]{night});renderer.lightProbeUsage=LightProbeUsage.CustomProvided;renderer.SetPropertyBlock(block);
            return go;
        }
        void Load(int index)
        {
            var source=new StaticGltf("Drinks."+Files[index]+".glb");var doc=source.Document;
            var mesh=new Mesh();assets.Add(mesh);source.FillMesh(mesh,0,false);mesh.UploadMeshData(true);meshes[index]=mesh;
            var materials=new List<Material>();
            foreach(var primitive in doc["meshes"][0]["primitives"])
            {
                var definition=doc["materials"][(int)primitive["material"]];var pbr=definition["pbrMetallicRoughness"];
                var mat=new Material(WardrobeModels.LitShader()){name=Files[index]+" finish",enableInstancing=true};assets.Add(mat);materials.Add(mat);
                var image=doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=Files[index]+" Tripo atlas",filterMode=FilterMode.Trilinear,anisoLevel=2,wrapMode=TextureWrapMode.Clamp};assets.Add(tex);
                if(!ImageConversion.LoadImage(tex,source.ImageBytes(image),false))throw new InvalidDataException("Invalid drink atlas");
                if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",tex);if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
                if(mat.HasProperty("_Color"))mat.SetColor("_Color",Color.white);if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",Color.white);
                if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",index==3?.65f:index>=4?.18f:.03f);
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",index>=4?.85f:.58f);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",index>=4?.85f:.58f);
            }
            finishes[index]=materials.ToArray();
        }
        public void Dispose(){foreach(var asset in assets)if(asset)Object.Destroy(asset);assets.Clear();}
    }
}
