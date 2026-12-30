using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Midnight
        {
            // Bursts are functions of the timestamp of the twelfth chime. There
            // is no additional network event or particle history for a late guest.
            static readonly float[] Salvo = { 1.25f,2.1f,3.23f,4.5f,5.2f,6.7f,8.3f,9.25f,10.9f,11.52f,
                12.15f,13.85f,15.3f,16.16f,17.6f,18.4f,19.26f,20.05f,20.35f,21.08f };
            sealed class SparkField
            {
                const int Capacity = 4608;
                readonly Vector3[] centres = new Vector3[Capacity*4];
                readonly Vector2[] radii = new Vector2[Capacity*4];
                readonly Color32[] colours = new Color32[Capacity*4];
                readonly Vector3[] snow = new Vector3[360], stars = new Vector3[390], rays = new Vector3[88];
                readonly Mesh mesh;
                readonly int[] tris = new int[Capacity*6];
                static readonly Color[] hues = { new(1,.12f,.24f), Ice, Gold, new(.27f,1,.52f), new(.7f,.27f,1), Cream };
                int n;
                public Vector3 Burst { get; private set; }
                public Color Hue { get; private set; }
                public SparkField(Midnight room)
                {
                    mesh = new Mesh { name = "Snow and fireworks" }; mesh.MarkDynamic();
                    room.made.Add(mesh); room.parts[mesh.name] = mesh;
                    room.Put(mesh.name,room.root,Vector3.zero,room.fire);
                    var uv = new Vector2[centres.Length];
                    for (int i = 0; i < Capacity; i++)
                    {
                        int j = i*4, k = i*6;
                        uv[j] = new Vector2(-1,-1); uv[j+1] = new Vector2(1,-1);
                        uv[j+2] = new Vector2(1,1); uv[j+3] = new Vector2(-1,1);
                        tris[k] = j; tris[k+1] = j+1; tris[k+2] = j+2;
                        tris[k+3] = j; tris[k+4] = j+2; tris[k+5] = j+3;
                    }
                    mesh.vertices = centres; mesh.uv = uv;
                    mesh.bounds = new Bounds(new Vector3(0,25,0), new Vector3(172,130,172));
                    var rng = new System.Random(1231);
                    float U() => (float)rng.NextDouble();
                    for (int i=0; i<snow.Length; i++)
                        snow[i] = Radial(U())*(17f*Mathf.Sqrt(U())) + Vector3.up*(18*U());
                    for (int i=0; i<stars.Length; i++)
                    {
                        float y = .08f+.9f*U();
                        stars[i] = (Radial(U())*Mathf.Sqrt(1-y*y)+Vector3.up*y)*72;
                    }
                    for (int i=0; i<rays.Length; i++)
                    {
                        float y = 2*(i+.5f)/rays.Length-1;
                        rays[i] = (Radial(.618034f*i)*Mathf.Sqrt(1-y*y)+Vector3.up*y)*(.68f+.42f*U());
                    }
                }
                public void Reset() => n = 0;
                public void Dot(Vector3 p, float r, Color light)
                {
                    if (n >= Capacity || r < .001f) return;
                    Color32 col = light;
                    int i = n++ * 4;
                    centres[i] = centres[i+1] = centres[i+2] = centres[i+3] = p;
                    radii[i] = radii[i+1] = radii[i+2] = radii[i+3] = new Vector2(r,0);
                    colours[i] = colours[i+1] = colours[i+2] = colours[i+3] = col;
                }
                public void Flush()
                {
                    mesh.SetVertices(centres,0,centres.Length,MeshUpdateFlags.DontRecalculateBounds);
                    mesh.SetColors(colours);
                    mesh.SetUVs(1,radii);
                    mesh.SetTriangles(tris,0,n*6,0,false);
                }
                public void Weather(float t)
                {
                    for (int i=0; i<stars.Length; i++)
                        Dot(stars[i],i%21==0 ? .94f : .31f+.042f*(i%5), i%4==0 ? Cream : Ice*.63f);
                    for (int i=0; i<snow.Length; i++)
                    {
                        var p = snow[i];
                        p.y = Mathf.Repeat(p.y-t*(.58f+.09f*(i%8)),18)-.3f;
                        p.x += 1.4f*Mathf.Sin(t*.71f+i)+.22f*Mathf.Cos(p.y*2.2f);
                        p.z += .52f*Mathf.Cos(t*.58f+i);
                        Dot(p,.042f+.016f*(i%4),new Color(.53f,.72f,1,0)*(.55f+.24f*Mathf.Sin(t*1.7f+i)));
                    }
                }

                // A jet either side of the tower answers each chime. In a duet
                // the jets cross, revealing the two colours of the same beat.
                public void Chime(int count, float age, bool duet)
                {
                    for (int side=-1; side<=1; side+=2)
                    for (int i=0; i<70; i++)
                    {
                        float u = age - .0045f*i;
                        if (u < 0 || u >= .82f) continue;
                        float x = side*(8 + (duet ? -15 : 4)*u) + u*Mathf.Sin(i*2.9f);
                        float y = 1.4f + (19+(i%7))*u-20*u*u;
                        float z = 16+1.4f*u*Mathf.Cos(i);
                        Color ink = duet && side<0 ? Ice : (i+count)%3 == 0 ? Cream : Gold;
                        Dot(new Vector3(x,y,z),.31f*(1-u),ink*(1.14f-u));
                    }
                }

                // Air drag slows the coloured stars after the break. The late
                // golden willows droop much farther than the first peonies.
                public float Fireworks(float age)
                {
                    float flash = 0;
                    for (int i=0; i<Salvo.Length; i++)
                    {
                        float u = age-Salvo[i];
                        if (u < -1.1f || u >= 2.32f) continue;
                        float x = (i%2==0 ? -1 : 1) * (i==19 ? 0 : 13+4*(i%4));
                        var p = new Vector3(x,15+3*((i*7)%4),29+(i%3)*3);
                        if (i == 19) p.y = 28;
                        if (i%5 == 0 && i>0) p.z = -28;
                        var tint = hues[i%hues.Length];
                        if (u < 0)
                        {
                            for (int trail = 0; trail < 18; trail++)
                            {
                                float h = u-.018f*trail;
                                var comet = p + new Vector3(h*x*.18f, h*(p.y-2)-h*h*6, 0);
                                Dot(comet,.42f-.017f*trail,trail<2 ? Cream : Gold*(1-trail/18f));
                            }
                            continue;
                        }
                        float fire = Mathf.Max(0,1-u*4.7f);
                        if (fire > flash)
                        {
                            Burst = p;
                            Hue = Color.Lerp(i%3==2 || i==6 || i==13 || i==19 ? Gold : tint, Cream, .18f);
                        }
                        flash += fire;
                        if (fire>0) Dot(p,8*fire,Cream*fire);
                        bool willow = i%3==2;
                        bool star = i==6 || i==13 || i==19;
                        float size = i==19 ? 12f : 8.4f + (i%4);
                        for (int j=0; j<rays.Length; j++)
                        {
                            var ray = rays[j];
                            if (star)
                            {
                                float a = j/(float)rays.Length;
                                float w = a*10;
                                int k = (int)w;
                                Vector3 Point(int b)
                                {
                                    var d = Radial(b*.1f);
                                    return new Vector3(d.x,d.z,0)*(b%2==0 ? 1 : .42f);
                                }
                                ray = Vector3.Lerp(Point(k),Point(k+1),w-k);
                            }
                            float fade = Mathf.Clamp01((1.45f+.14f*(j%7)-u)*1.4f);
                            if (fade==0) continue;
                            Color ink = star || willow ? Gold : tint;
                            if (j%5==0) ink = Cream;
                            for (int k=0; k<6; k++)
                            {
                                float dt = u - k*.035f;
                                if (dt < 0) break;
                                float travel = 1 - Mathf.Exp(-dt*1.96f);
                                float drop = dt*dt*(willow ? 3.4f : 1.56f);
                                var q = p + ray*(size*travel) - Vector3.up*drop;
                                float glow = k==0 ? 1 : .92f-.106f*k;
                                Dot(q,(k==0 ? .66f : .41f)*(.3f+.7f*fade),ink*(fade*glow));
                            }
                        }
                    }
                    return Mathf.Min(1,flash);
                }
            }
        }
    }
}
