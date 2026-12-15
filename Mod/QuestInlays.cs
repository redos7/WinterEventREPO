using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // Inlaid corners describe the server's actual footprint. They never
        // change collision, identify a secret destination or suggest a route.
        GameObject Inlays(View v,Material edge,Material teal,Material liner)
        {
            var puzzle=v.Def["puzzle"];
            var brass=new QuestKit();
            var paint=new QuestKit();
            var light=new QuestKit();
            void Zone(JToken zone,float top,float margin=.046f)
            {
                Vector3 lo=V(zone["min"]),hi=V(zone["max"]);
                Vector3 centre=(lo+hi)*.5f;
                centre.y=top+.016f;
                var span=(hi-lo)*.5f;
                float x=span.x-margin,z=span.z-margin,arm=Mathf.Min(.32f,z*.48f);
                for(int side=-1;side<=1;side+=2)
                {
                    brass.Box(centre+Vector3.forward*(side*z),new Vector3(x*2,.012f,.022f));
                    brass.Box(centre+Vector3.right*(side*x),new Vector3(.022f,.012f,z*2));
                    for(int end=-1;end<=1;end+=2)
                    {
                        var corner=centre+new Vector3(x*side,.012f,z*end);
                        light.Box(corner-Vector3.right*(side*arm*.5f),new Vector3(arm,.013f,.042f));
                        light.Box(corner-Vector3.forward*(end*arm*.5f),new Vector3(.042f,.013f,arm));
                        paint.Box(corner+Vector3.down*.006f,new Vector3(.083f,.018f,.083f),Quaternion.Euler(0,45,0));
                    }
                }
            }
            var flat=Quaternion.Euler(90,0,0);
            switch(v.Type)
            {
                case "deliver":
                case "order":
                    float surface=v.Type=="deliver"?.2f:.5f;
                    var zone=puzzle["zone"];
                    Zone(zone,surface);
                    Vector3 middle=(V(zone["min"])+V(zone["max"]))* .5f;
                    middle.y=surface+.02f;
                    float radius=v.Type=="deliver"?.53f:.27f;
                    brass.Ring(middle,flat,radius,.021f,36);
                    paint.Ring(middle,flat,radius-.05f,.025f,36);
                    for(int i=0;i<8;i++)
                    {
                        var q=Quaternion.Euler(0,i*45,0);
                        light.Box(middle+q*Vector3.forward*(radius-.05f),new Vector3(.027f,.067f,.027f),q);
                    }
                    break;
                case "mirrors":
                    foreach(var plate in puzzle["plates"])Zone(plate,.02f);
                    break;
                case "sort":
                    foreach(var bin in puzzle["bins"])Zone(bin,.7f);
                    break;
                case "toss":
                    foreach(var tub in puzzle["targets"])Zone(tub,.60f,-.03f);
                    break;
                case "floor":
                case "gather":
                    Zone(puzzle["goal"],.012f);
                    var goal=V(puzzle["goal"]["min"]);
                    float line=goal.z+.36f;
                    for(int i=-2;i<=2;i++)
                    for(int side=-1;side<=1;side+=2)
                        light.Box(new Vector3(v.Centre.x+i*.82f+.092f*side,.038f,line),
                            new Vector3(.24f,.012f,.042f),Quaternion.Euler(0,side*35,0));
                    break;
                case "reach":
                    Vector3 at=v.Points[0];
                    var spin=Quaternion.LookRotation(Facing(at,v.Centre));
                    brass.Ring(at,spin,.27f,.045f,32);
                    paint.Ring(at,spin,.216f,.027f,32);
                    for(int i=0;i<12;i++)
                    {
                        var q=spin*Quaternion.Euler(0,0,i*30);
                        light.Box(at+q*new Vector3(0,.27f,.044f),new Vector3(.022f,i%3==0?.09f:.04f,.015f),q);
                    }
                    break;
                case "sequence":
                case "simon":
                    foreach(var p in v.Points)
                    {
                        float r=v.Type=="sequence"?.35f:.55f;
                        var foot=new Vector3(p.x,.023f,p.z);
                        brass.Ring(foot,flat,r,.021f,28);
                        paint.Ring(foot,flat,r-.05f,.034f,28);
                        var front=Quaternion.LookRotation(Facing(p,v.Centre));
                        light.Box(foot+front*Vector3.forward*(r+.03f),new Vector3(.13f,.026f,.037f),front);
                    }
                    break;
                default:return null;
            }
            var set=new GameObject("Quest inlay • "+v.Id);
            // The quest definition already includes the estate origin.
            set.transform.SetParent(holder,true);
            brass.Make(set.transform,edge,"Fillet",owned);
            paint.Make(set.transform,teal,"Paint",owned);
            light.Make(set.transform,liner,"Corner lights",owned);
            set.SetActive(false);
            return set;
        }
    }
}
