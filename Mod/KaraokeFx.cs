using System;
using System.Collections.Generic;
using System.Diagnostics;
using BepInEx.Configuration;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using Debug=UnityEngine.Debug;
namespace StarlightCabaret
{
    /// (2.41) The karaoke as a show: what every client draws round a song from the world state it already has (the run's
    /// phase, singer, line scores, reactions, result and the evening's results; no new protocol). The hall's look while a
    /// song is on (HallLightScenes/HallShowRig read StageLook: a warm follow spot on the singer, the audience darker, back
    /// to the host's scene after), the reactions as floating claps/hearts/stars over the clappers and a confetti burst at
    /// the result (one pooled additive-free mesh, hard cap), a crowd cheer, an applause bed while the hall claps, and the
    /// «new best of the evening» moment. `[Karaoke] Effects = full|reduced|off` (reduced: no bouncing, flying or sweeps,
    /// a third of the particles; off: the 2.30 look). Older clients see none of it and lose nothing.
    internal static class KaraokeFx
    {
        // ---- the setting
        static ConfigEntry<string> setting;static float settingAt=-10;static int level=2;
        internal static int Level
        {
            get
            {
                if(Time.unscaledTime-settingAt>2)
                {
                    settingAt=Time.unscaledTime;
                    try
                    {
                        if(setting==null&&CabaretPlugin.Active)setting=CabaretPlugin.Active.Config.Bind("Karaoke","Effects","full",new ConfigDescription("Karaoke show effects: full; reduced (no bouncing, flying or light sweeps, fewer particles); off (the plain look of 2.30).",new AcceptableValueList<string>("full","reduced","off")));
                        string v=(setting?.Value??"full").Trim().ToLowerInvariant();level=v=="off"?0:v=="reduced"?1:2;
                    }
                    catch(Exception){level=2;}
                }
                return level;
            }
        }
        internal static bool Full=>Level>=2;internal static bool On=>Level>=1;
        // ---- easing
        internal static float OutCubic(float k){k=Mathf.Clamp01(k);float x=1-k;return 1-x*x*x;}
        internal static float OutBack(float k){k=Mathf.Clamp01(k);const float c=1.70158f;float x=k-1;return 1+(c+1)*x*x*x+c*x*x;}
        /// A small pop: 1 at rest, up by `amount` and back over `length` seconds after the moment.
        internal static float Pop(float age,float length=.25f,float amount=.3f)=>age<0||age>length||!Full?1:1+amount*Mathf.Sin(Mathf.PI*age/length)*(1-.5f*age/length);
        // ---- the moments, from the world's run
        static int seenRun=-1;static string seenPhase="";internal static float PhaseAt=-100;static bool sawSong;static int burstRun=-1;
        internal static bool StageLook;internal static float LookSince=-100;static bool sweepPending;internal static int Singer;
        /// The new best of the evening: for which run, by how much.
        internal static int BestRun=-1,BestWas,BestNow;internal static float BestAt=-100;
        internal static bool TakeSweep(){if(!sweepPending)return false;sweepPending=false;return true;}
        /// Where the singer stands (the world's position), for the follow spot and the show rig's heads.
        internal static Vector3? SingerAt{get{if(Singer<=0)return null;var p=StageRoles.Player(Singer);if(p==null||!(p["position"] is JArray))return null;return StageRoles.V(p["position"]);}}
        static readonly Stopwatch watch=new Stopwatch();internal static double CostMs,CostMax;static int costN;
        internal static void Begin(){watch.Restart();}
        static int costFrame;static double frameMs;static readonly double[] costRing=new double[600];static int costRingN;
        /// The show's own time, summed per frame: the average, the 95th percentile of the last 600 frames, the most.
        internal static void End(){watch.Stop();double ms=watch.Elapsed.TotalMilliseconds;if(Time.frameCount!=costFrame){if(costFrame>0)Push(frameMs);costFrame=Time.frameCount;frameMs=0;}frameMs+=ms;}
        static void Push(double ms){CostMs+=(ms-CostMs)*(costN<120?1f/(++costN):1/120f);if(ms>CostMax)CostMax=ms;costRing[costRingN++%costRing.Length]=ms;}
        internal static double CostP95{get{int n=Math.Min(costRingN,costRing.Length);if(n==0)return 0;var v=new double[n];Array.Copy(costRing,v,n);Array.Sort(v);return v[(int)(n*.95)];}}
        internal static string Census()=>"level "+Level+", look "+StageLook+", particles "+KaraokeParticles.Alive+"/"+KaraokeParticles.Cap+" (most "+KaraokeParticles.Most+", spawned "+KaraokeParticles.Spawned+"), confetti bursts "+KaraokeParticles.Bursts+", floaters "+KaraokeParticles.Floaters+", best "+(BestRun>0?BestWas+"→"+BestNow:"none")+", spot "+KaraokeSpot.Level.ToString("F2")+", fx cost per frame "+CostMs.ToString("F3")+" ms avg, p95 "+CostP95.ToString("F3")+", max "+CostMax.ToString("F2")+" (frames "+costRingN+")";
        /// Every frame from KaraokeView: phase changes, the hall's look, the result's burst and cheer.
        internal static void Tick(JObject state)
        {
            var run=Karaoke.Run;string phase=Karaoke.Phase;int n=Karaoke.RunN;float now=Time.unscaledTime;
            if(n!=seenRun||phase!=seenPhase)
            {
                if(n!=seenRun)sawSong=false;
                seenRun=n;seenPhase=phase;PhaseAt=now;
                if(phase=="singing"||phase=="voting")sawSong=true;
            }
            // The result, seen as it happened (not arriving late into it): the burst, the cheer, maybe the new best. After the jury's marks.
            if(phase=="result"&&sawSong&&burstRun!=n&&!Karaoke.Revealing&&run?["result"] is JObject r)
            {
                burstRun=n;int total=(int?)r["total"]??0;
                int best=-1,others=0;if(state["results"] is JArray all)foreach(var x in all){if((int?)x["n"]==n)continue;others++;best=Math.Max(best,(int?)x["total"]??0);}
                bool record=others>0&&total>best&&total>0;
                if(record){BestRun=n;BestWas=best;BestNow=total;BestAt=now;}
                if(On)
                {
                    float part=Mathf.Clamp01(total/10000f);KaraokeParticles.Confetti(part,record);
                    KaraokeSounds.Crowd(part,record);
                }
            }
            bool look=On&&run!=null&&(phase=="singing"||phase=="voting"||phase=="result"&&now-PhaseAt<6+KReveal.Length(Karaoke.Marks?.Count??0));
            if(look&&!StageLook){LookSince=now;sweepPending=Full;}
            StageLook=look;Singer=look?Karaoke.Singer:0;
        }
        internal static void Off(){StageLook=false;Singer=0;seenRun=-1;seenPhase="";}
        /// The hall's look while a song is on (not one of the host's scenes; channels as HallLightScenes.Looks): the house and
        /// the audience's lamps low, the stage warm, the follow spot full on the singer, the rig's heads gold over the singer,
        /// no audience washes.
        //                                     House Amber Cand  Wash  Key   Garl  Pool  Tree  Star  Amb   Back  Foll  Movr  Ball  Colr  Flood Brth  Chase  Heads Foot  Up    Blind Crowd
        internal static readonly float[] Look={ .05f, 0,    .45f, .40f, .60f, .40f, .10f, .35f, .85f, .42f, .55f, 1.25f,0,    0,    0,    0,    0,    0,     .60f, .90f, .25f, 0,    0 };
    }

    /// The karaoke's particles in the hall: the reactions over the clappers' heads and the result's confetti, all in one
    /// mesh (camera-facing quads rebuilt just before the main camera draws, one material, one draw call, no shadows), at
    /// most `Cap` alive (a third with reduced effects; the oldest floater gives way). Nothing alive: nothing drawn.
    internal sealed class KaraokeParticles:MonoBehaviour
    {
        internal const int Max=160;internal static int Cap=>KaraokeFx.Full?Max:Max/3;const int FloaterCap=40;
        internal static int Alive,Most,Spawned,Bursts,Floaters;
        struct P{internal Vector3 Pos,Vel;internal float Born,Life,Size,Spin,Angle,Sway,Drag,Gravity;internal int Cell;internal Color Colour;internal bool Floater,Flat;}
        static readonly P[] all=new P[Max];static int count;static KaraokeParticles instance;
        Mesh mesh;MeshRenderer view;Vector3[] verts;Color[] cols;Vector2[] uvs;bool built;
        internal const int CellStar=0,CellHeart=1,CellClap=2,CellPaper=3;
        static readonly System.Random dice=new System.Random(241);static float R(float a,float b)=>a+(float)dice.NextDouble()*(b-a);
        static Vector3 Local(Vector3 v)=>CabaretPlugin.Origin+v;
        void Awake(){instance=this;}
        void OnEnable(){Camera.onPreCull+=PreCull;}
        void OnDisable(){Camera.onPreCull-=PreCull;}
        GameObject viewGo;
        void OnDestroy(){if(instance==this)instance=null;count=0;Alive=0;if(mesh)Destroy(mesh);if(viewGo)Destroy(viewGo);}
        void Build()
        {
            built=true;mesh=new Mesh{name="Karaoke particles"};mesh.MarkDynamic();verts=new Vector3[Max*4];cols=new Color[Max*4];uvs=new Vector2[Max*4];var tris=new int[Max*6];
            for(int i=0;i<Max;i++){int v=i*4,t=i*6;tris[t]=v;tris[t+1]=v+1;tris[t+2]=v+2;tris[t+3]=v;tris[t+4]=v+2;tris[t+5]=v+3;}
            mesh.vertices=verts;mesh.colors=cols;mesh.uv=uvs;mesh.triangles=tris;mesh.bounds=new Bounds(Vector3.zero,Vector3.one*1e4f);
            // World-space vertices: the view stands at the world's origin, not under the venue (whose transform would move them again).
            var go=new GameObject("Karaoke particles view");viewGo=go;go.AddComponent<MeshFilter>().sharedMesh=mesh;view=go.AddComponent<MeshRenderer>();
            view.sharedMaterial=new Material(Shader.Find("Sprites/Default")){name="Karaoke particles",mainTexture=Atlas(),renderQueue=3100};
            view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;view.receiveShadows=false;view.sortingOrder=12;view.enabled=false;
        }
        static int Take(bool floater)
        {
            if(count<Cap)return count++;
            // Full: the oldest of its kind gives way (a floater never pushes confetti out mid-burst, and the other way round).
            int oldest=-1;float born=float.MaxValue;for(int i=0;i<count;i++)if(all[i].Floater==floater&&all[i].Born<born){born=all[i].Born;oldest=i;}
            return oldest;
        }
        /// Where the newest floater started (world), for the release probe's view.
        internal static Vector3 NewestFloater;
        static void Add(P p){int k=Take(p.Floater);if(k<0)return;p.Born=Time.time;all[k]=p;Spawned++;if(p.Floater)NewestFloater=p.Pos;}
        /// A reaction over somebody's head: applause (kind 1) claps, «браво» (2) a heart and stars.
        internal static void Reaction(int kind,Vector3 head)
        {
            if(!KaraokeFx.On||!instance)return;int floaters=0;for(int i=0;i<count;i++)if(all[i].Floater)floaters++;if(floaters>=(KaraokeFx.Full?FloaterCap:FloaterCap/3))return;
            int n=KaraokeFx.Full?3:1;Floaters++;
            for(int i=0;i<n;i++)
            {
                bool main=i==0;int cell=kind==2?(main?CellHeart:CellStar):(i<2?CellClap:CellStar);
                var colour=cell==CellHeart?new Color(1f,.38f,.48f,1):cell==CellClap?new Color(1f,.93f,.78f,1):new Color(1f,.82f,.36f,1);
                Add(new P{Pos=head+new Vector3(R(-.18f,.18f),R(-.05f,.12f),R(-.18f,.18f)),Vel=new Vector3(R(-.12f,.12f),R(.45f,.70f),R(-.12f,.12f)),Life=R(1.4f,1.9f),Size=(main?.30f:.17f)*R(.9f,1.1f),Sway=R(0,6.28f),Drag=.6f,Gravity=0,Cell=cell,Colour=colour,Floater=true,Spin=R(-40,40)});
            }
        }
        /// The result's confetti from two cannons over the stage's front (scaled by the score), gold stars from the singer on a new best.
        internal static void Confetti(float score,bool record)
        {
            if(!instance)return;Bursts++;int n=Mathf.RoundToInt((30+90*score)*(KaraokeFx.Full?1:1/3f));
            Color[] paper={new Color(1f,.84f,.42f),new Color(1f,.95f,.82f),new Color(.62f,.12f,.20f),new Color(.16f,.24f,.55f),new Color(1f,.55f,.62f),new Color(.95f,.70f,.30f)};
            for(int i=0;i<n;i++)
            {
                float side=i%2==0?-1:1;var from=Local(new Vector3(side*R(2.2f,2.9f),4.5f,R(3.6f,4.1f)));
                Add(new P{Pos=from,Vel=new Vector3(-side*R(.4f,2.4f),R(2.2f,4.6f),-R(1.4f,3.8f)),Life=R(3.8f,5.4f),Size=R(.07f,.11f),Spin=R(220,560)*(R(0,1)<.5f?-1:1),Angle=R(0,360),Sway=R(0,6.28f),Drag=1.1f,Gravity=-3.4f,Cell=CellPaper,Colour=paper[i%paper.Length],Flat=true});
            }
            var at=KaraokeFx.SingerAt;if(!record||!at.HasValue)return;
            int stars=KaraokeFx.Full?28:9;
            for(int i=0;i<stars;i++){float a=i*Mathf.PI*2/stars;Add(new P{Pos=at.Value+Vector3.up*1.7f,Vel=new Vector3(Mathf.Cos(a)*R(1.2f,2.2f),R(1.6f,3.2f),Mathf.Sin(a)*R(1.2f,2.2f)*.6f),Life=R(1.6f,2.4f),Size=R(.12f,.2f),Spin=R(-90,90),Drag=1.6f,Gravity=-2.2f,Cell=CellStar,Colour=new Color(1f,.86f,.40f)});}
        }
        void LateUpdate()
        {
            if(count==0){Alive=0;if(view&&view.enabled)view.enabled=false;return;}
            KaraokeFx.Begin();
            float now=Time.time,dt=Mathf.Min(Time.deltaTime,.1f);
            for(int i=count-1;i>=0;i--)
            {
                ref var p=ref all[i];float age=now-p.Born;if(age>p.Life){all[i]=all[--count];continue;}
                p.Vel*=Mathf.Exp(-p.Drag*dt);p.Vel.y+=p.Gravity*dt;
                // Paper falls no faster than ~1 m/s once it has slowed (the air holds it), and drifts.
                if(p.Flat&&p.Vel.y<-1.05f)p.Vel.y=-1.05f;
                p.Pos+=p.Vel*dt;if(p.Flat||p.Floater)p.Pos.x+=Mathf.Sin(age*2.6f+p.Sway)*.12f*dt;p.Angle+=p.Spin*dt;
            }
            Alive=count;Most=Math.Max(Most,count);
            if(!built)Build();if(!view.enabled)view.enabled=true;
            var cam=Camera.main;if(cam)Geometry(cam);
            KaraokeFx.End();
        }
        // The quads face the main camera as it stands after this frame's moves (LateUpdate); a camera moved after that and
        // rendered by hand (the probe's views) gets them turned to it too, where the pipeline calls onPreCull.
        Vector3 facedFrom;Quaternion facedTurn;
        void PreCull(Camera cam)
        {
            if(!built||count==0||cam!=Camera.main)return;
            if(cam.transform.position==facedFrom&&cam.transform.rotation==facedTurn)return;
            KaraokeFx.Begin();Geometry(cam);KaraokeFx.End();
        }
        void Geometry(Camera cam)
        {
            facedFrom=cam.transform.position;facedTurn=cam.transform.rotation;
            Vector3 right=cam.transform.right,up=cam.transform.up;float now=Time.time;
            for(int i=0;i<Max;i++)
            {
                int v=i*4;if(i>=count){if(verts[v]!=Vector3.zero||verts[v+2]!=Vector3.zero){verts[v]=verts[v+1]=verts[v+2]=verts[v+3]=Vector3.zero;}continue;}
                var p=all[i];float age=now-p.Born,life=p.Life;
                float grow=p.Floater?KaraokeFx.OutBack(age/.22f):1,fade=Mathf.Clamp01((life-age)/(p.Floater?.5f:.9f));
                float s=p.Size*grow,w=s,h=s;
                // Paper tumbles: its width turns with its spin (a flat sheet seen edge-on and face-on).
                if(p.Flat){w=s*(.25f+.75f*Mathf.Abs(Mathf.Cos(p.Angle*Mathf.Deg2Rad*.5f)));h=s*.6f;}
                float a=p.Angle*Mathf.Deg2Rad*(p.Flat?1:.25f);float ca=Mathf.Cos(a),sa=Mathf.Sin(a);
                Vector3 r=(right*ca+up*sa)*w,u=(-right*sa+up*ca)*h;
                verts[v]=p.Pos-r-u;verts[v+1]=p.Pos-r+u;verts[v+2]=p.Pos+r+u;verts[v+3]=p.Pos+r-u;
                var c=p.Colour;c.a*=fade;cols[v]=cols[v+1]=cols[v+2]=cols[v+3]=c;
                float u0=(p.Cell%2)*.5f,v0=(p.Cell/2)*.5f;uvs[v]=new Vector2(u0,v0);uvs[v+1]=new Vector2(u0,v0+.5f);uvs[v+2]=new Vector2(u0+.5f,v0+.5f);uvs[v+3]=new Vector2(u0+.5f,v0);
            }
            mesh.vertices=verts;mesh.colors=cols;mesh.uv=uvs;
        }
        /// Four 64-px cells: a soft star, a heart, two clapping hands, a sheet of paper.
        static Texture2D atlas;
        internal static Texture2D Atlas()
        {
            if(atlas)return atlas;const int n=128,c=64;atlas=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Karaoke particles",wrapMode=TextureWrapMode.Clamp};var px=new Color32[n*n];
            float Star(float x,float y){float r=Mathf.Sqrt(x*x+y*y),a=Mathf.Atan2(y,x);float k=Mathf.Repeat(a-Mathf.PI/2,2*Mathf.PI/5)/(2*Mathf.PI/5);float edge=.40f+(.86f-.40f)*Mathf.Abs(k*2-1);return Mathf.Max(Mathf.Clamp01((edge-r)*24),.45f*Mathf.Clamp01(1-r)*Mathf.Clamp01(1-r));}
            float Heart(float x,float y){x*=1.25f;y=y*1.25f+.15f;float q=x*x+y*y-1;float f=q*q*q-x*x*y*y*y;return Mathf.Clamp01(-f*6);}
            float Ellipse(float x,float y,float cx,float cy,float rx,float ry,float rot){float cs=Mathf.Cos(rot),sn=Mathf.Sin(rot);float dx=x-cx,dy=y-cy;float u=(dx*cs+dy*sn)/rx,v=(-dx*sn+dy*cs)/ry;return Mathf.Clamp01((1-Mathf.Sqrt(u*u+v*v))*10);}
            float Clap(float x,float y)
            {
                float hands=Mathf.Max(Ellipse(x,y,-.20f,-.12f,.26f,.52f,-.38f),Ellipse(x,y,.20f,-.12f,.26f,.52f,.38f));
                // Three short strokes over the hands: the sound.
                float lines=0;for(int i=-1;i<=1;i++){float ax=i*.32f,ay=.62f-Mathf.Abs(i)*.06f;float dx=x-ax,dy=y-ay;float along=dx*Mathf.Sin(i*.5f)+dy*Mathf.Cos(i*.5f),across=dx*Mathf.Cos(i*.5f)-dy*Mathf.Sin(i*.5f);if(Mathf.Abs(along)<.13f)lines=Mathf.Max(lines,Mathf.Clamp01((.05f-Mathf.Abs(across))*30));}
                return Mathf.Max(hands,lines);
            }
            float Paper(float x,float y)=>Mathf.Clamp01((.82f-Mathf.Abs(x))*14)*Mathf.Clamp01((.62f-Mathf.Abs(y))*14);
            for(int cell=0;cell<4;cell++)for(int y=0;y<c;y++)for(int x=0;x<c;x++)
            {
                float fx=(x+.5f)/c*2-1,fy=(y+.5f)/c*2-1;float a=cell==0?Star(fx,fy):cell==1?Heart(fx,fy):cell==2?Clap(fx,fy):Paper(fx,fy);
                // A light rim inside the shapes (the icons read on any backdrop).
                float shade=cell==3?1:Mathf.Lerp(.78f,1f,Mathf.Clamp01(1-(fx*fx+fy*fy)));
                px[(y+(cell/2)*c)*n+x+(cell%2)*c]=new Color32((byte)(255*shade),(byte)(255*shade),(byte)(255*shade),(byte)(255*a));
            }
            atlas.SetPixels32(px);atlas.Apply();return atlas;
        }
    }

    /// (2.41) The singer singled out while a song is on, with no light of its own: a warm pool on the stage round the
    /// singer's feet and a soft beam down to it from the show rig's bar, both additive (one mesh of two quads, one draw
    /// call). As a song starts they sweep in from over the audience's left (as the follow spot does), and fade with the look.
    internal sealed class KaraokeSpot:MonoBehaviour
    {
        Mesh mesh;MeshRenderer view;readonly Vector3[] verts=new Vector3[8];readonly Color[] cols=new Color[8];
        float level;Vector3 at,speed;float since=-100;bool placed;
        internal static float Level;
        static readonly Vector3 BarHead=new Vector3(0,4.86f,3.75f),SweepFrom=new Vector3(-5.2f,0,-2.5f);
        void Build()
        {
            mesh=new Mesh{name="Karaoke spot"};mesh.MarkDynamic();mesh.vertices=verts;mesh.colors=cols;
            mesh.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(.5f,1),new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(.5f,1),new Vector2(1,1),new Vector2(1,0)};
            mesh.triangles=new[]{0,1,2,0,2,3,4,5,6,4,6,7};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*1e4f);
            var go=new GameObject("Karaoke spot view");viewGo=go;go.AddComponent<MeshFilter>().sharedMesh=mesh;view=go.AddComponent<MeshRenderer>();
            view.sharedMaterial=Additive();view.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;view.receiveShadows=false;view.enabled=false;
        }
        static Material Additive()
        {
            var tex=Texture();
            foreach(var name in new[]{"Legacy Shaders/Particles/Additive","Mobile/Particles/Additive"})
            {var sh=Shader.Find(name);if(!sh)continue;var m=new Material(sh){name="Karaoke spot",mainTexture=tex,renderQueue=3060};if(m.HasProperty("_TintColor"))m.SetColor("_TintColor",new Color(.5f,.5f,.5f,.5f));return m;}
            return new Material(Shader.Find("Sprites/Default")){name="Karaoke spot",mainTexture=tex,renderQueue=3060};
        }
        /// Left half: the pool (a soft disc, brighter rim); right half: the beam (soft across, fading at both ends).
        static Texture2D Texture()
        {
            const int w=128,h=64;var t=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Karaoke spot",wrapMode=TextureWrapMode.Clamp};var px=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float a;
                if(x<64){float dx=(x+.5f-32)/32f,dy=(y+.5f-32)/32f,r=Mathf.Sqrt(dx*dx+dy*dy);a=Mathf.Clamp01(1-r);a=a*a*(.75f+.25f*Mathf.Clamp01(1-Mathf.Abs(r-.75f)*5));}
                else{float u=(x-64+.5f)/64f*2-1,v=(y+.5f)/h;a=Mathf.Exp(-u*u*4)*Mathf.Clamp01(v*6)*Mathf.Clamp01((1-v)*3);}
                byte b=(byte)(255*Mathf.Clamp01(a));px[y*w+x]=new Color32(b,b,b,b);
            }
            t.SetPixels32(px);t.Apply();return t;
        }
        void LateUpdate()
        {
            bool on=KaraokeFx.StageLook;float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            level=Mathf.MoveTowards(level,on?1:0,dt/(on?.8f:1.2f));Level=level;
            if(level<=0){if(view&&view.enabled)view.enabled=false;placed=false;return;}
            KaraokeFx.Begin();
            if(!mesh)Build();var origin=CabaretPlugin.Origin;
            var singer=KaraokeFx.SingerAt;var want=singer.HasValue?singer.Value:Karaoke.Microphone-Vector3.up*1.5f;
            // A new song's look: from over the audience's left onto the singer (eased, ~1.5 s).
            if(KaraokeFx.LookSince!=since){since=KaraokeFx.LookSince;if(KaraokeFx.Full){at=origin+SweepFrom;at.y=want.y;speed=Vector3.zero;placed=true;}}
            if(!placed){at=want;placed=true;}
            bool sweeping=Time.unscaledTime-since<2.2f;at=Vector3.SmoothDamp(at,want,ref speed,sweeping?.55f:.15f,sweeping?9:40,Mathf.Max(dt,1e-4f));
            var cam=Camera.main;if(!cam){KaraokeFx.End();return;}
            var warm=new Color(1f,.82f,.52f);
            // The pool: flat on the floor round the feet.
            float r=.95f;var p=at+Vector3.up*.03f;
            verts[0]=p+new Vector3(-r,0,-r);verts[1]=p+new Vector3(-r,0,r);verts[2]=p+new Vector3(r,0,r);verts[3]=p+new Vector3(r,0,-r);
            var pc=warm*(.85f*level);pc.a=.85f*level;cols[0]=cols[1]=cols[2]=cols[3]=pc;
            // The beam: from the bar's middle head down to the pool, turned to face the camera round its own axis.
            var top=origin+BarHead;var bottom=at+Vector3.up*.15f;var axis=(bottom-top).normalized;var side=Vector3.Cross(axis,(cam.transform.position-(top+bottom)*.5f).normalized).normalized;
            verts[4]=bottom-side*.75f;verts[5]=top-side*.10f;verts[6]=top+side*.10f;verts[7]=bottom+side*.75f;
            var bc=warm*(.32f*level);bc.a=.32f*level;cols[4]=cols[5]=cols[6]=cols[7]=bc;
            mesh.vertices=verts;mesh.colors=cols;if(!view.enabled)view.enabled=true;
            KaraokeFx.End();
        }
        GameObject viewGo;
        void OnDestroy(){if(mesh)Destroy(mesh);if(viewGo)Destroy(viewGo);}
    }

    /// The karaoke wipe: the line's words with the sung part gold, the syllable being sung filled from left to right in
    /// time (vertex colours of its letters; the text itself changes only per syllable, as before).
    internal sealed class KWipe
    {
        KLine line;int lineSung=-2;readonly List<int> map=new List<int>();string plain="";int lead;
        internal static readonly Color Sung=new Color(1f,.843f,.416f,1),Bright=new Color(1f,.93f,.62f,1);
        /// The words of a line: plain (trimmed) and which note each letter belongs to.
        void Prepare(KLine l)
        {
            map.Clear();var sb=new System.Text.StringBuilder();
            for(int i=0;i<l.Notes.Length;i++){string t=l.Notes[i].Text.Replace("~","").Replace("<","").Replace(">","");foreach(char ch in t){sb.Append(ch);map.Add(i);}}
            string all=sb.ToString();lead=all.Length-all.TrimStart().Length;plain=all.Trim();
        }
        /// The text to show (the sung notes in a gold tag; the probe and the layout check read it), set when it changes, and
        /// the letters of the note being sung filled to `beat`. `tint` false: tags only (the 2.30 look).
        internal void Apply(TMP_Text t,KLine l,double beat,Color baseColour,bool tint)
        {
            if(l!=line){line=l;lineSung=-2;Prepare(l);}
            int sung=-1;for(int i=0;i<l.Notes.Length;i++)if(beat>=l.Notes[i].Start)sung=i;
            if(sung!=lineSung||t.text.Length==0&&plain.Length>0)
            {
                lineSung=sung;var sb=new System.Text.StringBuilder();bool open=false;
                for(int k=0;k<plain.Length;k++){bool s=map[k+lead]<=sung;if(s&&!open){sb.Append("<color=#ffd76a>");open=true;}if(!s&&open){sb.Append("</color>");open=false;}sb.Append(plain[k]);}
                if(open)sb.Append("</color>");t.text=sb.ToString();
                if(tint)t.ForceMeshUpdate();
            }
            if(!tint||sung<0)return;
            var note=l.Notes[sung];float p=note.Len>0?Mathf.Clamp01((float)((beat-note.Start)/note.Len)):1;
            var info=t.textInfo;if(info==null||info.characterCount==0)return;
            // The letters of the note being sung: k of m, each filled by its share of the note's time.
            int first=-1,m=0;for(int k=0;k<plain.Length&&k<info.characterCount;k++)if(map[k+lead]==sung){if(first<0)first=k;m++;}
            if(first<0)return;
            Color32 gold=note.Golden?Bright:Sung,white=baseColour;bool any=false;
            for(int j=0;j<m;j++)
            {
                int k=first+j;var ci=info.characterInfo[k];if(!ci.isVisible)continue;
                float f=Mathf.Clamp01(p*m-j);var cs=info.meshInfo[ci.materialReferenceIndex].colors32;int v=ci.vertexIndex;if(cs==null||v+3>=cs.Length)continue;
                Color32 left=Color32.Lerp(white,gold,Mathf.Clamp01(f*2)),right=Color32.Lerp(white,gold,Mathf.Clamp01(f*2-1));
                left.a=right.a=cs[v].a;cs[v]=cs[v+1]=left;cs[v+2]=cs[v+3]=right;any=true;
            }
            if(any)t.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }
        internal void Reset(){line=null;lineSung=-2;}
    }
}
