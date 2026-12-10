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
    // the vessel's first sloshing mode for how wide and how deep the drink is, integrated in fixed steps.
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
        /// The server's count of sips left (0 to 3).
        int Sips=3;
        internal bool SpilledEmpty {get;private set;}
        internal sealed class Look
        {
            internal LiquidShape Shape;internal Material Surface,Body,Finish,Remains,Steam,Bubble,Drink;internal Mesh Raft,Dregs,Volume;
            internal int[] SurfaceTriangles,BandTriangles;internal MaterialPropertyBlock Light;
        }
        Look look;LiquidShape shape;Mesh mesh;MeshRenderer drawn;Renderer vessel;Transform raft;GameObject dregs;
        Vector3[] vertices,normals,side,sideNormals;Vector2[] uv;readonly float[] reach=new float[LiquidShape.ReachLength];
        // The slope of the surface off level (x and z of its normal over its y, in the world) and how fast it changes.
        Vector2 tilt,spin;Vector3 middle,rough,smoothed,up;Transform carrier;
        float fill=1,plane,builtFill=-1;Vector2 builtTilt;Quaternion builtTurn;bool built;int lastSips=3,order;
        static int count;
        // ---- drawn by the GPU: the block of this cup's own values, and what goes in it
        bool gpu;MaterialPropertyBlock block;Vector4 ripA,ripB,stir;bool blockDirty=true;float nextFizzRing;
        static readonly int PlaneId=Shader.PropertyToID("_Plane"),RipAId=Shader.PropertyToID("_RipA"),RipBId=Shader.PropertyToID("_RipB"),StirId=Shader.PropertyToID("_Stir");
        /// Held in this player's own hand: its motion is the local prediction's, smooth and at once, so it is taken nearly raw.
        internal bool Held;
        /// The cup's speed (m/s, smoothed) in the world, for the holder's spill prediction.
        internal Vector3 Velocity=>smoothed;
        /// A spill this client has seen coming (the holder's): the drink goes at once; the server's word follows.
        float predictedUntil;
        internal bool Predicted=>Time.unscaledTime<predictedUntil;
        /// The lowest point of the lip in the world (where a tipped drink leaves), and which way it pours from there.
        internal Vector3 Mouth(out Vector3 pour)
        {
            var t=transform;var u=t.up;var radial=u*u.y-Vector3.up;
            if(radial.sqrMagnitude<1e-6f){radial=smoothed-u*Vector3.Dot(smoothed,u);if(radial.sqrMagnitude<1e-6f)radial=t.right;}
            radial.Normalize();pour=(Vector3.down+radial*.3f).normalized;
            return t.TransformPoint(new Vector3(shape.K.Axis,shape.K.Lip,0))+radial*shape.R(shape.K.Lip)*t.lossyScale.x;
        }
        internal void PredictSpill(){if(SpilledEmpty||Sips==0)return;predictedUntil=Time.unscaledTime+.8f;Ring(new Vector2(0,0),.002f);}
        internal void Init(Look look)
        {
            this.look=look;shape=look.Shape;order=count++;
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
            if(look.Raft)
            {
                var f=new GameObject("Garnish");f.transform.SetParent(transform,false);f.AddComponent<MeshFilter>().sharedMesh=look.Raft;
                var fr=f.AddComponent<MeshRenderer>();fr.sharedMaterial=look.Finish;Dress(fr);raft=f.transform;
            }
            // What is left in an emptied cup: a film of the drink at the bottom (and its name is what the checks look for).
            dregs=new GameObject("Empty");dregs.transform.SetParent(transform,false);dregs.AddComponent<MeshFilter>().sharedMesh=look.Dregs;
            var dr=dregs.AddComponent<MeshRenderer>();dr.sharedMaterial=look.Remains;Dress(dr);dregs.SetActive(false);
            up=transform.up;middle=transform.TransformPoint(Middle());carrier=transform.parent;
            if(shape.K.Air==1&&look.Steam)Steaming();
            if(shape.K.Air==2&&look.Bubble)Fizzing();
            Build();
        }
        // The meshes are this cup's own (DrinkModels' assets are shared by kind).
        void OnDestroy(){if(mesh)Destroy(mesh);if(fizz)Destroy(fizz);}
        // A spill is a single authoritative transition, even off camera. A last sip leaves
        // the garnish behind; the cocktail's spill takes the floating garnish out with it.
        internal void SetContents(int remaining,bool spilled,bool snap)
        {
            Sips=Mathf.Clamp(remaining,0,3);
            spilled&=Sips==0;
            if(!snap&&spilled==SpilledEmpty)return;
            SpilledEmpty=spilled;fill=Sips/3f;lastSips=Sips;predictedUntil=0;
            tilt=spin=Vector2.zero;rough=smoothed=Vector3.zero;
            middle=transform.TransformPoint(Middle());up=transform.up;carrier=transform.parent;
            if(raft)raft.gameObject.SetActive(!spilled);
            // Emptied either way, the cup is wet inside: a film of the drink at the bottom (a spill takes the garnish, not that).
            dregs.SetActive(Sips==0);
            if(spilled)
            {
                drawn.enabled=false;
                if(bubbles)bubbles.enabled=false;
                if(steam){var e=steam.emission;e.enabled=false;steam.Clear();}
            }
            else Build();
        }
        void Dress(Renderer r)
        {
            r.shadowCastingMode=ShadowCastingMode.Off;r.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
            r.lightProbeUsage=LightProbeUsage.CustomProvided;r.SetPropertyBlock(look.Light);
        }
        // A fixed point on the bowl. A change of liquid level is not an acceleration of the cup.
        Vector3 Middle()=>new Vector3(shape.K.Axis,shape.K.Level,0);
        /// A push to the surface (a sip, a knock): a slope speed in the world.
        internal void Kick(Vector2 by){spin+=by;float m=by.magnitude;if(m>.05f){var low=-by/m*shape.R(shape.K.Level)*.6f;Ring(low,Mathf.Clamp(m*.0016f,.0005f,.0022f));}}
        /// A ring of ripples on the surface, from a point (the vessel's frame, about its axis), this high (m).
        internal void Ring(Vector2 at,float height)
        {
            if(!gpu)return;var r=new Vector4(at.x,at.y,Time.timeSinceLevelLoad,height);
            // Into whichever ring is older (or over).
            if(ripA.z<=ripB.z)ripA=r;else ripB=r;blockDirty=true;
        }

        // ---- every cup, once a frame (DrinkModels.Frame)
        static readonly Stopwatch watch=new Stopwatch();
        internal static void Frame(List<DrinkLiquid> all)
        {
            watch.Restart();Rebuilt=0;Moving=0;
            var cam=Camera.main;Vector3 eye=cam?cam.transform.position:Vector3.zero;
            float dt=Mathf.Min(Time.deltaTime,.05f);int frame=Time.frameCount;
            for(int i=all.Count-1;i>=0;i--)
            {
                var l=all[i];if(!l){all.RemoveAt(i);continue;}
                if(!l.isActiveAndEnabled)continue;
                l.Step(dt,eye,frame);
            }
            Cost=(float)watch.Elapsed.TotalMilliseconds;
            if(Cost>Worst||Time.unscaledTime-worstSince>3){Worst=Cost;worstSince=Time.unscaledTime;}
        }
        void Step(float dt,Vector3 eye,int frame)
        {
            if(SpilledEmpty)return;
            var t=transform;
            // The level: a sip takes a moment to go down, a refill to come up; an emptying (thrown, knocked over) is quick.
            float target=Predicted?0:Mathf.Clamp(Sips,0,3)/3f;
            if(Sips!=lastSips){if(Sips<lastSips&&Sips>0){Kick(new Vector2(UnityEngine.Random.Range(-.6f,.6f),UnityEngine.Random.Range(-.6f,.6f)));Ring(new Vector2(UnityEngine.Random.Range(-.01f,.01f),UnityEngine.Random.Range(-.01f,.01f)),.0016f);}lastSips=Sips;}
            if(fill!=target)fill=Mathf.MoveTowards(fill,target,(target<fill?(Sips==0||Predicted?4f:1.4f):1.8f)*dt);
            if(dregs.activeSelf!=(Sips==0))dregs.SetActive(Sips==0);
            // The surface's slope: driven by what the middle of the drink is pushed by, damped back to level.
            var now=t.TransformPoint(Middle());var turned=t.up;
            if(dt>0)
            {
                var v=(now-middle)/dt;
                // A jump moves nothing in it: the cup set onto its prop when the server's props come (a few centimetres),
                // back to its table, out of stock, or anything faster than a cup is ever carried or thrown.
                if(t.parent!=carrier||(now-middle).sqrMagnitude>Mathf.Max(.0004f,(20*dt)*(20*dt))){carrier=t.parent;rough=smoothed=Vector3.zero;spin=tilt=Vector2.zero;acc=0;}
                else
                {
                    // The prop moves in the server's steps (thirty a second, eased between), not smoothly: its speed is smoothed
                    // twice (a low pass of the second order, about 5 Hz) before its change is taken, so that those steps do not
                    // shake the drink (thirty times less) while a swing of the arm (a few hertz) still does.
                    // (The holder's own cup moves with the locally predicted hand, in the same frame, so its drink answers
                    // the hand at once; others' cups with the server's eased samples.)
                    float ease=1-Mathf.Exp(-dt/.03f);var before=smoothed;rough=Vector3.Lerp(rough,v,ease);smoothed=Vector3.Lerp(smoothed,rough,ease);
                    // A cup held still in the game is not quite still (the view sways, the prop eases between the server's
                    // steps): a push under about a metre per second squared, or a turn under half a radian a second, moves the
                    // drink less and less (with the square of it), so that it lies calm in the hand while a walk, a swing or a
                    // knock still slosh it.
                    var dv=smoothed-before;float w=Omega(),push=new Vector2(dv.x,dv.z).magnitude/dt,quiet=Held?.4f:1f,calm=push<quiet?(push*push)/(quiet*quiet):1;
                    // (One frame's push is bounded: a slow frame's jerk of the view is not a blow to the cup.)
                    spin+=Vector2.ClampMagnitude(new Vector2(dv.x,dv.z)*(calm*w*w/9.81f),2.5f);
                    // A jolt (set down hard, knocked, stopped short) sends a ring across from the side it was struck.
                    float jolt=dv.magnitude/dt;if(jolt>14&&Time.timeSinceLevelLoad-Mathf.Max(ripA.z,ripB.z)>.25f){var local=t.InverseTransformDirection(dv).normalized;Ring(new Vector2(local.x,local.z)*shape.R(shape.K.Level)*.7f,Mathf.Clamp(jolt*.00005f,.0004f,.0022f));}
                    // Turned quickly, the walls drag the drink round with them for a moment.
                    var lean=turned-up;float rate=lean.magnitude/dt,steady=rate<.5f?rate*rate*4:1;tilt+=new Vector2(lean.x,lean.z)*(.35f*steady);
                    // Fixed steps (1/240 s) whatever the frame rate; a shallow drink is damped more (its floor drags it).
                    float zeta=shape.K.Damping*(1+.8f*(1-fill));acc+=dt;int n=0;
                    while(acc>=Step240&&n<48){spin+=(-w*w*tilt-2*zeta*w*spin)*Step240;tilt+=spin*Step240;acc-=Step240;n++;}
                    if(n>=48)acc=0;
                    if(tilt.sqrMagnitude>.36f)tilt=tilt.normalized*.6f;
                }
            }
            middle=now;up=turned;
            bool restless=tilt.sqrMagnitude>1e-8f||spin.sqrMagnitude>1e-6f;if(restless)Moving++;
            if(gpu)
            {
                // How stirred the surface is (its chop), and the fizz's tiny bursts.
                var st=new Vector4(Mathf.Clamp01(spin.magnitude*.5f+tilt.magnitude*1.2f),0,0,0);if((st-stir).sqrMagnitude>1e-4f){stir=st;blockDirty=true;}
                if(shape.K.Air==2&&fill>.02f&&Time.timeSinceLevelLoad>nextFizzRing&&Time.timeSinceLevelLoad-Mathf.Max(ripA.z,ripB.z)>.8f){nextFizzRing=Time.timeSinceLevelLoad+UnityEngine.Random.Range(.25f,.6f);float a=UnityEngine.Random.value*6.283f,rr=shape.R(shape.K.Level)*UnityEngine.Random.Range(.1f,.8f);Ring(new Vector2(Mathf.Cos(a)*rr,Mathf.Sin(a)*rr),.00018f);}
            }
            float near=(now-eye).sqrMagnitude;
            if(steam){bool on=fill>.02f&&near<64;var e=steam.emission;if(e.enabled!=on)e.enabled=on;}
            if(bubbles)Fizz(eye,near<16&&fill>.02f&&(!vessel||vessel.isVisible));
            // Rebuilt only when something changed enough to see (a sixteenth of a degree of slope, a sixth of a degree of
            // turn), and only if it can be seen; beyond six metres every other frame, beyond twenty every fourth.
            var turn=t.rotation;
            // (While a ring of ripples runs, the garnish rides it: the cup is looked at again each frame.)
            if(gpu&&raft&&Time.timeSinceLevelLoad-Mathf.Max(ripA.z,ripB.z)<3f)blockDirty=true;
            bool changed=!built||fill!=builtFill||(tilt-builtTilt).sqrMagnitude>1e-6f||Mathf.Abs(Quaternion.Dot(turn,builtTurn))<.999999f||(gpu&&blockDirty);
            if(!changed)return;
            if(!Unculled&&built)
            {
                if(vessel&&!vessel.isVisible)return;
                // (Drawn by the GPU, a cup costs a few microseconds: only far ones skip frames.)
                int every=gpu?(near>400?2:1):(near>400?4:near>36?2:1);if((frame+order)%every!=0)return;
            }
            Build();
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
            // Let the surface lag behind the cup within the room left below the rim.
            // Drawn by the GPU the surface stays level however far the cup is tipped (less its slosh): what the vessel
            // tipped that way cannot hold stands at its lowest lip (brimful) until the server says it is spilt. Drawn
            // by the CPU it leans with the walls instead, so that the drink is not hidden before then.
            var local=Quaternion.Inverse(t.rotation)*new Vector3(tilt.x,1,tilt.y).normalized;
            var n=gpu&&local.y>.3f?local:shape.ContainedNormal(local,fill);
            bool any=volume>shape.Full*.004f;
            if(any){plane=shape.Plane(n,volume,plane!=0?plane:shape.LevelOf(volume)*n.y,out _);if(!gpu)any=shape.Surface(n,plane,shape.K.Glass?-.0006f:.0004f,vertices,uv,side,sideNormals,reach);}
            if(drawn.enabled!=any)drawn.enabled=any;
            if(gpu)
            {
                Float(n,any);seen=n;Normal=n;Level=any?plane/n.y:shape.Bottom;
                if(steam)steam.transform.localPosition=new Vector3(shape.K.Axis,any?Mathf.Clamp(plane/n.y,shape.Bottom,shape.K.Lip)+.004f:shape.Bottom,0);
                if(!any)return;
                block.SetVector(PlaneId,new Vector4(n.x,n.y,n.z,plane));block.SetVector(RipAId,ripA);block.SetVector(RipBId,ripB);block.SetVector(StirId,stir);
                drawn.SetPropertyBlock(block);blockDirty=false;return;
            }
            Float(n,any);seen=n;
            if(steam)steam.transform.localPosition=new Vector3(shape.K.Axis,any?Mathf.Clamp(plane/n.y,shape.Bottom,shape.K.Lip)+.004f:shape.Bottom,0);
            if(!any)return;
            for(int i=0;i<LiquidShape.SurfaceVertices;i++)normals[i]=n;
            if(side!=null){Array.Copy(side,0,vertices,LiquidShape.SurfaceVertices,side.Length);Array.Copy(sideNormals,0,normals,LiquidShape.SurfaceVertices,side.Length);}
            mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;
        }
        /// For checks: the surface's normal in the vessel's frame and its height on the axis, as drawn last.
        internal Vector3 Normal=Vector3.up;internal float Level;
        internal bool Gpu=>gpu;
        const float Step240=1/240f;float acc;
        /// The height of a ring of ripples at a point (as Liquid.cginc's Ring).
        static float RingHeight(Vector2 p,Vector4 r)
        {
            float age=Time.timeSinceLevelLoad-r.z;if(r.w==0||age<0||age>3)return 0;
            float dist=(p-new Vector2(r.x,r.y)).magnitude,front=dist-.2f*age-.004f,width=.006f+.01f*age;
            return r.w*Mathf.Exp(-1.9f*age)*Mathf.Exp(-front*front/(width*width))*Mathf.Cos(6.2832f/.011f*front);
        }
        // ---- what rises off the drink: steam off a hot one (as the stall's samovar steams), bubbles up a glass of fizz
        ParticleSystem steam;MeshRenderer bubbles;Mesh fizz;Vector3[] fizzAt;Color32[] fizzTint;Vector3 seen=Vector3.up;
        const int Bubbles=28;static readonly float[] bubbleTurn=new float[Bubbles],bubbleRise=new float[Bubbles],bubbleFrom=new float[Bubbles],bubbleSize=new float[Bubbles];
        void Steaming()
        {
            var go=new GameObject("Steam");go.transform.SetParent(transform,false);go.transform.localRotation=Quaternion.Euler(-90,0,0);
            steam=go.AddComponent<ParticleSystem>();steam.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=steam.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=12;main.loop=true;main.playOnAwake=true;
            main.startLifetime=new ParticleSystem.MinMaxCurve(1.6f,2.6f);main.startSpeed=new ParticleSystem.MinMaxCurve(.035f,.07f);main.startSize=new ParticleSystem.MinMaxCurve(.03f,.055f);
            main.startColor=new Color(.86f,.86f,.88f,.16f);main.gravityModifier=-.004f;main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
            var emission=steam.emission;emission.rateOverTime=2.6f;
            var cone=steam.shape;cone.shapeType=ParticleSystemShapeType.Cone;cone.angle=8f;cone.radius=Mathf.Max(.01f,shape.R(shape.K.Level)*.55f);
            var grow=steam.sizeOverLifetime;grow.enabled=true;grow.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,1,1,2.8f));
            var fade=steam.colorOverLifetime;fade.enabled=true;var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.25f),new GradientAlphaKey(.5f,.6f),new GradientAlphaKey(0,1)});fade.color=g;
            var drift=steam.noise;drift.enabled=true;drift.strength=.05f;drift.frequency=.8f;drift.scrollSpeed=.25f;
            var drawn=go.GetComponent<ParticleSystemRenderer>();drawn.sharedMaterial=look.Steam;drawn.renderMode=ParticleSystemRenderMode.Billboard;drawn.shadowCastingMode=ShadowCastingMode.Off;drawn.receiveShadows=false;
            steam.Play();
        }
        void Fizzing()
        {
            if(bubbleRise[0]==0){var random=new System.Random(218);for(int i=0;i<Bubbles;i++){bubbleTurn[i]=(float)random.NextDouble()*Mathf.PI*2;bubbleRise[i]=.018f+.03f*(float)random.NextDouble();bubbleFrom[i]=(float)random.NextDouble();bubbleSize[i]=.0011f+.0009f*(float)random.NextDouble();}}
            var go=new GameObject("Bubbles");go.transform.SetParent(transform,false);
            fizz=new Mesh{name="Drink bubbles"};fizz.MarkDynamic();fizzAt=new Vector3[Bubbles*4];fizzTint=new Color32[Bubbles*4];var uv=new Vector2[Bubbles*4];var t=new int[Bubbles*6];
            for(int i=0;i<Bubbles;i++){uv[i*4]=new Vector2(0,0);uv[i*4+1]=new Vector2(1,0);uv[i*4+2]=new Vector2(1,1);uv[i*4+3]=new Vector2(0,1);t[i*6]=i*4;t[i*6+1]=i*4+2;t[i*6+2]=i*4+1;t[i*6+3]=i*4;t[i*6+4]=i*4+3;t[i*6+5]=i*4+2;}
            fizz.vertices=fizzAt;fizz.uv=uv;fizz.colors32=fizzTint;fizz.triangles=t;fizz.bounds=gpu?look.Volume.bounds:mesh.bounds;
            go.AddComponent<MeshFilter>().sharedMesh=fizz;bubbles=go.AddComponent<MeshRenderer>();bubbles.sharedMaterial=look.Bubble;bubbles.shadowCastingMode=ShadowCastingMode.Off;bubbles.receiveShadows=false;bubbles.enabled=false;
        }
        // Bubbles rise from the bottom of the bowl up the glass (in front of the drink, behind the glass) and burst at
        // the top; one in four rides about on the surface instead.
        void Fizz(Vector3 eye,bool show)
        {
            if(bubbles.enabled!=show)bubbles.enabled=show;if(!show)return;
            var t=transform;var right=t.InverseTransformDirection(Camera.main?Camera.main.transform.right:Vector3.right);var upward=t.InverseTransformDirection(Camera.main?Camera.main.transform.up:Vector3.up);
            var n=seen;float now=Time.time,from=shape.Bottom+.004f,top=Mathf.Clamp(plane/n.y,shape.Bottom,shape.K.Lip),wide=shape.R(top);
            for(int i=0;i<Bubbles;i++)
            {
                float a=bubbleTurn[i],cx=Mathf.Cos(a),cz=Mathf.Sin(a),s=bubbleSize[i],alpha;Vector3 p;
                if(i%4==0)
                {
                    // On the surface: here and gone.
                    float life=(now*.7f+bubbleFrom[i])%1f,r=wide*(.25f+.6f*bubbleFrom[(i+3)%Bubbles]);float x=cx*r,z=cz*r;
                    p=new Vector3(x+shape.K.Axis,(plane-n.x*x-n.z*z)/n.y+.0004f,z);alpha=Mathf.Sin(life*Mathf.PI)*.8f;s*=.8f;
                }
                else
                {
                    float span=Mathf.Max(top-from,.001f),u=(bubbleFrom[i]+now*bubbleRise[i]/span)%1f,y=from+u*span,r=Mathf.Max(0,shape.R(y)-.00035f);
                    float x=cx*r,z=cz*r,surface=(plane-n.x*x-n.z*z)/n.y;
                    p=new Vector3(x+shape.K.Axis,y,z);alpha=y<surface-.001f?Mathf.Clamp01(u*8)*Mathf.Clamp01((surface-y)/.004f)*.75f:0;
                }
                var rr=right*s;var uu=upward*s;int v=i*4;
                fizzAt[v]=p-rr-uu;fizzAt[v+1]=p+rr-uu;fizzAt[v+2]=p+rr+uu;fizzAt[v+3]=p-rr+uu;
                var c=new Color32(255,252,236,(byte)(alpha*255));fizzTint[v]=fizzTint[v+1]=fizzTint[v+2]=fizzTint[v+3]=c;
            }
            fizz.vertices=fizzAt;fizz.colors32=fizzTint;
        }
        // The garnish rides the surface (LiquidShape.RaftAt); lying pieces lie on its slope, sticks lean only a little with it.
        void Float(Vector3 n,bool any)
        {
            if(!raft)return;
            raft.localPosition=shape.RaftAt(n,plane,any,out float scale);
            // It rides the ripples too (the same rings the shader draws).
            if(gpu&&any){var at=new Vector2(raft.localPosition.x-shape.K.Axis,raft.localPosition.z);raft.localPosition+=Vector3.up*(.8f*(RingHeight(at,ripA)+RingHeight(at,ripB)));}
            raft.localRotation=any?Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,n),shape.Raft.Upright?.4f:1f):Quaternion.identity;
            raft.localScale=Vector3.one*scale;
        }
    }
}
