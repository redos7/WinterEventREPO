using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The echo bell wants a hand in it: after its own blow it rings once more, clearly, a second after the glint, in time with the work tune. A ring of
    // gold closes on the next glint meanwhile, so that one can see the moment as well as hear it. Whoever's blow falls on it gets a third one, of gold.
    // One's own game judges that (CharmRules.OnRing), so a slow line makes nobody late; the world gives the blow ("rung", prison_charms.rs).
    internal sealed partial class Prison
    {
        double rowCalls = -99, ringAfter; int callNo; float closesFrom = -99, closesFor, ringFlash = -99; SpriteLike closing; Vector3 closesOn;

        void BuildBell()
        {
            const int N = 128; var hoop = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Hoop", wrapMode = TextureWrapMode.Clamp }; owned.Add(hoop);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float a = (x - N / 2 + .5f) / (N / 2), b = (y - N / 2 + .5f) / (N / 2), off = Mathf.Abs(Mathf.Sqrt(a * a + b * b) - .86f); hoop.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - off / .045f) + .35f * Mathf.Exp(-off * off / .004f))); }
            hoop.Apply(true, true); closing = Star("Ring of the bell", room, hoop); closing.Paint.renderQueue = 3197;
        }
        /// Every blow of one's own on the coal comes by here, right after it has been sent.
        void BellHears(int face, Vector2 hit, bool full, int streak)
        {
            if (!Charmed || closing == null) return; int me = CabaretNetwork.Actor; double now = Time.unscaledTimeAsDouble;
            if (rowCalls > 0)
            {
                bool on = full && CharmRules.OnRing(now - rowCalls, ringAfter, Time.unscaledDeltaTime); rowCalls = -99;
                if (on) { Send(new JObject { { "op", "rung" }, { "at", new JArray(Math.Round(hit.x, 2), Math.Round(hit.y, 2)) } }); Soon(Lands, () => Answered(OnWall(face, hit))); }
                else { callNo++; closesFrom = -99; }
            }
            // (The last glint of the scale charges the pick: what comes next is the collapse, and no ring.)
            if (streak <= 0 || streak % CharmRules.BellEvery != 0 || !Wears(me, CharmRules.Bell) || streak >= (TierOf(me) >= 3 ? 6 : 8)) return;
            double sixteenth = Beat / 4, next = -1; if (playing >= 0 && lively >= From[0]) { next = ToTheBeat() - Lands; while (next < 0) next += sixteenth; }
            ringAfter = CharmRules.RingAfter(next, sixteenth); rowCalls = now; int no = ++callNo; float after = Lands + (float)ringAfter; closesFrom = Time.time; closesFor = after; closesOn = OnWall(face, hit, .05f);
            Soon(Lands + .66f * (float)ringAfter, () => { if (no == callNo) { Play("charmtick", closesOn, .8f, 1, true); Swung(me, CharmRules.Bell, 3); } });
            Soon(after, () => { if (no == callNo) { Play("charmring", closesOn, .9f, 1, true); Swung(me, CharmRules.Bell, 7); ringFlash = Time.time; } });
        }
        void BellForgets() { rowCalls = -99; callNo++; closesFrom = -99; }
        /// At once, by one's own hand: so one knows without waiting for the world that it was the moment.
        void Answered(Vector3 on) { ringFlash = Time.time; Play("step5", on, .6f, 2, true); RingOfGold(on); }
        void Bells(float t)
        {
            if (closing == null) return; var eye = Camera.main; float k = closesFor > 0 ? (t - closesFrom) / closesFor : 9, after = t - ringFlash; bool shown = eye && (k > .30f && k < 1 || after < .22f) && HasPick(CabaretNetwork.Actor);
            var node = closing.Drawn.gameObject; if (node.activeSelf != shown) node.SetActive(shown); if (!shown) return;
            if (glintFace >= 0) closesOn = OnWall(glintFace, glint, .05f); float open = Mathf.Clamp01((k - .30f) / .70f);
            node.transform.SetPositionAndRotation(Middle + closesOn, eye.transform.rotation); node.transform.localScale = Vector3.one * (after < .22f ? .30f + 1.1f * after : Mathf.Lerp(1.05f, .30f, open));
            closing.Paint.color = after < .22f ? new Color(1.3f, 1.05f, .55f, 1 - after / .22f) : new Color(1, .80f, .38f, .85f * open);
        }
    }
}
