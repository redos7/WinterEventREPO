using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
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
        DeskRows kSongs,kAsks,kResults;DeskField kLink,kTitle;MenuButton kAdd,kFilePrev,kFileNext,kFileSend,kFileClear,kStart,kFinish,kCancel,kAgain,kCall,kVote;
        TextMeshProUGUI kSongsCaption,kAsksCaption,kFileLine,kNowLine,kNowMore;DeskFader kDelay,kWeight,kHush;
        string kLinkTyped="",kTitleTyped="";int kPicked,kFile;string[] kFiles=new string[0];float kFilesAt=-10;
        readonly Queue<JObject> kUpload=new Queue<JObject>();float kUploadAt;
        const float KLeft=12,KLeftW=404,KRight=KLeft+KLeftW+12,KRightW=W-12-KRight;
        void BuildKaraoke(RectTransform root)
        {
            kSongsCaption=kit.Text("Karaoke songs caption",root,KLeft+2,Main+7,KLeftW,11,10.5f,DeskKit.Dim);
            kSongs=new DeskRows(kit,root,"Karaoke songs",KLeft,Main+16,KLeftW,6,19,10.5f,.44f){Empty=L.T("Список пуст: вставьте ссылку на караоке-видео YouTube или VK")};
            float y=Main+16+6*19+14;
            kLink=new DeskField(kit,root,"Karaoke link",L.T("ссылка YouTube / VK (Ctrl+V)"),KLeft,y,212,15,300,v=>kLinkTyped=v);
            kTitle=new DeskField(kit,root,"Karaoke title",L.T("название (можно пусто)"),KLeft+218,y,120,15,80,v=>kTitleTyped=v);
            kAdd=kit.Button(root,L.T("Добавить"),KaraokeAdd,.46f);kit.Place(kAdd,KLeft+346,y+7);
            y+=24;DeskKit.Box("Split",root,KLeft,y,KLeftW,1,DeskKit.Line);y+=8;
            kit.Text("Karaoke notes caption",root,KLeft+2,y+4,KLeftW,11,10.5f,DeskKit.Dim).text=L.T("НОТЫ ДЛЯ ВЫБРАННОЙ ПЕСНИ (файл UltraStar .txt из папки ведущего)");
            y+=16;kFileLine=kit.Text("Karaoke file",root,KLeft+2,y+7,200,14,11,DeskKit.Ink);
            kFilePrev=kit.Button(root,"←",()=>{kFile--;Refresh(true);},.44f);kFileNext=kit.Button(root,"→",()=>{kFile++;Refresh(true);},.44f);
            kFileSend=kit.Button(root,L.T("Загрузить"),KaraokeSendNotes,.44f);kFileClear=kit.Button(root,L.T("Убрать ноты"),()=>{if(kPicked>0)Karaoke.Send(new JObject{{"op","song_notes_clear"},{"song",kPicked}});},.44f);
            float bx=KLeft+206;bx+=kit.Place(kFilePrev,bx,y+7)+6;bx+=kit.Place(kFileNext,bx,y+7)+10;bx+=kit.Place(kFileSend,bx,y+7)+10;kit.Place(kFileClear,bx,y+7);
            y+=20;
            kit.Text("Karaoke folder",root,KLeft+2,y+5,KLeftW,10,9.5f,DeskKit.Dim).text=L.T("папка: BepInEx/config/StarlightCabaret/Karaoke · смещение нот: − / + на строке песни");
            // The right: the queue, the song on, the settings, the last results.
            kAsksCaption=kit.Text("Karaoke asks caption",root,KRight+2,Main+7,KRightW,11,10.5f,DeskKit.Dim);
            kAsks=new DeskRows(kit,root,"Karaoke asks",KRight,Main+16,KRightW,5,19,10.5f,.42f){Empty=L.T("Никто не записался (гости: Esc → «Караоке»)")};
            y=Main+16+5*19+10;
            DeskKit.Box("Now panel",root,KRight,y,KRightW,62,DeskKit.Panel);
            kNowLine=kit.Text("Karaoke now",root,KRight+8,y+10,KRightW-16,14,12,DeskKit.Ink);
            kNowMore=kit.Text("Karaoke now more",root,KRight+8,y+25,KRightW-16,12,10.5f,DeskKit.Dim);
            kCall=kit.Button(root,L.T("На сцену"),()=>Karaoke.Send(new JObject{{"op","call"}}),.46f);
            kStart=kit.Button(root,L.T("Старт песни"),()=>Karaoke.Send(new JObject{{"op","start"}}),.46f);
            kFinish=kit.Button(root,L.T("Конец"),()=>Karaoke.Send(new JObject{{"op","finish"}}),.46f);
            kCancel=kit.Button(root,L.T("Снять"),()=>Confirmed("kcancel",L.T("снять певца без оценки"),()=>Karaoke.Send(new JObject{{"op","cancel"}})),.46f);
            kAgain=kit.Button(root,L.T("Ещё раз"),()=>Karaoke.Send(new JObject{{"op","again"}}),.46f);
            bx=KRight+8;foreach(var b in new[]{kCall,kStart,kFinish,kCancel,kAgain})bx+=kit.Place(b,bx,y+47)+8;
            y+=70;
            kDelay=new DeskFader(kit,root,"Karaoke delay",L.T("Экран для зала позже"),KRight,y,KRightW,13,128,40,()=>KSetting("delay_ms",250)/1000f,f=>Karaoke.Send(new JObject{{"op","settings"},{"delay_ms",Mathf.RoundToInt(f*40)*25}}),f=>Mathf.RoundToInt(f*40)*25+L.T(" мс"),null,56);
            y+=17;kWeight=new DeskFader(kit,root,"Karaoke weight",L.T("Доля нот в итоге"),KRight,y,KRightW,13,128,10,()=>KSetting("weight",50)/100f,f=>Karaoke.Send(new JObject{{"op","settings"},{"weight",Mathf.RoundToInt(f*10)*10}}),f=>Mathf.RoundToInt(f*10)*10+" %",null,56);
            y+=17;kHush=new DeskFader(kit,root,"Karaoke hush",L.T("Зал, пока поют"),KRight,y,KRightW-92,13,128,4,()=>KSetting("hush",25)/100f,f=>Karaoke.Send(new JObject{{"op","settings"},{"hush",Mathf.RoundToInt(f*4)*25}}),f=>Mathf.RoundToInt(f*4)*25+" %",null,40);
            kVote=kit.Button(root,L.T("Голосование"),()=>Karaoke.Send(new JObject{{"op","settings"},{"vote",!((bool?)Karaoke.State?["vote"]??true)}}),.42f);kit.Place(kVote,KRight+KRightW-86,y+7);
            y+=20;kResults=new DeskRows(kit,root,"Karaoke results",KRight,y,KRightW,Mathf.Max(1,(int)((Foot-6-y)/16)),16,10f){Empty=L.T("Результатов пока нет")};
        }
        int KSetting(string key,int fallback)=>(int?)Karaoke.State?[key]??fallback;
        void FrameKaraoke()
        {
            kSongs.Frame();kAsks.Frame();kResults.Frame();kLink.Frame();kTitle.Frame();kDelay.Frame();kWeight.Frame();kHush.Frame();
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
        static string Clock(double seconds)=>seconds<=0?"":((int)seconds/60)+":"+((int)seconds%60).ToString("00");
        void RefreshKaraoke(bool force)
        {
            var k=Karaoke.State;
            if(k==null){DeskKit.Say(kSongsCaption,L.T("Этот сервер ещё не умеет караоке"));kSongs.Set(new List<DeskRows.Item>());kAsks.Set(new List<DeskRows.Item>());return;}
            KaraokeFiles();
            var songs=(k["songs"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            if(kPicked>0&&songs.All(s=>(int?)s["id"]!=kPicked))kPicked=0;if(kPicked==0&&songs.Count>0)kPicked=(int)songs[0]["id"];
            DeskKit.Say(kSongsCaption,L.T("ПЕСНИ ВЕЧЕРА · ")+songs.Count+L.T(" из 16 · строка — выбрать"));
            var rows=new List<DeskRows.Item>();int number=0;
            foreach(var s in songs)
            {
                int id=(int)s["id"];number++;var n=s["notes"] as JObject;string state=(string)s["state"];int offset=(int?)s["offset_ms"]??0;
                string tag=((string)s["source"]=="vk"?"VK":"YouTube")+(state=="preparing"?L.T(" · готовится"):state=="error"?L.T(" · ошибка видео"):state=="gone"?L.T(" · нет в очереди экрана"):" · "+Clock((double?)s["duration"]??0));
                string notes=n!=null?L.T(" · ноты: ")+(int?)n["lines"]+L.T(" стр.")+(offset!=0?(offset>0?" +":" ")+offset+L.T(" мс"):""):(s["uploading"]!=null&&s["uploading"].Type==JTokenType.Integer?L.T(" · ноты загружаются…"):!string.IsNullOrEmpty((string)s["notes_error"])?L.T(" · ноты не прочитаны: ")+(string)s["notes_error"]:L.T(" · без нот"));
                rows.Add(new DeskRows.Item{Key="song"+id,Text=number+". "+Karaoke.Title(s)+"  <color=#aab4c4><size=85%>"+tag+notes+"</size></color>",Selected=id==kPicked,Select=()=>{kPicked=id;Refresh(true);},
                    Buttons=new(string,UnityEngine.Events.UnityAction)[]{("−",()=>Karaoke.Send(new JObject{{"op","song_set"},{"song",id},{"offset_ms",offset-50}})),("+",()=>Karaoke.Send(new JObject{{"op","song_set"},{"song",id},{"offset_ms",offset+50}})),("✕",()=>Confirmed("ksong"+id,L.T("убрать песню из списка"),()=>Karaoke.Send(new JObject{{"op","song_remove"},{"song",id}})))}});
            }
            kSongs.Set(rows);
            string file=kFiles.Length==0?L.T("файлов нет"):kFiles[((kFile%kFiles.Length)+kFiles.Length)%kFiles.Length];
            DeskKit.Say(kFileLine,file+(kUpload.Count>0?L.T(" · отправка…"):""));DeskKit.Enable(kFileSend,kFiles.Length>0&&kPicked>0);DeskKit.Enable(kFilePrev,kFiles.Length>1);DeskKit.Enable(kFileNext,kFiles.Length>1);
            var picked=songs.FirstOrDefault(s=>(int?)s["id"]==kPicked);DeskKit.Enable(kFileClear,picked?["notes"] is JObject);
            // The queue: let on (or not), up, to the stage.
            var asks=(k["asks"] as JArray)?.OfType<JObject>().ToList()??new List<JObject>();
            DeskKit.Say(kAsksCaption,L.T("ОЧЕРЕДЬ · ")+asks.Count);
            var arows=new List<DeskRows.Item>();int place=0;
            foreach(var a in asks)
            {
                int actor=(int)a["actor"];bool ok=(bool?)a["ok"]==true;int at=place++;var song=Karaoke.Song((int?)a["song"]??0);
                var buttons=new List<(string,UnityEngine.Events.UnityAction)>();
                if(!ok){buttons.Add((L.T("Пустить"),()=>Karaoke.Send(new JObject{{"op","admit"},{"actor",actor},{"yes",true}})));buttons.Add((L.T("Нет"),()=>Karaoke.Send(new JObject{{"op","admit"},{"actor",actor},{"yes",false}})));}
                else buttons.Add((L.T("На сцену"),()=>Karaoke.Send(new JObject{{"op","call"},{"actor",actor}})));
                if(at>0)buttons.Add(("↑",()=>Karaoke.Send(new JObject{{"op","move"},{"actor",actor},{"to",at-1}})));
                arows.Add(new DeskRows.Item{Key="ask"+actor,Text=(at+1)+". "+(string)a["name"]+" — "+Karaoke.Title(song)+"  <color=#aab4c4><size=85%>"+(ok?L.T("пущен"):L.T("ждёт ответа"))+"</size></color>",Colour=ok?DeskKit.Ink:new Color(1f,.92f,.75f),Buttons=buttons.ToArray()});
            }
            kAsks.Set(arows);
            // The song on.
            var run=Karaoke.Run;string phase=Karaoke.Phase;
            if(run==null){DeskKit.Say(kNowLine,L.T("На сцене никого"));DeskKit.Say(kNowMore,asks.Any(a=>(bool?)a["ok"]==true)?L.T("«На сцену» — первого пущенного из очереди"):L.T("Пустите кого-нибудь из очереди"));}
            else
            {
                var song=Karaoke.RunSong;string name=(string)run["name"];
                DeskKit.Say(kNowLine,"<color=#ffd76a>"+name+"</color> · «"+Karaoke.Title(song)+"» · "+(phase=="called"?L.T("идёт к микрофону"):phase=="singing"?L.T("поёт"):phase=="voting"?L.T("зрители голосуют"):L.T("итог")));
                string more=phase=="singing"&&song?["notes"] is JObject?L.T("ноты: ")+(int?)run["pitch"]+L.T(" очков, строк ")+(int?)run["lines"]:phase=="voting"?L.T("голосов: ")+(int?)run["votes"]:phase=="result"&&run["result"] is JObject r?L.T("итог ")+(int?)r["total"]+L.T(" · зрители ")+Karaoke.Stars((int?)r["stars"]??0)+"★ · +"+(int?)r["points"]+L.T(" очков"):phase=="called"?L.T("«Старт песни» включит видео на экране"):"";
                DeskKit.Say(kNowMore,more);
            }
            DeskKit.Enable(kCall,phase!="singing"&&phase!="voting"&&asks.Any(a=>(bool?)a["ok"]==true));DeskKit.Enable(kStart,phase=="called");DeskKit.Enable(kFinish,phase=="singing");DeskKit.Enable(kCancel,run!=null&&phase!="result");DeskKit.Enable(kAgain,phase=="result"||phase=="called");
            bool vote=(bool?)k["vote"]??true;DeskKit.Relabel(kVote,vote?L.T("Голосование: да"):L.T("Голосование: нет"));DeskKit.Colour(kVote,vote?DeskKit.Gold:DeskKit.Dim);
            var res=new List<DeskRows.Item>();
            foreach(var r in (k["results"] as JArray)?.OfType<JObject>()??Enumerable.Empty<JObject>())
            {
                var pitch=r["pitch"];
                res.Add(new DeskRows.Item{Key="res"+(int?)r["n"],Text=(string)r["name"]+" — «"+(string)r["title"]+"»  <color=#ffd76a>"+(int?)r["total"]+"</color><color=#aab4c4><size=85%>"+((int?)r["votes"]>0?" · "+Karaoke.Stars((int?)r["stars"]??0)+"★×"+(int?)r["votes"]:"")+(pitch!=null&&pitch.Type==JTokenType.Integer?L.T(" · ноты ")+(int)pitch:"")+" · +"+(int?)r["points"]+"</size></color>"});
            }
            kResults.Set(res);
            Hint=kUpload.Count>0?Hint:L.T("Строка песни — выбрать для нот · гости записываются через Esc → «Караоке»");
        }
    }
}
