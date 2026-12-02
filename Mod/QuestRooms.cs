using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    // What a quest room shows and how a player acts in it. The server judges
    // every puzzle; this only presents its public state (boards, labels, the
    // light beam, tile map) and sends button presses.
    //
    // Text on screen goes through the game's own HUD: the FOCUS line for the
    // running room, the big centre message for starts and results, and the item
    // prompt for things that can be pressed.
    [DefaultExecutionOrder(15600)]
    internal sealed class QuestRooms : MonoBehaviour
    {
        sealed class Label{internal TextMeshPro Text;internal string Last;}
        sealed class View
        {
            internal string Id,Title,Type;internal JObject Def;internal Label Board;internal Label[] Marks=Array.Empty<Label>();
            internal Vector3[] Points=Array.Empty<Vector3>();internal LineRenderer Beam;internal Renderer[] Tiles=Array.Empty<Renderer>();internal int Limit;
        }
        static readonly string[] Letters={"A","B","C","D","E","F","G","H","J","K","L","M"};
        static readonly Dictionary<string,(string name,Color color)> Kinds=new Dictionary<string,(string,Color)>
        {
            {"parcel_red",("КРАСНЫЕ",new Color(.85f,.16f,.14f))},{"parcel_green",("ЗЕЛЁНЫЕ",new Color(.2f,.65f,.3f))},{"parcel_blue",("СИНИЕ",new Color(.25f,.45f,.9f))},{"parcel_gold",("ЗОЛОТЫЕ",new Color(.92f,.74f,.25f))},
            {"gear_1",("САМАЯ МАЛАЯ",new Color(.9f,.75f,.4f))},{"gear_2",("МАЛАЯ",new Color(.9f,.75f,.4f))},{"gear_3",("БОЛЬШАЯ",new Color(.9f,.75f,.4f))},{"gear_4",("САМАЯ БОЛЬШАЯ",new Color(.9f,.75f,.4f))},
        };
        internal static QuestRooms Instance;
        View[] views=Array.Empty<View>();JObject built;Transform holder;TMP_FontAsset font;Material tileSafe,tilePlain,beamMaterial;
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        int minutes=-1,results=-1;ulong struck;string banner;float bannerUntil;Color bannerColor=Color.white;
        void Awake(){Instance=this;}
        void OnDestroy(){if(Instance==this)Instance=null;Clear();}
        void Clear(){foreach(var o in owned)if(o)Destroy(o);owned.Clear();if(holder)Destroy(holder.gameObject);holder=null;views=Array.Empty<View>();built=null;minutes=results=-1;struck=0;}
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        Label Text(string name,Vector3 position,Vector3 normal,Vector2 size,float max,Color color)
        {
            var go=new GameObject(name);go.transform.SetParent(holder,true);go.transform.position=position+normal*.03f;go.transform.rotation=Quaternion.LookRotation(-normal,Vector3.up);
            var text=go.AddComponent<TextMeshPro>();if(font)text.font=font;text.rectTransform.sizeDelta=size;text.alignment=TextAlignmentOptions.Center;text.enableAutoSizing=true;text.fontSizeMin=.4f;text.fontSizeMax=max;
            text.color=color;text.richText=true;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Truncate;text.text="";
            return new Label{Text=text};
        }
        static void Set(Label label,string value,Color? color=null){if(label==null||!label.Text)return;if(color.HasValue&&label.Text.color!=color.Value)label.Text.color=color.Value;if(label.Last==value)return;label.Last=value;label.Text.text=value;}
        void Build(JObject defs)
        {
            Clear();built=defs;
            // Everything this component shows lives under its own node: the component itself sits on the venue root.
            holder=new GameObject("Quest rooms").transform;holder.SetParent(transform,false);
            font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);
            var lit=Shader.Find("Sprites/Default");
            tileSafe=new Material(lit){color=new Color(.25f,1f,.45f,.5f)};tilePlain=new Material(lit){color=new Color(1f,.9f,.7f,.05f)};beamMaterial=new Material(lit){color=new Color(1f,.92f,.6f,.9f)};owned.Add(tileSafe);owned.Add(tilePlain);owned.Add(beamMaterial);
            var list=new List<View>();
            foreach(JObject room in (JArray)defs["rooms"])
            {
                var puzzle=(JObject)room["puzzle"];var b=(JArray)room["board"];float yaw=(float)b[3]*Mathf.Deg2Rad;var normal=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
                var view=new View{Id=(string)room["id"],Title=(string)room["title"],Type=(string)puzzle["type"],Def=room,Limit=(int)room["limit"]};
                view.Board=Text("Quest board • "+view.Id,new Vector3((float)b[0],(float)b[1],(float)b[2]),normal,new Vector2(2.0f,1.05f),1.6f,new Color(.93f,.9f,.8f));
                var centre=V(room["center"]);
                Label Mark(Vector3 at,float size=.5f)=>Text("Quest mark • "+view.Id,at,(new Vector3(centre.x,at.y,centre.z)-at).sqrMagnitude>.01f?(new Vector3(centre.x,at.y,centre.z)-at).normalized:Vector3.back,new Vector2(size*2.4f,size),size*6,Color.white);
                switch(view.Type)
                {
                    case "sequence":view.Points=puzzle["buttons"].Select(V).ToArray();view.Marks=view.Points.Select((p,i)=>{var m=Mark(p+Vector3.up*.55f);Set(m,(i+1).ToString());return m;}).ToArray();break;
                    case "reach":view.Points=new[]{V(puzzle["button"])};Knob(view.Points[0],centre);break;
                    case "boiler":view.Points=puzzle["valves"].Select(V).ToArray();view.Marks=view.Points.Select(p=>Mark(p+Vector3.up*.75f)).ToArray();break;
                    case "memory":view.Points=puzzle["drawers"].Select(V).ToArray();view.Marks=view.Points.Select(p=>Mark(p-Vector3.forward*.06f,.42f)).ToArray();foreach(var m in view.Marks){m.Text.transform.rotation=Quaternion.LookRotation(Vector3.forward,Vector3.up);}break;
                    case "mirrors":
                        view.Points=puzzle["mirrors"].Select(V).ToArray();view.Marks=view.Points.Select(p=>Mark(p+Vector3.up*.95f,.35f)).ToArray();
                        var beam=new GameObject("Quest beam").AddComponent<LineRenderer>();beam.transform.SetParent(holder,false);beam.useWorldSpace=true;beam.startWidth=beam.endWidth=.045f;beam.sharedMaterial=beamMaterial;beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;beam.positionCount=0;view.Beam=beam;break;
                    case "sort":
                        view.Marks=puzzle["bins"].Select(z=>{var lo=V(z["min"]);var hi=V(z["max"]);return Mark(new Vector3((lo.x+hi.x)/2,1.75f,hi.z+.25f),.34f);}).ToArray();break;
                    case "floor":
                        int cols=(int)puzzle["cols"],rows=(int)puzzle["rows"];float tile=(float)puzzle["tile"];var origin=V(puzzle["origin"]);var tiles=new List<Renderer>();
                        for(int r=0;r<rows;r++)for(int c=0;c<cols;c++)
                        {
                            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);Destroy(quad.GetComponent<Collider>());quad.name="Quest tile";quad.transform.SetParent(holder,true);
                            quad.transform.position=origin+new Vector3((c+.5f)*tile,.012f,(r+.5f)*tile);quad.transform.rotation=Quaternion.Euler(90,0,0);quad.transform.localScale=Vector3.one*(tile-.08f);
                            var renderer=quad.GetComponent<Renderer>();renderer.sharedMaterial=tilePlain;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;tiles.Add(renderer);
                        }
                        view.Tiles=tiles.ToArray();break;
                }
                list.Add(view);
            }
            views=list.ToArray();
        }
        // The one button that is not a generated model: big, red and out of reach.
        void Knob(Vector3 at,Vector3 centre)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Destroy(go.GetComponent<Collider>());go.name="Quest high button";go.transform.SetParent(holder,true);go.transform.position=at;
            var toward=new Vector3(centre.x,at.y,centre.z)-at;go.transform.rotation=Quaternion.FromToRotation(Vector3.up,toward.sqrMagnitude>.01f?toward.normalized:Vector3.back);go.transform.localScale=new Vector3(.34f,.05f,.34f);
            var mat=new Material(WardrobeModels.LitShader());if(mat.HasProperty("_Color"))mat.SetColor("_Color",new Color(.8f,.08f,.06f));if(mat.HasProperty("_EmissionColor")){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",new Color(.5f,.03f,.02f));}
            owned.Add(mat);go.GetComponent<Renderer>().sharedMaterial=mat;
        }
        static string Clock(int seconds)=>(seconds/60)+":"+(seconds%60).ToString("00");
        int Remaining(View view,JObject run){ulong started=(ulong?)run["started"]??0;ulong tick=(ulong?)NativeCabaretClient.World?["tick"]??started;int elapsed=(int)((tick>started?tick-started:0)/30);return Mathf.Max(0,view.Limit-elapsed);}
        static string TeamName(JObject quest,int team){var t=quest["teams"]?.FirstOrDefault(x=>(int)x["id"]==team);string name=(string)t?["name"];return string.IsNullOrEmpty(name)?"Команда "+team:name;}
        // Short line under the room title: what the puzzle's public state says right now.
        string Status(View view,JObject state)
        {
            switch(view.Type)
            {
                case "wardrobe":return "Костюмы: "+string.Join(", ",state["costumes"].Select(c=>ChristmasWardrobe.Options[Mathf.Clamp((int)c-1,0,ChristmasWardrobe.Options.Count-1)].Name))+"\nВсе вместе — эмоция № "+(int)state["face"];
                case "sequence":return "Шифр: <b>"+string.Join("  ",state["code"].Select(c=>((int)c+1).ToString()))+"</b>\nВведено "+(int)state["entered"]+" из "+((JArray)state["code"]).Count;
                case "scale":return "Нужно ровно <b>"+((float)state["target"]).ToString("0.0")+" кг</b>\nНа весах "+((float)state["current"]).ToString("0.0")+" кг";
                case "deliver":return "На постаменте "+(int)state["placed"]+" из "+(int)state["total"];
                case "sort":return "Разложено "+(int)state["placed"]+" из "+(int)state["total"];
                case "reach":return "Кнопка под потолком";
                case "floor":return "Дошли "+(int)state["arrived"];
                case "boiler":return "Держим "+(int)state["steady"]+" из "+((int?)view.Def["puzzle"]["hold"]??15)+" с";
                case "memory":return "Пар найдено: "+(int)state["matched"]/2+" из "+view.Points.Length/2;
                case "mirrors":return "Луч прошёл "+(int)state["lit"]+" из "+view.Points.Length;
                case "gather":return "На той стороне: "+(int)state["inside"];
            }
            return "";
        }
        // What the mission line may say. The board is a thing in the room, and some rooms are built so
        // that only part of the team can read it; the HUD is on everyone's screen, so it carries progress only.
        string Progress(View view,JObject state)
        {
            switch(view.Type)
            {
                case "wardrobe":return "Костюмы и эмоция — на доске";
                case "sequence":return "Введено "+(int)state["entered"]+" из "+((JArray)state["code"]).Count;
                case "scale":return "На весах "+((float)state["current"]).ToString("0.0")+" кг";
            }
            return Status(view,state);
        }
        void Present(View view,JObject run,JObject quest,bool privileged)
        {
            int team=(int?)run?["team"]??0;
            if(team==0)
            {
                Set(view.Board,"<b>"+view.Title+"</b>\n<size=70%>свободно</size>");
                foreach(var m in view.Marks)if(view.Type!="sequence")Set(m,"");
                if(view.Beam)view.Beam.positionCount=0;foreach(var t in view.Tiles)t.sharedMaterial=tilePlain;
                return;
            }
            var state=(JObject)run["state"];string hint=(string)run["hint"];
            Set(view.Board,"<b>"+view.Title+"</b>  <size=70%>"+TeamName(quest,team)+" · "+Clock(Remaining(view,run))+"</size>\n"+Status(view,state)+(string.IsNullOrEmpty(hint)?"":"\n<size=60%><i>"+hint+"</i></size>"));
            switch(view.Type)
            {
                case "sort":
                    var kinds=(JArray)view.Def["puzzle"]["kinds"];var wants=(JArray)state["wants"];
                    for(int i=0;i<view.Marks.Length&&i<wants.Count;i++){var k=Kinds.TryGetValue((string)kinds[(int)wants[i]],out var info)?info:((string)kinds[(int)wants[i]],Color.white);Set(view.Marks[i],k.Item1,k.Item2);}
                    break;
                case "boiler":
                    var pressure=(JArray)state["pressure"];var band=(JArray)view.Def["puzzle"]["band"];
                    for(int i=0;i<view.Marks.Length&&i<pressure.Count;i++){int p=(int)pressure[i];bool ok=p>=(float)band[0]&&p<=(float)band[1];Set(view.Marks[i],p.ToString(),ok?new Color(.3f,1f,.45f):p>(float)band[1]?new Color(1f,.3f,.2f):new Color(.5f,.7f,1f));}
                    break;
                case "memory":
                    var drawers=(JArray)state["drawers"];
                    for(int i=0;i<view.Marks.Length&&i<drawers.Count;i++){int s=(int)drawers[i];Set(view.Marks[i],s<0?"":Letters[s%Letters.Length],new Color(1f,.86f,.45f));}
                    break;
                case "mirrors":
                    int lit=(int)state["lit"];var path=new List<Vector3>{V(view.Def["puzzle"]["source"])};
                    for(int i=0;i<view.Points.Length&&i<=lit;i++)path.Add(view.Points[i]);
                    if(lit>=view.Points.Length)path.Add(V(view.Def["puzzle"]["receiver"]));
                    view.Beam.positionCount=path.Count;view.Beam.SetPositions(path.ToArray());
                    for(int i=0;i<view.Marks.Length;i++)Set(view.Marks[i],i<lit?"✓":i==lit?"?":"",i<lit?new Color(.3f,1f,.45f):new Color(1f,.8f,.3f));
                    break;
                case "floor":
                    // The safe path is only shown to someone standing on the gallery (or running the evening).
                    var safe=(JArray)state["safe"];
                    for(int i=0;i<view.Tiles.Length&&i<safe.Count;i++)view.Tiles[i].sharedMaterial=privileged&&(int)safe[i]==1?tileSafe:tilePlain;
                    break;
            }
        }
        void Update()
        {
            var defs=NativeCabaretClient.QuestDefs;
            if(defs==null){if(views.Length>0)Clear();return;}
            if(!ReferenceEquals(defs,built)){try{Build(defs);}catch(Exception e){Debug.LogWarning("[Native Cabaret] Quest rooms unavailable: "+e.GetType().Name+" "+e.Message);Clear();built=defs;return;}}
            var quest=NativeCabaretClient.Quest;if(quest==null||!(quest["rooms"] is JArray runs))return;
            var mine=StageRoles.Mine;int here=mine?["wing"]!=null&&mine["wing"].Type==JTokenType.Integer?(int)mine["wing"]:-1;
            string role=(string)mine?["role"]?["kind"]??"guest";float y=PlayerController.instance&&PlayerController.instance.rb?PlayerController.instance.rb.position.y:0;
            for(int i=0;i<views.Length&&i<runs.Count;i++)Present(views[i],(JObject)runs[i],quest,role!="guest"||(here==i&&y>2.2f));
            Announce(quest);
            if(here<0||here>=views.Length)return;
            var view=views[here];var run=(JObject)runs[here];int team=(int?)run["team"]??0;if(team==0)return;
            bool member=quest["teams"]?.Any(t=>(int)t["id"]==team&&t["members"].Any(m=>(int)m==CabaretNetwork.Actor))==true;
            if(!member)return;
            // The running room in the game's own mission line.
            string hint=(string)run["hint"];
            SemiFunc.UIFocusText(view.Title+" · "+Clock(Remaining(view,run))+" · "+Progress(view,(JObject)run["state"]).Replace("\n"," · ").Replace("<b>","").Replace("</b>","")+(string.IsNullOrEmpty(hint)?"":" · "+hint),Color.white,new Color(1f,.85f,.3f),1f);
            Press(view);
        }
        // Something within arm's reach that can be pressed: say so in the item prompt and press on the use key.
        void Press(View view)
        {
            var pc=PlayerController.instance;if(view.Points.Length==0||!pc||!pc.rb||!Camera.main)return;
            Vector3 body=pc.rb.position;var look=Camera.main.transform;int best=-1;float bestScore=float.MaxValue;
            for(int i=0;i<view.Points.Length;i++)
            {
                float distance=Vector3.Distance(body,view.Points[i]);if(distance>2.1f)continue;
                // Prefer what is looked at; distance breaks ties (a wall of drawers is all "near").
                float score=Vector3.Angle(look.forward,view.Points[i]-look.position)+distance*4;if(score<bestScore){bestScore=score;best=i;}
            }
            if(best<0)return;
            var key=CabaretPlugin.UseKey;
            string what=view.Type=="sequence"?"Нажать кнопку "+(best+1):view.Type=="boiler"?"Стравить давление":view.Type=="memory"?"Открыть ящик":view.Type=="mirrors"?"Повернуть зеркало":"Нажать";
            SemiFunc.UIItemInfoText(null,"["+key+"]  "+what);
            bool accepting=Application.isFocused&&Cursor.lockState==CursorLockMode.Locked;
            if(accepting&&Input.GetKeyDown(key))NativeCabaretClient.QuestAction(new JObject{{"action","quest_press"},{"button",best}});
        }
        // Starts, results and midnight, for whoever they concern.
        void Announce(JObject quest)
        {
            int now=(int?)quest["minutes"]??0;var list=quest["results"] as JArray;int count=list?.Count??0;ulong strike=(ulong?)quest["struck"]??0;
            if(minutes<0){minutes=now;results=count;struck=strike;return;}
            if(strike!=0&&struck==0)Banner("ПОЛНОЧЬ!",new Color(1f,.85f,.35f),7);
            else if(count>results&&list!=null)
            {
                var last=(JObject)list[count-1];string outcome=(string)last["outcome"];string title=views.FirstOrDefault(v=>v.Id==(string)last["room"])?.Title??"";
                bool ours=quest["teams"]?.Any(t=>(int)t["id"]==(int)last["team"]&&t["members"].Any(m=>(int)m==CabaretNetwork.Actor))==true;
                if(ours)Banner(outcome=="solved"?"РЕШЕНО":outcome=="timeout"?"ВРЕМЯ ВЫШЛО":"КОМНАТА ЗАКРЫТА",outcome=="solved"?new Color(.4f,1f,.5f):new Color(1f,.5f,.35f),4);
                else if(outcome=="solved")SemiFunc.UIFocusText(TeamName(quest,(int)last["team"])+" прошла «"+title+"» — на часах "+now+" из "+((int?)built?["goal"]??12),Color.white,new Color(1f,.85f,.3f),5f);
            }
            minutes=now;results=count;struck=strike;
            if(Time.unscaledTime<bannerUntil)SemiFunc.UIBigMessage(banner,"{!}",28f,bannerColor,Color.white);
        }
        void Banner(string text,Color color,float seconds){banner=text;bannerColor=color;bannerUntil=Time.unscaledTime+seconds;}
    }
}
