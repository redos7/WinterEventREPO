using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestWing
    {
        // The five stands share one static mesh in QuestWing.glb. Keep the
        // original UVs and normals, but hang the bell from its actual axle.
        Mesh bellStand, bellCasting;
        Material bellBronze;
        readonly List<Transform> axles = new();

        void HangBell(Transform frame, MeshRenderer stand)
        {
            var filter=frame.GetComponent<MeshFilter>();
            if(!bellCasting)
            {
                var mesh=filter.sharedMesh;
                var vertices=mesh.vertices;
                var triangles=mesh.triangles;
                var fixedPart=new List<int>();
                var movingPart=new List<int>();
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var p=(vertices[triangles[i]]+vertices[triangles[i+1]]+vertices[triangles[i+2]])/3;
                    // The lip extends to .583 m, the nearest post starts at
                    // .664 m and the underside of the beam is at 1.585 m.
                    var part=Mathf.Abs(p.x*frame.localScale.x)<.62f && p.y*frame.localScale.y<1.50f ? movingPart : fixedPart;
                    part.Add(triangles[i]);part.Add(triangles[i+1]);part.Add(triangles[i+2]);
                }
                if(fixedPart.Count==0 || movingPart.Count==0)return;
                Mesh Section(List<int> indices,string name)
                {
                    var section=Instantiate(mesh);
                    section.name=name;
                    section.SetTriangles(indices,0);
                    owned.Add(section);
                    return section;
                }
                bellStand=Section(fixedPart,"Belfry • oak stand");
                bellCasting=Section(movingPart,"Belfry • swinging bronze");
                bellBronze=new Material(stand.sharedMaterial){name="Belfry • polished casting"};
                if(bellBronze.HasProperty("_Color"))bellBronze.color=new Color(1.38f,1.19f,.92f);
                if(bellBronze.HasProperty("_Glossiness"))bellBronze.SetFloat("_Glossiness",.51f);
                owned.Add(bellBronze);
            }
            filter.sharedMesh=bellStand;
            var axle=new GameObject("Bell axle").transform;
            axle.SetParent(frame,false);
            axle.localPosition=Vector3.up*(1.49f/frame.localScale.y);
            var casting=new GameObject("Bell casting");
            casting.transform.SetParent(axle,false);
            casting.transform.localPosition=-axle.localPosition;
            casting.AddComponent<MeshFilter>().sharedMesh=bellCasting;
            casting.AddComponent<MeshRenderer>().sharedMaterial=bellBronze;
            axles.Add(axle);
        }

        internal Transform BellAxle(Vector3 point)
        {
            foreach(var t in axles)if(t && (t.position-point).sqrMagnitude<1.2f)return t;
            return null;
        }
    }
}
