using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // A single sheet of soft camera-facing lights for the entire stop. Keep the
        // sprite data in estate space so the same artwork works on a rotated venue.
        sealed class VillageLights
        {
            readonly Mesh mesh;
            readonly List<Vector3> vertices=new(2048);
            readonly List<Color32> colours=new(2048);
            readonly List<int> indices=new(3072);
            readonly List<Vector2> uv=new(2048);
            readonly List<(Vector3 p,float size,Color colour)> lamps=new();
            readonly List<Vector3> snow=new();
            readonly Color amber=new(1,.55f,.16f,.48f);
            readonly Color blue=new(.58f,.84f,1,.88f);
            Vector3 eye;

            public VillageLights(Transform parent,Material paint,Mesh sheet,Village stop)
            {
                mesh=sheet;
                mesh.MarkDynamic();
                var obj=new GameObject("Window light and drifting snow");
                obj.transform.SetParent(parent,false);
                obj.AddComponent<MeshFilter>().sharedMesh=sheet;
                var renderer=obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=paint;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                void Glow(float x,float y,float z,float r) => lamps.Add((new Vector3(x,y,z),r,amber));
                foreach(var shelf in stop.Shelves)
                {
                    var x=shelf.x;
                    var z=shelf.z+1.33f;
                    for(int k=-1;k<=1;k+=2)
                    {
                        Glow(x+1.53f*k,-2.54f,z+2.39f,.838f);
                        Glow(x+1.53f*k,-2.54f,z-2.39f,.73f);
                        Glow(x+2.44f*k,-2.396f,z+.93f,.927f);
                        for(int i=0;i<4;i++)
                        {
                            float u=1.116f+.445f*i;
                            Glow(x+u*k,-1.261f-.167f*u,z+2.507f,.21f);
                        }
                    }
                }
                for(int k=-1;k<=1;k+=2)Glow(stop.Gate.x+k*1.906f,-1.51f,4.287f,.68f);
                for(int i=0;i<16;i++)
                {
                    float a=(i+.5f)*Mathf.PI/8;
                    Glow(stop.Globe.x+.963f*Mathf.Sin(a),-1.672f,stop.Globe.z+.963f*Mathf.Cos(a),.234f);
                }
                var random=new System.Random(1741);
                float Next() => (float)random.NextDouble();
                for(int i=0;i<442;i++)
                {
                    float x=stop.Globe.x+17.44f*(Next()-.5f),z=-9.37f+Next()*13.541f;
                    bool inside=false;
                    foreach(var shelf in stop.Shelves)
                        if(Mathf.Abs(x-shelf.x)<2.64f && Mathf.Abs(z-shelf.z-1.33f)<2.58f)inside=true;
                    if(!inside && (new Vector2(x-stop.Globe.x,z-stop.Globe.z)).sqrMagnitude>1.19f)
                        snow.Add(new Vector3(x,Next(),z));
                }
            }

            void Sprite(Vector3 p,float r,Color c)
            {
                var towards=eye-p;
                float d=towards.sqrMagnitude;
                if(d<.044f || d>480) return;
                c.a*=Mathf.Clamp01(d*2);
                var right=Vector3.Cross(towards,Vector3.up).normalized*r;
                var up=Vector3.Cross(right,towards.normalized);
                int i=vertices.Count;
                vertices.Add(p-right-up); vertices.Add(p-right+up); vertices.Add(p+right+up); vertices.Add(p+right-up);
                for(int k=0;k<4;k++)colours.Add(c);
                if(i<uv.Count)return;
                uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }

            public void Draw(Vector3 at,Village v,float time,int mask)
            {
                eye=at;
                vertices.Clear();
                colours.Clear();
                foreach(var lamp in lamps)
                    Sprite(lamp.p,lamp.size*(.973f+.027f*Mathf.Sin(time*2.3f+lamp.p.z)),lamp.colour);
                foreach(var p in snow)
                {
                    float t=Mathf.Repeat(p.y+time*(.094f+.041f*Mathf.Sin(p.x*7)),1);
                    float a=time*.89f+p.z*12;
                    var pos=new Vector3(p.x+.214f*Mathf.Cos(a),-1.014f-2.619f*t,p.z+.097f*Mathf.Sin(a));
                    Sprite(pos,.026f+.016f*p.y,new Color(.84f,.935f,1,Mathf.Clamp01(9*t*(1-t))));
                }
                for(int j=0;j<4;j++)
                {
                    if(j==3 ? v.Open<.3f : (mask&(1<<j))==0)continue;
                    bool show=j==3;
                    var p=show?v.Globe:v.Shelves[j];
                    for(int i=0;i<(show?53:13);i++)
                    {
                        float t=Mathf.Repeat(time*.47f+i*.382f,1);
                        float a=i*2.39f-time*1.49f;
                        float r=(show?.645f:.312f)*(.9f+.19f*Mathf.Sin(i*5+t*4));
                        var pos=p+new Vector3(r*Mathf.Cos(a),show?1.28f*t-.21f:.64f*t-.098f,r*Mathf.Sin(a));
                        float size=(show?.061f:.039f)*Mathf.Sin(t*Mathf.PI);
                        Sprite(pos,size,i%3==0?blue:new Color(1,.76f,.28f,1));
                    }
                }
                mesh.Clear();
                if(vertices.Count==0)return;
                mesh.SetVertices(vertices);
                mesh.SetColors(colours);
                mesh.SetUVs(0,uv,0,vertices.Count);
                mesh.SetTriangles(indices,0,vertices.Count/4*6,0);
            }
        }
    }
}
