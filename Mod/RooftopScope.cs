using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // A dedicated lens sees the live estate and the sky from the end of the tube.
        // The player's camera, FOV, cursor, input settings and avatar remain untouched.
        sealed class Spyglass
        {
            internal Camera Camera;
            internal RenderTexture View;
            internal Canvas Overlay;
            internal TextMeshProUGUI Help, Status;
            internal RawImage Sighting;
            internal string ExitHelp, TraceHelp;
            internal (KeyCode key, bool pad, InputDeviceType device, string binding) Controls;
            internal bool Console, Reference, Follow, Owl;
            internal float Sighted, RetryAt, North;
            internal bool Framing;
            internal Vector3 LastView;
            internal Vector3 Previous;
            internal float Bearing, Elevation, Fov;
            internal int Frame;
            internal bool Open => Overlay && Overlay.gameObject.activeSelf;
        }

        Spyglass scope;
        /// The telescope, the planets, the owl's flight or a paper to read has the player's eyes.
        internal static bool LensOpen => instance && instance.scope != null && instance.scope.Open;
        internal static bool AtScope => LensOpen || instance && instance.readingPanel && instance.readingPanel.activeSelf;
        float lastSight = -30;
        const float ChartHold = 1.05f;
        static string ScopeExit(KeyCode key) => (Pad.On ? Pad.LensWord("buttonEast") : key.ToString()) + L.T(" — отойти");

        // A player can change controls without stepping away. Refresh before ReadStars
        // adds its contextual guidance, and always on entry to a different viewer.
        void ScopeFrame(KeyCode? openedWith = null)
        {
            scope.Frame = Time.frameCount;
            var key = openedWith ?? CabaretPlugin.UseKey;
            bool pad = Pad.On;
            var controls = (key, pad, pad ? Pad.Kind : default, pad ? Pad.Binding(InputKey.Interact) : null);
            if (!openedWith.HasValue && scope.Controls == controls) return;
            scope.Controls = controls;
            string help = ScopeExit(key);
            if (scope.Console)
            {
                if (!pad && ((key>=KeyCode.Alpha1 && key<=KeyCode.Alpha4) || (key>=KeyCode.Keypad1 && key<=KeyCode.Keypad4)))
                    help = L.T("     Esc — отойти").TrimStart();
                help = (pad ? L.F("← Лёд    ↑ Кольцо    → Луна    {0} Карта    ", Pad.Word("buttonNorth")) :
                    L.T("1 Лёд    2 Кольцо    3 Луна    4 Карта    ")) + help;
            }
            else if (!scope.Owl && !scope.Follow)
            {
                help = (pad ? L.T("Правый стик — обзор     ")+Pad.LensWord("leftTrigger")+"/"+Pad.LensWord("rightTrigger")+L.T(" — зум     ") :
                    L.T("Мышь — обзор     Колесо — зум     ")) + help;
                scope.ExitHelp = help;
                scope.TraceHelp = Pad.Say(key.ToString(),PadKey.Use)+L.T(" — соединить");
            }
            if (scope.Help) scope.Help.text = help;
        }

        void OpenScope(Transform eye, KeyCode key)
        {
            if (scope == null) scope = MakeScope();
            scope.Follow = scope.Console = scope.Reference = false;
            scope.Sighted = scope.RetryAt = Time.unscaledTime;
            scope.Previous = eye.eulerAngles;
            var axis = transform.TransformDirection(rooftop.Aim);
            scope.North = scope.Bearing = Mathf.Atan2(axis.x, axis.z)*Mathf.Rad2Deg;
            scope.Elevation = 25;
            scope.Fov = 29;
            ScopeFrame(key);
            RecordSky();
            ReadStars(false);
            scope.Overlay.gameObject.SetActive(true);
            if (Time.unscaledTime - lastSight > 12)
            {
                lastSight = Time.unscaledTime;
                NightSky.RoofMeteor();
            }
        }

        void ControlScope(Transform eye, Vector3 body, bool pressed)
        {
            if (WorldKeys.Down(KeyCode.Escape) || (body-rooftop.Eyepiece).sqrMagnitude > 4)
            {
                CloseScope();
                return;
            }
            ScopeFrame();
            var look = eye.eulerAngles;
            float scroll = Input.mouseScrollDelta.y;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (Mathf.Abs(scroll)<.01f && mouse!=null) scroll = mouse.scroll.ReadValue().y;
            float zoom = Mathf.Sign(scroll) * (Mathf.Abs(scroll) > .01f ? 1 : 0);
            if (WorldKeys.Held(KeyCode.Equals) || WorldKeys.Held(KeyCode.KeypadPlus)) zoom += 7*Time.unscaledDeltaTime;
            if (WorldKeys.Held(KeyCode.Minus) || WorldKeys.Held(KeyCode.KeypadMinus)) zoom -= 7*Time.unscaledDeltaTime;
            zoom += 7*Pad.Zoom*Time.unscaledDeltaTime;
            float yaw=Mathf.DeltaAngle(scope.Previous.y,look.y);
            float pitch=-Mathf.DeltaAngle(scope.Previous.x,look.x);
            if (Mathf.Abs(yaw)+Mathf.Abs(pitch)>.45f || zoom!=0) scope.Framing=false;
            if (scope.Framing) FrameOwl();
            else AimScope(yaw,pitch,zoom);
            scope.Previous = look;
            RecordSky();
            if (!ReadStars(pressed) && pressed) CloseScope();
        }

        void RecordSky()
        {
            bool steady = Mathf.Abs(Mathf.DeltaAngle(scope.North, scope.Bearing))<3.5f &&
                Mathf.Abs(scope.Elevation-25)<3.5f && scope.Fov>=28;
            float t = Time.unscaledTime;
            if (!steady) scope.Sighted = t;
            float held = Mathf.Clamp01((t - scope.Sighted) / ChartHold);
            if (steady && Observed==0 && held >= 1 && t >= scope.RetryAt)
            {
                SetChart(0,puzzle.Start);
                // Keep the mark full while the room acknowledges the sighting.
                scope.RetryAt = t + ChartHold;
            }
            bool saved = Observed!=0;
            scope.Sighting.enabled = steady && !saved;
            if (scope.Sighting.enabled) scope.Sighting.rectTransform.sizeDelta = new Vector2(184 * held, 3);
            if (scope.Status) scope.Status.text = saved ? L.T("Карта неба сохранена для всех") :
                steady ? L.T("Удерживайте планеты в поле зрения") : L.T("Верните планеты в центр и уменьшите зум");
        }

        void AimScope(float yaw, float pitch, float zoom)
        {
            scope.Fov = Mathf.Clamp(scope.Fov * Mathf.Pow(.82f,zoom), 7, 36);
            float sensitivity = scope.Fov/42;
            scope.Bearing += yaw*sensitivity;
            scope.Elevation = Mathf.Clamp(scope.Elevation+pitch*sensitivity,-22,77);
        }

        void LateUpdate()
        {
            if (scope == null || !scope.Open) return;
            // Losing focus, opening another UI, being carried away or spectating
            // stops the interaction tick even when the venue remains visible. Allow
            // either ordering of the plugin and place LateUpdate callbacks.
            if (!estate.Visible || !Camera.main || Time.frameCount - scope.Frame > 1) { CloseScope(); return; }
            var lens = scope.Camera;
            lens.CopyFrom(Camera.main);
            lens.enabled = false;
            lens.targetTexture = scope.View;
            lens.rect = new Rect(0,0,1,1);
            lens.aspect = 1;
            lens.cullingMask &= ~(1<<5);
            if (scope.Owl) { RenderOwl(lens); return; }
            if (scope.Follow) { RenderTrain(lens); return; }
            if (scope.Console && !scope.Reference)
            {
                // Crop the near side of the model so a visitor standing at
                // the controls can never block another player's view.
                lens.fieldOfView = 52;
                lens.nearClipPlane = 2.2f;
                lens.transform.SetPositionAndRotation(puzzle.Model.TransformPoint(Vector3.back*2.5f),puzzle.Model.rotation);
                lens.Render();
                return;
            }
            var axis = transform.TransformDirection(rooftop.Aim);
            float north = Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg;
            var sky = Quaternion.Euler(-25,north,0);
            var start = transform.TransformPoint(rooftop.Eyepiece+rooftop.Aim*1.992f);
            lens.fieldOfView = scope.Reference ? 29 : scope.Fov;
            lens.nearClipPlane = .09f;
            lens.transform.SetPositionAndRotation(start,scope.Reference ? sky : Quaternion.Euler(-scope.Elevation,scope.Bearing,0));
            var chart = puzzle.Chart;
            chart.SetPositionAndRotation(start+sky*Vector3.forward*24,sky);
            chart.localScale = Vector3.one*5.1f;
            chart.gameObject.SetActive(true);
            try
            {
                if (!scope.Reference && OwlReply!=0) RenderOwlChart(start);
                lens.Render();
            }
            finally
            {
                chart.gameObject.SetActive(false);
                if (ink!=null) ink.Root.gameObject.SetActive(false);
            }
        }

        void CloseScope()
        {
            if (scope != null) scope.Owl=scope.Framing=false;
            if (scope != null && scope.Open)
            {
                scope.Sighting.enabled = false;
                scope.Overlay.gameObject.SetActive(false);
            }
        }

        void OnDisable()
        {
            Read(null);
            CloseScope();
            RestoreFlightCamera(air.Lens);
        }

        Spyglass MakeScope()
        {
            var tube = new GameObject("Winterglass objective");
            tube.transform.SetParent(transform,false);
            // Use the same sky pass as the estate's live projector.
            tube.AddComponent<StageBroadcastCamera>();
            var lens = tube.AddComponent<Camera>();
            lens.enabled = false;
            var view = new RenderTexture(1024,1024,24,RenderTextureFormat.ARGB32) {
                name = "Rooftop sky", antiAliasing = 1, wrapMode = TextureWrapMode.Clamp
            };
            owned.Add(view);
            var overlay = new GameObject("Brass spyglass", typeof(RectTransform), typeof(Canvas));
            owned.Add(overlay);
            overlay.SetActive(false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31900;
            var scaler = overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000,1000);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            RawImage Layer(string name, Texture texture, float diameter)
            {
                var go = new GameObject(name,typeof(RectTransform),typeof(RawImage));
                go.transform.SetParent(overlay.transform,false);
                var image = go.GetComponent<RawImage>();
                image.texture = texture;
                image.rectTransform.sizeDelta = Vector2.one * diameter;
                image.raycastTarget = false;
                return image;
            }
            var black = Layer("Hood",Texture2D.whiteTexture,0);
            black.rectTransform.anchorMin = Vector2.zero;
            black.rectTransform.anchorMax = Vector2.one;
            black.color = new Color32(5,10,17,255);
            // Leave a strip of dark hood between the brass and each caption.
            Layer("View",view,900);
            Layer("Brass reticle",Engraving(),900);
            var sighting = Layer("Star chart exposure", Texture2D.whiteTexture, 0);
            sighting.rectTransform.anchoredPosition = new Vector2(0,450);
            sighting.color = new Color32(239,194,109,255);
            sighting.enabled = false;
            TextMeshProUGUI caption = null;
            if (font)
            {
                var label = new GameObject("Lens controls",typeof(RectTransform),typeof(TextMeshProUGUI));
                label.transform.SetParent(overlay.transform,false);
                caption = label.GetComponent<TextMeshProUGUI>();
                caption.font = font;
                caption.color = new Color32(244,213,152,255);
                caption.fontSize = 27;
                caption.alignment = TextAlignmentOptions.Center;
                caption.rectTransform.sizeDelta = new Vector2(990,48);
                caption.rectTransform.anchoredPosition = new Vector2(0,-472);
                caption.raycastTarget = false;
            }
            var status = caption ? Instantiate(caption,overlay.transform,false) : null;
            if (status) status.rectTransform.anchoredPosition = new Vector2(0,472);
            return new Spyglass { Camera=lens, View=view, Overlay=canvas, Help=caption, Status=status, Sighting=sighting };
        }

        Texture2D Engraving()
        {
            const int n=1024;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) {
                name="Brass sight", wrapMode=TextureWrapMode.Clamp
            };
            owned.Add(tex);
            var pixels = new Color32[n*n];
            Color32 brass = new Color32(225,171,85,255), black = new Color32(5,10,17,255);
            for (int j=0; j<n; ++j)
            for (int i=0; i<n; ++i)
            {
                float x=i-511.5f, y=j-511.5f, r=Mathf.Sqrt(x*x+y*y);
                Color32 ink=black;
                if (r<475)
                {
                    float vignette = Mathf.InverseLerp(327,475,r);
                    ink=new Color32(2,9,19,(byte)(195*vignette*vignette));
                    if (r>446)
                    {
                        float mark=Mathf.Atan2(y,x)*48/Mathf.PI;
                        int k=Mathf.RoundToInt(mark);
                        if (Mathf.Abs(mark-k)<.042f && r>(k%8==0 ? 446 : k%4==0 ? 455 : 463)) ink=brass;
                    }
                    if (r<75 && r>13 && Mathf.Min(Mathf.Abs(x),Mathf.Abs(y))<1.1f || Mathf.Abs(r-10)<.92f)
                        ink=new Color32(239,194,109,192);
                }
                else if (r<506)
                {
                    // Narrow turned brass rings and recessed compass screws.
                    float angle=Mathf.Atan2(y,x);
                    float sheen=.62f+.22f*Mathf.Sin(2*angle+.6f)+.11f*Mathf.Sin(5*angle);
                    float band=.79f+.21f*Mathf.Sin(1.13f*(r-475));
                    if (r<480 || r>486 && r<499 || r>502)
                    {
                        float light=Mathf.Clamp01(sheen*band+(r<477 || r>497 && r<499 ? .31f : 0));
                        ink=new Color32((byte)(74+181*light),(byte)(34+174*light),(byte)(21+109*light),255);
                    }
                    float delta=Mathf.DeltaAngle(angle*Mathf.Rad2Deg,45*Mathf.Round(angle*4/Mathf.PI));
                    float radial=r-492;
                    float distance=radial*radial+delta*delta*73;
                    if(distance<23) ink=distance<13 && Mathf.Abs(radial)>.67f ? brass : black;
                }
                pixels[j*n+i]=ink;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return tex;
        }
    }
}
