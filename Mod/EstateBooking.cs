using System;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static void UniformTrim(Shape body)
        {
            // Braided epaulettes and the brass chain loop of a pocket watch.
            for(int sign=-1;sign<=1;sign+=2)
            {
                Gem(body,Gold,V(.253f*sign,1.046f,0),.113f,.049f,.133f);
                for(int k=-2;k<=2;k++)
                    Rod(body,Gold,V(.328f*sign,1.043f,k*.038f),V(.34f*sign,.982f,k*.044f),.009f,-1,5);
                Rod(body,Gold,V(sign*.125f,.746f,.193f),V(sign*.145f,1.055f,.209f),.009f,-1,6);
                Gem(body,Red,V(sign*.071f,1.072f,.213f),.081f,.051f,.047f);
            }
            Gem(body,Gold,V(0,1.075f,.254f),.036f);
            for(int i=0;i<=14;i++)
            {
                float f=i/14f;
                Gem(body,Gold,V(.076f+.164f*f,.985f-.134f*f-.061f*Mathf.Sin(f*Mathf.PI),.236f-.142f*f*f),.012f);
            }
            body.Ring(Gold,V(.19f,.836f,.156f),V(.58f,0,1),0,.052f,.026f,16);
            body.Ring(Cream,V(.19f,.836f,.156f),V(.58f,0,1),0,.037f,.03f,16);
        }

        static void CapTrim(Shape head,bool spectacles)
        {
            Gem(head,Ink,V(0,.328f,.212f),.25f,.024f,.134f,18);
            Rod(head,Gold,Y*.496f,Y*.514f,.307f,.307f,20);
            Rod(head,Ink,Y*.514f,Y*.526f,.306f,.29f,20);
            for(int i=-1;i<=1;i+=2)
            {
                Gem(head,Gold,V(i*.273f,.366f,.068f),.03f);
                Gem(head,Cream,V(i*.232f,.147f,.014f),.035f,.058f,.035f);
                Rod(head,Oak,V(i*.052f,.255f,.221f),V(i*.132f,.266f,.196f),.014f,.008f);
                if(!spectacles)continue;
                head.Ring(Gold,V(i*.092f,.188f,.249f),Z,.066f,.076f,.013f,22);
                Rod(head,Gold,V(i*.164f,.188f,.255f),V(i*.249f,.17f,.03f),.008f);
            }
            if(spectacles)Rod(head,Gold,V(-.02f,.198f,.254f),V(.02f,.198f,.254f),.009f);
        }

        static Vector3 EyeScale(float t)
        {
            float phase=Mathf.Repeat(t+.37f*Mathf.Sin(.57f*t),4.6f);
            return V(1,Mathf.SmoothStep(.06f,1,Mathf.Abs(phase-2.8f)/.085f),1);
        }

        // A brass date stamp under the clerk's glove. Use the accepted booking
        // clock, so an empty wallet never makes the till ring or the stamp move.
        Action<float,float> BookingClerk(Transform plate,Transform head,Transform eyes,string coat)
        {
            var ledger=new Shape();
            var foot=V(.36f,0,.398f);
            ledger.Block(Oak,foot,new Vector2(.38f,.31f),new Vector2(.335f,.29f),0,.174f);
            ledger.Box(Gold,foot+Y*.18f,V(.364f,.022f,.308f));
            ledger.Box(Cream,foot+Y*.198f,V(.31f,.014f,.23f));
            for(int i=-2;i<=2;i++)ledger.Box(Amber,foot+V(.055f,.206f,i*.036f),V(.145f,.004f,.007f));
            Mount(plate,"Fare book",O,ledger);
            var s=new Shape();
            Rod(s,Gold,-Y*.335f,-Y*.305f,.089f,.087f,16);
            Rod(s,Oak,-Y*.305f,-Y*.17f,.077f,.024f,12);
            Rod(s,Gold,-Y*.17f,Y*.08f,.028f);
            Gem(s,Red,Y*.078f,.075f,.058f,.075f);
            Gem(s,Cream,O,.084f,.083f,.084f);
            Gem(s,Cream,V(-.065f,.008f,.041f),.041f);
            var glove=Mount(plate,"Date stamp",O,s);
            const float length=.33f;
            var sleeve=new Shape();
            Rod(sleeve,coat,O,Z*length,.103f,.077f);
            Gem(sleeve,coat,Z*length,.083f);
            var upper=Mount(plate,"Sleeve",V(.25f,1.018f,0),sleeve);
            var lower=new Shape();
            Rod(lower,coat,O,Z*.26f,.075f,.089f);
            Rod(lower,Gold,Z*.226f,Z*.263f,.096f,.099f);
            Rod(lower,Gold,Z*.184f,Z*.2f,.089f,.092f);
            var cuff=Mount(plate,"Gold cuff",O,lower);
            var sparks=Flurry(plate,foot+Y*.2f,.32f,.45f,Lit,20);
            var voice=WinterSource("Booking stamp",transform.InverseTransformPoint(plate.position),.47f);
            voice.maxDistance=8;
            int heard=0;
            float gazeYaw=0;
            return (t,wave)=>{
                int stamp=WinterglassLine.SaleStamp;
                float age=WinterglassLine.SaleAge;
                // Lift, strike, rebound. The stamp meets the page at 0.26 seconds.
                float strike=Pulse(age-.10f,.32f);
                float lift=Pulse(age,.14f)+.6f*Pulse(age-.37f,.38f);
                float pause=Pulse(age,1.25f);
                float gesture=age<1.25f?pause:wave;
                var toGuest=plate.InverseTransformPoint(transform.TransformPoint(visitor));
                float yaw=toGuest.z>0&&toGuest.sqrMagnitude<24?Mathf.Clamp(Mathf.Atan2(toGuest.x,toGuest.z)*Mathf.Rad2Deg,-33,33):Mathf.Sin(t*1.3f)*14;
                gazeYaw=Mathf.LerpAngle(gazeYaw,yaw,1-Mathf.Exp(-7*Time.deltaTime));
                head.localRotation=Quaternion.Euler(6+gesture*9+strike*12,Mathf.Lerp(gazeYaw,31,Mathf.Max(strike,pause)),Mathf.Sin(t*1.7f)*3-gesture*4);
                eyes.localScale=EyeScale(t);
                eyes.localPosition=V(.009f*Mathf.Clamp((yaw-gazeYaw)/16,-1,1),.19f-.014f*pause,.223f);
                var hand=foot+Y*(.541f+.182f*(1-strike)+.073f*lift+.024f*wave*(1-strike));
                glove.localPosition=hand;
                var reach=hand-upper.localPosition;
                var outwards=Vector3.ProjectOnPlane(V(.75f,-.52f,-.45f),reach).normalized;
                // Two rigid sections hinge at the raised elbow and keep the glove on the stamp.
                var elbow=upper.localPosition+reach*.5f+outwards*Mathf.Sqrt(Mathf.Max(0,length*length-reach.sqrMagnitude*.25f));
                upper.localRotation=Quaternion.LookRotation(elbow-upper.localPosition);
                cuff.localPosition=elbow;
                cuff.localRotation=Quaternion.LookRotation(hand-elbow);
                float glint=Pulse(age-.24f,.71f);
                Show(sparks,glint>0);
                if(glint>0){
                    sparks.localScale=Vector3.one*glint;
                    sparks.localPosition=foot+Y*(.21f+.26f*(age-.24f));
                    sparks.localRotation=Quaternion.Euler(0,age*134,0);
                }
                if(stamp!=heard&&age>=.24f){
                    heard=stamp;
                    var clip=CabaretPlugin.Active?.Foley?.WinterCue("winter-room-stamp");
                    if(clip&&age<.65f&&voice.isActiveAndEnabled)voice.PlayOneShot(clip);
                }
            };
        }
    }
}
