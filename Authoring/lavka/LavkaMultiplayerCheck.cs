// Test DLL only. Run in two isolated players alongside check_multiplayer.py.
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;

[BepInPlugin("starlight.test.lavkamulti","Lavka multiplayer check","1.0.0")]
[BepInDependency("winterevent.starlightcabaret")]
public class LavkaMultiplayerCheck : BaseUnityPlugin
{
    const BindingFlags All = BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static JObject state, order;
    static int actor;
    bool done;
    Assembly asm;
    Type T(string name) => asm.GetType("StarlightCabaret."+name,true);
    object Call(object o,string name,params object[] args) => o.GetType().GetMethod(name,All).Invoke(o,args);
    void Set(object o,string name,object value) => o.GetType().GetField(name,All).SetValue(o,value);

    // Keep the menu, prop definitions, stock logic and sale detector in the release DLL.
    // Relay the two outbound command paths and inject the same room snapshot in both players.
    static bool World(ref JObject __result){__result=state;return false;}
    static bool Festive(ref JObject __result){__result=state?["festive"] as JObject;return false;}
    static bool Drinks(ref JArray __result){__result=state?["drinks"] as JArray;return false;}
    static bool Tokens(ref int __result){
        __result=state==null?0:(int)state["players"].Single(p=>(int)p["actor"]==actor)["tokens"];
        return false;
    }
    static bool Implements(string what,ref bool __result){
        __result=state?["implemented"]?.Any(s=>(string)s==what)==true;return false;
    }
    static bool PropAction(JObject value){
        if(order!=null)throw new InvalidOperationException("Duplicate order");
        order=value;return false;
    }
    static bool Send(JObject payload)=>PropAction((JObject)payload["value"]);
    static bool Leave()=>false;
    void Awake(){Application.wantsToQuit+=()=>done;Application.runInBackground=true;}
    IEnumerator Start(){
        var run=Run();
        while(true){
            try{if(!run.MoveNext())break;}
            catch(Exception e){File.WriteAllText("lavka.error",e.ToString());break;}
            yield return run.Current;
        }
        done=true;Application.Quit();
    }
    IEnumerator Run(){
        while(Time.realtimeSinceStartup<19)yield return null;
        Time.timeScale=1;
        asm=Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        var client=T("NativeCabaretClient");
        var hp=new Harmony("starlight.test.lavkamulti");
        foreach(string name in new[]{"World","Festive","Drinks","Tokens","Implements","Send","PropAction","Leave"}){
            var type=name=="Leave"?T("CabaretStallMenu"):client;
            hp.Patch(type.GetProperty(name,All)?.GetGetMethod(true)??type.GetMethod(name,All),
                prefix:new HarmonyMethod(typeof(LavkaMultiplayerCheck).GetMethod(name,All)));
        }
        var root=new GameObject("Starlight Cabaret");root.SetActive(false);
        root.transform.position=new Vector3(0,0,-68);
        var venue=Activator.CreateInstance(T("VenueModel"),All,null,new object[]{root},null);
        Call(root.AddComponent(T("Grounds")),"Bind",venue);
        var shop=root.AddComponent(T("FestiveShop"));Call(shop,"Bind",venue);
        var props=(Behaviour)root.AddComponent(T("NativeProps"));props.enabled=false;
        root.SetActive(true);
        for(int i=0;i<18;i++)yield return null;
        Call(venue,"SetVisible",true);
        var life=root.GetComponentInChildren(T("MarketStallLife"),true);
        var board=(TMP_Text)life.GetType().GetField("menu",All).GetValue(life);
        var page=new GameObject("Test purchase page");page.SetActive(false);
        var menu=page.AddComponent(T("CabaretStallMenu"));
        Set(menu,"drinks",Activator.CreateInstance(T("CabaretDrinks"),All,null,new[]{venue},null));
        TextMeshProUGUI Label(){
            var go=new GameObject("Note",typeof(RectTransform));go.transform.SetParent(page.transform);
            return go.AddComponent<TextMeshProUGUI>();
        }
        var notes=Enumerable.Range(0,11).Select(i=>Label()).ToArray();
        Set(menu,"kinds",notes.Length);Set(menu,"purse",Label());Set(menu,"notes",notes);
        File.WriteAllText("lavka.ready",asm.GetName().Version.ToString());
        for(int i=0;;i++){
            string path="lavka."+i;
            float deadline=Time.realtimeSinceStartup+180;
            while(!File.Exists(path+".in")){
                if(Time.realtimeSinceStartup>deadline)throw new TimeoutException(path);
                yield return null;
            }
            var request=JObject.Parse(File.ReadAllText(path+".in"));
            if((bool?)request["stop"]==true)yield break;
            actor=(int)request["actor"];
            if(i==0)Call(props,"Build",request["defs"].ToString());
            state=(JObject)request["state"];
            Call(life,"Sales");Call(life,"UpdateBoard");Call(menu,"Refresh");
            order=null;
            if(request["buy"]!=null)Call(menu,"Buy",(int)request["buy"]);
            var response=new JObject{
                ["order"]=order,["wallet"]=(int)client.GetProperty("Tokens",All).GetValue(null),
                ["rings"]=(int)life.GetType().GetProperty("Rung",All).GetValue(null),
                ["board"]=board.text,["notes"]=new JArray(notes.Select(n=>n.text)),
                ["stock"]=new JArray(Enumerable.Range(0,5).Select(k=>(int)Call(shop,"StockLeft",k)))
            };
            File.WriteAllText(path+".tmp",response.ToString());File.Move(path+".tmp",path+".out");
        }
    }
}
