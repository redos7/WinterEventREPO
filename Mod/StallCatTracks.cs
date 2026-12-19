using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // One batch on the flat apron. The first quads stay on their prints
    // while the last six follow the body, paws and toy above the snow.
    internal sealed class StallCatTracks
    {
        const int Capacity=48, Quads=Capacity+6;
        const float Life=5;
        readonly float[] expires=new float[Capacity];
        readonly Vector3[] vertices=new Vector3[4*Quads];
        readonly Color32[] colours=new Color32[4*Quads];
        readonly Transform floor;
        readonly Mesh mesh;
        readonly GameObject layer;
        int next;
        float last;

        internal StallCatTracks(Transform floor,Shader shader,List<Object> owned)
        {
            this.floor=floor;
            layer=new GameObject("Tabby tracks");
            layer.transform.SetParent(floor,false);
            layer.SetActive(false);
            var mask=Mask();
            var mat=new Material(shader) {name=layer.name,mainTexture=mask,renderQueue=2998};
            mesh=new Mesh {name=layer.name};
            owned.Add(mask); owned.Add(mat); owned.Add(mesh);
            var uv=new Vector2[vertices.Length];
            var triangles=new int[Quads*6];
            for (int i=0;i<Quads;i++)
            {
                int j=i*4, k=i*6;
                float u=i<Capacity ? 0 : .5f;
                uv[j]=new Vector2(u,0); uv[j+1]=new Vector2(u,1);
                uv[j+2]=new Vector2(u+.5f,1); uv[j+3]=new Vector2(u+.5f,0);
                triangles[k]=j; triangles[k+1]=j+1; triangles[k+2]=j+2;
                triangles[k+3]=j; triangles[k+4]=j+2; triangles[k+5]=j+3;
            }
            mesh.MarkDynamic();
            mesh.vertices=vertices; mesh.uv=uv; mesh.colors32=colours; mesh.triangles=triangles;
            layer.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        // A lobed pad and four toes, edged in displaced snow. The second
        // cell is a soft contact shadow that spreads and fades on lift.
        static Texture2D Mask()
        {
            const int size=64;
            var tex=new Texture2D(size*2,size,TextureFormat.RGBA32,true) {
                name="Tabby paw",wrapMode=TextureWrapMode.Clamp,anisoLevel=4
            };
            for (int j=0;j<size;j++)
            for (int i=0;i<size;i++)
            {
                float x=(2*i+1f)/size-1, y=(2*j+1f)/size-1, u=Mathf.Abs(x);
                float Oval(float dx,float dy,float w,float h) =>
                    new Vector2((u-dx)/w,(y-dy)/h).magnitude;
                float pad=Mathf.Min(Oval(.21f,-.34f,.275f,.245f),Oval(0,-.21f,.32f,.31f));
                float toes=Mathf.Min(Oval(.18f,.49f,.14f,.21f),Oval(.53f,.235f,.14f,.19f));
                float d=Mathf.Min(pad,toes)+.046f*Mathf.Sin(36*x)*Mathf.Sin(21*y+7*x);
                var ink=Color.Lerp(new Color(.16f,.24f,.38f),new Color(.78f,.87f,1),Mathf.SmoothStep(0,1,(d-.64f)/.58f));
                ink.a=.43f*Mathf.Clamp01((1.45f-d)*1.8f);
                tex.SetPixel(i,j,ink);
                float falloff=Mathf.Clamp01(1-x*x-y*y);
                tex.SetPixel(i+size,j,new Color(.065f,.095f,.18f,falloff*falloff*falloff));
            }
            tex.Apply(true,true);
            return tex;
        }

        void Quad(int i, Vector3 at,Vector3 forward,float width,float length)
        {
            // Stay just clear of the snow, in the stall's axes.
            at.y+=.002f;
            var across=Vector3.Cross(Vector3.up,forward)*width;
            var along=forward*length;
            int j=i*4;
            vertices[j]=at-across-along; vertices[j+1]=at-across+along;
            vertices[j+2]=at+across+along; vertices[j+3]=at+across-along;
        }

        void Opacity(int i,float alpha)
        {
            var tint=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(alpha)));
            int j=i*4;
            colours[j]=colours[j+1]=colours[j+2]=colours[j+3]=tint;
        }

        internal void Clear()
        {
            layer.SetActive(false);
            System.Array.Clear(expires,0,Capacity);
            next=0;
        }

        internal void Step(StallCatRig rig, StallCatCues cues)
        {
            float t=cues.Time;
            if (t<last || t-last>Life) Clear();
            last=t;
            if (cues.OnSnow)
            {
                var centre=floor.InverseTransformPoint(rig.Root.position);
                var forward=floor.InverseTransformDirection(rig.Root.forward);
                Quad(Capacity,centre,forward,.20f,.32f);
                Opacity(Capacity,.36f);
                for (int i=0;i<4;i++)
                {
                    var at=floor.InverseTransformPoint(rig.PawAt(i));
                    float lift=Mathf.Max(0,at.y-centre.y-.026f*StallCatRig.Scale);
                    at.y=centre.y;
                    var toe=floor.InverseTransformDirection(rig.PawForward(i));
                    toe.y=0;
                    toe.Normalize();
                    if ((cues.SnowPaws & (1<<i))!=0 && lift<.012f)
                    {
                        float radius=i<2 ? .043f : .039f;
                        Quad(next,at,toe,radius,radius);
                        expires[next]=t+Life;
                        next=(next+1)%Capacity;
                    }
                    Quad(Capacity+1+i,at,toe,.067f+lift,.078f+lift);
                    Opacity(Capacity+1+i,.6f/(1+lift*90));
                }
                var ball=floor.InverseTransformPoint(rig.YarnAt);
                float gap=Mathf.Max(0,ball.y-centre.y-.042f*StallCatRig.Scale);
                ball.y=centre.y;
                float spread=.072f+.5f*gap;
                Quad(Capacity+5,ball,forward,spread,spread);
                Opacity(Capacity+5,.64f*rig.YarnSize/(1+gap*36));
            }
            else for (int i=Capacity;i<Quads;i++) Opacity(i,0);

            bool visible=cues.OnSnow;
            for (int i=0;i<Capacity;i++)
            {
                float remaining=expires[i]-t;
                visible|=remaining>0;
                Opacity(i,Mathf.SmoothStep(0,1,remaining/Life));
            }
            if (layer.activeSelf!=visible) layer.SetActive(visible);
            if (!visible) return;
            mesh.vertices=vertices;
            mesh.colors32=colours;
        }
    }
}
