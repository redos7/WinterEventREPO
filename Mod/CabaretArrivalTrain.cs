using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed partial class CabaretArrivalTrain : MonoBehaviour
    {
        // Origins are at the rear of each drawing. The wheel contact line is 202px
        // below the top of the engine and wagon artwork.
        const float ArtScale = .286f;
        const float StationScale = .44f;
        const float ParkedWall = 24f;
        const float CruiseNose = -WagonLeft * ArtScale * .5f;
        const float WheelContactY = 202f;
        const float EngineLeft = -352f;
        const float WagonLeft = -580f;
        const float DriverDiameter = 70f;
        const float DriverSpacing = 80f;
        // The crank pin on Wheel.png is 12 px from the centre of its 64 px rim.
        const float CrankThrow = DriverDiameter * (12f / 64f);
        const float ParkedNose = -WagonLeft * ArtScale + 8f;
        const float BrakeStart = 1.48f;
        const float StopTime = 3.12f;
        const float DoorDelay = .10f;
        const float GateLoweringTime = .72f;
        static readonly int LevelState = Animator.StringToHash("Level");

        Animator animator;
        RectTransform consist, rod, approach, gateTravel, gate, viewport;
        RectTransform player, head, driver, driverHead, clerk, clerkHead;
        Image depot, signalBox, interior;
        readonly RectTransform[] wheels = new RectTransform[6];
        readonly Image[] puffs = new Image[4];
        RawImage track, forest;
        Sound whistle;
        float journeyStart, cruiseSeconds;

        internal static CabaretArrivalTrain Attach(LoadingUI screen, CabaretLoadingArt art, Image[] layers, Transform truck)
        {
            // The open side of the entrance bay shows the train before the platform wall covers it.
            var foreground = layers[(int)LoadingSprite.Foreground];
            RectTransform root = Child("Noël Express Arrival", foreground.transform.parent);
            root.gameObject.SetActive(false);
            root.SetSiblingIndex(foreground.transform.GetSiblingIndex());
            var train = root.gameObject.AddComponent<CabaretArrivalTrain>();
            try
            {
                train.animator = screen.GetComponent<Animator>();
                train.viewport = (RectTransform)screen.GetComponentInParent<Canvas>().rootCanvas.transform;
                train.player = FindPart(truck, "[PLAYER]");
                train.head = FindPart(train.player, "[PLAYER TOP]");
                train.depot = foreground;
                train.signalBox = layers[(int)LoadingSprite.Midground];
                train.Build(root, art, layers[(int)LoadingSprite.Background]);
                train.whistle = LoadWhistle(screen);
                root.gameObject.SetActive(true);
                return train;
            }
            catch
            {
                Destroy(root.gameObject);
                throw;
            }
        }

        void Build(RectTransform root, CabaretLoadingArt art, Image sky)
        {
            // Coordinates are in loading_station.svg pixels, measured from the depot sill.
            depot.rectTransform.sizeDelta = signalBox.rectTransform.sizeDelta = depot.sprite.rect.size * StationScale;
            // The open ticket counter spans y=344..385 in the facade.
            clerk = InWindow("Station semibot", depot.transform, new Vector2(622f - 563f, 282f - 385f) * StationScale,
                             new Vector2(43, 41) * StationScale, -.75f * StationScale, out clerkHead);
            sky.rectTransform.sizeDelta = sky.sprite.rect.size * .65f;
            sky.rectTransform.anchoredPosition = new Vector2(0f, 56f);
            forest = Strip("Frostline woods", root.parent, art[LoadingSprite.Forest]);
            forest.rectTransform.SetSiblingIndex(signalBox.transform.GetSiblingIndex());

            interior = Draw("Depot interior", root, art[LoadingSprite.DepotInterior],
                            new Vector2(100, 154) * StationScale, new Vector2(-50, 77) * StationScale);
            approach = Child("Depot approach", root);
            approach.pivot = new Vector2(1f, .5f);
            approach.gameObject.AddComponent<RectMask2D>();
            var trackSpace = Child("Track coordinates", approach);
            trackSpace.anchorMin = trackSpace.anchorMax = approach.pivot;
            track = Strip("Depot rails", trackSpace, art[LoadingSprite.Track]);
            for (int i = 0; i < puffs.Length; i++)
                puffs[i] = Draw("Steam " + (i + 1), trackSpace, art[LoadingSprite.Steam], new Vector2(14, 10.5f), Vector2.zero);

            consist = Child("Consist", trackSpace);
            consist.localScale = Vector3.one * ArtScale;
            // Axles line up with the fixed bearings painted on the two body sprites.
            for (int i = 0; i < 3; i++)
                wheels[i] = AddWheel("Driving wheel", EngineLeft + 58f + i * DriverSpacing, DriverDiameter, art[LoadingSprite.Wheel]);
            var carryingWheel = art[LoadingSprite.CarryingWheel];
            wheels[3] = AddWheel("Leading wheel", EngineLeft + 286, 42, carryingWheel);
            wheels[4] = AddWheel("Wagon wheel", WagonLeft + 46, 52, carryingWheel);
            wheels[5] = AddWheel("Wagon wheel", WagonLeft + 180, 52, carryingWheel);
            var wagon = art[LoadingSprite.Wagon];
            var engine = art[LoadingSprite.Engine];
            Draw("Gift wagon", consist, wagon, wagon.rect.size,
                 new Vector2(WagonLeft + wagon.rect.width / 2, WheelContactY - wagon.rect.height / 2));
            Draw("Locomotive", consist, engine, engine.rect.size,
                 new Vector2(EngineLeft + engine.rect.width / 2, WheelContactY - engine.rect.height / 2));
            BuildHolidayArt(art);
            // The driver peeks over the sill at y=106 in the 352 x 208 engine.
            driver = InWindow("Driver semibot", consist, new Vector2(EngineLeft + 69f, WheelContactY - 106f),
                              new Vector2(90, 72), 1.25f, out driverHead);
            var sideRod = art[LoadingSprite.SideRod];
            rod = Draw("Coupling rod", consist, sideRod, sideRod.rect.size, Vector2.zero).rectTransform;

            gateTravel = Child("Gate travel", root);
            gateTravel.sizeDelta = new Vector2(8, 146) * StationScale;
            gateTravel.anchoredPosition = new Vector2(-63, 73) * StationScale;
            gateTravel.gameObject.AddComponent<RectMask2D>();
            gate = Draw("Depot gate edge", gateTravel, art[LoadingSprite.DepotDoor], Vector2.zero, Vector2.zero).rectTransform;
            gate.anchorMin = Vector2.zero;
            gate.anchorMax = Vector2.one;
        }

        static RectTransform FindPart(Transform root, string name)
        {
            foreach (var part in root.GetComponentsInChildren<RectTransform>(true))
                if (part.name == name) return part;
            throw new System.InvalidOperationException("Loading character missing " + name);
        }

        RectTransform InWindow(string name, Transform parent, Vector2 sill, Vector2 size, float scale,
                               out RectTransform upper)
        {
            var window = Child(name + " window", parent);
            window.pivot = new Vector2(.5f, 0f);
            window.sizeDelta = size;
            window.anchoredPosition = sill;
            window.gameObject.AddComponent<RectMask2D>();

            // Only clone the native character. Both halves keep their original sprites,
            // material and hinge, independent of the truck's visibility and rotation.
            var bot = Instantiate(player, window, false);
            bot.name = name;
            bot.anchorMin = bot.anchorMax = window.pivot;
            bot.localScale = new Vector3(scale, Mathf.Abs(scale), 1f);
            foreach (var image in bot.GetComponentsInChildren<Image>(true)) image.raycastTarget = false;
            upper = FindPart(bot, "[PLAYER TOP]");
            return bot;
        }

        void PoseCharacters(float t)
        {
            // The native player ducks out of sight during Idle. Limit the dip so the
            // driver's eyes stay above the cab sill, even during a long load.
            float lift = Mathf.Clamp(player.localPosition.y * .5f, -11f, 1.5f);
            driver.anchoredPosition = Vector2.up * ((lift - 5f) * driver.localScale.y);
            float rise = Mathf.SmoothStep(-17f, -5f, (t - 1f) / .4f);
            clerk.anchoredPosition = Vector2.up * (rise * clerk.localScale.y);

            // Copy only the character's hinge animation. The mirrored clerk faces the train.
            driverHead.localPosition = clerkHead.localPosition = head.localPosition;
            driverHead.localRotation = clerkHead.localRotation = head.localRotation;
        }

        static RawImage Strip(string name, Transform parent, Sprite sprite)
        {
            var strip = Child(name, parent).gameObject.AddComponent<RawImage>();
            strip.texture = sprite.texture;
            strip.texture.wrapModeU = TextureWrapMode.Repeat;
            strip.raycastTarget = false;
            return strip;
        }

        // One continuous quad per strip. UVs repeat at the authored scale even on ultrawide screens.
        static void Scroll(RawImage strip, float left, float width, float centerY, float offset)
        {
            float period = strip.texture.width * .5f;
            strip.rectTransform.sizeDelta = new Vector2(width, strip.texture.height * .5f);
            strip.rectTransform.anchoredPosition = new Vector2(left + width * .5f, centerY);
            strip.uvRect = new Rect(Mathf.Repeat(offset / period, 1f), 0f, width / period, 1f);
        }

        RectTransform AddWheel(string name, float x, float diameter, Sprite sprite) =>
            Draw(name, consist, sprite, Vector2.one * diameter, new Vector2(x, diameter * .5f)).rectTransform;

        static RectTransform Child(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition3D = Vector3.zero;
            return rect;
        }

        static Image Draw(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 position)
        {
            var rect = Child(name, parent);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        void OnEnable()
        {
            journeyStart = Time.unscaledTime;
            cruiseSeconds = 0f;
            Canvas.preWillRenderCanvases += Pose;
            Pose();
        }

        void OnDisable() => Canvas.preWillRenderCanvases -= Pose;

        // Integrated speed, including a constant-speed approach and uniform braking.
        static float Travel(float seconds)
        {
            float t = Mathf.Min(seconds, StopTime);
            float braking = Mathf.Max(0f, t - BrakeStart);
            return t - braking * braking / (2f * (StopTime - BrakeStart));
        }

        void Pose()
        {
            if (!animator || !viewport || !depot) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool arriving = state.shortNameHash == LevelState;
            if (!arriving) cruiseSeconds = Time.unscaledTime - journeyStart;
            float t = arriving ? Mathf.Clamp01(state.normalizedTime) * state.length : 0f;

            // During Idle the camera follows the train. When Level starts, the camera
            // brakes first, leaving the locomotive to cover the final stretch into the shed.
            var canvas = transform.parent;
            float left = canvas.InverseTransformPoint(viewport.TransformPoint(viewport.rect.min)).x - 2f;
            float right = canvas.InverseTransformPoint(viewport.TransformPoint(viewport.rect.max)).x + 2f;
            float startWall = right + 150f; // Includes the signal box to the left of the depot.
            float distance = startWall - CruiseNose + ParkedNose;
            float speed = distance / Travel(StopTime);
            float cameraRatio = (startWall - ParkedWall) / distance;
            float pan = speed * cameraRatio * Travel(t / cameraRatio);
            float wall = startWall - pan;
            float nose = CruiseNose - startWall + speed * Travel(t);
            float scroll = cruiseSeconds * speed + pan;

            ((RectTransform)transform).anchoredPosition = new Vector2(wall, 0f);
            depot.gameObject.SetActive(arriving);
            signalBox.enabled = interior.enabled = arriving;
            gateTravel.gameObject.SetActive(arriving);
            PoseCharacters(t);
            PoseTrainLights(cruiseSeconds + t);
            if (arriving) PoseStation(t);
            depot.rectTransform.anchoredPosition = signalBox.rectTransform.anchoredPosition =
                new Vector2(wall, 0f) + new Vector2(563f - 499f, 436f - 282f) * StationScale;
            approach.sizeDelta = new Vector2(wall - left, 360f);
            // The rail head starts two source pixels below the top of the 20 px strip.
            Scroll(track, left - wall, wall - left, -4f, scroll + left);
            Scroll(forest, left, right - left, 56f, scroll * .34f + left);
            consist.anchoredPosition = new Vector2(nose, 0f);
            float wheelTravel = (cruiseSeconds + Travel(t)) * speed / ArtScale;
            foreach (var wheel in wheels)
            {
                float radians = -wheelTravel / (wheel.sizeDelta.x * .5f);
                wheel.localRotation = Quaternion.Euler(0, 0, radians * Mathf.Rad2Deg);
            }
            var middleDriver = wheels[1];
            Vector3 crankOffset = middleDriver.localRotation * (Vector3.right * CrankThrow);
            rod.anchoredPosition = middleDriver.anchoredPosition + (Vector2)crankOffset;
            PoseSteam(t, nose, speed);
            float closed = Mathf.SmoothStep(0f, 1f, (t - StopTime - DoorDelay) / GateLoweringTime);
            gate.anchoredPosition = Vector2.up * (gateTravel.rect.height * (1f - closed));
        }

        void PoseSteam(float t, float nose, float speed)
        {
            const float interval = .26f;
            const float lifetime = .94f;
            const float chimney = (EngineLeft + 270f) * ArtScale;
            float newest = Mathf.Repeat(cruiseSeconds + t, interval);
            for (int i = 0; i < puffs.Length; i++)
            {
                var puff = puffs[i];
                float age = newest + i * interval;
                float travel = speed * (Travel(t) - Travel(t - age));
                puff.enabled = age < lifetime && nose + chimney - travel < 0f;
                if (!puff.enabled) continue;
                float fraction = age / lifetime;
                float x = nose + chimney - travel * .28f - age * 12f;
                float y = (WheelContactY - 18) * ArtScale + age * 28f;
                puff.rectTransform.anchoredPosition = new Vector2(x, y);
                puff.rectTransform.localScale = Vector3.one * Mathf.Lerp(.38f, 1.4f, fraction);
                puff.canvasRenderer.SetAlpha(.82f * (1f - fraction * fraction));
            }
        }

        static Sound LoadWhistle(LoadingUI screen)
        {
            using var stream = typeof(CabaretArrivalTrain).Assembly.GetManifestResourceStream("CabaretAudio.whistle.wav");
            if (stream == null) return null;
            using var reader = new BinaryReader(stream);
            return new Sound
            {
                Sounds = new[] { EventFoley.ReadPcm(reader, "Noël Express arrival whistle") },
                Type = screen.soundTurn.Type, Volume = .2f, VolumeRandom = 0,
                Pitch = 1f, PitchRandom = 0, SpatialBlend = 0f
            };
        }

        internal void PlayWhistle() => whistle?.Play(transform.position);

        void OnDestroy()
        {
            if (whistle != null) Destroy(whistle.Sounds[0], whistle.Sounds[0].length);
        }
    }
}
