using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // A brass double gauge mounted on the bottom stile of a board. Time
    // recedes above the etched ticks. The lower strip follows the actual
    // objective, so moving a book off its table also moves the gauge back.
    internal sealed class QuestRail
    {
        internal readonly Transform Root;
        internal readonly Vector3 Perch;
        internal readonly float Height;
        readonly Transform time, progress;
        readonly MeshRenderer signal;
        readonly Material gold, critical, mint;
        readonly float length;
        float shown;
        public QuestRail(Transform holder,string id,Vector3 at,Vector3 normal,Vector2 area,
            Material brass,Material slate,Material gold,Material critical,Material mint,List<Object> owned)
        {
            Root=new GameObject("Quest gauge • "+id).transform;
            Root.SetParent(holder,false);
            Root.SetPositionAndRotation(at+normal*.085f-Vector3.up*(area.y*.5f+.11f),Quaternion.LookRotation(-normal));
            bool ride=id=="voyage";
            length=ride?.81f:area.x-.22f;
            float edge=length*.5f;
            // On the narrow archive panel there's only room below the slate.
            Height=ride?.30f:id=="safe"?.35f:.73f;
            Perch=ride?new Vector3(-.70f,.06f,0):id=="safe"?new Vector3(0,-.48f,-.11f):
                new Vector3((id=="kitchen"||id=="bridge"?1:-1)*(edge+.67f),.05f,-.175f);

            var bezel=new QuestKit();
            bezel.Box(Vector3.zero,new Vector3(length+.24f,.152f,.055f));
            var enamel=new QuestKit();
            enamel.Box(new Vector3(0,0,-.03f),new Vector3(length+.212f,.128f,.016f));
            for(int side=-1;side<=1;side+=2)
            {
                var c=new Vector3(side*(edge+.057f),0,-.045f);
                bezel.Box(c,new Vector3(.065f,.065f,.025f),Quaternion.Euler(0,0,45));
                enamel.Cylinder(c+Vector3.back*.016f,Quaternion.identity,.014f,.014f,8);
            }
            for(int i=0;i<=12;i++)
                bezel.Box(new Vector3((i/12f-.5f)*length,0,-.05f),new Vector3(.009f,i%3==0?.044f:.018f,.012f));
            bezel.Make(Root,brass,"Brass case",owned);
            enamel.Make(Root,slate,"Enamel",owned);
            this.gold=gold;this.critical=critical;this.mint=mint;
            var bar=new QuestKit();
            bar.Box(new Vector3(.5f,0,0),new Vector3(1,.028f,.008f));
            time=bar.Make(Root,gold,"Time left",owned).transform;
            progress=bar.Make(Root,mint,"Team progress",owned).transform;
            time.localPosition=new Vector3(-edge,.032f,-.044f);
            progress.localPosition=new Vector3(-edge,-.032f,-.044f);
            signal=time.GetComponent<MeshRenderer>();
            Root.gameObject.SetActive(false);
        }

        internal void Hide(){if(Root.gameObject.activeSelf)Root.gameObject.SetActive(false);}
        internal void Ride(Vector3 at,Quaternion rotation,float fraction,int seconds,JObject run)
        {
            Root.SetPositionAndRotation(at+rotation*Vector3.down*.45f,rotation);
            Show(fraction,seconds,run);
        }
        internal void Show(float fraction,int seconds,JObject run)
        {
            bool fresh=!Root.gameObject.activeSelf;
            if(fresh)Root.gameObject.SetActive(true);
            var finale=run["finale"] as JObject;
            bool solved=(string)finale?["outcome"]=="solved";
            float left=Mathf.Clamp01(seconds/Mathf.Max(1f,(float?)run["limit"]??seconds));
            var colour=solved?mint:seconds<=30?critical:gold;
            if(signal.sharedMaterial!=colour)signal.sharedMaterial=colour;
            shown=solved?1:fresh?fraction:Mathf.MoveTowards(shown,fraction,Time.unscaledDeltaTime*2.5f);
            time.localScale=new Vector3(length*(solved?1:left),1,1);
            progress.localScale=new Vector3(length*shown,1,1);
        }
    }

    internal sealed partial class QuestRooms
    {
        Transform reticle;
        int focusFrame=-1;

        void LateUpdate()
        {
            if(reticle && reticle.gameObject.activeSelf && focusFrame!=Time.frameCount)
                reticle.gameObject.SetActive(false);
        }

        QuestKeeper keeper;
        static float ProgressRatio(View v,JObject s)
        {
            int I(string key)=>(int?)s[key]??0;
            int Count(string key)=>(s[key] as JArray)?.Count??0;
            float Ratio(float n,int d)=>d<=0?0:Mathf.Clamp01(n/d);
            switch(v.Type)
            {
                case "wardrobe":
                    if(s["photo"] is JObject photo)
                    {
                        if(v.Tailor!=null)return Ratio(Tailor.Steps(photo)+Ratio(I("held"),I("hold")),2*(int)photo["need"]+3);
                        if(!(bool)photo["found"])return 0;
                        if(!(bool)photo["placed"])return 1f/3;
                    }
                    return (2+Ratio(I("held"),I("hold")))/3;
                case "sequence":case "cellar":case "voyage":return Ratio(I("entered"),Count("code"));
                case "deliver":return I("placed")>0?1:.6f*Ratio(I("hands"),I("carriers"));
                case "reach":return (bool?)s["pressed"]==true?1:0;
                case "boiler":return Ratio(I("steady"),I("hold"));
                case "floor":return (I("half")+Ratio(I("arrived"),I("walkers")))*.5f;
                case "memory":return Ratio(I("matched"),I("pairs")*2);
                case "mirrors":return Ratio(I("lit")+I("hold_pct")*.01f,v.Points.Length+1);
                case "gather":return Ratio(I("inside"),I("total"));
                case "pipes":
                    // Only the right-facing outlet completes a circuit. Measuring
                    // reach across columns avoids rewarding extra dead-end branches.
                    if((bool?)s["flowing"]==true)return 1;
                    int cols=(int)v.Def["puzzle"]["cols"], reach=0;
                    var wet=(JArray)s["wet"];
                    for(int i=0;i<wet.Count;i++)if((int)wet[i]!=0)reach=Mathf.Max(reach,i%cols+1);
                    return Ratio(reach,cols+1);
                case "order":return Ratio(I("done"),Count("recipe"));
                case "sort":return Ratio(I("placed"),I("total"));
                case "toss":return Ratio(I("hit"),Count("order"));
                case "relay":return Ratio(I("streak"),I("length"));
                case "loom":return Ratio(I("round")+Ratio(Count("caught"),Count("active")),I("rounds"));
                case "simon":return Ratio(I("round")+Ratio(I("entered"),I("first")+I("round")),I("rounds"));
                case "mailrush":return Ratio(I("delivered"),I("total"));
                case "scales":return Ratio(I("stage")+Ratio((float?)s["held"]??0,I("hold")),I("stages"));
                case "safe":return Ratio(I("opened"),I("total"));
                case "snowman":
                    int worn=s["wants"].Count(w=>s["worn"].Any(x=>(int)x==(int)w));
                    return Ratio(Count("man")+worn+Ratio(I("held"),2),Count("sizes")+Count("wants")+1);
                case "curling":return Ratio(I("end")+Ratio(I("next"),Count("order")),I("ends"));
                default:return 0;
            }
        }

        Transform MakeReticle()
        {
            var corners=new QuestKit();
            foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})
            {
                corners.Box(new Vector3(.74f*x,y,0),new Vector3(.52f,.095f,.032f));
                corners.Box(new Vector3(x,.74f*y,0),new Vector3(.095f,.52f,.032f));
            }
            var t=corners.Make(holder,Metal(Gold,Gold*.85f),"Quest focus",owned).transform;
            t.gameObject.SetActive(false);
            return t;
        }
        void MarkTarget(View view,int i,Transform eye)
        {
            Vector3 target=view.Type=="memory"?view.Marks[i].Text.transform.position:view.Points[i];
            if(view.Tailor!=null)target=view.Tailor.Aim(i);
            if(view.Type=="relay"||view.Type=="cellar")target=view.Signs[i].transform.position;
            if(view.Type=="simon")target-=Facing(target,view.Centre)*.39f+Vector3.up*.31f;
            Vector3 sight=target-eye.position;
            if(sight.sqrMagnitude<.02f)return;
            // Draw in front of the actual control along the gaze ray, even
            // when the server anchor is embedded in the face of a cabinet.
            float depth=Mathf.Max(.15f,sight.magnitude-.38f);
            reticle.SetPositionAndRotation(eye.position+sight.normalized*depth,Quaternion.LookRotation(sight));
            float span=view.Type=="safe"?.071f:view.Type=="relay"?.25f:view.Type=="memory"?.18f:.14f;
            reticle.localScale=Vector3.one*(span*depth/sight.magnitude);
            focusFrame=Time.frameCount;
            if(!reticle.gameObject.activeSelf)reticle.gameObject.SetActive(true);
        }
    }
}
