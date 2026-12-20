using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal static class TrainTicketArt
    {
        // The two printed sides meet at a cut edge. A slight bow lets the card
        // rest on either side of its 32 x 5 x 16 cm grab box. All cuts are in
        // the artwork's pixel coordinates, including the hole through the stub.
        internal static Mesh Card()
        {
            const float stub=764, punch=891, radius=30, corner=34;
            var cuts=new SortedSet<float>();
            for(int i=0;i<=1024;i+=32)cuts.Add(i);
            for(int i=0;i<=16;i++)
            {
                float step=Mathf.Cos(i*Mathf.PI/16);
                cuts.Add(punch+step*radius);
                cuts.Add(stub+step*corner);
                if(i<=8){cuts.Add(Mathf.Max(0,step*corner));cuts.Add(Mathf.Min(1024,1024-step*corner));}
            }
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            float Arc(float r,float dx)=>Mathf.Sqrt(Mathf.Max(0,r*r-dx*dx));
            float Outside(float x)=>256-Arc(corner,Mathf.Min(Mathf.Min(x,1024-x),Mathf.Abs(stub-x)));
            Vector3 At(float x,float z,float side)
            {
                float u=x/512-1;
                return new Vector3(u*.16f,.022f-.044f*u*u+side*.003f,z*(.16f/512));
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool edge=false)
            {
                int i=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                if(edge)
                {
                    // Sample the unprinted margin for the paper thickness.
                    uv.Add(new Vector2(.2f,.012f));uv.Add(new Vector2(.22f,.012f));
                    uv.Add(new Vector2(.22f,.028f));uv.Add(new Vector2(.2f,.028f));
                }
                else
                {
                    // Reverse the print vertically underneath, keeping words readable.
                    float sign=Vector3.Cross(b-a,c-a).y>0?1:-1;
                    for(int j=i;j<i+4;j++)
                        uv.Add(new Vector2(.5f+points[j].x/.32f,.5f+sign*points[j].z/.16f));
                }
                triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
                triangles.Add(i);triangles.Add(i+2);triangles.Add(i+3);
            }
            float a=0;
            foreach(float b in cuts)
            {
                if(b<=a)continue;
                float l=Outside(a),r=Outside(b),holeL=Arc(radius,a-punch),holeR=Arc(radius,b-punch);
                for(int side=-1;side<=1;side+=2)
                {
                    Quad(At(a,-side*l,side),At(a,-side*holeL,side),At(b,-side*holeR,side),At(b,-side*r,side));
                    Quad(At(a,side*holeL,side),At(a,side*l,side),At(b,side*r,side),At(b,side*holeR,side));
                    Quad(At(a,-side*l,side),At(b,-side*r,side),At(b,-side*r,-side),At(a,-side*l,-side),true);
                    if(holeL>0||holeR>0)
                        Quad(At(a,side*holeL,side),At(b,side*holeR,side),At(b,side*holeR,-side),At(a,side*holeL,-side),true);
                }
                a=b;
            }
            for(int side=-1;side<=1;side+=2)
            {
                float x=side>0?1024:0, z=Outside(x);
                Quad(At(x,-z,-side),At(x,-z,side),At(x,z,side),At(x,z,-side),true);
            }
            var mesh=new Mesh{name="Winterglass punched train ticket"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
