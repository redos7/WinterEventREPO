using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // (2.34.47, owner: «в модели крыши видны щели») The observatory's roof is one closed glass dome. Its panes were left out of
        // the venue's mesh with all the estate's old flat glass, so over the telescope there were only ribs, and one looked out
        // between them. Every opening, the wall lights too, has a thin pane now, frosted at its edges and clear in the middle
        // (the meteors are watched through it), all of them one mesh and one unlit, two-sided material: one draw. Snow lies on
        // the hoops, where a pane gives it a ledge, and on the crown. Nothing collides: the walls have their own solids, and
        // nobody gets over them.
        void Glaze()
        {
            const int Side=128;
            var frost=new Texture2D(Side,Side,TextureFormat.RGBA32,true){name="Observatory frost",wrapMode=TextureWrapMode.Clamp};
            owned.Add(frost);
            var pixels=new Color32[Side*Side];
            for(int y=0;y<Side;y++)for(int x=0;x<Side;x++)
            {
                float u=(x+.5f)/Side,v=(y+.5f)/Side;
                float edge=Mathf.Min(Mathf.Min(u,1-u)*1.25f,Mathf.Min(v*1.05f,(1-v)*1.6f));
                // Ferns of frost grow in from the bars, thickest in the lower corners.
                float fern=Mathf.PerlinNoise(u*9+3,v*9)*.6f+Mathf.PerlinNoise(u*31,v*31+7)*.4f;
                float ice=Mathf.Clamp01(1-edge/(.045f+.20f*fern));
                float streak=Mathf.Clamp01(1-Mathf.Abs(u+.42f*v-.72f)*13)*.30f;
                pixels[y*Side+x]=new Color(1,1,1,.050f+.42f*ice*ice+.05f*streak);
            }
            frost.SetPixels32(pixels);frost.Apply(true,true);
            var glass=new Material(Shader.Find("Sprites/Default")){name="Observatory glass",mainTexture=frost,color=new Color(.46f,.60f,.78f,1)};
            owned.Add(glass);

            var hub=V(17,3.25f,-10.75f);
            Vector3 Dome(int i,float t,float k=1)
            {
                var c=domeCorners[i%8];
                return hub+V(c.x*k*Mathf.Cos(t),2.32f*k*Mathf.Sin(t),c.z*k*Mathf.Cos(t));
            }
            const float Course=Mathf.PI/18;
            var points=new List<Vector3>();var uv=new List<Vector2>();var faces=new List<int>();
            void Pane(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float low,float high)
            {
                int n=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                uv.Add(new Vector2(0,low));uv.Add(new Vector2(1,low));uv.Add(new Vector2(1,high));uv.Add(new Vector2(0,high));
                foreach(int k in new[]{0,1,2,0,2,3})faces.Add(n+k);
            }
            for(int i=0;i<8;i++)
            {
                // The foot of it is the star frieze's. Bent with the ribs, the panes meet them all the way up.
                foreach(var (from,to) in new[]{(2,3),(3,6),(6,9)})
                    for(int j=from;j<to;j++)
                        Pane(Dome(i,j*Course),Dome(i+1,j*Course),Dome(i+1,(j+1)*Course),Dome(i,(j+1)*Course),
                            (j-from)/(float)(to-from),(j+1-from)/(float)(to-from));
                // The west side is the way in; the northwest wall (5) is the painted sky.
                if(i==7 || i==5)continue;
                Vector3 a=hub+domeCorners[i],b=hub+domeCorners[(i+1)%8];
                a.y=b.y=1.05f;
                var up=Y*2.17f;
                Pane(a,b,b+up,a+up,0,1);
            }
            var mesh=new Mesh{name="Observatory glass"};owned.Add(mesh);
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);mesh.RecalculateBounds();mesh.UploadMeshData(true);
            Raise("Observatory glass",mesh,glass);

            var snow=GetComponentsInChildren<MeshRenderer>(true).SelectMany(r=>r.sharedMaterials).FirstOrDefault(m=>m && m.name=="Fresh snow");
            if(!snow)return;
            // (2.34.48) One stands under it at the telescope and looks up, so what shows from below is a thing of its own: the
            // shaded side of thin snow on glass, dark and blue against the night, and gone to nothing at its rim. The white
            // top is drawn from outside only.
            var bank=new Signposts.Bank();
            var under=new List<Vector3>();var shade=new List<Color>();var beds=new List<int>();
            void Shade(List<Vector3[]> rows,float[] cover,bool closed)
            {
                int first=under.Count,m=rows[0].Length;
                for(int r=0;r<rows.Count;r++)
                    foreach(var p in rows[r])
                    {
                        // Uneven: where it lies thinner more of the night comes through.
                        float thin=Mathf.PerlinNoise(p.x*2.3f+31,p.z*2.3f+17)*.65f+Mathf.PerlinNoise(p.x*7.1f+3,p.z*7.1f+11)*.35f;
                        float a=cover[r]*Mathf.Lerp(.62f,1,thin);
                        var c=Color.Lerp(new Color(.33f,.43f,.63f),new Color(.20f,.27f,.43f),a);c.a=a;
                        under.Add(p);shade.Add(c);
                    }
                for(int r=0;r+1<rows.Count;r++)
                    for(int k=0;k<(closed?m:m-1);k++)
                    {
                        int a=first+r*m+k,b=first+r*m+(k+1)%m;
                        foreach(int c in new[]{a,b,b+m,a,b+m,a+m})beds.Add(c);
                    }
            }
            foreach(int hoop in new[]{3,6})
                for(int i=0;i<8;i++)
                {
                    // From rib to rib, resting on the hoop, thinning out up the pane: drifts of all sizes, bare in places.
                    const int Pieces=20;
                    var sections=new List<Vector3[]>();
                    var film=Enumerable.Range(0,5).Select(_=>new Vector3[Pieces+1]).ToList();
                    for(int s=0;s<=Pieces;s++)
                    {
                        float u=s/(float)Pieces,t0=hoop*Course;
                        Vector3 At(float t,float lift)
                        {
                            var p=Vector3.Lerp(Dome(i,t),Dome(i+1,t),u);
                            var away=p-hub;away=V(away.x/16,away.y/5.4f,away.z/10.6f).normalized;
                            return p+away*lift;
                        }
                        // The noise goes by place, so that a drift runs on across a rib.
                        var at=At(t0,0);
                        float lump=Mathf.SmoothStep(0,1,Mathf.PerlinNoise(at.x*.83f+hoop*3.7f+40,at.z*.83f+20)*1.5f-.25f);
                        float fine=Mathf.PerlinNoise(at.x*3.3f+9,at.z*3.3f+hoop+60);
                        float corner=Mathf.Abs(u-.5f)*2;corner*=corner*corner;
                        float reach=(hoop==3?.105f:.080f)*(.10f+.80f*lump+.16f*fine+.22f*corner);
                        float deep=.014f+.030f*Mathf.Clamp01(.2f+lump*.7f+fine*.25f);
                        sections.Add(new[]{At(t0-.018f,.026f),At(t0-.020f,.032f+deep*.45f),At(t0+.002f,.034f+deep),
                            At(t0+reach*.42f,.012f+deep*.80f),At(t0+reach*.8f,.006f+deep*.32f),At(t0+reach,-.004f)});
                        int q=0;foreach(float far in new[]{-.012f/reach,.30f,.58f,.82f,1})film[q++][s]=At(t0+reach*far,.008f);
                    }
                    Lay(bank,sections);
                    Shade(film,new[]{.80f,.74f,.52f,.22f,0},false);
                }
            // The crown, over the knot of the eight ribs: a small round heap, its rim wandering in and
            // out and higher than the ribs, which cut it into a star.
            float Out(float x,float z)
            {
                // How far out on the dome's octagon a place is: 0 at the hub, 1 at the walls.
                float far=0;
                for(int i=0;i<8;i++)
                {
                    var a=domeCorners[i];var b=domeCorners[(i+1)%8];
                    float nx=b.z-a.z,nz=a.x-b.x,wall=nx*a.x+nz*a.z;
                    far=Mathf.Max(far,(nx*x+nz*z)/wall);
                }
                return far;
            }
            const int Round=56;
            List<Vector3[]> Heap((float q,float lift)[] line)
            {
                var rings=new List<Vector3[]>();
                foreach(var (q,lift) in line)
                {
                    var ring=new Vector3[Round];
                    for(int k=0;k<Round;k++)
                    {
                        float a=k*Tau/Round,cx=Mathf.Cos(a),cz=Mathf.Sin(a);
                        float wander=(Mathf.PerlinNoise(14+cx*.95f,9+cz*.95f)-.5f)*.62f+(Mathf.PerlinNoise(3+cx*2.6f,21+cz*2.6f)-.5f)*.26f;
                        float r=.60f*(1+wander)*q,x=cx*r*1.12f,z=cz*r;
                        float o=Mathf.Clamp01(Out(x,z));
                        ring[k]=hub+V(x,2.32f*Mathf.Sqrt(1-o*o)+lift*(q<.01f?1:.86f+.28f*Mathf.PerlinNoise(x*4+50,z*4+50)),z);
                    }
                    rings.Add(ring);
                }
                return rings;
            }
            Lay(bank,Heap(new[]{(1f,-.006f),(.992f,.046f),(.965f,.086f),(.87f,.118f),(.62f,.140f),(.32f,.152f),(0f,.156f)}),true);
            Shade(Heap(new[]{(1f,.008f),(.88f,.008f),(.70f,.008f),(.48f,.008f),(.24f,.008f),(0f,.008f)}),new[]{0,.20f,.50f,.72f,.80f,.82f},true);
            var bed=new Mesh{name="Observatory snow"};owned.Add(bed);
            bed.SetVertices(bank.V);bed.SetUVs(0,new Vector2[bank.V.Count]);bed.SetTriangles(bank.T,0);bed.RecalculateNormals();bed.RecalculateBounds();bed.UploadMeshData(true);
            Raise("Observatory snow",bed,snow);
            var below=new Mesh{name="Observatory snow from below"};owned.Add(below);
            below.SetVertices(under);below.SetColors(shade);below.SetUVs(0,new Vector2[under.Count]);below.SetTriangles(beds,0);below.RecalculateBounds();below.UploadMeshData(true);
            var dusk=new Material(Shader.Find("Sprites/Default")){name="Observatory snow from below"};owned.Add(dusk);
            Raise("Observatory snow from below",below,dusk);
        }

        // A skin of snow, outward side up.
        static void Lay(Signposts.Bank bank,List<Vector3[]> sections,bool closed=false)
        {
            int from=bank.T.Count;
            bank.Skin(sections,closed);
            int to=bank.T.Count;
            float up=0;
            for(int k=from;k<to;k+=3)up+=Vector3.Cross(bank.V[bank.T[k+1]]-bank.V[bank.T[k]],bank.V[bank.T[k+2]]-bank.V[bank.T[k]]).y;
            if(up<0)for(int k=from;k<to;k+=3)(bank.T[k+1],bank.T[k+2])=(bank.T[k+2],bank.T[k+1]);
        }

        void Raise(string name,Mesh mesh,Material paint)
        {
            var part=Child(transform,name,O).gameObject;
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=part.AddComponent<MeshRenderer>();
            r.sharedMaterial=paint;r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
    }
}
