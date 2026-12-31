using System;
using System.Collections.Generic;
using System.Linq;
using StarlightCabaret;

// Which cell a thing lies in (Mod/BagCells.cs): what comes takes the first free one, what lies there stays. dotnet run --project ci/bag-tests
int bad = 0; void Check(bool ok, string what) { if (!ok) bad++; Console.WriteLine((ok ? "PASS " : "FAIL ") + what); }
List<BagThing> Of(params int[] kinds) => kinds.Select(k => new BagThing { Kind = k, Count = 1 }).ToList();
BagThing Held(int kind) => new() { Kind = kind, Count = 1, Held = true, Passing = true };
string At(BagCells c, params int[] kinds) => string.Join(" ", kinds.Select(k => c.CellOf(k) + 1));

var c = new BagCells(); c.Update(Of(0, 1, 7), 0); Check(At(c, 0, 1, 7) == "1 2 3", "in the order they come: " + At(c, 0, 1, 7));
c.Update(Of(0, 7), 1); c.Update(Of(0, 7), 1.5f); c.Update(Of(0, 7, 1), 1.8f); Check(At(c, 0, 1, 7) == "1 2 3", "out of sight for a moment, it comes back where it was");
c.Update(Of(0, 7), 2); c.Update(Of(0, 7, 20), 4); Check(At(c, 0, 7, 20) == "1 3 2", "what comes takes the first free cell: " + At(c, 0, 7, 20));
c.Update(Of(0, 7, 20, 1), 5); Check(At(c, 0, 1, 7, 20) == "1 4 3 2", "and nothing moves for it: " + At(c, 0, 1, 7, 20));
c.Update(Of(), 6); c.Update(Of(1), 9); Check(At(c, 1) == "1", "an empty bar begins at the first cell, whatever lay where before");
c = new BagCells(); c.Update(Of(), 0); for (int k = 0; k < 6; k++) { c.Update(Of(40 + k), 1 + 3 * k); Check(At(c, 40 + k) == "1", "given and used up, one after the other: always the first (" + At(c, 40 + k) + ")"); c.Update(Of(), 2 + 3 * k); }

c = new BagCells(); for (int k = 0; k < 9; k++) c.Update(Of(100 + k), k); c.Update(Of(108, 50), 9); Check(c.CellOf(50) < 9, "nine kinds had a cell: no second page for two things");
c = new BagCells(); c.Update(Of(Enumerable.Range(0, 11).ToArray()), 0); Check(At(c, 8, 9, 10) == "9 10 11", "more than nine at once: the second page");
c.Update(Of(3, 9, 10), 1); Check(At(c, 3, 9, 10) == "4 10 11", "what lies there stays there");

c = new BagCells(); c.Update(Of(0), 0); var cup = Of(0); cup.Add(Held(5)); c.Update(cup, 1); Check(At(c, 5) == "2", "a cup in the hands shows where it would go");
c.Update(Of(0), 1.2f); c.Update(Of(0), 2); Check(At(c, 5) == "2", "for a moment it may be on its way into the bag"); c.Update(Of(0), 4); Check(c.CellOf(5) < 0, "set down on the table again, the cell is nobody's");
c.Update(cup, 5); Check(c.Move(5, 2, cup) && At(c, 5) == "3", "the digit of an empty cell puts it there"); c.Update(Of(0), 5.3f); c.Update(Of(0, 5), 5.6f); c.Update(Of(0, 5), 9); Check(At(c, 5) == "3", "put away it lies there");
Check(!c.Move(5, 0, Of(0, 5)) && At(c, 0, 5) == "1 3", "not into one where something lies");

c = new BagCells(); c.Update(Of(0, 1), 0, i => i == 0); Check(At(c, 0, 1) == "2 3", "a cell with something of the game's own stays the game's");
c.Update(Of(0, 1), 1, i => i == 1); Check(c.CellOf(0) == 0 && c.CellOf(1) == 2, "and one it takes is given up: " + At(c, 0, 1));

c = new BagCells(); c.Update(Of(0, 1, 7), 0); c.Update(Of(0, 7), 1); var d = new BagCells(); d.Load(c.Save()); d.Update(Of(7, 1, 0), 0); Check(At(d, 0, 1, 7) == "1 2 3", "the evening's cells outlive a restart of the game");
d.Load("5,5,x,-3,8"); d.Update(Of(5, 8, 9), 0); Check(At(d, 5, 8, 9) == "1 5 2", "a damaged note does no harm: " + At(d, 5, 8, 9));

// A long evening: things come and go; nothing lies in two cells, nothing without one, and what is there never moves.
var r = new Random(7); var have = new HashSet<int>(); c = new BagCells(); bool still = true, once = true, has = true;
for (int step = 0; step < 20000; step++)
{
    int k = r.Next(34); var before = have.ToDictionary(x => x, x => c.CellOf(x)); if (!have.Remove(k)) have.Add(k); if (have.Count > 14) have.Remove(have.First());
    c.Update(Of(have.ToArray()), step * .1f); foreach (var (x, cell) in before) if (have.Contains(x) && c.CellOf(x) != cell) still = false;
    var cells = have.Select(x => c.CellOf(x)).ToList(); has &= cells.All(x => x >= 0); once &= cells.Distinct().Count() == cells.Count;
}
Check(still, "in 20000 changes nothing that lay there moved"); Check(once && has, "everything has a cell of its own"); Check(c.Count <= 27, "and the pages stay few: " + c.Count / 9);
Console.WriteLine(bad == 0 ? "ALL PASS" : bad + " FAILED"); return bad;
