using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // Both the original shell and the fitted joinery share paints with other
    // rooms. Work on local material slots and keep the source paints untouched.
    internal sealed class ParlourFinishes
    {
        readonly FestiveSurfaces surfaces;
        readonly List<Object> owned;
        readonly Dictionary<Material,Material> finishes=new Dictionary<Material,Material>();
        internal ParlourFinishes(List<Object> owned)
        {
            this.owned=owned;
            surfaces=new FestiveSurfaces(owned);
        }

        internal void Shell(Mesh mesh,Material[] palette)
        {
            switch(mesh.name){
                case "16 | Ribbon workshop":
                case "17 | Carillon hearth lounge":
                case "21 | Postal archive shell":
                case "22 | Octagonal observing chamber":
                case "23 | Archive roof":
                case "25 | Dead letter office":
                case "31 | Winterglass station walls":
                case "33 | Ticket parlour":
                case "35 | Moonlight icehouse":
                    Dress(mesh,palette);
                    break;
                case "36 | Snowglobe keeper room":
                    // Remove the old painted highlight strips and finial inside the new bowl.
                    var points=mesh.vertices;
                    for(int slot=0;slot<palette.Length;slot++){
                        var indices=mesh.GetTriangles(slot);
                        int count=0;
                        for(int j=0;j<indices.Length;j+=3){
                            var v=points[indices[j]];
                            if(v.y>1.25f && Mathf.Abs(v.x)<1.12f && Mathf.Abs(v.z+38.99f)<1.12f)continue;
                            for(int k=0;k<3;k++)indices[count++]=indices[j+k];
                        }
                        if(count!=indices.Length)mesh.SetTriangles(indices,0,count,slot,false);
                    }
                    Dress(mesh,palette);
                    break;
            }
        }

        Material Surface(Material source)
        {
            if(finishes.TryGetValue(source,out var painted))return painted;
            string family;
            float period;
            switch(source.name.Replace("Room trim ","").ToLowerInvariant()){
                case "wood":case "coffee":case "oak":case "oaklight":case "chestnut":case "walnut":
                    family="walnut";period=1.72f;break;
                case "fir":case "wine":case "denim":case "midnight":case "lagoon":case "scarlet":
                case "cranberry":case "petrol":case "emerald":
                    family="brocade";period=1.6f;break;
                case "iris":case "polar":case "blue":case "ice blue":case "mountain":
                    family="frost";period=2.14f;break;
                case "brass":case "gold":case "copper":case "bronze":
                    family="brass";period=1.02f;break;
                default:return source;
            }
            var map=surfaces.Map("parlour_"+family,false);
            painted=new Material(source){name=source.name+" • "+family};
            owned.Add(painted);
            foreach(var channel in new[]{"_MainTex","_BaseMap","_EmissionMap"}){
                if(!painted.HasProperty(channel))continue;
                painted.SetTexture(channel,map);
                painted.SetTextureScale(channel,Vector2.one/period);
            }
            return finishes[source]=painted;
        }

        internal void Dress(Mesh mesh,IList<Material> palette)
        {
            var keep=new bool[palette.Count];
            for(int i=0;i<palette.Count;i++){
                var source=palette[i];var painted=Surface(source);
                keep[i]=painted==source;
                palette[i]=painted;
            }
            // Copy UVs only for changed submeshes. This preserves the original
            // mesh indices, collision data and the UVs of glass and lit inserts.
            var points=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;
            if(uv.Length!=points.Length)uv=new Vector2[points.Length];
            for(int i=0;i<palette.Count;i++){
                if(keep[i])continue;
                foreach(int j in mesh.GetTriangles(i)){
                    var p=points[j];var n=normals[j];
                    float x=Mathf.Abs(n.x),y=Mathf.Abs(n.y),z=Mathf.Abs(n.z);
                    uv[j]=y>=x && y>=z?new Vector2(p.x,p.z):new Vector2(x>z?p.z:p.x,p.y);
                }
            }
            mesh.uv=uv;
        }
    }
}
