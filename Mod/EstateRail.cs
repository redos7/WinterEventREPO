using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        void Tickets()
        {
            var root=Room("Booking window",V(-9.25f,1.245f,-34.30f));
            var frame=new Shape();
            for(int side=-1;side<=1;side+=2){
                var p=V(1.09f*side,0,-.31f);
                Rod(frame,Pine,p,p+Y*1.31f,.061f);
                Rod(frame,Gold,p,p+Y*.12f,.089f,.068f);
                Rod(frame,Gold,p+Y*1.17f,p+Y*1.29f,.068f,.089f);
                Lantern(frame,p+Y*1.31f,.29f);
            }
            frame.Box(Pine,V(0,1.31f,-.31f),V(2.34f,.125f,.17f));
            for(int i=-7;i<=7;i++){
                var p=V(.137f*i,1.246f,-.26f);
                Rod(frame,Gold,p,p-Y*.086f,.014f);
                Gem(frame,i%2==0?Lit:Red,p-Y*.12f,.042f,.068f,.042f);
            }
            Mount(root,"Cashier's grille",O,frame);
            var clerk=Attendant(root,V(-.74f,0,-.32f),16,.57f,Pine,true);
            var s=new Shape();
            s.Box(Cream,O,V(.46f,.201f,.012f));
            for(int side=-1;side<=1;side+=2){
                s.Box(Red,Y*.081f*side+Z*.009f,V(.451f,.015f,.007f));
                for(int i=-2;i<=2;i++)Gem(s,Ink,V(side*.175f,i*.03f,.008f),.007f);
            }
            Star(s,Red,Z*.012f,.069f);
            for(int i=-1;i<=1;i+=2)s.Box(Gold,V(i*.115f,0,.009f),V(.061f,.017f,.008f));
            var paper=Mount(root,"Punched ticket",O,s);
            int previous=rail.Read(0);float last=-10;
            scenes.Add((root,t=>{
                int punched=rail.Read(0);
                if(previous!=punched){previous=punched;last=t;}
                float age=t-Mathf.Max(last,rail.LastPrint);
                float fly=Mathf.SmoothStep(0,1,age/.68f);
                Show(paper,punched!=0);
                paper.localPosition=V(.39f*fly,.15f+.37f*Pulse(age,1.45f)-.13f*fly,.28f+.043f*fly);
                paper.localRotation=Quaternion.Euler(-90+83*Pulse(age,1.45f),12*fly,0);
                clerk(t,Mathf.Max(Pulse(age,2),.42f*Mathf.Clamp01(3-(visitor-root.localPosition).magnitude)));
            }));
        }

        void Icehouse()
        {
            var root=Room("Prism gallery",V(9,0,-31.5f));
            var s=new Shape();
            var rings=new Transform[5];
            for(int i=0;i<5;i++){
                var p=i==0?V(-3.54f,0,-1.30f):i==4?V(2,0,-2.58f):hall.RailStations[i]-root.localPosition-Y*1.2f;
                Hoop(s,Gold,p+Y*.83f,X*.316f,Z*.316f,.023f,24);
                for(int k=0;k<8;k++){
                    var dir=Orbit(k*Tau/8);
                    Rod(s,Mint,p+Y*.29f+dir*.36f,p+Y*.83f+dir*.275f,.034f,.014f,6);
                }
                var ring=new Shape();
                Hoop(ring,i==4?Lit:Blue,O,X*.35f,Z*.35f,.018f,24);
                for(int j=0;j<6;j++)Gem(ring,i==4?Lit:Blue,Orbit(j*Tau/6)*.35f,.043f,.071f,.043f);
                rings[i]=Mount(root,"Light received",p+Y*.94f,ring);
            }
            // A freestanding pair of crystal arches at the sides of the optical bench.
            for(int side=-1;side<=1;side+=2){
                var p=X*(2.99f*side);
                for(int i=-1;i<=1;i+=2)Rod(s,Sky,p+Z*(i*3.06f),p+Z*(i*3.06f)+Y*2.58f,.102f,.063f,6);
                var a=p+V(0,2.58f,-3.06f);
                for(int j=1;j<=22;j++){
                    float u=j/22f;
                    var b=p+V(0,2.58f+.47f*Mathf.Sin(Mathf.PI*u),6.12f*u-3.06f);
                    Rod(s,Sky,a,b,.062f);
                    Rod(s,j%3==0?Blue:Mint,b,b-Y*(.13f+.34f*Wave(j*4)),.065f,0,5);
                    a=b;
                }
            }
            Mount(root,"Fluted glacier",O,s);
            var glints=Flurry(root,V(2,1.5f,-2.58f),.54f,1.03f,Lit,20);
            scenes.Add((root,t=>{
                for(int i=0;i<5;i++){
                    Show(rings[i],rail.Illuminated>=i);
                    rings[i].localRotation=Quaternion.Euler(0,55*t+60*i,0);
                }
                Show(glints,rail.Illuminated==4);
                glints.localRotation=Quaternion.Euler(0,49*t,0);
                glints.localPosition=V(2,1.46f+.17f*Wave(3*t),-2.58f);
            }));
        }

        void Station()
        {
            var root=Room("Dispatch",V(0,0,-28.75f));
            var s=new Shape();
            for(int i=-1;i<=1;i++)
                Rod(s,Gold,V(i*4.08f,3.38f,.83f),V(i*4.08f,3.38f,1.26f),.033f);
            Garland(s,V(-4.08f,3.38f,.86f),V(0,3.39f,.86f),.29f,Lit);
            Garland(s,V(0,3.39f,.86f),V(4.08f,3.38f,.86f),.29f,Lit);
            for(int i=-1;i<=1;i+=2){
                var p=X*(i*3.74f)+Y*2.174f;
                Lantern(s,p,.48f);
                for(int k=0;k<3;k++)s.Box(Gold,V(i*3.74f,1.25f+.235f*k,-.64f),V(.71f,.042f,.066f));
            }
            // Front fascia of the exhibition railway, with three route lamps.
            for(int i=-3;i<=3;i++){
                var centre=V(i*1.15f,.51f,-.844f);
                s.Box(Pine,centre,V(1.06f,.65f,.077f));
                for(int side=-1;side<=1;side+=2){
                    s.Box(Gold,centre+Y*.30f*side-Z*.044f,V(1.01f,.028f,.03f));
                    s.Box(Gold,centre+X*.49f*side-Z*.044f,V(.028f,.598f,.03f));
                }
                if(i%2!=0)Star(s,Gold,centre-Z*.054f,.19f,8);
                else Hoop(s,Gold,centre-Z*.054f,X*.16f,Y*.16f,.029f,20);
            }
            var signals=new Transform[3];
            for(int i=0;i<3;i++){
                var lamp=new Shape();Gem(lamp,Blue,O,.126f,.126f,.052f);
                signals[i]=Mount(root,"Prism repeater",V((i-1)*2.3f,.51f,-.909f),lamp);
            }
            var stand=V(2.02f,1.04f,-.658f);
            Rod(s,Ink,stand,stand+Y*1.32f,.043f);
            Rod(s,Gold,stand,stand+Y*.15f,.137f,.077f);
            Gem(s,Ink,stand+Y*1.16f,.174f,.217f,.087f);
            Mount(root,"Semaphore post",O,s);
            var arm=new Shape();arm.Box(Red,X*.304f,V(.61f,.122f,.047f));
            arm.Box(Cream,X*.49f,V(.094f,.129f,.051f));
            var blade=Mount(root,"Clear to depart",stand+Y*1.16f,arm);
            Transform Signal(string color){
                var light=new Shape();Gem(light,color,O,.107f,.107f,.061f);
                return Mount(root,color,stand+V(0,1.16f,-.085f),light);
            }
            var stop=Signal(Ruby);var go=Signal(Mint);
            var master=Attendant(root,V(3.78f,1.09f,-2.55f),-85,.47f,Sky,true);
            var pulse=Flurry(root,V(3.45f,1.51f,-2.35f),.32f,.53f,Lit,14);
            var steam=Flurry(root,O,.25f,.53f,Blue,25);
            // Keep the wheels on the rails and the chimney below the 1.91 m portal lintel.
            var train=rail.Engine;
            var bounds=train.GetComponent<MeshFilter>().sharedMesh.bounds;
            float scale=Mathf.Min(1,.73f/bounds.size.y);
            train.localScale=Vector3.one*scale;
            var stack=V(bounds.size.x*.31f,bounds.max.y,0)*scale;
            scenes.Add((root,t=>{
                float age=rail.Age(4);
                bool ready=rail.Illuminated==4 || rail.Read(5)!=0;
                for(int i=0;i<3;i++)Show(signals[i],rail.Illuminated>i+1);
                Show(stop,!ready);Show(go,ready);
                blade.localRotation=Quaternion.RotateTowards(blade.localRotation,Quaternion.Euler(0,0,ready?50:0),Time.deltaTime*120);
                master(t,age<12?1:ready?.48f:0);
                Show(pulse,age<2);pulse.localScale=Vector3.one*Pulse(age,2);
                Show(steam,age<12.1f);
                steam.localPosition=train.localPosition-root.localPosition+stack+Y*(.11f*Wave(t*8));
                steam.localRotation=Quaternion.Euler(0,87*t,0);
            }));
        }

        void Keeper()
        {
            var root=Room("Watchmaker",V(0,0,-38.99f));
            var village=rail.Village;
            var keeper=Attendant(village,V(-.39f,.13f,.425f),37,.168f,Red,false);
            var fox=Fox(village,V(.36f,.13f,.43f),-34,.21f);
            var s=new Shape();
            for(int i=-1;i<=1;i+=2){
                var at=V(i*2.85f,0,-1.95f);
                Rod(s,Oak,at,at+Y*1.85f,.126f,.067f);
                Rod(s,Gold,at,at+Y*.21f,.228f,.147f);
                Lantern(s,at+Y*1.81f,.62f);
                Garland(s,at+Y*1.78f,V(i*.12f,2.88f,-2.38f),.33f,Lit);
            }
            Rod(s,Gold,V(0,2.88f,-2.38f),V(0,2.88f,-2.55f),.14f);
            // Brass pilasters follow the faceted wooden drum.
            for(int i=0;i<16;i++){
                var dir=Orbit(i*Tau/16);
                Rod(s,Gold,dir*.79f+Y*.27f,dir*.677f+Y*.92f,.018f);
                Gem(s,Mint,dir*.806f+Y*.28f,.036f);
            }
            var atKey=V(0,.61f,1.18f);
            Rod(s,Gold,atKey-Z*.56f,atKey,.053f);
            Mount(root,"Lantern court",O,s);
            var wheel=new Shape();
            Hoop(wheel,Gold,O,X*.31f,Y*.31f,.028f,28);
            for(int j=0;j<12;j++){
                var a=Arc(Tau*j/12);
                Rod(wheel,Gold,a*.30f,a*.356f,.028f);
                if(j%3==0)Gem(wheel,Blue,a*.31f,.046f);
            }
            var key=Mount(root,"Winding gear",atKey,wheel);
            var snow=Flurry(root,Y*1.36f,.87f,.95f,Blue,64);
            scenes.Add((root,t=>{
                float age=rail.Age(6);
                bool active=age<12;
                keeper(t,active?1:0);fox(t,active?1:0);
                key.localRotation=Quaternion.Euler(0,0,-360*Mathf.SmoothStep(0,1,age/2));
                Show(snow,active);
                if(active){
                    snow.localRotation=Quaternion.Euler(0,-age*66,0);
                    snow.localPosition=Y*(1.34f+.12f*Wave(age*2));
                    snow.localScale=Vector3.one*Mathf.Clamp01(Mathf.Min(age,12-age)*2);
                }
            }));
        }
    }
}
