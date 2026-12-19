using InvalidDataException = System.IO.InvalidDataException;
// Private SpillLab fixture. Run from the fresh A/B test directory after both game clients report READY.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExitGames.Client.Photon;
using Photon.Realtime;

int count = 18;
if (args.Length > 1 || (args.Length == 1 && !int.TryParse(args[0], out count)) || count is < 1 or > 58)
{
    Console.Error.WriteLine("Usage: Crowd [extra-players 1..58]");
    return 2;
}
if (File.Exists("crowd-ready") || File.Exists("crowd-stop") || File.Exists("crowd.json"))
{
    Console.Error.WriteLine("Use a fresh test directory.");
    return 2;
}

var timer = Stopwatch.StartNew();
var peers = new List<Guest>();
long readyMs = -1;
string error = null;
try
{
    var room = new int[2];
    ulong epoch = 0;
    for (int i = 0; i < 2; i++)
    {
        var log = File.ReadAllText((i == 0 ? "A" : "B") + "/events.txt");
        var ready = Regex.Match(log, @" READY [^\r\n]*?actor=(\d+) [^\r\n]*?epoch=(\d+)");
        if (!ready.Success || log.Contains(" ERROR ")) throw new InvalidDataException("Await A and B READY.");
        room[i] = int.Parse(ready.Groups[1].Value);
        ulong id = ulong.Parse(ready.Groups[2].Value);
        if (i != 0 && (epoch != id || room[0] == room[1])) throw new InvalidDataException("Wrong A/B room.");
        epoch = id;
    }
    string appId = null;
    foreach (var line in File.ReadLines("server/adapter.log"))
    {
        var match = Regex.Match(line, @"Client is using app ([a-fA-F0-9-]{36}) \(version " + Regex.Escape(Guest.Version) + @"\)");
        if (match.Success && Guid.TryParseExact(match.Groups[1].Value, "D", out _))
        {
            appId = match.Groups[1].Value;
            break;
        }
    }
    if (appId == null) throw new InvalidDataException("No matching A/B Photon application.");
    long nextJoin = 0;
    while (true)
    {
        long now = timer.ElapsedMilliseconds;
        if (now >= 90000) throw new InvalidDataException("90 s test limit.");
        if (peers.Count < count && now >= nextJoin)
        {
            var guest = new Guest(epoch, room, count + 2);
            peers.Add(guest);
            guest.Connect(appId, peers.Count);
            nextJoin = timer.ElapsedMilliseconds + 150;
        }
        foreach (var guest in peers) guest.Pump(timer.ElapsedMilliseconds);
        if (readyMs < 0 && peers.Count == count && peers.All(p => p.Ready))
        {
            if (peers.Select(p => p.Actor).Distinct().Count() != count)
                throw new InvalidDataException("Duplicate guest actor.");
            readyMs = timer.ElapsedMilliseconds;
            File.WriteAllText("crowd-ready", $"{count}\n");
            Console.WriteLine($"Ready with {count} extra Photon actors after {readyMs} ms");
        }
        if (File.Exists("crowd-stop"))
        {
            if (readyMs < 0 || !peers.All(p => p.Complete))
                throw new InvalidDataException("Stopped without six confirmed spills per extra player.");
            if (peers.Any(p => !p.Spills.SequenceEqual(peers[0].Spills)))
                throw new InvalidDataException("Peers disagree on confirmed spills.");
            break;
        }
        Thread.Sleep(1);
    }
}
catch (Exception e)
{
    error = e is InvalidDataException ? e.Message : e.GetType().Name;
    Console.Error.WriteLine(error);
}
finally
{
    var results = new { passed = error == null, error, requested = count, readyMs,
        elapsedMs = timer.ElapsedMilliseconds, peers = peers.Select(p => p.Metrics()).ToArray() };
    foreach (var peer in peers) peer.Client.Disconnect();
    File.WriteAllText("crowd.json", JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }) + "\n");
}
return error == null ? 0 : 1;

sealed class Guest(ulong epoch, int[] participants, int expected)
{
    public const string Version = "v0.5.4.net3.native1";
    const string Room = "SpillLab";
    public readonly LoadBalancingClient Client = new(ConnectionProtocol.Udp)
    {
        SerializationProtocol = SerializationProtocol.GpBinaryV18,
        AuthValues = new AuthenticationValues(Guid.NewGuid().ToString("N"))
    };
    readonly RaiseEventOptions all = new() { Receivers = ReceiverGroup.All };
    readonly int[] counters = new int[6];
    public readonly List<(int Cup, int Counter, ulong Tick)> Spills = new();
    int full, motion, patches, props, population, inputs;
    long nextInput, lastInput, maxGap;
    ulong lastMotion;
    bool joining, hello;
    string fault;
    public int Actor { get; private set; }
    public bool Ready => full > 0 && motion > 0 && inputs > 0 && population == expected;
    public bool Complete => Ready && counters.All(n => n == 1) && Spills.Count == 6;

    public void Connect(string appId, int n)
    {
        Client.NickName = $"Crowd{n:D2}";
        Client.AddressRewriter = (_, kind) => kind switch
        {
            ServerConnection.NameServer => "127.0.0.1:38930",
            ServerConnection.MasterServer => "127.0.0.1:38931",
            ServerConnection.GameServer => "127.0.0.1:38932",
            _ => throw new InvalidDataException("Unexpected server connection.")
        };
        Client.OpResponseReceived += r => { if (r.ReturnCode != 0) fault = $"Operation {r.OperationCode} failed ({r.ReturnCode})."; };
        Client.EventReceived += e =>
        {
            if (e.Sender != 0 || fault != null) return;
            try { Receive(e); }
            catch (Exception ex) { fault = ex is InvalidDataException ? ex.Message : $"Invalid event {e.Code}."; }
        };
        if (!Client.ConnectUsingSettings(new AppSettings {
            Server="127.0.0.1", Port=38930, UseNameServer=true, FixedRegion="europe",
            AppIdRealtime=appId, AppVersion=Version, Protocol=ConnectionProtocol.Udp,
            AuthMode=AuthModeOption.Auth, EnableProtocolFallback=false }))
            throw new InvalidDataException("Could not queue local connection.");
    }

    void Send(string body, bool reliable)
    {
        if (!Client.OpRaiseEvent(180, body, all, reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable))
            throw new InvalidDataException($"Actor {Actor} send failed.");
    }

    public void Pump(long now)
    {
        Client.Service();
        if (fault != null) throw new InvalidDataException($"Actor {Actor} {fault}");
        if (Client.State == ClientState.Disconnected || (hello && !Client.InRoom))
            throw new InvalidDataException($"Actor {Actor} disconnected ({Client.DisconnectedCause}).");
        if (!joining && Client.State == ClientState.ConnectedToMasterServer)
        {
            joining = true;
            if (!Client.OpJoinRoom(new EnterRoomParams { RoomName = Room }))
                throw new InvalidDataException("Could not queue SpillLab join.");
        }
        if (!hello && Client.InRoom)
        {
            Actor = Client.LocalPlayer.ActorNumber;
            var p = Client.CurrentRoom.CustomProperties;
            if (Actor <= 0 || participants.Contains(Actor) || Client.CurrentRoom.Name != Room ||
                !Equals(p["native_protocol"],1) || !Equals(p["native_motor"],3) || !Equals(p["native_tick_hz"],50) ||
                !Equals(p["native_patch"],true) || !Equals(p["native_motion"],3) || p["native_map_sha256"] is not string map)
                throw new InvalidDataException("Room profile mismatch.");
            Send(JsonSerializer.Serialize(new { op="hello", protocol=1, map_sha256=map, motor=3,
                motion_ack=true, camera_pose=true, props=true, motion=3, patch=true }), true);
            hello = true;
        }
        if (full > 0 && now >= nextInput)
        {
            if (inputs > 0) maxGap = Math.Max(maxGap, now - lastInput);
            lastInput = now;
            nextInput = inputs == 0 ? now + 20 : Math.Max(now + 10, nextInput + 20);
            Send("{\"op\":\"input\",\"input\":{\"seq\":" + (++inputs) + ",\"direction\":[0,0],\"yaw\":0,\"pitch\":0}}", false);
        }
    }

    void Receive(EventData e)
    {
        if (e.Code == 181) throw new InvalidDataException("Native server refusal.");
        if (e.Code == 188) { props++; return; }
        if (e.Code is not (185 or 189 or 190)) return;
        var data = (byte[])e.CustomData;
        if (e.Code == 185)
        {
            if (data.Length < 37 || BitConverter.ToUInt32(data,0) != 0x3330434e ||
                BitConverter.ToUInt64(data,4) != epoch || data.Length != 37 + 15 * data[36])
                throw new InvalidDataException("Bad motion frame.");
            if (full == 0) return;
            ulong tick = BitConverter.ToUInt64(data,12);
            if (tick <= lastMotion) return;
            lastMotion = tick;
            population = data[36];
            bool own = false, a = false, b = false;
            for (int i = 37; i < data.Length; i += 15)
            {
                int id = BitConverter.ToUInt16(data,i);
                own |= id == Actor;
                a |= id == participants[0];
                b |= id == participants[1];
            }
            if (!own || !a || !b || population > expected)
                throw new InvalidDataException("Unexpected room membership.");
            motion++;
            return;
        }
        using var doc = JsonDocument.Parse(data);
        var packet = doc.RootElement;
        if (packet.GetProperty("epoch").GetUInt64() != epoch) throw new InvalidDataException("Wrong world.");
        var tickId = packet.GetProperty("tick").GetUInt64();
        JsonElement drinks;
        bool baseline = full == 0;
        if (e.Code == 190)
        {
            if (packet.GetProperty("room").GetString() != Room ||
                !packet.GetProperty("players").EnumerateArray().Any(p => p.GetProperty("actor").GetInt32() == Actor))
                throw new InvalidDataException("Wrong full snapshot.");
            drinks = packet.GetProperty("drinks");
            full++;
        }
        else
        {
            patches++;
            if (baseline || !packet.TryGetProperty("set", out var set) || !set.TryGetProperty("drinks", out drinks)) return;
        }
        for (int i = 0; i < counters.Length; i++)
        {
            int n = drinks[i].GetProperty("spilt").GetInt32();
            if (n == counters[i]) continue;
            if (baseline || n != counters[i] + 1 || n != 1 || drinks[i].GetProperty("sips").GetInt32() != 0)
                throw new InvalidDataException("Unexpected spill counter.");
            counters[i] = n;
            Spills.Add((i, n, tickId));
        }
    }

    public object Metrics() => new {
        actor = Actor, ready = Ready, complete = Complete, full, motion, patches, props, inputs,
        maxInputGapMs = maxGap, population, lastMotion, rttMs = Client.LoadBalancingPeer.RoundTripTime,
        state = Client.State.ToString(), spills = Spills.Select(s => new { s.Cup, s.Counter, s.Tick }).ToArray()
    };
}
