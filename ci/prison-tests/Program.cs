using System;
using System.Collections.Generic;
using System.Linq;
using StarlightCabaret;

int failed = 0;
void Same<T>(string what, T expected, T actual)
{
    if (EqualityComparer<T>.Default.Equals(expected, actual)) return;
    failed++;
    Console.WriteLine($"{what}: expected {expected}, got {actual}");
}
void Near(string what, double expected, double actual, double within = .001)
{
    if (Math.Abs(expected - actual) <= within) return;
    failed++;
    Console.WriteLine($"{what}: expected {expected}, got {actual}");
}

const float hz = 50;

Same("three minutes", "3:00", PrisonRules.Clock(180));
Same("a started second counts", "2:00", PrisonRules.Clock(119.02f));
Same("under a minute", "0:07", PrisonRules.Clock(6.4f));
Same("ten minutes", "10:00", PrisonRules.Clock(600));
Same("over", "0:00", PrisonRules.Clock(0));
Same("never below zero", "0:00", PrisonRules.Clock(-3));
Near("time left", 10, PrisonRules.Left(1500, 1000, hz));
Near("nothing left", 0, PrisonRules.Left(1500, 1600, hz));

Same("a full hopper", 15, PrisonRules.Cut(9000, 8250, 0, 0, hz));
Same("the nut", 30, PrisonRules.Cut(9000, 7500, 4, 4, hz));
Same("the same time told again", 0, PrisonRules.Cut(9000, 9000, 4, 4, hz));
Same("a new sentence is no reward", 0, PrisonRules.Cut(9000, 6000, 4, 5, hz));
Same("a longer time is no reward", 0, PrisonRules.Cut(9000, 12000, 4, 4, hz));
Same("a minute more", 60, PrisonRules.Added(9000, 12000, 4, 4, hz));
Same("reads as", "+1:00", "+" + PrisonRules.Clock(PrisonRules.Added(9000, 12000, 4, 4, hz)));
Same("time off is nothing more", 0, PrisonRules.Added(9000, 8250, 4, 4, hz));
Same("a new sentence is no more either", 0, PrisonRules.Added(9000, 12000, 4, 5, hz));

// A short tap: one weak blow at once.
{
    var swing = new PrisonRules.Swing();
    Same("nothing without the key", PrisonRules.Blow.None, swing.Step(false, 0));
    Same("raising", PrisonRules.Blow.None, swing.Step(true, 1));
    Same("a tap", PrisonRules.Blow.Short, swing.Step(false, 1.1));
    Same("only one", PrisonRules.Blow.None, swing.Step(false, 1.12));
}
// Held to the top.
{
    var swing = new PrisonRules.Swing();
    for (double t = 1; t < 1.8; t += .02) Same("held", PrisonRules.Blow.None, swing.Step(true, t));
    Near("at the top", 1, swing.Raised);
    Same("a full swing", PrisonRules.Blow.Full, swing.Step(false, 1.82));
    Near("down again", 0, swing.Raised);
}
// Let go right at the top: a clean blow. A little early still is, too late is a full one, too early a short one.
foreach (var (at, want) in new[] { (1.55, PrisonRules.Blow.Short), (1.60, PrisonRules.Blow.Clean), (1.64, PrisonRules.Blow.Clean), (1.80, PrisonRules.Blow.Clean), (1.83, PrisonRules.Blow.Full) })
{
    var swing = new PrisonRules.Swing();
    for (double t = 1; t < at - .005; t += .01) Same("held", PrisonRules.Blow.None, swing.Step(true, t));
    Same("let go at " + at, want, swing.Step(false, at));
}
// The key held on: it falls by itself every 1.2 s, never clean, and letting go in between is one more short blow at most.
{
    var swing = new PrisonRules.Swing();
    var at = new List<double>();
    for (double t = 1; t < 13; t += 1 / 100.0) { var blow = swing.Step(true, t); if (blow != PrisonRules.Blow.None) { at.Add(t); Same("by itself", PrisonRules.Blow.Full, blow); } }
    Same("a blow every two beats", 10, at.Count);
    for (int i = 1; i < at.Count; i++) Near("steady", 1.2, at[i] - at[i - 1], .011);
}
// The cart's line and its going: the same numbers as in Server/src/prison_cart_tests.rs.
{
    var rail = new PrisonRules.Rail();
    rail.Line(-6.85f, 5.3f, 3.45f, 5.3f); rail.Arc(3.45f, 4.15f, 1.15f, 90, 0); rail.Line(4.6f, 4.15f, 4.6f, 3.6f);
    rail.Arc(2.225f, 3.6f, 2.375f, 0, -53.130102f); rail.Arc(5.075f, -.2f, 2.375f, 126.869898f, 180); rail.Line(2.7f, -.2f, 2.7f, -1.9f);
    foreach (var (s, x, z, tx, tz) in new[] { (0f, -6.85, 5.3, 1.0, 0.0), (11f, 4.1077, 5.0934, .8203, -.5719), (13.5f, 4.4517, 2.774, -.3478, -.9376), (16f, 2.9331, .8261, -.4321, -.9018), (99f, 2.7, -1.9, 0.0, -1.0) })
    {
        rail.At(s, out var at, out var way);
        Near("the rail, x at " + s, x, at.x, .002); Near("the rail, z at " + s, z, at.z, .002); Near("its way, x at " + s, tx, way.x, .002); Near("its way, z at " + s, tz, way.z, .002);
    }
    PrisonRules.Ride Roll(float v, float to) => new PrisonRules.Ride { From = 1000, S = 2, V = v, To = to };
    foreach (var (ride, tick, s, v) in new[] { (Roll(0, 2), 1025, 2.325, 1.3), (Roll(0, 2), 1100, 5.231, 2.0), (Roll(2, 0), 1050, 3.6, 1.2), (Roll(2, 0), 1500, 4.5, 0.0),
        (Roll(-2, 2), 1050, 1.3, .6), (new PrisonRules.Ride { Kind = 1, From = 1000, S = 18, To = 6, Until = 1300 }, 1075, 16.125, -2.25) })
    {
        var (a, b) = ride.At(tick, hz);
        Near("the cart at " + tick, s, a, .002); Near("its pace at " + tick, v, b, .002);
    }
}
// Glints: on the coal in reach of a small turn of the head, never where the last one was.
{
    var dice = new Random(11);
    float x = 0, y = 0;
    for (int i = 0; i < 5000; i++)
    {
        var (a, b) = PrisonRules.Glint(x, y, dice.NextDouble);
        double far = Math.Sqrt((a - x) * (a - x) + (b - y) * (b - y));
        if (far < .19 || far > 1.25 || Math.Abs(a) > .61 || Math.Abs(b) > .55) Same("a glint", "in its place", $"{x:F2},{y:F2} -> {a:F2},{b:F2}");
        (x, y) = i % 50 == 0 ? ((float)dice.NextDouble() * 1.6f - .8f, (float)dice.NextDouble() * 1.8f - .9f) : (a, b);
    }
}
Same("the scale", "0,1,2,3,4,5,6,7", string.Join(",", System.Linq.Enumerable.Range(1, 8).Select(PrisonRules.Step)));
for (int row = 9; row < 60; row++) if (PrisonRules.Step(row) is < 4 or > 7) Same("the top of the scale", "4..7", row + ": " + PrisonRules.Step(row));

// However the key is worked, the server's two rules hold: .55 s between blows, .9 s before a full one.
{
    var dice = new Random(5);
    var swing = new PrisonRules.Swing();
    double last = -9; int blows = 0, full = 0;
    bool down = false;
    for (double t = 0; t < 600; t += 1 / 60.0)
    {
        if (dice.Next(9) == 0) down = !down;
        var blow = swing.Step(down, t);
        if (blow == PrisonRules.Blow.None) continue;
        double since = t - last; last = t; blows++;
        if (since < .58) Same("too soon", ">= .58", since.ToString("F3"));
        if (blow == PrisonRules.Blow.Clean) { full++; if (since < .905) Same("clean too soon", ">= .905", since.ToString("F3")); }
        if (blow == PrisonRules.Blow.Full) { full++; if (since < .93) Same("full too soon", ">= .93", since.ToString("F3")); }
    }
    Same("many blows", true, blows > 300);
    Same("some of them full or clean", true, full > 5);
}
// Taps faster than the pick can follow are not lost: one is kept.
{
    var swing = new PrisonRules.Swing();
    swing.Step(true, 1); Same("first", PrisonRules.Blow.Short, swing.Step(false, 1.05));
    swing.Step(true, 1.2); Same("waits", PrisonRules.Blow.None, swing.Step(false, 1.25));
    var late = PrisonRules.Blow.None; double at = 0;
    for (double t = 1.26; t < 2 && late == PrisonRules.Blow.None; t += .01) { late = swing.Step(false, t); at = t; }
    Same("then falls", PrisonRules.Blow.Short, late);
    Near("as soon as it may", 1.65, at, .06);
}
{
    var swing = new PrisonRules.Swing();
    swing.Step(true, 1); swing.Drop();
    Same("the pick was put away", PrisonRules.Blow.None, swing.Step(false, 1.4));
}

Same("the first knock", 0, PrisonRules.Note(1000, 1000, 3, hz, out float into)); Near("just now", 0, into);
Same("the second", 1, PrisonRules.Note(1035, 1000, 3, hz, out into)); Near("a tenth ago", .1, into);
Same("before", -1, PrisonRules.Note(999, 1000, 3, hz, out _));
Same("after the last", -1, PrisonRules.Note(1091, 1000, 3, hz, out _));
Same("not knocked yet", -1, PrisonRules.Note(20, 0, 3, hz, out _));

Near("half way", .5, PrisonRules.Way(1050, 1000, 1100));
Near("there", 1, PrisonRules.Way(1200, 1000, 1100));
Near("not started", 0, PrisonRules.Way(900, 1000, 1100));
Near("no length", 1, PrisonRules.Way(1000, 1000, 1000));

// Events: each once, in order; the first sight of the room plays nothing.
{
    var seen = new PrisonRules.Serials();
    Same("a baseline", "", string.Join(",", seen.Fresh(new uint[] { 7, 8, 9 })));
    Same("nothing new", "", string.Join(",", seen.Fresh(new uint[] { 7, 8, 9 })));
    Same("two new", "10,11", string.Join(",", seen.Fresh(new uint[] { 9, 10, 11 })));
    Same("a gap", "15", string.Join(",", seen.Fresh(new uint[] { 15 })));
    Same("the room emptied and began again", "1,2", string.Join(",", seen.Fresh(new uint[] { 1, 2 })));
    seen.Forget();
    Same("a baseline again", "", string.Join(",", seen.Fresh(new uint[] { 3 })));
}
{
    var seen = new PrisonRules.Serials();
    Same("an empty first sight", "", string.Join(",", seen.Fresh(Array.Empty<uint>())));
    Same("then the first", "1", string.Join(",", seen.Fresh(new uint[] { 1 })));
    Same("told already", true, seen.Old(1, 1));
    Same("an emptied list", true, seen.Old(0, 0));
    Same("one more", false, seen.Old(2, 2));
    Same("the world began again", false, new PrisonRules.Serials().Old(0, 0));
}

// Before the block for two the pick waits at the top for the wedge.
{
    var swing = new PrisonRules.Swing(); var blow = PrisonRules.Blow.None; double t = 0;
    for (; t < 3; t += .02) { blow = swing.Step(true, t, true); if (blow != PrisonRules.Blow.None) break; }
    Same("it stays up as long as it waits", PrisonRules.Blow.None, blow); Same("all the way up", 1f, swing.Raised);
    Same("and falls when there is something to strike", PrisonRules.Blow.Full, swing.Step(true, t += .02));
    swing = new PrisonRules.Swing(); for (t = 0; t < 2; t += .02) swing.Step(true, t, true);
    Same("let go after a long wait it is a full blow", PrisonRules.Blow.Full, swing.Step(false, t));
}
// ---- the slate
{
    var pen = new ChalkRules.Pen(); pen.Begin(100, 100);
    for (int i = 1; i <= 200; i++) pen.Move(100 + i * 2.5f, 100 + i * .5f);
    pen.End();
    Same("a straight stroke keeps few points", true, pen.Points.Count <= 7);
    Same("and its end", "600,200", pen.Points[^1].ToString());
    pen.Begin(400, 250); var raw = new List<(float x, float y)>();
    for (int i = 0; i <= 300; i++) { float a = i * MathF.PI * 2 / 300; raw.Add((400 + 60 * MathF.Sin(a), 190 + 60 * MathF.Cos(a))); pen.Move(raw[^1].x, raw[^1].y); }
    pen.End();
    Same("a circle keeps enough", true, pen.Points.Count is > 14 and < 60);
    var round = new List<(float x, float y)>(); ChalkRules.Round(pen.Points, pen.Points.Count, null, round);
    float worst = 0; foreach (var r in raw) { float near = 99; for (int i = 1; i < round.Count; i++) near = MathF.Min(near, ChalkRules.Away(r.x, r.y, round[i - 1].x, round[i - 1].y, round[i].x, round[i].y)); worst = MathF.Max(worst, near); }
    Same("the line drawn is the line meant, to 3 mm", true, worst < 1.5f);
    pen.Begin(0, 0); pen.Move(850, 525); pen.End();
    Same("one jump of the eye right across fits the wire", true, pen.Points.Zip(pen.Points.Skip(1), (a, b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y))).Max() <= 127);
    var back = new ChalkRules.Known();
    var line = new byte[] { 0, 0, 7, 1, 2, (byte)pen.Points.Count }.Concat(ChalkRules.Bytes(pen.Points)).ToArray();
    Same("no answer of the slate's", false, back.Take("not_jailed"));
    Same("an answer", true, back.Take("slate:9:1:2900:1:3:12:" + Convert.ToBase64String(new byte[] { 0, 0, 1, 2, 3, 6, 64, 5 }) + "::" + Convert.ToBase64String(line)));
    Same("the same line", string.Join(" ", pen.Points), string.Join(" ", back.Lines[7].Points));
    Same("its look", (1, 2), (back.Lines[7].By, back.Lines[7].Colour));
    Same("counts", (9u, 2900, 1, 3u, 12u), (back.Count, back.Room, back.Mine, back.Stroke, back.Taken));
    Same("whose hand is at it", (258, 3, "100,5"), (back.Hands[0].Actor, back.Hands[0].Tool, back.Hands[0].At.ToString()));
    back.Take("slate:10:0:2900:1:3:12::" + Convert.ToBase64String(new byte[] { 0, 0, 7 }) + ":");
    Same("gone", (0, 1), (back.Lines.Count, back.Gone.Count));
    back.Take("slate:11:0:broken"); back.Take("slate:x:0:1:1:1:1:??::");
    Same("nonsense changes nothing", 10u, back.Count);
    var row = new List<ChalkRules.Spot> { new(0, 100), new(120, 100), new(240, 100), new(360, 100) };
    var left = ChalkRules.Wiped(row, new List<ChalkRules.Spot> { new(180, 20), new(180, 120), new(180, 180) });
    // The same numbers as in the server's test.
    Same("cut in two", "0,100 120,100 152,100|208,100 240,100 360,100", string.Join("|", left.Select(l => string.Join(" ", l))));
    Same("not touched", true, ChalkRules.Wiped(row, new List<ChalkRules.Spot> { new(180, 200) }) == null);
}
// The way under the hill, at the same moments as the world's own sums (Server/src/prison_ways_tests.rs).
{
    var (x, y, z) = PrisonRules.Under.Fall(.2f); Near("over the lip x", 2.7, x); Near("over the lip y", 1.093, y); Near("over the lip z", -2.95, z);
    (x, y, z) = PrisonRules.Under.Fall(.6f); Near("through the hopper y", .723, y); Near("through the hopper z", -3.622, z);
    (x, y, z) = PrisonRules.Under.Fall(3); Near("off on the truck", 4.373, x);
    Near("in the dark", 5.61, PrisonRules.Under.Far(5, 0)); Near("the fourth", 27.896, PrisonRules.Under.Far(7.5f, 3)); Near("the twelfth stands", 28.35, PrisonRules.Under.Far(12, 11));
    Same("not in it yet", true, PrisonRules.Under.Far(3.8f, 0) < 0);
}
// A nail: a hand that needs a quarter of a second gets it out quietly, one that only pulls never does.
for (int nail = 0; nail < 6; nail++)
{
    foreach (bool careful in new[] { true, false })
    {
        var n = new PrisonRules.Nail(); double t = 0; bool held = false, wants = false, cried = false; double wantedAt = 0;
        while (n.Out < 1 && !cried && t < 60)
        {
            float near = PrisonRules.Nail.Near(n.Pull, nail, n.Out); bool now = !careful || (held ? near < .3f : near < .05f);
            if (now != wants) { wants = now; wantedAt = t; }
            if (t - wantedAt >= .25) held = wants;
            cried = n.Step(held, 1 / 60f, nail, 0); t += 1 / 60.0;
        }
        Same((careful ? "a careful hand, nail " : "a rough hand, nail ") + nail, !careful, cried);
        if (careful) Same("in good time", true, t > 2 && t < 10);
    }
}
// The charms: one's own row comes to what the world makes of the same blows (Server/src/prison_charms_tests.rs has the same ones).
{
    var row = new CharmRules.Row(); double t = 0; var said = new List<int>();
    foreach (bool lit in new[] { false, true, true, true, false, true, false, true, true, false }) { row.Strike(true, lit, 0, t); said.Add(row.Count); t += 1; }
    Same("the fork forgives one miss in a row", "0 1 2 3 3 4 0 1 2 2", string.Join(" ", said));
    row = new CharmRules.Row(); row.Strike(false, true, 0, 0); Same("the first blow has nothing to go on from", 0, row.Count);
    row.Strike(false, true, 0, 1); row.Strike(false, true, 0, 2); Same("a row without a charm", 2, row.Count);
    row.Strike(false, false, 0, 3); Same("a miss without the fork", 0, row.Count);
    row.Strike(false, true, 0, 4); row.Strike(false, true, 0, 11); Same("too late", 0, row.Count);
    Same("a friend's glimmer", CharmRules.Blow.Carried, row.Strike(false, true, 4, 12)); Same("half the scale", 4, row.Count);
    Same("more than half already", CharmRules.Blow.Lit, row.Strike(false, true, 4, 13)); Same("goes on by one", 5, row.Count);
}
{
    var row = new CharmRules.Row();
    Same("without the spark there are no two", false, row.Sparks(false, true, false, 0) || row.Twins);
    row.Sparks(true, true, false, 0); Same("a clean blow lights two", true, row.Twins); Near("a whole breath", 1, row.Left(0)); Near("half of it", .5, row.Left(1.4));
    Same("one is not both", false, row.Sparks(true, false, true, 1)); Same("both", true, row.Sparks(true, true, true, 2)); Same("and gone", false, row.Twins);
    row.Sparks(true, true, true, 3); row.Sparks(true, false, true, 4); Same("out of breath", false, row.Sparks(true, false, true, 5.9)); Same("nothing is left of them", false, row.Twins);
    row.Sparks(true, true, false, 7); row.Sparks(true, false, false, 8); Same("a miss ends it", false, row.Twins);
}
foreach (double next in new[] { -1, 0, .02, .07, .149 }) { double ring = CharmRules.RingAfter(next, .15); Same("the ring comes about a second after the blow " + next, true, ring > .88 && ring < 1.04); Same("struck on it " + next, true, CharmRules.OnRing(Math.Max(ring, .9), ring) && CharmRules.OnRing(ring + .11, ring)); Same("a key only held is no answer " + next, false, CharmRules.OnRing(1.2, ring)); }
Same("a slow game gets half a frame back", true, CharmRules.OnRing(1.10, .947, .055)); Same("the same in a quick one", false, CharmRules.OnRing(1.10, .947, .010)); Same("and a held key still is none", false, CharmRules.OnRing(1.2, 1.03, .3));
Same("too early", false, CharmRules.OnRing(.85, .9)); Same("too late", false, CharmRules.OnRing(1.16, .95));
Near("the fox before the very place", 1, CharmRules.Warm(.4f)); Near("far away he feels nothing", 0, CharmRules.Warm(9)); Same("warmer the nearer", true, CharmRules.Warm(2) > CharmRules.Warm(4));

Console.WriteLine(failed == 0 ? "Prison rules: all as expected" : $"{failed} failed");
return failed == 0 ? 0 : 1;
