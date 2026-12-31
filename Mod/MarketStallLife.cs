using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // Grounds owns the cabin. All lighting, signs and sale effects follow its visibility.
    internal sealed class MarketStallLife : MonoBehaviour
    {
        internal static string Title => L.T("ЗИМНЯЯ ЛАВКА");
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Light lantern, inside, canopy; Transform flame; Vector3 flameScale; float seed;
        // 2.25 pass 4 (stall-e): the stall's real lamps live under one holder, switched off past FadeTo or off-screen.
        Transform lamps; MeshRenderer bodyDraw; float nextCull, lampFade = 1; bool warm;
        internal const float FadeFrom = 30f, FadeTo = 35f;
        TextMeshPro menu; int boardKinds = -1; float nextBoardCheck;
        readonly int[] boardPrices = new int[FestiveShop.Names.Length];
        // 2.25: garland bulbs with a halo each, the hand bell, and what a sale does.
        Texture2D glint;
        ParticleSystem halos, sparkle; ParticleSystem.Particle[] halo; Color[] haloTint; float nextTwinkle;
        Transform bell; Quaternion bellRest; AudioSource ding; float rungAt = -10, flare, nextSale;
        FestiveShop shop; bool primed; long[] serials; int[] sips; readonly HashSet<int> onCounter = new HashSet<int>(), seenNow = new HashSet<int>();
        static AudioClip bellClip; StallDressing dressing;
        internal static int Built { get; private set; }

        void Start()
        {
            shop = GetComponentInParent<FestiveShop>(); shop?.MountDisplay(transform);
            HallStaging.Run(Build(), "market stall", e => Debug.LogWarning("[Starlight Cabaret] Stall dressing unavailable: " + e.GetType().Name + " " + e.Message));
        }
        void Finished()
        {
            Built++; Debug.Log("[Starlight Cabaret] Stall dressed: flame " + (flame || GetComponentInChildren<FireMesh>(true)) + ", lantern " + (lantern != null) + ", steam " + (transform.Find("Samovar steam") != null) + ", lettering " + GetComponentsInChildren<TextMeshPro>().Length + ", bulbs " + (halo?.Length ?? 0) + ", bell " + (bell != null));
        }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        System.Collections.IEnumerator Build()
        {
            var source = new StaticGltf("Grounds.MarketStall.glb"); seed = UnityEngine.Random.value * 10;
            var glass = Part(source, "stall_glass", "Stall lantern glazing");
            if (glass)
            {
                var m = new Material(WardrobeModels.LitShader()) { name = "Clear lantern glass" }; owned.Add(m);
                var tint = new Color(.74f, .84f, .85f, .10f);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .68f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .68f);
                if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 3);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.One); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent; glass.sharedMaterial = m;
            }
            var candle = Part(source, "stall_flame", "Stall lantern flame");
            if (candle)
            {
                // The UV runs from wick to tip and stays with the flame as it flickers.
                var ramp = new Texture2D(1, 8, TextureFormat.RGBA32, false) { name = "Candle flame gradient", wrapMode = TextureWrapMode.Clamp };
                owned.Add(ramp);
                ramp.SetPixels32(new[] { new Color32(115,64,50,255), new Color32(255,170,58,255), new Color32(255,239,172,255),
                    new Color32(255,232,136,255), new Color32(255,203,84,255), new Color32(255,173,61,255),
                    new Color32(248,140,43,255), new Color32(219,105,37,255) });
                ramp.Apply(false, true);
                var hot = new Material(WardrobeModels.LitShader()) { name = "Stall candle flame" }; owned.Add(hot);
                if (hot.HasProperty("_Color")) hot.SetColor("_Color", Color.black);
                if (hot.HasProperty("_BaseColor")) hot.SetColor("_BaseColor", Color.black);
                hot.SetTexture("_EmissionMap", ramp); hot.SetColor("_EmissionColor", Color.white * 1.15f);
                hot.EnableKeyword("_EMISSION"); hot.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                candle.sharedMaterial = hot; flame = candle.transform; flameScale = flame.localScale;
                // The card shader takes metres, independent of the holder's scale.
                if (FireFx.Supported)
                {
                    var foot = candle.bounds.center - Vector3.up * candle.bounds.extents.y * .8f;
                    new FireFx.Candles(candle.transform.parent, new[] { foot }, Array.Empty<Light>());
                    candle.forceRenderingOff = true;
                    flame = null;
                }
            }
            yield return null;
            glint = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Stall starlight", wrapMode = TextureWrapMode.Clamp };
            owned.Add(glint);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float u = Mathf.Abs(x - 15.5f) / 16, v = Mathf.Abs(y - 15.5f) / 16;
                float ray = Mathf.Clamp01(1.35f - u - v - 12 * u * v);
                glint.SetPixel(x, y, new Color(1, 1, 1, ray * ray));
            }
            glint.Apply(true, true);
            yield return null;
            Garland(source); Bell(source);
            yield return null;
            // The lantern lights the counter and whoever stands at it; a weaker glow inside shows the dresser.
            var light = KitNodes.At(source, "lantern_light") ?? new Vector3(0, 1.75f, -1.9f);
            lamps = Child("Stall lamps", Vector3.zero).transform; bodyDraw = GetComponent<MeshRenderer>(); warm = StallLamps.Warm;
            lantern = Lamp("Stall lantern light", light, new Color(1f, .70f, .40f), 1.25f, 5.4f);
            InsideLamps();
            var steam = KitNodes.At(source, "samovar_steam"); if (steam.HasValue) Steam(steam.Value);
            yield return null;
            // (2.25) The sign is an iced gingerbread plaque and the menu a chalk slate, laid on the stall's own boards.
            FestiveLettering.UseEstate(transform);
            yield return null;
            menu = StallJoinery.Build(transform, source);
            yield return null;
            if (menu)
            {
                menu.alignment = TextAlignmentOptions.Left;
                menu.lineSpacing = -9f;
                menu.margin = new Vector4(.006f, 0, .006f, 0);
                // Replace stock and price changes immediately. A chalk wipe leaves old digits over new ones.
                var hand = menu.GetComponent<FestiveLettering.LetteringHand>();
                if (hand) hand.Chalk = false;
                // A little extra chalk contrast in the shadow of the awning. Keep other slates unchanged.
                var chalk = new Material(menu.fontSharedMaterial) { name = "Market chalk" };
                owned.Add(chalk);
                chalk.SetColor("_FaceColor", new Color(1.32f, 1.32f, 1.32f));
                menu.fontSharedMaterial = chalk;
            }
            UpdateBoard();
            // 2.25 pass 2: the light inside baked on the body (its emission), and the generated goods and what they do.
            Glow(source);
            dressing = gameObject.AddComponent<StallDressing>();
            HallStaging.Run(dressing.Setup(glint), "stall goods", e => { Debug.LogWarning("[Starlight Cabaret] Stall goods unavailable: " + e.GetType().Name + " " + e.Message); });
            yield return null;
            // The venue can be hidden between Grounds.Awake and this Start. Create
            // TMP's fallback submeshes before synchronizing the new renderers once.
            var body = GetComponent<MeshRenderer>();
            if (body && !body.enabled)
            {
                foreach (var text in GetComponentsInChildren<TextMeshPro>()) text.ForceMeshUpdate();
                foreach (var draw in GetComponentsInChildren<Renderer>()) draw.enabled = false;
                foreach (var lamp in GetComponentsInChildren<Light>()) lamp.enabled = false;
            }
            Finished();
        }

        // The body's emission is the light of its own lamps, baked (Authoring/stall225/build_stall.py glow_bake), not the plain
        // night fill: inside lit warm, the walls outside a little moonlit.
        void Glow(StaticGltf source)
        {
            var body = GetComponent<MeshRenderer>(); var doc = source.Document;
            var index = doc["materials"]?[(int?)doc["meshes"]?[0]?["primitives"]?[0]?["material"] ?? 0]?["emissiveTexture"]?["index"];
            if (!body || index == null) return;
            var image = doc["images"][(int)doc["textures"][(int)index]["source"]];
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Stall glow", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; owned.Add(map);
            if (!WorkerTexture.Load(map, source, image, "stallglow", true))
            {
                if (!HallPictures.Load(map, source.ImageBytes(image), false)) return;
                map.Compress(true); map.Apply(true, true);
            }
            var paint = body.sharedMaterial; if (!paint || !paint.HasProperty("_EmissionColor")) return;
            paint.SetTexture("_EmissionMap", map); paint.SetColor("_EmissionColor", Color.white * GlowLevel); paint.EnableKeyword("_EMISSION");
            paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        internal const float GlowLevel = 1.3f;   // pass 3: was 1 (with the rebaked, stronger glow)

        MeshRenderer Part(StaticGltf source, string node, string name)
        {
            var at = KitNodes.At(source, node);
            if (!at.HasValue) return null;
            var mesh = KitNodes.Mesh(source, node);
            if (!mesh) return null;
            owned.Add(mesh);
            var go = Child(name, at.Value); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var draw = go.AddComponent<MeshRenderer>(); draw.shadowCastingMode = ShadowCastingMode.Off; draw.receiveShadows = false;
            return draw;
        }

        // Refresh on a price, stock or host change, even if the catalogue length stayed the same.
        void UpdateBoard()
        {
            nextBoardCheck = Time.unscaledTime + .5f;
            if (!menu) return;
            int count = FestiveShop.DisplayKinds;
            bool changed = count != boardKinds;
            for (int k = 0; k < count; k++)
            {
                bool unavailable = FestiveShop.Disabled(k) || (shop && shop.StockLeft(k) == 0);
                int price = unavailable ? -1 : FestiveShop.Price(k);
                if (boardPrices[k] != price) changed = true;
                boardPrices[k] = price;
            }
            // The newer goods have a page of their own; the board changes over by itself.
            int newer = 17; foreach (var g in Goods.OnSale) newer = newer * 31 + g.Kind * 7 + Goods.Price(g.Kind); if (newer != boardGoods) changed = true;
            if (!changed) return;
            boardKinds = count; boardGoods = newer;
            var text = new StringBuilder();
            void Heading(string title) => text.Append("<color=#FFD17C><b>").Append(title).Append(L.T("<pos=79%>МОН.</b></color>"));
            void Row(string name, int price)
            {
                text.Append('\n').Append(name);
                if (price < 0) text.Append(L.T("<pos=83%><color=#FFB6A3>нет</color>"));
                else text.Append("<pos=88%><color=#FFDF98><b>").Append(price).Append("</b></color>");
            }
            Heading(L.T("НАПИТКИ"));
            foreach (string name in CabaretDrinks.Russian) Row(name, FestiveShop.DrinkPrice);
            if (count > 0)
            {
                text.Append('\n');
                Heading(L.T("С СОБОЙ"));
                for (int k = 0; k < count; k++) Row(FestiveShop.Names[k], boardPrices[k]);
            }
            boardPages[0] = text.ToString(); text.Clear();
            // (By the stall's own departments, else twenty lines would stand under one heading: treats and what is for the evening, then the fireworks.)
            void Part(string title, int department)
            {
                var its = Goods.OnSale.Where(g => CabaretStallMenu.DepartmentOf(g.Kind) == department).ToList(); if (its.Count == 0) return;
                if (text.Length > 0) text.Append('\n'); Heading(title); foreach (var g in its) Row(g.Name, Goods.Price(g.Kind));
            }
            Part(L.T("УГОЩЕНИЯ"), 0); Part(L.T("Для вечера").ToUpperInvariant(), 1); boardPages[1] = text.ToString(); text.Clear();
            Part(L.T("Фейерверки").ToUpperInvariant(), 2); boardPages[2] = text.ToString(); if (boardPages[boardPage].Length == 0) boardPage = 0;
            menu.text = boardPages[boardPage];
        }
        readonly string[] boardPages = { "", "", "" }; int boardPage, boardGoods; float boardTurn;
        /// Every ten seconds the next page: the chalk fades out and in.
        void TurnBoard()
        {
            if (!menu || boardPages[1].Length == 0 && boardPages[2].Length == 0) { if (menu) menu.alpha = 1; return; }
            const float Each = 10, Fade = .55f; boardTurn += Time.deltaTime;
            if (boardTurn >= Each) { boardTurn = 0; do boardPage = (boardPage + 1) % boardPages.Length; while (boardPages[boardPage].Length == 0); menu.text = boardPages[boardPage]; }
            menu.alpha = Mathf.SmoothStep(0, 1, Mathf.Min(boardTurn, Each - boardTurn) / Fade);
        }

        GameObject Child(string name, Vector3 at) { var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = at; return go; }
        Light Lamp(string name, Vector3 at, Color colour, float level, float range)
        {
            var go = Child(name, at); if (lamps) go.transform.SetParent(lamps, true);
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = colour; l.intensity = level; l.range = range; l.shadows = LightShadows.None;
            StallLamps.Tame(l); return l;
        }

        // 2.25 pass 4: two soft warm fixtures instead of the one glow at the hut's front: a lamp under the ridge washes the
        // shelves, walls and ceiling; one under the canopy lights the counter top, whoever stands at it and the snow before it.
        // With "Stall warm lamps" off (weak PCs) the stall has pass 3's one inside light; the switch is read live.
        void InsideLamps()
        {
            if (inside) Destroy(inside.gameObject); if (canopy) Destroy(canopy.gameObject); canopy = null;
            if (warm)
            {
                inside = Lamp(StallLamps.Ridge, StallLamps.RidgeAt, StallLamps.Warm2800, StallLamps.RidgeLevel, StallLamps.RidgeRange);
                canopy = Lamp(StallLamps.Canopy, StallLamps.CanopyAt, StallLamps.Warm2800, StallLamps.CanopyLevel, StallLamps.CanopyRange);
            }
            else inside = Lamp("Stall inside light", new Vector3(0, 1.95f, -.55f), new Color(1f, .74f, .46f), 1.8f, 4.4f);   // pass 3: was 1.15 / 3.6 m, at z -.2
            bool shown = !bodyDraw || bodyDraw.enabled; inside.enabled = shown; if (canopy) canopy.enabled = shown;
        }

        // 2.25 pass 4: the lamps are lit only while somebody could see what they light: the camera within FadeTo of the hut
        // (they fade out from FadeFrom; the baked glow carries the stall from further away) and the lit space on screen.
        void Cull()
        {
            nextCull = Time.unscaledTime + .2f;
            if (!lamps) return;
            if (StallLamps.Warm != warm) { warm = StallLamps.Warm; InsideLamps(); }
            var cam = Camera.main; bool on = bodyDraw && bodyDraw.enabled && cam;
            if (on)
            {
                var centre = transform.TransformPoint(StallLamps.LitCentre);
                float d = Vector3.Distance(cam.transform.position, centre);
                lampFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeFrom, FadeTo, d));
                on = lampFade > 0 && GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(cam), new Bounds(centre, StallLamps.LitSize * transform.lossyScale.x));
            }
            // SetVisible only visits active children. When the stall was
            // hidden during setup, its culled holder missed the first reveal.
            if (on)
            {
                if (lantern && !lantern.enabled) lantern.enabled = true;
                if (inside && !inside.enabled) inside.enabled = true;
                if (canopy && !canopy.enabled) canopy.enabled = true;
            }
            if (lamps.gameObject.activeSelf != on) lamps.gameObject.SetActive(on);
        }

        // Steam off the samovar's lid: a few soft puffs a second, rising, spreading and fading.
        void Steam(Vector3 at)
        {
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!shader) return;
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Steam puff", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 15.5f, y - 15.5f).sqrMagnitude / 240f); dot.SetPixel(x, y, new Color(1, 1, 1, d * d * d)); }
            dot.Apply(false, true);
            var go = Child("Samovar steam", at); go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var puffs = go.AddComponent<ParticleSystem>(); puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = puffs.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 40; main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.55f); main.startSpeed = new ParticleSystem.MinMaxCurve(.24f, .34f); main.startSize = new ParticleSystem.MinMaxCurve(.064f, .098f);
            main.startColor = new Color(.98f, .95f, .89f, .33f); main.gravityModifier = -.02f;
            var emission = puffs.emission; emission.rateOverTime = 11f;
            var shape = puffs.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 6f; shape.radius = .009f;
            var grow = puffs.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 3.2f));
            var fade = puffs.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(.6f, .5f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var drift = puffs.noise; drift.enabled = true; drift.strength = .064f; drift.frequency = .6f; drift.scrollSpeed = .3f;
            var paint = new Material(shader) { name = "Steam puff", mainTexture = dot }; owned.Add(paint);
            var drawn = go.GetComponent<ParticleSystemRenderer>(); drawn.sharedMaterial = paint; drawn.renderMode = ParticleSystemRenderMode.Billboard; drawn.shadowCastingMode = ShadowCastingMode.Off; drawn.receiveShadows = false;
            puffs.Play();
        }

        // The garland (2.25 model): warm bulbs, and a soft halo per bulb that breathes on its own, in the estate's
        // filament colours (FestiveLights). One particle system that never simulates: positions are set once.
        void Garland(StaticGltf source)
        {
            var bulbs = Part(source, "stall_bulbs", "Stall garland bulbs");
            if (!bulbs) return;
            var hot = new Material(WardrobeModels.LitShader()) { name = "Stall garland filament" }; owned.Add(hot);
            if (hot.HasProperty("_Color")) hot.SetColor("_Color", new Color(.2f, .15f, .1f));
            if (hot.HasProperty("_BaseColor")) hot.SetColor("_BaseColor", new Color(.2f, .15f, .1f));
            hot.SetColor("_EmissionColor", new Color(1f, .77f, .47f) * 1.6f); hot.EnableKeyword("_EMISSION");
            hot.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; bulbs.sharedMaterial = hot;
            if (!(KitNodes.Extra(source, "stall_bulbs", "bulbs") is Newtonsoft.Json.Linq.JArray at) || at.Count == 0) return;
            var shader = new[] { "Sprites/Default", "Legacy Shaders/Particles/Alpha Blended" }.Select(Shader.Find).FirstOrDefault(sh => sh && sh.isSupported);
            if (!shader) return;
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Stall bulb halo", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(.5f * Mathf.Pow(Mathf.Clamp01(1 - d), 2.3f) + .5f * Mathf.Exp(-(d / .17f) * (d / .17f)))));
            }
            dot.Apply(true, true);
            var go = Child("Stall garland glow", Vector3.zero); halos = go.AddComponent<ParticleSystem>(); halos.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = halos.main; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.maxParticles = at.Count; main.loop = false; main.playOnAwake = false; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = halos.emission; emission.enabled = false; var shape = halos.shape; shape.enabled = false;
            var paint = new Material(shader) { name = "Stall bulb halo", mainTexture = dot, renderQueue = 3100 }; owned.Add(paint);
            var drawn = go.GetComponent<ParticleSystemRenderer>(); drawn.sharedMaterial = paint; drawn.renderMode = ParticleSystemRenderMode.Billboard; drawn.shadowCastingMode = ShadowCastingMode.Off; drawn.receiveShadows = false;
            var palette = new[] { new Color(1f, .77f, .47f), new Color(1f, .95f, .80f), new Color(1f, .51f, .59f), new Color(1f, .64f, .29f) };
            halo = new ParticleSystem.Particle[at.Count]; haloTint = new Color[at.Count];
            for (int i = 0; i < at.Count; i++)
            {
                haloTint[i] = palette[(i * 7 + i / 3) % palette.Length];
                halo[i] = new ParticleSystem.Particle { position = new Vector3((float)at[i][0], (float)at[i][1], (float)at[i][2]), startSize = .26f, remainingLifetime = 1e6f, startLifetime = 1e6f, startColor = haloTint[i] };
            }
            halos.SetParticles(halo, halo.Length); halos.Pause();
        }
        void Twinkle(float t)
        {
            nextTwinkle = Time.unscaledTime + .06f;
            for (int i = 0; i < halo.Length; i++)
            {
                float w = .50f + .24f * Mathf.Sin(t * (.9f + .13f * (i % 5)) + i * 2.4f + seed) + .12f * Mathf.PerlinNoise(t * 1.7f, i * .73f + seed)
                    + .35f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 1.1f - i * .42f)), 8);   // 2.25 pass 2: a slow chase runs along the garland
                var c = haloTint[i]; c.a = Mathf.Clamp01(w * (.75f + .5f * flare)); halo[i].startColor = c; halo[i].startSize = .24f + .05f * w;
            }
            halos.SetParticles(halo, halo.Length);
        }
        // The hand bell on the counter: it rings (a recorded brass ping) and swings when anybody
        // buys anything here, the lantern brightens a moment and a few gold sparks jump off the bell.
        void Bell(StaticGltf source)
        {
            var b = Part(source, "stall_bell", "Stall hand bell");
            if (!b) return;
            var brass = new Material(WardrobeModels.LitShader()) { name = "Stall bell brass" }; owned.Add(brass);
            var tone = new Color(.80f, .60f, .27f);
            if (brass.HasProperty("_Color")) brass.SetColor("_Color", tone); if (brass.HasProperty("_BaseColor")) brass.SetColor("_BaseColor", tone);
            if (brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic", .9f);
            if (brass.HasProperty("_Glossiness")) brass.SetFloat("_Glossiness", .68f); if (brass.HasProperty("_Smoothness")) brass.SetFloat("_Smoothness", .68f);
            b.sharedMaterial = brass; b.shadowCastingMode = ShadowCastingMode.On; bell = b.transform; bellRest = bell.localRotation;
            if (!bellClip) bellClip = EventFoley.Effect("handbell");
            ding = b.gameObject.AddMapSound(); ding.playOnAwake = false; ding.clip = bellClip; FestiveItemArt.ConfigureSound(ding); ding.volume = .55f; ding.maxDistance = 16;
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit" }.Select(Shader.Find).FirstOrDefault(sh => sh && sh.isSupported);
            if (!shader) return;
            var go = Child("Stall bell sparks", KitNodes.At(source, "bell_ring") ?? bell.localPosition); go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            sparkle = go.AddComponent<ParticleSystem>(); sparkle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparkle.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 16; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .8f); main.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.1f); main.startSize = new ParticleSystem.MinMaxCurve(.018f, .035f);
            main.startColor = new Color(1f, .82f, .42f, 1f); main.gravityModifier = .35f;
            var emission = sparkle.emission; emission.enabled = false;
            var shape = sparkle.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 35f; shape.radius = .02f;
            var fade2 = sparkle.colorOverLifetime; fade2.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, .6f, .25f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); fade2.color = g;
            var shrink = sparkle.sizeOverLifetime; shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var paint = new Material(shader) { name = "Stall bell spark", mainTexture = glint }; owned.Add(paint);
            var drawn = go.GetComponent<ParticleSystemRenderer>(); drawn.sharedMaterial = paint; drawn.shadowCastingMode = ShadowCastingMode.Off; drawn.receiveShadows = false;
        }
        // Somebody bought something: a drink served fresh (its serial moves and its sips do not fall) or a festive
        // unit that was not out a moment ago. The first look after joining only takes stock.
        void Sales()
        {
            nextSale = Time.unscaledTime + .25f;
            shop?.ShowStock();
            dressing?.RefreshTags();
            var world = NativeCabaretClient.World;
            if (world == null) { primed = false; return; }
            bool sold = false, festive = false;
            if (world["drinks"] is Newtonsoft.Json.Linq.JArray drinks)
            {
                if (serials == null || serials.Length != drinks.Count) { serials = new long[drinks.Count]; sips = new int[drinks.Count]; primed = false; }
                for (int i = 0; i < drinks.Count; i++)
                {
                    long serial = (long?)drinks[i]["serial"] ?? 0; int left = (int?)drinks[i]["sips"] ?? 0;
                    if (primed && serial != serials[i] && left >= sips[i] && ((int?)drinks[i]["bought"] ?? 0) != 0) sold = true;
                    serials[i] = serial; sips[i] = left;
                }
            }
            seenNow.Clear();
            if (NativeCabaretClient.Festive?["items"] is Newtonsoft.Json.Linq.JArray items) foreach (var item in items) seenNow.Add((int?)item["prop"] ?? -1);
            if (primed) foreach (int prop in seenNow) if (!onCounter.Contains(prop)) { sold = true; festive = true; break; }
            onCounter.Clear(); onCounter.UnionWith(seenNow); primed = true;
            if (sold) Ring(festive);
        }
        internal static int Rung { get; private set; }
        void Ring(bool festive)
        {
            var body = GetComponent<MeshRenderer>(); if (body && !body.enabled) return;
            rungAt = Time.time; flare = 1; Rung++;
            // The server's bell rings where it stands (StallDressing.Sale); a world without it has the model's own bell.
            bool loose = dressing && dressing.HasBell;
            if (ding && !loose) ding.PlayOneShot(dressing && dressing.BellClip ? dressing.BellClip : bellClip);
            if (sparkle) { if (loose) sparkle.transform.position = dressing.BellAt + Vector3.up * .08f; sparkle.Emit(12); }
            dressing?.Sale(festive);
        }

        void Update()
        {
            float t = Time.time, n = Mathf.PerlinNoise(t * 3.1f, seed), quick = Mathf.Sin(t * 13.7f + seed) * .5f + .5f;
            if (Time.unscaledTime >= nextSale) Sales();
            if (Time.unscaledTime >= nextBoardCheck) UpdateBoard(); TurnBoard();
            flare = Mathf.Max(0, flare - Time.deltaTime * 1.6f);
            if (halos && bodyDraw && bodyDraw.isVisible && Time.unscaledTime >= nextTwinkle) Twinkle(t);
            if (bell) { float e = t - rungAt, k = Mathf.Exp(-e * 3.2f); bell.localRotation = e < 1.8f ? bellRest * Quaternion.Euler(Mathf.Sin(e * 26f) * 16f * k, 0, Mathf.Sin(e * 21f) * 9f * k) : bellRest; }
            if (lantern) lantern.intensity = 1.25f * (.78f + .22f * n + .06f * quick) * (1 + .45f * flare);
            if (Time.unscaledTime >= nextCull) Cull();
            if (warm) { if (inside) inside.intensity = StallLamps.RidgeLevel * lampFade; if (canopy) canopy.intensity = StallLamps.CanopyLevel * lampFade; if (lantern) lantern.intensity *= lampFade; }
            else { if (inside) inside.intensity = 1.8f * (.9f + .1f * n) * lampFade; if (lantern) lantern.intensity *= lampFade; }
            if (flame) { float k = .82f + .30f * n + .08f * quick; flame.localScale = new Vector3(flameScale.x * (1.06f - .12f * n), flameScale.y * k, flameScale.z * (1.06f - .12f * n)); }
        }
    }
}
