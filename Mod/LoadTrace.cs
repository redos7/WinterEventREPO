using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.19) The join's frame-time trace: from the click on «Join» until the guest stands in the hall, every
    // frame's length, the named steps that ran in it, and the phases (click, scene, hall built, generated, in the hall).
    // One summary line goes to the log per join («LOAD TRACE …») plus the longest frames with what filled them.
    // Launched with --red-load-trace it also times every Awake/Start/OnEnable/Update/LateUpdate/FixedUpdate of the
    // mod's own behaviours (a diagnostic: the patches cost a little in every frame, so never on by default).
    [DefaultExecutionOrder(-32000)]
    internal sealed class LoadTrace : MonoBehaviour
    {
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static LoadTrace instance;
        static bool running;
        static double begunMs, lastMs, generatedMs = -1, hallMs = -1, endAfterMs = -1, builtMs = -1;
        static string why = "";
        static readonly Dictionary<string, double> frameMarks = new Dictionary<string, double>();
        static readonly List<(double at, double ms, string marks)> frames = new List<(double, double, string)>();
        static readonly List<string> phases = new List<string>();
        static readonly List<string> notes = new List<string>();
        static readonly AccessTools.FieldRef<LoadingUI, bool> AnimationDone = AccessTools.FieldRefAccess<LoadingUI, bool>("levelAnimationCompleted");
        internal static bool Deep { get; private set; }
        internal static bool Running => running;
        internal static double NowMs => Clock.Elapsed.TotalMilliseconds;

        internal static void Install(GameObject host, Harmony harmony)
        {
            instance = host.AddComponent<LoadTrace>();
            Packed.MainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var args = Environment.GetCommandLineArgs();
            Deep = args.Any(a => a == "--red-load-trace");
            if (Deep) PatchBehaviours(harmony);
            var frames = args.FirstOrDefault(a => a.StartsWith("--red-load-frames="));
            if (frames != null) { shots = frames.Substring("--red-load-frames=".Length); instance.StartCoroutine(instance.Shots()); }
        }
        /// The join begins (the click): a new trace, the old one is dropped.
        internal static void Begin(string reason)
        {
            running = true; why = reason; begunMs = lastMs = NowMs; generatedMs = hallMs = endAfterMs = builtMs = -1;
            frameMarks.Clear(); frames.Clear(); phases.Clear(); lock (notes) notes.Clear();
            Phase("click");
            Debug.Log("LOAD BEGIN " + reason + (Deep ? " (deep)" : ""));
        }
        internal static void Phase(string name)
        {
            if (!running) return;
            if (name == "built") builtMs = NowMs;
            phases.Add(name + "@" + ((NowMs - begunMs) / 1000).ToString("F2"));
        }
        /// A line for the report (any thread).
        internal static void Note(string line)
        {
            if (!running) return;
            lock (notes) notes.Add(((NowMs - begunMs) / 1000).ToString("F2") + " " + line);
        }
        internal static void Abort(string reason)
        {
            if (!running) return;
            Phase("abort:" + reason); Report(); running = false;
        }
        internal struct Scope : IDisposable
        {
            readonly string name; readonly double from;
            internal Scope(string name) { this.name = name; from = running ? NowMs : -1; }
            public void Dispose() { if (from >= 0 && running) Add(name, NowMs - from); }
        }
        internal static Scope Mark(string name) => new Scope(name);
        internal static void Add(string name, double ms)
        {
            frameMarks.TryGetValue(name, out var had); frameMarks[name] = had + ms;
        }
        void Update()
        {
            if (!running) return;
            double now = NowMs, ms = now - lastMs; lastMs = now;
            string marks = "";
            if (frameMarks.Count > 0)
            {
                if (ms >= 40) marks = string.Join(", ", frameMarks.OrderByDescending(p => p.Value).Take(8).Select(p => p.Key + " " + p.Value.ToString("F0")));
                frameMarks.Clear();
            }
            frames.Add((now - begunMs, ms, marks));
            var generator = LevelGenerator.Instance;
            if (generatedMs < 0 && builtMs >= 0 && generator && generator.Generated && CabaretLevel.Selected) { generatedMs = now; Phase("generated"); }
            if (generatedMs >= 0 && hallMs < 0)
            {
                // In the hall: the loading screen is gone (or its level animation is over) and the player is spawned.
                var loading = LoadingUI.instance;
                if (!loading || !loading.gameObject.activeInHierarchy || AnimationDone(loading)) { hallMs = now; Phase("in hall"); endAfterMs = now + 4000; }
            }
            if (endAfterMs >= 0 && now >= endAfterMs) { Report(); running = false; }
            else if (now - begunMs > 240000) { Phase("timeout"); Report(); running = false; }
        }
        static void Report()
        {
            if (frames.Count == 0) return;
            double max = frames.Max(f => f.ms);
            int over100 = frames.Count(f => f.ms > 100), over50 = frames.Count(f => f.ms > 50), over250 = frames.Count(f => f.ms > 250);
            double total = (hallMs >= 0 ? hallMs : NowMs) - begunMs;
            // The loading span: from the scene's reload until generated (what the loading screen covers).
            var sb = new StringBuilder();
            sb.Append("LOAD TRACE ").Append(why).Append(": in hall after ").Append((total / 1000).ToString("F2")).Append(" s, ")
              .Append(frames.Count).Append(" frames, max ").Append(max.ToString("F0")).Append(" ms, >50 ms ").Append(over50)
              .Append(", >100 ms ").Append(over100).Append(", >250 ms ").Append(over250)
              .Append(", over 100 ms in all ").Append((frames.Where(f => f.ms > 100).Sum(f => f.ms) / 1000).ToString("F2")).Append(" s")
              .Append(Deep ? " (deep)" : "").Append("; phases ").Append(string.Join(" ", phases));
            Debug.Log(sb.ToString());
            foreach (var f in frames.OrderByDescending(f => f.ms).Take(Deep ? 25 : 10))
                Debug.Log("LOAD FRAME t=" + (f.at / 1000).ToString("F2") + " s " + f.ms.ToString("F0") + " ms: " + (f.marks.Length > 0 ? f.marks : "-"));
            // A compact histogram over time: the longest frame of every second.
            var bySecond = frames.GroupBy(f => (int)(f.at / 1000)).Select(g => g.Key + ":" + g.Max(f => f.ms).ToString("F0") + "/" + g.Count());
            lock (notes) if (notes.Count > 0) Debug.Log("LOAD NOTES " + string.Join("; ", notes));
            Debug.Log("LOAD SECONDS (s:max ms/frames) " + string.Join(" ", bySecond));
        }

        // ---- --red-load-frames=<dir>: what the screen showed, at most every 100 ms, while the trace runs (a diagnostic) ----
        static string shots; static double lastShot;
        RenderTexture shotFull, shotSmall;
        System.Collections.IEnumerator Shots()
        {
            var end = new WaitForEndOfFrame();
            try { System.IO.Directory.CreateDirectory(shots); } catch (Exception ex) { Debug.LogWarning("[Load trace] frames: " + ex.Message); yield break; }
            while (true)
            {
                yield return end;
                if (!running || NowMs - lastShot < 100) continue;
                lastShot = NowMs;
                try { Shot(); } catch (Exception ex) { Debug.LogWarning("[Load trace] frames: " + ex.Message); yield break; }
            }
        }
        void Shot()
        {
            if (!shotFull || shotFull.width != Screen.width || shotFull.height != Screen.height) { if (shotFull) Destroy(shotFull); shotFull = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32); }
            if (!shotSmall) shotSmall = new RenderTexture(480, 270, 0, RenderTextureFormat.ARGB32);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(shotFull);
            Graphics.Blit(shotFull, shotSmall, new Vector2(1, -1), new Vector2(0, 1));
            string name = shots + "/f-" + ((NowMs - begunMs) / 1000).ToString("0000.00", System.Globalization.CultureInfo.InvariantCulture) + ".jpg";
            UnityEngine.Rendering.AsyncGPUReadback.Request(shotSmall, 0, TextureFormat.RGBA32, r =>
            {
                if (r.hasError) return;
                var px = r.GetData<byte>().ToArray();
                System.Threading.Tasks.Task.Run(() =>
                {
                    try { System.IO.File.WriteAllBytes(name, ImageConversion.EncodeArrayToJPG(px, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, 480, 270, 0, 80)); }
                    catch { }
                });
            });
        }

        // ---- deep mode: every mod behaviour's callbacks are timed ----
        static readonly string[] Callbacks = { "Awake", "Start", "OnEnable", "Update", "LateUpdate", "FixedUpdate" };
        static void PatchBehaviours(Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(LoadTrace).GetMethod(nameof(Before), BindingFlags.Static | BindingFlags.NonPublic));
            var postfix = new HarmonyMethod(typeof(LoadTrace).GetMethod(nameof(After), BindingFlags.Static | BindingFlags.NonPublic));
            int patched = 0;
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(LoadTrace).Assembly))
            {
                if (!typeof(MonoBehaviour).IsAssignableFrom(type) || type == typeof(LoadTrace) || type.IsGenericTypeDefinition) continue;
                foreach (var name in Callbacks)
                {
                    var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (method == null || method.ReturnType != typeof(void)) continue;
                    try { harmony.Patch(method, prefix, postfix); patched++; } catch (Exception ex) { Debug.LogWarning("[Load trace] " + type.Name + "." + name + ": " + ex.Message); }
                }
            }
            Debug.Log("[Load trace] deep: " + patched + " callbacks timed");
        }
        static void Before(out double __state) => __state = running ? NowMs : -1;
        static void After(double __state, MethodBase __originalMethod)
        {
            if (__state < 0 || !running) return;
            Add(__originalMethod.DeclaringType.Name + "." + __originalMethod.Name, NowMs - __state);
        }
    }
}
