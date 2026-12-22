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
        static bool vanilla;
        static int gcAtFrame;
        /// How long the trace goes on after the guest stands in the hall (the first seconds must not hitch either).
        const double TailMs = 10000;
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
            if (args.Any(a => a == "--red-load-stock")) { try { PatchBehaviours(harmony, typeof(LevelGenerator).Assembly, nameof(AfterStock), "stock"); } catch (Exception ex) { Debug.LogWarning("[Load trace] stock: " + ex.Message); } }
            // (--red-load-others: every other loaded assembly's behaviours too, e.g. a test probe's; delayed so the
            // probe plugin, loaded after this one, is there)
            if (args.Any(a => a == "--red-load-others")) instance.StartCoroutine(instance.PatchOthers(harmony));
            // (2.34.40) --red-load-types=A,B: every method of those types timed, one of 12 ms or more noted by name
            var inside = args.FirstOrDefault(a => a.StartsWith("--red-load-types="));
            if (inside != null) PatchInside(harmony, inside.Substring("--red-load-types=".Length).Split(','));
            HallHash.On = args.Any(a => a == "--red-load-hash");
            WorkerImage.Configure(args); HallPictures.Log = args.Any(a => a == "--red-load-pictures");
            if (args.Any(a => a == "--red-load-api")) { try { LoadApi.Install(harmony); } catch (Exception ex) { Debug.LogWarning("[Load trace] api: " + ex.Message); } }
            if (args.Any(a => a == "--red-load-loop")) { try { LoadLoop.Install(); } catch (Exception ex) { Debug.LogWarning("[Load trace] loop: " + ex.Message); } }
            // (2.34.31) --red-load-vanilla: the reference. A stock single-player game is started from the main menu and
            // its level load traced the same way; then the test probe's result file is written and the game quits.
            if (args.Any(a => a == "--red-load-vanilla")) { vanilla = true; instance.StartCoroutine(instance.Vanilla(args)); }
            var frames = args.FirstOrDefault(a => a.StartsWith("--red-load-frames="));
            if (frames != null) { shots = frames.Substring("--red-load-frames=".Length); instance.StartCoroutine(instance.Shots()); }
        }
        /// The join begins (the click): a new trace, the old one is dropped.
        internal static void Begin(string reason)
        {
            running = true; why = reason; begunMs = lastMs = NowMs; generatedMs = hallMs = endAfterMs = builtMs = -1;
            frameMarks.Clear(); frames.Clear(); phases.Clear(); lock (notes) notes.Clear(); gcAtFrame = GC.CollectionCount(0); LoadLoop.Take(false);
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
            bool slow = ms >= 33;
            int gc = GC.CollectionCount(0);
            if (frameMarks.Count > 0)
            {
                if (slow) marks = "ours: " + string.Join(", ", frameMarks.OrderByDescending(p => p.Value).Take(14).Select(p => p.Key + " " + p.Value.ToString("F0")));
                frameMarks.Clear();
            }
            string loop = LoadLoop.Take(slow);
            if (slow && loop.Length > 0) marks += (marks.Length > 0 ? " | " : "") + "loop: " + loop;
            else if (slow && gc != gcAtFrame) marks += (marks.Length > 0 ? " | " : "") + "GCx" + (gc - gcAtFrame);
            gcAtFrame = gc;
            frames.Add((now - begunMs, ms, marks));
            var generator = LevelGenerator.Instance;
            if (generatedMs < 0 && (builtMs >= 0 || vanilla) && generator && generator.Generated && (vanilla ? why == "vanilla" && generator != menuGenerator && !SafeMainMenu() : CabaretLevel.Selected)) { generatedMs = now; Phase("generated"); }
            if (generatedMs >= 0 && hallMs < 0)
            {
                // In the hall: the loading screen is gone (or its level animation is over) and the player is spawned.
                var loading = LoadingUI.instance;
                if (!loading || !loading.gameObject.activeInHierarchy || AnimationDone(loading)) { hallMs = now; Phase("in hall"); endAfterMs = now + TailMs; }
            }
            if (endAfterMs >= 0 && now >= endAfterMs) { Report(); running = false; }
            else if (now - begunMs > 240000) { Phase("timeout"); Report(); running = false; }
        }
        static void Report()
        {
            if (frames.Count == 0) return;
            double max = frames.Max(f => f.ms);
            int over100 = frames.Count(f => f.ms > 100), over50 = frames.Count(f => f.ms > 50), over250 = frames.Count(f => f.ms > 250), over33 = frames.Count(f => f.ms > 33);
            // After arrival (the first seconds in the hall): its own count.
            double hallAt = hallMs >= 0 ? hallMs - begunMs : double.MaxValue;
            var after = frames.Where(f => f.at >= hallAt).ToList();
            double total = (hallMs >= 0 ? hallMs : NowMs) - begunMs;
            // The loading span: from the scene's reload until generated (what the loading screen covers).
            var sb = new StringBuilder();
            sb.Append("LOAD TRACE ").Append(why).Append(": in hall after ").Append((total / 1000).ToString("F2")).Append(" s, ")
              .Append(frames.Count).Append(" frames, max ").Append(max.ToString("F0")).Append(" ms, >33 ms ").Append(over33).Append(", >50 ms ").Append(over50)
              .Append(", >100 ms ").Append(over100).Append(", >250 ms ").Append(over250)
              .Append(", over 100 ms in all ").Append((frames.Where(f => f.ms > 100).Sum(f => f.ms) / 1000).ToString("F2")).Append(" s")
              .Append("; after arrival ").Append(after.Count).Append(" frames, max ").Append(after.Count > 0 ? after.Max(f => f.ms).ToString("F0") : "-")
              .Append(" ms, >33 ms ").Append(after.Count(f => f.ms > 33))
              .Append(Deep ? " (deep)" : "").Append(LoadLoop.On ? " (loop)" : "").Append("; phases ").Append(string.Join(" ", phases));
            Debug.Log(sb.ToString());
            foreach (var f in (LoadLoop.On ? frames.Where(f => f.ms > 33).OrderBy(f => f.at) : frames.OrderByDescending(f => f.ms).Take(Deep ? 25 : 10)))
                Debug.Log("LOAD FRAME t=" + (f.at / 1000).ToString("F2") + " s " + f.ms.ToString("F0") + " ms: " + (f.marks.Length > 0 ? f.marks : "-"));
            // A compact histogram over time: the longest frame of every second.
            var bySecond = frames.GroupBy(f => (int)(f.at / 1000)).Select(g => g.Key + ":" + g.Max(f => f.ms).ToString("F0") + "/" + g.Count());
            lock (notes) if (notes.Count > 0) Debug.Log("LOAD NOTES " + string.Join("; ", notes));
            Debug.Log("LOAD SECONDS (s:max ms/frames) " + string.Join(" ", bySecond));
            if (vanilla && why == "vanilla") VanillaDone(max, over33, over50, over100, total);
        }

        // ---- --red-load-vanilla: a stock level load as the reference ----
        static string vanillaResult;
        System.Collections.IEnumerator Vanilla(string[] args)
        {
            int flag = Array.IndexOf(args, "--red-native-view-probe");
            if (flag >= 0 && flag + 1 < args.Length) vanillaResult = args[flag + 1];
            // (SemiFunc.IsMainMenu throws until the RunManager exists: a throw here means «not yet»)
            while (!AtMainMenu()) yield return null;
            menuGenerator = LevelGenerator.Instance;
            Begin("vanilla");
            SemiFunc.MainMenuSetSingleplayer();
            MenuManager.instance.PageCloseAll();
            SemiFunc.MenuActionSingleplayerGame();
        }
        // (the main menu is a generated level too: the stock one has arrived when another generator has finished)
        static LevelGenerator menuGenerator;
        static bool SafeMainMenu() { try { return SemiFunc.IsMainMenu(); } catch (Exception) { return true; } }
        static bool AtMainMenu()
        {
            try { return RunManager.instance && SemiFunc.IsMainMenu() && FindObjectOfType<MenuPageMain>() && Time.realtimeSinceStartup > 2; }
            catch (Exception) { return false; }
        }
        static void VanillaDone(double max, int over33, int over50, int over100, double total)
        {
            vanilla = false;
            string level = "?"; try { level = RunManager.instance.levelCurrent.name; } catch (Exception) { }
            Debug.Log("NATIVE VIEW PASS vanilla level load traced (" + level + ")");
            try
            {
                if (vanillaResult != null)
                {
                    System.IO.File.WriteAllText(vanillaResult, "{\"ok\":true,\"detail\":\"vanilla level load traced: max " + max.ToString("F0") + " ms, >33 " + over33 + ", >50 " + over50 + ", >100 " + over100 + ", in level after " + (total / 1000).ToString("F2") + " s\"}");
                }
            }
            catch (Exception ex) { Debug.LogWarning("[Load trace] vanilla result: " + ex.Message); }
            Application.Quit();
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
        static void PatchBehaviours(Harmony harmony) => PatchBehaviours(harmony, typeof(LoadTrace).Assembly, nameof(After), "deep");
        // (2.34.32) --red-load-stock: the game's own behaviours timed the same way, as «stock Type.Method»
        static void PatchBehaviours(Harmony harmony, Assembly assembly, string after, string label)
        {
            var prefix = new HarmonyMethod(typeof(LoadTrace).GetMethod(nameof(Before), BindingFlags.Static | BindingFlags.NonPublic));
            var postfix = new HarmonyMethod(typeof(LoadTrace).GetMethod(after, BindingFlags.Static | BindingFlags.NonPublic));
            int patched = 0;
            foreach (var type in AccessTools.GetTypesFromAssembly(assembly))
            {
                if (!typeof(MonoBehaviour).IsAssignableFrom(type) || type == typeof(LoadTrace) || type.IsGenericTypeDefinition) continue;
                foreach (var name in Callbacks)
                {
                    var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (method == null || method.ReturnType != typeof(void)) continue;
                    if (method.GetMethodBody() == null) continue;
                    try { harmony.Patch(method, prefix, postfix); patched++; } catch (Exception ex) { if (label == "deep") Debug.LogWarning("[Load trace] " + type.Name + "." + name + ": " + ex.Message); }
                }
            }
            Debug.Log("[Load trace] " + label + ": " + patched + " callbacks timed");
        }
        System.Collections.IEnumerator PatchOthers(Harmony harmony)
        {
            yield return new WaitForSecondsRealtime(3);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var n = assembly.GetName().Name;
                if (assembly == typeof(LoadTrace).Assembly || assembly == typeof(LevelGenerator).Assembly || n.StartsWith("Unity") || n.StartsWith("System") || n == "mscorlib" || n.StartsWith("Mono.")) continue;
                try { PatchBehaviours(harmony, assembly, nameof(AfterStock), "others " + n); } catch (Exception) { }
            }
        }
        static void PatchInside(Harmony harmony, string[] names)
        {
            var prefix = new HarmonyMethod(typeof(LoadTrace).GetMethod(nameof(Before), BindingFlags.Static | BindingFlags.NonPublic));
            var postfix = new HarmonyMethod(typeof(LoadTrace).GetMethod(nameof(AfterInside), BindingFlags.Static | BindingFlags.NonPublic));
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            int patched = 0;
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(LoadTrace).Assembly))
            {
                var top = type; while (top.DeclaringType != null) top = top.DeclaringType;
                if (Array.IndexOf(names, top.Name) < 0 || type.ContainsGenericParameters) continue;
                foreach (var m in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)))
                {
                    if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null || m.GetMethodBody().GetILAsByteArray().Length < 40) continue;
                    try { harmony.Patch(m, prefix, postfix); patched++; } catch (Exception) { }
                }
            }
            Debug.Log("[Load trace] inside: " + patched + " methods timed");
        }
        static void AfterInside(double __state, MethodBase __originalMethod)
        {
            if (__state < 0 || !running) return;
            double ms = NowMs - __state;
            if (ms >= 12) Note("inside " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name + " " + ms.ToString("F0") + " ms");
        }
        static void AfterStock(double __state, MethodBase __originalMethod)
        {
            if (__state < 0 || !running) return;
            Add("stock " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name, NowMs - __state);
        }
        static void Before(out double __state) => __state = running ? NowMs : -1;
        static void After(double __state, MethodBase __originalMethod)
        {
            if (__state < 0 || !running) return;
            Add(__originalMethod.DeclaringType.Name + "." + __originalMethod.Name, NowMs - __state);
        }
    }
}
