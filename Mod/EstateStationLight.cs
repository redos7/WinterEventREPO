using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Keep the glints in the plane of the metal or glass that catches them.
        static void GiltGlint(Reflections r,Vector3 at,Vector3 u,Vector3 v,Color ink,float gain)
        {
            r.Pool(at,u,v,ink,gain*.44f);
            r.Pool(at,u,v*.103f,ink,gain);
            r.Pool(at,u*.095f,v,ink,gain*.86f);
        }

        void StationLight(Reflections r,Parlour p,float age,int mode)
        {
            float t=RoomPhase(.63);
            float open=Window(age,4.19f,.46f,.48f);
            float call=0;
            for(int i=0;i<3;i++)
                call+=Pulse(age-.74f-i*.85f,.35f)+.74f*Pulse(age-1.02f-i*.85f,.23f);
            var clock=p.Stage.localPosition;
            var face=clock+V(0,.584f,.032f);
            var note=mode==2?PolarLight:GoldLight;
            p.Lamp.color=Color.Lerp(Candle,note,open);
            p.Lamp.intensity+=.41f*call;
            r.Pool(clock+V(0,1.44f,-.027f),X*.46f,Y*.44f,GoldLight,.48f*open+.4f*call);
            // The bright edge runs with the minute hand in both directions.
            float spin=Mathf.SmoothStep(0,1,age/4.19f);
            var hand=Arc(150*Mathf.Deg2Rad+2*Tau*(mode==2?-spin:spin));
            for(int i=0;i<36;i++){
                var direction=Arc(i*Tau/36);
                float catchLight=Mathf.Clamp01(12*(Vector3.Dot(direction,hand)-.916f));
                var pin=face+direction*.593f;
                float shine=.68f*open*catchLight*catchLight+.21f*Mathf.Pow(Wave(t*2-i*Tau/18),12);
                GiltGlint(r,pin,X*.096f,Y*.132f,note,shine);
            }
            float angle=Mathf.Sin(RoomPhase(3.8))*(16+7*open)*Mathf.Deg2Rad;
            for(int s=-1;s<=1;s+=2){
                var sill=clock+V(s*.232f,1.395f,.073f);
                Shaft(r,sill,sill+V(s*(.51f+.32f*call),.169f,1.26f),.108f,.53f,note,.124f*open+.242f*call,10+s);
            }
            var bob=clock+V(.748f*Mathf.Sin(angle),-.13f-.748f*Mathf.Cos(angle),-.029f);
            r.Pool(bob,X*.33f,Y*.33f,GoldLight,.28f+.32f*call);
            r.Pool(V(bob.x,.026f,bob.z+.19f),X*.49f,Z*.87f,GoldLight,.22f+.19f*call);

            // Reflection of the locomotive along the two rail heads. Use its
            // live position so the return trip and either stop stay in register.
            float x=rail.Engine.localPosition.x;
            float run=Mathf.Clamp01((2.85f-Mathf.Abs(x))*1.8f);
            for(int s=-1;s<=1;s+=2){
                var railTip=V(x+.71f,1.161f,-28.75f+s*.22f);
                float reach=Mathf.Min(1.83f,4.14f-railTip.x);
                r.Beam(railTip,railTip+X*reach,Z*.024f,Z*.035f,GoldLight,.45f+.51f*run,0);
                r.Flare(railTip+X*.168f,.13f,GoldLight,.31f+.44f*run);
            }
            // The approaching engine paints the opposite cases and the
            // runner through a moving row of carriage windows.
            Project(r,V(x,2.17f,-29.14f),V(x+.36f,.05f,-31.67f),GoldLight,6.2f+3.4f*run,63);
            // Centre of the brass lens on the scaled boiler face.
            var head=rail.Engine.localPosition+V(.551f,.322f,0);
            float beam=Mathf.Clamp01((3.42f-head.x)*2.5f);
            r.Pool(head,Y*.221f,Z*.241f,GoldLight,.68f*beam);
            r.Pool(head,Y*.078f,Z*.08f,SnowLight,.81f*beam);
            Shaft(r,head,head+V(Mathf.Min(2.22f,3.50f-head.x),-.355f,0),.085f,.472f,GoldLight,.256f*beam,6);
            for(int s=-1;s<=1;s+=2){
                var pole=V(s*3.74f,2.174f,-28.76f);
                r.Pool(pole,X*.636f,Y*.766f,GoldLight,.365f);
                Shaft(r,pole,pole+V(-s*.77f,-2.13f,-1.83f),.198f,1.16f,GoldLight,.17f,7+s);
            }
            var signal=rail.Illuminated==4 || rail.Read(5)!=0?JadeLight:BerryLight;
            r.Pool(V(2.02f,2.2f,-29.56f),X*.35f,Y*.35f,signal,.39f+.12f*run);
            for(int i=0;i<9;i++){
                var star=V(-3.12f+i*.86f,2.16f+.08f*Mathf.Sin(i),-27.794f-.012f*i);
                float sparkle=Mathf.Pow(Wave(t*3+i*2.4f),8);
                GiltGlint(r,star,X*.177f,Y*.227f,PolarLight,.11f+.58f*sparkle+.27f*call);
            }

            // Each window projects a split patch across the platform. A train
            // passing behind the fascia lights the gilding and catches both
            // brass bands in the runner, strongest directly under the cab.
            for(int i=-3;i<=3;i++){
                float lane=i*1.15f;
                float pass=Mathf.Clamp01(1-Mathf.Abs(lane-x+.39f)*.75f);
                float power=.155f+.118f*Wave(t-i)+pass*(.32f+.47f*run);
                bool blue=i%2==0 && rail.Illuminated>i/2+2;
                var tint=blue?PolarLight:GoldLight;
                var panel=V(lane,.51f,blue?-29.718f:-29.668f);
                r.Pool(panel,X*.58f,Y*.58f,tint,power+(blue?.18f:0));
                var foot=V(lane,.033f,-29.707f);
                r.Pool(foot-Z*.21f,X*.81f,Z*.84f,tint,power*.59f);
                for(int s=-1;s<=1;s+=2){
                    var from=foot+X*(s*.114f);
                    var to=from+V(-.44f+s*.176f,0,-2.49f);
                    r.Beam(from,to,X*.151f,X*.317f,tint,power*.73f,0);
                    var band=V(lane-.17f,.034f,-30.66f+s*.046f);
                    r.Pool(band,X*.57f,Z*.047f,tint,power*.92f);
                }
            }
        }

        void TicketLight(Reflections r,Parlour p,float age,int mode)
        {
            float t=RoomPhase(.59);
            float punch=rail.PrintAge;
            float strike=Pulse(age-1.06f,.43f);
            var ink=mode==1?BerryLight:mode==2?JadeLight:PolarLight;
            var stage=p.Stage.localPosition;
            var right=p.Stage.localRotation*X;
            var front=p.Stage.localRotation*Z;
            p.Lamp.color=Color.Lerp(Candle,ink,Window(age,1.91f,.54f,.38f)*.62f);
            p.Lamp.intensity+=.35f*strike;

            // A moving line of light on the shutter lip as the print develops.
            float reveal=Mathf.SmoothStep(0,1,age/.72f);
            var edge=stage+Y*(1.276f-.967f*reveal)+front*.056f;
            float shine=Pulse(age,.72f);
            r.Beam(edge-right*.706f,edge+right*.706f,Y*.073f,Y*.073f,ink,shine*.48f,shine*.48f);
            GiltGlint(r,edge+right*(reveal-.5f)*1.32f,right*.37f,Y*.17f,GoldLight,shine*.71f);
            // The corner lamps pick up the sweep and answer the stamp in pairs.
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<5;i++){
                    var stud=stage+right*(s*.77f)+Y*(.287f+.249f*i)+front*.047f;
                    float k=Pulse(age-.128f*(4-i),.35f)+Pulse(age-1.15f-i*.083f,.45f);
                    GiltGlint(r,stud,right*.119f,Y*.14f,ink,.047f+.53f*k);
                }
                var lamp=stage+right*(s*.872f)+Y*1.657f+front*.128f;
                r.Pool(lamp,right*.41f,Y*.41f,GoldLight,.23f+.08f*Wave(t*3+s));
            }
            var tray=stage-Y*.539f+front*.077f;
            r.Pool(tray,right*.683f,front*.26f,GoldLight,.14f+.64f*strike);

            // Light chases from the postcard machine towards the booth. A
            // punched travel ticket starts a second chase out from the press.
            for(int i=0;i<18;i++){
                float x=-12.52f+(i+.5f)*.272f;
                float post=Pulse(age-1.16f-(17-i)*.058f,.56f);
                float ticket=Pulse(punch-.23f*Mathf.Abs(x+9.25f),.61f);
                float glint=Mathf.Pow(Wave(3*t+i*.48f),7);
                var bulb=V(x,2.989f,-33.61f);
                var tint=Color.Lerp(GoldLight,ink,post);
                float wave=Mathf.Max(post,ticket);
                GiltGlint(r,bulb,X*.26f,Y*.347f,tint,.129f+.51f*glint+.61f*wave);
                if(i%4==0){
                    var hit=bulb+V(.184f,-2.94f,1.32f);
                    Shaft(r,bulb,hit,.163f,.902f,tint,.079f+.054f*glint+.16f*wave,i);
                }
            }
            for(int i=0;i<5;i++){
                float x=-11.91f+i*.86f;
                float post=Pulse(age-1.54f-(4-i)*.182f,.79f);
                float ticket=Pulse(punch-.18f-.23f*Mathf.Abs(x+9.25f),.83f);
                float glow=.19f+.081f*Wave(t*3+i*1.49f)+.54f*Mathf.Max(post,ticket);
                var tint=Color.Lerp(GoldLight,ink,post*.87f);
                var stud=V(x,.596f,-33.62f);
                GiltGlint(r,stud,X*.294f,Y*.299f,tint,glow*.85f);
                var top=V(x,.902f,-33.712f);
                r.Beam(top,top-Y*.61f,X*.235f,X*.353f,tint,glow*.79f,0);
                var foot=V(x,.022f,-33.69f);
                r.Pool(foot+Z*.225f,X*.73f,Z*.89f,tint,glow*.69f);
                var runner=foot+(i<2?O:Y*.04f);
                r.Beam(runner,runner+Z*1.86f+X*.21f,X*.216f,X*.337f,tint,glow*.46f,0);
            }
            Project(r,V(-12.89f,3.09f,-31.96f),V(-9.01f,.06f,-31.02f),SnowLight,7.8f+strike,57);
            for(int i=0;i<3;i++){
                var pane=V(-12.73f,2.78f,-32.69f+1.54f*i);
                Shaft(r,pane,pane+V(3.79f,-2.77f,.91f),.74f,1.24f,SnowLight,.119f+.039f*Wave(t+i),i);
            }
            // Cold window light filtered through the waiting-room mullions.
            for(int i=0;i<3;i++)for(int j=0;j<3;j++){
                var a=V(-11.91f,.022f,-33.07f+1.89f*i+.63f*j);
                var b=a+V(3.29f,0,.91f);
                var seam=Vector3.Lerp(a,b,.353f);
                float k=.117f+.039f*Wave(t+i);
                r.Beam(a,seam,Z*.289f,Z*.321f,PolarLight,k,k*.647f);
                var rise=seam.z<-29.73f?Y*.04f:O;
                r.Beam(seam+rise,b+rise,Z*.321f,Z*.38f,PolarLight,k*.647f,0);
            }
        }
    }
}
