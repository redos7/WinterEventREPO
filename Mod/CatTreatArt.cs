using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The stall portrait and the bite at the muzzle use the same little baked fish.
    internal static class CatTreatArt
    {
        internal static GameObject Model(Transform parent, List<Object> owned)
        {
            var fish = new GameObject("Fish biscuit", typeof(MeshFilter), typeof(MeshRenderer));
            fish.transform.SetParent(parent, false);
            // Clockwise from the nose. Both faces fan out from the narrow tail joint.
            Vector2[] outline = {
                new(38,0), new(35,-7), new(27,-13), new(16,-17), new(5,-18),
                new(-7,-15), new(-21,-6), new(-34,-14), new(-38,-13),
                new(-34,0), new(-38,13), new(-34,14), new(-21,6),
                new(-7,15), new(5,18), new(16,17), new(27,13), new(35,7)
            };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            int Point(Vector2 p, float depth)
            {
                vertices.Add(new Vector3(p.x,p.y,depth) * .001f);
                uv.Add(new Vector2(.5f+p.x/80,.5f+p.y/40));
                return vertices.Count-1;
            }
            var joint = new Vector2(-21,0);
            for (int side = -1; side <= 1; side += 2)
            {
                int center = Point(joint, 5*side);
                for (int i=0; i<outline.Length; i++)
                {
                    var a=outline[i];
                    var b=outline[(i+1)%outline.Length];
                    if (side>0) (a,b)=(b,a);
                    int outerA=Point(a,0), outerB=Point(b,0);
                    int innerA=Point(a*.91f,5*side), innerB=Point(b*.91f,5*side);
                    triangles.AddRange(new[]{center,innerA,innerB, innerA,outerA,outerB, innerA,outerB,innerB});
                }
            }
            var mesh = new Mesh { name="Bevelled biscuit" };
            owned.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            fish.GetComponent<MeshFilter>().sharedMesh=mesh;

            var crust=new Texture2D(160,80,TextureFormat.RGBA32,true) { name="Toasted scales" };
            owned.Add(crust);
            var pixels = new Color32[160*80];
            for(int i=0; i<pixels.Length; i++)
            {
                float x=(i%160-80)*.5f, y=(i/160-40)*.5f;
                float eye=(x-25)*(x-25)+(y-4)*(y-4);
                float stripe=x+.032f*y*y;
                bool scales=Mathf.Abs(y)<10 && (Mathf.Abs(stripe-2)<1.4f || Mathf.Abs(stripe-10)<1.4f);
                bool fin=x < -24 && Mathf.Abs(Mathf.Abs(y)+.45f*(x+22))<1;
                int crumb=(i*31+i/160*17+i*i%53)%24;
                pixels[i]=eye<9 ? new Color32(72,35,19,255) :
                    scales || fin ? new Color32(168,78,27,255) :
                    new Color32((byte)(255-crumb),(byte)(180-crumb),(byte)(81-crumb),255);
            }
            crust.SetPixels32(pixels);
            crust.Apply(true,true);
            var mat=new Material(WardrobeModels.LitShader()) { name="Honey crust" };
            owned.Add(mat);
            foreach (string key in new[]{"_MainTex","_BaseMap","_EmissionMap"})
                if (mat.HasProperty(key)) mat.SetTexture(key,crust);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor",Color.white*.22f);
                mat.EnableKeyword("_EMISSION");
            }
            foreach (string key in new[]{"_Smoothness","_Glossiness"})
                if (mat.HasProperty(key)) mat.SetFloat(key,.19f);
            fish.GetComponent<MeshRenderer>().sharedMaterial=mat;
            return fish;
        }
    }
}
