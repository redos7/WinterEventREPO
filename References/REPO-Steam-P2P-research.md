# WinterEventREPO multiplayer research

Investigated 30 November 2026. **No-go for one 21+ player lobby using Makfly REPO Steam P2P 1.4.0.** Plan multiple rehearsed lobbies if attendance exceeds 20.

## Evidence

- Downloaded and statically inspected the [Thunderstore release](https://thunderstore.io/c/repo/p/Makfly/REPO_Steam_P2P/). SHA-256 of RepoSteamTransport.dll: `33f36f700c171e84ed770b7275a82f7f4b76d8f0d6ad5fe5a068749edafa237c`.
- In the released DLL, `VirtualServer.HandleClientDatagram` drops new sessions once the shared session dictionary reaches 16. Verified against IL at offsets `IL_00a5` through `IL_00b1`. Host loopback, gameplay, and voice draw from that pool. Sixteen is an upper bound, and the usable player count with voice is unmeasured.
- `VirtualServer.IsRoomFull` separately enforces the configured Photon room size. [Steamworks allows up to 250 lobby members](https://partner.steamgames.com/doc/api/ISteamMatchmaking#CreateLobby), but the local game creates the lobby with `GameManager.maxPlayers` (default 6) and its setter clamps requests against `maxPlayersPhoton` (initialized to 20).
- The local profile had [RoboUnion 0.6.2](https://thunderstore.io/c/repo/p/linkoid/RoboUnion/v/0.6.2/) enabled. Its code raises `maxPlayersPhoton` and calls the game's setter. That leaves the P2P session cap in place. The original [MorePlayers](https://thunderstore.io/c/repo/p/zelofi/MorePlayers/) is deprecated, and [MorePlayersSimple](https://thunderstore.io/c/repo/p/cn_xc/MorePlayersSimple/) advertises a maximum of 20.
- The mod forwards Photon Voice events and adds no physics synchronization layer. Starlight Cabaret uses Photon room properties, including compare-and-swap, for gift ownership and the light cue. See `Mod/CabaretPlugin.cs`.

## Verification pending

No live multiplayer test was run. RoboUnion interoperability, the usable player count with proximity voice, physics under load, and Cabaret interactions remain unverified. Reconsider a single lobby only with a build that clears the transport ceiling and the exact event modpack rehearsed at full headcount. Exercise Steam relay joining and reconnecting, simultaneous proximity voice, shared object handling, a scene transition, and the Cabaret gifts and light cue.
