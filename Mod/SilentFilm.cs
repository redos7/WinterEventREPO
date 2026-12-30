using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // (2.35) The film on the stage screen. Server/src/silent_film.rs has the rules: which of its pieces have been found, when
    // the way is there, what has been put right and when it ends; this draws it. Nothing of it exists until the way is open and
    // somebody comes near, or a piece of it lies close by. A server without it never opens anything.
    internal sealed partial class Places
    {
        internal static readonly Vector3 FilmAt = new(-230, -60, 100);
        Film film;
        /// In the film's part of the map. The library's flag is on there as well: this tells them apart.
        internal static bool InFilm(Vector3 world) { var p = world - CabaretPlugin.Origin; return p.x < -150 && p.z > 50 && p.z <= 155; }
        /// This guest is in it. Nothing of the estate is within reach then.
        internal static bool Filmed => instance && instance.film != null && instance.film.Inside;
        /// The curtains open for it as for any film.
        internal static bool FilmWay => instance && instance.film != null && instance.film.Way > .01f;
        internal static bool UseFilmHold(bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            return Filmed && instance.film.Hold(pressed, key, out hint);
        }
        /// A silent film: nobody in it is heard, and nobody in it hears. Everybody else as ever.
        internal static float FilmVoice(Vector3 speaker) => Filmed || InFilm(speaker) ? 0 : 1;

        sealed partial class Film
        {
            const string Key = "StarlightCabaret.film";
            internal const float Round = 40, Meet = 36, Finale = 34, Credits = 11;
            static readonly float[,] Wrong = { { 8, 14 }, { 15, 21 }, { 22, 28 }, { 29, 35 } };
            static readonly Vector3 OnStage = new(1.75f, .42f, 4.95f), OnFloor = new(0, .02f, 1.6f);
            readonly Places room;
            readonly List<UnityEngine.Object> made = new();
            Transform root;
            bool building, ready, hushing;
            float usedAt = -999, stepped, askedAt = -9, white, was;
            SilentWay way;
            internal bool Inside { get; private set; }
            internal bool Ready => ready;
            internal float Way { get; private set; }

            internal Film(Places places) { room = places; Camera.onPreCull += Before; Camera.onPostRender += After; }
            internal void Dispose() { Camera.onPreCull -= Before; Camera.onPostRender -= After; Clear(); ClearPieces(); way?.Clear(); way = null; SilentPicture.Whole = 0; SilentPicture.Scratch = default; SilentPicture.Unhook(); }

            static bool Known => NativeCabaretClient.Implements("silent_film");
            static int[] Row => NativeCabaretClient.Client?.CurrentRoom?.CustomProperties[Key] as int[];
            static int Told(int i) => Row is int[] a && a.Length > i ? a[i] : 0;
            static float Since(int i) => Told(i) == 0 ? float.PositiveInfinity : PostRules.Age(EstateCue.Clock, Told(i));
            // The clock of the film: which round it is, counted from 1, and how far into it.
            int round = 1, lastFault = -1; float at;
            bool ending, coloured; float end;
            internal bool RepairsClosed => ending || coloured || Right(0) && Right(1) && Right(2) && Right(3);
            bool Right(int k) => coloured || ending || Told(4 + k) != 0 && round <= Told(4 + k) + 3;
            /// Which thing is going wrong just now, or -1.
            int Fault() { if (coloured || ending || Told(3) == 0) return -1; for (int k = 0; k < 4; k++) if (at >= Wrong[k, 0] && at < Wrong[k, 1] && !Right(k)) return k; return -1; }

            // Columns 10–12 are optional. A new guest can reconstruct the same
            // still from the two server timestamps, without a local stopwatch.
            float holdLeft, holdSpan, stoppedTime;
            float heldFor, holdAskedAt = -9, fixedAt = -9;
            int stillStamp, askedShot;
            bool stopped;
            // Snow, smoke and idle movements have a continuous local phase.
            // Remove only frames actually spent looking at the still.
            float SetTime => Time.unscaledTime - stoppedTime;
            void ProjectorClock()
            {
                float t = Since(3);
                holdLeft = 0;
                holdSpan = NativeCabaretClient.Implements("film_hold") ? Told(12) * .001f : 0;
                int stamp = Told(10);
                if (holdSpan > 0 && stamp != 0 && Told(3) != 0)
                {
                    // A delayed motion sample can adjust the local estimate backwards.
                    // Don't restart the pause or count down the same second twice.
                    heldFor = Mathf.Max(stamp == stillStamp ? heldFor : 0, Since(10));
                    t = PostRules.Age(stamp, Told(3)) + Mathf.Max(0, heldFor - holdSpan);
                    holdLeft = Mathf.Max(0, holdSpan - heldFor);
                }
                stillStamp = stamp;
                if (float.IsInfinity(t)) { round = 1; at = 0; }
                else { round = (int)(t / Round) + 1; at = t % Round; }
            }

            string RepairCue(int k)
            {
                // At the top of its arc the hat can only be reached by jumping. In a still,
                // help a guest facing the wrong way find the mark before the projector starts.
                Vector3 spot = RepairAt(k);
                var eye = Camera.main;
                if (holdLeft > 0 && eye)
                {
                    var delta = Stand(spot) - eye.transform.position;
                    delta.y = 0;
                    if (delta.sqrMagnitude > 1.6f)
                    {
                        float side = Vector3.Dot(eye.transform.right, delta.normalized);
                        float front = Vector3.Dot(eye.transform.forward, delta.normalized);
                        if (front < -.75f) return L.T("Обернитесь к метке");
                        if (front < .45f && Mathf.Abs(side) > .5f)
                            return side < 0 ? L.T("Метка слева") : L.T("Метка справа");
                    }
                }
                return k switch
                {
                    0 => spot.y > 1.94f ? L.T("Подпрыгните за шляпой") : L.T("Поймайте шляпу"),
                    1 => L.T("Постойте у фонаря"),
                    2 => L.T("Постойте у стрелки"),
                    _ => L.T("Подберите розу")
                };
            }

            internal bool Hold(bool pressed, KeyCode key, out string hint)
            {
                hint = "";
                if (!ready || holdSpan <= 0 || PartyGame.Playing || StageRoles.Flying) return false;
                int k = Fault();
                if (k < 0)
                {
                    if (ending || coloured || Time.unscaledTime - fixedAt > 1.3f) return false;
                    int count = 0;
                    for (int i = 0; i < 4; i++) if (Right(i)) count++;
                    hint = L.F("Сцена спасена • Исправлено {0}/4", count);
                    return true;
                }
                if (holdLeft > 0)
                {
                    hint = L.F("Стоп-кадр • {0} с • {1}", Mathf.CeilToInt(holdLeft), RepairCue(k));
                    return true;
                }
                if (Told(11) == round || at < Wrong[k, 0] + 1 || (bool?)NativeCabaretClient.PlayerRow(CabaretNetwork.Actor)?["tumbling"] == true)
                {
                    hint = RepairCue(k);
                    return true;
                }
                int start = unchecked(Told(3) + (round - 1) * (int)(Round * 1000) + (int)(Wrong[k, 0] * 1000));
                if (askedShot == start && Time.unscaledTime - holdAskedAt < 1.15f)
                {
                    hint = L.T("Останавливаем плёнку…");
                    return true;
                }
                hint = key + L.F("   Стоп-кадр на {0} с • Один раз за круг", Mathf.RoundToInt(holdSpan));
                if (pressed)
                {
                    // Identify the shot, not the guest. A request still in
                    // flight when the scene changes must miss the new scene.
                    askedShot = start;
                    holdAskedAt = Time.unscaledTime;
                    NativeCabaretClient.AskProperty(Key + ".hold", start);
                }
                return true;
            }

            // The locked projector offers one lead at a time. The four strips belong to
            // the room, so the next lead also advances when another guest finds one.
            bool byProjector;
            internal string StripClue
            {
                get
                {
                    if (!byProjector || Row is not { Length: > 0 } pieces) return null;
                    int mask = pieces[0] & 15;
                    if (mask == 15) return null;
                    int count = (mask & 1) + (mask >> 1 & 1) + (mask >> 2 & 1) + (mask >> 3 & 1);
                    if ((mask & 8) == 0) return L.F("Плёнка {0}/4 • Ищите обрывок в верхнем зале под сиянием", count);
                    if ((mask & 4) == 0) return L.F("Плёнка {0}/4 • Загляните под лёд у дальнего берега", count);
                    if ((mask & 1) == 0) return L.F("Плёнка {0}/4 • Загляните за стол в лунной библиотеке", count);
                    return L.F("Плёнка {0}/4 • Проверьте западную ограду в снежном шаре", count);
                }
            }

            internal void Tick()
            {
                byProjector = false;
                var pc = PlayerController.instance;
                if (!pc || !pc.rb || !Known)
                {
                    if (Inside) Go(false);
                    if (ready) Clear();
                    ClearPieces(); Way = stepped = white = 0; way?.Show(0, default); Show();
                    return;
                }
                var body = pc.rb.position;
                bool inside = NativeCabaretClient.InDoorway && InFilm(body);
                if (inside != Inside) Go(inside);
                ProjectorClock();
                end = Since(8); ending = end < Finale + 2; float over = Since(9); coloured = over < 240;
                var foot = Told(2) == 1 ? OnFloor : OnStage;
                // The server stops accepting visitors while the final scene is playing.
                bool open = Told(1) != 0 && !Inside && !ending;
                Way = Mathf.MoveTowards(Way, open ? 1 : 0, Mathf.Min(Time.unscaledDeltaTime, .1f) / 2.2f);
                if (Way > 0 || way != null) (way ??= new SilentWay(room.transform)).Show(Mathf.SmoothStep(0, 1, Way * 1.6f - .6f), foot);
                var off = body - CabaretPlugin.Origin - foot; float far = Mathf.Abs(off.y) > 3 ? 99 : new Vector2(off.x, off.z).magnitude;
                byProjector = far < 3 && !open && !NativeCabaretClient.InDoorway && !PartyGame.Playing && !StageRoles.Flying;
                if (inside || open && far < 16) usedAt = Time.unscaledTime;
                if (!ready && !building && Time.unscaledTime - usedAt < 1) room.StartCoroutine(Guarded());
                if (ready && Time.unscaledTime - usedAt > 60) { Clear(); return; }
                // Into the beam: the picture goes white, and one is in it.
                bool here = open && ready && Way > .95f && far < 1.05f && !NativeCabaretClient.InDoorway && !PartyGame.Playing && !StageRoles.Flying;
                stepped = here ? stepped + Time.unscaledDeltaTime : 0;
                // A refusal must not leave somebody staring at white. Step away and back to try again.
                bool entering = here && stepped < 4;
                if (entering && stepped > .75f && Time.unscaledTime - askedAt > 1.4f) { askedAt = Time.unscaledTime; NativeCabaretClient.AskProperty(Key + ".enter", 1); }
                bool leaving = Inside && ending && end > Finale - 1.1f;
                // The white picture behind the audience brightens as we approach the return threshold.
                var local = body - CabaretPlugin.Origin - FilmAt;
                float back = Inside && !ending && Mathf.Abs(local.x) < 2.4f ? Mathf.InverseLerp(-7.9f, -9.1f, local.z) : 0;
                float target = entering || leaving ? 1 : back;
                white = Mathf.MoveTowards(white, target, Time.unscaledDeltaTime * (entering || leaving ? 1.35f : back > white ? 3 : .8f));
                Pieces(body);
                Applause(body, over);
                if (Inside && ready)
                {
                    if (holdLeft > 0 && stopped) stoppedTime += Time.unscaledDeltaTime;
                    // The splice clicks once when the room confirms a repair, even if another guest made it.
                    if (lastFault >= 0 && Told(4 + lastFault) == round)
                    {
                        fixedAt = Time.unscaledTime;
                        Click(Spot(lastFault));
                        if (holdSpan > 0) Mended();
                    }
                    lastFault = Fault();
                    Play(); HushSome();
                }
                bool still = Inside && ready && holdLeft > 0;
                if (still != stopped)
                {
                    stopped = still;
                    if (still)
                    {
                        piano.Pause(); reel.Pause();
                        beatLeft = 0;
                        if (heldFor < .6f) Gate(1);
                    }
                    else
                    {
                        if (piano) piano.UnPause();
                        if (reel) reel.UnPause();
                    }
                }
                if (still) Countdown();
                if (!still) Music();
                Show();
            }

            /// What the whole picture looks like: old film, a scratch where something goes wrong, the colour at the end.
            void Show()
            {
                float dt = Time.unscaledDeltaTime;
                was = Mathf.MoveTowards(was, Inside ? 1 : 0, dt * (Inside ? 4 : 1.2f));
                SilentPicture.Whole = was;
                float t = SetTime;
                // It breathes, it does not flash.
                SilentPicture.Flicker = Inside ? .022f * Mathf.Sin(t * 9.1f + 1.7f * Mathf.Sin(t * 2.3f)) + .014f * Mathf.Sin(t * 5.3f) : 0;
                SilentPicture.Grain = .11f;
                var scratch = new Vector4(0, 0, .0016f, white * white * (3 - 2 * white));
                var eye = Camera.main;
                if (Inside && ready && eye)
                {
                    int k = Fault();
                    if (k >= 0)
                    {
                        var v = eye.WorldToViewportPoint(Spot(k));
                        float since = at - Wrong[k, 0], left = Wrong[k, 1] - at;
                        if (v.z > .3f && v.x > -.05f && v.x < 1.05f) { scratch.x = v.x + .004f * Mathf.Sin(t * 3.1f); scratch.y = .55f * Mathf.Clamp01(since * 2.5f) * Mathf.Clamp01(left * 1.5f); }
                    }
                    var red = RoseAt; float run = ending ? Mathf.Max(.55f, 74 * Mathf.Pow(Mathf.Clamp01((end - 2) / 9.5f), 1.7f)) : coloured ? 200 : .55f;
                    SilentPicture.Colour = new Vector4(red.x, red.y, red.z, run);
                }
                else SilentPicture.Colour = Passives.Rose; // (in a beam on the estate the star keeps his rose)
                SilentPicture.Scratch = scratch;
                SilentPicture.Tick();
            }

            void Go(bool inside)
            {
                Inside = inside; white = 1; stepped = 0; was = inside ? 1 : 0; lastFault = -1;
                holdAskedAt = fixedAt = -9;
                stillStamp = beatLeft = 0;
                if (shutter) shutter.Stop();
                if (flourish) flourish.Stop();
                if (inside) Hush(); else Wake();
            }

            // ---- of the estate nothing shows in here
            readonly List<Renderer> hushed = new(), found = new();
            readonly List<Light> dark = new();
            readonly List<Transform> branches = new();
            int nextBranch; float farPlane; bool looking;
            void Before(Camera cam) { if (!Inside || !ready || looking || cam != Camera.main) return; farPlane = cam.farClipPlane; looking = true; cam.farClipPlane = 70; }
            void After(Camera cam) { if (!looking || cam != Camera.main) return; looking = false; cam.farClipPlane = farPlane; }
            void Hush() { branches.Clear(); nextBranch = 0; hushing = true; foreach (Transform t in room.transform.root) branches.Add(t); HushSome(10); }
            void HushSome(float budget = 1.5f)
            {
                if (!hushing) return;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (nextBranch < branches.Count && watch.Elapsed.TotalMilliseconds < budget)
                {
                    var branch = branches[nextBranch++];
                    if (!branch || branch == root || made.Contains(branch.gameObject)) continue;
                    if (branch.name.StartsWith("Native ", StringComparison.Ordinal) && branch.GetComponentInChildren<NativeGuestView>(true)) continue;
                    if (root && root.IsChildOf(branch)) { foreach (Transform t in branch) branches.Add(t); continue; }
                    branch.GetComponentsInChildren(false, found);
                    foreach (var r in found) { if (!r || !r.enabled || r.forceRenderingOff || r.GetComponentInParent<NativeGuestView>() || InFilm(r.bounds.center) && r.bounds.size.x < 60) continue; r.forceRenderingOff = true; hushed.Add(r); }
                    found.Clear();
                    foreach (var l in branch.GetComponentsInChildren<Light>(false)) if (l.enabled && l.type != LightType.Directional && !InFilm(l.transform.position)) { l.enabled = false; dark.Add(l); }
                }
                if (nextBranch >= branches.Count) hushing = false;
            }
            void Wake()
            {
                hushing = false;
                foreach (var r in hushed) if (r) r.forceRenderingOff = false;
                hushed.Clear();
                foreach (var l in dark) if (l) l.enabled = true;
                dark.Clear();
            }

            // ---- building, a piece a frame
            IEnumerator Guarded()
            {
                building = true;
                var steps = Build();
                while (true)
                {
                    object now;
                    try { if (!steps.MoveNext()) break; now = steps.Current; }
                    catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Film: " + e); Clear(); building = false; usedAt = -999; yield break; }
                    yield return now;
                }
                building = false; ready = true;
            }
            void Clear()
            {
                Wake(); ready = stopped = false; ClearMusic();
                foreach (var o in made) if (o) Destroy(o);
                made.Clear(); root = null; ClearTown();
            }

            // ---- its pieces, in the other four places
            static readonly Vector3[] lies = { new(-2.6f, .32f, 6.4f), new(-5.2f, -5.0f, -5.6f), new(-6.6f, .44f, -5.2f), new(-4.4f, .34f, 4.4f) };
            static readonly Vector3 LibraryDoor = new(-42.25f, -.31f, 24.35f), HighHall = new(33.2f, 38, -53.4f);
            GameObject lying; Material pieceLook; int lyingAt = -1; float gone = -1; Sheet paper;
            AudioSource click;
            void Pieces(Vector3 body)
            {
                int mask = Told(0), here = -1;
                if (NativeCabaretClient.InDoorway && !Inside && !InDawn(body) && !InMidnight(body))
                    here = Aloft(body) ? 3 : FarWest(body) ? 1 : UnderIce(body) ? 2 : 0;
                if (gone >= 0) { Flutter(); return; }
                if (here != lyingAt && lying) ClearPieces();
                if (here < 0) return;
                if (!lying)
                {
                    if ((mask >> here & 1) != 0) return;
                    paper ??= Sheet.Read(); lyingAt = here; lying = new GameObject("Something on the floor"); lying.transform.SetParent(room.transform, false);
                    pieceLook = new Material(FestiveShaders.Find("StarlightCabaret/SilentFlat", Shader.Find("Unlit/Transparent Cutout"))) { mainTexture = paper.Paint };
                    lying.AddComponent<MeshFilter>().sharedMesh = paper.Quad("piece", .30f);
                    var r = lying.AddComponent<MeshRenderer>(); r.sharedMaterial = pieceLook; r.shadowCastingMode = ShadowCastingMode.Off;
                }
                var t = lying.transform; var q = lies[here]; bool under = here == 2;
                t.position = CabaretPlugin.Origin + (here == 0 ? LibraryDoor + q : here == 1 ? GlassAt + q : under ? WaterAt + new Vector3(q.x, -q.y, -q.z) : HighHall + q);
                // A strip seen edge-on from one approach comes into view on its next turn.
                t.position += (under ? Vector3.down : Vector3.up) * (.05f * Mathf.Sin(Time.time * 1.9f));
                t.rotation = (under ? new Quaternion(1, 0, 0, 0) : Quaternion.identity) * Quaternion.Euler(12, (Time.time * 36) % 360, 7 + 3 * Mathf.Sin(Time.time * .8f));
                if ((mask >> here & 1) != 0) { gone = 0; Click(t.position); }
            }
            void Flutter()
            {
                gone += Time.unscaledDeltaTime / 2.6f;
                if (!lying || gone > 1) { ClearPieces(); return; }
                var up = lyingAt == 2 ? Vector3.down : Vector3.up; var t = lying.transform;
                t.position += (up * (.7f + gone) + new Vector3(Mathf.Sin(gone * 11), 0, Mathf.Cos(gone * 8)) * .5f) * Time.unscaledDeltaTime;
                t.rotation *= Quaternion.Euler(70 * Time.unscaledDeltaTime, 260 * Time.unscaledDeltaTime, 0); t.localScale = Vector3.one * Mathf.Clamp01((1 - gone) * 2.4f);
            }
            void ClearPieces()
            {
                if (lying) Destroy(lying); if (pieceLook) Destroy(pieceLook); lying = null; pieceLook = null; lyingAt = -1; gone = -1;
                if (paper != null && !Inside && !ready && !building) { paper.Dispose(); paper = null; }
            }
        }

        /// The painted things, all on one sheet (Authoring/silent_film.py).
        sealed class Sheet
        {
            internal Texture2D Paint; JObject where; readonly List<Mesh> cut = new();
            internal static byte[] Bytes(string name) { using var s = typeof(Places).Assembly.GetManifestResourceStream("SilentFilm." + name) ?? throw new InvalidDataException(name); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
            internal static Texture2D Load(string name, bool wrap = false)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Film " + name, wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 4 };
                if (!ImageConversion.LoadImage(t, Bytes(name), true)) throw new InvalidDataException(name);
                return t;
            }
            /// The great one goes to the card packed, a quarter of the size.
            static Texture2D Packed(string name)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Film " + name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
                if (!ImageConversion.LoadImage(t, Bytes(name), false)) throw new InvalidDataException(name);
                t.Compress(true); t.Apply(false, true); return t;
            }
            internal static Sheet Read() => new() { Paint = Packed("set.png"), where = JObject.Parse(System.Text.Encoding.UTF8.GetString(Bytes("set.json"))) };
            internal float Aspect(string name) => (float)where[name][4] / (float)where[name][5];
            /// Standing on its lower edge, this high. It faces -z, as a quad does.
            internal Mesh Quad(string name, float height)
            {
                var a = where[name]; float x = (float)a[0], y = (float)a[1], w = (float)a[2], h = (float)a[3], half = height * Aspect(name) * .5f;
                var m = new Mesh { name = "Film " + name, vertices = new[] { new Vector3(-half, 0, 0), new Vector3(half, 0, 0), new Vector3(half, height, 0), new Vector3(-half, height, 0) },
                    uv = new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, triangles = new[] { 0, 2, 1, 0, 3, 2 }, normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back } };
                m.RecalculateBounds(); cut.Add(m); return m;
            }
            internal void Dispose() { if (Paint) Destroy(Paint); foreach (var m in cut) if (m) Destroy(m); cut.Clear(); }
        }
    }
}
