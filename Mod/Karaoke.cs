using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    /// (2.31) The karaoke evening on this client (the world's side: Server/src/karaoke.rs). What the world says (`karaoke`,
    /// `karaoke_notes`), the few places other code asks (the singer amplified like the host at the microphone, the singer
    /// passing a locked stage, the screen running `delay_ms` late for everybody but the singer, the singer's microphone
    /// profile), the listeners' keys (applause, cheer, the 1-5 vote) and what everybody sees (KaraokeView). A world without
    /// `karaoke` (older ones) leaves all of it off.
    internal static class Karaoke
    {
        internal static JObject State=>NativeCabaretClient.Viewing?NativeCabaretClient.World?["karaoke"] as JObject:null;
        internal static bool Supported=>State!=null;
        internal static JObject Run=>State?["run"] as JObject;
        internal static string Phase=>(string)Run?["phase"]??"";
        internal static int Singer=>(int?)Run?["actor"]??0;
        internal static int RunN=>(int?)Run?["n"]??0;
        internal static int Me=>CabaretNetwork.Actor;
        internal static bool IAmSinger=>Supported&&Singer==Me&&Me>0;
        /// Called to the stage or singing: the singer may pass the host's locked stage (the world lets them).
        internal static bool OnStageMe=>IAmSinger&&(Phase=="called"||Phase=="singing");
        internal static bool SingingMe=>IAmSinger&&Phase=="singing";
        // ---- the jury: marks of 1 to 10 in place of the stars, shown one by one before the total
        internal static bool IAmJuror=>(string)StageRoles.Mine?["role"]?["kind"]=="jury";
        internal static int Jurors=>(NativeCabaretClient.World?["players"] as JArray)?.Count(p=>(string)p["role"]?["kind"]=="jury"&&(int?)p["actor"]!=Singer)??0;
        internal static int Marked=>(Run?["marked"] as JArray)?.Count??0;
        internal static List<int> StillToMark()
        {
            var marked=new HashSet<int>((Run?["marked"] as JArray)?.Select(a=>(int)a)??Enumerable.Empty<int>());
            return (NativeCabaretClient.World?["players"] as JArray)?.Where(p=>(string)p["role"]?["kind"]=="jury").Select(p=>(int)p["actor"]).Where(a=>a!=Singer&&!marked.Contains(a)).ToList()??new List<int>();
        }
        internal static int? Mark(JToken result)=>(int?)result?["mark"];
        internal static JArray Marks=>Phase=="result"?Run?["result"]?["jury"] as JArray:null;
        internal static double ResultAge=>NativeProps.TickNow() is var tick&&tick<0?99:(tick-((double?)Run?["since"]??0))/NativeCabaretClient.TickHz;
        internal static bool Revealing=>Marks is JArray m&&ResultAge<KReveal.Length(m.Count);
        internal static JObject Song(int id)=>State?["songs"]?.FirstOrDefault(s=>(int?)s["id"]==id) as JObject;
        internal static JObject RunSong=>Song((int?)Run?["song"]??0);
        internal static string Title(JObject song){if(song==null)return "";string t=(string)song["title"];if(string.IsNullOrEmpty(t))t=(string)song["video"];return string.IsNullOrEmpty(t)?L.T("песня ")+(int?)song["id"]:t;}
        /// A song on the list has this item of the screen's queue as its video.
        internal static bool Uses(int item)=>State?["songs"]?.Any(s=>(int?)s["item"]==item)==true;
        internal static bool Ready(JObject song)=>(string)song?["state"]=="ready";
        internal static string PhaseLabel(string phase)=>phase=="called"?L.T("идёт к микрофону"):phase=="singing"?L.T("поёт"):
            phase=="voting"?L.T("голосование"):phase=="result"?L.T("итог"):L.T("сейчас никто не поёт");
        internal static Color PhaseColour(string phase)=>phase=="called"?KUi.Wait:phase=="singing"?KUi.Ready:
            phase=="voting"?KUi.Vk:phase=="result"?KUi.Gold:KUi.Muted;
        internal static string Clock(double seconds)=>seconds<=0?"0:00":((int)seconds/60)+":"+((int)seconds%60).ToString("00");
        internal static string MediaLabel(JObject song)
        {
            string state=(string)song?["state"];
            if(!Ready(song))return state=="preparing"?L.T("готовится"):state=="error"?L.T("ошибка видео"):L.T("нет в очереди");
            return Clock((double?)song["duration"]??0)+"  ·  "+(song["notes"] is JObject?L.T("по нотам"):L.T("без нот"));
        }
        internal static int VoteSeconds()=>Math.Max(0,(int)Math.Ceiling((((double?)Run?["vote_until"]??0)-NativeProps.TickNow())/NativeCabaretClient.TickHz));
        internal static string Refusal(string code)
        {
            switch(code)
            {
                case "unknown_song":return L.T("Этой песни больше нет в списке");
                // (A world before 2.34.91 says queue_full for the screen too; its own queue holds 40.)
                case "queue_full" when (State?["asks"] as JArray)?.Count>=40:return L.T("Очередь заполнена. Попробуйте позже.");
                case "screen_full":case "queue_full":return L.T("На экране уже 20 видео. Уберите лишние: вкладка «Сцена»");
                case "not_asked":return L.T("Заявки уже нет в очереди");
                case "vote_closed":return L.T("Голосование окончено");
                case "jury_required":case "jury_marks":return L.T("Оценки от 1 до 10 ставит только жюри");
                case "already_listed":return L.T("Эта песня уже в списке");
                case "list_full":return L.T("В списке уже 16 песен. Уберите одну.");
                case "no_song":case "not_singing":return L.T("Сейчас никто не поёт");
                case "song_on":return L.T("Дождитесь окончания выступления");
                case "not_admitted":case "nobody_admitted":return L.T("Сначала примите заявку");
                case "nobody_called":return L.T("Сначала позовите певца на сцену");
                case "invalid_notes":return L.T("Не удалось загрузить ноты");
                default:return null;
            }
        }
        internal static void Send(JObject k)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",new JObject{{"do","karaoke"},{"k",k}}}});
        /// The microphone of the stage (where the host is amplified, StageRoles.Amplified).
        internal static Vector3 Microphone=>CabaretPlugin.Origin+new Vector3(0,1.98f,4.95f);
        /// The singer near the stage microphone is the hall's voice (the speakers, like the host).
        internal static bool Amplified(int actor)
        {
            if(!Supported||actor<=0||actor!=Singer)return false;string phase=Phase;if(phase!="called"&&phase!="singing")return false;
            var p=StageRoles.Player(actor);return p!=null&&Vector3.Distance(StageRoles.V(p["position"]),Microphone)<2.2f;
        }
        /// How late this client plays the screen: the singer's voice path for everybody but the singer, while a karaoke
        /// song is on the screen (the world's `delay_ms`, the host's slider).
        internal static double ScreenDelay(int item)
        {
            if(!Supported||Phase!="singing"||IAmSinger)return 0;
            var song=RunSong;if(song==null||(int?)song["item"]!=item)return 0;
            return Mathf.Clamp((int?)State["delay_ms"]??300,0,1000)/1000.0;
        }
        /// The screen's time of the karaoke video for this client (the delay above included), or NaN when it is not on.
        internal static double VideoTime
        {
            get
            {
                var song=RunSong;var play=NativeCabaretClient.World?["screen_play"] as JObject;
                if(song==null||play==null||(int?)play["item"]!=(int?)song["item"]||!ScreenVideo.OnScreen)return double.NaN;
                return ScreenVideo.Target;
            }
        }
        // ---- the notes of the song on (karaoke_notes), parsed once
        static JToken notesToken;static KSong notes;
        internal static KSong Notes
        {
            get
            {
                var t=NativeCabaretClient.Viewing?NativeCabaretClient.World?["karaoke_notes"]:null;
                if(t==null||t.Type!=JTokenType.Object){notesToken=null;notes=null;return null;}
                if(ReferenceEquals(t,notesToken)||(notesToken!=null&&JToken.DeepEquals(t,notesToken)))return notes;
                notesToken=t;notes=Parse((JObject)t);return notes;
            }
        }
        internal static KSong Parse(JObject t)
        {
            try
            {
                var s=new KSong{Bpm=(double?)t["bpm"]??300,Gap=(double?)t["gap"]??0,OffsetMs=(int?)t["offset_ms"]??0};
                s.Lines=((JArray)t["lines"]).Select(l=>new KLine{Start=(int)l[0],End=(int)l[1],Max=(int)l[2],Notes=((JArray)l[3]).Select(n=>new KNote{Kind=(int)n[0],Start=(int)n[1],Len=(int)n[2],Pitch=(int)n[3],Text=(string)n[4]??""}).ToArray()}).ToArray();
                return s.Bpm>0?s:null;
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Karaoke: the notes do not read: "+e.GetType().Name);return null;}
        }
        // ---- the listeners' keys: B applause, V cheer, 1-5 the vote (only while it is open)
        internal const KeyCode ApplauseKey=KeyCode.B,CheerKey=KeyCode.V;
        static float nextReact;internal static int MyVote;static int myVoteRun;static bool myVoteMark;
        internal static int VoteFor(int run)=>myVoteRun==run&&myVoteMark==IAmJuror?MyVote:0;
        internal static int MostVote=>IAmJuror?10:5;
        internal static bool CanReact{get{if(!Supported||Run==null)return false;string p=Phase;return p=="singing"||p=="called"||p=="voting"||p=="result";}}
        internal static bool CanVote=>Supported&&Run!=null&&Phase=="voting"&&!IAmSinger;
        /// A juror's digits are marks: the bag and the cat's treat, on the same keys, wait.
        internal static bool Judging=>CanVote&&IAmJuror;
        internal static void Keys(bool accepting)
        {
            if(!accepting||!Supported||Run==null||QuestConsole.DeskOpen)return;
            var keys=UnityEngine.InputSystem.Keyboard.current;bool Down(KeyCode legacy,UnityEngine.InputSystem.Key key)=>Input.GetKeyDown(legacy)||keys!=null&&keys[key].wasPressedThisFrame;
            string phase=Phase;
            if(phase=="singing"||phase=="called"||phase=="voting"||phase=="result")
            {
                int kind=Down(ApplauseKey,UnityEngine.InputSystem.Key.B)?1:Down(CheerKey,UnityEngine.InputSystem.Key.V)?2:0;
                if(kind>0&&Time.unscaledTime>=nextReact){nextReact=Time.unscaledTime+.45f;Send(new JObject{{"op","react"},{"kind",kind}});}
            }
            if(CanReact&&!DjDeck.KeysActive&&Time.unscaledTime>=nextReact)
            {
                int kind=Pad.Down(PadKey.Applause)?1:Pad.Down(PadKey.Cheer)?2:0;
                if(kind>0){nextReact=Time.unscaledTime+.45f;Send(new JObject{{"op","react"},{"kind",kind}});}
            }
            // A pad has no row of digits: the bumpers take a star off or add one, from three the first time.
            if(CanVote){int by=Pad.Down(PadKey.BagNext)?1:Pad.Down(PadKey.BagPrev)?-1:0;if(by!=0){int mine=VoteFor(RunN);Vote(mine==0?(MostVote+1)/2:Mathf.Clamp(mine+by,1,MostVote));}}
            if(phase=="voting"&&!IAmSinger)
                for(int i=1;i<=MostVote;i++)
                {
                    bool ten=i==10;
                    if(Down(ten?KeyCode.Alpha0:KeyCode.Alpha0+i,ten?UnityEngine.InputSystem.Key.Digit0:UnityEngine.InputSystem.Key.Digit1+i-1)||
                        Down(ten?KeyCode.Keypad0:KeyCode.Keypad0+i,ten?UnityEngine.InputSystem.Key.Numpad0:UnityEngine.InputSystem.Key.Numpad1+i-1)){Vote(i);break;}
                }
        }
        internal static void Vote(int stars){int run=RunN;if(run<=0||IAmSinger||Phase!="voting"||stars<1||stars>MostVote)return;MyVote=stars;myVoteRun=run;myVoteMark=IAmJuror;Send(myVoteMark?new JObject{{"op","judge"},{"run",run},{"mark",stars}}:new JObject{{"op","vote"},{"run",run},{"stars",stars}});}
        internal static string Stars(int x100)=>(x100/100f).ToString("0.0");
    }

    /// What everybody sees and hears of the karaoke: the reactions (a short sound where the person stands, a small sign
    /// over their head), the listeners' hints and the vote, the result, the singer's HUD (the line's notes, the voice's
    /// pitch on them, the lyrics, the score), and the lyrics under the hall's screen for a song with notes.
    /// Cost while nothing is on: one dictionary lookup a frame. While a song with notes is on: one overlay canvas (about
    /// 110 images and 6 texts, redrawn on change), two world texts and a band under the screen; no render textures.
    internal sealed class KaraokeView:MonoBehaviour
    {
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> CurrentPage=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        Canvas canvas;RectTransform hud,lane,listen,vote,result,call,sings;CanvasGroup lineGroup;TextMeshProUGUI lineText;TextMeshProUGUI hudTitle,hudScore,hudRating,lyric,lyricNext,listenText,voteText,voteWho,voteTime,resultText,calledText;
        TextMeshProUGUI resultCaption,resultWho,resultSong,resultTotal,resultNotes,resultStars,resultPoints;Image resultPointsBack,voteBar,voteBarBack;Image[] voteCaps;TextMeshProUGUI[] voteDigits;
        readonly List<Image> bars=new List<Image>(),dots=new List<Image>();Image cursor,laneBack;Image[] voteStars;
        TMP_FontAsset font;
        const float LaneW=720,LaneH=72,HudH=212,LaneY=36;const int DotCount=90,BarCount=40,SparkCount=18;
        // (2.41) The show (KaraokeFx): the lane scrolls through a fixed «now» line (time-based), notes as pills, the voice a
        // glowing trail with its head at the now line (gold where it hits), sparkles on a golden note, the streak and the
        // line's rating popping, the score counting up, a count-in, an end flourish; the vote's stars coming in one by one
        // and a countdown ring; the result counting up with the notes/audience split as two bars and the points flying
        // into the singer's score; the evening's new best.
        Image head,nowGlow,sweep;readonly List<Image> sparks=new List<Image>();readonly List<(int k,float born,Vector2 at,Vector2 vel)> sparkOn=new List<(int,float,Vector2,Vector2)>();
        TextMeshProUGUI popText,countText;Image popBack,countBack;Image voteRing,voteRingBack;TextMeshProUGUI voteRingText;
        Image[] markBacks;TextMeshProUGUI[] markDigits;const int RevealMost=12;readonly List<TextMeshProUGUI> revealMarks=new List<TextMeshProUGUI>(),revealNames=new List<TextMeshProUGUI>();readonly List<Image> revealBacks=new List<Image>();
        Image resultNotesBar,resultStarsBar,resultNotesBack,resultStarsBack;TextMeshProUGUI resultFly;RectTransform best;TextMeshProUGUI bestText,bestSays;Image bestShine;
        readonly KWipe hudWipe=new KWipe(),bandWipe=new KWipe();
        readonly List<UnityEngine.Object> sounds=new List<UnityEngine.Object>();
        static Sprite dotSprite,pillSprite,ringSprite,starSprite;
        static Sprite MakeSprite(string name,int w,int h,Func<float,float,float> alpha,Vector4 border)
        {
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){name=name,wrapMode=TextureWrapMode.Clamp};var px=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)px[y*w+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(alpha(x+.5f,y+.5f))));
            tex.SetPixels32(px);tex.Apply();return Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,border);
        }
        /// A soft dot (a bright core in a glow), a pill (the notes, 9-sliced), a ring (the vote's countdown), the star.
        static Sprite Dot=>dotSprite?dotSprite:(dotSprite=MakeSprite("Karaoke dot",32,32,(x,y)=>{float r=Mathf.Sqrt((x-16)*(x-16)+(y-16)*(y-16))/16f;return Mathf.Clamp01((.42f-r)*8)+.6f*Mathf.Pow(Mathf.Clamp01(1-r),2);},Vector4.zero));
        static Sprite Pill=>pillSprite?pillSprite:(pillSprite=MakeSprite("Karaoke pill",32,16,(x,y)=>{float cx=Mathf.Clamp(x,8,24);float d=Mathf.Sqrt((x-cx)*(x-cx)+(y-8)*(y-8));return Mathf.Clamp01((7.6f-d)*1.6f)*(.82f+.18f*Mathf.Clamp01(y/12f));},new Vector4(8,0,8,0)));
        static Sprite Ring=>ringSprite?ringSprite:(ringSprite=MakeSprite("Karaoke ring",64,64,(x,y)=>{float r=Mathf.Sqrt((x-32)*(x-32)+(y-32)*(y-32));return Mathf.Clamp01((r-25.5f)*1.2f)*Mathf.Clamp01((31f-r)*1.2f);},Vector4.zero));
        static Sprite StarSprite=>starSprite?starSprite:(starSprite=Sprite.Create(StarTexture(),new Rect(0,0,48,48),new Vector2(.5f,.5f)));
        static void Scale(Component c,float s){if(!c)return;var tr=c.transform;if(Mathf.Abs(tr.localScale.x-s)>.001f)tr.localScale=Vector3.one*s;}
        static void Alpha(Graphic g,float a){var c=g.color;if(Mathf.Abs(c.a-a)>.002f){c.a=a;g.color=c;}}
        void Start(){font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);if(!GetComponent<KaraokeParticles>())gameObject.AddComponent<KaraokeParticles>();if(!GetComponent<KaraokeSpot>())gameObject.AddComponent<KaraokeSpot>();
            // (2.34.41) the view itself with the hall, not in the first frame that shows a karaoke (0.1 s); hidden till then
            if(HallStaging.Loading&&NativeCabaretClient.Viewing)
                HallStaging.Each("karaoke view",Sounds,()=>{KaraokeParticles.Atlas();MicTexture();GlowTexture();},()=>{_=Dot;_=Pill;_=Ring;_=StarSprite;},
                    ()=>{if(!canvas&&Karaoke.State!=null){Build();canvas.gameObject.SetActive(false);}});
        }
        bool heard;void Sounds(){if(heard)return;heard=true;KaraokeSounds.Prepare(transform,sounds);}
        void LateUpdate()
        {
            QuestConsole.SendKaraokePart();
            var state=Karaoke.State;
            if(state==null)
            {
                if(canvas&&canvas.gameObject.activeSelf){canvas.gameObject.SetActive(false);KaraokeSounds.Stop();}
                Hall(null,double.NaN);lastReaction=0;KaraokeFx.Off();return;
            }
            if(!canvas)Build();
            KaraokeFx.Begin();KaraokeFx.Tick(state);KaraokeFx.End();
            if(!canvas.gameObject.activeSelf)canvas.gameObject.SetActive(true);
            Reactions(state);
            string phase=Karaoke.Phase;bool singer=Karaoke.IAmSinger;var song=Karaoke.RunSong;var notes=Karaoke.Notes;double t=Karaoke.VideoTime;
            bool covered=QuestConsole.DeskOpen||MenuManager.instance&&CurrentPage(MenuManager.instance)!=null;
            // The singer's HUD while called or singing.
            bool showHud=singer&&(phase=="called"||phase=="singing")&&!covered;
            // Only a song with notes has the plate (its words are in it); the call and the wait for the video are a small sign,
            // a song without notes one line for a few seconds: its words are on the hall's screen, which nothing here may cover.
            bool waits=phase=="singing"&&notes!=null&&double.IsNaN(t);
            DeskKit.Show(hud,showHud&&phase=="singing"&&notes!=null&&!waits);DeskKit.Show(call,showHud&&(phase=="called"||waits));
            SingerLine(showHud&&phase=="singing"&&notes==null,phase,song);
            if(showHud&&(phase=="called"||notes!=null))Hud(phase,song,notes,t);
            // The listeners' hint while somebody sings.
            bool device=EveningDevice.Open;bool showListen=!singer&&phase=="singing"&&!covered&&!device;DeskKit.Show(listen,showListen);
            if(showListen){DeskKit.Say(listenText,"<color=#ffd76a>"+(string)Karaoke.Run?["name"]+"</color>"+L.T(" поёт «")+Karaoke.Title(song)+(Pad.On?L.Close+" · "+Pad.Name(PadKey.Applause)+L.T(" — аплодисменты · ")+Pad.Word("buttonEast")+L.T(" — «браво!»"):L.T("» · B — аплодисменты · V — «браво!»")));if(listenText.text!=listenWas){listenWas=listenText.text;OneLine(listen,listenText,19);}}
            bool showVote=phase=="voting"&&!covered&&!device;DeskKit.Show(vote,showVote);
            if(showVote)Vote(singer);
            bool showResult=phase=="result"&&!covered;DeskKit.Show(result,showResult);
            if(showResult)Result();
            KaraokeFx.Begin();
            Best(phase,covered);
            Hall(phase=="singing"||phase=="called"?notes:null,t);
            KaraokeFx.End();
        }
        // ---- the overlay
        TextMeshProUGUI Text(string name,Transform parent,Vector2 at,Vector2 size,float points,Color colour,TextAlignmentOptions align=TextAlignmentOptions.Center)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=at;r.sizeDelta=size;
            var t=go.GetComponent<TextMeshProUGUI>();if(font)t.font=font;t.fontSize=points;t.color=colour;t.alignment=align;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.richText=true;return t;
        }
        static void Fit(TextMeshProUGUI t,float min,float max){t.enableAutoSizing=true;t.fontSizeMin=min;t.fontSizeMax=max;t.overflowMode=TextOverflowModes.Overflow;}
        static Image Box(string name,Transform parent,Vector2 at,Vector2 size,Color colour,Vector2? anchor=null)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.layer=5;go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;var a=anchor??new Vector2(.5f,.5f);r.anchorMin=r.anchorMax=r.pivot=a;r.anchoredPosition=at;r.sizeDelta=size;
            var i=go.GetComponent<Image>();i.color=colour;i.raycastTarget=false;return i;
        }
        /// A dark plate with a gold edge at the top, as the hall's other signs (HostHall's badge).
        RectTransform Plate(string name,Vector2 anchor,Vector2 at,Vector2 size)
        {
            var p=Box(name,canvas.transform,at,size,new Color(.06f,.045f,.08f,.96f),anchor);var r=(RectTransform)p.transform;
            Box("Edge",r,new Vector2(0,size.y/2-1.5f),new Vector2(size.x,3),new Color(1f,.80f,.38f,.95f));
            return r;
        }
        void Build()
        {
            // (2.41) What the show draws and plays is made now (the karaoke has just appeared), not in the middle of a song.
            Sounds();KaraokeParticles.Atlas();MicTexture();GlowTexture();_=Dot;_=Pill;_=Ring;_=StarSprite;
            var go=new GameObject("Karaoke view",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=6;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
            // The singer: at the top in the middle, clear of the purse (top right), the health (top left) and the slots; low and
            // see-through, the hall's screen is behind it. Top to bottom: the song, the streak and the score in one row, the
            // notes' lane, the CURRENT LINE (the biggest text here), the next line.
            hud=Plate("Karaoke singer",new Vector2(.5f,1),new Vector2(0,-10),new Vector2(LaneW+24,HudH));hud.GetComponent<Image>().color=new Color(.06f,.045f,.08f,.62f);
            hudTitle=Text("Title",hud,new Vector2(-140,88),new Vector2(LaneW-280,22),16,new Color(1f,.92f,.75f),TextAlignmentOptions.Left);
            hudScore=Text("Score",hud,new Vector2(LaneW/2-60,88),new Vector2(120,28),26,new Color(1f,.84f,.42f),TextAlignmentOptions.Right);
            hudRating=Text("Rating",hud,new Vector2(LaneW/2-190,88),new Vector2(120,18),15,new Color(.75f,.95f,.75f),TextAlignmentOptions.Right);
            laneBack=Box("Lane",hud,new Vector2(0,LaneY),new Vector2(LaneW,LaneH),new Color(.11f,.12f,.17f,.72f));lane=(RectTransform)laneBack.transform;
            for(int i=1;i<4;i++)Box("Lane line",lane,new Vector2(0,-LaneH/2+i*LaneH/4),new Vector2(LaneW,1),new Color(1,1,1,.06f));
            for(int i=0;i<BarCount;i++){var b=Box("Note",lane,Vector2.zero,new Vector2(10,9),Color.white,new Vector2(0,.5f));b.gameObject.SetActive(false);bars.Add(b);}
            for(int i=0;i<DotCount;i++){var d=Box("Voice",lane,Vector2.zero,new Vector2(5,5),new Color(.55f,1f,.6f),new Vector2(0,.5f));d.gameObject.SetActive(false);dots.Add(d);}
            // (2.41) The lane clips what scrolls in and out; the notes are pills; the voice is soft glowing dots.
            lane.gameObject.AddComponent<RectMask2D>();
            foreach(var b in bars){b.sprite=Pill;b.type=Image.Type.Sliced;b.pixelsPerUnitMultiplier=1.6f;}
            foreach(var d in dots){d.sprite=Dot;}
            nowGlow=Box("Now glow",lane,new Vector2(NowX-9,0),new Vector2(18,LaneH),new Color(1f,.84f,.42f,.10f),new Vector2(0,.5f));nowGlow.sprite=Dot;
            cursor=Box("Now",lane,new Vector2(NowX-1,0),new Vector2(2,LaneH),new Color(1f,.84f,.42f,.8f),new Vector2(0,.5f));
            head=Box("Voice head",lane,Vector2.zero,new Vector2(18,18),new Color(1f,.85f,.38f),new Vector2(0,.5f));head.sprite=Dot;head.gameObject.SetActive(false);
            sweep=Box("Flourish sweep",lane,Vector2.zero,new Vector2(70,LaneH),new Color(1f,.9f,.6f,.5f),new Vector2(0,.5f));sweep.sprite=MakeSprite("Karaoke soft bar",32,4,(x,y)=>Mathf.Exp(-(x-16)*(x-16)/50f),Vector4.zero);sweep.gameObject.SetActive(false);
            // Auto-fit, never cut: a line taller than its box would otherwise draw nothing (an ellipsis box hides it whole).
            lyric=Text("Lyric",hud,new Vector2(0,-34),new Vector2(LaneW,62),46,Color.white);Fit(lyric,26,46);
            lyricNext=Text("Next lyric",hud,new Vector2(0,-84),new Vector2(LaneW,30),22,new Color(.84f,.87f,.93f));Fit(lyricNext,15,22);
            // The call to the stage and the wait for the video: a small sign, as wide as its words.
            call=Plate("Karaoke call",new Vector2(.5f,1),new Vector2(0,-10),new Vector2(520,58));call.GetComponent<Image>().color=new Color(.06f,.045f,.08f,.82f);
            calledText=Text("Called",call,new Vector2(0,-1),new Vector2(1000,50),18,new Color(1f,.92f,.75f));calledText.overflowMode=TextOverflowModes.Overflow;
            // A song without notes: one line where the listeners have theirs, gone after a few seconds.
            sings=Plate("Karaoke line",new Vector2(1,0),new Vector2(-18,150),new Vector2(640,34));lineGroup=sings.gameObject.AddComponent<CanvasGroup>();lineGroup.blocksRaycasts=false;
            lineText=Text("Text",sings,new Vector2(0,-1),new Vector2(616,28),17,new Color(1f,.95f,.85f));
            // The score and the streak grow from their right edge.
            foreach(var r in new[]{(RectTransform)hudScore.transform,(RectTransform)hudRating.transform}){r.pivot=new Vector2(1,.5f);r.anchoredPosition+=new Vector2(r.sizeDelta.x/2,0);}
            hudTitle.overflowMode=hudScore.overflowMode=hudRating.overflowMode=TextOverflowModes.Overflow;hudRating.color=new Color(1f,.86f,.50f);hudRating.fontSize=19;
            // The pops stand on soft dark backings (they read over the lane's notes).
            popBack=Box("Rating back",hud,new Vector2(0,LaneY),new Vector2(330,62),new Color(.03f,.02f,.05f,.78f));popBack.sprite=Pill;popBack.type=Image.Type.Sliced;popBack.pixelsPerUnitMultiplier=.35f;popBack.gameObject.SetActive(false);
            countBack=Box("Count back",hud,new Vector2(0,LaneY),new Vector2(130,130),new Color(.03f,.02f,.05f,.85f));countBack.sprite=Dot;countBack.gameObject.SetActive(false);
            popText=Text("Line rating",hud,new Vector2(0,LaneY),new Vector2(LaneW,64),46,new Color(1f,.84f,.42f));popText.fontStyle=FontStyles.Bold;popText.overflowMode=TextOverflowModes.Overflow;popText.outlineWidth=.12f;popText.outlineColor=new Color32(24,14,8,255);popText.gameObject.SetActive(false);
            countText=Text("Count in",hud,new Vector2(0,LaneY+2),new Vector2(320,120),96,new Color(1f,.90f,.60f));countText.fontStyle=FontStyles.Bold;countText.overflowMode=TextOverflowModes.Overflow;countText.outlineWidth=.12f;countText.outlineColor=new Color32(24,14,8,255);countText.gameObject.SetActive(false);
            for(int i=0;i<SparkCount;i++){var s=Box("Sparkle",hud,Vector2.zero,new Vector2(12,12),new Color(1f,.9f,.55f));s.sprite=StarSprite;s.gameObject.SetActive(false);sparks.Add(s);}
            // The listeners: a line at the bottom right, over the slots' height.
            listen=Plate("Karaoke listen",new Vector2(1,0),new Vector2(-18,150),new Vector2(640,42));
            listenText=Text("Text",listen,new Vector2(0,-1),new Vector2(620,34),19,new Color(1f,.95f,.85f));
            // (2.30.3) The vote: a card sized to its words (RU and EN), who sings what, five big stars with their key cap
            // under each, the chosen ones lit, and a short countdown bar. The result: a card of its own (below).
            vote=Plate("Karaoke vote",new Vector2(.5f,.5f),new Vector2(0,VoteY),new Vector2(600,VoteH));
            voteText=Text("Text",vote,new Vector2(0,78),new Vector2(1000,34),26,new Color(1f,.95f,.85f));voteText.fontStyle=FontStyles.Bold;voteText.overflowMode=TextOverflowModes.Overflow;
            voteWho=Text("Who",vote,new Vector2(0,45),new Vector2(1000,26),20,new Color(.88f,.90f,.94f));voteWho.overflowMode=TextOverflowModes.Overflow;
            voteStars=new Image[5];voteCaps=new Image[5];voteDigits=new TextMeshProUGUI[5];var star=StarTexture();
            for(int i=0;i<5;i++)
            {
                var s=new GameObject("Star "+(i+1),typeof(RectTransform),typeof(RawImage));s.layer=5;s.transform.SetParent(vote,false);var r=(RectTransform)s.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(-176+i*88,-4);r.sizeDelta=new Vector2(62,62);
                var raw=s.GetComponent<RawImage>();raw.texture=star;raw.raycastTarget=false;
                voteStars[i]=Box("Key",r,new Vector2(0,-46),new Vector2(30,26),new Color(.62f,.66f,.74f,1));voteCaps[i]=Box("Fill",voteStars[i].transform,Vector2.zero,new Vector2(28,24),new Color(.13f,.14f,.18f,1));
                voteDigits[i]=Text("Digit",voteStars[i].transform,new Vector2(0,0),new Vector2(28,24),17,new Color(.9f,.92f,.95f));voteDigits[i].fontStyle=FontStyles.Bold;voteDigits[i].overflowMode=TextOverflowModes.Overflow;voteDigits[i].text=(i+1).ToString();
            }
            markBacks=new Image[10];markDigits=new TextMeshProUGUI[10];
            for(int i=0;i<10;i++)
            {
                markBacks[i]=Box("Mark "+(i+1),vote,new Vector2(-225+i*50,-16),new Vector2(44,54),Color.clear);
                markDigits[i]=Text("Digit",markBacks[i].transform,Vector2.zero,new Vector2(44,40),28,Color.white);markDigits[i].fontStyle=FontStyles.Bold;markDigits[i].overflowMode=TextOverflowModes.Overflow;markDigits[i].text=(i+1).ToString();
                markBacks[i].gameObject.SetActive(false);
            }
            voteTime=Text("Time",vote,new Vector2(0,-79),new Vector2(1000,24),18,new Color(.80f,.83f,.90f));voteTime.overflowMode=TextOverflowModes.Overflow;
            voteBarBack=Box("Countdown",vote,new Vector2(0,-98),new Vector2(360,5),new Color(1,1,1,.12f));voteBar=Box("Left",voteBarBack.transform,new Vector2(-180,0),new Vector2(360,5),new Color(1f,.80f,.38f,.9f),new Vector2(0,.5f));
            ((RectTransform)voteBar.transform).anchorMin=((RectTransform)voteBar.transform).anchorMax=new Vector2(0,.5f);((RectTransform)voteBar.transform).anchoredPosition=Vector2.zero;
            // (2.41) The countdown as a ring at the stars' right, the seconds in it.
            voteRingBack=Box("Countdown ring",vote,new Vector2(-18,-4),new Vector2(42,42),new Color(1,1,1,.10f),new Vector2(1,.5f));voteRingBack.sprite=Ring;
            voteRing=Box("Left",voteRingBack.transform,Vector2.zero,new Vector2(42,42),new Color(1f,.80f,.38f,.95f));voteRing.sprite=Ring;voteRing.type=Image.Type.Filled;voteRing.fillMethod=Image.FillMethod.Radial360;voteRing.fillOrigin=(int)Image.Origin360.Top;voteRing.fillClockwise=false;
            voteRingText=Text("Ring seconds",voteRingBack.transform,Vector2.zero,new Vector2(40,24),16,new Color(1f,.95f,.85f));voteRingText.fontStyle=FontStyles.Bold;voteRingText.overflowMode=TextOverflowModes.Overflow;voteRingBack.gameObject.SetActive(false);
            // The result card: whose, which song, the final score big, its two parts and the points it adds.
            result=Plate("Karaoke result",new Vector2(.5f,.5f),new Vector2(0,VoteY),new Vector2(620,ResultH));
            resultCaption=Text("Caption",result,new Vector2(0,94),new Vector2(1000,22),16,new Color(.72f,.76f,.84f));resultCaption.fontStyle=FontStyles.Bold;resultCaption.overflowMode=TextOverflowModes.Overflow;
            resultWho=Text("Who",result,new Vector2(0,66),new Vector2(1000,32),27,new Color(1f,.84f,.42f));resultWho.fontStyle=FontStyles.Bold;resultWho.overflowMode=TextOverflowModes.Overflow;
            resultSong=Text("Song",result,new Vector2(0,37),new Vector2(1000,26),19,new Color(.90f,.92f,.96f));resultSong.overflowMode=TextOverflowModes.Overflow;
            resultTotal=Text("Total",result,new Vector2(0,-6),new Vector2(600,62),60,new Color(1f,.90f,.55f));resultTotal.fontStyle=FontStyles.Bold;resultTotal.overflowMode=TextOverflowModes.Overflow;
            for(int i=0;i<RevealMost;i++)
            {
                var b=Box("Jury mark",result,Vector2.zero,new Vector2(60,60),new Color(.42f,.32f,.10f,1));revealBacks.Add(b);
                var m=Text("Mark",b.transform,Vector2.zero,new Vector2(60,50),40,new Color(1f,.90f,.55f));m.fontStyle=FontStyles.Bold;m.overflowMode=TextOverflowModes.Overflow;revealMarks.Add(m);
                revealNames.Add(Text("Juror",b.transform,new Vector2(0,-46),new Vector2(90,20),15,new Color(.88f,.90f,.94f)));b.gameObject.SetActive(false);
            }
            resultNotes=Text("Notes",result,new Vector2(-112,-56),new Vector2(220,30),24,Color.white,TextAlignmentOptions.Center);resultNotes.overflowMode=TextOverflowModes.Overflow;
            resultStars=Text("Stars",result,new Vector2(112,-56),new Vector2(220,30),24,Color.white,TextAlignmentOptions.Center);resultStars.overflowMode=TextOverflowModes.Overflow;
            resultPointsBack=Box("Points",result,new Vector2(0,-94),new Vector2(200,28),new Color(.20f,.50f,.27f,.55f));
            resultPoints=Text("Text",resultPointsBack.transform,Vector2.zero,new Vector2(400,26),19,new Color(.80f,1f,.84f));resultPoints.fontStyle=FontStyles.Bold;resultPoints.overflowMode=TextOverflowModes.Overflow;
            resultText=resultWho;
            // (2.41) The two parts as bars under their numbers, the points flying into the singer's score.
            resultNotesBack=Box("Notes bar",result,new Vector2(-112,-77),new Vector2(180,5),new Color(1,1,1,.10f));resultNotesBar=Box("Fill",resultNotesBack.transform,Vector2.zero,new Vector2(0,5),KUi.Vk,new Vector2(0,.5f));
            resultStarsBack=Box("Stars bar",result,new Vector2(112,-77),new Vector2(180,5),new Color(1,1,1,.10f));resultStarsBar=Box("Fill",resultStarsBack.transform,Vector2.zero,new Vector2(0,5),KUi.Gold,new Vector2(0,.5f));
            resultFly=Text("Points fly",result,new Vector2(0,-6),new Vector2(300,40),30,new Color(.80f,1f,.84f));resultFly.fontStyle=FontStyles.Bold;resultFly.overflowMode=TextOverflowModes.Overflow;resultFly.gameObject.SetActive(false);
            // The evening's new best: a plate over the result card, a shine across it.
            best=Plate("Karaoke best",new Vector2(.5f,.5f),new Vector2(0,VoteY+ResultH/2+42),new Vector2(600,62));best.gameObject.AddComponent<RectMask2D>();
            bestShine=Box("Shine",best,Vector2.zero,new Vector2(90,90),new Color(1f,.92f,.65f,.22f));bestShine.sprite=Dot;
            bestText=Text("Text",best,new Vector2(0,10),new Vector2(1000,34),28,new Color(1f,.86f,.42f));bestText.fontStyle=FontStyles.Bold;bestText.overflowMode=TextOverflowModes.Overflow;
            bestSays=Text("Says",best,new Vector2(0,-17),new Vector2(1000,20),16,new Color(.92f,.93f,.97f));bestSays.overflowMode=TextOverflowModes.Overflow;
            foreach(var r in new[]{hud,call,sings,listen,vote,result,best})r.gameObject.SetActive(false);
        }
        static Texture2D star;
        internal static Texture2D StarTexture()
        {
            if(star)return star;const int n=48;star=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Karaoke star",wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=(x+.5f-n/2f)/(n/2f),dy=(y+.5f-n/2f)/(n/2f);float a=Mathf.Atan2(dy,dx),r=Mathf.Sqrt(dx*dx+dy*dy);
                // A five-pointed star: the edge's radius between .42 and 1 by the angle.
                float k=Mathf.Repeat(a-Mathf.PI/2,2*Mathf.PI/5)/(2*Mathf.PI/5);
                float edge=.42f+(.95f-.42f)*Mathf.Abs(k*2-1);float alpha=Mathf.Clamp01((edge-r)*n/2);px[y*n+x]=new Color32(255,255,255,(byte)(alpha*255));
            }
            star.SetPixels32(px);star.Apply();return star;
        }
        // ---- the singer's HUD
        /// (2.41) The lane runs by the video's clock: the now line stands at NowX, the next Ahead seconds of notes come in
        /// from the right, the sung ones go out to the left; nothing steps with the frame rate.
        const float NowX=150,Ahead=3.4f;
        int lastLine=-2,heardSeen;readonly Queue<(double beat,double tone,bool hit,bool gold)> trail=new Queue<(double,double,bool,bool)>();
        double shownScore;int lastScore,hudRun=-1,seenCombo,seenRating,lastCount=-1,shownCombo;float scorePopAt=-10,comboAt=-10,ratingAt=-10,countAt=-10,endAt=-10,sparkNext,laneMid=float.NaN;string ratingWord="";Color ratingColour;
        void HideFx(){DeskKit.Show(popText,false);DeskKit.Show(countText,false);DeskKit.Show(popBack,false);DeskKit.Show(countBack,false);DeskKit.Show(head,false);DeskKit.Show(sweep,false);foreach(var (k,_,_,_) in sparkOn)DeskKit.Show(sparks[k],false);sparkOn.Clear();}
        // The line of a song without notes: shown for LineFor seconds of being seen (an open desk does not use them up), once a song.
        const float LineFor=6,LineFade=.6f;int lineRun=-1;float lineSeen;string lineWas,listenWas;
        static string ShortTitle(JObject song){string t=Karaoke.Title(song);return t.Length>42?t.Substring(0,41).TrimEnd()+"…":t;}
        void SingerLine(bool show,string phase,JObject song)
        {
            if(Karaoke.RunN!=lineRun||phase=="called"){lineRun=Karaoke.RunN;lineSeen=0;}
            show&=lineSeen<LineFor+LineFade;DeskKit.Show(sings,show);if(!show)return;
            DeskKit.Say(lineText,"<color=#ffd76a>"+ShortTitle(song)+"</color>  ·  "+L.T("Вы поёте. Слова — на экране зала. Оценку дадут зрители."));
            if(lineText.text!=lineWas){lineWas=lineText.text;OneLine(sings,lineText,17);}lineGroup.alpha=Mathf.Clamp01((LineFor+LineFade-lineSeen)/LineFade);lineSeen+=Mathf.Min(Time.unscaledDeltaTime,.5f);
        }
        // A one-line plate is no wider than its words (640 at most, then the letters get smaller).
        static void OneLine(RectTransform plate,TextMeshProUGUI text,float points)
        {
            float w=text.GetPreferredValues(text.text).x*points/Mathf.Max(1,text.fontSize);float size=w>616?Mathf.Max(12,points*616/w):points;
            if(Mathf.Abs(text.fontSize-size)>.05f)text.fontSize=size;w=Mathf.Ceil(Mathf.Min(w,616))+24;if(Mathf.Abs(plate.sizeDelta.x-w)<1.5f)return;
            plate.sizeDelta=new Vector2(w,plate.sizeDelta.y);((RectTransform)text.transform).sizeDelta=new Vector2(w-16,((RectTransform)text.transform).sizeDelta.y);
            if(plate.Find("Edge") is RectTransform edge)edge.sizeDelta=new Vector2(w,edge.sizeDelta.y);
        }
        void Hud(string phase,JObject song,KSong notes,double t)
        {
            DeskKit.Say(hudTitle,ShortTitle(song));
            bool called=phase=="called";
            if(called||double.IsNaN(t))
            {
                HideFx();DeskKit.Say(calledText,called?L.T("Ваша очередь! Подойдите к микрофону на сцене — ведущий запустит песню.\nПойте в наушниках: так зал не услышит музыку дважды."):L.T("Видео загружается…"));
                float h=called?58:34;if(Mathf.Abs(call.sizeDelta.y-h)>.5f){call.sizeDelta=new Vector2(call.sizeDelta.x,h);if(call.Find("Edge") is RectTransform e)e.anchoredPosition=new Vector2(0,h/2-1.5f);}
                Widen(call,called?420:180,calledText);return;
            }
            KaraokeFx.Begin();
            float now=Time.unscaledTime,dt=Mathf.Min(Time.unscaledDeltaTime,.1f);bool fx=KaraokeFx.On,full=KaraokeFx.Full;
            if(Karaoke.RunN!=hudRun){hudRun=Karaoke.RunN;heardSeen=KaraokeMic.HeardCount;shownScore=0;lastScore=0;shownCombo=0;seenRating=KaraokeMic.RatingSerial;seenCombo=KaraokeMic.ComboSerial;endAt=-10;ratingAt=-10;lastCount=-1;laneMid=float.NaN;hudWipe.Reset();trail.Clear();HideFx();}
            // The score counts up to what the lines have earned (a small pop each time it grows).
            int score=KaraokeMic.Score;if(score<shownScore)shownScore=score;
            shownScore=fx?Math.Min(score,shownScore+Math.Max((score-shownScore)*(1-Math.Exp(-dt/.3)),900.0*dt)):score;
            if(score>lastScore)scorePopAt=now;lastScore=score;
            DeskKit.Say(hudScore,((int)Math.Round(shownScore)).ToString("N0").Replace(',',' '));Scale(hudScore,KaraokeFx.Pop(now-scorePopAt,.3f,.16f));
            // The streak of notes hit (from three on), popping as it grows.
            if(KaraokeMic.ComboSerial!=seenCombo){seenCombo=KaraokeMic.ComboSerial;if(KaraokeMic.Combo>shownCombo&&KaraokeMic.Combo>=3)comboAt=now;shownCombo=KaraokeMic.Combo;}
            DeskKit.Say(hudRating,!fx?KaraokeMic.Rating:shownCombo>=3?L.T("серия")+" <size=135%><b>×"+shownCombo+"</b></size>":"");Scale(hudRating,KaraokeFx.Pop(now-comboAt,.28f,.35f));
            double beat=notes.BeatAt(t);int line=notes.LineAt(beat);
            if(line!=lastLine){lastLine=line;}
            CountIn(notes,t,now,full);
            if(KaraokeMic.RatingSerial!=seenRating)
            {
                seenRating=KaraokeMic.RatingSerial;ratingAt=now;ratingWord=KaraokeMic.Rating;float part=KaraokeMic.RatingPart;
                ratingColour=part>=.85f?new Color(1f,.84f,.42f):part>=.6f?new Color(.62f,.95f,.66f):part>=.3f?new Color(.62f,.78f,1f):new Color(.72f,.74f,.80f);
            }
            float pps=(LaneW-NowX)/Ahead,ppb=(float)(notes.BeatSeconds*pps);float X(double b)=>NowX+(float)(b-beat)*ppb;
            if(line<0)
            {
                // The song's last line is behind: «Браво!» (after the last line's rating), a gold sweep, sparkles.
                DeskKit.Say(lyric,"");DeskKit.Say(lyricNext,"");foreach(var b in bars)DeskKit.Show(b,false);foreach(var dd in dots)DeskKit.Show(dd,false);DeskKit.Show(head,false);
                if(endAt<0){endAt=now;}
                float age=now-endAt-1f;
                if(age<0||!fx)RatingPop(now,full,fx);
                else
                {
                    if(full&&age<dt+.001f)for(int i=0;i<16;i++)Spark(new Vector2(-LaneW/2+LaneW*(i+.5f)/16,LaneY),1);
                    DeskKit.Show(popText,true);DeskKit.Show(popBack,true);DeskKit.Say(popText,L.T("Браво!"));float bs=full?Mathf.Max(.01f,KaraokeFx.OutBack(age/.35f)):1;Scale(popText,bs);popText.color=new Color(1f,.86f,.45f,Mathf.Clamp01(age/.2f));((RectTransform)popText.transform).anchoredPosition=new Vector2(0,LaneY);Back(popBack,popText,LaneY,bs,Mathf.Clamp01(age/.2f));
                    bool sw=full&&age<1.2f;DeskKit.Show(sweep,sw);
                    if(sw){var sr=(RectTransform)sweep.transform;sr.anchoredPosition=new Vector2(-70+(LaneW+140)*KaraokeFx.OutCubic(age/1.1f),0);Alpha(sweep,.55f*(1-age/1.2f));}
                }
                Sparks(now);KaraokeFx.End();return;
            }
            DeskKit.Show(sweep,false);
            RatingPop(now,full,fx);
            var l=notes.Lines[line];hudWipe.Apply(lyric,l,beat,Color.white,fx);
            DeskKit.Say(lyricNext,line==0&&beat<l.Start?"♪ "+Karaoke.Title(song):line+1<notes.Lines.Length?Lyric(notes.Lines[line+1],-1e9,false):"");
            // The notes near now (the line before to two after), their pitch round a middle that eases with them.
            int from=Math.Max(0,line-1),to=Math.Min(notes.Lines.Length-1,line+2);float lo=float.MaxValue,hi=float.MinValue;
            for(int li=from;li<=to;li++)foreach(var n in notes.Lines[li].Notes){if(!n.Scored)continue;float x0=X(n.Start),x1=X(n.Start+n.Len);if(x1<0||x0>LaneW)continue;lo=Mathf.Min(lo,n.Pitch);hi=Mathf.Max(hi,n.Pitch);}
            if(lo<=hi){float mid=(lo+hi)/2;laneMid=float.IsNaN(laneMid)?mid:Mathf.Lerp(laneMid,mid,1-Mathf.Exp(-dt/.5f));}
            if(float.IsNaN(laneMid))laneMid=0;float centre=laneMid;
            float Y(double p)=>Mathf.Clamp((float)(p-centre)*(LaneH/16f),-LaneH/2+6,LaneH/2-6);
            int k=0;float pulse=.5f+.5f*Mathf.Sin(now*7f);
            for(int li=from;li<=to;li++)foreach(var n in notes.Lines[li].Notes)
            {
                if(n.Len<=0)continue;float x0=X(n.Start),x1=X(n.Start+n.Len);if(x1<-4||x0>LaneW+4||k>=bars.Count)continue;
                var b=bars[k++];DeskKit.Show(b,true);var r=(RectTransform)b.transform;r.anchoredPosition=new Vector2(x0,Y(n.Pitch));r.sizeDelta=new Vector2(Mathf.Max(6,x1-x0-2),n.Golden?12:10);
                bool on=beat>=n.Start&&beat<n.Start+n.Len,past=beat>=n.Start+n.Len;Color c;
                if(!n.Scored)c=new Color(.6f,.62f,.68f,.35f);
                else if(past){float f=KaraokeMic.NoteHit.TryGetValue(n,out float v)?v:0;c=f>=.5f?(n.Golden?new Color(1f,.86f,.40f,.95f):new Color(.98f,.90f,.62f,.85f)):new Color(.40f,.44f,.55f,.55f);}
                else if(on&&KaraokeMic.Hit)c=n.Golden?new Color(1f,.93f,.58f,1):new Color(1f,.88f,.50f,1);
                else if(n.Golden)c=new Color(1f,.80f,.30f,fx?.70f+.30f*pulse:(on?1:.8f));
                else c=new Color(.55f,.72f,1f,on?1:.72f);
                DeskKit.Tint(b,c);
            }
            for(;k<bars.Count;k++)DeskKit.Show(bars[k],false);
            // The voice: each analysed block (the tone moved to the note's octave) as a dot where it was sung, scrolling out
            // to the left with the notes; gold where it hit, faint coral where it missed; the head at the now line glows.
            if(KaraokeMic.HeardCount-heardSeen>KaraokeMic.HeardRing)heardSeen=KaraokeMic.HeardCount-KaraokeMic.HeardRing;
            for(;heardSeen<KaraokeMic.HeardCount;heardSeen++){var e=KaraokeMic.Heard[heardSeen%KaraokeMic.HeardRing];trail.Enqueue((e.Beat,e.Tone,e.Hit,e.Gold));}
            while(trail.Count>DotCount)trail.Dequeue();
            int d=0;double headTone=double.NaN,headBeat=double.NaN;
            foreach(var e in trail)
            {
                if(double.IsNaN(e.tone)||d>=dots.Count)continue;float x=X(e.beat);if(x<-8)continue;
                var dot=dots[d++];DeskKit.Show(dot,true);float sz=e.hit&&fx?12:8;var rr=(RectTransform)dot.transform;rr.anchoredPosition=new Vector2(x-sz/2,Y(e.tone));rr.sizeDelta=new Vector2(sz,sz);
                float fade=Mathf.Clamp01(x/NowX);DeskKit.Tint(dot,e.hit?new Color(1f,e.gold?.92f:.97f,e.gold?.62f:.82f,.35f+.65f*fade):new Color(1f,.45f,.42f,.25f+.55f*fade));headTone=e.tone;headBeat=e.beat;
            }
            for(;d<dots.Count;d++)DeskKit.Show(dots[d],false);
            // The head: the newest voiced block, if it is recent (within ~0.2 s of the now line).
            bool voiced=fx&&!double.IsNaN(headTone)&&X(headBeat)>NowX-30;DeskKit.Show(head,voiced);
            if(voiced)
            {
                float hs=(KaraokeMic.Hit?20:15)*(full?1+.08f*Mathf.Sin(now*12):1);var hr=(RectTransform)head.transform;hr.anchoredPosition=new Vector2(NowX-hs/2,Y(headTone));hr.sizeDelta=new Vector2(hs,hs);
                DeskKit.Tint(head,KaraokeMic.Hit?new Color(1f,.85f,.38f,1):new Color(1f,.50f,.45f,.85f));
                if(full&&KaraokeMic.Hit&&KaraokeMic.Note!=null&&KaraokeMic.Note.Golden&&now>=sparkNext){sparkNext=now+.06f;Spark(new Vector2(-LaneW/2+NowX,LaneY+Y(headTone)),2);}
            }
            Alpha(nowGlow,fx&&KaraokeMic.Hit&&voiced?.22f:.10f);
            Sparks(now);KaraokeFx.End();
        }
        /// 3, 2, 1 in the last three seconds before the first line, «Поём!» as it starts.
        void CountIn(KSong notes,double t,float now,bool full)
        {
            double first=notes.Lines.Length>0?notes.TimeOf(notes.Lines[0].Start):0,left=first-t;
            int n=!KaraokeFx.On?-1:left>0&&left<=3.0?(int)Math.Ceiling(left):left<=0&&left>-.7?0:-1;
            DeskKit.Show(countText,n>=0);DeskKit.Show(countBack,n>=0);if(n<0){lastCount=-1;return;}
            if(n!=lastCount){lastCount=n;countAt=now;DeskKit.Say(countText,n>0?n.ToString():L.T("Поём!"));}
            float frac=n>0?(float)(n-left):(float)(-left/.7);
            float s=full?(n>0?Mathf.Lerp(1.6f,1f,KaraokeFx.OutCubic(frac/.3f)):Mathf.Max(.01f,KaraokeFx.OutBack(frac/.25f))):1;
            float a=n>0?1-Mathf.SmoothStep(0,1,(frac-.55f)/.45f):1-Mathf.SmoothStep(0,1,(frac-.5f)/.5f);
            Scale(countText,s);Alpha(countText,a);Scale(countBack,Mathf.Min(s,1.15f));Alpha(countBack,.85f*a);
        }
        /// The line's rating over the lane: in with a small overshoot, held, faded out rising a little.
        void RatingPop(float now,bool full,bool fx)
        {
            float age=now-ratingAt;bool on=fx&&age<1.6f&&!string.IsNullOrEmpty(ratingWord);DeskKit.Show(popText,on);DeskKit.Show(popBack,on);if(!on)return;
            DeskKit.Say(popText,ratingWord);float s=full?Mathf.Lerp(.6f,1f,KaraokeFx.OutBack(age/.25f)):1;Scale(popText,s);
            var c=ratingColour;c.a=Mathf.Clamp01(age/.12f)*(1-Mathf.SmoothStep(0,1,(age-1.1f)/.5f));popText.color=c;float y=LaneY+(full?age*8:0);((RectTransform)popText.transform).anchoredPosition=new Vector2(0,y);
            Back(popBack,popText,y,s,c.a);
        }
        /// A pop's backing: as wide as its words, at its height, faded with it.
        static void Back(Image back,TextMeshProUGUI text,float y,float scale,float alpha)
        {
            var r=(RectTransform)back.transform;float w=Mathf.Ceil(text.GetPreferredValues(text.text).x)+56;if(Mathf.Abs(r.sizeDelta.x-w)>1)r.sizeDelta=new Vector2(w,r.sizeDelta.y);
            r.anchoredPosition=new Vector2(0,y);Scale(back,scale);Alpha(back,.78f*alpha);
        }
        void Spark(Vector2 at,int n)
        {
            for(int i=0;i<n;i++)
            {
                int k=-1;for(int j=0;j<sparks.Count;j++)if(!sparks[j].gameObject.activeSelf){k=j;break;}if(k<0)return;
                sparkOn.Add((k,Time.unscaledTime,at,new Vector2(UnityEngine.Random.Range(-60f,60f),UnityEngine.Random.Range(30f,110f))));DeskKit.Show(sparks[k],true);
            }
        }
        void Sparks(float now)
        {
            for(int i=sparkOn.Count-1;i>=0;i--)
            {
                var (k,born,at,vel)=sparkOn[i];float age=now-born;var img=sparks[k];if(age>.7f){DeskKit.Show(img,false);sparkOn.RemoveAt(i);continue;}
                var r=(RectTransform)img.transform;r.anchoredPosition=at+vel*age+new Vector2(0,-60*age*age);float s=14*(1-age/.7f)+4;r.sizeDelta=new Vector2(s,s);r.localRotation=Quaternion.Euler(0,0,age*220);img.color=new Color(1f,.9f,.55f,1-age/.7f);
            }
        }
        /// A line's words, the ones sung so far gold.
        internal static string Lyric(KLine l,double beat,bool highlight)
        {
            var sb=new System.Text.StringBuilder();bool open=false;
            foreach(var n in l.Notes)
            {
                bool sung=highlight&&beat>=n.Start;string text=n.Text.Replace("~","").Replace("<","").Replace(">","");
                if(sung&&!open){sb.Append("<color=#ffd76a>");open=true;}
                if(!sung&&open){sb.Append("</color>");open=false;}
                sb.Append(text);
            }
            if(open)sb.Append("</color>");return sb.ToString().Trim();
        }
        // ---- the vote and the result
        const float VoteY=100,VoteH=210,ResultH=232;
        /// A plate made as wide as its widest words (never narrower than `least`), its gold edge with it.
        static void Widen(RectTransform plate,float least,params TextMeshProUGUI[] texts)
        {
            float w=least;foreach(var t in texts)if(t&&t.gameObject.activeSelf&&!string.IsNullOrEmpty(t.text))w=Mathf.Max(w,t.GetPreferredValues(t.text).x+72);
            w=Mathf.Min(Mathf.Ceil(w),1180);if(Mathf.Abs(plate.sizeDelta.x-w)<.5f)return;plate.sizeDelta=new Vector2(w,plate.sizeDelta.y);
            var edge=plate.Find("Edge") as RectTransform;if(edge)edge.sizeDelta=new Vector2(w,edge.sizeDelta.y);
        }
        int voteRun=-1,lastMine,resultRun=-1;float voteAt=-10,bounceAt=-10,resultAt=-10;
        void Vote(bool singer)
        {
            var run=Karaoke.Run;string name=(string)run?["name"]??"";int mine=Karaoke.VoteFor(Karaoke.RunN);float now=Time.unscaledTime;bool fx=KaraokeFx.On,full=KaraokeFx.Full;
            if(Karaoke.RunN!=voteRun){voteRun=Karaoke.RunN;voteAt=now;lastMine=mine;bounceAt=-10;}
            if(mine!=lastMine){lastMine=mine;if(mine>0)bounceAt=now;}
            bool juror=Karaoke.Judging;int jurors=Karaoke.Jurors;
            DeskKit.Say(voteText,singer?jurors>0?L.T("Жюри и зрители ставят оценку"):L.T("Зрители ставят оценку"):juror?L.T("Жюри, ваша оценка"):jurors>0?L.T("Оцените выступление · решает жюри"):L.T("Оцените выступление"));
            DeskKit.Say(voteWho,"<color=#ffd76a>"+StageRoles.Clean(name)+"</color>"+Titles.Inline(Titles.Of((int?)run?["actor"]??0,name),Mathf.Min(Titles.Most,58-name.Length-Karaoke.Title(Karaoke.RunSong).Length))+" — «"+Karaoke.Title(Karaoke.RunSong)+"»");
            for(int i=0;i<5;i++)
            {
                var holder=voteStars[i].transform.parent;DeskKit.Show(holder,!singer&&!juror);var raw=holder.GetComponent<RawImage>();
                bool lit=mine>i;var c=lit?new Color(1f,.82f,.3f):new Color(.40f,.43f,.50f,.85f);if(raw.color!=c)raw.color=c;
                bool chosen=mine==i+1;DeskKit.Tint(voteStars[i],chosen?new Color(1f,.84f,.42f,1):new Color(.62f,.66f,.74f,1));DeskKit.Tint(voteCaps[i],chosen?new Color(.42f,.32f,.10f,1):new Color(.13f,.14f,.18f,1));
                // (2.41) The stars come in one by one; the chosen one bounces, the lit ones before it ripple.
                float s=full?KaraokeFx.OutBack((now-voteAt-.09f*i)/.32f):1;
                if(chosen)s*=KaraokeFx.Pop(now-bounceAt,.42f,.5f);else if(lit)s*=KaraokeFx.Pop(now-bounceAt-.05f*(mine-1-i),.3f,.18f);
                Scale(holder,Mathf.Max(.01f,s));
            }
            for(int i=0;i<10;i++)
            {
                DeskKit.Show(markBacks[i],juror);if(!juror)continue;bool chosen=mine==i+1;
                DeskKit.Tint(markBacks[i],chosen?new Color(1f,.80f,.38f,1):new Color(.17f,.18f,.24f,1));DeskKit.Tint(markDigits[i],chosen?new Color(.16f,.09f,.02f,1):new Color(.92f,.94f,.97f,1));
                Scale(markBacks[i],Mathf.Max(.01f,(full?KaraokeFx.OutBack((now-voteAt-.05f*i)/.3f):1)*(chosen?KaraokeFx.Pop(now-bounceAt,.42f,.3f):1)));
            }
            ulong until=(ulong?)run?["vote_until"]??0;double left=until>0?(until-NativeProps.TickNow())/(double)NativeCabaretClient.TickHz:0;
            int votes=(int?)run?["votes"]??0;
            DeskKit.Say(voteTime,(singer?"":mine>0?L.T("ваша оценка: ")+mine+(juror?" · ":"★ · "):Pad.On?Pad.Word("dpad/down")+" + "+Pad.Word("leftShoulder")+"/"+Pad.Word("rightShoulder")+" · ":juror?L.T("клавиши 1–9, 0 — это 10 · "):L.T("клавиши 1–5 · "))+(jurors>0?L.T("жюри: ")+Karaoke.Marked+L.T(" из ")+jurors+" · ":"")+L.T("голосов: ")+votes+(left>0?" · "+Mathf.CeilToInt((float)left)+L.T(" с"):""));
            float part=Mathf.Clamp01((float)left/20f);var bar=(RectTransform)voteBar.transform;bar.sizeDelta=new Vector2(360*part,5);
            // The countdown ring (the listeners' card; the singer's compact one keeps the bar).
            bool ring=fx&&!singer;DeskKit.Show(voteRingBack,ring);DeskKit.Show(voteBarBack,!ring);
            if(ring)
            {
                voteRing.fillAmount=part;float l5=Mathf.Clamp01((float)left/5f);DeskKit.Tint(voteRing,Color.Lerp(new Color(1f,.42f,.36f,.95f),new Color(1f,.80f,.38f,.95f),l5));
                DeskKit.Say(voteRingText,left>0?Mathf.CeilToInt((float)left).ToString():"0");
                Scale(voteRingBack,left<5&&left>0&&full?1+.08f*Mathf.Max(0,Mathf.Sin((float)(left-Math.Floor(left))*Mathf.PI)):1);
            }
            // The singer has no stars to press: a shorter card, the count and the countdown under the names.
            float h=singer?132:VoteH;if(Mathf.Abs(vote.sizeDelta.y-h)>.5f)
            {
                vote.sizeDelta=new Vector2(vote.sizeDelta.x,h);var edge=vote.Find("Edge") as RectTransform;if(edge)edge.anchoredPosition=new Vector2(0,h/2-1.5f);
                float top=h/2;((RectTransform)voteText.transform).anchoredPosition=new Vector2(0,top-27);((RectTransform)voteWho.transform).anchoredPosition=new Vector2(0,top-60);
                ((RectTransform)voteTime.transform).anchoredPosition=new Vector2(0,-top+26);((RectTransform)voteBarBack.transform).anchoredPosition=new Vector2(0,-top+7);
            }
            Widen(vote,singer?520:juror?680:560,voteText,voteWho,voteTime);
            // The card itself comes up from a little smaller.
            Scale(vote,full?Mathf.Lerp(.92f,1f,KaraokeFx.OutBack((now-voteAt)/.3f)):1);
        }
        void Result()
        {
            var r=Karaoke.Run?["result"];if(r==null){foreach(var t in new[]{resultWho,resultSong,resultTotal,resultNotes,resultStars,resultPoints})DeskKit.Say(t,"");return;}
            float now=Time.unscaledTime;bool fx=KaraokeFx.On,full=KaraokeFx.Full;if(Karaoke.RunN!=resultRun){resultRun=Karaoke.RunN;resultAt=now;}float age=fx?now-resultAt:99;
            var marks=Karaoke.Marks;int? jury=Karaoke.Mark(r);bool revealing=Karaoke.Revealing;if(marks!=null&&fx)age=(float)(Karaoke.ResultAge-KReveal.Length(marks.Count));
            RevealCard(marks,revealing);
            int votes=(int?)r["votes"]??0;var pitch=r["pitch"];bool notes=pitch!=null&&pitch.Type==JTokenType.Integer;int total=(int?)r["total"]??0,points=(int?)r["points"]??0;
            DeskKit.Say(resultCaption,revealing?L.T("ОЦЕНКИ ЖЮРИ"):L.T("ИТОГ ВЫСТУПЛЕНИЯ"));
            DeskKit.Say(resultWho,StageRoles.Clean((string)r["name"]));TitleTag.Set(resultWho,Titles.Of((int?)r["actor"]??0,(string)r["name"]),.62f,result.sizeDelta.x-48);DeskKit.Say(resultSong,"«"+(string)r["title"]+"»"+(jury!=null&&votes>0&&!revealing?L.T(" · зрители ")+Karaoke.Stars((int?)r["stars"]??0)+"★ ("+votes+")":""));
            foreach(var part in new Component[]{resultTotal,resultNotes,resultStars})DeskKit.Show(part,!revealing);
            if(revealing){foreach(var part in new Component[]{resultNotesBack,resultStarsBack,resultFly,resultPointsBack})DeskKit.Show(part,false);Widen(result,620,resultWho,resultSong);Scale(result,full?Mathf.Lerp(.92f,1f,KaraokeFx.OutBack((now-resultAt)/.3f)):1);return;}
            // (2.41) The total counts up; then the points fly down into the singer's score.
            float up=KaraokeFx.OutCubic((age-.15f)/1.3f);
            DeskKit.Say(resultTotal,((int)Math.Round(total*up)).ToString("N0").Replace(',',' '));Scale(resultTotal,KaraokeFx.Pop(age-1.45f,.3f,.14f));
            const string dim="<color=#a9b1c0><size=78%>";
            DeskKit.Say(resultNotes,dim+L.T("ноты")+"</size></color>  "+(notes?((int)pitch).ToString("N0").Replace(',',' '):"—"));
            DeskKit.Say(resultStars,dim+(jury!=null?L.T("жюри"):L.T("зрители"))+"</size></color>  "+(jury!=null?Karaoke.Stars(jury.Value)+" ("+marks?.Count+")":votes>0?Karaoke.Stars((int?)r["stars"]??0)+"★ ("+votes+")":"—"));
            // The notes against the audience, each as a bar of its own most.
            DeskKit.Show(resultNotesBack,fx);DeskKit.Show(resultStarsBack,fx);
            if(fx)
            {
                float grow1=KaraokeFx.OutCubic((age-.35f)/.8f),grow2=KaraokeFx.OutCubic((age-.55f)/.8f);
                ((RectTransform)resultNotesBar.transform).sizeDelta=new Vector2(180*Mathf.Clamp01(notes?(int)pitch/10000f:0)*grow1,5);
                ((RectTransform)resultStarsBar.transform).sizeDelta=new Vector2(180*Mathf.Clamp01(jury!=null?jury.Value/1000f:votes>0?((int?)r["stars"]??0)/500f:0)*grow2,5);
            }
            // The singer's score in the evening (the world has already added these points): «+N очков · всего M», M counting up as the points land.
            int all=(int?)NativeCabaretClient.World?["quest"]?["scores"]?.FirstOrDefault(l=>(int?)l["actor"]==(int?)r["actor"])?["points"]??-1;
            bool flying=full&&age>=1.45f&&age<1.9f&&points>0,landed=age>=1.9f||!full;
            DeskKit.Show(resultFly,flying);
            if(flying){float k=(age-1.45f)/.45f;var fr=(RectTransform)resultFly.transform;fr.anchoredPosition=Vector2.Lerp(new Vector2(0,-6),new Vector2(0,-94),KaraokeFx.OutCubic(k));DeskKit.Say(resultFly,"+"+points);Scale(resultFly,Mathf.Lerp(1.25f,.75f,k));Alpha(resultFly,1-k*k);}
            DeskKit.Show(resultPointsBack,landed);
            string tail=all>=points&&all>0&&fx?L.T(" · всего ")+Math.Round(Mathf.Lerp(all-points,all,KaraokeFx.OutCubic((age-1.9f)/.6f))):"";
            DeskKit.Say(resultPoints,"+"+points+L.T(" очков")+tail);Scale(resultPointsBack,KaraokeFx.Pop(age-1.9f,.32f,.3f));
            var pb=(RectTransform)resultPointsBack.transform;float pw=Mathf.Ceil(resultPoints.GetPreferredValues(resultPoints.text).x)+28;if(Mathf.Abs(pb.sizeDelta.x-pw)>.5f)pb.sizeDelta=new Vector2(pw,28);
            Widen(result,620,resultWho,resultSong);
            Scale(result,full&&marks==null?Mathf.Lerp(.92f,1f,KaraokeFx.OutBack(age/.3f)):1);
        }
        void RevealCard(JArray marks,bool on)
        {
            int count=marks?.Count??0,n=Math.Min(count,RevealMost);double age=Karaoke.ResultAge;int shown=on?KReveal.Shown(count,age):0;float pitch=n>0?Mathf.Min(96,580f/n):0,size=Mathf.Min(60,pitch*.86f);
            for(int i=0;i<RevealMost;i++)
            {
                bool seen=i<n&&i<shown;DeskKit.Show(revealBacks[i],seen);if(!seen)continue;
                var box=(RectTransform)revealBacks[i].transform;box.anchoredPosition=new Vector2((i-(n-1)/2f)*pitch,-18);box.sizeDelta=new Vector2(size,60);
                DeskKit.Say(revealMarks[i],((int?)marks[i]["mark"]??0).ToString());revealMarks[i].fontSize=Mathf.Min(40,size*.7f);
                revealNames[i].rectTransform.sizeDelta=new Vector2(pitch-6,20);DeskKit.Say(revealNames[i],StageRoles.Clean((string)marks[i]["name"]));
                Scale(box,KaraokeFx.Pop((float)(age-KReveal.At(count,i)),.35f,.35f));
            }
        }
        /// The evening's new best: a gold plate over the result for everybody, a shine passing over it, gone after 8 s.
        void Best(string phase,bool covered)
        {
            float now=Time.unscaledTime,age=now-KaraokeFx.BestAt;bool on=KaraokeFx.On&&KaraokeFx.BestRun==Karaoke.RunN&&phase=="result"&&age<8&&!covered;DeskKit.Show(best,on);if(!on)return;
            DeskKit.Say(bestText,L.T("НОВЫЙ РЕКОРД ВЕЧЕРА"));
            string Num(int v)=>v.ToString("N0").Replace(',',' ');
            DeskKit.Say(bestSays,"<color=#ffd76a>"+(string)Karaoke.Run?["name"]+"</color> · "+Num(KaraokeFx.BestNow)+L.T(" (было ")+Num(KaraokeFx.BestWas)+")");
            Widen(best,600,bestText,bestSays);
            bool full=KaraokeFx.Full;Scale(best,full?Mathf.Max(.01f,KaraokeFx.OutBack(age/.4f)):1);
            float fade=1-Mathf.Clamp01((age-7.4f)/.6f);Alpha(bestText,fade);Alpha(bestSays,fade);
            var sr=(RectTransform)bestShine.transform;float w=best.sizeDelta.x;float k=Mathf.Repeat(age,2.2f)/1.1f;DeskKit.Show(bestShine,full&&k<1);
            if(full&&k<1)sr.anchoredPosition=new Vector2(-w/2-60+(w+120)*k,0);
        }

        // ---- reactions: a short sound where the person is, a sign over their head
        ulong lastReaction;readonly List<(Transform sign,float born,Vector3 from)> signs=new List<(Transform,float,Vector3)>();
        void Reactions(JObject state)
        {
            ulong newest=lastReaction;
            if(state["reactions"] is JArray all)
                foreach(var r in all)
                {
                    ulong tick=(ulong?)r[2]??0;if(tick<=lastReaction)continue;newest=Math.Max(newest,tick);
                    if(lastReaction==0)continue; // first sight: no burst of old ones
                    int actor=(int?)r[0]??0,kind=(int?)r[1]??1;var at=actor==Karaoke.Me&&Camera.main?Camera.main.transform.position:NativeCabaretClient.FindGuest(actor)?.position;
                    if(at==null)continue;KaraokeSounds.Play(kind,at.Value,actor==Karaoke.Me);KaraokeSounds.Clap();
                    // (2.41) Floating claps / a heart and stars from the pool (KaraokeParticles); the 2.31 star sign with effects off.
                    if(actor!=Karaoke.Me){if(KaraokeFx.On)KaraokeParticles.Reaction(kind,at.Value+Vector3.up*2.0f);else Sign(kind,at.Value+Vector3.up*2.15f);}
                }
            if(lastReaction==0&&newest==0)newest=1;
            lastReaction=newest;KaraokeSounds.Bed();
            for(int i=signs.Count-1;i>=0;i--)
            {
                var (s,born,from)=signs[i];float age=Time.time-born;if(!s||age>1.3f){if(s)Destroy(s.gameObject);signs.RemoveAt(i);continue;}
                s.position=from+Vector3.up*age*.5f;if(Camera.main)s.rotation=Quaternion.LookRotation(s.position-Camera.main.transform.position);
                var m=s.GetComponent<Renderer>().material;var c=m.color;c.a=Mathf.Clamp01(1.3f-age)*.95f;m.color=c;
            }
        }
        static Material signMaterial;
        void Sign(int kind,Vector3 at)
        {
            if(signs.Count>=16)return;
            var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name="Karaoke reaction";Destroy(q.GetComponent<Collider>());q.transform.localScale=Vector3.one*(kind==2?.34f:.28f);
            var r=q.GetComponent<Renderer>();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
            if(!signMaterial)signMaterial=new Material(Shader.Find("Sprites/Default")){mainTexture=StarTexture()};
            r.material=new Material(signMaterial){color=kind==2?new Color(1f,.82f,.3f,.95f):new Color(.8f,.9f,1f,.95f)};
            q.transform.position=at;signs.Add((q.transform,Time.time,at));
        }
        // ---- the lyrics across the top of the hall's screen, in its upper part (the curtain valance, nearer the hall, hides the top fifth from the floor) (a song with notes), for everybody, at their own (delayed) time
        StageRoles stageRoles;float stageLook;
        GameObject band;TextMeshPro bandLine,bandNext,bandMeter,bandName;Transform bandMic,bandPlate;Material bandGlow;float glowShown;KLine bandLineRef;bool bandResult;
        static Texture2D micTexture,glowTexture;
        /// A stage microphone (round grille on a stem with a ring), white, for the singer's name plate.
        static Texture2D MicTexture()
        {
            if(micTexture)return micTexture;const int n=64;micTexture=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Karaoke microphone",wrapMode=TextureWrapMode.Clamp};var px=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float fx=(x+.5f)/n*2-1,fy=(y+.5f)/n*2-1;
                float headD=Mathf.Sqrt(fx*fx+(fy-.42f)*(fy-.42f));float grille=Mathf.Clamp01((.40f-headD)*30);
                float lines=grille>0&&(Mathf.Repeat((fx+fy)*7,1)<.18f||Mathf.Repeat((fx-fy)*7,1)<.18f)?.72f:1;
                float stem=Mathf.Clamp01((.09f-Mathf.Abs(fx))*30)*(fy<.05f&&fy>-.62f?1:0);
                float ring=fy<.06f&&fy>-.02f?Mathf.Clamp01((.22f-Mathf.Abs(fx))*30):0;
                float foot=Mathf.Clamp01((.34f-Mathf.Abs(fx))*30)*(fy<-.6f&&fy>-.74f?1:0);
                float a=Mathf.Max(grille,Mathf.Max(stem,Mathf.Max(ring,foot)));byte v=(byte)(255*(grille>0?lines:1));px[y*n+x]=new Color32(v,v,v,(byte)(255*a));
            }
            micTexture.SetPixels32(px);micTexture.Apply();return micTexture;
        }
        /// A soft rounded rectangle (the strip's golden glow).
        static Texture2D GlowTexture()
        {
            if(glowTexture)return glowTexture;const int w=128,h=32;glowTexture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Karaoke strip glow",wrapMode=TextureWrapMode.Clamp};var px=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){float dx=Mathf.Max(0,Mathf.Abs(x+.5f-w/2f)-(w/2f-12))/12f,dy=Mathf.Max(0,Mathf.Abs(y+.5f-h/2f)-(h/2f-12))/12f;float d=Mathf.Sqrt(dx*dx+dy*dy);float a=Mathf.Clamp01(1-d);px[y*w+x]=new Color32(255,255,255,(byte)(255*a*a));}
            glowTexture.SetPixels32(px);glowTexture.Apply();return glowTexture;
        }
        // The strip on the hall's screen: its middle, its height, the width of its words, the plates under it (from its middle).
        const float BandY=3f,BandH=1.46f,BandWide=StageScreen.Free*2,PlateY=-BandH/2-.23f;Transform bandScore,bandScoreRule;
        void Next(string words){if(bandNext.text==words)return;bandNext.fontSize=2.6f;float w=bandNext.GetPreferredValues(words,float.PositiveInfinity,float.PositiveInfinity).x;if(w>BandWide)bandNext.fontSize=2.6f*BandWide/w;bandNext.text=words;}
        void Hall(KSong notes,double t)
        {
            if(!stageRoles&&Time.unscaledTime>=stageLook){stageLook=Time.unscaledTime+2;stageRoles=FindObjectOfType<StageRoles>();}
            var stage=stageRoles?stageRoles.transform:null;float now=Time.unscaledTime;
            // (2.41) After a song, the strip shows its result for a few seconds (and the evening's new best).
            var result=Karaoke.Run?["result"] as JObject;var marks=Karaoke.Marks;bool revealing=Karaoke.Revealing;float reveal=marks!=null?(float)KReveal.Length(marks.Count):0;
            bool resultMode=(KaraokeFx.On||revealing)&&Karaoke.Phase=="result"&&result!=null&&now-KaraokeFx.PhaseAt<8+reveal&&stage;
            // (Not before the picture: till then the loading card says it all, and the two lay over each other. But a song that runs without one has its words.)
            bool on=notes!=null&&!double.IsNaN(t)&&stage&&(StageVeil.Has("video")||StageVeil.Has("cast")||ScreenVideo.Blind)||resultMode;
            if(!on){if(band&&band.activeSelf)band.SetActive(false);bandLineRef=null;return;}
            if(!band)
            {
                bandMarks.Clear();band=new GameObject("Karaoke lyrics");band.transform.SetParent(stage,false);band.transform.localPosition=new Vector3(0,BandY,7.15f);
                var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);panel.name="Band";Destroy(panel.GetComponent<Collider>());panel.transform.SetParent(band.transform,false);panel.transform.localScale=new Vector3(StageScreen.Wide,BandH,1);
                var r=panel.GetComponent<Renderer>();r.sharedMaterial=new Material(Shader.Find("Sprites/Default")){color=new Color(.02f,.03f,.07f,.9f),renderQueue=3000};r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                // The screen's picture is a transparent material too (queue 3000), and transparent things are drawn far to
                // near by their centres: from the hall floor this strip's centre, above the screen's, is the farther one, so
                // the picture was drawn over it (2.31 frames). A sorting order puts the strip after the screen at any height.
                r.sortingOrder=10;
                Transform Quad(string name,Vector3 at,Vector3 size,Material m,int order){var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name=name;Destroy(q.GetComponent<Collider>());q.transform.SetParent(band.transform,false);q.transform.localPosition=at;q.transform.localScale=size;var qr=q.GetComponent<Renderer>();qr.sharedMaterial=m;qr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;qr.receiveShadows=false;qr.sortingOrder=order;return q.transform;}
                // (2.41) A warm glow round the strip that breathes on a golden note (behind the panel, one quad).
                bandGlow=new Material(Shader.Find("Sprites/Default")){mainTexture=GlowTexture(),color=new Color(1f,.80f,.36f,0),renderQueue=3000};Quad("Glow",new Vector3(0,0,.01f),new Vector3(StageScreen.Wide+.7f,BandH+.7f,1),bandGlow,9);
                // The singer's name plate under the strip: a dark plate with a gold rule, a microphone that bobs on the beat, the name; the
                // score so far has one of its own at the right. (All of it, as the words, within what the side curtains leave free.)
                bandPlate=Quad("Name plate",new Vector3(-StageScreen.Free+1.25f,PlateY,0),new Vector3(2.5f,.46f,1),new Material(Shader.Find("Sprites/Default")){color=new Color(.05f,.035f,.07f,.94f),renderQueue=3000},10);
                var gold=new Material(Shader.Find("Sprites/Default")){color=new Color(1f,.80f,.38f,.95f),renderQueue=3000};Quad("Name rule",new Vector3(-StageScreen.Free+1.25f,PlateY+.222f,-.005f),new Vector3(2.5f,.03f,1),gold,11);
                bandScore=Quad("Score plate",new Vector3(StageScreen.Free-.8f,PlateY,0),new Vector3(1.6f,.46f,1),bandPlate.GetComponent<Renderer>().sharedMaterial,10);bandScoreRule=Quad("Score rule",new Vector3(StageScreen.Free-.8f,PlateY+.222f,-.005f),new Vector3(1.6f,.03f,1),gold,11);
                bandMic=Quad("Microphone",new Vector3(-StageScreen.Free+.24f,PlateY,-.02f),new Vector3(.40f,.40f,1),new Material(Shader.Find("Sprites/Default")){mainTexture=MicTexture(),color=new Color(1f,.88f,.60f,1),renderQueue=3000},11);
                TextMeshPro Line(string name,Vector3 at,Vector2 size,float points,Color colour){var go=new GameObject(name);go.transform.SetParent(band.transform,false);go.transform.localPosition=at;var t2=go.AddComponent<TextMeshPro>();var face=StageScreen.Face;if(face)t2.font=face;t2.rectTransform.sizeDelta=size;t2.enableAutoSizing=true;t2.fontSizeMin=.5f;t2.fontSizeMax=points;t2.color=colour;t2.alignment=TextAlignmentOptions.Center;t2.textWrappingMode=TextWrappingModes.NoWrap;t2.overflowMode=TextOverflowModes.Overflow;t2.richText=true;t2.sortingOrder=11;return t2;}
                // The current line is the biggest thing on it (about 0.45 m capitals: readable from the back of the hall), the next smaller.
                bandLine=Line("Line",new Vector3(0,.17f,-.02f),new Vector2(BandWide,1.06f),14f,Color.white);
                bandNext=Line("Next",new Vector3(0,-BandH/2+.21f,-.02f),new Vector2(BandWide,.3f),3.2f,new Color(.8f,.84f,.92f));
                // A fixed size, not auto-fit: about 0.45 m letters (0.078 m per point, measured); a long line takes two rows (StageScreen.Fit).
                bandLine.enableAutoSizing=false;bandLine.fontSize=6;bandLine.lineSpacing=-18;bandNext.enableAutoSizing=false;bandNext.fontSize=2.6f;
                bandMeter=Line("Meter",new Vector3(StageScreen.Free-.8f,PlateY,-.02f),new Vector2(1.5f,.36f),3f,new Color(1f,.84f,.42f));
                bandName=Line("Name",new Vector3(-StageScreen.Free+1.46f,PlateY,-.02f),new Vector2(1.96f,.4f),3.4f,new Color(1f,.86f,.48f));bandName.alignment=TextAlignmentOptions.Left;bandName.fontStyle=FontStyles.Bold;
            }
            if(!band.activeSelf)band.SetActive(true);
            RevealBand(marks,resultMode&&revealing);
            bool fx=KaraokeFx.On,full=KaraokeFx.Full;var run=Karaoke.Run;
            DeskKit.Show(bandPlate,fx);DeskKit.Show(bandMic,fx);DeskKit.Show(bandName,fx);
            {bool sums=!string.IsNullOrEmpty(bandMeter.text);DeskKit.Show(bandScore,sums);DeskKit.Show(bandScoreRule,sums);}
            if(fx){string who=(string)run?["name"]??"";if(bandName.text!=who)bandName.text=who;}
            if(resultMode)
            {
                // The result: who and the total on the line, the new best or the song and the stars under it.
                // The screen is drawn up after the song: the strip steps forward off its plane (else the drop behind it hides it).
                bandResult=true;bandLineRef=null;bandWipe.Reset();band.transform.localPosition=new Vector3(0,BandY,6.75f);string Num(int v)=>v.ToString("N0").Replace(',',' ');
                bool record=KaraokeFx.BestRun==Karaoke.RunN;int votes=(int?)result["votes"]??0;
                if(revealing){bandLine.text=bandNext.text=bandMeter.text="";var quiet=bandGlow.color;quiet.a=glowShown=0;bandGlow.color=quiet;return;}
                int? jury=Karaoke.Mark(result);
                string line="<color=#ffd76a>"+StageRoles.Clean((string)result["name"])+"</color>"+Titles.Inline(Titles.Of((int?)result["actor"]??0,(string)result["name"]),Mathf.Min(Titles.Most,34-((string)result["name"]??"").Length),55)+"  "+Num((int?)result["total"]??0);
                string under=record?"<color=#ffd76a>★ "+L.T("НОВЫЙ РЕКОРД ВЕЧЕРА")+" ★</color>":"«"+(string)result["title"]+"»"+(jury!=null?L.T(" · жюри ")+Karaoke.Stars(jury.Value):votes>0?"  ·  "+Karaoke.Stars((int?)result["stars"]??0)+"★":"");
                if(bandLine.text!=line){StageScreen.Fit(bandLine,line,BandWide,6,4.2f);bandLine.text=line;}
                Next(under);if(bandMeter.text!="")bandMeter.text="";
                float target=record&&full?.35f+.25f*Mathf.Sin(now*5):record?.4f:0;glowShown=Mathf.Lerp(glowShown,target,1-Mathf.Exp(-Time.unscaledDeltaTime/.15f));var gc=bandGlow.color;gc.a=glowShown;bandGlow.color=gc;
                if(bandMic)bandMic.localRotation=Quaternion.identity;
                return;
            }
            if(bandResult){bandResult=false;bandLine.text="";band.transform.localPosition=new Vector3(0,BandY,7.15f);}
            double beat=notes.BeatAt(t);int line2=notes.LineAt(beat);
            string next=line2==0&&beat<notes.Lines[0].Start?"♪ "+Karaoke.Title(Karaoke.RunSong):line2>=0&&line2+1<notes.Lines.Length?Lyric(notes.Lines[line2+1],-1e9,false):"";
            if(line2>=0)
            {
                // The wipe: the sung part gold, the syllable being sung filled from the left in time.
                var l=notes.Lines[line2];if(l!=bandLineRef){bandLineRef=l;StageScreen.Fit(bandLine,Lyric(l,-1e9,false),BandWide,6,4.2f);}
                bandWipe.Apply(bandLine,l,beat,Color.white,fx);
            }
            else if(bandLine.text!=""){bandLine.text="";bandLineRef=null;}
            Next(next);
            // The audience's meter: the singer's score so far (the world's sum of the lines reported).
            string meter=run!=null?((int?)run["pitch"]??0).ToString("N0").Replace(',',' '):"";var last=run?["last_line"] as JArray;
            if(last!=null&&last.Count==3&&(int)last[2]>0){float part=(int)last[1]/(float)(int)last[2];meter+="  "+(part>=.8f?"★★★":part>=.5f?"★★":part>=.2f?"★":"·");}
            if(bandMeter.text!=meter)bandMeter.text=meter;
            // A golden note being sung: the glow breathes; the microphone bobs on the song's beat.
            var note=line2>=0?notes.NoteAt(line2,beat):null;
            float want=fx&&note!=null&&note.Golden?(full?.30f+.22f*Mathf.Sin(now*9):.35f):0;glowShown=Mathf.Lerp(glowShown,want,1-Mathf.Exp(-Time.unscaledDeltaTime/.12f));
            var c=bandGlow.color;if(Mathf.Abs(c.a-glowShown)>.003f){c.a=glowShown;bandGlow.color=c;}
            if(fx&&bandMic){float q=(float)(beat/4.0);float ph=q-Mathf.Floor(q);float bob=full?Mathf.Sin(ph*Mathf.PI*2):0;bandMic.localRotation=Quaternion.Euler(0,0,bob*9);bandMic.localScale=new Vector3(.40f,.40f,1)*(1+(full?.10f*Mathf.Exp(-ph*6):0));}
        }
        readonly List<(Transform back,TextMeshPro mark,TextMeshPro name)> bandMarks=new List<(Transform,TextMeshPro,TextMeshPro)>();
        void RevealBand(JArray marks,bool on)
        {
            int count=on?marks.Count:0,n=Math.Min(count,RevealMost);double age=on?Karaoke.ResultAge:0;int shown=on?KReveal.Shown(count,age):0;float pitch=n>0?Mathf.Min(1.1f,BandWide/n):0,width=pitch*.84f;
            while(bandMarks.Count<n)
            {
                var root=new GameObject("Jury mark").transform;root.SetParent(band.transform,false);
                var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.name="Plate";Destroy(q.GetComponent<Collider>());q.transform.SetParent(root,false);
                var r=q.GetComponent<Renderer>();r.sharedMaterial=new Material(Shader.Find("Sprites/Default")){color=new Color(.42f,.32f,.10f,1),renderQueue=3000};r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.sortingOrder=11;
                TextMeshPro Word(string name,float y,Color colour){var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=new Vector3(0,y,-.02f);var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.color=colour;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;t.enableAutoSizing=true;t.fontSizeMin=.5f;t.sortingOrder=12;return t;}
                var mark=Word("Mark",0,new Color(1f,.90f,.55f));mark.fontStyle=FontStyles.Bold;mark.fontSizeMax=6;
                var name2=Word("Juror",-.5f,new Color(.88f,.90f,.94f));name2.fontSizeMax=1.8f;
                bandMarks.Add((q.transform,mark,name2));
            }
            for(int i=0;i<bandMarks.Count;i++)
            {
                var (back,mark,name)=bandMarks[i];var root=back.parent;bool seen=i<n&&i<shown;DeskKit.Show(root,seen);if(!seen)continue;
                root.localPosition=new Vector3((i-(n-1)/2f)*pitch,.14f,-.01f);back.localScale=new Vector3(width,.74f,1);
                mark.rectTransform.sizeDelta=new Vector2(width*.9f,.66f);name.rectTransform.sizeDelta=new Vector2(pitch*.94f,.2f);
                string m=((int?)marks[i]["mark"]??0).ToString(),who=PlayerList.Short(StageRoles.Clean((string)marks[i]["name"]),14);if(mark.text!=m)mark.text=m;if(name.text!=who)name.text=who;
                Scale(root,KaraokeFx.Pop((float)(age-KReveal.At(count,i)),.35f,.35f));
            }
        }
        void OnDisable(){KaraokeSounds.Stop();}
        void OnDestroy()
        {
            if(band)Destroy(band);
            foreach(var (s,_,_) in signs)if(s)Destroy(s.gameObject);
            foreach(var clip in sounds)if(clip)Destroy(clip);
        }
    }

    // All five cues use the recorded bank. Load once with the karaoke view
    // so receiving several reactions in a frame never decodes another WAV.
    internal static class KaraokeSounds
    {
        static AudioClip applause,cheer,bell;
        static AudioSource bed;
        static float clapRate,clapAt;

        internal static void Prepare(Transform venue,List<UnityEngine.Object> owned)
        {
            applause=EventFoley.Effect("applause",owned);
            cheer=EventFoley.Effect("cheer",owned);
            bell=EventFoley.Effect("belfry2",owned);
            var go=new GameObject("Karaoke applause bed");
            go.transform.SetParent(venue,false);
            bed=go.AddMapSound();
            bed.playOnAwake=false;bed.clip=applause;bed.loop=true;bed.spatialBlend=0;bed.volume=0;
            bed.pitch=.93f;
            clapRate=0;
        }
        internal static void Stop()
        {
            clapRate=0;
            if(bed){bed.Stop();bed.volume=0;}
        }
        internal static void Clap(){Decay();clapRate+=1;}
        static void Decay(){float now=Time.unscaledTime;clapRate*=Mathf.Exp(-(now-clapAt)/1.6f);clapAt=now;}
        // A single quieter loop grows under a run of applause.
        internal static void Bed()
        {
            Decay();
            float want=KaraokeFx.On?Mathf.Clamp01((clapRate-1.5f)*.08f)*.42f:0;
            if(!bed || want<=.001f&&!bed.isPlaying)return;
            bed.volume=Mathf.MoveTowards(bed.volume,want,Time.unscaledDeltaTime*.5f);
            if(bed.volume>.001f&&!bed.isPlaying)bed.Play();
            else if(bed.volume<=.001f&&bed.isPlaying)bed.Stop();
        }
        internal static void Crowd(float score,bool record)
        {
            var go=new GameObject("Karaoke cheer");
            go.transform.SetParent(bed.transform.parent,false);
            go.transform.position=CabaretPlugin.Origin+new Vector3(0,2.2f,-1.5f);
            float end=0;
            void Out(AudioClip clip,float volume,float delay=0,float pitch=1)
            {
                var src=go.AddMapSound();
                src.playOnAwake=false;src.clip=clip;src.volume=volume;src.pitch=pitch;
                src.spatialBlend=.6f;src.minDistance=6;src.maxDistance=40;src.rolloffMode=AudioRolloffMode.Linear;
                src.PlayDelayed(delay);
                end=Mathf.Max(end,delay+clip.length/pitch);
            }
            // A second group claps behind the brass cheer, for a 2.6 s response.
            float gain=.25f+.45f*score;
            Out(cheer,gain);
            Out(applause,.68f*gain,.87f,.96f);
            if(record)
            {
                // The belfry's recorded C5, rising through E5, G5 and C6.
                Out(bell,.23f);
                Out(bell,.23f,.13f,1.259921f);
                Out(bell,.23f,.26f,1.498307f);
                Out(bell,.27f,.39f,2);
            }
            UnityEngine.Object.Destroy(go,end+.1f);
        }
        internal static void Play(int kind,Vector3 at,bool mine)
        {
            var clip=kind==2?cheer:applause;
            var go=new GameObject("Karaoke reaction sound");
            go.transform.SetParent(bed.transform.parent,false);
            go.transform.position=at;
            var src=go.AddMapSound();
            src.clip=clip;src.volume=(mine?.35f:.55f)*(KaraokeFx.On&&bed.isPlaying?.8f:1);
            src.spatialBlend=mine?0:1;src.minDistance=2;src.maxDistance=30;src.rolloffMode=AudioRolloffMode.Linear;
            src.Play();UnityEngine.Object.Destroy(go,clip.length+.1f);
        }
    }
}
