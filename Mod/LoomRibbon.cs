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
            const float Width=464,Left=16,Track=Width-Left*2;
            static readonly Color Navy=new Color32(12,23,38,247), Brass=new Color32(249,194,100,255),
                Ivory=new Color32(255,244,210,255), Mint=new Color32(119,255,222,255),
                Muted=new Color32(156,187,203,255), Miss=new Color32(255,139,110,255);
            static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Menu =
                HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
            readonly GameObject root;
            readonly TMP_Text seat,call,clock,grade,chain;
            readonly RectTransform needle,band,bullseye;
            readonly Image keyline,tip;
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
                var card=DeskKit.Node("Loom",root.transform,0,0,Width,93);
                card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,1);
                card.anchoredPosition=new Vector2(0,-18);
                Image Bar(string name,float x,float y,float w,float h,Color c)=>DeskKit.Box(name,card,x,y,w,h,c);
                TMP_Text Word(string id,float x,float y,float w,float h,float size,Color c,TextAlignmentOptions align)
                {
                    var t=DeskKit.Node(id,card,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
                    if(font)t.font=font;
                    t.raycastTarget=false;t.richText=false;t.enableAutoSizing=true;
                    t.fontSizeMin=10;t.fontSizeMax=size;t.color=c;t.alignment=align;
                    t.textWrappingMode=TextWrappingModes.NoWrap;
                    return t;
                }
                Bar("Shadow",0,4,Width,93,new Color(0,0,0,.42f));
                Bar("Backing",0,0,Width,93,Navy);
                keyline=Bar("Thread",0,0,Width,2,Brass);
                Bar("Hem",0,92,Width,1,DeskKit.Faded(Brass,.72f));
                seat=Word("Station",Left,4,110,26,15,Brass,TextAlignmentOptions.Left);
                call=Word("Cue",118,3,228,28,18,Mint,TextAlignmentOptions.Center);
                clock=Word("Time",350,4,98,26,16,Ivory,TextAlignmentOptions.Right);
                Bar("Rail",Left,37,Track,18,new Color32(40,63,80,255));
                for(int i=0;i<=40;i++)
                {
                    float h=i%5==0?10:4;
                    Bar("Division",Left+i*Track/40-.5f,46-h/2,1,h,DeskKit.Faded(Muted,.52f));
                }
                band=Bar("Catch",Left,37,80,18,Brass).rectTransform;
                bullseye=Bar("Perfect",Left,35,24,22,Ivory).rectTransform;
                needle=DeskKit.Node("Shuttle",card,Left,32,0,28);
                DeskKit.Box("Inlay",needle,-4,0,8,28,Navy);
                DeskKit.Box("Needle",needle,-1.5f,0,3,28,Mint);
                tip=DeskKit.Box("Tip",needle,0,0,8,8,Mint);
                tip.rectTransform.pivot=new Vector2(.5f,.5f);
                tip.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                grade=Word("Verdict",Left,60,143,26,14,Ivory,TextAlignmentOptions.Left);
                chain=Word("Streak",305,60,143,26,14,Muted,TextAlignmentOptions.Right);
                for(int i=0;i<stitches.Length;i++)
                {
                    var s=stitches[i]=Bar("Stitch",0,73,6,6,Muted);
                    s.rectTransform.pivot=new Vector2(.5f,.5f);
                    s.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                }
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
                    for(int i=0;i<stitches.Length;i++)
                    {
                        var stitch=stitches[i];
                        stitch.gameObject.SetActive(i<rounds);
                        stitch.rectTransform.anchoredPosition=new Vector2(Width*.5f+11*(i-(rounds-1)*.5f),-73);
                        stitch.color=i<round?Mint:i==round?Brass:Muted*.52f;
                    }
                }
                needle.anchoredPosition=new Vector2(Left+phase*Track,-32);
                bool onGold=Mathf.Abs(phase-center)*duration<=(float)s["window"];
                var accent=held||up&&nearby==mine&&onGold?Mint:up?Brass:Muted;
                tip.color=keyline.color=call.color=accent;
                string label;
                if(held)label=L.T("Нить поймана");
                else if(!up)label=L.T("Ход")+" "+partners;
                else if(nearby!=mine)label=L.T("Подойдите к станку");
                else if(Expired(s,elapsed))label=L.T("Приготовьтесь");
                else if(elapsed<0)label=second>=0?L.T("Вместе")+" "+partners:L.T("Приготовьтесь");
                else label="["+CabaretPlugin.UseKey+"]  "+(onGold?L.T("Сейчас!"):L.T("В золотой зоне"));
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
