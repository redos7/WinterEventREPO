using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// The local player as everybody else sees them, for the live pictures of the hall: the operator's broadcast on the stage
    /// screen and the host's room pictures. One's own avatar cannot stand there: the game keeps it for its shadow, a few steps
    /// ahead of what the world tells the others, never lying down or let down onto a seat. So while such a picture is being
    /// made, one's own row is drawn by the very thing that draws every guest (NativeGuestView: place, pose, costume, cloth,
    /// what is in hand, the mouth), on a layer of its own that no other camera has. Nothing of the first-person view, its
    /// shadows or the mirrors changes, and nothing needs putting back but the lens's own mask.
    [DefaultExecutionOrder(31000)]
    internal sealed class OwnBody : MonoBehaviour
    {
        const float Linger = 3;
        static OwnBody instance;
        static NativeGuestView view;
        static Camera lens;
        static float wanted = -100;
        static int layer = -1, stock = -1;
        static readonly List<Transform> parts = new List<Transform>(256);

        /// A picture that should have this player in it is on; asked again for as long as it is.
        internal static void Want() => wanted = Time.unscaledTime;
        internal static NativeGuestView View => view;

        /// The view to draw this player's row with, or null: nobody asks for one, or the others do not see them either.
        internal static NativeGuestView For(JObject row)
        {
            if (Time.unscaledTime - wanted > Linger || (bool?)row["role"]?["hidden"] == true || (bool?)row["removed"] == true) { Drop(); return null; }
            if (view && view.Valid) return view;
            Drop();
            if (!FindLayer()) return null;
            var template = NativeGuestView.Template();
            if (!template) return null;
            if (!instance) instance = new GameObject("Own body").AddComponent<OwnBody>();
            view = NativeGuestView.Create(template);
            view.name = "Own body view";
            foreach (var a in view.GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Paint();
            return view;
        }

        // One of the game's nameless layers that nothing here uses.
        static bool FindLayer()
        {
            if (layer >= 0) return true;
            for (int i = 28; i > 7; i--) if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) { layer = i; break; }
            stock = LayerMask.NameToLayer("PlayerVisualsLocal");
            if (layer < 0) Debug.LogWarning("[Starlight Cabaret] No free layer: the broadcast is drawn without this player");
            else Camera.onPreCull += Elsewhere;
            return layer >= 0;
        }

        static void Elsewhere(Camera camera)
        {
            if (view && camera != lens && (camera.cullingMask & 1 << layer) != 0) camera.cullingMask &= ~(1 << layer);
        }

        internal static void Drop()
        {
            if (view) { view.gameObject.SetActive(false); Destroy(view.gameObject); }
            view = null;
        }

        // Costumes, cloth and what is in hand come and go in parts, each made on a layer of its own.
        static void Paint()
        {
            view.GetComponentsInChildren(true, parts);
            foreach (var part in parts) if (part.gameObject.layer != layer) part.gameObject.layer = layer;
        }

        void LateUpdate()
        {
            if (!view) return;
            if (!NativeCabaretClient.Viewing) { Drop(); return; }
            Paint();
        }
        void OnDestroy() => Drop();

        /// Render a lens with this player in the picture instead of the avatar kept for the shadow.
        internal static void Render(Camera camera)
        {
            int mask = camera.cullingMask;
            bool shown = view && view.gameObject.activeInHierarchy;
            if (shown) camera.cullingMask = (mask | 1 << layer) & ~(stock >= 0 ? 1 << stock : 0);
            lens = shown ? camera : null;
            try { camera.Render(); }
            finally { lens = null; camera.cullingMask = mask; }
        }
    }
}
