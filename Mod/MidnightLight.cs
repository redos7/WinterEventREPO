using System;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed partial class Midnight
        {
            static readonly int Feet = Shader.PropertyToID("_ClockFeet");
            static readonly int ChimeShow = Shader.PropertyToID("_ChimeShow");
            static readonly int ChimeOrigin = Shader.PropertyToID("_ChimeOrigin");
            static readonly int ChimeBurst = Shader.PropertyToID("_ChimeBurst");
            static readonly int ChimeHue = Shader.PropertyToID("_ChimeHue");
            readonly Vector4[] shadows = new Vector4[8];
            Camera reflection;
            RenderTexture silver;
            bool silvered, drawing, registered, mirrorFailed;
            int reflectedAt = -1;

            void LightDial()
            {
                silvered = bark.shader.name == "StarlightCabaret/ClockEnamel";
                if (silvered) bark.SetVector("_DialOrigin", root.position);
                lantern = Node(root,"Brass lantern",new Vector3(-2.4f,2.8f,-11.2f)).gameObject.AddComponent<Light>();
                lantern.type = LightType.Point; lantern.shadows = LightShadows.None;
                lantern.range = 22; lantern.color = new Color(1,.82f,.64f);
                var rim = Node(root,"Moon behind the spires",new Vector3(4,6,6)).gameObject.AddComponent<Light>();
                rim.type = LightType.Point; rim.shadows = LightShadows.None;
                rim.range = 22; rim.intensity = 1.56f; rim.color = new Color(.39f,.62f,1);
            }

            void Lighting(Vector3 local, float turn, float hit, float bloom)
            {
                Shader.SetGlobalVector(ChimeShow,new Vector4(bloom,turn,1,hit));
                Shader.SetGlobalVector(ChimeOrigin, root.position);
                Shader.SetGlobalVector(ChimeBurst, points.Burst);
                Shader.SetGlobalVector(ChimeHue, points.Hue);
                if (!silvered) return;
                // Keep a small, fixed budget. The local guest and the closest
                // silhouettes win, even in a packed group around midnight.
                int used=0;
                void Add(Vector3 pos)
                {
                    float high = Mathf.Max(0,pos.y);
                    if (high>2.5f) return;
                    float d=(pos-local).sqrMagnitude;
                    int n=used;
                    while (n>0 && shadows[n-1].y>d)
                    {
                        if (n<shadows.Length) shadows[n]=shadows[n-1];
                        n--;
                    }
                    if (n>=shadows.Length) return;
                    shadows[n]=new Vector4(pos.x,d,pos.z,1/(1+high*1.3f));
                    if (used<shadows.Length) used++;
                }
                // The controller origin is 45 cm above the soles.
                Add(local - Vector3.up*.45f);
                if (NativeCabaretClient.Guests is { } guests)
                    foreach (var g in guests.Values)
                        if (g && g.gameObject.activeInHierarchy && InMidnight(g.transform.position))
                            Add(root.InverseTransformPoint(g.transform.position)-Vector3.up*.45f);
                for (int i=used; i<shadows.Length; i++) shadows[i]=Vector4.zero;
                bark.SetVectorArray(Feet,shadows);
                if (!registered && !mirrorFailed)
                {
                    Camera.onPreCull += Mirror;
                    registered = true;
                }
            }

            void Dark()
            {
                if (registered) Camera.onPreCull -= Mirror;
                registered=false;
                Shader.SetGlobalVector(ChimeShow,Vector4.zero);
                if (silvered && bark)
                {
                    bark.SetFloat("_Mirror",0);
                    bark.SetTexture("_Reflection",null);
                }
                if (reflection) reflection.targetTexture=null;
                if (silver) { silver.Release(); Destroy(silver); }
                silver=null;
                reflectedAt=-1;
            }

            // One low-resolution, mipmapped reflection for the whole enamel face.
            // A plane just above the dial rejects the reverse side of the floor
            // and all the buildings below it. No scene-wide probe or sky changes.
            void Mirror(Camera eye)
            {
                if (drawing || !Ready || !Inside || !root || !eye || eye!=Camera.main ||
                    reflectedAt==Time.frameCount || eye.transform.position.y<=root.position.y+.09f) return;
                if (eye.transform.forward.y > .67f) return;
                bool old = GL.invertCulling;
                drawing=true;
                try
                {
                    if (!reflection)
                    {
                        reflection=Node(root,"Enamel reflection",Vector3.zero).gameObject.AddComponent<Camera>();
                        reflection.enabled=false;
                    }
                    if (!silver || !silver.IsCreated())
                    {
                        int w=Mathf.Clamp(eye.pixelWidth/2,400,896);
                        int h=Mathf.Clamp(Mathf.RoundToInt(w/eye.aspect),224,768);
                        if (silver) Destroy(silver);
                        silver=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32)
                        {
                            name="Clock enamel", useMipMap=true, autoGenerateMips=true,
                            filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Clamp
                        };
                        if (!silver.Create()) throw new InvalidOperationException("Render texture unavailable");
                    }
                    reflectedAt=Time.frameCount;
                    var c=reflection;
                    c.enabled=false;
                    c.cullingMask=eye.cullingMask;
                    c.clearFlags=CameraClearFlags.SolidColor;
                    c.backgroundColor=new Color(.03f,.056f,.14f);
                    c.allowMSAA=false; c.allowHDR=false; c.useOcclusionCulling=false;
                    c.nearClipPlane=eye.nearClipPlane;
                    c.farClipPlane=Mathf.Min(115,eye.farClipPlane);
                    c.fieldOfView=eye.fieldOfView; c.aspect=eye.aspect;
                    c.targetTexture=silver;
                    var plane=root.position+Vector3.up*.013f;
                    var flip=Matrix4x4.identity;
                    flip.m11=-1; flip.m13=2*plane.y;
                    var tr=eye.transform;
                    c.transform.SetPositionAndRotation(flip.MultiplyPoint3x4(tr.position),
                        Quaternion.LookRotation(flip.MultiplyVector(tr.forward),-flip.MultiplyVector(tr.up)));
                    var view=eye.worldToCameraMatrix*flip;
                    c.worldToCameraMatrix=view;
                    var n=view.MultiplyVector(Vector3.up).normalized;
                    var p=view.MultiplyPoint3x4(plane+Vector3.up*.05f);
                    c.projectionMatrix=eye.projectionMatrix;
                    c.projectionMatrix=c.CalculateObliqueMatrix(new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,p)));
                    bark.SetTexture("_Reflection",null);
                    bark.SetFloat("_Mirror",0);
                    GL.invertCulling=!old;
                    c.Render();
                    bark.SetTexture("_Reflection",silver);
                    bark.SetFloat("_Mirror",1);
                }
                catch (Exception ex)
                {
                    mirrorFailed=true;
                    Dark();
                    Debug.LogWarning("[Starlight Cabaret] Clock reflections: "+ex.Message);
                }
                finally { GL.invertCulling=old; drawing=false; }
            }
        }
    }
}
