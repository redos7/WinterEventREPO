using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace StarlightCabaret
{
    internal sealed partial class QuestConsole
    {
        // ======== «Сцена», the right half: the films, or what the guests suggest (2.37, ScreenWishes): picture, title, length, who; into the
        // queue, onto the screen, or no. A world without suggestions has the films alone, as before.
        const int WishRows=5;const float WishTop=Main+39,WishHigh=37.5f,WishPicW=61;
        static bool wishesOpen;static int wishFrom;static QuestConsole wishDesk;
        /// The host is looking at them: nothing to be told.
        internal static bool WishesSeen=>wishesOpen&&wishDesk&&Shown==wishDesk&&wishDesk.section==Section.Stage;
        sealed class WishRow{internal RectTransform Rect;internal RawImage Picture;internal TextMeshProUGUI Title,About;internal MenuButton Queue,Show,No;internal int N;internal string Everybody;}
        readonly List<WishRow> wishRows=new List<WishRow>();RectTransform wishArea;MenuButton wishTab,wishTake,wishClear;TextMeshProUGUI wishEmpty,wishMore,wishMark;float wishWheelAt;
        void BuildWishes(RectTransform root)
        {
            wishDesk=this;
            wishTab=kit.Button(root,L.T("Предложения"),()=>{wishesOpen=!wishesOpen;wishFrom=0;Refresh(true);Wire();},.46f);
            wishTake=kit.Button(root,L.T("Принимать: да"),()=>ScreenWishes.Take(!ScreenWishes.Open),.46f);
            wishClear=kit.Button(root,L.T("Убрать все"),()=>Confirmed("wclear",L.T("ответить «не сегодня» на все предложения гостей"),ScreenWishes.Clear),.46f);
            wishArea=DeskKit.Node("Wishes",root,FilmX,WishTop,FilmW,WishRows*WishHigh);
            wishEmpty=kit.Text("Wishes empty",wishArea,8,60,FilmW-16,40,11,DeskKit.Dim,TextAlignmentOptions.Center);wishEmpty.textWrappingMode=TextWrappingModes.Normal;
            wishMore=kit.Text("Wishes more",root,FilmX+FilmW-90,Main+25,88,11,10,DeskKit.Dim,TextAlignmentOptions.Right);
            for(int i=0;i<WishRows;i++)
            {
                var r=new WishRow{Rect=DeskKit.Node("Wish row",wishArea,0,i*WishHigh,FilmW,WishHigh-1.5f)};
                DeskKit.Box("Row shade",r.Rect,0,0,FilmW,WishHigh-1.5f,i%2==0?DeskKit.Panel:new Color(.6f,.72f,.9f,.03f));
                r.Title=kit.Text("Wish title",r.Rect,WishPicW+8,10,FilmW-WishPicW-14,13,11.5f,DeskKit.Ink);r.About=kit.Text("Wish about",r.Rect,WishPicW+8,26,120,11,9.5f,DeskKit.Dim);
                var p=new GameObject("Wish picture",typeof(RectTransform),typeof(RawImage));p.transform.SetParent(r.Rect,false);DeskKit.Put((RectTransform)p.transform,1,1,WishPicW,WishHigh-3.5f);r.Picture=p.GetComponent<RawImage>();r.Picture.raycastTarget=false;
                r.No=kit.Button(r.Rect,L.T("Нет"),()=>ScreenWishes.No(r.N),.44f);r.Show=kit.Button(r.Rect,L.T("На экран"),()=>ScreenWishes.Show(r.N),.44f);r.Queue=kit.Button(r.Rect,L.T("В очередь"),()=>ScreenWishes.Queue(r.N),.44f);
                float x=FilmW-4;foreach(var b in new[]{r.No,r.Show,r.Queue}){x-=CabaretPauseMenu.Fit(b,kit.Type)*.44f;kit.Place(b,x,26);x-=9;}
                DeskKit.Put(r.About.rectTransform,WishPicW+8,26-11/2f-6,x-WishPicW-8,23);wishRows.Add(r);
            }
        }
        /// The films' half is there: not while the suggestions stand in its place.
        bool FilmsShown=>!(wishesOpen&&ScreenWishes.Supported);
        void RefreshWishes()
        {
            bool have=ScreenWishes.Supported,on=!FilmsShown;int count=ScreenWishes.Count;
            DeskKit.Enable(wishTab,have);DeskKit.Show(wishArea,on);DeskKit.Show(wishMore,on);DeskKit.Enable(wishTake,on);
            DeskKit.Show(tileArea,!on);DeskKit.Show(filmSearch.Area,!on);DeskKit.Show(filmPage,!on);
            if(!have)return;
            DeskKit.Relabel(wishTab,on?L.T("← Фильмы"):L.T("Предложения гостей")+(count>0?" · "+count:""));DeskKit.Colour(wishTab,!on&&count>0?DeskKit.Gold:new Color(.7f,.76f,.82f));
            float w=CabaretPauseMenu.Fit(wishTab,kit.Type)*.46f;kit.Place(wishTab,FilmX+FilmW-w-2,Main+9);
            DeskKit.Put(filmCaption.rectTransform,FilmX+2,Main+9-11/2f-6,FilmW-w-14,23);
            if(!on){DeskKit.Enable(wishClear,false);return;}
            var rows=ScreenWishes.Waiting(WishRows);wishFrom=Mathf.Clamp(wishFrom,0,Mathf.Max(0,rows.Count-WishRows));
            DeskKit.Say(filmCaption,L.T("ПРЕДЛОЖЕНИЯ ГОСТЕЙ · ")+rows.Count);
            DeskKit.Relabel(wishTake,ScreenWishes.Open?L.T("Принимать: да"):L.T("Принимать: нет"));DeskKit.Colour(wishTake,ScreenWishes.Open?DeskKit.Ink:DeskKit.Hot);float x=FilmX+2;x+=kit.Place(wishTake,x,Main+25)+14;
            DeskKit.Enable(wishClear,rows.Count>0);DeskKit.Relabel(wishClear,Sure("wclear",L.T("Убрать все")));kit.Place(wishClear,x,Main+25);
            DeskKit.Say(wishMore,rows.Count>WishRows?(wishFrom+1)+"–"+Mathf.Min(rows.Count,wishFrom+WishRows)+L.T(" из ")+rows.Count:"");
            DeskKit.Say(wishEmpty,rows.Count>0?"":ScreenWishes.Open?L.T("Пока ничего не предложили. Гость держит Tab: «Сцена» → «Предложить видео»."):L.T("Предложения закрыты: гости не могут их присылать."));
            bool screen=((int?)NativeCabaretClient.World?["stage_roles"]?["broadcast"]??0)==0,changed=false;
            for(int i=0;i<WishRows;i++)
            {
                var r=wishRows[i];bool has=wishFrom+i<rows.Count;if(r.Rect.gameObject.activeSelf!=has){r.Rect.gameObject.SetActive(has);changed=true;}if(!has){r.N=0;continue;}
                var it=rows[wishFrom+i];r.N=it.N;r.Everybody=it.Everybody;var t=VideoPosters.Or(it.Picture);if(r.Picture.texture!=t)Fill(r.Picture,t);
                DeskKit.Say(r.Title,it.Title);DeskKit.Say(r.About,(it.Duration>0?ScreenConsole.Clock(it.Duration)+" · ":ScreenConsole.SourceTag(it.Source)+" · ")+it.By);
                DeskKit.Enable(r.Show,screen);
            }
            if(changed)Wire();
        }
        /// A picture in a frame of the screen's shape: a narrower or taller one is cut, never pressed.
        internal static void Fill(RawImage image,Texture t)
        {
            image.texture=t;image.color=Color.white;var size=image.rectTransform.rect;float have=(float)t.width/t.height,want=size.width/Mathf.Max(1,size.height);
            image.uvRect=have>want?new Rect((1-want/have)/2,0,want/have,1):new Rect(0,(1-have/want)/2,1,have/want);
        }
        void TurnWishes(int by){int was=wishFrom;wishFrom=Mathf.Clamp(wishFrom+by,0,Mathf.Max(0,ScreenWishes.Count-WishRows));if(was!=wishFrom)Refresh(true);}
        void FrameWishes()
        {
            if(!DeskKit.Over(wishArea))return;
            if(Time.unscaledTime>=wishWheelAt)
            {
                float wheel=Input.mouseScrollDelta.y;var mouse=UnityEngine.InputSystem.Mouse.current;if(Mathf.Abs(wheel)<.01f&&mouse!=null)wheel=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.01f){TurnWishes(wheel>0?-1:1);wishWheelAt=Time.unscaledTime+.1f;}
            }
            var over=wishRows.FirstOrDefault(r=>r.N!=0&&DeskKit.Over(r.Rect));if(over!=null)Hint=L.Open+over.Title.text+L.Close+L.T(" — предложили: ")+over.Everybody;
        }
        /// How many wait, small beside the page's name.
        void MarkWishes()
        {
            int count=ScreenWishes.Count;if(count==0&&!wishMark||!tabX.TryGetValue(Section.Stage,out var at))return;
            if(!wishMark){wishMark=kit.Text("Wishes mark",layer,at.x+at.w+1,11,16,9,9,DeskKit.Gold);wishMark.fontStyle=FontStyles.Bold;}
            DeskKit.Say(wishMark,count>0?count.ToString():"");
        }
    }
}
