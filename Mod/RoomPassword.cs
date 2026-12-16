using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    /// Room passwords (server 2.29+ adapter): the server refuses JoinGame with one of three codes and a bilingual text; the
    /// client asks the player in a window built like the host's desk (the stock pop-up + DeskKit: the game's buttons, font,
    /// pointer and gamepad focus, DeskField for typing). A password is sent only in JoinGame's player properties under
    /// "native_password" (the server strips it before anyone else sees the player), and only for a room that asked.
    internal static class RoomPasswords
    {
        internal const short Required=32601,Wrong=32602,Throttled=32603;
        internal const string Key="native_password";
        internal static bool IsRefusal(short code)=>code>=Required&&code<=Throttled;
        static ConfigFile cfg;const string Section="Room passwords";
        internal static void Init(ConfigFile file)=>cfg=file;
        // One cfg key per server + room (a digest: room names may hold characters BepInEx keys may not).
        static ConfigDefinition Definition(string server,string room)
        {
            using(var sha=SHA256.Create())
            {
                var hash=sha.ComputeHash(Encoding.UTF8.GetBytes((server??"")+"\n"+(room??"")));
                return new ConfigDefinition(Section,"Room "+BitConverter.ToString(hash,0,8).Replace("-","").ToLowerInvariant());
            }
        }
        static ConfigEntry<string> Entry(string server,string room)=>cfg.Bind(Definition(server,room),"",new ConfigDescription(
            "Saved password for room «"+room+"» on "+server+". PLAIN TEXT: anyone who can read this file can read it. Delete the line to forget it."));
        internal static string Recall(string server,string room)
        {
            if(cfg==null)return null;var e=Entry(server,room);
            if(string.IsNullOrEmpty(e.Value)){cfg.Remove(e.Definition);cfg.Save();return null;}
            return e.Value;
        }
        internal static void Remember(string server,string room,string password){if(cfg==null)return;Entry(server,room).Value=password;cfg.Save();}
        internal static void Forget(string server,string room){if(cfg==null)return;if(cfg.Remove(Definition(server,room)))cfg.Save();}
        /// What the window says for a refusal (the server's own text is bilingual; the window speaks the game's language).
        internal static string Reason(short code,string message)
        {
            if(code==Wrong)return RoomPasswordPrompt.T("Неверный пароль. Попробуйте ещё раз.","Wrong password. Try again.");
            if(code==Throttled)
            {
                var m=Regex.Match(message??"",@"(\d+) s");string s=m.Success?m.Groups[1].Value:"…";
                return RoomPasswordPrompt.T("Слишком много попыток. Подождите "+s+" с и попробуйте снова.","Too many attempts. Wait "+s+" s and try again.");
            }
            return RoomPasswordPrompt.T("Эта комната закрыта паролем.","This room is password protected.");
        }
    }

    /// The password window. Enter = enter the room, Esc or «Назад» = back to the menu. Masked, with a show toggle and an
    /// opt-in «remember» (kept in the plugin's cfg, plain text: the window says so).
    internal sealed class RoomPasswordPrompt:MonoBehaviour
    {
        static bool? russian;
        /// The game's own language (Unity Localization's selected locale), else the system's.
        internal static bool Russian
        {
            get
            {
                if(russian.HasValue)return russian.Value;
                try
                {
                    var settings=Type.GetType("UnityEngine.Localization.Settings.LocalizationSettings, Unity.Localization");
                    var locale=settings?.GetProperty("SelectedLocale")?.GetValue(null);
                    var id=locale?.GetType().GetProperty("Identifier")?.GetValue(locale);
                    var code=id?.GetType().GetProperty("Code")?.GetValue(id) as string;
                    if(!string.IsNullOrEmpty(code))return (russian=code.StartsWith("ru")||code.StartsWith("uk")||code.StartsWith("be")).Value;
                }
                catch(Exception){}
                var l=Application.systemLanguage;return (russian=l==SystemLanguage.Russian||l==SystemLanguage.Ukrainian||l==SystemLanguage.Belarusian).Value;
            }
        }
        internal static string T(string ru,string en)=>Russian?ru:en;
        internal static RoomPasswordPrompt Shown;
        /// Windows not yet destroyed. A closing pop-up keeps playing its exit for a moment and then gives the menu back to
        /// the page under it; a window opened during that moment loses the keyboard and jumps. A retry waits for it.
        static int alive;static float goneAt=-10,closedAt=-10;
        internal static bool Settled=>alive==0&&Time.unscaledTime-goneAt>.35f||Time.unscaledTime-closedAt>2.5f;
        internal static bool IsOpen=>Shown&&Shown.isActiveAndEnabled;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager,MenuPage> Current=HarmonyLib.AccessTools.FieldRefAccess<MenuManager,MenuPage>("currentMenuPage");
        const float W=460,H=214;
        MenuPagePopUp popup;MenuPage page;DeskKit kit;RectTransform layer;DeskField field;MenuButton enter,show,remember,back;TextMeshProUGUI reason;
        Action<string,bool> submit;Action cancel;bool keep,done;float opened;

        internal static void Open(string room,string server,string why,bool bad,string prefill,bool keep,Action<string,bool> submit,Action cancel)
        {
            if(Shown)Shown.Finish(null);
            MenuManager.instance.PagePopUp(T("Пароль комнаты","Room password"),Color.white,"",T("Назад","Back"),false);
            var popup=MenuPagePopUp.instance;var p=popup.gameObject.AddComponent<RoomPasswordPrompt>();Shown=p;
            p.popup=popup;p.submit=submit;p.cancel=cancel;p.keep=keep;alive++;p.Arrange(room,server,why,bad,prefill);
        }
        void Arrange(string room,string server,string why,bool bad,string prefill)
        {
            page=popup.GetComponent<MenuPage>();CabaretMenuPointer.OwnPage(page);
            kit=new DeskKit(page,popup.okButton,popup.bodyTextMesh.font);
            popup.bodyTextMesh.text="";popup.bodyTextMesh.raycastTarget=false;
            var panel=popup.transform.Find("Panel") as RectTransform;
            if(panel){panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,W/panel.localScale.x);panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,H/panel.localScale.y);}
            var header=page.menuHeader;header.transform.localScale=Vector3.zero;
            layer=new GameObject("Room password",typeof(RectTransform)).GetComponent<RectTransform>();layer.SetParent(popup.transform,false);
            layer.anchorMin=layer.anchorMax=new Vector2(.5f,.5f);layer.pivot=new Vector2(0,1);layer.sizeDelta=new Vector2(W,H);layer.anchoredPosition=new Vector2(-W/2,H/2);
            var title=kit.Text("Password title",layer,16,18,W-32,20,20,Color.white);title.font=header.font;title.text=T("ПАРОЛЬ КОМНАТЫ","ROOM PASSWORD");
            kit.Text("Password room",layer,16,46,W-32,15,13,DeskKit.Ink).text="«"+room+"» · "+server;
            reason=kit.Text("Password reason",layer,16,68,W-32,15,12.5f,bad?DeskKit.Hot:DeskKit.Dim);reason.text=why;
            field=new DeskField(kit,layer,"Password field",T("введите пароль","type the password"),16,84,W-32-104,26,128,_=>{});field.Masked=true;field.Set(prefill??"");
            show=kit.Button(layer,T("Показать","Show"),ToggleShow,.56f);kit.Place(show,W-16-96,97);
            remember=kit.Button(layer,Tick(),ToggleKeep,.56f);kit.Place(remember,16,134);
            kit.Text("Password note",layer,16,156,W-32,13,10.5f,DeskKit.Dim).text=T("Сохраняется в конфиге мода открытым текстом. Без галочки не сохраняется.","Kept in the mod's config file as plain text. Not kept unless ticked.");
            back=popup.okButton;back.transform.SetParent(layer,false);back.maxWidth=float.PositiveInfinity;back.transform.localScale=Vector3.one*.66f;kit.Place(back,16,H-22);
            DeskKit.Rebind(back,()=>Finish(null));
            enter=kit.Button(layer,T("Войти","Enter"),Submit,.66f);float ew=CabaretPauseMenu.Fit(enter,kit.Type)*.66f;kit.Place(enter,W-16-ew,H-22);
            page.WireVerticalNavigation();var box=page.GetComponentInChildren<MenuSelectionBox>(true);if(box)box.transform.SetAsLastSibling();
            field.Focus(true);opened=Time.unscaledTime;
        }
        string Tick()=>(keep?"[x] ":"[  ] ")+T("Запомнить","Remember");
        void ToggleKeep(){keep=!keep;DeskKit.Relabel(remember,Tick());}
        void ToggleShow(){field.Masked=!field.Masked;field.Set(field.Value);DeskKit.Relabel(show,field.Masked?T("Показать","Show"):T("Скрыть","Hide"));}
        void Submit()
        {
            if(string.IsNullOrEmpty(field.Value)){DeskKit.Say(reason,T("Введите пароль.","Type the password."));DeskKit.Tint(reason,DeskKit.Hot);field.Focus(true);return;}
            Finish(field.Value);
        }
        /// password null = cancelled. The callbacks run after the pop-up is gone (a new pop-up may follow at once).
        void Finish(string password)
        {
            if(done)return;done=true;closedAt=Time.unscaledTime;if(field!=null&&DeskField.Typing==field)field.Focus(false);
            var s=submit;var c=cancel;bool k=keep;submit=null;cancel=null;
            if(popup)popup.ButtonEvent();
            if(Shown==this)Shown=null;
            if(password!=null)s?.Invoke(password,k);else c?.Invoke();
        }
        void Update()
        {
            if(!popup||done)return;
            // Ours while it is the live pop-up (the main menu finishing its intro behind it must not take the keyboard away).
            if(Current(MenuManager.instance)!=page&&MenuPagePopUp.instance!=popup)return;
            var keys=UnityEngine.InputSystem.Keyboard.current;
            bool esc=Input.GetKeyDown(KeyCode.Escape)||keys!=null&&keys.escapeKey.wasPressedThisFrame;
            bool ret=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||keys!=null&&(keys.enterKey.wasPressedThisFrame||keys.numpadEnterKey.wasPressedThisFrame);
            if(Time.unscaledTime-opened>.2f)
            {
                if(esc){Finish(null);return;}
                if(ret&&(field.Focused||DeskField.ReleasedFrame>=Time.frameCount-1||SemiFunc.NoTextInputsActive())){Submit();return;}
            }
            field.Frame();
        }
        // Closed by anything else (the game's own back, a scene change): the same as «Назад».
        // Only our own field lets go of the keyboard: the next window (a retry) may already be typing when this one is destroyed.
        void OnDestroy(){alive=Mathf.Max(0,alive-1);goneAt=Time.unscaledTime;if(field!=null&&DeskField.Typing==field)field.Focus(false);if(!done){done=true;var c=cancel;cancel=null;if(Shown==this)Shown=null;c?.Invoke();}else if(Shown==this)Shown=null;}
        internal static void CloseIfOpen(){if(Shown){var s=Shown;s.cancel=null;s.Finish(null);}}
    }
}
