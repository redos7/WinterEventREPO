using System;
using System.IO;
using System.Text.Json;
using StarlightCabaret;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

// A walker can reach the gallery before the route changes or vice versa.
// Both intermediate frames must hide the path. Never infer a role from actor ID.
for (int slot = 0; slot < 8; ++slot)
{
    bool initialGallery = slot % 2 == 1;
    Check(!QuestFloorSync.AwaitingRole(slot, 0, initialGallery), "first half");
    Check(QuestFloorSync.AwaitingRole(slot, 0, !initialGallery), "motion first");
    Check(QuestFloorSync.AwaitingRole(slot, 1, initialGallery), "route first");
    Check(!QuestFloorSync.AwaitingRole(slot, 1, !initialGallery), "second half");
}
Check(QuestFloorSync.AwaitingRole(-1, 0, false), "absent slot");
Check(QuestFloorSync.AwaitingRole(-1, 1, true), "unknown guide");

const int hz = 50;
const ulong start = 2000;
for (int i = 0; i <= 1000; ++i)
{
    var window = QuestFloorSync.Window(12, 1, start, start + (double)i + .9, hz);
    bool dark = (i >= 413 && i < 513) || (i >= 888 && i < 988);
    Check(window.count == (dark ? 0 : 2), $"blackout at {i}");
    if (dark) Check(window.first == (i < 513 ? 10 : 0), "blackout endpoint");
    Check(QuestFloorSync.Window(12, 0, start, start + (double)i, hz).count == 2, "first half must stay lit");
}
Check(QuestFloorSync.Window(12, 1, start, 1980, hz) == (0, 2), "late clock");
Check(QuestFloorSync.Window(12, 1, start, 2037.999, hz) == (0, 2), "fractional tick");
Check(QuestFloorSync.Window(12, 1, start, 2038, hz) == (1, 2), "first step");
Check(QuestFloorSync.Window(12, 1, start, 2075, hz) == (2, 2), "second step");
Console.WriteLine("Both role arrival orders, absent slots and lamp boundaries passed.");

// Optional replay of the merged 2.34.1 four-player audit, whose original
// spawn order was A=1, B=2, C=3, D=4. Later runs may record other orders.
foreach (string audit in args)
{
    int hidden = 0, mismatches = 0, ticks = 0;
    int[] slots = { 1, 2, 3, 4 };
    foreach (string path in Directory.EnumerateFiles(audit, "?.log"))
    foreach (string line in File.ReadLines(path))
    {
        int at = line.IndexOf(" FLOOR ", StringComparison.Ordinal);
        if (at < 0) continue;
        using var doc = JsonDocument.Parse(line.Substring(at + 7));
        var e = doc.RootElement;
        if (!e.GetProperty("inside").GetBoolean()) continue;
        int slot = Array.IndexOf(slots, e.GetProperty("actor").GetInt32());
        bool gallery = e.GetProperty("gallery").GetBoolean();
        int half = e.GetProperty("half").GetInt32();
        bool waiting = QuestFloorSync.AwaitingRole(slot, half, gallery);
        if (waiting) ++mismatches;
        if (waiting && e.GetProperty("chalk").GetInt32() > 0) ++hidden;
        if (e.TryGetProperty("awaiting", out var seen))
            Check(seen.GetBoolean() == waiting, "Unity and replay disagree");
    }
    foreach (string line in File.ReadLines(Path.Combine(audit, "floor-ticks")))
    {
        var row = Array.ConvertAll(line.Split(' '), int.Parse);
        if (row[3] < 0 || row[5] == 2) continue; // Full path or frozen finale
        var drawn = QuestFloorSync.Window(12, row[2], (ulong)row[7], row[0], hz);
        Check(drawn == (row[3], row[4]), $"lamp differed from server at {row[0]}");
        ++ticks;
    }
    Check(ticks > 0, "no Hard trace");
    Console.WriteLine($"{Path.GetFileName(audit)} verified {ticks} server ticks. Mixed roles {mismatches}, stale chalk samples blocked by replay {hidden}.");
}
