using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.19) The hall is built behind the loading screen a slice at a time, not in one frame.
    //
    // Before, StartRoom.Start built the whole estate synchronously and Unity then ran every hall behaviour's Start in the
    // same frame: on the test stand that one frame lasted 31 s and the loading screen (and the join plate) stood still.
    // Now the build is a queue of steps run under a per-frame time budget while the loading screen is up:
    //   * the level generator waits at its start room until the hall is complete (CabaretLevel's StartRoomGeneration wrap),
    //     so the guest is placed, and the loading screen lifts, only on the finished hall;
    //   * the steps run in the order they always ran: the venue's parts, then (on the root's activation) every Awake and
    //     OnEnable of the hall's own behaviours in Unity's order, then the rest of the event set-up, then their Starts —
    //     the Awake/OnEnable/Start calls are caught by a prefix and queued instead of run in the same frame;
    //   * while any of that is still queued, the hall's behaviours get no Update/LateUpdate/FixedUpdate/OnGUI (they never
    //     saw a frame of a half-built hall before either: it all happened inside one frame);
    //   * the pure-data part of the big models (unzip, parse) is done on worker threads (Packed.Prefetch, StaticGltf.Prefetch).
    // Outside a load (Loading false) Run drains a routine on the spot: everything behaves exactly as it did.
    [DefaultExecutionOrder(-31000)]
    internal sealed class HallStaging : MonoBehaviour
    {
        /// The per-frame budget of hall building while the loading screen is up, in ms. On a machine at ease it is what is left
        /// of a frame of 33 ms (or of the game's frame cap, if that is longer) after the rest of the frame. (2.34.40) Where the
        /// rest of a frame is dear (a slow card, a busy machine) many small slices would mostly pay for frames and stretch
        /// the load, so the build then gets as long as the rest took, while the whole frame stays under LongFrame.
        internal static double BudgetMs = 10;
        const double MinBudget = 8, MaxBudget = 45, AimFrame = 33, LongFrame = 80;
        static double lastFrameAt, lastWork, rest;
        static double NextBudget(double now)
        {
            if (lastFrameAt > 0)
            {
                double other = Math.Max(0, now - lastFrameAt - lastWork);
                rest = rest <= 0 ? other : rest + (Math.Min(other, LongFrame) - rest) * .25;
                double cap = Application.targetFrameRate > 0 && QualitySettings.vSyncCount == 0 ? 1000.0 / Application.targetFrameRate : 0;
                double aim = Math.Max(AimFrame, cap);
                BudgetMs = Math.Max(MinBudget, Math.Min(MaxBudget, Math.Max(aim - rest, Math.Min(rest, LongFrame - rest))));
            }
            lastFrameAt = now;
            return BudgetMs;
        }
        internal static bool Loading { get; private set; }
        /// The hall is not complete yet: its behaviours wait (no per-frame callbacks) and the generator waits.
        internal static bool Holding => Loading && (jobs.Count > 0 || running != null);

        // ---- (2.34.40) the finished hall wakes gradually ----
        // In its first frame every behaviour of the hall ran for the first time at once (0.7-1 s: first use of its code,
        // texts laid out, lights and marks made). So, still behind the loading screen, they get their first frames a few
        // kinds at a time, in the order Unity asked for them; a kind once awake runs every frame from then on, and the
        // hall is complete only when no kind and no routine is left waiting.
        static readonly HashSet<Type> awake = new HashSet<Type>();
        static readonly List<Type> asking = new List<Type>();
        static int batch = 1, routines, resumed;
        /// Whether a behaviour of the hall sits this frame out: the hall is not built yet, or its kind's turn has not come.
        internal static bool Waits(Type kind)
        {
            if (!Loading) return false;
            // The props are never stopped again once awake, whatever is still being built. Only their own frames keep the
            // stock bodies where the server has them: left alone for a few seconds they fall, and those kept below the
            // ground (the stall's cups in stock) fall past the depth at which the stock game destroys a thing for good.
            if (kind == typeof(NativeProps) && awake.Contains(kind)) return false;
            if (Holding) return true;
            if (awake.Contains(kind)) return false;
            if (!asking.Contains(kind)) asking.Add(kind);
            return true;
        }
        /// Lets the next kinds wake; false when nobody was waiting.
        static bool WakeNext(double frameMs)
        {
            bool any = asking.Count > 0 || resumed < routines;
            batch = frameMs > 40 ? 1 : frameMs < 25 ? Math.Min(6, batch + 1) : batch;
            int n = Math.Min(batch, asking.Count);
            for (int i = 0; i < n; i++) awake.Add(asking[i]);
            asking.RemoveRange(0, n);
            if (n == 0 && resumed < routines) resumed++;
            return any;
        }
        internal static Transform Root { get; private set; }
        /// A routine yielding this waits for the next frame whatever the budget left.
        internal static readonly object NextFrame = new object();

        sealed class Job
        {
            internal string Name; internal readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>(); internal Action<Exception> Failed;
        }
        static readonly LinkedList<Job> jobs = new LinkedList<Job>();
        static Job running;
        static int quietFrames, token;
        static double loadingSince;
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        internal static int Steps { get; private set; }
        internal static int Frames { get; private set; }

        internal static void Install(GameObject host, Harmony harmony)
        {
            host.AddComponent<HallStaging>();
            var watch = Stopwatch.StartNew(); int patched = PatchBehaviours(harmony);
            // A coroutine a hall behaviour starts while the hall is still being built runs its first part at once (as
            // Unity does) and the rest once the hall is complete: in the one-frame build none of them got past its first
            // yield before every Start had run (Snowfall's roof plan walks the whole hall).
            try
            {
                harmony.Patch(AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.StartCoroutine), new[] { typeof(IEnumerator) }),
                    new HarmonyMethod(typeof(HallStaging).GetMethod(nameof(HoldRoutine), BindingFlags.Static | BindingFlags.NonPublic)));
                patched++;
            }
            catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Hall staging: coroutines are not held: " + ex.Message); }
            Debug.Log("[Starlight Cabaret] Hall staging: " + patched + " callbacks of the hall's behaviours can wait for the hall (" + watch.ElapsedMilliseconds + " ms)");
        }

        /// A hall build begins under the loading screen: steps from here on run under the budget.
        internal static void Begin(Transform root)
        {
            Cancel(); HallWork.Quiet(false); lastFrameAt = 0; lastWork = 0; rest = 0; BudgetMs = 10; Loading = true; Root = root; quietFrames = 0; awake.Clear(); asking.Clear(); batch = 1; routines = resumed = 0; Steps = 0; Frames = 0; loadingSince = Clock.Elapsed.TotalMilliseconds; token++;
        }
        /// The scene went away (or the build failed): nothing more is run, nothing waits.
        internal static void Cancel()
        {
            foreach (var job in jobs) Unwind(job.Stack);
            if (running != null) Unwind(running.Stack);
            jobs.Clear(); running = null; Loading = false; Root = null; activating = false; caught.Clear();
        }
        /// Runs a routine: queued under the budget while loading, at once otherwise.
        /// From inside a running step (a queued Start that starts a build of its own) the routine runs next, before the
        /// rest of the queue: as it would have run inside that call before.
        internal static void Run(IEnumerator routine, string name, Action<Exception> failed = null)
        {
            if (routine == null) return;
            if (!Loading) { Drain(routine, failed); return; }
            if (stepping) { pushes.Add(Guarded(routine, failed)); return; }
            var job = new Job { Name = name, Failed = failed }; job.Stack.Push(routine); jobs.AddLast(job);
        }
        /// Runs a routine after everything that waits now, also when it is asked for from inside a step (Run would put it first).
        internal static void Last(IEnumerator routine, string name, Action<Exception> failed = null)
        {
            if (routine == null) return; if (!Loading) { Drain(routine, failed); return; }
            var job = new Job { Name = name, Failed = failed }; job.Stack.Push(routine); jobs.AddLast(job);
        }
        static bool stepping;
        static readonly List<IEnumerator> pushes = new List<IEnumerator>();
        /// A routine whose failure is its own: reported to failed, the job it runs in goes on.
        // (the routine a Guarded step was running, for the trace's «slow step» note: the wrapper says nothing)
        static IEnumerator guardedInner;
        static IEnumerator Guarded(IEnumerator routine, Action<Exception> failed)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(routine);
            while (stack.Count > 0)
            {
                object current; bool more;
                try { guardedInner = stack.Peek(); more = stack.Peek().MoveNext(); current = more ? stack.Peek().Current : null; }
                catch (Exception ex) { Unwind(stack); ex = Unwrap(ex); if (failed != null) failed(ex); else Debug.LogException(ex); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }
        /// (what the running routine is at, for the slow-step notes: a room's or a place's name)
        internal static string Part;
        static string Describe(IEnumerator top)
        {
            string name = top.GetType().Name;
            if (guardedInner != null && name.StartsWith("<Guarded>")) { var t = guardedInner.GetType(); name = (t.DeclaringType != null ? t.DeclaringType.Name + "." : "") + t.Name; }
            else if (top.GetType().DeclaringType != null) name = top.GetType().DeclaringType.Name + "." + name;
            // (which part of it: the compiler numbers an iterator's parts in the order they are written)
            var part = (guardedInner != null && top.GetType().Name.StartsWith("<Guarded>") ? guardedInner : top);
            var state = part.GetType().GetField("<>1__state", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return state != null ? name + "#" + state.GetValue(part) : name;
        }
        /// (2.34.40) A plain method's parts, each a step of its own under the loading screen, run at once otherwise. From
        /// inside a step they run next, in order, before the rest of the queue: whatever comes after sees them done.
        internal static void Each(string name, params Action[] parts) => Run(EachOf(parts), name, Rethrow);
        /// (a part whose failure is its caller's, as it was when it ran inside the call)
        internal static void Rethrow(Exception ex) => System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex).Throw();
        static IEnumerator EachOf(Action[] parts) { foreach (var part in parts) { Part = part.Method.Name; part(); yield return null; } Part = null; }
        /// Runs a routine to its end now (the non-loading path, and a fallback).
        internal static void Drain(IEnumerator routine, Action<Exception> failed = null)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(routine);
            try
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    switch (top.Current)
                    {
                        case IEnumerator nested: stack.Push(nested); break;
                        case Task task: task.Wait(); break;
                    }
                }
            }
            catch (Exception ex) { Unwind(stack); if (failed != null) failed(Unwrap(ex)); else Debug.LogException(Unwrap(ex)); }
        }
        /// A failed routine's callers are disposed: their finally blocks run (a half-made venue is destroyed).
        static void Unwind(Stack<IEnumerator> stack)
        {
            while (stack.Count > 0) { var e = stack.Pop(); try { (e as IDisposable)?.Dispose(); } catch (Exception inner) { Debug.LogException(inner); } }
        }
        /// Runs a routine to its end now and throws what it throws (a caller that has its own catch).
        internal static void Complete(IEnumerator routine)
        {
            Exception failure = null;
            Drain(routine, ex => failure = ex);
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
        static Exception Unwrap(Exception ex) => ex is AggregateException a && a.InnerExceptions.Count == 1 ? a.InnerException : ex;

        void Update()
        {
            LoadGc.Tick(NativeCabaretClient.Joining);
            PlacePages.Tick();
            if (!Loading) return;
            if (!Root) { Cancel(); WorkerTexture.Forget(); HallPictures.Forget(); HallPixels.Forget(); PlacePages.Forget(); return; }
            double from = Clock.Elapsed.TotalMilliseconds, frameMs = lastFrameAt > 0 ? from - lastFrameAt : 0, until = from + NextBudget(from);
            bool worked = jobs.Count > 0 || running != null;
            if (worked) Frames++;
            using (LoadTrace.Mark("hall steps"))
            while (Clock.Elapsed.TotalMilliseconds < until)
            {
                if (running == null)
                {
                    if (jobs.Count == 0) break;
                    running = jobs.First.Value; jobs.RemoveFirst();
                }
                if (!Step(running)) break;
            }
            lastWork = Clock.Elapsed.TotalMilliseconds - from;
            // Done: a few frames with nothing queued (a behaviour's first Update may still queue a build of its own).
            if (jobs.Count == 0 && running == null)
            {
                if (WakeNext(frameMs)) quietFrames = 0;
                if (++quietFrames >= 8)
                {
                    LoadTrace.Phase("hall complete");
                    NativeProps.SettleLayers();
                    Debug.Log("[Starlight Cabaret] Hall staging: hall complete in " + ((Clock.Elapsed.TotalMilliseconds - loadingSince) / 1000).ToString("F2") + " s, " + Steps + " steps over " + Frames + " frames");
                    using (LoadTrace.Mark("complete hash")) try { HallHash.Report(Root); } catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Hall hash: " + ex); }
                    Loading = false; Root = null;
                    using (LoadTrace.Mark("complete forget models")) StaticGltf.ForgetAhead();
                    using (LoadTrace.Mark("complete forget audio")) EventFoley.ForgetAudio();
                    using (LoadTrace.Mark("complete forget textures")) { WorkerTexture.Forget(); HallPictures.Forget(); HallPixels.Forget(); PlacePages.Forget(); }
                }
            }
            else quietFrames = 0;
        }
        /// One step of a job; false: stop for this frame (a NextFrame or an unfinished task).
        static bool Step(Job job)
        {
            var stack = job.Stack;
            try
            {
                var top = stack.Peek();
                Steps++;
                bool more;
                stepping = true; pushes.Clear(); guardedInner = null;
                double began = LoadTrace.Running ? LoadTrace.NowMs : -1;
                try { more = top.MoveNext(); }
                finally { stepping = false; }
                if (began >= 0 && LoadTrace.NowMs - began >= 40) LoadTrace.Note("slow step " + job.Name + "/" + Describe(top) + (Part != null ? "[" + Part + "]" : "") + " " + (LoadTrace.NowMs - began).ToString("F0") + " ms");
                bool goOn = true;
                if (!more) stack.Pop();
                else switch (top.Current)
                {
                    case IEnumerator nested: stack.Push(nested); break;
                    case Task task: if (task.IsCompleted) { if (task.IsFaulted) throw task.Exception; } else { stack.Push(WaitFor(task, LoadTrace.Running ? job.Name + "/" + Describe(top) + (Part != null ? "[" + Part + "]" : "") : null)); goOn = false; } break;
                    case object wait when ReferenceEquals(wait, NextFrame): goOn = false; break;
                }
                // What the step started runs before what it yields and before it goes on (first started, first run).
                for (int i = pushes.Count - 1; i >= 0; i--) stack.Push(pushes[i]);
                if (pushes.Count > 0) goOn = true;
                pushes.Clear();
                if (stack.Count == 0) running = null;
                return goOn;
            }
            catch (Exception ex)
            {
                running = null; Unwind(stack);
                ex = Unwrap(ex);
                if (job.Failed != null) job.Failed(ex); else Debug.LogException(ex);
                return true;
            }
        }
        static IEnumerator WaitFor(Task task, string who)
        {
            double from = LoadTrace.NowMs;
            while (!task.IsCompleted) yield return NextFrame;
            if (who != null && LoadTrace.NowMs - from >= 30) LoadTrace.Note("waited " + who + " " + (LoadTrace.NowMs - from).ToString("F0") + " ms");
            if (task.IsFaulted) throw task.Exception;
        }

        // ---- the hall's behaviours: their Awake/OnEnable (on activation) and Start join the queue in Unity's order ----
        static bool activating;
        static readonly List<(Component who, MethodBase what)> caught = new List<(Component, MethodBase)>();
        [ThreadStatic] static bool passing;
        /// Activates the hall's root: the Awake/OnEnable calls it makes come back as one routine to run next, in order.
        internal static IEnumerator Activate(GameObject root)
        {
            if (!Loading) { root.SetActive(true); yield break; }
            activating = true; caught.Clear();
            try { root.SetActive(true); }
            finally { activating = false; }
            var calls = caught.ToArray(); caught.Clear();
            foreach (var (who, what) in calls) { Call(who, what); yield return null; }
        }
        static void Call(Component who, MethodBase what)
        {
            if (!who) return;
            passing = true;
            try { using (LoadTrace.Mark(what.DeclaringType.Name + "." + what.Name)) what.Invoke(who, null); }
            catch (TargetInvocationException ex) { Debug.LogException(ex.InnerException ?? ex, who); }
            finally { passing = false; }
        }
        static IEnumerator Later(Component who, MethodBase what) { Call(who, what); yield break; }
        static bool InHall(Component who) => Root && who && who.transform.IsChildOf(Root);

        static readonly string[] Waiting = { "Update", "LateUpdate", "FixedUpdate", "OnGUI" };
        static int PatchBehaviours(Harmony harmony)
        {
            var self = typeof(HallStaging);
            var wake = new HarmonyMethod(self.GetMethod(nameof(BeforeWake), BindingFlags.Static | BindingFlags.NonPublic));
            var start = new HarmonyMethod(self.GetMethod(nameof(BeforeStart), BindingFlags.Static | BindingFlags.NonPublic));
            var frame = new HarmonyMethod(self.GetMethod(nameof(BeforeFrame), BindingFlags.Static | BindingFlags.NonPublic));
            int patched = 0;
            foreach (var type in AccessTools.GetTypesFromAssembly(self.Assembly))
            {
                if (!typeof(MonoBehaviour).IsAssignableFrom(type) || type.IsGenericTypeDefinition || type.IsAbstract) continue;
                if (type == self || type == typeof(LoadTrace) || type == typeof(CabaretPlugin) || type == typeof(NativeCabaretClient)) continue;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                void Patch(string name, HarmonyMethod prefix)
                {
                    var method = type.GetMethod(name, flags, null, Type.EmptyTypes, null);
                    if (method == null || method.ReturnType != typeof(void)) return;
                    try { harmony.Patch(method, prefix); patched++; } catch (Exception ex) { Debug.LogWarning("[Starlight Cabaret] Hall staging: " + type.Name + "." + name + ": " + ex.Message); }
                }
                Patch("Awake", wake); Patch("OnEnable", wake); Patch("Start", start);
                foreach (var name in Waiting) Patch(name, frame);
            }
            return patched;
        }
        static bool BeforeWake(Component __instance, MethodBase __originalMethod)
        {
            if (!activating || passing || !InHall(__instance)) return true;
            caught.Add((__instance, __originalMethod)); return false;
        }
        static bool BeforeStart(Component __instance, MethodBase __originalMethod)
        {
            if (passing || !Loading || !InHall(__instance)) return true;
            var job = new Job { Name = "start " + __originalMethod.DeclaringType.Name }; job.Stack.Push(Later(__instance, __originalMethod)); jobs.AddLast(job);
            return false;
        }
        static bool BeforeFrame(Component __instance) => !Loading || !InHall(__instance) || !Waits(__instance.GetType());
        static void HoldRoutine(MonoBehaviour __instance, ref IEnumerator routine)
        {
            if (routine != null && Holding && InHall(__instance)) routine = Held(routine);
        }
        static IEnumerator Held(IEnumerator routine)
        {
            if (!routine.MoveNext()) yield break;
            yield return routine.Current;
            // (their first go after the hall is built comes one a frame too, in the order they were started)
            int turn = ++routines, visit = token;
            while (visit == token && Loading && (Holding || resumed < turn)) yield return null;
            while (routine.MoveNext()) yield return routine.Current;
        }
    }
}
