using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    /// (2.31) Esc → «Мои очки» for everybody on a world with the score ledger: my own lines only (the world gives a
    /// guest no one else's page), newest first — when, how many, my points after it, and where they came from.
    internal sealed class MyPointsCard:MonoBehaviour
    {
        const float W=560,H=340,Top=34,Foot=H-30;const int Visible=11;
        MenuPagePopUp popup;MenuPage page;DeskKit kit;RectTransform layer;DeskRows rows;TextMeshProUGUI title,now,note,mine;MenuButton back;float nextRefresh;int version=-1;bool asked;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> CurrentPage=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        static string Me=>NativeCabaretClient.NameFor(Karaoke.Me)??"";
        internal static void Open()
        {
            MenuManager.instance.PagePopUp(L.T("Мои очки"),Color.white,"",L.T("Назад"),false);
            var popup=MenuPagePopUp.instance;var card=popup.gameObject.AddComponent<MyPointsCard>();card.popup=popup;card.Arrange();card.Refresh();
        }
        void Arrange()
        {
            page=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(page);
            kit=new DeskKit(page,popup.okButton,popup.bodyTextMesh.font);popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var panel=popup.transform.Find("Panel") as RectTransform;
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            var header=page.menuHeader;header.transform.localScale=Vector3.zero;
            layer=new GameObject("My points card",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=new Vector2(.5f,.5f);layer.sizeDelta=new Vector2(W,H);layer.pivot=new Vector2(0,1);layer.anchoredPosition=new Vector2(-W/2,H/2);
            DeskKit.Box("Card plate",layer,0,0,W,H,new Color(.07f,.05f,.06f,.96f));DeskKit.Box("Card rule",layer,0,0,W,3,DeskKit.Gold);
            title=kit.Text("Card title",layer,16,19,300,20,21,Color.white);title.font=header.font;title.text=L.T("МОИ ОЧКИ");mine=kit.Text("Card title of mine",layer,316,19,W-332,16,14,DeskKit.Gold,TextAlignmentOptions.Right);
            now=kit.Text("Card now",layer,16,Top+12,W-32,14,12.5f,DeskKit.Ink);
            DeskKit.Box("Card header rule",layer,16,Top,W-32,1,DeskKit.Line);
            DeskKit.Box("Split",layer,16,Top+24,W-32,1,DeskKit.Line);
            var pad=PadPage.On(popup);pad.Start=()=>rows.Area;pad.Turn=by=>rows.Scroll(by*Visible);pad.Back=()=>{popup.ButtonEvent();return true;};
            rows=new DeskRows(kit,layer,"My points",14,Top+30,W-28,Visible,20,12f,.5f,250){Empty=L.T("Пока ни одного начисления — их дают комнаты, находки и караоке")};
            note=kit.Text("Card note",layer,16,Foot-13,W-32,12,10.5f,DeskKit.Dim);
            back=popup.okButton;back.transform.SetParent(layer,false);back.maxWidth=float.PositiveInfinity;back.transform.localScale=Vector3.one*.6f;kit.Place(back,16,Foot+14);
        }
        void Update()
        {
            if(!popup||!MenuManager.instance||CurrentPage(MenuManager.instance)!=page)return;
            rows.Frame();
            string me=Me;
            // An empty list is also at the end. If the first page never arrived,
            // Waiting releases the request after three seconds so we can retry.
            if(me.Length>0&&ScoreLedger.Supported&&(!asked||rows.From+Visible>=rows.Count&&ScoreLedger.MoreOf(me))&&!ScoreLedger.Waiting(me))
            {asked=true;ScoreLedger.Older(me);}
            if(!DeskKit.Held&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.3f;Refresh();}
        }
        void Refresh()
        {
            ScoreLedger.Pull();string me=Me;var own0=Titles.Of(Karaoke.Me);DeskKit.Say(mine,own0?.Text??"");if(own0!=null)DeskKit.Tint(mine,own0.Tint);
            if(!ScoreLedger.Supported){DeskKit.Say(now,L.T("Этот сервер не ведёт историю очков"));rows.Set(new List<DeskRows.Item>());DeskKit.Say(note,"");return;}
            if(version==ScoreLedger.Version)return;version=ScoreLedger.Version;
            var lines=ScoreLedger.Newest(l=>l.Name==me).ToList();
            var items=lines.Select(l=>new DeskRows.Item{Key=l.Seq.ToString(),Text=ScoreLedger.When(l.At)+(ScoreLedger.IsTitle(l)?"":"   "+ScoreLedger.Change(l)+"   "+L.T("стало ")+ScoreLedger.Made(l)),
                Tag=ScoreLedger.Source(l),Colour=ScoreLedger.DeltaColour(l.Delta),Swatch=ScoreLedger.KindColour(l.Kind)}).ToList();
            rows.Set(items);
            var own=(NativeCabaretClient.Quest?["scores"] as Newtonsoft.Json.Linq.JArray)?.FirstOrDefault(e=>(int?)e["actor"]==Karaoke.Me);
            int points=(int?)own?["points"]??(lines.FirstOrDefault(l=>!ScoreLedger.IsCoins(l)).Total);
            DeskKit.Say(now,L.T("Сейчас у вас ")+points+L.T(" очк.")+L.T(" · начислений ")+lines.Count(l=>!ScoreLedger.IsTitle(l)));
            DeskKit.Say(note,ScoreLedger.Waiting(me)?L.T("загружаю старые записи…"):ScoreLedger.MoreOf(me)?L.T("есть старые записи — прокрутите вниз"):L.T("видны только ваши начисления"));
        }
    }
}
