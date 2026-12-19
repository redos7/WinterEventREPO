using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        Action<float,int> ToyGuard(Transform stage)
        {
            var beams=new Shape();
            SpruceRope(beams,V(-4.72f,3.39f,-13.45f),V(4.72f,3.39f,-13.45f),.33f,3);
            Wreath(stage,V(0,3.39f,-13.33f),.33f);
            for(int side=-1;side<=1;side+=2){
                var top=V(4.45f*side,3.57f,-10.7f);
                PaperStars(beams,top+Z*2.73f,top-Z*2.75f,13,.38f,Lit);
                PaperStars(beams,V(0,3.96f,-10.66f),top,10,.47f,Red);
                Tie(beams,V(side*1.61f,3.15f,-13.30f),.57f,Red);
            }
            Dressing(stage,"Evergreen proscenium",beams);
            var barrels=new Transform[2];var plates=new Transform[4];
            var routeFrame=Carving(stage,"Compass",V(-2.03f,1.53f,-8.013f)-stage.localPosition);
            routeFrame.localRotation=Quaternion.Euler(0,180,0);
            Carving(stage,"Cloakroom",V(3.5f,0,-7.878f)-stage.localPosition).localRotation=Quaternion.Euler(0,180,0);
            var sticks=new Transform[4];var heads=new Transform[2];
            for(int j=0;j<2;j++)
            {
                var foot=X*(-7.04f*j)-Y*1.21f-Z*.72f;
                var bay=-X*(7.04f*j);
                Carving(stage,"Bandstand",bay);
                barrels[j]=Carving(stage,"March drum",foot+Y*.144f);
                var uniform=j==0?Red:"Peacock";
                var s=new Shape();
                Rod(s,Velvet,O,Y*.24f,.46f,.43f,20);
                for(int k=0;k<2;k++)Rod(s,Gold,Y*(.04f+k*.176f),Y*(.067f+k*.176f),.46f,-1,20);
                for(int i=-1;i<=1;i+=2)
                {
                    var leg=X*i*.146f;
                    Bead(s,Coal,leg+V(0,.326f,.067f),.132f,.097f,.207f);
                    Rod(s,Coal,leg+Y*.31f,leg+Y*.68f,.105f,.12f);
                    for(int j2=0;j2<3;j2++){
                        var polish=leg+V(0,.425f+j2*.059f,.105f);
                        Rod(s,Gold,polish-X*.059f,polish+X*.059f,.007f,-1,5);
                        Gem(s,Gold,polish+X*(i*.059f),.014f);
                    }
                    Rod(s,Gold,leg+Y*.61f,leg+Y*.67f,.126f);
                    Rod(s,Cream,leg+Y*.67f,leg+Y*1.06f,.114f,.131f);
                }
                Rod(s,uniform,Y*.90f,Y*1.64f,.32f,.362f,20);
                Rod(s,Coal,Y*.965f,Y*1.075f,.34f);
                Rod(s,Velvet,Y*1.58f,Y*1.675f,.367f,.34f,24);
                Rod(s,Gold,Y*1.63f,Y*1.705f,.323f,.29f);
                for(int i=0;i<3;i++){
                    var p=V(0,1.42f+i*.084f,.332f);
                    Sweep(s,Gold,p-X*.158f,-Y*.044f,p+X*.158f,Y,.015f,.022f,.83f,.83f);
                    foreach(int sign in new[]{-1,1})Gem(s,Lit,p+X*sign*.16f,.022f);
                }
                // Satin drum with laced skins and individual beater pivots.
                var drum=V(0,1.08f,.365f);
                Rod(s,Velvet,drum,drum+Y*.278f,.296f,-1,20);
                Rod(s,"Paper",drum+Y*.278f,drum+Y*.298f,.289f,-1,32);
                for(int k=0;k<16;k++){
                    var ray=Orbit(k*Tau/16);
                    var point=drum+ray*.309f+Y*(k%2*.258f+.016f);
                    Gem(s,Coal,point,.021f,.025f,.021f,6);
                    Gem(s,Gold,point+ray*.014f,.015f,.016f,.015f,6);
                    if(k%2==0)Gem(s,"Marzipan",drum+ray*.294f+Y*.119f,.018f,.032f,.018f,6);
                }
                for(int i=0;i<2;i++)Rod(s,Gold,drum+Y*(i*.26f),drum+Y*(i*.26f+.034f),.315f,-1,20);
                for(int i=0;i<16;i++)
                    Rod(s,Gold,drum+Orbit(i*Tau/16)*.31f+Y*(i%2*.26f),drum+Orbit((i+1)*Tau/16)*.31f+Y*((i+1)%2*.26f),.012f);
                for(int side=-1;side<=1;side+=2)
                    Rod(s,Gold,V(side*.664f,.53f,-.16f),V(side*.664f,1.02f,0),.015f);
                EnamelToy(stage,"Parade uniform",foot,s);
                var face=new Shape();
                Rod(face,"Marzipan",O,Y*.553f,.289f,.32f,24);
                Bead(face,"Marzipan",V(0,.23f,.318f),.061f,.077f,.075f);
                Chamfer(face,Coal,V(0,.102f,.28f),V(.196f,.184f,.042f),.012f);
                for(int i=0;i<5;i++)face.Box(Cream,V((i-2)*.036f,.124f,.304f),V(.031f,.091f,.014f));
                for(int k=-1;k<=1;k+=2)
                {
                    for(int i=0;i<4;i++)Bead(face,Down,V(k*.308f,.06f+.127f*i,-.04f),.115f,.104f,.179f);
                    var eye=V(k*.114f,.31f,.283f);
                    Bead(face,Cream,eye,.065f,.068f,.024f);
                    Bead(face,"Peacock",eye+Z*.017f,.045f,.052f,.016f);
                    Bead(face,Ink,eye+Z*.024f,.030f,.041f,.015f);
                    Bead(face,"Marzipan",V(k*.302f,.242f,.085f),.053f,.099f,.058f);
                    Gem(face,Gold,V(k*.336f,.185f,.108f),.025f);
                    Gem(face,Lit,eye+V(.011f,.019f,.039f),.009f);
                    Rod(face,Coal,V(.07f*k,.372f,.31f),V(.20f*k,.42f,.24f),.026f,.016f);
                    Bead(face,Rose,V(.206f*k,.209f,.211f),.055f,.053f,.037f);
                    for(int j2=0;j2<3;j2++)Gem(face,Cream,V((.191f+j2*.014f)*k,.227f-j2%2*.016f,.248f),.005f);
                    Sweep(face,Coal,V(.245f*k,.184f,.265f),V(.059f*k,-.012f,0),V(.287f*k,.254f,.231f),X,.022f,.021f,1,0);
                    Sweep(face,Coal,V(0,.194f,.341f),V(.027f*k,-.056f,.015f),V(.27f*k,.211f,.248f),Y,.05f,.042f,.6f);
                }
                Rod(face,Coal,Y*.456f,Y*.872f,.331f,.39f,20);
                Rod(face,uniform,Y*.517f,Y*.795f,.359f,.39f,20);
                for(int i=0;i<2;i++)Rod(face,Gold,Y*(.468f+i*.374f),Y*(.508f+i*.374f),.37f+.025f*i,-1,22);
                for(int k=0;k<28;k++){
                    var a=Orbit(Tau*k/28);
                    Gem(face,Gold,Y*.812f+a*.389f,.013f,.013f,.013f,5);
                    if(k%2==0)Gem(face,Gold,Y*.543f+a*.365f,.016f,.023f,.016f,5);
                }
                face.Ring(Velvet,V(0,.655f,.372f),Z,0,.139f,.022f,32);
                face.Ring(Gold,V(0,.655f,.397f),Z,.118f,.126f,.008f,32);
                Star(face,Gold,V(0,.648f,.408f),.158f,8);
                Gem(face,Lit,V(0,.65f,.434f),.051f);
                for(int i=-2;i<=2;i++){
                    var end=V(-.074f+i*.089f,1.325f-.062f*Mathf.Abs(i),.04f);
                    Sweep(face,i==0?uniform:Mathf.Abs(i)==1?Cream:Red,Y*.872f,V(.066f,0,-.02f),end,X,.067f,.049f);
                    Sweep(face,Gold,V(0,.91f,.055f),V(.066f,0,-.017f),end+Z*.011f,X,.006f,.007f);
                }
                Rod(face,Gold,Y*.864f,Y*.967f,.074f,.11f,16);
                heads[j]=EnamelToy(stage,"Plumed shako",foot+Y*1.701f,face);
                for(int k=0;k<2;k++)
                {
                    int side=2*k-1;
                    var socket=foot+V(side*.664f,1.019f,.002f);
                    plates[j*2+k]=Carving(stage,"Cymbal",socket,.55f);

                    var arm=new Shape();
                    Bead(arm,Gold,O,.164f,.078f,.188f);
                    for(int i=0;i<19;i++){
                        var ray=Orbit((i+.25f)*Tau/19);
                        var pos=V(ray.x*.151f,-.02f,ray.z*.174f);
                        Rod(arm,i%2==0?Gold:"Marzipan",pos,pos-Y*(.089f+.014f*ray.z)+ray*.011f,.012f,.016f,6);
                    }
                    Bead(arm,uniform,Y*.048f,.117f,.044f,.139f);
                    Rod(arm,uniform,-Y*.031f,V(0,-.32f,.147f),.119f,.098f);
                    var glove=V(-.078f*side,-.194f,.364f);
                    Rod(arm,uniform,V(0,-.32f,.147f),glove,.102f,.086f);
                    Rod(arm,Gold,glove-Z*.093f,glove-Z*.043f,.104f);
                    Rod(arm,Velvet,glove-Z*.121f,glove-Z*.095f,.103f);
                    Bead(arm,Cream,glove,.088f,.081f,.09f);
                    Bead(arm,Cream,glove+V(-side*.056f,.049f,.034f),.039f,.053f,.051f);
                    var tip=V(-.283f*side,-.20f,.453f);
                    Rod(arm,Gold,glove,tip,.016f);
                    Gem(arm,Cream,tip,.038f);
                    sticks[j*2+k]=EnamelToy(stage,"Felt mallet",foot+V(side*.383f,1.635f,0),arm);
                }
            }
            return (age,mode)=>{
                float beat=age/(mode==2?.115f:.225f);
                float active=Window(age+.08f,mode==2?2.92f:3.62f,.08f,.23f);
                for(int j=0;j<2;j++){
                    float turn=Mathf.SmoothStep(0,1,age/(mode==2?2.92f:3.62f));
                    barrels[j].localRotation=Quaternion.Euler(0,(j==0?1:-1)*360*turn,0);
                    heads[j].localRotation=Quaternion.Euler(5*active*Mathf.Cos(beat*Tau),8*Mathf.Sin(RoomPhase(1.4)+j)+active*11*Mathf.Sin(beat*1.56f),0);
                    for(int k=0;k<2;k++){
                        float lift=.5f-.5f*Mathf.Cos((beat+k+j)*Mathf.PI);
                        float hit=Mathf.Repeat(beat+j+k,2);
                        plates[2*j+k].localRotation=Quaternion.Euler(17+23*Mathf.Sin(11*hit)*Mathf.Exp(-3*hit)*active,0,9*(k*2-1));
                        sticks[2*j+k].localRotation=Quaternion.Euler(-17+active*(19-50*lift),0,0);
                    }
                }
            };
        }

        static void GiftBox(Shape s,Vector3 at,float w,string box,string ribbon,bool tied=true)
        {
            string paper=box==Pine?"WrapGreen":box=="Plum"?"WrapPurple":"WrapRed";
            Chamfer(s,paper,at,V(1,.76f,.88f)*w,w*.019f);
            Chamfer(s,paper,at+Y*.315f*w,V(1.05f,.163f,.94f)*w,w*.012f);
            s.Box(Gold,at+Y*.24f*w,V(1.055f,.026f,.945f)*w);
            s.Box(ribbon,at,V(.162f,.802f,.958f)*w);
            s.Box(ribbon,at,V(1.06f,.803f,.15f)*w);
            if(tied)Tie(s,at+V(0,.44f,.34f)*w,w*.66f,ribbon);
            var label=at+V(-.263f,.044f,.49f)*w;
            Rod(s,Gold,at+V(0,.438f,.406f)*w,label+Y*.11f*w,.007f*w,-1,6);
            Chamfer(s,"Paper",label,V(.196f,.254f,.016f)*w,.005f*w);
            Gem(s,Gold,label+V(0,.107f,.01f)*w,.014f*w);
            s.Ring(Velvet,label+Z*(.011f*w),Z,0,.077f*w,.012f*w,16);
            Star(s,Gold,label+Z*(.025f*w),w*.058f,6);
        }

        Action<float,int> SilkWorks(Transform stage)
        {
            Carving(stage,"Loom",O);
            Carving(stage,"Draper",O);
            Carving(stage,"Haberdashery",O);
            var gears=new Transform[2];
            var bows=new Transform[3];
            for(int i=0;i<2;i++)gears[i]=Carving(stage,"Winder",V((i*2-1)*.442f,-.179f,-.043f),.86f);
            var rack=new Shape();
            var axle=V(-9,3.02f,-8.36f);
            Lintel(rack,-9,-8.34f,7.59f,3.21f,Velvet);
            for(int k=-1;k<=1;k+=2){
                Candy(rack,axle+X*k*2.07f-Y*2.97f,axle+X*k*2.07f+Y*.22f,.104f);
                Tie(rack,axle+X*k*2.07f-Z*.079f,.82f,Red);
                PaperStars(rack,V(-9+k*3.75f,3.12f,-13.62f),V(-9+k*.24f,3.14f,-13.62f),9,.24f,Rose);
            }
            var rollers=new Transform[3];
            for(int i=0;i<3;i++){
                var reel=new Shape();
                var c=i==0?Red:i==1?Mint:Gold;
                Rod(reel,c,-X*.32f,X*.32f,.174f,-1,18);
                for(int j=-1;j<=1;j+=2){
                    Rod(reel,"Marzipan",X*(j*.319f),X*(j*.38f),.216f,-1,16);
                    for(int t=0;t<8;t++)Gem(reel,Gold,V(.353f*j,.208f*Mathf.Cos(t*Tau/8),.208f*Mathf.Sin(t*Tau/8)),.025f);
                }
                rollers[i]=EnamelToy(stage,"Silk roller",O,reel);
                rollers[i].localPosition=V(-3.12f+(1-i)*.98f,1.66f,-1.19f);
            }
            Rod(rack,Gold,V(-11.03f,2.79f,-8.37f),V(-6.96f,2.79f,-8.37f),.056f);
            // A ceiling conveyor of presents, suspended from the two workshop rails.
            Rod(rack,Gold,V(-12.8f,3.38f,-12.94f),V(-5.2f,3.38f,-12.94f),.047f);
            Dressing(stage,"Ribbon mill",rack);
            var packages=new Transform[3];
            var trolley=new Shape();
            for(int i=0;i<7;i++){
                var p=V((i-3)*.96f,-.44f+.087f*Mathf.Sin(i*2),0);
                Rod(trolley,Gold,X*p.x,p,.015f);
                GiftBox(trolley,p,.376f,i%2==0?Pine:Velvet,i%3==0?Red:Gold);
            }
            var rail=EnamelToy(stage,"Overhead parcel run",V(-3.12f,2.25f,3.38f),trolley);
            var stand=new Shape();
            Chamfer(stand,"Peacock",V(0,-.167f,-.29f),V(.66f,.584f,.49f),.035f);
            for(int k=-1;k<=1;k+=2){
                Rod(stand,Gold,V(.293f*k,-.397f,-.038f),V(.293f*k,.093f,-.038f),.019f);
                for(int i=0;i<3;i++)Star(stand,Gold,V(.218f*k,-.288f+i*.135f,-.038f),.043f,4);
            }
            for(int i=-1;i<=1;i+=2)stand.Box(Gold,V(0,-.14f+i*.23f,-.29f),V(.69f,.043f,.45f));
            EnamelToy(stage,"Wrapping stand",O,stand);
            for(int i=0;i<3;i++){
                var s=new Shape();
                GiftBox(s,O,.56f,i==0?Pine:i==1?"Plum":Red,i==0?Red:i==1?Mint:Gold,false);
                packages[i]=EnamelToy(stage,"Wrapped parcel",V(0,.39f,-.27f),s);
                bows[i]=Carving(packages[i],"Bow"+i,V(0,.226f,.148f));
            }
            return (age,mode)=>{
                float turn=Mathf.SmoothStep(0,1,age/1.36f);
                for(int i=0;i<2;i++)gears[i].localRotation=Quaternion.Euler(0,0,(i*2-1)*720*turn);
                rail.localPosition=V(-3.12f+.49f*Mathf.Sin(Tau*turn),2.25f,3.38f);
                float knot=Mathf.SmoothStep(0,1,(age-.28f)/.66f);
                for(int i=0;i<3;i++){
                    rollers[i].localRotation=Quaternion.Euler(720*turn*(i==1?-1:1),0,0);
                    bows[i].localScale=V(.07f+knot*.83f+.125f*Pulse(age-.68f,.39f),.06f+.86f*knot,.92f);
                    bows[i].localRotation=Quaternion.Euler(0,0,37*(1-knot));
                    var gift=packages[i]; Show(gift,i==(mode==0?2:mode-1));
                    gift.localPosition=V(0,.393f+.153f*Pulse(age,1.36f),-.224f);
                    gift.localRotation=Quaternion.Euler(0,360*turn,0);
                    gift.localScale=Vector3.one*(1-.21f*Pulse(age,.46f)+.028f*Pulse(age-.46f,.78f));
                }
            };
        }

        static void Cookie(Shape s,Vector3 c,float k)
        {
            Vector3 P(float x,float y,float z=0)=>c+V(x,y,z)*k;
            Bead(s,"Biscuit",P(0,.1f),.205f*k,.32f*k,.074f*k);
            Bead(s,"Biscuit",P(0,.46f),.251f*k,.244f*k,.091f*k);
            foreach(int side in new[]{-1,1}){
                Gem(s,Coal,P(.093f*side,.51f,.084f),.026f*k);
                Gem(s,Rose,P(.163f*side,.421f,.07f),.038f*k);
                for(int i=0;i<2;i++){
                    var a=i==0?P(.10f*side,.21f):P(.068f*side,-.07f);
                    var b=i==0?P(.428f*side,.28f):P(.216f*side,-.41f);
                    Rod(s,"Biscuit",a,b,k*.108f,-1,10);
                    Gem(s,"Biscuit",b,k*.108f);
                    Rod(s,Cream,Vector3.Lerp(a,b,.71f),Vector3.Lerp(a,b,.79f),k*.113f);
                }
            }
            for(int i=0;i<24;i++){
                float angle=(i+1)*Mathf.PI/26;
                Gem(s,"Sugar",P(.214f*Mathf.Cos(angle),.453f+.211f*Mathf.Sin(angle),.044f),.019f*k,.023f*k,.026f*k,5);
            }
            Sweep(s,Cream,P(-.09f,.40f,.088f),-Y*.044f*k,P(.09f,.40f,.088f),Y,.014f*k,.012f*k,.9f,.9f);
            Tie(s,P(0,.237f,.083f),.23f*k,Red);
            for(int i=0;i<2;i++)Gem(s,Mint,P(0,.088f-.119f*i,.076f),.043f*k);
        }

        Action<float,int> MantelClock(Transform stage)
        {
            var b=new Shape();
            SpruceRope(b,V(5.3f,3.27f,-8.33f),V(12.73f,3.27f,-8.33f),.32f,2);
            var centre=V(.61f,-1.04f,0);
            var surround=Carving(stage,"Winter mantel",centre);
            Carving(surround,"Holly garlands",O);
            Carving(surround,"Split oak",O);
            var coals=Carving(surround,"Ember fissures",O).GetComponent<MeshRenderer>();
            var veins=new MaterialPropertyBlock();
            var hour=Carving(surround,"Clock pointer0",V(0,2.832f,-.36f));
            var minute=Carving(surround,"Clock pointer1",V(0,2.832f,-.34f));
            if(FireFx.Supported){
                var wicks=new Vector3[6];
                for(int i=0;i<6;i++){
                    int k=i%3;
                    wicks[i]=surround.TransformPoint(V((i<3?-1:1)*(.749f+.174f*k),
                        2.286f+(k==0?.364f:k==1?.495f:.293f),-.186f-.12f*(k%2)));
                }
                new FireFx.Candles(surround,wicks,Array.Empty<Light>());
            }
            var original=hall.Root.transform.Find("Carillon carved fireplace");
            if(original)Show(original,false);
            // Keep the architectural shell around the always-visible FireFx
            // even if a spectator camera is far from the player's toy culler.
            surround.SetParent(hall.Root.transform,true);
            Carving(stage,"Patisserie",O);
            var sofa=Carving(stage,"Banquette",V(-.35f,-1.04f,3.66f));
            sofa.localRotation=Quaternion.Euler(0,90,0);
            var socks=new Transform[2];
            var hooks=new Shape();
            for(int i=0;i<2;i++){
                int side=i==0?-1:1;
                var pin=centre+V(side*.977f,2.023f,.097f);
                Rod(hooks,Gold,pin+V(0,.024f,-.1f),pin,.014f);
                Gem(hooks,Gold,pin,.033f);
                for(int j=-1;j<=1;j+=2)
                    Rod(hooks,Red,pin,pin+V(.065f*j,-.11f,0),.013f);
                socks[i]=Carving(stage,"Stocking"+i,pin-Y*.107f,1.16f);
            }
            EnamelToy(stage,"Stocking hangers",O,hooks);
            PaperStars(b,V(5.4f,3.19f,-13.52f),V(12.6f,3.19f,-13.52f),18,.29f,Cream);
            Dressing(stage,"Hearth festoons",b);
            // Seat the key in the right column, away from the player's food.
            var boss=new Shape();
            var hub=V(-.38f,0,.032f);
            Rod(boss,Gold,hub-Z*.158f,hub,.148f,.129f,24);
            EnamelToy(stage,"Clock winder",O,boss);
            return (age,mode)=>{
                float fire=FireWorld.LevelNear(surround.position);
                coals.enabled=fire>.035f;
                if(coals.enabled){
                    float gain=(.91f+.27f*Wave(RoomPhase(7.2))+.18f*Wave(RoomPhase(10.3)))*fire;
                    veins.SetColor("_EmissionColor",new Color(1.87f,.65f,.16f)*gain);
                    coals.SetPropertyBlock(veins);
                }
                // The hands wind through whole rotations, so they return to
                // the same shared phase even for someone joining mid-chime.
                float turn=360*Mathf.SmoothStep(0,1,age/(mode==1?5:.89f));
                hour.localRotation=Quaternion.Euler(0,0,-RoomDegrees(.5)-turn);
                minute.localRotation=Quaternion.Euler(0,0,-RoomDegrees(6)-turn*(mode==1?4:2));
                for(int i=0;i<socks.Length;i++){
                    float drift=RoomPhase(1.84)+i;
                    socks[i].localRotation=Quaternion.Euler(4*Mathf.Sin(drift),0,
                        4*Mathf.Cos(drift)+14*Window(age,2,.15f,1.4f)*Mathf.Sin(7*age+i));
                }
            };
        }
    }
}
