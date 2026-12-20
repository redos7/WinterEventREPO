using System;

namespace StarlightCabaret
{
    internal struct QuestFloorSync
    {
        QuestSweepClock clock;
        // The lamp is visual only. It can coast through a short gap in both
        // channels and does not need the RTT lead used for timed button presses.
        internal double Read(ulong latest, double now, int hz)
        {
            const double horizon = 6;
            clock.Observe(latest, now, hz, horizon, 0);
            return clock.Read(now, hz, horizon);
        }

        // Motion and room snapshots can arrive in either order. A guide must be
        // both on the gallery and assigned to it for this particular crossing.
        internal static bool AwaitingRole(int slot, int half, bool onGallery) =>
            slot < 0 || onGallery != (slot % 2 != half);

        // A reliable command is enough, even if several copies of the pending
        // snapshot arrive before the server removes us from the waiting list.
        ulong acknowledged;
        internal bool AcknowledgeOpening(ulong swap, bool awaitingRole)
        {
            if (awaitingRole || swap == acknowledged) return false;
            acknowledged = swap;
            return true;
        }

        // Mirror FloorLamp::advance in Server/src/quest.rs. A future start
        // holds the opening pair while the new roles are being confirmed.
        internal static (int first, int count) Window(int rows, int half, ulong started, double clock, int hz)
        {
            const int width = 2, step = 3, blackout = 8; // quarter seconds
            int span = rows - width;
            long ticks = (long)Math.Max(0, Math.Floor(clock) - started);
            long elapsed = ticks * 4 / hz - step;
            if (span <= 0 || elapsed < 0) return (0, width);

            int lit = span * step;
            int sweep = lit + (half == 1 ? blackout : 0);
            int phase = (int)(elapsed % sweep);
            int offset = Math.Min(span, 1 + phase / step);
            int first = elapsed / sweep % 2 == 0 ? offset : span - offset;
            return (first, phase < lit ? width : 0);
        }
    }
}
