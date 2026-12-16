# Starlight Cabaret

A Christmas social world for R.E.P.O.: a cabaret hall with a stage and twelve tables, a snowy estate around it,
a passenger railway (the Frost Line) you can ride, 22 quest rooms run from a host desk, snowball fights, fires,
fireworks, drinks and 43 costumes. Everyone in a server room shares one world.

**This mod needs a Starlight Cabaret event server.** The world (movement, physics, rooms, quests, progress) is run by
a dedicated server, not by one of the players. The mod does not come with a server address: you get one from whoever
hosts the server you want to join, or you host your own.

Interface texts are mostly in Russian; messages about the server connection follow your system language
(Russian or English).

## Joining a server

1. Install with r2modman / Gale / Thunderstore Mod Manager (BepInExPack is installed with it).
2. Start the game once, then close it (this creates the config file).
3. Open `BepInEx/config/winterevent.starlightcabaret.cfg` (in r2modman: *Config editor*) and set:

```
[Native server]
Host = your.server.address
Port = 27000
```

4. In the main menu press **«Сервер событий»** (Event server) and pick a room.

Without a `Host` the button only explains how to set one; the mod makes no network connection of its own.
The settings are read again every time you press the button, so you can change them without restarting the game.

### All settings in `[Native server]`

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Show the event server button in the main menu. |
| `Host` | *(empty)* | Server host name or IPv4 address, without port or `http://`. |
| `Port` | `27000` | The server's base UDP port. The server announces its other ports itself; voice uses `Port + 1`. |
| `Room` | *(empty)* | Optional room to enter straight away when it is open; empty shows the room list. |
| `Display name` | *(empty)* | Optional name for the server shown while connecting; empty uses the host. |

### For server operators: a ready-made preset

You can give your players a file named `StarlightCabaret.server.json` to put **next to `StarlightCabaret.dll`**
(in r2modman: `BepInEx/plugins/<team>-StarlightCabaret/`):

```json
{ "host": "your.server.address", "port": 27000, "room": "", "name": "My Winter Server" }
```

Which one is used: a non-empty `Host` in the player's cfg wins (with that cfg's `Port`); otherwise the
`StarlightCabaret.server.json` preset; otherwise no server. `Room` and `Display name` from the cfg, when set,
also override the preset's.

## Host your own server

The server (a Rust world plus a Photon-compatible relay) and how to run it are in the repository:
<https://github.com/redos7/WinterEventREPO> — hosting guide: <https://github.com/redos7/WinterEventREPO/blob/main/docs/HOSTING.md>.

**Keep the mod updated; the server supports the latest release.** Players on an older mod version may be refused.

## What connects where

- Only when you press the event server button: the server you configured (UDP, its base port and the ports it announces).
- In the world: the stage screen's films, posters and other media are fetched from addresses your **server** sends,
  only while you are in that server's room.
- No telemetry, analytics, update checks or other connections.

## Licences

Fonts embedded in the DLL are under the SIL Open Font License 1.1 (see `LICENSES-fonts.txt`).
See `CHANGELOG.md` for changes.
