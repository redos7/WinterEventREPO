using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Reads the project's embedded static glTF subset, preserving shared mesh instances.
    internal sealed class VenueModel : IDisposable
    {
        public readonly GameObject Root;
        public readonly List<Transform> Tables = new List<Transform>();
        public readonly Transform[] Seats = new Transform[30];
        public readonly Dictionary<Collider,int> SeatHits = new Dictionary<Collider,int>();
        public readonly List<Transform> Gifts = new List<Transform>();
        public readonly List<Light> TableLights = new List<Light>();
        public readonly List<MeshRenderer> AudienceStars = new List<MeshRenderer>();
        public Light StageLight;
        public Vector3 Exit, Mic, Telescope;
        public Vector3[] PostClues, SealButtons, Arrivals, RailStations;
        public Vector3[] FestivalStations;
        public Rect WalkBounds;
        public Vector3[] ExpressPath;
        public int ExpressSouthIndex;
        public readonly MeshRenderer[] FestivalStars = new MeshRenderer[3];
        public Light BeaconLight;
        public CourtyardSnow Snow;
        public VenuePracticalLights Practicals;
        readonly VenueSky sky;
        public Vector3 Firepit;
        public MeshRenderer ToastingFork;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly JObject doc;
        readonly byte[] bin;
        readonly Material[] materials;
        readonly Mesh[] meshes;
        readonly Material[][] palettes;
        public VenueModel(GameObject root)
        {
            Root = root;sky=new VenueSky(root.transform.position);
            using var stream = typeof(VenueModel).Assembly.GetManifestResourceStream("StarlightCabaret.glb");
            using var input = new BinaryReader(stream);
            if (input.ReadUInt32() != 0x46546C67 || input.ReadUInt32() != 2 || input.ReadUInt32() != stream.Length)
                throw new InvalidDataException("Invalid cabaret model header");
            int length = input.ReadInt32();
            if (input.ReadUInt32() != 0x4E4F534A) throw new InvalidDataException("Missing glTF JSON");
            doc = JObject.Parse(Encoding.UTF8.GetString(input.ReadBytes(length)));
            length = input.ReadInt32();
            if (input.ReadUInt32() != 0x004E4942) throw new InvalidDataException("Missing glTF buffer");
            bin = input.ReadBytes(length);
            try
            {
                materials = CreateMaterials();
                meshes = new Mesh[doc["meshes"].Count()];
                palettes = new Material[meshes.Length][];
                for (int i = 0; i < meshes.Length; i++) ReadMesh(i);
                BuildRoom();
                sky.Bind(Root.transform);
                Practicals=new VenuePracticalLights(Root,materials);
            }
            catch { Dispose(); throw; }
        }
        static Vector3 V(JToken a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
        static Vector3 FromGltf(Vector3 v) => new Vector3(v.x, v.y, -v.z);
        static Color Rgb(JToken a) => new Color((float)a[0], (float)a[1], (float)a[2]);
        Material[] CreateMaterials()
        {
            var shader = GraphicsSettings.currentRenderPipeline ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (!shader || !shader.isSupported)
            {
                var candidate = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m && m.shader && m.shader.isSupported && (m.HasProperty("_BaseColor") || m.HasProperty("_Color")) && m.renderQueue < 2501);
                if (!candidate) throw new InvalidOperationException("No supported opaque game shader available");
                shader = candidate.shader;
            }
            var textures=doc["images"].Select(image =>
            {
                var view=doc["bufferViews"][(int)image["bufferView"]];
                var bytes=new byte[(int)view["byteLength"]];
                Buffer.BlockCopy(bin,(int)view["byteOffset"],bytes,0,bytes.Length);
                var tex=new Texture2D(2,2,TextureFormat.RGB24,true){name=(string)image["name"],wrapMode=TextureWrapMode.Repeat};
                owned.Add(tex);if(!ImageConversion.LoadImage(tex,bytes,false))throw new InvalidDataException("Unreadable surface texture");
                return tex;
            }).ToArray();
            return doc["materials"].Select(m =>
            {
                string name=(string)m["name"];
                var selected=shader;
                bool unlitSurface=name=="Midwinter sky" || name=="Lunar surface" || name.StartsWith("Stellar ") || name.StartsWith("Sky ") || name.EndsWith(" radiance");
                if(unlitSurface)
                {
                    var candidates=GraphicsSettings.currentRenderPipeline
                        ?new[]{"Universal Render Pipeline/Unlit","Unlit/Texture"}
                        :new[]{"Unlit/Texture","Universal Render Pipeline/Unlit"};
                    if(name=="Lunar surface" || name.StartsWith("Stellar ") || name=="Midwinter sky")candidates=GraphicsSettings.currentRenderPipeline?new[]{"Universal Render Pipeline/Unlit","Sprites/Default"}:new[]{"Sprites/Default","Unlit/Texture"};
                    if(name.StartsWith("Sky "))candidates=new[]{"Unlit/Transparent","Sprites/Default","Universal Render Pipeline/Unlit"};
                    foreach(string candidate in candidates)
                    {
                        var unlit=Shader.Find(candidate);
                        if(unlit && unlit.isSupported){selected=unlit;break;}
                    }
                }
                var mat = new Material(selected) { name = (string)m["name"], enableInstancing = true };
                owned.Add(mat);
                if(name=="Lunar surface"){mat.SetOverrideTag("RenderType","Opaque");mat.renderQueue=2000;if(mat.HasProperty("_ZWrite"))mat.SetInt("_ZWrite",1);}
                var p = m["pbrMetallicRoughness"]; var linear = Rgb(p["baseColorFactor"]); var albedo = linear.gamma;
                if(p["baseColorTexture"]!=null)
                {
                    var texture=textures[(int)p["baseColorTexture"]["index"]];
                    if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",texture);
                    if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",texture);
                    if(unlitSurface && selected==shader && mat.HasProperty("_EmissionMap"))
                        mat.SetTexture("_EmissionMap",texture);
                }
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", albedo);
                if ((string)m["alphaMode"]=="BLEND")
                {
                    albedo.a=(float)p["baseColorFactor"][3];
                    if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",albedo);
                    if(mat.HasProperty("_Color"))mat.SetColor("_Color",albedo);
                    if(mat.HasProperty("_Mode"))mat.SetFloat("_Mode",3);
                    if(mat.HasProperty("_Surface"))mat.SetFloat("_Surface",1);
                    mat.SetOverrideTag("RenderType","Transparent");
                    mat.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);mat.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite",0);mat.EnableKeyword("_ALPHABLEND_ON");mat.renderQueue=name=="Sky aurora"?2800:name=="Sky cirrus"?2801:3000;
                }
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", (float)p["metallicFactor"]);
                float smoothness=1f-(float)p["roughnessFactor"];
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smoothness);
                if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smoothness);
                if (mat.HasProperty("_EmissionColor"))
                {
                    float intensity = (float?)m["extensions"]?["KHR_materials_emissive_strength"]?["emissiveStrength"] ?? 0;
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", unlitSurface?Color.white:linear * intensity);
                }
                // Camera-centred layers have overlapping bounds. Give each a fixed draw order
                // ahead of the room geometry so the panorama cannot overpaint the stars.
                if((name=="Midwinter sky" || name.StartsWith("Stellar ") || name=="Lunar surface") && mat.HasProperty("_Cull"))mat.SetInt("_Cull",0);
                if(name=="Midwinter sky")mat.renderQueue=1000;
                else if(name.StartsWith("Stellar "))mat.renderQueue=1001;
                else if(name=="Lunar surface")mat.renderQueue=1002;
                else if(name=="Sky aurora")mat.renderQueue=1003;
                else if(name=="Sky cirrus")mat.renderQueue=1004;
                return mat;
            }).ToArray();
        }
        (int start,int count,int stride) Access(int index, int requestedStride)
        {
            var a=doc["accessors"][index]; var view=doc["bufferViews"][(int)a["bufferView"]];
            return ((int?)view["byteOffset"] ?? 0, (int)a["count"], (int?)view["byteStride"] ?? requestedStride);
        }
        Vector3[] Vectors(int accessor)
        {
            var (start,count,stride)=Access(accessor,12);
            var a = new Vector3[count];
            for (int i=0;i<count;i++,start+=stride)
                a[i]=new Vector3(BitConverter.ToSingle(bin,start),BitConverter.ToSingle(bin,start+4),-BitConverter.ToSingle(bin,start+8));
            return a;
        }
        void ReadMesh(int i)
        {
            var source=doc["meshes"][i];var prim=source["primitives"];
            var mesh=new Mesh {name=(string)source["name"]};owned.Add(mesh);
            var verts=Vectors((int)prim[0]["attributes"]["POSITION"]);
            if (verts.Length>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=verts;mesh.normals=Vectors((int)prim[0]["attributes"]["NORMAL"]);
            var (uvStart,uvCount,uvStride)=Access((int)prim[0]["attributes"]["TEXCOORD_0"],8);
            var uv=new Vector2[uvCount];
            for(int k=0;k<uvCount;k++,uvStart+=uvStride)uv[k]=new Vector2(BitConverter.ToSingle(bin,uvStart),1f-BitConverter.ToSingle(bin,uvStart+4));
            mesh.uv=uv;
            mesh.subMeshCount=prim.Count();var palette=new List<Material>();
            for(int j=0;j<mesh.subMeshCount;j++)
            {
                var item=prim[j];int a=(int)item["indices"];
                bool wide=(int)doc["accessors"][a]["componentType"]==5125;
                var (p,n,stride)=Access(a,wide?4:2); var idx=new int[n];
                for(int k=0;k<n;k++,p+=stride) idx[k]=wide?BitConverter.ToInt32(bin,p):BitConverter.ToUInt16(bin,p);
                // Reflecting Z changes winding. Reverse each face to match the reflected outward normal.
                for(int k=0;k<n;k+=3) (idx[k+1],idx[k+2])=(idx[k+2],idx[k+1]);
                // The stock game can substitute an opaque shader for a missing transparent variant.
                // Conservatory glazing is represented by its frames and etched frost in Unity.
                if((string)doc["materials"][(int)item["material"]]["name"]=="WindowGlass")idx=Array.Empty<int>();
                mesh.SetTriangles(idx,j,false);palette.Add(materials[(int)item["material"]]);
            }
            mesh.RecalculateBounds();meshes[i]=mesh;palettes[i]=palette.ToArray();
        }
        GameObject Child(string name)
        {
            var go=new GameObject(name);go.transform.SetParent(Root.transform,false);return go;
        }
        void BuildRoom()
        {
            var extra=doc["scenes"][0]["extras"];Exit=V(extra["exit"]);Mic=V(extra["microphone"]);
            Firepit=V(extra["firepit"]);
            Telescope=V(extra["telescope"]);
            RailStations=extra["railStations"].Select(V).ToArray();
            PostClues=extra["postClues"].Select(V).ToArray();
            SealButtons=extra["sealButtons"].Select(V).ToArray();
            Arrivals=extra["arrivalSlots"].Select(V).ToArray();
            FestivalStations=extra["festivalStations"].Select(V).ToArray();
            ExpressPath=extra["expressPath"].Select(V).ToArray();
            ExpressSouthIndex=(int)extra["expressSouthIndex"];
            var bounds=extra["accessibleBounds"];
            WalkBounds=Rect.MinMaxRect((float)bounds[0],(float)bounds[1],(float)bounds[2],(float)bounds[3]);
            // Supply a local night bounce for the cabaret meshes.
            var nightProbe=new SphericalHarmonicsL2();
            nightProbe.AddAmbientLight(new Color(.29f,.28f,.32f));
            var nightBounce=new MaterialPropertyBlock();
            nightBounce.CopySHCoefficientArraysFrom(new[]{nightProbe});
            var fill=Child("Moonlit room fill").AddComponent<Light>();
            fill.type=LightType.Directional;fill.color=new Color(.79f,.84f,1f);fill.intensity=.48f;
            fill.transform.localRotation=Quaternion.Euler(48,-32,0);fill.shadows=LightShadows.None;
            var lightDefs=doc["extensions"]["KHR_lights_punctual"]["lights"];
            foreach(var n in doc["nodes"])
            {
                string name=(string)n["name"];var go=Child(name);
                go.transform.localPosition=FromGltf(V(n["translation"]));
                if (n["mesh"]!=null)
                {
                    int i=(int)n["mesh"];var q=n["rotation"];go.transform.localRotation=new Quaternion(-(float)q[0],-(float)q[1],(float)q[2],(float)q[3]);
                    go.AddComponent<MeshFilter>().sharedMesh=meshes[i];
                    if(name.StartsWith("Walk ramp ",StringComparison.Ordinal))
                    {
                        go.AddComponent<MeshCollider>().sharedMesh=meshes[i];continue;
                    }
                    var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=palettes[i];
                    renderer.lightProbeUsage=LightProbeUsage.CustomProvided;
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    renderer.SetPropertyBlock(nightBounce);
                    if(name=="Lunar mare" || name=="Moon and aurora sky" || palettes[i].Any(m=>m.renderQueue>=2800))renderer.shadowCastingMode=ShadowCastingMode.Off;
                    if(name==(string)extra["stageMesh"] || name=="Frostline road deck")go.AddComponent<MeshCollider>().sharedMesh=meshes[i];
                    if(name.StartsWith("Audience star ",StringComparison.Ordinal))AudienceStars.Add(renderer);
                    if(name=="Toasting fork")ToastingFork=renderer;
                    if(name.StartsWith("Festival light ",StringComparison.Ordinal))
                        FestivalStars[int.Parse(name.Substring("Festival light ".Length))]=renderer;
                    if(name.StartsWith("Seat ",StringComparison.Ordinal))
                        Seats[int.Parse(name.Substring(5))-1]=go.transform;
                    if(name.StartsWith("Table ",StringComparison.Ordinal))Tables.Add(go.transform);
                    if(name.StartsWith("Parcel ",StringComparison.Ordinal))Gifts.Add(go.transform);
                }
                else
                {
                    var d=lightDefs[(int)n["extensions"]["KHR_lights_punctual"]["light"]];
                    var lamp=go.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=Rgb(d["color"]);lamp.range=(float)d["range"];
                    lamp.intensity=Mathf.Sqrt((float)d["intensity"])*.30f;lamp.shadows=LightShadows.None;
                    if(name.StartsWith("Moon shaft ",StringComparison.Ordinal))
                    {
                        var q=n["rotation"];
                        go.transform.localRotation=new Quaternion(-(float)q[0],-(float)q[1],(float)q[2],(float)q[3]);
                        lamp.type=LightType.Spot;
                        lamp.spotAngle=2*Mathf.Rad2Deg*(float)d["spot"]["outerConeAngle"];
                        lamp.innerSpotAngle=2*Mathf.Rad2Deg*(float)d["spot"]["innerConeAngle"];
                        lamp.shadows=LightShadows.Soft;lamp.shadowStrength=.82f;
                    }
                    if(name.StartsWith("Table glow ",StringComparison.Ordinal))TableLights.Add(lamp);
                    if(name=="Festival beacon glow")BeaconLight=lamp;
                    if (name.StartsWith("Show |")) {StageLight=lamp;lamp.type=LightType.Spot;lamp.spotAngle=72f;lamp.innerSpotAngle=39f;lamp.range=6;lamp.intensity=5.3f;go.transform.localRotation=Quaternion.Euler(90,0,0);lamp.shadows=LightShadows.Soft;lamp.shadowStrength=.65f;}
                }
            }
            var snow=Child("Courtyard snowfall");
            var flakes=new Mesh{name="Snow flurries"};owned.Add(flakes);
            Snow=new CourtyardSnow(flakes);
            snow.AddComponent<MeshFilter>().sharedMesh=flakes;
            var weather=snow.AddComponent<MeshRenderer>();
            weather.sharedMaterial=materials.First(m=>m.name=="Fresh snow");
            weather.lightProbeUsage=LightProbeUsage.CustomProvided;
            weather.reflectionProbeUsage=ReflectionProbeUsage.Off;
            weather.SetPropertyBlock(nightBounce);
            weather.shadowCastingMode=ShadowCastingMode.Off;weather.receiveShadows=false;
            if(Seats.Any(t=>!t))throw new InvalidDataException("Missing cabaret chair");
            foreach(var g in extra["colliders"])
            {
                var o=Child((string)g["name"]+" collision");o.transform.localPosition=V(g["center"]);
                o.transform.localRotation=Quaternion.Euler(0,(float)g["yaw"],0);var collider=o.AddComponent<BoxCollider>();collider.size=V(g["size"]);
                string label=(string)g["name"];
                if(label.StartsWith("Seat ",StringComparison.Ordinal))
                    SeatHits.Add(collider,int.Parse(label.Substring(5))-1);
                else if(label=="Chair back")
                    SeatHits.Add(collider,Array.IndexOf(Seats,Seats.OrderBy(t=>(t.localPosition-o.transform.localPosition).sqrMagnitude).First()));
            }
            if(Tables.Count!=(int)extra["tables"] || Arrivals.Length!=(int)extra["seats"] || AudienceStars.Count!=Tables.Count || TableLights.Count!=Tables.Count || Gifts.Count!=4 || !StageLight || !BeaconLight || !ToastingFork || FestivalStations.Length!=3 || FestivalStars.Any(r=>!r))throw new InvalidDataException("Incomplete cabaret");
        }
        public void RefreshVisibility(Transform controller, Camera camera) => sky.RefreshVisibility(controller, camera);

        public void SetVisible(bool visible)
        {
            sky.Enable(visible);
            foreach(var r in Root.GetComponentsInChildren<Renderer>())r.enabled=visible;
            foreach(var l in Root.GetComponentsInChildren<Light>())l.enabled=visible;
        }
        public void Dispose()
        {
            sky.Enable(false);
            if(Root)UnityEngine.Object.Destroy(Root);
            foreach(var o in owned) if(o)UnityEngine.Object.Destroy(o);
            owned.Clear();
        }
    }
}
