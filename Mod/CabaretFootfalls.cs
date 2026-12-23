using HarmonyLib;
using UnityEngine;

namespace StarlightCabaret
{
    // Use the actual local and remote character animation events. The game continues
    // to select light/medium/heavy mixing, rolloff, particles and investigation noise.
    [HarmonyPatch]
    internal static class CabaretFootfalls
    {
        static readonly RaycastHit[] contacts=new RaycastHit[20];
        internal struct Contact
        {
            public Materials.MaterialTrigger trigger;
            public MaterialPreset preset;
            public Vector3 point;
        }
        static Contact active;

        [HarmonyPatch(typeof(PlayerAvatar),"Footstep"),HarmonyPrefix]
        static bool Begin(PlayerAvatar __instance,Vector3 _position,out Contact __state)
        {
            __state=active;active=default;
            var mod=CabaretPlugin.Active;
            if(!mod || !CabaretLevel.Selected || mod.Foley==null)return true;
            if(mod.Seated(__instance))return false;
            var origin=_position==default?__instance.transform.position:_position;
            int count=Physics.RaycastNonAlloc(origin+Vector3.up*.25f,Vector3.down,contacts,1.65f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;CabaretGround under=null;Vector3 at=default;
            for(int i=0;i<count;i++)
            {
                var hit=contacts[i];if(hit.distance>=nearest)continue;
                var surface=hit.collider.GetComponent<CabaretGround>();
                if(!surface)continue;
                under=surface;at=hit.point;nearest=hit.distance;
            }
            if(under)
            {
                var kind=under.At(at);
                // (snow: as it is there, loose on a drift, packed on a path: SnowPrints.FeelAt)
                var preset=kind==Materials.Type.Snow?mod.Foley.Footstep(kind,(int)SnowPrints.FeelAt(at)):mod.Foley.Footstep(kind);
                if(preset)active=new Contact{trigger=__instance.MaterialTrigger,preset=preset,point=at};
            }
            return true;
        }
        [HarmonyPatch(typeof(PlayerAvatar),"Footstep"),HarmonyFinalizer]
        static void End(Contact __state)=>active=__state;

        [HarmonyPatch(typeof(Materials),"GetMaterial"),HarmonyPostfix]
        static void AtContact(Materials.MaterialTrigger materialTrigger,ref MaterialPreset ___LastMaterial,ref Vector3 __result)
        {
            if(!active.preset || !ReferenceEquals(materialTrigger,active.trigger))return;
            ___LastMaterial=active.preset;__result=active.point;
        }
    }

    internal sealed class CabaretGround : MonoBehaviour
    {
        Transform venue;
        Materials.Type kind;
        bool road,mainHall;
        Rect? snowArea;
        internal static System.Func<Vector3,bool> Ice;
        public Materials.Type At(Vector3 world)
        {
            if(Ice!=null && !Places.InWater && Ice(world))return Materials.Type.Ice;
            if(snowArea.HasValue)
            {
                var local=venue.InverseTransformPoint(world);
                return snowArea.Value.Contains(new Vector2(local.x,local.z)) ? Materials.Type.Snow : Materials.Type.Tile;
            }
            if(!road && !mainHall)return kind;
            var p=venue.InverseTransformPoint(world);
            if(road)return p.x< -24 && p.y>2.6f ? Materials.Type.Wood : Materials.Type.Gravel;
            return Mathf.Abs(p.x)<1.05f && p.z<3.1f ? Materials.Type.Rug : kind;
        }
        internal static void Mark(Collider floor,Transform venue,Materials.Type kind,bool road=false,bool hall=false,Rect? snowArea=null)
        {
            var marker=floor.GetComponent<CabaretGround>() ?? floor.gameObject.AddComponent<CabaretGround>();
            marker.venue=venue;marker.kind=kind;marker.road=road;marker.mainHall=hall;marker.snowArea=snowArea;
            var surface=floor.gameObject.GetComponent<MaterialSurface>() ?? floor.gameObject.AddComponent<MaterialSurface>();
            surface.Type=kind;
        }
        internal static System.Collections.IEnumerator Install(VenueModel hall)
        {
            var root=hall.Root.transform;Ice=hall.Icy;  // (the sound of ice is the pond's whatever the server: it is ice to look at)
            BoxCollider court=null,ice=null;
            foreach(var c in root.GetComponentsInChildren<Collider>(true))
            {
                var n=c.gameObject.name;
                if(n=="Floor collision")Mark(c,root,Materials.Type.Wood,hall:true);
                else if(n=="Courtyard floor collision" || n=="Inner snowfield collision" || n=="Outer snowfield collision"){Mark(c,root,Materials.Type.Snow);if(n=="Courtyard floor collision")court=c as BoxCollider;}
                else if(n=="Frostline road deck")Mark(c,root,Materials.Type.Gravel,road:true);
                else if(n=="Wing floor collision")
                {
                    var p=c.transform.localPosition;
                    var type=p.x>13 && p.z< -16 ? Materials.Type.Gravel :
                        p.x>=5 && p.x<=13 && p.z< -27 ? Materials.Type.Ice :
                        p.z< -27 || p.x>13 ? Materials.Type.Tile : Materials.Type.Wood;
                    Mark(c,root,type);if(type==Materials.Type.Ice)ice=c as BoxCollider;
                }
                else if(n.StartsWith("Walk ramp ") || n=="06 | Cabaret stage" || n=="Archive upper landing collision")
                    Mark(c,root,Materials.Type.Wood);
            }
            yield return null;
            SnowPrints.Install(root);
        }
    }
}
