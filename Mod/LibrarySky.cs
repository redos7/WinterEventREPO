using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        SkyField wellSky;

        // One dynamic mesh, relative to the lip of the well. This only
        // participates in the same camera passes as the abyss itself.
        sealed class SkyField
        {
            const int Segments = 192, GateLights = 84, Bezel = 112;
            internal Material Background => sky;
            readonly Material sky, light;
            readonly Mesh mesh;
            readonly Vector3[] vertices;
            readonly Color32[] colors;
            readonly Vector3[] seeds;
            readonly int curtains;
            const int Stars = 1500, Galaxy = 1800, Sand = 460, Trails = 3, Tail = 40;
            const int Filings = 840, Drops = 84, Wake = 4, Stream = 15, Orbit = 72, Landings = 14;
            static readonly int Seconds = Shader.PropertyToID("_Seconds");
            int cursor;
            Vector3 eye;
            static readonly Color Ice = new Color(.23f,.86f,1);
            static readonly Color Honey = new Color(1,.57f,.17f);
            static readonly Color Violet = new Color(.61f,.32f,1);

            public SkyField(Places places, Transform shell)
            {
                var background = FestiveShaders.Find("StarlightCabaret/LibrarySky", null);
                sky = background ? new Material(background) : new Material(shell.GetComponent<MeshRenderer>().sharedMaterial);
                if (!background)
                {
                    var ink = new Texture2D(1,1,TextureFormat.RGB24,false);
                    ink.SetPixel(0,0,new Color(.016f,.033f,.096f));
                    ink.Apply(false,true);
                    places.owned.Add(ink);
                    sky.mainTexture = ink;
                    if (sky.HasProperty("_EmissionMap")) sky.SetTexture("_EmissionMap", ink);
                }
                places.owned.Add(sky);
                shell.GetComponent<MeshRenderer>().sharedMaterial = sky;

                var spark = FestiveShaders.Find("StarlightCabaret/Starlight", null);
                light = spark ? new Material(spark) : places.GlowPaint();
                if (spark) places.owned.Add(light);
                curtains = spark ? 5 : 0;
                int quads = Stars + Trails*Tail + Galaxy + Sand + 5*Drops*Wake + Filings + curtains*Segments
                            + 3*GateLights + Bezel + StarRays.Count*Stream*2 + Orbit + Landings + 2;
                vertices = new Vector3[quads*4];
                colors = new Color32[vertices.Length];
                seeds = new Vector3[Stars+Galaxy];
                var random = new System.Random(518);
                float Sample() => (float)random.NextDouble();
                var uv = new List<Vector3>(vertices.Length);
                var tris = new int[quads*6];
                for (int i=0; i<quads; i++)
                {
                    if (i < seeds.Length) seeds[i] = new Vector3(Sample(),Sample(),Sample());
                    int v = i*4, k = i*6;
                    tris[k]=v; tris[k+1]=v+1; tris[k+2]=v+2;
                    tris[k+3]=v; tris[k+4]=v+2; tris[k+5]=v+3;
                    if (i < curtains*Segments)
                    {
                        float a = (i%Segments)*.032f;
                        uv.Add(new Vector3(a,0,1)); uv.Add(new Vector3(a,1,1));
                        uv.Add(new Vector3(a+.032f,1,1)); uv.Add(new Vector3(a+.032f,0,1));
                    }
                    else
                    {
                        uv.Add(Vector3.zero); uv.Add(Vector3.up);
                        uv.Add(new Vector3(1,1,0)); uv.Add(Vector3.right);
                    }
                }
                mesh = new Mesh {name = "Undertow starlight"};
                places.owned.Add(mesh);
                mesh.MarkDynamic();
                mesh.vertices=vertices;
                mesh.SetUVs(0,uv);
                mesh.triangles=tris;
                mesh.bounds = new Bounds(Vector3.down*35,new Vector3(62,74,220));
                var go = new GameObject(mesh.name);
                go.transform.SetParent(shell.parent,false);
                go.transform.localPosition = shell.localPosition;
                // Leave the moving dust in well space and enclose both runs.
                shell.localScale = new Vector3(1,1,4);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var draw = go.AddComponent<MeshRenderer>();
                draw.sharedMaterial=light;
                draw.shadowCastingMode=ShadowCastingMode.Off;
                draw.receiveShadows=false;
                draw.forceRenderingOff=true;
                places.below.Add(draw);
            }

            static Vector3 Polar(float a, float r, float y) =>
                new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);

            void Star(Vector3 p, float size, Color tint, float intensity)
            {
                Vector3 delta = p-eye;
                var normal = delta.normalized;
                var right = Vector3.Cross(Mathf.Abs(normal.y)>.98f ? Vector3.forward : Vector3.up,normal).normalized*size;
                var up = Vector3.Cross(normal,right);
                tint.a = intensity * Mathf.Clamp01((delta.sqrMagnitude-.04f)*3);
                vertices[cursor] = p-right-up;
                vertices[cursor+1] = p-right+up;
                vertices[cursor+2] = p+right+up;
                vertices[cursor+3] = p+right-up;
                colors[cursor]=colors[cursor+1]=colors[cursor+2]=colors[cursor+3]=tint;
                cursor+=4;
            }

            void Aurora(float t, int layer)
            {
                Vector3 last = default, crest = default;
                Color previous = default;
                for (int j=0; j<=Segments; j++)
                {
                    float f = j/(float)Segments;
                    float a = f*4.9f+layer*3.74f+t*(layer%2==0 ? .046f : -.032f);
                    float wave = Mathf.Sin(a*4-t*.31f)+.35f*Mathf.Sin(11*a+t*.57f);
                    float r = 24 + wave*1.9f;
                    float y = -15 - layer*11 + wave*2.4f;
                    var p = Polar(a,r,y);
                    var q = Polar(a+.06f,r*.77f,y+12);
                    Color c = Color.Lerp(new Color(.045f,1,.68f), Violet, .43f+.42f*Mathf.Sin(3*a+t*.41f));
                    c.a = Mathf.Min(1,Mathf.Min(f,1-f)*8)*.68f;
                    if (j>0)
                    {
                        vertices[cursor]=last; vertices[cursor+1]=crest;
                        vertices[cursor+2]=q; vertices[cursor+3]=p;
                        colors[cursor]=colors[cursor+1]=previous;
                        colors[cursor+2]=colors[cursor+3]=c;
                        cursor+=4;
                    }
                    last=p; crest=q; previous=c;
                }
            }

            void Meteors(float t)
            {
                for (int i=0; i<Trails; i++)
                {
                    float age = t*.24f+i*1.34f;
                    float bearing = Mathf.Floor(age)*2.4f+i;
                    for (int j=0; j<Tail; j++)
                    {
                        float tail = j/(float)Tail;
                        float f = Mathf.Repeat(age,1)-tail*.16f;
                        var p = Polar(bearing+f*1.98f, 20, -8-17*i-f*f*11);
                        Star(p, .48f*(1-.78f*tail),
                            Color.Lerp(Color.white,i==1 ? Honey : Ice,tail*3),
                            (1-tail)*Mathf.Clamp01(Mathf.Min(f,1-f)*7));
                    }
                }
            }

            void Whirlpool(float t)
            {
                // The underside of the village looks onto a spiral galaxy.
                for (int i=0; i<Galaxy; i++)
                {
                    var s = seeds[Stars+i];
                    float f = s.x*s.x;
                    float r = 2.8f+16*f;
                    float a = i*2.094395f+f*5+s.y*(.6f+f)+t*.24f/(1+f);
                    float h = -64+2*s.z;
                    Star(Polar(a,r,h), .48f*(.45f+s.z),
                        Color.Lerp(Honey,Ice,Mathf.SmoothStep(0,1,f*2+s.y*.4f)),.84f-.65f*f);
                }
            }

            void Hourglasses(float clock)
            {
                for (int i=0; i<Sand; i++)
                {
                    var s = seeds[i];
                    float f = Mathf.Repeat(s.x+clock*(.17f+.08f*s.y),1);
                    float waist = 1-2*f;
                    float radius = (.033f+.59f*waist*waist)*(.73f+s.z*.27f);
                    var centre = new Vector3(4.5f+(i%2==0 ? -1.65f : 1.65f),-25.3f,14.19f);
                    var p = centre + Polar(6.283f*s.y+6*f+clock,radius,waist*1.62f);
                    Star(p,.046f+s.z*.062f,Color.Lerp(Honey,Ice,f),.94f);
                }
            }

            // Each drop accelerates along the local down axis. At the crest
            // of the village loop that points straight up into the ceiling.
            void Starfall(float t, Vector3 axis, float radius, float sweep)
            {
                for (int i=0; i<Drops; i++)
                {
                    var s = seeds[i+Sand];
                    float a = sweep*s.x;
                    var down = new Vector3(0,-Mathf.Cos(a),-Mathf.Sin(a));
                    var from = axis + Vector3.right*((.54f+.48f*s.z)*(i%2==0 ? 1 : -1));
                    float age = Mathf.Repeat(s.y + t*(.51f+.28f*s.z),1);
                    var tint = Color.Lerp(Ice,Honey,s.x);
                    for (int j=0; j<Wake; j++)
                    {
                        float f = Mathf.Max(0,age-j*.017f);
                        float h = 1.68f*(1-f*f);
                        float fade = Mathf.Clamp01(Mathf.Min(f,1-f)*7);
                        Star(from+down*(radius-h), .049f-j*.007f, tint, fade*(.78f-.2f*j));
                    }
                }
            }

            // Clock dust lifts off both slow lanes. The sparks peel away
            // from the rails, circle the bridge and drain into the gears.
            void FilingsInOrbit(float t)
            {
                for (int i=0;i<Filings;i++)
                {
                    var s=seeds[i];
                    bool top=i%2==0;
                    float direction=top ? -1 : 1;
                    float side=i%4<2 ? -1 : 1;
                    float age=Mathf.Repeat(s.x+t*(.16f+.22f*s.y),1);
                    float a=age*5.6f;
                    float r=1.32f+.65f*s.y;
                    float z=(top ? 89 : 56)+direction*(14*s.z+age-.5f);
                    var p=new Vector3(4.5f+side*(1.13f+.86f*Mathf.Sin(a)),
                        (top ? -17 : -27)+direction*(.15f+r*(1-Mathf.Cos(a))),z);
                    float glow=Mathf.Sin(age*Mathf.PI);
                    Star(p,.036f+.044f*s.y,i%7==0 ? Honey : Ice,glow*.82f);
                }
            }

            void Escapement(ClockPassage passage, float t, float clock)
            {
                for (int gate=0; gate<3; gate++)
                {
                    var origin = ClockGate(gate);
                    float pulse = passage.Flash(gate,t);
                    float r = 1.97f - .42f*Mathf.Sin(pulse*Mathf.PI);
                    for (int i=0; i<GateLights; i++)
                    {
                        float a = 6.283185f*i/GateLights + clock*(gate%2==0 ? .21f : -.21f);
                        var p = origin+new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,(1-pulse)*pulse*2);
                        bool lit = passage.Active(gate);
                        Star(p,(i%7==0 ? .15f : .056f)+pulse*.12f,lit ? Honey : Ice,
                            lit ? .84f : .28f+.19f*Mathf.Cos(t*3+i*.45f));
                    }
                }
                float open = Mathf.SmoothStep(0,1,passage.Open);
                float radius = (LibraryGravity.TunnelEnabled ? 2.04f : 1.43f)*open;
                for (int j=0; j<Bezel; j++)
                {
                    float a = j*(6.283185f/Bezel)+.48f*clock;
                    var p = ClockPassage.Iris + new Vector3(radius*Mathf.Cos(a),radius*Mathf.Sin(a),-.051f);
                    Star(p, j%8==0 ? .24f : .115f, j%8==0 ? Honey : Ice, open);
                }
            }

            void FinTrails(StarRays rays, float t)
            {
                for (int i=0; i<StarRays.Count; i++)
                for (int j=0; j<Stream; j++)
                {
                    float f = j/(float)Stream;
                    rays.Tips(i,t-f*.85f,out var left,out var right,out float scale);
                    float size = scale*(1-f)*(j==0 ? .36f : .21f);
                    var tint = Color.Lerp(Honey,Ice,f*3);
                    Star(left,size,tint,1-f);
                    Star(right,size,tint,1-f);
                }
            }

            void Atlas(PocketOrrery globe, float t)
            {
                float open=globe.Reveal;
                float pulse=.5f+.5f*Mathf.Sin(t*4);
                Star(globe.Centre,.73f+.15f*pulse,Honey,1-open);
                Star(globe.Reader,.41f+.11f*pulse,Honey,open);
                for (int i=0; i<Landings; i++)
                {
                    float glow = 1-Mathf.Repeat(t*.44f-i/(float)Landings,1);
                    Star(globe.Landing(i),.089f+.065f*glow,Ice,open*glow);
                }
                for (int j=0; j<Orbit; j++)
                {
                    float a=j*6.283185f/Orbit+.69f*t;
                    float r=.34f+1.98f*open;
                    var p=globe.Centre+r*new Vector3(Mathf.Cos(a),Mathf.Sin(a),.16f*Mathf.Sin(2*a+t));
                    Star(p,j%6==0 ? .15f : .058f,j%6==0 ? Honey : Ice,.62f);
                }
            }

            public void Draw(Vector3 localEye, float t, float clock, ClockPassage passage, StarRays rays, PocketOrrery globe)
            {
                eye=localEye;
                if (sky.HasProperty(Seconds)) sky.SetFloat(Seconds,t);
                if (light.HasProperty(Seconds)) light.SetFloat(Seconds,t);
                cursor=0;
                for (int i=0; i<curtains; i++) Aurora(t,i);
                for (int i=0; i<Stars; i++)
                {
                    var s=seeds[i];
                    float angle=s.x*6.283f+t*(.013f+.027f*s.z);
                    float y=-64+60*s.y+.42f*Mathf.Sin(t*.6f+i);
                    float r=17+10*s.z;
                    float size=.28f*(.5f+s.z);
                    Star(Polar(angle,r,y),size,i%5==0 ? Honey : Ice,.66f+.31f*Mathf.Sin(i+t*(.9f+s.y)));
                }
                Meteors(t);
                Whirlpool(t);
                Hourglasses(clock);
                Escapement(passage,t,clock);
                FinTrails(rays,t);
                Atlas(globe,t);
                Starfall(t, new Vector3(14.1f,-9.66f,-6.9f), 2.34f, Mathf.PI*.5f);
                Starfall(t, new Vector3(0,-41.187f,-14.8f), 3.813f, Mathf.PI);
                if (LibraryGravity.TunnelEnabled)
                {
                    FilingsInOrbit(t);
                    Starfall(t, new Vector3(4.5f,-22,93),5,-Mathf.PI);
                    Starfall(t, new Vector3(.7f,-22,40),5,Mathf.PI);
                    Starfall(t, new Vector3(8.3f,-22,40),5,Mathf.PI);
                }
                else
                {
                    System.Array.Clear(colors,cursor,colors.Length-cursor);
                    cursor=colors.Length;
                }
                mesh.SetVertices(vertices,0,cursor,MeshUpdateFlags.DontRecalculateBounds);
                mesh.SetColors(colors,0,cursor,MeshUpdateFlags.DontRecalculateBounds);
            }
        }
    }
}
