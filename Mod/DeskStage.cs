using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «Сцена»: what is on the stage screen and what comes next (YouTube links and Plex films in one queue),
        // the film library as posters, and the hall's light
        TextMeshProUGUI nowTitle,nowState,queueCaption,filmCaption,filmPage;DeskFader timeline,volume,brightness;DeskRows queueRows;DeskField filmSearch;
        MenuButton backTen,pause,forwardTen,toTime,next,takeOff,paste,filmPrev,filmNext,auto;readonly List<(MenuButton button,Image back,string id)> scenes=new List<(MenuButton,Image,string)>();
        sealed class Tile{internal RectTransform Rect;internal Image Edge;internal RawImage Poster;internal TextMeshProUGUI Title;internal string Id;internal float Flash;}
        readonly List<Tile> tiles=new List<Tile>();static string filmFilter="";static int filmAt;RectTransform tileArea;
        const float LeftW=338,FilmX=12+LeftW+12,FilmW=W-12-FilmX,TileGap=6;const int TileCols=6,TileRows=2;
        void BuildStage(RectTransform root)
        {
            DeskKit.Box("Now panel",root,12,Main,LeftW,112,DeskKit.Panel);
            kit.Text("Now caption",root,20,Main+9,200,11,10.5f,DeskKit.Dim).text="НА ЭКРАНЕ СЦЕНЫ";
            nowTitle=kit.Text("Now title",root,20,Main+24,LeftW-16,15,15,DeskKit.Ink);nowTitle.fontStyle=FontStyles.Bold;
            nowState=kit.Text("Now state",root,20,Main+39,LeftW-16,11,10.5f,DeskKit.Dim);
            // «Video timeline»: the release probe drags it with the real pointer.
            timeline=new DeskFader(kit,root,"Video timeline","",20,Main+48,LeftW-16,18,0,0,()=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return d>0?(float)(ScreenConsole.Position(p)/d):0;},
                f=>{var p=ScreenConsole.Play;if(p==null)return;double d=(double?)p["duration"]??0;ScreenConsole.SeekTo(f*Math.Max(0,d-1),(int)p["item"]);},
                f=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return p==null?"—":ScreenConsole.Clock(f*d)+" / "+ScreenConsole.Clock(d);},
                f=>{var p=ScreenConsole.Play;double d=(double?)p?["duration"]??0;return p==null?"":"−"+ScreenConsole.Clock(d-f*d);},116);
            timeline.Live=()=>ScreenConsole.CanControl&&ScreenConsole.Play!=null;
            backTen=kit.Button(root,"−10 с",()=>ScreenConsole.Seek(-10),.48f);pause=kit.Button(root,"Пауза",PlayPause,.48f);forwardTen=kit.Button(root,"+10 с",()=>ScreenConsole.Seek(10),.48f);
            toTime=kit.Button(root,"К времени…",ScreenConsole.PromptTime,.48f);next=kit.Button(root,"Следующее",ScreenConsole.Next,.48f);
            takeOff=kit.Button(root,"Снять с экрана",()=>Confirmed("screenoff","снять видео с экрана сцены (оно останется в очереди)",ScreenConsole.Stop),.48f);
            volume=new DeskFader(kit,root,"Hall volume","Звук в зале",20,Main+92,LeftW-16,14,74,20,()=>Volume/100f,f=>SetVolume(f),f=>Mathf.RoundToInt(f*100)+"%",null,40);
            volume.Live=()=>ScreenConsole.CanControl&&NativeCabaretClient.World?["screen"]!=null;
            queueCaption=kit.Text("Queue caption",root,14,Main+124,180,11,10.5f,DeskKit.Dim);
            paste=kit.Button(root,"Вставить ссылку YouTube",ScreenConsole.Paste,.46f);kit.Place(paste,12+LeftW-CabaretPauseMenu.Fit(paste,kit.Type)*.46f-2,Main+124);
            queueRows=new DeskRows(kit,root,"Queue",12,Main+132,LeftW,6,17,11,.44f,78){Changed=Wire};
            // The films: a search typed in place, a page of posters; a press puts the film in the queue.
            filmCaption=kit.Text("Film caption",root,FilmX+2,Main+9,FilmW-4,11,10.5f,DeskKit.Dim);
            filmSearch=new DeskField(kit,root,"Film search","Название фильма…",FilmX,Main+16,180,18,100,s=>{filmFilter=s;filmAt=0;Refresh(true);});filmSearch.Set(filmFilter);
            filmPrev=kit.Button(root,"←",()=>TurnFilms(-1),.5f);filmNext=kit.Button(root,"→",()=>TurnFilms(1),.5f);
            kit.Place(filmPrev,FilmX+190,Main+25);kit.Place(filmNext,FilmX+FilmW-14,Main+25);
            filmPage=kit.Text("Film page",root,FilmX+204,Main+25,FilmW-222,11,10,DeskKit.Dim,TextAlignmentOptions.Center);
            tileArea=DeskKit.Node("Posters",root,FilmX,Main+40,FilmW,TileRows*96);
            float tw=(FilmW-(TileCols-1)*TileGap)/TileCols,ph=tw*1.48f;
            for(int i=0;i<TileCols*TileRows;i++)
            {
                var t=new Tile();t.Rect=DeskKit.Node("Film tile",tileArea,(i%TileCols)*(tw+TileGap),(i/TileCols)*96,tw,92);
                t.Edge=DeskKit.Box("Edge",t.Rect,-1,-1,tw+2,ph+2,new Color(1,1,1,0));
                var p=new GameObject("Film poster",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(t.Rect,false);DeskKit.Put((RectTransform)p.transform,0,0,tw,ph);
                t.Poster=p.GetComponent<RawImage>();t.Poster.raycastTarget=false;t.Poster.color=new Color(.16f,.18f,.22f);
                t.Title=kit.Text("Film title",t.Rect,0,ph+9,tw,16,8.5f,DeskKit.Ink,TextAlignmentOptions.Center);t.Title.textWrappingMode=TextWrappingModes.Normal;t.Title.verticalAlignment=VerticalAlignmentOptions.Top;DeskKit.Put(t.Title.rectTransform,0,ph+2,tw,22);
                tiles.Add(t);
            }
            // The light: the six scenes as one row of tiles, the brightness, the screen's own switch.
            float ly=Main+252;
            DeskKit.Box("Light panel",root,12,ly-12,W-24,26,DeskKit.Panel);
            kit.Text("Light caption",root,20,ly,40,11,10.5f,DeskKit.Dim).text="СВЕТ";
            float x=54;
            for(int i=0;i<HallLightScenes.Ids.Length;i++)
            {
                string id=HallLightScenes.Ids[i];var b=kit.Button(root,HallLightScenes.Names[i],()=>HallLightScenes.Request("scene",id),.46f);
                float bw=CabaretPauseMenu.Fit(b,kit.Type)*.46f;var back=DeskKit.Box("Scene",root,x-4,ly-9,bw+8,18,DeskKit.PanelHi);back.transform.SetSiblingIndex(b.transform.GetSiblingIndex());
                kit.Place(b,x,ly);x+=bw+14;scenes.Add((b,back,id));
            }
            brightness=new DeskFader(kit,root,"Hall brightness","ярко",x+4,ly-6,150,12,34,8,()=>(HallLightScenes.Brightness-20)/80f,f=>HallLightScenes.Request("brightness",20+Mathf.RoundToInt(f*8)*10),f=>(20+Mathf.RoundToInt(f*8)*10)+"%",null,46);
            brightness.Live=()=>HallLightScenes.Supported;
            auto=kit.Button(root,"Авто: вкл",()=>HallLightScenes.Request("screen_auto",!HallLightScenes.ScreenAuto),.46f);kit.Place(auto,x+166,ly);
        }
        void TurnFilms(int step){int pages=FilmPages();if(pages<2)return;filmAt=(filmAt+step+pages)%pages;Refresh(true);}
        static KeyValuePair<string,string>[] Films()
        {
            var films=NativeCabaretClient.World?["screen"]?["films"] as JObject;if(films==null)return new KeyValuePair<string,string>[0];
            return films.Properties().Where(f=>((string)f.Value??"").IndexOf(filmFilter,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(f=>(string)f.Value,StringComparer.CurrentCultureIgnoreCase)
                .Select(f=>new KeyValuePair<string,string>(f.Name,(string)f.Value)).ToArray();
        }
        static int FilmPages()=>Math.Max(1,(Films().Length+TileCols*TileRows-1)/(TileCols*TileRows));
        static string PosterFor(string id)
        {
            string root=(string)NativeCabaretClient.World?["screen"]?["poster_base"];
            if(id==null||id.Length!=14||!id.StartsWith("plex")||!id.Skip(4).All(char.IsDigit)||string.IsNullOrEmpty(root))return null;
            return root+id+"-v1/poster.jpg";
        }
        float filmWheelAt;
        void FrameStage()
        {
            timeline.Frame();volume.Frame();brightness.Frame();filmSearch.Frame();queueRows.Frame();
            Hint="";
            bool overTiles=DeskKit.Over(tileArea);
            if(overTiles&&Time.unscaledTime>=filmWheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){TurnFilms(wheel>0?-1:1);filmWheelAt=Time.unscaledTime+.2f;}
            }
            foreach(var t in tiles)
            {
                bool on=t.Id!=null&&t.Rect.gameObject.activeSelf&&DeskKit.Over(t.Rect);
                DeskKit.Tint(t.Edge,Time.unscaledTime<t.Flash?DeskKit.Go:on?DeskKit.Gold:new Color(1,1,1,0));
                if(on)
                {
                    bool queued=(NativeCabaretClient.World?["screen"]?["queue"] as JArray)?.Any(q=>(string)q["id"]==t.Id)==true;
                    Hint="«"+t.Title.text+"» — "+(queued?"уже в очереди":"нажмите: в очередь");
                    if(DeskKit.Pressed&&ScreenConsole.CanControl&&!queued){kit.Click();ScreenDo(new JObject{{"do","film"},{"id",t.Id}});t.Flash=Time.unscaledTime+.6f;}
                }
            }
            // Letters typed with nothing in focus go to the film search.
            if(DeskField.Typing==null&&SemiFunc.NoTextInputsActive())
            {
                string typed=Input.inputString;
                if(!string.IsNullOrEmpty(typed)&&char.IsLetter(typed[0])){filmSearch.Focus(true);filmSearch.Set(filmSearch.Value+new string(typed.Where(char.IsLetter).ToArray()));filmFilter=filmSearch.Value;filmAt=0;Refresh(true);}
            }
        }
        void RefreshStage(bool force)
        {
            var world=NativeCabaretClient.World;var screen=world?["screen"] as JObject;var play=ScreenConsole.Play;var ready=world?["screen_ready"] as JObject;int shown=(int?)world?["stage_roles"]?["broadcast"]??0;
            bool own=ScreenConsole.CanControl;
            if(screen==null){DeskKit.Say(nowTitle,"Этот сервер ещё не умеет показывать видео");DeskKit.Say(nowState,"");}
            else if(play!=null)
            {
                bool run=(bool?)play["playing"]==true,wait=(bool?)play["waiting"]==true;string t=(string)play["title"];
                DeskKit.Say(nowTitle,string.IsNullOrWhiteSpace(t)?"видео":t);DeskKit.Tint(nowTitle,run?DeskKit.Gold:DeskKit.Ink);
                int n=(int?)ready?["ready"]??0,m=(int?)ready?["players"]??0,failed=(int?)ready?["failed"]??0;
                DeskKit.Say(nowState,(!run?"пауза":wait?(ScreenConsole.Position(play)<.01?"загружается":"ждём загрузку"):"идёт")+" · готово у "+n+" из "+m+(failed>0?" · не грузится у "+failed:""));
            }
            else
            {
                DeskKit.Say(nowTitle,shown>0?"Трансляция оператора":"Экран свободен");DeskKit.Tint(nowTitle,shown>0?DeskKit.Hot:DeskKit.Dim);
                DeskKit.Say(nowState,shown>0?"снимает "+Name(shown)+" — её снимает оператор":ScreenConsole.HasShowable(false)||ScreenConsole.HasShowable(true)?"«Показать» у видео в очереди — или «Следующее»":"добавьте ссылку YouTube или фильм справа");
            }
            bool playing=play!=null&&(bool?)play["playing"]==true;
            DeskKit.Relabel(pause,play==null?"Пуск":playing?"Пауза":"Продолжить");
            DeskKit.Relabel(takeOff,Sure("screenoff","Снять с экрана"));
            foreach(var b in new[]{backTen,pause,forwardTen,toTime,takeOff})DeskKit.Enable(b,own&&play!=null);
            DeskKit.Enable(next,own&&shown==0&&(play!=null||ScreenConsole.HasShowable(false)||ScreenConsole.HasShowable(true)));
            float x=20;foreach(var b in new[]{backTen,pause,forwardTen,toTime,next,takeOff})if(b.gameObject.activeSelf)x+=kit.Place(b,x,Main+77)+12;
            DeskKit.Enable(paste,own&&screen!=null);
            // One queue for both: a source tag tells a link from a film.
            var items=new List<DeskRows.Item>();
            var queue=screen?["queue"] as JArray;int current=(int?)play?["item"]??0;
            if(queue!=null)for(int i=0;i<queue.Count;i++)
            {
                var q=(JObject)queue[i];int item=(int)q["item"];string state=(string)q["state"];bool film=(string)q["source"]=="plex";string title=(string)q["title"];
                if(string.IsNullOrWhiteSpace(title))title=film?((string)screen["films"]?[(string)q["id"]]??"Фильм Plex"):"youtu.be/"+(string)q["id"];
                double duration=(double?)q["duration"]??0;int made=(int?)q["made"]??0;
                string tag=(film?"Plex":"YouTube")+" · "+(state=="error"?"нельзя":state=="preparing"?"узнаю…":film?"поток":made>=100?"готово":made+"%");
                var buttons=new List<(string,UnityAction)>();
                if(own&&state!="error"&&item!=current&&shown==0)buttons.Add(("Показать",()=>ScreenDo(new JObject{{"do","show"},{"item",item}})));
                if(own)buttons.Add(("Убрать",()=>ScreenDo(new JObject{{"do","remove"},{"item",item}})));
                items.Add(new DeskRows.Item{Key=item.ToString(),Text=(item==current?"▶ ":(i+1)+". ")+title+(duration>0?" · "+ScreenConsole.Clock(duration):"")+(state=="error"?" — "+ScreenConsole.Why((string)q["error"]):""),
                    Tag=tag,Colour=item==current?DeskKit.Gold:state=="error"?new Color(1f,.6f,.5f,1):(Color?)null,Buttons=buttons.ToArray(),Poster=film?PosterFor((string)q["id"])??"":null});
            }
            queueRows.Empty=screen!=null&&(bool?)screen["fetcher"]!=true?"Сервер видео не отвечает — ссылки подождут его":"Очередь пуста — ссылка YouTube или постер справа";
            queueRows.Set(items);
            DeskKit.Say(queueCaption,"ОЧЕРЕДЬ · "+(queue?.Count??0));
            var films=Films();int pages=Math.Max(1,(films.Length+TileCols*TileRows-1)/(TileCols*TileRows));filmAt=Mathf.Clamp(filmAt,0,pages-1);
            var all=screen?["films"] as JObject;
            DeskKit.Say(filmCaption,"ФИЛЬМЫ PLEX · "+(all==null||!all.HasValues?"медиатека недоступна":filmFilter.Length>0?films.Length+" из "+all.Count:all.Count+" · по алфавиту"));
            DeskKit.Say(filmPage,films.Length==0?(all!=null&&all.HasValues?"нет такого":""):(filmAt+1)+" / "+pages);
            DeskKit.Enable(filmPrev,pages>1);DeskKit.Enable(filmNext,pages>1);
            for(int i=0;i<tiles.Count;i++)
            {
                var t=tiles[i];int at=filmAt*TileCols*TileRows+i;bool has=at<films.Length;DeskKit.Show(t.Rect,has);if(!has){t.Id=null;continue;}
                var f=films[at];if(t.Id==f.Key)continue;t.Id=f.Key;DeskKit.Say(t.Title,f.Value);
                var old=t.Poster.GetComponent<FilmPoster>();if(old)Destroy(old);t.Poster.texture=null;t.Poster.color=new Color(.16f,.18f,.22f);
                string url=PosterFor(f.Key);if(url!=null)t.Poster.gameObject.AddComponent<FilmPoster>().Load(url);
            }
            bool lights=HallLightScenes.Supported;
            foreach(var (b,back,id) in scenes){DeskKit.Enable(b,lights);DeskKit.Show(back,lights);bool on=id==HallLightScenes.Scene;DeskKit.Colour(b,on?DeskKit.Gold:new Color(.7f,.76f,.82f));DeskKit.Tint(back,on?new Color(1f,.84f,.42f,.22f):DeskKit.PanelHi);}
            DeskKit.Enable(auto,lights);DeskKit.Relabel(auto,"Свет под экран: "+(HallLightScenes.ScreenAuto?"авто":"нет"));
        }
    }
}
