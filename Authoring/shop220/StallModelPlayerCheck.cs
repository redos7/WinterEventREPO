// Offline R.E.P.O. player check. Only the six drinks in the final frame are staged.
using BepInEx;
using BepInEx.Bootstrap;
using System;
using System.Collections;

using System.IO;
using System.Reflection;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

[BepInPlugin("starlight.test.stall.repair","Market stall check","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public class StallRepairCheck : BaseUnityPlugin {
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    bool running,passed;
    readonly string output=Path.GetFullPath("StallRepair"); Assembly asm;GameObject root;Camera cam;object venue;
    int width=1440,height=900; RenderTexture target;Texture2D capture;
    JObject report=new JObject();JArray shots=new JArray();
    Type T(string s)=>asm.GetType("StarlightCabaret."+s,true);
    object Invoke(object o,string method,params object[] a)=>o.GetType().GetMethod(method,All).Invoke(o,a);
    static JArray V(Vector3 v)=>new JArray(v.x,v.y,v.z);
    static JArray V(Color c)=>new JArray(c.r,c.g,c.b);
    static JObject BoundsData(Bounds b)=>new JObject{["center"]=V(b.center),["size"]=V(b.size)};
    void Awake(){Application.wantsToQuit+=()=>!running;}
    void Shot(string key,Vector3 eye,Vector3 focus,float fov){
        cam.transform.position=root.transform.TransformPoint(eye);cam.transform.LookAt(root.transform.TransformPoint(focus));cam.fieldOfView=fov;
        Invoke(venue,"RefreshVisibility",null,cam);
        cam.Render();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=target;
        capture.ReadPixels(new Rect(0,0,width,height),0,0);capture.Apply(false);RenderTexture.active=old;
        File.WriteAllBytes(Path.Combine(output,key+".png"),capture.EncodeToPNG());
        shots.Add(new JObject{["file"]=key+".png",["eyeLocal"]=V(eye),["focusLocal"]=V(focus),["verticalFOV"]=fov});
    }
    JObject MaterialData(Renderer r){
        var m=r.sharedMaterial;var tx=m.mainTexture as Texture2D;
        var mask=m.HasProperty("_MetallicGlossMap")?m.GetTexture("_MetallicGlossMap") as Texture2D:null;
        return new JObject{["name"]=r.name,["shader"]=m.shader.name,["supported"]=m.shader.isSupported,["passes"]=m.passCount,
            ["sharedMaterials"]=r.sharedMaterials.Length,["material"]=m.name,["keywords"]=new JArray(m.shaderKeywords),
            ["mask"]=mask?new JObject{["name"]=mask.name,["width"]=mask.width,["height"]=mask.height,["readable"]=mask.isReadable}:null,["rendererShadows"]=r.shadowCastingMode.ToString(),["receiveShadows"]=r.receiveShadows,["reflectionProbe"]=r.reflectionProbeUsage.ToString(),
            ["emission"]=m.HasProperty("_EmissionColor")?V(m.GetColor("_EmissionColor")):null,["emissionEnabled"]=m.IsKeywordEnabled("_EMISSION"),
            ["smoothness"]=m.HasProperty("_Glossiness")?m.GetFloat("_Glossiness"):-1,["metallic"]=m.HasProperty("_Metallic")?m.GetFloat("_Metallic"):-1,
            ["texture"]=tx?new JObject{["size"]=new JArray(tx.width,tx.height),["mips"]=tx.mipmapCount,["format"]=tx.format.ToString(),["filter"]=tx.filterMode.ToString(),["aniso"]=tx.anisoLevel,["readable"]=tx.isReadable,["runtimeObjectBytes"]=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tx)}:null,
            ["boundsWorld"]=BoundsData(r.bounds)};
    }
    IEnumerator Audit(){
        running=true;Directory.CreateDirectory(output);for(int i=0;i<110&&!MenuManager.instance;i++)yield return null;
        asm=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))light.enabled=false;
        foreach(var c in Camera.allCameras){c.enabled=false;if(c.CompareTag("MainCamera"))c.tag="Untagged";}
        cam=new GameObject("Stall audit camera").AddComponent<Camera>();cam.tag="MainCamera";cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.012f,.018f,.04f);
        cam.nearClipPlane=.04f;cam.farClipPlane=430;cam.allowHDR=false;cam.allowMSAA=false;
        root=new GameObject("Starlight Cabaret");root.transform.position=new Vector3(0,0,-68);root.SetActive(false);
        venue=Activator.CreateInstance(T("VenueModel"),All,null,new object[]{root},null);
        var grounds=root.AddComponent(T("Grounds"));Invoke(grounds,"Bind",venue);
        var shop=root.AddComponent(T("FestiveShop"));Invoke(shop,"Bind",venue);
        root.AddComponent(T("NightSky"));root.AddComponent(T("MoonLight"));root.AddComponent(T("FestiveLights"));
        root.SetActive(true);Invoke(venue,"SetVisible",false);
        for(int i=0;i<7;i++)yield return null;
        var sky=T("NightLevels");
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=(Color)sky.GetField("Ambient",All).GetValue(null);
        var moon=root.transform.Find("Moonlit room fill").GetComponent<Light>();moon.enabled=true;
        var body=root.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Grounds MarketStall");
        var rack=root.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Walnut brass velvet rack");
        report["hiddenAtBuild"]=body.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled)
            && body.GetComponentsInChildren<Light>(true).All(l=>!l.enabled);
        Invoke(venue,"SetVisible",true);
        var goods=rack.transform.parent.GetComponentsInChildren<Transform>(true).Where(t=>new[]{"Festive Popper","Festive Sparkler","Festive Confetti","Festive Marshmallow"}.Contains(t.name)).ToArray();
        var lamps=body.GetComponentsInChildren<Light>().Concat(rack.transform.parent.GetComponents<Light>()).Distinct().ToArray();
        var lantern=lamps.Single(l=>l.name=="Stall lantern light");
        Invoke(venue,"SetVisible",false);
        bool hidden=!rack.enabled && !body.enabled && lamps.All(l=>!l.enabled);
        Invoke(venue,"SetVisible",true);
        report["visibilityRoundTrip"]=hidden && rack.enabled && body.enabled && lamps.All(l=>l.enabled);
        var ps=body.GetComponentInChildren<ParticleSystem>();var flame=body.transform.Find("Stall lantern flame");
        var text=body.GetComponentsInChildren<TextMeshPro>();foreach(var t in text)t.ForceMeshUpdate();
        report["engine"]=Application.unityVersion;report["backend"]=SystemInfo.graphicsDeviceType.ToString();report["pipeline"]=GraphicsSettings.currentRenderPipeline?GraphicsSettings.currentRenderPipeline.name:"Built-in";report["pixelLights"]=QualitySettings.pixelLightCount;report["colorSpace"]=QualitySettings.activeColorSpace.ToString();report["renderPath"]=cam.actualRenderingPath.ToString();report["moon"]=moon.intensity;report["ambient"]=V(RenderSettings.ambientLight);
        report["materials"]=new JArray(body.GetComponentsInChildren<Renderer>(true).Where(r=>r.sharedMaterial).Select(MaterialData));
        report["goods"]=new JArray(goods.Select(t=>new JObject{["name"]=t.name,["estatePosition"]=V(root.transform.InverseTransformPoint(t.position)),["boundsWorld"]=BoundsData(t.GetComponent<Renderer>().bounds)}));
        report["rackEstatePosition"]=V(root.transform.InverseTransformPoint(rack.transform.parent.position));
        report["rackColliders"]=rack.transform.parent.GetComponentsInChildren<Collider>(true).Length;
        report["fixtures"]=new JArray(lamps.Select(l=>new JObject{["name"]=l.name,["at"]=V(root.transform.InverseTransformPoint(l.transform.position)),["range"]=l.range,["casts"]=l.shadows.ToString(),["intensity"]=l.intensity}));
        var ts=new JArray();foreach(var t in text){
            var item=new JObject{["name"]=t.name,["font"]=t.font.name,["size"]=t.fontSize,["lines"]=t.textInfo.lineCount,["text"]=t.text,["anchor"]=V(root.transform.InverseTransformPoint(t.transform.position))};
            item["visibleGlyphs"]=t.textInfo.characterInfo.Take(t.textInfo.characterCount).Count(ch=>ch.isVisible);
            item["characterFonts"]=new JArray(t.textInfo.characterInfo.Take(t.textInfo.characterCount).Where(ch=>ch.isVisible&&ch.fontAsset).Select(ch=>ch.fontAsset.name).Distinct());
            item["overflow"]=t.isTextOverflowing;ts.Add(item);
        } report["lettering"]=ts;
        float low=100,hi=0,flo=100,fhi=0;int minP=99,maxP=0;float started=Time.realtimeSinceStartup;
        while(Time.realtimeSinceStartup-started<2.7f){minP=Math.Min(minP,ps.particleCount);maxP=Math.Max(maxP,ps.particleCount);low=Math.Min(low,lantern.intensity);hi=Math.Max(hi,lantern.intensity);flo=Math.Min(flo,flame.localScale.y);fhi=Math.Max(fhi,flame.localScale.y);yield return null;}
        report["sample"]=new JObject{["seconds"]=Time.realtimeSinceStartup-started,["lanternIntensity"]=new JArray(low,hi),["flameScaleY"]=new JArray(flo,fhi),["particleCount"]=new JArray(minP,maxP),["particleCap"]=ps.main.maxParticles};
        moon.enabled=true;
        target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);cam.aspect=(float)width/height;cam.targetTexture=target;capture=new Texture2D(width,height,TextureFormat.RGB24,false);
        Shot("approach",new Vector3(13.9f,1.60f,-29.2f),new Vector3(20.0f,1.50f,-25.05f),55);
        Shot("facade",new Vector3(14.2f,1.59f,-25.0f),new Vector3(20.1f,1.50f,-25.0f),51);
        Shot("counter",new Vector3(17.55f,1.52f,-25.5f),new Vector3(20.1f,1.24f,-25.55f),64);
        Shot("shelves",new Vector3(18.18f,1.52f,-26.21f),new Vector3(20.22f,1.18f,-26.32f),43);
        Shot("side-support",new Vector3(19.35f,.59f,-28.55f),new Vector3(20.25f,.82f,-26.4f),43);
        Shot("menu-close",new Vector3(17.9875622f,.9866f,-26.53679f),new Vector3(18.9058037f,.8466f,-27.0250854f),46);
        Shot("sign-close",new Vector3(17.8088017f,2.6782f,-24.986496f),new Vector3(19.1888f,2.7382f,-24.986496f),41);
        Shot("samovar",new Vector3(18.05f,1.60f,-23.6f),new Vector3(19.65f,1.45f,-23.9f),46);
        foreach(var l in lamps)l.enabled=false;
        Shot("counter-local-lights-off",new Vector3(17.55f,1.52f,-25.5f),new Vector3(20.1f,1.24f,-25.55f),64);foreach(var l in lamps)l.enabled=true;
        foreach(var t in goods)t.GetComponent<Renderer>().enabled=false;
        Shot("shelves-samples-off",new Vector3(18.18f,1.52f,-26.21f),new Vector3(20.22f,1.18f,-26.32f),43);
        foreach(var t in goods)t.GetComponent<Renderer>().enabled=true;
        var sr=ps.GetComponent<Renderer>();
        Shot("steam-on",new Vector3(18.05f,1.60f,-23.6f),new Vector3(19.65f,1.45f,-23.9f),46);
        sr.enabled=false;Shot("steam-off",new Vector3(18.05f,1.60f,-23.6f),new Vector3(19.65f,1.45f,-23.9f),46);sr.enabled=true;
        var flameParts=flame.GetComponentsInChildren<Renderer>(true);
        var fl=new Vector3(19.2204f,1.53057754f,-26.3001022f);var eye=new Vector3(18.18f,1.52f,-26.21f);
        Shot("flame-on",eye,fl,32);foreach(var fr in flameParts)fr.enabled=false;
        Shot("flame-off",eye,fl,32);foreach(var fr in flameParts)fr.enabled=true;
        report["fxCountAtCapture"]=ps.particleCount;
        // Capture a short synchronized pair in the original arrangement. No post or added lighting.
        var film=Path.Combine(output,"film");Directory.CreateDirectory(film);
        var rt=new RenderTexture(600,420,24,RenderTextureFormat.ARGB32);
        var rd=new Texture2D(600,420,TextureFormat.RGB24,false);
        cam.targetTexture=rt;cam.aspect=600f/420f;Time.timeScale=1;Time.captureDeltaTime=1f/24f;
        for(int f=0;f<72;f++){
            yield return null;moon.enabled=true;
            for(int side=0;side<2;side++){
                var from=side==0?new Vector3(18.18f,1.52f,-26.21f):new Vector3(18.05f,1.60f,-23.6f);
                var aim=side==0?fl:new Vector3(19.65f,1.45f,-23.9f);
                cam.transform.position=root.transform.TransformPoint(from);cam.transform.LookAt(root.transform.TransformPoint(aim));cam.fieldOfView=side==0?36:40;
                cam.Render();var prev=RenderTexture.active;RenderTexture.active=rt;rd.ReadPixels(new Rect(0,0,600,420),0,0);rd.Apply(false);RenderTexture.active=prev;
                File.WriteAllBytes(Path.Combine(film,(side==0?"lamp":"steam")+f.ToString("D3")+".jpg"),rd.EncodeToJPG(91));
            }
        }
        Time.captureDeltaTime=0;cam.targetTexture=target;cam.aspect=(float)width/height;rt.Release();Destroy(rt);Destroy(rd);
        var drinkModels=Activator.CreateInstance(T("DrinkModels"),true);
        var serve=new GameObject("QA serving places");serve.transform.SetParent(root.transform,false);var cups=new JArray();
        for(int i=0;i<6;i++){
            var slot=new GameObject("QA cup place");slot.transform.SetParent(serve.transform,false);
            slot.transform.localPosition=new Vector3(19.14f,.76f,-23.85f-.46f*i);
            var obj=(GameObject)Invoke(drinkModels,"Create",i,slot.transform);var bounds=obj.GetComponent<Renderer>().bounds;
            cups.Add(new JObject{["kind"]=i,["rackClearanceX"]=rack.bounds.min.x-bounds.max.x});
        }
        report["stagedCupClearances"]=cups;
        Shot("service-six",new Vector3(17.55f,1.52f,-25.5f),new Vector3(20.1f,1.24f,-25.55f),64);
        ((IDisposable)drinkModels).Dispose();Destroy(serve);
        report["frames"]=shots;File.WriteAllText(Path.Combine(output,"observation.json"),report.ToString());if(!(bool)report["hiddenAtBuild"] || !(bool)report["visibilityRoundTrip"] || goods.Length!=8 || lamps.Length!=2 || report["rackColliders"].ToObject<int>()!=0 || MaterialData(rack)["texture"]["readable"].ToObject<bool>() || cups.Any(c=>(float)c["rackClearanceX"]<=0))throw new Exception("Incorrect goods / lamps / rack / cup clearances, see observations");Debug.Log("STALL REPAIR PASS "+shots.Count+" frames");
        cam.targetTexture=null;((IDisposable)venue).Dispose();Destroy(cam.gameObject);target.Release();Destroy(target);Destroy(capture);yield return null;
        passed=true;
    }
    IEnumerator Start(){var it=Audit();while(true){bool more;try{more=it.MoveNext();}catch(Exception e){Debug.LogError("STALL REPAIR FAIL "+e);break;}if(!more)break;yield return it.Current;}running=false;Application.Quit(passed?0:1);}
}
