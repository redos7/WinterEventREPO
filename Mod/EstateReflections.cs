using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Save the receiving facets before RoomDetail uploads the mesh. Place
        // the light on the room-facing side of each cut, including the vault.
        readonly List<(Vector3 a,Vector3 b,Vector3 c)> facets=new List<(Vector3,Vector3,Vector3)>();
        internal void IceFacet(Vector3 a,Vector3 b,Vector3 c)
        {
            var n=Vector3.Cross(b-a,c-a);
            if(n.sqrMagnitude<.12f || Mathf.Max(a.y,b.y,c.y)<2 || Mathf.Abs(a.z-b.z)+Mathf.Abs(c.z-b.z)<.6f)return;
            var bias=n.normalized*(Vector3.Dot(n,V(9,1,-31.5f)-a)>0?.012f:-.012f);
            facets.Add((a+bias,b+bias,c+bias));
        }

        // One additive mesh per nearby room. The spark material's radial falloff
        // gives soft penumbrae. At UV centre it also draws a hard facet with
        // vertex falloff. Balance out the shader's warm centre for cool light.
        sealed class Reflections
        {
            readonly List<Vector3> points=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<Color32> colours=new List<Color32>();
            readonly List<int> indices=new List<int>();
            readonly Mesh mesh;
            internal readonly Transform Space;
            internal Light projector;
            readonly Renderer draw;
            static readonly Vector2 Middle=new Vector2(.5f,.5f);
            internal float fade;
            internal Vector3 eye;
            Color Light(Color c,float k)=>new Color(.35f*c.r,.417f*c.g,.586f*c.b,Mathf.Clamp01(k)*fade);

            internal Reflections(Transform stage,Mesh surface,Material material)
            {
                var turn=Quaternion.Inverse(stage.localRotation);
                var holder=Space=Child(stage,surface.name,turn*-stage.localPosition);
                holder.localRotation=turn;
                holder.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh=surface;
                mesh.MarkDynamic();
                draw=holder.gameObject.AddComponent<MeshRenderer>();
                draw.sharedMaterial=material;
                draw.shadowCastingMode=ShadowCastingMode.Off;
                draw.receiveShadows=false;
                draw.lightProbeUsage=LightProbeUsage.Off;
                draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }

            public void Pool(Vector3 c,Vector3 u,Vector3 v,Color tint,float gain)
            {
                if(gain<.004f)return;
                var col=Light(tint,gain);
                int k=points.Count;
                points.Add(c-u-v);points.Add(c-u+v);points.Add(c+u+v);points.Add(c+u-v);
                uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
                for(int i=0;i<4;i++)colours.Add(col);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                indices.Add(k);indices.Add(k+2);indices.Add(k+3);
            }
            // Use a diameter of the radial kernel as the penumbra. Widths
            // can turn with the surface as the light crosses a curve.
            public void Beam(Vector3 a,Vector3 b,Vector3 wa,Vector3 wb,Color tint,float gainA,float gainB)
            {
                if(gainA<.004f && gainB<.004f)return;
                var start=Light(tint,gainA);
                var end=Light(tint,gainB);
                int k=points.Count;
                points.Add(a-wa);points.Add(a+wa);points.Add(b+wb);points.Add(b-wb);
                var left=new Vector2(0,.5f);var right=new Vector2(1,.5f);
                uv.Add(left);uv.Add(right);uv.Add(right);uv.Add(left);
                colours.Add(start);colours.Add(start);colours.Add(end);colours.Add(end);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                indices.Add(k);indices.Add(k+2);indices.Add(k+3);
            }
            public void Shard(Vector3 a,Vector3 b,Vector3 tip,Color tint,float gain)
            {
                if(gain<.004f)return;
                int k=points.Count;
                points.Add(a);points.Add(b);points.Add(tip);
                uv.Add(Middle);uv.Add(Middle);uv.Add(Middle);
                colours.Add(Light(tint,gain));colours.Add(Light(tint,.17f*gain));colours.Add(Light(tint,0));
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            }
            public void Flare(Vector3 p,float size,Color tint,float gain)
            {
                Pool(p,X*size,Z*size,tint,.48f*gain);
                Pool(p,X*size,Z*(size*.107f),tint,gain);
                Pool(p,X*(size*.12f),Z*size,tint,gain);
            }
            public void Draw()
            {
                bool visible=indices.Count!=0;
                if(draw.enabled!=visible)draw.enabled=visible;
                if(!visible)return;
                mesh.Clear();
                mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetColors(colours);
                mesh.SetTriangles(indices,0);
                points.Clear();uv.Clear();colours.Clear();indices.Clear();
            }
        }

        static readonly Color VioletRay=new Color(.61f,.245f,1), BlueRay=new Color(.085f,.51f,1),
            MintRay=new Color(.17f,1,.79f), RoseRay=new Color(1,.196f,.38f);
        static Color Spectrum(int i)=>i switch { 0=>VioletRay,1=>BlueRay,2=>MintRay,3=>GoldLight,_=>RoseRay };

        // The interaction key can be several metres off centre. Fade by
        // the room centre, leaving the original culling of the toys intact.
        static readonly Vector3[] pools={
            V(0,1,-10.75f),V(-9,1,-10.75f),V(9,1,-10.75f),V(-17,1,-10.75f),V(17,1,-10.75f),
            V(-9,1,-31.5f),V(0,1,-31.5f),V(9,1,-31.5f),V(0,1,-38.99f)
        };
        readonly Transform[] prismMirrors=new Transform[3];
        Action<float,int> ReflectedLight(Parlour p)
        {
            if(!FireKit.Supported || !FireKit.Sparks)return null;
            var mesh=new Mesh {name="Reflections • "+p.Id};
            owned.Add(mesh);
            var light=new Reflections(p.Stage,mesh,FireKit.Sparks);
            PrepareProjector(light,p.Id);
            return (age,mode)=>{
                var delta=visitor-pools[(int)p.Id];
                light.fade=Mathf.SmoothStep(0,1,(8.44f-delta.magnitude)*.48f);
                if(light.fade<=0){
                    if(light.projector)light.projector.enabled=false;
                    light.Draw();
                    return;
                }
                light.eye=visitor;
                var camera=Camera.main;
                if(camera){
                    var eye=transform.InverseTransformPoint(camera.transform.position);
                    if((eye-visitor).sqrMagnitude<16)light.eye=eye;
                }
                switch(p.Id){
                    case Toy.Drums: ParadeLight(light,p,age,mode);break;
                    case Toy.Parcel: SilkLight(light,p,age,mode);break;
                    case Toy.Mantel: CarillonLight(light,p,age,mode);break;
                    case Toy.Mail: ArchiveLight(light,p,age,mode);break;
                    case Toy.Stars: StarLight(light,p,age,mode);break;
                    case Toy.Stamp: TicketLight(light,p,age,mode);break;
                    case Toy.Bird: StationLight(light,p,age,mode);break;
                    case Toy.Organ: IceLight(light,p,age,mode);break;
                    case Toy.Wheel: KeeperLight(light,p,age,mode);break;
                }
                light.Draw();
            };
        }
    }
}
