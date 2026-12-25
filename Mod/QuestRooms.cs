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
    internal sealed partial class QuestRooms : MonoBehaviour
    {
        // The frame on which a room put its own prompt where the game says what one looks at; the plugin's general hint
        // (the night run's note, say) must not write over it in its LateUpdate.
        internal static int PromptFrame=-1;
        // Keep the chalk inside the slate, clear of the carved bevel and handwritten sway.
        const float PressReach=2.1f;
        const float SlateWidth=1.68f;
        sealed class Label{internal TextMeshPro Text;internal string Last;}
        sealed class View
        {
            internal string Id,Title,Type;internal JObject Def;internal JArray Owners;internal string Finale;internal QuestRail Rail;internal Instruments Dials;internal GameObject Inlay;internal bool Running;internal Label Board;internal Label[] Marks=Array.Empty<Label>();
            internal Vector3[] Points=Array.Empty<Vector3>();internal LineRenderer Beam;internal Renderer[] Tiles=Array.Empty<Renderer>();internal int Limit;
            // Signs: on the things that are pressed or over the track. Row: on the board. Pipes: one pivot per wall section.
            internal SpriteRenderer[] Signs=Array.Empty<SpriteRenderer>(),Row=Array.Empty<SpriteRenderer>(),Backs=Array.Empty<SpriteRenderer>();
            internal Greenhouse Pipes;
            internal Vector3[] Local=Array.Empty<Vector3>();internal Vector3 Centre,BoardAt,BoardNormal;
            internal AudioSource[] Bells=Array.Empty<AudioSource>();internal Light[] Glow=Array.Empty<Light>();internal Belfry Choir;internal int Beat=-1,Rung=-1;
            // 2.18.3: the creaking floor's boards and the wardrobe's torn photograph; places that offer nothing to press
            // now (searched, or the half already found) and what pressing one is called.
            internal QuestLoom Loom;
            internal LoomRibbon Ribbon;
            internal Tailor Tailor;
            internal int Index;internal Boiler Boiler;internal QuestFloor Floor;internal QuestPhoto Photo;internal QuestSafe Safe;internal QuestSnowman Snowman;internal QuestCurling Curling;internal QuestMailRush Mail;internal QuestScales Scales;internal bool[] Off=Array.Empty<bool>();internal string[] Names=Array.Empty<string>();
        }
        /// For the checks: the creaking floor and the wardrobe's photograph as drawn here.
        internal static QuestFloor FloorView=>Instance?.views.FirstOrDefault(v=>v.Floor!=null)?.Floor;
        internal static QuestPhoto PhotoView=>Instance?.views.FirstOrDefault(v=>v.Photo!=null)?.Photo;
        // Signs are drawn, not typed: the game's font has no such glyphs, and a picture reads from across a room.
        static readonly string[] SignNames={L.T("круг"),L.T("треугольник"),L.T("квадрат"),L.T("крест"),L.T("звезда"),L.T("ромб"),L.T("месяц"),L.T("сердце")};
        static readonly Dictionary<string,string> Food=new Dictionary<string,string>{{"food_cheese",L.T("СЫР")},{"food_bread",L.T("ХЛЕБ")},{"food_pumpkin",L.T("ТЫКВА")},{"food_fish",L.T("РЫБА")},{"food_flour",L.T("МУКА")}};
        // A bell per note: A major pentatonic, so any tune the server draws sounds like one.
        static readonly float[] BellHz={440f,493.9f,554.4f,659.3f,740f,880f,987.8f,1108.7f};
        static readonly string[] Letters={"A","B","C","D","E","F","G","H","J","K","L","M"};
        static readonly Dictionary<string,(string name,Color color)> Kinds=new Dictionary<string,(string,Color)>
        {
            {"parcel_red",(L.T("КРАСНЫЕ"),new Color(1f,.44f,.37f))},{"parcel_green",(L.T("ЗЕЛЁНЫЕ"),new Color(.43f,.92f,.51f))},{"parcel_blue",(L.T("СИНИЕ"),new Color(.46f,.73f,1f))},{"parcel_gold",(L.T("ЗОЛОТЫЕ"),new Color(.92f,.74f,.25f))},
            {"book_red",(L.T("КРАСНЫЕ"),new Color(1f,.44f,.37f))},{"book_green",(L.T("ЗЕЛЁНЫЕ"),new Color(.43f,.92f,.51f))},{"book_blue",(L.T("СИНИЕ"),new Color(.46f,.73f,1f))},{"book_gold",(L.T("ЗОЛОТЫЕ"),new Color(.92f,.74f,.25f))},
            {"gear_1",(L.T("САМАЯ МАЛАЯ"),new Color(.9f,.75f,.4f))},{"gear_2",(L.T("МАЛАЯ"),new Color(.9f,.75f,.4f))},{"gear_3",(L.T("БОЛЬШАЯ"),new Color(.9f,.75f,.4f))},{"gear_4",(L.T("САМАЯ БОЛЬШАЯ"),new Color(.9f,.75f,.4f))},
        };
        // What the host's hunt may be for: the model it is drawn with, its tint, and how it is named ("ищем …", "… найден").
        internal static readonly (string asset,Color tint,string what,string name)[] HuntKinds=
        {
            ("gift_parcel",new Color(1f,.8f,.3f),L.T("золотой подарок"),L.T("Золотой подарок")),("brass_gear",Color.white,L.T("латунную шестерню"),L.T("Латунная шестерня")),
            ("storm_lantern",Color.white,L.T("старый фонарь"),L.T("Старый фонарь")),("travel_trunk",Color.white,L.T("потерянный саквояж"),L.T("Потерянный саквояж")),
            ("book_stack",new Color(1f,.6f,.5f),L.T("стопку книг"),L.T("Стопка книг")),("pumpkin",Color.white,L.T("тыкву"),L.T("Тыква")),
        };
        internal static (string asset,Color tint,string what,string name) HuntKind(JToken hunt)=>HuntKinds[Mathf.Clamp((int?)hunt?["kind"]??0,0,HuntKinds.Length-1)];
        sealed class Stash{internal GameObject Root;internal Vector3 At;internal bool Modelled;internal int Kind;}
        readonly List<Stash> hidden=new List<Stash>();int huntRound=-1,huntFound=-1;bool huntRunning;
        internal static QuestRooms Instance;
        /// A world point inside the quest wing (its region from the server's description; false before there is one).
        internal static bool InWing(Vector3 world)
        {
            var b=NativeCabaretClient.QuestDefs?["bounds"] as JArray;if(b==null||b.Count!=4)return false;
            return world.x>(float)b[0]&&world.x<(float)b[2]&&world.z>(float)b[1]&&world.z<(float)b[3];
        }
        /// The local player's team is riding the night run right now.
        internal static bool NightRun{get;private set;}
        View[] views=Array.Empty<View>();JObject built;Transform holder;TMP_FontAsset font;Material tileSafe,tilePlain,beamMaterial,signMaterial;Sprite[] signs=Array.Empty<Sprite>();AudioClip[] bellClips=Array.Empty<AudioClip>();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        int minutes=-1,results=-1;ulong struck;string banner;float bannerUntil;Color bannerColor=Color.white;
        void Awake(){Instance=this;}
        void OnDestroy(){if(Instance==this)Instance=null;Clear();}
        void Clear(){foreach(var v in views)v.Choir?.Idle();ClearSound();bellClips=System.Array.Empty<AudioClip>();cueRun=null;flashView=null;noticeUntil=0;reticle=null;keeper=null;foreach(var o in owned)if(o)Destroy(o);owned.Clear();foreach(var h in hidden)if(h.Root)Destroy(h.Root);hidden.Clear();huntRound=huntFound=-1;huntRunning=false;if(holder)Destroy(holder.gameObject);holder=null;views=Array.Empty<View>();built=null;minutes=results=-1;struck=0;}
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        Label Text(string name,Vector3 position,Vector3 normal,Vector2 size,float max,Color color,Treatment? festive=null)
        {
            TextMeshPro text;
            if(festive.HasValue){text=FestiveLettering.Letter(holder,name,festive.Value,FestiveLettering.Seed(name),size,"",max,color);text.transform.SetParent(holder,true);}
            else{var made=new GameObject(name);made.transform.SetParent(holder,true);text=made.AddComponent<TextMeshPro>();if(font)text.font=font;}
            var go=text.gameObject;go.transform.position=position+normal*.03f;go.transform.rotation=Quaternion.LookRotation(-normal,Vector3.up);
            text.rectTransform.sizeDelta=size;text.alignment=TextAlignmentOptions.Center;text.enableAutoSizing=true;text.fontSizeMin=.4f;text.fontSizeMax=max;
            text.color=color;text.richText=true;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Truncate;text.text="";
            return new Label{Text=text};
        }
        static void Set(Label label,string value,Color? color=null){if(label==null||!label.Text)return;if(color.HasValue&&label.Text.color!=color.Value)label.Text.color=color.Value;if(label.Last==value)return;label.Last=value;label.Text.text=value;}
        // Which way a thing on a wall faces: straight out of the wall it hangs on, not toward the middle of the room.
        static Vector3 Facing(Vector3 at,Vector3 toward){var d=new Vector3(toward.x-at.x,0,toward.z-at.z);if(d.sqrMagnitude<1e-4f)return Vector3.back;return Mathf.Abs(d.x)>Mathf.Abs(d.z)?new Vector3(Mathf.Sign(d.x),0,0):new Vector3(0,0,Mathf.Sign(d.z));}
        static bool Inside(int sign,float x,float y)
        {
            switch(sign)
            {
                case 0:return x*x+y*y<.72f*.72f;
                case 1:return y>-.62f&&Mathf.Abs(x)<(.8f-y)*.58f;
                case 2:return Mathf.Abs(x)<.62f&&Mathf.Abs(y)<.62f;
                case 3:return (Mathf.Abs(x)<.22f&&Mathf.Abs(y)<.8f)||(Mathf.Abs(y)<.22f&&Mathf.Abs(x)<.8f);
                case 4:
                {
                    const float sector=Mathf.PI*2/5,outer=.9f,inner=.38f;float a=Mathf.Repeat(Mathf.Atan2(x,y),sector);if(a>sector/2)a=sector-a;float r=Mathf.Sqrt(x*x+y*y);
                    float px=r*Mathf.Sin(a),py=r*Mathf.Cos(a),bx=inner*Mathf.Sin(sector/2),by=inner*Mathf.Cos(sector/2);
                    return bx*(py-outer)-(by-outer)*px<0;
                }
                case 5:return Mathf.Abs(x)/.62f+Mathf.Abs(y)/.86f<1;
                case 6:return x*x+y*y<.8f*.8f&&(x-.38f)*(x-.38f)+(y-.08f)*(y-.08f)>.66f*.66f;
                default:{float hx=x*1.3f,hy=y*1.3f+.2f,a=hx*hx+hy*hy-1;return a*a*a-hx*hx*hy*hy*hy<0;}
            }
        }
        internal static object SignPixels()
        {
            const int n=96;var made=new Color32[SignNames.Length][];
            for(int s=0;s<made.Length;s++)
            {
                var pixels=made[s]=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    int hit=0;for(int sy=0;sy<3;sy++)for(int sx=0;sx<3;sx++)if(Inside(s,(x+(sx+.5f)/3f)/n*2-1,(y+(sy+.5f)/3f)/n*2-1))hit++;
                    pixels[y*n+x]=new Color32(255,255,255,(byte)(hit*255/9));
                }
            }
            return made;
        }
        void MakeSigns()
        {
            const int n=96;signs=new Sprite[SignNames.Length];var drawn=HallPixels.Take<Color32[][]>("signs",SignPixels);
            for(int s=0;s<signs.Length;s++)
            {
                var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,name="Quest sign "+SignNames[s]};owned.Add(texture);
                texture.SetPixels32(drawn[s]);texture.Apply(true);signs[s]=Sprite.Create(texture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);signs[s].name=texture.name;owned.Add(signs[s]);
            }
        }
        SpriteRenderer Sign(string name,Vector3 at,Vector3 normal,float size)
        {
            var go=new GameObject(name);go.transform.SetParent(holder,true);go.transform.position=at+normal*.035f;go.transform.rotation=Quaternion.LookRotation(-normal,Vector3.up);go.transform.localScale=Vector3.one*size;
            var renderer=go.AddComponent<SpriteRenderer>();renderer.sharedMaterial=signMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.enabled=false;return renderer;
        }
        static void Show(SpriteRenderer renderer,Sprite sprite,Color color){if(!renderer)return;if(renderer.sprite!=sprite)renderer.sprite=sprite;if(renderer.color!=color)renderer.color=color;bool on=sprite&&color.a>.01f;if(renderer.enabled!=on)renderer.enabled=on;}
        // A row of signs across the lower half of a board; the text keeps the upper half.
        SpriteRenderer[] BoardRow(View view,int count,float size)
        {
            var right=Quaternion.LookRotation(-view.BoardNormal,Vector3.up)*Vector3.right;float step=Mathf.Min(size*1.25f,1.8f/Mathf.Max(1,count));
            view.Board.Text.rectTransform.sizeDelta=new Vector2(SlateWidth,.56f);view.Board.Text.transform.position+=Vector3.up*.25f;
            return Enumerable.Range(0,count).Select(i=>Sign("Quest board sign • "+view.Id,view.BoardAt+right*((i-(count-1)/2f)*step)+Vector3.down*.27f,view.BoardNormal,Mathf.Min(size,step*.9f))).ToArray();
        }
        Material Metal(Color color,Color glow)
        {
            var mat=new Material(WardrobeModels.LitShader());owned.Add(mat);if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",.2f);if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.45f);
            if(glow.maxColorComponent>0&&mat.HasProperty("_EmissionColor")){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",glow);}
            return mat;
        }
        AudioClip Bell(int index)=>EventFoley.Effect("belfry"+(index%BellHz.Length),owned);
        /// (2.34.19) Behind the loading screen the rooms are built a room a step (HallStaging); otherwise at once, as before.
        void Build(JObject defs)=>HallStaging.Complete(BuildSteps(defs));
        System.Collections.IEnumerator BuildSteps(JObject defs)
        {
            Clear();built=defs;
            // Everything this component shows lives under its own node: the component itself sits on the venue root.
            holder=new GameObject("Quest rooms").transform;holder.SetParent(transform,false);
            font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);
            var lit=Shader.Find("Sprites/Default");
            yield return null;
            signMaterial=new Material(lit);owned.Add(signMaterial);MakeSigns();yield return null;
            tileSafe=new Material(lit){color=new Color(.25f,1f,.45f,.5f)};tilePlain=new Material(lit){color=new Color(1f,.9f,.7f,.05f)};beamMaterial=new Material(lit){color=new Color(1f,.92f,.6f,.9f)};owned.Add(tileSafe);owned.Add(tilePlain);owned.Add(beamMaterial);
            // The five later rooms have wall anchors but no baked slate behind the chalk.
            var slate=Metal(new Color(.045f,.095f,.09f),Color.black);
            var brass=Metal(new Color(.84f,.57f,.24f),new Color(.12f,.055f,.01f));
            var walnut=Metal(new Color(.34f,.16f,.085f),Color.black);
            Material Lamp(Color c)=>QuestReplaceKit.Lit(c,.15f,.45f,c*.86f,owned);
            var amber=Lamp(new Color(1f,.66f,.21f));
            var critical=Lamp(new Color(1f,.17f,.08f));
            var teal=QuestReplaceKit.Lit(new Color(.03f,.29f,.29f),.24f,.35f,new Color(.01f,.08f,.07f),owned);
            var mint=Lamp(new Color(.17f,1f,.73f));
            void Frame(View v,Vector2 area)
            {
                void Layer(string title,Material material,float margin,float depth,float thickness)
                {
                    var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    part.name=title;part.transform.SetParent(holder,false);
                    var collider=part.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
                    part.transform.SetPositionAndRotation(v.BoardAt+v.BoardNormal*depth,Quaternion.LookRotation(-v.BoardNormal));
                    part.transform.localScale=new Vector3(area.x+margin,area.y+margin,thickness);
                    var renderer=part.GetComponent<Renderer>();renderer.sharedMaterial=material;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Layer("Walnut frame",walnut,.28f,-.064f,.13f);
                Layer("Brass inlay",brass,.20f,.005f,.011f);
                Layer("Slate",slate,.15f,.013f,.011f);
            }
            var list=new List<View>();
            foreach(JObject room in (JArray)defs["rooms"])
            {
                yield return null;
                var puzzle=(JObject)room["puzzle"];var b=(JArray)room["board"];float yaw=(float)b[3]*Mathf.Deg2Rad;var normal=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
                var view=new View{Id=(string)room["id"],Title=(string)room["title"],Type=(string)puzzle["type"],Def=room,Limit=(int)room["limit"],Index=list.Count};
                HallStaging.Part=view.Id;
                view.BoardAt=new Vector3((float)b[0],(float)b[1],(float)b[2]);view.BoardNormal=normal;
                var area=new Vector2(SlateWidth,1.05f);
                bool frame=true;
                switch(view.Id)
                {
                    case "loom":break;
                    case "mailrush":view.BoardAt.y+=.97f;break; // above the pigeonholes
                    case "scales":view.BoardAt.y+=.58f;break;
                    case "safe": // between the drawers and the ladder
                        view.BoardAt.z-=.66f;area=new Vector2(.88f,1.41f);break;
                    case "snowman":view.BoardAt.y+=.12f;break;
                    case "curling": // below the pennants and above the score
                        view.BoardAt.y-=.24f;area=new Vector2(2.84f,.82f);break;
                    default:frame=false;break;
                }
                if(frame)Frame(view,area);
                view.Board=Text("Quest board • "+view.Id,view.BoardAt,normal,area,2.4f,new Color(.95f,.94f,.88f),Treatment.Chalk);
                var centre=V(room["center"]);view.Centre=centre;
                Label Mark(Vector3 at,float size=.5f)=>Text("Quest mark • "+view.Id,at,(new Vector3(centre.x,at.y,centre.z)-at).sqrMagnitude>.01f?(new Vector3(centre.x,at.y,centre.z)-at).normalized:Vector3.back,new Vector2(size*2.4f,size),size*6,Color.white);
                switch(view.Type)
                {
                    case "wardrobe":
                        if(puzzle["photo"] is JObject photo)
                        {
                            // The board's words go over the frame; the places the half may be hidden are searched as buttons are pressed.
                            view.Photo=new QuestPhoto(holder,photo,room["props"] as JArray,owned);
                            var spots=(JArray)photo["spots"];view.Points=spots.Select(s=>V(s["at"])).ToArray();view.Names=spots.Select(s=>(string)s["name"]).ToArray();view.Off=new bool[view.Points.Length];
                            if(photo["keys"] is JArray keys && keys.Count==4)
                                view.Tailor=new Tailor(this,view,keys,brass,slate,walnut);
                            else view.Marks=view.Points.Select(p=>Mark(p+Vector3.up*.35f,.3f)).ToArray();
                            view.Board.Text.rectTransform.sizeDelta=new Vector2(2.2f,.62f);view.Board.Text.transform.position+=Vector3.up*.92f+normal*.115f;
                        }
                        break;
                    case "sequence":view.Points=puzzle["buttons"].Select(V).ToArray();view.Marks=view.Points.Select((p,i)=>{var m=Mark(p+Vector3.up*.55f);Set(m,(i+1).ToString());return m;}).ToArray();break;
                    case "reach":view.Points=new[]{V(puzzle["button"])};Knob(view.Points[0],centre);break;
                    case "boiler":view.Points=puzzle["valves"].Select(V).ToArray();view.Boiler=new Boiler(this,view,brass,teal,amber);break;
                    case "memory":
                        // The letter sits on the dark plate beside each pull. The server measures
                        // reach to the original drawer point, 35 cm inside the cabinet.
                        view.Points=puzzle["drawers"].Select(V).ToArray();
                        view.Marks=view.Points.Select(p=>Text("Quest drawer",p-Vector3.right*.36f-Vector3.forward*.38f,
                            Vector3.back,new Vector2(.36f,.37f),2.52f,Gold)).ToArray();
                        break;
                    case "mirrors":
                        view.Points=puzzle["mirrors"].Select(V).ToArray();view.Marks=view.Points.Select(p=>Mark(p+Vector3.up*.95f,.35f)).ToArray();
                        var beam=new GameObject("Quest beam").AddComponent<LineRenderer>();beam.transform.SetParent(holder,false);beam.useWorldSpace=true;beam.startWidth=beam.endWidth=.045f;beam.sharedMaterial=beamMaterial;beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;beam.positionCount=0;view.Beam=beam;break;
                    case "pipes":
                        view.Points=puzzle["tiles"].Select(V).ToArray();
                        view.Pipes=new Greenhouse(this,view,brass,teal,amber);break;
                    case "plates":
                    {
                        view.Points=new[]{V(puzzle["lever"])};var marks=new List<Label>();
                        // Read from the door and from the lever alike: the number over a plate turns to whoever looks at it.
                        foreach(var z in puzzle["plates"]){var lo=V(z["min"]);var hi=V(z["max"]);var at=new Vector3((lo.x+hi.x)/2,2.35f,(lo.z+hi.z)/2);marks.Add(Text("Quest mark • "+view.Id,at,Vector3.back,new Vector2(1.7f,1.1f),8f,Color.white));}
                        view.Marks=marks.ToArray();break;
                    }
                    case "toss":
                        view.Marks=puzzle["targets"].Select((z,i)=>{var lo=V(z["min"]);var hi=V(z["max"]);var at=new Vector3((lo.x+hi.x)/2,hi.y+.5f,(lo.z+hi.z)/2);var m=Text("Quest mark • "+view.Id,at,Facing(at,view.BoardAt),new Vector2(.9f,.6f),4f,Color.white);Set(m,(i+1).ToString());return m;}).ToArray();break;
                    case "relay":
                        view.Points=puzzle["buttons"].Select(V).ToArray();view.Signs=view.Points.Select(p=>Sign("Quest sign • "+view.Id,p,Facing(p,centre),.46f)).ToArray();view.Row=BoardRow(view,1,.5f);break;
                    case "cellar":
                        view.Points=puzzle["buttons"].Select(V).ToArray();view.Signs=view.Points.Select(p=>Sign("Quest sign • "+view.Id,p,Facing(p,centre),.34f)).ToArray();view.Row=BoardRow(view,(int)puzzle["length"],.34f);break;
                    case "simon":
                    {
                        view.Points=puzzle["bells"].Select(V).ToArray();int count=view.Points.Length;
                        if(bellClips.Length<count)bellClips=Enumerable.Range(0,count).Select(Bell).ToArray();
                        view.Choir=new Belfry(this,view,amber,mint,critical);
                        view.Bells=view.Points.Select((p,i)=>{var go=new GameObject("Quest bell voice");go.transform.SetParent(holder,true);go.transform.position=p+Vector3.up*.4f;var a=go.AddMapSound();a.playOnAwake=false;a.loop=false;a.spatialBlend=1;a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=3;a.maxDistance=28;a.dopplerLevel=0;a.volume=.72f;a.clip=bellClips[i];return a;}).ToArray();
                        view.Glow=view.Bells.Select(a=>{var l=a.gameObject.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1f,.82f,.45f);l.range=4.5f;l.intensity=0;l.shadows=LightShadows.None;return l;}).ToArray();
                        break;
                    }
                    case "voyage":
                    {
                        // Signs hang over the line; the lock rides with the team (its buttons are placed in their carriage each frame).
                        var hung=puzzle["signs"].Select(V).ToArray();int symbols=(int)puzzle["symbols"];
                        view.Backs=hung.Select(p=>{var r=Sign("Quest track sign back",p,Vector3.back,2.3f);r.sortingOrder=0;return r;}).ToArray();
                        view.Signs=hung.Select(p=>{var r=Sign("Quest track sign",p,Vector3.back,1.5f);r.sortingOrder=1;return r;}).ToArray();
                        float middleRow=((symbols-1)/3)*.5f;
                        view.Local=Enumerable.Range(0,symbols).Select(i=>new Vector3((i%3-1)*.36f,(i/3-middleRow)*.36f,0)).ToArray();
                        view.Points=new Vector3[symbols];
                        view.Row=view.Local.Select(p=>{var r=Sign("Quest lock sign",Vector3.zero,Vector3.back,.26f);r.sortingOrder=2;return r;}).ToArray();
                        break;
                    }
                    case "sort":
                        // The label plates sit on the rear edge of each delivery zone.
                        // Hang the mail labels below the board, including from the far bins.
                        view.Marks=puzzle["bins"].Select(z=>{
                            var lo=V(z["min"]);var hi=V(z["max"]);
                            return Text("Quest bin",new Vector3((lo.x+hi.x)/2,view.Id=="mail"?1.46f:1.75f,hi.z+.05f),
                                Vector3.back,new Vector2(hi.x-lo.x-.085f,.36f),2.42f,Cream);
                        }).ToArray();break;
                    case "floor":while(HallPixels.Pending("floor") is System.Threading.Tasks.Task drawing)yield return drawing;view.Floor=new QuestFloor(holder,puzzle,owned);break;
                    // 2.25: the new rooms draw themselves (QuestSafe.cs).
                    case "safe":view.Points=puzzle["buttons"].Select(V).ToArray();view.Off=new bool[view.Points.Length];view.Safe=new QuestSafe(holder,puzzle,owned,font,signs,signMaterial);break;
                    case "snowman":view.Snowman=new QuestSnowman(holder,room,owned,font);break;
                    case "loom":
                        view.Points=puzzle["buttons"].Select(V).ToArray();
                        yield return LoomHall.Build(holder,room,owned);
                        view.Loom=new QuestLoom(holder,room,owned,font);
                        yield return null;
                        view.Ribbon=new LoomRibbon(holder,font);
                        break;
                    case "curling":view.Curling=new QuestCurling(holder,room,owned,font);break;
                    // 2.25: the mail rush and the living scales draw themselves (QuestMailRush.cs, QuestScales.cs).
                    case "mailrush":view.Points=puzzle["buttons"].Select(V).ToArray();view.Mail=new QuestMailRush(holder,room,owned,font);break;
                    case "scales":view.Scales=new QuestScales(holder,room,owned,font);break;
                }
                yield return null;
                if(view.Type=="memory")view.Off=new bool[view.Points.Length];
                view.Dials=MakeInstruments(view,brass,slate,walnut,amber,mint);
                yield return null;
                view.Rail=new QuestRail(holder,view.Id,view.BoardAt,view.BoardNormal,area,brass,slate,amber,critical,mint,owned);
                view.Inlay=Inlays(view,brass,teal,view.Type=="reach"?amber:mint);
                list.Add(view);
            }
            views=list.ToArray();HallStaging.Part=null;
            yield return null;
            reticle=MakeReticle();
            yield return null;
            keeper=QuestKeeper.Load(holder,owned);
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
        // 2.25: the last half minute of a room is in red, on its board and in the mission line.
        static string Urgent(int seconds)=>seconds<=30?"<color=#FF6A50>"+Clock(seconds)+"</color>":Clock(seconds);
        // What is left of a run: its level's own limit from its real start, less what mistakes cost on hard. From a
        // server without levels, the authored limit from `started`.
        int Remaining(View view,JObject run)
        {
            // The clock stops at the end (2.25: the server's `remaining` holds still through the beat).
            if(run["finale"] is JObject)return (int?)run["remaining"]??0;
            ulong tick=(ulong?)NativeCabaretClient.World?["tick"]??0;
            if(run["begun"]!=null&&run["limit"]!=null){ulong begun=(ulong)run["begun"];if(tick<begun)tick=begun;return Mathf.Max(0,(int)run["limit"]-(int)((tick-begun)/(ulong)NativeCabaretClient.TickHz)-((int?)run["penalty"]??0));}
            ulong started=(ulong?)run["started"]??0;if(tick==0)tick=started;int elapsed=(int)((tick>started?tick-started:0)/(ulong)NativeCabaretClient.TickHz);return Mathf.Max(0,view.Limit-elapsed);
        }
        // How a room is told it is not played at normal: on its board and in the mission line.
        static string LevelWords(JObject run)=>(string)run?["level"]=="hard"?L.T("сложно"):(string)run?["level"]=="easy"?L.T("легко"):"";
        static bool Hard(JObject run)=>(string)run?["level"]=="hard";
        // Chimes follow confirmed team progress. Joining mid-run should be silent.
        string notice;float noticeUntil;int lastHalf,lastFall;
        string cueRun;int cueStep,cueSlips,cueRefused;float flashAt=-9;Color flashColor;View flashView;Color flashBase;
        static int Steps(View view,JObject state)
        {
            int I(string key)=>(int?)state[key]??0;
            switch(view.Type)
            {
                case "wardrobe":
                    if(!(state["photo"] is JObject torn))return 0;
                    return view.Tailor!=null?Tailor.Steps(torn):((bool?)torn["found"]==true?1:0)+((bool?)torn["placed"]==true?1:0);
                case "sequence":case "voyage":case "cellar":return I("entered");
                case "deliver":case "sort":return I("placed");
                case "order":return I("done");case "toss":return I("hit");case "memory":return I("matched");
                case "mirrors":return I("lit");case "gather":return I("inside");case "floor":return I("arrived")+8*I("half");
                case "pipes":return (bool?)state["flowing"]==true?1:0;
                case "boiler":return I("steady")/5;
                case "mailrush":case "scales":return I("steps");
                case "relay":return I("streak");case "simon":case "loom":case "plates":return I("round");
                case "safe":case "snowman":case "curling":return I("steps");
            }
            return 0;
        }
        static void Chime(bool good)
        {
            if(CabaretPlugin.Active?.Foley?.QuestCue(good)==true)return;
            var menu=MenuManager.instance;var at=Camera.main?Camera.main.transform.position:Vector3.zero;
            if(menu)(good?menu.soundConfirm:menu.soundDeny)?.Play(at);
        }
        void Cue(View view,JObject run)
        {
            if(!(run["state"] is JObject state))return;
            string id=view.Id+"@"+((ulong?)run["begun"]??(ulong?)run["started"]??0);int step=Steps(view,state),slips=(int?)run["mistakes"]??0;
            // What the server settles on its first ticks (the beam already at the first mirror) is how the room begins, not a step.
            ulong tick=(ulong?)NativeCabaretClient.World?["tick"]??0,begun=(ulong?)run["begun"]??0;bool settling=view.Type=="mirrors"&&begun>0&&tick<begun+(ulong)(NativeCabaretClient.TickHz*.25f);
            int half=(int?)state["half"]??0, falls=(int?)state["fell"]?[1]??0;
            void Notify(string text){notice=text;noticeUntil=Time.unscaledTime+2.4f;}
            if(cueRun!=id)noticeUntil=0;
            else if(half!=lastHalf)Notify(L.T("Смена ролей · новый путь"));
            else if(falls>lastFall)Notify(L.T("Путь изменился · сверьтесь с галереей"));
            lastHalf=half;lastFall=falls;
            if(cueRun==id&&!settling)
            {
                if(view.Tailor!=null && state["photo"] is JObject photo && !(bool)photo["found"])
                {
                    var trail=(JArray)photo["trail"];
                    if(slips>cueSlips)
                        Notify(!view.Tailor.OnLock?L.T("Здесь пусто · сверьтесь с загадкой"):
                            (string)run["level"]=="easy"?L.T("Другой знак · попробуйте снова"):L.T("Код сброшен · бирки на месте"));
                    else if(step>cueStep && step==trail.Count && step>0)
                        Notify(L.F("Бирка {0} · {1}",step,Tailor.Shape(trail[step-1])));
                }
                // The creaking floor cracks under a wrong step and the drawers of memory are learnt by mismatching: no buzzer there.
                bool slipped=slips>cueSlips&&view.Type!="floor"&&view.Type!="memory";
                if(slipped){if(view.Type!="mailrush"&&view.Type!="safe"&&view.Type!="scales"&&view.Type!="simon"&&view.Type!="loom")Chime(false);Flash(view,new Color(1f,.42f,.32f));Debug.Log("[Native Cabaret] QUEST CUE slip "+view.Id+" "+slips);}
                else if(step>cueStep){if(view.Type!="simon"&&view.Type!="mailrush"&&view.Type!="scales"&&view.Type!="curling"&&view.Type!="loom")Chime(true);Flash(view,Green);Debug.Log("[Native Cabaret] QUEST CUE step "+view.Id+" "+step);}
            }
            // The range (2.25): the right tub by the same hand again is not counted.
            int refused=(int?)state["refused"]??0;
            if(cueRun==id&&refused>cueRefused){Chime(false);Flash(view,new Color(1f,.7f,.3f));Notify(L.T("Не в счёт · передайте ход другому"));}
            TimeCue(view,run,id);
            cueRun=id;cueStep=step;cueSlips=slips;cueRefused=refused;
            // Back to the board's own colour after the flash.
            if(flashView!=null&&flashView.Board?.Text){float t=(Time.time-flashAt)/.6f;flashView.Board.Text.color=t>=1?flashBase:Color.Lerp(flashColor,flashBase,t*t);if(t>=1)flashView=null;}
        }
        void Flash(View view,Color color)
        {
            if(view.Board==null||!view.Board.Text)return;
            keeper?.Respond(color==Green);
            if(flashView!=view){if(flashView!=null&&flashView.Board?.Text)flashView.Board.Text.color=flashBase;flashBase=view.Board.Text.color;}
            flashView=view;flashColor=color;flashAt=Time.time;
        }
        static string OwnerName(int actor){string name=NativeCabaretClient.NameFor(actor);return string.IsNullOrWhiteSpace(name)?L.T("Игрок ")+actor:name.Length>14?name.Substring(0,13)+"…":name;}
        static string OwnerTag(JArray owners,int i){if(owners==null||i>=owners.Count)return "";int a=(int)owners[i];if(a==0)return "";return "\n<size=45%>"+(a==CabaretNetwork.Actor?L.T("ваш"):OwnerName(a).Replace("<","‹"))+"</size>";}
        /// «Команда «Лисы» · Сундук · 0:47 · без ошибок · +10» (the title left out on the room's own board).
        internal static string ResultLine(JObject quest,int team,string title,JObject fin)
        {
            var t=quest["teams"]?.FirstOrDefault(x=>(int)x["id"]==team);string name=(string)t?["name"];
            string who=string.IsNullOrEmpty(name)?L.T("Команда ")+team:L.T("Команда «")+name.Replace("<","‹")+L.Close;int seconds=(int?)fin["seconds"]??0,mistakes=(int?)fin["mistakes"]??0;
            if((string)fin["outcome"]!="solved")return who+(title!=null?" · "+title:"")+L.T(" · <color=#FF8A6A>время вышло</color>");
            return who+(title!=null?" · "+title:"")+" · "+seconds/60+":"+(seconds%60).ToString("00")+" · "+(mistakes==0?L.T("без ошибок"):L.T("ошибок ")+mistakes)+" · <color=#FFD15A>+"+(int?)fin["points"]+"</color>"
                +((bool?)fin["record"]==true?L.T("\n<color=#FFD15A>Рекорд комнаты")+((bool?)fin["alltime"]==true?L.T(" за всё время"):L.T(" вечера"))+"!</color>":"");
        }
        static string Plain(string line)=>System.Text.RegularExpressions.Regex.Replace(line,"</?color[^>]*>","").Replace("\n"," · ");
        /// The room's payoff, for whoever is near enough to see it (the team inside, the stage's camera, passers-by).
        void Payoff(View view,JObject fin,bool inside,Vector3 body)
        {
            bool solved=(string)fin["outcome"]=="solved";float seconds=((float?)fin["length"]??0f)/Mathf.Max(1f,NativeCabaretClient.TickHz);
            Vector3 centre=view.Type=="voyage"?body:view.Centre;var eye=Camera.main?Camera.main.transform.position:body;
            if(view.Type=="voyage"&&!inside)return;
            // A participant can still have the menu or a remote camera active when
            // the one-shot result arrives. Distance only culls spectators.
            if(!inside && (eye-centre).sqrMagnitude>45f*45f)return;
            var puzzle=view.Def["puzzle"];
            Vector3 Zone(JToken z){var lo=V(z["min"]);var hi=V(z["max"]);return new Vector3((lo.x+hi.x)/2,lo.y+.6f,(lo.z+hi.z)/2);}
            Vector3[] focus;
            switch(view.Type)
            {
                case "deliver":case "scale":case "order":focus=new[]{Zone(puzzle["zone"])};break;
                case "floor":case "gather":focus=new[]{Zone(puzzle["goal"])};break;
                case "reach":focus=new[]{V(puzzle["button"])};break;
                case "plates":focus=new[]{V(puzzle["lever"])};break;
                case "mirrors":focus=new[]{V(puzzle["receiver"])};break;
                case "toss":focus=puzzle["targets"].Select(Zone).ToArray();break;
                case "sort":focus=puzzle["bins"].Select(Zone).ToArray();break;
                case "loom":case "boiler":case "simon":case "memory":case "sequence":case "cellar":case "relay":focus=view.Points;break;
                case "voyage":focus=new[]{body+Vector3.up*2.5f};break;
                // 2.25: the safe's open door, the snowman in its ring, the house at the end of the sheet.
                case "safe":focus=new[]{view.Points[19]+new Vector3(.6f,.8f,0)};break;
                case "snowman":focus=new[]{Zone(puzzle["build"])+Vector3.up*1.2f};break;
                case "curling":focus=new[]{new Vector3((float)puzzle["x"],(float?)puzzle["floor"]??0f,(float)puzzle["tee"])+Vector3.up*.6f};break;
                case "mailrush":focus=new[]{Zone(puzzle["wagon"])};break;
                case "scales":focus=new[]{V(puzzle["pivot"]),V(puzzle["pans"][0])+Vector3.up*.8f,V(puzzle["pans"][1])+Vector3.up*.8f};break;
                default:focus=new[]{view.Centre+Vector3.up*1.2f};break;
            }
            Vector3 size=view.Def["size"] is JArray sz?V(sz):new Vector3(8,4,8);
            // Announce a result once. Curling has a different result for each side.
            bool live=view.Running && (inside || (eye-centre).sqrMagnitude<12f*12f);
            QuestPayoff.Play(view.Type,solved,centre,size,focus,seconds,live&&view.Type!="curling"&&view.Type!="simon");
            if(live&&solved)view.Curling?.Win();
            // The belfry answers with every bell at once.
            if(live&&solved&&view.Type=="simon")for(int i=0;i<view.Bells.Length;i++)Ring(view,i,true,.36f);
            if(view.Type=="voyage"&&solved)NightSky.Surge(1);
        }
        static string TeamName(JObject quest,int team){var t=quest["teams"]?.FirstOrDefault(x=>(int)x["id"]==team);string name=(string)t?["name"];return string.IsNullOrEmpty(name)?L.T("Команда ")+team:name;}
        // Short line under the room title: what the puzzle's public state says right now. A level's own numbers
        // (`hold`, `band`, `pairs`, `length`, `rounds`, ...) come with the state; from a server without levels, from the room.
        string Status(View view,JObject state,JObject run=null)
        {
            switch(view.Type)
            {
                case "mailrush":return QuestMailRush.Status(state);
                case "scales":{int reader=(int?)state["reader"]??0;return QuestScales.Status(state,reader==0?"":reader==CabaretNetwork.Actor?L.T("вы"):OwnerName(reader));}
                case "wardrobe":
                {
                    int hold=(int?)state["hold"]??1;
                    // The torn photograph says what to wear and which face to make; the board only says what to do.
                    if(state["photo"] is JObject photo)
                    {
                        if((bool)photo["placed"])return L.T("Повторите фотографию\nНаденьте костюмы со снимка и сделайте то же лицо")+(hold>1?L.T(" — держите ")+hold+L.T(" с"):"");
                        if((bool)photo["found"])return L.T("Повторите фотографию\nВторая половина найдена — поднесите её к раме");
                        if(view.Tailor!=null)return Tailor.Goal(photo,run,true);
                        int clue=photo["clue"]?.Type==JTokenType.Integer?(int)photo["clue"]:-1;
                        return L.T("Повторите фотографию\nСнимок порван: вторая половина где-то в комнате")+(clue>=0&&clue<view.Names.Length?L.T("\n<size=80%>Подсказка: ")+view.Names[clue].ToLowerInvariant()+"</size>":"");
                    }
                    return L.T("Костюмы: ")+string.Join(", ",state["costumes"].Select(c=>ChristmasWardrobe.Options[Mathf.Clamp((int)c-1,0,ChristmasWardrobe.Options.Count-1)].Name))+L.T("\nВсе вместе — эмоция № ")+(int)state["face"]+(hold>1?L.T(", держите ")+hold+L.T(" с"):"");
                }
                case "sequence":return Coded(state)?Dispatch(state):L.T("Шифр: <b>")+string.Join(" ",state["code"].Select(c=>((int)c+1).ToString()))+L.T("</b>\nВведено ")+(int)state["entered"]+L.T(" из ")+((JArray)state["code"]).Count;
                case "scale":return L.T("Нужно ровно <b>")+((float)state["target"]).ToString("0.0")+L.T(" кг</b>\nНа весах ")+((float)state["current"]).ToString("0.0")+L.T(" кг");
                case "deliver":return (int?)state["carriers"]>1?L.T("Несите вместе · держат ")+state["hands"]+"/"+state["carriers"]+L.T("\nОтпустите сундук на постаменте"):L.T("Отпустите сундук на постаменте");
                case "sort":return L.T("Разложено ")+(int)state["placed"]+L.T(" из ")+(int)state["total"];
                case "reach":return L.T("Сложите ступени из ящиков\nНажмите кнопку под потолком");
                case "floor":
                    bool blackouts=Hard(run)&&(int?)state["half"]==1&&(int?)state["lamp_rows"]<=2;
                    return L.T("Переход ")+(1+((int?)state["half"]??0))+L.T(" · дошли ")+CountOf((int)state["arrived"],state["walkers"])+
                        (blackouts?L.T("\nНа каждом развороте лампа гаснет на 2 с"):L.T("\nПосле перехода меняемся ролями"));
                case "boiler":{var band=state["band"]??view.Def["puzzle"]["band"];return L.T("Держим ")+(int)state["steady"]+L.T(" из ")+((int?)state["hold"]??(int?)view.Def["puzzle"]["hold"]??15)+L.T(" с")+(LevelWords(run).Length>0?L.T("\nЗелёная зона: ")+(int)(float)band[0]+"–"+(int)(float)band[1]:"")+((bool?)state["paired"]==true?L.T("\nПо стрелкам сбросьте пар и смените вентиль"):state["owners"]!=null?L.T("\nСвои вентили"):"")+((float?)state["coupled"]>0?L.T("\nПар уходит в соседний котёл"):"");}
                case "memory":return L.T("Пар найдено: ")+(int)state["matched"]/2+L.T(" из ")+((int?)state["pairs"]??view.Points.Length/2);
                case "mirrors":return (int)state["lit"]==view.Points.Length ? L.T("Луч дошёл · ")+((int?)state["plates_needed"]==1?L.T("займите одну плиту"):L.T("займите плиты вместе")):L.T("Луч прошёл ")+(int)state["lit"]+L.T(" из ")+view.Points.Length;
                case "gather":return L.T("Уложите доски в пазы\nЗа мостом ")+CountOf((int)state["inside"],state["total"]);
                case "pipes":return (bool?)state["flowing"]==true?L.T("Вода пошла · удержите поток"):L.T("Воду к фонтану справа\nМокрых секций: ")+state["wet"].Count(w=>(int)w==1);
                case "order":
                {
                    var kinds=(JArray)view.Def["puzzle"]["kinds"];int done=(int)state["done"];
                    return L.T("Рецепт, по порядку:\n")+string.Join(" · ",state["recipe"].Select((k,i)=>{string name=Food.TryGetValue((string)kinds[(int)k],out var n)?n:(string)kinds[(int)k];return (i<done?"<color=#66FF80>":i==done?"<color=#FFD966>":"<color=#EDE6CC>")+(i+1)+" "+name+"</color>";}));
                }
                case "plates":{int rounds=(int?)state["rounds"]??1;return (rounds>1?L.T("Груз ")+(((int?)state["round"]??0)+1)+L.T(" из ")+rounds+". ":"")+L.T("Сколько человек на плите:\n<b>")+string.Join("  ·  ",state["need"].Select(n=>((int)n).ToString()))+L.T("</b>\nПотом — рычаг");}
                case "toss":return L.T("Бочки по порядку: <b>")+string.Join("  ",state["order"].Select(o=>((int)o+1).ToString()))+L.T("</b>\nПопаданий ")+(int)state["hit"]+L.T(" из ")+((JArray)state["order"]).Count+((int?)state["throwers"]>1?((string)run?["level"]=="hard"?L.T("\nКаждый попадает по разу, потом снова"):L.T("\nПопадает каждый раз другой")):"");
                case "relay":return ((bool?)state["accepted"]==true?L.T("Зачтено · ждите · "):L.T("Подряд "))+(int)state["streak"]+L.T(" из ")+((int?)state["length"]??(int)view.Def["puzzle"]["length"]);
                case "cellar":return L.T("Найдено ")+(int)state["entered"]+L.T(" из ")+((JArray)state["code"]).Count+(Hard(run)?L.T("\nОшибётесь — знаки поменяются местами"):"");
                case "simon":
                {
                    int rounds=(int?)state["rounds"]??(int)view.Def["puzzle"]["rounds"],first=(int?)state["first"]??(int)view.Def["puzzle"]["first"],round=(int)state["round"];
                    return L.T("Круг ")+Mathf.Min(round+1,rounds)+L.T(" из ")+rounds+"\n"+((bool)state["listening"]?L.T("Повторите: ")+(int)state["entered"]+L.T(" из ")+(first+round):(bool?)state["by_ear"]==true?L.T("Слушайте — колокола не светятся"):L.T("Слушайте колокола"))+(state["owners"]!=null?L.T("\nУ каждого свои"):"");
                }
                case "snowman":return QuestSnowman.Status(state,(bool?)state["secret"]!=true);
                case "curling":return QuestCurling.Status(state);
                case "loom":return LoomRibbon.Status(state);
                case "safe":return L.T("Открыто ")+(int)state["opened"]+L.T(" из ")+(int)state["total"]+L.T("\n<size=70%>Ошибка стоит ")+(int)state["fine"]+L.T(" с")+((bool?)state["rotate"]==true?L.T(" · после каждого модуля у сейфа другой"):"")+"</size>";
                case "voyage":return (bool)state["departed"]?L.T("Знаки над путями\nВведено ")+(int)state["entered"]+L.T(" из ")+((JArray)state["code"]).Count+(state["near"]!=null?L.T("\nЗнак — в замок, когда проехали"):"")+((bool?)state["in_time"]==true?L.T("\nКаждый знак — до следующего"):""):L.T("Поезд отправляется")+((bool?)state["in_time"]==true?L.T("\nКаждый знак — до следующего"):"");
            }
            return "";
        }
        static readonly Color Cream=new Color(.96f,.9f,.72f),Gold=new Color(1f,.82f,.35f),Green=new Color(.4f,1f,.5f),Hidden=new Color(1,1,1,0);
        void Ring(View view,int bell,bool glow=true,float gain=1)
        {
            if(bell<0||bell>=view.Bells.Length)return;
            if(glow)view.Choir.Strike(bell);
            var voice=view.Bells[bell];
            if(voice&&voice.isActiveAndEnabled)voice.PlayOneShot(voice.clip,gain);
        }
        // staff: runs the evening or films it. inside: the local player is in this room (or aboard, for the night run).
        void Present(View view,JObject run,JObject quest,bool staff,bool inside,Vector3 body)
        {
            int team=(int?)run?["team"]??0;
            // On the gallery (the floor's, the library's): high up and over its deck, which runs 2.2 m deep along the
            // room's low-z wall. Height alone let someone standing on furniture, or jumping off it, read what is the gallery's.
            bool solo=inside&&(bool?)run["state"]?["solo"]==true;
            bool gallery=inside&&OnGallery(view,body);
            bool privileged=solo||staff||gallery;
            if(view.Inlay)
            {
                bool show=team!=0&&(inside||staff)&&(view.Type!="mirrors"||(int?)run["state"]?["lit"]==view.Points.Length);
                if(view.Inlay.activeSelf!=show)view.Inlay.SetActive(show);
            }
            if(team==0)
            {
                bool justEnded=view.Running;
                if(justEnded&&view.Dials!=null){view.Dials.Root.gameObject.SetActive(false);view.Dials.Fresh=true;}
                view.Running=false;view.Rail.Hide();
                view.Tailor?.Idle();
                if(flashView==view){view.Board.Text.color=flashBase;flashView=null;}
                view.Finale=null;
                Set(view.Board,"<b>"+view.Title+L.T("</b>\n<size=70%>свободно</size>"));
                if(justEnded)view.Board.Text.GetComponent<FestiveLettering.LetteringHand>()?.RevealNow();
                foreach(var m in view.Marks)if(view.Type!="sequence"&&view.Type!="toss"&&view.Type!="simon")Set(m,"");
                if(view.Beam)view.Beam.positionCount=0;foreach(var t in view.Tiles)t.sharedMaterial=tilePlain;
                view.Boiler?.Idle();view.Floor?.Idle();view.Photo?.Idle();view.Safe?.Idle();view.Snowman?.Idle();view.Curling?.Idle(quest);view.Mail?.Idle();view.Scales?.Idle();if(view.Safe!=null)for(int i=0;i<view.Off.Length;i++)view.Off[i]=true;
                foreach(var r in view.Signs)Show(r,null,Hidden);foreach(var r in view.Row)Show(r,null,Hidden);foreach(var r in view.Backs)Show(r,null,Hidden);
                view.Pipes?.Idle();
                view.Loom?.Idle();view.Ribbon?.Hide();
                view.Choir?.Idle();view.Beat=view.Rung=-1;
                return;
            }
            string lastBoard=view.Board.Last;
            var state=(JObject)run["state"];
            // Resolve the floor once for the boards, the signs and the player's mission line.
            if(view.Floor!=null)
            {
                // The wing can change before the local body leaves the hall.
                // Being off the gallery alone does not mean a walker has arrived.
                var offset=body-view.Centre;
                var size=view.Def["size"];
                bool arrived=inside && Mathf.Abs(offset.x)<=(float)size[0]*.5f && Mathf.Abs(offset.z)<=(float)size[2]*.5f;
                view.Floor.Present(run,view.Index,inside,staff,gallery,arrived);
            }
            bool swapping=view.Floor?.AwaitingRole==true;
            string hint=swapping?"":Hint(view,run);
            string status=swapping?L.T("Смена ролей · новый путь"):Status(view,state,run);
            // The telegraph's code is for the board's side of the glass only, as the photolab's called sign: the one at the
            // buttons has to be told it (through clear glass it read from the buttons too, and one player did it alone).
            if(view.Type=="sequence"&&!solo&&!staff&&!(inside&&ReadsGlass(view,body)))
            status=L.T("Шифр виден только с той стороны стекла")+"\n"+state["entered"]+"/"+state["code"].Count();
            bool secret=view.Type=="sort"&&(bool?)view.Def["puzzle"]["secret"]==true;
            // Hard: the bins carry their numbers only, and the board says which wants what.
            bool strict=view.Type=="sort"&&(bool?)state["strict"]==true;
            if(secret||strict)
            {
                // The catalogue is this room's secret: it is written out only for someone standing on the gallery.
                var names=(JArray)view.Def["puzzle"]["kinds"];var where=(JArray)state["wants"];
                string catalogue=string.Join(" · ",where.Select((w,i)=>(i+1)+" "+(Kinds.TryGetValue((string)names[(int)w],out var k)?k.name:(string)names[(int)w])));
                status+=privileged||!secret?"\n"+catalogue:L.T("\n<size=70%>Каталог читают с галереи</size>");
            }
            if(view.Type=="snowman")status=QuestSnowman.Status(state,staff||(bool?)state["secret"]!=true||(inside&&view.Snowman.OnGallery(body)));
            // Clock and progress are a single fitted instrument; the travelling
            // one is attached to the moving lock below.
            if(view.Type!="voyage")view.Rail.Show(ProgressRatio(view,state),Remaining(view,run),run);
            // The level, and on hard what the mistakes have cost so far.
            string level=LevelWords(run);int fined=(int?)run["penalty"]??0;
            // Do not write the live objective over the result on every frame. The server only
            // holds this state for 2–3.5 seconds, shorter than some chalk transitions.
            if(run["finale"] is JObject fin)
            {
                string beat=view.Id+"@"+((ulong?)run["begun"]??(ulong?)run["started"]??0);
                if(view.Finale!=beat)
                {
                    view.Finale=beat;
                    int credited=(int?)fin["team"]??team;
                    string result=ResultLine(quest,credited,null,fin);
                    int rival=(int?)state["rival"]??0;
                    if(view.Type=="curling"&&rival!=0&&quest["results"] is JArray log)
                    {
                        // The scoreboard is shared. Show each side's actual award, including a scoring draw.
                        var pair=log.OfType<JObject>().Reverse().Where(r=>(string)r["room"]==view.Id).Take(2).ToArray();
                        var red=pair.FirstOrDefault(r=>(int)r["team"]==team);
                        var blue=pair.FirstOrDefault(r=>(int)r["team"]==rival);
                        if(red!=null&&blue!=null)
                        {
                            string Side(JObject r)=>TeamName(quest,(int)r["team"]).Replace("<","‹")+"  +"+((int?)r["points"]??0);
                            result="<color=#FF9686>"+Side(red)+"</color>   ·   <color=#97C8FF>"+Side(blue)+"</color>";
                            if(inside)
                            {
                                var mine=Member(quest,rival)?blue:red;
                                fin=new JObject(fin) { ["outcome"]=(string)mine["outcome"] };
                            }
                        }
                    }
                    Set(view.Board,"<b>"+view.Title+"</b>\n"+result);
                    view.Board.Text.GetComponent<FestiveLettering.LetteringHand>()?.RevealNow();
                    Payoff(view,fin,inside,body);
                }
            }
            else
            {
                view.Finale=null;
                string line=TeamName(quest,team).Replace("<","‹")+" · "+Urgent(Remaining(view,run))+
                    (level.Length>0?" · "+level:"")+(fined>0?" · −"+fined+L.T(" с"):"");
                string header="<color=#FFD68A><b>"+view.Title+"</b></color>\n<size=72%><color=#94EDD9>"+line+"</color></size>";
                Set(view.Board,header+"\n"+status+(string.IsNullOrEmpty(hint)?"":"\n<size=70%><i>"+hint+"</i></size>"));
            }
            // A chalk wipe takes longer than some updates, and can leave the
            // previous reader's clue on the glass after a teleport.
            if(!view.Running || lastBoard!=view.Board.Last)
                view.Board.Text.GetComponent<FestiveLettering.LetteringHand>()?.RevealNow();
            ShowInstruments(view,state);
            view.Running=true;
            var eye=Camera.main?Camera.main.transform:null;
            switch(view.Type)
            {
                case "pipes":view.Pipes.Show(state);break;
                case "plates":
                {
                    var need=(JArray)state["need"];var stand=(JArray)state["stand"];
                    for(int i=0;i<view.Marks.Length&&i<need.Count;i++)
                    {
                        int n=(int)need[i],s=(int)stand[i];Set(view.Marks[i],"<b>"+n+L.T("</b>\n<size=34%>стоит ")+s+"</size>",s==n?Green:Color.white);
                        if(eye){var away=view.Marks[i].Text.transform.position-eye.position;away.y=0;if(away.sqrMagnitude>.01f)view.Marks[i].Text.transform.rotation=Quaternion.LookRotation(away,Vector3.up);}
                    }
                    break;
                }
                case "relay":
                {
                    var symbols=(JArray)state["symbols"];int show=(int)state["show"];
                    for(int i=0;i<view.Signs.Length&&i<symbols.Count;i++)Show(view.Signs[i],signs[(int)symbols[i]%signs.Length],Gold);
                    // The called sign is for the reader's side of the glass only: the others have to be told.
                    bool readers=solo||staff||(inside&&ReadsGlass(view,body));
                    Show(view.Row[0],signs[show%signs.Length],readers?((bool?)state["accepted"]==true?Green:Gold):Hidden);
                    break;
                }
                case "cellar":
                {
                    var symbols=(JArray)state["symbols"];var code=(JArray)state["code"];int entered=(int)state["entered"];
                    bool carried=NativeProps.Nearest("lantern",view.Centre,out var lantern);
                    // Marks are only there in the lantern's light, wherever it is carried or left.
                    for(int i=0;i<view.Signs.Length&&i<symbols.Count;i++){float glow=carried?Mathf.Clamp01((3.6f-Vector3.Distance(lantern,view.Points[i]))/1.2f):0;Show(view.Signs[i],signs[(int)symbols[i]%signs.Length],new Color(Gold.r,Gold.g,Gold.b,glow));}
                    for(int i=0;i<view.Row.Length;i++)
                        Show(view.Row[i],i<code.Count?signs[(int)code[i]%signs.Length]:null,i<entered?Green:i==entered?Gold:Cream);
                    break;
                }
                case "simon":
                    view.Choir.Show(run,state,inside);
                    break;
                case "voyage":
                {
                    var code=(JArray)state["code"];int entered=(int)state["entered"];
                    // 2.25: a sign's symbol is readable only once the train is near it (the server's `near`, the same moment for all); a 2.24 world has no `near` and shows them all.
                    int near=(int?)state["near"]??int.MaxValue;
                    for(int i=0;i<view.Signs.Length&&i<code.Count;i++)
                    {
                        if(i<near)Show(view.Signs[i],signs[(int)code[i]%signs.Length],i<entered?Green:Gold);else Show(view.Signs[i],null,Hidden);Show(view.Backs[i],signs[0],new Color(.03f,.04f,.09f,.88f));
                        if(eye){var turn=Quaternion.LookRotation(view.Signs[i].transform.position-eye.position,Vector3.up);view.Signs[i].transform.rotation=turn;view.Backs[i].transform.rotation=turn;}
                    }
                    // From the end seats, a row along the aisle projects onto itself. Face the
                    // entire grid toward this rider and aim at the same points that are drawn.
                    var car=inside?ExcursionTrain.CarNear(body):null;
                    var centre=car?car.TransformPoint(Vector3.up*1.8f):Vector3.zero;
                    var look=eye?centre-eye.position:Vector3.zero;
                    var grid=look.sqrMagnitude>.001f?Quaternion.LookRotation(look,Vector3.up):Quaternion.identity;
                    bool ready=CanEnterSign(state);
                    if(car&&eye)view.Rail.Ride(centre,grid,ProgressRatio(view,state),Remaining(view,run),run);
                    else view.Rail.Hide();
                    for(int i=0;i<view.Row.Length;i++)
                    {
                        if(!car||!eye){Show(view.Row[i],null,Hidden);view.Points[i]=Vector3.one*1e6f;continue;}
                        view.Points[i]=centre+grid*view.Local[i];
                        view.Row[i].transform.SetPositionAndRotation(view.Points[i],grid);
                        Show(view.Row[i],signs[i%signs.Length],ready?Gold:new Color(.65f,.78f,.81f));
                    }
                    break;
                }
                case "sort":
                    var kinds=(JArray)view.Def["puzzle"]["kinds"];var wants=(JArray)state["wants"];
                    for(int i=0;i<view.Marks.Length&&i<wants.Count;i++)
                    {
                        var k=Kinds.TryGetValue((string)kinds[(int)wants[i]],out var info)?info:((string)kinds[(int)wants[i]],Color.white);
                        if(secret)Set(view.Marks[i],privileged?(i+1)+"\n<size=55%>"+k.Item1+"</size>":(i+1).ToString(),privileged?k.Item2:Color.white);else if(strict)Set(view.Marks[i],(i+1).ToString(),Color.white);else Set(view.Marks[i],k.Item1,k.Item2);
                    }
                    break;
                case "boiler":view.Boiler.Show(view,state);break;
                case "mailrush":view.Mail?.Present(run,staff,inside,body);break;
                case "scales":view.Scales?.Present(run,staff,inside,body,view.Owners);break;
                case "safe":view.Safe?.Present(state,staff,inside,body,view.Off,Elapsed(run),view.Finale!=null);break;
                case "snowman":view.Snowman?.Present(state,staff,inside,body);break;
                case "loom":
                    view.Owners=(JArray)state["owners"];
                    view.Loom.Present(run,quest,staff,inside,body);
                    if(inside && Member(quest,team) && !(run["finale"] is JObject))
                        view.Ribbon.Show(run,state,Remaining(view,run),LoomRibbon.Station(view,state,LoomCentre(body)));
                    else view.Ribbon.Hide();
                    break;
                case "curling":view.Curling?.Present(run,quest,staff,inside,body);break;
                case "wardrobe":
                {
                    if(view.Photo==null)break;
                    // The picture is taken by those who will see it: the team in the room and the staff.
                    view.Photo.Present(state,staff||inside);
                    var torn=state["photo"] as JObject;
                    if(view.Tailor!=null)
                    {
                        view.Tailor.Present(torn,run,(staff||inside)&&view.Finale==null,body);
                        break;
                    }
                    bool found=torn!=null&&(bool)torn["found"];var searched=torn?["searched"] as JArray;int clue=torn?["clue"]?.Type==JTokenType.Integer?(int)torn["clue"]:-1;
                    for(int i=0;i<view.Points.Length;i++)
                    {
                        bool empty=searched!=null&&i<searched.Count&&(int)searched[i]==1;view.Off[i]=found||empty;
                        if(i<view.Marks.Length)Set(view.Marks[i],empty&&!found?L.T("пусто"):i==clue?"?":"",i==clue?Gold:new Color(.75f,.72f,.66f));
                    }
                    break;
                }
            }
        }
        void Update()
        {
            var defs=NativeCabaretClient.QuestDefs;
            if(defs==null){CabaretPlugin.Active?.Foley?.QuestMix(false,false);NightRun=false;if(views.Length>0)Clear();return;}
            if(!ReferenceEquals(defs,built)&&HallStaging.Loading)
            {
                // Built while the loading screen still holds: the hall's frames wait for it (HallStaging.Holding).
                built=defs;HallStaging.Run(BuildSteps(defs),"quest rooms",e=>{Debug.LogWarning("[Native Cabaret] Quest rooms unavailable: "+e.GetType().Name+" "+e.Message);Clear();built=defs;RoomSound(null,null);});
                return;
            }
            if(!ReferenceEquals(defs,built)){try{Build(defs);}catch(Exception e){Debug.LogWarning("[Native Cabaret] Quest rooms unavailable: "+e.GetType().Name+" "+e.Message);Clear();built=defs;RoomSound(null,null);return;}}
            var quest=NativeCabaretClient.Quest;if(quest==null||!(quest["rooms"] is JArray runs)){keeper?.Hide();RoomSound(null,null);if(views.Length>0)Clear();return;}
            var mine=StageRoles.Mine;int here=mine?["wing"]!=null&&mine["wing"].Type==JTokenType.Integer?(int)mine["wing"]:-1;
            string role=(string)mine?["role"]?["kind"]??"guest";
            Vector3 body=PlayerController.instance&&PlayerController.instance.rb?PlayerController.instance.rb.position:Vector3.zero;
            // The night run is not a room: its team is wherever the train is.
            NightRun=false;
            if(here<0)for(int i=0;i<views.Length&&i<runs.Count;i++)if(views[i].Type=="voyage"&&Member(quest,(int?)runs[i]["team"]??0)){here=i;NightRun=true;break;}
            for(int i=0;i<views.Length&&i<runs.Count;i++)Present(views[i],(JObject)runs[i],quest,!PlayerList.Plays(role),here==i,body);
            Announce(quest);
            Hunt(quest,here<0&&role!="host"&&role!="operator",body);
            var view=here>=0&&here<views.Length&&here<runs.Count?views[here]:null;
            var run=view==null?null:runs[here] as JObject;
            int team=(int?)run?["team"]??0;
            bool playing=team!=0 && (Member(quest,team)||Member(quest,(int?)run["state"]?["rival"]??0));
            RoomSound(playing?view:null,playing?run:null);
            if(!playing){cueRun=null;timeRun=null;keeper?.Hide();return;}
            keeper?.Place(view.Rail);
            if(run["finale"] is JObject)
            {
                if(flashView==view){view.Board.Text.color=flashBase;flashView=null;}
                return;
            }
            Cue(view,run);
            var state=(JObject)run["state"];
            // The conductor replaces the generic mission line in the belfry.
            bool given=Time.unscaledTime<timeUntil;
            if(view.Choir!=null || view.Ribbon!=null)
            {
                if(given)SemiFunc.UIFocusText(view.Title+" · "+Urgent(Remaining(view,run))+" · "+timeNotice,Color.white,Gold,1f);
                Press(view,run);return;
            }
            string instruction=Time.unscaledTime<noticeUntil?notice:Direction(view,state,run,body);
            string tip=run["hint"]?.Type==JTokenType.String&&view.Type!="voyage"?L.T(" · см. доску"):"";
            string level=Hard(run)?L.T(" · сложно"):(string)run["level"]=="easy"?L.T(" · легко"):"";
            SemiFunc.UIFocusText(view.Title+" · "+Urgent(Remaining(view,run))+(given?" · "+timeNotice:level+" · "+instruction+tip),Color.white,Gold,1f);
            Press(view,run);
        }
        // The host's hunt: things lie about the estate, and the server says where one is only once somebody
        // has come near it. Each is drawn where it lies, glowing and turning; standing by it offers to take it.
        void Hunt(JObject quest,bool playing,Vector3 body)
        {
            var hunt=quest["hunt"] as JObject;bool running=hunt!=null&&(bool?)hunt["running"]==true;
            var shown=running?((JArray)hunt["items"]).Select(V).ToList():new List<Vector3>();int kind=Mathf.Clamp((int?)hunt?["kind"]??0,0,HuntKinds.Length-1);
            for(int i=hidden.Count-1;i>=0;i--)if(hidden[i].Kind!=kind||!shown.Any(p=>(p-hidden[i].At).sqrMagnitude<.01f)){if(hidden[i].Root)Destroy(hidden[i].Root);hidden.RemoveAt(i);}
            foreach(var at in shown)
            {
                if(hidden.Any(h=>(h.At-at).sqrMagnitude<.01f)||!holder)continue;
                var root=new GameObject("Quest hunt item");root.transform.SetParent(holder,true);root.transform.position=at;
                var glow=root.AddComponent<Light>();glow.type=LightType.Point;glow.color=new Color(1f,.82f,.4f);glow.range=4.5f;glow.intensity=1.8f;glow.shadows=LightShadows.None;
                hidden.Add(new Stash{Root=root,At=at,Kind=kind});
            }
            foreach(var h in hidden)
            {
                if(!h.Root)continue;
                if(!h.Modelled&&QuestWing.Instance&&QuestWing.Instance.Ready)
                {
                    h.Modelled=true;var info=HuntKinds[h.Kind];var model=QuestWing.Instance.PropModel(info.asset,Vector3.one*.5f,h.Root.transform,info.tint);
                    if(!model){var plain=GameObject.CreatePrimitive(PrimitiveType.Cube);Destroy(plain.GetComponent<Collider>());plain.transform.SetParent(h.Root.transform,false);plain.transform.localScale=Vector3.one*.35f;var mat=new Material(WardrobeModels.LitShader());if(mat.HasProperty("_Color"))mat.SetColor("_Color",new Color(1f,.8f,.3f));owned.Add(mat);plain.GetComponent<Renderer>().sharedMaterial=mat;}
                }
                // Lying on the ground it would be one more prop: it hovers, turns and breathes light.
                h.Root.transform.position=h.At+Vector3.up*(.12f+.07f*Mathf.Sin(Time.time*2.1f+h.At.x));h.Root.transform.rotation=Quaternion.Euler(0,Time.time*70f,0);
            }
            int round=(int?)hunt?["round"]??0;var found=hunt?["found"] as JArray;int count=(int?)hunt?["count"]??0;
            if(huntRound<0){huntRound=round;huntFound=found?.Count??0;huntRunning=running;}
            else
            {
                var info=HuntKinds[kind];
                if(running&&(round!=huntRound||!huntRunning))Banner(L.T("ИЩЕМ: ")+info.what.ToUpperInvariant(),new Color(1f,.85f,.35f),5);
                else if(found!=null&&found.Count>huntFound&&round==huntRound)
                {
                    var last=found[found.Count-1];bool mine=(int)last["actor"]==CabaretNetwork.Actor;
                    NightSky.Surge(.6f);
                    if(mine)Banner(L.T("НАЙДЕНО! +")+((int?)built?["hunt"]?["points"]??10),new Color(.4f,1f,.5f),3);
                    else NoticeCards.Show(NoticeIcon.Find,((string)last["name"]??L.T("Игрок"))+L.T(" — находка ")+found.Count+L.T(" из ")+count,key:"hunt");
                }
                else if(!running&&huntRunning&&round==huntRound&&(found?.Count??0)<count)NoticeCards.Show(NoticeIcon.Find,L.T("Поиск окончен: найдено ")+(found?.Count??0)+L.T(" из ")+count,key:"hunt");
                huntRound=round;huntFound=found?.Count??0;huntRunning=running;
            }
            if(!running||!playing)return;
            var names=hunt["hint"] as JArray;// The mission line holds about two short lines: three places by name, the rest by count.
            string where=names!=null&&names.Count>0?L.T(" · ищите: ")+string.Join(", ",names.Take(3).Select(n=>L.T((string)n)))+(names.Count>3?L.T(" и ещё ")+(names.Count-3):""):"";
            SemiFunc.UIFocusText(L.T("Поиск · ")+HuntKinds[kind].name+L.T(" · найдено ")+(found?.Count??0)+L.T(" из ")+count+" · "+Clock((int?)hunt["remaining"]??0)+where,Color.white,new Color(1f,.85f,.3f),1f);
            var pc=PlayerController.instance;if(!pc||!pc.rb)return;
            float reach=((float?)built?["hunt"]?["reach"]??1.9f)-.15f;var centre=body+Vector3.up*.9f;
            if(!hidden.Any(h=>Vector3.Distance(centre,h.At)<=reach))return;
            var key=CabaretPlugin.UseKey;PromptFrame=Time.frameCount;SemiFunc.UIItemInfoText(null,Pad.Hint("["+key+L.T("]  Забрать: ")+HuntKinds[kind].what,true));
            if(Application.isFocused&&Cursor.lockState==CursorLockMode.Locked&&WorldKeys.Down(key))NativeCabaretClient.QuestAction(new JObject{{"action","quest_press"},{"button",0}});
        }
        static bool Member(JObject quest,int team)=>team!=0&&quest["teams"]?.Any(t=>(int)t["id"]==team&&t["members"].Any(m=>(int)m==CabaretNetwork.Actor))==true;
        // Something within arm's reach that can be pressed: say so in the item prompt and press on the use key.
        static bool CanEnterSign(JObject state) => (bool?)state["departed"]==true &&
            (state["passed"]==null || (int)state["entered"]<(int)state["passed"]);
        static Vector3 LoomCentre(Vector3 feet)=>PhotoBooth.BodyCentre(PlayerController.instance,feet);
        static int Target(View view,JObject state,Vector3 body,Transform look)
        {
            // The timing strip can be watched while looking at the distant cloth.
            // Each player has exactly one console. Never fire a neighbouring one.
            if(view.Type=="loom")
            {
                int station=LoomRibbon.Station(view,state,body);
                return station>=0 && LoomRibbon.CanPress(state,station)?station:-1;
            }
            if(view.Type=="simon"&&(bool?)state["listening"]==false ||
               view.Type=="relay"&&(bool?)state["accepted"]==true ||
               view.Type=="voyage"&&!CanEnterSign(state))return -1;
            int best=-1;
            float bestScore=float.MaxValue;
            bool aimed=view.Type=="voyage" || view.Tailor!=null;
            if(view.Tailor!=null && (bool?)state["photo"]?["found"]==true)return -1;
            for(int i=0;i<view.Points.Length;i++)
            {
                float distance=Vector3.Distance(body,view.Points[i]);if(distance>PressReach)continue;
                // Prefer what is looked at; distance breaks ties (a wall of drawers is all "near").
                var aim=view.Tailor?.Aim(i)??view.Points[i];
                if(view.Tailor?.OnLock==true)
                {
                    // Intersect the key face so a near miss cannot press its neighbour.
                    float toward=Vector3.Dot(look.forward,view.BoardNormal);
                    if(toward>=-.01f)continue;
                    float t=Vector3.Dot(aim-look.position,view.BoardNormal)/toward;
                    if(t<=0 || Vector3.Distance(look.position+look.forward*t,aim)>.15f)continue;
                }
                if(view.Type=="simon")
                {
                    // The reach anchor is in front of the yoke. Aim at the
                    // real bell or its plaque, even while standing on the mark.
                    var facing=Facing(aim,view.Centre);
                    aim-=facing*.52f;
                    var toward=-Vector3.Dot(look.forward,facing);
                    if(toward>.001f)
                    {
                        float t=-Vector3.Dot(aim-look.position,facing)/toward;
                        aim.y=Mathf.Clamp(look.position.y+t*look.forward.y,view.Centre.y+.34f,view.Centre.y+1.92f);
                    }
                }
                if(view.Type=="sequence")
                {
                    // Allow aiming at either end of the tall switch, including its moving register.
                    var label=view.Marks[i].Text.transform.position;
                    if(look.forward.x>.001f)
                        aim.y=Mathf.Clamp(look.position.y+(aim.x-look.position.x)*look.forward.y/look.forward.x,aim.y,label.y);
                }
                if(view.Type=="memory")
                {
                    // Treat the span from the letter to the handle as one target.
                    var letter=view.Marks[i].Text.transform.position;
                    aim=letter;
                    if(look.forward.z>.001f)
                    {
                        float depth=(letter.z-look.position.z)/look.forward.z;
                        aim.x=Mathf.Clamp(look.position.x+depth*look.forward.x,letter.x,view.Points[i].x);
                    }
                }
                float angle=Vector3.Angle(look.forward,aim-look.position);
                // A rider mostly looks out at the line: the lock only answers when a sign of it is looked at, or the use key would enter one blind.
                if(angle>(aimed?24f:55f))continue;
                float score=angle+distance*4;if(score<bestScore){bestScore=score;best=i;}
            }
            // Pick the nearest target under the gaze first. Skipping a disabled
            // drawer during the search silently activates its neighbour.
            if(best<0 || best<view.Off.Length && view.Off[best])return -1;
            if(view.Type=="cellar"&&!view.Signs[best].enabled)return -1;
            return best;
        }
        void Press(View view,JObject run)
        {
            var state=(JObject)run["state"];
            var pc=PlayerController.instance;
            if(view.Points.Length==0||!pc||!pc.rb||!Camera.main)return;
            var look=Camera.main.transform;
            // The server measures reach from the middle of the body.
            int best=Target(view,state,view.Ribbon!=null?LoomCentre(pc.rb.position):pc.rb.position+Vector3.up*.9f,look);
            if(best<0)return;
            var key=CabaretPlugin.UseKey;
            string what=view.Type=="loom"?L.T("Поймать нить"):view.Type=="mailrush"?(best==0?L.T("Штамп: час назад"):best==1?L.T("Штамп: час вперёд"):L.T("Поставить штамп")):view.Type=="safe"&&view.Safe!=null?view.Safe.What(best):view.Type=="wardrobe"&&best<view.Names.Length?view.Names[best]:view.Type=="sequence"?L.T("Нажать кнопку ")+Call(state,best):view.Type=="boiler"?L.T("Стравить давление"):view.Type=="memory"?L.T("Открыть ящик"):view.Type=="mirrors"?L.T("Повернуть зеркало"):view.Type=="pipes"?L.T("Повернуть трубу"):view.Type=="plates"?L.T("Потянуть рычаг"):view.Type=="relay"?L.T("Нажать рамку"):view.Type=="cellar"?L.T("Нажать знак"):view.Type=="simon"?L.T("Ударить в колокол ")+(best+1):view.Type=="voyage"?L.T("Ввести знак: ")+SignNames[best%SignNames.Length]:L.T("Нажать");
            // Somebody else's valve or bell (2.25): named, and the key does nothing.
            if(view.Owners!=null&&best<view.Owners.Count&&(int)view.Owners[best]!=0&&(int)view.Owners[best]!=CabaretNetwork.Actor)
            {PromptFrame=Time.frameCount;SemiFunc.UIItemInfoText(null,(view.Type=="boiler"?L.T("Вентиль"):L.T("Колокол"))+" — "+OwnerName((int)view.Owners[best]));return;}
            MarkTarget(view,best,look);
            PromptFrame=Time.frameCount;SemiFunc.UIItemInfoText(null,Pad.Hint("["+key+"]  "+what,true));
            bool accepting=Application.isFocused&&Cursor.lockState==CursorLockMode.Locked;
            if(accepting&&WorldKeys.Down(key))
                NativeCabaretClient.QuestAction(PressMessage(view,run,best));
        }
        static JObject PressMessage(View view,JObject run,int button)
        {
            var press=new JObject{{"action","quest_press"},{"button",button}};
            if(view.Ribbon!=null)
            {
                press["begun"]=(ulong)run["begun"];
                press["attempt"]=(uint)run["state"]["attempt"];
            }
            else if(view.Tailor!=null)
            {
                press["begun"]=(ulong)run["begun"];
                press["attempt"]=(uint)run["state"]["photo"]["attempt"];
            }
            return press;
        }
        // Starts, results and midnight, for whoever they concern.
        // Both sides are booked together, the non-winning side first.
        // The live rink can have reset before the results reach this guest.
        static bool CurlingMatch(JObject last,JToken room,JArray list,int first)
        {
            if((string)last["room"]!="curling")return false;
            if(room?["state"] is JObject state&&(int?)state["rival"]>0)return true;
            int i=list.IndexOf(last);
            if(i<first||i+1>=list.Count)return false;
            var other=list[i+1];
            return (string)other["room"]=="curling"&&(int?)other["team"]!=(int?)last["team"]
                &&(int?)other["seconds"]==(int?)last["seconds"]&&(string)other["level"]==(string)last["level"];
        }

        void Announce(JObject quest)
        {
            // Solved rooms toward midnight (2.25: `solved` of the host's `goal`; a 2.24 world: its clock of 12).
            int now=(int?)quest["solved"]??(int?)quest["minutes"]??0;var list=quest["results"] as JArray;int count=list?.Count??0;ulong strike=(ulong?)quest["struck"]??0;
            int offset=(int?)quest["result_offset"]??0;
            if(minutes<0){minutes=now;results=offset+count;struck=strike;return;}
            if(strike!=0&&struck==0){Banner(L.T("ПОЛНОЧЬ!"),new Color(1f,.85f,.35f),7);NightSky.Surge(1);NightSky.Fall(true);}
            else if(count>0&&offset+count>results&&list!=null)
            {
                // A single snapshot may settle several rooms, or both sides of a curling match.
                var last=(JObject)list[count-1];
                for(int i=count-1;i>=Math.Max(0,results-offset);i--)
                    if(list[i] is JObject item&&Member(quest,(int)item["team"])){last=item;break;}
                string outcome=(string)last["outcome"];if(outcome=="solved")NightSky.Surge(1);string title=views.FirstOrDefault(v=>v.Id==(string)last["room"])?.Title??"";
                bool ours=quest["teams"]?.Any(t=>(int)t["id"]==(int)last["team"]&&t["members"].Any(m=>(int)m==CabaretNetwork.Actor))==true;
                // A 2.25 world plays the room's own payoff with the game's success sound; a 2.24 one only has the chime.
                bool beat=quest["solved"]!=null;
                if(ours&&outcome!="skipped"&&!(beat&&outcome=="solved"))Chime(outcome=="solved");
                // The result line: the room's beat (`finale`, while it lasts) knows whether it was a record.
                var room=(quest["rooms"] as JArray)?.FirstOrDefault(r=>(string)r["id"]==(string)last["room"]);
                var finish=room?["finale"] as JObject;
                if(((int?)finish?["team"]??(int?)room?["team"])!=(int)last["team"])finish=null;
                var fin=new JObject{{"outcome",outcome},{"seconds",last["seconds"]},{"mistakes",last["mistakes"]},{"points",last["points"]??0},{"record",finish?["record"]??false},{"alltime",finish?["alltime"]??false}};
                int goal=(int?)quest["goal"]??(int?)built?["goal"]??12;
                if(ours)
                {
                    bool match=CurlingMatch(last,room,list,Math.Max(0,results-offset));
                    Banner(outcome=="solved"?L.T("РЕШЕНО"):outcome=="timeout"?(match?L.T("МАТЧ ЗАВЕРШЁН"):L.T("ВРЕМЯ ВЫШЛО")):L.T("КОМНАТА ЗАКРЫТА"),outcome=="solved"?new Color(.4f,1f,.5f):new Color(1f,.5f,.35f),4);
                    if(beat&&outcome=="solved")NoticeCards.Show(NoticeIcon.Solved,title,Plain(ResultLine(quest,(int)last["team"],null,fin)),NoticeSound.None);
                }
                else if(outcome=="solved"&&beat)NoticeCards.Show(NoticeIcon.Solved,title,Plain(ResultLine(quest,(int)last["team"],null,fin))+L.T(" — решено ")+now+L.T(" из ")+goal);
                else if(outcome=="solved")NoticeCards.Show(NoticeIcon.Solved,TeamName(quest,(int)last["team"])+L.T(" прошла «")+title+L.T("» — на часах ")+now+L.T(" из ")+goal);
            }
            minutes=now;results=offset+count;struck=strike;
            if(Time.unscaledTime<bannerUntil)SemiFunc.UIBigMessage(banner,"{!}",28f,bannerColor,Color.white);
        }
        void Banner(string text,Color color,float seconds){banner=text;bannerColor=color;bannerUntil=Time.unscaledTime+seconds;}
    }
}
