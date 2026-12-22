using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // (2.34.44, owner: «в модели крыши видны щели») The observatory's roof is one closed glass dome. Its panes were left out of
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
            var bank=new Signposts.Bank();
            foreach(int hoop in new[]{3,6})
                for(int i=0;i<8;i++)
                {
                    // From rib to rib, resting on the hoop, thinning out up the pane.
                    const int Pieces=9;
                    var sections=new List<Vector3[]>();
                    for(int s=0;s<=Pieces;s++)
                    {
                        float u=s/(float)Pieces,seed=i*2.7f+hoop;
                        float lump=Mathf.PerlinNoise(u*3.1f+seed,hoop*1.9f),fine=Mathf.PerlinNoise(u*8.3f+seed,5.1f);
                        // It gathers against both ribs and sags between them.
                        float corner=Mathf.Abs(u-.5f)*2,reach=(hoop==3?.085f:.075f)*(.45f+.55f*lump+.75f*corner*corner);
                        float deep=.036f*(.7f+.6f*fine);
                        Vector3 At(float t,float lift)
                        {
                            var p=Vector3.Lerp(Dome(i,t),Dome(i+1,t),u);
                            var away=p-hub;away=V(away.x/16,away.y/5.4f,away.z/10.6f).normalized;
                            return p+away*lift;
                        }
                        float t0=hoop*Course;
                        sections.Add(new[]{At(t0-.018f,.030f),At(t0-.022f,.036f+deep*.45f),At(t0+.002f,.040f+deep),
                            At(t0+reach*.42f,.012f+deep*.86f),At(t0+reach*.8f,.006f+deep*.36f),At(t0+reach,-.004f)});
                    }
                    Lay(bank,sections);
                }
            // The crown, over the knot of the eight ribs.
            var rings=new List<Vector3[]>();
            foreach(var (t,lift) in new[]{(1.27f,-.004f),(1.295f,.050f),(1.36f,.094f),(1.46f,.118f),(1.5707f,.122f)})
            {
                var ring=new Vector3[24];
                for(int k=0;k<24;k++)
                {
                    float f=k/3f;int i=(int)f;
                    float rough=t>1.5f?0:.075f*(Mathf.PerlinNoise(4+Mathf.Cos(k*Tau/24)*1.7f,9+Mathf.Sin(k*Tau/24)*1.7f)*2-1)*(1.57f-t)/.33f*2;
                    ring[k]=Vector3.Lerp(Dome(i,t+rough),Dome(i+1,t+rough),f-i)+Y*lift;
                }
                rings.Add(ring);
            }
            Lay(bank,rings,true);
            var bed=new Mesh{name="Observatory snow"};owned.Add(bed);
            bed.SetVertices(bank.V);bed.SetUVs(0,new Vector2[bank.V.Count]);bed.SetTriangles(bank.T,0);bed.RecalculateNormals();bed.RecalculateBounds();bed.UploadMeshData(true);
            Raise("Observatory snow",bed,snow);
        }

        // A skin of snow, outward side up, and its underside, which one sees through the glass.
        static void Lay(Signposts.Bank bank,List<Vector3[]> sections,bool closed=false)
        {
            int from=bank.T.Count;
            bank.Skin(sections,closed);
            int to=bank.T.Count;
            float up=0;
            for(int k=from;k<to;k+=3)up+=Vector3.Cross(bank.V[bank.T[k+1]]-bank.V[bank.T[k]],bank.V[bank.T[k+2]]-bank.V[bank.T[k]]).y;
            if(up<0)for(int k=from;k<to;k+=3)(bank.T[k+1],bank.T[k+2])=(bank.T[k+2],bank.T[k+1]);
            var under=new Dictionary<int,int>();
            for(int k=from;k<to;k+=3)
                foreach(int c in new[]{0,2,1})
                {
                    int v=bank.T[k+c];
                    if(!under.TryGetValue(v,out int w)){under[v]=w=bank.V.Count;bank.V.Add(bank.V[v]-Y*.004f);}
                    bank.T.Add(w);
                }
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
