using System;
using System.Collections.Generic;
using System.Linq;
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
        internal static int Built { get; private set; }

        void Start()
        {
            try { Build(); Built++; Debug.Log("[Starlight Cabaret] Stall dressed: flame " + (flame != null) + ", lantern " + (lantern != null) + ", steam " + (GetComponentInChildren<ParticleSystem>() != null) + ", lettering " + GetComponentsInChildren<TextMeshPro>().Length); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Stall dressing unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        void OnDestroy() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); }

        void Build()
        {
            var source = new StaticGltf("Grounds.MarketStall.glb"); seed = UnityEngine.Random.value * 10;
            var body = GetComponent<MeshRenderer>();
            // The flame: the atlas's own warm swatch, made to glow.
            var mesh = KitNodes.Mesh(source, "stall_flame"); var at = KitNodes.At(source, "stall_flame");
            if (mesh && at.HasValue && body)
            {
                owned.Add(mesh); var go = Child("Stall lantern flame", at.Value);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var drawn = go.AddComponent<MeshRenderer>();
                var hot = new Material(body.sharedMaterial) { name = "Stall lantern flame" }; owned.Add(hot);
                if (hot.HasProperty("_EmissionColor")) { hot.SetColor("_EmissionColor", new Color(2.4f, 1.35f, .55f)); hot.EnableKeyword("_EMISSION"); hot.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                drawn.sharedMaterial = hot; drawn.shadowCastingMode = ShadowCastingMode.Off; flame = go.transform; flameScale = flame.localScale;
            }
            // The lantern lights the counter and whoever stands at it; a weaker glow inside shows the dresser.
            var light = KitNodes.At(source, "lantern_light") ?? new Vector3(0, 1.75f, -1.9f);
            lantern = Lamp("Stall lantern light", light, new Color(1f, .70f, .40f), 1.5f, 6.5f);
            inside = Lamp("Stall inside light", new Vector3(0, 2.0f, .35f), new Color(1f, .74f, .46f), .9f, 3.4f);
            var steam = KitNodes.At(source, "samovar_steam"); if (steam.HasValue) Steam(steam.Value);
            var font = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t => t.font).FirstOrDefault(f => f);
            Letter(source, "sign_face", Title, font, new Color(.96f, .84f, .52f), 6f);
            Letter(source, "menu_face", "<size=125%>МЕНЮ</size>\n<size=55%> </size>\n" + string.Join("\n", CabaretDrinks.Russian) + "\n<size=55%> </size>\n<size=80%>чашка — 1 монета\nХлопушка · Огни · Конфетти</size>", font, new Color(.90f, .91f, .88f, .92f), 1f);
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

        void Letter(StaticGltf source, string node, string says, TMP_FontAsset font, Color colour, float spacing)
        {
            var at = KitNodes.At(source, node); var normal = KitNodes.Normal(source, node); if (!at.HasValue || !normal.HasValue) return;
            var go = Child("Stall lettering " + node, at.Value + normal.Value * .006f); go.transform.localRotation = Quaternion.LookRotation(-normal.Value, Vector3.up);
            var text = go.AddComponent<TextMeshPro>(); if (font) text.font = font;
            text.rectTransform.sizeDelta = KitNodes.Size(source, node, new Vector2(.6f, .3f)); text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true; text.fontSizeMin = .2f; text.fontSizeMax = 40f; text.color = colour; text.richText = true;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Overflow; text.characterSpacing = spacing; text.margin = Vector4.zero; text.text = says;
        }

        void Update()
        {
            float t = Time.time, n = Mathf.PerlinNoise(t * 3.1f, seed), quick = Mathf.Sin(t * 13.7f + seed) * .5f + .5f;
            if (lantern) lantern.intensity = 1.5f * (.78f + .22f * n + .06f * quick);
            if (inside) inside.intensity = .9f * (.9f + .1f * n);
            if (flame) { float k = .82f + .30f * n + .08f * quick; flame.localScale = new Vector3(flameScale.x * (1.06f - .12f * n), flameScale.y * k, flameScale.z * (1.06f - .12f * n)); }
        }
    }
}
