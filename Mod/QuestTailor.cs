using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // Each discovered tag stays pinned to its hiding place so a teammate can
        // read the number and shape back, even after a missed combination.
        sealed class Tailor
        {
            static readonly string[] Numbers = {"1","2","3","4"};
            static readonly int[] Symbols = {4, 6, 7, 5}; // star, moon, heart, diamond
            static readonly Color Mint = new Color(.45f, 1f, .82f);
            readonly View room;
            readonly GameObject root;
            readonly Transform[] pins;
            readonly SpriteRenderer[] emblems, keys;
            readonly Label[] labels;
            readonly Transform[] caps;
            readonly Sprite[] sprites;
            readonly Material velvet, lit;
            readonly Renderer[] buttons;
            readonly int[] order;
            readonly float[] changed;
            readonly Quaternion[] rest;
            ulong start;
            internal bool OnLock { get; private set; }

            static int Count(JObject photo) => ((JArray)photo["trail"]).Count;
            internal static int Steps(JObject photo) => Count(photo)+(int)photo["entered"]+
                ((bool)photo["found"]?1:0)+((bool)photo["placed"]?1:0);
            internal static string Shape(JToken tag) => SignNames[Symbols[(int)tag["sign"]]];
            static bool Lock(JObject photo) => Count(photo)==(int)photo["need"] && (int)photo["entered"]<Count(photo);

            internal static string Goal(JObject photo, JObject run, bool board)
            {
                int need=(int)photo["need"], n=Count(photo);
                if(Lock(photo))
                {
                    string order=Hard(run)?L.T("Бирки в обратном порядке"):L.T("Бирки по порядку");
                    string tally=(int)photo["entered"]+"/"+need;
                    return (board?L.T("Нажмите знаки под рамой")+"\n":L.T("Замок под рамой")+" · ")+order+" · "+tally;
                }
                string clue=L.T((string)photo["riddle"]);
                if(n==need)return L.T("Половина снимка")+(board?"\n":" · ")+clue;
                string tag=L.T("Найдите бирку")+" "+(n+1)+"/"+need;
                return board?tag+" · "+L.T("запомните знак")+"\n"+clue:tag+" · "+clue;
            }

            // The server tests reach to the furniture. Pin the ribbon to its
            // visible surface, including the two crowns above eye level.
            static (Vector3 offset,float yaw,float pitch) Mount(int place) => place switch
            {
                0 => (new Vector3(-.33f,.08f,.32f),135,14),       // luggage
                1 => (new Vector3(.18f,.12f,.24f),-144,0),       // coat
                2 => (new Vector3(.16f,.03f,0),-90,17),         // armchair
                3 or 4 => (new Vector3(0,.12f,.03f),0,0),     // doors
                5 => (new Vector3(-.085f,.09f,0),90,0),         // pendulum
                6 => (new Vector3(.105f,-.04f,0),-90,12),       // drawer
                7 => (new Vector3(-.19f,-.052f,-.08f),130,90),   // rug hem
                8 => (new Vector3(-.055f,-.01f,0),-90,-7),       // painting
                9 => (new Vector3(-.03f,.1f,0),-90,0),           // looking glass
                10 => (new Vector3(0,-.16f,-.40f),0,-3),       // clear the moulding below the crest
                11 => (new Vector3(-.28f,-.33f,0),90,-9),      // clock finial
                _ => (Vector3.up*.2f,0,0)
            };

            internal static string Hint(JObject photo, JObject run, View room)
            {
                if(Lock(photo))
                {
                    int next=(int)photo["entered"];
                    if(Hard(run))next=Count(photo)-1-next;
                    return L.F("Следующая кнопка — {0}",Shape(photo["trail"][next]));
                }
                return photo["clue"]?.Type==JTokenType.Integer?room.Names[(int)photo["clue"]]:"";
            }

            internal Tailor(QuestRooms ui, View v, JArray anchors, Material brass, Material slate, Material walnut)
            {
                room=v;
                sprites=ui.signs;
                root=new GameObject("Tailor’s lock and tags");
                root.transform.SetParent(ui.holder,true);
                var front=v.BoardNormal;
                var turn=Quaternion.LookRotation(-front);
                var places=v.Points;
                v.Points=places.Concat(anchors.Select(V)).ToArray();
                v.Names=v.Names.Concat(Symbols.Select(s=>L.F("Нажать знак {0}",SignNames[s]))).ToArray();
                v.Off=new bool[v.Points.Length];
                velvet=ui.Metal(new Color(.37f,.034f,.06f),new Color(.075f,.005f,.01f));
                lit=ui.Metal(new Color(.04f,.40f,.35f),new Color(.02f,.25f,.18f));
                var trim=ui.Metal(new Color(.94f,.67f,.31f),new Color(.44f,.245f,.07f));
                Transform Part(string name,Vector3 at,Quaternion rotation)
                {
                    var t=new GameObject(name).transform;
                    t.SetParent(root.transform,false);
                    t.SetPositionAndRotation(at,rotation);
                    return t;
                }
                SpriteRenderer Icon(Transform t,float size,float depth)
                {
                    var icon=ui.Sign("Embroidered symbol",Vector3.zero,Vector3.back,size);
                    icon.transform.SetParent(t,false);
                    icon.transform.localPosition=Vector3.back*depth;
                    return icon;
                }
                // Four push buttons recessed into one brass-edged case.
                var panel=Part("Portrait combination", (V(anchors[0])+V(anchors[3]))*.5f,turn);
                var wood=new QuestKit(); var edge=new QuestKit(); var inset=new QuestKit();
                wood.Box(Vector3.forward*.065f,new Vector3(1.50f,.39f,.105f));
                edge.Box(Vector3.forward*.014f,new Vector3(1.45f,.346f,.022f));
                inset.Box(Vector3.forward*.002f,new Vector3(1.418f,.31f,.018f));
                foreach(int side in new[]{-1,1})
                {
                    edge.Box(new Vector3(.688f*side,0,-.012f),new Vector3(.048f,.048f,.012f),Quaternion.Euler(0,0,45));
                    foreach(int y in new[]{-1,1})
                        edge.Cylinder(new Vector3(.68f*side,.123f*y,-.014f),Quaternion.identity,.012f,.012f);
                }
                buttons=new Renderer[4]; caps=new Transform[4]; keys=new SpriteRenderer[4];
                for(int k=0;k<4;k++)
                {
                    var at=V(anchors[k]);
                    var local=panel.InverseTransformPoint(at);
                    edge.Ring(local+Vector3.back*.022f,Quaternion.identity,.125f,.014f,32);
                    caps[k]=Part("Symbol key",at,turn);
                    var cap=new QuestKit();
                    cap.Cylinder(Vector3.back*.025f,Quaternion.identity,.109f,.062f,32);
                    buttons[k]=cap.Make(caps[k],velvet,"Enamel",ui.owned).GetComponent<Renderer>();
                    keys[k]=Icon(caps[k],.177f,.058f);
                }
                wood.Make(panel,walnut,"Walnut",ui.owned);
                edge.Make(panel,brass,"Gilt",ui.owned);
                inset.Make(panel,slate,"Recess",ui.owned);

                // Share one button and one stitched grosgrain ribbon mesh across the room.
                var pin=new QuestKit(); var ribbon=new QuestKit(); var thread=new QuestKit();
                pin.Ring(Vector3.zero,Quaternion.identity,.054f,.009f);
                pin.Cylinder(Vector3.zero,Quaternion.identity,.048f,.012f,24);
                for(int i=-1;i<=1;i+=2)
                {
                    thread.Box(new Vector3(0,0,-.012f),new Vector3(.012f,.061f,.009f),Quaternion.Euler(0,0,45*i));
                    for(int j=0;j<9;j++)
                        thread.Box(new Vector3(.112f*i,-.034f-j*.039f,0),new Vector3(.007f,.022f,.005f));
                    ribbon.Box(new Vector3(.065f*i,-.348f,.014f),new Vector3(.126f,.081f,.012f),Quaternion.Euler(0,0,-i*16));
                }
                ribbon.Box(new Vector3(0,-.184f,.016f),new Vector3(.26f,.354f,.015f));
                var pinMesh=pin.Build("Brass stud");var tapeMesh=ribbon.Build("Claret tape");var stitchMesh=thread.Build("Basting");
                ui.owned.Add(pinMesh);ui.owned.Add(tapeMesh);ui.owned.Add(stitchMesh);
                void Sew(Transform t,Mesh mesh,Material material)
                {
                    var g=new GameObject(mesh.name);g.transform.SetParent(t,false);
                    g.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=material;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                pins=new Transform[places.Length];emblems=new SpriteRenderer[pins.Length];labels=new Label[pins.Length];
                order=new int[pins.Length];changed=new float[pins.Length];rest=new Quaternion[pins.Length];
                for(int i=0;i<pins.Length;i++)
                {
                    var (offset,yaw,pitch)=Mount(i);
                    rest[i]=Quaternion.Euler(pitch,yaw,0);
                    pins[i]=Part("Tailor tag "+i,places[i]+offset,rest[i]);
                    Sew(pins[i],pinMesh,trim);
                    Sew(pins[i],tapeMesh,velvet);
                    Sew(pins[i],stitchMesh,trim);
                    emblems[i]=Icon(pins[i],.212f,.012f);
                    emblems[i].transform.localPosition+=Vector3.down*.252f;
                    var label=labels[i]=ui.Text("Tag number",Vector3.zero,Vector3.back,new Vector2(.19f,.123f),1.1f,Cream);
                    label.Text.transform.SetParent(pins[i],false);
                    label.Text.transform.localPosition=new Vector3(0,-.109f,-.015f);
                }
                Idle();
            }

            internal void Idle()
            {
                if(root.activeSelf)root.SetActive(false);
            }

            internal Vector3 Aim(int index) => index<pins.Length ? pins[index].TransformPoint(0,-.15f,0) : keys[index-pins.Length].transform.position;

            internal void Present(JObject photo, JObject run, bool visible, Vector3 body)
            {
                if(!visible || photo==null){Idle();return;}
                bool fresh=!root.activeSelf || start!=StartTick(run);
                start=StartTick(run);
                if(!root.activeSelf)root.SetActive(true);
                var trail=(JArray)photo["trail"];
                int entered=(int)photo["entered"];
                bool found=(bool)photo["found"];
                int clue=photo["clue"]?.Type==JTokenType.Integer?(int)photo["clue"]:-1;
                OnLock=Lock(photo);
                float now=Time.unscaledTime;
                for(int i=0;i<pins.Length;i++)
                {
                    int n=0;
                    for(int j=0;j<trail.Count;j++)if((int)trail[j]["spot"]==i)n=j+1;
                    bool empty=n==0 && (int)photo["searched"][i]!=0;
                    room.Off[i]=found || OnLock || empty || n>0;
                    int state=empty?-1:n;
                    if(fresh || state!=order[i])
                    {
                        changed[i]=fresh?now-1:now;
                        order[i]=state;
                    }
                    var pin=pins[i];
                    float distance=Vector3.Distance(room.Points[i],body+Vector3.up*.9f);
                    float near=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.1f,PressReach,distance));
                    bool show=!found && (n>0 || !OnLock && (near>0 || i==clue));
                    if(pin.gameObject.activeSelf!=show)pin.gameObject.SetActive(show);
                    if(!show)continue;
                    float t=Mathf.Clamp01((now-changed[i])/.38f);
                    float pop=Mathf.Sin(t*Mathf.PI);
                    pin.rotation=rest[i]*Quaternion.Euler(0,0,(empty?15*Mathf.Sin(t*16):-8)*pop);
                    float size=n>0?1f+.15f*pop:i==clue?.93f+.06f*Mathf.Sin(now*4):near*(empty?.52f:.68f);
                    pin.localScale=Vector3.one*size;
                    var tLabel=labels[i].Text.transform;
                    tLabel.localPosition=new Vector3(0,n>0?-.109f:-.18f,-.015f);
                    Set(labels[i],n>0?Numbers[n-1]:empty?"":"?",i==clue?Mint:Cream);
                    Show(emblems[i],n>0?sprites[Symbols[(int)trail[n-1]["sign"]]]:empty?sprites[3]:null,
                        n>0?Gold:new Color(1,.37f,.25f));
                }
                bool hint=(string)run["level"]=="easy" || run["hint"]?.Type==JTokenType.String;
                for(int k=0;k<keys.Length;k++)
                {
                    int index=pins.Length+k;
                    room.Off[index]=!OnLock;
                    bool down=false, guide=false;
                    for(int j=0;j<trail.Count;j++)
                    {
                        int slot=Hard(run)?trail.Count-1-j:j;
                        if((int)trail[slot]["sign"]==k){down=j<entered;guide=hint && j==entered && OnLock;}
                    }
                    var mat=down?lit:velvet;
                    if(buttons[k].sharedMaterial!=mat)buttons[k].sharedMaterial=mat;
                    var to=room.Points[index]-room.BoardNormal*(down?.031f:0);
                    caps[k].position=fresh?to:Vector3.MoveTowards(caps[k].position,to,.42f*Time.unscaledDeltaTime);
                    Show(keys[k],sprites[Symbols[k]],down?Mint:guide?Color.Lerp(Gold,Mint,.5f+.5f*Mathf.Sin(now*6)):
                        OnLock?Gold:new Color(.45f,.32f,.2f));
                }
            }
        }
    }
}
