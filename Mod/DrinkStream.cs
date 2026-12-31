using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    // A drink running over a lip: a rope of liquid that leaves with the cup's own speed, thins as it falls (what passes a
    // point stays the same while it goes faster), breaks into drops where it has become thin, and comes down on what is
    // there: into a mouth or a cup, onto a table, a floor, snow. Where it lands a pool grows by what has landed, and dries.
    // One mesh for all of it, one draw; nothing is worked on while nothing runs and nothing lies.
    internal sealed class DrinkStreams : IDisposable
    {
        const int MostLinks=420,MostSpots=120,MostPools=24;
        const float Thin=.0016f,Fall=9.81f,Lasts=26f;
        struct Link
        {
            internal Vector3 At,Was,Pace;internal float Volume,Age,Size,Phase,Ends;internal Color Tint,Raw;
            internal int Source,Order;internal bool Alive,Drop,First,Splash;internal Vector3? Into;
        }
        struct Spot { internal Vector3 At,Normal;internal float Size,Born,Turn;internal Color Tint; }
        sealed class Pool { internal Vector3 At,Normal;internal float Volume,Shown,Fed,Turn;internal Color Tint,Raw;internal bool Snow;internal float Most=.34f,Felt,Known4;internal Vector3 Edge;internal bool Runs;internal float Over; }
        readonly Link[] links=new Link[MostLinks];readonly Spot[] spots=new Spot[MostSpots];readonly List<Pool> pools=new List<Pool>();
        readonly GameObject root;readonly Mesh mesh;readonly Vector3[] at;readonly Color32[] tint;
        int nextLink,nextSpot,alive;bool lying;float nextDry;
        /// What reached the ground, a cup or a mouth since the last look, for the sound (m³) and where.
        internal float Landed,IntoCup;internal Vector3 LandedAt;
        // ---- the rope of one lip: a tube of real liquid, lit and shining, laid anew every frame through its beads
        const int Sides=8,Between=5,MostRings=230;
        sealed class RopeOf { internal int Source=-1,Next;internal float Fed=-9,Phase,Traced=-9,Ends=9;internal bool Struck;internal Vector3 Lip;internal RaycastHit Hit;internal float Far;internal GameObject Go;internal Mesh Mesh;internal MeshRenderer Drawn;internal MaterialPropertyBlock Light;internal readonly Vector3[] V=new Vector3[MostRings*Sides],N=new Vector3[MostRings*Sides];internal readonly int[] Beads=new int[MostLinks]; }
        readonly List<RopeOf> ropes=new List<RopeOf>();readonly Func<bool,Material> skin;Material thick,clear;static int[] tube;
        RopeOf Rope(int source)
        {
            RopeOf free=null;foreach(var r in ropes){if(r.Source==source)return r;if(Time.time-r.Fed>2.4f)free=r;}
            if(free==null&&ropes.Count>=30){free=ropes[0];foreach(var r in ropes)if(r.Fed<free.Fed)free=r;}
            if(free==null)
            {
                free=new RopeOf{Go=new GameObject("Running drink"),Mesh=new Mesh{name="Rope of a drink"},Light=new MaterialPropertyBlock()};free.Go.transform.SetParent(root.transform,true);
                if(tube==null)
                {
                    tube=new int[(MostRings-1)*Sides*6];
                    for(int r=0;r<MostRings-1;r++)for(int s=0;s<Sides;s++){int t=(r*Sides+s)*6,a=r*Sides+s,b=r*Sides+(s+1)%Sides;tube[t]=a;tube[t+1]=a+Sides;tube[t+2]=b;tube[t+3]=b;tube[t+4]=a+Sides;tube[t+5]=b+Sides;}
                }
                free.Mesh.MarkDynamic();free.Mesh.vertices=free.V;free.Mesh.normals=free.N;free.Mesh.triangles=tube;free.Mesh.bounds=new Bounds(Vector3.zero,Vector3.one*4000);
                free.Go.AddComponent<MeshFilter>().sharedMesh=free.Mesh;free.Drawn=free.Go.AddComponent<MeshRenderer>();free.Drawn.shadowCastingMode=ShadowCastingMode.Off;
                free.Drawn.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;free.Drawn.lightProbeUsage=LightProbeUsage.CustomProvided;free.Light.CopySHCoefficientArraysFrom(new[]{DrinkModels.NightLight});ropes.Add(free);
            }
            free.Source=source;free.Phase=0;return free;
        }
        static readonly int ColourId=Shader.PropertyToID("_Color"),BaseId=Shader.PropertyToID("_BaseColor");
        // One sees it from more than a metre and at the size of a thumbnail: it is drawn stouter than it is, never thinner than a finger's
        // breadth of light, and a stream near the eye less so.
        static float Stout(Vector3 at)=>Mathf.Lerp(1.15f,1.85f,Mathf.InverseLerp(.4f,1.4f,(at-eyeAt).magnitude));static Vector3 eyeAt;
        static float ThickAt(in Link l)=>Mathf.Max(.0026f,l.Size*Mathf.Sqrt(Mathf.Max(.35f,(l.Pace+Vector3.up*(Fall*l.Age)).magnitude)/Mathf.Max(l.Pace.magnitude,.35f)))*Stout(l.At);
        void Lay(RopeOf r)
        {
            int n=0;for(int i=0;i<MostLinks;i++)if(links[i].Alive&&!links[i].Drop&&links[i].Source==r.Source)r.Beads[n++]=i;
            if(n<2||r.Far>16){if(r.Go.activeSelf)r.Go.SetActive(false);return;}
            int between=r.Far<4?Between:r.Far<8?3:1;
            Array.Sort(r.Beads,0,n,byOrder??=Comparer<int>.Create((a,b)=>links[b].Order.CompareTo(links[a].Order)));
            // From the lip down. A gap (it stopped and began again) is a ring of no width on either side.
            int ring=0;Vector3 side=Vector3.right;ref var top=ref links[r.Beads[0]];
            void Put(RopeOf q,Vector3 at,Vector3 along,float thick,float wide)
            {
                if(ring>=MostRings)return;var x=Vector3.Cross(along,Vector3.up);if(x.sqrMagnitude>1e-6f)side=x.normalized;
                var other=Vector3.Cross(side,along).normalized;int v=ring*Sides;ring++;
                for(int s=0;s<Sides;s++){float a=s*2*Mathf.PI/Sides,c=Mathf.Cos(a),d=Mathf.Sin(a);q.V[v+s]=at+(side*(c*wide)+other*(d/wide))*thick;q.N[v+s]=(side*(c/wide)+other*(d*wide)).normalized;}
            }
            // (It hangs on the lip, wherever that has moved to since the last bead left.)
            if(Time.time-r.Fed<.05f&&(top.At-r.Lip).sqrMagnitude<.04f){var from=top.Pace.sqrMagnitude>1e-6f?top.Pace.normalized:Vector3.down;Put(r,r.Lip-from*.004f,from,ThickAt(top)*.6f,1.95f);Put(r,Vector3.Lerp(r.Lip,top.At,.4f),from,ThickAt(top),1.9f);}
            for(int k=0;k+1<n;k++)
            {
                ref var a=ref links[r.Beads[k]];ref var b=ref links[r.Beads[k+1]];
                bool joined=a.Order==b.Order+1&&!a.First&&(a.At-b.At).sqrMagnitude<.12f;var run=b.At-a.At;var along=run.sqrMagnitude>1e-9f?run.normalized:Vector3.down;
                if(!joined){Put(r,a.At,along,1e-5f,1);Put(r,b.At,along,1e-5f,1);continue;}
                // (Along the way each of the two was going: at thirty frames a second its beads lie centimetres apart.)
                float gap=a.Age<b.Age?b.Age-a.Age:.02f;var ta=a.Pace*gap;var tb=b.Pace*gap;float ra=ThickAt(a),rb=ThickAt(b);
                for(int s=0;s<between;s++)
                {
                    float t=s/(float)between,t2=t*t,t3=t2*t,age=Mathf.Lerp(a.Age,b.Age,t);
                    var p=a.At*(2*t3-3*t2+1)+ta*(t3-2*t2+t)+b.At*(3*t2-2*t3)+tb*(t3-t2);
                    float swell=Mathf.Min(1.05f,.05f*Mathf.Exp(age*7.5f)*Mathf.Lerp(1.6f,.6f,Mathf.InverseLerp(.002f,.012f,ra))),lump=1+swell*Mathf.Cos(Mathf.Lerp(a.Phase,b.Phase,t));
                    // It leaves the lip as a flat tongue and draws itself round.
                    float flat=1+.95f*Mathf.Exp(-age*16);
                    Put(r,p,Vector3.Slerp(a.Pace.normalized,b.Pace.normalized,t),Mathf.Max(1e-5f,Mathf.Lerp(ra,rb,t)*Mathf.Max(0,lump)),flat);
                }
            }
            ref var last=ref links[r.Beads[n-1]];var end=last.Pace.sqrMagnitude>1e-6f?last.Pace.normalized:Vector3.down;Put(r,last.At+end*ThickAt(last)*.6f,end,ThickAt(last)*.5f,1);
            for(int v=ring*Sides;v<r.V.Length;v++)r.V[v]=last.At;
            var c4=top.Raw;bool through=c4.a<.95f;r.Drawn.sharedMaterial=through?clear??=skin(true):thick??=skin(false);
            r.Light.SetColor(ColourId,c4);r.Light.SetColor(BaseId,c4);r.Drawn.SetPropertyBlock(r.Light);
            r.Mesh.vertices=r.V;r.Mesh.normals=r.N;if(!r.Go.activeSelf)r.Go.SetActive(true);
        }
        Comparer<int> byOrder;
        // Toppings that went over: they fall, bounce once or twice, roll or slap down flat, and lie a while in what was spilt.
        sealed class Fallen { internal GameObject Go;internal Vector3 At,Pace,Axis;internal Quaternion Turn;internal float Half,Spin,Born;internal bool Flat,Lies; }
        readonly List<Fallen> fallen=new List<Fallen>();
        internal void Drop(Mesh mesh,Material skin,Vector3 from,Quaternion turn,Vector3 pace)
        {
            if(fallen.Count>=36){UnityEngine.Object.Destroy(fallen[0].Go);fallen.RemoveAt(0);}
            var go=new GameObject("Fallen topping");go.transform.SetParent(root.transform.parent,true);go.transform.SetPositionAndRotation(from,turn);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=skin;r.shadowCastingMode=ShadowCastingMode.Off;
            var size=mesh.bounds.size;float low=Mathf.Min(size.y,Mathf.Min(size.x,size.z)),wide=Mathf.Max(size.x,size.z);
            fallen.Add(new Fallen{Go=go,At=from,Turn=turn,Pace=pace,Half=low*.5f,Flat=low<wide*.45f,Axis=UnityEngine.Random.onUnitSphere,Spin=UnityEngine.Random.Range(120,420),Born=Time.time});
        }
        void Falling(float dt)
        {
            for(int k=fallen.Count-1;k>=0;k--)
            {
                var f=fallen[k];float age=Time.time-f.Born;
                if(age>Lasts||!f.Go){if(f.Go)UnityEngine.Object.Destroy(f.Go);fallen.RemoveAt(k);continue;}
                if(age>Lasts-1.5f)f.Go.transform.localScale=Vector3.one*Mathf.Clamp01((Lasts-age)/1.5f);
                if(f.Lies)continue;
                f.Pace+=Vector3.down*(Fall*dt);var run=f.Pace*dt;float far=run.magnitude;
                if(far>1e-5f&&Physics.Raycast(f.At,run/far,out var hit,far+f.Half,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!(hit.rigidbody&&age<.15f))
                {
                    var n=hit.normal;float into=-Vector3.Dot(f.Pace,n);f.At=hit.point+n*f.Half;
                    f.Pace+=n*into*(f.Flat?1.05f:1.28f);var along=f.Pace-n*Vector3.Dot(f.Pace,n);f.Pace-=along*(f.Flat?.75f:.22f);
                    // Round things roll the way they go; flat ones come to lie on their side.
                    if(along.sqrMagnitude>1e-5f){f.Axis=Vector3.Cross(n,along).normalized;f.Spin=along.magnitude/Mathf.Max(f.Half,.004f)*Mathf.Rad2Deg*(f.Flat?.1f:.8f);}
                    if(f.Flat)f.Turn=Quaternion.Slerp(f.Turn,Quaternion.FromToRotation(f.Turn*Vector3.up,Vector3.Dot(f.Turn*Vector3.up,n)<0?-n:n)*f.Turn,.7f);
                    if(n.y>.5f&&f.Pace.magnitude<.14f){f.Lies=true;f.Spin=0;if(f.Flat)f.Turn=Quaternion.FromToRotation(f.Turn*Vector3.up,Vector3.Dot(f.Turn*Vector3.up,n)<0?-n:n)*f.Turn;}
                }
                else f.At+=run;
                f.Turn=Quaternion.AngleAxis(f.Spin*dt,f.Axis)*f.Turn;f.Go.transform.SetPositionAndRotation(f.At,f.Turn);
            }
        }
        const int Quads=MostLinks+MostSpots+MostPools;
        internal DrinkStreams(Transform parent,Material paint,Func<bool,Material> skin)
        {
            this.skin=skin;
            root=new GameObject("Running drinks");root.transform.SetParent(parent,true);
            at=new Vector3[Quads*4];tint=new Color32[at.Length];var uv=new Vector2[at.Length];var tris=new int[Quads*6];
            for(int i=0;i<Quads;i++)
            {
                int v=i*4,t=i*6,q=Quads-1-i;
                // (Pools first, then spots, then what is in the air: drawn in that order.) The atlas is the spill's: a round drop, a blot.
                bool pool=i>=MostLinks+MostSpots;var tile=pool?new Vector2(.5f,0):Vector2.zero;
                uv[v]=tile;uv[v+1]=tile+Vector2.right*.5f;uv[v+2]=tile+Vector2.one*.5f;uv[v+3]=tile+Vector2.up*.5f;
                int w=q*4;tris[t]=w;tris[t+1]=w+2;tris[t+2]=w+1;tris[t+3]=w;tris[t+4]=w+3;tris[t+5]=w+2;
            }
            mesh=new Mesh{name="Running drinks"};mesh.MarkDynamic();mesh.vertices=at;mesh.uv=uv;mesh.colors32=tint;mesh.triangles=tris;mesh.bounds=new Bounds(Vector3.zero,Vector3.one*4000);
            root.AddComponent<MeshFilter>().sharedMesh=mesh;var r=root.AddComponent<MeshRenderer>();r.sharedMaterial=paint;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;root.SetActive(false);
        }
        /// So much (m³) leaves a lip here in this frame. `into`: a mouth or the surface of a cup it is known to run into.
        internal void Run(int source,Vector3 lip,Vector3 pace,float volume,Color colour,float dt,Vector3? into)
        {
            // One link a frame is one bead of the rope. (At a low frame rate it is a longer one.)
            ref var l=ref links[nextLink];nextLink=(nextLink+1)%MostLinks;
            var wet=Color.Lerp(colour,Color.white,.19f)*.9f;wet.a=.94f;
            float speed=Mathf.Max(pace.magnitude,.35f);
            var said=Rope(source);bool first=Time.time-said.Fed>.07f;said.Fed=Time.time;said.Lip=lip;
            l=new Link{At=lip,Was=lip,Raw=colour,First=first,Pace=pace,Volume=volume,Source=source,Order=said.Next++,Alive=true,Into=into,Tint=wet,Size=Mathf.Sqrt(volume/Mathf.Max(dt,.004f)/(Mathf.PI*speed))};
            // Too little for a rope: it gathers at the lip and falls as a drop.
            // Round lumps swell along it nine times its thickness apart, and in the end it comes apart there (as every jet does).
            said.Phase+=2*Mathf.PI*speed*dt/Mathf.Clamp(l.Size*9,.018f,.11f);l.Phase=said.Phase;
            // Where it comes down is looked for once for all its beads, and again ten times a second (farther off less often).
            said.Far=(lip-eyeAt).magnitude;
            if(into==null&&Time.time-said.Traced>(said.Far<6?.1f:.3f)){said.Traced=Time.time;Trace(said,lip,pace);}
            l.Ends=into!=null?9:said.Ends;
            l.Drop=l.Size<Thin;if(l.Drop)l.Size=Mathf.Clamp(Mathf.Pow(volume*.24f,1f/3),.0016f,.005f);
            if(!root.activeSelf)root.SetActive(true);
        }
        static readonly RaycastHit[] hits=new RaycastHit[8];
        internal static float Cost;static readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();
        internal void Frame(float dt){watch.Restart();Run(dt);Cost=(float)watch.Elapsed.TotalMilliseconds;}
        void Run(float dt)
        {
            if(fallen.Count>0)Falling(dt);
            if(!root.activeSelf)return;
            var cam=Camera.main;if(!cam)return;var eye=eyeAt=cam.transform.position;alive=0;
            for(int i=0;i<MostLinks;i++)
            {
                ref var l=ref links[i];if(!l.Alive)continue;
                l.Age+=dt;if(!l.Splash||(i+Time.frameCount)%3==1)l.Was=l.At;l.Pace+=Vector3.down*(Fall*dt);
                // What is swallowed or caught is led there over the last of its way.
                if(l.Into is Vector3 goal)
                {
                    var to=goal-l.At;if(to.magnitude<.03f+l.Pace.magnitude*dt||l.At.y<goal.y-.02f){IntoCup+=l.Volume;LandedAt=goal;l.Alive=false;if(!l.Splash&&l.Order%2==0)Splash(goal,Vector3.up,l,1,.55f);continue;}
                    var flat=new Vector3(to.x,0,to.z);l.Pace+=Vector3.ClampMagnitude(flat*18-new Vector3(l.Pace.x,0,l.Pace.z)*4,30)*dt;
                }
                l.At+=l.Pace*dt;
                if(l.Age>2.2f){l.Alive=false;continue;}
                if(l.Into==null&&!l.Drop&&l.Source>=0)
                {
                    // (A bead of a rope comes down where the rope does.)
                    if(l.Age>=l.Ends){var r=Known(l.Source);if(r!=null&&r.Struck){l.At=r.Hit.point;Land(ref l,r.Hit);}else l.Alive=false;continue;}
                }
                else if(l.Into==null&&(l.Splash?(i+Time.frameCount)%3==0:true)&&(l.At-eye).sqrMagnitude<100&&Meets(ref l,out var hit)){Land(ref l,hit);continue;}
                alive++;
            }
            Draw(eye,cam.transform.right);foreach(var r in ropes)Lay(r);
            for(int k=pools.Count-1;k>=0;k--)if(Time.time-pools[k].Fed>Lasts*(pools[k].Snow?1.8f:1))pools.RemoveAt(k);
            if(alive==0&&!lying&&pools.Count==0)root.SetActive(false);
        }
        void Trace(RopeOf r,Vector3 lip,Vector3 pace)
        {
            const float Step=.09f;r.Struck=false;r.Ends=9;var a=lip;
            for(int k=1;k<=14;k++)
            {
                float t=k*Step;var b=lip+pace*t+Vector3.down*(.5f*Fall*t*t);var run=b-a;float far=run.magnitude;
                int n=Physics.RaycastNonAlloc(a,run/far,hits,far,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);float near=float.MaxValue;
                for(int i=0;i<n;i++)if(hits[i].distance<near&&!(hits[i].rigidbody&&k==1)){near=hits[i].distance;r.Hit=hits[i];}
                if(near<float.MaxValue){r.Struck=true;r.Ends=t-Step+Step*near/far;return;}
                a=b;
            }
        }
        RopeOf Known(int source){foreach(var r in ropes)if(r.Source==source)return r;return null;}
        // Where it strikes, some of it jumps up again: a crown of drops, wider and higher the more comes down and the faster.
        void Splash(Vector3 at,Vector3 up,Link from,int many,float height)
        {
            if((at-eyeAt).sqrMagnitude>49)return;
            for(int k=0;k<many;k++)
            {
                ref var d=ref links[nextLink];nextLink=(nextLink+1)%MostLinks;var side=UnityEngine.Random.onUnitSphere;side-=up*Vector3.Dot(side,up);
                var bright=Color.Lerp(from.Raw,Color.white,.34f);bright.a=.95f;
                d=new Link{At=at+up*.006f,Was=at+up*.006f,Pace=up*height*UnityEngine.Random.Range(.7f,1.5f)+side*height*UnityEngine.Random.Range(.35f,.95f),Volume=from.Volume*.02f,Raw=from.Raw,Tint=bright,
                    Source=-2,Alive=true,Drop=true,Splash=true,Age=.13f,Size=UnityEngine.Random.Range(.0022f,.0058f)};
            }
        }
        bool Meets(ref Link l,out RaycastHit best)
        {
            best=default;var run=l.At-l.Was;float far=run.magnitude;if(far<1e-5f)return false;
            int n=Physics.RaycastNonAlloc(l.Was,run/far,hits,far,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);float near=float.MaxValue;
            // (It does not land on the cup it has just left.)
            for(int i=0;i<n;i++)if(hits[i].distance<near&&!(hits[i].rigidbody&&l.Age<.12f)){near=hits[i].distance;best=hits[i];}
            return near<float.MaxValue;
        }
        void Land(ref Link l,RaycastHit hit)
        {
            l.Alive=false;Landed+=l.Volume;LandedAt=hit.point;
            if(!l.Splash){float strong=Mathf.Clamp01(l.Size/.010f);var from=l;Splash(hit.point,hit.normal,from,l.Order%2==0?1+Mathf.RoundToInt(2*strong):1,Mathf.Min(1.7f,.35f*l.Pace.magnitude)*(.6f+.4f*strong));}
            // On somebody or something that moves it is gone; it leaves no mark in the air when that walks away.
            if(hit.rigidbody)return;
            var ground=hit.collider.GetComponent<CabaretGround>();bool snow=ground&&ground.At(hit.point)==Materials.Type.Snow;
            var stain=l.Raw*.5f;if(snow)stain=Color.Lerp(l.Raw,new Color(.42f,.46f,.56f),.35f);stain.a=1;
            if(hit.normal.y>.6f)
            {
                Pool pool=null;float reach=float.MaxValue;
                foreach(var p in pools){float d=(p.At-hit.point).magnitude;if(d<Radius(p)+.07f&&Mathf.Abs(p.At.y-hit.point.y)<.03f&&d<reach){pool=p;reach=d;}}
                if(pool==null)
                {
                    if(pools.Count>=MostPools)pools.RemoveAt(0);
                    pools.Add(pool=new Pool{At=hit.point+hit.normal*.004f,Normal=hit.normal,Turn=UnityEngine.Random.value*6.28f,Tint=stain,Snow=snow,Shown=.006f});
                }
                float whole=pool.Volume+l.Volume;
                pool.Tint=Color.Lerp(pool.Tint,stain,l.Volume/Mathf.Max(whole,1e-9f));if(!pool.Runs)pool.At=Vector3.Lerp(pool.At,hit.point+hit.normal*.004f,.5f*l.Volume/Mathf.Max(whole,1e-9f));
                pool.Raw=Color.Lerp(pool.Raw,l.Raw,l.Volume/Mathf.Max(whole,1e-9f));if(pool.Runs)pool.Over+=l.Volume;else pool.Volume=whole;pool.Fed=Time.time;
            }
            // Every few beads a splash beside it.
            if(l.Order%4==0||l.Drop&&(!l.Splash||UnityEngine.Random.value<.35f))
            {
                var side=UnityEngine.Random.insideUnitSphere;side-=hit.normal*Vector3.Dot(side,hit.normal);var to=hit.point+side*Mathf.Min(.09f,.02f+l.Pace.magnitude*.012f);
                if(Physics.Raycast(to+hit.normal*.05f,-hit.normal,out var under,.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!under.rigidbody)
                {spots[nextSpot]=new Spot{At=under.point+under.normal*.003f,Normal=under.normal,Size=UnityEngine.Random.Range(.004f,.011f),Born=Time.time,Turn=UnityEngine.Random.value*6.28f,Tint=stain};nextSpot=(nextSpot+1)%MostSpots;}
            }
        }
        // A drink lies about two millimetres deep on a floor and sinks into snow over a smaller, darker place.
        static float Radius(Pool p)=>Mathf.Min(p.Most,Mathf.Sqrt(p.Volume/(Mathf.PI*(p.Snow?.007f:.0022f))));
        // A pool feels for the edge of what it lies on: there it stops growing, and whatever comes on top drips down from it.
        void Feel(Pool p)
        {
            if(p.Snow||p.Runs&&p.Over<=0)return;
            if(!p.Runs&&Time.time>p.Felt&&Radius(p)>p.Known4*1.08f)
            {
                p.Felt=Time.time+.15f;p.Known4=Radius(p);float r=Radius(p)+.012f;var x=Vector3.Cross(p.Normal,Mathf.Abs(p.Normal.z)<.9f?Vector3.forward:Vector3.right).normalized;var y=Vector3.Cross(p.Normal,x);
                for(int k=0;k<16;k++)
                {
                    float a=k*Mathf.PI/8;var way=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                    if(Physics.Raycast(p.At+way*r+p.Normal*.03f,-p.Normal,out var hit,.06f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!hit.rigidbody)continue;
                    // (How far it still reaches this way.)
                    float lo=0,hi=r;for(int i=0;i<6;i++){float m=(lo+hi)*.5f;if(Physics.Raycast(p.At+way*m+p.Normal*.03f,-p.Normal,.06f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))lo=m;else hi=m;}
                    if(!p.Runs||lo<p.Most){p.Most=Mathf.Max(.02f,lo);p.Edge=p.At+way*(lo+.012f)-p.Normal*.004f;}p.Runs=true;
                }
            }
            if(p.Over<=0)return;
            // From there it falls in drops, more of them the more comes.
            const float Drip=1.6e-6f;int most=3;
            while(p.Over>0&&most-->0)
            {
                float v=Mathf.Max(Drip,p.Over*.12f);p.Over-=v;ref var d=ref links[nextLink];nextLink=(nextLink+1)%MostLinks;var bright=Color.Lerp(p.Raw,Color.white,.25f);bright.a=.95f;
                var at4=p.Edge+Vector3.Cross(p.Normal,(p.Edge-p.At).normalized)*UnityEngine.Random.Range(-.02f,.02f);
                d=new Link{At=at4,Was=at4,Pace=Vector3.down*UnityEngine.Random.Range(.02f,.35f),Volume=v,Raw=p.Raw,Tint=bright,Source=-3,Alive=true,Drop=true,Age=.2f,Size=Mathf.Clamp(Mathf.Pow(v*.24f,1f/3)*1.2f,.0024f,.007f)};
            }
        }
        void Draw(Vector3 eye,Vector3 right)
        {
            foreach(var p in pools)Feel(p);
            for(int i=0;i<MostLinks;i++)
            {
                int v=i*4;ref var l=ref links[i];if(!l.Alive){at[v]=at[v+1]=at[v+2]=at[v+3]=Vector3.zero;continue;}
                // (What is part of a rope is drawn by Lay.)
                if(!l.Drop){at[v]=at[v+1]=at[v+2]=at[v+3]=Vector3.zero;continue;}
                var pace=l.Pace;var up=l.At-pace*.010f;float size=l.Size,back=size*.6f;
                var along=l.At-up;var side=Vector3.Cross(along,eye-l.At);side=side.sqrMagnitude<1e-10f?right:side.normalized;
                var reach=along.normalized*size*.6f;
                // (The drop's tile is soft at its edge: a little wider than the rope is.)
                at[v]=up-side*back*1.12f;at[v+1]=up+side*back*1.12f;at[v+2]=l.At+reach+side*size*1.12f;at[v+3]=l.At+reach-side*size*1.12f;
                tint[v]=tint[v+1]=tint[v+2]=tint[v+3]=l.Tint;
            }
            bool still=alive==0&&Time.time<nextDry;if(!still)
            {
                nextDry=Time.time+.25f;lying=false;
                for(int i=0;i<MostSpots;i++)
                {
                    float age=Time.time-spots[i].Born,dry=spots[i].Size>0?Mathf.Clamp01((Lasts-age)/9f):0;if(dry>0)lying=true;
                    Flat(MostLinks+i,spots[i].At,spots[i].Normal,spots[i].Turn,dry>0?spots[i].Size*(1+1.2f*Mathf.Clamp01(age/.12f)):0,spots[i].Tint,.5f*dry);
                }
            }
            for(int k=0;k<MostPools;k++)
            {
                int quad=MostLinks+MostSpots+k;if(k>=pools.Count){Flat(quad,default,Vector3.up,0,0,default,0);continue;}
                var p=pools[k];float to=Radius(p);p.Shown=Mathf.Lerp(p.Shown,to,1-Mathf.Exp(-Time.deltaTime*5));
                Flat(quad,p.At,p.Normal,p.Turn,p.Shown*1.18f,p.Tint,.78f*Mathf.Clamp01((Lasts*(p.Snow?1.8f:1)-(Time.time-p.Fed))/9f));
            }
            mesh.vertices=at;mesh.colors32=tint;
        }
        void Flat(int quad,Vector3 p,Vector3 n,float turn,float half,Color c,float alpha)
        {
            int v=quad*4;if(half<=0){at[v]=at[v+1]=at[v+2]=at[v+3]=Vector3.zero;return;}
            var x=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized;var y=Vector3.Cross(n,x);
            float cs=Mathf.Cos(turn),sn=Mathf.Sin(turn);var u=(x*cs+y*sn)*half;var w=(y*cs-x*sn)*half;
            at[v]=p-u-w;at[v+1]=p+u-w;at[v+2]=p+u+w;at[v+3]=p-u+w;c.a=alpha;tint[v]=tint[v+1]=tint[v+2]=tint[v+3]=c;
        }
        public void Dispose(){foreach(var f in fallen)if(f.Go)UnityEngine.Object.Destroy(f.Go);fallen.Clear();foreach(var r in ropes)if(r.Mesh)UnityEngine.Object.Destroy(r.Mesh);if(root)UnityEngine.Object.Destroy(root);if(mesh)UnityEngine.Object.Destroy(mesh);}
    }
}
