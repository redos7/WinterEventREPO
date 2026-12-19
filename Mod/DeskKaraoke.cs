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
        // (2.30.3) Laid out like the DJ desk: the left half is the song list with the add line and the note controls
        // docked under it; the right half the queue, the «on stage» card, the evening's settings and the results. Every
        // command stands on a plate of its class (KUi): «На сцену» the primary, the card's and sections' actions one
        // size, row actions one smaller size; states are badges.
        KRows kSongs,kAsks,kResults;DeskField kLink,kTitle;KPlate kAdd,kFilePrev,kFileNext,kFileSend,kFileClear,kOffDown,kOffUp,kStart,kFinish,kCancel,kAgain,kCall,kVote;
        TextMeshProUGUI kSongsCaption,kAsksCaption,kNotesCaption,kFileLine,kOffset,kNowCaption,kNowLine,kNowMore,kNowScore,kNowScoreSays,kNowTime,kResultsCaption;KBadge kNowBadge;DeskFader kDelay,kWeight,kHush;
        internal RectTransform KaraokeRoot;string kActsLaid,kHintSeen="";float kHintUntil;
        string kLinkTyped="",kTitleTyped="";int kPicked,kFile;string[] kFiles=new string[0];float kFilesAt=-10;
        readonly Queue<JObject> kUpload=new Queue<JObject>();float kUploadAt;
        const float KLeft=12,KLeftW=372,KRight=KLeft+KLeftW+12,KRightW=W-12-KRight,KCardTop=Main+88,KCardH=80;
        TextMeshProUGUI KCaption(RectTransform root,string name,float x,float y,float w){var t=kit.Text(name,root,x+2,y,w,12,KUi.MinType,DeskKit.Dim);t.fontStyle=FontStyles.Bold;return t;}
        void BuildKaraoke(RectTransform root)
        {
            KaraokeRoot=root;
            // ---- the left: the songs
            kSongsCaption=KCaption(root,"Karaoke songs caption",KLeft,Main+8,KLeftW);
            kSongs=new KRows(kit,root,"Karaoke songs",KLeft,Main+16,KLeftW,7,20,18){Empty=L.T("Список пуст: вставьте ссылку на караоке-видео YouTube или VK")};
            float y=Main+168;
            kLink=new DeskField(kit,root,"Karaoke link",L.T("ссылка YouTube / VK (Ctrl+V)"),KLeft,y-8.5f,196,17,300,v=>kLinkTyped=v);
            kTitle=new DeskField(kit,root,"Karaoke title",L.T("название (можно пусто)"),KLeft+200,y-8.5f,KLeftW-200-KUi.SectionW-4,17,80,v=>kTitleTyped=v);
            kAdd=new KPlate(kit,root,L.T("Добавить"),KaraokeAdd,KUi.SectionW,KUi.SectionScale,KUi.SectionH);kAdd.At(KLeft+KLeftW-KUi.SectionW,y);
            DeskKit.Box("Split",root,KLeft,Main+182,KLeftW,1,DeskKit.Line);
            // The notes of the picked song: the file from the host's folder, its offset.
            kNotesCaption=KCaption(root,"Karaoke notes caption",KLeft,Main+193,KLeftW);
            y=Main+212;
            kFilePrev=new KPlate(kit,root,"←",()=>{kFile--;Refresh(true);},KUi.GlyphW,KUi.SectionScale,KUi.SectionH);kFilePrev.At(KLeft,y);
            KUi.Framed("Karaoke file box",root,KLeft+KUi.GlyphW+4,y-8.5f,170,17,new Color(.04f,.05f,.08f,.85f),DeskKit.Line);
            kFileLine=kit.Text("Karaoke file",root,KLeft+KUi.GlyphW+10,y,158,14,12,DeskKit.Ink);
            kFileNext=new KPlate(kit,root,"→",()=>{kFile++;Refresh(true);},KUi.GlyphW,KUi.SectionScale,KUi.SectionH);kFileNext.At(KLeft+KUi.GlyphW+178,y);
            kFileSend=new KPlate(kit,root,L.T("Загрузить"),KaraokeSendNotes,KUi.SectionW,KUi.SectionScale,KUi.SectionH);kFileSend.At(KLeft+2*KUi.GlyphW+182,y);
            kFileClear=new KPlate(kit,root,L.T("Убрать ноты"),()=>{if(kPicked>0)Karaoke.Send(new JObject{{"op","song_notes_clear"},{"song",kPicked}});},KUi.SectionW+20,KUi.SectionScale,KUi.SectionH,DeskPlate.Kind.Danger);kFileClear.At(KLeft+KLeftW-KUi.SectionW-20,y);
            y=Main+234;
            kit.Text("Karaoke offset caption",root,KLeft+2,y,96,14,12,DeskKit.Dim).text=L.T("Смещение нот");
            kOffDown=new KPlate(kit,root,"−",()=>KaraokeOffset(-50),KUi.GlyphW,KUi.SectionScale,KUi.SectionH);kOffDown.At(KLeft+104,y);
            kOffset=kit.Text("Karaoke offset",root,KLeft+104+KUi.GlyphW+2,y,60,14,12,DeskKit.Ink,TextAlignmentOptions.Center);kOffset.fontStyle=FontStyles.Bold;
            kOffUp=new KPlate(kit,root,"+",()=>KaraokeOffset(50),KUi.GlyphW,KUi.SectionScale,KUi.SectionH);kOffUp.At(KLeft+104+KUi.GlyphW+64,y);
            kit.Text("Karaoke offset says",root,KLeft+104+2*KUi.GlyphW+70,y,KLeftW-104-2*KUi.GlyphW-72,14,KUi.MinType,DeskKit.Dim).text=L.T("шаг 50 мс · позже/раньше слов");
            kit.Text("Karaoke folder",root,KLeft+2,Main+254,KLeftW,13,KUi.MinType,DeskKit.Dim).text=L.T("Папка нот: BepInEx/config/StarlightCabaret/Karaoke");
            // ---- the right: the queue
            kAsksCaption=KCaption(root,"Karaoke asks caption",KRight,Main+8,KRightW);
            kAsks=new KRows(kit,root,"Karaoke asks",KRight,Main+16,KRightW,3,20,16){Empty=L.T("Никто не записался (гости: Esc → «Караоке»)"),Slide=true};
            // The song on: who, what, how long, the score, and its actions.
            float c=KCardTop;KUi.Framed("Now panel",root,KRight,c,KRightW,KCardH,new Color(.07f,.09f,.13f,.92f),DeskKit.Faded(DeskKit.Gold,.35f));
            kNowCaption=KCaption(root,"Karaoke now caption",KRight+7,c+10,80);kNowCaption.text=L.T("НА СЦЕНЕ");
            kNowBadge=new KBadge(kit,root,"Karaoke now badge");
            kNowTime=kit.Text("Karaoke now time",root,KRight+KRightW-118,c+10,110,13,12,DeskKit.Dim,TextAlignmentOptions.Right);
            kNowLine=kit.Text("Karaoke now",root,KRight+8,c+28,KRightW-126-KMeterW-6,16,15,DeskKit.Gold);kNowLine.fontStyle=FontStyles.Bold;
            // (2.41) Live: the singer's microphone as I hear it (a small meter by the name) and the line being sung (a thin bar).
            for(int i=0;i<KMeterBars;i++)kMeter[i]=DeskKit.Box("Karaoke mic level",root,KRight+KRightW-124-KMeterW+i*5,c+21,4,14,new Color(1,1,1,.08f));
            kLineBack=DeskKit.Box("Karaoke line progress",root,KRight+8,c+54,KRightW-136,3,new Color(1,1,1,.07f));kLineFill=DeskKit.Box("Fill",kLineBack.transform,0,0,0,3,DeskKit.Gold);
            kNowMore=kit.Text("Karaoke now more",root,KRight+8,c+45,KRightW-126,14,12,DeskKit.Ink);
            kNowScore=kit.Text("Karaoke now score",root,KRight+KRightW-118,c+29,110,18,17,DeskKit.Gold,TextAlignmentOptions.Right);kNowScore.fontStyle=FontStyles.Bold;
            kNowScoreSays=kit.Text("Karaoke now score says",root,KRight+KRightW-118,c+46,110,13,KUi.MinType,DeskKit.Dim,TextAlignmentOptions.Right);
            kCall=new KPlate(kit,root,L.T("На сцену"),()=>Karaoke.Send(new JObject{{"op","call"}}),KUi.PrimaryW,KUi.PrimaryScale,KUi.PrimaryH,DeskPlate.Kind.Primary);
            kStart=new KPlate(kit,root,L.T("Старт песни"),()=>Karaoke.Send(new JObject{{"op","start"}}),KUi.SectionW,KUi.SectionScale,KUi.SectionH);
            kFinish=new KPlate(kit,root,L.T("Конец"),()=>Karaoke.Send(new JObject{{"op","finish"}}),KUi.SectionW,KUi.SectionScale,KUi.SectionH);
            kAgain=new KPlate(kit,root,L.T("Ещё раз"),()=>Karaoke.Send(new JObject{{"op","again"}}),KUi.SectionW,KUi.SectionScale,KUi.SectionH);
            kCancel=new KPlate(kit,root,L.T("Снять"),()=>Confirmed("kcancel",L.T("снять певца без оценки"),()=>Karaoke.Send(new JObject{{"op","cancel"}})),KUi.SectionW,KUi.SectionScale,KUi.SectionH,DeskPlate.Kind.Danger);
            // ---- the settings
            y=KCardTop+KCardH+8;
            kDelay=new DeskFader(kit,root,"Karaoke delay",L.T("Экран для зала позже"),KRight,y,KRightW,14,124,40,()=>KSetting("delay_ms",300)/1000f,f=>Karaoke.Send(new JObject{{"op","settings"},{"delay_ms",Mathf.RoundToInt(f*40)*25}}),f=>Mathf.RoundToInt(f*40)*25+L.T(" мс"),null,56);
            y+=16;kWeight=new DeskFader(kit,root,"Karaoke weight",L.T("Доля нот в итоге"),KRight,y,KRightW,14,124,10,()=>KSetting("weight",50)/100f,f=>Karaoke.Send(new JObject{{"op","settings"},{"weight",Mathf.RoundToInt(f*10)*10}}),f=>Mathf.RoundToInt(f*10)*10+" %",null,56);
            y+=16;kHush=new DeskFader(kit,root,"Karaoke hush",L.T("Зал, пока поют"),KRight,y,KRightW,14,124,4,()=>KSetting("hush",25)/100f,f=>Karaoke.Send(new JObject{{"op","settings"},{"hush",Mathf.RoundToInt(f*4)*25}}),f=>Mathf.RoundToInt(f*4)*25+" %",null,56);
            // ---- the results, with the vote's switch on their line
            y+=27;kResultsCaption=KCaption(root,"Karaoke results caption",KRight,y,KRightW-KUi.ToggleW-8);
            kVote=new KPlate(kit,root,L.T("Голосование"),()=>Karaoke.Send(new JObject{{"op","settings"},{"vote",!((bool?)Karaoke.State?["vote"]??true)}}),KUi.ToggleW,KUi.SectionScale,KUi.SectionH,DeskPlate.Kind.Plain,true);
            kVote.At(KRight+KRightW-KUi.ToggleW,y);
            kResults=new KRows(kit,root,"Karaoke results",KRight,y+10,KRightW,2,16,44,12,false){Empty=L.T("Результатов пока нет")};
        }
        void KaraokeOffset(int by)
        {
            var s=Karaoke.Song(kPicked);if(s==null)return;int offset=(int?)s["offset_ms"]??0;
            Karaoke.Send(new JObject{{"op","song_set"},{"song",kPicked},{"offset_ms",offset+by}});
        }
        int KSetting(string key,int fallback)=>(int?)Karaoke.State?[key]??fallback;
        const int KMeterBars=8;const float KMeterW=KMeterBars*5-1;readonly Image[] kMeter=new Image[KMeterBars];Image kLineBack,kLineFill;float kLevel;
        /// Every frame while the desk is open: the singer's level (the voice as this desk hears it, eased) and the line's progress.
        void KaraokeLive()
        {
            string phase=Karaoke.Phase;bool live=phase=="called"||phase=="singing";int singer=Karaoke.Singer;
            float level=live&&singer>0&&NativeCabaretVoice.Current?NativeCabaretVoice.Current.LevelOf(singer):0;
            kLevel=level>kLevel?Mathf.Lerp(kLevel,level,.6f):Mathf.MoveTowards(kLevel,level,Time.unscaledDeltaTime*.8f);
            float lit=Mathf.Clamp01(Mathf.Sqrt(kLevel*4))*KMeterBars;
            for(int i=0;i<KMeterBars;i++){if(!kMeter[i])continue;DeskKit.Show(kMeter[i],live);if(!live)continue;bool on=i<lit;
                DeskKit.Tint(kMeter[i],!on?new Color(1,1,1,.08f):i>=KMeterBars-1?new Color(1f,.42f,.36f,1):i>=KMeterBars-3?new Color(1f,.80f,.38f,1):new Color(.55f,.88f,.60f,1));}
            var notes=Karaoke.Notes;double t=Karaoke.VideoTime;bool line=phase=="singing"&&notes!=null&&!double.IsNaN(t)&&kLineBack;if(kLineBack){DeskKit.Show(kLineBack,line);}
            if(!line)return;
            double beat=notes.BeatAt(t);int at=notes.LineAt(beat);float part=0;
            if(at>=0){var l=notes.Lines[at];part=Mathf.Clamp01((float)((beat-l.Start)/Math.Max(1,l.End-l.Start)));}else part=1;
            var r=kLineFill.rectTransform;float w=(KRightW-136)*part;if(Mathf.Abs(r.sizeDelta.x-w)>.3f)r.sizeDelta=new Vector2(w,r.sizeDelta.y);
        }
        void FrameKaraoke()
        {
            KaraokeLive();
            kSongs.Frame();kAsks.Frame();kResults.Frame();kLink.Frame();kTitle.Frame();kDelay.Frame();kWeight.Frame();kHush.Frame();
            foreach(var p in new[]{kAdd,kFilePrev,kFileNext,kFileSend,kFileClear,kOffDown,kOffUp,kStart,kFinish,kCancel,kAgain,kCall,kVote})p.Frame();
            // A note file goes in parts, a few a second (each part is one action of at most 4 kB).
            if(kUpload.Count>0&&Time.unscaledTime>=kUploadAt){kUploadAt=Time.unscaledTime+.12f;Karaoke.Send(kUpload.Dequeue());}
        }
        void KaraokeAdd()
        {
            string link=(kLinkTyped??"").Trim();if(link.Length==0){Hint=L.T("Вставьте ссылку на видео (Ctrl+V в поле)");return;}
            Karaoke.Send(new JObject{{"op","song_add"},{"link",link},{"title",(kTitleTyped??"").Trim()}});kLinkTyped="";kTitleTyped="";kLink.Set("");kTitle.Set("");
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
            var keep=text.Replace("\r","").Split('\n').Where(l=>{var t=l.TrimStart();if(t.Length==0)return false;if(t[0]!='#')return true;var key=t.Split(':')[0].ToUpperInvariant();return key=="#TITLE"||key=="#ARTIST"||key=="#BPM"||key=="#GAP"||key=="#RELATIVE";});
            string body=string.Join("\n",keep);if(body.Length>40000){Hint=L.T("Файл нот слишком длинный");return;}
            const int part=1400;int parts=Mathf.Max(1,(body.Length+part-1)/part);if(parts>40){Hint=L.T("Файл нот слишком длинный");return;}
            kUpload.Clear();for(int i=0;i<parts;i++)kUpload.Enqueue(new JObject{{"op","song_notes"},{"song",kPicked},{"part",i},{"parts",parts},{"text",body.Substring(i*part,Math.Min(part,body.Length-i*part))}});
            Hint=L.T("Ноты отправляются: ")+parts+L.T(" ч.");
        }
        static string Clock(double seconds)=>seconds<=0?"0:00":((int)seconds/60)+":"+((int)seconds%60).ToString("00");
        static KRows.Act KAct(string label,UnityEngine.Events.UnityAction action,float width=KUi.RowW,DeskPlate.Kind look=DeskPlate.Kind.Plain)=>new KRows.Act{Label=label,Do=action,Width=width,Look=look};
        void RefreshKaraoke(bool force)
        {
            var k=Karaoke.State;
            if(k==null){DeskKit.Say(kSongsCaption,L.T("Этот сервер ещё не умеет караоке"));kSongs.Set(new List<KRows.Item>());kAsks.Set(new List<KRows.Item>());return;}
            KaraokeFiles();
            var songs=(k["songs"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            if(kPicked>0&&songs.All(s=>(int?)s["id"]!=kPicked))kPicked=0;if(kPicked==0&&songs.Count>0)kPicked=(int)songs[0]["id"];
            DeskKit.Say(kSongsCaption,L.T("ПЕСНИ ВЕЧЕРА · ")+songs.Count+L.T(" из 16 · строка — выбрать"));
            var rows=new List<KRows.Item>();int number=0;
            foreach(var s in songs)
            {
                int id=(int)s["id"];number++;var n=s["notes"] as JObject;string state=(string)s["state"];
                var badges=new List<(string,Color)>{(string)s["source"]=="vk"?("VK",KUi.Vk):("YouTube",KUi.YouTube)};
                badges.Add(state=="preparing"?(L.T("готовится"),KUi.Wait):state=="error"?(L.T("ошибка видео"),KUi.Bad):state=="gone"?(L.T("нет в очереди"),KUi.Bad):(Clock((double?)s["duration"]??0),KUi.Muted));
                badges.Add(n!=null?(L.T("ноты · ")+(int?)n["lines"]+L.T(" стр."),KUi.Ready):s["uploading"]!=null&&s["uploading"].Type==JTokenType.Integer?(L.T("ноты…"),KUi.Wait):!string.IsNullOrEmpty((string)s["notes_error"])?(L.T("ноты: ошибка"),KUi.Bad):(L.T("без нот"),KUi.Muted));
                rows.Add(new KRows.Item{Key="song"+id,Lead=number+".",Text=Karaoke.Title(s),Badges=badges.ToArray(),Selected=id==kPicked,Select=()=>{kPicked=id;Refresh(true);},
                    Acts=new[]{KAct(Sure("ksong"+id,L.T("Убрать")),()=>Confirmed("ksong"+id,L.T("убрать песню из списка"),()=>Karaoke.Send(new JObject{{"op","song_remove"},{"song",id}})),KUi.RowW,DeskPlate.Kind.Danger)}});
            }
            kSongs.Set(rows);
            var picked=songs.FirstOrDefault(s=>(int?)s["id"]==kPicked);
            DeskKit.Say(kNotesCaption,picked==null?L.T("НОТЫ · сначала выберите песню"):L.T("НОТЫ ДЛЯ: ")+(songs.IndexOf(picked)+1)+". "+Karaoke.Title(picked));
            string file=kFiles.Length==0?L.T("файлов нет"):kFiles[((kFile%kFiles.Length)+kFiles.Length)%kFiles.Length];
            DeskKit.Say(kFileLine,file+(kUpload.Count>0?L.T(" · отправка…"):""));DeskKit.Tint(kFileLine,kFiles.Length==0?DeskKit.Dim:DeskKit.Ink);
            kFileSend.Plate.Enabled=()=>kFiles.Length>0&&kPicked>0;kFilePrev.Plate.Enabled=kFileNext.Plate.Enabled=()=>kFiles.Length>1;
            kFileClear.Show(picked?["notes"] is JObject);
            int offset=(int?)picked?["offset_ms"]??0;DeskKit.Say(kOffset,(offset>0?"+":"")+offset+L.T(" мс"));kOffDown.Show(picked!=null);kOffUp.Show(picked!=null);
            // The queue: let on (or not), up, to the stage.
            var asks=(k["asks"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            DeskKit.Say(kAsksCaption,L.T("ОЧЕРЕДЬ · ")+asks.Count);
            var arows=new List<KRows.Item>();int place=0;
            foreach(var a in asks)
            {
                int actor=(int)a["actor"];bool ok=(bool?)a["ok"]==true;int at=place++;var song=Karaoke.Song((int?)a["song"]??0);
                var acts=new List<KRows.Act>();
                if(!ok){acts.Add(KAct(L.T("Пустить"),()=>Karaoke.Send(new JObject{{"op","admit"},{"actor",actor},{"yes",true}})));acts.Add(KAct(L.T("Нет"),()=>Karaoke.Send(new JObject{{"op","admit"},{"actor",actor},{"yes",false}}),KUi.RowW,DeskPlate.Kind.Danger));}
                else acts.Add(KAct(L.T("На сцену"),()=>Karaoke.Send(new JObject{{"op","call"},{"actor",actor}}),KUi.RowW,DeskPlate.Kind.Primary));
                if(at>0)acts.Add(KAct("↑",()=>Karaoke.Send(new JObject{{"op","move"},{"actor",actor},{"to",at-1}}),KUi.GlyphW));
                arows.Add(new KRows.Item{Key="ask"+actor,Lead=(at+1)+".",Text=(string)a["name"]+" — "+Karaoke.Title(song),Badges=new[]{ok?(L.T("пущен"),KUi.Ready):(L.T("ждёт"),KUi.Wait)},Acts=acts.ToArray()});
            }
            kAsks.Set(arows);
            // The song on: who, what, how far, the score.
            var run=Karaoke.Run;string phase=Karaoke.Phase;float c=KCardTop;
            if(run==null)
            {
                kNowBadge.Hide();DeskKit.Say(kNowLine,L.T("На сцене никого"));DeskKit.Tint(kNowLine,DeskKit.Ink);
                DeskKit.Say(kNowMore,asks.Any(a=>(bool?)a["ok"]==true)?L.T("«На сцену» — первого пущенного из очереди"):L.T("Пустите кого-нибудь из очереди"));DeskKit.Tint(kNowMore,DeskKit.Dim);
                DeskKit.Say(kNowScore,"");DeskKit.Say(kNowScoreSays,"");DeskKit.Say(kNowTime,"");
            }
            else
            {
                var song=Karaoke.RunSong;
                kNowBadge.Set(phase=="called"?L.T("идёт к микрофону"):phase=="singing"?L.T("поёт"):phase=="voting"?L.T("голосование"):L.T("итог"),phase=="called"?KUi.Wait:phase=="singing"?KUi.Ready:phase=="voting"?KUi.Vk:KUi.Gold,KRight+12+Mathf.Ceil(kNowCaption.GetPreferredValues(kNowCaption.text).x),c+10);
                DeskKit.Say(kNowLine,(string)run["name"]);DeskKit.Tint(kNowLine,DeskKit.Gold);DeskKit.Say(kNowMore,"«"+Karaoke.Title(song)+"»");DeskKit.Tint(kNowMore,DeskKit.Ink);
                double t=Karaoke.VideoTime,length=(double?)song?["duration"]??0;
                DeskKit.Say(kNowTime,phase=="singing"&&!double.IsNaN(t)?Clock(t)+(length>0?" / "+Clock(length)+L.T(" · ещё ")+Clock(Math.Max(0,length-t)):""):length>0?Clock(length):"");
                var r=run["result"] as JObject;
                if(phase=="result"&&r!=null){DeskKit.Say(kNowScore,((int?)r["total"]??0).ToString());DeskKit.Say(kNowScoreSays,L.T("итог · +")+(int?)r["points"]+L.T(" очков"));}
                else if(phase=="voting"){DeskKit.Say(kNowScore,((int?)run["votes"]??0).ToString());DeskKit.Say(kNowScoreSays,L.T("голосов"));}
                else if(song?["notes"] is JObject&&phase=="singing"){var kn=Karaoke.Notes;double kt=Karaoke.VideoTime;int kl=kn!=null&&!double.IsNaN(kt)?kn.LineAt(kn.BeatAt(kt)):-1;DeskKit.Say(kNowScore,((int?)run["pitch"]??0).ToString());DeskKit.Say(kNowScoreSays,kn!=null&&kl>=0?L.T("строка ")+(kl+1)+L.T(" из ")+kn.Lines.Length:L.T("по нотам · строк ")+(int?)run["lines"]);}
                else{DeskKit.Say(kNowScore,"");DeskKit.Say(kNowScoreSays,phase=="called"?L.T("«Старт песни» включит видео"):"");}
            }
            kCall.Show(phase!="singing"&&phase!="voting"&&asks.Any(a=>(bool?)a["ok"]==true));kStart.Show(phase=="called");kFinish.Show(phase=="singing");kAgain.Show(phase=="result"||phase=="called");kCancel.Show(run!=null&&phase!="result");
            kCancel.Say(Sure("kcancel",L.T("Снять")));
            // The card's actions, left to right: the primary first; laid again only when the set shown changed.
            string shown=string.Join(",",new[]{kCall,kStart,kFinish,kAgain,kCancel}.Select(p=>p.Shown?"1":"0"));
            if(shown!=kActsLaid){kActsLaid=shown;float x=KRight+8;foreach(var p in new[]{kCall,kStart,kFinish,kAgain,kCancel})if(p.Shown)x+=p.At(x,c+KCardH-13)+4;}
            bool vote=(bool?)k["vote"]??true;kVote.Chip(vote?L.T("да"):L.T("нет"),vote);
            var results=(k["results"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            DeskKit.Say(kResultsCaption,L.T("ИТОГИ")+(results.Count>0?" · "+results.Count:""));
            var res=new List<KRows.Item>();
            foreach(var r in results)
            {
                var pitch=r["pitch"];int votes=(int?)r["votes"]??0;var badges=new List<(string,Color)>();
                if(votes>0)badges.Add((Karaoke.Stars((int?)r["stars"]??0)+"★ ×"+votes,KUi.Gold));
                if(pitch!=null&&pitch.Type==JTokenType.Integer)badges.Add((L.T("ноты ")+(int)pitch,KUi.Vk));
                badges.Add(("+"+(int?)r["points"],KUi.Ready));
                res.Add(new KRows.Item{Key="res"+(int?)r["n"],Lead=((int?)r["total"]??0).ToString(),Text=(string)r["name"]+" — «"+(string)r["title"]+"»",Badges=badges.ToArray()});
            }
            kResults.Set(res);
            // A message on the desk's bottom line stays a few seconds, then the line goes back to the desk's own hint.
            if(Hint!=kHintSeen){kHintSeen=Hint;kHintUntil=Time.unscaledTime+6;}else if(Hint.Length>0&&kUpload.Count==0&&Time.unscaledTime>kHintUntil)Hint="";
        }
    }
}
