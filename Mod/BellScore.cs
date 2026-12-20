using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // A shared rhythm strip stays in view when the sounding bell is behind
        // the player. A beat lights up only while it is heard. The repeat phase
        // shows accepted progress and never exposes the next note.
        sealed class BellScore
        {
            readonly GameObject root;
            readonly RectTransform card;
            readonly TMP_Text phase, clock, part, yours;
            readonly Image line;
            readonly Image[] beats=new Image[13];
            readonly TMP_Text[] notes=new TMP_Text[13];
            static readonly Color Brass=new Color32(234,183,97,255), Jade=new Color32(119,243,201,255),
                Dark=new Color32(13,29,41,249), Paper=new Color32(255,241,204,255),
                Silent=new Color32(49,72,80,255), Error=new Color32(255,132,99,255);
            int lastCount=-1,lastOwnerMask=-1,active=-1,lastPhase=-1;
            float accent;
            static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Menu =
                HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");

            internal BellScore(Transform holder,TMP_FontAsset font)
            {
                root=new GameObject("Choir score",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
                root.transform.SetParent(holder,false);
                var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=7;
                var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.78f;
                card=DeskKit.Node("Conductor",root.transform,0,0,444,74);
                card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,1);
                card.anchoredPosition=new Vector2(0,-16);
                void Rule(float x,float y,float w,float h,Color c)=>DeskKit.Box("Inlay",card,x,y,w,h,c);
                Rule(0,4,444,70,new Color(0,0,0,.48f));
                Rule(0,0,444,71,Dark);
                line=DeskKit.Box("Cue",card,0,0,444,2,Brass);
                Rule(0,69,444,2,DeskKit.Faded(Brass,.58f));
                foreach(int side in new[]{0,1})
                {
                    float x=side==0?0:442;
                    Rule(x,0,2,71,DeskKit.Faded(Brass,.7f));
                    Rule(side==0?105:338,13,1,45,DeskKit.Faded(Brass,.48f));
                    for(int j=0;j<2;j++)
                    {
                        var pin=DeskKit.Box("Stud",card,side==0?0:444,j==0?1:70,6,6,Brass).rectTransform;
                        pin.pivot=new Vector2(.5f,.5f);pin.localRotation=Quaternion.Euler(0,0,45);
                    }
                }
                TMP_Text Label(Transform parent,string name,float x,float y,float w,float h,float size,Color color)
                {
                    var rect=DeskKit.Node(name,parent,x,y,w,h);
                    var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
                    if(font)text.font=font;
                    text.enableAutoSizing=true;text.fontSizeMin=11;text.fontSizeMax=size;
                    text.raycastTarget=false;text.richText=false;text.color=color;
                    text.textWrappingMode=TextWrappingModes.NoWrap;text.alignment=TextAlignmentOptions.Center;
                    text.text="";return text;
                }
                part=Label(card,"Round",8,6,90,24,17,Brass);
                clock=Label(card,"Time",8,26,90,40,29,Paper);
                phase=Label(card,"Action",110,3,224,31,23,Brass);
                Label(card,"Role",345,6,92,24,17,Jade).text=L.T("ВАШИ КОЛОКОЛА");
                yours=Label(card,"Notes",345,26,92,40,28,Paper);
                for(int i=0;i<beats.Length;i++)
                {
                    var lamp=beats[i]=DeskKit.Box("Beat "+(i+1),card,0,0,24,23,Silent);
                    var rect=lamp.rectTransform;
                    rect.pivot=new Vector2(.5f,.5f);
                    notes[i]=Label(rect,"Note",0,0,24,23,21,Dark);
                    lamp.gameObject.SetActive(false);
                }
                Hide();
            }

            internal void Hide()
            {
                if(root.activeSelf)root.SetActive(false);
                lastPhase=active=-1;
            }

            internal void Show(View v,JObject s,int left,int me,int position,int verdict)
            {
                if(MenuManager.instance && Menu(MenuManager.instance)){Hide();return;}
                if(!root.activeSelf)root.SetActive(true);
                bool answer=(bool)s["listening"], ear=(bool?)s["by_ear"]==true;
                // The world advances immediately. Acknowledge the phrase just
                // completed before adding the next empty beat.
                int round=Mathf.Max(0,(int)s["round"]-(verdict>0?1:0));
                int count=Mathf.Clamp((int)s["first"]+round,1,beats.Length);
                int at=answer?(int)s["entered"]:position;
                int mode=verdict<0?4:verdict>0?3:answer?2:ear?1:0;
                Color theme=mode==4?Error:mode>=2?Jade:Brass;
                if(lastPhase!=mode)
                {
                    phase.text=mode==4?L.T("ЕЩЁ РАЗ"):mode==3?L.T("ВЕРНО"):mode==2?L.T("ПОВТОРИТЕ"):ear?L.T("ТОЛЬКО НА СЛУХ"):L.T("СЛУШАЙТЕ");
                    phase.color=line.color=theme;
                }
                if(lastCount!=count)
                {
                    float spacing=Mathf.Min(32,210f/count);
                    for(int i=0;i<beats.Length;i++)
                    {
                        var r=beats[i].rectTransform;
                        r.gameObject.SetActive(i<count);r.anchoredPosition=new Vector2(222+(i-(count-1)*.5f)*spacing,-48);
                        r.sizeDelta=new Vector2(Mathf.Min(25,spacing-4),23);
                        notes[i].rectTransform.sizeDelta=r.sizeDelta;
                    }
                    lastCount=count;
                }
                part.text=L.T("Круг ")+Mathf.Min(round+1,(int)s["rounds"])+"/"+s["rounds"];
                clock.text=Clock(left);clock.color=left<=30?Error:Paper;
                int mask=0;
                for(int i=0;i<v.Points.Length;i++)
                    if((int?)v.Owners?[i]==me || (int?)v.Owners?[i] is null or 0)mask|=1<<i;
                if(mask!=lastOwnerMask)
                {
                    string list="";
                    for(int i=0;i<v.Points.Length;i++)if((mask&(1<<i))!=0)list+=(list.Length==0?"":"  ")+(i+1);
                    yours.text=list;lastOwnerMask=mask;
                }
                if(at!=active || lastPhase!=mode)accent=Time.unscaledTime;
                active=at;lastPhase=mode;
                float pulse=Mathf.Exp(-9*(Time.unscaledTime-accent));
                for(int i=0;i<count;i++)
                {
                    bool current=!answer && i==at-1 && verdict==0;
                    bool next=answer && i==at;
                    bool number=current && !ear && (int)s["cue"]>=0;
                    var lamp=beats[i];
                    notes[i].text=number?((int)s["cue"]+1).ToString():"";
                    lamp.color=verdict!=0?theme:current?Brass:next?Color.Lerp(Jade,Paper,.45f*pulse):i<at?(answer?Jade:Brass):Silent;
                    lamp.rectTransform.localScale=new Vector3(1,(current||next)?1+.17f*pulse:i<at||verdict!=0?.39f:.2f,1);
                }
            }
        }
    }
}
