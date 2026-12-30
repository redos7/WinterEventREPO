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
   for(int sub=0;sub<src.subMeshCount;sub++){var tri=src.GetTriangles(sub);var dest=new List<int>();bool center=mats[sub].name.IndexOf("Wine",StringComparison.OrdinalIgnoreCase)>=0;var sides=center?null:Sides(tri,v.Select(p=>root.InverseTransformPoint(cloth.TransformPoint(p))).ToArray(),mats[sub].name);
    for(int i=0;i<tri.Length;i+=3){float side=0;for(int k=0;k<3;k++)side+=root.InverseTransformPoint(cloth.TransformPoint(v[tri[i+k]])).x;side=side<0?-1:1;
     for(int k=0;k<3;k++){int id=tri[i+k];dest.Add(vertices.Count);vertices.Add(v[id]);normals.Add(n[id]);uvs.Add(uv.Length>id?uv[id]:Vector2.zero);float x=root.InverseTransformPoint(cloth.TransformPoint(v[id])).x;movement.Add(center?side*(3.34f+Mathf.Abs(x)*.12f)-x:sides[i/3]?side*(Post-(Post-Mathf.Abs(x))*.42f)-x:0);}}
    indices.Add(dest.ToArray());}
   mesh=new Mesh{name="Opening velvet curtains"};mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.subMeshCount=indices.Count;for(int i=0;i<indices.Count;i++)mesh.SetTriangles(indices[i],i);filter.sharedMesh=mesh;original=vertices.ToArray();animated=new Vector3[original.Length];shifts=movement.ToArray();
   if(!movement.Any(x=>Mathf.Abs(x)>.1f))throw new InvalidOperationException("Central velvet curtain material not found");
  }
  // The tied curtains at the sides came in to 2.68 m from the middle and hid a seventh of every film (the picture is 6 m wide): they are
  // gathered towards the posts of the arch as the middle one opens, their bands with them. In the model each is a piece of its own that
  // hangs from behind the valance nearly to the floor; what stays above (the valance, its cords) does not move.
  const float Post=3.86f;
  static bool[] Sides(int[] tri,Vector3[] at,string material)
  {
   var which=new bool[tri.Length/3];if(material.IndexOf("Cranberry",StringComparison.OrdinalIgnoreCase)<0&&material.IndexOf("Brass",StringComparison.OrdinalIgnoreCase)<0)return which;
   var known=new Dictionary<(int,int,int),int>();var up=new List<int>();var low=new List<float>();var near=new List<float>();var of=new int[tri.Length];
   int Root(int a){while(up[a]!=a)a=up[a]=up[up[a]];return a;}
   for(int i=0;i<tri.Length;i++)
   {
    var p=at[tri[i]];var key=(Mathf.RoundToInt(p.x*2000),Mathf.RoundToInt(p.y*2000),Mathf.RoundToInt(p.z*2000));
    if(!known.TryGetValue(key,out int n)){known[key]=n=up.Count;up.Add(n);low.Add(p.y);near.Add(Mathf.Abs(p.x));}
    of[i]=n;if(i%3==0)continue;
    int a=Root(of[i-i%3]),b=Root(n);if(a==b)continue;up[b]=a;low[a]=Mathf.Min(low[a],low[b]);near[a]=Mathf.Min(near[a],near[b]);
   }
   for(int i=0;i<which.Length;i++){int r=Root(of[i*3]);which[i]=low[r]<3&&near[r]>2.3f;}
   return which;
  }
  internal void Tick(bool open){float target=open?1:0;float next=Mathf.MoveTowards(opened,target,Time.unscaledDeltaTime*.65f);if(next==opened)return;opened=next;float t=opened*opened*(3-2*opened);Vector3 axis=cloth.InverseTransformVector(root.right);for(int i=0;i<original.Length;i++)animated[i]=original[i]+axis*(shifts[i]*t);mesh.vertices=animated;mesh.RecalculateBounds();mesh.RecalculateNormals();}
  public void Dispose(){if(mesh)UnityEngine.Object.Destroy(mesh);}
 }
}
