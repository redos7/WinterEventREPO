using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // Shared models, signs and one cached set of recordings for both quests.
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

        static readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        static AudioClip Take(string name)
        {
            if(!clips.TryGetValue(name,out var clip) || !clip)
                clips[name]=clip=EventFoley.Effect(name);
            return clip;
        }
        internal static AudioClip Thud => Take("thud");
        internal static AudioClip Ding => Take("ding");
        internal static AudioClip Buzz => Take("buzz");
        internal static AudioClip Glass => Take("break");
        internal static AudioClip Stamp => Take("seal");
        internal static AudioClip Paper => Take("page");
        internal static AudioClip Clang => Take("clang");
        internal static AudioClip Creak => Take("creak2");
        internal static AudioClip Slam => Take("slam");
        internal static AudioClip Rumble => Take("rumble");
        internal static AudioClip Tick => Take("clock");
    }
}
