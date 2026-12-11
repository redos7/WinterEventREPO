using System;
using System.Linq;
using UnityEngine;
namespace StarlightCabaret {
 internal sealed class StageProps:IDisposable {
  readonly StagePropModels models=new StagePropModels();readonly Transform root,mic,booth;readonly Light boothKey,boothWash;readonly GameObject stand;readonly Material brass,cableMat;readonly LineRenderer wire;
  readonly Vector3[] rope=new Vector3[49],previous=new Vector3[49];int lastOwner=-1;float nextRope;
  // The booth's turntables and meters (2.17): the platters turn while somebody plays, the needles follow the DJ's sound.
  readonly Transform[] platters=new Transform[2],needles=new Transform[2];readonly float[] swing=new float[2],spin=new float[2],turned=new float[2];Light deskLamp;
  // 2.19: the mixer's crossfader and a small lit display on the desk's front, toward the hall: what is playing.
  Transform faderKnob;TMPro.TextMeshPro display;Material glass,ivory;string displayed;float knob=.5f;
  static readonly Vector3 BoothHome=new Vector3(-2.2f,.47f,4.85f);
  Light Lamp(string name,Vector3 local,Color colour,float power,float range){var g=new GameObject(name);g.transform.SetParent(booth,false);g.transform.localPosition=local;var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=colour;l.intensity=power;l.range=range;l.shadows=LightShadows.None;return l;}
  Transform Mount(string name,Vector3 pos){var g=new GameObject(name);g.transform.SetParent(root,false);g.transform.localPosition=pos;return g.transform;}
  // A subwoofer box in the stage cabinet's manner: dark lacquered wood, black cloth over the front, a brass frame round
  // the cloth and a brass ring where the cone is.
  internal const float SubHeight=.52f;Material wood,cloth;
  void Subwoofer(Transform at){const float w=.56f,d=.5f,h=SubHeight;
   Part("Subwoofer cabinet",PrimitiveType.Cube,new Vector3(0,h/2,.02f),new Vector3(w,h,d),at,wood);
   Part("Subwoofer cloth",PrimitiveType.Cube,new Vector3(0,h/2,-d/2+.012f),new Vector3(w-.05f,h-.05f,.012f),at,cloth);
   foreach(var y in new[]{.02f,h-.02f})Metal("Subwoofer trim",PrimitiveType.Cube,new Vector3(0,y,-d/2+.005f),new Vector3(w,.018f,.014f),at);
   foreach(var x in new[]{-w/2+.01f,w/2-.01f})Metal("Subwoofer trim",PrimitiveType.Cube,new Vector3(x,h/2,-d/2+.005f),new Vector3(.018f,h,.014f),at);
   Metal("Subwoofer ring",PrimitiveType.Cylinder,new Vector3(0,h/2,-d/2+.001f),new Vector3(.36f,.004f,.36f),at).transform.localRotation=Quaternion.Euler(90,0,0);
}
  GameObject Part(string name,PrimitiveType type,Vector3 pos,Vector3 size,Transform parent,Material material){var g=Metal(name,type,pos,size,parent);g.GetComponent<Renderer>().sharedMaterial=material;return g;}
  GameObject Metal(string name,PrimitiveType type,Vector3 pos,Vector3 size,Transform parent){var g=GameObject.CreatePrimitive(type);g.name=name;UnityEngine.Object.Destroy(g.GetComponent<Collider>());g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=brass;return g;}
  internal StageProps(Transform root){this.root=root;
   var old=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Cabaret ribbon microphone");old.GetComponent<MeshFilter>().sharedMesh=null;
   brass=new Material(WardrobeModels.LitShader()){color=new Color(.48f,.31f,.12f)};brass.SetFloat("_Metallic",.7f);brass.SetFloat("_Glossiness",.6f);
   // The booth stands on the stage, audience's left of the microphone; on the Event Server it stands where the
   // server puts the DJ (Frame), so the two can never disagree, whatever build the backend is.
   booth=Mount("DJ booth",BoothHome);var desk=models.Create(0,booth);
   platters[0]=models.Part(0,"platter_l",desk);platters[1]=models.Part(0,"platter_r",desk);needles[0]=models.Part(0,"needle_l",desk);needles[1]=models.Part(0,"needle_r",desk);
   Debug.Log("[Starlight Cabaret] DJ booth parts: platters "+platters.Count(p=>p)+", needles "+needles.Count(p=>p));
   BuildDeskParts(desk.transform);
   var lampAt=models.Marker(0,"lamp_light");if(lampAt.HasValue){var g=new GameObject("DJ desk lamp");g.transform.SetParent(desk.transform,false);g.transform.localPosition=lampAt.Value;deskLamp=g.AddComponent<Light>();deskLamp.type=LightType.Point;deskLamp.color=new Color(1f,.82f,.55f);deskLamp.intensity=.7f;deskLamp.range=1.4f;deskLamp.shadows=LightShadows.None;}
   boothKey=Lamp("DJ booth key light",new Vector3(0,2.15f,.75f),new Color(1f,.86f,.66f),1.5f,2.9f);
   boothWash=Lamp("DJ booth wash",new Vector3(0,.5f,-1.0f),new Color(1f,.36f,.58f),1.0f,2.6f);
   // 2.18: the mains stand on their subwoofers, a ground stack either side of the stage (StagePA.SubAt).
   wood=new Material(WardrobeModels.LitShader()){color=new Color(.16f,.09f,.055f)};wood.SetFloat("_Glossiness",.55f);cloth=new Material(WardrobeModels.LitShader()){color=new Color(.035f,.03f,.035f)};cloth.SetFloat("_Glossiness",.05f);
   for(int side=-1;side<=1;side+=2){Subwoofer(Mount("Cabaret subwoofer",new Vector3(side*3.8f,0,4.5f)));var speaker=Mount("Cabaret loudspeaker",new Vector3(side*3.8f,SubHeight,4.5f));models.Create(2,speaker);}
   // The front fills: the stage's cabinet made small, on the stage lip, tipped down to the front tables.
   foreach(var channel in StagePA.Hall){if(!channel.name.StartsWith("fill"))continue;var fill=Mount("Cabaret front fill",new Vector3(channel.at.x,.47f,channel.at.z));
    var cabinet=new GameObject("Front fill cabinet").transform;cabinet.SetParent(fill,false);cabinet.localRotation=Quaternion.Euler(-10,0,0);cabinet.localScale=Vector3.one*.3f;models.Create(2,cabinet);}
   // 2.18: the surrounds (StagePA.Hall), the stage's cabinet made small: each hangs on a brass arm from a side post or
   // the back wall's bronze band, tipped down to the tables.
   foreach(var channel in StagePA.Hall){if(channel.at.y<2)continue;var facing=StagePA.Facing(channel.at);
    float wall=Mathf.Abs(channel.at.x)>6?7.21f-Mathf.Abs(channel.at.x):channel.at.z+7.32f,arm=wall-.1f;
    var bracket=Mount("Cabaret wall loudspeaker",channel.at-facing*wall);bracket.localRotation=Quaternion.LookRotation(-facing);
    Metal("Loudspeaker wall plate",PrimitiveType.Cube,new Vector3(0,0,-.01f),new Vector3(.13f,.24f,.02f),bracket);
    Metal("Loudspeaker arm",PrimitiveType.Cylinder,new Vector3(0,0,-arm/2),new Vector3(.036f,arm/2,.036f),bracket).transform.localRotation=Quaternion.Euler(90,0,0);
    var cabinet=new GameObject("Wall loudspeaker cabinet").transform;cabinet.SetParent(bracket,false);cabinet.localPosition=new Vector3(0,0,-wall);cabinet.localRotation=Quaternion.Euler(-12,0,0);cabinet.localScale=Vector3.one*.42f;
    var pivot=new GameObject("Cabinet pivot").transform;pivot.SetParent(cabinet,false);pivot.localPosition=new Vector3(0,-.725f,0);models.Create(2,pivot);}
   var baseMount=Mount("Portable microphone dock",new Vector3(0,.476f,4.95f));stand=baseMount.gameObject;
   Metal("Microphone stand base",PrimitiveType.Cylinder,Vector3.up*.025f,new Vector3(.32f,.025f,.32f),baseMount);
   Metal("Microphone stand pole",PrimitiveType.Cylinder,Vector3.up*.60f,new Vector3(.025f,.60f,.025f),baseMount);
   mic=Mount("Host handheld microphone",new Vector3(0,1.70f,4.95f));models.Create(1,mic);mic.localRotation=Quaternion.Euler(12,180,0);
   var cable=Mount("Microphone trailing cable",Vector3.zero);wire=cable.gameObject.AddComponent<LineRenderer>();cableMat=new Material(Shader.Find("Sprites/Default")){color=new Color(.035f,.028f,.032f)};wire.sharedMaterial=cableMat;wire.startWidth=wire.endWidth=.012f;wire.positionCount=rope.Length;wire.useWorldSpace=true;wire.numCornerVertices=2;wire.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
  internal void Frame(){
   // Booth: behind it the DJ, 0.85 m body centre above the floor it stands on and a metre back from the desk's middle.
   var stage=NativeCabaretClient.World?["stage_roles"];var spot=stage?["dj_position"] as Newtonsoft.Json.Linq.JArray;
   var home=spot!=null&&spot.Count==3?new Vector3((float)spot[0],(float)spot[1],(float)spot[2])-root.position+new Vector3(0,-.85f,-1.0f):BoothHome;
   if((booth.localPosition-home).sqrMagnitude>1e-6f)booth.localPosition=home;
   // The wash breathes while someone is playing; an empty booth keeps a low glow.
   bool playing=NativeCabaretClient.World?["players"]?.Any(p=>(bool?)p["role"]?["at_desk"]==true)==true;float t=Time.time;
   boothWash.intensity=playing?1.25f+.55f*Mathf.Sin(t*2.1f):.55f;boothWash.color=playing?Color.Lerp(new Color(1f,.30f,.55f),new Color(.35f,.75f,1f),.5f+.5f*Mathf.Sin(t*.37f)):new Color(1f,.42f,.5f);
   boothKey.intensity=playing?1.7f:1.15f;
   Deck(playing);
   int owner=(int?)NativeCabaretClient.World?["stage_roles"]?["microphone"]??0;var p=StageRoles.Player(owner);bool held=owner>0&&p!=null;
   if(held){bool mine=owner==CabaretNetwork.Actor;var mount=mine?(Camera.main?Camera.main.transform:null):NativeCabaretClient.FindGuest(owner);if(mount){mic.position=mount.TransformPoint(mine?new Vector3(.22f,-.24f,.40f):new Vector3(.22f,1.10f,.32f));mic.rotation=mount.rotation*Quaternion.Euler(-20,180,0);}}
   else{mic.localPosition=new Vector3(0,1.70f,4.95f);mic.localRotation=Quaternion.Euler(12,180,0);}
   mic.gameObject.SetActive(!held||(bool?)p?["role"]?["hidden"]!=true);
   Vector3 a=root.TransformPoint(new Vector3(0,.50f,6.8f)),b=mic.position;
   if(lastOwner!=owner){lastOwner=owner;for(int i=0;i<rope.Length;i++)previous[i]=rope[i]=Vector3.Lerp(a,b,i/(float)(rope.Length-1));}
   if(Time.unscaledTime<nextRope)return;nextRope=Time.unscaledTime+1f/30;
   for(int i=1;i<rope.Length-1;i++){var v=rope[i];rope[i]+=(rope[i]-previous[i])*.92f+Physics.gravity*(1f/900);previous[i]=v;}
   float segment=(Vector3.Distance(a,b)+1.1f)/(rope.Length-1);
   for(int iter=0;iter<6;iter++){rope[0]=a;rope[rope.Length-1]=b;for(int i=0;i<rope.Length-1;i++){var delta=rope[i+1]-rope[i];float length=delta.magnitude;if(length<.00001f)continue;var correction=delta*((length-segment)/length*.5f);if(i>0)rope[i]+=correction;if(i+1<rope.Length-1)rope[i+1]-=correction;}}
   for(int i=1;i<rope.Length-1;i++){if(Physics.Raycast(rope[i]+Vector3.up*.5f,Vector3.down,out var hit,1.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y>.5f&&rope[i].y<hit.point.y+.012f)rope[i].y=hit.point.y+.012f;}
   rope[0]=a;rope[rope.Length-1]=b;wire.SetPositions(rope);
  }
  // Measured on DjBooth.glb (the body's own space): the mixer's top is 0.967 m up between z -0.1 and 0.18 (the DJ's
  // side is +z); the desk's front, toward the hall, is at z -0.49 in its middle 0.3 m and curves back to -0.42 at 0.6 m.
  void BuildDeskParts(Transform body){
   glass=new Material(Shader.Find("Sprites/Default")){color=new Color(.02f,.025f,.035f,1),renderQueue=2000};
   ivory=new Material(WardrobeModels.LitShader()){color=new Color(.86f,.80f,.66f)};ivory.SetFloat("_Glossiness",.5f);
   var slot=Metal("Crossfader slot",PrimitiveType.Cube,new Vector3(0,.969f,.13f),new Vector3(.13f,.004f,.012f),body);slot.GetComponent<Renderer>().sharedMaterial=glass;
   faderKnob=Part("Crossfader knob",PrimitiveType.Cube,new Vector3(0,.977f,.13f),new Vector3(.016f,.014f,.024f),body,ivory).transform;
   Metal("Display frame",PrimitiveType.Cube,new Vector3(0,.80f,-.497f),new Vector3(.50f,.105f,.012f),body);
   var face=Metal("Display glass",PrimitiveType.Cube,new Vector3(0,.80f,-.504f),new Vector3(.47f,.082f,.004f),body);face.GetComponent<Renderer>().sharedMaterial=glass;
   var go=new GameObject("Now playing");go.transform.SetParent(body,false);go.transform.localPosition=new Vector3(0,.80f,-.508f);
   display=go.AddComponent<TMPro.TextMeshPro>();var font=Resources.FindObjectsOfTypeAll<TMPro.TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);if(font)display.font=font;
   // A fixed size (4 cm capitals): sized to its box the text came out a metre tall. Twenty letters fill the glass.
   display.rectTransform.sizeDelta=new Vector2(.45f,.07f);display.enableAutoSizing=false;display.fontSize=.38f;display.alignment=TMPro.TextAlignmentOptions.Center;
   display.textWrappingMode=TMPro.TextWrappingModes.NoWrap;display.overflowMode=TMPro.TextOverflowModes.Overflow;display.richText=false;display.text="";
   // 2.25 lettering: a small gilt plate on the booth's front under the display (the generated model's own sign was dropped).
   try{FestiveLettering.Plaque(body,"dj booth",Treatment.Gilt,new Vector3(0,.60f,-.505f),Vector3.back,new Vector2(.46f,.13f),"ДИДЖЕЙ","DJ booth plaque",deco:Ornament.None);}catch(Exception e){Debug.LogWarning("[Starlight Cabaret] DJ plaque: "+e.Message);}
  }
  /// What the booth shows now (for the probe): the title on its display, the decks turning, the crossfader.
  internal static string Shown{get;private set;}=""; 
  void Deck(bool playing){
   float dt=Time.deltaTime;
   // What the desk plays: the DJ's own mixer at once on the DJ's own screen, else what the server says (2.19's
   // dj_track); from a 2.18 server only that somebody is at the desk, and both records turn as they did.
   var stage=NativeCabaretClient.World?["stage_roles"] as Newtonsoft.Json.Linq.JObject;var mix=DjMixer.Live;int decks;float fader;string title;
   if(DjDeck.KeysActive&&mix!=null){decks=(mix.A.Playing?1:0)|(mix.B.Playing?2:0);fader=mix.Fader;title=DjDeck.OnAir;}
   else if(stage!=null&&stage.ContainsKey("dj_track")){var t=stage["dj_track"] as Newtonsoft.Json.Linq.JObject;decks=(int?)t?["decks"]??0;fader=((int?)t?["fader"]??50)/100f;title=(string)t?["title"]??"";}
   else{decks=playing?3:0;fader=.5f;title="";}
   // 33⅓ turns a minute, clockwise from above; each deck's record runs up in a second and down in three.
   for(int i=0;i<2;i++){bool on=(decks>>i&1)!=0;spin[i]=Mathf.MoveTowards(spin[i],on?200f:0f,dt*(on?200f:67f));turned[i]=Mathf.Repeat(turned[i]+spin[i]*dt,360f);if(platters[i])platters[i].localRotation=Quaternion.Euler(0,turned[i]+i*137f,0);}
   // The crossfader's knob slides to the deck the hall hears (a fade over seconds is seen moving).
   knob=Mathf.Lerp(knob,fader,1-Mathf.Exp(-dt*12));if(faderKnob)faderKnob.localPosition=new Vector3(Mathf.Lerp(-.05f,.05f,knob),.977f,.13f);
   // The display: the title, sliding along when it is longer than the glass.
   string text=title.Length==0?"· · ·":title.Length<=20?title:(title+"   ·   "+title).Substring((int)(Time.time*4)%(title.Length+7),20);
   if(display&&text!=displayed){displayed=text;display.text=text;display.color=title.Length==0?new Color(.35f,.3f,.22f):new Color(1f,.74f,.32f);}
   Shown=(title.Length==0?"-":title)+" | decks "+decks+" | fader "+fader.ToString("F2")+" | spin "+spin[0].ToString("F0")+"/"+spin[1].ToString("F0")+" | knob x "+(faderKnob?faderKnob.localPosition.x.ToString("F3"):"none");
   // The meters read the DJ as everybody hears them (the same measure as the DJ's own level on the screen):
   // quick to rise, slow to fall, the right a hair behind the left. At rest the needles lie to the hall's left.
   int dj=0;var players=NativeCabaretClient.World?["players"] as Newtonsoft.Json.Linq.JArray;if(players!=null)foreach(var p in players)if((bool?)p["role"]?["at_desk"]==true){dj=(int?)p["actor"]??0;break;}
   var voice=NativeCabaretVoice.Current;float level=dj>0&&voice?voice.LevelOf(dj):0,db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
   for(int i=0;i<2;i++){float want=now*(i==0?1f:.93f+.07f*Mathf.Sin(Time.time*5.3f));swing[i]=Mathf.Lerp(swing[i],want,1-Mathf.Exp(-dt*(want>swing[i]?(i==0?20f:16f):3.2f)));if(needles[i])needles[i].localRotation=Quaternion.Euler(0,0,Mathf.Lerp(48f,-48f,swing[i]));}
   if(deskLamp)deskLamp.intensity=playing?.85f:.55f;
  }
  public void Dispose(){models.Dispose();if(glass)UnityEngine.Object.Destroy(glass);if(ivory)UnityEngine.Object.Destroy(ivory);if(brass)UnityEngine.Object.Destroy(brass);if(wood)UnityEngine.Object.Destroy(wood);if(cloth)UnityEngine.Object.Destroy(cloth);if(cableMat)UnityEngine.Object.Destroy(cableMat);}
 }
}
