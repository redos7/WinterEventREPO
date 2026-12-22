using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace StarlightCabaret
{
    // (2.34.40) One bounded pool for what is prepared off the main thread while a join runs.
    //
    // Pictures, pages, drawn textures, terrain, drinks and snow each used to start workers of their own at the click: some
    // twenty-five at once, against the threads the game itself loads the scene with. Measured on a busy machine, the same
    // build steps then took up to 1.7 times as long on the main thread. Now half the processors (two to four) do this
    // work, below the game's threads in priority, and take first what the build will ask for first.
    internal static class HallWork
    {
        /// What the build needs early; what it draws for itself; pictures in their order of use; the places' pages last.
        internal const int Early = 0, Drawn = 1, Pictures = 2, Pages = 3;
        static readonly SortedDictionary<(int, long), Action> queue = new SortedDictionary<(int, long), Action>();
        static readonly int Most = Math.Max(2, Math.Min(4, Environment.ProcessorCount / 2));
        static long sequence; static int threads, idle, busy, most = Most;
        /// From the click until the hall's build begins the game is loading its scene, on threads of its own and on the main
        /// one: only two of ours run beside it then (measured: with more, that part of the join took up to twice as long).
        internal static void Quiet(bool on) { lock (queue) { most = on ? Math.Min(2, Most) : Most; Monitor.PulseAll(queue); } }

        internal static Task<T> Run<T>(int priority, Func<T> make)
        {
            var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(priority, () => { try { done.SetResult(make()); } catch (Exception ex) { done.SetException(ex); } });
            return done.Task;
        }
        internal static void Post(int priority, Action work)
        {
            lock (queue)
            {
                queue.Add((priority, sequence++), work);
                if (idle > 0) Monitor.Pulse(queue);
                else if (threads < Most)
                {
                    threads++;
                    new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Cabaret hall work" }.Start();
                }
            }
        }
        static void Work()
        {
            while (true)
            {
                Action work = null;
                lock (queue)
                {
                    while (queue.Count == 0 || busy >= most)
                    {
                        idle++; bool woken = Monitor.Wait(queue, 3000); idle--;
                        if (!woken && queue.Count == 0) { threads--; return; }
                    }
                    busy++;
                    (int, long) first = default; foreach (var pair in queue) { first = pair.Key; work = pair.Value; break; }
                    queue.Remove(first);
                }
                try { work(); } catch (Exception ex) { UnityEngine.Debug.LogWarning("[Starlight Cabaret] Hall work: " + ex.GetType().Name + " " + ex.Message); }
                lock (queue) { busy--; if (queue.Count > 0) Monitor.Pulse(queue); }
            }
        }
    }
}
