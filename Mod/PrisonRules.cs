using System;
using System.Collections.Generic;
using System.Linq;

namespace StarlightCabaret
{
    /// The prison's times and counts, without Unity (ci/prison-tests).
    internal static class PrisonRules
    {
        internal const float NoteGap = .6f;
        internal enum Blow { None, Short, Full }

        internal static float Left(ulong until, double now, float hz) => (float)Math.Max(0, (until - now) / hz);
        internal static string Clock(float left)
        {
            int s = (int)Math.Ceiling(Math.Max(0, left));
            return s / 60 + ":" + (s % 60).ToString("00");
        }
        /// Seconds of the sentence just worked off. `told` and `tells`: the serial of the news of being sent here, before and now.
        internal static int Cut(ulong before, ulong after, uint told, uint tells, float hz)
            => told != tells || after >= before ? 0 : (int)Math.Round((before - after) / hz);
        /// Which knock of a tune sounds now (-1: none) and for how long it has.
        internal static int Note(double now, ulong from, int notes, float hz, out float into)
        {
            into = 0;
            if (from == 0 || now < from) return -1;
            float age = (float)((now - from) / hz);
            int note = (int)(age / NoteGap + 1e-4f);
            if (note >= notes) return -1;
            into = age - note * NoteGap;
            return note;
        }
        internal static float Way(double now, ulong from, ulong until)
            => until <= from ? 1 : (float)Math.Clamp((now - from) / (until - from), 0, 1);

        /// The use key as a pick: held it rises, let go it falls. Keeps inside the server's own limits (.55 s and .9 s).
        internal sealed class Swing
        {
            const double Gap = .62, Rest = .32, Rise = .64;
            double last = -9, since = -1;
            bool falls;
            internal float Raised { get; private set; }
            internal Blow Step(bool held, double now)
            {
                if (held)
                {
                    if (since < 0) since = now;
                    falls = false;
                    Raised = (float)Math.Clamp((now - Math.Max(since, last + Rest)) / Rise, 0, 1);
                    return Blow.None;
                }
                if (since >= 0) { since = -1; falls = true; }
                if (!falls) return Blow.None;
                if (now - last < Gap) return Blow.None;
                var blow = Raised >= .999f ? Blow.Full : Blow.Short;
                falls = false; Raised = 0; last = now;
                return blow;
            }
            internal void Drop() { since = -1; falls = false; Raised = 0; }
        }

        /// The room's events as each is told of several times: every one once. What was going on before the first look is left out.
        internal sealed class Serials
        {
            long seen = -1;
            internal IEnumerable<uint> Fresh(IEnumerable<uint> told)
            {
                var all = told.ToArray();
                uint newest = all.Length > 0 ? all.Max() : 0;
                if (seen < 0) { seen = newest; return Array.Empty<uint>(); }
                if (all.Length == 0) return all;
                if (newest < seen) seen = 0;
                var fresh = all.Where(s => s > seen).ToArray();
                seen = newest;
                return fresh;
            }
            /// Nothing in the list that has not been told (asked every frame, so without a copy of it).
            internal bool Old(int count, uint newest) => seen >= 0 && (count == 0 || newest == seen);
            internal void Forget() => seen = -1;
        }
    }
}
