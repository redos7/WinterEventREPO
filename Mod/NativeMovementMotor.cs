using UnityEngine;
namespace StarlightCabaret {
 // Measured stock player profile. Fixed20ms intent/impulse integration,
 // independently of rendering and the30Hz transport. State travels with ACKs.
 internal sealed class NativeMovementMotor {
  internal Vector2 Intent,Filtered,Speed;internal float Sprint,Phase;internal bool Idle=true;
  internal void Reset(){Intent=Filtered=Speed=Vector2.zero;Sprint=Phase=0;Idle=true;}
  internal void Load(float[] s){Intent=new Vector2(s[0],s[1]);Filtered=new Vector2(s[2],s[3]);Speed=new Vector2(s[4],s[5]);Sprint=s[6];Phase=s[7];Idle=s[8]>0;}
  internal Vector2 Advance(Vector2 input,bool crouch,bool sprint,float dt){
   Vector2 displacement=Vector2.zero;
   while(dt>0.000001f){float h=Mathf.Min(dt,.02f-Phase);displacement+=Speed*h;Phase+=h;dt-=h;
    if(Phase<.019999f)continue;Phase=0;
    if(!sprint||crouch||input.sqrMagnitude<=.01f)Sprint=0;
    float target=crouch?1:sprint?Mathf.Lerp(2,5,Sprint):2;
    if(sprint&&!crouch&&input.sqrMagnitude>.01f)Sprint=Mathf.Min(1,Sprint+.2f);
    var desired=input*target;Intent=Idle?desired:Vector2.Lerp(Intent,desired,.2f);
    Idle=Intent.magnitude<=.1f;
    if(Idle){Filtered=Speed=Vector2.zero;}else{Filtered=Vector2.Lerp(Filtered,Intent,.2f);Speed=Vector2.Lerp(Speed,Filtered,.5f);}
   }
   return displacement;
  }
 }
}
