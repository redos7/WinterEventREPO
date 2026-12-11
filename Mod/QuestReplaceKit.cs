using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // 2.25: what «Почтовая суматоха» and «Живые весы» draw with (QuestMailRush.cs, QuestScales.cs): lettering in the
    // game's own font, plain lit materials, and short sounds made here (a thud, a ding, breaking glass, a stamp, a
    // clang, a shunting rumble) so the rooms need no audio files. Everything made is added to the caller's `owned`.
    internal static class QuestReplaceKit
    {
        internal static TextMeshPro Text(Transform parent, string name, Vector3 at, Quaternion facing, Vector2 size, float max, Color color, TMP_FontAsset font, List<UnityEngine.Object> owned)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, true); go.transform.position = at; go.transform.rotation = facing;
            var t = go.AddComponent<TextMeshPro>();
            if (font) t.font = font;
            t.rectTransform.sizeDelta = size; t.enableAutoSizing = true; t.fontSizeMin = .2f; t.fontSizeMax = max; t.alignment = TextAlignmentOptions.Center;
            t.color = color; t.richText = true; t.text = ""; t.enableWordWrapping = true;
            var r = t.GetComponent<MeshRenderer>(); if (r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            owned.Add(go);
            return t;
        }
        internal static void Set(TextMeshPro t, string text) { if (t && t.text != text) t.text = text; }
        internal static void Set(TextMeshPro t, string text, Color color) { if (!t) return; if (t.text != text) t.text = text; if (t.color != color) t.color = color; }

        internal static Material Lit(Color color, float metallic, float gloss, Color glow, List<UnityEngine.Object> owned)
        {
            var mat = new Material(WardrobeModels.LitShader()) { name = "Quest replace" };
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (glow.maxColorComponent > 0 && mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", glow); }
            owned.Add(mat);
            return mat;
        }
        internal static GameObject Block(Transform parent, PrimitiveType type, Vector3 local, Vector3 scale, Quaternion turn, Material mat, string name = "Piece")
        {
            var go = GameObject.CreatePrimitive(type); UnityEngine.Object.Destroy(go.GetComponent<Collider>()); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = local; go.transform.localRotation = turn; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
        internal static AudioSource Voice(Transform parent, Vector3 at, float range, List<UnityEngine.Object> owned)
        {
            var go = new GameObject("Quest replace voice"); go.transform.SetParent(parent, true); go.transform.position = at;
            var a = go.AddComponent<AudioSource>(); a.spatialBlend = 1; a.minDistance = 2; a.maxDistance = range; a.rolloffMode = AudioRolloffMode.Linear; a.playOnAwake = false; a.dopplerLevel = 0;
            owned.Add(go);
            return a;
        }
        internal static void Play(AudioSource a, AudioClip clip, float volume = 1f, Vector3? at = null)
        {
            if (!a || !clip || !a.isActiveAndEnabled) return;
            if (at.HasValue) a.transform.position = at.Value;
            a.PlayOneShot(clip, volume);
        }

        // Sounds: each a few tenths of a second, made once.
        const int Hz = 22050;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioClip Make(string name, float seconds, Func<float, System.Random, float> wave)
        {
            if (clips.TryGetValue(name, out var c) && c) return c;
            var rng = new System.Random(name.GetHashCode());
            var data = new float[(int)(Hz * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Hz;
                data[i] = Mathf.Clamp(wave(t, rng), -1, 1) * Mathf.Min(1, t * 600) * Mathf.Min(1, (data.Length - i) / (Hz * .03f));
            }
            c = AudioClip.Create("Quest replace " + name, data.Length, 1, Hz, false); c.SetData(data, 0);
            clips[name] = c;
            return c;
        }
        static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);
        /// Something soft landing (a parcel on the belt, a weight set down).
        internal static AudioClip Thud => Make("thud", .35f, (t, r) => (Mathf.Sin(2 * Mathf.PI * (70 + 40 * Mathf.Exp(-t * 30)) * t) * .8f + Noise(r) * .25f * Mathf.Exp(-t * 40)) * Mathf.Exp(-t * 11));
        /// A small bell: a parcel gone out, a stage done.
        internal static AudioClip Ding => Make("ding", 1.2f, (t, r) => (Mathf.Sin(2 * Mathf.PI * 1318 * t) * .5f + Mathf.Sin(2 * Mathf.PI * 2637 * t) * .2f + Mathf.Sin(2 * Mathf.PI * 3951 * t) * .08f) * Mathf.Exp(-t * 4));
        /// Wrong: a dull buzzer.
        internal static AudioClip Buzz => Make("buzz", .45f, (t, r) => (Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 110 * t)) * .25f + Mathf.Sin(2 * Mathf.PI * 165 * t) * .25f) * (t < .38f ? 1 : 0));
        /// Glass breaking: bright noise bursts and ringing shards.
        internal static AudioClip Glass => Make("glass", .9f, (t, r) =>
        {
            float shards = 0; for (int k = 0; k < 5; k++) shards += Mathf.Sin(2 * Mathf.PI * (2300 + 900 * k) * t + k) * Mathf.Exp(-(t - .02f * k) * (9 + 3 * k)) * (t > .02f * k ? 1 : 0);
            return Noise(r) * .7f * Mathf.Exp(-t * 14) + shards * .12f;
        });
        /// A rubber stamp: a thump and a click.
        internal static AudioClip Stamp => Make("stamp", .3f, (t, r) => Mathf.Sin(2 * Mathf.PI * 95 * t) * Mathf.Exp(-t * 25) * .8f + Noise(r) * .4f * Mathf.Exp(-t * 120));
        /// Paper pinned up, a page turned.
        internal static AudioClip Paper => Make("paper", .5f, (t, r) => Noise(r) * .35f * Mathf.Exp(-Mathf.Pow((t - .12f) * 14, 2)) + Noise(r) * .2f * Mathf.Exp(-Mathf.Pow((t - .3f) * 18, 2)));
        /// Cast iron hitting its stop.
        internal static AudioClip Clang => Make("clang", 1.6f, (t, r) => (Mathf.Sin(2 * Mathf.PI * 220 * t) * .35f + Mathf.Sin(2 * Mathf.PI * 563 * t) * .25f + Mathf.Sin(2 * Mathf.PI * 1187 * t) * .15f) * Mathf.Exp(-t * 3) + Noise(r) * .3f * Mathf.Exp(-t * 60));
        /// A wooden creak (the beam settling, a pan going down).
        internal static AudioClip Creak => Make("creak", .7f, (t, r) => Mathf.Sin(2 * Mathf.PI * (180 + 60 * Mathf.Sin(t * 9)) * t) * .3f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .7f)) * (1 + .5f * Mathf.Sin(2 * Mathf.PI * 31 * t)));
        /// The van's door slammed and the wagons pulling away.
        internal static AudioClip Slam => Make("slam", .6f, (t, r) => Mathf.Sin(2 * Mathf.PI * 60 * t) * Mathf.Exp(-t * 9) * .9f + Noise(r) * .5f * Mathf.Exp(-t * 50));
        internal static AudioClip Rumble => Make("rumble", 3.2f, (t, r) => (Noise(r) * .25f + Mathf.Sin(2 * Mathf.PI * 42 * t) * .3f) * Mathf.Clamp01(t * 2) * Mathf.Clamp01((3.2f - t) * 1.2f) * (1 + .4f * Mathf.Sin(2 * Mathf.PI * 2.2f * t)));
        /// A clock's tick.
        internal static AudioClip Tick => Make("tick", .08f, (t, r) => Noise(r) * Mathf.Exp(-t * 160) * .6f + Mathf.Sin(2 * Mathf.PI * 3200 * t) * Mathf.Exp(-t * 90) * .3f);
    }
}
