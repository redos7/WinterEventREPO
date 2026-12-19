using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // The wall toys face +Z in their own frames. Architectural pieces use
        // estate metres so they can share lintels, eaves and window mullions.
        Transform Dressing(Transform stage,string name,Shape s)
        {
            var turn=Quaternion.Inverse(stage.localRotation);
            var part=EnamelToy(stage,name,turn*-stage.localPosition,s);
            part.localRotation=turn;
            return part;
        }

        static void Tie(Shape s,Vector3 c,float size,string silk)
        {
            foreach(int side in new[]{-1,1})
            {
                var dir=X*side;
                Vector3 P(float u,float y,float d)=>c+(dir*u+Y*y+Z*d)*size;
                // Two folded satin loops, a dark inside crease and swallowtail ends.
                Sweep(s,silk,P(0,0,0),V(0,.14f,.14f)*size,P(.54f,.12f,0),Y,.195f*size,.095f*size,.32f,.94f);
                Sweep(s,silk,P(.54f,.12f,0),-Y*.16f*size,P(0,0,0),Y,.157f*size,.088f*size,.94f,.18f);
                Rod(s,Gold,P(.54f,.30f,0),P(.54f,-.05f,0),.014f*size,-1,6);
                var a=P(.013f,0,0);var b=P(.17f,.01f,0);
                for(int i=1;i<=9;i++){
                    float t=i/9f, u=t*.34f+.067f*Mathf.Sin(t*6);
                    var f=P(u,-t*.74f,.03f+.12f*Mathf.Sin(t*4));
                    var g=P(u+.195f,-t*.74f+(i==9?.10f:0),.05f+.12f*Mathf.Sin(t*4));
                    s.Quad(silk,a,f,g,b);s.Quad(silk,b,g,f,a);
                    Rod(s,Gold,a,f,.009f*size,-1,4);
                    a=f;b=g;
                }
            }
            Bead(s,silk,c+Z*(.14f*size),.145f*size,.145f*size,.117f*size);
            Star(s,Gold,c+Z*(.26f*size),.093f*size);
        }

        static void SpruceRope(Shape s,Vector3 a,Vector3 b,float drop,int loops=1)
        {
            int n=Mathf.CeilToInt((b-a).magnitude*8);
            Vector3 P(float t)=>Vector3.Lerp(a,b,t)-Y*(drop*Mathf.Abs(Mathf.Sin(Mathf.PI*loops*t)));
            var p=a;
            for(int i=1;i<=n;i++)
            {
                float t=i/(float)n;
                var q=P(t);var v=(p-q).normalized;
                Rod(s,Pine,p,q,.071f,-1,5);
                var axis=Vector3.Cross(v,Y).normalized;
                for(int j=0;j<5;j++)
                {
                    float u=j*Tau/5+i*2.4f;
                    var f=Y*Mathf.Sin(u)+axis*Mathf.Cos(u);
                    Rod(s,j==0?Pine:j%2==1?"Fir tips":"Fir shade",q,q+v*.20f+f*(.13f+.05f*Wave(i*4+j)),.08f,0,5);
                }
                if(i%2==0){
                    var bulb=q-Y*.135f+axis*.077f;
                    Gem(s,i%6==0?Red:Lit,bulb,.047f,.069f,.047f,6);
                    if(i%6==0)Gem(s,Gold,bulb-Y*.047f,.019f);
                }
                p=q;
            }
        }

        static void FirTree(Shape s,Vector3 p,float height,bool snowy)
        {
            Rod(s,"Caramel",p,p+Y*height*.6f,.07f*height,.045f*height,6);
            for(int k=0;k<4;k++){
                float w=(.31f-.046f*k)*height;
                var q=p+Y*(height*(.13f+k*.17f));
                var tip=q+Y*height*.37f;
                // Stagger scalloped branch skirts. Irregular snow lips sit on
                // top of the boughs and leave the darker undersides exposed.
                Vector3 Bough(int i,float lift,float shrink)
                {
                    int j=i%20;
                    float spread=(j%2==0?1:.72f)*(.93f+.13f*Wave(j*31+k*7));
                    var ray=Orbit(j*Tau/20+k*.396f+height);
                    return q+ray*w*spread*shrink+Y*(height*(lift+(j%2)*.056f+.024f*Wave(k+j*3)));
                }
                for(int i=0;i<20;i++){
                    var a=Bough(i,0,1);var b=Bough(i+1,0,1);
                    var shade=i%4==0?"Fir tips":i%2==0?"Fir shade":Pine;
                    s.Tri(shade,a,tip,b);
                    s.Tri("Fir shade",a,b,q+Y*.026f*height);
                    if(!snowy)continue;
                    var u=Bough(i,.039f,.948f);var v=Bough(i+1,.039f,.948f);
                    var d=Bough(i,.069f,.891f);var e=Bough(i+1,.069f,.891f);
                    s.Quad(Down,u,d,e,v);
                    s.Tri(Down,d,tip+Y*height*.025f,e);
                }
                if(!snowy)for(int i=0;i<6;i++)Gem(s,(k+i)%2==0?Red:Lit,Bough(i*4,.016f,1),.028f*height,.032f*height,.028f*height,5);
            }
            if(!snowy)Star(s,Lit,p+Y*height,.119f*height);
        }

        static void Candy(Shape s,Vector3 a,Vector3 b,float radius)
        {
            var dir=(b-a).normalized;
            var u=Vector3.Cross(dir,Mathf.Abs(dir.y)>.93f ? X : Y).normalized;
            var v=Vector3.Cross(dir,u);
            int n=Mathf.CeilToInt((b-a).magnitude/(radius*.57f));
            Vector3 P(int j,int i){
                float t=(i+j*.54f)*Tau/16;
                return Vector3.Lerp(a,b,j/(float)n)+(u*Mathf.Cos(t)+v*Mathf.Sin(t))*radius;
            }
            for(int j=0;j<n;j++)for(int i=0;i<16;i++)
                s.Quad(i%8<4?Cream:Red,P(j,i),P(j,i+1),P(j+1,i+1),P(j+1,i));
        }

        static void PaperStars(Shape s,Vector3 a,Vector3 b,int count,float drop,string tint)
        {
            var previous=a;
            for(int j=1;j<=count;j++){
                float f=j/(float)count;
                var p=Vector3.Lerp(a,b,f)-Y*(4*drop*f*(1-f));
                Rod(s,Gold,previous,p,.012f,-1,5);
                previous=p;
                if(j==count)break;
                float h=.09f+.21f*Wave(j*2.6f);
                Rod(s,Gold,p,p-Y*h,.006f,-1,4);
                if(j%3==1)Star(s,tint,p-Y*h,.15f,6);
                else{
                    Rod(s,Gold,p-Y*h,p-Y*(h+.05f),.022f);
                    Gem(s,j%3==0?Lit:tint,p-Y*(h+.127f),.078f,.10f,.078f);
                }
            }
        }
        static void Lintel(Shape s,float x,float z,float width,float y,string finish)
        {
            s.Box(finish,V(x,y,z),V(width,.24f,.14f));
            for(int i=-1;i<=1;i+=2)s.Box(Gold,V(x,y+i*.12f,z),V(width+.06f,.029f,.166f));
            for(int j=1;j<width*4;j++){
                var p=V(x-width/2+j*.25f,y,z);
                Star(s,j%2==0?Gold:Lit,p+Z*.074f,.079f,4);
                Star(s,j%2==0?Gold:Lit,p-Z*.074f,.079f,4);
            }
        }
    }
}
