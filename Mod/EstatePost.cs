using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        void Observatory()
        {
            var root=Room("Orrery",V(17,3.79f,-10.75f));
            var frame=new Shape();
            Rod(frame,Gold,O,Y*1.78f,.042f);
            Rod(frame,Ink,Y*1.51f,Y*1.72f,.064f,.24f);
            Gem(frame,Lit,O,.205f);
            for(int i=0;i<16;i++)Rod(frame,Gold,Arc(i*Tau/16)*.16f,Arc(i*Tau/16)*(i%2==0?.4f:.28f),.042f,0);
            // The eyepiece turns on a brass saddle, above three tripod legs.
            Rod(frame,Gold,V(.35f,-2.40f,.06f),V(.35f,-2.25f,.06f),.145f,.106f);
            for(int j=-1;j<=1;j+=2){
                var p=V(.1f+j*2.07f,-1.86f,2.89f);
                Rod(frame,Gold,p-Y*1.08f,p+Y*1.08f,.031f);
                for(int k=-1;k<=1;k+=2)Star(frame,Lit,p+Y*k*1.02f,.096f,4);
            }
            Mount(root,"Solar axis and chart mounts",O,frame);
            var axes=new Transform[3];
            var targets=new[]{V(-1.55f,-2.34f,2.84f),V(-.42f,-1.71f,2.84f),V(.31f,-1.11f,2.84f)};
            for(int i=0;i<3;i++){
                var orbit=new Shape();
                float r=.61f+.41f*i;
                Hoop(orbit,Gold,O,X*r,Z*r,.019f,48);
                Rod(orbit,Gold,O,X*r,.014f);
                Gem(orbit,i==0?Ruby:i==1?Blue:Mint,X*r,.102f+.021f*i);
                if(i==2)Hoop(orbit,Gold,X*r,X*.222f,(Z+Y*.53f)*.199f,.018f,24);
                for(int k=1;k<12;k++)Gem(orbit,k%3==0?Lit:Gold,Orbit(Tau*k/12)*r,.035f);
                axes[i]=Mount(root,"Planetary drive",O,orbit);
            }
            var reticle=new Shape();
            Hoop(reticle,Lit,O,X*.21f,Y*.21f,.014f);
            for(int j=0;j<4;j++)Rod(reticle,Lit,Arc(j*Tau/4)*.163f,Arc(j*Tau/4)*.26f,.016f);
            var aim=Mount(root,"Chart index",targets[0],reticle);
            var dust=Flurry(root,-Y*.92f,1.58f,1.86f,Blue,54);
            var atlas=new Shape();Star(atlas,Blue,O,.094f,4);
            var marker=Mount(root,"Atlas marker",V(1.55f,-2.32f,2.22f),atlas);
            scenes.Add((root,t=>{
                // MoveTowardsAngle can return the same bearing in either revolution.
                float angle=Mathf.Clamp(Mathf.DeltaAngle(0,post.Bearing)/36+2,0,2);
                aim.localPosition=angle<1?Vector3.Lerp(targets[0],targets[1],angle):Vector3.Lerp(targets[1],targets[2],angle-1);
                aim.localRotation=Quaternion.Euler(0,0,t*24);
                for(int i=0;i<3;i++)axes[i].localRotation=Quaternion.Euler(16-i*10,post.Bearing,i*11-11)*Quaternion.Euler(0,t*(35-i*12)+i*110,0);
                float flare=Pulse(post.Age(6),MidnightPost.ShowerDuration);
                Show(dust,flare>0);dust.localScale=Vector3.one*flare;dust.localRotation=Quaternion.Euler(0,t*40,0);
                Show(marker,post.Read(2)==0);marker.localRotation=Quaternion.Euler(0,0,18*Mathf.Sin(2*t));
            }));
        }

        void Archive()
        {
            var root=Room("Dead letters",V(-16.12f,0,-9.30f));
            var oak=new Shape();
            oak.Box(Oak,V(-1.38f,3.64f,1.10f),V(4.30f,.70f,.28f));
            for(int j=-1;j<=1;j+=2){
                Rod(oak,Gold,V(-1.38f+j*1.82f,3.24f,1.09f),V(-1.38f+j*1.82f,3.66f,1.09f),.059f);
                Rod(oak,Gold,V(-1.38f+j*2.19f,3.97f,1.06f),V(-1.38f,4.46f,1.06f),.043f);
            }
            Star(oak,Lit,V(-1.38f,4.18f,1.06f),.179f,8);
            for(int j=-1;j<=1;j+=2){
                var p=V(-1.38f+j*2.82f,.16f,1.01f);
                Rod(oak,Oak,p-Y*.16f,p+Y*3.12f,.10f);
                Lantern(oak,p+Y*3.12f,.38f);
            }
            // A slotted fascia keeps the accepted seals visible from the doorway.
            oak.Box(Pine,V(0,.439f,-.552f),V(3.23f,.269f,.064f));
            for(int i=-1;i<=1;i++)Hoop(oak,Gold,V(i*1.03f,.439f,-.596f),X*.115f,Y*.115f,.015f,20);
            for(int i=0;i<8;i++){
                var p=V(-3.93f+.73f*i,.585f+.65f*((i*3)%4),1.012f);
                oak.Box(Cream,p,V(.42f,.215f,.027f));
                for(int j=-1;j<=1;j+=2)Rod(oak,Gold,p+V(.205f*j,.096f,-.016f),p-Y*.025f-Z*.016f,.009f);
                Gem(oak,Red,p-Z*.021f,.044f,.044f,.015f);
            }
            var pen=V(-2.928f,1.19f,-2.51f);
            Rod(oak,Ink,pen,pen+Y*.143f,.112f,.077f);
            Rod(oak,Gold,pen+Y*.13f,pen+Y*.16f,.083f);
            Rod(oak,Gold,pen,pen+V(-.21f,.71f,0),.014f);
            for(int i=0;i<10;i++){
                var c=pen+V(-.081f-.012f*i,.30f+.04f*i,0);
                for(int j=-1;j<=1;j+=2)Rod(oak,Cream,c,c+V(.068f*j-.018f,.099f,0),.024f,.007f,5);
            }
            Mount(root,"Dispatches and quill",O,oak);
            var paper=new Shape();
            paper.Box(Cream,O,V(.49f,.30f,.018f));
            for(int j=-1;j<=1;j+=2)Rod(paper,Gold,V(j*.24f,.14f,.012f),Z*.012f,.012f);
            Gem(paper,Red,Z*.022f,.062f,.064f,.016f);
            var letter=Mount(root,"Archivist's letter",V(-3.60f,1.36f,-2.54f),paper);
            var gems=new Transform[3];var collars=new Transform[3];
            for(int i=0;i<3;i++){
                float x=(i-1)*1.03f;
                var gem=new Shape();Star(gem,Lit,O,.116f,4);
                gems[i]=Mount(root,"Seal accepted",V(x,.439f,-.607f),gem);
                var ring=new Shape();Hoop(ring,Blue,O,X*.241f,Z*.241f,.018f,24);
                collars[i]=Mount(root,"Seal press",V(x,1.25f,-.4f),ring);
            }
            var notes=Flurry(root,Y*1.41f,.92f,1.1f,Lit,25);
            scenes.Add((root,t=>{
                float lift=Pulse(t-post.LetterRead,3);
                letter.localPosition=V(-3.60f,1.366f+lift*.51f,-2.54f+lift*.22f);
                letter.localRotation=Quaternion.Euler(-90+lift*81,17*lift,0);
                int count=post.Read(3);
                for(int i=0;i<3;i++){
                    Show(gems[i],count>(i==0?1:i==1?0:2));
                    float tap=post.Button==i?Pulse(t-post.LastStamp,.58f):0;
                    Show(collars[i],tap>0 || (count<3 && post.Read(i)==1));
                    collars[i].localScale=Vector3.one*(1+tap*.36f);
                }
                float spark=Pulse(post.Age(4),7);
                Show(notes,spark>0);notes.localScale=Vector3.one*spark;notes.localRotation=Quaternion.Euler(0,55*t,0);
            }));
        }
    }
}
