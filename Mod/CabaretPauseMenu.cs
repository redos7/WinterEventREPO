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
            var resume = buttons.FirstOrDefault(b => Does(b, nameof(MenuPageEsc.ButtonEventContinue)));
            Words(__instance, buttons);
            if (!Active)
            {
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
            foreach (var button in buttons)
            {
                if (button == __instance.customizeButton && wardrobe != null)
                    SetSkinAction(button, wardrobe);
                else if (button == __instance.customizeButton || Does(button, nameof(MenuPageEsc.ButtonEventSelfDestruct)))
                {
                    foreach (var item in button.GetComponentsInChildren<MenuSelectableElement>(true))
                        item.interactable = false;
                    button.gameObject.SetActive(false);
                }
            }
            if (__instance.customizeHighlightObj) __instance.customizeHighlightObj.gameObject.SetActive(false);
            var shown = buttons.Where(b => b.isActiveAndEnabled).OrderByDescending(b => b.transform.position.y).ToList();
            if (shown.Count == 0) return;
            if (!resume || !resume.isActiveAndEnabled) resume = shown[0];
            // (2.34.30) The event's own entries stand under «Продолжить», which stays what the game made it; the game's own
            // follow, the way out of the game last. Every one of ours is a copy of «Продолжить» with its own word and action.
            MenuButton Entry(string name, string label, UnityAction action)
            {
                var entry = UnityEngine.Object.Instantiate(resume, resume.transform.parent, false);
                entry.name = name; SetAction(entry, label, action); return entry;
            }
            var ours = new List<MenuButton> { Entry("Players", L.T("Игроки"), () => CabaretRoster.Open(__instance)) };
            // Stage staff get their desk here: the host's quest control, the operator's desk, the DJ's deck.
            // (The DJ's desk needs no quest: a server with stage roles is enough.)
            string role = RoleDesk.Role;
            if (role != null)
                ours.Add(Entry("Quest desk", role == "host" ? L.T("Ведущий") : role == "dj" ? L.T("Пульт диджея") : L.T("Оператор"), () => { if (role == "dj") DjDesk.Show(false); else QuestConsole.Open(role); }));
            var costumes = shown.FirstOrDefault(b => b == __instance.customizeButton);
            if (costumes) ours.Add(costumes);
            // 2.31: everybody's «Караоке» (the song list and the queue) and «Мои очки» (my own score history), on a world that has them.
            if (Karaoke.Supported) ours.Add(Entry("Karaoke", L.T("Караоке"), KaraokeCard.Open));
            if (ScoreLedger.Supported) ours.Add(Entry("My points", L.T("Мои очки"), MyPointsCard.Open));
            var last = shown.Where(b => b != resume && b != costumes)
                .OrderBy(b => b == __instance.quitButton || Does(b, nameof(MenuPageEsc.ButtonEventQuit)) ? 2 : Does(b, nameof(MenuPageEsc.ButtonEventQuitToMenu)) ? 1 : 0);
            __instance.gameObject.AddComponent<EventMenuColumn>().Lay(new[] { resume }.Concat(ours).Concat(last).ToList());
            __instance.GetComponent<MenuPage>().WireVerticalNavigation();
            if (__instance.quitButton) SemiFunc.MenuNavigationBlock(__instance.quitButton, Vector2.down);
        }

        // (2.34.30) The game's own entries in the mod's language: «Settings» stood between «Костюмы» and «Ведущий», because the
        // game has no Russian of its own. Only the words: what the entries do is untouched. Every Starlight level, no other.
        static void Words(MenuPageEsc page, MenuButton[] buttons)
        {
            void Say(MenuButton button, string label)
            {
                foreach (var localizer in button.GetComponentsInChildren<LocalizationChangedEvent>(true)) UnityEngine.Object.DestroyImmediate(localizer);
                button.buttonTextString = label; button.GetComponentInChildren<TextMeshProUGUI>(true).text = label; button.ResizeToText();
            }
            foreach (var button in buttons)
            {
                var ask = button.GetComponent<MenuButtonPopUp>(); string title = null, what = null, yes = null;
                if (Does(button, nameof(MenuPageEsc.ButtonEventContinue))) Say(button, L.Id("pausemenu.continue", "Continue"));
                else if (Does(button, nameof(MenuPageEsc.ButtonEventSettings))) Say(button, L.T("Настройки"));
                else if (Does(button, nameof(MenuPageEsc.ButtonEventMoons))) Say(button, L.T("Луны"));
                else if (Does(button, nameof(MenuPageEsc.ButtonEventQuitToMenu)))
                { Say(button, L.T("Главное меню")); title = L.T("В главное меню?"); what = L.T("Вы выйдете из кабаре. Игра останется открытой."); yes = L.T("Выйти"); }
                else if (Does(button, nameof(MenuPageEsc.ButtonEventQuit)))
                { Say(button, L.T("Выйти из игры")); title = L.T("Выйти из игры?"); what = L.T("Вы выйдете из кабаре, и игра закроется."); yes = L.T("Выйти"); }
                if (!ask || title == null) continue;
                // The stock question asks the same; which answer goes ahead is the game's choice, so find it.
                bool first = ask.option1Event != null && ask.option1Event.GetPersistentEventCount() > 0;
                ask.localizedHeader = ask.localizedBody = ask.localizedOption1 = ask.localizedOption2 = null;
                ask.headerText = title; ask.bodyText = what; ask.option1Text = first ? yes : L.T("Остаться"); ask.option2Text = first ? L.T("Остаться") : yes;
            }
            var header = page.GetComponent<MenuPage>().menuHeader; if (!header) return;
            foreach (var localizer in header.GetComponentsInChildren<LocalizationChangedEvent>(true)) UnityEngine.Object.DestroyImmediate(localizer);
            header.text = page.GetComponent<MenuPage>().menuHeaderName = L.T("МЕНЮ");
        }

        /// The entry calls this method of the pause page, by itself or as an answer to its question.
        static bool Does(MenuButton button, string method)
        {
            var ask = button.GetComponent<MenuButtonPopUp>();
            return Calls(button.GetComponent<Button>().onClick, method) || ask && (Calls(ask.option1Event, method) || Calls(ask.option2Event, method));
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
            pin.Local = local; pin.Word = 0; button.localPosition = local;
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
            if (!popup.GetComponent<CabaretSkinPicker>() && !popup.GetComponent<CabaretRoster>() && !popup.GetComponent<QuestConsole>() && !popup.GetComponent<KaraokeCard>()) return true;
            if (CurrentPage(MenuManager.instance) == popup.GetComponent<MenuPage>() && !QuestConsole.Typing && SemiFunc.InputDown(InputKey.Back))
                {if (popup.GetComponent<QuestConsole>() is QuestConsole desk && desk) desk.Leave(); else popup.ButtonEvent();}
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

    /// (2.34.30) The event's pause menu as one column: every entry in the order given, evenly spaced from the first row to the
    /// place of the game's last one (the panel's end), however many the role and the world add. The game moves a button back to
    /// where it was made whenever its text is sized again, so the places are held every frame.
    internal sealed class EventMenuColumn : MonoBehaviour
    {
        const float Step = 32f, Rise = 14f;
        List<RectTransform> rows; Transform column; float left, top, step;
        static Vector3 Corner(RectTransform r) => new Vector3(r.localPosition.x - r.pivot.x * r.rect.width * r.localScale.x, r.localPosition.y + (.5f - r.pivot.y) * r.rect.height * r.localScale.y, r.localPosition.z);
        internal void Lay(List<MenuButton> entries)
        {
            rows = entries.Select(e => (RectTransform)e.transform).ToList(); column = rows[0].parent;
            float Middle(RectTransform r) => column.InverseTransformPoint(r.parent.TransformPoint(Corner(r))).y;
            left = Corner(rows[0]).x; top = Middle(rows[0]); float room = top - Middle(rows[rows.Count - 1]);
            // More rows than the game's own spacing has room for: a little nearer the title, and closer together.
            if (room < (rows.Count - 1) * Step) { top += Rise; room += Rise; }
            step = rows.Count > 1 ? Mathf.Min(Step, room / (rows.Count - 1)) : 0;
            LateUpdate();
        }
        void LateUpdate()
        {
            if (rows == null) return;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; if (!r) continue;
                var at = r.parent.InverseTransformPoint(column.TransformPoint(new Vector3(left, top - i * step, 0)));
                var want = new Vector3(at.x + r.pivot.x * r.rect.width * r.localScale.x, at.y - (.5f - r.pivot.y) * r.rect.height * r.localScale.y, r.localPosition.z);
                if ((r.localPosition - want).sqrMagnitude > .0001f) r.localPosition = want;
            }
        }
    }

    internal sealed class MenuPin : MonoBehaviour
    {
        internal Vector3 Local;
        /// The type size of a word laid by DeskKit.Place, whose box is the word (0: laid by something else, a plate or a menu row).
        internal float Word;
        void LateUpdate() { if (transform.localPosition != Local) transform.localPosition = Local; }
    }

    // One player in the list on the Event Server (2.30 look, owner 17 Dec): a stripe in the team's colour (gold/teal/blue for
    // staff), the costume portrait with a speaking dot, the name in the role colour over a line with the role and where
    // they are, the evening's points, the ping, then the stock slider row («тише для себя», its loudness bar shows who
    // speaks) and, for the host, voice −/+, «В зал», «Выгнать». Built once; texts are set four times a second, only
    // when they change (DeskKit.Say), the speaking dot and the loudness bar every frame.
    internal sealed class NativeRosterRow : MonoBehaviour
    {
        static readonly AccessTools.FieldRef<MenuSlider, float> Setting = AccessTools.FieldRefAccess<MenuSlider, float>("settingsValue");
        static readonly AccessTools.FieldRef<MenuSlider, int> Value = AccessTools.FieldRefAccess<MenuSlider, int>("currentValue");
        internal const float NameX=-276,NameW=122,ScoreX=-151,ScoreW=39,PingX=-107,PingW=52,
            LossX=-49,LossW=47,VolumeX=20,ToolsX=144;
        TextMeshProUGUI titleText; bool threeLines;
        int actor, shown=-1; MenuSlider slider; MenuButton template; TextMeshProUGUI nameText, roleText, scoreText, pingText, lossText, placeText; Image stripe, band, talk;
        CabaretRoster roster; readonly List<GameObject> tools=new List<GameObject>(); bool hostTools, placed; float nextText; internal int Index;
        internal int Actor=>actor;
        internal void Bind(int who, MenuSlider volume, MenuButton button, TextMeshProUGUI name, TextMeshProUGUI role, TextMeshProUGUI score, TextMeshProUGUI ping, TextMeshProUGUI loss, TextMeshProUGUI place, Image stripe, Image band, Image talk, CabaretRoster owner)
        { actor=who;slider=volume;template=button;nameText=name;roleText=role;scoreText=score;pingText=ping;lossText=loss;placeText=place;this.stripe=stripe;this.band=band;this.talk=talk;roster=owner; }
        static void Host(JObject command)=>NativeCabaretClient.QuestAction(new JObject{{"action","quest"},{"command",command}});
        internal static string RoleName(string kind)=>kind=="host"?L.T("Ведущий"):kind=="dj"?"DJ":kind=="operator"?L.T("Оператор"):kind=="jury"?L.T("Жюри"):kind=="bartender"?L.T("Бармен"):L.T("Гость");
        void Update()
        {
            if(!slider)return;
            bool me=actor==CabaretNetwork.Actor;
            if(!placed){float gain=me?1:NativeCabaretVoice.LocalGain(actor);Setting(slider)=gain/2;Value(slider)=Mathf.RoundToInt(gain*100);slider.SetBar(Setting(slider));slider.SetBarScaleInstant();shown=Value(slider);placed=true;}
            if(!me&&Value(slider)!=shown){shown=Value(slider);NativeCabaretVoice.SetLocalGain(actor,shown/100f);}
            var voice=NativeCabaretVoice.Current;float level=voice?voice.LevelOf(actor):0;slider.ExtraBarSet(level*5f);
            if(talk){bool speaking=level>.02f;if(talk.enabled!=speaking)talk.enabled=speaking;}
            if(Time.unscaledTime<nextText&&hostTools==Hosting(me))return;
            nextText=Time.unscaledTime+.25f;
            var p=StageRoles.Player(actor);string kind=PlayerList.Role(p);int all=(int?)p?["gain"]??100;var teams=PlayerList.Teams;int team=PlayerList.TeamOf(teams,actor);
            string name=NativeCabaretClient.NameFor(actor);if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+actor;
            name=name.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
            slider.elementName=name; // Keep native accessibility/focus naming, without its cramped visual label.
            var colour=PlayerList.RoleColour(kind);
            DeskKit.Say(nameText,name);DeskKit.Tint(nameText,colour);
            // (The name's column is as wide as a name: a title stands between it and the role, the three lines closer together.)
            var title=Titles.Of(actor);bool titled=title!=null;
            if(titled&&!titleText){titleText=CabaretRoster.RowText(transform,nameText,"Player title",NameX,NameW,9.5f);titleText.rectTransform.anchoredPosition=new Vector2(NameX,-1);}
            DeskKit.Show(titleText,titled);if(titled){DeskKit.Say(titleText,title.Text);DeskKit.Tint(titleText,title.Tint);}
            if(threeLines!=titled)
            {
                threeLines=titled;nameText.fontSize=titled?12:13.5f;nameText.rectTransform.anchoredPosition=new Vector2(NameX,titled?9:6);
                roleText.fontSize=titled?9:10;roleText.rectTransform.anchoredPosition=new Vector2(NameX,titled?-10:-8);
            }
            string where=PlayerList.Where(p);
            bool host=Hosting(me);
            DeskKit.Say(placeText,host||me&&kind=="host"?"":where);
            string line=(kind=="guest"?(team==0?L.T("Гость"):PlayerList.Short(PlayerList.TeamLabel(teams,team),14)):RoleName(kind)+(kind is "jury" or "bartender"&&team!=0?" · "+PlayerList.Short(PlayerList.TeamLabel(teams,team),8):""))+(me?L.T(" · вы"):"")+((host||me&&kind=="host")&&where.Length>0?" · "+where:"")+(all<100?" · "+(all==0?L.T("Заглушён"):L.T("Всем ")+all+"%"):"");
            DeskKit.Say(roleText,line);DeskKit.Tint(roleText,all<100?new Color(1,.65f,.4f):colour);
            DeskKit.Tint(stripe,kind=="guest"?DeskKit.TeamColour(team):colour);
            DeskKit.Tint(band,me?DeskKit.Faded(DeskKit.Gold,.13f):kind!="guest"?DeskKit.PanelHi:Index%2==0?DeskKit.Panel:DeskKit.Faded(DeskKit.Panel,.025f));
            int? points=PlayerList.Points(actor);
            DeskKit.Say(scoreText,points!=null?points.ToString():NativeCabaretClient.Quest!=null&&!PlayerList.Plays(kind)?"":"—");DeskKit.Tint(scoreText,points>0?DeskKit.Gold:DeskKit.Dim);
            DeskKit.Say(pingText,PlayerList.PingText(p));DeskKit.Tint(pingText,PlayerList.PingColour(p));
            int? loss=PlayerList.Loss(p);
            DeskKit.Say(lossText,PlayerList.LossText(loss));DeskKit.Tint(lossText,PlayerList.LossColour(loss));
            if(host!=hostTools||(host&&tools.Count==0))
            {
                hostTools=host;foreach(var t in tools)if(t)Destroy(t);tools.Clear();
                if(host&&template){float x=ToolsX;
                    foreach(var (text,width,action,danger) in new (string,float,UnityAction,bool)[]{
                        ("−",22,()=>Host(new JObject{{"do","gain"},{"actor",actor},{"gain",Mathf.Max(0,((int?)StageRoles.Player(actor)?["gain"]??100)-20)}}),false),
                        ("+",22,()=>Host(new JObject{{"do","gain"},{"actor",actor},{"gain",Mathf.Min(100,((int?)StageRoles.Player(actor)?["gain"]??100)+20)}}),false),
                        (L.T("В зал"),44,()=>Host(new JObject{{"do","home"},{"actor",actor}}),false),
                        (L.T("Выгнать"),62,()=>{if(roster)roster.AskKick(actor);},true)}){
                        var button=CabaretRoster.SmallButton(template,transform,text,width,x,0,action);button.colorNormal=danger?DeskKit.Hot:DeskKit.Ink;
                        x+=width+4;tools.Add(button.gameObject);
                    }
                }
            }
            // A host: nothing to remove (the world refuses it).
            if(tools.Count==4&&tools[3]&&tools[3].activeSelf!=(kind!="host"))tools[3].SetActive(kind!="host");
        }
        static bool Hosting(bool me)=>!me&&(string)StageRoles.Mine?["role"]?["kind"]=="host"&&NativeCabaretClient.QuestDefs!=null;
    }

    internal sealed class CabaretRoster : MonoBehaviourPunCallbacks
    {
        static Texture avatarSheet;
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
            CabaretPauseMenu.SetAction(roster.previous,L.T("Предыдущая"),()=>{roster.page=Mathf.Max(0,roster.page-1);roster.Refresh();});
            ((RectTransform)roster.previous.transform).anchoredPosition -= Vector2.right * 140f;
            var rect = (RectTransform)roster.next.transform;
            CabaretPauseMenu.SetAction(roster.next, L.T("Далее"), () => { roster.page++; roster.Refresh(); });
            rect.anchoredPosition += Vector2.right * (((RectTransform)popup.okButton.transform).rect.width + 12f);
            if(native)
            {
                roster.Arrange();
                ((RectTransform)roster.next.transform).anchoredPosition=new Vector2(
                    ((RectTransform)popup.okButton.transform).anchoredPosition.x+140f,rect.anchoredPosition.y);
            }
            roster.Refresh();
            var pad = PadPage.On(popup); pad.Start = () => roster.list ? roster.list : popup.transform; pad.Scope = () => roster.kickBar && roster.kickBar.gameObject.activeSelf ? roster.kickBar : null;
            pad.Back = () => { if (!roster.kickBar || !roster.kickBar.gameObject.activeSelf) return false; roster.CloseKick(); return true; };
            pad.Turn = by => { int was = roster.page; roster.page = Mathf.Max(0, was + by); roster.Refresh(); };
        }

        // The pop-up page is laid out for one sentence, and its body holds two rows. A room of sixty needs a list:
        // the header goes up and gets smaller, the buttons go down, and seven rows take the middle of the screen
        // (the same arrangement as the quest console).
        TextMeshProUGUI hostHeading,legend,guestCount;
        RectTransform list,divider;
        const float ListRow=30f, GroupGap=16f, VolumeScale=.70f;
        const int ListCapacity=8;
        void Arrange()
        {
            var area = popup.bodyTextMesh.rectTransform;
            list = new GameObject("Roster list", typeof(RectTransform)).GetComponent<RectTransform>(); list.SetParent(area, false);
            list.anchorMin = list.anchorMax = new Vector2(.5f, 1f); list.pivot = new Vector2(.5f, 1f); list.sizeDelta = new Vector2(620f, ListCapacity * ListRow+GroupGap); list.anchoredPosition = new Vector2(0, 70f);
            var backing=DeskKit.Box("Roster backing",list,0,0,638,303,new Color(.028f,.042f,.066f,.93f)).rectTransform;
            backing.anchorMin=backing.anchorMax=backing.pivot=new Vector2(.5f,1);
            backing.anchoredPosition=new Vector2(0,26);
            foreach(var (text,x,width,right) in new (string,float,float,bool)[]{(L.T("Игрок"),NativeRosterRow.NameX,NativeRosterRow.NameW,false),(L.T("Очки"),NativeRosterRow.ScoreX,NativeRosterRow.ScoreW,true),(L.T("Пинг"),NativeRosterRow.PingX,NativeRosterRow.PingW,true),(L.T("Потери"),NativeRosterRow.LossX,NativeRosterRow.LossW,true),(L.T("Громкость у вас"),NativeRosterRow.VolumeX,126,false),(L.T("Ведущему"),NativeRosterRow.ToolsX,150,false)}) {
                var label=RowText(list,popup.bodyTextMesh,"Column "+text,x,width,10);label.text=text.ToUpper();label.color=DeskKit.Dim;label.characterSpacing=4;if(right)label.alignment=TextAlignmentOptions.MidlineRight;
                label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(.5f,1);label.rectTransform.anchoredPosition=new Vector2(x,14);label.rectTransform.sizeDelta=new Vector2(width,20);
                if(text==L.T("Ведущему"))hostHeading=label;
            }
            var rule=DeskKit.Box("Header rule",list,0,0,620,1,DeskKit.Line).rectTransform;rule.anchorMin=rule.anchorMax=new Vector2(.5f,1);rule.pivot=new Vector2(.5f,.5f);rule.anchoredPosition=new Vector2(0,3);
            divider=DeskKit.Node("Guest divider",list,0,0,620,GroupGap);
            divider.anchorMin=divider.anchorMax=divider.pivot=new Vector2(.5f,1);
            guestCount=RowText(divider,popup.bodyTextMesh,"Guest count",-307,106,10);
            guestCount.color=DeskKit.Cold;guestCount.characterSpacing=4;
            Centred(DeskKit.Box("Divider",divider,0,0,510,1,DeskKit.Faded(DeskKit.Cold,.52f)),55,0);
            legend=RowText(list,popup.bodyTextMesh,"Legend",-310,620,10.5f);legend.color=DeskKit.Dim;legend.alignment=TextAlignmentOptions.MidlineLeft;
            legend.rectTransform.anchorMin=legend.rectTransform.anchorMax=new Vector2(.5f,1);legend.rectTransform.anchoredPosition=new Vector2(-310,-ListCapacity*ListRow-GroupGap-10);legend.rectTransform.sizeDelta=new Vector2(620,16);
            var title = popup.GetComponent<MenuPage>().menuHeader; title.rectTransform.anchoredPosition += Vector2.up * 82f; title.enableAutoSizing = false; title.fontSize *= .62f; title.textWrappingMode = TextWrappingModes.NoWrap;
            popup.okButton.transform.localPosition += Vector3.down * 96f; next.transform.localPosition += Vector3.down * 96f; previous.transform.localPosition += Vector3.down * 96f;
        }

        public override void OnPlayerEnteredRoom(Player player) => Refresh();
        public override void OnPlayerLeftRoom(Player player) => Refresh();

        float nextRefresh;
        void Update(){if(NativeCabaretClient.Active && Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.5f;Refresh();}}

        internal static TextMeshProUGUI RowText(Transform row,TextMeshProUGUI template,string name,float x,float width,float size)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(row,false);var label=go.GetComponent<TextMeshProUGUI>();label.font=template.font;label.fontSharedMaterial=template.fontSharedMaterial;label.color=template.color;label.richText=false;label.raycastTarget=false;label.margin=Vector4.zero;
            label.enableAutoSizing=false;label.fontSize=size;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;label.alignment=TextAlignmentOptions.MidlineLeft;
            var rect=label.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(0,.5f);rect.sizeDelta=new Vector2(width,ListRow);rect.anchoredPosition=new Vector2(x,0);
            return label;
        }

        static Image Centred(Image image,float x,float y){var r=image.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x+(x<0&&r.sizeDelta.x<20?r.sizeDelta.x/2:0),y);return image;}
        /// A small stock button (the pop-up's own OK button, unscaled, its label at 11) for the rows and the kick bar.
        internal static MenuButton SmallButton(MenuButton template,Transform parent,string text,float width,float x,float y,UnityAction action)
        {
            var button=Instantiate(template,parent,false);button.resizeButton=false;CabaretPauseMenu.SetAction(button,text,action);
            var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.localScale=Vector3.one;rect.sizeDelta=new Vector2(width,22);
            CabaretPauseMenu.Pin(rect,new Vector3(x+rect.pivot.x*width,y+(rect.pivot.y-.5f)*22,0));
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);label.enableAutoSizing=false;label.fontSize=11;label.margin=Vector4.zero;label.textWrappingMode=TextWrappingModes.NoWrap;label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            return button;
        }
        // ---- «Выгнать» (2.30): a bar over the list's last two rows asks «Точно выгнать <имя>?», with a reason to pick
        // (optional; sent as a code, the one removed reads it in their own language) and «Выгнать» / «Отмена».
        MenuButton kickNo;int kickActor;string kickReason="";RectTransform kickBar;TextMeshProUGUI kickLine,kickNote;readonly List<(MenuButton button,string code)> kickChips=new List<(MenuButton,string)>();
        internal void AskKick(int actor)
        {
            if(!list)return;kickActor=actor;kickReason="";
            if(!kickBar)
            {
                kickBar=DeskKit.Node("Kick bar",list,0,0,624,2*ListRow+6);kickBar.anchorMin=kickBar.anchorMax=new Vector2(.5f,1);kickBar.pivot=new Vector2(.5f,.5f);kickBar.anchoredPosition=new Vector2(0,-ListCapacity*ListRow-GroupGap+ListRow+3);
                Centred(DeskKit.Box("Back",kickBar,0,0,624,2*ListRow+6,new Color(.07f,.06f,.07f,.97f)),0,0).raycastTarget=true;
                Centred(DeskKit.Box("Edge",kickBar,0,0,624,1,DeskKit.Hot),0,ListRow+3);
                kickLine=RowText(kickBar,popup.bodyTextMesh,"Kick question",-300,600,14);kickLine.rectTransform.anchoredPosition=new Vector2(-300,18);kickLine.color=DeskKit.Ink;
                kickNote=RowText(kickBar,popup.bodyTextMesh,"Kick note",-300,600,9.5f);kickNote.rectTransform.anchoredPosition=new Vector2(-300,-16);kickNote.alignment=TextAlignmentOptions.MidlineRight;kickNote.color=DeskKit.Dim;
                var go=SmallButton(popup.okButton,kickBar,L.T("Выгнать"),70,150,18,()=>{int a=kickActor;CloseKick();if(a!=0)PlayerList.Kick(a,kickReason);});go.colorNormal=DeskKit.Hot;
                kickNo=SmallButton(popup.okButton,kickBar,L.T("Отмена"),64,226,18,CloseKick);
            }
            foreach(var c in kickChips)if(c.button)Destroy(c.button.gameObject);kickChips.Clear();
            if(NativeCabaretClient.Implements("kick"))
            {
                float x=-300;foreach(var code in PlayerList.Reasons){string label=PlayerList.ReasonText(code);float w=Mathf.Max(54,label.Length*6.2f+12);string c=code;
                    var chip=SmallButton(popup.okButton,kickBar,label,w,x,-16,()=>{kickReason=c;Paint();});kickChips.Add((chip,code));x+=w+4;}
            }
            kickBar.gameObject.SetActive(true);kickBar.SetAsLastSibling();Paint();
            string name=NativeCabaretClient.NameFor(actor);if(string.IsNullOrWhiteSpace(name))name=L.T("Игрок ")+actor;
            DeskKit.Say(kickLine,L.T("Точно выгнать ")+PlayerList.Short(name.Replace('\n',' '),24)+"?");
            kickLine.rectTransform.sizeDelta=new Vector2(440,kickLine.rectTransform.sizeDelta.y);
            DeskKit.Say(kickNote,NativeCabaretClient.Implements("kick")?L.T("вернуться сможет через 5 мин"):L.T("сможет сразу вернуться"));
            Wire();PadMenu.Want(()=>kickNo.transform);
        }
        void Paint(){foreach(var c in kickChips)if(c.button)c.button.colorNormal=c.code==kickReason?DeskKit.Gold:new Color(.7f,.76f,.82f);}
        void CloseKick(){kickActor=0;if(kickBar)kickBar.gameObject.SetActive(false);Wire();}
        void Wire(){if(popup)popup.GetComponent<MenuPage>().WireVerticalNavigation();}

        void Refresh()
        {
            if (!popup) return;
            // On the Event Server (2.30): the stage staff first (host, DJ, operator: whom to look for), then the guests by the
            // evening's points (the list doubles as the table), then by name. Elsewhere: as they came.
            var players = NativeCabaretClient.Active
                ? CabaretNetwork.Players.OrderBy(p => PlayerList.Rank(PlayerList.Role(StageRoles.Player(p.ActorNumber)))).ThenByDescending(p => PlayerList.Points(p.ActorNumber) ?? 0)
                    .ThenBy(p => NativeCabaretClient.NameFor(p.ActorNumber) ?? "", StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.ActorNumber).ToArray()
                : CabaretNetwork.Players.OrderBy(p => p.ActorNumber).ToArray();
            bool hosting = (string)StageRoles.Mine?["role"]?["kind"] == "host";
            if(hostHeading)DeskKit.Say(hostHeading,hosting?L.T("ВЕДУЩЕМУ"):L.T("ГДЕ ИГРОК"));
            if(legend)DeskKit.Say(legend,L.T("Полоска — команда · точка — говорит · потери входящих пакетов движения · — нет данных"));
            if(kickActor!=0&&(!hosting||!players.Any(p=>p.ActorNumber==kickActor)))CloseKick();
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
            // Draw the boundary once, including when the first guest starts a new page.
            int boundary=-1;
            if(divider)
            {
                int staff=players.TakeWhile(p=>PlayerList.Role(StageRoles.Player(p.ActorNumber))!="guest").Count();
                int firstGuest=staff-page*capacity;
                if(staff>0 && firstGuest>=0 && firstGuest<visible.Length)boundary=firstGuest;
                divider.gameObject.SetActive(boundary>=0);
                if(boundary>=0)
                {
                    divider.anchoredPosition=new Vector2(0,-boundary*ListRow);
                    DeskKit.Say(guestCount,L.T("ГОСТИ")+"  "+(players.Length-staff));
                }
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
                        vr.anchorMin=vr.anchorMax=new Vector2(.5f,.5f);vr.localScale=Vector3.one*VolumeScale;
                        // Align the real native volume bar after its name slot; names and roles have their own stable columns.
                        var corners=new Vector3[4];slider.elementNameText.rectTransform.GetWorldCorners(corners);
                        float nameRight=volume.transform.InverseTransformPoint(corners[2]).x;
                        float nameCenterY=volume.transform.InverseTransformPoint((corners[0]+corners[2])*.5f).y;
                        // (2.30) Smaller, its «<» arrow at the «Громкость у вас» column: the points and the ping sit left of it.
                        float arrow=slider.GetComponentsInChildren<RectTransform>(true).Where(r=>r!=vr).Select(r=>{r.GetWorldCorners(corners);return volume.transform.InverseTransformPoint(corners[0]).x;}).DefaultIfEmpty(nameRight).Where(x=>x>=nameRight-1).Min();
                        vr.anchoredPosition=new Vector2(NativeRosterRow.VolumeX-arrow*VolumeScale,-nameCenterY*VolumeScale);slider.elementNameText.enabled=false;
                        // The stock frame round the name slot and the bar would run over the points and the ping: not drawn (the DJ desk does the same).
                        foreach(var g in volume.GetComponentsInChildren<Graphic>(true)){if(g is TextMeshProUGUI)continue;g.rectTransform.GetWorldCorners(corners);if(volume.transform.InverseTransformPoint(corners[0]).x<nameRight-1)g.enabled=false;}
                        if(player.IsLocal)volume.SetActive(false);
                        var band=Centred(DeskKit.Box("Band",row.transform,0,0,624,ListRow-2,new Color(0,0,0,0)),0,0);band.transform.SetAsFirstSibling();
                        var stripe=Centred(DeskKit.Box("Team stripe",row.transform,0,0,3,ListRow-8,DeskKit.Dim),-310,0);
                        var face=new GameObject("Avatar",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();face.transform.SetParent(row.transform,false);face.texture=Portraits();face.raycastTarget=false;
                        face.rectTransform.anchorMin=face.rectTransform.anchorMax=new Vector2(.5f,.5f);face.rectTransform.sizeDelta=new Vector2(22,22);face.rectTransform.anchoredPosition=new Vector2(-293,0);
                        var talk=Centred(DeskKit.Box("Speaking",row.transform,0,0,7,7,DeskKit.Go),-284,-8);talk.enabled=false;
                        var nameText=RowText(row.transform,body,"Player name",NativeRosterRow.NameX,NativeRosterRow.NameW,13.5f);nameText.rectTransform.anchoredPosition=new Vector2(NativeRosterRow.NameX,6);
                        var roleText=RowText(row.transform,body,"Player role",NativeRosterRow.NameX,NativeRosterRow.NameW,10);roleText.rectTransform.anchoredPosition=new Vector2(NativeRosterRow.NameX,-8);
                        var scoreText=RowText(row.transform,body,"Player score",NativeRosterRow.ScoreX,NativeRosterRow.ScoreW,16);scoreText.alignment=TextAlignmentOptions.MidlineRight;
                        var pingText=RowText(row.transform,body,"Player ping",NativeRosterRow.PingX,NativeRosterRow.PingW,11);pingText.alignment=TextAlignmentOptions.MidlineRight;
                        var lossText=RowText(row.transform,body,"Packet loss",NativeRosterRow.LossX,NativeRosterRow.LossW,11);
                        lossText.alignment=TextAlignmentOptions.MidlineRight;
                        var placeText=RowText(row.transform,body,"Location",NativeRosterRow.ToolsX,160,11);
                        placeText.color=DeskKit.Dim;
                        row.AddComponent<NativeRosterRow>().Bind(player.ActorNumber,slider,popup.okButton,nameText,roleText,scoreText,pingText,lossText,placeText,stripe,band,talk,this);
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
                var nativeRow=row.GetComponent<NativeRosterRow>();if(nativeRow)nativeRow.Index=i;
                var avatarImage=row.transform.Find("Avatar")?.GetComponent<RawImage>();
                if(avatarImage){int preset=NativeCabaretClient.Active?NativeCabaretClient.CostumeFor(player.ActorNumber):0;if(player.IsLocal&&preset==0){int selected=CabaretPlugin.Active?.Wardrobe?.Selected??1;preset=ChristmasWardrobe.Allowed(selected)?selected:1;}bool suit=HostSuits.Is(preset),bar=BarOutfits.Is(preset),fine=suit||bar||FineryKin.Any(preset);if(!FineryKin.IsPortrait(avatarImage.texture)&&!HostSuits.IsPortrait(avatarImage.texture)&&!BarOutfits.IsPortrait(avatarImage.texture))avatarSheet=avatarImage.texture;if(fine)avatarImage.texture=suit?HostSuits.Portrait(preset):bar?BarOutfits.Portrait(preset):FineryKin.Portrait(preset);else if(avatarSheet)avatarImage.texture=avatarSheet;int index=ChristmasWardrobe.PortraitIndex(preset);avatarImage.uvRect=fine?new Rect(0,0,1,1):new Rect((float)index/ChristmasWardrobe.Pictured,0,1f/ChristmasWardrobe.Pictured,1);}
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
                // The stock row is drawn left of its own middle (the portrait hangs out to the left); in the list it is
                // put in the middle of the page, and a little left of that for the host, whose tools stand to its right.
                rect.anchoredPosition = new Vector2((rect.pivot.x - .5f) * rect.rect.width,
                    -(i + .5f) * rowHeight + (rect.pivot.y - .5f) * rect.rect.height - (boundary>=0&&i>=boundary?GroupGap:0));
            }
            if(kickActor!=0&&kickBar)kickBar.SetAsLastSibling();
            header.WireVerticalNavigation();
        }
    }
}
