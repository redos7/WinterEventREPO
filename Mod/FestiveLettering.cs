using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

namespace StarlightCabaret
{
    // The estate's New Year lettering (2.25). Not one face for every board but a small family of eight treatments, each for the kind
    // of place it hangs in, all of one winter evening: an enamel station plate, a carved folk board, painted planks, gilt on dark
    // glass, frosted ice, a cabaret marquee in bulbs, a chalk slate and an iced gingerbread plaque. Each board is built out of the
    // estate's own materials (oak, walnut, brass, petrol enamel, fresh snow, fir...) with its ornament - a fir sprig, a star, a
    // snowflake, a bell with a bow, icicles, candy - and every sign is seeded by its name, so no two are quite alike (board shape,
    // a hand-set wobble of the letters, which ornament where) while every player sees the same one.
    //
    // The type: eight OFL fonts with full Cyrillic (Mod/FestiveFonts, LICENSES.txt there), embedded in the DLL, written once to the
    // game's cache folder and turned into dynamic SDF font assets at runtime (no editor at build time). Should that fail, the game's
    // own face is used, as before.
    //
    // Use: Letter(...) for lettering alone on a surface someone else made; Sign(...) / a Batch for lettering on its own board
    // (a Batch bakes many boards into one mesh: one draw per material for all of them).
    internal enum Treatment { Enamel, Carved, Painted, Gilt, Frost, Marquee, Chalk, Gingerbread, Waymark }

    internal enum Ornament { None, Sprig, Star, Snowflake, Bell, Icicles, Candy, Bulbs }

    internal static class FestiveLettering
    {
        // ---- faces ------------------------------------------------------------------------------------------------------------
        sealed class Style
        {
            internal string File; internal int Atlas = 512; internal Color Face, Outline, Echo; internal float OutlineWidth, Dilate, Softness;
            internal float Spacing, Wobble, Lift; internal Vector2 EchoShift; internal float EchoDilate, EchoSoft; internal bool Title; internal string Grain;
            internal float LineSpacing;
        }
        static readonly Dictionary<Treatment, Style> Styles = new Dictionary<Treatment, Style>
        {
            // White enamel letters, wide set, dead straight.
            [Treatment.Enamel] = new Style { File = "PT_Sans-Narrow-Web-Bold.ttf", Atlas = 1024, Face = new Color(.97f, .95f, .90f), Outline = new Color(.05f, .07f, .09f, .9f), OutlineWidth = .08f, Spacing = 9f, Echo = new Color(0, 0, 0, .55f), EchoShift = new Vector2(.012f, -.016f), EchoDilate = .1f, EchoSoft = .25f },
            // Cut into honey wood: dark letters with a light lip under them.
            [Treatment.Carved] = new Style { File = "RuslanDisplay-Regular.ttf", Face = new Color(1f, .86f, .56f), Outline = new Color(.42f, .22f, .07f, 1), OutlineWidth = .1f, Spacing = 4f, Wobble = .8f, Lift = .015f, Echo = new Color(.06f, .02f, 0f, .8f), EchoShift = new Vector2(.006f, -.012f), EchoDilate = .12f, EchoSoft = .1f },
            // Signwriter's cream on dark planks, red keyline, the hand a little unsteady.
            [Treatment.Painted] = new Style { File = "Lobster-Regular.ttf", Face = new Color(.98f, .91f, .74f), Outline = new Color(.55f, .08f, .06f, 1), OutlineWidth = .16f, Spacing = 1.5f, Wobble = 2.2f, Lift = .035f, Echo = new Color(0, 0, 0, .6f), EchoShift = new Vector2(.014f, -.02f), EchoDilate = .2f, EchoSoft = .3f, Title = true },
            // Gold leaf on black glass, with a warm halo and a glitter in the gold.
            [Treatment.Gilt] = new Style { File = "YesevaOne-Regular.ttf", Face = new Color(1f, .83f, .44f), Outline = new Color(.45f, .27f, .05f, 1), OutlineWidth = .1f, Spacing = 5f, Echo = new Color(1f, .62f, .18f, .35f), EchoDilate = .55f, EchoSoft = .8f, Grain = "glitter" },
            // Etched into ice: pale blue-white, a cold glow, hoar on the strokes.
            [Treatment.Frost] = new Style { File = "MarckScript-Regular.ttf", Atlas = 512, Face = new Color(.96f, .99f, 1f), Outline = new Color(.40f, .68f, .98f, 1), OutlineWidth = .07f, Dilate = .26f, Spacing = 2f, Wobble = .6f, Echo = new Color(.45f, .78f, 1f, .45f), EchoDilate = .6f, EchoSoft = .85f, Title = true, Grain = "frost" },
            // The cabaret's marquee: warm white capitals in a ring of bulbs, glowing.
            [Treatment.Marquee] = new Style { File = "PlayfairDisplaySC-Bold.ttf", Face = new Color(1f, .96f, .86f), Outline = new Color(.85f, .38f, .08f, 1), OutlineWidth = .12f, Spacing = 6f, Echo = new Color(1f, .55f, .15f, .5f), EchoDilate = .6f, EchoSoft = .9f, LineSpacing = -18f },
            // Chalk on a slate: off-white, grainy, a hand on a board.
            [Treatment.Chalk] = new Style { File = "Neucha.ttf", Atlas = 1024, Face = new Color(.95f, .95f, .90f), Outline = new Color(.93f, .93f, .88f, .45f), OutlineWidth = .08f, Dilate = .08f, Softness = .03f, Spacing = 1f, Wobble = .9f, Lift = .02f, Grain = "chalk" },
            // Piped icing on a gingerbread plaque.
            [Treatment.Gingerbread] = new Style { File = "Pacifico-Regular.ttf", Face = new Color(1f, .99f, .96f), Outline = new Color(.93f, .55f, .62f, 1), OutlineWidth = .1f, Dilate = .12f, Spacing = 1f, Wobble = 1.6f, Lift = .03f, Echo = new Color(.22f, .10f, .03f, .7f), EchoShift = new Vector2(.008f, -.012f), EchoDilate = .25f, EchoSoft = .2f, Title = true },
            // A signpost's plain painted words: one flat muted colour, thin strokes, no outline, shadow or glow, dead straight.
            [Treatment.Waymark] = new Style { File = "PT_Sans-Narrow-Web-Bold.ttf", Atlas = 1024, Face = new Color(.86f, .77f, .60f), Outline = new Color(0, 0, 0, 0), Dilate = -.14f, Spacing = 3f },
        };
        static readonly Dictionary<string, TMP_FontAsset> faces = new Dictionary<string, TMP_FontAsset>();
        static readonly Dictionary<Treatment, (Material face, Material echo)> materials = new Dictionary<Treatment, (Material, Material)>();
        static readonly Dictionary<string, Texture2D> grains = new Dictionary<string, Texture2D>();
        static TMP_FontAsset game; static bool gameLooked;
        internal static int FontsLoaded => faces.Values.Count(f => f);
        internal static string LastProblem { get; private set; }

        static TMP_FontAsset GameFace()
        {
            if (!gameLooked || !game) { gameLooked = true;
                // (The one most of the game's words are set in: the first that came was another one in every game.)
                game = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t => t.font).Where(f => f && !f.name.StartsWith("Festive ", StringComparison.Ordinal)).GroupBy(f => f).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.name, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();
            }
            return game;
        }

        /// The treatment's face, made on first use (null: the game's face is used instead).
        internal static TMP_FontAsset Face(Treatment t)
        {
            var file = Styles[t].File;
            if (faces.TryGetValue(file, out var have) && have) return have;
            TMP_FontAsset made = null;
            try
            {
                var dir = Path.Combine(Application.temporaryCachePath, "StarlightCabaret", "fonts"); Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, file);
                using (var source = typeof(FestiveLettering).Assembly.GetManifestResourceStream("FestiveFonts." + file))
                {
                    if (source == null) throw new FileNotFoundException("embedded " + file);
                    var bytes = new byte[source.Length]; int read = 0; while (read < bytes.Length) { int n = source.Read(bytes, read, bytes.Length - read); if (n <= 0) break; read += n; }
                    if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length) File.WriteAllBytes(path, bytes);
                }
                // A Font made from a path reads the file itself (Font(string) with a directory in it); TMP's dynamic atlas renders from it.
                var source2 = new Font(path) { name = Path.GetFileNameWithoutExtension(file) };
                made = TMP_FontAsset.CreateFontAsset(source2, 72, 9, GlyphRenderMode.SDFAA, Styles[t].Atlas, Styles[t].Atlas, AtlasPopulationMode.Dynamic, true);
                if (!made) throw new InvalidOperationException("TMP made no font asset of " + file);
                made.name = "Festive " + Path.GetFileNameWithoutExtension(file);
                var fallback = GameFace(); if (fallback) { made.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback }; }
                var sdf = Shader.Find("TextMeshPro/Distance Field"); if (sdf && made.material) made.material.shader = sdf;
            }
            catch (Exception e) { LastProblem = file + ": " + e.GetType().Name + " " + e.Message; Debug.LogWarning("[Starlight Cabaret] FestiveLettering: " + LastProblem); made = null; }
            faces[file] = made;
            return made;
        }

        /// (2.34.40) A treatment's face, shader and material made ahead, a piece a frame: at first use they were 0.5 s in
        /// one go (the join window's title at the click, the hall's boards behind the loading screen).
        internal static System.Collections.IEnumerator WarmUp(params Treatment[] which)
        {
            _ = Alive; yield return null;
            foreach (var t in which)
            {
                TMP_FontAsset font = null;
                try { font = Face(t); } catch (Exception) { }
                yield return null;
                if (font) try { Materials(t, font); } catch (Exception) { }
                yield return null;
            }
        }
        /// (2.34.40) Letters rasterised into a face's atlas ahead, a few a frame: the first text that needs them would
        /// otherwise wait for them all (the join window: 0.3 s in the click's second frame).
        internal static System.Collections.IEnumerator WarmLetters(Treatment? t, params string[] texts)
        {
            TMP_FontAsset font = null;
            try { font = t.HasValue ? Face(t.Value) : GameFace(); } catch (Exception) { }
            if (!font) yield break;
            int made = 0;
            foreach (char c in new HashSet<char>(string.Concat(texts)))
            {
                if (char.IsWhiteSpace(c)) continue;
                try { font.HasCharacter(c, true, true); } catch (Exception) { yield break; }
                if (++made % 4 == 0) yield return null;
            }
        }
        static Texture2D Grain(string kind)
        {
            if (kind == null) return null;
            if (grains.TryGetValue(kind, out var have) && have) return have;
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Lettering grain " + kind, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N]; uint s = 0x9E3779B9u ^ (uint)kind.Length * 7919u;
            float R() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / (float)0xFFFFFF; }
            for (int i = 0; i < px.Length; i++)
            {
                float v;
                switch (kind)
                {
                    case "chalk": { float r = R(); v = r < .13f ? .45f + .3f * R() : .9f + .1f * R(); break; }                 // dry patches in the chalk
                    case "glitter": { float r = R(); v = r > .985f ? 1.45f : .82f + .14f * Mathf.Sin(i % N * .19f + i / N * .07f); break; } // leaf with sparks
                    default: { float r = R(); v = r > .97f ? 1.3f : .86f + .1f * R(); break; }                                     // hoar
                }
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v / 1.5f * 255f), 0, 255); px[i] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px); tex.Apply(true, true); grains[kind] = tex; return tex;
        }

        // The lettering shader's effect per treatment (LetteringText.shader: 0 enamel sheen, 1 carved relief with a fire's flicker, 2 the
        // brush in the paint, 3 a glint running along the gilt, 4 hoar sparkle and a breathing cold glow, 5 the marquee's pulsing glow,
        // 6 chalk grain and pressure, 7 piped icing in relief with sugar).
        static readonly Dictionary<Treatment, int> Effect = new Dictionary<Treatment, int> { [Treatment.Enamel] = 0, [Treatment.Carved] = 1, [Treatment.Painted] = 2, [Treatment.Gilt] = 3, [Treatment.Frost] = 4, [Treatment.Marquee] = 5, [Treatment.Chalk] = 6, [Treatment.Gingerbread] = 7, [Treatment.Waymark] = 0 };
        /// Whether lettering is drawn by the lettering shader (its shadow, lip or glow is then the shader's, not a second text).
        internal static bool Alive => LetteringFx.Available;
        static (Material face, Material echo) Materials(Treatment t, TMP_FontAsset font)
        {
            if (materials.TryGetValue(t, out var have) && have.face && have.face.mainTexture == font.atlasTexture) return have;
            var st = Styles[t]; var baseMaterial = font.material;
            if (Alive && LetteringFx.TextShader)
            {
                var m = new Material(baseMaterial) { name = "Lettering " + t, shader = LetteringFx.TextShader };
                m.SetFloat("_Fx", Effect[t]); m.SetFloat("_FxStrength", t == Treatment.Waymark ? 0 : 1);
                m.SetColor("_FaceColor", Color.white); m.SetColor("_OutlineColor", st.Outline); m.SetFloat("_OutlineWidth", st.OutlineWidth); m.SetFloat("_FaceDilate", st.Dilate + st.OutlineWidth * .5f); m.SetFloat("_OutlineSoftness", st.Softness);
                var g = Grain(st.Grain); if (g) { m.SetTexture("_FaceTex", g); m.SetTextureScale("_FaceTex", new Vector2(2.3f, 2.3f)); }
                // relief (carved, gilt, icing): TMP's bevel properties drive the shader's normal from the distance field
                m.SetFloat("_Bevel", t == Treatment.Gingerbread ? .7f : .5f); m.SetFloat("_BevelWidth", t == Treatment.Carved ? .12f : .08f); m.SetFloat("_BevelRoundness", t == Treatment.Gingerbread ? .9f : .4f); m.SetFloat("_BevelOffset", 0); m.SetFloat("_BevelClamp", 0);
                m.SetFloat("_ShaderFlags", t == Treatment.Gingerbread ? 1 : 0);
                if (st.Echo.a > 0)
                {
                    // the echo of pass 1 (a shadow, a lip, a halo) as the distance field's underlay: no second text object
                    m.EnableKeyword("UNDERLAY_ON"); m.SetColor("_UnderlayColor", st.Echo);
                    m.SetFloat("_UnderlayOffsetX", Mathf.Clamp(st.EchoShift.x * 22f, -1, 1)); m.SetFloat("_UnderlayOffsetY", Mathf.Clamp(st.EchoShift.y * 22f, -1, 1));
                    m.SetFloat("_UnderlayDilate", Mathf.Clamp(st.EchoDilate * .8f, -1, 1)); m.SetFloat("_UnderlaySoftness", Mathf.Clamp(st.EchoSoft * .7f, 0, 1));
                }
                if (t == Treatment.Frost || t == Treatment.Marquee)
                {
                    m.EnableKeyword("GLOW_ON"); var gc = st.Echo; gc.a = t == Treatment.Frost ? .55f : .6f; m.SetColor("_GlowColor", gc);
                    m.SetFloat("_GlowOffset", 0); m.SetFloat("_GlowInner", .05f); m.SetFloat("_GlowOuter", t == Treatment.Frost ? .35f : .45f); m.SetFloat("_GlowPower", .8f);
                }
                try { ShaderUtilities.UpdateShaderRatios(m); } catch (Exception) { }
                materials[t] = (m, null); return (m, null);
            }
            var face = new Material(baseMaterial) { name = "Lettering " + t };
            face.SetColor("_FaceColor", Color.white);   // the colour is the text's own (vertex) colour, so signs of one treatment can differ in tint
            face.SetColor("_OutlineColor", st.Outline); face.SetFloat("_OutlineWidth", st.OutlineWidth); face.SetFloat("_FaceDilate", st.Dilate + st.OutlineWidth * .5f); face.SetFloat("_OutlineSoftness", st.Softness);
            var grain = Grain(st.Grain); if (grain && face.HasProperty("_FaceTex")) { face.SetTexture("_FaceTex", grain); face.SetTextureScale("_FaceTex", new Vector2(2.3f, 2.3f)); }
            // The face material's padding grows with its outline; TMP reads the ratios from the material.
            try { ShaderUtilities.UpdateShaderRatios(face); } catch (Exception) { }
            Material echo = null;
            if (st.Echo.a > 0)
            {
                echo = new Material(baseMaterial) { name = "Lettering " + t + " echo" };
                echo.SetColor("_FaceColor", Color.white); echo.SetFloat("_FaceDilate", Mathf.Clamp(st.EchoDilate + st.Dilate, -1, 1)); echo.SetFloat("_OutlineWidth", 0); echo.SetFloat("_OutlineSoftness", st.EchoSoft);
                try { ShaderUtilities.UpdateShaderRatios(echo); } catch (Exception) { }
            }
            materials[t] = (face, echo); return (face, echo);
        }

        // ---- lettering ----------------------------------------------------------------------------------------------------------
        /// A stable seed for a sign's name (the same on every machine).
        internal static int Seed(string id) { unchecked { uint h = 2166136261; foreach (char c in id ?? "") { h ^= c; h *= 16777619; } return (int)(h & 0x7FFFFFFF); } }
        static float Hash(int seed, int i, int salt) { unchecked { uint h = (uint)seed * 747796405u + (uint)i * 2891336453u + (uint)salt * 1181783497u; h ^= h >> 16; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16; return (h & 0xFFFFFF) / (float)0xFFFFFF; } }

        /// Title case for the script faces ("ЗИМНЯЯ ЛАВКА" -> "Зимняя лавка"); other text as it is.
        internal static string Cased(Treatment t, string text)
        {
            if (!Styles[t].Title || string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0) return text;
            if (text.Any(char.IsLower)) return text;
            var lower = text.ToLowerInvariant().ToCharArray(); bool start = true;
            for (int i = 0; i < lower.Length; i++) { if (char.IsLetter(lower[i])) { if (start) lower[i] = char.ToUpperInvariant(lower[i]); start = false; } else if (lower[i] == '\n') start = true; }
            return new string(lower);
        }

        // The venue and the parked coaches are built inactive. Let TMP run Awake before parenting:
        // otherwise it replaces our metre-sized layout with its defaults when the parent first appears.
        internal static TextMeshPro WorldText(Transform parent, string name)
        {
            var text = new GameObject(name).AddComponent<TextMeshPro>();
            text.transform.SetParent(parent, false);
            return text;
        }

        /// Lettering of one treatment in a box `size` (metres) centred on its object, facing the object's -z (as TextMeshPro does).
        /// Keeps the object's name (probes find lettering by name). The echo (shadow, lip or glow) is a child that follows the text.
        internal static TextMeshPro Letter(Transform parent, string name, Treatment t, int seed, Vector2 size, string text, float maxSize = 40f, Color? tint = null)
        {
            var st = Styles[t];
            var tmp = WorldText(parent, name); var font = Face(t) ?? GameFace(); if (font) tmp.font = font;
            tmp.rectTransform.sizeDelta = size; tmp.alignment = TextAlignmentOptions.Center; tmp.enableAutoSizing = true; tmp.fontSizeMin = .2f; tmp.fontSizeMax = maxSize;
            tmp.color = tint ?? st.Face; tmp.richText = true; tmp.textWrappingMode = TextWrappingModes.NoWrap; tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.characterSpacing = st.Spacing; tmp.lineSpacing = st.LineSpacing; tmp.margin = Vector4.zero;
            Restyle(tmp, t, seed, false);
            tmp.text = Cased(t, text);
            return tmp;
        }

        /// Put an existing text (anyone's, 3D or UI) into a treatment: its face, material, spacing and hand, and for 3D text its echo.
        /// Keeps the text, its size, layout and (unless `colour`) its colour. False if the festive face could not be made (text untouched).
        internal static bool Restyle(TMP_Text text, Treatment t, int seed, bool colour = true)
        {
            var font = Face(t); if (!text || font == null) return false;
            var st = Styles[t]; var (face, echoMaterial) = Materials(t, font);
            text.font = font; text.fontSharedMaterial = face; text.characterSpacing = st.Spacing; if (st.LineSpacing != 0) text.lineSpacing = st.LineSpacing;
            if (colour) text.color = st.Face;
            TextMeshPro echo = null;
            if (echoMaterial && text is TextMeshPro solid && !solid.transform.Find("Lettering echo"))
            {
                var size = solid.rectTransform.sizeDelta;
                echo = WorldText(solid.transform, "Lettering echo");
                float scale = Mathf.Max(.05f, size.y); echo.transform.localPosition = new Vector3(st.EchoShift.x * scale * 2, st.EchoShift.y * scale * 2, .004f);
                echo.font = font; echo.fontSharedMaterial = echoMaterial; echo.rectTransform.sizeDelta = size; echo.alignment = solid.alignment;
                echo.enableAutoSizing = false; echo.color = st.Echo; echo.overrideColorTags = true; echo.richText = solid.richText; echo.textWrappingMode = solid.textWrappingMode; echo.overflowMode = TextOverflowModes.Overflow;
                echo.characterSpacing = st.Spacing; echo.lineSpacing = solid.lineSpacing; echo.margin = solid.margin;
                var er = echo.GetComponent<MeshRenderer>(); er.sortingOrder = 1; er.shadowCastingMode = ShadowCastingMode.Off;
                var mr = solid.GetComponent<MeshRenderer>(); mr.sortingOrder = 2; mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            var hand = text.GetComponent<LetteringHand>() ?? text.gameObject.AddComponent<LetteringHand>(); hand.Set(text, echo, seed, st.Wobble, st.Lift); hand.Chalk = t == Treatment.Chalk && Alive;
            return true;
        }

        // The letterer's hand: each letter turned and lifted a little, seeded per sign and letter; the echo copies the text, its size and
        // its wrapping, and gets the same hand.
        internal sealed class LetteringHand : MonoBehaviour
        {
            TMP_Text text; TextMeshPro echo; int seed; float wobble, lift; bool hooked;
            // Chalk (2.25 pass 2): when a board's words change (a room taken, a team's name), the old words are wiped with a smudge and
            // the new ones written on, letter by letter, as a hand would; a timer's digits ticking over are not rewritten.
            internal bool Chalk; string shown; float writeAt = -100, writeFor = 1; TextMeshPro ghost; float ghostAt = -100;
            internal static int Writes { get; private set; }
            internal bool Writing => Time.time - writeAt < writeFor + .1f;
            internal void Set(TMP_Text text, TextMeshPro echo, int seed, float wobble, float lift)
            {
                this.text = text; this.echo = echo; this.seed = seed; this.wobble = wobble; this.lift = lift;
                if (!hooked) { text.OnPreRenderText += Shape; if (echo) echo.OnPreRenderText += Shape; hooked = true; }
            }
            void OnDestroy() { if (text) text.OnPreRenderText -= Shape; if (echo) echo.OnPreRenderText -= Shape; if (ghost) ghost.OnPreRenderText -= Wipe; }
            static string Gist(string s) => s == null ? null : new string(s.Where(c => !char.IsDigit(c) && c != ':').ToArray());
            void LateUpdate()
            {
                if (Chalk && text)
                {
                    string now = text.text;
                    if (now != shown)
                    {
                        if (shown != null && Gist(now) != Gist(shown) && text.isActiveAndEnabled) Begin(shown);
                        shown = now;
                    }
                    if (Writing || (ghost && Time.time - ghostAt < .8f)) { text.SetVerticesDirty(); if (ghost) ghost.SetVerticesDirty(); }
                    else if (ghost && ghost.enabled) ghost.enabled = false;
                }
                if (!echo || !text) return;
                if (echo.text != text.text) echo.text = text.text;
                if (Mathf.Abs(echo.fontSize - text.fontSize) > 1e-4f) echo.fontSize = text.fontSize;
                if (echo.textWrappingMode != text.textWrappingMode) echo.textWrappingMode = text.textWrappingMode;
                if (echo.rectTransform.sizeDelta != text.rectTransform.sizeDelta) echo.rectTransform.sizeDelta = text.rectTransform.sizeDelta;
                if (echo.enabled != text.enabled) echo.enabled = text.enabled;
            }
            // A timed result needs the whole line visible from the first frame.
            internal void RevealNow()
            {
                if (!Chalk || !text) return;
                shown = text.text;
                writeAt = ghostAt = -100;
                if (ghost) ghost.enabled = false;
                text.SetVerticesDirty();
            }
            void Begin(string old)
            {
                Writes++;
                int letters = (Gist(text.text) ?? "").Count(char.IsLetterOrDigit);
                writeAt = Time.time + .45f; writeFor = Mathf.Clamp(letters * .055f, .6f, 1.8f);
                if (text is TextMeshPro solid && !string.IsNullOrEmpty(old))
                {
                    if (!ghost)
                    {
                        var g = new GameObject("Lettering smudge"); g.transform.SetParent(solid.transform, false); g.transform.localPosition = new Vector3(0, 0, .001f);
                        ghost = g.AddComponent<TextMeshPro>(); ghost.OnPreRenderText += Wipe;
                        var r = g.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    ghost.font = solid.font; ghost.fontSharedMaterial = solid.fontSharedMaterial; ghost.rectTransform.sizeDelta = solid.rectTransform.sizeDelta; ghost.alignment = solid.alignment;
                    ghost.enableAutoSizing = false; ghost.fontSize = solid.fontSize; ghost.color = solid.color; ghost.richText = solid.richText; ghost.textWrappingMode = solid.textWrappingMode; ghost.overflowMode = solid.overflowMode;
                    ghost.characterSpacing = solid.characterSpacing; ghost.lineSpacing = solid.lineSpacing; ghost.margin = solid.margin; ghost.text = old; ghost.enabled = true; ghostAt = Time.time;
                }
            }
            // The old words under a sweep of the duster: left to right they smear sideways and down and fade to a grey haze.
            void Wipe(TMP_TextInfo info)
            {
                float p = Mathf.Clamp01((Time.time - ghostAt) / .55f);
                var b = info.textComponent.bounds; float x0 = b.min.x, x1 = b.max.x, front = Mathf.Lerp(x0 - .1f, x1 + .3f, p);
                for (int i = 0; i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i]; if (!c.isVisible) continue;
                    var mi = info.meshInfo[c.materialReferenceIndex]; int v = c.vertexIndex; if (mi.vertices == null || v + 3 >= mi.vertices.Length) continue;
                    float mid = (mi.vertices[v].x + mi.vertices[v + 2].x) * .5f; float gone = Mathf.Clamp01((front - mid) / .25f);
                    for (int k = 0; k < 4; k++) { mi.vertices[v + k] += new Vector3(gone * .06f * (k >= 2 ? 1.6f : 1), -gone * .015f, 0); var col = mi.colors32[v + k]; col.a = (byte)(col.a * (1 - gone) * (1 - gone)); mi.colors32[v + k] = col; }
                }
            }
            void Shape(TMP_TextInfo info)
            {
                float progress = Chalk ? (Time.time - writeAt) / writeFor : 2;
                if (wobble <= 0 && lift <= 0 && progress >= 1.05f) return;
                int visible = 0; for (int i = 0; i < info.characterCount; i++) if (info.characterInfo[i].isVisible) visible++;
                int nth = 0;
                for (int i = 0; i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i]; if (!c.isVisible) continue;
                    var verts = info.meshInfo[c.materialReferenceIndex].vertices; int v = c.vertexIndex; if (verts == null || v + 3 >= verts.Length) continue;
                    float h = (c.ascender - c.descender);
                    float angle = (Hash(seed, i, 1) * 2 - 1) * wobble, up = (Hash(seed, i, 2) * 2 - 1) * lift * h;
                    var mid = (verts[v] + verts[v + 2]) * .5f; var turn = Quaternion.Euler(0, 0, angle);
                    for (int k = 0; k < 4; k++) verts[v + k] = mid + turn * (verts[v + k] - mid) + new Vector3(0, up, 0);
                    if (progress < 1.05f)
                    {
                        // written on: each letter's left edge first, then its right, one after another
                        var cols = info.meshInfo[c.materialReferenceIndex].colors32; float at = progress * (visible + 1.5f) - nth;
                        float left = Mathf.Clamp01(at * 1.6f), right = Mathf.Clamp01(at * 1.6f - .6f);
                        for (int k = 0; k < 4; k++) { var col = cols[v + k]; col.a = (byte)(col.a * (k < 2 ? left : right)); cols[v + k] = col; }
                    }
                    nth++;
                }
            }
        }

        // ---- boards -------------------------------------------------------------------------------------------------------------
        /// Finger and FingerLeft: a signpost's board, its point to the reader's right or left.
        internal enum Shape { Plate, Rounded, Arch, Oval, Banner, Planks, Scallop, Cut, Finger, FingerLeft }

        internal sealed class SignSpec
        {
            internal string Id; internal Treatment T; internal string Text; internal Vector3 At; internal Vector3 Normal; internal float Width, Height;
            internal bool Outdoors; internal float Rods; internal Shape? Board; internal Ornament? Deco; internal Color? Tint; internal string BoardMaterial, RimMaterial;
            internal float MaxSize = 40f; internal bool Wrap; internal float TextScale = 1f; internal float Depth = .05f;
            /// A station lamp over the board (default: an enamel plate out of doors).
            internal bool? Lamp;
        }

        // The materials boards are made of: the estate's own where it has them, else a plain lit colour.
        static readonly Dictionary<string, Color> Fallback = new Dictionary<string, Color>
        {
            ["Walnut"] = new Color(.24f, .14f, .08f), ["Chestnut"] = new Color(.38f, .19f, .09f), ["Oak"] = new Color(.55f, .38f, .22f), ["OakLight"] = new Color(.72f, .56f, .36f), ["Honey"] = new Color(.80f, .56f, .26f),
            ["Petrol"] = new Color(.05f, .22f, .26f), ["Wine"] = new Color(.36f, .04f, .08f), ["Ink"] = new Color(.06f, .08f, .16f), ["Ivory"] = new Color(.90f, .86f, .76f), ["Pearl"] = new Color(.92f, .92f, .90f),
            ["Brass"] = new Color(.78f, .60f, .28f), ["Iron"] = new Color(.18f, .18f, .19f), ["Fresh snow"] = new Color(.95f, .97f, 1f), ["Ice blue"] = new Color(.62f, .80f, .92f), ["Glacier glass"] = new Color(.55f, .75f, .85f),
            ["Station night glass"] = new Color(.03f, .04f, .06f), ["Fir"] = new Color(.08f, .26f, .12f), ["PineTips"] = new Color(.18f, .40f, .18f), ["Cranberry"] = new Color(.62f, .05f, .10f), ["Berry"] = new Color(.75f, .06f, .12f),
            ["Star"] = new Color(1f, .85f, .45f), ["Filament honey"] = new Color(1f, .78f, .42f), ["Coffee"] = new Color(.34f, .19f, .08f), ["Midnight"] = new Color(.04f, .05f, .10f), ["Emerald"] = new Color(.05f, .45f, .22f),
            ["Ruby"] = new Color(.7f, .05f, .12f), ["Frost tips"] = new Color(.85f, .93f, 1f), ["Ice edge"] = new Color(.80f, .92f, 1f), ["Slate"] = new Color(.11f, .13f, .14f), ["Black glass"] = new Color(.025f, .03f, .04f), ["Night ice"] = new Color(.07f, .14f, .26f),
        };
        static readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        static readonly List<Material> made = new List<Material>();
        static Transform paletteFrom;

        /// Where the estate's materials are found (the venue root); boards made before this use plain colours.
        internal static void UseEstate(Transform venue)
        {
            if (!venue) return; paletteFrom = venue;
            foreach (var r in venue.GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in r.sharedMaterials) if (m && (!palette.TryGetValue(m.name, out var had) || !had || made.Contains(had))) palette[m.name] = m;
        }
        static Material Paint(string name)
        {
            if (palette.TryGetValue(name, out var m) && m) return m;
            var colour = Fallback.TryGetValue(name, out var c) ? c : Color.magenta;
            m = new Material(WardrobeModels.LitShader()) { name = "Lettering board " + name, color = colour };
            if (name == "Slate") m.SetFloat("_Glossiness", .12f); else if (name == "Black glass" || name == "Night ice") m.SetFloat("_Glossiness", .85f); else if (name == "Brass" || name == "Star") { m.SetFloat("_Metallic", .8f); m.SetFloat("_Glossiness", .6f); }
            if (name == "Filament honey" || name == "Star") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", colour * 1.6f); }
            made.Add(m); palette[name] = m; return m;
        }

        /// Many boards baked into one mesh under one node (one draw per material for all of them).
        internal sealed class Batch
        {
            readonly Transform root; readonly Mesher mesher = new Mesher(); readonly List<TextMeshPro> texts = new List<TextMeshPro>();
            internal int Count { get; private set; }
            /// Draw the batch's lettering merged (true unless its owner restyles the texts afterwards).
            internal bool Merge = true;
            internal Batch(Transform parent, string name) { root = new GameObject(name).transform; root.SetParent(parent, false); }
            internal Transform Root => root;
            internal Mesher Geometry => mesher;
            /// Hang one board; returns its lettering (a child of the batch, named `letteringName`).
            internal TextMeshPro Sign(SignSpec s, string letteringName)
            {
                var rot = Quaternion.LookRotation(-s.Normal.normalized, Vector3.up); var at = s.At;
                mesher.Pose = Matrix4x4.TRS(at, rot, Vector3.one);
                int seed = Seed(s.Id); mesher.Sign = Enlist(s, rot, seed); var face = Board(mesher, s, seed);
                var text = Letter(root, letteringName, s.T, seed, face.size * s.TextScale, s.Text, s.MaxSize, s.Tint);
                text.transform.localPosition = at + rot * new Vector3(face.centre.x, face.centre.y, -face.front - .006f); text.transform.localRotation = rot * Quaternion.Euler(0, 0, face.tilt);
                if (s.Wrap) text.textWrappingMode = TextWrappingModes.Normal;
                text.overflowMode = TextOverflowModes.Truncate;
                texts.Add(text); signOf.Add(mesher.Sign); mesher.Sign = 0; mesher.Plain(); Count++; return text;
            }
            readonly List<int> signOf = new List<int>();
            /// A sign whose parts move gets an index in LetteringFx (its swing on the chains, its lamp, its snow).
            int Enlist(SignSpec s, Quaternion rot, int seed)
            {
                if (!LetteringFx.Available) return 0;
                bool hangs = s.Rods > 0, lamp = HasLamp(s), snow = s.Outdoors && s.T != Treatment.Marquee;
                bool bells = (s.Deco ?? Look(s.T, seed).deco) == Ornament.Bell && s.Width > 3f;
                if (!hangs && !lamp && !snow && !bells) return 0;
                var pivot = s.At + rot * new Vector3(0, s.Height / 2 + Mathf.Max(0, s.Rods), 0);
                return LetteringFx.Register(root, pivot, rot * Vector3.right, s.Normal, s.At, s.Width, s.Height, hangs, lamp, snow, seed);
            }
            /// A board alone (its lettering made by its owner): how deep its face stands out from `At` toward the reader.
            internal float Plain(SignSpec s)
            {
                var rot = Quaternion.LookRotation(-s.Normal.normalized, Vector3.up); mesher.Pose = Matrix4x4.TRS(s.At, rot, Vector3.one);
                int seed = Seed(s.Id); mesher.Sign = Enlist(s, rot, seed); var face = Board(mesher, s, seed); mesher.Sign = 0; mesher.Plain(); Count++; return face.front;
            }
            /// Bake the boards; call once after the last Sign.
            internal GameObject Finish(Renderer like = null)
            {
                bool fx = LetteringFx.Available;
                var (mesh, names) = mesher.Bake(root.name, fx); if (mesh == null) return null;
                var go = new GameObject(root.name + " boards"); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = fx ? names.Select(n => n == Mesher.GlowPaint ? LetteringFx.GlowMaterial : LetteringFx.BoardMaterial).ToArray() : names.Select(Paint).ToArray(); r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
                if (fx && Merge)
                {
                    // the batch's lettering in one draw per face (the text objects stay for whoever reads them)
                    var merged = root.gameObject.AddComponent<LetteringFx.Merged>();
                    for (int i = 0; i < texts.Count; i++) { var hand = texts[i] ? texts[i].GetComponent<LetteringHand>() : null; if (texts[i] && !(hand && hand.Chalk)) merged.Add(texts[i], signOf[i]); }   // chalk stays live: it is written on
                }
                if (like) { r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage; }
                go.AddComponent<OwnedMesh>().Mesh = mesh; return go;
            }
        }
        sealed class OwnedMesh : MonoBehaviour { internal Mesh Mesh; void OnDestroy() { if (Mesh) Destroy(Mesh); } }

        /// One board with its lettering, as its own object (for a single sign; several should share a Batch).
        internal static TextMeshPro Sign(Transform parent, SignSpec s, string letteringName)
        {
            var b = new Batch(parent, "Festive sign • " + s.Id); var t = b.Sign(s, letteringName); b.Finish(); return t;
        }

        /// A thin plaque of a treatment laid flat on someone else's surface (its back on `face`, facing `normal`, in `parent`'s space),
        /// with its lettering on it; the plaque is its own object ("Festive plaque • id") that its owner can move or drop.
        internal static TextMeshPro Plaque(Transform parent, string id, Treatment t, Vector3 face, Vector3 normal, Vector2 size, string text, string letteringName, Color? tint = null, Ornament? deco = null)
        {
            const float depth = .012f;
            var b = new Batch(parent, "Festive plaque • " + id);
            var spec = new SignSpec { Id = id, T = t, Text = text, At = face + normal.normalized * depth / 2, Normal = normal, Width = size.x, Height = size.y, Depth = depth, Tint = tint, Deco = deco, Wrap = false };
            var lettering = b.Sign(spec, letteringName); b.Finish(); return lettering;
        }

        static bool HasLamp(SignSpec s) => s.Lamp ?? (s.T == Treatment.Enamel && s.Outdoors);

        // What each treatment's board is by default.
        static (Shape shape, string board, string rim, Ornament deco) Look(Treatment t, int seed)
        {
            float r = Hash(seed, 0, 9);
            switch (t)
            {
                case Treatment.Enamel: return (r < .5f ? Shape.Rounded : Shape.Plate, r < .33f ? "Petrol" : r < .66f ? "Wine" : "Ink", "Brass", Ornament.Snowflake);
                case Treatment.Carved: return (r < .5f ? Shape.Arch : Shape.Cut, r < .5f ? "Walnut" : "Chestnut", "Honey", r < .5f ? Ornament.Star : Ornament.Snowflake);
                case Treatment.Painted: return (Shape.Planks, r < .5f ? "Walnut" : "Chestnut", "Oak", Ornament.Sprig);
                case Treatment.Gilt: return (r < .5f ? Shape.Cut : Shape.Plate, "Black glass", "Brass", Ornament.Bell);
                case Treatment.Frost: return (r < .5f ? Shape.Oval : Shape.Arch, "Night ice", "Frost tips", Ornament.Icicles);
                case Treatment.Marquee: return (Shape.Arch, "Wine", "Brass", Ornament.Bulbs);
                case Treatment.Chalk: return (Shape.Plate, "Slate", "Oak", r < .5f ? Ornament.Snowflake : Ornament.Sprig);
                default: return (Shape.Scallop, "Coffee", "Fresh snow", Ornament.Candy);
            }
        }

        // The board's outline (counter-clockwise seen from the front, centred), for a shape of width w and height h.
        static List<Vector2> Outline(Shape shape, float w, float h, int seed)
        {
            var p = new List<Vector2>(); float hw = w / 2, hh = h / 2;
            void RoundRect(float rad, int steps)
            {
                rad = Mathf.Min(rad, Mathf.Min(hw, hh) * .95f);
                var corners = new[] { new Vector2(hw - rad, -hh + rad), new Vector2(hw - rad, hh - rad), new Vector2(-hw + rad, hh - rad), new Vector2(-hw + rad, -hh + rad) };
                for (int c = 0; c < 4; c++) for (int k = 0; k <= steps; k++) { float a = (c * 90 - 90 + 90f * k / steps) * Mathf.Deg2Rad; p.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad); }
            }
            switch (shape)
            {
                case Shape.Rounded: RoundRect(Mathf.Min(h * .32f, .12f), 5); break;
                case Shape.Plate: case Shape.Planks: RoundRect(.012f, 1); break;
                case Shape.Finger: { float tip = h * .55f; p.AddRange(new[] { new Vector2(-hw, -hh), new Vector2(hw - tip, -hh), new Vector2(hw, 0), new Vector2(hw - tip, hh), new Vector2(-hw, hh) }); break; }
                case Shape.FingerLeft: { float tip = h * .55f; p.AddRange(new[] { new Vector2(-hw + tip, -hh), new Vector2(hw, -hh), new Vector2(hw, hh), new Vector2(-hw + tip, hh), new Vector2(-hw, 0) }); break; }
                case Shape.Cut: { float c = Mathf.Min(h * .22f, .09f); p.AddRange(new[] { new Vector2(-hw + c, -hh), new Vector2(hw - c, -hh), new Vector2(hw, -hh + c), new Vector2(hw, hh - c), new Vector2(hw - c, hh), new Vector2(-hw + c, hh), new Vector2(-hw, hh - c), new Vector2(-hw, -hh + c) }); break; }
                case Shape.Arch:
                    {
                        float rise = Mathf.Min(h * .35f, w * .08f); float side = hh - rise;
                        p.Add(new Vector2(-hw, -hh)); p.Add(new Vector2(hw, -hh)); p.Add(new Vector2(hw, side));
                        for (int k = 1; k < 16; k++) { float x = hw - w * k / 16f; float u = x / hw; p.Add(new Vector2(x, side + rise * Mathf.Sqrt(Mathf.Max(0, 1 - u * u * .92f)) )); }
                        p.Add(new Vector2(-hw, side)); break;
                    }
                case Shape.Oval: for (int k = 0; k < 40; k++) { float a = k / 40f * Mathf.PI * 2 - Mathf.PI / 2; float c = Mathf.Cos(a), s = Mathf.Sin(a); float sc = Mathf.Pow(Mathf.Abs(c), .6f) * Mathf.Sign(c), ss = Mathf.Pow(Mathf.Abs(s), .6f) * Mathf.Sign(s); p.Add(new Vector2(sc * hw, ss * hh)); } break;
                case Shape.Banner: { float n = Mathf.Min(h * .45f, .14f); p.AddRange(new[] { new Vector2(-hw, -hh), new Vector2(hw, -hh), new Vector2(hw - n, 0), new Vector2(hw, hh), new Vector2(-hw, hh), new Vector2(-hw + n, 0) }); break; }
                case Shape.Scallop:
                    {
                        int bumps = Mathf.Max(6, Mathf.RoundToInt((w + h) * 2 / .16f)); float amp = Mathf.Min(.025f, h * .05f);
                        for (int k = 0; k < bumps * 6; k++) { float a = k / (bumps * 6f) * Mathf.PI * 2; float c = Mathf.Cos(a), s = Mathf.Sin(a); float sc = Mathf.Pow(Mathf.Abs(c), .35f) * Mathf.Sign(c), ss = Mathf.Pow(Mathf.Abs(s), .35f) * Mathf.Sign(s); float wave = 1 - amp / Mathf.Min(hw, hh) * (.5f - .5f * Mathf.Cos(a * bumps)); p.Add(new Vector2(sc * hw * wave, ss * hh * wave)); }
                        break;
                    }
            }
            return p;
        }

        // Build a board (and its ornament) into the mesher; returns where the lettering goes on its face (board-local, metres).
        static (Vector2 centre, Vector2 size, float front, float tilt) Board(Mesher m, SignSpec s, int seed)
        {
            var look = Look(s.T, seed); var shape = s.Board ?? look.shape; var deco = s.Deco ?? look.deco; string board = s.BoardMaterial ?? look.board, rim = s.RimMaterial ?? look.rim;
            float w = s.Width, h = s.Height, d = s.Depth; float hw = w / 2, hh = h / 2; float front = d / 2;
            float tilt = 0; var textCentre = Vector2.zero; var textSize = new Vector2(w - Mathf.Min(.26f, w * .12f), h - Mathf.Min(.13f, h * .33f));
            var outline = Outline(shape, w, h, seed);
            if (shape == Shape.Planks)
            {
                // Two or three planks, a finger's gap between them, ends not quite in line; the whole board hung a degree out of true.
                int planks = h > .5f ? 3 : 2; float gap = .008f, ph = (h - gap * (planks - 1)) / planks; tilt = (Hash(seed, 3, 3) * 2 - 1) * 1.2f;
                var turn = Matrix4x4.Rotate(Quaternion.Euler(0, 0, tilt)); var keep = m.Pose; m.Pose = keep * turn;
                for (int k = 0; k < planks; k++)
                {
                    float y0 = -hh + k * (ph + gap), x0 = -hw - .03f * Hash(seed, k, 4), x1 = hw + .03f * Hash(seed, k, 5);
                    var plank = new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1 + .015f, y0 + ph * .5f), new Vector2(x1, y0 + ph), new Vector2(x0, y0 + ph), new Vector2(x0 - .012f, y0 + ph * .45f) };
                    m.Slab(board, plank, -d / 2, d / 2);
                }
                // two battens behind and four nails in front
                foreach (float sx in new[] { -1f, 1f }) { m.Box(rim, new Vector3(sx * hw * .7f, 0, d / 2 + .012f), new Vector3(.06f, h, .024f)); for (int k = 0; k < planks; k++) m.Box("Iron", new Vector3(sx * hw * .7f, -hh + (k + .5f) * (ph + gap), -d / 2 - .004f), new Vector3(.014f, .014f, .008f)); }
                if (s.Outdoors) m.SnowCap(Outline(Shape.Plate, w + .05f, h, seed), d, seed, Mathf.Min(.07f, h * .16f));
                m.Pose = keep;
                if (s.T == Treatment.Painted) FairyLights(m, w, h, d, seed, tilt);
            }
            else
            {
                // The face: frost creeping in from the rim of the ice, a lamp's pool on the enamel, the gingerbread's warmth.
                float lampReach = Mathf.Clamp(h * .75f, .25f, .5f);
                if (s.T == Treatment.Frost) { m.Fx(4, 0, Hash(seed, 1, 30)); m.ExtraOf = q => Mathf.Clamp01(Mathf.Sqrt(q.x * q.x / (hw * hw) + q.y * q.y / (hh * hh))); }
                else if (HasLamp(s)) { m.Fx(10, 0, Hash(seed, 1, 30), lampReach); m.LocalPivot = LampHook(w, h, d); }
                else if (s.T == Treatment.Gingerbread) m.Fx(11, 0, Hash(seed, 1, 30));
                m.Slab(board, outline, -d / 2, d / 2); m.Plain();
                // A raised rim round the face, of the treatment's metal or wood.
                float t = Mathf.Clamp(Mathf.Min(w, h) * .07f, .018f, .045f);
                var inner = Outline(shape, w - 2 * t, h - 2 * t, seed);
                if (s.T == Treatment.Gilt) m.Fx(7); else if (s.T == Treatment.Carved) m.Fx(12, 0, Hash(seed, 2, 30)); else if (s.T == Treatment.Gingerbread) m.Fx(11, 0, Hash(seed, 2, 30));
                m.Ring(rim, outline, inner, -d / 2 - .012f, d / 2); m.Plain();
                // the ice's cold breath, a halo round it (behind the board: it shows past the rim)
                if (s.T == Treatment.Frost) { m.Fx(13, 0, Hash(seed, 3, 30), 4); m.Glow(new Vector3(0, 0, d / 2 + .02f), Vector3.right * hw * 1.3f, Vector3.up * hh * 1.7f, new Color(.25f, .5f, .95f) * .6f); m.Plain(); }
                if (s.T == Treatment.Enamel || s.T == Treatment.Gilt || s.T == Treatment.Chalk)
                {
                    // a fine keyline inside the rim (enamel's pinstripe, the glass's gilt line, the slate's chalk line)
                    float k = t + Mathf.Min(.03f, h * .06f), kw = .006f;
                    string line = s.T == Treatment.Enamel ? "Ivory" : s.T == Treatment.Gilt ? "Brass" : "Fresh snow";
                    m.Ring(line, Outline(shape, w - 2 * k, h - 2 * k, seed), Outline(shape, w - 2 * (k + kw), h - 2 * (k + kw), seed), -d / 2 - .003f, -d / 2);
                    textSize = new Vector2(w - 2 * (k + .03f), h - 2 * (k + Mathf.Min(.02f, h * .05f)));
                }
                else textSize = new Vector2(w - 2 * t - .05f, h - 2 * t - Mathf.Min(.04f, h * .1f));
                if (shape == Shape.Oval) textSize = new Vector2(textSize.x * .8f, textSize.y * .72f);
                if (shape == Shape.Finger || shape == Shape.FingerLeft) { float tip = h * .45f; textSize.x -= tip; textCentre.x += shape == Shape.Finger ? -tip / 2 : tip / 2; }
                if (shape == Shape.Arch) { textCentre.y -= Mathf.Min(h * .35f, w * .08f) * .15f; }
                if (s.Outdoors && s.T != Treatment.Marquee) m.SnowCap(outline, d + .03f, seed, Mathf.Min(.075f, h * .15f));
                front = d / 2 + .012f;
                if (HasLamp(s)) Lamp(m, w, h, d, seed);
            }
            if (s.Rods > 0)
            {
                // Sink the rods into the board at both ends, even where an arch or tilted plank drops below the crown.
                float inset = h * .35f;
                foreach (float sx in new[] { -1f, 1f })
                    m.Box("Iron", new Vector3(sx * (hw - Mathf.Min(.22f, w * .2f)), hh + (s.Rods - inset) / 2, 0), new Vector3(.032f, s.Rods + inset, .032f));
            }
            Decorate(m, s, deco, seed, w, h, front, ref textSize, ref textCentre);
            return (textCentre, textSize, front, tilt);
        }

        // A station lamp over an enamel plate: a bracket from the board's top reaching toward the reader, a shade hanging from its
        // hook that sways on its own, its bulb, the cone of its light (glow) and its pool on the plate (the face's fx).
        static Vector3 LampHook(float w, float h, float d) => new Vector3(0, h / 2 + .13f, -d / 2 - .3f);
        static void Lamp(Mesher m, float w, float h, float d, int seed)
        {
            var hook = LampHook(w, h, d); var top = new Vector3(0, h / 2 - .005f, 0);
            m.Bar("Iron", top, top + new Vector3(0, .13f, 0), .016f, .016f);
            m.Box("Iron", (top + new Vector3(0, .13f, 0) + hook) / 2, new Vector3(.016f, .016f, Mathf.Abs(hook.z) + .016f));
            m.LocalPivot = hook; m.Fx(9, 0, Hash(seed, 1, 40));
            m.Box("Iron", hook + new Vector3(0, -.03f, 0), new Vector3(.008f, .06f, .008f));
            // the shade: a shallow cone of eight panels, enamel green outside
            var c = hook + new Vector3(0, -.07f, 0); float r0 = .03f, r1 = .095f, dh = .055f;
            for (int k = 0; k < 8; k++)
            {
                float a0 = k * 45 * Mathf.Deg2Rad, a1 = (k + 1) * 45 * Mathf.Deg2Rad;
                Vector3 P(float r, float a, float y) => c + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var mid = new Vector3(Mathf.Cos((a0 + a1) / 2), .9f, Mathf.Sin((a0 + a1) / 2));
                m.Quad("Emerald", P(r0, a0, 0), P(r0, a1, 0), P(r1, a1, -dh), P(r1, a0, -dh), mid); m.Quad("Iron", P(r0, a0, -.002f), P(r0, a1, -.002f), P(r1, a1, -dh - .002f), P(r1, a0, -dh - .002f), -mid);
            }
            m.Fx(9, 1, Hash(seed, 1, 40)); m.Blob("Filament honey", c + new Vector3(0, -dh * .7f, 0), .022f);
            // its light: a cone toward the plate's face, swinging with the shade
            m.Fx(14, 0, Hash(seed, 1, 40)); var down = (new Vector3(0, -.12f, 0) - c).normalized; var side = Vector3.right;
            m.Glow(c + new Vector3(0, -dh, 0), side * .1f, -down * (h * .9f + .1f), new Color(1f, .78f, .45f) * .5f, cone: true);
            m.Plain();
        }
        // A string of small lights along the painted planks' top edge, sagging between three nails, each its own slow twinkle.
        static void FairyLights(Mesher m, float w, float h, float d, int seed, float tilt)
        {
            var keep = m.Pose; m.Pose = keep * Matrix4x4.Rotate(Quaternion.Euler(0, 0, tilt));
            float hw = w / 2 + .02f, y0 = h / 2 - .02f, z = -d / 2 - .02f; int n = Mathf.Max(8, Mathf.RoundToInt(w / .16f));
            Vector3 At(float u) { float x = Mathf.Lerp(-hw, hw, u); float span = u < .5f ? u * 2 : (u - .5f) * 2; float sag = .05f * Mathf.Sin(span * Mathf.PI); return new Vector3(x, y0 - sag, z); }
            for (int k = 0; k < 24; k++) m.Bar("Iron", At(k / 24f), At((k + 1) / 24f), .005f, .005f);
            foreach (float u in new[] { 0f, .5f, 1f }) m.Box("Iron", At(u) + new Vector3(0, 0, .008f), new Vector3(.012f, .012f, .016f));
            for (int k = 0; k < n; k++)
            {
                float u = (k + .5f) / n; var p = At(u) + new Vector3(0, -.022f, -.004f); float order = k / (float)n, sd = Hash(seed, k, 41);
                m.Fx(15, order, sd); m.Blob("Filament honey", p, .016f);
                m.Fx(13, order, sd, 2); float hue = order * 7f % 1f;
                m.Glow(p + new Vector3(0, 0, -.006f), Vector3.right * .07f, Vector3.up * .07f, hue < .34f ? new Color(1f, .35f, .25f) : hue < .67f ? new Color(1f, .8f, .35f) : new Color(.45f, .85f, .45f));
            }
            m.Plain(); m.Pose = keep;
        }

        // A painted folk rosette: five petals round a berry centre, two leaves.
        static void Rosette(Mesher m, Vector3 c, float r, int seed)
        {
            for (int k = 0; k < 5; k++) { float a = (k * 72 + Hash(seed, k, 45) * 10) * Mathf.Deg2Rad; m.Blob(k % 2 == 0 ? "Cranberry" : "Berry", c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r * .62f, r * .45f); }
            m.Blob("Star", c + new Vector3(0, 0, -.004f), r * .35f);
            foreach (float sx in new[] { -1f, 1f }) m.Bar("Fir", c + new Vector3(sx * r * .5f, -r * .6f, .002f), c + new Vector3(sx * r * 1.6f, -r * 1.2f, .002f), r * .45f, .005f);
        }

        static void Decorate(Mesher m, SignSpec s, Ornament deco, int seed, float w, float h, float front, ref Vector2 size, ref Vector2 centre)
        {
            float hw = w / 2, hh = h / 2, z = -front - .004f; float side = Hash(seed, 6, 6) < .5f ? -1 : 1;
            float o = Mathf.Clamp(h * .5f, .1f, .24f);   // ornament size (pass 2: larger, they read only up close before)
            switch (deco)
            {
                case Ornament.Sprig:
                    {
                        // A fir sprig over one upper corner with three berries; a second, smaller, crossing it.
                        var c = new Vector3(side * (hw - o * .55f), hh - o * .2f, z);
                        m.Sprig(c, o * 1.3f, side < 0 ? -35f : 215f, seed); m.Sprig(c + new Vector3(-side * o * .1f, 0, -.004f), o * .95f, side < 0 ? -80f : 260f, seed + 1);
                        for (int k = 0; k < 3; k++) m.Blob(Hash(seed, k, 7) < .5f ? "Cranberry" : "Berry", c + new Vector3(-side * o * (.05f + .09f * k), -o * (.12f + .05f * (k % 2)), -.012f), o * .07f);
                        break;
                    }
                case Ornament.Star:
                    m.Fx(7); m.Star("Brass", new Vector3(-hw + o * .62f, 0, z), o * .38f, .012f, Hash(seed, 1, 8) * 30f); m.Star("Brass", new Vector3(hw - o * .62f, 0, z), o * .38f, .012f, Hash(seed, 2, 8) * 30f); m.Plain();
                    if (s.T == Treatment.Carved) foreach (float sx in new[] { -1f, 1f }) Rosette(m, new Vector3(sx * (hw - o * 1.35f), -hh * .35f, z), o * .16f, seed + (int)sx);
                    size.x -= o * 2.2f; if (s.T == Treatment.Carved) size.x -= o * .9f; break;
                case Ornament.Snowflake:
                    {
                        string mat = s.T == Treatment.Chalk ? "Fresh snow" : "Pearl";
                        float r = Mathf.Min(o * .38f, h * .32f);
                        if (s.T == Treatment.Chalk) { m.Snowflake(mat, new Vector3(side * (hw - r * 1.6f), hh - r * 1.5f, z), r * .8f, Hash(seed, 3, 8) * 30f); }
                        else { m.Snowflake(mat, new Vector3(-hw + r * 1.7f, 0, z), r, Hash(seed, 1, 8) * 30f); m.Snowflake(mat, new Vector3(hw - r * 1.7f, 0, z), r, Hash(seed, 2, 8) * 30f); size.x -= r * 4.4f; }
                        break;
                    }
                case Ornament.Bell:
                    {
                        // Two small bells tied with a red bow at the top centre... or a bell at each end.
                        if (w > 3f)
                        {
                            m.Bow("Cranberry", new Vector3(0, hh + o * .05f, z), o * .55f);
                            var b1 = new Vector3(-o * .3f, hh - o * .45f, z - .02f); var b2 = new Vector3(o * .3f, hh - o * .5f, z - .02f);
                            m.LocalPivot = b1 + Vector3.up * o * .3f; m.Fx(8, 0, Hash(seed, 1, 42)); m.Bell("Brass", b1, o * .32f);
                            m.LocalPivot = b2 + Vector3.up * o * .3f; m.Fx(8, 0, Hash(seed, 2, 42)); m.Bell("Brass", b2, o * .3f); m.Plain();
                            size.y -= o * .4f; centre.y -= o * .2f;
                        }
                        else { float r = Mathf.Min(o * .4f, h * .3f); m.Star("Star", new Vector3(-hw + r * 1.5f, 0, z), r, .01f, 0); m.Star("Star", new Vector3(hw - r * 1.5f, 0, z), r, .01f, 0); size.x -= r * 3.6f; }
                        break;
                    }
                case Ornament.Icicles:
                    {
                        int n = Mathf.Max(4, Mathf.RoundToInt(w / .11f));
                        for (int k = 0; k < n; k++) { float x = -hw * .9f + w * .9f * (k + Hash(seed, k, 10) * .6f) / n; float len = .03f + .11f * Hash(seed, k, 11) * Hash(seed, k, 12); float yb = s.Board == Shape.Oval || (s.Board == null && Hash(seed, 0, 9) < .5f) ? -hh * Mathf.Sqrt(Mathf.Max(0, 1 - (x / hw) * (x / hw) * .9f)) : -hh; var top = new Vector3(x, yb + .01f, 0); m.Fx(5, k / (float)n, Hash(seed, k, 14)); m.Icicle("Ice edge", top, len, .012f + .008f * Hash(seed, k, 13));
                            if (k % 2 == 0) { var tip = top + Vector3.down * len; m.LocalPivot = tip; m.Fx(6, 0, Hash(seed, k, 15), .01f); m.Blob("Ice edge", tip + Vector3.down * .008f, .009f); }
                            m.Plain(); }
                        m.Snowflake("Pearl", new Vector3(side * hw * .62f, hh * .55f, z), Mathf.Min(o * .3f, h * .18f), Hash(seed, 4, 8) * 30f);
                        break;
                    }
                case Ornament.Candy:
                    {
                        // Sugar dots round the plaque, alternating red and green, and a white piped line inside the edge.
                        int n = Mathf.Max(10, Mathf.RoundToInt((w + h) * 2 / .12f));
                        var ring = Outline(Shape.Scallop, w - .07f, h - .07f, seed);
                        m.Fx(11, 0, Hash(seed, 3, 43)); for (int k = 0; k < n; k++) { var q = ring[k * ring.Count / n]; m.Blob(k % 3 == 0 ? "Ruby" : k % 3 == 1 ? "Emerald" : "Fresh snow", new Vector3(q.x, q.y, z), .016f); } m.Plain();
                        size = new Vector2(size.x - Mathf.Min(.08f, w * .05f), size.y - Mathf.Min(.06f, h * .05f));
                        break;
                    }
                case Ornament.Bulbs:
                    {
                        var ring = Outline(Shape.Arch, w - .05f, h - .05f, seed); float len = 0; for (int k = 0; k < ring.Count; k++) len += (ring[(k + 1) % ring.Count] - ring[k]).magnitude;
                        float step = Mathf.Clamp(len / 44f, .09f, .16f), acc = 0; int count = Mathf.Max(1, Mathf.FloorToInt(len / step)), bulb = 0; float bs = Hash(seed, 0, 44);
                        // the bulbs chase round (in order along the ring), a few dead or failing; each with its halo
                        for (int k = 0; k < ring.Count; k++) { var a = ring[k]; var b = ring[(k + 1) % ring.Count]; float seg = (b - a).magnitude; while (acc <= seg) { var q = Vector2.Lerp(a, b, seg > 0 ? acc / seg : 0); float order = bulb / (float)count;
                                    m.Fx(1, order, bs, count); m.Blob("Filament honey", new Vector3(q.x, q.y, z - .01f), .024f); m.Plain(); m.Box("Brass", new Vector3(q.x, q.y, z + .002f), new Vector3(.03f, .03f, .006f));
                                    m.Fx(13, order, bs, 0); m.Glow(new Vector3(q.x, q.y, z - .02f), Vector3.right * .075f, Vector3.up * .075f, new Color(1f, .7f, .35f) * .9f); m.Plain();
                                    bulb++; acc += step; } acc -= seg; }
                        m.Fx(2, 0, bs); m.Star("Star", new Vector3(0, hh + .1f, 0), .1f, .03f, 0);
                        m.Fx(13, 0, bs, 3); m.Glow(new Vector3(0, hh + .1f, -.04f), Vector3.right * .3f, Vector3.up * .3f, new Color(1f, .8f, .4f) * .7f);
                        // the marquee's bloom: a warm haze round the whole board (behind it, showing past the edge)
                        m.Fx(13, 0, bs, 1); m.Glow(new Vector3(0, 0, front + .05f), Vector3.right * (hw + .35f), Vector3.up * (hh + .35f), new Color(1f, .6f, .25f) * .45f); m.Plain();
                        size = new Vector2(size.x - .12f, size.y - .1f);
                        break;
                    }
            }
        }

        // ---- geometry -----------------------------------------------------------------------------------------------------------
        internal sealed class Mesher
        {
            internal Matrix4x4 Pose = Matrix4x4.identity;
            readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector3> n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>();
            readonly Dictionary<string, List<int>> tris = new Dictionary<string, List<int>>(); readonly List<string> order = new List<string>();
            // The parts' life (2.25 pass 2, LetteringFx): what kind of thing the next vertices are (uv3: kind, order, seed, extra), the
            // pivot of their own motion and the sign they belong to (uv2: pivot, sign index); the paint as a palette slot (colour.r).
            internal const string GlowPaint = "\u0001glow";
            internal int Kind, Sign; internal float Order, FxSeed, Extra; internal Vector3 LocalPivot; internal Func<Vector3, float> ExtraOf;
            readonly List<Color32> col = new List<Color32>(); readonly List<bool> glowV = new List<bool>(); readonly List<Vector4> u2 = new List<Vector4>(), u3 = new List<Vector4>();
            internal void Fx(int kind, float order = 0, float seed = 0, float extra = 0) { Kind = kind; Order = order; FxSeed = seed; Extra = extra; ExtraOf = null; }
            internal void Plain() { Fx(0); LocalPivot = Vector3.zero; }
            List<int> T(string m) { if (!tris.TryGetValue(m, out var l)) { l = new List<int>(); tris[m] = l; order.Add(m); } return l; }
            int Add(string m, Vector3 p, Vector3 normal, Vector2? uvAt = null, Color32? tint = null)
            {
                v.Add(Pose.MultiplyPoint3x4(p)); n.Add(Pose.MultiplyVector(normal).normalized); uv.Add(uvAt ?? new Vector2(p.x + p.z, p.y) * 2f);
                col.Add(tint ?? new Color32((byte)order.IndexOf(m), 0, 0, 255)); glowV.Add(m == GlowPaint);
                var pv = Pose.MultiplyPoint3x4(LocalPivot); u2.Add(new Vector4(pv.x, pv.y, pv.z, Sign)); u3.Add(new Vector4(Kind, Order, FxSeed, ExtraOf != null ? ExtraOf(p) : Extra));
                return v.Count - 1;
            }
            internal void Tri(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0) { var x = b; b = c; c = x; }
                var l = T(m); l.Add(Add(m, a, normal)); l.Add(Add(m, b, normal)); l.Add(Add(m, c, normal));
            }
            /// A flat glow in the plane `right`,`up` (a halo: round; `cone`: from its top edge down), in the glow draw.
            internal void Glow(Vector3 c, Vector3 right, Vector3 up, Color colour, bool cone = false)
            {
                var l = T(GlowPaint); var tint = (Color32)new Color(colour.r, colour.g, colour.b, cone ? 0 : 1); var normal = Vector3.Cross(up, right).normalized;
                Vector3 P(float x, float y) => cone ? c + right * x + up * (-y) : c + right * x + up * y;
                int a = Add(GlowPaint, P(-1, cone ? 0 : -1), normal, new Vector2(-1, cone ? 0 : -1), tint), b = Add(GlowPaint, P(1, cone ? 0 : -1), normal, new Vector2(1, cone ? 0 : -1), tint);
                int d = Add(GlowPaint, P(1, 1), normal, new Vector2(1, 1), tint), e = Add(GlowPaint, P(-1, 1), normal, new Vector2(-1, 1), tint);
                l.Add(a); l.Add(b); l.Add(d); l.Add(a); l.Add(d); l.Add(e);
            }
            internal void Quad(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal) { Tri(m, a, b, c, normal); Tri(m, a, c, d, normal); }
            static Vector2 Centre(List<Vector2> p) { var c = Vector2.zero; foreach (var q in p) c += q; return c / p.Count; }
            /// A flat outline extruded from z0 (front, toward the reader at -z) to z1.
            internal void Slab(string m, List<Vector2> p, float z0, float z1)
            {
                var c = Centre(p);
                for (int i = 0; i < p.Count; i++)
                {
                    var a = p[i]; var b = p[(i + 1) % p.Count];
                    Tri(m, new Vector3(c.x, c.y, z0), new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), Vector3.back);
                    Tri(m, new Vector3(c.x, c.y, z1), new Vector3(a.x, a.y, z1), new Vector3(b.x, b.y, z1), Vector3.forward);
                    var e = b - a; var outward = new Vector3(e.y, -e.x, 0).normalized; if (Vector2.Dot(new Vector2(outward.x, outward.y), (a + b) / 2 - c) < 0) outward = -outward;
                    Quad(m, new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(b.x, b.y, z1), new Vector3(a.x, a.y, z1), outward);
                }
            }
            /// The band between an outline and a smaller one of the same count of points (a rim), extruded z0..z1.
            internal void Ring(string m, List<Vector2> outer, List<Vector2> inner, float z0, float z1)
            {
                int count = Mathf.Min(outer.Count, inner.Count); var c = Centre(outer);
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count; var a = outer[i]; var b = outer[j]; var ai = inner[i]; var bi = inner[j];
                    Quad(m, new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(bi.x, bi.y, z0), new Vector3(ai.x, ai.y, z0), Vector3.back);
                    var e = b - a; var outward = new Vector3(e.y, -e.x, 0).normalized; if (Vector2.Dot(new Vector2(outward.x, outward.y), (a + b) / 2 - c) < 0) outward = -outward;
                    Quad(m, new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(b.x, b.y, z1), new Vector3(a.x, a.y, z1), outward);
                    Quad(m, new Vector3(ai.x, ai.y, z0), new Vector3(bi.x, bi.y, z0), new Vector3(bi.x, bi.y, z1), new Vector3(ai.x, ai.y, z1), -outward);
                }
            }
            internal void Box(string m, Vector3 c, Vector3 s)
            {
                var h = s / 2; Vector3 P(float x, float y, float z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(m, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.back); Quad(m, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.forward);
                Quad(m, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Vector3.up); Quad(m, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.down);
                Quad(m, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), Vector3.right); Quad(m, P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), Vector3.left);
            }
            /// Something turned on a lathe, or hewn to flat `faces`, upright at `foot`: (radius, height) from below. The grain is not stretched on it.
            internal void Turned(string m, Vector3 foot, (float r, float y)[] line, int sides, bool faces = false)
            {
                var l = T(m); float thick = 0; foreach (var (r, _) in line) thick = Mathf.Max(thick, r);
                float about = Mathf.Max(1, Mathf.Round(Mathf.PI * 2 * thick * 2)) / sides;   // whole tiles round it: no seam
                for (int k = 0; k + 1 < line.Length; k++)
                {
                    var (r0, y0) = line[k]; var (r1, y1) = line[k + 1]; var slope = new Vector2(y1 - y0, r0 - r1).normalized;
                    for (int i = 0; i < sides; i++)
                    {
                        int side = i;
                        int At(int j, float r, float y)
                        {
                            Vector3 Way(float a) => new Vector3(Mathf.Sin(a * Mathf.PI * 2 / sides), 0, Mathf.Cos(a * Mathf.PI * 2 / sides));
                            return Add(m, foot + Way(j) * r + Vector3.up * y, Way(faces ? side + .5f : j) * slope.x + Vector3.up * slope.y, new Vector2(j * about, y * 2));
                        }
                        if (r0 > 0) { l.Add(At(i, r0, y0)); l.Add(At(i + 1, r0, y0)); l.Add(At(i + 1, r1, y1)); }
                        if (r1 > 0) { l.Add(At(i, r0, y0)); l.Add(At(i + 1, r1, y1)); l.Add(At(i, r1, y1)); }
                    }
                }
            }
            /// A flat bar in the board's plane from a to b (an arm of a snowflake, a needle, a stem).
            internal void Bar(string m, Vector3 a, Vector3 b, float width, float depth)
            {
                var d = b - a; var side = new Vector3(-d.y, d.x, 0).normalized * width / 2; var dz = new Vector3(0, 0, depth / 2);
                var p = new[] { a - side - dz, b - side - dz, b + side - dz, a + side - dz };
                Quad(m, p[0], p[1], p[2], p[3], Vector3.back); Quad(m, p[0] + dz * 2, p[1] + dz * 2, p[2] + dz * 2, p[3] + dz * 2, Vector3.forward);
                Quad(m, p[0], p[1], p[1] + dz * 2, p[0] + dz * 2, -side.normalized); Quad(m, p[3], p[2], p[2] + dz * 2, p[3] + dz * 2, side.normalized);
            }
            /// A little round thing: a berry, a bulb, a sugar dot (an octahedron, rounded by its normals).
            internal void Blob(string m, Vector3 c, float r)
            {
                var axes = new[] { Vector3.right, Vector3.up, Vector3.left, Vector3.down };
                for (int i = 0; i < 4; i++) { var a = axes[i] * r; var b = axes[(i + 1) % 4] * r; Tri(m, c + a, c + b, c + Vector3.back * r, (a + b).normalized * .7f + Vector3.back * .7f); Tri(m, c + a, c + b, c + Vector3.forward * r, (a + b).normalized * .7f + Vector3.forward * .7f); }
            }
            internal void Star(string m, Vector3 c, float r, float depth, float turn)
            {
                var p = new List<Vector2>(); for (int k = 0; k < 10; k++) { float a = (90 + turn + k * 36) * Mathf.Deg2Rad; float rr = k % 2 == 0 ? r : r * .42f; p.Add(new Vector2(c.x + Mathf.Cos(a) * rr, c.y + Mathf.Sin(a) * rr)); }
                Slab(m, p, c.z - depth, c.z);
            }
            internal void Snowflake(string m, Vector3 c, float r, float turn)
            {
                float w = Mathf.Max(.011f, r * .14f);
                for (int k = 0; k < 6; k++)
                {
                    float a = (turn + k * 60) * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); Bar(m, c, c + dir * r, w, .008f);
                    foreach (float sgn in new[] { -1f, 1f }) { var at = c + dir * r * .55f; var br = Quaternion.Euler(0, 0, sgn * 45) * dir; Bar(m, at, at + br * r * .35f, w * .8f, .008f); }
                }
            }
            internal void Sprig(Vector3 c, float len, float angle, int seed)
            {
                var dir = Quaternion.Euler(0, 0, angle) * Vector3.right; var tip = c + dir * len; Bar("Chestnut", c, tip, .011f, .009f);
                int needles = Mathf.Max(6, Mathf.RoundToInt(len / .018f));
                for (int k = 1; k <= needles; k++)
                {
                    var at = Vector3.Lerp(c, tip, k / (float)(needles + 1)); float l = len * (.22f - .1f * k / needles) * (.85f + .3f * Hash(seed, k, 20));
                    foreach (float sgn in new[] { -1f, 1f }) { var nd = Quaternion.Euler(0, 0, sgn * 55) * dir; Bar(Hash(seed, k, 21) < .7f ? "Fir" : "PineTips", at + new Vector3(0, 0, -.002f * sgn), at + nd * l, .011f, .006f); }
                }
            }
            internal void Bell(string m, Vector3 c, float r)
            {
                // A lathe of eight sides: the crown, the waist, the flared lip; and a clapper.
                var prof = new[] { new Vector2(.12f, 1f), new Vector2(.35f, .92f), new Vector2(.42f, .55f), new Vector2(.55f, .15f), new Vector2(.85f, -.12f), new Vector2(.82f, -.22f) };
                for (int i = 0; i + 1 < prof.Length; i++) for (int k = 0; k < 8; k++)
                    {
                        float a0 = k * 45 * Mathf.Deg2Rad, a1 = (k + 1) * 45 * Mathf.Deg2Rad;
                        Vector3 P(Vector2 q, float a) => c + new Vector3(Mathf.Cos(a) * q.x * r, q.y * r, Mathf.Sin(a) * q.x * r * .8f);
                        var mid = (P(prof[i], (a0 + a1) / 2) + P(prof[i + 1], (a0 + a1) / 2)) / 2 - (c + Vector3.up * (prof[i].y + prof[i + 1].y) / 2 * r);
                        Quad(m, P(prof[i], a0), P(prof[i], a1), P(prof[i + 1], a1), P(prof[i + 1], a0), mid.normalized);
                    }
                Blob(m, c + Vector3.down * r * .3f, r * .16f);
            }
            internal void Bow(string m, Vector3 c, float s)
            {
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var p = new List<Vector2> { new Vector2(c.x, c.y), new Vector2(c.x + sgn * s * .5f, c.y + s * .28f), new Vector2(c.x + sgn * s * .58f, c.y + s * .05f), new Vector2(c.x + sgn * s * .5f, c.y - s * .18f) };
                    Slab(m, p, c.z - .02f, c.z - .005f);
                    Bar(m, c, c + new Vector3(sgn * s * .22f, -s * .55f, -.01f), s * .12f, .006f);
                }
                Blob(m, c + new Vector3(0, 0, -.02f), s * .1f);
            }
            internal void Icicle(string m, Vector3 top, float len, float r)
            {
                var tip = top + Vector3.down * len; var ring = new[] { new Vector3(r, 0, 0), new Vector3(0, 0, r), new Vector3(-r, 0, 0), new Vector3(0, 0, -r) };
                for (int k = 0; k < 4; k++) { var a = top + ring[k]; var b = top + ring[(k + 1) % 4]; Tri(m, a, b, tip, (ring[k] + ring[(k + 1) % 4]).normalized + Vector3.down * .3f); }
            }
            /// Snow along the top of an outline: a lumpy, rounded bank a little deeper than the board, drifting over its front.
            internal void SnowCap(List<Vector2> outline, float depth, int seed, float thick)
            {
                float minX = outline.Min(q => q.x), maxX = outline.Max(q => q.x); int N = Mathf.Max(8, Mathf.RoundToInt((maxX - minX) / .06f));
                float Top(float x)
                {
                    float best = float.MinValue;
                    for (int i = 0; i < outline.Count; i++)
                    {
                        var a = outline[i]; var b = outline[(i + 1) % outline.Count]; if ((a.x - x) * (b.x - x) > 0 || Mathf.Abs(b.x - a.x) < 1e-5f) { if (Mathf.Abs(a.x - x) < 1e-5f) best = Mathf.Max(best, a.y); continue; }
                        best = Mathf.Max(best, Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x)));
                    }
                    return best;
                }
                float dz = depth / 2 + .012f; Vector3[] prev = null;
                // snow that sparkles, and shrinks/slides by the sign's state (uv3.w: its height over the board's top here)
                Fx(3, 0, (seed % 97) / 97f); LocalPivot = new Vector3(0, outline.Max(q => q.y), 0); ExtraOf = q => Mathf.Max(0, q.y - (Top(q.x) - .004f));
                for (int k = 0; k <= N; k++)
                {
                    float x = Mathf.Lerp(minX + .01f, maxX - .01f, k / (float)N); float y = Top(x) - .004f; float edge = Mathf.Min(1, Mathf.Min(k, N - k) / 2.5f);
                    float t = thick * (.55f + .45f * Mathf.PerlinNoise(x * 6.1f + seed % 97, seed % 53 * .1f)) * Mathf.Lerp(.35f, 1f, edge); float over = .012f + .02f * Mathf.PerlinNoise(x * 4.3f, seed % 31) * edge;
                    var sec = new[] { new Vector3(x, y - over * .6f, -dz - over * .6f), new Vector3(x, y + t * .65f, -dz - over), new Vector3(x, y + t, -dz * .3f), new Vector3(x, y + t * .9f, dz * .4f), new Vector3(x, y + t * .5f, dz), new Vector3(x, y, dz) };
                    if (prev != null) for (int i = 0; i + 1 < sec.Length; i++) { var nrm = Vector3.Cross(sec[i + 1] - sec[i], Vector3.right); if (nrm.y < -.01f || (Mathf.Abs(nrm.y) < .01f && nrm.z > 0)) nrm = -nrm; Quad("Fresh snow", prev[i], sec[i], sec[i + 1], prev[i + 1], (nrm.normalized + Vector3.up * .3f).normalized); }
                    else for (int i = 1; i + 1 < sec.Length; i++) Tri("Fresh snow", sec[0], sec[i], sec[i + 1], Vector3.left);
                    if (k == N) for (int i = 1; i + 1 < sec.Length; i++) Tri("Fresh snow", sec[0], sec[i], sec[i + 1], Vector3.right);
                    prev = sec;
                }
                Plain();
            }
            /// The mesh: with the lettering shaders every paint in one draw (palette slots in colour.r) and the glow in a second; without
            /// them, one submesh per paint as before and no glow.
            internal (Mesh mesh, List<string> names) Bake(string name, bool fx)
            {
                if (v.Count == 0) return (null, null);
                var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                var paints = order.Where(o => o != GlowPaint).ToList();
                if (fx)
                {
                    var slot = order.Select(o => o == GlowPaint ? -1 : LetteringFx.PaintIndex(o, Paint(o))).ToArray();
                    var c = new List<Color32>(col);
                    for (int i = 0; i < c.Count; i++) if (!glowV[i] && c[i].r < slot.Length && slot[c[i].r] >= 0) c[i] = new Color32((byte)slot[c[i].r], 0, 0, 255);
                    mesh.SetColors(c); mesh.SetUVs(2, u2); mesh.SetUVs(3, u3);
                    var solid = new List<int>(); foreach (var p in paints) solid.AddRange(tris[p]);
                    bool glows = tris.ContainsKey(GlowPaint) && tris[GlowPaint].Count > 0;
                    mesh.subMeshCount = glows ? 2 : 1; mesh.SetTriangles(solid, 0, false); if (glows) mesh.SetTriangles(tris[GlowPaint], 1, false);
                    mesh.RecalculateBounds(); var bounds = mesh.bounds; bounds.Expand(.8f); mesh.bounds = bounds;   // swinging, falling snow
                    mesh.UploadMeshData(true);
                    return (mesh, glows ? new List<string> { "\u0002board", GlowPaint } : new List<string> { "\u0002board" });
                }
                mesh.subMeshCount = paints.Count;
                for (int i = 0; i < paints.Count; i++) mesh.SetTriangles(tris[paints[i]], i, false);
                mesh.RecalculateBounds(); mesh.UploadMeshData(true); return (mesh, paints);
            }
        }

        // ---- the family, side by side (for the probe's sheet) ------------------------------------------------------------------
        internal static GameObject[] Showcase(Vector3 at)
        {
            var root = new GameObject("Festive lettering showcase"); root.transform.position = at;
            var list = new List<GameObject>();
            var samples = new (Treatment t, string text, float w, float h, bool outdoors)[]
            {
                (Treatment.Enamel, L.T("НОЭЛЬ-ЭКСПРЕСС"), 3.2f, .5f, true), (Treatment.Carved, L.T("ЗИМНЕЕ СТЕКЛО"), 3.6f, .55f, true), (Treatment.Painted, L.T("КАССА"), 2.0f, .6f, true),
                (Treatment.Gilt, L.T("ЗИМНЕЕ СТЕКЛО"), 3.4f, .7f, true), (Treatment.Frost, L.T("ЛЕДНИК"), 2.2f, .65f, true), (Treatment.Marquee, L.T("ЗВЁЗДНОЕ КАБАРЕ"), 2.6f, .95f, false),
                (Treatment.Chalk, L.T("<b>Мастерская Деда Мороза</b>\n<size=70%>свободно</size>"), 2.0f, 1.05f, false), (Treatment.Gingerbread, L.T("ЗИМНЯЯ ЛАВКА"), 2.0f, .55f, false),
            };
            for (int i = 0; i < samples.Length; i++)
            {
                var s = samples[i]; var holder = new GameObject("Showcase • " + s.t); holder.transform.SetParent(root.transform, false); holder.transform.localPosition = new Vector3(i * 7f, 0, 0);
                // Signs face the reader at -z of their node.
                var b = new Batch(holder.transform, "sign");
                b.Sign(new SignSpec { Id = "showcase " + s.t, T = s.t, Text = s.text, At = Vector3.zero, Normal = Vector3.back, Width = s.w, Height = s.h, Outdoors = s.outdoors, Wrap = s.t == Treatment.Chalk, Rods = s.t == Treatment.Enamel || s.t == Treatment.Painted ? .25f : 0 }, "Showcase lettering " + s.t);
                b.Finish(); list.Add(holder);
            }
            Debug.Log("[Starlight Cabaret] FestiveLettering showcase: " + list.Count + " treatments, fonts " + FontsLoaded + (LastProblem != null ? ", problem: " + LastProblem : ""));
            return list.ToArray();
        }
    }
}
