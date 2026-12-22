using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // Each wingbeat is shared by one member of every school. Deform
        // three meshes, regardless of how many flights are visible.
        internal static object MantaPixels() => StarRays.SkinPixels();
        sealed class StarRays
        {
            const int Families = 4, Members = 3;
            internal const int Count = Families*Members;
            readonly Wing[] wings = new Wing[Members];
            readonly Transform[] bodies = new Transform[Count];
            float gathering, wheel; // wheel: all of them in one ring among the islands (StarThreads)
            readonly Vector3 lip;

            internal StarRays(Places room, Vector3 at, Material enamel)
            {
                lip = at;
                var atlas = Skin();
                var paint = new Material(enamel) { name="Night tide enamel", mainTexture=atlas };
                if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap",atlas);
                room.owned.Add(atlas);
                room.owned.Add(paint);
                for (int i=0; i<Members; i++)
                {
                    wings[i] = new Wing();
                    room.owned.Add(wings[i].Mesh);
                }
                for (int i=0; i<Count; i++)
                {
                    var obj = new GameObject("Celestial manta");
                    bodies[i] = obj.transform;
                    bodies[i].SetParent(room.doorFrame,false);
                    obj.AddComponent<MeshFilter>().sharedMesh = wings[i%Members].Mesh;
                    var draw = obj.AddComponent<MeshRenderer>();
                    draw.sharedMaterial = paint;
                    draw.shadowCastingMode = ShadowCastingMode.Off;
                    draw.receiveShadows = false;
                    draw.forceRenderingOff = true;
                    room.below.Add(draw);
                }
            }

            // UVs follow the wing from snout to trailing edge. The pattern
            // folds with the animal, including the luminous leading seam.
            internal static object SkinPixels()
            {
                const int w=512, h=256;
                var pixels = new Color32[w*h];
                var blue = new Color(.05f,.11f,.34f);
                var blueGreen = new Color(.08f,.67f,.85f);
                var ice = new Color(.53f,1,.97f);
                var amber = new Color(1,.74f,.29f);
                var random = new System.Random(1739);
                for (int x=0; x<w; x++)
                for (int y=0; y<h; y++)
                {
                    float s = Mathf.Abs((x+.5f)*2/w-1), f = (y+.5f)/h;
                    float edge = Mathf.Min(f,1-f);
                    float arc = Mathf.Sqrt(s*s*.77f+(f-.38f)*(f-.38f));
                    float rays = Mathf.Abs(Mathf.Sin((f+.12f*s*s)*29+2*Mathf.Sin(s*4)));
                    float glow = .44f+.32f*Mathf.Cos(s*8-4*f)+.19f*Mathf.Sin(arc*21);
                    var c = Color.Lerp(blue,blueGreen,glow*.88f);
                    c = Color.Lerp(c,ice,.43f*Mathf.Exp(-rays*7)*s+.59f*Mathf.Exp(-edge*31));
                    if (Mathf.Abs(arc-.15f)<.008f || Mathf.Abs(arc-.245f)<.005f ||
                        Mathf.Abs(f-.926f+.028f*Mathf.Cos(37*s))<.012f || s<.007f)
                        c = amber;
                    if (edge<.021f || s>.957f) c = ice;
                    if (edge<.008f) c = amber;
                    if (random.NextDouble()<.012) c = ice;
                    pixels[x+y*w] = c;
                }
                return pixels;
            }
            static Texture2D Skin()
            {
                const int w=512, h=256; var pixels = HallPixels.Take<Color32[]>("manta", SkinPixels);
                var skin = new Texture2D(w,h,TextureFormat.RGB24,true) {
                    name="Gilded star map", wrapMode=TextureWrapMode.Clamp, anisoLevel=4 };
                skin.SetPixels32(pixels);
                skin.Apply(true,true);
                return skin;
            }

            sealed class Wing
            {
                internal readonly Mesh Mesh;
                readonly Vector3[] rest, live, sine, cosine;
                // Precompute sin and cos terms of a travelling wave. The
                // trailing edge lags both the shoulders and the fin tips.
                public Wing()
                {
                    const int span=48, chord=14;
                    var points = new List<Vector3>();
                    var uv = new List<Vector2>();
                    var tris = new List<int>();
                    var a = new List<Vector3>();
                    var b = new List<Vector3>();
                    void Vertex(Vector3 p, Vector2 tex, float phase, Vector3 amplitude)
                    {
                        points.Add(p);
                        uv.Add(tex);
                        a.Add(amplitude*Mathf.Cos(phase));
                        b.Add(-amplitude*Mathf.Sin(phase));
                    }
                    void Cell(int i, int stride, bool flip)
                    {
                        int j = i+1, k = i+stride, m = k+1;
                        if (flip) (j,k)=(k,j);
                        tris.Add(i); tris.Add(j); tris.Add(k);
                        tris.Add(k); tris.Add(j); tris.Add(m);
                    }
                    for (int side=1; side>=-1; side-=2)
                    for (int row=0; row<=chord; row++)
                    for (int col=0; col<=span; col++)
                    {
                        float u = 2f*col/span-1, s = Mathf.Abs(u), f = row/(float)chord;
                        float leading = 1.46f-2.34f*Mathf.Pow(s,1.48f);
                        float length = (1-s)*(.88f+2.55f*Mathf.Exp(-2.8f*s));
                        float thickness = (.058f+.34f*Mathf.Exp(-s*s*24))*(1-s)*Mathf.Sin(f*Mathf.PI);
                        var p = new Vector3(u*3.72f,side*thickness+.16f*s*s,leading-f*length);
                        if (row<chord && col<span) Cell(points.Count,span+1,side<0);
                        Vertex(p,new Vector2((u+1)*.5f,f),s*2.5f+f*1.36f*(1-s),
                            new Vector3(0,s*s*1.21f+.16f*s,.12f*s));
                    }
                    // Tapered whip tail and a pair of curled cephalic fins.
                    for (int fin=-1; fin<=1; fin++)
                    {
                        const int steps=22, sides=8;
                        for (int row=0; row<=steps; row++)
                        for (int col=0; col<=sides; col++)
                        {
                            float f=row/(float)steps, angle=col*2*Mathf.PI/sides;
                            float r=(1-f)*(fin==0 ? .096f : .164f)+.009f;
                            var p=fin==0 ? new Vector3(0,.07f*f,-1.38f-3.42f*f)
                                : new Vector3(fin*(.44f-.16f*f),.15f*f*f,1.18f+.98f*f);
                            p += r*new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                            if (row<steps && col<sides) Cell(points.Count,sides+1,fin==0);
                            var wave = fin==0 ? new Vector3(.4f*f,.23f*f,0) : Vector3.up*(.046f*f);
                            Vertex(p,new Vector2(.5f+.32f*f,col%4==0 ? .002f : .016f),f*5,wave);
                        }
                    }
                    rest=points.ToArray(); live=new Vector3[rest.Length];
                    sine=a.ToArray(); cosine=b.ToArray();
                    Mesh = new Mesh {name="Manta wings"};
                    Mesh.MarkDynamic();
                    Mesh.vertices=rest;
                    Mesh.SetUVs(0,uv);
                    Mesh.SetTriangles(tris,0);
                    Mesh.RecalculateNormals();
                    Mesh.bounds=new Bounds(new Vector3(0,0,-1.3f),new Vector3(8,4,7.4f));
                }

                public void Beat(float phase)
                {
                    float s=Mathf.Sin(phase), c=Mathf.Cos(phase);
                    for (int i=0; i<live.Length; i++) live[i]=rest[i]+sine[i]*s+cosine[i]*c;
                    Mesh.SetVertices(live,0,live.Length,MeshUpdateFlags.DontRecalculateBounds);
                }
            }

            static float BeatTime(int member, float t) => t*(1.92f+.18f*member)+member*2.8f;

            void Pose(int i, float t, out Vector3 p, out Quaternion rotation, out float size)
            {
                int family=i/Members, member=i%Members;
                float dir = family%2==0 ? 1 : -1;
                float angle = dir*(t*(.26f+family*.034f)-member*.42f)+2.35f*family;
                float s=Mathf.Sin(angle), c=Mathf.Cos(angle);
                float depth, r;
                switch (family)
                {
                    case 0:
                        depth = 11+5*s+1.3f*c;
                        r = 12.9f;
                        size = 1;
                        break;
                    case 1:
                        depth = 32+2.6f*s;
                        r = 12.8f;
                        size = 1.12f;
                        break;
                    case 2:
                        // Circle just inside the island ring. When gravity
                        // turns over, tighten into a shoal near the walker.
                        depth = 41.2f+.73f*c;
                        r = 7.2f+gathering*.85f;
                        size = .51f;
                        angle -= member*.25f*(1-gathering);
                        s=Mathf.Sin(angle); c=Mathf.Cos(angle);
                        break;
                    default:
                        depth = 51+1.8f*s;
                        r = 12;
                        size = 1.49f;
                        break;
                }
                if (member!=0)
                {
                    size *= member==1 ? .6f : .43f;
                    r += member==1 ? .81f : -.63f;
                    depth += member==1 ? .78f : -.76f;
                }
                p = new Vector3(s*r,-depth+.25f*Mathf.Sin(t*1.4f+i),c*r);
                float bank = 23*Mathf.Sin(angle*2+i*.6f)+dir*29;
                if (family==2) bank+=180*gathering;
                rotation = Quaternion.LookRotation(new Vector3(dir*c,.18f*Mathf.Sin(angle+i),-dir*s))
                         *Quaternion.Euler(0,0,bank);
                if (wheel>0)
                {
                    float a = i*2*Mathf.PI/Count + t*.33f;
                    var ring = new Vector3(Mathf.Sin(a)*7.5f,-41.2f+.55f*Mathf.Sin(3*a+t*.5f),Mathf.Cos(a)*7.5f);
                    p = Vector3.Lerp(p,ring,wheel);
                    rotation = Quaternion.Slerp(rotation,Quaternion.LookRotation(new Vector3(Mathf.Cos(a),.1f*Mathf.Cos(3*a+t*.5f),-Mathf.Sin(a)))
                        *Quaternion.Euler(0,0,24),wheel);
                    size = Mathf.Lerp(size,.6f,wheel);
                }
            }

            public void Swim(float t, Vector3 eye, float round = 0)
            {
                wheel = round;
                float inverted = Mathf.InverseLerp(-44,-38,eye.y)*Mathf.InverseLerp(-33,-37,eye.y);
                gathering = Mathf.MoveTowards(gathering,inverted,Time.deltaTime*.74f);
                for (int i=0; i<Members; i++) wings[i].Beat(BeatTime(i,t));
                for (int i=0; i<Count; i++)
                {
                    Pose(i,t,out var p,out var q,out var size);
                    bodies[i].localPosition = lip+p;
                    bodies[i].localRotation = q;
                    bodies[i].localScale = size*Vector3.one;
                }
            }

            public void Tips(int i, float t, out Vector3 left, out Vector3 right, out float scale)
            {
                Pose(i,t,out var p,out var q,out scale);
                float wave = Mathf.Sin(BeatTime(i%Members,t)-2.5f);
                var centre=p+q*(scale*new Vector3(0,.16f+1.37f*wave,-.88f+.12f*wave));
                var span=q*Vector3.right*(3.72f*scale);
                left=centre-span;
                right=centre+span;
            }
        }
    }
}
