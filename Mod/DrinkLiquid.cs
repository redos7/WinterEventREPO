using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace StarlightCabaret
{
    // The drink in one cup, as a liquid. Its surface is a plane level in the world, at the height the cup's volume
    // of drink (three sips, the server's count) fills the vessel to however it is turned, and it sloshes: the slope
    // of the plane is a damped spring that the cup's acceleration drives (a liquid's surface lies square to gravity
    // less the acceleration), and a quick turn of the cup drags it round with the walls for a moment. Its frequency is
    // the vessel's first sloshing mode for how wide and how deep the drink is, integrated in steps of at most 1/240 s.
    // Drawn by the GPU (LiquidShaders, 2.25): the vessel's inside as one volume per kind, cut per pixel at the plane, the
    // surface where the eye looks down through it, with rings of ripples (a sip, a knock, a jolt), the meniscus, Fresnel
    // and, in a glass, Beer–Lambert colour by how far one looks through it; per cup only a MaterialPropertyBlock changes.
    // Where those shaders cannot be had, the surface (and a glass's side) is a small mesh made on the CPU as before.
    // The garnish floats on it, hot drinks steam and the sparkling wine fizzes.
    internal sealed class DrinkLiquid : MonoBehaviour
    {
        /// What every cup's liquid cost this frame and at worst lately (milliseconds), and how many were rebuilt.
        internal static float Cost,Worst;internal static int Rebuilt,Moving;static float worstSince;
        /// Rebuild every cup that changed, seen or not, near or far (the worst case, for measuring it).
        internal static bool Unculled;
        /// What the world says is in it (a part of a full drink), and what is still to be made up of the difference to what is drawn.
        float told=1,owed;DrinkPour pour;
        // What has run over the lip here all in all, and what it was a moment ago: the world's word is about then.
        float ran;readonly float[] pastRan=new float[64],pastTime=new float[64];int past;
        internal float Remaining=>fill;
        /// It runs over its lip: from where, how fast, how much of a full drink, in what time.
        internal static Action<DrinkLiquid,Vector3,Vector3,float,float> Runs;
        internal bool SpilledEmpty {get;private set;}
        internal sealed class Look
        {
            internal LiquidShape Shape;internal Material Surface,Body,Finish,Remains,Steam,Bubble,Drink;internal Mesh Dregs,Volume;internal Mesh[] Loose;
            internal int[] SurfaceTriangles,BandTriangles;internal MaterialPropertyBlock Light;
        }
        Look look;LiquidShape shape;Mesh mesh;MeshRenderer drawn;Renderer vessel;GameObject dregs;
        Vector3[] vertices,normals,side,sideNormals;Vector2[] uv;readonly float[] reach=new float[LiquidShape.ReachLength];
        // The slope of the surface off level (x and z of its normal over its y, in the world) and how fast it changes.
        Vector2 tilt,spin;Vector3 middle,rough,smoothed,up;Transform carrier;
        float fill=1,plane,builtFill=-1;Vector2 builtTilt;Quaternion builtTurn;bool built;int order;
        bool ridingRipple;
        // What floats in it, one by one: where across the surface (about the axis, in the vessel's frame), how it drifts and turns.
        sealed class Topping { internal Transform At;internal LiquidShape.Floater Body;internal Vector2 P,V;internal float Yaw,Turning,Small=1;internal Vector3 Base;internal bool Gone;internal int From=-1,Which; }
        Topping[] toppings=Array.Empty<Topping>();bool drifting;
        /// One goes over the lip: which mesh, from where, how it lay, how fast.
        internal static Action<DrinkLiquid,Mesh,Material,Vector3,Quaternion,Vector3> Falls;
        static int count;
        // ---- drawn by the GPU: the block of this cup's own values, and what goes in it
        bool gpu;MaterialPropertyBlock block;Vector4 ripA,ripB,stir;bool blockDirty=true;float nextFizzRing;
        static readonly int PlaneId=Shader.PropertyToID("_Plane"),RipAId=Shader.PropertyToID("_RipA"),RipBId=Shader.PropertyToID("_RipB"),StirId=Shader.PropertyToID("_Stir");
        /// The local hand has less jitter than an interpolated remote prop.
        internal bool Held;
        /// In somebody's hand, or just out of it: a hand is steady (pour.rs).
        internal float SteadyUntil=-1;
        Vector3 pushed;
        internal void Init(Look look)
        {
            this.look=look;shape=look.Shape;order=count++;pour=DrinkPour.Of(Array.IndexOf(LiquidShape.Kinds,shape.K));
            var go=new GameObject("Liquid");go.transform.SetParent(transform,false);
            vessel=GetComponent<Renderer>();
            if(look.Drink&&look.Volume)
            {
                gpu=true;go.AddComponent<MeshFilter>().sharedMesh=look.Volume;drawn=go.AddComponent<MeshRenderer>();drawn.sharedMaterial=look.Drink;
                drawn.shadowCastingMode=ShadowCastingMode.Off;drawn.receiveShadows=false;drawn.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;drawn.lightProbeUsage=LightProbeUsage.Off;
                // (Its ambient is the material's: only instanced values per cup, so that cups of a kind draw together.)
                block=new MaterialPropertyBlock();
                InitRest();return;
            }
            mesh=new Mesh{name="Drink liquid • "+shape.K.Name};mesh.MarkDynamic();
            int n=LiquidShape.SurfaceVertices+(shape.K.Glass?LiquidShape.BandVertices:0);
            vertices=new Vector3[n];normals=new Vector3[n];uv=new Vector2[n];
            if(shape.K.Glass){side=new Vector3[LiquidShape.BandVertices];sideNormals=new Vector3[LiquidShape.BandVertices];}
            mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;
            mesh.subMeshCount=shape.K.Glass?2:1;mesh.SetTriangles(look.SurfaceTriangles,0,false);if(shape.K.Glass)mesh.SetTriangles(look.BandTriangles,1,false);
            // The drink stays inside the vessel: its box is the vessel's inside (and what floats over it).
            float r=shape.RadiusMost+.005f;mesh.bounds=new Bounds(new Vector3(shape.K.Axis,(shape.Bottom+shape.K.Lip)*.5f+.02f,0),new Vector3(r*2,shape.K.Lip-shape.Bottom+.06f,r*2));
            go.AddComponent<MeshFilter>().sharedMesh=mesh;drawn=go.AddComponent<MeshRenderer>();
            drawn.sharedMaterials=shape.K.Glass?new[]{look.Surface,look.Body}:new[]{look.Surface};Dress(drawn);
            InitRest();
        }
        void InitRest()
        {
            toppings=new Topping[look.Loose.Length];
            for(int i=0;i<toppings.Length;i++)
            {
                var f=new GameObject("Garnish");f.transform.SetParent(transform,false);f.AddComponent<MeshFilter>().sharedMesh=look.Loose[i];
                var fr=f.AddComponent<MeshRenderer>();fr.sharedMaterial=look.Finish;Dress(fr);var body=shape.Loose[i];
                toppings[i]=new Topping{At=f.transform,Body=body,P=body.Anchor};
            }
            // What is left in an emptied cup: a film of the drink at the bottom (and its name is what the checks look for).
            dregs=new GameObject("Empty");dregs.transform.SetParent(transform,false);dregs.AddComponent<MeshFilter>().sharedMesh=look.Dregs;
            var dr=dregs.AddComponent<MeshRenderer>();dr.sharedMaterial=look.Remains;Dress(dr);dregs.SetActive(false);
            up=transform.up;middle=transform.TransformPoint(Middle());carrier=transform.parent;
            if(shape.K.Air==1&&look.Steam)Steaming();
            if(shape.K.Air==2&&look.Bubble)Fizzing();
            Build();
        }
        /// Things of other drinks that came over with a stream (the world's list of [kind, which]).
        internal static Func<int,Look> LookOf;
        internal void Strangers(Newtonsoft.Json.Linq.JArray list)
        {
            int have=0;foreach(var o in toppings)if(o.From>=0)have++;int want=list?.Count??0;if(have==0&&want==0)return;
            bool same=have==want;if(same){int k=0;foreach(var o in toppings)if(o.From>=0){if((int)list[k][0]!=o.From||(int)list[k][1]!=o.Which){same=false;break;}k++;}}
            if(same)return;
            var now=new List<Topping>();var old=new List<Topping>();foreach(var o in toppings)(o.From>=0?old:now).Add(o);
            for(int k=0;k<want;k++)
            {
                int kind=(int)list[k][0],which=(int)list[k][1];int at=old.FindIndex(o=>o.From==kind&&o.Which==which);
                if(at>=0){now.Add(old[at]);old.RemoveAt(at);continue;}
                var from=LookOf?.Invoke(kind);if(from==null||which>=from.Loose.Length)continue;
                var f=new GameObject("Garnish");f.transform.SetParent(transform,false);f.AddComponent<MeshFilter>().sharedMesh=from.Loose[which];var fr=f.AddComponent<MeshRenderer>();fr.sharedMaterial=from.Finish;Dress(fr);
                now.Add(new Topping{At=f.transform,Body=from.Shape.Loose[which],P=UnityEngine.Random.insideUnitCircle*.01f,From=kind,Which=which});Kick(UnityEngine.Random.insideUnitCircle*.5f);
            }
            foreach(var o in old)Destroy(o.At.gameObject);
            toppings=now.ToArray();built=false;
        }
        /// Marshmallows get smaller in a hot drink, once somebody has taken the cup up.
        void Melt(float dt)
        {
            if(shape.K.Air!=1||fill<.05f||SteadyUntil<0)return;
            foreach(var o in toppings)if(!o.Gone&&(o.From==0||o.From<0&&shape.K.Name=="Cocoa")&&o.Small>.62f){o.Small-=dt*.0016f;}
        }
        /// Which of them are still in the cup, by the world's word. One that is gone went over the lip, unless `drunk` or not seen.
        internal void Toppings(int left,bool flung,bool eaten=false)
        {
            for(int i=0;i<toppings.Length;i++)
            {
                var o=toppings[i];if(o.From>=0)continue;bool gone=(left>>i&1)==0;if(gone==o.Gone)continue;
                o.Gone=gone;o.At.gameObject.SetActive(!gone);
                if(!gone){o.Small=1;o.P=o.Body.Anchor;o.V=Vector2.zero;o.Yaw=o.Turning=0;continue;}
                if(!eaten&&transform.gameObject.activeInHierarchy)Falls?.Invoke(this,look.Loose[i],look.Finish,o.At.position,o.At.rotation,smoothed+UnityEngine.Random.insideUnitSphere*(flung?.8f:.15f));
            }
            built=false;
        }
        // They go with the drink: its surface runs to and fro under a swing, round with the cup, and toward the lip when it pours.
        // The wall and one another they only touch.
        void Drift(float dt,Vector3 turned,float toLip,Vector3 lipWay)
        {
            if(toppings.Length==0||dt<=0)return;
            var local=transform.InverseTransformDirection(new Vector3(spin.x,0,spin.y));float level=Mathf.Clamp(Level,shape.Bottom,shape.K.Lip),wide=Mathf.Max(.004f,shape.R(level)),deep=level-shape.Bottom;
            var pull=transform.InverseTransformDirection(lipWay);bool moves=false;
            for(int i=0;i<toppings.Length;i++)
            {
                var o=toppings[i];if(o.Gone)continue;
                float edge=1-Mathf.Clamp01(o.P.sqrMagnitude/(wide*wide))*.8f;
                // (The first mode moves the surface sideways by about a third of the depth for every unit of slope.)
                var flow=-new Vector2(local.x,local.z)*(deep*.34f*edge)+new Vector2(pull.x,pull.z)*(toLip*.22f);
                o.V+=(flow-o.V)*(1-Mathf.Exp(-dt*7));o.V*=Mathf.Exp(-dt*.5f);
                o.Turning+=(Vector2.Dot(new Vector2(-o.P.y,o.P.x),o.V)*9000-o.Turning)*(1-Mathf.Exp(-dt*1.6f));o.Turning=Mathf.Clamp(o.Turning,-160,160);
                o.P+=o.V*dt;o.Yaw+=o.Turning*dt;
                float room=Mathf.Max(0,wide-o.Body.Reach*.93f),far=o.P.magnitude;
                if(far>room&&far>1e-5f){var side=o.P/far;o.P=side*room;float into=Vector2.Dot(o.V,side);if(into>0)o.V-=side*into*1.25f;}
                for(int j=0;j<i;j++)
                {
                    var q=toppings[j];if(q.Gone)continue;var apart=o.P-q.P;float d=apart.magnitude,need=(o.Body.Reach+q.Body.Reach)*.78f;if(d>=need||d<1e-5f)continue;
                    var way=apart/d;float half=Mathf.Min((need-d)*.5f,dt*.25f);o.P+=way*half;q.P-=way*half;float meet=Vector2.Dot(o.V-q.V,way);if(meet<0){o.V-=way*meet*.6f;q.V+=way*meet*.6f;}
                }
                if(o.V.sqrMagnitude>1e-7f||Mathf.Abs(o.Turning)>.4f)moves=true;
            }
            drifting=moves;
        }
        // The meshes are this cup's own (DrinkModels' assets are shared by kind).
        void OnDestroy(){if(mesh)Destroy(mesh);if(fizz)Destroy(fizz);}
        // A spill is a single authoritative transition, even off camera. A last sip leaves
        // the garnish behind; the cocktail's spill takes the floating garnish out with it.
        /// `burst`: it left the cup as one, this very moment (a throw).
        internal void SetContents(float amount,bool spilled,bool snap,bool burst,float age)
        {
            spilled&=amount<=0;
            if(!snap&&!burst&&spilled==SpilledEmpty)
            {
                if(amount==told)return;
                // The world's word is as old as the way here: held against what was drawn then, the difference made up softly.
                bool sip=amount<told&&told-amount>.1f&&lastRun<Time.time-1.5f;
                told=amount;owed=Mathf.Max(0,told-(ran-RanAt(Time.time-age)))-fill;lastTold=Time.time;Sipped=sip;
                if(sip){Kick(UnityEngine.Random.insideUnitCircle*.75f);Ring(UnityEngine.Random.insideUnitCircle*.01f,.0016f);}
                return;
            }
            // It ran out here a moment ago as well: nothing is left to be hidden at once.
            if(!snap&&!burst&&spilled&&fill>.02f){told=0;owed=-fill;if(fill>.05f)return;}
            told=amount;owed=0;SpilledEmpty=spilled;fill=amount;
            ResetMotion();
            if(spilled)Toppings(0,burst);else if(snap||amount>=1)Toppings(~0,false);
            dregs.SetActive(!spilled&&amount<=0);
            if(spilled)drawn.enabled=false;
            else Build();
        }
        float lastRun=-9,lastTold=-9;
        /// The last word was a sip of whoever holds it (read once).
        internal bool Sipped;
        internal DrinkPour Vessel=>pour;
        internal bool RanLately=>Time.time-lastRun<1.6f;
        float RanAt(float when)
        {
            for(int i=1;i<=pastRan.Length;i++){int k=(past-i+pastRan.Length*2)%pastRan.Length;if(pastTime[k]==0)break;if(pastTime[k]<=when)return pastRan[k];}
            return ran;
        }
        /// Swallowed here and now by whoever holds it; the world's word comes a moment later.
        internal void Swallow(float part){owed-=Mathf.Min(part,Mathf.Max(0,fill+owed));}
        /// Something is poured in here: a part of this vessel's full drink.
        internal void TakeIn(float part){if(SpilledEmpty){SpilledEmpty=false;fill=0;told=0;owed=0;}fill+=part;ran-=part;Kick(UnityEngine.Random.insideUnitCircle*Mathf.Min(.5f,part*20));}
        void ResetMotion()
        {
            ripA=ripB=stir=Vector4.zero;blockDirty=true;ridingRipple=false;
            tilt=spin=Vector2.zero;rough=smoothed=Vector3.zero;
            middle=transform.TransformPoint(Middle());up=transform.up;carrier=transform.parent;
            if(bubbles)bubbles.enabled=false;
            if(steam){var e=steam.emission;e.enabled=false;steam.Clear();}
        }
        void Dress(Renderer r)
        {
            r.shadowCastingMode=ShadowCastingMode.Off;r.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
            r.lightProbeUsage=LightProbeUsage.CustomProvided;r.SetPropertyBlock(look.Light);
        }
        // A fixed point on the bowl. A change of liquid level is not an acceleration of the cup.
        Vector3 Middle()=>new Vector3(shape.K.Axis,shape.K.Level,0);
        /// A push to the surface (a sip, a knock): a slope speed in the world.
        internal void Kick(Vector2 by)
        {
            spin+=by;float m=by.magnitude;
            if(gpu&&m>.05f)
            {
                var local=transform.InverseTransformDirection(new Vector3(-by.x,0,-by.y)/m);
                Ring(new Vector2(local.x,local.z)*shape.R(shape.K.Level)*.6f,Mathf.Clamp(m*.0016f,.0005f,.0022f));
            }
        }
        /// A ring of ripples on the surface, from a point (the vessel's frame, about its axis), this high (m).
        internal void Ring(Vector2 at,float height)
        {
            if(!gpu)return;var r=new Vector4(at.x,at.y,Time.timeSinceLevelLoad,height);
            // Into whichever ring is older (or over).
            if(ripA.z<=ripB.z)ripA=r;else ripB=r;blockDirty=true;ridingRipple=toppings.Length>0;
        }

        // ---- every cup, once a frame (DrinkModels.Frame)
        static readonly Stopwatch watch=new Stopwatch();
        internal static void Frame(List<DrinkLiquid> all)
        {
            watch.Restart();Rebuilt=0;Moving=0;
            var cam=Camera.main;var view=cam?cam.transform:null;Vector3 eye=view?view.position:Vector3.zero;
            float dt=Mathf.Min(Time.deltaTime,.05f);int frame=Time.frameCount;
            for(int i=all.Count-1;i>=0;i--)
            {
                var l=all[i];if(!l){all.RemoveAt(i);continue;}
                if(!l.isActiveAndEnabled)continue;
                l.Step(dt,eye,frame);
                if(l.bubbles)l.Fizz(dt,view,l.fill>.02f&&l.drawn.enabled&&(l.middle-eye).sqrMagnitude<16&&(Unculled||!l.vessel||l.vessel.isVisible));
            }
            Cost=(float)watch.Elapsed.TotalMilliseconds;
            if(Cost>Worst||Time.unscaledTime-worstSince>3){Worst=Cost;worstSince=Time.unscaledTime;}
        }
        void Step(float dt,Vector3 eye,int frame)
        {
            if(SpilledEmpty||(fill==0&&told==0&&owed<=0))return;
            var t=transform;
            // (Nothing has moved for a while and the two still differ: a refused sip, a spill only one of them saw.)
            if(owed==0&&Mathf.Abs(fill-told)>.006f&&Time.time-Mathf.Max(lastRun,lastTold)>1.6f)owed=told-fill;
            // Sips, refills and whatever this mod judged otherwise than the world are made up softly.
            if(owed!=0)
            {
                if(fill==0)ResetMotion();
                float move=Mathf.Abs(owed)<.0015f?owed:owed*(1-Mathf.Exp(-dt*6));
                owed-=move;fill=Mathf.Max(0,fill+move);
                if(told<=0&&fill<.004f)fill=owed=0;
            }
            if(dregs.activeSelf!=(fill==0))dregs.SetActive(fill==0);
            // Finish emptying even off camera. There's no spring or surface to update until a refill.
            if(fill==0)
            {
                if(builtFill!=0){ResetMotion();Build();}
                return;
            }
            // The surface's slope: driven by what the middle of the drink is pushed by, damped back to level.
            var now=t.TransformPoint(Middle());var turned=t.up;
            if(dt>0)
            {
                var v=(now-middle)/dt;
                // A jump moves nothing in it: the cup set onto its prop when the server's props come (a few centimetres),
                // back to its table, out of stock, or anything faster than a cup is ever carried or thrown.
                if(t.parent!=carrier||(now-middle).sqrMagnitude>Mathf.Max(.0004f,(20*dt)*(20*dt))){carrier=t.parent;rough=smoothed=Vector3.zero;spin=tilt=Vector2.zero;}
                else
                {
                    // Two cascaded 30 ms filters, integrated together for this sample interval.
                    // This keeps the same lag at low and high frame rates.
                    float span=dt/.03f,decay=Mathf.Exp(-span);
                    var before=smoothed;
                    smoothed=v+(smoothed-v+(rough-v)*span)*decay;
                    rough=v+(rough-v)*decay;
                    var dv=smoothed-before;pushed=dv/dt;
                    // A jolt (set down hard, knocked, stopped short) sends a ring across from the side it was struck.
                    float jolt=dv.magnitude/dt;if(gpu&&jolt>14&&Time.timeSinceLevelLoad-Mathf.Max(ripA.z,ripB.z)>.25f){var local=t.InverseTransformDirection(dv).normalized;Ring(new Vector2(local.x,local.z)*shape.R(shape.K.Level)*.7f,Mathf.Clamp(jolt*.00005f,.0004f,.0022f));}
                    Slosh(dt,dv,turned-up);
                }
            }
            middle=now;up=turned;float toLip=0;Vector3 lipWay=Vector3.zero;
            // What stands over the lowest point of the lip runs off (pour.rs, the same rule).
            if(dt>0&&(now-eye).sqrMagnitude<900)
            {
                bool steady=Time.time<SteadyUntil;var level=steady?Vector3.up:new Vector3(tilt.x,1,tilt.y).normalized;float lean=Vector3.Angle(turned,level)*Mathf.Deg2Rad;
                float runs=pour.Runs(fill,lean,dt),slop=steady&&runs<=0?Mathf.Min(fill,pour.Slops(fill,pushed.magnitude)*dt):0;runs+=slop;
                // (By its swing alone, not by how the cup leans, only a splash without the world's word: a shaky pose is no spill.)
                if(runs>0&&!steady&&pour.Flow(fill,Vector3.Angle(turned,Vector3.up)*Mathf.Deg2Rad)<=0)runs=Mathf.Min(runs,Mathf.Max(0,fill-(told-.04f)));
                if(runs>0)
                {
                    var side=slop>0?turned*Vector3.Dot(pushed,turned)-pushed:turned*Vector3.Dot(turned,level)-level;side=side.sqrMagnitude>1e-8f?side.normalized:t.right;
                    float over=Mathf.Sqrt(Mathf.Clamp01(pour.Flow(fill,lean)*.45f));
                    toLip=over;lipWay=side;
                    var lip=t.TransformPoint(new Vector3(shape.K.Axis,shape.K.Lip,0))+side*shape.R(shape.K.Lip);
                    fill=Mathf.Max(0,fill-runs);ran+=runs;lastRun=Time.time;
                    Runs?.Invoke(this,lip,smoothed+(slop>0?turned*.9f+side*.7f:(Vector3.down+side*.9f).normalized*1.1f*(.25f+.75f*over)),runs,dt);
                    if(fill<.015f){fill=0;}
                }
            }
            if((now-eye).sqrMagnitude<36)Drift(dt,turned,toLip,lipWay);else drifting=false;
            Melt(dt);
            pastRan[past]=ran;pastTime[past]=Time.time;past=(past+1)%pastRan.Length;
            bool restless=tilt.sqrMagnitude>1e-8f||spin.sqrMagnitude>1e-6f;if(restless)Moving++;
            if(gpu)
            {
                // How stirred the surface is (its chop).
                var st=new Vector4(Mathf.Clamp01(spin.magnitude*.5f+tilt.magnitude*1.2f),0,0,0);if((st-stir).sqrMagnitude>1e-4f){stir=st;blockDirty=true;}
            }
            float near=(now-eye).sqrMagnitude;
            if(steam){bool on=fill>.02f&&near<64;var e=steam.emission;if(e.enabled!=on)e.enabled=on;}
            // Rebuilt only when something changed enough to see (a sixteenth of a degree of slope, a sixth of a degree of
            // turn), and only if it can be seen; beyond six metres every other frame, beyond twenty every fourth.
            var turn=t.rotation;
            bool changed=!built||drifting||fill!=builtFill||(tilt-builtTilt).sqrMagnitude>1e-6f||Mathf.Abs(Quaternion.Dot(turn,builtTurn))<.999999f;
            if(!changed&&!blockDirty&&!ridingRipple)return;
            if(!Unculled&&built)
            {
                if(vessel&&!vessel.isVisible)return;
                // (Drawn by the GPU, a cup costs a few microseconds: only far ones skip frames.)
                int every=gpu?(near>400?2:1):(near>400?4:near>36?2:1);if((frame+order)%every!=0)return;
            }
            if(changed)Build();
            else if(blockDirty)Upload();
            // The GPU animates the waves. Only move the garnish while a ring passes under it.
            if(ridingRipple)
            {
                ridingRipple=Time.timeSinceLevelLoad-Mathf.Max(ripA.z,ripB.z)<3;
                foreach(var o in toppings)
                {
                    if(o.Gone)continue;var at=new Vector2(o.Base.x-shape.K.Axis,o.Base.z);
                    float lift=ridingRipple?.8f*(RingHeight(at,ripA)+RingHeight(at,ripB)):0;
                    lift=Mathf.Clamp(lift,-LiquidShape.GarnishDip,.0016f)*Mathf.Clamp01(fill/.18f);
                    o.At.localPosition=o.Base+Vector3.up*lift;
                }
            }
        }
        void Slosh(float dt,Vector3 dv,Vector3 turn)
        {
            // A steady acceleration leans the surface by a/g. Bound the forcing per
            // second so a flick at 30 Hz gives much the same response as at 144 Hz.
            if(dv.sqrMagnitude==0&&turn.sqrMagnitude==0&&tilt.sqrMagnitude==0&&spin.sqrMagnitude==0)return;
            var a=new Vector2(dv.x,dv.z)/dt;
            float quiet=Held?.4f:1f;
            var target=Vector2.ClampMagnitude(a/9.81f,.55f)*Mathf.Clamp01(a.sqrMagnitude/(quiet*quiet));
            var drag=new Vector2(turn.x,turn.z)*(.35f*Mathf.Clamp01(turn.sqrMagnitude/(.25f*dt*dt)));
            float w=Omega(),damping=2*shape.K.Damping*(1+.8f*(1-fill))*w;
            int steps=Mathf.CeilToInt(dt*240);
            float h=dt/steps;
            for(int i=0;i<steps;i++)
            {
                spin+=((target-tilt)*(w*w)-damping*spin)*h;
                tilt+=spin*h+drag/steps;
            }
            tilt=Vector2.ClampMagnitude(tilt,.6f);
        }
        // The angular frequency of the first sloshing mode of a round vessel: g·k/R·tanh(k·h/R), k = 1.841.
        float Omega()
        {
            float level=shape.LevelOf(shape.Full*Mathf.Max(fill,.1f)),r=Mathf.Max(shape.R(level),.01f),h=Mathf.Max(level-shape.Bottom,.005f);
            return Mathf.Sqrt(9.81f*1.841f/r*(float)Math.Tanh(1.841f*h/r));
        }
        void Build()
        {
            var t=transform;Rebuilt++;built=true;builtFill=fill;builtTilt=tilt;builtTurn=t.rotation;
            float volume=shape.Full*fill;
            // Both renderers and the garnish follow this same volume-preserving plane. What does not fit under the lip is
            // running over it (Step); a cup on its side keeps its last drops along its lower wall.
            var local=Quaternion.Inverse(t.rotation)*new Vector3(tilt.x,1,tilt.y).normalized;
            // (A wave runs up to the lip and not through it: only as far as the cup itself leans, or as the drink has room.)
            float leans=Vector3.Angle(t.up,Vector3.up)*Mathf.Deg2Rad,most=Mathf.Max(leans,pour.Lean(fill)+.03f),off=Mathf.Acos(Mathf.Clamp(local.y,-1,1));
            if(off>most){var across=new Vector3(local.x,0,local.z);if(across.sqrMagnitude>1e-10f)local=across.normalized*Mathf.Sin(most)+Vector3.up*Mathf.Cos(most);}
            var n=LiquidShape.Drawable(local);
            bool any=volume>shape.Full*.004f;
            if(any){plane=shape.Plane(n,volume,plane!=0?plane:shape.LevelOf(volume)*n.y,out _);if(!gpu)any=shape.Surface(n,plane,shape.K.Glass?-.0006f:.0004f,vertices,uv,side,sideNormals,reach);}
            if(drawn.enabled!=any)drawn.enabled=any;
            Float(n,any);Normal=n;Level=any?plane/n.y:shape.Bottom;
            if(steam)
            {
                // Vapour leaves the moving surface, then rises vertically even in a tipped mug.
                steam.transform.localPosition=new Vector3(shape.K.Axis,Mathf.Clamp(Level,shape.Bottom,shape.K.Lip)+.004f,0);
                steam.transform.rotation=Quaternion.Euler(-90,0,0);
            }
            blockDirty=false;
            if(!any)return;
            if(gpu){Upload();return;}
            for(int i=0;i<LiquidShape.SurfaceVertices;i++)normals[i]=n;
            if(side!=null){Array.Copy(side,0,vertices,LiquidShape.SurfaceVertices,side.Length);Array.Copy(sideNormals,0,normals,LiquidShape.SurfaceVertices,side.Length);}
            mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;
        }
        void Upload()
        {
            block.SetVector(PlaneId,new Vector4(Normal.x,Normal.y,Normal.z,plane));
            block.SetVector(RipAId,ripA);block.SetVector(RipBId,ripB);block.SetVector(StirId,stir);
            drawn.SetPropertyBlock(block);blockDirty=false;
        }
        /// For checks: the surface's normal in the vessel's frame and its height on the axis, as drawn last.
        internal Vector3 Normal=Vector3.up;internal float Level;
        internal bool Gpu=>gpu;
        /// The height of a ring of ripples at a point (as Liquid.cginc's Ring).
        static float RingHeight(Vector2 p,Vector4 r)
        {
            float age=Time.timeSinceLevelLoad-r.z;if(r.w==0||age<0||age>3)return 0;
            float dist=(p-new Vector2(r.x,r.y)).magnitude,front=dist-.2f*age-.004f,width=.006f+.01f*age;
            return r.w*Mathf.Exp(-1.9f*age)*Mathf.Exp(-front*front/(width*width))*Mathf.Cos(6.2832f/.011f*front);
        }
        // ---- what rises off the drink: steam off a hot one (as the stall's samovar steams), bubbles up a glass of fizz
        ParticleSystem steam;MeshRenderer bubbles;Mesh fizz;Vector3[] fizzAt;Color32[] fizzTint;
        const int Bubbles=28;
        struct Bubble { internal float X,Z,Speed,Phase,Size,Height; }
        Bubble[] foam;
        void Steaming()
        {
            var go=new GameObject("Steam");go.transform.SetParent(transform,false);
            steam=go.AddComponent<ParticleSystem>();steam.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=steam.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=12;main.loop=true;main.playOnAwake=true;
            main.startLifetime=new ParticleSystem.MinMaxCurve(1.6f,2.6f);main.startSpeed=new ParticleSystem.MinMaxCurve(.035f,.07f);main.startSize=new ParticleSystem.MinMaxCurve(.03f,.055f);
            main.startColor=new Color(.94f,.90f,.86f,.22f);main.gravityModifier=-.004f;main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
            var emission=steam.emission;emission.rateOverTime=4f;
            var cone=steam.shape;cone.shapeType=ParticleSystemShapeType.Cone;cone.angle=8f;cone.radius=Mathf.Max(.01f,shape.R(shape.K.Level)*.36f);
            var grow=steam.sizeOverLifetime;grow.enabled=true;grow.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,1,1,2.8f));
            var fade=steam.colorOverLifetime;fade.enabled=true;var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.25f),new GradientAlphaKey(.5f,.6f),new GradientAlphaKey(0,1)});fade.color=g;
            var drift=steam.noise;drift.enabled=true;drift.strength=.05f;drift.frequency=.8f;drift.scrollSpeed=.25f;
            var drawn=go.GetComponent<ParticleSystemRenderer>();drawn.sharedMaterial=look.Steam;drawn.renderMode=ParticleSystemRenderMode.Billboard;drawn.shadowCastingMode=ShadowCastingMode.Off;drawn.receiveShadows=false;
            steam.Play();
        }
        void Fizzing()
        {
            // Separate phases for neighbouring flutes. No random draws in the frame loop.
            foam=new Bubble[Bubbles];var random=new System.Random(218+order);
            for(int i=0;i<Bubbles;i++)
            {
                float a=(float)random.NextDouble()*Mathf.PI*2;
                foam[i]=new Bubble{X=Mathf.Cos(a),Z=Mathf.Sin(a),Speed=.018f+.03f*(float)random.NextDouble(),
                    Phase=(float)random.NextDouble(),Size=.0011f+.0009f*(float)random.NextDouble()};
            }
            var go=new GameObject("Bubbles");go.transform.SetParent(transform,false);
            fizz=new Mesh{name="Drink bubbles"};fizz.MarkDynamic();fizzAt=new Vector3[Bubbles*4];fizzTint=new Color32[Bubbles*4];var uv=new Vector2[Bubbles*4];var t=new int[Bubbles*6];
            for(int i=0;i<Bubbles;i++){uv[i*4]=new Vector2(0,0);uv[i*4+1]=new Vector2(1,0);uv[i*4+2]=new Vector2(1,1);uv[i*4+3]=new Vector2(0,1);t[i*6]=i*4;t[i*6+1]=i*4+2;t[i*6+2]=i*4+1;t[i*6+3]=i*4;t[i*6+4]=i*4+3;t[i*6+5]=i*4+2;}
            fizz.vertices=fizzAt;fizz.uv=uv;fizz.colors32=fizzTint;fizz.triangles=t;fizz.bounds=gpu?look.Volume.bounds:mesh.bounds;
            go.AddComponent<MeshFilter>().sharedMesh=fizz;bubbles=go.AddComponent<MeshRenderer>();bubbles.sharedMaterial=look.Bubble;bubbles.shadowCastingMode=ShadowCastingMode.Off;bubbles.receiveShadows=false;bubbles.enabled=false;
        }
        // Bubbles rise from the bottom of the bowl up the glass (in front of the drink, behind the glass) and burst at
        // the top; one in four rides about on the surface instead.
        void Fizz(float dt,Transform view,bool show)
        {
            bool start=!bubbles.enabled;
            if(bubbles.enabled!=show)bubbles.enabled=show;
            if(!show)return;
            var t=transform;var right=t.InverseTransformDirection(view?view.right:Vector3.right);var upward=t.InverseTransformDirection(view?view.up:Vector3.up);
            var n=Normal;float now=Time.timeSinceLevelLoad,from=shape.Bottom+.004f,wide=shape.R(Level);
            for(int i=0;i<Bubbles;i++)
            {
                ref var b=ref foam[i];
                float s=b.Size,alpha;Vector3 p;
                if(i%4==0)
                {
                    // The low side of a leaning flute can be dry even well inside the centre radius.
                    float life=(now*.7f+b.Phase)%1f,r=wide*(.2f+.6f*foam[i+1].Phase);
                    float x=b.X*r,z=b.Z*r,y=(plane-n.x*x-n.z*z)/n.y+.0004f;
                    float room=Mathf.Min(shape.R(y)-r-s,shape.K.Lip-y);
                    alpha=Mathf.Sin(life*Mathf.PI)*.8f*Mathf.Clamp01(room/.003f);
                    s*=.6f+.4f*life;
                    p=new Vector3(x+shape.K.Axis,Mathf.Clamp(y,shape.Bottom,shape.K.Lip),z);
                }
                else
                {
                    // Integrate height in metres. A change in depth must never rewind a live bubble.
                    if(start)b.Height=from+b.Phase*Mathf.Max(0,Level-from);
                    else b.Height+=b.Speed*dt;
                    float y=Mathf.Max(from,b.Height),r=Mathf.Max(0,shape.R(y)-.00035f);
                    float x=b.X*r,z=b.Z*r,depth=plane-n.x*x-n.z*z-n.y*y;
                    p=new Vector3(x+shape.K.Axis,y,z);
                    alpha=Mathf.Clamp01((y-from)/.006f)*Mathf.Clamp01(depth/.003f)*.75f;
                    if(depth<=0||y>=shape.K.Lip)
                    {
                        if(gpu&&!start&&y>from+.006f&&depth>-.002f&&now>nextFizzRing&&now-Mathf.Max(ripA.z,ripB.z)>.8f)
                        {
                            Ring(new Vector2(x,z),.00018f);
                            nextFizzRing=now+.8f+.4f*b.Phase;
                        }
                        b.Height=from-.005f*b.Phase;
                        alpha=0;
                    }
                }
                var rr=right*s;var uu=upward*s;int v=i*4;
                fizzAt[v]=p-rr-uu;fizzAt[v+1]=p+rr-uu;fizzAt[v+2]=p+rr+uu;fizzAt[v+3]=p-rr+uu;
                var c=new Color32(255,252,236,(byte)(alpha*255));fizzTint[v]=fizzTint[v+1]=fizzTint[v+2]=fizzTint[v+3]=c;
            }
            fizz.vertices=fizzAt;fizz.colors32=fizzTint;
        }
        // Each rides the surface where it is; lying pieces lie on its slope, a sprig leans only a little with it.
        void Float(Vector3 n,bool any)
        {
            float follow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.004f,.18f,fill));
            foreach(var o in toppings)
            {
                if(o.Gone)continue;
                var rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,n),follow*(o.Body.Upright?.4f:1f))*Quaternion.AngleAxis(o.Yaw,Vector3.up);
                o.Base=shape.FloatAt(o.Body,o.P,n,plane,any,rotation,out float scale);
                o.At.localPosition=o.Base;o.At.localRotation=rotation;o.At.localScale=Vector3.one*(scale*o.Small);
            }
        }
    }
}
