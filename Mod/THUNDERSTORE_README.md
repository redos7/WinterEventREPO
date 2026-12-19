# Starlight Cabaret

A Christmas social world for R.E.P.O.: a cabaret hall with a stage and twelve tables, a snowy estate around it,
a passenger railway (the Frost Line) you can ride, 22 quest rooms run from a host desk, snowball fights, fires,
fireworks, drinks and 43 costumes. Everyone in a server room shares one world.

**This mod needs a Starlight Cabaret event server.** The world (movement, physics, rooms, quests, progress) is run by
a dedicated server, not by one of the players. The mod does not come with a server address: you get one from whoever
hosts the server you want to join, or you host your own.

Event servers are often open only at announced times; the author's own server runs during the evenings he announces.
When a server is closed, the button reports that it does not answer. That is expected and does not mean the install is broken.

## Joining a server

1. Install with r2modman / Gale / Thunderstore Mod Manager (BepInExPack is installed with it).
2. Start the game once, then close it (this creates the config file).
3. Open `BepInEx/config/winterevent.starlightcabaret.cfg` (in r2modman: *Config editor*) and set:

```
[Native server]
Host = your.server.address
Port = 27000
```

4. In the main menu press **Event server**: the mod connects and walks into the hall by itself (the first open room with places). A room with a password asks for it in a small window.

Without a `Host` the button only explains how to set one; the mod makes no network connection of its own.
The settings are read again every time you press the button, so you can change them without restarting the game.

### All settings in `[Native server]`

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Show the event server button in the main menu. |
| `Host` | *(empty)* | Server host name or IPv4 address, without port or `http://`. |
| `Port` | `27000` | The server's base UDP port. The server announces its other ports itself; voice uses `Port + 1`. |
| `Room` | *(empty)* | Optional room to prefer while it is open and has places; empty, closed or full: the first open room with places. |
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

## Market photo booth

Find the brass camera next to the winter market stall by the station. With empty hands, stand on the red rug facing out.
Press **E** for a three-second countdown. Press **E** again during the six-second preview to save the group PNG
in `BepInEx/config/StarlightCabaret/Photos`. Walking away discards an unsaved preview.

When the prompt offers to share, the second press also sends the JPEG to the server. The guest album can show
each guest’s nickname directly over their head in the photo. The local PNG includes these names too. Anyone in the group can share it. Stay connected until the upload
is confirmed. Offline visits and rooms without an archive save locally only.

## Languages

English and Russian. The language follows the game's language setting (Russian if the game is set to Russian,
otherwise English). To choose it yourself, set it in the same cfg file:

```
[Interface]
Language = auto    # auto, en or ru
```

Menus switch the next time they open. Signs and boards in the venue switch on your next visit, and a few names
(drinks, costumes) after a game restart. Names that people type (team names, room names, player names) are shown
exactly as typed. Firecracker packaging labels are Russian decoration.

## Host your own server

The server (a Rust world plus a Photon-compatible relay) and how to run it are in the repository:
<https://github.com/redos7/WinterEventREPO> — hosting guide: <https://github.com/redos7/WinterEventREPO/blob/main/docs/HOSTING.md>.

**Keep the mod updated; the server supports the latest release.** Players on an older mod version may be refused.

## What connects where

- Only when you press the event server button: the server you configured (UDP, its base port and the ports it announces).
- In the world: the stage screen's films, posters and other media are fetched from addresses your **server** sends,
  only while you are in that server's room.
- No telemetry, analytics, update checks or other connections.

## Credits and licence

- Made by redos7. Code and the author's own content: **MIT** (see `LICENSE`). Third-party parts: `THIRD_PARTY_NOTICES.md`.
- **AI-generated content:** 3D models were generated with **Meshy** and **Tripo**, and sounds with **Unity AI**
  (author's statement). Some models were created with [Meshy](https://www.meshy.ai/) (CC BY 4.0 for free-plan outputs).
  Details and what the provenance records cover: `ASSETS.md`.
- Fonts: eight Google Fonts, SIL Open Font License 1.1 (see `LICENSES-fonts.txt`).
- R.E.P.O. is by semiwork. Its assets are not part of this package and are not covered by this licence.

See `CHANGELOG.md` for changes.
