using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The film star's two (FineryKin.cs): standing still, a projector's beam falls on them, and all within two metres is an old
    // film; running, a piano runs along. The world says who, with a word of its own on the row (`reel`): clients from before it
    // take the numbers of `passive` for things they know. Seen and heard by everybody near, and of no use to anybody.
    internal sealed partial class Passives
    {
        const int Reel = 6, ReelSlot = 5;
        const float BeamAfter = .8f, BeamRound = 2, BeamSeen = 32, Runs = 2.7f;
        static bool HasReel(Newtonsoft.Json.Linq.JObject row) => ((int?)row["reel"] ?? 0) == 1;
        float beamed, roof = 3.2f, ran, roofAt; MeshRenderer beam, pool; Mesh beamMesh; Material beamLook, poolLook; AudioSource rag;
        /// For the checks: how far the beam is out, how loud the piano is.
        internal static float Beamed => instance ? instance.beamed : 0;
        internal static string RagSays => instance ? "pace " + instance.paceNow.ToString("F2") + " ran " + instance.ran.ToString("F2") + " on " + SomethingOn() + " clip " + (bool)SilentPiano.Clip("rag") : "-";
        /// Where the red of the rose is let through, and how far round it.
        internal static Vector4 Rose { get; private set; }
        float paceNow, roseAt; KinDrive suitOn;
        internal static float Rag => instance && instance.rag && instance.rag.isPlaying ? instance.rag.volume : 0;

        void Project(Owner o)
        {
            // (Not in the film itself: there everything is one, and what falls from above is not his.)
            bool want = o != null && o.Still > BeamAfter && !o.Low && !Places.InFilm(o.At) && SilentPicture.Supported;
            if (!want && beamed <= 0) { SilentPicture.SpotCount = 0; Rose = default; return; }
            beamed = Mathf.MoveTowards(beamed, want ? 1 : 0, Time.unscaledDeltaTime / (want ? 1.1f : .45f));
            var eye = Camera.main; bool seen = beamed > 0 && o != null && eye && (eye.transform.position - o.At).sqrMagnitude < BeamSeen * BeamSeen && Places.InFilm(eye.transform.position) == Places.InFilm(o.At);
            if (!seen) { SilentPicture.SpotCount = 0; Rose = default; if (beam) beam.enabled = pool.enabled = false; return; }
            if (!beam) MakeBeam();
            if (Time.unscaledTime > roofAt)
            {
                // From under the ceiling, where there is one.
                roofAt = Time.unscaledTime + .5f; float room = Physics.Raycast(o.At + o.Up * 1.9f, o.Up, out var hit, 1.9f, 1, QueryTriggerInteraction.Ignore) ? 1.9f + hit.distance - .08f : 3.6f;
                roof = Mathf.Max(room, 2);
            }
            float k = beamed * beamed * (3 - 2 * beamed);
            if (!suitOn && Time.unscaledTime > roseAt) { roseAt = Time.unscaledTime + 1; foreach (var d in o.Body.GetComponentsInChildren<KinDrive>()) if (d.Rose(out _)) suitOn = d; }
            Rose = suitOn && suitOn.Rose(out var red) ? new Vector4(red.x, red.y, red.z, .17f) : default;
            SilentPicture.Spots[0] = new Vector4(o.At.x + o.Up.x * .9f, o.At.y + o.Up.y * .9f, o.At.z + o.Up.z * .9f, BeamRound * k); SilentPicture.SpotCount = 1;
            beam.enabled = pool.enabled = true; var turn = Quaternion.FromToRotation(Vector3.up, o.Up);
            beam.transform.SetPositionAndRotation(o.At, turn); beam.transform.localScale = new Vector3(1, roof, 1); pool.transform.SetPositionAndRotation(o.At + o.Up * .03f, turn);
            // His own eyes are in the middle of it: thinner for him.
            beamLook.SetFloat("_Show", k * (o.Own ? .35f : .85f)); poolLook.color = new Color(1, .97f, .88f, .26f * k);
        }
        void MakeBeam()
        {
            const int n = 32; var v = new Vector3[2 * n + 2]; var nn = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var t = new int[6 * n];
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2 * Mathf.PI / n; var side = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); v[2 * i] = side * .06f + Vector3.up; v[2 * i + 1] = side * .82f + Vector3.up * .01f;
                nn[2 * i] = nn[2 * i + 1] = side; uv[2 * i] = new Vector2(i / (float)n, 0); uv[2 * i + 1] = new Vector2(i / (float)n, 1);
                if (i == n) break; int k = 2 * i, q = 6 * i; t[q] = k; t[q + 1] = k + 1; t[q + 2] = k + 2; t[q + 3] = k + 2; t[q + 4] = k + 1; t[q + 5] = k + 3;
            }
            beamMesh = Keep(new Mesh { name = "Projector's beam", vertices = v, normals = nn, uv = uv, triangles = t }); beamMesh.bounds = new Bounds(Vector3.up * .5f, new Vector3(2, 1.1f, 2));
            beamLook = Keep(new Material(FestiveShaders.Find("StarlightCabaret/SilentBeam", Shader.Find("Sprites/Default"))) { name = "Projector's beam" });
            var disc = Keep(new Mesh { name = "Projector's light", vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 } });
            var round = Keep(new Texture2D(48, 48, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp });
            for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++) { float r = new Vector2(x - 23.5f, y - 23.5f).magnitude / 23.5f; round.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (1 - r) * 4))); }
            round.Apply(true, true); poolLook = Keep(new Material(Shader.Find("Sprites/Default")) { name = "Projector's light", mainTexture = round, renderQueue = 3011 });
            MeshRenderer Put(string name, Mesh m, Material look) { var go = new GameObject(name); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = look; Plain(r); return r; }
            beam = Put("Projector's beam", beamMesh, beamLook); pool = Put("Projector's light", disc, poolLook); pool.transform.localScale = new Vector3(.95f, 1, .95f);
        }

        /// Quiet, near, and not while anything is on: a film, a song, the scores, the operator's picture, somebody at the microphone, the DJ.
        static bool SomethingOn()
        {
            if (StageRoles.Showing || ScreenVideo.OnScreen || Karaoke.Phase is "called" or "singing") return true;
            var stage = NativeCabaretClient.World?["stage_roles"]; if (((int?)(stage?["dj_track"] as Newtonsoft.Json.Linq.JObject)?["decks"] ?? 0) != 0) return true;
            double now = NativeProps.TickNow(); return stage?["fireworks_until"] is { } until && until.Type == Newtonsoft.Json.Linq.JTokenType.Integer && now >= 0 && (double)until > now;
        }
        void Accompany(Owner o, float dt)
        {
            float pace = o == null ? 0 : (o.Pace - o.Up * o.Rise).magnitude;
            paceNow = pace; ran = o != null && !o.Low && pace > Runs ? Mathf.Min(ran + dt, .5f) : Mathf.Max(ran - dt * 1.4f, 0);
            if (ran <= 0 && (!rag || !rag.isPlaying)) return;
            bool want = o != null && ran > .22f && !Places.InFilm(o.At) && !Places.Filmed && !SomethingOn();
            if (!rag)
            {
                if (!want) return; var clip = SilentPiano.Clip("rag"); if (!clip) return;
                var go = new GameObject("Piano that runs along"); go.transform.SetParent(transform, false); rag = go.AddMapSound(MapBus.Music); rag.clip = clip; rag.loop = true; rag.playOnAwake = false; rag.volume = 0; rag.dopplerLevel = 0;
                rag.spatialBlend = 1; rag.minDistance = 1.5f; rag.maxDistance = 15; rag.rolloffMode = AudioRolloffMode.Linear;
            }
            if (o != null) rag.transform.position = o.At + o.Up;
            // The quicker they run the quicker it is played. (Its key goes up with it, as a film wound too fast.)
            rag.pitch = Mathf.Lerp(rag.pitch, Mathf.Lerp(.88f, 1.26f, Mathf.InverseLerp(Runs, 5.4f, pace)), 1 - Mathf.Exp(-3 * dt));
            rag.volume = Mathf.MoveTowards(rag.volume, want ? .30f : 0, dt * (want ? .9f : .55f));
            if (want && !rag.isPlaying) rag.Play(); else if (!want && rag.volume <= 0 && rag.isPlaying) rag.Pause();
        }
    }
}
