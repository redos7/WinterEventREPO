using System;
using System.Linq;
using UnityEngine;
namespace StarlightCabaret {
 internal sealed class StageProps:IDisposable {
  readonly StagePropModels models=new StagePropModels();readonly Transform root,mic;readonly GameObject stand;readonly Material brass,cableMat;readonly LineRenderer wire;
  readonly Vector3[] rope=new Vector3[49],previous=new Vector3[49];int lastOwner=-1;float nextRope;
  Transform Mount(string name,Vector3 pos){var g=new GameObject(name);g.transform.SetParent(root,false);g.transform.localPosition=pos;return g.transform;}
  GameObject Metal(string name,PrimitiveType type,Vector3 pos,Vector3 size,Transform parent){var g=GameObject.CreatePrimitive(type);g.name=name;UnityEngine.Object.Destroy(g.GetComponent<Collider>());g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=brass;return g;}
  internal StageProps(Transform root){this.root=root;
   var old=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Cabaret ribbon microphone");old.GetComponent<MeshFilter>().sharedMesh=null;
   brass=new Material(WardrobeModels.LitShader()){color=new Color(.48f,.31f,.12f)};brass.SetFloat("_Metallic",.7f);brass.SetFloat("_Glossiness",.6f);
   var booth=Mount("DJ booth",new Vector3(-4.4f,0,3.85f));models.Create(0,booth);
   for(int side=-1;side<=1;side+=2){var speaker=Mount("Cabaret loudspeaker",new Vector3(side*3.8f,0,4.5f));models.Create(2,speaker);}
   var baseMount=Mount("Portable microphone dock",new Vector3(0,.476f,4.95f));stand=baseMount.gameObject;
   Metal("Microphone stand base",PrimitiveType.Cylinder,Vector3.up*.025f,new Vector3(.32f,.025f,.32f),baseMount);
   Metal("Microphone stand pole",PrimitiveType.Cylinder,Vector3.up*.60f,new Vector3(.025f,.60f,.025f),baseMount);
   mic=Mount("Host handheld microphone",new Vector3(0,1.70f,4.95f));models.Create(1,mic);mic.localRotation=Quaternion.Euler(12,180,0);
   var cable=Mount("Microphone trailing cable",Vector3.zero);wire=cable.gameObject.AddComponent<LineRenderer>();cableMat=new Material(Shader.Find("Sprites/Default")){color=new Color(.035f,.028f,.032f)};wire.sharedMaterial=cableMat;wire.startWidth=wire.endWidth=.012f;wire.positionCount=rope.Length;wire.useWorldSpace=true;wire.numCornerVertices=2;wire.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  }
  internal void Frame(){int owner=(int?)NativeCabaretClient.World?["stage_roles"]?["microphone"]??0;var p=StageRoles.Player(owner);bool held=owner>0&&p!=null;
   if(held){bool mine=owner==CabaretNetwork.Actor;var mount=mine?(Camera.main?Camera.main.transform:null):NativeCabaretClient.FindGuest(owner);if(mount){mic.position=mount.TransformPoint(mine?new Vector3(.22f,-.24f,.40f):new Vector3(.22f,1.10f,.32f));mic.rotation=mount.rotation*Quaternion.Euler(-20,180,0);}}
   else{mic.localPosition=new Vector3(0,1.70f,4.95f);mic.localRotation=Quaternion.Euler(12,180,0);}
   mic.gameObject.SetActive(!held||(bool?)p?["role"]?["hidden"]!=true);
   Vector3 a=root.TransformPoint(new Vector3(0,.50f,6.8f)),b=mic.position;
   if(lastOwner!=owner){lastOwner=owner;for(int i=0;i<rope.Length;i++)previous[i]=rope[i]=Vector3.Lerp(a,b,i/(float)(rope.Length-1));}
   if(Time.unscaledTime<nextRope)return;nextRope=Time.unscaledTime+1f/30;
   for(int i=1;i<rope.Length-1;i++){var v=rope[i];rope[i]+=(rope[i]-previous[i])*.92f+Physics.gravity*(1f/900);previous[i]=v;}
   float segment=(Vector3.Distance(a,b)+1.1f)/(rope.Length-1);
   for(int iter=0;iter<6;iter++){rope[0]=a;rope[rope.Length-1]=b;for(int i=0;i<rope.Length-1;i++){var delta=rope[i+1]-rope[i];float length=delta.magnitude;if(length<.00001f)continue;var correction=delta*((length-segment)/length*.5f);if(i>0)rope[i]+=correction;if(i+1<rope.Length-1)rope[i+1]-=correction;}}
   for(int i=1;i<rope.Length-1;i++){if(Physics.Raycast(rope[i]+Vector3.up*.5f,Vector3.down,out var hit,1.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y>.5f&&rope[i].y<hit.point.y+.012f)rope[i].y=hit.point.y+.012f;}
   rope[0]=a;rope[rope.Length-1]=b;wire.SetPositions(rope);
  }
  public void Dispose(){models.Dispose();if(brass)UnityEngine.Object.Destroy(brass);if(cableMat)UnityEngine.Object.Destroy(cableMat);}
 }
}
