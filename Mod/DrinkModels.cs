using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace StarlightCabaret
{
    internal sealed class DrinkModels : IDisposable
    {
        static readonly string[] Files={"Cocoa","Latte","Tea","MulledWine","Sparkling","Berry"};
        // How each drink catches the light: froth is matte, wine and tea shine.
        static readonly float[] Shine={.55f,.32f,.9f,.88f,.92f,.9f};
        // For the liquid shaders: how smooth the surface, how much froth, how much fizz, how much of the painted drink shows
        // over the colour its depth gives (a glass); and how much of red, green and blue a metre of it takes.
        static readonly Vector4[] Finish={new Vector4(.62f,.28f,0,1),new Vector4(.42f,.9f,0,1),new Vector4(.93f,0,0,1),new Vector4(.9f,0,0,1),new Vector4(.96f,0,1,.12f),new Vector4(.94f,0,0,.3f)};
        static readonly Vector4[] Absorb={Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero,new Vector4(14,14,32,1),new Vector4(16,120,75,1)};
        readonly Mesh[] meshes=new Mesh[6];readonly Material[][] finishes=new Material[6][];readonly DrinkLiquid.Look[] liquids=new DrinkLiquid.Look[6];
        readonly List<Object> assets=new List<Object>();
        readonly List<DrinkLiquid> poured=new List<DrinkLiquid>();
        MaterialPropertyBlock night;
        internal GameObject Create(int index,Transform parent)
        {
            if(!meshes[index])Load(index);
            var go=new GameObject("Tripo drink • "+Files[index]);go.transform.SetParent(parent,false);
            // Existing Place anchors sit 10 mm above the table; exported bases are zero.
            go.transform.localPosition=Vector3.up*(-.01f-meshes[index].bounds.min.y);
            go.AddComponent<MeshFilter>().sharedMesh=meshes[index];var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=finishes[index];renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
            renderer.lightProbeUsage=LightProbeUsage.CustomProvided;renderer.SetPropertyBlock(Night());
            // What is in it (DrinkLiquid): full until the server says otherwise.
            var liquid=go.AddComponent<DrinkLiquid>();liquid.Init(liquids[index]);poured.Add(liquid);
            return go;
        }
        /// The cups' own ambient light (a light probe of their own: the hall's night).
        internal static SphericalHarmonicsL2 NightLight{get{var sh=new SphericalHarmonicsL2();sh.AddAmbientLight(new Color(.055f,.045f,.075f));return sh;}}
        MaterialPropertyBlock Night()
        {
            if(night!=null)return night;
            night=new MaterialPropertyBlock();night.CopySHCoefficientArraysFrom(new[]{NightLight});return night;
        }
        internal DrinkLiquid.Look Look(int kind)=>kind>=0&&kind<6?liquids[kind]:null;
        /// Every drink's liquid, once a frame (after the vessels are where the server has them).
        internal void Frame()=>DrinkLiquid.Frame(poured);
        void Load(int index)
        {
            var prep=TakeAhead(index);
            var markRead=LoadTrace.Mark("drink read");var source=prep?.Source??new StaticGltf("Drinks."+Files[index]+".glb");var doc=source.Document;
            // Each Tripo model is one mesh in one material over one atlas (what the cut below assumes).
            if(((JArray)doc["meshes"][0]["primitives"]).Count!=1)throw new InvalidDataException("A drink model in more than one material");
            markRead.Dispose();
            var primitive=doc["meshes"][0]["primitives"][0];
            var definition=doc["materials"][(int)primitive["material"]];var pbr=definition["pbrMetallicRoughness"];
            var mat=Lit(Files[index]+" finish");
            var image=doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=Files[index]+" Tripo atlas",filterMode=FilterMode.Trilinear,anisoLevel=2,wrapMode=TextureWrapMode.Clamp};assets.Add(tex);
            LiquidShape shape;
            // (2.34.33) read, decoded and cut on a worker from the join's click (PrepareAhead): here only uploaded
            if(prep!=null&&prep.Upload(tex))shape=prep.Shape;
            else
            {
                var model=new Mesh();source.FillMesh(model,0,false);
                if(!HallPictures.Load(tex,source.ImageBytes(image),false))throw new InvalidDataException("Invalid drink atlas");
                // The painted drink and its garnish come out of the shell here (LiquidShape), read off the atlas once.
                shape=new LiquidShape(index);var pixels=tex.GetPixels32();int w=tex.width,h=tex.height;
                tex.Apply(false,true);
                using(LoadTrace.Mark("drink cut"))shape.Cut(model.vertices,model.normals,model.uv,model.triangles,uv=>Texel(pixels,w,h,uv));
                Object.Destroy(model);
            }
            Albedo(mat,tex,Color.white);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",index==3?.65f:index>=4?.18f:.03f);
            Smooth(mat,index>=4?.85f:.58f);
            var mesh=new Mesh{name="Tripo drink • "+Files[index]};assets.Add(mesh);
            if(shape.Vertices.Length>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=shape.Vertices;mesh.normals=shape.Normals;mesh.uv=shape.Uv;
            mesh.subMeshCount=shape.K.Glass?2:1;mesh.SetTriangles(shape.Opaque,0,false);if(shape.K.Glass)mesh.SetTriangles(shape.Clear,1,false);
            mesh.RecalculateBounds();mesh.UploadMeshData(true);meshes[index]=mesh;
            var glass=shape.K.Glass?Glass(Files[index]+" glass"):null;
            finishes[index]=glass?new[]{mat,glass}:new[]{mat};
            // The drink's own surface: its paint from above, as smooth as the drink is.
            var paint=new Texture2D(LiquidShape.Paint,LiquidShape.Paint,TextureFormat.RGBA32,true){name=Files[index]+" drink surface",filterMode=FilterMode.Trilinear,anisoLevel=2,wrapMode=TextureWrapMode.Clamp};assets.Add(paint);
            paint.SetPixels32(shape.Painted);paint.Apply(true,true);
            var surface=Lit(Files[index]+" drink");Albedo(surface,paint,shape.K.Air==2?shape.Body:Color.white);Smooth(surface,Shine[index]);if(surface.HasProperty("_Metallic"))surface.SetFloat("_Metallic",0);
            Material body=null;
            if(shape.K.Glass){body=Lit(Files[index]+" drink seen through the glass");Albedo(body,null,shape.Body);Smooth(body,.8f);if(body.HasProperty("_Metallic"))body.SetFloat("_Metallic",0);}
            var dregs=Lit(Files[index]+" dregs");Albedo(dregs,null,shape.Dregs);Smooth(dregs,.7f);if(dregs.HasProperty("_Metallic"))dregs.SetFloat("_Metallic",0);
            // The drink drawn by the GPU, where its shaders are had: the inside as a volume the shader cuts at the surface.
            Mesh volume=null;Material drink=null;var drinkShader=LiquidShaders.For(shape.K.Glass);
            if(drinkShader)
            {
                float tuck=-.0006f;shape.Volume(tuck,out var vv,out var vn,out var vt);
                volume=new Mesh{name="Drink volume • "+Files[index],vertices=vv,normals=vn};volume.SetTriangles(vt,0,true);volume.UploadMeshData(true);assets.Add(volume);
                drink=new Material(drinkShader){name=Files[index]+" liquid",enableInstancing=true};assets.Add(drink);
                // In the flute the strongest absorption is blue. Keep the scattered
                // light warm so a dark background doesn't turn the wine icy blue.
                var scatter=shape.K.Air==2?shape.Body*new Color(1,.9f,.46f):shape.Body;
                drink.SetTexture("_PaintTex",paint);var amb=new Color(.055f,.045f,.075f);drink.SetColor("_Ambient",amb);drink.SetColor("_Body",scatter);drink.SetVector("_Absorb",Absorb[index]);
                drink.SetVector("_Shape",new Vector4(shape.K.Axis,shape.Bottom,shape.K.Lip,shape.RadiusMost));drink.SetVector("_Finish",Finish[index]);drink.SetFloatArray("_Profile",shape.Profile(tuck));
            }
            liquids[index]=new DrinkLiquid.Look{Shape=shape,Volume=volume,Drink=drink,Surface=surface,Body=body,Finish=mat,Loose=Loose(shape,Files[index]),Dregs=Dregs(shape,Files[index]),Remains=dregs,
                Steam=shape.K.Air==1?Puff(ref steam,"Drink steam",false,3005):null,Bubble=shape.K.Air==2?Puff(ref bubble,"Drink bubble",true,3002):null,
                SurfaceTriangles=LiquidShape.SurfaceTriangles(),BandTriangles=shape.K.Glass?LiquidShape.BandTriangles(LiquidShape.SurfaceVertices):null,Light=Night()};
            // The mesh and texture uploads own these now. Keep only the small hull for fitting.
            shape.Vertices=shape.Normals=null;shape.Uv=null;shape.Opaque=shape.Clear=null;shape.Painted=null;
            foreach(var raft in shape.Loose){raft.Vertices=raft.Normals=null;raft.Uv=null;raft.Triangles=null;}
            shape.Raft=null;
        }
        // ---- (2.34.33) made ready on workers from the join's click: the model read, its atlas decoded with its mips
        // (native memory, WorkerImage/WorkerDxt), the drink cut out of the shell (LiquidShape is arithmetic only)
        sealed unsafe class Prepared
        {
            internal StaticGltf Source; internal LiquidShape Shape; internal NativeBuffer Atlas; internal int W, H, Levels;
            internal bool Upload(Texture2D tex)
            {
                if (Atlas == null || Shape == null) return false;
                try
                {
                    if (!tex.Reinitialize(W, H, TextureFormat.RGBA32, true) || tex.mipmapCount != Levels) return false;
                    tex.LoadRawTextureData(Atlas.Ptr, (int)Atlas.Length); tex.Apply(false, true); return true;
                }
                finally { Atlas.Dispose(); Atlas = null; }
            }
        }
        static readonly System.Threading.Tasks.Task<Prepared>[] ahead = new System.Threading.Tasks.Task<Prepared>[6];
        internal static void PrepareAhead()
        {
            for (int i = 0; i < Files.Length; i++)
            {
                if (ahead[i] != null) continue;
                int index = i;
                ahead[i] = HallWork.Run(HallWork.Early, () => Prepare(index));
            }
        }
        static unsafe Prepared Prepare(int index)
        {
            try
            {
                var source = new StaticGltf("Drinks." + Files[index] + ".glb"); var doc = source.Document;
                if (((JArray)doc["meshes"][0]["primitives"]).Count != 1) return null;
                var primitive = doc["meshes"][0]["primitives"][0];
                var pbr = doc["materials"][(int)primitive["material"]]["pbrMetallicRoughness"];
                var image = doc["images"][(int)doc["textures"][(int)pbr["baseColorTexture"]["index"]]["source"]];
                using var decoded = WorkerImage.Decode(source.ImageBytes(image), alwaysAlpha: true);
                if (decoded == null) return new Prepared { Source = source };
                int w = decoded.Width, h = decoded.Height; byte* px = decoded.Data;
                var pixels = new Color32[w * h];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(px[4 * i], px[4 * i + 1], px[4 * i + 2], px[4 * i + 3]);
                var (v, n, uv, t) = source.MeshArrays(0);
                var shape = new LiquidShape(index);
                shape.Cut(v, n, uv, t, c => Texel(pixels, w, h, c));
                var atlas = WorkerDxt.MipChain(px, w, h, 4, out int levels);
                return new Prepared { Source = source, Shape = shape, Atlas = atlas, W = w, H = h, Levels = levels };
            }
            catch (Exception) { return null; }
        }
        static Prepared TakeAhead(int index)
        {
            var task = ahead[index]; ahead[index] = null;
            if (task == null) return null;
            try { return task.Result; } catch (Exception) { return null; }
        }
        static Color Texel(Color32[] pixels,int w,int h,Vector2 uv)
        {
            float x=Mathf.Clamp(uv.x*w-.5f,0,w-1),y=Mathf.Clamp(uv.y*h-.5f,0,h-1);int x0=(int)x,y0=(int)y,x1=Mathf.Min(x0+1,w-1),y1=Mathf.Min(y0+1,h-1);float fx=x-x0,fy=y-y0;
            return Color.Lerp(Color.Lerp(pixels[y0*w+x0],pixels[y0*w+x1],fx),Color.Lerp(pixels[y1*w+x0],pixels[y1*w+x1],fx),fy);
        }
        Material Lit(string name){var m=new Material(WardrobeModels.LitShader()){name=name,enableInstancing=true};assets.Add(m);return m;}
        static void Albedo(Material m,Texture tex,Color c)
        {
            if(tex){if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",tex);if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",tex);}
            if(m.HasProperty("_Color"))m.SetColor("_Color",c);if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
        }
        static void Smooth(Material m,float s){if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",s);if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",s);}
        // Clear glass: the game's lit shader as the transparent kind (premultiplied: it keeps its highlights and
        // reflections however little of it there is), nearly nothing of its own colour.
        Material Glass(string name)
        {
            var m=Lit(name);Albedo(m,null,new Color(.92f,.96f,1f,.09f));Smooth(m,.96f);if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",0);
            if(m.HasProperty("_Mode"))m.SetFloat("_Mode",3);if(m.HasProperty("_Surface"))m.SetFloat("_Surface",1);
            m.SetOverrideTag("RenderType","Transparent");
            if(m.HasProperty("_SrcBlend"))m.SetInt("_SrcBlend",(int)BlendMode.One);if(m.HasProperty("_DstBlend"))m.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);if(m.HasProperty("_ZWrite"))m.SetInt("_ZWrite",0);
            m.DisableKeyword("_ALPHATEST_ON");m.DisableKeyword("_ALPHABLEND_ON");m.EnableKeyword("_ALPHAPREMULTIPLY_ON");m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue=(int)RenderQueue.Transparent;
            return m;
        }
        /// A drink in the air: shining, thick as cocoa or clear as tea.
        internal Material Pouring(bool clear)
        {
            if(clear){var m=Glass("Drink running, clear");Smooth(m,.95f);return m;}
            var t=Lit("Drink running, thick");Smooth(t,.88f);if(t.HasProperty("_Metallic"))t.SetFloat("_Metallic",0);return t;
        }
        // Unlit, blended, coloured by the particle or vertex: a soft puff of steam, or a bubble (a bright rim round a clear middle).
        Material steam,bubble;
        Material Puff(ref Material made,string name,bool ring,int queue)
        {
            if(made)return made;
            var shader=new[]{"Sprites/Default","Legacy Shaders/Particles/Alpha Blended","Particles/Standard Unlit"};Shader found=null;foreach(var s in shader){var f=Shader.Find(s);if(f&&f.isSupported){found=f;break;}}
            if(!found)return null;
            const int N=32;var tex=new Texture2D(N,N,TextureFormat.RGBA32,true){name=name,wrapMode=TextureWrapMode.Clamp};assets.Add(tex);var px=new Color32[N*N];
            for(int y=0;y<N;y++)for(int x=0;x<N;x++)
            {
                float d=Mathf.Sqrt((x-15.5f)*(x-15.5f)+(y-15.5f)*(y-15.5f))/15.5f,a;
                if(ring)a=d>1?0:Mathf.Clamp01(.35f+.65f*Mathf.Pow(d,3))*Mathf.Clamp01((1-d)*6);
                else{float k=Mathf.Clamp01(1-d);a=k*k;}
                px[y*N+x]=new Color(1,1,1,a);
            }
            tex.SetPixels32(px);tex.Apply(true,true);
            made=new Material(found){name=name,mainTexture=tex,renderQueue=queue};
            if(found.name=="Particles/Standard Unlit")
            {
                made.SetFloat("_Mode",2);made.SetOverrideTag("RenderType","Transparent");
                made.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);made.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                made.SetInt("_ZWrite",0);made.SetInt("_Cull",(int)CullMode.Off);made.EnableKeyword("_ALPHABLEND_ON");
            }
            assets.Add(made);return made;
        }
        Mesh[] Loose(LiquidShape shape,string name)
        {
            var made=new Mesh[shape.Loose.Length];
            for(int i=0;i<made.Length;i++)
            {
                var f=shape.Loose[i];var mesh=new Mesh{name=name+" topping "+i,vertices=f.Vertices,normals=f.Normals,uv=f.Uv};
                mesh.SetTriangles(f.Triangles,0,true);mesh.UploadMeshData(true);assets.Add(mesh);made[i]=mesh;
            }
            return made;
        }
        // What an emptied cup keeps: a film of the drink over its bottom (a little way up a glass's narrow foot).
        Mesh Dregs(LiquidShape shape,string name)
        {
            float y=shape.Bottom+.0012f;while(shape.R(y)<.008f&&y<shape.K.Level)y+=.001f;float r=shape.R(y)-.0004f;
            const int N=24;var v=new Vector3[N+1];var n=new Vector3[N+1];var uv=new Vector2[N+1];var t=new int[N*3];
            v[0]=new Vector3(shape.K.Axis,y,0);uv[0]=new Vector2(.5f,.5f);n[0]=Vector3.up;
            for(int i=0;i<N;i++){float a=i*Mathf.PI*2/N;v[i+1]=new Vector3(shape.K.Axis+Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);n[i+1]=Vector3.up;uv[i+1]=uv[0];t[i*3]=0;t[i*3+1]=1+(i+1)%N;t[i*3+2]=1+i;}
            var mesh=new Mesh{name=name+" dregs",vertices=v,normals=n,uv=uv,triangles=t};mesh.RecalculateBounds();mesh.UploadMeshData(true);assets.Add(mesh);return mesh;
        }
        public void Dispose(){foreach(var asset in assets)if(asset)Object.Destroy(asset);assets.Clear();poured.Clear();}
    }
}
