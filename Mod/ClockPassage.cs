using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        ClockPassage passage;
        static readonly Vector3 ClockFace = new(4.5f, -25.17f, 17.10f);
        internal static Vector3 ClockGate(int index) => new(4.5f, -25.52f, 6.12f + index * 2.49f);

        // Older hosts still have the stop rail. Only they need the optical view.
        sealed class ClockPassage
        {
            const float Radius = 1.43f;
            const int Rings = 16;
            readonly Camera lens;
            readonly MeshRenderer face, rim;
            internal static readonly Vector3 Iris = ClockFace - Vector3.forward*.73f;
            readonly List<MeshRenderer> hidden = new();
            readonly Transform[] gears = new Transform[Rings];
            readonly float[] strike = { -10, -10, -10 };
            readonly bool[] armed = new bool[3];
            readonly Vector3[] corners = new Vector3[4];
            readonly Plane[] planes = new Plane[6];
            RenderTexture image;
            float lastTime = -1;
            internal float Open { get; private set; }

            internal ClockPassage(Places room, Vector3 lip)
            {
                const int sides = 96;
                var points = new Vector3[sides+1];
                var uv = new Vector2[sides+1];
                var triangles = new int[sides*3];
                uv[0] = Vector2.one*.5f;
                for (int i=0; i<sides; i++)
                {
                    float a = 2*Mathf.PI*i/sides;
                    var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    points[i+1] = v*Radius;
                    uv[i+1] = uv[0]+v*.5f;
                    triangles[3*i+1] = 1+(i+1)%sides;
                    triangles[3*i+2] = 1+i;
                }
                face = room.Pane("The thirteenth hour",new Mesh {
                    name="Clock iris", vertices=points, uv=uv, triangles=triangles });
                face.transform.localPosition = lip+Iris;
                face.forceRenderingOff = true;
                room.below.Add(face);
                rim = room.ArtPart(room.doorFrame,"Escapement bezel","gear").GetComponent<MeshRenderer>();
                rim.transform.localPosition = face.transform.localPosition;
                rim.forceRenderingOff = true;
                room.below.Add(rim);
                lens = room.Lens("Beyond the escapement",0,LibraryLayer);

                Transform Piece(string id)
                {
                    var item = room.ArtPart(room.doorFrame,"Clock reflection",id);
                    item.gameObject.layer = LibraryLayer;
                    var r = item.GetComponent<MeshRenderer>();
                    r.forceRenderingOff = true;
                    hidden.Add(r);
                    return item;
                }
                for (int i=0; i<Rings; i++) gears[i] = Piece("gear");
                var sky = Piece("clockSky");
                sky.localPosition = lip+Iris+new Vector3(0,32,16);
                sky.GetComponent<MeshRenderer>().sharedMaterial = room.wellSky.Background;
            }

            // At arm's length only a small fraction of the dial is visible.
            // Spend the render texture on that fraction while keeping the
            // physical plane and the perspective centre fixed.
            void FitView(Camera camera, Vector3 offset, float r, float d)
            {
                var lo = new Vector2(-r,-r);
                var hi = new Vector2(r,r);
                if (d < 2*r)
                {
                    camera.CalculateFrustumCorners(new Rect(0,0,1,1),1,Camera.MonoOrStereoscopicEye.Mono,corners);
                    var fromCamera = Quaternion.Inverse(lens.transform.rotation)*camera.transform.rotation;
                    var a=hi;
                    var b=lo;
                    foreach (var corner in corners)
                    {
                        var ray = fromCamera*corner;
                        if (ray.z<=.001f) { a=lo; b=hi; break; }
                        Vector2 point = offset+ray*(d/ray.z);
                        a=Vector2.Min(a,point);
                        b=Vector2.Max(b,point);
                    }
                    var pad = Vector2.one*.012f;
                    lo=Vector2.Max(lo,a-pad);
                    hi=Vector2.Min(hi,b+pad);
                }
                var span = hi-lo;
                var material = face.sharedMaterial;
                material.mainTextureScale = new Vector2(2*r/span.x,2*r/span.y);
                material.mainTextureOffset = new Vector2((-r-lo.x)/span.x,(-r-lo.y)/span.y);
                lens.projectionMatrix = Matrix4x4.Frustum(lo.x-offset.x,hi.x-offset.x,
                    lo.y-offset.y,hi.y-offset.y,d,d+52);
            }

            internal float Flash(int gate, float seconds) =>
                Mathf.Clamp01(1-(seconds-strike[gate])/.78f);

            internal bool Active(int gate) => armed[gate];

            internal void Draw(Places room, Camera camera, Vector3 eye, float t, float clock)
            {
                face.forceRenderingOff = rim.forceRenderingOff = true;
                var offset = eye-Iris;
                float dt = t-lastTime;
                bool continuous = lastTime>=0 && dt>=0 && dt<.5f;
                lastTime = t;
                bool onBridge = Mathf.Abs(offset.x)<2.8f && Mathf.Abs(offset.y)<3.5f &&
                                eye.z>4.8f && eye.z<17;
                for (int i=0; i<3; i++)
                {
                    float z = eye.z-ClockGate(i).z;
                    if (!onBridge || !continuous || z<-.35f)
                    {
                        armed[i] = false;
                        strike[i] = -10;
                    }
                    if (onBridge && !armed[i] && z>=0)
                    {
                        armed[i] = true;
                        if (continuous && z<1.3f)
                        {
                            strike[i] = t;
                            room.libraryAcoustics?.Chime(i);
                        }
                    }
                }

                // Open through the last ring. The passage remains visible
                // while backing away, even if the player looks behind them.
                float target = armed[2] ? 1 : 0;
                Open = continuous && onBridge ? Mathf.MoveTowards(Open,target,dt*1.3f) : target;
                if (LibraryGravity.TunnelEnabled)
                {
                    // Also open from the back and outrun a sprint through the third ring.
                    if (LibraryGravity.Wheel(eye) || (onBridge && eye.z>=14.5f)) Open=1;
                    else if(onBridge) Open=Mathf.Max(Open,Mathf.InverseLerp(11.1f,14.5f,eye.z));
                    room.windRose.localScale=Vector3.one;
                    return;
                }
                float d = -offset.z;
                room.windRose.localScale = Vector3.one*Mathf.Max(.001f,1-Open);
                if (Open<=.01f || d<.045f) return;
                float scale = Mathf.SmoothStep(0,1,Open);
                face.transform.localScale = Vector3.one*scale;
                GeometryUtility.CalculateFrustumPlanes(camera,planes);
                if (!GeometryUtility.TestPlanesAABB(planes,face.bounds)) return;

                if (!image) image = room.ViewTexture(lens,face,1024,1024);
                float r = Radius*scale;
                lens.transform.localPosition = face.transform.localPosition+offset;
                lens.nearClipPlane = d;
                lens.farClipPlane = d+52;
                FitView(camera,offset,r,d);
                // Gate spacing compresses as you climb. A drifting axis draws
                // a spiral which straightens when viewed from the jump apex.
                float lift = Mathf.InverseLerp(-25.45f,-23.95f,eye.y);
                for (int i=0; i<Rings; i++)
                {
                    float a = clock*.49f+i*.51f;
                    float radius = Mathf.Min(i*.115f,.84f)*(1-lift);
                    var g = gears[i];
                    g.localPosition = face.transform.localPosition +
                        new Vector3(radius*Mathf.Cos(a),radius*Mathf.Sin(a),.2f+i*(1.42f-.64f*lift));
                    g.localScale = Vector3.one*(.62f+.041f*i);
                    g.localRotation = Quaternion.Euler(0,0,i*16+clock*(i%2==0 ? 15 : -12));
                }
                foreach (var r0 in hidden) r0.forceRenderingOff = false;
                try { lens.Render(); }
                finally { foreach (var r0 in hidden) r0.forceRenderingOff = true; }
                rim.transform.localScale = Vector3.one*(scale*.67f);
                rim.transform.localRotation = Quaternion.Euler(0,0,clock*9);
                face.forceRenderingOff = rim.forceRenderingOff = false;
            }
        }
    }
}
