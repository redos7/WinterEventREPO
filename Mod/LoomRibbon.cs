using System;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        // A shared view of the shuttle. Inactive operators can call the timing
        // for a partner, but only the current operator gets the key prompt.
        sealed class LoomRibbon
        {
            const float Width=492,Height=104,Left=20,Track=Width-Left*2;
            static readonly Color Navy=new Color32(12,23,38,247), Brass=new Color32(249,194,100,255),
                Ivory=new Color32(255,244,210,255), Mint=new Color32(119,255,222,255),
                Muted=new Color32(156,187,203,255), Miss=new Color32(255,139,110,255),
                Unsewn=new Color32(62,90,111,255);
            static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Menu =
                HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
            readonly GameObject root;
            readonly TMP_Text seat,call,clock,grade,chain;
            readonly RectTransform needle,band,bullseye,thread;
            readonly Image keyline;
            readonly Image[] stitches=new Image[12];
            readonly string[] numbers={"1","2","3","4"};
            int lastTime=-1,lastAttempt=-1,lastRound=-1;
            ulong begun;
            string assignment,partners;

            internal LoomRibbon(Transform parent,TMP_FontAsset font)
            {
                root=new GameObject("Aurora Loom score",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
                root.transform.SetParent(parent,false);
                var canvas=root.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder=7;
                var scaler=root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution=new Vector2(1280,720);
                scaler.matchWidthOrHeight=.8f;
                var card=DeskKit.Node("Loom",root.transform,0,0,Width,Height);
                card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,1);
                card.anchoredPosition=new Vector2(0,-18);
                Image Bar(string name,float x,float y,float w,float h,Color c)=>DeskKit.Box(name,card,x,y,w,h,c);
                Image Diamond(string name,Transform parent,float x,float y,float size,Color c)
                {
                    var gem=DeskKit.Box(name,parent,x,y,size,size,c);
                    gem.rectTransform.pivot=new Vector2(.5f,.5f);
                    gem.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                    return gem;
                }
                TMP_Text Word(string id,float x,float y,float w,float h,float size,Color c,TextAlignmentOptions align)
                {
                    var t=DeskKit.Node(id,card,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
                    if(font)t.font=font;
                    t.raycastTarget=false;t.richText=false;t.enableAutoSizing=true;
                    t.fontSizeMin=10;t.fontSizeMax=size;t.color=c;t.alignment=align;
                    t.textWrappingMode=TextWrappingModes.NoWrap;
                    return t;
                }
                Bar("Shadow",0,4,Width,Height,new Color(0,0,0,.42f));
                Bar("Backing",0,0,Width,Height,Navy);
                keyline=Bar("Thread",0,0,Width,2,Brass);
                Bar("Hem",0,Height-2,Width,2,DeskKit.Faded(Brass,.72f));
                foreach (float x in new[]{7f,Width-7})
                {
                    Bar("Braid",x-.5f,10,1,Height-20,DeskKit.Faded(Brass,.44f));
                    Diamond("Pin",card,x,10,5,Brass);
                    Diamond("Pin",card,x,Height-10,5,Brass);
                }
                seat=Word("Station",Left,4,104,28,17,Brass,TextAlignmentOptions.Left);
                call=Word("Cue",124,3,244,30,21,Mint,TextAlignmentOptions.Center);
                clock=Word("Time",368,4,104,28,18,Ivory,TextAlignmentOptions.Right);
                Bar("Rail",Left,40,Track,22,new Color32(30,56,76,255));
                Bar("Guide",Left,50,Track,2,DeskKit.Faded(Muted,.21f));
                for(int i=0;i<=40;i++)
                {
                    float h=i%5==0?14:5;
                    Bar("Division",Left+i*Track/40-.5f,51-h/2,1,h,DeskKit.Faded(Muted,.78f));
                }
                band=Bar("Catch",Left,40,80,22,Brass).rectTransform;
                bullseye=Bar("Perfect",Left,38,24,26,Ivory).rectTransform;
                var centre=Diamond("Dead centre",bullseye,0,13,8,new Color32(192,112,39,255));
                centre.rectTransform.anchorMin=centre.rectTransform.anchorMax=new Vector2(.5f,1);
                // Twin dark-edged points match the physical shuttle and stay visible over ivory.
                needle=DeskKit.Node("Shuttle",card,Left,38,0,26);
                DeskKit.Box("Inlay",needle,-4,0,8,26,Navy);
                DeskKit.Box("Needle",needle,-1.5f,0,3,26,Mint);
                Diamond("Bezel",needle,0,0,10,Navy);
                Diamond("Bezel",needle,0,26,10,Navy);
                Diamond("Tip",needle,0,0,7,Mint);
                Diamond("Tail",needle,0,26,7,Mint);
                grade=Word("Verdict",Left,69,144,27,16,Ivory,TextAlignmentOptions.Left);
                chain=Word("Streak",328,69,144,27,16,Muted,TextAlignmentOptions.Right);
                thread=Bar("Stitch line",Width*.5f,82,0,1,DeskKit.Faded(Muted,.54f)).rectTransform;
                thread.pivot=new Vector2(.5f,.5f);
                for(int i=0;i<stitches.Length;i++)
                    stitches[i]=Diamond("Stitch",card,0,82,7,Muted);
                Hide();
            }

            internal void Hide()
            {
                if(root.activeSelf)root.SetActive(false);
                lastTime=lastAttempt=lastRound=-1;
            }

            internal static string Status(JObject s)
            {
                var active=(JArray)s["active"];
                string lead=((int)active[0]+1).ToString();
                if(active.Count==2)lead+=" + "+((int)active[1]+1);
                return L.T("Узор")+" "+s["round"]+"/"+s["rounds"]+" · "+L.T("Станок")+" "+lead+"\n"+
                    L.T("Серия")+" "+s["combo"]+" · "+L.T("Точно")+" "+s["perfects"];
            }

            internal static int Station(View view,JObject state,Vector3 centre)
            {
                var owners=(JArray)state["owners"];
                int actor=CabaretNetwork.Actor;
                for(int i=0;actor>0 && i<owners.Count && i<view.Points.Length;i++)
                    if((int)owners[i]==actor && Vector3.Distance(centre,view.Points[i])<=PressReach)return i;
                return -1;
            }

            // The replacement sweep may still be in transit. Keep the last
            // server tick of grace playable, then withdraw the old prompt.
            static bool Expired(JObject s,double elapsed)
            {
                double center=(double)s["center"];
                double target=Math.Round((double)s["duration"]*((bool)s["reverse"]?1-center:center));
                return elapsed>=target+(double)s["window"]+(double)s["grace"]+1;
            }

            internal static bool CanPress(JObject s,int station)
            {
                double elapsed=NativeCabaretClient.QuestClock-(double)s["start"];
                if((int)s["round"]>=(int)s["rounds"]||(int)s["hits"][station]!=0 ||
                    elapsed<0||Expired(s,elapsed))return false;
                var active=(JArray)s["active"];
                return (int)active[0]==station || active.Count==2&&(int)active[1]==station;
            }

            internal void Show(JObject run,JObject s,int left,int nearby)
            {
                if(MenuManager.instance&&Menu(MenuManager.instance)){Hide();return;}
                if(!root.activeSelf)root.SetActive(true);
                var start=StartTick(run);
                if(start!=begun){begun=start;lastTime=lastAttempt=lastRound=-1;}
                int mine=-1,round=(int)s["round"],rounds=(int)s["rounds"];
                for(int i=0;i<4;i++)if((int)s["owners"][i]==CabaretNetwork.Actor)mine=i;
                var active=(JArray)s["active"];
                int first=(int)active[0],second=active.Count==2?(int)active[1]:-1;
                bool up=mine>=0&&(mine==first||mine==second);
                bool held=up&&(int)s["hits"][mine]!=0;
                double now=NativeCabaretClient.QuestClock,elapsed=now-(double)s["start"];
                float phase=QuestLoom.CurrentPhase(run);
                float center=(float)s["center"],duration=(float)s["duration"];
                if(lastTime!=left)
                {
                    lastTime=left;
                    clock.text=Clock(left);clock.color=left<=30?Miss:Ivory;
                }
                if(lastAttempt!=(int)s["attempt"]||lastRound!=round)
                {
                    lastAttempt=(int)s["attempt"];lastRound=round;
                    partners=numbers[first]+(second>=0?" + "+numbers[second]:"");
                    assignment=mine<0?"":L.T("Станок")+" "+numbers[mine];
                    seat.text=assignment;
                    chain.text=L.T("Серия")+" "+s["combo"]+"  ·  "+round+"/"+rounds;
                    void Zone(RectTransform strip,float ticks)
                    {
                        float half=Track*ticks/duration;
                        strip.anchoredPosition=new Vector2(Left+center*Track-half,strip.anchoredPosition.y);
                        strip.sizeDelta=new Vector2(half*2,strip.sizeDelta.y);
                    }
                    Zone(band,(float)s["window"]);Zone(bullseye,(float)s["perfect"]);
                    thread.sizeDelta=new Vector2(13*(rounds-1),1);
                    for(int i=0;i<stitches.Length;i++)
                    {
                        var stitch=stitches[i];
                        stitch.gameObject.SetActive(i<rounds);
                        stitch.rectTransform.anchoredPosition=new Vector2(Width*.5f+13*(i-(rounds-1)*.5f),-82);
                        stitch.rectTransform.sizeDelta=Vector2.one*(i==round?10:7);
                        stitch.color=i<round?Mint:i==round?Brass:Unsewn;
                    }
                }
                needle.anchoredPosition=new Vector2(Left+phase*Track,-38);
                bool onGold=Mathf.Abs(phase-center)*duration<=(float)s["window"];
                var accent=held||up&&nearby==mine&&onGold?Mint:up?Brass:Muted;
                keyline.color=call.color=accent;
                string label;
                if(held)label=L.T("Нить поймана");
                else if(!up)label=L.T("Ход")+" "+partners;
                else if(nearby!=mine)label=L.T("Подойдите к станку");
                else if(Expired(s,elapsed))label=L.T("Приготовьтесь");
                else if(elapsed<0)label=second>=0?L.T("Вместе")+" "+partners:L.T("Приготовьтесь");
                else label="["+CabaretPlugin.UseName+"]  "+(onGold?L.T("Сейчас!"):L.T("В золотой зоне"));
                if(label!=call.text)call.text=label;
                string last=(string)s["last"];
                bool recent=now-(double)s["at"]<NativeCabaretClient.TickHz*.82;
                bool missed=last=="miss"||last=="late";
                if(recent&&(missed||last=="perfect"||last=="good"))
                {
                    grade.text=missed?L.T("ЕЩЁ РАЗ"):last=="perfect"?L.T("ИДЕАЛЬНО"):L.T("Нить поймана");
                    grade.color=missed?Miss:last=="perfect"?Brass:Mint;
                }
                else
                {
                    grade.text=second>=0?L.T("Вместе")+" "+partners:L.T("Точно")+" "+s["perfects"];
                    grade.color=second>=0?Brass:Muted;
                }
            }
        }
    }
}
