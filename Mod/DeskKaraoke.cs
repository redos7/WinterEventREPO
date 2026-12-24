using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «Караоке» (2.31, host only; on a world with `karaoke`): the song list (a karaoke video's link, a title,
        // the note file from the host's own folder and its offset), the guests' asks (let on / turn down / up the queue /
        // to the stage), the song on now (start, end, drop, once more), the evening's settings (how late the hall plays the
        // screen, the notes' share of the result, how quiet the hall is while somebody sings, the vote) and the last results.
        // Note files never travel with the mod: the host keeps them in BepInEx/config/StarlightCabaret/Karaoke and the
        // desk sends the chosen one to the world for the song (the world gives every client the notes of the song on).
        internal static string KaraokeFolder=>Path.Combine(BepInEx.Paths.ConfigPath,"StarlightCabaret","Karaoke");
        // Keep the stage and queue in sight while the host prepares another song.
        internal RectTransform KaraokeRoot;
        const float KLeft=12,KLeftW=330,KRight=KLeft+KLeftW+12,KRightW=W-12-KRight,KCardTop=Main,KCardH=96;
        readonly RectTransform[] kPages=new RectTransform[3];
        readonly List<KPlate> kPlates=new List<KPlate>();
        int kTab,kPicked,kFile,kNext,kBeforeAdd=-1;
        bool kSeek;
        float kFilesAt=-10,kAdding=-100,kHintUntil;
        string kSentLink,kSentTitle,kHintSeen="";
        string[] kFiles=Array.Empty<string>();
        KRows kSongs,kAsks,kResults;
        DeskField kLink,kTitle;
        KPlate kAdd,kFilePrev,kFileNext,kFileSend,kFileClear,kOffDown,kOffUp,kStart,kFinish,kCancel,kAgain,kCall,kVote;
        TextMeshProUGUI kSongsCaption,kAsksCaption,kNotesCaption,kFileLine,kOffset,kNowCaption,kNowLine,kNowMore,kNowScore,kNowScoreSays,kNowTime,kResultsCaption,kSongInfo,kFileInfo;
        KBadge kNowBadge;
        DeskFader kDelay,kWeight,kHush;
        TextMeshProUGUI KCaption(RectTransform root,string name,float x,float y,float w)
        {
            var t=kit.Text(name,root,x+2,y,w,12,KUi.MinType,DeskKit.Dim);
            t.fontStyle=FontStyles.Bold;
            return t;
        }
        KPlate Control(RectTransform parent,string text,UnityEngine.Events.UnityAction click,float x,float y,float w,DeskPlate.Kind look=DeskPlate.Kind.Plain)
        {
            var plate=new KPlate(kit,parent,text,click,w,KUi.SectionScale,19,look);
            plate.At(x,y);
            kPlates.Add(plate);
            return plate;
        }
        void KaraokeTab(int tab)
        {
            kLink.Focus(false);kTitle.Focus(false);
            kTab=tab;ask.Clear();
            for(int i=0;i<kPages.Length;i++)DeskKit.Show(kPages[i],i==tab);
            Refresh(true);
            Wire();
        }
        void BuildKaraoke(RectTransform root)
        {
            KaraokeRoot=root;
            var labels=new[]{L.T("Песни"),L.T("Ноты"),L.T("Звук и итоги")};
            for(int i=0;i<labels.Length;i++)
            {
                int index=i;
                var tab=Control(root,labels[i],()=>KaraokeTab(index),KLeft+112*i,Main+10,106);
                tab.Plate.On=()=>kTab==index;
                kPages[i]=DeskKit.Node("Karaoke "+labels[i],root,0,0,W,H);
            }
            DeskKit.Box("Karaoke divider",root,KRight-7,Main,1,270,DeskKit.Line);
            var library=kPages[0];
            kLink=new DeskField(kit,library,"Karaoke link",L.T("ссылка YouTube / VK (Ctrl+V)"),KLeft,Main+27,KLeftW,18,300,_=>{});
            kTitle=new DeskField(kit,library,"Karaoke title",L.T("название (можно пусто)"),KLeft,Main+49,KLeftW-92,18,80,_=>{});
            kAdd=Control(library,L.T("Добавить"),KaraokeAdd,KLeft+KLeftW-86,Main+58,86,DeskPlate.Kind.Primary);
            kAdd.Plate.Enabled=()=>!string.IsNullOrWhiteSpace(kLink.Value)&&kSentLink==null;
            kSongsCaption=KCaption(library,"Karaoke songs caption",KLeft,Main+81,208);
            kSongs=new KRows(kit,library,"Karaoke songs",KLeft,Main+94,KLeftW,6,29,20,12.5f,false)
                {Empty=L.T("Вставьте ссылку на караоке-видео"),PlateH=18};
            kSongs.Pager(library,KLeft+KLeftW,Main+81);
            BuildNotes(kPages[1]);
            BuildMix(kPages[2]);
            // A native MenuButton needs Awake before SetAction may resize its label.
            for(int i=0;i<kPages.Length;i++)DeskKit.Show(kPages[i],i==kTab);

            kAsksCaption=KCaption(root,"Karaoke asks caption",KRight,Main+109,204);
            kAsks=new KRows(kit,root,"Karaoke asks",KRight,Main+121,KRightW,5,30,20,12.5f,false)
                {Empty=L.T("Никто не записался (гости: Esc → «Караоке»)"),Slide=true,PlateH=18};
            kAsks.Pager(root,KRight+KRightW,Main+109);
            // The song on: who, what, how long, the score, and its actions.
            float c=KCardTop;KUi.Framed("Now panel",root,KRight,c,KRightW,KCardH,new Color(.07f,.09f,.13f,.92f),DeskKit.Faded(DeskKit.Gold,.35f));
            kNowCaption=KCaption(root,"Karaoke now caption",KRight+7,c+10,80);kNowCaption.text=L.T("НА СЦЕНЕ");
            kNowBadge=new KBadge(kit,root,"Karaoke now badge");
            kNowTime=kit.Text("Karaoke now time",root,KRight+KRightW-118,c+10,110,13,12,DeskKit.Dim,TextAlignmentOptions.Right);
            kNowLine=kit.Text("Karaoke now",root,KRight+8,c+28,KRightW-126-KMeterW-6,16,15,DeskKit.Gold);kNowLine.fontStyle=FontStyles.Bold;
            // (2.41) Live: the singer's microphone as I hear it (a small meter by the name) and the song (a thin bar).
            for(int i=0;i<KMeterBars;i++)kMeter[i]=DeskKit.Box("Karaoke mic level",root,KRight+KRightW-124-KMeterW+i*5,c+21,4,14,new Color(1,1,1,.08f));
            kLineBack=DeskKit.Box("Karaoke line progress",root,KRight+8,c+59,KRightW-16,3,new Color(1,1,1,.07f));kLineFill=DeskKit.Box("Fill",kLineBack.transform,0,0,0,3,DeskKit.Gold);
            kNowMore=kit.Text("Karaoke now more",root,KRight+8,c+45,KRightW-126,14,12,DeskKit.Ink);
            kNowScore=kit.Text("Karaoke now score",root,KRight+KRightW-118,c+29,110,18,17,DeskKit.Gold,TextAlignmentOptions.Right);kNowScore.fontStyle=FontStyles.Bold;
            kNowScoreSays=kit.Text("Karaoke now score says",root,KRight+KRightW-118,c+46,110,13,KUi.MinType,DeskKit.Dim,TextAlignmentOptions.Right);
            kCall=Control(root,L.T("На сцену"),()=>Call(kNext),KRight+8,c+78,92,DeskPlate.Kind.Primary);
            kStart=Control(root,L.T("Старт песни"),()=>Karaoke.Send(new JObject{{"op","start"}}),KRight+8,c+78,102,DeskPlate.Kind.Primary);
            kFinish=Control(root,L.T("Завершить"),()=>Confirmed("finish"+Karaoke.RunN,L.T("завершить выступление"),()=>Karaoke.Send(new JObject{{"op","finish"}})),KRight+8,c+78,102);
            kAgain=Control(root,L.T("Ещё раз"),()=>Karaoke.Send(new JObject{{"op","again"}}),KRight+106,c+78,80);
            kCancel=Control(root,L.T("Снять"),()=>Confirmed("cancel"+Karaoke.RunN,L.T("снять певца без оценки"),()=>Karaoke.Send(new JObject{{"op","cancel"}})),KRight+KRightW-84,c+78,76,DeskPlate.Kind.Danger);
        }
        void BuildNotes(RectTransform root)
        {
            Control(root,"←",()=>PickSong(-1),KLeft,Main+41,24);
            Control(root,"→",()=>PickSong(1),KLeft+KLeftW-24,Main+41,24);
            kNotesCaption=kit.Text("Song for notes",root,KLeft+30,Main+41,KLeftW-60,18,14,DeskKit.Gold,TextAlignmentOptions.Center);
            kSongInfo=kit.Text("Song notes status",root,KLeft+2,Main+64,KLeftW-4,14,12,DeskKit.Ink);
            DeskKit.Box("File rule",root,KLeft,Main+78,KLeftW,1,DeskKit.Line);
            kFileInfo=KCaption(root,"UltraStar",KLeft,Main+93,KLeftW-4);
            kFilePrev=Control(root,"←",()=>{kFile--;Refresh(true);},KLeft,Main+115,24);
            kFileNext=Control(root,"→",()=>{kFile++;Refresh(true);},KLeft+KLeftW-24,Main+115,24);
            kFileLine=kit.Text("Karaoke file",root,KLeft+30,Main+115,KLeftW-60,16,13,DeskKit.Ink,TextAlignmentOptions.Center);
            kFileSend=Control(root,L.T("Загрузить"),KaraokeSendNotes,KLeft,Main+141,124,DeskPlate.Kind.Primary);
            kFileClear=Control(root,L.T("Убрать ноты"),()=>Confirmed("notes"+kPicked,L.T("убрать ноты песни"),
                ()=>Karaoke.Send(new JObject{{"op","song_notes_clear"},{"song",kPicked}})),KLeft+KLeftW-104,Main+141,104,DeskPlate.Kind.Danger);
            DeskKit.Box("Offset rule",root,KLeft,Main+163,KLeftW,1,DeskKit.Line);
            kit.Text("Karaoke offset caption",root,KLeft+2,Main+182,160,15,13,DeskKit.Ink).text=L.T("Смещение нот");
            kOffDown=Control(root,"−",()=>KaraokeOffset(-50),KLeft+184,Main+182,26);
            kOffset=kit.Text("Karaoke offset",root,KLeft+211,Main+182,92,14,12,DeskKit.Ink,TextAlignmentOptions.Center);
            kOffUp=Control(root,"+",()=>KaraokeOffset(50),KLeft+304,Main+182,26);
            kit.Text("Offset help",root,KLeft+2,Main+204,KLeftW-4,14,12,DeskKit.Dim).text=L.T("− раньше   ·   + позже   ·   шаг 50 мс");
            kit.Text("Notes folder",root,KLeft+2,Main+234,KLeftW-4,14,12,DeskKit.Dim).text=L.T("Файлы UltraStar (.txt) в папке");
            kit.Text("Notes path",root,KLeft+2,Main+251,KLeftW-4,14,12,DeskKit.Ink).text="BepInEx/config/StarlightCabaret/Karaoke";
        }
        void BuildMix(RectTransform root)
        {
            float y=Main+31;
            kDelay=new DeskFader(kit,root,"Karaoke delay",L.T("Экран для зала позже"),KLeft,y,KLeftW,14,124,40,()=>KSetting("delay_ms",300)/1000f,f=>Karaoke.Send(new JObject{{"op","settings"},{"delay_ms",Mathf.RoundToInt(f*40)*25}}),f=>Mathf.RoundToInt(f*40)*25+L.T(" мс"),null,56);
            y+=21;kWeight=new DeskFader(kit,root,"Karaoke weight",L.T("Доля нот в итоге"),KLeft,y,KLeftW,14,124,10,()=>KSetting("weight",50)/100f,f=>Karaoke.Send(new JObject{{"op","settings"},{"weight",Mathf.RoundToInt(f*10)*10}}),f=>Mathf.RoundToInt(f*10)*10+" %",null,56);
            y+=21;kHush=new DeskFader(kit,root,"Karaoke hush",L.T("Зал, пока поют"),KLeft,y,KLeftW,14,124,4,()=>KSetting("hush",25)/100f,f=>Karaoke.Send(new JObject{{"op","settings"},{"hush",Mathf.RoundToInt(f*4)*25}}),f=>Mathf.RoundToInt(f*4)*25+" %",null,56);
            kVote=new KPlate(kit,root,L.T("Голосование"),()=>Karaoke.Send(new JObject{{"op","settings"},{"vote",Wanted.Not("karaoke vote",(bool?)Karaoke.State?["vote"]??true)}}),142,KUi.SectionScale,19,DeskPlate.Kind.Plain,true);
            kVote.At(KLeft,Main+105);
            kPlates.Add(kVote);
            kResultsCaption=KCaption(root,"Results",KLeft,Main+134,196);
            kResults=new KRows(kit,root,"Karaoke results",KLeft,Main+147,KLeftW,4,30,48,12.5f,false){Empty=L.T("Результатов пока нет")};
            kResults.Pager(root,KLeft+KLeftW,Main+134);
        }
        void PickSong(int direction)
        {
            var songs=Karaoke.State?["songs"] as JArray;
            if(songs==null||songs.Count==0)return;
            int at=songs.IndexOf(Karaoke.Song(kPicked));
            int next=(at+direction+songs.Count)%songs.Count;
            kPicked=(int)songs[next]["id"];
            kSeek=true;
            ask.Clear();
            Refresh(true);
        }
        static bool Locked(int id)=>id==(int?)Karaoke.Run?["song"]&&(Karaoke.Phase=="singing"||Karaoke.Phase=="voting");
        static void Call(int actor)
        {
            if(actor>0&&(Karaoke.Run==null||Karaoke.Phase=="result"))
                Karaoke.Send(new JObject{{"op","call"},{"actor",actor}});
        }
        void KaraokeOffset(int by)
        {
            var s=Karaoke.Song(kPicked);if(s==null||Locked(kPicked))return;int offset=(int?)s["offset_ms"]??0;
            Karaoke.Send(new JObject{{"op","song_set"},{"song",kPicked},{"offset_ms",offset+by}});
        }
        int KSetting(string key,int fallback)=>(int?)Karaoke.State?[key]??fallback;
        const int KMeterBars=8;const float KMeterW=KMeterBars*5-1;readonly Image[] kMeter=new Image[KMeterBars];Image kLineBack,kLineFill;float kLevel;
        /// Every frame while the desk is open: the singer's level (the voice as this desk hears it, eased) and the song's progress.
        void KaraokeLive()
        {
            string phase=Karaoke.Phase;bool live=phase=="called"||phase=="singing";int singer=Karaoke.Singer;
            float level=live&&singer>0&&NativeCabaretVoice.Current?NativeCabaretVoice.Current.LevelOf(singer):0;
            kLevel=level>kLevel?Mathf.Lerp(kLevel,level,.6f):Mathf.MoveTowards(kLevel,level,Time.unscaledDeltaTime*.8f);
            float lit=Mathf.Clamp01(Mathf.Sqrt(kLevel*4))*KMeterBars;
            for(int i=0;i<KMeterBars;i++){if(!kMeter[i])continue;DeskKit.Show(kMeter[i],live);if(!live)continue;bool on=i<lit;
                DeskKit.Tint(kMeter[i],!on?new Color(1,1,1,.08f):i>=KMeterBars-1?new Color(1f,.42f,.36f,1):i>=KMeterBars-3?new Color(1f,.80f,.38f,1):new Color(.55f,.88f,.60f,1));}
            double t=Karaoke.VideoTime,duration=(double?)Karaoke.RunSong?["duration"]??0;
            bool progress=phase=="singing"&&duration>0&&!double.IsNaN(t);
            DeskKit.Show(kLineBack,progress);
            if(!progress)return;
            var rect=kLineFill.rectTransform;
            float width=(KRightW-16)*Mathf.Clamp01((float)(t/duration));
            if(Mathf.Abs(rect.sizeDelta.x-width)>.3f)rect.sizeDelta=new Vector2(width,3);
        }
        void FrameKaraoke()
        {
            KaraokeLive();kAsks.Frame();
            if(kTab==0){kSongs.Frame();kLink.Frame();kTitle.Frame();}
            if(kTab==2){kResults.Frame();kDelay.Frame();kWeight.Frame();kHush.Frame();}
            foreach(var p in kPlates)p.Frame();
            if(kit.NavigationChanged){kit.NavigationChanged=false;Wire();}
        }
        void KaraokeAdd()
        {
            if(kSentLink!=null)return;
            if(string.IsNullOrWhiteSpace(kLink.Value)){Hint=L.T("Вставьте ссылку на видео (Ctrl+V в поле)");return;}
            kBeforeAdd=Karaoke.State?["songs"]?.Select(s=>(int)s["id"]).DefaultIfEmpty(0).Max()??0;
            kSentLink=kLink.Value;kSentTitle=kTitle.Value;kAdding=Time.unscaledTime;
            Karaoke.Send(new JObject{{"op","song_add"},{"link",kSentLink.Trim()},{"title",kSentTitle.Trim()}});
        }
        void KaraokeFiles()
        {
            if(Time.unscaledTime-kFilesAt<3)return;kFilesAt=Time.unscaledTime;
            try{Directory.CreateDirectory(KaraokeFolder);kFiles=Directory.GetFiles(KaraokeFolder,"*.txt").Select(Path.GetFileName).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray();}catch(Exception){kFiles=new string[0];}
        }
        /// The chosen file to the world for the picked song: read as UTF-8, or as Windows-1251 / Latin-1 when that fails
        /// (older UltraStar files), and sent in parts.
        void KaraokeSendNotes()
        {
            if(kUpload.Count>0||Locked(kPicked))return;
            if(kPicked<=0){Hint=L.T("Сначала выберите песню в списке");return;}
            if(kFiles.Length==0){Hint=L.T("В папке нет файлов .txt");return;}
            string path=Path.Combine(KaraokeFolder,kFiles[((kFile%kFiles.Length)+kFiles.Length)%kFiles.Length]);string text;
            try
            {
                var bytes=File.ReadAllBytes(path);if(bytes.Length>200000){Hint=L.T("Файл слишком большой");return;}
                try{text=new System.Text.UTF8Encoding(false,true).GetString(bytes);}
                catch(Exception){try{text=System.Text.Encoding.GetEncoding(1251).GetString(bytes);}catch(Exception){text=System.Text.Encoding.GetEncoding(28591).GetString(bytes);}}
            }
            catch(Exception e){Hint=L.T("Файл не читается: ")+e.GetType().Name;return;}
            // Only what the world reads: the headers it uses and the notes (a cover, a video name, comments stay home).
            var keep=text.TrimStart('\uFEFF').Replace("\r","").Split('\n').Where(l=>{var t=l.TrimStart();if(t.Length==0)return false;if(t[0]!='#')return true;var key=t.Split(':')[0].ToUpperInvariant();return key=="#TITLE"||key=="#ARTIST"||key=="#BPM"||key=="#GAP"||key=="#RELATIVE";});
            string body=string.Join("\n",keep);
            if(string.IsNullOrWhiteSpace(body)){Hint=L.T("Не удалось загрузить ноты");return;}
            if(System.Text.Encoding.UTF8.GetByteCount(body)>40000){Hint=L.T("Файл нот слишком длинный");return;}
            // Leave room for the JSON envelope and escaping. Never split a UTF-16 surrogate pair.
            var chunks=new List<string>();
            for(int at=0;at<body.Length;)
            {
                int end=Math.Min(at+1200,body.Length);
                if(end<body.Length&&char.IsHighSurrogate(body[end-1]))end--;
                chunks.Add(body.Substring(at,end-at));at=end;
            }
            kUploadRoom=NativeCabaretClient.Client?.CurrentRoom;
            kUploadSong=kPicked;kParts=chunks.Count;
            for(int i=0;i<chunks.Count;i++)
                kUpload.Enqueue(new JObject{{"op","song_notes"},{"song",kPicked},{"part",i},{"parts",kParts},{"text",chunks[i]}});
        }
        // A short upload continues if the desk closes. Never carry a file to another connection.
        static readonly Queue<JObject> kUpload=new Queue<JObject>();
        static object kUploadRoom;
        static float kUploadAt;
        static int kUploadSong,kParts;
        internal static void SendKaraokePart()
        {
            if(kUpload.Count==0)return;
            if(kUploadRoom==null||!ReferenceEquals(kUploadRoom,NativeCabaretClient.Client?.CurrentRoom)||
                Karaoke.Song(kUploadSong)==null||Locked(kUploadSong))
                kUpload.Clear();
            else if(Time.unscaledTime>=kUploadAt)
            {
                kUploadAt=Time.unscaledTime+.12f;
                Karaoke.Send(kUpload.Dequeue());
            }
            if(kUpload.Count==0)kUploadRoom=null;
        }
        void RefreshNotes(JObject picked)
        {
            KaraokeFiles();
            var notes=picked?["notes"] as JObject;
            string error=(string)picked?["notes_error"];
            bool sending=kUpload.Count>0,locked=Locked(kPicked);
            DeskKit.Say(kNotesCaption,picked==null?L.T("Сначала выберите песню в списке"):Karaoke.Title(picked));
            string info=notes==null?L.T("без нот"):L.T("ноты · ")+(int?)notes["lines"]+L.T(" стр.")+"  "+(string)notes["artist"];
            if(!string.IsNullOrEmpty(error))info=L.T("ноты: ошибка")+" · "+error;
            if(locked)info=L.T("Дождитесь окончания выступления");
            DeskKit.Say(kSongInfo,picked==null?"":info);
            DeskKit.Tint(kSongInfo,!string.IsNullOrEmpty(error)?KUi.Bad:locked?KUi.Wait:notes!=null?KUi.Ready:DeskKit.Dim);
            int count=kFiles.Length;
            kFile=count==0?0:((kFile%count)+count)%count;
            DeskKit.Say(kFileInfo,"UltraStar  ·  "+(count==0?"0":(kFile+1)+" / "+count));
            DeskKit.Say(kFileLine,count==0?L.T("файлов нет"):kFiles[kFile]);
            kFilePrev.Show(count>1&&!sending);kFileNext.Show(count>1&&!sending);
            kFileSend.Show(sending||picked!=null&&!locked&&count>0);
            kFileSend.Say(sending?L.T("ноты…")+" "+(kParts-kUpload.Count)+"/"+kParts:L.T("Загрузить"));
            kFileClear.Show(!sending&&!locked&&(notes!=null||!string.IsNullOrEmpty(error)));
            kFileClear.Say(Sure("notes"+kPicked,L.T("Убрать ноты")));
            int offset=(int?)picked?["offset_ms"]??0;
            DeskKit.Say(kOffset,picked==null?"":(offset>0?"+":"")+offset+L.T(" мс"));
            kOffDown.Show(picked!=null&&!locked&&offset>-60000);kOffUp.Show(picked!=null&&!locked&&offset<60000);
        }
        static KRows.Act KAct(string label,UnityEngine.Events.UnityAction action,float width=KUi.RowW,DeskPlate.Kind look=DeskPlate.Kind.Plain)=>new KRows.Act{Label=label,Do=action,Width=width,Look=look};
        void RefreshSongs(List<JObject> songs)
        {
            DeskKit.Say(kSongsCaption,L.T("ПЕСНИ ВЕЧЕРА · ")+songs.Count+" / 16");
            var rows=new List<KRows.Item>();
            foreach(var s in songs)
            {
                int id=(int)s["id"];
                var acts=new List<KRows.Act>{KAct(L.T("Ноты"),()=>{kPicked=id;KaraokeTab(1);},44)};
                if((id!=(int?)Karaoke.Run?["song"]||Karaoke.Phase=="result")&&(kUpload.Count==0||kUploadSong!=id))
                    acts.Add(KAct(Sure("ksong"+id,L.T("Убрать")),()=>Confirmed("ksong"+id,L.T("убрать песню и её заявки"),
                        ()=>Karaoke.Send(new JObject{{"op","song_remove"},{"song",id}})),54,DeskPlate.Kind.Danger));
                rows.Add(new KRows.Item{Key="song"+id,Lead=(rows.Count+1)+".",Text=Karaoke.Title(s),Selected=id==kPicked,
                    Colour=Karaoke.Ready(s)?DeskKit.Ink:(string)s["state"]=="preparing"?KUi.Wait:KUi.Bad,
                    Detail=ScreenConsole.SourceTag((string)s["source"])+"  ·  "+Karaoke.MediaLabel(s),
                    Select=()=>{kPicked=id;Refresh(true);},Acts=acts.ToArray()});
            }
            kSongs.Set(rows);
            if(kSeek)
            {
                kSongs.Reveal(songs.FindIndex(s=>(int)s["id"]==kPicked));
                kSongs.FlashKey("song"+kPicked);kSeek=false;
            }
        }
        void RefreshMix(JObject k)
        {
            bool vote=(bool?)k["vote"]??true;kVote.Chip(vote?L.T("да"):L.T("нет"),vote);
            var results=(k["results"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            DeskKit.Say(kResultsCaption,L.T("ИТОГИ")+(results.Count>0?" · "+results.Count:""));
            var res=new List<KRows.Item>();
            foreach(var r in results)
            {
                var pitch=r["pitch"];int votes=(int?)r["votes"]??0;var badges=new List<(string,Color)>();
                if(Karaoke.Mark(r) is int jury)badges.Add((L.T("жюри ")+Karaoke.Stars(jury),PlayerList.RoleColour("jury")));
                else if(votes>0)badges.Add((Karaoke.Stars((int?)r["stars"]??0)+"★ ×"+votes,KUi.Gold));
                if(pitch!=null&&pitch.Type==JTokenType.Integer)badges.Add((L.T("ноты ")+(int)pitch,KUi.Vk));
                badges.Add(("+"+(int?)r["points"],KUi.Ready));
                res.Add(new KRows.Item{Key="res"+(int?)r["n"],Lead=((int?)r["total"]??0).ToString(),Text=(string)r["name"],Title=Titles.Of((int?)r["actor"]??0,(string)r["name"]),Detail=(string)r["title"],Badges=badges.ToArray()});
            }
            kResults.Set(res);
        }
        string JuryLine()
        {
            var names=Karaoke.StillToMark().Select(a=>Short(Name(a),14)).ToList();
            if(names.Count==0)return L.T("Жюри поставило все оценки");
            return KReveal.Names(L.T("Ждём жюри: "),names,s=>kNowMore.GetPreferredValues(s).x<=kNowMore.rectTransform.rect.width);
        }
        void RefreshKaraoke(bool force)
        {
            var k=Karaoke.State;
            if(k==null){DeskKit.Say(kSongsCaption,L.T("Этот сервер ещё не умеет караоке"));kSongs.Set(new List<KRows.Item>());kAsks.Set(new List<KRows.Item>());return;}
            var songs=(k["songs"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            if(kSentLink!=null)
            {
                int added=songs.FindIndex(s=>(int)s["id"]>kBeforeAdd);
                if(added>=0)
                {
                    kPicked=(int)songs[added]["id"];kSeek=true;
                    if(kLink.Value==kSentLink&&kTitle.Value==kSentTitle){kLink.Set("");kTitle.Set("");}
                    kSentLink=null;
                }
                else if(NativeCabaretClient.LastErrorAt>=kAdding||Time.unscaledTime-kAdding>8){kSentLink=null;kBeforeAdd=-1;}
            }
            kAdd.Say(kSentLink==null?L.T("Добавить"):"…");
            if(songs.All(s=>(int)s["id"]!=kPicked))kPicked=(int?)songs.FirstOrDefault()?["id"]??0;
            if(kTab==0)RefreshSongs(songs);
            if(kTab==1)RefreshNotes(Karaoke.Song(kPicked));

            var run=Karaoke.Run;string phase=Karaoke.Phase;
            var asks=(k["asks"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            DeskKit.Say(kAsksCaption,L.T("ОЧЕРЕДЬ · ")+asks.Count);
            var order=new List<KRows.Item>();
            kNext=0;
            foreach(var a in asks)
            {
                int actor=(int)a["actor"],at=order.Count;
                var song=Karaoke.Song((int)a["song"]);
                bool ok=(bool?)a["ok"]==true,ready=Karaoke.Ready(song);
                if(ok&&ready&&kNext==0)kNext=actor;
                var acts=new List<KRows.Act>();
                if(!ok)acts.Add(KAct(L.T("Принять"),()=>Karaoke.Send(new JObject{{"op","admit"},{"actor",actor},{"yes",true}}),58));
                else if(ready&&(run==null||phase=="result"))acts.Add(KAct(L.T("На сцену"),()=>Call(actor),58,DeskPlate.Kind.Primary));
                if(at>0)acts.Add(KAct("↑",()=>Karaoke.Send(new JObject{{"op","move"},{"actor",actor},{"to",at-1}}),KUi.GlyphW));
                if(at+1<asks.Count)acts.Add(KAct("↓",()=>Karaoke.Send(new JObject{{"op","move"},{"actor",actor},{"to",at+1}}),KUi.GlyphW));
                // (2.34.30) An approved place is lost for good (asking again starts at the end): asked first.
                Action drop=()=>Karaoke.Send(new JObject{{"op","admit"},{"actor",actor},{"yes",false}});
                acts.Add(KAct(Sure("kno"+actor,"×"),()=>{if(ok)Confirmed("kno"+actor,L.T("убрать из очереди: ")+Name(actor)+L.T(" — место уже одобрено, записываться придётся заново"),drop);else drop();},Asking("kno"+actor)?54:KUi.GlyphW,DeskPlate.Kind.Danger));
                order.Add(new KRows.Item{Key="ask"+actor,Lead=(at+1)+".",Text=(string)a["name"],Title=Titles.Of(actor),Colour=ok?KUi.Ready:KUi.Wait,
                    Detail=(ready?ok?L.T("принят"):L.T("ждёт"):Karaoke.MediaLabel(song))+" · "+Karaoke.Title(song),Acts=acts.ToArray()});
            }
            kAsks.Set(order);
            float c=KCardTop;
            if(run==null)
            {
                kNowBadge.Hide();
                var next=asks.FirstOrDefault(a=>(int)a["actor"]==kNext);
                DeskKit.Say(kNowLine,next==null?L.T("На сцене никого"):L.T("Далее · ")+(string)next["name"]);TitleTag.Set(kNowLine,next==null?null:Titles.Of(kNext));
                DeskKit.Say(kNowMore,next==null?L.T("Примите заявку из очереди"):Karaoke.Title(Karaoke.Song((int)next["song"])));
                DeskKit.Say(kNowScore,"");DeskKit.Say(kNowScoreSays,"");DeskKit.Say(kNowTime,"");
            }
            else
            {
                var song=Karaoke.RunSong;
                kNowBadge.Set(Karaoke.PhaseLabel(phase),Karaoke.PhaseColour(phase),KRight+12+Mathf.Ceil(kNowCaption.GetPreferredValues(kNowCaption.text).x),c+10);
                DeskKit.Say(kNowLine,(string)run["name"]);TitleTag.Set(kNowLine,Titles.Of((int?)run["actor"]??0,(string)run["name"]));DeskKit.Say(kNowMore,phase=="voting"&&Karaoke.Jurors>0?JuryLine():Karaoke.Title(song));
                double t=Karaoke.VideoTime,length=(double?)song?["duration"]??0;
                DeskKit.Say(kNowTime,phase=="voting"?Karaoke.VoteSeconds()+L.T(" с"):
                    (phase=="singing"&&!double.IsNaN(t)?Karaoke.Clock(t)+" / ":"")+Karaoke.Clock(length));
                var r=run["result"] as JObject;
                if(Karaoke.Revealing){DeskKit.Say(kNowScore,"");DeskKit.Say(kNowScoreSays,L.T("оценки жюри"));}
                else if(phase=="result"&&r!=null){DeskKit.Say(kNowScore,((int?)r["total"]??0).ToString());DeskKit.Say(kNowScoreSays,L.T("итог · +")+(int?)r["points"]+L.T(" очков"));}
                else if(phase=="voting"){DeskKit.Say(kNowScore,((int?)run["votes"]??0).ToString());DeskKit.Say(kNowScoreSays,L.T("голосов"));}
                else if(song?["notes"] is JObject&&phase=="singing"){var kn=Karaoke.Notes;double kt=Karaoke.VideoTime;int kl=kn!=null&&!double.IsNaN(kt)?kn.LineAt(kn.BeatAt(kt)):-1;DeskKit.Say(kNowScore,((int?)run["pitch"]??0).ToString());DeskKit.Say(kNowScoreSays,kn!=null&&kl>=0?L.T("строка ")+(kl+1)+L.T(" из ")+kn.Lines.Length:L.T("по нотам · строк ")+(int?)run["lines"]);}
                else
                {
                    DeskKit.Say(kNowScore,"");
                    DeskKit.Say(kNowScoreSays,phase=="called"?(Karaoke.Amplified(Karaoke.Singer)?L.T("У микрофона"):L.T("Ждём певца")):"");
                }
            }
            kCall.Show((run==null||phase=="result")&&kNext>0);
            kStart.Show(phase=="called"&&Karaoke.Ready(Karaoke.RunSong)&&!(kUpload.Count>0&&kUploadSong==(int?)run?["song"]));
            kFinish.Show(phase=="singing");kAgain.Show(phase=="result"&&Karaoke.Ready(Karaoke.RunSong));
            kCancel.Show(phase=="called"||phase=="singing");
            kCancel.Say(Sure("cancel"+Karaoke.RunN,L.T("Снять")));
            kFinish.Say(Sure("finish"+Karaoke.RunN,L.T("Завершить")));
            if(kTab==2)RefreshMix(k);
            // A message on the desk's bottom line stays a few seconds, then the line goes back to the desk's own hint.
            if(Hint!=kHintSeen){kHintSeen=Hint;kHintUntil=Time.unscaledTime+6;}else if(Hint.Length>0&&kUpload.Count==0&&Time.unscaledTime>kHintUntil)Hint="";
        }
    }
}
