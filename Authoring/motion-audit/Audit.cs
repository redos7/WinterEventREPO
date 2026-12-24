// The movement check: the client's own files (Mod/NativeMotionPrediction.cs, Mod/NativeGuestMotion.cs) against the REAL
// server (Server/examples/audit_bridge) over a simulated link: one-way delay, jitter, loss, frame time, hitches.
// Up: unreliable, one packet a new tick at most, credit as FlushFrame. Down: the own answer reliable and in order (a lost
// one comes a round trip and a half later), motion for observers unreliable. See README.md.
using System;using System.Collections.Generic;using System.Diagnostics;using System.Globalization;using System.IO;using System.Linq;using System.Text.Json;using UnityEngine;using StarlightCabaret;
static class Audit{
 const float Radius=.19f;static Estate estate;
 static float Arg(string[] a,string k,float d){int i=Array.IndexOf(a,k);return i>=0?float.Parse(a[i+1],CultureInfo.InvariantCulture):d;}
 static string Text(string[] a,string k,string d){int i=Array.IndexOf(a,k);return i>=0?a[i+1]:d;}
 static string F(float v)=>v.ToString("0.####",CultureInfo.InvariantCulture);
 struct In{public Vector2 K;public bool Sprint,Crouch;public float Yaw;}
 // One leg of a course: walk on a heading (degrees, 0 = +z) for a time, or stand (Heading NaN).
 struct Leg{public float Time,Heading;public bool Sprint,Crouch;public float Jump;}
 static Leg Go(float time,float heading,bool sprint=true,float jump=-1,bool crouch=false)=>new Leg{Time=time,Heading=heading,Sprint=sprint,Jump=jump,Crouch=crouch};
 static Leg Rest(float time,float jump=-1)=>new Leg{Time=time,Heading=float.NaN,Jump=jump};
 // Where each course starts (the estate's own coordinates) and what is done there.
 static readonly Dictionary<string,(Vector3 at,Leg[] legs)> Courses=new Dictionary<string,(Vector3,Leg[])>{
  {"jumps",(new Vector3(0,40.3f,-18),Jumps())},
  {"ramp-up",(new Vector3(-5.7f,.6f,-36.4f),new[]{Rest(1),Go(1.15f,180),Rest(1.2f)})},
  {"roof-down",(new Vector3(-5.7f,2.6f,-41.8f),new[]{Rest(1),Go(1.05f,0),Rest(1.2f)})},
  {"roof-up-down",(new Vector3(-5.7f,.6f,-36.4f),new[]{Rest(1),Go(1.05f,180),Rest(1.4f),Go(1,0),Rest(1),Go(1.05f,180),Go(1,0),Rest(1)})},
  {"ramp-down",(new Vector3(-6,3,-43.5f),new[]{Rest(1),Go(1.9f,0),Rest(1.2f)})},
  {"ramp-walk-up",(new Vector3(-5.7f,.6f,-36.4f),new[]{Rest(1),Go(3,180,false),Rest(1)})},
  {"ramp-walk-down",(new Vector3(-6,3,-42.5f),new[]{Rest(1),Go(3,0,false),Rest(1)})},
  {"ramp-crouch-down",(new Vector3(-6,3,-42.5f),new[]{Rest(1),Go(4,0,false,-1,true),Rest(1)})},
  {"ramp-slide-down",(new Vector3(-6,3,-43.5f),new[]{Rest(1),Go(.8f,0),Go(1.5f,0,false,-1,true),Rest(1)})},
  {"ramp-jump-down",(new Vector3(-6,3,-43.5f),new[]{Rest(1),Go(2,0,true,.5f),Rest(1.2f)})},
  {"ramp-jump-up",(new Vector3(-5.7f,.6f,-36.4f),new[]{Rest(1),Go(1.2f,180,true,.5f),Rest(1.2f)})},
  {"ramp-turn",(new Vector3(-6,3,-43.5f),new[]{Rest(1),Go(.9f,0),Go(.7f,180),Go(.7f,0),Go(.6f,180),Go(.8f,0),Rest(1)})},
  {"bank",(new Vector3(-15.6f,.4f,-64.6f),new[]{Rest(1),Go(2,45,false),Rest(.6f),Go(2,225,false),Rest(1)})},
  {"bank-run",(new Vector3(-15.6f,.4f,-64.6f),new[]{Rest(1),Go(1.2f,45),Rest(.6f),Go(1.2f,225),Rest(1)})},
  {"roof-stairs-up",(new Vector3(9.6f,.5f,-45.5f),new[]{Rest(1),Go(2.6f,0),Rest(1)})},
  // The stage's three steps of 15 cm; the express yard's fence (1.14 m): along it, over it, slantwise into it with a jump.
  {"steps",(new Vector3(0,.1f,0),new[]{Rest(1),Go(1.2f,0),Rest(.6f),Go(1.2f,180),Rest(.6f),Go(2.4f,0,false),Rest(.5f),Go(2.4f,180,false),Rest(1)})},
  {"steps-jump",(new Vector3(0,.1f,0),new[]{Rest(1),Go(1.2f,0,true,.45f),Rest(.8f),Go(1.2f,180,true,.3f),Rest(1)})},
  {"fence",(new Vector3(32.6f,.3f,-40),new[]{Rest(1),Go(1.5f,20),Go(1,5,true,.4f),Rest(1),Go(1.2f,90,true,.2f),Rest(1),Go(1.2f,270,true,.3f),Rest(1)})},
  {"roof-stairs-down",(new Vector3(9.6f,4.5f,-34.6f),new[]{Rest(1),Go(2.6f,180),Rest(1)})},
 };
 // Twenty jumps on level ground: standing, walking, running, a turn in the air, and pressed again just before landing.
 static Leg[] Jumps(){var l=new List<Leg>{Rest(1)};for(int k=0;k<5;k++){l.Add(Rest(1.3f,.2f));l.Add(Go(1.6f,k*72,false,.5f));l.Add(Go(1.5f,k*72,true,.5f));l.Add(Go(.9f,k*72,true,.6f));l.Add(Go(.7f,k*72+70));l.Add(Go(.62f,k*72+180,true,.05f));l.Add(Go(.9f,k*72+180,true,.02f));l.Add(Rest(.6f));}return l.ToArray();}
 static In Along(Leg[] legs,float t,float dt,out bool press){press=false;foreach(var l in legs){if(t<l.Time){press=l.Jump>=0&&t>=l.Jump&&t-dt<l.Jump;var i=new In{Crouch=l.Crouch};if(!float.IsNaN(l.Heading)){i.K=new Vector2(0,1);i.Yaw=l.Heading;i.Sprint=l.Sprint;}return i;}t-=l.Time;}return new In();}
 static Leg[] Wander(int seed){var r=new System.Random(seed*7919+13);var l=new List<Leg>{Rest(1)};float yaw=r.Next(360),sum=1;while(sum<29){float d=.3f+(float)r.NextDouble()*1.7f;double k=r.NextDouble();yaw+=(float)(r.NextDouble()-.5)*200;
   l.Add(k<.1?Rest(d,r.NextDouble()<.4?.1f:-1):Go(d,yaw,k<.7,r.NextDouble()<.25?(float)r.NextDouble()*d*.8f:-1,k>.88));sum+=d;}l.Add(Rest(1));return l.ToArray();}
 // Bare ground, 30 s: walk, sprint, stop, square turns, mouse sweeps while running, jumps, slide, crouch walk, taps.
 static In Script(float t,out bool press,float dt){var i=new In();press=false;var f=new Vector2(0,1);
  void Press(float at,ref bool p){if(t>=at&&t-dt<at)p=true;}
  if(t>1&&t<3)i.K=f;
  if(t>=3&&t<5){i.K=f;i.Sprint=true;}
  if(t>=6&&t<9){i.K=f;i.Sprint=true;i.Yaw=Mathf.Floor((t-6)/.5f)*90;}
  if(t>=9.5f&&t<13){i.K=f;i.Sprint=true;i.Yaw=Mathf.Sin((t-9.5f)*4)*80;}
  if(t>=13.5f&&t<17)i.K=new Vector2(((int)(t/.35f)&1)==0?1:-1,0);
  if(t>=17.5f&&t<22){i.K=f;i.Yaw=180;i.Sprint=t>19.5f;}
  foreach(var p in new[]{17.9f,18.8f,20f,20.9f,21.65f,23f})Press(p,ref press);
  if(t>=24&&t<25.2f){i.K=f;i.Sprint=true;}if(t>=25.2f&&t<27){i.K=f;i.Crouch=true;}
  if(t>=27.5f&&t<30&&((int)(t/.2f)&1)==0)i.K=f;
  return i;}
 class Up{public double At;public string Json;}
 class Down{public double At;public ulong Tick;public JsonElement Row;}
 /// How another player is drawn: the mod's own class, with NativeGuestView's fade of a new word's step.
 class Guest{
  readonly NativeGuestMotion motion=new NativeGuestMotion{Frame=_=>Quaternion.identity,TickHz=50};Vector3 offset;bool afoot;float airFor;internal Vector3 Shown;internal bool Jumping,Air;internal int Casts;
  internal Guest(Func<ulong,float> age){motion.Age=age;motion.Ground=(int deck,Vector3 from,Vector3 up,float length,out float distance,out Vector3 normal)=>{Casts++;return estate.Ray(from,-up,length,out distance,out normal);};}
  internal void Word(Vector3 at,Vector3 speed,ulong tick){var was=afoot?motion.Now():(Vector3?)null;if(motion.Word(-1,at,speed,tick)&&was is Vector3 w)offset+=w-motion.Now();afoot=true;}
  internal void Draw(float dt){offset*=Mathf.Exp(-dt/.06f);Shown=motion.Now()+offset;Air=motion.Air;airFor=Air?airFor+dt:0;Jumping=Air&&(motion.Leapt||airFor>.25f);}
 }
 /// The same as shipped up to 2.34.33, for the comparison: in the air is any vertical speed over 1.2 m/s.
 class OldGuest{
  const float MostAhead=.2f,Behind=.02f,Fade=.06f,AirGravity=9.81f+30f/2;Vector3 sent,speed,offset;ulong sentTick;float brakeRate,ground=float.NaN;bool afoot;readonly Func<ulong,float> Age;internal Vector3 Shown;internal bool Jumping;
  internal OldGuest(Func<ulong,float> age){Age=age;}
  internal void Word(Vector3 at,Vector3 v,ulong tick){if(afoot&&tick==sentTick)return;var was=afoot?Ahead():(Vector3?)null;float before=new Vector2(speed.x,speed.z).magnitude,pace=new Vector2(v.x,v.z).magnitude,rate=(pace-before)/Mathf.Max(1,tick-sentTick)*50;
   brakeRate=afoot&&tick>sentTick&&before-pace>=.6f&&rate<-2?rate:afoot&&brakeRate<0&&pace<before?brakeRate:0;sent=at;speed=v;sentTick=tick;Jumping=Mathf.Abs(v.y)>1.2f;if(!Jumping)ground=at.y;if(was is Vector3 w)offset+=w-Ahead();afoot=true;}
  Vector3 Ahead(){float t=Mathf.Min(Age(sentTick)-Behind,MostAhead),up=Mathf.Max(t,0),y=sent.y+speed.y*up-(Mathf.Abs(speed.y)>1.2f?AirGravity*up*up/2:0);var flat=new Vector2(speed.x,speed.z);float pace=flat.magnitude,run=pace*t,b=brakeRate;
   if(b<0&&pace>.05f&&t>0)run=t<pace/-b?pace*t+b*t*t/2:pace*pace/(-2*b);var way=pace>.05f?flat/pace:Vector2.zero;return new Vector3(sent.x+way.x*run,Mathf.Max(y,float.IsNaN(ground)?sent.y:Mathf.Min(sent.y,ground)),sent.z+way.y*run);}
  internal void Draw(float dt){offset*=Mathf.Exp(-dt/Fade);Shown=Ahead()+offset;}
 }
 static Vector3 V(JsonElement e)=>new Vector3(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
 static float P(List<float> l,double q){var o=l.OrderBy(x=>x).ToList();return o.Count==0?0:o[(int)Math.Min(o.Count-1,o.Count*q)];}
 static int Main(string[] a){CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
  // audit <bridge> <cabaret.json> [--course name | --wander seed | --edge heading] [--rtt ms --loss % --jitter ms --fps n --hitch ms --seed n] [--csv file] [--limit cm] [--observer-limit cm]
  string course=Text(a,"--course","flat");int wander=(int)Arg(a,"--wander",0);float edge=Arg(a,"--edge",-1);bool walk=Array.IndexOf(a,"--walk")>=0;
  float rtt=Arg(a,"--rtt",0)/1000,loss=Arg(a,"--loss",0)/100,jit=Arg(a,"--jitter",5)/1000,fps=Arg(a,"--fps",60),hitch=Arg(a,"--hitch",0)/1000;int seed=(int)Arg(a,"--seed",1);var rng=new System.Random(seed);
  Leg[] legs=null;Vector3 begin=new Vector3(0,40.3f,-18);
  // A bare platform 40 m up (audit_bridge has the same one): nothing on it but its floor.
  estate=new Estate(a[1],(new Vector3(0,39.5f,-18),new Vector3(110,1,130)));
  if(wander>0){legs=Wander(wander);var r=new System.Random(wander*31+7);var b=estate.Bounds;
   for(int tries=0;;tries++){if(tries>400)return 3;float x=b[0]+3+(float)r.NextDouble()*(b[2]-b[0]-6),z=b[1]+3+(float)r.NextDouble()*(b[3]-b[1]-6);if(Mathf.Abs(x)<9&&z>-9)continue;var from=estate.Origin+new Vector3(x,9,z);if(estate.Ray(from,Vector3.down,12,out float down,out var n)&&n.y>.8f){var foot=from+Vector3.down*down;if(!estate.Ball(foot+Vector3.up*.5f,.3f)&&!estate.Ball(foot+Vector3.up*1.4f,.3f)){begin=foot+Vector3.up*.05f-estate.Origin;break;}}}}
  else if(edge>=0){course="edge "+edge;var b=estate.Bounds;begin=new Vector3(edge==90?b[2]-6:edge==270?b[0]+6:0,40.3f,edge==0?b[3]-6:edge==180?b[1]+6:-18);legs=new[]{Rest(1),Go(4,edge,!walk),Rest(1.5f)};}
  else if(course!="flat"){if(!Courses.TryGetValue(course,out var c)){Console.WriteLine("courses: flat "+string.Join(" ",Courses.Keys));return 2;}begin=c.at;legs=c.legs;}
  float length=legs==null?31:legs.Sum(l=>l.Time);
  var psi=new ProcessStartInfo(a[0],F(begin.x)+" "+F(begin.y)+" "+F(begin.z)){RedirectStandardInput=true,RedirectStandardOutput=true};using var world=Process.Start(psi);
  JsonElement Step(){world.StandardInput.WriteLine("S");world.StandardInput.Flush();string line;do line=world.StandardOutput.ReadLine();while(line!=null&&!line.StartsWith("{"));return JsonDocument.Parse(line??throw new Exception("the server is gone")).RootElement;}
  double Delay()=>rtt/2+rng.NextDouble()*jit;bool Lost()=>rng.NextDouble()<loss;
  var first=Step().GetProperty("players")[0];var start=V(first.GetProperty("position"));
  bool Query(Vector3 c,float half,Vector3 d,out RaycastHit hit)=>estate.Cast(c,half,d,Radius,.015f,out hit);
  NativeMotionPrediction Make(){var p=new NativeMotionPrediction(Query){Stock2=true,Ticked=true,Low=true,CrawlHop=true,Ball=(c,r)=>estate.Ball(c,r)};var b=estate.Bounds;p.FlightMin=estate.Origin+new Vector3(b[0]+.3f,.9f,b[1]+.3f);p.FlightMax=estate.Origin+new Vector3(b[2]-.3f,65,b[3]-.3f);p.Authoritative(1,start,Vector3.zero,false,0,false);return p;}
  bool light=Environment.GetEnvironmentVariable("AUDIT_FINERY")=="3";var client=Make();double now=0,serverAt=rng.NextDouble()*.02,ownLast=0,credit=2,creditAt=0,nextInput=0;uint seq=0,sent=0;int jumpPackets=0;var ring=new uint[4];int ringAt=0;var runs=new List<float[]>();
  double clock=0,clockAt=0;bool clocked=false;ulong lastTick=0,shownTick=0;Func<ulong,float> age=tick=>!clocked?0:(float)Math.Max(0,now-(clock+(now-clockAt)*.003)-tick/50.0)+Mathf.Clamp(rtt/2,0,.1f);
  var guest=new Guest(age);var old=new OldGuest(age);
  var ups=new List<Up>();var owns=new List<Down>();var moves=new List<Down>();var truth=new List<(double t,Vector3 p,Vector3 v,bool g,bool low)>();
  var corr=new List<float>();var corrUp=new List<float>();var steps=new List<float>();var csv=new List<string>();var seen=new List<(Vector3 e,bool jump,Vector3 oe,bool oldJump,bool ground,float over)>();
  double nextHitch=5;float beyond=0;
  while(now<length){float dt=1f/fps*(1+(float)(rng.NextDouble()-.5)*.1f);if(hitch>0&&now>nextHitch){dt+=hitch;nextHitch+=5;}
   now+=dt;
   while(serverAt<=now){foreach(var p in ups.Where(p=>p.At<=serverAt).OrderBy(p=>p.At).ToList()){ups.Remove(p);world.StandardInput.WriteLine("I 1 "+p.Json);}
    var s=Step();var r=s.GetProperty("players")[0];ulong tick=s.GetProperty("tick").GetUInt64();truth.Add((serverAt,V(r.GetProperty("position")),V(r.GetProperty("velocity")),r.GetProperty("motor")[18].GetSingle()>0,r.GetProperty("crouched").GetBoolean()));
    double at=serverAt+Delay();if(Lost())at+=rtt*1.5+.03;ownLast=Math.Max(ownLast,at);owns.Add(new Down{At=ownLast,Tick=tick,Row=r});if(!Lost())moves.Add(new Down{At=serverAt+Delay(),Tick=tick,Row=r});serverAt+=.02;}
   foreach(var d in owns.Where(d=>d.At<=now).ToList()){owns.Remove(d);var r=d.Row;var before=client.Position;var motor=r.GetProperty("motor").EnumerateArray().Select(x=>x.GetSingle()).ToArray();float[] step=null;if(motor.Length==NativeMotionPrediction.Wire+4){step=new[]{motor[motor.Length-2],motor[motor.Length-1]};motor=motor.Take(motor.Length-2).ToArray();}
    client.Authoritative(1,V(r.GetProperty("position")),V(r.GetProperty("velocity")),r.GetProperty("crouched").GetBoolean(),0,false,d.Tick,motor,null,r.GetProperty("launch").ValueKind!=JsonValueKind.False,null,step);
    steps.Add((client.Position-before).magnitude*100);}
   foreach(var d in moves.Where(d=>d.At<=now).OrderBy(d=>d.At).ToList()){moves.Remove(d);if(d.Tick<lastTick)continue;lastTick=d.Tick;double fresh_=now-d.Tick/50.0,crept=clock+(now-clockAt)*.003;clock=!clocked||fresh_<crept?fresh_:crept;clockAt=now;clocked=true;
    // As the wire has it: a centimetre, a quarter of a metre a second; the feet as NativeCabaretClient.Sole finds them.
    var q=V(d.Row.GetProperty("position"));var v=V(d.Row.GetProperty("velocity"));q=new Vector3(Mathf.Round(q.x*100)/100,Mathf.Round(q.y*100)/100-(d.Row.GetProperty("crouched").GetBoolean()?.5f:.85f),Mathf.Round(q.z*100)/100);v=new Vector3(Mathf.Round(v.x*4)/4,Mathf.Round(v.y*4)/4,Mathf.Round(v.z*4)/4);guest.Word(q,v,d.Tick);old.Word(q,v,d.Tick);shownTick=d.Tick;}
   bool press;var i=legs!=null?Along(legs,(float)now,dt,out press):Script((float)now,out press,dt);if(press){jumpPackets=3;nextInput=0;}
   float sn=Mathf.Sin(i.Yaw*Mathf.Deg2Rad),cs=Mathf.Cos(i.Yaw*Mathf.Deg2Rad);var dir=new Vector2(i.K.x*cs+i.K.y*sn,-i.K.x*sn+i.K.y*cs);seq++;
   client.Advance(seq,dir,dt,press,i.Crouch,i.Sprint,false,0,i.K,i.Yaw);
   credit=Math.Min(2,credit+(now-creditAt)*50);creditAt=now;bool due=now>=nextInput;var c=client.Commands;bool fresh=c.Count>0&&c[c.Count-1].Index!=sent;
   if((due||fresh)&&credit>=1){credit-=1;nextInput=due?Math.Max(nextInput+.02,now):now+.02;int most=c.Count==0?10:(int)Math.Max(10,Math.Min(48,(long)c[c.Count-1].Index-ring[ringAt%4]));
    string cmds="";if(client.Unacknowledged(out uint from,runs,most)){cmds=",\"cmds\":{\"first\":"+from+",\"runs\":["+string.Join(",",runs.Select(r=>"["+string.Join(",",r.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)))+"]"))+"]}";sent=c[c.Count-1].Index;ring[ringAt++%4]=sent;}
    if(!Lost())ups.Add(new Up{At=now+Delay(),Json="{\"seq\":"+seq+",\"direction\":["+F(dir.x*.9999f)+","+F(dir.y*.9999f)+"],\"yaw\":"+F(i.Yaw)+",\"jump\":"+(jumpPackets>0?"true":"false")+",\"crouch\":"+(i.Crouch?"true":"false")+",\"sprint\":"+(i.Sprint?"true":"false")+",\"crawl\":true"+(light?",\"light\":true":"")+cmds+"}"});if(jumpPackets>0)jumpPackets--;}
   var cv=client.VisualPosition-client.Position;corr.Add(cv.magnitude*100);corrUp.Add(cv.y*100);var vis=client.VisualPosition;
   beyond=Mathf.Max(beyond,Mathf.Max(Mathf.Max(client.FlightMin.x-vis.x,vis.x-client.FlightMax.x),Mathf.Max(client.FlightMin.z-vis.z,vis.z-client.FlightMax.z)));
   if(shownTick>0&&truth.Count>1){guest.Draw(dt);old.Draw(dt);
    // Where the world has him at this very moment: between its last step and (carried on by its speed) the next.
    var tr=truth[truth.Count-1];float into=Mathf.Clamp((float)(now-tr.t),0,.02f);var real=tr.p+tr.v*into-Vector3.up*(tr.low?.5f:.85f);float over=estate.Ray(guest.Shown+Vector3.up*.35f,Vector3.down,4,out float down,out _)?down-.35f:float.NaN;
    seen.Add((guest.Shown-real,guest.Jumping,old.Shown-real,old.Jumping,tr.g,over));
    if(Array.IndexOf(a,"--csv")>=0)csv.Add(FormattableString.Invariant($"{now:F4},{dt:F4},{client.Position.x:F4},{client.Position.y:F4},{client.Position.z:F4},{vis.x:F4},{vis.y:F4},{vis.z:F4},{tr.p.x:F4},{tr.p.y:F4},{tr.p.z:F4},{tr.v.y:F3},{(tr.g?1:0)},{guest.Shown.x:F4},{guest.Shown.y:F4},{guest.Shown.z:F4},{(guest.Jumping?1:0)},{old.Shown.x:F4},{old.Shown.y:F4},{old.Shown.z:F4},{(old.Jumping?1:0)},{real.y:F4}"));}}
  world.StandardInput.Close();
  double min=now/60;string Seen(Func<(Vector3 e,bool jump,Vector3 oe,bool oldJump,bool ground,float over),(Vector3 e,bool jump)> pick){var e=seen.Select(pick).ToList();var up=e.Select(x=>x.e.y*100).ToList();var g=seen.Zip(e,(s,x)=>(s.ground,x.jump)).ToList();
   return $"height off mean {up.Average():F1} |mean| {up.Average(x=>Mathf.Abs(x)):F1} min {up.Min():F1} max {up.Max():F1}; along p95 {P(e.Select(x=>new Vector2(x.e.x,x.e.z).magnitude*100).ToList(),.95):F1}; jump pose on the ground {100.0*g.Count(x=>x.ground&&x.jump)/Math.Max(1,g.Count(x=>x.ground)):F1}%, off it {100.0*g.Count(x=>!x.ground&&x.jump)/Math.Max(1,g.Count(x=>!x.ground)):F0}%";}
  Console.WriteLine($"{(wander>0?"wander "+wander:course)} rtt={rtt*1000:F0} loss={loss*100:F0} fps={fps:F0} hitch={hitch*1000:F0} seed={seed} | own: correction mean {corr.Average():F2} p95 {P(corr,.95):F1} max {corr.Max():F1} up mean {corrUp.Average():F2} max {corrUp.Max(x=>Mathf.Abs(x)):F1}; answers >5cm {steps.Count(s=>s>5)/min:F0}/min biggest {steps.Max():F1}; past the edge {Mathf.Max(0,beyond)*100:F0} cm | other: {Seen(s=>(s.e,s.jump))}; rays a frame {guest.Casts/(double)Math.Max(1,seen.Count):F1} | other before: {Seen(s=>(s.oe,s.oldJump))}");
  string file=Text(a,"--csv",null);if(file!=null)File.WriteAllText(file,"t,dt,px,py,pz,vx,vy,vz,wx,wy,wz,wvy,ground,gx,gy,gz,gjump,ox,oy,oz,ojump,feet\n"+string.Join("\n",csv));
  float limit=Arg(a,"--limit",0),observer=Arg(a,"--observer-limit",0);bool bad=limit>0&&(corr.Max()>limit||beyond*100>limit)||observer>0&&seen.Average(s=>Mathf.Abs(s.e.y))*100>observer;
  if(bad)Console.WriteLine("FAIL: over the limit");return bad?1:0;}
}
