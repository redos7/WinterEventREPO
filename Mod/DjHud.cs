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
    // face and outline, in capitals (the face has no small letters for all of Cyrillic). It stands at the screen's
    // right edge, above the token counter's corner: clear of health and energy (top left), chat (bottom left), the
    // slots and the prompt (bottom middle). The canvas is scaled by its height, so on a wider screen it keeps its size
    // and its edge. Only the DJ sees it; it is hidden while any menu page is up (the desk's page shows all of it).
    internal sealed class DjHud
    {
        internal const float Width=330,Edge=24,KeysBottom=160,KeysHeight=40,Height=100;
        static readonly AccessTools.FieldRef<MenuManager,MenuPage> Page=AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static readonly Color White=new Color(.96f,.96f,.94f,1),Amber=new Color(1f,.82f,.38f,1),Dim=new Color(.78f,.80f,.84f,1),Red=new Color(.82f,.12f,.10f,1);
        readonly GameObject root;readonly TextMeshProUGUI keys,head,title,time,next,mic,value,peak,lampText;readonly Image lamp,progressFill,progressTrack,meterFill,meterHold,meterColour;readonly TMP_FontAsset font;
        // The help line as the stage roles made it, given back when the role is no longer the DJ's.
        readonly TMP_FontAsset keysFont;readonly Material keysMaterial;readonly float keysSize;readonly Color keysColour;readonly TextAlignmentOptions keysAlign;readonly Vector2 keysMin,keysMax,keysPivot,keysAt,keysSizeDelta;bool own;
        float shown,held,heldAt;
        internal static string Says{get;private set;}="";

        internal DjHud(TextMeshProUGUI help)
        {
            keys=help;keysFont=help.font;keysMaterial=help.fontSharedMaterial;keysSize=help.fontSize;keysColour=help.color;keysAlign=help.alignment;var k=help.rectTransform;keysMin=k.anchorMin;keysMax=k.anchorMax;keysPivot=k.pivot;keysAt=k.anchoredPosition;keysSizeDelta=k.sizeDelta;
            var prompt=ItemInfoUI.instance?ItemInfoUI.instance.GetComponent<TextMeshProUGUI>():null;font=prompt?prompt.font:help.font;material=prompt?prompt.fontSharedMaterial:null;
            root=new GameObject("DJ level",typeof(RectTransform));root.layer=5;root.transform.SetParent(help.transform.parent,false);
            var r=(RectTransform)root.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(1,0);r.sizeDelta=new Vector2(Width,Height);r.anchoredPosition=new Vector2(-Edge,KeysBottom+KeysHeight+4);
            // From the bottom: the microphone and the level, what comes next, the progress line, the clock, the title, the head.
            mic=Text("Mic",0,0,124,14,12,Dim,TextAlignmentOptions.Left);
            Box("Level track",128,3,120,8,new Color(.12f,.12f,.14f,.85f));Box("Level loud",128+120*.85f,3,120*.15f,8,new Color(.4f,.1f,.08f,.9f));
            meterFill=Box("Level",128,3,0,8,Color.green);meterColour=meterFill;meterHold=Box("Level peak",128,1,2,12,new Color(1f,.95f,.8f,1));
            value=Text("Level value",252,0,46,14,11,Dim,TextAlignmentOptions.Left);peak=Text("Peak",298,0,32,14,11,Red,TextAlignmentOptions.Right);
            next=Text("Next",0,18,Width,14,12,Dim,TextAlignmentOptions.Right);
            progressTrack=Box("Progress",0,37,Width,3,new Color(.12f,.12f,.14f,.85f));progressFill=Box("Progress fill",0,37,0,3,Amber);
            time=Text("Time",0,44,Width,14,12,White,TextAlignmentOptions.Right);
            title=Text("Title",0,61,Width,18,16,White,TextAlignmentOptions.Right);
            head=Text("Head",0,84,200,14,12,Amber,TextAlignmentOptions.Left);
            lamp=Box("On air",Width-78,83,78,16,Red);lampText=Text("On air text",0,0,78,16,11,White,TextAlignmentOptions.Center,lamp.transform);
            root.SetActive(false);
        }
        readonly Material material;
        TextMeshProUGUI Text(string name,float x,float y,float width,float height,float size,Color colour,TextAlignmentOptions align,Transform parent=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent?parent:root.transform,false);var t=go.GetComponent<TextMeshProUGUI>();
            if(font)t.font=font;if(material)t.fontSharedMaterial=material;t.fontSize=size;t.color=colour;t.raycastTarget=false;t.richText=false;t.alignment=align;t.textWrappingMode=TextWrappingModes.NoWrap;t.margin=Vector4.zero;
            // Its line is taller than the line drawn (the prompt's face has a tall line): a box only as high as the letters
            // would count the line as overflowing and draw nothing. So the box is taller, nothing is cut, and a long title
            // is shortened here (Set).
            t.overflowMode=TextOverflowModes.Overflow;Place(t.rectTransform,x,y-6,width,height+12);return t;
        }
        Image Box(string name,float x,float y,float width,float height,Color colour)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.layer=5;go.transform.SetParent(root.transform,false);var image=go.GetComponent<Image>();image.color=colour;image.raycastTarget=false;
            Place((RectTransform)go.transform,x,y,width,height);return image;
        }
        static void Place(RectTransform r,float x,float y,float width,float height){r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(width,height);}
        // In the face's own letters: capitals; what it has not got, the nearest it has (as the item prompt does).
        string Fit(string s)
        {
            s=s.ToUpperInvariant();if(!font)return s;var b=new StringBuilder(s.Length);
            foreach(char c in s){if(c==' '||font.HasCharacter(c,true)){b.Append(c);continue;}if(missing.Add(c))Debug.Log("[Starlight Cabaret] DJ HUD: the HUD's type has no «"+c+"»");
                b.Append(c=='•'||c=='·'?"|":c=='—'||c=='–'||c=='−'?"-":c=='…'?"...":c=='«'||c=='»'?"\"":c=='Ё'?"Е":c=='Щ'?"Ш":c=='Ъ'?"Ь":c=='Й'?"И":"");}
            return b.ToString();
        }
        void Set(TextMeshProUGUI t,string s,int longest=72){s=Fit(s);if(s.Length>longest)s=s.Substring(0,longest-3).TrimEnd()+"...";if(t.text!=s)t.text=s;}
        static readonly System.Collections.Generic.HashSet<char> missing=new System.Collections.Generic.HashSet<char>();
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}

        void Take()
        {
            own=true;keys.font=font;if(material)keys.fontSharedMaterial=material;keys.fontSize=11;keys.color=Dim;keys.alignment=TextAlignmentOptions.BottomRight;keys.textWrappingMode=TextWrappingModes.Normal;
            var k=keys.rectTransform;k.anchorMin=k.anchorMax=k.pivot=new Vector2(1,0);k.anchoredPosition=new Vector2(-Edge,KeysBottom);k.sizeDelta=new Vector2(Width,KeysHeight);
        }
        void Give()
        {
            own=false;keys.font=keysFont;keys.fontSharedMaterial=keysMaterial;keys.fontSize=keysSize;keys.color=keysColour;keys.alignment=keysAlign;keys.textWrappingMode=TextWrappingModes.NoWrap;
            var k=keys.rectTransform;k.anchorMin=keysMin;k.anchorMax=keysMax;k.pivot=keysPivot;k.anchoredPosition=keysAt;k.sizeDelta=keysSizeDelta;
        }

        /// Every frame, from the stage roles: `dj` the player has the DJ's role.
        internal void Frame(bool dj)
        {
            if(!dj){if(own)Give();if(root.activeSelf)root.SetActive(false);Says="";return;}
            if(!own)Take();
            bool show=NativeCabaretClient.Viewing&&!DjDesk.Shown&&!(MenuManager.instance&&Page(MenuManager.instance));
            if(root.activeSelf!=show)root.SetActive(show);keys.enabled=show;if(!show){Says="";return;}
            var m=DjMixer.Live;bool desk=DjDeck.KeysActive,playing=m!=null&&m.Playing;int live=DjDeck.Live;var deck=m!=null?m[live]:null;var side=DjDeck.Sides[live];var voice=NativeCabaretVoice.Current;
            // The keys' line names the role once; the head says where the DJ is (no line says the same twice).
            Set(keys,desk?"Диджей: [E] пульт · [Пробел] пуск/пауза · [N] далее · [M] микрофон · [Стрелки] кроссфейдер / музыка · [F] отойти":"Диджей: [E] у пульта: пульт · [F] за пульт",200);
            Set(head,desk?"За пультом":"Не за пультом");
            string titleSays=playing?DjDeck.Name(live)+" · "+DjDeck.OnAir:desk?(deck!=null&&deck.Clip&&side.Track!=null?DjDeck.Name(live)+" · "+side.Track.Title+" · пауза":"Ничего не играет — [E] пульт"):"Музыка остановлена — подойдите к пульту";
            Set(title,titleSays,46);title.color=playing?White:Amber;
            bool clock=deck!=null&&deck.Clip&&deck.Length>0&&(playing||desk);float at=clock?(float)deck.Seconds:0;
            Set(time,clock?Clock(at)+" / "+Clock(deck.Length)+"   −"+Clock(deck.Length-at):"");
            progressTrack.enabled=progressFill.enabled=clock;if(clock)((RectTransform)progressFill.transform).sizeDelta=new Vector2(Width*Mathf.Clamp01(at/deck.Length),3);
            Set(next,desk||playing?DjDeck.NextLine():DjDeck.Queue.Count>0?"В очереди: "+DjDeck.Queue.Count:"");
            Set(mic,desk&&m!=null?(!m.MicOn?"Микрофон выкл":m.Talking?"Говорите":m.HasMicrophone?"Микрофон вкл":"Микрофона нет"):voice&&voice.HasMicrophone?"Микрофон":"Микрофона нет");
            bool air=voice&&voice.Transmitting;if(lamp.gameObject.activeSelf!=air)lamp.gameObject.SetActive(air);Set(lampText,"В эфире");
            // The level: at the desk what the desk sends (after its limiter); away, the DJ's own voice. -54 dB to 0 dB.
            float level=desk&&m!=null?(m.Busy&&voice&&voice.Live?m.OutPeak:0):NativeVoicePresentation.LocalLevel,db=level>1e-4f?20*Mathf.Log10(level):-80,now=Mathf.InverseLerp(-54,0,db);
            shown=Mathf.Max(now,shown-Time.unscaledDeltaTime*.8f);if(shown>=held||Time.unscaledTime-heldAt>1.2f){held=shown;heldAt=Time.unscaledTime;}StageRoles.MeterShown=shown;
            ((RectTransform)meterFill.transform).sizeDelta=new Vector2(120*shown,8);((RectTransform)meterHold.transform).anchoredPosition=new Vector2(128+120*held-1,1);
            meterColour.color=shown>.85f?new Color(1f,.28f,.2f):shown>.62f?new Color(1f,.8f,.25f):new Color(.35f,.9f,.45f);
            Set(value,db<-70?"":Mathf.RoundToInt(db)+" дБ");
            bool clipped=m!=null&&Time.unscaledTime-m.ClippedAt<1.5f;Set(peak,"Пик");peak.color=clipped?Red:new Color(.4f,.4f,.42f,.6f);
            Says=title.text+" | "+time.text+" | "+next.text+" | "+mic.text+(air?" | В ЭФИРЕ":"")+(clipped?" | ПИК":"")+" | "+value.text;
        }
    }
}
