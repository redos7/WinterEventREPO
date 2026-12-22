using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    /// (2.30) The event server's join window. A server holds one hall: «Сервер событий» connects and walks into the first
    /// open room by itself (NativeCabaretClient.PickRoom); there is no room list. While it works the window says where it is
    /// (connecting, entering the hall) and offers Cancel; when it cannot get in it says why (no answer, no places, refused)
    /// and offers Retry. Built like the password window (RoomPassword.cs): the game's own pop-up with DeskKit text and buttons,
    /// the title in the estate's painted lettering, the join button's snowflake turning while it waits.
    internal sealed class CabaretJoinOverlay:MonoBehaviour
    {
        internal static CabaretJoinOverlay Shown;
        internal static bool IsOpen=>Shown&&Shown.isActiveAndEnabled;
        /// "connecting", "joining" or "error"; "" while no window is up (the stand probe reads it).
        internal static string Phase=>IsOpen?Shown.phase:"";
        internal static string Headline=>IsOpen&&Shown.head?Shown.head.text:"";
        /// A pop-up keeps playing its exit for a moment after it is closed; the next one (the password window, this one again)
        /// waits for it, the same rule as RoomPasswordPrompt.Settled.
        static int alive;static float goneAt=-10,closedAt=-10;
        internal static bool Settled=>alive==0&&Time.unscaledTime-goneAt>.35f||Time.unscaledTime-closedAt>2.5f;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        const float W=460,H=196;
        static readonly Color Amber=new Color32(250,173,78,255);
        MenuPagePopUp popup;MenuPage page;DeskKit kit;RectTransform layer;TextMeshProUGUI head,detail;RawImage flake;Texture2D flakeArt;
        MenuButton back,retry;Action cancel,again;string phase="";bool done;float opened,spin;

        /// Opens the window on «connecting». cancel runs when the player backs out (Cancel, Esc, the game's own back).
        internal static void Open(string server,string address,Action cancel)
        {
            if(Shown)Shown.Close();
            using(LoadTrace.Mark("window popup"))MenuManager.instance.PagePopUp(L.T("Сервер событий"),Color.white,"",L.T("Отмена"),false);
            var popup=MenuPagePopUp.instance;var o=popup.gameObject.AddComponent<CabaretJoinOverlay>();Shown=o;alive++;
            o.popup=popup;o.cancel=cancel;using(LoadTrace.Mark("window arrange"))o.Arrange();o.Connecting(server,address);
        }
        void Arrange()
        {
            page=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(page);
            kit=new DeskKit(page,popup.okButton,popup.bodyTextMesh.font);
            popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var panel=popup.transform.Find("Panel") as RectTransform;
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            var header=page.menuHeader;header.transform.localScale=Vector3.zero;
            layer=new GameObject("Event server join",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=new Vector2(.5f,.5f);layer.pivot=new Vector2(0,1);layer.sizeDelta=new Vector2(W,H);layer.anchoredPosition=new Vector2(-W/2,H/2);
            // The title as the join button is lettered (painted script); the game's header face if that cannot be made.
            var title=kit.Text("Join title",layer,18,22,W-36,26,25,new Color(.96f,.90f,.76f,1));title.text=L.T("Сервер событий");
            if(!FestiveLettering.Restyle(title,Treatment.Painted,FestiveLettering.Seed("join window"),false)){title.font=header.font;title.color=Color.white;title.text=title.text.ToUpperInvariant();}
            flake=DeskKit.Node("Join snowflake",layer,18,56,22,22).gameObject.AddComponent<RawImage>();flake.raycastTarget=false;flake.color=Amber;
            flake.rectTransform.pivot=new Vector2(.5f,.5f);flake.rectTransform.anchoredPosition=new Vector2(29,-67);
            try
            {
                using var file=typeof(CabaretJoinOverlay).Assembly.GetManifestResourceStream("JoinArt.Snowflake.png")??throw new FileNotFoundException("Snowflake.png");
                using var reader=new BinaryReader(file);
                flakeArt=new Texture2D(2,2,TextureFormat.RGBA32,false){name="Join window snowflake",wrapMode=TextureWrapMode.Clamp};
                if(ImageConversion.LoadImage(flakeArt,reader.ReadBytes((int)file.Length),true))flake.texture=flakeArt;else flake.enabled=false;
            }
            catch(Exception e){flake.enabled=false;Debug.LogWarning("[Starlight Cabaret] join window snowflake: "+e.GetType().Name);}
            head=kit.Text("Join headline",layer,48,67,W-64,22,19f,DeskKit.Ink);
            detail=kit.Text("Join detail",layer,18,112,W-36,48,14.5f,DeskKit.Dim,TextAlignmentOptions.TopLeft);
            detail.textWrappingMode=TextWrappingModes.Normal;detail.verticalAlignment=VerticalAlignmentOptions.Top;
            back=popup.okButton;back.transform.SetParent(layer,false);back.maxWidth=float.PositiveInfinity;back.transform.localScale=Vector3.one*.66f;kit.Place(back,16,H-22);
            DeskKit.Rebind(back,Back);
            retry=kit.Button(layer,L.T("Повторить"),Retry,.66f);DeskKit.Show(retry,false);
            page.WireVerticalNavigation();var box=page.GetComponentInChildren<MenuSelectionBox>(true);if(box)box.transform.SetAsLastSibling();
            opened=Time.unscaledTime;
            var pad=PadPage.On(popup);pad.Start=()=>back.transform;pad.Back=()=>{Back();return true;};
        }
        void Connecting(string server,string address)
        {
            phase="connecting";DeskKit.Say(head,L.F("Подключаемся к {0}…",server));DeskKit.Tint(head,DeskKit.Ink);DeskKit.Say(detail,address);DeskKit.Tint(detail,DeskKit.Dim);
        }
        /// The server has answered: on the way into its hall.
        internal static void Joining(){if(!IsOpen||Shown.phase=="error")return;var o=Shown;o.phase="joining";DeskKit.Say(o.head,L.T("Входим в зал…"));}
        /// Could not get in. retry: try again from the start; back: leave it (the menu is already free).
        internal static void Error(string headline,string why,Action retry,Action back)
        {
            if(!IsOpen)return;var o=Shown;o.phase="error";o.again=retry;o.cancel=back;
            DeskKit.Say(o.head,headline);DeskKit.Tint(o.head,DeskKit.Hot);DeskKit.Say(o.detail,why);DeskKit.Tint(o.detail,DeskKit.Ink);
            if(o.flake){o.flake.color=DeskKit.Hot;o.flake.rectTransform.localRotation=Quaternion.identity;}
            DeskKit.Relabel(o.back,L.T("Назад"));o.kit.Place(o.back,16,H-22);
            DeskKit.Show(o.retry,true);float rw=CabaretPauseMenu.Fit(o.retry,o.kit.Type)*.66f;o.kit.Place(o.retry,W-16-rw,H-22);
            o.page.WireVerticalNavigation();PadMenu.Want(()=>o.retry.transform);
        }
        void Back(){var c=cancel;Finish();c?.Invoke();}
        void Retry(){var a=again;Finish();a?.Invoke();}
        /// Closes the window without a callback (in the room, or another window takes over).
        internal static void CloseIfOpen(){if(Shown)Shown.Close();}
        void Close(){cancel=null;again=null;Finish();}
        void Finish()
        {
            if(done)return;done=true;closedAt=Time.unscaledTime;cancel=null;again=null;
            if(popup)popup.ButtonEvent();
            if(Shown==this)Shown=null;
        }
        void Update()
        {
            if(!popup||done)return;
            if(flake&&phase!="error"){spin=Mathf.Repeat(spin-175f*Time.unscaledDeltaTime,360f);flake.rectTransform.localRotation=Quaternion.Euler(0,0,spin);}
            if(Current(MenuManager.instance)!=page&&MenuPagePopUp.instance!=popup)return;
            if(Time.unscaledTime-opened<.2f)return;
            var keys=UnityEngine.InputSystem.Keyboard.current;
            bool esc=Input.GetKeyDown(KeyCode.Escape)||keys!=null&&keys.escapeKey.wasPressedThisFrame;
            bool ret=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||keys!=null&&(keys.enterKey.wasPressedThisFrame||keys.numpadEnterKey.wasPressedThisFrame);
            if(esc)Back();else if(ret&&phase=="error")Retry();
        }
        // Closed by anything else (the game's own back, a scene change): the same as Cancel.
        void OnDestroy()
        {
            alive=Mathf.Max(0,alive-1);goneAt=Time.unscaledTime;if(flakeArt)Destroy(flakeArt);
            if(!done){done=true;var c=cancel;cancel=null;again=null;if(Shown==this)Shown=null;c?.Invoke();}else if(Shown==this)Shown=null;
        }
    }
}
