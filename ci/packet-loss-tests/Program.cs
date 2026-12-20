// dotnet run --project ci/packet-loss-tests -c Release
using System;
using StarlightCabaret;

static void Check(double now, int? expected)
{
    var got = PacketLoss.Measure(now);
    if (got != expected) throw new InvalidOperationException($"At {now}: expected {expected}, got {got}");
}

Check(0, null);
for (uint i = 1; i < 20; i++) PacketLoss.Observe(i, i * .02);
Check(.39, null);
PacketLoss.Observe(20, .40);
Check(.40, 0);
PacketLoss.Observe(22, .44);
Check(.44, 45); // One missing out of 22
PacketLoss.Observe(22, .45);
Check(.45, 45);
PacketLoss.Observe(21, .46);
PacketLoss.Observe(21, .47);
Check(.47, 0);
PacketLoss.Observe(22, 3.4);
Check(3.45, null); // A duplicate can't refresh the window.
PacketLoss.Observe(151, 3.5);
Check(3.5, null);

PacketLoss.Reset();
for (uint i = 0; i < 400; i++)
{
    if (i % 10 != 5) PacketLoss.Observe(unchecked(uint.MaxValue - 280 + i), i * .02);
}
Check(8, 100); // 20 missing in the last 200, including a sequence wrap
PacketLoss.Observe(uint.MaxValue - 275, 8);
Check(8, 100); // An old packet can't replace an unrelated missing one.
for (uint i = 400; i < 600; i++) PacketLoss.Observe(unchecked(uint.MaxValue - 280 + i), i * .02);
Check(12, 0);

PacketLoss.Reset();
Check(0, null);
for (uint i = 1; i <= 121; i++)
    if (i != 10) PacketLoss.Observe(i, i * .1);
Check(12.1, 0); // The gap is outside the time window at low sample rates.
PacketLoss.Observe(999, 12.2);
Check(12.2, null);
Console.WriteLine("Packet loss window passed.");
