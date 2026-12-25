using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace StarlightCabaret
{
    // Coins on the grounds (2.17). The server lays one coin at a time somewhere one walks to, every five to ten
    // minutes (Server/src/quest.rs, coin_step), and whoever walks over it first has it: a coin is a token for the
    // stall. Nothing is pressed; the server decides who took it.
    //
    // This draws the coin with the game's own gold coin (the one a surplus money bag spills, kept by the
    // AssetManager in every level), standing on its edge over the ground, turning and bobbing in a soft glow so
    // it can be found in the snow. When the server says it was taken it goes with a glint and the game's chink.
    // What one has to spend stands in the bottom right corner, in the font and colours of the game's money.
    [DefaultExecutionOrder(15620)]
    internal sealed class MapCoins : MonoBehaviour
    {
        /// Across, in metres: bigger than a real coin, or it would not be seen from a few steps away.
        const float Across = .36f;
        static MapCoins instance;
        GameObject coin; Transform turn, halo; Light glow; Vector3 at; int round = -1, takenRound; bool known, prepared, flash;
        Mesh mesh; Material[] paint; Quaternion edge = Quaternion.identity; Vector3 centre; float scale = 1; string model = "";
        ParticleSystem glints; Light burst; float burstAt = -9; Sound chink; AudioClip ding;
        RectTransform counter; int tokens = -1;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        // For the checks.
        internal static bool Shown => instance && instance.coin && instance.coin.activeSelf;
        internal static Vector3 ShownAt => Shown ? instance.turn.position : Vector3.zero;
        internal static Vector3 ServerAt => instance ? instance.at : Vector3.zero;
        internal static int Round => instance ? instance.round : -1;
        internal static string Model => instance ? instance.model : "";
        internal static string Voice => instance ? (instance.chink != null ? "game: " + (instance.chink.Sounds?.FirstOrDefault()?.name ?? "?") : instance.ding ? "chime" : "none") : "";
        internal static string CounterText => instance && instance.stack ? Coins(instance.stack.Shown) : "";
        internal static bool CounterShown => instance && instance.counter && instance.counter.gameObject.activeInHierarchy;
        internal static RectTransform CounterRect => instance ? instance.counter : null;
        internal static int Glints { get; private set; }
        internal static int Chinks { get; private set; }

        void Awake() { instance = this; Glints = Chinks = 0; }
        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (coin) Destroy(coin); if (counter) Destroy(counter.gameObject); if (glints) Destroy(glints.gameObject);
            foreach (var o in owned) if (o) Destroy(o); owned.Clear();
        }

        // ---- what it is made of
        static IEnumerable<GameObject> Bags()
        {
            var assets = AssetManager.instance; if (!assets) yield break;
            foreach (var bag in new[] { assets.surplusValuableSmall, assets.surplusValuableMedium, assets.surplusValuableBig }) if (bag) yield return bag;
        }
        void Prepare()
        {
            if (prepared) return; prepared = true;
            try
            {
                // The coins a surplus bag spills are drawn by its particle system with a mesh: that coin.
                foreach (var bag in Bags())
                {
                    var spill = bag.GetComponentsInChildren<SurplusValuable>(true).Select(s => s.coinParticles).FirstOrDefault(p => p);
                    var drawn = spill ? spill.GetComponent<ParticleSystemRenderer>() : null;
                    if (drawn && drawn.renderMode == ParticleSystemRenderMode.Mesh && drawn.mesh && drawn.sharedMaterial) { mesh = drawn.mesh; paint = drawn.sharedMaterials.Where(m => m).ToArray(); model = bag.name + " / " + mesh.name; break; }
                }
                // Else any coin the game has loaded.
                if (!mesh)
                {
                    var any = Resources.FindObjectsOfTypeAll<MeshFilter>().FirstOrDefault(f => f && f.sharedMesh && f.name.IndexOf("coin", StringComparison.OrdinalIgnoreCase) >= 0 && f.GetComponent<MeshRenderer>());
                    if (any) { mesh = any.sharedMesh; paint = any.GetComponent<MeshRenderer>().sharedMaterials; model = any.name + " / " + mesh.name; }
                }
                if (!mesh)
                {
                    var plain = GameObject.CreatePrimitive(PrimitiveType.Cylinder); mesh = plain.GetComponent<MeshFilter>().sharedMesh; Destroy(plain);
                    var gold = new Material(WardrobeModels.LitShader()) { name = "Map coin gold" }; owned.Add(gold);
                    if (gold.HasProperty("_Color")) gold.SetColor("_Color", new Color(1f, .78f, .25f)); if (gold.HasProperty("_BaseColor")) gold.SetColor("_BaseColor", new Color(1f, .78f, .25f));
                    if (gold.HasProperty("_Metallic")) gold.SetFloat("_Metallic", .8f); if (gold.HasProperty("_Glossiness")) gold.SetFloat("_Glossiness", .6f);
                    paint = new[] { gold }; model = "plain gold disc (no game coin found)";
                }
                // A little light of its own in the material, so that it reads gold in the dark of the grounds too.
                paint = paint.Select(m =>
                {
                    var lit = new Material(m) { name = m.name + " (map coin)" }; owned.Add(lit);
                    if (lit.HasProperty("_EmissionColor")) { lit.EnableKeyword("_EMISSION"); lit.SetColor("_EmissionColor", new Color(1f, .7f, .22f) * .45f); }
                    return lit;
                }).ToArray();
                // Stood on its edge: the thinnest side of the mesh faces along the ground.
                var size = mesh.bounds.size; centre = mesh.bounds.center;
                int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                edge = thin == 1 ? Quaternion.Euler(90, 0, 0) : thin == 0 ? Quaternion.Euler(0, 90, 0) : Quaternion.identity;
                float wide = thin == 0 ? Mathf.Max(size.y, size.z) : thin == 1 ? Mathf.Max(size.x, size.z) : Mathf.Max(size.x, size.y);
                scale = Across / Mathf.Max(wide, 1e-4f);
                chink = Chink();
                if (chink == null) ding = EventFoley.Effect("coin",owned);
                Debug.Log("[Native Cabaret] Map coin drawn as " + model + " (" + size.ToString("F3") + " -> " + Across + " m across), sounds " + Voice);
            }
            catch (Exception e) { Debug.LogWarning("[Native Cabaret] Map coin look unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        // The game's own chink: a token dropping into the cosmetics machine if it is about, else the surplus bag's.
        Sound Chink()
        {
            bool Usable(Sound s) => s != null && s.Sounds != null && s.Sounds.Any(c => c);
            try
            {
                var machine = Resources.FindObjectsOfTypeAll<CosmeticShopMachineAnimator>().FirstOrDefault(m => m);
                if (machine)
                {
                    var token = AccessTools.Field(typeof(CosmeticShopMachineAnimator), "soundTokenImpact")?.GetValue(machine) as Sound;
                    if (Usable(token)) return token;
                }
            }
            catch (Exception) { }
            foreach (var bag in Bags())
            {
                var spill = bag.GetComponentsInChildren<SurplusValuable>(true).FirstOrDefault();
                var sound = spill ? AccessTools.Field(typeof(SurplusValuable), "spawnSound")?.GetValue(spill) as Sound : null;
                if (Usable(sound)) return sound;
            }
            return null;
        }
        // Two bright partials dying away: what is heard if the game has no chink loaded.

        static Texture2D Disc(string name, int n, Func<float, float, Color> colour, List<UnityEngine.Object> owned)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp }; owned.Add(t);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1; t.SetPixel(x, y, colour(dx, dy)); }
            t.Apply(false, false); return t;
        }
        void Build()
        {
            coin = new GameObject("Map coin"); coin.transform.SetParent(transform, false); coin.SetActive(false);
            turn = new GameObject("Turning").transform; turn.SetParent(coin.transform, false);
            var body = new GameObject("Coin"); body.transform.SetParent(turn, false);
            body.transform.localRotation = edge; body.transform.localScale = Vector3.one * scale; body.transform.localPosition = -(edge * (centre * scale));
            body.AddComponent<MeshFilter>().sharedMesh = mesh; var drawn = body.AddComponent<MeshRenderer>(); drawn.sharedMaterials = paint; drawn.shadowCastingMode = ShadowCastingMode.Off;
            glow = turn.gameObject.AddComponent<Light>(); glow.type = LightType.Point; glow.color = new Color(1f, .8f, .38f); glow.range = 3.2f; glow.intensity = 1.6f; glow.shadows = LightShadows.None;
            var spark = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!spark) return;
            // A soft halo behind it, always turned to the one looking.
            var soft = Disc("Map coin halo", 64, (x, y) => { float d = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)); return new Color(1f, .82f, .4f, d * d * .55f); }, owned);
            var haze = new Material(spark) { name = "Map coin halo", mainTexture = soft, renderQueue = 3100 }; owned.Add(haze);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(quad.GetComponent<Collider>()); quad.name = "Halo"; quad.transform.SetParent(coin.transform, false);
            quad.transform.localScale = Vector3.one * Across * 3.2f; var q = quad.GetComponent<MeshRenderer>(); q.sharedMaterial = haze; q.shadowCastingMode = ShadowCastingMode.Off; q.receiveShadows = false; halo = quad.transform;
            // Glints for the moment it is taken.
            var star = Disc("Map coin glint", 16, (x, y) => { float d = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)); float cross = Mathf.Clamp01(1 - Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)) * 6) * (1 - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))); return new Color(1f, .9f, .55f, Mathf.Clamp01(d * d * d + cross)); }, owned);
            var go = new GameObject("Map coin glints"); go.transform.SetParent(transform, false);
            glints = go.AddComponent<ParticleSystem>(); glints.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = glints.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 200; main.startSpeed = 0; main.gravityModifier = -.05f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f); main.startSize = new ParticleSystem.MinMaxCurve(.05f, .14f); main.startColor = new Color(1f, .88f, .5f, 1f);
            var emission = glints.emission; emission.enabled = false; var shape = glints.shape; shape.enabled = false;
            var fade = glints.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, .75f, .3f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .4f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var slow = glints.limitVelocityOverLifetime; slow.enabled = true; slow.drag = 2.4f; slow.limit = 30f;
            var sparkPaint = new Material(spark) { name = "Map coin glint", mainTexture = star }; owned.Add(sparkPaint);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkPaint; r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off;
            glints.Play();
            burst = new GameObject("Map coin flash").AddComponent<Light>(); burst.transform.SetParent(transform, false); burst.type = LightType.Point; burst.color = new Color(1f, .85f, .45f); burst.range = 4.5f; burst.intensity = 0; burst.shadows = LightShadows.None;
        }

        // ---- the moment it is taken
        void Taken(Vector3 where, bool mine)
        {
            var middle = where + Vector3.up * .3f;
            if (glints)
            {
                Glints++;
                for (int i = 0; i < 26; i++)
                {
                    var way = UnityEngine.Random.onUnitSphere; way.y = Mathf.Abs(way.y) * .8f + .2f;
                    glints.Emit(new ParticleSystem.EmitParams { position = middle + way * UnityEngine.Random.Range(.02f, .12f), velocity = way * UnityEngine.Random.Range(.8f, 2.2f), startSize = UnityEngine.Random.Range(.05f, .13f), startLifetime = UnityEngine.Random.Range(.35f, .8f) }, 1);
                }
            }
            if (burst) { burst.transform.position = middle; burstAt = Time.time; }
            Chinks++;
            if (chink != null) chink.Play(mine && PlayerController.instance ? PlayerController.instance.transform.position + Vector3.up : middle);
            else if (ding)
            {
                var voice = new GameObject("Map coin chime").AddMapSound(); voice.transform.SetParent(transform, true); voice.transform.position = middle;
                voice.clip = ding; voice.spatialBlend = mine ? .3f : 1; voice.minDistance = 2; voice.maxDistance = 25; voice.rolloffMode = AudioRolloffMode.Linear; voice.volume = .7f;
                voice.Play(); Destroy(voice.gameObject, ding.length + .2f);
            }
            if (mine) NoticeCards.Show(NoticeIcon.Coin, L.T("Монета! +1 в кошелёк"), sound: NoticeSound.None);
        }

        // ---- (2.34) coins by the host's hand (the world's host_coins.rs, quest.coin_gifts): a word to whoever got them
        readonly HashSet<ulong> hostCoinsSeen = new HashSet<ulong>();
        internal static string LastHostCoins; internal static float LastHostCoinsAt = -100;
        void HostCoinNotices(JObject quest)
        {
            if (!(quest?["coin_gifts"] is JArray notes)) return;
            ulong tick = NativeCabaretClient.FestiveTick; int me = CabaretNetwork.Actor;
            foreach (var note in notes)
            {
                ulong id = (ulong?)note["id"] ?? 0; if (!hostCoinsSeen.Add(id)) continue;
                // A note seen late (the hall just loaded) is not news any more.
                if (tick > ((ulong?)note["tick"] ?? 0) + (ulong)(NativeCabaretClient.TickHz * 3)) continue;
                if ((int?)note["by"] == me || !(note["given"] is JArray given)) continue;
                var mine = given.FirstOrDefault(g => g is JArray pair && pair.Count == 2 && (int)pair[0] == me);
                if (mine == null) continue;
                int moved = (int)mine[1];
                string text = moved > 0 ? L.T("Ведущий подарил вам ") + Coins(moved) : L.T("Ведущий забрал у вас ") + Coins(-moved);
                LastHostCoins = text; LastHostCoinsAt = Time.unscaledTime;
                Debug.Log("[Native Cabaret] HOST COINS notice: " + moved + " (note " + id + ")");
                NoticeCards.Show(NoticeIcon.Coin, moved > 0 ? L.T("Ведущий подарил вам ") : L.T("Ведущий забрал у вас "), Coins(Mathf.Abs(moved)));
            }
            if (hostCoinsSeen.Count > 256) hostCoinsSeen.Clear();
        }

        // ---- what one has, as the game shows its money
        internal static string Count(int n) => Coins(n);
        static string Coins(int n)
        {
            int a = Math.Abs(n) % 100, b = a % 10;
            return n + " " + (a >= 11 && a <= 14 ? L.T("монет") : b == 1 ? L.T("монета") : b >= 2 && b <= 4 ? L.T("монеты") : L.T("монет"));
        }
        // The coins one has are a stack of the game's own tokens: the column the shop shows for the cosmetic boxes found
        // (CosmeticTokenUI), copied with its token prefab and sounds and driven by CoinStackUI, one token a coin, each
        // jumping in, gleaming and shaking as the game's do.
        void BuildCounter()
        {
            var stock = CosmeticTokenUI.instance; if (!stock || !stock.transform.parent || !stock.tokenPrefab) return;
            var go = Instantiate(stock.gameObject, stock.transform.parent, false); go.name = "Map coin stack";
            foreach (var t in go.GetComponentsInChildren<CosmeticTokenUIElement>(true)) DestroyImmediate(t.gameObject);
            var copied = go.GetComponent<CosmeticTokenUI>();
            var stack = go.AddComponent<CoinStackUI>();
            foreach (var f in typeof(SemiUI).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                if (!f.IsLiteral && !f.IsInitOnly) f.SetValue(stack, f.GetValue(copied));
            // The game's stack has started: its hide offset already carries its place. Undo that, so this one's start adds it once.
            stack.hidePosition = stock.hidePosition - stock.showPosition; stack.showPosition = stock.showPosition;
            stack.tokenPrefab = stock.tokenPrefab; stack.soundAdd = stock.soundAdd; stack.soundRemove = stock.soundRemove;
            DestroyImmediate(copied);
            counter = (RectTransform)go.transform; this.stack = stack;
            Debug.Log("[Native Cabaret] Coin stack: the game's token stack copied under " + stock.transform.parent.name);
        }
        CoinStackUI stack;
        void Counter(bool on)
        {
            if (on && !counter) BuildCounter();
            if (!counter) return;
            if (counter.gameObject.activeSelf != on) counter.gameObject.SetActive(on);
            if (!on) { tokens = -1; return; }
            int now = NativeCabaretClient.Tokens;
            if (now != tokens) { tokens = now; stack.Want = now; }
        }

        void Update()
        {
            var quest = NativeCabaretClient.Active && CabaretLevel.Selected ? NativeCabaretClient.Quest : null;
            HostCoinNotices(quest);Titles.Notices();
            // A server that lays no coins says nothing of them.
            bool laid = quest != null && quest["coin_taken"] is JObject;
            Counter(laid);
            if (!laid) { if (coin) coin.SetActive(false); known = false; round = -1; return; }
            Prepare(); if (!coin && mesh) Build(); if (!coin) return;
            var taken = (JObject)quest["coin_taken"]; int takenNow = (int?)taken["round"] ?? 0, who = (int?)taken["actor"] ?? 0;
            if (!known) { known = true; takenRound = takenNow; }
            else if (takenNow != takenRound) { takenRound = takenNow; if (round == takenNow) Taken(at, who == CabaretNetwork.Actor); }
            if (quest["coin"] is JObject lying && lying["at"] is JArray a && a.Count == 3)
            {
                round = (int?)lying["round"] ?? 0; at = new Vector3((float)a[0], (float)a[1], (float)a[2]);
                if (!coin.activeSelf) coin.SetActive(true);
            }
            else if (coin.activeSelf) coin.SetActive(false);
            if (burst) burst.intensity = Mathf.Max(0, 3.2f * (1 - (Time.time - burstAt) / .45f));
            if (!coin.activeSelf) return;
            float now = Time.time;
            coin.transform.position = at;
            turn.localPosition = Vector3.up * (.28f + .05f * Mathf.Sin(now * 2.2f));
            turn.localRotation = Quaternion.Euler(0, now * 110f, 0);
            glow.intensity = 1.4f + .45f * Mathf.Sin(now * 3.1f);
            var eye = Camera.main;
            if (halo && eye) { halo.position = turn.position; halo.rotation = Quaternion.LookRotation(halo.position - eye.transform.position, Vector3.up); halo.localScale = Vector3.one * Across * (3f + .25f * Mathf.Sin(now * 3.1f)); }
        }
    }
    // The game's token stack (CosmeticTokenUI) with a token for every coin one has instead of the boxes found: the
    // same build-up, overlap with the camera's tilt, gleam every ten seconds and sounds, from the game's own prefab.
    internal sealed class CoinStackUI : SemiUI
    {
        const int Most = 65;
        internal GameObject tokenPrefab; internal Sound soundAdd, soundRemove;
        internal int Want;
        readonly List<CosmeticTokenUIElement> tokens = new List<CosmeticTokenUIElement>();
        internal int Shown => tokens.Count;
        float sheenTimer; int rarity = -1;
        static readonly System.Reflection.FieldInfo Index = AccessTools.Field(typeof(CosmeticTokenUIElement), "index"), Rarity = AccessTools.Field(typeof(CosmeticTokenUIElement), "rarity"), Random = AccessTools.Field(typeof(CosmeticTokenUIElement), "positionMultRandom"), Kick = AccessTools.Field(typeof(SpringFloat), "springVelocity");
        protected override void Update()
        {
            base.Update(); Show();
            if (Want != tokens.Count) Build();
            Sheen(); Overlap();
        }
        // The game's tokens come in the colours of the boxes' rarities; a coin takes the most golden of them.
        int Golden(CosmeticTokenUIElement t)
        {
            if (rarity >= 0) return rarity;
            int best = 0; float most = float.MinValue;
            for (int i = 0; i < t.rarityColors.Length; i++) { var c = t.rarityColors[i]; float gold = c.r + c.g - 2 * c.b; if (gold > most) { most = gold; best = i; } }
            return rarity = best;
        }
        void Build()
        {
            bool added = false;
            while (tokens.Count < Want && tokens.Count < Most)
            {
                var previous = tokens.Count > 0 ? tokens[tokens.Count - 1] : null;
                var t = Instantiate(tokenPrefab, transform).GetComponent<CosmeticTokenUIElement>();
                Index.SetValue(t, tokens.Count); Rarity.SetValue(t, Enum.ToObject(Rarity.FieldType, Golden(t)));
                t.Setup(previous); t.JumpSet(20f); t.SheenSet(.1f);
                tokens.Add(t); if (previous) previous.JumpSet(10f); added = true;
            }
            if (added)
            {
                soundAdd?.Play(transform.position);
                foreach (var t in tokens) if (t) { t.shakeAnimationX.Set(1f, 1f); t.shakeAnimationY.Set(1f, 1f); t.shakeAnimationRotation.Set(5f, 1f); }
            }
            while (tokens.Count > Want)
            {
                var last = tokens[tokens.Count - 1]; tokens.RemoveAt(tokens.Count - 1); if (last) Destroy(last.gameObject);
                soundRemove?.Play(transform.position);
                for (int k = 1; k <= 3; k++) { int i = tokens.Count - k; if (i >= 0 && tokens[i]) { tokens[i].JumpSet(20f / k); Kick.SetValue(tokens[i].positionSpring, UnityEngine.Random.Range(-20f, 20f)); } }
                foreach (var t in tokens) if (t) { t.shakeAnimationX.Set(1f, 1f); t.shakeAnimationY.Set(1f, 1f); t.shakeAnimationRotation.Set(5f, 1f); }
            }
        }
        void Sheen()
        {
            if (sheenTimer > 0) { sheenTimer -= Time.deltaTime; return; }
            sheenTimer = 10f; int n = tokens.Count;
            foreach (var t in tokens) if (t) { t.SheenSet(.1f + n * .05f); n--; }
        }
        void Overlap()
        {
            float tilt = CameraTilt.Instance ? -CameraTilt.Instance.tiltZresult * .5f : 0;
            float step = Mathf.Min(.1f, 2f / Mathf.Max(1, Mathf.Min(tokens.Count, Most))), at = step;
            foreach (var t in tokens) if (t) { t.positionTransformTargetNext.localPosition = new Vector2(tilt * at, 0); at += step + (float)Random.GetValue(t); }
        }
    }
}
