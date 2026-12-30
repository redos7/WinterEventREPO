using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // What the quieter charms feel like: the fox that smells a hidden piece, the ring's weight, the mittens' warmth beside a friend,
    // the wall under the icicle's frost, the star's glimmer that waits for somebody else.
    internal sealed partial class Prison
    {
        static readonly Color Frost = new Color(.62f, .88f, 1), Wool = new Color(1, .46f, .40f), Dusk = new Color(.70f, .74f, 1);
        static readonly Color Iced = new Color(.80f, 1.55f, 2.7f);
        SpriteLike glimmer, ember; Light glimmerLight, frostLight; float glimmerSeen = -99, warmth, thumps, frost; bool frosty;
        void BuildCharmFeel()
        {
            glimmer = Star("Glimmer of a row", room, (Texture2D)starDrawn.Paint.mainTexture); glimmer.Paint.renderQueue = 3198; glimmerLight = Shine("Light of the glimmer", room, Vector3.zero, Dusk, 0, 1.5f);
            ember = Star("Warm fox", room, soft); ember.Paint.renderQueue = 3190; frostLight = Shine("Cold light on the wall", room, new Vector3(0, 2.4f, 4.7f), Frost, 0, 9);
        }
        /// A blow has landed, one's own or somebody else's: what the charms add to it.
        void CharmDug(int actor, int face, Vector2 hit, bool full, bool lit, float near)
        {
            if (!Charmed || !cordPaint) return; Swings(actor).On = face; if (!full) return; var at = OnWall(face, hit);
            if (!lit && Wears(actor, CharmRules.Ring)) { Play("thud", at, .42f * near, .92f); chipDepth = deep[face]; Chip(at, Vector3.back, 9, .034f, 2.6f); chipDepth = 0; Dust(at, Vector3.back * .8f, 5, .36f, .4f, Powder); Swung(actor, CharmRules.Ring, 4); }
            if (Friend(actor, face) != 0) { Play("step3", at, .26f * near, .5f, true); Glow(at + Vector3.back * .2f, Wool, 1.1f); Spark(at, Vector3.back, 8, 2.4f, Wool, .016f); Swung(actor, CharmRules.Mittens, 3); }
            if (frosty) { Play("step" + Random.Range(6, 9), at, .20f * near, 1.5f, true); Spark(at, Vector3.back, 12, 3.4f, Frost, .013f); }
        }
        /// Who digs beside this one while either of them wears the mittens (0: nobody).
        int Friend(int actor, int face)
        {
            foreach (var pair in swingers) if (pair.Key != actor && pair.Value.Pick && Mathf.Abs(pair.Value.On - face) <= 1 && Time.time - pair.Value.At < 3 && (Wears(actor, CharmRules.Mittens) || Wears(pair.Key, CharmRules.Mittens))) return pair.Key;
            return 0;
        }
        // Two mittens on a string: as long as two dig side by side, a thread of red wool hangs between their picks, and both glow.
        sealed class Yarn { internal LineRenderer Line; internal Material Wool; internal SpriteLike A, B; }
        readonly List<Yarn> yarns = new List<Yarn>();
        void Yarns(float t)
        {
            int used = 0; var eye = Camera.main;
            if (eye) foreach (var pair in swingers)
            {
                var one = pair.Value; if (used >= 3) break; if (!Wears(pair.Key, CharmRules.Mittens) || !one.Pick || !one.Pick.gameObject.activeInHierarchy || t - one.At > 3.2f) continue;
                int with = Friend(pair.Key, one.On); if (with == 0 || Wears(with, CharmRules.Mittens) && with < pair.Key) continue; var other = swingers[with]; if (!other.Pick.gameObject.activeInHierarchy) continue;
                while (yarns.Count <= used)
                {
                    var go = new GameObject("Red wool"); go.transform.SetParent(room, false); var line = go.AddComponent<LineRenderer>(); var wool = new Material(Shader.Find("Sprites/Default")) { name = "Red wool", renderQueue = 3189 }; owned.Add(wool);
                    line.sharedMaterial = wool; line.positionCount = 18; line.widthMultiplier = .020f; line.useWorldSpace = true; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
                    yarns.Add(new Yarn { Line = line, Wool = wool, A = Star("Warm pick", room, soft), B = Star("Warm pick", room, soft) });
                }
                var y = yarns[used++]; if (!y.Line.enabled) { y.Line.enabled = true; y.A.Drawn.gameObject.SetActive(true); y.B.Drawn.gameObject.SetActive(true); }
                float beat = Mathf.Max(Mathf.Exp(-Mathf.Max(0, t - one.At - Lands) * 4), Mathf.Exp(-Mathf.Max(0, t - other.At - Lands) * 4)); Vector3 a = one.Pick.TransformPoint(0, .05f, 0), b = other.Pick.TransformPoint(0, .05f, 0); float sag = .16f + .10f * (a - b).magnitude;
                for (int i = 0; i < 18; i++) { float k = i / 17f; y.Line.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.down * (sag * 4 * k * (1 - k)) + Vector3.up * (.03f * beat * Mathf.Sin(k * 22 + t * 30))); }
                y.Wool.color = Color.Lerp(new Color(.72f, .07f, .06f), new Color(1, .42f, .30f), beat);
                foreach (var (halo, pick) in new[] { (y.A, one.Pick), (y.B, other.Pick) })
                {
                    var at = pick.TransformPoint(0, .40f, 0); halo.Drawn.transform.SetPositionAndRotation(at + (at - eye.transform.position).normalized * .06f, eye.transform.rotation); halo.Drawn.transform.localScale = Vector3.one * (.62f + .30f * beat); halo.Paint.color = new Color(1, .36f, .26f, .34f + .50f * beat);
                }
            }
            for (int i = used; i < yarns.Count; i++) if (yarns[i].Line.enabled) { yarns[i].Line.enabled = false; yarns[i].A.Drawn.gameObject.SetActive(false); yarns[i].B.Drawn.gameObject.SetActive(false); }
        }
        float Smells(float x)
        {
            float least = 99; if (jail["nose"] is JArray hides) foreach (var f in hides) least = Mathf.Min(least, Mathf.Abs(FaceAt((int)f).x - x)); return CharmRules.Warm(least);
        }
        /// The handle trembles in one's hands, more the nearer.
        Vector3 Nosy(float t) => warmth < .05f ? Vector3.zero : .0042f * warmth * warmth * new Vector3(Mathf.Sin(t * 61), Mathf.Sin(t * 53 + 1), 0);
        void Feeling(float t, float dt)
        {
            var eye = Camera.main; int me = CabaretNetwork.Actor;
            // The fox.
            float wanted = eye && Wears(me, CharmRules.Fox) && HasPick(me) ? Smells(eye.transform.position.x - Middle.x) : 0; warmth = Mathf.MoveTowards(warmth, wanted, dt * 1.6f);
            if (warmth > .12f && t > thumps) { thumps = t + Mathf.Lerp(1.7f, .42f, warmth); var at = eye.transform.position - Middle + eye.transform.forward * .5f; Play("step1", at, .07f + .16f * warmth, .5f, true); Soon(.13f, () => Play("step1", at, .04f + .10f * warmth, .5f, true)); Swung(me, CharmRules.Fox, 1 + 3 * warmth); }
            Transform nose = null; if (warmth > .05f && handles.TryGetValue(me, out var h)) foreach (var c in h.On) if (c.Charm == CharmRules.Fox && c.One.gameObject.activeInHierarchy) nose = c.One;
            var node = ember.Drawn.gameObject; if (node.activeSelf != (bool)nose) node.SetActive(nose); if (nose && eye) { node.transform.position = nose.position; node.transform.rotation = eye.transform.rotation; node.transform.localScale = Vector3.one * (.13f + .10f * warmth); ember.Paint.color = new Color(1.4f, .62f, .22f, .75f * warmth * (.75f + .25f * Mathf.Sin(t * (4 + 9 * warmth)))); }
            // The wall under frost.
            double until = (double?)jail["brittle"] ?? 0; bool cold = Now < until && t - frozen < 12; if (cold != frosty) { frosty = cold; for (int i = 0; i < 8; i++) drawn[i] = t; if (!cold && t - frozen < 30) { Play("crumbs", new Vector3(0, 1.4f, 6), .6f, .8f); Play("step3", new Vector3(0, 1.5f, 6), .3f, 1.5f, true); } }
            float rime = frost; frost = Mathf.MoveTowards(frost, frosty ? 1 : 0, dt * 1.6f); if (frost != rime) Dim(); /* the coal itself turns to ice */ frostLight.intensity = 1.9f * frost; Yarns(t);
            if (frost > 0) for (float n = dt * 70 * frost; n > 0 && (n >= 1 || Random.value < n); n--) { int f = Random.Range(0, 8); motes.Emit(new ParticleSystem.EmitParams { position = Middle + OnWall(f, new Vector2(Random.Range(-.95f, .95f), Random.Range(-1.1f, 1.1f)), .03f), velocity = Vector3.down * .05f, startSize = Random.Range(.02f, .07f), startLifetime = Random.Range(.3f, .8f), startColor = new Color(.75f, .93f, 1, .9f) }, 1); }
            // The end of somebody's row, for the next.
            var g = jail["glimmer"] as JArray; bool hangs = g != null && g.Count >= 5 && Now < (ulong)g[3]; node = glimmer.Drawn.gameObject; if (node.activeSelf != hangs) { node.SetActive(hangs); glimmerSeen = t; if (hangs) { var at = OnWall((int)g[0], new Vector2((float)g[1], (float)g[2])); Play("step5", at, .4f, 1, true); Play("step8", at, .3f, 1, true); } }
            glimmerLight.intensity = Mathf.MoveTowards(glimmerLight.intensity, hangs ? 1.2f : 0, dt * 5); if (!hangs || !eye) return;
            { bool own = (int)g[4] == me; float left = (float)((ulong)g[3] - Now) / NativeCabaretClient.TickHz, k = Mathf.Clamp01((t - glimmerSeen) / .4f) * Mathf.Clamp01(left / 1.5f), beat = 1 + .16f * Mathf.Sin(t * 4.1f); var at = OnWall((int)g[0], new Vector2((float)g[1], (float)g[2]), .06f); node.transform.position = Middle + at; node.transform.rotation = eye.transform.rotation * Quaternion.Euler(0, 0, t * 24); node.transform.localScale = Vector3.one * (.64f * beat); glimmer.Paint.color = new Color(Dusk.r, Dusk.g, Dusk.b, k * (own ? .60f : 1)); glimmerLight.transform.localPosition = at + Vector3.back * .15f; }
        }
    }
}
