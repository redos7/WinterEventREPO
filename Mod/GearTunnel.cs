using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // A continuous belt around a pair of axles. All surfaces, including
        // the inside of each return, are drawn from the actual host contacts.
        sealed class GearTunnel
        {
            readonly MeshRenderer path;
            readonly List<(MeshRenderer hand, Quaternion axis)> hands = new();
            readonly List<(MeshRenderer draw, Vector3 centre, Quaternion axis, float size)> gears = new();
            readonly Vector3 lip;
            /// The piece of the rail that can be let down (HourWorkshop.cs), and how fast the whole wheel goes for this guest.
            internal readonly MeshRenderer Gate;
            internal float Pace = 1;
            /// The two side wheels the passage goes between draw aside as it opens.
            internal float Aside;
            readonly HashSet<int> beside = new();
            float turned = -1, was, wind, along;
            // The rings that have a note: which of the gears each is, and how brightly it still glows of it.
            readonly int[,] rings = new int[2, HourTune.Rings];
            readonly float[] lit = new float[2 * HourTune.Rings], glow = new float[2 * HourTune.Rings];
            static readonly Color Struck = new(1f, .8f, .42f);
            Color plain;
            MaterialPropertyBlock shine;
            static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

            internal void Strike(bool above, int ring) => lit[(above ? HourTune.Rings : 0) + ring] = 1;

            internal GearTunnel(Places room, Vector3 lip)
            {
                this.lip = lip;
                var deck = new Inlay();
                foreach (var row in Plates("wheel")) deck.Plate(row);
                var part = new GameObject("The hour wheel");
                part.transform.SetParent(room.doorFrame,false);
                part.transform.localPosition = lip;
                var mesh = deck.Finish();
                room.owned.Add(mesh);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                path = part.AddComponent<MeshRenderer>();
                var panel = new Inlay();
                panel.Plate(Plates("workshop")[0]);
                var leaf = new GameObject("Hour gate");
                leaf.transform.SetParent(room.doorFrame,false);
                leaf.transform.localPosition = lip;
                var bars = panel.Finish();
                room.owned.Add(bars);
                leaf.AddComponent<MeshFilter>().sharedMesh = bars;
                Gate = leaf.AddComponent<MeshRenderer>();
                var ink = Inlay.Enamel();
                var paint = new Material(room.tideWheels[0].GetComponent<MeshRenderer>().sharedMaterial)
                    {name="Champlevé", mainTexture=ink};
                if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap",ink);
                room.owned.Add(ink);
                room.owned.Add(paint);
                path.sharedMaterial = paint;
                path.shadowCastingMode = ShadowCastingMode.Off;
                path.forceRenderingOff = true;
                room.below.Add(path);
                Gate.sharedMaterial = paint;
                Gate.shadowCastingMode = ShadowCastingMode.Off;
                Gate.forceRenderingOff = true;
                room.below.Add(Gate);

                void Ring(Vector3 centre, Quaternion axis, float size)
                {
                    var wheel = room.ArtPart(room.doorFrame,"Counterweight","gear");
                    wheel.localPosition = lip + centre;
                    var r = wheel.GetComponent<MeshRenderer>();
                    r.forceRenderingOff = true;
                    room.below.Add(r);
                    gears.Add((r,centre,axis,size));
                }
                void Hand(Vector3 at, Quaternion axis, float scale)
                {
                    var hand = room.ArtPart(room.doorFrame,"Reversing hand","tideHand");
                    hand.localPosition = lip+at;
                    hand.localScale = new Vector3(scale,scale,1);
                    var draw = hand.GetComponent<MeshRenderer>();
                    draw.forceRenderingOff = true;
                    room.below.Add(draw);
                    hands.Add((draw,axis));
                }
                // From the upper junction the reverse dial ticks backwards. The great hands at the two turns go the way the
                // arrows on the deck do.
                var back = Quaternion.Euler(0,180,0);
                Ring(new Vector3(4.5f,-19.17f,17.92f),back,1.39f);
                Hand(new Vector3(4.5f,-19.17f,18.02f),back,1.18f);
                Hand(new Vector3(4.5f,-19.17f,18.19f),back,.83f);
                for (int i=0;i<7;i++)
                    Ring(new Vector3(4.5f,-25,16.4f+i*2.96f),Quaternion.identity,1.05f);
                for (int i=0;i<HourTune.Rings;i++)
                {
                    float z=HourTune.At(i);
                    rings[0,i]=gears.Count;
                    Ring(new Vector3(4.5f,-25,z),Quaternion.identity,1.1f);
                    rings[1,i]=gears.Count;
                    Ring(new Vector3(4.5f,-19,z),Quaternion.Euler(180,0,0),1.1f);
                }
                // A pair of monumental flywheels rides either side of each turn.
                for (int side=-1;side<=1;side+=2)
                {
                    var axis=Quaternion.Euler(0,90*side,0);
                    Hand(new Vector3(4.5f+side*1.98f,-22,93),axis,1.9f);
                    Hand(new Vector3(4.5f+side*5.57f,-22,40),axis,1.9f);
                    Ring(new Vector3(4.5f+side*2.15f,-22,93),axis,2.14f);
                    Ring(new Vector3(4.5f+side*5.75f,-22,40),axis,2.14f);
                    for (int i=0;i<4;i++)
                    {
                        if (side>0 && i<2) beside.Add(gears.Count);
                            Ring(new Vector3(4.5f+side*5,-22,51+11*i),axis,2.05f);
                    }
                }
            }

            internal void Draw(Vector3 eye,float t,bool enabled)
            {
                bool visible = enabled && eye.z>4.8f && eye.y< -13 && eye.y> -31;
                for (int i=0;i<hands.Count;i++)
                {
                    var (hand,axis)=hands[i];
                    hand.forceRenderingOff = !visible;
                    if (visible) hand.transform.localRotation=axis*Quaternion.Euler(0,0,i*51+turned*(i<2 ? (i%2==0 ? 32 : -8) : (i<4 ? 1 : -1)*(i%2==0 ? 32 : 8)));
                }
                path.forceRenderingOff = Gate.forceRenderingOff = !visible;
                // Its own time: with the wheel at full pace the world's, and it takes up from where it stood.
                if (turned<0) { turned=was=t; along=eye.z; }
                turned += Mathf.Clamp(t-was,0,.5f)*Pace; was=t;
                wind += Mathf.Clamp(eye.z-along,-4,4)*Pace; along=eye.z;
                Glow(visible);
                for (int i=0;i<gears.Count;i++)
                {
                    var (r,centre,axis,size) = gears[i];
                    float d=(eye-centre).sqrMagnitude;
                    bool aside = Aside>0 && beside.Contains(i);
                    r.forceRenderingOff = !visible || aside && Aside>=1;
                    if (r.forceRenderingOff) continue;
                    float reverse = (i%2==0 ? 1 : -1);
                    float spin = reverse*((9+i%5)*turned+3*wind)+i*17;
                    r.transform.localRotation = axis*Quaternion.Euler(0,0,spin);
                    float pulse = 1 + .038f*Mathf.Sin(2*turned+.86f*i);
                    // Give a jumping visitor clearance through the upper arc.
                    if(size<1.2f) pulse+=.18f*Mathf.InverseLerp(9,1,d)*Mathf.Clamp01(Mathf.Abs(eye.x-4.5f));
                    r.transform.localScale = Vector3.one*(pulse*size*(aside ? 1-.98f*Aside : 1));
                }
            }

            // A struck ring warms up and cools down again. Only while it does is it drawn apart from the others.
            void Glow(bool visible)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                for (int i = 0; i < lit.Length; i++)
                {
                    if (lit[i] <= 0 && glow[i] <= 0) continue;
                    lit[i] = Mathf.MoveTowards(lit[i], 0, dt / 1.5f);
                    float want = lit[i] * lit[i];
                    float now = glow[i] = want > glow[i] ? Mathf.MoveTowards(glow[i], want, dt * 5) : want;
                    var ring = gears[rings[i / HourTune.Rings, i % HourTune.Rings]].draw;
                    if (now < .004f || !visible) { ring.SetPropertyBlock(null); if (now < .004f) glow[i] = 0; continue; }
                    if (shine == null)
                    {
                        shine = new MaterialPropertyBlock();
                        plain = ring.sharedMaterial.HasProperty(EmissionId) ? ring.sharedMaterial.GetColor(EmissionId) : Color.white;
                    }
                    shine.SetColor(EmissionId, plain * (1 + .55f * now));
                    ring.SetPropertyBlock(shine);
                }
            }

            internal void Shine(LibraryLight pen, Vector3 eye)
            {
                for (int i = 0; i < glow.Length; i++)
                {
                    if (glow[i] < .01f) continue;
                    var middle = lip + gears[rings[i / HourTune.Rings, i % HourTune.Rings]].centre;
                    if ((eye - middle).sqrMagnitude > 30 * 30) continue;
                    for (int k = 0; k < 10; k++)
                    {
                        float a = k * Mathf.PI / 5;
                        pen.Glow(middle + new Vector3(1.75f * Mathf.Sin(a), 1.75f * Mathf.Cos(a), 0), .62f, Struck, .2f * glow[i], false);
                    }
                }
            }

            // One batch of bevels, inlaid timber, luminous minute marks
            // and handrails. The local Y axis always points off the deck.
            sealed class Inlay
            {
                readonly List<Vector3> points = new();
                readonly List<Vector2> uv = new();
                readonly List<int> triangles = new();
                Vector3 origin;
                Quaternion basis;
                const int Night=0, Blue=1, Teal=2, Bronze=3, Brass=4, Gold=5, Ice=6, Light=7;

                public static Texture2D Enamel()
                {
                    int[] palette = {0x10152e,0x213458,0x15607a,0x784332,0xc47b37,0xffc45a,0x54ecff,0xfff4bd};
                    var tex=new Texture2D(64,64,TextureFormat.RGB24,false) {wrapMode=TextureWrapMode.Clamp};
                    for(int y=0;y<64;y++)
                    for(int x=0;x<64;x++)
                    {
                        int rgb=palette[y/8];
                        var c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                        float a=x/63f;
                        float sheen=.65f+.27f*Mathf.Sin(a*3.14f)+.23f*Mathf.Cos(a*16+y/8);
                        tex.SetPixel(x,y,(Color)c*(y>=40 ? 1 : sheen));
                    }
                    tex.Apply(false,true);
                    return tex;
                }

                void Face(Vector3 at,Vector3 x,Vector3 y,int ink)
                {
                    int v=points.Count;
                    float line=(ink+.5f)/8;
                    points.Add(at-x-y); points.Add(at+x-y); points.Add(at+x+y); points.Add(at-x+y);
                    uv.Add(new Vector2(0,line)); uv.Add(new Vector2(1,line));
                    uv.Add(new Vector2(1,line)); uv.Add(new Vector2(0,line));
                    triangles.Add(v); triangles.Add(v+1); triangles.Add(v+2);
                    triangles.Add(v); triangles.Add(v+2); triangles.Add(v+3);
                }

                void Box(float x,float y,float z,float w,float h,float d,int ink,float yaw=0)
                {
                    var a=origin+basis*new Vector3(x,y,z);
                    var q=basis*Quaternion.Euler(0,yaw,0);
                    var u=q*Vector3.right*(w/2);
                    var v=q*Vector3.up*(h/2);
                    var t=q*Vector3.forward*(d/2);
                    Face(a+v,u,-t,ink);
                    Face(a-v,u,t,Night);
                    int edge=ink==Gold ? Brass : ink==Brass ? Bronze : ink;
                    Face(a+u,v,t,edge); Face(a-u,v,-t,edge);
                    Face(a+t,u,v,edge); Face(a-t,-u,v,edge);
                }

                void Arrow(float x,float z,float yaw,int ink)
                {
                    var q=Quaternion.Euler(0,yaw,0);
                    for (int s=-1;s<=1;s+=2)
                    {
                        var p=q*new Vector3(s*.146f,0,0);
                        Box(x+p.x,.021f,z+p.z,.404f,.01f,.075f,ink,yaw+40*s);
                    }
                }

                public void Plate(float[] r)
                {
                    float w=r[3],h=r[4],d=r[5];
                    basis=Quaternion.Euler(r[7],0,0);
                    origin=new Vector3(r[0],r[1],r[2])+basis*Vector3.up*(h<1 ? h*.5f : -1.75f);
                    bool arch=r[7]!=0 && r[7]!=180;
                    if (h>1)
                    {
                        if (w>d) { d=w; basis*=Quaternion.Euler(0,90,0); }
                        Box(0,.14f,0,.125f,.165f,d,Brass);
                        Box(0,.86f,0,.074f,.077f,d,Brass);
                        Box(0,.91f,0,.042f,.028f,d,Gold);
                        Box(0,.43f,0,.027f,.027f,d,Teal);
                        if (arch && Mathf.Abs(r[7])%15>4) return;
                        int posts=Mathf.CeilToInt(d/1.18f);
                        for(int i=0;i<posts;i++)
                        {
                            float z=d*((i+.5f)/posts-.5f);
                            Box(0,.49f,z,.072f,.84f,.072f,Bronze);
                            Box(0,.89f,z,.12f,.155f,.12f,Brass);
                            Box(0,.996f,z,.078f,.071f,.078f,Light,45);
                        }
                        return;
                    }
                    Box(0,-.105f,0,w,.185f,d,Night);
                    int n=Mathf.CeilToInt(d/.55f);
                    float step=d/n;
                    for(int i=0;i<n;i++)
                    {
                        float z=step*(i+.5f)-d/2;
                        float worldZ=(origin+basis*Vector3.forward*z).z;
                        bool slow=r[7]==0 ? worldZ>=56 && worldZ<=70 : worldZ>=75 && worldZ<=89;
                        Box(0,-.019f,z,w-.06f,.038f,step-.013f,slow ? Teal : Blue);
                        if (w>6) continue;
                        if (!arch && !slow && i%5==0)
                        {
                            Box(0,.006f,z,.154f,.009f,.154f,Brass,45);
                            Box(0,.013f,z,.09f,.007f,.09f,Light,45);
                        }
                        for (int s=-1;s<=1;s+=2)
                        {
                            Box(s*(w*.5f-.23f),.002f,z,.12f,.009f,step,Bronze);
                            Box(s*(w*.5f-.23f),.009f,z,.039f,.01f,step,slow ? Ice : Gold);
                            Box(s*(w*.5f-.42f),.006f,z,i%4==0?.235f:.11f,.012f,.034f,slow ? Ice : Brass);
                        }
                        if (slow && i%3==1) Arrow(0,z,0,Ice);
                    }
                    if (w>6)
                    {
                        // Paired turn arrows above. The gold line below is
                        // the one unbroken way out through the clock.
                        bool upper=r[7]==180;
                        for(int k=0;k<48;k++)
                        {
                            float a=k*Mathf.PI/24;
                            Box(1.89f*Mathf.Sin(a),.008f,1.89f*Mathf.Cos(a),.035f,.012f,
                                k%4==0?.35f:.13f,k%4==0 ? Gold : Brass,k*7.5f);
                        }
                        for(int s=-1;s<=1;s+=2)
                        {
                            for(int j=0;j<5;j++) Arrow(s*(.75f+j*.7f),0,upper ? s*90 : -s*90,Ice);
                            for(int j=1;j<4;j++)
                            {
                                Arrow(s*3.8f,(upper?1:-1)*j,0,Ice);
                                Arrow(s*.5f,(upper?-1:1)*j,0,Ice);
                            }
                        }
                        if(!upper) for(int j=0;j<6;j++) Arrow(0,-.65f-.51f*j,180,Gold);
                    }
                    else if(arch && Mathf.Abs(r[7])%15<4) Arrow(0,0,0,Light);
                }

                public Mesh Finish()
                {
                    var mesh=new Mesh { name="Hour wheel brasswork", indexFormat=IndexFormat.UInt32 };
                    mesh.SetVertices(points); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
                    mesh.RecalculateNormals();
                    mesh.UploadMeshData(true);
                    return mesh;
                }
            }
        }
    }
}
