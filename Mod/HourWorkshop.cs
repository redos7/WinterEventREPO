using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The thirteenth hour (2.35). The world counts who goes round the wheel against its hands (Server/src/hour_wheel.rs) and
    // says three numbers of each: laps so far, when it struck for them, when they went in. All here is drawn from those and
    // the world's clock, so whoever comes back into the middle of it sees it as it stands. Everybody has their own hour: the
    // wheel slows, strikes and stands for those it struck for, and for nobody else.
    // Nothing of the workshop exists until somebody has two of the three laps, and it is made a piece a frame.
    internal sealed partial class Places
    {
        HourWorkshop workshop;
        BoxCollider hourGate;

        /// The gate stands open for this guest.
        internal static bool HourOpen => instance && instance.workshop != null && instance.workshop.Open;
        /// Somebody in the workshop, seen by one it is shut for: they went through a rail as far as that one could tell.
        internal static bool BehindGate(Vector3 world)
        {
            var p = instance;
            return p && p.workshop != null && !p.workshop.Open && p.doorFrame && LibraryGravity.Workshop(p.doorFrame.InverseTransformPoint(world) - p.lipAt);
        }

        sealed class HourWorkshop
        {
            const float Strokes = 13, Beat = .95f, OpenAt = 13.6f, Wait = 90, Still = 120, Stay = 140;
            readonly Places room;
            readonly Vector3 lip;
            readonly GearTunnel wheel;
            internal bool Open { get; private set; }
            internal int WheelLap { get; private set; } = -1;
            int laps, heard = -1; bool inside;
            float struck = -1, entered = -1; // seconds since; below zero: not
            float gate, wheelPace = 1;
            Transform ring;
            readonly List<MeshRenderer> drawn = new();
            int built;

            internal HourWorkshop(Places places, Vector3 at, GearTunnel tunnel) { room = places; lip = at; wheel = tunnel; }

            static bool Known => NativeCabaretClient.Implements("thirteenth_hour");
            static float Since(int told, int now) => told == 0 ? -1 : Mathf.Max(0, unchecked(now - told) * .001f);

            // ---- what the world says
            void Read()
            {
                laps = 0; struck = entered = -1;
                if (!Known || !(NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["hour"] is JArray told) || told.Count < 3) return;
                int now = WinterNight.Clock;
                laps = (int)told[0]; struck = Since((int)told[1], now); entered = Since((int)told[2], now);
            }

            /// Once a frame inside the library, wherever the camera looks (the gate must be right for the feet).
            internal void Tick()
            {
                Read();
                Open = struck >= OpenAt && (entered >= 0 ? entered < Stay : struck < OpenAt + Wait);
                if (room.hourGate && room.hourGate.enabled == Open) room.hourGate.enabled = !Open;
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                // One lap: the hands drag. Two: they hardly go. Struck, each stroke takes some of what is left.
                float want = Open ? 0 : struck >= 0 && struck < OpenAt ? .22f * Mathf.Clamp01(1 - struck / (Strokes * Beat)) : laps >= 2 ? .25f : laps == 1 ? .55f : 1;
                wheelPace = Mathf.MoveTowards(wheelPace, want, dt * (want > wheelPace ? .3f : .5f));
                wheel.Pace = wheelPace;
                Strike();
                gate = Mathf.MoveTowards(gate, Open ? 1 : 0, dt / 2.4f);
                Veil(dt);
            }

            // ---- what is heard
            int strokes;
            void Strike()
            {
                var ears = room.libraryAcoustics;
                var eye = Camera.main ? room.doorFrame.InverseTransformPoint(Camera.main.transform.position) - lip : default;
                var axle = lip + new Vector3(HourLoop.X, HourLoop.Middle, Mathf.Clamp(eye.z, 44, 90));
                // A lap done: one low stroke, two for two. Whoever comes in with some already hears nothing of it.
                if (heard >= 0 && laps > heard && laps < 3) for (int i = 0; i < laps; i++) later.Enqueue(Time.time + i * 1.5f);
                heard = laps;
                if (later.Count > 0 && Time.time >= later.Peek()) { later.Dequeue(); ears?.Note(axle, .28f, .15f, true); }
                if (struck < 0) { strokes = 0; return; }
                int due = Mathf.Min(13, 1 + Mathf.FloorToInt(struck / Beat));
                if (due <= strokes) return;
                bool last = due == 13, fresh = struck - (due - 1) * Beat < .5f;
                strokes = due;
                if (!fresh) return;
                ears?.Note(axle, last ? .1875f : .375f, last ? .4f : .3f, true);
                // The thirteenth goes through every ring there is, once and slowly.
                if (last) for (int i = 0; i < HourTune.Rings; i++) { wheel.Strike(false, i); wheel.Strike(true, i); }
            }
            readonly Queue<float> later = new();

            // ---- the end: the lamp goes down, and one is by the gate again
            UnityEngine.UI.Image veil; float dark;
            void Veil(float dt)
            {
                var pc = PlayerController.instance;
                bool here = pc && pc.rb && room.inLibrary;
                var q = here ? room.doorFrame.InverseTransformPoint(pc.rb.position) - lip : default;
                inside = here && LibraryGravity.Workshop(q);
                WheelLap = here && entered < 0 && HourLoop.At(q.x, q.y, q.z, out _) ? laps : -1;
                float want = inside && entered >= 0 && entered < Stay + 1.5f ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Stay - 4, Stay - .5f, entered)) : 0;
                dark = want > dark ? want : Mathf.MoveTowards(dark, want, dt / 2.4f);
                if (dark <= 0) { if (veil && veil.gameObject.activeSelf) veil.gameObject.SetActive(false); return; }
                if (!veil)
                {
                    var sheet = new GameObject("The end of the hour");
                    sheet.transform.SetParent(room.transform, false);
                    var canvas = sheet.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30;
                    veil = new GameObject("Dusk").AddComponent<UnityEngine.UI.Image>();
                    veil.transform.SetParent(sheet.transform, false); veil.raycastTarget = false;
                    var r = veil.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                }
                veil.gameObject.SetActive(true);
                veil.color = new Color(.03f, .022f, .035f, dark);
            }
            internal void Leave()
            {
                WheelLap = -1;
                Open = false; laps = strokes = 0; heard = -1; struck = entered = -1; gate = wheel.Aside = 0; wheelPace = wheel.Pace = 1; later.Clear();
                takingGear = false; gearTakenAt = -1;
                if (room.hourGate) room.hourGate.enabled = true;
                dark = 0; if (veil) veil.gameObject.SetActive(false);
                foreach (var r in drawn) r.forceRenderingOff = true;
                Fine(false, default);
            }

            // ---- by hand
            static readonly Vector3 GearAt = new(15.8f, -26.03f, 55.05f), NoteAt = new(15.86f, -26.035f, 55.85f);
            static bool Mine => (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["brass_gear"] == true;
            bool takingGear;
            float gearTakenAt = -1;
            Note note, plate, passed;
            FineryStand fine;
            void Fine(bool visible, Vector3 eye)
            {
                if (fine == null && visible && Finery.Known && Finery.Ready) fine = new FineryStand(room.doorFrame, lip);
                if (fine != null && (visible || fineShown)) fine.Draw(visible, eye);
                fineShown = visible;
            }
            bool fineShown;
            internal Note Looked(Transform eye)
            {
                if (!inside || !eye || built < 4) return null;
                if (fine != null && fine.Reads(eye)) return plate ??= new Note { Text = Finery.Plate };
                if (fine != null && fine.Waits(eye)) return passed ??= new Note { Text = FineryKin.Text(0, "other") };
                var to = room.doorFrame.TransformPoint(lip + NoteAt) - eye.position;
                if (to.sqrMagnitude > 2 * 2 || Vector3.Angle(eye.forward, to) > 11)
                    return fineShown && fine != null && fine.Examined(eye) && !GearInReach(eye) ? room.kin?.Tag(0) : null;
                return note ??= new Note { Text = L.T("Тому, кто пришёл против стрелок.\n\nДвенадцать часов я собрал для всех: для гостей, для поездов, для снега. Тринадцатый оставил себе. В нём ничего не происходит, и поэтому в нём всё успеваешь.\n\nСова почти готова. Дорогу она уже знает. Не знает только, кому нести письмо.\n\nВозьми шестерёнку, она здесь лишняя. А когда часы пойдут, не пугайся: это значит, что я уже") };
            }
            bool GearInReach(Transform eye)
            {
                if (!inside || !Open || Mine || built < 4) return false;
                var to = room.doorFrame.TransformPoint(lip + GearAt) - eye.position;
                return to.sqrMagnitude <= 2.1f * 2.1f && Vector3.Angle(eye.forward, to) <= 13;
            }
            internal bool Take(Transform eye, bool pressed, KeyCode key, out string hint)
            {
                hint = "";
                if (inside && Open && fine != null && fine.Take(eye, pressed, key, out hint)) return true;
                if (!GearInReach(eye)) return false;
                hint = key + L.T("   Взять шестерёнку");
                if (pressed) { takingGear = true; NativeCabaretClient.TakeHourGear(); }
                return true;
            }

            // ---- drawn
            struct Clock { internal Vector3 At; internal Quaternion Turn; internal float R, Rod; }
            readonly List<Clock> clocks = new();
            Material paint; Mesh handsMesh, fittings;
            MeshRenderer walls, hands, owl, gear;
            Joinery moving;
            static readonly Vector3 OwlNeck = new(15.95f, -25.62f, 56.75f), Lamp = new(16.08f, -25.42f, 55.45f), Hanging = new(13.1f, -24.5f, 55.8f);

            MeshRenderer Piece(string name, Mesh mesh)
            {
                room.owned.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(room.doorFrame, false);
                go.transform.localPosition = lip;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = paint;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.forceRenderingOff = true;
                room.below.Add(r); drawn.Add(r);
                return r;
            }
            Joinery Pen() => new(new[] { (Lamp, 2.3f), (Hanging, 3.6f) });

            void BuildSome()
            {
                switch (built)
                {
                    case 0:
                        var ink = Joinery.Colours(); room.owned.Add(ink);
                        paint = new Material(room.tideWheels[0].GetComponent<MeshRenderer>().sharedMaterial) { name = "Workshop", mainTexture = ink };
                        if (paint.HasProperty("_Color")) paint.SetColor("_Color", Color.black);
                        if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", ink);
                        if (paint.HasProperty("_EmissionColor")) paint.SetColor("_EmissionColor", Color.white * 1.2f);
                        room.owned.Add(paint);
                        break;
                    case 1: var shell = Pen(); Shell(shell); walls = Piece("Clockmaker's room", shell.Finish("Clockmaker's room")); break;
                    case 2: var kit = Pen(); Bench(kit); Clocks(kit); fittings = kit.Finish("Clockmaker's things"); Piece("Clockmaker's things", fittings); break;
                    case 3:
                        var head = Pen(); OwlHead(head); owl = Piece("Owl's head", head.Finish("Owl's head")); owl.transform.localPosition = lip + OwlNeck;
                        var brass = Pen(); brass.From(GearAt); brass.Gear(default, Quaternion.identity, .075f, .02f, 9, Joinery.Brass);
                        gear = Piece("One gear too many", brass.Finish("One gear too many")); gear.transform.localPosition = lip + GearAt;
                        break;
                    case 4:
                        moving = Pen(); handsMesh = new Mesh { name = "Clock hands" }; handsMesh.MarkDynamic(); hands = Piece("Clock hands", handsMesh); Hands();
                        ring = room.ArtPart(room.doorFrame, "Side ring", "gear");
                        ring.localPosition = lip + new Vector3(6.05f, -25.62f, 55.8f);
                        var draw = ring.GetComponent<MeshRenderer>(); draw.forceRenderingOff = true; room.below.Add(draw); drawn.Add(draw);
                        break;
                    default: return;
                }
                built++;
            }

            internal void Draw(Vector3 eye)
            {
                if ((laps >= 2 || struck >= 0) && built < 5) BuildSome();
                float open = Mathf.SmoothStep(0, 1, gate);
                wheel.Aside = open;
                wheel.Gate.transform.localPosition = lip + Vector3.down * (1.35f * open);
                bool visible = gate > .001f && built >= 5;
                foreach (var r in drawn) r.forceRenderingOff = !visible;
                Fine(visible, eye);
                if (!inside || !Open) takingGear = false;
                if (!visible) return;
                wheel.Gate.forceRenderingOff |= gate >= 1;
                gear.forceRenderingOff = Mine;
                // Wait until the world has actually given the gear to this visitor.
                if (takingGear && gear.forceRenderingOff)
                {
                    takingGear = false;
                    gearTakenAt = Time.time;
                    room.libraryAcoustics?.Note(lip + GearAt, 1.25f, .13f, false);
                }
                ring.localRotation = Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, 100 * open);
                ring.localScale = Vector3.one * (.8f * Mathf.SmoothStep(.02f, 1, gate * 1.4f));
                // Once the hour has ended, return the hands to 12:59 for the next visit.
                if (entered >= Still ? eye.x > 6 : ticked >= 0) Hands();
                // Awake for the last quarter of a minute only, and in no hurry.
                float awake = entered < 0 ? 0 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Still + 3, Still + 8, entered));
                var to = eye - OwlNeck;
                float yaw = Mathf.Clamp(Mathf.DeltaAngle(-90, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -75, 75) * awake;
                owl.transform.localRotation = Quaternion.Euler(12 * (1 - awake), -90 + yaw, 0);
            }

            internal void Shine(LibraryLight pen, Vector3 eye, float time)
            {
                if (gate <= .001f || built < 5) return;
                float g = Mathf.SmoothStep(0, 1, gate), breath = .94f + .06f * Mathf.Sin(time * 1.7f);
                var warm = new Color(1, .72f, .36f);
                pen.Glow(lip + new Vector3(6.4f, -25.6f, 55.8f), 1.7f, warm, .2f * g, false);
                pen.Flat(lip + new Vector3(5.2f, -26.97f, 55.8f), 1.5f, warm, .22f * g, 0, 0);
                pen.Glow(lip + Lamp, .85f, warm, .5f * g * breath, false);
                pen.Glow(lip + Hanging + Vector3.down * .1f, 1.3f, warm, .42f * g * breath, false);
                if (!gear.forceRenderingOff) pen.Glow(lip + GearAt + Vector3.up * .05f, .2f, new Color(1, .84f, .5f), .3f + .12f * Mathf.Sin(time * 1.1f), true);
                else if (gearTakenAt >= 0 && time - gearTakenAt < .7f)
                {
                    // Nine teeth of light spring from the bench.
                    float t = (time - gearTakenAt) / .7f, radius = .075f + .14f * t;
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * (2 * Mathf.PI / 9) + t;
                        var offset = new Vector3(radius * Mathf.Cos(a), .04f + .24f * t, radius * Mathf.Sin(a));
                        pen.Glow(lip + GearAt + offset, .085f, warm, .85f * (1 - t * t), true);
                    }
                }
                float awake = entered < 0 ? 0 : Mathf.InverseLerp(Still + 3, Still + 6, entered);
                if (awake > 0)
                    for (int s = -1; s <= 1; s += 2)
                        pen.Glow(owl.transform.localPosition + owl.transform.localRotation * new Vector3(s * .062f, .06f, .115f), .12f, new Color(1, .86f, .5f), awake, false);
            }

            // Every one of them says a minute to one. When the hour ends they go again, one after another.
            int ticked = -1;
            void Hands()
            {
                moving.Clear();
                for (int i = 0; i < clocks.Count; i++)
                {
                    var c = clocks[i];
                    float on = entered < 0 ? 0 : Mathf.Max(0, entered - Still - i * (13f / clocks.Count));
                    float second = on > 0 ? Mathf.Floor(on) + Mathf.SmoothStep(0, 1, Mathf.Repeat(on, 1) * 5) - 1 : -1;
                    float minute = 59 + (on > 0 ? Mathf.SmoothStep(0, 1, on * 2.5f) + Mathf.Max(0, on - 1) / 60 : 0);
                    void Hand(float turn, float length, float width, float lift, int ink)
                    {
                        // (a face looks at one: its own left is one's right)
                        var q = c.Turn * Quaternion.Euler(0, 0, turn);
                        Vector3 P(float x, float y) => c.At + c.Turn * new Vector3(0, 0, lift) + q * new Vector3(x, y, 0) * c.R;
                        moving.Quad(P(-width, -length * .16f), P(width, -length * .16f), P(width * .45f, length), P(-width * .45f, length), c.Turn * Vector3.forward, ink);
                    }
                    Hand((12 + minute / 60) * 30, .5f, .06f, .012f, Joinery.Ink);
                    Hand(minute * 6, .78f, .042f, .017f, Joinery.Ink);
                    Hand(second * 6, .82f, .014f, .022f, Joinery.Copper);
                    if (c.Rod > 0)
                    {
                        float swing = 9 * Mathf.Clamp01(on / 4) * Mathf.Sin(on * Mathf.PI / Mathf.Sqrt(c.Rod * 2));
                        var q = c.Turn * Quaternion.Euler(0, 0, swing);
                        var pin = c.At + c.Turn * new Vector3(0, -c.R * .8f, .004f);
                        moving.Quad(pin + q * new Vector3(-.008f, -c.Rod, 0), pin + q * new Vector3(.008f, -c.Rod, 0), pin + q * new Vector3(.008f, 0, 0), pin + q * new Vector3(-.008f, 0, 0), c.Turn * Vector3.forward, Joinery.Brass);
                        moving.Disc(pin + q * new Vector3(0, -c.Rod, .004f), q, .055f, 10, Joinery.Brass);
                    }
                }
                moving.Into(handsMesh);
                // Few enough to be told apart at first, then a soft crowd of them.
                if (entered < Still) { ticked = -1; return; }
                int now = Mathf.FloorToInt((entered - Still) * 2.6f);
                if (now == ticked) return;
                ticked = now;
                int going = Mathf.Min(clocks.Count, 1 + (int)((entered - Still) / 13 * clocks.Count));
                var from = clocks[(now * 7) % going];
                room.libraryAcoustics?.Tock(lip + from.At, .8f + .06f * (now * 5 % 9), .1f);
            }

            // ---- the room itself, in metres from the well's lip (Authoring/hour_workshop.py has what is solid)
            static void Shell(Joinery p)
            {
                const float f = -27, top = -23.8f;
                Outside(p);
                // The passage: planks, dark panels, a brass line at the hand's height.
                for (int i = 0; i < 11; i++) p.Box(new Vector3(6.22f + i * .4f, f - .03f, 55.8f), new Vector3(.385f, .06f, 2), i % 2 == 0 ? Joinery.Oak : Joinery.Walnut);
                foreach (var (z, n) in new[] { (54.8f, Vector3.forward), (56.8f, Vector3.back) })
                {
                    p.Sheet(new Vector3(6.05f, f, z), new Vector3(4.35f, 0, 0), new Vector3(0, 2.65f, 0), 6, 4, n, Joinery.Night);
                    p.Box(new Vector3(8.23f, f + 1, z), new Vector3(4.3f, .05f, .06f), Joinery.Brass);
                    p.Box(new Vector3(8.23f, f + .06f, z), new Vector3(4.3f, .12f, .05f), Joinery.Walnut);
                }
                p.Sheet(new Vector3(6.05f, f + 2.65f, 54.8f), new Vector3(4.35f, 0, 0), new Vector3(0, 0, 2), 6, 3, Vector3.down, Joinery.Night);
                for (int i = 0; i < 3; i++)
                {
                    float x = 7 + i * 1.45f;
                    p.Box(new Vector3(x, f + 2.6f, 55.8f), new Vector3(.12f, .1f, 2), Joinery.Walnut);
                    foreach (float z in new[] { 54.84f, 56.76f }) p.Box(new Vector3(x, f + 1.3f, z), new Vector3(.12f, 2.6f, .08f), Joinery.Walnut);
                }
                // The floor, plank by plank, and a round rug.
                for (int i = 0; i < 18; i++) p.Sheet(new Vector3(10.4f, f, 52.2f + i * .4f), new Vector3(6, 0, 0), new Vector3(0, 0, .39f), 8, 1, Vector3.up, i % 3 == 1 ? Joinery.Walnut : Joinery.Oak);
                p.Sheet(new Vector3(10.4f, f - .02f, 52.2f), new Vector3(6, 0, 0), new Vector3(0, 0, 7.2f), 2, 2, Vector3.up, Joinery.Night);
                var flat = Quaternion.Euler(-90, 0, 0);
                p.From(default);
                p.Disc(new Vector3(13, f + .008f, 55.8f), flat, 1.35f, 28, Joinery.Wine);
                p.Disc(new Vector3(13, f + .012f, 55.8f), flat, 1.2f, 28, Joinery.Teal);
                p.Disc(new Vector3(13, f + .016f, 55.8f), flat, .5f, 20, Joinery.Wine);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6;
                    p.Box(new Vector3(13 + Mathf.Sin(a) * .98f, f + .014f, 55.8f + Mathf.Cos(a) * .98f), new Vector3(i % 3 == 0 ? .07f : .035f, .012f, .22f), Joinery.Brass, i * 30);
                }
                void Wall(Vector3 from, Vector3 along, Vector3 n)
                {
                    int cuts = Mathf.CeilToInt(along.magnitude / .6f);
                    p.Sheet(from, along, new Vector3(0, 1.05f, 0), cuts, 2, n, Joinery.Oak);
                    p.Sheet(from + Vector3.up * 1.05f, along, new Vector3(0, 2.15f, 0), cuts, 4, n, Joinery.Slate);
                    var middle = from + along * .5f + n * .025f;
                    var size = new Vector3(Mathf.Abs(along.x) + .02f, 0, Mathf.Abs(along.z) + .02f);
                    p.Box(middle + Vector3.up * 1.05f, size + new Vector3(n.x * n.x * .05f, .07f, n.z * n.z * .05f), Joinery.Walnut);
                    p.Box(middle + Vector3.up * 1.1f, size + new Vector3(n.x * n.x * .03f, .02f, n.z * n.z * .03f), Joinery.Brass);
                    p.Box(middle + Vector3.up * .07f, size + new Vector3(n.x * n.x * .04f, .14f, n.z * n.z * .04f), Joinery.Walnut);
                    int stiles = Mathf.CeilToInt(along.magnitude / .8f);
                    for (int i = 0; i <= stiles; i++) p.Box(from + along * (i / (float)stiles) + n * .015f + Vector3.up * .58f, new Vector3(.07f, .9f, .07f) - new Vector3(Mathf.Abs(n.x), 0, Mathf.Abs(n.z)) * .035f, Joinery.Walnut);
                }
                Wall(new Vector3(16.4f, f, 52.2f), new Vector3(0, 0, 7.2f), Vector3.left);
                Wall(new Vector3(10.4f, f, 52.2f), new Vector3(6, 0, 0), Vector3.forward);
                Wall(new Vector3(10.4f, f, 59.4f), new Vector3(6, 0, 0), Vector3.back);
                Wall(new Vector3(10.4f, f, 52.2f), new Vector3(0, 0, 2.6f), Vector3.right);
                Wall(new Vector3(10.4f, f, 56.8f), new Vector3(0, 0, 2.6f), Vector3.right);
                p.Sheet(new Vector3(10.4f, f + 2.65f, 54.8f), new Vector3(0, 0, 2), new Vector3(0, .55f, 0), 3, 1, Vector3.right, Joinery.Slate);
                foreach (float z in new[] { 54.76f, 56.84f }) p.Box(new Vector3(10.42f, f + 1.35f, z), new Vector3(.12f, 2.7f, .1f), Joinery.Brass);
                p.Box(new Vector3(10.42f, f + 2.69f, 55.8f), new Vector3(.12f, .1f, 2.18f), Joinery.Brass);
                p.Sheet(new Vector3(10.4f, top, 52.2f), new Vector3(6, 0, 0), new Vector3(0, 0, 7.2f), 9, 10, Vector3.down, Joinery.Night);
                for (int i = 0; i < 5; i++) p.Box(new Vector3(13.4f, top - .08f, 53 + i * 1.4f), new Vector3(6, .16f, .16f), Joinery.Walnut);
                // Wheels put up under the ceiling, out of the way.
                foreach (var (x, z, r, teeth) in new[] { (11.6f, 53.7f, .42f, 18), (12.2f, 54.2f, .3f, 13), (14.6f, 57.9f, .5f, 21), (15.2f, 57.2f, .33f, 14) })
                    p.Gear(new Vector3(x, top - .21f, z), Quaternion.identity, r, .05f, teeth, r > .4f ? Joinery.Copper : Joinery.Brass);
                // The hanging lamp.
                p.Box(Hanging + Vector3.up * .42f, new Vector3(.02f, .6f, .02f), Joinery.Brass);
                p.Turned(Hanging, Joinery.Brass, 12, (.1f, .05f), (.06f, .2f), (-.02f, .3f), (-.03f, .3f));
                p.Lit = true; p.Turned(Hanging, Joinery.Glow, 10, (.03f, .03f), (-.03f, .09f), (-.1f, .07f), (-.13f, .01f)); p.Lit = false;
            }

            // From the wheel it is a dark shape among the stars and no more: nothing within shows through its walls.
            static void Outside(Joinery p)
            {
                void Hull(float x0, float x1, float y0, float y1, float z0, float z1, bool west)
                {
                    Vector3 a = new(x0, y0, z0), x = new(x1 - x0, 0, 0), y = new(0, y1 - y0, 0), z = new(0, 0, z1 - z0);
                    p.Sheet(a, x, y, 1, 1, Vector3.back, Joinery.Shade); p.Sheet(a + z, x, y, 1, 1, Vector3.forward, Joinery.Shade);
                    p.Sheet(a, x, z, 1, 1, Vector3.down, Joinery.Shade); p.Sheet(a + y, x, z, 1, 1, Vector3.up, Joinery.Shade);
                    if (!west) return;
                    p.Sheet(a, y, new Vector3(0, 0, 2.5f), 1, 1, Vector3.left, Joinery.Shade);
                    p.Sheet(a + z, y, new Vector3(0, 0, -2.5f), 1, 1, Vector3.left, Joinery.Shade);
                    p.Sheet(new Vector3(x0, -24.3f, 54.6f), new Vector3(0, y1 + 24.3f, 0), new Vector3(0, 0, 2.4f), 1, 1, Vector3.left, Joinery.Shade);
                }
                Hull(6.1f, 10.35f, -27.15f, -24.25f, 54.58f, 57.02f, false);
                Hull(10.3f, 16.5f, -27.15f, -23.7f, 52.1f, 59.5f, true);
            }

            static void Bench(Joinery p)
            {
                const float f = -27, t = -26.05f;
                p.From(default);
                p.Box(new Vector3(15.96f, t - .035f, 55.8f), new Vector3(.88f, .07f, 3.44f), Joinery.Oak);
                p.Box(new Vector3(15.54f, t - .035f, 55.8f), new Vector3(.02f, .05f, 3.4f), Joinery.Brass);
                p.Box(new Vector3(16, t - .15f, 55.8f), new Vector3(.74f, .16f, 3.2f), Joinery.Walnut);
                foreach (float z in new[] { 54.25f, 57.35f }) foreach (float x in new[] { 15.66f, 16.28f }) p.Box(new Vector3(x, (f + t) / 2 - .1f, z), new Vector3(.1f, .78f, .1f), Joinery.Walnut);
                for (int i = 0; i < 4; i++)
                {
                    p.Box(new Vector3(15.62f, t - .15f, 54.62f + i * .79f), new Vector3(.03f, .11f, .66f), Joinery.Oak);
                    p.Turned(new Vector3(15.595f, t - .16f, 54.62f + i * .79f), Joinery.Brass, 7, (.02f, .004f), (.01f, .022f), (-.01f, .022f), (-.02f, .004f));
                }
                p.Box(new Vector3(16.05f, f + .22f, 55.8f), new Vector3(.55f, .05f, 3.1f), Joinery.Oak);
                foreach (var (z, w, h, c) in new[] { (54.7f, .5f, .3f, Joinery.Wine), (55.4f, .4f, .22f, Joinery.Teal), (56.3f, .62f, .34f, Joinery.Oak), (57, .36f, .2f, Joinery.Slate) }) p.Box(new Vector3(16.05f, f + .245f + h / 2, z), new Vector3(.4f, h, w), c);
                // The green cloth, the note on it, the gear beside.
                p.Box(new Vector3(15.86f, t + .004f, 55.45f), new Vector3(.5f, .008f, 1.25f), Joinery.Teal);
                p.Box(NoteAt + Vector3.down * .004f, new Vector3(.27f, .004f, .36f), Joinery.Paper, -8);
                for (int i = 0; i < 9; i++) p.Box(NoteAt + Quaternion.Euler(0, -8, 0) * new Vector3(-.1f + i * .022f, -.001f, i == 8 ? .07f : 0), new Vector3(.005f, .001f, i == 8 ? .13f : i % 3 == 2 ? .2f : .27f), Joinery.Ink, -8);
                p.Log(NoteAt + new Vector3(.02f, .01f, -.27f), NoteAt + new Vector3(.12f, .012f, -.2f), .006f, Joinery.Ink);
                // Tools in a row, a loupe, small wheels.
                for (int i = 0; i < 6; i++)
                {
                    var a = new Vector3(15.78f, t + .018f, 54.2f + i * .075f);
                    p.Log(a, a + new Vector3(.09f + .008f * i, 0, .01f), .012f, i % 2 == 0 ? Joinery.Wine : Joinery.Walnut);
                    p.Log(a + new Vector3(.09f, 0, .01f), a + new Vector3(.21f + .012f * i, 0, .016f), .004f, Joinery.Steel);
                }
                p.Turned(new Vector3(16.12f, t, 54.55f), Joinery.Ink, 10, (.09f, .028f), (.09f, .036f), (.03f, .03f), (0, .045f));
                for (int i = 0; i < 9; i++) p.Gear(new Vector3(16.12f + .1f * Mathf.Sin(i * 2.4f) * (i % 3), t + .008f + .006f * (i % 2), 56.22f + .085f * Mathf.Cos(i * 2.4f) * (1 + i % 3)), Quaternion.identity, .025f + .011f * (i % 3), .008f, 7 + i % 4, i % 2 == 0 ? Joinery.Brass : Joinery.Copper);
                // The lamp: a brass foot, a bent stem, a green shade.
                p.Turned(new Vector3(Lamp.x + .1f, t, Lamp.z), Joinery.Brass, 12, (.05f, .03f), (.03f, .09f), (0, .11f));
                p.Log(new Vector3(Lamp.x + .1f, t + .04f, Lamp.z), new Vector3(Lamp.x + .14f, Lamp.y + .08f, Lamp.z), .012f, Joinery.Brass);
                p.Log(new Vector3(Lamp.x + .14f, Lamp.y + .08f, Lamp.z), Lamp + Vector3.up * .15f, .012f, Joinery.Brass);
                p.Turned(Lamp, Joinery.Teal, 12, (.16f, .03f), (.13f, .09f), (.02f, .17f), (.01f, .17f));
                p.Lit = true; p.Turned(Lamp, Joinery.Glow, 9, (.07f, .02f), (.02f, .055f), (-.03f, .05f), (-.05f, .01f)); p.Lit = false;
                // The owl. One side is plated, feather by feather; the other is still open, and there are wheels in it.
                var o = new Vector3(OwlNeck.x, t, OwlNeck.z);
                p.Turned(o, Joinery.Walnut, 12, (.05f, .13f), (.045f, .15f), (0, .16f));
                p.Turned(o + Vector3.up * .05f, Joinery.Slate, 10, (.36f, .05f), (.3f, .1f), (.16f, .13f), (.04f, .1f), (0, .05f));
                for (int row = 0; row < 5; row++) for (int i = 0; i < 5; i++)
                {
                    float a = -175 + i * 34 + row % 2 * 17, h = .09f + row * .058f, r = Mathf.Lerp(.137f, .105f, row / 4f);
                    var q = Quaternion.Euler(0, a, 0);
                    p.Box(o + new Vector3(0, .05f + h, 0) + q * new Vector3(0, 0, r), new Vector3(.062f, .068f, .012f), (row + i) % 3 == 0 ? Joinery.Copper : Joinery.Brass, a);
                }
                p.Gear(o + new Vector3(-.11f, .26f, .075f), Quaternion.Euler(0, 0, 90) * Quaternion.Euler(-20, 0, 0), .062f, .012f, 11, Joinery.Brass);
                p.Gear(o + new Vector3(-.125f, .17f, .05f), Quaternion.Euler(0, 0, 90) * Quaternion.Euler(-14, 0, 0), .045f, .012f, 9, Joinery.Copper);
                p.Gear(o + new Vector3(-.115f, .33f, .035f), Quaternion.Euler(0, 0, 90), .034f, .012f, 8, Joinery.Steel);
                foreach (float z in new[] { -.05f, .05f }) for (int k = -1; k <= 1; k++) p.Log(o + new Vector3(-.09f, .06f, z), o + new Vector3(-.15f, .05f, z + k * .025f), .009f, Joinery.Brass);
                // Its other wing lies beside it.
                for (int i = 0; i < 6; i++) p.Box(o + new Vector3(-.12f + i * .035f, .012f + i * .004f, .32f + .01f * i), new Vector3(.04f, .008f, .26f - .028f * i), i % 2 == 0 ? Joinery.Brass : Joinery.Copper, 6 * i - 12);
                // The stool, the drawers, books on them.
                p.Turned(new Vector3(14.75f, f, 57.1f), Joinery.Wine, 12, (.52f, .17f), (.49f, .2f), (.45f, .19f));
                for (int i = 0; i < 3; i++) { var q = Quaternion.Euler(0, i * 120, 0); p.Log(new Vector3(14.75f, f + .46f, 57.1f) + q * new Vector3(.09f, 0, 0), new Vector3(14.75f, f, 57.1f) + q * new Vector3(.2f, 0, 0), .022f, Joinery.Walnut); }
                p.Box(new Vector3(12.2f, f + .625f, 59.12f), new Vector3(1.6f, 1.25f, .54f), Joinery.Walnut);
                p.Box(new Vector3(12.2f, f + 1.26f, 59.11f), new Vector3(1.68f, .04f, .6f), Joinery.Oak);
                for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++)
                {
                    var c = new Vector3(11.58f + x * .31f, f + .2f + y * .225f, 58.845f);
                    p.Box(c, new Vector3(.27f, .19f, .03f), Joinery.Oak);
                    p.Box(c + new Vector3(0, 0, -.02f), new Vector3(.07f, .02f, .02f), Joinery.Brass);
                }
                // A round window, and in it a night that is nowhere on the map.
                var pane = new Vector3(13.2f, f + 2.02f, 52.24f);
                p.Lit = true; p.Disc(pane, Quaternion.identity, .56f, 28, Joinery.Moonlight); p.Disc(pane + new Vector3(.17f, .15f, .004f), Quaternion.identity, .15f, 18, Joinery.Glow); p.Lit = false;
                p.Rim(pane + new Vector3(0, 0, .02f), Quaternion.identity, .55f, .66f, .06f, 28, Joinery.Brass);
                p.Box(pane + new Vector3(0, 0, .02f), new Vector3(1.12f, .03f, .03f), Joinery.Brass); p.Box(pane + new Vector3(0, 0, .02f), new Vector3(.03f, 1.12f, .03f), Joinery.Brass);
            }

            void Clocks(Joinery p)
            {
                const float f = -27;
                clocks.Clear();
                void Face(Vector3 at, float yaw, float r, int wood, float rod = 0, bool square = false)
                {
                    // (a face looks along its own +z)
                    var q = Quaternion.Euler(0, yaw, 0);
                    p.From(default);
                    if (square) p.Box(at + q * new Vector3(0, 0, -.054f), new Vector3(r * 2.5f, r * 2.5f, .1f), wood, yaw);
                    else { p.Rim(at + q * new Vector3(0, 0, -.02f), q, r * .98f, r * 1.2f, .13f, 18, wood); }
                    p.Rim(at + q * new Vector3(0, 0, .006f), q, r * .95f, r * 1.04f, .03f, 18, Joinery.Brass);
                    p.Disc(at, q, r, 18, Joinery.Paper);
                    for (int i = 0; i < 12; i++)
                    {
                        var h = q * Quaternion.Euler(0, 0, -30 * i);
                        float wide = i % 3 == 0 ? .05f : .025f;
                        p.Quad(at + h * new Vector3(-wide * r, .7f * r, .004f), at + h * new Vector3(wide * r, .7f * r, .004f), at + h * new Vector3(wide * r, .9f * r, .004f), at + h * new Vector3(-wide * r, .9f * r, .004f), q * Vector3.forward, Joinery.Ink);
                    }
                    if (rod > 0) p.Box(at + q * new Vector3(0, -r - rod * .55f, -.05f), new Vector3(.17f, rod * 1.35f, .035f), wood, yaw);
                    clocks.Add(new Clock { At = at, Turn = q, R = r, Rod = rod });
                }
                // Over the bench, looking west.
                Face(new Vector3(16.32f, f + 2.3f, 55.8f), -90, .3f, Joinery.Walnut, .42f);
                Face(new Vector3(16.32f, f + 2.1f, 54.8f), -90, .18f, Joinery.Oak, 0, true);
                // (the corner beside, x 15.1..16.3, z 52.4..53.6, is kept clear up to 2.4 m)
                Face(new Vector3(16.32f, f + 2.5f, 54.05f), -90, .19f, Joinery.Copper);
                Face(new Vector3(16.32f, f + 2.25f, 57), -90, .2f, Joinery.Copper);
                Face(new Vector3(16.32f, f + 2.62f, 57.9f), -90, .16f, Joinery.Oak);
                // Either side of the way in, looking east.
                Face(new Vector3(10.48f, f + 2.15f, 53.6f), 90, .32f, Joinery.Walnut);
                Face(new Vector3(10.48f, f + 1.6f, 52.8f), 90, .15f, Joinery.Oak, 0, true);
                Face(new Vector3(10.48f, f + 2.3f, 57.7f), 90, .24f, Joinery.Oak, .36f);
                Face(new Vector3(10.48f, f + 1.75f, 58.6f), 90, .17f, Joinery.Copper);
                // By the window, looking north; over the drawers, looking south.
                Face(new Vector3(11.7f, f + 2.15f, 52.28f), 0, .25f, Joinery.Copper);
                Face(new Vector3(14.75f, f + 2.3f, 52.28f), 0, .2f, Joinery.Walnut, .34f);
                Face(new Vector3(14.15f, f + 1.45f, 52.28f), 0, .13f, Joinery.Oak, 0, true);
                Face(new Vector3(10.48f, f + 2.62f, 54.3f), 90, .16f, Joinery.Walnut, .3f);
                Face(new Vector3(12.2f, f + 2.35f, 59.32f), 180, .27f, Joinery.Walnut);
                Face(new Vector3(13.7f, f + 1.95f, 59.32f), 180, .21f, Joinery.Oak, .36f);
                Face(new Vector3(14.6f, f + 2.4f, 59.32f), 180, .17f, Joinery.Copper);
                Face(new Vector3(11.75f, f + 1.42f, 58.96f), 180, .1f, Joinery.Walnut, 0, true);
                Face(new Vector3(12.6f, f + 1.44f, 58.96f), 180, .12f, Joinery.Copper);
                // The tall one in the corner.
                p.Box(new Vector3(16.08f, f + .2f, 59), new Vector3(.62f, .4f, .74f), Joinery.Walnut);
                p.Box(new Vector3(16.14f, f + 1, 59), new Vector3(.5f, 1.25f, .56f), Joinery.Oak);
                p.Box(new Vector3(15.885f, f + 1.02f, 59), new Vector3(.02f, 1, .34f), Joinery.Night);
                p.Box(new Vector3(16.08f, f + 1.95f, 59), new Vector3(.62f, .7f, .74f), Joinery.Walnut);
                p.Box(new Vector3(16.08f, f + 2.33f, 59), new Vector3(.7f, .06f, .8f), Joinery.Brass);
                Face(new Vector3(15.76f, f + 1.96f, 59), -90, .27f, Joinery.Oak);
                var tall = clocks[clocks.Count - 1]; clocks.RemoveAt(clocks.Count - 1);
                clocks.Add(new Clock { At = tall.At, Turn = tall.Turn, R = tall.R });
                clocks.Add(new Clock { At = new Vector3(15.86f, f + 1.5f, 59), Turn = tall.Turn, R = .001f, Rod = .7f });
            }

            static void OwlHead(Joinery p)
            {
                p.From(OwlNeck);
                p.Turned(default, Joinery.Copper, 10, (.17f, .02f), (.15f, .08f), (.08f, .118f), (.01f, .1f), (0, .05f));
                var q = Quaternion.identity;
                foreach (int s in new[] { -1, 1 })
                {
                    p.Rim(new Vector3(s * .058f, .07f, .1f), q, .036f, .056f, .04f, 12, Joinery.Brass);
                    p.Disc(new Vector3(s * .058f, .07f, .108f), q, .037f, 12, Joinery.Ink);
                    p.Box(new Vector3(s * .075f, .175f, .01f), new Vector3(.03f, .07f, .03f), Joinery.Brass);
                }
                p.Box(new Vector3(0, .04f, .128f), new Vector3(.024f, .045f, .03f), Joinery.Brass);
            }
        }

        // Plain shapes with the lamplight already in them: how light a corner is lies along the palette's row.
        internal sealed class Joinery
        {
            internal const int Night = 0, Slate = 1, Oak = 2, Walnut = 3, Brass = 4, Copper = 5, Steel = 6, Teal = 7, Wine = 8, Paper = 9, Ink = 10, Glow = 11, Moonlight = 12, Shade = 13;
            const int Rows = 16;
            static readonly int[] Tints = { 0x18203c, 0x35466e, 0xa86c3c, 0x6d4028, 0xf0b452, 0xd07a48, 0xb8c4d4, 0x2a7d78, 0x8c2f3c, 0xf8ecc8, 0x1c1a24, 0xffe6a8, 0x5f86d0, 0x0a0d1e, 0, 0 };
            readonly List<Vector3> v = new(); readonly List<Vector2> uv = new(); readonly List<int> t = new();
            readonly (Vector3 at, float power)[] lamps;
            Vector3 origin;
            internal bool Lit;

            internal Joinery((Vector3, float)[] lights) { lamps = lights; }
            internal static Texture2D Colours()
            {
                var tex = new Texture2D(64, Rows, TextureFormat.RGB24, false) { name = "Workshop colours", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < Rows; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        int rgb = Tints[y]; float l = x / 63f;
                        var c = new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
                        // In the dark things go blue, in the light a little gold.
                        var tone = Color.Lerp(new Color(.1f, .13f, .24f), new Color(1.06f, .98f, .86f), Mathf.SmoothStep(0, 1, l));
                        tex.SetPixel(x, y, new Color(c.r * tone.r, c.g * tone.g, c.b * tone.b));
                    }
                tex.Apply(false, true);
                return tex;
            }
            /// Where this piece will stand, for the light on it (its own points are written from there).
            internal void From(Vector3 at) => origin = at;
            internal void Clear() { v.Clear(); uv.Clear(); t.Clear(); }

            float Light(Vector3 p, Vector3 n)
            {
                if (Lit) return .97f;
                float sum = .13f + .06f * n.y;
                foreach (var (at, power) in lamps)
                {
                    var to = at - p; float d = to.magnitude;
                    sum += power * Mathf.Max(.08f, Vector3.Dot(n, to / Mathf.Max(d, .01f)) * .85f + .15f) / (2.2f + d * d);
                }
                return Mathf.Clamp(sum, .02f, .97f);
            }
            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, int ink)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) (b, d) = (d, b);
                int i = v.Count; float row = (ink + .5f) / Rows;
                n = n.normalized;
                foreach (var p in stackalloc[] { a, b, c, d }) { v.Add(p); uv.Add(new Vector2(Light(origin + p, n), row)); }
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            /// A large face in pieces, so that the light can fall off along it.
            internal void Sheet(Vector3 from, Vector3 x, Vector3 y, int across, int up, Vector3 n, int ink)
            {
                for (int j = 0; j < up; j++) for (int i = 0; i < across; i++)
                {
                    var a = from + x * (i / (float)across) + y * (j / (float)up);
                    Quad(a, a + x / across, a + x / across + y / up, a + y / up, n, ink);
                }
            }
            internal void Box(Vector3 at, Vector3 size, int ink, float yaw = 0)
            {
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3 x = q * Vector3.right * size.x / 2, y = Vector3.up * size.y / 2, z = q * Vector3.forward * size.z / 2;
                void Side(Vector3 n, Vector3 u, Vector3 w) => Quad(at + n - u - w, at + n + u - w, at + n + u + w, at + n - u + w, n.normalized, ink);
                Side(x, y, z); Side(-x, y, z); Side(y, x, z); Side(-y, x, z); Side(z, x, y); Side(-z, x, y);
            }
            /// Facing along q's own +z.
            internal void Disc(Vector3 at, Quaternion q, float r, int sides, int ink)
            {
                var n = q * Vector3.forward;
                for (int i = 0; i < sides; i += 2)
                {
                    Vector3 P(int k) { float a = 2 * Mathf.PI * k / sides; return at + q * new Vector3(r * Mathf.Sin(a), r * Mathf.Cos(a), 0); }
                    Quad(at, P(i), P(i + 1), P(i + 2), n, ink);
                }
            }
            /// A flat hoop with its outer and inner edge, facing +z.
            internal void Rim(Vector3 at, Quaternion q, float inner, float outer, float deep, int sides, int ink)
            {
                var n = q * Vector3.forward;
                for (int i = 0; i < sides; i++)
                {
                    Vector3 D(int k) { float a = 2 * Mathf.PI * k / sides; return q * new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0); }
                    Vector3 a = D(i), b = D(i + 1), f = at + n * deep / 2, k = at - n * deep / 2, m = (a + b).normalized;
                    Quad(f + a * inner, f + a * outer, f + b * outer, f + b * inner, n, ink);
                    Quad(f + a * outer, k + a * outer, k + b * outer, f + b * outer, m, ink);
                    Quad(f + a * inner, k + a * inner, k + b * inner, f + b * inner, -m, ink);
                }
            }
            /// Turned about the upright through `at`: (height, radius), from the top down. The top is closed.
            internal void Turned(Vector3 at, int ink, int sides, params (float y, float r)[] rings)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a = 2 * Mathf.PI * i / sides, b = 2 * Mathf.PI * (i + 1) / sides, m = (a + b) / 2;
                    Vector3 A = new(Mathf.Sin(a), 0, Mathf.Cos(a)), B = new(Mathf.Sin(b), 0, Mathf.Cos(b)), M = new(Mathf.Sin(m), 0, Mathf.Cos(m));
                    Vector3 P(Vector3 d, int k) => at + d * rings[k].r + Vector3.up * rings[k].y;
                    var top = at + Vector3.up * rings[0].y;
                    Quad(top, P(A, 0), (P(A, 0) + P(B, 0)) / 2, P(B, 0), Vector3.up, ink);
                    for (int k = 0; k + 1 < rings.Length; k++)
                    {
                        float down = rings[k].y - rings[k + 1].y, wider = rings[k + 1].r - rings[k].r;
                        Quad(P(A, k), P(A, k + 1), P(B, k + 1), P(B, k), (M * Mathf.Max(down, .0001f) + Vector3.up * wider).normalized, ink);
                    }
                }
            }
            internal void Log(Vector3 a, Vector3 b, float r, int ink)
            {
                var along = (b - a).normalized;
                var x = Vector3.Cross(Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up, along).normalized; var y = Vector3.Cross(along, x);
                for (int i = 0; i < 6; i++)
                {
                    float p = i * Mathf.PI / 3, q = (i + 1) * Mathf.PI / 3, m = (p + q) / 2;
                    Vector3 P = (x * Mathf.Cos(p) + y * Mathf.Sin(p)) * r, Q = (x * Mathf.Cos(q) + y * Mathf.Sin(q)) * r, M = x * Mathf.Cos(m) + y * Mathf.Sin(m);
                    Quad(a + P, a + Q, b + Q, b + P, M, ink);
                    Quad(b, b + P, b + (P + Q) / 2, b + Q, along, ink);
                }
            }
            /// Lying flat unless turned: teeth all round, a hole in the middle, both faces.
            internal void Gear(Vector3 at, Quaternion q, float r, float thick, int teeth, int ink)
            {
                int n = teeth * 4;
                Vector3 up = q * Vector3.up * thick / 2;
                Vector3 P(int k, float to) { float a = 2 * Mathf.PI * k / n; return q * new Vector3(Mathf.Sin(a) * to, 0, Mathf.Cos(a) * to); }
                for (int k = 0; k < n; k++)
                {
                    float o = r * (k % 4 < 2 ? 1 : .84f), was = r * ((k + n - 1) % 4 < 2 ? 1 : .84f), hole = r * .3f;
                    Vector3 a = P(k, o), b = P(k + 1, o), c = P(k, hole), d = P(k + 1, hole);
                    foreach (int s in new[] { 1, -1 }) Quad(at + up * s + c, at + up * s + a, at + up * s + b, at + up * s + d, up * s, ink);
                    Quad(at + up + a, at - up + a, at - up + b, at + up + b, a + b, ink);
                    Quad(at + up + c, at - up + c, at - up + d, at + up + d, -(c + d), ink);
                    if (o != was) Quad(at + up + a, at - up + a, at - up + P(k, was), at + up + P(k, was), Vector3.Cross(up, a) * (o > was ? -1 : 1), ink);
                }
            }
            internal void Into(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            }
            internal Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                Into(mesh); mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }

    // The gear from the workshop, on whoever has one: small, at the hip, seen by everybody.
    internal static class HourGear
    {
        const string Name = "Christmas wardrobe • hour gear"; // (a copied robot is stripped of these: NativeGuestView.PrepareVisual)
        internal const string Socket = "Cosmetic Parent - Body Bottom";
        /// Which way round from the front it hangs, and how far out a robot in no costume comes there.
        internal const float Side = 38, Bare = .31f;
        static Mesh mesh; static Material paint;

        internal static void Wear(Transform mount, bool on, float hip, bool own)
        {
            if (!mount) return;
            var had = mount.Find(Name);
            var turn = Quaternion.Euler(0, Side, 0);
            var at = turn * Vector3.forward * (hip + .014f) + Vector3.up * .15f;
            if (had && had.gameObject.activeSelf)
            {
                if (on) had.localPosition = at;
                else { had.gameObject.SetActive(false); Object.Destroy(had.gameObject); }
                return;
            }
            if (!on) return;
            if (!mesh)
            {
                var p = new Places.Joinery(new[] { (new Vector3(.3f, .5f, .6f), 1.6f) });
                var face = Quaternion.Euler(90, 0, 0);
                p.Gear(default, face, .085f, .02f, 9, Places.Joinery.Brass);
                p.Gear(new Vector3(0, 0, .014f), face, .045f, .014f, 7, Places.Joinery.Copper);
                p.Log(new Vector3(0, .07f, 0), new Vector3(0, .14f, -.01f), .006f, Places.Joinery.Brass);
                mesh = p.Finish("Hour gear");
            }
            if (!paint)
            {
                var ink = Places.Joinery.Colours();
                paint = new Material(Shader.Find("Standard")) { name = "Hour gear", mainTexture = ink };
                paint.SetFloat("_Metallic", .35f); paint.SetFloat("_Glossiness", .55f);
                paint.EnableKeyword("_EMISSION"); paint.SetTexture("_EmissionMap", ink); paint.SetColor("_EmissionColor", Color.white * .22f);
            }
            var go = new GameObject(Name);
            go.transform.SetParent(mount, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            if (own) go.layer = LayerMask.NameToLayer("PlayerVisuals");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }
    }
}
