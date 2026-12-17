using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // Soft powder, light scatter and continuous trails. All positions are
        // sampled from the current clock, including both ends of a fading wake.
        ParticleSystem powder;
        readonly ParticleSystem.Particle[] mist=new ParticleSystem.Particle[512];
        int puffs, lastPuffs;
        Mesh stream;
        MeshRenderer silk;
        readonly List<Vector3> edges=new List<Vector3>(2304);
        readonly List<Vector2> coords=new List<Vector2>(2304);
        readonly List<Color32> tones=new List<Color32>(2304);
        readonly List<int> faces=new List<int>(6912);

        Material Brush(Shader shader,bool streak)
        {
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            owned.Add(tex);
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float u=x/31.5f-1,v=y/31.5f-1;
                float r=streak ? v*v : u*u+v*v;
                float grain=Mathf.PerlinNoise(u*1.4f+3,v*11+14);
                float a=Mathf.Clamp01(1-r);
                a*=a*(streak ? .36f+.64f*grain : Mathf.Exp(-3*r));
                tex.SetPixel(x,y,new Color(1,1,1,a));
            }
            tex.Apply(false,true);
            var mat=new Material(shader){mainTexture=tex,name=streak?"Spindrift":"Snow dust"};
            owned.Add(mat);
            return mat;
        }

        void MakeDrift(Shader shader)
        {
            powder=MakeParticles("Windborne snow",Brush(shader,false),mist.Length);
            var root=Child(transform,"Winter trails",O);
            stream=new Mesh{name="Winter trails"};
            owned.Add(stream);
            stream.MarkDynamic();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=stream;
            silk=root.gameObject.AddComponent<MeshRenderer>();
            silk.shadowCastingMode=ShadowCastingMode.Off;
            silk.receiveShadows=false;
            silk.sharedMaterial=Brush(shader,true);
            silk.enabled=false;
        }

        void Puff(Vector3 at,float size,Color colour,float a)
        {
            if(a<.005f || puffs>=mist.Length)return;
            colour.a=Mathf.Clamp01(a);
            mist[puffs++]=new ParticleSystem.Particle {position=at,startColor=colour,
                startSize=size,startLifetime=1,remainingLifetime=1};
        }

        void Ribbon(Vector3 at,Vector3 radius,Color colour,float a,float progress)
        {
            int k=edges.Count;
            colour.a=Mathf.Clamp01(a);
            edges.Add(at-radius); edges.Add(at+radius);
            coords.Add(new Vector2(progress,0)); coords.Add(new Vector2(progress,1));
            tones.Add(colour); tones.Add(colour);
            if(progress==0)return;
            faces.Add(k-2); faces.Add(k); faces.Add(k-1);
            faces.Add(k-1); faces.Add(k); faces.Add(k+1);
        }

        void FinishDrift()
        {
            if(powder && (puffs>0 || lastPuffs>0))powder.SetParticles(mist,puffs);
            lastPuffs=puffs;
            puffs=0;
            if(silk)
            {
                silk.enabled=faces.Count>0;
                if(silk.enabled)
                {
                    stream.Clear();
                    stream.SetVertices(edges);
                    stream.SetUVs(0,coords);
                    stream.SetColors(tones);
                    stream.SetTriangles(faces,0);
                }
            }
            edges.Clear(); coords.Clear(); tones.Clear(); faces.Clear();
        }
    }
}
