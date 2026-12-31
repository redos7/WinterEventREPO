using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static readonly Vector3 dial=V(-2.03f,1.53f,-7.93f);
        static readonly string[] routes={L.T("Мастерская лент"),L.T("Почтовый архив"),L.T("Билетная касса")};
        internal readonly EstateCue[] Bells={new EstateCue("bell0"),new EstateCue("bell1"),new EstateCue("bell2")};
        internal readonly EstateCue WorkshopCue=new EstateCue("workshop");
        readonly EstateAction guide=new EstateAction("dial",3);
        readonly EstateAction foxPet=new EstateAction("fox",2);
        const string FoxActorKey="StarlightCabaret.parlour.fox.actor";
        const float FoxGame=3.2f;
        bool FoxPlaySupported=>!NativeCabaretClient.Active || CabaretNetwork.Room.CustomProperties[FoxActorKey] is int;
        int foxActor,foxStart;
        bool foxPlaying;
        readonly int[] heardBells=new int[3];
        int route=-1,heardGuide;
        float guideAge=60,foxAge=FoxGame;

        void TickGallery()
        {
            var state=guide.State;
            route=state[0]-1;
            guideAge=PostRules.Age(roomTick,state[1]);
            if(heardGuide!=state[1]){
                heardGuide=state[1];
                if(route>=0 && guideAge<.5f && (visitor-dial).sqrMagnitude<49)
                    CabaretPlugin.Active?.Foley?.PlayNote(route,.22f);
            }
            var action=foxPet.State;
            foxStart=action[1];
            foxAge=Mathf.Min(FoxGame,PostRules.Age(roomTick,foxStart));
            foxPlaying=action[0]==2 && foxAge<FoxGame;
            foxActor=CabaretNetwork.Online ? CabaretNetwork.Room.CustomProperties[FoxActorKey] as int? ?? 0 : 1;
            for(int i=0;i<3;i++){
                int start=Bells[i].Start;
                if(heardBells[i]==start)continue;
                heardBells[i]=start;
                if(PostRules.Age(roomTick,start)<.55f)
                    CabaretPlugin.Active?.Foley?.PlayNote(i,.31f);
            }
        }

        internal bool Use(Vector3 pos,bool pressed,KeyCode key,out string hint,bool freeHands,KeyCode playKey,bool playPressed)
        {
            if(UseParlour(pos,pressed,key,out hint))return true;
            if((pos-dial).sqrMagnitude<2.89f && pos.z< -7.5f && guide.Available){
                if(pressed)guide.Press(1);
                hint=key+L.T("   Показать путь   •   ")+routes[(route+1)%routes.Length];
                if(route>=0 && guideAge<45)hint=L.T("По огонькам → ")+routes[route]+"     "+hint;
                return true;
            }
            if(!Fox.Alive && freeHands && (pos-foxAt-Y*.63f).sqrMagnitude<1.7f && foxPet.Available &&
                !StageRoles.Flying && NativeProps.InHand<0 && !(PhysGrabber.instance && PhysGrabber.instance.grabbed)){
                // The sleigh tag and fox overlap. Let the player choose by
                // looking at the tag even when the fox is closer behind them.
                var tag=hall.PostClues[1];
                if((pos-tag).sqrMagnitude<=1.6f*1.6f){
                    var camera=Camera.main;
                    if(camera){
                        var eye=camera.transform;
                        var toTag=transform.TransformPoint(tag)-eye.position;
                        var toFox=transform.TransformPoint(foxAt+Y*.63f)-eye.position;
                        if(Vector3.Dot(eye.forward,toTag.normalized-toFox.normalized)>0)return false;
                    }
                }
                bool offer=FoxPlaySupported && playKey!=KeyCode.None && playKey!=key;
                if(offer)Pad.OfferSecond();
                hint=foxPlaying ? L.T("Лисёнок играет…") : key+L.T("   Погладить лисёнка")+
                    (offer ? "    •    "+playKey+L.T("   Снежок для лисёнка") : "");
                if(!foxPlaying && foxAge>=.48f && (pressed || offer && playPressed)){
                    int mode=pressed ? 1 : 2;
                    foxPet.Press(mode,(_,__)=>mode,FoxActorKey);
                }
                return true;
            }
            hint="";return false;
        }
        void Foyer()
        {
            var root=wayfinder=Room("Wayfinder",dial);
            var s=new Shape();
            Rod(s,Oak,Z*.39f,O,.52f,.49f,24);
            Rod(s,Pine,O,-Z*.041f,.47f,.46f,24);
            Hoop(s,Gold,-Z*.05f,X*.455f,Y*.455f,.031f);
            for(int i=0;i<24;i++){
                var p=Arc(i*Tau/24);
                Rod(s,Gold,p*.39f-Z*.063f,p*(i%3==0?.31f:.36f)-Z*.063f,.012f);
            }
            for(int i=0;i<3;i++)Star(s,i==0?Lit:i==1?Blue:Ruby,Arc((i+1)*Tau/4)*.34f-Z*.09f,.096f);
            foreach(float x in new[]{-2.64f,.66f,3.4f,6.72f})
                Rod(s,Gold,V(x,1.48f,.09f),V(x,1.48f,.43f),.031f);
            Garland(s,V(-2.64f,1.48f,.12f),V(.66f,1.48f,.12f),.38f,Lit);
            Garland(s,V(3.4f,1.48f,.12f),V(6.72f,1.48f,.12f),.38f,Lit);
            for(int i=0;i<2;i++){
                var hook=V(-3.74f+i*1.04f,1.83f,-8)-dial;
                var color=i==0?Sky:Pine;
                Rod(s,color,hook-Y*1.06f,hook-Y*.19f,.234f,.145f,14);
                Gem(s,Cream,hook-Y*.186f,.18f,.112f,.148f);
                Rod(s,Gold,hook-Y*1.07f,hook-Y*1.035f,.24f);
                for(int j=-1;j<=1;j+=2)Rod(s,color,hook+V(j*.105f,-.23f,0),hook+V(j*.207f,-.68f,-.12f),.09f,.063f);
                for(int j=0;j<4;j++)Gem(s,Gold,hook+V(0,-.38f-j*.134f,-.165f-j*.014f),.023f);
            }
            // Hang the stars from the lower edge of the foyer plate, clear of its lettering.
            var rail=V(0,3f,-7.63f)-dial;
            Rod(s,Gold,rail-X*1.25f,rail+X*1.25f,.025f);
            for(int i=0;i<7;i++){
                float h=.113f+.055f*(3-Mathf.Abs(i-3));
                var top=rail+X*((i-3)*.39f);
                Rod(s,Gold,top,top-Y*h,.01f);
                Star(s,i==3?Lit:Gold,top-Y*h,i==3?.137f:.077f,4);
            }
            Mount(root,"Cloaks and compass",O,s);
            var needle=new Shape();
            Rod(needle,Lit,O,Y*.30f,.064f,.002f);Gem(needle,Gold,O,.094f);
            var hand=Mount(root,"Route hand",-Z*.137f,needle);
            var paths=new Transform[3];
            for(int i=0;i<paths.Length;i++){
                var trail=new Shape();
                var a=V(-2,0,-8.9f);
                var points=i==2?new[]{V(0,0,-10.7f),V(0,0,-20.6f),V(-9,0,-20.6f),V(-9,0,-33)}:
                    new[]{V(-3,0,-10.75f),V(i==0?-9:-16,0,-10.75f)};
                foreach(var b in points){
                    int n=Mathf.CeilToInt((b-a).magnitude/.67f);
                    var dir=(b-a).normalized;
                    for(int j=1;j<=n;j++){
                        var tip=Vector3.Lerp(a,b,j/(float)n)-dial+Y*.061f;
                        for(int side=-1;side<=1;side+=2)
                            Rod(trail,i==0?Lit:i==1?Blue:Ruby,tip,tip-dir*.16f+Vector3.Cross(Y,dir)*side*.096f,.02f,.009f,5);
                    }
                    a=b;
                }
                paths[i]=Mount(root,routes[i],O,trail);Show(paths[i],false);
            }
            scenes.Add((root,t=>{
                float turn=Mathf.SmoothStep(0,1,guideAge/.36f);
                float angle=route<0?180:route==0?180*(1-turn):90*(route-1+turn);
                hand.localRotation=Quaternion.Euler(0,0,angle);
                for(int i=0;i<3;i++)Show(paths[i],i==route && guideAge<45);
            }));
        }

        void Workshop()
        {
            var root=Room("Ribbon loom",V(-9,1.59f,-8.82f));
            var frame=new Shape();
            for(int i=-1;i<=1;i+=2){
                var p=V(1.78f*i,-.435f,.62f);
                Rod(frame,Oak,p,p+Y*1.32f,.064f);
                Lantern(frame,p+Y*1.29f,.38f);
            }
            Rod(frame,Gold,V(-1.81f,.82f,.62f),V(1.81f,.82f,.62f),.045f);
            string[] colors={Red,Cream,Pine,Ruby,Gold};
            for(int i=0;i<5;i++){
                var p=V(-1.25f+i*.57f,-.29f,.65f);
                var a=p-Z*.14f;
                for(int j=1;j<=16;j++){
                    float u=j/16f;
                    var b=p+V(.10f*Mathf.Sin(u*Tau),u*1.11f,-.14f-.18f*Mathf.Sin(u*Tau*.5f));
                    var w=X*(.072f*Mathf.Cos(u*Tau))+Z*(.072f*Mathf.Sin(u*Tau));
                    var v=X*(.072f*Mathf.Cos((u-.0625f)*Tau))+Z*(.072f*Mathf.Sin((u-.0625f)*Tau));
                    frame.Quad(colors[i],a-v,a+v,b+w,b-w);frame.Quad(colors[i],a+v,a-v,b-w,b+w);
                    Rod(frame,Gold,a+v,b+w,.008f,-1,5);a=b;
                }
                Hoop(frame,Gold,a+Z*.136f,Y*.068f,Z*.17f,.015f,12);
            }
            // Parcels on the working surface leave the centre clear to assemble the star.
            for(int side=-1;side<=1;side+=2){
                var p=V(side*1.39f,-.278f,-.066f);
                frame.Box(side==1?Pine:Red,p,V(.54f,.31f,.41f));
                frame.Box(Gold,p,V(.082f,.323f,.422f));
                frame.Box(Gold,p,V(.552f,.324f,.059f));
                for(int j=-1;j<=1;j+=2)Hoop(frame,Cream,p+V(j*.088f,.215f,0),X*.09f,Y*.056f,.017f,12);
                Gem(frame,Gold,p+Y*.196f,.052f);
            }
            Mount(root,"Satin ribbons",O,frame);
            var lace=new Shape();
            Hoop(lace,Gold,O,X*.48f,Y*.48f,.016f);
            for(int i=0;i<10;i++)Star(lace,i%2==0?Lit:Red,Arc(Tau*i/10)*.48f,.061f,4);
            var wheel=Mount(root,"Gilded turntable",Z*.11f,lace);
            var spark=Flurry(root,O,.58f,1.06f,Lit,32);
            scenes.Add((root,t=>{
                float f=festival==0?0:Pulse(WorkshopCue.Age,2);
                t=RoomSeconds;
                wheel.localRotation=Quaternion.Euler(0,0,festival==0?0:18*t+120*f);
                Show(spark,f>0);spark.localScale=Vector3.one*f;
                spark.localRotation=Quaternion.Euler(0,t*120,0);
            }));
        }
        void Hearth()
        {
            var root=Room("Carillon",V(7.67f,2.29f,-8.38f));
            var frame=new Shape();
            Garland(frame,V(-1.65f,.59f,.53f),V(1.65f,.59f,.53f),.21f,Lit);
            for(int i=-1;i<=1;i+=2){
                Rod(frame,Gold,V(i*1.56f,0,0),V(i*1.56f,.58f,.53f),.037f);
                Lantern(frame,V(i*1.56f,.091f,0),.316f);
                Rod(frame,Gold,V(i*1.56f,-2.29f,0),V(i*1.56f,-2.05f,0),.196f,.136f);
            }
            Mount(root,"Bell crown",O,frame);
            var hands=new Transform[3];var rings=new Transform[3];var lights=new Transform[3];
            for(int i=0;i<3;i++){
                var p=X*((i-1)*.92f);
                var striker=new Shape();
                Gem(striker,Gold,O,.088f);
                var end=V(0,-.83f+i*.095f,-.24f+i*.037f);
                Rod(striker,Oak,O,end,.034f);Gem(striker,Red,end,.074f);
                hands[i]=Mount(root,"Felt striker",p-Z*.175f,striker);
                var sound=new Shape();Hoop(sound,Lit,O,X*.4f,Z*.4f,.012f,24);
                rings[i]=Mount(root,"Resonance",p-Y*(.94f-i*.095f),sound);
                var lamp=new Shape();Star(lamp,Lit,O,.13f,4);
                lights[i]=Mount(root,"Next note",p+V(0,.24f,-.14f),lamp);
            }
            scenes.Add((root,t=>{
                for(int i=0;i<3;i++){
                    float age=Bells[i].Age;
                    hands[i].localRotation=Quaternion.Euler(27-34*Pulse(age,.29f)+7*Pulse(age-.29f,.34f),0,0);
                    Show(rings[i],age<.68f);
                    rings[i].localScale=Vector3.one*(.76f+Pulse(age,.68f)*.54f);
                    Show(lights[i],age<.68f || festival==(i==0?1:i==1?3:2));
                    lights[i].localScale=Vector3.one*(.79f+.26f*Wave(RoomPhase(6)));
                }
            }));
        }
    }
}
