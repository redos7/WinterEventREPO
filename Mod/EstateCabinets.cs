using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // One shared draw material. UV0 encodes the baked shadow and warm spill
        // on each paint swatch. UV1 samples the grain and its fine relief.
        const string CabinetPaint="Winter marquetry";
        readonly Dictionary<string,Mesh> carvings=new Dictionary<string,Mesh>();
        readonly Dictionary<string,Vector4[]> sockets=new Dictionary<string,Vector4[]>();
        readonly List<(Transform frame, Vector4[] points)> fixtures=new List<(Transform,Vector4[])>();

        System.Collections.IEnumerator MakeCabinets()
        {
            var g=new StaticGltf("TreeDecor.WinterCabinets.glb");
            var doc=g.Document;
            Texture2D Sheet(int i,string label,bool detail=false,bool linear=false)
            {
                var map=new Texture2D(2,2,TextureFormat.RGBA32,detail,linear){
                    name=label,wrapMode=TextureWrapMode.Clamp,filterMode=detail?FilterMode.Trilinear:FilterMode.Bilinear
                };
                owned.Add(map);
                if(!HallPictures.Load(map,g.ImageBytes(doc["images"][i]),true))
                    throw new System.IO.InvalidDataException(label);
                return map;
            }
            var mat=PrintFinish(CabinetPaint,Sheet(0,"Enamel and occlusion"),.32f,0xcec6c5);
            yield return null;
            if(mat.HasProperty("_EmissionMap")){
                mat.SetTexture("_EmissionMap",Sheet(1,"Lantern glow"));
                mat.SetColor("_EmissionColor",Color.white*1.12f);
            }
            yield return null;
            if(mat.HasProperty("_MetallicGlossMap")){
                mat.SetTexture("_MetallicGlossMap",Sheet(4,"Polish",false,true));
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.SetFloat("_GlossMapScale",.88f);
            }
            yield return null;
            if(mat.HasProperty("_DetailAlbedoMap")){
                mat.SetTexture("_DetailAlbedoMap",Sheet(2,"Walnut, silk, filigree and frost",true));
                yield return null;
                mat.SetTexture("_DetailNormalMap",Sheet(3,"Engraving",true,true));
                mat.SetFloat("_DetailNormalMapScale",.55f);
                mat.SetFloat("_UVSec",1);
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.EnableKeyword("_NORMALMAP");
            }
            yield return null;
            var palette=(JArray)doc["extras"]["finishes"];
            var family=new int[palette.Count];
            for(int i=0;i<family.Length;i++)family[i]=(int)palette[i];
            var groups=(JArray)doc["meshes"];
            for(int i=0;i<groups.Count;i++){
                var mesh=new Mesh();
                owned.Add(mesh);
                yield return null;
                g.FillMesh(mesh,i,false);
                var baked=mesh.uv;
                yield return null;
                var grain=DetailCoordinates(mesh,baked,family);
                yield return null;
                mesh.uv=grain;
                mesh.RecalculateTangents();
                mesh.uv2=grain;
                mesh.uv=baked;
                mesh.UploadMeshData(true);
                carvings.Add(mesh.name,mesh);
                if(groups[i]["extras"]?["glows"] is JArray anchors){
                    var lamps=new Vector4[anchors.Count];
                    for(int j=0;j<lamps.Length;j++){
                        var a=anchors[j];
                        lamps[j]=new Vector4((float)a[0],(float)a[1],(float)a[2],(float)a[3]);
                    }
                    sockets.Add(mesh.name,lamps);
                }
            }
        }

        // Fit each connected piece into its finish cell. Folding coordinates
        // vertex by vertex makes the two sides of a symmetric board sample
        // identical texels, losing both the grain and the tangent direction.
        static Vector2[] DetailCoordinates(Mesh mesh,Vector2[] baked,int[] family)
        {
            var v=mesh.vertices;
            var ix=mesh.triangles;
            var parent=new int[v.Length];
            var bounds=new Bounds[v.Length];
            for(int i=0;i<v.Length;i++)parent[i]=i;
            int Root(int i){
                while(i!=parent[i])i=parent[i]=parent[parent[i]];
                return i;
            }
            for(int k=0;k<ix.Length;k+=3){
                int root=Root(ix[k]);
                parent[Root(ix[k+1])]=root;
                parent[Root(ix[k+2])]=root;
            }
            for(int i=0;i<v.Length;i++)bounds[i]=new Bounds(v[i],Vector3.zero);
            for(int i=0;i<v.Length;i++)bounds[Root(i)].Encapsulate(v[i]);
            var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++){
                int slot=family[(int)((1-baked[i].y)*family.Length)];
                var part=bounds[Root(i)];
                var q=v[i]-part.center;
                var size=part.size;
                // Project along the thinnest dimension with a slight bias
                // so the narrow returns of a panel retain a visible grain.
                if(size.y<size.x && size.y<size.z){
                    q=V(q.x,q.z,q.y);size=V(size.x,size.z,size.y);
                }else if(size.x<size.z){
                    q=V(q.z,q.y,q.x);size=V(size.z,size.y,size.x);
                }
                float u=(q.x+.43f*q.z)/Mathf.Max(.59f,size.x+.43f*size.z);
                float w=(q.y-.29f*q.z)/Mathf.Max(.59f,size.y+.29f*size.z);
                uv[i]=new Vector2(.5f*(slot%2)+.25f+.482f*u,.5f*(1-slot/2)+.25f+.482f*w);
            }
            return uv;
        }

        Transform Carving(Transform parent,string name,Vector3 at,float scale=1)
        {
            var part=Child(parent,name,at);
            part.localScale=Vector3.one*scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=carvings[name];
            var r=part.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=paints[CabinetPaint];
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(sockets.TryGetValue(name,out var lamps))fixtures.Add((part,lamps));
            return part;
        }

        // Place a mesh authored in the estate frame under its toy so it
        // shares culling, including for a visitor returning mid-animation.
        Transform RoomCarving(Transform stage,string name)
        {
            var turn=Quaternion.Inverse(stage.localRotation);
            var part=Carving(stage,name,turn*-stage.localPosition);
            part.localRotation=turn;
            return part;
        }

        Action<float,int> LightCabinet(Parlour p)
        {
            var stage=p.Stage;
            var lamps=new List<Vector4>();
            var hanging=new List<(Transform frame,Vector4[] points,int offset)>();
            foreach(var (frame,points) in fixtures){
                if(frame.name=="Crystal pendant")hanging.Add((frame,points,lamps.Count));
                var mat=stage.worldToLocalMatrix*frame.localToWorldMatrix;
                foreach(var a in points){
                    var at=mat.MultiplyPoint3x4(a);
                    lamps.Add(new Vector4(at.x,at.y,at.z,a.w*frame.localScale.x));
                }
            }
            fixtures.Clear();
            var pose=p.Animate;
            var lights=lamps.ToArray();
            var sparks=CabinetSprites(stage,"Festoon",Mathf.Max(1,lights.Length),1);
            var respond=MakeResponse(p);
            return (age,mode)=>{
                pose(age,mode);
                float t=RoomPhase(1.8);
                foreach(var (frame,points,offset) in hanging){
                    var mat=Matrix4x4.TRS(frame.localPosition,frame.localRotation,frame.localScale);
                    for(int i=0;i<points.Length;i++){
                        var a=points[i];
                        var at=mat.MultiplyPoint3x4(a);
                        lights[offset+i]=new Vector4(at.x,at.y,at.z,a.w*frame.localScale.x);
                    }
                }
                for(int i=0;i<lights.Length;i++){
                    var a=lights[i];
                    float ripple=Pulse(age-.046f*(i%12),.64f);
                    float shimmer=.73f+.29f*Wave(t+i*1.74f)+ripple*.79f;
                    var hue=p.Id==Toy.Organ?PolarLight:GoldLight;
                    if(p.Id==Toy.Mantel && age<(mode==1?5:2.4f))hue=ChimeTint(mode,age);
                    sparks.Put(a,a.w*shimmer,hue,.7f+.26f*ripple);
                }
                sparks.Draw();
                respond(age,mode);
            };
        }
    }
}
