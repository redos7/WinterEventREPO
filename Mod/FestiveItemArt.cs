using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace StarlightCabaret
{
    // The counter, cards and guests' hands all borrow the same cached meshes.
    internal sealed class FestiveItemArt : IDisposable
    {
        // 4 is the firecracker packet (what the stall sells, kind 4 unopened), 5 a single cracker (kind 4 once opened).
        static readonly string[] Files={"Popper","Sparkler","Confetti","Marshmallow","CrackerPack","Firecracker","TrainTicket"};
        internal const int CrackerPack=4,Firecracker=5,TrainTicket=6;
        static readonly int ColorId=Shader.PropertyToID("_Color"), BaseId=Shader.PropertyToID("_BaseColor");
        readonly FestiveSurfaces surfaces;
        static readonly int BurnFront=Shader.PropertyToID("_BurnFront"), BurnLit=Shader.PropertyToID("_BurnLit");
        readonly Mesh[] meshes=new Mesh[Files.Length];
        readonly Material[][] finishes=new Material[Files.Length][];
        readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        readonly List<Object> assets=new List<Object>();
        readonly AudioSource[] voices=new AudioSource[4];
        readonly AudioClip done,bite;
        readonly Transform owner;
        readonly FestiveEffects effects;
        int sugar=-1,spots=-1,grit=-1,fuse=-1,voice;

        internal FestiveItemArt(Transform owner,AudioClip done,AudioClip bite,FestiveEffects effects)
        {
            surfaces=new FestiveSurfaces(assets);this.effects=effects;this.owner=owner;this.done=done;this.bite=bite;
        }

        void Load(int kind)
        {
            if(kind==TrainTicket)
            {
                var card=TrainTicketArt.Card();
                assets.Add(card);
                var print=surfaces.Map("train_ticket",false);
                print.wrapMode=TextureWrapMode.Clamp;
                var stock=surfaces.Paint("ticket",Color.white,0,.18f);
                surfaces.Print(stock,print);
                finishes[kind]=new[]{stock};meshes[kind]=card;
                return;
            }
            var source=new StaticGltf("StageProps.Festive"+Files[kind]+".glb");
            var mesh=new Mesh();assets.Add(mesh);
            source.FillMesh(mesh,0,false);
            // A printed label keeps its authored UVs (and its own picture); every other part is unwrapped in metres.
            var parts=source.Document["meshes"][0]["primitives"];
            var keep=new bool[mesh.subMeshCount];
            for(int i=0;i<keep.Length&&i<parts.Count();i++)
                keep[i]=source.Document["materials"][(int)parts[i]["material"]]["pbrMetallicRoughness"]?["baseColorTexture"]!=null;
            FestiveSurfaces.Unwrap(mesh,keep);
            mesh.UploadMeshData(true);
            var paints=new List<Material>();
            foreach(var part in source.Document["meshes"][0]["primitives"])
            {
                var def=source.Document["materials"][(int)part["material"]];
                string name=(string)def["name"];
                var pbr=def["pbrMetallicRoughness"];var rgba=pbr["baseColorFactor"];
                var color=new Color((float)rgba[0],(float)rgba[1],(float)rgba[2]).gamma;
                var mat=surfaces.Paint(name,color,(float)pbr["metallicFactor"],1-(float)pbr["roughnessFactor"]);
                if(kind==1&&name=="grit"&&mat.HasProperty(BurnFront))grit=paints.Count;
                if(kind==Firecracker&&name=="grit"&&mat.HasProperty(BurnFront))fuse=paints.Count;
                if(pbr["baseColorTexture"] is Newtonsoft.Json.Linq.JToken picture)
                {
                    var img=source.Document["images"][(int)source.Document["textures"][(int)picture["index"]]["source"]];
                    var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name="Festive "+Files[kind]+" label",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
                    assets.Add(tex);
                    if(ImageConversion.LoadImage(tex,source.ImageBytes(img),true))surfaces.Print(mat,tex);
                }
                if(kind==3&&name=="sugar")sugar=paints.Count;
                else if(kind==3&&name=="dimple")spots=paints.Count;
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

        // 2.25: the world's roast (0 white, .35 golden, .65 brown, 1 charred, 1.4 burnt) as Toast's progress, which goes
        // past 1 into char.
        internal static float RoastLook(float roast)=>roast<.35f?roast/.35f*.5f:roast<.65f?.5f+(roast-.35f)/.3f*.3f:roast<1f?.8f+(roast-.65f)/.35f*.2f:1f+(roast-1f)*1.25f;
        static readonly int CharId=Shader.PropertyToID("_Char");
        internal void Toast(GameObject model,float progress)
        {
            var renderer=model.GetComponent<MeshRenderer>();
            float burnt=Mathf.Clamp01(progress-1);
            float t=Mathf.SmoothStep(0,1,Mathf.Min(progress,1));
            if(sugar>=0)
            {
                tint.Clear();surfaces.Roast(tint,t);tint.SetFloat(CharId,burnt);
                if(burnt>0&&!tint.isEmpty){var dark=Color.Lerp(Color.white,new Color(.2f,.16f,.14f),burnt);tint.SetColor(ColorId,dark);tint.SetColor(BaseId,dark);}
                renderer.SetPropertyBlock(tint,sugar);
            }
            if(spots>=0)
            {
                tint.Clear();var c=Color.Lerp(new Color32(246,227,201,255),new Color32(145,81,41,255),t);
                tint.SetColor(ColorId,c);tint.SetColor(BaseId,c);renderer.SetPropertyBlock(tint,spots);
            }
        }

        internal void SparkHeat(GameObject model,float front,bool lit)
        {
            if(grit<0||!model)return; // The stock shader still has the moving particle core.
            var renderer=model.GetComponent<MeshRenderer>();
            if(!lit){renderer.SetPropertyBlock(null,grit);return;}
            tint.Clear();tint.SetFloat(BurnFront,front);tint.SetFloat(BurnLit,1);
            renderer.SetPropertyBlock(tint,grit);
        }

        // A firecracker's fuse burning down from its end (model-space Y of the burn front), like the sparkler's coating.
        internal void FuseHeat(GameObject model,float front,bool lit)
        {
            if(fuse<0||!model)return;
            var renderer=model.GetComponent<MeshRenderer>();
            if(!lit){renderer.SetPropertyBlock(null,fuse);return;}
            tint.Clear();tint.SetFloat(BurnFront,front);tint.SetFloat(BurnLit,1);
            renderer.SetPropertyBlock(tint,fuse);
        }

        internal void RoastSteam(GameObject model,float progress,ref float carry)
        {
            effects.Roasting(model.transform.TransformPoint(0,.30f,0),progress,ref carry);
        }

        internal void CookSound(Vector3 position,bool eating)
        {
            effects.FoodCue(position,eating);
            var clip=eating?bite:done;if(!clip)return;
            var source=voices[voice];
            if(!source)
            {
                source=new GameObject("Marshmallow foley").AddMapSound();
                source.transform.SetParent(owner,false);source.playOnAwake=false;ConfigureSound(source);
                voices[voice]=source;
            }
            voice=(voice+1)%voices.Length;
            source.Stop();source.transform.position=position;source.clip=clip;source.volume=eating?.27f:.22f;
            source.pitch=UnityEngine.Random.Range(.96f,1.04f);source.timeSamples=0;source.Play();
        }
        internal void StopSounds()
        {
            foreach(var src in voices)if(src){src.Stop();src.clip=null;}
        }

        internal static void ConfigureSound(AudioSource source)
        {
            source.spatialBlend=1;source.minDistance=1;source.maxDistance=12;
            source.rolloffMode=AudioRolloffMode.Linear;source.dopplerLevel=0;source.priority=180;
        }

        public void Dispose(){foreach(var o in assets)if(o)Object.Destroy(o);assets.Clear();}
    }
}
