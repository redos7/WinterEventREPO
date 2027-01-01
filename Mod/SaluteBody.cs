using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The fireworks as things (Authoring/GuestFireworks/models.py): in the hand, stuck into the snow, their fuse burning, the rocket on
    // its way up, the wheel turning, the box that shakes with each shot, and what is left of them falling to ash.
    internal sealed class SaluteBody
    {
        static ShowPieces pieces; static readonly Dictionary<string, (Mesh mesh, string[] finishes)> models = new Dictionary<string, (Mesh, string[])>(); static readonly Dictionary<string, Texture2D> sheets = new Dictionary<string, Texture2D>(); static readonly Dictionary<string, Vector3[]> fuses = new Dictionary<string, Vector3[]>();
        static byte[] Bytes(string name) { using var s = SaluteArt.Open(name) ?? throw new FileNotFoundException("Missing firework", name); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
        static (Mesh mesh, string[] finishes) Model(string name) { if (models.TryGetValue(name, out var m) && m.mesh) return m; pieces ??= new ShowPieces(Bytes("fireworks.bin")); var mesh = pieces.Read(name, out var f); return models[name] = (mesh, f); }
        internal static Texture2D Loaded(string name) => sheets.TryGetValue(name, out var t) && t ? t : null;
        static Texture2D Sheet(string name, bool linear)
        {
            if (sheets.TryGetValue(name, out var t) && t) return t; t = new Texture2D(2, 2, TextureFormat.RGB24, true, linear) { name = "Firework " + name, filterMode = FilterMode.Trilinear, anisoLevel = 6, wrapMode = TextureWrapMode.Clamp }; ImageConversion.LoadImage(t, Bytes(name), false); if (name != "labels-n.jpg") t.Compress(true); t.Apply(false, true); return sheets[name] = t;
        }
        static Material Finish(string finish) => SaluteArt.Paint("SaluteSolid", "finish " + finish, m =>
        {
            void Set(float r, float g, float b, float metal, float smooth, string relief = null, float tile = 1, float bump = 1, float through = 0)
            {
                m.SetColor("_Color", new Color(r, g, b)); m.SetFloat("_Metal", metal); m.SetFloat("_Smooth", smooth); m.SetFloat("_Bump", bump); m.SetFloat("_Through", through);
                if (relief != null) { m.SetTexture("_Relief", ShowArt.Relief(relief)); m.SetTextureScale("_Relief", new Vector2(tile, tile)); m.SetTextureScale("_MainTex", new Vector2(tile, tile)); }
            }
            switch (finish)
            {
                case "label": Set(1, 1, 1, 1, 1); m.SetTexture("_MainTex", Sheet("labels.jpg", false)); m.SetTexture("_Finish", Sheet("labels-f.jpg", true)); m.SetTexture("_Relief", Sheet("labels-n.jpg", true)); break;
                case "striped": Set(1, 1, 1, 0, .42f, null); m.SetTexture("_MainTex", Stripes()); break;
                case "wood": Set(.60f, .39f, .22f, 0, .30f, "wood", 2); break; case "string": Set(.62f, .50f, .33f, 0, .12f, "wood", 3); break; case "card": Set(.55f, .42f, .29f, 0, .16f, "paper", 2); break; case "clay": Set(.40f, .35f, .32f, 0, .10f, "paper", 3); break;
                case "gold": Set(1, .72f, .30f, .80f, .70f); break; case "silver": Set(.86f, .90f, .97f, .70f, .70f); break; case "foil": Set(1, .75f, .34f, .92f, .80f, "foil", 1.5f, .8f); break; case "silverfoil": Set(.84f, .90f, 1, .92f, .82f, "foil", 1.5f, .8f); break; case "steel": Set(.70f, .72f, .76f, .95f, .60f); break;
                case "red": Set(.70f, .05f, .07f, 0, .50f, "paper", 2, .6f); break; case "green": Set(.03f, .42f, .20f, 0, .52f, "paper", 2, .6f); break; case "violet": Set(.30f, .10f, .58f, 0, .52f, "paper", 2, .6f); break; case "turquoise": Set(.03f, .50f, .52f, 0, .55f, "paper", 2, .6f); break; case "nightblue": Set(.05f, .08f, .24f, 0, .45f, "paper", 2, .6f); break;
                case "tissue": Set(.78f, .06f, .10f, 0, .28f, "paper", 3, 1.2f, .5f); break; case "thread": Set(1, .70f, .26f, .85f, .66f); break; case "greensilk": Set(.05f, .60f, .28f, 0, .66f, "wood", 1, .4f, .4f); break; case "violetsilk": Set(.42f, .14f, .74f, 0, .66f, "wood", 1, .4f, .4f); break; case "turquoisesilk": Set(.05f, .62f, .62f, 0, .66f, "wood", 1, .4f, .4f); break;
                case "snowwax": Set(.90f, .94f, 1, 0, .72f, "paper", 1, .4f, .12f); break; case "ice": Set(.50f, .78f, 1, .05f, .95f, null, 1, 1, .75f); m.SetColor("_Own", new Color(.02f, .05f, .09f)); break;
                case "iron": Set(.11f, .11f, .12f, .7f, .42f); break; case "beak": Set(1, .55f, .08f, .3f, .7f); break; case "jet": Set(.02f, .02f, .03f, 0, .92f); break; case "hole": Set(.012f, .010f, .010f, 0, 0); break; case "fuse": Set(.20f, .46f, .24f, 0, .25f, "wood", 1); break;
                default: Set(.8f, .8f, .8f, 0, .4f); break;
            }
        });
        static Texture2D Stripes()
        {
            if (sheets.TryGetValue("stripes", out var t) && t) return t; const int n = 128; t = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Firework stripes", anisoLevel = 6 }; var px = new Color[n * n]; var red = new Color(.72f, .07f, .10f); var cream = new Color(.95f, .89f, .76f); var gold = new Color(.86f, .62f, .22f);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float u = Mathf.Repeat((x + y * 1.0f) / n * 4, 1), e = Mathf.SmoothStep(0, 1, (.5f - Mathf.Abs(u - .5f) - .24f) * 26); var c = Color.Lerp(cream, red, e); if (Mathf.Abs(Mathf.Abs(u - .5f) - .30f) < .025f) c = gold; px[y * n + x] = c * (.96f + .04f * Mathf.PerlinNoise(x * .4f, y * .4f)); } t.SetPixels(px); t.Apply(true, true); return sheets["stripes"] = t;
        }
        /// The way of a fuse, out of the model itself: the middle of its corners from the powder to the end.
        static Vector3[] FusePath(string model)
        {
            if (fuses.TryGetValue(model, out var way)) return way; way = new Vector3[17]; var (mesh, finishes) = Model(model); int s = Array.IndexOf(finishes, "fuse"); if (s < 0) return fuses[model] = null; var v = mesh.vertices; var along = new List<Vector4>(); mesh.GetUVs(1, along); var n = new int[17]; var sum = new Vector3[17];
            foreach (int i in mesh.GetIndices(s)) { int k = Mathf.RoundToInt(along[i].x * 16); sum[k] += v[i]; n[k]++; } for (int k = 0; k < 17; k++) way[k] = n[k] > 0 ? sum[k] / n[k] : way[Mathf.Max(0, k - 1)]; return fuses[model] = way;
        }
        static string Name(int kind) => kind switch { 40 => "Candle", 41 => "Bloom", 42 => "Willow", 43 => "Flake", 44 => "Bird", 45 => "Veil", 46 => "Tripod", 47 => "Battery", _ => "Crate" };
        /// How large it is in the hand and in its picture, and where it is held.
        internal static float InHand(int kind) => kind == 46 ? .95f : kind == 47 ? .74f : kind == 48 ? .66f : kind == 40 ? .90f : .80f;
        static Vector3 Held(int kind) => kind switch { 46 => new Vector3(0, .15f, 0), 47 => new Vector3(0, .10f, 0), 48 => new Vector3(0, .12f, 0), 40 => new Vector3(0, .035f, 0), _ => new Vector3(0, .24f, 0) };
        internal static float Mouth => .404f;
        /// The whirligig over its little tripod.
        const float Hub = .20f;

        internal readonly GameObject Root; readonly int kind; readonly MeshRenderer body, wheel, stand; readonly MeshRenderer ember, spray, flame; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(), other = new MaterialPropertyBlock(); readonly Vector3[] fuse; Vector3 smoked; readonly float seed;
        static readonly int Char = Shader.PropertyToID("_Char"), Hot = Shader.PropertyToID("_Hot"), End = Shader.PropertyToID("_End"), T = Shader.PropertyToID("_T"), Level = Shader.PropertyToID("_Level"), Age = Shader.PropertyToID("_Age"), Foot = Shader.PropertyToID("_Foot"), Share = Shader.PropertyToID("_Share");
        internal SaluteBody(Transform parent, int kind, bool burns, bool hard = false)
        {
            this.kind = kind; seed = kind * .37f; Root = new GameObject("Firework " + kind); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0; body = Part(Name(kind)); if (kind == 46) { wheel = Part("Whirligig"); wheel.transform.localPosition = Vector3.up * Hub; } if (hard && kind < 46) stand = Part("Foot"); fuse = FusePath(kind == 46 ? "Whirligig" : Name(kind)); if (!burns) return;
            ember = ShowArt.Card(Root.transform, "Burning point", ShowArt.Paint("ShowFlame", "salute fuse", m => { m.SetFloat("_Mode", 3); m.SetVector("_Size", new Vector4(.024f, .024f, 0, 0)); m.SetFloat("_Pixel", .004f); m.renderQueue = 3012; }), .5f); spray = ShowArt.Glow(Root.transform, "Spray of the fuse", "SparksFar", ShowArt.Paint("GoldenRain", "salute spray", m => { m.SetFloat("_Fuse", 1); m.SetTexture("_Ground", Flat()); m.renderQueue = 3012; }), new Bounds(Vector3.zero, Vector3.one * 5)); flame = Shell.Card(Root.transform, "Its fire", 2); ember.enabled = spray.enabled = false;
        }
        static Texture2D Flat() { if (sheets.TryGetValue("flat", out var t) && t) return t; t = new Texture2D(2, 2, TextureFormat.RGFloat, false, true) { name = "Nothing below" }; t.SetPixels(new[] { Color.clear, Color.clear, Color.clear, Color.clear }); t.Apply(false, true); return sheets["flat"] = t; }
        MeshRenderer Part(string model) { var (mesh, finishes) = Model(model); var go = new GameObject(model); go.transform.SetParent(Root.transform, false); go.layer = Root.layer; go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = Array.ConvertAll(finishes, Finish); r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; return r; }
        void Wear(float soot, float softness, float ash, float tall, float hot, float end)
        {
            block.SetVector(Char, new Vector4(soot, softness, ash, tall)); block.SetFloat(Hot, hot); block.SetFloat(End, end); body.SetPropertyBlock(block); if (wheel) { block.SetVector(Char, new Vector4(9, softness, ash, .1f)); wheel.SetPropertyBlock(block); }
        }
        internal bool Shown { set { if (wheel) { wheel.enabled = value; return; } if (body.enabled != value) body.enabled = value; } }
        /// The little foot a rocket has left behind.
        internal void Ash(float ash) { if (!stand) return; other.Clear(); other.SetVector(Char, new Vector4(9, .02f, ash, .062f)); stand.SetPropertyBlock(other); }
        /// In a hand, in a picture, on the way down to the ground (`size` grows to 1): the thing alone.
        internal void Carry(Vector3 grip, Quaternion turn, float size) { Root.transform.localScale = Vector3.one * size; Root.transform.SetPositionAndRotation(grip - turn * (Held(kind) * size), turn); }
        internal void Unlit() { Wear(9, .02f, 0, 1, 0, 2); if (ember) ember.enabled = spray.enabled = flame.enabled = false; }
        /// The fuse: 0 whole, 1 burnt. Its light too.
        internal void Burn(float share, float clock, float distance)
        {
            bool on = share > 0 && share < 1 && fuse != null; Wear(9, .02f, 0, 1, 0, share <= 0 ? 2 : share >= 1 ? -1 : 1 - share); if (!ember) return; ember.enabled = on && distance < 60; spray.enabled = on && distance < 26; if (!on) return;
            float k = Mathf.Clamp01(1 - share) * 16; int i = Mathf.Min(15, (int)k); var tip = Vector3.Lerp(fuse[i], fuse[i + 1], k - i); if (wheel) tip = wheel.transform.localPosition + wheel.transform.localRotation * tip; ember.transform.localPosition = tip; var w = Root.transform.TransformPoint(tip); float flick = .86f + .14f * Mathf.PerlinNoise(clock * 11, seed * 7);
            other.Clear(); other.SetFloat(T, clock); other.SetFloat(Level, flick * 1.5f); ember.SetPropertyBlock(other); other.Clear(); other.SetFloat(Age, clock % 600 + .4f); other.SetVector(Foot, new Vector4(w.x, w.y, w.z, 0)); other.SetFloat(Share, .55f); spray.SetPropertyBlock(other); SaluteSky.Shine(w + Vector3.up * .06f, new Color(1.4f, .62f, .2f), .55f * flick, .55f);
        }
        /// A rocket on its way: where its tail is and which way it flies.
        internal void Fly(Vector3 tail, Vector3 way, float age)
        {
            FuseOut(); if (wheel) { wheel.transform.position = tail; wheel.transform.localRotation = Quaternion.Euler(0, age * 2300, 0); Shell.Glow(flame, other, tail, new Color(1.5f, .9f, .5f), 1.2f, .34f, 2.5f, age, seed); return; }
            if (stand && stand.transform.parent == Root.transform) { stand.transform.SetParent(Root.transform.parent, true); } var turn = Quaternion.FromToRotation(Vector3.up, way.normalized) * Quaternion.Euler(0, age * 320, 0); Root.transform.SetPositionAndRotation(tail - turn * (Vector3.up * .36f), turn); Wear(9, .02f, 0, 1, 0, -1);
            Shell.Glow(flame, other, tail - way.normalized * .05f, new Color(1.5f, .8f, .35f), 1.6f * Mathf.Clamp01(age * 20), .30f, 2.5f, age, seed);
        }
        internal void Turn(float radians) { if (wheel) wheel.transform.localRotation = Quaternion.Euler(0, radians * Mathf.Rad2Deg, 0); }
        /// What burns down where it stands: soot from above, a last glow, ash.
        void FuseOut() { if (ember) ember.enabled = spray.enabled = false; }
        internal void Spend(float soot, float hot, float ash) { FuseOut(); Wear(soot, .03f, ash, kind == 46 ? .22f : kind == 47 ? .23f : kind == 48 ? .32f : .43f, hot, -1); if (flame) flame.enabled = false; }
        internal void Kick(Vector3 by, float tilt) { body.transform.localPosition = by; body.transform.localRotation = Quaternion.Euler(tilt, 0, tilt * .6f); }
        /// For its picture: nothing but the thing itself.
        internal void Still() { Unlit(); if (kind > 40 && kind < 46) { block.SetFloat("_Cut", .27f); body.SetPropertyBlock(block); body.localBounds = new Bounds(new Vector3(0, .50f, .03f), new Vector3(.24f, .50f, .14f)); } foreach (var r in new[] { ember, spray, flame }) if (r) r.gameObject.SetActive(false); }
        internal void Drop() { if (stand && stand.transform.parent != Root.transform) Kill(stand.gameObject); Kill(Root); }
        static void Kill(GameObject go) { if (!go) return; go.SetActive(false); if (Application.isPlaying) UnityEngine.Object.Destroy(go); else UnityEngine.Object.DestroyImmediate(go); }
        /// Read a step at a time while the hall is built.
        internal static System.Collections.IEnumerator Warm() { foreach (string m in new[] { "Candle", "Bloom", "Willow", "Flake", "Bird", "Veil", "Tripod", "Whirligig", "Battery", "Crate", "Foot" }) { Model(m); yield return null; } Sheet("labels.jpg", false); yield return null; Sheet("labels-f.jpg", true); Sheet("labels-n.jpg", true); yield return null; }
        internal static void Forget() { foreach (var m in models.Values) if (m.mesh) UnityEngine.Object.Destroy(m.mesh); foreach (var t in sheets.Values) if (t) UnityEngine.Object.Destroy(t); models.Clear(); sheets.Clear(); fuses.Clear(); pieces = null; }
    }
}
