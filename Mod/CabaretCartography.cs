using UnityEngine;

namespace StarlightCabaret
{
    internal static class CabaretCartography
    {
        // Measure the game's own map tile, including art offsets and child scales.
        static Vector2 TileSize(GameObject prefab)
        {
            var bounds=new Bounds();bool first=true;
            foreach(var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var b=renderer.localBounds;
                foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})foreach(int y in new[]{-1,1})
                {
                    var p=prefab.transform.InverseTransformPoint(renderer.transform.TransformPoint(b.center+
                        Vector3.Scale(b.extents,new Vector3(x,y,z))));
                    if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);
                }
            }
            return new Vector2(Mathf.Max(.001f,bounds.size.x),Mathf.Max(.001f,bounds.size.z));
        }
        public static void Install(VenueModel hall,StartRoom start)
        {
            var map=Map.Instance;
            if(!map || !map.FloorObject1x1)return;
            var tile=TileSize(map.FloorObject1x1);
            var module=start.GetComponentInParent<Module>() ?? start.GetComponentInChildren<Module>();
            var roomTemplate=start.GetComponentInChildren<RoomVolume>(true);
            Transform mapRoot=new GameObject("Cabaret map and room volumes").transform;
            mapRoot.SetParent(hall.Root.transform,false);
            void Mark(string name,Vector3 centre,float width,float depth,Quaternion rotation)
            {
                var g=new GameObject(name);g.transform.SetParent(mapRoot,false);
                g.transform.localPosition=centre;g.transform.localRotation=rotation;
                g.transform.localScale=new Vector3(width*map.Scale/tile.x,1,depth*map.Scale/tile.y);
                g.AddComponent<DirtFinderMapFloor>();
            }
            foreach(var floor in hall.Root.GetComponentsInChildren<BoxCollider>(true))
            {
                if(floor.name!="Floor collision" && floor.name!="Wing floor collision" && floor.name!="Courtyard floor collision")continue;
                var centre=floor.transform.localPosition+Vector3.up*floor.size.y*.5f;
                // A slim gap makes adjoining spaces legible at the scale of the game's map.
                Mark("Cabaret room floor",centre,floor.size.x-.12f,floor.size.z-.12f,Quaternion.identity);
                if(!module)continue;
                var g=new GameObject("Cabaret room volume");g.transform.SetParent(mapRoot,false);
                g.transform.localPosition=centre+Vector3.up*3.25f;
                var box=g.AddComponent<BoxCollider>();box.size=new Vector3(floor.size.x,6.7f,floor.size.z);
                box.isTrigger=true;
                var volume=g.AddComponent<RoomVolume>();volume.Module=module;
                // No reverb preset: the venue's rooms sound as HallAcoustics sets them, by where the listener is; the
                // start room's preset stays the lobby's and the quest wing's, as before.
                if(roomTemplate&&roomTemplate.ReverbPreset)HallAcoustics.Small=roomTemplate.ReverbPreset;
            }
            var path=hall.ExpressPath;
            for(int i=0;i<path.Length;i+=4)
            {
                var startPoint=path[i];var endPoint=path[(i+4)%path.Length];
                var direction=endPoint-startPoint;direction.y=0;
                Mark("Frostline rail",.5f*(startPoint+endPoint),1.19f,direction.magnitude+.03f,
                    Quaternion.LookRotation(direction));
            }
        }
    }
}
