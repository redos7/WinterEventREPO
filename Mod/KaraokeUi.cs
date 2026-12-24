using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// (2.30.3) The karaoke screens' pieces, to the DJ desk's standard: a button on a plate of its class's fixed width (a
    /// long word is drawn smaller, never widens its plate), a status badge (a small lit field, not a run of text), a key
    /// cap, and a list whose rows carry badges and plated actions. Built from DeskKit's stock buttons and DeskPlate.
    internal static class KUi
    {
        /// The desks' smallest type (the DJ desk's captions): nothing on the karaoke screens is smaller.
        internal const float MinType=11.5f;
        // Plate classes (menu units): the primary action, section actions, row actions, a glyph step (← → − +), the guest's state button.
        internal const float PrimaryW=84,SectionW=60,RowW=48,GlyphW=22,StateW=96,ToggleW=128;
        internal const float PrimaryScale=.50f,SectionScale=.44f,RowScale=.40f;
        internal const float PrimaryH=20,SectionH=17,RowH=15;
        // Badge tones.
        internal static readonly Color YouTube=new Color(1f,.45f,.40f,1),Vk=new Color(.45f,.66f,1f,1),Ready=new Color(.55f,.88f,.60f,1),Wait=new Color(1f,.74f,.30f,1),
            Bad=new Color(1f,.42f,.36f,1),Muted=new Color(.62f,.66f,.72f,1),Gold=new Color(1f,.84f,.42f,1);
        /// The estate's panel (the hall's signs, HostHall's badge): near-black wine with a gold rule on top.
        internal static readonly Color Panel=new Color(.06f,.045f,.08f,.97f),PanelEdge=new Color(1f,.80f,.38f,.95f),Card=new Color(.55f,.68f,.9f,.07f),CardEdge=new Color(.55f,.68f,.9f,.30f);
        /// The template's own plate copies (a button cloned from a plated one) go: one frame per button.
        internal static void Bare(MenuButton b){foreach(Transform c in b.transform.Cast<Transform>().ToArray())if(c.name=="Plate edge")UnityEngine.Object.DestroyImmediate(c.gameObject);}
        internal static TextMeshProUGUI Word(MenuButton b)=>b.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t=>!t.name.StartsWith("Key"));
        /// A framed box: an edge and a fill inside it.
        internal static Image Framed(string name,Transform parent,float x,float y,float w,float h,Color fill,Color edge)
        {
            var e=DeskKit.Box(name,parent,x,y,w,h,edge);DeskKit.Box("Fill",e.transform,1,1,w-2,h-2,fill);return e;
        }
    }

    /// A desk button on a plate of fixed width. At(x, middle y) lays it; Say/Show relabel and lay again.
    internal sealed class KPlate
    {
        internal readonly MenuButton Button;internal readonly DeskPlate Plate;readonly DeskKit kit;internal float Width;readonly float scale;float x,y;string laid;bool placed;
        internal bool Shrunk;internal const float MinScale=.70f;const float MinPad=3,Rim=6;
        /// A toggle: the word at the left, a state chip at the right end of the plate.
        Image chip;TextMeshProUGUI chipText;const float ChipW=34;
        internal KPlate(DeskKit kit,Transform parent,string label,UnityAction action,float width,float scale,float height,DeskPlate.Kind look=DeskPlate.Kind.Plain,bool toggle=false)
        {
            this.kit=kit;Width=width;this.scale=scale;Button=kit.Button(parent,label,action,scale);KUi.Bare(Button);
            Button.resizeButton=false;Button.customHoverArea=true;
            Plate=new DeskPlate(Button,kit.Font,null,look){Height=height,Pad=0};
            if(toggle)
            {
                chip=DeskKit.Box("Chip",parent,0,0,ChipW,height-6,new Color(.07f,.08f,.10f,1));
                chipText=kit.Text("Chip text",parent,0,0,ChipW,height-6,KUi.MinType,DeskKit.Ink,TextAlignmentOptions.Center);
            }
        }
        internal float At(float x,float y){this.x=x;this.y=y;placed=true;laid=null;Lay();return Width;}
        internal void Lay()
        {
            if(!placed||!Button.gameObject.activeSelf)return;string key=Button.buttonTextString;if(key==laid)return;laid=key;
            var t=KUi.Word(Button);t.overflowMode=TextOverflowModes.Overflow;float w=CabaretPauseMenu.Fit(Button,kit.Type)*scale;
            float room=Width-2*(chip?Rim:MinPad)-(chip?ChipW+4:0);Shrunk=false;var r=(RectTransform)Button.transform;
            if(w>room)
            {
                t.fontSize*=Mathf.Max(MinScale,room/w);Shrunk=true;w=t.GetPreferredValues(t.text).x*scale;
                if(w>room){t.overflowMode=TextOverflowModes.Ellipsis;w=room;}
                r.sizeDelta=new Vector2(w/scale,r.sizeDelta.y);
            }
            // The target spans the entire painted control, including the edges and toggle chip.
            // The template otherwise sizes its hit box to the word, making arrows hard to click.
            r.sizeDelta=new Vector2(Width/scale,Plate.Height/scale);
            if(chip)t.margin=new Vector4(Rim/scale,0,(ChipW+Rim+4)/scale,0);
            CabaretPauseMenu.Pin(r,new Vector3(x+r.pivot.x*Width,-y+(r.pivot.y-.5f)*Plate.Height,0));
            Plate.Fit(10f,-y);
            if(chip)
            {
                float cx=x+Width-Rim-ChipW+2,h=Plate.Height-6;DeskKit.Put(chip.rectTransform,cx,y-h/2,ChipW,h);
                DeskKit.Put(chipText.rectTransform,cx,y-h/2-6,ChipW,h+12);
            }
        }
        internal void Say(string label){DeskKit.Relabel(Button,label);Lay();}
        internal void Show(bool on){if(Shown!=on)kit.NavigationChanged=true;DeskKit.Enable(Button,on);if(chip){DeskKit.Show(chip,on);DeskKit.Show(chipText,on);}if(on)Lay();}
        internal bool Shown=>Button&&Button.gameObject.activeSelf;
        internal void Chip(string text,bool lit){if(!chip)return;DeskKit.Say(chipText,text);DeskKit.Tint(chip,lit?new Color(.20f,.55f,.28f,1):new Color(.16f,.17f,.20f,1));DeskKit.Tint(chipText,lit?new Color(.88f,1f,.90f,1):DeskKit.Dim);}
        internal void Frame()=>Plate.Frame();
    }

    /// A status badge: a small field lit in its tone with the word in it; sized to its word.
    internal sealed class KBadge
    {
        readonly Image edge,fill;internal readonly TextMeshProUGUI Text;readonly float height;
        internal KBadge(DeskKit kit,Transform parent,string name,float height=14,float size=KUi.MinType)
        {
            this.height=height;edge=DeskKit.Box(name,parent,0,0,10,height,Color.clear);fill=DeskKit.Box("Fill",edge.transform,1,1,8,height-2,Color.clear);
            Text=kit.Text("Badge",edge.transform,0,height/2,10,height-2,size,Color.white,TextAlignmentOptions.Center);
        }
        internal float Measure(string text)=>string.IsNullOrEmpty(text)?0:Mathf.Ceil(Text.GetPreferredValues(text).x)+10;
        /// Lays it with its left edge at x and its middle at y (parent's top-left units); returns its width (0: hidden).
        internal float Set(string text,Color tone,float x,float y)
        {
            bool on=!string.IsNullOrEmpty(text);DeskKit.Show(edge,on);if(!on)return 0;
            DeskKit.Say(Text,text);float w=Measure(text);
            DeskKit.Put(edge.rectTransform,x,y-height/2,w,height);DeskKit.Put(fill.rectTransform,1,1,w-2,height-2);
            DeskKit.Put(Text.rectTransform,0,-6,w,height+12);
            DeskKit.Tint(edge,new Color(tone.r,tone.g,tone.b,.55f));DeskKit.Tint(fill,new Color(tone.r*.22f,tone.g*.22f,tone.b*.22f,.95f));DeskKit.Tint(Text,Color.Lerp(tone,Color.white,.25f));
            return w;
        }
        internal void Hide()=>DeskKit.Show(edge,false);
        internal RectTransform Rect=>edge.rectTransform;
    }

    /// A key cap (B, V, 1–5) and what it does, side by side; returns the width taken.
    internal static class KKey
    {
        internal static float Cap(DeskKit kit,Transform parent,float x,float y,string key,string says,float size=12f)
        {
            var probe=kit.Text("Key cap text",parent,0,0,10,10,size,DeskKit.Ink,TextAlignmentOptions.Center);float kw=Mathf.Max(18,Mathf.Ceil(probe.GetPreferredValues(key).x)+10);
            var cap=KUi.Framed("Key cap",parent,x,y-9,kw,18,new Color(.13f,.14f,.18f,1),new Color(.62f,.66f,.74f,1));
            probe.transform.SetParent(cap.transform,false);probe.text=key;probe.fontStyle=FontStyles.Bold;DeskKit.Put(probe.rectTransform,0,-6,kw,30);
            var t=kit.Text("Key says",parent,x+kw+5,y,10,14,size,DeskKit.Dim);t.text=says;float sw=Mathf.Ceil(t.GetPreferredValues(says).x)+2;t.rectTransform.sizeDelta=new Vector2(sw,t.rectTransform.sizeDelta.y);
            return kw+5+sw;
        }
    }

    /// A window of rows over a longer list: a lead column (a number, a score), the row's words, its badges and its
    /// plated actions at the right. A press on a row outside its actions selects it; the selected row has a gold bar.
    internal sealed class KRows
    {
        internal struct Act{internal string Label;internal UnityAction Do;internal DeskPlate.Kind Look;internal float Width;internal bool Lit;}
        internal struct Item{internal string Key,Lead,Text,Detail;internal Color? Colour;internal (string text,Color tone)[] Badges;internal Act[] Acts;internal Action Select;internal bool Selected;/** The player's title, beside the name. */internal Titles.Title Title;}
        sealed class Row{internal RectTransform Rect;internal Image Shade,Bar;internal TextMeshProUGUI Lead,Text,Detail;internal List<KBadge> Badges=new List<KBadge>();internal List<KPlate> Plates=new List<KPlate>();internal string Shape;internal Item Item;internal Color Base;internal float Offset,Flash=-10;}
        /// (2.41) Rows that move (the queue reordered) slide from their old place; a row under the pointer is lit a little.
        internal bool Slide;readonly Dictionary<string,int> slot=new Dictionary<string,int>();
        readonly DeskKit kit;internal readonly RectTransform Area;readonly float w,rowH,leadW,textSize;readonly int visible;
        /// The row actions' plate: height and the word's scale (the desk's row class by default).
        internal float PlateH=KUi.RowH,PlateScale=KUi.RowScale;readonly List<Row> rows=new List<Row>();
        List<Item> items=new List<Item>();internal int From,Count;internal string Empty="";readonly TextMeshProUGUI empty,more;float wheelAt;
        internal KRows(DeskKit kit,Transform parent,string name,float x,float y,float w,int visible,float rowH,float leadW=0,float textSize=12f,bool showMore=true)
        {
            this.kit=kit;this.w=w;this.rowH=rowH;this.leadW=leadW;this.textSize=textSize;this.visible=visible;
            Area=DeskKit.Node(name,parent,x,y,w,visible*rowH);
            // The list's lines are drawn even where no row is yet (a table, not an empty hole); a row's own shade lies over its line.
            for(int i=0;i<visible;i++)DeskKit.Box("Line",Area,0,i*rowH+1,w,rowH-2,new Color(.6f,.72f,.9f,i%2==0?.035f:.015f));
            empty=kit.Text("Empty",Area,8,rowH/2,w-16,rowH-2,textSize,DeskKit.Dim);
            PadList.Make(Area,by=>{int was=From;From=Mathf.Clamp(From+by,0,Mathf.Max(0,Count-visible));if(From!=was)Fill();return From!=was;});
            if(showMore)more=kit.Text("More",Area,w-120,visible*rowH+7,120,11,KUi.MinType,DeskKit.Dim,TextAlignmentOptions.Right);
        }
        /// (2.41) A row lights up gold for a moment (the guest's chosen song as the ask lands).
        internal void FlashKey(string key){foreach(var r in rows)if(r.Rect&&r.Item.Key==key)r.Flash=Time.unscaledTime;}
        KPlate previous,next;
        TextMeshProUGUI range;
        internal void Pager(Transform parent,float right,float y)
        {
            previous=new KPlate(kit,parent,"←",()=>Page(-1),24,KUi.SectionScale,17);
            next=new KPlate(kit,parent,"→",()=>Page(1),24,KUi.SectionScale,17);
            previous.At(right-112,y);next.At(right-24,y);
            range=kit.Text("Page range",parent,right-87,y,62,14,KUi.MinType,DeskKit.Dim,TextAlignmentOptions.Center);
        }
        internal void Page(int direction)
        {
            From=Mathf.Clamp(From+direction*visible,0,Mathf.Max(0,Count-visible));
            Fill();
        }
        internal void Reveal(int index)
        {
            if(index<0||index>=Count||index>=From&&index<From+visible)return;
            From=Mathf.Clamp(index-visible/2,0,Mathf.Max(0,Count-visible));Fill();
        }
        internal void Set(List<Item> list){items=list;Count=list.Count;From=Mathf.Clamp(From,0,Mathf.Max(0,Count-visible));Fill();}
        void Fill()
        {
            DeskKit.Say(empty,Count==0?Empty:"");
            if(range)
            {
                previous.Show(From>0);next.Show(From+visible<Count);
                DeskKit.Say(range,Count>visible?(From+1)+"–"+Mathf.Min(Count,From+visible)+" / "+Count:"");
            }
            if(more)DeskKit.Say(more,Count>visible?(From+1)+"–"+Mathf.Min(Count,From+visible)+L.T(" из ")+Count:"");
            for(int i=0;i<visible;i++)
            {
                int at=From+i;if(at>=Count){if(i<rows.Count&&rows[i].Rect&&rows[i].Rect.gameObject.activeSelf){DeskKit.Show(rows[i].Rect,false);kit.NavigationChanged=true;}continue;}
                var item=items[at];string shape=string.Join("|",(item.Acts??new Act[0]).Select(a=>a.Width+":"+(int)a.Look));
                if(item.Detail!=null)shape+=":detail";
                while(rows.Count<=i)rows.Add(new Row());var row=rows[i];
                if(!row.Rect||row.Shape!=shape){Build(row,i,item,shape);kit.NavigationChanged=true;}
                else if(!row.Rect.gameObject.activeSelf)kit.NavigationChanged=true;
                // A row whose item stood elsewhere before slides from there (within a few rows; a new one flashes in).
                if(Slide&&KaraokeFx.Full&&item.Key!=null){if(slot.TryGetValue(item.Key,out int was)){if(was!=at)row.Offset=(Mathf.Clamp(was,From,From+visible-1)-at)*rowH;}else if(slot.Count>0)row.Flash=Time.unscaledTime;}
                DeskKit.Show(row.Rect,true);row.Item=item;if(item.Select!=null||item.Acts==null||item.Acts.Length==0)PadSpot.Make(row.Rect,null,new Vector2(5,rowH/2));Lay(row,i);
            }
            if(Slide){slot.Clear();for(int k=0;k<items.Count;k++)if(items[k].Key!=null)slot[items[k].Key]=k;if(items.Count==0)slot[""]=-1;}
        }
        void Build(Row row,int i,Item item,string shape)
        {
            if(row.Rect){DeskKit.Show(row.Rect,false);UnityEngine.Object.Destroy(row.Rect.gameObject);}
            row.Detail=null;row.Plates.Clear();row.Badges.Clear();row.Shape=shape;
            // «Quest row»: the name the release probes look rows up by; its first text is its words.
            row.Rect=DeskKit.Node("Quest row",Area,0,i*rowH,w,rowH);
            row.Shade=DeskKit.Box("Row shade",row.Rect,0,1,w,rowH-2,DeskKit.Panel);
            row.Text=kit.Text("Text",row.Rect,8+leadW,rowH/2,10,rowH-2,textSize,DeskKit.Ink);
            if(item.Detail!=null)row.Detail=kit.Text("Detail",row.Rect,8+leadW,rowH-8,10,12,KUi.MinType,DeskKit.Dim);
            row.Bar=DeskKit.Box("Selected",row.Rect,0,1,3,rowH-2,KUi.Gold);
            if(leadW>0){row.Lead=kit.Text("Lead",row.Rect,7,rowH/2,leadW-2,rowH-2,textSize,KUi.Gold);row.Lead.fontStyle=FontStyles.Bold;}
            float right=w-3;
            if(item.Acts!=null)foreach(var a in Enumerable.Reverse(item.Acts))
            {
                bool glyph=a.Width<=KUi.GlyphW;var p=new KPlate(kit,row.Rect,a.Label,a.Do,a.Width,glyph?Mathf.Max(PlateScale,KUi.SectionScale):PlateScale,PlateH,a.Look);
                p.At(right-a.Width,rowH/2);right-=a.Width+4;row.Plates.Insert(0,p);
            }
        }
        void Lay(Row row,int i)
        {
            var item=row.Item;
            row.Base=item.Selected?new Color(1f,.84f,.42f,.17f):new Color(.6f,.72f,.9f,i%2==0?.06f:.025f);DeskKit.Tint(row.Shade,row.Base);DeskKit.Show(row.Bar,item.Selected);
            if(row.Lead)DeskKit.Say(row.Lead,item.Lead??"");
            for(int k=0;k<row.Plates.Count&&item.Acts!=null&&k<item.Acts.Length;k++)
            {
                var p=row.Plates[k];var a=item.Acts[k];p.Say(a.Label);DeskKit.Rebind(p.Button,a.Do);bool lit=a.Lit;p.Plate.On=()=>lit;
            }
            float right=w-3-(item.Acts?.Sum(a=>a.Width+4)??0)-2;
            var badges=item.Badges??new (string,Color)[0];
            while(row.Badges.Count<badges.Length)row.Badges.Add(new KBadge(kit,row.Rect,"Badge"));
            float total=badges.Sum(b=>row.Badges[0].Measure(b.text)+4);float bx=right-total+4;
            for(int k=0;k<row.Badges.Count;k++){if(k>=badges.Length){row.Badges[k].Hide();continue;}bx+=row.Badges[k].Set(badges[k].text,badges[k].tone,bx,rowH/2)+4;}
            float left=8+leadW,space=Mathf.Max(10,right-total-6-left);
            DeskKit.Put(row.Text.rectTransform,left,-5,space,row.Detail?26:rowH+10);
            if(row.Detail)
            {
                DeskKit.Put(row.Detail.rectTransform,left,rowH-20,space,24);
                DeskKit.Say(row.Detail,item.Detail);
            }
            DeskKit.Say(row.Text,item.Text);DeskKit.Tint(row.Text,item.Colour??DeskKit.Ink);row.Text.fontStyle=item.Selected?FontStyles.Bold:FontStyles.Normal;TitleTag.Set(row.Text,item.Title);
        }
        internal void Frame()
        {
            if(!Area||!Area.gameObject.activeInHierarchy)return;
            previous?.Frame();next?.Frame();
            foreach(var r in rows)if(r.Rect&&r.Rect.gameObject.activeSelf)foreach(var p in r.Plates)p.Frame();
            // The slide and the hover light (cheap: only rows that move or change are written).
            float now=Time.unscaledTime,dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            for(int i=0;i<rows.Count;i++)
            {
                var r=rows[i];if(!r.Rect||!r.Rect.gameObject.activeSelf)continue;
                if(r.Offset!=0){r.Offset=Mathf.Abs(r.Offset)<.4f?0:r.Offset*Mathf.Exp(-dt/.11f);r.Rect.anchoredPosition=new Vector2(0,-(i*rowH+r.Offset));}
                bool over=KaraokeFx.On&&DeskKit.Over(r.Rect);float flash=Mathf.Clamp01(1-(now-r.Flash)/.6f);
                var c=r.Base;if(over)c=new Color(Mathf.Min(1,c.r+.1f),Mathf.Min(1,c.g+.08f),Mathf.Min(1,c.b+.04f),c.a+.07f);if(flash>0)c=Color.Lerp(c,new Color(1f,.84f,.42f,.32f),flash);
                DeskKit.Tint(r.Shade,c);
            }
            if(!DeskKit.Over(Area))return;
            float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
            if(Mathf.Abs(wheel)>.01f&&Count>visible&&Time.unscaledTime>=wheelAt){int was=From;From=Mathf.Clamp(From+(wheel>0?-1:1),0,Mathf.Max(0,Count-visible));wheelAt=Time.unscaledTime+.08f;if(From!=was)Fill();}
            if(!DeskKit.Pressed)return;
            foreach(var row in rows)
            {
                if(!row.Rect||!row.Rect.gameObject.activeSelf||!DeskKit.Over(row.Rect))continue;
                if(row.Plates.Any(p=>p.Shown&&DeskKit.Over((RectTransform)p.Button.transform)))break;
                if(row.Item.Select!=null){row.Item.Select();kit.Click();}
                break;
            }
        }
    }

    /// (2.30.3) What the release probe asks of a karaoke screen: labels cut, things overlapping, buttons with other than
    /// one frame. `which`: "desk", "card", "vote", "result".
    internal static class KaraokeUiCheck
    {
        internal static string Report(string which)
        {
            Transform root=which=="desk"?(QuestConsole.Shown?QuestConsole.Shown.KaraokeRoot:null):which=="card"?(UnityEngine.Object.FindObjectOfType<KaraokeCard>()?.transform)
                :GameObject.Find(which=="vote"?"Karaoke vote":which=="result"?"Karaoke result":"Karaoke singer")?.transform;
            if(!root)return which+": not shown";
            var texts=root.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>t.isActiveAndEnabled&&!string.IsNullOrWhiteSpace(t.text)&&t.color.a>.05f&&t.transform.lossyScale.y>1e-4f).ToList();
            var cut=new List<string>();int data=0;var small=new List<string>();
            foreach(var t in texts)
            {
                t.ForceMeshUpdate();bool truncated=t.isTextTruncated||t.overflowMode==TextOverflowModes.Ellipsis&&t.textInfo!=null&&t.textInfo.characterCount>0&&t.GetPreferredValues(t.text).x>t.rectTransform.rect.width+.5f;
                // A row's own words are data (a long title); counted apart, not a cut label.
                if(truncated){if(t.name=="Text"&&t.transform.parent&&t.transform.parent.name=="Quest row")data++;else cut.Add(t.name+"«"+Short(t.text)+"»");}
                float pts=t.fontSize*t.transform.lossyScale.y/Mathf.Max(1e-5f,root.lossyScale.y);if(which!="vote"&&which!="result"&&pts<KUi.MinType-.3f&&!t.GetComponentInParent<MenuButton>())small.Add(t.name+"«"+Short(t.text)+"» "+pts.ToString("0.0"));
            }
            // One frame per button: each shown button has exactly one plate edge.
            var buttons=root.GetComponentsInChildren<MenuButton>(false).Where(b=>b.gameObject.activeInHierarchy).ToList();
            var frames=buttons.Where(b=>b.transform.Cast<Transform>().Count(c=>c.name=="Plate edge"&&c.gameObject.activeSelf)!=1).Select(b=>DeskKit.Label(b)).ToList();
            // Overlaps: plates with each other, and words (drawn bounds) with plates they don't belong to.
            var boxes=new List<(string name,Rect r,Transform owner)>();
            foreach(var b in buttons){var e=b.transform.Cast<Transform>().FirstOrDefault(c=>c.name=="Plate edge");if(e)boxes.Add(("plate "+DeskKit.Label(b),Screen((RectTransform)e),b.transform));}
            var words=new List<(string name,Rect r,Transform owner)>();
            foreach(var t in texts){if(t.GetComponentInParent<MenuButton>())continue;var r=Drawn(t);if(r.width>0)words.Add((t.name+"«"+Short(t.text)+"»",r,t.transform));}
            var over=new List<string>();
            for(int i=0;i<boxes.Count;i++)for(int j=i+1;j<boxes.Count;j++)if(Hit(boxes[i].r,boxes[j].r))over.Add(boxes[i].name+" × "+boxes[j].name);
            // (A toggle's chip stands inside its own plate by design.)
            foreach(var t in words)foreach(var b in boxes)if(!t.name.StartsWith("Chip text")&&Hit(t.r,b.r))over.Add(t.name+" × "+b.name);
            for(int i=0;i<words.Count;i++)for(int j=i+1;j<words.Count;j++)if(Hit(words[i].r,words[j].r))over.Add(words[i].name+" × "+words[j].name);
            return which+": texts "+texts.Count+" buttons "+buttons.Count+" cut "+cut.Count+(cut.Count>0?" ("+string.Join(", ",cut.Take(6))+")":"")+" data-ellipsis "+data
                +" small "+small.Count+(small.Count>0?" ("+string.Join(", ",small.Take(6))+")":"")+" frames "+frames.Count+(frames.Count>0?" ("+string.Join(", ",frames.Take(6))+")":"")
                +" overlaps "+over.Count+(over.Count>0?" ("+string.Join(", ",over.Take(8))+")":"");
        }
        static string Short(string s){s=System.Text.RegularExpressions.Regex.Replace(s??"","<[^>]+>","");return s.Length>24?s.Substring(0,24)+"…":s;}
        static bool Hit(Rect a,Rect b){var c=Rect.MinMaxRect(Mathf.Max(a.xMin,b.xMin),Mathf.Max(a.yMin,b.yMin),Mathf.Min(a.xMax,b.xMax),Mathf.Min(a.yMax,b.yMax));return c.width>1&&c.height>1;}
        static Rect Screen(RectTransform r){var c=new Vector3[4];r.GetWorldCorners(c);var cam=r.GetComponentInParent<Canvas>()?.worldCamera;Vector2 a=RectTransformUtility.WorldToScreenPoint(cam,c[0]),b=RectTransformUtility.WorldToScreenPoint(cam,c[2]);return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));}
        static Rect Drawn(TextMeshProUGUI t)
        {
            var info=t.textInfo;if(info==null||info.characterCount==0)return new Rect();
            float x0=float.MaxValue,y0=float.MaxValue,x1=float.MinValue,y1=float.MinValue;bool any=false;
            for(int i=0;i<info.characterCount;i++){var c=info.characterInfo[i];if(!c.isVisible)continue;any=true;x0=Mathf.Min(x0,c.bottomLeft.x);y0=Mathf.Min(y0,c.bottomLeft.y);x1=Mathf.Max(x1,c.topRight.x);y1=Mathf.Max(y1,c.topRight.y);}
            if(!any)return new Rect();var cam=t.canvas?t.canvas.worldCamera:null;
            Vector2 a=RectTransformUtility.WorldToScreenPoint(cam,t.transform.TransformPoint(new Vector3(x0,y0,0))),b=RectTransformUtility.WorldToScreenPoint(cam,t.transform.TransformPoint(new Vector3(x1,y1,0)));
            return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
        }
    }
}
