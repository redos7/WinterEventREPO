using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed class CabaretArrivalTrain : MonoBehaviour
    {
        // Origins are at the rear of each drawing. The wheel contact line is 202px
        // below the top of the engine and wagon artwork.
        const float ArtScale = .245f;
        const float WheelContactY = 202f;
        const float EngineLeft = -352f;
        const float WagonLeft = -580f;
        const float DriverDiameter = 70f;
        const float DriverSpacing = 80f;
        // The crank pin on Wheel.png is 12 px from the centre of its 64 px rim.
        const float CrankThrow = DriverDiameter * (12f / 64f);
        const float ParkedNose = -WagonLeft * ArtScale + 8f;
        const float BrakeStart = 1.12f;
        const float StopTime = 3.12f;
        const float DoorDelay = .10f;
        const float GateLoweringTime = .72f;
        // Beats spread out as the drivers slow down on entering the shed.
        static readonly float[] ExhaustBeats = { .09f, .36f, .63f, .90f, 1.18f, 1.48f, 1.85f, 2.31f };
        static readonly int LevelState = Animator.StringToHash("Level");

        Animator animator;
        RectTransform consist, rod, approach, interiorWall, gateTravel, gate, viewport;
        Image depot;
        readonly RectTransform[] wheels = new RectTransform[6];
        readonly Image[] puffs = new Image[4];
        Image track;
        Sound whistle;
        float entryNose;

        internal static CabaretArrivalTrain Attach(LoadingUI screen, CabaretLoadingArt art, Image foreground)
        {
            // The open side of the entrance bay shows the train before the platform wall covers it.
            RectTransform root = Child("Noël Express Arrival", foreground.transform.parent);
            root.gameObject.SetActive(false);
            root.SetSiblingIndex(foreground.transform.GetSiblingIndex());
            var train = root.gameObject.AddComponent<CabaretArrivalTrain>();
            try
            {
                train.animator = screen.GetComponent<Animator>();
                train.viewport = (RectTransform)screen.GetComponentInParent<Canvas>().rootCanvas.transform;
                train.depot = foreground;
                train.Build(root, art);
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

        void Build(RectTransform root, CabaretLoadingArt art)
        {
            interiorWall = Draw("Depot interior", root, art[LoadingSprite.DepotInterior], Vector2.zero, Vector2.zero).rectTransform;
            // The visible track ends at the platform wall.
            approach = Child("Depot approach", root);
            approach.pivot = new Vector2(1f, .5f);
            approach.gameObject.AddComponent<RectMask2D>();
            var trackSpace = Child("Track coordinates", approach);
            trackSpace.anchorMin = trackSpace.anchorMax = approach.pivot;
            track = Draw("Depot rails", trackSpace, art[LoadingSprite.Track], Vector2.zero, Vector2.zero);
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
            var sideRod = art[LoadingSprite.SideRod];
            rod = Draw("Coupling rod", consist, sideRod, sideRod.rect.size, Vector2.zero).rectTransform;

            gateTravel = Child("Gate travel", root);
            gateTravel.gameObject.AddComponent<RectMask2D>();
            gate = Draw("Depot gate edge", gateTravel, art[LoadingSprite.DepotDoor], Vector2.zero, Vector2.zero).rectTransform;
            gate.anchorMin = Vector2.zero;
            gate.anchorMax = Vector2.one;
        }

        // Map the depot drawing into the loading canvas using the same aspect fit as its Image.
        Vector2 DepotPoint(float x, float y)
        {
            Rect rect = depot.GetPixelAdjustedRect();
            Vector2 spriteSize = depot.sprite.rect.size;
            Vector2 size = rect.size;
            if (depot.preserveAspect)
                size = spriteSize * Mathf.Min(size.x / spriteSize.x, size.y / spriteSize.y);
            var point = rect.center + new Vector2((x / spriteSize.x - .5f) * size.x, (.5f - y / spriteSize.y) * size.y);
            return transform.InverseTransformPoint(depot.rectTransform.TransformPoint(point));
        }

        void LayoutDepot()
        {
            // Elevation coordinates in loading_station.svg. The sill coincides with the rail.
            Vector2 wallAtRail = DepotPoint(499f, 436f);
            FitRect(interiorWall, DepotPoint(399f, 282f), wallAtRail);
            FitRect(gateTravel, DepotPoint(432f, 290f), DepotPoint(440f, 436f));

            Vector2 leftEdge = transform.InverseTransformPoint(
                viewport.TransformPoint(new Vector2(viewport.rect.xMin, viewport.rect.center.y)));
            entryNose = leftEdge.x - wallAtRail.x - 18f;
            approach.anchoredPosition = wallAtRail;
            approach.sizeDelta = new Vector2(-entryNose + 180f, 360f);
            // Extend the rails beyond both clipping edges so the wheels stay on them throughout.
            var rail = track.rectTransform;
            rail.sizeDelta = new Vector2(-entryNose + 200f, 10f);
            rail.anchoredPosition = new Vector2(entryNose * .5f, -4f);
        }

        static void FitRect(RectTransform rect, Vector2 topLeft, Vector2 bottomRight)
        {
            rect.sizeDelta = new Vector2(bottomRight.x - topLeft.x, topLeft.y - bottomRight.y);
            rect.anchoredPosition = (topLeft + bottomRight) * .5f;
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
            Canvas.preWillRenderCanvases += Pose;
            Pose();
        }

        void OnDisable() => Canvas.preWillRenderCanvases -= Pose;

        float ApproachNose(float seconds)
        {
            // Integrate constant cruising speed followed by uniform braking to a standstill.
            float t = Mathf.Clamp(seconds, 0f, StopTime);
            float braking = Mathf.Max(0f, t - BrakeStart);
            float distance = t - braking * braking / (2f * (StopTime - BrakeStart));
            return Mathf.Lerp(entryNose, ParkedNose, distance / (.5f * (StopTime + BrakeStart)));
        }

        void Pose()
        {
            if (!animator || !viewport || !depot) return;
            LayoutDepot();
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool arriving = state.shortNameHash == LevelState;
            float clipTime = arriving ? Mathf.Clamp01(state.normalizedTime) * state.length : 0f;
            float nose = ApproachNose(clipTime);
            consist.anchoredPosition = new Vector2(nose, 0);
            float wheelTravel = (nose - entryNose) / ArtScale;
            foreach (var wheel in wheels)
            {
                float radians = -wheelTravel / (wheel.sizeDelta.x * .5f);
                wheel.localRotation = Quaternion.Euler(0, 0, radians * Mathf.Rad2Deg);
            }
            var middleDriver = wheels[1];
            Vector3 crankOffset = middleDriver.localRotation * (Vector3.right * CrankThrow);
            rod.anchoredPosition = middleDriver.anchoredPosition + (Vector2)crankOffset;
            PoseSteam(clipTime, nose);
            float closed = Mathf.SmoothStep(0f, 1f, (clipTime - StopTime - DoorDelay) / GateLoweringTime);
            gate.anchoredPosition = Vector2.up * (gateTravel.rect.height * (1f - closed));
        }

        void PoseSteam(float seconds, float nose)
        {
            const float lifetime = .94f;
            const float chimney = (EngineLeft + 270f) * ArtScale;
            int used = 0;
            foreach (float beat in ExhaustBeats)
            {
                float age = seconds - beat;
                if (age < 0f) break;
                float emittedFrom = ApproachNose(beat) + chimney;
                if (age >= lifetime || emittedFrom > 0f) continue;
                var puff = puffs[used++];
                puff.enabled = true;
                float fraction = age / lifetime;
                float x = Mathf.Lerp(emittedFrom, nose + chimney, .76f) - age * 12f;
                float y = (WheelContactY - 18) * ArtScale + age * 24f;
                puff.rectTransform.anchoredPosition = new Vector2(x, y);
                puff.rectTransform.localScale = Vector3.one * Mathf.Lerp(.32f, 1.22f, fraction);
                puff.canvasRenderer.SetAlpha(.82f * (1f - fraction * fraction));
            }
            for (int i = used; i < puffs.Length; i++) puffs[i].enabled = false;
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
