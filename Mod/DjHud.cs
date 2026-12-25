using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The DJ's HUD: what the DJ needs whenever the desk's page is not up, at the desk or away from it. (2.30, owner: «красивее
    // и удобнее») One compact panel in the desk's look (DeskKit's palette, lit state plates and badges), on a dark
    // half-clear backing so it reads over the bright hall and the dark garden alike, at the screen's right edge above the
    // game's slots: clear of health and energy (top left), the host's hushed-hall badge (top right), chat (bottom left) and
    // the prompt (bottom middle). From the top: the state (В ЭФИРЕ / ПАУЗА / ТИШИНА / НЕ ЗА ПУЛЬТОМ) on a lit plate and
    // the time left, the largest type; the title on one line, cut with «…», as written (not in capitals); the progress
    // line with elapsed / length; what comes next, or why the hall hears nothing; a small meter with the limiter's and
    // the peak's lamps and the microphone's badge; the hall's light scene and music reaction, small; the keys that count
    // where the DJ stands, as small key caps (the stage roles' help line is not drawn while one is the DJ). With nothing
    // on a deck the panel keeps only the state, the reason, the microphone and the keys. The canvas is the stage roles'
    // own (scaled by its height: a 720-line screen's units), nothing new: one backing, ~30 images and texts.
    // Capitals (plates, badges, key caps) are in the game's HUD face, the prompt's (its Cyrillic completed as before);
    // the title and the small lines in the stock menu face the desk uses, which has small letters.
    internal sealed class DjHud
    {
        internal const float Width=300,Edge=20,Bottom=150,Pad=8,Scale=1.45f;
        const string Cyrillic="АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя"; // loc:keep (glyph set)
        static readonly AccessTools.FieldRef<MenuManager,MenuPage> Page=AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static readonly Color Ink=DeskKit.Ink,Dim=DeskKit.Dim,Gold=DeskKit.Gold,Hot=DeskKit.Hot,Go=DeskKit.Go,OnPlate=new Color(.06f,.07f,.10f,1),LampOff=new Color(.30f,.33f,.40f,1),LampWord=new Color(.45f,.48f,.53f,1),
            Backing=new Color(.04f,.05f,.08f,.80f),BackingIdle=new Color(.04f,.05f,.08f,.62f),Edged=new Color(.55f,.68f,.9f,.28f),Unlit=new Color(.16f,.18f,.23f,1),Track=new Color(.20f,.23f,.30f,1);
        readonly GameObject root;readonly RectTransform rootRect;readonly TMP_FontAsset font,words;readonly Material material;
        readonly TextMeshProUGUI keys,state,left,title,time,next,lights,mic,limitText,peakText,check;
        readonly Image back,edge,statePlate,onAir,progressTrack,progressFill,meterTrack,meterLoud,meterFill,meterHold,limitPlate,peakPlate,micPlate;
        readonly List<(Image cap,TextMeshProUGUI key,TextMeshProUGUI word)> caps=new List<(Image,TextMeshProUGUI,TextMeshProUGUI)>();string capsFor;
        // The help line as the stage roles made it, given back when the role is no longer the DJ's.
        readonly bool keysWere;bool own;
        float shown,held,heldAt,checkUntil;string layoutFor;
        internal static string Says{get;private set;}="";
        internal static string Fonts{get;private set;}="";
        internal static string Sizes{get;private set;}="";
        static DjHud current;
        // Type sizes in the canvas's units (a 720-line screen's pixels).
        const float LeftSize=24,TitleSize=17,SmallSize=13,TinySize=11.5f,MeterW=96;

        internal DjHud(TextMeshProUGUI help)
        {
            current=this;keys=help;keysWere=help.enabled;
            var prompt=ItemInfoUI.instance?ItemInfoUI.instance.GetComponent<TextMeshProUGUI>():null;font=Alphabet(prompt?prompt.font:help.font);material=prompt?prompt.fontSharedMaterial:null;
            // The desk's face (the stock menu's: the buttons' words), for the lines with small letters.
            var menuWord=Resources.FindObjectsOfTypeAll<MenuButton>().Select(b=>b?b.GetComponentInChildren<TextMeshProUGUI>(true):null).FirstOrDefault(t=>t&&t.font);
            words=menuWord?menuWord.font:font;
            Sizes="time left "+LeftSize+", title "+TitleSize+", lines "+SmallSize+", keys and lamps "+TinySize+" (units of a 720-line screen); faces: "+(font?font.name:"none")+" / "+(words?words.name:"none");
            Debug.Log("[Starlight Cabaret] DJ HUD: "+Sizes+" | "+Fonts);
            root=new GameObject("DJ level",typeof(RectTransform));root.layer=5;root.transform.SetParent(help.transform.parent,false);
            rootRect=(RectTransform)root.transform;rootRect.anchorMin=rootRect.anchorMax=rootRect.pivot=new Vector2(1,0);rootRect.anchoredPosition=new Vector2(-Edge,Bottom);
            // Laid in its own units, drawn 1.45 times larger (readable at 960x540).
            rootRect.localScale=Vector3.one*Scale;rootRect.sizeDelta=new Vector2(Width,10);
            edge=Box("Edge",0,0,Width,10,Edged);back=Box("Backing",1,1,Width-2,8,Backing);
            statePlate=Box("State plate",Pad,0,96,18,Unlit);onAir=Box("On air",Pad,0,96,18,Go);
            state=Text("State",Pad,0,96,18,TinySize+.5f,OnPlate,TextAlignmentOptions.Center,font);
            left=Text("Left",Width-Pad-120,0,120,26,LeftSize,Gold,TextAlignmentOptions.Right,font);
            title=Text("Title",Pad,0,Width-2*Pad,20,TitleSize,Ink,TextAlignmentOptions.Left,words);
            progressTrack=Box("Progress",Pad,0,Width-2*Pad,3,Track);progressFill=Box("Progress fill",Pad,0,0,3,Gold);
            time=Text("Time",Pad,0,Width-2*Pad,14,TinySize,Dim,TextAlignmentOptions.Left,words);
            next=Text("Next",Pad,0,Width-2*Pad,16,SmallSize,Dim,TextAlignmentOptions.Left,words);
            meterTrack=Box("Level track",Pad,0,MeterW,6,Track);meterLoud=Box("Level loud",Pad+MeterW*Mathf.InverseLerp(-54,0,-6),0,MeterW*(1-Mathf.InverseLerp(-54,0,-6)),6,new Color(.38f,.10f,.08f,1));
            meterFill=Box("Level",Pad,0,0,6,Go);meterHold=Box("Level peak",Pad,0,2,10,new Color(1f,.95f,.8f,1));
            // (2.30.1, owner) Lamps as on the desk, not plates: a small dot and its word, lit amber (limiter) / red (peak).
            limitPlate=Box("Limiter lamp",Pad+MeterW+6,0,8,8,LampOff);limitText=Text("Limiter",Pad+MeterW+17,0,44,14,TinySize-1,LampWord,TextAlignmentOptions.MidlineLeft,font);
            peakPlate=Box("Peak lamp",Pad+MeterW+66,0,8,8,LampOff);peakText=Text("Peak",Pad+MeterW+77,0,30,14,TinySize-1,LampWord,TextAlignmentOptions.MidlineLeft,font);
            micPlate=Box("Mic plate",Width-Pad-80,0,80,16,Unlit);mic=Text("Mic",Width-Pad-80,0,80,16,TinySize,Ink,TextAlignmentOptions.Center,font);
            lights=Text("Lights",Pad,0,Width-2*Pad,14,TinySize,Dim,TextAlignmentOptions.Left,words);
            // The alphabet line the probe has drawn (above the panel while it is asked for).
            check=Text("Glyph check",0,0,Width,26,20,Color.white,TextAlignmentOptions.Right,font);check.gameObject.SetActive(false);
            root.SetActive(false);
        }
        static void Fill(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}

        /// The prompt's face itself (its glyphs are in its atlas; it cannot load its font file in the game to make more,
        /// so neither a copy nor a new instance of it can draw them), with every Cyrillic letter: the letters it lacks are
        /// drawn by TMP's own fallback chain (the face's list, then TMP's global fallbacks and default face) when that has
        /// them; if not, a face the game ships with the whole alphabet (found by its character table) joins the face's
        /// fallbacks, which draws only letters that would otherwise not draw at all.
        internal static TMP_FontAsset Alphabet(TMP_FontAsset face)
        {
            if(!face)return face;
            var lacking=Cyrillic.Where(c=>!face.HasCharacter(c,false,false)).ToArray();
            if(lacking.Length==0){Fonts="the prompt's face "+face.name+" has the whole alphabet";return face;}
            var chain=new List<TMP_FontAsset>();if(face.fallbackFontAssetTable!=null)chain.AddRange(face.fallbackFontAssetTable);
            try{if(TMP_Settings.fallbackFontAssets!=null)chain.AddRange(TMP_Settings.fallbackFontAssets);if(TMP_Settings.defaultFontAsset)chain.Add(TMP_Settings.defaultFontAsset);}catch(System.Exception){}
            // (Looked up, never added: a face that cannot load its file would only log errors trying.)
            var cover=chain.FirstOrDefault(f=>f&&lacking.All(c=>f.HasCharacter(c,false,false)));
            if(cover){Fonts="the prompt's face "+face.name+" lacks «"+new string(lacking)+"»; TMP's own fallback "+cover.name+" draws them";return face;}
            var all=Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f=>f&&f!=face).ToArray();
            var whole=all.FirstOrDefault(f=>f.atlasPopulationMode==AtlasPopulationMode.Static&&f.HasCharacters(Cyrillic,out uint[] _,false,false))??all.FirstOrDefault(f=>f.HasCharacters(Cyrillic,out uint[] _,false,false));
            if(whole){var list=new List<TMP_FontAsset>{whole};if(face.fallbackFontAssetTable!=null)list.AddRange(face.fallbackFontAssetTable.Where(f=>f&&f!=whole));face.fallbackFontAssetTable=list;}
            Fonts="the prompt's face "+face.name+" lacks «"+new string(lacking)+"»; "+(whole?whole.name+" joins its fallbacks":"left to TMP's own fallback chain ("+string.Join(", ",chain.Where(f=>f).Select(f=>f.name))+")")+" (of "+all.Length+" faces)";
            return face;
        }


        TextMeshProUGUI Text(string name,float x,float y,float width,float height,float size,Color colour,TextAlignmentOptions align,TMP_FontAsset face,Transform parent=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent?parent:root.transform,false);var t=go.GetComponent<TextMeshProUGUI>();
            if(face)t.font=face;if(face==font&&material)t.fontSharedMaterial=material;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.richText=false;t.alignment=align;t.textWrappingMode=TextWrappingModes.NoWrap;t.margin=Vector4.zero;
            // Middle by the line (TMP's own vertical middle), not drawn beyond its box: a long line is shortened in Set.
            t.verticalAlignment=VerticalAlignmentOptions.Middle;t.overflowMode=TextOverflowModes.Overflow;Place(t.rectTransform,x,y,width,height);return t;
        }
        Image Box(string name,float x,float y,float width,float height,Color colour,Transform parent=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.layer=5;go.transform.SetParent(parent?parent:root.transform,false);var image=go.GetComponent<Image>();image.color=colour;image.raycastTarget=false;
            Place((RectTransform)go.transform,x,y,width,height);return image;
        }
        static void Place(RectTransform r,float x,float y,float width,float height){r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(width,height);}
        static void At(Graphic g,float y){var r=g.rectTransform;if(Mathf.Abs(r.anchoredPosition.y-y)>.01f)r.anchoredPosition=new Vector2(r.anchoredPosition.x,y);}
        static void Show(Component c,bool on){if(c&&c.gameObject.activeSelf!=on)c.gameObject.SetActive(on);}
        // In the HUD face: capitals, as the game's prompt; marks the face has nowhere put as the nearest it has.
        string Caps(string s)
        {
            s=(s??"").ToUpperInvariant();if(!font)return s;var b=new StringBuilder(s.Length);
            foreach(char c in s){if(char.IsLetterOrDigit(c)||c==' '||font.HasCharacter(c,true)){b.Append(c);continue;}b.Append(c=='•'||c=='·'?"|":c=='—'||c=='–'||c=='−'?"-":c=='…'?"...":c=='«'||c=='»'?"\"":c.ToString());}
            return b.ToString();
        }
        /// A line set, shortened with «…» when it is wider than its box (measured, not counted).
        static void Set(TextMeshProUGUI t,string s)
        {
            s=s??"";if(t.text==s)return;
            float room=t.rectTransform.rect.width;if(room>0&&s.Length>0&&t.GetPreferredValues(s).x>room){string cut=s;while(cut.Length>2&&t.GetPreferredValues(cut+"…").x>room)cut=cut.Substring(0,cut.Length-1);s=cut.TrimEnd()+"…";}
            if(t.text!=s)t.text=s;
        }
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}

        void Take(){own=true;keys.enabled=false;}
        void Give(){own=false;keys.enabled=keysWere;}

        /// The keys that count where the DJ stands, as key caps: from the role's own help line (its words translated
        /// already): «[E] пульт · [F] отойти …», the role's name before the first key left out.
        void Keys(string help)
        {
            if(help==capsFor)return;capsFor=help;
            foreach(var c in caps){Object.Destroy(c.cap.gameObject);Object.Destroy(c.key.gameObject);Object.Destroy(c.word.gameObject);}caps.Clear();
            var items=help.Split('\n','·').Select(x=>x.Trim()).Where(x=>x.IndexOf('[')>=0).Select(x=>x.Substring(x.IndexOf('['))).ToList();
            float x=Pad,room=Width-Pad;
            foreach(var item in items)
            {
                int close=item.IndexOf(']');if(close<0)continue;string key=item.Substring(1,close-1).Trim(),word=item.Substring(close+1).Trim();
                var k=Text("Key cap text",0,0,10,14,TinySize-1,Ink,TextAlignmentOptions.Center,font);k.text=Caps(key);float kw=Mathf.Ceil(k.GetPreferredValues(k.text).x)+8;
                var w=Text("Key word",0,0,10,14,TinySize,Dim,TextAlignmentOptions.Left,words);w.text=word;float ww=Mathf.Ceil(w.GetPreferredValues(word).x);
                if(x+kw+3+ww>room){Object.Destroy(k.gameObject);Object.Destroy(w.gameObject);break;}
                var cap=Box("Key cap",x,0,kw,14,Unlit);k.transform.SetAsLastSibling();
                Place(k.rectTransform,x,0,kw,14);Place(w.rectTransform,x+kw+3,0,ww+2,14);caps.Add((cap,k,w));x+=kw+3+ww+10;
            }
            layoutFor=null;
        }

        /// The rows from the bottom up, only those shown: the panel grows and shrinks with them.
        void Lay(bool track,bool lit)
        {
            string key=track+"|"+lit+"|"+caps.Count;if(key==layoutFor)return;layoutFor=key;
            float y=Pad;
            foreach(var c in caps){At(c.cap,y);At(c.key,y);At(c.word,y);}if(caps.Count>0)y+=14+6;
            Show(lights,lit);if(lit){At(lights,y);y+=14+3;}
            foreach(var g in new Graphic[]{meterTrack,meterLoud,meterFill})At(g,y+5);At(meterHold,y+3);At(limitPlate,y+4);At(limitText,y+1);At(peakPlate,y+4);At(peakText,y+1);At(micPlate,y);At(mic,y);y+=16+4;
            At(next,y);y+=16+2;
            foreach(var g in new Component[]{title,time,progressTrack,progressFill})Show(g,track);
            if(track){At(time,y);y+=14+1;At(progressTrack,y);At(progressFill,y);y+=3+4;At(title,y);y+=20+2;}
            At(statePlate,y+4);At(onAir,y+4);At(state,y+4);At(left,y);y+=26+Pad-2;
            At(check,y+4);
            rootRect.sizeDelta=new Vector2(Width,y);edge.rectTransform.sizeDelta=new Vector2(Width,y);back.rectTransform.sizeDelta=new Vector2(Width-2,y-2);
        }

        /// Draws `line` in the HUD's type above the head for a few seconds and says which characters did not draw: those
        /// the face and its fallbacks lack, and any TMP reported missing while it made the line (none is the answer).
        internal static string GlyphCheck(string line)
        {
            var hud=current;if(hud==null||!hud.check)return "no HUD";
            var missing=new List<string>();void Missing(int unicode,int index,string text,TMP_FontAsset face,TMP_Text component){if(component==hud.check)missing.Add("«"+char.ConvertFromUtf32(unicode)+"» (TMP)");}
            hud.check.gameObject.SetActive(true);hud.checkUntil=Time.unscaledTime+4;
            TMP_Text.OnMissingCharacter+=Missing;
            try{hud.check.text=line;hud.check.ForceMeshUpdate(true);}finally{TMP_Text.OnMissingCharacter-=Missing;}
            // (What TMP draws is the answer: its missing-character report and the characters it drew. A table lookup would
            // not see TMP's global fallbacks.)
            var info=hud.check.textInfo;for(int i=0,j=0;i<info.characterCount&&j<line.Length;i++,j++){var c=info.characterInfo[i];if(c.character!=line[j])missing.Add("«"+line[j]+"» drawn as «"+c.character+"»");}
            var drawn=Enumerable.Range(0,info.characterCount).Select(i=>info.characterInfo[i]).Where(c=>c.isVisible&&c.fontAsset).ToArray();
            string borrowed=new string(drawn.Where(c=>c.fontAsset!=hud.font).Select(c=>c.character).Distinct().ToArray());
            return (missing.Count==0?"all drawn":"missing "+string.Join(", ",missing.Distinct()))+" | from the fallback «"+borrowed+"» | faces used: "+string.Join(", ",drawn.Select(c=>c.fontAsset.name).Distinct());
        }


        /// Every frame, from the stage roles: `dj` the player has the DJ's role.
        internal void Frame(bool dj)
        {
            if(!dj){if(own)Give();if(root.activeSelf)root.SetActive(false);Says="";return;}
            if(!own)Take();
            bool show=NativeCabaretClient.Viewing&&!DjDesk.Shown&&!(MenuManager.instance&&Page(MenuManager.instance));
            if(root.activeSelf!=show)root.SetActive(show);if(keys.enabled)keys.enabled=false;if(!show){Says="";return;}
            if(check.gameObject.activeSelf&&Time.unscaledTime>checkUntil)check.gameObject.SetActive(false);
            var m=DjMixer.Live;bool desk=DjDeck.KeysActive,playing=m!=null&&m.Playing;int live=DjDeck.Live;var deck=m!=null?m[live]:null;var side=DjDeck.Sides[live];var voice=NativeCabaretVoice.Current;
            bool track=deck!=null&&deck.Clip&&deck.Length>0&&side.Track!=null&&(playing||desk);
            Keys(StarlightCabaret.Pad.On?"["+StarlightCabaret.Pad.Name(PadKey.Use)+"] "+L.T("пульт")+" · ["+StarlightCabaret.Pad.Word("dpad/down")+"] "+L.T("все действия"):desk?L.T("Диджей: ")+"["+CabaretPlugin.DeskKey+"] "+L.T("пульт · [F] отойти\n[Пробел] пуск/пауза · [N] далее\n[M] микрофон\n[Стрелки] кроссфейдер / музыка"):L.T("Диджей: ")+RoleDesk.Hint("dj")+L.T(" · [F] за пульт"));
            bool lit=DjLights.Shown;Lay(track,lit);
            // The state: on the air (the voice is going out) green; paused at the desk grey; nothing playing dim; away gold.
            bool air=voice&&voice.Transmitting;
            string says=air?L.T("В эфире"):!desk?L.T("Не за пультом"):track?L.T("Пауза"):L.T("тишина");
            Set(state,Caps(says));Show(onAir,air);DeskKit.Tint(statePlate,!desk?Gold:Unlit);state.color=air||!desk?OnPlate:Ink;
            DeskKit.Tint(back,playing?Backing:BackingIdle);
            float at=track?(float)deck.Seconds:0;
            Set(left,track?"−"+Clock(deck.Length-at):"");left.color=playing&&track&&deck.Length-at<15?Hot:Gold;
            if(track)
            {
                Set(title,DjDeck.Name(live)+" · "+side.Track.Title);title.color=playing?Ink:Dim;
                Set(time,Clock(at)+" / "+Clock(deck.Length));
                ((RectTransform)progressFill.transform).sizeDelta=new Vector2((Width-2*Pad)*Mathf.Clamp01(at/deck.Length),3);DeskKit.Tint(progressFill,playing?Go:Gold);
            }
            // What comes next, or why the hall hears nothing.
            Set(next,desk||playing?DjDeck.NextLine():!desk&&deck!=null&&deck.Clip?L.T("Музыка остановлена — подойдите к пульту"):DjDeck.Queue.Count>0?L.T("В очереди: ")+DjDeck.Queue.Count:StarlightCabaret.Pad.Hint(L.T("Ничего не играет — [E] пульт")));
            // The microphone's badge: talking (the music ducked) lit green, on outlined, off or none grey.
            bool hostTalks=desk&&m!=null&&m.HostDucking&&!m.Talking,talking=desk&&m!=null&&m.Talking;
            string micSays=hostTalks?L.T("Ведущий говорит"):desk&&m!=null?(!m.MicOn?L.T("Микрофон выкл"):talking?L.T("Говорите"):m.HasMicrophone?L.T("Микрофон вкл"):L.T("Микрофона нет")):voice&&voice.HasMicrophone?L.T("Микрофон"):L.T("Микрофона нет");
            Set(mic,Caps(micSays));float mw=Mathf.Min(150,Mathf.Ceil(mic.GetPreferredValues(mic.text).x)+12);var mr=mic.rectTransform;
            if(Mathf.Abs(mr.sizeDelta.x-mw)>.5f){mr.sizeDelta=new Vector2(mw,mr.sizeDelta.y);mr.anchoredPosition=new Vector2(Width-Pad-mw,mr.anchoredPosition.y);var pr=micPlate.rectTransform;pr.sizeDelta=new Vector2(mw,pr.sizeDelta.y);pr.anchoredPosition=new Vector2(Width-Pad-mw,pr.anchoredPosition.y);}
            bool micLit=talking||hostTalks,micOn=desk&&m!=null&&m.MicOn&&m.HasMicrophone;
            DeskKit.Tint(micPlate,micLit?Go:micOn?new Color(.10f,.25f,.14f,1):Unlit);mic.color=micLit?OnPlate:micOn?new Color(.80f,1f,.84f,1):Dim;
            // The level: at the desk what the desk sends (after its limiter); away, the DJ's own voice. -54 dB to 0 dB.
            float level=desk&&m!=null?(m.Busy&&voice&&voice.Live?m.OutPeak:0):NativeVoicePresentation.LocalLevel,db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
            shown=Mathf.Max(now,shown-Time.unscaledDeltaTime*.8f);if(shown>=held||Time.unscaledTime-heldAt>1.2f){held=shown;heldAt=Time.unscaledTime;}StageRoles.MeterShown=shown;
            ((RectTransform)meterFill.transform).sizeDelta=new Vector2(MeterW*shown,6);var hold=(RectTransform)meterHold.transform;hold.anchoredPosition=new Vector2(Pad+MeterW*held-1,hold.anchoredPosition.y);
            DeskKit.Tint(meterFill,shown>.85f?new Color(1f,.28f,.2f):shown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f));
            bool limiting=desk&&m!=null&&m.Reduction<.97f,clipped=m!=null&&Time.unscaledTime-m.ClippedAt<1.5f;
            Set(limitText,Caps(L.T("Лимитер")));DeskKit.Tint(limitPlate,limiting?Gold:LampOff);limitText.color=limiting?Gold:LampWord;
            Set(peakText,Caps(L.T("Пик")));DeskKit.Tint(peakPlate,clipped?Hot:LampOff);peakText.color=clipped?Hot:LampWord;
            // The peak lamp just after the limiter's word, whatever its length in this language.
            {float lw=Mathf.Ceil(limitText.GetPreferredValues(limitText.text).x),px=Pad+MeterW+17+lw+7;var pr=peakPlate.rectTransform;
             if(Mathf.Abs(pr.anchoredPosition.x-px)>.5f){var lr=limitText.rectTransform;lr.sizeDelta=new Vector2(lw+2,lr.sizeDelta.y);pr.anchoredPosition=new Vector2(px,pr.anchoredPosition.y);var tr=peakText.rectTransform;tr.anchoredPosition=new Vector2(px+11,tr.anchoredPosition.y);tr.sizeDelta=new Vector2(Mathf.Ceil(peakText.GetPreferredValues(peakText.text).x)+2,tr.sizeDelta.y);}}
            if(lit){int i=System.Array.IndexOf(HallLightScenes.Ids,DjLights.Asked??DjLights.Active);Set(lights,L.T("СВЕТ")+"  "+(i>=0?HallLightScenes.Names[i]:"")+(DjLights.ModeShown?"  ·  "+DjLights.ModeLabel:""));}
            Says=title.text+" | "+time.text+" | "+next.text+" | "+mic.text+(air?L.T(" | В ЭФИРЕ"):"")+(clipped?L.T(" | ПИК"):"")+" | "+(db<-70?"":Mathf.RoundToInt(db)+L.T(" дБ"))+" | "+state.text;
        }
    }
}
