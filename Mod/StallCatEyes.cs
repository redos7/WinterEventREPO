using UnityEngine;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // The iris influences the coat only inside the socket. Its motion follows
    // the cornea, while the glint moves a shorter distance across the eye.
    internal sealed class StallCatEyes
    {
        readonly Transform[] iris, shine;
        readonly Vector3[] rest, light;
        readonly SkinnedMeshRenderer skin;
        Vector2 aim, speed;
        float widen, lidLeft, lidRight, relax;
        Vector2 offset, offsetSpeed;
        bool started;

        internal StallCatEyes(Transform[] irises, Transform[] highlights, SkinnedMeshRenderer renderer)
        {
            iris=irises; shine=highlights; skin=renderer;
            rest=System.Array.ConvertAll(iris,t=>t.localPosition);
            light=System.Array.ConvertAll(shine,t=>t.localPosition);
        }

        static float Blink(float age, float down, float hold, float up) =>
            Ease(age/down)*Ease((down+hold+up-age)/up);

        internal void Focus(float t, float dt, float yaw, float pitch, float look, float lift, float alert, float chase)
        {
            // Sample the intended bearing before the neck catches up. A small
            // tonic offset holds the gaze when the head reaches its turn limit.
            var target=Vector2.ClampMagnitude(new Vector2((yaw-.79f*look)/24,(pitch-.83f*lift)/20),1);
            // Briefly settle on a new point within the face, then hold it.
            // Keep both eyes together. Do not wander off a moving snowball.
            // Vary the two holds within each window using the room clock.
            // A new observer can recover the current gaze without replaying it.
            float window=Mathf.Floor(t/2.34f);
            float split=.51f+1.32f*Mathf.Repeat(window*.414214f+.31f,1);
            float index=2*window+(t-window*2.34f<split ? 0 : 1);
            float glance=Mathf.Repeat((index+1)*.618034f,1);
            float sample=Mathf.Repeat(glance*4.31f,1);
            var fixation=new Vector2(.18f*Mathf.Sin(glance*17),.13f*(2*sample-1));
            float settle=(1-chase)*(1-Mathf.Clamp01(target.magnitude));
            offset=Vector2.SmoothDamp(offset,fixation*settle,ref offsetSpeed,.055f,4,dt);
            aim=Vector2.SmoothDamp(aim,Vector2.ClampMagnitude(target+offset,1),ref speed,.057f,17,dt);
            relax=Mathf.Lerp(relax,settle*(1-.64f*alert),1-Mathf.Exp(-dt*6));
            float pupil=Mathf.Clamp01(chase+.23f*alert+.24f*aim.magnitude);
            widen=Mathf.Lerp(widen,pupil,1-Mathf.Exp(-dt*(pupil>widen?7:2.8f)));
        }

        internal void Lids(float t,float dt,float close,float hunt,float airborne,float rub)
        {
            // Stagger the two lids by a few milliseconds. In each interval use
            // a different latency and reopening speed, with occasional doubles.
            float window=Mathf.Floor(t/5.6f);
            float seed=Mathf.Repeat(.37f+window*.618034f,1);
            float age=t-window*5.6f-(.75f+3.6f*seed);
            float soft=relax*(.102f+.052f*Mathf.Sin(t*2.12f));
            for (int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                float b=age+side*(seed-.5f)*.019f;
                float reflex=Blink(b,.076f,.044f,.14f+.105f*seed);
                if (seed<.27f) reflex=Mathf.Max(reflex,.87f*Blink(b-.38f,.063f,.022f,.135f));
                float target=Mathf.Max(Mathf.Max(soft,close),reflex*(1-.94f*airborne)*(1-.88f*hunt));
                // Both eyes close on cheek contact. Release the far lid first.
                float brush=Ease((Mathf.Abs(rub)-.025f)/(.88f-side*Mathf.Sign(rub)*.04f));
                target=Mathf.Clamp01(Mathf.Max(target,brush));
                float old=i==0?lidLeft:lidRight;
                float lid=started?Mathf.Lerp(old,target,1-Mathf.Exp(-dt*(target>old?55:26))):target;
                if (i==0) lidLeft=lid; else lidRight=lid;
                skin.SetBlendShapeWeight(i,100*lid);
                float open=1-Ease((lid-.14f)/.68f);
                var shift=new Vector3(.0051f*aim.x,.0034f*aim.y,-.00165f*side*aim.x-.00052f*aim.y)*open;
                iris[i].localPosition=rest[i]+shift;
                iris[i].localScale=new Vector3(1+(.21f*widen-.05f)*open,1+.065f*widen*open,1);
                shine[i].localPosition=light[i]+shift*.61f-Vector3.forward*(lid*.005f);
                shine[i].localScale=Vector3.one*Mathf.Max(.001f,1-Ease((lid-.16f)/.30f));
            }
            started=true;
        }
    }
}
