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
            var bones=FoxSkin(fox,true);
            if(greet)ContactShadow(fox,V(.065f,.014f,0),.53f,.42f);
            var head=bones[1];var tail=bones[2];var paw=bones[3];
            return (t,alert)=>{
                // The miniature has its own clock. Petting the courtyard fox
                // must not change its tail, and a late join needs the full pose.
                float age=greet?foxAge:t;
                float pleased=greet?Pulse(age,1.65f):alert;
                float blink=Mathf.Max(Pulse(t%3.8f,.18f),greet?Pulse(age,.76f):0);
                bones[4].localScale=V(1,1-.84f*blink,1);
                float look=12*Mathf.Sin(t*1.4f);
                if(greet && !CabaretNetwork.Online){
                    var delta=Quaternion.Inverse(fox.localRotation)*(visitor-foxAt);
                    float toward=Mathf.Clamp(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,-32,32);
                    look=Mathf.Lerp(look,toward,alert);
                }
                var target=Quaternion.Euler(3*Mathf.Sin(t*2)-9*alert-5*pleased,look,pleased*11);
                head.localRotation=!CabaretNetwork.Online?
                    Quaternion.Slerp(head.localRotation,target,1-Mathf.Exp(-10*Time.deltaTime)):target;
                paw.localRotation=Quaternion.Euler(-24*pleased,0,3*pleased);
                paw.localPosition=SitJoints[3]+Y*(.048f*pleased);
                tail.localRotation=Quaternion.Euler(0,Mathf.Sin(t*3)*(5+3*alert)+Mathf.Sin(age*10)*10*pleased,3*alert);
            };
        }
        readonly Vector3 foxAt=V(6.66f,0,-19.12f);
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
            scenes.Add((court,_=>{
                float delighted=Pulse(foxAge,2.8f);
                // Only a solo visitor can be used as an unambiguous gaze target.
                float alert=CabaretNetwork.Online?delighted:Mathf.Max(Mathf.Clamp01(3-Vector3.Distance(foxAt,visitor)),delighted);
                fox(RoomSeconds,alert);
                Show(wink,delighted>0);wink.localScale=Vector3.one*delighted;wink.localRotation=Quaternion.Euler(0,foxAge*87,0);
            }));
        }
    }
}
