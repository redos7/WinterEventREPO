using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    /// What every sheet of the device's picture draws with: one face, and the shapes it has not (EveningShapes), drawn once and
    /// kept: the host's desk has the same hints.
    internal sealed class EveningInk
    {
        readonly int layer; readonly TMP_FontAsset font; readonly Material material; readonly TextMeshProUGUI ruler;
        internal EveningInk(TMP_FontAsset font, Transform home, int layer)
        {
            this.font = font; this.layer = layer; material = font.material;
            // A label of its own, never drawn: it only measures.
            ruler = Label(home); ruler.name = "Ruler"; ruler.enabled = false;
        }
        internal TextMeshProUGUI Label(Transform home)
        {
            var t = Node("Words", home).gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.fontSharedMaterial = material; t.raycastTarget = false; t.richText = false; t.parseCtrlCharacters = false; t.margin = Vector4.zero;
            t.enableAutoSizing = false; t.fontStyle = FontStyles.Normal; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis; return t;
        }
        internal RectTransform Node(string name, Transform home)
        {
            var r = new GameObject(name, typeof(RectTransform)) { layer = layer }.GetComponent<RectTransform>(); r.SetParent(home, false); return r;
        }
        readonly Dictionary<(string, float), float> widths = new();
        /// Width of words at a size, for what stands behind and beside them.
        internal float Measure(string s, float size)
        {
            if (string.IsNullOrEmpty(s)) return 0; if (widths.TryGetValue((s, size), out float w)) return w; if (widths.Count > 600) widths.Clear();
            ruler.fontSize = size; return widths[(s, size)] = ruler.GetPreferredValues(s).x;
        }
        /// How high words get, wrapped into a width.
        internal float Height(string s, float size, float w, float tight) { ruler.fontSize = size; ruler.lineSpacing = tight; ruler.textWrappingMode = TextWrappingModes.Normal; float h = ruler.GetPreferredValues(s, w, 0).y; ruler.textWrappingMode = TextWrappingModes.NoWrap; ruler.lineSpacing = 0; return h; }

        // ---- the shapes, white
        static Sprite star, hollow, frame, arrow; static readonly Sprite[] mice = new Sprite[3];
        internal static Sprite Star => star ? star : star = Shape(96, 96, 400, EveningShapes.Star);
        internal static Sprite Hollow => hollow ? hollow : hollow = Shape(96, 96, 400, EveningShapes.Hollow);
        internal static Sprite Frame => frame ? frame : frame = Shape(352, 240, 800, EveningShapes.Frame);
        internal static Sprite Arrow => arrow ? arrow : arrow = Shape(56, 64, 400, EveningShapes.Arrow);
        internal static Sprite Mouse(int part) => mice[part] ? mice[part] : mice[part] = Shape(120, 168, 800, (x, y) => EveningShapes.Mouse(part, x, y));
        /// All of them, one at a time: so that the first look at the device does not wait for them.
        internal static IEnumerable<Sprite> All() { yield return Star; yield return Hollow; yield return Frame; yield return Arrow; for (int i = 0; i < mice.Length; i++) yield return Mouse(i); }
        /// `inside`: how many pixels a point (0..1) lies within the shape.
        static Sprite Shape(int n, int high, float perUnit, System.Func<float, float, float> inside)
        {
            var tex = new Texture2D(n, high, TextureFormat.RGBA32, true) { name = "Evening shape", wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * high];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, Mathf.Clamp01(.5f + inside((i % n + .5f) / n, (i / n + .5f) / high)));
            tex.SetPixels32(px); tex.Apply(true, true); return Sprite.Create(tex, new Rect(0, 0, n, high), Vector2.one * .5f, perUnit, 0, SpriteMeshType.FullRect);
        }
    }

    /// One sheet of the device's picture: a few labels and plates of its own, kept from one drawing to the next, so that a page
    /// that only moves is not written anew. x from the left, y from the top, in the picture's units; plates lie under words.
    internal sealed class EveningSheet
    {
        readonly EveningInk ink; readonly RectTransform root, under, over; readonly List<TextMeshProUGUI> labels = new(); readonly List<Image> plates = new(); int label, plate; bool shown = true;
        internal EveningSheet(EveningInk ink, string name, Transform home, float w, float h)
        {
            this.ink = ink; root = ink.Node(name, home); Put(root, 0, 0, w, h); under = ink.Node("Plates", root); Put(under, 0, 0, w, h); over = ink.Node("Words", root); Put(over, 0, 0, w, h);
        }
        internal void Show(bool on) { if (shown != on) root.gameObject.SetActive(shown = on); }
        internal void Move(float x) { var p = new Vector2(x, 0); if (root.anchoredPosition != p) root.anchoredPosition = p; }
        internal void Begin() { label = plate = 0; }
        internal void End()
        {
            for (int i = label; i < labels.Count; i++) labels[i].enabled = false;
            for (int i = plate; i < plates.Count; i++) plates[i].enabled = false;
        }
        static void Put(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
        }
        internal void Plate(float x, float y, float w, float h, Color c) => Shape(null, x, y, w, h, c);
        /// A picture of its own, as large as told.
        internal void Picture(Sprite s, float x, float y, float w, float h, Color c) => Shape(s, x, y, w, h, c);
        internal void Star(float x, float y, float r, Color c, bool hollow = false) => Shape(hollow ? EveningInk.Hollow : EveningInk.Star, x - r, y - r, r * 2, r * 2, c);
        internal void Mouse(int part, float x, float y, Color c) => Shape(EveningInk.Mouse(part), x, y, 15, 21, c);
        internal void Frame(float x, float y, Color c) => Shape(EveningInk.Frame, x, y, 44, 30, c);
        internal void Arrow(float x, float y, bool left, Color c) => Shape(EveningInk.Arrow, left ? x + 14 : x, y, 14, 16, c).rectTransform.localScale = new Vector3(left ? -1 : 1, 1, 1);
        Image Shape(Sprite s, float x, float y, float w, float h, Color c)
        {
            if (plate == plates.Count) { var made = ink.Node("Plate", under).gameObject.AddComponent<Image>(); made.raycastTarget = false; plates.Add(made); }
            var p = plates[plate++]; p.enabled = w > 0 && h > 0; p.color = c; if (p.sprite != s) p.sprite = s;
            p.rectTransform.localScale = Vector3.one; Put(p.rectTransform, x, y, w, h); return p;
        }
        TextMeshProUGUI Label(string s, float size, Color c, TextAlignmentOptions how, bool wrap, float tight)
        {
            if (label == labels.Count) labels.Add(ink.Label(over));
            var t = labels[label++]; t.enabled = true; t.fontSize = size; t.color = c; t.alignment = how; t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.lineSpacing = tight; if (t.text != s) t.text = s; return t;
        }
        /// One line of words with its middle at y: by the face's own line, never by the letters that happen to be in it, so that what
        /// stands side by side stands on one base line. What does not fit ends in «…»; nothing gets smaller.
        internal void Text(string s, float x, float y, float w, float size, Color c, TextAlignmentOptions how = TextAlignmentOptions.Left) => Put(Label(s, size, c, how, false, 0).rectTransform, x, y - size, w, size * 2);
        /// Several lines in a box.
        internal void Lines(string s, float x, float y, float w, float h, float size, Color c, TextAlignmentOptions how = TextAlignmentOptions.Left, float tight = 0) => Put(Label(s, size, c, how, true, tight).rectTransform, x, y, w, h);
        internal float Measure(string s, float size) => ink.Measure(s, size);
        internal float Height(string s, float size, float w, float tight = 0) => ink.Height(s, size, w, tight);
    }
}
