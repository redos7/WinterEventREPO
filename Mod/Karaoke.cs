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
        internal static JObject Song(int id)=>State?["songs"]?.FirstOrDefault(s=>(int?)s["id"]==id) as JObject;
        internal static JObject RunSong=>Song((int?)Run?["song"]??0);
        internal static string Title(JObject song){if(song==null)return "";string t=(string)song["title"];if(string.IsNullOrEmpty(t))t=(string)song["video"];return string.IsNullOrEmpty(t)?L.T("песня ")+(int?)song["id"]:t;}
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
        static float nextReact;internal static int MyVote;static int myVoteRun;
        internal static int VoteFor(int run)=>myVoteRun==run?MyVote:0;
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
            if(phase=="voting"&&!IAmSinger)
                for(int i=1;i<=5;i++)
                    if(Down(KeyCode.Alpha0+i,UnityEngine.InputSystem.Key.Digit1+i-1)||Down(KeyCode.Keypad0+i,UnityEngine.InputSystem.Key.Numpad1+i-1)){Vote(i);break;}
        }
        internal static void Vote(int stars){int run=RunN;if(run<=0||IAmSinger)return;MyVote=stars;myVoteRun=run;Send(new JObject{{"op","vote"},{"run",run},{"stars",stars}});}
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
        Canvas canvas;RectTransform hud,lane,listen,vote,result;TextMeshProUGUI hudTitle,hudScore,hudRating,lyric,lyricNext,listenText,voteText,voteWho,voteTime,resultText,calledText;
        TextMeshProUGUI resultCaption,resultWho,resultSong,resultTotal,resultNotes,resultStars,resultPoints;Image resultPointsBack,voteBar,voteBarBack;Image[] voteCaps;TextMeshProUGUI[] voteDigits;
        readonly List<Image> bars=new List<Image>(),dots=new List<Image>();Image cursor,laneBack;Image[] voteStars;
        TMP_FontAsset font;
        const float LaneW=720,LaneH=72;const int DotCount=90,BarCount=24;
        void Start(){font=Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t=>t.font).FirstOrDefault(f=>f);}
        void LateUpdate()
        {
            var state=Karaoke.State;
            if(state==null){if(canvas&&canvas.gameObject.activeSelf)canvas.gameObject.SetActive(false);Hall(null,double.NaN);lastReaction=0;return;}
            if(!canvas)Build();
            if(!canvas.gameObject.activeSelf)canvas.gameObject.SetActive(true);
            Reactions(state);
            string phase=Karaoke.Phase;bool singer=Karaoke.IAmSinger;var song=Karaoke.RunSong;var notes=Karaoke.Notes;double t=Karaoke.VideoTime;
            bool covered=QuestConsole.DeskOpen||MenuManager.instance&&CurrentPage(MenuManager.instance)!=null;
            // The singer's HUD while called or singing.
            bool showHud=singer&&(phase=="called"||phase=="singing")&&!covered;DeskKit.Show(hud,showHud);
            if(showHud)Hud(phase,song,notes,t);
            // The listeners' hint while somebody sings.
            bool showListen=!singer&&phase=="singing"&&!covered;DeskKit.Show(listen,showListen);
            if(showListen)DeskKit.Say(listenText,"<color=#ffd76a>"+(string)Karaoke.Run?["name"]+"</color>"+L.T(" поёт «")+Karaoke.Title(song)+L.T("» · B — аплодисменты · V — «браво!»"));
            bool showVote=phase=="voting"&&!covered;DeskKit.Show(vote,showVote);
            if(showVote)Vote(singer);
            bool showResult=phase=="result"&&!covered;DeskKit.Show(result,showResult);
            if(showResult)Result();
            Hall(phase=="singing"||phase=="called"?notes:null,t);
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
            var go=new GameObject("Karaoke view",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;go.transform.SetParent(transform,false);
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=6;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
            // The singer: at the top in the middle, clear of the purse (top right), the health (top left) and the slots.
            // Top to bottom: the song and the score (small), the notes' lane, the CURRENT LINE (the biggest text here), the next line.
            hud=Plate("Karaoke singer",new Vector2(.5f,1),new Vector2(0,-10),new Vector2(LaneW+40,320));hud.GetComponent<Image>().color=new Color(.06f,.045f,.08f,1);
            hudTitle=Text("Title",hud,new Vector2(-130,128),new Vector2(LaneW-260,22),16,new Color(1f,.92f,.75f),TextAlignmentOptions.Left);
            hudScore=Text("Score",hud,new Vector2(LaneW/2-100,126),new Vector2(220,28),26,new Color(1f,.84f,.42f),TextAlignmentOptions.Right);
            hudRating=Text("Rating",hud,new Vector2(LaneW/2-100,103),new Vector2(220,18),15,new Color(.75f,.95f,.75f),TextAlignmentOptions.Right);
            laneBack=Box("Lane",hud,new Vector2(0,54),new Vector2(LaneW,LaneH),new Color(.11f,.12f,.17f,1));lane=(RectTransform)laneBack.transform;
            for(int i=1;i<4;i++)Box("Lane line",lane,new Vector2(0,-LaneH/2+i*LaneH/4),new Vector2(LaneW,1),new Color(1,1,1,.06f));
            for(int i=0;i<BarCount;i++){var b=Box("Note",lane,Vector2.zero,new Vector2(10,9),Color.white,new Vector2(0,.5f));b.gameObject.SetActive(false);bars.Add(b);}
            for(int i=0;i<DotCount;i++){var d=Box("Voice",lane,Vector2.zero,new Vector2(5,5),new Color(.55f,1f,.6f),new Vector2(0,.5f));d.gameObject.SetActive(false);dots.Add(d);}
            cursor=Box("Now",lane,Vector2.zero,new Vector2(2,LaneH),new Color(1f,.84f,.42f,.8f),new Vector2(0,.5f));
            // Auto-fit, never cut: a line taller than its box would otherwise draw nothing (an ellipsis box hides it whole).
            lyric=Text("Lyric",hud,new Vector2(0,-38),new Vector2(LaneW,96),64,Color.white);Fit(lyric,34,64);
            lyricNext=Text("Next lyric",hud,new Vector2(0,-118),new Vector2(LaneW,44),28,new Color(.74f,.78f,.86f));Fit(lyricNext,18,28);
            calledText=Text("Called",hud,new Vector2(0,10),new Vector2(LaneW,90),22,new Color(1f,.92f,.75f));calledText.textWrappingMode=TextWrappingModes.Normal;
            // The listeners: a line at the bottom right, over the slots' height.
            listen=Plate("Karaoke listen",new Vector2(1,0),new Vector2(-18,150),new Vector2(640,42));
            listenText=Text("Text",listen,new Vector2(0,-1),new Vector2(620,34),19,new Color(1f,.95f,.85f));listenText.enableAutoSizing=true;listenText.fontSizeMin=12;listenText.fontSizeMax=19;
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
            voteTime=Text("Time",vote,new Vector2(0,-79),new Vector2(1000,24),18,new Color(.80f,.83f,.90f));voteTime.overflowMode=TextOverflowModes.Overflow;
            voteBarBack=Box("Countdown",vote,new Vector2(0,-98),new Vector2(360,5),new Color(1,1,1,.12f));voteBar=Box("Left",voteBarBack.transform,new Vector2(-180,0),new Vector2(360,5),new Color(1f,.80f,.38f,.9f),new Vector2(0,.5f));
            ((RectTransform)voteBar.transform).anchorMin=((RectTransform)voteBar.transform).anchorMax=new Vector2(0,.5f);((RectTransform)voteBar.transform).anchoredPosition=Vector2.zero;
            // The result card: whose, which song, the final score big, its two parts and the points it adds.
            result=Plate("Karaoke result",new Vector2(.5f,.5f),new Vector2(0,VoteY),new Vector2(620,ResultH));
            resultCaption=Text("Caption",result,new Vector2(0,94),new Vector2(1000,22),16,new Color(.72f,.76f,.84f));resultCaption.fontStyle=FontStyles.Bold;resultCaption.overflowMode=TextOverflowModes.Overflow;
            resultWho=Text("Who",result,new Vector2(0,66),new Vector2(1000,32),27,new Color(1f,.84f,.42f));resultWho.fontStyle=FontStyles.Bold;resultWho.overflowMode=TextOverflowModes.Overflow;
            resultSong=Text("Song",result,new Vector2(0,37),new Vector2(1000,26),19,new Color(.90f,.92f,.96f));resultSong.overflowMode=TextOverflowModes.Overflow;
            resultTotal=Text("Total",result,new Vector2(0,-6),new Vector2(600,62),60,new Color(1f,.90f,.55f));resultTotal.fontStyle=FontStyles.Bold;resultTotal.overflowMode=TextOverflowModes.Overflow;
            resultNotes=Text("Notes",result,new Vector2(-112,-56),new Vector2(220,30),24,Color.white,TextAlignmentOptions.Center);resultNotes.overflowMode=TextOverflowModes.Overflow;
            resultStars=Text("Stars",result,new Vector2(112,-56),new Vector2(220,30),24,Color.white,TextAlignmentOptions.Center);resultStars.overflowMode=TextOverflowModes.Overflow;
            resultPointsBack=Box("Points",result,new Vector2(0,-94),new Vector2(200,28),new Color(.20f,.50f,.27f,.55f));
            resultPoints=Text("Text",resultPointsBack.transform,Vector2.zero,new Vector2(400,26),19,new Color(.80f,1f,.84f));resultPoints.fontStyle=FontStyles.Bold;resultPoints.overflowMode=TextOverflowModes.Overflow;
            resultText=resultWho;
            foreach(var r in new[]{hud,listen,vote,result})r.gameObject.SetActive(false);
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
        int lastLine=-2;readonly Queue<(double beat,double tone,bool hit)> trail=new Queue<(double,double,bool)>();
        void Hud(string phase,JObject song,KSong notes,double t)
        {
            DeskKit.Say(hudTitle,Karaoke.Title(song));
            bool called=phase=="called";DeskKit.Show(calledText,called||notes==null);DeskKit.Show(lane,!called&&notes!=null);DeskKit.Show(lyric,!called&&notes!=null);DeskKit.Show(lyricNext,!called&&notes!=null);
            DeskKit.Show(hudScore,notes!=null&&!called);DeskKit.Show(hudRating,notes!=null&&!called);
            if(called){DeskKit.Say(calledText,L.T("Ваша очередь! Подойдите к микрофону на сцене — ведущий запустит песню.\nПойте в наушниках: так зал не услышит музыку дважды."));return;}
            if(notes==null){DeskKit.Say(calledText,L.T("Вы поёте. Слова — на экране зала. Оценку дадут зрители."));return;}
            DeskKit.Say(hudScore,KaraokeMic.Score.ToString("N0").Replace(',',' '));
            DeskKit.Say(hudRating,KaraokeMic.Rating);
            if(double.IsNaN(t)){DeskKit.Say(lyric,L.T("Видео загружается…"));DeskKit.Say(lyricNext,"");return;}
            double beat=notes.BeatAt(t);int line=notes.LineAt(beat);
            if(line!=lastLine){lastLine=line;trail.Clear();}
            if(line<0){DeskKit.Say(lyric,"");DeskKit.Say(lyricNext,"");foreach(var b in bars)DeskKit.Show(b,false);foreach(var d in dots)DeskKit.Show(d,false);return;}
            var l=notes.Lines[line];DeskKit.Say(lyric,Lyric(l,beat,true));DeskKit.Say(lyricNext,line==0&&beat<l.Start?"♪ "+Karaoke.Title(song):line+1<notes.Lines.Length?Lyric(notes.Lines[line+1],-1e9,false):"");
            // The lane: the line's length across, its tones up and down round their middle (12 semitones over the height).
            int lo=l.Notes.Where(n=>n.Scored).Select(n=>n.Pitch).DefaultIfEmpty(0).Min(),hi=l.Notes.Where(n=>n.Scored).Select(n=>n.Pitch).DefaultIfEmpty(0).Max();double mid=(lo+hi)/2.0;
            float span=Math.Max(1,l.End-l.Start);float X(double b)=>(float)((b-l.Start)/span)*LaneW;float Y(double p)=>Mathf.Clamp((float)(p-mid)*(LaneH/14f),-LaneH/2+5,LaneH/2-5);
            for(int i=0;i<bars.Count;i++)
            {
                if(i>=l.Notes.Length){DeskKit.Show(bars[i],false);continue;}
                var n=l.Notes[i];var b=bars[i];DeskKit.Show(b,true);var r=(RectTransform)b.transform;r.anchoredPosition=new Vector2(X(n.Start),Y(n.Pitch));r.sizeDelta=new Vector2(Mathf.Max(4,X(n.Start+n.Len)-X(n.Start)-2),n.Golden?11:9);
                bool now=beat>=n.Start&&beat<n.Start+n.Len;bool hit=now&&KaraokeMic.Hit;
                DeskKit.Tint(b,!n.Scored?new Color(.6f,.62f,.68f,.35f):hit?new Color(.45f,1f,.55f,1):n.Golden?new Color(1f,.82f,.3f,now?1:.8f):new Color(.62f,.78f,1f,now?1:.7f));
            }
            ((RectTransform)cursor.transform).anchoredPosition=new Vector2(X(beat),0);
            // The voice: the tone heard (moved to the note's octave) as a dotted line on the lane, green where it hits.
            if(KaraokeMic.HeardAt>Time.unscaledTime-.1f&&!double.IsNaN(KaraokeMic.Folded))trail.Enqueue((KaraokeMic.HeardBeat,KaraokeMic.Folded-60,KaraokeMic.Hit));
            while(trail.Count>DotCount)trail.Dequeue();
            int k=0;foreach(var (b,tone,hit) in trail){var d=dots[k++];DeskKit.Show(d,true);((RectTransform)d.transform).anchoredPosition=new Vector2(X(b),Y(tone));DeskKit.Tint(d,hit?new Color(.5f,1f,.55f):new Color(1f,.5f,.45f,.85f));}
            for(;k<dots.Count;k++)DeskKit.Show(dots[k],false);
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
        void Vote(bool singer)
        {
            var run=Karaoke.Run;string name=(string)run?["name"]??"";int mine=Karaoke.VoteFor(Karaoke.RunN);
            DeskKit.Say(voteText,singer?L.T("Зрители ставят оценку"):L.T("Оцените выступление"));
            DeskKit.Say(voteWho,"<color=#ffd76a>"+name+"</color> — «"+Karaoke.Title(Karaoke.RunSong)+"»");
            for(int i=0;i<5;i++)
            {
                var holder=voteStars[i].transform.parent;DeskKit.Show(holder,!singer);var raw=holder.GetComponent<RawImage>();
                bool lit=mine>i;var c=lit?new Color(1f,.82f,.3f):new Color(.40f,.43f,.50f,.85f);if(raw.color!=c)raw.color=c;
                bool chosen=mine==i+1;DeskKit.Tint(voteStars[i],chosen?new Color(1f,.84f,.42f,1):new Color(.62f,.66f,.74f,1));DeskKit.Tint(voteCaps[i],chosen?new Color(.42f,.32f,.10f,1):new Color(.13f,.14f,.18f,1));
            }
            ulong until=(ulong?)run?["vote_until"]??0;double left=until>0?(until-NativeProps.TickNow())/(double)NativeCabaretClient.TickHz:0;
            int votes=(int?)run?["votes"]??0;
            DeskKit.Say(voteTime,(singer?"":mine>0?L.T("ваша оценка: ")+mine+"★ · ":L.T("клавиши 1–5 · "))+L.T("голосов: ")+votes+(left>0?" · "+Mathf.CeilToInt((float)left)+L.T(" с"):""));
            float part=Mathf.Clamp01((float)left/20f);var bar=(RectTransform)voteBar.transform;bar.sizeDelta=new Vector2(360*part,5);
            // The singer has no stars to press: a shorter card, the count and the countdown under the names.
            float h=singer?132:VoteH;if(Mathf.Abs(vote.sizeDelta.y-h)>.5f)
            {
                vote.sizeDelta=new Vector2(vote.sizeDelta.x,h);var edge=vote.Find("Edge") as RectTransform;if(edge)edge.anchoredPosition=new Vector2(0,h/2-1.5f);
                float top=h/2;((RectTransform)voteText.transform).anchoredPosition=new Vector2(0,top-27);((RectTransform)voteWho.transform).anchoredPosition=new Vector2(0,top-60);
                ((RectTransform)voteTime.transform).anchoredPosition=new Vector2(0,-top+26);((RectTransform)voteBarBack.transform).anchoredPosition=new Vector2(0,-top+7);
            }
            Widen(vote,singer?520:560,voteText,voteWho,voteTime);
        }
        void Result()
        {
            var r=Karaoke.Run?["result"];if(r==null){foreach(var t in new[]{resultWho,resultSong,resultTotal,resultNotes,resultStars,resultPoints})DeskKit.Say(t,"");return;}
            int votes=(int?)r["votes"]??0;var pitch=r["pitch"];bool notes=pitch!=null&&pitch.Type==JTokenType.Integer;
            DeskKit.Say(resultCaption,L.T("ИТОГ ВЫСТУПЛЕНИЯ"));
            DeskKit.Say(resultWho,(string)r["name"]);DeskKit.Say(resultSong,"«"+(string)r["title"]+"»");
            DeskKit.Say(resultTotal,((int?)r["total"]??0).ToString("N0").Replace(',',' '));
            const string dim="<color=#a9b1c0><size=78%>";
            DeskKit.Say(resultNotes,dim+L.T("ноты")+"</size></color>  "+(notes?((int)pitch).ToString("N0").Replace(',',' '):"—"));
            DeskKit.Say(resultStars,dim+L.T("зрители")+"</size></color>  "+(votes>0?Karaoke.Stars((int?)r["stars"]??0)+"★ ("+votes+")":"—"));
            DeskKit.Say(resultPoints,"+"+(int?)r["points"]+L.T(" очков"));
            var pb=(RectTransform)resultPointsBack.transform;float pw=Mathf.Ceil(resultPoints.GetPreferredValues(resultPoints.text).x)+28;if(Mathf.Abs(pb.sizeDelta.x-pw)>.5f)pb.sizeDelta=new Vector2(pw,28);
            Widen(result,620,resultWho,resultSong);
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
                    if(at==null)continue;KaraokeSounds.Play(kind,at.Value,actor==Karaoke.Me);if(actor!=Karaoke.Me)Sign(kind,at.Value+Vector3.up*2.15f);
                }
            if(lastReaction==0&&newest==0)newest=1;
            lastReaction=newest;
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
        GameObject band;TextMeshPro bandLine,bandNext,bandMeter;
        void Hall(KSong notes,double t)
        {
            if(!stageRoles&&Time.unscaledTime>=stageLook){stageLook=Time.unscaledTime+2;stageRoles=FindObjectOfType<StageRoles>();}
            var stage=stageRoles?stageRoles.transform:null;
            bool on=notes!=null&&!double.IsNaN(t)&&stage;
            if(!on){if(band&&band.activeSelf)band.SetActive(false);return;}
            if(!band)
            {
                band=new GameObject("Karaoke lyrics");band.transform.SetParent(stage,false);band.transform.localPosition=new Vector3(0,2.95f,7.15f);
                var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);panel.name="Band";Destroy(panel.GetComponent<Collider>());panel.transform.SetParent(band.transform,false);panel.transform.localScale=new Vector3(6.6f,1.2f,1);
                var r=panel.GetComponent<Renderer>();r.sharedMaterial=new Material(Shader.Find("Sprites/Default")){color=new Color(.02f,.03f,.07f,.9f),renderQueue=3000};r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                // The screen's picture is a transparent material too (queue 3000), and transparent things are drawn far to
                // near by their centres: from the hall floor this strip's centre, above the screen's, is the farther one, so
                // the picture was drawn over it (2.31 frames). A sorting order puts the strip after the screen at any height.
                r.sortingOrder=10;
                TextMeshPro Line(string name,Vector3 at,Vector2 size,float points,Color colour){var go=new GameObject(name);go.transform.SetParent(band.transform,false);go.transform.localPosition=at;var t2=go.AddComponent<TextMeshPro>();if(font)t2.font=font;t2.rectTransform.sizeDelta=size;t2.enableAutoSizing=true;t2.fontSizeMin=.5f;t2.fontSizeMax=points;t2.color=colour;t2.alignment=TextAlignmentOptions.Center;t2.textWrappingMode=TextWrappingModes.NoWrap;t2.overflowMode=TextOverflowModes.Overflow;t2.richText=true;t2.sortingOrder=11;return t2;}
                // The current line is the biggest thing on it (about 0.45 m capitals: readable from the back of the hall), the next smaller.
                bandLine=Line("Line",new Vector3(-.3f,.13f,-.02f),new Vector2(5.6f,.9f),14f,Color.white);
                bandNext=Line("Next",new Vector3(-.3f,-.44f,-.02f),new Vector2(5.4f,.28f),3.2f,new Color(.8f,.84f,.92f));
                // A fixed size, not auto-fit: about 0.45 m letters (0.078 m per point, measured), smaller only for a long line.
                bandLine.enableAutoSizing=false;bandLine.fontSize=6;bandNext.enableAutoSizing=false;bandNext.fontSize=2.6f;
                bandMeter=Line("Meter",new Vector3(2.95f,0,-.02f),new Vector2(.62f,.7f),2.4f,new Color(1f,.84f,.42f));bandMeter.textWrappingMode=TextWrappingModes.Normal;
            }
            if(!band.activeSelf)band.SetActive(true);
            double beat=notes.BeatAt(t);int line=notes.LineAt(beat);
            string now=line>=0?Lyric(notes.Lines[line],beat,true):"",next=line==0&&beat<notes.Lines[0].Start?"♪ "+Karaoke.Title(Karaoke.RunSong):line>=0&&line+1<notes.Lines.Length?Lyric(notes.Lines[line+1],-1e9,false):"";
            if(bandLine.text!=now){bandLine.fontSize=6;bandLine.text=now;float w=bandLine.GetPreferredValues(now).x;if(w>5.6f)bandLine.fontSize=6*5.6f/w;}if(bandNext.text!=next)bandNext.text=next;
            // The audience's meter: the singer's score so far (the world's sum of the lines reported).
            var run=Karaoke.Run;string meter=run!=null?((int?)run["pitch"]??0).ToString("N0").Replace(',',' '):"";var last=run?["last_line"] as JArray;
            if(last!=null&&last.Count==3&&(int)last[2]>0){float part=(int)last[1]/(float)(int)last[2];meter+="\n"+(part>=.8f?"★★★":part>=.5f?"★★":part>=.2f?"★":"·");}
            if(bandMeter.text!=meter)bandMeter.text=meter;
        }
        void OnDestroy(){if(band)Destroy(band);foreach(var (s,_,_) in signs)if(s)Destroy(s.gameObject);}
    }

    /// The reactions' sounds, made here once (no sound files): applause, a crowd's clapping in bursts of noise; a cheer, a
    /// rising whistle-like tone with breath.
    internal static class KaraokeSounds
    {
        static AudioClip applause,cheer;
        static AudioClip Make(string name,float seconds,Func<int,float[],float> fill)
        {
            int n=(int)(48000*seconds);var data=new float[n];var rng=new System.Random(name.Length*7919);
            for(int i=0;i<n;i++)data[i]=fill(i,data);var clip=AudioClip.Create(name,n,1,48000,false);clip.SetData(data,0);return clip;
        }
        static AudioClip Applause()
        {
            if(applause)return applause;var rng=new System.Random(11);var claps=new List<(int at,float gain)>();
            for(int c=0;c<26;c++)claps.Add(((int)(rng.NextDouble()*48000*1.1),(float)(.5+.5*rng.NextDouble())));
            float lp=0;
            applause=Make("Karaoke applause",1.3f,(i,d)=>{float s=0;foreach(var (at,g) in claps){int k=i-at;if(k>=0&&k<1400)s+=g*(float)(rng.NextDouble()*2-1)*Mathf.Exp(-k/260f);}lp+=(s-lp)*.55f;float fade=i>48000*1.0f?1-(i-48000)/(48000*.3f):1;return Mathf.Clamp(lp*.35f*fade,-1,1);});
            return applause;
        }
        static AudioClip Cheer()
        {
            if(cheer)return cheer;var rng=new System.Random(5);double phase=0;
            cheer=Make("Karaoke cheer",.9f,(i,d)=>{float t=i/48000f;float hz=520+380*Mathf.SmoothStep(0,1,t/.35f)+18*Mathf.Sin(2*Mathf.PI*6*t);phase+=hz/48000.0;float env=Mathf.Clamp01(t/.06f)*Mathf.Clamp01((.9f-t)/.35f);
                return env*(.22f*(float)Math.Sin(2*Math.PI*phase)+.06f*(float)Math.Sin(4*Math.PI*phase)+.05f*(float)(rng.NextDouble()*2-1));});
            return cheer;
        }
        internal static void Play(int kind,Vector3 at,bool mine)
        {
            var clip=kind==2?Cheer():Applause();
            var go=new GameObject("Karaoke reaction sound");go.transform.position=at;var src=go.AddComponent<AudioSource>();src.clip=clip;src.volume=mine?.35f:.55f;src.spatialBlend=mine?0:1;src.minDistance=2;src.maxDistance=30;src.rolloffMode=AudioRolloffMode.Linear;src.Play();UnityEngine.Object.Destroy(go,clip.length+.1f);
        }
    }
}
