using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The charms that hang on a pick, and what one sees and hears of them. What they do is the world's (Server/src/prison_charms.rs);
    // how one's own row goes on is counted here too (PrisonCharmRules.cs), so that a blow answers at once.
    internal sealed partial class Prison
    {
        internal static bool Charmed => NativeCabaretClient.Implements("charms");
        readonly CharmRules.Row streaks = new CharmRules.Row();
        static readonly int[] None = new int[0];
        readonly Dictionary<int, int[]> worn = new Dictionary<int, int[]>(); JToken wornTold;
        int[] Charms(int actor)
        {
            var told = jail?["charms"];
            if (!ReferenceEquals(told, wornTold)) { wornTold = told; worn.Clear(); if (told is JObject all) foreach (var row in all) if (int.TryParse(row.Key, out int who)) worn[who] = row.Value.ToObject<int[]>(); }
            return worn.TryGetValue(actor, out var has) ? has : None;
        }
        bool Wears(int actor, int charm) => Array.IndexOf(Charms(actor), charm) >= 0;

        // ---- one's own row
        /// A blow of one's own: which glint of the two it hit, whether the row goes on. Says whether it hit one at all.
        bool Rows(int face, ref Vector2 at, bool hit, float reach)
        {
            int me = CabaretNetwork.Actor; int half = 0;
            if (twinOn && face == twinFace && (at - twin).magnitude < reach && (!hit || (at - twin).sqrMagnitude < (at - glint).sqrMagnitude)) { (glint, twin) = (twin, glint); hit = true; }
            if (jail["glimmer"] is JArray g && (int)g[0] == face && (int)g[4] != me && Now < (ulong)g[3] && (at - new Vector2((float)g[1], (float)g[2])).magnitude < CharmRules.GlimmerReach)
            {
                half = (TierOf(me) >= 3 ? 6 : 8) / 2; if (!hit || row < half) at = new Vector2((float)g[1], (float)g[2]); else half = 0;
            }
            if (hit && half == 0) at = glint;
            var did = streaks.Strike(Wears(me, CharmRules.Fork), hit, half, Time.unscaledTimeAsDouble); row = streaks.Count;
            if (did == CharmRules.Blow.Forgiven) Soon(Lands, () => Hums(me));
            return did == CharmRules.Blow.Lit || did == CharmRules.Blow.Carried;
        }
        // The second glint of a clean blow, and the spark of a thread between the two that burns down with the breath one has.
        bool twinOn; Vector2 twin; int twinFace; SpriteLike twinStar; LineRenderer fuse; Material fusePaint;
        void Twin(int face, Vector2 from, bool clean, bool lit)
        {
            bool had = streaks.Twins, both = streaks.Sparks(Wears(CabaretNetwork.Actor, CharmRules.Spark), clean, lit, Time.unscaledTimeAsDouble);
            if (both || !streaks.Twins) { twinOn = false; return; }
            if (had && lit) { glint = twin; glintFace = face; glintFrom = Time.time - .4f; twinOn = false; return; }
            // Two new ones, far enough from each other to be two.
            twinOn = true; twinFace = face; var best = glint; float far = -1;
            for (int i = 0; i < 12 && far < .46f; i++) { var (x, y) = PrisonRules.Glint(from.x, from.y, () => UnityEngine.Random.value); var one = new Vector2(x, y); float off = (one - glint).magnitude; if (off > far) { far = off; best = one; } }
            twin = best;
        }
        void Twinned(float t)
        {
            float left = streaks.Left(Time.unscaledTimeAsDouble), age = t - glintFrom; if (left <= 0) twinOn = false;
            bool shown = twinOn && age > 0 && glintFace == twinFace; var node = twinStar.Drawn.gameObject; if (node.activeSelf != shown) node.SetActive(shown); if (fuse.enabled != shown) fuse.enabled = shown;
            var eye = Camera.main; if (!shown || !eye) return;
            float power = Mathf.Clamp01(age / .10f) * Mathf.Clamp01(left * 4), beat = 1 + .13f * Mathf.Sin(t * 7.9f) + .07f * Mathf.Sin(t * 13.1f), pop = 1 + .9f * Mathf.Exp(-age * 9);
            node.transform.position = Middle + OnWall(twinFace, twin, .05f); node.transform.rotation = eye.transform.rotation * Quaternion.Euler(0, 0, -14 * Mathf.Sin(t * 1.3f)); node.transform.localScale = Vector3.one * (.31f * pop * beat);
            twinStar.Paint.color = new Color(1, .82f, .55f, power * (.80f + .2f * beat));
            // It burns from both its ends towards the middle.
            float part = .5f * Mathf.Clamp01(age / .16f) * left;
            for (int i = 0; i < fuse.positionCount; i++) { float k = Mathf.Lerp(.5f - part, .5f + part, i / (fuse.positionCount - 1f)); var p = Vector2.Lerp(glint, twin, k) + Vector2.Perpendicular(twin - glint) * (.06f * Mathf.Sin(k * Mathf.PI * 3 + t * 9)); fuse.SetPosition(i, Middle + OnWall(twinFace, p, .045f)); }
            fusePaint.color = new Color(1, .62f + .2f * Mathf.Sin(t * 31), .22f, .85f * power);
            if (UnityEngine.Random.value < Time.deltaTime * 26) Spark(OnWall(twinFace, Vector2.Lerp(glint, twin, .5f + (UnityEngine.Random.value < .5f ? part : -part)), .05f), Vector3.back, 1, 1.2f, new Color(1, .72f, .32f), .012f);
        }

        // ---- what the world tells of
        bool CharmHappened(string kind, Vector3 at, int actor, int n)
        {
            bool mine = actor == CabaretNetwork.Actor; int face = Nearest(at); var hit = new Vector2(at.x - FaceAt(face).x, at.y - FaceAt(face).y); float near = mine ? 1 : .75f;
            switch (kind)
            {
                case "tied": Tied(actor, n); return true;
                case "echo": case "golden":
                    // A golden shadow of the pick does the swing once more; where it lands the same place is struck again, a fifth higher.
                    bool gold = kind == "golden"; Again(actor, gold); Swung(actor, CharmRules.Bell, gold ? 9 : 5); Soon(Lands, () =>
                    {
                        if (loose[face].Coming || !loose[face].Landed) hit.y = Mathf.Max(hit.y, .3f);
                        var on = OnWall(face, hit); Run(face, hit + new Vector2(.05f, .04f), Time.time); Jar(face, hit, .7f); string step = "step" + (PrisonRules.Step(n) + 1);
                        Play(Of("heavy", face), on, .85f * near, 1.5f); Play(step, on, near, 1.5f, true); Play(step, on, .55f * near, 3, true); Play("clean", on, .7f * near, 1.5f, true); if (mine) Kick(1.3f, .09f);
                        RingOfGold(on); Spark(on, Vector3.back, 26, 3.8f, Gold, .018f); Glow(on + Vector3.back * .25f, Gold, gold ? 2.7f : 1.7f); flare[face] = Mathf.Max(flare[face], .8f);
                        if (gold) { Play("step8", on, .8f * near, 1.5f, true); Play("step8", on, .5f * near, 2, true); Spark(on, Vector3.back, 40, 5.4f, Gold, .022f); chipDepth = deep[face]; Chip(on, Vector3.back, 10, .034f, 3); chipDepth = 0; if (mine) Kick(1.9f, .12f); }
                    });
                    return true;
                case "chain": Soon(Falling(actor), () => Chain(face, OnWall(face, hit), near)); return true;
                case "sparked":
                    { var on = OnWall(face, hit); Run(face, hit, Time.time, 1.2f); Jar(face, hit, .9f); Play("step" + (n == 1 ? 5 : 8), on, .42f * near, 1, true); Play(Of("coal", face), on, .5f * near); Spark(on, Vector3.back, 22, 4, new Color(1, .74f, .34f), .018f); chipDepth = deep[face]; Chip(on, Vector3.back, 7, .026f, 2.4f); chipDepth = 0; flare[face] = 1; }
                    return true;
                case "flies": Flies(FaceAt(face) + new Vector3(0, -.15f, -.2f), n); Swung(actor, CharmRules.Magnet, 4); return true;
                case "nest": Nested(face, near); return true;
                case "forgiven": if (!mine) Soon(Lands + .1f, () => Hums(actor)); return true;
                case "carried": Soon(mine ? Lands : Lands + .1f, () => { var on = OnWall(face, hit); Play("step3", on, .5f, 1, true); Play("step4", on, .6f, 1, true); RingOfGold(on); Glow(on + Vector3.back * .3f, new Color(.72f, .80f, 1), 1.6f); }); return true;
                case "brittle": Soon(Falling(actor) + .9f, Freezes); return true;
                case "flung": case "spooned": return true;
                default: return false;
            }
        }
        /// A thin ring of golden dust.
        void RingOfGold(Vector3 at)
        {
            for (int i = 0; i < 22; i++) { float a = (i + UnityEngine.Random.value * .6f) * Mathf.PI * 2 / 22; var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), -.12f); dust.Emit(new ParticleSystem.EmitParams { position = Middle + at + way * .06f + Vector3.back * .05f, velocity = way * UnityEngine.Random.Range(1.5f, 1.8f), startSize = UnityEngine.Random.Range(.07f, .12f), startLifetime = UnityEngine.Random.Range(.35f, .6f), startColor = new Color(1, .80f, .36f, .55f) }, 1); }
        }
        /// The tuning fork takes the miss: a clear low note, and it trembles.
        void Hums(int actor) { var s = Swings(actor); var at = s.Pick ? s.Pick.position - Middle : Vector3.zero; Play("step1", at, .55f, .5f, true); Play("step5", at, .30f, .5f, true); Swung(actor, CharmRules.Fork, 7); }

        // Sparks that run along the wall to both sides from where the second glint was hit.
        sealed class Runner { internal Vector3 From; internal float Since, Way; internal int Last; }
        readonly List<Runner> runners = new List<Runner>(); Light runnerLight;
        void Chain(int face, Vector3 at, float near)
        {
            for (int side = -1; side <= 1; side += 2) runners.Add(new Runner { From = at, Since = Time.time, Way = side });
            float beat = ToTheBeat(); Play("charged", at, .42f * near, 1.5f, true); foreach (var (after, step) in new[] { (0f, "step3"), (.075f, "step5"), (.15f, "step6"), (.225f, "step8") }) Play(step, at, .8f * near, 1, true, beat + after);
            RingOfDust(at, Vector3.back); Spark(at, Vector3.back, 40, 5.5f, new Color(1, .82f, .46f), .02f); Glow(at + Vector3.back * .3f, new Color(1, .76f, .38f), 2.2f); if (near == 1) Kick(1.5f, .12f);
        }
        void Running(float t, float dt)
        {
            float bright = 0;
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                var r = runners[i]; float gone = (t - r.Since) * 1.9f / CharmRules.SparkRuns, x = r.From.x + r.Way * gone;
                if (gone > 3.9f || Mathf.Abs(x) > 7.5f) { runners.RemoveAt(i); continue; }
                for (int n = 0; n < 5; n++)
                {
                    float at = x - r.Way * UnityEngine.Random.value * 1.9f / CharmRules.SparkRuns * dt; int f = Mathf.Clamp(Mathf.RoundToInt((at + 6.65f) / 1.9f), 0, 7); var p = new Vector2(Mathf.Clamp(at - FaceAt(f).x, -.95f, .95f), r.From.y - FaceAt(f).y + .22f * Mathf.Sin(at * 5.3f) * Mathf.Min(1, gone));
                    var on = OnWall(f, p, .04f); Spark(on, Vector3.back + Vector3.right * r.Way * 1.5f, 2, 2.6f, new Color(1, .74f, .30f), .02f); if (bright == 0) runnerLight.transform.localPosition = on + Vector3.back * .3f;
                }
                bright = 2.2f;
            }
            runnerLight.intensity = Mathf.MoveTowards(runnerLight.intensity, bright, dt * 16);
        }
        // ---- coal that flies into the cart
        sealed class Flyer { internal SpriteLike Halo; internal Transform One; internal Vector3 From; internal float Since, Side; internal int Depth; }
        readonly List<Flyer> flyers = new List<Flyer>();
        void Flies(Vector3 from, int depth)
        {
            depth = Mathf.Clamp(depth, 0, Depths - 1); string kind = "Lump" + UnityEngine.Random.Range(0, 3) + ".d" + depth; if (!props.ContainsKey(kind)) kind = "Lump0";
            var one = Thing(kind, room); one.GetComponent<MeshRenderer>().sharedMaterial = LumpPaint(depth); one.localScale = Vector3.one * .17f; one.localPosition = from; one.localRotation = UnityEngine.Random.rotation;
            // Black coal before black coal is not seen: what the magnet pulls glows on its way, and lights the wall and the cart.
            var halo = Star("Pulled coal", room, soft); halo.Paint.renderQueue = 3192; halo.Drawn.gameObject.SetActive(true); Glow(from, Pulled, 1.6f); Spark(from, Vector3.back, 18, 3, Pulled, .016f); if (!pullLight) pullLight = Shine("Light of pulled coal", room, from, Pulled, 0, 3.6f);
            flyers.Add(new Flyer { Halo = halo, One = one, From = from, Since = Time.time, Side = UnityEngine.Random.Range(-.25f, .25f), Depth = depth }); Play("clean", from, .5f, .5f); Play("dzing", from, .22f, .7f);
        }
        static readonly Color Pulled = new Color(1, .56f, .24f); Light pullLight;
        void Flying(float t, float dt)
        {
            if (pullLight) pullLight.intensity = Mathf.MoveTowards(pullLight.intensity, flyers.Count > 0 ? 3.4f : 0, dt * 18); var eye = Camera.main;
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i]; float k = (t - f.Since) / CharmRules.MagnetFlies; if (!f.One || k >= 1 || !wagon) { if (k >= 1 && f.One && wagon) Spark(f.One.localPosition, Vector3.up, 16, 2.4f, Pulled, .016f); if (f.One) Destroy(f.One.gameObject); if (f.Halo != null && f.Halo.Drawn) Destroy(f.Halo.Drawn.gameObject); flyers.RemoveAt(i); continue; }
                var to = wagon.localPosition + Vector3.up * .74f; float far = (to - f.From).magnitude, e = k * k * (3 - 2 * k), up = Mathf.Clamp(.45f + .16f * far, .5f, 1.5f);
                // Out into the room round the posts, and down into the tub.
                var p = Vector3.Lerp(f.From, to, e) + new Vector3(0, up * 4 * k * (1 - k), -(.35f + .5f * Mathf.Abs(f.Side)) * 4 * k * (1 - k)); var way = p - f.One.localPosition; f.One.localPosition = p; f.One.Rotate(520 * dt, 340 * dt, 0);
                if (eye) { var on = Middle + p; f.Halo.Drawn.transform.SetPositionAndRotation(on + (eye.transform.position - on).normalized * .21f, eye.transform.rotation); /* before the lump, which is .34 across */ f.Halo.Drawn.transform.localScale = Vector3.one * (.86f + .10f * Mathf.Sin(t * 40)); f.Halo.Paint.color = new Color(1, .62f, .26f, .80f * Mathf.Clamp01(k * 8)); } pullLight.transform.localPosition = p; for (float n = dt * 130; n > 0 && (n >= 1 || UnityEngine.Random.value < n); n--) Spark(p, way * -2, 1, .7f, Pulled, .020f);
                chipDepth = f.Depth; if (UnityEngine.Random.value < dt * 30) Crumb(p, UnityEngine.Random.Range(.008f, .02f), way * 6); chipDepth = 0; if (UnityEngine.Random.value < dt * 40) Dust(p, way * 3, 1, .13f, .35f, Powder, .04f, .9f);
            }
        }
        void Nested(int face, float near)
        {
            var at = FaceAt(face) + Vector3.back * .3f; foreach (var (after, step) in new[] { (.20f, "step1"), (.30f, "step3"), (.40f, "step5"), (.50f, "step6") }) Soon(after, () => Play(step, at, .55f * near, 1, true)); Soon(.24f, () => { Spark(at, Vector3.back, 46, 4, Gold, .018f); Glow(at, Gold, 1.9f); });
        }
        float frozen = -99;
        void Freezes() { frozen = Time.time; Play("step8", new Vector3(0, 1.5f, 6), .6f, 1.5f, true); Play("step6", new Vector3(0, 1.5f, 6), .5f, 2, true); }

        // ---- the bell's second blow
        /// Where the pick has been in the last second.
        void Traced(Handle h, Swinger s) { h.Trace.Add((Time.time, s.Pick.position, s.Pick.rotation)); while (h.Trace.Count > 1 && Time.time - h.Trace[0].T > 1.3f) h.Trace.RemoveAt(0); }
        sealed class Shade { internal Transform One; internal Material Paint; internal (float T, Vector3 At, Quaternion Turn)[] Way; internal float Since, From; internal bool Gold; }
        readonly List<Shade> shades = new List<Shade>(); const float ShadeLasts = .44f;
        void Again(int actor, bool gold = false)
        {
            var s = Swings(actor); if (!s.Pick || shades.Count >= 4 || !handles.TryGetValue(actor, out var h)) return;
            var way = h.Trace.FindAll(p => p.T >= s.At - .05f && p.T <= s.At + ShadeLasts).ToArray(); if (way.Length < 4) return;
            var paint = new Material(Shader.Find("Sprites/Default")) { name = "Shadow of a blow", renderQueue = 3180 }; var go = new GameObject("Shadow of a blow"); go.transform.SetParent(room, false); go.transform.localScale = s.Pick.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = s.Pick.GetComponent<MeshFilter>().sharedMesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            shades.Add(new Shade { One = go.transform, Paint = paint, Way = way, Since = Time.time, From = s.At, Gold = gold });
        }
        void Shading(float t)
        {
            for (int i = shades.Count - 1; i >= 0; i--)
            {
                var g = shades[i]; float k = t - g.Since; if (!g.One || k > ShadeLasts) { if (g.One) Destroy(g.One.gameObject); Destroy(g.Paint); shades.RemoveAt(i); continue; }
                int n = 1; while (n < g.Way.Length - 1 && g.Way[n].T < g.From + k) n++;
                var (a, b) = (g.Way[n - 1], g.Way[n]); float part = Mathf.Clamp01((g.From + k - a.T) / Mathf.Max(.001f, b.T - a.T)); g.One.SetPositionAndRotation(Vector3.Lerp(a.At, b.At, part), Quaternion.Slerp(a.Turn, b.Turn, part));
                g.Paint.color = (g.Gold ? new Color(1, .84f, .30f, .95f) : new Color(1, .80f, .34f, .62f)) * new Color(1, 1, 1, Mathf.Clamp01((ShadeLasts - k) / .26f));
            }
        }

        // ---- on the handle
        /// One charm on its cord: hangs from the handle and swings by itself.
        sealed class Hung { internal int Charm; internal Transform One, Cord; internal Vector3 Off = Vector3.down, Pace, Was, Went; internal float Kick, Turn; }
        sealed class Handle { internal readonly List<Hung> On = new List<Hung>(); internal int[] Of = None; internal SpriteLike Free; internal int Seen; internal readonly List<(float T, Vector3 At, Quaternion Turn)> Trace = new List<(float, Vector3, Quaternion)>(); }
        readonly Dictionary<int, Handle> handles = new Dictionary<int, Handle>();
        /// Where they hang, from the pick's middle: under the head, one below the other.
        static readonly Vector3[] Places = { new Vector3(-.032f, .20f, -.012f), new Vector3(.032f, .11f, -.012f), new Vector3(-.032f, .02f, -.012f) };
        const float CordLong = .060f, CharmSize = .052f;
        /// On somebody else's pick larger than it is, or nobody sees at three steps what hangs there.
        const float CordFar = .085f, CharmFar = .078f;
        Material cordPaint, freePaint;
        void BuildCharms()
        {
            if (!Charmed) return;
            cordPaint = Plain(new Color(.52f, .10f, .08f), .8f); twinStar = Star("Second glint", room, (Texture2D)starDrawn.Paint.mainTexture); twinStar.Paint.renderQueue = 3200;
            var line = new GameObject("Fuse"); line.transform.SetParent(room, false); fuse = line.AddComponent<LineRenderer>(); fusePaint = new Material(Shader.Find("Sprites/Default")) { name = "Fuse", mainTexture = soft, renderQueue = 3195 }; owned.Add(fusePaint);
            fuse.sharedMaterial = fusePaint; fuse.positionCount = 14; fuse.widthMultiplier = .035f; fuse.useWorldSpace = true; fuse.shadowCastingMode = ShadowCastingMode.Off; fuse.receiveShadows = false; fuse.enabled = false;
            runnerLight = Shine("Light of the running sparks", room, Vector3.zero, new Color(1, .72f, .34f), 0, 2.6f); BuildCharmFeel(); BuildBench(); BuildBell();
        }
        /// Every frame of whoever holds a pick, after it has its place.
        void Dangle(int actor, Swinger s, bool shown, float dt)
        {
            if (!Charmed || !cordPaint) return;
            if (!handles.TryGetValue(actor, out var h)) handles[actor] = h = new Handle(); h.Seen = Time.frameCount;
            var has = Charms(actor); if (shown && Array.IndexOf(has, CharmRules.Bell) >= 0) Traced(h, s);
            // At six and a half metres a charm is three dots: with twelve inside that is thirty of them, and their cords, for nothing.
            var eyes = Camera.main; if (shown && eyes && actor != CabaretNetwork.Actor && (s.Pick.position - eyes.transform.position).sqrMagnitude > 42) shown = false;
            if (!ReferenceEquals(has, h.Of))
            {
                h.Of = has; for (int i = h.On.Count - 1; i >= 0; i--) if (i >= has.Length || h.On[i].Charm != has[i]) { Drop(h.On[i]); h.On.RemoveAt(i); }
                for (int i = h.On.Count; i < has.Length && i < 3; i++) { var c = new Hung { Charm = has[i], One = CharmModel(has[i], room), Cord = QuestReplaceKit.Block(room, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, cordPaint, "Cord").transform }; c.One.localScale = Vector3.one * (actor == CabaretNetwork.Actor ? CharmSize : CharmFar); h.On.Add(c); }
            }
            for (int i = 0; i < h.On.Count; i++)
            {
                var c = h.On[i]; if (c.One.gameObject.activeSelf != shown) { c.One.gameObject.SetActive(shown); c.Cord.gameObject.SetActive(shown); c.Was = Vector3.zero; } if (!shown) continue;
                Swing(c, s.Pick.TransformPoint(Places[i]), s.Pick.rotation, actor == CabaretNetwork.Actor ? CordLong : CordFar, dt);
            }
            // The next free place glimmers until something hangs there.
            bool free = shown && h.On.Count < Mathf.Min(3, TierOf(actor)) && jail["hooks"]?[actor.ToString()] != null; if (free && h.Free == null) h.Free = Star("Free place", room, (Texture2D)starDrawn.Paint.mainTexture);
            if (h.Free == null) return; var node = h.Free.Drawn.gameObject; if (node.activeSelf != free) node.SetActive(free); var eye = Camera.main; if (!free || !eye) return;
            float beat = .5f + .5f * Mathf.Sin(Time.time * 3.4f + actor); node.transform.position = s.Pick.TransformPoint(Places[h.On.Count] + new Vector3(0, 0, -.02f)); node.transform.rotation = eye.transform.rotation; node.transform.localScale = Vector3.one * (.07f + .05f * beat); h.Free.Paint.color = new Color(1, .86f, .55f, .35f + .6f * beat);
        }
        /// A weight on a cord: it lags behind the hand, swings out, comes to rest.
        void Swing(Hung c, Vector3 from, Quaternion about, float cord, float dt)
        {
            if (c.Was == Vector3.zero || (from - c.Was).sqrMagnitude > 1) { c.Was = from; c.Went = Vector3.zero; c.Off = Vector3.down; c.Pace = Vector3.zero; }
            if (dt > 1e-4f)
            {
                var went = (from - c.Was) / dt; var pull = Vector3.ClampMagnitude((went - c.Went) / dt, 45); c.Was = from; c.Went = went;
                for (int n = 0; n < 2; n++) { float d = dt * .5f; c.Pace += (Vector3.down * 9.8f - pull * .55f) * (d / .10f); if (c.Kick > 0) c.Pace += about * Vector3.right * (c.Kick * Mathf.Sin(Time.time * 47) * d * 60); c.Pace *= Mathf.Exp(-3.2f * d); c.Off += c.Pace * d; c.Off.Normalize(); c.Pace = Vector3.ClampMagnitude(c.Pace - Vector3.Dot(c.Pace, c.Off) * c.Off, 14); }
                c.Kick = Mathf.MoveTowards(c.Kick, 0, dt * 12);
            }
            float size = c.One.localScale.x; var knot = from + c.Off * cord; c.One.SetPositionAndRotation(knot + c.Off * size, Quaternion.FromToRotation(Vector3.down, c.Off) * Quaternion.Euler(0, about.eulerAngles.y + c.Turn, 0));
            c.Cord.position = (from + knot) / 2; c.Cord.rotation = Quaternion.FromToRotation(Vector3.up, c.Off); c.Cord.localScale = new Vector3(.005f, cord, .005f);
        }
        void Swung(int actor, int charm, float hard) { if (handles.TryGetValue(actor, out var h)) foreach (var c in h.On) if (c.Charm == charm) c.Kick = Mathf.Max(c.Kick, hard); }
        void Drop(Hung c) { if (c.One) Destroy(c.One.gameObject); if (c.Cord) Destroy(c.Cord.gameObject); }
        void Handles()
        {
            List<int> gone = null; foreach (var pair in handles) if (pair.Value.Seen != Time.frameCount) (gone ??= new List<int>()).Add(pair.Key); if (gone == null) return;
            foreach (int actor in gone) { foreach (var c in handles[actor].On) Drop(c); if (handles[actor].Free != null) Destroy(handles[actor].Free.Drawn.gameObject); handles.Remove(actor); }
        }
        void Charming(float t, float dt) { if (!Charmed || !cordPaint) return; Twinned(t); Shading(t); Running(t, dt); Flying(t, dt); Feeling(t, dt); Benching(t, dt); Bells(t); }

        /// A charm as a thing within a ball of radius 1, its top at the cord. What the art brings is called Charm.<name>; until then a
        /// find of the mine stands in, or a few blocks.
        static readonly string[] CharmParts = { "bell", "magnet", "fox", "fork", "spark", "ring", "mittens", "icicle", "tail", "star" };
        readonly Dictionary<Color, Material> plains = new Dictionary<Color, Material>();
        Material Paint(Color c, float glow = .5f) { if (!plains.TryGetValue(c, out var m)) plains[c] = m = Plain(c, glow); return m; }
        Transform CharmModel(int charm, Transform parent)
        {
            var root = new GameObject("Charm " + CharmParts[Mathf.Clamp(charm, 0, 9)]).transform; root.SetParent(parent, false);
            Transform Like(string prop, Vector3 at, float size, Quaternion turn) { var t = Thing(prop, root); t.localPosition = at; t.localScale = Vector3.one * size; t.localRotation = turn; return t; }
            void Box(PrimitiveType type, Vector3 at, Vector3 size, Color c, Quaternion turn = default, float glow = .5f) => QuestReplaceKit.Block(root, type, at, size, turn == default ? Quaternion.identity : turn, Paint(c, glow));
            var iron = new Color(.56f, .57f, .62f); var orange = new Color(.86f, .42f, .14f); var cream = new Color(.93f, .86f, .74f);
            if (props.ContainsKey("Charm." + CharmParts[charm])) Like("Charm." + CharmParts[charm], Vector3.zero, 1, Quaternion.identity);
            else switch (charm)
            {
                case CharmRules.Bell: Like("Bell", Vector3.zero, 1.05f, Quaternion.identity); break;
                case CharmRules.Magnet: Like("Horseshoe", Vector3.zero, 1.05f, Quaternion.identity); Box(PrimitiveType.Cube, new Vector3(-.52f, -.86f, 0), new Vector3(.40f, .30f, .34f), new Color(.85f, .16f, .12f)); Box(PrimitiveType.Cube, new Vector3(.52f, -.86f, 0), new Vector3(.40f, .30f, .34f), new Color(.85f, .16f, .12f)); break;
                case CharmRules.Mittens: Like("Mitten", new Vector3(-.42f, -.12f, .12f), .72f, Quaternion.Euler(0, 20, 14)); Like("Mitten", new Vector3(.42f, -.30f, -.10f), .72f, Quaternion.Euler(0, 200, -10)); break;
                case CharmRules.Star: Like("Star", Vector3.zero, 1, Quaternion.identity); break;
                case CharmRules.Icicle: Like("CrystalIce", Vector3.zero, 1, Quaternion.Euler(180, 0, 0)); break;
                case CharmRules.Spark:
                    Box(PrimitiveType.Cube, new Vector3(-.18f, 0, 0), new Vector3(.80f, 1.25f, .55f), new Color(.24f, .24f, .28f), Quaternion.Euler(0, 24, 17)); Box(PrimitiveType.Cube, new Vector3(.38f, -.12f, 0), new Vector3(.26f, 1.35f, .30f), iron, Quaternion.Euler(0, 0, -16)); Box(PrimitiveType.Sphere, new Vector3(.16f, -.62f, -.12f), Vector3.one * .42f, new Color(1, .60f, .18f), default, 2.2f); break;
                case CharmRules.Fork: Box(PrimitiveType.Cylinder, new Vector3(0, .55f, 0), new Vector3(.20f, .42f, .20f), iron); Box(PrimitiveType.Cube, new Vector3(0, .10f, 0), new Vector3(.78f, .18f, .20f), iron); foreach (float x in new[] { -.30f, .30f }) Box(PrimitiveType.Cube, new Vector3(x, -.45f, 0), new Vector3(.18f, 1.05f, .20f), iron); break;
                case CharmRules.Ring: for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6; Box(PrimitiveType.Cube, new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * .72f, new Vector3(.42f, .30f, .36f), new Color(.34f, .34f, .38f), Quaternion.Euler(0, 0, -i * 30)); } break;
                case CharmRules.Fox: Box(PrimitiveType.Sphere, new Vector3(0, .1f, 0), new Vector3(1.05f, .92f, .92f), orange); Box(PrimitiveType.Sphere, new Vector3(0, -.12f, -.52f), new Vector3(.42f, .34f, .62f), cream); Box(PrimitiveType.Sphere, new Vector3(0, -.08f, -.86f), Vector3.one * .16f, new Color(.08f, .06f, .06f)); foreach (float x in new[] { -.34f, .34f }) Box(PrimitiveType.Cube, new Vector3(x, .62f, 0), new Vector3(.30f, .46f, .16f), orange, Quaternion.Euler(0, 0, -x * 50)); break;
                default: for (int i = 0; i < 6; i++) Box(PrimitiveType.Sphere, new Vector3(.34f * Mathf.Sin(i * 1.1f), .8f - .32f * i, 0), Vector3.one * (.40f - .045f * i), new Color(.62f, .50f, .50f)); break;
            }
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            return root;
        }
    }
}
