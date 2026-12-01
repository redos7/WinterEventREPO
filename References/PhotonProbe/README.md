# R.E.P.O. Photon relay probe

This console client uses the Photon Realtime and Photon3Unity3D assemblies from an installed copy of R.E.P.O. It connects to the UDP MasterServer in GPBinaryV18 mode, follows the GameServer redirect and exercises a fresh private room with synthetic clients. The test intentionally removes the host near the end.

Set `game_managed` to the installed `REPO_Data/Managed` directory and build with .NET 10. The build output uses your local libraries. Keep it local.

```sh
dotnet build References/PhotonProbe -p:GameManaged="$game_managed" --artifacts-path /tmp/winter-photon-probe
dotnet /tmp/winter-photon-probe/bin/PhotonProbe/debug/PhotonProbe.dll 127.0.0.1:5055 20
```

Repeat with 32, 50 and 100 against a private test server. Allow one extra connection for overflow and leave headroom for handoff. A pass checks room fill, overflow, successful and stale compare-and-swap, selected-actor and master delivery, late-join replay and room state, master election on graceful leave, and actor cache cleanup. It sends synthetic event payloads without starting Unity or testing Steam tickets, voice, game objects, WAN load or same-actor reconnect.

## Exercise the game's NameServer path

Run the same probe against the NameServer to include its UDP redirect to MasterServer before the room handoff. Use an IP address and port. The test requests the `europe` region and uses a synthetic app ID and client identities.

```sh
dotnet /tmp/winter-photon-probe/bin/PhotonProbe/debug/PhotonProbe.dll 127.0.0.1:27000 6 --nameserver
```

## Build the tested Luxon source

```sh
git clone --recurse-submodules https://github.com/niansa/LuxonServer.git luxon
git -C luxon checkout 01d7755349f39a3fdf04d25e4e537e6cb872c13c
git -C luxon submodule update --init --recursive
cmake -S luxon -B luxon-build -DCMAKE_BUILD_TYPE=Release \
  -DLUXON_SERVER_USE_SANMAKE=OFF -DLUXON_SERVER_USE_SPDLOG=OFF \
  -DLUXON_SERVER_ENABLE_SETTINGS_DATABASE=OFF
cmake --build luxon-build -j 8
```

Copy `config.example.yml` to `config.yml` in a scratch run directory. Set `MaxConnections` and `MaxGamePeers` to 0 and `HTTP.enabled` to false. Run the compiled `luxon_server` from that directory and restrict network access to the test machine. The source build used macOS arm64 and direct Master/Game UDP ports 5055/5056. The Luxon v1.5 verification used the official macOS arm64 release and a separate loopback port set, with Master on 37001. The initial capacity tests connected directly to the MasterServer. Both modes omit the Steam invite flow.

## Emulate lobby, game events and voice

```sh
dotnet /tmp/winter-photon-probe/bin/PhotonProbe/debug/PhotonProbe.dll 127.0.0.1:27000 6 --game-flow
```

This mode uses three simulated players with separate game and voice connections. The capacity argument sets the game room's advertised limit. It verifies discovery of a listed Photon room and its server name, a join by room name, ordered replay of a PUN instantiate and buffered RPC, and an unreliable PUN view update. It then joins a separate `_voice_` room, matches the game user ID to a different voice actor ID, and checks delivery of stream metadata, an unreliable Photon Voice v2 packet containing 20 ms of Opus silence, and stream removal. A second voice peer and a game-room peer check that the targeted traffic stays in the intended room and reaches only the selected listener.

The test uses the game's Photon Realtime libraries with protocol-shaped synthetic payloads. It does not run Steam invites, the Unity RPC handlers, the game's proximity algorithm, microphone capture, or spatial audio playback.
