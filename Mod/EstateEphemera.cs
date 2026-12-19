using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static void Letter(Shape s,Vector3 c,float w,string wax)
        {
            Vector3 P(float x,float y,float z)=>c+V(x,y,z)*w;
            Chamfer(s,"Paper",c,V(1,.61f,.043f)*w,.007f*w);
            s.Tri(Cream,P(-.484f,.293f,.024f),P(0,-.045f,.031f),P(.484f,.293f,.024f));
            foreach(int k in new[]{-1,1}){
                Rod(s,"Caramel",P(.49f*k,.30f,.028f),P(0,-.038f,.028f),.012f*w,-1,5);
                Rod(s,Gold,P(.49f*k,-.29f,.028f),P(.125f*k,.033f,.028f),.01f*w,-1,5);
            }
            s.Ring(wax,P(0,-.073f,.026f),Z,0,.102f*w,.029f*w,12);
            s.Ring(Red,P(0,-.073f,.056f),Z,.081f*w,.096f*w,.008f*w,16);
            Star(s,Gold,P(0,-.073f,.059f),.074f*w);
            // A perforated stamp and three lines of script on the address side.
            s.Box(wax,P(-.342f,.155f,-.025f),V(.196f,.227f,.011f)*w);
            s.Ring(Gold,P(-.342f,.155f,-.031f),-Z,0,.067f*w,.008f*w,8);
            for(int j=0;j<3;j++){
                float y=.068f-j*.087f;
                Rod(s,"Caramel",P(.30f,y,-.025f),P(-.155f-.047f*j,y,-.025f),.013f*w,-1,5);
            }
        }

        Action<float,int> AirMail(Transform stage)
        {
            Carving(stage,"Postmaster",O);
            Carving(stage,"Sorting desk",O);
            Carving(stage,"Bindery",O);
            var flap=Carving(stage,"Letter flap",V(0,.455f,.027f));
            var box=new Shape();
            Chamfer(box,Velvet,V(0,-.34f,-.161f),V(1.31f,1.86f,.176f),.042f);
            for(int i=-1;i<=1;i+=2){
                for(int j=0;j<6;j++)
                    Star(box,Gold,V(.433f*i,.187f-.218f*j,-.066f),.038f,4);
                Rod(box,Gold,V(.48f*i,.487f,-.06f),V(.48f*i,-1.14f,-.06f),.009f);
            }
            for(int j=-1;j<=1;j+=2){
                box.Box(Gold,V(j*.632f,-.34f,-.065f),V(.05f,1.9f,.04f));
                box.Box(Gold,V(0,-.34f+j*.94f,-.12f),V(1.41f,.076f,.168f));
                Candy(box,V(j*.54f,-1.22f,-.039f),V(j*.54f,.55f,-.039f),.034f);
            }
            Chamfer(box,Gold,V(0,.379f,-.060f),V(.956f,.177f,.055f),.016f);
            Chamfer(box,Ink,V(0,.379f,-.059f),V(.898f,.123f,.081f),.012f);
            box.Box(Gold,V(0,.459f,-.037f),V(.94f,.025f,.09f));
            Letter(box,V(0,-.693f,-.027f),.88f,Red);
            Wreath(stage,V(0,1.056f,-.061f),.372f,true);
            EnamelToy(stage,"Air mail chute",O,box);
            var ceiling=new Shape();
            // The suspended post runs all the way to the raised reading room.
            for(int j=0;j<2;j++){
                float z=j==0?-12.43f:-9.33f;
                Rod(ceiling,Gold,V(-20.98f,3.47f,z),V(-13.23f,3.47f,z),.034f);
                for(int i=0;i<9;i++){
                    float x=-20.7f+i*.889f;
                    float y=2.964f+.20f*Wave(i*4+j);
                    Rod(ceiling,Gold,V(x,3.48f,z),V(x,y,z),.009f);
                    Letter(ceiling,V(x,y,z),.58f,i%3==0?Pine:Red);
                    Gem(ceiling,Lit,V(x,3.44f,z),.055f);
                }
            }
            SpruceRope(ceiling,V(-24.75f,3.14f,-10.85f),V(-21.32f,3.14f,-10.85f),.21f,2);
            for(int i=0;i<3;i++){
                float x=-20.29f+2.76f*i;
                Wreath(stage,V(x,2.21f,-13.72f),.48f);
                Rod(ceiling,Red,V(x,2.69f,-13.74f),V(x,3.12f,-13.74f),.032f);
            }
            Dressing(stage,"Advent post and wreaths",ceiling);
            var letters=new Transform[3];var wings=new Transform[2];
            var courier=Child(stage,"Flying envelope",O);
            for(int i=0;i<3;i++){
                var paper=new Shape();Letter(paper,O,.57f,i==0?Red:i==1?Pine:"Plum");
                letters[i]=EnamelToy(courier,"Wax seal",O,paper);
            }
            for(int i=0;i<2;i++){
                int sign=i*2-1;
                wings[i]=Carving(courier,"Quills",X*(sign*.263f));
                wings[i].localScale=V(sign,1,1);
            }
            return (age,mode)=>{
                float u=Mathf.Clamp01(age/5.2f);
                float flight=Mathf.Sin(Mathf.PI*u);
                for(int i=0;i<3;i++)Show(letters[i],i==Mathf.Max(0,mode-1));
                // From the slot, past the vaulted ceiling and back, folding to slide inside.
                flap.localRotation=Quaternion.Euler(-107*Window(age,5.2f,.24f,.21f),0,0);
                Show(courier,age<5.2f);
                courier.localPosition=LetterPath(age);
                courier.localRotation=Quaternion.Euler(0,14*Mathf.Sin(u*Tau*2),18*Mathf.Sin(u*Tau*3));
                courier.localScale=Vector3.one*(.47f+.87f*Mathf.Sqrt(Mathf.Max(0,flight)))*Window(age,5.2f,.155f,.18f);
                for(int i=0;i<2;i++)wings[i].localRotation=Quaternion.Euler(0,(i*2-1)*23*Mathf.Cos(age*17),(i*2-1)*(7+36*Mathf.Sin(age*17)));
            };
        }

        Shape Constellation(int id)
        {
            var s=new Shape();
            var paths=skyTraces[id];
            paths.Clear();
            void Trace(params float[] xy){
                paths.Add(xy);
                var previous=O;
                for(int i=0;i<xy.Length;i+=2){
                    var q=V(xy[i],xy[i+1],0);
                    if(i>0)Rod(s,Mint,previous,q,.012f,-1,5);
                    Star(s,i%6==0?Lit:Blue,q,.072f,4);
                    Gem(s,Cream,q,.022f);
                    previous=q;
                }
            }
            if(id==0){
                Trace(-.91f,.21f,-.72f,.23f,-.46f,.37f,-.34f,.52f,-.08f,.55f,.54f,.39f,.85f,.46f,.66f,.29f,.62f,-.09f,.39f,-.31f,.37f,-.62f,.21f,-.64f,.22f,-.24f,-.26f,-.18f,-.35f,-.60f,-.53f,-.65f,-.45f,-.11f,-.54f,.14f,-.79f,.10f,-.91f,.21f);
                Trace(-.46f,.37f,-.62f,.65f,-.86f,.76f,-.92f,.94f);
                Trace(-.62f,.65f,-.58f,.92f);
                Trace(-.34f,.52f,-.25f,.77f,.02f,.91f);
                Trace(-.25f,.77f,-.32f,.99f);
            }else if(id==1){
                Trace(-.86f,.1f,-.63f,.43f,-.74f,.96f,-.55f,.78f,-.46f,.51f,-.25f,.93f,-.14f,.85f,-.31f,.34f,.28f,.25f,.51f,.09f,.73f,.18f,.82f,.03f,.63f,-.11f,.52f,-.33f,.06f,-.53f,-.38f,-.51f,-.13f,-.33f,-.4f,-.13f,-.49f,-.48f,-.78f,-.55f,-.66f,-.06f,-.86f,.1f);
                Trace(.29f,-.33f,.08f,-.08f,.24f,.09f);
            }else{
                Trace(0,.89f,-.43f,.42f,-.21f,.42f,-.61f,.05f,-.31f,.05f,-.79f,-.39f,-.12f,-.39f,-.12f,-.67f,.12f,-.67f,.12f,-.39f,.79f,-.39f,.31f,.05f,.61f,.05f,.21f,.42f,.43f,.42f,0,.89f);
                Star(s,Lit,Y*.91f,.17f);
                Trace(-.43f,.42f,.21f,.42f,-.31f,.05f,.61f,.05f);
            }
            return s;
        }

        Action<float,int> SkyTheatre(Transform stage)
        {
            var frame=new Shape();
            Chamfer(frame,"Peacock",V(0,-.51f,-.26f),V(2.52f,.73f,.227f),.048f);
            for(int j=-4;j<=4;j++){
                Star(frame,Gold,V(.269f*j,-.504f,-.144f),j%2==0?.114f:.059f,8);
                if(j%2==0)Gem(frame,Mint,V(.269f*j,-.504f,-.126f),.038f);
            }
            for(int j=-1;j<=1;j+=2){
                frame.Box(Gold,V(0,-.51f+j*.33f,-.133f),V(2.64f,.041f,.092f));
                Rod(frame,Gold,V(j*.38f,-.37f,-.21f),O,.043f);
            }
            var sky=Y*.997f-Z*.114f;
            Carving(stage,"Ephemeris",O);
            Carving(stage,"Stargazer",O);
            Carving(stage,"Astrolabe stand",O);
            var saturn=Carving(stage,"Saturn",O,.79f);
            var moon=Carving(stage,"Luna",O);
            frame.Ring("Plum",sky-Z*.094f,Z,0,1.135f,.03f,64);
            Dial(stage,sky-Z*.060f,1.092f,Orrery);
            frame.Ring(Gold,sky-Z*.044f,Z,1.087f,1.142f,.051f,64);
            for(int i=0;i<48;i++){
                var dir=Arc(i*Tau/48);
                Rod(frame,Gold,sky+dir*1.09f,sky+dir*(i%4==0?.963f:1.035f),.009f,-1,5);
                if(i%4==0)Gem(frame,Blue,sky+dir*1.112f,.036f);
            }
            for(int i=0;i<108;i++)Star(frame,i%3==0?Blue:Gold,sky+Arc(i*2.4f)*Mathf.Sqrt((i+.54f)/108)-Z*.05f,.007f+.011f*Wave(i*26),4);
            EnamelToy(stage,"Orrery projection plate",O,frame);
            var glass=new Shape();
            for(int i=-1;i<=1;i+=2){
                var a=V(17,3.76f,-10.75f+i*2.69f);
                PaperStars(glass,a-X*2.53f,a+X*2.53f,15,.46f,Blue);
                // Lunar phases above the low sill. Crescent cut-outs are raised dark enamel.
                for(int k=0;k<6;k++){
                    var p=V(14.99f+.64f*k,1.274f,-10.75f+i*2.93f);
                    Rod(glass,Gold,p-Y*.44f,p,.015f);
                    Rod(glass,Moonstone,p-Z*.026f,p+Z*.026f,.204f,-1,18);
                    Rod(glass,Ink,p+X*(.054f*k)-Z*.031f,p+X*(.054f*k)+Z*.031f,.18f,-1,18);
                }
            }
            Dressing(stage,"Phases of the moon",glass);
            var dial=new Shape();
            for(int i=0;i<16;i++){
                var ray=Arc(i*Tau/16);
                Star(dial,i%2==0?Lit:Mint,ray*1.21f,.083f,4);
            }
            var crown=EnamelToy(stage,"Sidereal dial",sky+Z*.19f,dial);
            var signs=new Transform[3];
            for(int i=0;i<3;i++)signs[i]=EnamelToy(stage,"Star chart",sky+Z*.033f,Constellation(i));
            return (age,mode)=>{
                float turn=Mathf.SmoothStep(0,1,age/1.29f);
                float theta=RoomPhase(.102)+turn*Tau;
                // Dip under the star key and pass in front of the meridian lamps.
                Vector3 OrbitAt(float a){
                    float y=Mathf.Sin(a);
                    return sky+V(1.194f*Mathf.Cos(a),y*(1.155f+.235f*Mathf.Max(0,-y)),.504f);
                }
                saturn.localPosition=OrbitAt(theta+.78f);
                saturn.localRotation=Quaternion.Euler(24,RoomDegrees(8),21);
                moon.localPosition=OrbitAt(3.91f+theta+.42f*Mathf.Sin(theta*3));
                moon.localRotation=Quaternion.Euler(0,-RoomDegrees(21)-360*turn,0);
                crown.localRotation=Quaternion.Euler(0,0,turn*135+RoomDegrees(2));
                for(int i=0;i<3;i++){
                    var sign=signs[i];Show(sign,mode==0?i==2:i==mode-1);
                    float reach=.32f*Window(age,6,.92f,1.43f);
                    sign.localPosition=sky+Z*(.051f+Mathf.Max(reach,.39f*(1-turn)))-.12f*Y;
                    sign.localScale=Vector3.one*(.32f+.48f*turn+.04f*Pulse(age-.84f,.77f));
                    sign.localRotation=Quaternion.Euler(0,-42*(1-turn),0);
                }
            };
        }

        static void Chalet(Shape s,Vector3 foot,float h,string paint)
        {
            Vector3 P(float x,float y,float z=0)=>foot+V(x,y,z)*h;
            Chamfer(s,paint,P(0,.318f),V(.80f,.64f,.56f)*h,.017f*h);
            for(int i=0;i<7;i++)s.Box("Chestnut",P(0,.046f+i*.084f,.28f),V(.796f,.009f,.012f)*h);
            Chamfer(s,"Chestnut",P(0,.618f,.285f),V(.936f,.056f,.064f)*h,.011f*h);
            s.Tri(paint,P(-.40f,.62f,.28f),P(.40f,.62f,.28f),P(0,1,.28f));
            foreach(int k in new[]{-1,1}){
                var a=P(.50f*k,.57f,.36f);var b=P(0,1.036f,.36f);
                Rod(s,"Chestnut",a-Y*.045f*h,b-Y*.045f*h,.072f*h,-1,8);
                Rod(s,Down,a,b,.062f*h,-1,10);
                for(int j=0;j<5;j++){
                    var r=Vector3.Lerp(a,b,j*.194f);
                    Gem(s,Down,r,.08f*h,.073f*h,.071f*h,6);
                    Rod(s,Down,r,r-Y*(.073f+.093f*Wave(j*9+k))*h,.022f*h,0,6);
                }
                var d=Z*.68f*h;
                s.Quad(Down,a,b,b-d,a-d);s.Quad(Down,a-d,b-d,b,a);
                s.Box("Chestnut",P(.234f*k,.36f,.294f),V(.2f,.236f,.026f)*h);
                s.Box("Caramel",P(.38f*k,.317f,.295f),V(.047f,.618f,.049f)*h);
                s.Box(Down,P(.234f*k,.239f,.32f),V(.228f,.044f,.086f)*h);
                s.Box(Lit,P(.234f*k,.36f,.31f),V(.164f,.198f,.032f)*h);
                s.Box(paint,P(.234f*k,.36f,.327f),V(.164f,.022f,.019f)*h);
                s.Box(paint,P(.234f*k,.36f,.326f),V(.022f,.196f,.031f)*h);
            }
            s.Box("Caramel",P(0,.172f,.3f),V(.16f,.346f,.044f)*h);
            s.Ring(Gold,P(0,.764f,.291f),Z,0,.093f*h,.025f*h,14);
            Gem(s,Lit,P(0,.764f,.32f),.068f*h);
            Gem(s,Gold,P(-.048f,.18f,.332f),.017f*h);
            s.Box(Down,P(.307f,1.04f),V(.167f,.058f,.269f)*h);
            s.Box(Velvet,P(.307f,.804f),V(.125f,.45f,.22f)*h);
        }
        Action<float,int> Postcards(Transform stage)
        {
            var trim=new Shape();
            // Striped scalloped awning over the staffed ticket counter.
            for(int j=0;j<18;j++){
                var x=-12.52f+(j+.5f)*.272f;
                string tint=j%2==0?Red:Cream;
                var a=V(x,3.49f,-34.93f);var b=V(x,3.20f,-33.64f);
                var w=X*.136f;
                trim.Quad(tint,a-w,b-w,b+w,a+w);trim.Quad(tint,a+w,b+w,b-w,a-w);
                trim.Box(tint,b-Y*.055f,V(.271f,.122f,.067f));
                Gem(trim,tint,b-Y*.108f,.136f,.109f,.032f,10);
                Gem(trim,Lit,b-Y*.211f,.024f);
            }
            SpruceRope(trim,V(-12.45f,3.15f,-28.18f),V(-5.47f,3.15f,-28.18f),.31f,3);
            PaperStars(trim,V(-12.51f,3.19f,-34),V(-12.51f,3.19f,-28.12f),17,.27f,Rose);
            Dressing(stage,"Striped ticket pavilion",trim);
            var cabinet=new Shape();
            Chamfer(cabinet,"Peacock",V(0,.451f,-.161f),V(1.86f,2.55f,.166f),.046f);
            for(int i=-1;i<=1;i+=2){
                Chamfer(cabinet,"Chestnut",V(0,.451f+1.34f*i,-.144f),V(2.02f,.101f,.227f),.024f);
                for(int k=0;k<6;k++)Star(cabinet,Gold,V((.26f+.099f*k)*i,.031f,-.045f),k%2==0?.052f:.028f,4);
                Rod(cabinet,Gold,V(.642f*i,-.573f,.128f),V(.642f*i,-.352f,-.05f),.019f);
            }
            for(int k=-1;k<=1;k+=2){
                cabinet.Box(Gold,V(k*.921f,.451f,-.077f),V(.051f,2.58f,.096f));
                cabinet.Box(Gold,V(0,.451f+k*1.27f,-.104f),V(1.91f,.061f,.129f));
                Rod(cabinet,Gold,V(k*.82f,-.03f,-.028f),V(k*.82f,1.53f,-.028f),.026f);
            }
            cabinet.Box(Coal,V(0,-.28f,-.06f),V(1.21f,.11f,.056f));
            cabinet.Box(Gold,V(0,-.57f,.026f),V(1.29f,.054f,.30f));
            for(int i=0;i<12;i++)Gem(cabinet,Lit,V((i-5.5f)*.136f,1.59f,-.049f),.037f);
            EnamelToy(stage,"Postcard dispenser",O,cabinet);
            Carving(stage,"Printworks",O);
            var counter=RoomCarving(stage,"Booking hall");
            for(int i=0;i<2;i++)
                Carving(counter,"Banquette",V(-12.25f,.019f,-30-i*1.43f),.968f).localRotation=Quaternion.Euler(0,90,0);
            var shutter=Carving(stage,"Shutter",O);
            var roller=Carving(stage,"Print roller",V(0,-.212f,-.008f));
            var seals=new Transform[3];
            var cards=new Transform[3];var prints=new Transform[3];
            for(int j=0;j<3;j++){
                var c=new Shape();
                Chamfer(c,"Paper",O,V(1.55f,1.14f,.045f),.011f);
                c.Box(Gold,Z*.024f,V(1.49f,1.037f,.004f));
                c.Box(Ink,Z*.028f,V(1.467f,1.01f,.005f));
                cards[j]=EnamelToy(stage,"Winter scene",V(0,.796f,-.035f),c);
                Illustration(cards[j],j,Z*.036f,1.432f);
                prints[j]=Instantiate(cards[j],stage,false);
                seals[j]=Carving(prints[j],"Cancellation",V(-.481f,.291f,.047f));
            }
            return (age,mode)=>{
                float f=Mathf.SmoothStep(0,1,age/.72f);
                int chosen=mode==0?2:mode-1;
                // Uncover the new scene while its original image and frame
                // stay at full size. Feed a separate copy through the slot.
                Show(shutter,f<1);
                shutter.localScale=V(1,Mathf.Max(.002f,1-f),1);
                shutter.localPosition=V(0,.796f-.487f*f,.024f);
                float feed=Mathf.SmoothStep(0,1,(age-.47f)/.86f);
                roller.localRotation=Quaternion.Euler(720*feed,0,0);
                float strike=Pulse(age-1.06f,.43f);
                for(int i=0;i<3;i++){
                    Show(seals[i],mode!=0 && age>1.16f);
                    seals[i].localScale=Vector3.one*(.88f+.23f*strike);
                    seals[i].localRotation=Quaternion.Euler(0,0,-16*strike);
                    Show(cards[i],i==chosen);
                    Show(prints[i],mode!=0 && i==chosen && age>.47f);
                    // First feed flat through the slot, then tip into the tray.
                    // Keep the upper edge below the key throughout the lift.
                    float tilt=Mathf.SmoothStep(0,1,(feed-.5f)*2);
                    var pitch=Quaternion.Euler(-90+80*tilt,0,0);
                    prints[i].localScale=V(.35f,.35f,.215f);
                    prints[i].localPosition=V(0,-.307f-.035f*tilt,-.271f+.43f*feed);
                    prints[i].localRotation=pitch;
                }
            };
        }
    }
}
