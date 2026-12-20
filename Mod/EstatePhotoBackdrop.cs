using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static readonly Vector3 BoothMoon=V(.384f,2.048f,-1.315f);
        static float BoothVeil(float x)=>1.44f+.235f*Mathf.Sin(2*x-.5f)+.116f*Mathf.Sin(4.71f*x);
        static Vector3 BoothStar(int i)=>V(-1.63f+3.26f*(i*.618034f%1),.84f+1.65f*(i*.413f%1),-1.303f);
        static Vector3 BoothOrnament(int i)=>V(i*.244f,2.418f-.076f*Mathf.Cos(i*2.5f),-.63f);

        // A continuous painted sky behind the separate layers of the paper village.
        void BoothSky(Transform stage)
        {
            const int w=384,h=256;
            const string sky="Polar night";
            var map=new Texture2D(w,h,TextureFormat.RGBA32,true){name=sky,wrapMode=TextureWrapMode.Clamp};
            owned.Add(map);
            var pixels=new Color32[w*h];
            for(int i=0;i<w;i++){
                float x=(i+.5f)/w*3.88f-1.94f;
                float veil=BoothVeil(x);
                float fold=.44f+.28f*Wave(14*x)+.22f*Wave(33*x)+.06f*Wave(126*x);
                float second=veil+.20f+.13f*Mathf.Cos(3*x+.7f);
                float rim=Mathf.SmoothStep(0,1,Mathf.Abs(x)-.68f);
                for(int j=0;j<h;j++){
                    float y=(j+.5f)/h*2.78f;
                    var colour=Color.Lerp(new Color32(61,95,142,255),new Color32(10,11,47,255),Mathf.SmoothStep(0,1,(y-.5f)/1.76f));
                    float d=y-veil;
                    float glow=fold*Mathf.Exp(-Mathf.Abs(d)*(d<0?13:3.9f));
                    colour+=new Color(.015f,.44f,.305f)*glow;
                    colour+=new Color(.23f,.088f,.27f)*Mathf.Exp(-6*Mathf.Abs(d-.28f))*fold;
                    // A narrow second fold behind the broad green band, and
                    // a blush of window light above the snowy rooftops.
                    colour+=new Color(.05f,.15f,.18f)*Mathf.Exp(-17*Mathf.Abs(y-second))*fold*rim;
                    colour+=new Color(.23f,.095f,.034f)*Mathf.Exp(-6*Mathf.Abs(y-.83f));
                    pixels[j*w+i]=colour;
                }
            }
            map.SetPixels32(pixels);map.Apply(true,true);
            PrintFinish(sky,map,.84f);
            var s=new Shape();
            s.Quad(sky,V(-1.94f,0,-1.342f),V(1.94f,0,-1.342f),V(1.94f,2.78f,-1.342f),V(-1.94f,2.78f,-1.342f));
            s.U[0]=Vector2.zero;s.U[1]=Vector2.right;s.U[2]=Vector2.one;s.U[3]=Vector2.up;
            Mount(stage,sky,O,s);
        }

        void BoothVillage(Transform stage)
        {
            BoothSky(stage);
            var s=new Shape();
            // Join two arcs to leave an open crescent above the space between faces.
            Vector3 Crescent(int i,float bulge){
                float a=Mathf.PI*i/40;
                return BoothMoon+Quaternion.AngleAxis(-24,Z)*V(bulge*Mathf.Sin(a),-.174f*Mathf.Cos(a),0);
            }
            for(int i=0;i<40;i++)
                s.Quad(Lit,Crescent(i,.046f),Crescent(i,.17f),Crescent(i+1,.17f),Crescent(i+1,.046f));
            for(int i=0;i<65;i++){
                var p=BoothStar(i);
                if((p-BoothMoon).sqrMagnitude>.064f)Star(s,i%4==0?Lit:Blue,p,.009f+.022f*Wave(7*i),4);
            }
            for(int layer=0;layer<3;layer++){
                Vector3 Hill(int i)=>V(-1.92f+i*.08f,.904f-.334f*layer+.115f*Mathf.Sin(.25f*i+layer*4)
                    +.049f*Mathf.Cos(.491f*i-layer),-1.295f+.047f*layer);
                for(int i=0;i<48;i++){
                    var a=Hill(i);var b=Hill(i+1);
                    s.Quad(layer==0?GlacierShade:layer==1?Moonstone:Down,a-Y*a.y,b-Y*b.y,b,a);
                    s.Quad(Down,a-Y*.028f+Z*.002f,b-Y*.028f+Z*.002f,b+Z*.002f,a+Z*.002f);
                }
            }
            // Shallow relief, like the little houses in a winter shop window.
            for(int i=-5;i<=5;i++){
                float x=i*.268f,y=.235f+.075f*Mathf.Sin(4*i);
                float w=i==0?.087f:.096f+.022f*Wave(i),h=i==0?.71f:.263f+.24f*Wave(3.83f*i);
                var p=V(x,y,-1.186f);
                var a=p+Y*h;var b=a+Y*(i==0?.39f:w*1.05f);
                string tile=i%3==0?Velvet:i%2==0?"Chestnut":"Peacock";
                var foot=p-Y*y;
                s.Quad(tile,foot-X*w,foot+X*w,a+X*w,a-X*w);s.Tri(tile,a-X*w,a+X*w,b);
                s.Box("Fir shade",V(x,.159f,-1.181f),V(.062f,.244f,.018f));
                foreach(int k in new[]{-1,1}){
                    var corner=a+X*(w*1.16f*k);
                    Rod(s,Down,corner,b,.017f,.017f,6);
                    for(int row=0;row<(h>.37f?2:1);row++){
                        var window=a+V(k*w*.445f,-.094f-row*.117f,.011f);
                        s.Box(Lit,window,V(.04f,.069f,.012f));
                        s.Box(tile,window+Z*.009f,V(.043f,.006f,.005f));
                    }
                }
                if(i==0){
                    s.Ring(Gold,a+V(0,-.257f,.013f),Z,0,.069f,.012f,20);
                    s.Ring(Cream,a+V(0,-.257f,.026f),Z,0,.057f,.012f,20);
                    var clock=a+V(0,-.257f,.041f);
                    Rod(s,Ink,clock,clock+Y*.044f,.005f,-1,5);
                    Rod(s,Ink,clock,clock-X*.032f+Y*.019f,.005f,-1,5);
                    Star(s,Lit,b+Y*.056f,.058f);
                }
            }
            Vector3 Bank(int i)=>V(-1.86f+i*.06f,.169f+.037f*Mathf.Sin(i*.276f)+.026f*Mathf.Cos(i*.549f),-1.139f);
            for(int i=0;i<62;i++){
                var a=Bank(i);var b=Bank(i+1);
                s.Quad(Down,a-Y*a.y,b-Y*b.y,b,a);
                s.Quad(Moonstone,a-Y*.014f+Z*.005f,b-Y*.014f+Z*.005f,b+Z*.005f,a+Z*.005f);
            }
            EnamelToy(stage,"Winter village and crescent",O,s);
            var trees=new Shape();
            foreach(int side in new[]{-1,1}){
                for(int j=0;j<4;j++)
                    FirTree(trees,V(side*(1.12f+j*.207f),.106f,-1.123f),.60f+j*.315f+.16f*Wave(j*7+side),true);
            }
            // The paper trees are a shallow relief. Keep their outer branches
            // behind the curtains and within the timber walls on all three sides.
            for(int i=0;i<trees.V.Count;i++){
                var p=trees.V[i];
                p.x=Mathf.Clamp(p.x,-1.935f,1.935f);
                p.z=-1.123f+(p.z+1.123f)*.375f;
                trees.V[i]=p;
                var n=trees.N[i];n.z/=.375f;trees.N[i]=n.normalized;
            }
            EnamelToy(stage,"Snow laden boughs",O,trees);
            BoothDrapes(stage);
        }

        static Vector3 BoothFold(int side,int row,int column)
        {
            float t=row/20f,u=column/32f,spread=.222f+.54f*Mathf.Abs(t-.425f)+.33f*Mathf.Pow(t,5);
            return V(side*(1.94f-u*spread),.058f+2.645f*t,-.823f+(.023f+spread*.085f)*Mathf.Sin(u*Tau*5.5f));
        }

        // Follow the gold hem vertices, skipping the fold under each bow.
        static Vector3 BoothPearl(int side,int i)=>BoothFold(side,1+2*i+(i>=4?1:0),31)+Z*.006f;

        void BoothDrapes(Transform stage)
        {
            var s=new Shape();
            foreach(int side in new[]{-1,1}){
                Vector3 Fold(int j,int k)=>BoothFold(side,j,k);
                for(int j=0;j<20;j++){
                    for(int k=0;k<32;k++){
                        var a=Fold(j,k);var b=Fold(j,k+1);var c=Fold(j+1,k+1);var d=Fold(j+1,k);
                        string colour=k==31 || j==0?Gold:k%6<3?Velvet:Red;
                        if(side<0)s.Quad(colour,a,b,c,d);else s.Quad(colour,d,c,b,a);
                    }
                }
                for(int i=0;i<8;i++)Gem(s,Lit,BoothPearl(side,i),.012f,.016f,.012f,6);
                Tie(s,V(1.708f*side,1.18f,-.72f),.269f,Gold);
                var cord=V(1.642f*side,1.18f,-.715f);
                Rod(s,Gold,cord,cord-Y*.275f,.012f);
                Rod(s,Gold,cord-Y*.275f,cord-Y*.42f,.026f,.066f,12);
                Gem(s,Gold,cord-Y*.275f,.042f);
            }
            SpruceRope(s,V(-1.92f,2.698f,-.70f),V(1.92f,2.698f,-.70f),.164f,3);
            for(int i=-6;i<=6;i++){
                var ball=BoothOrnament(i);
                Rod(s,Gold,ball,ball+Y*.281f,.006f,-1,5);
                Gem(s,Gold,ball+Y*.058f,.024f);
                if(i%2==0)Star(s,Lit,ball,.069f,6);
                else Gem(s,Red,ball,.062f,.073f,.062f);
            }
            EnamelToy(stage,"Gathered velvet and gold tassels",O,s);
        }

        static void BoothWeather(CabinetBatch halo,CabinetBatch star,CabinetBatch flake,float t)
        {
            // The moon masks the centre of its own glow. Soft light travels
            // along the painted aurora, behind the cut-out stars and hills.
            halo.Put(BoothMoon-Z*.012f,.9f+.08f*Wave(t*.8f),GoldLight,.32f);
            for(int i=0;i<10;i++){
                float x=(i-4.5f)*.33f;
                float light=Wave(1.2f*t-3*x+.62f*Mathf.Sin(2*x+t*.71f));
                var p=V(x,BoothVeil(x)+.08f,-1.331f);
                halo.Put(p,.64f,Color.Lerp(PolarLight,JadeLight,light),.043f+.136f*light*light);
            }
            for(int i=0;i<65;i+=4){
                var p=BoothStar(i);
                if((p-BoothMoon).sqrMagnitude<=.064f)continue;
                float glint=Wave(t*(1.42f+.72f*Wave(i))+i*1.71f);
                glint*=glint*glint;
                star.Put(p+Z*.012f,.087f+.098f*glint,GoldLight,.14f+.63f*glint,11);
            }
            // Both planes are behind the rug's back edge (z = -1.06).
            // Larger, faster crystals drift down the sides of the portrait.
            for(int i=0;i<104;i++){
                bool near=i>=72;
                float offset=i*.618034f%1;
                float x=near ? (i%2==0?-1:1)*(1.18f+.46f*offset) : 3.34f*offset-1.67f;
                float speed=(near?.112f:.048f)+.042f*Wave(i*12);
                float fall=Mathf.Repeat(i*.393f+t*speed,1);
                float drift=.043f*Mathf.Sin(t*1.34f+i)+.027f*Mathf.Sin(t*.65f+4*x);
                float size=(near?.035f:.013f)+(near?.032f:.021f)*Wave(i*37);
                float opacity=(.39f+.48f*Wave(t*1.46f+i))*Window(fall,1,.08f,.14f);
                flake.Put(V(x+drift,2.57f-2.51f*fall,near?-1.084f:-1.24f),size,
                    near?Color.white:SnowLight,opacity,i*93+t*(near?37:17));
            }
        }

        static void BoothTrim(CabinetBatch halo,CabinetBatch star,float t,float age)
        {
            // Chase the hem from the footlights to the valance, then meet
            // above the centre pose just as the shutter opens.
            float warm=Window(age,3.8f,.38f,1.08f);
            for(int side=-1;side<=1;side+=2){
                for(int i=0;i<8;i++){
                    float chase=Pulse(age-.25f*i,.51f);
                    float power=.21f+.09f*Wave(t*1.78f+i+side)+warm*.11f+.34f*chase;
                    halo.Put(BoothPearl(side,i)+Z*.024f,.16f+.13f*power,GoldLight,power);
                }
                float glint=Wave(2.17f*t+side*2.44f);
                var knot=V(side*1.708f,1.18f,-.651f);
                halo.Put(knot,.31f,GoldLight,.15f+.13f*warm);
                star.Put(knot,.16f+.11f*glint,Color.white,.18f+.52f*glint*glint,19);
            }
            for(int i=-6;i<=6;i++){
                float chase=Pulse(age-2.04f-(6-Mathf.Abs(i))*.121f,.46f);
                float gleam=Wave(t*1.89f+i*5);
                bool gilded=i%2==0;
                var p=BoothOrnament(i);
                halo.Put(p+Z*.026f,gilded?.237f:.18f,gilded?GoldLight:BerryLight,
                    .13f+.11f*gleam+.085f*warm+.26f*chase);
                var glint=gilded ? Z*.029f : V(.021f,.032f,.058f);
                star.Put(p+glint,gilded?.131f:.071f,Color.white,.23f+.46f*gleam*gleam+.3f*chase,18);
            }
        }

        // The marquee, lens and sparks are all on the street side of the
        // portrait camera's near plane. Their flash cannot change the print.
        static void BoothMarquee(CabinetBatch halo,CabinetBatch star,CabinetBatch spray,float t,float age,float wind)
        {
            float since=age-3;
            float flash=Pulse(since,.24f);
            var lens=BoothLens+V(.039f,.045f,.061f);
            halo.Put(lens,.14f+flash*1.18f,PolarLight,.12f+flash*.49f);
            star.Put(lens,.088f+flash*1.44f,Color.white,.41f+flash*.59f,9);
            if(age<3.55f){
                float open=Mathf.Clamp01(since/.55f);
                for(int i=0;i<6;i++){
                    var ray=Arc(i*Tau/6-87*Mathf.Deg2Rad*wind+.47f*open);
                    var p=BoothLens+Z*.064f+ray*(.142f+.57f*open);
                    spray.Put(p,.054f+.083f*flash,i%2==0?GoldLight:PolarLight,(.19f+.69f*wind)*(1-open),30);
                }
            }
            for(int side=-1;side<=1;side+=2){
                var lamp=BoothLamp(side)+Z*.153f;
                halo.Put(lamp,.848f+.24f*flash,GoldLight,.42f+.26f*flash);
                for(int i=1;i<=6;i++){
                    // Each tick lights another pair. The reflected wave
                    // travels back from the gable to the two lanterns.
                    var p=BoothBulb(side,i)+Z*.044f;
                    float elapsed=age-(i-1)*.5f;
                    float on=Mathf.SmoothStep(0,1,elapsed/.18f)*Mathf.SmoothStep(1,0,since/.61f);
                    float sparkle=Pulse(elapsed,.39f)+Pulse(since-(6-i)*.081f,.42f);
                    float idle=.21f+.084f*Wave(2.9f*t-i*.73f);
                    float power=Mathf.Lerp(idle,.71f,on)+.29f*sparkle;
                    var colour=i%3==1?BerryLight:i%3==2?SnowLight:GoldLight;
                    halo.Put(p,.195f+power*.16f,Color.Lerp(colour,GoldLight,.36f*on),power*.65f);
                    star.Put(p,.182f+.19f*sparkle,Color.white,.42f*on+.56f*sparkle,13);
                }
                if(since<0 || since>=1.68f)continue;
                for(int i=0;i<32;i++){
                    float dt=since-.005f*i;
                    float life=1.04f+.48f*Wave(i*15);
                    if(dt<=0 || dt>=life)continue;
                    float a=i*2.4f;
                    // A paired fan of embers under gravity. The jets travel
                    // outwards from the sconces, clear of the carved sign.
                    var velocity=V(side*(.49f+1.18f*Mathf.Cos(a)),3.7f+2.28f*Wave(i*7),.49f+.26f*Mathf.Sin(a));
                    var p=lamp+velocity*dt-Y*(4.905f*dt*dt);
                    float bright=Window(dt,life,.065f,life*.44f);
                    spray.Put(p,(.061f+.078f*Wave(i*3))*bright,i%3==0?PolarLight:GoldLight,bright,i*47+side*dt*210);
                }
            }
            for(int i=0;i<3;i++){
                float beat=Pulse(age-i,.36f);
                float on=age>=i && since<.17f?1:.12f;
                var at=V((i-1)*.123f,2.515f,1.914f);
                halo.Put(at,.262f+.155f*beat,on==1?GoldLight:SnowLight,on*.83f);
                star.Put(at,.217f+.144f*beat,Color.white,on*(.67f+.33f*beat));
            }
        }

        Action<float,bool> BoothLights(Transform stage,Transform iris)
        {
            // Fixed batches, shared sprite sheets and no additional lights.
            // Sky + trim + marquee maxima are 11+31+18 halos and 17+15+16 glints.
            var halo=CabinetSprites(stage,"Lantern glow",60,2);
            var star=CabinetSprites(stage,"Glass highlights",48,1);
            var flake=CabinetSprites(stage,"Diorama snow",104,0);
            var spray=CabinetSprites(stage,"Shutter sparks",70,4);
            return (age,visible)=>{
                float wind=age<3?Mathf.SmoothStep(0,1,age/3):Mathf.SmoothStep(1,0,(age-3)/.45f);
                iris.localRotation=Quaternion.AngleAxis(-87*wind,Z);
                if(visible){
                    float t=RoomSeconds;
                    BoothWeather(halo,star,flake,t);
                    BoothTrim(halo,star,t,age);
                    BoothMarquee(halo,star,spray,t,age,wind);
                }
                halo.Draw();star.Draw();flake.Draw();spray.Draw();
            };
        }
    }
}
