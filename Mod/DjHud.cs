using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The DJ's HUD (2.19): what the DJ needs whenever the desk's page is not up, at the desk or away from it: the deck
    // on air with its title, clock and a thin progress line; what comes next and when automix takes it; the microphone
    // and an «В ЭФИРЕ» lamp while the voice goes out; the level with its peak lamp; the desk's keys (the stage roles'
    // help line, set here for the DJ: one line of keys, not two). In the game's own HUD type, the item prompt's: its
    // face and outline, in capitals, and as large as the prompt (the title as tall as it, the small lines three
    // quarters). The face has not every Cyrillic letter (no Й, Щ, Ъ, no small letters): the HUD draws with a copy of
    // it that falls back to a face the game ships with the whole alphabet, so no letter is lost or replaced. It stands
    // at the screen's right edge, above the game's slots in the corner: clear of health and energy (top left), chat
    // (bottom left), the prompt (bottom middle). The canvas is scaled by its height, so on a wider screen it keeps its
    // size and its edge. Only the DJ sees it; it is hidden while any menu page is up (the desk's page shows all of it).
    internal sealed class DjHud
    {
        internal const float Width=420,Edge=24,KeysBottom=160;
        const string Cyrillic="АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
        static readonly AccessTools.FieldRef<MenuManager,MenuPage> Page=AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static readonly Color White=new Color(.96f,.96f,.94f,1),Amber=new Color(1f,.82f,.38f,1),Dim=new Color(.80f,.82f,.86f,1),Red=new Color(.82f,.12f,.10f,1);
        readonly GameObject root;readonly TextMeshProUGUI keys,head,title,time,next,mic,value,peak,lampText,check;readonly Image lamp,progressFill,progressTrack,meterFill,meterHold,meterColour;readonly TMP_FontAsset font;readonly Material material;
        // The help line as the stage roles made it, given back when the role is no longer the DJ's.
        readonly TMP_FontAsset keysFont;readonly Material keysMaterial;readonly float keysSize;readonly Color keysColour;readonly TextAlignmentOptions keysAlign;readonly Vector2 keysMin,keysMax,keysPivot,keysAt,keysSizeDelta;bool own;
        // Type sizes in the HUD canvas's units (a 720-line screen's pixels): the title's and the small lines'.
        readonly float big,small,meterAt,meterWidth;float shown,held,heldAt,keysHeight=-1,checkUntil;bool lampSized;
        internal static string Says{get;private set;}="";
        internal static string Fonts{get;private set;}="";
        internal static string Sizes{get;private set;}="";
        static DjHud current;

        internal DjHud(TextMeshProUGUI help)
        {
            current=this;keys=help;keysFont=help.font;keysMaterial=help.fontSharedMaterial;keysSize=help.fontSize;keysColour=help.color;keysAlign=help.alignment;var k=help.rectTransform;keysMin=k.anchorMin;keysMax=k.anchorMax;keysPivot=k.pivot;keysAt=k.anchoredPosition;keysSizeDelta=k.sizeDelta;
            var prompt=ItemInfoUI.instance?ItemInfoUI.instance.GetComponent<TextMeshProUGUI>():null;font=Alphabet(prompt?prompt.font:help.font,prompt?prompt.fontSharedMaterial:null,out material);
            // As large as the game's prompt: its size on its own canvas (a world-space canvas that its camera lays over the
            // whole screen) in this canvas's units, which are a 720-line screen's pixels.
            float promptSize=prompt?(prompt.enableAutoSizing?Mathf.Max(prompt.fontSize,prompt.fontSizeMax):prompt.fontSize):0;var promptCanvas=prompt?prompt.GetComponentsInParent<Canvas>(true).LastOrDefault():null;
            float canvasHeight=promptCanvas?((RectTransform)promptCanvas.transform).rect.height:0,promptUnits=promptSize>0&&canvasHeight>0?promptSize*720f/canvasHeight:0;
            big=Mathf.Max(18,promptUnits>0?Mathf.Ceil(promptUnits*1.02f):22);small=Mathf.Ceil(big*.75f);
            Sizes="prompt "+promptSize.ToString("F1")+" on a "+canvasHeight.ToString("F0")+"-high canvas = "+promptUnits.ToString("F1")+" units; HUD title "+big+", small lines "+small;
            Debug.Log("[Starlight Cabaret] DJ HUD sizes: "+Sizes+" | "+Fonts);
            root=new GameObject("DJ level",typeof(RectTransform));root.layer=5;root.transform.SetParent(help.transform.parent,false);
            var r=(RectTransform)root.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(1,0);
            // From the bottom: the microphone and the level, what comes next, the progress line, the clock, the title, the head.
            float line=small*1.3f,y=0;meterAt=Width*.46f;meterWidth=Width*.26f;
            mic=Text("Mic",0,y,Width*.44f,line,small,Dim,TextAlignmentOptions.Left);
            Box("Level track",meterAt,y+line/2-4,meterWidth,8,new Color(.12f,.12f,.14f,.85f));Box("Level loud",meterAt+meterWidth*.85f,y+line/2-4,meterWidth*.15f,8,new Color(.4f,.1f,.08f,.9f));
            meterFill=Box("Level",meterAt,y+line/2-4,0,8,Color.green);meterColour=meterFill;meterHold=Box("Level peak",meterAt,y+line/2-6,2,12,new Color(1f,.95f,.8f,1));
            value=Text("Level value",meterAt+meterWidth+6,y,Width*.18f,line,small,Dim,TextAlignmentOptions.Left);peak=Text("Peak",Width*.86f,y,Width*.14f,line,small,Red,TextAlignmentOptions.Right);
            y+=line+2;next=Text("Next",0,y,Width,line,small,Dim,TextAlignmentOptions.Right);
            y+=line+3;progressTrack=Box("Progress",0,y,Width,3,new Color(.12f,.12f,.14f,.85f));progressFill=Box("Progress fill",0,y,0,3,Amber);
            y+=3+3;time=Text("Time",0,y,Width,line,small,White,TextAlignmentOptions.Right);
            y+=line;title=Text("Title",0,y,Width,big*1.3f,big,White,TextAlignmentOptions.Right);
            y+=big*1.3f+2;head=Text("Head",0,y,Width*.6f,line,small,Amber,TextAlignmentOptions.Left);
            lamp=Box("On air",0,y,10,line,Red);lampText=Text("On air text",0,0,10,line,small,White,TextAlignmentOptions.Center,lamp.transform);
            y+=line;r.sizeDelta=new Vector2(Width,y);
            // The alphabet line the probe has drawn (above the head while it is asked for).
            check=Text("Glyph check",0,y+2,Width,big*1.3f,big,White,TextAlignmentOptions.Right);check.gameObject.SetActive(false);
            root.SetActive(false);
        }

        /// The prompt's face for the HUD, with every Cyrillic letter: its own instance of the same face (made from the
        /// face's font file, with its own atlas and the prompt's material settings), falling back to a face the game ships
        /// with the whole alphabet (found by its character table) for the letters the face itself has not got. The
        /// prompt's own face is not touched. (A copy of the asset would share the prompt's atlas and could not add glyphs.)
        static TMP_FontAsset Alphabet(TMP_FontAsset face,Material look,out Material hudLook)
        {
            hudLook=look;if(!face)return face;
            // What the face cannot draw at all (it may add glyphs from its file as they are asked for).
            var lacking=Cyrillic.Where(c=>!face.HasCharacter(c,false,true)).ToArray();
            if(lacking.Length==0){Fonts="the prompt's face "+face.name+" has the whole alphabet";return face;}
            var all=Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f=>f&&f!=face).ToArray();
            var whole=all.FirstOrDefault(f=>f.atlasPopulationMode==AtlasPopulationMode.Static&&f.HasCharacters(Cyrillic,out uint[] _,false,false))
                ??all.FirstOrDefault(f=>f.HasCharacters(Cyrillic,out uint[] _,false,false))
                ??all.FirstOrDefault(f=>f.atlasPopulationMode==AtlasPopulationMode.Dynamic&&f.HasCharacters(Cyrillic,out uint[] _,false,true));
            TMP_FontAsset own=null;
            if(face.sourceFontFile)
            {
                own=TMP_FontAsset.CreateFontAsset(face.sourceFontFile,(int)face.faceInfo.pointSize,face.atlasPadding,face.atlasRenderMode,face.atlasWidth,face.atlasHeight,AtlasPopulationMode.Dynamic,true);
                if(own){own.name=face.name+" (DJ HUD)";if(look){hudLook=new Material(look){name=look.name+" (DJ HUD)"};hudLook.SetTexture(ShaderUtilities.ID_MainTex,own.atlasTexture);own.material=hudLook;}}
            }
            var target=own?own:face;var fallbacks=new List<TMP_FontAsset>();if(whole)fallbacks.Add(whole);if(face.fallbackFontAssetTable!=null)fallbacks.AddRange(face.fallbackFontAssetTable.Where(f=>f&&f!=whole&&!fallbacks.Contains(f)));
            // Without a font file to make an instance from, the face itself gets the fallback: only letters it would
            // otherwise not draw at all come from it.
            target.fallbackFontAssetTable=fallbacks;
            Fonts="the prompt's face "+face.name+" lacks «"+new string(lacking)+"»; the HUD draws with "+(own?"its own instance of it":"the face itself")+", falling back to "+(whole?whole.name+" ("+whole.atlasPopulationMode+")":"nothing found")+" among "+all.Length+" faces";
            return target;
        }

        TextMeshProUGUI Text(string name,float x,float y,float width,float height,float size,Color colour,TextAlignmentOptions align,Transform parent=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent?parent:root.transform,false);var t=go.GetComponent<TextMeshProUGUI>();
            if(font)t.font=font;if(material)t.fontSharedMaterial=material;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.richText=false;t.alignment=align;t.textWrappingMode=TextWrappingModes.NoWrap;t.margin=Vector4.zero;
            // Its line is taller than the letters (the prompt's face has a tall line): a box only as high as the letters
            // would count the line as overflowing and draw nothing. So nothing is cut by TMP; a long line is shortened in Set.
            t.overflowMode=TextOverflowModes.Overflow;Place(t.rectTransform,x,y,width,height);return t;
        }
        Image Box(string name,float x,float y,float width,float height,Color colour)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.layer=5;go.transform.SetParent(root.transform,false);var image=go.GetComponent<Image>();image.color=colour;image.raycastTarget=false;
            Place((RectTransform)go.transform,x,y,width,height);return image;
        }
        static void Place(RectTransform r,float x,float y,float width,float height){r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(width,height);}
        // Capitals, as the prompt; every letter kept (the copy's fallback draws what the face lacks). Only marks the
        // faces have nowhere are put as the nearest they have.
        string Fit(string s)
        {
            s=s.ToUpperInvariant();if(!font)return s;var b=new StringBuilder(s.Length);
            foreach(char c in s){if(char.IsLetterOrDigit(c)||c==' '||font.HasCharacter(c,true)){b.Append(c);continue;}b.Append(c=='•'||c=='·'?"|":c=='—'||c=='–'||c=='−'?"-":c=='…'?"...":c=='«'||c=='»'?"\"":c.ToString());}
            return b.ToString();
        }
        /// A line set, shortened with "..." when it is wider than its box (measured, not counted), unless it wraps.
        void Set(TextMeshProUGUI t,string s,bool wraps=false)
        {
            s=Fit(s??"");if(t.text==s)return;
            if(!wraps){float room=t.rectTransform.rect.width;if(room>0&&t.GetPreferredValues(s).x>room){string cut=s;while(cut.Length>4&&t.GetPreferredValues(cut+"...").x>room)cut=cut.Substring(0,cut.Length-1);s=cut.TrimEnd()+"...";}}
            if(t.text!=s)t.text=s;
        }
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}

        void Take()
        {
            own=true;keys.font=font;if(material)keys.fontSharedMaterial=material;keys.fontSize=small;keys.color=Dim;keys.alignment=TextAlignmentOptions.BottomRight;keys.textWrappingMode=TextWrappingModes.Normal;keys.overflowMode=TextOverflowModes.Overflow;
            var k=keys.rectTransform;k.anchorMin=k.anchorMax=k.pivot=new Vector2(1,0);k.anchoredPosition=new Vector2(-Edge,KeysBottom);k.sizeDelta=new Vector2(Width,small*4);keysHeight=-1;
        }
        void Give()
        {
            own=false;keys.font=keysFont;keys.fontSharedMaterial=keysMaterial;keys.fontSize=keysSize;keys.color=keysColour;keys.alignment=keysAlign;keys.textWrappingMode=TextWrappingModes.NoWrap;
            var k=keys.rectTransform;k.anchorMin=keysMin;k.anchorMax=keysMax;k.pivot=keysPivot;k.anchoredPosition=keysAt;k.sizeDelta=keysSizeDelta;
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
            if(!hud.font.HasCharacters(line.Replace(" ",""),out uint[] lacking,true,false))missing.AddRange(lacking.Select(c=>"«"+(char)c+"» (table)"));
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
            if(root.activeSelf!=show)root.SetActive(show);keys.enabled=show;if(!show){Says="";return;}
            if(check.gameObject.activeSelf&&Time.unscaledTime>checkUntil)check.gameObject.SetActive(false);
            var m=DjMixer.Live;bool desk=DjDeck.KeysActive,playing=m!=null&&m.Playing;int live=DjDeck.Live;var deck=m!=null?m[live]:null;var side=DjDeck.Sides[live];var voice=NativeCabaretVoice.Current;
            // The keys' line names the role once; the head says where the DJ is (no line says the same twice).
            Set(keys,desk?"Диджей: [E] пульт · [Пробел] пуск/пауза · [N] далее · [M] микрофон · [Стрелки] кроссфейдер / музыка · [F] отойти":"Диджей: [E] у пульта: пульт · [F] за пульт",true);
            // The HUD stands on the keys' lines, however many they take.
            float tall=keys.preferredHeight;if(Mathf.Abs(tall-keysHeight)>.5f){keysHeight=tall;((RectTransform)root.transform).anchoredPosition=new Vector2(-Edge,KeysBottom+tall+6);}
            Set(head,desk?"За пультом":"Не за пультом");
            string titleSays=playing?DjDeck.Name(live)+" · "+DjDeck.OnAir:desk?(deck!=null&&deck.Clip&&side.Track!=null?DjDeck.Name(live)+" · "+side.Track.Title+" · пауза":"Ничего не играет — [E] пульт"):"Музыка остановлена — подойдите к пульту";
            Set(title,titleSays);title.color=playing?White:Amber;
            bool clock=deck!=null&&deck.Clip&&deck.Length>0&&(playing||desk);float at=clock?(float)deck.Seconds:0;
            Set(time,clock?Clock(at)+" / "+Clock(deck.Length)+"   −"+Clock(deck.Length-at):"");
            progressTrack.enabled=progressFill.enabled=clock;if(clock)((RectTransform)progressFill.transform).sizeDelta=new Vector2(Width*Mathf.Clamp01(at/deck.Length),3);
            Set(next,desk||playing?DjDeck.NextLine():DjDeck.Queue.Count>0?"В очереди: "+DjDeck.Queue.Count:"");
            Set(mic,desk&&m!=null?(!m.MicOn?"Микрофон выкл":m.Talking?"Говорите":m.HasMicrophone?"Микрофон вкл":"Микрофона нет"):voice&&voice.HasMicrophone?"Микрофон":"Микрофона нет");
            bool air=voice&&voice.Transmitting;if(lamp.gameObject.activeSelf!=air)lamp.gameObject.SetActive(air);
            if(!lampSized){lampSized=true;Set(lampText,"В эфире");float w=lampText.preferredWidth+small;var lr=(RectTransform)lamp.transform;lr.sizeDelta=new Vector2(w,lr.sizeDelta.y);lr.anchoredPosition=new Vector2(Width-w,lr.anchoredPosition.y);lampText.rectTransform.sizeDelta=new Vector2(w,lampText.rectTransform.sizeDelta.y);}
            // The level: at the desk what the desk sends (after its limiter); away, the DJ's own voice. -54 dB to 0 dB.
            float level=desk&&m!=null?(m.Busy&&voice&&voice.Live?m.OutPeak:0):NativeVoicePresentation.LocalLevel,db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
            shown=Mathf.Max(now,shown-Time.unscaledDeltaTime*.8f);if(shown>=held||Time.unscaledTime-heldAt>1.2f){held=shown;heldAt=Time.unscaledTime;}StageRoles.MeterShown=shown;
            ((RectTransform)meterFill.transform).sizeDelta=new Vector2(meterWidth*shown,8);var hold=(RectTransform)meterHold.transform;hold.anchoredPosition=new Vector2(meterAt+meterWidth*held-1,hold.anchoredPosition.y);
            meterColour.color=shown>.85f?new Color(1f,.28f,.2f):shown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f);
            Set(value,db<-70?"":Mathf.RoundToInt(db)+" дБ");
            bool clipped=m!=null&&Time.unscaledTime-m.ClippedAt<1.5f;Set(peak,"Пик");peak.color=clipped?Red:new Color(.4f,.4f,.42f,.6f);
            Says=title.text+" | "+time.text+" | "+next.text+" | "+mic.text+(air?" | В ЭФИРЕ":"")+(clipped?" | ПИК":"")+" | "+value.text;
        }
    }
}
