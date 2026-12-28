using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The collapse: the whole scale of glints charges the pick; the next full blow brings down the block and both beside it, and
    // the coal roars into the cart or lies on a heap until the cart comes (Server/src/prison_collapse.rs).
    internal sealed partial class Prison
    {
        static bool Charged(int actor) => instance && instance.jail?["charged"] is JArray who && who.Any(a => (int)a == actor);
        readonly float[] burst = { -99, -99, -99, -99, -99, -99, -99, -99 }, slump = { -99, -99, -99, -99, -99, -99, -99, -99 };
        float dip; AudioSource hum; Light chargeLight, front; SpriteLike chargeHalo; float trembles;

        void BuildCollapse()
        {
            chargeLight = Shine("Light of a charged pick", room, Vector3.zero, new Color(1, .84f, .56f), 0, 3.0f);
            chargeHalo = Star("Halo of a charged pick", room, soft); chargeHalo.Paint.renderQueue = 3190;
            front = Shine("Lamplight on the boulders", room, Vector3.zero, new Color(1, .74f, .42f), 0, 4.2f);
            hole = Shine("Light in the hole", room, Vector3.zero, new Color(1, .68f, .30f), 0, 4.6f);
        }
        /// The eighth glint: the pick is white and hums, and stays so until it is used.
        void Charge(Vector3 at, int actor)
        {
            Play("charged", at, .9f, 1, true); Play("step1", at, .6f, 1, true); Soon(.07f, () => Play("step5", at, .6f, 1, true)); Soon(.14f, () => Play("step8", at, .75f, 1, true));
            RingOfDust(at, Vector3.back); Spark(at, Vector3.back, 34, 4.4f, new Color(1, .95f, .82f), .02f); Glow(at + Vector3.back * .3f, new Color(1, .93f, .78f), 2);
            Shaken(at, .7f); if (actor == CabaretNetwork.Actor) Kick(1.4f, .12f);
            foreach (int f in Beside(Nearest(at))) Jar(f, Vector2.zero, .6f);
        }
        static IEnumerable<int> Beside(int face) { yield return face; if (face > 0) yield return face - 1; if (face < 7) yield return face + 1; }
        /// While somebody holds a charged pick the wall before them does not keep quite still.
        void Charging(float t, float dt)
        {
            Transform held = null; int whose = 0;
            if (jail["charged"] is JArray who) foreach (var one in who) { int actor = (int)one; if (swingers.TryGetValue(actor, out var s) && s.Pick && s.Pick.gameObject.activeSelf && (!held || actor == CabaretNetwork.Actor)) { held = s.Pick; whose = actor; } }
            float beat = .8f + .2f * Mathf.Sin(t * 5.2f);
            chargeLight.intensity = Mathf.MoveTowards(chargeLight.intensity, held ? 2.3f * beat : 0, dt * 8);
            var glare = chargeHalo.Drawn.gameObject; if (glare.activeSelf != held) glare.SetActive(held);
            if (held)
            {
                var top = held.TransformPoint(0, .36f, .10f); chargeLight.transform.position = held.TransformPoint(Point) + Vector3.forward * .12f;
                var eye = Camera.main; if (eye) { glare.transform.position = top + (top - eye.transform.position).normalized * .06f; glare.transform.rotation = eye.transform.rotation; }
                glare.transform.localScale = Vector3.one * (whose == CabaretNetwork.Actor ? .92f : 1.1f) * (.94f + .06f * beat); chargeHalo.Paint.color = new Color(1.5f, 1.08f, .58f, .42f * beat);
            }
            if (hum)
            {
                hum.volume = Mathf.MoveTowards(hum.volume, held ? .55f : 0, dt * 1.6f); if (held) hum.transform.position = held.position;
                if (hum.volume > .01f && !hum.isPlaying) hum.Play(); else if (hum.volume <= .01f && hum.isPlaying) hum.Pause();
            }
            if (held && Random.value < dt * 20) Spark(held.TransformPoint(0, .33f, Random.Range(-.30f, .33f)) - Middle, Vector3.down, 1, .7f, new Color(1, .86f, .52f), .017f);
            if (held && t > trembles)
            {
                trembles = t + Random.Range(.7f, 1.3f); int f = Nearest(held.position - Middle);
                foreach (int i in Beside(f)) if (loose[i].Landed) { Jar(i, Random.insideUnitCircle * .3f, .22f); chipDepth = deep[i]; for (int n = 0; n < 3; n++) Crumb(FaceAt(i) + new Vector3(Random.Range(-.6f, .6f), Random.Range(-.2f, .9f), -.16f), Random.Range(.006f, .018f)); chipDepth = 0; }
                Dust(FaceAt(f) + new Vector3(Random.Range(-.8f, .8f), .9f, -.15f), Vector3.down * .5f, 2, .22f, .3f, Powder, .1f, 2);
            }
            // The lantern ducks when the wall comes down, and is steady again a moment later.
            dip = Mathf.MoveTowards(dip, 0, dt * .9f);
        }
        void Collapse(int face, Vector3 place, bool mine)
        {
            var at = FaceAt(face); var hit = new Vector2(place.x - at.x, place.y - at.y);
            bool recorded = Play("collapse", at, 1, 1, true);
            if (!recorded) { Play("rumble", at, 1, 1.1f); Soon(.28f, () => Play(Of("fall", face), at, 1, .82f)); Soon(.70f, () => { Play("thud", at, 1, .7f); Play("chute", at, .9f, .85f); }); }
            // First the cracks, bright, from the blow across all three.
            int order = 0;
            foreach (int f in Beside(face))
            {
                int i = f, n = order++; loose[i].Coming = true; burst[i] = Time.time; cracked[i] = Time.time;
                float side = i < face ? .85f : i > face ? -.85f : 0;
                foreach (var where in i == face ? new[] { hit, hit + new Vector2(.32f, .25f), hit + new Vector2(-.3f, .28f), hit + new Vector2(.05f, -.38f) } : new[] { new Vector2(side, hit.y * .5f), new Vector2(side * .45f, .22f), new Vector2(side * .1f, -.1f) })
                    Run(i, new Vector2(Mathf.Clamp(where.x, -.9f, .9f), Mathf.Clamp(where.y, -.9f, .9f)), Time.time + (i == face ? 0 : .05f));
                Jar(i, hit, 1.6f);
                Soon(.28f + .08f * n, () => Gives(i, n == 0));
            }
            Spark(place, Vector3.back, 60, 7, new Color(1, .93f, .74f), .024f); RingOfDust(place, Vector3.back); Glow(at + Vector3.back * .5f, new Color(1, .84f, .52f), 3);
            if (mine) Kick(2.6f, .3f); else KickNear(at, 2.2f, 7);
            Soon(.34f, () => { Spark(at + Vector3.back * .1f, Vector3.back + Vector3.up * .25f, 90, 5.5f, new Color(1, .80f, .40f), .028f); Spark(at + Vector3.back * .1f, Vector3.back + Vector3.up * .9f, 50, 3.4f, new Color(1, .90f, .62f), .022f); });
            // The weight of it, on the tune's own chord.
            Soon(.72f, () =>
            {
                foreach (var (step, loud) in new[] { ("step1", .85f), ("step3", .7f), ("step5", .7f), ("step8", .6f) }) Play(step, at, loud, 1, true);
                if (mine) Kick(4.2f, .35f); else KickNear(at, 4, 9); lively = 1.12f; dip = 1;
                Shaken(at, 1); Shaken(at + Vector3.left * 2.5f, 1); Shaken(at + Vector3.right * 2.5f, 1); Shaken(new Vector3(at.x, 0, 1), 1); Sway(at, .5f);
                // The dust rolls out over the floor towards the room, and stands before the hole with the light of it inside.
                for (int i = 0; i < 62; i++) Billow(new Vector3(at.x + Random.Range(-2.3f, 2.3f), Random.Range(.1f, .6f), Random.Range(5.7f, 6.1f)), new Vector3(Random.Range(-.7f, .7f), Random.Range(.1f, .8f), Random.Range(-4.6f, -1.6f)), Random.Range(.7f, 1.3f), Random.Range(.34f, .54f), Random.Range(1.5f, 2.6f), 0);
                for (int i = 0; i < 26; i++) Billow(new Vector3(at.x + Random.Range(-2f, 2f), Random.Range(.6f, 2.1f), 6.2f), new Vector3(Random.Range(-.4f, .4f), Random.Range(.1f, .5f), Random.Range(-1.1f, -.2f)), Random.Range(.5f, 1.1f), Random.Range(.24f, .40f), Random.Range(1.4f, 2.4f), 1);
            });
            holed = Time.time + .30f; holeAt = at;
            // Coal pours after it for half a second.
            for (int i = 0; i < 9; i++) Soon(.60f + .07f * i, () =>
            {
                bool into = Catches(face, out var tubAt); chipDepth = deep[face];
                for (int c = 0; c < 6; c++) { var from = at + new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(.1f, .7f), -.15f); var to = into ? tubAt : at + new Vector3(Random.Range(-.6f, .6f), -1, -.6f); Crumb(from, Random.Range(.03f, .09f), (to - from) / .42f + Vector3.up * 1.7f); }
                chipDepth = 0;
            });
        }
        /// One of the three lets go: its block and the stones round it.
        void Gives(int face, bool first)
        {
            loose[face].Coming = false; slump[face] = Time.time; Comes(face, false, true, first); loose[face].Hold = Gape;
            Boulders(face, first ? 12 : 10);
            chipDepth = deep[face]; for (int i = 0; i < 16; i++) Crumb(FaceAt(face) + new Vector3(Random.Range(-.8f, .8f), Random.Range(-.6f, .8f), -.15f), Random.Range(.025f, .085f), new Vector3(Random.Range(-.6f, .6f), Random.Range(0, 1.2f), Random.Range(-2.2f, -.6f))); chipDepth = 0;
        }
        /// The ring of stones goes down after its block and another comes forward: how far it is from its place.
        Vector3 Slump(int face, float t, out float size)
        {
            float age = t - slump[face]; size = 1;
            if (age < 0 || age > Gape + 1.9f) return Vector3.zero;
            if (age < .5f) { float k = Mathf.Max(0, age - .06f); size = 1 - .5f * k; return new Vector3(0, -4.4f * k * k, -1.1f * k); }
            if (age < Gape) { size = 0; return Vector3.zero; }
            return new Vector3(0, 0, .46f * (1 - Mathf.SmoothStep(0, 1, (age - Gape) / 1.3f)));
        }

        // ---- the hole stays open for a breath, and something warm glows far behind it
        const float Gape = 1.25f; float holed = -99; Vector3 holeAt; Light hole;
        /// A cloud of dust that hides for a moment what is behind it: pale at the floor, golden before the hole.
        void Billow(Vector3 at, Vector3 way, float size, float alpha, float life, float gold)
        {
            var c = Color.Lerp(new Color(.70f, .64f, .57f), new Color(1, .78f, .46f), gold * Random.Range(.4f, 1)); c *= Random.Range(.8f, 1.05f); c.a = alpha;
            dust.Emit(new ParticleSystem.EmitParams { position = Middle + at, velocity = way, startSize = size, startLifetime = life, startColor = c, rotation = Random.Range(0, 360) }, 1);
        }
        sealed class Boulder { internal Transform One; internal Vector3 At, Way, Spin; internal float Size, Born; internal int Hits; }
        readonly List<Boulder> boulders = new List<Boulder>();
        void Boulders(int face, int count)
        {
            var at = FaceAt(face); int depth = deep[face];
            for (int i = 0; i < count && boulders.Count < 64; i++)
            {
                string kind = "Lump" + i % 3 + ".d" + depth; if (!props.ContainsKey(kind)) kind = "Lump" + i % 3;
                var b = new Boulder { One = Thing(kind, room), Size = Random.value < .25f ? Random.Range(.30f, .42f) : Random.Range(.12f, .27f), Born = Time.time + Random.Range(0, .16f), At = at + new Vector3(Random.Range(-.85f, .85f), Random.Range(-.7f, 1.0f), Random.Range(-.16f, .1f)), Way = new Vector3(Random.Range(-.8f, .8f), Random.Range(-.2f, 1.1f), Random.Range(-3.0f, -1.0f)), Spin = Random.insideUnitSphere * 420 };
                b.One.GetComponent<MeshRenderer>().sharedMaterial = BoulderPaint(depth); b.One.localScale = Vector3.one * b.Size; b.One.localRotation = Random.rotation; b.One.localPosition = b.At; boulders.Add(b);
            }
        }
        /// Broken coal that takes the lamplight on its edges and planes, unlike what lies in the dark of the tub.
        readonly Material[] boulderPaints = new Material[Depths];
        Material BoulderPaint(int depth)
        {
            if (boulderPaints[depth]) return boulderPaints[depth];
            var m = new Material(LumpPaint(depth)) { name = "Boulders " + depth }; owned.Add(m);
            m.SetColor(Emits, LumpGlow(depth) * (depth switch { 0 => 1.75f, 1 => 1.05f, 2 => .34f, _ => .42f })); var pale = depth < 2 ? new Color(1, .95f, .88f) : new Color(.55f, .54f, .52f);
            foreach (string key in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(key)) m.SetColor(key, pale);
            foreach (string key in new[] { "_Glossiness", "_Smoothness" }) if (m.HasProperty(key)) m.SetFloat(key, .46f);
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 1); m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            return boulderPaints[depth] = m;
        }
        void Tumble(float t, float dt)
        {
            float age = t - holed; front.intensity = age < 0 || age > 2.4f ? 0 : 1.9f * Mathf.SmoothStep(0, 1, age / .3f) * Mathf.Clamp01((2.4f - age) / 1.4f); front.transform.localPosition = holeAt + new Vector3(-.5f, .75f, -1.75f);
            hole.intensity = age < 0 || age > 2.6f ? 0 : 5.6f * Mathf.Clamp01(age / .25f) * Mathf.Clamp01((2.6f - age) / 1.5f) * (.9f + .1f * Mathf.Sin(t * 9)); hole.transform.localPosition = holeAt + new Vector3(0, .1f, -.22f);
            var tub = wagon && rides ? wagon.localPosition : Vector3.one * 99;
            var eyes = Camera.main ? Camera.main.transform.position - Middle : Vector3.one * 99;
            for (int i = boulders.Count - 1; i >= 0; i--)
            {
                var b = boulders[i]; float since = t - b.Born; if (since < 0) continue;
                b.Way.y -= 9.8f * dt; b.At += b.Way * dt; float low = b.Size * .72f;
                // Round whoever stands there, never through the eyes.
                var off = b.At - eyes; float clear = .72f + b.Size; if (off.sqrMagnitude < clear * clear) { off.y *= .4f; b.At = eyes + off.normalized * clear; b.Way = Vector3.ProjectOnPlane(b.Way, off.normalized); }
                bool into = Mathf.Abs(b.At.x - tub.x) < .55f && Mathf.Abs(b.At.z - tub.z) < .36f && b.At.y < .85f && b.Way.y < 0;
                if (b.At.y < low)
                {
                    b.At.y = low; if (b.Way.y < -1.6f && b.Hits++ < 2) { Dust(b.At + Vector3.down * low, Vector3.up * .4f, 2, .3f, .4f, Powder, .1f, 1.6f); if (b.Hits == 1 && b.Size > .24f) Play("load", b.At, .45f, .8f); }
                    b.Way = new Vector3(b.Way.x * .72f, Mathf.Abs(b.Way.y) > .9f ? -b.Way.y * .26f : 0, b.Way.z * .72f); b.Spin *= .7f;
                }
                if (b.Way.y == 0) { var drag = Mathf.Exp(-dt * 2.6f); b.Way.x *= drag; b.Way.z *= drag; b.Spin = new Vector3(b.Way.z, 0, -b.Way.x) / b.Size * Mathf.Rad2Deg; }
                b.At.x = Mathf.Clamp(b.At.x, -7.6f, 7.6f);
                float gone = Mathf.Clamp01((since - 2.2f - .1f * (i % 8)) / .5f);
                if (into || gone >= 1) { Destroy(b.One.gameObject); boulders.RemoveAt(i); continue; }
                b.One.localPosition = b.At + Vector3.down * (gone * b.Size); b.One.localScale = Vector3.one * (b.Size * (1 - .6f * gone)); b.One.Rotate(b.Spin * dt, Space.World);
            }
        }

        // ---- heaps at the foot of the wall
        readonly List<Transform>[] heaps = new List<Transform>[8];
        readonly List<(Transform one, Vector3 from, float since)> hops = new List<(Transform, Vector3, float)>();
        void Heaps(float t)
        {
            var told = jail["heaps"] as JArray;
            for (int f = 0; f < 8; f++)
            {
                var pile = heaps[f] ??= new List<Transform>(); int have = told != null ? ((JArray)told[f]).Count : 0;
                while (pile.Count < have)
                {
                    int n = pile.Count, depth = Mathf.Clamp((int)told[f][n], 0, Depths - 1); string kind = "Lump" + n % 3 + ".d" + depth; if (!props.ContainsKey(kind)) kind = "Lump" + n % 3;
                    var one = Thing(kind, room); one.GetComponent<MeshRenderer>().sharedMaterial = LumpPaint(depth); one.localScale = Vector3.one * (.16f + .02f * (n % 3)); one.localRotation = Quaternion.Euler(n * 83, n * 127, n * 41);
                    float row = n < 6 ? 0 : n < 10 ? 1 : 2, along = n < 6 ? (n - 2.5f) * .27f : n < 10 ? (n - 7.5f) * .28f : (n - 10.5f) * .28f;
                    one.localPosition = new Vector3(FaceAt(f).x + along, .13f + .22f * row, 6.02f - .05f * row + .03f * (n * 7 % 3)); pile.Add(one);
                    Play("load", one.localPosition, .5f, 1.1f); Dust(one.localPosition, Vector3.up * .4f, 3, .24f, .4f, Powder, .1f, 1.8f);
                }
                while (pile.Count > have) { var one = pile[pile.Count - 1]; pile.RemoveAt(pile.Count - 1); hops.Add((one, one.localPosition, t)); }
            }
            for (int i = hops.Count - 1; i >= 0; i--)
            {
                var (one, from, since) = hops[i]; float k = (t - since) / .34f; if (!one || k >= 1 || !wagon) { if (one) Destroy(one.gameObject); hops.RemoveAt(i); continue; }
                one.localPosition = Vector3.Lerp(from, wagon.localPosition + Vector3.up * .7f, k) + Vector3.up * (.75f * 4 * k * (1 - k)); one.Rotate(300 * Time.deltaTime, 220 * Time.deltaTime, 0);
            }
        }
    }
}
