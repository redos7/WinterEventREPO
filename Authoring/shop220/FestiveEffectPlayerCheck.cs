// Isolated graphics-player probe for the runtime VFX. Build into a separate BepInEx plugin
// in place of FestivePlayerCheck.cs. Uses snapshot fixtures and the shipping materials.
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

[BepInPlugin("starlight.test.effectshots","Festive effect checks","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public class EffectCheck : BaseUnityPlugin
{
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static readonly Vector3 At=new Vector3(0,400,0);
    static readonly string Output=Path.GetFullPath("FestiveEffectCheck");
    bool finished;
    void Awake(){Application.wantsToQuit+=()=>finished;}
    static JObject state;
    static ulong tick;
    static Transform physical;
    static bool State(ref JObject __result){__result=state;return false;}
    static bool Tick(ref ulong __result){__result=tick;return false;}
    static bool Model(ref Transform __result){__result=physical;return false;}
    static object Field(object o,string k)=>o.GetType().GetField(k,All).GetValue(o);
    static object Call(object o,string k,params object[] args)=>o.GetType().GetMethod(k,All).Invoke(o,args);
    static JArray V(Vector3 v)=>new JArray(v.x,v.y,v.z);
    static JObject Event(int id,int kind,ulong start,Vector3 where,Vector3 up)=>new JObject{
        ["id"]=id,["kind"]=kind,["actor"]=27,["at"]=V(where),["up"]=V(up),["prop"]=42,["start"]=start,["until"]=start+(kind==1?600UL:125UL)};
    static void Check(bool ok,string assertion)
    {
        if(!ok)throw new Exception(assertion);
        Debug.Log("FESTIVE FX PASS "+assertion);
    }
    static Color Capture(Camera camera,string name,Vector3 target,float distance)
    {
        camera.transform.position=target+new Vector3(.12f,.08f,-1)*distance;
        camera.transform.LookAt(target);
        var rt=RenderTexture.GetTemporary(640,480,24,RenderTextureFormat.ARGB32);var old=RenderTexture.active;
        camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);img.Apply();
        File.WriteAllBytes(Path.Combine(Output,name+".png"),img.EncodeToPNG());
        Color center=img.GetPixel(img.width/2,img.height/2);
        camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Destroy(img);return center;
    }
    IEnumerator Run()
    {
        Directory.CreateDirectory(Output);
        for(int i=0;i<150&&!MenuManager.instance;i++)yield return null;
        Time.captureDeltaTime=1f/60;
        var asm=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        Type T(string k)=>asm.GetType("StarlightCabaret."+k,true);
        var root=new GameObject("QA festive effect stage");
        var shop=root.AddComponent(T("FestiveShop"));
        var venue=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(T("VenueModel"));
        T("VenueModel").GetProperty("Visible",All).SetValue(venue,true);
        Call(shop,"Bind",venue);
        yield return null;
        var art=Field(shop,"art");
        foreach(var child in root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
        var cam=new GameObject("Effect camera").AddComponent<Camera>();cam.enabled=false;cam.nearClipPlane=.01f;cam.farClipPlane=6;
        cam.fieldOfView=44;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.088f,.104f,.165f);cam.cullingMask=1<<30;cam.allowHDR=false;
        var light=new GameObject("Effect key").AddComponent<Light>();light.type=LightType.Directional;light.cullingMask=1<<30;
        light.intensity=1.2f;light.color=new Color(1,.95f,.86f);light.transform.rotation=Quaternion.Euler(22,18,0);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.43f,.44f,.48f);
        var hp=new Harmony("starlight.test.effectshots");
        void Hook(MethodInfo m,string fn)=>hp.Patch(m,prefix:new HarmonyMethod(typeof(EffectCheck).GetMethod(fn,All)));
        Hook(T("NativeCabaretClient").GetProperty("Festive",All).GetGetMethod(true),"State");
        Hook(T("NativeCabaretClient").GetProperty("FestiveTick",All).GetGetMethod(true),"Tick");
        Hook(T("FestiveShop").GetMethod("PhysicalFestiveModel",All),"Model");
        var ev=new JArray();state=new JObject{["events"]=ev,["bags"]=new JArray(),["prices"]=new JArray(1,2,1,1)};
        var slots=((Array)Field(shop,"slots")).Cast<object>().ToArray();
        object Live()=>slots.Single(s=>((GameObject)Field(s,"Root")).activeSelf);
        int count=root.GetComponentsInChildren<ParticleSystem>(true).Length;
        // Optional material and 12-second spark capture; the default regression probe stays fast.
        if (File.Exists("FestivePbrQA.txt")) {
            string mode=File.ReadAllText("FestivePbrQA.txt").Trim();
            var capture=Studio(art,cam,light,root,ev,slots,mode);
            while(capture.MoveNext())yield return capture.Current;
            hp.UnpatchSelf();yield break;
        }
        var tilt=Quaternion.Euler(-5,0,-22);
        tick=200;
        ev.Add(Event(1,0,tick,At,tilt*Vector3.up));ev.Add(Event(900,0,tick-40,At,Vector3.up));
        for(int i=0;i<9;i++){tick++;yield return null;}
        var slot=Live();var fx=(ParticleSystem)Field(slot,"Fx");var accent=(ParticleSystem)Field(slot,"Accent");
        Check(fx.particleCount==45&&accent.particleCount==10,"popper emitted a single cone and ten foil ribbons; stale and repeated events skipped");
        Capture(cam,"01-popper",At+new Vector3(.10f,.34f,0),1.12f);
        ev.Clear();yield return null;
        ev.Add(Event(2,2,tick,At,Vector3.up));
        for(int i=0;i<22;i++){tick++;yield return null;}
        slot=Live();
        Check(fx.particleCount==37&&accent.particleCount>0&&fx.noise.enabled&&fx.GetComponent<ParticleSystemRenderer>().sharedMaterial.name.Contains("Flake"),"drifting flakes reuse the popper slot");
        Capture(cam,"03-confetti",At+Vector3.up*.30f,1.48f);
        ev.Clear();yield return null;
        var wand=(GameObject)Call(art,"Model",1,root.transform);physical=wand.transform;wand.layer=30;physical.SetPositionAndRotation(At,tilt);
        ev.Add(Event(3,1,tick-200,physical.TransformPoint(0,.316f,0),physical.up)); // join during the burn
        for(int i=0;i<24;i++){tick++;yield return null;}
        slot=Live();var origin=((GameObject)Field(slot,"Root")).transform;
        Check(fx.particleCount>0&&((ParticleSystem)Field(slot,"Core")).particleCount>0&&!((GameObject)Field(slot,"Prop")).activeSelf,"late sparkler emits from the physical model with no duplicate wand");
        var before=origin.position;var shift=Vector3.right*.12f;physical.position+=shift;
        tick++;yield return null;tick++;yield return null;
        Check(Vector3.Distance(origin.position,before+shift)<.005f&&Vector3.Distance(origin.position,physical.TransformPoint(0,.316f,0))>.055f,"burn front travels down the moving wand");
        for(int i=0;i<16;i++){tick++;yield return null;}
        Capture(cam,"02-sparkler",physical.TransformPoint(0,.19f,0),.92f);
        wand.SetActive(false);physical=null;ev.Clear();yield return null;
        var sweet=(GameObject)Call(art,"Model",3,root.transform);sweet.layer=30;sweet.transform.SetPositionAndRotation(At,Quaternion.Euler(0,0,-36));
        var food=sweet.transform.TransformPoint(0,.30f,0);
        Call(art,"Toast",sweet,0f);var raw=Capture(cam,"control-raw",food,.60f);
        Call(art,"Toast",sweet,.87f);var golden=Capture(cam,"control-roasted",food,.60f);
        Check(raw.g-golden.g>.035f&&raw.b-golden.b>.05f,"the rendered sugar browns on the same skewer as roasting progresses");
        object[] args={sweet,.87f,0f};
        for(int i=0;i<54;i++){Call(art,"RoastSteam",args);yield return null;}
        var steam=(ParticleSystem)Field(Field(shop,"effects"),"vapour");
        Check(steam.particleCount>0,"warm sugar emits steam in world space");
        Capture(cam,"04-marshmallow",food+new Vector3(-.04f,0,0),.60f);
        sweet.SetActive(false);ev.Add(Event(4,3,tick,food,Vector3.up));yield return null;yield return null;
        var crumbs=(ParticleSystem)Field(Field(shop,"effects"),"crumbs");Check(crumbs.particleCount==9,"confirmed bite emits nine crumbs exactly once");
        ev.Clear();yield return null;
        for(int i=0;i<10;i++){tick+=140;ev.Add(Event(10+i,0,tick,At,Vector3.up));yield return null;ev.Clear();yield return null;}
        Check(root.GetComponentsInChildren<ParticleSystem>(true).Length==count,"ten repeated bursts did not grow the particle pool");
        state=null;yield return null;yield return null;
        Check(slots.All(s=>!((GameObject)Field(s,"Root")).activeSelf)&&crumbs.particleCount==0&&steam.particleCount==0,"leaving clears every effect");
        hp.UnpatchSelf();File.WriteAllText(Path.Combine(Output,"pass.txt"),"Isolated Unity player VFX checks passed.");
    }
    // A fixed studio rig allows comparing two shipping DLLs without modifying their shaders or models.
    static Texture2D Frame(Camera cam,RenderTexture rt,Texture2D image,string path)
    {
        RenderTexture old=RenderTexture.active;cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply(false);
        if(path!=null)File.WriteAllBytes(path,image.EncodeToPNG());
        RenderTexture.active=old;cam.targetTexture=null;return image;
    }
    static Color[] boxColors={new Color(1,.87f,.64f),new Color(.54f,.76f,1)};
    static Cubemap StudioReflections()
    {
        const int n=64;var sky=new Cubemap(n,TextureFormat.RGBA32,true);
        for(int side=0;side<6;side++) {
            var pixels=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++) {
                float u=(x+.5f)*2/n-1,v=(y+.5f)*2/n-1;Vector3 d;
                switch(side){case 0:d=new Vector3(1,-v,-u);break;case 1:d=new Vector3(-1,-v,u);break;
                case 2:d=new Vector3(u,1,v);break;case 3:d=new Vector3(u,-1,-v);break;
                case 4:d=new Vector3(u,-v,1);break;default:d=new Vector3(-u,-v,-1);break;}
                d.Normalize();Color c=Color.Lerp(new Color(.07f,.08f,.12f),new Color(.43f,.45f,.53f),(1+d.y)/2);
                float a=Vector3.Dot(d,new Vector3(-.62f,.57f,-.54f).normalized),b=Vector3.Dot(d,new Vector3(.80f,.17f,.42f).normalized);
                pixels[y*n+x]=Color.Lerp(Color.Lerp(c,boxColors[0],Mathf.SmoothStep(0,1,Mathf.InverseLerp(.79f,.91f,a))),boxColors[1],Mathf.SmoothStep(0,1,Mathf.InverseLerp(.81f,.94f,b)));
            }
            sky.SetPixels(pixels,(CubemapFace)side);
        }
        sky.Apply(true);return sky;
    }
    static void Aim(Camera cam,Vector3 target,float distance)
    {
        cam.transform.position=target+new Vector3(.09f,.06f,-1)*distance;cam.transform.LookAt(target);
    }
    IEnumerator Studio(object art,Camera cam,Light key,GameObject root,JArray events,object[] slots,string mode)
    {
        // The stock player asynchronously switches from splash to menu during a full burn.
        DontDestroyOnLoad(root);DontDestroyOnLoad(cam.gameObject);DontDestroyOnLoad(key.gameObject);
        bool baseline=mode=="baseline",fallback=mode=="fallback";
        if(!baseline&&!fallback&&mode!="release")throw new ArgumentException("Unknown capture mode");
        string dir=Path.Combine(Output,mode);Directory.CreateDirectory(dir);
        var frames=Path.Combine(dir,"frames");Directory.CreateDirectory(frames);
        var rt=RenderTexture.GetTemporary(720,540,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
        var im=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var log=new System.Text.StringBuilder();void Record(string s){log.AppendLine(s);Debug.Log("FESTIVE STUDIO "+s);}
        UnityEngine.Random.InitState(88523);RenderSettings.fog=false;
        RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
        var cube=StudioReflections();RenderSettings.customReflectionTexture=cube;RenderSettings.reflectionIntensity=1;
        RenderSettings.ambientLight=new Color(.31f,.34f,.42f);key.intensity=1.65f;key.color=boxColors[0];
        var rim=new GameObject("QA cool fill").AddComponent<Light>();rim.type=LightType.Directional;rim.cullingMask=1<<30;
        DontDestroyOnLoad(rim.gameObject);rim.color=boxColors[1];rim.intensity=.83f;rim.transform.rotation=Quaternion.Euler(16,-134,0);
        cam.fieldOfView=35;cam.backgroundColor=new Color(.084f,.102f,.147f);cam.allowMSAA=true;
        Vector3[] detail={new Vector3(0,.066f,0),new Vector3(0,.215f,0),new Vector3(0,.025f,0),new Vector3(0,.286f,0)};
        float[] detailRange={.212f,.107f,.178f,.194f};
        float[] distances={.50f,.69f,.37f,.78f};
        for(int k=0;k<4;k++) {
            var item=(GameObject)Call(art,"Model",k,root.transform);item.layer=30;
            item.transform.SetPositionAndRotation(At,Quaternion.Euler(-8,k==2?6:23,k==1?-28:k==3?-38:-19));
            if(k==3)Call(art,"Toast",item,.64f);
            var r=item.GetComponent<MeshRenderer>();var mats=r.sharedMaterials;
            Record("kind="+k+" materials="+string.Join(", ",mats.Select(m=>m.name+"/"+m.shader.name)));
            if(!baseline)Check(mats.All(m=>m.shader.name==(fallback?"Standard":"StarlightCabaret/FestiveSurface")&&m.shader.isSupported&&new[]{"_MainTex","_BumpMap","_MetallicGlossMap"}.All(k=>m.GetTexture(k)&&m.GetTexture(k).width>=64)),"all surface submeshes have a supported PBR material and its three maps for kind "+k);
            key.transform.rotation=Quaternion.Euler(36,28,0);
            Aim(cam,r.bounds.center,distances[k]); Frame(cam,rt,im,Path.Combine(dir,"item-"+k+".png"));
            Aim(cam,item.transform.TransformPoint(detail[k]),detailRange[k]);
            Color32[] first=Frame(cam,rt,im,Path.Combine(dir,"detail-"+k+".png")).GetPixels32();
            key.transform.rotation=Quaternion.Euler(8,-58,0);
            Color32[] second=Frame(cam,rt,im,Path.Combine(dir,"side-"+k+".png")).GetPixels32();
            int changed=0;float total=0;
            for(int i=0;i<first.Length;i++){var a=first[i];var b=second[i];int d=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);if(d>12){changed++;total+=d;}}
            Record("kind="+k+" changed_pixels="+changed+" mean_abs_rgb="+(changed==0?0:total/(changed*3)));
            Check(changed>first.Length*.009f,"changing only the key light changes visible detail pixels for kind "+k);
            item.SetActive(false);Destroy(item);
        }
        key.transform.rotation=Quaternion.Euler(36,28,0);
        var wand=(GameObject)Call(art,"Model",1,root.transform);physical=wand.transform;wand.layer=30;
        Quaternion tilt=Quaternion.Euler(-3,0,-31);physical.SetPositionAndRotation(At,tilt);
        var aim=At+tilt*Vector3.up*.21f;Aim(cam,aim,1.22f);
        Time.captureDeltaTime=1f/25;tick=300;ulong start=tick;
        events.Add(Event(77,1,start,physical.TransformPoint(0,.316f,0),physical.up));
        var hotSurface=wand.GetComponent<MeshRenderer>();
        int coating=Array.FindIndex(hotSurface.sharedMaterials,m=>m.name=="Festive grit");
        var heat=new MaterialPropertyBlock();
        int peakBranches=0,steady=0,end=0,steadyN=0,endN=0;object last=null;var originFirst=Vector3.zero;var originLast=Vector3.zero;
        for(int frame=0;frame<300;frame++) {
            tick=start+(ulong)(frame*2);
            physical.rotation=tilt*Quaternion.Euler(0,0,3f*Mathf.Sin(frame*2*Mathf.PI/300));
            yield return null;
            var slot=slots.Single(s=>((GameObject)Field(s,"Root")).activeSelf);
            var core=(ParticleSystem)Field(slot,"Core");var rays=(ParticleSystem)Field(slot,"Fx");var branches=(ParticleSystem)Field(slot,"Accent");
            if(frame==0)originFirst=((GameObject)Field(slot,"Root")).transform.position;
            if(frame==299)originLast=((GameObject)Field(slot,"Root")).transform.position;
            if(frame>24&&frame<230)peakBranches=Math.Max(peakBranches,branches.particleCount);
            if(frame>60&&frame<205){steady+=rays.particleCount;steadyN++;}
            if(frame>=294){end+=rays.particleCount;endN++;}
            if(frame==70){
                Check(core.main.simulationSpace==ParticleSystemSimulationSpace.Local,"ember stays local to the burning tip");
                if(!baseline&&!fallback)Check(new[]{rays,branches,core}.All(p=>p.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name=="StarlightCabaret/Spark"&&p.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.isSupported),"all three spark layers use the supported spark shader");
                if(!baseline&&!fallback)Check(rays.main.simulationSpace==ParticleSystemSimulationSpace.World&&branches.main.simulationSpace==ParticleSystemSimulationSpace.World&&rays.trails.enabled&&rays.GetComponent<ParticleSystemRenderer>().trailMaterial.shader.name=="StarlightCabaret/Spark","primary sparks trail in world space with the spark shader");
                Record("ray_material="+rays.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name+" branch_material="+branches.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name+" tip_material="+core.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name);
            }
            if(mode=="release"&&(frame==15||frame==135||frame==260)){
                hotSurface.GetPropertyBlock(heat,coating);
                float h=heat.GetFloat("_BurnFront");
                Check(heat.GetFloat("_BurnLit")>.9f&&Mathf.Abs(h-Mathf.Lerp(.316f,.117f,frame/300f))<.004f,"hot material shares the advancing particle front at frame "+frame);
                if(frame==135){
                    Aim(cam,wand.transform.TransformPoint(0,h,0),.275f);
                    Frame(cam,rt,im,Path.Combine(dir,"burning-coating.png"));Aim(cam,aim,1.22f);
                }
            }
            last=slot;
            if(mode=="release"||frame%5==0)Frame(cam,rt,im,Path.Combine(frames,"spark-"+frame.ToString("D3")+".png"));
        }
        Record("peak_branch_particles="+peakBranches+" steady_mean="+steady/(float)steadyN+" end_mean="+end/(float)endN+" burn_tip_displacement="+Vector3.Distance(originFirst,originLast));
        Check(peakBranches>1&&Vector3.Distance(originFirst,originLast)>.15f,"spark branches emit and the burn travels along the wire");
        Check(end/(float)endN<steady/(float)steadyN,"fewer sparks survive at burn-out than mid-burn");
        tick=start+600;events.Clear();yield return null;
        Check(slots.All(s=>!((GameObject)Field(s,"Root")).activeSelf),"expired sparkler releases its slot");
        if(mode=="release"){hotSurface.GetPropertyBlock(heat,coating);Check(heat.GetFloat("_BurnLit")<.01f,"the coating no longer glows on release");}
        tick+=1;events.Add(Event(78,1,tick,physical.TransformPoint(0,.316f,0),physical.up));
        for(int i=0;i<8;i++){tick+=2;yield return null;}
        Check(((GameObject)Field(last,"Root")).activeSelf&&((ParticleSystem)Field(last,"Fx")).particleCount>0,"a new ignition reuses the same emitter");
        if(!baseline)Frame(cam,rt,im,Path.Combine(dir,"reignited.png"));
        events.Clear();yield return null;tick+=130;events.Add(Event(87,0,tick,At,Vector3.up));yield return null;yield return null;
        if(!baseline)Check(!((ParticleSystem)Field(last,"Fx")).trails.enabled&&!((ParticleSystem)Field(last,"Accent")).trails.enabled,"reusing the slot for paper clears both spark trail modules");
        events.Clear();state=null;yield return null;yield return null;
        RenderTexture.ReleaseTemporary(rt);Destroy(im);Destroy(cube);physical=null;
        File.WriteAllText(Path.Combine(dir,"checks.txt"),log.ToString()+"All studio checks passed.");
    }
    IEnumerator Start()
    {
        bool passed=false;var run=Run();while(true){bool more;try{more=run.MoveNext();}catch(Exception ex){Debug.LogError("FESTIVE FX FAIL "+ex);break;}
            if(!more){passed=true;break;}yield return run.Current;}
        finished=true;Debug.Log("FESTIVE FX RESULT "+passed);Application.Quit(passed?0:1);
    }
}
