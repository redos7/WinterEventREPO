using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Bit = StarlightCabaret.GoodsStage.Bit;

namespace StarlightCabaret
{
    // What a cocktail does to whoever drinks of it, for some twenty seconds: the world says on the guest's row whose effect, from when, till when
    // (`glow`, Server/src/bar.rs); the rest follows from its clock, so all who stand round see the same. Nothing of it covers the eyes: one's own
    // stays below or behind one's look, and is thinner than a friend's. The light feet of the milk of the moon are the motor's; here is only its dust.
    internal static class CocktailGlow
    {
        sealed class On
        {
            internal int Kind; internal ulong Since, Until; internal float Before = -1, Next, Walked; internal Vector3 Foot; internal bool Stood; internal LineRenderer[] Ribbons; internal int Seen;
            internal void Drop() { if (Ribbons != null) foreach (var r in Ribbons) if (r) Object.Destroy(r.gameObject); Ribbons = null; }
        }
        static readonly Dictionary<int, On> all = new(); static readonly List<int> over = new(); static JToken read; static float again; const float Reach = 16;
        static readonly Color32 Ice = new(206, 236, 255, 255), Gold = new(255, 208, 104, 255), Ember = new(255, 128, 40, 255), White = new(236, 244, 255, 110), Silver = new(222, 226, 255, 230), Lilac = new(206, 184, 255, 235), Cloud = new(228, 220, 250, 120), Neon = new(255, 84, 176, 245), Rose = new(214, 24, 62, 240), Blush = new(255, 92, 130, 62),
            // On a friend some metres off: the game's grading makes a red of the pink and a dull violet of the lilac, so they are given to it paler than they shall look.
            LilacFar = new(236, 226, 255, 255), CloudFar = new(240, 234, 255, 165), NeonFar = new(255, 158, 218, 255), RoseFar = new(255, 104, 126, 255), BlushFar = new(255, 132, 160, 104);
        /// For the checks: how many show now.
        internal static int Showing => all.Count;
        internal static void Clear() { foreach (var o in all.Values) o.Drop(); all.Clear(); read = null; }
        internal static void Tick(GoodsStage stage)
        {
            var players = NativeCabaretClient.World?["players"] as JArray; if (players == null) { if (all.Count > 0) Clear(); return; }
            // (Ten times a second, and at once in another room: a patch of the world changes the rows of this list and leaves the list itself the same one, so that it is no news says nothing.)
            if (!ReferenceEquals(players, read) || Time.unscaledTime >= again)
            {
                read = players; again = Time.unscaledTime + .1f; int now = Time.frameCount;
                foreach (var p in players)
                {
                    if (p["glow"] is not JArray g || g.Count < 3) continue; int actor = (int)p["actor"], kind = (int)g[0]; ulong since = (ulong)g[1];
                    if (!all.TryGetValue(actor, out var o) || o.Kind != kind || o.Since != since) { o?.Drop(); all[actor] = o = new On { Kind = kind, Since = since }; }
                    o.Until = (ulong)g[2]; o.Seen = now;
                }
                over.Clear(); foreach (var pair in all) if (pair.Value.Seen != now) over.Add(pair.Key); foreach (int a in over) { all[a].Drop(); all.Remove(a); }
            }
            foreach (var pair in all)
            {
                var o = pair.Value; float t = (float)(stage.Now - GoodsStage.Seconds(o.Since)), lasts = (float)(GoodsStage.Seconds(o.Until) - GoodsStage.Seconds(o.Since));
                if (t < 0 || t > lasts || !stage.Pose(pair.Key, out var h) || h.Far > Reach) { o.Drop(); o.Before = t; o.Stood = false; continue; }
                // It comes and goes softly.
                Show(stage, o, h, t, lasts, Mathf.Clamp01(t / .8f) * Mathf.Clamp01((lasts - t) / 2.5f)); o.Before = t;
            }
        }
        static bool Every(On o, float t, float each) { if (t < o.Next) return false; o.Next = t + each; return true; }
        static void Show(GoodsStage stage, On o, in GoodsHand h, float t, float lasts, float share)
        {
            float size = h.Scale > 0 ? h.Scale : 1; var up = Vector3.up; var ahead = h.Face * Vector3.forward; int less = h.Own ? 2 : 1; var feet = h.Neck - up * (1.18f * size); var belly = h.Neck - up * (.55f * size);
            bool step = false; { var flat = feet; flat.y = 0; if (!o.Stood) { o.Stood = true; o.Foot = flat; o.Walked = 0; } float way = (flat - o.Foot).magnitude; o.Foot = flat; if (way < 1.5f) o.Walked += way; if (o.Walked > .78f) { o.Walked = 0; step = true; } }
            switch (o.Kind)
            {
                case CocktailLook.Star:
                    // Breath that sparkles: every two and a half seconds, slowly out.
                    if (t % 2.6f < .9f && Every(o, t, .06f)) { var at = h.Lips + ahead * .05f - up * .02f; stage.Throw(Bit.Mist, at, ahead * .35f + up * .05f, .10f, 1, White, .030f, 1.2f); stage.Throw(Bit.Sugar, at, ahead * .42f + up * .10f, .16f, 3 / less, Ice, .0062f, 1.5f); }
                    if (ShowTime.Passed(o.Before % 2.6f, t % 2.6f, .05f)) stage.Sound("bar_breath", h.Lips, .10f, Random.Range(.95f, 1.08f)); break;
                case CocktailLook.Aurora: Ribbons(stage, o, h, t, share, size); break;
                case CocktailLook.Midnight:
                    // Golden midnight: the last five strokes, near this guest only; then the gold.
                    for (int k = 0; k < 5; k++) if (ShowTime.Passed(o.Before, t, 1 + k * 1.9f)) stage.Sound("bar_chime", h.Neck, .30f, k == 4 ? .944f : 1);
                    if (t > 9.4f && t < 14 && Every(o, t, .05f)) stage.Throw(Bit.Sugar, h.Neck + up * (.55f * size) + Quaternion.Euler(0, t * 610, 0) * Vector3.forward * (.30f * size), -up * .15f, .30f, 3 / less, Gold, .0075f, 2.2f); break;
                case CocktailLook.SnowFire:
                    if (ShowTime.Passed(o.Before, t, .15f)) stage.Sound("bar_fire", h.Lips, .40f);
                    if (t > .1f && t < 1.1f && Every(o, t, .025f)) { var at = h.Lips + ahead * .08f; float hot = 1 - t; stage.Throw(Bit.Spark, at, ahead * (2.2f + hot) + up * .2f, .45f, 4 / less, new Color32(255, (byte)(120 + 90 * hot), 40, 255), .016f, .34f); stage.Throw(Bit.Mist, at, ahead * 1.9f + up * .3f, .3f, 1, new Color32(120, 170, 255, 120), .055f, .30f); }
                    else if (t > 1.2f && t < lasts - 2 && Every(o, t, 1.1f)) stage.Throw(Bit.Mist, h.Lips + ahead * .05f, ahead * .1f + up * .22f, .04f, 1, new Color32(210, 210, 220, 70), .035f, 1.6f); break;
                case CocktailLook.SnowQueen:
                    // A ring of frost climbs over the body, stands, and thaws from the top down.
                    float high = t < 4 ? t / 4 : t > lasts - 4 ? (lasts - t) / 4 : -1; if (ShowTime.Passed(o.Before, t, .1f)) stage.Sound("bar_frost", belly, .26f);
                    if (high >= 0 && Every(o, t, .03f)) { float a = t * 23; var ring = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (.31f * size); stage.Throw(Bit.Sugar, feet + up * (high * 1.15f * size) + ring, t < 4 ? up * .05f : -up * .5f, .05f, 3 / less, Ice, .0085f, t < 4 ? 2.4f : 1.1f); }
                    else if (high < 0 && Every(o, t, .16f)) { float a = t * 7; stage.Throw(Bit.Sugar, belly + new Vector3(Mathf.Cos(a), .4f * Mathf.Sin(a * 1.7f), Mathf.Sin(a)) * (.32f * size), -up * .06f, .03f, 1, Ice, .0065f, 1.4f); } break;
                case CocktailLook.Firebird:
                    if (step) { var at = Ground(feet); stage.Throw(Bit.Spark, at + up * .03f, up * .7f, .8f, 9 / less, Ember, .011f, .8f); stage.Throw(Bit.Spark, at + up * .02f, up * .15f, .25f, 5 / less, Gold, .007f, 1.3f); stage.Sound("bar_ember", at, .10f, Random.Range(.9f, 1.15f)); } break;
                case CocktailLook.Fog:
                    if (Every(o, t, .07f)) { float a = t * 5.3f; var at = Ground(feet) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (.34f * size) + up * .07f; stage.Throw(Bit.Mist, at, new Vector3(-Mathf.Sin(a), .05f, Mathf.Cos(a)) * .16f, .06f, 2 / less, new Color32(226, 240, 244, (byte)(90 * share)), .15f, 1.9f); } break;
                case CocktailLook.Jazz:
                    if (step) { stage.Sound("bar_brush", feet, .20f, (Time.frameCount & 1) == 0 ? 1.06f : .97f); if (!h.Own) stage.Throw(Bit.Note, h.Neck + up * (.45f * size), up * .35f, .15f, 1, new Color32(255, 170, 60, 230), .045f, 1.2f); } break;
                case CocktailLook.FiveMinutes:
                    // Asleep on one's feet: Z z z beside the head, now and then a little cloud; then the alarm, once. On a friend larger and lighter, to be read from some metres off; one's own rise small at the side, below the look.
                    var side = h.Face * Vector3.right; var head = h.Own ? h.Neck + ahead * (.46f * size) + side * (.34f * size) - up * (.10f * size) : h.Neck + up * (.46f * size) + side * (.22f * size); float sleeps = lasts - 1.7f;
                    if (t < sleeps - .6f && Every(o, t, h.Own ? .62f : .74f))
                    {
                        int n = (int)(t / (h.Own ? .62f : .74f)) % 4; if (h.Own) { if (n < 3) stage.Throw(Bit.Zed, head, up * .26f + side * .09f, .015f, 1, Lilac, .036f + .012f * n, 1.9f); }
                        else if (n < 3) stage.Throw(Bit.Zed, head, up * .21f + side * .13f, .01f, 1, LilacFar, (.096f + .034f * n) * size, 2.9f); else for (int k = 0; k < 3; k++) stage.Throw(Bit.Steam, head + side * (.09f * (k - 1) - .12f * size) + up * (.04f * (k & 1)), up * .15f, .02f, 1, CloudFar, .16f * size, 3);
                    }
                    for (int k = 0; k < 9; k++) if (ShowTime.Passed(o.Before, t, sleeps + k * .075f)) stage.Sound("bar_coin", h.Neck, .20f, (k & 1) == 0 ? 1.62f : 1.76f);
                    if (ShowTime.Passed(o.Before, t, sleeps + .80f)) stage.Sound("bar_set", h.Neck, .16f, 1.3f); break;
                case CocktailLook.Pleasant:
                    // Hearts of pink neon that wander round the shoulders, a petal that sinks now and then, and warm cheeks. One's own are small and lie below the look.
                    var round = h.Neck - up * ((h.Own ? .36f : -.02f) * size); float each = h.Own ? .42f : .30f;
                    if (Every(o, t, each))
                    {
                        float a = t * 2.3f; var q = new Vector3(Mathf.Cos(a), .16f * Mathf.Sin(a * 1.7f), Mathf.Sin(a)); var way = new Vector3(-q.z, .55f, q.x);
                        if (h.Own) { stage.Throw(Bit.Heart, round + q * (.40f * size), way * .16f, .02f, 1, Neon, .037f * (.8f + .4f * share), 1.6f); if ((int)(t / .24f) % 3 == 0) stage.Throw(Bit.Petal, round + up * (.22f * size) - q * (.34f * size), new Vector3(q.z, -.6f, -q.x) * .10f, .03f, 1, Rose, .036f, 2.6f); break; }
                        stage.Throw(Bit.Heart, round + q * (.50f * size), way * .15f, .02f, 1, NeonFar, .098f * size * (.8f + .3f * share), 2.5f);
                        if ((int)(t / each) % 3 == 0) stage.Throw(Bit.Petal, round + up * (.34f * size) - q * (.44f * size), new Vector3(q.z, -.6f, -q.x) * .11f, .03f, 1, RoseFar, .058f * size, 3.3f);
                        for (int k = -1; k <= 1; k += 2) stage.Throw(Bit.Mist, h.Lips + up * (.055f * size) + h.Face * Vector3.right * (k * .080f * size) - ahead * (.012f * size), Vector3.zero, .002f, 1, BlushFar, .070f * size, .62f);
                    } break;
                case CocktailLook.MoonMilk:
                    if (step) stage.Throw(Bit.Sugar, Ground(feet) + up * .02f, up * .25f, .35f, 6 / less, Silver, .0065f, 1.3f); break;
            }
        }
        static Vector3 Ground(Vector3 feet) => Physics.Raycast(feet + Vector3.up * .5f, Vector3.down, out var hit, 1.6f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : feet;

        /// Two ribbons of light round the shoulders, wandering up and down, green into violet.
        const int Points = 30;
        static void Ribbons(GoodsStage stage, On o, in GoodsHand h, float t, float share, float size)
        {
            if (o.Ribbons == null || !o.Ribbons[0])
            {
                o.Ribbons = new LineRenderer[2];
                for (int k = 0; k < 2; k++)
                {
                    var line = new GameObject("Aurora ribbon").AddComponent<LineRenderer>(); line.transform.SetParent(stage.transform, false); line.useWorldSpace = true; line.positionCount = Points; line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false; line.textureMode = LineTextureMode.Stretch; line.alignment = LineAlignment.View;
                    line.sharedMaterial = GoodsArt.Paint("aurora ribbon", () => { var s = Shader.Find("Legacy Shaders/Particles/Additive"); var m = new Material(s ? s : Shader.Find("Sprites/Default")); m.mainTexture = GoodsArt.Own(Soft()); return m; }); o.Ribbons[k] = line;
                }
            }
            // (One's own lie lower, under the look.)
            var middle = h.Neck - Vector3.up * ((h.Own ? .34f : .10f) * size);
            for (int k = 0; k < 2; k++)
            {
                var line = o.Ribbons[k]; float turn = t * (k == 0 ? .9f : -.7f) + k * 2.4f, wide = (.040f + .015f * Mathf.Sin(t * 1.3f + k)) * size; line.widthMultiplier = wide; line.widthCurve = Taper; Color a = k == 0 ? new Color(.20f, 1, .56f) : new Color(.62f, .34f, 1), b = k == 0 ? new Color(.18f, .70f, .95f) : new Color(.26f, .92f, .66f); float strong = share * (h.Own ? .28f : .55f) * (.8f + .2f * Mathf.Sin(t * 2.1f + k * 2)); a.a = b.a = strong; line.startColor = a; line.endColor = b;
                for (int i = 0; i < Points; i++) { float s = i / (Points - 1f), q = turn + s * 4.1f, r = (.40f + .05f * Mathf.Sin(q * 2 + t)) * size; line.SetPosition(i, middle + new Vector3(Mathf.Cos(q) * r, (.10f * Mathf.Sin(q * 1.5f + t * .8f + k * 1.6f) + (k == 0 ? .05f : -.05f)) * size, Mathf.Sin(q) * r)); }
            }
        }
        static readonly AnimationCurve Taper = new(new Keyframe(0, 0), new Keyframe(.25f, 1), new Keyframe(.7f, .8f), new Keyframe(1, 0));
        static Texture2D Soft() { var t = new Texture2D(4, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 32; y++) for (int x = 0; x < 4; x++) { float v = Mathf.Sin(Mathf.PI * (y + .5f) / 32); v = v * v; t.SetPixel(x, y, new Color(v, v, v, v)); } t.Apply(); return t; }
    }
}
