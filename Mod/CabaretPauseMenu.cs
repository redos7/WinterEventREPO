using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StarlightCabaret
{
    [HarmonyPatch]
    internal static class CabaretPauseMenu
    {
        static readonly AccessTools.FieldRef<MenuManager, MenuPage> CurrentPage =
            AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");

        internal static bool Active => CabaretLevel.Selected && (CabaretServerJoin.InEventRoom || NativeCabaretClient.Active);

        [HarmonyPatch(typeof(MenuPageEsc), "Start"), HarmonyPostfix]
        static void Configure(MenuPageEsc __instance)
        {
            if (!CabaretLevel.Selected) return;
            var wardrobe = CabaretPlugin.Active?.Wardrobe;
            var buttons = __instance.GetComponentsInChildren<MenuButton>(true);
            if (!Active)
            {
                var resume = buttons.FirstOrDefault(b => Calls(b.GetComponent<Button>().onClick, nameof(MenuPageEsc.ButtonEventContinue)));
                if (wardrobe != null && resume)
                {
                    var entry = UnityEngine.Object.Instantiate(resume, resume.transform.parent, false);
                    SetSkinAction(entry, wardrobe);
                    var resumeRect = (RectTransform)resume.transform;
                    ((RectTransform)entry.transform).anchoredPosition = resumeRect.anchoredPosition;
                    resumeRect.anchoredPosition += Vector2.up * 32f;
                    __instance.GetComponent<MenuPage>().WireVerticalNavigation();
                }
                return;
            }
            var removed = new List<RectTransform>();
            foreach (var button in buttons)
            {
                var click = button.GetComponent<Button>().onClick;
                var confirmation = button.GetComponent<MenuButtonPopUp>();
                if (button == __instance.customizeButton && wardrobe != null)
                    SetSkinAction(button, wardrobe);
                else if (button == __instance.customizeButton ||
                    Calls(click, nameof(MenuPageEsc.ButtonEventSelfDestruct)) ||
                    (confirmation && (Calls(confirmation.option1Event, nameof(MenuPageEsc.ButtonEventSelfDestruct)) ||
                                      Calls(confirmation.option2Event, nameof(MenuPageEsc.ButtonEventSelfDestruct)))))
                {
                    if (button.gameObject.activeSelf) removed.Add((RectTransform)button.transform);
                    foreach (var item in button.GetComponentsInChildren<MenuSelectableElement>(true))
                        item.interactable = false;
                    button.gameObject.SetActive(false);
                }
                else if (Calls(click, nameof(MenuPageEsc.ButtonEventContinue)))
                    SetAction(button, L.T("Игроки"), () => CabaretRoster.Open(__instance));
            }
            if (__instance.customizeHighlightObj) __instance.customizeHighlightObj.gameObject.SetActive(false);
            foreach (var button in buttons.Where(b => b.isActiveAndEnabled))
            {
                var rect = (RectTransform)button.transform;
                float gap = removed.Where(r => r.parent == rect.parent && r.anchoredPosition.y > rect.anchoredPosition.y)
                    .Sum(r => r.rect.height + 2f);
                rect.anchoredPosition += Vector2.up * gap;
            }
            // Stage staff get their desk here: the host's quest control, the operator's desk, the DJ's deck.
            // (The DJ's desk needs no quest: a server with stage roles is enough.)
            string role = NativeCabaretClient.Active && (NativeCabaretClient.QuestDefs != null || StageRoles.Supported) ? (string)StageRoles.Mine?["role"]?["kind"] : null;
            if (role != "dj" && NativeCabaretClient.QuestDefs == null) role = null;
            if (role == "host" || role == "operator" || role == "dj")
            {
                // Its own row in the slot the event menu frees (the stock self-destruct entry),
                // or under the last button when a game update has moved things.
                var shown = buttons.Where(b => b.isActiveAndEnabled).OrderByDescending(b => b.transform.localPosition.y).ToArray();
                if (shown.Length > 0)
                {
                    var entry = UnityEngine.Object.Instantiate(shown[0], shown[0].transform.parent, false);
                    entry.name = "Quest desk";
                    SetAction(entry, role == "host" ? L.T("Ведущий") : role == "dj" ? L.T("Пульт диджея") : L.T("Оператор"), () => { if (role == "dj") DjDesk.Show(false); else QuestConsole.Open(role); });
                    var slot = removed.FirstOrDefault(r => r.parent == entry.transform.parent);
                    if (slot) entry.gameObject.AddComponent<MenuPin>().Follow = slot;
                    else Pin((RectTransform)entry.transform, shown[shown.Length - 1].transform.localPosition + Vector3.down * 32f);
                }
            }
            // 2.31: everybody's «Караоке» (the song list and the queue) on a world with karaoke, under the last button.
            if (Karaoke.Supported)
            {
                var shown = buttons.Where(b => b.isActiveAndEnabled).OrderByDescending(b => b.transform.localPosition.y).ToArray();
                if (shown.Length > 0)
                {
                    var entry = UnityEngine.Object.Instantiate(shown[0], shown[0].transform.parent, false);
                    entry.name = "Karaoke";
                    SetAction(entry, L.T("Караоке"), KaraokeCard.Open);
                    // The slot the event menu freed (the stock self-destruct entry) if the desk has not taken it; else under the
                    // lowest button there is (the stock quit included).
                    var used = entry.transform.parent.GetComponentsInChildren<MenuPin>(true).Select(p => p.Follow).ToList();
                    var slot = removed.FirstOrDefault(r => r.parent == entry.transform.parent && !used.Contains(r));
                    if (slot) entry.gameObject.AddComponent<MenuPin>().Follow = slot;
                    else
                    {
                        float lowest = entry.transform.parent.GetComponentsInChildren<MenuButton>(false).Where(m => m != entry).Min(m => m.transform.localPosition.y);
                        Pin((RectTransform)entry.transform, new Vector3(shown[0].transform.localPosition.x, lowest, 0) + Vector3.down * 32f);
                    }
                }
            }
            __instance.GetComponent<MenuPage>().WireVerticalNavigation();
        }

        static void SetSkinAction(MenuButton button, ChristmasWardrobe wardrobe)
        {
            button.name = "Christmas skins";
            button.colorNormal = Color.gray;
            button.colorHover = Color.white;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.margin = new Vector4(10, label.margin.y, 10, label.margin.w);
            SetAction(button, L.T("Костюмы"), () => CabaretSkinPicker.Open(wardrobe));
        }

        static bool Calls(UnityEventBase events, string method) =>
            events != null && Enumerable.Range(0, events.GetPersistentEventCount())
                .Any(i => events.GetPersistentMethodName(i) == method);

        // A stock button returns to where it was created whenever its text is resized; ours stay where they are put.
        internal static void Pin(RectTransform button, Vector3 local)
        {
            var pin = button.GetComponent<MenuPin>() ?? button.gameObject.AddComponent<MenuPin>();
            pin.Follow = null; pin.Local = local; button.localPosition = local;
        }

        // One type size for every label: the stock button shrinks long text into its original
        // width, which reads as a different kind of button. Returns the width the label takes.
        internal static float Fit(MenuButton button, float fontSize)
        {
            var text = button.GetComponentInChildren<TextMeshProUGUI>(true);
            text.enableAutoSizing = false; text.fontSize = fontSize; text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment = TextAlignmentOptions.Center; text.margin = Vector4.zero;
            var rect = (RectTransform)button.transform; float width = text.GetPreferredValues(text.text).x;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            return width;
        }

        internal static void SetAction(MenuButton button, string label, UnityAction action)
        {
            foreach (var localizer in button.GetComponentsInChildren<LocalizationChangedEvent>(true))
                UnityEngine.Object.DestroyImmediate(localizer);
            button.buttonTextString = label;
            button.GetComponentInChildren<TextMeshProUGUI>(true).text = label;
            var ui = button.GetComponent<Button>();
            ui.onClick = new Button.ButtonClickedEvent();
            ui.onClick.AddListener(action);
            button.ResizeToText();
        }

        [HarmonyPatch(typeof(MenuPageEsc), nameof(MenuPageEsc.PlayerGainSlidersUpdate)), HarmonyPrefix]
        static bool ShowInlineRoster() => !Active;

        [HarmonyPatch(typeof(MenuPageEsc), "Update"), HarmonyPrefix]
        static bool HandlePopupBack()
        {
            var popup = MenuPagePopUp.instance;
            if (!popup) return true;
            // The DJ's desk takes its own Esc (it may stand on a pause page nobody opened); the pause page waits.
            if (popup.GetComponent<DjDesk>()) return false;
            if (!popup.GetComponent<CabaretSkinPicker>() && !popup.GetComponent<CabaretRoster>() && !popup.GetComponent<QuestConsole>()) return true;
            if (CurrentPage(MenuManager.instance) == popup.GetComponent<MenuPage>() && !QuestConsole.Typing && SemiFunc.InputDown(InputKey.Back))
                popup.ButtonEvent();
            return false;
        }

        [HarmonyPatch(typeof(MenuManager), nameof(MenuManager.PageSwap)), HarmonyPrefix]
        static bool AllowPage(MenuPageIndex menuPageIndex) => !Active ||
            (menuPageIndex != MenuPageIndex.Color && menuPageIndex != MenuPageIndex.Cosmetics);

        // Override the rendered appearance after the game's normal network ownership checks.
        [HarmonyPatch(typeof(PlayerCosmetics), "SetupCosmeticsLogic"), HarmonyPrefix]
        static void UseBaseModel(PlayerCosmetics __instance, ref int[] _cosmeticEquipped, out bool __state)
        {
            __state = __instance.previewCosmetics;
            if (!Active) return;
            _cosmeticEquipped = Array.Empty<int>();
            __instance.previewCosmetics = false;
        }

        [HarmonyPatch(typeof(PlayerCosmetics), "SetupCosmeticsLogic"), HarmonyPostfix]
        static void RestorePreview(PlayerCosmetics __instance, bool __state) => __instance.previewCosmetics = __state;

        // The player's own colours on the player's own rigs (2.18.3). Up to 2.17 nobody else saw the colours chosen in the
        // game, so in the event every rig was held at the palette's first colour. Since 2.18 the Event Server keeps
        // them and the others draw this player in them; the rigs of the player's own (the avatar, the Esc menu's picture
        // of it, the portrait an expression shows) were still held at the first colour, and the player saw a colour
        // nobody else did. Where the server keeps colours those rigs wear the chosen ones, as in the stock game.
        internal static bool OwnColours => NativeCabaretClient.Implements("colors");

        [HarmonyPatch(typeof(PlayerCosmetics), "SetupColorsLogic"), HarmonyPrefix]
        static void UseBasePalette(ref int[] _colors)
        {
            if (Active && !OwnColours) _colors = new int[_colors.Length];
        }

        [HarmonyPatch(typeof(PlayerCosmetics), "SetupColorsAllLogic"), HarmonyPrefix]
        static void UseBaseColor(ref int _updatedColor)
        {
            if (Active && !OwnColours) _updatedColor = 0;
        }

        static readonly AccessTools.FieldRef<PlayerCosmetics, int[]> RigColours = AccessTools.FieldRefAccess<PlayerCosmetics, int[]>("colorsEquipped");
        static readonly AccessTools.FieldRef<MetaManager, int[]> ChosenColours = AccessTools.FieldRefAccess<MetaManager, int[]>("colorsEquipped");
        static readonly Action<PlayerCosmetics, int[]> PaintRig = AccessTools.MethodDelegate<Action<PlayerCosmetics, int[]>>(AccessTools.Method(typeof(PlayerCosmetics), "SetupColorsLogic"));
        static float nextPaint; static string painted;
        /// Keeps the player's own rigs in the colours they should wear: whenever the choice changes, the server's word on
        /// colours arrives after a rig was first painted, or a rig is made later. A rig the game has not painted yet
        /// (its first setup is still to come) is left to the game, which paints it through the patches above.
        internal static void KeepOwnColours()
        {
            if (!Active || Time.unscaledTime < nextPaint) return;
            nextPaint = Time.unscaledTime + .25f;
            var meta = MetaManager.instance; if (!meta || meta.colors == null || meta.colors.Count == 0) return;
            bool own = OwnColours; var chosen = own ? ChosenColours(meta) : null; if (own && chosen == null) return;
            int Want(int part) => !own || part >= chosen.Length || chosen[part] < 0 || chosen[part] >= meta.colors.Count ? 0 : chosen[part];
            var rigs = new List<PlayerCosmetics>();
            if (PlayerAvatar.instance && PlayerAvatar.instance.playerCosmetics) rigs.Add(PlayerAvatar.instance.playerCosmetics);
            foreach (var menu in UnityEngine.Object.FindObjectsByType<PlayerAvatarMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (menu && !menu.worldAvatar && !menu.iconMakerAvatar && menu.GetComponentInChildren<PlayerCosmetics>(true) is PlayerCosmetics rig && rig) rigs.Add(rig);
            string said = null;
            foreach (var rig in rigs)
            {
                var has = RigColours(rig); if (has == null || has.Length == 0 || has.All(c => c < 0)) continue;
                bool same = true; for (int i = 0; i < has.Length && same; i++) same = has[i] == Want(i);
                if (same) continue;
                var want = new int[has.Length]; for (int i = 0; i < want.Length; i++) want[i] = Want(i);
                try { PaintRig(rig, want); said = string.Join(",", want); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] own colours could not be put on «" + rig.name + "»: " + e.GetType().Name); }
            }
            if (said != null && said != painted) { painted = said; Debug.Log("[Starlight Cabaret] own rigs wear " + (own ? "the chosen colours " : "the event's base colour ") + said); }
        }
    }

    internal sealed class MenuPin : MonoBehaviour
    {
        internal RectTransform Follow; internal Vector3 Local;
        void LateUpdate()
        {
            var want = Follow ? Follow.localPosition : Local;
            if (transform.localPosition != want) transform.localPosition = want;
        }
    }

    // One player in the list on the Event Server: the stock slider row, driven from the native voice.
    internal sealed class NativeRosterRow : MonoBehaviour
    {
        static readonly AccessTools.FieldRef<MenuSlider, float> Setting = AccessTools.FieldRefAccess<MenuSlider, float>("settingsValue");
        static readonly AccessTools.FieldRef<MenuSlider, int> Value = AccessTools.FieldRefAccess<MenuSlider, int>("currentValue");
        int actor, shown=-1; MenuSlider slider; MenuButton template; TextMeshProUGUI nameText, roleText;
        readonly List<GameObject> tools=new List<GameObject>(); bool hostTools, placed;
        internal void Bind(int who, MenuSlider volume, MenuButton button, TextMeshProUGUI name, TextMeshProUGUI role)
        { actor=who;slider=volume;template=button;nameText=name;roleText=role; }
        static void Host(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        internal static string RoleName(string kind)=>kind=="host"?L.T("Ведущий"):kind=="dj"?"DJ":kind=="operator"?L.T("Оператор"):L.T("Гость");
        void Update()
        {
            if(!slider)return;
            bool me=actor==CabaretNetwork.Actor;
            if(!placed){float gain=me?1:NativeCabaretVoice.LocalGain(actor);Setting(slider)=gain/2;Value(slider)=Mathf.RoundToInt(gain*100);slider.SetBar(Setting(slider));slider.SetBarScaleInstant();shown=Value(slider);placed=true;}
            if(!me&&Value(slider)!=shown){shown=Value(slider);NativeCabaretVoice.SetLocalGain(actor,shown/100f);}
            var voice=NativeCabaretVoice.Current;slider.ExtraBarSet((voice?voice.LevelOf(actor):0)*5f);
            var p=StageRoles.Player(actor);string kind=(string)p?["role"]?["kind"]??"guest";int all=(int?)p?["gain"]??100;
            string name=NativeCabaretClient.NameFor(actor);if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+actor;
            name=name.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
            nameText.text=name;slider.elementName=name; // Keep native accessibility/focus naming, without its cramped visual label.
            roleText.text=RoleName(kind)+(me?L.T(" · вы"):"")+(all<100?"\n"+(all==0?L.T("Заглушён"):L.T("Всем ")+all+"%") : "");
            roleText.color=all<100?new Color(1,.65f,.4f):kind=="host"?new Color(1,.82f,.45f):kind=="dj"?new Color(.4f,.88f,.82f):kind=="operator"?new Color(.57f,.76f,1):new Color(.65f,.69f,.73f);
            bool host=(string)StageRoles.Mine?["role"]?["kind"]=="host"&&!me&&NativeCabaretClient.QuestDefs!=null;
            if(host!=hostTools||(host&&tools.Count==0))
            {
                hostTools=host;foreach(var t in tools)if(t)Destroy(t);tools.Clear();
                if(host&&template){float x=132;
                    foreach(var (text,width,action) in new (string,float,UnityAction)[]{
                        ("−",22,()=>Host(new JObject{{"do","gain"},{"actor",actor},{"gain",Mathf.Max(0,((int?)StageRoles.Player(actor)?["gain"]??100)-20)}})),
                        ("+",22,()=>Host(new JObject{{"do","gain"},{"actor",actor},{"gain",Mathf.Min(100,((int?)StageRoles.Player(actor)?["gain"]??100)+20)}})),
                        (L.T("В зал"),42,()=>Host(new JObject{{"do","home"},{"actor",actor}})),
                        (L.T("Выгнать"),56,()=>Host(new JObject{{"do","remove"},{"actor",actor}}))}){
                        var button=Instantiate(template,transform,false);button.resizeButton=false;CabaretPauseMenu.SetAction(button,text,action);
                        var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.localScale=Vector3.one;rect.sizeDelta=new Vector2(width,22);
                        CabaretPauseMenu.Pin(rect,new Vector3(x+rect.pivot.x*width,(rect.pivot.y-.5f)*22,0));
                        var label=button.GetComponentInChildren<TextMeshProUGUI>(true);label.enableAutoSizing=false;label.fontSize=11;label.margin=Vector4.zero;label.textWrappingMode=TextWrappingModes.NoWrap;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
                        x+=width+4;tools.Add(button.gameObject);
                    }
                }
            }
        }
    }

    internal sealed class CabaretRoster : MonoBehaviourPunCallbacks
    {
        static readonly AccessTools.FieldRef<MenuSliderPlayerMicGain, Player> RowPlayer =
            AccessTools.FieldRefAccess<MenuSliderPlayerMicGain, Player>("playerPhoton");
        readonly Dictionary<int, GameObject> rows = new Dictionary<int, GameObject>();
        MenuPagePopUp popup;
        GameObject sliderPrefab;
        MenuButton next, previous;
        int page;
        Texture2D portraits;
        void OnDestroy(){if(portraits)Destroy(portraits);}
        Texture2D Portraits(){if(portraits)return portraits;using(var stream=typeof(CabaretRoster).Assembly.GetManifestResourceStream("Wardrobe.SkinPortraits.png"))using(var reader=new System.IO.BinaryReader(stream)){portraits=new Texture2D(2,2,TextureFormat.RGB24,false);ImageConversion.LoadImage(portraits,reader.ReadBytes((int)stream.Length),true);portraits.wrapMode=TextureWrapMode.Clamp;}return portraits;}

        internal static void Open(MenuPageEsc menu)
        {
            bool native = NativeCabaretClient.Active;
            MenuManager.instance.PagePopUp(L.T("Игроки"), Color.white, "", L.T("Назад"), false);
            var popup = MenuPagePopUp.instance;
            var roster = popup.gameObject.AddComponent<CabaretRoster>();
            roster.popup = popup;
            roster.sliderPrefab = menu.playerMicrophoneVolumeSliderPrefab;
            roster.next = Instantiate(popup.okButton, popup.okButton.transform.parent, false);
            roster.previous = Instantiate(popup.okButton, popup.okButton.transform.parent, false);
            CabaretPauseMenu.SetAction(roster.previous,L.T("Ранее"),()=>{roster.page=Mathf.Max(0,roster.page-1);roster.Refresh();});
            ((RectTransform)roster.previous.transform).anchoredPosition -= Vector2.right * 140f;
            var rect = (RectTransform)roster.next.transform;
            CabaretPauseMenu.SetAction(roster.next, L.T("Далее"), () => { roster.page++; roster.Refresh(); });
            rect.anchoredPosition += Vector2.right * (((RectTransform)popup.okButton.transform).rect.width + 12f);
            if (native) roster.Arrange();
            roster.Refresh();
        }

        // The pop-up page is laid out for one sentence, and its body holds two rows. A room of sixty needs a list:
        // the header goes up and gets smaller, the buttons go down, and seven rows take the middle of the screen
        // (the same arrangement as the quest console).
        TextMeshProUGUI hostHeading;
        RectTransform list; const float ListRow = 32f; const int ListCapacity = 8;
        void Arrange()
        {
            var area = popup.bodyTextMesh.rectTransform;
            list = new GameObject("Roster list", typeof(RectTransform)).GetComponent<RectTransform>(); list.SetParent(area, false);
            list.anchorMin = list.anchorMax = new Vector2(.5f, 1f); list.pivot = new Vector2(.5f, 1f); list.sizeDelta = new Vector2(620f, ListCapacity * ListRow); list.anchoredPosition = new Vector2(0, 70f);
            foreach(var (text,x,width) in new (string,float,float)[]{(L.T("Игрок"),-268,172),(L.T("Роль"),-91,86),(L.T("Громкость у вас"),0,120),(L.T("Для всех"),132,150)}) {
                var label=RowText(list,popup.bodyTextMesh,"Column "+text,x,width,10);label.text=text;label.color=new Color(.58f,.64f,.7f);
                label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(.5f,1);label.rectTransform.anchoredPosition=new Vector2(x,14);label.rectTransform.sizeDelta=new Vector2(width,20);
                if(text==L.T("Для всех"))hostHeading=label;
            }
            var title = popup.GetComponent<MenuPage>().menuHeader; title.rectTransform.anchoredPosition += Vector2.up * 74f; title.enableAutoSizing = false; title.fontSize *= .62f; title.textWrappingMode = TextWrappingModes.NoWrap;
            popup.okButton.transform.localPosition += Vector3.down * 96f; next.transform.localPosition += Vector3.down * 96f; previous.transform.localPosition += Vector3.down * 96f;
        }

        public override void OnPlayerEnteredRoom(Player player) => Refresh();
        public override void OnPlayerLeftRoom(Player player) => Refresh();

        float nextRefresh;
        void Update(){if(NativeCabaretClient.Active && Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.5f;Refresh();}}

        static TextMeshProUGUI RowText(Transform row,TextMeshProUGUI template,string name,float x,float width,float size)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(row,false);var label=go.GetComponent<TextMeshProUGUI>();label.font=template.font;label.fontSharedMaterial=template.fontSharedMaterial;label.color=template.color;label.richText=false;label.raycastTarget=false;label.margin=Vector4.zero;
            label.enableAutoSizing=false;label.fontSize=size;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;label.alignment=TextAlignmentOptions.MidlineLeft;
            var rect=label.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(0,.5f);rect.sizeDelta=new Vector2(width,ListRow);rect.anchoredPosition=new Vector2(x,0);
            return label;
        }

        void Refresh()
        {
            if (!popup) return;
            var players = CabaretNetwork.Players.OrderBy(p => p.ActorNumber).ToArray();
            bool hosting = (string)StageRoles.Mine?["role"]?["kind"] == "host";
            if(hostHeading)hostHeading.gameObject.SetActive(hosting);
            var body = popup.bodyTextMesh;
            var area = list ? list : body.rectTransform;
            float rowHeight = list ? ListRow : 36f;
            int capacity = list ? ListCapacity : Mathf.Max(1, Mathf.FloorToInt(area.rect.height / rowHeight));
            int pages = Mathf.Max(1, Mathf.CeilToInt((float)players.Length / capacity));
            page = Mathf.Clamp(page,0,pages-1);
            body.text=players.Length==0?L.T("Пока никого нет"):"";
            var backControl = popup.okButton.GetComponent<MenuSelectableElement>();
            var nextControl = next.GetComponent<MenuSelectableElement>();
            nextControl.interactable = page < pages-1;
            previous.gameObject.SetActive(pages>1);previous.GetComponent<MenuSelectableElement>().interactable=page>0;
            next.gameObject.SetActive(pages > 1);
            var backNav = backControl.navigation;
            backNav.selectOnRight = pages > 1 ? nextControl : backControl;
            backNav.selectOnLeft = pages > 1 ? previous.GetComponent<MenuSelectableElement>() : backControl;
            backControl.navigation = backNav;
            var nextNav = nextControl.navigation;
            nextNav.selectOnLeft = backControl;
            var previousControl=previous.GetComponent<MenuSelectableElement>();var previousNav=previousControl.navigation;previousNav.selectOnRight=backControl;previousControl.navigation=previousNav;
            nextControl.navigation = nextNav;
            var header = popup.GetComponent<MenuPage>();
            string caption = NativeCabaretClient.Active ? L.T("Игроки · ") + players.Length : L.T("Игроки");
            header.menuHeader.text = pages == 1 ? caption : $"{caption} ({page + 1}/{pages})";
            var visible = players.Skip(page * capacity).Take(capacity).ToArray();
            foreach (var id in rows.Keys.Where(id => !visible.Any(p => p.ActorNumber == id)).ToArray())
            {
                rows[id].SetActive(false);
                Destroy(rows[id]);
                rows.Remove(id);
            }
            for (int i = 0; i < visible.Length; i++)
            {
                var player = visible[i];
                if (!rows.TryGetValue(player.ActorNumber, out var row))
                {
                    string name = NativeCabaretClient.Active?NativeCabaretClient.NameFor(player.ActorNumber):player.NickName;
                    if(string.IsNullOrWhiteSpace(name))name=string.IsNullOrWhiteSpace(player.NickName)?$"Player {player.ActorNumber}":player.NickName;
                    if (NativeCabaretClient.Active)
                    {
                        // The game's own row: a name, a volume slider and a loudness bar. Here the slider is «тише для
                        // себя» and the bar shows who is speaking; the host gets the controls for everybody beside it.
                        row = new GameObject("Roster row "+player.ActorNumber,typeof(RectTransform));row.transform.SetParent(area,false);
                        ((RectTransform)row.transform).sizeDelta=new Vector2(620,ListRow);
                        var volume=Instantiate(sliderPrefab,row.transform,false);
                        var stock=volume.GetComponent<MenuSliderPlayerMicGain>();if(stock)DestroyImmediate(stock);
                        foreach(var kick in volume.GetComponentsInChildren<MenuButtonKick>(true))kick.gameObject.SetActive(false);
                        var slider=volume.GetComponent<MenuSlider>();var vr=(RectTransform)volume.transform;
                        vr.anchorMin=vr.anchorMax=new Vector2(.5f,.5f);vr.localScale=Vector3.one*.8f;
                        // Align the real native volume bar after its name slot; names and roles have their own stable columns.
                        var corners=new Vector3[4];slider.elementNameText.rectTransform.GetWorldCorners(corners);
                        float nameRight=volume.transform.InverseTransformPoint(corners[2]).x;
                        float nameCenterY=volume.transform.InverseTransformPoint((corners[0]+corners[2])*.5f).y;
                        vr.anchoredPosition=new Vector2(-nameRight*.8f,-nameCenterY*.8f);slider.elementNameText.enabled=false;
                        if(player.IsLocal)volume.SetActive(false);
                        var face=new GameObject("Avatar",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();face.transform.SetParent(row.transform,false);face.texture=Portraits();face.raycastTarget=false;
                        face.rectTransform.anchorMin=face.rectTransform.anchorMax=new Vector2(.5f,.5f);face.rectTransform.sizeDelta=new Vector2(22,22);face.rectTransform.anchoredPosition=new Vector2(-288,0);
                        var nameText=RowText(row.transform,body,"Player name",-268,172,14);
                        var roleText=RowText(row.transform,body,"Player role",-91,86,10);
                        row.AddComponent<NativeRosterRow>().Bind(player.ActorNumber,slider,popup.okButton,nameText,roleText);
                    }
                    else if (player.IsLocal)
                    {
                        row=new GameObject("Native player "+player.ActorNumber,typeof(RectTransform));row.transform.SetParent(area,false);
                        ((RectTransform)row.transform).sizeDelta=new Vector2(area.rect.width,rowHeight);
                        var portrait=new GameObject("Avatar",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();portrait.transform.SetParent(row.transform,false);portrait.texture=Portraits();portrait.raycastTarget=false;portrait.rectTransform.anchorMin=portrait.rectTransform.anchorMax=new Vector2(0,.5f);portrait.rectTransform.anchoredPosition=new Vector2(14,0);portrait.rectTransform.sizeDelta=new Vector2(26,26);
                        var label=new GameObject("Player name",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();label.transform.SetParent(row.transform,false);label.font=body.font;label.raycastTarget=false;label.fontSize=20;label.color=new Color(.87f,.90f,.92f,1);label.textWrappingMode=TextWrappingModes.NoWrap;label.margin=Vector4.zero;label.richText=false;label.text=name+(player.IsLocal?" (you)":"");label.alignment=TextAlignmentOptions.MidlineLeft;label.overflowMode=TextOverflowModes.Ellipsis;label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=new Vector2(34,0);label.rectTransform.offsetMax=Vector2.zero;
                    }
                    else
                    {
                        row = Instantiate(sliderPrefab, area, false);
                        var slider = row.GetComponent<MenuSliderPlayerMicGain>();
                        RowPlayer(slider) = player;
                        slider.SliderNameSet(name);
                        row.GetComponent<MenuSlider>().elementNameText.richText = false;
                    }
                    rows.Add(player.ActorNumber, row);
                }
                var nameLabel=player.IsLocal&&!NativeCabaretClient.Active?row.GetComponentInChildren<TextMeshProUGUI>():null;
                if(nameLabel){string name=NativeCabaretClient.Active?NativeCabaretClient.NameFor(player.ActorNumber):player.NickName;if(string.IsNullOrWhiteSpace(name))name=string.IsNullOrWhiteSpace(player.NickName)?$"Player {player.ActorNumber}":player.NickName;nameLabel.text=name+(player.IsLocal?" (you)":"");}
                var avatarImage=row.transform.Find("Avatar")?.GetComponent<RawImage>();
                if(avatarImage){int preset=NativeCabaretClient.Active?NativeCabaretClient.CostumeFor(player.ActorNumber):0;if(player.IsLocal&&preset==0){int selected=CabaretPlugin.Active?.Wardrobe?.Selected??1;preset=ChristmasWardrobe.Allowed(selected)?selected:1;}int index=Mathf.Clamp(preset-1,0,ChristmasWardrobe.Options.Count-1);avatarImage.uvRect=new Rect((float)index/ChristmasWardrobe.Options.Count,0,1f/ChristmasWardrobe.Options.Count,1);}
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
                // The stock row is drawn left of its own middle (the portrait hangs out to the left); in the list it is
                // put in the middle of the page, and a little left of that for the host, whose tools stand to its right.
                rect.anchoredPosition = new Vector2((rect.pivot.x - .5f) * rect.rect.width,
                    -(i + .5f) * rowHeight + (rect.pivot.y - .5f) * rect.rect.height);
            }
            header.WireVerticalNavigation();
        }
    }
}
