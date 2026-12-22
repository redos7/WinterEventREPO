using System;
using System.Collections.Generic;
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
    }
}
