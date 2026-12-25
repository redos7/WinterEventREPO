using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    /// The host's titles for players (the world's player_titles.rs): `stage_roles.titles` = [[actor, name, title, colour], …],
    /// actor 0 for somebody who has left but still stands on a board; `title_notes` for the notice. A world without
    /// "player_titles" has none and everything here stays empty. The world cleans the words; what could be markup is taken
    /// out here again, and a title is only ever drawn by a label that reads no markup, or inside noparse.
    internal static class Titles
    {
        internal const int Most=24;
        internal static readonly Color[] Colours={new Color(1f,.84f,.46f),new Color(.73f,.86f,.95f),new Color(.63f,.88f,.72f),new Color(.95f,.68f,.75f),new Color(.79f,.71f,.96f),new Color(.95f,.71f,.50f)};
        internal sealed class Title{internal string Text;internal int Colour;internal Color Tint=>Colours[Colour];}
        internal static bool Supported=>NativeCabaretClient.Implements("player_titles");
        static JToken seen;static readonly Dictionary<int,(string name,Title title)> here=new Dictionary<int,(string,Title)>();static readonly Dictionary<string,Title> away=new Dictionary<string,Title>();
        static void Pull()
        {
            var rows=NativeCabaretClient.World?["stage_roles"]?["titles"];if(ReferenceEquals(rows,seen))return;
            seen=rows;here.Clear();away.Clear();if(!(rows is JArray list))return;
            foreach(var r in list.OfType<JArray>())
            {
                if(r.Count<4||r[0].Type!=JTokenType.Integer||r[3].Type!=JTokenType.Integer)continue;
                string text=Clean((string)r[2]),name=(string)r[1]??"";int actor=(int)r[0],colour=(int)r[3];if(text.Length==0)continue;
                var title=new Title{Text=text,Colour=colour>=0&&colour<Colours.Length?colour:0};
                if(actor>0)here[actor]=(name,title);else if(!away.ContainsKey(name))away[name]=title;
            }
        }
        /// The title of somebody in the room.
        internal static Title Of(int actor){Pull();return here.TryGetValue(actor,out var t)?t.title:null;}
        /// Of a line on a board: whoever it names, in the room or gone (a connection's number may be somebody else's by now).
        internal static Title Of(int actor,string name)
        {
            Pull();if(here.TryGetValue(actor,out var t)&&(name==null||t.name==name))return t.title;
            return name!=null&&away.TryGetValue(name,out var gone)?gone:null;
        }
        /// What a title may be made of, as the world has it (player_titles.rs title_char).
        static bool Allowed(char c)=>c>=' '&&c<='~'&&c!='<'&&c!='>'&&c!='\\'||c>='\u00c0'&&c<='\u017f'&&c!='×'&&c!='÷'||c>='\u0400'&&c<='\u045f'||c=='\u0490'||c=='\u0491'||"«»„“”‘’–—…№·•°×★☆♥♪".IndexOf(c)>=0;
        /// What was typed or pasted, as far as it may stand (a space at the end stays while one types).
        internal static string Typed(string raw)=>Line(raw,Most);
        internal static string Line(string raw,int most)
        {
            var b=new StringBuilder();
            foreach(char any in (raw??"").Normalize(NormalizationForm.FormC))
            {
                char c=char.IsWhiteSpace(any)?' ':any;if(!Allowed(c)||c==' '&&(b.Length==0||b[b.Length-1]==' '))continue;
                b.Append(c);if(b.Length>=most)break;
            }
            return b.ToString();
        }
        /// Any line of the host's for everybody (a question, an answer), as the world cleans it: no markup, whatever it says.
        internal static string Plain(string raw){var b=new StringBuilder();foreach(char c in raw??"")if(Allowed(c))b.Append(c);return b.ToString();}
        internal static string Clean(string raw)=>Typed(raw).TrimEnd();
        /// Cut to `most` letters; nothing at all when hardly a word would be left.
        internal static string Cut(Title t,int most)=>t==null||most<5&&t.Text.Length>most?"":t.Text.Length<=most?t.Text:t.Text.Substring(0,most-1).TrimEnd()+"…";
        /// For a line that has colours of its own: the title after the name, smaller, in its colour.
        internal static string Inline(Title t,int most,int percent=68)
        {
            string text=Cut(t,most);return text.Length==0?"":" <size="+percent+"%><color=#"+ColorUtility.ToHtmlStringRGB(t.Tint)+"><noparse>"+text+"</noparse></color></size>";
        }

        // ---- a word to whoever got one
        static readonly HashSet<ulong> told=new HashSet<ulong>();
        internal static string LastNotice;internal static float LastNoticeAt=-100;
        internal static void Notices()
        {
            if(!(NativeCabaretClient.World?["title_notes"] is JArray notes)||notes.Count==0)return;
            ulong tick=NativeCabaretClient.FestiveTick;int me=CabaretNetwork.Actor;
            foreach(var n in notes)
            {
                // (With the tick: a world started anew counts from one again.)
                ulong id=(ulong?)n["id"]??0;if(!told.Add(((ulong?)n["tick"]??0)*4096+id))continue;
                // Seen late (the hall just loaded): no news any more.
                if(tick>((ulong?)n["tick"]??0)+(ulong)(NativeCabaretClient.TickHz*3)||(int?)n["actor"]!=me||(int?)n["by"]==me)continue;
                string text=Clean((string)n["title"]);
                LastNotice=text.Length>0?L.T("Ведущий дал вам титул: ")+text:L.T("Ведущий снял ваш титул");LastNoticeAt=Time.unscaledTime;
                Debug.Log("[Native Cabaret] TITLE notice (note "+id+"): "+LastNotice);
                NoticeCards.Show(text.Length>0?NoticeIcon.Title:NoticeIcon.Untitled,text.Length>0?L.T("Ведущий дал вам титул: ").TrimEnd(':',' '):LastNotice,text,key:"title");
            }
            if(told.Count>256)told.Clear();
        }
    }

    /// A title beside a name on one line: a label of its own, a little smaller, in its colour, in what room the name leaves.
    /// The name keeps its place and size; the title is cut, and gone when hardly a letter would show. A name set in the
    /// middle stands there together with its title.
    internal sealed class TitleTag:MonoBehaviour
    {
        const float Least=26;
        TextMeshProUGUI name,title;string wasName,wasTitle;float wasWidth,wasSize;
        /// `most`: the room for both when the label itself is wider than what it stands on.
        internal static void Set(TextMeshProUGUI label,Titles.Title t,float scale=.80f,float most=float.MaxValue)
        {
            if(!label)return;var tag=label.GetComponent<TitleTag>();
            if(!tag){if(t==null)return;tag=label.gameObject.AddComponent<TitleTag>();tag.name=label;tag.Make();}
            tag.Lay(t,scale,most);
        }
        /// Drawn at all now, and whole: for the release probe.
        internal static (bool shown,bool cut,string text) State(TextMeshProUGUI label){var tag=label?label.GetComponent<TitleTag>():null;return tag&&tag.title.gameObject.activeSelf?(true,tag.title.isTextTruncated,tag.title.text):(false,false,"");}
        void Make()
        {
            title=new GameObject("Title",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();title.gameObject.layer=gameObject.layer;title.transform.SetParent(transform,false);
            title.font=name.font;title.fontSharedMaterial=name.fontSharedMaterial;title.raycastTarget=false;title.richText=title.parseCtrlCharacters=false;title.margin=Vector4.zero;
            title.textWrappingMode=TextWrappingModes.NoWrap;title.overflowMode=TextOverflowModes.Ellipsis;title.alignment=TextAlignmentOptions.MidlineLeft;
            var r=title.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,.5f);
        }
        void Lay(Titles.Title t,float scale,float most)
        {
            string text=t?.Text??"";float full=name.rectTransform.rect.width,width=Mathf.Min(full,most),size=name.fontSize;
            if(t!=null)DeskKit.Tint(title,t.Tint);
            if(wasName==name.text&&wasTitle==text&&Mathf.Abs(wasWidth-width)<.1f&&Mathf.Abs(wasSize-size)<.01f)return;
            wasName=name.text;wasTitle=text;wasWidth=width;wasSize=size;
            bool middle=(name.horizontalAlignment&HorizontalAlignmentOptions.Center)!=0;
            if(middle)name.margin=Vector4.zero;name.ForceMeshUpdate(true);
            float own=name.textInfo.characterCount>0?Mathf.Ceil(name.textBounds.size.x)+1:0,gap=size*.42f,room=width-own-gap;
            title.fontSize=size*scale;float wants=text.Length>0?Mathf.Ceil(title.GetPreferredValues(text).x)+2:0,w=Mathf.Min(wants,room);
            bool on=text.Length>0&&name.text.Length>0&&(w>=wants||w>=Least);
            if(middle)name.margin=on?new Vector4(0,0,w+gap,0):Vector4.zero;
            DeskKit.Show(title,on);if(!on)return;
            title.text=text;var r=title.rectTransform;r.sizeDelta=new Vector2(w,0);r.anchoredPosition=new Vector2(middle?(full-(own+gap+w))/2+own+gap:own+gap,0);
        }
    }
}
