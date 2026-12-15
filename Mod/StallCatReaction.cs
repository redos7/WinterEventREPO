using UnityEngine;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // One event can take the cat's attention at a time. The room supplies the
    // age of direct interactions, so joining halfway through play works too.
    internal readonly struct StallCatReaction
    {
        internal enum Kind { None, Play, Stroke, Visitor, Rush, Snow, Listen, Scent, Track }
        internal readonly Kind Event;
        internal readonly float Age;
        internal readonly bool Familiar;

        internal StallCatReaction(Kind kind, float age, bool familiar = false)
        {
            Event = kind;
            Age = age;
            Familiar = familiar;
        }

        internal float Pulse(Kind kind, float start, float peak, float end)
            => Event == kind ? Ease((Age-start)/(peak-start))*Ease((end-Age)/(end-peak)) : 0;

        internal const float Duration = 4.2f;
        internal const float First = .98f, Second = 1.92f, Catch = 3.02f;

        // A soft, striped ball. Free fall followed by small dissipating bounces
        // on each change of direction. Horizontal speed decays between paw hits.
        internal Vector3 Ball(out float roll, out float size)
        {
            float t = Age;
            float side = Familiar ? -1 : 1;
            float x, z, y = 0;
            float Coast(float u) => u*(1.65f-.65f*u);
            float Bounce(float time, float span)
            {
                float dt = Mathf.Clamp(time,0,span);
                return .5f*9.81f/StallCatRig.Scale*dt*(span-dt);
            }
            if (t < First)
            {
                float u = Coast(t/First);
                x = Mathf.Lerp(-.10f,.091f,u);
                z = Mathf.Lerp(.38f,.205f,u);
                y = .30f*(1-Mathf.Pow(Mathf.Clamp01((t-.14f)/.227f),2))
                    + Bounce(t-.367f,.197f)+Bounce(t-.564f,.085f);
            }
            else if (t < Second)
            {
                float u = Coast((t-First)/(Second-First));
                x = Mathf.Lerp(.091f,-.091f,u);
                z = .205f+.041f*4*u*(1-u);
                y = Bounce(t-First,.238f)+Bounce(t-First-.238f,.103f);
            }
            else if (t < Catch)
            {
                float u = Coast((t-Second)/(Catch-Second));
                x = Mathf.Lerp(-.091f,.031f,u);
                z = .205f+.034f*4*u*(1-u);
                y = Bounce(t-Second,.173f)+Bounce(t-Second-.173f,.075f);
            }
            else
            {
                float release = Mathf.Clamp01((t-3.66f)/.54f);
                x = .031f-.027f*Ease((t-Catch)/.25f)-.107f*release;
                z = .205f-.023f*Ease((t-Catch)/.25f)+.245f*release;
                y = Bounce(t-3.66f,.15f);
            }
            size = Ease(t/.125f)*Ease((Duration-t)/.16f);
            roll = -side*x* Mathf.Rad2Deg/.041f;
            return new Vector3(x*side,.042f+y,z);
        }
    }
}
