using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // The sleigh stays the interaction point. The live fox can notice a
        // guest or a moving present without moving the miniature in the village.
        sealed class FoxAttention
        {
            internal Vector3 Target;
            internal float Interest, Startle, Arrival, Hunt;
            int guest, prop=-1;
            float next, lastRange, arrived=-10, startled=-10, movingUntil;
            Vector3 lastProp;

            internal void Observe(Transform root,int actor,float now,bool reset)
            {
                if(!reset && now<next)return;
                float step=reset ? 0 : now-next+.1f;
                next=now+.1f;
                float best=4.5f, range=0;
                int selected=0;
                Vector3 spot=O;
                void Look(int id,Vector3 point)
                {
                    Vector3 v=root.InverseTransformPoint(point);
                    float d=new Vector2(v.x,v.z).magnitude;
                    if(d>4.5f || Mathf.Abs(v.y-.8f)>1.6f)return;
                    float score=id==actor ? -1 : d*(id==guest?.75f:1);
                    if(score>best || score==best && id>=selected)return;
                    best=score;selected=id;spot=v;range=d;
                }

                // Use the same room positions for everyone's gaze, including
                // the local guest. Leave player prediction out of the choice.
                if(NativeCabaretClient.World?["players"] is JArray players){
                    foreach(var p in players){
                        if((bool?)p["removed"]==true || (bool?)p["role"]?["hidden"]==true || (bool?)p["role"]?["flying"]==true)continue;
                        if(!(p["position"] is JArray a) || a.Count!=3)continue;
                        var mid=V((float)a[0],(float)a[1],(float)a[2]);
                        Look((int)p["actor"],mid+Y*((bool?)p["crouched"]==true?.19f:.46f));
                    }
                }else if(CabaretNetwork.Online){
                    foreach(var player in CabaretNetwork.Players){
                        var avatar=player.IsLocal ? PlayerAvatar.instance : SemiFunc.PlayerAvatarGetFromPhotonPlayer(player);
                        if(avatar)Look(player.ActorNumber,avatar.transform.position+Y*.93f);
                    }
                }else if(PlayerAvatar.instance)Look(1,PlayerAvatar.instance.transform.position+Y*.93f);

                if(reset){arrived=startled=-10;movingUntil=0;prop=-1;}
                if(selected!=guest && !reset)arrived=now;
                float closing=selected==guest && step>.04f ? (lastRange-range)/step : 0;
                if(closing>2.9f && range<2.4f && now-startled>2.5f)startled=now;
                guest=selected;lastRange=range;
                Target=spot;
                Interest=guest==0 ? 0 : actor==guest ? 1 : Feather(4.5f,1.68f,range);
                Arrival=guest!=0 ? Pulse(now-arrived,1.84f) : 0;

                // A moving gift or snowball draws the muzzle, though never
                // the physics body. Ignore props that are merely lying nearby.
                int index=-1;
                float nearest=2.9f;
                Vector3 toy=O;
                for(int i=0;i<NativeProps.Count;i++){
                    string kind=NativeProps.KindOf(i);
                    if(kind!="snowball" && kind!="snow_lump" && kind!="gift")continue;
                    var item=NativeProps.RootOf(i);
                    if(!item || !item.gameObject.activeInHierarchy)continue;
                    var local=root.InverseTransformPoint(item.position);
                    if(local.z<.21f || local.y<0 || local.y>1.55f)continue;
                    float d=(local-SitJoints[Neck]).sqrMagnitude;
                    if(d>=nearest)continue;
                    index=i;nearest=d;toy=local;
                }
                if(index>=0 && prop==index && step>.04f){
                    float speed=(toy-lastProp).magnitude/step;
                    if(speed>.15f && speed<18) movingUntil=now+.48f;
                    if(speed>3.6f && nearest<.54f && now-startled>2.5f)startled=now;
                }else movingUntil=0;
                lastProp=toy;prop=index;
                Hunt=now<movingUntil && actor==0 ? 1 : 0;
                if(Hunt>0){Target=toy;Interest=1;}
                Startle=Pulse(now-startled,.82f);
            }
        }

        // Distances are in the sculpt's frame. Each bounce has constant
        // gravity and lands at the same instant as the corresponding paw.
        const float FoxScale=.89f;
        const float FirstTap=.57f, SecondTap=1.08f, LastTap=1.59f, Scatter=2.09f;
        static Vector3 Toss(float age,float side)
        {
            Vector3 Tap(float sign)=>V(.011f+.075f*sign,.112f,.416f+.023f*sign);
            Vector3 ArcTo(Vector3 from,Vector3 to,float start,float end){
                float u=Mathf.Clamp01((age-start)/(end-start));
                return Vector3.Lerp(from,to,u)+Y*(4.905f/FoxScale*(end-start)*(end-start)*u*(1-u));
            }
            if(age<FirstTap)return ArcTo(V(side*.18f,.64f,1.04f),Tap(side),0,FirstTap);
            if(age<SecondTap)return ArcTo(Tap(side),Tap(-side),FirstTap,SecondTap);
            if(age<LastTap)return ArcTo(Tap(-side),Tap(side),SecondTap,LastTap);
            return ArcTo(Tap(side),V(-side*.19f,.069f,.83f),LastTap,Scatter);
        }

        Transform Whiskers(Transform neck,int side)
        {
            var shape=new Shape();
            for(int i=-1;i<=1;i++){
                Vector3 a=V(0,.006f*i,0);
                for(int j=1;j<=5;j++){
                    float u=.2f*j;
                    var b=V(side*u*(.164f-.014f*Mathf.Abs(i)),.006f*i+u*(.018f+.033f*i)-.026f*u*u,
                        .027f*u-.074f*u*u);
                    Rod(shape,Cream,a,b,.00165f-.0013f*(u-.2f),.00165f-.0013f*u,4);
                    a=b;
                }
            }
            return Mount(neck,"Winter whiskers",V(side*.038f,.73f,.265f)-SitJoints[Neck],shape);
        }

        Action<float,float> SeatedFox(Transform parent,Vector3 at,float yaw,float size,bool greet=false)
        {
            var root=Child(parent,"Winter fox",at);
            root.localScale=Vector3.one*size;
            root.localRotation=Quaternion.Euler(0,yaw,0);
            var bones=FoxSkin(root,true);
            var draw=root.GetComponent<SkinnedMeshRenderer>();
            var attention=new FoxAttention();
            Transform ball=null,powder=null;
            AudioSource voice=null;
            Transform[] whiskers=null;
            if(greet){
                ContactShadow(root,V(.065f,.014f,0),.53f,.42f);
                ContactShadow(root,V(.41f,.014f,-.16f),.33f,.24f);
                whiskers=new[]{Whiskers(bones[Neck],-1),Whiskers(bones[Neck],1)};
                var snow=new Shape();
                Gem(snow,"Packed snow",O,.069f,.066f,.07f,12);
                for(int i=0;i<9;i++){
                    var v=Orbit(i*2.4f)+Y*(i*.21f-.85f);
                    Gem(snow,i%3==0?Cream:"Packed snow",v.normalized*.061f,.009f);
                }
                ball=Mount(root,"Fox snowball",O,snow);
                powder=Flurry(root,O,.37f,.41f,Blue,28);
                Show(ball,false);Show(powder,false);
                voice=root.gameObject.AddMapSound();
                voice.spatialBlend=1;voice.dopplerLevel=0;voice.rolloffMode=AudioRolloffMode.Linear;
                voice.minDistance=1.4f;voice.maxDistance=7;
            }
            float previous=-10, priorAge=FoxGame, lastCall=-10;
            float glance=0, pitch=0, lean=0, alert=0, duck=0, tilt=0, nod=0;
            int heard=0;
            Vector2 eyes=Vector2.zero;
            return (t,delighted)=>{
                float now=Time.time;
                bool reset=now-previous>.3f;
                float dt=reset ? 1 : Mathf.Clamp(now-previous,0,.1f);
                previous=now;
                float Follow(float current,float goal,float speed)=>Mathf.Lerp(current,goal,1-Mathf.Exp(-speed*dt));
                float age=greet?foxAge:FoxGame;
                bool play=greet && foxPlaying;
                float side=!greet || (foxStart/20&1)==0 ? 1 : -1;
                if(greet)attention.Observe(root,age<2.9f?foxActor:0,now,reset);
                float cuddle=play ? 0 : greet ? Pulse(age,1.87f) : delighted;
                float action=play ? Feather(0,.16f,age)*Feather(2.91f,Scatter,age) : 0;
                var toy=Toss(age,side);
                if(greet){
                    Show(ball,play && age<Scatter);
                    Show(powder,play && age>=Scatter && age<Scatter+.52f);
                    if(play){
                        ball.localPosition=toy;
                        ball.localScale=Vector3.one*Feather(0,.09f,age);
                        ball.localRotation=Quaternion.Euler(age*650,side*age*190,0);
                        float dust=Mathf.Clamp01((age-Scatter)/.52f);
                        powder.localPosition=toy+Y*(.42f*dust*(1-dust));
                        powder.localRotation=Quaternion.Euler(0,dust*95,0);
                        powder.localScale=Vector3.one*(.3f+1.2f*dust)*Feather(1,.44f,dust);
                    }
                    // Contact sounds only cross a visible, continuous frame.
                    // Rejoining mid-game restores the pose without replaying them.
                    void Sound(string cue,float gain){
                        var clip=CabaretPlugin.Active?.Foley?.WinterCue(cue);
                        if(clip && voice.isActiveAndEnabled)voice.PlayOneShot(clip,gain);
                    }
                    bool Cross(float beat)=>priorAge<beat && age>=beat && age-priorAge<.22f;
                    if(!reset && heard==foxStart && play){
                        if(Cross(FirstTap) || Cross(LastTap))Sound("snow-01",.45f);
                        if(Cross(SecondTap))Sound("snow-02",.5f);
                        if(Cross(Scatter))Sound("snow-02",.67f);
                        if(Cross(2.33f) && now-lastCall>6){Sound("route-fox-bark",.31f);lastCall=now;}
                    }
                    if(!reset && heard!=foxStart && !play && age<.42f)Sound("note-3",.32f);
                    heard=foxStart;priorAge=age;
                }

                // A short listen precedes the head turn. After each glance the
                // fox holds still, sometimes nodding off between visitors.
                float window=Mathf.Floor(t/4.83f);
                float seed=Mathf.Repeat(window*.618034f+.29f,1);
                float since=t-4.83f*window-.12f-.93f*seed;
                float listen=Feather(0,.34f,since)*Feather(3.53f+seed,1.82f+seed,since);
                float idle=listen*(seed-.5f)*59;
                float breath=Mathf.Sin(2.6f*t+.5f*Mathf.Sin(t*.71f));
                float aware=Mathf.Max(attention.Interest,Mathf.Max(action,cuddle));
                alert=Follow(alert,aware,aware>alert?13:3.5f);
                duck=Follow(duck,attention.Startle,15);
                nod=Follow(nod,greet ? Feather(.32f,.05f,alert)*Feather(.49f,.92f,Mathf.Sin(t*.34f+.61f*Mathf.Sin(t*.17f))) : 0,4);
                Vector3 to=Vector3.Lerp(attention.Target,toy,action)-SitJoints[Neck]-Y*.133f;
                float turn=Mathf.Clamp(Mathf.Atan2(to.x,Mathf.Max(.09f,to.z))*Mathf.Rad2Deg,-47,47);
                float up=Mathf.Clamp(Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg,-38,27);
                float want=Mathf.Lerp(idle,turn,Mathf.Max(attention.Interest,action));
                float look=Mathf.Lerp(2*breath-7*listen,up,Mathf.Max(attention.Interest,action));
                float tip=play ? 0 : side*(10*cuddle+4*Pulse(age-.33f,1.63f));
                if(!greet)tip=delighted*9;
                float sniff=listen*(1-nod)*(1-alert)+.65f*attention.Hunt;
                float nose=sniff*(.62f*Mathf.Sin(16*t)+.38f*Mathf.Sin(22*t));
                lean=Follow(lean,want*.125f,5.1f);
                glance=Follow(glance,want,play ? 17:8.8f);
                pitch=Follow(pitch,look,play ? 17:8.8f);
                tilt=Follow(tilt,tip+(seed-.5f)*23*listen*(1-nod)+8*attention.Arrival,7);
                var aim=Vector2.ClampMagnitude(new Vector2((want-.75f*glance)/27,(look-.75f*pitch)/22),1);
                eyes=Vector2.Lerp(eyes,aim,1-Mathf.Exp(-dt*28));
                var chest=bones[Chest];
                chest.localPosition=SitJoints[Chest]+Y*(.004f*breath-.022f*duck-.013f*nod);
                chest.localRotation=Quaternion.Euler(5*nod+2*action-3*duck,lean,-.17f*tilt);
                bones[Neck].localRotation=Quaternion.Euler(-pitch+21*nod-13*cuddle+9*duck+2*nose,
                    glance-lean,tilt+1.14f*breath);
                bones[Nose].localPosition=SitJoints[Nose]-SitJoints[Neck]+Y*(.003f*nose);
                bones[Charm].localRotation=Quaternion.Euler(4+11*cuddle+9*duck,0,-2*lean+8*action*Mathf.Sin(12*age));

                for(int i=0;i<2;i++){
                    float sign=i==0?-1:1;
                    float blinkAt=since-1.21f-1.44f*seed+sign*.009f;
                    float blink=Feather(0,.075f,blinkAt)*Feather(.26f+.13f*seed,.102f,blinkAt);
                    float close=Mathf.Max(nod,Mathf.Max(blink*(1-action),Mathf.Max(.86f*duck,.98f*cuddle)));
                    draw.SetBlendShapeWeight(i,100*close);
                    var shift=V(.005f*eyes.x,.003f*eyes.y,-sign*.002f*eyes.x);
                    bones[Iris+i].localPosition=SitJoints[Iris+i]-SitJoints[Neck]+shift*(1-close);
                    float twitch=Pulse(since-.1f-i*(1.3f+seed),.25f);
                    float brushed=Mathf.Max(0,sign*tilt)*cuddle;
                    bones[Ear+i].localRotation=Quaternion.Euler(-17*twitch-21*duck+8*action-8*nod,
                        .42f*want+sign*(7*listen+6*twitch),-sign*(14*twitch+21*duck+11*nod+brushed));
                    if(greet)whiskers[i].localRotation=Quaternion.Euler(0,-sign*(7*sniff+8*action-11*cuddle),sign*(2*nose+2*breath-7*nod));
                    float bat=play ? sign==side ? Pulse(age-FirstTap+.17f,.34f)+Pulse(age-LastTap+.17f,.34f)
                        : Pulse(age-SecondTap+.17f,.34f) : 0;
                    float lift=bat+(sign==side ? .75f*cuddle : 0);
                    bones[Foreleg+i].localRotation=Quaternion.Euler(-26*lift,0,sign*2*lift);
                    bones[Foreleg+i].localPosition=SitJoints[Foreleg+i]+Y*(.018f*lift);
                    bones[Paw+i].localRotation=Quaternion.Euler(16*lift,0,0);
                }
                for(int i=0;i<3;i++){
                    float wave=2.7f*t-.48f*i+.5f*Mathf.Sin(.94f*t);
                    float sweep=Mathf.Sin(wave)*(2.5f+1.5f*i)*(1-nod);
                    float wag=Mathf.Sin(9*(greet ? age : t)-.62f*i)*(cuddle+action);
                    bones[TailBone+i].localRotation=Quaternion.Euler(i*(2*breath+4*wag),
                        sweep+wag*5,i==0?2*alert:2*breath+5*wag);
                }
            };
        }
    }
}
