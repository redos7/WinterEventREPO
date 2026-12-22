using System;
using System.Collections.Generic;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        const string ToyPaint="Parlour enamel", Print="Winter prints", ClockFace="Carillon dial",
            Orrery="Celestial plate", Deck="Parlour boards", WreathPaint="Holly and velvet";
        Mesh wreathMesh;
        // Inset faces meet along twelve bevels and eight mitred corners.
        static void Chamfer(Shape s,string finish,Vector3 c,Vector3 size,float bevel)
        {
            var h=size*.5f;
            float r=Mathf.Min(bevel,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.8f);
            var inside=h-Vector3.one*r;
            void Panel(Vector3 a,Vector3 b,Vector3 d,Vector3 e)
            {
                if(Vector3.Dot(a,Vector3.Cross(b-a,d-a))>0)s.Quad(finish,c+a,c+b,c+d,c+e);
                else s.Quad(finish,c+e,c+d,c+b,c+a);
            }
            for(int i=0;i<3;i++){
                var u=i==0?X:i==1?Y:Z;var v=i==0?Y:i==1?Z:X;var w=Vector3.Cross(u,v);
                var a=Vector3.Scale(u,inside);var b=Vector3.Scale(v,inside);
                for(int sign=-1;sign<=1;sign+=2){
                    var p=Vector3.Scale(w,h)*sign;
                    Panel(p-a-b,p+a-b,p+a+b,p-a+b);
                    for(int k=-1;k<=1;k+=2){
                        var e=p-w*(sign*r)+b*k;
                        var f=e+w*(sign*r);var g=e+v*(k*r);
                        Panel(f-a,f+a,g+a,g-a);
                    }
                }
            }
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2){
                var p=c+Vector3.Scale(inside,V(i,j,k));
                var a=p+X*(i*r);var b=p+Y*(j*r);var d=p+Z*(k*r);
                if(i*j*k>0)s.Tri(finish,a,b,d);else s.Tri(finish,a,d,b);
            }
        }


        // Slot order matches Authoring/parlour_surfaces.cpp. One draw per articulated part.
        static readonly string[] samples={
            Ink,Coal,Slate,Rose,Down,Cream,Red,Velvet,Pine,Gold,Lit,Blue,
            Mint,GlacierFace,GlacierEdge,GlacierShade,Moonstone,"Fir shade",
            "Fir tips","Caramel","Marzipan","Plum","Peacock","Chestnut",
            "Paper","WrapRed","WrapGreen","WrapPurple","Biscuit","Sugar"
        };

        Material PrintFinish(string name,Texture2D map,float light,int tint=0xffffff)
        {
            Paint(name,tint,0,light);
            var m=paints[name];
            foreach(var channel in new[]{"_MainTex","_BaseMap","_EmissionMap"})
                if(m.HasProperty(channel))m.SetTexture(channel,map);
            return m;
        }

        System.Collections.IEnumerator MakeFinishes()
        {
            var maps=new FestiveSurfaces(owned);
            Texture2D Sheet(string id,bool linear=false)
            {
                var t=maps.Map("parlour_"+id,linear);
                t.wrapMode=TextureWrapMode.Clamp;
                return t;
            }
            var m=PrintFinish(ToyPaint,Sheet("pigment"),.78f);
            if(m.HasProperty("_EmissionMap"))m.SetTexture("_EmissionMap",Sheet("glow"));
            yield return null;
            if(m.HasProperty("_BumpMap")){
                m.EnableKeyword("_NORMALMAP");m.SetTexture("_BumpMap",Sheet("relief",true));
                if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",.53f);
            }
            yield return null;
            if(m.HasProperty("_MetallicGlossMap")){
                m.EnableKeyword("_METALLICGLOSSMAP");m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_MetallicGlossMap",Sheet("reflectance",true));
                if(m.HasProperty("_GlossMapScale"))m.SetFloat("_GlossMapScale",1);
            }
            yield return null;
            PrintFinish(Print,Sheet("cards"),.74f); yield return null;
            PrintFinish(ClockFace,Sheet("clock"),.15f,0xd7d1ca); yield return null;
            PrintFinish(Orrery,Sheet("orrery"),.54f); yield return null;
            PrintFinish(Deck,maps.Map("parlour_boards",false),.14f,0xb9b0b3);
            yield return null;
            var src=new StaticGltf("TreeDecor.ParlourWreath.glb");
            wreathMesh=new Mesh();owned.Add(wreathMesh);
            src.FillMesh(wreathMesh,0,false);
            wreathMesh.name="Alpine wreath";
            wreathMesh.RecalculateTangents();
            wreathMesh.UploadMeshData(true);
            var doc=src.Document;
            var pbr=doc["materials"][0]["pbrMetallicRoughness"];
            var tex=doc["textures"][(int)pbr["baseColorTexture"]["index"]];
            var image=doc["images"][(int)tex["source"]];
            var colour=new Texture2D(2,2,TextureFormat.RGBA32,true){name=WreathPaint,
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            owned.Add(colour);
            if(!HallPictures.Load(colour,src.ImageBytes(image),true))
                throw new System.IO.InvalidDataException(WreathPaint);
            var wreath=PrintFinish(WreathPaint,colour,.27f);
            var surface=maps.Map("parlour_wreath_relief",true);
            var foil=maps.Map("parlour_wreath_metal",true);
            surface.wrapMode=foil.wrapMode=TextureWrapMode.Clamp;
            if(wreath.HasProperty("_BumpMap")){
                wreath.SetTexture("_BumpMap",surface);wreath.EnableKeyword("_NORMALMAP");
                if(wreath.HasProperty("_BumpScale"))wreath.SetFloat("_BumpScale",.58f);
            }
            if(wreath.HasProperty("_MetallicGlossMap")){
                wreath.SetTexture("_MetallicGlossMap",foil);
                wreath.EnableKeyword("_METALLICGLOSSMAP");wreath.EnableKeyword("_METALLICSPECGLOSSMAP");
                if(wreath.HasProperty("_GlossMapScale"))wreath.SetFloat("_GlossMapScale",.76f);
            }
        }

        void Wreath(Transform stage,Vector3 c,float r,bool local=false)
        {
            var turn=local?Quaternion.identity:Quaternion.Inverse(stage.localRotation);
            var t=Child(stage,"Alpine wreath",local?c:turn*(c-stage.localPosition));
            t.localRotation=turn*Quaternion.Euler(0,180,0);
            t.localScale=Vector3.one*(r*2.62f/wreathMesh.bounds.size.y);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=wreathMesh;
            var rend=t.gameObject.AddComponent<MeshRenderer>();
            rend.sharedMaterial=paints[WreathPaint];
            rend.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Project flat faces in metres. A swept curve shares vertices between
        // adjacent faces, so split at projection seams and retain its smooth normals.
        Transform EnamelToy(Transform parent,string name,Vector3 at,Shape s)
        {
            var mapped=new Shape();
            var indices=new List<int>(s.V.Count*2);
            mapped.T.Add(ToyPaint,indices);
            foreach(var group in s.T){
                int slot=group.Key==Bib?3:group.Key==Breast?6:Array.IndexOf(samples,group.Key);
                if(slot<0)throw new ArgumentException("Missing parlour finish "+group.Key+" on "+name);
                var t=group.Value;
                float period=slot>=25?.37f:slot==9?.33f:.76f;
                for(int j=0;j<t.Count;){
                    int start=t[j];
                    var origin=s.V[start];
                    var diag=s.V[t[j+2]]-origin;
                    var norm=Vector3.Cross(s.V[t[j+1]]-origin,diag);
                    // Normalized uses an absolute epsilon that discards millimetre-scale facets.
                    if(norm.sqrMagnitude<1e-20f){j+=3;continue;}
                    norm/=norm.magnitude;
                    int n=3;
                    if(j+5<t.Count && t[j+3]==start && t[j+4]==t[j+2]){
                        var other=Vector3.Cross(diag,s.V[t[j+5]]-origin);
                        if(Vector3.Dot(norm,other)>.93f*other.magnitude)n=4;
                    }
                    float x=Mathf.Abs(norm.x),y=Mathf.Abs(norm.y),z=Mathf.Abs(norm.z);
                    int u=x>y && x>z ? 2 : 0,v=y>=x && y>=z ? 2 : 1;
                    int Index(int k)=>t[j+(k==3?5:k)];
                    var lo=s.V[start];var hi=lo;
                    for(int k=1;k<n;k++){
                        lo=Vector3.Min(lo,s.V[Index(k)]);hi=Vector3.Max(hi,s.V[Index(k)]);
                    }
                    var mid=(lo+hi)*.5f;
                    float us=.90f/Mathf.Max(hi[u]-lo[u],period),vs=.90f/Mathf.Max(hi[v]-lo[v],period);
                    int first=mapped.V.Count;
                    for(int k=0;k<n;k++){
                        int id=Index(k);
                        var p=s.V[id]-mid;
                        mapped.V.Add(s.V[id]);
                        mapped.N.Add(Vector3.Dot(norm,s.N[id])>.12f?s.N[id]:norm);
                        mapped.U.Add(new Vector2((slot%6+.5f+p[u]*us)/6,(4-slot/6+.5f+p[v]*vs)/5));
                    }
                    indices.Add(first);indices.Add(first+1);indices.Add(first+2);
                    if(n==4){indices.Add(first);indices.Add(first+2);indices.Add(first+3);}
                    j+=n==4?6:3;
                }
            }
            return Mount(parent,name,at,mapped);
        }

        void Dial(Transform stage,Vector3 at,float radius,string finish)
        {
            var s=new Shape();
            for(int i=0;i<96;i++){
                var a=Arc(i*Tau/96);var b=Arc((i+1)*Tau/96);
                int j=s.U.Count;
                s.Tri(finish,O,a*radius,b*radius);
                s.U[j]=Vector2.one*.5f;
                s.U[j+1]=new Vector2(.5f-.5f*a.x,.5f+.5f*a.y);
                s.U[j+2]=new Vector2(.5f-.5f*b.x,.5f+.5f*b.y);
            }
            Mount(stage,finish,at,s);
        }

        void Illustration(Transform frame,int tile,Vector3 at,float width)
        {
            var face=new Shape();
            var r=-X*width*.5f;var u=Y*(width/3);
            face.Quad(Print,u-r,u+r,r-u,-r-u);
            float x=(tile%2)*.5f,y=(1-tile/2)*.5f;
            face.U[0]=new Vector2(x+.006f,y+.493f);face.U[1]=new Vector2(x+.494f,y+.493f);
            face.U[2]=new Vector2(x+.494f,y+.007f);face.U[3]=new Vector2(x+.006f,y+.007f);
            Mount(frame,"Winter lithograph",at,face);
        }

        void Floor(Transform stage,float x,float z,float width,float depth)
        {
            var s=new Shape();
            var a=X*(width*.5f);var b=Z*(depth*.5f);
            s.Quad(Deck,b-a,b+a,a-b,-a-b);
            for(int i=0;i<4;i++)s.U[i]=new Vector2(s.V[i].x,s.V[i].z)/2.24f;
            var turn=Quaternion.Inverse(stage.localRotation);
            var t=Mount(stage,Deck,turn*(V(x,.011f,z)-stage.localPosition),s);
            t.localRotation=turn;
        }
    }
}
