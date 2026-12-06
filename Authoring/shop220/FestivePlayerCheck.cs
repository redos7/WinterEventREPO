// Standalone BepInEx test plugin for an isolated game copy. Not part of the distributed mod.
// Render checks use the shipped meshes and icon studio. Activity checks below inject world snapshots.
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

[BepInPlugin("starlight.test.festive","Festive QA","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class Probe : BaseUnityPlugin {
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static string Output => Path.GetFullPath("FestiveCheck");
    bool busy,passed;
    Assembly mod;
    Type T(string name)=>mod.GetType("StarlightCabaret."+name,true);
    static object Field(object o,string name)=>o.GetType().GetField(name,All).GetValue(o);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,All).Invoke(o,args);
    static void Must(bool ok,string msg){if(!ok)throw new Exception(msg); Debug.Log("FESTIVE PASS "+msg);}
    void Awake(){
        Application.wantsToQuit+=()=> !busy;
    }
    static void Capture(GameObject obj,string name) {
        var rend=obj.GetComponentInChildren<MeshRenderer>(); var b=rend.bounds;
        var c=new GameObject("QA isolated camera").AddComponent<Camera>();c.enabled=false;c.orthographic=true;
        c.nearClipPlane=.02f;c.farClipPlane=6;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.12f,.15f,.18f);c.cullingMask=1<<30;
        c.orthographicSize=Mathf.Max(b.size.x,b.size.y,b.size.z)*.59f;c.transform.position=b.center+new Vector3(.36f,.23f,-1.65f);c.transform.LookAt(b.center);
        c.allowHDR=false; var r=RenderTexture.GetTemporary(400,400,24);var old=RenderTexture.active; c.targetTexture=r;c.Render();RenderTexture.active=r;
        var tex=new Texture2D(400,400,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,400,400),0,0);tex.Apply(false);
        File.WriteAllBytes(Path.Combine(Output,name+".png"),tex.EncodeToPNG());c.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(r);Destroy(c.gameObject);Destroy(tex);
    }
    static JObject state;
    static ulong clock;
    static bool State(ref JObject __result){__result=state;return false;}
    static bool Tick(ref ulong __result){__result=clock;return false;}
    static bool Actor(ref int __result){__result=1;return false;}
    static bool Grip(ref Vector3 grip,ref Quaternion rotation,ref bool __result){
        grip=new Vector3(0,400,2);rotation=Quaternion.identity;__result=true;return false;
    }
    static JObject Event(int id,int kind,int start,int until)=>new JObject{["id"]=id,["kind"]=kind,["actor"]=1,["at"]=new JArray(0,400,2),["start"]=start,["until"]=until};
    private static bool Four(ref int __result){__result=4;return false;}
    IEnumerator Check(){
        busy=true; Directory.CreateDirectory(Output);
        for(int i=0;i<150&&!MenuManager.instance;i++)yield return null;
        mod=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        var root=new GameObject("QA model stage");root.transform.position=new Vector3(0,400,0);
        var shop=root.AddComponent(T("FestiveShop"));
        yield return null;yield return null;
        var icons=(Texture2D[])T("FestiveShop").GetField("icons",All).GetValue(null);
        Must(icons!=null && icons.Length==4,"four runtime thumbnails");
        for(int i=0;i<icons.Length;i++){
            Must(icons[i] && icons[i].width==128,"icon "+i);
            var rt=RenderTexture.GetTemporary(128,128,0,RenderTextureFormat.ARGB32);
            var old=RenderTexture.active;Graphics.Blit(icons[i],rt);RenderTexture.active=rt;
            var read=new Texture2D(128,128,TextureFormat.RGBA32,false);read.ReadPixels(new Rect(0,0,128,128),0,0);read.Apply(false);
            File.WriteAllBytes(Path.Combine(Output,"icon"+i+".png"),read.EncodeToPNG());Destroy(read);
            RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        }
        var art=Field(shop,"art");RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.38f,.40f);
        var l=new GameObject("QA light").AddComponent<Light>();l.type=LightType.Directional;l.color=new Color(1,.93f,.84f);l.intensity=1.25f;l.transform.rotation=Quaternion.Euler(30,18,0);l.cullingMask=1<<30;
        for(int i=0;i<4;i++){
            var m=(GameObject)Call(art,"Model",i,root.transform);m.transform.localPosition=Vector3.forward*2;m.transform.localRotation=Quaternion.Euler(0,14,-20);
            foreach(var child in m.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
            Must(m.GetComponentsInChildren<Collider>().Length==0 && m.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount>30, "held model "+i);
            Capture(m,"model"+i);
            if(i==3){Call(art,"Toast",m,1f);Capture(m,"toasted");Must(!File.ReadAllBytes(Path.Combine(Output,"model3.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(Output,"toasted.png"))),"raw and toasted renders differ");}
            DestroyImmediate(m);
        }
        Must(((Array)Field(shop,"slots")).Length==24,"bounded pool");
        foreach(var key in new[]{"popper","spark_ignite","spark_loop","confetti","marsh_toast","marshmallow"}){
            var clip=Resources.FindObjectsOfTypeAll<AudioClip>().FirstOrDefault(a=>a.name=="fx_festive_"+key);
            Must(clip && clip.channels==1 && clip.length>.05f, "loaded 3D audio "+key);
        }
        // Open the real popup offline. Only the announced number of SKUs is supplied by the fixture.
        var hp=new Harmony("starlight.test.stock");hp.Patch(T("FestiveShop").GetProperty("StockKinds",All).GetGetMethod(true),prefix:new HarmonyMethod(typeof(Probe).GetMethod("Four",All)));
        var venue=Activator.CreateInstance(T("VenueModel"),All,null,new object[]{new GameObject("QA estate")},null);
        Call(shop,"Bind",venue);
        var stall=new GameObject("Stall mount fixture");
        stall.transform.SetParent(((GameObject)Field(venue,"Root")).transform,false);
        Call(shop,"MountDisplay",stall.transform);
        Call(shop,"MountDisplay",stall.transform);
        Must(stall.transform.childCount==1 && stall.GetComponentsInChildren<MeshRenderer>(true).Length>=9,"one rack with eight samples");
        Must(!((GameObject)Field(venue,"Root")).transform.Find("Toasting fork"), "old fork absent");
        var native=T("NativeCabaretClient");
        void Prop(Type t,string key,string prefix){hp.Patch(t.GetProperty(key,All).GetGetMethod(true),prefix:new HarmonyMethod(typeof(Probe).GetMethod(prefix,All)));}
        Prop(native,"Festive","State");Prop(native,"FestiveTick","Tick");Prop(T("CabaretNetwork"),"Actor","Actor");
        hp.Patch(T("FestiveShop").GetMethod("TryHandPose",All),prefix:new HarmonyMethod(typeof(Probe).GetMethod("Grip",All)));
        var bag=new JObject{["actor"]=1,["counts"]=new JArray(1,1,1,1),["held"]=3,["toasted"]=false,["cooked"]=0,["roast_start"]=null};
        var events=new JArray();
        state=new JObject{["bags"]=new JArray(bag),["events"]=events,["fires"]=new JArray(new JArray(0,400,2)),["prices"]=new JArray(1,2,1,1)};clock=100;
        yield return null; yield return null;
        var hands=(IDictionary)Field(shop,"hands");Must(hands.Contains(1) && (int)Field(hands[1],"Kind")==3,"raw hand from snapshot");
        bag["roast_start"]=100;clock=170; yield return null;yield return null;
        Must((float)Field(hands[1],"Colour")>.4f && (float)Field(hands[1],"Colour")<.6f,"colour during roast");
        bag["roast_start"]=null;bag["cooked"]=1;bag["toasted"]=true;clock=250;yield return null;yield return null;
        Must((float)Field(hands[1],"Colour")==1f,"confirmed roast");
        bag["held"]=-1; bag["toasted"]=false; yield return null;yield return null;
        Must(hands.Count==0,"stowed hand cleared");
        bag["held"]=3;bag["toasted"]=true; yield return null;yield return null;
        bag["held"]=-1;bag["toasted"]=false;bag["cooked"]=0;bag["counts"][3]=0; yield return null;yield return null;
        var sources=root.GetComponentsInChildren<AudioSource>(true);
        Must(sources.Any(a=>a.clip && a.clip.name=="fx_festive_marsh_toast")&&sources.Count(a=>a.clip&&a.clip.name=="fx_festive_marshmallow")==1,"ready and bite cues, stow silent");
        events.Add(Event(1,0,250,375));events.Add(Event(2,2,250,375));events.Add(Event(3,1,250,850));events.Add(Event(4,0,100,258));
        yield return null; yield return null;
        var slots=((Array)Field(shop,"slots")).Cast<object>().Where(v=>((GameObject)Field(v,"Root")).activeSelf).ToArray();
        Must(slots.Length==3,"three distinct effects, stale burst skipped");
        foreach(var slot in slots){
            int k=(int)Field(slot,"Kind");var fx=(ParticleSystem)Field(slot,"Fx");var audio=(AudioSource)Field(slot,"Sound");
            Must(audio.clip.name==new[]{"fx_festive_popper","fx_festive_spark_loop","fx_festive_confetti"}[k] && audio.spatialBlend==1 && audio.loop==(k==1) && (k==1||fx.particleCount>0),"sound and particles "+k);
        }
        clock=851;events.Clear();yield return null;yield return null;
        Must(!((Array)Field(shop,"slots")).Cast<object>().Any(v=>((GameObject)Field(v,"Root")).activeSelf),"all effects expired");
        var drinks=Activator.CreateInstance(T("CabaretDrinks"),All,null,new[]{venue},null);
        T("CabaretStallMenu").GetMethod("Open",All).Invoke(null,new[]{drinks});
        yield return null; yield return null;
        var menu=T("CabaretStallMenu").GetField("shown",All).GetValue(null);
        var cards=(MenuButton[])Field(menu,"cards");
        Must(cards.Length==10 && cards.All(c=>c.GetComponentInChildren<UnityEngine.UI.RawImage>().texture!=null),"ten pictured shop cards");
        var names=cards.Select(x=>x.GetComponentInChildren<TMPro.TextMeshProUGUI>().text).ToArray();Debug.Log("FESTIVE MENU "+string.Join(" | ",names));
        state=null;
        Call(menu,"Leave");
        hp.UnpatchSelf();
        ((IDisposable)drinks).Dispose();Destroy(root);((IDisposable)venue).Dispose();yield return null;yield return null;
        File.WriteAllText(Path.Combine(Output,"pass.txt"),"Offline R.E.P.O. model, icon, audio and menu checks passed.");passed=true;Debug.Log("FESTIVE ALL PASS");
    }
    IEnumerator Start(){
        var c=Check();while(true){bool more;try{more=c.MoveNext();}catch(Exception ex){Debug.LogError("FESTIVE FAIL "+ex);break;}if(!more)break;yield return c.Current;}
        yield return null;busy=false;Application.Quit(passed?0:1);
    }
}
