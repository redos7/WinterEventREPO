// Isolated offline R.E.P.O. check. The test simulates price changes and triggers the sale effect.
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
    static JObject stock;
    static bool State(ref JObject __result){__result=stock;return false;}
    IEnumerator Audit(){
        running=true;Directory.CreateDirectory(output);while(Time.realtimeSinceStartup<19)yield return null;Time.timeScale=1;
        asm=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))light.enabled=false;
        foreach(var c in Camera.allCameras){c.enabled=false;if(c.CompareTag("MainCamera"))c.tag="Untagged";}
        foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))r.enabled=false;
        cam=new GameObject("Stall audit camera").AddComponent<Camera>();cam.tag="MainCamera";cam.enabled=true;cam.transform.position=new Vector3(14f,1.6f,-93);cam.transform.forward=Vector3.right;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.012f,.018f,.04f);
        cam.nearClipPlane=.04f;cam.farClipPlane=430;cam.allowHDR=false;cam.allowMSAA=false;
        root=new GameObject("Starlight Cabaret");root.transform.position=new Vector3(0,0,-68);root.SetActive(false);
        venue=Activator.CreateInstance(T("VenueModel"),All,null,new object[]{root},null);
        var grounds=root.AddComponent(T("Grounds"));Invoke(grounds,"Bind",venue);
        var shop=root.AddComponent(T("FestiveShop"));Invoke(shop,"Bind",venue);
        root.AddComponent(T("NightSky"));root.AddComponent(T("MoonLight"));root.AddComponent(T("FestiveLights"));
        root.SetActive(true);Invoke(venue,"SetVisible",false);
        for(int i=0;i<18;i++)yield return null;
        var sky=T("NightLevels");
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=(Color)sky.GetField("Ambient",All).GetValue(null);
        var moon=root.transform.Find("Moonlit room fill").GetComponent<Light>();moon.enabled=true;
        var body=root.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Grounds MarketStall");
        var rack=root.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Walnut brass velvet rack");
        report["enabledWhileHidden"]=new JArray(body.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).Select(r=>r.name));
        report["hiddenAtBuild"]=body.GetComponentsInChildren<Renderer>().All(r=>!r.enabled)
            && body.GetComponentsInChildren<Light>().All(l=>!l.enabled);
        Invoke(venue,"SetVisible",true);
        yield return new WaitForSecondsRealtime(.55f);var goods=rack.transform.parent.GetComponentsInChildren<Transform>(true).Where(t=>new[]{"Festive Popper","Festive Sparkler","Festive Confetti","Festive Marshmallow"}.Contains(t.name)).ToArray();
        var lamps=body.GetComponentsInChildren<Light>(true).Concat(rack.transform.parent.GetComponents<Light>()).Distinct().ToArray();
        var lantern=lamps.Single(l=>l.name=="Stall lantern light");
        Invoke(venue,"SetVisible",false);
        bool hidden=!rack.enabled && !body.enabled && lamps.All(l=>!l.enabled);
        Invoke(venue,"SetVisible",true);
        report["visibilityRoundTrip"]=hidden && rack.enabled && body.enabled && lamps.All(l=>l.enabled);
        var ps=body.transform.Find("Samovar steam").GetComponent<ParticleSystem>();var flame=body.transform.Find("Stall lantern flame");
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
        Shot("cat", new Vector3(17.83f,1.06f,-22.76f),new Vector3(19.55f,.62f,-23.07f),38);
        Shot("approach",new Vector3(13.9f,1.60f,-29.2f),new Vector3(20.0f,1.50f,-25.05f),55);
        Shot("facade",new Vector3(15.15f,1.59f,-25.0f),new Vector3(20.1f,1.50f,-25.0f),51);
        Shot("counter",new Vector3(17.55f,1.52f,-25.5f),new Vector3(20.1f,1.24f,-25.55f),64);
        Shot("shelves",new Vector3(18.18f,1.52f,-26.21f),new Vector3(20.22f,1.18f,-26.32f),43);
        Shot("side-support",new Vector3(19.35f,.59f,-28.55f),new Vector3(20.25f,.82f,-26.4f),43);
        Shot("menu-close",new Vector3(17.85f,1.22f,-26.54f),new Vector3(18.9058037f,.8466f,-27.0250854f),46);
        Shot("sign-close",new Vector3(17.8088017f,2.6782f,-24.986496f),new Vector3(19.1888f,2.7382f,-24.986496f),41);
        Shot("hooks",new Vector3(19.1f,1.49f,-24.25f),new Vector3(20.14f,2.06f,-24.11f),44);
        Shot("candy",new Vector3(18.21f,1.24f,-24.88f),new Vector3(19.29f,.925f,-24.87f),33);
        Shot("shelf-left",new Vector3(19.82f,1.41f,-24.1f),new Vector3(21.09f,1.34f,-24.1f),42);
        Shot("kettle",new Vector3(18.04f,1.24f,-23.89f),new Vector3(19.22f,1.02f,-24.02f),34);
        Shot("samovar",new Vector3(18.05f,1.60f,-23.6f),new Vector3(19.65f,1.45f,-23.9f),46);

        var life=body.GetComponent(T("MarketStallLife"));
        Invoke(life,"Ring",true);
        yield return new WaitForSecondsRealtime(.18f);
        Shot("sale",new Vector3(17.2f,1.45f,-25),new Vector3(20.1f,1.3f,-25),50);
        var menu=text.Single(x=>x.name=="Stall lettering menu_face");
        var tag=text.Single(x=>x.name=="Stall price tag lettering 1");
        var particles=body.GetComponentsInChildren<ParticleSystem>(true);
        report["saleStars"]=particles.Single(x=>x.name=="Stall confetti").particleCount;
        for(int i=0;i<10;i++)Invoke(life,"Ring",true);
        if(body.GetComponentsInChildren<ParticleSystem>(true).Length!=particles.Length)throw new Exception("FX pool increased");
        var prices=new JArray(1,2,1,1,2);
        stock=new JObject{["prices"]=prices,["petards"]=new JObject{["off"]=false},["items"]=new JArray()};
        var hp=new HarmonyLib.Harmony("starlight.check.lavka");
        hp.Patch(T("NativeCabaretClient").GetProperty("Festive",All).GetGetMethod(true),prefix:new HarmonyLib.HarmonyMethod(typeof(StallRepairCheck).GetMethod("State",All)));
        var dressing=body.GetComponent(T("StallDressing"));
        void Refresh(){Invoke(shop,"ShowStock");Invoke(dressing,"RefreshTags");Invoke(life,"UpdateBoard");menu.ForceMeshUpdate();}
        prices[1]=12;Refresh();
        if(tag.text!="12 мон."||!menu.text.Contains(">12<"))throw new Exception("Same-count price change");
        stock["petards"]["off"]=true;Refresh();
        if(!menu.text.Contains("нет"))throw new Exception("Host disabled");
        yield return new WaitForSecondsRealtime(.7f);
        Shot("changed",new Vector3(17.85f,1.22f,-26.54f),new Vector3(18.9058037f,.8466f,-27.0250854f),46);
        stock["prices"]=new JArray(1,2,1);Refresh();
        if(menu.text.Contains("Петарды") || menu.text.Contains("Маршмеллоу") || menu.textInfo.lineCount!=11)throw new Exception("Legacy price list");
        stock["prices"]=new JArray();Refresh();
        if(menu.textInfo.lineCount!=7)throw new Exception("Empty price list");
        stock=null;Refresh();
        if(menu.textInfo.lineCount!=13 || tag.text!="2 мон.")throw new Exception("Restore default prices");
        report["poolSize"]=particles.Length;
        var film=Path.Combine(output,"motion");
        Directory.CreateDirectory(film);
        var rt=new RenderTexture(960,600,24);
        var read=new Texture2D(960,600,TextureFormat.RGB24,false);
        cam.targetTexture=rt;
        cam.transform.position=root.transform.TransformPoint(new Vector3(17.02f,1.39f,-24.95f));
        cam.transform.LookAt(root.transform.TransformPoint(new Vector3(20.1f,1.34f,-25)));
        cam.fieldOfView=48;
        Time.captureDeltaTime=1f/24;
        for(int i=0;i<96;i++)
        {
            if(i==38)Invoke(life,"Ring",true);
            yield return null;
            cam.Render();
            var prev=RenderTexture.active;
            RenderTexture.active=rt;
            read.ReadPixels(new Rect(0,0,960,600),0,0);
            read.Apply(false);
            RenderTexture.active=prev;
            File.WriteAllBytes(Path.Combine(film,i.ToString("D3")+".jpg"),read.EncodeToJPG(94));
        }
        Time.captureDeltaTime=0;
        cam.targetTexture=target;
        rt.Release();
        Destroy(rt);
        Destroy(read);
        report["frames"]=shots;File.WriteAllText(Path.Combine(output,"observation.json"),report.ToString());
        if(!(bool)report["hiddenAtBuild"] || !(bool)report["visibilityRoundTrip"] || (int)report["saleStars"]<=0 ||
            goods.Length!=8 || lamps.Length!=3 || maxP==0 || menu.isTextOverflowing)
            throw new Exception("Check shop visibility, stock, lights, FX and menu in observation.json");
        Debug.Log("STALL REPAIR PASS "+shots.Count+" frames");
        cam.targetTexture=null;((IDisposable)venue).Dispose();Destroy(cam.gameObject);target.Release();Destroy(target);Destroy(capture);yield return null;
        passed=true;
    }
    IEnumerator Start(){var it=Audit();while(true){bool more;try{more=it.MoveNext();}catch(Exception e){Debug.LogError("STALL REPAIR FAIL "+e);break;}if(!more)break;yield return it.Current;}running=false;Application.Quit(passed?0:1);}
}
