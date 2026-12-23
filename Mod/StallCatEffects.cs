using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // The stall owns the materials and world-space particle pools. A paw
    // leaves its puff at the print even when the next stride turns sharply.
    internal sealed class StallCatEffects
    {
        readonly ParticleSystem powder, hearts, stars;
        readonly StallCatTracks tracks;
        static readonly Color Gold = new Color(1f,.79f,.39f);

        internal StallCatEffects(ParticleSystem snow, ParticleSystem affection, ParticleSystem glints, List<Object> owned)
        {
            powder=snow;
            hearts=affection;
            stars=glints;
            if (powder)
            {
                Configure(powder,false,owned);
                var shader=Shader.Find("Sprites/Default");
                if (shader && shader.isSupported) tracks=new StallCatTracks(powder.transform,shader,owned);
            }
            if (hearts) Configure(hearts,true,owned);
        }

        static void Configure(ParticleSystem system, bool heart, List<Object> owned)
        {
            const int size=64;
            var mask=new Texture2D(size,size,TextureFormat.RGBA32,true) {
                name=system.name, wrapMode=TextureWrapMode.Clamp
            };
            owned.Add(mask);
            for (int j=0;j<size;j++)
            for (int i=0;i<size;i++)
            {
                float x=(2*i+1f)/size-1, y=(2*j+1f)/size-1;
                float edgeNoise=.09f*Mathf.Sin(12*x+6*y)*Mathf.Cos(13*y-4*x);
                float a=Mathf.Clamp01(.96f-x*x-y*y+edgeNoise);
                var pixel=new Color(1,1,1,a*a);
                if (heart)
                {
                    // Round lobes, pointed base and a warm rim, with one
                    // catchlight on the same side as the kitten's eyes.
                    float h=y+.22f-.68f*Mathf.Sqrt(Mathf.Abs(x));
                    float edge=.67f-x*x-1.45f*h*h;
                    pixel=Color.Lerp(new Color(.63f,.09f,.18f),new Color(1,.38f,.42f),edge*5);
                    float spot=(x+.36f)*(x+.36f)+(y-.44f)*(y-.44f);
                    pixel=Color.Lerp(pixel,new Color(1,.92f,.72f),1-spot*42);
                    pixel.a=Mathf.Clamp01(edge*24);
                }
                mask.SetPixel(i,j,pixel);
            }
            mask.Apply(true,true);
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture=mask;
            var sizeOverLife=system.sizeOverLifetime;
            sizeOverLife.enabled=true;
            sizeOverLife.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,heart ? 0 : .4f),
                new Keyframe(.22f,1),new Keyframe(.55f,.82f),new Keyframe(1,0)));
            if (!heart)
            {
                var tint=system.colorOverLifetime;
                tint.enabled=true;
                var fade=new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                    new[] { new GradientAlphaKey(.8f,0), new GradientAlphaKey(.41f,.45f), new GradientAlphaKey(0,1) });
                tint.color=fade;
            }
        }

        internal void Hide()
        {
            tracks?.Clear();
            if (powder) powder.Clear();
            if (hearts) hearts.Clear();
        }

        internal void Emit(StallCatRig rig, StallCatCues cues)
        {
            tracks?.Step(rig,cues);
            if (powder && cues.Shaken)
                for (int k=0;k<14;k++)
                {
                    var spoke=Quaternion.Euler(0,k*137.5f,0)*rig.Root.forward;
                    float u=(k*.618034f)%1;
                    powder.Emit(new ParticleSystem.EmitParams {
                        position=rig.Root.position+Vector3.up*(.17f+.06f*u)+spoke*.07f, velocity=spoke*(.42f+.34f*u)+Vector3.up*(.16f+.3f*u),
                        startSize=.05f+.032f*u, startLifetime=.42f+.2f*u, rotation=k*77
                    },1);
                }
            if (powder && cues.Thrown)
                for (int i=0;i<2;i++)
                {
                    if ((cues.SnowPaws & (1<<i))==0) continue;
                    for (int k=0;k<5;k++)
                    {
                        var fan=Quaternion.Euler(0,(k-2)*13,0)*-rig.Root.forward;
                        powder.Emit(new ParticleSystem.EmitParams {
                            position=rig.PawAt(i)+fan*.03f, velocity=fan*(.62f+.11f*k)+Vector3.up*(.3f+.09f*(k%3)),
                            startSize=.052f+.01f*(k%2), startLifetime=.4f+.05f*k, rotation=k*61
                        },1);
                    }
                }
            if (powder && cues.SnowPaws!=0)
            {
                bool landing=cues.SnowLanding;
                for (int i=0;i<4;i++)
                {
                    if ((cues.SnowPaws & (1<<i))==0) continue;
                    Vector3 at=rig.PawAt(i);
                    at.y=rig.Root.position.y+.012f;
                    Vector3 side=rig.Root.right*(i%2==0 ? -1 : 1);
                    int count=landing ? 7 : 3;
                    for (int k=0;k<count;k++)
                    {
                        float u=k/(count-1f);
                        Vector3 drift=side*(.1f+.1f*u)+rig.Root.forward*(.09f-.28f*u);
                        powder.Emit(new ParticleSystem.EmitParams {
                            position=at+.09f*drift, velocity=drift*(landing ? 1.4f : .8f)+Vector3.up*(.046f+.038f*(k%3)),
                            startSize=(landing ? .096f : .065f)*(1-.36f*u), startLifetime=.31f+.12f*u,
                            rotation=k*137.5f
                        },1);
                    }
                }
            }
            if (cues.Heart)
            {
                var at=rig.Head.position+Vector3.up*.129f;
                if (hearts) hearts.Emit(new ParticleSystem.EmitParams {
                    position=at, velocity=Vector3.up*.13f, startSize=.076f, startLifetime=.79f
                },1);
                Sparkle(at,rig.Root.right);
            }
            if (cues.YarnHit) Sparkle(rig.YarnAt+Vector3.up*.026f,rig.Root.right);
        }

        void Sparkle(Vector3 at, Vector3 right)
        {
            if (!stars) return;
            for (int sign=-1;sign<=1;sign+=2)
                stars.Emit(new ParticleSystem.EmitParams {
                    position=at+sign*.039f*right, velocity=right*(sign*.094f)+Vector3.up*(.14f+sign*.065f),
                    startColor=Gold, startSize=.039f, startLifetime=.39f+sign*.07f
                },1);
        }
    }
}
