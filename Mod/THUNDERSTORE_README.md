![Starlight Cabaret](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/hero-wide.jpg)

# Starlight Cabaret

**A Christmas world for R.E.P.O. where you spend an evening with friends instead of hauling loot.** Up to 60 players share one snowy estate: a cabaret with a stage, quest rooms, a train, a market and plenty of snow.

> **You need a server address to play.** The world runs on a separate event server, not on a player's PC. Get an address from whoever hosts your evening, or [host your own server](https://github.com/redos7/WinterEventREPO/blob/main/docs/HOSTING.md).

[![Watch the video: an evening at Starlight Cabaret](https://raw.githubusercontent.com/redos7/WinterEventREPO/main/docs/demo-preview.webp)](https://github.com/redos7/WinterEventREPO/blob/main/docs/DEMO.md)

**[▶ Watch the video](https://github.com/redos7/WinterEventREPO/blob/main/docs/DEMO.md)**: a little over a minute, filmed in the game.

## What you can do

| | |
|:---:|:---:|
| ![The stage](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/screen-hall-stage.jpg) | ![Karaoke on the hall screen](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/screen-karaoke-hall.jpg) |
| **Shows on stage** with a host, a DJ and light scenes | **Karaoke and films** on the big hall screen |
| ![The station](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/screen-station-court.jpg) | ![The hall](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/screen-hall-door.jpg) |
| **A train ride** from the station around the estate | **Tables and drinks** with your friends |
| ![Quest rooms](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/feature-quests.jpg) | ![Snowball fight](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/feature-snow.jpg) |
| **23 quest rooms** for teams, with three difficulties | **Snowball fights**, fireworks, tag, hide and seek |

There is also a photo booth, a market with a cat, and a few places nobody will tell you about.

### Costumes and secret places

![Costumes](https://raw.githubusercontent.com/redos7/WinterEventREPO/cda2f4b390d2f62d4783574d531e717a0480d7ed/ServerHost/web/assets/art/skins-strip.jpg)

Dress up from the pause menu. There are outfits for guests, hosts, DJs and operators. Each of the seven secret places also holds a rare costume. Follow the clues with friends or explore on your own. Listen for ticking under the Christmas tree to find the clock above the snowy rooftops. A guest can claim one rare costume per room.

## How to join

1. Install the mod with r2modman, Gale or Thunderstore Mod Manager. BepInExPack comes with it.
2. Start the game once and close it.
3. Open the config `winterevent.starlightcabaret.cfg` (*Config editor* in r2modman) and enter the address:

```
[Native server]
Host = your.server.address
Port = 27000
```

4. Press **Event server** in the main menu. You walk straight into the hall.

If the host gave you a `StarlightCabaret.server.json` file, put it next to `StarlightCabaret.dll` and skip step 3.

**"No answer" from the server?** Many servers are only open during announced evenings. Check the address and the time with your host. Keep the mod updated: servers support the latest version.

## Good to know

- **Controls:** **E** to use things, **Esc** for costumes, players and settings. Everything also works on a gamepad: hold **D-pad down** to see the actions.
- **Languages:** English and Russian, following the game. To choose, set `Language = en` or `ru` under `[Interface]` in the same config.
- **Privacy:** the mod connects to a server only when you press the button. No telemetry.

## Host your own server

One Linux machine with a public address is enough; the game itself is not needed there. You also get a web page for your guests and a control panel.

**[Step-by-step hosting guide](https://github.com/redos7/WinterEventREPO/blob/main/docs/HOSTING.md)** · [Инструкция на русском](https://github.com/redos7/WinterEventREPO/blob/main/docs/HOSTING.ru.md) · [Source code](https://github.com/redos7/WinterEventREPO)

## Credits

Made by redos7, code under the MIT licence. 3D models were generated with Meshy and Tripo, sounds with Unity AI, and some pictures on this page are illustrations made with AI. Details are in `ASSETS.md` and `THIRD_PARTY_NOTICES.md` inside the package. This is a fan-made mod, not affiliated with semiwork, the makers of R.E.P.O.
