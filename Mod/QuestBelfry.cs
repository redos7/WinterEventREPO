using Newtonsoft.Json.Linq;
using UnityEngine;
using TMPro;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        sealed class Belfry
        {
            sealed class Station
            {
                internal Transform Axle, Wave;
                internal Renderer Band, Foot, WaveColour;
                internal Label Owner;
                internal int Assignment=-1;
                internal string Name;
                internal float Flash=-10;
                internal bool Error;
            }

            readonly QuestRooms rooms;
            readonly View view;
            readonly Station[] stations;
            readonly Transform rack;
            readonly Material bronze, gold, mint, red, dark;
            readonly AudioSource conductor;
            readonly AudioClip start, repeat, advance;
            BellScore score;
            bool live, answering;
            int round, mistakes, position;
            ulong begun;
            float verdictUntil;

            internal Belfry(QuestRooms rooms,View view,Material gold,Material mint,Material red)
            {
                this.rooms=rooms;this.view=view;this.gold=gold;this.mint=mint;this.red=red;
                bronze=rooms.Metal(new Color(.93f,.61f,.21f),new Color(.32f,.144f,.038f));
                dark=rooms.Metal(new Color(.03f,.12f,.15f),new Color(.009f,.029f,.034f));
                rack=new GameObject("Choir • nameplates").transform;
                rack.SetParent(rooms.holder,true);
                conductor=rack.gameObject.AddMapSound();
                conductor.playOnAwake=false;conductor.spatialBlend=0;
                start=rooms.Sound("choir-baton");
                repeat=rooms.Sound("choir-retry");
                advance=rooms.Sound("choir-round");
                stations=new Station[view.Points.Length];
                view.Marks=new Label[stations.Length];
                var z=Vector3.forward;
                var flat=Quaternion.Euler(90,0,0);
                // A fixed medallion and a nameplate on the yoke, clear of
                // the swinging bell. Only the light ring changes on a beat.
                var plate=new QuestKit();var brass=new QuestKit();var band=new QuestKit();
                plate.Box(Vector3.zero,new Vector3(1.34f,.299f,.06f));
                plate.Cylinder(new Vector3(-.49f,0,-.04f),Quaternion.identity,.214f,.045f,36);
                brass.Box(z*.017f,new Vector3(1.385f,.337f,.059f));
                brass.Ring(new Vector3(-.49f,0,-.047f),Quaternion.identity,.219f,.018f,40);
                brass.Box(new Vector3(.13f,0,.075f),new Vector3(.31f,.17f,.127f));
                for(int k=-1;k<=1;k+=2)
                {
                    brass.Cylinder(new Vector3(.603f,k*.095f,-.034f),Quaternion.identity,.016f,.019f,8);
                    brass.Box(new Vector3(.158f,k*.124f,-.033f),new Vector3(.79f,.009f,.009f));
                }
                band.Ring(new Vector3(-.49f,0,-.071f),Quaternion.identity,.189f,.012f,40);
                band.Box(new Vector3(.15f,-.125f,-.044f),new Vector3(.47f,.014f,.008f));
                var floor=new QuestKit();floor.Ring(Vector3.zero,flat,.44f,.017f,40);
                var wave=new QuestKit();wave.Ring(Vector3.zero,flat,.52f,.014f,40);
                var proto=new GameObject("Bronze register").transform;proto.SetParent(rack,false);
                plate.Make(proto,dark,"Enamel",rooms.owned);
                brass.Make(proto,bronze,"Bezel",rooms.owned);
                band.Make(proto,bronze,"Signal",rooms.owned);
                var floorBase=floor.Make(rack,bronze,"Foot light",rooms.owned);
                var waveBase=wave.Make(rack,gold,"Sound wave",rooms.owned);
                for(int i=0;i<stations.Length;i++)
                {
                    var p=view.Points[i];var normal=Facing(p,view.Centre);
                    var center=p-normal*.51f+Vector3.up*.576f;
                    var t=i==0?proto:Instantiate(proto,rack,false);
                    t.SetPositionAndRotation(center,Quaternion.LookRotation(-normal));
                    var foot=i==0?floorBase:Instantiate(floorBase,rack,false);
                    foot.transform.position=new Vector3(p.x,view.Centre.y+.045f,p.z);
                    var echo=i==0?waveBase:Instantiate(waveBase,rack,false);
                    echo.transform.position=p-normal*.8f-Vector3.up*.878f;
                    echo.SetActive(false);
                    Label Sign(string id,Vector3 offset,float width,float height,float max)
                    {
                        var label=rooms.Text(id,t.TransformPoint(offset),normal,new Vector2(width,height),max,Cream);
                        label.Text.transform.SetParent(rack,true);
                        label.Text.textWrappingMode=TextWrappingModes.NoWrap;
                        label.Text.richText=false;
                        return label;
                    }
                    var number=view.Marks[i]=Sign("Bell number",new Vector3(-.49f,.005f,-.056f),.29f,.328f,3.55f);
                    Set(number,(i+1).ToString());
                    stations[i]=new Station{Band=t.Find("Signal").GetComponent<Renderer>(),
                        Foot=foot.GetComponent<Renderer>(),Wave=echo.transform,WaveColour=echo.GetComponent<Renderer>(),
                        Owner=Sign("Ringer",new Vector3(.14f,.006f,-.021f),.813f,.214f,1.84f)};
                }
                rack.gameObject.SetActive(false);
            }

            internal void Idle()
            {
                if(!live)return;
                live=false;
                if(!rack)return;
                score?.Hide();
                rack.gameObject.SetActive(false);
                for(int i=0;i<stations.Length;i++)
                {
                    var s=stations[i];
                    if(s.Axle)s.Axle.localRotation=Quaternion.identity;
                    s.Flash=-10;s.Wave.gameObject.SetActive(false);
                    if(view.Bells[i])view.Bells[i].Stop();
                    if(view.Glow[i])view.Glow[i].intensity=0;
                }
            }

            internal void Strike(int index,bool error=false)
            {
                var s=stations[index];s.Flash=Time.unscaledTime;s.Error=error;
            }

            internal void Show(JObject run,JObject state,bool inside)
            {
                int beat=(int)state["beat"], rung=(int)state["rung"], cue=(int)state["cue"];
                int current=(int)state["round"], slips=(int?)run["mistakes"]??0;
                bool play=(bool)state["listening"], byEar=(bool?)state["by_ear"]==true;
                ulong id=StartTick(run);
                if(live && id!=begun)Idle();
                bool first=!live;
                if(first){rack.gameObject.SetActive(true);verdictUntil=0;position=0;}
                view.Owners=state["owners"] as JArray;
                bool finished=view.Finale!=null;
                bool error=slips>mistakes;
                bool struck=!first && !finished && rung!=view.Rung;
                if(!first && !finished)
                {
                    if(beat!=view.Beat && cue>=0)rooms.Ring(view,cue,!byEar);
                    if(struck)
                    {
                        int bell=(int)state["last"];
                        rooms.Ring(view,bell,false);
                        if(bell>=0 && bell<stations.Length)Strike(bell,error);
                    }
                    if(error||current>round)
                    {
                        verdictUntil=Time.unscaledTime+1.22f;
                        if(inside)conductor.PlayOneShot(error?repeat:advance,.44f);
                    }
                    else if(!answering && play && inside)conductor.PlayOneShot(start,.45f);
                }
                // Position is one-based and contains no answer. On older
                // worlds, use the observed beats since the last turnaround.
                if(play || cue>=0)verdictUntil=0;
                if(play || cue<0)position=0;
                else if(state["position"]!=null)position=(int)state["position"];
                else if(first || beat!=view.Beat)position++;
                if(first || error || current>round)retry=!first && error;
                live=true;begun=id;round=current;mistakes=slips;answering=play;
                view.Beat=beat;view.Rung=rung;
                int mine=CabaretNetwork.Actor;
                for(int i=0;i<stations.Length;i++)UpdateStation(i,mine,byEar&&!play&&!finished&&cue>=0);
                if(!inside || finished){score?.Hide();if(conductor.isPlaying)conductor.Stop();return;}
                score??=new BellScore(rooms.holder,rooms.font);
                score.Show(view,state,rooms.Remaining(view,run),mine,position,
                    verdictUntil>Time.unscaledTime?(retry?-1:1):0);
            }
            bool retry;

            void UpdateStation(int i,int mine,bool blind)
            {
                var s=stations[i];
                int actor=(int?)view.Owners?[i]??0;
                bool local=actor>0 && actor==mine;
                var title=actor<=0?"":local?L.T("Ваш колокол"):OwnerName(actor);
                if(actor!=s.Assignment || s.Name!=title)
                {
                    Set(s.Owner,title,local?new Color(.52f,1f,.86f):Cream);
                    s.Name=title;s.Assignment=actor;
                }
                float age=Time.unscaledTime-s.Flash;
                if(!s.Axle && QuestWing.Instance && QuestWing.Instance.Ready)
                    s.Axle=QuestWing.Instance.BellAxle(view.Points[i]);
                float pulse=!blind && age<1.7f?Mathf.Exp(-age*3.2f):0;
                if(s.Axle && (pulse>0 || s.Axle.localRotation!=Quaternion.identity))
                {
                    // A damped pendulum. The mouth travels towards the audience,
                    // never sideways through the adjacent frame posts.
                    float amplitude=pulse>0?Mathf.Exp(-age*2.55f):0;
                    s.Axle.localRotation=Quaternion.Euler(-17*amplitude*Mathf.Sin(age*10.5f),0,2.5f*amplitude*Mathf.Sin(age*9));
                }
                var colour=s.Error?red:gold;
                Face(s.Band,pulse>.16f?colour:local?mint:bronze);
                Face(s.Foot,pulse>.16f?colour:local?mint:dark);
                bool wave=age<.53f && !blind;
                if(s.Wave.gameObject.activeSelf!=wave)s.Wave.gameObject.SetActive(wave);
                if(wave)
                {
                    Face(s.WaveColour,colour);
                    float t=age/.53f;
                    s.Wave.localScale=new Vector3(1.09f+t*.15f,1-t,1.09f+t*.15f);
                    s.Wave.position+=Vector3.up*((view.Points[i].y-.88f+.42f*t)-s.Wave.position.y);
                }
                var light=view.Glow[i];
                light.color=s.Error?new Color(1f,.18f,.075f):new Color(1f,.74f,.32f);
                light.intensity=3.4f*pulse;
                view.Marks[i].Text.color=Color.Lerp(Cream,s.Error?DeskKit.Hot:Gold,pulse);
            }
        }
    }
}
