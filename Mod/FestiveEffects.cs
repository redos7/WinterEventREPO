using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random=UnityEngine.Random;
using Object=UnityEngine.Object;

namespace StarlightCabaret
{
    // The paper, foil and sugar use the colours of the four models. All particles simulate in world
    // space so moving a wand or skewer leaves the already emitted sparks or steam behind.
    internal sealed partial class FestiveEffects
    {
        enum Ink { Paper, Ribbon, Flake, Glint, Ember, Steam }
        readonly Material[] paint=new Material[6];
        readonly ParticleSystem vapour,crumbs;
        static readonly Color32 Cranberry=new Color32(196,54,80,255), Foil=new Color32(255,201,109,255),
            Ivory=new Color32(255,238,195,255), Ice=new Color32(151,210,234,255), Frost=new Color32(223,247,239,255),
            Amber=new Color32(255,145,48,255), Caramel=new Color32(198,129,70,255);
        static readonly AnimationCurve Shrink=new AnimationCurve(new Keyframe(0,1),new Keyframe(.65f,.94f),new Keyframe(1,0));
        static readonly AnimationCurve Open=new AnimationCurve(new Keyframe(0,.36f),new Keyframe(.48f,.87f),new Keyframe(1,1.24f));
        static readonly Gradient Fade=Gradient(false), Puff=Gradient(true);
        static Gradient Gradient(bool soft)
        {
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{
                new GradientAlphaKey(soft?0:1,0),new GradientAlphaKey(1,soft?.24f:.12f),
                new GradientAlphaKey(soft?.56f:1,.58f),new GradientAlphaKey(0,1)});
            return g;
        }
        internal FestiveEffects(Transform owner,List<Object> assets)
        {
            for(int i=0;i<paint.Length;i++)paint[i]=MakePaint((Ink)i,assets);
            InitSparkMaterials(assets);
            vapour=Layer(owner,"Marshmallow steam",96);
            crumbs=Layer(owner,"Caramel crumbs",64);
            Dress(vapour,Ink.Steam,-.028f,.032f);
            Dress(crumbs,Ink.Paper,.65f,0);
        }

        internal static ParticleSystem Layer(Transform parent,string name,int limit)
        {
            var go=new GameObject(name);go.SetActive(false);go.transform.SetParent(parent,false);
            var ps=go.AddComponent<ParticleSystem>();var m=ps.main;
            m.playOnAwake=false;m.loop=false;m.duration=15;m.maxParticles=limit;
            m.simulationSpace=ParticleSystemSimulationSpace.World;
            // These emitters are driven by Emit(), often from a point far from the venue origin.
            m.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var em=ps.emission;em.enabled=false;var shape=ps.shape;shape.enabled=false;
            var r=ps.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
            r.maxParticleSize=.27f;
            go.SetActive(true);return ps;
        }

        // Called when a free slot is assigned. In particular, a former spark trail cannot leave
        // stretched flakes behind when the same slot is reused by another player.
        void Dress(ParticleSystem ps,Ink ink,float gravity,float drift)
        {
            var m=ps.main;m.gravityModifier=gravity;
            var oldTrail=ps.trails;oldTrail.enabled=false;
            var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=paint[(int)ink];
            r.renderMode=ink==Ink.Ember?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
            r.lengthScale=1;r.velocityScale=ink==Ink.Ember?.062f:0;
            var fade=ps.colorOverLifetime;fade.enabled=true;fade.color=ink==Ink.Steam?Puff:Fade;
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,ink==Ink.Steam?Open:Shrink);
            var noise=ps.noise;noise.enabled=drift>0;
            if(noise.enabled){noise.quality=ParticleSystemNoiseQuality.Low;noise.frequency=.85f;noise.strength=drift;noise.scrollSpeed=.32f;noise.damping=true;}
        }
        internal void Prepare(ParticleSystem fx,ParticleSystem accent,int kind)
        {
            if(kind==0){Dress(fx,Ink.Paper,.60f,.14f);Dress(accent,Ink.Ribbon,.45f,.23f);}
            else if(kind==1)PrepareSparks(fx,accent);
            else{Dress(fx,Ink.Flake,.16f,.31f);Dress(accent,Ink.Glint,.10f,.18f);}
        }
        static void Emit(ParticleSystem ps,Vector3 pos,Vector3 vel,Color color,float size,float life,float spin=0)
        {
            if(!ps.isPlaying)ps.Play(false);
            var ep=new ParticleSystem.EmitParams{position=pos,velocity=vel,startSize=size,startLifetime=life,startColor=color,
                rotation=Random.Range(0f,360f),angularVelocity=spin};
            ps.Emit(ep,1);
        }
        static float R(float lo,float hi)=>Random.Range(lo,hi);
        static Vector3 Disk(float x,float y,float z)
        {
            Vector2 p=Random.insideUnitCircle;return new Vector3(p.x*x,y,p.y*z);
        }

        internal void Burst(int kind,ParticleSystem fx,ParticleSystem accent,Vector3 at,Quaternion facing)
        {
            if(kind==0)
            {
                // A tight, fast cone and a few wider curling streamers coming out of the foil rim.
                for(int i=0;i<45;i++)
                    Emit(fx,at,facing*Disk(1.65f,R(1.8f,3.65f),1.65f),i%5<2?Cranberry:i%5<4?Foil:Ivory,
                        R(.035f,.074f),R(.64f,1.35f),R(-330,330));
                for(int i=0;i<10;i++)
                    Emit(accent,at,facing*Disk(1.85f,R(2.1f,3.4f),1.85f),i%3==0?Cranberry:Foil,
                        R(.105f,.18f),R(.85f,1.58f),R(-210,210));
            }
            else
            {
                // Two layers of flakes, rising in a broad fan, then drifting down. Glitter is
                // sparser and shorter so the six-armed silhouettes remain legible.
                Vector3 fan=facing*Vector3.forward;
                for(int i=0;i<37;i++)
                    Emit(fx,at+Disk(.04f,0,.04f),Disk(1.25f,R(.60f,1.45f),1.25f)+fan*.32f,
                        i%3!=0?Frost:Ice,R(.051f,.108f),R(1.25f,2.12f),R(-100,100));
                for(int i=0;i<15;i++)
                    Emit(accent,at,Disk(1.04f,R(.80f,1.50f),1.04f)+fan*.35f,
                        i%3!=0?Ice:Ivory,R(.023f,.047f),R(.46f,.98f),R(-65,65));
            }
        }
        internal void Roasting(Vector3 at,float progress,ref float carry)
        {
            carry+=Mathf.Min(.12f,Time.deltaTime)*Mathf.Lerp(3,14,Mathf.SmoothStep(0,1,progress));
            while(carry>=1){carry--;Steam(at,progress);}
        }
        void Steam(Vector3 at,float warmth)
        {
            Emit(vapour,at+Disk(.018f,.032f,.018f),Disk(.037f,R(.14f,.23f),.037f),
                new Color(1,.90f,.75f,Mathf.Lerp(.32f,.58f,warmth)),R(.052f,.085f),R(.44f,.76f),R(-75,75));
        }
        internal void FoodCue(Vector3 at,bool eating)
        {
            if(!eating){for(int i=0;i<6;i++)Steam(at,1);return;}
            for(int i=0;i<9;i++)
                Emit(crumbs,at,Disk(.32f,R(.12f,.44f),.32f),i%3==0?Caramel:Ivory,R(.015f,.029f),R(.21f,.44f),R(-180,180));
        }
        internal void ClearFood()
        {
            vapour.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            crumbs.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        static Material MakePaint(Ink ink,List<Object> assets)
        {
            int n=ink==Ink.Ribbon?96:48;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)*2/n-1,v=(y+.5f)*2/n-1,r=Mathf.Sqrt(u*u+v*v),alpha,value=1;
                if(ink==Ink.Ribbon)
                {
                    // The visible face pinches and darkens as the foil curls away from the camera.
                    float phase=v*5.4f,width=.065f+.16f*Mathf.Abs(Mathf.Cos(phase));
                    alpha=Mathf.Clamp01((width-Mathf.Abs(u-.32f*Mathf.Sin(phase)))*22)*Mathf.Clamp01((.94f-Mathf.Abs(v))*22);
                    value=.78f+.22f*Mathf.Cos(phase);
                }
                else if(ink==Ink.Paper)
                {
                    alpha=Mathf.Clamp01((.79f-Mathf.Abs(u))*22)*Mathf.Clamp01((.43f-Mathf.Abs(v+.12f*u))*22);
                    value=.84f+.15f*Mathf.Clamp01((v+.24f*u)*8+.5f);
                }
                else if(ink==Ink.Flake)
                {
                    float a=Mathf.Atan2(v,u),angle=a-Mathf.Round(a/(Mathf.PI/3))*(Mathf.PI/3);
                    float along=r*Mathf.Cos(angle),across=Mathf.Abs(r*Mathf.Sin(angle));
                    float twig=along>.34f&&along<.74f?Mathf.Abs(across-(along-.34f)*.62f):1;
                    alpha=Mathf.Clamp01((.10f-Mathf.Min(across,twig))*21)*Mathf.Clamp01((.97f-r)*18);
                }
                else if(ink==Ink.Glint)
                    alpha=Mathf.Clamp01(1-r)*Mathf.Clamp01((.14f-Mathf.Min(Mathf.Abs(u),Mathf.Abs(v)))*12)+Mathf.Exp(-9*r*r);
                else if(ink==Ink.Ember)alpha=Mathf.Clamp01(1-r*r*2);
                else
                {
                    float curl=u-.21f*Mathf.Sin(3.9f*v);
                    alpha=Mathf.Pow(Mathf.Clamp01(1-1.9f*curl*curl-v*v),2);
                }
                pixels[y*n+x]=new Color(value,value,value,Mathf.Clamp01(alpha));
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Festive "+ink,wrapMode=TextureWrapMode.Clamp};
            assets.Add(tex);tex.SetPixels32(pixels);tex.Apply(true,true);
            var mat=new Material(Shader.Find("Sprites/Default")){name="Festive "+ink,mainTexture=tex};
            assets.Add(mat);return mat;
        }
    }
}
