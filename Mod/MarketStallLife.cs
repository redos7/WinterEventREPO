using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The market stall (2.17, kitbashed: Authoring/kit217/build.py) lives a little: the lantern under the awning
    // flickers and lights the counter, the samovar on it steams, and its sign and the easel's chalk board are
    // lettered in Russian in the game's own type (the generated boards carried nonsense letters; they are plain now).
    // Put on the stall's model by Grounds; everything here is the model's child and goes and comes with the venue.
    internal sealed class MarketStallLife : MonoBehaviour
    {
        internal const string Title = "ЗИМНЯЯ ЛАВКА";
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Light lantern, inside; Transform flame; Vector3 flameScale; float seed;
        TextMeshPro menu; int boardKinds = -1; float nextBoardCheck;
        internal static int Built { get; private set; }

        void Start()
        {
            GetComponentInParent<FestiveShop>()?.MountDisplay(transform);
            try { Build(); Built++; Debug.Log("[Starlight Cabaret] Stall dressed: flame " + (flame != null) + ", lantern " + (lantern != null) + ", steam " + (GetComponentInChildren<ParticleSystem>() != null) + ", lettering " + GetComponentsInChildren<TextMeshPro>().Length); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Stall dressing unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        void Build()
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
            }
            // The lantern lights the counter and whoever stands at it; a weaker glow inside shows the dresser.
            var light = KitNodes.At(source, "lantern_light") ?? new Vector3(0, 1.75f, -1.9f);
            lantern = Lamp("Stall lantern light", light, new Color(1f, .70f, .40f), 1.5f, 6.5f);
            inside = Lamp("Stall inside light", new Vector3(0, 2.0f, .35f), new Color(1f, .74f, .46f), .9f, 3.4f);
            var steam = KitNodes.At(source, "samovar_steam"); if (steam.HasValue) Steam(steam.Value);
            // (2.25) The sign is an iced gingerbread plaque and the menu a chalk slate, laid on the stall's own boards.
            Letter(source, "sign_face", Title, Treatment.Gingerbread, null);
            menu = Letter(source, "menu_face", "", Treatment.Chalk, new Color(.96f, .94f, .87f));
            if (menu) menu.lineSpacing = -23f;
            UpdateBoard();
            // The venue can be hidden between Grounds.Awake and this Start. Create
            // TMP's fallback submeshes before synchronizing the new renderers once.
            var body = GetComponent<MeshRenderer>();
            if (body && !body.enabled)
            {
                foreach (var text in GetComponentsInChildren<TextMeshPro>()) text.ForceMeshUpdate();
                foreach (var draw in GetComponentsInChildren<Renderer>()) draw.enabled = false;
                foreach (var lamp in GetComponentsInChildren<Light>()) lamp.enabled = false;
            }
        }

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

        // A printed menu is also present before the server state arrives. Older rooms
        // advertise only the original three items, just like their purchase window.
        void UpdateBoard()
        {
            nextBoardCheck = Time.unscaledTime + 1f;
            if (!menu) return;
            int count = NativeCabaretClient.Festive?["prices"] == null ? FestiveShop.Names.Length : FestiveShop.StockKinds;
            if (count == boardKinds) return;
            boardKinds = count;
            var text = new StringBuilder("<color=#FFE0A0>НАПИТКИ · 1 МОНЕТА</color>");
            var line = "";
            foreach (string name in CabaretDrinks.Russian)
            {
                if (line.Length > 0 && line.Length + name.Length + 3 <= 21) line += " · " + name;
                else { if (line.Length > 0) text.Append('\n').Append(line); line = name; }
            }
            text.Append('\n').Append(line);
            if (count > 0) text.Append("\n<color=#FFE0A0>С СОБОЙ · ЦЕНЫ В МОНЕТАХ</color>");
            for (int k = 0; k < count; k++)
                text.Append('\n').Append(FestiveShop.Names[k]).Append(" — ").Append(FestiveShop.Prices[k]);
            menu.text = text.ToString();
        }

        GameObject Child(string name, Vector3 at) { var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = at; return go; }
        Light Lamp(string name, Vector3 at, Color colour, float level, float range)
        {
            var l = Child(name, at).AddComponent<Light>(); l.type = LightType.Point; l.color = colour; l.intensity = level; l.range = range; l.shadows = LightShadows.None; return l;
        }

        // Steam off the samovar's lid: a few soft puffs a second, rising, spreading and fading.
        void Steam(Vector3 at)
        {
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(s => s && s.isSupported);
            if (!shader) return;
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Steam puff", wrapMode = TextureWrapMode.Clamp }; owned.Add(dot);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d * d * d)); }
            dot.Apply(false, true);
            var go = Child("Samovar steam", at); go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var puffs = go.AddComponent<ParticleSystem>(); puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = puffs.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 40; main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f); main.startSpeed = new ParticleSystem.MinMaxCurve(.18f, .32f); main.startSize = new ParticleSystem.MinMaxCurve(.06f, .12f);
            main.startColor = new Color(.92f, .94f, .97f, .30f); main.gravityModifier = -.02f;
            var emission = puffs.emission; emission.rateOverTime = 5f;
            var shape = puffs.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 10f; shape.radius = .025f;
            var grow = puffs.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 3.2f));
            var fade = puffs.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(.6f, .5f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var drift = puffs.noise; drift.enabled = true; drift.strength = .12f; drift.frequency = .6f; drift.scrollSpeed = .3f;
            var paint = new Material(shader) { name = "Steam puff", mainTexture = dot }; owned.Add(paint);
            var drawn = go.GetComponent<ParticleSystemRenderer>(); drawn.sharedMaterial = paint; drawn.renderMode = ParticleSystemRenderMode.Billboard; drawn.shadowCastingMode = ShadowCastingMode.Off; drawn.receiveShadows = false;
            puffs.Play();
        }

        TextMeshPro Letter(StaticGltf source, string node, string says, Treatment treatment, Color? colour)
        {
            var at = KitNodes.At(source, node); var normal = KitNodes.Normal(source, node); if (!at.HasValue || !normal.HasValue) return null;
            var size = KitNodes.Size(source, node, new Vector2(.6f, .3f));
            FestiveLettering.UseEstate(transform);
            // The menu is chalked straight onto the easel's own blackboard; the sign gets a plaque of its own.
            TextMeshPro text;
            if (treatment == Treatment.Chalk)
            {
                text = FestiveLettering.Letter(transform, "Stall lettering " + node, treatment, FestiveLettering.Seed("stall " + node), size, says, 40f, colour);
                text.transform.localPosition = at.Value + normal.Value * .006f; text.transform.localRotation = Quaternion.LookRotation(-normal.Value, Vector3.up);
            }
            else text = FestiveLettering.Plaque(transform, "stall " + node, treatment, at.Value, normal.Value, size, says, "Stall lettering " + node, colour);
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Overflow; text.fontSizeMin = .2f;
            return text;
        }

        void Update()
        {
            if (Time.unscaledTime >= nextBoardCheck) UpdateBoard();
            float t = Time.time, n = Mathf.PerlinNoise(t * 3.1f, seed), quick = Mathf.Sin(t * 13.7f + seed) * .5f + .5f;
            if (lantern) lantern.intensity = 1.5f * (.78f + .22f * n + .06f * quick);
            if (inside) inside.intensity = .9f * (.9f + .1f * n);
            if (flame) { float k = .82f + .30f * n + .08f * quick; flame.localScale = new Vector3(flameScale.x * (1.06f - .12f * n), flameScale.y * k, flameScale.z * (1.06f - .12f * n)); }
        }
    }
}
