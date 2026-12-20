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
        ulong presented, acknowledged;
        int firstFrame;
        internal bool AcknowledgeOpening(ulong deadline, bool arrived, bool awaitingRole, int frame)
        {
            if (!arrived || awaitingRole || deadline == acknowledged) return false;
            // Building the room can block the first frame for seconds. Let
            // Unity finish that frame before telling the team we are ready.
            if (presented != deadline)
            {
                presented = deadline;
                firstFrame = frame;
            }
            if (frame == firstFrame) return false;
            acknowledged = deadline;
            return true;
        }

        // A reliable release can arrive several lamp steps late. For a given
        // route the only clock change is from the deadline to an earlier start.
        // Remember that start even if motion moves on to the next route first.
        (ulong begun, int half, int falls)? route;
        ulong started;
        internal ulong ResolveStart((ulong begun, int half, int falls) current, ulong reliable,
            (ulong begun, int half, int falls, ulong start)? motion)
        {
            if (route != current)
            {
                route = current;
                started = reliable;
            }
            if (motion is { } m && (m.begun, m.half, m.falls) == current && m.start >= current.begun)
                started = Math.Min(started, m.start);
            started = Math.Min(started, reliable);
            return started;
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
