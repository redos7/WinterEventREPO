using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The glasses of the new year on a guest's face: four digits and two rims of glass tube with gas in them. They come up,
    // settle on the nose, and strike one after another; then their colours wander slowly until midnight, when they take turns.
    internal sealed class GlassesLook
    {
        /// Between the eyes, from the socket costumes hang a hat on (measured on the stock rig).
        internal static readonly Vector3 OnHead = new Vector3(0, .1189f, .420f);
        internal const float PutOn = .62f, Struck = PutOn + 1.5f;
        static readonly int Lit = Shader.PropertyToID("_Lit"), Rims = Shader.PropertyToID("_Rims"), T = Shader.PropertyToID("_T"), Room = Shader.PropertyToID("_Room");
        internal readonly GameObject Root; internal readonly Light Lamp;
        readonly MeshRenderer solid, gas, glass, aura; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); readonly float seed; readonly float[] burn = new float[6];
        internal static readonly Color[] Gases = { new Color(1, .10f, .16f), new Color(1, .44f, .06f), new Color(.12f, 1, .46f), new Color(.10f, .56f, 1), new Color(.68f, .16f, 1) };

        internal GlassesLook(Transform head, int number, bool light)
        {
            seed = ShowArt.Hash(number * .531f); Root = new GameObject("Glasses of the year"); Root.transform.SetParent(head, false); Root.transform.localPosition = OnHead; Root.layer = head ? head.gameObject.layer : 0;
            Material Tube(string name, int part, BlendMode src, BlendMode dst, int z, int queue) => ShowArt.Paint("ShowNeon", name, m => { m.SetFloat("_Part", part); m.SetFloat("_Src", (float)src); m.SetFloat("_Dst", (float)dst); m.SetFloat("_Z", z); m.SetFloat("_Mask", part == 0 ? 15 : 14); m.renderQueue = queue; });
            solid = ShowArt.Part(Root.transform, "Frame", "Glasses", ShowArt.Solids("glasses", "Glasses")); Bounds Box(string mesh) => ShowArt.Mesh(mesh).bounds;
            gas = ShowArt.Glow(Root.transform, "Gas", "GlassesGas", Tube("gas", 0, BlendMode.One, BlendMode.Zero, 1, 2450), Box("GlassesGas")); glass = ShowArt.Glow(Root.transform, "Tubes", "GlassesGlass", Tube("glass", 1, BlendMode.One, BlendMode.OneMinusSrcAlpha, 0, 2995), Box("GlassesGlass")); aura = ShowArt.Glow(Root.transform, "Glow", "GlassesAura", Tube("aura", 2, BlendMode.One, BlendMode.One, 0, 3002), Box("GlassesAura"));
            if (light) { Lamp = ShowArt.Lamp(Root.transform, "Light on the face", Color.white, .62f); Lamp.transform.localPosition = new Vector3(0, .10f, .34f); }
        }
        /// Sixty pairs in one hall: beyond a few steps a sixth of the triangles, and no clear glass.
        bool? far; void Detail(float distance)
        {
            bool now = distance > (far == true ? 3.0f : 3.4f); if (far == now) return; far = now; void Take(MeshRenderer r, string mesh) => r.GetComponent<MeshFilter>().sharedMesh = ShowArt.Mesh(mesh); glass.enabled = !now;
            Take(solid, now ? "GlassesFar" : "Glasses"); solid.sharedMaterials = ShowArt.Solids("glasses", now ? "GlassesFar" : "Glasses"); Take(gas, now ? "GlassesGasFar" : "GlassesGas"); Take(aura, now ? "GlassesAuraFar" : "GlassesAura");
        }
        // A tube that catches: dead, a blink, two, and it burns.
        static float Strike(float x, float seed) => x <= 0 ? 0 : x > .75f ? 1 : ShowArt.Hash(Mathf.Floor(x * 17) + seed * 50) > .62f - x * .75f ? .35f + .8f * x : .03f;

        /// worn: seconds since they were put on; midnight: seconds since the clock struck twelve (NaN: not that hour).
        internal void Draw(float clock, float worn, float midnight, Color room, float distance)
        {
            // Up from the hand and onto the nose, one small bounce.
            float up = Mathf.Clamp01(worn / PutOn), ease = 1 - Mathf.Pow(1 - up, 3), knock = worn > PutOn ? Mathf.Exp(-(worn - PutOn) * 9) * Mathf.Sin((worn - PutOn) * 34) : 0;
            Root.transform.localPosition = OnHead + new Vector3(0, -.16f * (1 - ease) + .006f * knock, .30f * (1 - ease)); Root.transform.localRotation = Quaternion.Euler(-38 * (1 - ease) + 3.2f * knock, 0, 7 * (1 - ease)); Root.transform.localScale = Vector3.one * Mathf.Lerp(.62f, 1, ShowArt.Ease(up * 1.6f));
            for (int k = 0; k < 6; k++) burn[k] = Strike(worn - PutOn - .10f - (k < 4 ? .22f * k : .95f), seed + k);
            float hue = seed, pace = .035f;
            if (midnight >= 0 && midnight < 75)
            {
                // Twelve o'clock: one after another, then from both ends, then all together, over and over; never faster than twice a second.
                float beat = midnight * 2, part = Mathf.Repeat(beat, 24); int step = (int)part; float within = part - step, hit = Mathf.Exp(-within * 2.2f);
                for (int k = 0; k < 4; k++)
                {
                    float on = step < 12 ? (step % 4 == k ? 1.7f * hit + .35f : (step + 3) % 4 == k ? .55f * (1 - within) + .12f : .12f) : step < 20 ? ((step % 2 == 0) == (k == 0 || k == 3) ? .4f + 1.2f * hit : .15f) : .6f + 1.1f * hit; burn[k] *= on;
                }
                burn[4] *= .45f + .7f * (step % 2 == 0 ? hit : .2f); burn[5] *= .45f + .7f * (step % 2 == 1 ? hit : .2f); pace = .16f;
            }
            else if (Mathf.Repeat(clock * .11f + seed, 1) < .06f) { int k = (int)(ShowArt.Hash(Mathf.Floor(clock * .11f + seed)) * 3.99f); burn[k] *= .45f + .55f * ShowArt.Hash(Mathf.Floor(clock * 19)); } // now and then one tube stutters, as they do
            block.Clear(); block.SetVector(Lit, new Vector4(burn[0], burn[1], burn[2], burn[3])); block.SetVector(Rims, new Vector4(burn[4] * .9f, burn[5] * .9f, hue, pace)); block.SetFloat(T, clock); block.SetColor(Room, room);
            Detail(distance); gas.SetPropertyBlock(block); if (glass.enabled) glass.SetPropertyBlock(block); aura.SetPropertyBlock(block);
            if (Lamp)
            {
                float all = (burn[0] + burn[1] + burn[2] + burn[3] + burn[4] + burn[5]) / 6, h = Mathf.Repeat(hue + clock * pace + .25f, 1) * 5; int a = (int)h % 5; Lamp.color = Color.Lerp(Color.Lerp(Gases[a], Gases[(a + 1) % 5], ShowArt.Span(.25f, .75f, h - Mathf.Floor(h))), Color.white, .45f); Lamp.enabled = all > .02f; Lamp.intensity = .55f * all;
            }
        }
        /// In a hand, or on the counter: a faint glow in the tubes, to be seen at night and to say what they can do.
        internal void Carry(float clock, Vector3 at, Quaternion turn, Color room, float distance)
        {
            Root.transform.localScale = Vector3.one * .62f; Root.transform.SetPositionAndRotation(at - turn * new Vector3(0, .03f, 0), turn); float low = .42f + .06f * Mathf.Sin(clock * 1.7f + seed * 9);
            block.Clear(); block.SetVector(Lit, new Vector4(low, low, low, low)); block.SetVector(Rims, new Vector4(low, low, seed, .05f)); block.SetFloat(T, clock); block.SetColor(Room, room); Detail(distance); gas.SetPropertyBlock(block); glass.SetPropertyBlock(block); aura.SetPropertyBlock(block); if (Lamp) Lamp.enabled = false;
        }
        internal void Still() { aura.gameObject.SetActive(false); if (Lamp) Lamp.enabled = false; }
        internal void Show(bool on) { if (Root && Root.activeSelf != on) Root.SetActive(on); }
        internal void Drop() { if (Root) { Root.SetActive(false); Object.Destroy(Root); } }
    }
}
