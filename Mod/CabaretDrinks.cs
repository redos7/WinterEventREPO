using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    [DefaultExecutionOrder(15000)]
    internal sealed class DrinkPresentation : MonoBehaviour { internal CabaretDrinks Drinks;void LateUpdate(){Drinks?.Frame();} }
    // Native server owns all changes. This object only presents canonical state.
    internal sealed class CabaretDrinks : IDisposable
    {
        internal static readonly string[] Names={"Cocoa with marshmallows","Heart latte","Lemon tea","Mulled wine","Sparkling wine","Cranberry cocktail"};
        readonly VenueModel hall;
        readonly Transform[] places;
        readonly Vector3[] homes;
        readonly Quaternion[] rotations;
        readonly GameObject[] vessels;
        readonly DrinkModels models=new DrinkModels();
        float nextSip;
        internal CabaretDrinks(VenueModel hall)
        {
            this.hall=hall;
            places=hall.Root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Place ",StringComparison.Ordinal)).OrderBy(t=>t.name).ToArray();
            if(places.Length!=30)throw new InvalidOperationException("Expected thirty tabletop drinks");
            homes=places.Select(t=>t.position).ToArray();rotations=places.Select(t=>t.rotation).ToArray();vessels=new GameObject[places.Length];
            for(int i=0;i<places.Length;i++) {vessels[i]=models.Create(i%6,places[i]);places[i].GetComponent<MeshFilter>().sharedMesh=null;places[i].GetComponent<Renderer>().enabled=false;}
        }
        internal void Frame()
        {
            var state=NativeCabaretClient.Drinks;
            for(int i=0;i<places.Length;i++)
            {
                var t=places[i];if(!t)continue;
                var d=state!=null&&state.Count==places.Length?state[i]:null;
                int owner=(int?)d?["owner"]??0;
                if(owner==0){t.SetPositionAndRotation(homes[i],rotations[i]);vessels[i].SetActive(true);continue;}
                bool mine=owner==CabaretNetwork.Actor;var mount=mine?(Camera.main?Camera.main.transform:null):NativeCabaretClient.FindGuest(owner);
                bool hidden=(bool?)StageRoles.Player(owner)?["role"]?["hidden"]==true;vessels[i].SetActive(mount&&!hidden);if(!mount||hidden)continue;
                int age=unchecked(NativeCabaretClient.Timestamp-(int)((long?)d?["sip_tick"]*1000/30??0));
                float sip=(long?)d?["serial"]>0&&age>=0&&age<1700?Mathf.Sin(Mathf.PI*age/1700f):0;
                // The guest root follows its feet; the first-person prop follows the camera.
                var rest=mine?new Vector3(.24f,-.26f,.48f):new Vector3(.30f,.75f,.30f);
                var mouth=mine?new Vector3(.05f,-.12f,.25f):new Vector3(.03f,1.27f,.25f);
                var position=mount.TransformPoint(Vector3.Lerp(rest,mouth,sip));
                var rotation=mount.rotation*Quaternion.Euler(-55*sip,0,0);
                t.SetPositionAndRotation(position,rotation);
            }
        }
        internal bool Use(PlayerController pc,bool input,bool pressed,KeyCode key,out string hint)
        {
            hint="";var state=NativeCabaretClient.Drinks;
            if(state==null||state.Count!=places.Length||!input||!Camera.main)return false;
            int mine=CabaretNetwork.Actor,held=-1;
            for(int i=0;i<places.Length;i++)if((int)state[i]["owner"]==mine){held=i;break;}
            if(held>=0)
            {
                bool near=Vector3.Distance(pc.rb.position,homes[held])<2.65f;
                bool full=(int)state[held]["sips"]>0;
                hint=Names[held%6]+(full?"  •  RMB: sip ("+(int)state[held]["sips"]+" left)":"  •  Empty")+(near?"  •  "+key+": return & refill":"  •  Return to its table to refill");
                if(full&&Input.GetMouseButtonDown(1)&&Time.unscaledTime>=nextSip){NativeCabaretClient.Drink("drink_sip",held);nextSip=Time.unscaledTime+2.1f;}
                if(pressed&&near){NativeCabaretClient.Drink("drink_return",held);return true;}
                // Keep stand/jump/other interactions working while carrying.
                return false;
            }
            var ray=Camera.main.ViewportPointToRay(new Vector3(.5f,.5f,0));
            int target=-1;float best=2.65f;
            for(int i=0;i<places.Length;i++)
            {
                if((int)state[i]["owner"]!=0)continue;
                var center=homes[i]+Vector3.up*.1f;
                float along=Vector3.Dot(center-ray.origin,ray.direction);
                if(along<0||along>best||(center-ray.GetPoint(along)).sqrMagnitude>.13f*.13f||Vector3.Distance(pc.rb.position,homes[i])>2.65f)continue;
                if(Physics.Raycast(ray,out var hit,along-.12f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                best=along;target=i;
            }
            if(target<0)return false;
            hint=key+"   Take "+Names[target%6];if(pressed)NativeCabaretClient.Drink("drink_take",target);
            return true;
        }
        public void Dispose(){models.Dispose();}
    }
}
