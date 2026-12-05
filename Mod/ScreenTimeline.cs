using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret {
 // The same overlay-space pointer mapping as the DJ desk. Preview while held;
 // send one seek on release, not a transcode request for every mouse frame.
 internal sealed class ScreenTimeline : MonoBehaviour {
  RectTransform area,fill,marker;TextMeshProUGUI label;bool dragging;double preview;int item;
  static RectTransform Piece(Transform parent,string name,Color color){
   var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
   var r=(RectTransform)go.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
   var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;return r;
  }
  internal void Build(TMP_FontAsset font){
   area=Piece(transform,"Video timeline",new Color(.12f,.17f,.24f));area.offsetMin=new Vector2(8,2);area.offsetMax=new Vector2(-8,-2);
   fill=Piece(area,"Elapsed",new Color(.55f,.37f,.12f));fill.anchorMax=new Vector2(0,1);
   marker=Piece(area,"Seek preview",new Color(1,.85f,.42f));marker.anchorMin=marker.anchorMax=new Vector2(0,.5f);marker.sizeDelta=new Vector2(2,19);marker.gameObject.SetActive(false);
   label=new GameObject("Video time",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();label.transform.SetParent(area,false);
   label.font=font;label.fontSize=12;label.color=Color.white;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;label.richText=false;
   var r=label.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(0,-5);r.offsetMax=new Vector2(0,5);Frame();
  }
  internal void Frame(){
   var p=ScreenConsole.Play;if(p==null||!area)return;
   double length=(double?)p["duration"]??0,position=ScreenConsole.Position(p);int current=(int)p["item"];
   var local=CabaretMenuPointer.Local(area);bool over=length>0&&ScreenConsole.CanControl&&area.rect.Contains(local);
   if(dragging&&current!=item)dragging=false;
   if(over&&Input.GetMouseButtonDown(0)){dragging=true;item=current;}
   if(dragging){preview=Mathf.Clamp01((local.x-area.rect.xMin)/area.rect.width)*System.Math.Max(0,length-1);
    if(!Input.GetMouseButton(0)){dragging=false;ScreenConsole.SeekTo(preview,item);}
    position=preview;
   }
   bool pointed=over||dragging;marker.gameObject.SetActive(pointed);
   if(pointed){double target=dragging?preview:Mathf.Clamp01((local.x-area.rect.xMin)/area.rect.width)*System.Math.Max(0,length-1);marker.anchoredPosition=new Vector2((float)(target/System.Math.Max(1,length))*area.rect.width,0);
    label.text=ScreenConsole.Clock(position)+" / "+ScreenConsole.Clock(length)+"   → "+ScreenConsole.Clock(target)+(dragging?" · отпустите для перехода":" · нажмите или тяните");
   }else label.text=ScreenConsole.Clock(position)+" / "+ScreenConsole.Clock(length)+" · перемотка мышью";
   fill.anchorMax=new Vector2(length>0?Mathf.Clamp01((float)(position/length)):0,1);fill.offsetMax=Vector2.zero;
  }
 }
}
