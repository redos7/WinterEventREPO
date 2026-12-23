using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The main hall's lighting scenes (2.19). The host picks one on the console's «Свет» page; the world keeps it
    // (Server/src/hall_lights.rs), so every client lights the hall the same way, late arrivals included, and it outlasts a
    // restart. A scene is a set of levels: for the hall's own lamps (the chandeliers, the house lamp, the table candles, the
    // curtain washes and the stage's key, the garlands and their pools, the tree, the star over the stage, the players'
    // ambient) and for a few fixtures only some scenes light (a back light on the stage, a follow spot, coloured moving
    // spots and a mirror ball for dancing, a slow colour wash, a flood for full light). A change fades over FadeSeconds.
    // Only the hall: the moon, its light through the windows and the vault, and everything out of doors stay as NightLevels
    // has them.
    //
    // The hall's lamps keep their own animation (VenuePracticalLights, CandlelightEncore, FestiveLights): this runs after
    // them every frame and scales what they set; a level it did not write itself is taken as the lamp's new own level.
    [DefaultExecutionOrder(16300)]
    internal sealed class HallLightScenes : MonoBehaviour
    {
        // What a scene sets, channel by channel.
        internal const int House = 0, Amber = 1, Candles = 2, Wash = 3, Key = 4, Garland = 5, Pools = 6, Tree = 7, Star = 8, Ambient = 9,
            Back = 10, Follow = 11, Movers = 12, Ball = 13, Colour = 14, Flood = 15, Breathe = 16, Chase = 17,
            // 2.30.2, the show rig (HallShowRig): moving heads over the stage and the dance floor, footlights, uplights on the
            // walls' ribs, the blinders' swell on a drop, the audience washes. Emissive fittings and beam meshes, no real lights.
            Heads = 18, Foot = 19, Up = 20, Blinder = 21, Crowd = 22, Channels = 23;
        // The hall's own lamps: what «Яркость зала» turns down. The stage's light and the fixtures of a show are not.
        static readonly bool[] Dimmable = { true, true, true, true, false, true, true, true, false, false, false, false, false, false, true, true, false, false, false, false, true, false, true };
        internal static readonly string[] Ids = { "evening", "concert", "cinema", "dance", "slow_dance", "full_light", "disco", "club", "romance", "show" };
        internal static readonly string[] Names = { L.T("Вечер"), L.T("Концерт"), L.T("Кино"), L.T("Танцы"), L.T("Медленный танец"), L.T("Полный свет"), L.T("Дискотека"), L.T("Клуб"), L.T("Романтика"), L.T("Шоу") };
        internal static readonly string[] Hints = { L.T("обычный свет вечера"), L.T("сцена в свете, пушка на ведущем"), L.T("зал гаснет для экрана"), L.T("лучи и зеркальный шар"), L.T("полумрак и свечи"), L.T("для объявлений и наград"),
            L.T("шар и цветные лучи, весело"), L.T("темно, яркие лучи, вспышка на дропе"), L.T("тёплый полумрак, свечи, медленные лучи"), L.T("сцена ярко, зал в темноте, пушка на микрофоне") };
        /// The first six are what every world and every client since 2.19 knows; the rest only a world listing `hall_scenes_more`.
        internal const int Classic = 6;
        static readonly float[][] Looks =
        {
            //          House Amber Cand  Wash  Key   Garl  Pool  Tree  Star  Amb   Back  Foll  Movr  Ball  Colr  Flood Brth  Chase  Heads Foot  Up    Blind Crowd
            new float[]{ 1,    1,    1,    1,    1,    1,    1,    1,    1,    1,    0,    0,    0,    0,    0,    0,    0,    0,     0,    .40f, .35f, 0,    0 },     // evening
            new float[]{ .06f, 0,    .60f, 1.6f, 1.8f, .45f, .28f, .45f, 1,    .55f, 1,    1,    0,    0,    0,    0,    1,    0,     .55f, 1,    .45f, 0,    .15f },  // concert
            new float[]{ .02f, 0,    .55f, 0,    0,    .08f, .08f, .18f, .05f, .40f, 0,    0,    0,    0,    0,    0,    0,    0,     0,    0,    0,    0,    0 },     // cinema
            new float[]{ .03f, 0,    .45f, .30f, .20f, 1,    .35f, .40f, .50f, .50f, 0,    0,    1,    1,    0,    0,    0,    1,     .70f, .35f, .70f, 0,    .30f },  // dance
            new float[]{ .22f, .15f, 1.5f, .35f, .30f, .55f, .35f, .70f, .60f, .65f, 0,    0,    0,    0,    1,    0,    .6f,  0,     .25f, .40f, .50f, 0,    .20f },  // slow dance
            new float[]{ 2.2f, 2.6f, 1,    1.3f, 1.1f, 1,    1.25f, 1,   1,    1.35f, 0,   0,    0,    0,    0,    1,    0,    0,     0,    .60f, .80f, 0,    .40f },  // full light
            // 2.30.2
            new float[]{ .02f, 0,    .40f, .25f, .25f, 1,    .30f, .45f, .60f, .50f, 0,    0,    1,    1,    0,    0,    0,    1,     1,    .50f, 1,    .35f, .55f },  // disco
            new float[]{ 0,    0,    .22f, .08f, .10f, .25f, .08f, .22f, .30f, .32f, 0,    0,    1,    0,    0,    0,    0,    .5f,   1,    0,    .70f, 1,    0 },     // club
            new float[]{ .10f, .08f, 1.8f, .30f, .25f, .50f, .40f, .80f, .70f, .60f, 0,    0,    0,    0,    .80f, 0,    .40f, 0,     1,    .60f, 1,    0,    .55f },  // romance
            new float[]{ .02f, 0,    .35f, 1.9f, 2.1f, .30f, .12f, .35f, 1,    .45f, 1,    1,    0,    0,    0,    0,    0,    0,     .60f, 1,    .35f, 0,    0 },     // show
        };
        // (2.35) What music makes of a scene that has no show of its own, by the mode (calm, lively): the evening's lamps step back a
        // little and the rig comes in, by HallMoves.Activity, so that a guest sees the beat whatever scene the host left on. The
        // cinema a video brings (screen_auto) stays dark for a film; a clip with a beat gets the garlands and a few beams back.
        static readonly float[][] Evening =
        {
            //          House Amber Cand  Wash  Key   Garl  Pool  Tree  Star  Amb   Back  Foll  Movr  Ball  Colr  Flood Brth  Chase  Heads Foot  Up    Blind Crowd
            new float[]{ .58f, .50f, 1,    .85f, .85f, 1,    .90f, .90f, 1,    .80f, 0,    0,    .38f, 0,    0,    0,    0,    0,     .55f, .50f, .80f, 0,    .20f },
            new float[]{ .34f, .25f, .85f, .60f, .60f, 1,    .70f, .75f, 1,    .68f, 0,    0,    .62f, 0,    0,    0,    0,    0,     .90f, .75f, 1,    .80f, .40f },
        };
        static readonly float[][] Clip =
        {
            new float[]{ .02f, 0,    .55f, 0,    0,    .50f, .22f, .30f, .15f, .42f, 0,    0,    0,    0,    0,    0,    0,    0,     .15f, .10f, .40f, 0,    0 },
            new float[]{ .02f, 0,    .50f, 0,    0,    .85f, .32f, .40f, .30f, .45f, 0,    0,    .35f, 0,    0,    0,    0,    0,     .55f, .25f, .80f, .50f, .15f },
        };
        internal const float FadeSeconds = 2.5f, BrightnessSeconds = 1f, FilmHold = 4f;

        static HallLightScenes instance;
        /// The host's scene as the world has it, and what the hall is lit for now (a film may make that the cinema).
        internal static string Scene = "evening", Shown = "evening";
        internal static bool Supported, ScreenAuto, Film, Fading;
        internal static int Brightness = 100;
        /// When the last fade began and how long it takes (the probe times it).
        internal static float FadeStartedAt = -100, FadeLength;
        internal static int FollowActor;
        internal static Vector3 FollowAim;
        static float aimTurned, aimTime;
        /// The movers' fastest turn (mover 0, degrees a second over a quarter second of game time) since the probe last reset it.
        internal static float AimRateMax;

        VenueModel hall;
        // The scene's own levels as they fade; `lit` is what the fixtures get: those, or what the music makes of them.
        readonly float[] level = new float[Channels], lit = new float[Channels], from = new float[Channels], target = new float[Channels];
        float fadeAt = -100, fadeFor = 1, filmEnded = -1, inHall, ambient = 1, missing = -1;
        bool seeded, filmShown;
        int brightnessShown = 100;
        readonly List<Lamp> lamps = new List<Lamp>();
        Material velvet; Color velvetGlow; float washShown = 1;
        Material stageStar; Color starGlow; float starShown = 1; bool settled, lastVisible;
        float nextRigWarning;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        sealed class Lamp
        {
            // Whether it is on is the same: others switch lamps too (the stage's light by its switch, the venue when it is
            // hidden); a scene only puts out what is on.
            internal Light Light; internal int Channel; float own, written = -1; bool ownOn = true, wroteOn = true;
            internal void Apply(float f, bool visible)
            {
                if (!Light) return;
                float now = Light.intensity;
                if (now != written) own = now;
                if (Light.enabled != wroteOn) ownOn = Light.enabled;
                written = own * f; Light.intensity = written;
                bool on = ownOn && visible && written > .003f;
                if (Light.enabled != on) Light.enabled = on;
                wroteOn = on;
            }
        }

        internal void Bind(VenueModel venue) { hall = venue; }
        void Awake() { instance = this; for (int c = 0; c < Channels; c++) level[c] = lit[c] = from[c] = target[c] = Looks[0][c]; }
        void OnDestroy()
        {
            foreach (var o in owned) if (o) Destroy(o);
            owned.Clear();
            if (instance != this) return;
            instance = null;
            Scene = Shown = "evening"; Supported = Film = Fading = ScreenAuto = false;
            Brightness = 100;
            ClearRequests();
        }

        void Start()
        {
            foreach (var l in GetComponentsInChildren<Light>(true))
            {
                string n = l.name;
                int c = n.StartsWith("Chandelier warm glass ", StringComparison.Ordinal) ? House : n == "House amber" ? Amber : n.StartsWith("Table glow ", StringComparison.Ordinal) ? Candles
                    : n.StartsWith("Curtain wash ", StringComparison.Ordinal) ? Wash : n.StartsWith("Show |", StringComparison.Ordinal) ? Key : n.StartsWith("Garland glow ", StringComparison.Ordinal) ? Pools
                    : n.StartsWith("Tree bough ", StringComparison.Ordinal) || n == "Tree gold" || n.StartsWith("Tree glow ", StringComparison.Ordinal) || n == "Tree star light" ? Tree : -1;
                if (c >= 0) lamps.Add(new Lamp { Light = l, Channel = c });
            }
            foreach (var name in new[] { "Cabaret proscenium and shell", "07 | Scalloped velvet curtains" })
            {
                var renderer = transform.Find(name) ? transform.Find(name).GetComponent<Renderer>() : null; if (!renderer) continue;
                var paints = renderer.sharedMaterials;
                for (int i = 0; i < paints.Length; i++) if (paints[i] && paints[i].name == "Star")
                {
                    if (!stageStar) { stageStar = new Material(paints[i]) { name = "Star (stage)" }; owned.Add(stageStar); starGlow = stageStar.HasProperty("_EmissionColor") ? stageStar.GetColor("_EmissionColor") : Color.black; }
                    paints[i] = stageStar;
                }
                if (name == "07 | Scalloped velvet curtains")
                {
                    velvet = paints.FirstOrDefault(m => m && m.name == HallFinishes.Velvet && m.HasProperty("_EmissionMap"));
                    if (velvet) velvetGlow = velvet.GetColor("_EmissionColor");
                }
                renderer.sharedMaterials = paints;
            }
            // (2.34.41) the fixtures and the rig, a step each while the hall is built
            HallStaging.Each("light scenes", () =>
            {
            try { Fixtures(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Hall light fixtures unavailable: " + e.GetType().Name + " " + e.Message); }
            }, () =>
            {
            try { gameObject.AddComponent<HallShowRig>(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Hall show rig unavailable: " + e.GetType().Name + " " + e.Message); }
            Debug.Log("[Starlight Cabaret] Hall light scenes: " + lamps.Count + " hall lamps (" + string.Join(", ", lamps.GroupBy(x => x.Channel).Select(g => g.Count() + " " + ChannelName(g.Key))) + "), " + Rigs + " scene fixtures");
            });
        }
        static string ChannelName(int c) => new[] { "house", "amber", "candles", "wash", "key", "garland", "pools", "tree", "star", "ambient", "back", "follow", "movers", "ball", "colour", "flood", "breathe", "chase", "heads", "foot", "up", "blinder", "crowd" }[c];

        void LateUpdate()
        {
            ReadWorld();
            Flush();
            float now = Time.unscaledTime, k = Mathf.Clamp01((now - fadeAt) / fadeFor);
            Fading = k < 1; k = k * k * (3 - 2 * k);
            for (int c = 0; c < Channels; c++) level[c] = Mathf.Lerp(from[c], target[c], k);
            HallMusic.Tick();
            float music = WithMusic(now);
            bool visible = hall == null || hall.Visible;
            // Settled in the evening's light at full brightness, there is nothing to scale: after one pass that put every
            // lamp back to its own, the lamps and the fixtures are left alone.
            bool idle = !Fading && Shown == "evening" && brightnessShown == 100 && music <= .001f;
            // SetVisible changes every fixture's enabled flag, including the ones
            // that should stay dark. Reconcile the rig even when the look is idle.
            if (idle && settled && visible == lastVisible) { ambient = 1; return; }
            lastVisible = visible;
            settled = idle;
            // The star over the stage (its own paint, see Start) goes down with its glow.
            if (stageStar) { float star = Mathf.Lerp(.12f, 1, Mathf.Clamp01(lit[Star])); if (star != starShown) { starShown = star; stageStar.SetColor("_EmissionColor", starGlow * star); } }
            // The embroidered thread borrows the existing curtain wash and goes dark for films.
            if (velvet && washShown != lit[Wash])
            {
                washShown = lit[Wash];
                velvet.SetColor("_EmissionColor", velvetGlow * Mathf.Min(washShown, 1.35f));
            }
            foreach (var lamp in lamps) lamp.Apply(lit[lamp.Channel], visible);
            var cam = Camera.main;
            if (cam)
            {
                var p = transform.InverseTransformPoint(cam.transform.position);
                bool inside = InHall(p);
                inHall = Mathf.MoveTowards(inHall, inside ? 1 : 0, Time.unscaledDeltaTime * 2);
            }
            ambient = Mathf.Lerp(1, lit[Ambient], inHall);
            try { Drive(visible, cam); }
            catch (Exception e)
            {
                // A partial roster during a join must not disable every subsequent scene.
                settled = false;
                if (now >= nextRigWarning) { nextRigWarning = now + 5; Debug.LogWarning("[Starlight Cabaret] Hall light frame skipped: " + e); }
            }
        }
        float clip; float clipSince = -1;
        float WithMusic(float now)
        {
            float a = HallMusic.Moves.Activity; int mode = HallMusic.ModeIndex; float[] look = null;
            if (mode < HallMoves.Off && Shown == "evening") look = Evening[mode];
            else if (mode < HallMoves.Off && Shown == "cinema" && Film && HallMusic.FromScreen)
            {
                // A link's video with a beat that has held for four seconds; a film from the library never.
                bool song = HallMusic.Locked && (string)(NativeCabaretClient.World?["screen_play"] as JObject)?["source"] != "plex";
                if (!song) clipSince = -1; else if (clipSince < 0) clipSince = now;
                look = Clip[mode];
            }
            else clipSince = -1;
            clip = Mathf.MoveTowards(clip, clipSince >= 0 && now - clipSince > 4 ? 1 : 0, Time.unscaledDeltaTime / 3f);
            if (Shown == "cinema") a *= clip;
            for (int c = 0; c < Channels; c++) lit[c] = look == null ? level[c] : Mathf.Lerp(level[c], look[c] * (Dimmable[c] ? brightnessShown / 100f : 1), a);
            // Whatever the scene, the garlands light the room when they play, and the walls answer (a karaoke song keeps its hall dark).
            if (look == null && mode < HallMoves.Off && Shown != "cinema" && Shown != "karaoke" && a > 0) { lit[Pools] = Mathf.Lerp(level[Pools], Mathf.Max(level[Pools], (mode == HallMoves.Lively ? 1f : .6f) * brightnessShown / 100f), a); lit[Up] = Mathf.Lerp(level[Up], Mathf.Max(level[Up], mode == HallMoves.Lively ? .9f : .6f), a); return a; }
            return look == null ? 0 : a;
        }
        internal static bool InHall(Vector3 p) => Mathf.Abs(p.x) < 8.6f && p.z > -7.6f && p.z < 8.6f && p.y > -1.5f && p.y < 8.5f;

        void ReadWorld()
        {
            var world = NativeCabaretClient.Viewing ? NativeCabaretClient.World : null;
            // Out of a native room (the menu, a stock room) the hall is the evening's; a moment without the world's state (a
            // reconnect) changes nothing.
            if (world == null)
            {
                if (!NativeCabaretClient.Active) ClearRequests();
                if (missing < 0) missing = Time.unscaledTime;
                if (Time.unscaledTime - missing > 3) { seeded = false; Scene = "evening"; Supported = ScreenAuto = Film = filmShown = false; if (Shown != "evening" || Brightness != 100) { Brightness = 100; Begin("evening", 0); } }
                return;
            }
            if (requestRoom != NativeCabaretClient.Client?.CurrentRoom) ClearRequests();
            missing = -1;
            var lights = world["hall_lights"] as JObject;
            Supported = lights != null;
            string scene = (string)lights?["scene"];
            // 2.30.2: a scene of the four new ones comes as `look` (the world's `scene` is then the nearest of the six, for clients
            // before 2.30.2, which fall back to that; one that knew no scene at all would take the evening's).
            string look = (string)lights?["look"];
            if (look != null && Array.IndexOf(Ids, look) >= 0) scene = look;
            if (Array.IndexOf(Ids, scene) < 0) scene = "evening";
            Scene = scene; ScreenAuto = (bool?)lights?["screen_auto"] == true;
            Brightness = Mathf.Clamp((int?)lights?["brightness"] ?? 100, 20, 100);
            // A film on the stage screen (the world's screen_play, 2.19) takes the hall to the cinema while it plays, and for a
            // few seconds after a stop, so that a pause or the next film does not bring the house lights up and down again.
            bool film = ScreenAuto && world["screen_play"] is JObject play && (bool?)play["playing"] == true;
            if (!ScreenAuto) filmShown = false;
            else if (film) { filmShown = true; filmEnded = -1; }
            else if (filmShown) { if (filmEnded < 0) filmEnded = Time.unscaledTime; if (Time.unscaledTime - filmEnded > FilmHold) filmShown = false; }
            Film = filmShown;
            // (2.41) A karaoke song: the hall's karaoke look (KaraokeFx.Look; this client's own, from the world's run), over a film too.
            string shown = KaraokeFx.StageLook ? "karaoke" : filmShown ? "cinema" : scene;
            // Arriving, the hall is already lit so: no fade.
            if (!seeded) { seeded = true; Begin(shown, 0); return; }
            if (shown != Shown || Brightness != brightnessShown) Begin(shown, shown != Shown ? FadeSeconds : BrightnessSeconds);
        }
        void Begin(string shown, float seconds)
        {
            var look = shown == "karaoke" ? KaraokeFx.Look : Looks[Mathf.Max(0, Array.IndexOf(Ids, shown))];
            for (int c = 0; c < Channels; c++) { from[c] = level[c]; target[c] = look[c] * (Dimmable[c] ? Brightness / 100f : 1); }
            if (seconds <= 0) for (int c = 0; c < Channels; c++) level[c] = from[c] = target[c];
            fadeAt = Time.unscaledTime; fadeFor = Mathf.Max(.01f, seconds);
            if (seconds > 0 && shown != Shown) { FadeStartedAt = fadeAt; FadeLength = seconds; }
            if (shown != Shown) Debug.Log("[Starlight Cabaret] Hall light: " + Shown + " -> " + shown + (seconds > 0 ? " over " + seconds.ToString("F1") + " s" : "") + (Film ? " (a film on the screen)" : "") + ", brightness " + Brightness + "%");
            Shown = shown; brightnessShown = Brightness;
        }

        // ---- what the other lights code asks
        /// The players' ambient under the hall's roof, for the scene (CabaretPlugin sets the game's ambient with it).
        internal static Color Indoors(Color c) => instance ? c * instance.ambient : c;
        internal static float Level(int channel) => instance ? instance.lit[channel] : Looks[0][channel];
        /// The hall is drawn (the venue is not hidden).
        internal static bool Visible => !instance || instance.hall == null || instance.hall.Visible;
        /// FestiveLights' sprites, by where they are: 1 a garland of the hall, 2 the tree, 3 the star over the stage, 4 a
        /// chandelier's glow; 0 the rest of the estate (left alone).
        internal static byte Group(int kind, Vector3 at, bool chandelier)
        {
            if (kind == 1 || kind == 2 || kind == 3) return 2;
            if (kind == 4 || kind == 5) return (byte)(Mathf.Abs(at.x) < 1.6f && at.z > 5.4f ? 3 : 2);
            if (!InHall(at)) return 0;
            if (kind == 0) return 1;
            return (byte)(kind == 6 && chandelier ? 4 : 0);
        }
        internal static float Sprite(byte group, float light) => instance ? light * instance.lit[group == 2 ? Tree : group == 3 ? Star : House] : light;
        /// How the hall's garlands stand this frame: asked once, used for every bulb.
        internal readonly struct GarlandState
        {
            readonly float breathe, chase, all; internal readonly float Music; readonly HallMoves moves;
            internal GarlandState(float[] l, HallMoves m) { moves = m; breathe = l[HallLightScenes.Breathe]; chase = l[HallLightScenes.Chase]; all = l[HallLightScenes.Garland]; Music = m.Activity; }
            /// A bulb of the hall: its own programme at rest (the concert breathes, the dance runs), the music's pattern with music.
            internal float Bulb(float own, float t, int place, float order, float seed)
            {
                if (Music < 1)
                {
                    if (breathe > 0) own = Mathf.Lerp(own, .22f + .33f * (.5f + .5f * Mathf.Sin(t * 1.25f + order * .3f + seed * .05f)), breathe);
                    if (chase > 0) own = Mathf.Lerp(own, HallMoves.OnePattern(0, moves.Chase, place, order), chase);
                    if (Music > 0) own = Mathf.Lerp(own, moves.GarlandAt(place, order), Music);
                }
                else own = moves.GarlandAt(place, order);
                return own * all;
            }
        }
        internal static GarlandState Garlands() => new GarlandState(instance ? instance.lit : Looks[0], HallMusic.Moves);

        // ---- the host's page
        static readonly Dictionary<string, JToken> pending = new Dictionary<string, JToken>();
        static JObject lastChange;
        static object requestRoom;
        static float lastSent = -100;
        static bool retried;
        static void ClearRequests()
        {
            requestRoom = NativeCabaretClient.Client?.CurrentRoom;
            lastChange = null; pending.Clear(); lastSent = -100; retried = false;
        }
        /// A change the host asked for. The world takes one a second: quicker presses wait and go together, a little more
        /// than a second apart; one the world still found too quick (the network bunched them) is sent once more.
        internal static void Request(string key, JToken value)
        {
            if (requestRoom != NativeCabaretClient.Client?.CurrentRoom) ClearRequests();
            pending[key] = value;
            retried = false;
            Flush();
        }

        // ---- the DJ's scenes (2.30): the DJ chooses the hall's scene too, on a world that says so (`hall_lights_dj`); the screen
        // switch and the brightness stay the host's. Host and DJ: the last change wins, both desks show Scene.
        /// The world lets the DJ choose the scene (and the music mode, HallMusic).
        internal static bool DjAllowed => NativeCabaretClient.Implements("hall_lights_dj");
        /// I may change the scene now: the host, or the DJ where the world allows it.
        internal static bool CanSetScene { get { string role = HallMusic.Role; return Supported && (role == "host" || role == "dj" && DjAllowed); } }
        internal static readonly string DjUnavailable = L.T("Этот сервер ещё не даёт диджею менять свет");
        /// Ask the world for a scene (one of Ids).
        internal static void RequestScene(string id) { if (CanSetScene && Available(id)) Request("scene", id); }
        /// 2.30.2: the world takes the four new scenes (it lists `hall_scenes_more`); on an older world they stand unavailable.
        internal static bool MoreScenes => NativeCabaretClient.Implements("hall_scenes_more");
        internal static bool Available(string id) { int i = Array.IndexOf(Ids, id); return i >= 0 && (i < Classic || MoreScenes); }
        internal static readonly string MoreUnavailable = L.T("нужен сервер 2.30.2");
        /// The scene asked for and not yet confirmed by the world, else null.
        internal static string AskedScene => pending.TryGetValue("scene", out var s) ? (string)s : lastChange?["scene"] != null && Time.unscaledTime - lastSent < 3 && (string)lastChange["scene"] != Scene ? (string)lastChange["scene"] : null;
        static void Flush()
        {
            if (!NativeCabaretClient.Viewing || !Supported || NativeCabaretClient.World == null) return;
            if (lastChange != null)
            {
                // Acknowledgement is the actual published value. Never replay an accepted
                // field after a different desk takes over or a music-mode request fails.
                if ((string)lastChange["scene"] == Scene) lastChange.Remove("scene");
                if ((int?)lastChange["brightness"] == Brightness) lastChange.Remove("brightness");
                if ((bool?)lastChange["screen_auto"] == ScreenAuto) lastChange.Remove("screen_auto");
                if (lastChange.Count <= 1 || Time.unscaledTime - lastSent > 3) lastChange = null;
            }
            if (Time.unscaledTime - lastSent < 1.25f) return;
            if (lastChange != null && !retried)
            {
                // A lost or rate-limited update gets one bounded retry. A later
                // button press for the same field always wins.
                foreach (var p in lastChange.Properties())
                    if (p.Name != "action" && !pending.ContainsKey(p.Name)) pending[p.Name] = p.Value;
                retried = pending.Count > 0 && pending.All(kv => JToken.DeepEquals(lastChange[kv.Key], kv.Value));
            }
            if (pending.Count == 0) return;
            if (HallMusic.Role != "host") { pending.Remove("brightness"); pending.Remove("screen_auto"); }
            if (!CanSetScene) pending.Remove("scene");
            if (pending.Count == 0) { lastChange = null; return; }
            var change = new JObject { { "action", "hall_lights" } };
            foreach (var kv in pending) change[kv.Key] = kv.Value;
            pending.Clear(); lastSent = Time.unscaledTime; lastChange = (JObject)change.DeepClone();
            NativeCabaretClient.AnyAction(change);
        }
        // What the host asked for last, until the world says it (a press counts from it, not from the world's older value).
        static int WantedBrightness => pending.TryGetValue("brightness", out var b) ? (int)b : lastChange?["brightness"] != null && Time.unscaledTime - lastSent < 3 && (int)lastChange["brightness"] != Brightness ? (int)lastChange["brightness"] : Brightness;
        internal static string Signature => Scene + "|" + HallMusic.Mode + "|" + HallMusic.AskedMode + "|" + ScreenAuto + "|" + Brightness + "|" + Film + "|" + AskedScene + "|" + string.Join(",", pending.Select(kv => kv.Key + "=" + kv.Value));
        /// The «Свет» page of the host's console: the six scenes (the one on now marked), the screen switch, the brightness.
        internal static string Page(List<(string text, (string label, UnityAction action)[] buttons)> lines, Action refresh)
        {
            var none = Array.Empty<(string, UnityAction)>();
            if (!Supported) { lines.Add((L.T("Этот сервер ещё не умеет менять свет в зале"), none)); return L.T("Свет"); }
            bool host = HallMusic.Role == "host";
            if (!host && !CanSetScene) { lines.Add((DjUnavailable, none)); return L.T("Свет"); }
            string asked = AskedScene;
            for (int i = 0; i < Ids.Length; i++)
            {
                int pick = i; bool on = Ids[i] == Scene, can = Available(Ids[i]);
                string text = (on ? "▶ " : "") + Names[i] + " — " + (can ? Hints[i] : MoreUnavailable) + (asked == Ids[i] ? " …" : "");
                lines.Add((text, (asked == null ? on : asked == Ids[i]) || !can ? none : new (string, UnityAction)[] { (L.T("Включить"), () => { RequestScene(Ids[pick]); refresh(); }) }));
            }
            // «Свет под музыку»: calm, lively, off (HallMusic), on a world that keeps it.
            if (HallMusic.ModeSupported)
            {
                string askedMode = HallMusic.AskedMode;
                var modes = new List<(string, UnityAction)>();
                for (int i = 0; i < HallMusic.ModeIds.Length; i++)
                {
                    int pick = i; if (HallMusic.ModeIds[i] == (askedMode ?? HallMusic.Mode)) continue;
                    modes.Add((HallMusic.ModeNames[i], () => { HallMusic.RequestMode(HallMusic.ModeIds[pick]); refresh(); }));
                }
                lines.Add((HallMusic.ModeLabel + ": " + HallMusic.ModeNames[HallMusic.ModeIndex] + (askedMode != null ? " …" : ""), modes.ToArray()));
            }
            if (!host) return L.T("Свет");
            lines.Add((L.T("Свет под экран: авто — ") + (ScreenAuto ? L.T("включён") : L.T("выключен")) + (Film ? L.T(" · идёт фильм, в зале «Кино»") : ""),
                new (string, UnityAction)[] { (ScreenAuto ? L.T("Выключить") : L.T("Включить"), () => { Request("screen_auto", !ScreenAuto); refresh(); }) }));
            int want = WantedBrightness;
            lines.Add((L.T("Яркость зала: ") + want + "%" + (want != Brightness ? " …" : ""), new (string, UnityAction)[] {
                ("−", () => { if (WantedBrightness > 20) Request("brightness", WantedBrightness - 10); refresh(); }),
                ("+", () => { if (WantedBrightness < 100) Request("brightness", WantedBrightness + 10); refresh(); }) }));
            return L.T("Свет");
        }
        internal static string Refusal(string code) => code == "hall_lights_too_fast" ? L.T("Свет меняется не чаще раза в секунду") : code == "invalid_brightness" ? L.T("Такой яркости нет") : null;

        /// The hall's real-time lights that are on now, and how many of them cast shadows (the probe counts them per scene).
        internal static string Census()
        {
            if (!instance) return "none";
            int on = 0, shadows = 0;
            foreach (var l in instance.GetComponentsInChildren<Light>(false))
                if (l.enabled && l.intensity > .003f && l.type != LightType.Directional && InHall(instance.transform.InverseTransformPoint(l.transform.position))) { on++; if (l.shadows != LightShadows.None) shadows++; }
            return on + " lights, " + shadows + " with shadows";
        }

        // ---- fixtures of the scenes
        sealed class Rig
        {
            internal Light Back1, Back2, FollowSpot, BallLight, Flood1, Flood2;
            internal Light[] Movers, Washes;
            internal Transform Ball, Rod;
            internal Renderer[] BallParts;
            internal Mesh Facets; internal Vector3[] FacetNormals; internal Color32[] FacetColours;
            internal Mesh Beams; internal Vector3[] BeamAt; internal Color32[] BeamColour; internal MeshRenderer BeamRenderer;
            internal Vector3 followAim, followSpeed; internal bool aimed, moversAimed;
        }
        Rig rigs;
        int Rigs => rigs == null ? 0 : 6 + rigs.Movers.Length + rigs.Washes.Length;
        // Venue-local places: the follow spot at the back of the hall under the vault, the ball over the dance floor before the
        // stage, the stage's back light behind the performers.
        static readonly Vector3 FollowFrom = new Vector3(0, 5.35f, -7.1f), BallAt = new Vector3(0, 4.75f, 1.7f), BallUp = new Vector3(0, 6.55f, 1.7f);
        static readonly Vector3 DanceFloor = new Vector3(0, 0, 2.7f), Microphone = new Vector3(0, 1.2f, 4.95f);
        static readonly Vector3[] MoverAt = { new Vector3(-3.4f, 5.55f, 3.4f), new Vector3(3.4f, 5.55f, 3.4f), new Vector3(-3.4f, 5.55f, -.6f), new Vector3(3.4f, 5.55f, -.6f) };
        static readonly float[] MoverHue = { .88f, .52f, .09f, .74f };
        Light Fixture(string name, LightType type, Vector3 at, Color colour, float range, float angle = 0, float inner = 0)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = at;
            var l = go.AddComponent<Light>(); l.type = type; l.color = colour; l.range = range; l.intensity = 0; l.shadows = LightShadows.None; l.enabled = false;
            if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = inner; }
            return l;
        }
        void Fixtures()
        {
            var r = new Rig();
            // Intensities and reaches are for the game's falloff (a lamp keeps 1/(1+25(d/r)^2) of itself at d, none past r).
            r.Back1 = Fixture("Hall scene back light L", LightType.Spot, new Vector3(-2.3f, 4.05f, 6.85f), new Color(.72f, .82f, 1f), 14, 62, 30);
            r.Back2 = Fixture("Hall scene back light R", LightType.Spot, new Vector3(2.3f, 4.05f, 6.85f), new Color(.72f, .82f, 1f), 14, 62, 30);
            r.Back1.transform.LookAt(transform.TransformPoint(new Vector3(-.6f, .9f, 4.4f))); r.Back2.transform.LookAt(transform.TransformPoint(new Vector3(.6f, .9f, 4.4f)));
            r.FollowSpot = Fixture("Hall scene follow spot", LightType.Spot, FollowFrom, new Color(1f, .93f, .80f), 30, 11f, 5f);
            // Its shadow map covers an 11° cone only: a low resolution is sharp enough there and keeps the concert's cost down.
            r.FollowSpot.shadows = LightShadows.Soft; r.FollowSpot.shadowStrength = .75f; r.FollowSpot.shadowBias = .03f; r.FollowSpot.shadowResolution = LightShadowResolution.Low;
            r.Movers = MoverAt.Select((at, i) => Fixture("Hall scene mover " + i, LightType.Spot, at, Color.HSVToRGB(MoverHue[i], .85f, 1f), 18, 22, 10)).ToArray();
            // The washes and the floods point down from the vault, their cones no wider than the hall's floor: none of these
            // casts a shadow, and a lamp that reached past the walls would light the snow and the entrance wing through them.
            // The slow dance's washes are pools on the dance floor, not the whole room: the tables stay in the candles' half-dark.
            r.Washes = new[] { -2.2f, 2.2f }.Select((x, i) => { var w = Fixture("Hall scene colour wash " + i, LightType.Spot, new Vector3(x, 6.0f, 1.6f), Color.white, 12, 62, 24); w.transform.localRotation = Quaternion.Euler(90, 0, 0); return w; }).ToArray();
            r.Flood1 = Fixture("Hall scene flood 0", LightType.Spot, new Vector3(0, 5.9f, -.4f), new Color(1f, .9f, .76f), 14, 100, 55);
            r.Flood2 = Fixture("Hall scene flood 1", LightType.Spot, new Vector3(0, 5.9f, 3.0f), new Color(1f, .9f, .76f), 14, 100, 55);
            r.Flood1.transform.localRotation = r.Flood2.transform.localRotation = Quaternion.Euler(90, 0, 0);
            // The show's own lamps are drawn per pixel whatever the game's light budget: a beam that fell back to a vertex
            // light would lose its edge, and the ball's dots need a cookie.
            foreach (var l in new[] { r.Back1, r.Back2, r.FollowSpot }.Concat(r.Movers)) l.renderMode = LightRenderMode.ForcePixel;
            // The mirror ball: a sphere of mirror facets on a rod from the vault, and a lamp inside it that throws its dots.
            var holder = new GameObject("Hall scene mirror ball"); holder.transform.SetParent(transform, false); holder.transform.localPosition = BallAt; r.Ball = holder.transform;
            r.BallLight = Fixture("Hall scene mirror ball dots", LightType.Point, Vector3.zero, new Color(1f, .96f, .9f), 9.8f); r.BallLight.renderMode = LightRenderMode.ForcePixel;
            r.BallLight.transform.SetParent(holder.transform, false); r.BallLight.cookie = Dots(); owned.Add(r.BallLight.cookie);
            var flat = new Material(Shader.Find("Sprites/Default")) { name = "Mirror ball", renderQueue = 2001 }; owned.Add(flat);
            // The core and the rod are solid (they write depth): the facets on the far side of the ball stay hidden behind it.
            var grout = new Material(WardrobeModels.LitShader()) { name = "Mirror ball grout" }; owned.Add(grout);
            foreach (var key in new[] { "_Color", "_BaseColor" }) if (grout.HasProperty(key)) grout.SetColor(key, new Color(.05f, .05f, .055f, 1));
            foreach (var key in new[] { "_Glossiness", "_Smoothness" }) if (grout.HasProperty(key)) grout.SetFloat(key, .6f);
            if (grout.HasProperty("_Metallic")) grout.SetFloat("_Metallic", .8f);
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(core.GetComponent<Collider>()); core.name = "Core"; core.transform.SetParent(holder.transform, false); core.transform.localScale = Vector3.one * .57f;
            core.GetComponent<Renderer>().sharedMaterial = grout;
            r.Facets = Facets(out r.FacetNormals); owned.Add(r.Facets); r.FacetColours = new Color32[r.Facets.vertexCount];
            var skin = new GameObject("Facets"); skin.transform.SetParent(holder.transform, false); skin.AddComponent<MeshFilter>().sharedMesh = r.Facets; var skinRenderer = skin.AddComponent<MeshRenderer>(); skinRenderer.sharedMaterial = flat;
            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(rod.GetComponent<Collider>()); rod.name = "Hall scene mirror ball rod"; rod.transform.SetParent(transform, false); rod.GetComponent<Renderer>().sharedMaterial = grout; r.Rod = rod.transform;
            r.BallParts = new[] { core.GetComponent<Renderer>(), skinRenderer, rod.GetComponent<Renderer>() };
            foreach (var part in r.BallParts) { part.shadowCastingMode = ShadowCastingMode.Off; part.receiveShadows = false; part.lightProbeUsage = LightProbeUsage.Off; part.reflectionProbeUsage = ReflectionProbeUsage.Off; }
            // Haze: the follow spot's and the movers' beams, camera-facing quads along each beam.
            var strip = new Texture2D(32, 64, TextureFormat.RGBA32, true) { name = "Hall scene beam", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; owned.Add(strip);
            var px = new Color32[32 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 32; x++)
            {
                float across = Mathf.Abs(x - 15.5f) / 15.5f, run = y / 63f;
                float a = Mathf.Pow(Mathf.Clamp01(1 - across), 1.8f) * Mathf.SmoothStep(0, 1, Mathf.Min(run * 6, 1)) * Mathf.Lerp(1f, .45f, run) * Mathf.SmoothStep(0, 1, Mathf.Min((1 - run) * 8, 1));
                px[y * 32 + x] = new Color(1, 1, 1, Mathf.Clamp01(a));
            }
            strip.SetPixels32(px); strip.Apply(true, true);
            var haze = new Material(Shader.Find("Sprites/Default")) { name = "Hall scene haze", mainTexture = strip, renderQueue = 3060 }; owned.Add(haze);
            int beams = 1 + r.Movers.Length; r.BeamAt = new Vector3[beams * 4]; r.BeamColour = new Color32[beams * 4];
            var uv = new Vector2[beams * 4]; var tris = new int[beams * 6];
            for (int i = 0; i < beams; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 1; tris[i * 6 + 2] = i * 4 + 2; tris[i * 6 + 3] = i * 4; tris[i * 6 + 4] = i * 4 + 2; tris[i * 6 + 5] = i * 4 + 3;
            }
            r.Beams = new Mesh { name = "Hall scene beams" }; r.Beams.MarkDynamic(); owned.Add(r.Beams);
            r.Beams.vertices = r.BeamAt; r.Beams.uv = uv; r.Beams.colors32 = r.BeamColour; r.Beams.triangles = tris; r.Beams.bounds = new Bounds(Vector3.zero, Vector3.one * 2000);
            var go = new GameObject("Hall scene beams"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = r.Beams;
            r.BeamRenderer = go.AddComponent<MeshRenderer>(); r.BeamRenderer.sharedMaterial = haze; r.BeamRenderer.shadowCastingMode = ShadowCastingMode.Off; r.BeamRenderer.receiveShadows = false;
            r.BeamRenderer.lightProbeUsage = LightProbeUsage.Off; r.BeamRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            rigs = r;
        }
        // A sphere of small square mirrors in bands, each a little inset so the dark core shows between them as grout.
        static Mesh Facets(out Vector3[] normals)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); const float R = .30f, D = Mathf.Deg2Rad; const int bands = 16;
            Vector3 P(float la, float lo) => new Vector3(Mathf.Cos(la * D) * Mathf.Cos(lo * D), Mathf.Sin(la * D), Mathf.Cos(la * D) * Mathf.Sin(lo * D)) * R;
            for (int b = 0; b < bands; b++)
            {
                float lat0 = -90 + 180f * b / bands, lat1 = -90 + 180f * (b + 1) / bands, mid = (lat0 + lat1) / 2; int seg = Mathf.Max(5, Mathf.RoundToInt(32 * Mathf.Cos(mid * D)));
                for (int s = 0; s < seg; s++)
                {
                    float lo0 = 360f * s / seg + b * 7, lo1 = 360f * (s + 1) / seg + b * 7, g = .09f;
                    float a0 = Mathf.Lerp(lat0, lat1, g), a1 = Mathf.Lerp(lat1, lat0, g), o0 = Mathf.Lerp(lo0, lo1, g), o1 = Mathf.Lerp(lo1, lo0, g);
                    var normal = P(mid, (lo0 + lo1) / 2).normalized; int i = v.Count;
                    v.Add(P(a0, o0) * 1.02f); v.Add(P(a0, o1) * 1.02f); v.Add(P(a1, o1) * 1.02f); v.Add(P(a1, o0) * 1.02f);
                    for (int k = 0; k < 4; k++) n.Add(normal);
                    t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
                }
            }
            var mesh = new Mesh { name = "Mirror ball facets" }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.colors32 = new Color32[v.Count]; mesh.RecalculateBounds(); mesh.MarkDynamic();
            normals = n.ToArray(); return mesh;
        }
        // The ball's dots: a cube of small soft spots the ball's lamp throws over the room as it turns.
        static Cubemap Dots()
        {
            const int size = 128; var cube = new Cubemap(size, TextureFormat.RGBA32, false) { name = "Mirror ball dots", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var random = new System.Random(219); var px = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                Array.Clear(px, 0, px.Length);
                for (int d = 0; d < 85; d++)
                {
                    float cx = 2 + (float)random.NextDouble() * (size - 4), cy = 2 + (float)random.NextDouble() * (size - 4), r = .9f + (float)random.NextDouble() * .7f, bright = .55f + .45f * (float)random.NextDouble();
                    for (int y = (int)cy - 3; y <= (int)cy + 3; y++) for (int x = (int)cx - 3; x <= (int)cx + 3; x++)
                    {
                        if (x < 0 || y < 0 || x >= size || y >= size) continue;
                        float e = bright * Mathf.Clamp01(1.4f * Mathf.Exp(-((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (r * r)));
                        float a = Mathf.Max(px[y * size + x].a, e); px[y * size + x] = new Color(a, a, a, a);
                    }
                }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(false, false); return cube;
        }

        void Drive(bool visible, Camera cam)
        {
            var r = rigs; if (r == null) return;
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            void Set(Light l, float intensity) { l.intensity = intensity; bool on = visible && intensity > .003f; if (l.enabled != on) l.enabled = on; }
            // The concert: a cool back light on the stage, and the follow spot on whoever is on the microphone, else the DJ
            // at the desk, else resting on the microphone.
            // Both beams meet at the microphone. Leave headroom for the key and follow spot.
            Set(r.Back1, 1.6f * lit[Back]); Set(r.Back2, 1.6f * lit[Back]);
            Vector3 aim = transform.TransformPoint(Microphone); FollowActor = 0;
            if (lit[Follow] > .003f)
            {
                var world = NativeCabaretClient.World; int mic = (int?)(world?["stage_roles"] as JObject)?["microphone"] ?? 0;
                int dj = mic > 0 ? 0 : (int?)(world?["players"] as JArray)?.OfType<JObject>().FirstOrDefault(p => p["role"] is JObject role && (string)role["kind"] == "dj" && (bool?)role["at_desk"] == true)?["actor"] ?? 0;
                int who = Shown == "karaoke" && KaraokeFx.Singer > 0 ? KaraokeFx.Singer : mic > 0 ? mic : dj; var body = Body(who);
                if (body.HasValue) { aim = body.Value + Vector3.up * 1.05f; FollowActor = who; }
            }
            if (!r.aimed) { r.followAim = aim; r.aimed = true; }
            // (2.41) A song starts: the spot sweeps in from over the audience's left onto the singer (about 1.5 s).
            if (KaraokeFx.TakeSweep()) { r.followAim = transform.TransformPoint(new Vector3(-5.2f, 1.2f, -2.5f)); r.followSpeed = Vector3.zero; }
            bool sweeping = Shown == "karaoke" && t - KaraokeFx.LookSince < 2.2f;
            r.followAim = Vector3.SmoothDamp(r.followAim, aim, ref r.followSpeed, sweeping ? .55f : .2f, sweeping ? 9 : 40, Mathf.Max(dt, 1e-4f));
            FollowAim = r.followAim;
            r.FollowSpot.transform.LookAt(r.followAim);
            Set(r.FollowSpot, 12f * lit[Follow] * (FollowActor > 0 ? 1 : .6f));
            // Dancing: four coloured spots sweeping the floor and the mirror ball down from the vault. With the music (HallMoves)
            // they strike on the kick, move on and pass their colours round at the bar (twice a bar in the lively mode), eased. Up to 2.29 the sweep was t x (a speed that rose with the loudness): every change
            // of loudness threw the spots by the evening's whole time, hundreds of metres a second half an hour in.
            var moves = HallMusic.Moves;
            for (int i = 0; i < r.Movers.Length; i++)
            {
                var m = r.Movers[i];
                moves.Spot(i, out float sx, out float sz);
                // Turned toward its spot at most 120 degrees a second, whatever the frame rate.
                var want = Quaternion.LookRotation(transform.TransformPoint(DanceFloor + new Vector3(sx, 0, sz)) - m.transform.position);
                var before = m.transform.rotation;
                m.transform.rotation = lit[Movers] > .003f && r.moversAimed ? Quaternion.RotateTowards(m.transform.rotation, want, 120f * Mathf.Max(dt, 1e-4f)) : want;
                if (i == 0 && r.moversAimed) { aimTurned += Quaternion.Angle(before, m.transform.rotation); aimTime += dt; if (aimTime >= .25f) { AimRateMax = Mathf.Max(AimRateMax, aimTurned / aimTime); aimTurned = aimTime = 0; } }
                int h = moves.HueStep;
                Color was = Color.HSVToRGB(MoverHue[((i + h - 1) % 4 + 4) % 4], moves.Saturation, 1), now = Color.HSVToRGB(MoverHue[((i + h) % 4 + 4) % 4], moves.Saturation, 1);
                m.color = Color.Lerp(was, now, moves.HueBlend);
                Set(m, (10f + 3f * moves.Activity) * lit[Movers] * moves.Intensity);
            }
            r.moversAimed = lit[Movers] > .003f;
            float ball = lit[Ball];
            r.Ball.localPosition = Vector3.Lerp(BallUp, BallAt, Mathf.SmoothStep(0, 1, ball));
            r.Ball.localRotation = Quaternion.Euler(0, t * 22f % 360f, 0);
            float rod = Mathf.Max(.02f, BallUp.y + .3f - r.Ball.localPosition.y - .28f);
            r.Rod.localPosition = r.Ball.localPosition + Vector3.up * (.28f + rod / 2); r.Rod.localScale = new Vector3(.018f, rod / 2, .018f);
            bool shown = visible && ball > .02f;
            foreach (var part in r.BallParts) if (part.enabled != shown) part.enabled = shown;
            Set(r.BallLight, 16f * ball * (1 - .7f * moves.Dark) * (1 + .25f * moves.Back));
            if (shown && cam) Glints(r, cam, ball);
            // The slow dance: two soft washes drifting through rose, amber and lavender.
            for (int i = 0; i < r.Washes.Length; i++)
            {
                float phase = t * .045f + i * .5f, k = Mathf.Repeat(phase, 1) * 3; int a = (int)k;
                r.Washes[i].color = Color.Lerp(WashHues[a % 3], WashHues[(a + 1) % 3], Mathf.SmoothStep(0, 1, k - a));
                // With music they flood the floor on the kick, in the colours the spots have.
                float beat = moves.Wash * (Shown == "karaoke" ? 0 : Shown == "cinema" ? .35f * clip : 1);
                if (beat > .001f) { var hue = r.Movers[(i * 2 + 1) % r.Movers.Length].color; r.Washes[i].color = Color.Lerp(r.Washes[i].color, hue, 1 - lit[Colour] * .5f); }
                Set(r.Washes[i], 4.5f * lit[Colour] + 4.2f * beat);
            }
            Set(r.Flood1, 2.56f * lit[Flood]); Set(r.Flood2, 2.56f * lit[Flood]);
            Haze(r, cam, visible);
        }
        // Where a player is drawn (the local one by the game, the rest by the native client), feet.
        static Vector3? Body(int actor)
        {
            if (actor <= 0) return null;
            if (actor == CabaretNetwork.Actor) return PlayerAvatar.instance ? PlayerAvatar.instance.transform.position : (Vector3?)null;
            var guest = NativeCabaretClient.FindGuest(actor);
            if (guest) return guest.position;
            var p = StageRoles.Player(actor); return p?["position"] is JArray {Count: 3} pos ? StageRoles.V(pos) - Vector3.up * .85f : (Vector3?)null;
        }
        // The facets catch the follow spot's and the movers' light toward the eye; the rest show the dark room.
        Vector3[] moverDirs; Color[] moverColours;
        static readonly Color[] WashHues = { new Color(1f, .55f, .62f), new Color(1f, .72f, .42f), new Color(.72f, .62f, 1f) };
        void Glints(Rig r, Camera cam, float ball)
        {
            var centre = r.Ball.position; var view = (centre - cam.transform.position).normalized; var turn = r.Ball.rotation;
            var pin = (r.FollowSpot.transform.position - centre).normalized;
            int count = r.Movers.Length; if (moverDirs == null || moverDirs.Length != count) { moverDirs = new Vector3[count]; moverColours = new Color[count]; }
            for (int i = 0; i < count; i++) { moverDirs[i] = (r.Movers[i].transform.position - centre).normalized; moverColours[i] = r.Movers[i].color * lit[Movers]; }
            for (int f = 0; f < r.FacetNormals.Length; f += 4)
            {
                var n = turn * r.FacetNormals[f]; var reflect = Vector3.Reflect(view, n);
                float room = .07f + .17f * Mathf.PerlinNoise(reflect.x * 2.1f + 3.3f, reflect.z * 2.1f + reflect.y * 1.6f + 5.1f);
                float dp = Vector3.Dot(reflect, pin), g = dp > .9f ? Mathf.Pow(dp, 90) * 2.2f : 0;
                Color c = new Color(room, room, room * 1.08f) + new Color(1f, .95f, .85f) * g;
                for (int i = 0; i < count; i++) { float d = Vector3.Dot(reflect, moverDirs[i]); if (d > .9f) c += moverColours[i] * (Mathf.Pow(d, 90) * 1.6f); }
                var c32 = (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1);
                r.FacetColours[f] = r.FacetColours[f + 1] = r.FacetColours[f + 2] = r.FacetColours[f + 3] = c32;
            }
            r.Facets.colors32 = r.FacetColours;
        }
        void Haze(Rig r, Camera cam, bool visible)
        {
            bool any = visible && cam && (lit[Follow] > .003f || lit[Movers] > .003f);
            if (r.BeamRenderer.enabled != any) r.BeamRenderer.enabled = any;
            if (!any) return;
            var eye = cam.transform.position; var home = transform.position;
            void Beam(int i, Light l, Vector3 end, float startWide, float endWide, float alpha)
            {
                int v = i * 4; var start = l.transform.position;
                if (alpha <= .003f || !l.enabled) { r.BeamAt[v] = r.BeamAt[v + 1] = r.BeamAt[v + 2] = r.BeamAt[v + 3] = Vector3.zero; return; }
                var axis = end - start; var side = Vector3.Cross(axis, eye - (start + end) / 2).normalized;
                r.BeamAt[v] = start - side * startWide - home; r.BeamAt[v + 1] = start + side * startWide - home; r.BeamAt[v + 2] = end + side * endWide - home; r.BeamAt[v + 3] = end - side * endWide - home;
                var c = l.color; var c32 = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(Mathf.Clamp01(alpha) * 255));
                r.BeamColour[v] = r.BeamColour[v + 1] = r.BeamColour[v + 2] = r.BeamColour[v + 3] = c32;
            }
            float far = Vector3.Distance(r.FollowSpot.transform.position, r.followAim);
            Beam(0, r.FollowSpot, r.followAim - Vector3.up * .6f, .06f, far * Mathf.Tan(r.FollowSpot.spotAngle * .5f * Mathf.Deg2Rad) * .8f, .15f * lit[Follow]);
            for (int i = 0; i < r.Movers.Length; i++)
            {
                var m = r.Movers[i]; var floor = m.transform.position + m.transform.forward * 6.2f;
                Beam(1 + i, m, floor, .05f, 6.2f * Mathf.Tan(m.spotAngle * .5f * Mathf.Deg2Rad), .30f * lit[Movers] * HallMusic.Moves.Intensity);
            }
            r.Beams.vertices = r.BeamAt; r.Beams.colors32 = r.BeamColour;
        }
    }
}
