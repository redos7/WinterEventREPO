using System;
using UnityEngine;
using UnityEngine.Scripting;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.40) Garbage collection paced while a join runs.
    //
    // Reading the hall's models and texts makes about a gigabyte of short-lived objects in half a minute, the most of
    // it on worker threads in the first seconds. Left alone the collector stops every thread each time the heap
    // grows a little: some thirty times a join, nine to eleven of them in the second after the click. So from the click
    // until the guest is in the hall the collector starts only when asked: once Growth bytes have come on top of what the
    // last collection left, and then in slices of a few milliseconds a frame. At any end (in the hall, back in the
    // menu, too long, too much) it is handed back to the game as it was. Turning it off altogether was measured too: no
    // better in frames, and 1.1 GB more memory at the peak.
    internal static class LoadGc
    {
        const long Growth = 256L << 20, Ceiling = 900L << 20; const ulong Slice = 4000000; const float Longest = 150;
        static bool paced, collecting; static long floor; static float since; static int rounds;
        static GarbageCollector.Mode was;

        internal static void Begin()
        {
            End();
            if (!GarbageCollector.isIncremental || GarbageCollector.GCMode != GarbageCollector.Mode.Enabled) return;
            try { was = GarbageCollector.GCMode; GarbageCollector.GCMode = GarbageCollector.Mode.Manual; } catch (Exception) { return; }
            paced = true; collecting = false; floor = GC.GetTotalMemory(false); since = Time.realtimeSinceStartup; rounds = 0;
        }
        /// Every frame (HallStaging). wanted: the join still runs.
        internal static void Tick(bool wanted)
        {
            if (!paced) return;
            long heap = GC.GetTotalMemory(false);
            if (!wanted || Time.realtimeSinceStartup - since > Longest || heap - floor > Ceiling) { End(); return; }
            if (!collecting && heap - floor < Growth) return;
            collecting = true;
            if (GarbageCollector.CollectIncremental(Slice)) return;
            collecting = false; floor = GC.GetTotalMemory(false); rounds++;
        }
        internal static void End()
        {
            if (!paced) return;
            paced = false; GarbageCollector.GCMode = was;
            Debug.Log("[Starlight Cabaret] Collector handed back after " + (Time.realtimeSinceStartup - since).ToString("F1") + " s, " + rounds + " paced rounds, heap " + (GC.GetTotalMemory(false) >> 20) + " MB");
        }
    }
}
