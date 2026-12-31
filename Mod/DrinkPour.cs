using System;
using UnityEngine;
namespace StarlightCabaret
{
    // How a drink leaves its vessel: the world's own rule (Server/src/pour.rs), run here too so that the stream starts the
    // moment one tips. Leaning, a vessel keeps what fits under a plane through the lowest point of its lip; what stands over
    // that runs off as over a weir. Amounts are parts of a full drink (1: as served). The world's amount is the true one.
    internal sealed class DrinkPour
    {
        const int Leans=73;const float LeanStep=2.5f,Cling=.0025f,Weir=.8f,Quickest=.45f,Lying=4f,Jolt=38f,Slop=.006f;
        readonly float[] holds=new float[Leans];readonly float full,lip,mouth,near;
        /// A full drink, in cubic metres.
        internal float Full=>full;
        static readonly DrinkPour[] all=new DrinkPour[LiquidShape.Kinds.Length];
        internal static DrinkPour Of(int kind)=>all[kind]??=new DrinkPour(LiquidShape.Kinds[kind]);
        /// The same for a glass of the bar (0 to 11), as large as it is drawn and as the world has it (Server/src/glass_vessels.rs).
        internal static DrinkPour OfGlass(int cocktail)=>glasses[cocktail]??=new DrinkPour(GlassKind(cocktail));
        static readonly DrinkPour[] glasses=new DrinkPour[GlassShape.All.Length];
        internal static LiquidShape.Kind GlassKind(int cocktail)
        {
            var g=GlassShape.All[cocktail];const float size=GlassShape.Drawn;
            return new LiquidShape.Kind{Name=g.Name,Level=g.Level*size,Lip=g.Top*size,Wall=g.Wall(size)};
        }
        DrinkPour(LiquidShape.Kind k)
        {
            lip=Radius(k.Wall,k.Lip);mouth=Mathf.PI*lip*lip;full=UnderLip(k,0,k.Level);
            for(int i=0;i<Leans;i++)
            {
                holds[i]=UnderLip(k,i*LeanStep*Mathf.Deg2Rad,k.Lip)/full;
                if(i>0)holds[i]=Mathf.Min(holds[i],holds[i-1])*(1-Mathf.Clamp01((i*LeanStep-75)/12.5f));
            }
            near=1-Mathf.Clamp01(Lean(1)*Mathf.Rad2Deg/55);
        }
        static float Radius(float[] w,float y)
        {
            float r=0;
            for(int k=0;k+3<w.Length;k+=2)
            {
                float a=w[k],b=w[k+2];if(y<a-1e-6f||y>b+1e-6f)continue;
                r=Mathf.Max(r,b-a<1e-6f?Mathf.Max(w[k+1],w[k+3]):Mathf.Lerp(w[k+1],w[k+3],(y-a)/(b-a)));
            }
            return r;
        }
        static float UnderLip(LiquidShape.Kind k,float lean,float top)
        {
            const int Slices=400;float bottom=k.Wall[0],s=Mathf.Sin(lean),c=Mathf.Cos(lean),plane=c*k.Lip-s*Radius(k.Wall,k.Lip),h=(top-bottom)/Slices,sum=0;
            for(int i=0;i<Slices;i++)
            {
                float y=bottom+(i+.5f)*h,r=Radius(k.Wall,y),q=s>1e-5f?(plane-c*y)/s:plane>c*y?float.MaxValue:float.MinValue;
                sum+=(q>=r?Mathf.PI*r*r:q<=-r?0:r*r*(Mathf.PI-Mathf.Acos(q/r))+q*Mathf.Sqrt(r*r-q*q))*h;
            }
            return sum;
        }
        /// Part of a full drink that stays in it, `lean` (radians) between its axis and what is up to the drink.
        internal float Holds(float lean)
        {
            float at=Mathf.Clamp(lean*Mathf.Rad2Deg/LeanStep,0,Leans-1);int i=Mathf.Min((int)at,Leans-2);
            return holds[i]+(holds[i+1]-holds[i])*(at-i);
        }
        /// How far (radians) it leans before so much of a drink comes to its lip.
        internal float Lean(float amount)
        {
            for(int i=1;i<Leans;i++)if(holds[i]<amount)return (i-1+Mathf.InverseLerp(holds[i-1],holds[i],amount))*LeanStep*Mathf.Deg2Rad;
            return Mathf.PI;
        }
        /// How fast it runs over (parts of a full drink a second).
        internal float Flow(float amount,float lean)
        {
            float over=amount-Holds(lean),head=over*full/mouth;
            if(amount<=0||over<=0||head<=Cling*Mathf.Clamp01((Mathf.Cos(lean)-.2f)/.6f))return 0;
            float down=lean>Mathf.PI/2?1:Mathf.Sin(lean);
            return Mathf.Min(Weir*Mathf.Sqrt(4*9.81f*lip)*head*head/full+over*Lying*down*down,1/Quickest);
        }
        /// What a jolt throws over the rim of a cup in somebody's hand (parts a second), by how hard it is pushed (m/s²), how full it is
        /// and how near the rim its drink stands. A walk pushes it up to 25, a run, a jump or a whirl round 40 to 100.
        internal float Slops(float amount,float push)=>Mathf.Max(0,push-Jolt)*Slop*Mathf.Clamp01((amount-.55f)/.45f)*near;
        /// What leaves it in `dt`, never more than stands over the lip.
        internal float Runs(float amount,float lean,float dt)=>Mathf.Min(Flow(amount,lean)*dt,Mathf.Min(Mathf.Max(0,amount-Holds(lean)),Mathf.Max(0,amount)));
    }
}
