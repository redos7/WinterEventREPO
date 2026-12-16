using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    // One-shot server events, not roster differences: a late join never floods
    // the HUD with everybody already in the room. No sound, input or modal UI.
    internal sealed class NativePresence : MonoBehaviour
    {
        sealed class Notice { internal int actor; internal string name,phase; internal float at; internal TextMeshProUGUI label; internal CanvasGroup group; }
        static NativePresence instance;
        static ulong sequence;
        readonly List<Notice> notices=new List<Notice>();
        internal static void Clear(){sequence=0;if(instance)Destroy(instance.gameObject);instance=null;}
        internal static void Observe(string json,int localActor)
        {
            if(json.Length>1024)return;
            try {
                var e=JObject.Parse(json);ulong seq=(ulong)e["seq"];int actor=(int)e["actor"];string phase=(string)e["phase"];
                if(seq<=sequence||actor<=0||(phase!="joining"&&phase!="joined"&&phase!="left"))return;
                sequence=seq;if(actor==localActor)return;
                string name=Clean((string)e["name"]);
                if(!instance){var go=new GameObject("Room presence",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));DontDestroyOnLoad(go);var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=45;var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);instance=go.AddComponent<NativePresence>();}
                instance.Show(actor,name,phase);
            }catch(Exception){ /* malformed notice is nonessential */ }
        }
        static string Clean(string raw)
        {
            var b=new StringBuilder();foreach(char c in raw??"") {if(b.Length>=32)break;if(!char.IsControl(c)&&char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format)b.Append(c);}
            return b.Length==0?L.T("Игрок"):b.ToString();
        }
        void Show(int actor,string name,string phase)
        {
            // One line evolves from connecting to joined. A quick reconnect
            // replaces its prior line rather than stacking another notification.
            var n=notices.Find(x=>x.actor==actor||(x.name==name&&Time.unscaledTime-x.at<8));
            if(n==null){
                if(notices.Count==3){Destroy(notices[0].label.transform.parent.gameObject);notices.RemoveAt(0);}
                var root=new GameObject("Presence notice",typeof(RectTransform),typeof(CanvasGroup),typeof(Image));root.transform.SetParent(transform,false);
                var rect=(RectTransform)root.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,1);rect.sizeDelta=new Vector2(330,38);
                var bg=root.GetComponent<Image>();bg.color=new Color(.035f,.05f,.065f,.78f);bg.raycastTarget=false;
                var text=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI));text.transform.SetParent(root.transform,false);var rt=(RectTransform)text.transform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=new Vector2(12,3);rt.offsetMax=new Vector2(-12,-3);
                var label=text.GetComponent<TextMeshProUGUI>();label.fontSize=19;label.alignment=TextAlignmentOptions.MidlineLeft;label.richText=false;label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Ellipsis;label.raycastTarget=false;
                // Use the game's Cyrillic-capable HUD face/fallbacks.
                foreach(var candidate in Resources.FindObjectsOfTypeAll<TextMeshProUGUI>())if(candidate!=label&&candidate.font&&candidate.font.HasCharacter('И')){label.font=candidate.font;break;}
                n=new Notice{label=label,group=root.GetComponent<CanvasGroup>()};n.group.blocksRaycasts=false;n.group.interactable=false;notices.Add(n);
            }
            n.actor=actor;n.name=name;n.phase=phase;n.at=Time.unscaledTime;
            n.label.text=name+(phase=="joining"?L.T(" подключается…"):phase=="joined"?L.T(" вошёл в комнату"):L.T(" вышел из комнаты"));
            n.label.color=phase=="joined"?new Color(.69f,.9f,.78f):phase=="left"?new Color(.76f,.8f,.85f):new Color(.86f,.83f,.69f);
        }
        void Update(){for(int i=notices.Count-1;i>=0;i--){var n=notices[i];float age=Time.unscaledTime-n.at;if(age>5.5f){Destroy(n.label.transform.parent.gameObject);notices.RemoveAt(i);continue;}n.group.alpha=Mathf.Min(Mathf.Clamp01(age/.18f),Mathf.Clamp01((5.5f-age)/.8f));}for(int i=0;i<notices.Count;i++)((RectTransform)notices[i].label.transform.parent).anchoredPosition=new Vector2(-24,-100-i*44);}
    }
}
