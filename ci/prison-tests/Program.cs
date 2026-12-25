using System;
using System.Collections.Generic;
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
        if (blow == PrisonRules.Blow.Full) { full++; if (since < .93) Same("full too soon", ">= .93", since.ToString("F3")); }
    }
    Same("many blows", true, blows > 300);
    Same("some of them full", true, full > 5);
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

Console.WriteLine(failed == 0 ? "Prison rules: all as expected" : $"{failed} failed");
return failed == 0 ? 0 : 1;
