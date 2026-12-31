using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace StarlightCabaret
{
    // The DJ desk (2.19): the music folder as a library, two decks (A and B) and a crossfader, a queue, shuffle and
    // repeat, a crossfade of a few seconds at the end of a track, the microphone over the music (DjMixer), what is
    // playing told to the hall (the booth's display), and the desk's keys. Tracks are files from a folder next to the
    // mod's settings (ogg, mp3, wav). The levels, the queue and the modes are kept between evenings (dj-desk.json).
    internal static class DjDeck
    {
        // ---- the library
        // (2.30) Broken: it would not open (a damaged or unsupported file, or gone since the folder was read); the desk's own
        // choices pass it by until the file changes. The DJ may still load it by hand.
        internal sealed class Track{internal string Path,Title,Name;internal float Seconds;internal long Size,Stamp;internal bool Broken;}
        internal static readonly List<Track> Tracks=new List<Track>();
        internal static string Folder=>Path.Combine(BepInEx.Paths.ConfigPath,"StarlightCabaret","Music");
        static string SettingsFile=>Path.Combine(BepInEx.Paths.ConfigPath,"StarlightCabaret","dj-desk.json");
        internal static string Filter="";
        internal static string Status="";
        static float scanned=-100;
        internal static void Scan(bool now=false)
        {
            if(!now&&Time.unscaledTime-scanned<3)return;scanned=Time.unscaledTime;Settings();
            try
            {
                Directory.CreateDirectory(Folder);
                var files=Directory.GetFiles(Folder).Where(f=>new[]{".ogg",".mp3",".wav"}.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray();
                var stamps=files.Select(f=>{var i=new FileInfo(f);return (f,i.Length,i.LastWriteTimeUtc.Ticks);}).ToArray();
                if(stamps.Length==Tracks.Count&&stamps.Zip(Tracks,(s,t)=>s.f==t.Path&&s.Length==t.Size&&s.Ticks==t.Stamp).All(x=>x))return;
                var known=Tracks.ToDictionary(t=>t.Path);Tracks.Clear();
                foreach(var (f,size,stamp) in stamps)
                {
                    string name=Path.GetFileName(f);
                    if(known.TryGetValue(f,out var old)&&old.Size==size&&old.Stamp==stamp){Tracks.Add(old);continue;}
                    // Its length from the file's own header (a few kilobytes read), remembered by name and size.
                    string key=name+"|"+size;float seconds=lengths.TryGetValue(key,out float s)?s:TrackLength.Of(f);
                    if(seconds>0)lengths[key]=seconds;
                    Tracks.Add(new Track{Path=f,Name=name,Title=Path.GetFileNameWithoutExtension(f),Seconds=seconds,Size=size,Stamp=stamp});
                }
                // A queued track that is no longer in the folder leaves the queue; the decks keep what they have.
                for(int i=Queue.Count-1;i>=0;i--){var t=Tracks.FirstOrDefault(x=>x.Path==Queue[i].Path);if(t==null)Queue.RemoveAt(i);else Queue[i]=t;}
                if(pendingQueue!=null){foreach(var n in pendingQueue){var t=Tracks.FirstOrDefault(x=>x.Name==n);if(t!=null)Queue.Add(t);}pendingQueue=null;}
                dirty=true;
            }
            catch(Exception e){Status=L.T("Папка с музыкой недоступна: ")+e.GetType().Name;}
        }
        internal static List<Track> Shown()
        {
            string f=Filter.Trim();if(f.Length==0)return Tracks;
            var words=f.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            return Tracks.Where(t=>words.All(w=>t.Title.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
        }
        internal static void OpenFolder(){Directory.CreateDirectory(Folder);Application.OpenURL(new Uri(Folder).AbsoluteUri);}

        // ---- the decks
        internal sealed class Side{internal Track Track,Coming;internal bool Loading,Fresh,Listen;internal float Headphones=1f;internal int Generation;internal string Error;}
        internal static readonly Side[] Sides={new Side(),new Side()};
        // (2.30) The host that pumps the mix is made with it: made only by a track's load, a DJ at the desk with no track
        // yet had a dead microphone (no block was mixed, none sent).
        internal static DjMixer Mixer{get{if(DjMixer.Live==null){DjMixer.Live=new DjMixer();Settings();Apply();}if(!host){var _=Host;}return DjMixer.Live;}}
        static DjDeskHost Host{get{if(!host){var go=new GameObject("Starlight Cabaret DJ desk");UnityEngine.Object.DontDestroyOnLoad(go);host=go.AddComponent<DjDeskHost>();}return host;}}
        static DjDeskHost host;
        internal static string Name(int deck)=>deck==0?"A":"B";
        /// The deck the hall hears most of (the crossfader's side), or the only one playing.
        internal static int Live{get{var m=DjMixer.Live;if(m==null)return 0;if(m.A.Playing!=m.B.Playing)return m.A.Playing?0:1;return m.Fader<.5f?0:1;}}
        internal static void Load(int deck,Track track,bool play=false)
        {
            if(track==null)return;var side=Sides[deck];side.Generation++;side.Loading=true;side.Error=null;side.Coming=track;
            var mixer=Mixer;mixer[deck].Playing=false;
            Host.StartCoroutine(Loading(deck,track,side.Generation,play));
        }
        static IEnumerator Loading(int deck,Track track,int generation,bool play)
        {
            string ext=Path.GetExtension(track.Path).ToLowerInvariant();
            var kind=ext==".ogg"?AudioType.OGGVORBIS:ext==".wav"?AudioType.WAV:AudioType.MPEG;AudioClip loaded=null;
            using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(track.Path).AbsoluteUri,kind))
            {
                yield return request.SendWebRequest();
                if(request.result==UnityWebRequest.Result.Success){try{loaded=DownloadHandlerAudioClip.GetContent(request);}catch(Exception){loaded=null;}}
            }
            var side=Sides[deck];
            if(side.Generation!=generation){if(loaded)UnityEngine.Object.Destroy(loaded);yield break;}
            side.Loading=false;
            if(!loaded||loaded.length<.5f||loaded.loadState!=AudioDataLoadState.Loaded){side.Error=L.T("Не удалось открыть");track.Broken=true;if(Queue.RemoveAll(t=>t==track)>0)dirty=true;Status=L.T("Не удалось открыть: ")+track.Title;if(loaded)UnityEngine.Object.Destroy(loaded);yield break;}
            loaded.name=track.Title;
            if(Math.Abs(track.Seconds-loaded.length)>.5f){track.Seconds=loaded.length;lengths[track.Name+"|"+track.Size]=loaded.length;dirty=true;}
            var d=Mixer[deck];host.Silence(deck);var old=d.Clip;
            d.Clip=loaded;d.Position=0;d.CuePoint=0;d.Ended=false;d.Playing=false;side.Track=track;side.Fresh=true;
            if(old)UnityEngine.Object.Destroy(old);
            Debug.Log("[Starlight Cabaret] DJ deck "+Name(deck)+": «"+track.Title+"», "+loaded.channels+" ch, "+loaded.frequency+" Hz, "+loaded.length.ToString("F1")+" s");
            if(play)Start(deck);
        }
        static void Start(int deck)
        {
            var m=Mixer;var d=m[deck];if(!d.Clip)return;if(d.Ended){d.Position=0;d.Ended=false;}
            if(!(m.A.Playing||m.B.Playing))m.Fader=deck==0?0:1;
            d.Playing=true;var side=Sides[deck];if(side.Fresh){side.Fresh=false;Played(side.Track);}
            if(Sides[deck].Track!=null)Status=L.T("В эфире: ")+Sides[deck].Track.Title;
        }
        static void Played(Track t){if(t==null)return;History.Remove(t);History.Add(t);if(History.Count>50)History.RemoveAt(0);}
        internal static void Toggle(int deck){var d=Mixer[deck];if(d.Playing)d.Playing=false;else Start(deck);}
        /// The CDJ's cue: playing, back to the cue point and stop; stopped, the cue point is here.
        internal static void Cue(int deck){var d=Mixer[deck];if(!d.Clip)return;if(d.Playing){d.Playing=false;d.Position=d.CuePoint;}else if(Math.Abs(d.Position-d.CuePoint)<1)d.Position=d.CuePoint;else d.CuePoint=d.Position;d.Ended=false;}
        internal static void Seek(int deck,float seconds){var d=Mixer[deck];if(!d.Clip)return;d.Seconds=Mathf.Clamp(seconds,0,Mathf.Max(0,d.Length-.05f));}
        internal static void Listen(int deck){Sides[deck].Listen=!Sides[deck].Listen;}
        /// The DJ's «mix over»: this deck starts (if it was not playing) and the crossfader goes to it in FadeSeconds; the
        /// deck it leaves plays on, as the DJ may want it back.
        internal static void MixTo(int deck){var m=Mixer;if(!m[deck].Clip)return;bool other=m[1-deck].Playing;if(!m[deck].Playing)Start(deck);FadeTo(deck,other?FadeSeconds:0,false);}

        // ---- the crossfader: by hand, or moved over seconds by the desk
        static float fadeFrom,fadeTo,fadeStart,fadeLength;static int fadeStopping=-1;
        internal static bool Fading=>fadeLength>0;
        internal static void SetFader(float x){fadeLength=0;fadeStopping=-1;Mixer.Fader=Mathf.Clamp01(x);}
        /// The crossfader over to a deck in so many seconds (from end to end; less from part way). The desk's own
        /// fades stop the deck it leaves; the DJ's button leaves it playing.
        internal static void FadeTo(int deck,float seconds,bool stopOld=true)
        {
            var m=Mixer;int from=1-deck;float target=deck==0?0:1;
            if(seconds<=0||!m[from].Playing){m.Fader=target;fadeLength=0;fadeStopping=-1;if(stopOld&&m[from].Playing)m[from].Playing=false;return;}
            fadeFrom=m.Fader;fadeTo=target;fadeStart=Time.unscaledTime;fadeLength=seconds*Mathf.Abs(fadeTo-fadeFrom);fadeStopping=stopOld?from:-1;
            if(fadeLength<.05f){m.Fader=fadeTo;fadeLength=0;if(stopOld)m[from].Playing=false;fadeStopping=-1;}
        }

        // ---- the queue, the modes, next and previous
        internal static readonly List<Track> Queue=new List<Track>();
        static readonly List<Track> History=new List<Track>();
        internal static bool Shuffle,AutoMix=true;internal static int Repeat=2; // 0 off, 1 the track, 2 everything
        internal static float FadeSeconds=6;
        internal static void Enqueue(Track t){if(t!=null){Queue.Add(t);dirty=true;}}
        internal static void Move(int i,int by){int j=i+by;if(i<0||i>=Queue.Count||j<0||j>=Queue.Count)return;var t=Queue[i];Queue[i]=Queue[j];Queue[j]=t;dirty=true;}
        internal static void Unqueue(int i){if(i>=0&&i<Queue.Count){Queue.RemoveAt(i);dirty=true;}}
        internal static void ClearQueue(){Queue.Clear();dirty=true;}
        static readonly System.Random dice=new System.Random();
        /// What comes after the track on the live deck: the queue (its head, or any of it shuffled), then the folder in
        /// order (or at random) while repeat is on; the same track again with repeat-one; nothing at the end otherwise.
        internal static Track Upcoming(bool take)
        {
            var current=Sides[Live].Track;
            if(Repeat==1&&current!=null)return current;
            var queued=Enumerable.Range(0,Queue.Count).Where(k=>!Queue[k].Broken).ToArray();
            if(queued.Length>0){int i=queued[Shuffle?dice.Next(queued.Length):0];var t=Queue[i];if(take){Queue.RemoveAt(i);dirty=true;}return t;}
            var good=Tracks.Where(t=>!t.Broken).ToList();
            if(Repeat!=2||good.Count==0)return null;
            if(Shuffle){if(good.Count==1)return good[0];Track pick;do pick=good[dice.Next(good.Count)];while(pick==current);return pick;}
            int at=current==null?-1:Tracks.FindIndex(t=>t.Path==current.Path);
            for(int k=1;k<=Tracks.Count;k++){var t=Tracks[(at+k+Tracks.Count)%Tracks.Count];if(!t.Broken)return t;}
            return null;
        }
        static Track planned;
        // A track the desk put on a deck by itself leaves the queue when it is played, not when it is loaded.
        static void Taken(Track t){if(t!=null&&t==planned){Queue.Remove(t);dirty=true;}planned=null;}
        /// The other deck takes over: what was put on it by hand if it has not been played, else what comes next; it
        /// starts and the crossfader goes over to it in FadeSeconds (at once with 0).
        internal static void Next(float seconds=-1)
        {
            if(seconds<0)seconds=FadeSeconds;int live=Live,other=1-live;var side=Sides[other];var m=Mixer;
            // (2.30) During a crossfade «next» hurries it (a second): it put the track after on the deck coming in, cut
            // short at once, so the one coming in was skipped with a click.
            if(Fading){FadeTo(fadeTo>.5f?1:0,Mathf.Min(1,seconds),fadeStopping>=0);return;}
            if(side.Loading){Taken(side.Coming);pendingStart=(other,seconds);return;}
            if(side.Fresh&&m[other].Clip){Taken(side.Track);m[other].Position=m[other].CuePoint;Start(other);FadeTo(other,m[live].Playing?seconds:0);return;}
            planned=null;var t=Upcoming(true);if(t==null){Status=L.T("Дальше ничего нет: очередь пуста");return;}
            pendingStart=(other,seconds);Load(other,t);
        }
        static (int deck,float seconds)? pendingStart;
        internal static void Prev()
        {
            var m=Mixer;int live=Live;
            if(m[live].Clip&&m[live].Seconds>4){m[live].Position=0;return;}
            var current=Sides[live].Track;var before=History.LastOrDefault(t=>t!=current);if(before==null){m[live].Position=0;return;}
            // (2.30) The track left goes out of the history too: kept, a second «previous» came back to it (ping-pong).
            History.Remove(before);History.Remove(current);pendingStart=(1-live,1f);Load(1-live,before);
        }
        internal static void Stop(string why="")
        {
            var m=DjMixer.Live;foreach(var s in Sides){s.Generation++;s.Loading=false;}pendingStart=null;
            if(m!=null){m.A.Playing=false;m.B.Playing=false;}fadeLength=0;Status=why;
        }
        internal static void MicToggle(){var m=Mixer;m.MicOn=!m.MicOn;dirty=true;}

        // ---- what comes next, for the DJ's eyes (the dice are never thrown here: shuffle says so instead)
        static string Clock(float seconds){int s=Mathf.Max(0,Mathf.RoundToInt(seconds));return s/60+":"+(s%60).ToString("00");}
        internal static string NextTitle(out bool random)
        {
            random=false;var m=DjMixer.Live;int other=1-Live;var side=Sides[other];
            if(side.Loading)return side.Coming?.Title;if(m!=null&&side.Fresh&&m[other].Clip)return side.Track?.Title;
            if(Repeat==1&&Sides[Live].Track!=null)return Sides[Live].Track.Title;
            // (2.30) As Upcoming chooses (broken files passed by); the dice are not thrown: shuffle says so instead.
            int queued=Queue.Count(t=>!t.Broken);
            if(Shuffle&&(queued>1||queued==0&&Repeat==2&&Tracks.Count(t=>!t.Broken)>1)){random=true;return null;}
            return Upcoming(false)?.Title;
        }
        /// Seconds until automix starts its crossfade (below 0: under way; NaN: none is coming).
        internal static float MixIn{get{var m=DjMixer.Live;if(m==null||!AutoMix)return float.NaN;var d=m[Live];if(!d.Playing||!d.Clip)return float.NaN;return d.Length-(float)d.Seconds-Mathf.Max(Mathf.Min(FadeSeconds,d.Length/3),.05f);}}
        /// (2.30) Whether a host is speaking over the hall's speakers now, as this client hears them: a host holding the stage
        /// microphone or standing at it (StageRoles.Amplified), whose voice plays here above a speech level. A host's
        /// voice is sent only while it speaks (the voice gate), so an open microphone in silence does not count.
        internal const float HostSpeech=.012f;
        static bool HostSpeaking()
        {
            var voice=NativeCabaretVoice.Current;if(!voice||!(NativeCabaretClient.World?["players"] is JArray players))return false;
            foreach(var p in players)
            {
                int actor=(int?)p["actor"]??0;if(actor<=0||actor==CabaretNetwork.Actor||(string)p["role"]?["kind"]!="host")continue;
                if(StageRoles.Amplified(actor)&&voice.LevelOf(actor)>HostSpeech)return true;
            }
            return false;
        }
        internal static string NextLine()
        {
            var next=NextTitle(out bool random);string what=random?L.T("любой из ")+(Queue.Count>0?L.T("очереди"):L.T("папки")):next;var m=DjMixer.Live;
            if(!AutoMix)return L.T("Автомикс выкл")+(what!=null?L.T(" · далее: ")+what:"");
            if(what==null)return m!=null&&m[Live].Playing?L.T("Автомикс · дальше ничего: трек кончится через ")+Clock(m[Live].Length-(float)m[Live].Seconds):L.T("Автомикс вкл · очередь пуста");
            float mix=MixIn;return L.T("Далее: ")+what+(float.IsNaN(mix)?L.T(" · автомикс вкл"):mix>0?L.T(" · сведение через ")+Clock(mix):L.T(" · сведение идёт"));
        }

        // ---- what the hall hears, by name
        internal static string OnAir{get{var m=DjMixer.Live;if(m==null||!(m.A.Playing||m.B.Playing))return "";return Sides[Live].Track?.Title??"";}}

        // ---- every frame (from the voice connection)
        static bool wasAtDesk;
        internal static void Tick(bool atDesk)
        {
            var m=DjMixer.Live;
            if(atDesk&&m==null)m=Mixer;
            if(m==null)return;
            m.HostTalking=atDesk&&HostSpeaking();
            if(!atDesk)
            {
                if(m.A.Playing||m.B.Playing||Sides.Any(s=>s.Loading))Stop(wasAtDesk?L.T("Музыка на паузе: диджей отошёл от пульта"):"");
                // The hall's display is taken down by the DJ who walked away (stepping off by F the server does it).
                Report(false);
                wasAtDesk=false;KeysActive=false;SaveSoon();return;
            }
            wasAtDesk=true;
            // The crossfader's own move.
            if(fadeLength>0){float k=Mathf.Clamp01((Time.unscaledTime-fadeStart)/fadeLength);m.Fader=Mathf.Lerp(fadeFrom,fadeTo,k);if(k>=1){fadeLength=0;if(fadeStopping>=0){m[fadeStopping].Playing=false;}fadeStopping=-1;}}
            // A deck loaded to start (Next/Prev) starts when its track is in.
            if(pendingStart.HasValue){var (deck,seconds)=pendingStart.Value;var s=Sides[deck];if(!s.Loading){pendingStart=null;if(m[deck].Clip&&s.Error==null){m[deck].Position=m[deck].CuePoint;Start(deck);FadeTo(deck,m[1-deck].Playing?seconds:0);}
                // (2.30) It would not open: the one after it (Upcoming passes broken files by; none left, the status says so).
                else if(s.Error!=null&&s.Coming!=null&&s.Coming.Broken&&Upcoming(false)!=null)Next(seconds);}}
            // Automix: the next track is put on the other deck ten seconds before it is needed, and starts with the fade.
            int live=Live,other=1-live;var d=m[live];
            if(AutoMix&&d.Playing&&d.Clip&&!Fading&&!pendingStart.HasValue)
            {
                float left=d.Length-(float)d.Seconds,fade=Mathf.Min(FadeSeconds,d.Length/3);
                var side=Sides[other];
                // (2.30) A deck that «mix here» left playing, faded out to nothing and not in the headphones, is free:
                // it kept automix from putting the next track on it, and the hall went silent at the end.
                if(left<fade+10&&!side.Loading&&!side.Fresh&&m[other].Playing&&Unheard(other))m[other].Playing=false;
                if(left<fade+10&&!side.Loading&&!side.Fresh&&!m[other].Playing){planned=Upcoming(false);if(planned!=null)Load(other,planned);}
                if(left<=Mathf.Max(fade,.05f)&&(side.Fresh||side.Loading))Next(fade);
            }
            // A deck that ran out: with nothing to follow the hall hears the microphone alone.
            for(int i=0;i<2;i++)if(m[i].Ended&&!m[i].Playing)
            {
                m[i].Ended=false;m[i].Position=0;Sides[i].Fresh=false;int o=1-i;
                // (2.30) The deck the hall heard ran out while the other plays to nobody (faded out, not listened to):
                // with automix that one is stopped and what comes next follows.
                bool hall=DjMixer.FaderGain(i,m.Fader)>=DjMixer.FaderGain(o,m.Fader);
                if(AutoMix&&hall&&m[o].Playing&&Unheard(o)&&!pendingStart.HasValue)m[o].Playing=false;
                if((i==live||hall)&&!m[o].Playing&&!pendingStart.HasValue){if(AutoMix&&Upcoming(false)!=null)Next(0);else Status=L.T("Музыка закончилась");}
            }
            Keys();Report();SaveSoon();
        }

        /// A deck playing that nobody hears: the crossfader all the way from it and not in the DJ's headphones.
        static bool Unheard(int deck)=>!Sides[deck].Listen&&DjMixer.FaderGain(deck,Mixer.Fader)<.01f;

        // ---- the desk's keys (while the DJ stands at it): space play/pause, N next, M microphone, the arrows for the
        // crossfader (left/right) and the music level (up/down). Not while a text is being typed.
        internal static bool KeysActive;
        static void Keys()
        {
            KeysActive=StageRoles.Supported&&(string)StageRoles.Mine?["role"]?["kind"]=="dj";
            // (2.30) Nor while the game's chat (or any of its text fields) takes the letters: «m», «n» and the space bar were
            // the microphone, next and pause there.
            if(!KeysActive||DjDesk.Typing||WorldKeys.Typing)return;
            bool free=Cursor.lockState==CursorLockMode.Locked||DjDesk.Shown;if(!free)return;
            if(Input.GetKeyDown(KeyCode.Space)||Pad.Down(PadKey.DeckPlay))Toggle(Live);
            if(Input.GetKeyDown(KeyCode.N)||Pad.Down(PadKey.DeckNext))Next();
            if(Input.GetKeyDown(KeyCode.M)&&!EveningDevice.Open||Pad.Down(PadKey.DeckMic))MicToggle();
            // The arrows move the menu's selection while the desk's page is open; the sliders are there for the mouse.
            if(DjDesk.Shown)return;
            float dx=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0),dy=(Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.DownArrow)?1:0);
            var stick=Pad.Mix;if(Mathf.Abs(stick.x)>.25f)dx+=stick.x;if(Mathf.Abs(stick.y)>.25f)dy+=stick.y;
            if(dx!=0){SetFader(Mixer.Fader+dx*Time.unscaledDeltaTime*.8f);}
            if(dy!=0){Mixer.MusicLevel=Mathf.Clamp01(Mixer.MusicLevel+dy*Time.unscaledDeltaTime*.4f);dirty=true;}
        }

        // ---- what is playing, told to the hall (the server's dj_track; a server without it is not asked)
        static string sentTitle;static int sentDecks=-1,sentFader=-1,unanswered;static float sentAt=-100;
        internal static bool ServerShowsTrack=>NativeCabaretClient.World?["stage_roles"] is JObject s&&s.ContainsKey("dj_track");
        static void Report(bool here=true)
        {
            if(!ServerShowsTrack)return;var m=DjMixer.Live;
            string title=here?OnAir:"";if(title.Length>80)title=title.Substring(0,79)+"…";
            // Away from the desk there is only a title of one's own to take down.
            if(!here&&(int?)(NativeCabaretClient.World["stage_roles"]["dj_track"] as JObject)?["actor"]!=CabaretNetwork.Actor)return;
            int decks=(m.A.Playing?1:0)|(m.B.Playing?2:0),fader=title.Length==0?0:Mathf.RoundToInt(m.Fader*20)*5;if(title.Length==0)decks=0;
            var shown=NativeCabaretClient.World["stage_roles"]["dj_track"] as JObject;
            bool agrees=title.Length==0?shown==null||(int?)shown["actor"]!=CabaretNetwork.Actor:shown!=null&&(int?)shown["actor"]==CabaretNetwork.Actor&&(string)shown["title"]==title&&(int?)shown["decks"]==decks&&(int?)shown["fader"]==fader;
            if(agrees){unanswered=0;sentTitle=title;sentDecks=decks;sentFader=fader;return;}
            // At most one a second and a bit (the server's limit is one a second); a server that keeps not taking it is asked less.
            float wait=unanswered>4?10:1.2f;
            if(Time.unscaledTime-sentAt<wait)return;
            sentAt=Time.unscaledTime;unanswered++;sentTitle=title;sentDecks=decks;sentFader=fader;
            NativeCabaretClient.DjTrack(title,decks,fader);
        }

        // ---- kept between evenings
        static readonly Dictionary<string,float> lengths=new Dictionary<string,float>();
        static bool loaded,dirty;static float savedAt;static List<string> pendingQueue;
        static void Settings()
        {
            if(loaded)return;loaded=true;
            try
            {
                if(!File.Exists(SettingsFile))return;var j=JObject.Parse(File.ReadAllText(SettingsFile));
                saved=j;
                Shuffle=(bool?)j["shuffle"]??false;AutoMix=(bool?)j["auto"]??true;Repeat=Mathf.Clamp((int?)j["repeat"]??2,0,2);FadeSeconds=Mathf.Clamp((float?)j["fade"]??6,0,20);Monitor=Mathf.Clamp01((float?)j["monitor"]??.5f);
                for(int i=0;i<2;i++)Sides[i].Headphones=Mathf.Clamp01((float?)j["headphones_"+Name(i)]??1f);
                if(j["lengths"] is JObject l)foreach(var p in l.Properties())lengths[p.Name]=(float)p.Value;
                if(j["queue"] is JArray q)pendingQueue=q.Select(x=>(string)x).ToList();
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] DJ desk settings unreadable: "+e.GetType().Name);}
        }
        static JObject saved;
        static void Apply(){var m=DjMixer.Live;var j=saved;if(m==null||j==null)return;m.MusicLevel=Mathf.Clamp01((float?)j["music"]??.8f);m.MicLevel=Mathf.Clamp01((float?)j["mic"]??.5f);m.MicOn=(bool?)j["mic_on"]??true;m.DuckDb=Mathf.Clamp((float?)j["duck"]??12,0,30);}
        internal static float Monitor=.5f;
        internal static void Changed()=>dirty=true;
        static void SaveSoon(){if(dirty&&Time.unscaledTime-savedAt>1)Save();}
        internal static void Save()
        {
            dirty=false;savedAt=Time.unscaledTime;var m=DjMixer.Live;
            try
            {
                var j=new JObject{{"music",m?.MusicLevel??(float?)saved?["music"]??.8f},{"mic",m?.MicLevel??(float?)saved?["mic"]??.5f},{"mic_on",m?.MicOn??(bool?)saved?["mic_on"]??true},{"duck",m?.DuckDb??(float?)saved?["duck"]??12},
                    {"monitor",Monitor},{"headphones_A",Sides[0].Headphones},{"headphones_B",Sides[1].Headphones},{"fade",FadeSeconds},{"auto",AutoMix},{"shuffle",Shuffle},{"repeat",Repeat},
                    {"queue",new JArray((pendingQueue??Queue.Select(t=>t.Name).ToList()).Cast<object>())},{"lengths",JObject.FromObject(lengths.Where(p=>Tracks.Any(t=>t.Name+"|"+t.Size==p.Key)).ToDictionary(p=>p.Key,p=>Math.Round(p.Value,2)))}};
                saved=j;Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));File.WriteAllText(SettingsFile+".tmp",j.ToString());
                if(File.Exists(SettingsFile))File.Delete(SettingsFile);File.Move(SettingsFile+".tmp",SettingsFile);
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] DJ desk settings not saved: "+e.GetType().Name);}
        }

        // ---- as 2.18's deck had it (the stage roles check plays a track this way)
        internal static int Playing{get{var m=DjMixer.Live;if(m==null||!(m.A.Playing||m.B.Playing))return -1;var t=Sides[Live].Track;return t==null?-1:Tracks.FindIndex(x=>x.Path==t.Path);}}
        internal static bool Busy=>Playing>=0||Sides.Any(s=>s.Loading);
        internal static float Position=>DjMixer.Live==null?0:(float)DjMixer.Live[Live].Seconds;
        internal static float Length=>DjMixer.Live==null?0:DjMixer.Live[Live].Length;
        /// A track straight on the air: on the deck the crossfader is at, which plays at once.
        internal static void Play(int index){if(index<0||index>=Tracks.Count)return;int deck=Live;Load(deck,Tracks[index],true);}
    }

    /// Loads the decks' tracks and plays them to the DJ: one 2D source a deck, at what the hall gets of it (or all
    /// of it while the deck is listened to on its own), kept with the mixer's clock.
    internal sealed class DjDeskHost:MonoBehaviour
    {
        readonly AudioSource[] monitor=new AudioSource[2];
        internal void Silence(int deck){if(monitor[deck]){monitor[deck].Stop();monitor[deck].clip=null;}}
        void Update()
        {
            var m=DjMixer.Live;if(m==null)return;
            // (2.30) Out of the evening (left it, or lost the connection) nobody drives the desk any more (DjDeck.Tick is the
            // voice connection's): the decks stop, or the DJ went on hearing the set in the main menu, and came back to it.
            if((!NativeCabaretClient.Viewing||!NativeCabaretVoice.Current)&&(m.Playing||DjDeck.Sides.Any(s=>s.Loading)))DjDeck.Stop("");
            m.Pump();
            for(int i=0;i<2;i++)
            {
                var d=m[i];var side=DjDeck.Sides[i];
                float hall=DjMixer.FaderGain(i,m.Fader)*DjMixer.MusicGain(m.MusicLevel)*m.Ducked,level=DjDeck.Monitor*side.Headphones*(side.Listen?1:hall);
                bool on=d.Playing&&d.Clip&&level>.001f;
                if(!on){if(monitor[i]&&monitor[i].isPlaying)monitor[i].Stop();continue;}
                if(!monitor[i]){monitor[i]=gameObject.AddMapSound(MapBus.Music);monitor[i].spatialBlend=0;monitor[i].playOnAwake=false;monitor[i].loop=false;monitor[i].dopplerLevel=0;}
                var a=monitor[i];if(a.clip!=d.Clip){a.Stop();a.clip=d.Clip;}
                a.volume=level;
                int want=(int)Math.Min(d.Clip.samples-1,d.Position);
                if(!a.isPlaying){a.timeSamples=want;a.pitch=1;a.Play();continue;}
                // Two clocks (the sound card's and the stopwatch's) part by a little: a big step is a jump, a small
                // drift is taken up by playing a hair faster or slower.
                float behind=(want-a.timeSamples)/(float)d.Clip.frequency;
                if(Mathf.Abs(behind)>.15f){a.timeSamples=want;a.pitch=1;}else a.pitch=1+Mathf.Clamp(behind*.05f,-.003f,.003f);
            }
        }
        void OnDestroy(){DjDeck.Save();}
        void OnApplicationQuit(){DjDeck.Save();}
    }
}
