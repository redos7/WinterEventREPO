using UnityEngine;
// Engine calls and venue classes the prediction names; open ground outside every special place.
static class Q{internal static Quaternion Inverse(Quaternion q)=>new Quaternion(-q.x,-q.y,-q.z,q.w);}
namespace StarlightCabaret{
 static class NativeProps{internal static bool Yields(Collider c,Vector3 n)=>false;internal static bool SupportsJump(Collider c)=>true;}
 static class NativeCabaretClient{internal static float TickHz=50f;internal static bool Active=>false;internal static bool Implements(string s)=>false;}
 static class PartyGame{internal static bool Boost=>false;internal static bool AtPond=>false;internal static Rect Pond=>default;}
 static class LibraryGravity{internal const float ClockGravity=4.25f,ClockLaunch=3.65f;internal static Quaternion Frame(Vector3 p)=>Quaternion.identity;internal static bool InClock(Vector3 p,float r,float h)=>false;internal static bool InStudy(Vector3 p)=>false;}
 static class MoonDoor{internal static void Step(Vector3 s,float h,ref Vector3 p,ref Vector3 v,ref bool l){}}
 static class Places{internal static void PredictLibraryFloor(bool l){}internal static void PredictWaterFloor(bool l,Vector3 p){}internal static bool Aloft(Vector3 p)=>false;internal static bool UnderIce(Vector3 p)=>false;internal static bool OtherFloor(Collider c,bool h)=>false;internal static bool PassHigh(Vector3 p,float h,bool g)=>false;internal static void CrossHigh(Vector3 p,float h,bool g,ref bool l,ref bool d){}
  internal static void EaseHigh(Vector3 p,float h,bool g,bool a,ref Vector3 v){}}
 static class HostHall{internal static void Fence(ref Vector3 p,ref Vector3 v,bool f){}}
 static class CabaretPlugin{internal static Vector3 Origin=>Vector3.zero;}
}
