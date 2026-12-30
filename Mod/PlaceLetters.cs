using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed class Note
        {
            internal string Text, Title;
            internal Transform Shown;
            internal Renderer Face;
            internal Collider ClearIce;
        }

        readonly RaycastHit[] pageHits = new RaycastHit[8];
        GameObject readingPanel;
        RawImage portrait;
        TextMeshProUGUI readingText, letterTitle;
        Note reading;
        AudioSource rustle;
        float nextRustle;
        TMP_FontAsset LetterFace => FestiveLettering.Face(Treatment.Chalk) ?? font;

        // The three sheets on the lineman's desk share a cone. Aim wins over file
        // order, with a small margin for head movement between adjacent letters.
        void ConsiderPage(Transform eye, Note note, ref Note looked, ref float best)
        {
            if (!note.Shown || string.IsNullOrEmpty(note.Text)) return;
            var to = note.Shown.position - eye.position;
            bool current = note == reading;
            float reach = current ? 2.3f : 2.2f;
            if (to.sqrMagnitude > reach * reach || Vector3.Dot(note.Shown.forward, to) <= 0) return;
            var direction = to.normalized;
            float aim = Vector3.Dot(eye.forward, direction);
            if (aim < (current ? .97437f : .98163f)) return; // 13° to leave, 11° to start
            float score = current ? aim + .001f : aim;
            if (score <= best || !note.Face.enabled || note.Face.forceRenderingOff ||
                !note.Shown.gameObject.activeInHierarchy) return;
            // Stop just short of the desk, board or post supporting the paper.
            int count = Physics.RaycastNonAlloc(eye.position, direction, pageHits, Mathf.Max(0, to.magnitude - .035f),
                                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == pageHits.Length) return;
            for (int i = 0; i < count; i++)
            {
                var c = pageHits[i].collider;
                if (!c || c == note.ClearIce) continue;
                var pc = PlayerController.instance;
                var avatar = PlayerAvatar.instance;
                if (pc && (c == pc.col || c.transform.IsChildOf(pc.transform))) continue;
                if (avatar && c.transform.IsChildOf(avatar.transform)) continue;
                return;
            }
            best = score;
            looked = note;
        }

        void Read(Note note)
        {
            if (note == reading) return;
            reading = note;
            if (note == null)
            {
                if (readingPanel) readingPanel.SetActive(false);
                return;
            }
            if (!readingPanel) MakeReader();
            bool titled = !string.IsNullOrEmpty(note.Title);
            bool photo = photoPaint && note.Face && note.Face.sharedMaterial == photoPaint;
            portrait.gameObject.SetActive(photo);
            if (photo) portrait.texture = photoPaint.mainTexture;
            var inset = new Vector2(photo ? 388 : 44, 29);
            letterTitle.rectTransform.offsetMin = readingText.rectTransform.offsetMin = inset;
            letterTitle.gameObject.SetActive(titled);
            letterTitle.text = note.Title;
            readingText.rectTransform.offsetMax = new Vector2(titled ? -44 : -92, titled ? -61 : -31);
            readingText.text = note.Text;
            readingPanel.SetActive(true);
            if (note.Shown && Time.unscaledTime >= nextRustle)
            {
                nextRustle = Time.unscaledTime + .75f;
                if (!rustle) rustle = Emitter(transform, Vector3.zero, 1.35f, 4);
                rustle.transform.position = note.Shown.position;
                PostSound(rustle, "stall-paper-rustle", .22f);
            }
        }

        void MakeReader()
        {
            readingPanel = new GameObject("Place reading");
            DontDestroyOnLoad(readingPanel);
            var canvas = readingPanel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = readingPanel.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var paper = new GameObject("Paper").AddComponent<RawImage>();
            paper.transform.SetParent(readingPanel.transform, false);
            paper.texture = Stationery(560, 224);
            paper.raycastTarget = false;
            var rt = paper.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, 0);
            rt.anchoredPosition = new Vector2(0, 115);
            rt.sizeDelta = new Vector2(840, 336);
            portrait = new GameObject("Photograph").AddComponent<RawImage>();
            portrait.transform.SetParent(paper.transform, false);
            portrait.raycastTarget = false;
            var print = portrait.rectTransform;
            print.anchorMin = print.anchorMax = print.pivot = new Vector2(0, .5f);
            print.anchoredPosition = new Vector2(36, 0);
            print.sizeDelta = new Vector2(324, 243);

            TextMeshProUGUI Ink(string name, TMP_FontAsset face, Color colour)
            {
                var text = new GameObject(name).AddComponent<TextMeshProUGUI>();
                text.transform.SetParent(paper.transform, false);
                if (face) text.font = face;
                text.raycastTarget = false;
                text.color = colour;
                text.alignment = TextAlignmentOptions.TopLeft;
                var tr = text.rectTransform;
                tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
                tr.offsetMin = new Vector2(44, 29); tr.offsetMax = new Vector2(-92, -25);
                return text;
            }
            letterTitle = Ink("Postmark", FestiveLettering.Face(Treatment.Enamel) ?? font, new Color(.48f, .16f, .10f));
            letterTitle.fontStyle = FontStyles.UpperCase;
            letterTitle.fontSize = 22;
            letterTitle.characterSpacing = 4;
            readingText = Ink("Text", LetterFace, new Color(.16f, .105f, .075f));
            readingText.enableAutoSizing = true;
            readingText.fontSizeMin = 15;
            readingText.fontSizeMax = 31;
        }

        // A faint fold, ruled edge and the star seal from the missing dispatch.
        // One sheet shared by all the desks, one wide version for the reader.
        Texture2D Stationery(int width, int height)
        {
            bool wide = width > height;
            int edge = wide ? 7 : 4;
            float radius = wide ? 17 : 10;
            var pixels = new Color32[width * height];
            var random = new System.Random(23);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int margin = Mathf.Min(Mathf.Min(x, width-1-x), Mathf.Min(y, height-1-y));
                float grain = (float)random.NextDouble() * .035f;
                float fold = Mathf.Abs(y - height * .5f) < 1 ? .05f : 0;
                var colour = Color.Lerp(new Color(.78f,.60f,.38f), new Color(.98f,.925f,.79f),
                    Mathf.Clamp01(margin / 17f) * .85f + .15f - grain - fold);
                if (margin == edge || margin == edge+3) colour = new Color(.69f,.45f,.23f);
                float u = (x - (width - edge - radius - 10)) / radius;
                float v = (y - (wide ? height - edge - radius - 6 : edge + radius + 5)) / radius;
                float d = u*u + v*v;
                if (d < 1)
                {
                    float angle = Mathf.Repeat(Mathf.Atan2(u,v) + Mathf.PI/5, 2*Mathf.PI/5) - Mathf.PI/5;
                    bool star = Mathf.Sqrt(d) * Mathf.Sin(Mathf.PI/10 + Mathf.Abs(angle)) < .21f;
                    colour = star || (d > .62f && d < .73f) ? new Color(1,.80f,.44f) : new Color(.59f,.12f,.085f);
                }
                pixels[y*width+x] = colour;
            }
            var texture = new Texture2D(width,height,TextureFormat.RGBA32,!wide)
                { name = "Star post stationery", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(!wide,true);
            owned.Add(texture);
            return texture;
        }
    }
}
