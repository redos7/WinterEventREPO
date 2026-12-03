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
        RectTransform counter; TextMeshProUGUI amount; Image icon; Color amountColour = Color.white; int tokens = -1; float pulse;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        // For the checks.
        internal static bool Shown => instance && instance.coin && instance.coin.activeSelf;
        internal static Vector3 ShownAt => Shown ? instance.turn.position : Vector3.zero;
        internal static Vector3 ServerAt => instance ? instance.at : Vector3.zero;
        internal static int Round => instance ? instance.round : -1;
        internal static string Model => instance ? instance.model : "";
        internal static string Voice => instance ? (instance.chink != null ? "game: " + (instance.chink.Sounds?.FirstOrDefault()?.name ?? "?") : instance.ding ? "chime" : "none") : "";
        internal static string CounterText => instance && instance.amount ? instance.amount.text : "";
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
                if (chink == null) ding = Ding();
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
        AudioClip Ding()
        {
            const int rate = 44100; var data = new float[(int)(rate * .55f)];
            for (int i = 0; i < data.Length; i++) { float t = i / (float)rate; data[i] = (Mathf.Sin(2 * Mathf.PI * 1568f * t) * .55f + Mathf.Sin(2 * Mathf.PI * 2349f * t) * .35f) * Mathf.Exp(-t * 7f) * .5f; }
            var clip = AudioClip.Create("Map coin chime", data.Length, 1, rate, false); clip.SetData(data, 0); owned.Add(clip); return clip;
        }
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
                var voice = new GameObject("Map coin chime").AddComponent<AudioSource>(); voice.transform.SetParent(transform, true); voice.transform.position = middle;
                voice.clip = ding; voice.spatialBlend = mine ? .3f : 1; voice.minDistance = 2; voice.maxDistance = 25; voice.rolloffMode = AudioRolloffMode.Linear; voice.volume = .7f;
                var mixed = PlayerAvatar.instance ? PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true) : null; if (mixed) voice.outputAudioMixerGroup = mixed.outputAudioMixerGroup;
                voice.Play(); Destroy(voice.gameObject, ding.length + .2f);
            }
            if (mine) SemiFunc.UIFocusText("Монета! +1 в кошелёк", Color.white, new Color(1f, .85f, .3f), 3f);
        }

        // ---- what one has, bottom right, as the game shows its money
        internal static string Count(int n) => Coins(n);
        static string Coins(int n)
        {
            int a = Math.Abs(n) % 100, b = a % 10;
            return n + " " + (a >= 11 && a <= 14 ? "монет" : b == 1 ? "монета" : b >= 2 && b <= 4 ? "монеты" : "монет");
        }
        void BuildCounter()
        {
            var money = CurrencyUI.instance; TextMeshProUGUI like = money ? AccessTools.Field(typeof(CurrencyUI), "Text")?.GetValue(money) as TextMeshProUGUI : null;
            if (!like) like = HaulUI.instance ? AccessTools.Field(typeof(HaulUI), "Text")?.GetValue(HaulUI.instance) as TextMeshProUGUI : null;
            if (!like || !like.canvas) return;
            var canvas = like.canvas.rootCanvas;
            var go = new GameObject("Map coin counter", typeof(RectTransform)); go.transform.SetParent(canvas.transform, false); go.layer = like.gameObject.layer;
            counter = (RectTransform)go.transform; counter.anchorMin = counter.anchorMax = counter.pivot = new Vector2(1, 0);
            float h = like.fontSize * 1.25f; counter.sizeDelta = new Vector2(h * 7, h); counter.anchoredPosition = new Vector2(-h * .55f, h * .45f);
            var text = new GameObject("Amount", typeof(RectTransform)); text.transform.SetParent(counter, false); text.layer = go.layer;
            amount = text.AddComponent<TextMeshProUGUI>(); amount.font = like.font; amount.fontSharedMaterial = like.fontSharedMaterial; amount.fontSize = like.fontSize; amount.fontStyle = like.fontStyle;
            amount.color = amountColour = like.color; amount.alignment = TextAlignmentOptions.BottomRight; amount.textWrappingMode = TextWrappingModes.NoWrap; amount.raycastTarget = false; amount.richText = true;
            var t = (RectTransform)text.transform; t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.offsetMin = Vector2.zero; t.offsetMax = new Vector2(0, 0);
            // A coin before the number, of the colours of the coin itself.
            var tex = Disc("Map coin icon", 48, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y); if (d > 1) return Color.clear;
                float edgeAlpha = Mathf.Clamp01((1 - d) * 24);
                var c = d > .78f ? new Color(.78f, .52f, .12f) : new Color(1f, .8f, .28f) * (1.05f - .25f * (y + 1) * .5f);
                if (d < .78f && d > .62f) c *= .86f;
                if ((x + .3f) * (x + .3f) + (y - .35f) * (y - .35f) < .05f) c = Color.Lerp(c, Color.white, .55f);
                c.a = edgeAlpha; return c;
            }, owned);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 48, 48), new Vector2(.5f, .5f)); owned.Add(sprite);
            var pic = new GameObject("Coin", typeof(RectTransform)); pic.transform.SetParent(counter, false); pic.layer = go.layer;
            icon = pic.AddComponent<Image>(); icon.sprite = sprite; icon.raycastTarget = false; icon.preserveAspect = true;
            var p = (RectTransform)pic.transform; p.anchorMin = p.anchorMax = p.pivot = new Vector2(1, 0); p.sizeDelta = new Vector2(h * .8f, h * .8f);
            Debug.Log("[Native Cabaret] Coin counter in the game's money style: " + (like.font ? like.font.name : "?") + " " + like.fontSize.ToString("F0") + " in " + canvas.name);
        }
        void Counter(bool on)
        {
            if (on && !counter) BuildCounter();
            if (!counter) return;
            if (counter.gameObject.activeSelf != on) counter.gameObject.SetActive(on);
            if (!on) { tokens = -1; return; }
            int now = NativeCabaretClient.Tokens;
            if (tokens >= 0 && now > tokens) pulse = 1;
            if (now != tokens) { tokens = now; amount.text = Coins(now); amount.ForceMeshUpdate(); }
            // The coin sits just left of the words, however wide they are.
            var icon = (RectTransform)this.icon.transform; float h = counter.sizeDelta.y;
            icon.anchoredPosition = new Vector2(-amount.preferredWidth - h * .25f, h * .08f);
            pulse = Mathf.Max(0, pulse - Time.unscaledDeltaTime * 1.6f);
            float k = Mathf.Sin(pulse * Mathf.PI) * .35f;
            counter.localScale = Vector3.one * (1 + k);
            amount.color = Color.Lerp(amountColour, new Color(1f, .92f, .55f), pulse);
        }

        void Update()
        {
            var quest = NativeCabaretClient.Active && CabaretLevel.Selected ? NativeCabaretClient.Quest : null;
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
}
