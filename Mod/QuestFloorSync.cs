using System;

namespace StarlightCabaret
{
    internal static class QuestFloorSync
    {
        // Motion and room snapshots can arrive in either order. A guide must be
        // both on the gallery and assigned to it for this particular crossing.
        internal static bool AwaitingRole(int slot, int half, bool onGallery) =>
            slot < 0 || onGallery != (slot % 2 != half);

        // Mirror FloorLamp::at in Server/src/quest.rs. Use the monotonic quest
        // clock, which also samples movement, even when room patches are late.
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
