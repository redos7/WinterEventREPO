using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static void Gear(Shape s,Vector3 c,float r,int teeth,string paint)
        {
            s.Ring(paint,c,Z,.74f*r,.92f*r,.038f,teeth*2);
            s.Ring(Gold,c,Z,0,.196f*r,.065f,16);
            for(int i=0;i<teeth;i++){
                var ray=Arc(Tau*i/teeth);
                var a=c+Z*.019f;
                Rod(s,paint,a+ray*.88f*r,a+ray*r,r*1.51f/teeth,1.16f*r/teeth,5);
                if(i%3==0)Rod(s,paint,a,a+ray*r*.79f,.054f*r,.033f*r,6);
            }
        }

        Action<float,int> AlpineClock(Transform stage)
        {
            var peaks=new Shape();
            // The miniature railway remains in front of the pine forest.
            Carving(stage,"Swiss carving",O);
            var hamlet=RoomCarving(stage,"Rail village");
            for(int i=0;i<6;i++){
                var fir=Carving(hamlet,"Rail fir",V((i-2.5f)*1.306f,.918f,-28.049f),.907f);
                fir.localRotation=Quaternion.Euler(0,137*i,0);
            }
            PaperStars(peaks,V(-4.55f,3.39f,-29.43f),V(4.55f,3.39f,-29.43f),23,.36f,Lit);
            var hook=V(-2.02f,3.37f,-34.74f);
            Rod(peaks,Gold,hook-Z*.526f,hook,.028f);
            Gem(peaks,Gold,hook,.065f);
            SpruceRope(peaks,hook,V(4.79f,3.37f,-34.74f),.22f,3);
            Dressing(stage,"Pine railway",peaks);
            var lodge=new Shape();
            // Above the luggage shutter's full swept volume.
            for(int i=0;i<4;i++){
                Chalet(lodge,V(1.2f+i*1.29f,1.82f,-.09f),.38f,i%2==0?Red:Pine);
            }
            lodge.Box("Caramel",V(3.11f,1.78f,-.07f),V(4.83f,.089f,.21f));
            Chamfer(lodge,"Chestnut",V(0,.64f,-.193f),V(1.79f,1.56f,.181f),.039f);
            Chamfer(lodge,Velvet,V(0,.64f,-.135f),V(1.67f,1.44f,.104f),.027f);
            for(int k=-1;k<=1;k+=2){
                var post=V(k*.814f,-.094f,-.053f);
                Rod(lodge,"Caramel",post,post+Y*1.64f,.062f,-1,12);
                for(int n=0;n<5;n++){
                    var band=post+Y*(.072f+n*.334f);
                    Rod(lodge,Gold,band,band+Y*.022f,.069f,-1,12);
                }
                var centre=V(k*.553f,1.205f,-.046f);
                for(int n=0;n<8;n++){
                    var ray=Arc(Tau*n/8);
                    Sweep(lodge,Cream,centre+ray*.027f,Z*.022f,centre+ray*.169f,V(-ray.y,ray.x,0),.032f,.022f,.1f,.1f,5,6);
                }
                Gem(lodge,Gold,centre+Z*.049f,.054f);
                var foot=V(.679f*k,.614f,-.048f);
                for(int n=0;n<4;n++){
                    var p=foot+Y*(n*.089f);
                    Star(lodge,n%2==0?Gold:Cream,p,.043f,4);
                }
            }
            lodge.Box("Caramel",V(0,1.414f,-.142f),V(1.71f,.36f,.117f));
            lodge.Tri("Caramel",V(-.91f,1.58f,-.081f),V(.91f,1.58f,-.081f),V(0,2.24f,-.081f));
            var dial=V(0,.584f,-.065f);
            lodge.Ring(Gold,dial-Z*.064f,Z,0,.592f,.078f);
            lodge.Ring("Marzipan",dial+Z*.014f,Z,0,.541f,.016f);
            Dial(stage,dial+Z*.034f,.538f,ClockFace);
            lodge.Ring("Caramel",dial+Z*.016f,Z,.542f,.56f,.011f,80);
            lodge.Ring(Gold,dial+Z*.027f,Z,.536f,.547f,.012f,80);
            for(int i=0;i<48;i++)Gem(lodge,Gold,dial+Arc(i*Tau/48)*.574f+Z*.016f,.016f,.016f,.011f,6);
            lodge.Box(Ink,V(0,1.44f,-.064f),V(.59f,.554f,.06f));
            lodge.Box(Gold,V(0,-.111f,-.117f),V(1.94f,.092f,.27f));
            for(int k=-1;k<=1;k+=2){
                var end=V(k*.99f,1.54f,.043f);
                Rod(lodge,"Caramel",end,Y*2.22f,.138f);
                Rod(lodge,Down,end+Y*.086f,Y*2.32f,.134f);
                for(int j=0;j<6;j++)Gem(lodge,Lit,Vector3.Lerp(end,Y*2.22f,j*.16f)-Y*.125f,.038f);
                Rod(lodge,Gold,V(.56f*k,-.14f,0),V(.56f*k,-.69f,0),.012f);
                Bead(lodge,"Caramel",V(.56f*k,-.781f,0),.079f,.166f,.079f);
                Carving(stage,"Fir",V(.803f*k,-.225f,.083f));
            }
            EnamelToy(stage,"Snow clock",O,lodge);
            var hand=new Shape();
            Rod(hand,Ink,-Y*.104f,Y*.416f,.026f,.009f);
            hand.Ring(Ink,Y*.249f,Z,.023f,.05f,.018f,18);
            hand.Ring(Gold,Y*.249f+Z*.018f,Z,0,.026f,.009f,18);
            Star(hand,Ink,Y*.371f,.046f,4);
            Gem(hand,Gold,-Y*.106f,.027f);
            Gem(hand,Gold,O,.059f);
            var minute=EnamelToy(stage,"Minute",dial+Z*.082f,hand);
            var hour=Instantiate(minute,stage,false);hour.localScale=V(1,.74f,1);hour.localPosition+=Z*.042f;
            var arm=new Shape();
            Rod(arm,Gold,O,-Y*.713f,.025f);
            arm.Ring(Gold,-Y*.748f,Z,0,.189f,.044f);
            arm.Ring(Red,-Y*.748f+Z*.044f,Z,0,.15f,.012f);
            Star(arm,Lit,-Y*.748f+Z*.059f,.133f,8);
            var pendulum=EnamelToy(stage,"Pine cone pendulum",V(0,-.13f,-.11f),arm);
            var doors=new Transform[2];
            for(int j=0;j<2;j++){
                var s=new Shape();
                int side=2*j-1;
                Chamfer(s,"Fir shade",-X*.15f*side,V(.30f,.55f,.04f),.009f);
                for(int k=0;k<5;k++)
                    Chamfer(s,Pine,V((-side*.15f+(k-2)*.057f),0,.022f),V(.054f,.51f,.009f),.003f);
                for(int k=-1;k<=1;k+=2)s.Box(Gold,V(-.15f*side,.201f*k,.022f),V(.29f,.033f,.02f));
                s.Ring(Gold,V(-.15f*side,0,.029f),Z,.089f,.096f,.011f,24);
                Star(s,Lit,V(-.15f*side,0,.041f),.111f,6);
                doors[j]=EnamelToy(stage,"Cuckoo shutters",V(side*.30f,1.44f,.017f),s);
            }
            var finch=Carving(stage,"Robin",O);
            var beak=Carving(finch,"Beak",V(0,.076f,.191f));
            var wings=new Transform[2];
            for(int j=0;j<2;j++){
                int sign=j*2-1;
                wings[j]=Carving(finch,"Feathers",V(.109f*sign,.047f,-.039f));
                wings[j].localScale=V(sign,1,1);
            }
            return (age,mode)=>{
                float f=Window(age,4.19f,.46f,.48f);
                float fly=Window(age-.24f,3.7f,.51f,.51f);
                for(int i=0;i<2;i++)doors[i].localRotation=Quaternion.Euler(0,116*f*(2*i-1),0);
                Show(finch,fly>.001f);
                float chirp=0;
                for(int i=0;i<3;i++)chirp+=Pulse(age-.74f-i*.85f,.35f)+Pulse(age-1.02f-i*.85f,.23f)*.74f;
                beak.localRotation=Quaternion.Euler(38*chirp,0,0);
                for(int j=0;j<wings.Length;j++)
                    wings[j].localRotation=Quaternion.Euler(14*chirp,0,(j*2-1)*(-21+53*chirp));
                finch.localPosition=V(0,1.413f+.076f*chirp,.037f+.33f*fly);
                finch.localScale=Vector3.one*(1.23f*fly);
                finch.localRotation=Quaternion.Euler(23*chirp,(mode==2?-32:32)*Mathf.Sin(4*age),0);
                // The hands run from 10:10 to 12:10 and wind back on the next call.
                float spin=Mathf.SmoothStep(0,1,age/4.19f);
                if(mode==0)spin=0;
                if(mode==2)spin=1-spin;
                minute.localRotation=Quaternion.Euler(0,0,60+720*spin);
                hour.localRotation=Quaternion.Euler(0,0,-55+60*spin);
                pendulum.localRotation=Quaternion.Euler(0,0,Mathf.Sin(RoomPhase(3.8))*(16+7*f));
            };
        }

        Action<float,int> CrystalChoir(Transform stage)
        {
            Carving(stage,"Frost chapel",O);
            var chimes=new Transform[5];
            for(int i=0;i<5;i++){
                chimes[i]=Carving(stage,"Ice chime",X*((i-2)*.58f));
                chimes[i].localRotation=Quaternion.Euler(180,0,0);
            }
            var prisms=new Transform[6];
            for(int i=0;i<6;i++)
                prisms[i]=Carving(stage,"Crystal pendant",V((i-2.5f)*.856f,1.781f,6.946f));
            for(int i=0;i<5;i++){
                var p=i==0?V(5.46f,0,-32.80f):i==4?V(11,0,-34.08f):hall.RailStations[i]-Y*1.2f;
                Carving(stage,"Mirror plinth",p-stage.localPosition);
            }
            // Trim follows the physical mirror, keeping both faces and
            // the reflected beam aligned during a turn.
            var frames=new Transform[3];var mirrors=prismMirrors;
            for(int i=0;i<3;i++){
                mirrors[i]=transform.Find("Prism mirror "+(i+1));
                frames[i]=Carving(stage,"Prism frame",mirrors[i].localPosition-stage.localPosition);
            }
            for(int i=0;i<2;i++)
                Carving(stage,"Frost finial",V(i==0?-3.54f:2,-.06f,i==0?2.24f:.96f));
            var rank=new Shape();
            for(int k=-1;k<=1;k+=2){
                for(int i=0;i<6;i++){
                    var p=V((1.47f+i*.236f)*k,-.97f,.252f-.082f*i);
                    float h=1.40f+1.25f*Wave(i*.97f+.19f);
                    Spire(rank,p,p+Y*h+X*k*.107f,.162f,i);
                    var band=p+Y*.69f+X*k*.039f;
                    Rod(rank,Gold,band,band+Y*.054f,.169f,-1,10);
                    Rod(rank,GlacierShade,band+Y*.054f,band+Y*.079f,.162f,-1,10);
                    var gem=band+Z*.169f+Y*.026f;
                    Star(rank,Mint,gem,.083f,6);Gem(rank,Blue,gem+Z*.016f,.026f);
                }
            }
            Chamfer(rank,GlacierShade,V(0,-.224f,-.154f),V(2.87f,.869f,.214f),.061f);
            Chamfer(rank,"Peacock",V(0,-.215f,-.06f),V(2.79f,.75f,.064f),.017f);
            for(int k=0;k<4;k++){
                var star=V((k-1.5f)*.58f,-.374f,-.019f);
                Star(rank,GlacierEdge,star,.11f,6);Gem(rank,Blue,star+Z*.028f,.03f);
            }
            rank.Box(Gold,V(0,-.163f,-.022f),V(3.063f,.056f,.113f));
            for(int j=0;j<5;j++){
                var p=X*((j-2)*.58f);
                rank.Ring(Mint,p-Z*.087f,Z,.158f,.192f,.04f,18);
                var pin=p+V(0,-.179f,.095f);
                Rod(rank,Gold,p-Y*.179f,pin,.023f);
                Gem(rank,Gold,pin,.033f);
                Rod(rank,Gold,pin,pin-Y*.332f,.011f);
                // The five physical keys use the same pentatonic order as ToyHint.
                var label=p+V(0,.263f,-.057f);
                rank.Ring(Gold,label,Z,0,.087f,.035f,20);
                rank.Ring(Ink,label+Z*.035f,Z,0,.072f,.019f,20);
                void Stroke(params int[] xy){
                    Vector3 At(int i)=>label+V(-.015f*xy[i],.015f*xy[i+1],.061f);
                    for(int i=2;i<xy.Length;i+=2)Rod(rank,Blue,At(i-2),At(i),.0078f,-1,6);
                }
                switch(4-j){
                    case 0:Stroke(2,2,1,3,-1,3,-2,2,-2,-2,-1,-3,1,-3,2,-2);break;
                    case 1:Stroke(-2,-3,-2,3,0,3,2,1,2,-1,0,-3,-2,-3);break;
                    case 2:Stroke(2,3,-2,3,-2,-3,2,-3);Stroke(-2,0,1,0);break;
                    case 3:Stroke(2,2,1,3,-1,3,-2,2,-2,-2,-1,-3,2,-3,2,0,0,0);break;
                    default:Stroke(-2,-3,0,3,2,-3);Stroke(-1,-1,1,-1);break;
                }
            }
            EnamelToy(stage,"Crystal resonators",O,rank);
            var ornaments=new Shape();
            Rod(ornaments,Gold,V(6.66f,3.30f,-28.094f),V(11.34f,3.30f,-28.094f),.021f);
            for(int i=0;i<6;i++){
                var anchor=V(9+(i-2.5f)*.856f,3.30f,-28.094f);
                Rod(ornaments,Gold,anchor,anchor-Y*.44f,.008f);
                Gem(ornaments,Gold,anchor,.032f);
            }
            for(int i=0;i<11;i++){
                var p=V(5.88f+i*.61f,2.987f,-28.08f);
                Rod(ornaments,Gold,p+Y*.31f,p,.01f,-1,5);
                Spire(ornaments,p,p-Y*(.24f+.36f*Wave(i*3)),.085f,i);
            }
            Dressing(stage,"Ice arcade",ornaments);
            var waves=new Transform[3];
            var crest=new Shape();
            for(int j=0;j<6;j++){
                var dir=Arc(Tau*j/6+Mathf.PI*.5f);
                Star(crest,Blue,dir*.93f,.168f,6);
                Rod(crest,GlacierEdge,dir*.876f,dir*1.146f,.031f,0,6);
                for(int i=0;i<8;i++)Gem(crest,Mint,Arc((j*8+i)*Tau/48)*1.067f,.019f);
            }
            var centre=V(0,1.183f,.072f);
            var halo=EnamelToy(stage,"Snowflake halo",centre,crest);
            halo.localScale=Vector3.one*.646f;
            var rose=Carving(stage,"Rosette",centre+Z*.041f);
            for(int j=0;j<3;j++){
                var s=new Shape();s.Ring(j==1?Lit:Blue,O,Z,.961f,1,.018f);
                for(int k=0;k<12;k++)Star(s,Mint,Arc(k*Tau/12),.078f,4);
                waves[j]=EnamelToy(stage,"Sound wave",O,s);
            }
            return (age,mode)=>{
                for(int i=0;i<3;i++)frames[i].localRotation=mirrors[i].localRotation;
                for(int i=0;i<5;i++){
                    float u=age-.056f*Mathf.Abs(mode-i-1);
                    float lift=Pulse(u,.967f)*(i+1==mode?.22f:.08f);
                    chimes[i].localPosition=V((i-2)*.58f,-.606f-lift,.095f);
                }
                for(int i=0;i<6;i++){
                    float echo=Pulse(age-i*.07f,.84f);
                    prisms[i].localRotation=Quaternion.Euler(0,18*Mathf.Cos(RoomPhase(1)+i),i*17+RoomDegrees(9)+echo*31);
                    prisms[i].localScale=Vector3.one*(.77f+.33f*echo);
                }
                float turn=Mathf.SmoothStep(0,1,age/.96f);
                halo.localRotation=Quaternion.Euler(0,0,60*turn);
                rose.localRotation=Quaternion.Euler(0,0,-60*turn);
                rose.localScale=Vector3.one*(.98f+.067f*Pulse(age,.79f));
                for(int j=0;j<3;j++){
                    float f=Mathf.Clamp01((age-j*.16f)/1.11f);
                    Show(waves[j],f>0 && f<1);
                    waves[j].localPosition=Vector3.Lerp(V((mode-3)*.58f,.306f,.081f),centre+Z*.26f,Mathf.Sqrt(f));
                    waves[j].localScale=Vector3.one*(.134f+f*.711f)*Mathf.Clamp01((1-f)*6);
                }
            };
        }

        Action<float,int> SnowWheel(Transform stage)
        {
            var fair=new Shape();
            var center=V(0,.74f,-.064f);
            fair.Box("Plum",V(0,.41f,-.24f),V(5.12f,2.69f,.095f));
            for(int j=0;j<90;j++){
                float t=j*2.4f;
                var p=V(2.48f*Mathf.Sin(t),.57f+1.08f*Mathf.Cos(t*9.7f),-.15f);
                Star(fair,j%2==0?Lit:Down,p,.016f+.028f*Wave(j),4);
            }
            for(int k=-1;k<=1;k+=2){
                Rod(fair,Gold,center,V(.74f*k,-.82f,-.013f),.066f,.09f);
                fair.Box(Gold,V(2.5f*k,.44f,-.148f),V(.086f,2.72f,.127f));
                Rod(fair,"Caramel",V(0,-.74f,-.16f),-Z*.063f,.093f);
                for(int j=0;j<3;j++){
                    var p=V((1.12f+j*.51f)*k,-.84f,-.035f);
                    if(j==1)Chalet(fair,p,.786f,Red);
                    else FirTree(fair,p,j==0?.83f:1.536f,true);
                }
            }
            fair.Box(Gold,V(0,-.887f,-.093f),V(5.16f,.09f,.28f));
            EnamelToy(stage,"Fairground",O,fair);
            var wheel=new Shape();
            wheel.Ring(Gold,O,Z,.78f,.84f,.063f,48);
            wheel.Ring(Red,O,Z,.67f,.722f,.046f,48);
            for(int j=0;j<32;j++){
                var ray=Arc(j*Tau/32);
                if(j%2==0){
                    Rod(wheel,Gold,O,ray*.82f,.017f,.01f,6);
                    var next=Arc((j+2)*Tau/32);
                    Rod(wheel,"Caramel",ray*.681f,next*.444f,.009f,-1,5);
                    Rod(wheel,"Caramel",next*.681f,ray*.444f,.009f,-1,5);
                    Gem(wheel,Lit,ray*.719f+Z*.043f,.014f);
                }
                Gem(wheel,Lit,ray*.805f+Z*.067f,.023f);
            }
            wheel.Ring(Velvet,O,Z,0,.189f,.075f);
            Star(wheel,Lit,Z*.091f,.174f,8);
            var rim=EnamelToy(stage,"Solstice wheel",center,wheel);
            var buckets=new Transform[8];
            for(int i=0;i<8;i++){
                var box=new Shape();
                var seat=V(0,-.249f,.092f);
                box.Block(i%2==0?Red:Pine,seat,new Vector2(.228f,.178f),new Vector2(.328f,.221f),-.327f,-.192f);
                Chamfer(box,Gold,seat+Y*.056f,V(.336f,.031f,.231f),.008f);
                Chamfer(box,"Caramel",seat-Y*.079f,V(.234f,.018f,.18f),.005f);
                for(int k=-1;k<=1;k+=2){
                    Star(box,Gold,seat+V(k*.083f,-.008f,.109f),.023f,4);
                    Bead(box,Down,seat+V(k*.094f,.066f,.082f),.021f,.022f,.029f);
                }
                Star(box,Lit,seat+Z*.112f,.043f);
                for(int j=-1;j<=1;j+=2)Rod(box,Gold,O,V(.153f*j,-.201f,.121f),.011f);
                Gem(box,Lit,O,.035f);
                Bead(box,Down,V(0,-.145f,.134f),.066f,.062f,.062f);
                for(int j=-1;j<=1;j+=2)Gem(box,Coal,V(.026f*j,-.141f,.19f),.009f);
                Rod(box,Red,V(0,-.105f,.13f),V(.034f,-.025f,.13f),.074f,0);
                Rod(box,Cream,V(0,-.117f,.13f),V(0,-.095f,.13f),.074f,-1,14);
                Rod(box,"Marzipan",V(0,-.155f,.187f),V(-.019f,-.161f,.231f),.013f,0,8);
                Gem(box,Down,V(.034f,-.025f,.13f),.021f);
                buckets[i]=EnamelToy(stage,"Snow rider",O,box);
            }
            var gears=new Transform[4];
            var brass=new Shape();
            for(int i=0;i<4;i++){
                var g=new Shape();float size=.45f+i*.066f;
                Gear(g,O,size,24+i*3,i%2==0?Gold:"Caramel");
                var at=V((i-1.5f)*1.14f,.27f+(i%2)*.31f,7.24f);
                gears[i]=EnamelToy(stage,"Watchmaker drive",at,g);
                gears[i].localRotation=Quaternion.Euler(0,180,0);
                Rod(brass,Ink,at+Z*.24f,at-Z*.09f,.094f);
                Star(brass,Lit,at-Z*.11f,.091f,6);
            }
            EnamelToy(stage,"Watchmaker pinions",O,brass);
            var village=new Shape();
            for(int j=-1;j<=1;j+=2){
                PaperStars(village,V(3.64f*j,3.31f,-40.98f),V(3.64f*j,3.31f,-36.05f),14,.38f,Lit);
                FirTree(village,V(2.23f*j,.018f,-40.94f),1.65f,false);
            }
            Dressing(stage,"Midwinter fair",village);
            var snow=Flurry(stage,V(.07f,-.69f,.91f),.85f,2.46f,Blue,72,true);
            return (age,mode)=>{
                float f=Mathf.Clamp01(age/9);
                float turns=(mode==2?2:mode==3?-1:1)*Mathf.SmoothStep(0,1,f);
                rim.localRotation=Quaternion.Euler(0,0,turns*360);
                for(int i=0;i<8;i++){
                    buckets[i].localPosition=center+Arc((i/8f+turns)*Tau)*.812f+Z*.092f;
                    buckets[i].localRotation=Quaternion.Euler(0,0,8*Pulse(age,9)*Mathf.Sin(5*age+i));
                }
                for(int i=0;i<4;i++)gears[i].localRotation=Quaternion.Euler(0,180,turns*360*(i%2==0?2:-2));
                Show(snow,age<9);
                snow.localScale=Vector3.one*Window(age,9,.54f,1.87f);
                snow.localRotation=Quaternion.Euler(0,age*37,0);
            };
        }
    }
}
