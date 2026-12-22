// The estate's still geometry as the engine's queries see it: boxes and triangle meshes of Server/data/cabaret.json.
// Capsule sweeps by conservative advancement; one that starts in contact answers distance 0 against its way, as Unity's.
// Faces are one-sided, as PhysX has them.
using System;using System.Collections.Generic;using System.IO;using System.Text.Json;using UnityEngine;
sealed class Estate{
 struct Tri{public Vector3 A,B,C,N;}
 readonly List<Tri> tris=new List<Tri>();readonly Dictionary<long,List<int>> grid=new Dictionary<long,List<int>>();int[] mark;int stamp;const float Cell=1f;
 readonly List<int> near=new List<int>();
 static long Key(int x,int z)=>((long)x<<32)^(uint)z;static int At(float v)=>(int)Math.Floor(v/Cell);
 static Vector3 V(JsonElement e)=>new Vector3(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
 internal readonly Vector3 Origin;internal readonly float[] Bounds=new float[4];
 internal Estate(string path,params (Vector3 centre,Vector3 size)[] extra){
  using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var m=doc.RootElement;Origin=V(m.GetProperty("origin"));for(int i=0;i<4;i++)Bounds[i]=m.GetProperty("bounds")[i].GetSingle();
  foreach(var c in m.GetProperty("colliders").EnumerateArray())Box(Origin+V(c.GetProperty("center")),V(c.GetProperty("size")),c.TryGetProperty("yaw",out var y)?y.GetSingle():0);
  foreach(var (c,s) in extra)Box(Origin+c,s,0);
  foreach(var g in m.GetProperty("meshes").EnumerateArray()){var v=new List<Vector3>();foreach(var p in g.GetProperty("vertices").EnumerateArray())v.Add(Origin+V(p));
   foreach(var t in g.GetProperty("triangles").EnumerateArray())Add(v[t[0].GetInt32()],v[t[1].GetInt32()],v[t[2].GetInt32()]);}
  mark=new int[tris.Count];}
 void Add(Vector3 a,Vector3 b,Vector3 c){var n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<1e-14f)return;int i=tris.Count;tris.Add(new Tri{A=a,B=b,C=c,N=n.normalized});
  for(int x=At(Math.Min(a.x,Math.Min(b.x,c.x)));x<=At(Math.Max(a.x,Math.Max(b.x,c.x)));x++)for(int z=At(Math.Min(a.z,Math.Min(b.z,c.z)));z<=At(Math.Max(a.z,Math.Max(b.z,c.z)));z++){if(!grid.TryGetValue(Key(x,z),out var l))grid[Key(x,z)]=l=new List<int>();l.Add(i);}}
 void Box(Vector3 c,Vector3 s,float yaw){float r=yaw*Mathf.Deg2Rad,sn=Mathf.Sin(r),cs=Mathf.Cos(r);Vector3 P(int x,int y,int z){var p=new Vector3(x*s.x/2,y*s.y/2,z*s.z/2);return c+new Vector3(p.x*cs+p.z*sn,p.y,-p.x*sn+p.z*cs);}
  void Q(Vector3 a,Vector3 b,Vector3 d,Vector3 e){if(Vector3.Dot(Vector3.Cross(b-a,d-a),a-c)<0){var t=b;b=e;e=t;}Add(a,b,d);Add(a,d,e);}
  foreach(int k in new[]{-1,1}){Q(P(k,-1,-1),P(k,1,-1),P(k,1,1),P(k,-1,1));Q(P(-1,k,-1),P(1,k,-1),P(1,k,1),P(-1,k,1));Q(P(-1,-1,k),P(1,-1,k),P(1,1,k),P(-1,1,k));}}
 void Near(Vector3 a,Vector3 b,float pad){near.Clear();stamp++;float lo=Math.Min(a.y,b.y)-pad,hi=Math.Max(a.y,b.y)+pad;
  for(int x=At(Math.Min(a.x,b.x)-pad);x<=At(Math.Max(a.x,b.x)+pad);x++)for(int z=At(Math.Min(a.z,b.z)-pad);z<=At(Math.Max(a.z,b.z)+pad);z++)if(grid.TryGetValue(Key(x,z),out var l))foreach(int i in l)if(mark[i]!=stamp){mark[i]=stamp;var t=tris[i];if(Math.Max(t.A.y,Math.Max(t.B.y,t.C.y))>=lo&&Math.Min(t.A.y,Math.Min(t.B.y,t.C.y))<=hi)near.Add(i);}}
 static Vector3 OnTri(Vector3 p,in Tri t){Vector3 ab=t.B-t.A,ac=t.C-t.A,ap=p-t.A;float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);if(d1<=0&&d2<=0)return t.A;var bp=p-t.B;float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);if(d3>=0&&d4<=d3)return t.B;
  float vc=d1*d4-d3*d2;if(vc<=0&&d1>=0&&d3<=0)return t.A+ab*(d1/(d1-d3));var cp=p-t.C;float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);if(d6>=0&&d5<=d6)return t.C;float vb=d5*d2-d1*d6;if(vb<=0&&d2>=0&&d6<=0)return t.A+ac*(d2/(d2-d6));
  float va=d3*d6-d5*d4;if(va<=0&&d4-d3>=0&&d5-d6>=0)return t.B+(t.C-t.B)*((d4-d3)/(d4-d3+(d5-d6)));float k=1/(va+vb+vc);return t.A+ab*(vb*k)+ac*(vc*k);}
 static void Segs(Vector3 p,Vector3 q,Vector3 a,Vector3 b,out Vector3 x,out Vector3 y){Vector3 d1=q-p,d2=b-a,r=p-a;float A=Vector3.Dot(d1,d1),E=Vector3.Dot(d2,d2),f=Vector3.Dot(d2,r),s,t;
  if(A<1e-12f){s=0;t=E<1e-12f?0:Mathf.Clamp01(f/E);}else{float c=Vector3.Dot(d1,r);if(E<1e-12f){t=0;s=Mathf.Clamp01(-c/A);}else{float B=Vector3.Dot(d1,d2),den=A*E-B*B;s=den>1e-9f?Mathf.Clamp01((B*f-c*E)/den):0;t=(B*s+f)/E;if(t<0){t=0;s=Mathf.Clamp01(-c/A);}else if(t>1){t=1;s=Mathf.Clamp01((B-c)/A);}}}x=p+d1*s;y=a+d2*t;}
 // Shortest way from a triangle to the segment p-q.
 static float Gap(Vector3 p,Vector3 q,in Tri t,out Vector3 from){float best=float.MaxValue;Vector3 way=default;void Try(Vector3 x,Vector3 y){float d=(x-y).sqrMagnitude;if(d<best){best=d;way=x-y;}}
  float hp=Vector3.Dot(p-t.A,t.N),hq=Vector3.Dot(q-t.A,t.N);if(hp*hq<0){var x=p+(q-p)*(hp/(hp-hq));if((OnTri(x,t)-x).sqrMagnitude<1e-10f){from=t.N;return 0;}}
  Try(p,OnTri(p,t));Try(q,OnTri(q,t));if((p-q).sqrMagnitude>1e-10f){Segs(p,q,t.A,t.B,out var a,out var b);Try(a,b);Segs(p,q,t.B,t.C,out a,out b);Try(a,b);Segs(p,q,t.C,t.A,out a,out b);Try(a,b);}
  from=way;return Mathf.Sqrt(best);}
 internal bool Cast(Vector3 c,float half,Vector3 delta,float radius,float slack,out RaycastHit hit){
  hit=default;float length=delta.magnitude;if(length<1e-6f)return false;var dir=delta/length;length+=slack;var h=Vector3.up*half;Near(c,c+dir*length,half+radius+.01f);float best=float.MaxValue;Vector3 normal=default;
  foreach(int i in near){var t=tris[i];if(Vector3.Dot(t.N,dir)>=0)continue;float go=0;Vector3 way=default;bool met=false;
   for(int k=0;k<48;k++){var at=c+dir*go;float gap=Gap(at+h,at-h,t,out way)-radius;if(gap<=.00005f){met=true;break;}
    // How fast the gap can close: along the way between them for a convex pair, never faster than the sweep itself.
    go+=gap;if(go>length||go>=best)break;}
   if(!met||go>length||go>=best)continue;
   if(go==0){if(Vector3.Dot(c-t.A,t.N)<0&&Vector3.Dot(way,t.N)<0)continue;best=0;normal=-dir;continue;}
   var n=way.sqrMagnitude>1e-10f?way.normalized:t.N;if(Vector3.Dot(n,dir)>=-1e-4f)continue;best=go;normal=n;}
  if(best==float.MaxValue)return false;hit.distance=best;hit.normal=normal;return true;}
 internal bool Ball(Vector3 c,float radius){Near(c,c,radius);foreach(int i in near)if(Gap(c,c,tris[i],out _)<=radius)return true;return false;}
 internal bool Ray(Vector3 from,Vector3 dir,float length,out float distance,out Vector3 normal){distance=float.MaxValue;normal=Vector3.up;Near(from,from+dir*length,.01f);
  foreach(int i in near){var t=tris[i];float d=Vector3.Dot(dir,t.N);if(d>=-1e-6f)continue;float at=Vector3.Dot(t.A-from,t.N)/d;if(at<0||at>length||at>=distance)continue;var p=from+dir*at;if((OnTri(p,t)-p).sqrMagnitude>1e-8f)continue;distance=at;normal=t.N;}
  return distance<float.MaxValue;}
}
