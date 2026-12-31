using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // The postcard in the hall: blank from the counter, written at a small desk of its own (PostcardDesk), handed to a friend,
    // opened and read. The world keeps who wrote it and what (goods_show.rs) and cleans the words as it cleans every guest's.
    internal sealed class PostcardKind : GoodsKind
    {
        internal const int Blank = 0, Closed = 1, Open = 2, Most = 140; // CARD_*, CARD_WORDS
        internal PostcardKind() : base(Goods.Postcard, L.T("Открытка")) { }
        internal override string Line => L.T("выбрать картинку, написать и подарить");
        internal static (string from, string words) Read(GoodsOne s) { string t = s?.Words ?? ""; int k = t.IndexOf('\n'); return k < 0 ? ("", t) : (t.Substring(0, k), t.Substring(k + 1)); }
        /// Written by whoever holds it: it may still be changed. (The world has the last word.)
        static bool Mine(GoodsOne s) => s.Phase != Blank && s.From <= 0 && Read(s).from == Titles.Line(NativeCabaretClient.NameFor(CabaretNetwork.Actor) ?? "", 64).TrimEnd();
        internal override string Tap(GoodsOne s) => s.Phase == Blank ? L.T("Подписать открытку") : s.Phase == Open ? L.T("Закрыть") : L.T("Открыть и прочесть");
        internal override string Hold(GoodsOne s) => Mine(s) ? L.T("переписать") : null;
        internal override string Offer(GoodsOne s) => s.Phase == Blank ? L.T("Отдать чистую открытку") : L.T("Подарить открытку");
        /// Opening what a friend has given is not giving it back: one's own written card is offered first, any other is read.
        internal override bool GivesHeld(GoodsOne s) => !Mine(s);
        internal override bool Does(GoodsOne s) { if (s.Phase != Blank) return false; PostcardDesk.Open(s); return true; }
        internal override bool DoesHeld(GoodsOne s) { PostcardDesk.Open(s); return true; }
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new PostcardGoods(parent);
        internal override Quaternion Portrait => Quaternion.Euler(8, -16, -6);
        internal static int Shown(GoodsOne s) => s.Phase == Blank ? (int)(s.Id % PostcardLook.Pictures) : (int)s.Which;
        internal static bool Allowed => (bool?)NativeCabaretClient.World?["postcards"] ?? true;
        internal static bool Known => NativeCabaretClient.World?["postcards"] != null;
        internal static void Allow(bool on) => NativeCabaretClient.QuestAction(new Newtonsoft.Json.Linq.JObject { { "action", "quest" }, { "command", new Newtonsoft.Json.Linq.JObject { { "do", "postcards" }, { "allow", on } } } });
    }
    internal sealed class PostcardGoods : GoodsView
    {
        PostcardLook look; TextMeshPro words, from; string told; float before = -1, near; int phase = -1; internal PostcardGoods(Transform parent) { Root = new GameObject("Goods postcard"); Root.transform.SetParent(parent, false); }
        static readonly Color Ink = new(.09f, .12f, .34f);
        TextMeshPro Hand(string name, Vector2 at, Vector2 size, float most, TextAlignmentOptions align)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>(); t.transform.SetParent(look.Page, false); t.transform.localScale = Vector3.one * .01f; t.transform.localPosition = at * .01f; t.rectTransform.sizeDelta = size;
            var face = FestiveLettering.Face(Treatment.Frost); if (face) t.font = face; t.color = Ink; t.richText = t.parseCtrlCharacters = false; t.enableAutoSizing = true; t.fontSizeMin = 4; t.fontSizeMax = most; t.alignment = align; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Truncate; t.lineSpacing = -18; return t;
        }
        internal override void Frame(in GoodsHand h)
        {
            look ??= new PostcardLook(Root.transform); int shown = PostcardKind.Shown(One); var root = look.Root.transform;
            if (h.Actor < 0) { root.SetPositionAndRotation(h.Grip - h.Turn * new Vector3(PostcardLook.Wide / 2, 0, 0), h.Turn); look.Draw(shown, 0, 0, .35f); look.Still(); return; }
            bool open = One.Phase == PostcardKind.Open; float k = look.Opened; near = Mathf.MoveTowards(near, open ? 1 : 0, h.Dt * 2.6f); float e = ShowArt.Ease(near);
            // Closed, its picture looks at whoever is there; to read it one turns it to oneself and brings it up.
            Vector3 at; Quaternion turn;
            if (h.Own) { var cam = Camera.main.transform; at = Vector3.Lerp(h.Grip, cam.TransformPoint(0, -.030f, .29f), e); turn = Quaternion.Slerp(cam.rotation * Quaternion.Euler(10, 8, -5), cam.rotation * Quaternion.Euler(4, 0, 0), e); }
            else { at = Vector3.Lerp(h.Grip + Vector3.up * .05f, h.Mouth + h.Body * new Vector3(0, -.12f, .22f), e * .8f); turn = h.Body * Quaternion.Slerp(Quaternion.Euler(-14, 180, 4), Quaternion.Euler(28, 0, 0), e); }
            float clock = ShowTime.Clock(Stage); turn *= Quaternion.Euler(1.2f * Mathf.Sin(clock * 1.3f), 1.5f * Mathf.Sin(clock * .9f), 0); root.SetPositionAndRotation(at - turn * new Vector3(PostcardLook.Wide / 2 * (1 - k), 0, 0), turn);
            look.Draw(shown, open ? 1 : 0, h.Dt, h.Own ? .06f + .27f * k : .05f);
            if (phase != One.Phase) { if (phase >= 0 && h.Far < 8) Stage.Sound(open ? "show_leaf" : phase == PostcardKind.Blank ? "show_pen" : "show_shut", at, h.Own ? .42f : .34f, Random.Range(.96f, 1.05f)); phase = One.Phase; }
            bool read = k > .55f && h.Far < 4; if (read && !words) { words = Hand("Words", new Vector2(0, .35f), new Vector2(12.2f, 6.3f), 11, TextAlignmentOptions.Midline); from = Hand("From", new Vector2(0, -3.65f), new Vector2(12.0f, 1.2f), 7.5f, TextAlignmentOptions.MidlineRight); told = null; }
            if (!words) return; if (words.gameObject.activeSelf != read) { words.gameObject.SetActive(read); from.gameObject.SetActive(read); }
            if (told != One.Words) { told = One.Words; var (who, what) = PostcardKind.Read(One); words.text = Titles.Plain(what); from.text = who.Length > 0 ? "— " + Titles.Plain(who) : ""; }
        }
        internal override void Dispose() { look?.Drop(); base.Dispose(); }
    }

    // Where a postcard is written: six pictures, one line to type, and the card as it will be, on the game's own pop-up page.
    internal sealed class PostcardDesk : MonoBehaviour
    {
        const float W = 600, H = 366, Cover = 262, Tall = Cover * 722 / 1024;
        static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Current = HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        internal static PostcardDesk Shown; MenuPagePopUp popup; MenuPage page; DeskKit kit; RectTransform layer; DeskField field; MenuButton done; RawImage cover; TextMeshProUGUI words, left; readonly List<(RectTransform area, Image edge)> pictures = new(); int picked; ulong card; float opened; bool over; int hover = -1;

        internal static void Open(GoodsOne s)
        {
            if (Shown || !MenuManager.instance) return; if (!PostcardKind.Allowed) { FestiveShop.Say(L.T("Открытки на этот вечер отключены ведущим")); return; }
            if (!Current(MenuManager.instance)) MenuManager.instance.PageOpen(MenuPageIndex.Escape); MenuManager.instance.PagePopUp(L.T("Открытка"), Color.white, "", L.T("Назад"), false); var popup = MenuPagePopUp.instance; Shown = popup.gameObject.AddComponent<PostcardDesk>(); Shown.Arrange(popup, s);
        }
        static RawImage Picture(Transform parent, string name, Texture tex, float x, float y, float w, float h, Rect uv) { var r = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); r.transform.SetParent(parent, false); r.raycastTarget = false; r.texture = tex; r.uvRect = uv; var t = r.rectTransform; t.anchorMin = t.anchorMax = t.pivot = new Vector2(0, 1); t.sizeDelta = new Vector2(w, h); t.anchoredPosition = new Vector2(x, -y); return r; }
        void Arrange(MenuPagePopUp popup, GoodsOne s)
        {
            this.popup = popup; page = popup.GetComponent<MenuPage>(); CabaretMenuPointer.OwnPage(page); kit = new DeskKit(page, popup.okButton, popup.bodyTextMesh.font); popup.bodyTextMesh.text = ""; popup.bodyTextMesh.raycastTarget = false; card = s.Id; picked = PostcardKind.Shown(s);
            var panel = popup.transform.Find("Panel") as RectTransform; if (panel) { panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, W / panel.localScale.x); panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, H / panel.localScale.y); } var header = page.menuHeader; header.transform.localScale = Vector3.zero;
            layer = new GameObject("Postcard desk", typeof(RectTransform)).GetComponent<RectTransform>(); layer.SetParent(popup.transform, false); layer.anchorMin = layer.anchorMax = new Vector2(.5f, .5f); layer.pivot = new Vector2(0, 1); layer.sizeDelta = new Vector2(W, H); layer.anchoredPosition = new Vector2(-W / 2, H / 2);
            var title = kit.Text("Title", layer, 24, 18, W - 48, 20, 19, Color.white); title.font = header.font; title.text = L.T("НОВОГОДНЯЯ ОТКРЫТКА");
            // As it will be: the picture, and the page with one's words in ink.
            float y = 34; cover = Picture(layer, "Cover", PostcardLook.Picture(picked), 24, y, Cover, Tall, new Rect(0, 0, 1, 1)); Picture(layer, "Page", ShowArt.Sheet("card-inside.jpg", false, true), W - 24 - Cover, y, Cover, Tall, new Rect(.5f, 0, .5f, 1));
            words = new GameObject("Ink", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); words.transform.SetParent(layer, false); var face = FestiveLettering.Face(Treatment.Frost); if (face) words.font = face; words.color = new Color(.09f, .12f, .34f); words.richText = words.parseCtrlCharacters = false; words.raycastTarget = false; words.alignment = TextAlignmentOptions.Midline; words.enableAutoSizing = true; words.fontSizeMin = 7; words.fontSizeMax = 19; words.textWrappingMode = TextWrappingModes.Normal; words.lineSpacing = -18; var wr = words.rectTransform; wr.anchorMin = wr.anchorMax = wr.pivot = new Vector2(0, 1); wr.sizeDelta = new Vector2(Cover * .78f, Tall * .60f); wr.anchoredPosition = new Vector2(W - 24 - Cover * .89f, -(y + Tall * .17f));
            float small = 84, tall = small * 722 / 1024, gap = (W - 48 - 6 * small) / 5, py = y + Tall + 14;
            for (int k = 0; k < PostcardLook.Pictures; k++) { float x = 24 + k * (small + gap); var edge = DeskKit.Box("Picture " + (k + 1), layer, x - 2, py - 2, small + 4, tall + 4, DeskKit.Line); Picture(edge.transform, "It", PostcardLook.Picture(k), 2, 2, small, tall, new Rect(0, 0, 1, 1)); PadSpot.Make(edge.rectTransform); pictures.Add((edge.rectTransform, edge)); }
            float fy = py + tall + 14; field = new DeskField(kit, layer, "Words", L.T("ваши слова"), 24, fy, W - 48 - 62, 24, PostcardKind.Most, _ => Told()) { Window = 74 }; field.Set(PostcardKind.Read(s).words); left = kit.Text("Left", layer, W - 24 - 56, fy + 12, 56, 13, 11, DeskKit.Dim); left.alignment = TextAlignmentOptions.MidlineRight;
            var back = popup.okButton; back.transform.SetParent(layer, false); back.maxWidth = float.PositiveInfinity; back.transform.localScale = Vector3.one * .62f; kit.Place(back, 24, H - 20); DeskKit.Rebind(back, Leave);
            done = kit.Button(layer, L.T("Подписать"), Sign, .62f); kit.Place(done, W - 24 - CabaretPauseMenu.Fit(done, kit.Type) * .62f, H - 20);
            var box = page.GetComponentInChildren<MenuSelectionBox>(true); if (box) box.transform.SetAsLastSibling(); var pad = PadPage.On(popup); pad.Start = () => field.Area; pad.Back = () => { Leave(); return true; }; if (!Pad.On) field.Focus(true); opened = Time.unscaledTime; Told(); Pick(picked);
        }
        void Pick(int k) { picked = k; cover.texture = PostcardLook.Picture(k); for (int i = 0; i < pictures.Count; i++) DeskKit.Tint(pictures[i].edge, i == k ? DeskKit.Gold : DeskKit.Line); }
        string Clean => Titles.Line(field.Value, PostcardKind.Most).TrimEnd();
        void Told() { if (field == null) return; string t = Clean; words.text = t; DeskKit.Say(left, t.Length + " / " + PostcardKind.Most); if (done) DeskKit.Enable(done, t.Length > 0); }
        void Sign() { string t = Clean; if (t.Length == 0) { if (Pad.On) PadMenu.Want(() => field.Area); else field.Focus(true); return; } if (GoodsStage.Mine.Hand is { } s && s.Id == card) Goods.Set((uint)picked, t); Leave(); }
        void Leave() { if (over) return; over = true; if (field != null && DeskField.Typing == field) field.Focus(false); if (Shown == this) Shown = null; if (MenuManager.instance) MenuManager.instance.PageCloseAll(); }
        void Update()
        {
            if (!popup || over) return; var keys = UnityEngine.InputSystem.Keyboard.current; bool ret = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame), typed = field.Focused; field.Frame();
            if (ret && typed && Time.unscaledTime - opened > .25f) { Sign(); return; } int now = -1; for (int k = 0; k < pictures.Count; k++) if (DeskKit.Over(pictures[k].area)) now = k;
            if (now != hover) { hover = now; if (now >= 0) kit.Hover(); } if (now >= 0 && DeskKit.Pressed && now != picked) { Pick(now); kit.Click(); }
        }
        void OnDestroy() { if (field != null && DeskField.Typing == field) field.Focus(false); if (Shown == this) Shown = null; }
    }
}
