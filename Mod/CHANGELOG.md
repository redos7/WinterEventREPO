# Changelog

## 2.29.0

- **English interface.** Every menu, the host desk, the 22 quest rooms (boards, hints, results), signs, prompts and
  messages are now in English and Russian. `[Interface] Language = auto|en|ru` (auto follows the game's language).
  Rooms play the same in both languages: for example, the Safe's serial shows Latin letters in English and the rules
  name the same letters.
- **Room passwords.** If a room has a password, the mod asks for it in a small window (masked, with Show and an optional
  Remember). A wrong password can be retried straight away. Open rooms work as before.
- Licence: MIT. The package now includes `LICENSE`, `THIRD_PARTY_NOTICES.md` and `ASSETS.md` (asset provenance and AI
  disclosure).

- The event server is no longer built into the mod. Set it in `BepInEx/config/winterevent.starlightcabaret.cfg`,
  `[Native server] Host` / `Port` (optionally `Room`, `Display name`), or ship a `StarlightCabaret.server.json` preset
  next to the DLL. The cfg's `Host` wins over the preset.
- With no server set, the main-menu button explains where to set it and makes no connection.
- Wrong host/port values, an unknown host name or a server that does not answer now give a readable message
  (before, a wrong address did nothing visible).
- Settings are re-read on every press of the button: no restart needed after editing the cfg.
- Players updating from 2.28.x keep the server address already saved in their cfg.

## 2.28.3 and earlier

Published on the author's own site; see the repository history: <https://github.com/redos7/WinterEventREPO/commits/main>.
