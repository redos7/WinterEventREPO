using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The device in another guest\x27s hand, as the stock game shows it to the others: the stock tool\x27s own parts, copied out of
    /// the game\x27s own avatar, at the stock place on the arm, with the stock screen of somebody else\x27s device (nobody reads
    /// what is on it), its spring, its folding out and its sounds. Its motion is MapToolController\x27s for a remote player.
    internal sealed class EveningDeviceGuest
    {
        /// Who holds it up: the player's row says so (the world never says it of an operator out of sight).
        internal static bool Holds(int actor) => (bool?)NativeCabaretClient.PlayerRow(actor)?["tab"] == true;

        static MapToolController stock; static string handPath; static bool looked;
        readonly Transform hand, top, fold, body, bodyTarget, screen, screenTarget;
        readonly GameObject visual;
        readonly SpringQuaternion bodySpring, screenSpring;
        readonly AnimationCurve intro, outro; readonly float introPace, outroPace;
        readonly Sound start, stop;
        float lerp = 1; bool held;
        internal Vector3 Look { get; private set; }
        internal bool Out => held || lerp < 1;

        static bool Find(GameObject template)
        {
            if (looked) return stock && handPath != null; looked = true;
            var prefab = Resources.Load<GameObject>("PlayerAvatar"); if (!prefab) return false;
            stock = prefab.GetComponentInChildren<MapToolController>(true); if (!stock || !stock.FollowTransformClient) return false;
            var names = new List<string>(); var t = stock.FollowTransformClient;
            while (t && t != template.transform) { names.Insert(0, t.name); t = t.parent; }
            if (!t) { Debug.LogWarning("[Native Cabaret] the device\x27s place is not on the avatar"); return false; }
            handPath = string.Join("/", names); return true;
        }
        internal static EveningDeviceGuest For(GameObject template, Transform rig)
        {
            try
            {
                if (!Find(template)) return null; var hand = rig.Find(handPath); return hand ? new EveningDeviceGuest(hand, rig) : null;
            }
            catch (Exception e) { Debug.LogWarning("[Native Cabaret] a guest\x27s device: " + e.Message); return null; }
        }
        EveningDeviceGuest(Transform hand, Transform rig)
        {
            this.hand = hand; var off = new GameObject("Device") { }; off.SetActive(false); off.transform.SetParent(rig.parent, false);
            var copy = Object.Instantiate(stock.transform.parent.gameObject, off.transform, false); var tool = copy.GetComponentInChildren<MapToolController>(true);
            top = copy.transform; visual = tool.VisualTransform.gameObject; fold = tool.HideTransform;
            body = tool.mainSpringTransform; bodyTarget = tool.mainSpringTransformTarget; bodySpring = tool.mainSpring;
            screen = tool.displaySpringTransform; screenTarget = tool.displaySpringTransformTarget; screenSpring = tool.displaySpring;
            intro = tool.IntroCurve; outro = tool.OutroCurve; introPace = tool.IntroSpeed * 2; outroPace = tool.OutroSpeed * 2; start = tool.SoundStart; stop = tool.SoundStop;
            foreach (var s in new[] { start, stop }) { s.Volume *= .3f; s.VolumeRandom *= .3f; s.SpatialBlend = 1; }
            if (tool.LocalShadowsParent) tool.LocalShadowsParent.SetActive(false);
            var glass = tool.DisplayMaterialClient; var panel = tool.DisplayMesh;
            NativeGuestView.PrepareVisual(copy); if (panel && glass) panel.sharedMaterial = glass;
            visual.SetActive(false); top.localScale = Vector3.zero; off.SetActive(true);
        }
        internal void Draw(bool want, float dt)
        {
            if (!hand || !top) return;
            if (want != held) { held = want; if (want) visual.SetActive(true); (want ? start : stop).Play(hand.position); }
            if (!Out && !visual.activeSelf) return;
            float hide;
            if (held) { if (lerp > 0) lerp = Mathf.Max(0, lerp - dt * introPace); hide = Mathf.LerpUnclamped(1, 0, intro.Evaluate(lerp)); fold.localRotation = Quaternion.identity; }
            else { lerp += dt * outroPace; if (lerp >= 1) { lerp = 1; visual.SetActive(false); top.localScale = Vector3.zero; return; } hide = Mathf.LerpUnclamped(1, 0, outro.Evaluate(lerp)); }
            top.SetPositionAndRotation(hand.position, hand.rotation);
            // The hand\x27s own size on the drawn body, whatever that body\x27s size is.
            var up = top.parent.lossyScale; var size = hand.lossyScale; size = new Vector3(size.x / up.x, size.y / up.y, size.z / up.z);
            top.localScale = Vector3.Lerp(top.localScale, size * hide, dt * 20);
            body.rotation = SemiFunc.SpringQuaternionGet(bodySpring, bodyTarget.rotation, dt);
            screen.rotation = SemiFunc.SpringQuaternionGet(screenSpring, screenTarget.rotation, dt);
        }
    }
}
