using ExitGames.Client.Photon;
using Photon.Realtime;
using Properties = ExitGames.Client.Photon.Hashtable;

internal static class GameFlow
{
    internal static void Run(
        Func<ClientAppType, string, LoadBalancingClient> connect,
        Action<Func<bool>, string> wait,
        Action<TimeSpan> pump,
        string roomName,
        byte capacity)
    {
        var host = connect(ClientAppType.Realtime, null);
        var guest = connect(ClientAppType.Realtime, null);
        var lobby = new LobbyObserver(roomName);
        guest.AddCallbackTarget(lobby);
        Check(guest.OpJoinLobby(TypedLobby.Default), "queue lobby subscription");
        wait(() => guest.InLobby, "subscribe to Photon lobby");
        Check(host.OpCreateRoom(new EnterRoomParams
        {
            Lobby = TypedLobby.Default,
            RoomName = roomName,
            RoomOptions = new RoomOptions
            {
                MaxPlayers = capacity,
                PublishUserId = true,
                CustomRoomPropertiesForLobby = new[] { "server_name" },
                CustomRoomProperties = new Properties { { "server_name", "Winter probe" }, { "PUNPersistentObjects", 1 } }
            }
        }), "queue visible room creation");
        wait(() => host.InRoom && lobby.Listed, "discover visible room and its server name");
        Join(guest, roomName, wait);
        Console.WriteLine("PASS lobby: discovered listed room and joined it by name");

        int viewId = host.LocalPlayer.ActorNumber * 1000 + 1;
        int timestamp = host.LoadBalancingPeer.ServerTimeInMilliSeconds;
        var guestEvents = new List<byte>();
        TrackGameEvents(guest, guestEvents, host.LocalPlayer.ActorNumber, viewId);
        var cached = new RaiseEventOptions { CachingOption = EventCaching.AddToRoomCache };
        Send(host, 202, new Properties
        {
            { (byte)0, "WinterProbePrefab" }, { (byte)6, timestamp },
            { (byte)7, viewId }, { (byte)9, false }
        }, cached);
        Send(host, 200, new Properties
        {
            { (byte)0, viewId }, { (byte)2, timestamp },
            { (byte)3, "GameEventSetRPC" }, { (byte)4, new object[] { 1 } }, { (byte)9, false }
        }, cached);
        wait(() => guestEvents.Count >= 2, "deliver PUN instantiate and buffered RPC");
        Check(guestEvents.SequenceEqual(new byte[] { 202, 200 }), "preserve PUN event order");

        var late = connect(ClientAppType.Realtime, null);
        var lateEvents = new List<byte>();
        TrackGameEvents(late, lateEvents, host.LocalPlayer.ActorNumber, viewId);
        Join(late, roomName, wait);
        wait(() => lateEvents.Count >= 2, "replay PUN instantiate and RPC to late joiner");
        Check(lateEvents.SequenceEqual(guestEvents), "preserve replay order");
        bool synchronized = false;
        guest.EventReceived += evt =>
        {
            if (evt.Code == 201 && evt.Sender == host.LocalPlayer.ActorNumber &&
                evt.CustomData is System.Collections.IList batch && batch.Count == 3 &&
                batch[2] is System.Collections.IList values && values.Count == 5)
                synchronized = Equals(values[0], viewId) && Equals(values[3], 1.25f) && Equals(values[4], -0.5f);
        };
        var update = new List<object> { timestamp, null, new List<object> { viewId, false, null, 1.25f, -0.5f } };
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Check(host.OpRaiseEvent(201, update, new RaiseEventOptions(), SendOptions.SendUnreliable),
                "queue unreliable PUN view update");
        }
        wait(() => synchronized, "forward unreliable PUN view update");
        Console.WriteLine("PASS game events: cached PUN instantiate/RPC replay and unreliable view update");

        var voiceHost = connect(ClientAppType.Voice, host.UserId);
        var voiceGuest = connect(ClientAppType.Voice, guest.UserId);
        var voiceLate = connect(ClientAppType.Voice, late.UserId);
        var voiceRoom = roomName + "_voice_";
        foreach (var voice in new[] { voiceGuest, voiceLate, voiceHost })
        {
            Check(voice.OpJoinOrCreateRoom(new EnterRoomParams
            {
                RoomName = voiceRoom,
                RoomOptions = new RoomOptions { IsVisible = false, PublishUserId = true }
            }), "queue voice join or create");
            wait(() => voice.InRoom, "join separate Photon Voice room");
        }
        wait(() => voiceHost.CurrentRoom.PlayerCount == 3, "receive voice roster");
        var listener = voiceHost.CurrentRoom.Players.Values.Single(player => player.UserId == guest.UserId);
        Check(listener.ActorNumber != guest.LocalPlayer.ActorNumber, "exercise distinct game and voice actor numbers");

        bool info = false;
        bool frame = false;
        bool remove = false;
        bool leaked = false;
        byte[] silence = { 0xf8, 0xff, 0xfe };
        voiceGuest.EventReceived += evt =>
        {
            if (evt.Sender != voiceHost.LocalPlayer.ActorNumber)
                return;
            if (evt.Code == 203 && evt.CustomData is byte[] packet)
            {
                frame |= packet.Length == 4 + silence.Length && packet[0] == 4 && packet[1] == 1 &&
                    packet[2] is >= 1 and <= 5 && packet[3] == 0 && packet.AsSpan(4).SequenceEqual(silence);
            }
            if (evt.CustomData is not object[] data)
                return;
            info |= evt.Code == 202 && data.Length == 3 && Equals(data[1], (byte)1) &&
                data[2] is object[] streams && streams[0] is Dictionary<byte, object> stream && Equals(stream[10], viewId);
            remove |= evt.Code == 202 && data.Length == 3 && Equals(data[1], (byte)2) &&
                data[2] is byte[] ids && ids.SequenceEqual(new byte[] { 1 });
        };
        voiceLate.EventReceived += evt => { if (evt.Code is 202 or 203) leaked = true; };
        bool leakedToGame = false;
        guest.EventReceived += evt => { if (evt.Code == 203) leakedToGame = true; };
        var target = new RaiseEventOptions { TargetActors = new[] { listener.ActorNumber } };
        Send(voiceHost, 202, new object[]
        {
            (byte)0, (byte)1, new object[] { new Dictionary<byte, object>
            {
                [1] = (byte)1, [2] = 48000, [3] = 1, [4] = 20000, [5] = 24000,
                [6] = 0, [7] = 0, [8] = 0, [9] = 0, [10] = viewId, [11] = (byte)0, [12] = (byte)11
            } }
        }, target);
        wait(() => info, "receive targeted voice stream info");
        for (byte sequence = 1; sequence <= 5; sequence++)
        {
            // Voice transport v2 prefixes the Opus data with offset, stream ID, sequence and flags.
            byte[] packet = [4, 1, sequence, 0, .. silence];
            Check(voiceHost.OpRaiseEvent(203, packet, target,
                new SendOptions { DeliveryMode = DeliveryMode.UnreliableUnsequenced }), "queue voice frame");
        }
        wait(() => frame, "receive targeted unreliable Opus packet");
        Send(voiceHost, 202, new object[] { (byte)0, (byte)2, new byte[] { 1 } }, target);
        wait(() => remove, "receive voice stream removal");
        pump(TimeSpan.FromMilliseconds(500));
        Check(!leaked && !leakedToGame, "isolate voice from untargeted peer and game room");
        Console.WriteLine("PASS voice: separate room, distinct actor IDs, targeted stream info, unreliable Opus packet and stream removal");
    }

    private static void TrackGameEvents(LoadBalancingClient client, List<byte> received, int sender, int viewId)
    {
        client.EventReceived += evt =>
        {
            if (evt.Sender != sender || evt.CustomData is not Properties data)
                return;
            if (evt.Code == 202 && Equals(data[(byte)0], "WinterProbePrefab") && Equals(data[(byte)7], viewId) ||
                evt.Code == 200 && Equals(data[(byte)0], viewId) && Equals(data[(byte)3], "GameEventSetRPC") &&
                    data[(byte)4] is object[] args && args.SequenceEqual(new object[] { 1 }))
                received.Add(evt.Code);
        };
    }

    private static void Join(LoadBalancingClient client, string roomName, Action<Func<bool>, string> wait)
    {
        Check(client.OpJoinRoom(new EnterRoomParams { RoomName = roomName }), "queue room join");
        wait(() => client.InRoom, "join discovered game room");
    }

    private static void Send(LoadBalancingClient client, byte code, object data, RaiseEventOptions options)
    {
        Check(client.OpRaiseEvent(code, data, options, SendOptions.SendReliable), $"queue event {code}");
    }

    private static void Check(bool passed, string step)
    {
        if (!passed)
            throw new InvalidOperationException($"Failed to {step}");
    }

    private sealed class LobbyObserver(string roomName) : ILobbyCallbacks
    {
        internal bool Listed { get; private set; }

        public void OnRoomListUpdate(List<RoomInfo> rooms)
        {
            Listed |= rooms.Any(room => room.Name == roomName && room.IsOpen && room.IsVisible &&
                Equals(room.CustomProperties["server_name"], "Winter probe"));
        }

        public void OnJoinedLobby() { }
        public void OnLeftLobby() { }
        public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbies) { }
    }
}
