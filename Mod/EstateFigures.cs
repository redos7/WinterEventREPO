using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Turned wooden toys face local +Z. Heads and shoulders pivot on the
        // same pins as the painted collars. Keep all parts below one scale root.
        Action<float,float> Attendant(Transform parent,Vector3 at,float yaw,float size,string coat,bool conductor)
        {
            var basePlate=Child(parent,conductor?"Stationmaster":"Lamplighter",at);
            basePlate.localScale=Vector3.one*size;basePlate.localRotation=Quaternion.Euler(0,yaw,0);
            var body=new Shape();
            Rod(body,Gold,O,Y*.07f,.34f,.31f,16);
            for(int side=-1;side<=1;side+=2){
                var leg=X*(side*.116f);
                Gem(body,Ink,leg+V(0,.14f,.055f),.105f,.079f,.157f);
                Rod(body,Ink,leg+Y*.14f,leg+Y*.45f,.084f,.10f);
                Rod(body,Gold,leg+Y*.39f,leg+Y*.43f,.105f);
                Rod(body,Oak,leg+Y*.44f,leg+Y*.63f,.085f);
                for(int i=0;i<3;i++)Gem(body,Gold,V(side*.073f,.79f+.095f*i,.211f),.024f);
            }
            Rod(body,coat,Y*.5f,Y*.76f,.29f,.20f,16);
            Rod(body,Gold,Y*.49f,Y*.53f,.292f,.281f,16);
            Rod(body,coat,Y*.73f,Y*1.07f,.20f,.255f,16);
            Rod(body,Ink,Y*.66f,Y*.75f,.245f,.228f,16);
            body.Box(Gold,V(0,.71f,.233f),V(.13f,.083f,.032f));
            Rod(body,Cream,Y*1.05f,Y*1.15f,.258f,.153f,16);
            Rod(body,Red,Y*1.09f,Y*1.18f,.212f,.21f,16);
            Rod(body,coat,V(-.236f,1.02f,0),V(-.34f,.79f,.078f),.105f,.079f);
            Rod(body,Gold,V(-.34f,.79f,.078f),V(-.35f,.75f,.09f),.087f);
            Gem(body,Cream,V(-.355f,.714f,.116f),.087f);
            if(!conductor){
                Rod(body,Ink,V(-.355f,.714f,.12f),V(-.355f,.714f,.255f),.02f);
                Rod(body,Gold,V(-.355f,.706f,.255f),V(-.355f,.55f,.255f),.017f);
                Lantern(body,V(-.355f,.28f,.255f),.29f);
            }
            Mount(basePlate,"Painted coat",O,body);
            var head=new Shape();
            Gem(head,Oak,V(0,.207f,-.036f),.265f,.283f,.215f,12);
            Gem(head,Cream,V(0,.174f,.043f),.24f,.226f,.202f,14);
            for(int i=-1;i<=1;i+=2){
                Gem(head,Ink,V(.092f*i,.19f,.223f),.028f,.045f,.021f);
                Gem(head,Lit,V(.092f*i-.006f,.203f,.243f),.008f);
                Gem(head,Red,V(i*.154f,.108f,.173f),.041f,.026f,.033f);
                if(conductor)Rod(head,Oak,V(0,.11f,.256f),V(i*.125f,.101f,.221f),.026f,.005f);
                else Gem(head,Oak,V(i*.222f,.078f,.03f),.069f,.116f,.084f);
            }
            Gem(head,Amber,V(0,.141f,.244f),.04f,.037f,.049f);
            if(conductor){
                Rod(head,Ink,Y*.324f,Y*.368f,.288f,.299f,16);
                Rod(head,coat,Y*.36f,Y*.512f,.255f,.306f,16);
                Rod(head,Gold,Y*.376f,Y*.403f,.272f,.278f,16);
                Star(head,Gold,V(0,.454f,.29f),.056f);
            }else{
                Gem(head,Red,Y*.366f,.262f,.184f,.249f,12);
                Rod(head,Cream,Y*.315f,Y*.387f,.275f,.27f,16);
                Gem(head,Cream,Y*.557f,.085f);
            }
            var face=Mount(basePlate,"Head",Y*1.13f,head);
            var sleeve=new Shape();
            Gem(sleeve,Gold,O,.112f,.086f,.112f);
            Rod(sleeve,coat,O,V(.067f,-.25f,.04f),.098f,.08f);
            Rod(sleeve,Gold,V(.067f,-.25f,.04f),V(.079f,-.30f,.06f),.087f);
            Gem(sleeve,Cream,V(.086f,-.35f,.084f),.087f,.102f,.08f);
            Gem(sleeve,Cream,V(.043f,-.34f,.147f),.041f);
            var arm=Mount(basePlate,"Waving arm",V(.25f,1.018f,0),sleeve);
            return (t,wave)=>{
                face.localRotation=Quaternion.Euler(7*wave,Mathf.Sin(t*1.3f)*16,4*Mathf.Sin(t*2));
                arm.localRotation=Quaternion.Euler(-18,0,8+wave*(106+19*Mathf.Sin(t*11)));
            };
        }

        Action<float,float> Fox(Transform parent,Vector3 at,float yaw,float size,bool greet=false)
        {
            var fox=Child(parent,"Winter fox",at);
            fox.localScale=Vector3.one*size;fox.localRotation=Quaternion.Euler(0,yaw,0);
            var s=new Shape();
            Gem(s,Amber,V(0,.285f,-.105f),.253f,.277f,.29f,12);
            Rod(s,Amber,V(0,.22f,0),V(0,.59f,.086f),.22f,.16f,12);
            Gem(s,Cream,V(0,.44f,.178f),.134f,.20f,.094f);
            Transform paw=null;
            for(int side=-1;side<=1;side+=2){
                var leg=new Shape();
                Rod(leg,Amber,O,V(0,-.21f,.076f),.067f,.052f);
                Rod(leg,Ink,V(0,-.21f,.076f),V(0,-.36f,.112f),.052f,.041f);
                Gem(leg,Ink,V(0,-.365f,.128f),.063f,.063f,.086f);
                var limb=Mount(fox,"Front paw",V(side*.117f,.43f,.102f),leg);
                if(side>0)paw=limb;
                Gem(s,Amber,V(.174f*side,.173f,-.084f),.106f,.152f,.18f,10);
                Gem(s,Ink,V(.185f*side,.047f,.029f),.078f,.044f,.117f);
                Rod(s,Cream,V(.071f*side,.416f,.227f),V(.153f*side,.336f,.232f),.046f,0);
            }
            Rod(s,Pine,V(0,.507f,.073f),V(0,.586f,.076f),.209f,.2f,12);
            Gem(s,Gold,V(.036f,.512f,.274f),.048f);
            Mount(fox,"White bib and paws",O,s);
            var f=new Shape();
            var eyes=new Shape();
            Gem(f,Amber,Y*.165f,.278f,.204f,.225f,16);
            for(int side=-1;side<=1;side+=2){
                float x=side*.177f;
                Rod(f,Amber,V(x,.256f,-.028f),V(x*1.37f,.528f,-.072f),.117f,0,7);
                Rod(f,Ink,V(x,.295f,.031f),V(x*1.31f,.481f,-.047f),.068f,0,6);
                Rod(f,Cream,V(x*.29f,.087f,.14f),V(x*1.76f,.177f,.034f),.107f,0,8);
                Gem(eyes,Ink,V(x*.75f,0,.182f),.034f,.044f,.029f);
                Rod(f,Russet,V(x*.62f,.26f,.177f),V(x*.89f,.258f,.144f),.013f,.006f);
                Gem(f,Cream,V(x*.91f,.131f,.134f),.079f,.051f,.043f);
                for(int i=0;i<3;i++)Rod(f,Cream,V(x*.23f,.111f,.251f),
                    V(x*1.34f,.119f+i*.021f,.234f),.003f,.0008f,4);
                Gem(eyes,Cream,V(x*.75f-.008f,.012f,.21f),.009f);
            }
            Rod(f,Cream,V(0,.113f,.14f),V(0,.109f,.314f),.108f,.044f);
            Gem(f,Ink,V(0,.131f,.316f),.058f,.042f,.05f);
            var head=Mount(fox,"Pricked ears",V(0,.555f,.096f),f);
            var gaze=Mount(head,"Fox eyes",Y*.196f,eyes);
            var plume=new Shape();
            Rod(plume,Amber,O,V(-.274f,.057f,-.05f),.061f,.126f);
            Rod(plume,Amber,V(-.26f,.054f,-.056f),V(-.47f,.121f,.201f),.126f,.151f);
            Rod(plume,Cream,V(-.47f,.12f,.18f),V(-.498f,.33f,.405f),.153f,0);
            var tail=Mount(fox,"Brush",V(0,.137f,-.267f),plume);
            return (t,alert)=>{
                float age=t-foxTime;
                float pleased=greet?Pulse(age,1.65f):alert;
                float blink=Mathf.Max(Pulse(t%3.8f,.18f),greet?Pulse(age,.76f):0);
                gaze.localScale=V(1,1-.93f*blink,1);
                float look=20*Mathf.Sin(t*1.4f);
                if(greet){
                    var delta=Quaternion.Inverse(fox.localRotation)*(visitor-foxAt);
                    float toward=Mathf.Clamp(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,-48,48);
                    look=Mathf.Lerp(look,toward,alert);
                }
                head.localRotation=Quaternion.Slerp(head.localRotation,
                    Quaternion.Euler(3*Mathf.Sin(t*2)-12*alert-7*pleased,look,pleased*16),1-Mathf.Exp(-10*Time.deltaTime));
                paw.localRotation=Quaternion.Euler(-56*pleased,0,9*pleased);
                tail.localRotation=Quaternion.Euler(0,Mathf.Sin(t*3)*(10+7*alert)+Mathf.Sin(age*10)*24*pleased,-7*alert);
            };
        }
        readonly Vector3 foxAt=V(6.38f,0,-18.99f);
        float foxTime=-10;
        void Courtyard()
        {
            var court=Room("Sleigh",foxAt);
            var fox=Fox(court,O,135,.89f,true);
            var wink=Flurry(court,V(0,.76f,0),.56f,.56f,Lit,12);
            // Anchor both ends of the previously free-hanging strings to the ground.
            var stakes=new Shape();
            foreach(int side in new[]{-1,1})foreach(var end in new[]{V(4*side,0,-15.5f),V(7*side,0,-21.5f)}){
                var p=end-foxAt;
                Rod(stakes,Oak,p,p+Y*2.87f,.062f,.045f);
                Rod(stakes,Gold,p,p+Y*.26f,.098f,.077f);
                Lantern(stakes,p+Y*2.84f,.33f);
            }
            Mount(court,"Festoon end posts",O,stakes);
            scenes.Add((court,t=>{
                float delighted=Pulse(t-foxTime,2.8f);
                fox(t,Mathf.Max(Mathf.Clamp01(3-Vector3.Distance(foxAt,visitor)),delighted));
                Show(wink,delighted>0);wink.localScale=Vector3.one*delighted;wink.localRotation=Quaternion.Euler(0,t*87,0);
            }));
        }
    }
}
