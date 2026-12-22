using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace StarlightCabaret
{
    internal sealed class VenueSky
    {
        internal static readonly Vector3 MoonDirection=new Vector3(0,Mathf.Sin(.48f),Mathf.Cos(.48f));
        internal static readonly Quaternion MoonPose=Quaternion.FromToRotation(new Vector3(Mathf.Cos(1.21f)*Mathf.Cos(1.09f),Mathf.Sin(1.09f),Mathf.Sin(1.21f)*Mathf.Cos(1.09f)),MoonDirection);
        internal const float ViewDistance = 430f;
        internal const float FogStart = ViewDistance + 10f;
        internal const float FogEnd = FogStart + 50f;

        readonly Vector3 origin;
        struct SavedView { public Camera camera; public float far; public bool occlusion; public bool preview; public bool[] hidden; }
        readonly Stack<SavedView> views = new Stack<SavedView>();
        Transform[] layers;
        Renderer[] skyRenderers;
        readonly Stack<bool[]> masks = new Stack<bool[]>();
        bool active;
        Scene scene;
        bool previousFog;
        float previousDensity, previousStart, previousEnd;
        Transform controller;
        ParticleSystemRenderer dust;
        bool previousDustHidden;
        Camera worldCamera;
        float previousFar;

        public VenueSky(Vector3 origin) { this.origin = origin; }

        public void Bind(Transform root)
        {
            layers = new[]{root.Find("Moon and aurora sky"), root.Find("Lunar mare"), root.Find("Winter star field"),
                root.Find("Passing cirrus"), root.Find("Auroral curtains")};
            var renderers=new List<Renderer>();
            foreach (var layer in layers){layer.localScale = Vector3.one * .80f;renderers.AddRange(layer.GetComponentsInChildren<Renderer>(true));}
            skyRenderers=renderers.ToArray();
        }

        public void Enable(bool on)
        {
            if (on == active) return;
            active = on;
            if (on)
            {
                scene = SceneManager.GetActiveScene();
                previousFog = RenderSettings.fog;
                previousDensity = RenderSettings.fogDensity;
                previousStart = RenderSettings.fogStartDistance;
                previousEnd = RenderSettings.fogEndDistance;
                ClearFog();
                Camera.onPreCull += Begin;
                Camera.onPostRender += End;
                RenderPipelineManager.beginCameraRendering += BeginSrp;
                RenderPipelineManager.endCameraRendering += EndSrp;
            }
            else
            {
                Camera.onPreCull -= Begin;
                Camera.onPostRender -= End;
                RenderPipelineManager.beginCameraRendering -= BeginSrp;
                RenderPipelineManager.endCameraRendering -= EndSrp;
                while (views.Count > 0) Restore();
                SetWorldCamera(null);
                SetController(null);
                // The scene change callback can run after Unity has loaded the lobby's settings.
                if (SceneManager.GetActiveScene() != scene) return;
                RenderSettings.fogStartDistance = previousStart;
                RenderSettings.fogEndDistance = previousEnd;
                RenderSettings.fogDensity = previousDensity;
                RenderSettings.fog = previousFog;
            }
        }

        static void ClearFog()
        {
            RenderSettings.fog = false;
            RenderSettings.fogDensity = 0f;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
        }

        public void RefreshVisibility(Transform localController, Camera mainCamera)
        {
            if (!active || SceneManager.GetActiveScene() != scene) return;
            ClearFog();
            SetWorldCamera(mainCamera);
            if (worldCamera && worldCamera.farClipPlane < ViewDistance) worldCamera.farClipPlane = ViewDistance;
            SetController(localController);
        }

        internal static bool PortraitCamera(Camera cam)=>cam&&((cam.targetTexture&&cam.targetTexture.name.IndexOf("Avatar",System.StringComparison.OrdinalIgnoreCase)>=0)||cam.GetComponentInParent<PlayerAvatarMenu>());

        void SetWorldCamera(Camera cam)
        {
            if(PortraitCamera(cam))return;
            if (cam == worldCamera) return;
            if (worldCamera) worldCamera.farClipPlane = previousFar;
            worldCamera = cam;
            if (cam) previousFar = cam.farClipPlane;
        }

        void SetController(Transform localController)
        {
            if (controller != localController)
            {
                if (dust) dust.forceRenderingOff = previousDustHidden;
                dust = null;
                controller = localController;
            }
            if (!controller) return;
            if (!dust)
            {
                var emitter = controller.Find("Dust Particles");
                if (!emitter || !emitter.TryGetComponent(out dust)) return;
                previousDustHidden = dust.forceRenderingOff;
            }
            dust.forceRenderingOff = true;
        }

        void BeginSrp(ScriptableRenderContext context, Camera cam) => Begin(cam);
        void EndSrp(ScriptableRenderContext context, Camera cam) => End(cam);
        void Begin(Camera cam)
        {
            if (!cam || (cam.cameraType!=CameraType.Game&&cam.cameraType!=CameraType.Reflection) || SceneManager.GetActiveScene()!=scene) return;
            var main=worldCamera?worldCamera:Camera.main;
            bool preview=cam.cameraType!=CameraType.Reflection&&!cam.GetComponent<StageBroadcastCamera>()&&(cam!=main||PortraitCamera(cam));
            bool[] hidden=masks.Count>0?masks.Pop():new bool[skyRenderers.Length];
            for(int i=0;i<skyRenderers.Length;i++)if(skyRenderers[i]){hidden[i]=skyRenderers[i].forceRenderingOff;skyRenderers[i].forceRenderingOff=preview;}
            views.Push(new SavedView{camera=cam,far=cam.farClipPlane,occlusion=cam.useOcclusionCulling,preview=preview,hidden=hidden});
            // Avatar/expression/menu cameras keep their own short clipping range and
            // never pull the world sky around a character rendered into a texture.
            if(preview)return;
            ClearFog();cam.farClipPlane=Mathf.Max(ViewDistance,cam.farClipPlane);
            foreach(var layer in layers)layer.position=cam.transform.position;
            cam.useOcclusionCulling=false;
        }

        void End(Camera cam)
        {
            if (views.Count > 0 && views.Peek().camera == cam) Restore();
        }

        void Restore()
        {
            var state = views.Pop();
            if (state.camera)
            {
                state.camera.farClipPlane = state.far;
                state.camera.useOcclusionCulling = state.occlusion;
            }
            if(state.hidden!=null){for(int i=0;i<skyRenderers.Length;i++)if(skyRenderers[i])skyRenderers[i].forceRenderingOff=state.hidden[i];masks.Push(state.hidden);}
            var parentView = views.Count == 0 || views.Peek().preview ? null : views.Peek().camera;
            foreach (var layer in layers)
                if (layer) layer.position = parentView ? parentView.transform.position : origin;
        }
    }
}
