using UnityEngine;

namespace StarlightCabaret
{
    // One small mesh and a shared material keep snowfall independent of the host level's sky and weather.
    internal sealed class CourtyardSnow
    {
        const int Count=128;
        readonly Mesh mesh;
        readonly Vector3[] origins=new Vector3[Count];
        readonly Vector3[] vertices=new Vector3[Count*4];
        readonly float[] speeds=new float[Count], radii=new float[Count];
        readonly Bounds bounds=new Bounds(new Vector3(0,3,-20.8f),new Vector3(26,7,13));
        public CourtyardSnow(Mesh target)
        {
            mesh=target;mesh.MarkDynamic();
            var random=new System.Random(2412);
            var indices=new int[Count*12];
            for(int i=0;i<Count;i++)
            {
                origins[i]=new Vector3((float)random.NextDouble()*24-12,(float)random.NextDouble()*6,-26.7f+(float)random.NextDouble()*12);
                speeds[i]=.32f+(float)random.NextDouble()*.46f;
                radii[i]=.014f+(float)random.NextDouble()*.020f;
                int p=i*4,t=i*12;
                int[] diamond={0,1,2,0,2,3,2,1,0,3,2,0};
                for(int j=0;j<diamond.Length;j++)indices[t+j]=p+diamond[j];
            }
            // Front and back faces share vertices. Give the crystals an upward diffuse response
            // so the two windings do not cancel when illuminated by the moon.
            var normals=new Vector3[vertices.Length];
            for(int i=0;i<normals.Length;i++)normals[i]=Vector3.up;
            Tick(0);mesh.triangles=indices;mesh.normals=normals;mesh.bounds=bounds;
        }
        public void Tick(float time)
        {
            for(int i=0;i<Count;i++)
            {
                var c=origins[i];
                c.y=Mathf.Repeat(c.y-time*speeds[i],6.2f);
                c.x+=.31f*Mathf.Sin(i+time*.48f);
                c.z+=.15f*Mathf.Sin(i*.37f+time*.31f);
                var side=new Vector3(Mathf.Cos(i+time*.7f),0,Mathf.Sin(i+time*.7f))*radii[i];
                var up=Vector3.up*radii[i]*1.25f;
                int p=i*4;vertices[p]=c+up;vertices[p+1]=c+side;vertices[p+2]=c-up;vertices[p+3]=c-side;
            }
            mesh.vertices=vertices;
        }
    }
}
