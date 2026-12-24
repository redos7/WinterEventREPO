using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using Random=UnityEngine.Random;

namespace StarlightCabaret
{
    internal sealed partial class FestiveEffects
    {
        internal sealed class BurnState
        {
            internal struct Fork { internal float Due; internal Vector3 End,Heading; }
            // Each live slot owns this bounded queue. A fork is the death of an actual parent
            // particle, so store its world-space trajectory even if someone throws the wand.
            internal readonly Fork[] Pending=new Fork[12];
            internal int Count,Serial;
            internal Vector3 LastTip;
            internal bool HasTip;
            internal float Time,Rays,Core,Phase;
            internal void Reset(ulong id){
                Count=Serial=0;Time=0;Rays=0;Core=1;HasTip=false;
                Phase=(id%743)*.137f;
            }
        }

        Material sparkRay,sparkCore,sparkTrail;
        const float SparkGravity=.37f;
        static readonly List<ParticleSystemVertexStream> SparkStreams=new List<ParticleSystemVertexStream>{
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent
        };
        static readonly Gradient Cooling=SparkGradient(false),TrailTint=SparkGradient(true);
        static Gradient SparkGradient(bool trail)
        {
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),
                new GradientColorKey(new Color(1,.92f,.74f),.42f),new GradientColorKey(new Color(1,.56f,.23f),1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(trail?.66f:.95f,.42f),new GradientAlphaKey(0,1)});
            return g;
        }
        void InitSparkMaterials(List<Object> assets)
        {
            var fallback=Shader.Find("Legacy Shaders/Particles/Additive")??Shader.Find("Particles/Additive")??Shader.Find("Sprites/Default");
            var shader=FestiveShaders.Find("StarlightCabaret/Spark",fallback);
            Material Make(string name,int form,Ink mask)
            {
                var mat=new Material(shader){name=name,mainTexture=paint[(int)mask].mainTexture};
                if(mat.HasProperty("_Form"))mat.SetFloat("_Form",form);
                assets.Add(mat);return mat;
            }
            sparkRay=Make("Sparkler • cooling filament",0,Ink.Ember);
            sparkCore=Make("Sparkler • incandescent core",1,Ink.Glint);
            sparkTrail=Make("Sparkler • amber trail",2,Ink.Ember);
        }

        internal ParticleSystem SparkCore(Transform parent)
        {
            var ps=Layer(parent,"Incandescent tip",4);
            Dress(ps,Ink.Glint,0,0);
            var r=ps.GetComponent<ParticleSystemRenderer>();r.SetActiveVertexStreams(SparkStreams);r.sharedMaterial=sparkCore;
            var m=ps.main;m.simulationSpace=ParticleSystemSimulationSpace.Local;
            return ps;
        }
        void PrepareSparks(ParticleSystem fx,ParticleSystem branches)
        {
            Configure(fx,false);Configure(branches,true);
            void Configure(ParticleSystem ps,bool fork)
            {
                Dress(ps,Ink.Ember,fork?.28f:SparkGravity,0);
                var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=sparkRay;
                r.SetActiveVertexStreams(SparkStreams);
                r.renderMode=ParticleSystemRenderMode.Stretch;r.lengthScale=1.55f;r.velocityScale=fork?.035f:.055f;
                var fade=ps.colorOverLifetime;fade.color=Cooling;
                if(fork)return;
                var trail=ps.trails;trail.enabled=true;trail.mode=ParticleSystemTrailMode.PerParticle;trail.ratio=.65f;
                // Lifetime is a fraction of the parent particle's life, keeping tails short.
                trail.worldSpace=true;trail.lifetime=.32f;trail.dieWithParticles=true;trail.sizeAffectsWidth=true;
                trail.minVertexDistance=.014f;trail.widthOverTrail=.67f;
                trail.textureMode=ParticleSystemTrailTextureMode.Stretch;trail.inheritParticleColor=true;trail.colorOverTrail=TrailTint;
                r.trailMaterial=sparkTrail;
            }
        }

        internal void Burn(ParticleSystem rays,ParticleSystem branches,ParticleSystem core,BurnState s,Vector3 tip,float burn,float density=1,bool slow=false)
        {
            core.transform.position=tip;
            // (2.36) Slowly: the same sparks, their own time running at a third, and more of them sinking to the ground.
            float pace=slow?.30f:1;
            var time=rays.main;if(time.simulationSpeed!=pace){time.simulationSpeed=pace;time=branches.main;time.simulationSpeed=pace;}
            float real=Time.deltaTime,dt=real*pace,step=Mathf.Min(dt,.10f);
            s.Time+=dt;
            for(int i=s.Count-1;i>=0;i--)
            {
                var f=s.Pending[i];if(f.Due>s.Time)continue;
                s.Pending[i]=s.Pending[--s.Count];
                // A stalled frame must not replay all of last frame's spent sparks.
                if(s.Time-f.Due>.12f)continue;
                var across=Vector3.Cross(f.Heading,Random.onUnitSphere);
                if(across.sqrMagnitude<.0001f)across=Vector3.Cross(f.Heading,Vector3.right);
                across.Normalize();
                var side=Vector3.Cross(f.Heading,across);
                int n=Random.Range(3,6);float phase=R(0,6.28f);
                for(int j=0;j<n;j++)
                {
                    float a=phase+6.283f*j/n+R(-.26f,.26f);
                    var v=f.Heading*R(.10f,.52f)+(across*Mathf.Cos(a)+side*Mathf.Sin(a))*R(.29f,.86f);
                    Emit(branches,f.End,v,Random.value<.65f?Ivory:Foil,R(.005f,.009f),R(.085f,.18f));
                }
            }

            float fuel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.988f,.89f,burn));
            float ignition=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(burn/.047f));
            float pulse=.81f+.19f*Mathf.Sin(burn*167+s.Phase)*Mathf.Cos(burn*93-s.Phase);
            s.Rays+=step*(157+62*ignition)*pulse*fuel*density;
            if(!s.HasTip&&burn<.022f)s.Rays+=6; // only the guests who saw the ignition
            int count=(int)s.Rays;s.Rays-=count;
            var delta=tip-s.LastTip;
            bool continuous=s.HasTip&&dt>.00001f&&delta.magnitude<Mathf.Min(1.6f,.085f+18*real);
            var inherit=continuous?Vector3.ClampMagnitude(delta/real,8)*.25f:Vector3.zero;
            var from=continuous?s.LastTip:tip;
            for(int i=0;i<count;i++)
            {
                Vector3 at=Vector3.Lerp(from,tip,(i+.5f)/count);
                bool fork=++s.Serial%6==0&&s.Count<s.Pending.Length&&burn<.97f;
                var v=Random.onUnitSphere*(fork?R(1.1f,2.7f):R(.42f,2.24f))*Mathf.Lerp(.56f,1,fuel)+Vector3.up*.13f+inherit;
                float life=fork?R(.085f,.19f):R(.12f,.31f);
                bool sinks=slow&&!fork&&s.Serial%3==1;if(sinks){life=R(.45f,.85f);v*=.55f;}
                Emit(rays,at,v,Random.value<.76f?Color.white:Ivory,fork||sinks?R(.008f,.014f):R(.006f,.012f),life);
                if(fork)
                {
                    var g=Physics.gravity*SparkGravity;
                    s.Pending[s.Count++]=new BurnState.Fork{Due=s.Time+life,End=at+v*life+g*(.5f*life*life),Heading=(v+g*life).normalized};
                }
            }
            s.LastTip=tip;s.HasTip=true;
            // One white-hot centre, its soft amber aureole and a few narrow rays are shaded
            // on the same small local billboard. No transient lights and no bloom dependency.
            s.Core+=Mathf.Min(real,.10f)*23;
            while(s.Core>=1)
            {
                s.Core--;
                float after=Mathf.SmoothStep(0,1,Mathf.Clamp01((1-burn)*67));
                float size=Mathf.Lerp(.052f,.122f+.036f*ignition,fuel)*R(.93f,1.08f)*after;
                if(size>.001f)Emit(core,Vector3.zero,Vector3.zero,Color.Lerp(Amber,Color.white,fuel),size,.083f);
            }
        }
    }
}
