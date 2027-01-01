using System;
using StarlightCabaret;
using UnityEngine;

// What is in a glass of the bar and how it runs out (Mod/GlassFill.cs, DrinkPour.OfGlass; the world: Server/src/glass_vessels.rs, pour.rs). Needs the game's UnityEngine.CoreModule.dll.
// dotnet run --project ci/glass-tests
int bad = 0; void Check(bool ok, string what) { if (!ok) bad++; Console.WriteLine((ok ? "PASS " : "FAIL ") + what); }
const float Dt = 1 / 60f, Deg = (float)(Math.PI / 180);

for (int k = 0; k < 12; k++)
{
    var p = DrinkPour.OfGlass(k); var g = GlassShape.All[k]; float first = 0; while (first < 180 && p.Flow(1, first * Deg) <= 0) first += .25f; var (half, radius) = g.Body(GlassShape.Drawn);
    // The surface as drawn (LevelAt) goes by the smooth wall, the rule by the straight lines between its points: up to 7 % apart (the tiki). Both sides count in parts of a
    // full glass, so nothing drifts by it; only what goes over into another vessel is so much more or less.
    double drawn = 0; for (int i = 0; i < 2000; i++) { float y = g.Bottom + (i + .5f) / 2000 * (g.Level - g.Bottom), f = (y - g.Bottom) / (g.Top - g.Bottom) * 32; int j = Math.Min((int)f, 31); double r = g.Inner[j] + (g.Inner[j + 1] - g.Inner[j]) * (f - j); drawn += Math.PI * r * r * (g.Level - g.Bottom) / 2000; } drawn *= Math.Pow(GlassShape.Drawn, 3);
    Check(p.Holds(0) > 1 && p.Flow(1, 0) == 0 && first > 5 && Math.Abs(drawn / p.Full - 1) < .08, $"{g.Name}: {p.Full * 1e6:0} ml ({drawn * 1e6:0} as drawn), runs from {first:0.0} degrees, keeps {p.Holds(40 * Deg):0.00} at 40, {p.Holds(70 * Deg):0.00} at 70; {half * 2000:0} x {radius * 2000:0} mm");
    var f0 = new GlassFill(); float ran = 0, t = 10; for (int i = 0; i < 600; i++) { t += Dt; ran += f0.Step(Dt, t, p.Runs(f0.Now, 60 * Deg, Dt)); f0.Told(1 - ran, t, 0); }
    Check(Math.Abs(f0.Now + ran - 1) < 1e-3 && f0.Now <= p.Holds(60 * Deg) + .1f, $"{g.Name}: tilted to 60 degrees {ran:0.00} runs out and {f0.Now:0.00} stays");
}

// The world's word comes 100 ms late, in steps of 40 ms, about the same pouring: nothing is poured twice, nothing jumps back.
{
    var f = new GlassFill(); var p = DrinkPour.OfGlass(0); float t = 5, world = 1, most = 0; var late = new System.Collections.Generic.Queue<(float at, float amount)>(); bool up = false; float was = 1;
    for (int i = 0; i < 480; i++)
    {
        t += Dt; float lean = i < 90 ? 55 * Deg : 0; world -= p.Runs(world, lean, Dt); if (i % 3 == 0) late.Enqueue((t + .1f, (float)Math.Round(world, 3)));
        while (late.Count > 0 && late.Peek().at <= t) f.Told(late.Dequeue().amount, t, .1f); f.Step(Dt, t, p.Runs(f.Now, lean, Dt)); most = Math.Max(most, Math.Abs(f.Now - world)); up |= f.Now > was + .004f; was = f.Now;
    }
    Check(most < .05f && !up && Math.Abs(f.Now - world) < .01f && !f.Sipped, $"poured with the world a tenth of a second behind: never more than {most:0.000} apart, {f.Now:0.000} and {world:0.000} in the end, no gulp heard");
}
// My own gulp: down at once, and the world's word about it changes nothing. A refused one comes back.
{
    var f = new GlassFill(); f.Swallow(1 / 6f); float t = 3; for (int i = 0; i < 12; i++) f.Step(Dt, t += Dt, 0); float soon = f.Now; f.Told(.833f, t, .1f); for (int i = 0; i < 60; i++) f.Step(Dt, t += Dt, 0);
    Check(soon < .92f && Math.Abs(f.Now - .833f) < .004f, $"a gulp of one's own: {soon:0.00} after a fifth of a second, {f.Now:0.000} once the world has said so");
    f = new GlassFill(); f.Swallow(1 / 6f); t = 3; for (int i = 0; i < 180; i++) f.Step(Dt, t += Dt, 0); Check(Math.Abs(f.Now - 1) < .01f, $"a gulp the world would not have comes back: {f.Now:0.00}");
}
// Somebody else's gulp is heard once; what is poured in stays; the last of it is gone, not a film for ever.
{
    var f = new GlassFill(); float t = 4; f.Told(.833f, t, .05f); Check(f.Sipped, "somebody else's gulp is heard"); f.Sipped = false; for (int i = 0; i < 60; i++) f.Step(Dt, t += Dt, 0); f.Told(.833f, t, .05f); Check(!f.Sipped, "and once only");
    f.TakeIn(.2f); for (int i = 0; i < 6; i++) f.Step(Dt, t += Dt, 0); f.Told(1.033f, t, .05f); for (int i = 0; i < 90; i++) f.Step(Dt, t += Dt, 0); Check(Math.Abs(f.Now - 1.033f) < .01f, $"what was poured in is in it once: {f.Now:0.000}");
    // The world had it in before it was drawn here: for a moment it is counted twice, and is right again when it has been quiet for two seconds.
    f.TakeIn(.1f); f.Told(1.133f, t, .1f); for (int i = 0; i < 30; i++) f.Step(Dt, t += Dt, 0); float twice = f.Now; for (int i = 0; i < 180; i++) f.Step(Dt, t += Dt, 0); Check(Math.Abs(f.Now - 1.133f) < .01f, $"told before it was drawn, it is mended by itself: {twice:0.000}, then {f.Now:0.000}");
    f.Told(0, t, .05f); for (int i = 0; i < 120; i++) f.Step(Dt, t += Dt, 0); Check(f.Now == 0, "an empty glass is empty");
    f.Set(.5f); Check(f.Now == .5f && !f.Sipped, "another glass begins as the world has it");
}
// The prop stream's numbers past 255: the bytes that the adapter's own test asserts (ServerHost/adapter/tests/props_test.cpp).
foreach (var (index, flags, a, b) in new[] { (254, 3, 0xfe, 0x03), (255, 9, 0xff, 0x09), (256, 9, 0x00, 0x19), (303, 2, 0x2f, 0x12) })
    Check(PropFrame.Index((byte)a, (byte)b) == index && PropFrame.Asleep((byte)b) == ((flags & 1) != 0) && PropFrame.Holders((byte)b) == flags >> 1, $"prop {index} with flags {flags} is read out of {a:x2} {b:x2}");
Check(PropFrame.Props(0xff, 0x28) == 255 && PropFrame.Entries(0x28) == 40 && PropFrame.Props(0x2f, 0x68) == 303 && PropFrame.Entries(0x68) == 40, "255 and 303 props, forty of them in the frame");
// A glass out of the bag, about to be set down: over the wood and nearer to its holder than the 70 cm within which it touches nothing loose in the world (drinks.rs CUP_CLOSE), whoever looks at
// whichever place of the counter's straight part (Server/data/bar.json); and this side of the row, for all but who leans on the wood: he has the row itself nearer than that.
{
    const float Wood = 1.04f, Row = 1.32f, Tall = .1407f; float widest = 0; for (int k = 0; k < 12; k++) widest = Math.Max(widest, GlassShape.All[k].Body(GlassShape.Drawn).radius);
    foreach (var (who, z, high) in new[] { ("a bartender", 2.4f, 1.52f), ("a bartender close to it", 2.1f, 1.5f), ("a guest", .45f, 1.55f), ("a guest close to it", .7f, 1.52f) })
    {
        float nearest = 9, before = 9, foot = 9, far = 0;
        for (float x = 10.6f; x < 13.4f; x += .13f) for (int k = 0; k < 18; k++)
        {
            var eye = new Vector3(x, high, z); var at = new Vector3(10.12f + k * .2544f, Wood, Row); var way = at - eye; float length = (float)Math.Sqrt(way.x * way.x + way.y * way.y + way.z * way.z); if (length > 2.4f) continue;
            var pull = eye + way * (Math.Min(1.1f, length) / length); var held = GlassHold.Clear(eye, pull, Wood, Tall, 1);
            nearest = Math.Min(nearest, Math.Abs(held.z - Row)); before = Math.Min(before, Math.Abs(pull.z - Row)); foot = Math.Min(foot, held.y - Tall - Wood); far = Math.Max(far, (float)Math.Sqrt(Math.Pow(held.x - x, 2) + Math.Pow(held.z - z, 2)));
        }
        Check((nearest > widest * 2 || who == "a guest close to it") && foot > .02f && far < .6f, $"{who}: {nearest * 100:0} cm from the row's line at the nearest (two glasses side by side need {widest * 200:0}; the grabber alone has it at {before * 100:0}), its foot {foot * 100:0} cm over the wood, {far * 100:0} cm from the eyes");
    }
    var e = new Vector3(0, 1.5f, 0); var p = new Vector3(0, 1.2f, 1.1f); var half = GlassHold.Clear(e, p, 1, .1f, .5f); var close = new Vector3(.2f, 1.3f, .3f);
    Check(GlassHold.Clear(e, p, 1, .1f, 0).Equals(p) && half.z < p.z && half.z > GlassHold.Near && GlassHold.Clear(e, close, 1, .1f, 1).Equals(close), "not asked for it stays with the grabber, half way it is half way, and what is near already stays there");
}
Console.WriteLine(bad == 0 ? "all well" : bad + " FAILED"); return bad == 0 ? 0 : 1;
