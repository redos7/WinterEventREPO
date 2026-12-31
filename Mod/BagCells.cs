using System;
using System.Collections.Generic;

namespace StarlightCabaret
{
    /// One thing as the bar shows it.
    /// `Passing`: only held with the grabber, not put away yet: its cell is given back if it is let go.
    internal struct BagThing { internal int Kind, Count; internal bool Held, Worn, Passing; }

    /// Which cell a kind lies in. What comes takes the first free cell (RED, 31 Dec: it used to take the first that had never held anything, so that
    /// everything new went further and further to the right); what lies there stays where it is, and a gap stays a gap until something new comes.
    internal sealed class BagCells
    {
        internal const int Page = 9;
        /// So long a thing on its way from the hands into the bag may be in neither, and its cell waits for it; and so long after a new start of the
        /// game the evening's things may take to be told.
        const float OnItsWay = 1.5f, Waits = 1, Told = 4;
        /// `gone`: nought where something lies, else since when it is away (less than nought: known from before a new start, not seen yet).
        readonly List<int> kinds = new(); readonly List<float> gone = new(); float told = -1;
        /// Only held so far, never put away: seen last at this time. Let go, their cell is nobody's again.
        readonly Dictionary<int, float> passing = new();
        internal int Count => kinds.Count;
        internal int KindAt(int cell) => cell >= 0 && cell < kinds.Count ? kinds[cell] : -1;
        internal int CellOf(int kind) => kind < 0 ? -1 : kinds.IndexOf(kind);
        static bool Has(List<BagThing> things, int kind) { foreach (var t in things) if (t.Kind == kind) return true; return false; }
        bool Left(int cell, float time) => gone[cell] > 0 ? time - gone[cell] > Waits : gone[cell] < 0 && told >= 0 && time - told > Told;
        /// `closed`: cells that something of the game's own lies in (a stock item in one of the three slots). True: a cell has changed.
        internal bool Update(List<BagThing> things, float time, Func<int, bool> closed = null)
        {
            time = Math.Max(time, .001f); if (told < 0 && things.Count > 0) told = time; bool changed = false;
            foreach (var t in things)
            {
                int at = CellOf(t.Kind); if (at >= 0 && Left(at, time)) { Free(at); at = -1; }
                if (at < 0 || closed != null && closed(at)) { if (at >= 0) Free(at); Put(t.Kind, things, closed, time); changed = true; if (t.Passing) passing[t.Kind] = time; }
                else gone[at] = 0;
                if (!t.Passing) passing.Remove(t.Kind); else if (passing.ContainsKey(t.Kind)) passing[t.Kind] = time;
            }
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] < 0 || Has(things, kinds[i])) continue; if (gone[i] == 0) gone[i] = time;
                if (passing.TryGetValue(kinds[i], out float seen) && time - seen > OnItsWay) { passing.Remove(kinds[i]); Free(i); changed = true; }
            }
            return changed;
        }
        void Free(int cell) { kinds[cell] = -1; gone[cell] = 0; }
        void Grow(int cells) { while (kinds.Count < cells) { kinds.Add(-1); gone.Add(0); } }
        void Put(int kind, List<BagThing> things, Func<int, bool> closed, float time)
        {
            for (int page = 0; ; page++)
            {
                Grow((page + 1) * Page); int best = -1;
                for (int i = page * Page; i < (page + 1) * Page; i++)
                {
                    if (closed != null && closed(i)) continue; if (kinds[i] < 0) { best = i; break; } if (Has(things, kinds[i])) continue;
                    if (Left(i, time)) { best = i; break; } if (best < 0) best = i; // (one that still waits only if the page has no other)
                }
                if (best < 0) continue; passing.Remove(kinds[best]); kinds[best] = kind; gone[best] = 0; return;
            }
        }
        /// Into this very cell, if nothing lies in it (the digit that was pressed to put it away).
        internal bool Move(int kind, int cell, List<BagThing> things)
        {
            int at = CellOf(kind); if (at < 0 || cell < 0 || cell == at) return false; Grow(cell + 1); int was = kinds[cell]; if (was >= 0 && Has(things, was)) return false;
            (kinds[at], gone[at]) = (was, was < 0 ? 0 : gone[cell]); (kinds[cell], gone[cell]) = (kind, 0); return true;
        }
        internal string Save() => string.Join(",", kinds);
        internal void Load(string said)
        {
            Clear(); if (string.IsNullOrEmpty(said)) return;
            foreach (var part in said.Split(',')) { int k = int.TryParse(part, out int v) && v >= 0 && !kinds.Contains(v) ? v : -1; kinds.Add(k); gone.Add(k < 0 ? 0 : -1); if (kinds.Count >= 99) break; }
        }
        internal void Clear() { kinds.Clear(); gone.Clear(); passing.Clear(); told = -1; }
    }
}
