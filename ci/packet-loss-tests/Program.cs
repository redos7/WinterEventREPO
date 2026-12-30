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

// The budget survives switching between Name, Master and Game servers.
static void Expect(HandshakeRetry window, HandshakeRetry.Stage stage, double now, bool retry = false, long bytes = 0)
{
    if (window.Due(stage, now, bytes) != retry)
        throw new InvalidOperationException($"Wrong retry decision at {stage} after {now}s");
}

foreach (var stage in Enum.GetValues<HandshakeRetry.Stage>())
{
    var window = new HandshakeRetry();
    Expect(window, stage, 0);
    double idle = stage == HandshakeRetry.Stage.Join ? 1.5 : .625;
    Expect(window, stage, idle - .01);
    Expect(window, stage, idle, stage != HandshakeRetry.Stage.None);
}
var repeated = new HandshakeRetry();
var phases = new[] { HandshakeRetry.Stage.Name, HandshakeRetry.Stage.Authentication,
    HandshakeRetry.Stage.Join, HandshakeRetry.Stage.FirstSnapshot };
double now = 0;
for (int i = 0; i < phases.Length; ++i)
{
    Expect(repeated, phases[i], now);
    now += phases[i] == HandshakeRetry.Stage.Join ? 1.5 : .625;
    Expect(repeated, phases[i], now - .01);
    Expect(repeated, phases[i], now, true);
}
Expect(repeated, HandshakeRetry.Stage.Game, now);
Expect(repeated, HandshakeRetry.Stage.Game, now + 30);
var progress = new HandshakeRetry();
Expect(progress, HandshakeRetry.Stage.Name, 0);
Expect(progress, HandshakeRetry.Stage.Master, 1.4);
Expect(progress, HandshakeRetry.Stage.Game, 2.7);
for (int i = 0; i <= 8; ++i)
    Expect(progress, HandshakeRetry.Stage.FirstSnapshot, 3 + i * .5, bytes: 2048L * i);
Expect(progress, HandshakeRetry.Stage.FirstSnapshot, 7.62, bytes: 4096L * 4);
Expect(progress, HandshakeRetry.Stage.FirstSnapshot, 7.625, true, 4096L * 4);
Expect(progress, HandshakeRetry.Stage.None, 14);
Expect(progress, HandshakeRetry.Stage.None, 100);
Console.WriteLine("Repeated cuts, stage changes, snapshot progress and retry ceiling passed.");

// Reproduce a lost init response with only transport pings coming back.
foreach (var stage in new[] { HandshakeRetry.Stage.Name, HandshakeRetry.Stage.Master,
    HandshakeRetry.Stage.Game, HandshakeRetry.Stage.Authentication, HandshakeRetry.Stage.MasterAuthentication, HandshakeRetry.Stage.GameAuthentication, HandshakeRetry.Stage.Lobby, HandshakeRetry.Stage.RoomRequest })
{
    var pings = new HandshakeRetry();
    for (int i = 0; i <= 6; ++i)
        Expect(pings, stage, .25 * i, i == 6, bytes: 28L * i);
}
foreach (var stage in new[] { HandshakeRetry.Stage.Join, HandshakeRetry.Stage.FirstSnapshot })
{
    var pings = new HandshakeRetry();
    int limit = stage == HandshakeRetry.Stage.Join ? 15 : 32;
    for (int i = 0; i <= limit; ++i)
        Expect(pings, stage, .25 * i, i == limit, bytes: 28L * i);
}
Console.WriteLine("Heartbeat traffic cannot mask a stalled connection.");

// The server drops a provisional player five seconds after admission if
// the join reply is lost and the client never gets to send its hello.
var stalledJoin = new HandshakeRetry();
Expect(stalledJoin, HandshakeRetry.Stage.Name, 0);
Expect(stalledJoin, HandshakeRetry.Stage.Name, 1.5, true);
Expect(stalledJoin, HandshakeRetry.Stage.Game, 2);
Expect(stalledJoin, HandshakeRetry.Stage.Game, 4, true);
for (int i = 0; i < 15; i++)
    Expect(stalledJoin, HandshakeRetry.Stage.Join, 6 + .25 * i, bytes: 52L * i);
Expect(stalledJoin, HandshakeRetry.Stage.Join, 9.75, true, 52L * 15);
Console.WriteLine("Lost join reply retried before server hello expiry passed.");

// A different connection phase has already made progress. It shouldn't
// inherit the cumulative delays of a previously unreachable socket.
var interrupted = new HandshakeRetry();
foreach (var stage in new[] { HandshakeRetry.Stage.Authentication, HandshakeRetry.Stage.Game, HandshakeRetry.Stage.FirstSnapshot })
{
    Expect(interrupted, stage, now);
    Expect(interrupted, stage, now + .75, true);
    now += 1;
}

// A black hole on the same hop backs off. Switching hops resets that delay.
var blackHole = new HandshakeRetry();
for (int i = 0; i < 4; i++)
{
    double start = i * 3;
    double idle = .625 + .375 * i;
    Expect(blackHole, HandshakeRetry.Stage.Master, start);
    Expect(blackHole, HandshakeRetry.Stage.Master, start + idle - .01);
    Expect(blackHole, HandshakeRetry.Stage.Master, start + idle, true);
}
Expect(blackHole, HandshakeRetry.Stage.Master, 20);
Expect(blackHole, HandshakeRetry.Stage.Master, 40);
var slower = new HandshakeRetry();
if (slower.Due(HandshakeRetry.Stage.Name, 0, 0, 375) ||
    slower.Due(HandshakeRetry.Stage.Name, 1.49, 0, 375) ||
    !slower.Due(HandshakeRetry.Stage.Name, 1.5, 0, 375))
    throw new InvalidOperationException("High-latency connection retried too soon");
Console.WriteLine("Repeated interruptions, per-stage backoff and slow-link timing passed.");

// Reproduce the two consecutive interruptions between approval and world
// state. Each room entry used a fresh transport and completed authentication.
var earlyWorld = new HandshakeRetry();
for (int i = 0; i < 2; ++i)
{
    double start = 3 * i;
    if (earlyWorld.Due(HandshakeRetry.Stage.FirstSnapshot, start, 1200, 42) ||
        earlyWorld.Due(HandshakeRetry.Stage.FirstSnapshot, start + .23, 1200, 42) ||
        !earlyWorld.Due(HandshakeRetry.Stage.FirstSnapshot, start + .25, 1200, 42))
        throw new InvalidOperationException("Silent approved entry kept waiting for the world");
}

var chunks = new HandshakeRetry();
if (chunks.Due(HandshakeRetry.Stage.FirstSnapshot, 0, 1200, 45) ||
    chunks.Due(HandshakeRetry.Stage.FirstSnapshot, .2, 4096, 45) ||
    chunks.Due(HandshakeRetry.Stage.FirstSnapshot, .75, 4096, 45) ||
    !chunks.Due(HandshakeRetry.Stage.FirstSnapshot, .83, 4096, 45))
    throw new InvalidOperationException("Partial snapshot needs retransmission time");
foreach (var stage in Enum.GetValues<HandshakeRetry.Stage>())
{
    bool known = stage is HandshakeRetry.Stage.RoomRequest or HandshakeRetry.Stage.Game or
        HandshakeRetry.Stage.GameAuthentication or HandshakeRetry.Stage.Join or HandshakeRetry.Stage.FirstSnapshot;
    if (HandshakeRetry.RetryMasterPort(stage, "venue", "venue:42851") != (known ? 42851 : 0))
        throw new InvalidOperationException($"Wrong discovery fallback for {stage}");
}
foreach (var invalid in new[] { null, "", "other:42851", "venue:65536", "venue:1:2", "venue:0", "venue:-1", "venue: 80" })
    if (HandshakeRetry.RetryMasterPort(HandshakeRetry.Stage.FirstSnapshot, "venue", invalid) != 0)
        throw new InvalidOperationException("Bad retry address accepted");
if (HandshakeRetry.ResendLimit(400, 0) != 45 || HandshakeRetry.ResendLimit(400, 42) != 52 ||
    HandshakeRetry.ResendLimit(400, 140) != 210 || HandshakeRetry.ResendLimit(400, 450) != 400 ||
    HandshakeRetry.ResendLimit(400, 40) != 50 || HandshakeRetry.ResendLimit(50, 55) != 50)
    throw new InvalidOperationException("Bad initial resend timing");
Console.WriteLine("Interrupted room entries, partial snapshots, route fallback and packet timing passed.");

// The final group lost the Master login reply after successfully reaching
// the endpoint, then lost a Game reply and the very first world update.
var lostReply = new HandshakeRetry();
var lossStages = new[] { HandshakeRetry.Stage.MasterAuthentication, HandshakeRetry.Stage.Game, HandshakeRetry.Stage.FirstSnapshot };
for (int i = 0; i < lossStages.Length; ++i)
{
    var stage = lossStages[i];
    if (lostReply.Due(stage, i, 0, 42) || lostReply.Due(stage, i + .19, 0, 42) ||
        !lostReply.Due(stage, i + .3125, 0, 42))
        throw new InvalidOperationException("Quick path stalled on an interrupted login");
}

var login = HandshakeRetry.Stage.MasterAuthentication;
if (HandshakeRetry.RetryMasterPort(login, "venue", "venue:42851", true) != 42851 ||
    HandshakeRetry.RetryMasterPort(login, "venue", "venue:42851", false) != 0 ||
    HandshakeRetry.RetryMasterPort(login, "venue", "other:42851", true) != 0 ||
    HandshakeRetry.RetryMasterPort(HandshakeRetry.Stage.Master, "venue", "venue:42851", true) != 42851 ||
    HandshakeRetry.RetryMasterPort(HandshakeRetry.Stage.Master, "venue", "venue:42851", false) != 0 ||
    HandshakeRetry.RetryMasterPort(HandshakeRetry.Stage.Master, "venue", "unrelated:42851", true) != 0 ||
    HandshakeRetry.RetryMasterPort(HandshakeRetry.Stage.Name, "venue", "venue:42851", true) != 0 ||
    HandshakeRetry.RetryMasterPort(HandshakeRetry.Stage.Authentication, "venue", "venue:42851", true) != 0)
    throw new InvalidOperationException("A missing transport or login reply must retry the discovered host only once");
var partial = new HandshakeRetry();
if (partial.Due(login, 0, 500, 42) || partial.Due(login, .20, 650, 42) ||
    partial.Due(login, .55, 650, 42) || !partial.Due(login, .60, 650, 42))
    throw new InvalidOperationException("Partial login reply lost retransmission grace");
Console.WriteLine("Interrupted login, single direct retry and rediscovery fallback passed.");

// A replacement socket can have no RTT yet, even though the same server
// just completed another hop. Preserve timing within this join only.
var knownServer = new HandshakeRetry();
if (knownServer.Due(HandshakeRetry.Stage.MasterAuthentication, 0, 220, 42) ||
    knownServer.Due(HandshakeRetry.Stage.Game, 1, 0) ||
    knownServer.Due(HandshakeRetry.Stage.Game, 1.18, 0) ||
    !knownServer.Due(HandshakeRetry.Stage.Game, 1.22, 0))
    throw new InvalidOperationException("Game socket lost the measured server timing");
if (knownServer.Due(HandshakeRetry.Stage.FirstSnapshot, 2, 1800) ||
    knownServer.Due(HandshakeRetry.Stage.FirstSnapshot, 2.21, 1800) ||
    !knownServer.Due(HandshakeRetry.Stage.FirstSnapshot, 2.26, 1800))
    throw new InvalidOperationException("Silent world socket lost the measured server timing");
if (knownServer.Due(HandshakeRetry.Stage.MasterAuthentication, 3, 300, 350) ||
    knownServer.Due(HandshakeRetry.Stage.MasterAuthentication, 4.38, 300, 350) ||
    !knownServer.Due(HandshakeRetry.Stage.MasterAuthentication, 4.41, 300, 350))
    throw new InvalidOperationException("A slow sample must supersede the previous fast route");

var freshVisit = new HandshakeRetry();
if (knownServer.RecentRoundTrip(4.42) != 350 || knownServer.RecentRoundTrip(6.01) != 0 ||
    freshVisit.RecentRoundTrip(0) != 0)
    throw new InvalidOperationException("A stale timing sample crossed a visit or expired too late");
Expect(freshVisit, HandshakeRetry.Stage.Game, 0);
Expect(freshVisit, HandshakeRetry.Stage.Game, .61);
Expect(freshVisit, HandshakeRetry.Stage.Game, .625, true);
var fragment = new HandshakeRetry();
if (fragment.Due(HandshakeRetry.Stage.GameAuthentication, 0, 200, 43) ||
    fragment.Due(HandshakeRetry.Stage.FirstSnapshot, 1, 1200) ||
    fragment.Due(HandshakeRetry.Stage.FirstSnapshot, 1.15, 1460) ||
    fragment.Due(HandshakeRetry.Stage.FirstSnapshot, 1.77, 1460) ||
    !fragment.Due(HandshakeRetry.Stage.FirstSnapshot, 1.78, 1460))
    throw new InvalidOperationException("A partial world must keep full retransmission grace");
Console.WriteLine("Fresh socket timing, visit isolation, slower samples and partial world recovery passed.");
Console.WriteLine("Lost transport reply after discovery and direct connection fallback passed.");

// Two interruptions before the first world, then a missing transport reply
// on the direct route. Authentication succeeded before both room attempts.
const string masterAddress = "venue:42851";
var twiceCut = new HandshakeRetry();
foreach (double start in new[] { 0.0, 1.0 })
{
    Expect(twiceCut, HandshakeRetry.Stage.FirstSnapshot, start);
    Expect(twiceCut, HandshakeRetry.Stage.FirstSnapshot, start + .625, true);
    if (twiceCut.NextMasterPort(HandshakeRetry.Stage.FirstSnapshot, "venue", masterAddress, false) != 42851)
        throw new InvalidOperationException("Previous signed visit lost its address");
}
Expect(twiceCut, HandshakeRetry.Stage.Master, 2);
Expect(twiceCut, HandshakeRetry.Stage.Master, 2.625, true);
if (twiceCut.NextMasterPort(HandshakeRetry.Stage.Master, "venue", masterAddress, false) != 42851)
    throw new InvalidOperationException("Lost opening repeated discovery on a working route");
Expect(twiceCut, HandshakeRetry.Stage.Master, 3);
Expect(twiceCut, HandshakeRetry.Stage.Master, 4, true);
if (twiceCut.NextMasterPort(HandshakeRetry.Stage.Master, "venue", masterAddress, false) != 0)
    throw new InvalidOperationException("Repeated silent direct attempt did not rediscover");
Expect(twiceCut, HandshakeRetry.Stage.Name, 5);
Expect(twiceCut, HandshakeRetry.Stage.Name, 20);
foreach (var altered in new[] { "venue:42850", "other:42851", null })
{
    var redirected = new HandshakeRetry();
    redirected.NextMasterPort(HandshakeRetry.Stage.Join, "venue", masterAddress, true);
    if (redirected.NextMasterPort(HandshakeRetry.Stage.Master, "venue", altered, false) != 0)
        throw new InvalidOperationException("Changed route reused a prior success");
}
var fallback = new HandshakeRetry();
fallback.NextMasterPort(HandshakeRetry.Stage.Game, "venue", masterAddress, false);
if (fallback.NextMasterPort(login, "venue", masterAddress, false) != 0 ||
    fallback.NextMasterPort(HandshakeRetry.Stage.Master, "venue", masterAddress, false) != 0)
    throw new InvalidOperationException("Direct login stall failed to invalidate the route");
var responsive = new HandshakeRetry();
responsive.NextMasterPort(HandshakeRetry.Stage.Join, "venue", masterAddress, false);
Expect(responsive, HandshakeRetry.Stage.Master, 0);
Expect(responsive, HandshakeRetry.Stage.Master, .25, false, 32);
Expect(responsive, HandshakeRetry.Stage.Master, .875, true, 32);
if (responsive.NextMasterPort(HandshakeRetry.Stage.Master, "venue", masterAddress, false) != 0)
    throw new InvalidOperationException("Partial opening misclassified as silence");
Console.WriteLine("Double interruption, single proven address retry and shared retry ceiling passed.");

// A small control message queued with the join reply is not an incoming
// world fragment. Full-size fragments still have their normal grace.
var tail = new HandshakeRetry();
if (tail.Due(HandshakeRetry.Stage.FirstSnapshot, 0, 1000, 42) ||
    tail.Due(HandshakeRetry.Stage.FirstSnapshot, .02, 1032, 42) ||
    tail.Due(HandshakeRetry.Stage.FirstSnapshot, .25, 1032, 42) ||
    !tail.Due(HandshakeRetry.Stage.FirstSnapshot, .28, 1032, 42))
    throw new InvalidOperationException("Trailing control bytes postponed a silent room");
var buffered = new HandshakeRetry();
if (buffered.Due(HandshakeRetry.Stage.FirstSnapshot, 0, 1000, 42) ||
    buffered.Due(HandshakeRetry.Stage.FirstSnapshot, .02, 1032, 42) ||
    buffered.Due(HandshakeRetry.Stage.FirstSnapshot, .03, 2228, 42) ||
    buffered.Due(HandshakeRetry.Stage.FirstSnapshot, .645, 2228, 42) ||
    !buffered.Due(HandshakeRetry.Stage.FirstSnapshot, .66, 2228, 42))
    throw new InvalidOperationException("Trailing control bytes shortened fragment grace");
Console.WriteLine("Queued control message and first world fragment timing passed.");

byte[] publicPart = new byte[256], signature = new byte[256];
for (int i = 0; i < 256; ++i) { publicPart[i] = (byte)i; signature[i] = (byte)(255-i); }
var reply = new WardrobeReply(publicPart, signature);
var compact = reply.Compact();
if (compact.Length != 684 || reply.Key.Length != 512 || reply.Proof.Length != 512 ||
    Convert.ToHexString(Convert.FromBase64String(compact)).ToLowerInvariant() != reply.Key + reply.Proof ||
    reply.Key != Convert.ToHexString(publicPart).ToLowerInvariant() ||
    reply.Proof != Convert.ToHexString(signature).ToLowerInvariant())
    throw new InvalidOperationException("Compact reply changed the wardrobe fields");
Console.WriteLine("Compact wardrobe and legacy reply byte equality passed.");

// A delayed ACK can be the last timing sample before the next socket.
// Probe using the recent route, while retaining the full slow-link timeout.
var timing = new HandshakeRetry();
timing.Due(HandshakeRetry.Stage.Master, 0, 20, 40);
timing.Due(HandshakeRetry.Stage.MasterAuthentication, .06, 120, 44);
timing.Due(HandshakeRetry.Stage.RoomRequest, .26, 240, 190);
if (timing.RecentRoundTrip(.27) != 190 || timing.ProbeInterval(400, .27) != 55 ||
    timing.ProbeInterval(400, 1.10) != 285 || timing.Due(HandshakeRetry.Stage.RoomRequest, .98, 240, 190))
    throw new InvalidOperationException("Isolated slow ACK delayed opening probe or reduced slow route grace");
timing.Due(HandshakeRetry.Stage.Game, .99, 60, 180);
if (timing.ProbeInterval(400, 1) != 270 || timing.ProbeInterval(400, 4.01) != 45)
    throw new InvalidOperationException("Sustained slower connection must restore normal resend allowance");
var approved = new HandshakeRetry();
approved.Due(HandshakeRetry.Stage.GameAuthentication, 0, 100, 41);
approved.Due(HandshakeRetry.Stage.Join, .05, 200, 42);
approved.Due(HandshakeRetry.Stage.FirstSnapshot, .16, 700, 43);
if (approved.Due(HandshakeRetry.Stage.FirstSnapshot, .33, 700, 43) ||
    !approved.Due(HandshakeRetry.Stage.FirstSnapshot, .35, 700, 43))
    throw new InvalidOperationException("Silent room after measured Game login delayed retry");
var slowerEntry = new HandshakeRetry();
slowerEntry.Due(HandshakeRetry.Stage.GameAuthentication, 0, 100, 41);
slowerEntry.Due(HandshakeRetry.Stage.Join, .05, 200, 42);
slowerEntry.Due(HandshakeRetry.Stage.FirstSnapshot, .16, 700, 170);
if (slowerEntry.Due(HandshakeRetry.Stage.FirstSnapshot, .81, 700, 170) ||
    !slowerEntry.Due(HandshakeRetry.Stage.FirstSnapshot, .86, 700, 170))
    throw new InvalidOperationException("Slower approval lost its full wait");
Console.WriteLine("Isolated ACK delay, sustained slower route and measured room retry passed.");
