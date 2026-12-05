using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace StarlightCabaret
{
    // The counter, cards, guests' hands and lit sparkler all borrow the same four meshes.
    internal sealed class FestiveItemArt : IDisposable
    {
        static readonly string[] Files={"Popper","Sparkler","Confetti","Marshmallow"};
        static readonly int ColorId=Shader.PropertyToID("_Color"), BaseId=Shader.PropertyToID("_BaseColor");
        readonly Mesh[] meshes=new Mesh[Files.Length];
        readonly Material[][] finishes=new Material[Files.Length][];
        readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        readonly List<Object> assets=new List<Object>();
        readonly AudioSource[] voices=new AudioSource[4];
        readonly AudioClip done,bite;
        readonly Transform owner;
        int sugar=-1,spots=-1,voice;

        internal FestiveItemArt(Transform owner,AudioClip done,AudioClip bite)
        {
            this.owner=owner;this.done=done;this.bite=bite;
        }

        void Load(int kind)
        {
            var source=new StaticGltf("StageProps.Festive"+Files[kind]+".glb");
            var mesh=new Mesh();assets.Add(mesh);
            source.FillMesh(mesh,0,false);mesh.UploadMeshData(true);
            var paints=new List<Material>();
            foreach(var part in source.Document["meshes"][0]["primitives"])
            {
                var def=source.Document["materials"][(int)part["material"]];
                string name=(string)def["name"];
                var pbr=def["pbrMetallicRoughness"];var rgba=pbr["baseColorFactor"];
                var color=new Color((float)rgba[0],(float)rgba[1],(float)rgba[2]).gamma;
                var mat=new Material(WardrobeModels.LitShader()){name="Festive "+name,enableInstancing=true};assets.Add(mat);
                if(mat.HasProperty(ColorId))mat.SetColor(ColorId,color);
                if(mat.HasProperty(BaseId))mat.SetColor(BaseId,color);
                if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",(float)pbr["metallicFactor"]);
                float smooth=1-(float)pbr["roughnessFactor"];
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smooth);
                if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smooth);
                if(kind==3){if(name=="sugar")sugar=paints.Count;else if(name=="dimple")spots=paints.Count;}
                paints.Add(mat);
            }
            finishes[kind]=paints.ToArray();meshes[kind]=mesh;
        }

        internal GameObject Model(int kind,Transform parent)
        {
            if(!meshes[kind])Load(kind);
            var go=new GameObject("Festive "+Files[kind]);go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=meshes[kind];
            go.AddComponent<MeshRenderer>().sharedMaterials=finishes[kind];return go;
        }

        internal void Toast(GameObject model,float progress)
        {
            var renderer=model.GetComponent<MeshRenderer>();
            float t=Mathf.SmoothStep(0,1,progress);
            Paint(sugar,Color.Lerp(new Color32(255,242,222,255),new Color32(220,153,88,255),t));
            Paint(spots,Color.Lerp(new Color32(246,227,201,255),new Color32(145,81,41,255),t));
            void Paint(int slot,Color c)
            {
                if(slot<0)return;
                tint.SetColor(ColorId,c);tint.SetColor(BaseId,c);renderer.SetPropertyBlock(tint,slot);
            }
        }

        internal void CookSound(Vector3 position,bool eating)
        {
            var clip=eating?bite:done;if(!clip)return;
            var source=voices[voice];
            if(!source)
            {
                source=new GameObject("Marshmallow foley").AddComponent<AudioSource>();
                source.transform.SetParent(owner,false);source.playOnAwake=false;ConfigureSound(source);
                voices[voice]=source;
            }
            voice=(voice+1)%voices.Length;
            source.transform.position=position;source.clip=clip;source.volume=eating?.27f:.22f;
            source.pitch=UnityEngine.Random.Range(.96f,1.04f);source.Play();
        }

        internal static void ConfigureSound(AudioSource source)
        {
            source.spatialBlend=1;source.minDistance=1;source.maxDistance=12;
            source.rolloffMode=AudioRolloffMode.Linear;source.dopplerLevel=0;source.priority=180;
            if(AudioManager.instance)source.outputAudioMixerGroup=AudioManager.instance.SoundMasterGroup;
        }

        public void Dispose(){foreach(var o in assets)if(o)Object.Destroy(o);assets.Clear();}
    }
}
