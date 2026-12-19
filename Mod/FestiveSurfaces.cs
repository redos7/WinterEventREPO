using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;

namespace StarlightCabaret
{
    // The source GLBs have one constant UV. Unwrap in local metres so a foil wrinkle, sugar pore
    // or wood fibre has the same physical size in a player's hand, the shop, and a card render.
    internal sealed class FestiveSurfaces
    {
        const string Custom="StarlightCabaret/FestiveSurface";
        readonly Dictionary<string,Texture2D> maps=new Dictionary<string,Texture2D>();
        readonly List<Object> owned;
        Shader shader;
        internal FestiveSurfaces(List<Object> owned){this.owned=owned;}
        static readonly int RoastId=Shader.PropertyToID("_Roast"),MainId=Shader.PropertyToID("_MainTex"),
            BaseMap=Shader.PropertyToID("_BaseMap"),ColorId=Shader.PropertyToID("_Color"),BaseId=Shader.PropertyToID("_BaseColor");

        internal static void Unwrap(Mesh mesh,bool[] keep=null)
        {
            var points=mesh.vertices;var normals=mesh.normals;int n=mesh.subMeshCount;var authored=mesh.uv;
            var p=new List<Vector3>();var norm=new List<Vector3>();var uv=new List<Vector2>();
            var mapped=new Dictionary<int,int>();var tris=new int[n][];
            for(int s=0;s<n;s++)
            {
                var ix=tris[s]=mesh.GetTriangles(s);
                for(int t=0;t<ix.Length;t+=3)
                {
                    var a=points[ix[t]];var f=Vector3.Cross(points[ix[t+1]]-a,points[ix[t+2]]-a);
                    float x=Mathf.Abs(f.x),y=Mathf.Abs(f.y),z=Mathf.Abs(f.z);
                    int face=y>=x&&y>=z?(f.y>=0?0:1):x>=z?(f.x>=0?2:3):(f.z>=0?4:5);
                    for(int j=0;j<3;j++)
                    {
                        int i=ix[t+j],key=i*6+face;
                        if(!mapped.TryGetValue(key,out var index))
                        {
                            // Vertices are split across projection seams only. Preserve the GLB's smooth normals.
                            mapped[key]=index=p.Count;var v=points[i];p.Add(v);norm.Add(normals[i]);
                            if(keep!=null&&s<keep.Length&&keep[s]&&authored.Length==points.Length)uv.Add(authored[i]);else
                            uv.Add(face==0?new Vector2(v.x,-v.z):face==1?new Vector2(v.x,v.z):
                                face==2?new Vector2(-v.z,v.y):face==3?new Vector2(v.z,v.y):
                                face==4?new Vector2(v.x,v.y):new Vector2(-v.x,v.y));
                        }
                        ix[t+j]=index;
                    }
                }
            }
            mesh.Clear();mesh.SetVertices(p);mesh.SetNormals(norm);mesh.SetUVs(0,uv);mesh.subMeshCount=n;
            for(int s=0;s<n;s++)mesh.SetTriangles(tris[s],s,false);
            mesh.RecalculateTangents();mesh.RecalculateBounds();
        }

        internal Texture2D Map(string key,bool linear)
        {
            if(maps.TryGetValue(key,out var tex))return tex;
            using var stream=typeof(FestiveSurfaces).Assembly.GetManifestResourceStream("FestiveSurfaces."+key+".png");
            if(stream==null)throw new InvalidDataException("Missing festive surface "+key);
            using var bytes=new BinaryReader(stream);
            tex=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){name=key,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=4};
            owned.Add(tex);
            if(!ImageConversion.LoadImage(tex,bytes.ReadBytes((int)stream.Length),true))throw new InvalidDataException("Invalid festive surface "+key);
            maps[key]=tex;return tex;
        }

        // Size of one repeating tile, in local metres. Long wood fibres and wire scratches follow +Y.
        static (string family,float width,float length,float pearl) Finish(string name)
        {
            switch(name) {
                case "foil": return ("foil",.061f,.051f,0);
                case "wire":case "mica": return ("steel",.019f,.071f,0);
                case "grit": return ("grit",.034f,.041f,0);
                case "blue":return ("pearl",.045f,.045f,.80f);
                case "fold":return ("pearl",.035f,.035f,.34f);
                case "frost":return ("pearl",.024f,.024f,1);
                case "birch":case "bark":case "twine":return ("wood",.032f,.097f,0);
                case "sugar":case "dimple":return ("sugar",.081f,.075f,0);
                default:return ("paper",.044f,.042f,0);
            }
        }
        internal Material Paint(string name,Color pigment,float metal,float smooth)
        {
            if(!shader)shader=FestiveShaders.Find(Custom,WardrobeModels.LitShader());
            var mat=new Material(shader){name="Festive "+name,enableInstancing=true};owned.Add(mat);
            var f=Finish(name);var tile=new Vector2(1/f.width,1/f.length);
            bool sugar=name=="sugar";
            if(sugar)pigment=Color.white; // Raw cream is baked into its colour tile.
            if(mat.HasProperty(ColorId))mat.SetColor(ColorId,pigment);
            if(mat.HasProperty(BaseId))mat.SetColor(BaseId,pigment);
            if(mat.HasProperty("_MainTex")){mat.SetTexture("_MainTex",Map(f.family+"_colour",false));mat.SetTextureScale("_MainTex",tile);}
            if(mat.HasProperty("_BaseMap")){mat.SetTexture("_BaseMap",Map(f.family+"_colour",false));mat.SetTextureScale("_BaseMap",tile);}
            if(mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap",Map(f.family+"_normal",true));
                mat.EnableKeyword("_NORMALMAP");
                if(mat.HasProperty("_BumpScale"))mat.SetFloat("_BumpScale",name=="mica"?.66f:1);
            }
            bool hasFinish=mat.HasProperty("_MetallicGlossMap");
            if(hasFinish)
            {
                mat.SetTexture("_MetallicGlossMap",Map(f.family+"_finish",true));
                mat.EnableKeyword("_METALLICGLOSSMAP");mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if(mat.HasProperty("_GlossMapScale"))mat.SetFloat("_GlossMapScale",1);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",hasFinish?1:smooth);
            if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smooth);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",hasFinish?1:metal);
            if(mat.HasProperty("_Pearl"))mat.SetFloat("_Pearl",f.pearl);
            if(mat.HasProperty("_Sugar"))mat.SetFloat("_Sugar",sugar?1:0);
            return mat;
        }

        // A printed label: its own picture over the authored UVs, the paper's relief and finish kept (at the label's scale).
        internal void Print(Material mat,Texture2D picture)
        {
            foreach(var id in new[]{"_MainTex","_BaseMap"})if(mat.HasProperty(id)){mat.SetTexture(id,picture);mat.SetTextureScale(id,Vector2.one);}
            if(mat.HasProperty(ColorId))mat.SetColor(ColorId,Color.white);
            if(mat.HasProperty(BaseId))mat.SetColor(BaseId,Color.white);
        }

        internal void Roast(MaterialPropertyBlock block,float t)
        {
            if(shader.name==Custom){block.SetFloat(RoastId,t);return;}
            // Standard/URP get the same relief and gloss plus a series of baked caramel patches.
            // A small continuous colour adjustment bridges adjacent bakes; only used stages are loaded.
            float phase=t*16;
            int stage=Mathf.Min(16,Mathf.FloorToInt(phase));
            var colour=Map(stage==0?"sugar_colour":"sugar_roast_"+stage,false);
            var adjust=Color.Lerp(Color.white,new Color(.991f,.972f,.952f),phase-stage);
            block.SetTexture(MainId,colour);block.SetTexture(BaseMap,colour);block.SetColor(ColorId,adjust);block.SetColor(BaseId,adjust);
        }
    }
}
