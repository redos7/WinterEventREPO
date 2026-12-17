using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    /// (2.30) An invisible operator does not see their own shadow. The stock game draws the player's own body for its
    /// shadow only (the camera does not show it), so a hidden operator still saw a body-shaped shadow on the floor and
    /// walls in any strong light. While the world says this player is hidden, nothing of their own body casts a shadow
    /// on their own screen: the stock avatar and everything hung on it (stock cosmetics, the wardrobe's parts, the grab
    /// beam), and what the player carries in hand that others do not see either (Carry).
    /// Each renderer's own setting is kept and given back exactly when they show themselves again, lose the role,
    /// leave the room or the level ends. Renderers added meanwhile (a costume put on) are taken as they appear; ones
    /// removed meanwhile are forgotten; one whose setting somebody else changes meanwhile keeps that new setting.
    /// Others never see a hidden operator's body (NativeCabaretClient draws no guest for them), so no shadow there.
    internal sealed class OwnShadow : MonoBehaviour
    {
        struct Kept{public ShadowCastingMode Mode;public bool Off;public bool Forced;}
        static readonly Dictionary<Renderer,Kept> kept=new Dictionary<Renderer,Kept>();
        static readonly List<GameObject> carried=new List<GameObject>();
        static readonly List<Renderer> found=new List<Renderer>(64);
        static readonly List<Renderer> gone=new List<Renderer>();
        static float nextScan;
        internal static bool Hidden{get;private set;}
        internal static int Held=>kept.Count;

        /// Something the local player holds that is drawn apart from the avatar (a festive item at the camera).
        internal static void Carry(GameObject model){if(model&&!carried.Contains(model)){carried.Add(model);nextScan=0;}}

        static bool HiddenNow()
        {
            if(!NativeCabaretClient.Viewing||!PlayerAvatar.instance)return false;
            return (bool?)StageRoles.Mine?["role"]?["hidden"]==true;
        }

        void LateUpdate()
        {
            bool hidden=HiddenNow();
            if(hidden!=Hidden){Hidden=hidden;if(!hidden)Restore();else nextScan=0;}
            if(!hidden||Time.unscaledTime<nextScan)return;
            nextScan=Time.unscaledTime+.25f;
            Take();
        }

        static void Take()
        {
            var avatar=PlayerAvatar.instance;
            if(avatar)
            {
                Collect(avatar.gameObject);
                if(avatar.playerAvatarVisuals)Collect(avatar.playerAvatarVisuals.gameObject);
            }
            carried.RemoveAll(c=>!c);
            foreach(var c in carried)Collect(c);
            gone.Clear();
            foreach(var pair in kept)if(!pair.Key)gone.Add(pair.Key);
            foreach(var r in gone)kept.Remove(r);
        }

        static void Collect(GameObject root)
        {
            found.Clear();root.GetComponentsInChildren(true,found);
            foreach(var r in found)
            {
                if(!r)continue;
                if(kept.TryGetValue(r,out var k))
                {
                    // Ours as we left it: nothing to do. Changed by somebody else since: that is the setting to give back.
                    if(k.Forced?r.forceRenderingOff:r.shadowCastingMode==ShadowCastingMode.Off)continue;
                    kept.Remove(r);
                }
                if(r.shadowCastingMode==ShadowCastingMode.Off)continue;
                var keep=new Kept{Mode=r.shadowCastingMode,Off=r.forceRenderingOff,Forced=r.shadowCastingMode==ShadowCastingMode.ShadowsOnly};
                kept[r]=keep;
                // Drawn for its shadow only: not drawn at all. Shown (to the own camera or a mirror): shown, without a shadow.
                if(keep.Forced)r.forceRenderingOff=true;else r.shadowCastingMode=ShadowCastingMode.Off;
            }
            found.Clear();
        }

        static void Restore()
        {
            foreach(var pair in kept)
            {
                var r=pair.Key;if(!r)continue;var k=pair.Value;
                if(k.Forced){if(r.forceRenderingOff)r.forceRenderingOff=k.Off;}
                else if(r.shadowCastingMode==ShadowCastingMode.Off)r.shadowCastingMode=k.Mode;
            }
            kept.Clear();carried.RemoveAll(c=>!c);
        }

        void OnDisable(){Hidden=false;Restore();}
        void OnDestroy(){Hidden=false;Restore();carried.Clear();}
    }
}
