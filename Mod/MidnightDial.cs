using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Midnight
        {
            static readonly Color Gold = new(1,.6f,.13f), Flame = new(1,.09f,.035f),
                Ice = new(.12f,.82f,1), Cream = new(1,.89f,.62f);
            static readonly int Lamps = Shader.PropertyToID("_StillLamps"), Radiance = Shader.PropertyToID("_StillGlow");
            readonly Vector4[] sources = new Vector4[12], colours = new Vector4[12];
            Transform hand;
            Light lantern;
            SparkField points;
            static Vector3 Radial(float turn)
            {
                float a = turn * (Mathf.PI * 2);
                return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            }

            // A cut brass hand with a red enamel inlay. Only the moving hand
            // uses this pivot; the high clock on the tower keeps civil time.
            void MakeHand()
            {
                var v = new List<Vector3>();
                var c = new List<Color32>();
                var t = new List<int>();
                Color32 red = new(248,35,51,239), gold = new(255,167,51,211), claret = new(118,17,31,160);
                Color32 pearl = new(255,232,166,245), bronze = new(141,67,27,120);
                void Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color32 colour)
                {
                    int n = v.Count;
                    v.Add(a); v.Add(b); v.Add(d); v.Add(e);
                    for (int i = 0; i < 4; i++) c.Add(colour);
                    t.Add(n); t.Add(n+1); t.Add(n+2); t.Add(n); t.Add(n+2); t.Add(n+3);
                }
                float[] zs = { -1.87f,-1.5f,-1.22f,-.9f,0,1.9f,2.12f,2.42f,6,7.06f,7.3f,8.42f,8.25f,9.68f };
                float[] widths = { .04f,.31f,.31f,.11f,.17f,.17f,.32f,.14f,.11f,.14f,.23f,.15f,.39f,0 };
                for (int i = 1; i < zs.Length; i++)
                {
                    Vector3 V(int j, float side, float y) => new(side * widths[j], y, zs[j]);
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Face(V(i-1,sign,.102f),V(i,sign,.102f),V(i,sign,.165f),V(i-1,sign,.165f),bronze);
                        Face(V(i-1,sign,.165f),V(i,sign,.165f),V(i,.71f*sign,.19f),V(i-1,.71f*sign,.19f),gold);
                        Face(V(i-1,.71f*sign,.19f),V(i,.71f*sign,.19f),V(i,0,.205f),V(i-1,0,.205f),sign > 0 ? red : claret);
                    }
                }
                void Band(float y1, float r1, float y2, float r2, Color32 ink)
                {
                    for (int i = 0; i < 48; i++)
                    {
                        var a = Radial(i/48f); var b = Radial((i+1)/48f);
                        Face(a*r1+Vector3.up*y1,b*r1+Vector3.up*y1,b*r2+Vector3.up*y2,a*r2+Vector3.up*y2,ink);
                    }
                }
                Band(0,.67f,.16f,.67f,bronze); Band(.16f,.67f,.23f,.57f,gold);
                Band(.23f,.57f,.245f,.49f,pearl); Band(.245f,.49f,.3f,.21f,claret);
                Band(.3f,.21f,.36f,0,gold);
                for (int i = 0; i < 12; i++)
                {
                    var a = Radial(i/12f);
                    var side = Vector3.Cross(a,Vector3.up)*.053f;
                    var b = a*.28f + Vector3.up*.32f;
                    Face(a*.1f+Vector3.up*.36f,b+side,a*.47f+Vector3.up*.265f,b-side,pearl);
                }
                var mesh = new Mesh { name = "Red second hand" };
                made.Add(mesh); parts[mesh.name] = mesh;
                var uv = new Vector2[c.Count];
                for (int j = 0; j < c.Count; j++) uv[j].x = (c[j].g < 40 ? 7 : 1) / 255f;
                mesh.SetVertices(v); mesh.SetColors(c); mesh.uv=uv; mesh.SetTriangles(t,0); mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                hand = Put(mesh.name,root,Vector3.zero);
                LightDial();
                points = new SparkField(this);
            }

            void Lamp(int i, Vector3 local, float r, Color tint)
            {
                var p = root.TransformPoint(local);
                sources[i] = new Vector4(p.x,p.y,p.z,r);
                colours[i] = tint;
            }

            void Animate(Vector3 q, int[] row, float t)
            {
                int ms = Age(row[0]), count = Mathf.Clamp(row[1],0,12);
                float end = row[4] != 0 ? Age(row[4]) * .001f : -1;
                float since = row[2] != 0 ? Age(row[2]) * .001f : 99;
                float turn = Phase(ms);
                if (end >= 0)
                {
                    float u = Mathf.Clamp01(end / 1.45f);
                    float start = Phase(Math.Max(0,unchecked(row[4]-row[0])));
                    turn = Mathf.Lerp(start, 1, u*(2-u));
                }
                float twelve = end < 0 ? 1 - (count - Mathf.Clamp01(1 - since*3)) / 12f :
                    (1 - Mathf.SmoothStep(0,1,end*2)) / 12f;
                minute.localRotation = Quaternion.Euler(0,0,6*twelve);
                hour.localRotation = Quaternion.Euler(0,0,.5f*twelve);
                hand.localRotation = Quaternion.Euler(0,360*turn,0);
                var d = Radial(turn);
                float radius = Mathf.Sqrt(q.x*q.x+q.z*q.z);
                bool player = radius >= 2.4f && radius <= 9.6f && end < 0;
                float left = Until(q,ms);
                float hit = Mathf.Max(0,1-since*1.6f);
                float warm = 1 - Mathf.Clamp01((left-.26f)/.58f);
                points.Reset();
                points.Weather(t);
                for (int i = 0; i < 12; i++)
                {
                    var dir = Radial((i+1)/12f);
                    bool lit = i < count;
                    float r = 1.38f;
                    var mark = dir*r + Vector3.up*.045f;
                    float wave = i == count-1 ? hit : 0;
                    Color colour = lit ? Gold : Ice * .16f;
                    points.Dot(mark,.32f+wave*.38f,colour);
                    points.Dot(dir*9.94f+Vector3.up*.14f,lit ? .46f : .19f,colour);
                    if (lit)
                    {
                        // The same mark lights up high above the player on the tower.
                        var jewel = new Vector3(dir.x*2.09f,6.8f+dir.z*2.09f,25.37f);
                        points.Dot(jewel,.88f+wave*.85f,Gold);
                        points.Dot(jewel,.36f+wave*.38f,Cream);
                        var p = dir*9.85f;
                        for (int k = -6; k <= 6; k++)
                            points.Dot(p + Vector3.up*(.37f+.023f*k) + Vector3.Cross(dir,Vector3.up)*.013f*k*k*.06f,.09f,Gold*.51f);
                        points.Dot(p + Vector3.up*(.58f+.078f*Mathf.Sin(t*2+i)),.31f+wave*.43f,Cream);
                    }
                }
                for (int i = 0; i <= 46; i++)
                {
                    float r = .62f+i*.193f;
                    points.Dot(d*r+Vector3.up*.22f,.26f,Flame*.52f);
                    if (i%4 == 0) points.Dot(d*r+Vector3.up*.225f,.135f,Cream);
                }
                for (int k = 0; k < 35; k++)
                {
                    float u = k/35f;
                    points.Dot(Radial(turn-u*.082f)*9.49f + Vector3.up*(.16f+.16f*u),.28f*(1-u),Gold*(1-u));
                }
                if (player)
                {
                    // Broken arc at your feet closes just ahead of the hand. A note
                    // and the text prompt give the same cue when looking at the tower.
                    var centre = new Vector3(q.x,.07f,q.z);
                    for (int k = 0; k < 42; k++)
                    {
                        float a = k/42f;
                        if (a < 1-left*.77f || k%7 == 0)
                            points.Dot(centre+Radial(a)*(.67f-.18f*warm),.105f,Color.Lerp(Ice,Cream,warm)*(.4f+.45f*warm));
                    }
                    Lamp(11,centre+Vector3.up*.3f,2,Ice*(.15f+warm*.5f));
                }
                else sources[11] = Vector4.zero;
                if (since < .74f)
                {
                    float wave = since/.74f;
                    for (int i = 0; i < 98; i++)
                    {
                        var dir = Radial(i/98f);
                        points.Dot(dir*(1.05f+wave*9.4f)+Vector3.up*(.10f+.28f*Mathf.Sin(wave*Mathf.PI)),
                            .18f+wave*.13f, (i%3==0 ? Ice : Gold)*(1-wave));
                    }
                }
                for (int i = 0; i < 5; i++)
                    Lamp(i,d*(1.6f+i*1.98f)+Vector3.up*.4f,2.23f,Flame*(.66f+hit));
                Lamp(5,Vector3.up,4.2f,Gold*(.22f+hit));
                Lamp(6,new Vector3(-10,3,8),8,new Color(.48f,.13f,.025f));
                Lamp(7,new Vector3(4.4f,1,-9.55f),4,Gold*.44f);
                Lamp(8,Exit+Vector3.up,3.4f,Ice*.32f);
                Lamp(9,new Vector3(0,6.8f,24),12,Gold*(.27f+.43f*hit));
                if (end < 0 && since < 1.1f)
                    points.Chime(count, since, Time.unscaledTime - duet < 1.2f);
                float bloom = end >= 0 ? points.Fireworks(end) : 0;
                Lamp(10,points.Burst,56,points.Hue*bloom*1.46f);
                lantern.intensity = 1.62f+.37f*hit+.72f*bloom;
                Lighting(q,turn,hit,bloom);
                bark.SetVectorArray(Lamps,sources);
                bark.SetVectorArray(Radiance,colours);
                points.Flush();
                Play(row,player && left <= .55f,end,since);
            }
        }
    }
}
