using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== The picked one's title, on «Люди» under the list (the world's player_titles.rs): typed freely, one of six
        // colours, «Дать титул», «Снять», and the last ones given to pick again (kept on this computer). The place is shared with the
        // picked one's team by two words over it.
        const float TitleTop=Main+146,TitleRow=TitleTop+20,TitleRecent=TitleTop+46;const int RecentMost=6;const string RecentKey="StarlightCabaret.titles";
        static bool titleTab=true;static List<(int colour,string text)> titleRecent;static uint titlePress=(uint)UnityEngine.Random.Range(1,int.MaxValue/2);static string titleSent;static float titleSentAt=-10;
        RectTransform titleRoot;MenuButton titleOn,titleOff,titleGive,titleClear;DeskField titleField;TextMeshProUGUI titleNote,titleRecentCaption;
        readonly List<(RectTransform area,UnityEngine.UI.Image ring)> titleColours=new List<(RectTransform,UnityEngine.UI.Image)>();readonly List<MenuButton> titleAgain=new List<MenuButton>();
        int titleFor;string titleWas="";int titleColour,titleColourWas;
        void BuildTitle(RectTransform root)
        {
            titleOn=kit.Button(root,L.T("Титул"),()=>{titleTab=true;Refresh(true);},.46f);float x=14+kit.Place(titleOn,14,TitleTop)+14;
            titleOff=kit.Button(root,L.T("Команда игрока"),()=>{titleTab=false;Refresh(true);},.46f);x+=kit.Place(titleOff,x,TitleTop)+12;
            titleRoot=DeskKit.Node("Title",root,0,0,W,H);
            titleNote=kit.Text("Title note",titleRoot,x,TitleTop,12+PeopleW-x,11,10,DeskKit.Dim,TextAlignmentOptions.Right);
            titleField=new DeskField(kit,titleRoot,"Player title",L.T("впишите титул…"),12,TitleRow-9,196,18,Titles.Most,s=>{string t=Titles.Typed(s);if(t!=s)titleField.Set(t);Refresh(true);});
            float cx=216;
            for(int i=0;i<Titles.Colours.Length;i++)
            {
                var ring=DeskKit.Box("Title colour",titleRoot,cx,TitleRow-8,16,16,DeskKit.Line);DeskKit.Box("Colour",ring.transform,2,2,12,12,Titles.Colours[i]);
                PadSpot.Make(ring.rectTransform);titleColours.Add((ring.rectTransform,ring));cx+=19;
            }
            titleGive=kit.Button(titleRoot,L.T("Дать титул"),GiveTitle,.5f);cx+=kit.Place(titleGive,cx+6,TitleRow)+18;
            titleClear=kit.Button(titleRoot,L.T("Снять"),()=>SendTitle(picked,"",0),.46f);kit.Place(titleClear,cx,TitleRow);
            titleRecentCaption=kit.Text("Recent titles",titleRoot,14,TitleRecent-9,PeopleW,11,10,DeskKit.Dim);titleRecentCaption.text=L.T("НЕДАВНИЕ — нажмите, чтобы вписать снова");
            for(int i=0;i<RecentMost;i++)
            {
                int k=i;titleAgain.Add(kit.Button(titleRoot,"…",()=>{var all=Recent();if(k>=all.Count)return;titleColour=all[k].colour;titleField.Set(all[k].text);Refresh(true);},.42f));
            }
        }
        static List<(int colour,string text)> Recent()
        {
            if(titleRecent!=null)return titleRecent;titleRecent=new List<(int,string)>();
            foreach(string line in PlayerPrefs.GetString(RecentKey,"").Split('\n'))
            {
                int at=line.IndexOf('|');if(at<1||!int.TryParse(line.Substring(0,at),out int colour)||colour<0||colour>=Titles.Colours.Length)continue;
                string text=Titles.Clean(line.Substring(at+1));if(text.Length>0&&titleRecent.Count<RecentMost)titleRecent.Add((colour,text));
            }
            return titleRecent;
        }
        void GiveTitle(){string text=Titles.Clean(titleField.Value);if(text.Length>0)SendTitle(picked,text,titleColour);}
        void SendTitle(int actor,string text,int colour)
        {
            if(!host||actor==0||!Titles.Supported)return;
            string what=actor+" "+colour+" "+text;
            // The second press of a double click carries the first one's number: the world serves a number once.
            if(what!=titleSent||Time.unscaledTime-titleSentAt>=.5f){unchecked{titlePress++;}titleSent=what;titleSentAt=Time.unscaledTime;}
            Do(new JObject{{"do","title"},{"actor",actor},{"text",text},{"colour",colour},{"press",(long)titlePress}});
            if(text.Length==0)return;
            var all=Recent();all.RemoveAll(r=>r.text==text);all.Insert(0,(colour,text));if(all.Count>RecentMost)all.RemoveRange(RecentMost,all.Count-RecentMost);
            PlayerPrefs.SetString(RecentKey,string.Join("\n",all.Select(r=>r.colour+"|"+r.text)));Refresh(true);
        }
        void FrameTitle()
        {
            if(!titleRoot||!titleRoot.gameObject.activeInHierarchy){titleField?.Focus(false);return;}
            bool typing=titleField.Focused;titleField.Frame();
            var keys=UnityEngine.InputSystem.Keyboard.current;
            if(typing&&!titleField.Focused&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||keys!=null&&(keys.enterKey.wasPressedThisFrame||keys.numpadEnterKey.wasPressedThisFrame)))GiveTitle();
            for(int i=0;i<titleColours.Count;i++)
            {
                bool over=DeskKit.Over(titleColours[i].area);if(over&&DeskKit.Pressed&&titleColour!=i){titleColour=i;kit.Click();Refresh(true);}
                DeskKit.Tint(titleColours[i].ring,i==titleColour?Color.white:over?new Color(1,1,1,.45f):new Color(1,1,1,.10f));
            }
        }
        /// Whether the place under the list is the title's now (else the picked one's team is there).
        bool RefreshTitle(JObject me)
        {
            bool can=Titles.Supported&&host&&me!=null,on=can&&titleTab;
            DeskKit.Enable(titleOn,can);DeskKit.Enable(titleOff,can);
            DeskKit.Colour(titleOn,titleTab?DeskKit.Gold:new Color(.7f,.76f,.82f));DeskKit.Colour(titleOff,titleTab?new Color(.7f,.76f,.82f):DeskKit.Gold);
            DeskKit.Show(titleRoot,on);if(!on){if(!can)titleFor=0;return can;}
            var t=Titles.Of(picked);string has=t?.Text??"";int colour=t?.Colour??0;
            // Another one picked, or the world has another title now: the field shows it, unless one is typing in it.
            if(titleFor!=picked||has!=titleWas||colour!=titleColourWas&&has.Length>0)
            {
                if(titleFor!=picked||!titleField.Focused){titleField.Set(has);titleColour=has.Length>0?colour:titleFor!=picked?0:titleColour;}
                titleFor=picked;titleWas=has;titleColourWas=colour;
            }
            string typed=Titles.Clean(titleField.Value);bool changed=typed.Length>0&&(typed!=has||titleColour!=colour);
            DeskKit.Colour(titleGive,changed?DeskKit.Go:new Color(.45f,.48f,.52f));DeskKit.Enable(titleClear,has.Length>0);
            DeskKit.Say(titleNote,titleField.Focused||changed?titleField.Value.Length+L.T(" из ")+Titles.Most:has.Length>0?L.T("видят все · останется, пока не снимете"):L.T("титула нет"));
            var all=Recent();DeskKit.Show(titleRecentCaption,all.Count>0);
            for(int i=0;i<RecentMost;i++)
            {
                DeskKit.Enable(titleAgain[i],i<all.Count);if(i>=all.Count)continue;
                DeskKit.Relabel(titleAgain[i],Short(all[i].text,19));DeskKit.Colour(titleAgain[i],Titles.Colours[all[i].colour]);kit.Place(titleAgain[i],14+(i%3)*(PeopleW/3),TitleRecent+5+(i/3)*15);
            }
            return true;
        }
    }
}
