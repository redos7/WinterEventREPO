// dotnet run -c Release --project ci/hour-tests
using System;
using StarlightCabaret;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

// Each boundary belongs to exactly one adjoining span, even at the precision of a float.
for (int i = 0; i < HourTune.Rings; i++)
{
    float z = HourTune.At(i);
    Check(HourTune.Passed(MathF.BitDecrement(z)) == i, $"before ring {i}");
    Check(HourTune.Passed(z) == i + 1 && HourTune.Passed(MathF.BitIncrement(z)) == i + 1, $"at ring {i}");
}
Check(HourTune.Passed(47) == 0 && HourTune.Passed(93) == 15, "full run");
Check(HourTune.Passed(55) - HourTune.Passed(50) == 2, "long frame crossing two rings");
Check(HourTune.Passed(48) - HourTune.Passed(54.5f) == -2, "reverse, stopping exactly on a ring");

// The workshop passage overlaps the lower deck in plan. The upper deck remains playable.
Check(HourLoop.At(5.8f, -26.15f, 55.8f, out _), "approach to workshop");
Check(!HourLoop.At(6.5f, -26.15f, 55.8f, out _), "through workshop gate");
Check(HourLoop.At(6.5f, -17.85f, 55.8f, out _), "above workshop");
Check(HourLoop.At(4.5f, -26.15f, 41, out float after) &&
      HourLoop.At(.7f, -26.15f, 39, out float before) &&
      Math.Abs(HourLoop.Step(before, after) + HourLoop.Step(after, before)) < .0001f &&
      HourLoop.Step(before, after) is > 1 and < 3, "lap seam in both directions");
Console.WriteLine("Hour wheel passed all 15 bell boundaries, long strides, workshop isolation and lap seam.");
