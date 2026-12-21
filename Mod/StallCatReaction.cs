using UnityEngine;
using Reaction = StarlightCabaret.StallCatReaction.Kind;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // One event can take the cat's attention at a time. The room supplies the
    // age of direct interactions, so joining halfway through play works too.
    internal readonly struct StallCatReaction
    {
        internal enum Kind { None, Play, Stroke, Treat, Visitor, Rush, Snow, Listen, Scent, Track, Gift, Flakes, Pop, Spark, Steam, Stir, Nuzzle }
        internal readonly Kind Event;
        internal readonly float Age;
        internal readonly bool Familiar;
        // Choose a side at onset. A target crossing the nose cannot swap
        // the raised paw or the listening ear halfway through a gesture.
        internal readonly float Side;

        internal StallCatReaction(Kind kind, float age, bool familiar = false, float side = 1)
        {
            Event = kind;
            Age = age;
            Familiar = familiar;
            Side = side;
        }

        internal float Pulse(float start, float peak, float end)
            => Ease((Age-start)/(peak-start))*Ease((end-Age)/(end-peak));

        internal float Pulse(Kind kind, float start, float peak, float end)
            => Event == kind ? Pulse(start,peak,end) : 0;

        internal const float Duration = 4.2f;
        internal const float First = .98f, Second = 1.92f, Catch = 3.02f;

        internal const float Release = 3.66f;

        // Accumulate the roll along the path, including the arcs between
        // paws. Derive it from action age so a new observer sees the same
        // threads on top even when joining midway through a game.
        internal Vector3 Ball(out Quaternion roll, out float size)
        {
            float t=Age, side=Familiar ? -1 : 1;
            Vector3 at=new Vector3(-side*.10f,0,.38f);
            Quaternion spin=Quaternion.Euler(0,17,0);
            void RollTo(float x,float z)
            {
                var next=new Vector3(side*x,0,z);
                var delta=next-at;
                if (delta.sqrMagnitude>1e-12f)
                    spin=Quaternion.AngleAxis(delta.magnitude*Mathf.Rad2Deg/.041f,Vector3.Cross(Vector3.up,delta))*spin;
                at=next;
            }
            float Coast(float start,float end)
            {
                float u=Mathf.Clamp01((t-start)/(end-start));
                return u*(1.65f-.65f*u);
            }
            void Across(float u,float x0,float x1,float bow)
            {
                for (int i=1;i<=6;i++)
                {
                    float v=Mathf.Min(u,i/6f);
                    RollTo(Mathf.Lerp(x0,x1,v),.205f+bow*4*v*(1-v));
                    if (v>=u) break;
                }
            }
            float approach=Coast(0,First);
            RollTo(Mathf.Lerp(-.10f,.091f,approach),Mathf.Lerp(.38f,.205f,approach));
            if (t>First) Across(Coast(First,Second),.091f,-.091f,.041f);
            if (t>Second) Across(Coast(Second,Catch),-.091f,.031f,.034f);
            if (t>Catch)
            {
                float draw=Ease((t-Catch)/.25f);
                RollTo(.031f-.027f*draw,.205f-.023f*draw);
            }
            if (t>Release)
            {
                float away=Coast(Release,Duration);
                RollTo(.004f-.107f*away,.182f+.245f*away);
            }
            roll=spin;
            size=Ease(t/.125f)*Ease((Duration-t)/.16f);
            // Successive impacts shed height. Keep the shrinking toy in
            // contact with the floor as it rolls out from under the paw.
            float Bounce(float time,float span)
            {
                float dt=Mathf.Clamp(time,0,span);
                return .5f*9.81f/StallCatRig.Scale*dt*(span-dt);
            }
            at.y=.042f*size+.30f*(1-Mathf.Pow(Mathf.Clamp01((t-.14f)/.227f),2))
                +Bounce(t-.367f,.197f)+Bounce(t-.564f,.085f)
                +Bounce(t-First,.238f)+Bounce(t-First-.238f,.103f)
                +Bounce(t-Second,.173f)+Bounce(t-Second-.173f,.075f)
                +Bounce(t-Release,.15f);
            return at;
        }
    }

    // Small responses ride on top of the travelling rig. Keep their
    // offsets in body space so a new target, a stroke or the end of a
    // stop can release a lifted paw without snapping it to the floor.
    internal struct StallCatGesture
    {
        internal Vector3 Head, Chest, Left, Right;
        internal float Blink, Pin, LeftEar, RightEar, Tail, Jaw;

        internal void Step(StallCatReaction r, Vector3 target, float rest, float sleep, float dt, bool reset)
        {
            if (reset) this=default;
            Vector3 head=default, chest=default, paw=default;
            float blink=0, pin=0, ear=0, tail=0, jaw=0;
            float side=r.Side;
            switch (r.Event)
            {
                case Reaction.Gift:
                    // Watch the bow, cock one wrist and pat low. A parcel
                    // beyond reach only gets the crouch and the look.
                    float wind=r.Pulse(.02f,.35f,.68f);
                    float near=Ease((.8f-target.magnitude)/.27f)*Ease((.64f-target.y)/.24f)*Ease(target.z/.14f);
                    float pat=r.Pulse(.43f,.68f,1.06f)*near*rest;
                    float tuck=r.Pulse(.19f,.47f,.98f)*near*rest;
                    head=new Vector3(11*wind,0,-side*15*wind);
                    chest=new Vector3(-side*.022f*tuck,-.029f*wind*rest,.03f*pat);
                    paw=new Vector3(side*.025f*tuck,.092f*tuck+.021f*pat,.135f*pat-.015f*tuck);
                    tail=side*29*r.Pulse(.05f,.37f,.93f);
                    break;
                case Reaction.Flakes:
                    // Reach high, then sweep across the nose on the way down.
                    float reach=r.Pulse(.48f,.91f,1.39f)*rest;
                    float rake=r.Pulse(.89f,1.16f,1.46f)*rest;
                    head=new Vector3(-12*r.Pulse(.12f,.52f,1.11f)+14*rake,0,side*10*reach);
                    chest=new Vector3(-side*.026f*reach,.019f*reach-.014f*rake,.012f*rake);
                    paw=new Vector3(side*(.05f*reach-.068f*rake),.191f*reach+.031f*rake,.066f*reach+.084f*rake);
                    blink=.76f*r.Pulse(1.06f,1.16f,1.37f);
                    tail=-side*24*reach;
                    break;
                case Reaction.Pop:
                    float duck=r.Pulse(0,.115f,.56f);
                    float peek=r.Pulse(.36f,.89f,1.82f);
                    head=new Vector3(22*duck-8*peek,-side*14*duck,side*(9*duck-18*peek));
                    chest=new Vector3(-side*.019f*duck,-.058f*duck+.012f*peek,-.046f*duck)*rest;
                    pin=r.Pulse(0,.10f,.68f);
                    blink=r.Pulse(0,.09f,.37f);
                    tail=side*38*r.Pulse(.04f,.21f,.71f);
                    break;
                case Reaction.Spark:
                    // Watch a distant light. Draw the nose back and narrow
                    // the eyes as the moving tip approaches the face.
                    float watch=r.Pulse(0,.54f,2.52f);
                    float shy=watch*Ease((1.18f-Vector3.Distance(target,new Vector3(0,.30f,.16f)))/.77f);
                    head=new Vector3(-11*shy,-side*16*shy,side*(17*watch-30*shy));
                    chest=new Vector3(-side*.025f*shy,.011f*watch,-.044f*shy)*rest;
                    blink=.69f*shy;
                    pin=.76f*shy;
                    tail=side*(22*r.Pulse(.13f,.39f,.95f)-19*r.Pulse(.78f,1.18f,1.87f));
                    break;
                case Reaction.Steam:
                    float inhale=r.Pulse(.17f,.51f,.73f);
                    float sneeze=r.Pulse(.54f,.76f,1.12f);
                    float recover=r.Pulse(.82f,1.06f,1.58f);
                    head=new Vector3(-12*inhale+35*sneeze-6*recover,0,side*11*recover);
                    chest=new Vector3(0,.018f*inhale-.033f*sneeze,.029f*sneeze)*rest;
                    blink=r.Pulse(.47f,.68f,1.13f);
                    jaw=.57f*sneeze;
                    pin=.8f*sneeze;
                    tail=side*28*sneeze;
                    break;
                case Reaction.Listen:
                    // The nearer ear catches the chime first. Tilt towards
                    // that side as the ear relaxes, even if the bell moves.
                    ear=.88f*r.Pulse(0,.12f,.59f)-.23f*r.Pulse(.46f,.63f,.92f);
                    head.z=-side*21*r.Pulse(.07f,.36f,1.54f);
                    break;
                case Reaction.Stir:
                    // A single ear turns towards a quiet chime. Keep the
                    // cheek on the blanket and the lids closed.
                    ear=sleep*(r.Pulse(0,.15f,.56f)-.42f*r.Pulse(.38f,.53f,.83f));
                    tail=side*sleep*21*r.Pulse(.19f,.49f,1.21f);
                    break;
                case Reaction.Nuzzle:
                    float offer=r.Pulse(.04f,.58f,1.53f)*rest;
                    head=new Vector3(6*offer,-side*24*offer,-side*29*offer);
                    chest=new Vector3(side*.027f,.012f,.029f)*offer;
                    blink=r.Pulse(.18f,.63f,1.42f);
                    tail=side*18*offer;
                    break;
            }
            float follow=reset ? 1 : 1-Mathf.Exp(-24*dt);
            Head=Vector3.Lerp(Head,head,follow);
            Chest=Vector3.Lerp(Chest,chest,follow);
            Left=Vector3.Lerp(Left,side<0 ? paw : Vector3.zero,follow);
            Right=Vector3.Lerp(Right,side>0 ? paw : Vector3.zero,follow);
            LeftEar=Mathf.Lerp(LeftEar,side<0 ? ear : 0,follow);
            RightEar=Mathf.Lerp(RightEar,side>0 ? ear : 0,follow);
            Pin=Mathf.Lerp(Pin,pin,follow);
            Tail=Mathf.Lerp(Tail,tail,follow);
            Blink=Mathf.Lerp(Blink,blink,follow);
            Jaw=Mathf.Lerp(Jaw,jaw,follow);
        }
    }
}
