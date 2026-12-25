using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    /// What stands on a notice's rail: the loading screen's engine, a wagon with cargo, or something beside the track.
    internal sealed class NoticePicture
    {
        // Art pixels to strip units, and where the front of a train stops.
        const float Art = .134f, Nose = 18, EngineLength = 352, WagonLength = 232;
        const float Brake = .55f, Stop = 1.35f, PuffEvery = .24f, PuffLasts = 1.05f;
        /// The rail head above the lower edge of a strip, and how long a leaving engine needs to clear it.
        internal const float Rail = 4.5f, Departure = 1.35f;

        readonly NoticeIcon icon;
        readonly Func<string, Texture2D> load;
        readonly RectTransform root;
        readonly float started, length;
        readonly RectTransform[] wheels = new RectTransform[4], puffs = new RectTransform[5];
        readonly RawImage[] smoke = new RawImage[5];
        readonly RectTransform rod, arm, hour, minute;
        readonly RawImage glow, bulb;
        readonly bool mirrored;
        RectTransform car, bot, head;

        internal readonly float TextAt;
        internal float Departs = float.MaxValue;
        internal bool Rolls => mirrored;

        internal NoticePicture(NoticeIcon icon, RectTransform parent, Func<string, Texture2D> load, float now)
        {
            this.icon = icon;
            this.load = load;
            started = now;
            root = NoticeCards.Node("Picture", parent);
            string cargo = icon switch
            {
                NoticeIcon.Gift => "Gifts", NoticeIcon.Coin => "Coins", NoticeIcon.Mail => "Mail",
                NoticeIcon.Photo => "Camera", NoticeIcon.Star => "Tree", _ => null
            };
            mirrored = cargo != null || icon == NoticeIcon.Arrive;
            if (cargo != null)
            {
                TextAt = 54;
                length = WagonLength;
                Track();
                Wheel(0, "CarryingWheel", 46 - length, 52);
                Wheel(1, "CarryingWheel", 180 - length, 52);
                Place(car, cargo, -length);
                if (icon == NoticeIcon.Star) glow = Light(car, -116, 262, 120);
                if (icon == NoticeIcon.Photo) glow = Light(car, -116, 202, 420);
                return;
            }
            switch (icon)
            {
                case NoticeIcon.Arrive:
                case NoticeIcon.Leave:
                    TextAt = 71;
                    length = EngineLength;
                    for (int i = 0; i < puffs.Length; i++)
                    {
                        smoke[i] = Picture(root, "Steam", 6.6f, 4.95f, 0, 0);
                        puffs[i] = smoke[i].rectTransform;
                    }
                    Track();
                    for (int i = 0; i < 3; i++) Wheel(i, "Wheel", 58 - length + i * 80, 70);
                    Wheel(3, "CarryingWheel", 286 - length, 42);
                    Place(car, "Engine", -length);
                    Semibot(car, 69 - length, 96, 90, 72, 1.95f);
                    rod = Picture(car, "SideRod", 172, 12, 0, 0).rectTransform;
                    Light(car, -36, 99, 150).color = new Color(1, 1, 1, .34f);
                    break;
                case NoticeIcon.Train:
                    TextAt = 46;
                    Beside(23);
                    Place(car, "Clock", 0);
                    hour = Hand(27, 36);
                    minute = Hand(22, 48);
                    break;
                case NoticeIcon.Host:
                    TextAt = 57;
                    Beside(21);
                    Place(car, "Booth", 0);
                    Semibot(car, 110, 66, 104, 73, 2.2f);
                    break;
                case NoticeIcon.Hush:
                    TextAt = 55;
                    Beside(20);
                    glow = Light(car, 112, 132, 300);
                    Place(car, "Moon", 0);
                    break;
                case NoticeIcon.Barred:
                    TextAt = 58;
                    Beside(20);
                    Place(car, "Barrier", 0);
                    arm = Arm("Boom", 192, 102, -80);
                    glow = Light(car, 192, 174, 200);
                    bulb = Light(car, 192, 174, 50);
                    break;
                default:
                    bool waiting = icon == NoticeIcon.Wait;
                    TextAt = waiting ? 71 : 64;
                    Beside(waiting ? 26 : 22, .116f);
                    Place(car, "Signal", 0);
                    arm = Arm("SignalArm", 80, 232, -28);
                    glow = Light(car, 80, 232, 200);
                    bulb = Light(car, 80, 232, 50);
                    break;
            }
        }

        internal float Pose(float now, float wide, float bumped)
        {
            float age = now - started, open = Mathf.Lerp(wide, TextAt, Ease((age - .12f) / .5f));
            switch (icon)
            {
                case NoticeIcon.Arrive: return Arriving(age, wide, bumped);
                case NoticeIcon.Leave: return Leaving(now, age, wide);
                case NoticeIcon.Train:
                    minute.localRotation = Quaternion.Euler(0, 0, -360 * Ease((age - .3f) / 1.1f) - 6 * Mathf.Floor(Mathf.Max(0, age - 1.4f)) + 60);
                    hour.localRotation = Quaternion.Euler(0, 0, -55);
                    return open;
                case NoticeIcon.Host:
                    Act(age - .3f, 0);
                    return open;
                case NoticeIcon.Hush:
                    glow.color = new Color(1, 1, 1, .24f + .08f * Mathf.Sin(age * 1.7f));
                    return open;
                case NoticeIcon.Wait:
                    arm.localRotation = Quaternion.Euler(0, 0, -45 * Ease((age - .45f) / .5f));
                    glow.color = new Color(1, 1, 1, Ease((age - .7f) / .3f) * (.30f + .16f * Mathf.Cos((age - .7f) * 4)));
                    bulb.color = new Color(1, 1, 1, Ease((age - .7f) / .3f));
                    return open;
                case NoticeIcon.Trouble:
                case NoticeIcon.Barred:
                    float fall = age - .5f, bounce = Mathf.Exp((.2f - fall) * 7) * Mathf.Abs(Mathf.Sin((fall - .2f) * 13));
                    arm.localRotation = Quaternion.Euler(0, 0, fall < .2f ? (icon == NoticeIcon.Barred ? -72 : -45) * (1 - Mathf.Pow(Mathf.Max(0, fall) / .2f, 2)) : -7 * bounce);
                    float lit = Ease((age - .68f) / .12f), beat = .72f + .28f * Mathf.Cos((age - .68f) * 4.2f) * Mathf.Exp(.24f - age * .35f);
                    glow.color = new Color(1, .16f, .10f, .85f * lit * beat);
                    bulb.color = new Color(1, .42f, .34f, lit);
                    return open;
                default:
                    float x = Roll(age, wide, bumped);
                    if (icon == NoticeIcon.Star) glow.color = new Color(1, 1, 1, .42f + .22f * Mathf.Sin(age * 5));
                    if (icon == NoticeIcon.Photo) glow.color = new Color(1, 1, 1, .9f * Pulse(age, Stop + .3f, Stop + .62f));
                    return Mathf.Max(TextAt, x + length * Art + 4);
            }
        }

        internal float Front => car.anchoredPosition.x + 6;

        float Arriving(float age, float wide, float bumped)
        {
            float x = Roll(age, wide, bumped);
            Act(age - Stop, age < Stop ? 7 * Mathf.Abs(Mathf.Sin(age * 11)) : 0);
            Smoke(age, Stop + .05f, born => Nose + Ahead(born, wide), x + (EngineLength - 270) * Art, 1);
            return Mathf.Max(TextAt, x + length * Art + 4);
        }

        float Leaving(float now, float age, float wide)
        {
            float since = now - Departs, gone = Away(since, wide), nose = Nose + length * Art + gone;
            car.anchoredPosition = new Vector2(nose, Rail);
            Turn(gone);
            float nod = Mathf.Max(Pulse(age, .5f, .72f), Pulse(age, .76f, 1));
            Tilt(since > 0 ? 7 * Mathf.Abs(Mathf.Sin(since * 11)) : 17 * nod, 0);
            Smoke(since, Departure, born => Nose + length * Art + Away(born, wide), nose - (EngineLength - 270) * Art, -1);
            return Mathf.Max(TextAt, gone > 0 ? nose + 2 : 0);
        }

        float Roll(float age, float wide, float bumped)
        {
            float jolt = Rebound(age - Stop) + 1.7f * Rebound(bumped), ahead = Ahead(age, wide), x = Nose + ahead + jolt * .55f;
            car.anchoredPosition = new Vector2(x, Rail);
            Turn(-ahead);
            return x;
        }
        static float Ahead(float age, float wide)
        {
            float t = Mathf.Clamp(age - .05f, 0, Stop), braking = Mathf.Max(0, t - Brake);
            return (wide + 14) * (1 - (t - braking * braking / (2 * (Stop - Brake))) / ((Stop + Brake) / 2));
        }
        static float Away(float since, float wide) => since <= 0 ? 0 : (wide + 14) * (since < .7f ? since * since / 1.4f : since - .35f) / (Departure - .35f);
        static float Rebound(float t) => t > 0 && t < 1.2f ? Mathf.Exp(-t * 7) * Mathf.Sin(t * 19) : 0;

        void Turn(float travelled)
        {
            foreach (var wheel in wheels)
                if (wheel) wheel.localRotation = Quaternion.Euler(0, 0, -travelled / Art / (wheel.sizeDelta.x / 2) * Mathf.Rad2Deg);
            // The crank pin is 12 px from the axle on the 64 px wheel.
            if (rod) rod.anchoredPosition = wheels[1].anchoredPosition + (Vector2)(wheels[1].localRotation * (Vector3.right * (wheels[1].sizeDelta.x * 12 / 64)));
        }

        void Smoke(float t, float until, Func<float, float> at, float chimney, float drift)
        {
            for (int i = 0; i < puffs.Length; i++)
            {
                float born = (Mathf.Floor(t / PuffEvery) - i) * PuffEvery, age = t - born, f = age / PuffLasts;
                smoke[i].enabled = born >= 0 && born < until && f < 1;
                if (!smoke[i].enabled) continue;
                float left = (at(born) - at(t)) * .45f;
                puffs[i].anchoredPosition = new Vector2(chimney + left + drift * age * 4, Rail + 199 * Art + 1.2f + age * 11.5f);
                puffs[i].localScale = Vector3.one * Mathf.Lerp(.45f, 1.35f, f);
                smoke[i].color = new Color(1, 1, 1, .85f * (1 - f * f));
            }
        }

        void Act(float t, float bob)
        {
            float hop = Pulse(t, .1f, .42f) + .7f * Pulse(t, .46f, .74f);
            float talk = Mathf.Max(Pulse(t, .9f, 1.1f), Pulse(t, 1.14f, 1.36f), .8f * Pulse(t, 2.4f, 2.62f));
            Tilt(bob + 16 * hop + 17 * talk, hop);
        }
        void Tilt(float angle, float hop)
        {
            if (!bot) return;
            bot.anchoredPosition = new Vector2(0, -4 + 13 * hop);
            head.localRotation = Quaternion.Euler(0, 0, angle);
        }

        static float Pulse(float t, float from, float to) => t <= from || t >= to ? 0 : Mathf.Sin((t - from) / (to - from) * Mathf.PI);
        internal static float Ease(float t) => Mathf.SmoothStep(0, 1, t);

        void Track()
        {
            car = NoticeCards.Node("Train", root);
            car.localScale = new Vector3(mirrored ? -Art : Art, Art, 1);
        }
        void Beside(float x, float scale = Art)
        {
            car = NoticeCards.Node("Beside the track", root);
            car.localScale = Vector3.one * scale;
            car.anchoredPosition = new Vector2(x, Rail);
        }
        void Wheel(int index, string art, float x, float size) => wheels[index] = Picture(car, art, size, size, x, size / 2).rectTransform;
        // Every drawing stands on a line 6 px above its lower edge.
        void Place(RectTransform parent, string art, float left)
        {
            var texture = load(art);
            Picture(parent, art, texture.width, texture.height, left + texture.width / 2f, texture.height / 2f - 6);
        }
        RawImage Light(RectTransform parent, float x, float y, float size)
        {
            var light = Picture(parent, "Glow", size, size, x, y);
            light.color = Color.clear;
            return light;
        }
        RectTransform Arm(string art, float x, float y, float left)
        {
            var joint = NoticeCards.Node("Arm", car);
            joint.anchoredPosition = new Vector2(x, y);
            var texture = load(art);
            Picture(joint, art, texture.width, texture.height, left, 0);
            return joint;
        }
        RectTransform Hand(float width, float height)
        {
            var hand = Picture(car, "ClockHand", width, height, 60, 192).rectTransform;
            hand.pivot = new Vector2(.5f, 5 / 32f);
            return hand;
        }
        RawImage Picture(RectTransform parent, string art, float width, float height, float x, float y)
        {
            var image = NoticeCards.Node(art, parent).gameObject.AddComponent<RawImage>();
            image.texture = load(art);
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return image;
        }

        // The loading screen's own semibot, in two halves with its hinge at the back of the jaw.
        void Semibot(RectTransform parent, float x, float sill, float width, float height, float size)
        {
            var parts = LoadingUI.instance ? LoadingUI.instance.GetComponentsInChildren<Image>(true) : new Image[0];
            var upper = parts.FirstOrDefault(p => p.sprite && p.sprite.name == "player_top");
            var lower = parts.FirstOrDefault(p => p.sprite && p.sprite.name == "player_bot");
            if (!upper || !lower) return;
            var window = NoticeCards.Node("Window", parent);
            window.pivot = new Vector2(.5f, 0);
            window.sizeDelta = new Vector2(width, height);
            window.anchoredPosition = new Vector2(x, sill);
            // A mask does not work in a mirrored parent, so the window is turned back and the semibot turned in it.
            var facing = new Vector3(mirrored ? -1 : 1, 1, 1);
            window.localScale = facing;
            window.gameObject.AddComponent<RectMask2D>();
            bot = NoticeCards.Node("Semibot", window);
            bot.anchorMin = bot.anchorMax = new Vector2(.5f, 0);
            bot.localScale = facing;
            Half(bot, lower.sprite, size).pivot = new Vector2(.5f, 0);
            head = NoticeCards.Node("Head", bot);
            head.anchoredPosition = new Vector2(-lower.sprite.rect.width * size / 2, (lower.sprite.rect.height + 1) * size);
            Half(head, upper.sprite, size);
        }
        static RectTransform Half(RectTransform parent, Sprite sprite, float size)
        {
            var half = NoticeCards.Node(sprite.name, parent).gameObject.AddComponent<Image>();
            half.sprite = sprite;
            half.raycastTarget = false;
            half.rectTransform.sizeDelta = sprite.rect.size * size;
            return half.rectTransform;
        }
    }
}
