using System;
using System.Collections.Generic;

namespace StarlightCabaret
{
    /// One thing as the bar shows it.
    /// `Passing`: only held with the grabber, not put away yet: its cell is given back if it is let go.
    internal struct BagThing { internal int Kind, Count; internal bool Held, Worn, Passing; }

    /// Which cell a kind lies in. A kind keeps its cell all evening, so that the hand learns it; a new one takes the first that
    /// never had any, and only when all nine of a page have had one, that of whatever has been gone the longest.
    internal sealed class BagCells
    {
        internal const int Page = 9;
        /// So long a thing on its way from the hands into the bag may be in neither.
        const float OnItsWay = 1.5f;
        readonly List<int> kinds = new(); readonly List<long> gone = new(); long now;
        /// Only held so far, never put away: seen last at this time. Let go, their cell is nobody's again.
        readonly Dictionary<int, float> passing = new();
        internal int Count => kinds.Count;
        internal int KindAt(int cell) => cell >= 0 && cell < kinds.Count ? kinds[cell] : -1;
        internal int CellOf(int kind) => kind < 0 ? -1 : kinds.IndexOf(kind);
        static bool Has(List<BagThing> things, int kind) { foreach (var t in things) if (t.Kind == kind) return true; return false; }
        /// `closed`: cells that something of the game's own lies in (a stock item in one of the three slots). True: a cell has changed.
        internal bool Update(List<BagThing> things, float time, Func<int, bool> closed = null)
        {
            now++; bool changed = false;
            foreach (var t in things)
            {
                int at = CellOf(t.Kind);
                if (at < 0 || closed != null && closed(at)) { if (at >= 0) Free(at); Put(t.Kind, things, closed); changed = true; if (t.Passing) passing[t.Kind] = time; }
                else gone[at] = 0;
                if (!t.Passing) passing.Remove(t.Kind); else if (passing.ContainsKey(t.Kind)) passing[t.Kind] = time;
            }
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] < 0 || Has(things, kinds[i])) continue; if (gone[i] == 0) gone[i] = now;
                if (passing.TryGetValue(kinds[i], out float seen) && time - seen > OnItsWay) { passing.Remove(kinds[i]); Free(i); changed = true; }
            }
            return changed;
        }
        void Free(int cell) { kinds[cell] = -1; gone[cell] = 0; }
        void Grow(int cells) { while (kinds.Count < cells) { kinds.Add(-1); gone.Add(0); } }
        void Put(int kind, List<BagThing> things, Func<int, bool> closed)
        {
            for (int page = 0; ; page++)
            {
                Grow((page + 1) * Page); int best = -1; long oldest = long.MaxValue;
                for (int i = page * Page; i < (page + 1) * Page; i++)
                {
                    if (closed != null && closed(i)) continue; if (kinds[i] < 0) { best = i; break; }
                    if (!Has(things, kinds[i]) && gone[i] < oldest) { oldest = gone[i]; best = i; }
                }
                if (best < 0) continue; passing.Remove(kinds[best]); kinds[best] = kind; gone[best] = 0; return;
            }
        }
        /// Into this very cell, if nothing lies in it (the digit that was pressed to put it away).
        internal bool Move(int kind, int cell, List<BagThing> things)
        {
            int at = CellOf(kind); if (at < 0 || cell < 0 || cell == at) return false; Grow(cell + 1); int was = kinds[cell]; if (was >= 0 && Has(things, was)) return false;
            (kinds[at], gone[at]) = (was, was < 0 ? 0 : Math.Max(1, gone[cell])); (kinds[cell], gone[cell]) = (kind, 0); return true;
        }
        internal string Save() => string.Join(",", kinds);
        internal void Load(string said)
        {
            Clear(); if (string.IsNullOrEmpty(said)) return;
            foreach (var part in said.Split(',')) { int k = int.TryParse(part, out int v) && v >= 0 && !kinds.Contains(v) ? v : -1; kinds.Add(k); gone.Add(k < 0 ? 0 : 1); if (kinds.Count >= 99) break; }
        }
        internal void Clear() { kinds.Clear(); gone.Clear(); passing.Clear(); now = 1; }
    }
}
