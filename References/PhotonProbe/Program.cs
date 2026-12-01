using System.Diagnostics;
using ExitGames.Client.Photon;
using Photon.Realtime;
using Properties = ExitGames.Client.Photon.Hashtable;

bool gameFlow = args.Length == 3 && args[2] == "--game-flow";
bool viaNameServer = gameFlow || (args.Length == 3 && args[2] == "--nameserver");
if ((args.Length != 2 && !viaNameServer) || !byte.TryParse(args[1], out byte capacity) || capacity < 3)
{
    Console.Error.WriteLine("Usage: PhotonProbe <private test host:port> <capacity 3–255> [--nameserver|--game-flow]");
    return 2;
}

var clients = new List<LoadBalancingClient>();
var roomName = "winter-probe-" + Guid.NewGuid().ToString("N");
const string gift = "winter.gift";
const byte cachedEvent = 70;
const byte masterEvent = 71;
const byte targetedEvent = 72;

try
{
    if (gameFlow)
    {
        GameFlow.Run(Connect, Wait, PumpFor, roomName, capacity);
        return 0;
    }

    var host = Connect();
    Require(host.OpCreateRoom(new EnterRoomParams
    {
        RoomName = roomName,
        RoomOptions = new RoomOptions
        {
            MaxPlayers = capacity,
            IsVisible = false,
            CleanupCacheOnLeave = true,
            CustomRoomProperties = new Properties { { gift, 0 } }
        }
    }), "queue room creation");
    Wait(() => host.InRoom, "create room");

    var firstGuest = Connect();
    Join(firstGuest);
    int hostActor = host.LocalPlayer.ActorNumber;
    int guestActor = firstGuest.LocalPlayer.ActorNumber;
    Require(host.OpSetCustomPropertiesOfRoom(
        new Properties { { gift, 1 } }, new Properties { { gift, 0 } }), "queue room CAS");
    Wait(() => Equals(firstGuest.CurrentRoom.CustomProperties[gift], 1), "replicate room CAS");

    bool rejectedStaleWrite = false;
    firstGuest.OpResponseReceived += response =>
    {
        if (response.OperationCode == OperationCode.SetProperties && response.ReturnCode != 0)
            rejectedStaleWrite = true;
    };
    Require(firstGuest.OpSetCustomPropertiesOfRoom(
        new Properties { { gift, 2 } }, new Properties { { gift, 0 } }), "queue stale CAS");
    Wait(() => rejectedStaleWrite, "reject stale CAS");
    Require(Equals(host.CurrentRoom.CustomProperties[gift], 1), "preserve room state after stale CAS");

    int mastersReached = 0;
    host.EventReceived += evt => { if (evt.Code == masterEvent) mastersReached++; };
    firstGuest.EventReceived += evt => { if (evt.Code == masterEvent) mastersReached += 100; };
    Send(firstGuest, masterEvent, new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient });
    Wait(() => mastersReached != 0, "receive master-targeted event");
    Require(mastersReached == 1, "route only to the master");

    int targetedReached = 0;
    firstGuest.EventReceived += evt => { if (evt.Code == targetedEvent) targetedReached++; };
    host.EventReceived += evt => { if (evt.Code == targetedEvent) targetedReached += 100; };
    Send(host, targetedEvent, new RaiseEventOptions { TargetActors = new[] { guestActor } });
    Wait(() => targetedReached != 0, "receive actor-targeted event");
    Require(targetedReached == 1, "route only to the target actor");

    bool cacheAccepted = false;
    firstGuest.EventReceived += evt => { if (evt.Code == cachedEvent) cacheAccepted = true; };
    Send(host, cachedEvent, new RaiseEventOptions { CachingOption = EventCaching.AddToRoomCache });
    Wait(() => cacheAccepted, "deliver live cached event");

    bool replayed = false;
    var late = Connect();
    late.EventReceived += evt =>
    {
        if (evt.Code == cachedEvent && evt.Sender == hostActor) replayed = true;
    };
    Join(late);
    Wait(() => replayed && Equals(late.CurrentRoom.CustomProperties[gift], 1), "replay event and gift state to late joiner");

    while (clients.Count < capacity)
        Join(Connect());
    Wait(() => host.CurrentRoom.PlayerCount == capacity, "fill room");
    var overflow = Connect();
    bool roomFull = false;
    overflow.OpResponseReceived += response => { if (response.ReturnCode == ErrorCode.GameFull) roomFull = true; };
    Require(overflow.OpJoinRoom(new EnterRoomParams { RoomName = roomName }), "queue overflow join");
    Wait(() => roomFull, "reject overflow with GameFull");

    Require(host.OpLeaveRoom(false), "queue host leave");
    Wait(() => firstGuest.CurrentRoom.MasterClientId == guestActor, "elect remaining actor");
    bool replayAfterLeave = false;
    overflow.EventReceived += evt => { if (evt.Code == cachedEvent) replayAfterLeave = true; };
    Wait(() => overflow.State == ClientState.ConnectedToMasterServer, "return overflow client to master");
    Join(overflow);
    PumpFor(TimeSpan.FromSeconds(1));
    Require(!replayAfterLeave, "clean departed actor's cached event");
    Console.WriteLine($"PASS {capacity} ({(viaNameServer ? "NameServer → Master → Game" : "Master → Game")}): UDP room capacity, overflow, room CAS, targeted events, late-join cache and state, master election, actor cache cleanup");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
finally
{
    foreach (var client in clients)
        client.Disconnect();
}

LoadBalancingClient Connect(ClientAppType clientType = ClientAppType.Realtime, string userId = null)
{
    bool voice = clientType == ClientAppType.Voice;
    var client = new LoadBalancingClient(args[0], "winter-event-probe", "1", ConnectionProtocol.Udp)
    {
        SerializationProtocol = SerializationProtocol.GpBinaryV18,
        ClientType = clientType,
        AuthValues = new AuthenticationValues(userId ?? Guid.NewGuid().ToString("N"))
    };
    clients.Add(client);
    if (viaNameServer)
    {
        var endpoint = System.Net.IPEndPoint.Parse(args[0]);
        Require(client.ConnectUsingSettings(new AppSettings
        {
            AppIdRealtime = "winter-event-probe",
            AppIdVoice = "winter-event-voice-probe",
            AppVersion = "1",
            UseNameServer = true,
            Server = endpoint.Address.ToString(),
            Port = endpoint.Port,
            FixedRegion = "europe",
            Protocol = ConnectionProtocol.Udp,
            EnableProtocolFallback = false
        }), "queue UDP NameServer connection");
    }
    else
    {
        Require(client.ConnectToMasterServer(), "queue UDP MasterServer connection");
    }
    Wait(() => client.State == ClientState.ConnectedToMasterServer, "authenticate with master");
    return client;
}

void Join(LoadBalancingClient client)
{
    Require(client.OpJoinRoom(new EnterRoomParams { RoomName = roomName }), "queue room join");
    Wait(() => client.InRoom, "join room");
}

static void Send(LoadBalancingClient client, byte code, RaiseEventOptions options)
{
    Require(client.OpRaiseEvent(code, "winter-event-probe", options, SendOptions.SendReliable), $"queue event {code}");
}

void Pump()
{
    foreach (var client in clients)
        client.Service();
    Thread.Sleep(5);
}

void Wait(Func<bool> ready, string step)
{
    var timer = Stopwatch.StartNew();
    while (!ready() && timer.Elapsed < TimeSpan.FromSeconds(12))
        Pump();
    Require(ready(), $"{step}. Client states: {string.Join(", ", clients.Select(client => $"{client.State}/{client.DisconnectedCause}"))}");
}

void PumpFor(TimeSpan duration)
{
    var timer = Stopwatch.StartNew();
    while (timer.Elapsed < duration)
        Pump();
}

static void Require(bool passed, string step)
{
    if (!passed)
        throw new InvalidOperationException($"Failed to {step}");
}
