using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // These are visual attachments to the baked furniture. The server still
        // tests reach at the original button, drawer and mirror anchors.
        sealed class Instruments
        {
            internal Transform Root;
            internal Transform[] Moving, Sights;
            internal Renderer[] Lamps, Plates;
            internal Material Mint, Amber, Idle, Ice;
            internal Vector3[] Beam;
            internal int Entered;
            internal bool Fresh=true;
        }

        static readonly string[] Calls={"A1","B2","A3","B1","A2","B3"};
        static bool Coded(JObject s)=>s["shift"]?.Type==JTokenType.Integer;
        static string Call(JObject s,int i)=>Coded(s)?Calls[(i+(int)s["shift"])%6]:(i+1).ToString();
        static string Dispatch(JObject s)
        {
            var code=(JArray)s["code"];
            int entered=(int)s["entered"],start=Mathf.Max(0,Mathf.Min(entered,code.Count-1)/3*3);
            return L.T("Телеграмма ")+(start/3+1)+"/"+((code.Count+2)/3)+"\n<size=126%><b>"+
                string.Join("  ",code.Skip(start).Take(3).Select((b,k)=>
                    (start+k<entered?"<color=#73F0AD>":start+k==entered?"<color=#FFD679>":"<color=#E8E5CD>")+Call(s,(int)b)+"</color>"))+"</b></size>";
        }

        Instruments MakeInstruments(View v,Material brass,Material slate,Material wood,Material amber,Material mint)
        {
            if(v.Type!="memory"&&v.Type!="mirrors"&&v.Type!="sequence")return null;
            int n=v.Points.Length;
            var d=new Instruments{Moving=new Transform[n],Sights=new Transform[n],Lamps=new Renderer[n],
                Mint=mint,Amber=amber,Idle=slate,Ice=Metal(new Color(.18f,.52f,.82f),new Color(.15f,.54f,1.02f))};
            var root=d.Root=new GameObject("Instruments • "+v.Id).transform;
            root.SetParent(holder,true);
            var z=Vector3.forward;var y=Vector3.up;var x=Vector3.right;
            Transform Node(string name,Vector3 p,Vector3 normal)
            {
                var t=new GameObject(name).transform;t.SetParent(root,false);t.SetPositionAndRotation(p,Quaternion.LookRotation(-normal));return t;
            }
            // Reuse the first assembly's meshes. Keep dynamic parts independent.
            var kit=new QuestKit();var trim=new QuestKit();var face=new QuestKit();var lamp=new QuestKit();
            var q=Quaternion.identity;
            var proto=Node("Instrument",Vector3.zero,Vector3.back);
            if(v.Type=="memory")
            {
                kit.Box(z*.142f,new Vector3(1.203f,.47f,.298f));
                face.Box(-z*.012f,new Vector3(1.145f,.41f,.022f));
                trim.Box(-z*.027f-x*.34f,new Vector3(.374f,.365f,.021f));
                lamp.Box(-z*.042f-x*.34f,new Vector3(.342f,.332f,.015f));
                for(int i=-1;i<=1;i+=2)
                {
                    trim.Box(y*(.214f*i),new Vector3(1.18f,.012f,.029f));
                    trim.Cylinder(new Vector3(.19f+i*.155f,0,-.042f),q,.038f,.075f);
                    for(int j=-1;j<=1;j+=2)trim.Cylinder(new Vector3(.545f*i,.165f*j,-.028f),q,.017f,.018f,8);
                }
                trim.Cylinder(new Vector3(.19f,0,-.082f),Quaternion.Euler(0,90,0),.023f,.349f);
                kit.Make(proto,wood,"Walnut drawer",owned);
                face.Make(proto,slate,"Inlaid face",owned);
                trim.Make(proto,brass,"Handle and frame",owned);
                lamp.Make(proto,slate,"Lens",owned);
            }
            else if(v.Type=="sequence")
            {
                kit.Box(Vector3.zero,new Vector3(.58f,.4f,.075f));
                face.Box(-z*.048f,new Vector3(.512f,.334f,.034f));
                for(int i=-1;i<=1;i+=2)
                {
                    trim.Cylinder(new Vector3(i*.261f,0,-.05f),q,.014f,.024f,8);
                    trim.Box(new Vector3(i*.133f,-.49f,.034f),new Vector3(.023f,.65f,.023f));
                    trim.Box(new Vector3(i*.133f,-.795f,-.008f),new Vector3(.032f,.04f,.114f));
                }
                trim.Box(new Vector3(0,-.795f,-.05f),new Vector3(.287f,.036f,.042f));
                lamp.Box(new Vector3(0,-.163f,-.072f),new Vector3(.25f,.02f,.014f));
                kit.Make(proto,brass,"Telegraph register",owned);
                face.Make(proto,slate,"Enamel",owned);trim.Make(proto,brass,"Stanchions",owned);
                lamp.Make(proto,amber,"Lens",owned);
            }
            else
            {
                d.Beam=new Vector3[n+2];
                face.Cylinder(Vector3.zero,q,.393f,.035f,48);
                trim.Ring(-z*.02f,q,.385f,.013f,48);
                trim.Ring(-z*.02f,q,.258f,.007f,40);
                for(int i=0;i<32;i++)
                {
                    var turn=Quaternion.Euler(0,0,11.25f*i);
                    trim.Box(turn*y*.345f-z*.022f,new Vector3(.013f,i%8==0?.066f:.024f,.016f),turn);
                }
                face.Make(proto,Metal(new Color(.06f,.15f,.24f),new Color(.015f,.054f,.093f)),"Silvered glass",owned);
                trim.Make(proto,brass,"Divisions",owned);
                lamp.Cylinder(-z*.064f,q,.079f,.048f,20);
                lamp.Box(y*.169f-z*.055f,new Vector3(.036f,.244f,.02f));
                lamp.Box(y*.267f-z*.056f,new Vector3(.077f,.077f,.02f),Quaternion.Euler(0,0,45));
                lamp.Make(proto,amber,"Lens",owned);
                for(int i=-1;i<=1;i+=2)
                {
                    var turn=Quaternion.Euler(0,0,42*i);
                    kit.Box(y*.368f+turn*y*.057f-z*.055f,new Vector3(.039f,.146f,.025f),turn);
                }
                kit.Make(proto,d.Ice,"Notch",owned);
            }
            // Clone the bare metalwork before attaching each unique text label.
            var fittings=new Transform[n];
            for(int i=0;i<n;i++)fittings[i]=i==0?proto:Instantiate(proto,root,false);
            for(int i=0;i<n;i++)
            {
                var t=fittings[i];
                var light=t.Find("Lens");d.Lamps[i]=light.GetComponent<Renderer>();
                var p=v.Points[i];var mark=v.Marks[i].Text.transform;
                if(v.Type=="memory")
                {
                    t.position=p-z*.436f;
                    mark.SetParent(t,false);mark.localPosition=new Vector3(-.34f,0,-.059f);
                    mark.localRotation=q;
                    d.Moving[i]=t;
                }
                else if(v.Type=="sequence")
                {
                    t.SetPositionAndRotation(p+y*.55f+x*.10f,Quaternion.LookRotation(x));
                    mark.SetParent(t,false);mark.localPosition=-z*.084f;
                    mark.localRotation=q;
                    v.Marks[i].Text.rectTransform.sizeDelta=new Vector2(.495f,.31f);
                    d.Moving[i]=t;
                }
                else
                {
                    var normal=p.x<v.Centre.x?x:-x;
                    t.SetPositionAndRotation(p+normal*.115f-y*.147f,Quaternion.LookRotation(-normal));
                    d.Sights[i]=t.Find("Notch");d.Moving[i]=light;
                    d.Beam[i+1]=t.position+normal*.104f;
                    mark.position=t.position+y*.705f;
                }
            }
            if(v.Type=="mirrors")
            {
                // The old beam began and ended in midair. Two wall lamps terminate it.
                var puzzle=v.Def["puzzle"];
                for(int j=0;j<2;j++)
                {
                    var p=V(puzzle[j==0?"source":"receiver"]);
                    var normal=j==0?x:-z;
                    var t=Node(j==0?"Emitter":"Receiver",p,normal);
                    var baseKit=new QuestKit();
                    baseKit.Cylinder(z*.42f,q,.082f,.814f);
                    baseKit.Cylinder(z*.72f,q,.25f,.086f,24);
                    baseKit.Cylinder(z*.09f,q,.232f,.126f,24);
                    baseKit.Ring(Vector3.zero,q,.203f,.026f);
                    baseKit.Make(t,brass,"Mount",owned);
                    var lens=new QuestKit();lens.Cylinder(Vector3.zero,q,.166f,.072f,24);
                    lens.Make(t,j==0?amber:d.Ice,"Quartz",owned);
                    d.Beam[j==0?0:n+1]=p;
                }
                d.Plates=puzzle["plates"].Select(a=>{
                    var p=(V(a["min"])+V(a["max"]))* .5f;
                    var circle=new QuestKit();circle.Ring(new Vector3(p.x,v.Centre.y+.037f,p.z),Quaternion.Euler(90,0,0),.37f,.012f,32);
                    return circle.Make(root,amber,"Footplate",owned).GetComponent<Renderer>();
                }).ToArray();
            }
            root.gameObject.SetActive(false);
            return d;
        }

        static void Face(Renderer r,Material paint){if(r.sharedMaterial!=paint)r.sharedMaterial=paint;}
        static void ShowInstruments(View v,JObject s)
        {
            var d=v.Dials;if(d==null)return;
            if(!d.Root.gameObject.activeSelf)d.Root.gameObject.SetActive(true);
            float dt=Time.unscaledDeltaTime;
            if(v.Type=="sequence")
            {
                int entered=(int)s["entered"];
                for(int i=0;i<d.Moving.Length;i++)
                {
                    bool hit=entered>0&&(int)s["code"][entered-1]==i;
                    if(hit&&d.Entered!=entered&&!d.Fresh)d.Moving[i].position-=Vector3.up*.063f;
                    var home=v.Points[i]+Vector3.up*.55f+Vector3.right*.1f;
                    d.Moving[i].position=Vector3.MoveTowards(d.Moving[i].position,home,.32f*dt);
                    Face(d.Lamps[i],hit?d.Mint:d.Amber);
                    Set(v.Marks[i],Call(s,i),hit?Green:Cream);
                }
                d.Entered=entered;
            }
            else if(v.Type=="memory")
            {
                var peek=s["glimpse"] as JArray;
                var drawers=(JArray)s["drawers"];
                // The sixteen drawers use up to eight symbols. Count pairs once
                // without an allocating LINQ scan for every moving drawer.
                int seen=0, pairs=0;
                for(int i=0;i<drawers.Count;i++)
                {
                    int symbol=(int)drawers[i];
                    if(symbol<0)continue;
                    int bit=1<<symbol;
                    pairs|=seen&bit;
                    seen|=bit;
                }
                for(int i=0;i<d.Moving.Length;i++)
                {
                    int symbol=(int)drawers[i];
                    bool matched=symbol>=0&&(pairs&(1<<symbol))!=0;
                    bool bonus=peek!=null&&(int)peek[0]==i;
                    v.Off[i]=symbol!=-1;
                    if(bonus)symbol=(int)peek[1];
                    var home=v.Points[i]-Vector3.forward*(.436f+(bonus?.065f:matched?.088f:symbol>=0?.174f:0));
                    var t=d.Moving[i];t.position=d.Fresh?home:Vector3.Lerp(t.position,home,1-Mathf.Exp(-19*dt));
                    Face(d.Lamps[i],bonus?d.Ice:matched?d.Mint:symbol>=0?d.Amber:d.Idle);
                    Set(v.Marks[i],symbol==-2?"—":symbol<0?"":Letters[symbol%Letters.Length],symbol<0?Cream:new Color(.055f,.068f,.107f));
                }
            }
            else
            {
                int lit=(int)s["lit"];
                for(int i=0;i<d.Moving.Length;i++)
                {
                    var angle=Quaternion.Euler(0,0,-90*(int)s["angle"][i]);
                    var t=d.Moving[i];
                    t.localRotation=d.Fresh?angle:Quaternion.RotateTowards(t.localRotation,angle,515*dt);
                    bool axis=s["axis"] is JArray;
                    d.Sights[i].gameObject.SetActive(axis);
                    if(axis)d.Sights[i].localRotation=Quaternion.Euler(0,0,-90*(int)s["axis"][i]);
                    Face(d.Lamps[i],i<lit?d.Mint:d.Amber);
                    Set(v.Marks[i],(i+1).ToString(),i<lit?Green:i==lit?Gold:Cream);
                }
                for(int i=0;i<d.Plates.Length;i++)
                {
                    d.Plates[i].enabled=lit>=v.Points.Length;
                    Face(d.Plates[i],(bool?)s["occupied"]?[i]==true?d.Mint:d.Amber);
                }
                v.Beam.positionCount=Mathf.Min(lit+2,d.Beam.Length);
                for(int i=0;i<v.Beam.positionCount;i++)v.Beam.SetPosition(i,d.Beam[i]);
            }
            d.Fresh=false;
        }
    }
}
