using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StarlightCabaret
{
    // (2.34.40) What the hall draws for itself by arithmetic (floorboards, dials, room signs, splats of snow, a woven fjord)
    // worked out on worker threads from the click on Join. Every one is a pure function of constants, so the result is the
    // same wherever it runs; the place that wants it takes it (Take) and only fills its texture, or works it out on the
    // spot when nothing was started ahead (a visit without a click).
    internal static class HallPixels
    {
        static readonly Dictionary<string, Task<object>> ahead = new Dictionary<string, Task<object>>();
        internal static void PrepareAhead()
        {
            // Their types are set up here, on the main thread, so that no worker is the first to touch one and runs its
            // static set-up (words in the player's language, accessors into the game) there.
            foreach (var t in new[] { typeof(QuestFloor), typeof(QuestRooms), typeof(ClockTower), typeof(SnowHits), typeof(Places), typeof(QuestLoom), typeof(RouteModels), typeof(WorkerDxt), typeof(WorkerImage) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            Start("floor", QuestFloor.Drawn); Start("signs", QuestRooms.SignPixels); Start("dial", ClockTower.DialPixels);
            for (int i = 0; i < 3; i++) { int k = i; Start("splat" + k, () => SnowHits.SplatPixels(k)); }
            Start("manta", Places.MantaPixels); Start("aurora", QuestLoom.AuroraPixels); Start("route", RouteModels.Atlas);
        }
        internal static void Start(string key, Func<object> make) { lock (ahead) if (!ahead.ContainsKey(key)) ahead[key] = HallWork.Run(HallWork.Drawn, make); }
        /// The task to wait on (a step yields it) before Take, or null.
        internal static Task Pending(string key) { lock (ahead) return ahead.TryGetValue(key, out var t) && !t.IsCompleted ? t : null; }
        internal static T Take<T>(string key, Func<object> make)
        {
            Task<object> task;
            lock (ahead) { if (ahead.TryGetValue(key, out task)) ahead.Remove(key); }
            if (task != null) try { return (T)task.Result; } catch (AggregateException) { }
            return (T)make();
        }
        internal static void Forget() { lock (ahead) ahead.Clear(); }
    }
}
