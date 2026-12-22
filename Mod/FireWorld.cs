using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The estate's fires as the world says they burn (2.25). Finds the hall's hearth and courtyard brazier, the
    // grounds' campfire and the twelve table candles, draws them with FireFx (hiding the 2.24 tongues, sparks and wick
    // ribbons), and follows `festive.heat` from the server: each fire's strength, which candles are out, the
    // marshmallows' roast and the logs burning in a fire, with a burst for every fire event (a lump hissing in the
    // coals, a log thrown on, a sparkler or candle lit, a snuffed flame...). Against a 2.24 world (no `heat`) the fires
    // just burn as laid.
    internal sealed class FireWorld : MonoBehaviour
    {
        internal static FireWorld Instance;
        sealed class Source { internal FireFx Fx; internal int Candle = -1; internal FireFx.Candles Row; internal Vector3 Foot; internal bool Outdoor, Spawned; }
        // (2.25 int) Fires drawn by other features (Places: the lodge's hearth) join the world's heat here: the world's level drives
        // them, and the world's fire there is not drawn a second time (a flame Unmatched already drew there is taken away).
        static readonly List<Source> adopted = new List<Source>();
        internal static void Adopt(FireFx fx, Vector3 foot, bool outdoor = false) { if (fx) adopted.Add(new Source { Fx = fx, Foot = foot, Outdoor = outdoor }); }
        readonly List<Source> sources = new List<Source>();
        FireFx.Candles candles;
        GameObject hall;
        bool hallDone, groundsDone, wingDone;
        int[] serverToSource;
        uint lastEvent;
        bool seenEvents;
        float nextLook;
        readonly Dictionary<int, FireFx> burningSugar = new Dictionary<int, FireFx>();
        readonly Dictionary<int, (Renderer r, MaterialPropertyBlock b)> logs = new Dictionary<int, (Renderer, MaterialPropertyBlock)>();
        static Material bark;

        internal static void Install(GameObject venueRoot)
        {
            if (!FireFx.Supported || Instance) return;
            Instance = venueRoot.AddComponent<FireWorld>(); Instance.hall = venueRoot;
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
        /// (2.34.46) The courtyard fire place's logs and coals (CourtFire): they cool with the fire, whichever is built first.
        static Renderer courtFuel;
        internal static void CourtFuel(Renderer r)
        {
            courtFuel = r; if (!Instance) return;
            foreach (var s in Instance.sources) if (s.Fx && s.Fx.Look == FireLook.Brazier) s.Fx.BindFuel(r);
        }

        // From the vertices, not the renderers' bounds: VenuePracticalLights widens those for its animation.
        static Bounds Union(IEnumerable<Renderer> rs)
        {
            Bounds b = default; bool any = false;
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                foreach (var v in mf.sharedMesh.vertices) { var p = r.transform.TransformPoint(v); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            }
            return b;
        }

        // VenueModel.SetVisible re-enables active renderers on a return visit.
        static void Retire(Renderer r)
        {
            r.enabled = false;
            r.gameObject.SetActive(false);
        }

        void BindHall()
        {
            var nodes = hall.GetComponentsInChildren<Transform>(true);
            var lights = hall.GetComponentsInChildren<Light>(true);
            foreach (var (prefix, light, look) in new[] { ("Hearth tongue", "Hearth fire", FireLook.Hearth), ("Brazier tongue", "Courtyard fire", FireLook.Brazier) })
            {
                var tongues = nodes.Where(t => t.name.StartsWith(prefix)).Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
                if (tongues.Length == 0) continue;
                var b = Union(tongues);
                var foot = new Vector3(b.center.x, b.min.y, b.center.z);
                float radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * .85f, .2f, .5f);
                var pool = lights.FirstOrDefault(l => l.name == light);
                // The lodge can register before or after the hall on different
                // clients. The two authored fires must keep the same ribbons.
                var fx = FireFx.Create(hall.transform, foot, look, radius, look == FireLook.Hearth ? 3 : 4, false, null);
                if (!fx) continue;
                // Fuel in the hall mesh shares paints with the other fire.
                // Dim only this renderer's material slots when the bed cools.
                var shell = look == FireLook.Hearth ? hall.transform.Find("17 | Carillon hearth lounge") : null;
                if (shell) fx.BindFuel(shell.GetComponent<Renderer>());
                if (look == FireLook.Brazier && courtFuel) fx.BindFuel(courtFuel);
                foreach (var r in tongues) Retire(r);
                string sparkPrefix = prefix.Replace("tongue", "spark");
                foreach (var t in nodes.Where(t => t.name.StartsWith(sparkPrefix))) { var r = t.GetComponent<Renderer>(); if (r) Retire(r); }
                // The 2.24 crackle loop on the light's node: the fire has its own now.
                var old = pool ? pool.GetComponent<AudioSource>() : null; if (old) { old.Stop(); old.enabled = false; }
                sources.Add(new Source { Fx = fx, Foot = foot, Outdoor = look == FireLook.Brazier });
            }
            var wicks = nodes.Where(t => t.name.StartsWith("Candle wick ")).OrderBy(t => t.name).Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
            if (wicks.Length > 0)
            {
                var glows = lights.Where(l => l.name.StartsWith("Table glow ")).ToArray();
                var at = wicks.Select(r => r.transform.position).ToArray(); // (the wick node stands at the wick's foot)
                var matched = at.Select(w => glows.OrderBy(g => (g.transform.position - w).sqrMagnitude).FirstOrDefault()).ToArray();
                candles = new FireFx.Candles(hall.transform, at, matched);
                foreach (var r in wicks) Retire(r);
                for (int i = 0; i < at.Length; i++) sources.Add(new Source { Candle = i, Row = candles, Foot = at[i] });
            }
            hallDone = true; serverToSource = null;
            Debug.Log("[Starlight Cabaret] Fires: " + sources.Count(s => s.Fx) + " fires and " + (candles?.Wicks.Length ?? 0) + " candles drawn");
        }

        // A fallback may already exist when a streamed prop finally arrives.
        void Register(Source actual)
        {
            if (!actual.Fx) return;
            for (int i = sources.Count-1; i >= 0; i--) {
                var s = sources[i];
                if (!s.Spawned || !s.Fx || s.Fx.Look != actual.Fx.Look ||
                    (s.Foot-actual.Foot).sqrMagnitude > 2.5f*2.5f) continue;
                actual.Fx.Level = s.Fx.Level;
                s.Fx.gameObject.SetActive(false);
                Destroy(s.Fx.gameObject);
                sources.RemoveAt(i);
                break;
            }
            sources.Add(actual);
            serverToSource = null;
        }

        void BindGrounds()
        {
            var light = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.name == "Grounds firelight");
            if (!light) return;
            var model = light.transform.parent ? light.transform.parent.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == "Grounds Campfire" && (r.bounds.center - light.transform.position).sqrMagnitude < 4).OrderBy(r => (r.bounds.center - light.transform.position).sqrMagnitude).FirstOrDefault() : null;
            Vector3 foot = light.transform.position - Vector3.up * .45f;
            if (model) { var b = model.bounds; foot = new Vector3(b.center.x, b.min.y + b.size.y * .35f, b.center.z); }
            // (Grounds keeps animating its light, by LevelNear.)
            var fx = FireFx.Create(light.transform.parent, foot, FireLook.Campfire, .4f, 1, true, null);
            Register(new Source { Fx = fx, Foot = foot, Outdoor = true });
            groundsDone = true; serverToSource = null;
            Debug.Log("[Starlight Cabaret] Fires: campfire at " + foot.ToString("F2") + (model ? " on " + model.name : ""));
        }

        // 2.25 pass 2: the quest wing's closed fires — the kitchen stove, and every coal bin (boiler, kitchen, cellar) —
        // glow (FireFx.ClosedGlow). Cosmetic only: no heat of the world's, quest logic untouched.
        void BindWing()
        {
            var wing = QuestWing.Instance;
            if (!wing || !wing.Ready) return;
            wingDone = true;
            var rs = wing.GetComponentsInChildren<Renderer>(true);
            var stoves = rs.Where(r => r.name == "kitchen_stove").ToArray();
            int n = 0, bins = 0;
            foreach (var s in stoves) if (ClosedGlow.Stove(s.transform.parent, s)) n++;
            foreach (var b in rs.Where(r => r.name.StartsWith("coal_bin")))
            {
                // Every coal bin glows, the cellar's too (owner, 10 Dec): it was only those by a stove or a boiler.
                if (ClosedGlow.CoalBin(b.transform.parent, b)) bins++;
            }
            Debug.Log("[Starlight Cabaret] Fires: " + n + " stove(s) and " + bins + " coal bin(s) glowing in the wing");
        }

        /// How strongly the fire nearest a point burns (for lights others animate): 1 without news.
        internal static float LevelNear(Vector3 at)
        {
            if (!Instance) return 1;
            Source best = null; float d = 9;
            foreach (var s in Instance.sources) if (s.Fx) { float e = (s.Foot - at).sqrMagnitude; if (e < d) { d = e; best = s; } }
            return best != null ? Mathf.Clamp(best.Fx.Heat, 0, 1.5f) : 1;
        }

        void Update()
        {
            float t = Time.time;
            if (adopted.Count > 0)
            {
                foreach (var a in adopted) Register(a);
                adopted.Clear();
            }
            if (!hallDone && hall) BindHall();
            if (!groundsDone && t > nextLook) { nextLook = t + 2; BindGrounds(); }
            if (!wingDone && QuestWing.Instance && QuestWing.Instance.Ready) BindWing();
            var wind = Grounds.Wind.World;
            foreach (var s in sources) if (s.Fx && s.Outdoor) s.Fx.Wind = wind;
            if (candles != null && PlayerController.instance && PlayerController.instance.rb)
            {
                // Air pushed by somebody walking past a table candle: the nearest wick within a metre leans.
                var me = PlayerController.instance.rb;
                candles.Lean(me.worldCenterOfMass, me.linearVelocity);
            }
            var heat = NativeCabaretClient.Festive?["heat"] as JObject;
            if (heat == null) return;
            var fires = heat["fires"] as JArray;
            if (fires != null && (serverToSource == null || serverToSource.Length != fires.Count)) Map(fires);
            if (fires != null && !spawned && t - installed > 12) { spawned = true; Unmatched(fires); Map(fires); } // (Unmatched clears the map for the fires it adds: mapped again before the loop below reads it — it threw a NullReferenceException once per scene, 12 s in)
            if (fires != null)
                for (int i = 0; i < fires.Count && i < serverToSource.Length; i++)
                {
                    int k = serverToSource[i]; if (k < 0) continue;
                    float level = (float?)fires[i]["level"] ?? 1;
                    var s = sources[k];
                    if (s.Fx) s.Fx.Level = level; else if (s.Candle >= 0) s.Row?.SetLit(s.Candle, level > .5f);
                }
            Events(heat["events"] as JArray);
            Roasts(heat["roast"] as JArray);
            Logs(heat["logs"] as JArray);
        }

        bool spawned; float installed = -1;
        void Start() { installed = Time.time; }
        // A fire of the world with nothing drawn for it (one added to the map: a stall's brazier, a stove): drawn here.
        void Unmatched(JArray fires)
        {
            for (int i = 0; i < fires.Count && i < serverToSource.Length; i++)
            {
                if (serverToSource[i] >= 0) continue;
                string kind = (string)fires[i]["kind"]; var a = fires[i]["at"] as JArray; if (a == null) continue;
                var at = new Vector3((float)a[0], (float)a[1], (float)a[2]); float r = (float?)fires[i]["r"] ?? .4f;
                if (kind == "candle")
                {
                    // A candle of the world's with no lantern drawn for it: its flame alone, a row of one.
                    var row = new FireFx.Candles(transform, new[] { at }, new Light[0]);
                    sources.Add(new Source { Candle = 0, Row = row, Foot = at });
                    continue;
                }
                var look = kind == "hearth" ? FireLook.Hearth : kind == "brazier" ? FireLook.Brazier : kind == "stove" ? FireLook.Stove : FireLook.Campfire;
                var fx = FireFx.Create(transform, at, look, r, 40 + i, false, null);
                if (fx) { sources.Add(new Source { Fx = fx, Foot = at, Outdoor = look == FireLook.Campfire || look == FireLook.Brazier, Spawned = true }); Debug.Log("[Starlight Cabaret] Fires: drew the world's " + kind + " at " + at.ToString("F2")); }
            }
            serverToSource = null;
        }
        void Map(JArray fires)
        {
            serverToSource = new int[fires.Count];
            for (int i = 0; i < fires.Count; i++)
            {
                serverToSource[i] = -1;
                var at = fires[i]["at"] as JArray; if (at == null) continue;
                var p = new Vector3((float)at[0], (float)at[1], (float)at[2]);
                bool candle = (string)fires[i]["kind"] == "candle";
                float best = candle ? .25f : 2.5f;
                for (int k = 0; k < sources.Count; k++)
                {
                    if ((sources[k].Candle >= 0) != candle) continue;
                    var d = sources[k].Foot - p; d.y *= .5f;
                    if (d.magnitude < best) { best = d.magnitude; serverToSource[i] = k; }
                }
            }
        }

        FireFx Nearest(Vector3 at, float within)
        {
            FireFx best = null; float d = within * within;
            foreach (var s in sources) if (s.Fx) { float e = (s.Fx.transform.position - at).sqrMagnitude; if (e < d) { d = e; best = s.Fx; } }
            return best;
        }

        void Events(JArray events)
        {
            if (events == null) return;
            foreach (var e in events)
            {
                uint n = (uint?)e["n"] ?? 0;
                if (n <= lastEvent) continue;
                lastEvent = n;
                // (The ones already in the first state seen are history.)
                if (!seenEvents) continue;
                var a = e["at"] as JArray; if (a == null) continue;
                var at = new Vector3((float)a[0], (float)a[1], (float)a[2]);
                float size = (float?)e["size"] ?? .2f;
                var kind = (string)e["kind"] switch
                {
                    "feed" => FireBurst.Feed, "hiss" => FireBurst.Hiss, "steam" => FireBurst.Steam, "light" => FireBurst.Light, "snuff" => FireBurst.Snuff,
                    "catch" => FireBurst.Catch, "fizzle" => FireBurst.Fizzle, "out" => FireBurst.Out, "eat" => FireBurst.Eat, _ => (FireBurst)(-1)
                };
                if ((int)kind < 0) continue;
                var fx = kind is FireBurst.Feed or FireBurst.Hiss or FireBurst.Steam or FireBurst.Out ? Nearest(at, 3.5f) : null;
                if (fx) fx.Burst(kind, at, size); else FireEvents.Fallback(kind, at, size);
            }
            seenEvents = true;
        }

        void Roasts(JArray roast)
        {
            var burning = new HashSet<int>();
            if (roast != null)
                foreach (var r in roast)
                {
                    int prop = (int)r["prop"]; float level = (float?)r["roast"] ?? 0; bool fire = (bool?)r["burning"] ?? false;
                    FestiveShop.FireRoast[prop] = level;
                    if (!fire) continue;
                    burning.Add(prop);
                    var model = FestiveShop.ActiveModel(prop);
                    if (!model) continue;
                    if (!burningSugar.TryGetValue(prop, out var fx) || !fx)
                    {
                        fx = FireFx.Create(model, model.TransformPoint(0, .30f, 0), FireLook.Torch, .035f, prop);
                        if (fx) burningSugar[prop] = fx;
                    }
                    if (fx)
                    {
                        // A carried flame trails the way it moves.
                        var body = model.GetComponentInParent<Rigidbody>();
                        fx.Wind = body ? -body.linearVelocity * 1.5f : Vector3.zero;
                        fx.transform.position = model.TransformPoint(0, .30f, 0);
                    }
                }
            foreach (var prop in burningSugar.Keys.ToList())
                if (!burning.Contains(prop)) { var fx = burningSugar[prop]; if (fx) Destroy(fx.gameObject); burningSugar.Remove(prop); }
        }

        void Logs(JArray state)
        {
            var seen = new HashSet<int>();
            if (state != null)
                foreach (var l in state)
                {
                    int prop = (int)l["prop"]; float burn = (float?)l["burn"] ?? 0; bool burning = (bool?)l["burning"] ?? false;
                    seen.Add(prop);
                    if (!logs.TryGetValue(prop, out var view) || !view.r)
                    {
                        var root = NativeProps.Claim(prop, out _); if (!root) continue;
                        var r = root.GetComponentInChildren<MeshRenderer>(); if (!r) continue;
                        view = (r, new MaterialPropertyBlock()); logs[prop] = view;
                    }
                    // Charring darkens the bark; burning, its cracks glow and breathe.
                    var c = Color.Lerp(Color.white, new Color(.16f, .13f, .12f), Mathf.Clamp01(burn * 1.6f));
                    float glow = burning ? (.6f + .4f * FireTime.Noise(FireTime.Seconds, 2.1, prop)) * Mathf.Clamp01(burn * 4f) : 0;
                    view.b.SetColor("_Color", c); view.b.SetColor("_EmissionColor", new Color(1f, .32f, .06f) * glow * 1.8f);
                    view.r.SetPropertyBlock(view.b);
                }
            foreach (var prop in logs.Keys.ToList()) if (!seen.Contains(prop)) { var v = logs[prop]; if (v.r) v.r.SetPropertyBlock(null); logs.Remove(prop); }
        }

        /// The bark for the firewood props (NativeProps asks for "log").
        internal static Material Bark()
        {
            if (bark) return bark;
            var tex = new Texture2D(64, 128, TextureFormat.RGBA32, true) { name = "Firewood bark", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[64 * 128];
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 64; x++)
                {
                    float n = Mathf.PerlinNoise(x * .35f, y * .045f) * .7f + Mathf.PerlinNoise(x * 1.3f, y * .2f) * .3f;
                    float furrow = Mathf.Abs(Mathf.Sin(x * .55f + 3 * Mathf.PerlinNoise(x * .1f, y * .03f)));
                    float v = Mathf.Lerp(.18f, .52f, n) * Mathf.Lerp(.55f, 1f, furrow);
                    px[y * 64 + x] = new Color(v * 1.05f, v * .78f, v * .55f, 1);
                }
            tex.SetPixels32(px); tex.Apply(true); FireKit.Own(tex);
            bark = new Material(Shader.Find("Standard")) { name = "Firewood", mainTexture = tex, color = Color.white };
            bark.SetFloat("_Glossiness", .12f); bark.EnableKeyword("_EMISSION"); bark.SetColor("_EmissionColor", Color.black);
            bark.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; FireKit.Own(bark);
            return bark;
        }
    }

    // Small fire one-offs that do not belong to a fire bed: a sparkler or candle lit, a flame snuffed, a marshmallow
    // catching or eaten, a sparkler fizzling in the snow. One shared emitter, pooled voices.
    internal static class FireEvents
    {
        static ParticleSystem sparks, puffs;
        static readonly AudioSource[] voices = new AudioSource[4];
        static int voice;
        static GameObject root;
        static void Make()
        {
            if (root) return;
            root = new GameObject("Fire one-offs"); Object.DontDestroyOnLoad(root);
            if (FireKit.Sparks)
            {
                sparks = FestiveEffects.Layer(root.transform, "Fire one-off sparks", 64);
                var m = sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .7f); m.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 2f); m.startSize = new ParticleSystem.MinMaxCurve(.006f, .014f); m.gravityModifier = .4f;
                var shape = sparks.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .02f;
                var r = sparks.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FireKit.Sparks; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .04f;
                r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent });
            }
            if (FireKit.Smoke)
            {
                puffs = FestiveEffects.Layer(root.transform, "Fire one-off smoke", 48);
                var m = puffs.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.6f); m.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .4f); m.gravityModifier = -.03f;
                var size = puffs.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .4f), new Keyframe(1, 2.2f)));
                var col = puffs.colorOverLifetime; col.enabled = true; var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.7f, .12f), new GradientAlphaKey(0, 1) });
                col.color = g;
                puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = FireKit.Smoke;
            }
        }
        static void Smoke(Vector3 at, int n, float steam, float size)
        {
            if (!puffs) return;
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = false };
            for (int i = 0; i < n; i++)
            {
                p.velocity = new Vector3(Random.Range(-.15f, .15f), Random.Range(.2f, .5f), Random.Range(-.15f, .15f));
                p.startColor = new Color(0, steam, Random.value, 1); p.startSize = size * Random.Range(.7f, 1.3f); puffs.Emit(p, 1);
            }
        }
        static void Sparks(Vector3 at, int n)
        {
            if (!sparks) return;
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
            sparks.Emit(p, n);
        }
        static void Sound(string key, Vector3 at, float volume)
        {
            var clip = FireKit.Clip(key); if (!clip) return;
            var s = voices[voice];
            if (!s) { s = voices[voice] = new GameObject("Fire one-off voice").AddMapSound(); s.transform.SetParent(root.transform, false); FireKit.Configure(s, .8f, 11); }
            voice = (voice + 1) % voices.Length;
            s.transform.position = at; s.clip = clip; s.volume = volume; s.pitch = Random.Range(.95f, 1.05f); s.Play();
        }
        internal static void Fallback(FireBurst kind, Vector3 at, float size)
        {
            Make();
            switch (kind)
            {
                case FireBurst.Light: Sparks(at, 14); Sound("fire_light", at, .45f); break;
                case FireBurst.Snuff: Smoke(at, 5, .1f, .06f); Sound("fire_snuff", at, .5f); break;
                case FireBurst.Catch: Sparks(at, 8); Smoke(at, 3, 0, .08f); Sound("fire_catch_small", at, .5f); break;
                case FireBurst.Fizzle: Smoke(at, 6, 1, .07f); Sound("fire_spark_fizzle", at, .5f); break;
                case FireBurst.Hiss: case FireBurst.Steam: Smoke(at, 4 + (int)(size * 10), 1, .1f + size * .4f); if (kind == FireBurst.Hiss) Sound("fire_hiss", at, .45f); break;
                case FireBurst.Out: Smoke(at, 10, .3f, .25f); Sound("fire_sizzle_big", at, .5f); break;
                case FireBurst.Feed: Sparks(at, 30); Sound("fire_feed", at, .5f); break;
                case FireBurst.Eat:
                    // A golden one (the best roast) gets a little warm shimmer; a burnt one a puff of soot.
                    if (size >= .35f && size < .65f) { Sparks(at, 10); }
                    else if (size >= 1f) Smoke(at, 3, 0, .05f);
                    break;
            }
        }
    }
}
