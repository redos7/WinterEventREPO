using System;
using StarlightCabaret;

const int hz = 50, rows = 12;
const ulong start = 1734;

// Walk each expected interval in order, including fractional render ticks.
// The two half-tick boundaries per second alternate between rounding up and down.
for (int half = 0; half <= 1; half++)
{
    int quarter = 0, row = 0, direction = 1;
    void Expect(int count, int duration)
    {
        int begin = (quarter * hz + 3) / 4;
        quarter += duration;
        int end = (quarter * hz + 3) / 4;
        for (int tick = begin; tick < end; tick++)
        {
            var actual = QuestFloorSync.Window(rows, half, start, (double)start + tick + .99, hz);
            if (actual != (row, count))
                throw new Exception($"Crossing {half + 1}, tick {tick} expected {(row, count)}, got {actual}");
        }
    }
    while (quarter < 315 * 4)
    {
        Expect(2, 3);
        if (row + direction < 0 || row + direction > rows - 2)
        {
            if (half == 1) Expect(0, 8);
            direction *= -1;
        }
        row += direction;
    }
}

// A five-second gap in quest patches still has motion samples every 100 ms.
var clock = new QuestFloorSync();
for (int tick = 0; tick <= 250; tick += 5)
{
    double now = (double)tick / hz;
    var shown = clock.Read(start + (ulong)tick, now, hz);
    var window = QuestFloorSync.Window(rows, 0, start, shown, hz);
    if (window != (tick * 4 / (3 * hz), 2)) throw new Exception($"Stalled lamp at {tick}");
}
if (QuestFloorSync.Window(rows, 1, start + 300, clock.Read(start + 250, 5, hz), hz) != (0, 2))
    throw new Exception("A fresh path must start at the entrance even if the clock lags");

// Even if motion stops too, keep showing each row. Resume without a
// backward jump when the first packet delivered from the backlog is stale.
clock = default;
for (int tick = 0; tick <= 250; tick++)
{
    double shown = clock.Read(start, tick / (double)hz, hz);
    if (Math.Abs(shown - start - tick) > .001) throw new Exception("Lamp stalled during outage");
}
if (clock.Read(start + 12, 5, hz) < start + 250) throw new Exception("Late packet rewound lamp");
if (clock.Read(start + 12, 20, hz) != start + 12 + 6 * hz) throw new Exception("Unbounded extrapolation");

// Test both arrival orders for each of four players.
for (int slot = 0; slot < 4; slot++)
{
    bool wasGuide = slot == 1 || slot == 3;
    if (QuestFloorSync.AwaitingRole(slot, 0, wasGuide) ||
        !QuestFloorSync.AwaitingRole(slot, 0, !wasGuide) ||
        !QuestFloorSync.AwaitingRole(slot, 1, wasGuide) ||
        QuestFloorSync.AwaitingRole(slot, 1, !wasGuide))
        throw new Exception($"Incorrect role transition for slot {slot}");
}
if (!QuestFloorSync.AwaitingRole(-1, 0, true)) throw new Exception("Missing slot revealed the route");
// Both the route-first and movement-first cases must wait for the actual
// handoff, even if several seconds of the previous sweep have elapsed.
foreach (bool wasGuide in new[] { true, false })
{
    var handoff = new QuestFloorSync();
    int slot = wasGuide ? 1 : 0;
    const ulong deadline = start + 6 * hz, release = start + 4 * hz;
    for (ulong tick = start; tick < release; ++tick)
    {
        if (handoff.AcknowledgeOpening(deadline, QuestFloorSync.AwaitingRole(slot, 1, wasGuide)))
            throw new Exception("Confirmed a role before the avatar moved");
        if (QuestFloorSync.Window(rows, 1, deadline, tick, hz) != (0, 2))
            throw new Exception("Opening light moved before release");
    }
    if (!handoff.AcknowledgeOpening(deadline, QuestFloorSync.AwaitingRole(slot, 1, !wasGuide)) ||
        handoff.AcknowledgeOpening(deadline, false))
        throw new Exception("Expected exactly one confirmation after the swap");
    for (int tick = 0; tick < 38; ++tick)
        if (QuestFloorSync.Window(rows, 1, release, (double)release + tick, hz) != (0, 2))
            throw new Exception("Opening interval cut short");
    if (QuestFloorSync.Window(rows, 1, release, release + 38, hz) != (1, 2))
        throw new Exception("Lamp did not resume after the opening interval");
}
Console.WriteLine("Passed both lamp schedules, delayed snapshots, path reset and delayed role transitions.");
