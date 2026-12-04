using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    internal sealed partial class CabaretArrivalTrain
    {
        RectTransform minuteHand, hourHand, leftDoor, rightDoor;
        Image[] skylights, platformLights, treeLights, wagonLights;
        Image treeTop, threshold;
        Firework firstBurst, secondBurst;

        // All station details travel with the facade, in loading_station.svg coordinates.
        static Vector2 OnFacade(float x, float y) => new Vector2(x - 563f, 282f - y);

        void BuildHolidayArt(CabaretLoadingArt art)
        {
            var facade = Child("Winterglass at midnight", depot.transform);
            facade.localScale = Vector3.one * StationScale;
            var glow = art[LoadingSprite.Glow];
            Image LightAt(float x, float y, float size) =>
                Draw("Lamp", facade, glow, Vector2.one * size, OnFacade(x, y));

            RectTransform Hand(string name, float width, float height)
            {
                var hand = Draw(name, facade, art[LoadingSprite.ClockHand],
                                new Vector2(width, height), OnFacade(703, 192)).rectTransform;
                hand.pivot = new Vector2(.5f, 5f / 32f);
                return hand;
            }
            hourHand = Hand("Hour hand", 14, 22);
            minuteHand = Hand("Minute hand", 10, 32);

            RectTransform Door(float hinge)
            {
                var door = Draw("Hall door", facade, art[LoadingSprite.HallDoor],
                                new Vector2(32, 66), OnFacade(hinge, 387)).rectTransform;
                door.pivot = new Vector2(0f, .5f);
                return door;
            }
            leftDoor = Door(671);
            rightDoor = Door(735);
            threshold = Draw("Light on steps", facade, glow, new Vector2(116, 17), OnFacade(703, 422));

            skylights = new Image[3];
            for (int i = 0; i < skylights.Length; i++)
                skylights[i] = Draw("Skylight", facade, art[LoadingSprite.SashLight],
                                    new Vector2(39, 34), OnFacade(532.5f + 44 * i, 218));
            platformLights = new[]
            {
                LightAt(542, 307, 26), LightAt(565, 307, 26), LightAt(585, 324, 82),
                LightAt(608, 307, 26), LightAt(631, 307, 26), LightAt(773, 307, 26),
                LightAt(796, 307, 26), LightAt(819, 324, 82), LightAt(851, 307, 26), LightAt(880, 307, 26)
            };
            treeLights = new[]
            {
                LightAt(952, 404, 36), LightAt(989, 384, 39), LightAt(936, 373, 32),
                LightAt(983, 360, 30), LightAt(931, 353, 40), LightAt(940, 323, 30),
                LightAt(985, 319, 38), LightAt(972, 312, 28), LightAt(944, 296, 35),
                LightAt(965, 270, 28), LightAt(973, 266, 32)
            };
            treeTop = LightAt(961, 201, 88);
            firstBurst = new Firework(facade, art, OnFacade(269, 122), 194, 0);
            secondBurst = new Firework(facade, art, OnFacade(-39, 150), 152, 23);

            // The headlamp and garland share the train's clipping rectangle at the shed.
            Draw("Headlamp", consist, glow, Vector2.one * 66,
                 new Vector2(EngineLeft + 309, WheelContactY - 102));
            wagonLights = new Image[4];
            for (int i = 0; i < wagonLights.Length; i++)
                wagonLights[i] = Draw("Wagon bulb", consist, glow, Vector2.one * 47,
                                      new Vector2(WagonLeft + 45 + 46 * i, WheelContactY - 131));
        }

        void PoseTrainLights(float seconds)
        {
            for (int i = 0; i < wagonLights.Length; i++)
                wagonLights[i].canvasRenderer.SetAlpha(.52f + .45f * Mathf.Sin(seconds * 6f - i * 1.57f));
        }

        // Drive the sequence from the Level clip so it resets on every load and never delays play.
        void PoseStation(float t)
        {
            float midnight = t - StopTime;
            float remaining = 1f - Mathf.SmoothStep(0f, 1f, (t - 1.24f) / (StopTime - 1.24f));
            // From 11:20 to 12:00. Both hands turn clockwise, with a 12:1 ratio.
            minuteHand.localRotation = Quaternion.Euler(0, 0, remaining * 240f);
            hourHand.localRotation = Quaternion.Euler(0, 0, remaining * 20f);

            float open = Mathf.SmoothStep(0f, 1f, (midnight + .55f) / .87f);
            float width = 1f - .84f * open;
            leftDoor.localScale = new Vector3(width, 1, 1);
            rightDoor.localScale = new Vector3(-width, 1, 1);
            threshold.canvasRenderer.SetAlpha(open * .9f);

            LightSequence(skylights, t - 1.42f, .13f, 0f);
            LightSequence(platformLights, t - 1.67f, .078f, .12f);
            LightSequence(treeLights, midnight + .96f, .074f, .38f);
            float flare = Mathf.SmoothStep(0f, 1f, (midnight + .13f) / .21f);
            treeTop.canvasRenderer.SetAlpha(flare * (1f - .43f * Mathf.SmoothStep(0f, 1f, (midnight - .08f) / .42f)));

            firstBurst.Pose(midnight);
            secondBurst.Pose(midnight - .32f);
        }

        static void LightSequence(Image[] lights, float time, float stagger, float shimmer)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                float age = time - i * stagger;
                float brightness = Mathf.SmoothStep(0f, 1f, age / .16f);
                brightness *= 1f - shimmer * (.5f + .5f * Mathf.Sin(age * 8f + i * 3f));
                lights[i].canvasRenderer.SetAlpha(brightness);
            }
        }

        sealed class Firework
        {
            readonly Image sparks, flash;
            readonly Vector2 origin;

            internal Firework(Transform parent, CabaretLoadingArt art, Vector2 center, float diameter, float angle)
            {
                origin = center;
                sparks = Draw("Silver sparks", parent, art[LoadingSprite.Firework], Vector2.one * diameter, center);
                sparks.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                flash = Draw("Flash", parent, art[LoadingSprite.Glow], Vector2.one * (diameter * .46f), center);
            }

            internal void Pose(float age)
            {
                float progress = Mathf.Clamp01(age / .93f);
                float spread = 1f - (1f - progress) * (1f - progress);
                sparks.rectTransform.localScale = Vector3.one * spread;
                sparks.rectTransform.anchoredPosition = origin + Vector2.down * (22f * progress * progress);
                sparks.canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0f, 1f, (progress - .35f) / .65f));
                flash.canvasRenderer.SetAlpha(Mathf.SmoothStep(0f, 1f, age / .06f) *
                                              (1f - Mathf.SmoothStep(0f, 1f, (age - .06f) / .32f)));
            }
        }
    }
}
