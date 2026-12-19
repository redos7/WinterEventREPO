using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static readonly Vector3 BoothMoon=V(.384f,2.048f,-1.315f);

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
                float veil=1.44f+.235f*Mathf.Sin(2*x-.5f)+.116f*Mathf.Sin(4.71f*x);
                float fold=.44f+.28f*Wave(14*x)+.22f*Wave(33*x)+.06f*Wave(126*x);
                for(int j=0;j<h;j++){
                    float y=(j+.5f)/h*2.78f;
                    var colour=Color.Lerp(new Color32(61,95,142,255),new Color32(12,16,54,255),Mathf.SmoothStep(0,1,(y-.5f)/1.76f));
                    float d=y-veil;
                    float glow=fold*Mathf.Exp(-Mathf.Abs(d)*(d<0?13:3.9f));
                    colour+=new Color(.015f,.44f,.305f)*glow;
                    colour+=new Color(.23f,.088f,.27f)*Mathf.Exp(-6*Mathf.Abs(d-.28f))*fold;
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
                var p=V(-1.63f+3.26f*(i*.618034f%1),.84f+1.65f*(i*.413f%1),-1.303f);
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

        void BoothDrapes(Transform stage)
        {
            var s=new Shape();
            foreach(int side in new[]{-1,1}){
                Vector3 Fold(int j,int k){
                    float t=j/20f,u=k/32f,spread=.222f+.54f*Mathf.Abs(t-.425f)+.33f*Mathf.Pow(t,5);
                    return V(side*(1.94f-u*spread),.058f+2.645f*t,-.823f+(.023f+spread*.085f)*Mathf.Sin(u*Tau*5.5f));
                }
                for(int j=0;j<20;j++){
                    for(int k=0;k<32;k++){
                        var a=Fold(j,k);var b=Fold(j,k+1);var c=Fold(j+1,k+1);var d=Fold(j+1,k);
                        string colour=k==31 || j==0?Gold:k%6<3?Velvet:Red;
                        if(side<0)s.Quad(colour,a,b,c,d);else s.Quad(colour,d,c,b,a);
                    }
                }
                Tie(s,V(1.708f*side,1.18f,-.72f),.269f,Gold);
                var cord=V(1.642f*side,1.18f,-.715f);
                Rod(s,Gold,cord,cord-Y*.275f,.012f);
                Rod(s,Gold,cord-Y*.275f,cord-Y*.42f,.026f,.066f,12);
                Gem(s,Gold,cord-Y*.275f,.042f);
            }
            SpruceRope(s,V(-1.92f,2.698f,-.70f),V(1.92f,2.698f,-.70f),.164f,3);
            for(int i=-6;i<=6;i++){
                var ball=V(i*.244f,2.418f-.076f*Mathf.Cos(i*2.5f),-.63f);
                Rod(s,Gold,ball,ball+Y*.281f,.006f,-1,5);
                Gem(s,Gold,ball+Y*.058f,.024f);
                if(i%2==0)Star(s,Lit,ball,.069f,6);
                else Gem(s,Red,ball,.062f,.073f,.062f);
            }
            EnamelToy(stage,"Gathered velvet and gold tassels",O,s);
        }

        // All the bulbs stay fixed in their sockets. Only the reflected light
        // and glitter move. The snowfall sits behind the posing guests.
        Action<float,bool> BoothLights(Transform stage,Transform iris)
        {
            var halo=CabinetSprites(stage,"Lantern glow",24,2);
            var star=CabinetSprites(stage,"Glass highlights",20,1);
            var flake=CabinetSprites(stage,"Diorama snow",84,0);
            var spray=CabinetSprites(stage,"Shutter sparks",96,4);
            return (age,visible)=>{
                float wind=age<3?Mathf.SmoothStep(0,1,age/3):age<3.45f?Mathf.SmoothStep(1,0,(age-3)/.45f):0;
                iris.localRotation=Quaternion.AngleAxis(-87*wind,Z);
                if(visible){
                    float t=RoomSeconds;
                    float burst=Pulse(age-3,.32f);
                    var lens=BoothLens+V(.039f,.045f,.061f);
                    halo.Put(lens,.14f+burst*1.18f,PolarLight,.12f+burst*.43f);
                    star.Put(lens,.088f+burst*1.44f,Color.white,.41f+burst*.59f,9);
                    halo.Put(BoothMoon+Z*.054f,.91f,GoldLight,.26f);
                    for(int i=0;i<84;i++){
                        float x=-1.69f+3.38f*(i*.618034f%1);
                        float y=2.65f*Mathf.Repeat(i*.393f-t*(.039f+.044f*Wave(i*12)),1);
                        flake.Put(V(x+.065f*Mathf.Sin(t*1.7f+i),y,-1.091f),.017f+.026f*Wave(i*37),
                            SnowLight,.38f+.52f*Wave(t*1.46f+i),i*93+t*21);
                    }
                    for(int sign=-1;sign<=1;sign+=2){
                        halo.Put(BoothLamp(sign)+Z*.14f,.848f,GoldLight,.42f);
                        for(int i=1;i<=6;i++){
                            var p=BoothBulb(sign,i)+Z*.044f;
                            float value=age<3?Mathf.Clamp01(2*age-i+1):.226f+.056f*Wave(2.9f*t-i*.73f);
                            halo.Put(p,.186f+value*.113f,GoldLight,value*.54f+.08f);
                            star.Put(p,.194f+.18f*burst,Color.white,Mathf.Max(value-.31f,burst),13);
                        }
                        if(age>=3 && age<4.35f){
                            for(int i=0;i<48;i++){
                                float u=(age-3)/(1.11f+.24f*Wave(i*15));
                                float a=i*2.4f,r=.49f+Wave(i*7)*.91f;
                                var p=V(sign*(1.86f+r*Mathf.Cos(a)*u*1.54f),2.51f+u*(3.22f+1.46f*r*Mathf.Sin(a)-4.02f*u),1.86f+u*.62f);
                                spray.Put(p,(.063f+.077f*Wave(i*3))*(1-u),i%3==0?PolarLight:GoldLight,1-u,200*u+i*47);
                            }
                        }
                    }
                    for(int i=0;i<3;i++){
                        float on=age>=i && age<3.12f?1:.12f;
                        var at=V((i-1)*.123f,2.515f,1.914f);
                        halo.Put(at,.279f,on==1?GoldLight:SnowLight,on);
                        star.Put(at,.296f,Color.white,on);
                    }
                }
                halo.Draw();star.Draw();flake.Draw();spray.Draw();
            };
        }
    }
}
