using System;using System.IO;using System.Linq;using HarmonyLib;using UnityEngine;using UnityEngine.UI;using Newtonsoft.Json.Linq;using Photon.Realtime;
static class ScreenViewChecks {
 static object owner;static int stage,me;static float at,began;static string control;static double before;static bool plex;
 static string Dir=>"Z:/Users/server/.openclaw/workspace/tmp/screen-controls/";
 static Type T(string n)=>Types.By("StarlightCabaret."+n);
 static object F(object o,string n)=>AccessTools.Field(o.GetType(),n).GetValue(o);
 static JObject State=>(JObject)F(owner,"state");static JObject Play=>State?["screen_play"] as JObject;
 static string ID=>plex?"plex0000000011":(Environment.GetEnvironmentVariable("RED_SCREEN_YOUTUBE")??"SyncCheck01");
 static void Check(bool ok,string why){if(!ok)throw new Exception("SCREEN UI FAIL "+why);Debug.Log("SCREEN UI PASS "+why);}
 static void Next(){stage++;at=Time.realtimeSinceStartup;}
 static void Command(JObject c)=>AccessTools.Method(T("NativeCabaretClient"),"QuestAction").Invoke(null,new object[]{new JObject{{"action","screen"},{"command",c}}});
 static void Call(string method,params object[] args)=>AccessTools.Method(T("ScreenConsole"),method).Invoke(null,args);
 static MenuButton Button(string label)=>MenuPagePopUp.instance.GetComponentsInChildren<MenuButton>(false).FirstOrDefault(b=>b.GetComponentInChildren<TMPro.TextMeshProUGUI>(true).text==label);
 static void Click(string label){var b=Button(label);Check(b,"button visible: "+label);b.GetComponent<Button>().onClick.Invoke();}
 static RectTransform Timeline()=>MenuPagePopUp.instance.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r=>r.name=="Video timeline");
 static void Pointer(RectTransform r,float fraction=.5f)=>AccessTools.Method(typeof(DjDeskViewChecks),"Pointer").Invoke(null,new object[]{r,fraction});
 static void Down(bool down)=>AccessTools.Method(typeof(DjDeskViewChecks),"PointerButton").Invoke(null,new object[]{down});
 static void Shot(string label)=>ScreenCapture.CaptureScreenshot(Dir+(plex?"plex-":"youtube-")+label+".png");
 static double Media=>(double)AccessTools.Field(T("ScreenVideo"),"Media").GetValue(null);
 internal static void Begin(object o){owner=o;stage=0;began=at=Time.realtimeSinceStartup;plex=Environment.GetEnvironmentVariable("RED_SCREEN_PLEX")!=""&&Environment.GetEnvironmentVariable("RED_SCREEN_PLEX")!=null;me=((LoadBalancingClient)F(o,"client")).LocalPlayer.ActorNumber;var args=Environment.GetCommandLineArgs();control=args[Array.IndexOf(args,"--red-role-control")+1];Directory.CreateDirectory(Dir);
  new Harmony("probe.screencontrols").Unpatch(AccessTools.Method(typeof(InputManager),"FixedUpdate"),AccessTools.Method(typeof(NativeDiagnosticNoInput),"Prefix"));
 }
 internal static void Frame(){if(owner==null||OutdoorViewChecks.Done)return;float age=Time.realtimeSinceStartup-at;if(Time.realtimeSinceStartup-began>240)throw new Exception("SCREEN UI timeout "+stage+" media "+Media);
  switch(stage){
   case 0:if(age<5)return;var path=Path.Combine(control,"inbox",Guid.NewGuid()+".json");File.WriteAllText(path+".tmp",new JObject{{"action","role"},{"room",NativeViewProbe.ProbeRoom},{"app","99515094-45b7-4c98-ab70-a448c548c83d"},{"version","v0.5.4.net3.native1"},{"actor",me},{"role","host"}}.ToString());File.Move(path+".tmp",path);Next();break;
   case 1:if(age<3)return;Command(plex?new JObject{{"do","film"},{"id",ID}}:new JObject{{"do","add"},{"link","https://youtu.be/"+ID}});Next();break;
   case 2:var q=State?["screen"]?["queue"]?.FirstOrDefault(x=>(string)x["id"]==ID);if((string)q?["state"]!="ready")return;Command(new JObject{{"do","show"},{"item",(int)q["item"]}});Next();break;
   case 3:if(Media<1)return;Command(new JObject{{"do","pause"}});MenuManager.instance.PageOpen(MenuPageIndex.Escape);Next();break;
   case 4:if(age<1)return;AccessTools.Method(T("QuestConsole"),"Open").Invoke(null,new object[]{"host"});Next();break;
   case 5:if(age<1)return;Click(plex?"Фильмы":"Экран");Next();break;
   case 6:if(age<1)return;Check(Timeline()&&Timeline().rect.width>500,"timeline visible and full width");Pointer(Timeline(),plex?.42f:.2f);Shot("controls");Next();break;
   case 7:if(age<.5f)return;Down(true);Next();break;
   case 8:if(age<.5f)return;Pointer(Timeline(),plex?.43f:.25f);Next();break;
   case 9:if(age<.5f)return;Down(false);Next();break;
   case 10:if(age<2)return;before=(double)Play["at"];Check(before>(plex?3000:3),"real mouse drag seeks "+before);Check((bool)Play["playing"]==false,"seeking preserves pause");Pointer((RectTransform)Button("+10 с").transform);Next();break;
   case 11:if(age<.5f)return;Down(true);Next();break;
   case 12:if(age<.5f)return;Down(false);Next();break;
   case 13:if(age<1)return;Check((double)Play["at"]>before+9,"physical +10s button works");Click("К времени…");Next();break;
   case 14:if(age<1)return;var input=MenuPagePopUpTextInput.instance;Check(input&&input.gameObject.activeInHierarchy,"exact time prompt opens");AccessTools.Field(typeof(MenuTextInput),"textCurrent").SetValue(input.menuTextInput,plex?"1:00:00":"0:05");input.ButtonEventConfirm();Next();break;
   case 15:if(age<1)return;Check(Math.Abs((double)Play["at"]-(plex?3600:5))<.1,"exact time accepted, including hour on film");Check(Timeline(),"returns to timeline after prompt");Shot("after-seek");Click("Продолжить");Next();break;
   case 16:if(Media<(plex?3601:6)||age<3)return;Check((bool)Play["playing"],"decoded playback resumes at requested position");if(plex&&Button("Страница →")){Click("Страница →");Next();}else{stage=18;at=Time.realtimeSinceStartup;}break;
   case 17:if(age<1)return;Check(Timeline()&&Button("Пауза")&&Button("К времени…"),"player stays visible on next library page");Shot("page-two");Next();break;
   case 18:Command(new JObject{{"do","stop"}});MenuManager.instance.PageCloseAll();Debug.Log("SCREEN UI CHECKS COMPLETE "+(plex?"Plex":"YouTube"));OutdoorViewChecks.Done=true;break;
  }
 }
}
