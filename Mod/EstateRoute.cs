using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // The repaired shoulder stays covered as the elbow swings. Keep the
        // lantern clear of the face and keep both blades attached to the boots.
        internal Transform Sleeve(Transform person,int outfit,bool skate=false,bool lamp=false)
        {
            var s=new Shape();
            // Bend out from the hip so even the resting cuff clears the pouch.
            var elbow=V(.105f,-.255f,.021f);
            var wrist=elbow+(skate?V(.111f,-.084f,.225f):V(.058f,-.195f,.075f));
            var hand=wrist+(wrist-elbow).normalized*.064f;
            Gem(s,Oak,O,.086f,.104f,.098f,12);
            Rod(s,Oak,O,elbow,.086f,.067f);
            Gem(s,Oak,elbow,.068f);
            Rod(s,Oak,elbow,wrist,.069f,.075f);
            Rod(s,Cream,wrist-.15f*(wrist-elbow),wrist,.078f);
            Gem(s,Red,hand,.051f,.07f,.062f);
            Gem(s,Red,hand+V(-.043f,.025f,.043f),.042f);
            if(lamp){
                Rod(s,Ink,hand-Y*.16f,hand+Y*.45f,.018f);
                Lantern(s,hand+Y*.36f,.235f);
            }
            // The atlas still carries the old mitten print on the trousers.
            // A strapped hip pouch covers it even when the arm is raised.
            string wool=new[]{Pine,Red,Sky,Ink,Oak}[outfit%5];
            var pouch=new Shape();
            var hip=V(.177f,.775f,.02f);
            Rod(pouch,Oak,hip+V(-.03f,.278f,-.048f),hip,.034f);
            pouch.Box(Oak,hip,V(.102f,.195f,.221f));
            pouch.Box(wool,hip+V(.056f,.049f,0),V(.019f,.101f,.22f));
            Gem(pouch,Gold,hip+X*.068f,.019f,.023f,.023f);
            Mount(person,"Post pouch",O,pouch);
            var neck=person.Find("Neck");
            var cap=new Shape();
            if(outfit%3==0){
                // A contrasting band and a stitched wool pompom.
                Gem(cap,wool,V(0,.221f,-.016f),.142f,.119f,.15f,14);
                Rod(cap,Cream,V(0,.182f,-.016f),V(0,.227f,-.016f),.145f,.146f,18);
                Gem(cap,Cream,V(-.024f,.35f,-.024f),.049f);
            }else if(outfit%3==1){
                for(int side=-1;side<=1;side+=2){
                    Gem(cap,wool,V(.118f*side,.112f,-.012f),.037f,.067f,.059f,12);
                    Gem(cap,Gold,V(.15f*side,.112f,-.012f),.012f,.021f,.021f);
                }
                Hoop(cap,wool,V(0,.152f,-.017f),X*.123f,Y*.14f,.012f,22);
            }else{
                Rod(cap,wool,V(0,.174f,-.026f),V(0,.252f,-.026f),.143f,.139f,18);
                Rod(cap,Gold,V(0,.18f,-.026f),V(0,.194f,-.026f),.145f,.144f,18);
                Gem(cap,Ink,V(0,.17f,.103f),.122f,.013f,.087f,12);
                Gem(cap,Gold,V(0,.218f,.115f),.022f,.026f,.01f);
            }
            Mount(neck,"Winter headwear",O,cap);
            if(skate){
                foreach(var bone in new[]{"Left boot","Right boot"}){
                    var skates=new Shape();
                    var boot=V(0,-.435f,.047f);
                    Rod(skates,Gold,boot-Z*.098f,boot+Z*.124f,.013f);
                    Rod(skates,Gold,boot+Z*.124f,boot+Z*.142f+Y*.023f,.013f);
                    for(int j=-1;j<=1;j+=2)Rod(skates,Ink,boot+Z*.06f*j,boot+Z*.06f*j+Y*.051f,.009f);
                    Mount(person.Find(bone),"Skate blade",O,skates);
                }
            }
            var arm=Mount(person,"Wool sleeve",V(.153f,1.303f,-.065f),s);
            arm.localRotation=Quaternion.Euler(0,0,skate?8:6);
            return arm;
        }

        // One pair of runners and shafts, four planted hooves. The neck and
        // head pivot together at the shoulders; the harness stays on the chest.
        internal Transform Sleigh(Transform parent)
        {
            var s=new Shape();
            s.Box(Oak,V(0,.46f,-1.23f),V(1.1f,.15f,1.64f));
            s.Box(Red,V(0,.545f,-1.24f),V(1.11f,.088f,1.64f));
            s.Box(Pine,V(0,.84f,-1.95f),V(1.16f,.66f,.145f));
            s.Box(Gold,V(0,1.17f,-1.95f),V(1.17f,.057f,.15f));
            for(int side=-1;side<=1;side+=2){
                var runner=X*(side*.47f);
                Rod(s,Gold,runner+V(0,.05f,-2.14f),runner+V(0,.05f,-.22f),.049f);
                var p=runner+V(0,.05f,-.22f);
                for(int j=1;j<=10;j++){
                    float a=j*.44f;
                    var q=runner+V(0,.224f-.174f*Mathf.Cos(a),-.22f+.174f*Mathf.Sin(a));
                    Rod(s,Gold,p,q,.048f);p=q;
                }
                for(int j=0;j<3;j++){
                    var foot=runner+V(0,.045f,-.59f-j*.64f);
                    Rod(s,Oak,foot,foot+V(0,.41f,-.13f),.065f);
                }
                s.Box(Red,V(.537f*side,.68f,-1.21f),V(.117f,.42f,1.61f));
                for(int j=0;j<5;j++)Gem(s,Gold,V(0,.69f,-.6f-.28f*j)+X*.599f*side,.023f,.051f,.051f);
                Rod(s,Gold,V(.54f*side,.89f,-2),V(.54f*side,.89f,-.41f),.044f);
                Lantern(s,V(.54f*side,.924f,-.57f),.33f);
                Rod(s,Oak,V(.46f*side,.58f,-.51f),V(.38f*side,.91f,1.35f),.041f);
                Rod(s,Ink,V(.38f*side,.91f,1.35f),V(.246f*side,1.37f,1.29f),.041f);
                for(int j=-1;j<=1;j+=2){
                    var hip=V(side*.181f,1.01f,.85f+j*.445f+side*.045f);
                    var knee=hip+V(0,-.456f,j==1?.036f:-.133f);
                    var fetlock=hip+V(0,-.892f,j==1?-.043f:-.068f);
                    Gem(s,Oak,hip,.174f,.265f,.194f);
                    Rod(s,Oak,hip,knee,.147f,.069f);
                    Gem(s,Ink,knee,.084f);
                    Rod(s,Oak,knee,fetlock,.072f,.057f);
                    Rod(s,Cream,fetlock+Y*.142f,fetlock,.081f,.07f);
                    Rod(s,Ink,fetlock,fetlock+V(0,-.119f,.028f),.079f,.105f);
                }
            }
            Gem(s,Oak,V(0,1.059f,.87f),.357f,.398f,.827f,16);
            Gem(s,Red,V(0,1.269f,.821f),.363f,.218f,.486f,14);
            Rod(s,Ink,V(0,1.299f,.32f),V(.023f,.94f,.114f),.098f,.147f);
            Rod(s,Ink,V(.023f,.94f,.114f),V(.08f,.43f,.148f),.146f,.062f);
            for(int side=-1;side<=1;side+=2){
                var shoulder=V(side*.29f,1.30f,1.267f);
                var low=V(side*.4f,1.047f,-.03f);
                Rod(s,Ink,shoulder,low,.015f);
                Rod(s,Ink,low,V(side*.51f,.934f,-.61f),.015f);
                for(int i=0;i<5;i++){
                    var p=V(side*.6f,.71f,-.605f-i*.319f);
                    for(int j=-1;j<=1;j+=2)Rod(s,Gold,p,p+V(0,j*.074f,.08f),.012f);
                }
            }
            Mount(parent,"Carriage and horse",O,s);
            var horse=new Shape();
            Rod(horse,Oak,O,V(0,.605f,.211f),.291f,.175f,14);
            Rod(horse,Red,Y*.146f+Z*.05f,V(0,.24f,.081f),.274f,.259f,14);
            for(int i=0;i<6;i++)Gem(horse,Ink,V(0,.16f+i*.11f,-.169f+i*.045f),.121f,.153f,.142f);
            Gem(horse,Oak,V(0,.641f,.252f),.202f,.234f,.242f,12);
            Rod(horse,Oak,V(0,.689f,.305f),V(0,.421f,.677f),.167f,.124f,12);
            Rod(horse,Gold,V(0,.488f,.563f),V(0,.463f,.603f),.153f,.145f);
            Gem(horse,Ink,V(0,.409f,.678f),.141f,.124f,.128f);
            Rod(horse,Cream,V(0,.82f,.421f),V(0,.58f,.624f),.053f,.026f);
            for(int i=-1;i<=1;i+=2){
                Rod(horse,Oak,V(.111f*i,.772f,.176f),V(.152f*i,1.056f,.119f),.083f,0,7);
                Gem(horse,Ink,V(.169f*i,.695f,.383f),.043f);
                Gem(horse,Lit,V(.199f*i,.704f,.404f),.013f);
                Gem(horse,Gold,V(.26f*i,.183f,.064f),.055f);
                Rod(horse,Ink,V(.192f*i,.766f,.218f),V(.149f*i,.474f,.581f),.017f);
                Rod(horse,Red,V(.192f*i,.766f,.218f),V(.216f*i,.372f,.037f),.017f);
                Hoop(horse,Gold,V(.153f*i,.474f,.58f),Y*.043f,Z*.043f,.01f,12);
                Gem(horse,Ink,V(.081f*i,.449f,.771f),.022f,.035f,.021f);
            }
            return Mount(parent,"Horse head",V(0,1.21f,1.242f),horse);
        }

        internal void Rink(Transform parent,Func<float,Vector3> circuit)
        {
            var lamps=new Shape();
            for(int i=0;i<6;i++){
                var a=i*Tau/6;
                var at=V(6.72f*Mathf.Cos(a),0,3.07f*Mathf.Sin(a));
                Rod(lamps,Ink,at-Y*.13f,at+Y*1.57f,.058f,.043f);
                Rod(lamps,Gold,at,at+Y*.285f,.104f,.07f);
                Lantern(lamps,at+Y*1.54f,.45f);
            }
            // Fine, broken skate cuts catch the light without another emitter.
            for(int i=0;i<96;i++){
                float a=i*Tau/96;
                if(i%8==0)continue;
                var offset=V(.14f*Mathf.Sin(3*a),.007f,.08f*Mathf.Cos(5*a));
                Rod(lamps,Sky,circuit(a)+offset,circuit(a+.064f)+offset,.009f,.004f,4);
            }
            Mount(parent,"Pond lanterns and skate marks",O,lamps);
        }

        // Reuse the Meshy muzzle, eyes, neck and coat. The old outstretched
        // feet were fused to the tail. Each leg now has its own knee and foot.
        internal Action<float> Runner(Transform parent,RouteModels models)
        {
            var runner=Child(parent,"Fox stride",O);
            runner.localScale=Vector3.one*1.54f;
            Transform head;
            if(models!=null && models.Has("route_fox")){
                var coat=models.Place("route_fox",runner,O,Quaternion.identity,Vector3.one);
                head=coat.transform.Find("Neck");
            }else{
                var body=new Shape();
                Gem(body,Russet,V(0,.278f,0),.086f,.10f,.279f,12);
                Mount(runner,"Winter coat",O,body);
                var face=new Shape();
                Gem(face,Russet,O,.10f,.098f,.12f,12);
                for(int j=-1;j<=1;j+=2){
                    Rod(face,Ink,V(j*.06f,.04f,0),V(j*.078f,.16f,-.05f),.042f,0,6);
                    Gem(face,Ink,V(j*.045f,.013f,.103f),.016f);
                }
                Rod(face,Cream,V(0,-.022f,.063f),V(0,-.03f,.165f),.053f,.025f);
                Gem(face,Ink,V(0,-.021f,.165f),.024f);
                head=Mount(runner,"Muzzle",V(0,.294f,.25f),face);
            }
            var brush=new Shape();
            Rod(brush,Russet,O,V(0,-.043f,-.134f),.05f,.079f,12);
            Gem(brush,Russet,V(0,-.045f,-.139f),.08f,.08f,.092f,12);
            var tail=Mount(runner,"Brush base",V(0,.282f,-.163f),brush);
            var tip=new Shape();
            Rod(tip,Russet,O,V(0,-.057f,-.132f),.08f,.067f,12);
            Rod(tip,Cream,V(0,-.057f,-.132f),V(0,-.061f,-.212f),.067f,.041f);
            Rod(tip,Cream,V(0,-.061f,-.212f),V(0,-.042f,-.284f),.041f,0);
            var tuft=Mount(tail,"White tipped brush",V(0,-.045f,-.139f),tip);
            var legs=new Transform[4];var paws=new Transform[4];
            for(int i=0;i<4;i++){
                var thigh=new Shape();
                float bend=i<2?-.03f:.041f;
                var joint=V(0,-.115f,bend);
                Gem(thigh,Russet,O,.048f,.074f,i<2?.046f:.065f,10);
                Rod(thigh,Russet,O,joint,.042f,.026f);
                legs[i]=Mount(runner,"Upper leg",V(i%2==0?.045f:-.045f,.254f,i<2?.164f:-.144f),thigh);
                var paw=new Shape();
                var toe=V(0,-.119f,-bend);
                Rod(paw,Ink,O,toe,.024f,.015f);
                Gem(paw,Ink,toe+Z*.013f,.023f,.02f,.042f);
                paws[i]=Mount(legs[i],"Paw",joint,paw);
            }
            return phase=>{
                for(int i=0;i<4;i++){
                    float a=phase+(i%2)*.39f+(i<2?0:Mathf.PI);
                    legs[i].localRotation=Quaternion.Euler(47*Mathf.Sin(a),0,0);
                    paws[i].localRotation=Quaternion.Euler(Mathf.Clamp((i<2?54:-51)*Mathf.Max(0,-Mathf.Cos(a)),
                        -64-47*Mathf.Sin(a),64-47*Mathf.Sin(a)),0,0);
                }
                tail.localRotation=Quaternion.Euler(16+11*Mathf.Cos(phase),12*Mathf.Sin(phase*.5f),0);
                tuft.localRotation=Quaternion.Euler(8*Mathf.Cos(phase-1),13*Mathf.Sin(phase*.5f-.8f),0);
                head.localRotation=Quaternion.Euler(-12+6*Mathf.Sin(phase),-12,0);
            };
        }
    }
}
