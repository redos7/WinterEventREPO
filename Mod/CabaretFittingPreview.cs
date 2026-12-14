using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    [DefaultExecutionOrder(600)] // Render after WardrobeMotion and WardrobeParticleTrail.
    internal sealed class CabaretFittingPreview : MonoBehaviour
    {
        const int PreviewLayer = 31;
        const float StepDuration = .82f;
        static readonly int Moving = Animator.StringToHash("Moving");
        ChristmasWardrobe wardrobe;
        Transform rig;
        Animator animator;
        Camera portrait;
        GameObject[] outfit = Array.Empty<GameObject>();
        float desiredYaw = -16f, stepLeft, nextFrame;
        internal RenderTexture Image { get; private set; }

        internal static CabaretFittingPreview Create(ChristmasWardrobe wardrobe)
        {
            var prefab = Resources.Load<GameObject>("PlayerAvatar");
            var template = prefab ? prefab.GetComponentInChildren<PlayerAvatarVisuals>(true) : null;
            if (!template && PlayerAvatar.instance) template = PlayerAvatar.instance.playerAvatarVisuals;
            if (!template) return null;

            var stage = new GameObject("Cabaret fitting room");
            stage.SetActive(false);
            stage.transform.position = new Vector3(0, -4096f, 0);
            var preview = stage.AddComponent<CabaretFittingPreview>();
            try
            {
                preview.wardrobe = wardrobe;
                preview.Build(template);
                stage.SetActive(true);
                return preview;
            }
            catch
            {
                Destroy(stage);
                throw;
            }
        }

        void Build(PlayerAvatarVisuals template)
        {
            var visual = Instantiate(template.gameObject, transform, false);
            NativeGuestView.PrepareVisual(visual);
            rig = visual.transform;
            rig.localPosition = Vector3.zero;
            rig.localRotation = Quaternion.Euler(0, desiredYaw, 0);
            // Only the stock character meshes belong in the wardrobe portrait.
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var mesh = renderer.GetComponent<MeshFilter>();
                renderer.enabled = mesh && mesh.sharedMesh && mesh.sharedMesh.name.StartsWith("player_", StringComparison.Ordinal)
                    && !mesh.sharedMesh.name.Contains("grabber");
                renderer.gameObject.layer = PreviewLayer;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            foreach (var source in visual.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) light.enabled = false;
            animator = visual.GetComponent<Animator>();
            animator.enabled = true;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.fireEvents = false;
            animator.applyRootMotion = false;
            visual.SetActive(true);

            portrait = new GameObject("Fitting camera").AddComponent<Camera>();
            portrait.enabled = false;
            portrait.transform.SetParent(transform, false);
            portrait.clearFlags = CameraClearFlags.SolidColor;
            portrait.backgroundColor = new Color(.12f, .155f, .18f);
            portrait.orthographic = true;
            portrait.cullingMask = 1 << PreviewLayer;
            portrait.nearClipPlane = .1f;
            portrait.farClipPlane = 8f;
            portrait.allowHDR = false;
            portrait.useOcclusionCulling = false;
            Image = new RenderTexture(472, 356, 24, RenderTextureFormat.ARGB32)
                { name = "Fitting portrait", filterMode = FilterMode.Bilinear };
            portrait.targetTexture = Image;

            AddLight(new Vector3(1.6f, 3f, 1.9f), new Color(1f, .87f, .74f), 2.9f);
            AddLight(new Vector3(-1.2f, .85f, 1.85f), new Color(.80f, .89f, 1f), 2.1f);
            AddLight(new Vector3(-1.1f, 2.6f, -1.4f), new Color(.84f, .90f, 1f), 2.65f);
        }

        void AddLight(Vector3 position, Color tint, float intensity)
        {
            var light = new GameObject("Fitting light").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.cullingMask = 1 << PreviewLayer;
            light.range = 6f;
            light.color = tint;
            light.intensity = intensity;
        }

        internal void Show(int preset)
        {
            foreach (var part in outfit) { part.SetActive(false); Destroy(part); }
            outfit = wardrobe.AttachPreview(preset, rig);
            foreach (var part in outfit)
                foreach (var child in part.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = PreviewLayer;
                    if (child.TryGetComponent<Light>(out var light)) light.cullingMask = 1 << PreviewLayer;
                }

            var bounds = new Bounds(rig.position + Vector3.up, Vector3.zero);
            foreach (var renderer in rig.GetComponentsInChildren<MeshRenderer>())
                if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
            float height = bounds.center.y - transform.position.y;
            portrait.transform.localPosition = new Vector3(0, height + .17f, 3.5f);
            portrait.transform.LookAt(transform.position + Vector3.up * height);
            portrait.orthographicSize = Mathf.Max(.95f, bounds.extents.y * 1.12f);
            nextFrame = 0f;
        }

        internal void Turn(float degrees) => desiredYaw = Mathf.Repeat(desiredYaw + degrees, 360f);

        internal void Step()
        {
            stepLeft = StepDuration;
            animator.SetBool(Moving, true);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            rig.localRotation = Quaternion.RotateTowards(rig.localRotation, Quaternion.Euler(0, desiredYaw, 0), 210f * dt);
            if (stepLeft <= 0f) return;
            // The camera follows the step. Moving the actual sockets reproduces the
            // same draft, spring rebound and particle trails as a walking player.
            transform.position += rig.forward * (1.8f * Mathf.Min(dt, stepLeft));
            stepLeft = Mathf.Max(0f, stepLeft - dt);
            if (stepLeft == 0f) animator.SetBool(Moving, false);
        }

        void LateUpdate()
        {
            // The popup also runs while the gameplay camera or its render loop is paused.
            if (Time.unscaledTime < nextFrame) return;
            portrait.Render();
            nextFrame = Time.unscaledTime + 1f / 30f;
        }

        void OnDestroy()
        {
            if (portrait) portrait.targetTexture = null;
            if (Image) { Image.Release(); Destroy(Image); }
        }
    }
}
