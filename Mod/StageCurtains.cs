using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace StarlightCabaret {
 internal sealed class StageCurtains:IDisposable {
  Mesh mesh;Vector3[] original,animated;float[] shifts;float opened;Transform cloth,root;
  internal float Aperture => opened;
  internal StageCurtains(Transform root){this.root=root;cloth=root.GetComponentsInChildren<Transform>(true).First(t=>t.name.StartsWith("07 | Scalloped"));var filter=cloth.GetComponent<MeshFilter>();var src=filter.sharedMesh;var mats=cloth.GetComponent<Renderer>().sharedMaterials;
   var vertices=new List<Vector3>();var normals=new List<Vector3>();var uvs=new List<Vector2>();var movement=new List<float>();var indices=new List<int[]>();var v=src.vertices;var n=src.normals;var uv=src.uv;
   for(int sub=0;sub<src.subMeshCount;sub++){var tri=src.GetTriangles(sub);var dest=new List<int>();bool center=mats[sub].name.IndexOf("Wine",StringComparison.OrdinalIgnoreCase)>=0;
    for(int i=0;i<tri.Length;i+=3){float side=0;for(int k=0;k<3;k++)side+=root.InverseTransformPoint(cloth.TransformPoint(v[tri[i+k]])).x;side=side<0?-1:1;
     for(int k=0;k<3;k++){int id=tri[i+k];dest.Add(vertices.Count);vertices.Add(v[id]);normals.Add(n[id]);uvs.Add(uv.Length>id?uv[id]:Vector2.zero);float x=root.InverseTransformPoint(cloth.TransformPoint(v[id])).x;movement.Add(center?side*(3.05f+Mathf.Abs(x)*.18f)-x:0);}}
    indices.Add(dest.ToArray());}
   mesh=new Mesh{name="Opening velvet curtains"};mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.subMeshCount=indices.Count;for(int i=0;i<indices.Count;i++)mesh.SetTriangles(indices[i],i);filter.sharedMesh=mesh;original=vertices.ToArray();animated=new Vector3[original.Length];shifts=movement.ToArray();
   if(!movement.Any(x=>Mathf.Abs(x)>.1f))throw new InvalidOperationException("Central velvet curtain material not found");
  }
  internal void Tick(bool open){float target=open?1:0;float next=Mathf.MoveTowards(opened,target,Time.unscaledDeltaTime*.65f);if(next==opened)return;opened=next;float t=opened*opened*(3-2*opened);Vector3 axis=cloth.InverseTransformVector(root.right);for(int i=0;i<original.Length;i++)animated[i]=original[i]+axis*(shifts[i]*t);mesh.vertices=animated;mesh.RecalculateBounds();mesh.RecalculateNormals();}
  public void Dispose(){if(mesh)UnityEngine.Object.Destroy(mesh);}
 }
}
