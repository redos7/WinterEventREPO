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
        Vector3 lie=Vector3.up;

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
            // The quads move, their bounds do not follow by themselves. Left
            // at a point by the stall they took every shadow and print away
            // whenever the stall was out of the picture, and the cat floated.
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*60);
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
                // Wide enough to show around the pad or the flank that casts it.
                tex.SetPixel(i+size,j,new Color(.065f,.095f,.18f,falloff*Mathf.Sqrt(falloff)));
            }
            tex.Apply(true,true);
            return tex;
        }

        void Quad(int i, Vector3 at,Vector3 forward,float width,float length)
        {
            // Lie along the snow and stay just clear of it, in the stall's axes.
            forward=Vector3.ProjectOnPlane(forward,lie).normalized;
            at+=lie*.004f;
            var across=Vector3.Cross(lie,forward)*width;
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
                lie=floor.InverseTransformDirection(rig.Root.parent.TransformDirection(rig.Lie));
                Vector3 Onto(Vector3 world,out float height)
                {
                    float snow=rig.Snow(world);
                    height=world.y-snow;
                    world.y=snow;
                    return floor.InverseTransformPoint(world);
                }
                // A cat on its back shades the snow with its whole length.
                float laid=rig.Tipped;
                var centre=Onto(Vector3.Lerp(rig.Ground,.5f*(rig.RestAt(1)+rig.RestAt(2)),laid),out _);
                var forward=floor.InverseTransformDirection(rig.Root.forward);
                Quad(Capacity,centre,forward,.20f,.32f+.04f*laid);
                Opacity(Capacity,.30f+.28f*laid);
                for (int i=0;i<4;i++)
                {
                    var at=Onto(rig.PawAt(i),out float height);
                    float lift=Mathf.Max(0,height-.026f*StallCatRig.Scale);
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
                    // Off its feet, the skull, the shoulders, the rump and
                    // the tail touch the snow instead.
                    var rest=Onto(rig.RestAt(i),out _);
                    float broad=i==0 ? .135f : i==3 ? .07f : .125f;
                    Quad(Capacity+1+i,Vector3.Lerp(at,rest,laid),laid<.5f ? toe : forward,
                        Mathf.Lerp(.074f+lift,broad,laid),Mathf.Lerp(.086f+lift,broad,laid));
                    Opacity(Capacity+1+i,Mathf.Lerp(.72f/(1+lift*90),.7f,laid));
                }
                var ball=Onto(rig.YarnAt,out float above);
                float gap=Mathf.Max(0,above-.042f*StallCatRig.Scale);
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
