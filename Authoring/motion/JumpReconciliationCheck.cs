// Jump reconciliation check (2.24): the client's own prediction (Mod/NativeMotionPrediction.cs, compiled in) against a
// stand-in for the world that takes input as Server/src/world.rs does (legacy: latest packet, a press latched on its rising
// edge; ticked: one numbered command a step, the jitter buffer of Server/src/commands.rs), one step every 20 ms of wall time,
// with frame timing, one-way delay, jitter and loss. The world's body is the same class stepped one whole tick at a time.
// Measured: how far the picture (VisualPosition) is from the same input run with no network at all, around each jump.
using System;using System.Collections.Generic;using System.Linq;using System.Reflection;using UnityEngine;using StarlightCabaret;
namespace StarlightCabaret{static class NativeProps{internal static bool Yields(Collider c,Vector3 n)=>false;}class NativeCabaretClient{internal static float TickHz=50f;}}
static class JumpReconciliationCheck{
 // A flat floor at y=0 under a capsule whose feet are `half`+0.2 under its middle (Stock2 capsule radius .19).
 // --crawl <case> (2.25): a slab over the way, 3 m wide... no end sideways, from z SlabFrom to SlabTo, its underside at
 // SlabAt (0.8 m; --gap) and 0.2 m thick. A capsule (radius 0.2, as the floor's) swept against it in 2 mm steps.
 static bool slab;static float SlabFrom=3,SlabTo=7,SlabAt=.8f,SlabThick=.2f;
 static float SlabGap(Vector3 c,float half,out Vector3 n){float zc=Mathf.Clamp(c.z,SlabFrom,SlabTo),lo=c.y-half,hi=c.y+half,top=SlabAt+SlabThick;
  float dy=hi<SlabAt?hi-SlabAt:lo>top?lo-top:0,dz=c.z-zc;n=new Vector3(0,dy,dz);float m=n.magnitude;
  if(m<1e-6f){n=c.y<SlabAt+SlabThick/2?Vector3.down:Vector3.up;return -.2f;}n/=m;return m-.2f;}
 static bool Slab(Vector3 c,float half,Vector3 d,out RaycastHit hit){hit=default;float len=d.magnitude;if(len<1e-6f)return false;
  // (Begun inside it: as Unity has it, met at once, the normal against the sweep.)
  if(SlabGap(c,half,out _)<=0){hit.distance=0;hit.normal=-d/len;hit.point=c;return true;}
  for(float a=0;a<=len+.015f;a+=.002f){var p=c+d/len*a;if(SlabGap(p,half,out var n)<=0){if(Vector3.Dot(n,d)>=0)continue;hit.distance=Mathf.Max(0,a-.002f);hit.normal=n;hit.point=p;return true;}}return false;}
 static bool Floor(Vector3 c,float half,Vector3 d,out RaycastHit hit){
  if(slab&&Slab(c,half,d,out var sh)){if(!FloorOnly(c,half,d,out var fh)||fh.distance>sh.distance){hit=sh;return true;}hit=fh;return true;}
  return FloorOnly(c,half,d,out hit);}
 static bool FloorOnly(Vector3 c,float half,Vector3 d,out RaycastHit hit){hit=default;float bottom=c.y-half-.2f;if(d.y>=0)return false;float len=d.magnitude;if(len<1e-6f)return false;float along=bottom/(-d.y/len);if(along>len+.015f)return false;hit.distance=Mathf.Max(0,along);hit.normal=Vector3.up;hit.point=c+d/len*along;return true;}
 // --fence (2.25 motion): a fence like the express yard's (0.13 m thick, its top FenceTop = 1.14 m; --fence-top) 0.3 m to the
 // right of the way, along it; the run back goes slantwise into it (as on the stand), slides along it and jumps over it.
 // The client's sweep (NativeMotionPrediction.Cast, 0.19 round) and the world's solver take the corner a little differently
 // (the world's stand-in, the same class, sweeps --fence-world-r 0.195 here: it slides along a few mm further off) (stand,
 // crawl-b: the world passed the corner 4.5 mm outside the footing ball, the client inside). --fence-shift <cm> moves the
 // world's fence further. Footing is the stock ball (0.15 round the feet) against floor and fence. Fails on a correction
 // over 1.2 cm.
 static bool fence;static float FenceX=.30f,FenceTop=1.14f,FenceShift=0,FenceWorldR=.195f;
 static float FenceGap(Vector3 c,float half,float shift,out Vector3 n){float radius=shift<0?.19f:FenceWorldR;float x0=FenceX+Mathf.Max(0,shift),x1=x0+.13f,lo=c.y-half,hi=c.y+half;
  float dx=c.x<x0?c.x-x0:c.x>x1?c.x-x1:0,dy=hi<0?hi:lo>FenceTop?lo-FenceTop:0;n=new Vector3(dx,dy,0);float m=n.magnitude;
  if(m<1e-6f){n=c.x<x0+.065f?Vector3.left:Vector3.right;return -radius;}n/=m;return m-radius;}
 static bool Fence(Vector3 c,float half,Vector3 d,float shift,out RaycastHit hit){hit=default;float len=d.magnitude;if(len<1e-6f)return false;
  if(FenceGap(c,half,shift,out var n0)<=0){hit.distance=0;hit.normal=-d/len;hit.point=c;return true;}
  for(float a=0;a<=len+.015f;a+=.002f){var p=c+d/len*a;if(FenceGap(p,half,shift,out var n)<=0){if(Vector3.Dot(n,d)>=0)continue;hit.distance=Mathf.Max(0,a-.002f);hit.normal=n;hit.point=p;return true;}}return false;}
 static bool FenceQuery(Vector3 c,float half,Vector3 d,float shift,out RaycastHit hit){bool f=Fence(c,half,d,shift,out var fh);bool g=Floor(c,half,d,out var gh);
  if(f&&(!g||fh.distance<gh.distance)){hit=fh;return true;}hit=gh;return g;}
 static bool FloorC(Vector3 c,float half,Vector3 d,out RaycastHit hit)=>fence?FenceQuery(c,half,d,-1,out hit):Floor(c,half,d,out hit);
 static bool FloorW(Vector3 c,float half,Vector3 d,out RaycastHit hit)=>fence?FenceQuery(c,half,d,FenceShift,out hit):Floor(c,half,d,out hit);
 static bool Ball(Vector3 p,float r,float shift){if(p.y<r)return true;float x0=FenceX+Mathf.Max(0,shift),x1=x0+.13f;float dx=p.x<x0?x0-p.x:p.x>x1?p.x-x1:0,dy=p.y>FenceTop?p.y-FenceTop:0;return dx*dx+dy*dy<r*r;}
 static readonly BindingFlags All=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static T Get<T>(object o,string f)=>(T)o.GetType().GetField(f,All).GetValue(o);
 static float[] Wire(NativeMotionPrediction p,bool ticked,uint executed,bool real){
  var walk=Get<NativeStockMotor>(p,"walk");var w=new List<float>(walk.S);
  w.AddRange(new[]{Get<bool>(p,"grounded")?1f:0f,Get<float>(p,"groundHold"),Get<float>(p,"groundOff"),Get<float>(p,"coyote"),Get<float>(p,"jumpBuffer"),Get<float>(p,"jumpCooldown"),9.81f,Get<float>(p,"crouchHold"),Get<float>(p,"crouchRest"),p.TumbleLock});
  if(ticked){w.Add(executed&0xFFFFF);w.Add(real?1:0);}return w.ToArray();}
 struct In{internal Vector2 Keys;internal bool Sprint,Jump,Crouch;internal float Yaw;internal int Deck;}
 // --deck (2.25): the same floor is the express's carriage, going: from rest to 4.6 m/s at 1.25 m/s², a curve of 0.35 rad/s
 // from 6 s to 9 s, braking at 2.35 m/s² from 11 s to a stop. A floor of no end looks the same wherever it is: what moves
 // is the frame the body is in. The world's stand-in steps in it as the world does (the floor's pace given to the legs).
 static bool deckMode,deckOff,noCurve;
 static readonly List<Pose> floorPath=new List<Pose>();
 static Pose FloorAt(double t){
  if(floorPath.Count==0){var at=Vector3.zero;float yaw=0,v=0;for(int i=0;i<=20000;i++){floorPath.Add(new Pose(at,new Quaternion(0,Mathf.Sin(yaw/2),0,Mathf.Cos(yaw/2))));float tt=i*.001f;
    v=tt<11?Mathf.Min(4.6f,v+1.25f*.001f):Mathf.Max(0,v-2.35f*.001f);if(Environment.GetEnvironmentVariable("JRC_STILL")!=null)v=0;if(Environment.GetEnvironmentVariable("JRC_CONST")!=null)v=4.6f;if(tt>=6&&tt<9&&!noCurve)yaw+=.35f*.001f;at+=new Quaternion(0,Mathf.Sin(yaw/2),0,Mathf.Cos(yaw/2))*Vector3.forward*v*.001f;}}
  int k=Mathf.Clamp((int)Math.Round(t*1000),0,floorPath.Count-1);return floorPath[k];}
 static Vector3 FloorPace(double t,Vector3 p){var a=FloorAt(t);var b=FloorAt(t+.001);var r=a.rotation;var l=new Quaternion(-r.x,-r.y,-r.z,r.w)*(p-a.position);var v=(b.position+b.rotation*l-p)/.001f;v.y=0;return v;}
 static Vector3 OwnAt(NativeMotionPrediction p)=>deckMode?Get<Vector3>(p,"local"):p.Position;
 static float crawlTop,crawled,crawledC;static double clientNow,serverNow;static Vector3 riderBase,riderSent;static float riderGap=9;
 // The probe's own script (JumpTrace): standing, walking, running, running back, hops (one buffered), a short sprint.
 static (float a,float b,Vector2 m,bool sprint)[] Moves={(2f,3.8f,new Vector2(0,1),false),(4.6f,5.6f,new Vector2(0,1),true),(7f,7.9f,new Vector2(0,-1),true),(9f,10.9f,new Vector2(0,-1),false),(12.5f,13.2f,new Vector2(0,1),true)};
 static float[] Presses={1f,2.8f,5.1f,7.5f,9.3f,10.0f,10.55f,12.9f,14.5f};
 static In Script(float t){var i=new In();foreach(var m in (rider!=null?RiderMoves:Moves))if(t>=m.a&&t<m.b){i.Keys=m.m;i.Sprint=m.sprint;}foreach(var c in CrouchHeld)if(t>=c.a&&t<c.b)i.Crouch=true;return i;}
 // --crawl cases: when the crouch key is held, and the moves/presses replacing the jump script.
 static (float a,float b)[] CrouchHeld=new (float,float)[0];static string crawl;
 static void CrawlCase(string c){
  var fwd=new Vector2(0,1);
  switch(c){
   // walk up, crouch, crawl in under it; let go of the key under it (and press and let go again: no room, stays down);
   // walk on out of it (up as soon as there is room) and jump in the open.
   case "enter":Moves=new[]{(1f,2.2f,fwd,false),(2.4f,6.2f,fwd,false),(9f,12f,fwd,false)};CrouchHeld=new[]{(2.2f,6.5f),(7f,7.3f),(7.6f,7.9f)};Presses=new[]{13f};break;
   // sprint at it and crouch 1.5 m before it: the slide carries one in under it.
   case "slide":SlabFrom=5.5f;SlabTo=9.5f;Moves=new[]{(1f,2.6f,fwd,true),(2.6f,4.5f,fwd,false)};CrouchHeld=new[]{(2.35f,6f)};Presses=new[]{13f};break;
   // under it, crawling: jumps (the head meets it); out, and a jump right beside its end.
   case "jump":Moves=new[]{(1f,2.2f,fwd,false),(2.4f,5.5f,fwd,false),(9f,11.2f,fwd,false)};CrouchHeld=new[]{(2.2f,6f)};Presses=new[]{6.5f,7.5f,8.4f,12.5f};break;
   default:throw new ArgumentException(c);}}
 // --rider <case> (2.25 c): another rider in the aisle of the moving carriage (the floor at cruise from ~4 s). The world's
 // stand-in meets him where he truly is (scripted, plus what its contact pushed him); the client sees him as the answers
 // bring him (the world's step, delayed and lost like them). --no-riders: the client does not foresee him (before).
 static string rider;static bool noRiders;
 static (float a,float b,Vector2 m,bool sprint)[] RiderMoves=new (float,float,Vector2,bool)[0];
 static Vector3 riderStart;static (float a,float b,Vector2 m,bool sprint)[] RiderScript=new (float,float,Vector2,bool)[0];
 static float[] RiderPresses=new float[0];
 static void RiderCase(string c){
  var fwd=new Vector2(0,1);var back=new Vector2(0,-1);
  switch(c){
   case "standing":riderStart=new Vector3(0,.85f,1.5f);RiderMoves=new[]{(5f,7.5f,fwd,false),(8.5f,9.5f,back,false)};break;
   case "toward":riderStart=new Vector3(0,.85f,3f);RiderMoves=new[]{(5f,7.5f,fwd,false)};RiderScript=new[]{(5f,6.5f,back,false)};break;
   case "same-way":riderStart=new Vector3(0,.85f,.8f);RiderMoves=new[]{(5f,7f,fwd,true)};RiderScript=new[]{(5f,8f,fwd,false)};break;
   case "squeeze":riderStart=new Vector3(.22f,.85f,3f);RiderMoves=new[]{(5f,7.5f,fwd,false)};RiderScript=new[]{(5f,7.5f,back,false)};break;
   case "sprint-into":riderStart=new Vector3(0,.85f,2.5f);RiderMoves=new[]{(5f,6.5f,fwd,true)};break;
   case "jump-onto":riderStart=new Vector3(0,.85f,1.7f);RiderMoves=new[]{(5f,6.5f,fwd,false)};RiderPresses=new[]{5.33f};break;
   case "walked-under":riderStart=new Vector3(0,.85f,-.9f);RiderPresses=new[]{5.2f};RiderScript=new[]{(5.25f,5.7f,fwd,false)};break;
   case "walked-into":riderStart=new Vector3(0,.85f,1.5f);RiderScript=new[]{(5f,7f,back,false)};break;
   case "brush":riderStart=new Vector3(.25f,.85f,1.5f);RiderMoves=new[]{(5f,7f,fwd,false)};break;
   default:throw new ArgumentException(c);}}
 static Vector3 RiderPace(float t){foreach(var m in RiderScript)if(t>=m.a&&t<m.b)return new Vector3(m.m.x,0,m.m.y)*(m.sprint?4.87f:1.98f);return Vector3.zero;}
 class Packet{internal double At;internal uint Seq;internal In Input;internal bool Jump;internal uint First;internal List<(In i,bool jump,int count)> Runs;}
 class Answer{internal double At;internal Vector3 P,V,RiderAt,RiderPace;internal bool Crouch;internal ushort Ack;internal ulong Tick;internal float[] Motor,Deck;}
 // commands.rs, as it is.
 class Queue{internal SortedDictionary<uint,(In i,bool jump)> Pending=new SortedDictionary<uint,(In,bool)>();internal uint? Next;internal (In i,bool jump) Last;internal uint Executed,ExecutedReal;internal bool Real,Carry,Active;internal int Starved,Stalls,Drops,Window,Shallowest;internal uint? NewestLate;internal HashSet<uint> SeenPress=new HashSet<uint>();
  internal void Insert(uint i,(In,bool) c){if(Next.HasValue&&(int)(i-Next.Value)<0){if(c.Item2&&(int)(ExecutedReal-i)<0&&SeenPress.Add(i))Carry=true;return;}Pending[i]=c;}
  void DropFront(){var f=Pending.First();Pending.Remove(f.Key);Carry|=f.Value.jump;Next=f.Key+1;Drops++;}
  internal bool Grow,Shrink;internal int Grown;
  static bool Idle((In i,bool jump) c)=>c.i.Keys==Vector2.zero&&!c.jump&&!c.i.Sprint;
  internal (In i,bool jump) Take(bool rest){
   if(!Next.HasValue&&Pending.Count<2){Real=false;return (Last.i,false);}
   if(Pending.Count>16){while(Pending.Count>3)DropFront();Window=0;}
   if(Window==0)Shallowest=int.MaxValue;Shallowest=Math.Min(Shallowest,Pending.Count);Window++;if(Window>=150){Shrink=Shallowest>=3;Window=0;}
   if(rest&&Shrink&&Pending.Count>0&&Idle(Pending.First().Value)){Shrink=false;DropFront();}
   if(Pending.Count>0){var f=Pending.First();Pending.Remove(f.Key);Next=f.Key+1;Executed=ExecutedReal=f.Key;NewestLate=null;Real=true;Starved=0;var c=f.Value;c.jump|=Carry;Carry=false;Last=c;return c;}
   Real=false;Starved++;Stalls++;Grown++;
   return (Last.i,false);}}
 static int Main(string[] args){
  System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
  bool ticked=args.Contains("--ticked");deckMode=args.Contains("--deck")||args.Contains("--deck-off");deckOff=args.Contains("--deck-off");noCurve=args.Contains("--no-curve");float rtt=Arg(args,"--rtt",0)/1000f;float loss=Arg(args,"--loss",0)/100f;float fps=Arg(args,"--fps",60);int seed=(int)Arg(args,"--seed",1);bool csv=args.Contains("--csv");int ci=Array.IndexOf(args,"--crawl");if(ci>=0){crawl=args[ci+1];slab=!args.Contains("--no-slab");SlabAt=Arg(args,"--gap",.8f);SlabThick=Arg(args,"--thick",.2f);CrawlCase(crawl);}fence=args.Contains("--fence");FenceTop=Arg(args,"--fence-top",1.14f);FenceShift=Arg(args,"--fence-shift",0)/100f;FenceWorldR=Arg(args,"--fence-world-r",.195f);if(fence)Moves[2]=(7f,7.9f,new Vector2(.425f,-.905f),true);int ri=Array.IndexOf(args,"--rider");if(ri>=0){rider=args[ri+1];RiderCase(rider);noRiders=args.Contains("--no-riders");}
  var rng=new System.Random(seed);float J()=>(float)rng.NextDouble()*.010f;
  var start=new Vector3(0,.85f,0);
  NativeMotionPrediction Make(bool t,bool world=false){var p=new NativeMotionPrediction(world?(NativeMotionPrediction.CollisionQuery)FloorW:FloorC){Stock2=true,Ticked=t,Low=crawl!=null&&!args.Contains("--old-crouch")};p.Authoritative(1,start,Vector3.zero,false,0,false,0,null);if(fence)p.Ball=world?(Func<Vector3,float,bool>)((q,r)=>Ball(q,r,FenceShift)):(q,r)=>Ball(q,r,0);return p;}
  var client=Make(ticked);var ideal=Make(ticked);var server=Make(deckMode||args.Contains("--rider"),true);
  if(deckMode){
   // The client's carriage is where it is now (as drawn); the world's where it is at the world's step.
   foreach(var (p,isServer) in new[]{(client,false),(ideal,false),(server,true)}){if(rider!=null)p.Deck=0;
    if(p==client&&deckOff)continue;
    p.Decks=true;p.DeckUnder=_=>0;p.DeckPace=(i,at)=>FloorPace(isServer?serverNow:clientNow,at);
    p.DeckPose=i=>FloorAt(isServer?serverNow:clientNow);p.DeckDrawn=p.DeckPose;}}
  // (the server's body steps whole ticks from the tick's start)
  if(rider!=null&&!deckMode){client.RidersOnGround=server.RidersOnGround=true;}
  if(rider!=null)Presses=RiderPresses;riderBase=riderStart;
  var q=new Queue();In latest=default;bool held=false,latched=false;uint lastSeq=0,acked=0;ulong tick=0;
  var toServer=new List<Packet>();var toClient=new List<Answer>();
  double lastAnswerAt=0;double now=0,serverAt=rng.NextDouble()*.02;float sinceFrame=0;uint seq=0;int jumpPackets=0;double nextInput=0,credit=2,creditAt=0;uint sentCommand=0;
  var rows=new List<string>();var errs=new List<(float t,Vector3 dev,Vector3 corr)>();
  int press=0;var runs=new List<float[]>();
  while(now<16){
   float dt=fps>=50?1f/fps*(1+(float)(rng.NextDouble()-.5)*.1f):(float)(.03+rng.NextDouble()*.09);
   // the world's steps up to the end of this frame
   double frameEnd=now+dt;
   while(serverAt<=frameEnd){
    foreach(var p in toServer.Where(p=>p.At<=serverAt).OrderBy(p=>p.At).ToList()){toServer.Remove(p);if((int)(p.Seq-lastSeq)<=0)continue;lastSeq=p.Seq;latest=p.Input;
     if(p.Runs!=null){q.Active=true;uint i=p.First;foreach(var r in p.Runs)for(int k=0;k<r.count;k++)q.Insert(i++,(r.i,r.jump));}
     else{if(p.Jump&&!held)latched=true;held=p.Jump;}}
    tick++;In use=latest;bool jump=false;
    if(q.Active){bool rest=Get<bool>(server,"grounded")&&Get<NativeStockMotor>(server,"walk").S[8]>0&&server.Velocity.magnitude<.05f;var c=q.Take(rest);use=c.i;jump=c.jump;}else{jump=latched;latched=false;}
    serverNow=serverAt;
    Vector3 riderTrue=default,riderPace=default;
    if(rider!=null){var pushed=Get<System.Collections.Generic.Dictionary<int,Vector3>>(server,"pushedBy");pushed.TryGetValue(2,out var off);riderTrue=riderBase+off;riderPace=RiderPace((float)serverAt);
     server.Riders.Clear();server.Riders.Add(new NativeMotionPrediction.Rider{Id=2,Deck=deckMode?0:-1,At=riderBase,Pace=riderPace,Tick=tick});}
    // (2.25 b) keys relative to the carriage come back to the world's terms with the carriage as the world has it now
    var dir=use.Keys;float yawW=0;var keysV=use.Keys;
    if(use.Deck>0){var f=FloorAt(serverAt).rotation*Vector3.forward;float phi=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;float sp=Mathf.Sin(phi*Mathf.Deg2Rad),cp=Mathf.Cos(phi*Mathf.Deg2Rad);
     dir=new Vector2(use.Keys.x*cp+use.Keys.y*sp,-use.Keys.x*sp+use.Keys.y*cp);yawW=use.Yaw+phi;float sy=Mathf.Sin(yawW*Mathf.Deg2Rad),cy=Mathf.Cos(yawW*Mathf.Deg2Rad);keysV=new Vector2(dir.x*cy-dir.y*sy,dir.x*sy+dir.y*cy);}
    server.Advance((uint)tick,dir,.02f,jump,use.Crouch,use.Sprint,false,0,keysV,yawW);
    acked=lastSeq;
    if(rider!=null){var pushed=Get<System.Collections.Generic.Dictionary<int,Vector3>>(server,"pushedBy");pushed.TryGetValue(2,out var off);riderBase+=riderPace*.02f;var now2=riderBase+off;riderSent=(now2-riderTrue)/.02f;riderTrue=now2;var ls=OwnAt(server);float g=new Vector2(now2.x-ls.x,now2.z-ls.z).magnitude;riderGap=Mathf.Min(riderGap,g);
     if(Environment.GetEnvironmentVariable("JRC_RIDER")!=null&&serverAt>4.9&&serverAt<6.5)Console.WriteLine($"S t={serverAt:F2} A={ls.z*100:F1} vA={OwnAt(server).z:F2} B={now2.z*100:F1},{now2.x*100:F1} vB={riderSent.z*100:F0} gap={g*100:F1} dk={server.Deck} rt={Get<ulong>(server,"riderTick")} tk={tick} ph={Get<float>(server,"phase"):F3}");}
    // the answer: reliable, a lost one comes a round trip later
    double back=rtt/2+J()+(rng.NextDouble()<loss?rtt+.02:0);
    // (reliable and in order: one held back holds back the ones after it)
    lastAnswerAt=Math.Max(lastAnswerAt,serverAt+back);
    var answer=new Answer{At=lastAnswerAt,P=server.Position+Vector3.up*server.WireLift,V=server.Velocity,Crouch=server.Crouched,Ack=(ushort)(acked&0xffff),Tick=tick,Motor=Wire(server,q.Active,q.Executed,q.Real),RiderAt=riderTrue,RiderPace=riderSent};
    if(deckMode){var l=OwnAt(server);var fr=FloorAt(serverAt).rotation;var lv=new Quaternion(-fr.x,-fr.y,-fr.z,fr.w)*server.Velocity;answer.Deck=new[]{0f,l.x,l.y,l.z,lv.x,lv.y,lv.z,Get<float>(server,"deckAir")};answer.V=server.Velocity+FloorPace(serverAt,server.Position);}
    toClient.Add(answer);
    serverAt+=.02;}
   now=frameEnd;clientNow=now;
   // frame start: what has come (185 then 186), then the keys
   foreach(var a in toClient.Where(a=>a.At<=now).OrderBy(a=>a.Tick).ToList()){toClient.Remove(a);client.Authoritative(1,a.P,a.V,a.Crouch,a.Ack,false,a.Tick,null);client.Authoritative(1,a.P,a.V,a.Crouch,a.Ack,false,a.Tick,a.Motor,a.Deck);
    if(rider!=null&&!noRiders){client.Riders.Clear();client.Riders.Add(new NativeMotionPrediction.Rider{Id=2,Deck=deckMode?0:-1,At=a.RiderAt,Pace=a.RiderPace,Tick=a.Tick});}
}
   float t=(float)now;var input=Script(t);bool pressed=press<Presses.Length&&t>=Presses[press];if(pressed){press++;jumpPackets=3;nextInput=0;}
   seq++;var before=client.VisualPosition;
   client.Advance(seq,input.Keys,dt,pressed,input.Crouch,input.Sprint,false,0,input.Keys,0);ideal.Advance(seq,input.Keys,dt,pressed,input.Crouch,input.Sprint,false,0,input.Keys,0);
   if(crawl!=null){crawlTop=Mathf.Max(crawlTop,client.Position.z>SlabFrom-.2f&&client.Position.z<SlabTo+.2f?client.Position.y+(client.Crouched?(client.Low?.2125f:.5f):.85f):0);if(server.Crawling)crawled+=dt;if(client.Crawling)crawledC+=dt;}
   // sent at the end of the frame (NativeCabaretClient.FlushFrame)
   credit=Math.Min(2,credit+(now-creditAt)*50);creditAt=now;bool due=now>=nextInput;var cmds=client.Commands;bool newTick=ticked&&cmds.Count>0&&cmds[cmds.Count-1].Index!=sentCommand;
   if((due||newTick)&&credit>=1){credit-=1;nextInput=due?Math.Max(nextInput+.02,now):now+.02;var pk=new Packet{At=now+rtt/2+J(),Seq=seq,Input=input,Jump=jumpPackets>0};if(jumpPackets>0)jumpPackets--;
    if(ticked&&client.Unacknowledged(out uint first,runs)){pk.First=first;pk.Runs=runs.Select(r=>(new In{Keys=new Vector2(r[0],r[1]),Sprint=((int)r[4]&4)!=0,Crouch=((int)r[4]&2)!=0,Yaw=r[2],Deck=(int)r[4]>>3},((int)r[4]&1)!=0,(int)r[5])).ToList();sentCommand=cmds[cmds.Count-1].Index;}
    if(rng.NextDouble()>=loss)toServer.Add(pk);}
   if(fence&&Environment.GetEnvironmentVariable("JRC_FDUMP")!=null&&t>7.3&&t<8.4)Console.WriteLine($"F t={t:F3} cl={client.Position.x:F3},{client.Position.y:F3},{client.Position.z:F2} cvis={client.VisualPosition.x:F3},{client.VisualPosition.y:F3} id={ideal.Position.x:F3},{ideal.Position.y:F3},{ideal.Position.z:F2} g{(Get<bool>(ideal,"grounded")?1:0)} sv={server.Position.x:F3},{server.Position.y:F3},{server.Position.z:F2} g{(Get<bool>(server,"grounded")?1:0)} svv={server.Velocity.x:F2},{server.Velocity.y:F2}");
   var dw=(Environment.GetEnvironmentVariable("JRC_DUMP")??"0:0").Split(':');if(t>float.Parse(dw[0])&&t<float.Parse(dw[1])){var lc=Get<Vector3>(client,"local");var li=Get<Vector3>(ideal,"local");var ls=OwnAt(server);Console.WriteLine($"D t={t:F3} cl={lc.z:F3},{lc.y:F3} id={li.z:F3},{li.y:F3} sv={ls.z:F3},{ls.y:F3} cd={client.Deck} sd={server.Deck} cv={client.Velocity.z:F2},{client.Velocity.y:F2} iv={ideal.Velocity.z:F2} sv={server.Velocity.z:F2},{server.Velocity.y:F2} cmds={client.Commands.Count} corr={Get<Vector3>(client,"correction").z:F3} vis={client.VisualPosition.z:F3} ivis={ideal.VisualPosition.z:F3}");}
   if(rider!=null&&Environment.GetEnvironmentVariable("JRC_RDUMP")!=null&&t>4.9&&t<7){var cl=Get<Vector3>(client,"local");var pb=Get<System.Collections.Generic.Dictionary<int,Vector3>>(client,"pushedBy");pb.TryGetValue(2,out var po);Console.WriteLine($"C t={t:F3} cl={cl.z*100:F1} sv={OwnAt(server).z*100:F1} corr={Get<Vector3>(client,"correction").z*100:F1} B={(client.Riders.Count>0?client.Riders[0].At.z*100:0):F1} Bp={(client.Riders.Count>0?client.Riders[0].Pace.z*100:0):F0} Bt={(client.Riders.Count>0?client.Riders[0].Tick:0)} push={po.z*100:F1} cv={client.Velocity.z:F2} cmds={client.Commands.Count}");}
   var dev=client.VisualPosition-(deckMode?ideal.VisualPosition:ideal.Position);var corr=deckMode?Get<Vector3>(client,"correction"):client.VisualPosition-client.Position;errs.Add((t,dev,corr));
   if(csv)rows.Add($"{t:F4},{dt:F4},{client.Position.x:F4},{client.Position.y:F4},{client.Position.z:F4},{client.VisualPosition.y:F4},{client.VisualPosition.z:F4},{ideal.Position.y:F4},{ideal.Position.z:F4},{server.Position.y:F4},{server.Position.z:F4},{dev.y:F4},{dev.z:F4}");
  }
  if(crawl!=null){var w=errs.Where(e=>e.t>1).Select(e=>e.corr.magnitude*100).OrderBy(x=>x).ToList();
   Console.WriteLine($"CRAWL {crawl} {(client.Low?"stock body":"2.24 crouch")} gap={SlabAt:F2} rtt={rtt*1000:F0} loss={loss*100:F0} fps={(fps>=50?fps.ToString():"20-ish")}: correction mean {w.Average():F2} cm p95 {w[(int)(w.Count*.95)]:F2} max {w.Last():F1} cm; reached z {server.Position.z:F2} (slab {SlabFrom}-{SlabTo}); top in the slab's span {crawlTop:F3} m; world crawled {crawled:F2} s, client {crawledC:F2} s; ends {(server.Crouched?"crouched":"standing")}");
   return w.Average()>1?1:0;}
  if(rider!=null){var w=errs.Where(e=>e.t>=4.5f&&e.t<10f).Select(e=>e.corr.magnitude*100).OrderBy(x=>x).ToList();var pushedEnd=Get<System.Collections.Generic.Dictionary<int,Vector3>>(server,"pushedBy");pushedEnd.TryGetValue(2,out var offEnd);
   Console.WriteLine($"RIDER {rider} {(noRiders?"before":"after")} rtt={rtt*1000:F0} loss={loss*100:F0} fps={(fps>=50?fps.ToString():"20-ish")}: correction mean {w.Average():F2} cm p95 {w[(int)(w.Count*.95)]:F2} max {w.Last():F1} cm; closest {riderGap*100:F1} cm; rider pushed {offEnd.magnitude*100:F1} cm");return 0;}
  // per jump: worst and mean distance of the picture from the no-network run, vertical and along the run, in cm
  if(deckMode){var all=errs.Where(e=>e.t>1).ToList();foreach(var e in errs.Where(e=>e.t>1).OrderByDescending(e=>e.corr.magnitude).Take(int.Parse(Environment.GetEnvironmentVariable("JRC_TOP")??"0")))Console.WriteLine($"  top t={e.t:F3} corr={e.corr.x*100:F1},{e.corr.y*100:F1},{e.corr.z*100:F1} dev={e.dev.magnitude*100:F1}");
  Console.WriteLine($"DECK {(deckOff?"client without the deck frame":"deck frame")}: picture-vs-local mean {all.Average(e=>e.dev.magnitude)*100:F2} cm max {all.Max(e=>e.dev.magnitude)*100:F1} cm; correction mean {all.Average(e=>e.corr.magnitude)*100:F2} cm max {all.Max(e=>e.corr.magnitude)*100:F1} cm; floor went {FloorAt(16).position.magnitude:F1} m");}
  Console.WriteLine($"mode={(ticked?"ticked":"legacy")} rtt={rtt*1000:F0}ms loss={loss*100:F0}% fps={(fps>=50?fps.ToString():"20-ish")} seed={seed} stalls={q.Stalls} drops={q.Drops} grown={q.Grown}");
  float worstV=0,worstZ=0,worstC=0;double sumV=0,sumZ=0,sumC=0;int n=0;
  string[] names={"standing","walking","running","run back","hop 1","hop 2","hop buf","sprint","stand end"};
  for(int i=0;i<Presses.Length;i++){var w=errs.Where(e=>e.t>=Presses[i]&&e.t<Presses[i]+1f).ToList();if(w.Count==0)continue;float v=w.Max(e=>Mathf.Abs(e.dev.y)),z=w.Max(e=>Mathf.Abs(e.dev.z));worstV=Mathf.Max(worstV,v);worstZ=Mathf.Max(worstZ,z);sumV+=w.Average(e=>Mathf.Abs(e.dev.y));sumZ+=w.Average(e=>Mathf.Abs(e.dev.z));n++;
   worstC=Mathf.Max(worstC,w.Max(e=>e.corr.magnitude));sumC+=w.Average(e=>e.corr.magnitude);
   Console.WriteLine($"  {names[i],-9} picture-vs-local max vertical {v*100,5:F1} cm, along {z*100,5:F1} cm; correction max {w.Max(e=>e.corr.magnitude)*100,5:F1} cm");}
  Console.WriteLine($"RESULT worst_vertical_cm={worstV*100:F1} worst_along_cm={worstZ*100:F1} mean_vertical_cm={sumV/n*100:F2} mean_along_cm={sumZ/n*100:F2} worst_corr_cm={worstC*100:F1} mean_corr_cm={sumC/n*100:F2}");
  if(csv)System.IO.File.WriteAllText(args[Array.IndexOf(args,"--csv")+1],"t,dt,px,py,pz,visy,visz,idealy,idealz,srvy,srvz,devy,devz\n"+string.Join("\n",rows));
  // By the tick the answer is the client's own tick: nothing to correct but a stall now and then (the world here is
  // the client's own body).
  // (the lip is a matter of height: a lost tick's horizontal cost, ~9 cm at 2 % loss, is 2.24's and not this case's)
  if(fence){float vy=0;foreach(var pr in Presses)foreach(var e in errs)if(e.t>=pr&&e.t<pr+1f)vy=Mathf.Max(vy,Mathf.Abs(e.corr.y));
   Console.WriteLine($"FENCE top={FenceTop:F2} world r={FenceWorldR:F3} worst vertical correction {vy*100:F1} cm (all {worstC*100:F1} cm)");if(vy>.012f){Console.WriteLine("FAIL: over 1.2 cm vertically around a jump by the fence");return 1;}}
  if(ticked&&sumC/n>.01){Console.WriteLine("FAIL: a mean correction of "+(sumC/n*100).ToString("F2")+" cm around the jumps");return 1;}
  return 0;}
 static float Arg(string[] a,string k,float d){int i=Array.IndexOf(a,k);return i>=0&&i+1<a.Length?float.Parse(a[i+1],System.Globalization.CultureInfo.InvariantCulture):d;}
}
