using UnityEngine;

namespace StarlightCabaret
{
    // A sky lantern: opened in the hands, lit, filled with warm air until it pulls, let go with a wish; it rises over the
    // estate, sways, is carried off by the wind, gets small and goes out.
    internal sealed class SkyLanternLook
    {
        /// In the hands: opened, the wick lit, and full after this many seconds. Aloft: how long it burns, and is seen.
        internal const float Opened = .9f, Lit = 1.5f, Full = 8.5f, Aloft = 95, Dying = 11, Gone = Aloft + 6;
        static readonly int Fill = Shader.PropertyToID("_Fill"), Fire = Shader.PropertyToID("_Fire"), T = Shader.PropertyToID("_T"), SeedId = Shader.PropertyToID("_Seed"), Tint = Shader.PropertyToID("_Tint"),
            Flutter = Shader.PropertyToID("_Flutter"), Least = Shader.PropertyToID("_Least"), Level = Shader.PropertyToID("_Level"), Lean = Shader.PropertyToID("_Lean"), Soot = Shader.PropertyToID("_Soot"), Size = Shader.PropertyToID("_Size");
        // Honey most of all, and among them coral, rose, pale gold and once in a while an ice-blue one.
        static readonly Color[] Papers = { new Color(1f, .90f, .68f), new Color(1f, .90f, .68f), new Color(1f, .80f, .66f), new Color(1f, .74f, .72f), new Color(1f, .95f, .80f), new Color(.80f, .90f, 1f) };

        internal readonly GameObject Root; internal readonly Light Lamp;
        readonly Transform body; readonly MeshRenderer paper, far, frame, flame, halo; MeshRenderer motes; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); readonly float seed; readonly Color tint; internal float Seed => seed;

        internal SkyLanternLook(Transform parent, int number, bool light)
        {
            seed = ShowArt.Hash(number * .713f); tint = Papers[(int)(ShowArt.Hash(number * 1.37f + 3) * .999f * Papers.Length)];
            Root = new GameObject("Sky lantern"); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0; body = new GameObject("Swaying").transform; body.SetParent(Root.transform, false); body.gameObject.layer = Root.layer;
            var sheet = ShowArt.Paint("SkyLantern", "lantern paper", m => { m.SetTexture("_MainTex", ShowArt.Sheet("lantern.jpg", true)); m.SetTexture("_Relief", ShowArt.Sheet("lantern-n.jpg", true)); });
            paper = ShowArt.Part(body, "Paper", "Lantern", sheet); far = ShowArt.Part(body, "Paper from afar", "LanternFar", sheet); far.gameObject.SetActive(false);
            var box = new Bounds(new Vector3(0, .32f, 0), new Vector3(.62f, .80f, .62f)); paper.localBounds = far.localBounds = box;
            frame = ShowArt.Part(body, "Hoop", "LanternFrame", ShowArt.Solids("lantern", "LanternFrame"));
            flame = ShowArt.Card(body, "Flame", ShowArt.Paint("ShowFlame", "lantern flame", m => { m.SetFloat("_Mode", 0); m.SetVector("_Size", new Vector4(.036f, .150f, 0, 0)); m.renderQueue = 2990; }), .5f); flame.transform.localPosition = new Vector3(0, .012f, 0);
            halo = ShowArt.Card(body, "Its light in the air", ShowArt.Paint("ShowFlame", "lantern halo", m => { m.SetFloat("_Mode", 2); m.SetVector("_Size", new Vector4(.62f, .62f, 0, 0)); m.SetFloat("_Pixel", .034f); m.SetFloat("_Least", .62f); }), 40); halo.transform.localPosition = new Vector3(0, .24f, 0);
            if (light) Lamp = ShowArt.Lamp(body, "Lantern light", new Color(1, .50f, .16f), 4.6f); if (Lamp) Lamp.transform.localPosition = new Vector3(0, .10f, 0);
        }

        /// How full it is after so many seconds in the hands.
        internal static float Filled(float held)
        {
            float x = Mathf.Clamp01((held - Lit) / (Full - Lit)); // slowly at first, then the crown stands up, then it only grows tight
            return Mathf.Clamp01(.10f * ShowArt.Span(0, Opened, held) + .90f * (1 - Mathf.Pow(1 - x, 1.7f)));
        }
        /// Pulls at the hands: 0 hangs, 1 wants to go.
        internal static float Pull(float held) => ShowArt.Span(.72f, 1, Filled(held));

        void Draw(float clock, float fill, float fire, float flutter, float least, Vector3 lean, float distance)
        {
            float breath = fire * (.90f + .07f * Mathf.Sin(clock * 9.1f + seed * 20) * Mathf.Sin(clock * 5.3f) + .06f * Mathf.PerlinNoise(clock * 3.7f, seed * 9));
            var at = new Vector3(lean.x * .4f + .006f * Mathf.Sin(clock * 3.3f + seed * 9), .075f + .012f * Mathf.Sin(clock * 6.1f), lean.z * .4f + .006f * Mathf.Cos(clock * 2.9f));
            bool close = distance < 9; if (paper.gameObject.activeSelf != close) { paper.gameObject.SetActive(close); far.gameObject.SetActive(!close); }
            if (frame.gameObject.activeSelf != distance < 11) frame.gameObject.SetActive(distance < 11); if (flame.gameObject.activeSelf != distance < 26) flame.gameObject.SetActive(distance < 26);
            block.Clear(); block.SetFloat(Fill, fill); block.SetVector(Fire, new Vector4(at.x, at.y, at.z, breath)); block.SetFloat(T, clock); block.SetFloat(SeedId, seed); block.SetColor(Tint, tint); block.SetFloat(Flutter, flutter); block.SetFloat(Least, least); block.SetFloat(Soot, ShowArt.Ease(fire * .5f)); (close ? paper : far).SetPropertyBlock(block);
            block.Clear(); block.SetFloat(Level, breath); block.SetFloat(T, clock); block.SetFloat(SeedId, seed); block.SetVector(Lean, lean); if (flame.gameObject.activeSelf) flame.SetPropertyBlock(block);
            // The breath of light is hardly there in the hand and all there is of it from across the valley.
            // Wide and soft in the open air, so that it stays a light in the sky when the paper itself has become small.
            float away = Mathf.InverseLerp(3, 16, distance), veil = Mathf.InverseLerp(20, 70, distance); block.SetVector(Size, new Vector4(Mathf.Lerp(.62f, 1.30f, away), 0, 0, 0)); block.SetFloat(Level, breath * Mathf.Lerp(.10f, .95f, away) * Mathf.Lerp(1, .55f, veil) * Mathf.Lerp(.35f, 1, fill)); block.SetColor(Tint, Color.Lerp(new Color(1, .52f, .18f), new Color(tint.r, tint.g * .72f, tint.b * .45f), .6f)); halo.SetPropertyBlock(block);
            if (Lamp) { Lamp.enabled = fire > .02f; Lamp.intensity = 1.9f * breath * Mathf.Lerp(.75f, 1, fill); }
        }

        /// In somebody's hands: where they hold the hoop, which way they face, and for how long they have had it.
        internal void Hold(float clock, float held, Vector3 hoop, Quaternion facing, float distance)
        {
            float fill = Filled(held), pull = Pull(held); Root.transform.SetPositionAndRotation(hoop + Vector3.up * (.05f * pull + .012f * pull * Mathf.Sin(clock * 2.3f + seed * 6)), facing); float wide = Mathf.Lerp(.40f, 1, ShowArt.Span(0, Opened * .6f, held)), tall = Mathf.Lerp(.085f, 1, ShowArt.Span(.12f, Opened, held)) * (1 + .06f * Mathf.Sin(held * 14) * Mathf.Exp(-held * 3) * (held > 0 ? 1 : 0)); Root.transform.localScale = new Vector3(wide, tall, wide); // folded: a flat bundle of paper on its hoop
            body.localRotation = Quaternion.Euler(3.0f * Mathf.Sin(clock * 1.7f + seed * 5) * (1 - .5f * pull), 0, 3.4f * Mathf.Sin(clock * 1.3f + seed * 8) * (1 - .5f * pull)); body.localPosition = Vector3.zero;
            float strike = held - Lit; float fire = strike <= 0 ? 0 : Mathf.Min(1, ShowArt.Span(0, .8f, strike) * (1 + .5f * Mathf.Exp(-strike * 3) * Mathf.Sin(strike * 21))) * Mathf.Lerp(.72f, 1, fill);
            Draw(clock, fill, fire, 1, .1f, Vector3.zero, distance);
        }
        /// Let go `age` seconds ago at `from`. The way is the same for everybody.
        internal void Fly(float clock, float age, float fullAtGo, Vector3 from, Vector3 wind, float distance)
        {
            var at = Way(age, seed, from, wind, out var tilt); Root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 40 * Mathf.Sin(age * .21f + seed * 6) + age * 4 * (seed - .5f), 0)); body.localRotation = Quaternion.Inverse(Root.transform.rotation) * tilt * Root.transform.rotation; body.localPosition = Vector3.zero;
            float die = Mathf.Clamp01((age - (Aloft - Dying)) / Dying), fire = (1 - ShowArt.Ease(die)) * (die > 0 ? .75f + .25f * Mathf.Sin(age * 13) * Mathf.Sin(age * 7.7f) : 1); if (die > .55f) fire *= .6f;
            // It grows a little as it goes, so that it stays a lantern to the eye for longer; at the end the dark takes it.
            float grow = Mathf.Lerp(1, 2.7f, ShowArt.Span(5, 40, age)) * (1 - ShowArt.Span(Aloft + 1, Gone, age)); Root.transform.localScale = Vector3.one * Mathf.Max(grow, .001f);
            // The wish goes with it: a last handful of golden motes shaken out of the mouth as it leaves.
            bool wish = age < 2.2f && distance < 25; if (wish && !motes) motes = ShowArt.Glow(Root.transform, "The wish", "SparksFar", ShowArt.Paint("GoldenRain", "fuse spray", m => { m.SetFloat("_Fuse", 1); }), new Bounds(Vector3.zero, Vector3.one * 3)); if (motes) motes.enabled = wish;
            if (wish) { var mouth = body.TransformPoint(0, -.02f, 0); block.Clear(); block.SetFloat("_Age", age + .4f); block.SetVector("_Foot", new Vector4(mouth.x, mouth.y, mouth.z, 0)); block.SetFloat("_Share", .55f * (1 - ShowArt.Span(.5f, 2.1f, age))); block.SetFloat("_Bright", .8f); motes.SetPropertyBlock(block); }
            float gust = Mathf.PerlinNoise(age * .35f, seed * 31) - .5f; Draw(clock, Mathf.Min(1.02f, fullAtGo + age * .12f), fire, .8f, .62f, new Vector3(wind.x, 0, wind.z) * .02f + new Vector3(gust, 0, -gust) * .02f, distance);
        }
        /// Where it is so many seconds after it was let go, and how it leans.
        internal static Vector3 Way(float age, float seed, Vector3 from, Vector3 wind, out Quaternion tilt)
        {
            float s = age - 1.6f * (1 - Mathf.Exp(-age / 1.6f)), rise = .44f * s + 3.4f * (1 - Mathf.Exp(-s / 5.5f)); // a hesitation, a swing up out of the hands, then so slowly that those of a minute stand over the yard together
            float carried = age * age / (age + 14); // the wind takes hold of it above the roofs
            float big = ShowArt.Span(1, 9, age), a = .42f * big; float x = a * Mathf.Sin(age * .62f + seed * 40) + .20f * big * Mathf.Sin(age * 1.31f + seed * 17), z = a * Mathf.Cos(age * .51f + seed * 23) + .16f * big * Mathf.Sin(age * 1.13f + seed * 5);
            var drift = Quaternion.Euler(0, (seed - .5f) * 34, 0) * new Vector3(wind.x, 0, wind.z) * (carried * .85f); float bob = .10f * big * Mathf.Sin(age * .93f + seed * 11);
            tilt = Quaternion.Euler(z * 11 + 5 * Mathf.Sin(age * 1.13f + seed * 9) * Mathf.Exp(-age * .05f), 0, -x * 11 + 5 * Mathf.Cos(age * 1.27f + seed * 3) * Mathf.Exp(-age * .05f)); // the light crown leads, the mouth hangs after
            return from + drift + new Vector3(x - a * Mathf.Sin(seed * 40) * (1 - big), rise + bob, z - a * Mathf.Cos(seed * 23) * (1 - big));
        }
        /// For a picture on a card: without what hangs in the air.
        internal void Still() { block.Clear(); paper.GetPropertyBlock(block); block.SetVector(Fire, new Vector4(0, .075f, 0, .42f)); paper.SetPropertyBlock(block); halo.gameObject.SetActive(false); if (Lamp) Lamp.enabled = false; }
        internal void Show(bool on) { if (Root.activeSelf != on) Root.SetActive(on); }
        internal void Drop() { if (Root) { Root.SetActive(false); Object.Destroy(Root); } }
    }
}
