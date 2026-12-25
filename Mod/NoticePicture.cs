using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace StarlightCabaret
{
    /// Colours a drawing by its height above the rail: the strip's own shade at the foot, white at the top.
    internal sealed class RailShine : BaseMeshEffect
    {
        const float Reach = 190;
        internal Color Tint;
        internal float Floor;

        public override void ModifyMesh(VertexHelper mesh)
        {
            var place = (RectTransform)transform;
            float middle = Floor + place.anchoredPosition.y;
            var corner = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref corner, i);
                // A wheel turns under its colour, so the height is taken after its rotation.
                float high = middle + (place.localRotation * corner.position).y;
                corner.color = (Color)corner.color * Color.Lerp(Tint, Color.white, high / Reach);
                mesh.SetUIVertex(corner, i);
            }
        }
    }

    /// What stands on a notice's rail or beside it. Every kind has an outline and a movement of its own.
    internal sealed class NoticePicture
    {
        // Art pixels to strip units, and where the front of a train stops.
        const float Art = .134f, Nose = 18, EngineLength = 352, WagonLength = 232;
        const float Brake = .55f, Stop = 1.35f, PuffEvery = .24f, PuffLasts = 1.05f, Creep = 7;
        /// The rail head above the lower edge of a strip, and how long a leaving engine needs to clear it.
        internal const float Rail = 4.5f, Departure = 1.35f;

        readonly NoticeIcon icon;
        readonly Func<string, Texture2D> load;
        readonly RectTransform root;
        readonly float started, length;
        readonly RectTransform[] wheels = new RectTransform[4], puffs = new RectTransform[5];
        readonly RawImage[] smoke = new RawImage[5], pair = new RawImage[2], rockets = new RawImage[2];
        readonly RectTransform rod, arm, hour, minute;
        readonly RawImage glow, bulb;
        readonly bool mirrored;
        RectTransform car, bot, head;
        float turned = float.NaN;

        internal readonly float TextAt;
        internal float Departs = float.MaxValue;
        internal bool Rolls => mirrored;

        /// What stands along the horizon behind the words.
        internal static string Land(NoticeIcon icon) => icon switch
        {
            NoticeIcon.Gift or NoticeIcon.Coin or NoticeIcon.Mail or NoticeIcon.Photo => "Village",
            NoticeIcon.Stage or NoticeIcon.Title or NoticeIcon.Untitled or NoticeIcon.Song or NoticeIcon.Barred => "Fair",
            NoticeIcon.Hush or NoticeIcon.Solved or NoticeIcon.Firework => "Peaks",
            NoticeIcon.Train or NoticeIcon.Trouble => "Line",
            _ => "Forest"
        };
        /// The one soft colour in a strip, on its lights, its rail and the foot of its picture: a shade for each horizon, and red for what went wrong.
        internal static Color Tint(NoticeIcon icon) => icon is NoticeIcon.Barred or NoticeIcon.Trouble ? new Color32(0xE0, 0x5A, 0x4E, 0xFF) : Land(icon) switch
        {
            "Village" => new Color32(0xE6, 0xC7, 0x92, 0xFF),
            "Fair" => new Color32(0xCB, 0xB4, 0xD3, 0xFF),
            "Forest" => new Color32(0xAC, 0xCB, 0xAE, 0xFF),
            _ => new Color32(0xA6, 0xC0, 0xDA, 0xFF)
        };

        internal NoticePicture(NoticeIcon icon, RectTransform parent, Func<string, Texture2D> load, float now)
        {
            this.icon = icon;
            this.load = load;
            started = now;
            root = NoticeCards.Node("Picture", parent);
            mirrored = icon is NoticeIcon.Arrive or NoticeIcon.Wait or NoticeIcon.Gift or NoticeIcon.Coin;
            switch (icon)
            {
                case NoticeIcon.Arrive:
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
                case NoticeIcon.Leave:
                    TextAt = 71;
                    length = EngineLength;
                    Track();
                    for (int i = 0; i < 4; i++) Wheel(i, "CarryingWheel", 62 - length + i % 2 * 52 + i / 2 * 188, 44);
                    Place(car, "Coach", -length);
                    Semibot(car, 62 - length, 82, 84, 74, 1.95f);
                    break;
                case NoticeIcon.Wait:
                    TextAt = 60;
                    length = WagonLength;
                    Track();
                    Wheel(0, "CarryingWheel", 58 - length, 60);
                    Wheel(1, "CarryingWheel", 174 - length, 60);
                    Place(car, "Handcar", -length);
                    Semibot(car, 186 - length, 74, 90, 90, 2);
                    arm = Arm("Lever", 116 - length, 164);
                    break;
                case NoticeIcon.Gift:
                    TextAt = 54;
                    length = WagonLength;
                    Track();
                    Wheel(0, "CarryingWheel", 46 - length, 52);
                    Wheel(1, "CarryingWheel", 180 - length, 52);
                    Place(car, "Gifts", -length);
                    break;
                case NoticeIcon.Coin:
                    TextAt = 63;
                    length = 300;
                    Track();
                    Wheel(0, "Coin", 198 - length, 204);
                    Wheel(1, "Coin", 46 - length, 92);
                    break;
                case NoticeIcon.Mail:
                    TextAt = 55;
                    Beside(21);
                    Place(car, "Crane", 0);
                    arm = Arm("Sack", 151, 228, 0, -88);
                    break;
                case NoticeIcon.Photo:
                    TextAt = 54;
                    Beside(19);
                    Place(car, "Camera", 0);
                    glow = Light(car, 201, 250, 420);
                    break;
                case NoticeIcon.Find:
                    TextAt = 55;
                    Beside(20);
                    Place(car, "Drift", 0);
                    arm = Arm("Lens", 112, 142);
                    glow = Light(arm, -26, 24, 190);
                    break;
                case NoticeIcon.Solved:
                    TextAt = 53;
                    Beside(22);
                    arm = Arm("Cup", 100, 0, 0, 114);
                    glow = Light(car, 98, 152, 260);
                    break;
                case NoticeIcon.Firework:
                    TextAt = 56;
                    Beside(18);
                    Place(car, "Mortars", 22);
                    for (int i = 0; i < 2; i++)
                    {
                        pair[i] = Picture(car, "Burst", 190 - 70 * i, 190 - 70 * i, 0, 0);
                        rockets[i] = Light(car, 0, 0, 46);
                    }
                    break;
                case NoticeIcon.Stage:
                    TextAt = 58;
                    Beside(20);
                    Place(car, "Stage", 0);
                    Semibot(car, 120, 38, 116, 100, 2.5f);
                    for (int i = 0; i < 2; i++)
                    {
                        pair[i] = Picture(car, "Curtain", 84, 108, 36 + 168 * i, 92);
                        pair[i].rectTransform.pivot = new Vector2(0, .5f);
                    }
                    break;
                case NoticeIcon.Title:
                case NoticeIcon.Untitled:
                    TextAt = 53;
                    Beside(22);
                    Place(car, "Plinth", 0);
                    Semibot(car, 90, 60, 130, 100, 3.3f);
                    pair[0] = Picture(car, "Crown", 148, 104, 90, 0);
                    break;
                case NoticeIcon.Song:
                    TextAt = 51;
                    Beside(22);
                    Place(car, "MicBase", 10);
                    arm = Arm("Mic", 80, 28, 0, 132);
                    for (int i = 0; i < 2; i++) pair[i] = Picture(car, "Note", 56, 61, 0, 0);
                    break;
                case NoticeIcon.Train:
                    TextAt = 46;
                    Beside(23);
                    Place(car, "Clock", 0);
                    hour = Hand(27, 36);
                    minute = Hand(22, 48);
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
                    TextAt = 50;
                    Beside(20);
                    Place(car, "Signal", 0);
                    arm = Arm("SignalArm", 114, 228, -41);
                    glow = Light(car, 114, 228, 200);
                    bulb = Light(car, 114, 228, 50);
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
                case NoticeIcon.Wait:
                    float pump = Mathf.Sin(age * 6), at = Roll(age, wide, bumped, Creep * Mathf.Exp(-age / 4));
                    arm.localRotation = Quaternion.Euler(0, 0, 13 * pump);
                    Tilt(Mathf.Max(0, 9 * pump), .2f + .2f * pump);
                    return Mathf.Max(TextAt, at + length * Art + 4);
                case NoticeIcon.Mail:
                    arm.localRotation = Quaternion.Euler(0, 0, 17 * Mathf.Exp(-age * .55f) * Mathf.Sin(age * 4.2f + .6f) + 9 * Rebound(bumped));
                    return open;
                case NoticeIcon.Photo:
                    glow.color = new Color(1, 1, 1, .95f * Pulse(age, .9f, 1.25f));
                    return open;
                case NoticeIcon.Find:
                    float sweep = Mathf.Sin(age * 3.8f) * (1 - Ease((age - .5f) / 1.2f));
                    arm.anchoredPosition = new Vector2(112 + 30 * sweep, 142 - 12 * Mathf.Abs(sweep));
                    arm.localRotation = Quaternion.Euler(0, 0, -10 * sweep);
                    glow.color = new Color(1, 1, 1, .9f * Pulse(age, 1.5f, 2.1f));
                    return open;
                case NoticeIcon.Solved:
                    float landed = age - .55f, drop = Mathf.Clamp01((age - .2f) / .35f), press = landed > 0 ? Mathf.Exp(-landed * 8) * Mathf.Cos(landed * 24) : 0;
                    arm.anchoredPosition = new Vector2(100, 80 * (1 - drop * drop));
                    arm.localScale = new Vector3(1 + .12f * press, 1 - .16f * press, 1);
                    glow.color = new Color(1, 1, 1, .7f * Pulse(age, .95f, 1.5f) + .5f * Pulse(age, 2.6f, 3.2f));
                    return open;
                case NoticeIcon.Firework:
                    for (int i = 0; i < 2; i++) Burst(i, age - .15f - .75f * i);
                    return open;
                case NoticeIcon.Stage:
                    float drawn = Mathf.Lerp(1, .3f, Ease((age - .45f) / .8f));
                    pair[0].rectTransform.localScale = new Vector3(drawn, 1, 1);
                    pair[1].rectTransform.localScale = new Vector3(-drawn, 1, 1);
                    Act(age - 1, 0);
                    return open;
                case NoticeIcon.Title:
                    float sunk = age > .85f ? -.6f * Mathf.Exp(-(age - .85f) * 7) * Mathf.Cos((age - .85f) * 22) : 0, fall = 1 - Mathf.Clamp01((age - .45f) / .4f);
                    Tilt(0, sunk);
                    Crown(13 * sunk + 60 * (1 - (1 - fall) * (1 - fall)), 1 - fall * fall);
                    return open;
                case NoticeIcon.Untitled:
                    float off = Ease((age - .7f) / .7f);
                    Tilt(15 * Pulse(age, .9f, 1.9f), 0);
                    Crown(65 * off, 1 - off);
                    return open;
                case NoticeIcon.Song:
                    arm.localRotation = Quaternion.Euler(0, 0, 5 * Mathf.Sin(age * 3.2f));
                    for (int i = 0; i < 2; i++)
                    {
                        float beat = Mathf.Repeat(age / 1.9f + .35f + .5f * i, 1);
                        pair[i].rectTransform.anchoredPosition = new Vector2(14 + 138 * i + 7 * Mathf.Sin(age * 4 + i), 120 + 110 * beat);
                        pair[i].color = new Color(1, 1, 1, Ease(beat / .15f) * (1 - Ease((beat - .7f) / .3f)));
                    }
                    return open;
                case NoticeIcon.Train:
                    minute.localRotation = Quaternion.Euler(0, 0, -360 * Ease((age - .3f) / 1.1f) - 6 * Mathf.Floor(Mathf.Max(0, age - 1.4f)) + 60);
                    hour.localRotation = Quaternion.Euler(0, 0, -55);
                    return open;
                case NoticeIcon.Hush:
                    glow.color = new Color(1, 1, 1, .24f + .08f * Mathf.Sin(age * 1.7f));
                    return open;
                case NoticeIcon.Trouble:
                case NoticeIcon.Barred:
                    float down = age - .5f, bounce = Mathf.Exp((.2f - down) * 7) * Mathf.Abs(Mathf.Sin((down - .2f) * 13));
                    arm.localRotation = Quaternion.Euler(0, 0, down < .2f ? (icon == NoticeIcon.Barred ? -72 : -45) * (1 - Mathf.Pow(Mathf.Max(0, down) / .2f, 2)) : -7 * bounce);
                    float lit = Ease((age - .68f) / .12f), throb = .72f + .28f * Mathf.Cos((age - .68f) * 4.2f) * Mathf.Exp(.24f - age * .35f);
                    glow.color = new Color(1, .16f, .10f, .85f * lit * throb);
                    bulb.color = new Color(1, .42f, .34f, lit);
                    return open;
                default:
                    return Mathf.Max(TextAt, Roll(age, wide, bumped) + length * Art + 4);
            }
        }

        internal float Front => car.anchoredPosition.x + 6;

        float Arriving(float age, float wide, float bumped)
        {
            float x = Roll(age, wide, bumped);
            Act(age - Stop, age < Stop ? 7 * Mathf.Abs(Mathf.Sin(age * 11)) : 0);
            Smoke(age, Stop + .05f, born => Nose + Ahead(born, wide), x + (EngineLength - 270) * Art);
            return Mathf.Max(TextAt, x + length * Art + 4);
        }

        float Leaving(float now, float age, float wide)
        {
            float since = now - Departs, gone = Away(since, wide), nose = Nose + length * Art + gone;
            car.anchoredPosition = new Vector2(nose, Rail);
            Turn(gone);
            float nod = Mathf.Max(Pulse(age, .5f, .72f), Pulse(age, .76f, 1));
            Tilt(since > 0 ? 7 * Mathf.Abs(Mathf.Sin(since * 11)) : 17 * nod, 0);
            return Mathf.Max(TextAt, gone > 0 ? nose + 2 : 0);
        }

        float Roll(float age, float wide, float bumped, float creep = 0)
        {
            float jolt = Rebound(age - Stop) + 1.7f * Rebound(bumped), ahead = Ahead(age, wide) + creep, x = Nose + ahead + jolt * .55f;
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
            if (travelled == turned) return;
            turned = travelled;
            foreach (var wheel in wheels)
            {
                if (!wheel) continue;
                wheel.localRotation = Quaternion.Euler(0, 0, -travelled / Art / (wheel.sizeDelta.x / 2) * Mathf.Rad2Deg);
                wheel.GetComponent<RawImage>().SetVerticesDirty();
            }
            // The crank pin is 12 px from the axle on the 64 px wheel.
            if (rod) rod.anchoredPosition = wheels[1].anchoredPosition + (Vector2)(wheels[1].localRotation * (Vector3.right * (wheels[1].sizeDelta.x * 12 / 64)));
        }

        void Smoke(float t, float until, Func<float, float> at, float chimney)
        {
            for (int i = 0; i < puffs.Length; i++)
            {
                float born = (Mathf.Floor(t / PuffEvery) - i) * PuffEvery, age = t - born, f = age / PuffLasts;
                smoke[i].enabled = born >= 0 && born < until && f < 1;
                if (!smoke[i].enabled) continue;
                float left = (at(born) - at(t)) * .45f;
                puffs[i].anchoredPosition = new Vector2(chimney + left + age * 4, Rail + 199 * Art + 1.2f + age * 11.5f);
                puffs[i].localScale = Vector3.one * Mathf.Lerp(.45f, 1.35f, f);
                smoke[i].color = new Color(1, 1, 1, .85f * (1 - f * f));
            }
        }

        // A spark climbs from its mortar, opens and sinks; then the next one.
        void Burst(int i, float t)
        {
            t = t < 0 ? -1 : Mathf.Repeat(t, 2.3f);
            float opened = t - .35f, wide = 1 - Mathf.Pow(1 - Mathf.Clamp01(opened / .5f), 3);
            var from = new Vector2(114 + 58 * i, 60);
            var top = new Vector2(94 + 102 * i, 190 - 58 * i);
            rockets[i].enabled = t >= 0 && opened < 0;
            rockets[i].color = Color.white;
            rockets[i].rectTransform.anchoredPosition = Vector2.Lerp(from, top, 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .35f), 2));
            pair[i].enabled = opened >= 0;
            pair[i].color = new Color(1, 1, 1, 1 - Ease((opened - 1.35f) / .55f));
            pair[i].rectTransform.anchoredPosition = top + Vector2.down * (5 * Mathf.Max(0, opened) * opened);
            pair[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(.2f, 1, wide);
        }
        void Crown(float above, float shown)
        {
            pair[0].rectTransform.anchoredPosition = new Vector2(90, 197 + above);
            pair[0].color = new Color(1, 1, 1, shown);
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
        void Beside(float x)
        {
            car = NoticeCards.Node("Beside the track", root);
            car.localScale = Vector3.one * Art;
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
        RectTransform Arm(string art, float x, float y, float left = 0, float up = 0)
        {
            var joint = NoticeCards.Node("Arm", car);
            joint.anchoredPosition = new Vector2(x, y);
            var texture = load(art);
            Picture(joint, art, texture.width, texture.height, left, up);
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
            if (art is "Glow" or "Steam" or "Drift") return image;
            var shine = image.gameObject.AddComponent<RailShine>();
            shine.Tint = Tint(icon);
            shine.Floor = parent == car ? 0 : parent.anchoredPosition.y;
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
