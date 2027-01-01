using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // A glass bauble of one's own: chosen at a small desk (form, painting, colour), it bears its owner's name and the year, swings from
    // its ribbon in the hand, and is hung on the great tree outdoors, where it stays (BaubleTree.cs). Thrown it breaks.
    internal sealed class BaubleKind : GoodsKind
    {
        internal const int Plain = 0, Chosen = 1;
        internal BaubleKind() : base(Goods.Bauble, L.T("Ёлочный шар")) { }
        internal override string Line => L.T("с вашим именем: повесить на большую ёлку во дворе");
        internal static string MyName { get { string n = Titles.Line(NativeCabaretClient.NameFor(CabaretNetwork.Actor) ?? "", 64).TrimEnd(); return n.Length == 0 ? TheYear.Word : n; } }
        static GoodsStage Stage => GoodsStage.Instance;
        internal override string Tap(GoodsOne s) => s.Phase == Plain ? L.T("Выбрать шар") : BaubleTree.AtTree(Stage) && BaubleTree.Free(Stage) >= 0 ? L.T("Повесить на ёлку") : null;
        internal override string Note(GoodsOne s) => null;
        internal override bool Throws(GoodsOne s) => s.Phase == Chosen && !BaubleTree.AtTree(Stage);
        internal override string Offer(GoodsOne s) => BaubleTree.AtTree(Stage) || s.Phase == Plain ? null : L.T("Подарить шар");
        internal override bool Does(GoodsOne s) { if (s.Phase == Plain) { BaubleDesk.Open(s); return true; } int seat = BaubleTree.Free(Stage); if (seat >= 0) Goods.Hang(seat); return true; }
        internal override string Near(GoodsStage stage) { int k = BaubleTree.Aimed(stage); return k < 0 || BaubleTree.What(k) != 0 ? null : BaubleTree.Own(k) ? L.T("Снять свой шар") : L.T("Качнуть шар") + " · " + BaubleTree.Whose(k); }
        internal override void DoNear() { int k = BaubleTree.Aimed(Stage); if (k < 0 || BaubleTree.What(k) != 0) return; if (BaubleTree.Own(k)) Goods.Unhang(k); else Goods.Touch(k); }
        internal override bool Heard(GoodsStage stage, GoodsDid d) { if ((d.V & 15) != 3) return false; BaubleTree.Ting(stage, d.Other, (d.V >> 4 & 1) != 0, d.Actor); return true; }
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new BaubleGoods(parent);
        internal override Quaternion Portrait => Quaternion.Euler(3, 14, 0);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = 1, Id = 1, Phase = Chosen, Which = BaubleLook.Pack(0, 2, 0), Words = TheYear.Word };
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh)
        {
            if (d.What != GoodsDid.Burst || !fresh) return; BaubleGoods.Flew.TryGetValue(d.V, out uint which); d.View = new BaubleCrash(stage, d, which); stage.Sound("show_crash", d.At, .5f, Random.Range(.94f, 1.06f));
        }
    }
    internal sealed class BaubleGoods : GoodsView
    {
        /// Where each guest's bauble hung last, and when: from there it goes to its twig.
        internal static readonly Dictionary<int, (Vector3 top, float at)> Last = new(); internal static readonly Dictionary<ulong, uint> Flew = new();
        BaubleLook look; internal BaubleGoods(Transform parent) { Root = new GameObject("Goods bauble"); Root.transform.SetParent(parent, false); }
        internal override void Frame(in GoodsHand h)
        {
            look ??= new BaubleLook(Root.transform, (int)One.Id); float clock = ShowTime.Clock(Stage); uint which = One.Phase == BaubleKind.Plain && h.Actor >= 0 ? BaubleLook.Pack((int)(One.Id % 8), 0, (int)(One.Id % 8)) : One.Which; int cell = One.Phase == BaubleKind.Plain ? -1 : BaubleNames.Cell(One.Words); BaubleNames.Tick();
            if (h.Actor < 0) { look.Draw(3, .02f, h.Grip + Vector3.up * .08f, h.Turn, which, -1, true); return; }
            if (h.Actor == 0) { if (Flew.Count > 200) Flew.Clear(); Flew[One.Id & 0xffffffff] = which; look.Draw(clock, h.Dt, h.Grip, h.Turn, which, cell, true); return; }
            // Held up by its ribbon a little before the face, its name towards whoever holds it.
            var top = h.Grip + h.Body * new Vector3(h.Own ? -.02f : 0, h.Own ? .12f : .16f, .04f); look.Draw(clock, h.Dt, top, h.Own ? h.Body * Quaternion.Euler(0, -10, 0) : h.Body * Quaternion.Euler(0, 180, 0), which, cell); Last[h.Actor] = (top, Time.unscaledTime);
        }
        internal override void Dispose() { look?.Drop(); base.Dispose(); }
    }
    /// Thin glass on a hard floor: some fifty shards that spring, tumble, slide and glitter, the cap that rolls a little way.
    internal sealed class BaubleCrash : GoodsView
    {
        readonly MeshRenderer shards; readonly Transform cap; readonly MaterialPropertyBlock block = new(); readonly Vector3 at, way; readonly float seed;
        internal BaubleCrash(GoodsStage stage, GoodsDid d, uint which)
        {
            Stage = stage; seed = ShowArt.Hash(d.Id % 997); Root = new GameObject("A broken bauble"); Root.transform.SetParent(stage.transform, false); at = d.At + d.Way.normalized * .03f; way = new Vector3(d.Way.x, 0, d.Way.z) * .3f + new Vector3(seed - .5f, 0, ShowArt.Hash(seed * 9) - .5f) * .4f; Root.transform.position = at;
            var paint = ShowArt.Paint("FrostBubble", "bauble in pieces", m => { m.SetTexture("_Frost", ShowArt.Sheet("frost.jpg", true)); m.SetFloat("_Inside", 1); m.enableInstancing = true; }); if (BaubleLook.Hall) paint.SetTexture("_Hall", BaubleLook.Hall); shards = BubbleFlight.Pieces(Root.transform, paint); shards.transform.localScale = Vector3.one * .056f; var hue = BaubleLook.Hues[BaubleLook.Colour(which)]; block.SetColor("_Shard", new Color(hue.r, hue.g, hue.b, 1));
            var c = ShowArt.Part(Root.transform, "Cap", "B cap", BaubleLook.Brass, BaubleLook.Satin); cap = c.transform; c.sharedMaterials = new[] { BaubleLook.Brass };
        }
        internal override void Frame(in GoodsHand h) { }
        internal override void Stand(GoodsDid d, Vector3 eye)
        {
            float t = Stage.Since(d.Start); bool there = t < 5.2f && (at - eye).sqrMagnitude < 30 * 30; if (Root.activeSelf != there) Root.SetActive(there); if (!there) return; float under = d.Way.y > .5f ? .03f : 1.1f; block.SetVector("_State", new Vector4(1, t, seed, 0)); block.SetVector("_Kind", new Vector4(0, 0, under, 0)); block.SetFloat("_T", ShowTime.Clock(Stage)); shards.SetPropertyBlock(block);
            float run = 1 - Mathf.Exp(-t * 2.2f), fall = Mathf.Min(under - .008f, 4.9f * t * t); cap.localPosition = way * run + Vector3.down * fall + Vector3.up * (.03f + .05f * Mathf.Abs(Mathf.Sin(t * 9)) * Mathf.Exp(-t * 4)); cap.localRotation = Quaternion.Euler(90, 0, run * 700); cap.localScale = Vector3.one * (1 - ShowArt.Span(4.2f, 5, t));
        }
    }

    // Which bauble: eight forms, four paintings, eight colours, and the one it will be, turning, with one's name on it.
    internal sealed class BaubleDesk : MonoBehaviour
    {
        const float W = 600, H = 362, Big = 232, Small = 62; const int Cell = 168; static readonly HarmonyLib.AccessTools.FieldRef<MenuManager, MenuPage> Current = HarmonyLib.AccessTools.FieldRefAccess<MenuManager, MenuPage>("currentMenuPage");
        internal static BaubleDesk Shown; MenuPagePopUp popup; MenuPage page; DeskKit kit; RectTransform layer; int form, painting, colour, hover = -1; ulong thing; bool over, dirty = true; float opened; readonly List<(RectTransform area, Image edge, int kind, int value)> choices = new();
        Camera eye; RenderTexture view, sheet; BaubleLook whole, small; Transform studio; readonly List<Light> lamps = new(); static Vector3 Place => Vector3.down * 480;
        internal static void Open(GoodsOne s)
        {
            if (Shown || !MenuManager.instance || !ShowArt.Ready) return; if (!Current(MenuManager.instance)) MenuManager.instance.PageOpen(MenuPageIndex.Escape); MenuManager.instance.PagePopUp(L.T("Ёлочный шар"), Color.white, "", L.T("Назад"), false); var popup = MenuPagePopUp.instance; Shown = popup.gameObject.AddComponent<BaubleDesk>(); Shown.Arrange(popup, s);
        }
        void Arrange(MenuPagePopUp popup, GoodsOne s)
        {
            this.popup = popup; page = popup.GetComponent<MenuPage>(); CabaretMenuPointer.OwnPage(page); kit = new DeskKit(page, popup.okButton, popup.bodyTextMesh.font); popup.bodyTextMesh.text = ""; popup.bodyTextMesh.raycastTarget = false; thing = s.Id; form = (int)(s.Id % 8); colour = (int)(s.Id % 8); painting = 2;
            var panel = popup.transform.Find("Panel") as RectTransform; if (panel) { panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, W / panel.localScale.x); panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, H / panel.localScale.y); } var header = page.menuHeader; header.transform.localScale = Vector3.zero;
            layer = new GameObject("Bauble desk", typeof(RectTransform)).GetComponent<RectTransform>(); layer.SetParent(popup.transform, false); layer.anchorMin = layer.anchorMax = new Vector2(.5f, .5f); layer.pivot = new Vector2(0, 1); layer.sizeDelta = new Vector2(W, H); layer.anchoredPosition = new Vector2(-W / 2, H / 2); var title = kit.Text("Title", layer, 24, 18, W - 48, 20, 19, Color.white); title.font = header.font; title.text = L.T("ШАР НА ЁЛКУ");
            Studio(); float x0 = 24 + Big + 22, y = 40; RawImage Pic(Transform on, Texture t, float x, float yy, float w, float h, Rect uv) { var r = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); r.transform.SetParent(on, false); r.raycastTarget = false; r.texture = t; r.uvRect = uv; var q = r.rectTransform; q.anchorMin = q.anchorMax = q.pivot = new Vector2(0, 1); q.sizeDelta = new Vector2(w, h); q.anchoredPosition = new Vector2(x, -yy); return r; }
            DeskKit.Box("Night", layer, 24, y, Big, Big, new Color(.015f, .03f, .035f, .9f)); Pic(layer, view, 24, y, Big, Big, new Rect(0, 0, 1, 1));
            void Choice(int kind, int value, float x, float yy, float w, float h, Color? fill) { var edge = DeskKit.Box("Choice", layer, x, yy, w, h, DeskKit.Line); if (fill is { } c) DeskKit.Box("Fill", edge.transform, 2, 2, w - 4, h - 4, c); else { DeskKit.Box("Night", edge.transform, 2, 2, w - 4, h - 4, new Color(.02f, .035f, .04f, 1)); int cell = kind == 0 ? value : 8 + value; Pic(edge.transform, sheet, 2, 2, w - 4, h - 4, new Rect(cell % 4 / 4f, 1 - (cell / 4 + 1) / 3f, .25f, 1 / 3f)); } PadSpot.Make(edge.rectTransform); choices.Add((edge.rectTransform, edge, kind, value)); }
            float gap = (W - 24 - x0 - 4 * Small) / 3; for (int k = 0; k < 8; k++) Choice(0, k, x0 + k % 4 * (Small + gap), y + k / 4 * (Small + 8), Small, Small, null); float y2 = y + 2 * (Small + 8) + 8; for (int k = 0; k < 4; k++) Choice(1, k, x0 + k * (Small + gap), y2, Small, Small, null);
            float y3 = y2 + Small + 14, dot = 25, dg = (W - 24 - x0 - 8 * dot) / 7; for (int k = 0; k < 8; k++) { var c = BaubleLook.Hues[k]; Choice(2, k, x0 + k * (dot + dg), y3, dot, dot, new Color(Mathf.Sqrt(c.r), Mathf.Sqrt(c.g), Mathf.Sqrt(c.b), 1)); }
            var who = kit.Text("Whose", layer, 24, y + Big + 14, Big, 14, 12, DeskKit.Dim); who.alignment = TextAlignmentOptions.Center; who.text = L.T("на шаре: ") + BaubleKind.MyName + " · " + TheYear.Word;
            var back = popup.okButton; back.transform.SetParent(layer, false); back.maxWidth = float.PositiveInfinity; back.transform.localScale = Vector3.one * .62f; kit.Place(back, 24, H - 20); DeskKit.Rebind(back, Leave); var done = kit.Button(layer, L.T("Готово"), Take, .62f); kit.Place(done, W - 24 - CabaretPauseMenu.Fit(done, kit.Type) * .62f, H - 20);
            var box = page.GetComponentInChildren<MenuSelectionBox>(true); if (box) box.transform.SetAsLastSibling(); var pad = PadPage.On(popup); pad.Start = () => choices[0].area; pad.Back = () => { Leave(); return true; }; opened = Time.unscaledTime; Mark();
        }
        void Studio()
        {
            studio = new GameObject("Bauble studio").transform; studio.position = Place; const int Layer = 30; eye = new GameObject("Lens").AddComponent<Camera>(); eye.transform.SetParent(studio, false); eye.enabled = false; eye.cullingMask = 1 << Layer; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(.012f, .026f, .030f, 1); eye.nearClipPlane = .05f; eye.farClipPlane = 4; eye.fieldOfView = 24; eye.allowHDR = false; eye.renderingPath = RenderingPath.Forward;
            view = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Bauble" }; sheet = new RenderTexture(Cell * 4, Cell * 3, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Baubles to choose" };
            void Lamp(Vector3 turn, Color c, float power) { var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(studio, false); l.type = LightType.Directional; l.transform.localRotation = Quaternion.Euler(turn); l.color = c; l.intensity = power; l.cullingMask = 1 << Layer; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false; lamps.Add(l); }
            Lamp(new Vector3(38, 28, 0), new Color(1, .93f, .82f), 1.1f); Lamp(new Vector3(-8, -60, 0), new Color(.70f, .84f, 1), .5f); studio.gameObject.layer = Layer; whole = new BaubleLook(studio, 1); small = new BaubleLook(studio, 2); foreach (var t in studio.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }
        void Shoot(RenderTexture to, Rect part, Vector3 aim, float far) { var sun = RenderSettings.sun; bool fog = RenderSettings.fog; RenderSettings.fog = false; foreach (var l in lamps) l.enabled = true; eye.targetTexture = to; eye.rect = part; eye.aspect = 1; eye.transform.localPosition = aim + Vector3.back * far; eye.Render(); eye.targetTexture = null; foreach (var l in lamps) l.enabled = false; RenderSettings.sun = sun; RenderSettings.fog = fog; }
        /// How far each hangs down from the top of its ribbon; all of it is in the picture, the plate with the name as well.
        static readonly float[] Deep = { .204f, .262f, .215f, .208f, .204f, .220f, .203f, .209f }; static Vector3 Aim(int f) => new Vector3(0, -Deep[f] / 2, 0); static float Off(int f) => (Deep[f] / 2 + .010f) / .2126f; // (half of 24 degrees)
        void Sheets()
        {
            dirty = false; whole.Root.SetActive(false); small.Root.SetActive(true); float clock = 3; for (int k = 0; k < 12; k++) { int f = k < 8 ? k : 0; uint v = BaubleLook.Pack(f, k < 8 ? 0 : k - 8, colour); small.Draw(clock, .01f, Place, Quaternion.Euler(0, 12, 0), v, -1, true); Shoot(sheet, new Rect(k % 4 / 4f, 1 - (k / 4 + 1) / 3f, .25f, 1 / 3f), Aim(f), Off(f)); } small.Root.SetActive(false); whole.Root.SetActive(true);
        }
        void Mark() { foreach (var c in choices) DeskKit.Tint(c.edge, c.value == (c.kind == 0 ? form : c.kind == 1 ? painting : colour) ? DeskKit.Gold : DeskKit.Line); }
        void Take() { if (GoodsStage.Mine.Hand is { } s && s.Id == thing) Goods.Set(BaubleLook.Pack(form, painting, colour), ""); Leave(); }
        void Leave() { if (over) return; over = true; if (Shown == this) Shown = null; if (MenuManager.instance) MenuManager.instance.PageCloseAll(); }
        void Update()
        {
            if (!popup || over) return; if (dirty) Sheets(); BaubleNames.Cell(BaubleKind.MyName); BaubleNames.Tick(); float t = Time.unscaledTime - opened; whole.Draw(Time.unscaledTime % 3600, Time.unscaledDeltaTime, Place + Vector3.right * (.004f * Mathf.Sin(t * 1.3f)), Quaternion.Euler(0, 26 * Mathf.Sin(t * .7f), 0), BaubleLook.Pack(form, painting, colour), BaubleNames.Cell(BaubleKind.MyName)); Shoot(view, new Rect(0, 0, 1, 1), Aim(form), Off(form));
            int now = -1; for (int k = 0; k < choices.Count; k++) if (DeskKit.Over(choices[k].area)) now = k; if (now != hover) { hover = now; if (now >= 0) kit.Hover(); } if (now < 0 || !DeskKit.Pressed || t < .2f) return;
            var c = choices[now]; kit.Click(); if (c.kind == 0) form = c.value; else if (c.kind == 1) painting = c.value; else { dirty = colour != c.value; colour = c.value; } whole.Knock(new Vector3(.02f, 0, .03f)); Mark();
        }
        void OnDestroy() { if (Shown == this) Shown = null; whole?.Drop(); small?.Drop(); if (studio) Destroy(studio.gameObject); if (view) { view.Release(); Destroy(view); } if (sheet) { sheet.Release(); Destroy(sheet); } }
    }
}
