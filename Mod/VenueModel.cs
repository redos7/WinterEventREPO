using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        // The hall's thirty chairs, then whatever there is to sit on out of doors (benches, the logs by the fire).
        public Transform[] Seats = new Transform[30];
        public const int Chairs = 30;
        // The map's lamps that stand out on the snow, lit at NightLevels.LampsOutdoors (the rest at NightLevels.Lamps).
        static readonly string[] OutdoorLamps = {"Garden lantern","Frostline marker","NOEL EXPRESS lantern","Snow shed oil lamp"};
        public readonly Dictionary<Collider,int> SeatHits = new Dictionary<Collider,int>();
        // A bench is one thing to look at and two places to sit: the one nearer to where one looks is offered.
        public readonly Dictionary<Collider,int[]> SeatSets = new Dictionary<Collider,int[]>();
        public readonly Dictionary<int,string> SeatKinds = new Dictionary<int,string>();
        /// (2.30) The hall's third chairs (seats after those out of doors): seat index -> the number a guest reads (31-36).
        public readonly Dictionary<int,int> ThirdChairNumber = new Dictionary<int,int>();
        readonly List<GameObject> thirdChairs = new List<GameObject>();
        bool thirdChairsShown = true;
        /// (2.30) A seated body's pose: the seat's surface as measured from the meshes (the hall's chair 0.455 m over its mark
        /// on the floor; out of doors a seat's mark is half a metre under the nominal height export_map.py gives, the
        /// bench measures 0.465 of its 0.47 and the log about 0.56 of its 0.56), how far forward of the mark the body's
        /// middle sits (clear of the chair's backrest, 0.42 m deep cushion; the bench's slats; a log has no back), and the
        /// way the seat faces.
        public bool SeatPose(int seat,out Vector3 at,out Quaternion facing,out float surface)
        {
            at=default;facing=default;surface=0;
            if(seat<0||seat>=Seats.Length||!Seats[seat])return false;
            var t=Seats[seat];string kind=SeatKinds.TryGetValue(seat,out var k)?k:"Chair";
            facing=Quaternion.LookRotation(-t.forward,Vector3.up);
            float forward=kind=="Bench"||kind=="BarBench"?.06f:kind=="LogSeat"||kind=="BarStool"?0f:kind=="BarChair"?.04f:.12f;
            surface=t.position.y+(kind=="Bench"?.495f:kind=="LogSeat"?.5f:.455f);
            at=t.position+facing*Vector3.forward*forward;return true;
        }
        /// Seats the hall's chairs: the thirty of the GLB and the third chairs.
        public bool HallChair(int seat)=>seat<Chairs||ThirdChairNumber.ContainsKey(seat);
        /// The third chairs stand only where the world has them too (an Event Server before 2.30 does not: neither
        /// drawn nor solid there, or the client would bump into a chair the world walks through).
        public void ShowThirdChairs(bool shown)
        {
            if(shown==thirdChairsShown)return;thirdChairsShown=shown;
            foreach(var o in thirdChairs)if(o)o.SetActive(shown);
        }
        /// (2.34.46) The courtyard fire's logs and their boxes, and the two old ones an earlier server still has (CourtFire).
        internal readonly List<GameObject> CourtNew = new List<GameObject>(), CourtOld = new List<GameObject>();
        /// The snow tunnel (SnowTunnel) with its boxes, and the shed, handrails and lanterns that a world without `snow_tunnel` still has there.
        internal readonly List<GameObject> TunnelNew = new List<GameObject>(), TunnelOld = new List<GameObject>();
        internal bool? TunnelShown { get; private set; } int tunnelParts;
        internal void ShowTunnel(bool shown)
        {
            // (the grounds are built in steps: what joined the lists since the last look is set too)
            int parts=TunnelNew.Count+TunnelOld.Count;if(TunnelShown==shown&&parts==tunnelParts)return;TunnelShown=shown;tunnelParts=parts;
            foreach(var o in TunnelNew)if(o)o.SetActive(shown);
            foreach(var o in TunnelOld)if(o)o.SetActive(!shown);
        }
        internal readonly List<(int index,Vector3 at,float face)> CourtSeats = new List<(int,Vector3,float)>();
        /// Where the little pile of firewood stands (x, -, z) and its turn.
        internal Vector4? CourtWood { get; private set; }
        /// Cups before the third chairs, after the thirty of the GLB (CabaretDrinks).
        internal Vector3[] ThirdCups { get; private set; } = Array.Empty<Vector3>();
        internal bool CourtSeat(int seat)=>CourtSeats.Any(s=>s.index==seat);
        internal void ShowCourtLogs(bool shown)
        {
            foreach(var o in CourtNew)if(o&&o.activeSelf!=shown)o.SetActive(shown);
            foreach(var o in CourtOld)if(o&&o.activeSelf==shown)o.SetActive(!shown);
        }
        // The market stall: where one stands at its counter, and the hut itself (both in the venue's own measure).
        internal JArray SnowSurface { get; private set; }
        public Vector3? Stall;public Vector3 StallHut;
        // Ice, as the server has it (Server/export_map.py writes one list for both): outlines seen from above, at a height.
        readonly List<(Vector2[] outline,float low,float high)> ice = new List<(Vector2[],float,float)>();
        public bool Icy(Vector3 world)
        {
            if(ice.Count==0||!Root)return false;var p=Root.transform.InverseTransformPoint(world);
            foreach(var sheet in ice)
            {
                if(p.y<sheet.low||p.y>sheet.high)continue;var o=sheet.outline;bool inside=false;
                for(int k=0,n=o.Length;k<n;k++){var a=o[k];var b=o[(k+1)%n];if((a.y>p.z)!=(b.y>p.z)&&p.x<a.x+(p.z-a.y)/(b.y-a.y)*(b.x-a.x))inside=!inside;}
                if(inside)return true;
            }
            return false;
        }
        // Snow one can pack a snowball on, as the server has it: rectangles seen from above, each with the height of its top,
        // and over them the snow meshes registered by Grounds and Places.
        readonly List<(Vector2 min,Vector2 max,float top)> snow = new List<(Vector2,Vector2,float)>();
        public bool Snowy(Vector3 feet) => SnowContact(feet + .2f * Vector3.up, .2f, null);

        // Match snow_step. The tolerance belongs to the distance between
        // the ball and its support, never between a board and buried snow.
        internal bool SnowContact(Vector3 centre, float radius, Transform ball)
        {
            if (!Root || snow.Count == 0 || !NativeProps.BallSupport(ball, centre, radius, out var hit)) return false;
            bool drift = Grounds.IsSnowSurface(hit.collider);
            if (hit.normal.y <= 0 || Mathf.Abs(centre.y - hit.point.y - radius) >= (drift ? .2f : .14f)) return false;
            var p = Root.transform.InverseTransformPoint(hit.point);
            foreach (var field in snow)
            {
                if (p.x < field.min.x || p.x > field.max.x || p.z < field.min.y || p.z > field.max.y) continue;
                if (!drift && (hit.collider.attachedRigidbody || Mathf.Abs(p.y - field.top) >= .001f || SnowPrints.OnPaving(p))) continue;
                return !Icy(hit.point) && !(SnowPrints.Instance && SnowPrints.Instance.Covered(hit.point));
            }
            return false;
        }
        internal bool SnowAt(Vector3 feet, bool packing)
        {
            if(!packing)return Snowy(feet);
            if(snow.Count==0||!Root)return false;var p=Root.transform.InverseTransformPoint(feet);
            foreach(var field in snow)
                if(p.x>=field.min.x&&p.x<=field.max.x&&p.z>=field.min.y&&p.z<=field.max.y
                   &&(Mathf.Abs(p.y-field.top)<.14f||Grounds.OnDrift(feet)))return !Icy(feet);
            return false;
        }
        // The estate's snowmen as one solid block each: what a server from before 2.17 has them as. A server that builds
        // them of lumps of snow has no such blocks, and then neither has the prediction.
        readonly List<BoxCollider> snowmenAsBlocks = new List<BoxCollider>();bool snowmenBuilt;
        public void SnowmenStandBuilt(bool built){if(built==snowmenBuilt)return;snowmenBuilt=built;foreach(var box in snowmenAsBlocks)if(box)box.enabled=!built;}
        public Vector3[,] GiftPlaces { get; private set; }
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
        public VenuePracticalLights Practicals;
        readonly VenueSky sky;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        StaticGltf model;
        JObject doc => model.Document;
        Material[] materials;
        // Every paint of the estate, also one that none of its parts wears any more (the creek wears a frosted copy of
        // the pond's ice): the grounds paint with these (Grounds.Bind).
        internal IReadOnlyList<Material> Paints => materials;
        internal List<UnityEngine.Object> Owned => owned;
        Mesh[] meshes;
        Material fireSurface, wickSurface;
        Material[][] palettes;
        VenueModel(GameObject root)
        {
            Root = root;sky=new VenueSky(root.transform.position);
        }
        /// (2.34.19) The venue in steps (HallStaging): the model is parsed on a worker thread, then each texture, mesh and
        /// part of the room is one step. made gets the finished venue; on a failure it is disposed and the error goes on.
        internal static System.Collections.IEnumerator Build(GameObject root, Action<VenueModel> made)
        {
            var venue = new VenueModel(root); bool done = false;
            try { yield return venue.Construct(); done = true; }
            finally { if (!done) venue.Dispose(); }
            made(venue);
        }
        System.Collections.IEnumerator Construct()
        {
                yield return StaticGltf.Prefetch("StarlightCabaret.glb");
                model = new StaticGltf("StarlightCabaret.glb");
                yield return LoadTextures();
                // (without a graphics device nothing is painted ahead: the headless checks bring materials of their own)
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) yield return MakeMaterials();
                materials = CreateMaterials();
                meshes = new Mesh[doc["meshes"].Count()];
                palettes = new Material[meshes.Length][];
                var finishes = new HallFinishes(owned);
                var parlours = new ParlourFinishes(owned);
                for (int i = 0; i < meshes.Length; i++)
                {
                    meshes[i] = new Mesh();
                    owned.Add(meshes[i]);
                    bool hallWindows = (string)doc["meshes"][i]["name"] == HallFinishes.Glass;
                    model.FillMesh(meshes[i], i, false, hallWindows ? null : "WindowGlass");
                    palettes[i] = doc["meshes"][i]["primitives"].Select(p => materials[(int)p["material"]]).ToArray();
                    yield return null;
                    palettes[i] = finishes.Apply(meshes[i], palettes[i]);
                    parlours.Shell(meshes[i], palettes[i]);
                    if (palettes[i].Length == 1 && (palettes[i][0] == fireSurface || palettes[i][0] == wickSurface))
                        FlameSurface.ShapeVenueFlame(meshes[i], palettes[i][0] == wickSurface);
                    yield return null;
                }
                yield return BuildRoom();
                Practicals=new VenuePracticalLights(Root, materials, fireSurface);
        }
        static Vector3 V(JToken a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
        static Vector3 FromGltf(Vector3 v) => new Vector3(v.x, v.y, -v.z);
        static Color Rgb(JToken a) => new Color((float)a[0], (float)a[1], (float)a[2]);
        // (2.34.19) The surface textures, one a step (HallStaging); CreateMaterials then paints with them.
        Texture2D[] loaded;
        System.Collections.IEnumerator LoadTextures()
        {
            var textures=loaded=new Texture2D[doc["images"].Count()];
            int at=0;
            foreach(var image in doc["images"])
            {
                var bytes=model.ImageBytes(image);
                var tex=new Texture2D(2,2,TextureFormat.RGB24,true){name=(string)image["name"],wrapMode=TextureWrapMode.Repeat};
                owned.Add(tex);if(!HallPictures.Load(tex,bytes,false))throw new InvalidDataException("Unreadable surface texture");
                textures[at++]=tex;
                yield return null;
            }
        }
        /// (Its name and signature are what the test harness and the deploy gate replace: keep them.)
        Material[] CreateMaterials()
        {
            if (painted == null) HallStaging.Complete(MakeMaterials());
            var made = painted; painted = null; return made;
        }
        Material[] painted;
        /// (2.34.40) a material a step
        System.Collections.IEnumerator MakeMaterials()
        {
            var shader = GraphicsSettings.currentRenderPipeline ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (!shader || !shader.isSupported)
            {
                var candidate = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m && m.shader && m.shader.isSupported && (m.HasProperty("_BaseColor") || m.HasProperty("_Color")) && m.renderQueue < 2501);
                if (!candidate) throw new InvalidOperationException("No supported opaque game shader available");
                shader = candidate.shader;
            }
            var textures=loaded;

            var made = new List<Material>();
            foreach (var each in doc["materials"]) { made.Add(One(each)); yield return null; }
            painted = made.ToArray();
            Material One(JToken m)
            {
                string name=(string)m["name"];
                if (name == "Fire radiance" || name == "Wick radiance")
                {
                    bool candle = name == "Wick radiance";
                    var surface = FlameSurface.CreateMaterial(candle, owned);
                    if (candle) wickSurface = surface; else fireSurface = surface;
                    if (surface) return surface;
                }
                var selected=shader;
                bool bulbSurface=VenuePracticalLights.IsAnimatedBulb(name);
                bool unlitSurface=name=="Midwinter sky" || name=="Lunar surface" || name.StartsWith("Stellar ") || name.StartsWith("Sky ") || name.EndsWith(" radiance");
                if(unlitSurface || bulbSurface)
                {
                    var candidates=GraphicsSettings.currentRenderPipeline
                        ?new[]{"Universal Render Pipeline/Unlit","Unlit/Texture"}
                        :new[]{"Unlit/Texture","Universal Render Pipeline/Unlit"};
                    if(name=="Lunar surface" || name.StartsWith("Stellar ") || name=="Midwinter sky")candidates=GraphicsSettings.currentRenderPipeline?new[]{"Universal Render Pipeline/Unlit","Sprites/Default"}:new[]{"Sprites/Default","Unlit/Texture"};
                    if(name.StartsWith("Sky "))candidates=new[]{"Unlit/Transparent","Sprites/Default","Universal Render Pipeline/Unlit"};
                    // A bulb's brightness has to read even with bloom and local lights disabled.
                    if(bulbSurface)candidates=GraphicsSettings.currentRenderPipeline
                        ?new[]{"Universal Render Pipeline/Unlit","Unlit/Color","Sprites/Default"}
                        :new[]{"Unlit/Color","Sprites/Default"};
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
                using(var high=typeof(VenueModel).Assembly.GetManifestResourceStream("SkyArt."+name+".png"))
                if(high!=null){using(var data=new MemoryStream()){high.CopyTo(data);var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name="High detail "+name,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4,ignoreMipmapLimit=true};owned.Add(tex);if(!HallPictures.Load(tex,data.ToArray(),false))throw new InvalidDataException("Invalid sky texture");if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);if(mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",tex);}}
                // The painted sky is turned down with the night (NightLevels); the moon and the stars are drawn over it.
                if(name=="Midwinter sky")albedo=new Color(albedo.r*NightLevels.Sky,albedo.g*NightLevels.Sky,albedo.b*NightLevels.Sky,albedo.a);
                // The plain, the drifts and the embankment: snow that the moon can make read as snow (NightLevels).
                if(name=="Ice blue")albedo=NightLevels.PackedSnow.gamma;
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
                // Ice that is meant as ice shines: the pond's swept middle and the arcade's crystals (the creek's ice is
                // given a frost-dulled copy in BuildRoom: only the pond is ice underfoot).
                if(name=="Deep glacial ice"||name=="Ice edge")smoothness=Mathf.Max(smoothness,.93f);
                // "Ice blue" is ice by name only. It is the colour of the plain, the drifts and the embankment, of the
                // icehouse's floor and walls and a plinth in the courtyard: snow, packed snow and stone. Glazed (.93, as it
                // was for anything with "ice" in its name) it made the fields shine like a rink. Where it is meant as ice
                // (the icehouse's crystals, the optical bench's mirrors) BuildRoom gives it a glazed copy.
                else if(name=="Ice blue")smoothness=.07f;
                // Hearthstone, the courtyard's paving, the station's floors: honed stone. Polished (.42), with the night
                // sky in the reflection probe, the hall's floor read as wet.
                else if(name=="TileA"||name=="TileB"||name=="TileC")smoothness=Mathf.Max(smoothness,.28f);
                // Snow is matte. The estate exported every snow surface at roughness 0.7, which the built-in shader turns
                // into a wet sheen under the moon: from the yard the fields read as glazed ice. Real snow scatters.
                else if(name.IndexOf("snow",StringComparison.OrdinalIgnoreCase)>=0||name=="Frost ridge"||name=="Frost tips"||name=="Frosted ballast"||name=="Vein of ice")smoothness=.04f;
                // The cedars and birches of the groves came from their generator at roughness 0.48: bark and snowy
                // boughs with the sheen of lacquer.
                else if(name=="Tripo painted cedar"||name=="Tripo painted birch")smoothness=.16f;
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",smoothness);
                if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",smoothness);
                if (mat.HasProperty("_EmissionColor"))
                {
                    float intensity = (float?)m["extensions"]?["KHR_materials_emissive_strength"]?["emissiveStrength"] ?? 0;
                    // The plain, the drifts and the embankment are snow, and snow out of the moon is still lit by the whole
                    // sky. Glazed, they had it from the reflection probe; matte, at the .012 the estate gave this paint as
                    // ice, the side of a bank away from the moon went black. A little more than the other snow's (Fresh
                    // snow .06), as this snow is darker.
                    if(name=="Ice blue")intensity=Mathf.Max(intensity,.08f);
                    // What only keeps a surface from going black is turned down with the night (NightLevels).
                    if(intensity<=NightLevels.GlowUpTo&&!unlitSurface&&!bulbSurface)intensity*=NightLevels.Glow;
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", unlitSurface?Color.white:linear * intensity);
                }
                if (name == "Ember skin" || name == "Charred firewood")
                {
                    bool wood = name == "Charred firewood";
                    var bed = FlameSurface.LoadTexture(wood ? "Char" : "Coals", owned, true);
                    foreach (var channel in new[] { "_MainTex", "_BaseMap", "_EmissionMap" })
                    {
                        if (!mat.HasProperty(channel)) continue;
                        mat.SetTexture(channel, bed);
                        mat.SetTextureScale(channel, new Vector2(5f, 5f));
                    }
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", wood ? new Color(.48f, .30f, .19f) : new Color(.9f, .61f, .40f));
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
            }
        }
        GameObject Child(string name)
        {
            var go=new GameObject(name);go.transform.SetParent(Root.transform,false);return go;
        }
        System.Collections.IEnumerator BuildRoom()
        {
            var extra=doc["scenes"][0]["extras"];Exit=V(extra["exit"]);Mic=V(extra["microphone"]);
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
            nightProbe.AddAmbientLight(NightLevels.SkyFill);
            var nightBounce=new MaterialPropertyBlock();
            nightBounce.CopySHCoefficientArraysFrom(new[]{nightProbe});
            var fill=Child("Moonlit room fill").AddComponent<Light>();
            fill.type=LightType.Directional;fill.color=new Color(.79f,.84f,1f);fill.intensity=.075f;
            fill.transform.localRotation=Quaternion.LookRotation(-VenueSky.MoonDirection);fill.shadows=LightShadows.Soft;fill.shadowStrength=.65f;
            var reflection=Child("Moon and sky reflections").AddComponent<ReflectionProbe>();
            reflection.transform.localPosition=new Vector3(0,15,-30);reflection.mode=ReflectionProbeMode.Realtime;reflection.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
            reflection.timeSlicingMode=ReflectionProbeTimeSlicingMode.IndividualFaces;reflection.resolution=256;reflection.size=new Vector3(350,100,350);reflection.intensity=NightLevels.Reflections;reflection.boxProjection=false;reflection.nearClipPlane=.1f;reflection.farClipPlane=VenueSky.ViewDistance;
            var lightDefs=doc["extensions"]["KHR_lights_punctual"]["lights"];
            // Ice blue where it is meant as ice (the icehouse's crystals and glacier ceiling, the optical bench's mirrors)
            // keeps its glaze; the creek's ice is dulled by frost and snow (only the pond is ice one slides on), a little
            // paler than the pond's, so that the creek still shows as a frozen stream under the snow.
            Material Named(string wanted)=>materials.FirstOrDefault(x=>x&&x.name==wanted);
            Material Copy(Material from,string called,float smooth)
            {
                if(!from)return null;var copy=new Material(from){name=called};owned.Add(copy);
                if(copy.HasProperty("_Glossiness"))copy.SetFloat("_Glossiness",smooth);if(copy.HasProperty("_Smoothness"))copy.SetFloat("_Smoothness",smooth);
                return copy;
            }
            Material iceBlue=Named("Ice blue"),glazed=Copy(iceBlue,"Ice blue glaze",.93f),creekIce=Named("Deep glacial ice"),frosted=Copy(creekIce,"Frosted creek ice",.12f);
            // The packed snow was made lighter (NightLevels.PackedSnow); where this paint is not snow out on the grounds
            // (the glazed ice, the station's walls, the courtyard's plinth) it keeps the map's colour.
            Material stone=Copy(iceBlue,"Ice blue stone",.07f);var mapIce=iceBlue?iceBlue.color:Color.white;
            var mapIceFactor=doc["materials"].FirstOrDefault(m=>(string)m["name"]=="Ice blue")?["pbrMetallicRoughness"]?["baseColorFactor"];
            if(mapIceFactor!=null)mapIce=Rgb(mapIceFactor).gamma;
            foreach(var keep in new[]{glazed,stone})if(keep){if(keep.HasProperty("_Color"))keep.SetColor("_Color",mapIce);if(keep.HasProperty("_BaseColor"))keep.SetColor("_BaseColor",mapIce);}
            if(frosted)
            {
                var dull=Color.Lerp(creekIce.color,iceBlue?iceBlue.color:mapIce,.68f);
                if(frosted.HasProperty("_Color"))frosted.SetColor("_Color",dull);if(frosted.HasProperty("_BaseColor"))frosted.SetColor("_BaseColor",dull);
            }
            Material[] Paints(string node,Material[] palette)
            {
                if(glazed&&(node=="35 | Moonlight icehouse"||node.StartsWith("Prism mirror ",StringComparison.Ordinal)))return palette.Select(x=>x==iceBlue?glazed:x).ToArray();
                if(frosted&&node=="Glasswater creek and moraine")return palette.Select(x=>x==creekIce?frosted:x).ToArray();
                if(stone&&node=="31 | Winterglass station walls")return palette.Select(x=>x==iceBlue?stone:x).ToArray();
                // Match the packed snow that sweeps over the paving. Keep
                // the plinth stone where the export used the same blue.
                if(stone&&iceBlue&&node=="18 | Snow court and lantern walks")
                    return palette.Select(x=>x==iceBlue?stone:x.name=="Fresh snow"?iceBlue:x).ToArray();
                return palette;
            }
            JObject beyond;
            using(var more=typeof(VenueModel).Assembly.GetManifestResourceStream("VenueExtras.json"))
            using(var reader=new StreamReader(more)) beyond=JObject.Parse(reader.ReadToEnd());
            // Open the campfire trail before Grounds cooks the same mesh for collision.
            if(beyond["railCut"] is JObject crossing)
            {
                var trestle=meshes[(int)crossing["mesh"]];
                int slot=(int)crossing["slot"];
                var indices=new List<int>(trestle.GetTriangles(slot));
                indices.RemoveRange((int)crossing["start"],(int)crossing["count"]);
                trestle.SetTriangles(indices,slot,false);
            }
            // The handrails that stood where the snow tunnel's walls are now leave the mesh, drawn and solid; a copy to look at stays for an older world.
            Mesh oldRails=null;Material[] oldRailPaints=null;int railMesh=-1;
            if(beyond["tunnelRails"] is JArray walled&&walled.Count>0){railMesh=(int)walled[0]["mesh"];oldRails=SnowTunnel.TakeRails(meshes[railMesh],palettes[railMesh],walled,beyond["railCut"] as JObject,out oldRailPaints);owned.Add(oldRails);}
            foreach(var n in doc["nodes"])
            {
                yield return null;
                string name=(string)n["name"];
                if(name=="Toasting fork")continue; // Legacy fixed skewer. Purchased food now travels with its owner.
                // Grounds draws the same drift mesh the server collides with. The GLB's
                // earlier decorative mounds would cover players and the stair openings.
                if(name=="20 | Wind-carved snowbanks")continue;
                var go=Child(name);
                go.transform.localPosition=FromGltf(V(n["translation"]));
                if (n["mesh"]!=null)
                {
                    int i=(int)n["mesh"];var q=n["rotation"];go.transform.localRotation=new Quaternion(-(float)q[0],-(float)q[1],(float)q[2],(float)q[3]);
                    // Fit both copies of each seam before cooking the deck collider.
                    if(name=="Frostline road deck" && beyond["deck"] is JArray edits)
                    {
                        var points=meshes[i].vertices;
                        foreach(var edit in edits)points[(int)edit[0]]=V(edit[1]);
                        meshes[i].vertices=points;
                        meshes[i].RecalculateNormals();
                    }
                    if(name=="35 | Moonlight icehouse")
                    {
                        var points=meshes[i].vertices;
                        ClockTower.FitCanopyTrim(points);
                        meshes[i].vertices=points;
                        meshes[i].RecalculateNormals();
                        meshes[i].RecalculateBounds();
                    }
                    if(name==CourtFire.OldYard)
                    {
                        var old=CourtFire.Cut(meshes[i],palettes[i],out var logPaints);
                        if(old)
                        {
                            owned.Add(old);var logs=Child(old.name);logs.AddComponent<MeshFilter>().sharedMesh=old;var drawn=logs.AddComponent<MeshRenderer>();
                            drawn.sharedMaterials=logPaints;drawn.lightProbeUsage=LightProbeUsage.CustomProvided;drawn.SetPropertyBlock(nightBounce);logs.SetActive(false);CourtOld.Add(logs);
                        }
                    }
                    go.AddComponent<MeshFilter>().sharedMesh=meshes[i];
                    if(name.StartsWith("Walk ramp ",StringComparison.Ordinal))
                    {
                        go.AddComponent<MeshCollider>().sharedMesh=meshes[i];continue;
                    }
                    var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=Paints(name,palettes[i]);
                    if(name==SnowTunnel.OldShed)TunnelOld.Add(go);
                    if(oldRails&&i==railMesh)
                    {
                        var bars=Child("Old rails by the snow shed");bars.AddComponent<MeshFilter>().sharedMesh=oldRails;var seen=bars.AddComponent<MeshRenderer>();seen.sharedMaterials=oldRailPaints;
                        seen.lightProbeUsage=LightProbeUsage.CustomProvided;seen.SetPropertyBlock(nightBounce);TunnelOld.Add(bars);
                    }
                    renderer.lightProbeUsage=LightProbeUsage.CustomProvided;
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
                    renderer.SetPropertyBlock(nightBounce);
                    if(name=="Lunar mare" || name=="Moon and aurora sky" || palettes[i].Any(m=>m.renderQueue>=2800))renderer.shadowCastingMode=ShadowCastingMode.Off;
                    if(name==(string)extra["stageMesh"] || name=="Frostline road deck")go.AddComponent<MeshCollider>().sharedMesh=meshes[i];
                    if(name.StartsWith("Audience star ",StringComparison.Ordinal))AudienceStars.Add(renderer);
                    if(name.StartsWith("Festival light ",StringComparison.Ordinal))
                        FestivalStars[int.Parse(name.Substring("Festival light ".Length))]=renderer;
                    if(name.StartsWith("Seat ",StringComparison.Ordinal))
                        Seats[int.Parse(name.Substring(5))-1]=go.transform;
                    if(name.StartsWith("Table ",StringComparison.Ordinal))Tables.Add(go.transform);
                    // Leave the stage lip and the neighbouring present clear, including the bows.
                    if(name=="Parcel 01")go.transform.localPosition+=new Vector3(.23f,0,.31f);
                    if(name.StartsWith("Parcel ",StringComparison.Ordinal))Gifts.Add(go.transform);
                }
                else
                {
                    var d=lightDefs[(int)n["extensions"]["KHR_lights_punctual"]["light"]];
                    var lamp=go.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=Rgb(d["color"]);lamp.range=(float)d["range"];
                    lamp.intensity=Mathf.Sqrt((float)d["intensity"])*.30f;lamp.shadows=LightShadows.None;
                    // The blue lamps low over the fields stood in for moonlight off the snow, those at the east casements for
                    // the moon through them; the rest are lamps, but for the two fires (NightLevels).
                    if(name.StartsWith("Blue snow return ",StringComparison.Ordinal))lamp.intensity*=NightLevels.SnowReturn;
                    else if(name.StartsWith("East casement",StringComparison.Ordinal))lamp.intensity*=NightLevels.Moonlight;
                    else if(OutdoorLamps.Any(o=>name.StartsWith(o,StringComparison.Ordinal)))lamp.intensity*=NightLevels.LampsOutdoors;
                    else if(!name.EndsWith(" fire",StringComparison.Ordinal))lamp.intensity*=NightLevels.Lamps;
                    if(name.StartsWith(SnowTunnel.OldLamp,StringComparison.Ordinal))TunnelOld.Add(go);
                    if(name.StartsWith("Moon shaft ",StringComparison.Ordinal))
                    {
                        var q=n["rotation"];
                        go.transform.localRotation=new Quaternion(-(float)q[0],-(float)q[1],(float)q[2],(float)q[3]);
                        lamp.type=LightType.Spot;lamp.intensity*=.45f;
                        lamp.spotAngle=2*Mathf.Rad2Deg*(float)d["spot"]["outerConeAngle"];
                        lamp.innerSpotAngle=2*Mathf.Rad2Deg*(float)d["spot"]["innerConeAngle"];
                        lamp.shadows=LightShadows.Soft;lamp.shadowStrength=.82f;
                    }
                    // Let the existing pair of dimmable washes reach the upper folds.
                    if(name.StartsWith("Curtain wash ",StringComparison.Ordinal))
                    {
                        lamp.color = new Color(1f, .34f, .17f);
                        lamp.range = 3.75f;
                        lamp.intensity *= 1.35f;
                    }
                    if(name.StartsWith("Table glow ",StringComparison.Ordinal)){lamp.color=new Color(1f,.58f,.27f);lamp.intensity=1.65f;lamp.range=2.35f;TableLights.Add(lamp);}
                    if(name=="Festival beacon glow")BeaconLight=lamp;
                    if (name.StartsWith("Show |")) {StageLight=lamp;lamp.type=LightType.Spot;lamp.spotAngle=72f;lamp.innerSpotAngle=39f;lamp.range=6;lamp.intensity=5.3f;go.transform.localRotation=Quaternion.Euler(90,0,0);lamp.shadows=LightShadows.Soft;lamp.shadowStrength=.65f;}
                }
            }
            for(int side=-1;side<=1;side+=2)for(int row=0;row<4;row++){
                var go=Child("Garland amber pool "+side+" "+row);go.transform.localPosition=new Vector3(side*6.9f,3.45f,-5.445f+row*3.63f);
                var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1f,.62f,.31f);light.intensity=.85f;light.range=2.9f;light.shadows=LightShadows.None;
            }
            if(Seats.Any(t=>!t))throw new InvalidDataException("Missing cabaret chair");
            if(beyond["cups"] is JArray cupsBeyond)ThirdCups=cupsBeyond.Select(V).ToArray();
            SetGiftPlaces();
            SnowSurface = (JArray)beyond["surface"];
            var replaced = new HashSet<string>(beyond["replaced"].Values<string>());
            foreach(var g in extra["colliders"])
            {
                yield return null;
                if(replaced.Contains((string)g["name"])) continue;
                if(beyond["gone"] is JArray gone&&gone.Any(t=>(string)t["name"]==(string)g["name"]&&(V(t["center"])-V(g["center"])).sqrMagnitude<.0001f)) continue;
                var o=Child((string)g["name"]+" collision");o.transform.localPosition=V(g["center"]);
                o.transform.localRotation=Quaternion.Euler(0,(float)g["yaw"],0);var collider=o.AddComponent<BoxCollider>();collider.size=V(g["size"]);
                string label=(string)g["name"];
                if(label.StartsWith("Seat ",StringComparison.Ordinal))
                    SeatHits.Add(collider,int.Parse(label.Substring(5))-1);
                else if(label=="Chair back")
                    SeatHits.Add(collider,Array.IndexOf(Seats,Seats.OrderBy(t=>(t.localPosition-o.transform.localPosition).sqrMagnitude).First()));
            }
            // What the server's map has beyond the GLB (Server/export_map.py writes both from one list): the plain
            // between the buildings, tree trunks, the wider box of the hall's tree. Without them the local motor
            // would walk where the server does not, and the two would pull against each other.
            {
                var solid=new List<(string label,BoxCollider box)>();
                foreach(var g in beyond["colliders"])
                {
                    string label=(string)g["name"];
                    if((bool?)g["resize"]==true)
                    {
                        // By place as well as by name: the ring of snow is four slabs of one name.
                        string known=label+" collision";var at=V(g["center"]);
                        foreach(Transform child in Root.transform)if(child.name==known&&(child.localPosition-at).sqrMagnitude<.0001f&&child.TryGetComponent(out BoxCollider box))box.size=V(g["size"]);
                        continue;
                    }
                    var o=Child(label+" collision");o.transform.localPosition=V(g["center"]);o.transform.localRotation=Quaternion.Euler(0,(float)g["yaw"],0);var added=o.AddComponent<BoxCollider>();added.size=V(g["size"]);solid.Add((label,added));if((string)g["unless"]=="snow")snowmenAsBlocks.Add(added);
                    if((string)g["unless"]=="court_logs"){o.SetActive(false);CourtOld.Add(o);}
                    if((string)g["unless"]=="snow_tunnel"){o.SetActive(false);TunnelOld.Add(o);}
                    if((string)g["needs"]=="snow_tunnel")TunnelNew.Add(o);
                    if((string)g["needs"]=="court_logs"){CourtNew.Add(o);if(label=="Grounds court firewood"){var c=V(g["center"]);CourtWood=new Vector4(c.x,0,c.z,(float)g["yaw"]);}}
                }
                if(beyond["stall"] is JObject stall){Stall=V(stall["counter"]);var stock=V(stall["stock"]);StallHut=new Vector3(stock.x,Stall.Value.y,stock.z);}
                if(beyond["snow"] is JArray fields)foreach(var field in fields)snow.Add((new Vector2((float)field["min"][0],(float)field["min"][1]),new Vector2((float)field["max"][0],(float)field["max"][1]),(float)field["top"]));
                if(beyond["ice"] is JArray sheets)foreach(var sheet in sheets)ice.Add((sheet["outline"].Select(q=>new Vector2((float)q[0],(float)q[1])).ToArray(),(float)sheet["level"][0],(float)sheet["level"][1]));
                // 2.25: the quest wing's own snow (the snowman's yard) and ice (the curling sheet), as the server adds them (Mod/Quest/wing.json).
                using(var wingStream=typeof(VenueModel).Assembly.GetManifestResourceStream("QuestWing.json"))if(wingStream!=null)using(var wingReader=new StreamReader(wingStream))
                {
                    var wing=JObject.Parse(wingReader.ReadToEnd());
                    if(wing["snow"] is JArray wingFields)foreach(var field in wingFields)snow.Add((new Vector2((float)field["min"][0],(float)field["min"][1]),new Vector2((float)field["max"][0],(float)field["max"][1]),(float)field["top"]));
                    if(wing["ice"] is JArray wingSheets)foreach(var sheet in wingSheets)ice.Add((sheet["outline"].Select(q=>new Vector2((float)q[0],(float)q[1])).ToArray(),(float)sheet["level"][0],(float)sheet["level"][1]));
                }
                // Seats out of doors follow the chairs. Each stands as the chairs do: half a metre under what one sits
                // on, its back to where the sitter looks.
                if(beyond["seats"] is JArray outdoor&&outdoor.Count>0)
                {
                    Array.Resize(ref Seats,Chairs+outdoor.Count);var sets=new Dictionary<Collider,List<int>>();
                    foreach(var seat in outdoor)
                    {
                        int index=(int)seat["index"];string on=(string)seat["on"];if(index<Chairs||index>=Seats.Length)throw new InvalidDataException("Seat out of order");
                        var o=Child("Seat "+(index+1));o.transform.localPosition=V(seat["position"]);o.transform.localRotation=Quaternion.Euler(0,(float)seat["face"]+180,0);Seats[index]=o.transform;SeatKinds[index]=on;
                        if((string)seat["needs"]=="court_logs")CourtSeats.Add((index,o.transform.localPosition,(float)seat["face"]));
                        // (2.30) A third chair at a hall table: the very chair of the GLB, its mesh and paint shared, at the place
                        // the server's map has it (Server/export_map.py THIRD_CHAIRS); its boxes come with the colliders above.
                        if(on=="Chair")
                        {
                            var model=Seats[0].GetComponent<MeshRenderer>();var shape=Seats[0].GetComponent<MeshFilter>();
                            if(model&&shape)
                            {
                                o.AddComponent<MeshFilter>().sharedMesh=shape.sharedMesh;var drawn=o.AddComponent<MeshRenderer>();
                                drawn.sharedMaterials=model.sharedMaterials;drawn.lightProbeUsage=model.lightProbeUsage;drawn.reflectionProbeUsage=model.reflectionProbeUsage;
                                drawn.shadowCastingMode=model.shadowCastingMode;var block=new MaterialPropertyBlock();model.GetPropertyBlock(block);drawn.SetPropertyBlock(block);
                            }
                            thirdChairs.Add(o);ThirdChairNumber[index]=Chairs+ThirdChairNumber.Count+1;
                            foreach(var item in solid)if(item.label=="Third chair seat "+(index+1)||item.label=="Third chair back "+(index+1)){SeatHits[item.box]=index;thirdChairs.Add(item.box.gameObject);}
                        }
                        BoxCollider nearest=null;float best=float.MaxValue;
                        foreach(var item in solid){if(item.label!="Grounds "+on)continue;var d=item.box.transform.localPosition-o.transform.localPosition;d.y=0;if(d.sqrMagnitude<best){best=d.sqrMagnitude;nearest=item.box;}}
                        if(nearest&&best<4){if(!sets.TryGetValue(nearest,out var list))sets[nearest]=list=new List<int>();list.Add(index);}
                    }
                    foreach(var pair in sets)SeatSets[pair.Key]=pair.Value.ToArray();
                    if(Seats.Any(t=>!t))throw new InvalidDataException("Missing seat out of doors");
                    Bar.Lay(this,Child); // the bar's twenty after them, asleep until the world has the bar
                }
            }
            if(Tables.Count!=(int)extra["tables"] || Arrivals.Length!=(int)extra["seats"] || AudienceStars.Count!=Tables.Count || TableLights.Count!=Tables.Count || Gifts.Count!=4 || !StageLight || !BeaconLight || FestivalStations.Length!=3 || FestivalStars.Any(r=>!r))throw new InvalidDataException("Incomplete cabaret");
        }
        public void RefreshVisibility(Transform controller, Camera camera) => sky.RefreshVisibility(controller, camera);

        /// Whether the venue is drawn (SetVisible): lights switched on and off by others follow it (HallLightScenes).
        public bool Visible { get; private set; } = true;
        // Reserve a fixed spot for each parcel in the gaps between cups, around the
        // central lantern. Tables have either two or three different place settings.
        void SetGiftPlaces()
        {
            var cups=Root.GetComponentsInChildren<Transform>(true)
                .Where(t=>t.name.StartsWith("Place ",StringComparison.Ordinal)).Select(t=>t.localPosition).Concat(ThirdCups).ToArray();
            GiftPlaces=new Vector3[Tables.Count,Gifts.Count];
            for(int table=0;table<Tables.Count;table++)
            {
                var center=Tables[table].localPosition;
                var angles=cups.Select(p=>p-center).Where(p=>p.x*p.x+p.z*p.z<.49f)
                    .Select(p=>Mathf.Atan2(p.z,p.x)).DefaultIfEmpty(0f).OrderBy(a=>a).ToList();
                var counts=new int[angles.Count];
                angles.Add(angles[0]+2*Mathf.PI);
                float Spacing(int i,int extra)=>(angles[i+1]-angles[i])/(counts[i]+1+extra);
                for(int gift=0;gift<Gifts.Count;gift++)
                {
                    int best=0;
                    for(int i=1;i<counts.Length;i++)if(Spacing(i,1)>Spacing(best,1))best=i;
                    counts[best]++;
                }
                int slot=0;
                for(int i=0;i<counts.Length;i++)for(int j=1;j<=counts[i];j++)
                {
                    float a=angles[i]+j*Spacing(i,0);
                    GiftPlaces[table,slot++]=center+new Vector3(.47f*Mathf.Cos(a),.787f,.47f*Mathf.Sin(a));
                }
            }
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            // Include the layers NightSky creates during Awake in the preview camera mask.
            if(visible)sky.Bind(Root.transform);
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
