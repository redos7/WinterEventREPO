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
        GrinchPaint paint;
        Animator animator;
        Camera portrait;
        GameObject[] outfit = Array.Empty<GameObject>();
        float desiredYaw = -16f, stepLeft, nextFrame;
        internal RenderTexture Image { get; private set; }

        internal static CabaretFittingPreview Create(ChristmasWardrobe wardrobe)
        {
            var template = NativeGuestView.Template();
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
                preview.DisposeStage();
                throw;
            }
        }

        void Build(GameObject template)
        {
            var visual = Instantiate(template, transform, false);
            paint = new GrinchPaint(visual);
            var arms = AvatarArms.Read(visual);
            NativeGuestView.PrepareVisual(visual);
            AvatarArms.Keep(visual, arms);
            rig = visual.transform;
            rig.localPosition = Vector3.zero;
            rig.localRotation = Quaternion.Euler(0, desiredYaw, 0);
            // Only the stock character meshes belong in the wardrobe portrait.
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : filter ? filter.sharedMesh : null;
                renderer.enabled = mesh && mesh.name.StartsWith("player_", StringComparison.Ordinal) && !mesh.name.Contains("grabber");
                renderer.gameObject.layer = PreviewLayer;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            foreach (var source in visual.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var camera in visual.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var listener in visual.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            animator = visual.GetComponent<Animator>() ?? visual.GetComponentInChildren<Animator>(true);
            if (!animator) throw new InvalidOperationException("No stock animator in the wardrobe visual");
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
            // Keep thin trim, hair and antlers continuous as the model turns.
            // Limit multisampling to this small target, independent of world quality.
            var target = new RenderTextureDescriptor(384, 400, RenderTextureFormat.ARGB32, 24)
                { msaaSamples = 4 };
            target.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(target);
            Image = new RenderTexture(target)
                { name = "Fitting portrait", filterMode = FilterMode.Bilinear };
            portrait.aspect = (float)Image.width / Image.height;
            portrait.targetTexture = Image;

            AddLight(new Vector3(1.6f, 3f, 1.9f), new Color(1f, .93f, .86f), 3.65f);
            AddLight(new Vector3(-1.2f, 1.1f, 1.85f), new Color(.80f, .89f, 1f), 2.65f);
            AddLight(new Vector3(-1.1f, 2.6f, -1.4f), new Color(.75f, .90f, 1f), 3.65f);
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
            ResetPose();
            paint.Show(false);
            foreach (var part in outfit) if (part) { part.SetActive(false); Destroy(part); }
            outfit = Array.Empty<GameObject>();
            outfit = wardrobe.AttachPreview(preset, rig);
            if (outfit.Length == 0) throw new InvalidOperationException("No costume sockets in the wardrobe visual");
            paint.Show(preset == GrinchPaint.Preset);
            foreach (var part in outfit)
                foreach (var child in part.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = PreviewLayer;
                    if (child.TryGetComponent<Light>(out var light)) light.cullingMask = 1 << PreviewLayer;
                }

            var bounds = new Bounds(rig.position + Vector3.up, Vector3.zero);
            foreach (var renderer in rig.GetComponentsInChildren<Renderer>())
                if (renderer.enabled && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                    bounds.Encapsulate(renderer.bounds);
            float height = bounds.center.y - transform.position.y;
            portrait.transform.localPosition = new Vector3(0, height + .17f, 3.5f);
            portrait.transform.LookAt(transform.position + Vector3.up * height);
            portrait.orthographicSize = Mathf.Max(.95f, bounds.extents.y * 1.12f, Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.12f / portrait.aspect);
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
            stepLeft = Mathf.Max(0f, stepLeft - dt);
            // Keep the rig and camera together on a bounded path, even after many presses during a pause.
            float phase = 1f - stepLeft / StepDuration;
            transform.position = new Vector3(0, -4096f, 0) + rig.forward * (.42f * Mathf.Sin(Mathf.PI * phase));
            if (stepLeft == 0f) animator.SetBool(Moving, false);
        }

        void LateUpdate()
        {
            // The popup also runs while the gameplay camera or its render loop is paused.
            if (Time.unscaledTime < nextFrame) return;
            portrait.Render();
            nextFrame = Time.unscaledTime + 1f / 30f;
        }

        void ResetPose()
        {
            stepLeft = 0f;
            desiredYaw = -16f;
            transform.position = new Vector3(0, -4096f, 0);
            if (rig) rig.localRotation = Quaternion.Euler(0, desiredYaw, 0);
            if (animator && animator.isActiveAndEnabled) animator.SetBool(Moving, false);
            nextFrame = 0f;
        }

        void OnDisable() => ResetPose();
        void OnEnable()
        {
            if (animator && animator.isActiveAndEnabled) animator.SetBool(Moving, false);
            nextFrame = 0f;
        }

        internal void DisposeStage()
        {
            gameObject.SetActive(false);
            ReleaseImage();
            Destroy(gameObject);
        }

        void ReleaseImage()
        {
            if (portrait) portrait.targetTexture = null;
            if (Image) { Image.Release(); Destroy(Image); Image = null; }
        }
        void OnDestroy() => ReleaseImage();
    }
}
