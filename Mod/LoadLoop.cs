using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine.LowLevel;
using Debug = UnityEngine.Debug;

namespace StarlightCabaret
{
    // (2.34.30) A diagnostic for --red-load-loop: what filled a long frame of the join, by the engine's own steps.
    // A time mark goes between every subsystem of Unity's player loop, so a frame splits into named parts:
    // EarlyUpdate.UpdatePreloading (scene loading and the loaded scene's Awakes), FixedUpdate.PhysicsFixedUpdate,
    // Update.ScriptRunBehaviourUpdate (every Update, ours and the game's), PostLateUpdate.FinishFrameRendering (culling,
    // drawing, first use of a shader, texture and mesh upload), and «between frames» (present, vsync, the OS).
    // GC.CollectionCount is read at every mark too, so a collection is placed in the part where it happened.
    // Installed only with the flag: nothing is added to the player loop otherwise.
    internal static class LoadLoop
    {
        internal static bool On { get; private set; }
        struct Mark { }
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static string[] names;
        static double[] spent;
        static int[] gcs;
        static long lastTicks;
        static int lastGc;
        static bool primed;
        static readonly double TickMs = 1000.0 / Stopwatch.Frequency;

        internal static void Install()
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var labels = new List<string>();
            var phases = root.subSystemList;
            for (int p = 0; p < phases.Length; p++)
            {
                var phase = phases[p];
                var subs = phase.subSystemList ?? Array.Empty<PlayerLoopSystem>();
                var list = new List<PlayerLoopSystem>();
                string phaseName = phase.type != null ? phase.type.Name : "phase" + p;
                // Mark i ends the part labelled i: the first mark of a phase ends the gap since the last phase
                // («between frames» before the first phase), every later one ends the subsystem just before it.
                list.Add(Marker(labels.Count)); labels.Add(p == 0 ? "between frames" : phaseName + " (gap)");
                foreach (var sub in subs)
                {
                    list.Add(sub);
                    list.Add(Marker(labels.Count)); labels.Add(phaseName + "." + (sub.type != null ? sub.type.Name : "?"));
                }
                phase.subSystemList = list.ToArray();
                phases[p] = phase;
            }
            root.subSystemList = phases;
            names = labels.ToArray(); spent = new double[names.Length]; gcs = new int[names.Length];
            PlayerLoop.SetPlayerLoop(root);
            On = true;
            Debug.Log("[Load trace] loop: " + names.Length + " marks in the player loop");
        }
        static PlayerLoopSystem Marker(int index) => new PlayerLoopSystem { type = typeof(Mark), updateDelegate = () => Hit(index) };
        static void Hit(int index)
        {
            long now = Clock.ElapsedTicks;
            int gc = GC.CollectionCount(0);
            if (primed && LoadTrace.Running)
            {
                spent[index] += (now - lastTicks) * TickMs;
                gcs[index] += gc - lastGc;
            }
            lastTicks = now; lastGc = gc; primed = true;
        }
        /// The parts since the last call over minMs (longest first) with the collections in them; then starts afresh.
        internal static string Take(bool describe, double minMs = 3)
        {
            if (!On) return "";
            string text = "";
            if (describe)
            {
                var order = new List<int>();
                for (int i = 0; i < spent.Length; i++) if (spent[i] >= minMs || gcs[i] > 0) order.Add(i);
                order.Sort((a, b) => spent[b].CompareTo(spent[a]));
                var sb = new StringBuilder();
                foreach (int i in order)
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(Short(names[i])).Append(' ').Append(spent[i].ToString("F0"));
                    if (gcs[i] > 0) sb.Append(" GCx").Append(gcs[i]);
                }
                text = sb.ToString();
            }
            Array.Clear(spent, 0, spent.Length); Array.Clear(gcs, 0, gcs.Length);
            return text;
        }
        static string Short(string name) => name.Replace("ScriptRunBehaviour", "Script").Replace("PostLateUpdate", "PLU").Replace("PreLateUpdate", "PreLU");
    }
}
