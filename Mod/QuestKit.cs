using System.Collections.Generic;
using UnityEngine;
namespace StarlightCabaret
{
    // 2.25: a small mesh builder for the new rooms' moving and client-drawn parts (the safe's riveted door, hanging
    // wires, bezels, the handwheel, the curling scoreboard's cards). Many small pieces become one mesh and one draw
    // call per material, instead of a primitive (a 768-triangle sphere, an 80-triangle cylinder) per rivet.
    internal sealed class QuestKit
    {
        readonly List<Vector3> v=new List<Vector3>();readonly List<Vector3> n=new List<Vector3>();readonly List<int> t=new List<int>();
        internal int Triangles=>t.Count/3;
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
        {
            int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);for(int k=0;k<4;k++)n.Add(normal);
            t.Add(i);t.Add(i+1);t.Add(i+2);t.Add(i);t.Add(i+2);t.Add(i+3);
        }
        /// A box by centre and size, turned by `r`.
        internal void Box(Vector3 c,Vector3 s,Quaternion r)
        {
            var h=s*.5f;
            for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2)
            {
                var nn=Vector3.zero;nn[axis]=sign;var u=Vector3.zero;u[(axis+1)%3]=1;var w=Vector3.zero;w[(axis+2)%3]=1;
                Vector3 P(float a,float b){var p=Vector3.Scale(nn+u*a+w*b,h);return c+r*p;}
                if(sign>0)Quad(P(-1,-1),P(1,-1),P(1,1),P(-1,1),r*nn);else Quad(P(-1,-1),P(-1,1),P(1,1),P(1,-1),r*nn);
            }
        }
        internal void Box(Vector3 c,Vector3 s)=>Box(c,s,Quaternion.identity);
        /// A tube along a path of points (round, `sides` facets), open ends.
        internal void Tube(IList<Vector3> path,float radius,int sides=6)
        {
            if(path.Count<2)return;
            int start=v.Count;
            var dir=(path[1]-path[0]).normalized;
            var side=Vector3.Cross(dir,Mathf.Abs(dir.y)>.95f?Vector3.right:Vector3.up).normalized;
            for(int i=0;i<path.Count;i++)
            {
                // Transport the preceding frame around bends instead of changing
                // reference axes halfway through a nearly vertical pipe or wire.
                var incoming=i>0?(path[i]-path[i-1]).normalized:dir;
                var outgoing=i<path.Count-1?(path[i+1]-path[i]).normalized:incoming;
                var tangent=(incoming+outgoing).normalized;
                if(tangent.sqrMagnitude<.5f)tangent=dir;
                side=Quaternion.FromToRotation(dir,tangent)*side;
                dir=tangent;
                var other=Vector3.Cross(side,dir);
                for(int k=0;k<sides;k++){float a=k*Mathf.PI*2/sides;var o=side*Mathf.Cos(a)+other*Mathf.Sin(a);v.Add(path[i]+o*radius);n.Add(o);}
            }
            for(int i=0;i<path.Count-1;i++)Join(start+i*sides,start+(i+1)*sides,sides);
        }
        void Join(int first,int next,int sides)
        {
            for(int k=0;k<sides;k++)
            {
                int a=first+k,b=first+(k+1)%sides,c=next+k,d=next+(k+1)%sides;
                t.Add(a);t.Add(c);t.Add(b);t.Add(b);t.Add(c);t.Add(d);
            }
        }
        /// A ring (torus) around local z of r. Rotate one radial profile around
        /// the axis, joining the last section directly to the first.
        internal void Ring(Vector3 c,Quaternion r,float radius,float tube,int segments=20,int sides=6)
        {
            int start=v.Count;
            var axis=r*Vector3.forward;
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments;
                var radial=r*new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                for(int k=0;k<sides;k++)
                {
                    float b=k*Mathf.PI*2/sides;
                    var normal=radial*Mathf.Cos(b)+axis*Mathf.Sin(b);
                    v.Add(c+radial*radius+normal*tube);
                    n.Add(normal);
                }
                Join(start+i*sides,start+(i+1)%segments*sides,sides);
            }
        }
        /// A capped cylinder along local z of `r` (a rod, a bolt, a hub, a disc).
        internal void Cylinder(Vector3 c,Quaternion r,float radius,float length,int sides=12)
        {
            var axis=r*Vector3.forward;var a=c-axis*length*.5f;var b=c+axis*length*.5f;
            var side=r*Vector3.right;var other=r*Vector3.up;int start=v.Count;
            for(int k=0;k<=sides;k++){float ang=k*Mathf.PI*2/sides;var o=side*Mathf.Cos(ang)+other*Mathf.Sin(ang);v.Add(a+o*radius);n.Add(o);v.Add(b+o*radius);n.Add(o);}
            for(int k=0;k<sides;k++){int i=start+k*2;t.Add(i);t.Add(i+2);t.Add(i+1);t.Add(i+2);t.Add(i+3);t.Add(i+1);}
            foreach(var (end,sign) in new[]{(a,-1f),(b,1f)})
            {
                int centre=v.Count;v.Add(end);n.Add(axis*sign);
                for(int k=0;k<=sides;k++){float ang=k*Mathf.PI*2/sides;v.Add(end+(side*Mathf.Cos(ang)+other*Mathf.Sin(ang))*radius);n.Add(axis*sign);}
                for(int k=0;k<sides;k++){if(sign>0){t.Add(centre);t.Add(centre+k+1);t.Add(centre+k+2);}else{t.Add(centre);t.Add(centre+k+2);t.Add(centre+k+1);}}
            }
        }
        /// A sagging line between two points (a hanging wire, a bulb string): `sag` metres down at the middle, bowed by `bow`.
        internal static List<Vector3> Sag(Vector3 a,Vector3 b,float sag,Vector3 bow,int steps=10)
        {
            var path=new List<Vector3>();for(int i=0;i<=steps;i++){float s=i/(float)steps,k=4*s*(1-s);path.Add(Vector3.Lerp(a,b,s)+Vector3.down*sag*k+bow*k);}return path;
        }
        internal Mesh Build(string name)
        {
            var m=new Mesh{name=name};if(v.Count>65000)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);m.SetNormals(n);m.SetTriangles(t,0);m.RecalculateBounds();return m;
        }
        /// The mesh as an object under `parent` (local coordinates), drawn in `material`.
        internal GameObject Make(Transform parent,Material material,string name,List<Object> owned,bool shadows=false)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);var mesh=Build(name);owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=shadows?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;return go;
        }
        // A coloured scale on a dial. The arcs meet at exact angles, clockwise
        // from noon. Rebuild only when the server changes the working limits.
        internal static void Dial(Mesh mesh,float inner,float outer,float start,params (float end, Color tint)[] arcs)
        {
            var points=new List<Vector3>(); var colours=new List<Color>(); var triangles=new List<int>();
            foreach(var arc in arcs)
            {
                for(int i=0;i<=24;i++)
                {
                    float a=Mathf.Lerp(start,arc.end,i/24f)*Mathf.Deg2Rad;
                    var dir=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                    int n=points.Count;
                    points.Add(dir*inner);points.Add(dir*outer);colours.Add(arc.tint);colours.Add(arc.tint);
                    if(i==0)continue;
                    triangles.Add(n-2);triangles.Add(n-1);triangles.Add(n);
                    triangles.Add(n);triangles.Add(n-1);triangles.Add(n+1);
                }
                start=arc.end;
            }
            mesh.SetVertices(points);mesh.SetColors(colours);mesh.SetTriangles(triangles,0);
        }

        /// A soft round dot texture for particles (dust, snow, sparks).
        static Texture2D dot;
        internal static Material Particles(Color c,List<Object> owned)
        {
            if(!dot){dot=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Quest kit dot",wrapMode=TextureWrapMode.Clamp};var px=new Color32[32*32];
                for(int y=0;y<32;y++)for(int x=0;x<32;x++){float d=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f))/15.5f;byte a=(byte)(255*Mathf.Clamp01(1-d*d));px[y*32+x]=new Color32(255,255,255,a);}
                dot.SetPixels32(px);dot.Apply();}
            var m=new Material(Shader.Find("Sprites/Default")){mainTexture=dot,color=c};owned.Add(m);return m;
        }
        /// Whether the camera that draws the frame is inside a box (effects run only while somebody looks into the room).
        internal static bool Watched(Vector3 min,Vector3 max)
        {
            var cam=Camera.main;if(!cam)return false;var p=cam.transform.position;
            return p.x>min.x-1&&p.x<max.x+1&&p.y>min.y-1&&p.y<max.y+1&&p.z>min.z-1&&p.z<max.z+1;
        }
    }
}
