using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace StarlightCabaret
{
    internal sealed class VenueSky
    {
        readonly Vector3 origin;
        struct SavedView { public Camera camera; public float far; public bool occlusion,fog; }
        readonly Stack<SavedView> views=new Stack<SavedView>();
        Transform[] layers;
        public void Bind(Transform root)
        {
            layers=new[]{root.Find("Moon and aurora sky"),root.Find("Lunar mare"),root.Find("Winter star field"),root.Find("Passing cirrus"),root.Find("Auroral curtains")};
            foreach(var layer in layers)layer.localScale=Vector3.one*.80f;
        }
        bool active;
        public VenueSky(Vector3 origin){this.origin=origin;}
        public void Enable(bool on)
        {
            if(on==active)return;
            active=on;
            if(on)
            {
                Camera.onPreCull+=Begin;Camera.onPostRender+=End;
                RenderPipelineManager.beginCameraRendering+=BeginSrp;RenderPipelineManager.endCameraRendering+=EndSrp;
            }
            else
            {
                Camera.onPreCull-=Begin;Camera.onPostRender-=End;
                RenderPipelineManager.beginCameraRendering-=BeginSrp;RenderPipelineManager.endCameraRendering-=EndSrp;
                while(views.Count>0)Restore();
            }
        }
        void BeginSrp(ScriptableRenderContext c,Camera cam)=>Begin(cam);
        void EndSrp(ScriptableRenderContext c,Camera cam)=>End(cam);
        void Begin(Camera cam)
        {
            if(cam.cameraType!=CameraType.Game || Mathf.Abs(cam.transform.position.y-origin.y)>16f)return;
            views.Push(new SavedView{camera=cam,far=cam.farClipPlane,occlusion=cam.useOcclusionCulling,fog=RenderSettings.fog});
            cam.farClipPlane=Mathf.Max(340,cam.farClipPlane);
            foreach(var layer in layers)layer.position=cam.transform.position;
            cam.useOcclusionCulling=false;RenderSettings.fog=false;
        }
        void End(Camera cam)
        {
            if(views.Count>0 && views.Peek().camera==cam)Restore();
        }
        void Restore()
        {
            var state=views.Pop();
            if(state.camera){state.camera.farClipPlane=state.far;state.camera.useOcclusionCulling=state.occlusion;}
            RenderSettings.fog=state.fog;
            var parentView=views.Count==0?null:views.Peek().camera;
            foreach(var layer in layers)layer.position=parentView?parentView.transform.position:origin;
        }
    }
}
