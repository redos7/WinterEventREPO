using UnityEngine;

namespace StarlightCabaret
{
    // A guest's own glass bauble (GlassBauble.shader): one of eight blown forms, four paintings, eight colours, its owner's name
    // and the year in gold. In a hand it hangs from its ribbon, swings with every step and turns slowly back.
    internal sealed class BaubleLook
    {
        internal const int Forms = 8, Paintings = 4, Colours = 8; internal const float Ribbon = .062f; // the loop's top over the glass's own origin
        static readonly string[] Names = { "ball", "icicle", "cone", "star", "house", "fox", "train", "clock" };
        /// Where the name stands: middle x, y, width, height. On the ball on its glass, on all the smaller forms on the plate its ribbon carries.
        static readonly Vector4 OnGlass = new Vector4(0, -.084f, .084f, .034f), OnPlate = new Vector4(0, .0225f, .0650f, .0250f);
        internal static readonly Color[] Hues = { new Color(.72f, .035f, .07f), new Color(.05f, .16f, .62f), new Color(.03f, .36f, .17f), new Color(.86f, .52f, .12f), new Color(.40f, .09f, .52f), new Color(.80f, .84f, .92f), new Color(.86f, .30f, .36f), new Color(.05f, .46f, .56f) };
        static readonly int Hue = Shader.PropertyToID("_Hue"), LookId = Shader.PropertyToID("_Look"), T = Shader.PropertyToID("_T");
        // What the glass mirrors: the yard with its tree lit, as one sees it from just before the tree. Taken there once, without guests, and shipped.
        // (Up to 2.38.0 every game took it for itself, a side a frame and again every 45 s: 2.4 s the first time, 80 to 90 ms each time after that.)
        internal static Texture Hall => ShowArt.Round("bauble-yard.png");
        /// The sheet the names are written on (one cell a name, in rows of ten).
        internal static Texture NameSheet; internal static readonly Vector4 Grid = new Vector4(10, 25, 0, 0);

        /// Which one: form in bits 0..2, painting 3..4, colour 5..7.
        internal static uint Pack(int form, int painting, int colour) => (uint)(form & 7 | (painting & 3) << 3 | (colour & 7) << 5);
        internal static int Form(uint v) => (int)(v & 7); internal static int Painting(uint v) => (int)(v >> 3 & 3); internal static int Colour(uint v) => (int)(v >> 5 & 7);
        internal static Vector4 Dress(uint v, int cell, float seed) => new Vector4(Painting(v), cell, seed, 1);
        internal static Mesh Shape(int form, bool far) => ShowArt.Mesh("B " + Names[form] + (far ? " far" : ""));
        internal static Material Glass(int form, bool many = false)
        {
            var m = ShowArt.Paint("GlassBauble", "bauble " + Names[form] + (many ? " in rows" : ""), p => { p.SetVector("_Plate", form == 0 ? OnGlass : OnPlate); p.SetVector("_Grid", Grid); p.SetTexture("_Frost", ShowArt.Sheet("frost.jpg", true)); p.SetTexture("_Skyline", ShowArt.Sheet("lantern.jpg", true)); p.enableInstancing = many; });
            if (Hall) m.SetTexture("_Hall", Hall); if (NameSheet) m.SetTexture("_Names", NameSheet); return m;
        }
        internal static Material Brass => ShowArt.Solids("bauble", "B cap")[0]; internal static Material Satin => ShowArt.Solids("bauble", "B ribbon")[0];

        internal readonly GameObject Root; readonly Transform hang; readonly MeshRenderer glass; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); uint which = uint.MaxValue; readonly float seed;
        Vector2 lean, speed; float turn, spin; Vector3 was, wasGoing; bool began;
        internal BaubleLook(Transform parent, int number)
        {
            seed = ShowArt.Hash(number * .377f); Root = new GameObject("Glass bauble"); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0; hang = new GameObject("Hanging").transform; hang.SetParent(Root.transform, false); hang.gameObject.layer = Root.layer;
            var drop = new GameObject("Under the ribbon").transform; drop.SetParent(hang, false); drop.localPosition = Vector3.down * Ribbon; drop.gameObject.layer = Root.layer; glass = ShowArt.Part(drop, "Glass", "B ball", Glass(0)); ShowArt.Part(drop, "Cap", "B cap", ShowArt.Solids("bauble", "B cap")); ShowArt.Part(drop, "Ribbon", "B ribbon", ShowArt.Solids("bauble", "B ribbon"));
        }
        internal void Set(uint v) { if (v == which) return; which = v; int form = Form(v); glass.GetComponent<MeshFilter>().sharedMesh = Shape(form, false); glass.sharedMaterial = Glass(form); }
        /// A push from outside: a finger, a neighbour, the floor's shake.
        internal void Knock(Vector3 push) { speed += new Vector2(push.z, -push.x) * 60; spin += push.x * 200 + push.y * 90; }
        internal void Draw(float clock, float dt, Vector3 top, Quaternion facing, uint v, int cell, bool still = false)
        {
            Set(v); Root.transform.SetPositionAndRotation(top, facing); block.Clear(); block.SetColor(Hue, Hues[Colour(v)]); block.SetVector(LookId, Dress(v, cell, seed)); block.SetFloat(T, clock); glass.SetPropertyBlock(block); if (still) { hang.localRotation = Quaternion.identity; return; }
            // A pendulum of a hand's length under a finger that is never quite still; what the hand does to it is felt as acceleration.
            float h = Mathf.Clamp(dt, .001f, .05f); var going = (top - was) / h; if (!began || going.magnitude > 9) { began = true; going = Vector3.zero; wasGoing = Vector3.zero; } var pull = Quaternion.Inverse(facing) * Vector3.ClampMagnitude((going - wasGoing) / h, 26); was = top; wasGoing = going;
            for (int n = 0; n < 3; n++) { float s = h / 3; speed += new Vector2(-pull.z, pull.x) * (s * 9) - lean * (s * 78) - speed * (s * 1.15f); lean += speed * s; spin += (-turn * 3.2f - spin * .55f) * s; turn += spin * s; }
            lean = Vector2.ClampMagnitude(lean, 62); if (Mathf.Abs(spin) < 3 && Mathf.Abs(turn) < 6) spin += 26 * Mathf.Sin(clock * .6f + seed * 9) * h; hang.localRotation = Quaternion.Euler(lean.x + 1.2f * Mathf.Sin(clock * 1.9f + seed * 5), turn, lean.y + 1.2f * Mathf.Cos(clock * 1.6f + seed * 7));
        }
        internal void Drop() { if (Root) { Root.SetActive(false); Object.Destroy(Root); } }
    }
}
