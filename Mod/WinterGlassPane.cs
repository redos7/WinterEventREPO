using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The room seen through the glass, from a second camera in the real globe that moves an eighteenth as fast.
        // Measured with 59 guests in the room (1080p, full graphics): all of them drawn whole took 7-9 ms a frame. So the
        // twelve nearest are the guests themselves and the rest one light mesh, nothing out there casts a shadow, and the
        // estate behind the room's walls is off. All of that is switched once, when it changes, and not every frame: +1 ms.
        sealed partial class Town
        {
            const int Giants = 12;
            Camera lens;
            RenderTexture view;
            Material pane;
            MeshRenderer glass, outlook;
            float farPlane;
            bool looking, rendering;
            Light glow, over; // what the globe gives the faces that look into it, and a lamp above them: for the lens alone

            void BuildPane()
            {
                var shader = FestiveShaders.Find("StarlightCabaret/WinterPane", null);
                pane = shader ? new Material(shader) : new Material(Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default"));
                pane.name = "Glass from within"; made.Add(pane);
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(ball.GetComponent<Collider>());
                ball.name = "Glass from within";
                ball.transform.SetParent(root, false);
                ball.transform.localScale = Vector3.one * (2 * GlobeGlass.Radius);
                // Seen from inside only, whatever the shader.
                var mesh = Instantiate(ball.GetComponent<MeshFilter>().sharedMesh); made.Add(mesh);
                if (!shader) { var t = mesh.triangles; Array.Reverse(t); mesh.triangles = t; }
                ball.GetComponent<MeshFilter>().sharedMesh = mesh;
                glass = ball.GetComponent<MeshRenderer>();
                glass.sharedMaterial = pane; glass.shadowCastingMode = ShadowCastingMode.Off; glass.receiveShadows = false;
                // The low door shows where it leads: the same view, in its frame.
                var door = plan["door"];
                float w = (float)door[3] / GlassScale, h = (float)door[4] / GlassScale;
                var sheet = new Mesh { name = "Way out" }; made.Add(sheet);
                sheet.vertices = new[] { new Vector3(-w / 2, 0, 0), new Vector3(-w / 2, h, 0), new Vector3(w / 2, h, 0), new Vector3(w / 2, 0, 0) };
                sheet.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                sheet.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                var go = new GameObject("Way out"); go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3((float)door[0], (float)door[1], (float)door[2]) / GlassScale + new Vector3(0, 0, -.004f);
                go.AddComponent<MeshFilter>().sharedMesh = sheet;
                outlook = go.AddComponent<MeshRenderer>();
                var through = new Material(pane); through.name = "Way out"; made.Add(through);
                if (through.HasProperty("_Frost")) { through.SetFloat("_Frost", 0); if (through.HasProperty("_Thick")) through.SetFloat("_Thick", 0); through.SetFloat("_Bend", 0); through.SetFloat("_Cull", 0); }
                outlook.sharedMaterial = through; outlook.shadowCastingMode = ShadowCastingMode.Off;
                var eye = new GameObject("Lens in the globe"); eye.transform.SetParent(room.transform, false); made.Add(eye);
                lens = eye.AddComponent<Camera>();
                lens.enabled = false;
                lens.clearFlags = CameraClearFlags.SolidColor;
                lens.backgroundColor = new Color(.02f, .03f, .07f);
                lens.allowHDR = lens.allowMSAA = lens.useOcclusionCulling = false;
                lens.nearClipPlane = .003f; lens.farClipPlane = 16;
                Light Aid(string name, Vector3 at, Color tint, float power, float range)
                {
                    var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(eye.transform.parent, false); l.transform.localPosition = GlobeAt + at; made.Add(l.gameObject);
                    l.type = LightType.Point; l.color = tint; l.intensity = power; l.range = range; l.shadows = LightShadows.None; l.enabled = false; return l;
                }
                glow = Aid("The globe on their faces", new Vector3(0, .10f, 0), new Color(1, .80f, .56f), 1.55f, 3.6f);
                over = Aid("Lamp over the globe", new Vector3(.5f, 1.55f, 1.3f), new Color(.86f, .90f, 1), 1.05f, 6.5f);
                // The lamps before the door, the star, the two windows and the train's own: the glass gives them back.
                var give = new[] { new Vector3(-.24f, .355f, .481f), new Vector3(.054f, .355f, .481f), new Vector3(-.585f, .92f, .29f), new Vector3(-.277f, .364f, .25f), new Vector3(.051f, .364f, .25f), new Vector3(.35f, .318f, .12f), new Vector3(.164f, .873f, .11f), new Vector3(-.353f, .245f, .52f) };
                var lampAt = new Vector4[8]; var lampGlow = new Vector4[8];
                for (int i = 0; i < 8; i++) { lampAt[i] = CabaretPlugin.Origin + GlassAt + GlassScale * (give[i] + new Vector3(0, GlassFloor, 0)); lampAt[i].w = 1; float k = i < 3 ? 1 : .55f; lampGlow[i] = new Vector4(1, .74f, .40f, 0) * k; }
                pane.SetVectorArray("_PaneLamp", lampAt); pane.SetVectorArray("_PaneGlow", lampGlow);
            }

            static readonly int PaneView = Shader.PropertyToID("_PaneView");
            void Before(Camera cam)
            {
                if (rendering || !Inside || !ready || !lens || cam != Camera.main) return;
                farPlane = cam.farClipPlane; looking = true;
                cam.farClipPlane = 60; // the estate is two hundred metres off
                int w = cam.pixelWidth, h = cam.pixelHeight;
                if (!view || view.width != w || view.height != h)
                {
                    if (view) { view.Release(); Destroy(view); }
                    view = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "The room outside", wrapMode = TextureWrapMode.Clamp };
                    made.Add(view);
                    lens.targetTexture = view;
                    pane.mainTexture = outlook.sharedMaterial.mainTexture = view;
                }
                lens.renderingPath = cam.renderingPath;
                lens.cullingMask = cam.cullingMask;
                lens.fieldOfView = cam.fieldOfView; lens.aspect = cam.aspect;
                Vector3 globe = CabaretPlugin.Origin + GlobeAt, middle = CabaretPlugin.Origin + GlassAt;
                lens.transform.SetPositionAndRotation(globe + (cam.transform.position - middle) / GlassScale, cam.transform.rotation);
                var shadows = QualitySettings.shadows;
                QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
                rendering = true; glow.enabled = over.enabled = true;
                try { lens.Render(); }
                finally { rendering = false; glow.enabled = over.enabled = false; QualitySettings.shadows = shadows; }
                var back = lens.projectionMatrix * lens.worldToCameraMatrix * Matrix4x4.TRS(globe, Quaternion.identity, Vector3.one / GlassScale) * Matrix4x4.Translate(-middle);
                pane.SetMatrix(PaneView, back); outlook.sharedMaterial.SetMatrix(PaneView, back);
            }
            void After(Camera cam)
            {
                if (!looking || cam != Camera.main) return;
                looking = false; cam.farClipPlane = farPlane;
            }

            // ---- what is not drawn out there while one is in here
            readonly List<Renderer> hushed = new(), found = new();
            readonly List<Light> dark = new();
            readonly List<Transform> branches = new();
            int nextBranch;
            bool hushing;
            static Bounds RoomBox => new(CabaretPlugin.Origin + new Vector3(0, 1.75f, -38.5f), new Vector3(8.5f, 4.4f, 6.5f));
            void Hush()
            {
                branches.Clear(); nextBranch = 0; hushing = true;
                var estate = room.estate != null && room.estate.Root ? room.estate.Root.transform : room.transform;
                foreach (Transform t in estate) if (!(root && t == root)) branches.Add(t);
                if (estate != room.transform && !room.transform.IsChildOf(estate)) foreach (Transform t in room.transform) if (t != root) branches.Add(t);
            }
            void HushSome()
            {
                if (!hushing) return;
                var box = RoomBox;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (nextBranch < branches.Count && watch.Elapsed.TotalMilliseconds < 1.2)
                {
                    var branch = branches[nextBranch++];
                    if (!branch || branch == root || made.Contains(branch.gameObject)) continue; // the town's own snow and steam
                    if (branch.name.StartsWith("Native ", StringComparison.Ordinal) && branch.GetComponentInChildren<NativeGuestView>(true)) continue;
                    if (branch == room.transform) { foreach (Transform t in branch) if (t != root) branches.Add(t); continue; }
                    branch.GetComponentsInChildren(false, found);
                    foreach (var r in found)
                    {
                        if (!r || !r.enabled || r.forceRenderingOff || (root && r.transform.IsChildOf(root)) || r.GetComponentInParent<NativeGuestView>()) continue;
                        var b = r.bounds;
                        if (b.Intersects(box) && b.size.x < 30 && b.size.z < 30 && !InGlobe(r, b)) continue;
                        r.forceRenderingOff = true; hushed.Add(r);
                    }
                    found.Clear();
                    foreach (var l in branch.GetComponentsInChildren<Light>(false))
                        if (l.enabled && l.type != LightType.Directional && !(root && l.transform.IsChildOf(root)) && box.SqrDistance(l.transform.position) > l.range * l.range) { l.enabled = false; dark.Add(l); }
                }
                if (nextBranch >= branches.Count) hushing = false;
            }
            // The eye is in the globe: its glass, its snow and the small town are round it.
            static bool InGlobe(Renderer r, Bounds b) =>
                (r.transform.position - CabaretPlugin.Origin - GlobeAt).sqrMagnitude < 1.3f * 1.3f && b.size.x < 2.7f && r.name != "Gilt collar";
            void Wake()
            {
                hushing = false;
                foreach (var r in hushed) if (r) r.forceRenderingOff = false;
                hushed.Clear();
                foreach (var l in dark) if (l) l.enabled = true;
                dark.Clear();
                Whole();
            }

            // ---- the guests outside: the nearest whole, the others light
            readonly Dictionary<int, List<Renderer>> plain = new();
            readonly List<(float far, int actor, NativeGuestView guest)> order = new();
            readonly HashSet<int> light = new();
            float sortAt;
            void Sort()
            {
                if (Time.unscaledTime < sortAt) return;
                sortAt = Time.unscaledTime + .35f;
                order.Clear(); light.Clear();
                var guests = NativeCabaretClient.Guests; var eye = Camera.main;
                if (guests == null || !eye) return;
                Vector3 globe = CabaretPlugin.Origin + GlobeAt, at = globe + (eye.transform.position - CabaretPlugin.Origin - GlassAt) / GlassScale;
                foreach (var pair in guests)
                {
                    var g = pair.Value;
                    if (!g || !g.gameObject.activeInHierarchy || BehindGlass(g.transform.position)) continue;
                    var d = g.transform.position + Vector3.up - at;
                    float ahead = Vector3.Dot(d.normalized, eye.transform.forward);
                    float far = (g.transform.position - globe).magnitude;
                    // Already whole: a little nearer than it is, or two at the edge would change places all the time.
                    order.Add((far + (ahead < .1f ? 6 : 0) - (plain.ContainsKey(pair.Key) ? 0 : .5f), pair.Key, g));
                }
                order.Sort((a, b) => a.far.CompareTo(b.far));
                for (int i = 0; i < order.Count; i++)
                {
                    var (_, actor, guest) = order[i];
                    bool near = (guest.transform.position - globe).sqrMagnitude < 9 * 9;
                    if (i < Giants && near) { Whole(actor); continue; }
                    if (near) light.Add(actor);
                    if (plain.ContainsKey(actor)) continue;
                    var off = new List<Renderer>();
                    foreach (var r in guest.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; off.Add(r); }
                    plain[actor] = off;
                }
            }
            void Whole(int actor)
            {
                if (!plain.TryGetValue(actor, out var off)) return;
                foreach (var r in off) if (r) r.forceRenderingOff = false;
                plain.Remove(actor);
            }
            void Whole()
            {
                foreach (var off in plain.Values) foreach (var r in off) if (r) r.forceRenderingOff = false;
                plain.Clear(); light.Clear();
            }
        }
    }
}
